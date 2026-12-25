# Shared data format

**Status: agreed in issue #1.** This file is the contract between the rules engine (`prototype/engine/`), the data files (`data/`) and the UI (`prototype/ui/`). Any change needs its own pull request, approved by both owners. Types are written in TypeScript notation; the Unity version will mirror them in C# (how to read the JSON in C#: "For the Unity app", at the end).

## Static data (`data/`)

### Governorates — `data/fantasy/governorates.json`

```ts
type Terrain = 'mountains' | 'desert' | 'plains' | 'coast' | 'forest' | 'swamp' | 'snow';   // (#111) forest, swamp and snow: the fantasy map
// The fantasy map's 8 regions (#106); the app shows their names in Arabic and English.
type RegionId = 'the-heartlands' | 'greenwood' | 'sapphire-coast' | 'frostpeaks'
              | 'southern-sands' | 'northmarch' | 'golden-fields' | 'shadow-hills';

interface Governorate {
  id: string;                 // kebab-case English name, e.g. "eagles-nest"
  name: { ar: string; en: string };
  region: RegionId;
  terrain: Terrain;
  value: 1 | 2 | 3;           // wealth, from the terrain (#106): plains 3; coast and forest 2; mountains, desert, swamp and snow 1
  neighbours: string[];       // ids of governorates sharing a land border
}
```

Example:

```json
{
  "id": "goldfield",
  "name": { "ar": "الحقل الذهبي", "en": "Goldfield" },
  "region": "golden-fields",
  "terrain": "plains",
  "value": 3,
  "neighbours": ["ironcrag", "midvale", "mirefen", "wheatmoor", "riverford", "redsand"]
}
```

The game's map is `data/fantasy/governorates.json` (#106): 30 lands. Neighbour lists must be symmetric (if A lists B, B lists A). `data/check-governorates.mjs` checks this.

### Questions — `data/questions/*.json`

```ts
type Theme = 'history' | 'geography' | 'sport' | 'cooking' | 'culture' | 'science';

interface Question {
  id: string;                 // e.g. "geo-0042"
  theme: Theme;
  kind: 'choice' | 'number' | 'true-false';
  text: { ar: string; en: string };
  options?: { ar: string[]; en: string[] };  // 'choice' only, exactly 4, same order in both languages
  answer: number;             // 'choice': index 0-3 of the right option; 'number': the value; 'true-false': 1 = true, 0 = false
  margin?: number;            // 'number' only: an answer within ±margin counts as correct in the round question
  source: string;             // where the answer was checked (URL or book)
}
```

A `'true-false'` question has no `options` and no `margin`: the UI shows the two buttons "True" / "صحيح" and "False" / "خطأ" itself. The text is a statement, not a question. Time: 8 s. In the split the first correct answer wins; in the round a correct answer counts like a correct choice.

## Match state

The full `MatchState` exists only in the engine and, later, on the server. Phones receive a `PlayerView` (see "Fog of war") and never the full state.

```ts
type UnitType = 'infantry' | 'archer' | 'cavalry';
type HeroId = 'veyra' | 'korrik' | 'draxen' | 'brakka' | 'tivor' | 'mirell';
type Resource = 'attack' | 'defence';
type Phase = 'lobby' | 'split' | 'capital' | 'question' | 'planning'
           | 'reveal'         // after planning, when a Draxen or Veyra spell was declared: see `reveal` below
           | 'resolution' | 'round-end' | 'finished';

type Units = Record<UnitType, number>;

interface Team {
  id: string;
  name: string;
  members: string[];          // player ids
  capital?: string;           // governorate id; in team mode the capital belongs to the team
}

interface Player {
  id: string;
  name: string;
  team?: string;              // team id, team mode only
  hero: HeroId;
  attack: number;             // attack resource
  defence: number;            // defence resource
  bonusTo: Resource;          // where "player's choice" gains go (round question, region, depot); can be changed during planning
  capital?: string;           // governorate id; solo mode only
  controlPoints: number;
  heroAt?: string;            // governorate id where the hero is
  heroWoundedUntilRound?: number;
  spellsUsed: number;         // max 2
  lastSpellRound?: number;    // no spell two rounds in a row
  traitorUntilRound?: number; // the "Traitor" mark: 3 rounds, no new pacts
  weakenedUntilRound?: number;// traitor's −10% strength: 2 rounds
  rebel: boolean;             // true once the player has no governorates
  formerGovernorates: string[]; // every governorate the player has owned; rebel armies appear in one of them
}

interface GovernorateState {
  owner: string | null;       // player id, or null if neutral
  units: Units;               // ready units (maximum 10 in total)
  recruiting: Units;          // recruited this round, ready next round
  fort: 0 | 1 | 2;
  depot: boolean;
  watchtower: boolean;
  protectedUntilRound?: number; // just captured: cannot be attacked
  shieldedRound?: number;       // Brakka's shield: cannot be captured in this round
  dugInRound?: number;          // dug in: its defenders get +8% in this round (its units stayed home last round)
}

interface Pact {
  a: string;                  // player id (team id in team mode)
  b: string;
  untilRound: number;         // the last round the pact covers
}

// A pact offer made in one round; the other player can accept it in the next round only.
interface PactOffer {
  from: string;
  to: string;
  round: number;
  payment?: { attack?: number; defence?: number };   // paid by `from` when the pact is signed
}

interface SplitState {
  questionIndex: number;      // 0 to 11
  pickOrder: string[];        // player ids who pick for the current question, in order
}

interface MatchState {
  matchId: string;
  mode: 'solo' | 'teams';
  round: number;
  phase: Phase;
  phaseEndsAt: number;        // server time, ms
  warEndsAt?: number;         // server time, ms; set when the war starts
  players: Player[];
  teams?: Team[];             // team mode only
  governorates: Record<string, GovernorateState>;
  pacts: Pact[];
  pactOffers?: PactOffer[];   // offers made last round, waiting for an answer this round
  split?: SplitState;         // during the split only
  currentQuestionId?: string; // during the split and the round question
  seedSecret: string;         // random, chosen when the match starts; never sent to phones (see "Engine functions")
}
```

