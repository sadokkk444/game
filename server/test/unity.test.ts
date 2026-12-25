// What the Unity app needs from the server (#97): hello and welcome, ping, the planning help,
// previews, the view's ranking and picks, Draxen's choices. docs/data-format.md, "For the Unity app".
import { describe, expect, it } from 'vitest';
import { TIMING, rulesView } from '@game/engine';
import type { HeroId, PlayerView } from '@game/engine';
import { SERVER } from '../src/game.ts';
import { PROTOCOL, parseClientMessage } from '../src/protocol.ts';
import { governorates, questions, setup, type Phone } from './helpers.ts';

const answerOf = new Map(questions.map((q) => [q.id, q.answer]));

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

const lastView = (p: Phone): PlayerView => {
  for (let i = p.inbox.length - 1; i >= 0; i--) {
    const m = p.inbox[i]!;
    if (m.type === 'view' || m.type === 'match-started' || m.type === 'round-end') return m.view;
    if (m.type === 'round-result') return m.result.view;
  }
  throw new Error('no view yet');
};

/** Plays like the Unity app, which runs no rules: right answers, and picks only from `pickable`. */
function playLikeUnity(p: Phone): void {
  const original = p.send.bind(p);
  p.send = (m) => {
    original(m);
    if (m.type === 'question') p.say({ type: 'answer', questionId: m.question.id, value: answerOf.get(m.question.id)! });
    if (m.type === 'view' && m.view.pickable && m.view.state.phase === 'split') p.say({ type: 'pick', at: m.view.pickable[0]! });
    if (m.type === 'view' && m.view.pickable && m.view.state.phase === 'capital') p.say({ type: 'capital', at: m.view.pickable[0]! });
  };
}

const planning = (p: Phone) => p.last('view')?.view.state.phase === 'planning';

describe('hello and welcome', () => {
  it('the app gets the protocol, the rules and the map', () => {
    const p = setup().phone();
    p.say({ type: 'hello', protocol: PROTOCOL, client: 'unity', version: '0.1.0' });
    const welcome = p.last('welcome')!;
    expect(welcome).toMatchObject({ protocol: 2, rules: rulesView(), governorates });
    expect(welcome.rules.timing.planningMs).toBe(TIMING.planningMs);
    expect(p.closed).toBe(false);
  });

  it('an app too old gets old-app and is closed; the browser page (protocol 1) is still welcome', () => {
    const { phone } = setup();
    const old = phone();
    old.say({ type: 'hello', protocol: 0, client: 'unity', version: '0.0.1' });
    expect(old.errors()).toEqual(['old-app']);
    expect(old.closed).toBe(true);
    expect(old.last('welcome')).toBeUndefined();
    const web = phone();
    web.say({ type: 'hello', protocol: 1, client: 'web', version: 'page' });
    expect(web.last('welcome')?.protocol).toBe(PROTOCOL);
  });

  it('ping gets pong at any time, even before joining a room', () => {
    const p = setup().phone();
    p.say({ type: 'ping' });
    expect(p.inbox.map((m) => m.type)).toEqual(['pong']);
  });

  it('the new messages are parsed, and broken ones refused', () => {
    const order = { type: 'recruit', at: 'northharbour', unit: 'infantry', count: 1 };
    expect(parseClientMessage(JSON.stringify({ type: 'preview', round: 2, id: 7, order })))
      .toEqual({ type: 'preview', round: 2, id: 7, order });
    expect(parseClientMessage(JSON.stringify({ type: 'preview', round: 2, id: '7', order }))).toBeNull();
    expect(parseClientMessage(JSON.stringify({ type: 'preview', round: 2, id: 7, order: { type: 'nope' } }))).toBeNull();
    expect(parseClientMessage(JSON.stringify({ type: 'hello', protocol: 2, client: 'unity', version: '0.1.0' })))
      .toEqual({ type: 'hello', protocol: 2, client: 'unity', version: '0.1.0' });
    expect(parseClientMessage(JSON.stringify({ type: 'hello', protocol: 2, client: 'ios', version: '0.1.0' }))).toBeNull();
    expect(parseClientMessage(JSON.stringify({ type: 'hello', protocol: 2, client: 'unity', version: 'x'.repeat(33) }))).toBeNull();
    expect(parseClientMessage('{"type":"ping"}')).toEqual({ type: 'ping' });
  });
});

