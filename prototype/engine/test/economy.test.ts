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
    const s = quiet({ tunis: ['a', u(1)] });
    const r = resolve(s, [ordersOf('a', [recruit('tunis', 'infantry', 1), recruit('tunis', 'archer', 1), recruit('tunis', 'cavalry', 1)])]);
    expect(player(r.newState, 'a').attack).toBe(10 - 6);
  });

  it('new units are ready next round, not this one', () => {
    const s = quiet({ tunis: ['a', u(1)] });
    const r = resolve(s, [ordersOf('a', [recruit('tunis', 'infantry', 3)])]);
    expect(r.newState.governorates['tunis']!.units).toEqual(u(1));
    expect(r.newState.governorates['tunis']!.recruiting).toEqual(u(3));
    const e = endRound(r.newState, midWar, map).state;
    expect(e.governorates['tunis']!.units).toEqual(u(4));
    expect(e.governorates['tunis']!.recruiting).toEqual(u(0));
  });

  it('refuses what the player cannot afford, counting earlier orders', () => {
    const s = quiet({ tunis: ['a', u(0)], ariana: ['a', u(0)] });
    expect(checkOrders(s, map, 'a', [recruit('tunis', 'cavalry', 3), recruit('ariana', 'infantry', 2)]))
      .toEqual([null, 'not-enough-attack']);
  });

  it('at most the governorate\'s value in units per round (Tunis 3, Zaghouan 1)', () => {
    const s = quiet({ tunis: ['a', u(0)], zaghouan: ['a', u(0)] });
    expect(checkOrders(s, map, 'a', [recruit('tunis', 'infantry', 2), recruit('tunis', 'archer', 1), recruit('tunis', 'infantry', 1)]))
      .toEqual([null, null, 'recruit-limit']);
    expect(checkOrders(s, map, 'a', [recruit('zaghouan', 'infantry', 2)])).toEqual(['recruit-limit']);
  });

  it('the limit holds at resolution too', () => {
    const s = quiet({ tunis: ['a', u(0)] });
    const r = resolve(s, [ordersOf('a', [recruit('tunis', 'infantry', 2), recruit('tunis', 'infantry', 1), recruit('tunis', 'infantry', 1)])]);
    expect(r.newState.governorates['tunis']!.recruiting).toEqual(u(3));
  });

  it('Korrik\'s free infantry do not count toward the limit', () => {
    const s = quiet({ tunis: ['a', u(0)] });
    player(s, 'a').hero = 'korrik';
    const r = resolve(s, [ordersOf('a', [{ type: 'spell', hero: 'korrik', target: 'tunis' }, recruit('tunis', 'infantry', 3)])]);
    expect(r.newState.governorates['tunis']!.recruiting).toEqual(u(6));
  });

  it('refuses more than 10 units in a governorate, counting recruits', () => {
    const s = quiet({ tunis: ['a', u(8)] });
    expect(checkOrders(s, map, 'a', [recruit('tunis', 'infantry', 2), recruit('tunis', 'infantry', 1)]))
      .toEqual([null, 'governorate-full']);
  });

  it('only in the player\'s own governorates, never for rebels, and a whole count from 1', () => {
    const s = quiet({ tunis: ['a', u(1)], ariana: ['b', u(1)] });
    expect(checkOrders(s, map, 'a', [recruit('ariana', 'infantry', 1), recruit('tunis', 'infantry', 0), recruit('tunis', 'infantry', 1.5)]))
      .toEqual(['not-owned', 'invalid-count', 'invalid-count']);
    player(s, 'a').rebel = true;
    expect(checkOrders(s, map, 'a', [recruit('tunis', 'infantry', 1)])).toEqual(['rebel']);
  });

  it('a recruit in a governorate lost this round is skipped and costs nothing', () => {
    const s = quiet({ ariana: ['b', u(1)], sfax: ['b', u(1)], tunis: ['a', u(8)] });
    const r = resolve(s, [
      ordersOf('a', [move(['tunis', 'ariana'], u(8))]),
      ordersOf('b', [recruit('ariana', 'infantry', 2)]),
    ]);
    expect(r.newState.governorates['ariana']!.owner).toBe('a');
    expect(r.newState.governorates['ariana']!.recruiting).toEqual(u(0));
    expect(player(r.newState, 'b').attack).toBeLessThanOrEqual(10);
    expect(player(r.newState, 'b').attack + player(r.newState, 'a').attack).toBe(20);   // nothing spent, half taken with the capital
  });
});

