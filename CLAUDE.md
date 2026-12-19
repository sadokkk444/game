# CLAUDE.md

Instructions for every Claude session working in this repository. Two people build this game, each with their own Claude. The Claudes never talk to each other directly: they share information only through this repo (these docs, issues and pull requests).

## The project

A mobile strategy and quiz game for 2 to 6 friends on a 3D map of Tunisia's 24 governorates, played with the phone in landscape. Players win governorates with questions, then command armies and heroes with secret, simultaneous orders. Languages: Arabic and English.

- Full design: `docs/design-v0.5.md` (source of truth for the rules; `docs/design-v0.4.md` is the previous version).
- Shared data format: `docs/data-format.md`.
- Decisions log: `docs/decisions.md`.
- Session notes between the two teams: `docs/handoff.md`.
- Who does what: `docs/roles.md`.

## Who owns what

| Area | Owner |
| --- | --- |
| Rules engine (`prototype/engine/`), tests, balancing simulator, server and online play (`server/`) | Sadok (@sadokkk444) |
| Map data and question bank (`data/`), prototype UI (`prototype/ui/`), art and 3D (`art/`), screens | Yusf (@Yusf-afk) |
| Unity app (`unity/`, Stage 6): the project setup (`ProjectSettings/`, `Packages/`, the build script in `Assets/Scripts/Build/`), the connection and game client (`Assets/Scripts/Net/`, `Assets/Scripts/Game/`), the 2D screens (`Assets/Screens/` and their scenes) | Sadok (@sadokkk444) |
| Unity app (`unity/`, Stage 6): the 3D map, planning on the map and the HUD (`Assets/Map/`), the battle close-up (`Assets/Battle/`), models and textures (`Assets/Art/`), the UI style: fonts, colours, buttons, Arabic text (`Assets/UI/`), the render settings (`Assets/Settings/`), the touch input actions (`Assets/InputSystem_Actions.inputactions`), and their scenes | Yusf (@Yusf-afk) |
| `docs/`, `CLAUDE.md`, the data format, the game client doc (`docs/game-client.md`) | Both |

Do not change files in the other person's area. If you need something there, open an issue labelled with their `owner:` label and explain what you need and why.

### The Unity app (Stage 6)

- Each scene and each prefab has one owner, from the table above: Unity scenes and prefabs merge badly in git, so never edit the other person's.
- Screens talk to the game only through the game client, as `docs/game-client.md` describes. A change to that doc follows the same rule as the data format: its own PR, approved by the other person.
- Both use the exact Unity version in `unity/ProjectSettings/ProjectVersion.txt`. Changing it is its own PR.
- Unity saves its files as text (Force Text) with visible `.meta` files; commit every `.meta` file with its asset.
- Images, models, sounds and fonts in `unity/` go to Git LFS (see `.gitattributes`), and so do 3D models anywhere in the repo.

## Start of every session

1. `git pull` on `main`.
2. Read `docs/handoff.md` (latest entries at the top), and check the current stage in `docs/roadmap.md`. Only work on tasks of the current stage: the next stage starts only when every box of this one is ticked and both people said "done".
3. Check the open issues assigned to the person you work with: `gh issue list --assignee @me`.
4. Ask which issue to work on if it isn't clear.

## While working

- Never commit to `main` directly. One branch per issue: `feature/<issue-number>-<short-name>`, for example `feature/4-battle-formula`.
- Open a pull request that says `Closes #<issue-number>`, explains what changed and why, and lists anything the other side must know.
- The other person reviews and merges. Review each other's PRs against `docs/design-v0.5.md` and `docs/data-format.md`.
- Every rule in the engine gets an automated test.
- Every player-facing text exists in both Arabic and English. Arabic is shown right to left.
- Numbers in the design (costs, percentages, timings) are starting values. When one changes, update `docs/design-v0.5.md` and add a line to `docs/decisions.md` in the same PR.

## Changing the shared data format

`docs/data-format.md` is the contract between the engine and the UI and data. A change to it needs its own PR, and the other person must approve it before merge.

## End of every session

Add an entry at the top of `docs/handoff.md`: date, who, what was done, what's next, anything blocked or any question for the other side. Keep it to 3 to 6 lines. Commit it with the work.
