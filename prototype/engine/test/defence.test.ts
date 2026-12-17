// Dig in and Spoils of defence (#66).
import { describe, expect, it } from 'vitest';
import { BATTLE, ECONOMY, armyStrength, assaultWinChance, resolveRound, viewFor } from '../src/index.ts';
import type { Army, MatchState, Order, PlayerOrders } from '../src/index.ts';
import { map, move, noLuck, ordersOf, u, warState } from './helpers.ts';

const resolve = (state: MatchState, orders: PlayerOrders[]) => resolveRound(state, orders, [], noLuck, map);
const player = (state: MatchState, id: string) => state.players.find((p) => p.id === id)!;
const recruit = (at: string, count: number): Order => ({ type: 'recruit', at, unit: 'infantry', count });
const army = (player: string, units: Army['units']): Army => ({ player, units });

/** Every governorate not listed goes to 'c' with no units, and no hero stands in a governorate. */
function quiet(owners: Parameters<typeof warState>[0]): MatchState {
  const s = warState(owners);
  for (const [id, gov] of Object.entries(s.governorates)) if (!owners[id]) gov.units = u(0);
  for (const p of s.players) delete p.heroAt;
  return s;
}

describe('Dig in: +8% defence', () => {
  const four = army('d', u(4));
  const enemy = army('e', u(4));

  it('adds +8% to a dug-in defender', () => {
    expect(BATTLE.digIn).toBe(0.08);
    expect(armyStrength(four, enemy, { role: 'defender', terrain: 'coast', fort: 0, dugIn: true })).toBeCloseTo(4.32);
    expect(armyStrength(four, enemy, { role: 'defender', terrain: 'coast', fort: 0 })).toBe(4);
  });

  it('adds to the other bonuses: (1 + fort + terrain + dig in)', () => {
    expect(armyStrength(four, enemy, { role: 'defender', terrain: 'mountains', fort: 1, dugIn: true }))
      .toBeCloseTo(4 * (1 + 0.35 + 0.3 + 0.08));
  });

  it('does nothing for an attacker', () => {
    expect(armyStrength(four, enemy, { role: 'attacker', terrain: 'coast', dugIn: true })).toBe(4);
  });

  it('is part of the win chance shown before an attack', () => {
    const input = { at: 'riverford', terrain: 'coast' as const, fort: 0 as const, defender: army('d', u(4)) };
    expect(assaultWinChance(army('a', u(4)), { ...input, dugIn: true }))
      .toBeLessThan(assaultWinChance(army('a', u(4)), input));
  });

  it('a governorate held all round with no units leaving is dug in next round', () => {
    const s = quiet({ northharbour: ['a', u(3)], riverford: ['b', u(3)] });
    const r = resolve(s, []);
    expect(r.newState.governorates['northharbour']!.dugInRound).toBe(2);
    expect(r.newState.governorates['riverford']!.dugInRound).toBe(2);
  });

  it('units leaving (a move home, or an attack) break it', () => {
    const s = quiet({ northharbour: ['a', u(3)], highmeadow: ['a', u(3)], riverford: ['b', u(1)] });
    const r = resolve(s, [ordersOf('a', [move(['northharbour', 'highmeadow'], u(1)), move(['highmeadow', 'riverford'], u(3))])]);
    expect(r.newState.governorates['northharbour']!.dugInRound).toBeUndefined();
    expect(r.newState.governorates['highmeadow']!.dugInRound).toBeUndefined();
  });

  it('units arriving and recruits do not break it', () => {
    const s = quiet({ northharbour: ['a', u(3)], highmeadow: ['a', u(3)] });
    const r = resolve(s, [ordersOf('a', [move(['northharbour', 'highmeadow'], u(1)), recruit('highmeadow', 1)])]);
    expect(r.newState.governorates['highmeadow']!.dugInRound).toBe(2);
  });

  it('a move cancelled because the target is full does not break it (the army never left)', () => {
    const s = quiet({ northharbour: ['a', u(3)], highmeadow: ['a', u(9)] });
    const r = resolve(s, [ordersOf('a', [move(['northharbour', 'highmeadow'], u(2))])]);
    expect(r.newState.governorates['northharbour']!.units).toEqual(u(3));
    expect(r.newState.governorates['northharbour']!.dugInRound).toBe(2);
  });

  it('a governorate captured this round is not dug in', () => {
    const s = quiet({ northharbour: ['a', u(6)], riverford: ['b', u(1)] });
    const r = resolve(s, [ordersOf('a', [move(['northharbour', 'riverford'], u(5))])]);
    expect(r.newState.governorates['riverford']!.owner).toBe('a');
    expect(r.newState.governorates['riverford']!.dugInRound).toBeUndefined();
  });

  it('a defender that held but fought off an attack stays dug in', () => {
    const s = quiet({ northharbour: ['a', u(1)], riverford: ['b', u(6)] });
    const r = resolve(s, [ordersOf('a', [move(['northharbour', 'riverford'], u(1))])]);
    expect(r.newState.governorates['riverford']!.owner).toBe('b');
    expect(r.newState.governorates['riverford']!.dugInRound).toBe(2);
  });

  it('a dug-in governorate defends with +8% in the round it is dug in, and not in other rounds', () => {
    const attacked = (dugInRound: number | undefined) => {
      const s = quiet({ northharbour: ['a', u(5)], riverford: ['b', u(4)] });
      if (dugInRound !== undefined) s.governorates['riverford']!.dugInRound = dugInRound;
      const r = resolve(s, [ordersOf('a', [move(['northharbour', 'riverford'], u(5))])]);
      return r.battles[0]!.sides[1]!.strength;
    };
    expect(attacked(1)).toBeCloseTo(attacked(undefined) * 1.08);
    expect(attacked(0)).toBe(attacked(undefined));   // an old mark does not count
  });

  it('decides a close battle', () => {
    // 2 infantry and 1 archer (4.25) against 4 infantry: 4 normally, 4.32 dug in.
    const attackWith = (dug: boolean) => {
      const s = quiet({ northharbour: ['a', u(2, 1, 0)], riverford: ['b', u(4)] });
      if (dug) s.governorates['riverford']!.dugInRound = 1;
      return resolve(s, [ordersOf('a', [move(['northharbour', 'riverford'], u(2, 1, 0))])]).newState.governorates['riverford']!.owner;
    };
    expect(attackWith(false)).toBe('a');
    expect(attackWith(true)).toBe('b');
  });

  it('players see it on governorates they can see', () => {
    const s = quiet({ northharbour: ['a', u(3)], riverford: ['b', u(3)] });
    s.governorates['northharbour']!.dugInRound = 1;
    s.governorates['riverford']!.dugInRound = 1;
    const view = viewFor(s, 'a', map);
    expect(view.state.governorates['northharbour']!.dugInRound).toBe(1);
    expect(view.state.governorates['riverford']!.dugInRound).toBeUndefined();
  });
});

