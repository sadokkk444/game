// Orders are secret and simultaneous (design-v0.5): until the round is revealed, no phone may
// receive anything of another player's orders, in any message (#103).
import { describe, expect, it } from 'vitest';
import type { HeroId, Order, PlayerView } from '@game/engine';
import type { ServerMessage } from '../src/protocol.ts';
import { Phone, questions, setup } from './helpers.ts';

const answerOf = new Map(questions.map((q) => [q.id, q.answer]));

/** Makes a phone answer every question (right or wrong), so the split moves on. Picks are left to the server. */
function answers(p: Phone, right: boolean): Phone {
  const original = p.send.bind(p);
  p.send = (m) => {
    original(m);
    if (m.type === 'question') p.say({ type: 'answer', questionId: m.question.id, value: right ? answerOf.get(m.question.id)! : -1 });
  };
  return p;
}

/** Two people in a 2-seat room (no bots), the match started. */
function twoPeople(heroes: [HeroId, HeroId]) {
  const s = setup();
  const a = answers(s.phone(), true);
  const b = answers(s.phone(), false);
  a.say({ type: 'create-room', name: 'A', mode: 'solo', seats: 2 });
  const code = a.last('joined')!.code;
  b.say({ type: 'join-room', code, name: 'B' });
  a.say({ type: 'pick-hero', hero: heroes[0] });
  b.say({ type: 'pick-hero', hero: heroes[1] });
  a.say({ type: 'start-match' });
  return { ...s, a, b, code };
}

const viewIn = (m: ServerMessage): PlayerView | undefined =>
  m.type === 'view' || m.type === 'match-started' || m.type === 'round-end' ? m.view
    : m.type === 'round-result' ? m.result.view : undefined;

const latestView = (p: Phone): PlayerView | undefined => {
  for (let i = p.inbox.length - 1; i >= 0; i--) {
    const v = viewIn(p.inbox[i]!);
    if (v) return v;
  }
  return undefined;
};

const playerId = (p: Phone) => p.last('joined')!.playerId;

/** Runs the match until `p` plans round 1, and returns p's capital. */
function untilPlanning(clock: ReturnType<typeof setup>['clock'], p: Phone): string {
  expect(clock.runUntil(() => latestView(p)?.state.phase === 'planning')).toBe(true);
  const capital = latestView(p)!.state.players.find((x) => x.id === playerId(p))?.capital;
  expect(capital).toBeDefined();
  return capital!;
}

/** The messages `p` got before the round was revealed (a `reveal` or the round's result). */
function beforeReveal(p: Phone): ServerMessage[] {
  const end = p.inbox.findIndex((m) => m.type === 'reveal' || m.type === 'round-result');
  expect(end).toBeGreaterThan(-1);
  return p.inbox.slice(0, end);
}

/**
 * Everywhere in `messages` that shows something of `owner`'s orders: an order itself (at any depth),
 * an orders list tagged with the owner, the owner's `myOrders`, or the owner's recruits in a view.
 */
function leaks(messages: ServerMessage[], owner: string, orders: Order[], capital: string): string[] {
  const secret = orders.map((o) => JSON.stringify(o));
  const found: string[] = [];
  const walk = (value: unknown, path: string): void => {
    if (typeof value !== 'object' || value === null) return;
    if (secret.includes(JSON.stringify(value))) found.push(`${path}: the order itself`);
    const record = value as Record<string, unknown>;
    if (record['playerId'] === owner && 'orders' in record) found.push(`${path}: ${owner}'s orders`);
    for (const [key, child] of Object.entries(record)) walk(child, `${path}.${key}`);
  };
  messages.forEach((m, i) => {
    walk(m, `#${i} ${m.type}`);
    const view = viewIn(m);
    if (view?.myOrders && view.myOrders.playerId === owner) found.push(`#${i} ${m.type}: ${owner}'s myOrders`);
    const recruiting = view?.state.governorates[capital]?.recruiting;
    if (recruiting && Object.values(recruiting).some((n) => n > 0)) found.push(`#${i} ${m.type}: recruits at ${capital}`);
  });
  return found;
}

describe('secret orders over the network', () => {
  it("a player never receives another player's orders, checks or previews before the reveal", () => {
    const { clock, a, b } = twoPeople(['korrik', 'brakka']);
    const capital = untilPlanning(clock, a);
    const round = latestView(a)!.state.round;
    const orders: Order[] = [
      { type: 'recruit', at: capital, unit: 'infantry', count: 1 },
      { type: 'bonus', to: 'defence' },
    ];
    a.say({ type: 'orders', round, orders });
    a.say({ type: 'preview', round, id: 7, order: { type: 'recruit', at: capital, unit: 'archer', count: 1 } });

    // A's orders reached the server and passed the checks: the test is not empty.
    expect(a.errors()).toEqual([]);
    expect(a.last('orders-checked')).toMatchObject({ round, results: [null, null] });
    expect(a.last('preview-checked')).toMatchObject({ round, id: 7 });

    expect(clock.runUntil(() => b.last('round-result') !== undefined)).toBe(true);
    const seen = beforeReveal(b);
    expect(leaks(seen, playerId(a), orders, capital)).toEqual([]);
    // B sent no orders: every check B got is about B's own (empty) orders, and no preview answer reached B.
    for (const m of seen) if (m.type === 'orders-checked') expect(m.results).toEqual([]);
    expect(seen.filter((m) => m.type === 'preview-checked')).toEqual([]);

    // At the result, B gets an entry for A's orders (shown as the rules allow), and A sees its own.
    const result = b.last('round-result')!.result;
    expect(result.revealedOrders.map((po) => po.playerId)).toContain(playerId(a));
    const mine = a.last('round-result')!.result.revealedOrders.find((po) => po.playerId === playerId(a))!;
    expect(mine.orders).toContainEqual(orders[0]);
  });

  it('after reconnects during planning: the player who ordered gets their orders back, the other still gets nothing', () => {
    const { clock, lobby, a, b, code } = twoPeople(['korrik', 'brakka']);
    const capital = untilPlanning(clock, a);
    const round = latestView(a)!.state.round;
    const orders: Order[] = [{ type: 'recruit', at: capital, unit: 'infantry', count: 1 }];
    a.say({ type: 'orders', round, orders });
    const aId = playerId(a);

    // Each phone drops and comes back on a new connection, still in planning.
    const reconnect = (old: Phone): Phone => {
      const { playerId: id, token } = old.last('joined')!;
      lobby.disconnect(old);
      const back = new Phone(lobby);
      back.say({ type: 'reconnect', code, playerId: id, token });
      expect(back.errors()).toEqual([]);
      return back;
    };
    const aBack = reconnect(a);
    expect(latestView(aBack)?.state.phase).toBe('planning');
    expect(latestView(aBack)?.myOrders).toMatchObject({ playerId: aId, round, orders });
    const bBack = reconnect(b);
    expect(latestView(bBack)?.state.phase).toBe('planning');   // B got a fresh view while A's orders are kept

    expect(clock.runUntil(() => bBack.last('round-result') !== undefined)).toBe(true);
    expect(leaks(b.inbox, aId, orders, capital)).toEqual([]);   // the old connection, closed before the result
    expect(leaks(beforeReveal(bBack), aId, orders, capital)).toEqual([]);
  });
});
