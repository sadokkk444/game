// Bot levels (stage 5, #97): easy, normal and hard.
import { describe, expect, it } from 'vitest';
import {
  BOT, BOT_LEVELS, botAnswer, botOrders, buildReport, checkOrders, createRng, runMatch, simulate,
} from '../src/index.ts';
import type { BotLevel, HeroId, Order, Question } from '../src/index.ts';
import cooking from '../../../data/questions/cooking.json';
import culture from '../../../data/questions/culture.json';
import geography from '../../../data/questions/geography.json';
import history from '../../../data/questions/history.json';
import science from '../../../data/questions/science.json';
import sport from '../../../data/questions/sport.json';
import { choiceQuestion, governorates, map, u, warState } from './helpers.ts';

const questions = [cooking, culture, geography, history, science, sport].flat() as unknown as Question[];
const moves = (orders: Order[]) => orders.filter((o) => o.type === 'move');
const recruits = (orders: Order[]) => orders.filter((o) => o.type === 'recruit');

describe('bot levels answer questions', () => {
  it('harder levels are right more often: about 60%, 70% and 80%', () => {
    for (const level of BOT_LEVELS) {
      const rng = createRng(`acc-${level}`);
      let right = 0;
      for (let i = 0; i < 2000; i++) if (botAnswer(choiceQuestion('q', 2), 10_000, rng, level).value === 2) right++;
      expect(right / 2000).toBeCloseTo(BOT[level].accuracy, 1);
    }
  });

  it('harder levels answer sooner, always within their window', () => {
    const latest: Record<BotLevel, number> = { easy: 0, normal: 0, hard: 0 };
    for (const level of BOT_LEVELS) {
      const rng = createRng(`speed-${level}`);
      for (let i = 0; i < 500; i++) {
        const { delayMs } = botAnswer(choiceQuestion(), 10_000, rng, level);
        expect(delayMs).toBeGreaterThanOrEqual(BOT[level].minAnswerMs);
        expect(delayMs).toBeLessThanOrEqual(10_000 * BOT[level].maxAnswerShare);
        latest[level] = Math.max(latest[level], delayMs);
      }
    }
    expect(latest.hard).toBeLessThan(latest.normal);
    expect(latest.normal).toBeLessThan(latest.easy);
  });
});

