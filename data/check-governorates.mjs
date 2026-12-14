// Checks data/governorates.json against docs/data-format.md.
// Run: node data/check-governorates.mjs
import { readFileSync } from 'node:fs';

const file = new URL('./governorates.json', import.meta.url);
const govs = JSON.parse(readFileSync(file, 'utf8'));

const REGIONS = {
  'greater-tunis': 4, 'north-east': 3, 'north-west': 4, 'centre-east': 4,
  'centre-west': 3, 'south-east': 3, 'south-west': 3,
};
const TERRAINS = new Set(['mountains', 'desert', 'plains', 'coast']);

const errors = [];
const byId = new Map();

if (govs.length !== 24) errors.push(`expected 24 governorates, found ${govs.length}`);

for (const g of govs) {
  if (byId.has(g.id)) errors.push(`duplicate id: ${g.id}`);
  byId.set(g.id, g);
  if (!/^[a-z]+(-[a-z]+)*$/.test(g.id)) errors.push(`${g.id}: id must be kebab-case`);
  if (!g.name?.ar || !g.name?.en) errors.push(`${g.id}: needs an Arabic and an English name`);
  if (!(g.region in REGIONS)) errors.push(`${g.id}: unknown region "${g.region}"`);
  if (!TERRAINS.has(g.terrain)) errors.push(`${g.id}: unknown terrain "${g.terrain}"`);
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

for (const [region, size] of Object.entries(REGIONS)) {
  const count = govs.filter((g) => g.region === region).length;
  if (count !== size) errors.push(`region ${region}: expected ${size} governorates, found ${count}`);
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

if (errors.length) {
  console.error(`governorates.json: ${errors.length} problem(s)\n- ${errors.join('\n- ')}`);
  process.exit(1);
}
const borders = govs.reduce((sum, g) => sum + g.neighbours.length, 0) / 2;
console.log(`governorates.json OK: ${govs.length} governorates, ${borders} borders, 7 regions, map connected`);
