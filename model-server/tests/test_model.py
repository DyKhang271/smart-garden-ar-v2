import hashlib
import io
import json
from unittest.mock import patch

import numpy as np
import pytest
from conftest import ROOT
from fastapi.testclient import TestClient
from PIL import Image, ImageOps

from app.config import Settings
from app.inference import MAX_BYTES, Engine, Preprocess, decode, preprocess
from app.main import create_app

RELEASE = ROOT / "ml/artifacts/release"
SAMPLES = json.loads((RELEASE / "sample_predictions.json").read_text())


def picture(size=(281, 433), mode="RGB", format="PNG", exif=None):
    image = Image.new(mode, size, 127)
    stream = io.BytesIO()
    options = {"exif": exif} if exif else {}
    image.save(stream, format=format, **options)
    return stream.getvalue()


@pytest.mark.parametrize("sample", SAMPLES, ids=[s["image"] for s in SAMPLES])
def test_real_release_http_parity(client, validators, sample):
    data = (RELEASE / sample["image"]).read_bytes()
    assert hashlib.sha256(data).hexdigest() == sample["sha256"]
    response = client.post("/predict", files={"file": ("leaf.jpg", data, "image/jpeg")})
    assert response.status_code == 200
    prediction = response.json()
    validators["predict_response"].validate(prediction)
    assert prediction["model_version"] == sample["model_version"]
    assert prediction["label"] == sample["label"]
    assert abs(prediction["confidence"] - sample["confidence"]) <= 1e-3
    for actual, expected in zip(prediction["top_k"], sample["top_k"], strict=True):
        assert actual["label"] == expected["label"]
        assert abs(actual["p"] - expected["p"]) <= 1e-3


def test_info_and_single_session(validators):
    import app.inference as inference

    with patch.object(inference.ort, "InferenceSession", wraps=inference.ort.InferenceSession) as sessions:
        with TestClient(create_app(Settings(model_dir=RELEASE))) as client:
            info = client.get("/model/info").json()
            validators["model_info"].validate(info)
            assert info["dummy"] is False
            assert info["labels"] == json.loads((ROOT / "docs/contracts/labels.json").read_text())
            assert client.get("/health").status_code == 200
            for _ in range(3):
                assert client.post("/predict", files={"file": ("a.png", picture(), "image/png")}).is_success
        assert sessions.call_count == 1


@pytest.mark.parametrize(
    "data,media,status",
    [
        (b"", "image/jpeg", 400),
        (b"not an image", "image/png", 400),
        (picture(format="JPEG")[:120], "image/jpeg", 400),
        (picture(), "text/plain", 415),
        (picture(), "image/jpeg", 415),
        (picture(format="GIF"), "image/png", 415),
        (picture((8193, 2)), "image/png", 400),
        (picture((33, 1)), "image/png", 400),
        (picture((4500, 4500)), "image/png", 400),
        (b"x" * (MAX_BYTES + 1), "image/jpeg", 413),
    ],
    ids=[
        "empty",
        "text",
        "truncated",
        "media",
        "mismatch",
        "gif",
        "dimension",
        "aspect",
        "pixels",
        "oversize",
    ],
)
def test_invalid_images(client, data, media, status):
    response = client.post("/predict", files={"file": ("../../untrusted.jpg", data, media)})
    assert response.status_code == status


def test_exact_limit_and_png_modes(client):
    data = picture(format="JPEG")
    response = client.post(
        "/predict", files={"file": ("a.jpg", data + b"\0" * (MAX_BYTES - len(data)), "image/jpeg")}
    )
    assert response.status_code == 200
    for mode in ("L", "RGBA"):
        assert client.post("/predict", files={"file": ("a.png", picture(mode=mode), "image/png")}).is_success
    assert client.post("/predict", files={"image": ("a.png", picture(), "image/png")}).status_code == 422


def test_exif_and_file_driven_normalization():
    exif = Image.Exif()
    exif[274] = 6
    data = picture((321, 245), format="JPEG", exif=exif)
    image = decode(data, "image/jpeg")
    assert image.size == (245, 321)
    with Image.open(io.BytesIO(data)) as raw:
        np.testing.assert_array_equal(
            np.asarray(image), np.asarray(ImageOps.exif_transpose(raw).convert("RGB"))
        )
    spec = Preprocess.model_validate_json((RELEASE / "preprocess.json").read_bytes())
    first = preprocess(image, spec)
    assert first.shape == (1, 3, 224, 224) and first.dtype == np.float32
    zero_mean = spec.model_copy(update={"mean": [0.0, 0.0, 0.0], "std": [1.0, 1.0, 1.0]})
    second = preprocess(image, zero_mean)
    assert not np.array_equal(first, second)
    assert second.min() >= 0 and second.max() <= 1


def test_missing_or_bad_model_not_ready(tmp_path):
    with TestClient(create_app(Settings(model_dir=tmp_path))) as client:
        assert client.get("/health").status_code == 503
        assert client.get("/model/info").status_code == 503
        assert client.post("/predict", files={"file": ("a.png", picture(), "image/png")}).status_code == 503
    for name in ("labels.json", "preprocess.json", "release.json"):
        (tmp_path / name).write_bytes((RELEASE / name).read_bytes())
    (tmp_path / "model.onnx").write_text("version https://git-lfs.github.com/spec/v1")
    with pytest.raises(ValueError, match="SHA256"):
        Engine(Settings(model_dir=tmp_path))


def test_mobile_a_uses_stretch_four_labels_and_locked_calibration(validators):
    directory = ROOT / "ml/artifacts/disease-mobile-a"
    release = json.loads((directory / "release.json").read_text())
    samples = json.loads((directory / "fixture-parity.json").read_text())
    with TestClient(create_app(Settings(model_dir=directory))) as client:
        info = client.get("/model/info").json()
        validators["model_info"].validate(info)
        assert info["labels"] == [
            "tomato_bacterial_spot", "tomato_early_blight", "tomato_late_blight", "tomato_healthy"
        ]
        assert info["preprocess"]["resize_mode"] == "stretch"
        assert info["model_version"] == release["model_version"]
        for sample in samples:
            data = (directory / sample["file"]).read_bytes()
            assert hashlib.sha256(data).hexdigest() == sample["sha256"]
            response = client.post("/predict", files={"file": ("leaf.jpg", data, "image/jpeg")})
            assert response.status_code == 200
            prediction = response.json()
            validators["predict_response"].validate(prediction)
            logits = np.array(sample["ort_logits"]) / release["temperature"]
            scores = np.exp(logits - logits.max())
            scores /= scores.sum()
            assert prediction["label"] == info["labels"][int(scores.argmax())]
            assert prediction["confidence"] == pytest.approx(float(scores.max()), abs=1e-5)
            assert prediction["confidence_threshold"] == release["confidence_threshold"]
            assert (prediction["confidence"] >= release["calibrated_threshold"]) == sample["ort_accept"]

def test_envelope_limit_applies_before_inference(client):
    from unittest.mock import patch
    with patch.object(Engine, 'predict', side_effect=AssertionError('unexpected inference')):
        for headers, content in [({'content-length': str(MAX_BYTES + 65537)}, b''),
                ({}, iter([b'--X\r\nContent-Disposition: form-data; name="file"; filename="x"\r\n\r\n',
                           *(bytes(1024 * 1024) for _ in range(6))]))]:
            res = client.post(
                "/predict", headers={"content-type": "multipart/form-data; boundary=X", **headers},
                content=content,
            )
            assert res.status_code == 413 and res.json()['error']['code'] == 'FILE_TOO_LARGE'
