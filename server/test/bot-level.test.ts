// The host picks the bot level in the waiting room; matchmaking uses normal (#105).
// docs/data-format.md, "How a match goes over the network".
import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { BotLevel } from '@game/engine';
import { parseClientMessage } from '../src/protocol.ts';
import { ROOMS } from '../src/rooms.ts';
import { setup } from './helpers.ts';

// The levels the server asks the engine's bots to play at.
const levels = vi.hoisted(() => ({ answer: [] as string[], orders: [] as string[] }));
vi.mock('@game/engine', async (original) => {
  const engine = await original<typeof import('@game/engine')>();
  return {
    ...engine,
    botAnswer: (...args: Parameters<typeof engine.botAnswer>) => { levels.answer.push(args[3] ?? 'easy'); return engine.botAnswer(...args); },
    botOrders: (...args: Parameters<typeof engine.botOrders>) => { levels.orders.push(args[4] ?? 'easy'); return engine.botOrders(...args); },
  };
});

beforeEach(() => {
  levels.answer.length = 0;
  levels.orders.length = 0;
});

function room() {
  const s = setup();
  const host = s.phone();
  const guest = s.phone();
  host.say({ type: 'create-room', name: 'Host', mode: 'solo', seats: 4 });
  const code = host.last('joined')!.code;
  guest.say({ type: 'join-room', code, name: 'Guest' });
  return { ...s, host, guest, code };
}

/** Plays until the bots have answered a question and sent orders once. */
function playUntilBotsPlanned(s: ReturnType<typeof room>) {
  s.clock.runUntil(() => levels.orders.length > 0);
}

describe('bot level', () => {
  it('a new room shows normal', () => {
    const { host } = room();
    expect(host.last('room')!.room.botLevel).toBe('normal');
  });

  it('the host changes it, every phone sees it, and every bot plays at it', () => {
    const s = room();
    s.host.say({ type: 'set-bot-level', level: 'hard' });
    expect(s.guest.last('room')!.room.botLevel).toBe('hard');
    s.host.say({ type: 'pick-hero', hero: 'veyra' });
    s.guest.say({ type: 'pick-hero', hero: 'korrik' });
    s.host.say({ type: 'start-match' });
    playUntilBotsPlanned(s);
    expect(new Set(levels.answer)).toEqual(new Set<BotLevel>(['hard']));
    expect(new Set(levels.orders)).toEqual(new Set<BotLevel>(['hard']));
    expect(s.host.errors()).toEqual([]);
  });

  it('without a change, the bots play normal', () => {
    const s = room();
    s.host.say({ type: 'pick-hero', hero: 'veyra' });
    s.guest.say({ type: 'pick-hero', hero: 'korrik' });
    s.host.say({ type: 'start-match' });
    playUntilBotsPlanned(s);
    expect(new Set([...levels.answer, ...levels.orders])).toEqual(new Set<BotLevel>(['normal']));
  });

  it('only the host may change it, and only before the match', () => {
    const s = room();
    s.guest.say({ type: 'set-bot-level', level: 'easy' });
    expect(s.guest.errors()).toEqual(['not-host']);
    expect(s.host.last('room')!.room.botLevel).toBe('normal');
    s.host.say({ type: 'pick-hero', hero: 'veyra' });
    s.guest.say({ type: 'pick-hero', hero: 'korrik' });
    s.host.say({ type: 'start-match' });
    s.host.say({ type: 'set-bot-level', level: 'easy' });
    expect(s.host.errors()).toEqual(['match-started']);
  });

  it('matchmaking: normal, and nobody can change it', () => {
    const s = setup();
    const p = s.phone();
    p.say({ type: 'find-match', name: 'Solo' });
    expect(p.last('room')!.room.botLevel).toBe('normal');
    p.say({ type: 'set-bot-level', level: 'hard' });
    expect(p.errors()).toEqual(['not-host']);
    s.clock.advance(ROOMS.matchWaitMs);
    s.clock.runUntil(() => levels.answer.length > 0);
    expect(new Set(levels.answer)).toEqual(new Set<BotLevel>(['normal']));
  });

  it('only a known level is read', () => {
    expect(parseClientMessage(JSON.stringify({ type: 'set-bot-level', level: 'hard' }))).toEqual({ type: 'set-bot-level', level: 'hard' });
    expect(parseClientMessage(JSON.stringify({ type: 'set-bot-level', level: 'expert' }))).toBeNull();
    expect(parseClientMessage(JSON.stringify({ type: 'set-bot-level' }))).toBeNull();
  });
});
