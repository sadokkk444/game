// Types shared with the UI and data, as in docs/data-format.md.
// Only the types the engine uses so far; more are added with each rule.

export type Terrain = 'mountains' | 'desert' | 'plains' | 'coast' | 'forest' | 'swamp' | 'snow';   // forest, swamp, snow: the fantasy map (#111)
export type UnitType = 'infantry' | 'archer' | 'cavalry';
export type HeroId = 'veyra' | 'korrik' | 'draxen' | 'brakka' | 'tivor' | 'mirell';

export type Units = Record<UnitType, number>;

export interface BattleSide {
  player: string | null;      // null for a neutral garrison
  strength: number;
  units: Units;               // the units that fought, before the losses, without the hero (0 of each: a hero alone, or an empty governorate)
}

export interface Battle {
  kind: 'assault' | 'crossed' | 'attackers';
  at: string;                 // governorate id; for 'crossed', one end of the border
  from?: string;              // 'crossed' only: the other end of the border
  sides: BattleSide[];
  winner: string | null;
  losses: Record<string, Units>;  // player id -> units lost (a neutral garrison is not listed)
  captured: boolean;
}

// ---- Static data (data/) ----

// The fantasy map's 8 regions (#106).
export type RegionId = 'the-heartlands' | 'greenwood' | 'sapphire-coast' | 'frostpeaks'
                     | 'southern-sands' | 'northmarch' | 'golden-fields' | 'shadow-hills';

export interface Governorate {
  id: string;
  name: { ar: string; en: string };
  region: RegionId;
  terrain: Terrain;
  value: 1 | 2 | 3;           // wealth from real population: sets attack income and the recruit limit
  neighbours: string[];
}

export type Theme = 'history' | 'geography' | 'sport' | 'cooking' | 'culture' | 'science';

export interface Question {
  id: string;
  theme: Theme;
  kind: 'choice' | 'number' | 'true-false';
  text: { ar: string; en: string };
  options?: { ar: string[]; en: string[] };
  answer: number;
  margin?: number;
  source: string;
}

// ---- Match state ----

export type Resource = 'attack' | 'defence';
export type Phase = 'lobby' | 'split' | 'capital' | 'question' | 'planning'
                  | 'reveal' | 'resolution' | 'round-end' | 'finished';

export interface Team {
  id: string;
  name: string;
  members: string[];
  capital?: string;
}

export interface Player {
  id: string;
  name: string;
  team?: string;
  hero: HeroId;
  attack: number;
  defence: number;
  bonusTo: Resource;
  capital?: string;
  controlPoints: number;
  heroAt?: string;
  heroWoundedUntilRound?: number;
  spellsUsed: number;
  lastSpellRound?: number;
  traitorUntilRound?: number;
  weakenedUntilRound?: number;
  rebel: boolean;
  formerGovernorates: string[];
}

export interface GovernorateState {
  owner: string | null;
  units: Units;
  recruiting: Units;
  fort: 0 | 1 | 2;
  depot: boolean;
  watchtower: boolean;
  protectedUntilRound?: number;
  shieldedRound?: number;
  dugInRound?: number;        // dug in: its defenders get +8% in this round
}

export interface Pact {
  a: string;
  b: string;
  untilRound: number;
}

// An offer made in one round, which the other player can accept in the next round.
export interface PactOffer {
  from: string;
  to: string;
  round: number;
  payment?: { attack?: number; defence?: number };
}

export interface SplitState {
  questionIndex: number;
  pickOrder: string[];
}

export interface MatchState {
  matchId: string;
  mode: 'solo' | 'teams';
  round: number;
  phase: Phase;
  phaseEndsAt: number;
  warEndsAt?: number;
  players: Player[];
  teams?: Team[];
  governorates: Record<string, GovernorateState>;
  pacts: Pact[];
  pactOffers?: PactOffer[];   // offers made last round, waiting for an answer this round
  split?: SplitState;
  currentQuestionId?: string;
  seedSecret: string;
}

export interface Answer {
  playerId: string;
  questionId: string;
  value: number;
  receivedAt: number;
}

// ---- Orders ----

