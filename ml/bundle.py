"""Allowlisted, portable source package; no credentials, raw data or environment."""
import hashlib
import io
import json
import zipfile
from pathlib import Path

REPO = Path(__file__).resolve().parent.parent


def source_files(repo=REPO):
    patterns = ("ml/*.py", "ml/configs/*.yaml", "ml/tests/*.py")
    files = {p.relative_to(repo).as_posix() for pattern in patterns for p in repo.glob(pattern)}
    files.update(("ml/requirements.txt", "ml/run_all.sh", "ml/README.md", "ml/DATASETS.md",
                  "ml/label_map.json", "ml/plantdoc_map.json",
                  "docs/contracts/labels.json", "docs/contracts/schemas/preprocess.json",
                  "docs/contracts/README.md"))
    return sorted(files)


def source_zip(repo=REPO):
    stream, manifest = io.BytesIO(), {}
    with zipfile.ZipFile(stream, "w", zipfile.ZIP_DEFLATED) as z:
        for name in source_files(repo):
            data = (repo / name).read_text(encoding="utf-8").replace("\r\n", "\n").encode("utf-8")
            manifest[name] = hashlib.sha256(data).hexdigest()
            info = zipfile.ZipInfo(name, date_time=(2026, 10, 16, 0, 0, 0))
            info.compress_type = zipfile.ZIP_DEFLATED
            z.writestr(info, data)
        info = zipfile.ZipInfo("source_manifest.json", date_time=(2026, 10, 16, 0, 0, 0))
        info.compress_type = zipfile.ZIP_DEFLATED
        z.writestr(info, json.dumps(manifest, indent=2))
    return stream.getvalue()


def verify_source(repo=REPO):
    manifest_path = repo / "source_manifest.json"
    if not manifest_path.exists():
        return None
    manifest = json.loads(manifest_path.read_text())
    for name, expected in manifest.items():
        if hashlib.sha256((repo / name).read_bytes()).hexdigest() != expected:
            raise ValueError(f"Portable source changed: {name}")
    return hashlib.sha256(manifest_path.read_bytes()).hexdigest()
