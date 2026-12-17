// The war round: moving armies, battles and the end of the round.
// docs/design-v0.4.md, "The round", "Army and battles", "Capital", "Endgame and balance".
import { resolveAssault, resolveCrossed } from './battle.ts';
import {
  ECONOMY, applyEconomyOrders, checkEconomyOrder, completedRegions, emptyQueue, endRoundEconomy, isEconomyOrder,
} from './economy.ts';
import type { EconomyError, Queued } from './economy.ts';
import {
  FRIENDS, canSign, checkFriendOrder, emptyFriendQueue, isFriendOrder, pactBetween, unitsCost,
} from './friends.ts';
import type { FriendError, FriendQueue, SpellOrder } from './friends.ts';
import type { Army } from './battle.ts';
import { TIMING, clone, findPlayer, isGreatWar, ownedBy } from './match.ts';
import type { GameMap } from './match.ts';
import type { Rng } from './rng.ts';
import type {
  Battle, MatchEvent, MatchState, Order, PactOffer, Player, PlayerOrders, Redirect, RoundResult, Standing, Terrain, Units,
} from './types.ts';
import { UNIT_TYPES, emptyUnits, totalUnits } from './units.ts';

/** Terrains where cavalry move only 1 governorate: a 2-step path through any of them is refused (#111 adds swamp and snow). */
const NO_CAVALRY_RUN: ReadonlySet<Terrain> = new Set<Terrain>(['mountains', 'desert', 'swamp', 'snow']);
export const ARMY = { maxUnitsPerGovernorate: 10 } as const;

type MoveOrder = Extract<Order, { type: 'move' }>;

function isWholeUnits(units: Units): boolean {
  return Object.values(units).every((n) => Number.isInteger(n) && n >= 0);
}

function heroIsFree(player: Player, round: number): boolean {
  return player.heroWoundedUntilRound === undefined || player.heroWoundedUntilRound < round;
}

/** Why a move is refused. The UI shows each code as a message in Arabic and English. */
export type MoveError =
  | 'unknown-player' | 'unknown-governorate' | 'path-length' | 'not-neighbour' | 'not-your-governorate'
  | 'not-whole-units' | 'no-units' | 'not-enough-units' | 'hero-not-there' | 'hero-wounded'
  | 'hero-already-moving' | 'cavalry-only' | 'path-not-own' | 'cavalry-terrain' | 'team-mate'
  | 'protected' | 'over-10-units';

/** Why any order is refused: moves, recruits, buildings and phantom armies. */
export type OrderError = MoveError | EconomyError | FriendError;

/**
 * Checks one move order against the state at the start of the round.
 * Returns null if the move is allowed, or a code saying why not.
 * `alreadySent` counts the units the player's earlier moves already take from each governorate.
 */
export function checkMove(
  state: MatchState, map: GameMap, playerId: string, order: MoveOrder,
  alreadySent: Record<string, Units> = {},
): MoveError | null {
  const player = state.players.find((p) => p.id === playerId);
  if (!player) return 'unknown-player';
  const { path, units } = order;
  if (path.length < 2 || path.length > 3) return 'path-length';
  if (!path.every((id) => map[id] && state.governorates[id])) return 'unknown-governorate';
  for (let i = 1; i < path.length; i++) {
    if (!map[path[i - 1]!]!.neighbours.includes(path[i]!)) return 'not-neighbour';
  }
  const start = path[0]!;
  const target = path[path.length - 1]!;
  if (state.governorates[start]!.owner !== playerId) return 'not-your-governorate';
  if (!isWholeUnits(units)) return 'not-whole-units';
  if (totalUnits(units) === 0 && !order.withHero) return 'no-units';

  const sent = alreadySent[start] ?? emptyUnits();
  const there = state.governorates[start]!.units;
  if (units.infantry + sent.infantry > there.infantry
    || units.archer + sent.archer > there.archer
    || units.cavalry + sent.cavalry > there.cavalry) return 'not-enough-units';

  if (order.withHero) {
    if (player.heroAt !== start) return 'hero-not-there';
    if (!heroIsFree(player, state.round)) return 'hero-wounded';
  }

  if (path.length === 3) {
    if (units.infantry > 0 || units.archer > 0) return 'cavalry-only';
    if (state.governorates[path[1]!]!.owner !== playerId) return 'path-not-own';
    if (path.some((id) => NO_CAVALRY_RUN.has(map[id]!.terrain))) {
      return 'cavalry-terrain';
    }
  }

  const targetOwner = state.governorates[target]!.owner;
  if (targetOwner !== playerId) {
    const teammate = player.team !== undefined
      && state.players.some((p) => p.id === targetOwner && p.team === player.team);
    if (teammate) return 'team-mate';
    const protectedUntil = state.governorates[target]!.protectedUntilRound;
    if (protectedUntil !== undefined && protectedUntil >= state.round) return 'protected';
  }
  return null;
}

