// Online play (#83, #88, Stage 4): the home screen and the room screens, talking to Sadok's server over
// a WebSocket with the messages of docs/data-format.md, "Online play". The server decides everything;
// these screens only send what the player chose and show what the server says. The match itself is
// drawn by main.ts, with the same screens as the game on one phone: this file passes it the messages.
import type {
  HeroId, MatchEvent, Order, OrderError, PlayerView, Question, Redirect, RoundResultView, SeenOrders, Standing,
} from '@game/engine';
import { button, h } from './dom.ts';
import { getLang, heroName, t, type Key } from './i18n.ts';
import { PLAYER_COLOURS } from './map.ts';

// ------------------------------------------------------------------ the messages (data-format.md)

type RoomCode = string;
type TeamId = 'A' | 'B' | 'C';
/** (#106) The quick-chat buttons, the only chat for now. */
export type QuickChat = 'good-luck' | 'ready' | 'lets-go';
/** (#105) How well the room's bots play; the host picks it. */
export type BotLevel = 'easy' | 'normal' | 'hard';

interface RoomPlayer {
  id: string;
  name: string;
  hero?: HeroId;
  team?: TeamId;
  bot: boolean;
  connected: boolean;
}

interface RoomView {
  code: RoomCode;
  mode: 'solo' | 'teams';
  seats: number;
  host: string;
  matchmaking: boolean;
  startsAt?: number;
  players: RoomPlayer[];
  started: boolean;
  botLevel?: BotLevel;        // (#105) one level for every bot in the room
}

type ClientMessage =
  | { type: 'create-room'; name: string; mode: 'solo' | 'teams'; seats: number }
  | { type: 'join-room'; code: RoomCode; name: string }
  | { type: 'find-match'; name: string }
  | { type: 'pick-hero'; hero: HeroId }
  | { type: 'pick-team'; team: TeamId }
  | { type: 'start-match' }
  | { type: 'quick-chat'; phrase: QuickChat }            // (#106) in the room, before or during the match
  | { type: 'set-bot-level'; level: BotLevel }           // (#105) host only, private rooms, before the match
  | { type: 'leave-room' }
  | { type: 'answer'; questionId: string; value: number }
  | { type: 'pick'; at: string }
  | { type: 'capital'; at: string }
  | { type: 'orders'; round: number; orders: Order[] }
  | { type: 'ready'; round: number; ready: boolean }      // (#105) "I'm done" (true), or not done any more (false)
  | { type: 'redirect'; redirect: Redirect }
  | { type: 'reconnect'; code: RoomCode; playerId: string; token: string };

/** A question as a phone receives it: no answer, margin or source. */
export type QuestionView = Omit<Question, 'answer' | 'margin' | 'source'>;

/** The server messages of the match itself: main.ts draws them. */
export type MatchMessage =
  | { type: 'match-started'; matchId: string; view: PlayerView }
  | { type: 'question'; question: QuestionView; phase: 'split' | 'round'; endsAt: number }
  | { type: 'question-result'; questionId: string; answer: number; correct: string[]; ranking: string[] }
  | { type: 'view'; view: PlayerView }
  | { type: 'orders-checked'; round: number; results: (OrderError | null)[] }
  | { type: 'ready-players'; round: number; players: string[] }   // (#105) who is done now, bots included
  | { type: 'reveal'; round: number; orders: SeenOrders[]; endsAt: number }
  | { type: 'round-result'; result: RoundResultView }
  | { type: 'round-end'; events: MatchEvent[]; view: PlayerView }
  | { type: 'match-over'; ranking: Standing[]; winner: string; tieBreak: boolean };
const MATCH_TYPES = new Set<string>([
  'match-started', 'question', 'question-result', 'view', 'orders-checked', 'ready-players', 'reveal', 'round-result', 'round-end', 'match-over',
]);

type ServerMessage = { now: number } & (
  | { type: 'joined'; code: RoomCode; playerId: string; token: string }
  | { type: 'room'; room: RoomView }
  | { type: 'player-joined'; player: RoomPlayer }
  | { type: 'player-left'; playerId: string }
  | { type: 'player-connection'; playerId: string; connected: boolean }
  | { type: 'error'; code: string }
  | { type: 'quick-chat'; from: string; phrase: QuickChat }   // (#106) to every person in the room, the sender too
  | MatchMessage
);

