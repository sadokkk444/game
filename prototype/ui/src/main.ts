// Browser prototype (issue #9): one phone passed between 2 to 6 players.
// The engine decides everything; this file only shows screens and collects answers and orders.
import type { Answer, Army, HeroId, MatchState, Order, Question, Units } from '@game/engine';
import {
  RuleError, START, TIMING, assaultWinChance, beginRoundQuestion, beginSplitQuestion, checkOrders, correctPlayers,
  createMatch, createRng, emptyUnits, endRound, endRoundQuestion, endSplitQuestion, isGreatWar, leaderOf,
  pickGovernorate, rankAnswers, resolveRound, roundSeed, standings, startWar, totalUnits, UNIT_TYPES,
} from '@game/engine';
import { GOVERNORATES, GOVERNORATE_LIST, QuestionDeck } from './data.ts';
import { getLang, heroName, moveErrorText, setLang, sizeName, t, terrainName, unitName } from './i18n.ts';
import { PLAYER_COLOURS, playerColour, renderMap, seenArmy } from './map.ts';
import './style.css';

// A viewer id no player has: the public view, where every army shows only as a size.
const PUBLIC = '';
const HEROES: HeroId[] = ['veyra', 'korrik', 'draxen', 'brakka', 'tivor', 'mirell'];
const app = document.querySelector<HTMLDivElement>('#app')!;

let match: MatchState;
let deck: QuestionDeck;
let clock = 0;               // virtual server time (ms): the engine's timers run on it, not on the wall clock
let redraw: () => void = () => {};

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

function show(build: () => Node): void {
  redraw = () => {
    app.replaceChildren(topBar(), build());
  };
  redraw();
  window.scrollTo(0, 0);
}

function topBar(): HTMLElement {
  return h('header', { class: 'top' },
    h('strong', {}, t('title')),
    button(t('language'), () => { setLang(getLang() === 'ar' ? 'en' : 'ar'); redraw(); }, 'lang'),
  );
}

const nameOf = (id: string | null) => (id === null ? t('neutral') : match.players.find((p) => p.id === id)?.name ?? id);
const govName = (id: string) => GOVERNORATES[id]!.name[getLang()];
const chip = (id: string | null) => h('span', { class: 'chip', style: `background:${playerColour(match, id)}` }, nameOf(id));

function unitsText(u: Units): string {
  const parts = UNIT_TYPES.filter((k) => u[k] > 0).map((k) => `${u[k]} ${unitName(k)}`);
  return parts.length ? parts.join(getLang() === 'ar' ? '، ' : ', ') : '0';
}

function answerText(q: Question): string {
  if (q.kind === 'choice') return q.options![getLang()][q.answer]!;
  return String(q.answer);
}

/** Pass-the-phone: a screen that hides the previous player's secrets. */
function passTo(playerId: string, then: () => void): void {
  show(() => h('section', { class: 'pass' },
    h('h2', {}, t('passTo', { name: nameOf(playerId) })),
    h('p', {}, t('passHint')),
    button(t('ready'), then, 'primary'),
  ));
}

// ------------------------------------------------------------------ setup

interface SetupPlayer { name: string; hero: HeroId }
let setupPlayers: SetupPlayer[] = [
  { name: '', hero: 'veyra' },
  { name: '', hero: 'korrik' },
];
let warMinutes = 10;