### Answers (server only)

Answers are timed and checked by the server. Phones only send them.

```ts
interface Answer {
  playerId: string;
  questionId: string;
  value: number;              // option index for 'choice', the number for 'number', 1 or 0 for 'true-false'
  receivedAt: number;         // server time, ms
}
```

## Fog of war: what a phone receives

`MatchState` and `RoundResult` exist only in the engine and on the server. Phones only ever receive a `PlayerView` and a `RoundResultView`.

"Visible" below means: the player's own governorates, their team mates', and governorates revealed this round by one of the player's watchtowers (neighbouring governorates) or by Veyra's spell. A watchtower doesn't see into a forest (#111): an enemy forest governorate next to it stays hidden, with only its army's size.

```ts
type ArmySize = 'small' | 'medium' | 'large';   // 1-3, 4-6, 7-10 units

interface GovernorateView {
  owner: string | null;
  units?: Units;              // exact, visible governorates only
  size?: ArmySize;            // estimate for every other governorate with an army
  recruiting?: Units;         // own and team mates' governorates only: units ready next round
  fort?: 0 | 1 | 2;           // hidden buildings are left out
  depot?: boolean;
  watchtower?: boolean;
  protectedUntilRound?: number;
  shieldedRound?: number;     // Brakka's shield, shown to everyone once revealed
  dugInRound?: number;        // visible governorates only
}

// Another player as seen by this player: the fields of Player, with the secret ones optional.
// Enemy resources are secret; an enemy hero's position is shown only where its governorate is visible.
interface PlayerSummary {
  id: string;
  name: string;
  team?: string;
  hero: HeroId;
  attack?: number;            // own and team mates only
  defence?: number;           // own and team mates only
  bonusTo?: Resource;         // own and team mates only
  capital?: string;
  controlPoints: number;
  heroAt?: string;            // own, team mates, or a visible governorate
  heroWoundedUntilRound?: number;
  spellsUsed: number;
  lastSpellRound?: number;
  traitorUntilRound?: number;
  weakenedUntilRound?: number;
  rebel: boolean;
  formerGovernorates: string[];
}

// A move as other players see it. Real moves and phantom armies look the same
// unless the move is visible (watchtower, Veyra).
interface SeenMove {
  type: 'move';
  path: string[];
  size: ArmySize;             // a phantom army always shows as 'large'
  units?: Units;              // visible moves only
  withHero?: boolean;         // visible moves only
  phantom?: true;             // visible moves only: it is a phantom army
}

// Other players' orders as this player sees them at the reveal:
// - moves and phantoms as SeenMove;
// - recruit and build orders only in visible governorates (elsewhere they are left out,
//   since armies and buildings there are hidden);
// - bonus orders never (Player.bonusTo is secret);
// - every other kind of order as the same object as in "Orders": recruit, build, spell,
//   pact-offer, pact-accept, capital, gift, rebel-recruit.
type SeenOrder =
  | Exclude<Order, { type: 'move' } | { type: 'phantom' } | { type: 'bonus' }>
  | SeenMove;

interface SeenOrders {
  playerId: string;
  round: number;
  orders: SeenOrder[];
}

// MatchState as a phone sees it: no seedSecret, and governorates and players through the fog.
interface MatchStateView {
  matchId: string;
  mode: 'solo' | 'teams';
  round: number;
  phase: Phase;
  phaseEndsAt: number;
  warEndsAt?: number;
  greatWarAt?: number;        // server time when the Great War (the last 3 minutes) starts; set with warEndsAt (#97)
  players: PlayerSummary[];   // the same order on every phone, for the whole match (a player's colour is their index)
  teams?: Team[];
  governorates: Record<string, GovernorateView>;   // all 24
  pacts: Pact[];
  pactOffers?: PactOffer[];
  split?: SplitState;
  currentQuestionId?: string;
}

interface PlayerView {
  playerId: string;
  state: MatchStateView;
  myOrders?: PlayerOrders;    // the player's own orders this round
  revealed?: { at: string; orders: SeenOrder[] }[];  // Veyra's spell: orders from 2 enemy governorates, before resolution, phantoms marked
  ranking: Standing[];        // the current ranking, first place first (#97); Standing is in "Online play"
  pickable?: string[];        // governorates this player may choose now (#97): their turn in the split, or the capital choice
}
```

