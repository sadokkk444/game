# Full Game Design — Version 0.5

2026-12-14, from Yusf's answers (`docs/yusf-design-answers.md`, issue #32). Replaces `docs/design-v0.4.md` once Sadok approves.

## Changes since version 0.4

v0.5 keeps the v0.4 game (secret simultaneous orders, armies and heroes, questions only for the split and the round) and adds what Yusf decided in the design interview. It also drops the v0.5 proposal parts that Yusf did not pick (question duels in battles, capital walls, morale, growth, alliances, home-ground questions).

| Topic | v0.5 decision |
| --- | --- |
| Feel | Strategy war first, in the spirit of Age of Conquest IV. Questions give an advantage, they never decide a battle |
| Split | A won pick must touch land you already own |
| Round question | Smaller reward: +2 resources, no bonus for the fastest |
| Question formats | 4-choice, number, and **true or false** (new) |
| Question topics | General knowledge, not Tunisia-focused |
| Economy | Rich governorates give more: each has a value 1 to 3 that sets income and recruiting |
| Players | Private rooms, matchmaking with strangers, and bots. No pass-the-phone mode in the app |
| Phone | Landscape |
| Art style | Realistic fantasy in 3D (replaces anime cel-shading) |
| Map look | Real terrain, like a satellite view (replaces the raised board). Player colours lie see-through on top while the lands are chosen; afterwards the ground is natural again, and the colour stays around a player's lands and on their soldiers (#148) |
| Music | Epic orchestral fantasy |
| Unchanged | 24 governorates, 20-minute war, 3 unit types, battles by strength with ±10% luck, fog of war, phantom armies, buildings, pacts and betrayal, rebels, the Great War, 6 heroes with passive and spell, Arabic and English, Unity |
| **Map (#106)** | **A fantasy continent of about 30 lands** with invented names, instead of Tunisia (the prototype). Three new terrains: forest, swamp and snow. A real world map may come later |
| **City and levels (#106)** | Each player has **their own medieval city**, upgraded with earnings or money, giving a medium bonus in matches. Matchmaking by level |
| **Battle close-up (#106)** | The camera flies down to each battle for a few seconds, with Skip |
| Not taken | Question duels in battles, capital walls, morale, value growth and war damage, alliances, home-ground questions, campaign mode |

## Concept

A mobile strategy and quiz game: you win your first governorates by answering questions, then lead your army and hero to conquer your neighbours on a 3D map of a fantasy continent. The war is the main game; knowledge gives you a head start and a small edge each round. The name, rules and characters are the game's own: we take ideas for mechanics from other games, never their names, art or maps.

| Item | First version |
| --- | --- |
| Phones | Android and iOS, held in landscape |
| Languages | Arabic and English |
| Players | 2 to 6 |
| Play | Private room with friends, matchmaking with strangers, or against bots; empty seats are filled by bots |
| Mode | Solo or teams |
| Map | A fantasy continent of 30 lands in 8 regions, in 3D (#106). The prototype used Tunisia's 24 governorates |
| Heroes | 6, one per player, in 3D |
| Match length | About 4 minutes of split, then 20 minutes of war (15 to 25 minutes in all) |
| Rounds | About 15 rounds of about 80 seconds each |
| Victory | Most governorates when the time runs out |

## Match flow

```mermaid
flowchart RL
    room["Room<br/>mode and hero"] --> split["Split<br/>12 questions, 2 governorates each"]
    split --> capital["Capital<br/>secret choice"]
    capital -- "20-minute timer starts" --> question["Round question<br/>15 s, correct = +2"]
    question --> plan["Secret planning<br/>40 s, everyone at once"]
    plan --> resolve["Resolution<br/>all battles together"]
    resolve --> endround["End of round<br/>income and upkeep"]
    endround -- "time left: new round" --> question
    endround -- "20 minutes over" --> results["Results<br/>most governorates"]
```

### Room and setup

A player creates a private room and friends join with a code, or the player asks for a match and the server finds other players. Empty seats are filled by bots, at one of three levels: easy, normal or hard (what each does is in `decisions.md`). The host picks the level in the waiting room, for every bot in the room; it starts at normal, and matchmaking always uses normal. Playing against bots is a private room with nobody else in it. Each player picks the mode (solo or teams), then their hero. Two players cannot pick the same hero.

### Quick chat (#106)

Players talk with three quick-chat buttons, in the waiting room and during the match: "Good luck!", "Ready!" and "Let's go!" (in Arabic and English). There's no free text for now, so nobody can write insults to strangers. Free text may come later, and only in private rooms.

### Governorate split

- 12 questions, each putting 2 governorates in play. The winner picks a free governorate first, the runner-up takes the next. With only one correct answer, the winner takes both.
- **New in v0.5: a pick must touch land you already own.** Your first pick can be any free governorate. After that, you must pick a free governorate that shares a border with one of yours. If none of your neighbours is free, you can pick any free governorate.
- This makes countries grow in one piece, so borders and regions matter from the start.
- The split gives out 24 lands (12 questions × 2), so **6 of the 30 lands stay neutral** with their 2 infantry, for anyone to take in the war. The simulator shows this gives more captures and fewer runaway leaders (#106).
- After the split, every governorate starts with 2 infantry. The war timer is not running yet.

### Capital choice

After the split, each player secretly picks one of their governorates as capital, then all capitals are revealed together. In team mode, each team has one capital.

### The round (about 80 seconds)

| Phase | Duration | What happens |
| --- | --- | --- |
| 1. Round question | 15 s | One question for everyone. A correct answer gives +2 resources; normal income reaches everyone |
| 2. Secret planning | 40 s | Recruit, move armies, place your hero, attack, build, pacts, spells |
| 3. Resolution | about 20 s | All orders are revealed; armies move on the map and all battles resolve together |
| 4. End of round | instant | Income, upkeep, region bonuses |

A player who has finished planning presses **I'm Done**. When every connected player has pressed it, planning ends at once instead of waiting for the 40 s. Bots are always done, and a player who is away doesn't hold the others up. Until planning ends a player may still change their orders; changing them takes back their "I'm Done". Every player sees who is done (a check next to their name in the ranking). A rebel is not done by themselves: they may still give resources or raise a rebel army, so they press I'm Done too (#116).

A player who has not sent orders when planning ends keeps their armies in place, defending. The same happens to a player who disconnects, until they come back.

## Army and battles

A battle is decided by the strength of the two armies, never by a question: number and type of units, fort, terrain and hero, with a small amount of luck. Before confirming any attack, the game shows the expected win chance (for example 65%).

### Unit types

| Unit | Cost (attack resource) | Strong against | Weak against | Feature |
| --- | --- | --- | --- | --- |
| Infantry | 1 | Cavalry | Archers | Cheap, good for defence |
| Archers | 2 | Infantry | Cavalry | +50% when defending behind a fort |
| Cavalry | 3 | Archers | Infantry | Moves 2 governorates per round |

- Base strength: infantry = 1, archers = 1.5, cavalry = 2.
- A unit against the type it beats: +50% (in mixed armies, see `decisions.md`).
- Maximum 10 units in one governorate.
- **New in v0.5:** a governorate can recruit at most **its value** in units per round (see "Governorate value"). Korrik's free recruitment ignores this limit.
- New units are ready the next round.

### Resolving a battle

**Strength** = sum of (units × type factor) × (1 + fort bonus + terrain + hero + dig in) × luck between 0.9 and 1.1.

- Fort bonus for the defender: level 1 = +35%, level 2 = +70%.
- **Dig in:** if no units left a governorate and it did not attack in the previous round, and its owner held it for that whole round, its defenders get **+8%** this round. Units arriving and recruits do not break it. Players see it on the governorates they can see.
- The stronger side wins. The winner loses units in proportion to the loser's strength over its own, but always keeps at least one unit; the loser loses its army in that governorate.
- If the attacker wins, the governorate passes to them and the fort is destroyed; other buildings stay.
- A governorate that just changed owner cannot be attacked in the next round.
- **Spoils of defence:** when a defender wins a battle in their own governorate, they gain **attack equal to half (rounded down) of the attack cost of the units the attacker lost** in that battle. Example: the attacker loses 2 cavalry and 1 infantry (3 + 3 + 1 = 7), so the defender gains 3 attack. In a double attack only the battle against the defender counts; crossed attacks and neutral garrisons give no spoils.

### Special cases

- **Crossed attacks:** if two players attack each other across the same border in the same round, the armies meet on the way and fight before either arrives.
- **Double attack:** if two players attack the same governorate, the attackers fight each other first, and the survivor attacks the governorate.
- **Empty governorate:** if the whole army leaves to attack, the governorate falls to any attack, however small.

### Fog of war

You do not see enemy armies exactly, only an estimate: small (1 to 3), medium (4 to 6), large (7 to 10). The Watchtower reveals the exact number and types in neighbouring governorates.

**On the 3D map (#148):** once the lands are chosen, a player looks at their own lands. The camera comes down on their capital, from a middle distance where the town and the soldiers are both clear, and stays over their lands; a small map in the corner shows only their towns, and a tap on one goes down to it. Towns and armies stand on the map only where the game gives the player the exact army: their own lands, their team mates' and the ones a Watchtower reveals. The other lands are natural ground, a little darker, with nothing on them. A tap on one says who owns it and whether its army is small, medium or large.

### Phantom armies

For 2 attack resources, you send a phantom army from one of your governorates. Enemies see it as a large army heading for a neighbouring governorate; it vanishes at resolution. The Watchtower and Veyra's spell reveal it.

### Army upkeep

At the end of each round, every **5** units you own in total cost 1 attack resource (v0.4: every 10, raised because income from value is higher). If resources run short, the cheapest units are removed first.

## The map

**The game plays on a fantasy continent of 30 lands in 8 regions (#106).** The data is in `data/fantasy/` (#114). Tunisia's 24 governorates were the prototype's map. The rules below (value, region bonus, terrain, capital) are the same on any map.

You can only attack a land that shares a border with one of yours. Each land has a terrain type, a region and a value.

### Land value

Each land has a value from 1 to 3, from its terrain: plains 3; coast and forest 2; mountains, desert, swamp and snow 1. The 30 lands add up to 51, the same total as Tunisia's 24 governorates.

| Value | Lands |
| --- | --- |
| 3 | Goldfield, Midvale, Highmeadow, Wheatmoor, Riverford |
| 2 | Ravenwood, Amberbay, Baywatch, Pearlport, Elderwood, Saltmere, Mossglen, Oakhaven, Wolfden, Northharbour, Gullcliff |
| 1 | Sunscar, Ironcrag, Stormpeak, Frosthold, Icewall, Mirefen, Whitefang, Shadowcrest, Eagle's Nest, Mirage, Greystone, Dustgate, Blackmarsh, Redsand |

- **Attack income each round** = 1 + (sum of the values of your lands ÷ 2, rounded down). Example: 4 lands of value 3, 2, 2, 1 give 1 + 8 ÷ 2 = 5 attack.
- **Defence income** stays +2 each round.
- **Recruiting:** at most the land's value in units per round.
- The value is shown on the map on each land.

### Region bonus

Whoever owns every governorate of a region at the end of a round gains extra resources of their choice: +4 for a 5-land region (#111, the fantasy map's Heartlands), +3 for a 4-governorate region, +2 for a 3-governorate region.

### Terrain

| Terrain | Effect |
| --- | --- |
| Mountains | +30% defence; cavalry lose their 2-governorate move |
| Desert | Cavalry move 1 governorate; attacker −10% |
| Plains | Cavalry +25% when attacking |
| Coast | No effect in the first version |
| **Forest (#106)** | Archers +25% when defending, on top of the fort's +50% for archers. A Watchtower doesn't see into a forest: the army there shows only its size, and its buildings and phantom armies stay hidden |
| **Swamp (#106)** | Attacker −15%; cavalry move only 1 land (like desert: a 2-land move fails if any land on its path is swamp) |
| **Snow (#106)** | Defender +20%; cavalry move only 1 land (as for swamp) |

### Regions

| Region | Lands and terrain | Bonus |
| --- | --- | --- |
| The Heartlands | Ironcrag (mountains), Midvale (plains), Baywatch (coast), Mirefen (swamp), Dustgate (desert) | +4 |
| Greenwood | Elderwood (forest), Mossglen (forest), Greystone (mountains), Oakhaven (forest) | +3 |
| Sapphire Coast | Pearlport (coast), Saltmere (coast), Gullcliff (coast) | +2 |
| Frostpeaks | Stormpeak (mountains), Frosthold (snow), Whitefang (snow), Eagle's Nest (mountains) | +3 |
| Southern Sands | Sunscar (desert), Amberbay (coast), Mirage (desert) | +2 |
| Northmarch | Icewall (snow), Highmeadow (plains), Riverford (plains), Northharbour (coast) | +3 |
| Golden Fields | Goldfield (plains), Wheatmoor (plains), Blackmarsh (swamp), Redsand (desert) | +3 |
| Shadow Hills | Ravenwood (forest), Shadowcrest (mountains), Wolfden (forest) | +2 |

### The fantasy map (#106)

- **One invented continent of 30 lands** with **8 regions** and their bonuses (tables above). A real world map may come later.
- **Terrains:** plains, mountains, desert and coast as today, plus forest, swamp and snow (table above).
- **Invented names** in Arabic and English. The game stops saying "governorate"; the new word (land, province…) is still open.
- Yusf made the map plan and its data, `data/fantasy/governorates.json` and `data/fantasy/map-shapes.json` (#114). The game, the server and the tests switched to it all at once (#106).
- **Simulator check (1,000 matches, 4 bots):** matches last 23 minutes as on Tunisia; no hero or style above 60%; 60.8 captures a match instead of 53.4, and a leader after the split wins 41% instead of 46%. The total value (51) is the same as Tunisia's, so incomes are too.
- The question bank stays: the few questions about Tunisia still work as general questions.

### Capital

- The capital starts with a free level-1 fort.
- If it falls, the attacker takes half of its owner's resources.
- The owner picks a new capital the next round, without the free fort.
- Capitals are shown to everyone with a large flag on the map.

## The six heroes

Each player picks one of six heroes. The hero travels with one army: a passive bonus as long as it stays with that army, and a spell used twice per match, never in two consecutive rounds.

### Hero rules

- The hero moves with an army during planning, like units do.
- The hero alone counts as one infantry in strength.
- If the army it travels with is defeated, the hero is wounded, returns to the capital and misses one round. A hero never dies.
- A spell is declared during planning and counts as used even if the battle is lost.

### Abilities

| Hero | Role | Passive | Spell (twice) |
| --- | --- | --- | --- |
| **Veyra** | Scout | Her army ignores one fort level | Reveals the secret orders of two enemy governorates before resolution, including phantom armies there |
| **Korrik** | Commander | +20% strength for his army when attacking | Free recruitment: 3 infantry in any governorate he owns |
| **Draxen** | Strategist | +1 resource on each conquest | Changes one army's order after everyone's orders are revealed |
| **Brakka** | Guardian | +30% defence for the governorate she is in | Shield: the governorate cannot be captured this round |
| **Tivor** | Engineer | Building in his governorate costs 1 less | When attacking, destroys one fort level before the battle |
| **Mirell** | Steward | +1 resource every round | After a battle, half of her fallen units come back |

## Questions

Questions are used in two places only: 12 questions for the split, and one question at the start of each round. A match needs about 27 questions, so a bank of 600 gives a group about 20 matches without repeats.

### Round question

- One question for everyone at the same time, 15 seconds.
- Each correct answer = **+2 resources** of the player's choice. No bonus for the fastest.
- A wrong answer is not penalised: normal income reaches everyone.

### Question formats

All three are checked without typing text, so the answer is the same in Arabic and English.

| Format | Time | Winner in the split | In the round |
| --- | --- | --- | --- |
| Multiple choice, 4 options | 10 s | First correct answer | Correct = +2 |
| Number question (year, distance, population) | 15 s | Closest answer; tie = faster | Within the question's margin = +2 |
| **True or false** (new) | 8 s | First correct answer | Correct = +2 |

If nobody is right in the split, a new question is asked for the same turn. True or false needs a change to `docs/data-format.md` (its own PR, stage 2).

### Bank rules

- **General knowledge:** questions are about the world, not focused on Tunisia. Tunisia can appear like any other country.
- **Themes:** history, geography, sport, cooking, culture, science.
- **Server timing:** the server records the time of each answer and decides alone.
- **Two languages:** each question has an ID, an Arabic text, an English text, one answer and a source. Every translation is reviewed by a second person.
- No picture questions.

## Resources and buildings

Two resources: **attack** recruits units and pays upkeep, **defence** builds buildings. The numbers are starting values, tuned in stage 3 of `docs/roadmap.md`.

| Action | Cost or gain |
| --- | --- |
| Starting reserve | 10 attack, 10 defence |
| Attack income each round | 1 + (sum of governorate values ÷ 2) |
| Defence income each round | +2 |
| Correct answer to the round question | +2 of the player's choice |
| Complete region | +2, +3 or +4 each round |
| Depot | +1 of the player's choice each round |
| Winning a defence | Half the attack cost of the attacker's lost units (spoils of defence) |
| Infantry / archer / cavalry | 1 / 2 / 3 attack |
| Phantom army | 2 attack |
| Upkeep | 1 attack per 5 units, each round |
| Fort (per level) | 4 defence |
| Depot | 4 defence |
| Watchtower | 3 defence |

### Buildings

Each governorate can hold at most one building of each type. Buildings stay when the governorate changes owner, except the fort, which is destroyed.

| Building | Effect |
| --- | --- |
| Fort | Level 1 = +35% defence, level 2 = +70% (maximum) |
| Depot | +1 resource each round |
| Watchtower | Reveals the exact number and types of units, phantom armies and buildings in neighbouring governorates |

## Pacts and rebels

### Pacts and betrayal

- During planning, a player can propose a **3-round non-aggression pact** to another. The pact starts when the other accepts.
- Pacts are visible to everyone on the map as a line linking the two players.
- A pact can include a one-time payment of resources at signing.
- A player who attacks their pact partner gets a **"Traitor"** mark on their hero for 3 rounds, and all their armies lose 10% strength for 2 rounds.
- A traitor cannot sign a new pact while the mark is showing.
- In team mode, pacts are between teams, and members of the same team can move units into each other's governorates.

### Eliminated players become rebels

A player who loses all their governorates stays in the match: they keep answering the round question, can give their resources to any player, or recruit a rebel army of up to 5 units in a governorate they used to own. Retaking a governorate makes them a normal player again, with that governorate as capital.

## Endgame and balance

The player with the most governorates after 20 minutes wins. The last 3 minutes are the "Great War".

### The Great War (last 3 minutes)

- Normal income is doubled.
- Control points are doubled: each governorate gives 2 points at the end of the round.
- New pacts are not allowed.
- The map changes: darker sky, faster and bigger music, and a large timer.

### Catching up with the leader

- An army attacking a governorate owned by the leader gets +10% strength.
- A captured governorate is protected for one round.
- Army upkeep stops the leader from gathering a huge army.
- The round question gives the same reward to everyone.

### Ties

If players are tied on governorates, the one with the most control points wins, then a number question decides.

## The player's city, levels and shop (#106)

After the loading screen, the player enters **their own medieval city**. They can move the camera (pan, zoom, rotate). Its buildings open the menus: the castle to play, the hero hall for heroes, the library for the quiz and stats, the tavern for friends. A big Play button starts a match.

- **Earnings:** playing matches and daily rewards give what the player spends on upgrades. Upgrades can also be **bought with real money**.
- **Upgrades** give a **medium bonus in matches**, plus looks and unlocks. Starting values, to be checked with the simulator: **at most about +10% strength at the top level**, split between buildings:

  | Building | Bonus in matches |
  | --- | --- |
  | Barracks | Units at the start |
  | Forge | Attack |
  | Walls | Defence |
  | Library | More time for questions |

- **Matchmaking** puts together players of close levels. **In a room with friends**, the host switches the city bonus on or off; it is off by default.
- **Accounts:** the server saves each player's profile: level, buildings, earnings and purchases. That needs player accounts.
- **Payments** go through the app stores' payment systems.

## Phone, screens and graphics

The phone is held in **landscape**, with two hands. The planning screen on the map is the heart of the game and must be usable in 40 seconds.

### Always on screen during a match

- Top left: money (attack and defence) and total troops.
- Top centre: round number and match timer.
- Right: player ranking (colour, hero, number of governorates).
- Bottom left: your hero portrait and the spell button with uses left.

### Giving orders

Drag with your finger from your governorate to the target. A small panel opens to choose how many units and which types go, and shows the win chance for an attack. Tap one of your governorates to recruit or build. The four Greater Tunis governorates are very small: the camera zooms there automatically.

### Battles on screen

Battles play on the map itself, not in a separate scene: armies move along the borders, clash, numbers fly up, and the governorate changes colour with a planted flag.

**Close-up (#106):** for each battle, the camera flies down to the border for a few seconds, shows the two armies clashing, and flies back up. A Skip button jumps back to the map. How this fits the 20 s of resolution with many battles is still open (see "Open points").

### Screens

1. Loading screen, then "Tap anywhere to begin" (#106).
2. The player's city (#106): castle (play), hero hall (heroes), library (quiz and stats), tavern (friends), and a big Play button. Language choice in the settings.
3. Play: create a private room, join with a code, find a match, or play against bots.
4. Waiting room.
5. Solo or teams choice.
6. Hero selection.
7. Split: the question, then picking a governorate on the map.
8. Capital choice.
9. Round question: the question, then who answered correctly.
10. Planning: the map with the HUD above.
11. Resolution: battles on the map, then a short summary.
12. Results: governorates, control points and final ranking.

### Graphics

- **Style: realistic medieval fantasy in 3D**, detailed and serious, like big strategy games, with natural colours. Not anime, not cartoon, no shiny AI look (#106).
- **Map: real terrain**, like a satellite view, on the fantasy continent (#106): forests, steppe, desert, swamps, snowy mountains in relief, the sea around. While the lands are chosen, each player's colour lies see-through on top of the land, with clear borders (example 2 in `art/map/map-style-examples.html`). Afterwards the ground is natural again, with a band of the player's colour around all their lands and thin light lines between them (#148).
- **Towns:** one kind for each ground (plains, coast, forest, desert, red desert, rock, snow, swamp), and a large walled city for a capital, with its owner's colour on the banners (#148).
- **Heroes:** each one has its own clear style, easy to spot from far away (heavy armoured warrior, slim and attractive scout, mysterious mage...). Rigged 3D models with idle, walk, victory, defeat and spell animations.
- **Units:** small figures in their owner's colour, one per type, with the army's number beside it. Simple models, because they appear by the dozen. They fit the land like something real: a man is half as high as a pine, and an army of 1 to 3 units is one company of 13 men, 4 to 6 are 33 men and 7 or more are 49 (#148).
- **Effects:** army movement, battle, capture, region completed, capital falls, traitor mark.

| Hero | Colour | Look (realistic fantasy) |
| --- | --- | --- |
| Veyra | Purple | Slim, attractive scout: hood, short asymmetric cape, floating glass eye |
| Korrik | Red | Heavy armoured commander: long coat, pauldrons, rune banner |
| Draxen | Emerald green | Strategist: half mask, magic strategy pieces floating around him |
| Brakka | Amber | Black woman guardian, elegant and strong: long box braids with gold rings, fitted bronze and gold armour over an amber tunic, short amber cape, golden spear; her bracer projects a round shield of amber light with a protection seal |
| Tivor | Turquoise | Engineer: goggles, oversized rune gauntlet, satchels |
| Mirell | Silver | Steward: veil, long train, crystal hourglass |

### Sound

Epic orchestral fantasy music. Bigger and faster during the Great War.

### Tools

Unchanged from v0.4: Unity (Android and iOS), Unity Localization and RTLTMPro for Arabic, Blender and Mixamo for 3D, Firebase (Authentication, Realtime Database, Cloud Functions) for online play, Figma for screens, GitHub. Matchmaking and bots run on the server.

**Where the rules run:** the rules engine (TypeScript) runs on the server only. The Unity app sends the player's orders and shows what the server sends back (that player's view of the match); it holds no game rules. Every match, against bots too, needs the internet.

**Security:** secret orders go to the server only and never reach other phones before resolution.

## Building the game

The stages, with a checklist for each, are in `docs/roadmap.md`. We finish one stage 100% before starting the next.

## Open points

- [x] How the Unity app runs the TypeScript engine: on the server only (see `decisions.md`, 2026-12-14).
- [ ] Choose the game's name: Heirs of Ink / ورثة الحبر (Yusf, 2026-12-25), if Sadok agrees.
- [ ] Are 40 seconds enough for planning when a player owns 6 or 7 governorates?
- [ ] Is the round reward (+2) right: small but still worth trying for?
- [ ] Leave some governorates neutral with 2 or 3 players?
- [ ] Check the terrain and neighbours of each governorate on an official map.
- [ ] About 37 of the first 100 questions are about Tunisia. Replace most of them with general questions in stage 2.
- [ ] Possible team sizes (2 vs 2, 3 vs 3, 2 vs 2 vs 2).
- [ ] Who makes the hero 3D models: Yusf in Blender, bought models, or a paid 3D artist.
- [ ] (#106) The word that replaces "governorate" (land, province…).
- [ ] (#106) The bonus from each city building, and its size at each level (at most about +10% at the top): check with the simulator.
- [ ] (#106) How battle close-ups fit the 20 s resolution with many battles: only the player's own battles, or about 3 s each?
- [ ] (#106) Levels: how many, and how close two players' levels must be for matchmaking.
