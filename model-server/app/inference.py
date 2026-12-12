"""CPU inference. Release metadata owns the preprocessing and model identity."""

import hashlib
import io
import json
import re
import time
import warnings
from typing import Literal

import numpy as np
import onnxruntime as ort
from PIL import Image, ImageOps, UnidentifiedImageError
from pydantic import BaseModel, ConfigDict, Field

MAX_BYTES = 5 * 1024 * 1024
MEDIA = {"image/jpeg": "JPEG", "image/png": "PNG"}


class ImageError(Exception):
    def __init__(self, status, code, message):
        self.status, self.code, self.message = status, code, message


class Preprocess(BaseModel):
    model_config = ConfigDict(extra="forbid", strict=True)
    resize: int = Field(ge=1, le=8192)
    center_crop: int = Field(ge=1, le=8192)
    color: str = Field(pattern="^RGB$")
    mean: list[float] = Field(min_length=3, max_length=3)
    std: list[float] = Field(min_length=3, max_length=3)
    resize_mode: Literal["center_crop", "stretch"] = "center_crop"
    layout: str = Field(pattern="^NCHW$")


def decode(data, content_type):
    if len(data) > MAX_BYTES:
        raise ImageError(413, "FILE_TOO_LARGE", "Ảnh vượt quá 5 MB.")
    if content_type not in MEDIA:
        raise ImageError(415, "UNSUPPORTED_MEDIA", "Chỉ nhận ảnh JPEG hoặc PNG.")
    try:
        with warnings.catch_warnings():
            warnings.simplefilter("error", Image.DecompressionBombWarning)
            with Image.open(io.BytesIO(data)) as image:
                if image.format != MEDIA[content_type]:
                    raise ImageError(415, "UNSUPPORTED_MEDIA", "Nội dung ảnh không khớp loại khai báo.")
                w, h = image.size
                if max(w, h) > 8192 or w * h > 20_000_000 or max(w, h) > 32 * min(w, h):
                    raise ImageError(400, "INVALID_IMAGE", "Kích thước hoặc tỉ lệ ảnh không được hỗ trợ.")
                image.load()  # Force full decoding, including truncated input detection.
                return ImageOps.exif_transpose(image).convert("RGB")
    except (
        UnidentifiedImageError,
        OSError,
        ValueError,
        Image.DecompressionBombError,
        Image.DecompressionBombWarning,
    ) as exc:
        raise ImageError(400, "INVALID_IMAGE", "Ảnh rỗng, hỏng hoặc không đọc được.") from exc


def preprocess(image, spec):
    crop = spec.center_crop
    if spec.resize_mode == "stretch":
        image = image.resize((crop, crop), Image.Resampling.BILINEAR)
    else:
        w, h = image.size
        short = spec.resize
        # Match torchvision's aspect-preserving resize and center-crop rounding.
        size = (short, int(short * h / w)) if w <= h else (int(short * w / h), short)
        image = image.resize(size, Image.Resampling.BILINEAR)
        left, top = round((size[0] - crop) / 2), round((size[1] - crop) / 2)
        image = image.crop((left, top, left + crop, top + crop))
    array = np.asarray(image, dtype=np.float32) / np.float32(255)
    array = (array - np.asarray(spec.mean, dtype=np.float32)) / np.asarray(spec.std, dtype=np.float32)
    return np.ascontiguousarray(array.transpose(2, 0, 1)[None], dtype=np.float32)


class Engine:
    def __init__(self, settings):
        directory = settings.model_dir
        self.spec = Preprocess.model_validate_json((directory / "preprocess.json").read_bytes())
        if (
            self.spec.center_crop != 224
            or self.spec.resize < self.spec.center_crop
            or not np.isfinite(self.spec.mean + self.spec.std).all()
            or min(self.spec.std) <= 0
        ):
            raise ValueError("Invalid preprocessing metadata")
        self.labels = json.loads((directory / "labels.json").read_text())
        release = json.loads((directory / "release.json").read_text())
        self.version = release["model_version"]
        mobile = re.fullmatch(r"mnv3s-a4-v[1-9][0-9]*-[0-9]{8}", self.version)
        legacy = re.fullmatch(r"mnv3l-v[1-9][0-9]*-[0-9]{8}", self.version)
        self.temperature = 1.0
        self.confidence_threshold = None
        if mobile:
            if self.labels != [
                "tomato_bacterial_spot", "tomato_early_blight", "tomato_late_blight", "tomato_healthy"
            ]:
                raise ValueError("Invalid four-class model labels")
            if self.spec.resize_mode != "stretch" or self.spec.resize != 224:
                raise ValueError("Invalid mobile model preprocessing")
            self.temperature = release["temperature"]
            self.confidence_threshold = release["confidence_threshold"]
            if not np.isfinite(self.temperature) or self.temperature <= 0:
                raise ValueError("Invalid calibration temperature")
            if not 0 < self.confidence_threshold <= 1:
                raise ValueError("Invalid calibration threshold")
        elif legacy:
            if (
                len(self.labels) != 10
                or len(set(self.labels)) != 10
                or any(not re.fullmatch(r"tomato_[a-z_]+", label) for label in self.labels)
            ):
                raise ValueError("Invalid ten-class model labels")
        else:
            raise ValueError("Invalid model version")
        model = directory / "model.onnx"
        digest = hashlib.sha256(model.read_bytes()).hexdigest()
        if digest != release["model_sha256"]:
            raise ValueError("Model SHA256 differs from release metadata (hydrate Git LFS)")
        options = ort.SessionOptions()
        options.intra_op_num_threads = settings.ort_threads
        options.inter_op_num_threads = 1
        self.session = ort.InferenceSession(
            str(model), sess_options=options, providers=["CPUExecutionProvider"]
        )
        inputs, outputs = self.session.get_inputs(), self.session.get_outputs()
        if (
            len(inputs) != 1
            or inputs[0].name != "input"
            or inputs[0].shape[1:] != [3, 224, 224]
            or inputs[0].type != "tensor(float)"
            or len(outputs) != 1
            or outputs[0].name != "logits"
            or outputs[0].shape[1:] != [len(self.labels)]
            or outputs[0].type != "tensor(float)"
        ):
            raise ValueError("Unexpected ONNX interface")

    def info(self):
        return dict(
            model_version=self.version,
            labels=self.labels,
            input_size=self.spec.center_crop,
            preprocess=self.spec.model_dump(exclude_defaults=True),
            dummy=False,
        )

    def predict(self, data, content_type):
        tensor = preprocess(decode(data, content_type), self.spec)
        start = time.perf_counter()
        logits = self.session.run(["logits"], {"input": tensor})[0][0]
        elapsed = (time.perf_counter() - start) * 1000
        if logits.shape != (len(self.labels),) or not np.isfinite(logits).all():
            raise ValueError("Non-finite or malformed logits")
        probabilities = np.exp((logits - logits.max()) / self.temperature)
        probabilities /= probabilities.sum()
        indices = np.argsort(-probabilities, kind="stable")[:3]
        result = dict(
            label=self.labels[indices[0]],
            confidence=float(probabilities[indices[0]]),
            top_k=[dict(label=self.labels[i], p=float(probabilities[i])) for i in indices],
            model_version=self.version,
            inference_ms=elapsed,
        )
        if self.confidence_threshold is not None:
            result["confidence_threshold"] = self.confidence_threshold
        return result
