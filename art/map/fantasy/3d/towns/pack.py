"""Puts the pictures of the towns, the soldiers and the heroes into one picture for the game.

    python pack.py <folder with the drawn pictures> [folder for towns.png, towns-owner.png and towns.json]

The drawn pictures come from Blender, one minute each at most:
    towns.py (here)                  capital forest plains coast sand red rock snow swamp
    art/units/3d/squads.py           few some many
    art/units/3d/hero.py             mirell
Without a second folder: to unity/Assets/Map/Data. Then run Game > Map > Set Up Map Scene in Unity.
Needs Pillow and numpy.
"""
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter

HERE = Path(__file__).resolve().parent
TOWNS = ("capital", "forest", "plains", "coast", "sand", "red", "rock", "snow", "swamp")
ARMIES = ("few", "some", "many")
HEROES = ("mirell",)
WIDTH, HEIGHT = 4096, 2048
GAP = 8             # empty pixels between two pictures, so that the smaller versions of the atlas don't mix them
SHADE = np.array([0.035, 0.045, 0.07])          # the colour of a shadow, as on the ground


def pictures(folder, kind):
    listed = json.loads((folder / f"{kind}.json").read_text(encoding="utf8"))
    layers = [np.asarray(Image.open(folder / f"{kind}-{layer}.png").convert("RGBA"), dtype=np.float32) / 255 for layer in ("body", "shadow", "mask")]
    return listed, *layers


def edge(h, w, soft):
    """0 at the picture's edge, 1 a little inside: a long shadow must not end in a straight line."""
    x, y = np.minimum(np.arange(w), np.arange(w)[::-1]), np.minimum(np.arange(h), np.arange(h)[::-1])
    return np.minimum(1, np.minimum(x[None, :], y[:, None]) / soft).astype(np.float32)


def over(under, colour, solid):
    """Colours not multiplied by how solid they are."""
    rgb, a = under[..., :3], under[..., 3]
    out = solid + a * (1 - solid)
    mixed = (colour * solid[..., None] + rgb * (a * (1 - solid))[..., None]) / np.maximum(out, 1e-4)[..., None]
    return np.dstack([np.where(out[..., None] > 1e-4, mixed, rgb), out])


