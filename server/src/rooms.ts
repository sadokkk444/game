// Rooms with a code: create, join, pick heroes, start with bots in the empty seats, leave, reconnect.
// docs/data-format.md, "Online play: phone ↔ server messages".
import { randomBytes, randomInt } from 'node:crypto';
import type { Governorate, HeroId, Question, Team } from '@game/engine';
import type { Clock } from './clock.ts';
import { Game, type Seat } from './game.ts';
import { HERO_IDS, type ClientMessage, type Connection, type RoomPlayer, type RoomView, type ServerBody, type ServerError } from './protocol.ts';

/** Starting values for rooms. */
export const ROOMS = {
  codeAlphabet: 'ABCDEFGHJKMNPQRSTUVWXYZ23456789',   // no 0/O, 1/I/L
  codeLength: 4,
  nameMax: 16,
  minSeats: 2,
  maxSeats: 6,
  closeAfterMs: 10 * 60_000,                          // a room closes 10 minutes after its last person disconnects
  teams: ['A', 'B'],                                  // default teams for players who picked none
} as const;

interface Member {
  id: string;
  name: string;
  hero?: HeroId;
  team?: string;
  bot: boolean;
  token: string;
  conn?: Connection;
}

interface Room {
  code: string;
  mode: 'solo' | 'teams';
  seats: number;
  hostId: string;
  members: Member[];
  nextId: number;
  game?: Game;
  closeTimer?: () => void;
}

export interface LobbyOptions {
  clock: Clock;
  governorates: Governorate[];
  questions: Question[];
  random?: () => number;    // for bot heroes; Math.random by default
}

export class Lobby {
  private readonly options: LobbyOptions;
  private readonly rooms = new Map<string, Room>();
  private readonly seats = new Map<Connection, { room: Room; id: string }>();

  constructor(options: LobbyOptions) {
    this.options = options;
  }

  /** The number of open rooms (for logs and tests). */
  get roomCount(): number {
    return this.rooms.size;
  }

  handle(conn: Connection, message: ClientMessage): void {
    const error = this.dispatch(conn, message);
    if (error !== null) this.send(conn, { type: 'error', code: error });
  }

  /** The phone's connection closed. */
  disconnect(conn: Connection): void {
    const seat = this.seats.get(conn);
    if (!seat) return;
    this.seats.delete(conn);
    const { room, id } = seat;
    const member = room.members.find((m) => m.id === id);
    if (!member || member.conn !== conn) return;
    if (!room.game) {
      this.removeMember(room, member);
      return;
    }
    delete member.conn;
    this.broadcast(room, { type: 'player-connection', playerId: id, connected: false });
    this.closeLaterIfEmpty(room);
  }

  private dispatch(conn: Connection, m: ClientMessage): ServerError | null {
    switch (m.type) {
      case 'create-room': return this.create(conn, m.name, m.mode, m.seats);
      case 'join-room': return this.join(conn, m.code, m.name);
      case 'find-match': return 'bad-message';   // matchmaking comes in the next step of #76
      case 'reconnect': return this.reconnect(conn, m.code, m.playerId, m.token);
      default: break;
    }
    const seat = this.seats.get(conn);
    if (!seat) return 'not-in-room';
    const { room, id } = seat;
    const member = room.members.find((x) => x.id === id)!;
    const game = room.game;
    switch (m.type) {
      case 'pick-hero':
        if (game) return 'match-started';
        if (room.members.some((x) => x.id !== id && x.hero === m.hero)) return 'hero-taken';
        member.hero = m.hero;
        this.sendRoom(room);
        return null;
      case 'pick-team': {
        if (game) return 'match-started';
        if (room.mode !== 'teams') return 'team-mode-only';
        const team = m.team.trim();
        if (team.length === 0 || team.length > ROOMS.nameMax) return 'bad-name';
        member.team = team;
        this.sendRoom(room);
        return null;
      }
      case 'start-match': return this.start(room, id);
      case 'leave-room':
        this.seats.delete(conn);
        if (!game) this.removeMember(room, member);
        else {
          delete member.conn;
          this.broadcast(room, { type: 'player-connection', playerId: id, connected: false });
          this.closeLaterIfEmpty(room);
        }
        return null;
      case 'answer': return game ? game.answer(id, m.questionId, m.value) : 'wrong-phase';
      case 'pick': return game ? game.pick(id, m.at) : 'wrong-phase';
      case 'capital': return game ? game.capital(id, m.at) : 'wrong-phase';
      case 'orders': return game ? game.orders(id, m.round, m.orders) : 'wrong-phase';
      case 'redirect': return game ? game.redirect(id, m.redirect) : 'wrong-phase';
    }
  }

