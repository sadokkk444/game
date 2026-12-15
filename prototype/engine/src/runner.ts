// A headless match: bots in every seat, from the split to the results, with no UI.
// Pure and seeded: the same setup and seed always play the same match. In stage 3 it becomes
// the balancing simulator (1,000 matches).
import { botAnswer, botCapital, botOrders, botPick, type BotLevel, type BotStyle } from './bot.ts';
import {
  TIMING, beginRoundQuestion, beginSplitQuestion, createMatch, endRoundQuestion, endSplitQuestion,
  buildMap, isGreatWar, ownedBy, pickGovernorate, questionMs, rankAnswers, startWar,
} from './match.ts';
import { createRng, roundSeed, shuffled, type Rng } from './rng.ts';
import { endRound, resolveRound, standings, type Standing } from './round.ts';
import type { Answer, Governorate, HeroId, MatchEvent, MatchState, PlayerOrders, Question } from './types.ts';

export const RUNNER = {
  startAt: 1_000_000,       // the match clock starts here (ms)
  pickMs: 2_000,            // a bot picks a governorate in 2 s
  capitalMs: 3_000,         // and chooses its capital in 3 s
  maxSplitQuestions: 200,   // a split that needs more questions than this is stuck
  maxRounds: 100,           // so is a war with more rounds than this
} as const;

export interface RunnerSetup {
  seed: string;
  heroes: HeroId[];         // one per bot, 2 to 6, all different
  governorates: Governorate[];
  questions: Question[];
  level?: BotLevel;         // every bot's level; 'easy' when left out
  levels?: BotLevel[];      // one per bot, instead of `level`
  styles?: BotStyle[];      // one per bot; 'balanced' when left out
}

export interface MatchRun {
  winner: string;
  ranking: Standing[];
  tieBreak: boolean;        // the winner was decided by a number question
  rounds: number;
  gameMs: number;           // match time from the first split question to the end of the war
  splitQuestions: number;
  afterSplit: Record<string, number>;          // governorates each bot held when the war started
  history: Record<string, number>[];           // governorates each bot held after each round
  greatWarFromRound: number | null;            // the first round that ended in the Great War
  events: MatchEvent[];
  eventsByRound: MatchEvent[][];               // index 0 is round 1
  state: MatchState;        // the finished match
}

/** Plays a full match with bots: split, capitals, the war round by round, then the results. */
export function runMatch(setup: RunnerSetup): MatchRun {
  const rng = createRng(`runner:${setup.seed}`);
  const map = buildMap(setup.governorates);
  const level = setup.level ?? 'easy';
  const deck = questionDeck(setup.questions, rng);
  const ids = setup.heroes.map((_, i) => `bot${i + 1}`);
  const levelOf = (playerId: string): BotLevel => setup.levels?.[ids.indexOf(playerId)] ?? level;
  let now: number = RUNNER.startAt;
  let state = createMatch({
    matchId: `run-${setup.seed}`,
    mode: 'solo',
    players: setup.heroes.map((hero, i) => ({ id: ids[i]!, name: `Bot ${i + 1}`, hero })),
    governorates: setup.governorates,
    seedSecret: setup.seed,
    now,
  });

  // Everyone answers; the question ends when all have answered, or when its time is up.
  const ask = (question: Question, limit: number): { answers: Answer[]; endsAt: number } => {
    const answers = ids.map((playerId) => {
      const a = botAnswer(question, limit, rng, levelOf(playerId));
      return { playerId, questionId: question.id, value: a.value, receivedAt: now + a.delayMs };
    });
    const endsAt = Math.min(now + limit, Math.max(...answers.map((a) => a.receivedAt)));
    return { answers, endsAt };
  };

  // The split.
  let splitQuestions = 0;
  while (state.phase === 'split') {
    if (++splitQuestions > RUNNER.maxSplitQuestions) throw new Error('the split is stuck');
    const question = deck();
    state = beginSplitQuestion(state, question, now);
    const { answers, endsAt } = ask(question, questionMs(question, 'split'));
    now = endsAt;
    state = endSplitQuestion(state, question, answers, now);
    while (state.phase === 'split' && state.split!.pickOrder.length > 0) {
      const picker = state.split!.pickOrder[0]!;
      now += RUNNER.pickMs;
      state = pickGovernorate(state, picker, botPick(state, picker, map, rng), now, map);
    }
  }

  // Capitals, then the war.
  const choices: Record<string, string> = {};
  for (const id of ids) {
    const capital = botCapital(state, id, map);
    if (capital !== undefined) choices[id] = capital;
  }
  now += RUNNER.capitalMs;
  const events: MatchEvent[] = [];
  const eventsByRound: MatchEvent[][] = [];
  const history: Record<string, number>[] = [];
  const count = () => Object.fromEntries(ids.map((id) => [id, ownedBy(state, id).length]));
  const afterSplit = count();
  let greatWarFromRound: number | null = null;
  let question = deck();
  state = startWar(state, choices, question, now, map);

  for (;;) {
    if (state.round > RUNNER.maxRounds) throw new Error('the war is stuck');
    // The round question.
    const { answers, endsAt } = ask(question, questionMs(question, 'round'));
    now = endsAt;
    state = endRoundQuestion(state, question, answers, now);
    // Secret planning, then resolution.
    const orders: PlayerOrders[] = ids.map((playerId) => ({
      playerId, round: state.round, orders: botOrders(state, playerId, map, rng, levelOf(playerId), setup.styles?.[ids.indexOf(playerId)] ?? 'balanced'),
    }));
    now += TIMING.planningMs;
    const result = resolveRound(state, orders, [], createRng(roundSeed(state.matchId, state.round, state.seedSecret)), map);
    now += TIMING.resolutionMs;
    if (greatWarFromRound === null && isGreatWar(result.newState, now)) greatWarFromRound = state.round;
    const ended = endRound(result.newState, now, map);
    eventsByRound.push([...result.events, ...ended.events]);
    events.push(...result.events, ...ended.events);
    state = ended.state;
    history.push(count());
    if (state.phase === 'finished') break;
    question = deck();
    state = beginRoundQuestion(state, question, now);
  }

  // Results: a tie for first place is decided by a number question, closest then fastest.
  const { ranking, tied } = standings(state);
  let winner = ranking[0]!.player;
  if (tied.length > 0) {
    const numbers = setup.questions.filter((q) => q.kind === 'number');
    const tieQuestion = numbers.length > 0 ? numbers[Math.floor(rng() * numbers.length)]! : deck();
    const limit = questionMs(tieQuestion, 'split');
    const answers = tied.map((playerId) => {
      const a = botAnswer(tieQuestion, limit, rng, levelOf(playerId));
      return { playerId, questionId: tieQuestion.id, value: a.value, receivedAt: now + a.delayMs };
    });
    winner = rankAnswers(tieQuestion, answers)[0] ?? tied[0]!;
  }

  return {
    winner, ranking, tieBreak: tied.length > 0, rounds: state.round,
    gameMs: now - RUNNER.startAt, splitQuestions, afterSplit, history, greatWarFromRound, events, eventsByRound, state,
  };
}

/** Questions in a shuffled order, reshuffled when all have been asked. */
function questionDeck(questions: Question[], rng: Rng): () => Question {
  if (questions.length === 0) throw new Error('no questions');
  let pile: Question[] = [];
  return () => {
    if (pile.length === 0) {
      pile = shuffled(questions, rng);
    }
    return pile.pop()!;
  };
}
