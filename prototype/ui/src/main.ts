// Browser prototype (#9, #46): you against Sadok's bots, in landscape. More friends can join on
// the same phone (it is passed between them). The engine decides everything; this file only shows
// screens and collects answers and orders.
import type {
  Answer, Army, Building, HeroId, MatchEvent, MatchState, Order, Question, Resource, Rng, UnitType, Units,
} from '@game/engine';
import {
  ECONOMY, FRIENDS, RuleError, START, TIMING, assaultWinChance, beginRoundQuestion, beginSplitQuestion, botAnswer,
  botCapital, botOrders, botPick, buildingCost, checkOrders, correctPlayers, createMatch, createRng, emptyUnits, endRound,
  endRoundQuestion, endSplitQuestion, isGreatWar, leaderOf, pickGovernorate, pickableGovernorates, questionMs,
  rankAnswers, resolveRound, roundSeed, standings, startWar, totalUnits, UNIT_TYPES, viewFor,
} from '@game/engine';
import { GOVERNORATES, GOVERNORATE_LIST, QuestionDeck } from './data.ts';
import {
  buildingName, getLang, heroName, heroSpell, orderErrorText, regionName, resourceName, setLang, sizeName, t,
  terrainName, unitName,
} from './i18n.ts';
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

// ------------------------------------------------------------------ helpers

function h<K extends keyof HTMLElementTagNameMap>(
  tag: K, props: Partial<Record<string, string>> = {}, ...children: (Node | string | null | false)[]
): HTMLElementTagNameMap[K] {
  const e = document.createElement(tag);
  for (const [k, v] of Object.entries(props)) if (v !== undefined) e.setAttribute(k, v);
  for (const c of children) if (c !== null && c !== false) e.append(c);
  return e;
}

