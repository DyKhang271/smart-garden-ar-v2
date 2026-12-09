"""Create bounded contact sheets and unchanged byte copies for visual review.

No annotations become reviewed automatically; candidate-index is not a benchmark
manifest. No crops of positive frames are manufactured as negative full images.
"""
import hashlib
import json
import re
import zipfile
from pathlib import Path, PurePosixPath
from xml.etree import ElementTree as ET

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parent
REPO = ROOT.parents[2]


def write_new(path, payload):
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("xb") as output:
        output.write(payload)


def main():
    candidates = []
    with zipfile.ZipFile(ROOT / "sources/Dataset-Greenhouse_Tomato_AgRob.zip") as archive:
        if sum(x.file_size for x in archive.infolist()) > 200_000_000:
            raise ValueError("unexpected uncompressed data size")
        xmls = sorted(x for x in archive.namelist() if x.lower().endswith(".xml"))
        days = {}
        for name in xmls:
            match = re.search(r"/(tomate_barroselas_20200806|tomates_2020-08-06-11-35-15_side)_(\d{4})\.xml$", name)
            if not match:
                raise ValueError("unrecognized capture sequence")
            days.setdefault(match[1], []).append(name)
        selected = set()
        # All zero-label images require direct review. Regular pre-score sampling
        # of positive sequences gives a manageable diagnostic contact sheet.
        for day, files in days.items():
            positives = [x for x in files if ET.fromstring(archive.read(x)).findall("object")]
            for index in range(0, len(positives), 20):
                selected.add(positives[index])
        selected.update(x for x in xmls if not ET.fromstring(archive.read(x)).findall("object"))
        for name in sorted(selected):
            raw_xml = archive.read(name)
            annotation = ET.fromstring(raw_xml)
            filename = annotation.findtext("filename")
            if not filename or PurePosixPath(filename).name != filename:
                raise ValueError("unsafe image name")
            matches = [x for x in archive.namelist() if x.endswith("/" + filename)]
            if len(matches) != 1:
                raise ValueError("ambiguous image")
            raw = archive.read(matches[0])
            write_new(ROOT / "data/agrob" / filename, raw)
            write_new(ROOT / "data/agrob" / (filename + ".xml"), raw_xml)
            size = annotation.find("size")
            w, h = float(size.findtext("width")), float(size.findtext("height"))
            boxes = [[float(obj.findtext("bndbox/" + k)) / dimension for k, dimension in (("xmin", w), ("ymin", h), ("xmax", w), ("ymax", h))] for obj in annotation.findall("object")]
            candidates.append({"id": Path(filename).stem, "path": "data/agrob/" + filename,
                               "sha256": hashlib.sha256(raw).hexdigest(), "archive_member": matches[0],
                               "capture_sequence": Path(filename).stem.rsplit("_", 1)[0], "frame": int(Path(filename).stem.split("_")[-1]),
                               "upstream_boxes": boxes, "upstream_object_count": len(boxes), "annotation_status": "UNREVIEWED"})
    write_new(ROOT / "candidate-index.json", json.dumps(candidates, indent=2).encode())
    for title, items in (("zero-label-candidates", [x for x in candidates if not x["upstream_boxes"]]),
                         ("positive-candidates", [x for x in candidates if x["upstream_boxes"]])):
        columns, tw, th = 3, 430, 270
        sheet = Image.new("RGB", (columns * tw, ((len(items) + columns - 1) // columns) * th), "white")
        draw = ImageDraw.Draw(sheet)
        for n, item in enumerate(items):
            with Image.open(ROOT / item["path"]) as im:
                im = im.convert("RGB")
                im.thumbnail((tw - 4, th - 30))
                x, y = n % columns * tw, n // columns * th
                sheet.paste(im, (x, y))
                draw.text((x + 4, y + th - 24), item["id"] + " GT=" + str(item["upstream_object_count"]), fill="black")
        output = ROOT / (title + ".png")
        if output.exists():
            raise FileExistsError(output)
        sheet.save(output)
    print(json.dumps({"candidates": len(candidates), "zero_label_candidates": sum(not x["upstream_boxes"] for x in candidates), "capture_days": {k: len(v) for k, v in days.items()}}))


if __name__ == "__main__":
    main()
