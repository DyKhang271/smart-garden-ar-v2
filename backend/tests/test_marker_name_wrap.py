import pytest
from PIL import Image, ImageDraw, ImageFont

from app.markers import ASSETS, wrapped_name


@pytest.mark.parametrize(
    "name", ["Đ" * 80, "M" * 80, "Cây cà chua " * 6 + "ban công", "Đ" * 30 + " " + "W" * 49]
)
def test_long_name_wrap_preserves_every_glyph_inside_heading(name):
    draw = ImageDraw.Draw(Image.new("RGB", (1600, 450), "white"))
    font = ImageFont.truetype(str(ASSETS / "NotoSans-Regular.ttf"), 48)
    lines = wrapped_name(name, draw, font)
    assert "".join(lines).replace(" ", "") == name.replace(" ", "")
    assert 1 <= len(lines) <= 3
    assert all(draw.textlength(line, font=font) <= 1500 for line in lines)
