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

## The screens

The 2D screens (`Assets/Screens/`) are one UI Toolkit document in `Boot.unity`, on the **Screens** object. `GameClient.Step` picks the screen: home, the waiting room, the questions, the split and the capital, planning, the reveal and the round's results, the end of the match. The split, the capital and planning are plain lists for now, so a whole match against bots can be played: Yusf's 3D map and HUD (`Assets/Map/`) take those steps over later.

- **Arabic and English:** every text is in `Scripts/Texts.cs`, in both languages; the button at the top of the home screen switches, and the choice is kept on the phone. Arabic uses Unity 6's Advanced Text Generator, which joins the letters and lays the text out right to left (Project Settings → UI Toolkit → Enable Advanced Text; `Screens.uss` sets `-unity-text-generator: advanced`). The `.rtl` class turns rows around.
- **The fonts, for now:** Noto Sans Arabic and Noto Sans (`Fonts/`, SIL Open Font License), each the other's fallback, made into font assets when the app starts, so no generated font file is kept in git. Yusf's UI style (`Assets/UI/`) replaces them.
- **The look:** `Screens.uss`; the colours are variables at its top. The layout of each screen is its `.uxml` file. Texts with the class `t` are keys of `Texts.cs`, put in the player's language at start.
- **Setting it up again:** **Game → Set Up Screens** (or `-executeMethod Game.Screens.EditorTools.ScreensSetup.Run`) turns on the advanced text, makes `Screens.asset` (the panel: 1280 × 720, matched on the height) and puts the Screens object in `Boot.unity`. Running it again changes nothing that is already right.
- **Without a server:** play a recording (see above) step by step, and press **Game → Next Recorded Message** to go through the whole match screen by screen.

## Tests

From the repo root, with the editor closed:

```
"C:/Program Files/Unity/Hub/Editor/6000.3.30f1/Editor/Unity.exe" -batchmode -projectPath unity -runTests -testPlatform EditMode -testResults results.xml
```

They read every message of a recorded match, write every message the phone sent and compare it with the recording, follow the steps of the whole match, and check the planning rules (orders, "I'm Done", previews, Tivor's spell, quick chat), ping and coming back. One more test plays the start of a match against bots on the real local server over a real WebSocket, a reconnect included. It needs Node and starts the server itself, so it runs only when asked: add `-testFilter Game.Client.Tests.LocalServerTests`.

The screens' tests are play-mode tests (`-testPlatform PlayMode`). Without a filter they check the texts: both languages, the same `{placeholders}`, and a text for every error code of `docs/data-format.md` and of the engine. Two more run only when asked, without `-nographics`:

- `-testFilter Game.Screens.Tests.RecordedMatchScreens` plays the recorded match through the screens and saves a picture of each screen, in Arabic and in English, in `unity/Logs/Screens/` (git ignores it). It also opens a governorate's moves and sends an army with the screen's own buttons.
- `-testFilter Game.Screens.Tests.LocalMatchScreens` starts the local server (it needs Node) and plays a match against bots with the screens' buttons only, from the home screen to the second round's question: the questions, the split, the capital, a recruit order and "I'm done".

In the editor: **Window → General → Test Runner**, EditMode or PlayMode.

## Building an APK from the command line

From the repo root:

```
"C:/Program Files/Unity/Hub/Editor/6000.3.30f1/Editor/Unity.exe" -batchmode -quit -projectPath unity -buildTarget Android -executeMethod Game.Build.AndroidBuild.Apk -logFile -
```

The APK goes to `unity/Builds/game.apk` (git ignores it). It is signed with Unity's debug key; the release key for Google Play comes later and is never committed. Close the editor first: Unity opens a project only once at a time.
