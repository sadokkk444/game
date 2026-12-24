"""Cuts the stand-in soldiers of the battle close-up out of art/concept/units.jpg, until the 3D ones are ready.

    python art/battle/soldiers.py <output folder>

Writes soldiers.png (one picture with everything that moves: soldiers, banner, arrow, dust, shadow) and soldiers.json
(where each one is, and its height in metres). The blue row is used: the shader turns its blue into the player's colour.
"""
import json, os, sys
import numpy as np
from PIL import Image, ImageFilter
from scipy import ndimage as nd

HERE = os.path.dirname(os.path.abspath(__file__))
# name: box in units.jpg (left, top, right, bottom), height in metres, turned to face right?
CUTS = {
    'infantry-front': ((224, 248, 326, 412), 2.25, False),
    'infantry-side': ((334, 248, 392, 412), 1.95, False),
    'infantry-back': ((410, 248, 496, 412), 1.95, False),
    'archer-front': ((580, 252, 688, 414), 1.85, False),
    'archer-side': ((690, 258, 764, 414), 1.85, False),
    'archer-back': ((778, 254, 852, 414), 1.85, False),
    'cavalry-front': ((906, 240, 1040, 420), 3.0, False),
    'cavalry-side': ((1052, 248, 1170, 420), 2.6, False),
    'cavalry-back': ((1194, 248, 1282, 420), 2.6, False),
    'banner': ((128, 250, 210, 412), 4.2, False),
}
SCALE = 2


def cut(img, box):
    a = np.asarray(img.crop(box).convert('RGB')).astype(float)
    h, w, _ = a.shape
    edge = np.concatenate([a[:6].reshape(-1, 3), a[:, :3].reshape(-1, 3), a[:, -3:].reshape(-1, 3)])
    paper = np.median(edge, 0)
    d = np.abs(a - paper).max(2)
    light, sat = a.mean(2), a.max(2) - a.min(2)
    # paper, and the soft brown shadow under the feet: light and with the paper's hue
    soft = (d < 26) | ((light > 150) & (sat < 62) & (np.arange(h)[:, None] > h * .86))
    lab, _ = nd.label(soft)
    out = set(np.unique(np.concatenate([lab[0], lab[:, 0], lab[:, -1], lab[-1]]))) - {0}
    back = np.isin(lab, list(out))
    # holes with plain paper inside (between the bow and its string, under the horse)
    lab2, n = nd.label((d < 24) & ~back)
    for i, c in enumerate(np.bincount(lab2.ravel())):
        if i and c > 9: back |= lab2 == i
    keep = ~back
    lab3, n = nd.label(keep, np.ones((3, 3)))
    size = np.bincount(lab3.ravel()); size[0] = 0
    keep = np.isin(lab3, np.where(size > max(60, .02 * size.max()))[0])
    alpha = np.clip((d - 24) / 50, 0, 1) * nd.binary_dilation(keep) 
    alpha = np.where(nd.binary_erosion(keep), 1, alpha)
    rgb = np.clip((a - paper * (1 - alpha[..., None])) / np.maximum(alpha[..., None], .15), 0, 255)
    im = Image.fromarray(np.dstack([rgb, alpha * 255]).astype('uint8'))
    im = im.crop(im.getchannel('A').point(lambda v: 255 * (v > 90)).getbbox())
    im = im.resize((im.width * SCALE, im.height * SCALE), Image.LANCZOS)
    r, g, b, al = im.split()
    rgb = Image.merge('RGB', (r, g, b)).filter(ImageFilter.UnsharpMask(2.2, 90, 2))
    return Image.merge('RGBA', (*rgb.split(), al))


def soft_things():
    rng = np.random.default_rng(7)
    n = 256
    y, x = np.mgrid[-1:1:n * 1j, -1:1:n * 1j]
    r = np.hypot(x, y)
    def cloud(seed):
        g = np.random.default_rng(seed); v = np.zeros((n, n))
        for s, k in ((26, 1), (13, .6), (6, .35), (3, .2)):
            q = nd.gaussian_filter(g.standard_normal((n, n)), s); v += k * q / q.std()
        return v / v.std()
    out = {}
    for i in range(3):
        c = cloud(20 + i)
        a = np.clip(1.08 - r * 1.12 + c * .16, 0, 1) ** 1.5 * np.clip((1 - r) * 5, 0, 1)
        lit = np.clip(.86 - .16 * y + .07 * cloud(40 + i), .5, 1.1)
        col = np.stack([205 * lit, 176 * lit, 134 * lit], 2)
        out[f'dust-{i}'] = (Image.fromarray(np.dstack([np.clip(col, 0, 255), a * 235]).astype('uint8')), 2.4)
    a = np.clip(1 - r, 0, 1) ** 1.3
    out['shadow'] = (Image.fromarray(np.dstack([np.full((n, n), 26.), np.full((n, n), 24.), np.full((n, n), 14.), a * 235]).astype('uint8')).resize((128, 128)), 1)
    w, h = 256, 20
    arrow = np.zeros((h, w, 4)); arrow[7:13, 6:236] = (92, 66, 40, 255)
    for i in range(20): arrow[10 - (20 - i) // 4 - 1:10 + (20 - i) // 4 + 2, 236 + i] = (190, 192, 196, 255)
    for i in range(34): arrow[4:16, 4 + i] = (226, 218, 200, 210 if i % 5 else 120)
    out['arrow'] = (Image.fromarray(arrow.astype('uint8')), .11)
    return out


def main():
    out = sys.argv[1]; os.makedirs(out, exist_ok=True)
    img = Image.open(os.path.join(HERE, '..', 'concept', 'units.jpg'))
    parts = {k: (cut(img, b), m) for k, (b, m, f) in CUTS.items()}
    parts.update(soft_things())
    W = 1024; x = y = row = 0; place = {}
    for k, (im, m) in sorted(parts.items(), key=lambda p: -p[1][0].height):
        if x + im.width + 8 > W: x, y, row = 0, y + row + 8, 0
        place[k] = (x + 4, y + 4); x += im.width + 8; row = max(row, im.height)
    H = 2 ** int(np.ceil(np.log2(y + row + 8)))
    sheet = Image.new('RGBA', (W, H))
    info = []
    for k, (im, m) in parts.items():
        px, py = place[k]; sheet.paste(im, (px, py))
        info.append(dict(name=k, x=px / W, y=1 - (py + im.height) / H, w=im.width / W, h=im.height / H, metres=m, wide=round(m * im.width / im.height, 3)))
    # the colour goes on under the see-through edges, so no light line shows round the soldiers
    a = np.asarray(sheet).astype(float); solid = a[..., 3] > 200
    i = nd.distance_transform_edt(~solid, return_distances=False, return_indices=True)
    near = nd.distance_transform_edt(~solid) < 6
    a[..., :3] = np.where((near & (a[..., 3] < 200))[..., None] & (a[..., 3:] < 200), a[i[0], i[1], :3], a[..., :3])
    Image.fromarray(a.astype('uint8')).save(os.path.join(out, 'soldiers.png'))
    json.dump(dict(parts=sorted(info, key=lambda p: p['name'])), open(os.path.join(out, 'soldiers.json'), 'w'), indent=1)
    print(sheet.size, len(info), 'parts')


if __name__ == '__main__': main()