function button(label: string, onClick: () => void, cls = ''): HTMLButtonElement {
  const b = h('button', { class: cls, type: 'button' }, label);
  b.addEventListener('click', onClick);
  return b;
}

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
  const minutesLeft = Math.max(0, Math.ceil(((match.warEndsAt ?? clock) - clock) / 60_000));
  const top = h('div', { class: 'hud tc' },
    war ? h('strong', {}, t('hudRound', { n: match.round })) : h('strong', {}, t('title')),
    war ? h('span', {}, ` · ${t('hudLeft', { m: minutesLeft })}`) : null,
    h('span', { class: 'planning-timer' }),
    war && isGreatWar(match, clock) ? h('div', { class: 'great-war' }, t('greatWar')) : null,
    button(t('help'), () => { helpOpen = !helpOpen; if (!helpOpen) localStorage.setItem('howToSeen', '1'); redraw(); }, helpOpen ? 'help on' : 'help'),
    langButton(),
  );
  const { ranking } = standings(match);
  const rank = h('div', { class: 'hud rank' }, h('div', { class: 'muted small' }, t('ranking')),
    h('ol', {}, ...ranking.map((s) => {
      const p = match.players.find((x) => x.id === s.player)!;
      return h('li', { class: s.player === viewer ? 'me' : '' },
        h('span', { class: 'dot', style: `background:${playerColour(match, s.player)}` }),
        h('span', { class: 'who' }, `${botIds.has(p.id) ? '🤖 ' : ''}${nameOf(p.id)}`),
        h('span', { class: 'muted small' }, shortHero(p.hero)),
        h('b', {}, String(s.governorates)));
    })));
  return h('section', { class: 'game', dir: getLang() === 'ar' ? 'rtl' : 'ltr' },
    money, top, rank,
    h('div', { class: 'map-area' }, parts.map),
    h('div', { class: 'hud bl' }, parts.hero ?? heroCard(me.hero, viewer)),
    h('div', { class: 'side' }, parts.side),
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
    button(t('gotIt'), close, 'primary'),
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
  const people = humans().filter((p) => !p.rebel);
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
const SPELL_BLOCKED = new Set(['no-spells-left', 'spell-cooldown', 'hero-wounded', 'one-spell']);

function planningScreen(playerId: string, orders: Order[], done: () => void): void {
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

  const sentFrom = (start: string): Units => {
    const sent = emptyUnits();
    for (const o of orders) if (o.type === 'move' && o.path[0] === start) for (const k of UNIT_TYPES) sent[k] += o.units[k];
    return sent;
  };
  const owns = (id: string) => match.governorates[id]!.owner === playerId;
  const reachable = (start: string): string[] => {
    const one = GOVERNORATES[start]!.neighbours;
    const two = one.filter(owns).flatMap((mid) => GOVERNORATES[mid]!.neighbours);
    return [...new Set([...one, ...two])].filter((x) => x !== start);
  };
  const pathTo = (start: string, target: string): string[] => {
    if (GOVERNORATES[start]!.neighbours.includes(target)) return [start, target];
    const mid = GOVERNORATES[start]!.neighbours.find((m) => owns(m) && GOVERNORATES[m]!.neighbours.includes(target));
    return mid ? [start, mid, target] : [start, target];
  };
  // Resources the orders so far will spend (paid after the battles, docs/decisions.md).
  const spent = () => {
    let attack = 0, defence = 0;
    for (const o of orders) {
      if (o.type === 'recruit') attack += ECONOMY.unitCost[o.unit] * o.count;
      if (o.type === 'phantom') attack += ECONOMY.phantomCost;
      if (o.type === 'build') defence += buildingCost(me, o.at, o.building);
    }
    return { attack, defence };
  };
  const errorOf = (order: Order) => checkOrders(match, GOVERNORATES, playerId, [...orders, order]).at(-1) ?? null;
  const addOrder = (order: Order) => {
    orders.push(order);
    path = []; units = emptyUnits(); withHero = false; recruitCount = 1; note = null; spellMode = false; spellTargets = [];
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
      case 'draxen': return null;
    }
  };
  // Whether a spell is possible at all this round (a probe with any target).
  const spellBlocked = (): string | null => {
    if (me.hero === 'draxen') return t('spellLater');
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
    if (me.hero === 'mirell' || me.hero === 'brakka') { tryCast(spellOrder()); return; }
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

  function orderList(): HTMLElement {
    const errors = checkOrders(match, GOVERNORATES, playerId, orders);
    const list = h('ol', { class: 'orders' });
    orders.forEach((o, i) => {
      const err = errors[i] ?? null;
      const text = o.type === 'move'
        ? `${owns(o.path[o.path.length - 1]!) ? t('move') : t('attack')}: ${o.path.map(govName).join(' → ')} · ${unitsText(o.units)}${o.withHero ? ` + ${shortHero(me.hero)}` : ''}`
        : o.type === 'recruit' ? `${t('recruitOrder')}: ${govName(o.at)} · ${o.count} ${unitName(o.unit)}`
        : o.type === 'build' ? `${t('buildOrder')}: ${govName(o.at)} · ${buildingName(o.building)}`
        : o.type === 'phantom' ? `${t('phantomOrder')}: ${govName(o.from)} → ${govName(o.to)}`
        : o.type === 'bonus' ? `${t('bonusOrder')} ${resourceName(o.to)}`
        : o.type === 'spell' ? `${t('spellOrder')}: ${shortHero(o.hero)}${[o.target, ...(o.targets ?? [])].filter(Boolean).map((x) => ` · ${govName(x!)}`).join('')}`
        : o.type;
      list.append(h('li', {},
        text,
        err ? h('span', { class: 'error' }, ` ${orderErrorText(err)}`) : '',
        button('✕', () => { orders.splice(i, 1); redraw(); }, 'small'),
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
      selected: spellMode ? spellTargets : path,
      selectable: spellMode
        ? (id) => (me.hero === 'korrik' ? owns(id) : me.hero === 'veyra' ? !owns(id) : false)
        : (id) => owns(id),
      onPick: spellMode ? spellTap : tapOwn,
      ...(spellMode ? {} : { dragFrom: owns, onDrag: dragTo }),
    });

    const side = h('div', {});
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
      orders.length ? orderList() : h('p', { class: 'muted small' }, t('noOrders')),
      h('div', { class: 'muted small' }, t('resourcesLeft', { a: me.attack - left.attack, d: me.defence - left.defence })),
      h('div', { class: 'row small' }, h('span', {}, t('bonusTo')),
        ...(['attack', 'defence'] as Resource[]).map((r) => button(resourceName(r), () => setBonus(r), bonusTo() === r ? 'small on' : 'small'))),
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
    if (helpOpen) endsAt += now - lastTick;     // the timer waits while the help is open
    lastTick = now;
    const s = Math.max(0, Math.ceil((endsAt - now) / 1000));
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
    const battles = h('ul', { class: 'battles' });
    for (const b of result.battles) {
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
    const events = h('ul', { class: 'events' });
    for (const e of allEvents) {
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
    const finished = match.phase === 'finished';
    const side = h('div', {},
      h('h3', {}, t('resolutionTitle', { n: round })),
      h('p', { class: 'muted small' }, t('income')),
      allEvents.length ? events : null,
      result.battles.length ? battles : h('p', { class: 'muted' }, t('noBattles')),
      finished
        ? button(t('resultsTitle'), resultsScreen, 'primary')
        : h('div', { class: 'row' },
          button(t('nextRound'), () => { const q = deck.draw(); match = beginRoundQuestion(match, q, clock); roundQuestion(q); }, 'primary'),
          button(t('endMatch'), resultsScreen, 'small')),
    );
    return gameScreen(viewer, { map: renderMap({ game: true, state: match, fog: { kind: 'player', view: viewFor(match, viewer, GOVERNORATES) } }), side });
  }, true);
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

setupScreen();
