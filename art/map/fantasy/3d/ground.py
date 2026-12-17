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
BASE = 0.25             # height of flat land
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
        layer = {
            'plains':    0.02 + 0.025 * (n_big * 0.5 + 0.5),
            'coast':     0.015 + 0.02 * (n_big * 0.5 + 0.5),
            'forest':    0.05 + 0.07 * (n_mid * 0.5 + 0.5),
            'desert':    0.03 + 0.05 * (np.sin(xs * 0.35 + ys * 0.12 + n_big * 4) * 0.5 + 0.5) ** 2,
            'swamp':     0.0 + 0.01 * n_small,
            'mountains': 0.08 + 0.62 * np.clip(core['mountains'] * 1.4, 0, 1) ** 1.3 * (0.4 + 0.6 * ridged) + 0.04 * n_mid,
            'snow':      0.07 + 0.50 * np.clip(core['snow'] * 1.4, 0, 1) ** 1.3 * (0.4 + 0.6 * ridged) + 0.03 * n_mid,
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
        self.height = np.where(self.land, h, SEA - 0.06)

    def height_at(self, x, y):
        """Heights at map points (map units), bilinear."""
        return ndimage.map_coordinates(self.height, [np.asarray(y) * self.R - 0.5, np.asarray(x) * self.R - 0.5], order=1, mode='nearest')

    # ------------------------------------------------------------------ the painted ground
    def _colour(self):
        H, W = self.H, self.W
        c = lambda r, g, b: np.array([r, g, b], float) / 255
        n_big, n_mid, n_small = self.fbm(30), self.fbm(8), self.fbm(2.5, 3)
        mix = lambda a, b, t: a + (b - a) * np.clip(t, 0, 1)[..., None]
        flat = lambda col: np.broadcast_to(col, (H, W, 3))

        grass = mix(flat(c(98, 150, 58)), flat(c(150, 178, 78)), n_mid * 0.5 + 0.5)
        # Fields: patches of a few crop colours, in cells about 10 map units wide.
        # Fields: plots (the nearest of scattered points), each with one crop colour, and hedges between them.
        seeds = np.zeros((H, W), bool)
        k_ = int(VW * VH / 160)
        seeds[self.rng.integers(0, H, k_), self.rng.integers(0, W, k_)] = True
        iy, ix = ndimage.distance_transform_edt(~seeds, return_distances=False, return_indices=True)
        plot = (iy * 7919 + ix * 104729) % 9
        crops = np.array([c(150, 178, 70), c(206, 186, 92), c(118, 158, 60), c(222, 204, 116), c(134, 168, 64),
                          c(186, 160, 78), c(166, 186, 84), c(196, 176, 84), c(110, 148, 56)])
        plains = mix(crops[plot], grass, 0.15 + 0.15 * n_small)
        hedge = np.zeros((H, W), bool)
        hedge[:, 1:] |= plot[:, 1:] != plot[:, :-1]; hedge[1:, :] |= plot[1:, :] != plot[:-1, :]
        hedge = ndimage.gaussian_filter(hedge.astype(float), 0.5)
        plains = mix(plains, flat(c(70, 110, 44)), hedge * 0.8)
        coast = mix(mix(plains, grass, 0.5), flat(c(200, 190, 120)), 0.25 + 0.2 * n_mid)
        coast = mix(coast, flat(c(232, 214, 160)), 1 - smoothstep(2, 9, self.shore))         # the beach
        forest = mix(flat(c(30, 60, 26)), flat(c(48, 88, 36)), n_mid * 0.5 + 0.5)
        rock = mix(flat(c(112, 98, 84)), flat(c(160, 146, 128)), n_mid * 0.5 + 0.5)
        hgt = self.height - BASE
        gy, gx = np.gradient(self.height * self.R / SCALE / self.R)                        # slope, per map unit
        slope = np.hypot(gx, gy)
        mountains = mix(mix(grass * 0.85, rock, smoothstep(0.1, 0.35, hgt)), flat(c(242, 244, 248)), smoothstep(0.42, 0.55, hgt + 0.05 * n_small))
        snow = mix(flat(c(236, 240, 246)), flat(c(208, 216, 230)), n_mid * 0.5 + 0.5)
        snow = mix(snow, rock, smoothstep(0.9, 1.6, slope) * 0.8)
        sand = mix(flat(c(222, 186, 116)), flat(c(198, 156, 92)), n_mid * 0.5 + 0.5)
        swamp = mix(flat(c(70, 92, 52)), flat(c(96, 110, 64)), n_mid * 0.5 + 0.5)
        swamp = mix(swamp, flat(c(62, 92, 86)), smoothstep(0.35, 0.5, self.fbm(3, 2)))     # pools
        layer = {'plains': plains, 'coast': coast, 'forest': forest, 'mountains': mountains, 'snow': snow, 'desert': sand, 'swamp': swamp}
        weight = {t: self.blur(self.mask[t], 1.5) for t in TERRAINS}
        total = sum(weight.values()) + 1e-9
        col = sum(weight[t][..., None] * layer[t] for t in TERRAINS) / total[..., None]

        # Trees: small round crowns on forest (dense), and a few on plains and coast. They shade like bumps.
        crowns = Image.new('L', (W, H), 0); shadow = Image.new('L', (W, H), 0)
        dc, ds = ImageDraw.Draw(crowns), ImageDraw.Draw(shadow)
        tree_w = self.mask['forest'] * 0.9 + 0.012 * (self.mask['plains'] + self.mask['coast']) + 0.12 * self.mask['swamp']
        tree_w += 0.25 * self.mask['mountains'] * (self.height - BASE < 0.2)
        tree_w *= smoothstep(1.5, 4, self.shore)
        n = int(self.land.sum() / (self.R * self.R) * 0.45)
        px = self.rng.uniform(0, W, n); py = self.rng.uniform(0, H, n)
        keep = self.rng.uniform(0, 1, n) < tree_w[py.astype(int), px.astype(int)]
        r = 2.3 * self.R
        for x, y in sorted(zip(px[keep], py[keep]), key=lambda p: p[1]):
            rr = r * self.rng.uniform(0.75, 1.25)
            ds.ellipse([x - rr + 0.6 * r, y - rr + 0.5 * r, x + rr + 0.6 * r, y + rr + 0.5 * r], fill=255)
            for s_, v_ in ((1.0, 120), (0.7, 190), (0.35, 255)):     # a crown lit from the north-west
                o_ = (1 - s_) * rr * 0.45
                dc.ellipse([x - rr * s_ - o_, y - rr * s_ - o_, x + rr * s_ - o_, y + rr * s_ - o_], fill=v_)
        crowns = ndimage.gaussian_filter(np.array(crowns, float) / 255, 0.6)
        shadow = ndimage.gaussian_filter(np.array(shadow, float) / 255, 1.0)
        tree_col = mix(flat(c(26, 66, 24)), flat(c(96, 150, 58)), crowns ** 1.5)
        col = col * (1 - 0.45 * shadow[..., None] * (crowns < 0.05)[..., None])
        col = mix(col, tree_col, np.clip(crowns * 1.6, 0, 1))

        # Light from the north-west, on the relief plus the tree crowns.
        hs = self.height + 0.015 * crowns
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
        col = mix(col, flat(c(246, 238, 210)), line * 0.7)
        col = col ** 0.92 * np.array([1.06, 1.02, 0.94])        # a warm, sunny grade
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
