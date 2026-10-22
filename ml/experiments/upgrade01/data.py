"""Public, pinned data; reuse existing image/cache files READ ONLY."""
import csv
import hashlib
import io
import json
import shutil
import time
import urllib.parse
import urllib.request
import zipfile
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path


def file_sha(path):
    with Path(path).open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def write_json(path, value):
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(value, indent=2, ensure_ascii=False), encoding="utf-8")


def base_partitions():
    return {name: list(csv.DictReader(io.StringIO(text))) for name, text in BUNDLE["base_csv"].items()}


def fetch_public(url, path, maximum=2300000000):
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    partial = path.with_name(path.name + ".part")
    for attempt in range(3):
        try:
            with urllib.request.urlopen(url, timeout=120) as source, partial.open("wb") as target:
                size = 0
                while True:
                    chunk = source.read(1024*1024)
                    if not chunk:
                        break
                    size += len(chunk)
                    if size > maximum:
                        raise ValueError("Public download exceeds declared size budget")
                    target.write(chunk)
            partial.replace(path)
            return
        except (OSError, TimeoutError):
            if attempt == 2:
                raise
            time.sleep(2**attempt)


def locate_and_download():
    """Resolve only audited selected files; never mutate a reused raw directory."""
    base = base_partitions()
    rows = [r for records in base.values() for r in records]
    resolved, missing = {}, []
    roots = [CACHE] + [Path(root).parent for root in EXISTING_DATA_ROOTS]
    for row in rows:
        found = next((root/row["path"] for root in roots
                      if (root/row["path"]).is_file() and file_sha(root/row["path"]) == row["sha256"]), None)
        if found:
            resolved[row["path"]] = str(found.resolve())
        else:
            missing.append(row)
    pv_missing = [r for r in missing if "plantvillage/" in r["path"]]
    if pv_missing:
        info = BUNDLE["provenance"]["plantvillage"]
        choices = [CACHE/"data/downloads/plantvillage.zip"] + [Path(r)/"downloads/plantvillage.zip" for r in EXISTING_DATA_ROOTS]
        archive = next((p for p in choices if p.is_file() and file_sha(p) == info["sha256"]), None)
        if archive is None:
            archive = CACHE/"data/downloads/plantvillage.zip"
            print("Tải duy nhất archive PV gốc2.2GB; chỉ giải nén các ảnh thiếu.", flush=True)
            fetch_public(info["url"], archive)
            if file_sha(archive) != info["sha256"]:
                raise ValueError("Pinned PV archive SHA mismatch")
        with zipfile.ZipFile(archive) as source:
            for row in pv_missing:
                suffix = row["path"].split("data/raw/plantvillage/", 1)[1]
                target = CACHE/row["path"]
                target.parent.mkdir(parents=True, exist_ok=True)
                with source.open("raw/color/"+suffix) as src, target.open("wb") as dst:
                    shutil.copyfileobj(src, dst)
                if file_sha(target) != row["sha256"]:
                    raise ValueError("Audited PV file SHA mismatch")
                resolved[row["path"]] = str(target.resolve())
    pd_manifest = {r["local"]: r for r in BUNDLE["plantdoc_files"]}
    revision = BUNDLE["provenance"]["plantdoc"]["revision"]
    def pd_one(row):
        source = pd_manifest[row["path"]]
        original_split, folder, _ = source["upstream"].split("/", 2)
        if BUNDLE["plantdoc_map"][folder] != row["label"]:
            raise ValueError("Upstream class map mismatch")
        if original_split != ("test" if row["source"] == "plantdoc_test" else "train"):
            raise ValueError("PlantDoc membership mismatch")
        path = CACHE/row["path"]
        url = f"https://raw.githubusercontent.com/pratikkayal/PlantDoc-Dataset/{revision}/" + urllib.parse.quote(source["upstream"])
        fetch_public(url, path, maximum=20000000)
        data = path.read_bytes()
        if hashlib.sha256(data).hexdigest() != row["sha256"]:
            raise ValueError("Audited PlantDoc file SHA mismatch")
        if hashlib.sha1(f"blob {len(data)}\0".encode()+data).hexdigest() != source["git_blob_sha1"]:
            raise ValueError("Pinned PlantDoc Git blob mismatch")
        return row["path"], str(path.resolve())
    with ThreadPoolExecutor(max_workers=4) as pool:
        resolved.update(pool.map(pd_one, [r for r in missing if "plantdoc/" in r["path"]]))
    if len(resolved) != len(rows):
        raise ValueError("Incomplete audited raw image set")
    print("Ảnh đã kiểm SHA:", len(resolved), "(cache ngoài chỉ đọc)", flush=True)
    return resolved


def prepare_upgrade():
    import imagehash
    from PIL import Image
    base = base_partitions()
    resolved = locate_and_download()
    for records in base.values():
        for row in records:
            with Image.open(resolved[row["path"]]) as image:
                image.load()
                current = str(imagehash.phash(image.convert("RGB")))
            if current != row["phash"]:
                raise ValueError("pHash differs from audited baseline; investigate, never silently change split")
    partitions, audit = audited_partitions(base, seed=POLICY["split_seed"], radius=POLICY["dedup_hamming"])
    for name, records in partitions.items():
        write_json(OUT/"splits"/(name+".json"), records)
    # Preserve byte-for-byte original CSVs, including locked tests, as evidence.
    for name, text in BUNDLE["base_csv"].items():
        p = OUT/"splits/baseline"/(name+".csv")
        p.parent.mkdir(parents=True, exist_ok=True)
        p.write_bytes(text.encode())
    write_json(OUT/"data_audit.json", audit)
    write_json(OUT/"splits_identity.json", {n: canonical_hash(r) for n, r in partitions.items()})
    write_json(OUT/"data_sources.json", dict(provenance=BUNDLE["provenance"],
        baseline_csv_sha256=BUNDLE["base_csv_sha256"], reviewed_baseline_sha=BUNDLE["baseline_model_sha256"],
        pv_selected_from_reviewed_dedup=True, requested_images=sum(len(v) for v in base.values()),
        actual_field_images=0, raw_cache_reused_read_only=True))
    for name, records in partitions.items():
        print(name, len(records), audit["support"][name])
    return partitions, resolved
