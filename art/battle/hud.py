"""Cuts the name plate, the shield, the bar's frame and the Skip button out of art/mockups/7-battle-close-up.jpg, without their text.

    python art/battle/hud.py <output folder>

The shield comes in two pictures, so that the game can give its cloth the player's colour: shield-cloth.png and shield-gold.png.
"""
import os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage as nd

HERE = os.path.dirname(os.path.abspath(__file__))
SCALE = 2


def cut(img, box, shape):
    """A piece, twice as big; shape: its outline, in pixels of the mockup."""
    big = img.crop(box).resize(((box[2] - box[0]) * SCALE, (box[3] - box[1]) * SCALE), Image.LANCZOS).filter(ImageFilter.UnsharpMask(1.5, 70, 2))
    k = 4
    m = Image.new('L', (big.width * k, big.height * k))
    ImageDraw.Draw(m).polygon([((x - box[0]) * SCALE * k, (y - box[1]) * SCALE * k) for x, y in shape], fill=255)
    return np.dstack([np.asarray(big).astype(float), np.asarray(m.resize(big.size, Image.LANCZOS)).astype(float)])


def without_text(a, box, areas):
    """Fills the bright letters in some areas from the dark plate round them."""
    hole = np.zeros(a.shape[:2], bool)
    for x0, y0, x1, y1 in areas:
        s = np.s_[(y0 - box[1]) * SCALE:(y1 - box[1]) * SCALE, (x0 - box[0]) * SCALE:(x1 - box[0]) * SCALE]
        hole[s] = True
    keep = (~hole & (a[..., :3].max(2) < 95)).astype(float)
    w = nd.gaussian_filter(keep, 26) + 1e-6
    for c in range(3): a[..., c] = np.where(hole, nd.gaussian_filter(a[..., c] * keep, 26) / w, a[..., c])
    return a


def zoomed(points, ox, oy, zy=0):          # points read on a picture six times bigger
    return [(ox + x / 6, oy + (y - zy) / 6) for x, y in points]


def main():
    out = sys.argv[1]; os.makedirs(out, exist_ok=True)
    img = Image.open(os.path.join(HERE, '..', 'mockups', '7-battle-close-up.jpg')).convert('RGB')
    save = lambda a, name: Image.fromarray(np.clip(a, 0, 255).astype('uint8')).save(os.path.join(out, name + '.png'))

    box = (496, 12, 597, 113)
    a = cut(img, box, zoomed([(14, 95), (45, 68), (75, 72), (118, 86), (125, 74), (298, 72), (305, 45), (322, 34), (340, 48), (346, 72), (516, 72), (530, 86), (565, 66), (602, 95),
                              (565, 122), (526, 110), (520, 448), (322, 622), (124, 470), (118, 110), (70, 126), (45, 122)], 495, 8))
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    cloth = np.clip((b - r - 18) / 40, 0, 1)
    cloth = nd.gaussian_filter(nd.binary_opening(cloth > .4, iterations=1).astype(float), .7)
    light = a[..., :3] @ [.2, .3, .5]
    mid = np.median(light[cloth > .9])
    under = nd.binary_fill_holes(nd.binary_dilation(cloth > .5, iterations=3)) & (a[..., 3] > 200)
    keep = (cloth > .9).astype(float); smooth = nd.gaussian_filter(light * keep, 5) / (nd.gaussian_filter(keep, 5) + 1e-6)
    tone = np.where(cloth > .9, light, smooth) / mid * 175
    save(np.dstack([tone, tone, tone, nd.gaussian_filter(under.astype(float), .8) * 255]), 'shield-cloth')
    gold = a.copy(); gold[..., 3] *= 1 - cloth
    save(gold, 'shield-gold')

    box = (578, 20, 779, 80)
    a = cut(img, box, zoomed([(498, 90), (1535, 90), (1562, 135), (1600, 200), (1628, 226), (1690, 250), (1628, 276), (1592, 312), (1540, 408), (1520, 420), (498, 420)], 495, 8))
    a = without_text(a, box, [(596, 34, 666, 68), (694, 30, 726, 70)])
    save(a, 'plate')

    box = (584, 84, 628, 109)
    a = cut(img, box, zoomed([(540, 534), (575, 468), (900, 464), (900, 602), (580, 602)], 495, 8))
    blue = np.clip((a[..., 2] - a[..., 0] - 40) / 60, 0, 1); inside = nd.binary_closing(blue > .3, iterations=2)
    a[..., 3] *= 1 - nd.gaussian_filter(inside.astype(float), .6)
    a = a[:, :72]
    save(np.concatenate([a, a[:, ::-1]], 1), 'bar')
    n = 32; y = np.linspace(0, 1, n)[:, None]
    tone = 255 * (.72 + .28 * np.exp(-((y - .28) / .22) ** 2) - .2 * np.clip(y - .7, 0, 1) / .3) * np.ones((1, 8))
    save(np.dstack([tone, tone, tone, np.full_like(tone, 255)]), 'bar-fill')

    box = (1476, 20, 1646, 84)
    a = cut(img, box, zoomed([(50, 800), (118, 716), (972, 716), (1036, 796), (1036, 984), (972, 1066), (118, 1066), (50, 984)], 1470, 15, 670))
    a = without_text(a, box, [(1516, 34, 1580, 74)])
    save(a, 'skip')

    box = (800, 28, 878, 80)
    a = cut(img, box, [(800, 28), (878, 28), (878, 80), (800, 80)])
    gold = (a[..., 0] - a[..., 2] > 34) & (a[..., 0] > 100)
    gold = nd.binary_opening(gold, iterations=1); lab, n = nd.label(gold); size = np.bincount(lab.ravel()); size[0] = 0; gold = nd.binary_closing(size[lab] > 300, iterations=2)
    soft = nd.gaussian_filter(gold.astype(float), .8); edge = nd.gaussian_filter(nd.binary_dilation(gold, iterations=4).astype(float), 1.2)
    a[..., :3] = a[..., :3] * soft[..., None] + np.array([24, 18, 12]) * (1 - soft[..., None]); a[..., 3] = np.clip(edge, 0, 1) * 255
    save(a, 'vs')


if __name__ == '__main__': main()
