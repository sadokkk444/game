# The 3D map in a test Unity project

These scripts and shaders built the map renders in this folder (`render-map.jpg`, `render-close.jpg`).
They come from a throwaway Unity project on Yusf's PC.

**The map is now in the real project, in `unity/Assets/Map/` (#138).** The shaders moved there
(`unity/Assets/Map/Shaders/`), and the scripts became `MapSetup`, `MapDressing` and `PropMesh` (see
`unity/README.md`, "The map"). The scripts here stay as the record of how the renders were made.

## How to run them

1. Make a Unity **6000.3.30f1** project with these packages:
   - `com.unity.render-pipelines.universal` 17.3.0 (URP);
   - `com.unity.cloud.gltfast` 6.22.0.
2. Copy `Editor/*.cs` to `Assets/Editor/` and `unity/Assets/Map/Shaders/*.shader` to `Assets/Map/`.
3. Copy these files from `art/map/fantasy/3d/` to `Assets/Map/`: `lands.glb`, `ground.jpg`, `props.json`, `river.json`.
4. Run `MapAll.Build`. It works in batch mode, so the editor window doesn't have to open:

   ```
   Unity.exe -batchmode -quit -projectPath <project> -executeMethod MapAll.Build -logFile build.log
   ```

   - The first run of `MapUrp.SetupUrp` creates the URP asset and sets `ground.jpg`'s import (Max Size 4096, Non-Power of 2 None).
   - The renders go to `Renders/` in the project: `urp-tilted.png` (the whole map), `urp-close.png`, `urp-coast.png`, `urp-village.png` and `urp-cliffs.png`.
   - `MapShots.Run` only re-renders the saved scene.

## What each part does

- **`MapUrp.cs`:**
  - sets up URP;
  - imports the map and turns it 180° (glTFast brings it in with north at −Z);
  - swaps in the full-size ground texture;
  - adds the sun, the water plane and the colour grading;
  - sets the elevated orthographic camera, at 46° pitch;
  - takes the renders.
- **`MapRiver.cs`:** builds the river's water ribbon from `river.json`, with a collider so no trees land in it.
- **`MapProps.cs`:**
  - `BuildFromJson` places about 17,000 small trees and rocks at the spots in `props.json`;
  - `Boulders` adds rocks at the foot of the cliffs;
  - the older `Build`, with per-land recipes and villages, is not used now.
- **Shaders, all URP:**
  - `Water` is the sea: colour by distance to the coast, foam and glints;
  - `Cliff` is layered tan rock with columns and a wet line;
  - `River` is turquoise moving water;
  - `Props` is vertex colours with shadows.

## Still to do, compared with the reference picture

- The snow mountains look grey and mushy. They should be crisp white with sharp dark ridges.
- The middle ranges are thinner and less rocky than in the reference.
- The desert edges are still a bit round.
- The reference has faint dirt paths, and the map has none.
- The ground has no land borders, as in the reference. The game needs Unity to draw a land's outline when it shows that land (selection, owner).