const HEROES: HeroId[] = ['veyra', 'korrik', 'draxen', 'brakka', 'tivor', 'mirell'];
const LIVE_SERVER = 'wss://game-server-6fdd.onrender.com';

/**
 * Which server to use: `?server=ws://…` in the address wins, `?server=live` means the online one.
 * Otherwise a page opened on this computer uses the local server (`npm run server`), and any other
 * address uses the online server.
 */
function serverUrl(): string {
  const asked = new URLSearchParams(location.search).get('server');
  if (asked === 'live') return LIVE_SERVER;
  if (asked) return asked;
  return ['localhost', '127.0.0.1'].includes(location.hostname) ? 'ws://localhost:8080' : LIVE_SERVER;
}

// ------------------------------------------------------------------ state

interface Context {
  show: (build: () => Node) => void;
  playOnThisPhone: () => void;
  onMatch: (m: MatchMessage) => void;       // a match message: main.ts shows the match
  onMatchError: (error: Key) => void;       // the server refused something during the match
  onConnection: () => void;                 // the connection changed during the match
  leftMatch: () => void;                    // the page left the match (home screen, room closed)
}
let ctx: Context;

/** Saved per browser tab, so two tabs on one computer can be two players. */
interface Session { code: RoomCode; playerId: string; token: string }
const SESSION_KEY = 'onlineSession';
const loadSession = (): Session | null => JSON.parse(sessionStorage.getItem(SESSION_KEY) ?? 'null') as Session | null;
const saveSession = (s: Session | null) => (s ? sessionStorage.setItem(SESSION_KEY, JSON.stringify(s)) : sessionStorage.removeItem(SESSION_KEY));

let socket: WebSocket | null = null;
let status: 'idle' | 'connecting' | 'open' = 'idle';
let pending: ClientMessage[] = [];          // sent, in order, as soon as the connection opens
let wanted = false;                         // true while the player is online: a dropped connection comes back
let retryTimer = 0;
let clockOffset = 0;                        // server time − this phone's time, from every message's `now`
let me: string | null = null;
let room: RoomView | null = null;
let error: Key | null = null;
let notice: string | null = null;           // "X joined", shown for a moment
let screen: 'home' | 'create' | 'join' | 'room' | 'match' = 'home';
let rejoining = false;                      // trying to get back into a room after a lost seat

const serverNow = () => Date.now() + clockOffset;

function connect(): void {
  if (socket && status !== 'idle') return;
  status = 'connecting';
  render();
  const ws = new WebSocket(serverUrl());
  socket = ws;
  ws.onopen = () => {
    status = 'open';
    const session = loadSession();
    // A saved seat comes back first; then what the player did while the connection was down (#92).
    // The server handles messages in order, so those actions arrive once the seat is back.
    if (session) send({ type: 'reconnect', ...session });
    const waiting = pending;
    pending = [];
    waiting.forEach(send);
    render();
  };
  ws.onmessage = (e) => receive(JSON.parse(String(e.data)) as ServerMessage);
  ws.onclose = () => {
    if (socket !== ws) return;
    socket = null;
    status = 'idle';
    // The free server sleeps and phones lose the network: try again while the player is online.
    if (wanted) retryTimer = window.setTimeout(connect, 2000);
    render();
  };
}

function send(message: ClientMessage): void {
  if (socket && status === 'open') socket.send(JSON.stringify(message));
  else { pending.push(message); connect(); }
}

/** A choice in a room (hero, team, start): the old error message goes away. */
function act(message: ClientMessage): void {
  error = null;
  send(message);
  render();
}

function goOnline(message: ClientMessage): void {
  error = null;
  wanted = true;
  send(message);
}

function goOffline(): void {
  wanted = false;
  chatLog = [];
  window.clearTimeout(retryTimer);
  if (socket && status === 'open') socket.send(JSON.stringify({ type: 'leave-room' } satisfies ClientMessage));
  socket?.close();
  socket = null;
  status = 'idle';
  pending = [];
  saveSession(null);
  me = null;
  room = null;
}

