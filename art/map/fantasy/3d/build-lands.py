"""Builds the fantasy map's 3D land tiles for Unity (Stage 6): art/map/fantasy/3d/lands.glb and ground.jpg.

Reads data/fantasy/map-shapes.json (the outlines) and data/fantasy/governorates.json (terrain, region), builds
the relief and the painted ground (ground.py), then one tile per land whose top follows the relief.
Run: python art/map/fantasy/3d/build-lands.py            (one to four minutes)
     add --preview to also draw lands-preview.jpg (a tilted view with sea and light)

In the .glb (glTF 2.0, Y up, 1 unit = 40 map units, so the map is 24 x 13.5 units, centred on 0; east is +X and
north is -Z, glTF's usual "forward"; a Unity importer may show it turned 180 degrees about Y, never mirrored):
- one node per land, named by its id (for example "goldfield"), with two parts: the top (material "ground",
  textured with ground.jpg over the whole map) and, along the sea only, the cliffs (material "cliff");
- a child node "<id>-label" on the top, where the land's name and its armies go;
- extras on each land node: id, region, terrain, value.
The sea level is y = 0.08 (ground.SEA): a water plane there hides the tiles' feet.
The build checks itself (faces, walls, areas, shared borders) and stops if anything is wrong.
"""
import json, math, struct, sys
from pathlib import Path

import numpy as np
from matplotlib.path import Path as Poly
from scipy.spatial import Delaunay, cKDTree

sys.path.insert(0, str(Path(__file__).resolve().parent))
from ground import GOVS, IDS, OUTLINES, SCALE, VH, VW, Ground, shapes   # noqa: E402

HERE = Path(__file__).resolve().parent
GRID = 2.0                  # spacing of the points inside a land, in map units (0.05 Unity units)
R = 4                       # raster pixels per map unit for the relief and the texture (3840 x 2160)
CLIFF = (110, 107, 102)      # the asset sheet's cliff, #6E6B66

g = Ground(R=R)
ground_img = g.texture()
ground_img.save(HERE / 'ground.jpg', quality=90)
g.normal_map().save(HERE / 'ground-normal.jpg', quality=92, subsampling=0)
g.kind_map().save(HERE / 'ground-kinds.jpg', quality=88, subsampling=0)
(HERE / 'props.json').write_text(json.dumps({'note': 'Where Unity puts trees and rocks: per kind, [x, y, size] in map units.', **g.props()}, separators=(',', ':')), encoding='utf-8')
(HERE / 'river.json').write_text(json.dumps({'note': 'The river for Unity: map units (x, y), water level, half-width.', 'points': [[round(v, 4) for v in pt] for pt in g.river_path]}, separators=(',', ':')), encoding='utf-8')
gy_, gx_ = np.gradient(g.height)                 # height change per raster pixel
from scipy import ndimage                        # noqa: E402


def slope(x, y):
    """d(height)/d(east), d(height)/d(south) in Unity units per Unity unit, at map points."""
    c = [np.asarray(y) * R - 0.5, np.asarray(x) * R - 0.5]
    px_per_unit = R / SCALE                      # a Unity unit is 1/SCALE map units, R raster pixels each
    return (ndimage.map_coordinates(gx_, c, order=1, mode='nearest') * px_per_unit,
            ndimage.map_coordinates(gy_, c, order=1, mode='nearest') * px_per_unit)


def to3d(x, y, h):   # map units (y down) to glTF units, centred: x east, y up, z south (so north is -z)
    return ((x - VW / 2) * SCALE, h, (y - VH / 2) * SCALE)


