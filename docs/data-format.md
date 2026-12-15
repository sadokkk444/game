# Shared data format

**Status: agreed in issue #1.** This file is the contract between the rules engine (`prototype/engine/`), the data files (`data/`) and the UI (`prototype/ui/`). Any change needs its own pull request, approved by both owners. Types are written in TypeScript notation; the Unity version will mirror them in C#.

## Static data (`data/`)

### Governorates — `data/governorates.json`

```ts
type Terrain = 'mountains' | 'desert' | 'plains' | 'coast';
type RegionId = 'greater-tunis' | 'north-east' | 'north-west' | 'centre-east'
              | 'centre-west' | 'south-east' | 'south-west';

interface Governorate {
  id: string;                 // kebab-case English name, e.g. "sidi-bouzid"
  name: { ar: string; en: string };
  region: RegionId;
  terrain: Terrain;
  value: 1 | 2 | 3;           // wealth from real population (2024 census): 3 = 550,000 or more, 2 = 300,000 to 550,000, 1 = less
  neighbours: string[];       // ids of governorates sharing a land border
}
```

Example:

```json
{
  "id": "kairouan",
  "name": { "ar": "القيروان", "en": "Kairouan" },
  "region": "centre-west",
  "terrain": "plains",
  "value": 3,
  "neighbours": ["siliana", "zaghouan", "sousse", "mahdia", "sfax", "sidi-bouzid", "kasserine"]
}
```

Neighbour lists must be symmetric (if A lists B, B lists A). `data/check-governorates.mjs` checks this.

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

"Visible" below means: the player's own governorates, their team mates', and governorates revealed this round by one of the player's watchtowers (neighbouring governorates) or by Veyra's spell.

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

// Another player as seen by this player. Enemy resources are secret;
// an enemy hero's position is shown only where its governorate is visible.
type PlayerSummary = Omit<Player, 'attack' | 'defence' | 'bonusTo' | 'heroAt'> & {
  attack?: number;            // own and team mates only
  defence?: number;
  bonusTo?: Resource;
  heroAt?: string;            // own, team mates, or a visible governorate
};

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
// - bonus orders never (Player.bonusTo is secret).
type SeenOrder =
  | Exclude<Order, { type: 'move' } | { type: 'phantom' } | { type: 'bonus' }>
  | SeenMove;

interface SeenOrders {
  playerId: string;
  round: number;
  orders: SeenOrder[];
}

interface PlayerView {
  playerId: string;
  state: Omit<MatchState, 'governorates' | 'players' | 'seedSecret'> & {
    governorates: Record<string, GovernorateView>;
    players: PlayerSummary[];
  };
  myOrders?: PlayerOrders;    // the player's own orders this round
  revealed?: { at: string; orders: SeenOrder[] }[];  // Veyra's spell: orders from 2 enemy governorates, before resolution, phantoms marked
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
  battles: Battle[];              // public: strengths and losses of armies that fought are shown to everyone
  events: MatchEvent[];
  view: PlayerView;               // viewFor(newState, playerId)
}
```

Battles are public: the armies that fought are seen by everyone at resolution, so their strengths and losses are not secret. Armies that did not fight stay hidden.

## Engine functions

The engine is pure functions with no UI code, so the same code runs in the browser prototype, in tests and later on the server.

```ts
type Rng = () => number;      // seeded, returns 0 <= x < 1

type GameMap = Record<string, Governorate>;   // data/governorates.json indexed by id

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
  | 'cavalry-terrain'        // cavalry move 1 governorate in mountains or desert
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

### Rooms and players

