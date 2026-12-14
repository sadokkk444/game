// Hero spells, pacts and betrayal, and rebels: docs/design-v0.4.md, "The six heroes",
// "Friends: pacts and rebels" and "The Great War".
import { ECONOMY } from './economy.ts';
import type { Queued } from './economy.ts';
import type { GameMap } from './match.ts';
import { findPlayer, isGreatWar } from './match.ts';
import type { MatchState, Order, Pact, Player, Units } from './types.ts';
import { UNIT_TYPES, totalUnits } from './units.ts';

/** Starting values from the design. Change them here, in the design and in docs/decisions.md together. */
export const FRIENDS = {
  spellsPerMatch: 2,
  korrikRecruits: 3,
  pactRounds: 3,
  traitorRounds: 3,
  weakenedRounds: 2,
  rebelArmyMax: 5,
} as const;

export type FriendError =
  | 'unknown-player' | 'unknown-governorate' | 'not-owned' | 'rebel' | 'not-rebel' | 'self'
  | 'wrong-hero' | 'hero-wounded' | 'no-spells-left' | 'spell-cooldown' | 'one-spell' | 'bad-target'
  | 'governorate-full' | 'protected' | 'invalid-count' | 'not-enough-attack' | 'not-enough-defence'
  | 'traitor' | 'great-war' | 'already-in-pact' | 'no-offer' | 'not-former' | 'rebel-army-max' | 'no-spell';

export type SpellOrder = Extract<Order, { type: 'spell' }>;
type FriendOrder = Extract<Order, { type: 'spell' | 'pact-offer' | 'pact-accept' | 'gift' | 'rebel-recruit' }>;

export function isFriendOrder(order: Order): order is FriendOrder {
  return order.type === 'spell' || order.type === 'pact-offer' || order.type === 'pact-accept'
    || order.type === 'gift' || order.type === 'rebel-recruit';
}

/** What a player's earlier orders in the same list already declared. */
export interface FriendQueue {
  spell: boolean;
  rebelArmy: boolean;
  offers: Set<string>;
  accepts: Set<string>;
}

export function emptyFriendQueue(): FriendQueue {
  return { spell: false, rebelArmy: false, offers: new Set(), accepts: new Set() };
}

/** The same player, or a team mate. */
export function isAlly(state: MatchState, a: string, b: string | null): boolean {
  if (b === null) return false;
  if (a === b) return true;
  const team = state.players.find((p) => p.id === a)?.team;
  return team !== undefined && state.players.find((p) => p.id === b)?.team === team;
}

/** The pact between two players that covers `round`, if any. */
export function pactBetween(pacts: Pact[], a: string, b: string, round: number): Pact | undefined {
  return pacts.find((p) => ((p.a === a && p.b === b) || (p.a === b && p.b === a)) && p.untilRound >= round);
}

export function isTraitor(player: Player, round: number): boolean {
  return player.traitorUntilRound !== undefined && player.traitorUntilRound >= round;
}

/** New pacts are not allowed in the Great War: the round's planning ends in the last 3 minutes. */
export function noNewPacts(state: MatchState): boolean {
  return isGreatWar(state, state.phaseEndsAt);
}

/** Whether two players may sign a new pact in `round`. */
export function canSign(
  pacts: Pact[], round: number, greatWar: boolean, player: Player, other: Player,
): FriendError | null {
  if (player.rebel || other.rebel) return 'rebel';
  if (isTraitor(player, round) || isTraitor(other, round)) return 'traitor';
  if (greatWar) return 'great-war';
  if (pactBetween(pacts, player.id, other.id, round)) return 'already-in-pact';
  return null;
}

export function unitsCost(units: Units): number {
  return UNIT_TYPES.reduce((sum, type) => sum + ECONOMY.unitCost[type] * units[type], 0);
}

const whole = (n: number | undefined) => n === undefined || (Number.isInteger(n) && n >= 0);

function reserve(player: Player, queued: Queued, attack: number, defence: number): FriendError | null {
  if (queued.attack + attack > player.attack) return 'not-enough-attack';
  if (queued.defence + defence > player.defence) return 'not-enough-defence';
  queued.attack += attack;
  queued.defence += defence;
  return null;
}

/**
 * Checks a spell: the player's own hero, at most 2 per match, never two rounds in a row,
 * one per round, not while the hero is wounded, and a valid target for each hero.
 * Tivor's `move` is checked against the move order by checkOrders.
 */