/** What a player's earlier orders in the list already use, while their orders are checked one by one. */
export interface OrderChecks {
  results: (OrderError | null)[];
  costs: { attack: number; defence: number }[];   // what each order spends (0 for an order with an error)
  sent: Record<string, Units>;          // units that valid moves take from each governorate
  toTarget: Record<string, number>;     // units that valid attacks send to each governorate
  queued: Queued;
  fq: FriendQueue;
  heroUsed: boolean;
}

function freshChecks(): OrderChecks {
  return { results: [], costs: [], sent: {}, toTarget: {}, queued: emptyQueue(), fq: emptyFriendQueue(), heroUsed: false };
}

function copyChecks(c: OrderChecks): OrderChecks {
  const q = c.queued;
  return {
    results: [...c.results],
    costs: [...c.costs],
    sent: Object.fromEntries(Object.entries(c.sent).map(([k, u]) => [k, { ...u }])),
    toTarget: { ...c.toTarget },
    queued: {
      attack: q.attack, defence: q.defence, recruits: { ...q.recruits }, forts: { ...q.forts },
      buildings: new Set(q.buildings), recruited: { ...q.recruited },
    },
    fq: { spell: c.fq.spell, rebelArmy: c.fq.rebelArmy, offers: new Set(c.fq.offers), accepts: new Set(c.fq.accepts) },
    heroUsed: c.heroUsed,
  };
}

/** Checks the next order of the list against what the earlier ones use, and adds what it uses. */
function checkNext(state: MatchState, map: GameMap, playerId: string, order: Order, c: OrderChecks): OrderError | null {
  const known = state.players.some((p) => p.id === playerId);
  const before = { attack: c.queued.attack, defence: c.queued.defence };
  const error = ((): OrderError | null => {
    if (isEconomyOrder(order)) {
      if (!known) return 'unknown-player';
      return checkEconomyOrder(state, map, playerId, order, c.queued);
    }
    if (isFriendOrder(order)) {
      if (!known) return 'unknown-player';
      return checkFriendOrder(state, map, playerId, order, c.queued, c.fq);
    }
    if (order.type !== 'move') return null;
    if (order.withHero && c.heroUsed) return 'hero-already-moving';
    const moveError = checkMove(state, map, playerId, order, c.sent);
    if (moveError) return moveError;
    const target = order.path[order.path.length - 1]!;
    if (state.governorates[target]!.owner !== playerId) {
      const total = (c.toTarget[target] ?? 0) + totalUnits(order.units);
      if (total > ARMY.maxUnitsPerGovernorate) return 'over-10-units';
      c.toTarget[target] = total;
    }
    const start = order.path[0]!;
    c.sent[start] = addUnits(c.sent[start] ?? emptyUnits(), order.units);
    if (order.withHero) c.heroUsed = true;
    return null;
  })();
  c.results.push(error);
  c.costs.push(error === null
    ? { attack: c.queued.attack - before.attack, defence: c.queued.defence - before.defence }
    : { attack: 0, defence: 0 });
  return error;
}

