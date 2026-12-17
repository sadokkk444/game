import { describe, expect, it } from 'vitest';
import { ECONOMY, attackIncome, checkOrders, endRound, resolveRound } from '../src/index.ts';
import type { MatchState, Order, PlayerOrders } from '../src/index.ts';
import { T0, map, move, noLuck, ordersOf, u, warState } from './helpers.ts';

const resolve = (state: MatchState, orders: PlayerOrders[]) => resolveRound(state, orders, [], noLuck, map);
const player = (state: MatchState, id: string) => state.players.find((p) => p.id === id)!;
const recruit = (at: string, unit: 'infantry' | 'archer' | 'cavalry', count: number): Order => ({ type: 'recruit', at, unit, count });
const build = (at: string, building: 'fort' | 'depot' | 'watchtower'): Order => ({ type: 'build', at, building });
const midWar = T0 + 60_000;

/** Gives every governorate not listed to player 'c' with no units, so 'c' does not pay upkeep in the way. */
function quiet(owners: Parameters<typeof warState>[0]): MatchState {
  const s = warState(owners);
  for (const [id, gov] of Object.entries(s.governorates)) if (!owners[id]) gov.units = u(0);
  return s;
}

describe('recruiting', () => {
  it('costs 1, 2 and 3 attack for infantry, archers and cavalry', () => {
    const s = quiet({ riverford: ['a', u(1)] });
    const r = resolve(s, [ordersOf('a', [recruit('riverford', 'infantry', 1), recruit('riverford', 'archer', 1), recruit('riverford', 'cavalry', 1)])]);
    expect(player(r.newState, 'a').attack).toBe(10 - 6);
  });

  it('new units are ready next round, not this one', () => {
    const s = quiet({ riverford: ['a', u(1)] });
    const r = resolve(s, [ordersOf('a', [recruit('riverford', 'infantry', 3)])]);
    expect(r.newState.governorates['riverford']!.units).toEqual(u(1));
    expect(r.newState.governorates['riverford']!.recruiting).toEqual(u(3));
    const e = endRound(r.newState, midWar, map).state;
    expect(e.governorates['riverford']!.units).toEqual(u(4));
    expect(e.governorates['riverford']!.recruiting).toEqual(u(0));
  });

  it('refuses what the player cannot afford, counting earlier orders', () => {
    const s = quiet({ riverford: ['a', u(0)], northharbour: ['a', u(0)] });
    expect(checkOrders(s, map, 'a', [recruit('riverford', 'cavalry', 3), recruit('northharbour', 'infantry', 2)]))
      .toEqual([null, 'not-enough-attack']);
  });

  it('at most the governorate\'s value in units per round (Riverford 3, Icewall 1)', () => {
    const s = quiet({ riverford: ['a', u(0)], icewall: ['a', u(0)] });
    expect(checkOrders(s, map, 'a', [recruit('riverford', 'infantry', 2), recruit('riverford', 'archer', 1), recruit('riverford', 'infantry', 1)]))
      .toEqual([null, null, 'recruit-limit']);
    expect(checkOrders(s, map, 'a', [recruit('icewall', 'infantry', 2)])).toEqual(['recruit-limit']);
  });

  it('the limit holds at resolution too', () => {
    const s = quiet({ riverford: ['a', u(0)] });
    const r = resolve(s, [ordersOf('a', [recruit('riverford', 'infantry', 2), recruit('riverford', 'infantry', 1), recruit('riverford', 'infantry', 1)])]);
    expect(r.newState.governorates['riverford']!.recruiting).toEqual(u(3));
  });

  it('Korrik\'s free infantry do not count toward the limit', () => {
    const s = quiet({ riverford: ['a', u(0)] });
    player(s, 'a').hero = 'korrik';
    const r = resolve(s, [ordersOf('a', [{ type: 'spell', hero: 'korrik', target: 'riverford' }, recruit('riverford', 'infantry', 3)])]);
    expect(r.newState.governorates['riverford']!.recruiting).toEqual(u(6));
  });

  it('refuses more than 10 units in a governorate, counting recruits', () => {
    const s = quiet({ northharbour: ['a', u(8)] });
    expect(checkOrders(s, map, 'a', [recruit('northharbour', 'infantry', 2), recruit('northharbour', 'infantry', 1)]))
      .toEqual([null, 'governorate-full']);
  });

  it('only in the player\'s own governorates, never for rebels, and a whole count from 1', () => {
    const s = quiet({ northharbour: ['a', u(1)], riverford: ['b', u(1)] });
    expect(checkOrders(s, map, 'a', [recruit('riverford', 'infantry', 1), recruit('northharbour', 'infantry', 0), recruit('northharbour', 'infantry', 1.5)]))
      .toEqual(['not-owned', 'invalid-count', 'invalid-count']);
    player(s, 'a').rebel = true;
    expect(checkOrders(s, map, 'a', [recruit('northharbour', 'infantry', 1)])).toEqual(['rebel']);
  });

  it('a recruit in a governorate lost this round is skipped and costs nothing', () => {
    const s = quiet({ riverford: ['b', u(1)], amberbay: ['b', u(1)], northharbour: ['a', u(8)] });
    const r = resolve(s, [
      ordersOf('a', [move(['northharbour', 'riverford'], u(8))]),
      ordersOf('b', [recruit('riverford', 'infantry', 2)]),
    ]);
    expect(r.newState.governorates['riverford']!.owner).toBe('a');
    expect(r.newState.governorates['riverford']!.recruiting).toEqual(u(0));
    expect(player(r.newState, 'b').attack).toBeLessThanOrEqual(10);
    expect(player(r.newState, 'b').attack + player(r.newState, 'a').attack).toBe(20);   // nothing spent, half taken with the capital
  });
});

