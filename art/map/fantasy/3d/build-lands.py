"""Builds the 3D land tiles of the fantasy map for Unity (Stage 6): art/map/fantasy/3d/lands.glb.

Reads data/fantasy/map-shapes.json (the outlines) and data/fantasy/governorates.json (terrain, region).
Each land becomes one raised tile shaped like its outline. Neighbours share their border points, so the
tiles fit together with no gap. Run: python art/map/fantasy/3d/build-lands.py [--preview out.png]

In the .glb (glTF 2.0, Y up, 1 unit = 40 map pixels, so the map is 24 x 13.5 units, centred on 0; east is +X and
north is -Z, glTF's usual "forward"; a Unity importer may show it turned 180 degrees about Y, never mirrored):
- one node per land, named by its id (for example "goldfield"), with two parts:
  the top (a material per terrain: "terrain-plains", ...) and the sides ("cliff");
- a child node "<id>-label" on the top, where the land's name and its armies go;
- extras on each land node: id, region, terrain, value.
The heights and colours below are starting values: Unity may replace the materials.
"""
import json, math, re, struct, sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[4]
OUT = Path(__file__).resolve().parent / 'lands.glb'
SCALE = 1 / 40                      # map pixels to Unity units
BASE = 0.25                         # every tile's thickness
HEIGHT = {'plains': 0.0, 'coast': 0.0, 'swamp': 0.0, 'desert': 0.04, 'forest': 0.08, 'snow': 0.22, 'mountains': 0.3}
COLOUR = {'plains': (190, 205, 120), 'coast': (225, 210, 150), 'forest': (85, 140, 80), 'mountains': (150, 135, 120),
          'snow': (235, 240, 245), 'desert': (230, 195, 120), 'swamp': (110, 130, 100)}   # as render.py
CLIFF = (120, 100, 80)

shapes = json.loads((ROOT / 'data/fantasy/map-shapes.json').read_text(encoding='utf-8'))
govs = json.loads((ROOT / 'data/fantasy/governorates.json').read_text(encoding='utf-8'))
govs = {g['id']: g for g in (govs if isinstance(govs, list) else govs.values())}
vx, vy = [float(v) for v in shapes['viewBox'].split()[2:]]


def outline(path: str) -> list[tuple[float, float]]:
    assert path.count('M') == 1 and set(re.findall('[A-Za-z]', path)) <= {'M', 'L', 'Z'}, 'one closed outline'
    pts = [tuple(map(float, p.split(','))) for p in re.findall(r'-?[\d.]+,-?[\d.]+', path)]
    if pts[0] == pts[-1]: pts.pop()
    return pts


def area(p): return sum(p[i][0] * p[(i + 1) % len(p)][1] - p[(i + 1) % len(p)][0] * p[i][1] for i in range(len(p))) / 2