describe('the view', () => {
  it('has the ranking; the Great War time once the war starts; what the player may pick, on their turn', () => {
    const { phones, clock } = started(['veyra']);
    const [p] = phones as [Phone];
    playLikeUnity(p);
    clock.runUntil(() => planning(p));
    expect(p.errors()).toEqual([]);                          // every pick and capital came from `pickable`
    const picks = p.all('view').filter((m) => m.view.pickable && m.view.state.phase === 'split');
    expect(picks.length).toBeGreaterThan(0);
    expect(p.all('view').some((m) => m.view.state.phase === 'capital' && m.view.pickable?.length)).toBe(true);
    const v = lastView(p);
    expect(v.ranking).toHaveLength(4);
    expect(v.ranking[0]!.governorates).toBeGreaterThanOrEqual(v.ranking[3]!.governorates);
    expect(v.state.greatWarAt).toBe(v.state.warEndsAt! - TIMING.greatWarMs);
    expect(v.pickable).toBeUndefined();
  });
});

describe('planning help', () => {
  it('when planning starts, every phone gets what it may order, right after the view', () => {
    const { phones, clock } = started(['korrik']);
    const [p] = phones as [Phone];
    playLikeUnity(p);
    clock.runUntil(() => p.last('orders-checked') !== undefined);
    const i = p.inbox.findIndex((m) => m.type === 'orders-checked');
    expect(p.inbox[i - 1]).toMatchObject({ type: 'view', view: { state: { phase: 'planning' } } });
    const checked = p.last('orders-checked')!;
    expect(checked).toMatchObject({ round: 1, results: [], details: [] });
    const v = lastView(p);
    const me = v.state.players.find((x) => x.id === 'p1')!;
    const mine = Object.keys(v.state.governorates).filter((id) => v.state.governorates[id]!.owner === 'p1');
    expect(Object.keys(checked.options.governorates).sort()).toEqual(mine.sort());
    expect(checked.options.left).toEqual({ attack: me.attack, defence: me.defence });
    // Korrik's spell: 3 free infantry in one of his governorates where they fit.
    const roomFor3 = mine.filter((id) => {
      const g = v.state.governorates[id]!;
      return g.units!.infantry + g.units!.archer + g.units!.cavalry + 3 <= 10;
    });
    expect(checked.options.spell.error).toBeNull();
    expect([...checked.options.spell.targets!].sort()).toEqual(roomFor3.sort());
  });

  it('after orders: one detail per order with its cost, and what is left', () => {
    const { phones, clock } = started(['korrik']);
    const [p] = phones as [Phone];
    playLikeUnity(p);
    clock.runUntil(() => p.last('orders-checked') !== undefined);
    const v = lastView(p);
    const me = v.state.players.find((x) => x.id === 'p1')!;
    const capital = me.capital!;
    p.say({
      type: 'orders', round: 1,
      orders: [{ type: 'recruit', at: capital, unit: 'archer', count: 1 }, { type: 'build', at: capital, building: 'watchtower' }, { type: 'recruit', at: 'nowhere', unit: 'archer', count: 1 }],
    });
    const checked = p.last('orders-checked')!;
    expect(checked.results).toEqual([null, null, 'unknown-governorate']);
    expect(checked.details).toEqual([{ cost: { attack: 2, defence: 0 } }, { cost: { attack: 0, defence: 3 } }, { cost: { attack: 0, defence: 0 } }]);
    expect(checked.options.left).toEqual({ attack: me.attack! - 2, defence: me.defence! - 3 });
    expect(checked.options.governorates[capital]!.build.watchtower.error).toBe('building-exists');
  });

  it('a valid attack has a win chance', () => {
    const { phones, clock } = started(['korrik']);
    const [p] = phones as [Phone];
    playLikeUnity(p);
    clock.runUntil(() => p.last('orders-checked') !== undefined);
    const options = p.last('orders-checked')!.options;
    const [from, g] = Object.entries(options.governorates).find(([, x]) => x.targets.some((t) => t.attack && t.error === null && !t.cavalryOnly) && x.free.infantry > 0)!;
    const target = g.targets.find((t) => t.attack && t.error === null && !t.cavalryOnly)!;
    p.say({ type: 'orders', round: 1, orders: [{ type: 'move', path: target.path, units: { infantry: 1, archer: 0, cavalry: 0 } }] });
    const detail = p.last('orders-checked')!.details[0]!;
    expect(from).toBe(target.path[0]);
    expect(detail.cost).toEqual({ attack: 0, defence: 0 });
    expect(detail.winChance).toBeGreaterThanOrEqual(0);      // one infantry may have no chance at all
    expect(detail.winChance).toBeLessThanOrEqual(1);
  });

  it('a preview is checked after the orders sent, answered with its id, and kept nowhere', () => {
    const { phones, clock } = started(['korrik']);
    const [p] = phones as [Phone];
    playLikeUnity(p);
    clock.runUntil(() => p.last('orders-checked') !== undefined);
    const capital = lastView(p).state.players.find((x) => x.id === 'p1')!.capital!;
    const limit = governorates.find((g) => g.id === capital)!.value;   // a land recruits at most its value a round
    p.say({ type: 'orders', round: 1, orders: [{ type: 'recruit', at: capital, unit: 'cavalry', count: limit }] });
    p.say({ type: 'preview', round: 1, id: 41, order: { type: 'recruit', at: capital, unit: 'infantry', count: 1 } });
    expect(p.last('preview-checked')).toMatchObject({ round: 1, id: 41, result: 'recruit-limit', detail: { cost: { attack: 0, defence: 0 } } });
    const watchtower = { type: 'build', at: capital, building: 'watchtower' } as const;
    p.say({ type: 'preview', round: 1, id: 42, order: watchtower });
    p.say({ type: 'preview', round: 1, id: 43, order: watchtower });    // the first one was not kept: no 'building-exists'
    expect(p.all('preview-checked').slice(-2)).toMatchObject([
      { id: 42, result: null, detail: { cost: { attack: 0, defence: 3 } } }, { id: 43, result: null },
    ]);
    p.say({ type: 'orders', round: 1, orders: [] });
    expect(p.last('orders-checked')!.options.left.defence).toBe(lastView(p).state.players.find((x) => x.id === 'p1')!.defence);
    expect(p.errors()).toEqual([]);
  });

  it('no answer to a preview outside planning, for another round, or past 10 a second', () => {
    const { phones, clock } = started(['korrik']);
    const [p] = phones as [Phone];
    const order = { type: 'build', at: 'northharbour', building: 'fort' } as const;
    p.say({ type: 'preview', round: 0, id: 1, order });          // a split question is open
    playLikeUnity(p);
    clock.runUntil(() => p.last('orders-checked') !== undefined);
    p.say({ type: 'preview', round: 2, id: 2, order });
    expect(p.all('preview-checked')).toHaveLength(0);
    for (let id = 0; id < 12; id++) p.say({ type: 'preview', round: 1, id, order });
    expect(p.all('preview-checked').map((m) => m.id)).toEqual([...Array(SERVER.previewsPerSecond).keys()]);
    clock.advance(1_000);
    p.say({ type: 'preview', round: 1, id: 99, order });
    expect(p.last('preview-checked')!.id).toBe(99);
    expect(p.errors()).toEqual([]);
  });

  it('coming back during planning brings the checks of the orders the server has', () => {
    const { phones, clock, lobby, phone, code } = started(['veyra', 'korrik']);
    const [a, b] = phones as [Phone, Phone];
    playLikeUnity(a);
    playLikeUnity(b);
    clock.runUntil(() => planning(b) && b.last('orders-checked') !== undefined);
    const capital = lastView(b).state.players.find((x) => x.id === 'p2')!.capital!;
    b.say({ type: 'orders', round: 1, orders: [{ type: 'recruit', at: capital, unit: 'infantry', count: 1 }] });
    const { playerId, token } = b.last('joined')!;
    lobby.disconnect(b);
    const back = phone();
    back.say({ type: 'reconnect', code, playerId, token });
    expect(back.inbox.map((m) => m.type)).toEqual(['joined', 'room', 'view', 'orders-checked', 'ready-players']);
    expect(back.last('orders-checked')).toMatchObject({ round: 1, results: [null], details: [{ cost: { attack: 1, defence: 0 } }] });
  });
});

