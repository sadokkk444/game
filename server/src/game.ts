// One match on the server: it runs the engine through every phase, times each phase, plays the bots,
// and sends each phone only what that player may see (docs/data-format.md, "Online play").
import {
  TIMING, autoPick, beginRoundQuestion, beginSplitQuestion, botAnswer, botCapital, botOrders, botPick, buildMap,
  checkOrders, checkRedirect, correctPlayers, createMatch, createRng, endRound, endRoundQuestion,
  endSplitQuestion, orderDetails, ownedBy, pickGovernorate, pickableGovernorates, planningOptions, previewOrder,
  questionMs, rankAnswers, redirectOptions, resolveRound, resultViewFor, revealedFor, roundSeed, shuffled, standings,
  startWar, viewFor,
} from '@game/engine';
import type {
  Answer, BotLevel, GameMap, Governorate, HeroId, MatchState, Order, PlayerOrders, PlayerView, Question, Redirect, Rng, Team,
} from '@game/engine';
import type { Clock } from './clock.ts';
import type { QuestionView, ServerBody, ServerError } from './protocol.ts';

/** Starting values for the server's own timings. The rule timings are the engine's TIMING. */
export const SERVER = {
  pauseMs: 2_000,           // after a split question nobody won, or after the last pick, before the next question
  botPickMs: 2_000,         // a bot picks its governorate after 2 s
  previewsPerSecond: 10,    // a phone's previews past this in one second get no answer (#97)
} as const;

export interface Seat {
  id: string;
  name: string;
  hero: HeroId;
  team?: string;
  bot: boolean;
}

export interface GameSetup {
  matchId: string;
  mode: 'solo' | 'teams';
  seats: Seat[];
  teams?: Team[];
  governorates: Governorate[];
  questions: Question[];
  seedSecret: string;       // never leaves the server
  clock: Clock;
  botLevel: BotLevel;       // every bot plays at this level (#105)
  connected: (playerId: string) => boolean;            // a person's phone is connected now
  send: (playerId: string, body: ServerBody) => void;   // to a person's phone (never called for bots)
  onOver?: () => void;
}

type Open =
  | { kind: 'question'; phase: 'split' | 'round' | 'tie'; question: Question; answers: Answer[]; endsAt: number; who: string[] }
  | { kind: 'pick' }
  | { kind: 'capital'; choices: Record<string, string> }
  | { kind: 'planning'; orders: Map<string, Order[]>; ready: Set<string> }   // ready: bots, and people who pressed "I'm Done" (#105)
  | { kind: 'reveal'; before: MatchState; orders: PlayerOrders[]; redirects: Map<string, Redirect>; endsAt: number; draxen: boolean }
  | { kind: 'resolution' }
  | { kind: 'over'; winner: string; tieBreak: boolean };

const clone = <T>(value: T): T => JSON.parse(JSON.stringify(value)) as T;

export function questionView(q: Question): QuestionView {
  const { answer: _answer, margin: _margin, source: _source, ...view } = q;
  return view;
}

export class Game {
  readonly matchId: string;
  private state: MatchState;
  private readonly setup: GameSetup;
  private readonly map: GameMap;
  private readonly rng: Rng;
  private readonly deck: () => Question;
  private readonly ids: string[];
  private readonly people: string[];
  private readonly bots: Set<string>;
  private open: Open = { kind: 'resolution' };
  private timers: (() => void)[] = [];
  private readonly previews = new Map<string, number[]>();   // player -> times of their answered previews in the last second

  constructor(setup: GameSetup) {
    this.setup = setup;
    this.matchId = setup.matchId;
    this.map = buildMap(setup.governorates);
    this.rng = createRng(`server:${setup.seedSecret}`);
    const questions = setup.questions;
    if (questions.length === 0) throw new Error('no questions');
    let pile: Question[] = [];
    this.deck = () => {
      if (pile.length === 0) pile = shuffled(questions, this.rng);
      return pile.pop()!;
    };
    this.ids = setup.seats.map((s) => s.id);
    this.people = setup.seats.filter((s) => !s.bot).map((s) => s.id);
    this.bots = new Set(setup.seats.filter((s) => s.bot).map((s) => s.id));
    this.state = createMatch({
      matchId: setup.matchId,
      mode: setup.mode,
      players: setup.seats.map((s) => ({ id: s.id, name: s.name, hero: s.hero, ...(s.team !== undefined ? { team: s.team } : {}) })),
      ...(setup.teams ? { teams: setup.teams } : {}),
      governorates: setup.governorates,
      seedSecret: setup.seedSecret,
      now: setup.clock.now(),
    });
  }

