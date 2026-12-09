"""Build a reproducible fruit-count train/validation/test manifest with capture embargoes."""

import argparse
from collections import Counter, defaultdict
from contextlib import ExitStack
import hashlib
import io
import json
import os
from pathlib import Path
import re
import sys
import zipfile

from PIL import Image, ImageOps

ROOT = Path(__file__).resolve().parent
ML = ROOT.parents[1]
RAW = ML / "data/raw/expansion-20261123"
PREVIOUS = ROOT.parent / "fruit20261103"
PREVIOUS_CALIBRATION = ROOT / "data/calibration-verified/manifest.json"
SEED = "fruit-expanded-20261123"
ROTATED_OR_FLIPPED = re.compile(r"_(?:rotated|flipped|original)(?:_[a-z0-9]+)*")
DATE = re.compile(r"20[12][0-9][01][0-9][0-3][0-9]")
PV_GROUP = ML / "data/raw/plantvillage/leaf-map.json"


def digest(data):
    return hashlib.sha256(data).hexdigest()


def file_digest(path):
    with path.open("rb") as src:
        return hashlib.file_digest(src, "sha256").hexdigest()


def ordered(value):
    return digest(f"{SEED}:{value}".encode())


def read_rows(path):
    return [json.loads(line) for line in path.read_text(encoding="utf-8").splitlines()]


def capture(row):
    source = row["source"]
    origin = row["origin"].lower()
    if source == "greenhouse":
        return "greenhouse:archive"
    if source == "openfield_bd":
        return "openfield_bd:" + DATE.search(origin)[0]
    prefix, name = origin.split("__", 1)
    name = ROTATED_OR_FLIPPED.split(name, maxsplit=1)[0]
    name = re.sub(r"(?:[_-](?:jpg|jpeg|png))+$", "", name)
    if prefix in {"cnv", "sx"}:
        return f"unified:{prefix}:sequence"
    if prefix == "def" and name.startswith("frame"):
        return "unified:def:video"
    if prefix == "srt":
        date = DATE.search(re.sub(r"(?<=\d)-(?=\d)", "", name))
        return "unified:srt:" + (date[0] if date else "undated")
    if prefix == "pap":
        date = DATE.search(re.sub(r"(?<=\d)-(?=\d)", "", name))
        if date:
            return "unified:pap:" + date[0]
        if name.startswith("img"):
            return "unified:pap:undated-camera"
        return "unified:pap:undated-produce"
    return f"unified:{prefix}:{name.rstrip('_-')}"


def fingerprint(image):
    pixels = image.convert("L").resize((9, 8), Image.Resampling.LANCZOS).tobytes()
    return sum((pixels[y * 9 + x] > pixels[y * 9 + x + 1]) << (8 * y + x) for y in range(8) for x in range(8))


def descriptors(image):
    thumb = image.convert("L")
    thumb.thumbnail((96, 96), Image.Resampling.LANCZOS)
    yield fingerprint(thumb)
    for method in Image.Transpose:
        yield fingerprint(thumb.transpose(method))


class Fingerprints:
    def __init__(self):
        self.parts = defaultdict(set)
        self.exact = set()

    def add(self, sha, image):
        self.exact.add(sha)
        for h in descriptors(image):
            for i in range(4):
                self.parts[i, (h >> (16 * i)) & 65535].add(h)

    def contains(self, sha, image):
        h = next(descriptors(image))
        return sha in self.exact or any(
            (h ^ old).bit_count() <= 3
            for i in range(4)
            for old in self.parts.get((i, (h >> (16 * i)) & 65535), ())
        )


def prior_rows(kaggle):
    manifest = json.loads(PREVIOUS_CALIBRATION.read_text(encoding="utf-8"))
    for collection in (
        ROOT / "data/calibration-verified/images",
        PREVIOUS / "data/raw-regression",
        PREVIOUS / "data/canonical512",
        PREVIOUS / "data/agrob",
        ML / "data/raw/plantdoc/test",
    ):
        for path in sorted(collection.rglob("*")):
            if path.suffix.lower() in {".jpg", ".jpeg", ".png"}:
                yield path.read_bytes()
    for row in manifest:
        for key in ("path", "raw_path", "source_path"):
            if not row.get(key):
                continue
            for base in (ROOT, PREVIOUS, ML, ML.parent):
                path = base / row[key]
                if path.is_file():
                    yield path.read_bytes()
                    break
    with zipfile.ZipFile(kaggle) as archive:
        for name in archive.namelist():
            if name.endswith(".png"):
                yield archive.read(name)


def plantvillage_group(path, metadata):
    groups = metadata.get(path.stem.lower().split("___")[-1].strip(), [])
    return f"plantvillage:{groups[0]}" if len(groups) == 1 else None


