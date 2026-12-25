import { describe, expect, it } from 'vitest';
import {
  armyStrength,
  assaultWinChance,
  createRng,
  proportionalLosses,
  resolveAssault,
  resolveCrossed,
  winChance,
} from '../src/index.ts';
import type { Army, AssaultInput, Battle, Stance, Units } from '../src/index.ts';

const u = (infantry = 0, archer = 0, cavalry = 0): Units => ({ infantry, archer, cavalry });
const army = (player: string | null, units: Units, extra: Partial<Army> = {}): Army => ({ player, units, ...extra });
/** Luck exactly 1.0 for every side. */
const noLuck = () => 0.5;

const attack: Stance = { role: 'attacker', terrain: 'coast' };
const defend: Stance = { role: 'defender', terrain: 'coast', fort: 0 };
const enemyInfantry = army('e', u(1));

const assault = (over: Partial<AssaultInput>): AssaultInput => ({
  at: 'shadowcrest',
  terrain: 'coast',
  fort: 0,
  defender: army('d', u(2)),
  attackers: [army('a', u(4))],
  ...over,
});

describe('strength: units', () => {
  it('uses base strength 1 / 1.5 / 2', () => {
    const enemy = army('e', u(0, 0, 0), { hero: 'mirell' }); // one infantry: no type advantage for infantry or cavalry
    expect(armyStrength(army('p', u(2)), enemy, attack)).toBe(2);
    expect(armyStrength(army('p', u(0, 0, 2)), enemy, attack)).toBe(4);
    expect(armyStrength(army('p', u(0, 2)), army('e', u(0, 1)), attack)).toBe(3);
  });

  it('gives +50% against the type a unit beats', () => {
    expect(armyStrength(army('p', u(2)), army('e', u(0, 0, 2)), attack)).toBe(3);     // infantry beat cavalry
    expect(armyStrength(army('p', u(0, 2)), army('e', u(2)), attack)).toBe(4.5);      // archers beat infantry
    expect(armyStrength(army('p', u(0, 0, 2)), army('e', u(0, 2)), attack)).toBe(6);  // cavalry beat archers
  });

  it('scales the advantage by the share of the enemy army it applies to', () => {
    expect(armyStrength(army('p', u(2)), army('e', u(1, 0, 1)), attack)).toBe(2.5);
  });

  it('gives archers +50% when defending behind a fort', () => {
    const archers = army('p', u(0, 2));
    const attackers = army('e', u(0, 2));
    expect(armyStrength(archers, attackers, { role: 'defender', terrain: 'coast', fort: 1 })).toBeCloseTo(2 * 1.5 * 1.5 * 1.35);
    expect(armyStrength(archers, attackers, { role: 'defender', terrain: 'coast', fort: 0 })).toBe(3);
  });

  it('counts the hero as one infantry', () => {
    expect(armyStrength(army('p', u(0), { hero: 'mirell' }), enemyInfantry, defend)).toBe(1);
    expect(armyStrength(army('p', u(2), { hero: 'mirell' }), enemyInfantry, defend)).toBe(3);
  });
});

describe('strength: fort and terrain', () => {
  const four = army('p', u(4));
  it('gives the defender +35% for a level-1 fort and +70% for level 2', () => {
    expect(armyStrength(four, enemyInfantry, { ...defend, fort: 1 })).toBeCloseTo(5.4);
    expect(armyStrength(four, enemyInfantry, { ...defend, fort: 2 })).toBeCloseTo(6.8);
  });

  it('gives +30% defence in mountains', () => {
    expect(armyStrength(four, enemyInfantry, { role: 'defender', terrain: 'mountains', fort: 0 })).toBeCloseTo(5.2);
    expect(armyStrength(four, enemyInfantry, { role: 'attacker', terrain: 'mountains' })).toBe(4);
  });

  it('gives the attacker −10% in the desert', () => {
    expect(armyStrength(four, enemyInfantry, { role: 'attacker', terrain: 'desert' })).toBeCloseTo(3.6);
    expect(armyStrength(four, enemyInfantry, { role: 'defender', terrain: 'desert', fort: 0 })).toBe(4);
  });

  it('gives cavalry +25% when attacking into plains', () => {
    const cavalry = army('p', u(0, 0, 2));
    const enemy = army('e', u(2));
    expect(armyStrength(cavalry, enemy, { role: 'attacker', terrain: 'plains' })).toBe(5);
    expect(armyStrength(cavalry, enemy, { role: 'defender', terrain: 'plains', fort: 0 })).toBe(4);
  });

  it('has no effect on the coast', () => {
    expect(armyStrength(four, enemyInfantry, attack)).toBe(4);
    expect(armyStrength(four, enemyInfantry, defend)).toBe(4);
  });
});

