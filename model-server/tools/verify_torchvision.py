"""Run with ml/.venv Python: compare production preprocessing against torchvision."""

import io
import json
import sys
from pathlib import Path

import numpy as np
import torch
import torchvision
from PIL import Image, ImageOps
from torchvision import transforms

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "model-server"))
from app.inference import Preprocess, decode, preprocess  # noqa: E402


def main():
    spec = Preprocess.model_validate_json((ROOT / "ml/artifacts/release/preprocess.json").read_bytes())
    oracle = transforms.Compose(
        [
            transforms.Resize(spec.resize, interpolation=transforms.InterpolationMode.BILINEAR),
            transforms.CenterCrop(spec.center_crop),
            transforms.ToTensor(),
            transforms.Normalize(spec.mean, spec.std),
        ]
    )
    errors = []
    rng = np.random.default_rng(42)
    for width, height in ((281, 433), (433, 281), (256, 257), (257, 256), (64, 48), (224, 224), (799, 401)):
        raw = rng.integers(0, 256, (height, width, 3), dtype=np.uint8)
        source = Image.fromarray(raw)
        for orientation in (1, 6, 8):
            exif = Image.Exif()
            exif[274] = orientation
            data = io.BytesIO()
            source.save(data, format="JPEG", exif=exif)
            with Image.open(io.BytesIO(data.getvalue())) as image:
                expected = oracle(ImageOps.exif_transpose(image).convert("RGB")).numpy()[None]
            actual = preprocess(decode(data.getvalue(), "image/jpeg"), spec)
            error = float(np.max(np.abs(expected - actual)))
            assert error <= 1e-6, (width, height, orientation, error)
            errors.append(error)
    result = dict(
        cases=len(errors),
        max_tensor_error=max(errors),
        torch=torch.__version__,
        torchvision=torchvision.__version__,
        oracle="PIL bilinear Resize + CenterCrop + ToTensor/Normalize",
    )
    out = ROOT / "model-server/evidence/torchvision.json"
    out.parent.mkdir(exist_ok=True)
    out.write_text(json.dumps(result, indent=2), encoding="utf-8")
    print(json.dumps(result))


if __name__ == "__main__":
    main()
