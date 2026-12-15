// Bots: pure functions, the match state in and a decision out, so the same code runs on the server.
// Three levels (stage 5, #97): easy (stage 2), normal and hard. A level sets how well a bot answers
// and which of the smarter planning steps below it uses; a style sets how bold it is.
// A bot plans from its own view of the match (fog of war), like a player: it never sees hidden armies.
import { BATTLE, assaultWinChance, type Army } from './battle.ts';
import { ECONOMY } from './economy.ts';
import { isAlly } from './friends.ts';
import { TIMING, findPlayer, ownedBy, pickableGovernorates, type GameMap } from './match.ts';
import { shuffled, type Rng } from './rng.ts';
import { ARMY, checkOrders, leaderOf } from './round.ts';
import type { ArmySize, GovernorateView, MatchState, Order, PlayerView, Question, UnitType, Units } from './types.ts';
import { UNIT_TYPES, emptyUnits, totalUnits } from './units.ts';
import { viewFor } from './view.ts';

export type BotLevel = 'easy' | 'normal' | 'hard';
export const BOT_LEVELS: readonly BotLevel[] = ['easy', 'normal', 'hard'];
/** How a bot plays: when it attacks, what it leaves home, and where its round bonus goes. */
export type BotStyle = 'aggressive' | 'balanced' | 'defensive';
export const BOT_STYLES: readonly BotStyle[] = ['aggressive', 'balanced', 'defensive'];

interface LevelConfig {
  accuracy: number;         // chance to answer a question right
  minAnswerMs: number;      // answers come between this and `maxAnswerShare` of the question's time
  maxAnswerShare: number;
  spellChance: number;      // chance to cast a spell in a round when one is allowed
  acceptPactChance: number; // chance to accept a pact offer (without `smartPacts`)
  joinAttacks: boolean;     // several armies attack one governorate together when none can win alone
  smartTargets: boolean;    // prefers capitals and governorates that finish one of its regions
  counterUnits: boolean;    // recruits the unit type that beats its neighbours' armies, not only infantry
  depots: boolean;          // spends spare defence on depots while the war is long enough to pay them back
  smartPacts: boolean;      // accepts every pact offer except from the leader or a player it attacks
}

// Starting values (decisions.md). Easy is the stage 2 bot, unchanged.
export const BOT: Record<BotLevel, LevelConfig> = {
  easy: {
    accuracy: 0.6, minAnswerMs: 1_500, maxAnswerShare: 0.8, spellChance: 0.3, acceptPactChance: 0.5,
    joinAttacks: false, smartTargets: false, counterUnits: false, depots: false, smartPacts: false,
  },
  normal: {
    accuracy: 0.7, minAnswerMs: 1_200, maxAnswerShare: 0.65, spellChance: 0.5, acceptPactChance: 0.5,
    joinAttacks: true, smartTargets: false, counterUnits: true, depots: false, smartPacts: false,
  },
  hard: {
    accuracy: 0.8, minAnswerMs: 1_000, maxAnswerShare: 0.5, spellChance: 1, acceptPactChance: 0.5,
    joinAttacks: true, smartTargets: true, counterUnits: true, depots: true, smartPacts: true,
  },
};

