// Forest, swamp and snow, and the bonus for a 5-land region (#111): docs/design-v0.5.md, "Terrain"
// and "Region bonus". Tunisia has none of these, so each test changes a copy of its map.
import { describe, expect, it } from 'vitest';
import {
  armyStrength, buildMap, checkMove, endRound, orderDetails, resolveRound, resultViewFor, rulesView, viewFor,
} from '../src/index.ts';
import type { Army, Governorate, MatchState, Order, RegionId, Terrain, Units } from '../src/index.ts';
import { T0, governorates, map as tunisia, move, noLuck, ordersOf, u, warState } from './helpers.ts';

/** Tunisia's map with some governorates changed. */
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
    // b's hero stands at manouba (its capital) and counts as one infantry: 5 defenders.
    const s = warState({ tunis: ['a', u(6)], manouba: ['b', u(4)] });
    const orders = [ordersOf('a', [move(['tunis', 'manouba'], u(6))])];
    expect(resolveRound(s, orders, [], noLuck, tunisia).battles[0]!.winner).toBe('a');          // plains: 6 against 5
    const snowy = mapWith({ manouba: { terrain: 'snow' } });
    expect(resolveRound(s, orders, [], noLuck, snowy).battles[0]!.winner).toBe('b');            // snow: 6 against 6, the defender wins a tie
  });
});

describe('cavalry in swamp and snow', () => {
  // tunis → manouba → beja is a valid 2-governorate cavalry move on the real map.
  const s = warState({ tunis: ['a', u(0, 0, 3)], manouba: ['a', u(1)] });
  const cavalry = mv(['tunis', 'manouba', 'beja'], u(0, 0, 2));

  it('a 2-land move fails if any land of the path is swamp or snow', () => {
    expect(checkMove(s, tunisia, 'a', cavalry)).toBeNull();
    for (const terrain of ['swamp', 'snow'] as const) {
      for (const at of ['tunis', 'manouba', 'beja']) {
        expect(checkMove(s, mapWith({ [at]: { terrain } }), 'a', cavalry), `${terrain} at ${at}`).toBe('cavalry-terrain');
      }
    }
  });

  it('a 1-land move into swamp or snow is fine', () => {
    const swampy = mapWith({ manouba: { terrain: 'swamp' }, ariana: { terrain: 'snow' } });
    expect(checkMove(s, swampy, 'a', mv(['tunis', 'ariana'], u(0, 0, 2)))).toBeNull();
    expect(checkMove(s, swampy, 'a', mv(['tunis', 'manouba'], u(0, 0, 2)))).toBeNull();
  });
});

describe('a watchtower does not see into a forest', () => {
  function scene(): MatchState {
    const s = warState({ tunis: ['a', u(3)], ariana: ['b', u(5, 1)], manouba: ['b', u(2)] });
    s.governorates['tunis']!.watchtower = true;
    s.governorates['ariana']!.fort = 1;
    s.governorates['ariana']!.depot = true;
    return s;
  }
  const forest = mapWith({ ariana: { terrain: 'forest' } });

  it('the forest shows only its army size, with its buildings hidden; other neighbours stay seen', () => {
    const v = viewFor(scene(), 'a', forest).state.governorates;
    expect(v['ariana']).toEqual({ owner: 'b', size: 'medium' });
    expect(v['manouba']!.units).toEqual(u(2));
    // Without the forest the same watchtower shows everything.
    expect(viewFor(scene(), 'a', tunisia).state.governorates['ariana']!.units).toEqual(u(5, 1));
  });

  it('the owner still sees their own forest exactly', () => {
    expect(viewFor(scene(), 'b', forest).state.governorates['ariana']!.units).toEqual(u(5, 1));
  });

  it('moves and phantom armies from a forest stay hidden', () => {
    const s = scene();
    const orders = [ordersOf('b', [{ type: 'phantom', from: 'ariana', to: 'tunis' }, move(['ariana', 'bizerte'], u(1))])];
    const seen = resultViewFor(resolveRound(s, orders, [], noLuck, forest), s, 'a', forest)
      .revealedOrders.find((o) => o.playerId === 'b')!.orders;
    expect(seen).toEqual([
      { type: 'move', path: ['ariana', 'tunis'], size: 'large' },
      { type: 'move', path: ['ariana', 'bizerte'], size: 'small' },
    ]);
  });

  it('the win chance uses only the size, as if there were no watchtower', () => {
    const s = scene();
    s.governorates['tunis']!.units = u(9);
    const orders = [move(['tunis', 'ariana'], u(9))];
    const inForest = orderDetails(s, forest, 'a', orders)[0]!.winChance!;
    expect(orderDetails(s, tunisia, 'a', orders)[0]!.winChance).not.toBeCloseTo(inForest, 3);   // outside a forest the tower shows the real army
    s.governorates['tunis']!.watchtower = false;
    expect(orderDetails(s, forest, 'a', orders)[0]!.winChance).toBe(inForest);
  });
});

describe('a region of 5 lands', () => {
  it('gives +4 at the end of the round', () => {
    // zaghouan joins Greater Tunis: 5 governorates, values 3 + 3 + 3 + 2 + 1 = 12, income 1 + 6 = 7.
    const five = mapWith({ zaghouan: { region: 'greater-tunis' } });
    const s = warState({ tunis: ['a', u(0)], ariana: ['a', u(0)], 'ben-arous': ['a', u(0)], manouba: ['a', u(0)], zaghouan: ['a', u(0)] });
    const attack = (m: typeof five) => endRound(JSON.parse(JSON.stringify(s)) as MatchState, T0 + 60_000, m).state.players.find((p) => p.id === 'a')!.attack;
    expect(attack(five)).toBe(10 + 7 + 4);
    expect(attack(tunisia)).toBe(10 + 7 + 3);                // the real map: Greater Tunis has 4
  });

  it('the app gets the new numbers', () => {
    const rules = rulesView();
    expect(rules.economy.regionBonus).toEqual({ 3: 2, 4: 3, 5: 4 });
    expect(rules.battle).toMatchObject({ archerForestBonus: 0.25, swampAttack: -0.15, snowDefence: 0.2 });
  });
});
