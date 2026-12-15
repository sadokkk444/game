// The balancing simulator (stage 3): many seeded bot matches, then a report on match length,
// who wins and why. Pure: the same options always give the same report.
import { BOT_STYLES, type BotLevel, type BotStyle } from './bot.ts';
import { createRng, shuffled } from './rng.ts';
import { runMatch, type MatchRun } from './runner.ts';
import type { Governorate, HeroId, Question } from './types.ts';

export const HEROES: readonly HeroId[] = ['veyra', 'korrik', 'draxen', 'brakka', 'tivor', 'mirell'];

export const SIMULATION = {
  maxWinRate: 0.6,          // stage 3 limit: no hero or strategy above a 60% win rate
  minMinutes: 15,           // matches should last 15 to 25 minutes
  maxMinutes: 25,
  earlyRound: 3,            // "who leads after round 3" as a sign of an early snowball
} as const;

export interface SimulationOptions {
  matches: number;
  seed: string;
  governorates: Governorate[];
  questions: Question[];
  players?: number[];       // bot counts to cycle through, 2 to 6; default [4]
  styles?: BotStyle[];      // styles to draw from; default all three
  levels?: BotLevel[];      // levels to draw from, one per seat; default every bot easy
}

/** What one match says about each bot. */
export interface SeatSummary {
  id: string;
  seat: number;             // 1 = first in id order (ties in battle go by id order)
  hero: HeroId;
  style: BotStyle;
  level: BotLevel;
  afterSplit: number;
  final: number;
  captures: number;
  spells: number;
  lostCapital: boolean;
  becameRebel: boolean;
}

export interface MatchSummary {
  seed: string;
  players: number;
  minutes: number;
  rounds: number;
  winner: string;
  tieBreak: boolean;
  seats: SeatSummary[];
  splitLeaders: string[];   // most governorates when the war started (ties included)
  earlyLeaders: string[];   // most governorates after round 3
  leadChanges: number;      // times the single leader changed from round to round
  captures: number;
  greatWarCaptures: number;
}

/** Plays every match and sums each one up. */
export function simulate(options: SimulationOptions): MatchSummary[] {
  const rng = createRng(`simulate:${options.seed}`);
  const counts = options.players ?? [4];
  const styles = options.styles ?? BOT_STYLES;
  const summaries: MatchSummary[] = [];
  for (let i = 0; i < options.matches; i++) {
    const players = counts[i % counts.length]!;
    const heroes = shuffled(HEROES, rng).slice(0, players);
    const seatStyles = heroes.map(() => styles[Math.floor(rng() * styles.length)]!);
    // Drawn only when asked for, so runs without levels stay the same as before levels existed.
    const levels = options.levels;
    const seatLevels = levels ? heroes.map(() => levels[Math.floor(rng() * levels.length)]!) : undefined;
    const seed = `${options.seed}-${i}`;
    const run = runMatch({
      seed, heroes, styles: seatStyles, ...(seatLevels ? { levels: seatLevels } : {}), governorates: options.governorates, questions: options.questions,
    });
    summaries.push(summarize(run, seed, seatStyles, seatLevels));
  }
  return summaries;
}

/** The numbers the report needs from one match. */
export function summarize(run: MatchRun, seed: string, styles: BotStyle[], levels?: BotLevel[]): MatchSummary {
  const ids = run.state.players.map((p) => p.id);
  const captures = run.events.filter((e) => e.type === 'captured');
  const seats: SeatSummary[] = run.state.players.map((p, i) => ({
    id: p.id,
    seat: i + 1,
    hero: p.hero,
    style: styles[i] ?? 'balanced',
    level: levels?.[i] ?? 'easy',
    afterSplit: run.afterSplit[p.id] ?? 0,
    final: run.ranking.find((r) => r.player === p.id)?.governorates ?? 0,
    captures: captures.filter((e) => e.by === p.id).length,
    spells: run.events.filter((e) => e.type === 'spell' && e.player === p.id).length,
    lostCapital: run.events.some((e) => e.type === 'capital-fell' && e.owner === p.id),
    becameRebel: run.events.some((e) => e.type === 'became-rebel' && e.player === p.id),
  }));
  const greatWarCaptures = run.greatWarFromRound === null ? 0
    : run.eventsByRound.slice(run.greatWarFromRound - 1).flat().filter((e) => e.type === 'captured').length;
  const early = run.history[SIMULATION.earlyRound - 1] ?? run.history[run.history.length - 1] ?? run.afterSplit;
  return {
    seed,
    players: ids.length,
    minutes: run.gameMs / 60_000,
    rounds: run.rounds,
    winner: run.winner,
    tieBreak: run.tieBreak,
    seats,
    splitLeaders: leaders(run.afterSplit),
    earlyLeaders: leaders(early),
    leadChanges: leadChanges(run.history),
    captures: captures.length,
    greatWarCaptures,
  };
}