describe('the results of a round', () => {
  it('every phone gets the units of each type on both sides of a battle (#106)', () => {
    const { phones, clock } = started(['draxen', 'korrik'], 2);
    const [a, b] = phones as [Phone, Phone];
    playLikeUnity(a);
    playLikeUnity(b);
    clock.runUntil(() => planning(a) && a.last('orders-checked') !== undefined);
    const options = a.last('orders-checked')!.options;
    const [, g] = Object.entries(options.governorates).find(([, x]) => x.free.infantry > 0 && x.targets.some((t) => t.attack && t.error === null && !t.cavalryOnly))!;
    const target = g.targets.find((t) => t.attack && t.error === null && !t.cavalryOnly)!;
    const units = { infantry: 1, archer: 0, cavalry: 0 };
    a.say({ type: 'orders', round: 1, orders: [{ type: 'move', path: target.path, units }] });
    clock.runUntil(() => a.last('round-result') !== undefined && b.last('round-result') !== undefined);
    const battle = a.last('round-result')!.result.battles.find((x) => x.at === target.at)!;
    expect(battle.sides[0]).toMatchObject({ player: 'p1', units });
    const defenders = battle.sides[1]!.units;
    expect(Object.keys(defenders).sort()).toEqual(['archer', 'cavalry', 'infantry']);
    if (battle.captured && battle.sides[1]!.player) expect(battle.losses[battle.sides[1]!.player]).toEqual(defenders);
    expect(b.last('round-result')!.result.battles).toEqual(a.last('round-result')!.result.battles);
  });
});

