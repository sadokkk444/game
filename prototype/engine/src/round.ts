// The war round: moving armies, battles and the end of the round.
// docs/design-v0.4.md, "The round", "Army and battles", "Capital", "Endgame and balance".
// Resources, buildings and recruiting are added in #5; spells, pacts and rebels in #6.
import { resolveAssault, resolveCrossed } from './battle.ts';
import type { Army } from './battle.ts';
import { TIMING, clone, findPlayer, isGreatWar, ownedBy } from './match.ts';
import type { GameMap } from './match.ts';
import type { Rng } from './rng.ts';
import type {
  Battle, MatchEvent, MatchState, Order, Player, PlayerOrders, Redirect, RoundResult, Units,
} from './types.ts';
import { emptyUnits, totalUnits } from './units.ts';

export const ARMY = { maxUnitsPerGovernorate: 10 } as const;

type MoveOrder = Extract<Order, { type: 'move' }>;

function isWholeUnits(units: Units): boolean {
  return Object.values(units).every((n) => Number.isInteger(n) && n >= 0);
}

function heroIsFree(player: Player, round: number): boolean {
  return player.heroWoundedUntilRound === undefined || player.heroWoundedUntilRound < round;
}

/**
 * Checks one move order against the state at the start of the round.
 * Returns null if the move is allowed, or the reason it is not.
 * `alreadySent` counts the units the player's earlier moves already take from each governorate.
 */
