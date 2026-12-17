import { describe, expect, it } from 'vitest';
import { ROOMS } from '../src/rooms.ts';
import { parseClientMessage } from '../src/protocol.ts';
import { setup } from './helpers.ts';

function roomWithHost() {
  const s = setup();
  const host = s.phone();
  host.say({ type: 'create-room', name: 'Sadok', mode: 'solo', seats: 4 });
  const code = host.last('joined')!.code;
  return { ...s, host, code };
}

describe('creating a room', () => {
  it('gives a 4-character code without look-alike letters, and makes the creator host', () => {
    const { host, code } = roomWithHost();
    expect(code).toMatch(new RegExp(`^[${ROOMS.codeAlphabet}]{4}$`));
    const joined = host.last('joined')!;
    expect(joined.playerId).toBe('p1');
    expect(joined.token).toMatch(/^[0-9a-f]{32}$/);
    const room = host.last('room')!.room;
    expect(room).toMatchObject({ code, mode: 'solo', seats: 4, host: 'p1', matchmaking: false, started: false });
    expect(room.players).toEqual([{ id: 'p1', name: 'Sadok', bot: false, connected: true }]);
  });

  it('every message carries the server time', () => {
    const { host, clock } = roomWithHost();
    expect(host.inbox.every((m) => m.now === clock.now())).toBe(true);
  });

  it('refuses a bad name or a bad number of seats', () => {
    const { phone } = setup();
    const p = phone();
    p.say({ type: 'create-room', name: '   ', mode: 'solo', seats: 4 });
    p.say({ type: 'create-room', name: 'x'.repeat(17), mode: 'solo', seats: 4 });
    p.say({ type: 'create-room', name: 'Yusf', mode: 'solo', seats: 7 });
    p.say({ type: 'create-room', name: 'Yusf', mode: 'solo', seats: 1 });
    expect(p.errors()).toEqual(['bad-name', 'bad-name', 'bad-seats', 'bad-seats']);
  });
});

describe('joining with the code', () => {
  it('works in lower case; the others hear "player joined" and get the new room', () => {
    const { host, code, phone } = roomWithHost();
    const yusf = phone();
    host.clear();
    yusf.say({ type: 'join-room', code: code.toLowerCase(), name: 'Yusf' });
    expect(yusf.last('joined')).toMatchObject({ code, playerId: 'p2' });
    expect(host.last('player-joined')!.player).toEqual({ id: 'p2', name: 'Yusf', bot: false, connected: true });
    expect(host.last('room')!.room.players.map((p) => p.name)).toEqual(['Sadok', 'Yusf']);
  });

  it('refuses an unknown code, a full room, and a started match', () => {
    const { phone, code, host } = roomWithHost();
    const lost = phone();
    lost.say({ type: 'join-room', code: 'ZZZZ', name: 'Lost' });
    expect(lost.errors()).toEqual(['room-not-found']);
    for (const name of ['B', 'C', 'D']) phone().say({ type: 'join-room', code, name });
    const fifth = phone();
    fifth.say({ type: 'join-room', code, name: 'E' });
    expect(fifth.errors()).toEqual(['room-full']);

    const s = roomWithHost();
    s.host.say({ type: 'pick-hero', hero: 'veyra' });
    s.host.say({ type: 'start-match' });
    const late = s.phone();
    late.say({ type: 'join-room', code: s.code, name: 'Late' });
    expect(late.errors()).toEqual(['match-started']);
    expect(host.errors()).toEqual([]);
  });

  it('a phone already in a room cannot create or join another', () => {
    const { host, code } = roomWithHost();
    host.say({ type: 'join-room', code, name: 'Again' });
    host.say({ type: 'create-room', name: 'Again', mode: 'solo', seats: 2 });
    expect(host.errors()).toEqual(['wrong-phase', 'wrong-phase']);
  });
});

