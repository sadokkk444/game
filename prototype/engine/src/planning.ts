// Planning help for a phone that runs no rules (the Unity app): what each order costs and does, and
// what the player may add next. docs/data-format.md, "For the Unity app (#97)".
// Everything here is worked out from what the player may see, never from hidden armies, buildings
// or other players' orders.
import { BATTLE, assaultWinChance } from './battle.ts';
import type { Army } from './battle.ts';
import { ECONOMY, buildingCost } from './economy.ts';
import type { Building } from './economy.ts';
import { FRIENDS, isAlly } from './friends.ts';
import { ROUND_QUESTION, START, TIMING, findPlayer, ownedBy } from './match.ts';
import type { GameMap } from './match.ts';
import { checkOneMore, checkOrderList, checkOrders, checkRedirect, leaderOf } from './round.ts';
import type { OrderChecks, OrderError } from './round.ts';
import type { MatchState, Order, PlayerOrders, PlayerView, UnitType, Units } from './types.ts';
import { UNIT_TYPES, emptyUnits } from './units.ts';
import { viewFor } from './view.ts';

export interface OrderDetail {
  cost: { attack: number; defence: number };   // what the order will spend (paid after the battles); 0 for an order with an error
  winChance?: number;         // attacks with no error only, 0 to 1
}

export interface Target {
  at: string;
  path: string[];             // the 'move' order's path: [here, at], or [here, through, at] through the player's own governorate
  attack: boolean;            // `at` is not the player's: the move is an attack
  cavalryOnly: boolean;       // a 2-step path: only an army of cavalry alone may take it
  error: OrderError | null;   // why no army may go there now, or null
}

export interface GovernorateOptions {
  free: Units;                // ready units that no move order uses yet
  hero: boolean;              // the player's hero is here, not wounded and not moving yet
  recruit: Units;             // the most of each unit type one more 'recruit' order may add here (0: none)
  build: Record<Building, { cost: number; error: OrderError | null }>;
  targets: Target[];          // every governorate an army from here could reach
  phantom: string[];          // neighbours a 'phantom' order from here may show an army going to
}

export interface SpellOption {
  error: OrderError | null;   // why no spell can be added now, or null
  targets?: string[];         // the governorates the spell may target: Korrik picks 1, Veyra 2; Brakka's is where she stands
  moves?: number[];           // Tivor: indices, in the order list, of the attacks his spell may go with
}

/** What the player may add to the orders already sent. */
export interface PlanningOptions {
  left: { attack: number; defence: number };   // resources left after the orders so far
  governorates: Record<string, GovernorateOptions>;   // each of the player's own governorates
  spell: SpellOption;
  capital: string[];          // where a 'capital' order may put a new capital: solo mode, after losing it; else empty
  pactOffer: string[];        // players a 'pact-offer' may go to
  pactAccept: string[];       // players whose offer a 'pact-accept' may take
  gift: string[];             // rebels only: players a 'gift' may go to
  rebelArmy: string[];        // rebels only: former governorates where a 'rebel-recruit' army may appear this round
}

/** Draxen's change of order at the reveal: one of his moves, and where it may go instead. */
export interface RedirectOption {
  move: number;               // index of one of his 'move' orders
  targets: Target[];          // from the same start
}

/** The engine's tuning numbers, for help texts and labels in the app (never to decide what is allowed). */
export interface RulesView {
  timing: { [K in keyof typeof TIMING]: number };
  start: { [K in keyof typeof START]: number };
  economy: {
    income: { attackBase: number; valueDivisor: number; defence: number };
    unitCost: Units;
    phantomCost: number;
    upkeepPerUnits: number;
    buildingCost: Record<Building, number>;
    fortMax: number;
    depotBonus: number;
    regionBonus: Record<string, number>;
    draxenConquest: number;
    spoilsShare: number;
    tivorDiscount: number;
    mirellBonus: number;
    maxUnitsPerGovernorate: number;
  };
  battle: {
    baseStrength: Units;
    beats: Record<UnitType, UnitType>;
    counterBonus: number; archerFortBonus: number; cavalryPlainsBonus: number;
    archerForestBonus: number; swampAttack: number; snowDefence: number;   // (#111)
    fortBonus: number[];
    mountainsDefence: number; desertAttack: number; korrikAttack: number; brakkaDefence: number;
    traitorPenalty: number; leaderBonus: number; digIn: number; luckMin: number; luckMax: number;
  };
  friends: { [K in keyof typeof FRIENDS]: number };
  roundQuestion: { reward: number };
}

