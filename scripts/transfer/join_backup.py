"""Reassemble encrypted Release assets, verifying each part and final SHA256."""
import argparse
import hashlib
import json
from pathlib import Path


def join(manifest_path, output):
    manifest_path, output = Path(manifest_path).resolve(), Path(output).resolve()
    manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
    if output.exists():
        raise FileExistsError("Refusing to overwrite output.")
    parts = []
    # Check every part before creating the assembled archive.
    for part in manifest["parts"]:
        if Path(part["file"]).name != part["file"]:
            raise ValueError("Part must be a filename in the manifest directory.")
        path = manifest_path.parent / part["file"]
        h = hashlib.sha256()
        with path.open("rb") as source:
            for block in iter(lambda: source.read(1024 * 1024), b""):
                h.update(block)
        if path.stat().st_size != part["bytes"] or h.hexdigest() != part["sha256"]:
            raise ValueError("Part hash mismatch: " + path.name)
        parts.append(path)
    digest = hashlib.sha256()
    with output.open("xb") as target:
        for path in parts:
            with path.open("rb") as source:
                for block in iter(lambda: source.read(1024 * 1024), b""):
                    digest.update(block)
                    target.write(block)
    if output.stat().st_size != manifest["bytes"] or digest.hexdigest() != manifest["sha256"]:
        raise ValueError("Assembled archive hash mismatch; do not restore.")
    print(json.dumps({"assembled": output.name, "sha256": digest.hexdigest(), "verified": True}))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--manifest", required=True)
    parser.add_argument("--output", required=True)
    args = parser.parse_args()
    join(args.manifest, args.output)
