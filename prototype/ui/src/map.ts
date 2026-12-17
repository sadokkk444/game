// The 2D map of the fantasy continent's 30 lands (#106), drawn from data/fantasy/map-shapes.json.
import type { ArmySize, GovernorateView, MatchState, PlayerView, Units } from '@game/engine';
import { armySize, totalUnits } from '@game/engine';
import shapes from '../../../data/fantasy/map-shapes.json';
import { GOVERNORATES } from './data.ts';
import { getLang, t } from './i18n.ts';

const SVG = 'http://www.w3.org/2000/svg';
export const PLAYER_COLOURS = ['#d1495b', '#2e86ab', '#edae49', '#66a182', '#8e5ea2', '#f08a4b'];
const NEUTRAL = '#d9d4c7';

type Shape = { path: string; label: number[] };
const SHAPES: Record<string, Shape> = shapes.governorates;

/**
 * What the map shows of the armies (fog of war):
 * - 'all': everything exactly (the split, before the war, and the final results);
 * - 'public': what everyone may see on a shared screen: owners, and every army as a size;
 * - a player's view from the engine's `viewFor`: exact where they see, a size elsewhere.
 */
export type Fog = { kind: 'all' } | { kind: 'public' } | { kind: 'player'; view: PlayerView };

/** A governorate as the map shows it, under a given fog. */
export function seen(state: MatchState, fog: Fog, id: string): GovernorateView {
  const gov = state.governorates[id]!;
  if (fog.kind === 'player') return fog.view.state.governorates[id]!;
  if (fog.kind === 'all') {
    return { owner: gov.owner, units: gov.units, recruiting: gov.recruiting, fort: gov.fort, depot: gov.depot, watchtower: gov.watchtower };
  }
  const n = totalUnits(gov.units);
  return n > 0 ? { owner: gov.owner, size: armySize(n) } : { owner: gov.owner };
}

export type SeenArmy = { exact: Units } | { size: ArmySize } | null;

export function seenArmy(state: MatchState, fog: Fog, id: string): SeenArmy {
  const v = seen(state, fog, id);
  if (v.units) return { exact: v.units };
  return v.size ? { size: v.size } : null;
}

export interface MapOptions {
  state: MatchState;
  fog: Fog;
  selectable?: (id: string) => boolean;
  selected?: string[];               // highlighted governorates (e.g. a move's path)
  onPick?: (id: string) => void;
  /** Drag from a governorate where dragFrom is true to another one: onDrag(from, to). A tap still calls onPick. */
  dragFrom?: (id: string) => boolean;
  onDrag?: (from: string, to: string) => void;
  /** A game screen (landscape): the map fits the phone's height, with bigger marks and names only where selected. */
  game?: boolean;
}

export function playerColour(state: MatchState, playerId: string | null): string {
  if (playerId === null) return NEUTRAL;
  const i = state.players.findIndex((p) => p.id === playerId);
  return PLAYER_COLOURS[i % PLAYER_COLOURS.length] ?? NEUTRAL;
}

function el<K extends keyof SVGElementTagNameMap>(name: K, attrs: Record<string, string | number> = {}): SVGElementTagNameMap[K] {
  const e = document.createElementNS(SVG, name);
  for (const [k, v] of Object.entries(attrs)) e.setAttribute(k, String(v));
  return e;
}

function text(x: number, y: number, size: number, cls: string, content: string): SVGTextElement {
  const e = el('text', { x, y, 'font-size': size, class: cls });
  e.textContent = content;
  return e;
}

export const SIZE_LETTER = { ar: { small: 'ص', medium: 'م', large: 'ك' }, en: { small: 'S', medium: 'M', large: 'L' } } as const;