  private get now(): number {
    return this.setup.clock.now();
  }

  /** Sends `match-started` to every person and asks the first split question. */
  start(): void {
    for (const id of this.people) this.setup.send(id, { type: 'match-started', matchId: this.matchId, view: this.viewOf(id) });
    this.nextSplitQuestion();
  }

  /** Stops every timer (the room is closing). */
  stop(): void {
    this.cancelTimers();
  }

  get phase(): MatchState['phase'] {
    return this.open.kind === 'over' ? 'finished' : this.state.phase;
  }

  /** Everything a phone needs after reconnecting: the view, and the open question or reveal. */
  resync(playerId: string): void {
    this.send(playerId, { type: 'view', view: this.viewOf(playerId) });
    const open = this.open;
    if (open.kind === 'question') {
      this.send(playerId, { type: 'question', question: questionView(open.question), phase: open.phase === 'round' ? 'round' : 'split', endsAt: open.endsAt });
    } else if (open.kind === 'planning') {
      this.send(playerId, this.checked(open, playerId));
      this.send(playerId, this.readyPlayers(open));
    } else if (open.kind === 'reveal') {
      this.send(playerId, this.revealFor(open, playerId));
    } else if (open.kind === 'over') {
      this.send(playerId, { type: 'match-over', ranking: standings(this.state).ranking, winner: open.winner, tieBreak: open.tieBreak });
    }
  }

  // ------------------------------------------------------------ actions from phones

  answer(playerId: string, questionId: string, value: number): ServerError | null {
    const open = this.open;
    if (open.kind !== 'question' || open.question.id !== questionId || !open.who.includes(playerId)) return 'wrong-phase';
    if (open.answers.some((a) => a.playerId === playerId)) return 'already-answered';
    open.answers.push({ playerId, questionId, value, receivedAt: this.now });
    if (open.who.every((id) => open.answers.some((a) => a.playerId === id))) this.closeQuestion();
    return null;
  }

  pick(playerId: string, at: string): ServerError | null {
    if (this.open.kind !== 'pick' || !this.state.split) return 'wrong-phase';
    if (this.state.split.pickOrder[0] !== playerId) return 'not-your-turn';
    if (!pickableGovernorates(this.state, playerId, this.map).includes(at)) return 'not-pickable';
    this.state = pickGovernorate(this.state, playerId, at, this.now, this.map);
    this.afterPick();
    return null;
  }

  capital(playerId: string, at: string): ServerError | null {
    const open = this.open;
    if (open.kind !== 'capital') return 'wrong-phase';
    if (!ownedBy(this.state, playerId).includes(at)) return 'not-pickable';
    open.choices[playerId] = at;
    const choosing = this.ids.filter((id) => ownedBy(this.state, id).length > 0);
    if (choosing.every((id) => open.choices[id] !== undefined)) this.endCapital();
    return null;
  }

  orders(playerId: string, round: number, orders: Order[]): ServerError | null {
    const open = this.open;
    if (open.kind !== 'planning' || round !== this.state.round) return 'wrong-phase';
    let checked;
    try {
      checked = this.checked(open, playerId, orders);
    } catch {
      return 'bad-message';
    }
    open.orders.set(playerId, orders);
    this.send(playerId, checked);
    if (open.ready.delete(playerId)) this.sendReady(open);   // changed orders: not done any more (#105)
    return null;
  }

  /**
   * "I'm Done" (#105), or not any more. Planning ends at once when every connected person is done.
   * Outside planning or for another round it is ignored, without an error.
   */
  ready(playerId: string, round: number, ready: boolean): ServerError | null {
    const open = this.open;
    if (open.kind !== 'planning' || round !== this.state.round) return null;
    if (ready === open.ready.has(playerId)) return null;
    if (ready) open.ready.add(playerId);
    else open.ready.delete(playerId);
    this.sendReady(open);
    this.endPlanningIfAllReady();
    return null;
  }