export function rulesView(): RulesView {
  return {
    timing: { ...TIMING },
    start: { ...START },
    economy: {
      ...ECONOMY,
      income: { ...ECONOMY.income },
      unitCost: { ...ECONOMY.unitCost },
      buildingCost: { ...ECONOMY.buildingCost },
      regionBonus: Object.fromEntries(Object.entries(ECONOMY.regionBonus).map(([size, bonus]) => [String(size), bonus])),
    },
    battle: {
      ...BATTLE,
      baseStrength: { ...BATTLE.baseStrength },
      beats: { ...BATTLE.beats },
      fortBonus: [...BATTLE.fortBonus],
    },
    friends: { ...FRIENDS },
    roundQuestion: { ...ROUND_QUESTION },
  };
}

// The middle of each army size band (small 1-3, medium 4-6, large 7-10), as infantry.
const SIZE_GUESS = { small: 2, medium: 5, large: 8.5 } as const;

const BUILDINGS: readonly Building[] = ['fort', 'depot', 'watchtower'];

// Spell errors that mean no spell at all this round, whatever the target.
const NO_SPELL = new Set<OrderError>(['unknown-player', 'rebel', 'wrong-hero', 'one-spell', 'no-spells-left', 'spell-cooldown', 'hero-wounded']);

const targetOf = (order: Extract<Order, { type: 'move' }>): string => order.path[order.path.length - 1]!;

/**
 * The defence of governorate `at` as one player sees it: the exact units where it is visible,
 * otherwise the middle of its army size (or nobody); a hidden fort counts as none, except at a
 * capital (level 1). The defender's hero and dig-in count only where the player sees them.
 */
export function defenceAsSeen(view: PlayerView, at: string): { defender: Army; fort: 0 | 1 | 2; dugIn: boolean } {
  const s = view.state;
  const gov = s.governorates[at]!;
  const units = gov.units ?? (gov.size ? { ...emptyUnits(), infantry: SIZE_GUESS[gov.size] } : emptyUnits());
  const owner = gov.owner === null ? undefined : s.players.find((p) => p.id === gov.owner);
  const capital = s.players.some((p) => p.capital === at) || (s.teams ?? []).some((t) => t.capital === at);
  const defender: Army = {
    player: gov.owner,
    units,
    ...(owner && owner.heroAt === at ? { hero: owner.hero } : {}),
    ...(owner?.weakenedUntilRound !== undefined && owner.weakenedUntilRound >= s.round ? { weakened: true } : {}),
  };
  return { defender, fort: gov.fort ?? (capital ? 1 : 0), dugIn: gov.dugInRound === s.round };
}

/**
 * The chance that all of the player's valid attacks on `at` in `orders`, together, win against
 * the defence as the player sees it. Other players' attacks, spells and Draxen's change of order
 * are left out.
 */
function attackChance(
  state: MatchState, map: GameMap, playerId: string, orders: Order[], results: (OrderError | null)[], view: PlayerView, at: string,
): number {
  const player = findPlayer(state, playerId);
  const units = emptyUnits();
  let withHero = false;
  orders.forEach((o, i) => {
    if (o.type !== 'move' || results[i] !== null || targetOf(o) !== at) return;
    for (const k of UNIT_TYPES) units[k] += o.units[k];
    withHero ||= o.withHero === true;
  });
  const attacker: Army = {
    player: playerId,
    units,
    ...(withHero ? { hero: player.hero } : {}),
    ...(player.weakenedUntilRound !== undefined && player.weakenedUntilRound >= state.round ? { weakened: true } : {}),
  };
  const seen = defenceAsSeen(view, at);
  return assaultWinChance(attacker, {
    at, terrain: map[at]!.terrain, fort: seen.fort, defender: seen.defender, leader: leaderOf(state), dugIn: seen.dugIn,
  });
}