def triangulate(p):
    """Ear clipping; p is counter-clockwise (in x right, y up). Returns index triples."""
    idx = list(range(len(p))); tris = []
    def cross(a, b, c): return (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
    def inside(q, a, b, c): return cross(a, b, q) >= 0 and cross(b, c, q) >= 0 and cross(c, a, q) >= 0
    guard = 0
    while len(idx) > 3:
        guard += 1; assert guard < 10000, 'triangulation failed'
        for k in range(len(idx)):
            i, j, l = idx[k - 1], idx[k], idx[(k + 1) % len(idx)]
            a, b, c = p[i], p[j], p[l]
            if cross(a, b, c) <= 1e-9: continue
            if any(inside(p[m], a, b, c) for m in idx if m not in (i, j, l) and p[m] not in (a, b, c)): continue
            tris.append((i, j, l)); idx.pop(k); break
        else:
            raise AssertionError('no ear found')
    tris.append(tuple(idx))
    return tris


def to3d(x, y, h):   # map pixels (y down) to glTF units, centred: x east, y up, z south (so north is -z)
    return ((x - vx / 2) * SCALE, h, (y - vy / 2) * SCALE)


def normal(a, b, c):
    u = [b[i] - a[i] for i in range(3)]; w = [c[i] - a[i] for i in range(3)]
    n = (u[1] * w[2] - u[2] * w[1], u[2] * w[0] - u[0] * w[2], u[0] * w[1] - u[1] * w[0])
    ln = math.sqrt(sum(x * x for x in n)) or 1.0
    return tuple(x / ln for x in n)


lands = []
for gid, s in shapes['governorates'].items():
    g = govs[gid]
    p2 = [(x, -y) for x, y in outline(s['path'])]             # y up, so "counter-clockwise" means what it says
    if area(p2) < 0: p2.reverse()
    top_h = BASE + HEIGHT[g['terrain']]
    tris = triangulate(p2)
    assert abs(sum(abs(area([p2[a], p2[b], p2[c]])) for a, b, c in tris) - area(p2)) < 1e-6 * area(p2), gid
    top_pos = [to3d(x, -y, top_h) for x, y in p2]
    # glTF faces are counter-clockwise seen from the front. Seen from above (+y), with x east and -z north,
    # the outline's counter-clockwise order (x east, y north) stays counter-clockwise: the top faces up.
    top_idx = [i for t in tris for i in t]
    side_pos, side_nrm, side_idx = [], [], []
    for i in range(len(p2)):
        (x1, y1), (x2, y2) = p2[i], p2[(i + 1) % len(p2)]
        a, b = to3d(x1, -y1, 0.0), to3d(x2, -y2, 0.0)
        c, d = to3d(x2, -y2, top_h), to3d(x1, -y1, top_h)
        n = normal(a, b, c)                                     # outward, since the outline is counter-clockwise
        k = len(side_pos); side_pos += [a, b, c, d]; side_nrm += [n] * 4
        side_idx += [k, k + 1, k + 2, k, k + 2, k + 3]
    lx, ly = s['label']
    lands.append(dict(id=gid, g=g, top=(top_pos, [(0.0, 1.0, 0.0)] * len(top_pos), top_idx),
                      side=(side_pos, side_nrm, side_idx), label=to3d(lx, ly, top_h)))

# ---------------------------------------------------------------- the .glb (no library needed)
blob = bytearray(); views = []; accessors = []
def add(data: bytes, target: int) -> int:
    while len(blob) % 4: blob.append(0)
    views.append({'buffer': 0, 'byteOffset': len(blob), 'byteLength': len(data), 'target': target})
    blob.extend(data); return len(views) - 1
def vec3(vals):
    v = add(b''.join(struct.pack('<3f', *x) for x in vals), 34962)
    accessors.append({'bufferView': v, 'componentType': 5126, 'count': len(vals), 'type': 'VEC3',
                      'min': [min(x[i] for x in vals) for i in range(3)], 'max': [max(x[i] for x in vals) for i in range(3)]})
    return len(accessors) - 1
def index(vals):
    v = add(struct.pack(f'<{len(vals)}I', *vals), 34963)
    accessors.append({'bufferView': v, 'componentType': 5125, 'count': len(vals), 'type': 'SCALAR'}); return len(accessors) - 1

def material(name, rgb, rough=0.9):
    lin = [((c / 255) ** 2.2) for c in rgb]                    # glTF colours are linear
    return {'name': name, 'pbrMetallicRoughness': {'baseColorFactor': lin + [1.0], 'metallicFactor': 0.0, 'roughnessFactor': rough}}
terrains = sorted(COLOUR)
materials = [material(f'terrain-{t}', COLOUR[t]) for t in terrains] + [material('cliff', CLIFF)]
mat_of = {t: i for i, t in enumerate(terrains)}; cliff = len(materials) - 1

meshes, nodes, roots = [], [], []
for l in lands:
    prims = []
    for part, mat in ((l['top'], mat_of[l['g']['terrain']]), (l['side'], cliff)):
        pos, nrm, idx = part
        prims.append({'attributes': {'POSITION': vec3(pos), 'NORMAL': vec3(nrm)}, 'indices': index(idx), 'material': mat})
    meshes.append({'name': l['id'], 'primitives': prims})
    nodes.append({'name': f"{l['id']}-label", 'translation': list(l['label'])})
    label_node = len(nodes) - 1
    nodes.append({'name': l['id'], 'mesh': len(meshes) - 1, 'children': [label_node],
                  'extras': {'id': l['id'], 'region': l['g']['region'], 'terrain': l['g']['terrain'], 'value': l['g']['value']}})
    roots.append(len(nodes) - 1)
# A label child is in world units relative to its parent; the land node has no transform, so this is the same.
nodes.append({'name': 'lands', 'children': roots})
gltf = {'asset': {'version': '2.0', 'generator': 'art/map/fantasy/3d/build-lands.py'}, 'scene': 0,
        'scenes': [{'name': 'fantasy-map', 'nodes': [len(nodes) - 1]}], 'nodes': nodes, 'meshes': meshes,
        'materials': materials, 'accessors': accessors, 'bufferViews': views, 'buffers': [{'byteLength': len(blob)}]}
while len(blob) % 4: blob.append(0)
js = json.dumps(gltf, separators=(',', ':')).encode()
js += b' ' * (-len(js) % 4)
glb = struct.pack('<4sII', b'glTF', 2, 12 + 8 + len(js) + 8 + len(blob)) + struct.pack('<I4s', len(js), b'JSON') + js \
    + struct.pack('<I4s', len(blob), b'BIN\0') + bytes(blob)
OUT.write_bytes(glb)
print(f'{OUT.relative_to(ROOT)}: {len(lands)} lands, {sum(len(l["top"][2]) // 3 + len(l["side"][2]) // 3 for l in lands)} triangles, {len(glb) // 1024} KB')

if '--preview' in sys.argv:
    import matplotlib; matplotlib.use('Agg')
    import matplotlib.pyplot as plt
    from mpl_toolkits.mplot3d.art3d import Poly3DCollection
    fig = plt.figure(figsize=(12, 7.5), dpi=110); ax = fig.add_subplot(projection='3d')
    light = (0.4, 0.5, 0.75); ln = math.sqrt(sum(c * c for c in light)); light = [c / ln for c in light]
    faces, cols = [], []
    for l in lands:
        for (pos, nrm, idx), rgb in ((l['top'], COLOUR[l['g']['terrain']]), (l['side'], CLIFF)):
            for t in range(0, len(idx), 3):
                tri = [pos[idx[t + k]] for k in range(3)]
                n = nrm[idx[t]]; shade = 0.45 + 0.55 * max(0.0, n[0] * light[0] + n[1] * light[1] + n[2] * light[2])
                faces.append([(x, -z, y) for x, y, z in tri]); cols.append(tuple(min(1, c / 255 * shade) for c in rgb))
    ax.add_collection3d(Poly3DCollection(faces, facecolors=cols, edgecolors=cols, linewidths=0.2))
    for l in lands:
        x, y, z = l['label']; ax.text(x, -z, y + 0.15, l['g']['name']['en'], fontsize=6, ha='center', zorder=10)
    ax.set_xlim(-12, 12); ax.set_ylim(-6.75, 6.75); ax.set_zlim(0, 3); ax.set_box_aspect((24, 13.5, 3))
    ax.view_init(elev=48, azim=-90); ax.set_axis_off(); ax.set_facecolor((0.67, 0.78, 0.88)); fig.patch.set_facecolor((0.67, 0.78, 0.88))
    ax.set_proj_type('persp', focal_length=0.6); ax.dist = 6
    out = sys.argv[sys.argv.index('--preview') + 1]
    fig.savefig(out, bbox_inches='tight', facecolor=fig.get_facecolor())
    from PIL import Image, ImageChops                              # crop the empty sea around the map
    im = Image.open(out).convert('RGB'); bg = Image.new('RGB', im.size, im.getpixel((0, 0)))
    box = ImageChops.difference(im, bg).getbbox()
    if box: im.crop((max(0, box[0] - 20), max(0, box[1] - 20), min(im.width, box[2] + 20), min(im.height, box[3] + 20))).save(out)
    print('preview:', out)
