# The fantasy map in 3D (Stage 6)

`lands.glb` holds the 30 lands of the fantasy map as 3D tiles, ready to import into Unity. `lands-preview.png` shows them.
Both are built from the map data by `build-lands.py`:

```
python art/map/fantasy/3d/build-lands.py --preview art/map/fantasy/3d/lands-preview.png
```

Run it again whenever `data/fantasy/map-shapes.json` or `data/fantasy/governorates.json` changes.

## What's in the file

- **Size and axes:** glTF 2.0, Y up, 1 unit = 40 map pixels. The map is 24 × 13.5 units, centred on 0. East is +X and north is −Z.
- **Orientation in Unity:** depending on the importer, the map may come in turned 180° about Y. It is never mirrored.
- **One object per land,** named by its id (`goldfield`, `icewall`…). In code, `transform.Find(id)` finds it.
- **Two parts per land:**
  - the top, with one material per terrain (`terrain-plains`, `terrain-forest`…);
  - the sides, with the `cliff` material.
- **A child `<id>-label`** sits on the top of each land, where its name and its armies go.
- **Extras** on each land: `id`, `region`, `terrain`, `value`. Unity's importer may drop them; the same facts are in `data/fantasy/governorates.json`.
- **Neighbours share their border points,** so the tiles fit together with no gap.

## Heights and colours (starting values)

- **Tile thickness:** every tile is 0.25 thick.
- **Extra height on top, by terrain:**
  - mountains +0.3;
  - snow +0.22;
  - forest +0.08;
  - desert +0.04;
  - plains, coast and swamp +0.
- **Colours:** the same as `../render.py`. In Unity the materials are meant to be replaced (real textures, the owner's colour on the edge, the selected land lit up).

## Checked when it was built

- Every face points outward, and every top faces up.
- The file reads back as valid glTF.
- Each land's top covers exactly its outline's area.

It was not yet opened in Unity, which isn't installed yet.

## Not here yet

Trees, rocks and mountain peaks as props on the tiles, sea and coast, borders drawn as lines, and the armies.
Those come in the Unity scene.
