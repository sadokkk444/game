# Art (Stage 5, #96)

Concept art and screen mockups by Yusf. The images are compressed JPG copies (quality 82); Yusf keeps the full-size PNG files.

**Style:** realistic medieval fantasy, natural colours, not cartoon, no shiny or neon look (`docs/design-v0.5.md`, "Art").

**These are style references, not the final screens.** They show the look and the layout. Numbers, names, emblems and some details in them are placeholders: the rules are in `docs/design-v0.5.md` and `docs/data-format.md`, and the real screens are built from those.

## Concept art (`concept/`)

| File | What |
|---|---|
| `heroes/<hero>.jpg`, `heroes/<hero>-sheet.jpg` | The 6 heroes: Veyra, Korrik, Draxen, Brakka, Tivor, Mirell. Brakka was redrawn (#106) as a Black woman guardian with long braids, bronze and gold armour, a golden spear and a shield of amber light. |
| `units.jpg` | Infantry, archer, cavalry from 3 sides, in the 6 player colours. |
| `buildings.jpg` | Fort level 1, fort level 2, depot, watchtower: a 3/4 view and a top-down map icon each. |
| `icons.jpg` | Map and interface icons. |

## Hero pictures and spell symbols (`heroes/`)

These are the game's real pictures, not references (#106). `heroes/preview.jpg` shows all 12.

| File | What |
|---|---|
| `heroes/source/<hero>.jpg`, `<hero>-spell.jpg` | Yusf's images: the face, and the spell's symbol on black. |
| `heroes/build.py` | Cuts the faces to the same size, clears the black round the symbols and brightens the dark ones. |
| `unity/Assets/Art/Heroes/<hero>.jpg` | The face, 512 x 512, for the hero cards, the corner of the screen and the ranking. |
| `unity/Assets/Art/Heroes/<hero>-spell.png` | The symbol, 256 x 256, clear background, for the spell button. Readable down to about 32 pixels. |

`<hero>` is the hero's id in the game. The symbols: an eye (Veyra), a war banner (Korrik), a chess knight with a turning arrow (Draxen), a shield of light (Brakka), a fist breaking a wall (Tivor), an hourglass (Mirell).

## The store page (`store/`)

| File | What |
|---|---|
| `store/icon.png` | The app's icon for Google Play, 512 x 512 (#106). |
| `store/icon-source.jpg` | Yusf's whole picture, 1254 x 1254. The icon is its part from (150, 0) to (1254, 1104). |
| `store/cover-draft.jpg` | A first cover, 1024 x 500, cut from `mockups/0-loading.jpg`. |

The texts and Google's rules are in `docs/store-page.md`.

## Sounds and music (`sound/`)

The 44 sounds and 7 music tracks of the game are in `unity/Assets/Art/Sound/`. `sound/README.md` says when each one plays, where it comes from and its licence; `sound/build.py` makes them.

## The fantasy map (`map/fantasy/`)

The game moves from Tunisia to an invented continent (#106). This is the first draft of its plan:

| File | What |
|---|---|
| `plan.json` | 30 lands: id, Arabic and English name, terrain, value, region, coast, neighbours; and the 8 regions. |
| `fantasy-terrain.png` | The plan drawn: every land with its name, terrain and value; regions outlined in red. |
| `fantasy-borders.png` | The borders only: the reference image to give an image tool. |
| `war-map-style.jpg` | The painted war map: the style reference for the map. |
| `make_map.py`, `render.py` | The scripts that made the plan (seed 31) and draw it. |

Terrains: 6 coast, 5 plains, 5 mountains, 5 forest, 4 desert, 3 snow, 2 swamp. Every land can reach every other; each has 2 to 7 neighbours (Highmeadow and Greystone have 7). The game's data for this map is in `data/fantasy/` (built by `data/fantasy/build-fantasy-map.py`); the game still plays on Tunisia until the switch.

## Screen mockups (`mockups/`, landscape)

| File | Screen |
|---|---|
| `0-loading.jpg` | Loading screen: Draxen, Brakka and Veyra. "Tap anywhere to begin" comes on top, in the game's own text. |
| `1-city.jpg` | The player's medieval city (#106): buildings open the menus, a big Play button. |
| `2-waiting-room.jpg` | War council hall: room code, invite, free for all or teams, player cards, bot seats with a level, chat, the 6 heroes. |
| `3-split-question.jpg` | A split question (3 of 12) over the map. |
| `4-split-pick.jpg` | Picking a land after a question: only free lands next to the player's glow; the picking order. |
| `5-planning.jpg` | Planning: the drag panel with units and win chance, my orders with each attack's chance, the hero's spell. |
| `6-reveal-veyra.jpg` | Veyra's vision: only her player sees two enemy lands. |
| `7-battle-close-up.jpg` | The battle close-up (#106) with a Skip button. |
| `8-end-of-match.jpg` | Throne hall: winner, final ranking, final map, rewards, match stats, Play again and Back to city. |

### Known placeholders
- Emblems: some banners still show a fleur-de-lis (waiting room, battle, end of match). Each player gets their own emblem (lion, eagle, sun, tree... to be decided).
- The final map in `8-end-of-match.jpg` still has Tunisia's shape; the ranking says "regions" where the game will say lands.
- Resource names and amounts (gold, wood, stone...) and levels wait for the city's rules (#106).
- `2-waiting-room.jpg` shows a level on each bot. The rule (#107) is one bot level for the whole room, picked by the host: one picker for the room.
- `2-waiting-room.jpg` shows a chat; what the chat allows is still to be decided (see #110).
- `4-split-pick.jpg` shows a picking order of 4 players. In the rules each question puts 2 lands in play: the fastest right answer picks first, the runner-up takes the other.
