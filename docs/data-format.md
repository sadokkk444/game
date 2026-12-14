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
           | 'reveal'         // orders shown; Draxen may change one army's order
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
