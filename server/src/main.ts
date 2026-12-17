// The game server: `npm run server` (port 8080, or PORT). Phones connect with a WebSocket and
// exchange the JSON messages of docs/data-format.md, "Online play".
import { readFileSync, readdirSync } from 'node:fs';
import type { Governorate, Question } from '@game/engine';
import { realClock } from './clock.ts';
import { startServer } from './server.ts';

const data = new URL('../../data/', import.meta.url);
const governorates = JSON.parse(readFileSync(new URL('fantasy/governorates.json', data), 'utf8'))   // the fantasy map (#106) as Governorate[];
const questionsDir = new URL('questions/', data);
const questions = readdirSync(questionsDir).filter((f) => f.endsWith('.json')).sort()
  .flatMap((f) => JSON.parse(readFileSync(new URL(f, questionsDir), 'utf8')) as Question[]);

const port = Number(process.env['PORT'] ?? 8080);
const server = await startServer({ port, clock: realClock, governorates, questions });
console.log(`Game server on ws://localhost:${server.port} (${governorates.length} governorates, ${questions.length} questions)`);

// Hosts (Render) stop the server with SIGTERM before a new version starts. Matches in progress end.
process.once('SIGTERM', () => {
  console.log('Stopping: the server is being replaced or shut down');
  void server.close().then(() => process.exit(0));
});
