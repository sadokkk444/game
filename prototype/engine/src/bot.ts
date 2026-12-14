// Bots: pure functions, the match state in and a decision out, so the same code runs on the server.
// Easy level for now (stage 2); harder bots come in stage 5.
// A bot plans from its own view of the match (fog of war), like a player: it never sees hidden armies.
import { assaultWinChance, type Army } from './battle.ts';
import { ECONOMY } from './economy.ts';
import { isAlly } from './friends.ts';
import { findPlayer, ownedBy, pickableGovernorates, type GameMap } from './match.ts';
import { shuffled, type Rng } from './rng.ts';
import { checkOrders, leaderOf } from './round.ts';
import type { ArmySize, GovernorateView, MatchState, Order, Question, Units } from './types.ts';
import { emptyUnits, totalUnits } from './units.ts';
import { viewFor } from './view.ts';

export type BotLevel = 'easy';
/** How a bot plays: when it attacks, what it leaves home, and where its round bonus goes. */
export type BotStyle = 'aggressive' | 'balanced' | 'defensive';
export const BOT_STYLES: readonly BotStyle[] = ['aggressive', 'balanced', 'defensive'];

export const BOT = {
  easy: {
    accuracy: 0.6,          // chance to answer a question right
    minAnswerMs: 1_500,     // answers come between this and 80% of the question's time
    spellChance: 0.3,       // chance to cast a spell in a round when one is allowed
    acceptPactChance: 0.5,  // chance to accept a pact offer
  },
} as const;

export const STYLE = {
  aggressive: { attackFrom: 0.5, keepHome: 0, bonusTo: 'attack' },
  balanced: { attackFrom: 0.65, keepHome: 1, bonusTo: 'attack' },
  defensive: { attackFrom: 0.8, keepHome: 2, bonusTo: 'defence' },   // fewer, safer attacks; more forts
} as const;

/** What the UI shows for an army size it cannot count: the same guess the UI uses. */
const SIZE_GUESS: Record<ArmySize, number> = { small: 2, medium: 5, large: 8.5 };

export interface BotAnswer {
  value: number;
  delayMs: number;          // time after the question starts
}

/** A bot's answer to a question: right with the level's accuracy, at a random speed within the time. */
export function botAnswer(question: Question, limitMs: number, rng: Rng, level: BotLevel = 'easy'): BotAnswer {
  const cfg = BOT[level];
  const delayMs = Math.round(cfg.minAnswerMs + rng() * Math.max(0, limitMs * 0.8 - cfg.minAnswerMs));
  const right = rng() < cfg.accuracy;
  switch (question.kind) {
    case 'choice': {
      if (right) return { value: question.answer, delayMs };
      const wrong = [0, 1, 2, 3].filter((i) => i !== question.answer);
      return { value: wrong[Math.floor(rng() * wrong.length)]!, delayMs };
    }
    case 'true-false':
      return { value: right ? question.answer : 1 - question.answer, delayMs };
    case 'number': {
      const margin = question.margin ?? 0;
      const spread = Math.max(1, Math.abs(question.answer) * 0.1);
      const off = right
        ? Math.round((rng() * 2 - 1) * margin)
        : Math.round((margin + 1 + rng() * spread) * (rng() < 0.5 ? -1 : 1));
      return { value: question.answer + off, delayMs };
    }
  }
}

/** A governorate to pick in the split: the richest allowed one, then the one touching most of its land. */
export function botPick(state: MatchState, playerId: string, map: GameMap, rng: Rng): string {
  const allowed = pickableGovernorates(state, playerId, map);
  if (allowed.length === 0) throw new Error('no governorate to pick');
  const mine = new Set(ownedBy(state, playerId));
  const score = (id: string) => (map[id]?.value ?? 0) * 10 + (map[id]?.neighbours.filter((n) => mine.has(n)).length ?? 0) + rng();
  return allowed.reduce((best, id) => (score(id) > score(best) ? id : best));
}

/** The capital: the governorate with the most of its own neighbours, so it is the hardest to reach. */
export function botCapital(state: MatchState, playerId: string, map: GameMap): string | undefined {
  const owned = ownedBy(state, playerId);
  const mine = new Set(owned);
  const inner = (id: string) => map[id]?.neighbours.filter((n) => mine.has(n)).length ?? 0;
  return owned.reduce<string | undefined>((best, id) => (best === undefined || inner(id) > inner(best) ? id : best), undefined);
}