describe('buildings', () => {
  it('a fort costs 4 defence per level, up to level 2', () => {
    const s = quiet({ northharbour: ['a', u(1)] });
    const r = resolve(s, [ordersOf('a', [build('northharbour', 'fort'), build('northharbour', 'fort')])]);
    expect(r.newState.governorates['northharbour']!.fort).toBe(2);
    expect(player(r.newState, 'a').defence).toBe(2);
    expect(checkOrders(r.newState, map, 'a', [build('northharbour', 'fort')])).toEqual(['fort-max']);
  });

  it('a depot costs 4 and a watchtower 3, one of each per governorate', () => {
    const s = quiet({ northharbour: ['a', u(1)] });
    const r = resolve(s, [ordersOf('a', [build('northharbour', 'depot'), build('northharbour', 'watchtower')])]);
    const g = r.newState.governorates['northharbour']!;
    expect([g.depot, g.watchtower]).toEqual([true, true]);
    expect(player(r.newState, 'a').defence).toBe(3);
    expect(checkOrders(s, map, 'a', [build('northharbour', 'depot'), build('northharbour', 'depot')])).toEqual([null, 'building-exists']);
  });

  it('refuses what the player cannot afford', () => {
    const s = quiet({ northharbour: ['a', u(1)] });
    expect(checkOrders(s, map, 'a', [build('northharbour', 'fort'), build('northharbour', 'depot'), build('northharbour', 'watchtower')]))
      .toEqual([null, null, 'not-enough-defence']);
  });

  it('Tivor: building where he stands costs 1 less', () => {
    const s = quiet({ northharbour: ['a', u(1)], highmeadow: ['a', u(1)] });
    player(s, 'a').hero = 'tivor';
    const r = resolve(s, [ordersOf('a', [build('northharbour', 'fort'), build('highmeadow', 'fort')])]);
    expect(player(r.newState, 'a').defence).toBe(10 - 3 - 4);
  });
});

describe('phantom armies', () => {
  it('cost 2 attack and move nothing', () => {
    const s = quiet({ northharbour: ['a', u(3)], riverford: ['b', u(1)] });
    const r = resolve(s, [ordersOf('a', [{ type: 'phantom', from: 'northharbour', to: 'riverford' }])]);
    expect(player(r.newState, 'a').attack).toBe(8);
    expect(r.newState.governorates['northharbour']!.units).toEqual(u(3));
    expect(r.battles).toEqual([]);
  });

  it('go from the player\'s governorate to a neighbour', () => {
    const s = quiet({ northharbour: ['a', u(3)], riverford: ['b', u(1)] });
    expect(checkOrders(s, map, 'a', [{ type: 'phantom', from: 'northharbour', to: 'amberbay' }, { type: 'phantom', from: 'riverford', to: 'northharbour' }]))
      .toEqual(['not-neighbour', 'not-owned']);
  });
});