function setupScreen(): void {
  show(() => {
    const list = h('div', { class: 'players' });
    setupPlayers.forEach((p, i) => {
      const name = h('input', { value: p.name, placeholder: t('playerN', { n: i + 1 }), 'aria-label': t('name') });
      name.addEventListener('input', () => { p.name = name.value; });
      const hero = h('select', { 'aria-label': t('hero') });
      for (const id of HEROES) {
        const o = h('option', { value: id }, heroName(id));
        if (id === p.hero) o.selected = true;
        hero.append(o);
      }
      hero.addEventListener('change', () => { p.hero = hero.value as HeroId; });
      list.append(h('div', { class: 'player-row' },
        h('span', { class: 'dot', style: `background:${PLAYER_COLOURS[i]}` }),
        name, hero,
        setupPlayers.length > START.minPlayers ? button(t('remove'), () => { setupPlayers.splice(i, 1); redraw(); }, 'small') : null,
      ));
    });
    const minutes = h('select', { 'aria-label': 'minutes' });
    for (const m of [5, 10, 20]) {
      const o = h('option', { value: String(m) }, `${m} min`);
      if (m === warMinutes) o.selected = true;
      minutes.append(o);
    }
    minutes.addEventListener('change', () => { warMinutes = Number(minutes.value); });
    return h('section', {},
      h('p', { class: 'muted' }, t('subtitle')),
      h('h2', {}, t('players')),
      list,
      setupPlayers.length < START.maxPlayers
        ? button(t('addPlayer'), () => { setupPlayers.push({ name: '', hero: HEROES[setupPlayers.length % HEROES.length]! }); redraw(); })
        : null,
      h('div', { class: 'row' }, minutes),
      button(t('start'), startMatch, 'primary'),
    );
  });
}

function startMatch(): void {
  const seedSecret = Math.random().toString(36).slice(2);
  const matchId = `local-${Date.now()}`;
  clock = 1_000_000;
  deck = new QuestionDeck(createRng(`${matchId}:questions:${seedSecret}`));
  match = createMatch({
    matchId,
    mode: 'solo',
    players: setupPlayers.map((p, i) => ({ id: `p${i + 1}`, name: p.name.trim() || t('playerN', { n: i + 1 }), hero: p.hero })),
    governorates: GOVERNORATE_LIST,
    seedSecret,
    now: clock,
  });
  splitTurn();
}

// ------------------------------------------------------------------ questions

