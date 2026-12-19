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
- **The first scene:** `Assets/Screens/Boot.unity`. The game client will live there.
- **Placeholders, to choose before the first Google Play upload:** the app's name (`Game`), the company (`GameTeam`) and the package id (`com.gameteam.game`). The package id can never change after that upload.

## Building an APK from the command line

From the repo root:

```
"C:/Program Files/Unity/Hub/Editor/6000.3.30f1/Editor/Unity.exe" -batchmode -quit -projectPath unity -buildTarget Android -executeMethod Game.Build.AndroidBuild.Apk -logFile -
```

The APK goes to `unity/Builds/game.apk` (git ignores it). It is signed with Unity's debug key; the release key for Google Play comes later and is never committed. Close the editor first: Unity opens a project only once at a time.