describe('heroes, leaving and starting', () => {
  it('two players cannot pick the same hero', () => {
    const { host, code, phone } = roomWithHost();
    const yusf = phone();
    yusf.say({ type: 'join-room', code, name: 'Yusf' });
    host.say({ type: 'pick-hero', hero: 'draxen' });
    yusf.say({ type: 'pick-hero', hero: 'draxen' });
    expect(yusf.errors()).toEqual(['hero-taken']);
    yusf.say({ type: 'pick-hero', hero: 'brakka' });
    expect(yusf.last('room')!.room.players.map((p) => p.hero)).toEqual(['draxen', 'brakka']);
  });

  it('teams only in team mode', () => {
    const { host } = roomWithHost();
    host.say({ type: 'pick-team', team: 'A' });
    expect(host.errors()).toEqual(['team-mode-only']);
  });

  it('only the host starts, and only once every person has a hero', () => {
    const { host, code, phone } = roomWithHost();
    const yusf = phone();
    yusf.say({ type: 'join-room', code, name: 'Yusf' });
    yusf.say({ type: 'start-match' });
    host.say({ type: 'pick-hero', hero: 'veyra' });
    host.say({ type: 'start-match' });
    expect(yusf.errors()).toEqual(['not-host']);
    expect(host.errors()).toEqual(['heroes-missing']);
  });

  it('when the host leaves, the next person becomes host; the last one out closes the room', () => {
    const { host, code, phone, lobby, clock } = roomWithHost();
    const yusf = phone();
    yusf.say({ type: 'join-room', code, name: 'Yusf' });
    host.say({ type: 'leave-room' });
    expect(yusf.last('player-left')!.playerId).toBe('p1');
    expect(yusf.last('room')!.room).toMatchObject({ host: 'p2', players: [{ id: 'p2' }] });
    lobby.disconnect(yusf);
    expect(lobby.roomCount).toBe(1);               // the seat is kept 30 s
    clock.advance(ROOMS.seatKeepMs);
    expect(lobby.roomCount).toBe(0);
  });

  it('starting fills the empty seats with bots that take heroes nobody picked', () => {
    const { host, code, phone } = roomWithHost();
    const yusf = phone();
    yusf.say({ type: 'join-room', code, name: 'Yusf' });
    host.say({ type: 'pick-hero', hero: 'veyra' });
    yusf.say({ type: 'pick-hero', hero: 'korrik' });
    host.say({ type: 'start-match' });
    const room = host.last('room')!.room;
    expect(room.started).toBe(true);
    expect(room.players.map((p) => [p.id, p.bot])).toEqual([['p1', false], ['p2', false], ['p3', true], ['p4', true]]);
    const heroes = room.players.map((p) => p.hero);
    expect(new Set(heroes).size).toBe(4);
    expect(host.last('match-started')!.view.playerId).toBe('p1');
    expect(yusf.last('match-started')!.view.playerId).toBe('p2');
    expect(host.last('question')!.phase).toBe('split');
  });

  it('team ids are A and B, and C only in a 6-seat room', () => {
    const s = setup();
    const four = s.phone();
    four.say({ type: 'create-room', name: 'Sadok', mode: 'teams', seats: 4 });
    four.say({ type: 'pick-team', team: 'Z' });
    four.say({ type: 'pick-team', team: 'a' });
    four.say({ type: 'pick-team', team: 'C' });
    four.say({ type: 'pick-team', team: 'B' });
    expect(four.errors()).toEqual(['bad-team', 'bad-team', 'bad-team']);
    expect(four.last('room')!.room.players[0]!.team).toBe('B');
    const six = s.phone();
    six.say({ type: 'create-room', name: 'Yusf', mode: 'teams', seats: 6 });
    six.say({ type: 'pick-team', team: 'C' });
    expect(six.errors()).toEqual([]);
  });

  it('6 seats: 3 vs 3 by default, 2 vs 2 vs 2 once someone picks C', () => {
    for (const [pick, sizes] of [['A', [3, 3, 0]], ['C', [2, 2, 2]]] as const) {
      const s = setup();
      const host = s.phone();
      host.say({ type: 'create-room', name: 'Sadok', mode: 'teams', seats: 6 });
      host.say({ type: 'pick-team', team: pick });
      host.say({ type: 'pick-hero', hero: 'veyra' });
      host.say({ type: 'start-match' });
      const teams = host.last('room')!.room.players.map((p) => p.team);
      expect((['A', 'B', 'C'] as const).map((t) => teams.filter((x) => x === t).length)).toEqual(sizes);
    }
  });

  it('team mode: players without a team go to the smaller of A and B', () => {
    const s = setup();
    const host = s.phone();
    host.say({ type: 'create-room', name: 'Sadok', mode: 'teams', seats: 4 });
    host.say({ type: 'pick-team', team: 'A' });
    host.say({ type: 'pick-hero', hero: 'veyra' });
    host.say({ type: 'start-match' });
    const teams = host.last('room')!.room.players.map((p) => p.team);
    expect(teams.filter((t) => t === 'A')).toHaveLength(2);
    expect(teams.filter((t) => t === 'B')).toHaveLength(2);
  });
});

