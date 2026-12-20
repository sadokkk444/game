# The Unity app

The game's app for Android (Stage 6). Who owns which folder is in `CLAUDE.md`; what the game client gives the screens is in `docs/game-client.md`.

## Opening it

1. Install **Unity 6000.3.30f1** (Unity 6.3 LTS) with **Android Build Support** from Unity Hub. Use exactly this version: changing it is its own PR.
2. Run `git lfs install` once, then pull.
3. In Unity Hub: **Add → Add project from disk**, and pick this `unity/` folder.

The first opening takes a few minutes: Unity rebuilds `Library/`, which git ignores.

## What's set up

- **Render pipeline:** URP, from Unity's "Universal 3D" template. Android uses the `Mobile` quality level (`Assets/Settings/Mobile_RPAsset`), the editor uses `PC`.
- **Android:** landscape only, IL2CPP, ARM64 and ARMv7, Android 7.1 (API 25) or newer. The target is the newest Android SDK installed with Unity.
- **Packages:** Newtonsoft JSON (the game client's messages), glTFast (to import `.glb` models such as `art/map/fantasy/3d/lands.glb`), the Input System, uGUI and the Test Framework.
- **Saving:** Force Text and visible `.meta` files. Commit every `.meta` with its asset.
- **The first scene:** `Assets/Screens/Boot.unity`, the only scene in the build for now.
- **Placeholders, to choose before the first Google Play upload:** the app's name (`Game`), the company (`GameTeam`) and the package id (`com.gameteam.game`). The package id can never change after that upload.

## The game client

`GameClient.Instance` is the screens' only link to the game: its state, events and methods are in `docs/game-client.md`. It creates itself in every scene and is kept across scenes, so any scene can be played on its own.

- **The connection, in the editor:** **Game → Game Client Settings**. `Server Url` is `ws://localhost:8080` by default; start the local server with `npm run server` from the repo root (or `PORT=8787 npm run server` if Windows reserves 8080, and set `ws://localhost:8787`). These settings are kept per computer, so changing them changes no file. A build always connects to the online server.
- **No server at all:** in the same window, pick a recording in **Play a recording** (`Assets/Scripts/Game/Recordings/`). Pressing Play then plays a whole recorded match against bots, at the chosen speed, or one message at a time with **Game → Next Recorded Message**. Nothing is sent anywhere.
- **A new recording:** `node server/scripts/record-match.ts [hero]` plays a whole match on the real server code with a fake clock (about a second) and writes `Recordings/vs-bots-<hero>.txt`.
- **The code:** `Assets/Scripts/Net/` holds the message classes (`Messages.cs`, `Orders.cs`, `ServerMessages.cs`), the JSON (`Json.cs`) and the WebSocket. `Assets/Scripts/Game/` holds `GameClient` and its logic, `GameSession`, which has no Unity in it so the tests can drive it.

## Tests

From the repo root, with the editor closed:

```
"C:/Program Files/Unity/Hub/Editor/6000.3.30f1/Editor/Unity.exe" -batchmode -projectPath unity -runTests -testPlatform EditMode -testResults results.xml
```

They read every message of a recorded match, write every message the phone sent and compare it with the recording, follow the steps of the whole match, and check the planning rules (orders, "I'm Done", previews, Tivor's spell, quick chat), ping and coming back. One more test plays the start of a match against bots on the real local server over a real WebSocket, a reconnect included. It needs Node and starts the server itself, so it runs only when asked: add `-testFilter Game.Client.Tests.LocalServerTests`.

In the editor: **Window → General → Test Runner**, EditMode.

## Building an APK from the command line

From the repo root:

```
"C:/Program Files/Unity/Hub/Editor/6000.3.30f1/Editor/Unity.exe" -batchmode -quit -projectPath unity -buildTarget Android -executeMethod Game.Build.AndroidBuild.Apk -logFile -
```

The APK goes to `unity/Builds/game.apk` (git ignores it). It is signed with Unity's debug key; the release key for Google Play comes later and is never committed. Close the editor first: Unity opens a project only once at a time.

## The map

Yusf's 3D map (#106, his new look of #139) is in `Assets/Map/`, in its own scene, `Map.unity`: the 30 lands with north at the top, the sea, the river, about 13,000 trees and rocks, 800 boulders at the foot of the cliffs, the sun and the elevated camera. On top of Yusf's look, a first pass made with Codex adds six sailing boats with their wakes, waves with white crests, clouds round the edge of the sea, moving cloud shadows, grass tufts, stones and reeds along the river, and darker hollows (pictures: `art/map/fantasy/3d/unity-renders/`).

- **Where it comes from:** the files in `Assets/Map/Data/` are copies of `art/map/fantasy/3d/` (`lands.glb`, `ground.jpg`, `ground-normal.jpg`, `ground-kinds.jpg`, `props.json`, `river.json`), and the shaders in `Assets/Map/Shaders/` of his `unity-test/Map/`. After Yusf rebuilds the map, **Game → Map → Copy Map Files From art** copies them again. **Game → Map → Set Up Map Scene** remakes the scene from the files already in `Assets/Map/Data/`, materials included.
- **Built when it loads:** the trees, rocks, boulders, river and the sea's shallows and foam are not saved in the scene. `MapDressing` builds them from `props.json` and `river.json` when the scene opens, in the editor too, in about 4 seconds on a PC (too slow for a phone: to do); the boats and their wakes too, always the same way. A saved copy would put tens of megabytes of generated meshes into git.
- **Which land is where:** `MapDressing.Grid` (a `LandGrid`) knows the ground's height and the land at any point of the map, with no physics. A tap on the map can use it later.
- **Pictures:** **Game → Map → Take Pictures** saves the views of Yusf's renders (`art/map/fantasy/3d/unity-test/`), a forest and a boat in `unity/Logs/Map/`, and logs the number of triangles. From the command line, with graphics (no `-nographics`): `-executeMethod Game.Map.EditorTools.MapShots.Run`.
- **On a phone:** **Game → Map → Build Android Map Preview** builds `Builds/map-preview.apk`, an app with the map scene alone.
- **Colour:** this project is in linear colour space and Yusf's test project is in gamma, so the trees' colours are converted (Yusf's sun was 1.42 there, 2.6 here; the Codex pass makes it 3.15, lower and warmer). The colour grade (the `Post` object, `Grade.asset`) is on, with a light bloom and vignette.
- **Thin lines:** the noise in the shaders uses a whole-number hash (`MapNoise.hlsl`, and `hash21` in the water and river shaders). Yusf's float hash drew a grid of thin lines across the sea here; keep the whole-number one when his shaders are copied again.
- **Shadows:** the camera is 14 units from the map, not 40, so the shadow distance covers the map and no more; the Codex pass raised the shadow map to 4096 with soft shadows in `Assets/Settings/` (Yusf's: to agree), heavy for a phone.
- **Cost:** about 1.43 million triangles, and the ground's relief and kinds pictures are uncompressed (about 90 MB of memory): not tried on a phone yet.
- **Tests:** `Game.Map.Tests` (EditMode) checks that every land of `data/fantasy/governorates.json` is in the model with its label, that the land meshes can be read when the map loads, and that the scene dresses itself and finds the right land under each label.
