# The battle close-up (#106)

First version, 2026-12-25, following `art/mockups/7-battle-close-up.jpg`. See six moments of it in `preview.jpg`, and all of it in `film.webp`. In Unity: `unity/Assets/Battle/`, scene `Battle.unity`.

## How it works
- **The place is a painting**, thrown onto a simple ground and a far wall from the point it was painted from (`Field.shader`), so the camera can come down and move forward in it. Six triangles.
- **Everything that moves** (soldiers, banners, arrows, dust, shadows) is one mesh with one picture, `soldiers.png`, drawn from far to near. The blue in it becomes the player's colour (`Figures.shader`).
- **The fight** (`BattleFight.cs`) lasts 6 seconds: the lines march and the archers shoot, they meet at 2.2 s, one side gives way at 4.1 s. It follows only from the two sides, the winner, a seed and the time.
- **For the screens:** `BattleStage.Show(play)` starts it, `Skip()` ends it, `Done` says it's over. `BattlePlay` holds the two sides: colour, units by type, the part that falls, and who wins.
- **Game > Battle > Set Up Battle Scene** remakes the scene, **Take Pictures** saves six moments in `Logs/Battle/`.

## The battlefield
`battlefield.webp`, made by Yusf from the mockup without people. In Unity it is `Data/battlefield.jpg`, 2048 x 1024. Later one for each kind of land: a 16:9 painting from the same camera, with the horizon at 12% from the top.

## The soldiers
Yusf made them on a green background: `infantry.webp`, `archer.webp`, `cavalry.webp`. `greenscreen.py` cuts them out and `soldiers.py` puts them on one sheet of 2048 x 1024, blue, with `soldiers.json` beside it.
- Each kind is drawn twice: going right, seen from behind (`far`), and going left, seen from the front (`near`). Nobody is mirrored, except the far fallen horse.
- Poses: two steps for all; a thrust and a fallen one for infantry and cavalry; aiming and just after the shot for the archers.
- Put together from the other pictures: the second steps on foot, and the far archer after the shot.

## Temporary, to replace
- The banner, cut by `soldiers.py` from `art/concept/units.jpg`.

## Not done yet
- The names, the strengths, the bar and the Skip button.
- The way in from the map and back, and the sounds.
- Not tried on a phone.
