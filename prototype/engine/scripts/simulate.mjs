// Runs the balancing simulator: npm run simulate -- [--matches 1000] [--seed s1] [--players 4|2-6] [--styles a,b] [--levels easy,hard] [--out file.md]
// Node 22.18+ runs the engine's TypeScript files directly (type stripping).
import { readFileSync, readdirSync, writeFileSync } from 'node:fs';
import { BOT_LEVELS, buildReport, formatReport, simulate } from '../src/index.ts';

const args = Object.fromEntries(process.argv.slice(2).reduce((pairs, arg, i, all) => {
  if (arg.startsWith('--')) pairs.push([arg.slice(2), all[i + 1] && !all[i + 1].startsWith('--') ? all[i + 1] : 'true']);
  return pairs;
}, []));
const data = new URL('../../../data/', import.meta.url);
const governorates = JSON.parse(readFileSync(new URL('fantasy/governorates.json', data), 'utf8'));   // the fantasy map (#106)
const questionsDir = new URL('questions/', data);
const questions = readdirSync(questionsDir).filter((f) => f.endsWith('.json')).sort()   // sorted: the file order sets the deck
  .flatMap((f) => JSON.parse(readFileSync(new URL(f, questionsDir), 'utf8')));

const range = (text) => {
  const [lo, hi] = text.split('-').map(Number);
  return hi === undefined ? [lo] : Array.from({ length: hi - lo + 1 }, (_, i) => lo + i);
};
const matches = Number(args.matches ?? 1000);
const seed = args.seed ?? 's1';
const players = range(args.players ?? '4');
const styles = args.styles ? args.styles.split(',') : undefined;
const levels = args.levels ? args.levels.split(',') : undefined;
if (!Number.isInteger(matches) || matches < 1) throw new Error('--matches must be a whole number from 1');
if (players.some((n) => !(n >= 2 && n <= 6))) throw new Error('--players must be 2 to 6, or a range like 2-6');
if (levels?.some((l) => !BOT_LEVELS.includes(l))) throw new Error(`--levels must be a list of ${BOT_LEVELS.join(', ')}`);

const started = Date.now();
const report = buildReport(simulate({ matches, seed, governorates, questions, players, ...(styles ? { styles } : {}), ...(levels ? { levels } : {}) }));
const text = formatReport(report, `Simulation: ${matches} matches, seed ${seed}, ${players.join('/')} players`)
  + `\n_Took ${((Date.now() - started) / 1000).toFixed(1)} s._\n`;
if (args.out) writeFileSync(args.out, text);
console.log(text);
process.exitCode = report.flags.length > 0 && args.strict ? 1 : 0;
