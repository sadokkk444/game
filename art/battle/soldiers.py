"""Makes the soldiers of the battle close-up: the infantry and the archers from Yusf's infantry.webp and archer.webp, and stand-in cavalry cut
out of art/concept/units.jpg.

    python art/battle/soldiers.py <output folder>

Writes soldiers.png (one picture with everything that moves: soldiers, banner, arrow, dust, shadow) and soldiers.json
(where each one is, and its height in metres). The blue row is used: the shader turns its blue into the player's colour.
"""
import json, os, sys
import numpy as np
from PIL import Image, ImageFilter
from scipy import ndimage as nd
from greenscreen import area, key, other_legs

HERE = os.path.dirname(os.path.abspath(__file__))
# name: box in units.jpg (left, top, right, bottom), height in metres, turned to face right?
CUTS = {
    'cavalry-front': ((906, 240, 1040, 420), 3.0, False),
    'cavalry-side': ((1052, 248, 1170, 420), 2.6, False),
    'cavalry-back': ((1194, 248, 1282, 420), 2.6, False),
    'banner': ((128, 250, 210, 412), 4.2, False),
}
SCALE = 2

# infantry.webp and archer.webp: 'far' is seen from behind and goes right, 'near' is seen from the front and goes left.
# name: box (left, top, right, bottom), and where he stands, from left to right
PIXELS_PER_METRE, SHRINK = 200, .72
INFANTRY = {
    'infantry-far-run': ((76, 32, 371, 414), 178), 'infantry-far-hit': ((856, 52, 1299, 410), 972), 'infantry-far-down': ((1206, 221, 1661, 377), 1420),
    'infantry-near-run': ((47, 460, 380, 890), 222), 'infantry-near-hit': ((785, 512, 1174, 876), 1035), 'infantry-near-down': ((1226, 682, 1668, 872), 1440),
}
# both running pictures have the same leg in front, so the other step gets the legs of the fighting one
STEPS = {
    'infantry-far-step': ('infantry-far-run', [(203, 203), (262, 203), (262, 300), (225, 414), (76, 414), (76, 330), (143, 291), (160, 262), (176, 232)],
                          [(266, 200), (279, 212), (240, 302), (228, 296)],
                          [(985, 203), (1030, 203), (1038, 235), (1055, 262), (1065, 410), (870, 410), (870, 350), (938, 302), (945, 268), (968, 235)], (-788, -9)),
    'infantry-near-step': ('infantry-near-run', [(172, 674), (212, 672), (222, 690), (240, 704), (262, 709), (284, 703), (302, 724), (345, 735), (345, 890), (130, 890), (130, 735), (160, 722)],
                           [(40, 455), (70, 455), (162, 724), (152, 730)],
                           [(985, 670), (1060, 670), (1072, 690), (1090, 705), (1110, 710), (1135, 706), (1160, 750), (1175, 880), (880, 880), (880, 740), (960, 700)], (-830, -10)),
}


ARCHER = {
    'archer-far-aim': ((60, 2, 330, 450), 200), 'archer-far-run': ((890, 55, 1212, 428), 1030),
    'archer-near-aim': ((16, 462, 364, 914), 222), 'archer-near-shot': ((496, 472, 796, 919), 655), 'archer-near-run': ((902, 522, 1214, 914), 1050),
}
ARCHER_STEPS = {
    'archer-far-step': ('archer-far-run', [(980, 300), (998, 270), (1022, 272), (1036, 308), (1048, 292), (1060, 285), (1072, 290), (1082, 282), (1097, 262), (1125, 262), (1150, 425), (890, 425), (890, 345), (950, 305)],
                        [(1140, 190), (1150, 200), (1108, 262), (1096, 258)],
                        [(128, 328), (136, 300), (175, 288), (205, 280), (250, 284), (262, 340), (262, 395), (298, 412), (298, 436), (240, 436), (222, 360), (212, 338), (170, 340), (150, 375), (136, 445), (100, 445), (100, 425), (122, 350)], (856, -34)),
    'archer-near-step': ('archer-near-run', [(990, 762), (1010, 752), (1030, 762), (1048, 768), (1060, 762), (1080, 758), (1100, 752), (1125, 762), (1212, 762), (1212, 912), (950, 912)],
                         [(960, 690), (975, 690), (1030, 756), (1020, 762)],
                         [(156, 742), (170, 722), (198, 722), (215, 722), (240, 722), (262, 735), (277, 745), (288, 780), (303, 812), (312, 850), (326, 875), (326, 900), (285, 900), (285, 850), (245, 806), (190, 800), (180, 910), (90, 910), (95, 880), (130, 780)], (840, -6)),
}
# in Yusf's picture the bow floats beside the far archer who has just shot, so he is the aiming one, without the arrow
ARROW = [[(194, 99), (277, 57), (281, 62), (200, 107)], [(296, 60), (296, 50), (318, 36), (328, 44), (306, 58)]]


