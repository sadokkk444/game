// Resources and buildings: docs/design-v0.4.md, "Resources and buildings", "Region bonus",
// "Army upkeep" and the heroes' economic passives (Draxen, Tivor, Mirell).
import type { GameMap } from './match.ts';
import { findPlayer, isGreatWar, ownedBy } from './match.ts';
import type { MatchEvent, MatchState, Order, Player, RegionId, Units } from './types.ts';
import { UNIT_TYPES, totalUnits } from './units.ts';

/** Starting values from the design. Change them here, in the design and in docs/decisions.md together. */
export const ECONOMY = {
  // Attack income: base + (sum of the values of the player's governorates ÷ valueDivisor, rounded down).
  income: { attackBase: 1, valueDivisor: 2, defence: 2 },
  unitCost: { infantry: 1, archer: 2, cavalry: 3 } as Readonly<Units>,
  phantomCost: 2,
  upkeepPerUnits: 5,                    // 1 attack per 5 units, each round
  buildingCost: { fort: 4, depot: 4, watchtower: 3 },
  fortMax: 2,
  depotBonus: 1,
  regionBonus: { 5: 4, 4: 3, 3: 2 } as Readonly<Record<number, number>>,  // region size -> bonus (5: #111)
  draxenConquest: 1,
  spoilsShare: 0.5,                     // a winning defender gains this share of the attacker's lost units' cost (#66)
  tivorDiscount: 1,
  mirellBonus: 1,
  maxUnitsPerGovernorate: 10,
} as const;

export type Building = 'fort' | 'depot' | 'watchtower';

export type EconomyError =
  | 'not-owned' | 'rebel' | 'invalid-count' | 'governorate-full' | 'not-enough-attack'
  | 'not-enough-defence' | 'building-exists' | 'fort-max' | 'unknown-governorate' | 'not-neighbour'
  | 'recruit-limit';

/** Building in the governorate where Tivor stands costs 1 less. */
export function buildingCost(player: Player, at: string, building: Building): number {
  const discount = player.hero === 'tivor' && player.heroAt === at ? ECONOMY.tivorDiscount : 0;
  return Math.max(0, ECONOMY.buildingCost[building] - discount);
}

/** What a player's earlier orders in the same list already spend or queue. */
export interface Queued {
  attack: number;
  defence: number;
  recruits: Record<string, number>;          // governorate -> units queued
  forts: Record<string, number>;             // governorate -> fort levels queued
  buildings: Set<string>;                    // `${governorate}:${building}` queued
  recruited: Record<string, number>;         // governorate -> units recruited this round (Korrik's not counted)
}

export function emptyQueue(): Queued {
  return { attack: 0, defence: 0, recruits: {}, forts: {}, buildings: new Set(), recruited: {} };
}

type EconomyOrder = Extract<Order, { type: 'recruit' } | { type: 'build' } | { type: 'phantom' }>;

export function isEconomyOrder(order: Order): order is EconomyOrder {
  return order.type === 'recruit' || order.type === 'build' || order.type === 'phantom';
}

/**
 * Checks a recruit, build or phantom order and, if it is allowed, adds it to `queued`.
 * Returns null if allowed, or a code saying why not.
 */
