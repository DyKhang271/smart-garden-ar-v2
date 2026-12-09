"""Exercise the real diagnosis and model HTTP apps on localhost with a disposable SQLite DB."""

import argparse
import asyncio
import csv
import hashlib
import io
import json
import os
import secrets
import socket
import subprocess
import sys
from contextlib import contextmanager
from datetime import timezone
from pathlib import Path
from tempfile import TemporaryDirectory
from types import SimpleNamespace
from uuid import UUID

import httpx
import uvicorn
from PIL import Image
from sqlalchemy import DateTime, create_engine, select
from sqlalchemy.dialects.postgresql import JSONB
from sqlalchemy.engine import URL
from sqlalchemy.ext.compiler import compiles
from sqlalchemy.orm import Session
from sqlalchemy.types import TypeDecorator

ROOT = Path(__file__).resolve().parents[2]
MODEL_SERVER = ROOT / "model-server"
MODEL_DIR = ROOT / "ml/artifacts/disease-mobile-a"
sys.path.insert(0, str(ROOT / "backend"))

from app.config import Settings  # noqa: E402
from app.db import utcnow  # noqa: E402
from app.diagnosis_service import DiagnosisService  # noqa: E402
from app.main import create_app  # noqa: E402
from app.models import Base, Device, Diagnosis, Plant, readings  # noqa: E402
from app.ws_hub import WsHub  # noqa: E402


@compiles(JSONB, "sqlite")
def compile_sqlite_json(_type, _compiler, **_kwargs):
    return "JSON"


class SqliteUtcTime(TypeDecorator):
    # SQLite's datetime storage strips offsets. Diagnosis times are written in UTC.
    impl = DateTime
    cache_ok = True

    def process_result_value(self, value, _dialect):
        return value.replace(tzinfo=timezone.utc) if value is not None else None


class QaSession:
    """Use the normal SQLAlchemy mappings and transactions with Python's SQLite driver."""

    def __init__(self, engine):
        self.session = Session(engine, expire_on_commit=False)

    async def __aenter__(self):
        return self

    async def __aexit__(self, *_exc):
        self.session.close()

    class AsyncTransaction:
        def __init__(self, session):
            self.tx = session.begin()

        async def __aenter__(self):
            self.tx.__enter__()

        async def __aexit__(self, *exc):
            return self.tx.__exit__(*exc)

    def begin(self):
        return self.AsyncTransaction(self.session)

    def add(self, row):
        self.session.add(row)

    async def get(self, model, key):
        return self.session.get(model, key)

    async def scalars(self, statement):
        return self.session.scalars(statement)

    async def scalar(self, statement):
        return self.session.scalar(statement)

    async def execute(self, statement):
        return self.session.execute(statement)


class QaRuntime:
    def __init__(self, settings, work_dir):
        self.settings = settings
        Diagnosis.__table__.c.created_at.type = SqliteUtcTime()
        Device.__table__.c.last_seen.type = SqliteUtcTime()
        readings.c.time.type = SqliteUtcTime()
        readings.c.received_at.type = SqliteUtcTime()
        self.engine = create_engine(URL.create("sqlite", database=str(work_dir / "qa.sqlite3")))
        Base.metadata.create_all(
            self.engine, tables=[Device.__table__, Plant.__table__, Diagnosis.__table__, readings],
        )
        now = utcnow()
        with Session(self.engine) as session, session.begin():
            session.add(Device(id="qa-no-hardware", online=True, last_seen=now))
            session.add(Plant(
                id="qa-plant", name="QA", species="tomato", map_x=0, map_y=0,
                created_at=now, device_id="qa-no-hardware", marker_id="marker-01",
            ))
            session.execute(readings.insert().values(
                time=now, received_at=now, device_id="qa-no-hardware", seq=1,
                soil_moisture_pct=55, soil_raw=2300, temp_c=25, humidity_pct=65,
                light_lux=20000, pump_on=False,
            ))
        self.db = SimpleNamespace(sessions=lambda: QaSession(self.engine))
        self.hub = WsHub()
        self.diagnosis = DiagnosisService(self)

    def start(self):
        pass  # The diagnosis route needs no MQTT or pump tasks.

    async def close(self):
        await self.diagnosis.close()
        await self.hub.close()
        self.engine.dispose()


