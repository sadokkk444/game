"""Puts the pictures of the trees and stones (sprites/, made by build-props.py) into one picture for the game.

    python pack.py [folder with sprites.json] [folder for trees.png and trees.json]

Without arguments: from this folder to unity/Assets/Map/Data. Then run Game > Map > Set Up Map Scene in Unity.
Needs Pillow and numpy.
"""
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
SHRINK = 0.5        # the pictures are painted at twice the size a phone can show
GAP = 8             # empty pixels between two pictures, so that the smaller versions of the atlas don't mix them
WIDTH = 1024
SHIPS = (-28, 156, 143, 31, -21, 205)   # the headings in MapDressing.Ships: 0 = the bow to the east, clockwise
STAND_IN = {"snowpine": "pine", "autumn": "leafy", "swamp": "leafy", "drybush": "bush", "sandcrag": "crag", "snowcrag": "crag"}


def shrink(path):
    """Half the size, with the colours weighted by how solid each pixel is."""
    image = Image.open(path).convert("RGBA")
    size = (max(1, round(image.width * SHRINK)), max(1, round(image.height * SHRINK)))
    pixels = np.asarray(image, dtype=np.float32) / 255
    solid = pixels[..., 3:]
    channels = [np.asarray(Image.fromarray(c).resize(size, Image.LANCZOS)) for c in np.moveaxis(np.concatenate([pixels[..., :3] * solid, solid], 2), 2, 0)]
    small = np.clip(np.stack(channels, 2), 0, 1)
    small[..., :3] = np.where(small[..., 3:] > 1e-3, small[..., :3] / np.maximum(small[..., 3:], 1e-3), 0)
    return np.clip(small, 0, 1)


def wake(heading):
    """The foam behind a ship 0.62 units long, lying on the sea, as the game camera sees it (51 degrees down)."""
    unit, reach, tilt = 170, 0.80, np.sin(np.radians(51))
    waves = np.asarray(Image.open(HERE.parents[4] / "unity" / "Assets" / "Map" / "Data" / "waves.png").convert("RGBA"), dtype=np.float32) / 255
    half_w, half_h = int(reach * unit), int(reach * unit * tilt)
    down, right = np.mgrid[0:2 * half_h, 0:2 * half_w].astype(np.float32)
    east, north = (right + 0.5 - half_w) / unit, (half_h - down - 0.5) / unit / tilt
    lace = waves[(np.abs(north * 210).astype(int) + 31 * abs(heading)) % 512, np.abs(east * 210 + 256).astype(int) % 512, 2]
    lace = np.asarray(Image.fromarray(lace).resize((half_w, half_h), Image.BILINEAR).resize((2 * half_w, 2 * half_h), Image.BILINEAR))
    lace = np.clip(lace / max(np.percentile(lace, 97), 1e-3), 0, 1)
    turn = np.radians(heading)
    along, side = east * np.cos(turn) - north * np.sin(turn), np.abs(east * np.sin(turn) + north * np.cos(turn))
    aft = 0.30 - along

    def smooth(a, b, x):
        t = np.clip((x - a) / (b - a), 0, 1)
        return t * t * (3 - 2 * t)

    arms = 1 - smooth(0.004, 0.030 + 0.070 * np.maximum(0, aft), np.abs(side - 0.215 * aft - 0.030 - (lace - 0.5) * (0.03 + 0.10 * np.maximum(0, aft))))
    churn = (1 - smooth(0.02, 0.055, side)) * smooth(0.55, 0.66, aft) * (1 - smooth(0.70, 1.02, aft)) * 0.7
    solid = np.maximum(arms * smooth(-0.04, 0.10, aft) * (1 - smooth(0.30, 1.0, aft)), churn) * (0.25 + 0.75 * lace)
    picture = np.ones((2 * half_h, 2 * half_w, 4), np.float32) * np.array([0.90, 0.95, 0.97, 1], np.float32)
    picture[..., 3] = np.clip(solid, 0, 1)
    rows, columns = np.where(solid.max(1) > 0.01)[0], np.where(solid.max(0) > 0.01)[0]
    top, left = rows[0], columns[0]
    picture = picture[top:rows[-1] + 1, left:columns[-1] + 1]
    return {"kind": "wake", "variant": SHIPS.index(heading) + 1, "width": picture.shape[1], "height": picture.shape[0], "pixelsPerUnit": unit,
            "footX": half_w - left, "footY": half_h - top}, picture


def bleed(atlas):
    """Gives the empty pixels the colour of their neighbours, or the edges would get a dark line when the game filters them."""
    colour, known = atlas[..., :3].copy(), (atlas[..., 3] > 0.02).astype(np.float32)
    for _ in range(GAP * 2):
        total, weight = np.zeros_like(colour), np.zeros_like(known)
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                near = np.roll(known, (dy, dx), (0, 1))
                total += np.roll(colour, (dy, dx), (0, 1)) * near[..., None]
                weight += near
        new = (known == 0) & (weight > 0)
        colour[new] = total[new] / weight[new][:, None]
        known[new] = 1
    mean = colour[known > 0].mean(0)
    colour[known == 0] = mean
    atlas[..., :3] = colour
    return atlas


def main():
    source = Path(sys.argv[1]) if len(sys.argv) > 1 else HERE
    target = Path(sys.argv[2]) if len(sys.argv) > 2 else HERE.parents[4] / "unity" / "Assets" / "Map" / "Data"
    listed = json.loads((source / "sprites.json").read_text(encoding="utf8"))["sprites"]
    kinds = {s["kind"] for s in listed}
    for kind, other in STAND_IN.items():
        if kind not in kinds:
            print(f"no {kind} yet: a {other} stands in")
            listed += [dict(s, kind=kind) for s in listed if s["kind"] == other]

    pictures = sorted([(s, shrink(source / s["file"])) for s in listed] + [wake(h) for h in SHIPS], key=lambda p: -p[1].shape[0])
    places, x, y, row = [], GAP, GAP, 0
    for _, picture in pictures:
        h, w = picture.shape[:2]
        if x + w + GAP > WIDTH:
            x, y, row = GAP, y + row + GAP, 0
        places.append((x, y))
        x, row = x + w + GAP, max(row, h)
    height = 1
    while height < y + row + GAP:
        height *= 2

    atlas = np.zeros((height, WIDTH, 4), np.float32)
    out = []
    for (s, picture), (x, y) in zip(pictures, places):
        h, w = picture.shape[:2]
        atlas[y:y + h, x:x + w] = picture
        unit = s["pixelsPerUnit"]
        out.append({"kind": s["kind"], "variant": s["variant"], "u": x / WIDTH, "v": 1 - (y + h) / height, "w": w / WIDTH, "h": h / height,
                    "x": round(-s["footX"] / unit, 6), "y": round((s["footY"] - s["height"]) / unit, 6),
                    "width": round(s["width"] / unit, 6), "height": round(s["height"] / unit, 6)})
    out.sort(key=lambda s: (s["kind"], s["variant"]))
    Image.fromarray((bleed(atlas) * 255 + 0.5).astype(np.uint8), "RGBA").save(target / "trees.png")
    (target / "trees.json").write_text(json.dumps({"sprites": out}, indent=1) + "\n", encoding="utf8", newline="\n")
    print(f"{len(out)} pictures, {WIDTH} x {height}")


main()
