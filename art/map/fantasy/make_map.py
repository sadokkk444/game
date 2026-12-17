"""Draft of the fantasy continent: 30 lands, neighbours, terrain, values, regions.
Writes plan.json and a raster (labels.npy) used by render.py."""
import json, sys
import numpy as np
from scipy import ndimage
from scipy.spatial import cKDTree

OUT = sys.argv[1]
SEED = int(sys.argv[2]) if len(sys.argv) > 2 else 7
rng = np.random.default_rng(SEED)
W, H = 960, 540          # 16:9, landscape like the phone
N = 30

def noise(scale, octaves=4):
    """Smooth value noise in [0,1]."""
    out = np.zeros((H, W)); amp = 1.0; tot = 0
    for o in range(octaves):
        s = max(2, int(scale * 2 ** o))
        g = rng.random((s * H // W + 2, s + 2))
        z = ndimage.zoom(g, (H / (g.shape[0] - 1), W / (g.shape[1] - 1)), order=3)[:H, :W]
        out += amp * z; tot += amp; amp *= 0.5
    return (out / tot - (out / tot).min()) / np.ptp(out / tot)

yy, xx = np.mgrid[0:H, 0:W]
# --- continent: a wide blob with a noisy coast, one piece ---
cx, cy = W * 0.5, H * 0.52
d = np.sqrt(((xx - cx) / (W * 0.43)) ** 2 + ((yy - cy) / (H * 0.42)) ** 2)
bump = np.zeros((H, W))
for _ in range(5):   # peninsulas and bays
    bx, by = rng.uniform(0.12, 0.88) * W, rng.uniform(0.15, 0.85) * H
    r = rng.uniform(0.07, 0.14) * W
    bump += rng.choice([-1, 1], p=[0.45, 0.55]) * 0.45 * np.exp(-((xx - bx) ** 2 + (yy - by) ** 2) / (2 * r * r))
land = (d - bump + (noise(2.5, 5) - 0.5) * 0.85) < 0.9
lab, n = ndimage.label(land)
sizes = ndimage.sum(land, lab, range(1, n + 1))
land = lab == (np.argmax(sizes) + 1)
land = ndimage.binary_fill_holes(land)
land = ndimage.binary_opening(land, iterations=3)
lab, n = ndimage.label(land); sizes = ndimage.sum(land, lab, range(1, n + 1))
land = lab == (np.argmax(sizes) + 1)

# --- 30 seeds, spread evenly (Lloyd relaxation on the land pixels) ---
pts = np.argwhere(land)[:, ::-1].astype(float)          # (x, y)
seeds = pts[rng.choice(len(pts), N, replace=False)]
for _ in range(8):
    _, idx = cKDTree(seeds).query(pts)
    seeds = np.array([pts[idx == i].mean(0) for i in range(N)])

# --- organic borders: warp the pixel coordinates before the nearest-seed test ---
wx = (noise(4) - 0.5) * 34; wy = (noise(4) - 0.5) * 34
q = np.stack([xx + wx, yy + wy], -1)[land]
_, idx = cKDTree(seeds).query(q)
labels = np.full((H, W), -1, int); labels[land] = idx
# keep each land in one piece: stray pixels join the biggest touching land
for i in range(N):
    l, k = ndimage.label(labels == i)
    if k > 1:
        big = np.argmax(ndimage.sum(np.ones_like(l), l, range(1, k + 1))) + 1
        for c in range(1, k + 1):
            if c == big: continue
            m = l == c
            ring = ndimage.binary_dilation(m) & ~m & (labels >= 0)
            vals, cnt = np.unique(labels[ring], return_counts=True)
            vals, cnt = vals[vals != i], cnt[vals != i]
            if len(vals): labels[m] = vals[np.argmax(cnt)]

# --- neighbours (a border at least 6 pixels long) and coasts ---
pair = {}
for a, b in ((labels[:, :-1], labels[:, 1:]), (labels[:-1, :], labels[1:, :])):
    m = (a != b) & (a >= 0) & (b >= 0)
    for u, v in zip(a[m], b[m]):
        k = (min(u, v), max(u, v)); pair[k] = pair.get(k, 0) + 1
nb = {i: set() for i in range(N)}
for (u, v), c in pair.items():
    if c >= 6: nb[u].add(v); nb[v].add(u)
sea = ~land
coast = set(np.unique(labels[ndimage.binary_dilation(sea, iterations=2) & land]))
cent = np.array([np.argwhere(labels == i).mean(0)[::-1] for i in range(N)])   # (x, y)
area = np.array([(labels == i).sum() for i in range(N)])

# --- terrain by place: cold north, desert south, forests west, swamp in a south-east lowland ---
x, y = cent[:, 0] / W, cent[:, 1] / H
terrain = [None] * N
order = lambda key: sorted(range(N), key=key)
def take(ids, t, k, cond=lambda i: True):
    got = 0
    for i in ids:
        if got == k: break
        if terrain[i] is None and cond(i): terrain[i] = t; got += 1
take(order(lambda i: y[i]), 'snow', 3)                                   # the far north
take(order(lambda i: y[i] + 0.6 * abs(x[i] - 0.38)), 'mountains', 5, lambda i: i not in coast or len(nb[i]) > 4)
take(order(lambda i: -y[i]), 'desert', 4)                                 # the far south
take(order(lambda i: -y[i] - x[i]), 'swamp', 2)                           # south-east lowland
take(order(lambda i: x[i] + 0.5 * abs(y[i] - 0.45)), 'forest', 5)         # the west
for i in range(N):
    if terrain[i] is None: terrain[i] = 'coast' if i in coast else 'plains'

# --- values: rich plains and coasts, poor snow, desert, swamp ---
base = {'plains': 3, 'coast': 2, 'forest': 2, 'mountains': 1, 'snow': 1, 'desert': 1, 'swamp': 1}
value = [base[terrain[i]] for i in range(N)]

# --- 8 regions grown from spread-out starts, 3 to 5 lands each ---
R = 8
start = [int(np.argmin(np.hypot(*(cent - cent.mean(0)).T)))]
while len(start) < R:
    dmin = np.min([np.hypot(*(cent - cent[s]).T) for s in start], 0)
    start.append(int(np.argmax(dmin)))
region = [-1] * N
for r, s in enumerate(start): region[s] = r
size = [1] * R
while -1 in region:
    best = None
    for i in range(N):
        if region[i] != -1: continue
        for j in nb[i]:
            r = region[j]
            if r == -1 or size[r] >= 5: continue
            dd = np.hypot(*(cent[i] - cent[start[r]])) + 40 * size[r]
            if best is None or dd < best[0]: best = (dd, i, r)
    if best is None:   # every touching region is full: join the smallest touching one
        i = next(i for i in range(N) if region[i] == -1 and any(region[j] != -1 for j in nb[i]))
        r = min({region[j] for j in nb[i] if region[j] != -1}, key=lambda r: size[r])
        best = (0, i, r)
    _, i, r = best; region[i] = r; size[r] += 1

plan = {'seed': SEED, 'size': [W, H], 'lands': [
    {'n': i, 'x': round(float(cent[i][0]), 1), 'y': round(float(cent[i][1]), 1), 'area': int(area[i]),
     'terrain': terrain[i], 'value': value[i], 'region': region[i], 'coast': bool(i in coast),
     'neighbours': sorted(int(j) for j in nb[i])} for i in range(N)]}
json.dump(plan, open(f'{OUT}/plan.json', 'w'), indent=1)
np.save(f'{OUT}/labels.npy', labels)
deg = [len(nb[i]) for i in range(N)]
print('lands', N, 'regions sizes', sorted(size), 'neighbours min/avg/max', min(deg), round(sum(deg)/N, 1), max(deg))
print('terrain', {t: terrain.count(t) for t in set(terrain)})
print('total value', sum(value))
