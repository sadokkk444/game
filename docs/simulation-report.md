# Simulation: 1000 matches, seed s1, 4 players

1000 bot matches with 4 easy bots, heroes rotated and styles drawn at random. Made with `npm run simulate -- --matches 1000 --seed s1`; run it again after a rule change. Last run with the 600-question bank (#78).

## Flags

- None: no hero or style above 60%, and matches last 15 to 25 minutes.

## Match length

Mean 23.0 min (10% 22.7, median 23.0, 90% 23.3); 100% last 15 to 25 minutes; 18.0 rounds on average.

- 4 players: 1000 matches, 23.0 min

## Who wins

| Hero | Seats | Wins | Win rate | Fair share | Final governorates | Captures | Spells |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| mirell | 689 | 211 | **31%** | 25% | 7.0 | 14.6 | 1.8 |
| draxen | 662 | 193 | **29%** | 25% | 6.2 | 13.4 | 0.0 |
| tivor | 671 | 162 | **24%** | 25% | 5.8 | 13.2 | 1.5 |
| korrik | 668 | 160 | **24%** | 25% | 6.1 | 13.8 | 1.9 |
| veyra | 644 | 142 | **22%** | 25% | 5.6 | 13.1 | 1.9 |
| brakka | 666 | 132 | **20%** | 25% | 5.4 | 12.5 | 1.7 |

| Style | Seats | Wins | Win rate | Fair share | Final governorates | Captures | Spells |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| balanced | 1343 | 429 | **32%** | 25% | 7.0 | 13.4 | 1.5 |
| aggressive | 1364 | 430 | **32%** | 25% | 6.7 | 19.0 | 1.5 |
| defensive | 1293 | 141 | **11%** | 25% | 4.3 | 7.5 | 1.5 |

| Seat | Seats | Wins | Win rate | Fair share | Final governorates | Captures | Spells |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 1000 | 244 | **24%** | 25% | 5.9 | 13.0 | 1.5 |
| 2 | 1000 | 228 | **23%** | 25% | 5.8 | 13.4 | 1.5 |
| 3 | 1000 | 265 | **27%** | 25% | 6.2 | 13.6 | 1.4 |
| 4 | 1000 | 263 | **26%** | 25% | 6.1 | 13.7 | 1.5 |

## Why

- A leader after the split wins 46% of matches; a leader after round 3, 66%.
- The single leader changes 2.2 times a match.
- 53.7 captures a match; 19% of them in the Great War.
- The winner lost their capital in 20% of matches; 0.5 players a match become rebels.
- 0% of matches end in a tie decided by a number question.

## Bot levels (#97)

Three levels: easy (the bots above), normal and hard; what each does is in `decisions.md`. Made with `npm run simulate -- --matches 1000 --seed s1 --levels easy,normal,hard`, which draws a level for each seat (4 bots), and the same with `--seed s2`, `--levels normal` and `--levels hard`.

Mixed levels, 1,000 matches each (fair share 25%):

| Level | Win rate, seed s1 | Win rate, seed s2 | Final governorates (s1) |
| --- | ---: | ---: | ---: |
| hard | **44%** | **44%** | 9.8 |
| normal | **25%** | **25%** | 6.1 |
| easy | **7%** | **6%** | 2.3 |

What makes the difference (200 matches each, seed `ab`, before normal got counter units): hard bots that answer like easy ones still win 46%, but hard bots that plan like easy ones only 38%. Most of hard's lead is its planning. Normal with only joined attacks did no better than easy once it answered like easy (13% and 12%); counter units are what put it between the two.

Every bot at one level, seed s1, 1,000 matches: no flags, and matches last 22.3 min (normal) and 22.5 min (hard).

- Normal: heroes 21–30% (Draxen highest); styles aggressive 30%, balanced 26%, defensive 18%.
- Hard: heroes 23–28% (Korrik highest); styles aggressive 37%, balanced 30%, defensive **8%**. Among hard bots, defending is weaker still than among easy ones (11–14%).
