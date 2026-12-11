"""Generate or verify the two issued 8 cm default markers."""

import argparse
import hashlib
import io
import math
import random
from pathlib import Path

from PIL import Image, ImageDraw

REPO = Path(__file__).resolve().parents[2]
UNITY = REPO / "unity/SmartGardenAR/Assets/_Project/Resources/Markers"
BACKEND = REPO / "backend/app/marker_assets"
SIDE = 945
WHITE_BORDER = 18
DPI = SIDE * 25.4 / 80
NAMESPACE = "smartgarden-seed-cold-balance-20261209-v1"
ISSUED = {
    "pot-01": "d074dd50c6ffab8a9af822e190054feed40ad1931f28c7ee83a93869373c777f",
    "pot-02": "78cb738084fa625b0eb54abb164bb23f09e531e27e26735c8952e5a8f8f6c1ca",
}


def rotate_points(points, cx, cy, angle):
    cosine, sine = math.cos(angle), math.sin(angle)
    return [(round(cx + x * cosine - y * sine), round(cy + x * sine + y * cosine)) for x, y in points]


def polygon_points(rng, rx, ry, vertices):
    angles = [(index + rng.uniform(-0.28, 0.28)) * math.tau / vertices for index in range(vertices)]
    return [
        (math.cos(theta) * rx * rng.uniform(0.55, 1), math.sin(theta) * ry * rng.uniform(0.55, 1))
        for theta in angles
    ]


def ellipse_points(rx, ry):
    return [(rx * math.cos(step * math.tau / 72), ry * math.sin(step * math.tau / 72)) for step in range(72)]


def seed(design, marker):
    data = hashlib.sha256(f"{NAMESPACE}:{design}:{marker}".encode()).digest()
    return random.Random(int.from_bytes(data, "big"))


def mixed_contours(draw, rng):
    # Similar feature scales to the old asset family, with independent centers,
    # angles and geometry. The white separators keep adjacent shapes distinct.
    for count, low, high in ((36, 47, 104), (80, 20, 55), (136, 8, 23)):
        for _ in range(count):
            cx, cy = rng.randrange(47, SIDE - 47), rng.randrange(47, SIDE - 47)
            rx = rng.randrange(low, high)
            ry = rx * rng.uniform(0.52, 1.18)
            angle = rng.uniform(0, math.tau)
            form = rng.randrange(10)
            stroke = max(3, int(rx * rng.uniform(0.09, 0.18)))
            if form < 6:
                points = rotate_points(polygon_points(rng, rx, ry, rng.randint(3, 8)), cx, cy, angle)
            else:
                points = rotate_points(ellipse_points(rx, ry), cx, cy, angle)
            if form in (0, 7):
                draw.polygon(points, fill=255, outline=0, width=stroke)
            elif form in (1, 8):
                draw.polygon(points, fill=255, outline=255, width=stroke)
            elif form == 9:
                path = rotate_points(polygon_points(rng, rx, ry, 5), cx, cy, angle)
                draw.line(path, fill=255, width=stroke + 5)
                draw.line(path, fill=0, width=stroke, joint="curve")
            else:
                draw.polygon(points, fill=0, outline=255, width=3)


def render_seed(marker_id: str) -> Image.Image:
    """Render a default pot with its own shape sequence."""
    if marker_id not in ISSUED:
        raise ValueError("Expected pot-01 or pot-02")
    gray = Image.new("L", (SIDE, SIDE), 255)
    draw = ImageDraw.Draw(gray)
    mixed_contours(draw, seed("mixed-contours", marker_id))
    draw.rectangle((0, 0, SIDE - 1, SIDE - 1), outline=255, width=WHITE_BORDER)
    return gray.convert("RGB")


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="verify issued copies without writing")
    args = parser.parse_args()

    writes = {}
    for marker_id, digest in ISSUED.items():
        paths = (BACKEND / f"{marker_id}.png", UNITY / f"{marker_id}.png", UNITY / "Issued" / f"{marker_id}.bytes")
        image = render_seed(marker_id)
        if args.check:
            png = paths[0].read_bytes()
            with Image.open(io.BytesIO(png)) as issued:
                if issued.size != image.size or issued.convert("RGB").tobytes() != image.tobytes():
                    raise SystemExit(f"{marker_id}: issued pixels differ from the renderer")
            if any(path.read_bytes() != png for path in paths):
                raise SystemExit(f"{marker_id}: issued copies differ")
        else:
            output = io.BytesIO()
            image.save(output, format="PNG", dpi=(DPI, DPI), optimize=True)
            png = output.getvalue()
            writes.update(dict.fromkeys(paths, png))
        if hashlib.sha256(png).hexdigest() != digest:
            raise SystemExit(f"{marker_id}: issued PNG hash differs. Use Pillow 11.3.0 to regenerate.")
        print(marker_id, digest)
    for path, png in writes.items():
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(png)


if __name__ == "__main__":
    main()
