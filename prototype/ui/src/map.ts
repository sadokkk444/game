// The 2D map of the 24 governorates, drawn from data/map-shapes.json (OpenStreetMap outlines).
import type { MatchState, Units } from '@game/engine';
import { totalUnits } from '@game/engine';
import shapes from '../../../data/map-shapes.json';
import { GOVERNORATES } from './data.ts';
import { getLang, t } from './i18n.ts';

const SVG = 'http://www.w3.org/2000/svg';
export const PLAYER_COLOURS = ['#d1495b', '#2e86ab', '#edae49', '#66a182', '#8e5ea2', '#f08a4b'];
const NEUTRAL = '#d9d4c7';
const GREATER_TUNIS = ['tunis', 'ariana', 'ben-arous', 'manouba'];

type Shape = { path: string; label: number[] };
const SHAPES: Record<string, Shape> = shapes.governorates;

export type ArmySize = 'small' | 'medium' | 'large';

/** What one player may see of a governorate's army (fog of war). */
export type SeenArmy = { exact: Units } | { size: ArmySize } | null;

export function sizeOf(n: number): ArmySize {
  return n <= 3 ? 'small' : n <= 6 ? 'medium' : 'large';
}

/**
 * Fog of war, in the UI until the engine has viewFor (docs/data-format.md):
 * exact units in the viewer's own (and team mates') governorates, a size elsewhere.
 * With no viewer (the split, before the war) every army is shown exactly.
 */
export function seenArmy(state: MatchState, viewer: string | null, id: string): SeenArmy {
  const gov = state.governorates[id]!;
  const n = totalUnits(gov.units);
  const me = viewer ? state.players.find((p) => p.id === viewer) : undefined;
  const ownerPlayer = state.players.find((p) => p.id === gov.owner);
  const friendly = viewer === null || gov.owner === viewer
    || (me?.team !== undefined && ownerPlayer?.team === me.team);
  if (friendly) return { exact: gov.units };
  return n === 0 ? null : { size: sizeOf(n) };
}

export interface MapOptions {
  state: MatchState;
  viewer: string | null;             // whose fog of war; null shows everything
  selectable?: (id: string) => boolean;
  selected?: string[];               // highlighted governorates (e.g. a move's path)
  onPick?: (id: string) => void;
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

function drawGovernorates(svg: SVGSVGElement, ids: string[], opts: MapOptions, scale: number): void {
  const { state } = opts;
  const lang = getLang();
  for (const id of ids) {
    const shape = SHAPES[id]!;
    const gov = state.governorates[id]!;
    const selectable = opts.selectable?.(id) ?? false;
    const selected = opts.selected?.includes(id) ?? false;
    const g = el('g', { class: `gov${selectable ? ' selectable' : ''}${selected ? ' selected' : ''}`, 'data-id': id });
    const path = el('path', {
      d: shape.path,
      fill: playerColour(state, gov.owner),
      stroke: selected ? '#111' : '#4a4a4a',
      'stroke-width': (selected ? 2 : 0.6) * scale,
    });
    g.append(path);

    const [x = 0, y = 0] = shape.label;
    const name = el('text', { x, y: y - 9 * scale, 'font-size': 10.5 * scale, class: 'gov-name' });
    name.textContent = GOVERNORATES[id]!.name[lang];
    g.append(name);

    const seen = seenArmy(state, opts.viewer, id);
    const isCapital = state.players.some((p) => p.capital === id) || state.teams?.some((tm) => tm.capital === id);
    if (seen) {
      const label = 'exact' in seen ? String(totalUnits(seen.exact)) : { small: 'S', medium: 'M', large: 'L' }[seen.size];
      const badge = el('g', { class: 'army' });
      badge.append(el('circle', { cx: x, cy: y + 4 * scale, r: 8.5 * scale, fill: '#fff', stroke: '#222', 'stroke-width': 0.6 * scale }));
      const txt = el('text', { x, y: y + 7.6 * scale, 'font-size': 10 * scale, class: 'army-n' });
      txt.textContent = lang === 'ar' && !('exact' in seen) ? { small: 'ص', medium: 'م', large: 'ك' }[seen.size] : label;
      badge.append(txt);
      g.append(badge);
    }
    if (isCapital) {
      const star = el('text', { x: x + 13 * scale, y: y + 2 * scale, 'font-size': 12 * scale, class: 'capital' });
      star.textContent = '★';
      g.append(star);
    }
    if (gov.fort > 0 && (opts.viewer === null || gov.owner === opts.viewer)) {
      const fort = el('text', { x: x - 14 * scale, y: y + 8 * scale, 'font-size': 9 * scale, class: 'fort' });
      fort.textContent = gov.fort === 2 ? '▲▲' : '▲';
      g.append(fort);
    }
    const heroHere = state.players.find((p) => p.heroAt === id && (opts.viewer === null || p.id === opts.viewer));
    if (heroHere) {
      const hero = el('text', { x: x + 13 * scale, y: y + 13 * scale, 'font-size': 11 * scale, class: 'hero' });
      hero.textContent = '⚑';
      g.append(hero);
    }
    if (selectable && opts.onPick) g.addEventListener('click', () => opts.onPick!(id));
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
  drawGovernorates(svg, others, opts, 1);
  // Greater Tunis is too small to tap on the main map: outlines only there, the inset is interactive.
  for (const id of GREATER_TUNIS) {
    svg.append(el('path', { d: SHAPES[id]!.path, fill: playerColour(opts.state, opts.state.governorates[id]!.owner), stroke: '#4a4a4a', 'stroke-width': 0.4 }));
  }
  const [bx, by, bw, bh] = bbox(GREATER_TUNIS);
  svg.append(el('rect', { x: bx, y: by, width: bw, height: bh, fill: 'none', stroke: '#111', 'stroke-dasharray': '2 2', 'stroke-width': 0.8 }));
  wrap.append(svg);

  const inset = document.createElement('div');
  inset.className = 'map-inset';
  const caption = document.createElement('div');
  caption.className = 'inset-caption';
  caption.textContent = t('greaterTunis');
  const insetSvg = el('svg', { viewBox: `${bx} ${by} ${bw} ${bh}`, class: 'map-zoom' });
  drawGovernorates(insetSvg, GREATER_TUNIS, opts, bw / 170);
  inset.append(caption, insetSvg);
  wrap.append(inset);

  const credit = document.createElement('div');
  credit.className = 'credit';
  credit.textContent = t('mapAttribution');
  wrap.append(credit);
  return wrap;
}
