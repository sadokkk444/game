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
| draxen | 662 | 254 | **38%** | 25% | 7.8 | 16.0 | 0.0 |
| mirell | 689 | 181 | **26%** | 25% | 6.4 | 15.4 | 1.8 |
| korrik | 668 | 163 | **24%** | 25% | 6.0 | 15.0 | 1.9 |
| veyra | 644 | 139 | **22%** | 25% | 5.3 | 13.6 | 1.9 |
| brakka | 666 | 137 | **21%** | 25% | 5.3 | 13.3 | 1.7 |
| tivor | 671 | 126 | **19%** | 25% | 5.2 | 13.2 | 1.4 |

| Style | Seats | Wins | Win rate | Fair share | Final governorates | Captures | Spells |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| aggressive | 1364 | 500 | **37%** | 25% | 7.5 | 20.7 | 1.5 |
| balanced | 1343 | 404 | **30%** | 25% | 6.9 | 14.4 | 1.5 |
| defensive | 1293 | 96 | **7%** | 25% | 3.6 | 7.9 | 1.4 |

| Seat | Seats | Wins | Win rate | Fair share | Final governorates | Captures | Spells |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 1000 | 227 | **23%** | 25% | 5.7 | 14.2 | 1.5 |
| 2 | 1000 | 258 | **26%** | 25% | 6.0 | 14.4 | 1.5 |
| 3 | 1000 | 273 | **27%** | 25% | 6.3 | 14.7 | 1.4 |
| 4 | 1000 | 242 | **24%** | 25% | 5.9 | 14.4 | 1.5 |

## Why

- A leader after the split wins 44% of matches; a leader after round 3, 60%.
- The single leader changes 2.3 times a match.
- 57.7 captures a match; 20% of them in the Great War.
- The winner lost their capital in 27% of matches; 0.5 players a match become rebels.
- 0% of matches end in a tie decided by a number question.

