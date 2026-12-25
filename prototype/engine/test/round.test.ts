import { describe, expect, it } from 'vitest';
import { TIMING, checkMove, checkOrders, createRng, endRound, leaderOf, ownedBy, resolveRound, standings } from '../src/index.ts';
import type { MatchState, PlayerOrders } from '../src/index.ts';
import { T0, map, move, noLuck, ordersOf, u, warState } from './helpers.ts';

const resolve = (state: MatchState, orders: PlayerOrders[]) => resolveRound(state, orders, [], noLuck, map);
const player = (state: MatchState, id: string) => state.players.find((p) => p.id === id)!;

describe('a round with no orders', () => {
  it('keeps every army in place, defending', () => {
    const s = warState({ northharbour: ['a', u(5)], amberbay: ['b', u(3)] });
    const r = resolve(s, []);
    // Nothing moves; every owned governorate is dug in for next round (#66).
    const expected: MatchState['governorates'] = JSON.parse(JSON.stringify(s.governorates));
    for (const gov of Object.values(expected)) if (gov.owner !== null) gov.dugInRound = 2;
    expect(r.newState.governorates).toEqual(expected);
    expect(r.battles).toEqual([]);
    expect(r.events).toEqual([]);
  });

  it('moves to the resolution phase for about 20 seconds', () => {
    const s = warState({ northharbour: ['a', u(5)] });
    const r = resolve(s, []);
    expect(r.newState.phase).toBe('resolution');
    expect(r.newState.phaseEndsAt).toBe(s.phaseEndsAt + TIMING.resolutionMs);
    expect(r.round).toBe(1);
  });

  it('does not change the state it was given', () => {
    const s = warState({ northharbour: ['a', u(6)], amberbay: ['b', u(2)], riverford: ['b', u(2)] });
    const copy = JSON.parse(JSON.stringify(s));
    resolve(s, [ordersOf('a', [move(['northharbour', 'riverford'], u(6))])]);
    expect(s).toEqual(copy);
  });
});

describe('moving between own governorates', () => {
  it('moves the units', () => {
    const s = warState({ northharbour: ['a', u(5)], highmeadow: ['a', u(2)] });
    const g = resolve(s, [ordersOf('a', [move(['northharbour', 'highmeadow'], u(3))])]).newState.governorates;
    expect(g['northharbour']!.units).toEqual(u(2));
    expect(g['highmeadow']!.units).toEqual(u(5));
  });

  it('cancels a move that would bring more than 10 units', () => {
    const s = warState({ northharbour: ['a', u(5)], highmeadow: ['a', u(8)] });
    const g = resolve(s, [ordersOf('a', [move(['northharbour', 'highmeadow'], u(3))])]).newState.governorates;
    expect(g['northharbour']!.units).toEqual(u(5));
    expect(g['highmeadow']!.units).toEqual(u(8));
  });

  it('the hero moves with the army', () => {
    const s = warState({ northharbour: ['a', u(5)], highmeadow: ['a', u(2)] });
    const r = resolve(s, [ordersOf('a', [move(['northharbour', 'highmeadow'], u(1), true)])]);
    expect(player(r.newState, 'a').heroAt).toBe('highmeadow');
  });
});

