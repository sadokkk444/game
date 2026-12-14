// Time for the server: the real clock in production, a fake one in tests so a 20-minute match runs in milliseconds.

export interface Clock {
  now(): number;
  /** Runs `fn` after `ms`. Returns a function that cancels it. */
  after(ms: number, fn: () => void): () => void;
}

export const realClock: Clock = {
  now: () => Date.now(),
  after(ms, fn) {
    const handle = setTimeout(fn, Math.max(0, ms));
    return () => clearTimeout(handle);
  },
};

/** A clock that only moves when told to. Timers run in time order, then in the order they were set. */
export class FakeClock implements Clock {
  private time: number;
  private timers: { at: number; seq: number; fn: () => void }[] = [];
  private seq = 0;

  constructor(start = 1_000_000) {
    this.time = start;
  }

  now(): number {
    return this.time;
  }

  after(ms: number, fn: () => void): () => void {
    const timer = { at: this.time + Math.max(0, ms), seq: this.seq++, fn };
    this.timers.push(timer);
    return () => { this.timers = this.timers.filter((t) => t !== timer); };
  }

  /** Moves time forward by `ms`, running every timer that comes due on the way. */
  advance(ms: number): void {
    const end = this.time + ms;
    for (;;) {
      const next = this.nextTimer();
      if (!next || next.at > end) break;
      this.timers = this.timers.filter((t) => t !== next);
      this.time = next.at;
      next.fn();
    }
    this.time = end;
  }

  /** Runs timers until `done()` is true or `maxMs` have passed. Returns whether `done()` became true. */
  runUntil(done: () => boolean, maxMs = 60 * 60_000): boolean {
    const end = this.time + maxMs;
    while (!done()) {
      const next = this.nextTimer();
      if (!next || next.at > end) return false;
      this.advance(next.at - this.time);
    }
    return true;
  }

  pending(): number {
    return this.timers.length;
  }

  private nextTimer() {
    let best: (typeof this.timers)[number] | undefined;
    for (const t of this.timers) if (!best || t.at < best.at || (t.at === best.at && t.seq < best.seq)) best = t;
    return best;
  }
}
