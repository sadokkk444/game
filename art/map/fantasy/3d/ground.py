"""The fantasy map's relief (a height map) and its painted ground texture, built from the map data.

Used by build-lands.py. Everything is computed on a raster over the map's viewBox (960 x 540), at R pixels
per map unit. Heights are in Unity units (1 unit = 40 map units). The random parts use a fixed seed, so
every run gives the same map.
"""
import json
import math
import re
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

ROOT = Path(__file__).resolve().parents[4]
SCALE = 1 / 40          # map units to Unity units
SEA = 0.08              # sea level (Unity units); the tiles' bottom is 0
BASE = 0.40             # height of flat land: the cliffs rise about 0.3 above the sea
SEED = 31

shapes = json.loads((ROOT / 'data/fantasy/map-shapes.json').read_text(encoding='utf-8'))
_govs = json.loads((ROOT / 'data/fantasy/governorates.json').read_text(encoding='utf-8'))
GOVS = {g['id']: g for g in (_govs if isinstance(_govs, list) else _govs.values())}
VW, VH = [float(v) for v in shapes['viewBox'].split()[2:]]
IDS = list(shapes['governorates'])
TERRAINS = ['plains', 'coast', 'forest', 'mountains', 'snow', 'desert', 'swamp']


def outline(path: str) -> list[tuple[float, float]]:
    assert path.count('M') == 1 and set(re.findall('[A-Za-z]', path)) <= {'M', 'L', 'Z'}, 'one closed outline'
    pts = [tuple(map(float, p.split(','))) for p in re.findall(r'-?[\d.]+,-?[\d.]+', path)]
    if pts[0] == pts[-1]:
        pts.pop()
    return pts


def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1)
    return t * t * (3 - 2 * t)


