import copy
import io
import json
from contextlib import asynccontextmanager
from datetime import datetime, timezone
from types import SimpleNamespace
from uuid import uuid4

import httpx
import pytest
from conftest import ROOT
from PIL import Image
from sqlalchemy.exc import SQLAlchemyError

from app import images
from app.config import Settings
from app.diagnosis_service import DiagnosisService, validate_prediction
from app.errors import ApiError
from app.knowledge import DISEASES
from app.main import create_app

SAMPLE = json.loads((ROOT / "ml/artifacts/release/sample_predictions.json").read_text())[0]
PREDICTION = {key: SAMPLE[key] for key in ("label", "confidence", "top_k", "model_version")}
PREDICTION["inference_ms"] = 12.5
DATA = (ROOT / "ml/artifacts/release" / SAMPLE["image"]).read_bytes()


class Database:
    def __init__(self, fail=False):
        self.rows, self.committed, self.fail = [], False, fail

    @asynccontextmanager
    async def sessions(self):
        yield self

    async def get(self, model, identity):
        return SimpleNamespace(id=identity, archived_at=None) if identity == "plant-02" else None

    def add(self, row):
        self.rows.append(row)

    @asynccontextmanager
    async def begin(self):
        yield self
        if self.fail:
            raise SQLAlchemyError("test commit failure")
        self.committed = True


@pytest.fixture
def runtime(tmp_path):
    cfg = Settings(
        database_url="postgresql+asyncpg://unused/unused",
        mqtt_backend_password="test-only",
        api_key="test-api-key-12345678",
        image_store_dir=str(tmp_path),
    )
    rt = SimpleNamespace(settings=cfg, db=Database(), events=[])

    def broadcast(event):
        assert rt.db.committed  # Never broadcast before transaction commits.
        rt.events.append(event)

    rt.hub = SimpleNamespace(broadcast=broadcast)
    return rt


def model_client(handler):
    return httpx.AsyncClient(transport=httpx.MockTransport(handler), base_url="http://model")


@pytest.mark.parametrize("confidence", [0.59, 0.6, 0.98])
async def test_threshold_storage_ws(runtime, tmp_path, validate, confidence):
    expected = copy.deepcopy(PREDICTION)
    expected["confidence"] = expected["top_k"][0]["p"] = confidence

    def handler(request):
        assert request.url.path == "/predict"
        assert b'name="file"' in request.content
        assert DATA in request.content  # Original bytes; no JPEG re-encoding on inference path.
        assert request.extensions["timeout"]["read"] == 10
        return httpx.Response(200, json=expected)

    service = DiagnosisService(runtime, model_client(handler))
    try:
        result = await service.diagnose("plant-02", DATA, "image/jpeg")
    finally:
        await service.close()
    validate("diagnosis", result)
    assert result["uncertain"] == (confidence < 0.6)
    assert (result["advice"] is None) == (confidence < 0.6)
    assert len(runtime.db.rows) == len(runtime.events) == 1
    validate("ws_event", runtime.events[0])
    files = list(tmp_path.rglob("*.jpg"))
    assert len(files) == 1 and files[0].stem == result["id"]
    with Image.open(files[0]) as image:
        assert image.format == "JPEG" and image.mode == "RGB" and not image.getexif()


@pytest.mark.parametrize(("confidence", "uncertain"), [(0.59, True), (0.60, False), (0.95, False)])
async def test_mobile_a_respects_its_threshold_and_preserves_external_response(
    runtime, validate, confidence, uncertain
):
    release = json.loads((ROOT / "ml/artifacts/disease-mobile-a/release.json").read_text())
    prediction = {
        "label": "tomato_early_blight",
        "confidence": confidence,
        "top_k": [
            {"label": "tomato_early_blight", "p": confidence},
            {"label": "tomato_late_blight", "p": 0.005},
            {"label": "tomato_healthy", "p": 0.002},
        ],
        "model_version": release["model_version"],
        "confidence_threshold": release["confidence_threshold"],
        "inference_ms": 5.0,
    }
    with pytest.raises(ValueError, match="threshold"):
        validate_prediction(
            {key: value for key, value in prediction.items() if key != "confidence_threshold"}
        )
    service = DiagnosisService(runtime, model_client(lambda _: httpx.Response(200, json=prediction)))
    try:
        result = await service.diagnose("plant-02", DATA, "image/jpeg")
    finally:
        await service.close()
    validate("diagnosis", result)
    validate("ws_event", runtime.events[0])
    assert result["uncertain"] is uncertain
    assert (result["advice"] is None) is uncertain
    assert "confidence_threshold" not in result


