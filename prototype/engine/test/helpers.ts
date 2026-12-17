import governoratesJson from '../../../data/fantasy/governorates.json';
import { buildMap, createMatch } from '../src/index.ts';
import type { Governorate, MatchState, Order, PlayerOrders, Question, Units } from '../src/index.ts';

/** The game's map: the fantasy continent from data/fantasy/governorates.json (#106). */
export const governorates = governoratesJson as unknown as Governorate[];
export const map = buildMap(governorates);

export const u = (infantry = 0, archer = 0, cavalry = 0): Units => ({ infantry, archer, cavalry });

/** Luck exactly 1.0 for every side. */
export const noLuck = () => 0.5;

export const T0 = 1_000_000;

export function choiceQuestion(id = 'q1', answer = 1): Question {
  return {
    id, theme: 'history', kind: 'choice', answer, source: 'test',
    text: { ar: 'سؤال', en: 'Question' },
    options: { ar: ['أ', 'ب', 'ج', 'د'], en: ['A', 'B', 'C', 'D'] },
  };
}

export function numberQuestion(id = 'n1', answer = 1956, margin = 2): Question {
  return { id, theme: 'history', kind: 'number', answer, margin, source: 'test', text: { ar: 'سؤال', en: 'Question' } };
}

export function trueFalseQuestion(id = 't1', answer = 1): Question {
  return { id, theme: 'science', kind: 'true-false', answer, source: 'test', text: { ar: 'جملة', en: 'Statement' } };
}

export function newMatch(players = ['a', 'b', 'c']): MatchState {
  const heroes = ['veyra', 'korrik', 'draxen', 'brakka', 'tivor', 'mirell'] as const;
  return createMatch({
    matchId: 'm1',
    mode: 'solo',
    players: players.map((id, i) => ({ id, name: id.toUpperCase(), hero: heroes[i]! })),
    governorates,
    seedSecret: 'secret',
    now: T0,
  });
}

/**
 * A state in round 1 planning. `owners` gives governorate -> [player, units];
 * every other governorate belongs to 'c' with 2 infantry. Each player's capital is
 * the first governorate listed for them, where their hero also stands.
 */
export function warState(owners: Record<string, [string, Units?]>, players = ['a', 'b', 'c']): MatchState {
  const state = newMatch(players);
  for (const [id, gov] of Object.entries(state.governorates)) {
    const entry = owners[id];
    gov.owner = entry ? entry[0] : 'c';
    gov.units = entry?.[1] ?? u(2);
  }
  for (const player of state.players) {
    const first = Object.entries(owners).find(([, [owner]]) => owner === player.id)?.[0]
      ?? Object.keys(state.governorates).find((id) => state.governorates[id]!.owner === player.id);
    if (first) {
      player.capital = first;
      player.heroAt = first;
    }
    player.formerGovernorates = Object.keys(state.governorates).filter((id) => state.governorates[id]!.owner === player.id);
  }
  state.round = 1;
  state.phase = 'planning';
  state.phaseEndsAt = T0 + 40_000;
  state.warEndsAt = T0 + 20 * 60_000;
  return state;
}

export function ordersOf(playerId: string, orders: Order[], round = 1): PlayerOrders {
  return { playerId, round, orders };
}

export function move(path: string[], units: Units, withHero = false): Order {
  return withHero ? { type: 'move', path, units, withHero } : { type: 'move', path, units };
}
