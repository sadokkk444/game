import { readFileSync, readdirSync } from 'node:fs';
import type { Governorate, Question } from '@game/engine';
import { FakeClock } from '../src/clock.ts';
import { Lobby } from '../src/rooms.ts';
import type { ClientMessage, Connection, ServerMessage } from '../src/protocol.ts';

const data = new URL('../../data/', import.meta.url);
export const governorates = JSON.parse(readFileSync(new URL('fantasy/governorates.json', data), 'utf8')) as Governorate[];
const questionsDir = new URL('questions/', data);
export const questions = readdirSync(questionsDir).filter((f) => f.endsWith('.json')).sort()
  .flatMap((f) => JSON.parse(readFileSync(new URL(f, questionsDir), 'utf8')) as Question[]);

/** A fake phone: it keeps every message the server sent it. */
export class Phone implements Connection {
  readonly inbox: ServerMessage[] = [];
  readonly lobby: Lobby;
  closed = false;

  constructor(lobby: Lobby) {
    this.lobby = lobby;
  }

  send(message: ServerMessage): void {
    this.inbox.push(message);
  }

  close(): void {
    this.closed = true;
  }

  say(message: ClientMessage): void {
    this.lobby.handle(this, message);
  }

  all<T extends ServerMessage['type']>(type: T): Extract<ServerMessage, { type: T }>[] {
    return this.inbox.filter((m): m is Extract<ServerMessage, { type: T }> => m.type === type);
  }

  last<T extends ServerMessage['type']>(type: T): Extract<ServerMessage, { type: T }> | undefined {
    return this.all(type).at(-1);
  }

  errors(): string[] {
    return this.all('error').map((e) => e.code);
  }

  clear(): void {
    this.inbox.length = 0;
  }
}

export function setup() {
  const clock = new FakeClock();
  let seed = 1;
  const random = () => { seed = (seed * 16807) % 2147483647; return seed / 2147483647; };
  const lobby = new Lobby({ clock, governorates, questions, random });
  const phone = () => new Phone(lobby);
  return { clock, lobby, phone };
}
