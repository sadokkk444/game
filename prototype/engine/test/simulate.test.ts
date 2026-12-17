import { describe, expect, it } from 'vitest';
import { HEROES, botOrders, buildReport, createRng, flagsFor, formatReport, runMatch, shuffled, simulate } from '../src/index.ts';
import type { HeroId, MatchSummary, Question, SeatSummary } from '../src/index.ts';
import cooking from '../../../data/questions/cooking.json';
import culture from '../../../data/questions/culture.json';
import geography from '../../../data/questions/geography.json';
import history from '../../../data/questions/history.json';
import science from '../../../data/questions/science.json';
import sport from '../../../data/questions/sport.json';
import { governorates, map, u, warState } from './helpers.ts';

const questions = [cooking, culture, geography, history, science, sport].flat() as unknown as Question[];

function seat(id: string, hero: HeroId, extra: Partial<SeatSummary> = {}): SeatSummary {
  return {
    id, seat: Number(id.slice(1)), hero, style: 'balanced', level: 'easy', afterSplit: 6, final: 6, captures: 10, spells: 1,
    lostCapital: false, becameRebel: false, ...extra,
  };
}

function match(winner: string, players: SeatSummary[], extra: Partial<MatchSummary> = {}): MatchSummary {
  return {
    seed: 'x', players: players.length, minutes: 23, rounds: 18, winner, tieBreak: false, seats: players,
    splitLeaders: [winner], earlyLeaders: [winner], leadChanges: 2, captures: 40, greatWarCaptures: 8, ...extra,
  };
}

describe('bot styles', () => {
  it('aggressive bots leave nobody home; balanced ones leave 1', () => {
    const s = warState({ northharbour: ['a', u(8)], riverford: ['b', u(1)], 'icewall': ['a', u(2)], highmeadow: ['a', u(2)] });
    const sent = (style: 'aggressive' | 'balanced') =>
      botOrders(s, 'a', map, createRng('st'), 'easy', style).find((o) => o.type === 'move' && o.path[0] === 'northharbour');
    expect(sent('aggressive')).toMatchObject({ units: u(8) });
    expect(sent('balanced')).toMatchObject({ units: u(7) });
  });

  it('defensive bots send their round bonus to defence', () => {
    const s = warState({ northharbour: ['a', u(2)] });
    expect(botOrders(s, 'a', map, createRng('d'), 'easy', 'defensive')).toContainEqual({ type: 'bonus', to: 'defence' });
  });
});

describe('the runner records the match for the report', () => {
  const run = runMatch({ seed: 'rec', heroes: ['veyra', 'korrik', 'tivor'], styles: ['aggressive', 'balanced', 'defensive'], governorates, questions });

  it('one history entry and one event list per round', () => {
    expect(run.history).toHaveLength(run.rounds);
    expect(run.eventsByRound).toHaveLength(run.rounds);
    expect(run.eventsByRound.flat()).toEqual(run.events);
  });

  it('the split result and the Great War round', () => {
    const held = Object.values(run.afterSplit).reduce((a, b) => a + b, 0);
    expect(held).toBeGreaterThan(0);
    expect(held).toBeLessThanOrEqual(24);
    expect(run.greatWarFromRound).toBeGreaterThan(1);
    expect(run.greatWarFromRound).toBeLessThanOrEqual(run.rounds);
  });
});

describe('simulate', () => {
  const options = { matches: 10, seed: 't', governorates, questions, players: [2, 4, 6] };
  const sums = simulate(options);

  it('cycles the player counts, with different heroes in every match', () => {
    expect(sums.map((s) => s.players)).toEqual([2, 4, 6, 2, 4, 6, 2, 4, 6, 2]);
    for (const s of sums) expect(new Set(s.seats.map((x) => x.hero)).size).toBe(s.players);
    expect(sums.every((s) => s.seats.every((x) => HEROES.includes(x.hero)))).toBe(true);
  });

  it('each summary is consistent with its match', () => {
    for (const s of sums) {
      expect(s.seats.map((x) => x.id)).toContain(s.winner);
      expect(s.greatWarCaptures).toBeLessThanOrEqual(s.captures);
      expect(s.seats.reduce((n, x) => n + x.captures, 0)).toBe(s.captures);
      expect(s.minutes).toBeGreaterThan(15);
    }
  });

  it('the same seed gives the same matches', () => {
    expect(simulate(options)).toEqual(sums);
  });
});

