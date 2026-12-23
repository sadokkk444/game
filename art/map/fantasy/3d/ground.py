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

from erosion import erode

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


def _rough_outlines(step: float = 1.0):
    """Each land's outline as close points, with the coast broken up: coves, points and small notches.
    Points are moved by one field that fades out inland, so lands still share every border point exactly.
    Returns {id: (points, on_sea)}; on_sea[i] is for the piece from point i to the next one."""
    key = lambda p: (round(p[0], 3), round(p[1], 3))
    raw = {g: outline(shapes['governorates'][g]['path']) for g in IDS}
    uses = {}
    for pts in raw.values():
        for a, b in zip(pts, pts[1:] + pts[:1]):
            e = frozenset((key(a), key(b))); uses[e] = uses.get(e, 0) + 1
    out, coast = {}, []
    for g, pts in raw.items():
        ring, sea = [], []
        for a, b in zip(pts, pts[1:] + pts[:1]):
            n = max(1, math.ceil(math.dist(a, b) / step))
            lo, hi = (a, b) if key(a) <= key(b) else (b, a)
            seg = [(lo[0] + (hi[0] - lo[0]) * i / n, lo[1] + (hi[1] - lo[1]) * i / n) for i in range(n + 1)]
            if lo is not a: seg.reverse()
            on = uses[frozenset((key(a), key(b)))] == 1
            ring += seg[:-1]; sea += [on] * n
            if on: coast += seg
        out[g] = (np.array(ring), sea)
    rng = np.random.default_rng(SEED + 40)
    tree = cKDTree(np.array(coast))
    def wobble(q):
        d = np.zeros_like(q)
        for size, amp in ((34, 4.5), (13, 3.0), (5.5, 1.5)):
            gh, gw = int(VH / size) + 5, int(VW / size) + 5
            for k in (0, 1):
                grid = rng_grids.setdefault((size, k), rng.standard_normal((gh, gw)))
                d[:, k] += amp * ndimage.map_coordinates(grid, [q[:, 1] / size + 1.5, q[:, 0] / size + 1.5], order=3, mode='nearest') * 0.8
        return d
    rng_grids = {}
    plain = {g: ring.copy() for g, (ring, _sea) in out.items()}
    for g, (ring, sea) in out.items():
        near = np.exp(-(tree.query(ring)[0] / 7) ** 2)[:, None]
        out[g] = (ring + wobble(ring) * near, sea)
    # Where a notch folds over itself or pinches, calm its points (the same way for every land that shares them):
    # no point of an outline may come inside the circle drawn on one of its pieces, so the mesh always follows it.
    for _ in range(60):
        calm = set()
        for g, (ring, _sea) in out.items():
            n, nxt = len(ring), np.roll(ring, -1, 0)
            mid, r = (ring + nxt) / 2, np.linalg.norm(nxt - ring, axis=1) / 2
            for i, near_pts in enumerate(cKDTree(ring).query_ball_point(mid, r * 1.02 + 1e-9)):
                for j in near_pts:
                    if j in (i, (i + 1) % n): continue
                    calm |= {key(plain[g][k % n]) for c in (i, i + 1, j) for k in range(c - 2, c + 3)}
        moved = False
        if not calm: break
        for g, (ring, sea) in out.items():
            soft = np.array([key(q) in calm for q in plain[g]])
            moved |= bool(soft.any() and np.abs(ring[soft] - plain[g][soft]).max() > 1e-3)
            ring[soft] = plain[g][soft] + 0.7 * (ring[soft] - plain[g][soft])
        if not moved: break
    return out


def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1)
    return t * t * (3 - 2 * t)