/** Tivor's spell names one of the player's own valid attacks, by its index in the list. */
function tivorError(state: MatchState, playerId: string, orders: Order[], results: (OrderError | null)[], i: number): OrderError | null {
  const order = orders[i];
  if (order?.type !== 'spell' || order.hero !== 'tivor' || results[i] !== null) return results[i] ?? null;
  const target = orders[order.move!];
  if (target?.type !== 'move' || results[order.move!] !== null
    || state.governorates[target.path[target.path.length - 1]!]!.owner === playerId) return 'bad-target';
  return null;
}

/**
 * checkOrders, with what the orders use: each order's cost, and what one more order would find
 * (see `checkOneMore`).
 */
export function checkOrderList(state: MatchState, map: GameMap, playerId: string, orders: Order[]): OrderChecks {
  const c = freshChecks();
  for (const order of orders) checkNext(state, map, playerId, order, c);
  const results = c.results.map((_, i) => tivorError(state, playerId, orders, c.results, i));
  results.forEach((r, i) => {
    if (r !== null && c.results[i] === null) c.costs[i] = { attack: 0, defence: 0 };
  });
  c.results = results;
  return c;
}

/**
 * Checks one more order after `orders` (already checked into `checks`) without keeping it:
 * the same result as checkOrders gives it at the end of the list.
 */
export function checkOneMore(
  state: MatchState, map: GameMap, playerId: string, orders: Order[], checks: OrderChecks, order: Order,
): { error: OrderError | null; cost: { attack: number; defence: number } } {
  const c = copyChecks(checks);
  checkNext(state, map, playerId, order, c);
  const i = orders.length;
  const error = tivorError(state, playerId, [...orders, order], c.results, i);
  return { error, cost: error === null ? c.costs[i]! : { attack: 0, defence: 0 } };
}

/**
 * Checks all of a player's orders in order, the way resolution sees them: one result per order,
 * null for an allowed move and for every other kind of order. An order with an error is ignored
 * at resolution. Checks what one order cannot see alone: units already sent by earlier moves,
 * the hero going with one army only, at most 10 units attacking one governorate, and the
 * resources and building slots taken by earlier recruit, build and phantom orders.
 */
export function checkOrders(state: MatchState, map: GameMap, playerId: string, orders: Order[]): (OrderError | null)[] {
  return checkOrderList(state, map, playerId, orders).results;
}

/**
 * Checks Draxen's change of order at the reveal: the player declared a valid Draxen spell this
 * round, `move` is one of their valid move orders (its index in the list), and the new path has
 * the same start and is a valid move with the rest of their orders.
 */
export function checkRedirect(state: MatchState, map: GameMap, orders: PlayerOrders, redirect: Redirect): OrderError | null {
  if (redirect.playerId !== orders.playerId || redirect.round !== state.round) return 'bad-target';
  const before = checkOrders(state, map, orders.playerId, orders.orders);
  if (!orders.orders.some((o, i) => o.type === 'spell' && o.hero === 'draxen' && before[i] === null)) return 'no-spell';
  const original = orders.orders[redirect.move];
  if (original?.type !== 'move' || before[redirect.move] !== null) return 'bad-target';
  if (redirect.path[0] !== original.path[0]) return 'bad-target';
  const changed = orders.orders.map((o, i) => (i === redirect.move ? { ...original, path: [...redirect.path] } : o));
  return checkOrders(state, map, orders.playerId, changed)[redirect.move] ?? null;
}

/** The leader: the player with strictly the most governorates at the start of the round; nobody on a tie. */
export function leaderOf(state: MatchState): string | null {
  const counts = state.players.map((p) => ({ id: p.id, n: ownedBy(state, p.id).length }));
  counts.sort((a, b) => b.n - a.n);
  const [first, second] = counts;
  if (!first || first.n === 0 || (second && second.n === first.n)) return null;
  return first.id;
}

interface Move {
  player: string;
  path: string[];
  units: Units;
  withHero: boolean;
  rebel?: true;             // a rebel army: it appears where it attacks and leaves nowhere
}

const from = (m: Move) => m.path[m.path.length - 2]!;
const to = (m: Move) => m.path[m.path.length - 1]!;

function addUnits(a: Units, b: Units): Units {
  return { infantry: a.infantry + b.infantry, archer: a.archer + b.archer, cavalry: a.cavalry + b.cavalry };
}

