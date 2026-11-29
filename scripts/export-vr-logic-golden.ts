// Records what the regular game's logic answers, so the VR (C#) port can be checked against it:
//   node --experimental-strip-types scripts/export-vr-logic-golden.ts
// Writes translate.json (replayed by TranslatorTests) and shop.json (replayed by ShopTests) into
// Zombietag-VR/Assets/Tests/Golden/.
import { mkdirSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { LANGUAGES } from '../src/i18n/languages.ts';
import { ROWS } from '../src/i18n/strings.ts';
import { translate } from '../src/i18n/translate.ts';
import { OUTFITS, UPGRADES, ZOMBIE_FILTERS } from '../src/data/catalog.ts';
import { BUILT_IN_SKINS } from '../src/data/skins.ts';
import { ABILITIES } from '../src/engine/abilities.ts';
import { ACHIEVEMENTS, createDefaultProfile, formatSeconds } from '../src/logic/progression.ts';
import { buyAbility, buyFilter, buyOutfit, buySkin, buySkinWithMedals, buyUpgrade, convertMedals, toggleLoadout } from '../src/logic/shop.ts';
import type { ShopResult } from '../src/logic/shop.ts';
import type { AbilityId, Profile } from '../src/types.ts';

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

// The shop: every action on every item, tried on a few accounts that are poor, rich, high or low level.
const fresh = createDefaultProfile('', '', '', 0);
const everyAbility = Object.keys(ABILITIES) as AbilityId[];
const profiles: Profile[] = [
  fresh,
  { ...fresh, coins: 1_000_000, medals: 1000, xp: 1_000_000, stats: { ...fresh.stats, wins: 30, secondsSurvived: 4000, tasksCompleted: 12 } },
  { ...fresh, coins: 100_000, medals: 0, xp: 0 },
  { ...fresh, coins: 0, medals: 5, xp: 1500 },
  {
    ...fresh,
    coins: 100_000,
    medals: 200,
    xp: 100_000,
    ownedSkins: BUILT_IN_SKINS.map((s) => s.id),
    ownedOutfits: OUTFITS.map((o) => o.id),
    ownedFilters: ZOMBIE_FILTERS.map((f) => f.id),
    ownedAbilities: everyAbility,
    upgrades: Object.fromEntries(UPGRADES.map((u) => [u.id, u.maxLevel])) as Profile['upgrades'],
  },
  { ...fresh, ownedAbilities: everyAbility, loadout: { survivor: [fresh.loadout.survivor[0]], zombie: [] }, upgrades: { ...fresh.upgrades, speed: 2 }, coins: 400, xp: 700 },
];

type Case = { profile: number; action: string; args: unknown[]; error?: string; changed?: Partial<Profile> };
const shopCases: Case[] = [];
function record(profile: number, action: string, args: unknown[], result: ShopResult) {
  if (!result.ok) {
    shopCases.push({ profile, action, args, error: result.error });
    return;
  }
  const before = profiles[profile] as unknown as Record<string, unknown>;
  const changed = Object.fromEntries(Object.entries(result.profile).filter(([k, v]) => JSON.stringify(v) !== JSON.stringify(before[k])));
  shopCases.push({ profile, action, args, changed });
}

profiles.forEach((p, i) => {
  // Every fourth skin and outfit, plus the ones with their own rules, keeps the file small.
  const skinIds = [...BUILT_IN_SKINS.filter((s, n) => n % 4 === 0 || s.rarity === 'exclusive').map((s) => s.id), 'none'];
  for (const id of skinIds) record(i, 'buySkin', [id], buySkin(p, id));
  for (const id of skinIds) record(i, 'buySkinWithMedals', [id], buySkinWithMedals(p, id));
  for (const id of [...OUTFITS.filter((_, n) => n % 4 === 0).map((o) => o.id), 'none']) record(i, 'buyOutfit', [id], buyOutfit(p, id));
  for (const id of [...ZOMBIE_FILTERS.map((f) => f.id), 'none']) record(i, 'buyFilter', [id], buyFilter(p, id));
  for (const id of UPGRADES.map((u) => u.id)) record(i, 'buyUpgrade', [id], buyUpgrade(p, id));
  for (const id of everyAbility) record(i, 'buyAbility', [id], buyAbility(p, id));
  for (const n of [0, -1, 1.5, 1, 6, 5000]) record(i, 'convertMedals', [n], convertMedals(p, n));
  for (const id of everyAbility) {
    for (const role of ['survivor', 'zombie'] as const) record(i, 'toggleLoadout', [role, id], toggleLoadout(p, role, id));
  }
});

const progress = profiles.map((p) => ACHIEVEMENTS.map((a) => a.progress(p)));
const times = [0, 5, 59.9, 60, 75, 3600, 4000].map((s) => [s, formatSeconds(s)]);
writeFileSync(join(golden, 'shop.json'), `${JSON.stringify({ profiles, cases: shopCases, progress, times })}\n`);
console.log(`shop.json: ${profiles.length} profiles, ${shopCases.length} cases`);
