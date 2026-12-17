// Forest, swamp and snow, and the bonus for a 5-land region (#111): docs/design-v0.5.md, "Terrain"
// and "Region bonus". Each test puts the terrain it needs on a copy of the map, so it doesn't depend on where the map has it.
import { describe, expect, it } from 'vitest';
import {
  armyStrength, buildMap, checkMove, endRound, orderDetails, resolveRound, resultViewFor, rulesView, viewFor,
} from '../src/index.ts';
import type { Army, Governorate, MatchState, Order, RegionId, Terrain, Units } from '../src/index.ts';
import { T0, governorates, map as real, move, noLuck, ordersOf, u, warState } from './helpers.ts';

/** The game's map with some lands changed. */
function mapWith(changes: Record<string, { terrain?: Terrain; region?: RegionId }>) {
  return buildMap(governorates.map((g): Governorate => ({ ...g, ...changes[g.id] })));
}

const army = (units: Units): Army => ({ player: 'p', units });
const mv = (path: string[], units: Units) => move(path, units) as Extract<Order, { type: 'move' }>;
const enemyInfantry: Army = { player: 'e', units: u(1) };

describe('battle strength on the new terrains', () => {
  it('forest: archers +25% when defending, added to the fort bonus', () => {
    const archers = army(u(0, 2));
    // 2 archers × 1.5, ×1.5 against infantry (the type they beat) = 4.5 with no terrain.
    expect(armyStrength(archers, enemyInfantry, { role: 'defender', terrain: 'coast', fort: 0 })).toBeCloseTo(4.5);
    expect(armyStrength(archers, enemyInfantry, { role: 'defender', terrain: 'forest', fort: 0 })).toBeCloseTo(5.25);
    // Behind a level-1 fort: archer factor 1 + 0.5 + 0.5 + 0.25, then the fort's +35%.
    expect(armyStrength(archers, enemyInfantry, { role: 'defender', terrain: 'forest', fort: 1 })).toBeCloseTo(2 * 1.5 * 2.25 * 1.35);
    expect(armyStrength(archers, enemyInfantry, { role: 'attacker', terrain: 'forest' })).toBeCloseTo(4.5);
    expect(armyStrength(army(u(4)), enemyInfantry, { role: 'defender', terrain: 'forest', fort: 0 })).toBe(4);
  });

  it('swamp: the attacker −15%', () => {
    expect(armyStrength(army(u(4)), enemyInfantry, { role: 'attacker', terrain: 'swamp' })).toBeCloseTo(3.4);
    expect(armyStrength(army(u(4)), enemyInfantry, { role: 'defender', terrain: 'swamp', fort: 0 })).toBe(4);
  });

  it('snow: the defender +20%', () => {
    expect(armyStrength(army(u(4)), enemyInfantry, { role: 'defender', terrain: 'snow', fort: 0 })).toBeCloseTo(4.8);
    expect(armyStrength(army(u(4)), enemyInfantry, { role: 'attacker', terrain: 'snow' })).toBe(4);
  });

  it('a whole round uses the terrain of the attacked governorate', () => {
    // b's hero stands at highmeadow (its capital) and counts as one infantry: 5 defenders.
    const s = warState({ northharbour: ['a', u(6)], highmeadow: ['b', u(4)] });
    const orders = [ordersOf('a', [move(['northharbour', 'highmeadow'], u(6))])];
    expect(resolveRound(s, orders, [], noLuck, real).battles[0]!.winner).toBe('a');          // plains: 6 against 5
    const snowy = mapWith({ highmeadow: { terrain: 'snow' } });
    expect(resolveRound(s, orders, [], noLuck, snowy).battles[0]!.winner).toBe('b');            // snow: 6 against 6, the defender wins a tie
  });
});

