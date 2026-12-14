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
| draxen | 662 | 187 | **28%** | 25% | 6.4 | 14.0 | 0.0 |
| korrik | 668 | 187 | **28%** | 25% | 6.4 | 14.6 | 1.9 |
| mirell | 689 | 190 | **28%** | 25% | 6.5 | 14.7 | 1.8 |
| veyra | 644 | 153 | **24%** | 25% | 5.9 | 13.6 | 1.9 |
| tivor | 671 | 150 | **22%** | 25% | 5.4 | 12.9 | 1.4 |
| brakka | 666 | 133 | **20%** | 25% | 5.4 | 12.8 | 1.7 |

| Style | Seats | Wins | Win rate | Fair share | Final governorates | Captures | Spells |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| aggressive | 1364 | 427 | **31%** | 25% | 6.9 | 19.6 | 1.5 |
| balanced | 1343 | 415 | **31%** | 25% | 6.9 | 13.7 | 1.5 |
| defensive | 1293 | 158 | **12%** | 25% | 4.1 | 7.7 | 1.4 |

| Seat | Seats | Wins | Win rate | Fair share | Final governorates | Captures | Spells |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 1000 | 218 | **22%** | 25% | 5.8 | 13.7 | 1.5 |
| 2 | 1000 | 252 | **25%** | 25% | 6.1 | 13.7 | 1.5 |
| 3 | 1000 | 276 | **28%** | 25% | 6.4 | 14.2 | 1.4 |
| 4 | 1000 | 254 | **25%** | 25% | 5.7 | 13.4 | 1.4 |

## Why

- A leader after the split wins 44% of matches; a leader after round 3, 64%.
- The single leader changes 2.3 times a match.
- 55.1 captures a match; 19% of them in the Great War.
- The winner lost their capital in 21% of matches; 0.6 players a match become rebels.
- 0% of matches end in a tie decided by a number question.

