"""Read-only local training inventory; no ML imports."""
import importlib.util
import json
import shutil
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
print(json.dumps({
    "python": sys.executable,
    "packages": {name: bool(importlib.util.find_spec(name)) for name in (
        "torch", "torchvision", "numpy", "PIL", "imagehash", "matplotlib",
        "sklearn", "onnx", "onnxruntime", "jsonschema", "tzdata")},
    "disk_free_gb": round(shutil.disk_usage(ROOT).free / 1024**3, 2),
    "raw_present": (ROOT / "ml/data/raw").is_dir(),
}, indent=2))
