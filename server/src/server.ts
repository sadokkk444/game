// The WebSocket layer: one connection per phone, JSON messages in and out. All game logic is in the Lobby.
// Plain HTTP answers only GET /health, so a host (Render) can tell the server is alive.
import { createServer } from 'node:http';
import { WebSocket, WebSocketServer } from 'ws';
import { Lobby, type LobbyOptions } from './rooms.ts';
import { parseClientMessage, type Connection } from './protocol.ts';

export const SOCKET = {
  maxMessageBytes: 64 * 1024,
  heartbeatMs: 30_000,      // a phone that doesn't answer a ping in 30 s is disconnected
  maxConnections: 600,      // past this, a new connection gets 'server-full' and is closed (protects the free server)
} as const;

export interface RunningServer {
  port: number;
  lobby: Lobby;
  close(): Promise<void>;
}

export function startServer(options: LobbyOptions & { port: number; maxConnections?: number }): Promise<RunningServer> {
  const maxConnections = options.maxConnections ?? SOCKET.maxConnections;
  const lobby = new Lobby(options);
  const http = createServer((req, res) => {
    if (req.method === 'GET' && (req.url === '/health' || req.url === '/')) {
      res.writeHead(200, { 'content-type': 'application/json' });
      res.end(JSON.stringify({ ok: true, rooms: lobby.roomCount }));
      return;
    }
    res.writeHead(404).end();
  });
  const wss = new WebSocketServer({ server: http, maxPayload: SOCKET.maxMessageBytes });
  const alive = new WeakMap<WebSocket, boolean>();

  wss.on('connection', (ws) => {
    if (wss.clients.size > maxConnections) {
      ws.send(JSON.stringify({ now: options.clock.now(), type: 'error', code: 'server-full' }));
      ws.close(1013, 'server full');   // 1013: try again later
      return;
    }
    alive.set(ws, true);
    ws.on('pong', () => alive.set(ws, true));
    const conn: Connection = {
      send(message) {
        if (ws.readyState === WebSocket.OPEN) ws.send(JSON.stringify(message));
      },
      close() {
        ws.close(1008, 'old app');   // 1008: policy violation; the 'old-app' error was sent first
      },
    };
    ws.on('message', (data, isBinary) => {
      const message = isBinary ? null : parseClientMessage(data.toString());
      if (message === null) {
        conn.send({ now: options.clock.now(), type: 'error', code: 'bad-message' });
        return;
      }
      if (message.type === 'hello') console.log(`hello: ${message.client} ${message.version}, protocol ${message.protocol}`);
      try {
        lobby.handle(conn, message);
      } catch (error) {
        console.error('message failed', message.type, error);
        conn.send({ now: options.clock.now(), type: 'error', code: 'bad-message' });
      }
    });
    ws.on('close', () => lobby.disconnect(conn));
    ws.on('error', () => ws.terminate());
  });

  const heartbeat = setInterval(() => {
    for (const ws of wss.clients) {
      if (alive.get(ws) === false) {
        ws.terminate();
        continue;
      }
      alive.set(ws, false);
      ws.ping();
    }
  }, SOCKET.heartbeatMs);

  return new Promise((resolve, reject) => {
    http.once('error', reject);
    http.listen(options.port, () => {
      const address = http.address();
      resolve({
        port: typeof address === 'object' && address !== null ? address.port : options.port,
        lobby,
        close: () => new Promise<void>((done) => {
          clearInterval(heartbeat);
          for (const ws of wss.clients) ws.terminate();
          wss.close(() => http.close(() => done()));
        }),
      });
    });
  });
}
