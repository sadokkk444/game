// Checks the map data against docs/data-format.md: each map's governorates.json and its map-shapes.json.
// Run: node data/check-governorates.mjs
//   data/            Tunisia, the prototype's map (24 governorates, 7 regions)
//   data/fantasy/    the fantasy continent (#106): 30 lands, 8 regions, built by data/fantasy/build-fantasy-map.py
import { readFileSync } from 'node:fs';

const TERRAINS = new Set(['mountains', 'desert', 'plains', 'coast', 'forest', 'swamp', 'snow']);
const REGION_BONUS_SIZES = new Set([3, 4, 5]);   // region sizes with a bonus (docs/design-v0.5.md)

const MAPS = [
  {
    name: 'Tunisia', folder: './', count: 24,
    regions: {
      'greater-tunis': 4, 'north-east': 3, 'north-west': 4, 'centre-east': 4,
      'centre-west': 3, 'south-east': 3, 'south-west': 3,
    },
    terrains: new Set(['mountains', 'desert', 'plains', 'coast']),   // the new terrains are for the fantasy map only
  },
  {
    name: 'fantasy', folder: './fantasy/', count: 30,
    regions: {
      'the-heartlands': 5, greenwood: 4, 'sapphire-coast': 3, frostpeaks: 4,
      'southern-sands': 3, northmarch: 4, 'golden-fields': 4, 'shadow-hills': 3,
    },
    terrains: TERRAINS,
  },
];

const read = (path) => JSON.parse(readFileSync(new URL(path, import.meta.url), 'utf8'));

function check(map) {
  const govs = read(map.folder + 'governorates.json');
  const shapes = read(map.folder + 'map-shapes.json');
  const errors = [];
  const byId = new Map();

  if (govs.length !== map.count) errors.push(`expected ${map.count} governorates, found ${govs.length}`);

  for (const g of govs) {
    if (byId.has(g.id)) errors.push(`duplicate id: ${g.id}`);
    byId.set(g.id, g);
    if (!/^[a-z]+(-[a-z]+)*$/.test(g.id)) errors.push(`${g.id}: id must be kebab-case`);
    if (!g.name?.ar || !g.name?.en) errors.push(`${g.id}: needs an Arabic and an English name`);
    if (!(g.region in map.regions)) errors.push(`${g.id}: unknown region "${g.region}"`);
    if (!map.terrains.has(g.terrain)) errors.push(`${g.id}: unknown terrain "${g.terrain}"`);
    if (![1, 2, 3].includes(g.value)) errors.push(`${g.id}: value must be 1, 2 or 3`);
    if (!Array.isArray(g.neighbours) || g.neighbours.length === 0) errors.push(`${g.id}: no neighbours`);
  }

  for (const g of govs) {
    const seen = new Set();
    for (const n of g.neighbours ?? []) {
      if (seen.has(n)) errors.push(`${g.id}: neighbour ${n} listed twice`);
      seen.add(n);
      if (n === g.id) errors.push(`${g.id}: lists itself as a neighbour`);
      const other = byId.get(n);
      if (!other) errors.push(`${g.id}: unknown neighbour ${n}`);
      else if (!other.neighbours.includes(g.id)) errors.push(`not symmetric: ${g.id} lists ${n}, but ${n} does not list ${g.id}`);
    }
  }

  for (const [region, size] of Object.entries(map.regions)) {
    const count = govs.filter((g) => g.region === region).length;
    if (count !== size) errors.push(`region ${region}: expected ${size} governorates, found ${count}`);
    if (!REGION_BONUS_SIZES.has(size)) errors.push(`region ${region}: no region bonus for ${size} governorates`);
  }

  // Every governorate must be reachable from every other (one connected map).
  const start = govs[0]?.id;
  const reached = new Set([start]);
  const queue = [start];
  while (queue.length) {
    for (const n of byId.get(queue.shift())?.neighbours ?? []) {
      if (byId.has(n) && !reached.has(n)) { reached.add(n); queue.push(n); }
    }
  }
  if (reached.size !== byId.size) errors.push(`map is not connected: ${byId.size - reached.size} governorates unreachable`);

  // map-shapes.json: one outline and one label point, inside the picture, for each governorate.
  const [, , width = 0, height = 0] = String(shapes.viewBox).split(' ').map(Number);
  for (const id of byId.keys()) {
    const s = shapes.governorates?.[id];
    if (!s) { errors.push(`map-shapes.json: no shape for ${id}`); continue; }
    if (!/^M[-\d.,LZM]+Z$/.test(s.path ?? '')) errors.push(`map-shapes.json: ${id} has no closed path`);
    const [x, y] = s.label ?? [];
    if (!(x >= 0 && x <= width && y >= 0 && y <= height)) errors.push(`map-shapes.json: ${id} has its label outside the map`);
  }
  for (const id of Object.keys(shapes.governorates ?? {})) {
    if (!byId.has(id)) errors.push(`map-shapes.json: shape for unknown governorate ${id}`);
  }

  const where = `${map.name} (data/${map.folder.slice(2)})`;
  if (errors.length) {
    console.error(`${where}: ${errors.length} problem(s)\n- ${errors.join('\n- ')}`);
    return false;
  }
  const borders = govs.reduce((sum, g) => sum + g.neighbours.length, 0) / 2;
  console.log(`${where} OK: ${govs.length} governorates, ${borders} borders, ${Object.keys(map.regions).length} regions, map connected, every shape present`);
  return true;
}

const results = MAPS.map(check);
if (results.includes(false)) process.exit(1);