describe('cavalry in swamp and snow', () => {
  // northharbour → highmeadow → saltmere is a valid 2-land cavalry move on the real map (coast, plains, coast).
  const s = warState({ northharbour: ['a', u(0, 0, 3)], highmeadow: ['a', u(1)] });
  const cavalry = mv(['northharbour', 'highmeadow', 'saltmere'], u(0, 0, 2));

  it('a 2-land move fails if any land of the path is swamp or snow', () => {
    expect(checkMove(s, real, 'a', cavalry)).toBeNull();
    for (const terrain of ['swamp', 'snow'] as const) {
      for (const at of ['northharbour', 'highmeadow', 'saltmere']) {
        expect(checkMove(s, mapWith({ [at]: { terrain } }), 'a', cavalry), `${terrain} at ${at}`).toBe('cavalry-terrain');
      }
    }
  });

  it('a 1-land move into swamp or snow is fine', () => {
    const swampy = mapWith({ highmeadow: { terrain: 'swamp' }, riverford: { terrain: 'snow' } });
    expect(checkMove(s, swampy, 'a', mv(['northharbour', 'riverford'], u(0, 0, 2)))).toBeNull();
    expect(checkMove(s, swampy, 'a', mv(['northharbour', 'highmeadow'], u(0, 0, 2)))).toBeNull();
  });
});

describe('a watchtower does not see into a forest', () => {
  function scene(): MatchState {
    const s = warState({ northharbour: ['a', u(3)], riverford: ['b', u(5, 1)], highmeadow: ['b', u(2)] });
    s.governorates['northharbour']!.watchtower = true;
    s.governorates['riverford']!.fort = 1;
    s.governorates['riverford']!.depot = true;
    return s;
  }
  const forest = mapWith({ riverford: { terrain: 'forest' } });

  it('the forest shows only its army size, with its buildings hidden; other neighbours stay seen', () => {
    const v = viewFor(scene(), 'a', forest).state.governorates;
    expect(v['riverford']).toEqual({ owner: 'b', size: 'medium' });
    expect(v['highmeadow']!.units).toEqual(u(2));
    // Without the forest the same watchtower shows everything.
    expect(viewFor(scene(), 'a', real).state.governorates['riverford']!.units).toEqual(u(5, 1));
  });

  it('the owner still sees their own forest exactly', () => {
    expect(viewFor(scene(), 'b', forest).state.governorates['riverford']!.units).toEqual(u(5, 1));
  });

  it('moves and phantom armies from a forest stay hidden', () => {
    const s = scene();
    const orders = [ordersOf('b', [{ type: 'phantom', from: 'riverford', to: 'northharbour' }, move(['riverford', 'wheatmoor'], u(1))])];
    const seen = resultViewFor(resolveRound(s, orders, [], noLuck, forest), s, 'a', forest)
      .revealedOrders.find((o) => o.playerId === 'b')!.orders;
    expect(seen).toEqual([
      { type: 'move', path: ['riverford', 'northharbour'], size: 'large' },
      { type: 'move', path: ['riverford', 'wheatmoor'], size: 'small' },
    ]);
  });

  it('the win chance uses only the size, as if there were no watchtower', () => {
    const s = scene();
    s.governorates['northharbour']!.units = u(9);
    const orders = [move(['northharbour', 'riverford'], u(9))];
    const inForest = orderDetails(s, forest, 'a', orders)[0]!.winChance!;
    expect(orderDetails(s, real, 'a', orders)[0]!.winChance).not.toBeCloseTo(inForest, 3);   // outside a forest the tower shows the real army
    s.governorates['northharbour']!.watchtower = false;
    expect(orderDetails(s, forest, 'a', orders)[0]!.winChance).toBe(inForest);
  });
});

describe('a region of 5 lands', () => {
  it('gives +4 at the end of the round', () => {
    // The Heartlands: 5 lands, values 1 + 3 + 2 + 1 + 1 = 8, income 1 + 4 = 5.
    const heartlands: Record<string, [string, Units]> = { ironcrag: ['a', u(0)], midvale: ['a', u(0)], baywatch: ['a', u(0)], mirefen: ['a', u(0)], dustgate: ['a', u(0)] };
    const attack = (owners: Parameters<typeof warState>[0]) =>
      endRound(warState(owners), T0 + 60_000, real).state.players.find((p) => p.id === 'a')!.attack;
    expect(attack({ ...heartlands })).toBe(10 + 5 + 4);
    const { dustgate: _, ...four } = heartlands;
    expect(attack({ ...four })).toBe(10 + 4);               // 4 of the 5: values 7, income 4, no bonus
  });

  it('the app gets the new numbers', () => {
    const rules = rulesView();
    expect(rules.economy.regionBonus).toEqual({ 3: 2, 4: 3, 5: 4 });
    expect(rules.battle).toMatchObject({ archerForestBonus: 0.25, swampAttack: -0.15, snowDefence: 0.2 });
  });
});