  // ------------------------------------------------------------ rooms

  private create(conn: Connection, rawName: string, mode: 'solo' | 'teams', seats: number): ServerError | null {
    if (this.seats.has(conn)) return 'wrong-phase';
    const name = cleanName(rawName);
    if (name === null) return 'bad-name';
    if (!Number.isInteger(seats) || seats < ROOMS.minSeats || seats > ROOMS.maxSeats) return 'bad-seats';
    const room: Room = { code: this.newCode(), mode, seats, hostId: 'p1', members: [], nextId: 1 };
    this.rooms.set(room.code, room);
    this.addMember(conn, room, name);
    return null;
  }

  private join(conn: Connection, rawCode: string, rawName: string): ServerError | null {
    if (this.seats.has(conn)) return 'wrong-phase';
    const name = cleanName(rawName);
    if (name === null) return 'bad-name';
    const room = this.rooms.get(rawCode.trim().toUpperCase());
    if (!room) return 'room-not-found';
    if (room.game) return 'match-started';
    if (room.members.length >= room.seats) return 'room-full';
    this.addMember(conn, room, name);
    return null;
  }

  private addMember(conn: Connection, room: Room, name: string): void {
    const member: Member = { id: `p${room.nextId++}`, name, bot: false, token: randomBytes(16).toString('hex'), conn };
    if (room.members.length === 0) room.hostId = member.id;
    room.members.push(member);
    this.seats.set(conn, { room, id: member.id });
    this.send(conn, { type: 'joined', code: room.code, playerId: member.id, token: member.token });
    for (const other of room.members) {
      if (other !== member && other.conn) this.send(other.conn, { type: 'player-joined', player: playerOf(member) });
    }
    this.sendRoom(room);
  }

  private removeMember(room: Room, member: Member): void {
    room.members = room.members.filter((m) => m !== member);
    const people = room.members.filter((m) => !m.bot);
    if (people.length === 0) {
      this.closeRoom(room);
      return;
    }
    if (room.hostId === member.id) room.hostId = people[0]!.id;
    this.broadcast(room, { type: 'player-left', playerId: member.id });
    this.sendRoom(room);
  }

  private start(room: Room, playerId: string): ServerError | null {
    if (room.game) return 'match-started';
    if (room.hostId !== playerId) return 'not-host';
    if (room.members.some((m) => !m.bot && m.hero === undefined)) return 'heroes-missing';

    // Bots in the empty seats, with heroes nobody took.
    const random = this.options.random ?? Math.random;
    const free = HERO_IDS.filter((h) => !room.members.some((m) => m.hero === h));
    let n = 1;
    while (room.members.length < room.seats) {
      const hero = free.splice(Math.floor(random() * free.length), 1)[0]!;
      room.members.push({ id: `p${room.nextId++}`, name: `Bot ${n++}`, hero, bot: true, token: '' });
    }

    let teams: Team[] | undefined;
    if (room.mode === 'teams') {
      for (const m of room.members) {
        if (m.team !== undefined) continue;
        const size = (t: string) => room.members.filter((x) => x.team === t).length;
        m.team = [...ROOMS.teams].sort((a, b) => size(a) - size(b))[0]!;
      }
      const names = [...new Set(room.members.map((m) => m.team!))];
      teams = names.map((t) => ({ id: t, name: t, members: room.members.filter((m) => m.team === t).map((m) => m.id) }));
    }

    const seats: Seat[] = room.members.map((m) => ({
      id: m.id, name: m.name, hero: m.hero!, bot: m.bot, ...(m.team !== undefined ? { team: m.team } : {}),
    }));
    room.game = new Game({
      matchId: `${room.code}-${randomBytes(4).toString('hex')}`,
      mode: room.mode,
      seats,
      ...(teams ? { teams } : {}),
      governorates: this.options.governorates,
      questions: this.options.questions,
      seedSecret: randomBytes(16).toString('hex'),
      clock: this.options.clock,
      send: (id, body) => {
        const conn = room.members.find((m) => m.id === id)?.conn;
        if (conn) this.send(conn, body);
      },
    });
    this.sendRoom(room);
    room.game.start();
    return null;
  }

