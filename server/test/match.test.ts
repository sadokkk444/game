import { describe, expect, it } from 'vitest';
import { TIMING } from '@game/engine';
import type { HeroId, PlayerView } from '@game/engine';
import { ROOMS } from '../src/rooms.ts';
import { governorates, questions, setup, type Phone } from './helpers.ts';

const answerOf = new Map(questions.map((q) => [q.id, q.answer]));
const neighbours = new Map(governorates.map((g) => [g.id, g.neighbours]));

/** A room with `people` persons (heroes in order) and bots in the other seats, started. */
function started(heroes: HeroId[], seats = 4) {
  const s = setup();
  const phones = heroes.map(() => s.phone());
  phones[0]!.say({ type: 'create-room', name: 'P1', mode: 'solo', seats });
  const code = phones[0]!.last('joined')!.code;
  phones.slice(1).forEach((p, i) => p.say({ type: 'join-room', code, name: `P${i + 2}` }));
  phones.forEach((p, i) => p.say({ type: 'pick-hero', hero: heroes[i]! }));
  phones[0]!.say({ type: 'start-match' });
  return { ...s, phones, code };
}

const over = (p: Phone) => p.last('match-over') !== undefined;
const lastView = (p: Phone): PlayerView => {
  for (let i = p.inbox.length - 1; i >= 0; i--) {
    const m = p.inbox[i]!;
    if (m.type === 'view' || m.type === 'match-started' || m.type === 'round-end') return m.view;
    if (m.type === 'round-result') return m.result.view;
  }
  throw new Error('no view yet');
};

/** Makes a phone play like a person: right answers, its picks, a capital, one recruit a round. */
function playWell(p: Phone, answerIf: (n: number) => boolean = () => true): void {
  const me = p.last('joined')!.playerId;
  const original = p.send.bind(p);
  let asked = 0;
  p.send = (m) => {
    original(m);
    if (m.type === 'question' && answerIf(asked++)) {
      p.say({ type: 'answer', questionId: m.question.id, value: answerOf.get(m.question.id)! });
    }
    if (m.type === 'view' && m.view.state.phase === 'split' && m.view.state.split?.pickOrder[0] === me) {
      const govs = m.view.state.governorates;
      const free = Object.keys(govs).filter((id) => govs[id]!.owner === null);
      const mine = Object.keys(govs).filter((id) => govs[id]!.owner === me);
      const touching = free.filter((id) => neighbours.get(id)!.some((n) => mine.includes(n)));
      p.say({ type: 'pick', at: (mine.length > 0 && touching.length > 0 ? touching : free)[0]! });
    }
    if (m.type === 'view' && m.view.state.phase === 'capital') {
      const govs = m.view.state.governorates;
      const mine = Object.keys(govs).filter((id) => govs[id]!.owner === me);
      if (mine[0]) p.say({ type: 'capital', at: mine[0] });
    }
    if (m.type === 'view' && m.view.state.phase === 'planning' && !m.view.myOrders) {
      const capital = m.view.state.players.find((x) => x.id === me)?.capital;
      if (capital) p.say({ type: 'orders', round: m.view.state.round, orders: [{ type: 'recruit', at: capital, unit: 'infantry', count: 1 }] });
    }
  };
}

describe('a whole match over the network', () => {
  it('a person who does nothing still gets a full match: auto picks, a capital, about 15 rounds, results', () => {
    const { phones, clock } = started(['veyra']);
    const [p] = phones as [Phone];
    expect(clock.runUntil(() => over(p))).toBe(true);
    expect(p.errors()).toEqual([]);
    const rounds = p.all('round-result').length;
    expect(rounds).toBeGreaterThanOrEqual(10);
    expect(p.all('round-end')).toHaveLength(rounds);
    expect(p.all('question').filter((q) => q.phase === 'round')).toHaveLength(rounds);
    const result = p.last('match-over')!;
    expect(result.ranking).toHaveLength(4);
    expect(result.ranking[0]!.player).toBe(result.winner);
    expect(clock.pending()).toBe(0);
  });

  it('phones never receive the answer before the question closes, nor the secret seed', () => {
    const { phones, clock } = started(['veyra']);
    const [p] = phones as [Phone];
    clock.runUntil(() => over(p));
    for (const q of p.all('question')) {
      expect(q.question).not.toHaveProperty('answer');
      expect(q.question).not.toHaveProperty('source');
    }
    expect(JSON.stringify(p.inbox)).not.toContain('seedSecret');
  });

  it('a person who plays: picks in turn, chooses a capital, answers right, sends orders that pass the checks', () => {
    const { phones, clock } = started(['korrik']);
    const [p] = phones as [Phone];
    playWell(p);
    clock.runUntil(() => p.last('round-result') !== undefined);
    expect(p.errors()).toEqual([]);
    const view = lastView(p);
    const me = view.state.players.find((x) => x.id === 'p1')!;
    expect(me.capital).toBeDefined();
    expect(p.last('orders-checked')).toMatchObject({ round: 1, results: [null] });
    expect(p.all('question-result').filter((r) => r.correct.includes('p1')).length).toBeGreaterThan(5);
    clock.runUntil(() => over(p));
    expect(p.errors()).toEqual([]);
  });

  it('a split question ends as soon as everyone has answered', () => {
    const { phones, clock } = started(['veyra'], 2);
    const [p] = phones as [Phone];
    const q = p.last('question')!;
    p.say({ type: 'answer', questionId: q.question.id, value: answerOf.get(q.question.id)! });
    clock.runUntil(() => p.last('question-result') !== undefined);
    expect(clock.now()).toBeLessThan(q.endsAt);   // the bot answered early too: no waiting for the time limit
  });
});