function drawGovernorates(svg: SVGSVGElement, ids: string[], opts: MapOptions, scale: number, names = true): void {
  const { state, fog } = opts;
  const lang = getLang();
  const heroes = fog.kind === 'player' ? fog.view.state.players : fog.kind === 'all' ? state.players : [];
  for (const id of ids) {
    const shape = SHAPES[id]!;
    const view = seen(state, fog, id);
    const selectable = opts.selectable?.(id) ?? false;
    const selected = opts.selected?.includes(id) ?? false;
    const g = el('g', { class: `gov${selectable ? ' selectable' : ''}${selected ? ' selected' : ''}`, 'data-id': id });
    g.append(el('path', {
      d: shape.path,
      fill: playerColour(state, view.owner),
      stroke: selected ? '#111' : '#4a4a4a',
      'stroke-width': (selected ? 2 : 0.6) * scale,
    }));

    const [x = 0, y = 0] = shape.label;
    if (names || selected) g.append(text(x, y - 9 * scale, 10.5 * scale, 'gov-name', GOVERNORATES[id]!.name[lang]));
    // The governorate's value (1 to 3): income and how many units it recruits each round.
    const value = GOVERNORATES[id]!.value;
    if (value) {
      g.append(el('circle', { cx: x - 14 * scale, cy: y - 2 * scale, r: 5 * scale, fill: '#e9c46a', stroke: '#6b4f12', 'stroke-width': 0.5 * scale, class: 'value' }));
      g.append(text(x - 14 * scale, y + 1.2 * scale, 7.5 * scale, 'value-n', String(value)));
    }

    if (view.units || view.size) {
      const label = view.units ? String(totalUnits(view.units)) : SIZE_LETTER[lang][view.size!];
      g.append(el('circle', { cx: x, cy: y + 4 * scale, r: 8.5 * scale, fill: '#fff', stroke: '#222', 'stroke-width': 0.6 * scale }));
      g.append(text(x, y + 7.6 * scale, 10 * scale, 'army-n', label));
    }
    const recruits = view.recruiting ? totalUnits(view.recruiting) : 0;
    if (recruits > 0) g.append(text(x, y + 20 * scale, 8 * scale, 'recruits', `+${recruits}`));

    // Capitals are public; buildings only where the fog shows them.
    const isCapital = state.players.some((p) => p.capital === id) || state.teams?.some((tm) => tm.capital === id);
    if (isCapital) g.append(text(x + 13 * scale, y + 2 * scale, 12 * scale, 'capital', '★'));
    const marks = [view.fort ? '▲'.repeat(view.fort) : '', view.depot ? '◆' : '', view.watchtower ? '◉' : ''].join('');
    if (marks) g.append(text(x - 15 * scale, y + 12 * scale, 8 * scale, 'fort', marks));
    if (heroes.some((p) => p.heroAt === id)) g.append(text(x + 13 * scale, y + 13 * scale, 11 * scale, 'hero', '⚑'));

    if (opts.onDrag && opts.dragFrom?.(id)) {
      g.classList.add('draggable');
      g.addEventListener('pointerdown', (e) => startDrag(e, svg, id, opts));
    } else if (selectable && opts.onPick) g.addEventListener('click', () => opts.onPick!(id));
    const title = el('title');
    title.textContent = GOVERNORATES[id]!.name[lang];
    g.append(title);
    svg.append(g);
  }
}

/** The whole continent. Every land is big enough to tap, so there is no zoomed inset any more. */
export function renderMap(opts: MapOptions): HTMLElement {
  const wrap = document.createElement('div');
  wrap.className = 'map';

  // Marks (names, values, armies) keep about the same size on screen, whatever the map's size:
  // the scale is the map units per screen pixel, guessed from the space the map gets.
  const [, , vw = 960, vh = 540] = String(shapes.viewBox).split(' ').map(Number);
  const space = opts.game
    ? [window.innerWidth * 0.56, window.innerHeight - 56]      // the middle column of the game screen
    : [Math.min(760, window.innerWidth - 24), window.innerHeight];
  const scale = Math.max(1, Math.max(vw / Math.max(240, space[0]!), vh / Math.max(200, space[1]!)) * 0.9);
  const svg = el('svg', { viewBox: shapes.viewBox, class: 'map-main', role: 'img', 'data-scale': scale });
  drawGovernorates(svg, Object.keys(SHAPES), opts, scale, !opts.game);
  wrap.append(svg);

  const credit = document.createElement('div');
  credit.className = 'credit';
  credit.textContent = t('mapLegend');
  wrap.append(credit);
  return wrap;
}

// ------------------------------------------------------------------ dragging orders

/** The point of an SVG where a pointer event is. */
function svgPoint(svg: SVGSVGElement, e: PointerEvent): [number, number] {
  const m = svg.getScreenCTM();
  if (!m) return [0, 0];
  const p = new DOMPoint(e.clientX, e.clientY).matrixTransform(m.inverse());
  return [p.x, p.y];
}

/** Which land is under the pointer. */
function governorateAt(e: PointerEvent): string | null {
  const hit = document.elementFromPoint(e.clientX, e.clientY);
  return hit?.closest('[data-id]')?.getAttribute('data-id') ?? null;
}

