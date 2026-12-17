// Browser prototype (#9, #46): you against Sadok's bots, in landscape. More friends can join on
// the same phone (it is passed between them). The engine decides everything; this file only shows
// screens and collects answers and orders. Online (#88), the same screens follow the server's
// messages instead of the engine running here: see "the online match" at the end.
import type {
  Answer, Army, Battle, Building, GovernorateState, HeroId, MatchEvent, MatchState, Order, OrderError, Player,
  PlayerView, Question, Resource, Rng, RoundResultView, SeenOrder, SeenOrders, Standing, UnitType, Units,
} from '@game/engine';
import {
  ECONOMY, FRIENDS, RuleError, START, TIMING, assaultWinChance, beginRoundQuestion, beginSplitQuestion, botAnswer,
  botCapital, botOrders, botPick, buildingCost, checkOrders, correctPlayers, createMatch, createRng, emptyUnits, endRound,
  endRoundQuestion, endSplitQuestion, isGreatWar, leaderOf, pickGovernorate, pickableGovernorates, questionMs,
  rankAnswers, resolveRound, roundSeed, standings, startWar, totalUnits, UNIT_TYPES, unitsCost, viewFor,
} from '@game/engine';
import { GOVERNORATES, GOVERNORATE_LIST, QuestionDeck } from './data.ts';
import { button, h } from './dom.ts';
import {
  chatBubble, connectionText, homeScreen, initOnline, leaveOnline, onlineMe, onlineNow, onlineRoom, quickChatButtons, sendMatch,
} from './online.ts';
import type { MatchMessage, QuestionView } from './online.ts';
import {
  buildingName, getLang, heroName, heroSpell, orderErrorText, regionName, resourceName, setLang, sizeName, t,
  terrainName, unitName,
} from './i18n.ts';
import type { Key } from './i18n.ts';
import type { ArmyMove, Fog, Hit } from './map.ts';
import { PLAYER_COLOURS, SIZE_LETTER, animateRound, playerColour, renderMap, seen, seenArmy, skipAnimation } from './map.ts';
import './style.css';

const HEROES: HeroId[] = ['veyra', 'korrik', 'draxen', 'brakka', 'tivor', 'mirell'];
const app = document.querySelector<HTMLDivElement>('#app')!;

let match: MatchState;
let deck: QuestionDeck;
let botRng: Rng;
let botIds = new Set<string>();
let unnamed = new Set<string>();   // people who typed no name: "Player n" in the current language
let clock = 0;               // virtual server time (ms): the engine's timers run on it, not on the wall clock
let redraw: () => void = () => {};
let stopTimer: () => void = () => {};
let helpOpen = false;              // the help panel: how to give orders, and what the map shows
let onlineGame = false;            // true while this page plays a match on the server (#88)
/** The match time: the server's clock online, the virtual clock on one phone. */
const nowMs = () => (onlineGame ? onlineNow() : clock);

// ------------------------------------------------------------------ helpers

/** Shows a screen. A game screen (the map with its HUD) fills the phone and has no top bar. */
function show(build: () => Node, game = false): void {
  stopTimer();
  stopTimer = () => {};
  app.className = game ? 'in-game' : '';
  redraw = () => {
    app.replaceChildren(...(game ? [] : [topBar()]), build(), h('div', { class: 'rotate' }, t('rotate')));
  };
  redraw();
  window.scrollTo(0, 0);
}

const langButton = () => button(t('language'), () => { setLang(getLang() === 'ar' ? 'en' : 'ar'); redraw(); }, 'lang');

function topBar(): HTMLElement {
  return h('header', { class: 'top' }, h('strong', {}, t('title')), langButton());
}

// Bots get their name in the current language ("Bot 2" / "روبوت 2"); people keep the name they typed.
const nameOf = (id: string | null): string => {
  if (id === null) return t('neutral');
  if (botIds.has(id)) return t('botName', { n: [...botIds].indexOf(id) + 1 });
  if (unnamed.has(id)) return t('playerN', { n: match.players.findIndex((p) => p.id === id) + 1 });
  return match.players.find((p) => p.id === id)?.name ?? id;
};
/** A list of names with the comma of the current language. */
const listOf = (names: string[]) => names.join(getLang() === 'ar' ? '، ' : ', ');
const govName = (id: string) => GOVERNORATES[id]!.name[getLang()];
const chip = (id: string | null) => h('span', { class: 'chip', style: `background:${playerColour(match, id)}` }, nameOf(id));
const shortHero = (hero: HeroId) => heroName(hero).split(/[,،]/)[0]!;
const humans = () => match.players.filter((p) => !botIds.has(p.id));
const owned = (playerId: string) => Object.keys(match.governorates).filter((id) => match.governorates[id]!.owner === playerId);
const ownsGov = (playerId: string, id: string) => match.governorates[id]!.owner === playerId;

/** Where an army can go from `start`: a neighbour, or two steps through one of the player's governorates. */
function reachableFrom(playerId: string, start: string): string[] {
  const one = GOVERNORATES[start]!.neighbours;
  const two = one.filter((m) => ownsGov(playerId, m)).flatMap((mid) => GOVERNORATES[mid]!.neighbours);
  return [...new Set([...one, ...two])].filter((x) => x !== start);
}
function pathBetween(playerId: string, start: string, target: string): string[] {
  if (GOVERNORATES[start]!.neighbours.includes(target)) return [start, target];
  const mid = GOVERNORATES[start]!.neighbours.find((m) => ownsGov(playerId, m) && GOVERNORATES[m]!.neighbours.includes(target));
  return mid ? [start, mid, target] : [start, target];
}

function unitsText(u: Units): string {
  const parts = UNIT_TYPES.filter((k) => u[k] > 0).map((k) => `${u[k]} ${unitName(k)}`);
  return parts.length ? parts.join(getLang() === 'ar' ? '، ' : ', ') : '0';
}

function sumUnits(list: Units[]): Units {
  const total = emptyUnits();
  for (const u of list) for (const k of UNIT_TYPES) total[k] += u[k];
  return total;
}

function answerText(q: Question): string {
  if (q.kind === 'choice') return q.options![getLang()][q.answer]!;
  if (q.kind === 'true-false') return q.answer === 1 ? t('true') : t('false');
  return String(q.answer);
}

/** Pass-the-phone, only when more than one person plays on this phone. */
function passTo(playerId: string, then: () => void): void {
  if (humans().length <= 1) { then(); return; }
  show(() => h('section', { class: 'pass' },
    h('h2', {}, t('passTo', { name: nameOf(playerId) })),
    h('p', {}, t('passHint')),
    button(t('ready'), then, 'primary'),
  ));
}

// ------------------------------------------------------------------ setup

interface Seat { name: string; hero: HeroId; bot: boolean }
const seats: Seat[] = [
  { name: '', hero: 'veyra', bot: false },
  { name: '', hero: 'korrik', bot: true },
  { name: '', hero: 'draxen', bot: true },
  { name: '', hero: 'brakka', bot: true },
];
let warMinutes = 20;              // the design's 20-minute war; 5 and 10 are quicker test matches

function seatName(i: number): string {
  const s = seats[i]!;
  if (s.bot) return t('botName', { n: seats.slice(0, i + 1).filter((x) => x.bot).length });
  return s.name.trim() || t('playerN', { n: i + 1 });
}

function setupScreen(): void {
  show(() => {
    const list = h('div', { class: 'players' });
    seats.forEach((p, i) => {
      const hero = h('select', { 'aria-label': t('hero') });
      for (const id of HEROES) {
        const o = h('option', { value: id }, heroName(id));
        if (id === p.hero) o.selected = true;
        hero.append(o);
      }
      // Heroes are unique (design v0.5): taking one another seat has swaps the two.
      hero.addEventListener('change', () => {
        const next = hero.value as HeroId;
        const other = seats.find((s) => s !== p && s.hero === next);
        if (other) other.hero = p.hero;
        p.hero = next;
        redraw();
      });
      let who: HTMLElement;
      if (p.bot) who = h('span', { class: 'bot-name' }, `🤖 ${seatName(i)}`);
      else {
        const name = h('input', { value: p.name, placeholder: t('playerN', { n: i + 1 }), 'aria-label': t('name') });
        name.addEventListener('input', () => { p.name = name.value; });
        who = name;
      }
      list.append(h('div', { class: 'player-row' },
        h('span', { class: 'dot', style: `background:${PLAYER_COLOURS[i]}` }),
        who, hero,
        seats.length > START.minPlayers ? button(t('remove'), () => { seats.splice(i, 1); redraw(); }, 'small') : null,
      ));
    });
    const freeHero = () => HEROES.find((x) => !seats.some((s) => s.hero === x))!;
    const minutes = h('select', { 'aria-label': 'minutes' });
    for (const m of [5, 10, 20]) {
      const o = h('option', { value: String(m) }, `${m} min`);
      if (m === warMinutes) o.selected = true;
      minutes.append(o);
    }
    minutes.addEventListener('change', () => { warMinutes = Number(minutes.value); });
    const start = button(t('start'), startMatch, 'primary');
    start.disabled = !seats.some((s) => !s.bot);
    return h('section', { class: 'setup' },
      button(t('back'), homeScreen, 'small'),
      h('p', { class: 'muted' }, `${t('subtitle')} · ${t('vsBots')}`),
      h('h2', {}, t('players')),
      list,
      h('p', { class: 'muted small' }, t('heroTaken')),
      seats.length < START.maxPlayers
        ? h('div', { class: 'row' },
          button(t('addBot'), () => { seats.push({ name: '', hero: freeHero(), bot: true }); redraw(); }),
          button(t('addPlayer'), () => { seats.push({ name: '', hero: freeHero(), bot: false }); redraw(); }))
        : null,
      h('div', { class: 'row' }, minutes),
      start,
    );
  });
}