def negatives():
    metadata = json.loads(PV_GROUP.read_text(encoding="utf-8"))
    previous = json.loads(PREVIOUS_CALIBRATION.read_text(encoding="utf-8"))
    old_groups = {plantvillage_group(Path(row["source_path"]), metadata) for row in previous if row["kind"] == "leaf_only"}
    db = defaultdict(list)
    for row in read_rows(RAW / "bangladesh-leaf-index.jsonl"):
        if not row["old_match"] and row["role"] == "field_training_candidate":
            db[row["label"]].append(row)
    review_pool = [row for label in sorted(db) for row in sorted(
        db[label], key=lambda x: digest(("fruit-expanded-negative-" + x["sha256"]).encode())
    )[:24]]
    # Whole source assigned to train. All 120 preselected images were screened
    # blind to detector outputs and show detached tomato leaves without fruit.
    if len(review_pool) != 120 or digest("".join(x["sha256"] for x in review_pool).encode()) != REVIEWED_POOL_SHA:
        raise ValueError("source identities differ from the 120 visually screened Bangladesh images")
    for row in review_pool:
        yield dict(source="bangladesh_detached_leaf", path=row["path"], group="bangladesh_detached_leaf:archive",
                   split="train", sha256=row["sha256"], source_split="screened_negative", boxes=0)
    for category in sorted(PV_GROUP.parent.glob("Tomato*")):
        specimen_paths = {}
        for path in sorted(category.iterdir(), key=lambda p: ordered(p.name)):
            group = plantvillage_group(path, metadata)
            if group and group not in old_groups and path.suffix.lower() in {".jpg", ".jpeg", ".png"}:
                specimen_paths.setdefault(group, path)
        paths = list(specimen_paths.items())[:16]
        for i, (group, path) in enumerate(paths):
            data = path.read_bytes()
            yield dict(source="plantvillage", path=path.relative_to(ML).as_posix(), group=group,
                       split="val" if i < 8 else "test", sha256=digest(data),
                       source_split="isolated_leaf_specimen", boxes=0)


def source_payloads(rows):
    with ExitStack() as stack:
        archives = {src: stack.enter_context(zipfile.ZipFile(RAW / f"{src}.zip")) for src in ("unified", "greenhouse")}
        shards = defaultdict(dict)
        for row in rows:
            source = row["source"]
            if source in archives:
                archive = archives[source]
                yield row, archive.read(row["path"]), archive.read(row["label"])
            elif source == "openfield_bd":
                shards[row["path"]][row["row"]] = row
            else:
                yield row, (ML / row["path"]).read_bytes(), None
        if not shards:
            return
        sys.path.insert(0, str(ROOT / "data/deps"))
        import pyarrow.parquet as pq
        for file, wanted in sorted(shards.items()):
            i = 0
            for batch in pq.ParquetFile(RAW / "tomato_adaptive_yolov8_detection" / file).iter_batches(batch_size=4):
                for record in batch.to_pylist():
                    if i in wanted:
                        yield wanted[i], record["image"]["bytes"], record["objects"]["bbox"]
                    i += 1


def target_boxes(source, labels, size):
    if source == "openfield_bd":
        w, h = size
        corners = ((x / w, y / h, (x + bw) / w, (y + bh) / h) for x, y, bw, bh in labels)
    elif labels is None:
        return []
    else:
        yolo = [tuple(map(float, line.split()[1:])) for line in labels.decode("utf-8-sig").splitlines() if line.strip()]
        corners = ((x - w / 2, y - h / 2, x + w / 2, y + h / 2) for x, y, w, h in yolo)
    boxes = []
    for box in corners:
        a, b, c, d = [min(1, max(0, v)) for v in box]
        if not (a < c and b < d):
            raise ValueError(f"box entirely outside annotated image: {source} {size} {box!r}")
        boxes.append([a, b, c, d])
    return boxes


def plans(rows):
    valid = [r for r in rows if r["valid"]]
    for row in valid:
        row["group"] = capture(row)
    val_groups = {r["group"] for r in valid if r["source_split"] in {"valid", "val"}}
    test_groups = {r["group"] for r in valid if r["source_split"] in {"test", "holdout"}}
    stages = defaultdict(list)
    rejected = Counter()
    for row in valid:
        group = row["group"]
        stage = row["source_split"]
        if stage in {"test", "holdout"}:
            split = "test"
        elif stage in {"valid", "val"}:
            split = "val" if group not in test_groups else "embargo"
        elif row["role"] == "train_candidate" and row["source"] == "openfield_bd" and group not in test_groups:
            # All photos from the validation-only date form one never-trained capture group.
            split = "val"
        elif row["role"] in {"train_candidate", "needs_capture_split"} and group not in val_groups | test_groups:
            # Upstream transformed images of unknown ancestry cannot establish a train-time identity.
            if row["source"] == "unified" and (re.search(r"__(?:augmented|un-)", row["origin"]) or
                                                re.search(r"_(?:rotated|flipped)", row["origin"])):
                rejected["unknown_or_transformed_origin"] += 1
                continue
            split = "train"
        else:
            rejected["capture_embargo_or_index_exclusion"] += 1
            continue
        row["split"] = split
        stages[split].append(row)
    for row in negatives():
        stages[row["split"]].append(row)
    return stages, rejected


