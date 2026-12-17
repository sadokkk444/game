// "I'm Done" ends planning early (#105): docs/data-format.md, "How a match goes over the network".
import { describe, expect, it } from 'vitest';
import type { HeroId, PlayerView } from '@game/engine';
import { parseClientMessage } from '../src/protocol.ts';
import { questions, setup, type Phone } from './helpers.ts';

const answerOf = new Map(questions.map((q) => [q.id, q.answer]));

/**
 * A match with these people, and bots in the other seats. Every person answers right and picks the first pickable,
 * except the seats in `silentInSplit`: they answer no split question, so they win no land and start as rebels.
 */
function inPlanning(heroes: HeroId[], seats = heroes.length, silentInSplit: number[] = []) {
  const s = setup();
  const phones = heroes.map(() => s.phone());
  phones[0]!.say({ type: 'create-room', name: 'P1', mode: 'solo', seats });
  const code = phones[0]!.last('joined')!.code;
  phones.slice(1).forEach((p, i) => p.say({ type: 'join-room', code, name: `P${i + 2}` }));
  phones.forEach((p, i) => p.say({ type: 'pick-hero', hero: heroes[i]! }));
  for (const [i, p] of phones.entries()) {
    const original = p.send.bind(p);
    p.send = (m) => {
      original(m);
      if (m.type === 'question' && !(silentInSplit.includes(i) && m.phase === 'split')) p.say({ type: 'answer', questionId: m.question.id, value: answerOf.get(m.question.id)! });
      if (m.type === 'view' && m.view.pickable && m.view.state.phase === 'split') p.say({ type: 'pick', at: m.view.pickable[0]! });
      if (m.type === 'view' && m.view.pickable && m.view.state.phase === 'capital') p.say({ type: 'capital', at: m.view.pickable[0]! });
    };
  }
  phones[0]!.say({ type: 'start-match' });
  s.clock.runUntil(() => phones.every((p) => p.last('ready-players') !== undefined));
  const view = phones[0]!.last('view')!.view as PlayerView;
  expect(view.state.phase).toBe('planning');
  return { ...s, phones, code, endsAt: view.state.phaseEndsAt, round: view.state.round };
}

const ended = (p: Phone) => p.last('round-result') !== undefined || p.last('reveal') !== undefined;
const readyNow = (p: Phone) => p.last('ready-players')!.players;