function startDrag(e: PointerEvent, svg: SVGSVGElement, from: string, opts: MapOptions): void {
  e.preventDefault();
  const [x0, y0] = SHAPES[from]!.label as [number, number];
  const startX = e.clientX, startY = e.clientY;
  let moved = false;
  const line = el('line', { x1: x0, y1: y0, x2: x0, y2: y0, class: 'drag-line' });
  const scale = Number(svg.getAttribute('data-scale') ?? 1);
  line.setAttribute('stroke-width', String(3 * scale));
  const move = (ev: PointerEvent) => {
    if (Math.hypot(ev.clientX - startX, ev.clientY - startY) > 8) moved = true;
    if (!moved) return;
    if (!line.isConnected) svg.append(line);
    const [x, y] = svgPoint(svg, ev);
    line.setAttribute('x2', String(x));
    line.setAttribute('y2', String(y));
  };
  const up = (ev: PointerEvent) => {
    window.removeEventListener('pointermove', move);
    window.removeEventListener('pointerup', up);
    line.remove();
    const to = governorateAt(ev);
    if (!moved || to === from || to === null) opts.onPick?.(from);
    else opts.onDrag!(from, to);
  };
  window.addEventListener('pointermove', move);
  window.addEventListener('pointerup', up);
}

// ------------------------------------------------------------------ the battles, animated

export interface ArmyMove { player: string | null; path: string[]; label: string }
export interface Hit { at: string; player: string | null; lost: number }

const point = (id: string) => SHAPES[id]!.label as [number, number];

// Set by the Skip button: every running and later step of the current battle ends at once.
let skipping = false;
export function skipAnimation(): void {
  skipping = true;
}

function tween(ms: number, step: (k: number) => void): Promise<void> {
  return new Promise((done) => {
    let over = false;
    const end = () => { if (over) return; over = true; step(1); done(); };
    // A hidden or throttled page may get no animation frames: a timer always ends it on time.
    if (document.hidden || skipping) { end(); return; }
    const start = performance.now();
    const frame = (now: number) => {
      if (over) return;
      if (skipping) { end(); return; }
      const k = Math.max(0, Math.min(1, (now - start) / ms));
      step(k);
      if (k < 1) requestAnimationFrame(frame); else end();
    };
    requestAnimationFrame(frame);
    setTimeout(end, ms + 150);
  });
}

/**
 * Plays the round on a drawn map: armies march along their paths, losses fly up where they
 * fought, then the governorates take their new owner's colour. Resolves when it is over.
 */
export async function animateRound(
  mapEl: HTMLElement, state: MatchState, moves: ArmyMove[], hits: Hit[], newOwners: Record<string, string | null>,
): Promise<void> {
  const svg = mapEl.querySelector<SVGSVGElement>('.map-main');
  if (!svg) return;
  skipping = false;
  const layer = el('g', { class: 'fx' });
  svg.append(layer);
  const vb = svg.viewBox.baseVal;
  const k = Math.max(1, vb.width / Math.max(1, svg.getBoundingClientRect().width));  // map units per screen pixel

  // 1. Armies march (0.9 s; playtest #58: battles felt slow).
  const tokens = moves.filter((m) => m.path.length >= 2).map((m) => {
    const g = el('g', {});
    g.append(el('circle', { r: 10 * k, fill: playerColour(state, m.player), stroke: '#111', 'stroke-width': 1.2 * k }));
    g.append(text(0, 4 * k, 11 * k, 'army-token', m.label));
    layer.append(g);
    return { g, pts: m.path.map(point) };
  });
  await tween(900, (k) => {
    for (const { g, pts } of tokens) {
      const f = k * (pts.length - 1);
      const i = Math.min(pts.length - 2, Math.floor(f));
      const [ax, ay] = pts[i]!, [bx, by] = pts[i + 1]!;
      const u = f - i;
      g.setAttribute('transform', `translate(${ax + (bx - ax) * u},${ay + (by - ay) * u})`);
    }
  });

  // 2. Losses fly up (0.8 s).
  const flying = hits.filter((h) => h.lost > 0).map((h, i) => {
    const [x, y] = point(h.at);
    const t = text(x + ((i % 3) - 1) * 14 * k, y, 16 * k, 'loss', `−${h.lost}`);
    t.setAttribute('fill', playerColour(state, h.player));
    layer.append(t);
    return { t, y };
  });
  await tween(800, (kk) => {
    for (const { t, y } of flying) {
      t.setAttribute('y', String(y - 30 * k * kk));
      t.setAttribute('opacity', String(1 - kk * 0.8));
    }
  });

  // 3. Captured governorates change colour (0.5 s, a CSS transition).
  layer.remove();
  for (const [id, owner] of Object.entries(newOwners)) {
    for (const p of mapEl.querySelectorAll<SVGPathElement>(`[data-id="${id}"] path`)) {
      p.style.transition = skipping ? 'none' : 'fill 0.5s';
      p.setAttribute('fill', playerColour(state, owner));
    }
  }
  if (Object.keys(newOwners).length) await tween(600, () => {});
}