export function checkEconomyOrder(
  state: MatchState, map: GameMap, playerId: string, order: EconomyOrder, queued: Queued,
): EconomyError | null {
  const player = findPlayer(state, playerId);
  if (player.rebel) return 'rebel';

  if (order.type === 'recruit') {
    const gov = state.governorates[order.at];
    if (!gov) return 'unknown-governorate';
    if (gov.owner !== playerId) return 'not-owned';
    if (!Number.isInteger(order.count) || order.count < 1) return 'invalid-count';
    const already = totalUnits(gov.units) + totalUnits(gov.recruiting) + (queued.recruits[order.at] ?? 0);
    if (already + order.count > ECONOMY.maxUnitsPerGovernorate) return 'governorate-full';
    // At most the governorate's value in units per round. During planning nothing is recruiting yet;
    // at resolution, `recruiting` holds this round's earlier recruits there.
    const recruitedHere = totalUnits(gov.recruiting) + (queued.recruited[order.at] ?? 0);
    if (recruitedHere + order.count > (map[order.at]?.value ?? 0)) return 'recruit-limit';
    const cost = ECONOMY.unitCost[order.unit] * order.count;
    if (queued.attack + cost > player.attack) return 'not-enough-attack';
    queued.attack += cost;
    queued.recruits[order.at] = (queued.recruits[order.at] ?? 0) + order.count;
    queued.recruited[order.at] = (queued.recruited[order.at] ?? 0) + order.count;
    return null;
  }

  if (order.type === 'build') {
    const gov = state.governorates[order.at];
    if (!gov) return 'unknown-governorate';
    if (gov.owner !== playerId) return 'not-owned';
    if (order.building === 'fort') {
      if (gov.fort + (queued.forts[order.at] ?? 0) >= ECONOMY.fortMax) return 'fort-max';
    } else {
      const key = `${order.at}:${order.building}`;
      if (gov[order.building] || queued.buildings.has(key)) return 'building-exists';
    }
    const cost = buildingCost(player, order.at, order.building);
    if (queued.defence + cost > player.defence) return 'not-enough-defence';
    queued.defence += cost;
    if (order.building === 'fort') queued.forts[order.at] = (queued.forts[order.at] ?? 0) + 1;
    else queued.buildings.add(`${order.at}:${order.building}`);
    return null;
  }

  // phantom
  const fromGov = state.governorates[order.from];
  if (!fromGov || !state.governorates[order.to] || !map[order.from]) return 'unknown-governorate';
  if (fromGov.owner !== playerId) return 'not-owned';
  if (!map[order.from]!.neighbours.includes(order.to)) return 'not-neighbour';
  if (queued.attack + ECONOMY.phantomCost > player.attack) return 'not-enough-attack';
  queued.attack += ECONOMY.phantomCost;
  return null;
}

/**
 * Applies recruit, build and phantom orders after the battles, in each player's order.
 * Each order is checked again against the state after the battles: an order in a governorate
 * the player lost, or one they can no longer afford, is skipped and costs nothing.
 * New units are ready next round; buildings work from next round.
 */
export function applyEconomyOrders(
  next: MatchState, map: GameMap, orders: Array<{ playerId: string; orders: Order[] }>,
): void {
  for (const { playerId, orders: list } of orders) {
    for (const order of list) {
      if (!isEconomyOrder(order)) continue;
      // Each order is applied at once, so the state already holds the earlier ones: a fresh queue.
      const cost = emptyQueue();
      if (checkEconomyOrder(next, map, playerId, order, cost) !== null) continue;
      const player = findPlayer(next, playerId);
      player.attack -= cost.attack;
      player.defence -= cost.defence;
      if (order.type === 'recruit') {
        const gov = next.governorates[order.at]!;
        gov.recruiting = { ...gov.recruiting, [order.unit]: gov.recruiting[order.unit] + order.count };
      } else if (order.type === 'build') {
        const gov = next.governorates[order.at]!;
        if (order.building === 'fort') gov.fort = Math.min(ECONOMY.fortMax, gov.fort + 1) as 0 | 1 | 2;
        else gov[order.building] = true;
      }
      // A phantom army only costs: it shows as a large army at the reveal and vanishes.
    }
  }
}

/** Regions whose every governorate has the same owner, and that owner. */
export function completedRegions(state: MatchState, map: GameMap): Partial<Record<RegionId, string>> {
  const byRegion = new Map<RegionId, string[]>();
  for (const g of Object.values(map)) byRegion.set(g.region, [...(byRegion.get(g.region) ?? []), g.id]);
  const result: Partial<Record<RegionId, string>> = {};
  for (const [region, ids] of byRegion) {
    const owner = state.governorates[ids[0]!]?.owner;
    if (owner && ids.every((id) => state.governorates[id]?.owner === owner)) result[region] = owner;
  }
  return result;
}

export function regionSize(map: GameMap, region: RegionId): number {
  return Object.values(map).filter((g) => g.region === region).length;
}

