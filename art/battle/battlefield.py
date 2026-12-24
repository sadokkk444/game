"""Makes a TEMPORARY empty battlefield from art/mockups/7-battle-close-up.jpg, until there is a painted one without people.

    python art/battle/battlefield.py <output.jpg>

Keeps the sea, the hills and the village, fills the places where the buttons and the banners were, and paints a meadow over the armies.
"""
import os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage as nd

HERE = os.path.dirname(os.path.abspath(__file__))
rng = np.random.default_rng(3)
# the picture's camera: 8.5 m high, 40 degrees tall, looking down so that the sea's horizon is at y = 112 (the same numbers are in BattleStage.cs)
HIGH, FOV, HORIZON = 8.5, 40, 112
# where the meadow begins, from left to right
EDGE = [(0, 432), (150, 432), (178, 306), (300, 312), (420, 322), (440, 350), (530, 362), (565, 425), (850, 425), (900, 398), (1000, 388), (1070, 366), (1200, 352), (1430, 356), (1672, 362)]


def noise(shape, size, seed):
    g = np.random.default_rng(seed)
    v = nd.gaussian_filter(g.standard_normal(shape), size, mode='wrap')
    return v / v.std()


def main():
    a = np.asarray(Image.open(os.path.join(HERE, '..', 'mockups', '7-battle-close-up.jpg')).convert('RGB')).astype(float)
    H, W, _ = a.shape
    F = H / 2 / np.tan(np.radians(FOV / 2)); pitch = np.arctan((H / 2 - HORIZON) / F)

    def patch(x0, y0, x1, y1, fx, fy, soft=9, only=None):      # copies a part of the picture over another
        m = np.zeros((H, W)); m[y0:y1, x0:x1] = 1
        m = nd.gaussian_filter(m, soft / 2)
        src = np.roll(a, (y0 - fy, x0 - fx), (0, 1))
        a[:] = a * (1 - m[..., None]) + src * m[..., None]

    # the sky behind the buttons: from the sky left and right of them
    for x0, x1, y1 in ((478, 1200, 117), (1455, 1665, 96)):
        l, r = a[:y1, x0 - 14:x0].mean(1), a[:y1, x1:min(W, x1 + 14)].mean(1)
        t = np.linspace(0, 1, x1 - x0)[None, :, None]
        fill = nd.gaussian_filter(l, (16, 0))[:, None] * (1 - t) + nd.gaussian_filter(r, (16, 0))[:, None] * t
        c = np.clip((noise((y1, x1 - x0), (9, 26), 5) + .5 * noise((y1, x1 - x0), (4, 11), 6) - .5) * 15, -4, 34)[..., None]
        fill += c * np.linspace(1, .15, y1)[:, None, None]
        m = np.ones((y1, x1 - x0)); m = nd.gaussian_filter(np.pad(m, ((20, 0), (0, 0)), constant_values=1), 0)[20:]
        ex = np.clip(np.minimum(np.arange(x1 - x0), np.arange(x1 - x0)[::-1]) / 14, 0, 1); ey = np.clip((y1 - np.arange(y1)) / 4, 0, 1)
        m = (m * ex * ey[:, None])[..., None]
        a[:y1, x0:x1] = a[:y1, x0:x1] * (1 - m) + fill * m
    patch(170, 232, 425, 330, 462, 268)                         # the blue flag, from the hillside next to it
    patch(1318, 270, 1434, 420, 1196, 270); patch(1540, 325, 1672, 470, 1424, 325)
    patch(962, 360, 1008, 420, 905, 360)

    # the meadow: ground seen from the camera, then thousands of strokes of grass from far to near
    y, x = np.mgrid[0:H, 0:W].astype(float)
    down = pitch + np.arctan((y - H / 2) / F)
    far = HIGH / np.tan(np.maximum(down, .06))
    side = (x - W / 2) / F * far / np.cos(np.arctan((y - H / 2) / F))
    def world(size, seed):                                      # noise that lies on the ground, size in metres
        n = noise((512, 512), 6, seed); k = 6 / size
        return nd.map_coordinates(n, [(far * k) % 512, (side * k) % 512], order=1, mode='wrap')
    dry = world(5, 11) + .5 * world(1.6, 12)
    path = np.abs(side - (6 + 7 * np.sin(far * .09)) - world(3, 13) * .5)
    bare = np.clip(1.25 - path / 2.3 + .22 * world(.8, 14), 0, 1) + np.clip(dry - 1.7, 0, .7)
    green, straw, earth = np.array([103, 101, 50.]), np.array([152, 134, 72.]), np.array([158, 126, 84.])
    k = np.clip(.42 + .3 * dry, 0, 1)[..., None]
    g = green * (1 - k) + straw * k
    b = np.clip(bare, 0, 1)[..., None]
    g = g * (1 - b) + earth * b
    g *= (1 + .07 * world(.35, 15) + .05 * world(.12, 16))[..., None]
    edge = np.interp(np.arange(W), *zip(*EDGE)) + noise((1, W), 7, 17)[0] * 2.5
    m = np.clip((y - edge) / 16, 0, 1)[..., None]
    a = a * (1 - m) + g * m
    im = Image.fromarray(np.clip(a, 0, 255).astype('uint8')).resize((W * 2, H * 2), Image.LANCZOS)
    d = ImageDraw.Draw(im)
    n = 150000
    py = 300 + (H + 25 - 300) * rng.random(n) ** .8; px = rng.uniform(-10, W + 10, n)
    order = np.argsort(py)
    iy, ix = np.clip(py, 0, H - 1).astype(int), np.clip(px, 0, W - 1).astype(int)
    size = F / far[iy, ix] * .13
    drop = (py < edge[ix] + 3) | (rng.random(n) < b[iy, ix, 0] * .93)
    big = noise((H, W), 26, 18)
    for i in order:
        if drop[i]: continue
        c = g[iy[i], ix[i]] * rng.uniform(.62, 1.3) * (1 + .1 * big[iy[i], ix[i]])
        s = size[i] * rng.uniform(.5, 1.25); X, Y = px[i] * 2, py[i] * 2
        for j in range(2 if s < 5 else 3):
            dx = rng.uniform(-.5, .55) * s
            d.line([(X + j, Y), (X + dx * .4 + j, Y - s * 1.1), (X + dx * 1.4 + j, Y - s * 2)], fill=tuple(int(v) for v in np.clip(c * (1 + .09 * j), 0, 255)), width=max(1, int(s / 7)))
        if rng.random() < .012:
            r = max(1, s * .16); d.ellipse([X - r, Y - s * 2 - r, X + r, Y - s * 2 + r], fill=((236, 232, 214), (214, 186, 92), (196, 170, 206))[rng.integers(3)])
    for i in np.argsort(py)[::900]:                             # small stones
        if drop[i] and py[i] < edge[ix[i]] + 5: continue
        s = size[i] * rng.uniform(.5, 1.5); X, Y = px[i] * 2, py[i] * 2
        for q, t in ((0, .62), (.22, 1.)):
            pts = [(X + np.cos(u) * s * 1.6 * (1 - q), Y - q * s + np.sin(u) * s * .8 * (1 - q)) for u in np.sort(rng.uniform(0, 6.28, 8))]
            d.polygon(pts, fill=tuple(int(v * t) for v in (172, 158, 134)))
    im = im.resize((2048, 1024), Image.LANCZOS)
    im.save(sys.argv[1], quality=92)


if __name__ == '__main__': main()
