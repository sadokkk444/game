import { describe, expect, it } from 'vitest';
import {
  RuleError, TIMING, autoPick, beginRoundQuestion, beginSplitQuestion, createMatch, endRoundQuestion,
  endSplitQuestion, isCorrect, isGreatWar, ownedBy, pickGovernorate, pickableGovernorates, questionMs, rankAnswers, startWar,
} from '../src/index.ts';
import type { Answer, MatchState } from '../src/index.ts';
import { T0, choiceQuestion, governorates, map, newMatch, numberQuestion, trueFalseQuestion, u } from './helpers.ts';

const answer = (playerId: string, value: number, receivedAt: number, questionId = 'q1'): Answer =>
  ({ playerId, questionId, value, receivedAt });

describe('creating a match', () => {
  it('starts in the split with every governorate neutral and 2 infantry', () => {
    const s = newMatch();
    expect(s.phase).toBe('split');
    expect(Object.keys(s.governorates)).toHaveLength(30);
    for (const gov of Object.values(s.governorates)) {
      expect(gov.owner).toBeNull();
      expect(gov.units).toEqual(u(2));
    }
  });

  it('gives each player 10 attack and 10 defence', () => {
    for (const p of newMatch().players) {
      expect([p.attack, p.defence]).toEqual([10, 10]);
      expect(p.rebel).toBe(false);
    }
  });

  it('needs 2 to 6 players with different ids', () => {
    expect(() => newMatch(['a'])).toThrow(RuleError);
    expect(() => newMatch(['a', 'b', 'c', 'd', 'e', 'f', 'g'])).toThrow(RuleError);
    expect(() => createMatch({
      matchId: 'm', mode: 'solo', governorates, seedSecret: 's', now: T0,
      players: [{ id: 'a', name: 'A', hero: 'veyra' }, { id: 'a', name: 'A2', hero: 'korrik' }],
    })).toThrow(RuleError);
  });
});

describe('ranking answers', () => {
  it('multiple choice: correct answers only, fastest first', () => {
    const q = choiceQuestion('q1', 2);
    expect(rankAnswers(q, [answer('a', 2, 300), answer('b', 1, 100), answer('c', 2, 200)])).toEqual(['c', 'a']);
  });

  it('number: closest first, then fastest', () => {
    const q = numberQuestion('q1', 1956);
    expect(rankAnswers(q, [answer('a', 1950, 100), answer('b', 1960, 300), answer('c', 1952, 200), answer('d', 1960, 50)]))
      .toEqual(['d', 'c', 'b', 'a']);   // b, c and d are all 4 away: fastest first
  });

  it('only a player\'s first answer counts', () => {
    const q = choiceQuestion('q1', 2);
    expect(rankAnswers(q, [answer('a', 1, 100), answer('a', 2, 150), answer('b', 2, 200)])).toEqual(['b']);
  });

  it('ignores answers to another question', () => {
    expect(rankAnswers(choiceQuestion('q1', 2), [answer('a', 2, 100, 'other')])).toEqual([]);
  });
});

describe('heroes', () => {
  it('two players cannot pick the same hero', () => {
    expect(() => createMatch({
      matchId: 'm', mode: 'solo', governorates, seedSecret: 's', now: T0,
      players: [{ id: 'a', name: 'A', hero: 'veyra' }, { id: 'b', name: 'B', hero: 'veyra' }],
    })).toThrow(RuleError);
  });
});

