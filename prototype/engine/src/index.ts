// Public API of the rules engine. The UI imports only from here.
// The engine is pure functions with no UI code (see docs/data-format.md, "Engine functions").
export { createRng, roundSeed } from './rng.ts';
export type { Rng } from './rng.ts';

export type { Battle, BattleSide, HeroId, Terrain, UnitType, Units } from './types.ts';
export { UNIT_TYPES, emptyUnits, subtractUnits, totalUnits } from './units.ts';

export {
  BATTLE,
  armyStrength,
  assaultWinChance,
  proportionalLosses,
  resolveAssault,
  resolveCrossed,
  winChance,
} from './battle.ts';
export type { Army, AssaultInput, AssaultResult, CrossedInput, CrossedResult, Stance } from './battle.ts';
