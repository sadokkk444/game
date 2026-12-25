"""Makes the game's hero pictures and spell symbols from Yusf's images in source/.

    python art/heroes/build.py        (needs Pillow, numpy and scipy)

Writes unity/Assets/Art/Heroes/: <hero>.jpg, 512 x 512, the face; <hero>-spell.png, 256 x 256, the symbol with a clear background.
"""
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

HERE = Path(__file__).parent
OUT = HERE.parents[1] / 'unity' / 'Assets' / 'Art' / 'Heroes'
# The square kept of each picture (left, top, side), so every face has about the same size; and how much to brighten each symbol.
FACE = {'veyra': (240, 0, 820), 'korrik': (190, 10, 880), 'draxen': (190, 0, 880), 'brakka': (250, 0, 800), 'tivor': (170, 0, 920), 'mirell': (190, 0, 880)}
BRIGHT = {'veyra': 1.0, 'korrik': 0.80, 'draxen': 0.62, 'brakka': 1.0, 'tivor': 0.70, 'mirell': 0.85}

# The body of each symbol, in the source's pixels: a circle (x, y, radius) or an outline. It is never see-through; the light around it is.
KNIGHT = [(490, 35), (430, 135), (400, 270), (325, 430), (350, 515), (440, 525), (560, 425), (575, 470), (410, 740), (440, 900), (330, 1050), (300, 1130), (400, 1185), (640, 1195),
          (860, 1180), (940, 1130), (910, 1045), (860, 950), (800, 870), (830, 745), (890, 680), (915, 560), (905, 420), (850, 280), (775, 160), (650, 85), (600, 120)]
FIST = [(240, 480), (390, 360), (560, 385), (720, 430), (1060, 255), (1150, 300), (1215, 440), (1190, 650), (1200, 700), (1100, 850), (880, 850), (700, 800), (460, 890), (350, 790), (250, 640)]
GLASS = [(627, 10), (335, 200), (370, 330), (370, 980), (305, 1110), (627, 1200), (950, 1110), (890, 980), (890, 330), (920, 200)]
CIRCLE = {'veyra': (626, 628, 370), 'brakka': (628, 607, 466)}


def outline(points, size):
    im = Image.new('L', size); ImageDraw.Draw(im).polygon(points, fill=1)
    return np.asarray(im) > 0


def symbol(name):
    a = np.asarray(Image.open(HERE / 'source' / f'{name}-spell.jpg').convert('RGB'), float) / 255
    light = a.max(-1)
    solid = ndimage.gaussian_filter(light, 3) > 0.16
    solid = ndimage.binary_closing(np.pad(solid, 40), iterations=8)[40:-40, 40:-40]
    if name == 'tivor':                                     # the crumbs of stone are only noise on a small button
        part, n = ndimage.label(ndimage.gaussian_filter(light, 2) > 0.10)
        size = ndimage.sum_labels(np.ones_like(light), part, range(n + 1))
        crumbs = ndimage.binary_dilation((size[part] < 9000) & (part > 0), iterations=6)
        keep = 1 - ndimage.gaussian_filter(crumbs.astype(float), 3)
        a, light, solid = a * keep[..., None], light * keep, solid & ~crumbs
    part, n = ndimage.label(solid)
    size = ndimage.sum_labels(np.ones_like(light), part, range(n + 1))
    solid = (size[part] > 4000) & (part > 0)
    wh, near = light.shape[::-1], ndimage.gaussian_filter(light, 4) > 0.045
    if name in CIRCLE:
        x, y, r = CIRCLE[name]; yy, xx = np.indices(light.shape); solid = np.hypot(xx - x, yy - y) < r
    elif name == 'draxen': solid = outline(KNIGHT, wh) & near
    elif name == 'tivor': solid = solid | (outline(FIST, wh) & near)
    elif name == 'mirell': solid = solid & outline(GLASS, wh)
    hole, n = ndimage.label(ndimage.binary_fill_holes(solid) & ~solid)
    solid = solid | ((hole > 0) & (ndimage.sum_labels(np.ones_like(light), hole, range(n + 1))[hole] < 9000))
    solid = ndimage.gaussian_filter(ndimage.binary_erosion(solid, iterations=3).astype(float), 3)
    glow = np.clip((light - 0.03) / 0.97, 0, 1)
    alpha = np.maximum(solid, glow)
    if name == 'korrik': alpha *= np.clip((a.shape[0] - np.arange(a.shape[0])) / 110, 0, 1)[:, None]    # the pole leaves the picture: fade it
    rgb = np.clip(a / np.maximum(alpha, 1e-3)[..., None], 0, 1) ** BRIGHT[name]
    ys, xs = np.nonzero(alpha > 0.22)
    cx, cy = (xs.min() + xs.max()) / 2, (ys.min() + ys.max()) / 2
    half = max(np.ptp(xs), np.ptp(ys)) / 2 * 1.04
    # Shrink with the colour multiplied by the alpha, so no dark edge comes in.
    pm = np.dstack([rgb * alpha[..., None], alpha])
    box = tuple(int(round(v)) for v in (cx - half, cy - half, cx + half, cy + half))
    ch = [np.asarray(Image.fromarray(pm[..., i].astype(np.float32)).crop(box).resize((256, 256), Image.LANCZOS)).clip(0, 1) for i in range(4)]
    al = ch[3]
    rgb = np.dstack(ch[:3]) / np.maximum(al, 1e-3)[..., None]
    return Image.fromarray((np.dstack([rgb.clip(0, 1), al]) * 255 + 0.5).astype(np.uint8), 'RGBA')


if __name__ == '__main__':
    OUT.mkdir(parents=True, exist_ok=True)
    for h, (x, y, s) in FACE.items():
        Image.open(HERE / 'source' / f'{h}.jpg').crop((x, y, x + s, y + s)).resize((512, 512), Image.LANCZOS).save(OUT / f'{h}.jpg', quality=92)
        symbol(h).save(OUT / f'{h}-spell.png', optimize=True)

    # All of them together, as they could look in the game: the picture, the button, and both at their smallest.
    tint = {'veyra': (52, 28, 74), 'korrik': (74, 22, 22), 'draxen': (18, 56, 36), 'brakka': (82, 50, 14), 'tivor': (16, 60, 62), 'mirell': (44, 56, 78)}
    W = Image.new('RGB', (6 * 270 + 30, 640), (24, 26, 32))
    for i, h in enumerate(FACE):
        x = 30 + i * 270
        W.paste(Image.open(OUT / f'{h}.jpg').resize((240, 240), Image.LANCZOS), (x, 30))
        s = Image.open(OUT / f'{h}-spell.png')
        b = Image.new('RGB', (240, 180), tint[h]); t = s.resize((160, 160), Image.LANCZOS); b.paste(t, (40, 10), t); W.paste(b, (x, 290))
        W.paste(Image.open(OUT / f'{h}.jpg').resize((72, 72), Image.LANCZOS), (x, 500))
        for px, bg, dx in ((64, tint[h], 84), (40, tint[h], 160), (32, (24, 26, 32), 208)):
            b = Image.new('RGB', (px, px), bg); t = s.resize((px, px), Image.LANCZOS); b.paste(t, (0, 0), t); W.paste(b, (x + dx, 500))
    W.save(HERE / 'preview.jpg', quality=90)