describe('Spoils of defence', () => {
  it('a winning defender gains half (rounded down) of the attack cost of the units the attacker lost', () => {
    expect(ECONOMY.spoilsShare).toBe(0.5);
    // The attacker loses 2 cavalry and 1 infantry: 3 + 3 + 1 = 7 → 3 attack.
    const s = quiet({ northharbour: ['a', u(1, 0, 2)], riverford: ['b', u(8)] });
    const before = player(s, 'b').attack;
    const r = resolve(s, [ordersOf('a', [move(['northharbour', 'riverford'], u(1, 0, 2))])]);
    expect(r.newState.governorates['riverford']!.owner).toBe('b');
    expect(r.battles[0]!.losses['a']).toEqual(u(1, 0, 2));
    expect(player(r.newState, 'b').attack).toBe(before + 3);
    expect(r.events).toContainEqual({ type: 'spoils', player: 'b', at: 'riverford', attack: 3 });
  });

  it('nothing when the attacker captures the governorate', () => {
    const s = quiet({ amberbay: ['b', u(1)], northharbour: ['a', u(6)], riverford: ['b', u(1)] });   // b's capital is Amberbay
    const before = player(s, 'b').attack;
    const r = resolve(s, [ordersOf('a', [move(['northharbour', 'riverford'], u(6))])]);
    expect(r.newState.governorates['riverford']!.owner).toBe('a');
    expect(player(r.newState, 'b').attack).toBe(before);
    expect(r.events.some((e) => e.type === 'spoils')).toBe(false);
  });

  it('nothing when the lost units are worth less than 2 (half of 1 rounds down to 0)', () => {
    const s = quiet({ northharbour: ['a', u(1)], riverford: ['b', u(6)] });
    const before = player(s, 'b').attack;
    const r = resolve(s, [ordersOf('a', [move(['northharbour', 'riverford'], u(1))])]);
    expect(player(r.newState, 'b').attack).toBe(before);
    expect(r.events.some((e) => e.type === 'spoils')).toBe(false);
  });

  it('a double attack: only the battle against the defender counts', () => {
    // a and c both attack riverford; they fight each other first. c's 4 infantry die there and earn b nothing.
    const s = quiet({ northharbour: ['a', u(0, 0, 3)], wheatmoor: ['c', u(4)], riverford: ['b', u(10)] });
    const before = player(s, 'b').attack;
    const r = resolve(s, [
      ordersOf('a', [move(['northharbour', 'riverford'], u(0, 0, 3))]),
      ordersOf('c', [move(['wheatmoor', 'riverford'], u(4))]),
    ]);
    const [first, assault] = r.battles;
    expect(first!.kind).toBe('attackers');
    expect(assault!.kind).toBe('assault');
    expect(assault!.winner).toBe('b');
    const lost = assault!.losses[first!.winner!]!;
    const cost = lost.infantry + 2 * lost.archer + 3 * lost.cavalry;
    expect(player(r.newState, 'b').attack).toBe(before + Math.floor(cost / 2));
  });

  it('crossed attacks: no spoils, nobody defends a governorate', () => {
    const s = quiet({ baywatch: ['a', u(1)], amberbay: ['b', u(1)], northharbour: ['a', u(1, 0, 2)], riverford: ['b', u(8)] });   // capitals far away
    const before = { a: player(s, 'a').attack, b: player(s, 'b').attack };
    const r = resolve(s, [
      ordersOf('a', [move(['northharbour', 'riverford'], u(1, 0, 2))]),
      ordersOf('b', [move(['riverford', 'northharbour'], u(8))]),
    ]);
    expect(r.battles[0]!.kind).toBe('crossed');
    expect(r.events.some((e) => e.type === 'spoils')).toBe(false);
    expect(player(r.newState, 'b').attack).toBe(before.b);
  });

  it('a neutral garrison gains nothing', () => {
    const s = quiet({ northharbour: ['a', u(1, 0, 2)], riverford: ['b', u(8)] });
    s.governorates['riverford']!.owner = null;
    const r = resolve(s, [ordersOf('a', [move(['northharbour', 'riverford'], u(1, 0, 2))])]);
    expect(r.newState.governorates['riverford']!.owner).toBeNull();
    expect(r.events.some((e) => e.type === 'spoils')).toBe(false);
  });
});