  /** A person's phone connected or dropped: planning doesn't wait for someone who is away (#105). */
  connectionChanged(): void {
    this.endPlanningIfAllReady();
  }

  /**
   * Checks one more order after the player's orders, without keeping it (#97). Outside planning,
   * for another round, or past SERVER.previewsPerSecond in a second, there is no answer.
   */
  preview(playerId: string, round: number, id: number, order: Order): ServerError | null {
    const open = this.open;
    if (open.kind !== 'planning' || round !== this.state.round) return null;
    const recent = (this.previews.get(playerId) ?? []).filter((t) => t > this.now - 1_000);
    this.previews.set(playerId, recent);
    if (recent.length >= SERVER.previewsPerSecond) return null;
    recent.push(this.now);
    let checked;
    try {
      checked = previewOrder(this.state, this.map, playerId, open.orders.get(playerId) ?? [], order);
    } catch {
      return 'bad-message';
    }
    this.send(playerId, { type: 'preview-checked', round, id, ...checked });
    return null;
  }

  redirect(playerId: string, redirect: Redirect): ServerError | null {
    const open = this.open;
    if (open.kind !== 'reveal') return 'wrong-phase';
    const mine = open.orders.find((po) => po.playerId === playerId);
    if (!mine || redirect.playerId !== playerId || redirect.round !== this.state.round) return 'bad-redirect';
    let error;
    try {
      error = checkRedirect(open.before, this.map, mine, redirect);
    } catch {
      return 'bad-redirect';
    }
    if (error !== null) return 'bad-redirect';
    open.redirects.set(playerId, redirect);
    return null;
  }

  // ------------------------------------------------------------ the split

  private nextSplitQuestion(): void {
    const question = this.deck();
    this.state = beginSplitQuestion(this.state, question, this.now);
    this.ask(question, 'split', this.ids, this.state.phaseEndsAt);
  }

  private startPick(): void {
    this.open = { kind: 'pick' };
    const picker = this.state.split!.pickOrder[0]!;
    if (this.bots.has(picker)) {
      this.after(SERVER.botPickMs, () => this.pick(picker, botPick(this.state, picker, this.map, this.rng)));
    }
    this.after(this.state.phaseEndsAt - this.now, () => {
      this.state = autoPick(this.state, this.now, this.map);
      this.afterPick();
    });
  }

  private afterPick(): void {
    this.cancelTimers();
    if (this.state.phase === 'capital') this.startCapital();
    else if (this.state.split!.pickOrder.length > 0) this.startPick();
    else {
      this.open = { kind: 'resolution' };
      this.after(SERVER.pauseMs, () => this.nextSplitQuestion());
    }
    this.sendViews();
  }

  // ------------------------------------------------------------ capitals

  private startCapital(): void {
    const choices: Record<string, string> = {};
    for (const id of this.bots) {
      const capital = botCapital(this.state, id, this.map);
      if (capital !== undefined) choices[id] = capital;
    }
    this.open = { kind: 'capital', choices };
    this.after(this.state.phaseEndsAt - this.now, () => this.endCapital());
  }

  private endCapital(): void {
    if (this.open.kind !== 'capital') return;
    const { choices } = this.open;
    this.cancelTimers();
    const question = this.deck();
    this.state = startWar(this.state, choices, question, this.now, this.map);
    this.sendViews();
    this.ask(question, 'round', this.ids, this.state.phaseEndsAt);
  }

  // ------------------------------------------------------------ questions

  private ask(question: Question, phase: 'split' | 'round' | 'tie', who: string[], endsAt: number): void {
    const open: Open = { kind: 'question', phase, question, answers: [], endsAt, who };
    this.open = open;
    for (const id of who) {
      if (!this.bots.has(id)) continue;
      const a = botAnswer(question, endsAt - this.now, this.rng, this.setup.botLevel);
      this.after(a.delayMs, () => this.answer(id, question.id, a.value));
    }
    this.after(endsAt - this.now, () => this.closeQuestion());
    for (const id of this.people) {
      if (this.open !== open) break;              // everyone already answered
      this.send(id, { type: 'question', question: questionView(question), phase: phase === 'round' ? 'round' : 'split', endsAt });
    }
  }