/** Each player answers in turn, alone with the phone. Answer time is measured from when they see it. */
function askEveryone(question: Question, limitMs: number, heading: string, done: (answers: Answer[]) => void): void {
  const answers: Answer[] = [];
  const ids = match.players.map((p) => p.id);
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

function askOne(q: Question, limitMs: number, heading: string, playerId: string, done: (value: number | null, ms: number) => void): void {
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
      h('div', { class: 'muted' }, `${heading} · ${nameOf(playerId)}`),
      h('div', { class: 'countdown' }, t('timeLeft', { s: Math.ceil(limitMs / 1000) })),
      h('h2', {}, q.text[lang]),
    );
    if (q.kind === 'choice') {
      const grid = h('div', { class: 'options' });
      q.options![lang].forEach((label, i) => grid.append(button(label, () => finish(i), 'option')));
      body.append(grid);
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
  const heading = t('splitTitle', { n: match.split!.questionIndex + 1, total: START.splitQuestions });
  askEveryone(q, limit, heading, (answers) => {
    const ranking = rankAnswers(q, answers);
    match = endSplitQuestion(match, q, answers, clock + limit);
    clock += limit;
    show(() => h('section', {},
      h('h2', {}, heading),
      h('p', {}, q.text[getLang()]),
      h('p', { class: 'answer' }, t('answerWas', { answer: answerText(q) })),
      h('p', {}, q.kind === 'choice'
        ? t('correctList', { names: ranking.map(nameOf).join('، ') || t('nobody') })
        : ranking.map((id) => `${nameOf(id)}: ${answers.find((a) => a.playerId === id)?.value}`).join(' · ')),
      match.split!.pickOrder.length === 0 ? h('p', {}, t('nobodyRight')) : null,
      button(t('continue'), () => (match.split!.pickOrder.length ? pickTurn() : splitTurn()), 'primary'),
    ));
  });
}

function pickTurn(): void {
  const picker = match.split!.pickOrder[0]!;
  show(() => h('section', {},
    h('h2', {}, t('winnerPicks', { name: nameOf(picker) })),
    renderMap({
      state: match,
      viewer: null,
      selectable: (id) => match.governorates[id]!.owner === null,
      onPick: (id) => {
        match = pickGovernorate(match, picker, id, clock);
        if (match.phase === 'capital') capitalTurn();
        else if (match.split!.pickOrder.length) pickTurn();
        else splitTurn();
      },
    }),
  ));
}

// ------------------------------------------------------------------ capitals

function capitalTurn(): void {
  const choices: Record<string, string> = {};
  const players = match.players.filter((p) => Object.values(match.governorates).some((g) => g.owner === p.id));
  const next = (i: number): void => {
    if (i >= players.length) {
      const first = deck.draw();
      match = startWar(match, choices, first, clock, GOVERNORATES);
      // Prototype setting: a shorter war than the design's 20 minutes, chosen at setup.
      match.warEndsAt = clock + warMinutes * 60_000;
      roundQuestion(first);
      return;
    }
    const p = players[i]!;
    let chosen: string | null = null;
    passTo(p.id, () => show(() => h('section', {},
      h('h2', {}, t('capitalTitle', { name: p.name })),
      h('p', { class: 'muted' }, t('capitalHint')),
      renderMap({
        state: match,
        viewer: p.id,
        selectable: (id) => match.governorates[id]!.owner === p.id,
        selected: chosen ? [chosen] : [],
        onPick: (id) => { chosen = id; redraw(); },
      }),
      chosen ? button(`${t('confirm')}: ${govName(chosen)}`, () => { choices[p.id] = chosen!; next(i + 1); }, 'primary') : null,
    )));
  };
  next(0);
}

// ------------------------------------------------------------------ the round

function roundQuestion(q: Question): void {
  const heading = t('roundQuestionTitle', { n: match.round });
  askEveryone(q, TIMING.questionMs, heading, (answers) => {
    const correct = correctPlayers(q, answers);
    clock += TIMING.questionMs;
    match = endRoundQuestion(match, q, answers, clock);
    show(() => h('section', {},
      h('h2', {}, heading),
      h('p', {}, q.text[getLang()]),
      h('p', { class: 'answer' }, t('answerWas', { answer: answerText(q) })),
      h('p', {}, t('correctList', { names: correct.map(nameOf).join('، ') || t('nobody') })),
      button(t('continue'), planningTurns, 'primary'),
    ));
  });
}

function planningTurns(): void {
  const orders: Record<string, Order[]> = {};
  const players = match.players.filter((p) => !p.rebel);
  const next = (i: number): void => {
    if (i >= players.length) { resolve(orders); return; }
    const p = players[i]!;
    orders[p.id] = [];
    passTo(p.id, () => planningScreen(p.id, orders[p.id]!, () => next(i + 1)));
  };
  next(0);
}

// Midpoint of each size band, to estimate a hidden army (fog of war) for the win chance.
const SIZE_GUESS = { small: 2, medium: 5, large: 8.5 } as const;

function estimatedDefender(viewer: string, at: string): Army {
  const gov = match.governorates[at]!;
  const seen = seenArmy(match, viewer, at);
  const units = !seen ? emptyUnits() : 'exact' in seen ? seen.exact : { ...emptyUnits(), infantry: SIZE_GUESS[seen.size] };
  return { player: gov.owner, units };
}

function planningScreen(playerId: string, orders: Order[], done: () => void): void {
  const me = match.players.find((p) => p.id === playerId)!;
  let path: string[] = [];
  let units: Units = emptyUnits();
  let withHero = false;

  const sentFrom = (start: string): Units => {
    const sent = emptyUnits();
    for (const o of orders) if (o.type === 'move' && o.path[0] === start) for (const k of UNIT_TYPES) sent[k] += o.units[k];
    return sent;
  };
  const owns = (id: string) => match.governorates[id]!.owner === playerId;
  const reachable = (start: string): string[] => {
    const one = GOVERNORATES[start]!.neighbours;
    const two = one.filter(owns).flatMap((mid) => GOVERNORATES[mid]!.neighbours.map((x) => x));
    return [...new Set([...one, ...two])].filter((x) => x !== start);
  };
  const pathTo = (start: string, target: string): string[] => {
    if (GOVERNORATES[start]!.neighbours.includes(target)) return [start, target];
    const mid = GOVERNORATES[start]!.neighbours.find((m) => owns(m) && GOVERNORATES[m]!.neighbours.includes(target));
    return mid ? [start, mid, target] : [start, target];
  };

  const canStart = (id: string) => owns(id) && (totalUnits(match.governorates[id]!.units) > 0 || me.heroAt === id);
  // First tap: the army's governorate. Second tap: the target (tap the start again to cancel).
  const pick = (id: string) => {
    if (path.length === 1 && id !== path[0]) {
      path = pathTo(path[0]!, id);
      units = emptyUnits();
      withHero = false;
    } else {
      path = path.length === 1 ? [] : [id];
    }
    redraw();
  };

  show(() => {
    const lang = getLang();
    const header = h('div', { class: 'status' },
      h('h2', {}, t('planningTitle', { name: me.name, n: match.round })),
      h('div', {}, chip(playerId), ' ', t('resources', { a: me.attack, d: me.defence }), ' · ',
        t('governoratesCount', { n: Object.values(match.governorates).filter((g) => g.owner === playerId).length }),
        ' · ', heroName(me.hero)),
      isGreatWar(match, clock) ? h('div', { class: 'great-war' }, t('greatWar')) : null,
    );

    const map = renderMap({
      state: match,
      viewer: playerId,
      selected: path,
      selectable: (id) => (path.length === 1 ? id === path[0] || reachable(path[0]!).includes(id) : canStart(id)),
      onPick: pick,
    });

    const panel = h('div', { class: 'panel' });
    if (path.length === 0) panel.append(h('p', { class: 'muted' }, t('planHint')));
    if (path.length === 1) panel.append(h('p', {}, t('armyIn', { name: govName(path[0]!) })), h('p', { class: 'muted' }, t('planHint')));
    if (path.length >= 2) {
      const start = path[0]!;
      const target = path[path.length - 1]!;
      const attacking = !owns(target);
      const available = match.governorates[start]!.units;
      const sent = sentFrom(start);
      const order: Order = { type: 'move', path, units, ...(withHero ? { withHero: true } : {}) };
      const error = checkOrders(match, GOVERNORATES, playerId, [...orders, order]).at(-1) ?? null;
      const g = GOVERNORATES[target]!;
      const seen = seenArmy(match, playerId, target);

      panel.append(
        h('p', {}, h('strong', {}, attacking ? t('attack') : t('move')), ' ',
          `${t('from')} ${govName(start)}${path.length === 3 ? ` (${t('via')} ${govName(path[1]!)})` : ''} ${t('to')} ${govName(target)}`),
        h('p', { class: 'muted' }, `${terrainName(g.terrain)} · ${nameOf(match.governorates[target]!.owner)}${seen ? ` · ${'exact' in seen ? unitsText(seen.exact) : sizeName(seen.size)}` : ''}`),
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
        panel.append(h('label', { class: 'row' }, box, `${t('withHero')} (${heroName(me.hero)})`));
      }
      if (attacking && error === null && (totalUnits(units) > 0 || withHero)) {
        const attacker: Army = { player: playerId, units, ...(withHero ? { hero: me.hero } : {}) };
        const isCapital = match.players.some((p) => p.capital === target);
        const chance = assaultWinChance(attacker, {
          at: target, terrain: g.terrain, fort: isCapital ? match.governorates[target]!.fort : 0,
          defender: estimatedDefender(playerId, target), leader: leaderOf(match),
        });
        panel.append(h('p', { class: 'chance' }, t('winChance', { p: Math.round(chance * 100) })),
          h('p', { class: 'muted small' }, t('winChanceNote')));
      }
      if (error && (totalUnits(units) > 0 || withHero)) panel.append(h('p', { class: 'error' }, moveErrorText(error)));
      const add = button(t('addOrder'), () => { orders.push(order); path = []; units = emptyUnits(); withHero = false; redraw(); }, 'primary');
      add.disabled = error !== null;
      panel.append(h('div', { class: 'row' }, add, button(t('cancel'), () => { path = []; redraw(); })));
    }

    const errors = checkOrders(match, GOVERNORATES, playerId, orders);
    const list = h('ol', { class: 'orders' });
    orders.forEach((o, i) => {
      if (o.type !== 'move') return;
      const target = o.path[o.path.length - 1]!;
      const err = errors[i] ?? null;
      list.append(h('li', {},
        `${owns(target) ? t('move') : t('attack')}: ${o.path.map(govName).join(' → ')} · ${unitsText(o.units)}${o.withHero ? ` + ${heroName(me.hero)}` : ''}`,
        err ? h('span', { class: 'error' }, ` ${moveErrorText(err)}`) : '',
        button('✕', () => { orders.splice(i, 1); redraw(); }, 'small'),
      ));
    });

    return h('section', { class: 'planning', dir: lang === 'ar' ? 'rtl' : 'ltr' },
      header,
      h('div', { class: 'split-view' }, map, h('div', { class: 'side' },
        panel,
        h('h3', {}, t('orders')),
        orders.length ? list : h('p', { class: 'muted' }, t('noOrders')),
        h('details', { class: 'soon' }, h('summary', {}, t('notYet')), h('p', { class: 'muted small' }, t('notYetHint'))),
        button(t('done'), done, 'primary'),
      )),
    );
  });
}

// ------------------------------------------------------------------ resolution and results

function resolve(orders: Record<string, Order[]>): void {
  const rng = createRng(roundSeed(match.matchId, match.round, match.seedSecret));
  const playerOrders = Object.entries(orders).map(([playerId, list]) => ({ playerId, round: match.round, orders: list }));
  const result = resolveRound(match, playerOrders, [], rng, GOVERNORATES);
  clock += TIMING.planningMs + TIMING.resolutionMs;
  match = endRound(result.newState, clock);
  const round = result.round;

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
    for (const e of result.events) {
      const text = e.type === 'captured' ? t('evCaptured', { by: nameOf(e.by), at: govName(e.at) })
        : e.type === 'capital-fell' ? t('evCapitalFell', { owner: nameOf(e.owner), by: nameOf(e.by), a: e.taken.attack, d: e.taken.defence })
        : e.type === 'hero-wounded' ? t('evHeroWounded', { player: nameOf(e.player) })
        : e.type === 'became-rebel' ? t('evRebel', { player: nameOf(e.player) })
        : e.type;
      events.append(h('li', {}, text));
    }
    const finished = match.phase === 'finished';
    const minutesLeft = Math.max(0, Math.round(((match.warEndsAt ?? clock) - clock) / 60_000));
    return h('section', {},
      h('h2', {}, t('resolutionTitle', { n: round })),
      finished ? null : h('p', { class: 'muted' }, t('roundOf', { n: round, m: minutesLeft })),
      h('div', { class: 'split-view' },
        renderMap({ state: match, viewer: PUBLIC }),
        h('div', { class: 'side' },
          result.events.length ? events : null,
          result.battles.length ? battles : h('p', { class: 'muted' }, t('noBattles')),
          finished
            ? button(t('resultsTitle'), resultsScreen, 'primary')
            : h('div', { class: 'row' },
              button(t('nextRound'), () => { const q = deck.draw(); match = beginRoundQuestion(match, q, clock); roundQuestion(q); }, 'primary'),
              button(t('endMatch'), resultsScreen)),
        )),
    );
  });
}

function resultsScreen(): void {
  const { ranking, tied } = standings(match);
  show(() => h('section', {},
    h('h2', {}, t('resultsTitle')),
    h('ol', { class: 'ranking' }, ...ranking.map((s) => h('li', {},
      chip(s.player), ` ${t('governoratesCount', { n: s.governorates })} · ${t('points', { n: s.controlPoints })}`))),
    tied.length ? h('p', { class: 'muted' }, t('tiedNote')) : null,
    renderMap({ state: match, viewer: null }),
    button(t('newMatch'), setupScreen, 'primary'),
  ));
}

window.addEventListener('error', (e) => {
  if (e.error instanceof RuleError) alert(e.error.message);
});

setupScreen();