const ERRORS: Record<string, Key> = {
  'bad-message': 'errBadMessage', 'bad-name': 'errBadName', 'bad-seats': 'errBadSeats',
  'room-not-found': 'errRoomNotFound', 'room-full': 'errRoomFull', 'match-started': 'errMatchStarted',
  'hero-taken': 'errHeroTaken', 'team-mode-only': 'errTeamModeOnly', 'bad-team': 'errBadTeam',
  'not-host': 'errNotHost', 'heroes-missing': 'errHeroesMissing', 'not-in-room': 'errNotInRoom',
  'wrong-phase': 'errWrongPhase', 'not-your-turn': 'errNotYourTurn', 'not-pickable': 'errNotPickable',
  'already-answered': 'errAlreadyAnswered', 'bad-redirect': 'errBadRedirect', 'bad-token': 'errBadToken', 'server-full': 'errServerFull',
};

function receive(m: ServerMessage): void {
  clockOffset = m.now - Date.now();
  if (m.type === 'quick-chat') { heardChat(m as Extract<ServerMessage, { type: 'quick-chat' }>); return; }
  if (MATCH_TYPES.has(m.type)) {
    screen = 'match';
    ctx.onMatch(m as MatchMessage);
    return;
  }
  switch (m.type) {
    case 'joined': {
      const j = m as Extract<ServerMessage, { type: 'joined' }>;
      saveSession({ code: j.code, playerId: j.playerId, token: j.token });
      me = j.playerId;
      rejoining = false;
      if (screen !== 'match') screen = 'room';   // a seat back in a match stays on the match (#92)
      break;
    }
    case 'room': {
      room = (m as Extract<ServerMessage, { type: 'room' }>).room;
      if (room.started) screen = 'match';
      break;
    }
    case 'player-joined': {
      const p = (m as Extract<ServerMessage, { type: 'player-joined' }>).player;
      notice = t('playerJoined', { name: p.name });
      window.setTimeout(() => { notice = null; render(); }, 3000);
      break;
    }
    case 'player-connection': {
      const c = m as Extract<ServerMessage, { type: 'player-connection' }>;
      const p = room?.players.find((x) => x.id === c.playerId);
      if (p) p.connected = c.connected;
      break;
    }
    case 'error': {
      const code = (m as Extract<ServerMessage, { type: 'error' }>).code;
      if (screen === 'match' && code !== 'bad-token') {
        // The server lost track of this connection's seat: take it back with the saved token (#92).
        const session = loadSession();
        if (code === 'not-in-room' && session) send({ type: 'reconnect', ...session });
        ctx.onMatchError(ERRORS[code] ?? 'errBadMessage');
        return;
      }
      if (code === 'bad-token') {
        // The saved seat is gone. Before a match starts the server frees a seat as soon as the
        // connection drops (a reload, a locked phone), so try once to join the same room again.
        const old = loadSession();
        saveSession(null);
        me = null;
        room = null;
        // During a match the seat can't come back (the server restarted, or the room closed): a started
        // match can't be joined again, and the match screens can't be drawn without a seat. Go home.
        if (screen === 'match') {
          wanted = false;
          rejoining = false;
          error = 'errBadToken';
          screen = 'home';
          break;
        }
        if (old && !rejoining) {
          rejoining = true;
          error = null;
          send({ type: 'join-room', code: old.code, name: nameToSend() });
          break;
        }
      }
      error = rejoining ? 'errBadToken' : ERRORS[code] ?? 'errBadMessage';
      if (me === null) {               // not in a room: stop coming back, and show the home screen
        wanted = false;
        rejoining = false;
        if (screen === 'room' || screen === 'match') screen = 'home';
      }
      break;
    }
    default:
      return;   // match messages: the next step
  }
  render();
}

// ------------------------------------------------------------------ screens

const NAME_KEY = 'playerName';
const playerName = () => localStorage.getItem(NAME_KEY) ?? '';

function render(): void {
  if (screen === 'match') { ctx.onConnection(); return; }
  ctx.leftMatch();
  ctx.show(() => {
    const body = screen === 'home' ? home()
      : screen === 'create' ? createRoom()
      : screen === 'join' ? joinRoom()
      : waitingRoom();
    return h('section', { class: 'online' },
      status === 'connecting' ? h('p', { class: 'connecting' }, t('connecting')) : null,
      wanted && status === 'idle' ? h('p', { class: 'connecting' }, t('reconnecting')) : null,
      error ? h('p', { class: 'error' }, t(error)) : null,
      body);
  });
}

function nameField(): HTMLInputElement {
  const input = h('input', { value: playerName(), maxlength: '16', placeholder: t('yourName'), 'aria-label': t('yourName') });
  input.addEventListener('input', () => localStorage.setItem(NAME_KEY, input.value));
  return input;
}