def fix_flat(p, tris, n_ring):
    """Removes zero-area triangles (three or more points on one straight border). A triangle whose edge then
    runs past border points is split into a fan through them, so every border point stays a corner and
    neighbouring lands meet without a crack."""
    def area(t_):
        a, b, c = p[t_[0]], p[t_[1]], p[t_[2]]
        return abs((b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])) / 2
    def between(u, v):
        """Border points strictly between border points u and v on the straight line from u to v, in order."""
        for step in (1, -1):
            run, i = [], (u + step) % n_ring
            while i != v and len(run) < n_ring // 2:
                run.append(i); i = (i + step) % n_ring
            if i == v and run:
                d = p[v] - p[u]; L = float(np.dot(d, d))
                ok = all(abs((p[m][0] - p[u][0]) * d[1] - (p[m][1] - p[u][1]) * d[0]) < 1e-6 * L
                         and 0 < np.dot(p[m] - p[u], d) < L for m in run)
                if ok: return run
        return []
    out = []
    for t_ in (t_ for t_ in tris if area(t_) > 1e-9):
        for k in range(3):
            u, v, c = t_[k], t_[(k + 1) % 3], t_[(k + 2) % 3]
            if u < n_ring and v < n_ring and (u - v) % n_ring not in (1, n_ring - 1):
                run = between(u, v)
                if run:
                    chain = [u] + run + [v]
                    out += [(chain[i], chain[i + 1], c) for i in range(len(chain) - 1)]
                    break
        else:
            out.append(t_)
    return np.array(out)


xs, ys = np.meshgrid(np.arange(GRID / 2, VW, GRID), np.arange(GRID / 2, VH, GRID))
grid = np.column_stack([xs.ravel(), ys.ravel()])
# Four times the points on the steep ground, so ridges stay sharp; and points along the river's banks.
fx, fy = np.meshgrid(np.arange(GRID / 4, VW, GRID / 2), np.arange(GRID / 4, VH, GRID / 2))
fine = np.column_stack([fx.ravel(), fy.ravel()])
steep = ndimage.maximum_filter(g.slope0, int(R * 2))
pick = lambda q: ndimage.map_coordinates(steep, [q[:, 1] * R, q[:, 0] * R], order=1, mode='nearest') > 0.45
grid = np.vstack([grid[~pick(grid)], fine[pick(fine)]])
river_pts, in_river = g.river_mesh_points()
grid = np.vstack([grid[~in_river(grid)], river_pts])

def seen_from_north_up(gid):
    """A land's outline, counter-clockwise as seen with north up, and which pieces are on the sea."""
    ring, sea = OUTLINES[gid]
    if np.sum(ring[:, 0] * np.roll(ring[:, 1], -1) - np.roll(ring[:, 0], -1) * ring[:, 1]) > 0: ring, sea = ring[::-1], sea[-2::-1] + sea[-1:]
    return ring, sea


def coast_rock():
    """The cliffs' rock: great blocks side by side along the whole coast, with deep cracks between them.
    Returns per coast point: the way out to sea, how far its block sticks out, the block's number and its shoulder."""
    key = lambda q: (round(float(q[0]), 5), round(float(q[1]), 5))
    nxt, at = {}, {}
    for gid in IDS:
        ring, sea = seen_from_north_up(gid)
        for i, on in enumerate(sea):
            if on: a, b = ring[i], ring[(i + 1) % len(ring)]; nxt[key(a)] = key(b); at[key(a)] = a; at[key(b)] = b
    rng = np.random.default_rng(99); rock = {}; left = set(nxt)
    while left:
        loop = [min(left)]
        while nxt.get(loop[-1]) in left and nxt[loop[-1]] != loop[0]: loop.append(nxt[loop[-1]]); left.discard(loop[-1])
        left.discard(loop[0])
        q = np.array([at[k] for k in loop]); n = len(q)
        t = np.roll(q, -3, 0) - np.roll(q, 3, 0); t /= np.linalg.norm(t, axis=1)[:, None] + 1e-9
        out = np.column_stack([-t[:, 1], t[:, 0]])
        run = np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))])
        cuts = [0.0]
        while cuts[-1] < run[-1]: cuts.append(cuts[-1] + float(np.clip(rng.gamma(5, 1.15), 2.6, 12)))
        cuts = np.array(cuts); which = np.clip(np.searchsorted(cuts, run, side='right') - 1, 0, len(cuts) - 2)
        u = (run - cuts[which]) / (cuts[which + 1] - cuts[which]) * 2 - 1
        size, skew, low, tint = rng.uniform(0.5, 1.5, len(cuts)), rng.uniform(-0.45, 0.45, len(cuts)), rng.beta(1.2, 3.0, len(cuts)), rng.random(len(cuts))
        bulge = np.clip(1 - np.abs(u) ** 3.5, 0, 1) * (1 + skew[which] * u)
        for i, k in enumerate(loop): rock[k] = (out[i], float(0.35 + 2.3 * size[which[i]] * bulge[i]), float(bulge[i]), float(tint[which[i]]), float(low[which[i]]))
    return rock, key


