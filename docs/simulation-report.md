# Simulation: 1000 matches, seed s1, 4 players

1000 bot matches with 4 easy bots, heroes rotated and styles drawn at random. Made with `npm run simulate -- --matches 1000 --seed s1`; run it again after a rule change.

## Flags

- None: no hero or style above 60%, and matches last 15 to 25 minutes.

## Match length

Mean 23.0 min (10% 22.7, median 23.0, 90% 23.3); 100% last 15 to 25 minutes; 18.0 rounds on average.

- 4 players: 1000 matches, 23.0 min

## Who wins

| Hero | Seats | Wins | Win rate | Fair share | Final governorates | Captures | Spells |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| draxen | 662 | 190 | **29%** | 25% | 6.5 | 13.6 | 0.0 |
| mirell | 689 | 197 | **29%** | 25% | 6.7 | 14.3 | 1.8 |
| korrik | 668 | 170 | **25%** | 25% | 6.1 | 14.0 | 1.9 |
| veyra | 644 | 158 | **25%** | 25% | 5.9 | 13.1 | 1.9 |
| tivor | 671 | 147 | **22%** | 25% | 5.5 | 12.5 | 1.5 |
| brakka | 666 | 138 | **21%** | 25% | 5.3 | 12.1 | 1.7 |

| Style | Seats | Wins | Win rate | Fair share | Final governorates | Captures | Spells |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| balanced | 1343 | 415 | **31%** | 25% | 6.9 | 13.4 | 1.5 |
| aggressive | 1364 | 409 | **30%** | 25% | 6.5 | 18.4 | 1.5 |
| defensive | 1293 | 176 | **14%** | 25% | 4.5 | 7.7 | 1.4 |

| Seat | Seats | Wins | Win rate | Fair share | Final governorates | Captures | Spells |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 1000 | 216 | **22%** | 25% | 5.8 | 13.0 | 1.5 |
| 2 | 1000 | 261 | **26%** | 25% | 6.1 | 13.5 | 1.5 |
| 3 | 1000 | 261 | **26%** | 25% | 6.1 | 13.5 | 1.4 |
| 4 | 1000 | 262 | **26%** | 25% | 5.9 | 13.1 | 1.5 |

## Why

- A leader after the split wins 48% of matches; a leader after round 3, 63%.
- The single leader changes 2.2 times a match.
- 53.1 captures a match; 19% of them in the Great War.
- The winner lost their capital in 19% of matches; 0.6 players a match become rebels.
- 0% of matches end in a tie decided by a number question.

