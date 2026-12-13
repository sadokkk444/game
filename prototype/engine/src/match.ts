// Match flow before and around the war: setup, the governorate split, capitals,
// the round question and the timers. docs/design-v0.4.md, "Match flow".
// Pure functions: each returns a new state and never changes the one it is given.
import type {
  Answer, Governorate, HeroId, MatchState, Player, Question, Team,
} from './types.ts';

/** Starting values from the design. Change them here, in the design and in docs/decisions.md together. */
export const TIMING = {
  splitChoiceMs: 10_000,     // split question, multiple choice
  splitNumberMs: 15_000,     // split question, number
  splitPickMs: 10_000,       // time to pick a governorate on the map
  capitalMs: 20_000,         // secret capital choice
  questionMs: 15_000,        // round question
  planningMs: 40_000,
  revealMs: 10_000,          // only when a Draxen spell was declared
  resolutionMs: 20_000,
  warMs: 20 * 60_000,
  greatWarMs: 3 * 60_000,    // the last 3 minutes
} as const;

export const START = {
  attack: 10,
  defence: 10,
  infantryPerGovernorate: 2,
  splitQuestions: 12,
  minPlayers: 2,
  maxPlayers: 6,
} as const;

export const ROUND_QUESTION = { reward: 3, fastestBonus: 1 } as const;

/** Thrown when an action breaks the rules (picking out of turn, a governorate already taken...). */
export class RuleError extends Error {}

export interface PlayerSetup {
  id: string;
  name: string;
  hero: HeroId;
  team?: string;
}

export interface MatchSetup {
  matchId: string;
  mode: 'solo' | 'teams';
  players: PlayerSetup[];
  teams?: Team[];
  governorates: Governorate[];
  seedSecret: string;        // random, chosen by the server; never sent to phones
  now: number;
}

/** A static map indexed by governorate id. */
export type GameMap = Record<string, Governorate>;

export function buildMap(governorates: Governorate[]): GameMap {
  return Object.fromEntries(governorates.map((g) => [g.id, g]));
}

export function clone<T>(value: T): T {
  return JSON.parse(JSON.stringify(value)) as T;
}

export function findPlayer(state: MatchState, playerId: string): Player {
  const player = state.players.find((p) => p.id === playerId);
  if (!player) throw new RuleError(`unknown player ${playerId}`);
  return player;
}

/** Governorate ids owned by a player, in map order. */
export function ownedBy(state: MatchState, playerId: string): string[] {
  return Object.keys(state.governorates).filter((id) => state.governorates[id]!.owner === playerId);
}

/** A new match, ready for the split. Every governorate starts neutral with 2 infantry. */
export function createMatch(setup: MatchSetup): MatchState {
  const count = setup.players.length;
  if (count < START.minPlayers || count > START.maxPlayers) {
    throw new RuleError(`a match needs ${START.minPlayers} to ${START.maxPlayers} players, not ${count}`);
  }
  if (new Set(setup.players.map((p) => p.id)).size !== count) throw new RuleError('player ids must be unique');

  const players: Player[] = setup.players.map((p) => ({
    id: p.id,
    name: p.name,
    ...(p.team !== undefined ? { team: p.team } : {}),
    hero: p.hero,
    attack: START.attack,
    defence: START.defence,
    bonusTo: 'attack',
    controlPoints: 0,
    spellsUsed: 0,
    rebel: false,
    formerGovernorates: [],
  }));

  const governorates: MatchState['governorates'] = {};
  for (const g of setup.governorates) {
    governorates[g.id] = {
      owner: null,
      units: { infantry: START.infantryPerGovernorate, archer: 0, cavalry: 0 },
      recruiting: { infantry: 0, archer: 0, cavalry: 0 },
      fort: 0,
      depot: false,
      watchtower: false,
    };
  }

  return {
    matchId: setup.matchId,
    mode: setup.mode,
    round: 0,
    phase: 'split',
    phaseEndsAt: setup.now,
    players,
    ...(setup.teams ? { teams: clone(setup.teams) } : {}),
    governorates,
    pacts: [],
    split: { questionIndex: 0, pickOrder: [] },
    seedSecret: setup.seedSecret,
  };
}

// ---------------------------------------------------------------- answers

/** Each player's first answer to this question. */
function firstAnswers(question: Question, answers: Answer[]): Answer[] {
  const first = new Map<string, Answer>();
  for (const a of [...answers].sort((x, y) => x.receivedAt - y.receivedAt)) {
    if (a.questionId === question.id && !first.has(a.playerId)) first.set(a.playerId, a);
  }
  return [...first.values()];
}

