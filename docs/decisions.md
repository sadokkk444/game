# Decisions log

Newest first. One line per decision: date, decision, why. Add a line in the same PR that applies the decision.

| Date | Decision | Why |
| --- | --- | --- |
| 2026-12-13 | Prototype stack: TypeScript in one npm workspace; `prototype/engine` (pure functions, Vitest tests) and `prototype/ui` (Vite) as separate packages; the UI imports only the engine's public API | The same engine code can run in Firebase Cloud Functions later; agreed in #2 |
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
