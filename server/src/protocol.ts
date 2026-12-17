// The phone ↔ server messages: docs/data-format.md, "Online play: phone ↔ server messages".
import { BOT_LEVELS } from '@game/engine';
import type {
  BotLevel, Governorate, HeroId, MatchEvent, Order, OrderDetail, OrderError, PlanningOptions, PlayerView, Question, Redirect,
  RedirectOption, RoundResultView, RulesView, SeenOrders, Standing,
} from '@game/engine';

/** The version of these messages (#97). The browser page before #97 is protocol 1 and sends no hello. */
export const PROTOCOL = 2;
/** The oldest protocol the server still speaks: a 'hello' with an older one gets 'old-app'. */
export const MIN_PROTOCOL = 1;

export type RoomCode = string;

export interface RoomPlayer {
  id: string;
  name: string;
  hero?: HeroId;
  team?: TeamId;
  bot: boolean;
  connected: boolean;
}

export interface RoomView {
  code: RoomCode;
  mode: 'solo' | 'teams';
  seats: number;
  host: string;
  matchmaking: boolean;
  startsAt?: number;
  botLevel: BotLevel;       // (#105) every bot in the room plays at this level
  players: RoomPlayer[];
  started: boolean;
}

export type QuestionView = Omit<Question, 'answer' | 'margin' | 'source'>;

/** (#106) The quick-chat buttons, the only chat for now: "Good luck!", "Ready!", "Let's go!". */
export type QuickChat = 'good-luck' | 'ready' | 'lets-go';
export const QUICK_CHATS: readonly QuickChat[] = ['good-luck', 'ready', 'lets-go'];

export type ClientMessage =
  | { type: 'create-room'; name: string; mode: 'solo' | 'teams'; seats: number }
  | { type: 'join-room'; code: RoomCode; name: string }
  | { type: 'find-match'; name: string }
  | { type: 'pick-hero'; hero: HeroId }
  | { type: 'pick-team'; team: string }    // a TeamId; any other string gets 'bad-team'
  | { type: 'set-bot-level'; level: BotLevel }   // (#105) host only, private rooms, before the match
  | { type: 'start-match' }
  | { type: 'leave-room' }
  | { type: 'answer'; questionId: string; value: number }
  | { type: 'pick'; at: string }
  | { type: 'capital'; at: string }
  | { type: 'orders'; round: number; orders: Order[] }
  | { type: 'ready'; round: number; ready: boolean }   // (#105) "I'm Done", or not any more
  | { type: 'redirect'; redirect: Redirect }
  | { type: 'preview'; round: number; id: number; order: Order }
  | { type: 'quick-chat'; phrase: QuickChat }            // (#106) in the room, before or during the match
  | { type: 'reconnect'; code: RoomCode; playerId: string; token: string }
  | { type: 'hello'; protocol: number; client: 'unity' | 'web'; version: string }
  | { type: 'ping' };

/** Team ids in team mode: 'C' only in a 6-seat room (2 vs 2 vs 2). */
export type TeamId = 'A' | 'B' | 'C';
export const TEAM_IDS: readonly TeamId[] = ['A', 'B', 'C'];

export type ServerError =
  | 'bad-message'
  | 'bad-name'
  | 'bad-seats'
  | 'room-not-found'
  | 'room-full'
  | 'match-started'
  | 'hero-taken'
  | 'team-mode-only'
  | 'bad-team'
  | 'not-host'
  | 'heroes-missing'
  | 'not-in-room'
  | 'wrong-phase'
  | 'not-your-turn'
  | 'not-pickable'
  | 'already-answered'
  | 'bad-redirect'
  | 'bad-token'
  | 'server-full'
  | 'old-app';

export type ServerBody =
  | { type: 'joined'; code: RoomCode; playerId: string; token: string }
  | { type: 'room'; room: RoomView }
  | { type: 'player-joined'; player: RoomPlayer }
  | { type: 'player-left'; playerId: string }
  | { type: 'player-connection'; playerId: string; connected: boolean }
  | { type: 'match-started'; matchId: string; view: PlayerView }
  | { type: 'question'; question: QuestionView; phase: 'split' | 'round'; endsAt: number }
  | { type: 'question-result'; questionId: string; answer: number; correct: string[]; ranking: string[] }
  | { type: 'view'; view: PlayerView }
  | { type: 'orders-checked'; round: number; results: (OrderError | null)[]; details: OrderDetail[]; options: PlanningOptions }
  | { type: 'preview-checked'; round: number; id: number; result: OrderError | null; detail: OrderDetail }
  | { type: 'ready-players'; round: number; players: string[] }   // (#105) who is done, bots included
  | { type: 'reveal'; round: number; orders: SeenOrders[]; endsAt: number; redirects?: RedirectOption[] }
  | { type: 'round-result'; result: RoundResultView }
  | { type: 'round-end'; events: MatchEvent[]; view: PlayerView }
  | { type: 'match-over'; ranking: Standing[]; winner: string; tieBreak: boolean }
  | { type: 'quick-chat'; from: string; phrase: QuickChat }   // (#106) to every person in the room, the sender too
  | { type: 'error'; code: ServerError }
  | { type: 'welcome'; protocol: number; rules: RulesView; governorates: Governorate[] }
  | { type: 'pong' };

export type ServerMessage = { now: number } & ServerBody;

/** A phone's connection, as the rooms see it: the WebSocket in the real server, a fake in tests. */
export interface Connection {
  send(message: ServerMessage): void;
  close?(): void;           // ends the connection (after an 'old-app' error)
}