export function checkMove(
  state: MatchState, map: GameMap, playerId: string, order: MoveOrder,
  alreadySent: Record<string, Units> = {},
): string | null {
  const player = state.players.find((p) => p.id === playerId);
  if (!player) return 'unknown player';
  const { path, units } = order;
  if (path.length < 2 || path.length > 3) return 'a move goes 1 or 2 governorates';
  if (!path.every((id) => map[id] && state.governorates[id])) return 'unknown governorate';
  for (let i = 1; i < path.length; i++) {
    if (!map[path[i - 1]!]!.neighbours.includes(path[i]!)) return `${path[i - 1]} and ${path[i]} are not neighbours`;
  }
  const start = path[0]!;
  const target = path[path.length - 1]!;
  if (state.governorates[start]!.owner !== playerId) return 'the army must start in your governorate';
  if (!isWholeUnits(units)) return 'units must be whole numbers';
  if (totalUnits(units) === 0 && !order.withHero) return 'the move has no units';

  const sent = alreadySent[start] ?? emptyUnits();
  const there = state.governorates[start]!.units;
  if (units.infantry + sent.infantry > there.infantry
    || units.archer + sent.archer > there.archer
    || units.cavalry + sent.cavalry > there.cavalry) return 'not enough ready units there';

  if (order.withHero) {
    if (player.heroAt !== start) return 'your hero is not there';
    if (!heroIsFree(player, state.round)) return 'your hero is wounded this round';
  }

  if (path.length === 3) {
    if (units.infantry > 0 || units.archer > 0) return 'only cavalry move 2 governorates';
    if (state.governorates[path[1]!]!.owner !== playerId) return 'a 2-governorate move must pass through your own governorate';
    if (path.some((id) => map[id]!.terrain === 'mountains' || map[id]!.terrain === 'desert')) {
      return 'cavalry move only 1 governorate in mountains or desert';
    }
  }

  const targetOwner = state.governorates[target]!.owner;
  if (targetOwner !== playerId) {
    const teammate = player.team !== undefined
      && state.players.some((p) => p.id === targetOwner && p.team === player.team);
    if (teammate) return 'moving into a team mate\'s governorate is not supported yet';
    const protectedUntil = state.governorates[target]!.protectedUntilRound;
    if (protectedUntil !== undefined && protectedUntil >= state.round) return 'this governorate was just captured and cannot be attacked this round';
  }
  return null;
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
 * 1. New capitals for players who lost theirs (no free fort).
 * 2. Valid moves leave their governorates. Invalid orders are ignored; a player who sent
 *    no orders keeps every army in place, defending.
 * 3. Moves into the player's own governorates arrive and defend there. A move that would bring
 *    more than 10 units is cancelled.
 * 4. Crossed attacks fight on the border; the survivor goes on.
 * 5. Attacks on each governorate, in governorate order: several armies of one player are merged
 *    (at most 10 units together; a move over that is ignored); attackers are taken in player id order.
 * 6. Wounded heroes go back to the capital; players with no governorate become rebels.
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

  // 1. New capitals.
  for (const { playerId, orders: list } of revealed) {
    const player = findPlayer(next, playerId);
    for (const order of list) {
      if (order.type === 'capital' && player.capital === undefined && next.mode === 'solo'
        && next.governorates[order.at]?.owner === playerId) {
        player.capital = order.at;
        if (player.heroAt === undefined) player.heroAt = order.at;
      }
    }
  }

  // 2. Valid moves leave.
  const moves: Move[] = [];
  for (const { playerId, orders: list } of revealed) {
    const sent: Record<string, Units> = {};
    const toTarget: Record<string, number> = {};
    let heroUsed = false;
    for (const order of list) {
      if (order.type !== 'move') continue;
      const withHero = order.withHero === true && !heroUsed;
      const checked = { ...order, withHero };
      if (checkMove(next, map, playerId, checked, sent) !== null) continue;
      // Several armies of one player against one governorate are merged: at most 10 units together.
      const target = order.path[order.path.length - 1]!;
      const attacking = next.governorates[target]!.owner !== playerId;
      if (attacking && (toTarget[target] ?? 0) + totalUnits(order.units) > ARMY.maxUnitsPerGovernorate) continue;
      if (attacking) toTarget[target] = (toTarget[target] ?? 0) + totalUnits(order.units);
      const start = order.path[0]!;
      sent[start] = addUnits(sent[start] ?? emptyUnits(), order.units);
      if (withHero) heroUsed = true;
      moves.push({ player: playerId, path: [...order.path], units: { ...order.units }, withHero });
    }
  }
  for (const m of moves) {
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
  for (const m of moves) {
    const target = next.governorates[to(m)]!;
    if (target.owner !== m.player) { attacks.push(m); continue; }
    if (totalUnits(target.units) + totalUnits(m.units) > ARMY.maxUnitsPerGovernorate) {
      const start = next.governorates[m.path[0]!]!;
      start.units = addUnits(start.units, m.units);       // cancelled: the army stays home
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
  const targets = [...new Set(remaining.map(to))].sort();
  for (const at of targets) {
    const gov = next.governorates[at]!;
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
      at, terrain, fort: gov.fort, defender, attackers: attackers.map(armyOf), leader,
    }, rng);
    battles.push(...result.battles);
    result.wounded.forEach((id) => wounded.add(id));

    gov.units = { ...result.garrison.units };
    gov.fort = result.fort;
    if (!result.captured || result.owner === null) continue;

    const winner = findPlayer(next, result.owner);
    gov.owner = winner.id;
    gov.protectedUntilRound = round + 1;
    if (!winner.formerGovernorates.includes(at)) winner.formerGovernorates.push(at);
    if (result.garrison.hero !== undefined) winner.heroAt = at;
    events.push({ type: 'captured', at, by: winner.id, from: ownerId });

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

  // 6. Wounded heroes and rebels.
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
      events.push({ type: 'became-rebel', player: player.id });
    }
  }

  return { round, revealedOrders: revealed, redirects, battles, events, newState: next };
}

/**
 * End of the round: control points (1 per governorate, 2 in the Great War).
 * The match is finished once the 20 minutes are over; otherwise the next round question follows.
 * Income, upkeep and region bonuses are added in #5.
 */
export function endRound(state: MatchState, now: number): MatchState {
  const next = clone(state);
  const points = isGreatWar(state, now) ? 2 : 1;
  for (const player of next.players) player.controlPoints += points * ownedBy(next, player.id).length;
  next.phase = state.warEndsAt !== undefined && now >= state.warEndsAt ? 'finished' : 'round-end';
  next.phaseEndsAt = now;
  return next;
}

export interface Standing {
  player: string;
  governorates: number;
  controlPoints: number;
}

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