/** Whether an answer counts as correct in the round question. */
export function isCorrect(question: Question, value: number): boolean {
  if (question.kind === 'choice') return value === question.answer;
  return Math.abs(value - question.answer) <= (question.margin ?? 0);
}

/**
 * Ranking for a split question:
 * - multiple choice: correct answers only, fastest first;
 * - number: everyone, closest first, then fastest.
 */
export function rankAnswers(question: Question, answers: Answer[]): string[] {
  const list = firstAnswers(question, answers);
  if (question.kind === 'choice') {
    return list.filter((a) => a.value === question.answer).map((a) => a.playerId);
  }
  return list
    .sort((x, y) => Math.abs(x.value - question.answer) - Math.abs(y.value - question.answer) || x.receivedAt - y.receivedAt)
    .map((a) => a.playerId);
}

// ---------------------------------------------------------------- split

export function beginSplitQuestion(state: MatchState, question: Question, now: number): MatchState {
  if (state.phase !== 'split' || !state.split) throw new RuleError('not in the split');
  if (state.split.pickOrder.length > 0) throw new RuleError('governorates are still being picked');
  const next = clone(state);
  next.currentQuestionId = question.id;
  next.phaseEndsAt = now + (question.kind === 'choice' ? TIMING.splitChoiceMs : TIMING.splitNumberMs);
  return next;
}

/**
 * End of a split question: the winner picks a free governorate first, the runner-up the next.
 * With 2 players, or with only one correct answer, the winner takes both.
 * If nobody is right, nobody picks and a new question is asked for the same turn.
 */
export function endSplitQuestion(state: MatchState, question: Question, answers: Answer[], now: number): MatchState {
  if (state.phase !== 'split' || !state.split) throw new RuleError('not in the split');
  const next = clone(state);
  const split = next.split!;
  delete next.currentQuestionId;
  const ranking = rankAnswers(question, answers).filter((id) => next.players.some((p) => p.id === id));
  if (ranking.length === 0) {
    next.phaseEndsAt = now;
    return next;
  }
  const winner = ranking[0]!;
  const runnerUp = next.players.length === 2 ? winner : (ranking[1] ?? winner);
  const free = Object.values(next.governorates).filter((g) => g.owner === null).length;
  split.pickOrder = [winner, runnerUp].slice(0, Math.min(2, free));
  next.phaseEndsAt = now + TIMING.splitPickMs;
  return next;
}

export function pickGovernorate(state: MatchState, playerId: string, governorateId: string, now: number): MatchState {
  if (state.phase !== 'split' || !state.split) throw new RuleError('not in the split');
  if (state.split.pickOrder[0] !== playerId) throw new RuleError(`it is not ${playerId}'s turn to pick`);
  const gov = state.governorates[governorateId];
  if (!gov) throw new RuleError(`unknown governorate ${governorateId}`);
  if (gov.owner !== null) throw new RuleError(`${governorateId} is already taken`);

  const next = clone(state);
  const split = next.split!;
  next.governorates[governorateId]!.owner = playerId;
  const player = findPlayer(next, playerId);
  if (!player.formerGovernorates.includes(governorateId)) player.formerGovernorates.push(governorateId);
  split.pickOrder.shift();
  next.phaseEndsAt = now + TIMING.splitPickMs;

  if (split.pickOrder.length === 0) {
    split.questionIndex += 1;
    next.phaseEndsAt = now;
    const anyFree = Object.values(next.governorates).some((g) => g.owner === null);
    if (!anyFree || split.questionIndex >= START.splitQuestions) {
      next.phase = 'capital';
      next.phaseEndsAt = now + TIMING.capitalMs;
      delete next.split;
    }
  }
  return next;
}

/**
 * When the pick time runs out: the first free governorate (in map order) that borders one the
 * player already owns, so their land stays together; if there is none, the first free one.
 */
export function autoPick(state: MatchState, now: number, map: GameMap): MatchState {
  const playerId = state.split?.pickOrder[0];
  if (!playerId) throw new RuleError('nobody is picking');
  const free = Object.keys(state.governorates).filter((id) => state.governorates[id]!.owner === null);
  if (free.length === 0) throw new RuleError('no free governorate');
  const owned = new Set(ownedBy(state, playerId));
  const next = free.find((id) => map[id]?.neighbours.some((n) => owned.has(n))) ?? free[0]!;
  return pickGovernorate(state, playerId, next, now);
}