OUTLINES = _rough_outlines()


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
            dr.polygon([(x * self.R, y * self.R) for x, y in OUTLINES[gid][0]], fill=n)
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
    # The ranges' crests, in map units, with their strength: the snow ranges, then the rocky middle ones.
    SNOW = [[(300, 112, .5), (345, 92, .75), (392, 78, 1.15), (418, 80, 1.5), (446, 98, .9), (476, 130, .7)], [(418, 80, 1.3), (428, 112, .9), (416, 138, .6)],
            [(345, 92, .6), (336, 122, .45)], [(722, 92, .9), (750, 78, 1.35), (782, 82, .9), (806, 94, .5)], [(750, 78, 1), (760, 104, .75), (742, 124, .4)]]
    ROCKY = [[(262, 204, .5), (300, 206, .6), (340, 188, .75), (385, 172, .85), (430, 172, .75), (470, 168, .6)], [(340, 188, .6), (352, 214, .4)],
             [(268, 250, .45), (310, 244, .7), (352, 262, .8), (398, 246, 1.0), (430, 230, .7), (462, 212, .5)], [(398, 246, .85), (414, 284, .6)], [(310, 244, .6), (300, 272, .4)],
             [(398, 246, .8), (384, 222, .45)], [(528, 204, .5), (548, 222, .7), (566, 212, .5)], [(590, 222, .5), (620, 212, .8), (652, 238, .6)], [(620, 212, .65), (612, 256, .45)]]

    def _crest(self, pts, width):
        ys, xs = np.mgrid[0:self.H, 0:self.W] / self.R
        out = np.zeros((self.H, self.W))
        for (x0, y0, a0), (x1, y1, a1) in zip(pts, pts[1:]):
            dx, dy = x1 - x0, y1 - y0
            t = np.clip(((xs - x0) * dx + (ys - y0) * dy) / (dx * dx + dy * dy), 0, 1)
            out = np.maximum(out, (a0 + (a1 - a0) * t) * np.exp(-(np.hypot(xs - x0 - t * dx, ys - y0 - t * dy) / width) ** 2))
        return out

    @staticmethod
    def _outcrops():
        """Where the rocky outcrops stand on the low land: (x, y, radius, large). Away from labels, river, coast and ranges."""
        g = Ground.__new__(Ground); g.R = 1; g.W, g.H = int(VW), int(VH); g.rng = np.random.default_rng(SEED); g._lands()
        high = g.blur(g.mask['mountains'] + g.mask['snow'], 8)
        labels = np.array([shapes['governorates'][i]['label'] for i in IDS], float)
        rng = np.random.default_rng(SEED + 5); out = []
        for want, rlo, rhi, gap, big in ((30, 13, 21, 17, True), (60, 4, 8, 8, False)):
            made = tries = 0
            while made < want and tries < 30000:
                tries += 1
                x, y, r = rng.uniform(0, VW), rng.uniform(0, VH), rng.uniform(rlo, rhi)
                xi, yi = int(x), int(y)
                if not g.land[yi, xi] or g.shore[yi, xi] < r * 0.8 + 5 or high[yi, xi] > 0.3: continue
                if any((x - a) ** 2 + (y - b) ** 2 < (c + r * 0.5 + gap) ** 2 for a, b, c, _ in out): continue
                if (np.hypot(labels[:, 0] - x, labels[:, 1] - y) < r * 0.7 + 8).any() or g._river_dist(x, y) < r + 6: continue
                out.append((x, y, r, big)); made += 1
        return out

    def _carve(self):
        """The ranges: pushed up along their crests, then cut by running water (erosion.py), coarse first, then finer."""
        g = Ground.__new__(Ground); g.R = 1; g.W, g.H = int(VW), int(VH); g.rng = np.random.default_rng(SEED + 1); g._lands()
        wx, wy = g.fbm(40, 4) * 12, g.fbm(40, 4) * 12
        ys, xs = np.mgrid[0:g.H, 0:g.W].astype(float)
        warp = lambda a: ndimage.map_coordinates(a, [ys + wy, xs + wx], order=1, mode='nearest')
        snow, rocky = np.zeros((g.H, g.W)), np.zeros((g.H, g.W))
        for p in self.SNOW: snow = np.maximum(snow, g._crest(p, 24) + 0.35 * g._crest(p, 9))
        for p in self.ROCKY: rocky = np.maximum(rocky, 0.62 * g._crest(p, 12) + 0.22 * g._crest(p, 5))
        peaks = np.clip(0.8 + 0.7 * g.fbm(26, 2), 0.2, 1.5)                              # summits and passes along a crest
        snow, rocky = warp(snow), warp(rocky)
        up = np.maximum(snow, rocky) * peaks
        # Foothills around the ranges, and worn little hills in the deserts.
        hilly = smoothstep(0.1, 0.5, g.blur(g.mask['mountains'] + 0.5 * g.mask['snow'], 10))
        up = np.maximum(up, hilly * 0.85 * smoothstep(-0.05, 0.85, g.fbm(11, 4)) * (1 - 0.6 * np.abs(g.fbm(20, 3))))
        up = np.maximum(up, g.blur(g.mask['desert'], 8) * 0.30 * smoothstep(0.35, 0.95, g.fbm(15, 4)))
        self.hills = self._outcrops()
        rough = 1 + 0.45 * g.fbm(6, 3)
        for x, y, r, big in self.hills:
            d = np.hypot(xs - x, (ys - y) * 1.25) / (r * rough)
            up = np.maximum(up, (0.30 if big else 0.22) * np.exp(-(d * 1.25) ** 2))
        up = np.clip(up * (1 + 0.25 * g.fbm(8, 3)) - 0.10, 0, None)
        g._river_dist(0, 0)
        rd = g._river_tree.query(np.column_stack([xs.ravel(), ys.ravel()]), workers=-1)[0].reshape(g.H, g.W)
        up *= np.clip(g.shore / 8, 0, 1) * smoothstep(5, 22, rd)
        h = up * 6 + (g.fbm(9, 3) + 1) * 0.8 * (up > 0)
        h, flow = erode(h, up * 0.30, g.land, 1.0, 240, k=0.05, soften=0.20, talus=1.25)
        f = Ground.__new__(Ground); f.R = 2; f.W, f.H = int(VW * 2), int(VH * 2); f.rng = np.random.default_rng(SEED + 2); f._lands()
        h = ndimage.zoom(h, 2, order=3); flow = ndimage.zoom(flow, 2, order=1); u = ndimage.zoom(up, 2, order=1)
        h += f.fbm(5, 3) * 1.0 * np.clip(u * 2, 0, 1)
        h, flow = erode(h, u * 0.30, f.land, 0.5, 70, k=0.05, soften=0.26, talus=1.4, area=flow)
        # Scree and fans spread out at the mountains' feet.
        h = 0.86 * h + (0.40 * ndimage.gaussian_filter(h, 8) + 0.35 * ndimage.gaussian_filter(h, 22)) * np.clip(f.shore / 10, 0, 1)
        big = self.R / 2
        fit = lambda a, o: ndimage.zoom(a, big, order=o)[:self.H, :self.W]
        self.up = fit(u, 1)
        self.snow_share = ndimage.zoom(snow / (snow + rocky + 0.05), self.R, order=1)[:self.H, :self.W]
        self.flow = np.maximum(fit(flow, 1), 0.25)
        return np.maximum(fit(h, 3), 0) * SCALE * (1.02 - 0.26 * self.snow_share)

    def _height(self):
        n_big, n_small = self.fbm(40), self.fbm(4, 3)
        mtn = self._carve()
        self.peaks = mtn
        self.high = smoothstep(0.02, 0.22, self.blur(mtn, 3))
        self.slope0 = np.hypot(*np.gradient(mtn * self.R / SCALE))
        # Rolling ground everywhere, a little higher under forests; low wind-blown dunes in the deserts.
        rolling = 0.05 * (n_big * 0.5 + 0.5) + 0.04 * np.clip(self.fbm(16, 3), 0, 1) + 0.02 * self.blur(self.mask['forest'], 12) + 0.010 * self.fbm(7, 3)
        dunes = 0.022 * (1 - np.abs(self.fbm(11, 3))) ** 2 * self.blur(self.mask['desert'], 8)
        # Broken rock on the steep faces: ledges and cracks too small for the erosion's grid.
        rough = (1 - np.abs(self.fbm(3.2, 4))) ** 2 - 0.5
        crag = 0.030 * rough * smoothstep(0.5, 1.2, self.slope0) * smoothstep(0.03, 0.12, mtn)
        h = BASE + rolling + dunes + mtn + crag + 0.004 * n_small
        h = h - 0.03 * (1 - smoothstep(0, 1.5, self.shore))
        h = np.maximum(h, BASE - 0.04)
        h = self._river(h)
        self.height = np.where(self.land, h, SEA - 0.06)
        # For sampling the tiles' edge points: the land's height carried out over the sea, so a point on the
        # coast takes the land's height, not a blend with the sea (which pulled the cliff tops down in streaks).
        iy, ix = ndimage.distance_transform_edt(~self.land, return_distances=False, return_indices=True)
        self.height_land = h[iy, ix]

    # A river from the northern mountains to the south coast, through the middle of the map.
    RIVER = [(506, 196), (532, 236), (566, 262), (584, 300), (606, 334), (628, 362), (640, 398), (652, 440), (660, 480)]

    def _river_dist(self, x, y):
        if not hasattr(self, '_river_tree'):
            pts = np.array(self.RIVER, float)
            t = np.linspace(0, len(pts) - 1, 4000)
            line = np.column_stack([ndimage.map_coordinates(pts[:, k], [t], order=2, mode='nearest') for k in (0, 1)])
            d = np.gradient(line, axis=0); nrm = np.stack([-d[:, 1], d[:, 0]], 1); nrm /= np.linalg.norm(nrm, axis=1, keepdims=True) + 1e-9
            self.river_line = line + nrm * (np.sin(t * 2.3) * 4 + np.sin(t * 5.1) * 2.2 + np.sin(t * 9.7 + 1) * 1.9 + np.sin(t * 16.3 + 2) * 0.8)[:, None]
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
        width = lambda k: (0.6 + 1.2 * smoothstep(0, 0.35, k / n) + 1.4 * k / n) * (1 + 0.22 * np.sin(k / n * 61) + 0.14 * np.sin(k / n * 143 + 1))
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
        # Uneven banks: little bays, bars and bumps, so the waterline is never a clean curve.
        valley = valley + (0.014 * self.fbm(3.5, 3) + 0.006 * self.fbm(1.4, 2)) * smoothstep(half * 0.45, half, dist) * (1 - smoothstep(4, 12, rise)) * smoothstep(0.02, 0.06, level - SEA)
        e = 0.03 * smoothstep(0.5, 4, rise)                                              # a soft join with the land
        t = np.clip(0.5 + (h - valley) / (2 * e + 1e-9), 0, 1)
        carved = np.where(e < 1e-4, np.minimum(h, valley), h * (1 - t) + valley * t - e * t * (1 - t))
        h = np.where(dist < far - 1, carved, h)
        self.river_near = 1 - smoothstep(half + 6, half + 16, dist)
        self.river_bank = (1 - smoothstep(half, half + 2.0, dist)) * self.land
        # The path for Unity's river water, in map units, with its water level and half-width (it runs into the banks, which draw the real waterline).
        step = n // 260
        self.river_path = [(float(line[j, 0]), float(line[j, 1]), float(lvl[j]), float(width(j) + 1.5)) for j in range(0, min(mouth + n // 50, n), step)]
        return h

    def river_mesh_points(self):
        """Points along the river's banks for the land mesh, so the waterline is a clean line, and the strip they fill."""
        pts = []
        p = np.array(self.river_path); d = np.gradient(p[:, :2], axis=0); nrm = np.stack([-d[:, 1], d[:, 0]], 1)
        nrm /= np.linalg.norm(nrm, axis=1, keepdims=True)
        pts.append(p[:, :2])                                             # the middle of the stream
        for off in (-2.3, -1.5, -0.8, 0.0, 1.0, 2.6):                    # from the ribbon's edge: the bed, the waterline, the bank, the slope
            for side in (-1, 1):
                pts.append(p[:, :2] + nrm * side * np.maximum(p[:, 3] + off, 0.3 + 0.1 * (off + 2.3))[:, None])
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
        cost = 1 + 2.5 * wild + 10 * s(self.high) ** 2 + 60 * np.clip(s(self.peaks), 0, 0.2) + 8 * s(self.river_bank)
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
        mix = lambda a, b, t: a + (b - a) * np.clip(t, 0, 1)[..., None]
        flat = lambda col: np.broadcast_to(col, (H, W, 3))
        # Paths wander instead of running straight.
        yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
        wy, wx = self.fbm(13, 3) * 3.2 * self.R, self.fbm(13, 3) * 3.2 * self.R
        self.path, self.path_wide = (ndimage.map_coordinates(a, [yy + wy, xx + wx], order=1, mode='nearest') for a in (self.path, self.path_wide))
        n_huge, n_big, n_mid, n_small, n_fine = self.fbm(70, 4), self.fbm(26, 5), self.fbm(9, 5), self.fbm(2.8, 4), self.fbm(0.9, 2)
        xs = np.arange(W)[None] / self.R; ys = np.arange(H)[:, None] / self.R
        hgt = self.height - BASE
        gy, gx = np.gradient(self.height * self.R / SCALE)
        slope = np.hypot(gx, gy)
        # Every field is looked up at points pushed about by noise, so no edge is round or straight.
        px, py = self.fbm(24, 5) * 16, self.fbm(24, 5) * 16
        ragged = lambda m, sig: ndimage.map_coordinates(self.blur(m, sig), [(ys + py) * self.R, (xs + px) * self.R], order=1, mode='nearest')

        woods = ragged(self.mask['forest'] + 0.5 * self.mask['swamp'], 6)
        forest = np.clip(woods * 1.35 + 0.45 * n_mid - 0.25, 0, 1) * smoothstep(0.1, 0.35, woods)
        groves = smoothstep(0.15, 0.80, self.fbm(13, 4)) * 0.8
        desert = np.clip(ragged(self.mask['desert'], 5) * 1.35 + 0.35 * n_mid - 0.15, 0, 1)
        desert = smoothstep(0.25, 0.7, desert)
        # Dry ground: the east, the south, round the deserts and the ranges.
        near_desert, near_range = self.blur(self.mask['desert'], 18), self.blur(self.mask['mountains'], 12)
        dry = smoothstep(660, 880, xs + 60 * n_big) * 0.75 + smoothstep(330, 450, ys + 30 * n_big) * 0.30 + smoothstep(0.04, 0.4, near_desert) * 0.9 + 0.40 * n_huge + 0.38 * n_mid - 0.36
        # Two wide dry regions, as in the reference picture: golden hills in the east, pale sand along the middle of the south coast.
        zone = lambda cx, cy, rx, ry: smoothstep(1.15, 0.75, np.hypot((xs + px - cx) / rx, (ys + py - cy) / ry) + 0.22 * n_mid)
        gold = np.maximum(np.maximum(zone(905, 205, 62, 85), zone(838, 112, 48, 42)), 0.8 * zone(792, 128, 38, 26))
        pale = np.maximum(zone(575, 402, 78, 36), 0.9 * zone(500, 366, 60, 24))
        dry = np.clip(np.maximum(dry, np.maximum(gold, pale)), 0, 1) * (1 - 0.75 * forest)
        groves = groves * (1 - smoothstep(0.35, 0.8, dry)) * (1 - desert)
        forest = np.maximum(forest, groves) * (1 - desert)

        # Grass in many greens and olive, thinning to straw and bare earth.
        grass = mix(flat(c(70, 104, 24)), flat(c(112, 138, 36)), n_mid * 0.6 + 0.5)
        grass = mix(grass, flat(c(146, 148, 58)), smoothstep(0.1, 0.9, n_small + 0.5 * n_big) * 0.55)
        straw = mix(flat(c(178, 146, 88)), flat(c(150, 128, 72)), n_small * 0.5 + 0.5)
        col = mix(grass, straw, smoothstep(0.25, 0.7, dry + 0.25 * n_small))
        col = mix(col, mix(flat(c(46, 72, 22)), flat(c(70, 96, 30)), n_small * 0.5 + 0.5), smoothstep(0.2, 0.85, forest + 0.15 * n_small) * 0.85)
        col = mix(col, mix(flat(c(206, 156, 62)), flat(c(176, 132, 58)), n_small * 0.5 + 0.5), gold * 0.85)
        col = mix(col, mix(flat(c(190, 160, 118)), flat(c(166, 134, 92)), n_small * 0.5 + 0.5), pale * 0.9)
        # The deserts: red in the west, yellow, pale and golden ones.
        sand = flat(c(192, 154, 96)).copy()
        for gid, hue in {'sunscar': c(188, 86, 50), 'redsand': c(208, 152, 62), 'dustgate': c(194, 164, 120), 'mirage': c(206, 158, 84)}.items():
            sand = mix(sand, flat(hue), np.clip(ragged((self.lab == IDS.index(gid)).astype(float), 6) * 1.5, 0, 1))
        sand = mix(sand, flat(c(190, 160, 118)), pale * 0.8)
        sand = sand * (1 + 0.10 * n_mid + 0.07 * n_small)[..., None]
        col = mix(col, sand, desert)
        # Bare ochre earth around the rocky ranges, in broken patches.
        earth = mix(flat(c(172, 124, 68)), flat(c(142, 104, 62)), n_small * 0.6 + 0.5)
        arid = smoothstep(0.35, 0.65, near_range * 0.95 + 0.60 * n_mid + 0.40 * n_big + 0.25 * self.high - 0.15) * (1 - 0.8 * self.snow_share)
        col = mix(col, earth, arid * 0.9)
        # Rock: brown and grey bands on the steep faces, pale scree where water runs, dark cracks.
        bands = np.sin((self.height * 95 + 3.2 * n_mid + 1.2 * n_small) * 2.0) * 0.5 + 0.5
        warm = mix(flat(c(152, 112, 74)), flat(c(112, 84, 62)), bands * 0.45)
        grey = mix(flat(c(132, 122, 112)), flat(c(92, 86, 82)), bands * 0.45)
        rock = mix(warm, grey, smoothstep(-0.3, 0.6, n_big + 0.6 * self.snow_share + 0.5 * smoothstep(0.25, 0.6, hgt)))
        rock = rock * (1 + 0.16 * n_small + 0.10 * n_fine)[..., None]
        rocky = smoothstep(0.42, 0.72, slope + 0.16 * n_small) * smoothstep(0.03, 0.08, self.peaks) * (1 - self.river_near)
        col = mix(col, rock, rocky)
        gully = smoothstep(2.2, 5.0, np.log(self.flow)) * smoothstep(0.04, 0.15, self.peaks)
        col = mix(col, flat(c(184, 152, 108)), gully * 0.45)
        # Snow: lies wherever the ground can hold it, blown off the sharp and steep rock.
        cover = ragged(self.mask['snow'], 4) * 1.3 + 0.35 * n_mid + 0.8 * smoothstep(0.35, 0.8, self.peaks) * self.snow_share - 0.12 * (1 - self.snow_share)
        cover = smoothstep(0.42, 0.56, cover + 0.12 * n_small)
        hollow = 0.6 * (self.blur(self.height, 1.2) - self.height) + 0.4 * (self.blur(self.height, 3.5) - self.height)                                   # above 0 in hollows
        ridge = smoothstep(0.004, 0.02, -hollow)
        ny = 1 / np.sqrt(1 + slope ** 2)
        hold = ny + 5.5 * hollow + 0.025 * n_small + 0.06 * n_mid + 0.05 * smoothstep(1.5, 4, np.log(self.flow)) + 0.10 * (gx - 0.4 * gy) / (slope + 0.2)           # a bit less on the faces turned from the sun
        holds = smoothstep(0.53, 0.61, hold + 0.10 * smoothstep(0.25, 0.7, self.peaks))
        snow = mix(flat(c(218, 224, 234)), flat(c(188, 203, 226)), smoothstep(-0.005, 0.03, hollow + 0.006 * n_mid))
        stone = mix(rock, flat(c(104, 84, 72)), np.full((H, W), 0.45)) * (0.9 - 0.15 * ridge)[..., None]
        col = mix(col, mix(stone, snow, holds), cover)
        lying = cover * holds
        bank = mix(flat(c(142, 120, 84)), flat(c(98, 84, 60)), n_small * 0.6 + 0.5)          # the river's banks: gravel and mud, in places grown over
        col = mix(col, bank, np.clip(self.river_bank * (0.75 + 0.8 * n_mid), 0, 0.9))
        # Dirt paths, worn pale.
        dirt = mix(flat(c(184, 150, 98)), flat(c(158, 122, 76)), n_small * 0.5 + 0.5)
        dirt = mix(dirt, flat(c(140, 102, 62)), np.maximum(smoothstep(0.3, 0.8, dry), desert) * 0.7)  # darker on pale ground
        col = mix(col, dirt, np.clip(self.path * (1 - lying) * (0.75 + 0.35 * n_mid), 0, 1) * 0.8)
        # Scattered shrubs and stones, as specks.
        specks = smoothstep(0.5, 0.8, self.fbm(0.8, 1) + 0.25 * n_mid) * (1 - rocky) * (1 - lying) * (1 - self.path)
        col = mix(col, col * np.array([0.55, 0.62, 0.45]), specks * (0.55 - 0.35 * desert))
        col = col * (1 + (0.09 - 0.07 * lying) * n_fine)[..., None]

        # Shade in hollows only: the sun and its shadows are Unity's, from the normal map below.
        hs = self.height + (self.blur(self.height, 2.5) - self.height) * self.river_near
        ao = np.clip(1 - (self.blur(hs, 4) - hs) * 3.2 - (self.blur(hs, 1.2) - hs) * 7, 0.5, 1.10)
        ao = 1 - (1 - ao) * (1 - 0.45 * lying)
        col = col * (ao[..., None] ** np.array([0.85, 1.0, 1.05]))
        self.forest_field, self.desert_field, self.rocky_field, self.snow_field, self.arid_field, self.dry_field = forest, desert, rocky, cover, arid, dry
        self.colour = np.clip(np.where(self.land[..., None], col, c(40, 90, 140)), 0, 1)
        # The fine relief as a normal map (x east, y up, z north), and what the ground is made of: rock, plants, snow.
        hs = hs + (0.0035 * self.fbm(1.0, 2) + 0.004 * n_small * rocky) * (1 - 0.8 * lying)
        gy, gx = np.gradient(hs * self.R / SCALE)
        ln = np.sqrt(1 + gx * gx + gy * gy)
        self.normal = np.stack([-gx / ln, 1 / ln, gy / ln], -1)
        plants = np.clip(1 - dry * 0.6, 0, 1) * (1 - desert) * (1 - rocky) * (1 - arid * 0.8) * (1 - lying)
        self.kinds = np.stack([np.maximum(rocky, cover * (1 - holds)), plants, lying], -1)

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

        # Trees: a jittered grid, kept with a chance that follows the woods; none on steep rock.
        steep = np.hypot(*np.gradient(self.blur(self.height, 0.8) * self.R / SCALE))
        sp = 2.75
        gx, gy = np.meshgrid(np.arange(sp / 2, VW, sp), np.arange(sp / 2, VH, sp))
        x = (gx + rng.uniform(-sp / 2, sp / 2, gx.shape)).ravel(); y = (gy + rng.uniform(-sp / 2, sp / 2, gy.shape)).ravel()
        ok = at(self.land, x, y) & (at(self.shore, x, y) > 1.8) & (at(self.river_bank, x, y) < 0.15) & (at(self.path_wide, x, y) < 0.4) & (at(steep, x, y) < 0.85)
        forest, desert, rocky, snow, arid, dry = (at(f, x, y) for f in (self.forest_field, self.desert_field, self.rocky_field, self.snow_field, self.arid_field, self.dry_field))
        grove = at(smoothstep(0.25, 0.6, self.fbm(7, 4)), x, y)
        clearing = at(smoothstep(-0.50, 0.05, self.fbm(20, 4)), x, y)
        dens = smoothstep(0.15, 0.6, forest) * (0.10 + 0.88 * clearing) * (1 - 0.6 * rocky) + 0.02
        dens = np.maximum(dens, 0.22 * grove * (1 - desert) * (1 - 0.5 * dry))
        dens = np.maximum(dens * (1 - 0.85 * arid), 0.30 * grove * arid)
        dens = np.where(snow > 0.5, 0.75 * at(smoothstep(0.1, 0.45, self.fbm(9, 4)), x, y), dens) * (1 - 0.9 * desert)
        dens = np.where(at(self.peaks, x, y) > 0.55, 0, dens)
        autumn = at(smoothstep(0.35, 0.75, self.fbm(14, 2)), x, y)                             # autumn trees grow in groups
        keep = ok & (rng.random(x.shape) < dens)
        x, y, snow, autumn, forest, dry = (a[keep] for a in (x, y, snow, autumn, forest, dry))
        s = np.clip(rng.normal(1.0, 0.22, x.shape), 0.5, 1.6) * 1.42 * (0.85 + 0.25 * smoothstep(0.3, 0.8, forest))
        roll = rng.random(x.shape)
        put('snowpine', x[snow > 0.5], y[snow > 0.5], s[snow > 0.5])
        o = snow <= 0.5
        red = o & (rng.random(x.shape) < 0.008 + 0.22 * autumn); o &= ~red
        broad = roll > 0.80 - 0.25 * dry
        put('pine', x[o & ~broad], y[o & ~broad], s[o & ~broad]); put('leafy', x[o & broad], y[o & broad], s[o & broad]); put('autumn', x[red], y[red], s[red])

        # Broken rock on the steep sides of the ranges, in runs along the ridges.
        sp = 4.2
        gx, gy = np.meshgrid(np.arange(sp / 2, VW, sp), np.arange(sp / 2, VH, sp))
        x = (gx + rng.uniform(-sp / 2, sp / 2, gx.shape)).ravel(); y = (gy + rng.uniform(-sp / 2, sp / 2, gy.shape)).ravel()
        near = at(self.peaks, x, y)
        keep = at(self.land, x, y) & (at(self.shore, x, y) > 4) & (at(self.river_bank, x, y) < 0.05) & (near > 0.05) & (at(steep, x, y) > 0.45) & (at(steep, x, y) < 1.05)
        keep &= rng.random(x.shape) < 0.42 * at(smoothstep(0.0, 0.5, self.fbm(10, 4)), x, y)
        x, y = x[keep], y[keep]; sn = at(self.snow_field, x, y) > 0.5
        s = rng.gamma(4, 0.16, x.shape) + 0.25
        put('snowcrag', x[sn], y[sn], s[sn]); put('crag', x[~sn], y[~sn], s[~sn])

        # The rocky outcrops: tall blocks crowded in the middle, broken pieces round the foot.
        for hx, hy, hr, large in self.hills:
            kind = 'sandcrag' if at(self.desert_field, np.array([hx]), np.array([hy]))[0] > 0.4 else 'crag'
            n = int(rng.integers(34, 48) if large else rng.integers(6, 12))
            lean = rng.uniform(0, np.pi); along, across = rng.normal(0, 0.36, n) * hr, rng.normal(0, 0.20, n) * hr
            x, y = hx + np.cos(lean) * along - np.sin(lean) * across, hy + np.sin(lean) * along * 0.8 + np.cos(lean) * across
            d = np.hypot(along / 1.6, across) / hr
            s = (2.25 if large else 1.3) * rng.uniform(0.55, 1.15, n) * np.clip(1.15 - 2.0 * d, 0.22, 1)
            ok = at(self.land, x, y) & (at(self.shore, x, y) > 2)
            put(kind, x[ok], y[ok], s[ok])
            n = 40 if large else 14
            a, d = rng.uniform(0, 2 * np.pi, n), rng.gamma(5, 0.14, n) * hr
            x, y = hx + np.cos(a) * d, hy + np.sin(a) * d * 0.85
            ok = at(self.land, x, y) & (at(self.shore, x, y) > 2) & (at(self.river_bank, x, y) < 0.1)
            put('rock', x[ok], y[ok], rng.uniform(0.4, 1.3, ok.sum()))
        # Trees and bushes crowd round the outcrops' feet.
        for hx, hy, hr, large in self.hills:
            n = 26 if large else 8
            a, d = rng.uniform(0, 2 * np.pi, n), rng.normal(0.80, 0.17, n) * hr
            x, y = hx + np.cos(a) * d, hy + np.sin(a) * d * 0.85
            ok = at(self.land, x, y) & (at(self.shore, x, y) > 2) & (at(self.river_bank, x, y) < 0.1) & (at(steep, x, y) < 0.9) & (rng.random(n) < 0.85 - 0.45 * at(self.desert_field, x, y))
            x, y = x[ok], y[ok]; kind = rng.random(len(x))
            for k, lo, hi in (('pine', 0, 0.45), ('leafy', 0.45, 0.62), ('autumn', 0.62, 0.70), ('bush', 0.70, 1)):
                m = (kind >= lo) & (kind < hi); put(k, x[m], y[m], rng.uniform(0.8, 1.5, m.sum()))
        # Stones and boulders along the river.
        p = np.array(self.river_path)[4:-6]; n = 900; i = rng.integers(0, len(p) - 1, n)
        d = p[i + 1, :2] - p[i, :2]; d /= np.linalg.norm(d, axis=1)[:, None] + 1e-9
        off = rng.choice([-1, 1], n) * (p[i, 3] - 1.6 + rng.gamma(2, 0.55, n))
        x, y = p[i, 0] - d[:, 1] * off + rng.uniform(-1, 1, n), p[i, 1] + d[:, 0] * off + rng.uniform(-1, 1, n)
        ok = at(self.land, x, y) & (rng.random(n) < 0.15 + 0.85 * at(smoothstep(0, 0.6, self.fbm(9, 3)), x, y))
        put('rock', x[ok], y[ok], rng.gamma(3, 0.17, ok.sum()) + 0.2)
        # Loose stones and bushes.
        sp = 4.6
        gx, gy = np.meshgrid(np.arange(sp / 2, VW, sp), np.arange(sp / 2, VH, sp))
        x = (gx + rng.uniform(-sp / 2, sp / 2, gx.shape)).ravel(); y = (gy + rng.uniform(-sp / 2, sp / 2, gy.shape)).ravel()
        ok = at(self.land, x, y) & (at(self.shore, x, y) > 2) & (at(self.river_bank, x, y) < 0.1) & (at(self.snow_field, x, y) < 0.4) & (at(self.path_wide, x, y) < 0.5)
        clump = at(smoothstep(0.1, 0.6, self.fbm(8, 4)), x, y)
        des = at(self.desert_field, x, y)
        keep = ok & (rng.random(x.shape) < 0.05 + 0.18 * des + 0.2 * at(self.arid_field, x, y))
        put('rock', x[keep], y[keep], rng.gamma(4, 0.2, keep.sum()) + 0.2)
        keep = ok & (rng.random(x.shape) < (0.08 + 0.55 * clump) * (1 - 0.6 * des))
        put('bush', x[keep], y[keep], rng.uniform(0.6, 1.4, keep.sum()))
        return out

    def texture(self) -> Image.Image:
        """The painted ground; sea pixels get the edge colour of the nearest land, so mipmaps don't bleed blue."""
        idx = ndimage.distance_transform_edt(~self.land, return_distances=False, return_indices=True)
        col = self.colour[idx[0], idx[1]]
        return Image.fromarray((col * 255 + 0.5).astype(np.uint8))

    def normal_map(self) -> Image.Image:
        idx = ndimage.distance_transform_edt(~self.land, return_distances=False, return_indices=True)
        return Image.fromarray(((self.normal[idx[0], idx[1]] * 0.5 + 0.5) * 255 + 0.5).astype(np.uint8))

    def kind_map(self) -> Image.Image:
        """Red: rock. Green: plants. Blue: lying snow. Half the size of the painted ground."""
        return Image.fromarray((np.clip(self.kinds, 0, 1) * 255 + 0.5).astype(np.uint8)).resize((self.W // 2, self.H // 2), Image.LANCZOS)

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