function startMatch(): void {
  onlineGame = false;
  const seedSecret = Math.random().toString(36).slice(2);
  const matchId = `local-${Date.now()}`;
  clock = 1_000_000;
  deck = new QuestionDeck(createRng(`${matchId}:questions:${seedSecret}`));
  botRng = createRng(`${matchId}:bots:${seedSecret}`);
  const players = seats.map((s, i) => ({ id: `p${i + 1}`, name: seatName(i), hero: s.hero }));
  botIds = new Set(players.filter((_, i) => seats[i]!.bot).map((p) => p.id));
  unnamed = new Set(players.filter((_, i) => !seats[i]!.bot && !seats[i]!.name.trim()).map((p) => p.id));
  match = createMatch({ matchId, mode: 'solo', players, governorates: GOVERNORATE_LIST, seedSecret, now: clock });
  splitTurn();
}

// ------------------------------------------------------------------ questions

/** Bots answer at once (with their own delay); each person answers in turn. Time counts from when they see it. */
function askEveryone(question: Question, limitMs: number, heading: () => string, done: (answers: Answer[]) => void): void {
  const answers: Answer[] = [];
  for (const id of botIds) {
    if (!match.players.some((p) => p.id === id)) continue;
    const a = botAnswer(question, limitMs, botRng);
    answers.push({ playerId: id, questionId: question.id, value: a.value, receivedAt: clock + a.delayMs });
  }
  const ids = humans().map((p) => p.id);
  const next = (i: number): void => {
    if (i >= ids.length) { done(answers); return; }
    const id = ids[i]!;
    passTo(id, () => askOne(question, limitMs, heading, id, (value, ms) => {
      if (value !== null) answers.push({ playerId: id, questionId: question.id, value, receivedAt: clock + ms });
      next(i + 1);
    }));
  };
  next(0);
}

function askOne(q: Question, limitMs: number, heading: () => string, playerId: string, done: (value: number | null, ms: number) => void): void {
  const shownAt = performance.now();
  let finished = false;
  const finish = (value: number | null) => {
    if (finished) return;
    finished = true;
    clearInterval(timer);
    const ms = performance.now() - shownAt;
    done(ms <= limitMs ? value : null, ms);
  };
  const timer = window.setInterval(() => {
    const left = Math.max(0, Math.ceil((limitMs - (performance.now() - shownAt)) / 1000));
    const el = document.querySelector('.countdown');
    if (el) el.textContent = t('timeLeft', { s: left });
    if (left === 0 && !finished) {
      finished = true;
      clearInterval(timer);
      show(() => h('section', {}, h('p', {}, t('tooLate')), button(t('continue'), () => done(null, limitMs + 1), 'primary')));
    }
  }, 200);

  show(() => {
    const lang = getLang();
    const body = h('section', { class: 'question' },
      h('div', { class: 'muted' }, `${heading()} · ${nameOf(playerId)}`),
      h('div', { class: 'countdown' }, t('timeLeft', { s: Math.ceil(limitMs / 1000) })),
      h('h2', {}, q.text[lang]),
    );
    if (q.kind === 'choice') {
      const grid = h('div', { class: 'options' });
      q.options![lang].forEach((label, i) => grid.append(button(label, () => finish(i), 'option')));
      body.append(grid);
    } else if (q.kind === 'true-false') {
      body.append(h('div', { class: 'options two' },
        button(`✓ ${t('true')}`, () => finish(1), 'option true'),
        button(`✗ ${t('false')}`, () => finish(0), 'option false')));
    } else {
      const input = h('input', { type: 'number', inputmode: 'decimal', 'aria-label': t('yourAnswer'), placeholder: t('yourAnswer') });
      const send = () => { if (input.value.trim() !== '') finish(Number(input.value)); };
      input.addEventListener('keydown', (e) => { if (e.key === 'Enter') send(); });
      body.append(h('div', { class: 'row' }, input, button(t('submit'), send, 'primary')));
      setTimeout(() => input.focus(), 0);
    }
    return body;
  });
}

// ------------------------------------------------------------------ the split

function splitTurn(): void {
  if (match.phase !== 'split') { capitalTurn(); return; }
  const q = deck.draw();
  match = beginSplitQuestion(match, q, clock);
  const limit = match.phaseEndsAt - clock;
  // Headings are functions, so a language switch on the screen changes them too.
  const n = match.split!.questionIndex + 1;
  const heading = () => t('splitTitle', { n, total: START.splitQuestions });
  askEveryone(q, limit, heading, (answers) => {
    const ranking = rankAnswers(q, answers);
    match = endSplitQuestion(match, q, answers, clock + limit);
    clock += limit;
    show(() => h('section', {},
      h('h2', {}, heading()),
      h('p', {}, q.text[getLang()]),
      h('p', { class: 'answer' }, t('answerWas', { answer: answerText(q) })),
      h('p', {}, q.kind === 'number'
        ? ranking.map((id) => `${nameOf(id)}: ${answers.find((a) => a.playerId === id)?.value}`).join(' · ')
        : t('correctList', { names: listOf(ranking.map(nameOf)) || t('nobody') })),
      match.split!.pickOrder.length === 0 ? h('p', {}, t('nobodyRight')) : null,
      button(t('continue'), () => advancePicks([]), 'primary'),
    ));
  });
}

/** Bots pick at once; a person picks on the map. The bots' picks are shown before the next question. */
function advancePicks(log: string[]): void {
  while (match.phase === 'split' && match.split!.pickOrder.length) {
    const picker = match.split!.pickOrder[0]!;
    if (!botIds.has(picker)) { pickTurn(picker, log); return; }
    const at = botPick(match, picker, GOVERNORATES, botRng);
    match = pickGovernorate(match, picker, at, clock, GOVERNORATES);
    log.push(t('picked', { name: nameOf(picker), at: govName(at) }));
  }
  const next = () => (match.phase === 'split' ? splitTurn() : capitalTurn());
  if (log.length === 0) { next(); return; }
  show(() => gameScreen(humans()[0]!.id, {
    map: renderMap({ game: true, state: match, fog: { kind: 'all' } }),
    side: h('div', {}, h('h3', {}, t('botsPicked')), h('ul', { class: 'events' }, ...log.map((l) => h('li', {}, l))),
      button(t('continue'), next, 'primary')),
  }), true);
}

function pickTurn(picker: string, log: string[]): void {
  const pickable = new Set(pickableGovernorates(match, picker, GOVERNORATES));
  passTo(picker, () => show(() => gameScreen(picker, {
    map: renderMap({ game: true,
      state: match,
      fog: { kind: 'all' },
      selectable: (id) => pickable.has(id),
      onPick: (id) => {
        match = pickGovernorate(match, picker, id, clock, GOVERNORATES);
        advancePicks([]);
      },
    }),
    side: h('div', {},
      h('h3', {}, t('winnerPicks', { name: nameOf(picker) })),
      log.length ? h('ul', { class: 'events' }, ...log.map((l) => h('li', {}, l))) : null),
  }), true));
}

// ------------------------------------------------------------------ capitals

function capitalTurn(): void {
  const choices: Record<string, string> = {};
  const players = match.players.filter((p) => owned(p.id).length > 0);
  for (const p of players) {
    if (!botIds.has(p.id)) continue;
    const at = botCapital(match, p.id, GOVERNORATES);
    if (at !== undefined) choices[p.id] = at;
  }
  const people = players.filter((p) => !botIds.has(p.id));
  const next = (i: number): void => {
    if (i >= people.length) {
      const first = deck.draw();
      match = startWar(match, choices, first, clock, GOVERNORATES);
      // Prototype setting: a shorter war than the design's 20 minutes, chosen at setup.
      match.warEndsAt = clock + warMinutes * 60_000;
      roundQuestion(first);
      return;
    }
    const p = people[i]!;
    let chosen: string | null = null;
    passTo(p.id, () => show(() => gameScreen(p.id, {
      map: renderMap({ game: true,
        state: match,
        fog: { kind: 'player', view: viewFor(match, p.id, GOVERNORATES) },
        selectable: (id) => match.governorates[id]!.owner === p.id,
        selected: chosen ? [chosen] : [],
        onPick: (id) => { chosen = id; redraw(); },
      }),
      side: h('div', {},
        h('h3', {}, t('capitalTitle', { name: nameOf(p.id) })),
        h('p', { class: 'muted' }, t('capitalHint')),
        chosen ? button(`${t('confirm')}: ${govName(chosen)}`, () => { choices[p.id] = chosen!; next(i + 1); }, 'primary') : null),
    }), true));
  };
  next(0);
}

// ------------------------------------------------------------------ the game screen and its HUD

interface GameParts { map: HTMLElement; side: Node; hero?: Node }

