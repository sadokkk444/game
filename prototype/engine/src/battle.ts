// Battles: docs/design-v0.4.md, "Army and battles".
// Pure functions: the same armies and the same RNG always give the same result.
import type { Rng } from './rng.ts';
import type { Battle, BattleSide, HeroId, Terrain, UnitType, Units } from './types.ts';
import { UNIT_TYPES, emptyUnits, subtractUnits, totalUnits } from './units.ts';

/** Starting values from the design. Change them here, in the design and in docs/decisions.md together. */
export const BATTLE = {
  baseStrength: { infantry: 1, archer: 1.5, cavalry: 2 } as Readonly<Units>,
  beats: { infantry: 'cavalry', archer: 'infantry', cavalry: 'archer' } as Readonly<Record<UnitType, UnitType>>,
  counterBonus: 0.5,        // a unit against the type it beats
  archerFortBonus: 0.5,     // archers defending behind a fort
  cavalryPlainsBonus: 0.25, // cavalry attacking into plains
  fortBonus: [0, 0.35, 0.7] as readonly number[],
  mountainsDefence: 0.3,
  desertAttack: -0.1,
  archerForestBonus: 0.25,  // archers defending in a forest, added to the fort bonus (#111)
  swampAttack: -0.15,       // (#111)
  snowDefence: 0.2,         // (#111)
  korrikAttack: 0.2,
  brakkaDefence: 0.3,
  traitorPenalty: -0.1,
  leaderBonus: 0.1,         // attacking a governorate owned by the leader
  digIn: 0.08,              // defenders whose army stayed home last round (#66)
  luckMin: 0.9,
  luckMax: 1.1,
} as const;

/** An army in one place: its units, and the hero if the hero travels with it. */
export interface Army {
  player: string | null;    // null for a neutral garrison
  units: Units;
  hero?: HeroId;
  weakened?: boolean;       // traitor: −10% strength
}

/**
 * How an army fights:
 * - 'attacker' and 'defender' in an assault on a governorate (fort and terrain apply);
 * - 'field' when two armies meet outside a governorate (crossed attacks, attackers fighting each other).
 */
export interface Stance {
  role: 'attacker' | 'defender' | 'field';
  terrain?: Terrain;        // the attacked governorate's terrain (assault only)
  fort?: number;            // the defender's fort level after Veyra's passive (assault only)
  attacksLeader?: boolean;  // the army is attacking a governorate owned by the leader
  dugIn?: boolean;          // defender only: dug in (no units left and no attack from there last round)
}

/** The hero alone counts as one infantry. */
function fightingUnits(army: Army): Units {
  return army.hero ? { ...army.units, infantry: army.units.infantry + 1 } : army.units;
}

function isEmpty(army: Army): boolean {
  return totalUnits(army.units) === 0 && !army.hero;
}

/**
 * Strength before luck:
 * sum of (units × type factor) × (1 + fort + terrain + hero + other bonuses).
 *
 * Type advantage in mixed armies: each unit gets +50% times the share of the enemy
 * army made of the type it beats (all enemy cavalry → infantry +50%; half → +25%).
 */
export function armyStrength(army: Army, enemy: Army, stance: Stance): number {
  const units = fightingUnits(army);
  const enemyUnits = fightingUnits(enemy);
  const enemyTotal = totalUnits(enemyUnits);
  const fort = stance.fort ?? 0;

  let sum = 0;
  for (const type of UNIT_TYPES) {
    if (units[type] === 0) continue;
    let factor = 1;
    if (enemyTotal > 0) factor += BATTLE.counterBonus * (enemyUnits[BATTLE.beats[type]] / enemyTotal);
    if (type === 'archer' && stance.role === 'defender' && fort > 0) factor += BATTLE.archerFortBonus;
    if (type === 'archer' && stance.role === 'defender' && stance.terrain === 'forest') factor += BATTLE.archerForestBonus;
    if (type === 'cavalry' && stance.role === 'attacker' && stance.terrain === 'plains') factor += BATTLE.cavalryPlainsBonus;
    sum += units[type] * BATTLE.baseStrength[type] * factor;
  }

  let multiplier = 1;
  if (stance.role === 'defender') {
    multiplier += BATTLE.fortBonus[fort] ?? 0;
    if (stance.terrain === 'mountains') multiplier += BATTLE.mountainsDefence;
    if (stance.terrain === 'snow') multiplier += BATTLE.snowDefence;
    if (army.hero === 'brakka') multiplier += BATTLE.brakkaDefence;
    if (stance.dugIn) multiplier += BATTLE.digIn;
  } else {
    if (stance.role === 'attacker' && stance.terrain === 'desert') multiplier += BATTLE.desertAttack;
    if (stance.role === 'attacker' && stance.terrain === 'swamp') multiplier += BATTLE.swampAttack;
    if (army.hero === 'korrik') multiplier += BATTLE.korrikAttack;
    if (stance.attacksLeader) multiplier += BATTLE.leaderBonus;
  }
  if (army.weakened) multiplier += BATTLE.traitorPenalty;

  return sum * Math.max(0, multiplier);
}