/**
 * Upkeep: every 10 units a player owns (ready and recruiting) cost 1 attack. If the player
 * cannot pay, the cheapest units are removed first, from their largest stack of that type
 * (map order on a tie), until they can.
 */
export function payUpkeep(state: MatchState, playerId: string): Record<string, Units> {
  const player = findPlayer(state, playerId);
  const owned = ownedBy(state, playerId);
  const count = () => owned.reduce((n, id) => n + totalUnits(state.governorates[id]!.units) + totalUnits(state.governorates[id]!.recruiting), 0);
  const removed: Record<string, Units> = {};
  let total = count();
  const affordable = player.attack * ECONOMY.upkeepPerUnits + (ECONOMY.upkeepPerUnits - 1);
  let toRemove = Math.max(0, total - affordable);

  for (const type of UNIT_TYPES) {
    while (toRemove > 0) {
      let best: string | undefined;
      let bestCount = 0;
      for (const id of owned) {
        const gov = state.governorates[id]!;
        const n = gov.units[type] + gov.recruiting[type];
        if (n > bestCount) { best = id; bestCount = n; }
      }
      if (!best) break;
      const gov = state.governorates[best]!;
      if (gov.recruiting[type] > 0) gov.recruiting = { ...gov.recruiting, [type]: gov.recruiting[type] - 1 };
      else gov.units = { ...gov.units, [type]: gov.units[type] - 1 };
      const r = removed[best] ?? { infantry: 0, archer: 0, cavalry: 0 };
      removed[best] = { ...r, [type]: r[type] + 1 };
      toRemove -= 1;
    }
  }
  total = count();
  player.attack -= Math.floor(total / ECONOMY.upkeepPerUnits);
  return removed;
}

/** Attack income each round: 1 + (sum of the values of the player's governorates ÷ 2, rounded down). */
export function attackIncome(state: MatchState, map: GameMap, playerId: string): number {
  const values = ownedBy(state, playerId).reduce((sum, id) => sum + (map[id]?.value ?? 0), 0);
  return ECONOMY.income.attackBase + Math.floor(values / ECONOMY.income.valueDivisor);
}

/**
 * Gains at the end of the round, for every player (rebels too, for income):
 * attack income from governorate values and +2 defence (both doubled in the Great War), +1 per depot, region bonuses (+3 for a 4-governorate
 * region, +2 for a 3-governorate region) and Mirell's +1, all "of the player's choice" going to
 * `bonusTo`; then recruits become ready and upkeep is paid.
 */
export function endRoundEconomy(state: MatchState, map: GameMap, now: number): MatchEvent[] {
  const events: MatchEvent[] = [];
  const factor = isGreatWar(state, now) ? 2 : 1;
  const regions = completedRegions(state, map);

  for (const player of state.players) {
    player.attack += attackIncome(state, map, player.id) * factor;
    player.defence += ECONOMY.income.defence * factor;
    let bonus = 0;
    for (const id of ownedBy(state, player.id)) if (state.governorates[id]!.depot) bonus += ECONOMY.depotBonus;
    for (const [region, owner] of Object.entries(regions)) {
      if (owner === player.id) bonus += ECONOMY.regionBonus[regionSize(map, region as RegionId)] ?? 0;
    }
    if (player.hero === 'mirell') bonus += ECONOMY.mirellBonus;
    player[player.bonusTo] += bonus;
  }

  for (const gov of Object.values(state.governorates)) {
    if (gov.owner === null) continue;
    gov.units = {
      infantry: gov.units.infantry + gov.recruiting.infantry,
      archer: gov.units.archer + gov.recruiting.archer,
      cavalry: gov.units.cavalry + gov.recruiting.cavalry,
    };
    gov.recruiting = { infantry: 0, archer: 0, cavalry: 0 };
  }

  for (const player of state.players) {
    const removed = payUpkeep(state, player.id);
    if (Object.keys(removed).length > 0) events.push({ type: 'upkeep-removed', player: player.id, removed });
  }
  return events;
}
