"""Freeze pre-score canonical image candidates, requiring manual positive labels.

512 square images approximate the saved app photograph dimensions; Pillow's
capture resize does not establish Graphics.Blit parity. Metadata preserves all
original sources and crop rectangles. Nothing is declared a blind holdout.
"""
import hashlib
import io
import json
import zipfile
from pathlib import Path
from xml.etree import ElementTree as ET

from PIL import Image

ROOT = Path(__file__).resolve().parent
REPO = ROOT.parents[2]


def write(path, payload):
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("xb") as output:
        output.write(payload)


def canonical(raw, crop):
    with Image.open(io.BytesIO(raw)) as image:
        image = image.convert("RGB").crop(crop).resize((512, 512), Image.Resampling.BILINEAR)
        output = io.BytesIO()
        image.save(output, format="PNG")
        return output.getvalue()


def main():
    records = []

    def add(name, raw, crop, source_meta, negative_kind=None):
        source_file = ROOT / "data/raw-regression" / (name + source_meta["extension"])
        write(source_file, raw)
        rendered = canonical(raw, crop)
        output_file = ROOT / "data/canonical512" / (name + ".png")
        write(output_file, rendered)
        records.append({"id": name, "path": output_file.relative_to(ROOT).as_posix(), "sha256": hashlib.sha256(rendered).hexdigest(),
                        "raw_path": source_file.relative_to(ROOT).as_posix(), "raw_sha256": hashlib.sha256(raw).hexdigest(),
                        "crop_xyxy_pixels": crop, "canonical_size": [512, 512], "transform": "RGB crop then Pillow BILINEAR resize512; not Unity capture parity proof",
                        **source_meta, "split": "development", "kind": negative_kind or "fruit",
                        "boxes": [] if negative_kind else None,
                        "annotation_status": "negative_raw_reviewed" if negative_kind else "AWAITING_MANUAL_EXHAUSTIVE_GT"})

    # Only source paths/hashes are read from packaged metadata; disease labels and
    # predictions play no role in choosing negatives or annotation.
    pv_metadata = json.loads((REPO / "ml/artifacts/release/sample_predictions.json").read_text(encoding="utf-8"))
    for item in pv_metadata:
        image = REPO / "ml/artifacts/release" / item["image"]
        raw = image.read_bytes()
        assert hashlib.sha256(raw).hexdigest() == item["sha256"]
        with Image.open(io.BytesIO(raw)) as photo:
            w, h = photo.size
        edge = min(w, h)
        add("pv-leaf-" + Path(item["image"]).name[:2], raw, [(w - edge) // 2, (h - edge) // 2, (w + edge) // 2, (h + edge) // 2],
            {"extension": ".jpg", "source": "https://github.com/spMohanty/PlantVillage-Dataset", "source_revision": "packaged-release-source-hash; see source-snapshots/plantvillage-provenance.json",
             "license": "CC-BY-SA-3.0", "source_path": item["source_path"], "capture_group": "pv-packaged-capture-unknown", "origin_group": "pv-packaged-capture-unknown", "near_duplicate_group": "pv-packaged-capture-unknown"}, "leaf_only")

    with zipfile.ZipFile(ROOT / "sources/Dataset-Greenhouse_Tomato_AgRob.zip") as archive:
        xmls = sorted(n for n in archive.namelist() if n.endswith(".xml"))
        all_annotations = [(name, ET.fromstring(archive.read(name))) for name in xmls]
        def image_raw(annotation):
            filename = annotation.findtext("filename")
            matches = [x for x in archive.namelist() if x.endswith("/" + filename)]
            assert len(matches) == 1
            return matches[0], archive.read(matches[0])
        def meta(member, xml):
            return {"extension": ".jpg", "source": "https://zenodo.org/records/5596799", "source_revision": "5596799; archive-sha256:c35d282373ac76ddc9889a8c300e5fc5b959462bb083fe77adcd7b0729c94766",
                    "license": "CC-BY-4.0", "source_path": member, "annotation_source_path": xml,
                    "capture_group": "agrob-farm-sequences-date-ambiguous", "origin_group": "agrob-farm-sequences-date-ambiguous", "near_duplicate_group": "agrob-farm-sequences-date-ambiguous"}
        for xml, annotation in all_annotations:
            if annotation.findall("object"):
                continue
            member, raw = image_raw(annotation)
            with Image.open(io.BytesIO(raw)) as im:
                w, h = im.size
            edge = min(w, h)
            add("agrob-bg-" + Path(member).stem.rsplit("_", 1)[1], raw, [(w - edge) // 2, (h - edge) // 2, (w + edge) // 2, (h + edge) // 2], meta(member, xml), "background")

        # Two early source frames per ripeness class, chosen before any model
        # output. Crops are positive close-up regressions, never fake negatives.
        for category in ("unriped", "breaking", "reddish", "riped"):
            chosen = []
            for xml, annotation in all_annotations:
                objects = [o for o in annotation.findall("object") if o.findtext("name") == category]
                if not objects:
                    continue
                target = max(objects, key=lambda o: (float(o.findtext("bndbox/xmax")) - float(o.findtext("bndbox/xmin"))) * (float(o.findtext("bndbox/ymax")) - float(o.findtext("bndbox/ymin"))))
                member, raw = image_raw(annotation)
                with Image.open(io.BytesIO(raw)) as im:
                    w, h = im.size
                a, b, c, d = (float(target.findtext("bndbox/" + k)) for k in ("xmin", "ymin", "xmax", "ymax"))
                edge = min(min(w, h), max(150, round(max(c - a, d - b) * 2)))
                left, top = max(0, min(w - edge, round((a + c - edge) / 2))), max(0, min(h - edge, round((b + d - edge) / 2)))
                name = "agrob-positive-" + category + "-" + str(len(chosen))
                add(name, raw, [left, top, left + edge, top + edge], meta(member, xml))
                chosen.append(member)
                if len(chosen) == 2:
                    break
    write(ROOT / "canonical-candidates.json", json.dumps(records, indent=2).encode())
    source_dir = ROOT / "source-snapshots"
    provenance = json.loads((REPO / "ml/artifacts/provenance.json").read_text(encoding="utf-8"))
    # Retain source attribution only, not disease predictions or model artifacts.
    write(source_dir / "plantvillage-provenance.json", json.dumps(provenance.get("plantvillage", provenance), indent=2).encode())
    print(json.dumps({"canonical_images": len(records), "positive_candidates": sum(r["kind"] == "fruit" for r in records), "negative_candidates": sum(r["kind"] != "fruit" for r in records)}))


if __name__ == "__main__":
    main()