describe('bot levels plan their orders', () => {
  // Two armies of 'a' next to b's Highmeadow; every other neighbour is far too strong to attack.
  const joinable = () => warState({
    northharbour: ['a', u(4)], icewall: ['a', u(4)], highmeadow: ['b', u(4)],
    riverford: ['c', u(10)], gullcliff: ['c', u(10)], ironcrag: ['c', u(10)],
  });

  it('every level gives only orders the engine allows', () => {
    for (const level of BOT_LEVELS) {
      for (let seed = 0; seed < 20; seed++) {
        const s = warState({ northharbour: ['a', u(6)], riverford: ['b', u(1)], highmeadow: ['a', u(3)], 'icewall': ['b', u(4)] });
        const orders = botOrders(s, 'a', map, createRng(`ok${seed}`), level);
        expect(checkOrders(s, map, 'a', orders).every((e) => e === null)).toBe(true);
      }
    }
  });

  it('normal and hard join two armies against a target neither could take alone; easy does not', () => {
    const sent = (level: BotLevel) => moves(botOrders(joinable(), 'a', map, createRng('join'), level));
    expect(sent('easy')).toEqual([]);
    for (const level of ['normal', 'hard'] as const) {
      const list = sent(level);
      expect(list.map((o) => o.type === 'move' && o.path).sort()).toEqual([['icewall', 'highmeadow'], ['northharbour', 'highmeadow']]);
    }
  });

  it('a joined attack sends 10 units at most', () => {
    // 6 + 6 units could go, against about 8 or 9 that 'a' sees in Highmeadow (a large army): 10 go.
    const s = warState({
      northharbour: ['a', u(6)], icewall: ['a', u(6)], highmeadow: ['b', u(10)],
      riverford: ['c', u(10)], gullcliff: ['c', u(10)], ironcrag: ['c', u(10)],
    });
    const list = moves(botOrders(s, 'a', map, createRng('cap'), 'hard', 'aggressive'));
    const toHighmeadow = list.filter((o) => o.type === 'move' && o.path[1] === 'highmeadow');
    expect(toHighmeadow).toHaveLength(2);
    expect(toHighmeadow.reduce((n, o) => n + (o.type === 'move' ? o.units.infantry + o.units.archer + o.units.cavalry : 0), 0)).toBe(10);
  });

  it('normal and hard recruit the unit that beats the armies they can see next door; easy recruits infantry', () => {
    // 'a' sees b's archers in Riverford through its watchtower: cavalry beats archers.
    const s = warState({ northharbour: ['a', u(2)], riverford: ['b', u(0, 6)], highmeadow: ['a', u(2)], 'icewall': ['a', u(2)] });
    s.governorates['northharbour']!.watchtower = true;
    s.players.find((p) => p.id === 'a')!.attack = 30;
    const unitAt = (level: BotLevel) => recruits(botOrders(s, 'a', map, createRng('ctr'), level)).find((o) => o.type === 'recruit' && o.at === 'northharbour');
    expect(unitAt('easy')).toMatchObject({ unit: 'infantry' });
    expect(unitAt('normal')).toMatchObject({ unit: 'cavalry' });
    expect(unitAt('hard')).toMatchObject({ unit: 'cavalry' });
  });

  it('an army it cannot see counts as infantry, so it recruits archers against it', () => {
    const s = warState({ northharbour: ['a', u(2)], riverford: ['b', u(0, 6)], highmeadow: ['a', u(2)], 'icewall': ['a', u(2)] });
    s.players.find((p) => p.id === 'a')!.attack = 30;
    expect(recruits(botOrders(s, 'a', map, createRng('ctr'), 'hard')).find((o) => o.type === 'recruit' && o.at === 'northharbour'))
      .toMatchObject({ unit: 'archer' });
  });

  it('falls back to infantry when it cannot pay for the better unit', () => {
    const s = warState({ northharbour: ['a', u(2)], riverford: ['b', u(1)] });
    s.players.find((p) => p.id === 'a')!.attack = 3;       // 1 for upkeep, 2 to spend: not 3 archers, but 2 infantry
    const list = recruits(botOrders(s, 'a', map, createRng('cheap'), 'hard'));
    expect(list.length).toBeGreaterThan(0);
    expect(list.every((o) => o.type === 'recruit' && o.unit === 'infantry')).toBe(true);
  });

  it('hard builds depots in its safest governorates while the war is long, but not near the end', () => {
    const s = warState({ northharbour: ['a', u(2)], riverford: ['a', u(2)], highmeadow: ['a', u(2)], 'icewall': ['a', u(2)] });
    s.players.find((p) => p.id === 'a')!.defence = 20;
    const depots = (orders: Order[]) => orders.filter((o) => o.type === 'build' && o.building === 'depot');
    expect(depots(botOrders(s, 'a', map, createRng('dep'), 'hard'))).toContainEqual({ type: 'build', at: 'northharbour', building: 'depot' });
    expect(depots(botOrders(s, 'a', map, createRng('dep'), 'normal'))).toEqual([]);
    s.phaseEndsAt = s.warEndsAt! - 60_000;                 // one minute of war left
    expect(depots(botOrders(s, 'a', map, createRng('dep'), 'hard'))).toEqual([]);
  });

  it('hard accepts pacts, except from the leader or from a player it attacks', () => {
    const offers = (s: ReturnType<typeof warState>, from: string[]) => {
      s.pactOffers = from.map((f) => ({ from: f, to: 'a', round: 0 }));
      return botOrders(s, 'a', map, createRng('pact'), 'hard').filter((o) => o.type === 'pact-accept').map((o) => o.type === 'pact-accept' && o.from);
    };
    // 'c' leads (it holds every governorate not listed) and 'b' is far away: only b's offer is taken.
    const quiet = warState({ northharbour: ['a', u(2)], dustgate: ['b', u(2)] });
    expect(offers(quiet, ['b', 'c'])).toEqual(['b']);
    // 'a' attacks b's weak Riverford this round, so it turns b down.
    const war = warState({ northharbour: ['a', u(8)], riverford: ['b', u(1)], dustgate: ['b', u(2)] });
    expect(offers(war, ['b'])).toEqual([]);
  });

  it('hard prefers an enemy capital to a richer land', () => {
    // Riverford (plains, value 3) and Icewall (snow, value 1) have 1 unit each; Icewall is b's capital.
    // Easy takes the first one it finds, Riverford; hard takes the capital.
    const s = warState({
      northharbour: ['a', u(10)], dustgate: ['c', u(2)], riverford: ['c', u(1)], 'icewall': ['b', u(1)], highmeadow: ['a', u(2)],
    });
    const target = (level: BotLevel) => moves(botOrders(s, 'a', map, createRng('cap'), level, 'aggressive'))
      .find((o) => o.type === 'move' && o.path[0] === 'northharbour');
    expect(target('easy')).toMatchObject({ path: ['northharbour', 'riverford'] });
    expect(target('hard')).toMatchObject({ path: ['northharbour', 'icewall'] });
  });
});

