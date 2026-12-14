// Checks every file in data/questions/ against docs/data-format.md.
// Run: node data/check-questions.mjs
import { readFileSync, readdirSync } from 'node:fs';

const dir = new URL('./questions/', import.meta.url);
const THEMES = new Set(['history', 'geography', 'sport', 'cooking', 'culture', 'science']);
const PREFIX = { history: 'his', geography: 'geo', sport: 'spo', cooking: 'coo', culture: 'cul', science: 'sci' };
const ARABIC = /[؀-ۿ]/;

const errors = [];
const ids = new Set();
const questions = [];

for (const file of readdirSync(dir).filter((f) => f.endsWith('.json')).sort()) {
  let list;
  try {
    list = JSON.parse(readFileSync(new URL(file, dir), 'utf8'));
  } catch (e) {
    errors.push(`${file}: not valid JSON (${e.message})`);
    continue;
  }
  if (!Array.isArray(list)) { errors.push(`${file}: must be an array`); continue; }
  for (const q of list) questions.push([file, q]);
}

for (const [file, q] of questions) {
  const at = `${file} ${q.id ?? '(no id)'}`;
  if (!q.id || ids.has(q.id)) errors.push(`${at}: missing or duplicate id`);
  ids.add(q.id);
  if (!THEMES.has(q.theme)) errors.push(`${at}: unknown theme "${q.theme}"`);
  else if (!new RegExp(`^${PREFIX[q.theme]}-\\d{4}$`).test(q.id)) errors.push(`${at}: id should look like ${PREFIX[q.theme]}-0001`);
  if (!q.text?.ar || !q.text?.en) errors.push(`${at}: needs Arabic and English text`);
  else if (!ARABIC.test(q.text.ar)) errors.push(`${at}: text.ar has no Arabic letters`);
  if (typeof q.source !== 'string' || !/^https?:\/\//.test(q.source)) errors.push(`${at}: source must be a URL`);
  if (typeof q.answer !== 'number' || Number.isNaN(q.answer)) errors.push(`${at}: answer must be a number`);

  if (q.kind === 'choice') {
    const { ar, en } = q.options ?? {};
    if (!Array.isArray(ar) || !Array.isArray(en) || ar.length !== 4 || en.length !== 4) errors.push(`${at}: choice needs exactly 4 options in each language`);
    else {
      if (new Set(en).size !== 4 || new Set(ar).size !== 4) errors.push(`${at}: options must be different from each other`);
      if (ar.some((o) => !o) || en.some((o) => !o)) errors.push(`${at}: empty option`);
    }
    if (!Number.isInteger(q.answer) || q.answer < 0 || q.answer > 3) errors.push(`${at}: choice answer must be an index 0-3`);
    if ('margin' in q) errors.push(`${at}: margin is only for number questions`);
  } else if (q.kind === 'number') {
    if ('options' in q) errors.push(`${at}: number questions have no options`);
    if (typeof q.margin !== 'number' || q.margin < 0) errors.push(`${at}: number question needs a margin >= 0`);
  } else if (q.kind === 'true-false') {
    if ('options' in q) errors.push(`${at}: true-false questions have no options`);
    if ('margin' in q) errors.push(`${at}: margin is only for number questions`);
    if (q.answer !== 0 && q.answer !== 1) errors.push(`${at}: true-false answer must be 1 (true) or 0 (false)`);
  } else {
    errors.push(`${at}: kind must be "choice", "number" or "true-false"`);
  }
}

if (errors.length) {
  console.error(`questions: ${errors.length} problem(s)\n- ${errors.join('\n- ')}`);
  process.exit(1);
}

const count = (pred) => questions.filter(([, q]) => pred(q)).length;
const byTheme = [...THEMES].map((t) => `${t} ${count((q) => q.theme === t)}`).join(', ');
const positions = [0, 1, 2, 3].map((i) => count((q) => q.kind === 'choice' && q.answer === i)).join('/');
console.log(`questions OK: ${questions.length} (${count((q) => q.kind === 'choice')} choice, ${count((q) => q.kind === 'number')} number, ${count((q) => q.kind === 'true-false')} true-false)`);
console.log(`by theme: ${byTheme}`);
console.log(`right answer position 0/1/2/3: ${positions}`);
if (count((q) => q.kind === 'true-false')) console.log(`true-false answers true/false: ${count((q) => q.kind === 'true-false' && q.answer === 1)}/${count((q) => q.kind === 'true-false' && q.answer === 0)}`);