describe('the split', () => {
  const q = choiceQuestion('q1', 2);

  it('the winner picks first, the runner-up next', () => {
    let s = beginSplitQuestion(newMatch(), q, T0);
    expect(s.phaseEndsAt).toBe(T0 + TIMING.splitChoiceMs);
    s = endSplitQuestion(s, q, [answer('b', 2, 100), answer('a', 2, 200), answer('c', 0, 50)], T0);
    expect(s.split!.pickOrder).toEqual(['b', 'a']);
    s = pickGovernorate(s, 'b', 'northharbour', T0, map);
    s = pickGovernorate(s, 'a', 'amberbay', T0, map);
    expect(s.governorates['northharbour']!.owner).toBe('b');
    expect(s.governorates['amberbay']!.owner).toBe('a');
    expect(s.split!.questionIndex).toBe(1);
  });

  it('a number question gives 15 seconds', () => {
    expect(beginSplitQuestion(newMatch(), numberQuestion(), T0).phaseEndsAt).toBe(T0 + TIMING.splitNumberMs);
  });

  it('a true or false question gives 8 seconds, in the split and in the round', () => {
    const tf = trueFalseQuestion('t1', 1);
    expect(beginSplitQuestion(newMatch(), tf, T0).phaseEndsAt).toBe(T0 + 8_000);
    const s = newMatch();
    s.phase = 'round-end';
    expect(beginRoundQuestion(s, tf, T0).phaseEndsAt).toBe(T0 + 8_000);
    expect(questionMs(choiceQuestion(), 'round')).toBe(TIMING.questionMs);
  });

  it('true or false: the first correct answer wins the split, like a choice', () => {
    const tf = trueFalseQuestion('t1', 0);
    const s = endSplitQuestion(beginSplitQuestion(newMatch(), tf, T0), tf,
      [answer('a', 1, 50, 't1'), answer('b', 0, 300, 't1'), answer('c', 0, 100, 't1')], T0);
    expect(s.split!.pickOrder).toEqual(['c', 'b']);
    expect(isCorrect(tf, 0)).toBe(true);
    expect(isCorrect(tf, 1)).toBe(false);
  });

  it('after the first pick, a pick must touch the player\'s land', () => {
    let s = endSplitQuestion(beginSplitQuestion(newMatch(), q, T0), q, [answer('a', 2, 100)], T0);
    s = pickGovernorate(s, 'a', 'northharbour', T0, map);
    expect(() => pickGovernorate(s, 'a', 'amberbay', T0, map)).toThrow(RuleError);
    expect(pickableGovernorates(s, 'a', map).sort()).toEqual(['highmeadow', 'icewall', 'ironcrag', 'riverford']);   // northharbour's neighbours
    s = pickGovernorate(s, 'a', 'riverford', T0, map);
    expect(s.governorates['riverford']!.owner).toBe('a');
  });

  it('with no free neighbour, any free governorate can be picked', () => {
    const s = endSplitQuestion(beginSplitQuestion(newMatch(), q, T0), q, [answer('a', 2, 100)], T0);
    for (const id of ['ironcrag', 'icewall', 'highmeadow', 'riverford']) s.governorates[id]!.owner = 'b';   // all of northharbour's neighbours
    s.governorates['northharbour']!.owner = 'a';
    expect(pickableGovernorates(s, 'a', map)).toContain('amberbay');
  });

  it('with 2 players the winner takes both governorates', () => {
    const s = endSplitQuestion(beginSplitQuestion(newMatch(['a', 'b']), q, T0), q, [answer('a', 2, 100), answer('b', 2, 200)], T0);
    expect(s.split!.pickOrder).toEqual(['a', 'a']);
  });

  it('with only one correct answer the winner takes both', () => {
    const s = endSplitQuestion(beginSplitQuestion(newMatch(), q, T0), q, [answer('c', 2, 100), answer('a', 0, 50)], T0);
    expect(s.split!.pickOrder).toEqual(['c', 'c']);
  });

  it('if nobody is right, nobody picks and the same turn gets a new question', () => {
    const s = endSplitQuestion(beginSplitQuestion(newMatch(), q, T0), q, [answer('a', 0, 100)], T0);
    expect(s.split).toEqual({ questionIndex: 0, pickOrder: [] });
  });

  it('refuses a pick out of turn or of a taken governorate', () => {
    let s = endSplitQuestion(beginSplitQuestion(newMatch(), q, T0), q, [answer('a', 2, 100), answer('b', 2, 200)], T0);
    expect(() => pickGovernorate(s, 'b', 'northharbour', T0, map)).toThrow(RuleError);
    s = pickGovernorate(s, 'a', 'northharbour', T0, map);
    expect(() => pickGovernorate(s, 'b', 'northharbour', T0, map)).toThrow(RuleError);
  });

  it('auto-picks the first free governorate when the player owns none yet', () => {
    let s = endSplitQuestion(beginSplitQuestion(newMatch(), q, T0), q, [answer('a', 2, 100), answer('b', 2, 200)], T0);
    s = autoPick(s, T0, map);
    expect(s.governorates[governorates[0]!.id]!.owner).toBe('a');
  });

  it('auto-picks a free governorate next to the player\'s own land', () => {
    let s = newMatch();
    s.governorates['amberbay']!.owner = 'a';
    s = endSplitQuestion(beginSplitQuestion(s, q, T0), q, [answer('a', 2, 100), answer('b', 2, 200)], T0);
    s = autoPick(s, T0, map);
    const picked = Object.keys(s.governorates).find((id) => id !== 'amberbay' && s.governorates[id]!.owner === 'a')!;
    expect(map['amberbay']!.neighbours).toContain(picked);
    expect(picked).toBe(Object.keys(s.governorates).find((id) => map['amberbay']!.neighbours.includes(id)));
  });

  it('after 12 questions 24 lands are taken, the other 6 stay neutral, and the capital choice starts', () => {
    let s: MatchState = newMatch();
    for (let i = 0; i < 12; i++) {
      const qi = choiceQuestion(`q${i}`, 2);
      s = beginSplitQuestion(s, qi, T0);
      s = endSplitQuestion(s, qi, [answer('a', 2, 100, qi.id), answer(i % 2 ? 'b' : 'c', 2, 200, qi.id)], T0);
      s = autoPick(autoPick(s, T0, map), T0, map);
    }
    expect(Object.values(s.governorates).filter((g) => g.owner !== null)).toHaveLength(24);
    expect(Object.values(s.governorates).filter((g) => g.owner === null)).toHaveLength(6);
    expect(s.phase).toBe('capital');
    expect(s.phaseEndsAt).toBe(T0 + TIMING.capitalMs);
    expect(s.split).toBeUndefined();
  });
});