Other players' orders are never part of a `PlayerView` before the reveal, except what Veyra's spell reveals.

## Orders (sent during planning)

Orders are secret: a player only ever sees their own until the reveal.

```ts
type Order =
  | { type: 'recruit';  at: string; unit: UnitType; count: number }
  | { type: 'move';     path: string[]; units: Units; withHero?: boolean }  // path[0] = start; cavalry-only armies may take 2 steps
  | { type: 'build';    at: string; building: 'fort' | 'depot' | 'watchtower' }
  | { type: 'phantom';  from: string; to: string }
  | { type: 'spell';    hero: HeroId; target?: string; targets?: string[]; move?: number }
  // targets: Veyra's 2 enemy governorates. target: Korrik's governorate, or Brakka's (where she stands).
  // move: Tivor's attack, as its index in the player's order list.
  | { type: 'pact-offer';  to: string; payment?: { attack?: number; defence?: number } }
  | { type: 'pact-accept'; from: string }
  | { type: 'capital';  at: string }                          // first choice, or a new capital after losing one
  | { type: 'bonus';    to: Resource }                        // changes Player.bonusTo
  | { type: 'gift';     to: string; attack?: number; defence?: number }   // rebels only
  | { type: 'rebel-recruit'; at: string; units: Units };      // rebels only, up to 5 units, in a former governorate

interface PlayerOrders {
  playerId: string;
  round: number;
  orders: Order[];
}

// Sent during the 'reveal' step by a player whose Draxen spell was declared this round.
interface Redirect {
  playerId: string;
  round: number;
  move: number;               // index, in the player's order list, of one of their own 'move' orders
  path: string[];             // the new path, same start
}
```

A `move` into a governorate the player does not own is an attack.

## Resolution result

```ts
interface BattleSide {
  player: string | null;      // null for a neutral garrison
  strength: number;
  units: Units;               // (#106) the units that fought, before the losses, without the hero
}

interface Battle {
  kind: 'assault'             // an attack on a governorate
      | 'crossed'             // two armies attacking each other across the same border meet on the way
      | 'attackers';          // two attackers of the same governorate fight each other first
  at: string;                 // governorate id; for 'crossed', one end of the border
  from?: string;              // 'crossed' only: the other end of the border
  sides: BattleSide[];
  winner: string | null;
  losses: Record<string, Units>;  // player id -> units lost (a neutral garrison is not listed)
  captured: boolean;
}

type MatchEvent =
  | { type: 'captured'; at: string; by: string; from: string | null }
  | { type: 'capital-fell'; at: string; by: string; owner: string; taken: { attack: number; defence: number } }
  | { type: 'hero-wounded'; player: string; untilRound: number }
  | { type: 'region-completed'; region: RegionId; by: string }
  | { type: 'upkeep-removed'; player: string; removed: Record<string, Units> }  // governorate id -> units removed
  | { type: 'traitor'; player: string; untilRound: number }
  | { type: 'pact-signed'; a: string; b: string; untilRound: number }
  | { type: 'spell'; player: string; hero: HeroId }
  | { type: 'became-rebel'; player: string }
  | { type: 'rebel-returned'; player: string; at: string }
  | { type: 'spoils'; player: string; at: string; attack: number };   // a winning defender's spoils of defence

// Engine and server only.
interface RoundResult {
  round: number;
  revealedOrders: PlayerOrders[];
  redirects: Redirect[];
  battles: Battle[];
  events: MatchEvent[];       // in the order the UI should play them
  newState: MatchState;
}

// What each phone receives after resolution.
interface RoundResultView {
  round: number;
  revealedOrders: SeenOrders[];   // phantoms shown as large moves, as in SeenMove
  battles: Battle[];              // public: strengths, units and losses of armies that fought are shown to everyone
  events: MatchEvent[];
  view: PlayerView;               // viewFor(newState, playerId)
}
```

Battles are public: the armies that fought are seen by everyone at resolution, so their strengths, units and losses are not secret. Armies that did not fight stay hidden.

- What is left of a side after the battle is its `units` less its `losses`; the loser loses them all. A neutral garrison is not in `losses`: when it wins, the share of its units that fell is about the attacker's strength divided by its own.
- When two attackers fight each other first, the winner comes to the second battle with what it had left.
- A hero is not one of the `units`: a hero fighting alone has 0 of each and a strength above 0. An empty governorate has 0 of each and strength 0.

## Engine functions

The engine is pure functions with no UI code, so the same code runs in the browser prototype, in tests and later on the server.