describe("Draxen's choices at the reveal", () => {
  it('only his reveal lists the moves he may change; a listed change is accepted', () => {
    const { phones, clock } = started(['draxen', 'korrik'], 2);
    const [a, b] = phones as [Phone, Phone];
    playLikeUnity(a);
    playLikeUnity(b);
    clock.runUntil(() => planning(a) && a.last('orders-checked') !== undefined);
    const options = a.last('orders-checked')!.options;
    const [from, g] = Object.entries(options.governorates).find(([, x]) => x.free.infantry > 0 && x.targets.filter((t) => t.error === null && !t.cavalryOnly).length >= 2)!;
    const target = g.targets.find((t) => t.error === null && !t.cavalryOnly)!;
    a.say({
      type: 'orders', round: 1,
      orders: [{ type: 'spell', hero: 'draxen' }, { type: 'move', path: target.path, units: { infantry: 1, archer: 0, cavalry: 0 } }],
    });
    expect(a.last('orders-checked')!.results).toEqual([null, null]);
    clock.runUntil(() => a.last('reveal') !== undefined);
    const redirects = a.last('reveal')!.redirects!;
    expect(redirects.map((r) => r.move)).toEqual([1]);
    expect(redirects[0]!.targets.every((t) => t.path[0] === from && t.at !== target.at)).toBe(true);
    expect(b.last('reveal')!.redirects).toBeUndefined();
    const other = redirects[0]!.targets.find((t) => t.error === null)!;
    a.say({ type: 'redirect', redirect: { playerId: 'p1', round: 1, move: 1, path: other.path } });
    expect(a.errors()).toEqual([]);
    clock.advance(TIMING.revealMs);
    expect(a.last('round-result')!.result.round).toBe(1);
  });
});
