# Shared data format (DRAFT)

**Status: draft, not agreed yet.** Both owners must approve this file before engine or UI code depends on it (issue: "Agree on the shared data format").

This is the contract between the rules engine (`prototype/engine/`), the data files (`data/`) and the UI (`prototype/ui/`). Types are written in TypeScript notation; the Unity version will mirror them in C#.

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

Neighbour lists must be symmetric (if A lists B, B lists A). A test checks this.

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

```ts
type UnitType = 'infantry' | 'archer' | 'cavalry';
type HeroId = 'veyra' | 'korrik' | 'draxen' | 'brakka' | 'tivor' | 'mirell';
type Phase = 'lobby' | 'split' | 'capital' | 'question' | 'planning' | 'resolution' | 'round-end' | 'finished';

type Units = Record<UnitType, number>;

interface Player {
  id: string;
  name: string;
  team?: string;
  hero: HeroId;
  attack: number;             // attack resource
  defence: number;            // defence resource
  capital?: string;           // governorate id
  controlPoints: number;
  heroAt?: string;            // governorate id where the hero is
  heroWoundedUntilRound?: number;
  spellsUsed: number;         // max 2
  lastSpellRound?: number;    // no spell two rounds in a row
  traitorUntilRound?: number;
  rebel: boolean;             // true once the player has no governorates
}

interface GovernorateState {
  owner: string | null;       // player id, or null if neutral
  units: Units;
  fort: 0 | 1 | 2;
  depot: boolean;
  watchtower: boolean;
  protectedUntilRound?: number;
}

interface Pact {
  a: string;                  // player id
  b: string;
  untilRound: number;
}

interface MatchState {
  matchId: string;
  round: number;
  phase: Phase;
  phaseEndsAt: number;        // server time, ms
  warEndsAt?: number;         // server time, ms; set when the war starts
  players: Player[];
  governorates: Record<string, GovernorateState>;
  pacts: Pact[];
}
```

## Orders (sent during planning)

Orders are secret: a player only ever sees their own until resolution.

```ts
type Order =
  | { type: 'recruit';  at: string; unit: UnitType; count: number }
  | { type: 'move';     from: string; to: string; units: Units; withHero?: boolean }
  | { type: 'build';    at: string; building: 'fort' | 'depot' | 'watchtower' }
  | { type: 'phantom';  from: string; to: string }
  | { type: 'spell';    target?: string; targets?: string[] }
  | { type: 'pact-offer';  to: string; payment?: { attack?: number; defence?: number } }
  | { type: 'pact-accept'; from: string };

interface PlayerOrders {
  playerId: string;
  round: number;
  orders: Order[];
}
```

A `move` into a governorate the player does not own is an attack.

## Resolution result (shown to everyone after planning)

```ts
interface Battle {
  at: string;                 // governorate id
  attacker: string;           // player id
  defender: string | null;
  attackerStrength: number;
  defenderStrength: number;
  winner: string | null;
  losses: Record<string, Units>;  // player id -> units lost
  captured: boolean;
}

interface RoundResult {
  round: number;
  revealedOrders: PlayerOrders[];
  battles: Battle[];
  newState: MatchState;
}
```

## Open questions on this format

- Do team matches need a separate `Team` object (shared capital, shared resources?), or is `Player.team` enough?
- Should the engine be pure functions, `resolveRound(state, orders, rng) => RoundResult`, so the same code runs in the browser prototype and on the server?