```ts
type Rng = () => number;      // seeded, returns 0 <= x < 1

type GameMap = Record<string, Governorate>;   // data/fantasy/governorates.json indexed by id

function resolveRound(state: MatchState, orders: PlayerOrders[], redirects: Redirect[], rng: Rng, map: GameMap): RoundResult;
function viewFor(state: MatchState, playerId: string, map: GameMap, myOrders?: PlayerOrders): PlayerView;
// `before` is the state the orders were given in: visibility at the reveal is the player's view then.
function resultViewFor(result: RoundResult, before: MatchState, playerId: string, map: GameMap): RoundResultView;

// Planning checks. The engine returns codes, never text: the UI shows each code
// as a message in Arabic and English.
type MoveError =
  | 'unknown-player'
  | 'unknown-governorate'
  | 'path-length'            // a move goes 1 or 2 governorates
  | 'not-neighbour'
  | 'not-your-governorate'   // the army must start in the player's governorate
  | 'not-whole-units'
  | 'no-units'               // no units and no hero
  | 'not-enough-units'       // more than the ready units there
  | 'hero-not-there'
  | 'hero-wounded'
  | 'hero-already-moving'    // the hero goes with one army only
  | 'cavalry-only'           // only cavalry move 2 governorates
  | 'path-not-own'           // a 2-governorate move passes through the player's own governorate
  | 'cavalry-terrain'        // cavalry move 1 governorate in mountains, desert, swamp or snow (#111)
  | 'team-mate'              // moving into a team mate's governorate (not supported yet)
  | 'protected'              // captured last round
  | 'over-10-units';         // the player's armies attacking one governorate pass 10 units

// Errors for recruit, build and phantom orders.
type OrderError =
  | MoveError
  | 'not-owned'              // the governorate is not the player's
  | 'rebel'                  // rebels cannot do this
  | 'invalid-count'          // a recruit count must be a whole number from 1
  | 'governorate-full'       // units, recruits and arrivals would pass 10
  | 'not-enough-attack'
  | 'not-enough-defence'
  | 'building-exists'        // one depot and one watchtower per governorate
  | 'fort-max'               // forts stop at level 2
  | 'recruit-limit'          // at most the governorate's value (1-3) in units recruited per round; Korrik's free infantry don't count
  // spells, pacts, gifts and rebel armies
  | 'not-rebel'              // gifts and rebel armies are for rebels only
  | 'self'
  | 'wrong-hero'             // a spell of another hero
  | 'no-spells-left'         // 2 per match
  | 'spell-cooldown'         // never two rounds in a row
  | 'one-spell'              // one spell per round
  | 'no-spell'               // Draxen's change of order without his spell this round
  | 'bad-target'
  | 'traitor'                // no new pact while the Traitor mark shows
  | 'great-war'              // no new pacts in the last 3 minutes
  | 'already-in-pact'
  | 'no-offer'               // nothing to accept from that player
  | 'not-former'             // a rebel army appears only in a governorate the player used to own
  | 'rebel-army-max';        // one rebel army per round, up to 5 units

function checkMove(state: MatchState, map: GameMap, playerId: string, order: Order): MoveError | null;
// All of a player's orders in order, as resolution sees them: one result per order (null when allowed,
// and for kinds of order not checked yet). Costs add up across orders. An order with an error is ignored
// at resolution.
function checkOrders(state: MatchState, map: GameMap, playerId: string, orders: Order[]): (OrderError | null)[];
// Draxen's change of order, checked during the reveal step.
function checkRedirect(state: MatchState, map: GameMap, orders: PlayerOrders, redirect: Redirect): OrderError | null;
// Veyra's spell, during the reveal step: goes in that player's PlayerView.revealed (empty without a valid spell).
function revealedFor(state: MatchState, orders: PlayerOrders[], playerId: string, map: GameMap): { at: string; orders: SeenOrder[] }[];
```

The same state, orders and seed always give the same result. The seed is `${matchId}:${round}:${seedSecret}`. The secret stops players computing the coming round's luck in advance and attacking only when it favours them. On the server it is generated when the match starts and never leaves the server; in the browser prototype a random secret per match is enough.

## Online play: phone ↔ server messages

Phones and the server talk over one **WebSocket** per phone. Every message is one JSON object with a `type`. The server is the only judge: it times every phase, checks every answer and order with the engine, and sends each phone only that player's `PlayerView`. A phone never computes the rules.