describe('actions out of turn', () => {
  it('are refused with a code', () => {
    const { phones, clock } = started(['veyra'], 2);
    const [p] = phones as [Phone];
    const q = p.last('question')!;
    p.say({ type: 'answer', questionId: q.question.id, value: 0 });
    p.say({ type: 'answer', questionId: q.question.id, value: 1 });
    p.say({ type: 'answer', questionId: 'nope', value: 1 });
    p.say({ type: 'capital', at: 'northharbour' });
    p.say({ type: 'orders', round: 1, orders: [] });
    expect(p.errors()).toEqual(['already-answered', 'wrong-phase', 'wrong-phase', 'wrong-phase']);
    p.clear();
    // When the bot picks, p1 may not.
    clock.runUntil(() => p.last('view')?.view.state.split?.pickOrder[0] === 'p2');
    p.say({ type: 'pick', at: 'northharbour' });
    expect(p.errors()).toEqual(['not-your-turn']);
  });

  it('a governorate that may not be picked, and a capital the player does not own', () => {
    const { phones, clock } = started(['veyra'], 2);
    const [p] = phones as [Phone];
    let picked = false;
    clock.runUntil(() => {
      const v = p.last('view')?.view;
      if (!picked && v?.state.split?.pickOrder[0] === 'p1') {
        const taken = Object.keys(v.state.governorates).find((id) => v.state.governorates[id]!.owner !== null);
        if (taken) { p.say({ type: 'pick', at: taken }); picked = true; }
      }
      return v?.state.phase === 'capital';
    });
    if (picked) expect(p.errors()).toContain('not-pickable');
    const v = lastView(p);
    const notMine = Object.keys(v.state.governorates).find((id) => v.state.governorates[id]!.owner !== 'p1')!;
    p.say({ type: 'capital', at: notMine });
    expect(p.errors().at(-1)).toBe('not-pickable');
  });
});

describe('the reveal step (Draxen)', () => {
  it('comes when a Draxen spell was declared: everyone\'s orders are shown, his change of order is checked', () => {
    const { phones, clock } = started(['draxen'], 2);
    const [p] = phones as [Phone];
    playWell(p);                                   // so p1 wins land in the split; its orders are replaced below
    clock.runUntil(() => p.last('view')?.view.state.phase === 'planning');
    const v = lastView(p);
    const capital = v.state.players.find((x) => x.id === 'p1')!.capital!;
    const owned = Object.keys(v.state.governorates).filter((id) => v.state.governorates[id]!.owner === 'p1');
    const target = neighbours.get(capital)!.find((n) => !owned.includes(n)) ?? neighbours.get(capital)![0]!;
    const other = neighbours.get(capital)!.find((n) => n !== target)!;
    p.say({
      type: 'orders', round: v.state.round,
      orders: [{ type: 'spell', hero: 'draxen' }, { type: 'move', path: [capital, target], units: { infantry: 1, archer: 0, cavalry: 0 } }],
    });
    expect(p.last('orders-checked')!.results).toEqual([null, null]);
    clock.runUntil(() => p.last('reveal') !== undefined);
    const reveal = p.last('reveal')!;
    expect(reveal.endsAt).toBe(clock.now() + TIMING.revealMs);
    expect(reveal.orders.map((o) => o.playerId).sort()).toEqual(['p1', 'p2']);
    expect(lastView(p).state.phase).toBe('reveal');

    p.say({ type: 'redirect', redirect: { playerId: 'p1', round: v.state.round, move: 0, path: [capital, other] } });
    expect(p.errors()).toEqual(['bad-redirect']);    // order 0 is the spell, not a move
    p.say({ type: 'redirect', redirect: { playerId: 'p1', round: v.state.round, move: 1, path: [capital, other] } });
    expect(p.errors()).toEqual(['bad-redirect']);
    expect(p.last('round-result')).toBeUndefined();
    clock.advance(TIMING.revealMs);
    expect(p.last('round-result')!.result.round).toBe(v.state.round);
  });
});