describe('checking moves', () => {
  const s = warState({ northharbour: ['a', u(3, 0, 2)], highmeadow: ['a', u(2)], gullcliff: ['a', u(0, 0, 2)], amberbay: ['b', u(2)], riverford: ['b', u(2)] });
  const check = (order: Parameters<typeof checkMove>[3], state = s) => checkMove(state, map, 'a', order);
  const mv = (path: string[], units = u(1), withHero = false) =>
    ({ type: 'move' as const, path, units, ...(withHero ? { withHero } : {}) });

  it('allows a move to a neighbour', () => {
    expect(check(mv(['northharbour', 'riverford']))).toBeNull();
  });

  it('refuses a governorate that is not a neighbour', () => {
    expect(check(mv(['northharbour', 'amberbay']))).toBe('not-neighbour');
  });

  it('refuses an army that does not start in the player\'s governorate', () => {
    expect(check(mv(['riverford', 'northharbour']))).toBe('not-your-governorate');
  });

  it('refuses more units than are ready there', () => {
    expect(check(mv(['northharbour', 'riverford'], u(4)))).toBe('not-enough-units');
    expect(checkMove(s, map, 'a', mv(['northharbour', 'riverford'], u(2)), { northharbour: u(2) })).toBe('not-enough-units');
  });

  it('refuses a move with no units and no hero', () => {
    expect(check(mv(['northharbour', 'riverford'], u(0)))).toBe('no-units');
    expect(check(mv(['northharbour', 'riverford'], u(0), true))).toBeNull();
  });

  it('lets cavalry move 2 governorates through the player\'s own governorate', () => {
    expect(check(mv(['northharbour', 'highmeadow', 'saltmere'], u(0, 0, 2)))).toBeNull();
  });

  it('only cavalry move 2 governorates', () => {
    expect(check(mv(['northharbour', 'highmeadow', 'saltmere'], u(1, 0, 2)))).toBe('cavalry-only');
  });

  it('a 2-governorate move must pass through the player\'s own governorate', () => {
    expect(check(mv(['northharbour', 'riverford', 'wheatmoor'], u(0, 0, 2)))).toBe('path-not-own');
  });

  it('cavalry move only 1 governorate in mountains or desert', () => {
    // riverford → ironcrag (mountains) → midvale: a valid path through own land, but not for cavalry.
    const t = warState({ riverford: ['a', u(0, 0, 3)], ironcrag: ['a', u(1)] });
    expect(checkMove(t, map, 'a', mv(['riverford', 'ironcrag', 'midvale'], u(0, 0, 2)))).toBe('cavalry-terrain');
    expect(checkMove(t, map, 'a', mv(['riverford', 'ironcrag'], u(0, 0, 2)))).toBeNull();
  });

  it('refuses a governorate captured last round', () => {
    const t = JSON.parse(JSON.stringify(s)) as MatchState;
    t.governorates['riverford']!.protectedUntilRound = 1;
    expect(check(mv(['northharbour', 'riverford']), t)).toBe('protected');
    t.round = 2;
    expect(check(mv(['northharbour', 'riverford']), t)).toBeNull();
  });

  it('the hero must be there and not wounded', () => {
    expect(check(mv(['highmeadow', 'saltmere'], u(1), true))).toBe('hero-not-there');
    const t = JSON.parse(JSON.stringify(s)) as MatchState;
    t.players[0]!.heroWoundedUntilRound = 1;
    expect(check(mv(['northharbour', 'riverford'], u(1), true), t)).toBe('hero-wounded');
  });
});

describe('checking a whole order list', () => {
  const s = warState({ northharbour: ['a', u(6)], highmeadow: ['a', u(6)], amberbay: ['b', u(2)], riverford: ['b', u(2)] });

  it('gives one result per order, null for other kinds of order', () => {
    expect(checkOrders(s, map, 'a', [
      move(['northharbour', 'riverford'], u(2)),
      { type: 'bonus', to: 'defence' },
      move(['northharbour', 'amberbay'], u(1)),
    ])).toEqual([null, null, 'not-neighbour']);
  });

  it('counts units already sent by earlier moves', () => {
    expect(checkOrders(s, map, 'a', [move(['northharbour', 'riverford'], u(4)), move(['northharbour', 'highmeadow'], u(3))]))
      .toEqual([null, 'not-enough-units']);
  });

  it('the hero goes with one army only', () => {
    expect(checkOrders(s, map, 'a', [move(['northharbour', 'riverford'], u(1), true), move(['northharbour', 'highmeadow'], u(1), true)]))
      .toEqual([null, 'hero-already-moving']);
  });

  it('at most 10 units attacking one governorate', () => {
    expect(checkOrders(s, map, 'a', [move(['northharbour', 'riverford'], u(6)), move(['highmeadow', 'riverford'], u(5))]))
      .toEqual([null, 'over-10-units']);
  });
});

