# Roles: who does what

The game is built by two people, each working with their own Claude:

- **Yusf** ([@Yusf-afk](https://github.com/Yusf-afk)): everything the player **sees and reads**: map data, questions, screens, art and 3D.
- **Sadok** ([@sadokkk444](https://github.com/sadokkk444)): everything that **decides what happens**: the rules engine, tests, balancing and online play.

The two parts meet in one place: [`docs/data-format.md`](data-format.md). Sadok's engine reads Yusf's data and produces the game state that Yusf's screens display. Neither of you changes that file alone.

## Yusf's part

| Area | What it covers | Folder |
| --- | --- | --- |
| Map data | The 30 lands of the fantasy map: Arabic and English names, neighbours, terrain, regions, outlines | `data/fantasy/` |
| Question bank | 100 questions for the prototype, then 600, in Arabic and English, each with a source | `data/questions/` |
| Prototype UI | The browser prototype's 2D map, question screen, planning screen, resolution summary and results | `prototype/ui/` |
| Screens | The prototype's screens; in Unity (Stage 6), the HUD, planning on the map and the UI style (fonts, colours, buttons, Arabic right to left) | `prototype/ui/`, `unity/Assets/Map/`, `unity/Assets/UI/` |
| Heroes | The six hero drawings, then their 3D models, rigs and animations (Veyra first) | `art/heroes/` |
| 3D world | The 3D map of the fantasy continent, unit figurines, buildings, the battle close-up, effects | `art/`, `unity/Assets/Map/`, `unity/Assets/Battle/`, `unity/Assets/Art/` |

## Sadok's part

| Area | What it covers | Folder |
| --- | --- | --- |
| Rules engine | Rounds and phases, battles, resources, upkeep, buildings, regions, capitals, heroes' passives and spells, pacts, rebels, the Great War | `prototype/engine/` |
| Tests | An automated test for every rule | `prototype/engine/` |
| Balancing | A simulator that plays many matches to find a hero, unit or cost that is too strong or too weak | `prototype/engine/` |
| Unity app | The Unity project and Android build, the connection to the server, the game client (`docs/game-client.md`), the 2D screens (home, rooms, questions, results) | `unity/` (see `CLAUDE.md`) |
| Online play | Firebase: private rooms, secret orders kept on the server, server-side timing and battle resolution, reconnection | `server/` |

## Shared work

| Area | How |
| --- | --- |
| Data format | Both agree on [`docs/data-format.md`](data-format.md); any change needs both to approve |
| Design and decisions | Both keep [`docs/design-v0.5.md`](design-v0.5.md) and [`docs/decisions.md`](decisions.md) up to date |
| Test matches | Both organise matches with friends and collect what felt wrong |
| Release | Both: final balancing, then the Android and iOS versions |

## Who reviews what

Every pull request is reviewed by the other person before it is merged.

- **Sadok reviews Yusf's work**: data matches the format, the UI shows the engine's state correctly, and he is the second reader for question translations.
- **Yusf reviews Sadok's work**: the engine follows the design, and the numbers match `docs/design-v0.5.md`.

## Development stages

| Stage | Yusf | Sadok |
| --- | --- | --- |
| 1. Browser prototype | Map data, 100 questions, prototype UI | Rules engine and tests |
| 2. Test matches with friends | Run matches, collect feedback | Tune the numbers, run the simulator |
| 3. 3D style test | Veyra, unit figurines and a few board pieces in Unity on a low-end phone | Set up the Unity project and build it to a phone |
| 4. Question bank | 600 questions in Arabic and English | Second reader for translations |
| 5. Screens in Figma | All screens, planning screen first | Checks every screen has the data it needs |
| 6. Unity app, one phone | Scenes, UI, 3D board | Engine in C#, full match logic |
| 7. Online play | Loading, waiting and reconnection screens | Firebase rooms, secret orders, server resolution |
| 8. Other five heroes and effects | Models, animations, buildings, effects | Hooks the spells' effects to the engine |
| 9. Online tests and release | Store pages and screenshots | Builds, final balancing |

## Current tasks

| Issue | Who |
| --- | --- |
| [#1 Agree on the shared data format](https://github.com/sadokkk444/game/issues/1) | Both |
| [#2 Choose the prototype stack](https://github.com/sadokkk444/game/issues/2) | Both |
| [#3 Engine: round flow and phases](https://github.com/sadokkk444/game/issues/3) | Sadok |
| [#4 Engine: battle resolution](https://github.com/sadokkk444/game/issues/4) | Sadok |
| [#5 Engine: resources, upkeep, buildings and regions](https://github.com/sadokkk444/game/issues/5) | Sadok |
| [#6 Engine: heroes, pacts, rebels and the Great War](https://github.com/sadokkk444/game/issues/6) | Sadok |
| [#7 Data: the 24 governorates](https://github.com/sadokkk444/game/issues/7) | Yusf |
| [#8 Data: first 100 questions](https://github.com/sadokkk444/game/issues/8) | Yusf |
| [#9 UI: browser prototype map and planning screen](https://github.com/sadokkk444/game/issues/9) | Yusf |
| [#10 Art: Veyra design sheet](https://github.com/sadokkk444/game/issues/10) | Yusf |

The full, up-to-date list is in [GitHub Issues](https://github.com/sadokkk444/game/issues).
