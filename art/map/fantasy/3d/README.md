# The fantasy map in 3D (Stage 6)

These files are the ground of the 3D map, the first of its four layers:

1. **the painted ground** (`ground.jpg`);
2. **the relief** (in `lands.glb`);
3. **things on the land:** trees and rocks as models (at the spots in `props.json`), then castles, banners, armies;
4. **sea and light.**

Layers 3 and 4 are made in the Unity scene. `lands-preview.jpg` shows layers 1 and 2, with a quick sea and light.
It is drawn by a small Python renderer, not by Unity.

```
pip install -r art/map/fantasy/3d/requirements.txt
python art/map/fantasy/3d/build-lands.py --preview
```

It needs Python 3.10 or newer with numpy, scipy, matplotlib and Pillow (`requirements.txt`).

It takes one to four minutes. Run it again whenever `data/fantasy/map-shapes.json` or `data/fantasy/governorates.json` changes.
The random parts use a fixed seed, so every run gives the same map.

## The files

- **`ground.py`:** builds the relief (a height map), the painted ground and the spots for trees and rocks. It follows the map reference picture: **one natural landscape**, with no lines between lands. Each land's terrain only guides where ranges, forests and dry land are, and their edges are organic.
  - **The relief:**
    - mountain and snow lands rise into ranges of separate sharp peaks, each with spurs running down from its top; the snow ranges rise to a summit;
    - rocky outcrops stand over the low land, some large and more small ones, away from the lands' label points; forests are a little higher, deserts have dunes;
    - rocky cliffs run all along the shore (flat land is 0.40 high, the sea 0.08).
  - **The painted ground:**
    - the colours follow the map asset sheet's palette (forest #2D5A27, grass #7FA043, dry #CBA64A, rock #8B6F4E, cliff #6E6B66, snow #E8EEF7);
    - green grass, golden dry grass in the east, near the south coast and around the deserts, and a dark floor under the woods (in forest lands, and woods scattered in the plains);
    - deserts fray into the dry grass: red in the west, golden and beige further east;
    - bare ochre ground and rock on the middle ranges; clean white snow on the snow ranges, with dark rock on the steep faces turned away from the sun;
    - faint dirt paths between neighbouring lands' label points, going round the ranges;
    - fine mottling and shrub specks; a light touch of baked north-west light (Unity's sun does the rest);
    - a river runs from the northern mountains to the south coast (`RIVER` in `ground.py`), in a valley with sloped banks; its water level never rises downstream and it meets the sea through a gap in the cliffs.
- **`props.json`:** where Unity puts trees and rocks, from the same fields as the ground colours: per kind (`pine`, `leafy`, `autumn`, `snowpine`, `bush`, `crag`, `snowcrag`, `sandcrag`, `rock`), a list of `[x, y, size]` in map units. About 12,300 spots.
- **`river.json`:** the river's path in map units, with its water level and half-width, for Unity to build the water surface.
- **`build-lands.py`:** builds `lands.glb`, `ground.jpg`, `props.json` and `river.json`.
- **`lands.glb`:** the 30 lands as 3D tiles whose tops follow the relief. Points inside a land are 2 map units apart, with twice as many on the peaks and rows of points along the river's banks: about 157,000 triangles and 4.5 MB.
- **`ground.jpg`:** the texture over the whole map, 3840 × 2160.

## What's in `lands.glb`

- **Size and axes:** glTF 2.0, Y up, 1 unit = 40 map units. The map is 24 × 13.5 units, centred on 0. East is +X and north is −Z.
- **Orientation in Unity:** depending on the importer, the map may come in turned 180° about Y. It is never mirrored.
- **Sea level:** y = 0.08. A water plane at that height hides the tiles' feet, and the highest summits are at about y = 1.56.
- **One object per land,** named by its id (`goldfield`, `icewall`…). In code, `transform.Find(id)` finds it.
- **The top** has the `ground` material, textured with `ground.jpg`. Its UVs cover the whole map: u = x / 960 and v = y / 540 in map units.
- **The cliffs** run only along the sea, with the `cliff` material.
- **A child `<id>-label`** sits on the ground at the land's label point, where its name and its armies go.
- **Extras** on each land: `id`, `region`, `terrain`, `value`. Unity's importer may drop them; the same facts are in `data/fantasy/governorates.json`.

## Checked on every build (the script stops if one fails)

- Each land's triangles cover exactly its outline's area.
- Every border point is a corner of the mesh, so neighbouring lands meet without a crack. They share every border point at the same height.
- Every top faces up, and every cliff faces out to sea.
- The file reads back as valid glTF (checked separately, together with a drawing of the mesh from above).

It was opened in a test Unity 6.3 project (URP, glTFast 6.22): it imports without errors, with all 30 lands.

## Importing into Unity

- **`ground.jpg`:** in its import settings, set **Max Size to 4096** and **Non-Power of 2 to None**. With Unity's defaults, the 3840 × 2160 texture is squeezed to 2048 × 2048.
- **`lands.glb`:** it is stored in Git LFS, so run `git lfs install` once before cloning or pulling.
- **Which way is north:** tested in Unity 6.3 with glTFast 6.22. The map comes in turned 180° (north to −Z), not mirrored. Turn the map's root object 180° about Y: then north is +Z and east is +X.

## Next, in Unity

- **Water:** a water material at y = 0.08, with foam along the coast, and the river's water from `river.json`.
- **Props:** small tree and rock models at the spots in `props.json`; nothing in the river. Castles later.
- **Borders:** the ground has none, as in the reference picture; when the game needs to show a land (selection, owner), Unity draws its outline on top.
- **Owner colours:** tinting a land or its border, and lighting up the selected land, by a shader or by an overlay on top of `ground.jpg`.
- **Armies and banners** on the `<id>-label` points.
