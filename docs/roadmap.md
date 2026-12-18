# Roadmap: building the game in stages

Date: 2026-12-14. Based on Yusf's answers in `docs/yusf-design-answers.md`.

## The one rule

We work on one stage at a time. **Nobody starts stage N+1 until every box of stage N is ticked**, and both Yusf and Sadok have said "done" in the stage's issue. If a box can't be ticked, we fix it or we both agree, in writing in `docs/decisions.md`, to remove it from the stage.

Inside a stage, Yusf and Sadok work in parallel on their own parts (see `CLAUDE.md` for who owns what).

Current stage: **Stage 5**, tracked in #96 (Stage 1 done in #38 and Stage 2 in #55, on 2026-12-14; Stage 3 done in #71 and Stage 4 in #73, on 2026-12-15).

## Stage 1: Lock the design

Goal: one design document that both of us agree on, and no open work left from the old direction.

Sadok:
- [x] Read `docs/yusf-design-answers.md` (PR #33) and agree or push back.
- [x] Merge or close his open PRs (#19, #20, #21, #23), so the engine starts the next stage from a clean `main`.

Yusf:
- [x] Turn PR #25 into `docs/design-v0.5.md`: the full rules with Yusf's answers (no battle duels, no capital walls, adjacent map picks, general questions, landscape, realistic fantasy art).
- [x] Finish or close his open PRs (#22, #31).

Both:
- [x] Decide how the Unity app will run the rules engine (the engine is TypeScript, Unity uses C#). Options: run the engine on the server only and play online only, embed a JavaScript runtime in Unity, or port the engine to C# later. Write the choice in `docs/decisions.md`. **Chosen: the server only** (`decisions.md`, 2026-12-14).
- [x] Every number in v0.5 (costs, timings, bonuses) has a starting value.
- [x] `design-v0.5.md` merged. `CLAUDE.md` points to it instead of v0.4.

Done when: all boxes ticked, and both say "Stage 1 done" in its issue.

## Stage 2: The game works (ugly, in the browser)

Goal: a full match against bots, start to finish, in the browser prototype. No art yet: coloured shapes are fine.

Sadok (engine):
- [x] Map split: the winner of a question picks a free governorate that touches their land. #48
- [x] Round resources: right answers give a small bonus (as set in v0.5). #48 (+2, no fastest bonus)
- [x] Battle: strength plus ±10% luck, and a function that returns the win chance before attacking. `resolveAssault`, `assaultWinChance` (#4)
- [x] Economy from governorate value 1 to 3. #48 (income, recruit limit, upkeep 1 per 5)
- [x] Win: most governorates when time runs out; the big war in the last minutes. `standings`, `isGreatWar`
- [x] Simple bots that play every phase. #50 (`runMatch` plays a full match)
- [x] Every rule has a test. `npm test` and `npm run typecheck` pass. 200 tests on `main`

Yusf (data and UI):
- [x] Data format: add true or false questions (own PR, Sadok approves): #40.
- [x] 300 general-knowledge questions in Arabic and English (4-choice, number, true or false), each with a source. `check-questions` passes. #49, #51
- [x] Prototype in landscape: drag from your governorate to the target, troop panel, win chance shown. #52
- [x] HUD: money and troops, timer, ranking, hero and spell button. #52
- [x] Battles shown on the map (armies move, numbers, colour change). #52

Done when: one person can play a full 15 to 25 minute match against 3 bots in the browser with no crash and no stuck screen, 5 times in a row.

## Stage 3: The game is fun

Goal: the numbers feel right. Still no art.

- [x] Sadok: a simulator that runs 1,000 bot matches and reports match length, who wins and why. `npm run simulate` (#56); report in `docs/simulation-report.md`.
- [x] Both: 5 test matches with friends (pass the laptop is fine here). Write what was boring, unfair or confusing in `docs/playtests.md`. Two playtests: #58 and #68
- [x] Both: change numbers until matches last 15 to 25 minutes and no strategy or hero wins much more than the others. #65, #70 (23 min; highest hero or style about 31%; defensive 11–14%, kept as is, see #66)
- [x] Every number change is in `design-v0.5.md` and `decisions.md`. #65, #70

Done when: friends who played say they want to play again, and the simulator shows no strategy or hero above a 60% win rate.

## Stage 4: Online play (still in the browser)

Goal: friends play from their own phones over the internet.

Sadok (server):
- [x] Firebase or a small Node server: the server runs the engine and decides everything; phones only send orders. (A Node server, #79; live on Render, #81)
- [x] Private rooms with a code, matchmaking with strangers, bots fill empty seats. (#79, #80)
- [x] A player who drops can come back to the match. (#79; the seat is also kept 30 s before the match)

Yusf (screens):
- [x] Home, create room, join with code, find match, waiting room. (#85)
- [x] 300 more questions (600 in total). (#78)

Done when: 4 phones on different networks finish a full match together, 3 times, with nobody stuck.

## Stage 5: Art and look

Goal: the game's final look is decided and drawn, before building it in 3D.

Yusf:
- [x] Concept art for the 6 heroes in realistic fantasy style, each one easy to recognise from far away. (`art/concept/heroes/`: a sheet and a full-body image for each, #99 and #110)
- [x] The 3 unit types, the 3 buildings, and the 6 player colours. (`art/concept/units.jpg` in the 6 colours, `art/concept/buildings.jpg`, #99)
- [x] The real-terrain map: north green, centre steppe, south desert, sea, mountains. Now the fantasy continent (#106). (`art/map/fantasy/war-map-style.jpg`, the painted style, and `fantasy-terrain.png`, the terrain of each land, #110)
- [x] (#106) The fantasy map plan (about 30 lands, neighbours, terrain, values, about 8 regions), a border map, then the new `data/governorates.json` and `data/map-shapes.json`. (The plan #110, the data in `data/fantasy/` #114, the page's map with Sadok's engine switch)
- [x] (#106) Mockups of the loading screen, the city, the war map from above, the waiting room, the end of match and Veyra's reveal screen (Draxen's reveal has no mockup; its rule is unchanged).
- [x] Mockups of every screen in landscape (home, lobby, split, planning, reveal, results). (`art/mockups/`, #110: the home is now the city, the lobby the waiting room)

Sadok:
- [x] Better bots (easy, normal, hard). (#97: `npm run simulate -- --levels easy,normal,hard`; the host picks the level in the waiting room, #105)
- [x] Prepare what the Unity app needs from the server (messages, game state format) in `docs/data-format.md`. (#98 the format, #101 the server sends it)
- [x] (#106) Forest, swamp and snow in the battle rules, with tests (the format change in its own PR); the new regions in the engine; a simulator check of 30 lands. (#112 the format, #113 the rules, #115 the regions in the format, #119 the switch; the simulator check on #114)

Done when: both approve every drawing and mockup, and the art list is complete.

## Stage 6: The real app in Unity (3D)

Goal: the game in Unity, on Android, with the stage 5 art. iPhone comes after the Android release: it needs a Mac and an Apple developer account (agreed on #96).

The work is split by layer (agreed on #96): Sadok writes the logic and the connection, Yusf what the player sees.

- [ ] Both: `docs/game-client.md`, what the game client offers the screens, in its own PR approved by both (#127).
- [ ] Sadok: the Unity project (the Unity 6 LTS version both install, the packages, the Android build), the connection to the server, and the game client; matches against bots (the bots run on the server).
- [ ] Sadok: the 2D screens: home, rooms, waiting room, questions, results (with Yusf's UI style).
- [ ] Yusf: the 3D map with real terrain, armies and battles on the map, planning on the map, the HUD, the UI style, Arabic right to left. (The ground: #126.)
- [ ] Yusf: the battle close-up, with Skip (#106).
- [ ] Yusf: hero 3D models (made or bought, then adjusted).
- [ ] Both: the app runs smoothly on a cheap Android phone.

Done when: a full online match plays in the Unity app on Android, with the same results as the browser version.

## Stage 7: The player's city, levels and shop (#106)

Goal: each player has their own city and a level, saved on the server.

- [ ] Sadok: player accounts; the server saves each profile (level, buildings, earnings, purchases).
- [ ] Sadok: the city bonus in matches, checked with the simulator; the host's on/off switch in friends' rooms; matchmaking by level.
- [ ] Yusf: the city in 3D (pan, zoom, rotate), its buildings and their upgrades, and the menus they open.
- [ ] Both: earnings from matches and daily rewards; purchases with the app stores' payment systems.

Done when: a player plays matches, upgrades their city, buys an upgrade in a store test, and finds it all again on another phone.

## Stage 8: Finish and polish

- [ ] Epic orchestral music and sound effects (licensed or made for us).
- [ ] A tutorial match that teaches the rules step by step.
- [ ] Settings: language, sound, account.
- [ ] 1,000 questions in total, checked twice.

Done when: someone who has never seen the game can learn it from the tutorial alone.

## Stage 9: Test and release

- [ ] Closed test with 20 to 50 players (Google Play internal testing, TestFlight).
- [ ] Fix everything that blocks a match.
- [ ] Store pages in Arabic and English, privacy policy.
- [ ] Release on Google Play, then the App Store.

Done when: the game is live in the stores.
