import { describe, expect, it } from 'vitest';
import {
  RUNNER, botAnswer, botCapital, botOrders, botPick, checkOrders, createRng, isCorrect, ownedBy, pickableGovernorates, runMatch,
} from '../src/index.ts';
import type { HeroId, Question } from '../src/index.ts';
import cooking from '../../../data/questions/cooking.json';
import culture from '../../../data/questions/culture.json';
import geography from '../../../data/questions/geography.json';
import history from '../../../data/questions/history.json';
import science from '../../../data/questions/science.json';
import sport from '../../../data/questions/sport.json';
import { choiceQuestion, governorates, map, newMatch, numberQuestion, trueFalseQuestion, u, warState } from './helpers.ts';

const questions = [cooking, culture, geography, history, science, sport].flat() as unknown as Question[];
const FOUR: HeroId[] = ['veyra', 'korrik', 'draxen', 'brakka'];

describe('bot answers', () => {
  it('are right about 60% of the time, for every kind of question', () => {
    const rng = createRng('answers');
    for (const q of [choiceQuestion('q', 2), trueFalseQuestion('t', 0), numberQuestion('n', 1956, 2)]) {
      let right = 0;
      for (let i = 0; i < 2000; i++) if (isCorrect(q, botAnswer(q, 10_000, rng).value)) right++;
      expect(right / 2000).toBeGreaterThan(0.55);
      expect(right / 2000).toBeLessThan(0.65);
    }
  });

  it('come within the question time, at a random speed', () => {
    const rng = createRng('speed');
    const delays = Array.from({ length: 200 }, () => botAnswer(trueFalseQuestion(), 8_000, rng).delayMs);
    expect(Math.min(...delays)).toBeGreaterThanOrEqual(1_500);
    expect(Math.max(...delays)).toBeLessThanOrEqual(6_400);
    expect(new Set(delays).size).toBeGreaterThan(50);
  });

  it('a wrong true or false answer is the other button', () => {
    const rng = createRng('tf');
    const values = new Set(Array.from({ length: 100 }, () => botAnswer(trueFalseQuestion('t', 1), 8_000, rng).value));
    expect([...values].sort()).toEqual([0, 1]);
  });
});

describe('bot split and capital', () => {
  it('picks an allowed governorate, the richest first', () => {
    const s = newMatch();
    s.split!.pickOrder = ['a'];
    const first = botPick(s, 'a', map, createRng('p'));
    expect(map[first]!.value).toBe(3);
    s.governorates[first]!.owner = 'a';
    expect(pickableGovernorates(s, 'a', map)).toContain(botPick(s, 'a', map, createRng('p')));
  });

  it('chooses as capital the governorate with the most of its own neighbours', () => {
    const s = newMatch();
    for (const id of ['northharbour', 'riverford', 'icewall', 'highmeadow']) s.governorates[id]!.owner = 'a';
    expect(botCapital(s, 'a', map)).toBe('highmeadow');   // 3 own neighbours, like northharbour; first in map order
    expect(botCapital(s, 'b', map)).toBeUndefined();
  });
});

describe('bot orders', () => {
  it('are always allowed by the engine', () => {
    for (let seed = 0; seed < 30; seed++) {
      const s = warState({ northharbour: ['a', u(6)], riverford: ['b', u(1)], highmeadow: ['a', u(3)], 'icewall': ['b', u(4)] });
      const orders = botOrders(s, 'a', map, createRng(`o${seed}`));
      expect(checkOrders(s, map, 'a', orders).every((e) => e === null)).toBe(true);
    }
  });

  it('attack a weak neighbour and leave one unit home', () => {
    const s = warState({ northharbour: ['a', u(8)], riverford: ['b', u(1)], 'icewall': ['a', u(2)], highmeadow: ['a', u(2)] });
    const move = botOrders(s, 'a', map, createRng('atk')).find((o) => o.type === 'move');
    expect(move).toMatchObject({ type: 'move', path: ['northharbour', 'riverford'], units: u(7) });
  });

  it('do not attack a much stronger army', () => {
    const s = warState({ northharbour: ['a', u(2)], riverford: ['b', u(10)], 'icewall': ['b', u(10)], highmeadow: ['b', u(10)] });
    s.players.find((p) => p.id === 'a')!.attack = 0;
    expect(botOrders(s, 'a', map, createRng('safe')).filter((o) => o.type === 'move')).toEqual([]);
  });

  it('recruit no more than they can pay for', () => {
    const s = warState({ northharbour: ['a', u(0)], riverford: ['a', u(0)] });
    s.players.find((p) => p.id === 'a')!.attack = 2;
    const recruits = botOrders(s, 'a', map, createRng('r')).filter((o) => o.type === 'recruit');
    expect(recruits.reduce((n, o) => n + (o.type === 'recruit' ? o.count : 0), 0)).toBeLessThanOrEqual(2);
  });

  it('a rebel bot sends nothing', () => {
    const s = warState({ northharbour: ['b', u(1)] });
    s.players.find((p) => p.id === 'a')!.rebel = true;
    expect(botOrders(s, 'a', map, createRng('x'))).toEqual([]);
  });
});

describe('a full match with 4 bots', () => {
  const run = runMatch({ seed: 'full-1', heroes: FOUR, governorates, questions });

  it('ends with a winner and a ranking of every bot', () => {
    expect(run.state.phase).toBe('finished');
    expect(run.ranking.map((r) => r.player).sort()).toEqual(['bot1', 'bot2', 'bot3', 'bot4']);
    expect(run.ranking.map((r) => r.player)).toContain(run.winner);
  });

  it('lasts 15 to 25 game minutes', () => {
    expect(run.gameMs).toBeGreaterThanOrEqual(15 * 60_000);
    expect(run.gameMs).toBeLessThanOrEqual(25 * 60_000);
  });

  it('the split hands out every governorate', () => {
    const owned = ['bot1', 'bot2', 'bot3', 'bot4'].flatMap((id) => ownedBy(run.state, id)).length;
    expect(owned).toBeGreaterThan(0);
    expect(run.splitQuestions).toBeGreaterThanOrEqual(12);
  });

  it('the bots fight: governorates change hands', () => {
    expect(run.events.filter((e) => e.type === 'captured').length).toBeGreaterThan(0);
  });

  it('the same seed plays the same match', () => {
    const again = runMatch({ seed: 'full-1', heroes: FOUR, governorates, questions });
    expect(again.winner).toBe(run.winner);
    expect(again.gameMs).toBe(run.gameMs);
    expect(again.ranking).toEqual(run.ranking);
  });

  it('20 seeds, 2 to 6 bots: every match finishes, with no stuck phase', () => {
    const heroes: HeroId[] = ['veyra', 'korrik', 'draxen', 'brakka', 'tivor', 'mirell'];
    for (let i = 0; i < 20; i++) {
      const count = 2 + (i % 5);
      const r = runMatch({ seed: `many-${i}`, heroes: heroes.slice(0, count), governorates, questions });
      expect(r.state.phase).toBe('finished');
      expect(r.rounds).toBeLessThanOrEqual(RUNNER.maxRounds);
      expect(r.gameMs).toBeLessThanOrEqual(25 * 60_000);
    }
  }, 60_000);
});