function detailsFrom(
  state: MatchState, map: GameMap, playerId: string, orders: Order[], checks: OrderChecks, only?: number,
): OrderDetail[] {
  let view: PlayerView | undefined;
  return orders.map((order, i): OrderDetail => {
    const detail: OrderDetail = { cost: { ...checks.costs[i]! } };
    if (only !== undefined && i !== only) return detail;
    if (order.type === 'move' && checks.results[i] === null && state.governorates[targetOf(order)]!.owner !== playerId) {
      view ??= viewFor(state, playerId, map);
      detail.winChance = attackChance(state, map, playerId, orders, checks.results, view, targetOf(order));
    }
    return detail;
  });
}

/** One OrderDetail per order: what it spends, and for a valid attack its win chance. */
export function orderDetails(state: MatchState, map: GameMap, playerId: string, orders: Order[]): OrderDetail[] {
  return detailsFrom(state, map, playerId, orders, checkOrderList(state, map, playerId, orders));
}

/** Checks one more order after `orders` without keeping it: its result and its detail. */
export function previewOrder(
  state: MatchState, map: GameMap, playerId: string, orders: Order[], order: Order,
): { result: OrderError | null; detail: OrderDetail } {
  const all = [...orders, order];
  const checks = checkOrderList(state, map, playerId, all);
  const i = orders.length;
  return { result: checks.results[i]!, detail: detailsFrom(state, map, playerId, all, checks, i)[i]! };
}

/**
 * Every governorate an army from `start` could reach, with one path each: the direct one for a
 * neighbour; otherwise through one of the player's own neighbouring governorates (cavalry only),
 * the first such path with no error if there is one.
 */
function targetsFrom(
  state: MatchState, map: GameMap, playerId: string, start: string, errorOf: (path: string[]) => OrderError | null,
): Target[] {
  const near = map[start]!.neighbours;
  const paths = new Map<string, string[][]>();
  for (const at of near) if (at !== start) paths.set(at, [[start, at]]);
  for (const through of near) {
    if (state.governorates[through]?.owner !== playerId) continue;
    for (const at of map[through]!.neighbours) {
      if (at === start || near.includes(at)) continue;
      paths.set(at, [...(paths.get(at) ?? []), [start, through, at]]);
    }
  }
  return [...paths].map(([at, options]) => {
    const checked = options.map((path) => ({ path, error: errorOf(path) }));
    const best = checked.find((c) => c.error === null) ?? checked[0]!;
    return {
      at,
      path: best.path,
      attack: state.governorates[at]!.owner !== playerId,
      cavalryOnly: best.path.length === 3,
      error: best.error,
    };
  });
}