@pytest.mark.parametrize("failure", ["connect", "timeout", "500", "400", "json", "shape", "label"])
async def test_model_failure_cleanup(runtime, tmp_path, validate, failure):
    def handler(request):
        if failure == "connect":
            raise httpx.ConnectError("test", request=request)
        if failure == "timeout":
            raise httpx.ReadTimeout("test", request=request)
        if failure.isdigit():
            return httpx.Response(int(failure))
        if failure == "json":
            return httpx.Response(200, text="broken")
        result = copy.deepcopy(PREDICTION)
        result["label"] = "unknown" if failure == "label" else result["label"]
        if failure == "shape":
            result["confidence"] = "0.95"
        return httpx.Response(200, json=result)

    runtime.diagnosis = DiagnosisService(runtime, model_client(handler))
    app = create_app(runtime.settings)
    app.state.runtime = runtime
    try:
        async with httpx.AsyncClient(transport=httpx.ASGITransport(app), base_url="http://api") as api:
            response = await api.post(
                "/api/v1/plants/plant-02/diagnose",
                headers={"X-API-Key": runtime.settings.api_key.get_secret_value()},
                files={"image": ("../evil.jpg", DATA, "image/jpeg")},
            )
        assert response.status_code == 502
        assert response.json()["error"]["code"] == "MODEL_UNAVAILABLE"
        validate("error", response.json())
    finally:
        await runtime.diagnosis.close()
    assert not runtime.events and not runtime.db.rows and not list(tmp_path.rglob("*.jpg"))


async def test_commit_failure_cleans_image(runtime, tmp_path):
    runtime.db.fail = True
    service = DiagnosisService(runtime, model_client(lambda r: httpx.Response(200, json=PREDICTION)))
    try:
        with pytest.raises(SQLAlchemyError):
            await service.diagnose("plant-02", DATA, "image/jpeg")
    finally:
        await service.close()
    assert not runtime.events and not list(tmp_path.rglob("*.jpg"))


@pytest.mark.parametrize("color", [(0, 0, 0), (255, 255, 255), (31, 101, 51)])
async def test_flat_capture_requests_retake_without_running_model(runtime, tmp_path, validate, color):
    payload = io.BytesIO()
    Image.new("RGB", (192, 192), color).save(payload, format="PNG")
    calls = []
    runtime.diagnosis = DiagnosisService(runtime, model_client(lambda request: calls.append(request)))
    app = create_app(runtime.settings)
    app.state.runtime = runtime
    try:
        async with httpx.AsyncClient(transport=httpx.ASGITransport(app), base_url="http://api") as api:
            response = await api.post(
                "/api/v1/plants/plant-02/diagnose",
                headers={"X-API-Key": runtime.settings.api_key.get_secret_value()},
                files={"image": ("flat.png", payload.getvalue(), "image/png")},
            )
    finally:
        await runtime.diagnosis.close()
    assert response.status_code == 400
    validate("error", response.json())
    assert response.json()["error"]["code"] == "INVALID_IMAGE"
    assert not calls and not runtime.events and not runtime.db.rows
    assert not list(tmp_path.rglob("*.jpg"))


async def test_unknown_plant_before_model(runtime):
    calls = []
    service = DiagnosisService(runtime, model_client(lambda r: calls.append(r)))
    try:
        with pytest.raises(ApiError) as failure:
            await service.diagnose("missing", DATA, "image/jpeg")
        assert failure.value.status == 404 and not calls
    finally:
        await service.close()


