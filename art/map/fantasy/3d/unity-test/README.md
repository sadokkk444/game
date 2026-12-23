# The 3D map in a test Unity project

These scripts and shaders built the map renders in this folder (`render-map.jpg`, `render-close.jpg`, `render-snow.jpg`, `render-cliffs.jpg`).
They come from a throwaway Unity project on Yusf's PC.

**The map is now in the real project, in `unity/Assets/Map/` (#138):** see `unity/README.md`, "The map". The scripts became
`MapSetup`, `MapDressing` and `PropMesh` there, and the shaders in `unity/Assets/Map/Shaders/` have changed since (a
whole-number noise hash, and the Codex pass). What is here stays as the record of how these renders were made.

## How to run them

1. Make a Unity **6000.3.30f1** project with these packages:
   - `com.unity.render-pipelines.universal` 17.3.0 (URP);
   - `com.unity.cloud.gltfast` 6.22.0.
2. Copy `Editor/*.cs` to `Assets/Editor/` and `Map/*.shader` and `Map/*.hlsl` to `Assets/Map/`.
3. Copy these files from `art/map/fantasy/3d/` to `Assets/Map/`: `lands.glb`, `ground.jpg`, `ground-normal.jpg`, `ground-kinds.jpg`, `props.json`, `river.json`.
4. Run `MapAll.Build`. It works in batch mode, so the editor window doesn't have to open:

   ```
   Unity.exe -batchmode -quit -projectPath <project> -executeMethod MapAll.Build -logFile build.log
   ```

   If Unity says it has no licence (Unity Hub closed), Unity's command line tool runs the same thing: `unity run <project> --non-interactive -- -executeMethod MapAll.Build`.

   - The first run of `MapUrp.SetupUrp` creates the URP asset and sets `ground.jpg`'s import (Max Size 4096, Non-Power of 2 None).
   - The renders go to `Renders/` in the project: `urp-tilted.png` (the whole map), `urp-close.png`, `urp-coast.png`, `urp-village.png` and `urp-cliffs.png`.
   - `MapShots.Run` only re-renders the saved scene.

## What each part does

- **`MapUrp.cs`:**
  - sets up URP;
  - imports the map and turns it 180° (glTFast brings it in with north at −Z);
  - gives the land its `Ground` material (painted ground, normal map, kinds);
  - adds the sun, the water plane and the colour grading;
  - sets the elevated orthographic camera, at 54° pitch;
  - takes the renders.
- **`MapRiver.cs`:** builds the river's water ribbon from `river.json`, with a collider so no trees land in it.
- **`MapProps.cs`:** makes the trees and rocks in code and places about 13,300 at the spots in `props.json`:
  - firs with ragged skirts of branches; broad-leaved trees of several uneven clumps; no two alike;
  - stones cut by random flat planes, so they have faces and edges like broken rock; `Boulders` puts them at the cliffs' feet.
- **Shaders, all URP** (`MapNoise.hlsl` is shared):
  - `Ground`: the painted ground with its normal map, and close-up rock, grass and snow detail;
  - `Cliff`: the blocks' stone, layers, cracks, grass on ledges and a wet foot;
  - `Props`: vertex colours with leaf or rock detail;
  - `Water`: depth colours with currents, broken white surf and glints;
  - `River`: moving water with rapids in places; the land's banks cut its edge.

## Still to do

- **Speed on a phone, not tested.** The land is about 255,000 triangles and the trees and rocks about 1,050,000, with noise worked out per pixel. Expect to need: a few shared tree and stone meshes drawn with GPU instancing, simpler ones far away, and the noise read from a texture.
- The ground has no land borders, as in the reference. The game needs Unity to draw a land's outline when it shows that land (selection, owner).