  private reconnect(conn: Connection, rawCode: string, playerId: string, token: string): ServerError | null {
    const room = this.rooms.get(rawCode.trim().toUpperCase());
    const member = room?.members.find((m) => m.id === playerId && !m.bot);
    if (!room || !member || member.token !== token) return 'bad-token';
    const old = this.seats.get(conn);
    if (old && (old.room !== room || old.id !== playerId)) return 'wrong-phase';
    if (member.conn && member.conn !== conn) this.seats.delete(member.conn);
    member.conn = conn;
    this.seats.set(conn, { room, id: playerId });
    room.closeTimer?.();
    delete room.closeTimer;
    this.send(conn, { type: 'joined', code: room.code, playerId, token });
    this.sendRoom(room);
    if (room.game) {
      for (const other of room.members) {
        if (other !== member && other.conn) this.send(other.conn, { type: 'player-connection', playerId, connected: true });
      }
      room.game.resync(playerId);
    }
    return null;
  }

  private closeLaterIfEmpty(room: Room): void {
    if (room.members.some((m) => !m.bot && m.conn) || room.closeTimer) return;
    room.closeTimer = this.options.clock.after(ROOMS.closeAfterMs, () => this.closeRoom(room));
  }

  private closeRoom(room: Room): void {
    room.game?.stop();
    room.closeTimer?.();
    for (const m of room.members) if (m.conn) this.seats.delete(m.conn);
    this.rooms.delete(room.code);
  }

  private newCode(): string {
    for (;;) {
      let code = '';
      for (let i = 0; i < ROOMS.codeLength; i++) code += ROOMS.codeAlphabet[randomInt(ROOMS.codeAlphabet.length)];
      if (!this.rooms.has(code)) return code;
    }
  }

  // ------------------------------------------------------------ sending

  private roomView(room: Room): RoomView {
    return {
      code: room.code,
      mode: room.mode,
      seats: room.seats,
      host: room.hostId,
      matchmaking: false,
      players: room.members.map(playerOf),
      started: room.game !== undefined,
    };
  }

  private sendRoom(room: Room): void {
    this.broadcast(room, { type: 'room', room: this.roomView(room) });
  }

  private broadcast(room: Room, body: ServerBody): void {
    for (const m of room.members) if (m.conn) this.send(m.conn, body);
  }

  private send(conn: Connection, body: ServerBody): void {
    conn.send({ now: this.options.clock.now(), ...body });
  }
}

function playerOf(m: Member): RoomPlayer {
  return {
    id: m.id, name: m.name, bot: m.bot, connected: m.bot || m.conn !== undefined,
    ...(m.hero !== undefined ? { hero: m.hero } : {}),
    ...(m.team !== undefined ? { team: m.team } : {}),
  };
}

/** A name of 1 to 16 characters after trimming; null otherwise. */
function cleanName(name: string): string | null {
  const clean = name.trim();
  return clean.length >= 1 && [...clean].length <= ROOMS.nameMax ? clean : null;
}
