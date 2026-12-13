import { describe, expect, it } from 'vitest';
import { createRng, roundSeed } from '../src/index.ts';

describe('createRng', () => {
  it('gives the same sequence for the same seed', () => {
    const a = createRng('match-1:3');
    const b = createRng('match-1:3');
    const seqA = Array.from({ length: 5 }, a);
    const seqB = Array.from({ length: 5 }, b);
    expect(seqA).toEqual(seqB);
  });

  it('gives a different sequence for a different round', () => {
    const a = createRng(roundSeed('match-1', 3, 'secret'));
    const b = createRng(roundSeed('match-1', 4, 'secret'));
    expect(a()).not.toBe(b());
  });

  it('depends on the server secret', () => {
    expect(roundSeed('match-1', 3, 'x')).not.toBe(roundSeed('match-1', 3, 'y'));
    expect(createRng(roundSeed('match-1', 3, 'x'))()).not.toBe(createRng(roundSeed('match-1', 3, 'y'))());
  });

  it('stays within 0 <= x < 1', () => {
    const rng = createRng('range');
    for (let i = 0; i < 10_000; i++) {
      const x = rng();
      expect(x).toBeGreaterThanOrEqual(0);
      expect(x).toBeLessThan(1);
    }
  });
});
