"""Bounded public source snapshots; never imports/downloads executable weights.

The optional --agrob flag uses the manager's <=150 MB public-data grant.
Each file is created exclusively and never overwritten. Failed partials stay
as .partial evidence; no silent retry replaces them.
"""
import argparse
import hashlib
import json
import urllib.request
from datetime import datetime, timezone
from pathlib import Path

ROOT = Path(__file__).resolve().parent
SOURCES = [
    ("agrob-record.json", "https://zenodo.org/api/records/5596799", 1_000_000),
    ("candidate-hf-api.json", "https://huggingface.co/api/models/afeefaazam/tomato-ripeness-detector/revision/318c3e91578a748fa7020da80cbef00a357002e3", 1_000_000),
    ("candidate-hf-card.md", "https://huggingface.co/afeefaazam/tomato-ripeness-detector/raw/318c3e91578a748fa7020da80cbef00a357002e3/README.md", 100_000),
    ("baseline-train-Dockerfile.txt", "https://raw.githubusercontent.com/DavidAtRedpine/LaboroTomatoYoloV8/418fe0c8315a794916525978163fe5711cf68de7/Dockerfile", 100_000),
    ("baseline-data-converter.py.txt", "https://raw.githubusercontent.com/DavidAtRedpine/LaboroTomatoYoloV8/418fe0c8315a794916525978163fe5711cf68de7/get_tomato_dataset.py", 100_000),
    ("baseline-data.yaml.txt", "https://raw.githubusercontent.com/DavidAtRedpine/LaboroTomatoYoloV8/418fe0c8315a794916525978163fe5711cf68de7/data.yaml", 100_000),
]


def fetch(name, url, limit):
    target = ROOT / "sources" / name
    if target.exists():
        raise FileExistsError(target)
    target.parent.mkdir(parents=True, exist_ok=True)
    partial = target.with_name(target.name + ".partial")
    sha, md5, size = hashlib.sha256(), hashlib.md5(), 0
    with urllib.request.urlopen(urllib.request.Request(url, headers={"User-Agent": "SmartGarden-Noncommercial-Fruit-Audit/1"}), timeout=45) as response:
        if response.headers.get("Content-Length") and int(response.headers["Content-Length"]) > limit:
            raise ValueError("source exceeds download grant")
        with partial.open("xb") as output:
            while chunk := response.read(1024 * 1024):
                size += len(chunk)
                if size > limit:
                    raise ValueError("source exceeds download grant")
                output.write(chunk)
                sha.update(chunk)
                md5.update(chunk)
    # rename has no replace semantics on Windows; pre-existing source stays intact.
    partial.rename(target)
    record = {"url": url, "file": str(target.relative_to(ROOT)).replace("\\", "/"), "bytes": size,
              "sha256": sha.hexdigest(), "md5": md5.hexdigest(), "fetched_utc": datetime.now(timezone.utc).isoformat(), "modifications": "none"}
    with target.with_name(target.name + ".provenance.json").open("x", encoding="utf-8") as f:
        json.dump(record, f, indent=2)
    print(json.dumps(record))
    return record


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--agrob", action="store_true")
    args = parser.parse_args()
    for source in SOURCES:
        fetch(*source)
    if args.agrob:
        metadata = json.loads((ROOT / "sources/agrob-record.json").read_text(encoding="utf-8"))
        assert metadata["metadata"]["license"]["id"] == "cc-by-4.0"
        file = metadata["files"][0]
        assert file["size"] == 136_994_019 and file["checksum"] == "md5:890666716924415720f073b06a9a02a3"
        record = fetch("Dataset-Greenhouse_Tomato_AgRob.zip", file["links"]["self"], file["size"])
        assert record["bytes"] == file["size"] and "md5:" + record["md5"] == file["checksum"]


if __name__ == "__main__":
    main()
