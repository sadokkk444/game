/** A seeded random number generator: returns 0 <= x < 1. */
export type Rng = () => number;

/** Hashes a text seed (e.g. `${matchId}:${round}`) into a 32-bit number. */
function hashSeed(seed: string): number {
  let h = 2166136261;
  for (let i = 0; i < seed.length; i++) {
    h ^= seed.charCodeAt(i);
    h = Math.imul(h, 16777619);
  }
  return h >>> 0;
}

/**
 * Mulberry32: small, fast and deterministic. The same seed always gives the
 * same sequence, so a round resolves identically in the browser, in tests
 * and on the server.
 */
export function createRng(seed: string): Rng {
  let a = hashSeed(seed);
  return () => {
    a = (a + 0x6d2b79f5) >>> 0;
    let t = a;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

/**
 * The seed for one round of one match. The secret is known only to the server
 * (MatchState.seedSecret), so players cannot compute the round's luck in advance.
 */
export function roundSeed(matchId: string, round: number, seedSecret: string): string {
  return `${matchId}:${round}:${seedSecret}`;
}

/**
 * A shuffled copy (Fisher-Yates). It always draws exactly `length - 1` numbers, so a seed gives the
 * same result on every JavaScript engine. Never shuffle with `sort(() => rng() - 0.5)`: how often the
 * sort compares, and so how many numbers it draws, differs between Node versions.
 */
export function shuffled<T>(list: readonly T[], rng: Rng): T[] {
  const out = [...list];
  for (let i = out.length - 1; i > 0; i--) {
    const j = Math.floor(rng() * (i + 1));
    [out[i], out[j]] = [out[j]!, out[i]!];
  }
  return out;
}