function luck(rng: Rng): number {
  return BATTLE.luckMin + (BATTLE.luckMax - BATTLE.luckMin) * rng();
}

/**
 * The winner loses units in proportion to the loser's strength over its own,
 * rounded to whole units. The units lost are spread over the types in proportion
 * to their numbers (largest remainder; cheapest type first on equal remainders).
 * `keep` units are always left (the winner of a battle keeps at least one).
 */
export function proportionalLosses(units: Units, ratio: number, keep = 0): Units {
  const total = totalUnits(units);
  const lose = Math.max(0, Math.min(total - keep, Math.round(total * Math.min(1, Math.max(0, ratio)))));
  const losses = emptyUnits();
  if (lose === 0) return losses;

  const exact = UNIT_TYPES.map((type) => ({ type, value: (units[type] * lose) / total }));
  let given = 0;
  for (const { type, value } of exact) {
    losses[type] = Math.floor(value);
    given += losses[type];
  }
  const byRemainder = [...exact].sort((a, b) => (b.value % 1) - (a.value % 1)); // stable: cheapest first on ties
  for (const { type } of byRemainder) {
    if (given === lose) break;
    if (losses[type] < units[type]) {
      losses[type] += 1;
      given += 1;
    }
  }
  return losses;
}

interface Fight {
  strengths: [number, number];
  winner: 0 | 1;
  losses: [Units, Units];
  survivor: Army;           // the winner with its losses removed
}

/** One fight between two armies. On equal strength the second army (the defender) wins; the winner keeps at least one unit. */
function fight(a: Army, b: Army, stanceA: Stance, stanceB: Stance, rng: Rng): Fight {
  const strengthA = armyStrength(a, b, stanceA) * luck(rng);
  const strengthB = armyStrength(b, a, stanceB) * luck(rng);
  const winner: 0 | 1 = strengthA > strengthB ? 0 : 1;
  const [winArmy, winStrength, loseArmy, loseStrength] =
    winner === 0 ? [a, strengthA, b, strengthB] : [b, strengthB, a, strengthA];

  // The winner always keeps at least one unit, so a won battle never leaves the governorate empty.
  const winnerLosses = proportionalLosses(winArmy.units, winStrength > 0 ? loseStrength / winStrength : 0, 1);
  const loserLosses = { ...loseArmy.units };
  const survivor: Army = { ...winArmy, units: subtractUnits(winArmy.units, winnerLosses) };
  return {
    strengths: [strengthA, strengthB],
    winner,
    losses: winner === 0 ? [winnerLosses, loserLosses] : [loserLosses, winnerLosses],
    survivor,
  };
}

function lossesRecord(entries: Array<[string | null, Units]>): Record<string, Units> {
  const record: Record<string, Units> = {};
  for (const [player, units] of entries) {
    if (player !== null) record[player] = units;
  }
  return record;
}

/** One side of a battle as everyone sees it: its strength with luck, and the units it came with (#106). */
function side(army: Army, strength: number): BattleSide {
  return { player: army.player, strength, units: { ...army.units } };
}

/** A player whose hero was with a defeated army: the hero is wounded and goes back to the capital. */
function woundedIfHero(army: Army): string[] {
  return army.hero && army.player !== null ? [army.player] : [];
}

export interface AssaultInput {
  at: string;
  terrain: Terrain;
  fort: 0 | 1 | 2;
  defender: Army;           // the army in the governorate; player null if neutral
  // Two or more: the attackers fight each other first, in this order. On an exact tie the later one wins,
  // so the round flow (#3) must give a fixed order (never "whoever sent orders first"), and must merge
  // two armies of the same player attacking the same governorate into one army first (max 10 units).
  attackers: Army[];
  leader?: string | null;   // the player with the most governorates at the start of the round
  dugIn?: boolean;          // the defenders are dug in (GovernorateState.dugInRound is this round)
}

export interface AssaultResult {
  battles: Battle[];
  owner: string | null;     // the governorate's owner after the battles
  garrison: Army;           // the army left in the governorate
  fort: 0 | 1 | 2;          // destroyed (0) on capture
  captured: boolean;
  wounded: string[];        // players whose hero was wounded
}

/**
 * Every attack on one governorate in a round.
 * - Several attackers fight each other first (no fort, no terrain); the survivor attacks.
 * - An empty governorate falls to any attack, with no losses.
 * - If the attacker wins, the governorate is captured and its fort destroyed.
 * The one-round protection after a capture is set by the round flow (#3).
 */