def sheet_of(file, figures, steps):
    a = key(os.path.join(HERE, file)); out = {}
    def add(name, im, left, stands):
        # a neighbour's boot or spear that reaches into the box
        parts, n = nd.label(np.asarray(im)[..., 3] > 8, np.ones((3, 3)))
        size = np.bincount(parts.ravel()); size[0] = 0
        other = set(np.unique(np.concatenate([parts[:, 0], parts[:, -1]]))) - {0, int(size.argmax())}
        pixels = np.array(im); pixels[np.isin(parts, list(other)), 3] = 0; im = Image.fromarray(pixels)
        box = im.getchannel('A').point(lambda v: 255 * (v > 60)).getbbox(); im = im.crop(box)
        small = im.convert('RGBa').resize((round(im.width * SHRINK), round(im.height * SHRINK)), Image.LANCZOS).convert('RGBA')
        out[name] = (small, im.height / PIXELS_PER_METRE, (stands - left - box[0]) / im.width)
    for name, ((x0, y0, x1, y1), stands) in figures.items():
        add(name, Image.fromarray(a[y0:y1, x0:x1].astype('uint8')), x0, stands)
        if name == 'archer-far-aim':
            b = a.copy()
            for part in ARROW: b[..., 3] *= 1 - area(a.shape, part)
            add('archer-far-shot', Image.fromarray(b[y0:y1, x0:x1].astype('uint8')), x0, stands)
    for name, (of, legs, keep, legs2, move) in steps.items():
        add(name, other_legs(a, figures[of][0], legs, keep, legs2, move), figures[of][0][0], figures[of][1])
    return out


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
    return Image.merge('RGBA', (*rgb.split(), al.filter(ImageFilter.MinFilter(5))))       # the pale rim goes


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
        out[f'dust-{i}'] = (Image.fromarray(np.dstack([np.clip(col, 0, 255), a * 235]).astype('uint8')).resize((200, 200), Image.LANCZOS), 2.4)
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
    parts = {k: (*v, .5) for k, v in parts.items()} | sheet_of('infantry.webp', INFANTRY, STEPS) | sheet_of('archer.webp', ARCHER, ARCHER_STEPS)
    W = 2048; x = y = row = 0; place = {}
    for k, (im, m, _) in sorted(parts.items(), key=lambda p: -p[1][0].height):
        if x + im.width + 8 > W: x, y, row = 0, y + row + 8, 0
        place[k] = (x + 4, y + 4); x += im.width + 8; row = max(row, im.height)
    H = 2 ** int(np.ceil(np.log2(y + row + 8)))
    sheet = Image.new('RGBA', (W, H))
    info = []
    for k, (im, m, stands) in parts.items():
        px, py = place[k]; sheet.paste(im, (px, py))
        info.append(dict(name=k, x=px / W, y=1 - (py + im.height) / H, w=im.width / W, h=im.height / H, metres=m, wide=round(m * im.width / im.height, 3), stands=round(stands, 3)))
    # the colour goes on under the see-through edges, so no light line shows round the soldiers
    a = np.asarray(sheet).astype(float); solid = a[..., 3] > 200
    i = nd.distance_transform_edt(~solid, return_distances=False, return_indices=True)
    near = nd.distance_transform_edt(~solid) < 6
    a[..., :3] = np.where((near & (a[..., 3] < 200))[..., None] & (a[..., 3:] < 200), a[i[0], i[1], :3], a[..., :3])
    Image.fromarray(a.astype('uint8')).save(os.path.join(out, 'soldiers.png'))
    json.dump(dict(parts=sorted(info, key=lambda p: p['name'])), open(os.path.join(out, 'soldiers.json'), 'w'), indent=1)
    print(sheet.size, len(info), 'parts')


if __name__ == '__main__': main()