// ---------------------------------------------------------------- the report

export interface GroupStats {
  key: string;
  games: number;            // seats played
  wins: number;
  winRate: number;          // wins ÷ games
  fairRate: number;         // the win rate if every seat were equal (average of 1 ÷ players)
  avgFinal: number;
  avgCaptures: number;
  avgSpells: number;
}

export interface SimulationReport {
  matches: number;
  minutes: { mean: number; p10: number; p50: number; p90: number; inRange: number };
  rounds: number;
  byHero: GroupStats[];
  byStyle: GroupStats[];
  byLevel: GroupStats[];     // not flagged: harder bots should win more
  bySeat: GroupStats[];
  byPlayers: { players: number; matches: number; minutes: number }[];
  why: {
    splitLeaderWins: number;      // share of matches won by a split leader
    earlyLeaderWins: number;      // share won by a leader after round 3
    leadChanges: number;          // average per match
    tieBreaks: number;            // share decided by a number question
    winnerLostCapital: number;    // share where the winner lost their capital
    capturesPerMatch: number;
    greatWarCaptureShare: number; // share of all captures made in the Great War
    rebelsPerMatch: number;
  };
  flags: string[];
}

export function buildReport(summaries: MatchSummary[]): SimulationReport {
  const n = summaries.length;
  const minutes = summaries.map((s) => s.minutes).sort((a, b) => a - b);
  const seats = summaries.flatMap((s) => s.seats.map((seat) => ({ seat, match: s })));
  const group = (keyOf: (seat: SeatSummary) => string): GroupStats[] => {
    const groups = new Map<string, typeof seats>();
    for (const entry of seats) {
      const key = keyOf(entry.seat);
      groups.set(key, [...(groups.get(key) ?? []), entry]);
    }
    return [...groups.entries()].map(([key, list]) => {
      const wins = list.filter((e) => e.match.winner === e.seat.id).length;
      return {
        key,
        games: list.length,
        wins,
        winRate: wins / list.length,
        fairRate: mean(list.map((e) => 1 / e.match.players)),
        avgFinal: mean(list.map((e) => e.seat.final)),
        avgCaptures: mean(list.map((e) => e.seat.captures)),
        avgSpells: mean(list.map((e) => e.seat.spells)),
      };
    }).sort((a, b) => b.winRate - a.winRate);
  };
  const byHero = group((s) => s.hero);
  const byStyle = group((s) => s.style);
  const byLevel = group((s) => s.level);
  const bySeat = group((s) => String(s.seat)).sort((a, b) => Number(a.key) - Number(b.key));
  const playerCounts = [...new Set(summaries.map((s) => s.players))].sort((a, b) => a - b);
  const allCaptures = summaries.reduce((sum, s) => sum + s.captures, 0);
  const winnerSeat = (s: MatchSummary) => s.seats.find((seat) => seat.id === s.winner)!;

  const report: SimulationReport = {
    matches: n,
    minutes: {
      mean: mean(minutes),
      p10: quantile(minutes, 0.1),
      p50: quantile(minutes, 0.5),
      p90: quantile(minutes, 0.9),
      inRange: share(summaries, (s) => s.minutes >= SIMULATION.minMinutes && s.minutes <= SIMULATION.maxMinutes),
    },
    rounds: mean(summaries.map((s) => s.rounds)),
    byHero,
    byStyle,
    byLevel,
    bySeat,
    byPlayers: playerCounts.map((players) => {
      const list = summaries.filter((s) => s.players === players);
      return { players, matches: list.length, minutes: mean(list.map((s) => s.minutes)) };
    }),
    why: {
      splitLeaderWins: share(summaries, (s) => s.splitLeaders.includes(s.winner)),
      earlyLeaderWins: share(summaries, (s) => s.earlyLeaders.includes(s.winner)),
      leadChanges: mean(summaries.map((s) => s.leadChanges)),
      tieBreaks: share(summaries, (s) => s.tieBreak),
      winnerLostCapital: share(summaries, (s) => winnerSeat(s).lostCapital),
      capturesPerMatch: allCaptures / Math.max(1, n),
      greatWarCaptureShare: allCaptures === 0 ? 0 : summaries.reduce((sum, s) => sum + s.greatWarCaptures, 0) / allCaptures,
      rebelsPerMatch: mean(summaries.map((s) => s.seats.filter((seat) => seat.becameRebel).length)),
    },
    flags: [],
  };
  report.flags = flagsFor(report);
  return report;
}