export const HERO_IDS: readonly HeroId[] = ['veyra', 'korrik', 'draxen', 'brakka', 'tivor', 'mirell'];

const isString = (v: unknown): v is string => typeof v === 'string';
const isNumber = (v: unknown): v is number => typeof v === 'number' && Number.isFinite(v);
const isObject = (v: unknown): v is Record<string, unknown> => typeof v === 'object' && v !== null && !Array.isArray(v);
const isStrings = (v: unknown): v is string[] => Array.isArray(v) && v.every(isString);
const isUnits = (v: unknown): boolean =>
  isObject(v) && isNumber(v['infantry']) && isNumber(v['archer']) && isNumber(v['cavalry']);
const isPayment = (v: unknown): boolean =>
  v === undefined || (isObject(v) && (v['attack'] === undefined || isNumber(v['attack'])) && (v['defence'] === undefined || isNumber(v['defence'])));

/**
 * Checks an order's shape, so a broken message can never crash the engine. Whether the order
 * is allowed is for the engine's checkOrders.
 */
export function isOrderShape(o: unknown): o is Order {
  if (!isObject(o)) return false;
  switch (o['type']) {
    case 'recruit': return isString(o['at']) && isString(o['unit']) && isNumber(o['count']);
    case 'move': return isStrings(o['path']) && isUnits(o['units']) && (o['withHero'] === undefined || typeof o['withHero'] === 'boolean');
    case 'build': return isString(o['at']) && isString(o['building']);
    case 'phantom': return isString(o['from']) && isString(o['to']);
    case 'spell':
      return isString(o['hero']) && (o['target'] === undefined || isString(o['target']))
        && (o['targets'] === undefined || isStrings(o['targets'])) && (o['move'] === undefined || isNumber(o['move']));
    case 'pact-offer': return isString(o['to']) && isPayment(o['payment']);
    case 'pact-accept': return isString(o['from']);
    case 'capital': return isString(o['at']);
    case 'bonus': return o['to'] === 'attack' || o['to'] === 'defence';
    case 'gift': return isString(o['to']) && isPayment({ attack: o['attack'], defence: o['defence'] });
    case 'rebel-recruit': return isString(o['at']) && isUnits(o['units']);
    default: return false;
  }
}

/** Parses one message from a phone; null when it is not a valid ClientMessage. */
export function parseClientMessage(text: string): ClientMessage | null {
  let m: unknown;
  try { m = JSON.parse(text); } catch { return null; }
  if (!isObject(m)) return null;
  switch (m['type']) {
    case 'create-room':
      return isString(m['name']) && (m['mode'] === 'solo' || m['mode'] === 'teams') && isNumber(m['seats'])
        ? { type: 'create-room', name: m['name'], mode: m['mode'], seats: m['seats'] } : null;
    case 'join-room':
      return isString(m['code']) && isString(m['name']) ? { type: 'join-room', code: m['code'], name: m['name'] } : null;
    case 'find-match':
      return isString(m['name']) ? { type: 'find-match', name: m['name'] } : null;
    case 'pick-hero':
      return HERO_IDS.includes(m['hero'] as HeroId) ? { type: 'pick-hero', hero: m['hero'] as HeroId } : null;
    case 'pick-team':
      return isString(m['team']) ? { type: 'pick-team', team: m['team'] } : null;
    case 'set-bot-level':
      return BOT_LEVELS.includes(m['level'] as BotLevel) ? { type: 'set-bot-level', level: m['level'] as BotLevel } : null;
    case 'start-match':
      return { type: 'start-match' };
    case 'leave-room':
      return { type: 'leave-room' };
    case 'answer':
      return isString(m['questionId']) && isNumber(m['value']) ? { type: 'answer', questionId: m['questionId'], value: m['value'] } : null;
    case 'pick':
      return isString(m['at']) ? { type: 'pick', at: m['at'] } : null;
    case 'capital':
      return isString(m['at']) ? { type: 'capital', at: m['at'] } : null;
    case 'orders': {
      const orders = m['orders'];
      return isNumber(m['round']) && Array.isArray(orders) && orders.length <= 100 && orders.every(isOrderShape)
        ? { type: 'orders', round: m['round'], orders } : null;
    }
    case 'ready':
      return isNumber(m['round']) && typeof m['ready'] === 'boolean' ? { type: 'ready', round: m['round'], ready: m['ready'] } : null;
    case 'redirect': {
      const r = m['redirect'];
      return isObject(r) && isString(r['playerId']) && isNumber(r['round']) && isNumber(r['move']) && isStrings(r['path'])
        ? { type: 'redirect', redirect: { playerId: r['playerId'], round: r['round'], move: r['move'], path: r['path'] } } : null;
    }
    case 'preview':
      return isNumber(m['round']) && isNumber(m['id']) && isOrderShape(m['order'])
        ? { type: 'preview', round: m['round'], id: m['id'], order: m['order'] } : null;
    case 'quick-chat':
      return QUICK_CHATS.includes(m['phrase'] as QuickChat) ? { type: 'quick-chat', phrase: m['phrase'] as QuickChat } : null;
    case 'reconnect':
      return isString(m['code']) && isString(m['playerId']) && isString(m['token'])
        ? { type: 'reconnect', code: m['code'], playerId: m['playerId'], token: m['token'] } : null;
    case 'hello':
      return isNumber(m['protocol']) && (m['client'] === 'unity' || m['client'] === 'web') && isString(m['version']) && m['version'].length <= 32
        ? { type: 'hello', protocol: m['protocol'], client: m['client'], version: m['version'] } : null;
    case 'ping':
      return { type: 'ping' };
    default:
      return null;
  }
}
