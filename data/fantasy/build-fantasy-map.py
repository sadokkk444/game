"""Builds the fantasy map's data files from the map plan (#106, #110):
  data/fantasy/governorates.json  the 30 lands (docs/data-format.md, "Governorates")
  data/fantasy/map-shapes.json    their 2D outlines, read by the browser page (prototype/ui/src/map.ts)

Run, from the repository root (needs Python 3 with numpy and scipy):
  python art/map/fantasy/make_map.py <folder> 31        # recreates the pixel map of the plan (labels.npy)
  python data/fantasy/build-fantasy-map.py <folder>/labels.npy

The outlines follow the borders of the pixel map. Each border between two lands (or a land and the sea)
is simplified and smoothed once, and both sides use the same line, so neighbours fit exactly.
"""
import json, sys
from pathlib import Path
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
PLAN = ROOT / 'art/map/fantasy/plan.json'
OUT = ROOT / 'data/fantasy'
TOLERANCE = 1.4      # simplification, in pixels of the 960 x 540 plan
SMOOTH = 2           # rounds of corner cutting after the simplification

labels = np.load(sys.argv[1])
plan = json.loads(PLAN.read_text(encoding='utf-8'))
H, W = labels.shape
assert [W, H] == plan['size'], 'labels.npy does not match plan.json: run make_map.py with the seed in plan.json'
lands = plan['lands']
regions = {r['n']: r['id'] for r in plan['regions']}

# Cell value at (x, y), with the sea (-1) outside the picture.
pad = np.full((H + 2, W + 2), -1, int); pad[1:-1, 1:-1] = labels
cell = lambda x, y: pad[y + 1, x + 1]

# Junctions: grid corners where 3 or more cells meet (sea included). Borders are cut there.
def corner_cells(x, y):
    return {cell(x - 1, y - 1), cell(x, y - 1), cell(x - 1, y), cell(x, y)}

# The boundary of each land as directed unit edges, land on the left (y grows down, so: clockwise on screen).
def boundary_loops(i):
    nxt = {}
    ys, xs = np.nonzero(labels == i)
    for x, y in zip(xs.tolist(), ys.tolist()):
        if cell(x, y - 1) != i: nxt.setdefault((x + 1, y), []).append((x, y))          # top edge, right to left
        if cell(x, y + 1) != i: nxt.setdefault((x, y + 1), []).append((x + 1, y + 1))  # bottom edge, left to right
        if cell(x - 1, y) != i: nxt.setdefault((x, y), []).append((x, y + 1))          # left edge, downwards
        if cell(x + 1, y) != i: nxt.setdefault((x + 1, y + 1), []).append((x + 1, y))  # right edge, upwards
    loops = []
    while nxt:
        start = next(iter(nxt)); loop = [start]; p = start
        while True:
            q = nxt[p].pop()
            if not nxt[p]: del nxt[p]
            if q == start: break
            loop.append(q); p = q
        loops.append(loop)
    return loops

def simplify(pts):
    if len(pts) < 3: return pts
    a, b = np.array(pts[0], float), np.array(pts[-1], float)
    P = np.array(pts[1:-1], float)
    d = b - a; n = np.hypot(*d)
    dist = np.hypot(*(P - a).T) if n == 0 else np.abs(d[0] * (a[1] - P[:, 1]) - (a[0] - P[:, 0]) * d[1]) / n
    k = int(np.argmax(dist))
    if dist[k] <= TOLERANCE: return [pts[0], pts[-1]]
    return simplify(pts[:k + 2])[:-1] + simplify(pts[k + 1:])

def smooth(pts):
    """Chaikin corner cutting; the two ends stay where they are (they are junctions)."""
    for _ in range(SMOOTH):
        last = len(pts) - 2
        out = [pts[0]]
        for k, ((x0, y0), (x1, y1)) in enumerate(zip(pts, pts[1:])):
            if k > 0: out.append((0.75 * x0 + 0.25 * x1, 0.75 * y0 + 0.25 * y1))
            if k < last: out.append((0.25 * x0 + 0.75 * x1, 0.25 * y0 + 0.75 * y1))
        out.append(pts[-1])
        pts = out
    return pts

chains = {}
def shaped(chain):
    """The same border always gives the same line, whichever side asks for it."""
    rev = chain[::-1]
    key = min(tuple(chain), tuple(rev))
    if key not in chains: chains[key] = smooth(simplify(list(key)))
    line = chains[key]
    return line if tuple(chain) == key else line[::-1]

def ring(loop):
    n = len(loop)
    cut = [k for k, p in enumerate(loop) if len(corner_cells(*p)) >= 3]
    if not cut:   # a land surrounded by one other land or by sea only: cut at a fixed point
        k0 = loop.index(min(loop)); loop = loop[k0:] + loop[:k0]
        half = len(loop) // 2
        return shaped(loop[:half + 1])[:-1] + shaped(loop[half:] + [loop[0]])[:-1]
    out = []
    for a, b in zip(cut, cut[1:] + [cut[0] + n]):
        out += shaped([loop[k % n] for k in range(a, b + 1)])[:-1]
    return out

def area(r):
    return sum(x0 * y1 - x1 * y0 for (x0, y0), (x1, y1) in zip(r, r[1:] + r[:1])) / 2

def label_point(i):
    """A point well inside the land, for the army counter: the inside pixel farthest from its border."""
    from scipy import ndimage
    dist = ndimage.distance_transform_edt(np.pad(labels == i, 1))[1:-1, 1:-1]
    y, x = np.unravel_index(np.argmax(dist), dist.shape)
    return [x + 0.5, y + 0.5]

r1 = lambda v: round(float(v), 1)
fmt = lambda v: f'{r1(v):g}'
govs, shapes = [], {}
for land in lands:
    i = land['n']
    rings = [ring(l) for l in boundary_loops(i)]
    rings.sort(key=lambda r: -abs(area(r)))
    assert len(rings) == 1, f"{land['id']}: expected one outline, found {len(rings)}"
    shapes[land['id']] = {
        'path': ''.join('M' + 'L'.join(f'{fmt(x)},{fmt(y)}' for x, y in r) + 'Z' for r in rings),
        'label': [r1(v) for v in label_point(i)],
    }
    govs.append({
        'id': land['id'],
        'name': land['name'],
        'region': regions[land['region']],
        'terrain': land['terrain'],
        'value': land['value'],
        'neighbours': [lands[j]['id'] for j in land['neighbours']],
    })

OUT.mkdir(exist_ok=True)
(OUT / 'governorates.json').write_text(json.dumps(govs, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
(OUT / 'map-shapes.json').write_text(json.dumps({
    'source': f"The fantasy map plan (art/map/fantasy/plan.json, seed {plan['seed']}), traced by data/fantasy/build-fantasy-map.py",
    'viewBox': f'0 0 {W} {H}',
    'governorates': shapes,
}, ensure_ascii=False, indent=1) + '\n', encoding='utf-8')
print(f"fantasy map: {len(govs)} lands, {len(chains)} border lines, viewBox 0 0 {W} {H}, "
      f"{(OUT / 'map-shapes.json').stat().st_size} bytes of shapes")