describe('gains at the end of the round', () => {
  it('income: attack 1 + (sum of values ÷ 2), defence +2', () => {
    const e = endRound(quiet({ northharbour: ['a', u(0)] }), midWar, map).state;          // value 3 → 1 + 1
    expect([player(e, 'a').attack, player(e, 'a').defence]).toEqual([12, 12]);
    // The design's example: values 3, 2, 2, 1 → 1 + 8 ÷ 2 = 5.
    const s = quiet({ northharbour: ['a', u(0)], highmeadow: ['a', u(0)], saltmere: ['a', u(0)], gullcliff: ['a', u(0)] });
    expect(attackIncome(s, map, 'a')).toBe(5);
    expect(attackIncome(s, map, 'b')).toBe(1);                                     // no land: 1
  });

  it('income is doubled in the Great War', () => {
    const s = quiet({ northharbour: ['a', u(0)] });
    const e = endRound(s, s.warEndsAt! - 60_000, map).state;
    expect([player(e, 'a').attack, player(e, 'a').defence]).toEqual([14, 14]);
  });

  it('a depot gives +1 of the player\'s choice', () => {
    const s = quiet({ northharbour: ['a', u(0)] });
    s.governorates['northharbour']!.depot = true;
    player(s, 'a').bonusTo = 'defence';
    const e = endRound(s, midWar, map).state;
    expect([player(e, 'a').attack, player(e, 'a').defence]).toEqual([12, 13]);
  });

  it('a complete region gives +2 (3 lands), +3 (4 lands) or +4 (5 lands)', () => {
    const three = endRound(quiet({ pearlport: ['a', u(0)], saltmere: ['a', u(0)], gullcliff: ['a', u(0)] }), midWar, map).state;
    expect(player(three, 'a').attack).toBe(10 + 4 + 2);       // Sapphire Coast: values 2 + 2 + 2 → income 4
    const four = endRound(quiet({ northharbour: ['a', u(0)], riverford: ['a', u(0)], icewall: ['a', u(0)], highmeadow: ['a', u(0)] }), midWar, map).state;
    expect(player(four, 'a').attack).toBe(10 + 5 + 3);        // Northmarch: values 2 + 3 + 1 + 3 → income 5
    const five = endRound(quiet({ ironcrag: ['a', u(0)], midvale: ['a', u(0)], baywatch: ['a', u(0)], mirefen: ['a', u(0)], dustgate: ['a', u(0)] }), midWar, map).state;
    expect(player(five, 'a').attack).toBe(10 + 5 + 4);        // The Heartlands: values 1 + 3 + 2 + 1 + 1 → income 5
    const part = endRound(quiet({ northharbour: ['a', u(0)], riverford: ['a', u(0)], icewall: ['a', u(0)] }), midWar, map).state;
    expect(player(part, 'a').attack).toBe(10 + 4);            // 3 of Northmarch's 4: values 2 + 3 + 1 → income 4, no bonus
  });

  it('Mirell gives +1 every round', () => {
    const s = quiet({ northharbour: ['a', u(0)] });
    player(s, 'a').hero = 'mirell';
    expect(player(endRound(s, midWar, map).state, 'a').attack).toBe(13);
  });

  it('a bonus order changes the choice for this round\'s gains', () => {
    const s = quiet({ northharbour: ['a', u(0)] });
    s.governorates['northharbour']!.depot = true;
    const r = resolve(s, [ordersOf('a', [{ type: 'bonus', to: 'defence' }])]);
    expect(player(r.newState, 'a').bonusTo).toBe('defence');
    expect(player(endRound(r.newState, midWar, map).state, 'a').defence).toBe(13);
  });
});

describe('conquests and regions during the round', () => {
  it('Draxen gains +1 of the player\'s choice for each capture', () => {
    const s = quiet({ northharbour: ['a', u(6)], amberbay: ['b', u(1)], riverford: ['b', u(1)] });
    player(s, 'a').hero = 'draxen';
    const r = resolve(s, [ordersOf('a', [move(['northharbour', 'riverford'], u(6))])]);
    expect(player(r.newState, 'a').attack).toBe(11);
  });

  it('announces a region completed by a capture', () => {
    const s = quiet({ northharbour: ['a', u(6)], riverford: ['a', u(1)], 'icewall': ['a', u(1)], amberbay: ['b', u(1)], highmeadow: ['b', u(1)] });
    const r = resolve(s, [ordersOf('a', [move(['northharbour', 'highmeadow'], u(6))])]);
    expect(r.events).toContainEqual({ type: 'region-completed', region: 'northmarch', by: 'a' });
  });
});

describe('upkeep', () => {
  it('costs 1 attack per 5 units', () => {
    const s = quiet({ northharbour: ['a', u(10)], riverford: ['a', u(10)], highmeadow: ['a', u(5)] });
    const e = endRound(s, midWar, map).state;
    expect(player(e, 'a').attack).toBe(10 + 5 - 5);           // income 1 + 8 ÷ 2; 25 units
  });

  it('removes the cheapest units first, from the largest stack, when the player cannot pay', () => {
    const s = quiet({ northharbour: ['a', u(4, 6)], riverford: ['a', u(6, 4)], highmeadow: ['a', u(0, 10)], wheatmoor: ['a', u(0, 5)] });
    player(s, 'a').attack = 0;          // +6 income → 6 attack pays for 34 units; 35 would cost 7
    const r = endRound(s, midWar, map);
    const g = r.state.governorates;
    // 1 unit goes: an infantry, from the largest infantry stack (riverford).
    expect([g['northharbour']!.units.infantry, g['riverford']!.units.infantry]).toEqual([4, 5]);
    expect(g['highmeadow']!.units.archer).toBe(10);
    expect(player(r.state, 'a').attack).toBe(0);
    expect(r.events).toEqual([{ type: 'upkeep-removed', player: 'a', removed: expect.any(Object) }]);
    const removed = r.events[0]!.type === 'upkeep-removed' ? r.events[0]!.removed : {};
    expect(Object.values(removed).reduce((n, x) => n + x.infantry + x.archer + x.cavalry, 0)).toBe(1);
  });

  it('counts recruits ready this round', () => {
    const s = quiet({ northharbour: ['a', u(6)] });
    s.governorates['northharbour']!.recruiting = u(4);
    expect(player(endRound(s, midWar, map).state, 'a').attack).toBe(10 + 2 - 2);   // 10 units
  });

  it('the costs come from ECONOMY', () => {
    expect(ECONOMY.unitCost).toEqual({ infantry: 1, archer: 2, cavalry: 3 });
    expect(ECONOMY.buildingCost).toEqual({ fort: 4, depot: 4, watchtower: 3 });
  });
});
