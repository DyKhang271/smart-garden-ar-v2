"""Image targets for EasyAR, including the approved replacement of the two seed PNGs."""

import hashlib
import io
import math
import random
import re
import zlib
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ASSETS = Path(__file__).parent / "marker_assets"
SEED_MARKERS = frozenset(("pot-01", "pot-02"))
EDGE = 945  # PNG physical resolution is EDGE / (80mm / 25.4).


def target_png(marker_id, *, monochrome=True):
    if not re.fullmatch(r"pot-[0-9]{2,}", marker_id):
        raise ValueError("Invalid marker ID")
    if marker_id in SEED_MARKERS:
        return (ASSETS / (marker_id + ".png")).read_bytes()
    image = monochrome_target(marker_id) if monochrome else legacy_target(marker_id)
    result = io.BytesIO()
    image.save(result, format="PNG", dpi=(EDGE * 25.4 / 80,) * 2)
    return result.getvalue()


def issued_target_png(marker_id, stored_png):
    # The two defaults were explicitly reissued. Preserve every other stored
    # PNG and leave old bytes in the database untouched for rollback.
    if marker_id in SEED_MARKERS:
        return target_png(marker_id)
    return stored_png or target_png(marker_id, monochrome=False)


def monochrome_target(marker_id):
    seed = hashlib.sha256(("sg-image-monochrome-v2:" + marker_id).encode()).digest()
    rng = random.Random(int.from_bytes(seed, "big"))
    image = Image.new("RGB", (EDGE, EDGE), "white")
    draw = ImageDraw.Draw(image)
    # Interleave irregular silhouettes at several physical scales. Their angles,
    # positions and outlines supply corners even when a printer drops every midtone.
    for count, minimum, maximum, outline, spacing in (
        (160, 70, 155, 9, 90),
        (88, 22, 58, 6, 0),
        (85, 10, 22, 0, 0),
    ):
        centers = []
        for _ in range(count):
            x, y = rng.randrange(30, EDGE - 30), rng.randrange(30, EDGE - 30)
            if spacing and any((x - a) ** 2 + (y - b) ** 2 < spacing**2 for a, b in centers):
                continue
            centers.append((x, y))
            radius = rng.randrange(minimum, maximum)
            angles = sorted(rng.uniform(0, math.tau) for _ in range(rng.randrange(4, 9)))
            points = []
            for angle in angles:
                distance = rng.uniform(0.48, 1) * radius
                points.append((round(x + math.cos(angle) * distance), round(y + math.sin(angle) * distance)))
            fill, edge = ("black", "white") if rng.random() < 0.88 else ("white", "black")
            draw.polygon(points, fill=fill, outline=edge if outline else None, width=outline)
    # Leave a clean perimeter for cutting, with no repeating frame inside the target.
    draw.rectangle((0, 0, EDGE - 1, EDGE - 1), outline="white", width=18)
    return image