/** The name the server gets: what the player typed, or "Player" in the current language. */
const nameToSend = () => [...(playerName().trim() || t('playerN', { n: '' }).trim())].slice(0, 16).join('');

function home(): HTMLElement {
  return h('div', { class: 'home' },
    h('h2', {}, t('playOnline')),
    h('label', { class: 'field' }, h('span', {}, t('yourName')), nameField()),
    h('div', { class: 'home-buttons' },
      button(t('createRoom'), () => { error = null; screen = 'create'; render(); }, 'primary'),
      button(t('joinRoom'), () => { error = null; screen = 'join'; render(); }, 'primary'),
      button(t('findMatch'), () => goOnline({ type: 'find-match', name: nameToSend() }), 'primary')),
    h('p', { class: 'muted small' }, t('findMatchHint')),
    h('h2', {}, t('playOffline')),
    button(t('vsBotsHere'), () => { error = null; ctx.playOnThisPhone(); }),
    h('p', { class: 'muted small' }, t('serverAddress', { url: serverUrl() })),
  );
}

let createMode: 'solo' | 'teams' = 'solo';
let createSeats = 4;

function createRoom(): HTMLElement {
  const choice = <V extends string | number>(values: V[], current: V, label: (v: V) => string, set: (v: V) => void) =>
    h('div', { class: 'choices' }, ...values.map((v) => {
      const b = button(label(v), () => { set(v); render(); }, v === current ? 'chosen' : '');
      b.setAttribute('aria-pressed', String(v === current));
      return b;
    }));
  return h('div', {},
    button(t('back'), () => { error = null; screen = 'home'; render(); }, 'small'),
    h('h2', {}, t('createRoom')),
    h('label', { class: 'field' }, h('span', {}, t('yourName')), nameField()),
    h('h3', {}, t('mode')),
    choice<'solo' | 'teams'>(['solo', 'teams'], createMode, (m) => t(m === 'solo' ? 'modeSolo' : 'modeTeams'), (m) => {
      createMode = m;
      if (m === 'teams' && createSeats % 2 === 1) createSeats = 4;   // teams need an even number of seats
    }),
    h('h3', {}, t('seats')),
    choice([2, 3, 4, 5, 6].filter((n) => createMode === 'solo' || n % 2 === 0), createSeats, String, (n) => { createSeats = n; }),
    h('p', { class: 'muted small' }, t('botsFillSeats')),
    button(t('create'), () => goOnline({ type: 'create-room', name: nameToSend(), mode: createMode, seats: createSeats }), 'primary'),
  );
}

function joinRoom(): HTMLElement {
  const code = h('input', {
    class: 'code-input', maxlength: '4', autocomplete: 'off', autocapitalize: 'characters',
    placeholder: 'K7P2', 'aria-label': t('roomCode'), dir: 'ltr',
  });
  const join = () => {
    const value = code.value.trim().toUpperCase();
    if (value.length !== 4) { error = 'errRoomNotFound'; render(); return; }
    goOnline({ type: 'join-room', code: value, name: nameToSend() });
  };
  code.addEventListener('keydown', (e) => { if (e.key === 'Enter') join(); });
  window.setTimeout(() => code.focus(), 0);
  return h('div', {},
    button(t('back'), () => { error = null; screen = 'home'; render(); }, 'small'),
    h('h2', {}, t('joinRoom')),
    h('label', { class: 'field' }, h('span', {}, t('yourName')), nameField()),
    h('label', { class: 'field' }, h('span', {}, t('roomCode')), code),
    button(t('join'), join, 'primary'),
  );
}

/** The player's name as shown: bots get "Bot n" in the current language. */
function shownName(p: RoomPlayer, r: RoomView): string {
  if (!p.bot) return p.name;
  return t('botName', { n: r.players.filter((x) => x.bot).indexOf(p) + 1 });
}