/** How much more a `smartTargets` bot wants a target, on top of its win chance and value. */
const TARGET_BONUS = { capital: 0.1, finishesRegion: 0.1 } as const;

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
  const delayMs = Math.round(cfg.minAnswerMs + rng() * Math.max(0, limitMs * cfg.maxAnswerShare - cfg.minAnswerMs));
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

  // Keeps all the orders, or none of them, if the engine allows them after the ones already kept.
  const tryAddAll = (list: Order[]): boolean => {
    const checked = checkOrders(state, map, playerId, [...orders, ...list]);
    if (checked.slice(orders.length).some((e) => e !== null)) return false;
    orders.push(...list);
    return true;
  };

  const owned = ownedBy(state, playerId);
  const enemyNeighbours = (id: string) => (map[id]?.neighbours ?? []).filter((n) => !isAlly(state, playerId, state.governorates[n]?.owner ?? null));
  const border = owned.filter((id) => enemyNeighbours(id).length > 0);
  const leader = leaderOf(state);
  const heroFreeAt = (id: string) => me.heroAt === id && (me.heroWoundedUntilRound ?? -1) < state.round;
  // The chance to take `to` with this army, against the defender as the bot sees it.
  const chanceAgainst = (attacker: Army, to: string): number | undefined => {
    const seen = view.state.governorates[to];
    if (!seen) return undefined;
    return assaultWinChance(attacker, {
      at: to, terrain: map[to]!.terrain, fort: guessFort(state, seen, to), defender: guessArmy(seen), leader,
      dugIn: seen.dugInRound === state.round,               // known only where the bot can see
    });
  };
  // How much the bot wants a target it can win with this chance.
  const worthOf = (to: string, chance: number): number => {
    const worth = chance + (map[to]!.value ?? 0) * 0.02;
    return cfg.smartTargets ? worth + targetBonus(state, playerId, map, to) : worth;
  };

  // 1. Attacks: from each border governorate, the best target it is likely to win; each target once.
  const targeted = new Set<string>();
  for (const from of shuffled(border, rng)) {
    const here = state.governorates[from]!.units;
    const units = sendable(here, cfg.keepHome);
    if (totalUnits(units) === 0) continue;
    const withHero = heroFreeAt(from);
    const attacker: Army = { player: playerId, units, ...(withHero ? { hero: me.hero } : {}) };
    let best: { to: string; chance: number } | undefined;
    for (const to of enemyNeighbours(from)) {
      if (targeted.has(to)) continue;
      const chance = chanceAgainst(attacker, to);
      if (chance === undefined) continue;
      const worth = worthOf(to, chance);
      if (chance >= cfg.attackFrom && (!best || worth > best.chance)) best = { to, chance: worth };
    }
    if (best && tryAdd({ type: 'move', path: [from, best.to], units, ...(withHero ? { withHero: true } : {}) })) {
      targeted.add(best.to);
    }
  }

  // 1b. Joined attacks: armies from several of its governorates that have not moved yet take on a
  // target none of them could win alone (the engine merges one player's armies, up to 10 units).
  if (cfg.joinAttacks) {
    const moved = new Set(orders.flatMap((o) => (o.type === 'move' ? [o.path[0]!] : [])));
    const candidates = [...new Set(border.flatMap(enemyNeighbours))].filter((to) => !targeted.has(to)).sort();
    const plans = candidates.map((to) => {
      const parts = joinedArmies(state, map, owned.filter((id) => !moved.has(id) && map[to]!.neighbours.includes(id)), cfg.keepHome, heroFreeAt);
      const units = sumUnits(parts.map((p) => p.units));
      const attacker: Army = { player: playerId, units, ...(parts.some((p) => p.withHero) ? { hero: me.hero } : {}) };
      const chance = parts.length >= 2 ? chanceAgainst(attacker, to) : undefined;
      return { to, parts, chance, worth: chance === undefined ? -1 : worthOf(to, chance) };
    }).sort((a, b) => b.worth - a.worth);
    for (const plan of plans) {
      if (plan.chance === undefined || plan.chance < cfg.attackFrom) continue;
      const parts = plan.parts.filter((p) => !moved.has(p.from));   // an earlier joined attack may have used some
      if (parts.length !== plan.parts.length) continue;
      const list: Order[] = parts.map((p) => ({ type: 'move', path: [p.from, plan.to], units: p.units, ...(p.withHero ? { withHero: true } : {}) }));
      if (tryAddAll(list)) {
        targeted.add(plan.to);
        for (const p of parts) moved.add(p.from);
      }
    }
  }

  // 2. A spell, sometimes, when the hero has one that fits.
  if (rng() < cfg.spellChance) {
    for (const spell of spellCandidates(state, view, playerId, orders, border, enemyNeighbours)) {
      if (tryAdd(spell)) break;
    }
  }

  // 3. Recruits: infantry in border governorates first, keeping enough attack for the upkeep.
  const unitsNow = owned.reduce((n, id) => n + totalUnits(state.governorates[id]!.units) + totalUnits(state.governorates[id]!.recruiting), 0);
  let budget = me.attack - Math.ceil(unitsNow / ECONOMY.upkeepPerUnits);
  const recruitAt = [...border, ...owned.filter((id) => !border.includes(id))];
  if (me.capital) recruitAt.unshift(me.capital);
  for (const at of recruitAt) {
    if (!cfg.counterUnits) {
      for (let count = map[at]?.value ?? 0; count >= 1 && budget >= count; count--) {
        if (tryAdd({ type: 'recruit', at, unit: 'infantry', count })) { budget -= count; break; }
      }
      continue;
    }
    // The unit that beats its neighbours' armies, else infantry when that is all it can pay for.
    const types = [...new Set<UnitType>([counterUnit(view, map, at, playerId, state), 'infantry'])];
    recruit: for (let count = map[at]?.value ?? 0; count >= 1; count--) {
      for (const unit of types) {
        const cost = ECONOMY.unitCost[unit] * count;
        if (budget >= cost && tryAdd({ type: 'recruit', at, unit, count })) { budget -= cost; break recruit; }
      }
    }
  }

  // 4. Forts with the defence resource: the capital first, then the most threatened border governorate.
  // With `depots`, depots in its safest governorates come between the two, while the war lasts long enough.
  const fortAt = [...(me.capital ? [me.capital] : []), ...[...border].sort((a, b) => enemyNeighbours(b).length - enemyNeighbours(a).length)];
  if (cfg.depots && me.capital) tryAdd({ type: 'build', at: me.capital, building: 'fort' });
  if (cfg.depots && depotPaysBack(state)) {
    const safest = [...owned].sort((a, b) => enemyNeighbours(a).length - enemyNeighbours(b).length || (a < b ? -1 : 1));
    for (const at of safest) tryAdd({ type: 'build', at, building: 'depot' });
  }
  for (const at of fortAt) tryAdd({ type: 'build', at, building: 'fort' });

  // 5. The round bonus goes where the style wants it.
  if (me.bonusTo !== cfg.bonusTo) tryAdd({ type: 'bonus', to: cfg.bonusTo });

  // 6. Pact offers made to it last round: accepted half of the time. With `smartPacts`: always,
  // except from the leader (unless it leads itself) or from a player it attacks this round.
  const attacked = new Set(orders.flatMap((o) => (o.type === 'move' ? [state.governorates[o.path[o.path.length - 1]!]?.owner ?? null] : [])));
  for (const offer of state.pactOffers ?? []) {
    if (offer.to !== playerId) continue;
    const accept = cfg.smartPacts
      ? !attacked.has(offer.from) && (offer.from !== leader || leader === playerId)
      : rng() < cfg.acceptPactChance;
    if (accept) tryAdd({ type: 'pact-accept', from: offer.from });
  }
  return orders;
}