export type Order =
  | { type: 'recruit';  at: string; unit: UnitType; count: number }
  | { type: 'move';     path: string[]; units: Units; withHero?: boolean }
  | { type: 'build';    at: string; building: 'fort' | 'depot' | 'watchtower' }
  | { type: 'phantom';  from: string; to: string }
  | { type: 'spell';    hero: HeroId; target?: string; targets?: string[]; move?: number }
  | { type: 'pact-offer';  to: string; payment?: { attack?: number; defence?: number } }
  | { type: 'pact-accept'; from: string }
  | { type: 'capital';  at: string }
  | { type: 'bonus';    to: Resource }
  | { type: 'gift';     to: string; attack?: number; defence?: number }
  | { type: 'rebel-recruit'; at: string; units: Units };

export interface PlayerOrders {
  playerId: string;
  round: number;
  orders: Order[];
}

export interface Redirect {
  playerId: string;
  round: number;
  move: number;
  path: string[];
}

// ---- Resolution ----

export type MatchEvent =
  | { type: 'captured'; at: string; by: string; from: string | null }
  | { type: 'capital-fell'; at: string; by: string; owner: string; taken: { attack: number; defence: number } }
  | { type: 'hero-wounded'; player: string; untilRound: number }
  | { type: 'region-completed'; region: RegionId; by: string }
  | { type: 'upkeep-removed'; player: string; removed: Record<string, Units> }
  | { type: 'traitor'; player: string; untilRound: number }
  | { type: 'pact-signed'; a: string; b: string; untilRound: number }
  | { type: 'spell'; player: string; hero: HeroId }
  | { type: 'became-rebel'; player: string }
  | { type: 'rebel-returned'; player: string; at: string }
  | { type: 'spoils'; player: string; at: string; attack: number };

export interface RoundResult {
  round: number;
  revealedOrders: PlayerOrders[];
  redirects: Redirect[];
  battles: Battle[];
  events: MatchEvent[];
  newState: MatchState;
}

// ---- Fog of war: what a phone receives ----

export type ArmySize = 'small' | 'medium' | 'large';

export interface GovernorateView {
  owner: string | null;
  units?: Units;
  size?: ArmySize;
  recruiting?: Units;
  fort?: 0 | 1 | 2;
  depot?: boolean;
  watchtower?: boolean;
  protectedUntilRound?: number;
  shieldedRound?: number;
  dugInRound?: number;        // visible governorates only
}

export type PlayerSummary = Omit<Player, 'attack' | 'defence' | 'bonusTo' | 'heroAt'> & {
  attack?: number;
  defence?: number;
  bonusTo?: Resource;
  heroAt?: string;
};

export interface SeenMove {
  type: 'move';
  path: string[];
  size: ArmySize;
  units?: Units;
  withHero?: boolean;
  phantom?: true;
}

export type SeenOrder =
  | Exclude<Order, { type: 'move' } | { type: 'phantom' } | { type: 'bonus' }>
  | SeenMove;

export interface SeenOrders {
  playerId: string;
  round: number;
  orders: SeenOrder[];
}

/** A player's place in the ranking: most governorates, then most control points. */
export interface Standing {
  player: string;
  governorates: number;
  controlPoints: number;
}

/** MatchState as a phone sees it: no seedSecret, and governorates and players through the fog. */
export type MatchStateView = Omit<MatchState, 'governorates' | 'players' | 'seedSecret'> & {
  governorates: Record<string, GovernorateView>;
  players: PlayerSummary[];
  greatWarAt?: number;        // when the Great War (the last 3 minutes) starts; set with warEndsAt
};

export interface PlayerView {
  playerId: string;
  state: MatchStateView;
  myOrders?: PlayerOrders;
  revealed?: { at: string; orders: SeenOrder[] }[];
  ranking: Standing[];        // the current ranking, first place first
  pickable?: string[];        // governorates this player may choose now: their turn in the split, or the capital choice
}

export interface RoundResultView {
  round: number;
  revealedOrders: SeenOrders[];
  battles: Battle[];
  events: MatchEvent[];
  view: PlayerView;
}
