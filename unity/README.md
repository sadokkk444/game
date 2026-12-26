# The Unity app

The game's app for Android (Stage 6). Who owns which folder is in `CLAUDE.md`; what the game client gives the screens is in `docs/game-client.md`.

## Opening it

1. Install **Unity 6000.3.30f1** (Unity 6.3 LTS) with **Android Build Support** from Unity Hub. Use exactly this version: changing it is its own PR.
2. Run `git lfs install` once, then pull.
3. In Unity Hub: **Add → Add project from disk**, and pick this `unity/` folder.

The first opening takes a few minutes: Unity rebuilds `Library/`, which git ignores.

## What's set up

- **Render pipeline:** URP, from Unity's "Universal 3D" template. Android has two quality levels, `Mobile` (`Assets/Settings/Mobile_RPAsset`) and `Mobile light` (`MobileLight_RPAsset`: no shadows, no HDR, 75% of the screen's resolution). It starts on the light one, and the map steps up on a strong phone, see below. The editor uses `PC`.
- **Android:** landscape only, IL2CPP, ARM64 and ARMv7, Android 7.1 (API 25) or newer. The target is the newest Android SDK installed with Unity.
- **Packages:** Newtonsoft JSON (the game client's messages), glTFast (to import `.glb` models such as `art/map/fantasy/3d/lands.glb`), the Input System, uGUI and the Test Framework.
- **Saving:** Force Text and visible `.meta` files. Commit every `.meta` with its asset.
- **The scenes:** `Assets/Screens/Boot.unity` comes first and stays open; `Assets/Map/Map.unity` is loaded next to it when the player enters a room.
- **Placeholders, to choose before the first Google Play upload:** the app's name (`Game`), the company (`GameTeam`) and the package id (`com.gameteam.game`). The package id can never change after that upload.

## The game client

`GameClient.Instance` is the screens' only link to the game: its state, events and methods are in `docs/game-client.md`. It creates itself in every scene and is kept across scenes, so any scene can be played on its own.

- **The connection, in the editor:** **Game → Game Client Settings**. `Server Url` is `ws://localhost:8080` by default; start the local server with `npm run server` from the repo root (or `PORT=8787 npm run server` if Windows reserves 8080, and set `ws://localhost:8787`). These settings are kept per computer, so changing them changes no file. A build always connects to the online server.
- **No server at all:** in the same window, pick a recording in **Play a recording** (`Assets/Scripts/Game/Recordings/`). Pressing Play then plays a whole recorded match against bots, at the chosen speed, or one message at a time with **Game → Next Recorded Message**. Nothing is sent anywhere.
- **A new recording:** `node server/scripts/record-match.ts [hero]` plays a whole match on the real server code with a fake clock (about a second) and writes `Recordings/vs-bots-<hero>.txt`.
- **The code:** `Assets/Scripts/Net/` holds the message classes (`Messages.cs`, `Orders.cs`, `ServerMessages.cs`), the JSON (`Json.cs`) and the WebSocket. `Assets/Scripts/Game/` holds `GameClient` and its logic, `GameSession`, which has no Unity in it so the tests can drive it.

## The screens

The 2D screens (`Assets/Screens/`) are one UI Toolkit document in `Boot.unity`, on the **Screens** object. `GameClient.Step` picks the screen: home, the waiting room, the questions, the split and the capital, planning, the reveal and the round's results, the end of the match. The split, the capital and planning are on the 3D map; the reveal and the round's results are plain lists for now.

- **Arabic and English:** every text is in `Scripts/Texts.cs`, in both languages; the button at the top of the home screen switches, and the choice is kept on the phone. Arabic uses Unity 6's Advanced Text Generator, which joins the letters and lays the text out right to left (Project Settings → UI Toolkit → Enable Advanced Text; `Screens.uss` sets `-unity-text-generator: advanced`). The `.rtl` class turns rows around.
- **The fonts, for now:** Noto Sans Arabic and Noto Sans (`Fonts/`, SIL Open Font License), each the other's fallback, made into font assets when the app starts, so no generated font file is kept in git. Yusf's UI style (`Assets/UI/`) replaces them.
- **On the map:** `MapStage.cs` loads the Map scene once the player is in a room and draws it only under the screens that lie on it (`GameScreen.OnMap`), so the map costs nothing during the questions. `PickScreen.cs` colours the lands, lights the ones the server lets the player pick, turns a tap into a land, and sends it only when the button is pressed. The map is framed inside the element `free` of `Pick.uxml`, so the panels never cover the island.
- **Planning on the map** (#148): `PlanningScreen.cs` keeps the camera over the player's own lands (`MapView.Stay`) and shows the land it looks at in the panel at the bottom; a tap on another player's land shows what is known of it there. `OwnLands.cs` puts the names and the armies' numbers on the map and the small map in the corner. `MapTouch.cs` turns fingers into moving, zooming and tapping. What stands on each land comes from the view the server sends (`MapStage.ShowMatch`): a town and an army only where `units` is there.
- **Music and sounds:** `ScreenSounds.cs` follows the game client and plays the sounds of `Assets/UI/Sound/`; which one plays when is in `art/sound/README.md`. A button made with `UI.Button`, or written in a `.uxml`, clicks by itself; `.Heard(Sfx.UiConfirm)` gives it another sound. The two switches, music and sounds, are put in every element with the class `sound-switches` (`SoundSwitches.cs`): a new screen needs one.
- **The look:** `Screens.uss`; the colours are variables at its top. The layout of each screen is its `.uxml` file. Texts with the class `t` are keys of `Texts.cs`, put in the player's language at start.
- **Setting it up again:** **Game → Set Up Screens** (or `-executeMethod Game.Screens.EditorTools.ScreensSetup.Run`) turns on the advanced text, makes `Screens.asset` (the panel: 1280 × 720, matched on the height) and puts the Screens object in `Boot.unity`. Running it again changes nothing that is already right.
- **Without a server:** play a recording (see above) step by step, and press **Game → Next Recorded Message** to go through the whole match screen by screen.

## Tests

From the repo root, with the editor closed:

```
"C:/Program Files/Unity/Hub/Editor/6000.3.30f1/Editor/Unity.exe" -batchmode -projectPath unity -runTests -testPlatform EditMode -testResults results.xml
```

They read every message of a recorded match, write every message the phone sent and compare it with the recording, follow the steps of the whole match, and check the planning rules (orders, "I'm Done", previews, Tivor's spell, quick chat), ping and coming back. One more test plays the start of a match against bots on the real local server over a real WebSocket, a reconnect included. It needs Node and starts the server itself, so it runs only when asked: add `-testFilter Game.Client.Tests.LocalServerTests`.

The screens' tests are play-mode tests (`-testPlatform PlayMode`). Without a filter they check the texts (both languages, the same `{placeholders}`, and a text for every error code of `docs/data-format.md` and of the engine) and planning on the map with the recorded match: moving, zooming, the small map, taps. Three more run only when asked, without `-nographics`:

- `-testFilter Game.Screens.Tests.RecordedMatchScreens` plays the recorded match through the screens and saves a picture of each screen, in Arabic and in English, in `unity/Logs/Screens/` (git ignores it). It also taps a land on the map, opens a governorate's moves and sends an army with the screen's own buttons.
- `-testFilter Game.Screens.Tests.LocalMatchScreens` starts the local server (it needs Node) and plays a match against bots with the screens' buttons only, from the home screen to the second round's question: the questions, the split and the capital by tapping the map, a recruit order and "I'm done".
- `-testFilter Game.Screens.Tests.PlanningPictures` saves pictures of planning on phones and tablets, at both levels of the map.

In the editor: **Window → General → Test Runner**, EditMode or PlayMode.

## Building an APK from the command line

From the repo root:

```
"C:/Program Files/Unity/Hub/Editor/6000.3.30f1/Editor/Unity.exe" -batchmode -quit -projectPath unity -buildTarget Android -executeMethod Game.Build.AndroidBuild.Apk -logFile -
```

The APK goes to `unity/Builds/game.apk` (git ignores it). It is signed with Unity's debug key; the release key for Google Play comes later and is never committed. Close the editor first: Unity opens a project only once at a time.

## The sounds

`Assets/UI/Sound/` plays the game's sounds and music (#106): `GameSound.Play(Sfx.UiTap)`, `GameSound.Music(Track.Planning)`. What to call and when: `art/sound/README.md`, "How the app plays them".

## The map

Yusf's 3D map (#106, his new look of #139) is in `Assets/Map/`, in its own scene, `Map.unity`: the 30 lands with north at the top, the sea, the river, about 17,000 trees and rocks, 330 boulders at the foot of the cliffs, six ships, the sun and the elevated camera. The light, the sea, the trees, the mountains and the shaders were reworked with Codex to match the painted style (`art/map/fantasy/war-map-style.jpg`). Pictures: `art/map/fantasy/3d/unity-renders/`.

- **The camera never turns** (orthographic, looking north, 51 degrees down), and the look depends on it: the trees, rocks, ships and mountains are detailed 3D models made in Blender, drawn once from exactly that angle, light included. The game only shows these pictures. If the camera or the sun ever changes, make the pictures again.
  - **Trees, rocks, ships:** `art/map/fantasy/3d/props/build-props.py` (Blender 5.3) makes `sprites/` and `sprites.json`; `pack.py` puts them and the ships' wakes in one picture, `Data/trees.png`, with `trees.json`.
  - **Mountains:** `art/map/fantasy/3d/peaks/build-peaks.py` (Blender 5.3) sculpts them from `lands.glb` and draws `Data/peaks.png`; `Ground.shader` lays it over the simple mesh along the camera's axes. Run it again after `lands.glb` changes.
- **Where it comes from:** the files in `Assets/Map/Data/` are copies of `art/map/fantasy/3d/` (`lands.glb`, `ground.jpg`, `ground-normal.jpg`, `ground-kinds.jpg`, `props.json`, `river.json`), except these:
  - `noise.png` (soft noise the shaders read) and `biomes.png` (where the swamps, the green coasts and the beaches are) are written by `art/map/fantasy/3d/map-textures.py`;
  - `waves.png` (the waves and foam of the sea) is written by `art/map/fantasy/3d/waves.py`, and `trees.png` and `trees.json` by `props/pack.py`;
  - `towns.png`, `towns-owner.png` (what takes the owner's colour) and `towns.json` (the towns, the armies and the heroes) are written by `art/map/fantasy/3d/towns/pack.py`;
  - `map.bytes`, `shade.png` and `borders.png` are baked from the other files, see the next point.
- **Baked ahead:** **Game → Map → Bake** (about 20 seconds) works out everything the map needs and saves it: `map.bytes` holds the ground's height and which land is where, also as the game camera sees them, the distance to the shore, the river, the place of every tree and stone, the places for each land's town and capital, and a simpler version of each land for when it is far away; `shade.png` holds the sun's shadows and the open sky on the ground, for the light level; `borders.png` holds how far each place is from the nearest border and from the coast, and which border that is. A test fails when they are older than the files they come from.
- **After a change:** **Copy Map Files From art** copies Yusf's files again; **Set Up Map Scene** bakes and remakes the scene, materials included (material colours are the defaults in the shaders).
- **Loading:** `MapDressing` reads `map.bytes` and hands it to the graphics card when the scene opens, in the editor too, in about 0.3 seconds on a PC (it was 3.7). Nothing it makes is saved in the scene.
- **Trees:** each tree, stone or ship is a flat picture of two triangles that faces the camera (`PropField.cs`, `Trees.shader`), drawn from north to south, one mesh per part of the map. Their shadows are in `shade.png`. The lands have a near and a far mesh.
- **Two levels** (`MapQuality.cs`): **high**, with real shadows, bloom and 60 frames a second, and **light**, for weak phones: the shaders' `_MAP_LIGHT` keyword, baked shadows, half-size pictures, 30 frames a second. The map picks one from the phone's memory, processor and graphics, and steps down by itself (and remembers it) when it runs under 26 frames a second.
- **Cost:** the whole map is 84,000 triangles (1,432,000 in the first version, 188,000 before the trees became pictures), and zoomed in 52,000 on the light level, 167,000 on the high one. The map's pictures are compressed on Android (ASTC, about 20 MB in all; the light level loads the big ones at half size); this only works when their sides are powers of two, or Unity silently leaves them uncompressed (110 MB). **On a weak phone** (Samsung Galaxy A04s, SM-A047F: 3.7 GB, Mali-G52, 1600 × 720), 2026-12-24, with the new trees, sea and mountains: the light level ran at 55 (whole map), 52 (zoomed in), 55 (forest) and 60 (coast) frames a second, and the game asks for 30 there; the look before it ran at 58 to 60. The high level ran at 14 to 22, so the map is right to give this phone the light one. The map was ready in 0.2 s and moved smoothly 0.8 s after Unity's logo.
- **On a phone:** **Game → Map → Build Android Map Preview** builds `Builds/map-preview.apk`, an app with the map alone. It first times the start, then goes round four views at both levels for about a minute, and shows the frames per second of each: a picture of that last screen is all we need.
- **Which land is where:** `MapDressing.Grid` (a `LandGrid`) knows the ground's height and the land at any point of the map, with no physics. `MapView.LandAt` uses it for a tap.
- **The match on the map:** screens use only `MapView.Instance`: `Own(land, player)` for the owner's colour, `Open(lands)` for the lands that glow while the others go darker, `Chosen` for the land under the finger, `LandAt` and `PointOf` to go from the screen to a land and back, `Frame(part)` to keep the island clear of the panels, `Show`. The borders and colours are one see-through layer on each land (`LandMarks.cs`, `Marks.shader`), drawn on the ground's own mesh. The lands under snow (`MapDressing.Snowy`, found by **Set Up Map Scene**) get more colour, or red would look pink there. The six player colours are `MapView.PlayerColours`; `Screens.uss` has the same ones, and a test compares them.
- **After the split** (#148): `Settled` gives the lands their natural ground back, with a band of the owner's colour around all of a player's lands. `Stand(land, life)` puts a town and an army on a land (`Towns.cs`, `Towns.shader`): each is one picture, like the trees, on a place found by the bake (dry, level, on the land itself, not behind a hill; the log says how good each one is). The trees there make room only while the town is shown (`_MapClear`). `Stay(mine, home, part)` keeps the camera over a player's lands: `MapCamera.cs` moves it (the way down, the finger, the glide, the zoom between 1.02 and 2.2 map units high, more on a narrow screen so that a whole town fits), `SmallMap.cs` draws the small map with a second camera, only when something on it changed. `FlyTo(land)` goes down to any land, for a battle too.
- **Pictures:** **Game → Map → Take Pictures** saves thirteen views at both levels, four of them with players' colours, in `unity/Logs/Map/high` and `light`, and logs the triangles in view. From the command line, with graphics (no `-nographics`): `-executeMethod Game.Map.EditorTools.MapShots.Run`, or `MapShots.SetupAndRun` to remake the scene first. `MapShots.EveryTown` takes one of each land's town and capital with a large army, in `unity/Logs/Map/towns`: look at them after a change of the places or of the pictures.
- **Colour:** this project is in linear colour space and Yusf's test project is in gamma, so the trees' colours are converted, and the sun is 3.15 here for his 1.42. The colour grade (the `Post` object, `Grade.asset`) is on at the high level only.
- **The shaders are not Yusf's any more:** they read `noise.png` instead of working the noise out for each pixel, which was slow on a phone and once drew a grid of thin lines across the sea. Don't copy his shaders over them.
- **Tests:** `Game.Map.Tests` (EditMode) checks that every land of `data/fantasy/governorates.json` is in the model with its label, that the baked files are up to date, that the far lands keep their outlines and stay small, that no land has holes, that a slow phone is noticed, that both levels exist, that the scene dresses itself and finds the right land under each label, that every town, army and hero has room on its land and is seen whole, and that the camera follows the fingers and never leaves the player's lands.
