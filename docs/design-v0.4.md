# Full Game Design — Version 0.4

2026-12-13

## Changes since version 0.3

In version 0.4, battles are no longer quizzes: each player commands their army and hero on the map and gives orders in secret, at the same time as everyone else. Questions are used in two places only: the city split at the start, and one question at the start of each round that gives resources to everyone who answers correctly. The game's languages are now Arabic and English, replacing French.

| Topic | v0.4 decision |
| --- | --- |
| Battles | Armies and heroes moved by the players, decided by strength, not by questions |
| Turns | No turns: all players give secret orders together, then all orders resolve together |
| Questions | 12 split questions, then one question at the start of each round: correct answer = reward |
| Units | 3 types: infantry, archers, cavalry, each strong against one type and weak against another |
| Heroes | The six agents are heroes on the map: a passive bonus + a spell used twice |
| Fog of war | Enemy armies show as an estimate (small, medium, large); the Watchtower reveals them |
| Phantom armies | A fake army that looks like a large army to enemies |
| Army upkeep | Every 10 units cost 1 resource per round |
| Regions | Owning a whole region gives +2 or +3 resources per round |
| Terrain | Mountains, desert, plains, coast, each with an effect on battles |
| Capital | Each player has a fortified capital; losing it costs half their resources |
| Pacts | 3-round non-aggression pacts; a traitor is marked and weakened |
| Eliminated players | They become rebels and stay in the game |
| Endgame | Last 3 minutes are the "Great War": double income and control points |
| Languages | Arabic and English |
| Removed | Rotating turns, battle questions, betting, question-based missions |
| Unchanged | 20-minute war, 24 governorates, Unity, 3D graphics |

## Concept and first version

A mobile strategy and quiz game for friends: you win your first governorates by answering fast and correctly, then lead your army and hero to conquer your neighbours' governorates. The genre is close to *Knowledge Pirate* (قرصان المعرفة), but the name, rules and characters are the game's own.

| Item | First version |
| --- | --- |
| Phones | Android and iOS |
| Languages | Arabic and English |
| Players | 2 to 6 in a private room |
| Mode | Friends, solo or teams |
| Map | Tunisia, 24 governorates, in 3D |
| Heroes | The six agents in 3D, animated, leading armies |
| War length | 20 minutes, after a split phase of about 4 minutes |
| Rounds | About 15 rounds of about 80 seconds each |
| Victory | Most governorates after 20 minutes |

A competitive mode and other countries come later. The country vote appears only when there is more than one country.

## Match flow

A match has four phases: the room, the split of the 24 governorates by questions, the choice of capitals, then 20 minutes of war divided into about 15 rounds. In each round everyone plays at the same time, so nobody waits for their turn.

```mermaid
flowchart RL
    room["Room<br/>mode and hero"] --> split["Split<br/>12 questions, 2 governorates each"]
    split --> capital["Capital<br/>secret choice"]
    capital -- "20-minute timer starts" --> question["Round question<br/>15 s, correct = +3"]
    question --> plan["Secret planning<br/>40 s, everyone at once"]
    plan --> resolve["Resolution<br/>all battles together"]
    resolve --> endround["End of round<br/>points and upkeep"]
    endround -- "time left: new round" --> question
    endround -- "20 minutes over" --> results["Results<br/>most governorates"]
```

### Room and setup

One player creates a private room; friends join with a code. Each player picks the mode (solo or teams), then their hero.

### Governorate split

- 12 questions, each putting 2 governorates in play. The winner picks a free governorate first, the runner-up takes the next. With 2 players, the winner takes both.
- The choice matters: grouped governorates mean shorter borders, and a complete region gives a bonus (see "Map of Tunisia").
- With 2 or 3 players, some governorates may stay neutral with a small garrison (open point).
- After the split, every governorate starts with 2 infantry. The war timer is not running yet.

### Capital choice

After the split, each player secretly picks one of their governorates as capital, then all capitals are revealed together. In team mode, each team has one capital.

### The round (about 80 seconds)

| Phase | Duration | What happens |
| --- | --- | --- |
| 1. Round question | 15 s | One question for everyone. A correct answer gives extra resources; normal income reaches everyone |
| 2. Secret planning | 40 s | Recruit, move armies between your governorates, place your hero, order attacks, pacts, spells |
| 3. Resolution | about 20 s | All orders are revealed, armies move on the 3D map, and all battles resolve together |
| 4. End of round | instant | Control points, upkeep, region bonuses |

A player who has not sent orders when planning ends keeps their armies in place, defending. The same happens to a player who disconnects.

## Army and battles

A battle is decided by the strength of the two armies, not by questions: number and type of units, fort, terrain and hero, with a small amount of luck. Before confirming any attack, the game shows the expected win chance (for example 65%).

### Unit types

