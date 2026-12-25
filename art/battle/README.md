# The battle close-up (#106)

Following `art/mockups/7-battle-close-up.jpg`. See six moments of it in `preview.jpg`, one in Arabic on a long phone in `preview-arabic.jpg`, and all of it in `film.webp`. In Unity: `unity/Assets/Battle/`, scene `Battle.unity`.

## How it works
- **The place is a painting**, thrown onto a simple ground and a far wall from the point it was painted from (`Field.shader`), so the camera can come down and move forward in it. Six triangles.
- **Everything that moves** (soldiers, banners, arrows, dust, shadows) is one mesh with one picture, `soldiers.png`, drawn from far to near. The blue in it becomes the player's colour (`Figures.shader`).
- **The fight** (`BattleFight.cs`) lasts 6 seconds: the lines march and the archers shoot, they meet at 2.2 s, one side gives way at 4.1 s. It follows only from the two sides, the winner, a seed and the time.
- **For the screens:** `BattleStage.Show(play)` starts it, `Skip()` ends it, `Done` says it's over. `BattlePlay` holds the two sides (name, strength, colour, units by type, the part that falls), who wins, the language, and whether the near side is the player's own.
- **The interface** (`BattleHud.cs`, `Hud/`) is a UI Toolkit document with its own panel over the screens: names, strengths, Skip, and a bar that gets shorter as the men fall. `hud.py` cuts its pictures out of the mockup. The fonts are the screens' fonts, for now.
- **The sounds:** `BattleStage.Sound` says which sound of `art/sound/README.md` to play and when (`march`, `battle`, `battle-won` or `battle-lost`). Nothing plays them yet.
- **Game > Battle > Set Up Battle Scene** remakes the scene, **Take Pictures** saves six moments in `Logs/Battle/`.

## The battlefield
`battlefield.webp`, made by Yusf from the mockup without people. In Unity it is `Data/battlefield.jpg`, 2048 x 1024. Later one for each kind of land: a 16:9 painting from the same camera, with the horizon at 12% from the top.

## The soldiers
Yusf made them on a green background: `infantry.webp`, `archer.webp`, `cavalry.webp`. `greenscreen.py` cuts them out and `soldiers.py` puts them on one sheet of 2048 x 1024, blue, with `soldiers.json` beside it.
- Each kind is drawn twice: going right, seen from behind (`far`), and going left, seen from the front (`near`). Nobody is mirrored, except the far fallen horse.
- Poses: two steps for all; a thrust and a fallen one for infantry and cavalry; aiming and just after the shot for the archers.
- Put together from the other pictures: the second steps on foot, and the far archer after the shot.

## Temporary, to replace
- The banner, cut by `soldiers.py` from `art/concept/units.jpg`. All players have the same emblem.

## Not done yet
- Showing real battles: the way in from the map and back. A `Battle` of the round's results gives the strengths and the losses, but not how many units of each type fought: `BattlePlay` needs them.
- A sound player.
- Not tried on a phone.
