# Decisions log

Newest first. One line per decision: date, decision, why. Add a line in the same PR that applies the decision.

| Date | Decision | Why |
| --- | --- | --- |
| 2026-12-13 | Fog of war: phones receive only `PlayerView` and `RoundResultView`; enemy resources are secret; an enemy hero's position is shown only where its army is visible | Found by @Yusf-afk in #13: the full state would reveal every army |
| 2026-12-13 | Other players see every move, real or phantom, as a path and a size; a phantom always shows as 'large'. Only a watchtower or Veyra shows exact units and phantoms | The design says enemies see a phantom as a large army; real moves must look the same or phantoms are given away |
| 2026-12-13 | Battles are public: strengths and losses of armies that fought are shown to everyone | The armies meet on the map at resolution |
| 2026-12-13 | The round's luck seed includes a secret only the server knows | Otherwise players could compute the luck in advance (found by @Yusf-afk in #13) |
| 2026-12-13 | Governorate borders: French Wikipedia governorate pages for now, to be confirmed on an official map; Béja–Le Kef and Ariana–Ben Arous are not neighbours | Wikipedia's "Géographie" sections name each governorate's neighbours |
| 2026-12-13 | Work split: @sadokkk444 owns the rules engine, tests and server; @Yusf-afk owns map data, questions, prototype UI and art | Areas that touch as little as possible, joined by `docs/data-format.md` |
| 2026-12-13 | Game languages are Arabic and English (French dropped) | Chosen by the team |
| 2026-12-13 | v0.4: battles are decided by army strength, not by questions | Players command armies and heroes; questions stay for the split and the round question |
| 2026-12-13 | v0.4: all players give secret orders at the same time, then all orders resolve together | No waiting for turns, room for bluffing, fair over slow connections |
| 2026-12-13 | v0.4: questions used only for the 12-question split and one question per round (correct = +3 resources) | Chosen by the team |
| 2026-12-13 | v0.4: added region bonus, terrain, capitals, phantom armies, army upkeep, pacts and betrayal, rebels, and the "Great War" last 3 minutes | The eight improvements picked from 20 suggestions |
| v0.3 | Unity instead of Flutter, for 3D on Android and iOS | Flutter is built for 2D interfaces |
| v0.3 | Rules prototype in the browser before the Unity app | Online play is the longest and most expensive part; settle the rules first |
| v0.3 | Answer timing decided by the server, not the phone | Fairness and anti-cheat |
