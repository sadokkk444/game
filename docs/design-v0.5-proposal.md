# Design v0.5: Proposal

2026-12-14, by Yusf (@Yusf-afk). Issue #24.

**Status: proposal, not agreed yet.** `docs/design-v0.4.md` stays the source of truth until @sadokkk444 agrees. Each part below can be accepted, changed or refused on its own. When we agree, the accepted parts go into the design (v0.5), `docs/decisions.md` and `docs/data-format.md` in their own PRs, and we open engine and UI issues.

## Why

v0.4 is a good base, but two things feel weak:

1. **Questions have little weight during the war.** After the split, one round question only gives +3 resources. Players who know a lot have almost no advantage in battle.
2. **The war is thin as a strategy game.** Every governorate is worth the same, income is fixed (+2/+2), and there is little reason to keep land in peace or to build an economy.

The goal is a game that feels like a mix of two kinds of game:

- **Province strategy games** (the feel of *Age of Conquest IV*): rich and poor provinces, population, taxes, morale, alliances, short and long games.
- **Trivia conquest games** (the feel of *Triviador*): the questions decide fights, number questions break ties, and a capital that falls after several lost duels.

We take **mechanics only** from these games, never their names, art, maps, characters or look. Our map, heroes and style stay ours.

## What stays the same

Everything in v0.4 that this proposal does not mention stays: the 24 governorates, borders, terrain, regions, the split with 12 questions, the secret capital choice, secret simultaneous orders, the three unit types, buildings, fog of war, phantom armies, pacts and betrayal, rebels, the Great War, and Arabic and English.

**The six heroes and their spells stay exactly as they are** (passives and spells unchanged).

## Summary of changes

| # | Change | In short |
| --- | --- | --- |
| 1 | Question duels in battles | Players in a battle answer the same question; the best answer gives a strength bonus |
| 2 | Capital walls | A capital has 3 walls; each won attack breaks one; it falls only when all are gone |
| 3 | Governorate value | Each governorate is worth 1, 2 or 3 (from real population): it sets income and recruiting |
| 4 | Growth and war damage | Value grows in peace and drops when the governorate is captured |
| 5 | Morale | Each player has morale (80% to 110%) that changes battle strength |
| 6 | Alliances | A stronger pact: shared vision and passing through each other's land |
| 7 | Home-ground questions | Some duel questions are about the governorate being fought over |
| 8 | Two modes | Quick match (20 min, as now) and Campaign (long, later, needs the server) |

New player-facing words: Duel (مبارزة), Walls (الأسوار), Value (الثروة), Morale (المعنويات), Alliance (تحالف), Quick match (مباراة سريعة), Campaign (حملة).

## New round flow

| Phase | Duration | Change from v0.4 |
| --- | --- | --- |
| 1. Round question | 15 s | Same |
| 2. Secret planning | 40 s | Same; recruiting is limited by governorate value |
| 3. Reveal | instant (10 s with Draxen) | Same |
| 4. **Duels** | 10 s per duel, at most 3 | **New** |
| 5. Resolution | about 20 s | Duel bonuses and morale added to strength |
| 6. End of round | instant | Income from value, growth, morale, upkeep |

## 1. Question duels in battles

Armies still decide battles. A duel adds a bonus, so a smaller army with a smart player can win a close fight, but 2 units never beat 10.

**Who duels.** After the reveal, the engine knows every battle from the orders. Every battle where **both sides belong to players** gets a duel. Neutral or empty governorates and rebels with no player in the fight get none.

**How.** All players in the battle answer the same multiple-choice question (10 s). Everyone else watches.

| Result | Bonus |
| --- | --- |
| Only one player right | That player: **+30%** strength |
| Several right | The fastest right: **+10%** |
| Nobody right | No bonus |

- The bonus is added in the strength formula next to fort, terrain and hero: **Strength** = sum of (units × type factor) × (1 + fort + terrain + hero + **duel**) × **morale** × luck.
- **Too many duels.** If a round has more than 3 battles with duels, only the 3 biggest (by total units) get a duel; the others are decided by strength alone, as in v0.4. This keeps a round short.
- **One question per duel**, and never a question already used in the match.
- **Double attack** (3 or more players): everyone answers; the bonus goes to the best answer as in the table.
- **Crossed attack:** one duel between the two players.
- **Draxen's spell** happens before the duels (it changes orders); the duel list is made after it.
- **Pass-the-phone prototype:** each player in the duel answers in turn with the phone hidden from the others, and the time is measured from when that player taps "ready".

## 2. Capital walls

- Each capital starts with **3 walls** (and keeps the free level-1 fort).
- When an attacker **wins** a battle at a capital that still has walls, the defending army is lost as usual, but **one wall breaks** and the capital is **not** captured: the attacking army stays in the governorate it came from.
- When the capital has **0 walls**, the next won attack captures it.
- **When a capital falls:** the attacker takes half of the owner's resources (as in v0.4), **and every governorate of that owner with 0 or 1 unit joins the attacker**. The owner picks a new capital, which has 1 wall.
- **Repair:** 1 wall for 4 defence, at most one per round, up to 3.
- Walls are visible to everyone (small towers on the capital).

The fall of a capital is the big moment of the game, as when a castle falls in trivia conquest games, but the player is not out at once.

## 3. Governorate value

