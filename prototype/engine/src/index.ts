// Public API of the rules engine. The UI imports only from here.
// The engine is pure functions with no UI code (see docs/data-format.md, "Engine functions").
export { createRng, roundSeed } from './rng.ts';
export type { Rng } from './rng.ts';

export type {
  Answer, Battle, BattleSide, Governorate, GovernorateState, HeroId, MatchEvent, MatchState, Order, Phase,
  Player, PlayerOrders, Question, Redirect, RegionId, Resource, RoundResult, Team, Terrain, Theme, UnitType, Units,
} from './types.ts';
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

export {
  ROUND_QUESTION,
  RuleError,
  START,
  TIMING,
  autoPick,
  beginRoundQuestion,
  beginSplitQuestion,
  buildMap,
  correctPlayers,
  createMatch,
  endRoundQuestion,
  endSplitQuestion,
  isCorrect,
  isGreatWar,
  isPhaseOver,
  ownedBy,
  pickGovernorate,
  rankAnswers,
  startWar,
} from './match.ts';
export type { GameMap, MatchSetup, PlayerSetup } from './match.ts';

export { ARMY, checkMove, checkOrders, endRound, leaderOf, resolveRound, standings } from './round.ts';
export type { MoveError, Standing } from './round.ts';
