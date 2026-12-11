"""Validate before contacting the model; store oriented RGB JPEG without EXIF metadata."""

import io
import logging
import warnings
from pathlib import Path

from PIL import Image, ImageOps, UnidentifiedImageError

from .errors import ApiError

MAX_BYTES = 5 * 1024 * 1024
MEDIA = {"image/jpeg": "JPEG", "image/png": "PNG"}


def decode(data, content_type):
    if len(data) > MAX_BYTES:
        raise ApiError(413, "FILE_TOO_LARGE", "Ảnh vượt quá 5 MB.")
    if content_type not in MEDIA:
        raise ApiError(415, "UNSUPPORTED_MEDIA", "Chỉ nhận ảnh JPEG hoặc PNG.")
    try:
        with warnings.catch_warnings():
            warnings.simplefilter("error", Image.DecompressionBombWarning)
            with Image.open(io.BytesIO(data)) as image:
                if image.format != MEDIA[content_type]:
                    raise ApiError(415, "UNSUPPORTED_MEDIA", "Nội dung ảnh không khớp loại khai báo.")
                w, h = image.size
                if max(w, h) > 8192 or w * h > 20_000_000 or max(w, h) > 32 * min(w, h):
                    raise ApiError(400, "INVALID_IMAGE", "Kích thước hoặc tỉ lệ ảnh không được hỗ trợ.")
                image.load()
                return ImageOps.exif_transpose(image).convert("RGB")
    except (
        UnidentifiedImageError,
        OSError,
        ValueError,
        Image.DecompressionBombError,
        Image.DecompressionBombWarning,
    ) as exc:
        raise ApiError(400, "INVALID_IMAGE", "Ảnh rỗng, hỏng hoặc không đọc được.") from exc


def require_diagnosis_detail(image):
    """Reject virtually flat captures before a closed-set model assigns a label."""
    sample = image.resize((64, 64), Image.Resampling.BOX)
    histogram = sample.histogram()
    pixels = sample.width * sample.height

    def percentile(channel, rank):
        cumulative = 0
        for value, count in enumerate(channel):
            cumulative += count
            if cumulative >= rank:
                return value
        return 255

    for start in (0, 256, 512):
        channel = histogram[start : start + 256]
        if percentile(channel, pixels * 0.98) - percentile(channel, pixels * 0.02) > 8:
            return
    raise ApiError(
        400,
        "INVALID_IMAGE",
        "Ảnh gần như một màu. Đưa một lá cà chua rõ vào khung và chụp lại dưới ánh sáng đều.",
    )


def save(image, root, now, identity):
    path = Path(root) / now.strftime("%Y/%m") / f"{identity}.jpg"
    created = False
    try:
        path.parent.mkdir(parents=True, exist_ok=True)
        with path.open("xb") as target:
            created = True
            image.save(target, format="JPEG", quality=95)
    except OSError as exc:
        if created:
            try:
                path.unlink(missing_ok=True)
            except OSError:
                logging.getLogger(__name__).warning("Failed to clean partial image id=%s", identity)
        raise ApiError(503, "IMAGE_STORE_UNAVAILABLE", "Kho ảnh chưa sẵn sàng.") from exc
    return path