/** Planning orders for a bot: attacks it is likely to win, recruits, forts, sometimes a spell, and pacts it accepts. */
export function botOrders(
  state: MatchState, playerId: string, map: GameMap, rng: Rng, level: BotLevel = 'easy', style: BotStyle = 'balanced',
): Order[] {
  const cfg = { ...BOT[level], ...STYLE[style] };
  const me = findPlayer(state, playerId);
  if (me.rebel) return [];
  const view = viewFor(state, playerId, map);
  const orders: Order[] = [];
  // Keeps an order only if the engine allows it after the ones already kept.
  const tryAdd = (order: Order): boolean => {
    const checked = checkOrders(state, map, playerId, [...orders, order]);
    if (checked[checked.length - 1] !== null) return false;
    orders.push(order);
    return true;
  };

  const owned = ownedBy(state, playerId);
  const enemyNeighbours = (id: string) => (map[id]?.neighbours ?? []).filter((n) => !isAlly(state, playerId, state.governorates[n]?.owner ?? null));
  const border = owned.filter((id) => enemyNeighbours(id).length > 0);
  const leader = leaderOf(state);

  // 1. Attacks: from each border governorate, the best target it is likely to win; each target once.
  const targeted = new Set<string>();
  for (const from of shuffled(border, rng)) {
    const here = state.governorates[from]!.units;
    const units = sendable(here, cfg.keepHome);
    if (totalUnits(units) === 0) continue;
    const withHero = me.heroAt === from && (me.heroWoundedUntilRound ?? -1) < state.round;
    const attacker: Army = { player: playerId, units, ...(withHero ? { hero: me.hero } : {}) };
    let best: { to: string; chance: number } | undefined;
    for (const to of enemyNeighbours(from)) {
      if (targeted.has(to)) continue;
      const seen = view.state.governorates[to];
      if (!seen) continue;
      const chance = assaultWinChance(attacker, {
        at: to, terrain: map[to]!.terrain, fort: guessFort(state, seen, to), defender: guessArmy(seen), leader,
        dugIn: seen.dugInRound === state.round,             // known only where the bot can see
      });
      const worth = chance + (map[to]!.value ?? 0) * 0.02;
      if (chance >= cfg.attackFrom && (!best || worth > best.chance)) best = { to, chance: worth };
    }
    if (best && tryAdd({ type: 'move', path: [from, best.to], units, ...(withHero ? { withHero: true } : {}) })) {
      targeted.add(best.to);
    }
  }

  // 2. A spell, sometimes, when the hero has one that fits.
  if (rng() < cfg.spellChance) {
    for (const spell of spellCandidates(state, playerId, orders, border, enemyNeighbours)) {
      if (tryAdd(spell)) break;
    }
  }

  // 3. Recruits: infantry in border governorates first, keeping enough attack for the upkeep.
  const unitsNow = owned.reduce((n, id) => n + totalUnits(state.governorates[id]!.units) + totalUnits(state.governorates[id]!.recruiting), 0);
  let budget = me.attack - Math.ceil(unitsNow / ECONOMY.upkeepPerUnits);
  const recruitAt = [...border, ...owned.filter((id) => !border.includes(id))];
  if (me.capital) recruitAt.unshift(me.capital);
  for (const at of recruitAt) {
    for (let count = map[at]?.value ?? 0; count >= 1 && budget >= count; count--) {
      if (tryAdd({ type: 'recruit', at, unit: 'infantry', count })) { budget -= count; break; }
    }
  }

  // 4. Forts with the defence resource: the capital first, then the most threatened border governorate.
  const fortAt = [...(me.capital ? [me.capital] : []), ...[...border].sort((a, b) => enemyNeighbours(b).length - enemyNeighbours(a).length)];
  for (const at of fortAt) tryAdd({ type: 'build', at, building: 'fort' });

  // 5. The round bonus goes where the style wants it.
  if (me.bonusTo !== cfg.bonusTo) tryAdd({ type: 'bonus', to: cfg.bonusTo });

  // 6. Pact offers made to it last round: accepted half of the time.
  for (const offer of state.pactOffers ?? []) {
    if (offer.to === playerId && rng() < cfg.acceptPactChance) tryAdd({ type: 'pact-accept', from: offer.from });
  }
  return orders;
}

/** The units it can send from a governorate, leaving `keep` behind (the cheapest first). */
function sendable(units: Units, keep: number): Units {
  const out = { ...units };
  let left = keep;
  for (const type of ['infantry', 'archer', 'cavalry'] as const) {
    const stay = Math.min(out[type], left);
    out[type] -= stay;
    left -= stay;
  }
  return out;
}

/** The defender as the bot sees it: exact units when visible, otherwise a guess from the army size. */
function guessArmy(seen: GovernorateView): Army {
  const units = seen.units ?? (seen.size ? { ...emptyUnits(), infantry: SIZE_GUESS[seen.size] } : emptyUnits());
  return { player: seen.owner, units };
}

/** A hidden fort is unknown; capitals are public and start with a level-1 fort. */
function guessFort(state: MatchState, seen: GovernorateView, at: string): 0 | 1 | 2 {
  if (seen.fort !== undefined) return seen.fort;
  const isCapital = state.players.some((p) => p.capital === at) || (state.teams ?? []).some((t) => t.capital === at);
  return isCapital ? 1 : 0;
}

/** Spells the bot's hero could cast this round, best first. checkOrders decides which are allowed. */
function spellCandidates(
  state: MatchState, playerId: string, orders: Order[], border: string[],
  enemyNeighbours: (id: string) => string[],
): Order[] {
  const me = findPlayer(state, playerId);
  switch (me.hero) {
    case 'korrik':
      return border.map((target) => ({ type: 'spell', hero: 'korrik', target }));
    case 'brakka':
      return me.heroAt && border.includes(me.heroAt) ? [{ type: 'spell', hero: 'brakka', target: me.heroAt }] : [];
    case 'veyra': {
      const seen = [...new Set(border.flatMap(enemyNeighbours))];
      return seen.length >= 2 ? [{ type: 'spell', hero: 'veyra', targets: [seen[0]!, seen[1]!] }] : [];
    }
    case 'tivor': {
      const move = orders.findIndex((o) => o.type === 'move' && (state.governorates[o.path[o.path.length - 1]!]?.fort ?? 0) > 0);
      return move >= 0 ? [{ type: 'spell', hero: 'tivor', move }] : [];
    }
    case 'mirell':
      return orders.some((o) => o.type === 'move') ? [{ type: 'spell', hero: 'mirell' }] : [];
    case 'draxen':
      return [];             // his spell changes an order after the reveal, which needs a redirect
  }
}