/** Landscape: the map in the middle; money top left, round and timer top centre, ranking right, hero bottom left. */
function gameScreen(viewer: string, parts: GameParts): HTMLElement {
  const me = match.players.find((p) => p.id === viewer)!;
  const troops = owned(viewer).reduce((n, id) => n + totalUnits(match.governorates[id]!.units), 0);
  const money = h('div', { class: 'hud tl' },
    chip(viewer),
    h('div', { class: 'money' },
      h('span', { class: 'res attack', title: resourceName('attack') }, `⚔ ${me.attack}`),
      h('span', { class: 'res defence', title: resourceName('defence') }, `🛡 ${me.defence}`)),
    h('div', { class: 'muted small' }, t('troops', { n: troops })),
  );
  const war = match.phase !== 'lobby' && match.phase !== 'split' && match.phase !== 'capital';
  const minutesLeft = Math.max(0, Math.ceil(((match.warEndsAt ?? nowMs()) - nowMs()) / 60_000));
  const top = h('div', { class: 'hud tc' },
    war ? h('strong', {}, t('hudRound', { n: match.round })) : h('strong', {}, t('title')),
    war ? h('span', {}, ` · ${t('hudLeft', { m: minutesLeft })}`) : null,
    h('span', { class: 'planning-timer' }),
    war && isGreatWar(match, nowMs()) ? h('div', { class: 'great-war' }, t('greatWar')) : null,
    button(t('help'), () => { helpOpen = !helpOpen; if (!helpOpen) localStorage.setItem('howToSeen', '1'); redraw(); }, helpOpen ? 'help on' : 'help'),
    langButton(),
  );
  const { ranking } = standings(match);
  const rank = h('div', { class: 'hud rank' }, h('div', { class: 'muted small' }, t('ranking')),
    h('ol', {}, ...ranking.map((s) => {
      const p = match.players.find((x) => x.id === s.player)!;
      return h('li', { class: s.player === viewer ? 'me' : '' },
        h('span', { class: 'dot', style: `background:${playerColour(match, s.player)}` }),
        h('span', { class: 'who' }, `${botIds.has(p.id) ? '🤖 ' : ''}${nameOf(p.id)}`,
          isReady(p.id) ? h('span', { class: 'ready-mark', title: t('playerDone') }, ' ✓') : null),
        h('span', { class: 'muted small' }, shortHero(p.hero)),
        h('b', {}, String(s.governorates)));
    })));
  const connection = onlineGame ? connectionText() : null;
  const chat = onlineGame ? chatBubble() : null;
  return h('section', { class: 'game', dir: getLang() === 'ar' ? 'rtl' : 'ltr' },
    money, top, rank,
    connection ? h('div', { class: 'hud toast' }, connection) : matchNote ? h('div', { class: 'hud toast error' }, matchNote) : null,
    chat ? h('div', { class: 'hud chat-bubble' }, `💬 ${chat}`) : null,
    h('div', { class: 'map-area' }, parts.map),
    h('div', { class: 'hud bl' }, parts.hero ?? heroCard(me.hero, viewer)),
    h('div', { class: 'side' }, parts.side, onlineGame ? h('div', { class: 'chat-bar' }, quickChatButtons()) : null),
    helpOpen ? helpPanel() : null,
  );
}

/** Playtest #58: giving orders and the map's numbers were confusing. One panel explains both. */
function helpPanel(): HTMLElement {
  const close = () => { helpOpen = false; localStorage.setItem('howToSeen', '1'); redraw(); };
  const mark = (cls: string, text: string) => h('span', { class: `mark ${cls}` }, text);
  const lang = getLang();
  const row = (sample: Node, text: string) => h('li', {}, h('span', { class: 'sample' }, sample), h('span', {}, text));
  return h('div', { class: 'help-overlay' }, h('div', { class: 'help-card' },
    h('div', { class: 'help-cols' },
      h('div', {},
        h('h3', {}, t('howToTitle')),
        h('ol', { class: 'howto' }, ...(['howTo1', 'howTo2', 'howTo3', 'howTo4', 'howTo5'] as const).map((k) => h('li', {}, t(k)))),
        h('h3', {}, t('defendTitle')),
        h('ul', { class: 'howto' }, ...(['defendDigIn', 'defendSpoils'] as const).map((k) => h('li', {}, t(k))))),
      h('div', {},
        h('h3', {}, t('legendTitle')),
        h('ul', { class: 'legend-list' },
          row(mark('value', '2'), t('legendValue')),
          row(mark('army', '5'), t('legendArmy')),
          row(h('span', {}, mark('army', SIZE_LETTER[lang].small), mark('army', SIZE_LETTER[lang].medium), mark('army', SIZE_LETTER[lang].large)), t('legendSize')),
          row(mark('recruits', '+2'), t('legendRecruits')),
          row(mark('capital', '★'), t('legendCapital')),
          row(mark('hero', '⚑'), t('legendHero')),
          row(mark('fort', '▲ ◆ ◉'), t('legendBuildings')),
          row(h('span', {}, ...PLAYER_COLOURS.slice(0, 3).map((c) => h('span', { class: 'dot', style: `background:${c}` })), h('span', { class: 'dot', style: 'background:#d9d4c7' })), t('legendColours')),
        ))),
    h('div', { class: 'row' },
      button(t('gotIt'), close, 'primary'),
      onlineGame ? button(t('leaveMatch'), () => { helpOpen = false; leaveOnline(); }, 'small') : null),
  ));
}

function heroCard(hero: HeroId, playerId: string, extra?: Node): HTMLElement {
  const p = match.players.find((x) => x.id === playerId)!;
  return h('div', { class: 'hero-card' },
    h('div', { class: 'portrait', style: `background:${playerColour(match, playerId)}` }, shortHero(hero).slice(0, 1)),
    h('div', {},
      h('strong', {}, shortHero(hero)),
      h('div', { class: 'muted small' }, t('spellsLeft', { n: FRIENDS.spellsPerMatch - p.spellsUsed })),
      extra ?? null),
  );
}

// ------------------------------------------------------------------ the round

function roundQuestion(q: Question): void {
  const round = match.round;
  const heading = () => t('roundQuestionTitle', { n: round });
  const limit = questionMs(q, 'round');
  askEveryone(q, limit, heading, (answers) => {
    const correct = correctPlayers(q, answers);
    clock += limit;
    match = endRoundQuestion(match, q, answers, clock);
    show(() => h('section', {},
      h('h2', {}, heading()),
      h('p', {}, q.text[getLang()]),
      h('p', { class: 'answer' }, t('answerWas', { answer: answerText(q) })),
      h('p', {}, t('correctList', { names: listOf(correct.map(nameOf)) || t('nobody') })),
      button(t('continue'), planningTurns, 'primary'),
    ));
  });
}

function planningTurns(): void {
  const orders: Record<string, Order[]> = {};
  for (const p of match.players) {
    if (botIds.has(p.id)) orders[p.id] = botOrders(match, p.id, GOVERNORATES, botRng);
  }
  const people = humans();   // a rebel plans too: a gift, a rebel army (#106)
  const next = (i: number): void => {
    if (i >= people.length) { void resolve(orders); return; }
    const p = people[i]!;
    orders[p.id] = [];
    passTo(p.id, () => planningScreen(p.id, orders[p.id]!, () => next(i + 1)));
  };
  next(0);
}

// Midpoint of each size band, to estimate a hidden army (fog of war) for the win chance.
const SIZE_GUESS = { small: 2, medium: 5, large: 8.5 } as const;

/** The defender as the attacker sees it: exact where visible, else a guess from the size. */
function estimatedDefender(fog: Fog, at: string): { army: Army; fort: number } {
  const v = seen(match, fog, at);
  const units = v.units ?? (v.size ? { ...emptyUnits(), infantry: SIZE_GUESS[v.size] } : emptyUnits());
  // A hidden fort is unknown; capitals are public and start with a level-1 fort.
  const isCapital = match.players.some((p) => p.capital === at) || match.teams?.some((tm) => tm.capital === at);
  return { army: { player: v.owner, units }, fort: v.fort ?? (isCapital ? 1 : 0) };
}

const BUILDINGS: Building[] = ['fort', 'depot', 'watchtower'];
// Order errors that mean no spell at all this round, whatever the target.
const SPELL_BLOCKED = new Set(['rebel', 'no-spells-left', 'spell-cooldown', 'hero-wounded', 'one-spell']);

/** Online, planning follows the server: its timer, and every change of orders is sent to it. */
interface OnlinePlanning {
  endsAt: number;                                     // server time
  onChange: (orders: Order[]) => void;
  checked: () => (OrderError | null)[] | null;        // the server's last checks (orders-checked)
  banner: () => Node | null;                          // the round question's result
}