COAST, coast_key = coast_rock()
# The face from top to bottom: (share of the height, share of the block's bulge).
FACE = [(0.0, 1.22), (0.22, 1.12), (0.45, 0.98), (0.66, 1.02), (0.84, 0.90), (0.95, 0.62), (1.0, 0.0)]


def cliff_column(q, top):
    """One coast point's column of the rock face, bottom to top, and its (bulge, block tint)."""
    out, push, bulge, tint, low = COAST[coast_key(q)]
    push *= min(1, max(0, (top - 0.10) / 0.2))                        # no cliffs at the river's mouth
    col = []
    for k, (hh, pp) in enumerate(FACE):
        y = top * hh if k == len(FACE) - 1 else top * hh * (1 - 0.34 * low * (hh > 0.5))
        ledge = 1 + 0.28 * math.sin(tint * 40 + k * 2.4)                # each block has its own ledges
        col.append(to3d(q[0] + out[0] * push * pp * ledge, q[1] + out[1] * push * pp * ledge, y))
    return col, (bulge, tint), (float(out[0]), 0.0, float(out[1]))


lands = []
for gid in IDS:
    ring, sea_edge = OUTLINES[gid]
    area2 = float(np.sum(ring[:, 0] * np.roll(ring[:, 1], -1) - np.roll(ring[:, 0], -1) * ring[:, 1])) / 2
    if area2 > 0:                          # map y points down: make the outline counter-clockwise as seen with north up
        ring, sea_edge = ring[::-1], sea_edge[-2::-1] + sea_edge[-1:]
    poly = Poly(np.vstack([ring, ring[:1]]))
    inside = grid[poly.contains_points(grid)]
    if len(inside):
        d, _ = cKDTree(ring).query(inside)
        inside = inside[d > GRID * 0.6]
    pts2 = np.vstack([ring, inside])
    tri = Delaunay(pts2).simplices
    cent = pts2[tri].mean(axis=1)
    tri = tri[poly.contains_points(cent)]
    tri = fix_flat(pts2, [tuple(int(v) for v in t_) for t_ in tri], len(ring))
    # Area check: the triangles cover the outline exactly.
    a, b, c = pts2[tri[:, 0]], pts2[tri[:, 1]], pts2[tri[:, 2]]
    tri_area = np.abs((b[:, 0] - a[:, 0]) * (c[:, 1] - a[:, 1]) - (b[:, 1] - a[:, 1]) * (c[:, 0] - a[:, 0])).sum() / 2
    assert abs(tri_area - abs(area2)) < 1e-6 * abs(area2), f'{gid}: triangles cover {tri_area:.2f}, outline {abs(area2):.2f}'
    # Every outline piece is a triangle edge, so neighbours meet without a gap.
    edges = set()
    for t_ in tri:
        for u, v in ((t_[0], t_[1]), (t_[1], t_[2]), (t_[2], t_[0])): edges.add(frozenset((int(u), int(v))))
    n_ring = len(ring)
    missing = [i for i in range(n_ring) if frozenset((i, (i + 1) % n_ring)) not in edges]
    assert not missing, f'{gid}: {len(missing)} outline pieces are not triangle edges'

    h = g.height_at(pts2[:, 0], pts2[:, 1])
    sx, sz = slope(pts2[:, 0], pts2[:, 1])
    pos = [to3d(x, y, float(hh)) for (x, y), hh in zip(pts2, h)]
    nrm = []
    for dx, dz in zip(sx, sz):
        ln = math.sqrt(dx * dx + 1 + dz * dz); nrm.append((-dx / ln, 1 / ln, -dz / ln))
    uv = [(x / VW, y / VH) for x, y in pts2]
    idx = []
    for t_ in tri:                                   # counter-clockwise seen from above (+y)
        p0, p1, p2 = (pos[i] for i in t_)
        cy = (p1[2] - p0[2]) * (p2[0] - p0[0]) - (p1[0] - p0[0]) * (p2[2] - p0[2])
        idx += [int(t_[0]), int(t_[1]), int(t_[2])] if cy > 0 else [int(t_[0]), int(t_[2]), int(t_[1])]
    # Cliffs along the sea: from the top down to y = 0.
    w_pos, w_nrm, w_uv, w_idx, w_out = [], [], [], [], []
    first = {}
    def column(i):
        if i not in first:
            col, look, out = cliff_column(ring[i], float(h[i])); first[i] = len(w_pos)
            w_pos.extend(col); w_uv.extend([look] * len(col)); w_out.extend([out] * len(col))
        return first[i]
    for i in range(n_ring):
        if not sea_edge[i]: continue
        a0, b0 = column(i), column((i + 1) % n_ring)
        for k in range(len(FACE) - 1): w_idx += [a0 + k, b0 + k, b0 + k + 1, a0 + k, b0 + k + 1, a0 + k + 1]
    if w_pos:
        P_, T_ = np.array(w_pos), np.array(w_idx).reshape(-1, 3); N_ = np.zeros_like(P_)
        f_ = np.cross(P_[T_[:, 1]] - P_[T_[:, 0]], P_[T_[:, 2]] - P_[T_[:, 0]])
        for c_ in range(3): np.add.at(N_, T_[:, c_], f_)
        ln_ = np.linalg.norm(N_, axis=1)[:, None]; N_ = np.where(ln_ > 1e-12, N_ / np.maximum(ln_, 1e-12), np.array(w_out)); w_nrm = [tuple(v) for v in N_]
    lx, ly = shapes['governorates'][gid]['label']
    lands.append(dict(id=gid, g=GOVS[gid], top=(pos, nrm, uv, idx), wall=(w_pos, w_nrm, w_uv, w_idx, w_out),
                      label=to3d(lx, ly, float(g.height_at([lx], [ly])[0])), ring=ring, poly=poly))