describe('strength: heroes and other bonuses', () => {
  it('Korrik: +20% when attacking only', () => {
    const korrik = army('p', u(4), { hero: 'korrik' });
    expect(armyStrength(korrik, enemyInfantry, attack)).toBeCloseTo(6);
    expect(armyStrength(korrik, enemyInfantry, defend)).toBe(5);
  });

  it('Brakka: +30% when defending only', () => {
    const brakka = army('p', u(4), { hero: 'brakka' });
    expect(armyStrength(brakka, enemyInfantry, defend)).toBeCloseTo(6.5);
    expect(armyStrength(brakka, enemyInfantry, attack)).toBe(5);
  });

  it('Veyra: her army ignores one fort level', () => {
    const withVeyra = resolveAssault(assault({ fort: 2, defender: army('d', u(4)), attackers: [army('a', u(3), { hero: 'veyra' })] }), noLuck);
    const without = resolveAssault(assault({ fort: 2, defender: army('d', u(4)), attackers: [army('a', u(4))] }), noLuck);
    expect(withVeyra.battles[0]!.sides[1]!.strength).toBeCloseTo(5.4);  // as fort 1
    expect(without.battles[0]!.sides[1]!.strength).toBeCloseTo(6.8);    // fort 2
  });

  it('Veyra against a level-1 fort also removes the archers\' fort bonus', () => {
    const archers = army('d', u(0, 2));
    const r = resolveAssault(assault({ fort: 1, defender: archers, attackers: [army('a', u(3), { hero: 'veyra' })] }), noLuck);
    expect(r.battles[0]!.sides[1]!.strength).toBe(4.5);
  });

  it('a traitor loses 10% strength', () => {
    expect(armyStrength(army('p', u(10), { weakened: true }), enemyInfantry, attack)).toBeCloseTo(9);
  });

  it('attacking the leader gives +10%', () => {
    expect(armyStrength(army('p', u(10)), enemyInfantry, { ...attack, attacksLeader: true })).toBeCloseTo(11);
    const r = resolveAssault(assault({ leader: 'd', defender: army('d', u(5)), attackers: [army('a', u(5))] }), noLuck);
    expect(r.battles[0]!.sides[0]!.strength).toBeCloseTo(5.5);
    expect(r.captured).toBe(true);
  });
});

describe('luck', () => {
  it('multiplies each side by 0.9 to 1.1', () => {
    const seq = [0, 0.999999];
    let i = 0;
    const r = resolveAssault(assault({ defender: army('d', u(5)), attackers: [army('a', u(5))] }), () => seq[i++]!);
    expect(r.battles[0]!.sides[0]!.strength).toBeCloseTo(4.5);
    expect(r.battles[0]!.sides[1]!.strength).toBeCloseTo(5.5);
  });

  it('gives the same result for the same seed', () => {
    const input = assault({ defender: army('d', u(3, 2)), attackers: [army('a', u(2, 1, 2))] });
    expect(resolveAssault(input, createRng('m:1'))).toEqual(resolveAssault(input, createRng('m:1')));
  });
});

