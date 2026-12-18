// Records a whole match against bots as one phone receives it, for the Unity app (#133): its tests read
// every message, and GameClient can play it back so screens are built with no server
// (docs/game-client.md, "Testing screens without a server").
//
//   node server/scripts/record-match.ts [hero] [out-file]
//
// It runs the real Lobby on a fake clock, so a 20-minute match takes a second or two. The phone plays like
// a person: it answers (sometimes wrong), picks, chooses a capital, recruits, attacks, casts its hero's spell,
// previews an order, presses "I'm Done", changes a Draxen move at the reveal and sends quick chats.
// One JSON object per line, in time order:
//   {"at": ms since the start, "in": <a server message>}    what the phone received
//   {"at": ms since the start, "out": <a phone message>}    what the phone sent
import { mkdirSync, readFileSync, readdirSync, writeFileSync } from 'node:fs';
import { dirname } from 'node:path';
import { fileURLToPath } from 'node:url';
import type { Governorate, HeroId, Order, PlanningOptions, Question, Units } from '@game/engine';
import { FakeClock } from '../src/clock.ts';
import { Lobby } from '../src/rooms.ts';
import { PROTOCOL, type ClientMessage, type Connection, type ServerMessage } from '../src/protocol.ts';

const hero = (process.argv[2] ?? 'draxen') as HeroId;
const out = process.argv[3]
  ?? fileURLToPath(new URL(`../../unity/Assets/Scripts/Game/Recordings/vs-bots-${hero}.txt`, import.meta.url));

const data = new URL('../../data/', import.meta.url);
const governorates = JSON.parse(readFileSync(new URL('fantasy/governorates.json', data), 'utf8')) as Governorate[];
const questionsDir = new URL('questions/', data);
const questions = readdirSync(questionsDir).filter((f) => f.endsWith('.json')).sort()
  .flatMap((f) => JSON.parse(readFileSync(new URL(f, questionsDir), 'utf8')) as Question[]);
const answerOf = new Map(questions.map((q) => [q.id, q.answer]));

const start = Date.UTC(2026, 11, 18, 20, 0, 0);
const clock = new FakeClock(start);
let seed = 7;
const random = () => { seed = (seed * 16807) % 2147483647; return seed / 2147483647; };
const lobby = new Lobby({ clock, governorates, questions, random });

const lines: string[] = [];
const record = (key: 'in' | 'out', message: unknown) => lines.push(JSON.stringify({ at: clock.now() - start, [key]: message }));

let me = '';
let asked = 0;
let over = false;
const planned = new Set<number>();
const readied = new Set<number>();
const sent = new Map<number, number>();   // round -> how many orders were sent

const phone: Connection = {
  send(message: ServerMessage) {
    record('in', message);
    react(message);
  },
  close() {},
};
const say = (message: ClientMessage) => {
  record('out', message);
  lobby.handle(phone, message);
};
const later = (ms: number, fn: () => void) => clock.after(ms, fn);

function total(u: Units): number {
  return u.infantry + u.archer + u.cavalry;
}

/** One recruit, one attack and the hero's spell when it is allowed: enough to show every kind of result. */
function ordersFor(options: PlanningOptions): Order[] {
  const orders: Order[] = [];
  for (const [at, g] of Object.entries(options.governorates)) {
    if (g.recruit.infantry > 0 && options.left.attack > 0) { orders.push({ type: 'recruit', at, unit: 'infantry', count: 1 }); break; }
  }
  for (const [from, g] of Object.entries(options.governorates)) {
    const target = g.targets.find((t) => t.attack && t.error === null && !t.cavalryOnly);
    if (!target || total(g.free) < 2) continue;
    const units = { ...g.free, infantry: Math.max(0, g.free.infantry - 1) };
    if (total(units) === 0) continue;
    orders.push({ type: 'move', path: target.path, units, ...(g.hero ? { withHero: true } : {}) });
    break;
  }
  const spell = options.spell;
  if (spell.error === null) {
    if (hero === 'veyra' && spell.targets && spell.targets.length >= 2) orders.push({ type: 'spell', hero, targets: spell.targets.slice(0, 2) });
    else if ((hero === 'korrik' || hero === 'brakka') && spell.targets?.[0]) orders.push({ type: 'spell', hero, target: spell.targets[0] });
    else if (hero === 'tivor' && spell.moves?.length) orders.push({ type: 'spell', hero, move: spell.moves[0]! });
    else if (hero === 'draxen' || hero === 'mirell') orders.push({ type: 'spell', hero });
  }
  return orders;
}

function react(m: ServerMessage): void {
  switch (m.type) {
    case 'joined':
      me = m.playerId;
      break;
    case 'question': {
      const n = asked++;
      const id = m.question.id;
      const right = answerOf.get(id)!;
      const value = n % 3 === 2 ? (m.question.kind === 'number' ? right + 50 : (right + 1) % (m.question.kind === 'choice' ? 4 : 2)) : right;
      later(1_500, () => say({ type: 'answer', questionId: id, value }));
      break;
    }
    case 'view': {
      const { state, pickable } = m.view;
      if (pickable && pickable.length > 0 && (state.phase === 'split' || state.phase === 'capital')) {
        const at = pickable[0]!;
        later(1_000, () => say(state.phase === 'split' ? { type: 'pick', at } : { type: 'capital', at }));
      }
      break;
    }
    case 'orders-checked': {
      const round = m.round;
      if (!planned.has(round)) {
        planned.add(round);
        const orders = ordersFor(m.options);
        sent.set(round, orders.length);
        const move = orders.find((o) => o.type === 'move');
        if (move) later(1_000, () => say({ type: 'preview', round, id: 1, order: move }));
        later(3_000, () => say({ type: 'orders', round, orders }));
      } else if (m.results.length === sent.get(round) && !readied.has(round)) {
        readied.add(round);
        later(1_000, () => say({ type: 'ready', round, ready: true }));
      }
      break;
    }
    case 'reveal': {
      const option = m.redirects?.[0];
      const target = option?.targets.find((t) => t.error === null && t.path.at(-1) !== undefined);
      if (option && target) later(2_000, () => say({ type: 'redirect', redirect: { playerId: me, round: m.round, move: option.move, path: target.path } }));
      break;
    }
    case 'match-started':
      later(500, () => say({ type: 'quick-chat', phrase: 'lets-go' }));
      break;
    case 'match-over':
      over = true;
      break;
  }
}

say({ type: 'hello', protocol: PROTOCOL, client: 'unity', version: 'recorder' });
say({ type: 'create-room', name: 'Player', mode: 'solo', seats: 4 });
say({ type: 'pick-hero', hero });
say({ type: 'set-bot-level', level: 'normal' });
say({ type: 'quick-chat', phrase: 'good-luck' });
clock.advance(2_000);
say({ type: 'start-match' });
if (!clock.runUntil(() => over, 2 * 60 * 60_000)) throw new Error('the match did not end');

mkdirSync(dirname(out), { recursive: true });
writeFileSync(out, lines.join('\n') + '\n');
const kinds = new Map<string, number>();
for (const line of lines) {
  const entry = JSON.parse(line) as { in?: { type: string } };
  if (entry.in) kinds.set(entry.in.type, (kinds.get(entry.in.type) ?? 0) + 1);
}
console.log(`${out}: ${lines.length} lines, ${Math.round(lines.join('\n').length / 1024)} KB, ${Math.round((clock.now() - start) / 60_000)} minutes of play`);
console.log([...kinds].map(([k, n]) => `${k} ${n}`).join(', '));