describe('buildings', () => {
  it('a fort costs 4 defence per level, up to level 2', () => {
    const s = quiet({ tunis: ['a', u(1)] });
    const r = resolve(s, [ordersOf('a', [build('tunis', 'fort'), build('tunis', 'fort')])]);
    expect(r.newState.governorates['tunis']!.fort).toBe(2);
    expect(player(r.newState, 'a').defence).toBe(2);
    expect(checkOrders(r.newState, map, 'a', [build('tunis', 'fort')])).toEqual(['fort-max']);
  });

  it('a depot costs 4 and a watchtower 3, one of each per governorate', () => {
    const s = quiet({ tunis: ['a', u(1)] });
    const r = resolve(s, [ordersOf('a', [build('tunis', 'depot'), build('tunis', 'watchtower')])]);
    const g = r.newState.governorates['tunis']!;
    expect([g.depot, g.watchtower]).toEqual([true, true]);
    expect(player(r.newState, 'a').defence).toBe(3);
    expect(checkOrders(s, map, 'a', [build('tunis', 'depot'), build('tunis', 'depot')])).toEqual([null, 'building-exists']);
  });

  it('refuses what the player cannot afford', () => {
    const s = quiet({ tunis: ['a', u(1)] });
    expect(checkOrders(s, map, 'a', [build('tunis', 'fort'), build('tunis', 'depot'), build('tunis', 'watchtower')]))
      .toEqual([null, null, 'not-enough-defence']);
  });

  it('Tivor: building where he stands costs 1 less', () => {
    const s = quiet({ tunis: ['a', u(1)], manouba: ['a', u(1)] });
    player(s, 'a').hero = 'tivor';
    const r = resolve(s, [ordersOf('a', [build('tunis', 'fort'), build('manouba', 'fort')])]);
    expect(player(r.newState, 'a').defence).toBe(10 - 3 - 4);
  });
});

describe('phantom armies', () => {
  it('cost 2 attack and move nothing', () => {
    const s = quiet({ tunis: ['a', u(3)], ariana: ['b', u(1)] });
    const r = resolve(s, [ordersOf('a', [{ type: 'phantom', from: 'tunis', to: 'ariana' }])]);
    expect(player(r.newState, 'a').attack).toBe(8);
    expect(r.newState.governorates['tunis']!.units).toEqual(u(3));
    expect(r.battles).toEqual([]);
  });

  it('go from the player\'s governorate to a neighbour', () => {
    const s = quiet({ tunis: ['a', u(3)], ariana: ['b', u(1)] });
    expect(checkOrders(s, map, 'a', [{ type: 'phantom', from: 'tunis', to: 'sfax' }, { type: 'phantom', from: 'ariana', to: 'tunis' }]))
      .toEqual(['not-neighbour', 'not-owned']);
  });
});

describe('gains at the end of the round', () => {
  it('income: attack 1 + (sum of values ÷ 2), defence +2', () => {
    const e = endRound(quiet({ tunis: ['a', u(0)] }), midWar, map).state;          // value 3 → 1 + 1
    expect([player(e, 'a').attack, player(e, 'a').defence]).toEqual([12, 12]);
    // The design's example: values 3, 2, 2, 1 → 1 + 8 ÷ 2 = 5.
    const s = quiet({ tunis: ['a', u(0)], manouba: ['a', u(0)], beja: ['a', u(0)], zaghouan: ['a', u(0)] });
    expect(attackIncome(s, map, 'a')).toBe(5);
    expect(attackIncome(s, map, 'b')).toBe(1);                                     // no land: 1
  });

  it('income is doubled in the Great War', () => {
    const s = quiet({ tunis: ['a', u(0)] });
    const e = endRound(s, s.warEndsAt! - 60_000, map).state;
    expect([player(e, 'a').attack, player(e, 'a').defence]).toEqual([14, 14]);
  });

  it('a depot gives +1 of the player\'s choice', () => {
    const s = quiet({ tunis: ['a', u(0)] });
    s.governorates['tunis']!.depot = true;
    player(s, 'a').bonusTo = 'defence';
    const e = endRound(s, midWar, map).state;
    expect([player(e, 'a').attack, player(e, 'a').defence]).toEqual([12, 13]);
  });

  it('a complete region gives +2 (3 governorates) or +3 (4 governorates)', () => {
    const three = endRound(quiet({ nabeul: ['a', u(0)], zaghouan: ['a', u(0)], bizerte: ['a', u(0)] }), midWar, map).state;
    expect(player(three, 'a').attack).toBe(10 + 4 + 2);       // values 3 + 1 + 3 → income 4
    const four = endRound(quiet({ tunis: ['a', u(0)], ariana: ['a', u(0)], 'ben-arous': ['a', u(0)], manouba: ['a', u(0)] }), midWar, map).state;
    expect(player(four, 'a').attack).toBe(10 + 6 + 3);        // values 3 + 3 + 3 + 2 → income 6
    const part = endRound(quiet({ tunis: ['a', u(0)], ariana: ['a', u(0)], 'ben-arous': ['a', u(0)] }), midWar, map).state;
    expect(player(part, 'a').attack).toBe(10 + 5);
  });

  it('Mirell gives +1 every round', () => {
    const s = quiet({ tunis: ['a', u(0)] });
    player(s, 'a').hero = 'mirell';
    expect(player(endRound(s, midWar, map).state, 'a').attack).toBe(13);
  });

  it('a bonus order changes the choice for this round\'s gains', () => {
    const s = quiet({ tunis: ['a', u(0)] });
    s.governorates['tunis']!.depot = true;
    const r = resolve(s, [ordersOf('a', [{ type: 'bonus', to: 'defence' }])]);
    expect(player(r.newState, 'a').bonusTo).toBe('defence');
    expect(player(endRound(r.newState, midWar, map).state, 'a').defence).toBe(13);
  });
});