def runner_socket():
    listener = socket.socket()
    listener.bind(("127.0.0.1", 0))
    return listener


def content_type(data):
    return "image/png" if data.startswith(b"\x89PNG\r\n\x1a\n") else "image/jpeg"


def sample_inputs(predictions_file, active_threshold):
    for path in sorted((MODEL_DIR / "examples").glob("fixture_*.jpg")):
        yield path.name, "synthetic_fixture", path.read_bytes()

    with predictions_file.open(encoding="utf-8", newline="") as file:
        rows = list(csv.DictReader(file))
    known = [
        row for row in rows
        if row["truth"] != "__ood__" and not row["input_rejected"] and not row["model_error"]
    ]
    for accepted in (True, False):
        row = next(row for row in known if (float(row["confidence"]) >= active_threshold) == accepted)
        name = "real-certain" if accepted else "real-uncertain"
        data = (ROOT / row["local_path"]).read_bytes()
        assert hashlib.sha256(data).hexdigest() == row["sha256"]
        yield name, row["truth"], data

    flat = io.BytesIO()
    Image.new("RGB", (224, 224), (80, 120, 48)).save(flat, format="PNG")
    yield "flat-image-control", "synthetic_control", flat.getvalue()


def engine_fixtures(python):
    script = """
import json
from app.config import Settings
from app.inference import Engine
settings = Settings()
engine = Engine(settings)
print(json.dumps({
    path.name: engine.predict(path.read_bytes(), 'image/jpeg')
    for path in sorted((settings.model_dir / 'examples').glob('fixture_*.jpg'))
}))
"""
    env = dict(os.environ, MODEL_DIR=str(MODEL_DIR), ORT_THREADS="1", PYTHONDONTWRITEBYTECODE="1")
    output = subprocess.check_output([str(python), "-c", script], cwd=MODEL_SERVER, env=env)
    return json.loads(output)


@contextmanager
def model_server(python):
    with runner_socket() as listener:
        port = listener.getsockname()[1]
    env = dict(os.environ, MODEL_DIR=str(MODEL_DIR), ORT_THREADS="1", PYTHONDONTWRITEBYTECODE="1")
    process = subprocess.Popen(
        [
            str(python), "-m", "uvicorn", "app.main:app", "--host", "127.0.0.1", "--port",
            str(port), "--no-access-log",
        ],
        cwd=MODEL_SERVER, env=env,
    )
    try:
        yield process, f"http://127.0.0.1:{port}"
    finally:
        if process.poll() is None:
            process.terminate()
        process.wait(timeout=10)


async def wait_for_model(process, client):
    for _ in range(100):
        if process.poll() is not None:
            raise RuntimeError(f"Model server exited with status {process.returncode}")
        try:
            response = await client.get("/health")
            if response.status_code == 200:
                return (await client.get("/model/info")).json()
        except httpx.ConnectError:
            pass
        await asyncio.sleep(0.1)
    raise RuntimeError("Model server did not become healthy")


def assert_prediction(left, right):
    assert left["label"] == right["label"]
    assert left["model_version"] == right["model_version"]
    assert abs(left["confidence"] - right["confidence"]) < 1e-6
    for lhs, rhs in zip(left["top_k"], right["top_k"], strict=True):
        assert lhs["label"] == rhs["label"] and abs(lhs["p"] - rhs["p"]) < 1e-6


