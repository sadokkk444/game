import { describe, expect, it } from 'vitest';
import { ROOMS } from '../src/rooms.ts';
import { setup } from './helpers.ts';

describe('matchmaking with strangers', () => {
  it('the first person gets a new public room that starts in 30 seconds', () => {
    const { phone, clock } = setup();
    const a = phone();
    a.say({ type: 'find-match', name: 'Amel' });
    expect(a.last('joined')!.playerId).toBe('p1');
    const room = a.last('room')!.room;
    expect(room).toMatchObject({ matchmaking: true, seats: ROOMS.matchSize, started: false, startsAt: clock.now() + ROOMS.matchWaitMs });
  });

  it('the next people join the same room until it is full; a full room starts at once, with no bots', () => {
    const { phone } = setup();
    const people = [phone(), phone(), phone(), phone()];
    people.forEach((p, i) => p.say({ type: 'find-match', name: `Player ${i + 1}` }));
    const codes = new Set(people.map((p) => p.last('joined')!.code));
    expect(codes.size).toBe(1);
    const room = people[3]!.last('room')!.room;
    expect(room.started).toBe(true);
    expect(room.players.every((p) => !p.bot)).toBe(true);
    for (const p of people) expect(p.last('match-started')).toBeDefined();
  });

  it('after 30 seconds the match starts with bots in the empty seats', () => {
    const { phone, clock } = setup();
    const a = phone();
    const b = phone();
    a.say({ type: 'find-match', name: 'Amel' });
    clock.advance(10_000);
    b.say({ type: 'find-match', name: 'Bilel' });
    expect(a.last('room')!.room.startsAt).toBe(clock.now() - 10_000 + ROOMS.matchWaitMs);   // set by the first person
    clock.advance(ROOMS.matchWaitMs - 10_000 - 1);
    expect(a.last('match-started')).toBeUndefined();
    clock.advance(1);
    expect(a.last('match-started')).toBeDefined();
    const room = a.last('room')!.room;
    expect(room.players.map((p) => p.bot)).toEqual([false, false, true, true]);
    expect(room).not.toHaveProperty('startsAt');
  });

  it('people who picked no hero get one nobody took; a hero picked while waiting is kept', () => {
    const { phone, clock } = setup();
    const a = phone();
    const b = phone();
    a.say({ type: 'find-match', name: 'Amel' });
    b.say({ type: 'find-match', name: 'Bilel' });
    a.say({ type: 'pick-hero', hero: 'brakka' });
    b.say({ type: 'pick-hero', hero: 'brakka' });
    expect(b.errors()).toEqual(['hero-taken']);
    clock.advance(ROOMS.matchWaitMs);
    const heroes = a.last('room')!.room.players.map((p) => p.hero);
    expect(heroes[0]).toBe('brakka');
    expect(heroes.every((h) => h !== undefined)).toBe(true);
    expect(new Set(heroes).size).toBe(4);
  });

  it('nobody starts a matchmaking room by hand', () => {
    const { phone } = setup();
    const a = phone();
    a.say({ type: 'find-match', name: 'Amel' });
    a.say({ type: 'pick-hero', hero: 'veyra' });
    a.say({ type: 'start-match' });
    expect(a.errors()).toEqual(['not-host']);
  });

  it('a started or full room is skipped: the next person gets a new room', () => {
    const { phone } = setup();
    const first = [phone(), phone(), phone(), phone()];
    first.forEach((p, i) => p.say({ type: 'find-match', name: `P${i}` }));
    const late = phone();
    late.say({ type: 'find-match', name: 'Late' });
    expect(late.last('joined')!.code).not.toBe(first[0]!.last('joined')!.code);
    expect(late.last('room')!.room.started).toBe(false);
  });

  it('private rooms are never used for matchmaking', () => {
    const { phone } = setup();
    const host = phone();
    host.say({ type: 'create-room', name: 'Sadok', mode: 'solo', seats: 4 });
    const stranger = phone();
    stranger.say({ type: 'find-match', name: 'Stranger' });
    expect(stranger.last('joined')!.code).not.toBe(host.last('joined')!.code);
  });

  it('when everyone leaves before the start, the room closes and its timer stops', () => {
    const { phone, clock, lobby } = setup();
    const a = phone();
    const b = phone();
    a.say({ type: 'find-match', name: 'Amel' });
    b.say({ type: 'find-match', name: 'Bilel' });
    a.say({ type: 'leave-room' });
    expect(b.last('player-left')!.playerId).toBe('p1');
    lobby.disconnect(b);
    expect(lobby.roomCount).toBe(1);               // b's seat is kept 30 s
    clock.advance(ROOMS.seatKeepMs);
    expect(lobby.roomCount).toBe(0);
    expect(clock.pending()).toBe(0);
  });

  it('refuses a bad name, and a phone already in a room', () => {
    const { phone } = setup();
    const a = phone();
    a.say({ type: 'find-match', name: '' });
    a.say({ type: 'find-match', name: 'Amel' });
    a.say({ type: 'find-match', name: 'Amel' });
    expect(a.errors()).toEqual(['bad-name', 'wrong-phase']);
  });

  it('a whole matchmaking match plays to the end', () => {
    const { phone, clock } = setup();
    const a = phone();
    a.say({ type: 'find-match', name: 'Amel' });
    expect(clock.runUntil(() => a.last('match-over') !== undefined)).toBe(true);
    expect(a.errors()).toEqual([]);
  });
});