/**
 * Resolves a round after planning: all orders are revealed and resolve together.
 *
 * Order of resolution:
 * 1. New capitals for players who lost theirs (no free fort), and bonus choices.
 *    Spells are cast: Brakka's shield is placed; Draxen's change of order (a Redirect) replaces one move.
 * 2. Valid moves leave their governorates; rebel armies are paid and appear. Invalid orders are
 *    ignored; a player who sent no orders keeps every army in place, defending. A move or rebel
 *    army aimed at a shielded governorate is cancelled and stays home (a rebel army costs nothing).
 *    An attack on a pact partner makes the attacker a traitor (after the battles).
 * 3. Moves into the player's own governorates arrive and defend there. A move that would bring
 *    more than 10 units is cancelled.
 * 4. Crossed attacks fight on the border; the survivor goes on.
 * 5. Attacks on each governorate, in governorate order: several armies of one player are merged
 *    (at most 10 units together; a move over that is ignored); attackers are taken in player id order.
 *    Tivor's spell first destroys one fort level there. A rebel who captures a governorate is a
 *    normal player again, with it as capital. Then half of Mirell's fallen units come back at her capital.
 * 6. Recruits, buildings and phantom armies are paid and placed in governorates still owned
 *    (an order that no longer fits is skipped and costs nothing); new units are ready next round.
 *    Korrik's 3 free infantry join the recruits; rebels' gifts are paid.
 * 7. Regions completed this round are announced.
 * 8. Pacts: betrayals are marked, then accepted offers (and offers both players made to each other)
 *    are signed and paid; this round's other offers wait for an answer next round; ended pacts go.
 * 9. Wounded heroes go back to the capital; players with no governorate become rebels.
 * 10. Dig in: a governorate its owner held all round, with no units leaving it (no move, no attack),
 *    is dug in next round (+8% defence). Recruits arriving do not break it.
 * Draxen gains +1 of the player's choice for each governorate he captures. A defender who wins
 * a battle in their own governorate gains half (rounded down) of the attacker's lost units' cost
 * as attack (spoils of defence).
 */
