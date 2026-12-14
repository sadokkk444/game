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
| draxen | 662 | 238 | **36%** | 25% | 7.5 | 15.6 | 0.0 |
| mirell | 689 | 189 | **27%** | 25% | 6.4 | 14.8 | 1.8 |
| korrik | 668 | 171 | **26%** | 25% | 6.1 | 14.9 | 1.9 |
| veyra | 644 | 147 | **23%** | 25% | 5.7 | 13.8 | 1.9 |
| brakka | 666 | 135 | **20%** | 25% | 5.3 | 13.2 | 1.7 |
| tivor | 671 | 120 | **18%** | 25% | 5.0 | 13.1 | 1.4 |

| Style | Seats | Wins | Win rate | Fair share | Final governorates | Captures | Spells |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| aggressive | 1364 | 465 | **34%** | 25% | 7.3 | 20.4 | 1.5 |
| balanced | 1343 | 414 | **31%** | 25% | 6.9 | 14.3 | 1.5 |
| defensive | 1293 | 121 | **9%** | 25% | 3.6 | 7.7 | 1.4 |

| Seat | Seats | Wins | Win rate | Fair share | Final governorates | Captures | Spells |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 1000 | 228 | **23%** | 25% | 5.8 | 14.1 | 1.5 |
| 2 | 1000 | 251 | **25%** | 25% | 6.1 | 14.2 | 1.5 |
| 3 | 1000 | 279 | **28%** | 25% | 6.4 | 14.6 | 1.4 |
| 4 | 1000 | 242 | **24%** | 25% | 5.8 | 14.0 | 1.5 |

## Why

- A leader after the split wins 43% of matches; a leader after round 3, 63%.
- The single leader changes 2.2 times a match.
- 56.9 captures a match; 19% of them in the Great War.
- The winner lost their capital in 25% of matches; 0.7 players a match become rebels.
- 0% of matches end in a tie decided by a number question.