describe('attacks', () => {
  it('a winning attack captures the governorate, which is protected next round', () => {
    const s = warState({ northharbour: ['a', u(6)], amberbay: ['b', u(2)], riverford: ['b', u(2)] });
    const r = resolve(s, [ordersOf('a', [move(['northharbour', 'riverford'], u(6))])]);
    const riverford = r.newState.governorates['riverford']!;
    expect(riverford.owner).toBe('a');
    expect(riverford.units).toEqual(u(4));                  // 6 − round(6 × 2/6)
    expect(riverford.protectedUntilRound).toBe(2);
    expect(r.events).toContainEqual({ type: 'captured', at: 'riverford', by: 'a', from: 'b' });
    expect(player(r.newState, 'a').formerGovernorates).toContain('riverford');
  });

  it('an order against a protected governorate is ignored', () => {
    const s = warState({ northharbour: ['a', u(6)], amberbay: ['b', u(2)], riverford: ['b', u(2)] });
    s.governorates['riverford']!.protectedUntilRound = 1;
    const r = resolve(s, [ordersOf('a', [move(['northharbour', 'riverford'], u(6))])]);
    expect(r.battles).toEqual([]);
    expect(r.newState.governorates['northharbour']!.units).toEqual(u(6));
  });

  it('crossed attacks fight on the border, and the survivor goes on', () => {
    const s = warState({ northharbour: ['a', u(6)], amberbay: ['b', u(2)], riverford: ['b', u(2)] });
    const r = resolve(s, [
      ordersOf('a', [move(['northharbour', 'riverford'], u(6))]),
      ordersOf('b', [move(['riverford', 'northharbour'], u(2))]),
    ]);
    expect(r.battles.map((b) => b.kind)).toEqual(['crossed', 'assault']);
    expect(r.newState.governorates['riverford']!.owner).toBe('a');   // left empty by b
    expect(r.newState.governorates['riverford']!.units).toEqual(u(4));
    expect(r.newState.governorates['northharbour']!.owner).toBe('a');
  });

  it('double attack: the attackers fight each other first, in player order', () => {
    const s = warState({ riverford: ['a', u(6)], amberbay: ['b', u(2)], 'icewall': ['b', u(3)], northharbour: ['c', u(2)] });
    const r = resolve(s, [
      ordersOf('b', [move(['icewall', 'northharbour'], u(3))]),
      ordersOf('a', [move(['riverford', 'northharbour'], u(6))]),
    ]);
    expect(r.battles.map((b) => b.kind)).toEqual(['attackers', 'assault']);
    expect(r.battles[0]!.sides.map((x) => x.player)).toEqual(['a', 'b']);
    expect(r.newState.governorates['northharbour']!.owner).toBe('a');
    expect(r.newState.governorates['northharbour']!.units).toEqual(u(1));
  });

  it('a governorate whose whole army left falls to any attack', () => {
    const s = warState({ northharbour: ['a', u(1)], amberbay: ['b', u(2)], riverford: ['b', u(2)], wheatmoor: ['c', u(2)] });
    const r = resolve(s, [
      ordersOf('a', [move(['northharbour', 'riverford'], u(1))]),
      ordersOf('b', [move(['riverford', 'wheatmoor'], u(2))]),
    ]);
    expect(r.newState.governorates['riverford']!.owner).toBe('a');
    expect(r.newState.governorates['riverford']!.units).toEqual(u(1));
  });

  it('two armies of one player against one governorate are merged', () => {
    const s = warState({ northharbour: ['a', u(3)], highmeadow: ['a', u(3)], amberbay: ['b', u(2)], riverford: ['b', u(5)] });
    const r = resolve(s, [ordersOf('a', [move(['northharbour', 'riverford'], u(3)), move(['highmeadow', 'riverford'], u(3))])]);
    expect(r.battles).toHaveLength(1);
    expect(r.battles[0]!.sides[0]!.strength).toBe(6);
    expect(r.battles[0]!.sides[0]!.units).toEqual(u(6));
    expect(r.newState.governorates['riverford']!.owner).toBe('a');
  });

  it('merged armies cannot pass 10 units: the extra move is ignored', () => {
    const s = warState({ northharbour: ['a', u(6)], highmeadow: ['a', u(6)], amberbay: ['b', u(2)], riverford: ['b', u(5)] });
    const r = resolve(s, [ordersOf('a', [move(['northharbour', 'riverford'], u(6)), move(['highmeadow', 'riverford'], u(6))])]);
    expect(r.battles[0]!.sides[0]!.strength).toBe(6);
    expect(r.newState.governorates['highmeadow']!.units).toEqual(u(6));
  });

  it('attacking the leader gives +10%', () => {
    const s = warState({ northharbour: ['a', u(5)], amberbay: ['b', u(2)], wheatmoor: ['c', u(2)], riverford: ['c', u(5)] });
    expect(leaderOf(s)).toBe('c');
    const r = resolve(s, [ordersOf('a', [move(['northharbour', 'riverford'], u(5))])]);
    expect(r.battles[0]!.sides[0]!.strength).toBeCloseTo(5.5);
    expect(r.newState.governorates['riverford']!.owner).toBe('a');
  });

  it('ignores orders for another round', () => {
    const s = warState({ northharbour: ['a', u(6)], amberbay: ['b', u(2)], riverford: ['b', u(2)] });
    const r = resolve(s, [ordersOf('a', [move(['northharbour', 'riverford'], u(6))], 2)]);
    expect(r.battles).toEqual([]);
    expect(r.revealedOrders).toEqual([]);
  });

  it('gives the same result for the same seed', () => {
    const s = warState({ northharbour: ['a', u(4, 1)], amberbay: ['b', u(2)], riverford: ['b', u(3, 1)] });
    const orders = [ordersOf('a', [move(['northharbour', 'riverford'], u(4, 1))])];
    expect(resolveRound(s, orders, [], createRng('x'), map)).toEqual(resolveRound(s, orders, [], createRng('x'), map));
  });
});