/** What the player may add to `orders`, as checkOrders would check it at the end of the list. */
export function planningOptions(state: MatchState, map: GameMap, playerId: string, orders: Order[]): PlanningOptions {
  const player = findPlayer(state, playerId);
  const checks = checkOrderList(state, map, playerId, orders);
  const more = (order: Order): OrderError | null => checkOneMore(state, map, playerId, orders, checks, order).error;
  const left = { attack: player.attack - checks.queued.attack, defence: player.defence - checks.queued.defence };
  const heroFree = (player.heroWoundedUntilRound === undefined || player.heroWoundedUntilRound < state.round) && !checks.heroUsed;
  const owned = ownedBy(state, playerId);

  const governorates: Record<string, GovernorateOptions> = {};
  for (const id of owned) {
    const units = state.governorates[id]!.units;
    const sent = checks.sent[id] ?? emptyUnits();
    const free: Units = { infantry: units.infantry - sent.infantry, archer: units.archer - sent.archer, cavalry: units.cavalry - sent.cavalry };
    const hero = heroFree && player.heroAt === id;
    const recruit = emptyUnits();
    for (const unit of UNIT_TYPES) {
      while (recruit[unit] < ECONOMY.maxUnitsPerGovernorate && more({ type: 'recruit', at: id, unit, count: recruit[unit] + 1 }) === null) {
        recruit[unit] += 1;
      }
    }
    const build = Object.fromEntries(BUILDINGS.map((building) => [building, {
      cost: buildingCost(player, id, building),
      error: more({ type: 'build', at: id, building }),
    }])) as GovernorateOptions['build'];
    // The smallest army that could take a path: one unit (cavalry for 2 steps), or the hero alone.
    const probe = (path: string[]): Order => {
      const type: UnitType | undefined = path.length === 3 ? (free.cavalry > 0 ? 'cavalry' : undefined) : UNIT_TYPES.find((k) => free[k] > 0);
      if (type === undefined && hero) return { type: 'move', path, units: emptyUnits(), withHero: true };
      return { type: 'move', path, units: { ...emptyUnits(), [type ?? (path.length === 3 ? 'cavalry' : 'infantry')]: 1 } };
    };
    governorates[id] = {
      free,
      hero,
      recruit,
      build,
      targets: targetsFrom(state, map, playerId, id, (path) => more(probe(path))),
      phantom: map[id]!.neighbours.filter((to) => more({ type: 'phantom', from: id, to }) === null),
    };
  }

  const general = more({ type: 'spell', hero: player.hero });
  const spell: SpellOption = { error: general !== null && NO_SPELL.has(general) ? general : null };
  if (spell.error === null) {
    switch (player.hero) {
      case 'veyra':
        spell.targets = Object.keys(state.governorates).filter((id) => !isAlly(state, playerId, state.governorates[id]!.owner));
        break;
      case 'korrik':
        spell.targets = owned.filter((id) => more({ type: 'spell', hero: 'korrik', target: id }) === null);
        break;
      case 'brakka':
        spell.targets = player.heroAt !== undefined && more({ type: 'spell', hero: 'brakka', target: player.heroAt }) === null
          ? [player.heroAt] : [];
        break;
      case 'tivor':
        spell.moves = orders.flatMap((_, i) => (more({ type: 'spell', hero: 'tivor', move: i }) === null ? [i] : []));
        break;
      default:
        break;
    }
  }

  const others = state.players.filter((p) => p.id !== playerId).map((p) => p.id);
  return {
    left,
    governorates,
    spell,
    capital: state.mode === 'solo' && player.capital === undefined ? owned : [],
    pactOffer: others.filter((to) => more({ type: 'pact-offer', to }) === null),
    pactAccept: others.filter((from) => more({ type: 'pact-accept', from }) === null),
    gift: player.rebel
      ? others.filter((to) => more({ type: 'gift', to, ...(left.attack > 0 ? { attack: 1 } : { defence: 1 }) }) === null)
      : [],
    rebelArmy: player.rebel
      ? player.formerGovernorates.filter((at) => more({ type: 'rebel-recruit', at, units: { ...emptyUnits(), infantry: 1 } }) === null)
      : [],
  };
}

/**
 * Draxen's choices at the reveal: each of the player's valid moves, and every other place it may
 * go from the same start (checkRedirect decides). Empty unless the player declared a valid Draxen
 * spell this round. `state` is the state at the start of the round.
 */
export function redirectOptions(state: MatchState, map: GameMap, orders: PlayerOrders): RedirectOption[] {
  const { playerId } = orders;
  const results = checkOrders(state, map, playerId, orders.orders);
  if (!orders.orders.some((o, i) => o.type === 'spell' && o.hero === 'draxen' && results[i] === null)) return [];
  return orders.orders.flatMap((order, move): RedirectOption[] => {
    if (order.type !== 'move' || results[move] !== null) return [];
    const errorOf = (path: string[]) => checkRedirect(state, map, orders, { playerId, round: state.round, move, path });
    const targets = targetsFrom(state, map, playerId, order.path[0]!, errorOf).filter((t) => t.at !== targetOf(order));
    return [{ move, targets }];
  });
}