describe('losses', () => {
  it('spreads the winner\'s losses over unit types in proportion', () => {
    expect(proportionalLosses(u(3, 2), 0.5)).toEqual(u(2, 1));
    expect(proportionalLosses(u(4, 4, 2), 0.5)).toEqual(u(2, 2, 1));
    expect(proportionalLosses(u(3, 2), 0)).toEqual(u(0, 0));
    expect(proportionalLosses(u(3, 2), 1)).toEqual(u(3, 2));
    expect(proportionalLosses(u(3, 2), 1, 1)).toEqual(u(2, 2));
  });

  it('the winner always keeps at least one unit (5 against 5, 2,000 seeds)', () => {
    let captures = 0;
    for (let seed = 0; seed < 2000; seed++) {
      const r = resolveAssault(assault({ defender: army('d', u(5)), attackers: [army('a', u(5))] }), createRng(`even:${seed}`));
      if (r.captured) captures++;
      expect(r.garrison.units.infantry).toBeGreaterThanOrEqual(1);
    }
    expect(captures).toBeGreaterThan(800);
    expect(captures).toBeLessThan(1200);
  });

  it('on equal strength the defender wins and keeps one unit', () => {
    const r = resolveAssault(assault({ defender: army('d', u(5)), attackers: [army('a', u(5))] }), noLuck);
    expect(r.owner).toBe('d');
    expect(r.garrison.units).toEqual(u(1));
  });

  it('the winner loses in proportion to the loser\'s strength; the loser loses everything', () => {
    const r = resolveAssault(assault({ fort: 1, defender: army('d', u(5)), attackers: [army('a', u(10))] }), noLuck);
    const battle = r.battles[0]!;
    expect(battle.winner).toBe('a');
    expect(battle.losses['a']).toEqual(u(7));   // 10 × 6.75 / 10, rounded
    expect(battle.losses['d']).toEqual(u(5));
    expect(r.garrison.units).toEqual(u(3));
  });
});

describe('capture', () => {
  it('a winning attacker takes the governorate and destroys the fort', () => {
    const r = resolveAssault(assault({ fort: 2, defender: army('d', u(1)), attackers: [army('a', u(8))] }), noLuck);
    expect(r.captured).toBe(true);
    expect(r.owner).toBe('a');
    expect(r.fort).toBe(0);
    expect(r.garrison.player).toBe('a');
  });

  it('a winning defender keeps the governorate and its fort', () => {
    const r = resolveAssault(assault({ fort: 2, defender: army('d', u(6)), attackers: [army('a', u(3))] }), noLuck);
    expect(r.captured).toBe(false);
    expect(r.owner).toBe('d');
    expect(r.fort).toBe(2);
    expect(r.garrison.units).toEqual(u(4));     // 6 − round(6 × 3 / 9)
  });

  it('equal strength: the defender wins', () => {
    const r = resolveAssault(assault({ defender: army('d', u(5)), attackers: [army('a', u(5))] }), noLuck);
    expect(r.captured).toBe(false);
    expect(r.owner).toBe('d');
  });

  it('a neutral garrison can be captured and is not listed in losses', () => {
    const r = resolveAssault(assault({ defender: army(null, u(2)), attackers: [army('a', u(4))] }), noLuck);
    expect(r.owner).toBe('a');
    expect(Object.keys(r.battles[0]!.losses)).toEqual(['a']);
  });
});