describe('capitals and the start of the war', () => {
  function afterSplit(): MatchState {
    const s = newMatch();
    const ids = Object.keys(s.governorates);
    ids.forEach((id, i) => { s.governorates[id]!.owner = i < 12 ? 'a' : 'b'; });
    s.phase = 'capital';
    delete s.split;
    return s;
  }

  it('reveals the capitals with a free level-1 fort and starts the 20-minute war', () => {
    const s = startWar(afterSplit(), { a: 'shadowcrest', b: 'northharbour' }, choiceQuestion(), T0, map);
    const a = s.players.find((p) => p.id === 'a')!;
    expect(ownedBy(s, 'a')).toContain(a.capital);
    if (ownedBy(s, 'a').includes('shadowcrest')) expect(a.capital).toBe('shadowcrest');
    expect(s.governorates[a.capital!]!.fort).toBe(1);
    expect(a.heroAt).toBe(a.capital);
    expect(s.warEndsAt).toBe(T0 + TIMING.warMs);
    expect(s.round).toBe(1);
    expect(s.phase).toBe('question');
    expect(s.phaseEndsAt).toBe(T0 + TIMING.questionMs);
  });

  it('a missing or invalid choice falls back to the governorate with the most own neighbours', () => {
    const before = newMatch();
    for (const id of Object.keys(before.governorates)) before.governorates[id]!.owner = 'b';
    for (const id of ['northharbour', 'riverford', 'highmeadow', 'wheatmoor']) before.governorates[id]!.owner = 'a';
    before.phase = 'capital';
    delete before.split;
    const s = startWar(before, { a: 'amberbay' }, choiceQuestion(), T0, map);
    expect(s.players.find((p) => p.id === 'a')!.capital).toBe('highmeadow');   // 3 own neighbours, like riverford; first in map order
  });

  it('a player who won no governorate starts as a rebel', () => {
    const s = startWar(afterSplit(), {}, choiceQuestion(), T0, map);
    expect(s.players.find((p) => p.id === 'c')!.rebel).toBe(true);
  });

  it('in team mode each team has one capital', () => {
    const base = createMatch({
      matchId: 'm', mode: 'teams', governorates, seedSecret: 's', now: T0,
      players: [{ id: 'a', name: 'A', hero: 'veyra', team: 't1' }, { id: 'b', name: 'B', hero: 'korrik', team: 't1' },
                { id: 'c', name: 'C', hero: 'brakka', team: 't2' }, { id: 'd', name: 'D', hero: 'tivor', team: 't2' }],
      teams: [{ id: 't1', name: 'T1', members: ['a', 'b'] }, { id: 't2', name: 'T2', members: ['c', 'd'] }],
    });
    Object.keys(base.governorates).forEach((id, i) => { base.governorates[id]!.owner = ['a', 'b', 'c', 'd'][i % 4]!; });
    base.phase = 'capital';
    delete base.split;
    const bGov = ownedBy(base, 'b')[0]!;
    const s = startWar(base, { b: bGov }, choiceQuestion(), T0, map);
    expect(s.teams![0]!.capital).toBe(bGov);
    expect(s.governorates[bGov]!.fort).toBe(1);
    expect(s.players.find((p) => p.id === 'a')!.heroAt).toBe(bGov);
  });
});

