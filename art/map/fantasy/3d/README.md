# The fantasy map in 3D (Stage 6)

These files are the ground of the 3D map, the first of its four layers:

1. **the painted ground** (`ground.jpg`);
2. **the relief** (in `lands.glb`);
3. **things on the land:** trees and rocks as models, villages, castles, banners, armies;
4. **sea and light.**

Layers 3 and 4 are made in the Unity scene. `lands-preview.jpg` shows layers 1 and 2, with a quick sea and light.
It is drawn by a small Python renderer, not by Unity.

```
pip install -r art/map/fantasy/3d/requirements.txt
python art/map/fantasy/3d/build-lands.py --preview
```

It needs Python 3.10 or newer with numpy, scipy, matplotlib and Pillow (`requirements.txt`).

It takes about a minute. Run it again whenever `data/fantasy/map-shapes.json` or `data/fantasy/governorates.json` changes.
The random parts use a fixed seed, so every run gives the same map.

## The files

- **`ground.py`:** builds the relief (a height map) and the painted ground from the terrain of each land.
  - **The relief:**
    - mountains and snow rise into domed ranges with ridges;
    - forests are hilly, deserts have dunes, and plains, coast and swamp stay low;
    - the shore has cliffs, except on coast land, which slopes down to a beach.
  - **The painted ground:**
    - the colours follow the map asset sheet's palette (forest #2D5A27, grass #7FA043, dry #CBA64A, rock #8B6F4E, cliff #6E6B66, snow #E8EEF7), and biomes blend smoothly into each other;
    - plains are grass with golden dry patches and darker meadows, on rolling hills (coast and forest land has them too);
    - a river runs from the northern mountains to the south coast (`RIVER` in `ground.py`); it runs in a valley with sloped banks; its water level never rises downstream and meets the sea through a gap in the cliffs. `river.json` gives Unity its path (map units), water level and half-width, to build the water surface;
    - forests are a dark forest floor, with no trees painted: trees and rocks are 3D models placed in Unity;
    - the middle range is brown rock; snow lands are smooth, white snowfields with a few long ridges, blue-grey hollows, wind lines and grey rock on the crests (the sharp peaks are 3D models placed in Unity);
    - deserts are dunes, each land its own shade (golden, beige or red); swamps have pools; coast land has beaches;
    - light comes from the north-west, with a thin, faint line on every border.
- **`build-lands.py`:** builds `lands.glb` and `ground.jpg`.
- **`lands.glb`:** the 30 lands as 3D tiles whose tops follow the relief. It is about 59,000 triangles and 1.9 MB.
- **`ground.jpg`:** the texture over the whole map, 2880 × 1620.

## What's in `lands.glb`

- **Size and axes:** glTF 2.0, Y up, 1 unit = 40 map units. The map is 24 × 13.5 units, centred on 0. East is +X and north is −Z.
- **Orientation in Unity:** depending on the importer, the map may come in turned 180° about Y. It is never mirrored.
- **Sea level:** y = 0.08. A water plane at that height hides the tiles' feet, and the highest peaks are at about y = 0.9.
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

- **`ground.jpg`:** in its import settings, set **Max Size to 4096** and **Non-Power of 2 to None**. With Unity's defaults, the 2880 × 1620 texture is squeezed to 2048 × 2048.
- **`lands.glb`:** it is stored in Git LFS, so run `git lfs install` once before cloning or pulling.
- **Which way is north:** tested in Unity 6.3 with glTFast 6.22. The map comes in turned 180° (north to −Z), not mirrored. Turn the map's root object 180° about Y: then north is +Z and east is +X.

## Next, in Unity

- **Water:** a water material at y = 0.08, with foam along the coast.
- **Props:** tree and rock models scattered on forests and mountains, then villages and castles.
- **Owner colours:** tinting a land or its border, and lighting up the selected land, by a shader or by an overlay on top of `ground.jpg`.
- **Armies and banners** on the `<id>-label` points.
