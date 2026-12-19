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
from ground import GOVS, IDS, SCALE, VH, VW, Ground, outline, shapes   # noqa: E402

HERE = Path(__file__).resolve().parent
GRID = 2.0                  # spacing of the points inside a land, in map units (0.05 Unity units)
R = 4                       # raster pixels per map unit for the relief and the texture (3840 x 2160)
CLIFF = (110, 107, 102)      # the asset sheet's cliff, #6E6B66

g = Ground(R=R)
ground_img = g.texture()
ground_img.save(HERE / 'ground.jpg', quality=88)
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


def key(p): return (round(p[0], 3), round(p[1], 3))


def densify(a, b):
    """Points from a to b (b excluded), spaced at most GRID/2. The same for a shared edge, whichever way round."""
    n = max(1, math.ceil(math.dist(a, b) / (GRID / 2)))
    lo, hi = (a, b) if key(a) <= key(b) else (b, a)
    pts = [(lo[0] + (hi[0] - lo[0]) * i / n, lo[1] + (hi[1] - lo[1]) * i / n) for i in range(n + 1)]
    if lo is not a: pts.reverse()
    return pts[:-1]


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


# Which outline edges two lands share (the others are on the sea).
edge_count = {}
outlines = {gid: outline(shapes['governorates'][gid]['path']) for gid in IDS}
for pts in outlines.values():
    for i in range(len(pts)):
        k = frozenset((key(pts[i]), key(pts[(i + 1) % len(pts)])))
        edge_count[k] = edge_count.get(k, 0) + 1

xs, ys = np.meshgrid(np.arange(GRID / 2, VW, GRID), np.arange(GRID / 2, VH, GRID))
grid = np.column_stack([xs.ravel(), ys.ravel()])
# Twice the points on the mountains, so the ridges stay sharp; and points along the river's banks.
fine = grid + GRID / 2
fine = fine[(fine[:, 0] < VW) & (fine[:, 1] < VH)]
fine = fine[ndimage.map_coordinates(g.peaks, [fine[:, 1] * R, fine[:, 0] * R], order=1, mode='nearest') > 0.04]
grid = np.vstack([grid, fine])
river_pts, in_river = g.river_mesh_points()
grid = np.vstack([grid[~in_river(grid)], river_pts])

lands = []
for gid in IDS:
    pts = outlines[gid]
    area2 = sum(pts[i][0] * pts[(i + 1) % len(pts)][1] - pts[(i + 1) % len(pts)][0] * pts[i][1] for i in range(len(pts))) / 2
    if area2 > 0: pts = pts[::-1]          # map y points down: make the outline counter-clockwise as seen with north up
    ring, sea_edge = [], []
    for i in range(len(pts)):
        seg = densify(pts[i], pts[(i + 1) % len(pts)])
        on_sea = edge_count[frozenset((key(pts[i]), key(pts[(i + 1) % len(pts)])))] == 1
        ring += seg; sea_edge += [on_sea] * len(seg)
    ring = np.array(ring)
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
    w_pos, w_nrm, w_idx = [], [], []
    for i in range(n_ring):
        if not sea_edge[i]: continue
        j = (i + 1) % n_ring
        A, B = to3d(*ring[i], 0.0), to3d(*ring[j], 0.0)
        C, D = to3d(*ring[j], float(h[j])), to3d(*ring[i], float(h[i]))
        ex, ez = B[0] - A[0], B[2] - A[2]
        ln = math.hypot(ex, ez) or 1.0
        n = (-ez / ln, 0.0, ex / ln)                   # outward, for a counter-clockwise outline with north up
        k = len(w_pos); w_pos += [A, B, C, D]; w_nrm += [n] * 4
        w_idx += [k, k + 1, k + 2, k, k + 2, k + 3]
    lx, ly = shapes['governorates'][gid]['label']
    lands.append(dict(id=gid, g=GOVS[gid], top=(pos, nrm, uv, idx), wall=(w_pos, w_nrm, w_idx),
                      label=to3d(lx, ly, float(g.height_at([lx], [ly])[0])), ring=ring, poly=poly))

# ---------------------------------------------------------------- self-checks
bad = up = 0
for l in lands:
    pos, nrm, _, idx = l['top']
    for t in range(0, len(idx), 3):
        p0, p1, p2 = (pos[idx[t + k]] for k in range(3))
        u = [p1[i] - p0[i] for i in range(3)]; w = [p2[i] - p0[i] for i in range(3)]
        cr = (u[1] * w[2] - u[2] * w[1], u[2] * w[0] - u[0] * w[2], u[0] * w[1] - u[1] * w[0])
        if cr[1] <= 0: up += 1
    wp, wn, wi = l['wall']
    for t in range(0, len(wi), 3):
        p0, p1, p2 = (wp[wi[t + k]] for k in range(3))
        u = [p1[i] - p0[i] for i in range(3)]; w = [p2[i] - p0[i] for i in range(3)]
        cr = (u[1] * w[2] - u[2] * w[1], u[2] * w[0] - u[0] * w[2], u[0] * w[1] - u[1] * w[0])
        if sum(cr[i] * wn[wi[t]][i] for i in range(3)) <= 0: bad += 1
    for k in range(0, len(wp), 4):                    # a step outward from each cliff lands outside the land
        mx = (wp[k][0] + wp[k + 1][0]) / 2 + wn[k][0] * 0.01; mz = (wp[k][2] + wp[k + 1][2]) / 2 + wn[k][2] * 0.01
        if l['poly'].contains_point((mx / SCALE + VW / 2, mz / SCALE + VH / 2)): bad += 1
assert up == 0 and bad == 0, f'{up} tops not facing up, {bad} cliffs facing the wrong way'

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
    wp, wn, wi = l['wall']
    if wi: prims.append({'attributes': {'POSITION': vec(wp, 3), 'NORMAL': vec(wn, 3)}, 'indices': index(wi), 'material': 1})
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
tris = sum(len(l['top'][3]) // 3 + len(l['wall'][2]) // 3 for l in lands)
print(f'lands.glb: {len(lands)} lands, {tris} triangles, {len(glb) // 1024} KB; ground.jpg: {ground_img.width} x {ground_img.height}; checks passed')

if '--preview' in sys.argv:
    g.preview(str(HERE / 'lands-preview.png'), width=1600)
    from PIL import Image
    Image.open(HERE / 'lands-preview.png').convert('RGB').save(HERE / 'lands-preview.jpg', quality=88)
    (HERE / 'lands-preview.png').unlink()
    print('lands-preview.jpg')