describe('special cases', () => {
  it('an empty governorate falls to any attack, with no losses', () => {
    const r = resolveAssault(assault({ fort: 2, defender: army('d', u(0)), attackers: [army('a', u(1))] }), noLuck);
    expect(r.captured).toBe(true);
    expect(r.owner).toBe('a');
    expect(r.fort).toBe(0);
    expect(r.garrison.units).toEqual(u(1));
    expect(r.battles[0]!.losses['a']).toEqual(u(0));
  });

  it('a governorate defended by a hero alone is not empty', () => {
    const r = resolveAssault(assault({ defender: army('d', u(0), { hero: 'brakka' }), attackers: [army('a', u(1))] }), noLuck);
    expect(r.captured).toBe(false);
  });

  it('double attack: the attackers fight each other first, the survivor attacks', () => {
    const r = resolveAssault(assault({ defender: army('d', u(2)), attackers: [army('a', u(6)), army('b', u(3))] }), noLuck);
    expect(r.battles.map((b) => b.kind)).toEqual(['attackers', 'assault']);
    expect(r.battles[0]!.winner).toBe('a');
    expect(r.battles[0]!.losses['a']).toEqual(u(3));   // 6 × 3/6
    expect(r.battles[0]!.losses['b']).toEqual(u(3));
    expect(r.owner).toBe('a');
    expect(r.garrison.units).toEqual(u(1));            // 3 − round(3 × 2/3)
  });

  it('double attack: no fort or terrain in the fight between attackers', () => {
    const r = resolveAssault(assault({ terrain: 'mountains', fort: 2, defender: army('d', u(1)), attackers: [army('a', u(4)), army('b', u(4))] }), noLuck);
    expect(r.battles[0]!.sides.map((s) => s.strength)).toEqual([4, 4]);
    expect(r.battles[0]!.winner).toBe('b');            // equal: the second attacker wins
  });

  it('crossed attacks: the armies meet on the border, the survivor goes on', () => {
    const r = resolveCrossed({ a: army('a', u(6)), aFrom: 'greystone', b: army('b', u(2)), bFrom: 'shadowcrest' }, noLuck);
    expect(r.battle.kind).toBe('crossed');
    expect(r.battle.at).toBe('greystone');
    expect(r.battle.from).toBe('shadowcrest');
    expect(r.survivor).toBe('a');
    expect(r.army.units).toEqual(u(4));                // 6 − round(6 × 2/6)
    expect(r.battle.losses['b']).toEqual(u(2));
  });

  it('crossed attacks: attacking the leader gives +10%', () => {
    const even = { a: army('a', u(5)), aFrom: 'x', b: army('b', u(5)), bFrom: 'y' };
    expect(resolveCrossed(even, noLuck).survivor).toBe('b');
    expect(resolveCrossed({ ...even, leader: 'b' }, noLuck).survivor).toBe('a');
  });
});

describe('the units of each side (#106)', () => {
  const units = (r: { battles: Battle[] }) => r.battles.map((b) => b.sides.map((s) => s.units));

  it('an attack gives the units of each type on both sides, as they were before the losses', () => {
    const r = resolveAssault(assault({ defender: army('d', u(2, 1)), attackers: [army('a', u(4, 2, 3))] }), noLuck);
    expect(units(r)).toEqual([[u(4, 2, 3), u(2, 1)]]);
    expect(r.battles[0]!.losses['d']).toEqual(u(2, 1));        // the loser loses them all
    expect(r.captured).toBe(true);
  });

  it('what is left after the battle is the units less the losses', () => {
    const r = resolveAssault(assault({ fort: 1, defender: army('d', u(5)), attackers: [army('a', u(6, 2, 2))] }), noLuck);
    const [attacker] = r.battles[0]!.sides;
    const losses = r.battles[0]!.losses['a']!;
    for (const type of ['infantry', 'archer', 'cavalry'] as const) {
      expect(attacker!.units[type] - losses[type]).toBe(r.garrison.units[type]);
    }
  });

  it('a neutral garrison has its units too, though it is not listed in the losses', () => {
    const r = resolveAssault(assault({ defender: army(null, u(2)), attackers: [army('a', u(4))] }), noLuck);
    expect(units(r)).toEqual([[u(4), u(2)]]);
  });

  it('the hero is not counted: a hero alone gives 0 of each', () => {
    const r = resolveAssault(assault({
      defender: army('d', u(0), { hero: 'brakka' }), attackers: [army('a', u(3), { hero: 'mirell' })],
    }), noLuck);
    expect(units(r)).toEqual([[u(3), u(0)]]);
    expect(r.battles[0]!.sides[1]!.strength).toBeGreaterThan(0);
  });

  it('an empty governorate: the attacker\'s units against none', () => {
    const r = resolveAssault(assault({ defender: army('d', u(0)), attackers: [army('a', u(1, 0, 2))] }), noLuck);
    expect(units(r)).toEqual([[u(1, 0, 2), u(0)]]);
  });

  it('two attackers: the second battle has only the survivors of the first', () => {
    const r = resolveAssault(assault({ defender: army('d', u(2)), attackers: [army('a', u(6)), army('b', u(3))] }), noLuck);
    expect(units(r)).toEqual([[u(6), u(3)], [u(3), u(2)]]);    // a lost 3 of its 6 against b
  });

  it('crossed attacks give both armies', () => {
    const r = resolveCrossed({
      a: army('a', u(6, 1)), aFrom: 'greystone', b: army('b', u(2, 0, 1)), bFrom: 'shadowcrest',
    }, noLuck);
    expect(r.battle.sides.map((s) => s.units)).toEqual([u(6, 1), u(2, 0, 1)]);
  });

  it('they are copies: changing an army later does not change the battle shown', () => {
    const input = assault({ defender: army('d', u(6)), attackers: [army('a', u(1))] });
    const r = resolveAssault(input, noLuck);
    input.defender.units.infantry = 99;
    r.garrison.units.infantry = 50;
    expect(units(r)).toEqual([[u(1), u(6)]]);
  });
});