# ---------------------------------------------------------------- self-checks
bad = up = walls = 0
for l in lands:
    pos, nrm, _, idx = l['top']
    for t in range(0, len(idx), 3):
        p0, p1, p2 = (pos[idx[t + k]] for k in range(3))
        u = [p1[i] - p0[i] for i in range(3)]; w = [p2[i] - p0[i] for i in range(3)]
        cr = (u[1] * w[2] - u[2] * w[1], u[2] * w[0] - u[0] * w[2], u[0] * w[1] - u[1] * w[0])
        if cr[1] <= 0: up += 1
    wp, _, _, wi, wo = l['wall']
    for t in range(0, len(wi), 3):                    # the rock faces the sea (a few folds in the cracks may not)
        p0, p1, p2 = (np.array(wp[wi[t + k]]) for k in range(3))
        walls += 1; bad += np.dot(np.cross(p1 - p0, p2 - p0), wo[wi[t]]) < -1e-9
assert up == 0 and bad < 0.03 * walls, f'{up} tops not facing up, {bad} of {walls} cliff triangles facing the wrong way'
print(f'cliffs: {walls} triangles, {bad} folded')

# ---------------------------------------------------------------- the .glb (no library needed)
blob = bytearray(); views = []; accessors = []
def add(data: bytes, target: int) -> int:
    while len(blob) % 4: blob.append(0)
    views.append({'buffer': 0, 'byteOffset': len(blob), 'byteLength': len(data), 'target': target})
    blob.extend(data); return len(views) - 1