function planningScreen(playerId: string, orders: Order[], done: () => void, online?: OnlinePlanning): void {
  const me = match.players.find((p) => p.id === playerId)!;
  const fog: Fog = { kind: 'player', view: viewFor(match, playerId, GOVERNORATES) };
  let path: string[] = [];
  let units: Units = emptyUnits();
  let withHero = false;
  let recruitUnit: UnitType = 'infantry';
  let recruitCount = 1;
  let note: string | null = null;
  let spellMode = false;
  let spellTargets: string[] = [];
  // (#106) A rebel's two orders: a gift of resources to a player, and a rebel army in a former governorate.
  let giftTo: string | null = null;
  let giftAmount = { attack: 0, defence: 0 };
  let rebelAt: string | null = null;
  let rebelUnits: Units = emptyUnits();

  const sentFrom = (start: string): Units => {
    const sent = emptyUnits();
    for (const o of orders) if (o.type === 'move' && o.path[0] === start) for (const k of UNIT_TYPES) sent[k] += o.units[k];
    return sent;
  };
  const owns = (id: string) => ownsGov(playerId, id);
  const reachable = (start: string) => reachableFrom(playerId, start);
  const pathTo = (start: string, target: string) => pathBetween(playerId, start, target);
  const changed = () => online?.onChange(orders);
  // Resources the orders so far will spend (paid after the battles, docs/decisions.md).
  const spent = () => {
    let attack = 0, defence = 0;
    for (const o of orders) {
      if (o.type === 'recruit') attack += ECONOMY.unitCost[o.unit] * o.count;
      if (o.type === 'phantom') attack += ECONOMY.phantomCost;
      if (o.type === 'build') defence += buildingCost(me, o.at, o.building);
      if (o.type === 'gift') { attack += o.attack ?? 0; defence += o.defence ?? 0; }
      if (o.type === 'rebel-recruit') attack += unitsCost(o.units);
    }
    return { attack, defence };
  };
  const errorOf = (order: Order) => checkOrders(match, GOVERNORATES, playerId, [...orders, order]).at(-1) ?? null;
  const addOrder = (order: Order) => {
    orders.push(order);
    path = []; units = emptyUnits(); withHero = false; recruitCount = 1; note = null; spellMode = false; spellTargets = [];
    giftTo = null; giftAmount = { attack: 0, defence: 0 }; rebelAt = null; rebelUnits = emptyUnits();
    changed();
    redraw();
  };
  const bonusTo = (): Resource => {
    const o = orders.find((x) => x.type === 'bonus');
    return o?.type === 'bonus' ? o.to : me.bonusTo;
  };
  const setBonus = (to: Resource) => {
    const i = orders.findIndex((x) => x.type === 'bonus');
    if (i >= 0) orders.splice(i, 1);
    if (to !== me.bonusTo) orders.push({ type: 'bonus', to });
    changed();
    redraw();
  };

  // Tap one of your governorates: recruit and build there. Tap it again to close.
  const tapOwn = (id: string) => {
    path = path.length === 1 && path[0] === id ? [] : [id];
    note = null;
    redraw();
  };
  // Drag from your governorate to a target: the move panel opens with every free unit chosen.
  const dragTo = (from: string, to: string) => {
    if (!reachable(from).includes(to)) { note = t('notReachable'); path = []; redraw(); return; }
    path = pathTo(from, to);
    const left = match.governorates[from]!.units;
    const sent = sentFrom(from);
    units = emptyUnits();
    for (const k of UNIT_TYPES) units[k] = Math.max(0, left[k] - sent[k]);
    withHero = me.heroAt === from;
    note = null;
    redraw();
  };

  // ---- the spell (bottom left)
  const spellOrder = (targets: string[] = [], move?: number): Order | null => {
    switch (me.hero) {
      case 'mirell': return { type: 'spell', hero: 'mirell' };
      case 'brakka': return me.heroAt ? { type: 'spell', hero: 'brakka', target: me.heroAt } : null;
      case 'korrik': return targets[0] ? { type: 'spell', hero: 'korrik', target: targets[0] } : null;
      case 'veyra': return targets.length === 2 ? { type: 'spell', hero: 'veyra', targets } : null;
      case 'tivor': return move !== undefined ? { type: 'spell', hero: 'tivor', move } : null;
      // Online, Draxen's spell is declared now; he changes one move at the reveal (#88).
      case 'draxen': return online ? { type: 'spell', hero: 'draxen' } : null;
    }
  };
  // Whether a spell is possible at all this round (a probe with any target).
  const spellBlocked = (): string | null => {
    if (me.hero === 'draxen' && !online) return t('spellLater');
    if (orders.some((o) => o.type === 'spell')) return orderErrorText('one-spell');
    const mine = owned(playerId);
    const enemy = Object.keys(match.governorates).filter((id) => !owns(id));
    const probe = spellOrder([mine[0] ?? '', ...enemy.slice(0, 1)], 0) ?? spellOrder(enemy.slice(0, 2)) ?? { type: 'spell', hero: me.hero } as Order;
    const err = errorOf(probe);
    return err && SPELL_BLOCKED.has(err) ? orderErrorText(err) : null;
  };
  const tryCast = (order: Order | null) => {
    if (!order) return;
    const err = errorOf(order);
    if (err) { note = orderErrorText(err); spellTargets = []; redraw(); return; }
    addOrder(order);
  };
  const castSpell = () => {
    path = []; note = null;
    if (me.hero === 'mirell' || me.hero === 'brakka' || me.hero === 'draxen') { tryCast(spellOrder()); return; }
    spellMode = !spellMode;
    spellTargets = [];
    redraw();
  };
  const spellTap = (id: string) => {
    if (me.hero === 'korrik') { tryCast(spellOrder([id])); return; }
    spellTargets = spellTargets.includes(id) ? spellTargets.filter((x) => x !== id) : [...spellTargets, id];
    if (spellTargets.length === 2) tryCast(spellOrder(spellTargets)); else redraw();
  };

  const costText = (n: number, r: Resource) => t('cost', { n, r: resourceName(r) });

  function recruitPanel(at: string): HTMLElement {
    const order: Order = { type: 'recruit', at, unit: recruitUnit, count: recruitCount };
    const error = errorOf(order);
    const types = h('div', { class: 'row' }, ...UNIT_TYPES.map((k) =>
      button(`${unitName(k)} (${ECONOMY.unitCost[k]})`, () => { recruitUnit = k; redraw(); }, k === recruitUnit ? 'small on' : 'small')));
    const add = button(`${t('recruit')} · ${costText(ECONOMY.unitCost[recruitUnit] * recruitCount, 'attack')}`, () => addOrder(order), 'primary');
    add.disabled = error !== null;
    return h('div', { class: 'box' },
      h('h4', {}, `${t('recruitHere')} · ${t('value')} ${GOVERNORATES[at]!.value}`),
      types,
      h('div', { class: 'stepper' },
        button('−', () => { recruitCount = Math.max(1, recruitCount - 1); redraw(); }, 'small'),
        h('b', {}, String(recruitCount)),
        button('+', () => { recruitCount = Math.min(10, recruitCount + 1); redraw(); }, 'small'),
        add),
      error ? h('p', { class: 'error' }, orderErrorText(error)) : null,
    );
  }

  function buildPanel(at: string): HTMLElement {
    const row = h('div', { class: 'row' });
    const errors: string[] = [];
    for (const b of BUILDINGS) {
      const order: Order = { type: 'build', at, building: b };
      const error = errorOf(order);
      const btn = button(`${buildingName(b)} · ${costText(buildingCost(me, at, b), 'defence')}`, () => addOrder(order), 'small');
      btn.disabled = error !== null;
      if (error) { btn.title = orderErrorText(error); errors.push(`${buildingName(b)}: ${orderErrorText(error)}`); }
      row.append(btn);
    }
    return h('div', { class: 'box' }, h('h4', {}, t('buildHere')), row,
      errors.length ? h('p', { class: 'muted small' }, errors.join(' · ')) : null);
  }

  function movePanel(): HTMLElement {
    const panel = h('div', { class: 'panel' });
    const start = path[0]!;
    const target = path[path.length - 1]!;
    const attacking = !owns(target);
    const available = match.governorates[start]!.units;
    const sent = sentFrom(start);
    const order: Order = { type: 'move', path, units, ...(withHero ? { withHero: true } : {}) };
    const error = errorOf(order);
    const g = GOVERNORATES[target]!;
    const targetSeen = seenArmy(match, fog, target);

    panel.append(
      h('p', {}, h('strong', {}, attacking ? t('attack') : t('move')), ' ',
        `${govName(start)}${path.length === 3 ? ` (${t('via')} ${govName(path[1]!)})` : ''} → ${govName(target)}`),
      h('p', { class: 'muted small' }, `${terrainName(g.terrain)} · ${nameOf(match.governorates[target]!.owner)}${targetSeen ? ` · ${'exact' in targetSeen ? unitsText(targetSeen.exact) : sizeName(targetSeen.size)}` : ''}`),
    );
    for (const k of UNIT_TYPES) {
      const max = available[k] - sent[k];
      if (max <= 0) continue;
      panel.append(h('div', { class: 'stepper' },
        h('span', {}, unitName(k)),
        button('−', () => { units = { ...units, [k]: Math.max(0, units[k] - 1) }; redraw(); }, 'small'),
        h('b', {}, String(units[k])),
        button('+', () => { units = { ...units, [k]: Math.min(max, units[k] + 1) }; redraw(); }, 'small'),
        h('span', { class: 'muted' }, `/ ${max}`),
      ));
    }
    if (me.heroAt === start) {
      const box = h('input', { type: 'checkbox', id: 'hero' });
      box.checked = withHero;
      box.addEventListener('change', () => { withHero = box.checked; redraw(); });
      panel.append(h('label', { class: 'row' }, box, `${t('withHero')} (${shortHero(me.hero)})`));
    }
    if (attacking && error === null && (totalUnits(units) > 0 || withHero)) {
      const attacker: Army = { player: playerId, units, ...(withHero ? { hero: me.hero } : {}) };
      const defender = estimatedDefender(fog, target);
      const chance = assaultWinChance(attacker, {
        at: target, terrain: g.terrain, fort: defender.fort as 0 | 1 | 2, defender: defender.army, leader: leaderOf(match),
      });
      const pct = Math.round(chance * 100);
      panel.append(h('p', { class: `chance ${pct >= 65 ? 'good' : pct >= 40 ? 'even' : 'bad'}` }, t('winChance', { p: pct })),
        h('p', { class: 'muted small' }, t('winChanceNote')));
    }
    if (error && (totalUnits(units) > 0 || withHero)) panel.append(h('p', { class: 'error' }, orderErrorText(error)));
    const add = button(t('addOrder'), () => addOrder(order), 'primary');
    add.disabled = error !== null || (totalUnits(units) === 0 && !withHero);
    const row = h('div', { class: 'row' }, add, button(t('cancel'), () => { path = []; redraw(); }));
    // A phantom army: shows as a large army moving to a neighbour at the reveal, and nothing moves.
    if (attacking && path.length === 2 && !me.rebel) {
      const phantom: Order = { type: 'phantom', from: start, to: target };
      const perr = errorOf(phantom);
      const pb = button(t('phantom', { c: ECONOMY.phantomCost }), () => addOrder(phantom), 'small');
      pb.disabled = perr !== null;
      if (perr) pb.title = orderErrorText(perr);
      row.append(pb);
    }
    panel.append(row);
    return panel;
  }

  /** (#106) A rebel gives resources to another player. */
  function giftPanel(left: { attack: number; defence: number }): HTMLElement {
    const others = match.players.filter((p) => p.id !== playerId);
    const order: Order = { type: 'gift', to: giftTo ?? '', ...(giftAmount.attack ? { attack: giftAmount.attack } : {}), ...(giftAmount.defence ? { defence: giftAmount.defence } : {}) };
    const error = giftTo && giftAmount.attack + giftAmount.defence > 0 ? errorOf(order) : null;
    const step = (r: Resource) => h('div', { class: 'stepper' },
      h('span', {}, resourceName(r)),
      button('−', () => { giftAmount[r] = Math.max(0, giftAmount[r] - 1); redraw(); }, 'small'),
      h('b', {}, String(giftAmount[r])),
      button('+', () => { giftAmount[r] = Math.min(Math.max(0, me[r] - left[r]), giftAmount[r] + 1); redraw(); }, 'small'));
    const give = button(t('giftSend'), () => addOrder(order), 'primary');
    give.disabled = !giftTo || giftAmount.attack + giftAmount.defence === 0 || error !== null;
    return h('div', { class: 'box' },
      h('h4', {}, t('giftTitle')),
      h('div', { class: 'row' }, ...others.map((p) => button(nameOf(p.id), () => { giftTo = giftTo === p.id ? null : p.id; redraw(); }, giftTo === p.id ? 'small on' : 'small'))),
      step('attack'), step('defence'),
      give,
      error ? h('p', { class: 'error' }, orderErrorText(error)) : null,
    );
  }

  /** (#106) A rebel raises an army of up to 5 units in a governorate they used to own. */
  function rebelArmyPanel(): HTMLElement {
    if (!rebelAt) return h('div', { class: 'box' }, h('h4', {}, t('rebelArmyTitle')),
      h('p', { class: 'muted small' }, me.formerGovernorates.length ? t('rebelArmyPick', { n: FRIENDS.rebelArmyMax }) : t('rebelArmyNone')));
    const order: Order = { type: 'rebel-recruit', at: rebelAt, units: { ...rebelUnits } };
    const count = totalUnits(rebelUnits);
    const error = count > 0 ? errorOf(order) : null;
    const raise = button(`${t('rebelArmyRaise')} · ${costText(unitsCost(rebelUnits), 'attack')}`, () => addOrder(order), 'primary');
    raise.disabled = count === 0 || error !== null;
    return h('div', { class: 'box' },
      h('h4', {}, `${t('rebelArmyTitle')}: ${govName(rebelAt)} · ${count}/${FRIENDS.rebelArmyMax}`),
      ...UNIT_TYPES.map((k) => h('div', { class: 'stepper' },
        h('span', {}, `${unitName(k)} (${ECONOMY.unitCost[k]})`),
        button('−', () => { rebelUnits[k] = Math.max(0, rebelUnits[k] - 1); redraw(); }, 'small'),
        h('b', {}, String(rebelUnits[k])),
        button('+', () => { if (count < FRIENDS.rebelArmyMax) rebelUnits[k] += 1; redraw(); }, 'small'))),
      raise,
      error ? h('p', { class: 'error' }, orderErrorText(error)) : null,
    );
  }

  function orderList(): HTMLElement {
    const errors = checkOrders(match, GOVERNORATES, playerId, orders);
    const server = online?.checked() ?? null;
    const list = h('ol', { class: 'orders' });
    orders.forEach((o, i) => {
      const err = errors[i] ?? server?.[i] ?? null;
      const text = o.type === 'move'
        ? `${owns(o.path[o.path.length - 1]!) ? t('move') : t('attack')}: ${o.path.map(govName).join(' → ')} · ${unitsText(o.units)}${o.withHero ? ` + ${shortHero(me.hero)}` : ''}`
        : o.type === 'recruit' ? `${t('recruitOrder')}: ${govName(o.at)} · ${o.count} ${unitName(o.unit)}`
        : o.type === 'build' ? `${t('buildOrder')}: ${govName(o.at)} · ${buildingName(o.building)}`
        : o.type === 'phantom' ? `${t('phantomOrder')}: ${govName(o.from)} → ${govName(o.to)}`
        : o.type === 'bonus' ? `${t('bonusOrder')} ${resourceName(o.to)}`
        : o.type === 'gift' ? `${t('giftOrder')}: ${nameOf(o.to)} · ${[o.attack ? costText(o.attack, 'attack') : '', o.defence ? costText(o.defence, 'defence') : ''].filter(Boolean).join(' + ')}`
        : o.type === 'rebel-recruit' ? `${t('rebelArmyOrder')}: ${govName(o.at)} · ${unitsText(o.units)}`
        : o.type === 'spell' ? `${t('spellOrder')}: ${shortHero(o.hero)}${[o.target, ...(o.targets ?? [])].filter(Boolean).map((x) => ` · ${govName(x!)}`).join('')}`
        : o.type;
      list.append(h('li', {},
        text,
        err ? h('span', { class: 'error' }, ` ${orderErrorText(err)}`) : '',
        button('✕', () => { orders.splice(i, 1); changed(); redraw(); }, 'small'),
      ));
    });
    return list;
  }

  // The first time someone plans, the help opens by itself.
  if (!localStorage.getItem('howToSeen')) helpOpen = true;

  // The planning timer (design: 40 s). When it runs out, the orders given so far are sent.
  let finished = false;
  const finish = () => { if (finished) return; finished = true; helpOpen = false; stopTimer(); done(); };

  show(() => {
    const left = spent();
    const map = renderMap({ game: true,
      state: match,
      fog,
      selected: spellMode ? spellTargets : me.rebel ? (rebelAt ? [rebelAt] : []) : path,
      selectable: spellMode
        ? (id) => (me.hero === 'korrik' ? owns(id) : me.hero === 'veyra' ? !owns(id) : false)
        : me.rebel ? (id) => me.formerGovernorates.includes(id)
        : (id) => owns(id),
      onPick: spellMode ? spellTap
        : me.rebel ? (id) => { rebelAt = rebelAt === id ? null : id; rebelUnits = emptyUnits(); redraw(); }
        : tapOwn,
      ...(spellMode || me.rebel ? {} : { dragFrom: owns, onDrag: dragTo }),
    });

    const side = h('div', {});
    const banner = online?.banner() ?? null;
    if (banner) side.append(banner);
    if (note) side.append(h('p', { class: 'error' }, note));
    if (spellMode) {
      side.append(h('p', {}, h('strong', {}, `${t('spellOrder')}: ${shortHero(me.hero)}`)), h('p', { class: 'muted small' }, heroSpell(me.hero)));
      if (me.hero === 'korrik') side.append(h('p', {}, t('spellPickOwn')));
      if (me.hero === 'veyra') side.append(h('p', {}, t('spellPickTwo', { n: spellTargets.length })));
      if (me.hero === 'tivor') {
        const attacks = orders.map((o, i) => ({ o, i })).filter(({ o }) => o.type === 'move' && !owns(o.path[o.path.length - 1]!));
        side.append(h('p', {}, attacks.length ? t('spellPickMove') : t('spellNoMove')),
          ...attacks.map(({ o, i }) => button(o.type === 'move' ? `${govName(o.path[0]!)} → ${govName(o.path[o.path.length - 1]!)}` : '', () => tryCast(spellOrder([], i)), 'small')));
      }
      side.append(button(t('cancel'), () => { spellMode = false; spellTargets = []; redraw(); }));
    } else if (me.rebel) {
      side.append(h('p', {}, t('rebelPlan')), giftPanel(left), rebelArmyPanel());
    } else if (path.length === 1) {
      side.append(h('p', {}, h('strong', {}, t('armyIn', { name: govName(path[0]!) }))));
      if (!me.rebel) side.append(recruitPanel(path[0]!), buildPanel(path[0]!));
    } else if (path.length >= 2) {
      side.append(movePanel());
    } else {
      side.append(h('p', { class: 'muted' }, t('dragHint')));
    }
    side.append(
      h('h3', {}, t('orders')),
      orders.length ? orderList() : h('p', { class: 'muted small' }, t(me.rebel ? 'noOrdersRebel' : 'noOrders')),
      h('div', { class: 'muted small' }, t('resourcesLeft', { a: me.attack - left.attack, d: me.defence - left.defence })),
      ...(me.rebel ? [] : [h('div', { class: 'row small' }, h('span', {}, t('bonusTo')),
        ...(['attack', 'defence'] as Resource[]).map((r) => button(resourceName(r), () => setBonus(r), bonusTo() === r ? 'small on' : 'small')))]),
      button(t('done'), finish, 'primary'),
    );

    const blocked = spellBlocked();
    const cast = button(spellMode ? t('cancel') : t('castSpell'), castSpell, spellMode ? 'small on' : 'small spell');
    cast.disabled = blocked !== null;
    const hero = heroCard(me.hero, playerId, h('div', {}, cast, blocked ? h('div', { class: 'muted tiny' }, blocked) : null));
    hero.title = heroSpell(me.hero);
    return gameScreen(playerId, { map, side, hero });
  }, true);

  let endsAt = performance.now() + TIMING.planningMs;
  let lastTick = performance.now();
  const timer = window.setInterval(() => {
    const now = performance.now();
    if (helpOpen && !online) endsAt += now - lastTick;     // on one phone the timer waits while the help is open
    lastTick = now;
    const s = Math.max(0, Math.ceil(((online ? online.endsAt - onlineNow() : endsAt - now)) / 1000));
    const el = document.querySelector('.planning-timer');
    if (el) { el.textContent = ` · ${t('planningLeft', { s })}`; el.classList.toggle('hurry', s <= 10); }
    if (s === 0) finish();
  }, 250);
  stopTimer = () => clearInterval(timer);
}