| Unit | Cost (attack resource) | Strong against | Weak against | Feature |
| --- | --- | --- | --- | --- |
| Infantry | 1 | Cavalry | Archers | Cheap, good for defence |
| Archers | 2 | Infantry | Cavalry | +50% when defending behind a fort |
| Cavalry | 3 | Archers | Infantry | Moves 2 governorates per round |

- Base strength: infantry = 1, archers = 1.5, cavalry = 2.
- A unit against the type it beats: +50%.
- Maximum 10 units in one governorate.
- Recruiting happens in any governorate you own; new units are ready the next round.

### Resolving a battle

**Strength** = sum of (units × type factor) × (1 + fort bonus + terrain + hero) × luck between 0.9 and 1.1.

- Fort bonus for the defender: level 1 = +25%, level 2 = +50%.
- The stronger side wins. The winner loses units in proportion to the loser's strength over its own, but always keeps at least one unit; the loser loses its army in that governorate.
- If the attacker wins, the governorate passes to them and the fort is destroyed; other buildings stay.
- A governorate that just changed owner cannot be attacked in the next round.

### Special cases

- **Crossed attacks:** if two players attack each other across the same border in the same round, the armies meet on the way and fight before either arrives.
- **Double attack:** if two players attack the same governorate, the attackers fight each other first, and the survivor attacks the governorate.
- **Empty governorate:** if the whole army leaves to attack, the governorate falls to any attack, however small.

### Fog of war

You do not see enemy armies exactly, only an estimate: small (1 to 3), medium (4 to 6), large (7 to 10). The Watchtower reveals the exact number and types in neighbouring governorates.

### Phantom armies

For 2 attack resources, you send a phantom army from one of your governorates. Enemies see it as a large army heading for a neighbouring governorate; it vanishes at resolution. The Watchtower and Veyra's spell reveal it.

### Army upkeep

At the end of each round, every 10 units you own in total cost 1 attack resource. If resources run short, the cheapest units are removed first. This stops the leader from building an unstoppable army.

## Map of Tunisia

Every "city" in the game is one of Tunisia's 24 governorates. You can only attack a governorate that shares a border with one of yours. Each governorate has a terrain type that affects battles, and each region gives a bonus to whoever owns all of it.

### Region bonus

Whoever owns every governorate of a region at the end of a round gains extra resources of their choice: +3 for a 4-governorate region, +2 for a 3-governorate region. Region borders show on the map as a thin line, and a region lights up in its owner's colour when complete.

### Terrain

| Terrain | Effect |
| --- | --- |
| Mountains | +30% defence; cavalry lose their 2-governorate move |
| Desert | Cavalry move 1 governorate; attacker −10% |
| Plains | Cavalry +25% when attacking |
| Coast | No effect in the first version; reserved for sea routes in a later version |

### Regions and governorates

| Region | Governorates and terrain | Bonus |
| --- | --- | --- |
| Greater Tunis | Tunis (coast), Ariana (coast), Ben Arous (coast), Manouba (plains) | +3 |
| North-East | Nabeul (coast), Zaghouan (mountains), Bizerte (coast) | +2 |
| North-West | Béja (plains), Jendouba (mountains), Le Kef (mountains), Siliana (mountains) | +3 |
| Centre-East | Sousse (coast), Monastir (coast), Mahdia (coast), Sfax (coast) | +3 |
| Centre-West | Kairouan (plains), Kasserine (mountains), Sidi Bouzid (plains) | +2 |
| South-East | Gabès (coast), Médenine (coast), Tataouine (desert) | +2 |
| South-West | Gafsa (mountains), Tozeur (desert), Kébili (desert) | +2 |

The terrain of each governorate is a first proposal, to be checked against a physical map.

### Capital

- The capital starts with a free level-1 fort.
- If it falls, the attacker takes half of its owner's resources.
- The owner picks a new capital the next round, without the free fort.
- Capitals are shown to everyone with a large flag on the map.

### Map data

- For each governorate: its name in Arabic and English, its shape on the map, its list of neighbours, its terrain and its region. The neighbour list is taken from an official map, then checked.
- The four Greater Tunis governorates are very small, so they need an automatic zoom or an enlarged inset to be tapped with a finger.
- Borders can come from OpenStreetMap, with visible attribution and respect of the ODbL licence.

## The six heroes

Each player picks one of six heroes, designed and drawn by you. The hero is a figurine on the map that travels with one army: it has a passive bonus as long as it stays with that army, and a spell used twice per match, never in two consecutive rounds.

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
| **Draxen** | Strategist | +2 resources on each conquest | Changes one army's order after everyone's orders are revealed |
| **Brakka** | Guardian | +30% defence for the governorate she is in | Shield: the governorate cannot be captured this round |
| **Tivor** | Engineer | Building in his governorate costs 1 less | When attacking, destroys one fort level before the battle |
| **Mirell** | Steward | +1 resource every round | After a battle, half of her fallen units come back |