async def verify_requests(api, model, runtime, inputs, threshold, fixtures):
    evidence = []
    accepted = []
    endpoint = "/api/v1/plants/qa-plant"
    initial = await api.get(endpoint)
    initial.raise_for_status()
    assert initial.json()["health"]["disease_capped"] is False
    for name, truth, data in inputs:
        media = content_type(data)
        model_response = await model.post("/predict", files={"file": (name, data, media)})
        model_response.raise_for_status()
        prediction = model_response.json()
        assert prediction["confidence_threshold"] == threshold
        if name in fixtures:
            assert_prediction(fixtures[name], prediction)

        backend = await api.post(f"{endpoint}/diagnose", files={"image": (name, data, media)})
        payload = backend.json()
        case = {
            "sample": name,
            "truth": truth,
            "sha256": hashlib.sha256(data).hexdigest(),
            "model_http": {"status": model_response.status_code, "body": prediction},
            "backend_http": {"status": backend.status_code, "body": payload},
        }
        if name in fixtures:
            case["engine"] = fixtures[name]
        if name == "flat-image-control":
            assert backend.status_code == 400 and payload["error"]["code"] == "INVALID_IMAGE"
        else:
            assert backend.status_code == 201, payload
            assert_prediction(payload, prediction)
            uncertain = prediction["confidence"] < threshold
            assert payload["uncertain"] is uncertain
            assert (payload["advice"] is None) is uncertain
            accepted.append(payload)
        summary = await api.get(endpoint)
        summary.raise_for_status()
        health = summary.json()["health"]
        if name == "fixture_1.jpg":
            assert health["disease_capped"] is True and health["value"] <= 0.6
        case["plant_health_after"] = health
        evidence.append(case)

    history_response = await api.get(f"{endpoint}/diagnoses")
    assert history_response.status_code == 200
    history = history_response.json()
    assert history == accepted[::-1]
    with Session(runtime.engine) as session:
        rows = session.scalars(select(Diagnosis).order_by(Diagnosis.created_at.desc())).all()
        assert len(rows) == len(history)
        for row, payload in zip(rows, history, strict=True):
            assert row.id == UUID(payload["id"]) and row.uncertain is payload["uncertain"]
            assert Path(row.image_path).is_file()
    return {"cases": evidence, "history": history, "sqlite_rows_and_images_verified": len(history)}


async def run(args):
    release = json.loads((MODEL_DIR / "release.json").read_text(encoding="utf-8"))
    threshold = release["confidence_threshold"]
    fixtures = engine_fixtures(args.model_python)
    inputs = list(sample_inputs(args.predictions, threshold))
    with (
        TemporaryDirectory(prefix="smart-garden-diagnosis-qa-") as directory,
        model_server(args.model_python) as (process, model_url),
        runner_socket() as listener,
    ):
        work_dir = Path(directory)
        key = secrets.token_hex(16)
        settings = Settings(
            database_url="sqlite://",
            mqtt_backend_password=secrets.token_hex(16),
            api_key=key,
            image_store_dir=str(work_dir / "images"),
            model_server_url=model_url,
            conf_threshold=0.99,  # Confirm the model A overrides the backend fallback.
        )
        runtime = QaRuntime(settings, work_dir)
        server = uvicorn.Server(uvicorn.Config(create_app(settings, runtime), log_level="warning"))
        serving = asyncio.create_task(server.serve(sockets=[listener]))
        api_url = f"http://127.0.0.1:{listener.getsockname()[1]}"
        try:
            async with (
                httpx.AsyncClient(base_url=model_url, trust_env=False) as model,
                httpx.AsyncClient(base_url=api_url, headers={"x-api-key": key}, trust_env=False) as api,
            ):
                info = await wait_for_model(process, model)
                assert info["model_version"] == release["model_version"] and info["dummy"] is False
                for _ in range(100):
                    if server.started:
                        break
                    if serving.done():
                        await serving
                        raise RuntimeError("Backend HTTP server stopped during startup")
                    await asyncio.sleep(0.1)
                else:
                    raise RuntimeError("Backend HTTP server did not start")
                report = await verify_requests(api, model, runtime, inputs, threshold, fixtures)
        finally:
            server.should_exit = True
            await serving

    report.update(
        model=info, release=release, backend_fallback_threshold=settings.conf_threshold,
        scope=(
            "Production diagnosis and health routes, diagnosis service and CPU model over loopback; "
            "QA SQLite persistence and seeded telemetry; no MQTT tasks"
        ),
    )
    args.output.write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(f"Verified {len(report['cases'])} requests and {len(report['history'])} history rows.")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--model-python", type=lambda s: Path(s).resolve(), required=True)
    parser.add_argument("--predictions", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    asyncio.run(run(parser.parse_args()))


if __name__ == "__main__":
    main()