// ------------------------------------------------------------------ resolution and results

async function resolve(orders: Record<string, Order[]>): Promise<void> {
  const before = match;
  const viewer = humans()[0]!.id;
  const rng = createRng(roundSeed(match.matchId, match.round, match.seedSecret));
  const playerOrders = Object.entries(orders).map(([playerId, list]) => ({ playerId, round: match.round, orders: list }));
  const result = resolveRound(match, playerOrders, [], rng, GOVERNORATES);
  clock += TIMING.planningMs + TIMING.resolutionMs;
  const ended = endRound(result.newState, clock, GOVERNORATES);
  match = ended.state;
  const allEvents: MatchEvent[] = [...result.events, ...ended.events];
  const round = result.round;

  // The reveal, played on the map: your armies show their number, other armies their size.
  const lang = getLang();
  const moves: ArmyMove[] = Object.entries(orders).flatMap(([player, list]) => list.flatMap((o): ArmyMove[] => {
    if (o.type === 'move') {
      const n = totalUnits(o.units);
      return [{ player, path: o.path, label: player === viewer ? String(n) : SIZE_LETTER[lang][n >= 7 ? 'large' : n >= 4 ? 'medium' : 'small'] }];
    }
    if (o.type === 'phantom') return [{ player, path: [o.from, o.to], label: SIZE_LETTER[lang].large }];
    return [];
  }));
  const hits: Hit[] = result.battles.flatMap((b) => Object.entries(b.losses).map(([player, u]) => ({ at: b.at, player, lost: totalUnits(u) })));
  const newOwners: Record<string, string | null> = {};
  for (const id of Object.keys(match.governorates)) {
    if (match.governorates[id]!.owner !== before.governorates[id]!.owner) newOwners[id] = match.governorates[id]!.owner;
  }

  if (moves.length || hits.length) {
    const now = match;
    match = before;
    const map = renderMap({ game: true, state: before, fog: { kind: 'player', view: viewFor(before, viewer, GOVERNORATES) } });
    show(() => gameScreen(viewer, { map, side: h('div', {},
      h('p', { class: 'muted' }, t('watchBattles')),
      button(`⏭ ${t('skip')}`, skipAnimation, 'primary')) }), true);
    match = now;
    await animateRound(map, match, moves, hits, newOwners);
  }

  show(() => {
    const finished = match.phase === 'finished';
    const side = h('div', {},
      h('h3', {}, t('resolutionTitle', { n: round })),
      h('p', { class: 'muted small' }, t('income')),
      allEvents.length ? eventList(allEvents) : null,
      result.battles.length ? battleList(result.battles) : h('p', { class: 'muted' }, t('noBattles')),
      finished
        ? button(t('resultsTitle'), resultsScreen, 'primary')
        : h('div', { class: 'row' },
          button(t('nextRound'), () => { const q = deck.draw(); match = beginRoundQuestion(match, q, clock); roundQuestion(q); }, 'primary'),
          button(t('endMatch'), resultsScreen, 'small')),
    );
    return gameScreen(viewer, { map: renderMap({ game: true, state: match, fog: { kind: 'player', view: viewFor(match, viewer, GOVERNORATES) } }), side });
  }, true);
}

