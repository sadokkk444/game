# Decisions log

Newest first. One line per decision: date, decision, why. Add a line in the same PR that applies the decision.

| Date | Decision | Why |
| --- | --- | --- |
| 2026-12-13 | Recruits, buildings and phantom armies are paid and placed after the battles, in each player's order; an order in a governorate lost this round, or no longer affordable, is skipped and costs nothing. New buildings work from next round | Orders resolve together; a player should not pay for what the battles took away |
| 2026-12-13 | End of round, in order: income (+2/+2, doubled in the Great War), then depots, complete regions and Mirell's +1 to the player's chosen resource; recruits become ready; upkeep; control points. Rebels get income too | One fixed order; the design says rebels keep earning resources |
| 2026-12-13 | Upkeep counts all of a player's units; if they cannot pay, the cheapest units go first, from their largest stack of that type (map order on a tie) | "The cheapest units are removed first" needs a place to take them from; the largest stack hurts the front line least |
| 2026-12-13 | A watchtower shows neighbouring governorates' units and buildings, but not their recruits. At the reveal, visibility is the player's view at the start of the round | Recruits are not on the map yet; orders were given in the start-of-round state |
| 2026-12-13 | The engine returns codes (`MoveError`), never text; the UI turns each code into Arabic and English | All player-facing text lives in the UI in both languages (asked by @Yusf-afk in #18) |
| 2026-12-13 | At the reveal, other players' bonus orders are never shown, and their recruit and build orders only in visible governorates | Otherwise the reveal gives away the secret bonus choice and hidden armies and buildings (found by @Yusf-afk in #13) |
| 2026-12-13 | Split: with only one correct answer the winner takes both governorates; if nobody is right, a new question is asked for the same turn | The design names a runner-up but not what happens without one |
| 2026-12-13 | Timers not given in the design (starting values): 10 s to pick a governorate in the split, 20 s for the capital choice, 10 s reveal step only when a Draxen spell was declared. A missed pick takes the first free governorate (map order) bordering the player's land, or the first free one; a missed capital is the player's governorate with the most own neighbours (changed after @Yusf-afk's review of #18) | The phases need an end, and a fixed default keeps them deterministic |
| 2026-12-13 | Cavalry 2-governorate move: the army is only cavalry (the hero may come), the middle governorate is the player's own, and none of the 3 governorates is mountains or desert | Turns "moves 2 governorates" and the terrain limits into one checkable rule |
| 2026-12-13 | The leader is the player with strictly the most governorates at the start of the round; on a tie there is no leader | The +10% bonus needs a single target |
| 2026-12-13 | Round resolution order: new capitals, departures, moves into own governorates (they defend there; over 10 units the move is cancelled), crossed attacks, then attacks per governorate (a player's armies merged, at most 10 units; attackers in player id order), then wounded heroes and rebels | All orders resolve together, so the engine needs one fixed order; agreed with @Yusf-afk in #16 for the attacker order and merging |
| 2026-12-13 | Battles: the winner always keeps at least one unit | Rounding the winner's losses left it with 0 units in most close fights (found by @Yusf-afk in #16), so captures were empty and a won defence left the governorate open |
| 2026-12-13 | Battles, type advantage in mixed armies: each unit gets +50% times the share of the enemy army made of the type it beats | The design gives +50% "against the type it beats" but armies are mixed; this keeps the bonus smooth |
| 2026-12-13 | Battles, equal strength: the defender wins (in a fight outside a governorate, the second army) | Strength is a real number, so ties are rare; the defender needs one rule |
| 2026-12-13 | Battles, the winner's losses are rounded to whole units and spread over the unit types in proportion to their numbers | "In proportion to the loser's strength" needs whole units |
| 2026-12-13 | Battles, the hero counts as one infantry everywhere, including for type advantage | One rule for the hero instead of special cases |
| 2026-12-13 | Battles outside a governorate (crossed attacks, attackers fighting each other) use no fort and no terrain; Korrik's +20% applies there | The armies meet on the way, not in the governorate; both are attacking |
| 2026-12-13 | Double attack with 3 or more attackers: they fight one after another in the order the round flow gives | The design only describes two attackers |
| 2026-12-13 | Fog of war: phones receive only `PlayerView` and `RoundResultView`; enemy resources are secret; an enemy hero's position is shown only where its army is visible | Found by @Yusf-afk in #13: the full state would reveal every army |
| 2026-12-13 | Other players see every move, real or phantom, as a path and a size; a phantom always shows as 'large'. Only a watchtower or Veyra shows exact units and phantoms | The design says enemies see a phantom as a large army; real moves must look the same or phantoms are given away |
| 2026-12-13 | Battles are public: strengths and losses of armies that fought are shown to everyone | The armies meet on the map at resolution |
| 2026-12-13 | The round's luck seed includes a secret only the server knows | Otherwise players could compute the luck in advance (found by @Yusf-afk in #13) |
| 2026-12-13 | Prototype stack: TypeScript in one npm workspace; `prototype/engine` (pure functions, Vitest tests) and `prototype/ui` (Vite) as separate packages; the UI imports only the engine's public API | The same engine code can run in Firebase Cloud Functions later; agreed in #2 |
| 2026-12-13 | Governorate borders: taken from the OpenStreetMap governorate boundaries (admin level 4): two governorates are neighbours when they share a boundary line. 50 borders; the shortest are Jendouba–Siliana (7 km) and Ben Arous–Manouba (10 km). Not neighbours: Kairouan–Kasserine, Sfax–Gafsa, Béja–Le Kef, Ariana–Ben Arous. Terrain checked on each governorate's Wikipedia page | OpenStreetMap is a real map, measured, unlike Wikipedia texts that sometimes disagree |
| 2026-12-13 | Work split: @sadokkk444 owns the rules engine, tests and server; @Yusf-afk owns map data, questions, prototype UI and art | Areas that touch as little as possible, joined by `docs/data-format.md` |
| 2026-12-13 | Game languages are Arabic and English (French dropped) | Chosen by the team |
| 2026-12-13 | v0.4: battles are decided by army strength, not by questions | Players command armies and heroes; questions stay for the split and the round question |
| 2026-12-13 | v0.4: all players give secret orders at the same time, then all orders resolve together | No waiting for turns, room for bluffing, fair over slow connections |
| 2026-12-13 | v0.4: questions used only for the 12-question split and one question per round (correct = +3 resources) | Chosen by the team |
| 2026-12-13 | v0.4: added region bonus, terrain, capitals, phantom armies, army upkeep, pacts and betrayal, rebels, and the "Great War" last 3 minutes | The eight improvements picked from 20 suggestions |
| v0.3 | Unity instead of Flutter, for 3D on Android and iOS | Flutter is built for 2D interfaces |
| v0.3 | Rules prototype in the browser before the Unity app | Online play is the longest and most expensive part; settle the rules first |
| v0.3 | Answer timing decided by the server, not the phone | Fairness and anti-cheat |
