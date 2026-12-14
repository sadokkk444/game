// The 2D map of the 24 governorates, drawn from data/map-shapes.json (OpenStreetMap outlines).
import type { ArmySize, GovernorateView, MatchState, PlayerView, Units } from '@game/engine';
import { armySize, totalUnits } from '@game/engine';
import shapes from '../../../data/map-shapes.json';
import { GOVERNORATES } from './data.ts';
import { getLang, t } from './i18n.ts';

const SVG = 'http://www.w3.org/2000/svg';
export const PLAYER_COLOURS = ['#d1495b', '#2e86ab', '#edae49', '#66a182', '#8e5ea2', '#f08a4b'];
const NEUTRAL = '#d9d4c7';
const GREATER_TUNIS = ['tunis', 'ariana', 'ben-arous', 'manouba'];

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

function bbox(ids: string[]): [number, number, number, number] {
  const nums = ids.flatMap((id) => [...SHAPES[id]!.path.matchAll(/(-?[\d.]+),(-?[\d.]+)/g)].map((m) => [+m[1]!, +m[2]!] as const));
  const xs = nums.map(([x]) => x), ys = nums.map(([, y]) => y);
  const pad = 3;
  return [Math.min(...xs) - pad, Math.min(...ys) - pad, Math.max(...xs) - Math.min(...xs) + 2 * pad, Math.max(...ys) - Math.min(...ys) + 2 * pad];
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

/** The whole map, with an inset that zooms on Greater Tunis. */
export function renderMap(opts: MapOptions): HTMLElement {
  const wrap = document.createElement('div');
  wrap.className = 'map';

  const svg = el('svg', { viewBox: shapes.viewBox, class: 'map-main', role: 'img' });
  const others = Object.keys(SHAPES).filter((id) => !GREATER_TUNIS.includes(id));
  // On a game screen the map is about the phone's height; marks keep about the same size on screen.
  const [, , , vh = 867] = String(shapes.viewBox).split(' ').map(Number);
  const mainScale = opts.game ? Math.max(1, (vh / Math.max(240, window.innerHeight - 56)) * 0.75) : 1;
  drawGovernorates(svg, others, opts, mainScale, !opts.game);
  // Greater Tunis is too small to tap on the main map: outlines only there, the inset is interactive.
  for (const id of GREATER_TUNIS) {
    svg.append(el('path', { d: SHAPES[id]!.path, fill: playerColour(opts.state, opts.state.governorates[id]!.owner), stroke: '#4a4a4a', 'stroke-width': 0.4, 'data-gt': id }));
  }
  const [bx, by, bw, bh] = bbox(GREATER_TUNIS);
  svg.append(el('rect', { x: bx, y: by, width: bw, height: bh, fill: 'none', stroke: '#111', 'stroke-dasharray': '2 2', 'stroke-width': 0.8 }));
  wrap.append(svg);

  const inset = document.createElement('div');
  inset.className = 'map-inset';
  const caption = document.createElement('div');
  caption.className = 'inset-caption';
  caption.textContent = t('greaterTunis');
  const insetSvg = el('svg', { viewBox: `${bx} ${by} ${bw} ${bh}`, class: 'map-zoom', 'data-scale': bw / 170 });
  drawGovernorates(insetSvg, GREATER_TUNIS, opts, bw / 170);
  inset.append(caption, insetSvg);
  wrap.append(inset);

  const credit = document.createElement('div');
  credit.className = 'credit';
  const legend = document.createElement('span');
  legend.className = 'legend';
  legend.textContent = `${t('mapLegend')} · `;
  credit.append(legend, t('mapAttribution'));
  credit.title = t('mapLegend');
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

/** Which governorate is under the pointer, on the main map or the Greater Tunis inset. */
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
  const scale = svg.classList.contains('map-zoom') ? Number(svg.getAttribute('data-scale') ?? 1) : 1;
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
    for (const p of mapEl.querySelectorAll<SVGPathElement>(`[data-id="${id}"] path, path[data-gt="${id}"]`)) {
      p.style.transition = skipping ? 'none' : 'fill 0.5s';
      p.setAttribute('fill', playerColour(state, owner));
    }
  }
  if (Object.keys(newOwners).length) await tween(600, () => {});
}