function battleList(list: Battle[]): HTMLElement {
  const battles = h('ul', { class: 'battles' });
  for (const b of list) {
    const title = b.kind === 'assault' ? t('battleAssault', { at: govName(b.at) })
      : b.kind === 'crossed' ? t('battleCrossed', { at: govName(b.at), from: govName(b.from ?? b.at) })
      : t('battleAttackers', { at: govName(b.at) });
    battles.append(h('li', {},
      h('strong', {}, title), h('br'),
      ...b.sides.flatMap((s) => [chip(s.player), ` ${t('strength', { s: s.strength.toFixed(1) })} `]),
      h('br'),
      t('wins', { name: nameOf(b.winner) }),
      ...Object.entries(b.losses).filter(([, u]) => totalUnits(u) > 0).map(([p, u]) => h('div', { class: 'muted' }, t('lost', { name: nameOf(p), units: unitsText(u) }))),
    ));
  }
  return battles;
}

function eventList(list: MatchEvent[]): HTMLElement {
  const events = h('ul', { class: 'events' });
  for (const e of list) {
    const text = e.type === 'captured' ? t('evCaptured', { by: nameOf(e.by), at: govName(e.at) })
      : e.type === 'capital-fell' ? t('evCapitalFell', { owner: nameOf(e.owner), by: nameOf(e.by), a: e.taken.attack, d: e.taken.defence })
      : e.type === 'hero-wounded' ? t('evHeroWounded', { player: nameOf(e.player) })
      : e.type === 'became-rebel' ? t('evRebel', { player: nameOf(e.player) })
      : e.type === 'region-completed' ? t('evRegion', { by: nameOf(e.by), region: regionName(e.region) })
      : e.type === 'upkeep-removed' ? t('evUpkeep', { player: nameOf(e.player), units: unitsText(sumUnits(Object.values(e.removed))) })
      : e.type === 'spell' ? t('evSpell', { player: nameOf(e.player), hero: shortHero(e.hero) })
      : e.type === 'traitor' ? t('evTraitor', { player: nameOf(e.player) })
      : e.type === 'pact-signed' ? t('evPact', { a: nameOf(e.a), b: nameOf(e.b), r: e.untilRound })
      : e.type === 'rebel-returned' ? t('evRebelReturned', { player: nameOf(e.player), at: govName(e.at) })
      : e.type === 'spoils' ? t('evSpoils', { player: nameOf(e.player), at: govName(e.at), attack: e.attack })
      : (e satisfies never, '');
    events.append(h('li', {}, text));
  }
  return events;
}

function resultsScreen(): void {
  const { ranking, tied } = standings(match);
  show(() => h('section', { class: 'results' },
    h('h2', {}, t('resultsTitle')),
    h('div', { class: 'split-view' },
      renderMap({ state: match, fog: { kind: 'all' } }),
      h('div', { class: 'side' },
        h('ol', { class: 'ranking' }, ...ranking.map((s) => h('li', {},
          chip(s.player), ` ${t('governoratesCount', { n: s.governorates })} · ${t('points', { n: s.controlPoints })}`))),
        tied.length ? h('p', { class: 'muted' }, t('tiedNote')) : null,
        button(t('newMatch'), setupScreen, 'primary'))),
  ));
}

window.addEventListener('error', (e) => {
  if (e.error instanceof RuleError) alert(e.error.message);
});

// ------------------------------------------------------------------ the online match (#88)
// The server plays the match and sends this player's view (fog of war) after every change. These
// screens show the latest view with the same parts as the game on one phone, and send what the
// player chooses. A screen is rebuilt only when what it shows changes (its key).

interface OpenQuestion { question: QuestionView; phase: 'split' | 'round'; endsAt: number; answered: boolean; tie: boolean }
interface QuestionResult { question: QuestionView; phase: 'split' | 'round'; answer: number; correct: string[]; ranking: string[] }

let view: PlayerView | null = null;
let openQuestion: OpenQuestion | null = null;
let lastResult: QuestionResult | null = null;
let planned: { round: number; orders: Order[]; done: boolean } | null = null;
let checked: (OrderError | null)[] | null = null;
let readyPlayers: { round: number; players: Set<string> } | null = null;   // (#105) who pressed "I'm done"
let capitalSent: string | null = null;
let picking = false;                                  // a split pick was sent, its view hasn't come yet
let reveal: { round: number; orders: SeenOrders[]; endsAt: number } | null = null;
let redirectMove: number | null = null;               // Draxen: the move being changed at the reveal
let redirectSent: string[] | null = null;
let roundShown: { round: number; battles: Battle[]; events: MatchEvent[] } | null = null;
let over: { ranking: Standing[]; winner: string; tieBreak: boolean } | null = null;
let matchNote: string | null = null;                  // an error from the server, shown for a moment
let noteTimer = 0;
let shownKey = '';
let animation = 0;                                    // the latest round animation; an older one stops

const me = () => onlineMe() ?? '';

/** (#105) Online, during planning: this player has pressed "I'm done" (bots always have). */
function isReady(playerId: string): boolean {
  return onlineGame && match.phase === 'planning' && readyPlayers?.round === match.round && readyPlayers.players.has(playerId);
}

/** A full MatchState built from the view, so the screens and the engine's checks can use it. What the fog hides is empty. */
function stateFromView(v: PlayerView): MatchState {
  const governorates: Record<string, GovernorateState> = {};
  for (const [id, g] of Object.entries(v.state.governorates)) {
    const { units, size: _size, recruiting, fort, depot, watchtower, ...rest } = g;
    governorates[id] = {
      ...rest,
      units: units ? { ...units } : emptyUnits(),
      recruiting: recruiting ? { ...recruiting } : emptyUnits(),
      fort: fort ?? 0,
      depot: depot ?? false,
      watchtower: watchtower ?? false,
    };
  }
  const players: Player[] = v.state.players.map((p) => ({ ...p, attack: p.attack ?? 0, defence: p.defence ?? 0, bonusTo: p.bonusTo ?? 'attack' }));
  return { ...v.state, governorates, players, seedSecret: '' };
}