def noise(rng, w, h):
    total = np.zeros((h, w), np.float32)
    for cell, share in ((26, 0.5), (12, 0.3), (5, 0.2)):
        rough = Image.fromarray((rng.random((h // cell + 2, w // cell + 2)) * 255).astype(np.uint8))
        total += share * np.asarray(rough.resize((w, h), Image.BICUBIC), dtype=np.float32) / 255
    return total


def compose(folder, kind, rng):
    """One picture: the earth under the feet, the shadow, and what stands on them; and one of what takes the owner's colour."""
    listed, body, shadow, mask = pictures(folder, kind)
    h, w = body.shape[:2]
    ppm = listed["ppm"]
    out = np.zeros((h, w, 4), np.float32)
    if kind in TOWNS:                            # the ground of a town is painted with it
        out = over(out, SHADE, shadow[..., 3] * edge(h, w, ppm * 0.9) * 0.86)
        light = 0.90
    else:
        feet = Image.fromarray(((body[..., 3] > 0.3) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(ppm * 0.62))
        trodden = np.roll(np.asarray(feet, dtype=np.float32) / 255, int(ppm * 0.45), 0)
        trodden[:int(ppm * 0.5)] = 0
        rough = noise(rng, w, h)
        solid = np.clip((trodden * 2.1 + (rough - 0.5) * 1.5 - 0.38) * 1.6, 0, 1) * (0.20 if kind in HEROES else 0.50) * edge(h, w, ppm * 0.5)
        out = over(out, np.array([0.44, 0.35, 0.22]) * (0.75 + 0.5 * rough[..., None]), solid)
        out = over(out, SHADE, shadow[..., 3] * np.minimum(1, edge(h, w, ppm * 0.5) * 1.4) * 0.88)
        light = 1.0 if kind in HEROES else 0.86
    # A little lighter in the shade, as small things look from far away.
    out = over(out, np.clip(body[..., :3], 0, 1) ** light, body[..., 3])
    owner = np.zeros((h, w), np.float32) if kind in HEROES else mask[..., 0] * mask[..., 3]
    return listed, out.astype(np.float32), owner


def shrink(picture, owner, scale):
    """Smaller, with the colours weighted by how solid each pixel is."""
    h, w = picture.shape[:2]
    size = (max(1, round(w * scale)), max(1, round(h * scale)))
    solid = picture[..., 3:]
    layers = np.concatenate([picture[..., :3] * solid, solid, owner[..., None]], 2)
    small = np.clip(np.stack([np.asarray(Image.fromarray(c).resize(size, Image.LANCZOS)) for c in np.moveaxis(layers, 2, 0)], 2), 0, 1)
    small[..., :3] = np.clip(np.where(small[..., 3:4] > 1e-3, small[..., :3] / np.maximum(small[..., 3:4], 1e-3), 0), 0, 1)
    return small[..., :4], small[..., 4]


def places_for(sizes):
    """A place for every picture, the biggest first, each where it fits most tightly; None if they need more room."""
    free, places = [(GAP, GAP, WIDTH, HEIGHT)], {}          # rooms still empty: left, top, right, bottom; they may overlap
    for kind, (w, h) in sorted(sizes.items(), key=lambda s: -s[1][0] * s[1][1]):
        w, h = w + GAP, h + GAP
        rooms = [(min(r - l - w, b - t - h), l, t) for l, t, r, b in free if r - l >= w and b - t >= h]
        if not rooms:
            return None
        _, x, y = min(rooms)
        places[kind] = (x, y)
        left = []
        for l, t, r, b in free:
            if x >= r or x + w <= l or y >= b or y + h <= t:
                left.append((l, t, r, b))
                continue
            left += [room for room in ((l, t, x, b), (x + w, t, r, b), (l, t, r, y), (l, y + h, r, b)) if room[2] > room[0] and room[3] > room[1]]
        free = [r for i, r in enumerate(left) if not any((o[0] <= r[0] and o[1] <= r[1] and o[2] >= r[2] and o[3] >= r[3]) and (o != r or j < i) for j, o in enumerate(left) if j != i)]
    return places


def bleed(atlas):
    """Gives the empty pixels the colour of their neighbours, or the edges would get a dark line when the game filters them."""
    def around(values, reach):                   # the sum over a square around each pixel
        for axis in (0, 1):
            line = np.cumsum(np.pad(values, [(reach + 1, reach) if a == axis else (0, 0) for a in range(values.ndim)]), axis, dtype=np.float64)
            size = values.shape[axis]
            values = np.take(line, np.arange(size) + 2 * reach + 1, axis) - np.take(line, np.arange(size), axis)
        return values

    known = (atlas[..., 3] > 0.02).astype(np.float32)
    colour = atlas[..., :3] * known[..., None]
    for reach in (1, 3, GAP):
        weight = around(known, reach)
        new = (known == 0) & (weight > 0.5)
        for c in range(3):
            colour[..., c][new] = around(colour[..., c], reach)[new] / weight[new]
        known[new] = 1
    colour[known == 0] = SHADE                   # empty places are mostly the ends of shadows
    atlas[..., :3] = colour
    return atlas


def main():
    source = Path(sys.argv[1])
    target = Path(sys.argv[2]) if len(sys.argv) > 2 else HERE.parents[4] / "unity" / "Assets" / "Map" / "Data"
    rng = np.random.default_rng(3)
    drawn = {kind: compose(source, kind, rng) for kind in TOWNS + ARMIES + HEROES}

    # As fine as the picture has room for; a soldier is smaller than a house, so soldiers stay finer.
    for metre in np.arange(34, 20, -0.1):
        scale = {k: min(1, (metre if k in TOWNS else metre * 1.08) / d[0]["ppm"]) for k, d in drawn.items()}
        sizes = {k: (max(1, round(d[1].shape[1] * scale[k])), max(1, round(d[1].shape[0] * scale[k]))) for k, d in drawn.items()}
        places = places_for(sizes)
        if places:
            break

    atlas, owners, out = np.zeros((HEIGHT, WIDTH, 4), np.float32), np.zeros((HEIGHT, WIDTH), np.float32), []
    for kind, (listed, picture, owner) in drawn.items():
        picture, owner = shrink(picture, owner, scale[kind])
        (x, y), (h, w) = places[kind], picture.shape[:2]
        atlas[y:y + h, x:x + w], owners[y:y + h, x:x + w] = picture, owner
        half = listed.get("size", (0, 0))
        out.append({"kind": kind, "u": x / WIDTH, "v": 1 - (y + h) / HEIGHT, "w": w / WIDTH, "h": h / HEIGHT,
                    "x": round(listed["x0"], 4), "y": round(listed["y0"], 4), "width": round(listed["x1"] - listed["x0"], 4), "height": round(listed["y1"] - listed["y0"], 4),
                    "halfWidth": half[0], "halfDepth": half[1]})
    target.mkdir(parents=True, exist_ok=True)
    Image.fromarray((bleed(atlas) * 255 + 0.5).astype(np.uint8), "RGBA").save(target / "towns.png")
    Image.fromarray((owners * 255 + 0.5).astype(np.uint8), "L").resize((WIDTH // 2, HEIGHT // 2), Image.BOX).save(target / "towns-owner.png")
    (target / "towns.json").write_text(json.dumps({"pictures": out}, indent=1) + "\n", encoding="utf8", newline="\n")
    print(f"{len(out)} pictures, {metre:.1f} pixels for one metre of a town, {sum(w * h for w, h in sizes.values()) / WIDTH / HEIGHT:.0%} of the picture used")


if __name__ == "__main__":
    main()