class Ground:
    def __init__(self, R: float = 3):
        self.R = R
        self.W, self.H = int(VW * R), int(VH * R)
        self.rng = np.random.default_rng(SEED)
        self._lands()
        self._height()
        self._colour()

    # ------------------------------------------------------------------ helpers
    def fbm(self, scale: float, octaves: int = 4) -> np.ndarray:
        """Smooth noise, about -1..1, features about `scale` map units wide."""
        out = np.zeros((self.H, self.W)); amp = 1.0; total = 0.0
        s = scale * self.R
        for _ in range(octaves):
            gh, gw = int(self.H / s) + 4, int(self.W / s) + 4
            grid = self.rng.standard_normal((gh, gw))
            up = ndimage.zoom(grid, s, order=3, mode='mirror')[:self.H, :self.W]
            out += amp * up; total += amp; amp *= 0.5; s = max(2.0, s / 2)
        out /= total
        return np.clip(out / (out.std() * 2.2 + 1e-9), -1, 1)

    def blur(self, a, sigma_units):
        return ndimage.gaussian_filter(a, sigma_units * self.R)

    # ------------------------------------------------------------------ the lands
    def _lands(self):
        im = Image.new('I', (self.W, self.H), -1)
        dr = ImageDraw.Draw(im)
        for n, gid in enumerate(IDS):
            dr.polygon([(x * self.R, y * self.R) for x, y in outline(shapes['governorates'][gid]['path'])], fill=n)
        self.lab = np.array(im, dtype=np.int32)
        self.land = self.lab >= 0
        terr = np.array([TERRAINS.index(GOVS[g]['terrain']) for g in IDS])
        self.terrain = np.where(self.land, terr[np.clip(self.lab, 0, None)], -1)
        self.mask = {t: (self.terrain == i).astype(float) for i, t in enumerate(TERRAINS)}
        self.shore = ndimage.distance_transform_edt(self.land) / self.R        # map units to the sea, on land
        self.sea_dist = ndimage.distance_transform_edt(~self.land) / self.R    # map units to the land, at sea

    # ------------------------------------------------------------------ the relief
    # One natural landscape, as in the map reference picture: the lands' terrains only guide where the
    # ranges, forests and dry land are; their edges are organic and don't follow the borders.
    def _height(self):
        n_big, n_mid, n_small = self.fbm(40), self.fbm(14), self.fbm(4, 3)
        ys, xs = np.mgrid[0:self.H, 0:self.W] / self.R
        warp = self.fbm(22, 3)
        m_mtn, m_snow = self.blur(self.mask['mountains'], 9), self.blur(self.mask['snow'], 9)
        # Where the ranges rise: the mountain and snow lands, with ragged, noisy edges.
        high = smoothstep(0.0, 1.0, np.clip((m_mtn + m_snow) * 1.5 + 0.45 * warp - 0.35, 0, 1))
        snowy = m_snow / (m_mtn + m_snow + 1e-6)
        self.high, self.snowy = high, snowy
        # Jagged ridges: ridged noise at three sizes, each sharpening the one above.
        r1 = (1 - np.abs(self.fbm(24, 2))) ** 2
        r2 = (1 - np.abs(self.fbm(9, 2))) ** 2
        r3 = (1 - np.abs(self.fbm(3.5, 2))) ** 2
        ridges = 0.6 * r1 + 0.32 * r1 * r2 + 0.08 * r2 * r3
        self.ridges = ridges
        mtn = high ** 1.3 * (0.08 + (0.30 + 0.16 * snowy) * ridges)
        mtn += (self.blur(self.mask['snow'], 14) ** 2.5 * 0.75 + self.blur(self.mask['mountains'], 14) ** 2 * 0.16) * (0.55 + 0.45 * ridges)
        # Rolling ground everywhere, a little higher under forests.
        rolling = 0.05 * (n_big * 0.5 + 0.5) + 0.04 * np.clip(self.fbm(16, 3), 0, 1) + 0.02 * self.blur(self.mask['forest'], 12)
        # Dunes in the deserts.
        dunes = 0.03 * (np.sin(xs * 0.35 + ys * 0.12 + n_big * 4) * 0.5 + 0.5) ** 2 * self.blur(self.mask['desert'], 8)
        # Rocky hills scattered over the low land (the sheet's 'Hills'); Unity puts rock models on them.
        bumps = np.zeros((self.H, self.W)); self.hills = []
        rng = np.random.default_rng(SEED + 5)
        tries = 0
        while len(self.hills) < 130 and tries < 30000:
            tries += 1
            x, y = rng.uniform(0, VW), rng.uniform(0, VH)
            xi, yi = int(x * self.R), int(y * self.R)
            if not self.land[yi, xi] or self.shore[yi, xi] < 16 or high[yi, xi] > 0.25:
                continue
            if any((x - hx) ** 2 + (y - hy) ** 2 < (hr + 8) ** 2 for hx, hy, hr, _ in self.hills):
                continue
            r, hh = rng.uniform(7, 14), rng.uniform(0.10, 0.24)
            self.hills.append((x, y, r, hh))
            x0, x1 = max(0, int((x - r) * self.R)), min(self.W, int((x + r) * self.R) + 1)
            y0, y1 = max(0, int((y - r) * self.R)), min(self.H, int((y + r) * self.R) + 1)
            d = np.hypot(xs[y0:y1, x0:x1] - x, ys[y0:y1, x0:x1] - y) / r
            bump = hh * np.clip(1 - d, 0, 1) ** 1.6 * (0.6 + 0.4 * r3[y0:y1, x0:x1])
            bumps[y0:y1, x0:x1] = np.maximum(bumps[y0:y1, x0:x1], bump)
        self.bumps = bumps
        h = BASE + rolling + dunes + bumps + mtn + 0.006 * n_small
        # Rocky cliffs all along the shore, with a slightly rounded top.
        h = h - 0.03 * (1 - smoothstep(0, 1.5, self.shore))
        h = self._river(h)
        self.height = np.where(self.land, h, SEA - 0.06)
        # For sampling the tiles' edge points: the land's height carried out over the sea, so a point on the
        # coast takes the land's height, not a blend with the sea (which pulled the cliff tops down in streaks).
        iy, ix = ndimage.distance_transform_edt(~self.land, return_distances=False, return_indices=True)
        self.height_land = h[iy, ix]

    # A river from the northern mountains to the south coast, through the middle of the map.
    RIVER = [(506, 196), (532, 236), (566, 262), (584, 300), (606, 334), (628, 362), (640, 398), (652, 440), (660, 480)]

    def _river(self, h):
        pts = np.array(self.RIVER, float)
        # A smooth, wiggling line through the points.
        t = np.linspace(0, len(pts) - 1, 600)
        i = np.clip(t.astype(int), 0, len(pts) - 2); f = (t - i)[:, None]
        line = pts[i] * (1 - f) + pts[i + 1] * f
        d = np.gradient(line, axis=0); nrm = np.stack([-d[:, 1], d[:, 0]], 1); nrm /= np.linalg.norm(nrm, axis=1, keepdims=True) + 1e-9
        line = line + nrm * (np.sin(t * 2.3) * 4 + np.sin(t * 5.1) * 1.5)[:, None]
        im = Image.new('L', (self.W, self.H), 0)
        ImageDraw.Draw(im).line([(x * self.R, y * self.R) for x, y in line], fill=255, width=1)
        dist = ndimage.distance_transform_edt(np.array(im) == 0) / self.R                 # map units from the river's middle
        # It widens downstream: about 2 map units at the source, 5 at the mouth.
        along = ndimage.distance_transform_edt(np.array(im) == 0, return_distances=False, return_indices=True)
        idx_img = np.zeros((self.H, self.W)); 
        for k, (x, y) in enumerate(line):
            xi, yi = int(x * self.R), int(y * self.R)
            if 0 <= xi < self.W and 0 <= yi < self.H: idx_img[yi, xi] = k / len(line)
        nearest = idx_img[along[0], along[1]]                                            # 0..1 along the river
        prog = nearest
        half = 1.6 + 2.2 * prog                                                           # half-width of the water

        # The water level: the land's height along the river, smoothed, never rising downstream,
        # and ramping down to the sea over the last stretch so the river meets the sea through a gap in the cliffs.
        xi = np.clip((line[:, 0] * self.R).astype(int), 0, self.W - 1); yi = np.clip((line[:, 1] * self.R).astype(int), 0, self.H - 1)
        on = self.land[yi, xi]
        mouth = int(np.argmin(on[len(on) // 2:])) + len(on) // 2 if not on[len(on) // 2:].all() else len(on) - 1
        lvl = ndimage.gaussian_filter1d(h[yi, xi], 12) - 0.03
        lvl = np.minimum.accumulate(lvl)
        k = np.arange(len(lvl))
        lvl = np.minimum(lvl, SEA + 0.004 + np.maximum(mouth - k, 0) * (0.30 / 110))
        lvl[mouth:] = SEA
        level = lvl[np.clip((nearest * len(line)).astype(int), 0, len(line) - 1)]

        # The valley: a flat bed under the water, then banks that rise gently back to the land.
        bed = level - 0.025 * (1 - smoothstep(half * 0.3, half, dist))
        # Banks rise slowly (about 0.025 per map unit), so the 3-unit mesh grid follows them without streaks,
        # and the valley is softened so its edge meets the land smoothly.
        rise = dist - half
        valley = np.where(dist < half, bed, level + 0.004 + 0.025 * rise + 0.0015 * rise ** 2)
        carved = np.minimum(h, valley)
        h = np.where(dist < half + 24, self.blur(carved, 2.5) * (dist >= half) + carved * (dist < half), h)
        self.river_level = level
        self.river_near = 1 - smoothstep(half + 6, half + 16, dist)
        self.river_bank = (1 - smoothstep(half, half + 2.0, dist)) * self.land
        # The path for Unity's river water: every 4th point, in map units, with its water level and half-width.
        self.river_path = [(float(line[j, 0]), float(line[j, 1]), float(lvl[j]), float(1.6 + 2.2 * j / len(line)))
                           for j in range(0, min(mouth + 12, len(line)), 4)]
        return h

    def height_at(self, x, y):
        """Heights at map points (map units), bilinear."""
        return ndimage.map_coordinates(self.height_land, [np.asarray(y) * self.R - 0.5, np.asarray(x) * self.R - 0.5], order=1, mode='nearest')

    # ------------------------------------------------------------------ the painted ground
    def _colour(self):
        H, W = self.H, self.W
        c = lambda r, g, b: np.array([r, g, b], float) / 255
        n_huge, n_big, n_mid, n_small, n_fine = self.fbm(70, 3), self.fbm(30), self.fbm(8), self.fbm(2.5, 3), self.fbm(0.8, 2)
        mix = lambda a, b, t: a + (b - a) * np.clip(t, 0, 1)[..., None]
        flat = lambda col: np.broadcast_to(col, (H, W, 3))
        ys, xs = np.mgrid[0:H, 0:W] / self.R
        hgt = self.height - BASE
        gy, gx = np.gradient(self.height * self.R / SCALE / self.R)
        slope = np.hypot(gx, gy)

        # The fields that choose the ground, all with organic edges (the reference picture has no borders).
        warp = self.fbm(18, 3)
        forest = np.clip(self.blur(self.mask['forest'] + 0.5 * self.mask['swamp'], 10) * 1.6 + 0.35 * warp - 0.35, 0, 1)
        forest = np.maximum(forest, smoothstep(0.32, 0.72, self.fbm(10, 3)) * 0.85 * (1 - self.high))   # woods in the plains too
        desert_wide = self.blur(self.mask['desert'], 14)
        desert = np.clip(self.blur(self.mask['desert'], 12) * 1.5 + 0.45 * warp + 0.3 * self.fbm(6, 3) - 0.42, 0, 1)
        # Dry, golden grass: the east and the south coast, and patches elsewhere (as in the reference).
        dry = np.clip(smoothstep(640, 860, xs) * 0.75 + smoothstep(330, 470, ys) * 0.35 + 0.45 * n_huge - 0.15, 0, 1)
        dry = np.maximum(dry, smoothstep(0.05, 0.5, desert_wide) * 0.9) * (1 - forest * 0.8)

        # The palette of the asset sheet: forest #2D5A27, grass #7FA043, dry #CBA64A, rock #8B6F4E, cliff #6E6B66, snow #E8EEF7.
        grass = mix(flat(c(68, 112, 34)), flat(c(98, 138, 46)), n_mid * 0.5 + 0.5)
        grass = mix(grass, flat(c(82, 124, 38)), smoothstep(0.2, 0.8, -n_big) * 0.5)
        golden = mix(flat(c(203, 166, 74)), flat(c(184, 150, 70)), n_mid * 0.5 + 0.5)
        golden = mix(golden, flat(c(150, 150, 62)), smoothstep(0.3, 0.9, n_small) * 0.4)               # green showing through
        col = mix(grass, golden, smoothstep(0.25, 0.75, dry))
        floor = mix(flat(c(40, 80, 34)), flat(c(56, 96, 40)), n_mid * 0.5 + 0.5)                     # under the woods
        col = mix(col, floor, smoothstep(0.2, 0.6, forest))
        # Deserts: red in the west, golden and beige further east (by land, blended widely).
        hue = {'sunscar': c(192, 88, 50), 'redsand': c(206, 160, 84), 'dustgate': c(204, 178, 132), 'mirage': c(212, 168, 80)}
        sand = flat(c(208, 168, 92)).copy()
        for gid, col_ in hue.items():
            if gid in IDS:
                m = self.blur((self.lab == IDS.index(gid)).astype(float), 10)[..., None]
                sand = sand * (1 - m) + col_ * m
        sand = mix(sand, sand * 0.84, n_mid * 0.5 + 0.5)
        col = mix(col, sand, smoothstep(0.05, 0.85, desert))
        # Rock: the ranges and the rocky hills; grey stone up high, brown lower down.
        rock = mix(flat(c(139, 111, 78)), flat(c(160, 132, 98)), n_mid * 0.5 + 0.5)
        rock = mix(rock, flat(c(112, 108, 102)), smoothstep(0.15, 0.45, hgt) * 0.6)
        rocky = np.maximum(smoothstep(0.42, 0.7, self.ridges + 0.25 * smoothstep(0.15, 0.45, hgt)) * self.high, smoothstep(0.04, 0.12, self.bumps))
        rocky = np.maximum(rocky, smoothstep(0.9, 1.6, slope))
        col = mix(col, rock * (0.85 + 0.3 * (n_small[..., None] * 0.5 + 0.5)), rocky * 0.9)
        # Snow on the high ground of the snow ranges, thinner on steep faces.
        snowline = smoothstep(0.20, 0.32, hgt + 0.08 * n_small) * smoothstep(0.3, 0.6, self.snowy)
        snow = mix(flat(c(236, 241, 249)), flat(c(198, 212, 232)), smoothstep(0.0, 0.03, self.blur(self.height, 4) - self.height))
        col = mix(col, snow, snowline * (1 - smoothstep(1.4, 2.4, slope) * 0.6))
        col = mix(col, flat(c(92, 118, 52)), self.river_bank * 0.5)                         # the river's wet banks

        # Fine detail: mottling, and small dark specks of shrubs on the grass.
        col = col * (0.9 + 0.2 * (n_fine[..., None] * 0.5 + 0.5))
        specks = smoothstep(0.55, 0.85, self.fbm(0.7, 1)) * (1 - rocky) * (1 - snowline) * (1 - smoothstep(0.3, 0.8, desert))
        col = mix(col, col * 0.55, specks * 0.6)

        # Light from the north-west, baked on the relief plus a fine bumpiness the mesh doesn't carry.
        # Near the river it uses a smoothed relief, so the banks don't get painted ledges the 3D ground doesn't have.
        hs = self.height + (self.blur(self.height, 2.5) - self.height) * self.river_near
        hs = hs + 0.006 * self.fbm(1.2, 2) * self.land
        gy, gx = np.gradient(hs * self.R / SCALE)
        k = 1.0 / self.R
        nx, ny, nz = -gx * k, np.ones_like(gx), -gy * k
        ln = np.sqrt(nx * nx + ny * ny + nz * nz)
        L = np.array([-0.55, 0.62, -0.55]); L /= np.linalg.norm(L)
        lam = np.clip((nx * L[0] + ny * L[1] + nz * L[2]) / ln, 0, 1)
        ao = np.clip(1 - (self.blur(hs, 5) - hs) * 7, 0.55, 1.1)
        col = col * ((0.40 + 0.80 * lam) * ao)[..., None]
        col = np.clip(col, 0, 1) ** 0.92 * np.array([1.05, 1.02, 0.94])          # a warm, sunny grade
        self.forest_field, self.desert_field, self.rocky_field, self.snow_field = forest, desert, rocky, snowline
        self.colour = np.clip(np.where(self.land[..., None], col, c(40, 90, 140)), 0, 1)

    # ------------------------------------------------------------------ where Unity puts trees and rocks
    def props(self) -> dict:
        """Tree and rock spots, in map units (x, y) with a size factor, from the same fields as the ground colours."""
        rng = np.random.default_rng(SEED + 9)
        R = self.R
        def at(field, x, y):
            return field[np.clip((y * R).astype(int), 0, self.H - 1), np.clip((x * R).astype(int), 0, self.W - 1)]
        out = {k: [] for k in ('pine', 'leafy', 'autumn', 'snowpine', 'bush', 'crag', 'snowcrag', 'sandcrag', 'rock')}
        def put(kind, x, y, s):
            out[kind].extend([round(float(x), 2), round(float(y), 2), round(float(s), 2)] for x, y, s in zip(x, y, s))

        # Trees: a jittered grid, kept with a chance that follows the woods.
        sp = 2.3
        gx, gy = np.meshgrid(np.arange(sp / 2, VW, sp), np.arange(sp / 2, VH, sp))
        x = (gx + rng.uniform(-sp / 2, sp / 2, gx.shape)).ravel(); y = (gy + rng.uniform(-sp / 2, sp / 2, gy.shape)).ravel()
        ok = at(self.land, x, y) & (at(self.shore, x, y) > 2.5) & (at(self.river_bank, x, y) < 0.15)
        forest, desert, rocky, snow = (at(f, x, y) for f in (self.forest_field, self.desert_field, self.rocky_field, self.snow_field))
        high, snowy = at(self.high, x, y), at(self.snowy, x, y)
        dens = smoothstep(0.15, 0.7, forest) * 0.92 + 0.035
        dens = dens * (1 - smoothstep(0.2, 0.6, desert)) * (1 - rocky * 0.85) * (1 - snow * 0.9)
        dens = np.maximum(dens, 0.45 * smoothstep(0.15, 0.4, high) * (1 - rocky) * (1 - snow))
        keep = ok & (rng.random(x.shape) < dens)
        x, y, snowy = x[keep], y[keep], snowy[keep]
        s = rng.uniform(0.75, 1.3, x.shape)
        roll = rng.random(x.shape)
        snowtree = (snowy > 0.5) & (at(self.snow_field, x, y) > 0.15)
        put('snowpine', x[snowtree], y[snowtree], s[snowtree])
        o = ~snowtree
        put('pine', x[o & (roll < 0.78)], y[o & (roll < 0.78)], s[o & (roll < 0.78)])
        m = o & (roll >= 0.78) & (roll < 0.92); put('leafy', x[m], y[m], s[m])
        m = o & (roll >= 0.92); put('autumn', x[m], y[m], s[m])

        # Crags along the ranges' ridges.
        sp = 5.0
        gx, gy = np.meshgrid(np.arange(sp / 2, VW, sp), np.arange(sp / 2, VH, sp))
        x = (gx + rng.uniform(-sp / 2, sp / 2, gx.shape)).ravel(); y = (gy + rng.uniform(-sp / 2, sp / 2, gy.shape)).ravel()
        ok = at(self.land, x, y) & (at(self.shore, x, y) > 6) & (at(self.river_bank, x, y) < 0.1)
        keep = ok & (at(self.high, x, y) > 0.4) & (at(self.ridges, x, y) > 0.5) & (rng.random(x.shape) < 0.75)
        x, y = x[keep], y[keep]
        sn = at(self.snow_field, x, y) > 0.35
        s = rng.uniform(0.7, 1.4, x.shape)
        put('snowcrag', x[sn], y[sn], s[sn]); put('crag', x[~sn], y[~sn], s[~sn])

        # Rock clusters on the rocky hills.
        for hx, hy, hr, hh in self.hills:
            n = rng.integers(5, 11)
            a = rng.uniform(0, 2 * np.pi, n); d = rng.uniform(0, hr * 0.45, n)
            kind = 'sandcrag' if at(self.desert_field, np.array([hx]), np.array([hy]))[0] > 0.4 else 'crag'
            put(kind, hx + np.cos(a) * d, hy + np.sin(a) * d, rng.uniform(0.7, 1.2, n) * (hh / 0.12) * (1 - d / hr * 0.6))
        # Loose rocks and bushes on the dry and desert ground.
        sp = 7.0
        gx, gy = np.meshgrid(np.arange(sp / 2, VW, sp), np.arange(sp / 2, VH, sp))
        x = (gx + rng.uniform(-sp / 2, sp / 2, gx.shape)).ravel(); y = (gy + rng.uniform(-sp / 2, sp / 2, gy.shape)).ravel()
        ok = at(self.land, x, y) & (at(self.shore, x, y) > 3) & (at(self.river_bank, x, y) < 0.1) & (at(self.snow_field, x, y) < 0.2)
        des = at(self.desert_field, x, y)
        keep = ok & (rng.random(x.shape) < 0.12 + 0.3 * des)
        put('rock', x[keep], y[keep], rng.uniform(0.5, 1.2, keep.sum()))
        keep = ok & (des < 0.4) & (rng.random(x.shape) < 0.25)
        put('bush', x[keep], y[keep], rng.uniform(0.6, 1.1, keep.sum()))
        return out

    def texture(self) -> Image.Image:
        """The painted ground; sea pixels get the edge colour of the nearest land, so mipmaps don't bleed blue."""
        idx = ndimage.distance_transform_edt(~self.land, return_distances=False, return_indices=True)
        col = self.colour[idx[0], idx[1]]
        return Image.fromarray((col * 255 + 0.5).astype(np.uint8))

    # ------------------------------------------------------------------ the preview
    def preview(self, out: str, tilt_deg: float = 52, width: int = 1600):
        """A tilted view with sea, foam and light: not Unity, but the same relief and texture."""
        f = width / self.W
        H, W = int(self.H * f), width
        zoom = lambda a, order=1: ndimage.zoom(a, (H / a.shape[0], W / a.shape[1]) + ((1,) if a.ndim == 3 else ()), order=order)
        col = zoom(self.colour); hgt = zoom(self.height); land = zoom(self.land.astype(float), 0) > 0.5
        sd = zoom(self.sea_dist); shore = zoom(self.shore)
        ppu = W / (VW * SCALE)                                 # screen pixels per Unity unit
        t = math.radians(tilt_deg)
        # Sea: deep blue to light near the shore, foam lines, a little noise.
        rng = np.random.default_rng(7)
        waves = ndimage.gaussian_filter(rng.standard_normal((H, W)), 2.5)
        deep, shallow = np.array([18, 62, 118]) / 255, np.array([46, 128, 168]) / 255
        sea = deep + (shallow - deep) * (1 - smoothstep(0, 28, sd))[..., None]
        sea = sea * (1 + 0.12 * waves / (np.abs(waves).max() + 1e-9))[..., None]
        foam = (1 - smoothstep(0.3, 2.2, sd)) + 0.5 * np.exp(-((sd - 4.5) ** 2) / 1.2) * (waves > 0)
        sea = sea + (np.array([1, 1, 1]) - sea) * np.clip(foam, 0, 1)[..., None] * 0.8
        cliff = np.array([118, 98, 78]) / 255
        out_h = int(H * math.cos(t) + 1.6 * ppu * math.sin(t)) + 40
        img = np.zeros((out_h, W, 3)); img[:] = np.array([170, 200, 225]) / 255
        y0 = int(1.6 * ppu * math.sin(t)) + 20
        # Back to front: each map row draws a column from its top down to the sea.
        sea_rows = (np.arange(H) * math.cos(t) - (SEA * ppu) * math.sin(t) + y0).astype(int)
        cols = np.arange(W)
        for y in range(H):
            top = (y * math.cos(t) - np.where(land[y], hgt[y], SEA) * ppu * math.sin(t) + y0).astype(int)
            base = sea_rows[y]
            img[np.clip(top, 0, out_h - 1), cols] = np.where(land[y][:, None], col[y], sea[y])
            span = np.clip(base - top, 0, 200)
            for k in range(1, int(span.max()) + 1):
                m = land[y] & (span >= k)
                if not m.any():
                    break
                yy = np.clip(top[m] + k, 0, out_h - 1)
                # The face under a top: rock at the shore (the cliffs), the ground in shadow inland.
                face = np.where((shore[y][m] < 2.5)[:, None], cliff * (0.95 - 0.35 * (k / (span[m] + 1)))[:, None], col[y][m] * 0.72)
                img[yy, cols[m]] = face
        im = Image.fromarray((np.clip(img, 0, 1) * 255).astype(np.uint8))
        im.crop((0, y0, W, min(out_h, int(H * math.cos(t)) + y0))).save(out)