function setView(v: PlayerView): void {
  view = v;
  match = stateFromView(v);
}

const onlineFog = (): Fog => ({ kind: 'player', view: view! });

function resetOnline(): void {
  view = null; openQuestion = null; lastResult = null; planned = null; checked = null; readyPlayers = null; capitalSent = null;
  picking = false; reveal = null; redirectMove = null; redirectSent = null; roundShown = null; over = null;
  matchNote = null; shownKey = ''; animation++;
}

function onMatch(m: MatchMessage): void {
  if (!onlineGame || m.type === 'match-started') { resetOnline(); onlineGame = true; helpOpen = false; }
  // Bots get "Bot n" in the current language, as in the room.
  const room = onlineRoom();
  botIds = new Set(room?.players.filter((p) => p.bot).map((p) => p.id) ?? []);
  unnamed = new Set();
  switch (m.type) {
    case 'match-started':
    case 'view':
      setView(m.view);
      picking = false;
      break;
    case 'question':
      openQuestion = {
        question: m.question, phase: m.phase, endsAt: m.endsAt,
        answered: openQuestion?.question.id === m.question.id && openQuestion.answered,
        tie: view?.state.phase === 'finished',
      };
      lastResult = null;
      break;
    case 'question-result':
      if (openQuestion?.question.id === m.questionId) {
        lastResult = { question: openQuestion.question, phase: openQuestion.phase, answer: m.answer, correct: m.correct, ranking: m.ranking };
      }
      openQuestion = null;
      break;
    case 'orders-checked':
      if (planned?.round === m.round) checked = m.results;
      if (!shownKey.startsWith('q:')) redraw();
      return;
    case 'ready-players':
      readyPlayers = { round: m.round, players: new Set(m.players) };
      // Coming back after a dropped connection: the server still counts this player as done.
      if (planned?.round === m.round && readyPlayers.players.has(me())) planned.done = true;
      break;
    case 'reveal':
      reveal = { round: m.round, orders: m.orders, endsAt: m.endsAt };
      break;
    case 'round-result':
      void showRoundResult(m.result);
      return;
    case 'round-end':
      if (roundShown) roundShown.events.push(...m.events);
      setView(m.view);
      break;
    case 'match-over':
      over = { ranking: m.ranking, winner: m.winner, tieBreak: m.tieBreak };
      openQuestion = null;
      break;
  }
  if (view) onlineRender();
}

function onMatchError(error: Key): void {
  matchNote = t(error);
  picking = false;
  if (error === 'errBadRedirect') redirectSent = null;
  window.clearTimeout(noteTimer);
  noteTimer = window.setTimeout(() => { matchNote = null; if (!shownKey.startsWith('q:')) redraw(); }, 4000);
  if (!shownKey.startsWith('q:')) redraw();
}

/** What the screen shows; null keeps the current screen (a view that comes just before its question). */
function onlineKey(): string | null {
  if (over) return 'over';
  if (openQuestion) return `q:${openQuestion.question.id}:${openQuestion.answered}`;
  const s = view!.state;
  switch (s.phase) {
    case 'split':
      return `split:${s.split?.questionIndex}:${s.split?.pickOrder.join(',')}:${Object.values(s.governorates).filter((g) => g.owner).length}:${picking}`;
    case 'capital': return `capital:${capitalSent ?? ''}`;
    case 'planning': return `plan:${s.round}:${planned?.round === s.round && planned.done}`;
    case 'reveal': return `reveal:${s.round}`;
    case 'resolution':
    case 'round-end': return `result:${roundShown?.round ?? s.round}`;
    default: return null;
  }
}

function onlineRender(): void {
  const key = onlineKey();
  if (key === null) return;
  if (key === shownKey) {
    if (!key.startsWith('q:')) redraw();      // a question screen keeps what is being typed
    return;
  }
  shownKey = key;
  if (key === 'over') overScreen();
  else if (key.startsWith('q:')) onlineQuestionScreen();
  else if (key.startsWith('split:')) splitScreen();
  else if (key.startsWith('capital:')) onlineCapitalScreen();
  else if (key.startsWith('plan:')) onlinePlanning();
  else if (key.startsWith('reveal:')) revealScreen();
  else roundResultScreen();
}

/** Counts down to `endsAt` (server time) in the elements matching `selector`. Call it after show(). */
function countdown(endsAt: number, selector: string, text: (s: number) => string): void {
  const tick = () => {
    const s = Math.max(0, Math.ceil((endsAt - onlineNow()) / 1000));
    document.querySelectorAll(selector).forEach((el) => { el.textContent = text(s); el.classList.toggle('hurry', s <= 5); });
  };
  tick();
  const id = window.setInterval(tick, 250);
  stopTimer = () => clearInterval(id);
}
const hudTimer = (endsAt: number) => countdown(endsAt, '.planning-timer', (s) => ` · ${t('timeLeft', { s })}`);

/** The last question's right answer and who was right (split: the picking order). */
function resultBlock(): HTMLElement | null {
  const r = lastResult;
  if (!r) return null;
  const answer = answerText({ ...r.question, answer: r.answer, source: '' });
  const who = r.phase === 'split'
    ? (r.ranking.length ? t('pickOrder', { names: listOf(r.ranking.map(nameOf)) }) : t('nobodyRight'))
    : t('correctList', { names: listOf(r.correct.map(nameOf)) || t('nobody') });
  return h('div', { class: 'box' },
    h('p', { class: 'muted small' }, r.question.text[getLang()]),
    h('p', { class: 'answer' }, t('answerWas', { answer })),
    h('p', { class: 'small' }, who));
}

function onlineQuestionScreen(): void {
  const q = openQuestion!;
  const heading = () => q.tie ? t('tieQuestion')
    : q.phase === 'split' ? t('splitTitle', { n: (view!.state.split?.questionIndex ?? 0) + 1, total: START.splitQuestions })
    : t('roundQuestionTitle', { n: view!.state.round });
  const answer = (value: number) => {
    if (q.answered) return;
    q.answered = true;
    sendMatch({ type: 'answer', questionId: q.question.id, value });
    onlineRender();
  };
  show(() => {
    const lang = getLang();
    const body = h('section', { class: 'question' },
      h('div', { class: 'muted' }, heading()),
      h('div', { class: 'countdown' }),
      h('h2', {}, q.question.text[lang]),
    );
    const connection = connectionText();
    if (connection) body.prepend(h('p', { class: 'connecting' }, connection));
    if (matchNote) body.append(h('p', { class: 'error' }, matchNote));
    if (q.answered) body.append(h('p', { class: 'muted' }, t('answerSent')));
    else if (q.tie && !(view?.state.players.some((p) => p.id === me()) && overTied().includes(me()))) body.append(h('p', { class: 'muted' }, t('tieOthers')));
    else if (q.question.kind === 'choice') {
      const grid = h('div', { class: 'options' });
      q.question.options![lang].forEach((label, i) => grid.append(button(label, () => answer(i), 'option')));
      body.append(grid);
    } else if (q.question.kind === 'true-false') {
      body.append(h('div', { class: 'options two' },
        button(`✓ ${t('true')}`, () => answer(1), 'option true'),
        button(`✗ ${t('false')}`, () => answer(0), 'option false')));
    } else {
      const input = h('input', { type: 'number', inputmode: 'decimal', 'aria-label': t('yourAnswer'), placeholder: t('yourAnswer') });
      const send = () => { if (input.value.trim() !== '' && Number.isFinite(Number(input.value))) answer(Number(input.value)); };
      input.addEventListener('keydown', (e) => { if (e.key === 'Enter') send(); });
      body.append(h('div', { class: 'row' }, input, button(t('submit'), send, 'primary')));
      setTimeout(() => input.focus(), 0);
    }
    return body;
  });
  countdown(q.endsAt, '.countdown', (s) => t('timeLeft', { s }));
}

/** The players tied for first place, who answer the tie-break question. */
function overTied(): string[] {
  return standings(match).tied;
}

function splitScreen(): void {
  const s = view!.state;
  const picker = s.split?.pickOrder[0];
  const mine = picker === me() && !picking;
  const pickable = new Set(mine ? pickableGovernorates(match, me(), GOVERNORATES) : []);
  show(() => gameScreen(me(), {
    map: renderMap({ game: true,
      state: match,
      fog: onlineFog(),
      selectable: (id) => pickable.has(id),
      onPick: (id) => { if (!mine || picking) return; picking = true; sendMatch({ type: 'pick', at: id }); onlineRender(); },
    }),
    side: h('div', {},
      resultBlock(),
      h('h3', {}, picker === undefined ? t('nextQuestionSoon') : mine ? t('yourTurnPick') : t('isPicking', { name: nameOf(picker) }))),
  }), true);
  if (picker !== undefined) hudTimer(s.phaseEndsAt);
}

function onlineCapitalScreen(): void {
  const s = view!.state;
  const mine = owned(me());
  let chosen: string | null = null;
  show(() => gameScreen(me(), {
    map: renderMap({ game: true,
      state: match,
      fog: onlineFog(),
      selectable: (id) => !capitalSent && ownsGov(me(), id),
      selected: capitalSent ? [capitalSent] : chosen ? [chosen] : [],
      onPick: (id) => { chosen = id; redraw(); },
    }),
    side: h('div', {},
      h('h3', {}, t('capitalTitle', { name: nameOf(me()) })),
      capitalSent ? h('p', {}, t('capitalSent', { at: govName(capitalSent) }))
        : mine.length === 0 ? h('p', { class: 'muted' }, t('noCapital'))
        : h('p', { class: 'muted' }, t('capitalHint')),
      !capitalSent && chosen
        ? button(`${t('confirm')}: ${govName(chosen)}`, () => { capitalSent = chosen; sendMatch({ type: 'capital', at: chosen! }); onlineRender(); }, 'primary')
        : null),
  }), true);
  hudTimer(s.phaseEndsAt);
}

