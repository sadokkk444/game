// Public API of the rules engine. The UI imports only from here.
// The engine is pure functions with no UI code (see docs/data-format.md, "Engine functions").
export { createRng, roundSeed, shuffled } from './rng.ts';
export type { Rng } from './rng.ts';

export type {
  Answer, ArmySize, GovernorateView, MatchStateView, PlayerSummary, PlayerView, RoundResultView, SeenMove, SeenOrder, SeenOrders,
  Battle, BattleSide, Governorate, GovernorateState, HeroId, MatchEvent, MatchState, Order, Pact, PactOffer, Phase,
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
  autoPick, pickableGovernorates, questionMs,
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

export { ARMY, checkMove, checkOrders, checkRedirect, endRound, leaderOf, resolveRound, standings } from './round.ts';
export type { MoveError, OrderError, Standing } from './round.ts';

export {
  ECONOMY, applyEconomyOrders, attackIncome, buildingCost, checkEconomyOrder, completedRegions, emptyQueue, endRoundEconomy, payUpkeep,
} from './economy.ts';
export type { Building, EconomyError, Queued } from './economy.ts';

export { armySize, resultViewFor, revealedFor, viewFor, visibleGovernorates } from './view.ts';

export { defenceAsSeen, orderDetails, planningOptions, previewOrder, redirectOptions, rulesView } from './planning.ts';
export type {
  GovernorateOptions, OrderDetail, PlanningOptions, RedirectOption, RulesView, SpellOption, Target,
} from './planning.ts';

export {
  FRIENDS, canSign, checkFriendOrder, isAlly, isTraitor, noNewPacts, pactBetween, unitsCost,
} from './friends.ts';
export type { FriendError } from './friends.ts';

export { BOT, BOT_LEVELS, BOT_STYLES, STYLE, botAnswer, botCapital, botOrders, botPick } from './bot.ts';
export type { BotAnswer, BotLevel, BotStyle } from './bot.ts';

export { RUNNER, runMatch } from './runner.ts';
export type { MatchRun, RunnerSetup } from './runner.ts';

export { HEROES, SIMULATION, buildReport, flagsFor, formatReport, simulate, summarize } from './simulate.ts';
export type { GroupStats, MatchSummary, SeatSummary, SimulationOptions, SimulationReport } from './simulate.ts';
