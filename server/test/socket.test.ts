import { afterEach, describe, expect, it } from 'vitest';
import { WebSocket } from 'ws';
import { FakeClock } from '../src/clock.ts';
import { startServer, type RunningServer } from '../src/server.ts';
import type { ClientMessage, ServerMessage } from '../src/protocol.ts';
import { governorates, questions } from './helpers.ts';

let server: RunningServer | undefined;
afterEach(async () => { await server?.close(); server = undefined; });

/** A real WebSocket client that collects messages. */
async function client(port: number) {
  const ws = new WebSocket(`ws://localhost:${port}`);
  const inbox: ServerMessage[] = [];
  const waiters: { type: string; resolve: (m: ServerMessage) => void }[] = [];
  ws.on('message', (data) => {
    const m = JSON.parse(data.toString()) as ServerMessage;
    inbox.push(m);
    for (const w of [...waiters]) if (w.type === m.type) { waiters.splice(waiters.indexOf(w), 1); w.resolve(m); }
  });
  const closed = new Promise<number>((resolve) => ws.once('close', (code) => resolve(code)));
  await new Promise((resolve) => ws.once('open', resolve));
  return {
    inbox,
    closed,
    send: (m: ClientMessage | string) => ws.send(typeof m === 'string' ? m : JSON.stringify(m)),
    next: <T extends ServerMessage['type']>(type: T) => new Promise<Extract<ServerMessage, { type: T }>>((resolve) => {
      waiters.push({ type, resolve: resolve as (m: ServerMessage) => void });
    }),
    close: () => ws.close(),
  };
}

describe('over real WebSockets', () => {
  it('hello: welcome for the app, and old-app then a closed connection for an app too old (#97)', async () => {
    server = await startServer({ port: 0, clock: new FakeClock(), governorates, questions });
    const app = await client(server.port);
    app.send({ type: 'hello', protocol: 2, client: 'unity', version: '0.1.0' });
    expect((await app.next('welcome')).governorates).toHaveLength(30);   // the fantasy map
    app.send({ type: 'ping' });
    await app.next('pong');
    const old = await client(server.port);
    old.send({ type: 'hello', protocol: 0, client: 'unity', version: '0.0.1' });
    expect((await old.next('error')).code).toBe('old-app');
    expect(await old.closed).toBe(1008);
    app.close();
  });

  it('answers GET /health, for the host', async () => {
    server = await startServer({ port: 0, clock: new FakeClock(), governorates, questions });
    const res = await fetch(`http://localhost:${server.port}/health`);
    expect(res.status).toBe(200);
    expect(await res.json()).toEqual({ ok: true, rooms: 0 });
    expect((await fetch(`http://localhost:${server.port}/nope`)).status).toBe(404);
  });

  it('create, join with the code, pick heroes, start: both phones get the match', async () => {
    server = await startServer({ port: 0, clock: new FakeClock(), governorates, questions });
    const a = await client(server.port);
    const b = await client(server.port);

    const joinedA = a.next('joined');
    a.send({ type: 'create-room', name: 'Sadok', mode: 'solo', seats: 3 });
    const { code } = await joinedA;

    const joinedB = b.next('joined');
    const heard = a.next('player-joined');
    b.send({ type: 'join-room', code, name: 'يوسف' });
    expect((await joinedB).playerId).toBe('p2');
    expect((await heard).player.name).toBe('يوسف');

    a.send({ type: 'pick-hero', hero: 'veyra' });
    b.send({ type: 'pick-hero', hero: 'mirell' });
    await b.next('room');
    const startedA = a.next('match-started');
    const startedB = b.next('match-started');
    const question = b.next('question');
    a.send({ type: 'start-match' });
    expect((await startedA).view.playerId).toBe('p1');
    expect((await startedB).view.playerId).toBe('p2');
    expect((await question).phase).toBe('split');
    a.close();
    b.close();
  });

  it('answers a broken message with "bad-message" and keeps the connection', async () => {
    server = await startServer({ port: 0, clock: new FakeClock(), governorates, questions });
    const a = await client(server.port);
    const error = a.next('error');
    a.send('{not json');
    expect((await error).code).toBe('bad-message');
    const joined = a.next('joined');
    a.send({ type: 'create-room', name: 'Still here', mode: 'solo', seats: 2 });
    expect((await joined).code).toHaveLength(4);
    a.close();
  });

  it('a closed connection during the match shows the player as disconnected', async () => {
    server = await startServer({ port: 0, clock: new FakeClock(), governorates, questions });
    const a = await client(server.port);
    const b = await client(server.port);
    const joinedA = a.next('joined');
    a.send({ type: 'create-room', name: 'A', mode: 'solo', seats: 2 });
    const { code } = await joinedA;
    const joinedB = b.next('joined');
    b.send({ type: 'join-room', code, name: 'B' });
    await joinedB;
    a.send({ type: 'pick-hero', hero: 'veyra' });
    b.send({ type: 'pick-hero', hero: 'tivor' });
    await a.next('room');
    await a.next('room');
    const started = a.next('match-started');
    a.send({ type: 'start-match' });
    await started;
    const gone = a.next('player-connection');
    b.close();
    expect(await gone).toMatchObject({ playerId: 'p2', connected: false });
    a.close();
  });
});

describe('the connection limit', () => {
  it('a connection past the limit gets "server-full" and is closed', async () => {
    server = await startServer({ port: 0, clock: new FakeClock(), governorates, questions, maxConnections: 1 });
    const a = await client(server.port);
    const ws = new WebSocket(`ws://localhost:${server.port}`);
    const got = await new Promise<{ message: string; code: number }>((resolve) => {
      let message = '';
      ws.on('message', (d) => { message = d.toString(); });
      ws.on('close', (code) => resolve({ message, code }));
    });
    expect(JSON.parse(got.message)).toMatchObject({ type: 'error', code: 'server-full' });
    expect(got.code).toBe(1013);
    a.close();
  });
});
