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
    def _height(self):
        n_big, n_mid, n_small = self.fbm(40), self.fbm(14), self.fbm(4, 3)
        ridged = (1 - np.abs(self.fbm(26, 3))) ** 2
        ys, xs = np.mgrid[0:self.H, 0:self.W] / self.R
        core = {t: self.blur(self.mask[t], 18) for t in ('mountains', 'snow')}    # peaks rise away from the edges
        # Rolling hills: round rises about 15 map units wide, and a few bigger ones (the sheet's 'Hill').
        hills = np.clip(self.fbm(16, 3), 0, 1) ** 1.4 * 0.10 + np.clip(self.fbm(34, 2) - 0.2, 0, 1) ** 1.5 * 0.16
        # Snow lands: a broad, smooth snowfield with a few long ridges (the sharp peaks are 3D models placed in Unity).
        snow_ridge = self.blur((1 - np.abs(self.fbm(55, 2))) ** 3, 2)
        self.snow_ridge = snow_ridge
        layer = {
            'plains':    0.02 + 0.025 * (n_big * 0.5 + 0.5) + hills,
            'coast':     0.015 + 0.02 * (n_big * 0.5 + 0.5) + hills * 0.7,
            'forest':    0.05 + 0.07 * (n_mid * 0.5 + 0.5) + hills * 0.9,
            'desert':    0.03 + 0.05 * (np.sin(xs * 0.35 + ys * 0.12 + n_big * 4) * 0.5 + 0.5) ** 2,
            'swamp':     0.0 + 0.01 * n_small,
            'mountains': 0.08 + 0.62 * np.clip(core['mountains'] * 1.4, 0, 1) ** 1.3 * (0.4 + 0.6 * ridged) + 0.04 * n_mid,
            'snow':      0.06 + 0.40 * np.clip(core['snow'] * 1.4, 0, 1) ** 1.2 * (0.75 + 0.25 * snow_ridge) + 0.015 * n_big,
        }
        weight = {t: self.blur(self.mask[t], 6) for t in TERRAINS}
        total = sum(weight.values()) + 1e-9
        h = sum(weight[t] * layer[t] for t in TERRAINS) / total + 0.008 * n_small
        h = BASE + np.maximum(self.blur(h, 0.8), 0)
        # The shore: cliffs, except on coast land, which slopes down to a beach.
        beachy = np.clip(self.blur(self.mask['coast'], 10) * 1.5, 0, 1)
        beach = SEA + 0.02 + (h - SEA - 0.02) * smoothstep(0, 22, self.shore)
        h = h * (1 - beachy) + beach * beachy
        h = h - 0.03 * (1 - smoothstep(0, 1.5, self.shore))                    # a slightly rounded cliff top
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
        n_big, n_mid, n_small = self.fbm(30), self.fbm(8), self.fbm(2.5, 3)
        mix = lambda a, b, t: a + (b - a) * np.clip(t, 0, 1)[..., None]
        flat = lambda col: np.broadcast_to(col, (H, W, 3))

        # The palette of the asset sheet: forest #2D5A27, grass #7FA043, dry #CBA64A, rock #8B6F4E, snow #E8EEF7.
        n_huge = self.fbm(60, 3)
        grass = mix(flat(c(92, 130, 44)), flat(c(124, 158, 60)), n_mid * 0.5 + 0.5)
        grass = mix(grass, flat(c(203, 166, 74)), smoothstep(0.25, 0.75, n_huge) * 0.35)       # dry, golden patches
        grass = mix(grass, flat(c(78, 120, 44)), smoothstep(0.3, 0.8, -n_big) * 0.4)           # lush, darker meadows
        plains = mix(grass, grass * 0.9, n_small * 0.5 + 0.5)
        coast = mix(grass, flat(c(203, 176, 104)), 0.2 + 0.15 * n_mid)
        coast = mix(coast, flat(c(226, 204, 150)), 1 - smoothstep(2, 9, self.shore))           # the beach
        forest = mix(flat(c(38, 74, 32)), flat(c(58, 98, 42)), n_mid * 0.5 + 0.5)
        rock = mix(flat(c(118, 92, 64)), flat(c(160, 132, 98)), n_mid * 0.5 + 0.5)
        rock = mix(rock, flat(c(110, 107, 102)), smoothstep(0.2, 0.8, n_small) * 0.5)          # grey stone
        hgt = self.height - BASE
        ys_px, xs_px = np.mgrid[0:H, 0:W] / self.R
        gy, gx = np.gradient(self.height * self.R / SCALE / self.R)                        # slope, per map unit
        slope = np.hypot(gx, gy)
        snowline = smoothstep(0.62, 0.72, hgt + 0.06 * n_small)                       # the middle range is rock; its 3D peaks carry the snow
        mountains = mix(mix(grass * 0.9, rock, smoothstep(0.06, 0.22, hgt)), flat(c(232, 238, 247)), snowline)
        mountains = mix(mountains, rock * 0.85, smoothstep(1.2, 2.0, slope) * 0.6)
        # Snow: bright white, blue-grey in the hollows, wind lines, and grey rock showing on the ridge crests and steep slopes.
        hollow = smoothstep(0.0, 0.03, self.blur(self.height, 6) - self.height)
        wind = smoothstep(0.55, 0.9, self.fbm(3, 2) * 0.5 + 0.5 + 0.35 * np.sin(xs_px * 0.9 + ys_px * 0.4 + n_mid * 3))
        snow = mix(flat(c(240, 244, 250)), flat(c(222, 230, 242)), n_big * 0.5 + 0.5)
        snow = mix(snow, flat(c(186, 202, 226)), hollow * 0.8)
        snow = mix(snow, flat(c(252, 252, 255)), wind * 0.35)
        crest = smoothstep(0.55, 0.85, self.snow_ridge) * smoothstep(0.15, 0.3, hgt)
        snow = mix(snow, flat(c(110, 107, 102)) * (0.9 + 0.2 * (n_small[..., None] * 0.5 + 0.5)), np.maximum(crest * 0.55, smoothstep(0.9, 1.6, slope) * 0.8))
        snow = mix(mix(grass * 0.85, rock, 0.5), snow, smoothstep(0.02, 0.12, hgt))         # green and rocky low down
        # Deserts: each land its own shade, golden, beige or red.
        hue = {'sunscar': c(196, 96, 54), 'redsand': c(206, 112, 60), 'dustgate': c(200, 176, 132), 'mirage': c(214, 170, 82)}
        sand_base = flat(c(214, 170, 82)).copy()
        for gid, col_ in hue.items():
            if gid in IDS:
                m = self.blur((self.lab == IDS.index(gid)).astype(float), 3)[..., None]
                sand_base = sand_base * (1 - m) + col_ * m
        sand = mix(sand_base, sand_base * 0.82, n_mid * 0.5 + 0.5)
        sand = mix(sand, sand * 1.08, smoothstep(0.3, 0.7, n_small))
        swamp = mix(flat(c(76, 100, 50)), flat(c(104, 120, 62)), n_mid * 0.5 + 0.5)
        swamp = mix(swamp, flat(c(40, 110, 108)), smoothstep(0.35, 0.5, self.fbm(3, 2)) * 0.85)   # pools
        layer = {'plains': plains, 'coast': coast, 'forest': forest, 'mountains': mountains, 'snow': snow, 'desert': sand, 'swamp': swamp}
        weight = {t: self.blur(self.mask[t], 4) for t in TERRAINS}                       # biomes blend smoothly
        total = sum(weight.values()) + 1e-9
        col = sum(weight[t][..., None] * layer[t] for t in TERRAINS) / total[..., None]
        col = mix(col, flat(c(96, 112, 60)), self.river_bank * 0.5)                          # the river's green, wet banks

        # No trees are painted: the 3D map puts tree and rock models on the land, so the ground only
        # shows the forest floor under them.

        # Light from the north-west, on the relief.
        # The light is baked from the relief; near the river it uses a smoothed relief, as coarse as the mesh,
        # so the banks don't get painted ledges the 3D ground doesn't have.
        hs = self.height + (self.blur(self.height, 2.5) - self.height) * self.river_near
        gy, gx = np.gradient(hs * self.R / SCALE)             # height change per raster pixel, in raster pixels
        k = 1.0 / self.R
        nx, ny, nz = -gx * k, np.ones_like(gx), -gy * k       # y up; z = south
        ln = np.sqrt(nx * nx + ny * ny + nz * nz)
        L = np.array([-0.55, 0.62, -0.55]); L /= np.linalg.norm(L)
        lam = np.clip((nx * L[0] + ny * L[1] + nz * L[2]) / ln, 0, 1)
        ao = np.clip(1 - (self.blur(hs, 6) - hs) * 6, 0.6, 1.1)
        shade = (0.45 + 0.75 * lam) * ao
        col = col * shade[..., None]

        # Borders between lands: thin light lines; the coast edge a bit darker.
        lab = self.lab
        edge = np.zeros((H, W), bool)
        edge[:, 1:] |= (lab[:, 1:] != lab[:, :-1]) & (lab[:, 1:] >= 0) & (lab[:, :-1] >= 0)
        edge[1:, :] |= (lab[1:, :] != lab[:-1, :]) & (lab[1:, :] >= 0) & (lab[:-1, :] >= 0)
        line = ndimage.gaussian_filter(ndimage.binary_dilation(edge, iterations=max(1, int(self.R / 3))).astype(float), 0.6)
        col = mix(col, flat(c(246, 238, 210)), line * 0.35)                                 # subtle: biomes, not lines, lead
        col = col ** 0.95 * np.array([1.04, 1.02, 0.96])        # a warm, sunny grade
        self.colour = np.clip(np.where(self.land[..., None], col, c(40, 90, 140)), 0, 1)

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
