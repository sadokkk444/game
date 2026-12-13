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

const SIZE_LETTER = { ar: { small: 'ص', medium: 'م', large: 'ك' }, en: { small: 'S', medium: 'M', large: 'L' } } as const;

function drawGovernorates(svg: SVGSVGElement, ids: string[], opts: MapOptions, scale: number): void {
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
    g.append(text(x, y - 9 * scale, 10.5 * scale, 'gov-name', GOVERNORATES[id]!.name[lang]));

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
    if (marks) g.append(text(x - 15 * scale, y + 8 * scale, 8 * scale, 'fort', marks));
    if (heroes.some((p) => p.heroAt === id)) g.append(text(x + 13 * scale, y + 13 * scale, 11 * scale, 'hero', '⚑'));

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
  credit.textContent = `${t('mapLegend')} · ${t('mapAttribution')}`;
  wrap.append(credit);
  return wrap;
}
