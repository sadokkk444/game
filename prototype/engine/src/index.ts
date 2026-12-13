// Public API of the rules engine. The UI imports only from here.
// The engine is pure functions with no UI code (see docs/data-format.md, "Engine functions").
export { createRng, roundSeed } from './rng.ts';
export type { Rng } from './rng.ts';