describe('heroes', () => {
  it('a hero whose army wins stays with it in the captured governorate', () => {
    const s = warState({ northharbour: ['a', u(6)], amberbay: ['b', u(2)], riverford: ['b', u(2)] });
    const r = resolve(s, [ordersOf('a', [move(['northharbour', 'riverford'], u(5), true)])]);
    expect(player(r.newState, 'a').heroAt).toBe('riverford');
  });

  it('a hero whose army is defeated is wounded, goes back to the capital and misses a round', () => {
    const s = warState({ northharbour: ['a', u(2)], highmeadow: ['a', u(1)], amberbay: ['b', u(2)], riverford: ['b', u(8)] });
    const r = resolve(s, [ordersOf('a', [move(['northharbour', 'riverford'], u(1), true)])]);
    const a = player(r.newState, 'a');
    expect(a.heroAt).toBe('northharbour');
    expect(a.heroWoundedUntilRound).toBe(2);
    expect(r.events).toContainEqual({ type: 'hero-wounded', player: 'a', untilRound: 2 });
    const round2 = { ...r.newState, round: 2 };
    expect(checkMove(round2, map, 'a', { type: 'move', path: ['northharbour', 'highmeadow'], units: u(1), withHero: true })).toBe('hero-wounded');
    const round3 = { ...r.newState, round: 3 };
    expect(checkMove(round3, map, 'a', { type: 'move', path: ['northharbour', 'highmeadow'], units: u(1), withHero: true })).toBeNull();
  });

  it('a defending hero counts as one infantry', () => {
    const s = warState({ northharbour: ['a', u(4)], amberbay: ['b', u(2)], riverford: ['b', u(2)] });
    player(s, 'b').heroAt = 'riverford';
    const r = resolve(s, [ordersOf('a', [move(['northharbour', 'riverford'], u(4))])]);
    expect(r.battles[0]!.sides[1]!.strength).toBe(3);
  });
});