describe("I'm Done", () => {
  it('when planning starts, every phone learns that the bots are done', () => {
    const { phones, round } = inPlanning(['veyra', 'korrik'], 4);
    for (const p of phones) expect(p.last('ready-players')).toMatchObject({ round, players: ['p3', 'p4'] });
  });

  it('planning ends at once when every person is done; bots are always done', () => {
    const { phones, clock, endsAt, round } = inPlanning(['veyra', 'korrik'], 3);
    const [a, b] = phones as [Phone, Phone];
    a.say({ type: 'ready', round, ready: true });
    expect(readyNow(b)).toEqual(['p1', 'p3']);
    expect(ended(a)).toBe(false);
    b.say({ type: 'ready', round, ready: true });
    expect(ended(a) && ended(b)).toBe(true);
    expect(clock.now()).toBeLessThan(endsAt);
    expect([...a.errors(), ...b.errors()]).toEqual([]);
  });

  it('sending orders again, or ready false, takes it back', () => {
    const { phones, round } = inPlanning(['veyra', 'korrik']);
    const [a, b] = phones as [Phone, Phone];
    a.say({ type: 'ready', round, ready: true });
    expect(readyNow(b)).toEqual(['p1']);
    a.say({ type: 'orders', round, orders: [] });
    expect(readyNow(b)).toEqual([]);
    a.say({ type: 'ready', round, ready: true });
    a.say({ type: 'ready', round, ready: false });
    expect(readyNow(a)).toEqual([]);
    b.say({ type: 'ready', round, ready: true });
    expect(ended(a)).toBe(false);
  });

  it('a player who is away does not hold the others up', () => {
    const { phones, lobby, round } = inPlanning(['veyra', 'korrik', 'draxen']);
    const [a, b, c] = phones as [Phone, Phone, Phone];
    lobby.disconnect(c);
    a.say({ type: 'ready', round, ready: true });
    expect(ended(a)).toBe(false);
    b.say({ type: 'ready', round, ready: true });
    expect(ended(a)).toBe(true);
  });

  it('the last person not done dropping out ends planning', () => {
    const { phones, lobby, round } = inPlanning(['veyra', 'korrik']);
    const [a, b] = phones as [Phone, Phone];
    a.say({ type: 'ready', round, ready: true });
    lobby.disconnect(b);
    expect(ended(a)).toBe(true);
  });

  it('with nobody connected, planning lasts its full time', () => {
    const { phones, lobby, phone, clock, code, endsAt, round } = inPlanning(['veyra', 'korrik']);
    const [a, b] = phones as [Phone, Phone];
    const { playerId, token } = a.last('joined')!;
    a.say({ type: 'ready', round, ready: true });
    lobby.disconnect(a);
    lobby.disconnect(b);
    clock.advance(endsAt - clock.now() - 1);
    const back = phone();
    back.say({ type: 'reconnect', code, playerId, token });
    expect(back.last('view')!.view.state).toMatchObject({ phase: 'planning', round, phaseEndsAt: endsAt });
  });

  it('a player who was done is still done after coming back, and gets who is done', () => {
    const { phones, lobby, phone, code, round } = inPlanning(['veyra', 'korrik', 'draxen']);
    const [a, b] = phones as [Phone, Phone, Phone];
    const { playerId, token } = a.last('joined')!;
    a.say({ type: 'ready', round, ready: true });
    lobby.disconnect(a);
    const back = phone();
    back.say({ type: 'reconnect', code, playerId, token });
    expect(back.inbox.map((m) => m.type)).toEqual(['joined', 'room', 'view', 'orders-checked', 'ready-players']);
    expect(readyNow(back)).toEqual(['p1']);
    expect(readyNow(b)).toEqual(['p1']);
  });

  it('a ready outside planning or for another round is ignored, without an error', () => {
    const { phones, round } = inPlanning(['veyra', 'korrik']);
    const [a, b] = phones as [Phone, Phone];
    a.clear();
    a.say({ type: 'ready', round: round + 1, ready: true });
    expect(a.inbox).toEqual([]);
    a.say({ type: 'ready', round, ready: true });
    b.say({ type: 'ready', round, ready: true });
    expect(ended(a)).toBe(true);
    a.clear();
    a.say({ type: 'ready', round, ready: true });
    expect(a.inbox).toEqual([]);
  });

  it('a rebel is not done by itself: they may still give resources or raise a rebel army (#116)', () => {
    const { phones, clock, endsAt, round } = inPlanning(['veyra', 'korrik'], 3, [1]);
    const [a, b] = phones as [Phone, Phone];
    expect((b.last('view')!.view as PlayerView).state.players.find((p) => p.id === 'p2')).toMatchObject({ rebel: true });
    expect(readyNow(b)).toEqual(['p3']);                       // the bot only
    a.say({ type: 'ready', round, ready: true });
    expect(ended(a)).toBe(false);                              // planning waits for the rebel
    b.say({ type: 'orders', round, orders: [{ type: 'gift', to: 'p1', attack: 1 }] });
    expect(b.last('orders-checked')!.results).toEqual([null]);         // a gift is allowed: rebels only
    b.say({ type: 'ready', round, ready: true });
    expect(ended(a)).toBe(true);
    expect(clock.now()).toBeLessThan(endsAt);
    expect([...a.errors(), ...b.errors()]).toEqual([]);
  });

  it('only a ready with a round and a true or false is read', () => {
    expect(parseClientMessage(JSON.stringify({ type: 'ready', round: 2, ready: true }))).toEqual({ type: 'ready', round: 2, ready: true });
    expect(parseClientMessage(JSON.stringify({ type: 'ready', round: 2, ready: 'yes' }))).toBeNull();
    expect(parseClientMessage(JSON.stringify({ type: 'ready', ready: true }))).toBeNull();
  });
});
