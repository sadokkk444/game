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
  kind: 'choice' | 'number';
  text: { ar: string; en: string };
  options?: { ar: string[]; en: string[] };  // 'choice' only, exactly 4, same order in both languages
  answer: number;             // 'choice': index 0-3 of the right option; 'number': the value
  margin?: number;            // 'number' only: an answer within ±margin counts as correct in the round question
  source: string;             // where the answer was checked (URL or book)
}
```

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
}

interface Pact {
  a: string;                  // player id (team id in team mode)
  b: string;
  untilRound: number;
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
  split?: SplitState;         // during the split only
  currentQuestionId?: string; // during the split and the round question
}
```

### Answers (server only)

Answers are timed and checked by the server. Phones only send them.

```ts
interface Answer {
  playerId: string;
  questionId: string;
  value: number;              // option index for 'choice', the number for 'number'
  receivedAt: number;         // server time, ms
}
```

## Fog of war: what a phone receives

```ts
type ArmySize = 'small' | 'medium' | 'large';   // 1-3, 4-6, 7-10 units

interface GovernorateView {
  owner: string | null;
  units?: Units;              // exact: own governorates, team mates, and governorates revealed by a watchtower or Veyra
  size?: ArmySize;            // estimate for every other governorate with an army
  fort?: 0 | 1 | 2;           // hidden buildings are left out
  depot?: boolean;
  watchtower?: boolean;
  protectedUntilRound?: number;
}

interface PlayerView {
  playerId: string;
  state: Omit<MatchState, 'governorates'> & {
    governorates: Record<string, GovernorateView>;
  };
  myOrders?: PlayerOrders;    // the player's own orders this round
}
```

Other players' orders are never part of a `PlayerView` before the reveal.

## Orders (sent during planning)

Orders are secret: a player only ever sees their own until the reveal.

```ts
type Order =
  | { type: 'recruit';  at: string; unit: UnitType; count: number }
  | { type: 'move';     path: string[]; units: Units; withHero?: boolean }  // path[0] = start; cavalry-only armies may take 2 steps
  | { type: 'build';    at: string; building: 'fort' | 'depot' | 'watchtower' }
  | { type: 'phantom';  from: string; to: string }
  | { type: 'spell';    hero: HeroId; target?: string; targets?: string[]; move?: number }  // move: index of one of the player's own 'move' orders (Tivor)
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
  move: number;               // index of one of the player's own 'move' orders
  path: string[];             // the new path, same start
}
```

A `move` into a governorate the player does not own is an attack.

## Resolution result (shown to everyone after the reveal)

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
  losses: Record<string, Units>;  // player id -> units lost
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
  | { type: 'rebel-returned'; player: string; at: string };

interface RoundResult {
  round: number;
  revealedOrders: PlayerOrders[];
  redirects: Redirect[];
  battles: Battle[];
  events: MatchEvent[];       // in the order the UI should play them
  newState: MatchState;
}
```

## Engine functions

The engine is pure functions with no UI code, so the same code runs in the browser prototype, in tests and later on the server.

```ts
type Rng = () => number;      // seeded, returns 0 <= x < 1

function resolveRound(state: MatchState, orders: PlayerOrders[], redirects: Redirect[], rng: Rng): RoundResult;
function viewFor(state: MatchState, playerId: string): PlayerView;
```

The same state, orders and seed always give the same result. The seed comes from the match id and the round number.