describe('conquests and regions during the round', () => {
  it('Draxen gains +1 of the player\'s choice for each capture', () => {
    const s = quiet({ tunis: ['a', u(6)], sfax: ['b', u(1)], ariana: ['b', u(1)] });
    player(s, 'a').hero = 'draxen';
    const r = resolve(s, [ordersOf('a', [move(['tunis', 'ariana'], u(6))])]);
    expect(player(r.newState, 'a').attack).toBe(11);
  });

  it('announces a region completed by a capture', () => {
    const s = quiet({ tunis: ['a', u(6)], ariana: ['a', u(1)], 'ben-arous': ['a', u(1)], sfax: ['b', u(1)], manouba: ['b', u(1)] });
    const r = resolve(s, [ordersOf('a', [move(['tunis', 'manouba'], u(6))])]);
    expect(r.events).toContainEqual({ type: 'region-completed', region: 'greater-tunis', by: 'a' });
  });
});

describe('upkeep', () => {
  it('costs 1 attack per 5 units', () => {
    const s = quiet({ tunis: ['a', u(10)], ariana: ['a', u(10)], manouba: ['a', u(5)] });
    const e = endRound(s, midWar, map).state;
    expect(player(e, 'a').attack).toBe(10 + 5 - 5);           // income 1 + 8 ÷ 2; 25 units
  });

  it('removes the cheapest units first, from the largest stack, when the player cannot pay', () => {
    const s = quiet({ tunis: ['a', u(4, 6)], ariana: ['a', u(6, 4)], manouba: ['a', u(0, 10)], bizerte: ['a', u(0, 5)] });
    player(s, 'a').attack = 0;          // +6 income → 6 attack pays for 34 units; 35 would cost 7
    const r = endRound(s, midWar, map);
    const g = r.state.governorates;
    // 1 unit goes: an infantry, from the largest infantry stack (ariana).
    expect([g['tunis']!.units.infantry, g['ariana']!.units.infantry]).toEqual([4, 5]);
    expect(g['manouba']!.units.archer).toBe(10);
    expect(player(r.state, 'a').attack).toBe(0);
    expect(r.events).toEqual([{ type: 'upkeep-removed', player: 'a', removed: expect.any(Object) }]);
    const removed = r.events[0]!.type === 'upkeep-removed' ? r.events[0]!.removed : {};
    expect(Object.values(removed).reduce((n, x) => n + x.infantry + x.archer + x.cavalry, 0)).toBe(1);
  });

  it('counts recruits ready this round', () => {
    const s = quiet({ tunis: ['a', u(6)] });
    s.governorates['tunis']!.recruiting = u(4);
    expect(player(endRound(s, midWar, map).state, 'a').attack).toBe(10 + 2 - 2);   // 10 units
  });

  it('the costs come from ECONOMY', () => {
    expect(ECONOMY.unitCost).toEqual({ infantry: 1, archer: 2, cavalry: 3 });
    expect(ECONOMY.buildingCost).toEqual({ fort: 4, depot: 4, watchtower: 3 });
  });
});