describe('messages from phones', () => {
  it('a message that is not valid JSON, or of an unknown type, is refused', () => {
    expect(parseClientMessage('{oops')).toBeNull();
    expect(parseClientMessage('{"type":"fly"}')).toBeNull();
    expect(parseClientMessage('{"type":"pick-hero","hero":"zeus"}')).toBeNull();
    expect(parseClientMessage('{"type":"orders","round":1,"orders":[{"type":"move","path":"northharbour"}]}')).toBeNull();
    expect(parseClientMessage('{"type":"join-room","code":"K7P2","name":"Yusf"}')).toEqual({ type: 'join-room', code: 'K7P2', name: 'Yusf' });
  });

  it('match actions need a room', () => {
    const { phone } = setup();
    const p = phone();
    p.say({ type: 'pick', at: 'northharbour' });
    p.say({ type: 'start-match' });
    expect(p.errors()).toEqual(['not-in-room', 'not-in-room']);
  });
});

describe('a dropped connection before the match', () => {
  function twoInRoom() {
    const s = roomWithHost();
    const yusf = s.phone();
    yusf.say({ type: 'join-room', code: s.code, name: 'Yusf' });
    yusf.say({ type: 'pick-hero', hero: 'mirell' });
    return { ...s, yusf, seat: yusf.last('joined')! };
  }

  it('keeps the seat 30 s: coming back in time keeps the hero, and the others are told', () => {
    const { host, yusf, seat, lobby, clock, phone, code } = twoInRoom();
    lobby.disconnect(yusf);
    expect(host.last('player-connection')).toMatchObject({ playerId: 'p2', connected: false });
    expect(host.last('room')!.room.players).toHaveLength(2);
    clock.advance(ROOMS.seatKeepMs - 1);
    const back = phone();
    back.say({ type: 'reconnect', code, playerId: seat.playerId, token: seat.token });
    expect(back.errors()).toEqual([]);
    expect(back.last('joined')!.playerId).toBe('p2');
    expect(back.last('room')!.room.players[1]).toMatchObject({ id: 'p2', hero: 'mirell', connected: true });
    expect(host.last('player-connection')).toMatchObject({ playerId: 'p2', connected: true });
    clock.advance(ROOMS.seatKeepMs);
    expect(host.last('room')!.room.players).toHaveLength(2);   // the timer was stopped
  });

  it('after 30 s the seat is freed, and a host who is gone passes host on', () => {
    const { host, yusf, lobby, clock, phone, code } = twoInRoom();
    const hostSeat = host.last('joined')!;
    lobby.disconnect(host);
    clock.advance(ROOMS.seatKeepMs);
    expect(yusf.last('player-left')!.playerId).toBe('p1');
    expect(yusf.last('room')!.room).toMatchObject({ host: 'p2', players: [{ id: 'p2' }] });
    const late = phone();
    late.say({ type: 'reconnect', code, playerId: hostSeat.playerId, token: hostSeat.token });
    expect(late.errors()).toEqual(['bad-token']);
  });

  it('if the match starts while a player is away, they stay in it as a disconnected player', () => {
    const { host, yusf, lobby, clock } = twoInRoom();
    lobby.disconnect(yusf);
    host.say({ type: 'pick-hero', hero: 'veyra' });
    host.say({ type: 'start-match' });
    clock.advance(ROOMS.seatKeepMs);
    const room = host.last('room')!.room;
    expect(room.started).toBe(true);
    expect(room.players.find((p) => p.id === 'p2')).toMatchObject({ bot: false, connected: false });
    expect(host.all('player-left')).toHaveLength(0);
  });

  it('when every person is away for 30 s, the room closes and no timer is left', () => {
    const { host, yusf, lobby, clock } = twoInRoom();
    lobby.disconnect(host);
    lobby.disconnect(yusf);
    clock.advance(ROOMS.seatKeepMs);
    expect(lobby.roomCount).toBe(0);
    expect(clock.pending()).toBe(0);
  });
});

describe('server limits', () => {
  it('past 100 rooms, a new room gets "server-full"; joining an existing room still works', () => {
    const { phone } = setup();
    const hosts = Array.from({ length: ROOMS.maxRooms }, (_, i) => {
      const p = phone();
      p.say({ type: 'create-room', name: `H${i}`, mode: 'solo', seats: 2 });
      return p;
    });
    const extra = phone();
    extra.say({ type: 'create-room', name: 'Extra', mode: 'solo', seats: 2 });
    extra.say({ type: 'find-match', name: 'Extra' });
    expect(extra.errors()).toEqual(['server-full', 'server-full']);
    extra.say({ type: 'join-room', code: hosts[0]!.last('joined')!.code, name: 'Extra' });
    expect(extra.last('joined')!.playerId).toBe('p2');
  });
});
