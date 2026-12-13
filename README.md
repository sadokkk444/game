# Game (working title)

A mobile strategy and quiz game for 2 to 6 friends, played on a 3D map of Tunisia's 24 governorates. Win governorates with quick answers, then command your army and hero with secret orders that resolve at the same time as everyone else's. Arabic and English.

**Status:** design v0.4, starting the browser prototype of the rules.

## Docs

- [Game design v0.4](docs/design-v0.4.md)
- [Roles: who does what](docs/roles.md)
- [Shared data format](docs/data-format.md) (draft)
- [Decisions log](docs/decisions.md)
- [Handoff notes](docs/handoff.md)

## How we work

Two people, each with Claude Code. Work is tracked in GitHub Issues, one branch and one pull request per issue, and the other person reviews before merge. The rules for every Claude session are in [CLAUDE.md](CLAUDE.md).

## Layout

| Folder | What | Owner |
| --- | --- | --- |
| `docs/` | Design, data format, decisions, handoff | Both |
| `data/` | Governorates, neighbours, terrain, questions | @Yusf-afk |
| `prototype/engine/` | Rules engine and its tests | @sadokkk444 |
| `prototype/ui/` | Browser prototype UI | @Yusf-afk |
| `art/` | Hero drawings and 3D models | @Yusf-afk |
| `server/` | Online play (later) | @sadokkk444 |