export function resolveRound(
  state: MatchState, orders: PlayerOrders[], redirects: Redirect[], rng: Rng, map: GameMap,
): RoundResult {
  const round = state.round;
  const next = clone(state);
  next.phase = 'resolution';
  next.phaseEndsAt = state.phaseEndsAt + TIMING.resolutionMs;
  const events: MatchEvent[] = [];
  const battles: Battle[] = [];
  const leader = leaderOf(state);
  const revealed = orders.filter((o) => o.round === round && state.players.some((p) => p.id === o.playerId));

  // 1. New capitals, and bonus choices (they count for this round's gains).
  for (const { playerId, orders: list } of revealed) {
    const player = findPlayer(next, playerId);
    for (const order of list) {
      if (order.type === 'bonus') player.bonusTo = order.to;
      if (order.type === 'capital' && player.capital === undefined && next.mode === 'solo'
        && next.governorates[order.at]?.owner === playerId) {
        player.capital = order.at;
        if (player.heroAt === undefined) player.heroAt = order.at;
      }
    }
  }

  // Every player's orders, checked once against the start of the round; Draxen's change applied.
  const spells = new Map<string, SpellOrder>();
  const finalOrders = new Map<string, Order[]>();
  const applied: Redirect[] = [];
  for (const po of revealed) {
    const results = checkOrders(next, map, po.playerId, po.orders);
    const spell = po.orders.find((o, i): o is SpellOrder => o.type === 'spell' && results[i] === null);
    if (spell) spells.set(po.playerId, spell);
    let list = po.orders;
    const redirect = redirects.find((r) => r.playerId === po.playerId && r.round === round);
    if (spell?.hero === 'draxen' && redirect && checkRedirect(next, map, po, redirect) === null) {
      list = list.map((o, i) => (i === redirect.move && o.type === 'move' ? { ...o, path: [...redirect.path] } : o));
      applied.push(redirect);
    }
    finalOrders.set(po.playerId, list);
  }
  const checked = new Map([...finalOrders].map(([id, list]) => [id, checkOrders(next, map, id, list)] as const));
  for (const [playerId, spell] of [...spells].sort(([x], [y]) => (x < y ? -1 : 1))) {
    const player = findPlayer(next, playerId);
    player.spellsUsed += 1;
    player.lastSpellRound = round;
    events.push({ type: 'spell', player: playerId, hero: spell.hero });
    if (spell.hero === 'brakka') next.governorates[spell.target!]!.shieldedRound = round;
  }
  const shielded = (at: string, playerId: string) =>
    next.governorates[at]!.shieldedRound === round && next.governorates[at]!.owner !== playerId;

  // 2. Valid moves leave; rebel armies appear.
  const moves: Move[] = [];
  const traitors = new Map<string, string[]>();          // traitor -> partners attacked
  for (const [playerId, list] of finalOrders) {
    const results = checked.get(playerId)!;
    list.forEach((order, i) => {
      if (results[i] !== null) return;
      let m: Move;
      if (order.type === 'move') {
        m = { player: playerId, path: [...order.path], units: { ...order.units }, withHero: order.withHero === true };
      } else if (order.type === 'rebel-recruit') {
        m = { player: playerId, path: [order.at, order.at], units: { ...order.units }, withHero: false, rebel: true };
      } else return;
      const owner = state.governorates[to(m)]!.owner;
      if (owner !== null && owner !== playerId && pactBetween(state.pacts, playerId, owner, round)) {
        traitors.set(playerId, [...(traitors.get(playerId) ?? []), owner]);
      }
      if (shielded(to(m), playerId)) return;
      if (m.rebel) findPlayer(next, playerId).attack -= unitsCost(m.units);
      moves.push(m);
    });
  }
  for (const m of moves) {
    if (m.rebel) continue;
    const start = next.governorates[m.path[0]!]!;
    start.units = {
      infantry: start.units.infantry - m.units.infantry,
      archer: start.units.archer - m.units.archer,
      cavalry: start.units.cavalry - m.units.cavalry,
    };
    if (m.withHero) delete findPlayer(next, m.player).heroAt;
  }

  // 3. Moves into own governorates.
  const attacks: Move[] = [];
  const stayedHome = new Set<Move>();                    // cancelled moves: the army never left
  for (const m of moves) {
    const target = next.governorates[to(m)]!;
    if (target.owner !== m.player) { attacks.push(m); continue; }
    if (totalUnits(target.units) + totalUnits(m.units) > ARMY.maxUnitsPerGovernorate) {
      const start = next.governorates[m.path[0]!]!;
      start.units = addUnits(start.units, m.units);       // cancelled: the army stays home
      stayedHome.add(m);
      if (m.withHero) findPlayer(next, m.player).heroAt = m.path[0]!;
      continue;
    }
    target.units = addUnits(target.units, m.units);
    if (m.withHero) findPlayer(next, m.player).heroAt = to(m);
  }

  const armyOf = (m: Move): Army => {
    const player = findPlayer(next, m.player);
    return {
      player: m.player,
      units: m.units,
      ...(m.withHero ? { hero: player.hero } : {}),
      ...(player.weakenedUntilRound !== undefined && player.weakenedUntilRound >= round ? { weakened: true } : {}),
    };
  };
  const wounded = new Set<string>();

  // 4. Crossed attacks.
  const goingOn: Move[] = [];
  const done = new Set<Move>();
  for (const a of attacks) {
    if (done.has(a)) continue;
    const b = attacks.find((x) => !done.has(x) && x !== a && x.player !== a.player && from(x) === to(a) && to(x) === from(a));
    if (!b) continue;
    done.add(a); done.add(b);
    const r = resolveCrossed({ a: armyOf(a), aFrom: from(a), b: armyOf(b), bFrom: from(b), leader }, rng);
    battles.push(r.battle);
    r.wounded.forEach((id) => wounded.add(id));
    const survivor = r.survivor === 'a' ? a : b;
    goingOn.push({ ...survivor, units: r.army.units, withHero: r.army.hero !== undefined });
  }
  const remaining = [...attacks.filter((m) => !done.has(m)), ...goingOn];

  // 5. Attacks on each governorate.
  const tivorAt = new Map<string, string>();               // governorate -> Tivor's player
  for (const [playerId, spell] of spells) {
    if (spell.hero !== 'tivor') continue;
    const m = finalOrders.get(playerId)![spell.move!];
    if (m?.type === 'move') tivorAt.set(m.path[m.path.length - 1]!, playerId);
  }
  const targets = [...new Set(remaining.map(to))].sort();
  for (const at of targets) {
    const gov = next.governorates[at]!;
    const tivor = tivorAt.get(at);
    if (tivor !== undefined && remaining.some((m) => to(m) === at && m.player === tivor)) {
      gov.fort = Math.max(0, gov.fort - 1) as 0 | 1 | 2;
    }
    const byPlayer = new Map<string, Move>();
    for (const m of remaining.filter((x) => to(x) === at)) {
      const merged = byPlayer.get(m.player);
      byPlayer.set(m.player, merged
        ? { ...merged, units: addUnits(merged.units, m.units), withHero: merged.withHero || m.withHero }
        : m);
    }
    const attackers = [...byPlayer.values()].sort((x, y) => (x.player < y.player ? -1 : 1));

    const ownerId = gov.owner;
    const owner = ownerId !== null ? findPlayer(next, ownerId) : null;
    const defender: Army = {
      player: ownerId,
      units: gov.units,
      ...(owner && owner.heroAt === at ? { hero: owner.hero } : {}),
      ...(owner && owner.weakenedUntilRound !== undefined && owner.weakenedUntilRound >= round ? { weakened: true } : {}),
    };
    const terrain = map[at]!.terrain;
    const result = resolveAssault({
      at, terrain, fort: gov.fort, defender, attackers: attackers.map(armyOf), leader, dugIn: gov.dugInRound === round,
    }, rng);
    battles.push(...result.battles);
    result.wounded.forEach((id) => wounded.add(id));

    // Spoils of defence: only the battle against the defender counts, not the attackers' fight.
    const assault = result.battles.find((b) => b.kind === 'assault');
    if (owner && !result.captured && assault?.winner === ownerId) {
      const lost = Object.entries(assault.losses).reduce((sum, [p, units]) => sum + (p === ownerId ? 0 : unitsCost(units)), 0);
      const attack = Math.floor(lost * ECONOMY.spoilsShare);
      if (attack > 0) {
        owner.attack += attack;
        events.push({ type: 'spoils', player: owner.id, at, attack });
      }
    }

    gov.units = { ...result.garrison.units };
    gov.fort = result.fort;
    if (!result.captured || result.owner === null) continue;

    const winner = findPlayer(next, result.owner);
    gov.owner = winner.id;
    gov.protectedUntilRound = round + 1;
    if (!winner.formerGovernorates.includes(at)) winner.formerGovernorates.push(at);
    if (winner.hero === 'draxen') winner[winner.bonusTo] += ECONOMY.draxenConquest;
    if (result.garrison.hero !== undefined) winner.heroAt = at;
    events.push({ type: 'captured', at, by: winner.id, from: ownerId });
    if (winner.rebel) {
      winner.rebel = false;
      winner.capital = at;
      winner.heroAt = at;
      events.push({ type: 'rebel-returned', player: winner.id, at });
    }

    if (owner && owner.capital === at) {
      const taken = { attack: Math.floor(owner.attack / 2), defence: Math.floor(owner.defence / 2) };
      owner.attack -= taken.attack;
      owner.defence -= taken.defence;
      winner.attack += taken.attack;
      winner.defence += taken.defence;
      delete owner.capital;
      events.push({ type: 'capital-fell', at, by: winner.id, owner: owner.id, taken });
    }
  }

  // Mirell: half of her fallen units this round come back at her capital.
  for (const [playerId, spell] of spells) {
    if (spell.hero !== 'mirell') continue;
    const player = findPlayer(next, playerId);
    const capital = player.capital === undefined ? undefined : next.governorates[player.capital];
    if (!capital || capital.owner !== playerId) continue;
    const fallen = emptyUnits();
    for (const b of battles) {
      const lost = b.losses[playerId];
      if (lost) for (const type of UNIT_TYPES) fallen[type] += lost[type];
    }
    let room = ECONOMY.maxUnitsPerGovernorate - totalUnits(capital.units) - totalUnits(capital.recruiting);
    const back = emptyUnits();
    for (const type of [...UNIT_TYPES].reverse()) {          // the strongest units first
      back[type] = Math.max(0, Math.min(Math.floor(fallen[type] / 2), room));
      room -= back[type];
    }
    capital.units = addUnits(capital.units, back);
  }

  // 6. Recruits, buildings and phantom armies, in governorates still owned after the battles.
  const economyOrders = revealed.map((po) => ({ playerId: po.playerId, orders: finalOrders.get(po.playerId)! }));
  applyEconomyOrders(next, map, economyOrders);
  for (const [playerId, spell] of spells) {
    if (spell.hero !== 'korrik') continue;
    const gov = next.governorates[spell.target!]!;
    if (gov.owner !== playerId) continue;
    const room = ECONOMY.maxUnitsPerGovernorate - totalUnits(gov.units) - totalUnits(gov.recruiting);
    gov.recruiting = { ...gov.recruiting, infantry: gov.recruiting.infantry + Math.max(0, Math.min(FRIENDS.korrikRecruits, room)) };
  }
  for (const [playerId, list] of finalOrders) {
    const results = checked.get(playerId)!;
    list.forEach((order, i) => {
      if (order.type !== 'gift' || results[i] !== null) return;
      const giver = findPlayer(next, playerId);
      const attack = Math.min(order.attack ?? 0, giver.attack);
      const defence = Math.min(order.defence ?? 0, giver.defence);
      giver.attack -= attack;
      giver.defence -= defence;
      const to2 = findPlayer(next, order.to);
      to2.attack += attack;
      to2.defence += defence;
    });
  }

  // 7. Regions completed this round.
  const regionsBefore = completedRegions(state, map);
  for (const [region, owner] of Object.entries(completedRegions(next, map))) {
    if (regionsBefore[region as keyof typeof regionsBefore] !== owner) {
      events.push({ type: 'region-completed', region: region as keyof typeof regionsBefore, by: owner });
    }
  }

  // 8. Pacts.
  for (const [traitorId, partners] of [...traitors].sort(([x], [y]) => (x < y ? -1 : 1))) {
    const traitor = findPlayer(next, traitorId);
    traitor.traitorUntilRound = round + FRIENDS.traitorRounds;
    traitor.weakenedUntilRound = round + FRIENDS.weakenedRounds;
    next.pacts = next.pacts.filter((p) => !partners.some((b) => p === pactBetween(next.pacts, traitorId, b, round)));
    events.push({ type: 'traitor', player: traitorId, untilRound: traitor.traitorUntilRound });
  }
  const greatWar = isGreatWar(state, state.phaseEndsAt);
  const offers: PactOffer[] = [];
  const accepted: PactOffer[] = [];
  for (const [playerId, list] of finalOrders) {
    const results = checked.get(playerId)!;
    list.forEach((order, i) => {
      if (results[i] !== null) return;
      if (order.type === 'pact-offer') {
        offers.push({ from: playerId, to: order.to, round, ...(order.payment ? { payment: { ...order.payment } } : {}) });
      } else if (order.type === 'pact-accept') {
        const offer = (state.pactOffers ?? []).find((o) => o.from === order.from && o.to === playerId);
        if (offer) accepted.push(offer);
      }
    });
  }
  const mutual = offers.filter((o) => offers.some((x) => x.from === o.to && x.to === o.from));
  const sign = (pair: PactOffer[]) => {
    const a = findPlayer(next, pair[0]!.from);
    const b = findPlayer(next, pair[0]!.to);
    if (canSign(next.pacts, round + 1, greatWar, a, b) !== null) return;
    if (pair.some((o) => (o.payment?.attack ?? 0) > findPlayer(next, o.from).attack
      || (o.payment?.defence ?? 0) > findPlayer(next, o.from).defence)) return;
    for (const o of pair) {
      const payer = findPlayer(next, o.from);
      const payee = findPlayer(next, o.to);
      payer.attack -= o.payment?.attack ?? 0;
      payer.defence -= o.payment?.defence ?? 0;
      payee.attack += o.payment?.attack ?? 0;
      payee.defence += o.payment?.defence ?? 0;
    }
    const pact = { a: a.id, b: b.id, untilRound: round + FRIENDS.pactRounds };
    next.pacts.push(pact);
    events.push({ type: 'pact-signed', ...pact });
  };
  for (const offer of accepted) sign([offer]);
  for (const offer of mutual) if (offer.from < offer.to) sign([offer, mutual.find((x) => x.from === offer.to && x.to === offer.from)!]);
  next.pactOffers = offers.filter((o) => !mutual.includes(o));
  next.pacts = next.pacts.filter((p) => p.untilRound > round);

  // 9. Wounded heroes and rebels.
  for (const id of [...wounded].sort()) {
    const player = findPlayer(next, id);
    player.heroWoundedUntilRound = round + 1;
    if (player.capital !== undefined) player.heroAt = player.capital;
    else delete player.heroAt;
    events.push({ type: 'hero-wounded', player: id, untilRound: round + 1 });
  }
  for (const player of next.players) {
    // A hero left in a governorate its player no longer owns goes back to the capital.
    if (player.heroAt !== undefined && next.governorates[player.heroAt]?.owner !== player.id) {
      if (player.capital !== undefined) player.heroAt = player.capital;
      else delete player.heroAt;
    }
    const owns = ownedBy(next, player.id).length > 0;
    if (!owns && !player.rebel) {
      player.rebel = true;
      delete player.capital;
      delete player.heroAt;
      next.pacts = next.pacts.filter((p) => p.a !== player.id && p.b !== player.id);
      next.pactOffers = (next.pactOffers ?? []).filter((o) => o.from !== player.id && o.to !== player.id);
      events.push({ type: 'became-rebel', player: player.id });
    }
  }

  // 10. Dig in for next round.
  const left = new Set(moves.filter((m) => !m.rebel && !stayedHome.has(m)).map((m) => m.path[0]!));
  for (const [id, gov] of Object.entries(next.governorates)) {
    if (gov.owner !== null && gov.owner === state.governorates[id]!.owner && !left.has(id)) gov.dugInRound = round + 1;
    else delete gov.dugInRound;
  }

  return { round, revealedOrders: revealed, redirects: applied, battles, events, newState: next };
}