Veyra's and Draxen's spells are the heart of the bluffing game: the first reveals plans, the second changes a plan after seeing everyone else's. Prototype matches will show which hero is too strong or too weak.

## Questions

Questions are used in two places only: 12 questions for the governorate split, and one question at the start of each round. A match therefore needs about 27 questions, so a bank of 600 questions gives a group of friends about 20 matches without repeats.

### Round question

- One question for everyone at the same time, 15 seconds.
- Each correct answer = **+3 resources** of the player's choice.
- Fastest correct answer = **+1 extra**.
- A wrong answer is not penalised: normal income reaches everyone.

### Question formats

Two formats only, both checked without typing text, so the answer is the same in Arabic and English.

| Format | Time | Winner in the split | Tie |
| --- | --- | --- | --- |
| Multiple choice, 4 options | 10 s | First correct answer | Nobody right: new question |
| Number question (year, distance, population) | 15 s | Closest answer | Faster of the two |

For a number question in the round, an answer counts as "correct" if it falls within a margin set by the question (for example ±10 years).

### Bank rules

- **Server timing:** the server records the time of each answer and decides alone. The phone only displays.
- **Themes:** history, geography, sport, cooking, culture, science. No governorate has a fixed question.
- **Two languages:** each question has an ID, an Arabic text, an English text and one answer. Every translation is reviewed by a second person.

## Resources and buildings

Two resources: **attack** recruits units and pays upkeep, **defence** builds buildings. The numbers are a starting point for the prototype, to be adjusted after the first matches.

### Gains and costs

| Action | Cost or gain |
| --- | --- |
| Starting reserve | 10 attack, 10 defence |
| Income each round | +2 attack, +2 defence |
| Correct answer to the round question | +3 of the player's choice, +1 for the fastest |
| Complete region | +2 or +3 each round |
| Depot | +1 of the player's choice each round |
| Infantry / archer / cavalry | 1 / 2 / 3 attack |
| Phantom army | 2 attack |
| Upkeep | 1 attack per 10 units, each round |
| Fort (per level) | 4 defence |
| Depot | 4 defence |
| Watchtower | 3 defence |

### Buildings

Each governorate can hold at most one building of each type. Buildings stay when the governorate changes owner, except the fort, which is destroyed.

| Building | Effect |
| --- | --- |
| Fort | Level 1 = +25% defence, level 2 = +50% (maximum) |
| Depot | +1 resource each round |
| Watchtower | Reveals the exact number and types of units, phantom armies and buildings in neighbouring governorates |

## Friends: pacts and rebels

The game is built for friends: they can make pacts and betray them, and nobody leaves the game before it ends.

### Pacts and betrayal

- During planning, a player can propose a **3-round non-aggression pact** to another. The pact starts when the other accepts.
- Pacts are visible to everyone on the map as a line linking the two players.
- A pact can include a one-time payment of resources at signing.
- A player who attacks their pact partner gets a **"Traitor"** mark shown on their hero for 3 rounds, and all their armies lose 10% strength for 2 rounds.
- A traitor cannot sign a new pact while the mark is showing.
- In team mode, pacts are between teams, and members of the same team can move units into each other's governorates.

### Eliminated players become rebels

A player who loses all their governorates does not leave the match:

- They keep answering the round question and earning resources.
- They can give their resources to any player, becoming a kingmaker.
- Or they recruit a small rebel army (up to 5 units) that appears in any governorate they used to own, and attack with it.
- If they retake a governorate, they become a normal player again and that governorate becomes their capital.

## Endgame and balance

The player with the most governorates after 20 minutes wins. The last 3 minutes are the "Great War", so players who are behind keep a chance until the end.

### The Great War (last 3 minutes)

- Normal income is doubled: +4 attack, +4 defence.
- Control points are doubled: each governorate gives 2 points at the end of the round.
- New pacts are not allowed.
- The map changes: red sky, faster music, and a large timer at the top of the screen.

### Catching up with the leader

The leader is the player or team with the most governorates at the start of the round.

- An army attacking a governorate owned by the leader gets +10% strength.
- A captured governorate is protected for one round, so it does not go back and forth.
- Army upkeep stops the leader from gathering a huge army.
- The round question gives the same reward to everyone, so it helps the player who is behind relatively more.

### Ties

If players are tied on governorates, the one with the most control points wins, then a number question decides.

## Screens, graphics and tools

The planning screen on the map is the heart of the game: players spend most of their time there, and it must be usable with one finger in 40 seconds.

### Screens