def test_kb_coverage(contracts):
    assert set(DISEASES) == set(json.loads((ROOT / "docs/contracts/labels.json").read_text()))
    for label, entry in DISEASES.items():
        contracts["disease_kb_entry"].validate(entry)
        assert 2 <= len(entry["symptoms"]) <= 4
        assert 3 <= len(entry["actions"]) <= 5
        assert 2 <= len(entry["prevention"]) <= 4
        assert entry["severity"] == "none" if label == "tomato_healthy" else entry["severity"] != "none"
        if "virus" in label:
            assert "không chữa được" in entry["summary"]
    assert "không coi côn trùng" in DISEASES["tomato_mosaic_virus"]["summary"]


async def test_rate_limit_expires(runtime, monkeypatch):
    service = DiagnosisService(runtime)
    clock = [100.0]
    monkeypatch.setattr("app.diagnosis_service.time.monotonic", lambda: clock[0])
    for _ in range(6):
        service.rate_limit("plant-02")
    with pytest.raises(ApiError) as failure:
        service.rate_limit("plant-02")
    assert failure.value.status == 429 and failure.value.retry_after_s == 60
    clock[0] += 60
    service.rate_limit("plant-02")
    await service.close()


@pytest.mark.parametrize("kind", ["confidence", "nan", "sort", "duplicate", "extra", "sum", "version"])
def test_invalid_upstream_semantics(kind):
    value = copy.deepcopy(PREDICTION)
    if kind == "confidence":
        value["confidence"] = 0.5
    elif kind == "nan":
        value["inference_ms"] = float("nan")
    elif kind == "sort":
        value["top_k"].reverse()
    elif kind == "duplicate":
        value["top_k"][2] = value["top_k"][1]
    elif kind == "extra":
        value["secret"] = "unexpected"
    elif kind == "sum":
        value["top_k"][1]["p"] = 0.5
    else:
        value["model_version"] = "dummy-0"
    with pytest.raises(ValueError):
        validate_prediction(value)


@pytest.mark.parametrize(
    "kind,status",
    [
        ("empty", 400),
        ("corrupt", 400),
        ("oversize", 413),
        ("type", 415),
        ("mismatch", 415),
        ("dimensions", 400),
        ("aspect", 400),
        ("pixels", 400),
    ],
)
def test_image_errors(kind, status):
    data, media = DATA, "image/jpeg"
    if kind in ("empty", "corrupt", "oversize"):
        data = {"empty": b"", "corrupt": b"bad", "oversize": b"x" * (images.MAX_BYTES + 1)}[kind]
    elif kind == "type":
        media = "application/octet-stream"
    else:
        size = {"dimensions": (8193, 2), "aspect": (33, 1), "pixels": (4500, 4500)}.get(kind, (256, 256))
        stream = io.BytesIO()
        Image.new("RGB", size).save(stream, format="PNG")
        data = stream.getvalue()
        if kind != "mismatch":
            media = "image/png"
    with pytest.raises(ApiError) as failure:
        images.decode(data, media)
    assert failure.value.status == status


def test_image_store_failure_and_uuid_collision(tmp_path):
    now, identity = datetime.now(timezone.utc), uuid4()
    image = images.decode(DATA, "image/jpeg")
    path = images.save(image, tmp_path, now, identity)
    original = path.read_bytes()
    with pytest.raises(ApiError) as failure:
        images.save(image, tmp_path, now, identity)
    assert failure.value.status == 503 and path.read_bytes() == original
    blocked_root = tmp_path / "file-is-not-a-directory"
    blocked_root.write_text("keep")
    with pytest.raises(ApiError) as failure:
        images.save(image, blocked_root, now, uuid4())
    assert failure.value.code == "IMAGE_STORE_UNAVAILABLE"
    assert blocked_root.read_text() == "keep"