/**
 * End of the round: income, depots, region bonuses and Mirell's +1; recruits become ready;
 * upkeep; then control points (1 per governorate, 2 in the Great War).
 * The match is finished once the 20 minutes are over; otherwise the next round question follows.
 * Returns the new state and the events to show (upkeep removals).
 */
export function endRound(state: MatchState, now: number, map: GameMap): { state: MatchState; events: MatchEvent[] } {
  const next = clone(state);
  const events = endRoundEconomy(next, map, now);
  const points = isGreatWar(state, now) ? 2 : 1;
  for (const player of next.players) player.controlPoints += points * ownedBy(next, player.id).length;
  next.phase = state.warEndsAt !== undefined && now >= state.warEndsAt ? 'finished' : 'round-end';
  next.phaseEndsAt = now;
  return { state: next, events };
}

export type { Standing } from './types.ts';

/**
 * Ranking: most governorates, then most control points. `tied` lists the players still tied
 * for first place, who play a number question to decide.
 */
export function standings(state: MatchState): { ranking: Standing[]; tied: string[] } {
  const ranking = state.players
    .map((p) => ({ player: p.id, governorates: ownedBy(state, p.id).length, controlPoints: p.controlPoints }))
    .sort((a, b) => b.governorates - a.governorates || b.controlPoints - a.controlPoints);
  const first = ranking[0];
  const tied = first
    ? ranking.filter((s) => s.governorates === first.governorates && s.controlPoints === first.controlPoints).map((s) => s.player)
    : [];
  return { ranking, tied: tied.length > 1 ? tied : [] };
}
