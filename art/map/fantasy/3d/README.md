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

It takes about four minutes. Run it again whenever `data/fantasy/map-shapes.json` or `data/fantasy/governorates.json` changes.
The random parts use a fixed seed, so every run gives the same map.

## The files

- **`ground.py`:** builds the relief (a height map), the painted ground and the spots for trees and rocks. It follows the map reference picture: **one natural landscape**, with no lines between lands. Each land's terrain only guides where ranges, forests and dry land are.
  - **The coast:** the outlines in `map-shapes.json`, broken up with coves, points and notches (up to a few map units). Lands still share every border point. `OUTLINES` holds the result.
  - **The relief:**
    - the ranges rise along crest lines (`SNOW`, `ROCKY`), then simulated rain and rivers carve them (`erosion.py`), so their ridges, spurs and valleys are the ones water makes;
    - small broken hills among the ranges, rocky outcrops over the low land (away from the lands' label points), low dunes in the deserts;
    - flat land is 0.40 high, the sea 0.08.
  - **The painted ground:**
    - every edge is bent by noise, so no region is round or straight;
    - green and olive grass, a golden east, pale sand along the middle of the south coast, red, yellow and golden deserts, ochre earth round the ranges;
    - banded rock on steep faces, pale scree where water runs; snow wherever the ground can hold it, with bare rock on the ribs;
    - winding dirt paths between neighbouring lands;
    - no light is painted in, only shade in hollows: Unity's sun lights it.
  - **The river** runs from the northern mountains to the south coast (`RIVER`), winding, with uneven gravel banks; its water level never rises downstream.
- **`erosion.py`:** the carving (the "stream power" law geologists use), in numpy.
- **`ground-normal.jpg`:** the fine relief as a normal map in the world's axes (x east, y up, z north), 3840 × 2160.
- **`ground-kinds.jpg`:** what the ground is made of, for close-up detail: red rock, green plants, blue snow.
- **`props.json`:** where Unity puts trees and rocks, from the same fields as the ground colours: per kind (`pine`, `leafy`, `autumn`, `snowpine`, `bush`, `crag`, `snowcrag`, `sandcrag`, `rock`), a list of `[x, y, size]` in map units. About 13,300 spots.
- **`river.json`:** the river's path in map units, with its water level and half-width, for Unity to build the water surface.
- **`build-lands.py`:** builds `lands.glb`, the three pictures, `props.json` and `river.json`.
- **`map-textures.py`:** run `python art/map/fantasy/3d/map-textures.py` to write `noise.png` and `biomes.png` into `unity/Assets/Map/Data/` with NumPy, Pillow and SciPy.
  Import both with sRGB off and mipmaps on. Repeat the 256 × 256 noise tile and clamp the 1024 × 576 biome map with Non-Power of 2 set to ToNearest.
- **`props/`:** the trees, rocks and ships of the game, modelled in Blender 5.3 and drawn once from the game camera's angle (orthographic, looking north, 51 degrees down; the camera never turns):
  - `build-props.py` makes the models, `sprites/` and `sprites.json`: `blender --background --factory-startup --python art/map/fantasy/3d/props/build-props.py`;
  - `pack.py <this folder> unity/Assets/Map/Data` (NumPy, Pillow) puts them in one picture, `trees.png`, with `trees.json`.
- **`peaks/`:** the mountains, sculpted from `lands.glb` at a much finer scale and drawn the same way into `unity/Assets/Map/Data/peaks.png`, which the game lays over its simple mesh. `build-peaks.py` runs in Blender as above (about a minute and a half; `-- --draft` at the end for a quick half-size try). For previews laid over the real game it reads `unity/Logs/Map/now/map.png` and `zoomed.png`: take them with **Game → Map → Take Pictures** and copy them there.
- **`towns/`:** the towns and the capital, built stone by stone in Blender 5.3 and drawn like the trees (the same camera and sun, real shadows): `towns.py` draws one kind (`blender -b --factory-startup -P art/map/fantasy/3d/towns/towns.py -- <out folder> <kind>`, up to a minute each), and `pack.py <out folder>` puts them, the armies and the heroes in the game's picture, `unity/Assets/Map/Data/towns.png`. The drawn pictures (12 MB) are not kept in git: draw them again to change one.
- **The armies and the heroes** are in `art/units/3d/`: `infantry.py` and `atlas.py` make the infantryman (`infantry.glb`, by Codex), `squads.py` draws him in companies of 13, 33 and 49, and `hero.py` draws a hero from a rigged model.
- **`waves.py`:** writes `waves.png`, the waves and the foam of the sea.
- **`lands.glb`:** the 30 lands as 3D tiles whose tops follow the relief. Points inside a land are 2 map units apart, 1 on steep ground, with rows along the river's banks: about 255,000 triangles and 7.3 MB, cliffs included.
- **`ground.jpg`:** the texture over the whole map, 3840 × 2160.

## What's in `lands.glb`

- **Size and axes:** glTF 2.0, Y up, 1 unit = 40 map units. The map is 24 × 13.5 units, centred on 0. East is +X and north is −Z.
- **Orientation in Unity:** depending on the importer, the map may come in turned 180° about Y. It is never mirrored.
- **Sea level:** y = 0.08. A water plane at that height hides the tiles' feet, and the highest summits are at about y = 1.75.
- **One object per land,** named by its id (`goldfield`, `icewall`…). In code, `transform.Find(id)` finds it.
- **The top** has the `ground` material, textured with `ground.jpg`. Its UVs cover the whole map: u = x / 960 and v = y / 540 in map units.
- **The cliffs** run only along the sea, with the `cliff` material: great blocks of rock with cracks between them. Their UV is (0 in a crack to 1 on a block, the block's random tint).
- **A child `<id>-label`** sits on the ground at the land's label point, where its name and its armies go.
- **Extras** on each land: `id`, `region`, `terrain`, `value`. Unity's importer may drop them; the same facts are in `data/fantasy/governorates.json`.

## Checked on every build (the script stops if one fails)

- Each land's triangles cover exactly its outline's area (the broken-up one, so not exactly `map-shapes.json`'s).
- Every border point is a corner of the mesh, so neighbouring lands meet without a crack. They share every border point at the same height.
- Every top faces up, and the cliffs face out to sea (under 3% of their triangles may fold over inside the cracks).
- The file reads back as valid glTF (checked separately, together with a drawing of the mesh from above).

It was opened in a test Unity 6.3 project (URP, glTFast 6.22): it imports without errors, with all 30 lands.

## Importing into Unity

- **`ground.jpg`:** in its import settings, set **Max Size to 4096** and leave **Non-Power of 2 on ToNearest** (it becomes 4096 × 2048). With a max size of 2048 it is squeezed to 2048 × 1024; with Non-Power of 2 on None, Android gets it uncompressed (42 MB instead of 5).
- **`ground-normal.jpg`, `ground-kinds.jpg`:** the same, and **sRGB off** (they hold numbers, not colours).
- **`lands.glb`:** it is stored in Git LFS, so run `git lfs install` once before cloning or pulling.
- **Which way is north:** tested in Unity 6.3 with glTFast 6.22. The map comes in turned 180° (north to −Z), not mirrored. Turn the map's root object 180° about Y: then north is +Z and east is +X.

## Next, in Unity

- **Water:** a water material at y = 0.08, with foam along the coast, and the river's water from `river.json`.
- **Props:** small tree and rock models at the spots in `props.json`; nothing in the river. Castles later.
- **Borders:** the ground has none, as in the reference picture; when the game needs to show a land (selection, owner), Unity draws its outline on top.
- **Owner colours:** tinting a land or its border, and lighting up the selected land, by a shader or by an overlay on top of `ground.jpg`.
- **Armies and banners** on the `<id>-label` points.