1. Home and language choice.
2. Create a private room or join with a code.
3. Country vote (only when there are several countries).
4. Solo or teams choice.
5. Hero selection.
6. Split: the question, then picking a governorate on the map.
7. Capital choice.
8. Round question: the question, then who answered correctly and the resources earned.
9. Planning: the map, recruitment, dragging armies with a finger from one governorate to another, expected win chance, spell, pacts, and the timer.
10. Resolution: an animated scene of armies and battles, then a summary of losses and captured governorates.
11. Results: governorates, control points and final ranking.

### Graphics

- Style: anime in 3D (cel-shading with outlines), realistic proportions (7 to 8 heads tall), an invented fantasy world, a mysterious tone.
- The six heroes: rigged 3D models, about 15,000 triangles each, with animations: idle, walk, victory, defeat, spell.
- **Units:** small figurines in their owner's colour, one per type (infantry, archer, cavalry), with a number above the army. Very simple models, because they appear by the dozen.
- Map: a raised 3D board like a scale model, each governorate a piece in its owner's colour, with visible terrain (mountains, sand, plains, sea). Automatic zoom on Greater Tunis.
- Effects: army movement, battle, capture (colour change and a planted flag), region completed, capital falls, traitor mark.

| Hero | Colour | Silhouette | Magic item |
| --- | --- | --- | --- |
| Veyra | Purple | Large hood, short asymmetric cape | Floating glass eye |
| Korrik | Red | Long coat, pauldrons, banner taller than him | Rune banner |
| Draxen | Emerald green | Half mask, game pieces floating around him | Magic strategy pieces |
| Brakka | Amber | Broad, thick robes, large circular seal on her back | Protection seal |
| Tivor | Turquoise | Goggles, oversized gauntlet, many satchels | Rune forge-gauntlet |
| Mirell | Silver | Veil, long train, slim silhouette | Crystal hourglass |

Veyra is the first hero drawn and modelled, because her cape and hood test cloth animation. The pipeline: your drawings from the front, side and back, then the model in Blender, then the rig and animations from Mixamo, then export to Unity.

### Tools

| Tool | Use |
| --- | --- |
| Claude Code Game Studios (`/prototype`) | Rules prototype in the browser |
| Unity | 3D engine, one codebase for Android and iOS |
| Unity Localization + RTLTMPro | Arabic and English text, Arabic right to left |
| Visual Studio or Rider | Writing the C# code |
| Blender | Modelling heroes, units, buildings and the Tunisia board |
| Mixamo | Rigs and base animations |
| Firebase Authentication | Accounts and room access |
| Firebase Realtime Database | Syncing rooms, players and orders |
| Firebase Cloud Functions | Answer timing, hiding secret orders until resolution, and resolving battles on the server |
| Figma | Designing the screens before coding them |
| Google Sheets | Question bank, governorates, neighbours, terrain and balance numbers |
| GitHub | Saving the code and tracking changes |

Publishing the iOS version needs Xcode on a Mac or a Mac build service.

**Security note:** secret orders are sent to the server only, and never reach other players' phones before resolution; otherwise they could be read to cheat.

## Development stages

The prototype matters more than ever: the army system is new and its numbers are untested. Online play is the longest and most expensive part, so it comes after the rules are settled.

1. **Browser prototype:** a simple map of the 24 governorates with terrain and regions, the split, capitals, the round phases, the three unit types, heroes, pacts and the timer. Played by taking turns on one screen or on several phones in the same room. About 100 questions are enough.
2. **Test matches with friends**, then tuning the numbers: costs, strength, terrain, heroes and planning time.
3. **3D style test:** Veyra complete, the three unit figurines, and a few governorates of the board, shown in Unity on a low-end phone.
4. **Question bank:** 600 questions reviewed in both languages, and the governorates with their neighbours and terrain in Google Sheets.
5. **Screens in Figma**, especially the planning screen.
6. **Unity app** with a full match on a single phone and the complete 3D board.
7. **Online play:** private rooms, secret orders on the server, server-side battle resolution, and reconnection.
8. **The five other heroes**, buildings and effects.
9. **Online matches between friends**, final balancing, then Android and iOS releases.

## Open points

- [ ] Choose the game's name.
- [ ] Confirm Unity, or choose Godot 4.
- [ ] Are 40 seconds enough for planning when a player owns 6 or 7 governorates?
- [ ] Keep luck (±10%) in battles, or make them fully deterministic?
- [ ] Is the round-question reward (+3) right: not too weak, not decisive?
- [ ] Leave some governorates neutral when there are only 2 or 3 players?
- [ ] Check the terrain and neighbours of each governorate on an official map.
- [ ] Final score: "most governorates" only, or add control points?
- [ ] Possible team sizes (2 vs 2, 3 vs 3, 2 vs 2 vs 2).
- [ ] Who models the heroes: you in Blender, or a paid 3D artist.
- [ ] Sources used to check question answers.