/** What breaks the stage 3 goals: a hero or style above 60%, or matches outside 15 to 25 minutes. */
export function flagsFor(report: SimulationReport): string[] {
  const flags: string[] = [];
  const pct = (x: number) => `${Math.round(x * 100)}%`;
  for (const [what, list] of [['Hero', report.byHero], ['Style', report.byStyle]] as const) {
    for (const g of list) {
      if (g.winRate > SIMULATION.maxWinRate) flags.push(`${what} ${g.key} wins ${pct(g.winRate)} of its matches (limit ${pct(SIMULATION.maxWinRate)}).`);
      else if (g.games >= 30 && g.winRate > 2 * g.fairRate) flags.push(`${what} ${g.key} wins ${pct(g.winRate)}, more than twice a fair share (${pct(g.fairRate)}).`);
    }
  }
  if (report.minutes.inRange < 0.9) flags.push(`Only ${pct(report.minutes.inRange)} of matches last ${SIMULATION.minMinutes} to ${SIMULATION.maxMinutes} minutes.`);
  return flags;
}

/** The report as Markdown, for the terminal or a file. */
export function formatReport(report: SimulationReport, title = 'Simulation report'): string {
  const pct = (x: number) => `${Math.round(x * 100)}%`;
  const num = (x: number) => x.toFixed(1);
  const table = (name: string, list: GroupStats[]) => [
    `| ${name} | Seats | Wins | Win rate | Fair share | Final governorates | Captures | Spells |`,
    '| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |',
    ...list.map((g) => `| ${g.key} | ${g.games} | ${g.wins} | **${pct(g.winRate)}** | ${pct(g.fairRate)} | ${num(g.avgFinal)} | ${num(g.avgCaptures)} | ${num(g.avgSpells)} |`),
  ].join('\n');
  const m = report.minutes;
  const w = report.why;
  return [
    `# ${title}`,
    '',
    `${report.matches} bot matches.`,
    '',
    '## Flags',
    '',
    report.flags.length ? report.flags.map((f) => `- ${f}`).join('\n') : '- None: no hero or style above 60%, and matches last 15 to 25 minutes.',
    '',
    '## Match length',
    '',
    `Mean ${num(m.mean)} min (10% ${num(m.p10)}, median ${num(m.p50)}, 90% ${num(m.p90)}); ${pct(m.inRange)} last 15 to 25 minutes; ${num(report.rounds)} rounds on average.`,
    '',
    ...report.byPlayers.map((p) => `- ${p.players} players: ${p.matches} matches, ${num(p.minutes)} min`),
    '',
    '## Who wins',
    '',
    table('Hero', report.byHero),
    '',
    table('Style', report.byStyle),
    '',
    table('Level', report.byLevel),
    '',
    table('Seat', report.bySeat),
    '',
    '## Why',
    '',
    `- A leader after the split wins ${pct(w.splitLeaderWins)} of matches; a leader after round ${SIMULATION.earlyRound}, ${pct(w.earlyLeaderWins)}.`,
    `- The single leader changes ${num(w.leadChanges)} times a match.`,
    `- ${num(w.capturesPerMatch)} captures a match; ${pct(w.greatWarCaptureShare)} of them in the Great War.`,
    `- The winner lost their capital in ${pct(w.winnerLostCapital)} of matches; ${num(w.rebelsPerMatch)} players a match become rebels.`,
    `- ${pct(w.tieBreaks)} of matches end in a tie decided by a number question.`,
    '',
  ].join('\n');
}

// ---------------------------------------------------------------- helpers

function leaders(counts: Record<string, number>): string[] {
  const best = Math.max(...Object.values(counts));
  return Object.keys(counts).filter((id) => counts[id] === best);
}

function leadChanges(history: Record<string, number>[]): number {
  let changes = 0;
  let last: string | null = null;
  for (const counts of history) {
    const top = leaders(counts);
    const leader = top.length === 1 ? top[0]! : null;
    if (leader !== null && last !== null && leader !== last) changes++;
    if (leader !== null) last = leader;
  }
  return changes;
}

function mean(xs: number[]): number {
  return xs.length === 0 ? 0 : xs.reduce((a, b) => a + b, 0) / xs.length;
}

function quantile(sorted: number[], q: number): number {
  if (sorted.length === 0) return 0;
  return sorted[Math.min(sorted.length - 1, Math.floor(q * sorted.length))]!;
}

function share<T>(list: T[], pred: (x: T) => boolean): number {
  return list.length === 0 ? 0 : list.filter(pred).length / list.length;
}