The browser page and the Unity app use the same messages. The browser page still runs some of the engine itself to help the player: costs, order checks, win chances, where an army can go. The Unity app runs no rules at all (`decisions.md`, 2026-12-14), so the server sends it those too. The additions for it are marked **(#97)** and explained in "For the Unity app" at the end. They are only new fields and new messages, so the browser page, which ignores what it doesn't know, works unchanged.

### Rooms and players

```ts
// Team ids in team mode: 'A' and 'B', plus 'C' only in a 6-seat room (2 vs 2 vs 2).
// At the start, players who picked no team go to the smallest team in use ('A' or 'B', or 'C'
// too if someone picked it). Team sizes are a starting rule; see the design's open questions.
type TeamId = 'A' | 'B' | 'C';

// (#105) How well the bots play: what each level does is in decisions.md (2026-12-15).
type BotLevel = 'easy' | 'normal' | 'hard';

// (#106) The quick-chat buttons, the only chat for now. The app shows each one in Arabic and English.
type QuickChat = 'good-luck' | 'ready' | 'lets-go';   // "Good luck!", "Ready!", "Let's go!"

type RoomCode = string;       // 4 characters from "ABCDEFGHJKMNPQRSTUVWXYZ23456789" (no 0/O, 1/I/L), e.g. "K7P2"; joining ignores case

interface RoomPlayer {
  id: string;                 // player id, the same in the match
  name: string;               // 1 to 16 characters
  hero?: HeroId;              // once picked
  team?: TeamId;              // team mode only
  bot: boolean;               // a bot added by the server
  connected: boolean;         // false while the phone is disconnected (bots are always true)
}

interface RoomView {
  code: RoomCode;
  mode: 'solo' | 'teams';
  seats: number;              // 2 to 6, chosen at creation
  host: string;               // player id: the only one who can start; passes to the next person if the host leaves
  matchmaking: boolean;       // true for a room made by "find match"
  startsAt?: number;          // matchmaking only: server time when the match starts with bots in the empty seats
  botLevel: BotLevel;         // (#105) every bot in the room plays at this level; 'normal' at first, the host may change it
  players: RoomPlayer[];      // in the order they joined
  started: boolean;
}

// A question as a phone receives it: the fields of Question without answer, margin and source.
interface QuestionView {
  id: string;
  theme: Theme;
  kind: 'choice' | 'number' | 'true-false';
  text: { ar: string; en: string };
  options?: { ar: string[]; en: string[] };  // 'choice' only
}
```

### Phone → server

```ts
type ClientMessage =
  // Before the match
  | { type: 'create-room'; name: string; mode: 'solo' | 'teams'; seats: number }
  | { type: 'join-room'; code: RoomCode; name: string }   // e.g. "join K7P2"
  | { type: 'find-match'; name: string }                  // matchmaking with strangers
  | { type: 'pick-hero'; hero: HeroId }
  | { type: 'pick-team'; team: TeamId }                   // team mode only; 'C' only in a 6-seat room
  | { type: 'set-bot-level'; level: BotLevel }           // (#105) host only, private rooms, before the match
  | { type: 'start-match' }                               // host only; bots fill the empty seats
  | { type: 'leave-room' }
  | { type: 'quick-chat'; phrase: QuickChat }           // (#106) in the room, before or during the match
  // During the match
  | { type: 'answer'; questionId: string; value: number } // split and round questions; the server stamps the time
  | { type: 'pick'; at: string }                          // split: the governorate picked
  | { type: 'capital'; at: string }                       // secret capital choice
  | { type: 'orders'; round: number; orders: Order[] }    // planning; may be sent again, the last one counts
  | { type: 'ready'; round: number; ready: boolean }      // (#105) planning: "I'm Done" (true), or not done any more (false)
  | { type: 'redirect'; redirect: Redirect }              // Draxen's change of order, during 'reveal'
  | { type: 'preview'; round: number; id: number; order: Order }   // (#97) planning: check one more order without keeping it
  // Coming back
  | { type: 'reconnect'; code: RoomCode; playerId: string; token: string }
  // Any time (#97)
  | { type: 'hello'; protocol: number; client: 'unity' | 'web'; version: string }   // first on every connection of the Unity app
  | { type: 'ping' };                                     // the server answers 'pong'
```

### Server → phone

Every server message also carries `now`, the server time in ms, so the phone can show timers against `phaseEndsAt` and `endsAt` even if its own clock is wrong.

```ts
type ServerMessage = { now: number } & (
  // Rooms
  | { type: 'joined'; code: RoomCode; playerId: string; token: string }   // after create, join, find match or reconnect
  | { type: 'room'; room: RoomView }                      // the whole room, after every change
  | { type: 'player-joined'; player: RoomPlayer }         // for a short notice; `room` follows
  | { type: 'player-left'; playerId: string }             // left the room before the match
  | { type: 'player-connection'; playerId: string; connected: boolean }   // during the match
  | { type: 'quick-chat'; from: string; phrase: QuickChat }   // (#106) to every person in the room, the sender too
  // The match
  | { type: 'match-started'; matchId: string; view: PlayerView }
  | { type: 'question'; question: QuestionView; phase: 'split' | 'round'; endsAt: number }
  | { type: 'question-result'; questionId: string; answer: number; correct: string[]; ranking: string[] }
      // answer: the right answer; correct: player ids who answered right; ranking: split only, who picks first
  | { type: 'view'; view: PlayerView }                    // after every change: picks, capitals, phase changes
  | { type: 'orders-checked'; round: number; results: (OrderError | null)[];   // reply to 'orders', one result per order
      details: OrderDetail[];                              // (#97) one per order, in the same order as `results`
      options: PlanningOptions }                           // (#97) what the player may add next
  | { type: 'preview-checked'; round: number; id: number; result: OrderError | null; detail: OrderDetail }   // (#97) reply to 'preview'
  | { type: 'ready-players'; round: number; players: string[] }   // (#105) planning: who is done now, bots included; after every change
  | { type: 'reveal'; round: number; orders: SeenOrders[]; endsAt: number;   // when a Draxen or Veyra spell was declared; `orders` is empty without a Draxen spell
      redirects?: RedirectOption[] }                       // (#97) the Draxen player only: the moves he may change, and where to
  | { type: 'round-result'; result: RoundResultView }
  | { type: 'round-end'; events: MatchEvent[]; view: PlayerView }   // income and upkeep
  | { type: 'match-over'; ranking: Standing[]; winner: string; tieBreak: boolean }
  | { type: 'error'; code: ServerError }
  // Any time (#97)
  | { type: 'welcome'; protocol: number; rules: RulesView; governorates: Governorate[] }   // reply to 'hello'
  | { type: 'pong' }                                       // reply to 'ping'
);

interface Standing {
  player: string;
  governorates: number;
  controlPoints: number;
}

// Codes, never text: the UI shows each one in Arabic and English.
type ServerError =
  | 'bad-message'             // not valid JSON, or an unknown type
  | 'bad-name'                // empty, or over 16 characters
  | 'bad-seats'               // seats outside 2 to 6
  | 'room-not-found'
  | 'room-full'
  | 'match-started'           // joining a room whose match already started (use 'reconnect')
  | 'hero-taken'
  | 'team-mode-only'
  | 'bad-team'                // not 'A' or 'B' (or 'C' in a 6-seat room)
  | 'not-host'
  | 'heroes-missing'          // starting before every person has picked a hero
  | 'not-in-room'
  | 'wrong-phase'             // e.g. orders outside planning, a pick outside the split
  | 'not-your-turn'           // a split pick out of turn
  | 'not-pickable'            // a governorate the player may not pick
  | 'already-answered'        // the first answer counts
  | 'bad-redirect'            // Draxen's change of order refused (not his move, another start, a bad path)
  | 'bad-token'               // reconnect: unknown room, player or token (or the seat was already freed)
  | 'server-full'             // too many rooms or connections on the server: try again later
  | 'old-app';                // (#97) 'hello' with a protocol the server no longer speaks: the app must be updated
```

### Quick chat (#106)

- Only the three buttons of `QuickChat`: no free text for now. Free text may come later, and only in private rooms.
- A person may send one every 2 seconds. A faster one is dropped without an error, and so is one from a phone that isn't in a room.
- The server sends it to every person in the room, in the waiting room and during the match, with the sender's player id. Bots don't chat.

### How a match goes over the network

0. **Hello (#97).** The Unity app opens every connection with `hello` and waits for `welcome` before anything else. The browser page may skip it.
1. **Room.**
   - **Private room:** one phone sends `create-room`; friends send `join-room` with the code. Each phone gets `joined`, and every phone gets `room` (plus `player-joined`).
   - **Bot level (#105):** every room has one `botLevel` for all its bots, `'normal'` at first. In a private room the host may change it with `set-bot-level` until the match starts; anyone else gets `not-host`, and after the start it gets `match-started`.
   - **Playing against bots:** the same private room with nobody else in it: `create-room`, `pick-hero`, `set-bot-level`, `start-match`.
   - **Heroes:** players send `pick-hero`. The host sends `start-match`; the server adds bots to the empty seats (they pick heroes no one took) and sends `match-started`.
   - **Matchmaking:** `find-match` puts the player in the oldest public room that has a free seat, or a new one; private rooms are never used. The match starts by itself when 4 people are in, or 30 seconds after the first person joined (`startsAt`). Bots fill the rest. Nobody starts it by hand (`start-match` gets `not-host`), and its bots are `'normal'` (`set-bot-level` gets `not-host`). Players may pick a hero while waiting; a person who picked none gets one nobody took. These numbers are starting values.
2. **Split.** For each question the server sends `question`, then `question-result` when it closes. The players in `ranking` pick in turn with `pick`. Every change is sent as `view`. A player who doesn't pick in time gets a governorate picked for them (`autoPick`).
3. **Capital.** Everyone sends `capital` in secret; then `view` shows all capitals.
4. **Each round.**
   - `question` and `question-result`.
   - **Planning:** players send `orders`, and the server replies `orders-checked` with the engine's checks. (#97) When planning starts, the server also sends `orders-checked` for an empty list, so every phone has `options` before its first order; `orders-checked` also carries each order's cost and win chance, and `preview` checks an order before it is added (see "Planning help").
   - **"I'm Done" (#105):** a player who has finished sends `ready` with `ready: true`. Sending `orders` again, or `ready` with `ready: false`, takes it back. After every change, and once when planning starts, every phone gets `ready-players`: the players who are done, bots always included. When every person who is connected is done, planning ends at once; a person who is away doesn't hold the others up. With nobody connected, planning lasts its full time. A `ready` outside planning or for another round is ignored, without an error.
   - `reveal`, only when a valid Draxen or Veyra spell was declared this round (`TIMING.revealMs`, 10 s):
     - **Draxen spell declared:** every player gets everyone's orders as they see them (`reveal.orders`), and the Draxen player may send `redirect`. His `reveal` also lists the moves he may change and where each may go (`redirects`, #97).
     - **Veyra spell declared:** the Veyra player's `view` has `revealed`, the orders of her two chosen enemy governorates.
     - **Veyra without Draxen:** `reveal.orders` is empty for everyone. Only the Veyra player learns something, through `revealed`.
   - `round-result`, then `round-end`.
   - A player who sent no orders keeps every army in place, defending.
5. **End.** `match-over` after the last round; the tie-break question, if any, comes first as a normal `question`.

### Disconnecting and coming back

- **What the phone keeps:** the phone saves `code`, `playerId` and `token` from `joined`. The `token` is a secret, so other players can't take the seat.
- **Coming back:** if the connection drops, the phone sends `reconnect` with them. The server answers `joined`, `room`, and then everything needed to continue: the current `view`, plus the open `question` or `reveal` if one is running, and during planning `orders-checked` for the orders it has (#97) and `ready-players` (#105). A player who was done before the connection dropped is still done. The Unity app sends `hello` first, as on every new connection.
- **Before the match starts:** a player whose connection drops keeps their seat for **30 seconds** (others see `player-connection` with `connected: false`). Coming back with `reconnect` in time keeps the seat, the hero and the team, and others see `connected: true`. After 30 seconds the seat is freed (`player-left`), and a host who is gone passes host to the next person. `leave-room` frees the seat at once. If the match starts while a player is away, they are a disconnected player in it, as below.
- **While a player is away:** others see `player-connection` with `connected: false`. The match goes on: the player answers no questions and their armies stay in place, defending. Bots never play for them. Planning doesn't wait for them to press "I'm Done" (#105).
- **Closing a room:** the server keeps a room for 10 minutes after its last person disconnects, then closes it.
- **Limits:** the server holds at most **100 rooms** and **600 connections** at once. Past that, `create-room` and a `find-match` that needs a new room get `server-full`, and a new connection gets `server-full` and is closed. Joining an existing room still works. These numbers are starting values.

### For the Unity app (#97)

The Unity app holds no rules. Everything it shows comes from the messages above: the map, the game state, what the player may do, what it costs and the chance of winning a battle. This part says how to read the messages in C#, and what the server sends so the app never has to work anything out.

#### Reading the JSON in C#

- One JSON object per WebSocket text message, in UTF-8.
- Every union is told apart by one string field: `type` (messages, orders, seen orders, events) or `kind` (battles). Read that field first, then the rest.
- A field marked `?` is left out when it has no value; it is never `null`. `null` appears only where a type says `| null` (an owner, a winner, an order with no error).
- `Record<string, T>` is a JSON object keyed by an id: a C# `Dictionary<string, T>`. `Units` is an object with the three unit types. `Record<Building, T>` and `Record<UnitType, T>` always have every key.
- Ids are strings. Times are server time in ms since 1970 (UTC), and durations are in ms: whole numbers that need a C# `long`. Every other number is whole too, except `BattleSide.strength`, `OrderDetail.winChance` and the bonuses, shares and strengths in `RulesView` (C# `double`).
- The app ignores fields and message types it doesn't know: the server may add some without a new protocol number. Removing a field or changing what one means needs a new protocol number.
- Texts for players come in both languages (`{ ar, en }`). Everything else is a code the app turns into Arabic or English itself: `OrderError`, `ServerError`, `MatchEvent` types, and hero, unit, building, terrain and region ids.
- A player's colour is their index in `state.players` (0 to 5): the same on every phone, for the whole match.

#### Hello and welcome

```ts
// The version of these messages. The browser page before #97 is protocol 1 and sends no hello.
const PROTOCOL = 2;

type Building = 'fort' | 'depot' | 'watchtower';

// The engine's tuning numbers, with the names of its constants (TIMING, START, ECONOMY, BATTLE,
// FRIENDS, ROUND_QUESTION). They change with tuning; the shape doesn't.
interface RulesView {
  timing: {                   // ms
    splitChoiceMs: number; splitNumberMs: number; trueFalseMs: number; splitPickMs: number; capitalMs: number;
    questionMs: number; planningMs: number; revealMs: number; resolutionMs: number; warMs: number; greatWarMs: number;
  };
  start: { attack: number; defence: number; infantryPerGovernorate: number; splitQuestions: number; minPlayers: number; maxPlayers: number };
  economy: {
    income: { attackBase: number; valueDivisor: number; defence: number };
    unitCost: Units;                          // attack, per unit
    phantomCost: number;                      // attack
    upkeepPerUnits: number;                   // 1 attack per this many units, each round
    buildingCost: Record<Building, number>;   // defence
    fortMax: number;
    depotBonus: number;
    regionBonus: Record<string, number>;      // region size ("3", "4", "5" #111) -> bonus
    draxenConquest: number;
    spoilsShare: number;
    tivorDiscount: number;
    mirellBonus: number;
    maxUnitsPerGovernorate: number;
  };
  battle: {
    baseStrength: Units;
    beats: Record<UnitType, UnitType>;        // the type each unit type beats
    counterBonus: number; archerFortBonus: number; cavalryPlainsBonus: number;
    archerForestBonus: number; swampAttack: number; snowDefence: number;   // (#111)
    fortBonus: number[];                      // by fort level: 0, 1, 2
    mountainsDefence: number; desertAttack: number; korrikAttack: number; brakkaDefence: number;
    traitorPenalty: number; leaderBonus: number; digIn: number; luckMin: number; luckMax: number;
  };
  friends: { spellsPerMatch: number; korrikRecruits: number; pactRounds: number; traitorRounds: number; weakenedRounds: number; rebelArmyMax: number };
  roundQuestion: { reward: number };
}
```

- The app sends `hello` first on every new connection, reconnects included, with `protocol: 2`, `client: 'unity'` and its version (for example `"0.1.0"`, for the server's logs). The server answers `welcome`. If it no longer speaks that protocol, it answers `error` `old-app` and closes the connection, and the app asks the player to update it.
- `welcome.governorates` is `data/fantasy/governorates.json` as the server has it: names, borders, terrain and values never need an app update. The app keeps only its art, keyed by governorate id.
- `welcome.rules` is for help texts and labels only (for example "Archer · 2"). The app never uses it to decide what is allowed: that comes from `options`, `orders-checked` and `preview-checked`.

#### Planning help

After every `orders`, the server tells the phone what each order costs and does, and what can be added next. All of it is worked out from what this player may see, never from hidden armies, buildings or other players' orders.

```ts
interface OrderDetail {
  cost: { attack: number; defence: number };   // what the order will spend (paid after the battles); 0 for an order with an error
  winChance?: number;         // attacks with no error only, 0 to 1: see "Win chance"
}

// What the player may add to the orders already sent.
interface PlanningOptions {
  left: { attack: number; defence: number };   // resources left after the orders so far
  governorates: Record<string, GovernorateOptions>;   // each of the player's own governorates
  spell: SpellOption;
  capital: string[];          // where a 'capital' order may put a new capital: solo mode, after losing it; else empty
  pactOffer: string[];        // players a 'pact-offer' may go to
  pactAccept: string[];       // players whose offer a 'pact-accept' may take
  gift: string[];             // rebels only: players a 'gift' may go to
  rebelArmy: string[];        // rebels only: former governorates where a 'rebel-recruit' army may appear this round
}

interface GovernorateOptions {
  free: Units;                // ready units that no move order uses yet
  hero: boolean;              // the player's hero is here, not wounded and not moving yet
  recruit: Units;             // the most of each unit type one more 'recruit' order may add here (0: none)
  build: Record<Building, { cost: number; error: OrderError | null }>;   // a 'build' order here: its cost (defence), and null when allowed
  targets: Target[];          // every governorate an army from here could reach
  phantom: string[];          // neighbours a 'phantom' order from here may show an army going to
}

interface Target {
  at: string;
  path: string[];             // the 'move' order's path: [here, at], or [here, through, at] through the player's own governorate
  attack: boolean;            // `at` is not the player's: the move is an attack
  cavalryOnly: boolean;       // a 2-step path: only an army of cavalry alone may take it
  error: OrderError | null;   // why no army may go there now ('protected', 'cavalry-terrain'...), or null
}

interface SpellOption {
  error: OrderError | null;   // why no spell can be added now ('no-spells-left', 'spell-cooldown', 'hero-wounded', 'one-spell'...), or null
  targets?: string[];         // the governorates the spell may target: Korrik picks 1, Veyra 2; Brakka's is where she stands
  moves?: number[];           // Tivor: indices, in the order list, of the attacks his spell may go with
}

// Draxen's change of order at the reveal: the moves he may change, and where each may go instead.
interface RedirectOption {
  move: number;               // index of one of his 'move' orders
  targets: Target[];          // from the same start
}
```

- **When it comes:** `orders-checked` comes after every `orders`, and once with empty `results` and `details` right after the `view` that starts planning, so `options` is there before the first order. After a reconnect during planning, it comes for the orders the server has.
- **Preview:** while the player builds an order (the units of a move, the number of recruits), the app may send `preview` with it. The server checks it as if it were added after the last `orders` it received, answers `preview-checked` with the same `round` and `id`, and keeps nothing. `id` is any number the app chooses, to match each answer to its question and drop old ones. Send a preview once the player has stopped changing it for about 150 ms. A preview outside planning or for another round gets no answer, and the server answers at most 10 previews a second per phone and ignores the rest. These numbers are starting values.
- **Win chance:** the engine's `assaultWinChance` for all of the player's armies attacking that governorate in their orders (the previewed one included), against the defender **as this player sees it**: the exact units in a visible governorate; otherwise the middle of its army size (small 2, medium 5, large 8.5 infantry), or nobody; a hidden fort counts as none, except at a capital (level 1). It leaves out other players' attacks, spells and Draxen's change of order. Because it uses only what the player sees, it never gives away a hidden army.
- **Draxen:** at the reveal, the Draxen player's `reveal` has `redirects`. His `redirect` must use one of them; anything else gets `bad-redirect`, as before.

#### Ping

The server already sends WebSocket pings every 30 s and drops a phone that doesn't answer. The app may also send `ping`, for example after 10 s with no message; the server answers `pong` at once. With no `pong` within 5 s, the app treats the connection as dropped and comes back with `reconnect`, as above. These numbers are starting values.