describe('bots never see hidden forts', () => {
  // 'a' (Tivor) attacks b's Riverford, Northharbour's only enemy neighbour, which has a fort. Tivor's spell is for attacks on forts.
  const tivorSpell = (watchtower: boolean) => {
    const s = warState({ northharbour: ['a', u(8)], 'icewall': ['a', u(2)], highmeadow: ['a', u(2)], dustgate: ['b', u(2)], riverford: ['b', u(1)] });
    s.players.find((p) => p.id === 'a')!.hero = 'tivor';
    s.governorates['riverford']!.fort = 1;
    s.governorates['northharbour']!.watchtower = watchtower;
    return botOrders(s, 'a', map, createRng('tivor'), 'hard').some((o) => o.type === 'spell');
  };

  it('Tivor casts his spell on a fort it can see', () => {
    expect(tivorSpell(true)).toBe(true);
  });

  it('but not on a hidden one', () => {
    expect(tivorSpell(false)).toBe(false);
  });
});

describe('bot levels in full matches', () => {
  it('every level finishes matches of 2 to 6 bots', () => {
    const heroes: HeroId[] = ['veyra', 'korrik', 'draxen', 'brakka', 'tivor', 'mirell'];
    for (const level of ['normal', 'hard'] as const) {
      for (let n = 2; n <= 6; n++) {
        const run = runMatch({ seed: `lv-${level}-${n}`, heroes: heroes.slice(0, n), level, governorates, questions });
        expect(run.state.phase).toBe('finished');
        expect(run.ranking).toHaveLength(n);
      }
    }
  });

  it('the runner gives each bot its own level', () => {
    const setup = { seed: 'mixed', heroes: ['veyra', 'korrik', 'draxen'] as HeroId[], governorates, questions };
    const mixed = runMatch({ ...setup, levels: ['hard', 'easy', 'easy'] });
    expect(mixed.state.phase).toBe('finished');
    expect(mixed.ranking).not.toEqual(runMatch(setup).ranking);
  });

  it('the simulator draws a level per seat and reports by level: hard wins most, easy least', () => {
    const report = buildReport(simulate({ matches: 60, seed: 'levels', governorates, questions, levels: [...BOT_LEVELS] }));
    const rate = (level: BotLevel) => report.byLevel.find((g) => g.key === level)!.winRate;
    expect(report.byLevel.map((g) => g.key).sort()).toEqual(['easy', 'hard', 'normal']);
    expect(rate('hard')).toBeGreaterThan(rate('normal'));
    expect(rate('normal')).toBeGreaterThan(rate('easy'));
  });

  it('without levels every bot is easy', () => {
    const report = buildReport(simulate({ matches: 4, seed: 'plain', governorates, questions }));
    expect(report.byLevel.map((g) => g.key)).toEqual(['easy']);
  });
});