/** A missed capital choice: the governorate with the most neighbours of the same owner; map order on a tie. */
function defaultCapital(owned: string[], map: GameMap): string | undefined {
  const mine = new Set(owned);
  let best: string | undefined;
  let bestCount = -1;
  for (const id of owned) {
    const count = map[id]?.neighbours.filter((n) => mine.has(n)).length ?? 0;
    if (count > bestCount) { best = id; bestCount = count; }
  }
  return best;
}

// ---------------------------------------------------------------- capitals and the war

/**
 * Capitals are revealed together and get a free level-1 fort, then the 20-minute war starts
 * with the first round question. A missing or invalid choice falls back to the player's governorate
 * with the most neighbours they own (map order on a tie). In team mode each team has one capital: the choice of its first
 * member (in `members` order) who chose a team governorate. A player with no governorate
 * after the split starts as a rebel.
 */
export function startWar(
  state: MatchState, choices: Record<string, string>, firstQuestion: Question, now: number, map: GameMap,
): MatchState {
  if (state.phase !== 'capital') throw new RuleError('not in the capital choice');
  const next = clone(state);

  if (next.mode === 'teams' && next.teams) {
    for (const team of next.teams) {
      const owned = team.members.flatMap((id) => ownedBy(next, id));
      const chosen = team.members.map((id) => choices[id]).find((c) => c !== undefined && owned.includes(c));
      const capital = chosen ?? defaultCapital(owned, map);
      if (capital === undefined) continue;
      team.capital = capital;
      next.governorates[capital]!.fort = Math.max(next.governorates[capital]!.fort, 1) as 0 | 1 | 2;
      for (const id of team.members) findPlayer(next, id).heroAt = capital;
    }
  } else {
    for (const player of next.players) {
      const owned = ownedBy(next, player.id);
      const choice = choices[player.id];
      const capital = choice !== undefined && owned.includes(choice) ? choice : defaultCapital(owned, map);
      if (capital === undefined) continue;
      player.capital = capital;
      player.heroAt = capital;
      next.governorates[capital]!.fort = Math.max(next.governorates[capital]!.fort, 1) as 0 | 1 | 2;
    }
  }
  for (const player of next.players) {
    if (ownedBy(next, player.id).length === 0) player.rebel = true;
  }

  next.warEndsAt = now + TIMING.warMs;
  next.round = 0;
  return beginRoundQuestion(next, firstQuestion, now);
}

// ---------------------------------------------------------------- the round question

/** A new round starts with its question (15 s). */
export function beginRoundQuestion(state: MatchState, question: Question, now: number): MatchState {
  if (state.phase !== 'capital' && state.phase !== 'round-end') throw new RuleError(`cannot start a round from ${state.phase}`);
  const next = clone(state);
  next.round += 1;
  next.phase = 'question';
  next.currentQuestionId = question.id;
  next.phaseEndsAt = now + TIMING.questionMs;
  return next;
}

/** Players who answered correctly, fastest first. */
export function correctPlayers(question: Question, answers: Answer[]): string[] {
  return firstAnswers(question, answers).filter((a) => isCorrect(question, a.value)).map((a) => a.playerId);
}

/**
 * End of the round question: each correct answer gives +3 to the player's chosen resource,
 * the fastest correct answer +1 more. Rebels answer too. Then planning starts (40 s).
 */
export function endRoundQuestion(state: MatchState, question: Question, answers: Answer[], now: number): MatchState {
  if (state.phase !== 'question') throw new RuleError('no round question in progress');
  const next = clone(state);
  const correct = correctPlayers(question, answers).filter((id) => next.players.some((p) => p.id === id));
  correct.forEach((id, index) => {
    const player = findPlayer(next, id);
    player[player.bonusTo] += ROUND_QUESTION.reward + (index === 0 ? ROUND_QUESTION.fastestBonus : 0);
  });
  delete next.currentQuestionId;
  next.phase = 'planning';
  next.phaseEndsAt = now + TIMING.planningMs;
  return next;
}

// ---------------------------------------------------------------- timers

export function isPhaseOver(state: MatchState, now: number): boolean {
  return now >= state.phaseEndsAt;
}

/** The last 3 minutes of the war. */
export function isGreatWar(state: MatchState, now: number): boolean {
  return state.warEndsAt !== undefined && now < state.warEndsAt && state.warEndsAt - now <= TIMING.greatWarMs;
}
