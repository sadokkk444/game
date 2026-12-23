"""Mountains carved by running water: the 'stream power' law, the one geologists use for mountain ranges.

The ground is pushed up where the ranges are (uplift) while rain runs down the steepest way, gathers, and cuts
valleys where much water flows. What stays between the valleys is real ridges, spurs and peaks.
Everything runs on whole numpy arrays, from a coarse grid to a fine one.
"""
import numpy as np
from scipy import ndimage

_STEPS = [(-1, -1), (-1, 0), (-1, 1), (0, -1), (0, 1), (1, -1), (1, 0), (1, 1)]


def _shift(a, dy, dx, fill):
    """a[y + dy, x + dx] at every y, x; `fill` outside."""
    out = np.full_like(a, fill)
    H, W = a.shape
    ys, yd = slice(max(dy, 0), H + min(dy, 0)), slice(max(-dy, 0), H + min(-dy, 0))
    xs, xd = slice(max(dx, 0), W + min(dx, 0)), slice(max(-dx, 0), W + min(-dx, 0))
    out[yd, xd] = a[ys, xs]
    return out


def erode(h, uplift, land, cell, steps, dt=1.0, k=0.06, m=0.45, soften=0.06, talus=2.2, area=None):
    """h, cell in the same unit. Returns the carved height and how much rain runs through each cell (map units squared)."""
    h = h.astype(np.float32); uplift = uplift.astype(np.float32)
    flow = np.full(h.shape, cell * cell, np.float32) if area is None else area.astype(np.float32)
    rain = np.float32(cell * cell)
    for step in range(steps):
        best = np.zeros_like(h); low = h.copy(); way = np.full(h.shape, -1, np.int8); gap = np.full(h.shape, cell, np.float32)
        for i, (dy, dx) in enumerate(_STEPS):
            d = cell * (1.41421 if dy and dx else 1.0)
            nb = _shift(h, dy, dx, 0)
            s = (h - nb) / d
            hit = s > best
            best = np.where(hit, s, best); low = np.where(hit, nb, low); way = np.where(hit, i, way); gap = np.where(hit, d, gap)
        # Each cell passes its water to its lowest neighbour; after enough steps every river has its whole basin.
        got = np.full_like(h, rain)
        for i, (dy, dx) in enumerate(_STEPS):
            got += _shift(np.where(way == i, flow, 0), -dy, -dx, 0)
        flow = got
        cut = dt * k * flow ** m / gap
        low = np.maximum(low, h - talus * gap * 3)
        h = (h + dt * uplift + cut * low) / (1 + cut)
        # Scree: faces steeper than rock can hold slide down.
        over = np.maximum(best - talus, 0) * gap
        h -= 0.35 * over
        h += soften * (ndimage.uniform_filter(h, 3) - h)
        h = np.where(land, np.maximum(h, 0), 0)
    return h, flow
