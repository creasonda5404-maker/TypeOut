"""Draws TypeOut's icon (graphite tile, a 'T' and a lime text cursor) into assets/icon.png and assets/app.ico."""
import os
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ASSETS = os.path.join(ROOT, 'assets')
FONT = os.path.join(ROOT, 'fonts', 'IBMPlexSans-SemiBold.ttf')
os.makedirs(ASSETS, exist_ok=True)


def draw(size):
    s = 8  # supersample
    n = size * s
    img = Image.new('RGBA', (n, n), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    pad = round(n * 0.04)
    d.rounded_rectangle([pad, pad, n - pad - 1, n - pad - 1], radius=round(n * 0.23), fill=(0x14, 0x16, 0x19, 255),
                        outline=(0x3A, 0x3E, 0x44, 255), width=max(s, round(n * 0.022)))
    font = ImageFont.truetype(FONT, round(n * 0.58))
    l, t, r, b = d.textbbox((0, 0), 'T', font=font)
    tw, th = r - l, b - t
    caret_w = max(s * 2, round(n * 0.065))
    gap = round(n * 0.045)
    total = tw + gap + caret_w
    x = (n - total) / 2 - l
    y = (n - th) / 2 - t
    d.text((x, y), 'T', font=font, fill=(0xEC, 0xED, 0xEF, 255))
    cx = (n - total) / 2 + tw + gap
    ctop, cbot = (n - th) / 2 - n * 0.04, (n + th) / 2 + n * 0.04
    d.rounded_rectangle([cx, ctop, cx + caret_w, cbot], radius=caret_w / 2, fill=(0xC9, 0xF6, 0x5B, 255))
    return img.resize((size, size), Image.LANCZOS)


big = draw(256)
big.save(os.path.join(ASSETS, 'icon.png'))
sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]
frames = [draw(z) for z in sizes]
frames[-1].save(os.path.join(ASSETS, 'app.ico'), format='ICO', sizes=[(z, z) for z in sizes], append_images=frames[:-1])
print('icon written')
