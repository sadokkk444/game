# Art (Stage 5, #96)

Concept art and screen mockups by Yusf, in realistic fantasy style (`docs/design-v0.5.md`, "Art"). The images are compressed JPG copies (quality 82); Yusf keeps the full-size PNG files.

## Concept art (`concept/`)

| File | What |
|---|---|
| `heroes/<hero>.jpg`, `heroes/<hero>-sheet.jpg` | The 6 heroes: Veyra, Korrik, Draxen, Brakka, Tivor, Mirell. A portrait and a sheet for each. |
| `units.jpg` | Infantry, archer, cavalry from 3 sides, in the 6 player colours (red, blue, gold, green, purple, orange), with a banner for each colour. |
| `buildings.jpg` | Fort level 1, fort level 2, depot, watchtower: a 3/4 view and a top-down map icon each. |
| `icons.jpg` | Capital flag, army sizes (small, medium, large), phantom army, hero marker, value coins 1–3, attack, defence, dig in, spell, battle, conquered flag. |

## Screen mockups (`mockups/`, landscape)

`1-home`, `2-waiting-room`, `3-split-question`, `4-split-pick`, `5-planning`, `6-reveal`, `7-battle`, `8-end-of-match`.
`inspiration-city-screen.jpg` is only for the look (the frame, the buttons). Its city building, wood and stone, shop, quests and alliances are **not** part of this game.

## To fix in the next version

1. **The map:** only `4-split-pick` has the real shape of Tunisia and its real terrain (green north, desert south). The other screens show an invented island: use the Tunisia map everywhere.
2. **Numbers from the real rules:**
   - attack and defence are small numbers (about 10 to 40), not "Attack Gold 2,450";
   - the war is a 20-minute timer with a round number, not "Round 2 / 5";
   - the split has 12 questions, not "Question 1 / 5";
   - armies are 1 to 10 soldiers, so losses are not "−120".
3. **Orders (planning):** there is no "Defend" order, because an army with no order defends. The orders are attack, move, recruit, build (fort, depot, watchtower), phantom army and spell.
4. **Reveal:** no "Continue" button; the reveal ends after 10 seconds.
5. **Waiting room:** heroes taken by another player are greyed out, not locked with a padlock, which looks like something to buy.
6. **Split pick:** the "Picking order" list shows players, not governorates.
7. **Banners:** every player has the same fleur-de-lis, a French symbol. Each player could have their own emblem that fits Tunisia (crescent, palm, olive branch, tower...).

## Still missing

- The terrain map of Tunisia alone: no players, no borders, no text.
- At least one screen in Arabic, to check right to left (the Arabic letters drawn by image tools are placeholders).