describe('the round question', () => {
  function inQuestion(): MatchState {
    const s = newMatch();
    s.phase = 'round-end';
    return beginRoundQuestion(s, choiceQuestion('q1', 2), T0);
  }

  it('starts a new round with a 15-second question', () => {
    const s = inQuestion();
    expect(s.round).toBe(1);
    expect(s.phase).toBe('question');
    expect(s.currentQuestionId).toBe('q1');
  });

  it('gives +2 for a correct answer into the chosen resource, with no bonus for the fastest', () => {
    const before = inQuestion();
    before.players.find((p) => p.id === 'b')!.bonusTo = 'defence';
    const s = endRoundQuestion(before, choiceQuestion('q1', 2),
      [answer('a', 2, 300), answer('b', 2, 100), answer('c', 1, 50)], T0);
    const [a, b, c] = s.players;
    expect([a!.attack, a!.defence]).toEqual([12, 10]);
    expect([b!.attack, b!.defence]).toEqual([10, 12]);
    expect([c!.attack, c!.defence]).toEqual([10, 10]);
  });

  it('a number answer within the margin is correct', () => {
    const s = newMatch();
    s.phase = 'round-end';
    const q = numberQuestion('n1', 1956, 2);
    const r = endRoundQuestion(beginRoundQuestion(s, q, T0), q,
      [answer('a', 1958, 100, 'n1'), answer('b', 1959, 50, 'n1')], T0);
    expect(r.players[0]!.attack).toBe(12);
    expect(r.players[1]!.attack).toBe(10);
  });

  it('then planning starts for 40 seconds', () => {
    const s = endRoundQuestion(inQuestion(), choiceQuestion('q1', 2), [], T0 + 15_000);
    expect(s.phase).toBe('planning');
    expect(s.phaseEndsAt).toBe(T0 + 15_000 + TIMING.planningMs);
  });

  it('cannot start a round in the middle of another', () => {
    expect(() => beginRoundQuestion(inQuestion(), choiceQuestion(), T0)).toThrow(RuleError);
  });
});

describe('the Great War', () => {
  it('is the last 3 minutes of the war', () => {
    const s = newMatch();
    s.warEndsAt = T0 + TIMING.warMs;
    expect(isGreatWar(s, T0)).toBe(false);
    expect(isGreatWar(s, s.warEndsAt - TIMING.greatWarMs - 1)).toBe(false);
    expect(isGreatWar(s, s.warEndsAt - TIMING.greatWarMs)).toBe(true);
    expect(isGreatWar(s, s.warEndsAt)).toBe(false);
  });
});
