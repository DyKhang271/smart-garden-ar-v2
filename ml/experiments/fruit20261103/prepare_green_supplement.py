"""Four bright green-fruit crop candidates, selected before inference.

The first four dark crop candidates remain preserved but are excluded because
independent review could not establish exhaustive visible-fruit labels.
"""
import hashlib
import io
import json
from pathlib import Path
from xml.etree import ElementTree as ET

from PIL import Image

from prepare_regression import ROOT, canonical, write


def main():
    candidates = json.loads((ROOT / "canonical-candidates.json").read_text(encoding="utf-8"))
    template = next(r for r in candidates if r["id"].startswith("agrob-positive"))
    records = []
    # Fixed pre-score frame IDs, already sampled in candidate-index. Pick the
    # largest fully-inside-image unripe reference; manually label the whole crop.
    for i, frame in enumerate(("0068", "0088", "0128", "0239")):
        stem = "tomates_2020-08-06-11-35-15_side_" + frame
        source = ROOT / "data/agrob" / (stem + ".jpg")
        annotation = ET.parse(source.with_name(source.name + ".xml")).getroot()
        objects = [o for o in annotation.findall("object") if o.findtext("name") == "unriped"]
        def coords(o):
            return [float(o.findtext("bndbox/" + k)) for k in ("xmin", "ymin", "xmax", "ymax")]
        objects = [o for o in objects if 75 < (coords(o)[0] + coords(o)[2]) / 2 < 1205 and 75 < (coords(o)[1] + coords(o)[3]) / 2 < 645]
        target = max(objects, key=lambda o: (coords(o)[2] - coords(o)[0]) * (coords(o)[3] - coords(o)[1]))
        a, b, c, d = coords(target)
        edge = max(150, round(max(c - a, d - b) * 2))
        left, top = max(0, min(1280 - edge, round((a + c - edge) / 2))), max(0, min(720 - edge, round((b + d - edge) / 2)))
        crop = [left, top, left + edge, top + edge]
        name = "agrob-positive-green-supplement-" + str(i)
        raw = source.read_bytes()
        raw_path = ROOT / "data/raw-regression" / (name + ".jpg")
        write(raw_path, raw)
        data = canonical(raw, crop)
        out = ROOT / "data/canonical512" / (name + ".png")
        write(out, data)
        r = {**template, "id": name, "path": out.relative_to(ROOT).as_posix(), "sha256": hashlib.sha256(data).hexdigest(),
             "raw_path": raw_path.relative_to(ROOT).as_posix(), "raw_sha256": hashlib.sha256(raw).hexdigest(), "crop_xyxy_pixels": crop,
             "source_path": "Dataset-Greenhouse_Tomato_AgRob/JPEGImages/" + source.name,
             "annotation_source_path": "Dataset-Greenhouse_Tomato_AgRob/Annotations/" + stem + ".xml", "boxes": None,
             "annotation_status": "AWAITING_MANUAL_EXHAUSTIVE_GT"}
        records.append(r)
    write(ROOT / "green-supplement-candidates.json", json.dumps(records, indent=2).encode())
    print(json.dumps([{"id": r["id"], "crop": r["crop_xyxy_pixels"], "source": r["source_path"]} for r in records]))


if __name__ == "__main__":
    main()
