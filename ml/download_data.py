"""Download pinned public upstream archives; extract only original tomato images."""
import hashlib
import json
import shutil
import urllib.request
import urllib.parse
import zipfile
import time
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

ROOT = Path(__file__).resolve().parent
SOURCES = {
    "plantvillage": {
        "revision": "9e97599868962bd0079b8db4b7f1efa9185fa1e7",
        "url": "https://huggingface.co/datasets/mohanty/PlantVillage/resolve/9e97599868962bd0079b8db4b7f1efa9185fa1e7/data.zip",
        "license": "CC-BY-SA-3.0",
    },
    "plantdoc": {
        "revision": "5467f6012d78d1c446145d5f582da6096f852ae8",
        "url": "https://codeload.github.com/pratikkayal/PlantDoc-Dataset/zip/5467f6012d78d1c446145d5f582da6096f852ae8",
        "license": "CC-BY-4.0 (upstream LICENSE.txt; internet-scraped image rights caveat)",
    },
}


def fetch(url, target):
    target.parent.mkdir(parents=True, exist_ok=True)
    for attempt in range(3):
        try:
            partial = target.with_name(target.name + ".part")
            with urllib.request.urlopen(url, timeout=90) as src, partial.open("wb") as dst:
                shutil.copyfileobj(src, dst, length=1024 * 1024)
            partial.replace(target)
            return
        except (OSError, TimeoutError):
            if attempt == 2:
                raise
            time.sleep(2 ** attempt)


def safe_plantdoc_path(upstream_path):
    parts = upstream_path.split("/")
    if len(parts) != 3 or parts[0] not in ("train", "test") or not parts[1].startswith("Tomato"):
        raise ValueError("Unexpected upstream path")
    if any(part in (".", "..") for part in parts):
        raise ValueError("Unsafe upstream path")
    filename = hashlib.sha256(upstream_path.encode()).hexdigest() + Path(parts[-1]).suffix.lower()
    return Path(parts[0]) / parts[1] / filename


def verified_blob(url, target, expected):
    for attempt in range(2):
        if not target.exists() or attempt:
            fetch(url, target)
        data = target.read_bytes()
        blob = hashlib.sha1(f"blob {len(data)}\0".encode() + data).hexdigest()
        if blob == expected:
            return data
    raise ValueError("PlantDoc Git blob mismatch after redownload")


def download_plantdoc(info):
    print("Checking/downloading pinned PlantDoc tomato blobs (746 images)...", flush=True)
    rev = info["revision"]
    api = f"https://api.github.com/repos/pratikkayal/PlantDoc-Dataset/git/trees/{rev}?recursive=1"
    with urllib.request.urlopen(api, timeout=60) as src:
        tree = json.load(src)
    if tree.get("truncated"):
        raise ValueError("Truncated upstream tree")
    base = f"https://raw.githubusercontent.com/pratikkayal/PlantDoc-Dataset/{rev}/"
    target = ROOT / "data/raw/plantdoc"
    selected = [x for x in tree["tree"] if x["type"] == "blob" and
                x["path"].lower().startswith(("train/tomato", "test/tomato")) and
                Path(x["path"]).suffix.lower() in (".jpg", ".jpeg", ".png")]
    if len(selected) != 746:
        raise ValueError("Pinned PlantDoc tree must contain exactly 746 tomato images")

    def one(entry):
        out = target / safe_plantdoc_path(entry["path"])
        data = verified_blob(base + urllib.parse.quote(entry["path"]), out, entry["sha"])
        return dict(upstream=entry["path"], local=out.relative_to(ROOT).as_posix(),
                    git_blob_sha1=entry["sha"], sha256=hashlib.sha256(data).hexdigest())

    with ThreadPoolExecutor(max_workers=8) as pool:
        files = list(pool.map(one, selected))
    fetch(base + "LICENSE.txt", target / "LICENSE.txt")
    manifest = ROOT / "artifacts/plantdoc_files.json"
    manifest.parent.mkdir(parents=True, exist_ok=True)
    manifest.write_text(json.dumps(files, indent=2), encoding="utf-8")
    info.update(tree_url=api, tree_sha=tree["sha"], extracted_images=len(files),
                manifest_sha256=hashlib.sha256(manifest.read_bytes()).hexdigest(),
                folders=sorted({"/".join(x["path"].split("/")[:2]) for x in selected}))
    print("plantdoc", len(files), "all git blobs verified", flush=True)
    return "plantdoc", info


def download(name):
    info = dict(SOURCES[name])
    if name == "plantdoc":
        return download_plantdoc(info)
    archive = ROOT / "data" / "downloads" / f"{name}.zip"
    archive.parent.mkdir(parents=True, exist_ok=True)
    if not archive.exists():
        print("Downloading PlantVillage archive (2.2 GB); extracting tomato color only...", flush=True)
        partial = archive.with_suffix(".partial")
        fetch(info["url"], partial)
        partial.rename(archive)
    with archive.open("rb") as f:
        info["sha256"] = hashlib.file_digest(f, "sha256").hexdigest()
    expected = "fba30c6a7965e49be94b47a62f8aff6cfb1c35c27f475f22092b56db41745e84"
    if info["sha256"] != expected:
        fetch(info["url"], archive)
        with archive.open("rb") as f:
            info["sha256"] = hashlib.file_digest(f, "sha256").hexdigest()
        if info["sha256"] != expected:
            raise ValueError("Pinned PV archive SHA256 mismatch after redownload")
    target = ROOT / "data" / "raw" / name
    count = 0
    with zipfile.ZipFile(archive) as z:
        # Inspect paths, do not infer class spellings from third-party mappings.
        info["archive_roots"] = sorted({"/".join(n.split("/")[:3]) for n in z.namelist()})
        for member in z.infolist():
            parts = Path(member.filename).parts
            out = None
            if name == "plantvillage" and "color" in parts:
                i = parts.index("color")
                if len(parts) == i + 3 and parts[i + 1].startswith("Tomato"):
                    out = target.joinpath(*parts[i + 1:])
            if out and Path(member.filename).suffix.lower() in (".jpg", ".jpeg", ".png"):
                out.parent.mkdir(parents=True, exist_ok=True)
                with z.open(member) as src, out.open("wb") as dst:
                    shutil.copyfileobj(src, dst)
                count += 1
    info["extracted_images"] = count
    if count != 18160:
        raise ValueError(f"Expected 18160 pinned PV tomato images, got {count}")
    info["folders"] = sorted(str(p.relative_to(target)).replace("\\", "/") for p in target.rglob("*") if p.is_dir())
    leaf_url = "https://raw.githubusercontent.com/spMohanty/PlantVillage-Dataset/7f7ecc7e1eaca78107e3affe7cb5abd9427e139a/leaf_grouping/leaf-map.json"
    fetch(leaf_url, target / "leaf-map.json")
    info["leaf_map_url"] = leaf_url
    info["leaf_map_sha256"] = hashlib.sha256((target / "leaf-map.json").read_bytes()).hexdigest()
    print(name, count, info["sha256"], flush=True)
    return name, info


if __name__ == "__main__":
    with ThreadPoolExecutor(max_workers=2) as pool:
        results = dict(pool.map(download, SOURCES))
    (ROOT / "artifacts").mkdir(exist_ok=True)
    (ROOT / "artifacts" / "provenance.json").write_text(json.dumps(results, indent=2), encoding="utf-8")
