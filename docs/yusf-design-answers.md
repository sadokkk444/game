# Yusf's answers on design, gameplay and the phone look

Date: 2026-12-14. Issue #32.

Yusf felt the earlier work (the v0.5 proposal, the Veyra drawings) didn't match the game he has in mind. So his Claude asked him every design question in Arabic, with suggestions, and wrote down his answers here. This is what Yusf wants. It is not merged into `design-v0.4.md` yet: Sadok should read it, agree or push back, and then we update the design in one PR.

## The answers

### Core of the game

| Question | Yusf's answer |
| --- | --- |
| What does the game feel like? | Strategy war first, like Age of Conquest IV. Questions give an advantage, they don't decide the game. |
| Match length | 15 to 25 minutes. |
| Turns | Everyone plays at the same time: secret orders, then a reveal. |
| Where do questions matter? | Two places only: the **map split at the start**, and **resources each round**. |
| Not wanted | Question duels inside battles, and questions to break capital walls. |

### War

| Question | Yusf's answer |
| --- | --- |
| How is a battle decided? | Strength plus a little luck (about ±10%): troops, unit types, fort, terrain, hero. The game shows the win chance before you attack. |
| Units | 3 types: infantry, archers, cavalry. Each beats one and loses to one. |
| Economy | Rich governorates give more (value 1 to 3 from population, like Age of Conquest). |
| Extra features (all kept) | Fog of war, alliances and betrayal, buildings (fort, depot, watchtower), phantom armies. |
| How to win | Most governorates when the time runs out. The last minutes become a big war. |

### Questions

| Question | Yusf's answer |
| --- | --- |
| Types | 4-choice, number (closest wins), true or false. No picture questions. |
| Topics | **General knowledge only**, not Tunisia-focused. |
| How much a right answer is worth | A little. A small bonus; the questions are for fun more than for the score. |
| Map split | The winner picks a free governorate, but it must touch land they already own (countries grow in one piece). |

### Phone and graphics

| Question | Yusf's answer |
| --- | --- |
| Phone orientation | **Landscape** (two hands). |
| 2D or 3D | 3D. |
| Art style | **Realistic fantasy**, detailed and serious, like big strategy games. Not anime, not cartoon. |
| Map look | **Real terrain**: like a satellite view, green in the north, desert in the south, each player's colour see-through on top. See `art/map/map-style-examples.html` (example 2). |
| Giving orders | Drag with your finger from your governorate to the target, then a small panel asks how many troops. |
| Battles on screen | On the map itself: armies move and clash, numbers fly up, the governorate changes colour. No separate battle scene. |
| Always on screen | Money and troops, the match timer, player ranking, your hero and spell button with uses left. |
| Music | General epic orchestral fantasy music. |

### Heroes and players

| Question | Yusf's answer |
| --- | --- |
| Heroes | One hero per player, with a passive power and a spell used twice per match (as in v0.4). |
| Hero look | Each hero has a clear style you can spot from far away (heavy armoured warrior, slim and attractive scout, mysterious mage...), drawn in the realistic fantasy style. |
| Playing together | Private room with a code for friends, matchmaking against strangers, and bots. No pass-the-phone mode. |

## What this changes

Against `docs/design-v0.4.md`:
- Art style: anime cel-shading becomes realistic fantasy.
- Phone held in landscape (v0.4 didn't fix this).
- Map split: a won pick must touch your land.
- Questions: general knowledge only, with a smaller reward than now.
- Online: matchmaking and bots are wanted, not only private rooms.

Against the v0.5 proposal (PR #25):
- Drop: question duels in battles, and the 3 capital walls.
- Keep: governorate value 1 to 3 (PR #31), battle strength with small luck, alliances.
- Drop or park: home-ground questions about your own governorate, because questions are general knowledge only.

Open points for Yusf and Sadok:
- PR #29 (120 questions about the governorates) is closed: Yusf chose general knowledge only. Its branch is kept in case we add a Tunisia mode later.
- PR #28 (the `governorate` field on questions) is closed too: it was only needed for #29. The data format doesn't change.
- Veyra and the other heroes need new art in the realistic fantasy style.

## Next step

Sadok reads this and comments on the PR. Once we agree, one PR updates `design-v0.4.md` (as v0.5) with these answers, plus a line in `decisions.md` for each change.