function onlinePlanning(): void {
  const s = view!.state;
  if (planned?.round !== s.round) {
    const sent = view!.myOrders?.round === s.round ? view!.myOrders.orders : [];
    planned = { round: s.round, orders: [...sent], done: false };
    checked = null;
  }
  const plan = planned;
  const self = match.players.find((p) => p.id === me());
  if (plan.done || !self) {
    // Done (or watching): wait for the others. A rebel plans like everyone, with their two orders (#106, #120).
    const ready = (value: boolean) => {
      plan.done = value;
      sendMatch({ type: 'ready', round: plan.round, ready: value });
      onlineRender();
    };
    show(() => gameScreen(me(), {
      map: renderMap({ game: true, state: match, fog: onlineFog() }),
      side: h('div', {},
        resultBlock(),
        h('p', {}, t('doneWaiting')),
        self ? h('p', { class: 'muted small' }, t('ordersCount', { n: plan.orders.length })) : null,
        !self ? null
          : plan.done ? button(t('changeOrders'), () => ready(false))
          : button(t('done'), () => ready(true), 'primary')),
    }), true);
    hudTimer(s.phaseEndsAt);
    return;
  }
  const sendOrders = (orders: Order[]) => sendMatch({ type: 'orders', round: plan.round, orders });
  planningScreen(me(), plan.orders, () => {
    plan.done = true;
    sendOrders(plan.orders);
    // After the orders: sending orders takes "I'm done" back, so "ready" must come second (#105).
    sendMatch({ type: 'ready', round: plan.round, ready: true });
    onlineRender();
  }, { endsAt: s.phaseEndsAt, onChange: sendOrders, checked: () => checked, banner: resultBlock });
}

/** Another player's order as text, at the reveal. */
function seenOrderText(o: SeenOrder, playerId: string): string {
  switch (o.type) {
    case 'move': {
      const target = o.path[o.path.length - 1]!;
      const kind = o.phantom ? t('phantomOrder') : ownsGov(playerId, target) ? t('move') : t('attack');
      return `${kind}: ${o.path.map(govName).join(' → ')} · ${o.units ? unitsText(o.units) : sizeName(o.size)}${o.withHero ? ' ⚑' : ''}`;
    }
    case 'recruit': return `${t('recruitOrder')}: ${govName(o.at)} · ${o.count} ${unitName(o.unit)}`;
    case 'build': return `${t('buildOrder')}: ${govName(o.at)} · ${buildingName(o.building)}`;
    case 'spell': return `${t('spellOrder')}: ${shortHero(o.hero)}`;
    default: return '';
  }
}

function revealScreen(): void {
  const s = view!.state;
  const r = reveal?.round === s.round ? reveal : null;
  redirectMove = null;
  redirectSent = null;
  const myMoves = (planned?.round === s.round ? planned.orders : [])
    .map((o, i) => ({ o, i }))
    .filter((x): x is { o: Extract<Order, { type: 'move' }>; i: number } => x.o.type === 'move');
  const draxen = (r?.orders.length ?? 0) > 0 && match.players.find((p) => p.id === me())?.hero === 'draxen'
    && planned?.orders.some((o) => o.type === 'spell' && o.hero === 'draxen');
  show(() => {
    const changing = redirectMove !== null ? myMoves.find((x) => x.i === redirectMove) : undefined;
    // Two governorates away only for cavalry alone, as in the move rules.
    const cavalryOnly = changing ? changing.o.units.infantry + changing.o.units.archer === 0 && !changing.o.withHero : false;
    const targets = new Set(!changing ? []
      : cavalryOnly ? reachableFrom(me(), changing.o.path[0]!)
      : GOVERNORATES[changing.o.path[0]!]!.neighbours);
    const side = h('div', {}, h('h3', {}, t('revealTitle')));
    for (const po of r?.orders ?? []) {
      const lines = po.orders.map((o) => seenOrderText(o, po.playerId)).filter(Boolean);
      if (lines.length) side.append(h('div', { class: 'box' }, chip(po.playerId), h('ul', { class: 'events' }, ...lines.map((l) => h('li', {}, l)))));
    }
    for (const seenAt of view!.revealed ?? []) {
      side.append(h('div', { class: 'box' },
        h('p', {}, h('strong', {}, t('veyraSaw', { at: govName(seenAt.at) }))),
        seenAt.orders.length
          ? h('ul', { class: 'events' }, ...seenAt.orders.map((o) => h('li', {}, seenOrderText(o, match.governorates[seenAt.at]!.owner ?? ''))))
          : h('p', { class: 'muted small' }, t('noOrdersThere'))));
    }
    if (draxen) {
      side.append(h('p', {}, t('redirectHint')),
        ...myMoves.map(({ o, i }) => button(t('redirectMove', { path: o.path.map(govName).join(' → ') }),
          () => { redirectMove = redirectMove === i ? null : i; redraw(); }, redirectMove === i ? 'small on' : 'small')));
      if (redirectSent) side.append(h('p', { class: 'answer' }, t('redirectSent', { path: redirectSent.map(govName).join(' → ') })));
    }
    if (!r?.orders.length && !view!.revealed?.length) side.append(h('p', { class: 'muted' }, t('revealNothing')));
    const map = renderMap({ game: true,
      state: match,
      fog: onlineFog(),
      selectable: (id) => targets.has(id),
      selected: changing ? [changing.o.path[0]!] : [],
      onPick: (id) => {
        if (!changing) return;
        const path = pathBetween(me(), changing.o.path[0]!, id);
        sendMatch({ type: 'redirect', redirect: { playerId: me(), round: s.round, move: changing.i, path } });
        redirectSent = path;
        redirectMove = null;
        redraw();
      },
    });
    return gameScreen(me(), { map, side });
  }, true);
  hudTimer(r?.endsAt ?? s.phaseEndsAt);
}

/** The battles played on the map, as on one phone, then the round's results. */
async function showRoundResult(r: RoundResultView): Promise<void> {
  const token = ++animation;
  roundShown = { round: r.round, battles: r.battles, events: [...r.events] };
  shownKey = `result:${r.round}`;
  openQuestion = null;
  if (!view) { setView(r.view); roundResultScreen(); return; }
  const before = match;
  const beforeView = view;
  const after = stateFromView(r.view);
  const lang = getLang();
  const moves: ArmyMove[] = r.revealedOrders.flatMap((po) => po.orders.flatMap((o): ArmyMove[] => o.type === 'move'
    ? [{ player: po.playerId, path: o.path, label: o.units && !o.phantom ? String(totalUnits(o.units)) : SIZE_LETTER[lang][o.size] }]
    : []));
  const hits: Hit[] = r.battles.flatMap((b) => Object.entries(b.losses).map(([player, u]) => ({ at: b.at, player, lost: totalUnits(u) })));
  const newOwners: Record<string, string | null> = {};
  for (const id of Object.keys(after.governorates)) {
    if (after.governorates[id]!.owner !== before.governorates[id]!.owner) newOwners[id] = after.governorates[id]!.owner;
  }
  if (moves.length || hits.length) {
    const map = renderMap({ game: true, state: before, fog: { kind: 'player', view: beforeView } });
    show(() => gameScreen(me(), { map, side: h('div', {},
      h('p', { class: 'muted' }, t('watchBattles')),
      button(`⏭ ${t('skip')}`, skipAnimation, 'primary')) }), true);
    await animateRound(map, after, moves, hits, newOwners);
    if (token !== animation) return;           // a newer screen took over meanwhile
  }
  setView(r.view);
  if (shownKey === `result:${r.round}`) roundResultScreen();
}

function roundResultScreen(): void {
  const shown = roundShown;
  show(() => gameScreen(me(), {
    map: renderMap({ game: true, state: match, fog: onlineFog() }),
    side: h('div', {},
      h('h3', {}, t('resolutionTitle', { n: shown?.round ?? match.round })),
      shown?.events.length ? eventList(shown.events) : null,
      shown?.battles.length ? battleList(shown.battles) : h('p', { class: 'muted' }, t('noBattles')),
      h('p', { class: 'muted small' }, t('waitingNextRound'))),
  }), true);
}

function overScreen(): void {
  const o = over!;
  show(() => h('section', { class: 'results' },
    h('h2', {}, t('resultsTitle')),
    h('div', { class: 'split-view' },
      renderMap({ state: match, fog: onlineFog() }),
      h('div', { class: 'side' },
        h('p', { class: 'answer' }, t(o.tieBreak ? 'winnerTieBreak' : 'winnerIs', { name: nameOf(o.winner) })),
        h('ol', { class: 'ranking' }, ...o.ranking.map((st) => h('li', {},
          chip(st.player), ` ${t('governoratesCount', { n: st.governorates })} · ${t('points', { n: st.controlPoints })}`))),
        button(t('backHome'), () => { onlineGame = false; leaveOnline(); }, 'primary'))),
  ));
}

initOnline({
  show: (build) => show(build),
  playOnThisPhone: setupScreen,
  onMatch,
  onMatchError,
  onConnection: () => { if (onlineGame && !shownKey.startsWith('q:')) redraw(); },
  leftMatch: () => { if (onlineGame) { onlineGame = false; resetOnline(); } },
});
homeScreen();
