"""One-shot paired evaluation on the author-labelled andrewmvd/tomato-detection archive.

Use the ZIP downloaded via Kaggle API v1. Select by filename hash before inference.
Usage: python external_audit.py ARCHIVE FROZEN_POLICY_JSON OUTPUT_JSON
"""
import argparse
import hashlib
import io
import json
import statistics
import xml.etree.ElementTree as ET
import zipfile
from collections import Counter
from pathlib import Path

from PIL import Image

from reflection import cpu_session, predict
from evaluation import iou

ARCHIVE_SHA = "25abc49469020fadfdd1dd288dd67aed300d1834f6ae4067eaf53e7a2d9f872f"
SAMPLE = 100


def square_capture(archive, name, image_paths):
    annotation = ET.fromstring(archive.read(name))
    with Image.open(io.BytesIO(archive.read(image_paths[annotation.findtext("filename")]))) as image:
        w, h = image.size
        assert (w, h) == tuple(int(annotation.findtext("size/" + axis)) for axis in ("width", "height"))
        side = min(w, h)
        x, y = (w - side) // 2, (h - side) // 2
        capture = image.convert("RGB").crop((x, y, x + side, y + side)).resize((512, 512), Image.Resampling.BILINEAR)
    boxes = []
    for obj in annotation.findall("object"):
        assert obj.findtext("name").strip().lower() == "tomato"
        # Pascal VOC uses 1-based inclusive corners; clip partial fruit at the camera crop.
        a, b, c, d = [float(obj.findtext("bndbox/" + key)) for key in ("xmin", "ymin", "xmax", "ymax")]
        a, b = max(0, a - 1 - x), max(0, b - 1 - y)
        c, d = min(side, c - x), min(side, d - y)
        if c > a and d > b:
            boxes.append([v / side for v in (a, b, c, d)])
    return capture, boxes


def score(predictions, boxes):
    unmatched = set(range(len(boxes)))
    for detection in sorted(predictions, key=lambda row: -row["score"]):
        overlap, index = max(((iou(detection["box"], boxes[i]), i) for i in unmatched), default=(-1, -1))
        if overlap >= .5:
            unmatched.remove(index)
    tp = len(boxes) - len(unmatched)
    return dict(tp=tp, fp=len(predictions) - tp, fn=len(unmatched), absolute_error=abs(len(predictions) - len(boxes)))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for arg in ("archive", "policy", "output"):
        parser.add_argument(arg, type=Path)
    args = parser.parse_args()
    if args.output.exists():
        raise FileExistsError(args.output)
    with args.archive.open("rb") as data:
        if hashlib.file_digest(data, "sha256").hexdigest() != ARCHIVE_SHA:
            raise ValueError("Unexpected upstream ZIP")
    policy_bytes = args.policy.read_bytes()
    policy = json.loads(policy_bytes)
    session = cpu_session()
    rows = []
    with zipfile.ZipFile(args.archive) as archive:
        names = sorted((n for n in archive.namelist() if n.endswith(".xml")), key=lambda s: hashlib.sha256(s.encode()).digest())[:SAMPLE]
        image_paths = {Path(n).name: n for n in archive.namelist() if n.endswith(".png")}
        for name in names:
            capture, boxes = square_capture(archive, name, image_paths)
            baseline, candidate, durations = predict(session, capture, policy)
            rows.append(dict(name=name, n=len(boxes), baseline=score(baseline, boxes), candidate=score(candidate, boxes), seconds=durations))
    summary = {}
    for index, key in enumerate(("baseline", "candidate")):
        totals = Counter()
        for row in rows:
            totals.update(row[key])
        tp = totals["tp"]
        summary[key] = dict(**totals, precision=tp / (tp + totals["fp"]), recall=tp / (tp + totals["fn"]), mae=totals["absolute_error"]/len(rows),
                            median_forward_seconds=statistics.median(sum(r["seconds"][:index+1]) for r in rows))
    payload = dict(source="https://www.kaggle.com/datasets/andrewmvd/tomato-detection", archive_sha256=ARCHIVE_SHA,
                   code_sha256=hashlib.sha256(Path(__file__).with_name("reflection.py").read_bytes()).hexdigest(),
                   policy_sha256=hashlib.sha256(policy_bytes).hexdigest(), policy=policy, images=len(rows), summary=summary, rows=rows)
    with args.output.open("x", encoding="utf-8") as f:
        json.dump(payload, f, indent=2)
    print(json.dumps(summary))


if __name__ == "__main__":
    main()