describe('heroes in defeat', () => {
  it('the hero of a defeated attacking army is wounded', () => {
    const r = resolveAssault(assault({ defender: army('d', u(8)), attackers: [army('a', u(1), { hero: 'korrik' })] }), noLuck);
    expect(r.wounded).toEqual(['a']);
  });

  it('the hero of a defeated defending army is wounded', () => {
    const r = resolveAssault(assault({ defender: army('d', u(1), { hero: 'mirell' }), attackers: [army('a', u(8))] }), noLuck);
    expect(r.wounded).toEqual(['d']);
  });

  it('the hero of an attacker beaten by another attacker is wounded', () => {
    const r = resolveAssault(assault({ attackers: [army('a', u(8)), army('b', u(1), { hero: 'tivor' })] }), noLuck);
    expect(r.wounded).toContain('b');
  });

  it('a winning hero is not wounded', () => {
    const r = resolveAssault(assault({ defender: army('d', u(1)), attackers: [army('a', u(8), { hero: 'korrik' })] }), noLuck);
    expect(r.wounded).toEqual([]);
    expect(r.garrison.hero).toBe('korrik');
  });
});

describe('expected win chance', () => {
  it('is 50% for equal strength', () => {
    expect(winChance(5, 5)).toBeCloseTo(0.5, 3);
  });

  it('is certain beyond what luck can change', () => {
    expect(winChance(10, 5)).toBe(1);
    expect(winChance(5, 10)).toBe(0);
  });

  it('grows with the attacker\'s strength', () => {
    const chances = [4.6, 4.8, 5, 5.2, 5.4].map((a) => winChance(a, 5));
    for (let i = 1; i < chances.length; i++) expect(chances[i]!).toBeGreaterThan(chances[i - 1]!);
  });

  it('matches how often the attacker actually wins', () => {
    // A close fight: 5 against 5, attacker +10% for attacking the leader.
    const input = assault({ defender: army('d', u(5)), leader: 'd' });
    const attacker = army('a', u(5));
    const expected = assaultWinChance(attacker, input);
    const rng = createRng('sim');
    let wins = 0;
    const runs = 4000;
    for (let i = 0; i < runs; i++) {
      if (resolveAssault({ ...input, attackers: [attacker] }, rng).captured) wins++;
    }
    expect(expected).toBeGreaterThan(0.05);
    expect(expected).toBeLessThan(0.95);
    expect(wins / runs).toBeCloseTo(expected, 1);
  });

  it('is 100% against an empty governorate', () => {
    expect(assaultWinChance(army('a', u(1)), assault({ defender: army('d', u(0)) }))).toBe(1);
  });
});