function playerList(r: RoomView): HTMLElement {
  const rows = r.players.map((p, i) => h('li', { class: p.connected ? '' : 'away' },
    h('span', { class: 'dot', style: `background:${PLAYER_COLOURS[i] ?? '#999'}` }),
    h('strong', {}, (p.bot ? '🤖 ' : '') + shownName(p, r)),
    p.id === me ? h('span', { class: 'muted' }, ` (${t('you')})`) : null,
    p.id === r.host && !r.matchmaking ? h('span', { class: 'tag' }, t('host')) : null,
    r.mode === 'teams' && p.team ? h('span', { class: 'tag' }, t('teamN', { team: teamLabel(p.team) })) : null,
    h('span', { class: 'muted' }, p.hero ? ` · ${heroName(p.hero).split(/[,،]/)[0]}` : ` · ${t('noHeroYet')}`),
    p.connected ? null : h('span', { class: 'error small' }, ` · ${t('disconnected')}`),
  ));
  const free = r.seats - r.players.length;
  for (let i = 0; i < free; i++) rows.push(h('li', { class: 'muted' }, t('emptySeat')));
  return h('ul', { class: 'room-players' }, ...rows);
}

const teamLabel = (team: TeamId) => (getLang() === 'ar' ? { A: 'أ', B: 'ب', C: 'ج' }[team] : team);

function waitingRoom(): HTMLElement {
  const r = room;
  if (!r) return h('p', { class: 'muted' }, t('connecting'));
  const mine = r.players.find((p) => p.id === me);
  const taken = new Set(r.players.filter((p) => p.id !== me && p.hero).map((p) => p.hero));
  const heroes = h('div', { class: 'choices heroes' }, ...HEROES.map((hero) => {
    const b = button(heroName(hero).split(/[,،]/)[0]!, () => act({ type: 'pick-hero', hero }), mine?.hero === hero ? 'chosen' : '');
    b.disabled = taken.has(hero);
    b.title = heroName(hero);
    return b;
  }));
  const teams: TeamId[] = r.seats === 6 ? ['A', 'B', 'C'] : ['A', 'B'];
  const countdown = r.matchmaking && r.startsAt !== undefined ? h('p', { class: 'countdown', id: 'room-countdown' }) : null;
  if (countdown) tickCountdown(r.startsAt!);
  const isHost = r.host === me && !r.matchmaking;
  return h('div', { class: 'waiting' },
    r.matchmaking
      ? h('div', {}, h('h2', {}, t('findingMatch')), countdown, h('p', { class: 'muted small' }, t('matchStartsWhen', { n: r.seats })))
      : h('div', {},
        h('h2', {}, t('waitingRoom')),
        h('p', {}, t('shareCode')),
        h('p', { class: 'room-code' }, h('span', { dir: 'ltr' }, r.code))),
    notice ? h('p', { class: 'notice' }, notice) : null,
    h('h3', {}, t('playersCount', { n: r.players.length, seats: r.seats })),
    playerList(r),
    h('h3', {}, t('pickHero')),
    heroes,
    r.mode === 'teams'
      ? h('div', {}, h('h3', {}, t('pickTeam')),
        h('div', { class: 'choices' }, ...teams.map((team) =>
          button(t('teamN', { team: teamLabel(team) }), () => act({ type: 'pick-team', team }), mine?.team === team ? 'chosen' : ''))))
      : null,
    botLevelBlock(r, isHost),
    h('h3', {}, t('quickChat')),
    quickChatButtons(),
    chatLog.length ? h('ul', { class: 'chat-log' }, ...chatLog.map((c) => h('li', {}, chatLine(c)))) : null,
    isHost ? h('p', { class: 'muted small' }, t('hostStartHint')) : null,
    isHost ? button(t('startMatch'), () => act({ type: 'start-match' }), 'primary') : null,
    !isHost && !r.matchmaking ? h('p', { class: 'muted' }, t('waitingForHost')) : null,
    h('div', { class: 'row' }, button(t('leaveRoom'), () => { goOffline(); screen = 'home'; render(); }, 'small')),
  );
}

const BOT_LEVELS: BotLevel[] = ['easy', 'normal', 'hard'];
const BOT_LEVEL_KEY: Record<BotLevel, Key> = { easy: 'botEasy', normal: 'botNormal', hard: 'botHard' };

/** (#105) One level for every bot in the room. The host of a private room picks it; everyone else sees it. */
function botLevelBlock(r: RoomView, isHost: boolean): HTMLElement | null {
  const level = r.botLevel ?? 'normal';
  if (!isHost) return h('p', { class: 'muted small' }, t('botLevelIs', { level: t(BOT_LEVEL_KEY[level]) }));
  return h('div', {},
    h('h3', {}, t('botLevel')),
    h('div', { class: 'choices' }, ...BOT_LEVELS.map((l) => {
      const b = button(t(BOT_LEVEL_KEY[l]), () => act({ type: 'set-bot-level', level: l }), l === level ? 'chosen' : '');
      b.setAttribute('aria-pressed', String(l === level));
      return b;
    })),
    h('p', { class: 'muted small' }, t('botLevelHint')));
}