describe('capitals', () => {
  it('when a capital falls the attacker takes half its owner\'s resources', () => {
    const s = warState({ northharbour: ['a', u(6)], riverford: ['b', u(1)], amberbay: ['b', u(2)] });
    const r = resolve(s, [ordersOf('a', [move(['northharbour', 'riverford'], u(6))])]);
    const [a, b] = [player(r.newState, 'a'), player(r.newState, 'b')];
    expect([a.attack, a.defence]).toEqual([15, 15]);
    expect([b.attack, b.defence]).toEqual([5, 5]);
    expect(b.capital).toBeUndefined();
    expect(r.events).toContainEqual({ type: 'capital-fell', at: 'riverford', by: 'a', owner: 'b', taken: { attack: 5, defence: 5 } });
  });

  it('the owner picks a new capital next round, without the free fort', () => {
    const s = warState({ northharbour: ['a', u(6)], riverford: ['b', u(1)], amberbay: ['b', u(2)] });
    const fallen = resolve(s, [ordersOf('a', [move(['northharbour', 'riverford'], u(6))])]).newState;
    const round2: MatchState = { ...fallen, round: 2, phase: 'planning' };
    const r = resolve(round2, [ordersOf('b', [{ type: 'capital', at: 'amberbay' }], 2)]);
    expect(player(r.newState, 'b').capital).toBe('amberbay');
    expect(r.newState.governorates['amberbay']!.fort).toBe(0);
  });
});

describe('rebels', () => {
  it('a player who loses every governorate becomes a rebel', () => {
    const s = warState({ northharbour: ['a', u(6)], riverford: ['b', u(1)] });
    const r = resolve(s, [ordersOf('a', [move(['northharbour', 'riverford'], u(6))])]);
    expect(player(r.newState, 'b').rebel).toBe(true);
    expect(r.events).toContainEqual({ type: 'became-rebel', player: 'b' });
  });
});

describe('end of the round', () => {
  it('gives 1 control point per governorate', () => {
    const s = warState({ northharbour: ['a'], riverford: ['a'], amberbay: ['b'] });
    const e = endRound(s, T0 + 60_000, map).state;
    expect(player(e, 'a').controlPoints).toBe(2);
    expect(player(e, 'b').controlPoints).toBe(1);
    expect(e.phase).toBe('round-end');
  });

  it('gives 2 control points per governorate in the Great War', () => {
    const s = warState({ northharbour: ['a'], riverford: ['a'], amberbay: ['b'] });
    const e = endRound(s, s.warEndsAt! - 60_000, map).state;
    expect(player(e, 'a').controlPoints).toBe(4);
  });

  it('finishes the match after 20 minutes', () => {
    const s = warState({ northharbour: ['a'] });
    expect(endRound(s, s.warEndsAt!, map).state.phase).toBe('finished');
  });
});

describe('standings', () => {
  it('most governorates first, then control points', () => {
    const s = warState({ northharbour: ['a'], riverford: ['a'], amberbay: ['b'], baywatch: ['b'] });
    for (const id of Object.keys(s.governorates)) if (s.governorates[id]!.owner === 'c') s.governorates[id]!.owner = 'b';
    s.governorates['northharbour']!.owner = 'a';
    player(s, 'a').controlPoints = 3;
    const { ranking, tied } = standings(s);
    expect(ranking[0]!.player).toBe('b');
    expect(ranking.map((x) => x.governorates)).toEqual([ownedBy(s, 'b').length, 2, 0]);
    expect(tied).toEqual([]);
  });

  it('lists the players still tied, who play a number question', () => {
    const s = warState({ northharbour: ['a'], amberbay: ['b'] });
    for (const id of Object.keys(s.governorates)) s.governorates[id]!.owner = null;
    s.governorates['northharbour']!.owner = 'a';
    s.governorates['amberbay']!.owner = 'b';
    expect(standings(s).tied).toEqual(['a', 'b']);
  });
});