def label_text(boxes):
    return "".join(f"0 {(a + c) / 2:.8f} {(b + d) / 2:.8f} {c - a:.8f} {d - b:.8f}\n" for a, b, c, d in boxes)


def build(run, kaggle):
    raw_index = RAW / "fruit-archive-index.jsonl"
    rows = read_rows(raw_index)
    stages, rejected = plans(rows)
    if run.exists():
        raise FileExistsError(run)
    run.mkdir(parents=True)
    protection = Fingerprints()
    for data in prior_rows(kaggle):
        with Image.open(io.BytesIO(data)) as image:
            protection.add(digest(data), image)
    prior_count = len(protection.exact)
    manifest = []
    for split in ("test", "embargo", "val", "train"):
        # Apply the test/protected validation fingerprints before sampling any train image.
        # Embargoed official validation images still guard the training data.
        same_split = Fingerprints()
        for row, data, labels in source_payloads(stages[split]):
            if digest(data) != row["sha256"]:
                raise ValueError(f"source image changed: {row['path']}")
            with Image.open(io.BytesIO(data)) as original:
                image = original.convert("RGB") if labels is not None else ImageOps.exif_transpose(original).convert("RGB")
            matches_protection = protection.contains(row["sha256"], image)
            if split == "embargo":
                protection.add(row["sha256"], image)
                continue
            if matches_protection and (split != "test" or row["source_split"] not in {"holdout", "test"}):
                rejected[f"{split}_matches_prior_or_higher_split"] += 1
                continue
            if same_split.contains(row["sha256"], image) and row["source_split"] not in {"holdout", "test"}:
                rejected[f"{split}_near_copy_same_split"] += 1
                continue
            boxes = target_boxes(row["source"], labels, image.size)
            if len(boxes) != row["boxes"]:
                raise ValueError(f"annotation count changed: {row['path']}")
            tag = f"{row['source']}-{row['sha256'][:24]}"
            path = Path("images", split, f"{tag}.jpg")
            # Preserve full annotated field of view and aspect ratio for both detectors.
            image.thumbnail((960, 960), Image.Resampling.LANCZOS)
            destination = run / path
            destination.parent.mkdir(parents=True, exist_ok=True)
            image.save(destination, quality=94)
            rendered_sha = file_digest(destination)
            label = run / "labels" / split / f"{tag}.txt"
            label.parent.mkdir(parents=True, exist_ok=True)
            label.write_text(label_text(boxes), encoding="ascii")
            manifest.append(dict(row, id=tag, image=path.as_posix(), image_sha256=rendered_sha, boxes=boxes))
            with Image.open(io.BytesIO(data)) as original:
                same_split.add(row["sha256"], original)
        # Union into the protection index without retaining decoded image payloads.
        protection.exact.update(same_split.exact)
        for key, hashes in same_split.parts.items():
            protection.parts[key].update(hashes)
        print(split, sum(r["split"] == split for r in manifest), flush=True)
    memberships = defaultdict(set)
    for row in manifest:
        for key in ("group", "sha256", "image_sha256"):
            memberships[key, row[key]].add(row["split"])
    collisions = [(key, value) for key, value in memberships.items() if len(value) > 1]
    if collisions:
        raise ValueError(f"cross-split collision: {collisions[:3]}")
    for split in ("train", "val", "test"):
        assert {bool(r["boxes"]) for r in manifest if r["split"] == split} == {False, True}
    (run / "split.json").write_text(json.dumps(manifest, indent=2), encoding="utf-8")
    totals = Counter((r["split"], r["source"], "fruit" if r["boxes"] else "negative") for r in manifest)
    counts = {"/".join(k): n for k, n in sorted(totals.items())}
    report = dict(counts=counts, raw_index_sha256=file_digest(raw_index), old_images_protected=prior_count,
                  kaggle_archive_sha256=file_digest(kaggle), cross_split_exact_or_capture_groups=0,
                  d4_dhash_hamming_radius=3, excluded=dict(rejected), code_sha256=file_digest(Path(__file__)),
                  manifest_sha256=file_digest(run / "split.json"))
    (run / "split-audit.json").write_text(json.dumps(report, indent=2), encoding="utf-8")
    (run / "dataset.yaml").write_text(
        f"path: {run.as_posix()}\ntrain: images/train\nval: images/val\ntest: images/test\nnames: [tomato]\n",
        encoding="utf-8",
    )
    print(json.dumps(report), flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("run", type=Path)
    parser.add_argument("--kaggle", type=Path, default=Path(os.environ["TEMP"]) / "smartgarden-tomato-audit-20261123/kaggle.zip")
    args = parser.parse_args()
    # SHA256 of the ordered list of reviewed source content hashes.
    REVIEWED_POOL_SHA = "c7d760bf827edf15b72b4a880d163c0e4c3d61e4a541b00c01825b88b071a73b"
    build(args.run.resolve(), args.kaggle.resolve())
