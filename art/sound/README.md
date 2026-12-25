# The game's sounds

Every music track and sound the game needs (#106), written from `docs/design-v0.5.md`, the screens and the server's messages in `docs/data-format.md`. All of the first version is made, and the app has a player for it: see "How the app plays them".

**Style:** epic orchestral medieval fantasy: drums, horns, strings, real wood, metal and stone. Not cartoon, no electronic beeps. No voices and no words, so the same files work in Arabic and English.

**First version** = needed for the friends' test (around 8 January 2027). **Later** = nice to have, or for parts that don't exist yet.

## Music

Every track is a loop with no audible join, except the two endings. The name is the file's name.

| Name | Where | How it feels | Length | When |
|---|---|---|---|---|
| `music-home` | Home screen and waiting room | Proud and calm: strings, a slow horn | 90 s | First version |
| `music-question` | The split's questions, the round question, the tie-break | Quiet and tense: low strings, a soft pulse. Must not disturb reading | 30 s | First version |
| `music-planning` | Picking lands, choosing the capital, planning, orders revealed | Thinking before a battle: soft drums, low strings | 80 s | First version |
| `music-battle` | The round's battles | Strong drums and brass | 40 s | First version |
| `music-great-war` | The last 3 minutes. Replaces the planning and battle music | Bigger and faster, full orchestra, choir without words | 90 s | First version |
| `music-victory` | You won | Triumph: brass and bells. Plays once | 8 s | First version |
| `music-defeat` | Someone else won | Sad but noble: a low horn, strings. Plays once | 8 s | First version |
| `music-city` | The player's city (Stage 7) | Warm and peaceful: lute, flute | 90 s | Later |

## Sounds

### Buttons

| Name | When it plays | What we hear | Length | When |
|---|---|---|---|---|
| `ui-tap` | Any normal button | Soft wooden click | 0.1 s | First version |
| `ui-confirm` | A big choice: start the match, take a land, make it my capital, I'm done | Heavy metal seal pressed | 0.4 s | First version |
| `ui-back` | Back, cancel, remove an order | Softer, lower click | 0.1 s | First version |
| `ui-error` | An order or an action is refused | Short dull thud, not aggressive | 0.3 s | First version |
| `ui-notice` | Connection lost or back, a player is away or back | Small low bell | 0.5 s | First version |

### Room

| Name | When it plays | What we hear | Length | When |
|---|---|---|---|---|
| `room-join` | A player comes in | Wooden door opens, a step | 0.7 s | First version |
| `room-leave` | A player leaves | Door closes | 0.6 s | Later |
| `hero-pick` | You pick a hero | Sword half drawn, a short glow | 0.8 s | First version |
| `chat` | A quick-chat message arrives | Small parchment flick | 0.3 s | First version |
| `match-start` | The match starts | War horn and one big drum | 2.5 s | First version |

### Questions

| Name | When it plays | What we hear | Length | When |
|---|---|---|---|---|
| `question-show` | A question appears | Parchment unrolls | 0.6 s | First version |
| `answer-lock` | You send your answer | Wax seal stamp | 0.3 s | First version |
| `timer-tick` | Each of the last 5 seconds of a question, and of planning | Wooden clock tick | 0.1 s | First version |
| `time-up` | The time is over and you sent nothing | One low gong | 0.8 s | First version |
| `answer-right` | Your answer was right | Bright bells going up | 0.8 s | First version |
| `answer-wrong` | Your answer was wrong | Two low notes going down, soft | 0.6 s | First version |

### Lands and capital

| Name | When it plays | What we hear | Length | When |
|---|---|---|---|---|
| `your-turn` | It's your turn to pick a land | Short friendly horn | 0.8 s | First version |
| `land-tap` | You tap a land on the map | Soft touch on stone | 0.15 s | First version |
| `land-taken` | A land gets an owner in the split | Flag planted in the ground, cloth in the wind | 0.8 s | First version |
| `capital-reveal` | All capitals are shown | Castle gate opens, a drum roll | 2 s | First version |

### Planning

| Name | When it plays | What we hear | Length | When |
|---|---|---|---|---|
| `planning-start` | Planning begins | Map spread on a table, soft horn | 1.2 s | First version |
| `order-army` | You order an army, or a phantom army, to go to a land | Short march, armour | 0.6 s | First version |
| `order-recruit` | You recruit a unit | Sword on shield | 0.4 s | First version |
| `order-build` | You build a fort, a depot or a watchtower | Two hammer hits on stone | 0.6 s | First version |
| `order-spell` | You choose to cast your hero's spell | Magic gathers, quiet | 0.7 s | First version |
| `pact-offer` | A player offers you a pact | Letter and quill | 0.7 s | Later |

### The round's battles

| Name | When it plays | What we hear | Length | When |
|---|---|---|---|---|
| `orders-reveal` | The orders are shown | Big drum, war horn far away | 1.5 s | First version |
| `march` | Armies move on the map | Many feet, drums. A loop | 3 s | First version |
| `battle` | Two armies fight | Swords, shields, shouts without words | 2.5 s | First version |
| `battle-arrows` | A battle with archers, on top of `battle` | Bows, arrows flying | 1 s | Later |
| `battle-cavalry` | A battle with cavalry, on top of `battle` | Horses galloping, a neigh | 1.5 s | Later |
| `battle-won` | You won a battle | Short proud brass | 1 s | First version |
| `battle-lost` | You lost a battle | Short falling horn | 1 s | First version |
| `land-captured` | A land changes owner | Stone cracks, a flag goes up | 1.2 s | First version |
| `capital-fell` | A capital falls | A tower falls down, a deep bell | 2.5 s | First version |
| `region-done` | Someone owns a whole region | Short choir and bells | 1.5 s | First version |
| `hero-wounded` | A hero is wounded | Metal falls on stone | 1 s | First version |
| `traitor` | A player betrays a pact | Knife drawn, one dark low note | 1.2 s | First version |
| `pact-signed` | Two players sign a pact | Two seals stamped, a warm chord | 1 s | First version |
| `rebel` | A player loses every land and becomes a rebel | Torn flag, a lonely drum | 1.5 s | First version |
| `coins` | You receive your income, or the spoils of a defence | A few heavy coins | 0.6 s | First version |
| `units-leave` | You can't pay upkeep and lose units | Weapons dropped, steps going away | 1 s | Later |
| `great-war` | The last 3 minutes begin | Three war horns, thunder | 4 s | First version |

### The six spells

Played when everyone sees the spell in the round's results.

| Name | Spell | What we hear | Length | When |
|---|---|---|---|---|
| `spell-veyra` | Sees two lands' secret orders | A whisper of glass, an airy shimmer | 1.5 s | First version |
| `spell-korrik` | 3 free infantry | War drum, soldiers land together | 1.5 s | First version |
| `spell-draxen` | Changes an order after the reveal | Heavy chess piece slides and hits the board | 1.5 s | First version |
| `spell-brakka` | A land can't be captured | Deep warm hum, a shield closes | 1.5 s | First version |
| `spell-tivor` | Destroys a fort level | Machine charges, a punch breaks stone | 1.5 s | First version |
| `spell-mirell` | Half of the fallen units come back | Sand flows backwards, soft bells | 1.5 s | First version |

### Background, later

| Name | Where | What we hear | Length | When |
|---|---|---|---|---|
| `ambience-map` | Under the map | Sea, light wind, far birds. A loop | 30 s | Later |

### The heroes' voices

When a player picks a hero, the hero says their line, right after `hero-pick`. Yusf chose the lines and made the voices (2026-12-25).

| Hero | File | Line (English) | Line (Arabic, no voice yet) |
|---|---|---|---|
| Korrik | `korrik-en` | Iron does not apologize. | الحديد لا يعتذر. |
| Draxen | `draxen-en` | The word comes before the sword. | الكلمة تسبق السيف. |
| Brakka | `brakka-en` | Our gate does not open twice. | بابنا لا يُفتح مرتين. |
| Veyra | `veyra-en` | We hear you before you speak. | نسمع قبل أن تتكلم. |
| Tivor | `tivor-en` | We build what breaks you. | نبني ما يهدمكم. |
| Mirell | `mirell-en` | Patience buys everything. | الصبر يشتري كل شيء. |

- One hero speaks at a time: the next one cuts the last one short. The music goes down while they speak, and the sounds switch makes them silent.
- Until the Arabic voices exist, the English one is heard in both languages.
- **Where they come from:** ElevenLabs text to speech, on a paid plan, says Yusf (2026-12-25). Trimmed and made equally loud (Veyra's was very quiet, Brakka's very loud).
- **A new hero, or Arabic:** put `<hero>-en.ogg` or `<hero>-ar.ogg` in `unity/Assets/Art/Sound/Heroes/`, mono, 44.1 kHz, then **Game → Sound → Collect Sounds**.

## Events that share a sound

- `rebel-returned` plays `land-captured`; `spoils` plays `coins`; `upkeep-removed` is silent until `units-leave` exists.
- "I'm done" plays `ui-confirm`; changing orders again plays `ui-back`.
- A new capital after losing one plays `ui-confirm`.
- A room or matchmaking countdown plays `timer-tick` in its last 5 seconds.

## Rules

- **A sound never gives away a secret.** Until the round's results, a player only hears their own orders. A phantom army sounds exactly like a real one, for its owner's neighbours too.
- **Not everything at once.** At most 4 sounds together, and the same sound at most once every 0.1 s: ten battles must not become noise. `capital-fell`, `great-war` and the endings come first.
- **Your own battles are louder;** other players' battles play at half volume.
- **Music goes down** while a question is on screen (`music-question` is made quieter than the others), and for a moment under `capital-fell` and `great-war`.
- **Two switches in the settings:** music and sounds. The game must be fully playable without sound: every sound goes with something visible.

## How the app plays them

The player is in `unity/Assets/UI/Sound/`. It makes itself when the app starts, so nothing has to be put in a scene, and it keeps the rules above by itself. The screens only say what happens (the assembly is `Game.Sound`):

```csharp
using Game.Sound;

GameSound.Play(Sfx.UiTap);                          // Sfx.AnswerRight is answer-right.ogg
GameSound.Play(Sfx.Battle, GameSound.Others);       // another player's battle, half as loud
GameSound.PlaySpell("tivor");                       // a hero's spell, by the hero's id
GameSound.PlayHero("korrik");                       // the hero says their line: with Sfx.HeroPick, when you pick one
GameSound.Loop(Sfx.March);                          // while armies walk
GameSound.StopLoop();
GameSound.Music(Track.Planning);                    // changes softly; asking again for the same one does nothing
GameSound.Music(null);                              // silence
GameSound.MusicOn = false;                          // the two switches of the settings, kept on the phone
GameSound.SoundsOn = false;
```

The music for each `Step` of the game client:

| Step | Music |
|---|---|
| `Home`, `Room` | `Track.Home` |
| `SplitQuestion`, `RoundQuestion` | `Track.Question` |
| `SplitPick`, `Capital`, `Planning`, `Reveal`, `RoundEnd` | `Track.Planning`, or `Track.GreatWar` in the last 3 minutes |
| `Resolution` | `Track.Battle`, or `Track.GreatWar` in the last 3 minutes |
| `MatchOver` | `Track.Victory` if the player won, or else `Track.Defeat`: once, then silence |

- Call `Play` when something happens, not each time a screen is drawn again: a screen's `Refresh` runs many times.
- Everything may be called with the switches off: it is just silent.
- **A new sound:** put the file in `unity/Assets/Art/Sound/`, add its name to `Sfx` or `Track` in `Sounds.cs`, then **Game → Sound → Collect Sounds**. A test fails when one of the three is missing.
- **To hear it without playing a match:** the test `Game.Sound.Tests.SoundPlayTests.ARoundByEar` records a short round in `unity/Logs/Sound/round.wav`. `TheHeroesByEar` does the same for the six heroes, in `heroes.wav`. They run only when asked, in play mode.
- Two starting values, to tune by ear on a phone: the music plays at half volume under the sounds, and goes down to about a third of that under `capital-fell` and `great-war` (`SoundPlayer.cs`).

## Files

- In Unity: `unity/Assets/Art/Sound/<name>.ogg`, 44.1 kHz, sounds in mono, music in stereo. `art/sound/build.py` makes them.
- No silence at the start of a file, so a tap is heard at once. All sounds of a group (buttons, normal, big moments) are equally loud.
- Import settings: sounds are unpacked in memory when loaded, so they start at once; music is streamed.
- All together under about 12 MB in the app.
- For each file we write here where it comes from and its licence. Only sounds we made, or whose licence allows a commercial game.

## How they are made

Yusf listened to 3 test sounds made with ElevenLabs Sound Effects v3 (a right answer, a battle, the Great War) and likes the style (2026-12-25), but then chose free packs instead (next section). `prompts.json` has the prompt and length of all 44 sounds of the first version.

**Licence, as read on ElevenLabs' own pages on 2026-12-25:**
- **Free plan:** no commercial use. The 3 test sounds were made on it, so they are not in the project and must be made again.
- **Paid plans, from Starter:** commercial use, games included, and what was made during the subscription may be used forever, also after cancelling ([help page](https://elevenlabs.io/docs/help-center/account/general/what-happens-to-my-content-after-my-subscription-ends), [sound effects terms](https://elevenlabs.io/sound-effects-terms)). The sounds may only be used inside something bigger, such as the game: never sold or shared as separate sound files.
- **Music:** the [music terms](https://elevenlabs.io/music-terms) leave "Studio Games" out of the normal plans, but a small game is an "Indie Game" (under $500,000 earned by the game in all, and under $1,000,000 a year for its developer) and isn't one. We read this as allowed on Starter; the page doesn't say it in those exact words. If the game ever earns more, the music needs a bigger plan within 60 days.

Our repository is public, so the sound files in it can be downloaded one by one. Ask ElevenLabs if that is fine, or keep them out of it, before adding any.

## Where the sounds come from: free CC0 packs

Yusf chose free sounds instead of a paid plan (2026-12-25), so the prompts above are only a fallback. We take only **CC0** files: commercial games are allowed, no credit is needed, and they may be in our public repository. Each page below said CC0 when checked on 2026-12-25; that is the word of the person who uploaded it. **Downloaded the same day; the 51 files made from them are in the game's project: Yusf listened to all of them and said they're all good (2026-12-25).**

| Pack (opengameart.org/content/...) | By | Size | For |
| --- | --- | --- | --- |
| `50-rpg-sound-effects` | Kenney | 0.7 MB | Steps, cloth, metal, coins, doors, book |
| `interface-sounds` | Kenney | 0.8 MB | Buttons, notices, right and wrong answer |
| `85-short-music-jingles` | Kenney | 1.1 MB | Battle won and lost, your turn |
| `rpg-sound-pack` | artisticdude | 12.5 MB | Swords drawn, coins, magic, battle |
| `80-cc0-rpg-sfx` | rubberduck | 1.8 MB | Blades, chains, stones, spells |
| `100-cc0-sfx` | rubberduck | 2.9 MB | Bells, gong, metal |
| `100-cc0-sfx-2` | rubberduck | 2.4 MB | Steps, stones |
| `75-cc0-breaking-falling-hit-sfx` | rubberduck | 1.6 MB | Walls and towers falling |
| `100-cc0-metal-and-wood-sfx` | rubberduck | 2.0 MB | Hammers, wood, gates |
| `20-sword-sound-effects-attacks-and-clashes` | StarNinjas | 0.2 MB | Battle |
| `crowd-shoutingspeaking-ambience` | StarNinjas | 0.3 MB | Shouts in the battle |
| `10-book-page-flips` | StarNinjas | 0.1 MB | Parchment, chat |
| `magic-spell-sfx` | JaggedStone | 0.3 MB | Spells |
| `horde-war-drums-loop` | William Hector | 3.9 MB | Drums: march, orders revealed, Great War |
| `their-coming-generic-horn-sound` | StumpyStrust | 0.2 MB | Horns: match start, Great War |
| `clock-tick-0`, `pleasing-bell-sound-effect`, `hammer-on-anvil`, `iron-door` | IgnasD, Spring Spring, themightyglider (the last two) | 0.2 MB | Timer, bell, building, castle gate |

| Music | Track | By | Size |
| --- | --- | --- | --- |
| `music-home` | `fantasy-orchestral-theme` | Joth | 3.8 MB |
| `music-planning` | `war-theme` (version 2) | Spring Spring | 6.9 MB |
| `music-battle` | `battle-theme-a` | cynicmusic | 3.3 MB |
| `music-great-war` | `determined-pursuit-epic-orchestra-loop` | Emma_MA | 19.1 MB |
| `music-victory`, `music-defeat` | `medieval-victory-theme`, `medieval-defeat-theme` | RandomMind | 1.2 MB |
| `music-question` | A quiet part of `node/153572` (War Horns) | Eldritch Grim | 2.0 MB |

`build.py` cuts and mixes them into our 44 sounds and 7 music tracks: `python art/sound/build.py <packs folder> <output folder> [name ...]`. The packs (about 65 MB) are not in the repository: download them from the pages above, one folder per page, zip files unpacked, with the page's name as the folder's name. A few bells, wooden notes and chords are made by the script itself. It also makes all sounds of a group equally loud, and adds overtones to the low drums and horns, because small phone speakers can't play very low notes.

- `region-done`, `march`, `capital-fell` and `spell-mirell` have no ready file, so they are built from several others. `region-done` has no real choir.
- `music-question` is a quiet 14 second part of War Horns, in place of a real match.
- `music-battle` is the whole track with its own ending, then again from the start: it has no place where a loop wouldn't be heard.

**Not used:** anything CC-BY or CC-BY-SA, `church-bell` (CC-BY-SA), the remix of Determined Pursuit (`node/192064`, GPL), and Freesound files whose licence we didn't see.
