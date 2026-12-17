// Fog of war: docs/design-v0.4.md "Fog of war", docs/data-format.md "Fog of war: what a phone receives".
// The full MatchState never leaves the server; each phone gets only its player's view.
import type { GameMap } from './match.ts';
import { TIMING, findPlayer, ownedBy, pickableGovernorates } from './match.ts';
import type {
  ArmySize, GovernorateView, MatchState, Order, PlayerOrders, PlayerSummary, PlayerView, RoundResult,
  RoundResultView, SeenOrder, SeenOrders,
} from './types.ts';
import { checkOrders, standings } from './round.ts';
import { totalUnits } from './units.ts';

/** Small 1-3, medium 4-6, large 7-10. */
export function armySize(units: number): ArmySize {
  if (units <= 3) return 'small';
  if (units <= 6) return 'medium';
  return 'large';
}

function sameSide(state: MatchState, a: string, b: string | null): boolean {
  if (b === null) return false;
  if (a === b) return true;
  const pa = state.players.find((p) => p.id === a);
  const pb = state.players.find((p) => p.id === b);
  return pa?.team !== undefined && pa.team === pb?.team;
}

/**
 * Governorates a player sees exactly: their own and their team mates', and every governorate
 * next to one of those that has a watchtower, except a forest.
 */
export function visibleGovernorates(state: MatchState, map: GameMap, playerId: string): Set<string> {
  const visible = new Set<string>();
  for (const [id, gov] of Object.entries(state.governorates)) {
    if (!sameSide(state, playerId, gov.owner)) continue;
    visible.add(id);
    // A watchtower doesn't see into a forest (#111).
    if (gov.watchtower) for (const n of map[id]?.neighbours ?? []) if (map[n]?.terrain !== 'forest') visible.add(n);
  }
  return visible;
}

/**
 * Governorates the player may choose now: during the split, the free governorates they may pick
 * when it is their turn; during the capital choice, their own governorates.
 */
function pickableFor(state: MatchState, playerId: string, map: GameMap): string[] | undefined {
  if (state.phase === 'split' && state.split?.pickOrder[0] === playerId) return pickableGovernorates(state, playerId, map);
  if (state.phase === 'capital') {
    const owned = ownedBy(state, playerId);
    return owned.length > 0 ? owned : undefined;
  }
  return undefined;
}

/** What one player's phone receives. */
export function viewFor(state: MatchState, playerId: string, map: GameMap, myOrders?: PlayerOrders): PlayerView {
  findPlayer(state, playerId);
  const visible = visibleGovernorates(state, map, playerId);

  const governorates: Record<string, GovernorateView> = {};
  for (const [id, gov] of Object.entries(state.governorates)) {
    const view: GovernorateView = { owner: gov.owner };
    if (visible.has(id)) {
      view.units = { ...gov.units };
      view.fort = gov.fort;
      view.depot = gov.depot;
      view.watchtower = gov.watchtower;
      if (gov.dugInRound !== undefined) view.dugInRound = gov.dugInRound;
      if (sameSide(state, playerId, gov.owner)) view.recruiting = { ...gov.recruiting };
    } else if (totalUnits(gov.units) > 0) {
      view.size = armySize(totalUnits(gov.units));
    }
    if (gov.protectedUntilRound !== undefined) view.protectedUntilRound = gov.protectedUntilRound;
    if (gov.shieldedRound !== undefined) view.shieldedRound = gov.shieldedRound;
    governorates[id] = view;
  }

  const players: PlayerSummary[] = state.players.map((p) => {
    const { attack, defence, bonusTo, heroAt, ...rest } = p;
    const summary: PlayerSummary = { ...rest, formerGovernorates: [...p.formerGovernorates] };
    if (sameSide(state, playerId, p.id)) {
      summary.attack = attack;
      summary.defence = defence;
      summary.bonusTo = bonusTo;
      if (heroAt !== undefined) summary.heroAt = heroAt;
    } else if (heroAt !== undefined && visible.has(heroAt)) {
      summary.heroAt = heroAt;
    }
    return summary;
  });

  const { governorates: _g, players: _p, seedSecret: _s, ...rest } = state;
  const pickable = pickableFor(state, playerId, map);
  return {
    playerId,
    state: {
      ...rest, governorates, players,
      ...(state.warEndsAt !== undefined ? { greatWarAt: state.warEndsAt - TIMING.greatWarMs } : {}),
    },
    ...(myOrders ? { myOrders } : {}),
    ranking: standings(state).ranking,
    ...(pickable ? { pickable } : {}),
  };
}