// ------------------------------------------------------------------ quick chat (#106)

const PHRASES: QuickChat[] = ['good-luck', 'ready', 'lets-go'];
const PHRASE_KEY: Record<QuickChat, Key> = { 'good-luck': 'chatGoodLuck', ready: 'chatReady', 'lets-go': 'chatLetsGo' };
const CHAT_GAP_MS = 2200;                   // the server's limit is one every 2 s per person; 0.2 s more, so a
                                            // slow network can't bring two messages to the server too close together
const BUBBLE_MS = 4000;                     // how long a message shows during the match

interface Chat { from: string; phrase: QuickChat; at: number }
let chatLog: Chat[] = [];                   // the latest messages, newest first (the waiting room shows them)
let lastSent = 0;
let chatTimer = 0;

function heardChat(m: { from: string; phrase: QuickChat }): void {
  chatLog = [{ from: m.from, phrase: m.phrase, at: Date.now() }, ...chatLog].slice(0, 5);
  window.clearTimeout(chatTimer);
  chatTimer = window.setTimeout(render, BUBBLE_MS + 50);   // the match bubble goes away
  render();
}

/** "Name: Good luck!", with the sender's name as the room shows it. */
function chatLine(c: Chat): string {
  const p = room?.players.find((x) => x.id === c.from);
  const name = p ? shownName(p, room!) : '?';
  return t('chatSays', { name: c.from === me ? `${name} (${t('you')})` : name, phrase: t(PHRASE_KEY[c.phrase]) });
}

/** The three buttons. They rest for 2 s after a send, like the server, so no message is lost without a word. */
export function quickChatButtons(): HTMLElement {
  const wait = lastSent + CHAT_GAP_MS - Date.now();
  const row = h('div', { class: 'choices chat-buttons' }, ...PHRASES.map((phrase) => {
    const b = button(t(PHRASE_KEY[phrase]), () => {
      if (Date.now() - lastSent < CHAT_GAP_MS) return;
      lastSent = Date.now();
      send({ type: 'quick-chat', phrase });
      row.querySelectorAll('button').forEach((x) => { x.disabled = true; });
      window.setTimeout(() => row.querySelectorAll('button').forEach((x) => { x.disabled = false; }), CHAT_GAP_MS);
    }, 'small');
    b.disabled = wait > 0;
    return b;
  }));
  if (wait > 0) window.setTimeout(() => row.querySelectorAll('button').forEach((x) => { x.disabled = false; }), wait);
  return row;
}

/** During the match: the latest message for a few seconds, else null. */
export function chatBubble(): string | null {
  const c = chatLog[0];
  return c && Date.now() - c.at < BUBBLE_MS ? chatLine(c) : null;
}

/** Updates the matchmaking countdown twice a second, as long as it is on screen. One timer at a time. */
let countdownTimer = 0;
function tickCountdown(startsAt: number): void {
  window.clearInterval(countdownTimer);
  const tick = () => {
    const el = document.getElementById('room-countdown');
    if (!el) { window.clearInterval(countdownTimer); return; }
    el.textContent = t('startsIn', { s: Math.max(0, Math.ceil((startsAt - serverNow()) / 1000)) });
  };
  window.setTimeout(tick, 0);
  countdownTimer = window.setInterval(tick, 500);
}

// ------------------------------------------------------------------ entry points

export function initOnline(context: Context): void {
  ctx = context;
  // Coming back to the page with a saved seat (a reload, or the phone slept): reconnect to it.
  if (loadSession()) { wanted = true; screen = 'room'; connect(); }
}

/** For main.ts during the match. */
export const sendMatch = (message: ClientMessage) => send(message);
export const onlineNow = () => serverNow();
export const onlineMe = () => me;
export const onlineRoom = () => room;
/** "Connecting…" or "Connection lost…" while the connection is down, else null. */
export const connectionText = (): string | null =>
  status === 'open' ? null : t(status === 'connecting' ? 'connecting' : 'reconnecting');
/** Leaves the room or match and goes back to the home screen. */
export function leaveOnline(): void {
  goOffline();
  screen = 'home';
  render();
}

export function homeScreen(): void {
  if (!wanted) screen = 'home';
  render();
}