  private closeQuestion(): void {
    const open = this.open;
    if (open.kind !== 'question') return;
    this.cancelTimers();
    const { question, answers, phase } = open;
    const players = new Set(this.ids);
    const ranking = phase === 'round' ? [] : rankAnswers(question, answers).filter((id) => players.has(id));
    const result: ServerBody = {
      type: 'question-result', questionId: question.id, answer: question.answer,
      correct: correctPlayers(question, answers).filter((id) => players.has(id)), ranking,
    };
    for (const id of this.people) this.send(id, result);

    if (phase === 'split') {
      this.state = endSplitQuestion(this.state, question, answers, this.now);
      if (this.state.split!.pickOrder.length > 0) this.startPick();
      else {
        this.open = { kind: 'resolution' };
        this.after(SERVER.pauseMs, () => this.nextSplitQuestion());
      }
      this.sendViews();
    } else if (phase === 'round') {
      this.state = endRoundQuestion(this.state, question, answers, this.now);
      this.startPlanning();
    } else {
      this.over(ranking[0] ?? open.who[0]!, true);
    }
  }

  // ------------------------------------------------------------ the round

  private startPlanning(): void {
    const orders = new Map<string, Order[]>();
    for (const id of this.bots) orders.set(id, botOrders(this.state, id, this.map, this.rng, this.setup.botLevel));
    const open: Open = { kind: 'planning', orders, ready: new Set(this.bots) };
    this.open = open;
    this.after(this.state.phaseEndsAt - this.now, () => this.endPlanning());
    // Each phone gets the planning view, then what it may order (#97) and who is done (#105).
    for (const id of this.people) {
      this.send(id, { type: 'view', view: this.viewOf(id) });
      this.send(id, this.checked(open, id));
      this.send(id, this.readyPlayers(open));
    }
  }

  /** Ends planning when every connected person is done; with nobody connected, it lasts its full time (#105). */
  private endPlanningIfAllReady(): void {
    const open = this.open;
    if (open.kind !== 'planning') return;
    const here = this.people.filter((id) => this.setup.connected(id));
    if (here.length > 0 && here.every((id) => open.ready.has(id))) this.endPlanning();
  }

  private endPlanning(): void {
    if (this.open.kind !== 'planning') return;
    this.cancelTimers();
    const before = this.state;
    const all: PlayerOrders[] = [...this.open.orders].map(([playerId, orders]) => ({ playerId, round: before.round, orders }));
    const declared = (hero: 'draxen' | 'veyra') => all.some((po) => {
      const results = checkOrders(before, this.map, po.playerId, po.orders);
      return po.orders.some((o, i) => o.type === 'spell' && o.hero === hero && results[i] === null);
    });
    const draxen = declared('draxen');
    if (!draxen && !declared('veyra')) {
      this.resolve(before, all, []);
      return;
    }
    // The reveal step. With a Draxen spell, everyone sees the orders and Draxen's player may change
    // one move. With a Veyra spell, her player's view shows her two governorates' orders (viewOf).
    // A Veyra spell alone shows nobody else anything.
    const endsAt = this.now + TIMING.revealMs;
    this.state = { ...clone(before), phase: 'reveal', phaseEndsAt: endsAt };
    const open: Open = { kind: 'reveal', before, orders: all, redirects: new Map(), endsAt, draxen };
    this.open = open;
    for (const id of this.people) this.send(id, this.revealFor(open, id));
    this.sendViews();
    this.after(TIMING.revealMs, () => this.resolve(before, all, [...open.redirects.values()]));
  }

  private resolve(before: MatchState, orders: PlayerOrders[], redirects: Redirect[]): void {
    this.cancelTimers();
    const start = { ...clone(before), phaseEndsAt: this.now };       // resolution lasts TIMING.resolutionMs from now
    const rng = createRng(roundSeed(before.matchId, before.round, before.seedSecret));
    const result = resolveRound(start, orders, redirects, rng, this.map);
    this.state = result.newState;
    this.open = { kind: 'resolution' };
    for (const id of this.people) this.send(id, { type: 'round-result', result: resultViewFor(result, before, id, this.map) });
    this.after(this.state.phaseEndsAt - this.now, () => this.endOfRound());
  }