/**
 * Another player's order as this player sees it at the reveal: moves and phantom armies as a
 * path and a size (a phantom always 'large'), exact only when the start is visible; recruit and
 * build orders only in visible governorates; bonus orders never.
 */
function seenOrder(order: Order, visible: Set<string>): SeenOrder | null {
  switch (order.type) {
    case 'move': {
      const n = totalUnits(order.units);
      const seen: SeenOrder = { type: 'move', path: [...order.path], size: armySize(Math.max(1, n)) };
      if (visible.has(order.path[0]!)) {
        seen.units = { ...order.units };
        if (order.withHero) seen.withHero = true;
      }
      return seen;
    }
    case 'phantom': {
      const seen: SeenOrder = { type: 'move', path: [order.from, order.to], size: 'large' };
      if (visible.has(order.from)) seen.phantom = true;
      return seen;
    }
    case 'bonus':
      return null;
    case 'recruit':
    case 'build':
      return visible.has(order.at) ? order : null;
    default:
      return order;
  }
}

/**
 * What one player's phone receives after resolution. Visibility is the player's view at the
 * start of the round (`before`), when the orders were given.
 */
export function resultViewFor(result: RoundResult, before: MatchState, playerId: string, map: GameMap): RoundResultView {
  const visible = visibleGovernorates(before, map, playerId);
  // Veyra's spell, cast this round: her two targets are visible too.
  if (result.events.some((e) => e.type === 'spell' && e.player === playerId && e.hero === 'veyra')) {
    const mine = result.revealedOrders.find((po) => po.playerId === playerId);
    for (const o of mine?.orders ?? []) if (o.type === 'spell' && o.hero === 'veyra') o.targets?.forEach((id) => visible.add(id));
  }
  const revealedOrders: SeenOrders[] = result.revealedOrders.map((po) => ({
    playerId: po.playerId,
    round: po.round,
    orders: sameSide(before, playerId, po.playerId)
      ? po.orders.flatMap((o): SeenOrder[] => {
        if (o.type === 'bonus') return [];
        if (o.type === 'phantom') return [{ type: 'move', path: [o.from, o.to], size: 'large', phantom: true }];
        if (o.type === 'move') return [{ ...o, path: [...o.path], size: armySize(Math.max(1, totalUnits(o.units))) }];
        return [o];
      })
      : po.orders.map((o) => seenOrder(o, visible)).filter((o): o is SeenOrder => o !== null),
  }));
  return {
    round: result.round,
    revealedOrders,
    battles: result.battles,
    events: result.events,
    view: viewFor(result.newState, playerId, map),
  };
}

/** Another player's orders that start in governorate `at`, shown exactly (phantoms marked). */
function ordersAt(order: Order, at: string): SeenOrder[] {
  switch (order.type) {
    case 'move':
      if (order.path[0] !== at) return [];
      return [{
        type: 'move', path: [...order.path], size: armySize(Math.max(1, totalUnits(order.units))), units: { ...order.units },
        ...(order.withHero ? { withHero: true } : {}),
      }];
    case 'phantom':
      return order.from === at ? [{ type: 'move', path: [order.from, order.to], size: 'large', phantom: true }] : [];
    case 'recruit':
    case 'build':
    case 'rebel-recruit':
      return order.at === at ? [order] : [];
    default:
      return [];
  }
}

/**
 * Veyra's spell: during the reveal step, before resolution, the orders of the two enemy
 * governorates she named, phantom armies marked. Empty unless `playerId` cast a valid Veyra
 * spell this round. The server puts the result in that player's `PlayerView.revealed`.
 */
export function revealedFor(
  state: MatchState, orders: PlayerOrders[], playerId: string, map: GameMap,
): { at: string; orders: SeenOrder[] }[] {
  const mine = orders.find((po) => po.playerId === playerId && po.round === state.round);
  if (!mine) return [];
  const results = checkOrders(state, map, playerId, mine.orders);
  const spell = mine.orders.find((o, i) => o.type === 'spell' && o.hero === 'veyra' && results[i] === null);
  if (spell?.type !== 'spell') return [];
  const others = orders.filter((po) => po.playerId !== playerId && po.round === state.round);
  return (spell.targets ?? []).map((at) => ({ at, orders: others.flatMap((po) => po.orders.flatMap((o) => ordersAt(o, at))) }));
}