Each governorate gets a **value** from 1 to 3, based on its real population (2024 census, Wikipedia "Governorates of Tunisia"; data in PR #31):

| Value | Governorates |
| --- | --- |
| 3 (rich, 550,000 people or more) | Tunis, Sfax, Nabeul, Sousse, Ben Arous, Ariana, Kairouan, Bizerte, Monastir |
| 2 (300,000 to 550,000) | Médenine, Kasserine, Sidi Bouzid, Mahdia, Jendouba, Manouba, Gabès, Gafsa, Béja |
| 1 (poor, under 300,000) | Le Kef, Siliana, Zaghouan, Kébili, Tataouine, Tozeur |

**Income each round** (replaces the fixed +2 attack):

- Attack = 1 + (sum of the values of your governorates ÷ 2, rounded down).
- Defence = +2, as now.
- Example: 4 governorates of value 3, 2, 2, 1 → 1 + 8 ÷ 2 = **5 attack**.

**Recruiting:** each governorate can recruit at most **its value** of units per round (Tunis 3, Tozeur 1). Korrik's free recruitment ignores this limit.

**Upkeep** goes up to match the higher income: **1 attack per 5 units** (was 1 per 10).

The south is poor but large and often mountains or desert: good for defence, bad for money. Greater Tunis is rich but small and hard to hold.

## 4. Growth and war damage

- **Growth:** a governorate that was not attacked for **4 rounds in a row** gains +1 value, up to **4**. Peace makes you richer.
- **War damage:** a captured governorate loses 1 value (minimum 1).
- Value is shown on the map as a small number or houses on each governorate.

## 5. Morale

Each player has morale, starting at **100%**, between **80% and 110%**. It multiplies the strength of all their armies.

| Event | Morale |
| --- | --- |
| Battle won | +5% |
| Battle lost | −5% |
| Capital wall broken | −5% |
| Capital lost | −10% |
| Upkeep not paid (units removed) | −10% |
| Round with no battle lost | +2% (back toward 100%, never above it this way) |

The traitor penalty from v0.4 (−10% strength for 2 rounds) stays as it is.

## 6. Alliances

On top of the 3-round non-aggression pact:

- An **alliance** is proposed and accepted like a pact, and lasts until one side breaks it.
- Allies **share vision** (fog of war is lifted on each other's governorates and their neighbours) and can **move armies through** each other's governorates (not stay there).
- A player can have **one alliance** at a time.
- Breaking an alliance by attacking: the Traitor mark from v0.4, plus −10% morale.
- No new alliances during the Great War. At the end there is still one winner.
- **Gifts:** any player can send resources to any other player during planning (v0.4 only allowed it when signing a pact).

## 7. Home-ground questions

- About 1 duel in 3 uses a question **about the governorate being fought over** (its history, a famous place, a famous dish, a famous person).
- This needs a new optional field in the question format: `governorate?: string` (a governorate `id`): PR #28.
- 120 such questions, 5 per governorate, are in PR #29. They also work as normal questions if v0.5 is refused.

## 8. Two modes

| | Quick match | Campaign |
| --- | --- | --- |
| Length | 20 min of war, about 15 rounds (as now) | Several days, 40 to 60 rounds |
| Planning | 40 s | Up to 12 h; the round resolves when everyone has sent orders |
| Duels | Live, 10 s | The question is answered when the player opens the round (server timing) |
| Win | Most governorates at the end | 16 governorates, or the most after the last round |
| When | Prototype now | After online play (stage 7) |

The prototype only builds the quick match.

## Question count

A quick match now needs about 12 (split) + 15 (round) + up to 45 (duels) = about **70 questions**. A bank of 600 gives about 8 matches without repeats. The bank target should go up to **1,200**.

## What this means for the engine (for Sadok)

Most of the engine stays. My estimate:

| Engine part | Change |
| --- | --- |
| `battle.ts` | Two more inputs to the strength: a duel bonus and morale, like the existing hero and terrain terms |
| `round.ts` / `match.ts` | A new `duels` phase between `reveal` and `resolution`: build the duel list from the orders, take the answers, give the bonuses |
| Capital | Walls counter, capture only at 0 walls, governorates with 0 or 1 unit join the attacker |
| Economy (#5) | Income from value, recruit limit per governorate, upkeep 1 per 5, growth and war damage |
| Players | A morale number and its events |
| Pacts (#6) | Alliance type, shared vision in `viewFor`, moves through an ally |

Data (Yusf's part, already prepared): the `value` field for each governorate (draft PR #31), the optional `governorate` field for questions (PR #28), and 120 home-ground questions (PR #29).

## Suggested order, if agreed

1. Merge the open PRs first (#19, #20, #21, #22, #23), so nothing already done is lost.
2. Data format PR: `value` for governorates, `governorate` for questions, the duel phase, walls and morale in the state.
3. Engine issues: duels, capital walls, value and growth, morale, alliances.
4. UI issues: duel screen, walls and value on the map, morale, alliances.
5. Test matches, then tune the numbers.

## Open questions for Sadok

- [ ] Duel bonus +30% / +10%: too strong, or too weak?
- [ ] At most 3 duels per round: right number?
- [ ] Should governorates with 0 or 1 unit join the attacker when a capital falls, or is that too harsh?
- [ ] Income from value: does it make the rich players run away with the game? Upkeep 1 per 5 is meant to stop that.
- [ ] Walls: is 3 right for a 20-minute match, or should the quick match use 2?
- [ ] Should heroes affect duels (for example Draxen gets 3 more seconds)? This proposal keeps the heroes exactly as in v0.4.