function checkSpell(
  state: MatchState, map: GameMap, player: Player, order: SpellOrder, queued: Queued, fq: FriendQueue,
): FriendError | null {
  if (player.rebel) return 'rebel';
  if (order.hero !== player.hero) return 'wrong-hero';
  if (fq.spell) return 'one-spell';
  if (player.spellsUsed >= FRIENDS.spellsPerMatch) return 'no-spells-left';
  if (player.lastSpellRound !== undefined && player.lastSpellRound >= state.round - 1) return 'spell-cooldown';
  if (player.heroWoundedUntilRound !== undefined && player.heroWoundedUntilRound >= state.round) return 'hero-wounded';

  switch (order.hero) {
    case 'veyra': {
      const targets = order.targets ?? [];
      if (targets.length !== 2 || targets[0] === targets[1]) return 'bad-target';
      for (const id of targets) {
        const gov = state.governorates[id];
        if (!gov || !map[id]) return 'unknown-governorate';
        if (isAlly(state, player.id, gov.owner)) return 'bad-target';
      }
      break;
    }
    case 'korrik': {
      const at = order.target;
      const gov = at === undefined ? undefined : state.governorates[at];
      if (at === undefined || !gov) return 'bad-target';
      if (gov.owner !== player.id) return 'not-owned';
      const there = totalUnits(gov.units) + totalUnits(gov.recruiting) + (queued.recruits[at] ?? 0);
      if (there + FRIENDS.korrikRecruits > ECONOMY.maxUnitsPerGovernorate) return 'governorate-full';
      queued.recruits[at] = (queued.recruits[at] ?? 0) + FRIENDS.korrikRecruits;
      break;
    }
    case 'brakka':
      // The shield protects the governorate where Brakka stands.
      if (order.target === undefined || order.target !== player.heroAt) return 'bad-target';
      break;
    case 'tivor':
      if (order.move === undefined || !Number.isInteger(order.move)) return 'bad-target';
      break;
    case 'draxen':
    case 'mirell':
      break;
  }
  fq.spell = true;
  return null;
}

/**
 * Checks a spell, pact, gift or rebel-army order and, if it is allowed, adds what it reserves
 * to `queued` and `fq`. Returns null if allowed, or a code saying why not.
 */
export function checkFriendOrder(
  state: MatchState, map: GameMap, playerId: string, order: FriendOrder, queued: Queued, fq: FriendQueue,
): FriendError | null {
  const player = findPlayer(state, playerId);
  const otherPlayer = (id: string): Player | FriendError => {
    const other = state.players.find((p) => p.id === id);
    if (!other) return 'unknown-player';
    if (other.id === playerId) return 'self';
    return other;
  };

  switch (order.type) {
    case 'spell':
      return checkSpell(state, map, player, order, queued, fq);

    case 'pact-offer': {
      const other = otherPlayer(order.to);
      if (typeof other === 'string') return other;
      const refused = canSign(state.pacts, state.round, noNewPacts(state), player, other);
      if (refused) return refused;
      if (fq.offers.has(other.id)) return 'already-in-pact';
      const attack = order.payment?.attack ?? 0;
      const defence = order.payment?.defence ?? 0;
      if (!whole(attack) || !whole(defence)) return 'invalid-count';
      const short = reserve(player, queued, attack, defence);
      if (short) return short;
      fq.offers.add(other.id);
      return null;
    }

    case 'pact-accept': {
      const other = otherPlayer(order.from);
      if (typeof other === 'string') return other;
      if (fq.accepts.has(other.id) || !(state.pactOffers ?? []).some((o) => o.from === other.id && o.to === playerId)) {
        return 'no-offer';
      }
      const refused = canSign(state.pacts, state.round, noNewPacts(state), player, other);
      if (refused) return refused;
      fq.accepts.add(other.id);
      return null;
    }

    case 'gift': {
      if (!player.rebel) return 'not-rebel';
      const other = otherPlayer(order.to);
      if (typeof other === 'string') return other;
      const attack = order.attack ?? 0;
      const defence = order.defence ?? 0;
      if (!whole(attack) || !whole(defence) || attack + defence === 0) return 'invalid-count';
      return reserve(player, queued, attack, defence);
    }

    case 'rebel-recruit': {
      if (!player.rebel) return 'not-rebel';
      const gov = state.governorates[order.at];
      if (!gov || !map[order.at]) return 'unknown-governorate';
      if (!player.formerGovernorates.includes(order.at)) return 'not-former';
      if (!Object.values(order.units).every(whole) || totalUnits(order.units) === 0) return 'invalid-count';
      if (fq.rebelArmy || totalUnits(order.units) > FRIENDS.rebelArmyMax) return 'rebel-army-max';
      if (gov.protectedUntilRound !== undefined && gov.protectedUntilRound >= state.round) return 'protected';
      const short = reserve(player, queued, unitsCost(order.units), 0);
      if (short) return short;
      fq.rebelArmy = true;
      return null;
    }
  }
}