```ts
// Team ids in team mode: 'A' and 'B', plus 'C' only in a 6-seat room (2 vs 2 vs 2).
// At the start, players who picked no team go to the smallest team in use ('A' or 'B', or 'C'
// too if someone picked it). Team sizes are a starting rule; see the design's open questions.
type TeamId = 'A' | 'B' | 'C';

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
  players: RoomPlayer[];      // in the order they joined
  started: boolean;
}

// A question as a phone receives it: no answer, margin or source.
type QuestionView = Omit<Question, 'answer' | 'margin' | 'source'>;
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
  | { type: 'start-match' }                               // host only; bots fill the empty seats
  | { type: 'leave-room' }
  // During the match
  | { type: 'answer'; questionId: string; value: number } // split and round questions; the server stamps the time
  | { type: 'pick'; at: string }                          // split: the governorate picked
  | { type: 'capital'; at: string }                       // secret capital choice
  | { type: 'orders'; round: number; orders: Order[] }    // planning; may be sent again, the last one counts
  | { type: 'redirect'; redirect: Redirect }              // Draxen's change of order, during 'reveal'
  // Coming back
  | { type: 'reconnect'; code: RoomCode; playerId: string; token: string };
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
  // The match
  | { type: 'match-started'; matchId: string; view: PlayerView }
  | { type: 'question'; question: QuestionView; phase: 'split' | 'round'; endsAt: number }
  | { type: 'question-result'; questionId: string; answer: number; correct: string[]; ranking: string[] }
      // answer: the right answer; correct: player ids who answered right; ranking: split only, who picks first
  | { type: 'view'; view: PlayerView }                    // after every change: picks, capitals, phase changes
  | { type: 'orders-checked'; round: number; results: (OrderError | null)[] }   // reply to 'orders', one result per order
  | { type: 'reveal'; round: number; orders: SeenOrders[]; endsAt: number }  // when a Draxen or Veyra spell was declared; `orders` is empty without a Draxen spell
  | { type: 'round-result'; result: RoundResultView }
  | { type: 'round-end'; events: MatchEvent[]; view: PlayerView }   // income and upkeep
  | { type: 'match-over'; ranking: Standing[]; winner: string; tieBreak: boolean }
  | { type: 'error'; code: ServerError }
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
  | 'server-full';            // too many rooms or connections on the server: try again later
```

### How a match goes over the network

1. **Room.**
   - **Private room:** one phone sends `create-room`; friends send `join-room` with the code. Each phone gets `joined`, and every phone gets `room` (plus `player-joined`).
   - **Heroes:** players send `pick-hero`. The host sends `start-match`; the server adds bots to the empty seats (they pick heroes no one took) and sends `match-started`.
   - **Matchmaking:** `find-match` puts the player in the oldest public room that has a free seat, or a new one; private rooms are never used. The match starts by itself when 4 people are in, or 30 seconds after the first person joined (`startsAt`). Bots fill the rest. Nobody starts it by hand (`start-match` gets `not-host`). Players may pick a hero while waiting; a person who picked none gets one nobody took. These numbers are starting values.
2. **Split.** For each question the server sends `question`, then `question-result` when it closes. The players in `ranking` pick in turn with `pick`. Every change is sent as `view`. A player who doesn't pick in time gets a governorate picked for them (`autoPick`).
3. **Capital.** Everyone sends `capital` in secret; then `view` shows all capitals.
4. **Each round.**
   - `question` and `question-result`.
   - **Planning:** players send `orders`, and the server replies `orders-checked` with the engine's checks.
   - `reveal`, only when a valid Draxen or Veyra spell was declared this round (`TIMING.revealMs`, 10 s):
     - **Draxen spell declared:** every player gets everyone's orders as they see them (`reveal.orders`), and the Draxen player may send `redirect`.
     - **Veyra spell declared:** the Veyra player's `view` has `revealed`, the orders of her two chosen enemy governorates.
     - **Veyra without Draxen:** `reveal.orders` is empty for everyone. Only the Veyra player learns something, through `revealed`.
   - `round-result`, then `round-end`.
   - A player who sent no orders keeps every army in place, defending.
5. **End.** `match-over` after the last round; the tie-break question, if any, comes first as a normal `question`.

### Disconnecting and coming back

- **What the phone keeps:** the phone saves `code`, `playerId` and `token` from `joined`. The `token` is a secret, so other players can't take the seat.
- **Coming back:** if the connection drops, the phone sends `reconnect` with them. The server answers `joined`, `room`, and then everything needed to continue: the current `view`, plus the open `question` or `reveal` if one is running.
- **Before the match starts:** a player whose connection drops keeps their seat for **30 seconds** (others see `player-connection` with `connected: false`). Coming back with `reconnect` in time keeps the seat, the hero and the team, and others see `connected: true`. After 30 seconds the seat is freed (`player-left`), and a host who is gone passes host to the next person. `leave-room` frees the seat at once. If the match starts while a player is away, they are a disconnected player in it, as below.
- **While a player is away:** others see `player-connection` with `connected: false`. The match goes on: the player answers no questions and their armies stay in place, defending. Bots never play for them.
- **Closing a room:** the server keeps a room for 10 minutes after its last person disconnects, then closes it.
- **Limits:** the server holds at most **100 rooms** and **600 connections** at once. Past that, `create-room` and a `find-match` that needs a new room get `server-full`, and a new connection gets `server-full` and is closed. Joining an existing room still works. These numbers are starting values.
