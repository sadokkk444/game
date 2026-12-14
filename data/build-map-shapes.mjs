// Builds data/map-shapes.json: a simplified 2D outline of each governorate for the prototype map.
// Source: OpenStreetMap governorate boundaries (admin level 4), © OpenStreetMap contributors, ODbL.
//
// Run: node data/build-map-shapes.mjs
// It downloads the boundaries from the Overpass API (about 1 minute), so run it only to rebuild the file.
import { readFileSync, writeFileSync } from 'node:fs';

const OVERPASS = 'https://overpass-api.de/api/interpreter';
const AREA = 'area["ISO3166-1"="TN"][admin_level=2]->.tn;rel(area.tn)["boundary"="administrative"]["admin_level"="4"]';
const ISO_TO_ID = {
  'TN-11': 'tunis', 'TN-12': 'ariana', 'TN-13': 'ben-arous', 'TN-14': 'manouba', 'TN-21': 'nabeul', 'TN-22': 'zaghouan',
  'TN-23': 'bizerte', 'TN-31': 'beja', 'TN-32': 'jendouba', 'TN-33': 'le-kef', 'TN-34': 'siliana', 'TN-41': 'kairouan',
  'TN-42': 'kasserine', 'TN-43': 'sidi-bouzid', 'TN-51': 'sousse', 'TN-52': 'monastir', 'TN-53': 'mahdia', 'TN-61': 'sfax',
  'TN-71': 'gafsa', 'TN-72': 'tozeur', 'TN-73': 'kebili', 'TN-81': 'gabes', 'TN-82': 'medenine', 'TN-83': 'tataouine',
};
const WIDTH = 400;          // SVG units; the height follows the map's proportions
const TOLERANCE = 0.9;      // simplification, in SVG units
const MIN_ISLAND = 6;       // smaller rings (in SVG units², tiny islets) are dropped

async function overpass(query) {
  const res = await fetch(OVERPASS, {
    method: 'POST',
    headers: { 'content-type': 'application/x-www-form-urlencoded', 'user-agent': 'game-prototype-map-build' },
    body: 'data=' + encodeURIComponent(`[out:json][timeout:170];${query}`),
  });
  if (!res.ok) throw new Error(`Overpass: HTTP ${res.status}`);
  return res.json();
}

// Optional: node data/build-map-shapes.mjs <relations.json> <ways.json> to build from saved downloads.
const [relFile, wayFile] = process.argv.slice(2);
const rels = relFile ? JSON.parse(readFileSync(relFile, 'utf8')) : await overpass(`${AREA};out body;`);
const ways = wayFile ? JSON.parse(readFileSync(wayFile, 'utf8')) : await overpass(`${AREA};way(r);out geom;`);
const wayById = new Map(ways.elements.map((w) => [w.id, w]));

// Projection: equirectangular, scaled by cos(latitude) at the middle of Tunisia.
const allPoints = ways.elements.flatMap((w) => w.geometry);
const minLon = Math.min(...allPoints.map((p) => p.lon)), maxLon = Math.max(...allPoints.map((p) => p.lon));
const minLat = Math.min(...allPoints.map((p) => p.lat)), maxLat = Math.max(...allPoints.map((p) => p.lat));
const kx = Math.cos(((minLat + maxLat) / 2) * Math.PI / 180);
const scale = WIDTH / ((maxLon - minLon) * kx);
const HEIGHT = Math.ceil((maxLat - minLat) * scale);
const project = (p) => [(p.lon - minLon) * kx * scale, (maxLat - p.lat) * scale];

// Douglas-Peucker, applied once per way so that two neighbours share exactly the same border line.
function simplify(points) {
  if (points.length < 3) return points;
  const [ax, ay] = points[0], [bx, by] = points[points.length - 1];
  let worst = 0, index = 0;
  for (let i = 1; i < points.length - 1; i++) {
    const [px, py] = points[i];
    const len = Math.hypot(bx - ax, by - ay);
    const d = len === 0 ? Math.hypot(px - ax, py - ay) : Math.abs((bx - ax) * (ay - py) - (ax - px) * (by - ay)) / len;
    if (d > worst) { worst = d; index = i; }
  }
  if (worst <= TOLERANCE) return [points[0], points[points.length - 1]];
  return [...simplify(points.slice(0, index + 1)).slice(0, -1), ...simplify(points.slice(index))];
}
const simplified = new Map();
for (const w of ways.elements) {
  simplified.set(w.id, { nodes: [w.nodes[0], w.nodes[w.nodes.length - 1]], points: simplify(w.geometry.map(project)) });
}

// Joins a relation's outer ways into closed rings by matching end nodes.
function rings(wayIds) {
  const left = wayIds.map((id) => simplified.get(id)).filter(Boolean);
  const result = [];
  while (left.length) {
    const first = left.shift();
    let points = [...first.points];
    let [start, end] = first.nodes;
    while (start !== end) {
      const i = left.findIndex((w) => w.nodes[0] === end || w.nodes[1] === end);
      if (i < 0) break;                       // open ring: keep what we have
      const w = left.splice(i, 1)[0];
      const forward = w.nodes[0] === end;
      const pts = forward ? w.points : [...w.points].reverse();
      points = points.concat(pts.slice(1));
      end = forward ? w.nodes[1] : w.nodes[0];
    }
    result.push(points);
  }
  return result;
}
const area = (ring) => ring.reduce((s, [x, y], i) => {
  const [nx, ny] = ring[(i + 1) % ring.length];
  return s + (x * ny - nx * y);
}, 0) / 2;
function centroid(ring) {
  let cx = 0, cy = 0;
  const a = area(ring);
  ring.forEach(([x, y], i) => {
    const [nx, ny] = ring[(i + 1) % ring.length];
    const f = x * ny - nx * y;
    cx += (x + nx) * f; cy += (y + ny) * f;
  });
  return [cx / (6 * a), cy / (6 * a)];
}
const r1 = (n) => Math.round(n * 10) / 10;

const shapes = {};
for (const rel of rels.elements) {
  const id = ISO_TO_ID[rel.tags['ISO3166-2']];
  if (!id) continue;
  const outer = rel.members.filter((m) => m.type === 'way' && m.role === 'outer').map((m) => m.ref);
  const kept = rings(outer).filter((r) => r.length > 2 && Math.abs(area(r)) >= MIN_ISLAND);
  kept.sort((a, b) => Math.abs(area(b)) - Math.abs(area(a)));
  const path = kept.map((r) => 'M' + r.map(([x, y]) => `${r1(x)},${r1(y)}`).join('L') + 'Z').join('');
  shapes[id] = { path, label: centroid(kept[0]).map(r1) };
}

const out = {
  attribution: '© OpenStreetMap contributors (ODbL)',
  source: 'OpenStreetMap governorate boundaries (admin level 4), simplified by data/build-map-shapes.mjs',
  viewBox: `0 0 ${WIDTH} ${HEIGHT}`,
  governorates: shapes,
};
writeFileSync(new URL('./map-shapes.json', import.meta.url), JSON.stringify(out, null, 1) + '\n');
console.log(`map-shapes.json: ${Object.keys(shapes).length} governorates, viewBox ${out.viewBox}, ${JSON.stringify(out).length} bytes`);