def vec(vals, n):
    v = add(b''.join(struct.pack(f'<{n}f', *x) for x in vals), 34962)
    accessors.append({'bufferView': v, 'componentType': 5126, 'count': len(vals), 'type': f'VEC{n}',
                      'min': [min(x[i] for x in vals) for i in range(n)], 'max': [max(x[i] for x in vals) for i in range(n)]})
    return len(accessors) - 1
def index(vals):
    v = add(struct.pack(f'<{len(vals)}I', *vals), 34963)
    accessors.append({'bufferView': v, 'componentType': 5125, 'count': len(vals), 'type': 'SCALAR'}); return len(accessors) - 1

materials = [
    {'name': 'ground', 'pbrMetallicRoughness': {'baseColorTexture': {'index': 0}, 'metallicFactor': 0.0, 'roughnessFactor': 0.95}},
    {'name': 'cliff', 'pbrMetallicRoughness': {'baseColorFactor': [(c / 255) ** 2.2 for c in CLIFF] + [1.0], 'metallicFactor': 0.0, 'roughnessFactor': 0.95}},
]
meshes, nodes, roots = [], [], []
for l in lands:
    pos, nrm, uv, idx = l['top']
    prims = [{'attributes': {'POSITION': vec(pos, 3), 'NORMAL': vec(nrm, 3), 'TEXCOORD_0': vec(uv, 2)}, 'indices': index(idx), 'material': 0}]
    wp, wn, wu, wi, _ = l['wall']
    if wi: prims.append({'attributes': {'POSITION': vec(wp, 3), 'NORMAL': vec(wn, 3), 'TEXCOORD_0': vec(wu, 2)}, 'indices': index(wi), 'material': 1})
    meshes.append({'name': l['id'], 'primitives': prims})
    nodes.append({'name': f"{l['id']}-label", 'translation': list(l['label'])})
    nodes.append({'name': l['id'], 'mesh': len(meshes) - 1, 'children': [len(nodes) - 1],
                  'extras': {'id': l['id'], 'region': l['g']['region'], 'terrain': l['g']['terrain'], 'value': l['g']['value']}})
    roots.append(len(nodes) - 1)
nodes.append({'name': 'lands', 'children': roots})
gltf = {'asset': {'version': '2.0', 'generator': 'art/map/fantasy/3d/build-lands.py'}, 'scene': 0,
        'scenes': [{'name': 'fantasy-map', 'nodes': [len(nodes) - 1]}], 'nodes': nodes, 'meshes': meshes,
        'materials': materials, 'textures': [{'source': 0, 'sampler': 0}], 'images': [{'uri': 'ground.jpg'}],
        'samplers': [{'magFilter': 9729, 'minFilter': 9987, 'wrapS': 33071, 'wrapT': 33071}],
        'accessors': accessors, 'bufferViews': views, 'buffers': [{'byteLength': len(blob)}]}
while len(blob) % 4: blob.append(0)
js = json.dumps(gltf, separators=(',', ':')).encode(); js += b' ' * (-len(js) % 4)
glb = struct.pack('<4sII', b'glTF', 2, 12 + 8 + len(js) + 8 + len(blob)) + struct.pack('<I4s', len(js), b'JSON') + js \
    + struct.pack('<I4s', len(blob), b'BIN\0') + bytes(blob)
(HERE / 'lands.glb').write_bytes(glb)
tris = sum(len(l['top'][3]) // 3 + len(l['wall'][3]) // 3 for l in lands)
print(f'lands.glb: {len(lands)} lands, {tris} triangles, {len(glb) // 1024} KB; ground.jpg: {ground_img.width} x {ground_img.height}; checks passed')

if '--preview' in sys.argv:
    g.preview(str(HERE / 'lands-preview.png'), width=1600)
    from PIL import Image
    Image.open(HERE / 'lands-preview.png').convert('RGB').save(HERE / 'lands-preview.jpg', quality=88)
    (HERE / 'lands-preview.png').unlink()
    print('lands-preview.jpg')