describe('the reveal step (Veyra)', () => {
  it('a Veyra spell alone opens it: only her player sees her two governorates, nobody gets everyone\'s orders', () => {
    const { phones, clock } = started(['veyra', 'korrik'], 2);
    const [a, b] = phones as [Phone, Phone];
    playWell(a, (n) => n % 2 === 0);              // a answers every other question, so b wins some splits too
    playWell(b);                                   // b's orders are a recruit, no spell
    clock.runUntil(() => a.last('view')?.view.state.phase === 'planning' && b.last('orders-checked') !== undefined);
    const v = lastView(a);
    a.inbox.length = 0;
    const enemy = Object.keys(v.state.governorates).filter((id) => v.state.governorates[id]!.owner === 'p2');
    a.say({ type: 'orders', round: v.state.round, orders: [{ type: 'spell', hero: 'veyra', targets: [enemy[0]!, enemy[1]!] }] });
    expect(a.last('orders-checked')!.results).toEqual([null]);
    clock.runUntil(() => a.last('reveal') !== undefined);
    expect(a.last('reveal')!.orders).toEqual([]);
    expect(b.last('reveal')!.orders).toEqual([]);
    const seen = a.last('view')!.view;
    expect(seen.state.phase).toBe('reveal');
    expect(seen.revealed?.map((r) => r.at).sort()).toEqual([enemy[0], enemy[1]].sort());
    expect(b.last('view')!.view.revealed).toBeUndefined();
    a.say({ type: 'redirect', redirect: { playerId: 'p1', round: v.state.round, move: 0, path: [enemy[0]!, enemy[1]!] } });
    expect(a.errors()).toEqual(['bad-redirect']);
    clock.advance(TIMING.revealMs);
    expect(a.last('round-result')!.result.round).toBe(v.state.round);
  });

  it('a round with no Draxen or Veyra spell has no reveal step', () => {
    const { phones, clock } = started(['veyra', 'korrik'], 2);
    const [a] = phones as [Phone];
    clock.runUntil(() => a.last('round-result') !== undefined);
    expect(a.all('reveal')).toHaveLength(0);
  });
});

describe('disconnecting and coming back', () => {
  it('the others are told; the player comes back with the token and gets the view and the open question', () => {
    const { phones, clock, lobby, phone, code } = started(['veyra', 'korrik']);
    const [a, b] = phones as [Phone, Phone];
    const { playerId, token } = b.last('joined')!;
    clock.runUntil(() => a.last('view')?.view.state.phase === 'planning');
    lobby.disconnect(b);
    expect(a.last('player-connection')).toMatchObject({ playerId: 'p2', connected: false });
    expect(a.last('room')).toBeDefined();

    clock.runUntil(() => a.last('question')?.phase === 'round' && a.all('question').filter((q) => q.phase === 'round').length === 2);
    const back = phone();
    back.say({ type: 'reconnect', code: code.toLowerCase(), playerId, token });
    expect(back.errors()).toEqual([]);
    expect(back.inbox.map((m) => m.type)).toEqual(['joined', 'room', 'view', 'question']);
    expect(a.last('player-connection')).toMatchObject({ playerId: 'p2', connected: true });
    expect(back.last('room')!.room.players.find((x) => x.id === 'p2')!.connected).toBe(true);

    const thief = phone();
    thief.say({ type: 'reconnect', code, playerId, token: 'f'.repeat(32) });
    thief.say({ type: 'reconnect', code, playerId: 'p3', token: '' });
    expect(thief.errors()).toEqual(['bad-token', 'bad-token']);
  });

  it('a room closes 10 minutes after its last person disconnects, and its match stops', () => {
    const { phones, clock, lobby } = started(['veyra']);
    clock.advance(30_000);
    lobby.disconnect(phones[0]!);
    expect(lobby.roomCount).toBe(1);
    clock.advance(ROOMS.closeAfterMs);
    expect(lobby.roomCount).toBe(0);
    expect(clock.pending()).toBe(0);
  });
});
