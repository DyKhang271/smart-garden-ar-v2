"""Prepare score-blind source annotations and contact sheets for calibration."""

import argparse
import hashlib
import json
from pathlib import Path
from xml.etree import ElementTree

from PIL import Image, ImageDraw, ImageOps

ROOT = Path(__file__).resolve().parent
REPO = ROOT.parents[2]
AGROB = ROOT.parent / "fruit20261103/data/agrob"
PLANTDOC = REPO / "ml/data/raw/plantdoc/test"
SIZE = (512, 512)


def sha256(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def canonical_image(path):
    with Image.open(path) as source:
        image = ImageOps.exif_transpose(source).convert("RGB")
    width, height = image.size
    side = min(width, height)
    left, top = (width - side) // 2, (height - side) // 2
    crop = (left, top, left + side, top + side)
    return image.crop(crop).resize(SIZE, Image.Resampling.BILINEAR), crop


def agrob_boxes(xml, crop):
    left, top, right, bottom = crop
    offset = (left, top, left, top)
    side = right - left
    boxes = []
    for obj in xml.findall("object"):
        source = [float(obj.findtext(f"bndbox/{key}")) for key in ("xmin", "ymin", "xmax", "ymax")]
        clipped = [max(0, min(1, (value - lower) / side)) for value, lower in zip(source, offset, strict=True)]
        if clipped[2] > clipped[0] and clipped[3] > clipped[1]:
            boxes.append(clipped)
    return boxes


def add_row(directory, path, name, source, boxes, capture_group, image, crop):
    canonical = directory / f"{name}.png"
    image.save(canonical)
    return {"id": name, "path": canonical.relative_to(ROOT).as_posix(), "sha256": sha256(canonical),
            "source": source, "source_path": path.relative_to(REPO).as_posix(), "source_sha256": sha256(path),
            "source_revision": "doi:10.5281/zenodo.5596799" if source == "AgRobTomato" else "local PlantDoc test snapshot",
            "license": "CC BY 4.0", "capture_group": capture_group, "origin_group": name,
            "near_duplicate_group": capture_group, "source_crop_xyxy": crop,
            "split": "development", "kind": "fruit" if boxes else "plant_no_fruit", "boxes": boxes}


def contact_sheets(rows, directory, source):
    cell, columns, rows_per_sheet = 260, 4, 16
    for page, offset in enumerate(range(0, len(rows), rows_per_sheet), 1):
        sheet = Image.new("RGB", (cell * columns, (cell + 23) * 4), "white")
        draw = ImageDraw.Draw(sheet)
        for index, row in enumerate(rows[offset:offset + rows_per_sheet]):
            with Image.open(ROOT / row["path"]) as full:
                thumbnail = full.resize((cell, cell), Image.Resampling.BILINEAR)
            x, y = (index % columns) * cell, (index // columns) * (cell + 23)
            sheet.paste(thumbnail, (x, y))
            for x0, y0, x1, y1 in row["boxes"]:
                draw.rectangle((x + x0 * cell, y + y0 * cell, x + x1 * cell, y + y1 * cell), outline="magenta", width=2)
            draw.text((x + 5, y + cell + 4), f"{row['id']} ({len(row['boxes'])})", fill="black")
        sheet.save(directory / f"{source}-{page}.png")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("directory", type=Path)
    args = parser.parse_args()
    directory = args.directory.resolve()
    directory.relative_to(ROOT)
    directory.mkdir(parents=True, exist_ok=False)

    agrob = []
    for path in sorted(AGROB.glob("*.jpg")):
        root = ElementTree.parse(path.with_suffix(".jpg.xml")).getroot()
        if not root.findall("object"):
            continue
        image, crop = canonical_image(path)
        boxes = agrob_boxes(root, crop)
        if boxes:
            sequence, frame = path.stem.rsplit("_", 1)
            prefix = "a" if sequence == "tomate_barroselas_20200806" else "b"
            row = add_row(directory, path, f"agrob-{prefix}-{frame}", "AgRobTomato", boxes,
                          "agrob-greenhouse-all", image, crop)
            row["annotation_sha256"] = sha256(path.with_suffix(".jpg.xml"))
            agrob.append(row)

    plantdoc = []
    for index, category in enumerate(sorted(PLANTDOC.glob("Tomato*"))):
        files = sorted(path for path in category.iterdir() if path.suffix.lower() in {".jpg", ".jpeg", ".png"})
        for n in range(4):
            path = files[(2 * n + 1) * len(files) // 8]
            image, crop = canonical_image(path)
            plantdoc.append(add_row(directory, path, f"plantdoc-{index}-{n}", "PlantDoc", [],
                                    "plantdoc-unknown-captures", image, crop))

    for name, rows in (("agrob", agrob), ("plantdoc", plantdoc)):
        contact_sheets(rows, directory, name)
    (directory / "unreviewed.json").write_text(json.dumps(agrob + plantdoc, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
