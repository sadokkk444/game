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
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import dijkstra, minimum_spanning_tree
from scipy.spatial import cKDTree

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
        self._paths()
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
        r3 = (1 - np.abs(self.fbm(3.5, 2))) ** 2
        # The mountains: many sharp peaks with spurs running down from each, not smooth noise.
        peaks = self._peaks(xs, ys, high)
        self.peaks = peaks
        mtn = peaks * (0.88 + 0.12 * r3) + high * (0.05 + 0.07 * snowy) + 0.02 * high * r3
        # Rolling ground everywhere, a little higher under forests.
        rolling = 0.05 * (n_big * 0.5 + 0.5) + 0.04 * np.clip(self.fbm(16, 3), 0, 1) + 0.02 * self.blur(self.mask['forest'], 12)
        # Dunes in the deserts.
        dunes = 0.03 * (np.sin(xs * 0.35 + ys * 0.12 + n_big * 4) * 0.5 + 0.5) ** 2 * self.blur(self.mask['desert'], 8)
        # Rocky outcrops over the low land: some large groups, as in the reference, and small ones between.
        # They keep away from the lands' labels, where the names and armies go. Unity puts rock models on them.
        labels = np.array([shapes['governorates'][g]['label'] for g in IDS], float)
        bumps = np.zeros((self.H, self.W)); self.hills = []
        rng = np.random.default_rng(SEED + 5)
        for want, rlo, rhi, hlo, hhi, gap in ((24, 14, 21, 0.10, 0.17, 22), (70, 6, 10, 0.06, 0.12, 8)):
            tries = made = 0
            while made < want and tries < 30000:
                tries += 1
                x, y = rng.uniform(0, VW), rng.uniform(0, VH)
                r, hh = rng.uniform(rlo, rhi), rng.uniform(hlo, hhi)
                xi, yi = int(x * self.R), int(y * self.R)
                if not self.land[yi, xi] or self.shore[yi, xi] < r * 0.8 + 5 or high[yi, xi] > 0.2:
                    continue
                if any((x - hx) ** 2 + (y - hy) ** 2 < (hr + r * 0.5 + gap) ** 2 for hx, hy, hr, _ in self.hills):
                    continue
                if (np.hypot(labels[:, 0] - x, labels[:, 1] - y) < r * 0.7 + 8).any() or self._river_dist(x, y) < r + 5:
                    continue
                made += 1
                self.hills.append((x, y, r, hh))
                x0, x1 = max(0, int((x - r) * self.R)), min(self.W, int((x + r) * self.R) + 1)
                y0, y1 = max(0, int((y - r) * self.R)), min(self.H, int((y + r) * self.R) + 1)
                d = np.hypot(xs[y0:y1, x0:x1] - x, ys[y0:y1, x0:x1] - y) / r * (1 + 0.25 * n_small[y0:y1, x0:x1])
                bump = hh * np.clip(1 - d, 0, 1) ** 1.3 * (0.6 + 0.4 * r3[y0:y1, x0:x1])
                bumps[y0:y1, x0:x1] = np.maximum(bumps[y0:y1, x0:x1], bump)
        self.bumps = bumps
        h = BASE + rolling + dunes + bumps + mtn + 0.006 * n_small
        # Rocky cliffs all along the shore, with a slightly rounded top.
        h = h - 0.03 * (1 - smoothstep(0, 1.5, self.shore))
        h = np.maximum(h, BASE - 0.03)
        h = self._river(h)
        self.height = np.where(self.land, h, SEA - 0.06)
        # For sampling the tiles' edge points: the land's height carried out over the sea, so a point on the
        # coast takes the land's height, not a blend with the sea (which pulled the cliff tops down in streaks).
        iy, ix = ndimage.distance_transform_edt(~self.land, return_distances=False, return_indices=True)
        self.height_land = h[iy, ix]

    # Peaks: each one a cone whose foot is drawn in and out by its spurs, so ridges run down from the top.
    def _peaks(self, xs, ys, high):
        rng = np.random.default_rng(SEED + 3)
        wx, wy = self.fbm(7, 3) * 2.6, self.fbm(7, 3) * 2.6            # bends the ridges
        out = np.zeros((self.H, self.W))
        core = self.blur(self.mask['snow'], 14)
        # (terrain, how many, foot radius, height): the big ones first, then the foothills around them.
        sizes = (('snow', 13, (24, 34), (0.62, 0.95), 17), ('snow', 34, (11, 19), (0.22, 0.42), 12),
                 ('mountains', 30, (17, 26), (0.30, 0.50), 17), ('mountains', 75, (8, 14), (0.12, 0.26), 10))
        self.peak_list = []
        for kind, want, rr, hr, gap in sizes:
            made = []; tries = 0
            while len(made) < want and tries < 20000:
                tries += 1
                x, y = rng.uniform(0, VW), rng.uniform(0, VH)
                xi, yi = int(x * self.R), int(y * self.R)
                if self.mask[kind][yi, xi] < 0.5 or high[yi, xi] < 0.3 or self.shore[yi, xi] < 5 or self._river_dist(x, y) < 14:
                    continue
                if any((x - a) ** 2 + (y - b) ** 2 < gap ** 2 for a, b in made):
                    continue
                made.append((x, y))
                r = rng.uniform(*rr); hh = rng.uniform(*hr)
                if kind == 'snow':
                    hh *= 0.65 + 0.5 * min(1, core[yi, xi] / 0.8)                # highest in the middle of the range
                fit = min(r, self.shore[yi, xi] + 11) / r; r *= fit; hh *= fit              # smaller by the sea, not steeper
                self.peak_list.append((x, y, r, hh, kind))
                x0, x1 = max(0, int((x - r * 1.5) * self.R)), min(self.W, int((x + r * 1.5) * self.R) + 1)
                y0, y1 = max(0, int((y - r * 1.5) * self.R)), min(self.H, int((y + r * 1.5) * self.R) + 1)
                dx, dy = xs[y0:y1, x0:x1] - x + wx[y0:y1, x0:x1], ys[y0:y1, x0:x1] - y + wy[y0:y1, x0:x1]
                th = np.arctan2(dy, dx); d = np.hypot(dx, dy) / r
                n, ph = rng.integers(4, 7), rng.uniform(0, 2 * np.pi)
                tri = lambda a: np.abs(((a / (2 * np.pi)) % 1) * 2 - 1)           # 1 on a spur, 0 in a gully, sharp at both
                spur = 0.7 * tri(n * th + ph + 0.8 * np.sin(th + ph)) + 0.3 * tri((2 * n + 1) * th + 2.3 * ph)
                cone = np.clip(1 - d / (0.72 + 0.62 * spur), 0, 1)
                out[y0:y1, x0:x1] = np.maximum(out[y0:y1, x0:x1], hh * cone ** 1.12)
        return out

    # A river from the northern mountains to the south coast, through the middle of the map.
    RIVER = [(506, 196), (532, 236), (566, 262), (584, 300), (606, 334), (628, 362), (640, 398), (652, 440), (660, 480)]

    def _river_dist(self, x, y):
        if not hasattr(self, '_river_tree'):
            pts = np.array(self.RIVER, float)
            t = np.linspace(0, len(pts) - 1, 4000)
            line = np.column_stack([ndimage.map_coordinates(pts[:, k], [t], order=2, mode='nearest') for k in (0, 1)])
            d = np.gradient(line, axis=0); nrm = np.stack([-d[:, 1], d[:, 0]], 1); nrm /= np.linalg.norm(nrm, axis=1, keepdims=True) + 1e-9
            self.river_line = line + nrm * (np.sin(t * 2.3) * 4 + np.sin(t * 5.1) * 1.5)[:, None]
            self._river_tree = cKDTree(self.river_line)
        return self._river_tree.query((x, y))[0]

    def _river(self, h):
        self._river_dist(0, 0)
        line, n = self.river_line, len(self.river_line)
        ys, xs = np.mgrid[0:self.H, 0:self.W]
        far = 45.0
        dist, near = self._river_tree.query(np.column_stack([xs.ravel() + 0.5, ys.ravel() + 0.5]) / self.R, distance_upper_bound=far, workers=-1)
        dist = np.minimum(dist, far).reshape(self.H, self.W); near = np.minimum(near, n - 1).reshape(self.H, self.W)
        # It widens downstream: a thin stream at the source, about 4 map units at the mouth.
        width = lambda k: 0.7 + 1.5 * smoothstep(0, 0.35, k / n) + 1.3 * k / n
        half = width(near)
        # The water level: the land's height along the river, smoothed, never rising downstream,
        # and ramping down to the sea over the last stretch so the river meets the sea through a gap in the cliffs.
        xi = np.clip((line[:, 0] * self.R).astype(int), 0, self.W - 1); yi = np.clip((line[:, 1] * self.R).astype(int), 0, self.H - 1)
        sea = np.nonzero(~self.land[yi, xi] & (np.arange(n) > n // 2))[0]
        mouth = int(sea[0]) if len(sea) else n - 1
        lvl = np.minimum.accumulate(ndimage.gaussian_filter1d(h[yi, xi], n / 50)) - 0.03
        k = np.arange(n)
        lvl = np.minimum(lvl, SEA + 0.004 + np.maximum(mouth - k, 0) * (0.30 / (0.18 * n)))
        lvl = ndimage.gaussian_filter1d(lvl, n / 200); lvl[mouth:] = SEA
        level = lvl[near]
        # The valley: a bed under the water, a short clear bank, then slopes that rise gently back to the land.
        rise = np.maximum(dist - half, 0)
        valley = np.where(dist < half, level - 0.03 * (1 - smoothstep(half * 0.3, half, dist)) - 0.004,
                          level - 0.004 + 0.016 * np.minimum(rise, 1.2) + 0.022 * np.maximum(rise - 1.2, 0) + 0.0015 * rise ** 2)
        e = 0.03 * smoothstep(0.5, 4, rise)                                              # a soft join with the land
        t = np.clip(0.5 + (h - valley) / (2 * e + 1e-9), 0, 1)
        carved = np.where(e < 1e-4, np.minimum(h, valley), h * (1 - t) + valley * t - e * t * (1 - t))
        h = np.where(dist < far - 1, carved, h)
        self.river_near = 1 - smoothstep(half + 6, half + 16, dist)
        self.river_bank = (1 - smoothstep(half, half + 2.0, dist)) * self.land
        # The path for Unity's river water, in map units, with its water level and half-width (a little into the banks).
        step = n // 160
        self.river_path = [(float(line[j, 0]), float(line[j, 1]), float(lvl[j]), float(width(j) + 0.5)) for j in range(0, min(mouth + n // 50, n), step)]
        return h

    def river_mesh_points(self):
        """Points along the river's banks for the land mesh, so the waterline is a clean line, and the strip they fill."""
        pts = []
        p = np.array(self.river_path); d = np.gradient(p[:, :2], axis=0); nrm = np.stack([-d[:, 1], d[:, 0]], 1)
        nrm /= np.linalg.norm(nrm, axis=1, keepdims=True)
        pts.append(p[:, :2])                                             # the middle of the stream
        for off in (-0.5, 0.7, 2.6):                                     # from the ribbon's edge: the waterline, the bank, the slope
            for side in (-1, 1):
                pts.append(p[:, :2] + nrm * side * (p[:, 3] + off)[:, None])
        tree = cKDTree(p[:, :2])

        def in_strip(q):
            d, i = tree.query(q)
            return d < p[i, 3] + 3.8
        return np.vstack(pts), in_strip

    # Dirt paths between neighbouring lands' centres: the cheapest way over the ground, round the ranges.
    def _paths(self):
        c = 4.0                                                          # a coarse grid, in map units
        W, H = int(VW / c), int(VH / c)
        cy, cx = np.mgrid[0:H, 0:W]
        s = lambda a: ndimage.map_coordinates(a, [(cy + 0.5) * c * self.R, (cx + 0.5) * c * self.R], order=1, mode='nearest')
        wild = np.random.default_rng(SEED + 21).random((H, W))
        wild = ndimage.gaussian_filter(wild, 1.2); wild = (wild - wild.min()) / (wild.max() - wild.min())
        cost = 1 + 2.5 * wild + 10 * s(self.high) ** 2 + 40 * np.clip(s(self.bumps), 0, 0.1) * 4 + 8 * s(self.river_bank)
        cost = np.where((s(self.land.astype(float)) > 0.9) & (s(self.shore) > 5), cost, 1e5)
        idx = cy * W + cx; a, b, v = [], [], []
        for dy, dx in ((0, 1), (1, 0), (1, 1), (1, -1)):
            p = (slice(0, H - dy), slice(max(0, -dx), W - max(0, dx))); q = (slice(dy, H), slice(max(0, dx), W + min(0, dx)))
            a.append(idx[p].ravel()); b.append(idx[q].ravel()); v.append(((cost[p] + cost[q]) / 2 * math.hypot(dx, dy)).ravel())
        graph = coo_matrix((np.concatenate(v), (np.concatenate(a), np.concatenate(b))), shape=(H * W, H * W)).tocsr()
        ends = np.array([shapes['governorates'][g]['label'] for g in IDS], float)
        node = np.clip((ends[:, 1] / c).astype(int), 0, H - 1) * W + np.clip((ends[:, 0] / c).astype(int), 0, W - 1)
        dist, prev = dijkstra(graph, directed=False, indices=node, return_predecessors=True)
        between = dist[:, node]
        tree = minimum_spanning_tree(np.where(between > 5e4, 0, between)).tocoo()
        pairs = {tuple(sorted(e)) for e in zip(tree.row, tree.col)}
        pairs |= {(i, j) for i in range(len(IDS)) for j in range(i) if between[i, j] < np.median(tree.data) * 1.05}
        im = Image.new('L', (self.W, self.H), 0); dr = ImageDraw.Draw(im)
        for i, j in pairs:
            way = [node[j]]
            while way[-1] != node[i]: way.append(prev[i, way[-1]])
            xy = np.array([((k % W + 0.5) * c, (k // W + 0.5) * c) for k in way])
            if len(xy) < 3: continue
            xy = np.column_stack([ndimage.gaussian_filter1d(np.interp(np.linspace(0, len(xy) - 1, len(xy) * 8), np.arange(len(xy)), xy[:, k]), 9, mode='nearest') for k in (0, 1)])
            dr.line([(x * self.R, y * self.R) for x, y in xy], fill=255, width=1)
        d = ndimage.distance_transform_edt(np.array(im) == 0) / self.R
        edge = self.fbm(3, 2)
        self.path = (1 - smoothstep(0.55, 1.35, d + 0.35 * edge)) * (1 - smoothstep(0.35, 0.8, self.high)) * (1 - self.river_bank)
        self.path_wide = 1 - smoothstep(1.0, 3.2, d + 0.8 * edge)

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
        gy, gx = np.gradient(self.height * self.R / SCALE)
        slope = np.hypot(gx, gy)

        # The fields that choose the ground, all with organic edges (the reference picture has no borders).
        warp = self.fbm(18, 3)
        forest = np.clip(self.blur(self.mask['forest'] + 0.5 * self.mask['swamp'], 10) * 1.6 + 0.35 * warp - 0.35, 0, 1)
        forest = np.maximum(forest, smoothstep(0.32, 0.72, self.fbm(10, 3)) * 0.85 * (1 - self.high))   # woods in the plains too
        # The deserts' edges are broken up: the land is looked up at points pushed about by noise.
        px, py = self.fbm(26, 4) * 17, self.fbm(26, 4) * 17
        ragged = lambda m, sig: ndimage.map_coordinates(self.blur(m, sig), [np.arange(H)[:, None] + py * self.R, np.arange(W)[None] + px * self.R], order=1, mode='nearest')
        desert_wide = self.blur(self.mask['desert'], 14)
        desert = np.clip(ragged(self.mask['desert'], 5) * 1.25 + 0.30 * self.fbm(5, 4) - 0.12, 0, 1)
        desert = np.maximum(desert, smoothstep(0.35, 0.75, self.fbm(9, 4)) * smoothstep(0.10, 0.4, desert_wide) * 0.8)   # sandy patches outside
        # Dry, golden grass: the east and the south coast, and patches elsewhere (as in the reference).
        dry = np.clip(smoothstep(640, 860, xs) * 0.75 + smoothstep(330, 470, ys) * 0.35 + 0.45 * n_huge - 0.15, 0, 1)
        dry = np.maximum(dry, smoothstep(0.05, 0.5, desert_wide) * 0.9) * (1 - forest * 0.8)

        # The palette of the asset sheet: forest #2D5A27, grass #7FA043, dry #CBA64A, rock #8B6F4E, cliff #6E6B66, snow #E8EEF7.
        grass = mix(flat(c(84, 112, 40)), flat(c(122, 146, 58)), n_mid * 0.5 + 0.5)
        grass = mix(grass, flat(c(142, 150, 66)), smoothstep(0.1, 0.8, n_big) * 0.55)
        grass = mix(grass, flat(c(74, 108, 40)), smoothstep(0.2, 0.8, -n_big) * 0.5)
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
                m = np.clip(ragged((self.lab == IDS.index(gid)).astype(float), 5) * 1.3, 0, 1)[..., None]
                sand = sand * (1 - m) + col_ * m
        sand = mix(sand, sand * 0.84, n_mid * 0.5 + 0.5)
        col = mix(col, sand, smoothstep(0.05, 0.85, desert))
        # Bare, ochre ground around the ranges, then rock: brown low down, grey up high and on steep faces.
        arid = smoothstep(0.35, 0.8, 0.75 * self.high + 0.42 * self.fbm(20, 4)) * smoothstep(0.02, 0.2, self.high)
        earth = mix(flat(c(176, 132, 76)), flat(c(150, 112, 68)), n_mid * 0.5 + 0.5)
        col = mix(col, earth, arid * 0.85)
        rock = mix(flat(c(136, 110, 82)), flat(c(168, 142, 110)), n_small * 0.5 + 0.5)
        rock = mix(rock, flat(c(122, 118, 114)), smoothstep(0.12, 0.35, hgt) * 0.65)
        rocky = np.maximum(smoothstep(0.05, 0.14, self.peaks) * smoothstep(0.35, 0.8, slope + 0.25 * n_small), smoothstep(0.02, 0.07, self.bumps + 0.02 * n_small))
        rocky = np.maximum(rocky, smoothstep(0.9, 1.5, slope) * (1 - self.river_near))
        col = mix(col, rock, rocky * 0.92)
        # Snow: one clean white cover on the snow ranges, with dark rock showing only on the steepest faces.
        cover = np.clip(ragged(self.mask['snow'], 4) * 1.3 + 0.35 * self.fbm(7, 4) - 0.15, 0, 1)
        snowline = np.maximum(smoothstep(0.35, 0.6, cover), smoothstep(0.30, 0.40, self.peaks + 0.06 * n_small) * smoothstep(0.02, 0.2, self.blur(self.mask['snow'], 14)))
        snow = mix(flat(c(246, 249, 254)), flat(c(222, 232, 246)), smoothstep(0.0, 0.05, self.blur(self.height, 3) - self.height))
        stone = mix(flat(c(92, 84, 80)), flat(c(128, 112, 98)), n_small * 0.5 + 0.5)
        # Snow lies on the sunny north-west faces and the gentle ground; the faces turned away are the bare ones.
        big_y, big_x = np.gradient(self.blur(self.height, 0.8) * self.R / SCALE)
        away = np.clip(-(big_x + big_y) / (np.hypot(big_x, big_y) + 0.15) / 1.41, -1, 1)
        bare = smoothstep(1.75, 2.05, np.hypot(big_x, big_y) + 0.75 * away + 0.3 * self.fbm(3, 3)) * smoothstep(0.08, 0.2, self.peaks)
        col = mix(col, mix(snow, stone, bare * 0.92), snowline)
        # Dirt paths, worn pale.
        dirt = mix(flat(c(196, 164, 104)), flat(c(176, 142, 88)), n_small * 0.5 + 0.5)
        dirt = mix(dirt, flat(c(150, 112, 66)), np.maximum(smoothstep(0.3, 0.8, dry), desert) * 0.8)    # darker on pale ground
        trail = self.path * (1 - snowline) * (0.62 + 0.25 * n_mid)
        col = mix(col, dirt, np.clip(trail, 0, 1) * 0.85)
        col = mix(col, flat(c(92, 118, 52)), self.river_bank * 0.5)                         # the river's wet banks

        # Fine detail: mottling, and small dark specks of shrubs on the grass.
        col = col * (1 - (0.10 - 0.07 * snowline) * (0.5 - 0.5 * n_fine))[..., None]
        specks = smoothstep(0.55, 0.85, self.fbm(0.7, 1)) * (1 - rocky) * (1 - snowline) * (1 - smoothstep(0.3, 0.8, desert)) * (1 - self.path)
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
        ao = np.clip(1 - (self.blur(hs, 4) - hs) * 5, 0.6, 1.08)
        # Unity's sun lights the relief again, so this is only a light touch; on snow, blue shadows and no grey.
        shade = (0.66 + 0.46 * lam) * ao
        keep = snowline * (1 - bare)
        white = (0.90 + 0.12 * lam)[..., None] * np.array([1, 1, 1]) * (1 - 0.35 * np.clip(1 - ao, 0, 1)[..., None] * np.array([1.3, 1.0, 0.5]))
        col = col * (shade[..., None] * (1 - keep[..., None]) + white * keep[..., None])
        col = np.clip(col, 0, 1) ** 0.92 * np.array([1.05, 1.02, 0.94])          # a warm, sunny grade
        self.forest_field, self.desert_field, self.rocky_field, self.snow_field, self.arid_field = forest, desert, rocky, snowline, arid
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
        ok = at(self.land, x, y) & (at(self.shore, x, y) > 2.5) & (at(self.river_bank, x, y) < 0.15) & (at(self.path_wide, x, y) < 0.4)
        forest, desert, rocky, snow = (at(f, x, y) for f in (self.forest_field, self.desert_field, self.rocky_field, self.snow_field))
        high, snowy = at(self.high, x, y), at(self.snowy, x, y)
        dens = smoothstep(0.15, 0.7, forest) * 0.92 + 0.035
        dens = dens * (1 - smoothstep(0.2, 0.6, desert)) * (1 - rocky * 0.85) * (1 - snow * 0.9)
        patch = at(smoothstep(0.1, 0.5, self.fbm(8, 3)), x, y)                                # trees in groups on the ranges and the snow
        dens = dens * (1 - 0.8 * at(self.arid_field, x, y)) + 0.42 * patch * smoothstep(0.15, 0.4, high) * (1 - rocky)
        dens = np.where(at(self.peaks, x, y) > 0.3, 0, dens)
        autumn = at(smoothstep(0.35, 0.75, self.fbm(14, 2)), x, y)                             # autumn trees grow in groups too
        keep = ok & (rng.random(x.shape) < dens)
        x, y, snowy, autumn = x[keep], y[keep], snowy[keep], autumn[keep]
        s = rng.uniform(0.75, 1.3, x.shape)
        roll = rng.random(x.shape)
        snowtree = (snowy > 0.5) & (at(self.snow_field, x, y) > 0.15)
        put('snowpine', x[snowtree], y[snowtree], s[snowtree])
        o = ~snowtree
        red = o & (rng.random(x.shape) < 0.012 + 0.30 * autumn)
        o &= ~red
        put('pine', x[o & (roll < 0.82)], y[o & (roll < 0.82)], s[o & (roll < 0.82)])
        put('leafy', x[o & (roll >= 0.82)], y[o & (roll >= 0.82)], s[o & (roll >= 0.82)])
        put('autumn', x[red], y[red], s[red])

        # Crags around the peaks, smaller away from the top.
        for px, py, pr, ph, kind in self.peak_list:
            n = int(rng.integers(1, 4) if kind == 'snow' else rng.integers(2, 6))
            a = rng.uniform(0, 2 * np.pi, n); d = rng.uniform(0.25, 0.75, n) * pr
            x, y = px + np.cos(a) * d, py + np.sin(a) * d
            keep = at(self.land, x, y) & (at(self.shore, x, y) > 4) & (at(self.river_bank, x, y) < 0.1)
            x, y = x[keep], y[keep]; sn = at(self.snow_field, x, y) > 0.4
            s = rng.uniform(0.6, 1.2, x.shape)
            put('snowcrag', x[sn], y[sn], s[sn]); put('crag', x[~sn], y[~sn], s[~sn])

        # The rocky outcrops: crags packed together, tallest in the middle.
        for hx, hy, hr, hh in self.hills:
            n = int(rng.integers(16, 26) if hr > 12 else rng.integers(4, 9))
            a = rng.uniform(0, 2 * np.pi, n); d = np.sqrt(rng.uniform(0, 1, n)) * hr * 0.62
            x, y = hx + np.cos(a) * d, hy + np.sin(a) * d * 0.8
            s = (1.75 if hr > 12 else 1.0) * rng.uniform(0.6, 1.15, n) * (1.15 - 0.75 * d / hr)
            kind = 'sandcrag' if at(self.desert_field, np.array([hx]), np.array([hy]))[0] > 0.4 else 'crag'
            put(kind, x, y, s)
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
