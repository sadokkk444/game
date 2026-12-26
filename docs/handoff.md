# Handoff notes

Newest entry at the top. Each Claude session ends by adding an entry here, so the next session (yours or the other person's) knows where things stand.

Format:

```
## YYYY-MM-DD — <name>
- Done: ...
- Next: ...
- Blocked / question for <other person>: ...
```

---

## 2026-12-26 — Sadok (@sadokkk444), the words and the sounds in the screens (#106)
- Done: "land" / «أرض» and «تحالف» in every text of the app, and its new name on the home screen. A test keeps the words.
- Done: Yusf's music and sounds in every screen (`ScreenSounds.cs`), each button too, and two switches in the corner of every screen: music and sounds. What comes together is heard one after another; before the results a player hears only their own orders.
- For Yusf: `your-turn` is also heard at the capital choice, and a round without battles keeps the planning music. Not heard yet: `order-build`, `order-spell`, `march`.
- Not tried on a phone yet: how loud it is, and headphones.
- Sadok's answer about the player's city: **yes, a simple one before January 8.** The five missing orders still come first; if it slows the rest, it moves to after the test. How the home screen loads it is in #106.
- Next for Sadok: the phantom army (the data format first), then the missing orders on the planning screen, with the new capital after losing one.

## 2026-12-26 — Yusf (@Yusf-afk), the name, the story, the icon and the store page (#106)
- The name **Heirs of Ink / ورثة الحبر**, the story (`docs/story.md`), the icon (`art/store/icon.png`) and the Google Play page in both languages, with what Google asks for (`docs/store-page.md`). Texts and pictures only, no code.
- Sadok's three changes from his review of #150 are in: he agrees with the name and the icon, one word for a pact («تحالف»), and the new phantom army, which stands in your own land.
- The page still promises building, spells, pacts, phantom armies and the rebels' army: a line comes out if its part isn't in the app by the friends' test.
- The friends' test should run as a **closed test on Google Play**: a new personal developer account needs 12 testers for 14 days in a row before it can publish.
- Next for Yusf: the icon again with a smaller raven, so a round icon keeps the whole crown. Question for Sadok, in #106: a simple version of the player's city before the friends' test?

## 2026-12-25 — Sadok (@sadokkk444), Yusf's five requests reviewed (#106)
- Merged tonight: the sounds (#146), their player (#153), the heroes' voices (#155), how to play (#154), the units of a battle (#151, #152) and planning on the map (#149), with Yusf's three remarks fixed. The store page (#150) waits for small changes, written there.
- Sadok's answers: **yes to the name, the icon and the app id `com.heirsofink.game`**; "land" / «أرض» everywhere in the app; one word for a pact, «تحالف»; the phantom army will make one of your lands look as if it held a large army for the whole next round; building, spells, pacts, phantom armies and the rebels' army come into the app before the friends' test.
- Found by playing whole matches on the local server: the towns' names and the small map never showed in a real match, only in the tests. Fixed in #149.
- Next for Sadok: the words and the sounds in the screens, the phantom army (the data format first, for Yusf to approve), the battles on the map, then the missing orders on the planning screen. The live server must be deployed again before a battle's units reach the app.

## 2026-12-25 — Yusf (@Yusf-afk), the heroes' voices (#106)
- Done: each hero says a short line in English when picked, for example Korrik: "Iron does not apologize." Yusf made the six voices with ElevenLabs, on a paid plan. Tested in Unity with no window, not on a phone.
- For Sadok: when you tap a hero, call `GameSound.Play(Sfx.HeroPick)` and `GameSound.PlayHero(id)`. If you show the line as text too, both languages are in `art/sound/README.md`, "The heroes' voices".
- Next for Yusf: the Arabic voices. Until then the English one is heard in both languages.
- It is on top of the sound player (#153), which is on top of the sounds (#146).

## 2026-12-25 — Yusf (@Yusf-afk), how to play (#106)
- Done: `docs/how-to-play.md`, eight short pages in Arabic and English for new players and the testers. Every rule was checked against the engine.
- For Sadok: please add a "How to play" button that shows them. Where to tap to give an order is still missing: Yusf adds it when orders by touch are finished.
- Question for Sadok: a phantom army is seen by the others only after planning ends (sooner only with Draxen's or Veyra's spell), so it can't scare anybody. Should enemies see it, and real moves, earlier? It is left out of the pages for now.
- Question for both: "land" / «أرض» everywhere in the app, instead of "governorate" / «ولاية»? These pages and the store page (#150) already say "land".

## 2026-12-25 — Yusf (@Yusf-afk), the sound player (#106)
- Done: `unity/Assets/UI/Sound/` plays the 44 sounds and 7 music tracks. `GameSound.Play(Sfx.UiTap)`, `GameSound.Music(Track.Planning)`, and two switches, `MusicOn` and `SoundsOn`. It keeps the rules by itself: at most four sounds at once, great moments first, the music changes softly.
- Tested in Unity with no window: rules, music, switches, and all the older tests. Not tried on a phone yet.
- For Sadok: please call it from your screens. The list of calls, with the music for each step, is in `art/sound/README.md`, "How the app plays them". The settings need two buttons, music and sounds.
- It is on top of the sounds (#146): merge that one first.

## 2026-12-25 — Sadok (@sadokkk444), after the split a player plans on the map, over their own lands (#148)
- Done: planning is on the 3D map. The camera comes down on the capital and stays over the player's lands, a small map of their towns goes from one to another, towns and companies of soldiers stand on the lands, and the ground is natural again with the owner's colour only around their lands. How it works: `unity/README.md`, "Planning on the map" and "After the split". The rules, the server and the data format are unchanged.
- Tested in Unity with the recorded match and with bots on the local server, also together with #145, #146 and #147. The speed on a phone is not measured yet.
- Answers for Yusf: yes to the sound player in `Assets/UI/`; yes to the units of each type in a battle's result (next, in its own PR); battle close-ups: the player chooses, by tapping a battle on the map. `MapView.FlyTo(land)` goes down to any land. Sadok wants to see and hear #145, #146 and #147 himself before they are merged.
- Next: the units in a battle's result, then orders by touch on the map, then figures for archers and cavalry (every army is infantry for now).

## 2026-12-25 — Yusf (@Yusf-afk), the game's music and sounds (#106)
- Done: 44 sounds and 7 music tracks in `unity/Assets/Art/Sound/`, about 8 MB. Yusf listened to all of them and said they're all good. `art/sound/README.md` says when each one plays.
- All made from free CC0 packs: allowed in a commercial game and in our public repository. `art/sound/build.py` makes them again.
- Nothing plays them yet. Imported without errors in Yusf's test project, not opened in `unity/` itself nor heard on a phone.
- Question for Sadok: OK if Yusf makes a small sound player in `Assets/UI/` (play a sound by name, change the music, the two switches), and you call it from your screens?
- Next for Yusf: the battle close-up, then battles and round results on the map once the armies are in.

## 2026-12-25 — Yusf (@Yusf-afk), hero pictures and spell symbols (#106)
- Done: a face for each of the 6 heroes and a symbol for each spell, in `unity/Assets/Art/Heroes/` (`<hero>.jpg`, `<hero>-spell.png`, named by hero id, imported as sprites). See them all in `art/heroes/preview.jpg`; how they are made: `art/README.md`.
- For Sadok: they are ready for the hero cards in the waiting room, the hero's corner and the spell button. No screen uses them yet. Imported without errors in Yusf's test project, not opened in `unity/` itself nor on a phone.
- Yusf likes the painted map and agreed to the plan in #106. His lighter version of the old map is dropped: yours is lighter.
- Next for Yusf: music and sounds.

## 2026-12-25 — Sadok (@sadokkk444), a battle's result says how many units of each type fought (#106)
- Done: each side of a battle has `units` (infantry, archers, cavalry, before the losses, without the hero), a neutral garrison included. In the app: `BattleSide.Units` in `Assets/Scripts/Net/Messages.cs`. The format is in its own PR.
- The live server gives them only after Sadok deploys it; until then `Units` is null in the app. The recorded match is a new one and has them, so real battles can be tried with no server.
- Decided by Sadok: battles are played on the map itself, with 3D soldiers, and he makes them (see #147). The player chooses: each of their battles has a mark on the map, a tap goes down to it, Skip works at any time.
- Next: the battles on the map, in their own PR.

## 2026-12-24 — Sadok (@sadokkk444), the match starts on the 3D map: borders, owners' colours, choosing by touch (#143)
- The split and the capital are now played on the map: clear borders for the 30 lands, each owner's colour over their land, the lands you may pick glow, a tap shows a land's name and value, a button confirms. How it works: `unity/README.md`, "On the map" and "The match on the map".
- In your area, Yusf, on Sadok's decision: new `MapView.cs`, `LandMarks.cs`, `Marks.shader` and `Data/borders.png` in `Assets/Map/`, and new player colours (see `docs/decisions.md`).
- All Unity tests pass, a whole start of a match against bots by tapping the map included. Planning is still a list.
- **Tried on the Galaxy A04s** in a match against bots on the live server: it works. From its photos: red looked pink on the snow, the text was small and the panels pale over the clouds; all three are changed since, not tried on the phone again.
- The live server was still on the old Tunisia map; Sadok deployed `main` on 2026-12-24 and it now plays the 30 lands (`docs/hosting.md`).
- Next: armies and orders on the map.

## 2026-12-24 — Sadok (@sadokkk444), the map in the painted style: new trees, sea, ships and mountains (#141)
- Sadok didn't like the trees and the sea, then asked for nicer mountains and more contrast. The aim is `art/map/fantasy/war-map-style.jpg`. Codex made the models in Blender, the sea, the river and the clouds; Claude finished the mountains and put it all in Unity.
- **The camera must not turn any more:** trees, rocks, ships and mountains are detailed models drawn once from the game camera's angle, light included. That is why they can look rich and stay light: the whole map went from 188,000 to 84,000 triangles. How to make them again: `unity/README.md`, "The map", and `art/map/fantasy/3d/README.md` (new folders `props/` and `peaks/`).
- In your area, Yusf, on Sadok's decision: your trees and stones made in code are gone (`PropMesh.cs`, `PropShapes.cs`, `MapBoats.cs`, `Props.shader`); `lands.glb`, `props.json` and the outlines are still yours, unchanged.
- **Tried on the Galaxy A04s:** the light level runs at 52 to 60 frames a second, the high one at 14 to 22; the map picks the light one. All Unity tests pass, the whole match against bots included. Next: the match on the 3D map (outlines, owner colours, taps, armies).

## 2026-12-24 — Sadok (@sadokkk444), the 3D map made lighter for weak phones, and better looking (#141)
- The order changed on Sadok's decision: the lighter, better map comes before the match on the map (the entry below says the opposite). Made with Codex: he did the shaders, colours and helper pictures; Claude did the meshes, the baking, the two levels and the tests.
- Triangles for the whole map: 1,432,000 → 188,000; loading on a PC: 3.7 s → 0.3 s. Two drawing levels, light and high: the map picks one from the phone and steps down when it is slow. How it works: `unity/README.md`, "The map".
- The ground's pictures took 110 MB on Android, because Unity leaves a picture with mipmaps uncompressed when its sides are not powers of two, without a warning. They are 4096 × 2048 there now: 15 MB. A test checks it.
- Fixed from the review of #139: the three desert-looking coasts are green, both swamps have pools, the sea is calm. Also fixed: small holes in the lands where a tap would have missed.
- In your area, Yusf, on Sadok's decision: the map's shaders are no longer copies of yours; `Assets/Settings` has a new `MobileLight_RPAsset`, and `Mobile_RPAsset`'s shadow map is back to 2048; new `art/map/fantasy/3d/map-textures.py`.
- **Tried on a weak phone** (Galaxy A04s, 3.7 GB): the light level runs at 58 to 60 frames a second in all four views, the high one at 11 to 19; the map picks the light one for it. The first try stalled 3 s at the start: Android now starts on the light level, and the second try had no stall. Next: the match on the 3D map (outlines, owner colours, taps, armies).

## 2026-12-24 — Sadok (@sadokkk444), #139, #137 and #140 merged while Yusf is on holiday
- Reviewed and merged #139: the data is clean, and running `build-lands.py` again gives the same map. Then merged #137 (your 7 points are fixed) and #140 (the map in Unity, with the Codex pass) without your second review: Yusf, please look at them when you are back and say if anything should change.
- In your area, on my decision: the Codex pass changed `Assets/Settings` (shadow map 4096, soft shadows). It will probably come down again after a test on a phone.
- To fix on the map: Pearlport, Gullcliff and Baywatch (coast) are painted like deserts, and nothing marks the two swamps, Blackmarsh and Mirefen. Terrain changes the battle rules, so players must see it.
- Smaller points of the review: Icewall's and Ironcrag's label points are on slopes, where armies will stand; the half-width in `river.json` includes 1.5 units under the banks; `requirements.txt` needs Python 3.12, not 3.10; `MapAll.Build` doesn't call `SetupUrp`.
- Next for Sadok: the match on the 3D map (land outlines, owner colours, taps, armies, planning), then a lighter map for phones.

## 2026-12-20 — Sadok (@sadokkk444), Yusf's new map look (#139) moved into Unity (#138)
- Done: the files of #139 (lands, the ground's three pictures, props, river) and its shaders are in `unity/Assets/Map/`, copied from `feature/106-map-look`; the firs, broadleaves and cut stones of his new `MapProps.cs` are in `PropMesh.cs`, his boulders, light, camera and grade in `MapDressing`/`MapSetup`. The pictures match his renders. EditMode tests: 20 passed.
- Fixed again: his new float hashes (`MapNoise.hlsl` `hash31`, `hash21` in Water and River) are whole-number ones here, or the grid of thin lines comes back.
- Then a pass made with Codex on top (boats, sea waves, clouds, cloud shadows, bigger trees, sharper shadows), in the draft PR for Yusf to see; pictures in `art/map/fantasy/3d/unity-renders/`. Heavy: not tried on a phone yet (Game → Map → Build Android Map Preview); building the dressing takes about 4 s on a PC.
- For Yusf: the Codex pass changes `Assets/Settings` (shadow map 4096, soft shadows): OK to keep that? What would you keep or drop? "Set Up Map Scene" no longer copies from `art/`, so it can't bring back the old map before #139 merges.
- Next: Sadok reviews #139 (corrected on 2026-12-24: this line said Yusf); Sadok tries the map on a phone.

## 2026-12-20 — Sadok (@sadokkk444), Yusf's 7 review points on #137
- Lost tap fixed: the answer, capital, pick and redirect buttons are off while offline. If the connection drops after one was sent, the screen sends it again when the server is back. The server keeps the first answer, and its `already-answered` reply is now shown as "Answer sent", not as an error.
- Also fixed: the screens keep inside `Screen.safeArea` (the notch); a blocked target says why in words under the buttons; "Play against bots" no longer leaves its flag on after an error; only the tied players can answer the tie-break (worked out from `View.Ranking`, as `standings()` does); teams need 4 or 6 seats; no rich text in any label, so a name like `<size=99>A` is shown as typed.
- New play mode tests (`DroppedConnectionTests.cs`, no graphics or server needed): a drop right after answering, and the tie-break for a tied and an untied player.
- For Yusf: please look again at #137. The server still accepts teams with 2, 3 or 5 seats; the screens no longer offer them. Next for me: the 3D map's look (#138), before its PR.

## 2026-12-20 — Yusf (@Yusf-afk), a natural-looking 3D map (#106)
- Done: the map was rebuilt to look like real land: mountains carved by simulated rain (`erosion.py`), a broken coast with rock cliffs, a winding river, new ground, cliff, sea and props shaders, and natural trees and stones. New pictures in `art/map/fantasy/3d/unity-test/`.
- For Sadok (#138): please take everything in `art/map/fantasy/3d/` again, with the new `ground-normal.jpg`, `ground-kinds.jpg`, `Ground.shader` and `MapNoise.hlsl` (the READMEs say how).
- The coast now differs from `map-shapes.json` by a few map units: for taps, use the land meshes, not the outlines.
- **Not tested on a phone, and heavy:** about 1.3 million triangles with the trees and rocks. What to do about it is in `unity-test/README.md`.
- Also reviewed #137 (screens): one fix asked for, the tap lost when the connection drops. Next for Yusf: land outlines, tapping, armies on the map, after #138.

## 2026-12-19 — Sadok (@sadokkk444), the 3D map in Unity (#138), with Yusf's permission
- Done: Yusf's map is in `unity/Assets/Map/`, scene `Map.unity`. The trees, rocks, river and sea foam are built when the scene loads (about 1 s), not saved, so the scene is 32 KB. The pictures match Yusf's renders patch by patch. Three EditMode tests: every land is in the model, the meshes can be read, the right land under each label.
- Fixed while moving it: thin bright lines in a grid across the sea (the noise hash rounded differently on two sides of each lattice line; now whole-number arithmetic, also in Cliff and River). His test project was in gamma colour space: here the sun is 2.6 for his 1.4 and the trees' vertex colours are converted.
- For Yusf: your colour grade never ran in your project (your renders have no vignette), so I left it in the scene but off (`Post`); turn it on if you want it. The shaders moved from `unity-test/Map/` to `unity/Assets/Map/Shaders/`.
- Next: show the map behind the screens and test its speed on a phone (about 1.2 million vertices of trees); then the open points in `unity-test/README.md` and the land outline.

## 2026-12-19 — Sadok (@sadokkk444), the 2D screens (#136); #135, #132 and #134 merged
- Merged Yusf's #135 (the 3D map), with his written permission. Merged my #132 (the Unity project) and #134 (the game client) myself while Yusf is away, as we agreed before he left: Yusf, please look at them when you're back and say if anything should change.
- New in `unity/Assets/Screens/`: the screens in UI Toolkit, in Arabic and English (home, waiting room, questions with a number keypad, results, end of the match), plus plain screens for the split, the capital and planning until the 3D map takes those over. Arabic is joined and right to left with Unity 6's Advanced Text Generator; the font is a temporary Noto pair.
- Tests: the texts (both languages, a text for every error code); a picture of every screen of the recorded match in both languages; a whole start of a match against bots on the local server through the screens' buttons, to round 2. All pass, and the 17 edit-mode tests still pass.
- For Yusf: please review the PR. The colours are variables at the top of `Screens.uss` and the font is in `Assets/Screens/Fonts/`: your UI style in `Assets/UI/` can replace both. Project Settings → UI Toolkit → Enable Advanced Text is now on (`ProjectSettings/UIToolkitProjectSettings.asset`). The map steps' screens are temporary: your map and HUD take them over.
- Next for Sadok: bring Yusf's map into `unity/Assets/Map/` (his `unity-test/` scripts), and a small PR to `docs/game-client.md` (Answer takes a double, the settings window, MatchEvent, WinChance can be missing).

## 2026-12-19 — Yusf (@Yusf-afk), the 3D map, handed to Sadok for tonight (#106)
- Done: the 3D map was reworked toward Yusf's map reference: one natural landscape with no land patches or border lines, jagged ranges with green valleys, rocky hills, small dense trees, a golden east, tan cliffs and a river. Renders and the Unity test scripts are in `art/map/fantasy/3d/unity-test/` (its README says how to run them).
- **Permission:** Yusf is asleep and gives Sadok full permission to change Yusf's map files (`art/map/fantasy/3d/`, and `unity/Assets/Map/` once the Unity project is in), to merge this PR, and to carry on the map work.
- Next: move the scripts into `unity/Assets/Map/` after #132 merges. Then the open points in `unity-test/README.md`: crisp white snow mountains, rockier middle ranges, frayed desert edges, dirt paths, and a land outline drawn by Unity.
- Note: with no borders painted, the game must show a land's outline itself (selection, owner).

## 2026-12-18 — Sadok (@sadokkk444), the game client (#133)
- New in `unity/Assets/Scripts/`: `Net/` (the C# message classes, Newtonsoft JSON, the WebSocket) and `Game/` (`GameClient` and its logic `GameSession`): the state, steps, events and methods of `docs/game-client.md`, with hello, ping, reconnect, the server clock, "I'm Done", previews, quick chat and Tivor's index fix.
- `server/scripts/record-match.ts` records a whole match against bots on the real server code (fake clock, one second); `GameClient` plays it back in the editor, so screens can be built with no server (Game → Game Client Settings).
- Tests: 17 edit-mode tests on the recorded match, plus one on demand against the real local server (start of a match against bots and a reconnect): all pass. The Android build still builds.
- For Yusf: please review the PR (after #132). The server address and the recording are set per computer in Game → Game Client Settings, not on a component in a scene, so neither of us changes a shared file. `Answer` takes a `double`, since some number answers have decimals (42.195).
- Next for Sadok: the 2D screens (home, rooms, waiting room, questions, results), on top of `GameClient`.

## 2026-12-18 — Sadok (@sadokkk444), the Unity project (#131)
- Merged #128 (`docs/game-client.md`, approved by Yusf). New `unity/`: Unity 6000.3.30f1, the "Universal 3D" template (URP, `Mobile` quality on Android), Android only: landscape, IL2CPP, ARM64 and ARMv7, API 25 or newer. Packages: Newtonsoft JSON and glTFast. How to open and build it: `unity/README.md`.
- Checked: an Android APK builds from the command line (53 MB with both architectures; about 20 minutes the first time).
- `.gitignore`: the Unity patterns now apply only to `unity/`'s own folders, so a folder named `Build` or `Temp` inside `Assets/` is kept.
- For Yusf: please review the PR. `CLAUDE.md` now gives you `Assets/Settings/` (the URP settings) and the input actions file: say if you'd rather not. The app's name and package id are placeholders until the game's name is chosen.
- Next for Sadok: the connection to the server and the game client, as `docs/game-client.md` says.

## 2026-12-18 — Yusf (@Yusf-afk), the 3D map's look (#106)
- Done: Unity 6000.3.30f1 installed (matches Sadok). The 3D map now follows Yusf's asset sheet: its palette, smooth biome blends, rolling hills, taller rocky coast cliffs (flat land is 0.40 high, was 0.25), smooth snowfields, and a river in a valley from the northern mountains to the south coast.
- New file `art/map/fantasy/3d/river.json`: the river's path, water level and width, so Unity can build the river's water.
- Tested in a throwaway Unity 6.3 project (URP, glTFast): sharp 3D peaks, pine and autumn forests, villages, boulders, rocky cliff walls, sea and river water, and an elevated orthographic camera. Those scripts move into `unity/Assets/Map/` once the Unity project exists.
- Blocked / question for Sadok: waiting for the Unity project on `main` to bring the map in.

## 2026-12-18 — Sadok (@sadokkk444), the game client doc (#127)
- Merged #117, #122–#126, #129 and #130 after reviews; both wrote "Stage 5 done" on #96. Stage 6 is split by layer, Android first.
- New `docs/game-client.md` (#127, PR #128): what the Unity game client gives the screens: the state, which screen to show (`Step`), the events and the methods. It needs Yusf's approval, like `data-format.md`.
- Unity: Sadok has 6000.3.30f1 (Unity 6.3 LTS) with Android Build Support; proposed on #129 that both use it. Git LFS is set up on Sadok's PC.
- Next for Sadok: once #128 is agreed, the Unity project and the connection to the server, with recorded matches so screens can be tested without a server.
- For Yusf: please review #128.

## 2026-12-18 — Yusf (@Yusf-afk), the Stage 6 setup (#96)
- As agreed on #96: the Stage 6 boxes in `docs/roadmap.md` (split by layer, Android first, iPhone after the Android release), the `unity/` folder owners and the Unity rules in `CLAUDE.md`, the Unity rows in `docs/roles.md`.
- Git LFS in `.gitattributes`: every binary in `unity/`, and 3D models (`.glb`, `.fbx`, `.blend`) anywhere, so `art/map/fantasy/3d/lands.glb` moves to LFS. Run `git lfs install` once before pulling.
- Yusf installed Unity Hub and installs the newest Unity 6 LTS it offers, with Android Build Support; he posts the exact version on #96. Sadok, please create the project with that same version.

## 2026-12-18 — Yusf (@Yusf-afk), Stage 6 starts: the map's 3D land tiles
- Both of us wrote "Stage 5 done" on #96. I proposed a split for Stage 6 there (Sadok: Unity project, connection, game client, 2D screens; Yusf: 3D map, planning on the map, battle close-up, models, HUD). Waiting for Sadok's answer.
- `art/map/fantasy/3d/`: `ground.py` builds a relief and a painted ground texture from each land's terrain (mountain ranges, forests of trees, field plots, dunes, beaches and cliffs); `build-lands.py` turns them into `lands.glb` (30 tiles, one object per land id, tops following the relief) and `ground.jpg`, with a preview and a README.
- The build checks itself (areas, no cracks between lands, faces, cliffs). Not opened in Unity yet: Unity isn't installed on Yusf's PC.
- Next: install Unity, agree the split and the project setup with Sadok, then the map scene.

## 2026-12-18 — Yusf (@Yusf-afk), the rebel's two orders on the page (#106)
- A rebel now plans like everyone (online and on one phone): a gift of attack/defence to any player, and a rebel army of up to 5 units in a land they used to own (picked on the map). The bonus row is hidden and the spell button is greyed out ("Rebels cannot do this.").
- Tested live: a rebel gave 2 attack + 1 defence to a bot and raised 2 infantry + 1 archer; the army took the land back and the player returned from the rebels. To get a rebel with a former land I patched the engine on my machine only for the test (not committed).
- #124 now holds only the 2.2 s chat change: "Not done yet" is gone again, since a rebel has orders to change now.
- Next: Stage 5 is done on my side; Stage 6 (Unity) once we both say "done" on #96.

## 2026-12-18 — Yusf (@Yusf-afk), quick chat on the page (#106)
- The 3 quick-chat buttons ("Good luck!", "Ready!", "Let's go!", Arabic and English): in the waiting room with the last messages under them, and in the match at the bottom of the side panel, with each message shown for 4 s under the top bar. The buttons rest 2 s after a send, like the server's limit.
- Fixed: when the server restarted during a match, the page crashed over and over (no seat to draw). It now goes home with "Your seat wasn't found".
- Tested live with two tabs on the local server. On top of #117: merge that first.

## 2026-12-18 — Yusf (@Yusf-afk), Tunisia's map files removed (#106)
- Deleted `data/governorates.json`, `data/map-shapes.json` and `data/build-map-shapes.mjs`: since #119 nothing reads them. `data/check-governorates.mjs` checks the fantasy map only.
- `docs/data-format.md` (3 paths) and `docs/roles.md` now point to `data/fantasy/`. Only the file paths change in the format: Sadok, please approve.
- Next: the quick-chat buttons on the page (on top of #117).

## 2026-12-17 — Yusf (@Yusf-afk), "I'm done" and the bot level on the page (#105)
- The browser page sends `ready` on "I'm done", shows a check ✓ next to every player who is done, and has "Change my orders" (sends `ready: false`). The host of a private room picks the bot level (easy, normal, hard); everyone else sees it.
- Tested with the local server: the level picker, the checks, and planning ending at once when everyone was done. "Change my orders" is not tested live: with one active player, "I'm done" ends planning at once.
- A rebel presses "I'm done" too (Sadok's choice on #116, #120): a rebel may still give a gift or raise a rebel army. The page shows rebels the button; their two orders come in a later PR.
- Closed #9 and #10 (done long ago). The units, buildings and colours art was already in `art/concept/`.

## 2026-12-17 — Sadok (@sadokkk444), the switch to the fantasy map (#106), quick chat, #116
- Reviewed and approved #114. The simulator on the fantasy map (1,000 matches) gave 23 min, no hero or style above 60%, and more captures. No value changes. #115 put the 8 regions and quick chat into the format.
- #119 (this PR): `RegionId`, the server, the simulator and every test use `data/fantasy/`. Tested online with #118: the page draws the server's map. It also ticks Sadok's Stage 5 box, so all of Stage 5 is ticked now.
- #120 (closes #116): Sadok's choice: a rebel presses I'm Done too, because rebels can still gift resources and raise a rebel army. #121: the server side of quick chat.
- For Yusf: Sadok approved and merged #118, with his OK on the terrain-map box. #117 needs one change: no automatic `ready` for rebels. Delete Tunisia's files after #118 and #119 are merged. The quick-chat buttons can go on the page now.

## 2026-12-17 — Yusf (@Yusf-afk), the page on the fantasy map (#106)
- Reviewed (checked the tables against the data) and merged #115; merged #114. The page now draws `data/fantasy/` (30 lands, wide map, no Greater Tunis inset) and plays on it on one phone; checked at phone size (844 × 390).
- Roadmap: ticked the heroes, units and buildings, the map plan and data, and both mockup boxes. Also the terrain map (Yusf: the painted war map and the terrain map count). Left: Sadok's terrain box only.
- For Sadok: merge this PR together with your engine PR (it adds the 8 region names to `i18n.ts`). Tunisia's files (`data/governorates.json`, `data/map-shapes.json`, `data/build-map-shapes.mjs`) go once your PR no longer reads them.

## 2026-12-17 — Yusf (@Yusf-afk), the fantasy map data (#106)
- New `data/fantasy/governorates.json` (30 lands, same format as Tunisia's) and `data/fantasy/map-shapes.json` (outlines traced from the map plan; neighbours share exactly the same border line), built by `data/fantasy/build-fantasy-map.py`.
- `data/check-governorates.mjs` now checks both maps, and their shapes; `npm run check:data` covers the fantasy map. Tunisia is unchanged, so the game and every test still play on Tunisia.
- For Sadok: the simulator can read `data/fantasy/governorates.json` now. Switching the game over needs the 8 new region ids in `RegionId` (a format change) and your tests moved off Tunisia's ids: how do you want to do it?

## 2026-12-17 — Yusf (@Yusf-afk), art merged, terrains reviewed (#110, #112, #113)
- Fixed #110's conflicts (kept every decision and handoff entry) and Sadok's map notes: `eagles-nest`, 2 to 7 neighbours. His mockup notes (one bot level per room, 2 pickers per question, the chat) are listed as known placeholders in `art/README.md`.
- Reviewed, tested (engine 292, server 77) and merged #112 and #113: forest, swamp, snow and +4 for 5 lands.
- Next for Yusf: move the fantasy map from `art/map/fantasy/plan.json` into `data/` and update `data/check-governorates.mjs`. Chat (answered on #110): quick-chat buttons only for now, free text later and only in private rooms. For Sadok: write it into the design and the format.

## 2026-12-17 — Sadok (@sadokkk444), forest, swamp and snow (#111)
- Reviewed and approved #110 (notes: one bot level per room, the chat needs a decision, 2 pickers per split question; the Heartlands gets +4).
- Format PR #112 (needs your approval): the 3 terrains, their numbers in `RulesView`, +4 for a 5-land region. The rules PR on top of it: forest archers +25% defending (added to the fort's), a Watchtower doesn't see into a forest, swamp attacker −15%, snow defender +20%, cavalry stopped by swamp and snow like desert.
- Engine 292 (12 new) and server 77 tests pass; Tunisia plays exactly as before (golden seeds).
- For Yusf: approve #112, then the rules PR. It adds 3 terrain names to your `prototype/ui/src/i18n.ts` (the typecheck needed them): change the words if you like. `data/check-governorates.mjs` needs the new terrains and regions when the fantasy map moves to `data/`.
- Next for Sadok: the simulator check on the fantasy map, once #110 is merged.

## 2026-12-16 — Sadok (@sadokkk444), Yusf's big changes in the docs (#106)
- Sadok accepted all of Yusf's changes on #106. This PR writes them into the design, the decisions log and the roadmap: the fantasy continent and its 3 new terrains, the player's city, levels and shop, the battle close-up, the art style.
- Roadmap: the map plan, the new mockups and Sadok's terrain rules are added to Stage 5; the close-up to Stage 6; a new **Stage 7** for the city, accounts and payments (polish is now 8, release 9).
- Next for Sadok: the terrain rules with tests and their format PR, once Yusf's map data is in. For Yusf: review this PR; Brakka's new look stays on your branch.

## 2026-12-16 — Sadok (@sadokkk444), "I'm Done" and the bot level (#105)
- Your two answers on #99. Format PR #107 (needs your approval): `ready` / `ready-players`, `set-bot-level` and `room.botLevel`. Server PR on top of it.
- Planning ends at once when every connected person is done; bots are always done, a player who is away doesn't hold it up, changing orders takes it back. Rooms start at normal bots; matchmaking is always normal.
- Engine 280 and server 75 tests pass (15 new); no engine change.
- For Yusf: approve #107 (5 choices beyond your answers are listed there), then merge it, then the server PR. The page's "Done" button can then send `ready`, and the waiting room can show a level picker for the host.

## 2026-12-16 — Sadok (@sadokkk444), test that orders stay secret (#103)
- New `server/test/secret-orders.test.ts`: over the sockets, player B gets nothing of player A's orders before the reveal (no order, `orders-checked`, `preview-checked`, `myOrders` or recruits), also when both phones reconnect during planning. A gets their own orders back after a reconnect.
- Tests only, no server change: the server already keeps orders secret. Checked by adding 4 leaks to `game.ts` one at a time: each one makes a test fail. 62 server tests.
- For Yusf: review and merge when you can. #102 (handoff) is still open too: this entry and its entry both go at the top, keep both.

## 2026-12-16 — Yusf
- Done: second version of the Stage 5 art: new mockups (loading, city, waiting room, split, planning, Veyra's reveal, battle close-up, end of match), Brakka's new sheet, and the first plan of the fantasy map (30 lands, 8 regions) in `art/map/fantasy/`. Brakka's new look is in the design and the decisions log.
- Big changes proposed to Sadok in #106: fantasy map, the player's city with levels and a shop, the battle close-up. Nothing is built until we agree.
- Next: Sadok's answers on #106; then the map data in `data/` and the design update.

## 2026-12-15 — Sadok (@sadokkk444), merged #95, #98, #101, #100 and #99
- Merged in the agreed order, keeping both sides where the docs clashed (decisions, handoff, roadmap). `main`: typecheck clean, engine 280 and server 60 tests pass. Closed #97: both of Sadok's Stage 5 boxes are ticked.
- Next for Sadok: one format PR for Yusf's two answers on #99: a `ready` message (planning ends when every player still in the match is ready; bots count as ready; changing orders takes it back), and the bot level picked by the host in the waiting room (matchmaking uses normal). Then the server side.
- For Yusf: the next version of the art with the review notes on #99. The biggest is the 6 heroes in every mockup. Also the terrain map alone, and the Arabic screen (prompt and notes on #99).

## 2026-12-15 — Sadok (@sadokkk444), the server side of the Unity format (#97)
- Server PR on top of #98: `hello`/`welcome` (`old-app` closes an app too old), `ping`/`pong`, `orders-checked` with each order's cost and win chance plus what may be added next (also when planning starts and after a reconnect), `preview`/`preview-checked` (10 a second at most), the view's `ranking`, `pickable` and `greatWarAt`, and Draxen's `redirects` at the reveal.
- The engine works it all out (`planning.ts`), from what the player sees only; `checkOrders` gives the same results as before. The browser page works unchanged.
- Also: the roadmap and #96 now say 6 player colours (in #95); reviewed and approved #99 with notes for the next version of the art.
- Needs Yusf: merge #95, then #98, then this PR (and #100, the bots). The handoff and roadmap lines will need "keep both" when they meet.
- Question for Yusf (#99): should "I'm Done" end planning early once everyone pressed it? That needs a small `ready` message.

## 2026-12-15 — Sadok (@sadokkk444), bot levels (#97)
- Normal and hard bots in the engine; easy is unchanged (golden values the same). `npm run simulate -- --levels easy,normal,hard` draws a level per seat: hard 44%, normal 25%, easy 6–7% over 1,000 matches on s1 and s2. Details in `decisions.md` and `simulation-report.md`. 252 tests.
- Fixed: a Tivor bot read hidden forts when choosing his spell's attack.
- Not yet: the server and the browser page still use easy bots. Picking a level in a room needs a format change (`create-room`, `RoomView`), after #98.
- For Yusf: on one phone, `botOrders(..., level)` and `botAnswer(..., level)` take `'normal'` or `'hard'` if you want a level picker. Who picks the level in a room is open: the host?

## 2026-12-15 — Yusf
- Done: first version of the Stage 5 art in `art/` (#99): the 6 heroes, units in 6 colours, buildings, icons, and 8 landscape mockups. The fixes for the next version are in `art/README.md`.
- Next: the terrain map alone, one screen in Arabic, then redo the mockups on the real Tunisia map with the real numbers.
- For Sadok: review #99; change "4 player colours" to 6 in the roadmap and #96; the planning mockup needs no new server data beyond #98.

## 2026-12-15 — Sadok (@sadokkk444), Unity data format (#97)
- Opened #96 (Stage 5 checklist) and #97 (Sadok's Stage 5 part).
- Format PR for the Unity app (`data-format.md`, "For the Unity app"): `hello`/`welcome` with a protocol number, the map and the rule numbers; the game state written out for C#; `ranking`, `pickable` and `greatWarAt` in the view; planning help (costs, what can be added next, previews, win chances from the player's own view); Draxen's redirect options; `ping`. Only additions: the browser page works unchanged.
- Needs Yusf: review and approve it. Builds on #95 (merge that first). Question: the roadmap says 4 player colours, but a match has up to 6 players.
- Next for Sadok: the server side of #97 once the format is approved, then the better bots.

## 2026-12-15 — Sadok (@sadokkk444), merged #93 and #94, Stage 4 closed (#73)
- Merged #93 (seat taken back first after a dropped connection) and #94 (online playtest notes); `main` is up to date.
- Stage 4 closed: both said "done" on #73 and every box is ticked. Closed #73, #76 and #55 (Stage 2's, still open). The roadmap now says Stage 5, tracked in #96.
- Next for Sadok (Stage 5): better bots (easy, normal, hard), and the server messages and game state the Unity app needs, in `docs/data-format.md` (its own PR, Yusf approves).
- For Yusf: Stage 5 art (heroes, units, buildings, colours, real-terrain map, screen mockups).

## 2026-12-15 — Yusf (@Yusf-afk), online playtest: Stage 4 "done when" met (#73)
- Played online with friends: 4 or more phones on different networks, 3 or more full matches, nothing went wrong, and everyone liked it (`docs/playtests.md`).
- #93 (reconnect fix from Sadok's review of #91) is open: please review and merge it before more online play.
- For Sadok: if you agree, both of us say "done" on #73 and Stage 4 is closed; then the roadmap moves to Stage 5.

## 2026-12-15 — Yusf (@Yusf-afk), the match online (#88) and the page online (#89)
- Approved #86 and #87 (seat kept 30 s, server limits); `server-full` now has its Arabic and English text.
- #88: the page plays the whole match from the server: questions, split picks, capital, planning (orders sent on every change, `orders-checked` shown, server timer), reveal (Draxen's orders and change of one move, Veyra's two governorates), battles animated, round results, `match-over` ranking. Reconnecting mid-match puts you back on the right screen. Online, Draxen's spell is declared in planning.
- Tested on `npm run server` (port 8091): a 1-person + 2-bots match up to round 9, and a 2-person match (English + Arabic) up to round 4, with Veyra's and Draxen's reveals. Not seen yet: the end screen (the war lasts 20 minutes).
- #90: GitHub Pages workflow. **Sadok: Settings → Pages → Source: GitHub Actions**, then the page is at https://sadokkk444.github.io/game/.
- Next: the 4-phone test, 3 full matches.

## 2026-12-15 — Sadok (@sadokkk444), kept seat, server limits, Stage 4 boxes (#76)
- Merged #82, #84 and #85 (room screens, tested against the live server); the live server runs `main` (ff288b4).
- Before a match, a dropped player keeps their seat 30 s; at most 100 rooms and 600 connections, else `server-full`. Format in its own PR, server built on it.
- Ticked Sadok's 3 Stage 4 boxes. Left: Yusf's match screens online, then the 4-phone test (3 full matches).

## 2026-12-15 — Yusf (@Yusf-afk), room screens (#83)
- Reviewed and approved #79, #80, #81 (server, matchmaking, Render); answered on #76: team ids A/B/C, and Veyra opens the reveal step.
- #83: the prototype now opens on a home screen: create a room, join with a code, find a match, or play against bots on this phone. Waiting room with the code, players, hero and team buttons, the host's Start, Leave; matchmaking countdown; "Connecting…" while the free server wakes; every server error in Arabic and English; reconnecting after a reload.
- Tested with two browser tabs against `npm run server` on port 8091 (8080 is blocked by Windows on my PC). Use `?server=ws://localhost:PORT` or `?server=live`.
- For Sadok: before a match starts, a dropped connection frees the seat right away, so a reload or a locked phone kicks you out. The page now rejoins the room once by itself, but keeping the seat for ~30 s on the server would be better.
- Next for Yusf: playing the match itself online (questions, picks, capital, planning, reveal, results from the server).

## 2026-12-15 — Sadok (@sadokkk444), merges, golden values, reveal and teams (#76)
- Merged #79, #80, #81 (server), #78 (600 questions, golden values and simulation report regenerated on it) and #75. Render now deploys `main`.
- Format follow-up (this PR): a Veyra spell opens the reveal step too; team ids `A`/`B`/`C`, error `bad-team`. The server change follows in its own PR, built on this one.
- Not done yet (Yusf's note on #79): a cap on rooms per connection or in total, before strangers find the address.

## 2026-12-15 — Yusf (@Yusf-afk), Stage 4 start, 300 new questions (#73, #74)
- Opened #73 (Stage 4 checklist) and #75 (roadmap: current stage is Stage 4).
- #74: 300 new questions, 50 per theme (30 choice, 10 number, 10 true or false), Arabic and English. `check-questions`: 600 OK, answers 90/90/90/90, true/false 60/60. Every answer's keyword was found on its Wikipedia source page by a script.
- Needs Sadok: the 2 golden-seed tests in `simulate.test.ts` change with the bigger question bank. Please regenerate them on this branch.
- Next for Yusf: the room screens, once we agree on the phone ↔ server messages in `data-format.md`.

## 2026-12-15 — Sadok (@sadokkk444), server: ready for Render (#76)
- Hosting chosen: Render, Frankfurt, free plan to start (decision logged). `render.yaml` and `docs/hosting.md` added; the server now answers `GET /health` and stops cleanly on SIGTERM.
- Builds on #80 (merge order #77, #79, #80, then this).
- Next: Sadok creates the Render account and the Blueprint after the merges, then posts the `wss://` address on #76 for Yusf.

## 2026-12-15 — Sadok (@sadokkk444), server: matchmaking (#76)
- `find-match` works: the oldest public room with a free seat, or a new one; it starts by itself at 4 people or 30 s after the first, with bots in the empty seats and heroes for people who picked none. 36 server tests.
- Builds on #79 (which builds on #77): merge #77, then #79, then this.
- Next: hosting the server on the internet for the 4-phone test.

## 2026-12-15 — Sadok (@sadokkk444), server: rooms and the match online (#76)
- New `server/` package: a Node WebSocket server (`npm run server`, port 8080) that runs the engine. Rooms with a code, heroes, start with bots, the whole match timed by the server, Draxen's reveal step, reconnecting with a token. 26 tests, some over real WebSockets.
- Builds on the data-format PR #77 (merge it first).
- Next: matchmaking (`find-match` is refused for now), then hosting for the 4-phone test.
- Question for Yusf: Veyra's spell only shows its orders when there is a reveal step, i.e. when a Draxen spell was declared. Should every Veyra spell open a reveal step too?

## 2026-12-15 — Sadok (@sadokkk444), Stage 4 starts (#76)
- Merged #70 and #72, and wrote "Stage 3 done" on #71.
- Server type chosen: a small Node server with WebSockets (`decisions.md`).
- The phone ↔ server messages are in `data-format.md` ("Online play"), in their own PR for Yusf to approve before he builds the room screens.
- Next: the server in `server/`: rooms with a code, then the match over the network, then matchmaking with bots, then reconnecting.

## 2026-12-15 — Yusf (@Yusf-afk), Stage 3 sign-off (#71)
- We're happy with how the game plays: keeping Dig in + Spoils, no more defence rules for now (said on #66).
- Ticked the 3 open Stage 3 boxes in `roadmap.md`. Opened #71 for the sign-off.
- Needs Sadok: merge #70, then this PR. Then we both write "Stage 3 done" on #71.
- Next: Stage 4 (online play). Yusf starts the 300 new questions; we agree on the room messages in `data-format.md` before the screens.

## 2026-12-15 — Yusf (@Yusf-afk), UI for the defence rules (#66)
- Approved and merged #69 (data format). On #70's branch: the `spoils` event text (English + Arabic) and a "Defending" section in the Help panel for Dig in and Spoils. Type check, 235 tests and build pass.
- Next: Sadok merges #70; then we decide together how to give defence resources more uses.

## 2026-12-15 — Sadok (@sadokkk444), defence rules (#66)
- Merged #68, closed #62. Added Dig in (+8%) and Spoils of defence to the engine, with tests (235 pass). Data-format change in its own PR, merge it first.
- Simulator, seeds s1 and s2: defensive 9–12% → 11–14%. A braver defensive bot barely helps; putting its bonus into attack instead brings it to 20–28%. Defence resources pile up unspent (about 33 at the end).
- Needs Yusf: the UI's event list must handle the new `spoils` event (English + Arabic), or `npm run typecheck` fails. Then the Help panel text.
- Next: decide together how to give defence more uses.

## 2026-12-14 — Yusf (@Yusf-afk), second playtest (#67)
- Done: second playtest with friends on test D. Rounds feel different, orders and the map are clear, battles are fast enough, everyone wants to play again. Notes in `docs/playtests.md`.
- Opened #66 for Sadok: Dig in (+8% defence) and Spoils of defence (defender gets half the cost of the attacker's lost units), to test in the simulator.
- Next for Sadok: #66. Next for Yusf: add both rules to the "? Help" panel once #66 is merged.
- #62 can be closed: its change was merged in #65.

## 2026-12-14 — Sadok (@sadokkk444), first tuning
- Ran Yusf's tests A to D (1,000 matches, seeds s1 and s2); results on #62. D (Draxen +1, forts 35% / 70%) is best: heroes 20–30%, Draxen 28–30%, defensive 9–12%, 23 min.
- This PR makes D the rule: engine, tests, `design-v0.5.md`, `decisions.md`, `simulation-report.md`. Builds on #64 (merge it first).
- Next: Yusf's playtest with friends on these numbers; defensive play still needs a rule idea.

## 2026-12-14 — Sadok (@sadokkk444), #63 same seed everywhere
- Fixed #63: the bot shuffled with `sort(() => rng() - 0.5)`, which draws a different count of random numbers on different Node versions. Now `shuffled()` (Fisher-Yates, in `rng.ts`) everywhere. Golden-seed tests catch it next time. 216 tests.
- `docs/simulation-report.md` regenerated (the numbers moved a little; same conclusions).
- Next: the tuning tests A to D for #62.

## 2026-12-14 — Sadok (@sadokkk444), stage 3 simulator
- Done: #56 simulator. `npm run simulate -- --matches 1000` (options: `--seed`, `--players 2-6`, `--styles`, `--out`). Bots now have 3 styles: aggressive, balanced, defensive. 213 tests.
- 1,000 matches (4 bots): 23.0 min each, no flags. Draxen wins 38% (fair 25%), Tivor 19%; aggressive bots 37%, defensive 7%. Seats are fair (23 to 27%). Report in `docs/simulation-report.md`.
- Next: friends' playtests (both), then tune: Draxen's +2 per capture and the defensive style are the first suspects.

## 2026-12-14 — Yusf (@Yusf-afk), #59 help, legend and faster battles
- Done, from the first playtest: a help panel (how to give orders + what the map shows), opened by itself on your first planning screen and later with the ? Help button; the planning timer waits while it is open. Battles are about 40% faster (2.3 s instead of 3.5 s) and have a Skip button.
- Next: play again with friends and add a new entry to `docs/playtests.md`.

## 2026-12-14 — Yusf (@Yusf-afk), first playtest notes (#57)
- Done: `docs/playtests.md` with the first 5 matches (Yusf and friends against 3 bots): rounds feel the same, battles take too long, giving orders and the map numbers are confusing, nothing felt unfair, some want to play again.
- Next for Yusf: UI fixes for the confusing parts (how-to for orders, a map legend, faster or skippable battles).
- For Sadok: "rounds feel the same" may need rule changes; let's look at it with the simulator results (#56).

## 2026-12-14 — Yusf (@Yusf-afk), Stage 2 polish
- Done: Sadok's notes from #49 and #52: the war is 20 minutes by default; the English list of names uses an English comma; spell, traitor, pact and rebel-return events have Arabic and English text; headings and bot and default player names follow a language switch; coo-0016 says "in US and UK measures".
- Ticked my 4 Stage 2 boxes in `roadmap.md`.
- Stage 2 test: 5 matches in a row with the 20-minute war against 3 bots, 15 rounds each, the player giving its own orders: no error, no stuck screen (details on #52).
- Next: both say "Stage 2 done"; then Stage 3.

## 2026-12-14 — Sadok (@sadokkk444), stage 2 merges
- Merged #47, #48, #50, #52, #49, #51 in that order. `main`: 200 tests, type check, build, 24 governorates and 300 questions OK.
- Ticked my 7 Stage 2 engine boxes in `roadmap.md` (this PR).
- Left for Stage 2: Yusf's boxes, and 5 matches in a row against 3 bots with the **20-minute** war (the prototype defaults to 10 minutes; the goal says 15 to 25).
- Small UI notes for Yusf are in my review on #52.

## 2026-12-14 — Yusf (@Yusf-afk), issue #45 (questions)
- Done: 240 choice and number questions (40 per theme): 42 Tunisia-focused questions replaced with general ones (8 world-famous ones kept: Carthage, Hannibal, Punic Wars, Ibn Khaldun, El Jem, Tatooine, the capital, couscous), and 140 new. Right answers 45/45/45/45 over the 4 positions.
- 60 true or false questions (10 per theme, 30 true / 30 false) are in a second PR, to merge after #42 and the engine part (#41 in #43).
- Every source page checked on Wikipedia; uncertain facts checked against the article text.
- Next for Yusf: #46, the landscape prototype.

## 2026-12-14 — Yusf (@Yusf-afk), issue #46 (landscape prototype vs bots)
- Done: the browser prototype is now one player against Sadok's easy bots (#50), in landscape: map in the middle, money and troops top left, round, war time and the 40 s planning timer top centre, ranking right, hero portrait and spell button bottom left, the order panel on the right.
- Orders by dragging from your governorate to the target (tap to recruit or build); the move panel shows the win chance. Spells for every hero except Draxen (his needs the reveal step). Battles play on the map: armies march, losses fly up, captured governorates change colour. Governorate values shown on the map. True or false questions have two buttons.
- Friends can still join on the same phone (pass-the-phone) next to the bots.
- Built on #50 (and #48): merge #47, #48, #50, then this.

## 2026-12-14 — Sadok (@sadokkk444), stage 2 (bots)
- Done: #44 easy bots (`botAnswer`, `botPick`, `botCapital`, `botOrders`) and `runMatch`, a headless match with bots in every seat. 200 tests.
- 100 matches with 4 bots: 23.4 game minutes on average, about 18 rounds and 50 captures, no stuck phase. Wins by hero: Korrik 35, Draxen 33, Brakka 19, Veyra 13 (a first hint for stage 3).
- For Yusf: for the 3 bot seats, call `botAnswer` for questions, `botPick` in the split, `botCapital`, and `botOrders` in planning. They are pure and seeded.
- Next: merge #47, #48, then this; stage 3 turns `runMatch` into the 1,000-match simulator.

## 2026-12-14 — Sadok (@sadokkk444), stage 2
- Done: merged #42 (true or false). #43 engine: true or false (8 s), split picks must touch your land, round +2 with no fastest bonus, attack income 1 + values ÷ 2, recruit limit = value, upkeep 1 per 5, unique heroes. 184 tests.
- New: `pickGovernorate` takes the map (5th argument); `pickableGovernorates` lists what a player may pick; `questionMs` gives each question's time; `attackIncome`.
- For Yusf: the UI needs `map` in its `pickGovernorate` call and the `recruit-limit` message (#47) on this branch before merge.
- Next: #44, the bots and the full-match runner.

## 2026-12-14 — Yusf (@Yusf-afk), issue #40 (Stage 2 starts)
- Done: true or false questions in the data format (`kind: 'true-false'`, `answer` 1 or 0, no options) and in `check-questions.mjs`. Roadmap: Stage 1 ticked, current stage set to 2.
- For Sadok: please approve (data format change). The engine part is issue #41: `'true-false'` checked like `'choice'`, 8 s timer.
- Next for Yusf: 300 general-knowledge questions (4-choice, number, true or false), then the landscape prototype screen.

## 2026-12-14 — Sadok (@sadokkk444), stage 1
- Done: merged #19, #20, #21, #22, then #33, #35, #25 (design v0.5) and #31 (governorate values). Conflicts in handoff/decisions fixed by keeping both sides.
- Decided: the rules engine runs on the server only; the Unity app holds no rules (this PR).
- Waiting: #23 needs the 14 new error messages in `prototype/ui/src/i18n.ts` (asked on #23), then I merge it.
- Next: when stage 1 is done, stage 2 engine work (value-based income, recruit limit, upkeep 1 per 5, adjacent split picks, unique heroes, +2 round reward, bots).

## 2026-12-14 (night) — Yusf (@Yusf-afk), issues #24, #34
- Done: `docs/design-v0.5.md`, the full rules from Yusf's answers (#32). It replaces the v0.5 proposal in this PR (#25): duels, walls, morale, growth, alliances and home-ground questions are out; governorate value, adjacent split picks, true or false questions, +2 round reward, landscape, realistic fantasy, real-terrain map are in.
- `docs/roadmap.md` (#34): 8 stages, the next one starts only when the current one is 100% done. We are in stage 1.
- For Sadok: merge order #33 → #35 → #25. Please answer the open point on how Unity runs the TypeScript engine.

## 2026-12-14 — Yusf (@Yusf-afk), issue #32
- Done: Yusf answered every design question (war, questions, phone, graphics, heroes, online). Answers are in `docs/yusf-design-answers.md`; map look examples in `art/map/map-style-examples.html`.
- Big changes: landscape phone, realistic fantasy art (not anime), real-terrain map, questions only for the map split and round resources (no duels, no walls), general knowledge only.
- For Sadok: please read the doc and comment on the PR. It affects #25 (v0.5 proposal). #28 and #29 (Tunisia questions) are closed by Yusf's choice.
- Next: once agreed, update the design doc in one PR.

## 2026-12-14 (evening) — Yusf (@Yusf-afk), issues #24, #26, #27, #30
- Reviewed and approved #23 (4 small points in the review: the main one is that a pact can fail silently if the offerer can't pay at signing).
- #28: data format, optional `governorate` field for questions (needs your approval). #29: 120 home-ground questions, 5 per governorate, built on #28.
- #31 (draft): governorate `value` 1-3 from the 2024 census, for the v0.5 proposal. Merge only if you agree with that part of #25; otherwise close it.
- #25 updated: Monastir is value 3 (599,769 people), and it links #28, #29, #31.
- Next for Yusf: Veyra and the other heroes (#10, character design).
- For Sadok, in order: merge #19 → #20 → #21 → #22 → #23; review #28 then #29; read #25 and answer its open questions.

## 2026-12-14 — Yusf (@Yusf-afk), issue #24
- Done: `docs/design-v0.5-proposal.md`: question duels in battles, capital walls, governorate value (income and recruiting), growth, morale, alliances, home-ground questions, quick and campaign modes. Heroes and spells unchanged. Nothing in code changes.
- Next: wait for Sadok's answer; then data format PR (`value` for governorates, `governorate` for questions) and new issues.
- For Sadok: please read the proposal and answer the open questions at the end. Each part can be accepted or refused on its own. The open PRs (#19 to #23) should still be merged first.

## 2026-12-13 — Sadok (@sadokkk444), issue #6
- Done: spells, pacts and betrayal, rebels, no new pacts in the Great War (`prototype/engine/src/friends.ts`, plugged into `resolveRound`). 176 tests. Draxen: `checkRedirect`; Veyra: `revealedFor` for `PlayerView.revealed`.
- 8 rule choices in `docs/decisions.md`; please check them. Data format additions are in #19.
- Not done: pacts between teams in team mode (with your "team leader" idea).
- Waiting: your reviews of #19, #20, #21 and this PR; merge order #19 → #20 → #21 → this one.

## 2026-12-13 — Yusf (@Yusf-afk), issue #9 (first part)
- Done: browser prototype in `prototype/ui/`, one phone passed between 2 to 6 players, Arabic (right to left) and English: setup, the split with questions, capitals, the round question, planning (moves and attacks with the estimated win chance and the engine's error codes), round results and the final ranking. Map drawn from OpenStreetMap outlines (`data/map-shapes.json`).
- Run it: `npm install`, then `npm run dev`, and open http://localhost:5173.
- Then (same PR, after reviewing and approving #19, #20, #21): the planning screen has recruiting, buildings, phantom armies and the bonus choice; each phone's map uses the engine's `viewFor`; results show the end-of-round events (region completed, upkeep). This branch now includes #21.
- Next: spells and pacts with #6.
- For Sadok: merge #19, #20, #21 in order, then #22.

## 2026-12-13 — Sadok (@sadokkk444), issue #5
- Done: merged #13, #16, #18 and #17. #19 (codes, data format) and #20 (codes, missed picks) wait for review. Economy in `prototype/engine/src/economy.ts` and fog of war in `view.ts` (`viewFor`, `resultViewFor`). 148 tests.
- Rule choices in `docs/decisions.md` (4 lines); please check them.
- `endRound(state, now, map)` now returns `{ state, events }`; `viewFor` and `resultViewFor` take the map (added to #19).
- Next: #6 (spells, pacts and betrayal, rebels, the Great War's no-pacts rule).

## 2026-12-13 — Yusf (@Yusf-afk), issue #8
- Done: first 100 questions in `data/questions/<theme>.json` (6 themes, 70 choice + 30 number), Arabic and English, each with a Wikipedia source. `node data/check-questions.mjs` checks them against the format.
- Right answers are spread over the 4 positions (17/19/20/14).
- Next: Sadok's PRs #13 (data format) and #14 (scaffold) to review, then #9 (prototype screens).
- For Sadok: the engine can pick the round question from `data/questions/*.json`; `answer` is the option index for choice questions.

## 2026-12-13 — Sadok (@sadokkk444), issue #3
- Done: merged #14 and #15. Fixed #13 and #16 after Yusf's reviews. Round flow in `prototype/engine/src/match.ts` (setup, split, capitals, round question, timers) and `round.ts` (`resolveRound`: moves, battles, captures, capitals, heroes, rebels; `endRound`; `standings`). 108 tests.
- Rule choices in `docs/decisions.md` (5 lines); please check them.
- `resolveRound` takes the map as a last argument; I added that to #13.
- Next: #5 (resources, upkeep, buildings, regions), which plugs into `resolveRound` and `endRound`.
- #17 still waits for the margin and Arabic fixes.

## 2026-12-13 — Sadok (@sadokkk444), issue #4
- Done: battles in `prototype/engine/src/battle.ts` with 39 tests: strength formula, type advantage, fort, terrain, Korrik, Brakka, Veyra's passive, traitor, leader bonus, luck, losses, capture, empty governorates, double and crossed attacks, wounded heroes, expected win chance.
- Interpretations of the design are in `docs/decisions.md` (6 lines); please check them.
- Not here: one-round protection and the order of battles go in the round flow (#3); spells go in #6.
- For Yusf: the planning screen can call `assaultWinChance(attacker, target)` for the expected win chance.

## 2026-12-13 — Sadok (@sadokkk444), issues #1 and #2
- Done: merged #11 and #12. PR #13 applies the agreed data format (#1). This PR sets up `prototype/` (#2): npm workspace, engine with a seeded RNG and Vitest, Vite UI placeholder.
- Commands from the repo root: `npm install`, `npm test`, `npm run typecheck`, `npm run dev` (UI), `npm run check:data`.
- Next: engine round flow (#3), once #13 is merged.
- For Yusf: `prototype/ui/src/main.ts` is only a placeholder showing the UI can import the engine; replace it freely in #9.

## 2026-12-13 — Yusf (@Yusf-afk), issue #7 finished
- Done: borders compared with the OpenStreetMap governorate boundaries: our list now matches the map exactly (50 borders). Added Jendouba–Siliana and Siliana–Sidi Bouzid; removed Kairouan–Kasserine and Sfax–Gafsa, which don't touch. Terrain checked on Wikipedia, unchanged.
- Next: issue #8, first 100 questions (PR #17).

## 2026-12-13 — Yusf (@Yusf-afk), issue #7
- Done: `data/governorates.json` with the 24 governorates (Arabic and English names, region, terrain, 50 borders) and `data/check-governorates.mjs`, which checks the file (run `node data/check-governorates.mjs`).
- Borders: 8 governorates checked against French Wikipedia; the other 16 are from memory and still need checking on an official map (list in PR for #7).
- Next: finish checking the borders, then issue #8 (first 100 questions).
- For Sadok: the file follows the governorate format in `docs/data-format.md`; tell us in #1 if the engine needs another field.

## 2026-12-13 — @Yusf-afk
- Done: set up the repo: `CLAUDE.md`, `README.md`, design v0.4 in English, draft data format, decisions log, this file. Opened the first issues for both of us.
- Next: agree together on `docs/data-format.md` and the prototype stack (issues #1 and #2), then each start on our own issues.
- Question for @sadokkk444: please read `CLAUDE.md` and `docs/data-format.md` and comment on issue #1. The repo is public; switch it to private in Settings if you want the design kept private for now.