  private endOfRound(): void {
    this.cancelTimers();
    const ended = endRound(this.state, this.now, this.map);
    this.state = ended.state;
    for (const id of this.people) this.send(id, { type: 'round-end', events: ended.events, view: this.viewOf(id) });
    if (this.state.phase === 'finished') {
      this.finish();
      return;
    }
    const question = this.deck();
    this.state = beginRoundQuestion(this.state, question, this.now);
    this.sendViews();
    this.ask(question, 'round', this.ids, this.state.phaseEndsAt);
  }

  // ------------------------------------------------------------ the end

  private finish(): void {
    const { ranking, tied } = standings(this.state);
    if (tied.length === 0) {
      this.over(ranking[0]!.player, false);
      return;
    }
    // A tie for first place: a number question for the tied players, closest then fastest.
    const numbers = this.setup.questions.filter((q) => q.kind === 'number');
    const question = numbers.length > 0 ? numbers[Math.floor(this.rng() * numbers.length)]! : this.deck();
    this.ask(question, 'tie', tied, this.now + questionMs(question, 'split'));
  }

  private over(winner: string, tieBreak: boolean): void {
    this.cancelTimers();
    this.open = { kind: 'over', winner, tieBreak };
    const ranking = standings(this.state).ranking;
    for (const id of this.people) this.send(id, { type: 'match-over', ranking, winner, tieBreak });
    this.setup.onOver?.();
  }

  // ------------------------------------------------------------ helpers

  private viewOf(playerId: string): PlayerView {
    const open = this.open;
    const mine = open.kind === 'planning' ? open.orders.get(playerId) : undefined;
    const view = viewFor(this.state, playerId, this.map, mine ? { playerId, round: this.state.round, orders: mine } : undefined);
    if (open.kind === 'reveal') {
      const revealed = revealedFor(open.before, open.orders, playerId, this.map);
      if (revealed.length > 0) view.revealed = revealed;
    }
    return view;
  }

  /** The engine's checks of a player's orders, what each costs and does, and what they may add (#97). */
  private checked(open: Extract<Open, { kind: 'planning' }>, playerId: string, orders = open.orders.get(playerId) ?? []): ServerBody {
    return {
      type: 'orders-checked',
      round: this.state.round,
      results: checkOrders(this.state, this.map, playerId, orders),
      details: orderDetails(this.state, this.map, playerId, orders),
      options: planningOptions(this.state, this.map, playerId, orders),
    };
  }

  /** The reveal as one player sees it; the Draxen player also gets the moves he may change (#97). */
  private revealFor(open: Extract<Open, { kind: 'reveal' }>, playerId: string): ServerBody {
    const mine = open.orders.find((po) => po.playerId === playerId);
    const redirects = open.draxen && mine ? redirectOptions(open.before, this.map, mine) : [];
    return {
      type: 'reveal', round: open.before.round, orders: this.seenOrders(open, playerId), endsAt: open.endsAt,
      ...(redirects.length > 0 ? { redirects } : {}),
    };
  }

  private seenOrders(open: Extract<Open, { kind: 'reveal' }>, playerId: string) {
    if (!open.draxen) return [];
    const asResult = { round: open.before.round, revealedOrders: open.orders, redirects: [], battles: [], events: [], newState: open.before };
    return resultViewFor(asResult, open.before, playerId, this.map).revealedOrders;
  }

  /** Who is done planning, in seat order (#105). */
  private readyPlayers(open: Extract<Open, { kind: 'planning' }>): ServerBody {
    return { type: 'ready-players', round: this.state.round, players: this.ids.filter((id) => open.ready.has(id)) };
  }

  private sendReady(open: Extract<Open, { kind: 'planning' }>): void {
    const body = this.readyPlayers(open);
    for (const id of this.people) this.send(id, body);
  }

  private sendViews(): void {
    for (const id of this.people) this.send(id, { type: 'view', view: this.viewOf(id) });
  }

  private send(playerId: string, body: ServerBody): void {
    this.setup.send(playerId, body);
  }

  private after(ms: number, fn: () => void): void {
    this.timers.push(this.setup.clock.after(ms, fn));
  }

  private cancelTimers(): void {
    for (const cancel of this.timers) cancel();
    this.timers = [];
  }
}
