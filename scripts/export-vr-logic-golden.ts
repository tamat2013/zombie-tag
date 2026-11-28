// Records what the regular game's logic answers, so the VR (C#) port can be checked against it:
//   node --experimental-strip-types scripts/export-vr-logic-golden.ts
// Writes Zombietag-VR/Assets/Tests/Golden/translate.json. The EditMode test TranslatorTests replays it.
import { mkdirSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { LANGUAGES } from '../src/i18n/languages.ts';
import { ROWS } from '../src/i18n/strings.ts';
import { translate } from '../src/i18n/translate.ts';

const golden = join(dirname(fileURLToPath(import.meta.url)), '..', 'Zombietag-VR', 'Assets', 'Tests', 'Golden');

const keys = [...new Set(ROWS.map((row) => row[0]))];
const values = ['3', 'Dana', 'Hospital', '12 🪙'];
const filled = keys.map((key) => key.replace(/\{(\d)\}/g, (_, n) => values[Number(n) % values.length]));
const decorated = filled.filter((_, i) => i % 9 === 0).flatMap((text) => [`🪙 ${text}`, `${text} →`, `  ${text}… `, `⭐️${text}👨‍⚕️`]);
const other = ['', ' ', '🪙', '… →', 'Not in the table', '🧟 Not in the table 🧟', '42', 'Dana\n5', `${filled[0]}\n${filled[1]}`];
const inputs = [...filled, ...decorated, ...other];

// Hebrew answers every input; the other languages every seventh one, which keeps the file small.
const cases = LANGUAGES.map(({ code }) => {
  const step = code === 'he' ? 1 : 7;
  return { lang: code, step, expected: inputs.filter((_, i) => i % step === 0).map((text) => translate(text, code)) };
});

mkdirSync(golden, { recursive: true });
writeFileSync(join(golden, 'translate.json'), `${JSON.stringify({ inputs, cases })}\n`);
console.log(`translate.json: ${inputs.length} inputs, ${cases.length} languages`);