describe('the report', () => {
  const four = (winner: string, heroes: HeroId[] = ['veyra', 'korrik', 'draxen', 'brakka']) =>
    match(winner, heroes.map((h, i) => seat(`p${i + 1}`, h)));

  it('win rates and the fair share, by hero and by seat', () => {
    const r = buildReport([four('p1'), four('p1'), four('p2'), four('p3')]);
    expect(r.byHero.find((g) => g.key === 'veyra')).toMatchObject({ games: 4, wins: 2, winRate: 0.5, fairRate: 0.25 });
    expect(r.bySeat.map((g) => g.key)).toEqual(['1', '2', '3', '4']);
    expect(r.bySeat[3]).toMatchObject({ wins: 0, winRate: 0 });
  });

  it('the fair share follows the number of players', () => {
    const two = match('p1', [seat('p1', 'veyra'), seat('p2', 'korrik')]);
    const r = buildReport([two, four('p2')]);
    expect(r.byHero.find((g) => g.key === 'veyra')!.fairRate).toBeCloseTo((1 / 2 + 1 / 4) / 2);
  });

  it('flags a hero above 60%', () => {
    const r = buildReport([four('p1'), four('p1'), four('p1'), four('p2')]);
    expect(r.flags).toContain('Hero veyra wins 75% of its matches (limit 60%).');
  });

  it('flags matches outside 15 to 25 minutes', () => {
    const r = buildReport([four('p1'), { ...four('p2'), minutes: 30 }, four('p3'), four('p4')]);
    expect(r.minutes.inRange).toBe(0.75);
    expect(flagsFor(r)).toContain('Only 75% of matches last 15 to 25 minutes.');
  });

  it('the why: split and early leaders, tie-breaks and Great War captures', () => {
    const r = buildReport([
      four('p1'),
      { ...four('p2'), splitLeaders: ['p1'], earlyLeaders: ['p2'], tieBreak: true, captures: 40, greatWarCaptures: 0 },
    ]);
    expect(r.why).toMatchObject({ splitLeaderWins: 0.5, earlyLeaderWins: 1, tieBreaks: 0.5, greatWarCaptureShare: 0.1 });
  });

  it('reads as Markdown with every table', () => {
    const text = formatReport(buildReport(simulate({ matches: 4, seed: 'f', governorates, questions })));
    for (const part of ['## Flags', '## Match length', '| Hero |', '| Style |', '| Seat |', '## Why']) expect(text).toContain(part);
  });
});

describe('the same seed gives the same numbers on every computer', () => {
  // Golden values, on the fantasy map since #106. If this test fails after a rule, bot or map change, regenerate them on purpose.
  // If it fails on another computer or Node version with no change, something draws random
  // numbers in an engine-dependent way (for example `sort(() => rng() - 0.5)`): see #63.
  it('one fixed match', () => {
    const r = runMatch({
      seed: 'golden', heroes: ['veyra', 'korrik', 'draxen', 'brakka'], styles: ['aggressive', 'balanced', 'defensive', 'balanced'],
      governorates, questions,
    });
    expect(r.winner).toBe('bot1');
    expect(r.gameMs).toBe(1_388_700);
    expect(r.events.filter((e) => e.type === 'captured')).toHaveLength(64);
    expect(r.ranking.map((s) => [s.player, s.governorates, s.controlPoints])).toEqual([
      ['bot1', 17, 315], ['bot2', 6, 113], ['bot4', 5, 136], ['bot3', 1, 37],
    ]);
  });

  it('20 simulated matches', () => {
    const r = buildReport(simulate({ matches: 20, seed: 'golden', governorates, questions }));
    expect(r.byHero.map((g) => [g.key, g.wins])).toEqual([
      ['mirell', 8], ['draxen', 5], ['korrik', 2], ['veyra', 2], ['brakka', 2], ['tivor', 1],
    ]);
  });
});

describe('shuffled', () => {
  it('keeps every item, leaves the list alone, and draws length - 1 numbers', () => {
    let draws = 0;
    const base = createRng('sh');
    const rng = () => { draws++; return base(); };
    const list = ['a', 'b', 'c', 'd', 'e'];
    const out = shuffled(list, rng);
    expect([...out].sort()).toEqual(list);
    expect(list).toEqual(['a', 'b', 'c', 'd', 'e']);
    expect(draws).toBe(4);
  });
});