def legacy_target(marker_id):
    # Defensive fallback for older rows without a stored PNG. Their printed labels
    # must still match the image that the previous endpoint produced for their ID.
    rng = random.Random(int.from_bytes(hashlib.sha256(("sg-image-v1:" + marker_id).encode()).digest(), "big"))
    image = Image.new("RGB", (EDGE, EDGE), "#fffdf2")
    draw = ImageDraw.Draw(image)
    # Irregular overlapping silhouettes at several scales create asymmetric,
    # unique corner/edge constellations across the entire tracked square.
    colors = ["#152f27", "#ae4a2d", "#345f74", "#e2b34e", "#191c21", "#66833d"]
    for size, count in ((180, 30), (74, 65), (24, 180)):
        for _ in range(count):
            x, y = rng.randrange(8, EDGE - 8), rng.randrange(8, EDGE - 8)
            radius = rng.randrange(max(7, size // 3), size)
            points = [
                (x + rng.randrange(-radius, radius), y + rng.randrange(-radius, radius))
                for _ in range(rng.randrange(3, 7))
            ]
            draw.polygon(points, fill=rng.choice(colors), outline="#fffdf2", width=3)
    draw.rectangle((12, 12, EDGE - 13, EDGE - 13), outline="#152f27", width=7)
    font = ImageFont.truetype(str(ASSETS / "NotoSans-Regular.ttf"), 54)
    box = draw.textbbox((0, 0), marker_id + " · v1", font=font)
    width = box[2] + 36
    draw.rectangle((35, EDGE - 118, 35 + width, EDGE - 35), fill="#fffdf2")
    draw.text((53, EDGE - 115), marker_id + " · v1", font=font, fill="#152f27")
    return image


def wrapped_name(name, draw, font, width=1500):
    """Wrap even a single long token without dropping Vietnamese glyphs."""
    lines, line = [], ""
    for word in name.split():
        candidate = (line + " " + word).strip()
        if draw.textlength(candidate, font=font) <= width:
            line = candidate
            continue
        if line:
            lines.append(line)
            line = ""
        for character in word:
            if line and draw.textlength(line + character, font=font) > width:
                lines.append(line)
                line = ""
            line += character
    if line:
        lines.append(line)
    return lines


def print_pdf(plant, png):
    """Lossless target image exactly 80x80mm; labels are outside tracked square."""
    image = Image.open(io.BytesIO(png)).convert("RGB")
    heading = Image.new("RGB", (1600, 450), "white")
    draw = ImageDraw.Draw(heading)
    font = ImageFont.truetype(str(ASSETS / "NotoSans-Regular.ttf"), 48)
    # Wrap name without changing marker pixels.
    lines = wrapped_name(plant.name, draw, font)
    for index, value in enumerate(lines[:3]):
        draw.text((20, 10 + index * 66), value, font=font, fill="black")
    draw.text((20, 222), f"{plant.id} / {plant.marker_id}", font=font, fill="black")
    draw.text((20, 300), "In 100% · hình vuông 8 × 8 cm · không co giãn", font=font, fill="black")
    draw.text((20, 365), "Cắt theo dấu góc rồi dán phẳng.", font=font, fill="black")

    def stream(data, attrs=b""):
        return (
            b"<< " + attrs + b" /Length " + str(len(data)).encode() + b" >>\nstream\n" + data + b"\nendstream"
        )

    def bitmap(value):
        return stream(
            zlib.compress(value.tobytes()),
            (
                f"/Type /XObject /Subtype /Image /Width {value.width} /Height {value.height} "
                "/ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /FlateDecode"
            ).encode(),
        )

    side = 80 / 25.4 * 72
    content = (
        f"q 480 0 0 135 58 642 cm /Header Do Q\nq {side:.8f} 0 0 {side:.8f} 184 350 cm /Target Do Q\n"
    ).encode()
    # Crop marks sit outside the 80mm image; never alter target pixels or scale.
    marks = ["q 0 G 0.5 w"]
    for x in (184, 184 + side):
        for y in (350, 350 + side):
            dx = -1 if x == 184 else 1
            dy = -1 if y == 350 else 1
            marks.append(f"{x + dx * 3:.8f} {y:.8f} m {x + dx * 11:.8f} {y:.8f} l S")
            marks.append(f"{x:.8f} {y + dy * 3:.8f} m {x:.8f} {y + dy * 11:.8f} l S")
    content += ("\n".join(marks) + "\nQ").encode()
    objects = [
        b"<< /Type /Catalog /Pages 2 0 R >>",
        b"<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
        b"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595.2756 841.8898] "
        b"/Resources << /XObject << /Target 4 0 R /Header 5 0 R >> >> /Contents 6 0 R >>",
        bitmap(image),
        bitmap(heading),
        stream(content),
    ]
    output = bytearray(b"%PDF-1.4\n%\xe2\xe3\xcf\xd3\n")
    offsets = [0]
    for number, obj in enumerate(objects, 1):
        offsets.append(len(output))
        output.extend(f"{number} 0 obj\n".encode() + obj + b"\nendobj\n")
    start = len(output)
    output.extend(f"xref\n0 {len(offsets)}\n0000000000 65535 f \n".encode())
    for offset in offsets[1:]:
        output.extend(f"{offset:010d} 00000 n \n".encode())
    output.extend(f"trailer\n<< /Size {len(offsets)} /Root 1 0 R >>\nstartxref\n{start}\n%%EOF\n".encode())
    return bytes(output)