export function resolveAssault(input: AssaultInput, rng: Rng): AssaultResult {
  const battles: Battle[] = [];
  const wounded: string[] = [];
  const attackers = input.attackers.filter((army) => !isEmpty(army));
  const keep = (): AssaultResult => ({
    battles, owner: input.defender.player, garrison: input.defender, fort: input.fort, captured: false, wounded,
  });
  if (attackers.length === 0) return keep();

  // Attackers fight each other first.
  let attacker = attackers[0]!;
  for (const next of attackers.slice(1)) {
    const f = fight(attacker, next, { role: 'field' }, { role: 'field' }, rng);
    const loser = f.winner === 0 ? next : attacker;
    battles.push({
      kind: 'attackers',
      at: input.at,
      sides: [side(attacker, f.strengths[0]), side(next, f.strengths[1])],
      winner: f.survivor.player,
      losses: lossesRecord([[attacker.player, f.losses[0]], [next.player, f.losses[1]]]),
      captured: false,
    });
    wounded.push(...woundedIfHero(loser));
    attacker = f.survivor;
  }

  const attacksLeader = input.leader != null && input.defender.player === input.leader;
  const fort = attacker.hero === 'veyra' ? Math.max(0, input.fort - 1) : input.fort;
  const attackStance: Stance = { role: 'attacker', terrain: input.terrain, attacksLeader };
  const defenceStance: Stance = { role: 'defender', terrain: input.terrain, fort, dugIn: input.dugIn === true };

  // An empty governorate falls to any attack.
  if (isEmpty(input.defender) && attacker.player !== null) {
    battles.push({
      kind: 'assault',
      at: input.at,
      sides: [side(attacker, armyStrength(attacker, input.defender, attackStance)), side(input.defender, 0)],
      winner: attacker.player,
      losses: lossesRecord([[attacker.player, emptyUnits()], [input.defender.player, emptyUnits()]]),
      captured: true,
    });
    return { battles, owner: attacker.player, garrison: attacker, fort: 0, captured: true, wounded };
  }

  const f = fight(attacker, input.defender, attackStance, defenceStance, rng);
  const captured = f.winner === 0 && attacker.player !== null;
  battles.push({
    kind: 'assault',
    at: input.at,
    sides: [side(attacker, f.strengths[0]), side(input.defender, f.strengths[1])],
    winner: f.survivor.player,
    losses: lossesRecord([[attacker.player, f.losses[0]], [input.defender.player, f.losses[1]]]),
    captured,
  });
  wounded.push(...woundedIfHero(f.winner === 0 ? input.defender : attacker));

  if (captured) return { battles, owner: attacker.player, garrison: f.survivor, fort: 0, captured, wounded };
  return { battles, owner: input.defender.player, garrison: f.survivor, fort: input.fort, captured: false, wounded };
}

export interface CrossedInput {
  a: Army;                  // moving from aFrom to bFrom
  aFrom: string;
  b: Army;                  // moving from bFrom to aFrom
  bFrom: string;
  leader?: string | null;
}

export interface CrossedResult {
  battle: Battle;
  survivor: 'a' | 'b';
  army: Army;               // the survivor with its losses; it goes on to attack its target
  wounded: string[];
}

/**
 * Crossed attacks: two armies attacking each other across the same border meet on the way
 * and fight before either arrives (no fort, no terrain). On equal strength b wins.
 */
export function resolveCrossed(input: CrossedInput, rng: Rng): CrossedResult {
  const { a, b, leader } = input;
  const stanceA: Stance = { role: 'field', attacksLeader: leader != null && b.player === leader };
  const stanceB: Stance = { role: 'field', attacksLeader: leader != null && a.player === leader };
  const f = fight(a, b, stanceA, stanceB, rng);
  return {
    battle: {
      kind: 'crossed',
      at: input.aFrom,
      from: input.bFrom,
      sides: [side(a, f.strengths[0]), side(b, f.strengths[1])],
      winner: f.survivor.player,
      losses: lossesRecord([[a.player, f.losses[0]], [b.player, f.losses[1]]]),
      captured: false,
    },
    survivor: f.winner === 0 ? 'a' : 'b',
    army: f.survivor,
    wounded: woundedIfHero(f.winner === 0 ? b : a),
  };
}

/**
 * Chance that strength A beats strength B once each is multiplied by its own luck
 * (uniform between 0.9 and 1.1). Equal strength → 0.5.
 */
export function winChance(strengthA: number, strengthB: number): number {
  if (strengthB <= 0) return strengthA > 0 ? 1 : 0;
  if (strengthA <= 0) return 0;
  const { luckMin: lo, luckMax: hi } = BATTLE;
  const ratio = strengthB / strengthA;
  // P(uA > ratio × uB), averaged over uB with the midpoint rule.
  const steps = 2000;
  let total = 0;
  for (let i = 0; i < steps; i++) {
    const uB = lo + ((i + 0.5) / steps) * (hi - lo);
    const p = (hi - ratio * uB) / (hi - lo);
    total += Math.min(1, Math.max(0, p));
  }
  return total / steps;
}

/** The expected win chance shown before confirming an attack (one attacker against the governorate). */
export function assaultWinChance(attacker: Army, input: Omit<AssaultInput, 'attackers'>): number {
  if (isEmpty(input.defender)) return 1;
  const attacksLeader = input.leader != null && input.defender.player === input.leader;
  const fort = attacker.hero === 'veyra' ? Math.max(0, input.fort - 1) : input.fort;
  const a = armyStrength(attacker, input.defender, { role: 'attacker', terrain: input.terrain, attacksLeader });
  const d = armyStrength(input.defender, attacker, { role: 'defender', terrain: input.terrain, fort, dugIn: input.dugIn === true });
  return winChance(a, d);
}