/** Armies a joined attack could use, from these governorates: what each can send, 10 units in all at most. */
function joinedArmies(
  state: MatchState, map: GameMap, from: string[], keep: number, heroFreeAt: (id: string) => boolean,
): { from: string; units: Units; withHero: boolean }[] {
  const options = from.map((id) => ({ from: id, units: sendable(state.governorates[id]!.units, keep), withHero: heroFreeAt(id) }))
    .filter((p) => totalUnits(p.units) > 0)
    .sort((a, b) => totalUnits(b.units) - totalUnits(a.units) || (a.from < b.from ? -1 : 1));
  const parts: { from: string; units: Units; withHero: boolean }[] = [];
  let room: number = ARMY.maxUnitsPerGovernorate;
  for (const p of options) {
    if (room <= 0) break;
    const units = capUnits(p.units, room);
    room -= totalUnits(units);
    parts.push({ ...p, units });
  }
  return parts;
}

/** At most `max` units, dropping the cheapest first. */
function capUnits(units: Units, max: number): Units {
  const out = { ...units };
  let extra = totalUnits(out) - max;
  for (const type of ['infantry', 'archer', 'cavalry'] as const) {
    const drop = Math.min(out[type], Math.max(0, extra));
    out[type] -= drop;
    extra -= drop;
  }
  return out;
}

function sumUnits(list: Units[]): Units {
  const total = emptyUnits();
  for (const units of list) for (const type of UNIT_TYPES) total[type] += units[type];
  return total;
}

/** A capital to take, or the last governorate of a region where the bot holds all the others. */
function targetBonus(state: MatchState, playerId: string, map: GameMap, to: string): number {
  let bonus = 0;
  if (state.players.some((p) => p.capital === to) || (state.teams ?? []).some((t) => t.capital === to)) bonus += TARGET_BONUS.capital;
  const region = map[to]!.region;
  const others = Object.values(map).filter((g) => g.region === region && g.id !== to);
  if (others.length > 0 && others.every((g) => state.governorates[g.id]?.owner === playerId)) bonus += TARGET_BONUS.finishesRegion;
  return bonus;
}

/**
 * The unit type that beats the most common type among the enemy armies next to `at`, as the bot
 * sees them (an army it can only see the size of counts as infantry, like its other guesses).
 */
function counterUnit(view: PlayerView, map: GameMap, at: string, playerId: string, state: MatchState): UnitType {
  const seen = emptyUnits();
  for (const n of map[at]?.neighbours ?? []) {
    const gov = view.state.governorates[n];
    if (!gov || gov.owner === null || isAlly(state, playerId, gov.owner)) continue;
    const units = gov.units ?? (gov.size ? { ...emptyUnits(), infantry: SIZE_GUESS[gov.size] } : emptyUnits());
    for (const type of UNIT_TYPES) seen[type] += units[type];
  }
  const common = UNIT_TYPES.reduce((best, type) => (seen[type] > seen[best] ? type : best), 'infantry' as UnitType);
  return UNIT_TYPES.find((type) => BATTLE.beats[type] === common) ?? 'infantry';
}

/** Whether a depot built now still pays back its cost before the war ends (a round lasts about question + planning + resolution). */
function depotPaysBack(state: MatchState): boolean {
  if (state.warEndsAt === undefined) return false;
  const roundMs = TIMING.questionMs + TIMING.planningMs + TIMING.resolutionMs;
  const roundsLeft = (state.warEndsAt - state.phaseEndsAt) / roundMs;
  return roundsLeft > ECONOMY.buildingCost.depot / ECONOMY.depotBonus + 1;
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
  state: MatchState, view: PlayerView, playerId: string, orders: Order[], border: string[],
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
      // An attack on a fort it knows of: one it can see, or a capital's (forts are hidden otherwise).
      const fortKnown = (to: string) => {
        const seen = view.state.governorates[to];
        return seen !== undefined && guessFort(state, seen, to) > 0;
      };
      const move = orders.findIndex((o) => o.type === 'move' && fortKnown(o.path[o.path.length - 1]!));
      return move >= 0 ? [{ type: 'spell', hero: 'tivor', move }] : [];
    }
    case 'mirell':
      return orders.some((o) => o.type === 'move') ? [{ type: 'spell', hero: 'mirell' }] : [];
    case 'draxen':
      return [];             // his spell changes an order after the reveal, which needs a redirect
  }
}
