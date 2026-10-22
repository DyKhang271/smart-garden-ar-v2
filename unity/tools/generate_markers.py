from pathlib import Path
import math
import random

from PIL import Image, ImageDraw, ImageFont


ROOT = Path(__file__).resolve().parents[1] / "SmartGardenAR" / "Assets" / "_Project" / "Resources" / "Markers"
SIZE = 1024
PALETTE = ((20, 31, 26), (24, 67, 45), (242, 190, 59), (231, 111, 81), (92, 159, 142), (249, 247, 235))


def make_marker(name: str, seed: int) -> Image.Image:
    rng = random.Random(seed)
    image = Image.new("RGB", (SIZE, SIZE), "white")
    draw = ImageDraw.Draw(image)
    draw.rectangle((0, 0, SIZE - 1, SIZE - 1), fill=(249, 247, 235))
    # Irregular positions, angles and sizes avoid the repeated corner geometry of
    # a tiled grid. The two fixed seeds produce independent feature layouts.
    for _ in range(260):
        cx, cy = rng.randint(70, 954), rng.randint(70, 954)
        color = rng.choice(PALETTE)
        radius = rng.randint(18, 72)
        shape = rng.randrange(3)
        if shape == 0:
            angles = sorted(rng.uniform(0, 2 * math.pi) for _ in range(rng.randint(3, 6)))
            points = [(cx + math.cos(angle) * radius, cy + math.sin(angle) * radius) for angle in angles]
            draw.polygon(points, fill=color, outline=rng.choice(PALETTE))
        elif shape == 1:
            other = rng.randint(12, 65)
            draw.ellipse((cx - radius, cy - other, cx + radius, cy + other), fill=color, outline=(20, 31, 26), width=rng.randint(3, 7))
        else:
            points = [(cx, cy), (cx + rng.randint(-80, 80), cy + rng.randint(-80, 80)), (cx + rng.randint(-90, 90), cy + rng.randint(-90, 90))]
            draw.line(points, fill=color, width=rng.randint(5, 14), joint="curve")
    try:
        font = ImageFont.truetype("arialbd.ttf", 74)
    except OSError:
        font = ImageFont.load_default(size=74)
    label = name.upper().replace("-", " ")
    draw.rounded_rectangle((30, 30, 406, 150), radius=12, fill=(249, 247, 235), outline=(24, 67, 45), width=5)
    box = draw.textbbox((0, 0), label, font=font)
    x = 218 - (box[2] - box[0]) / 2
    y = 90 - (box[3] - box[1]) / 2 - box[1]
    draw.text((x, y), label, fill=(24, 67, 45), font=font)
    return image


def main() -> None:
    ROOT.mkdir(parents=True, exist_ok=True)
    for name, seed in (("pot-01", 202601), ("pot-02", 202602)):
        image = make_marker(name, seed)
        # 1024 px / 8 cm = 12800 pixels per metre (325.12 DPI).
        image.save(ROOT / f"{name}.png", optimize=True, dpi=(325.12, 325.12))
    print(f"Generated two 1024px EasyAR image targets in {ROOT}")


if __name__ == "__main__":
    main()
