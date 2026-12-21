// Records what the regular game's logic answers, so the VR (C#) port can be checked against it:
//   node --experimental-strip-types scripts/export-vr-logic-golden.ts
// Writes translate.json (replayed by TranslatorTests), shop.json (replayed by ShopTests) and progression.json (replayed
// by ProgressionTests) into Zombietag-VR/Assets/Tests/Golden/. Dates are worked out in UTC.
import { mkdirSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { LANGUAGES } from '../src/i18n/languages.ts';
import { ROWS } from '../src/i18n/strings.ts';
import { translate } from '../src/i18n/translate.ts';
import { OUTFITS, UPGRADES, ZOMBIE_FILTERS } from '../src/data/catalog.ts';
import { BUILT_IN_SKINS } from '../src/data/skins.ts';
import { BUILT_IN_MAPS } from '../src/data/maps.ts';
import { ABILITIES } from '../src/engine/abilities.ts';
import { ACHIEVEMENTS, applyMatchResult, createDefaultProfile, formatSeconds } from '../src/logic/progression.ts';
import { claimMission, claimableCount, currentMissions, dayKey, ensureMissions, nextDailyReset, nextWeeklyReset, weekKey } from '../src/logic/missions.ts';
import { getTournaments, nextGroup, openGroup, registerForTournament, simulatedRivals } from '../src/logic/tournaments.ts';
import { buyAbility, buyFilter, buyOutfit, buySkin, buySkinWithMedals, buyUpgrade, convertMedals, toggleLoadout } from '../src/logic/shop.ts';
import type { ShopResult } from '../src/logic/shop.ts';
import type { AbilityId, MatchResult, Profile } from '../src/types.ts';

process.env.TZ = 'UTC';

const golden = join(dirname(fileURLToPath(import.meta.url)), '..', 'zombie tag horror', 'Zombietag-VR', 'Assets', 'Tests', 'Golden');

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

// Progression: what a match pays and changes, and the missions and tournaments of a few moments.
const diff = (before: Profile, after: Profile) =>
  Object.fromEntries(Object.entries(after).filter(([k, v]) => JSON.stringify(v) !== JSON.stringify((before as unknown as Record<string, unknown>)[k])));

// Fridays, Saturdays, Sundays, month and year ends, around the hours the tournaments start.
const moments = [
  Date.UTC(2026, 10, 27, 20, 30), Date.UTC(2026, 10, 27, 0, 0, 20), Date.UTC(2026, 10, 28, 17, 59, 59), Date.UTC(2026, 10, 29, 12, 5),
  Date.UTC(2026, 11, 31, 23, 59, 59), Date.UTC(2027, 0, 1, 18, 0), Date.UTC(2027, 2, 3, 9, 0, 30), Date.UTC(2027, 5, 17, 21, 59),
];
const schedule = moments.map((now) => {
  const list = getTournaments(now);
  return {
    now,
    day: dayKey(now),
    week: weekKey(now),
    nextDay: nextDailyReset(now),
    nextWeek: nextWeeklyReset(now),
    daily: currentMissions(now).daily.map((m) => m.id),
    weekly: currentMissions(now).weekly.map((m) => m.id),
    tournaments: list.map(({ id, startsAt, endsAt }) => ({
      id, startsAt, endsAt,
      open: openGroup(list.find((t) => t.id === id)!, now)?.index ?? null,
      next: nextGroup(list.find((t) => t.id === id)!, now)?.index ?? null,
      rivals: simulatedRivals(list.find((t) => t.id === id)!, now).map((r) => r.points),
    })),
  };
});

const now = moments[0];
const live = getTournaments(now).find((t) => t.id.startsWith('night') && now >= t.startsAt && now <= t.endsAt)!;
const base: MatchResult = {
  mode: 'classic', mapId: 'hospital', won: false, winner: 'zombie', finalRole: 'survivor', startRole: 'survivor', tasks: 0,
  tasksByType: {}, infections: 0, cures: 0, secondsSurvived: 0, abilitiesUsed: 0, durationSec: 100,
};
const course = BUILT_IN_MAPS.find((m) => m.kind === 'obstacle')!;
const [gold, silver, bronze] = course.medalTimes!;
const run: MatchResult = { ...base, mode: 'obstacle', mapId: course.id, won: true, winner: 'finish' };
const round: MatchResult = { ...base, mode: 'tournament', tournamentId: live.id, roundSize: 8, advancing: 4, winner: 'survivor', won: true, tasks: 2, secondsSurvived: 95 };
const results: MatchResult[] = [
  base,
  { ...base, won: true, winner: 'survivor', tasks: 5, tasksByType: { wires: 2, machine: 1, trash: 1, temperature: 1 }, cures: 2, secondsSurvived: 700, abilitiesUsed: 4 },
  { ...base, won: true, finalRole: 'zombie', infections: 3, secondsSurvived: 45, tasks: 1, tasksByType: { download: 1 } },
  { ...base, won: true, finalRole: 'zombie', startRole: 'zombie', infections: 7 },
  { ...base, mode: 'training', won: true, winner: 'survivor', tasks: 3, tasksByType: { wires: 3 }, secondsSurvived: 151 },
  { ...base, mode: 'training', won: true, finalRole: 'zombie', infections: 1, secondsSurvived: 33 },
  { ...run, won: false, winner: 'none' },
  { ...run, obstacleTimeMs: gold * 1000 },
  { ...run, obstacleTimeMs: silver * 1000 - 0.5 },
  { ...run, obstacleTimeMs: bronze * 1000 },
  { ...run, obstacleTimeMs: bronze * 1000 + 1 },
  round,
  { ...round, advancing: 1, roundSize: 2 },
  { ...round, won: false, winner: 'zombie', roundSize: 8 },
  { ...round, won: false, winner: 'zombie', roundSize: 4 },
  { ...round, won: false, winner: 'zombie', roundSize: 2 },
  { ...round, tournamentId: 'night-20000101', advancing: 1 },
];
const start = ensureMissions(createDefaultProfile('u', 'Dana', '', now), now);
const accounts: Profile[] = [
  start,
  registerForTournament(start, live),
  {
    ...registerForTournament(start, live),
    xp: 12_000,
    ownedSkins: [...start.ownedSkins, 'champion'],
    bestObstacleTimes: { [course.id]: (silver + 1) * 1000 },
    obstacleMedals: { [course.id]: 'bronze' },
    stats: { ...start.stats, matchesPlayed: 40, wins: 24, tasksCompleted: 99, infections: 99, survivorWins: 9, tournamentMatches: 4, abilitiesUsed: 49, secondsSurvived: 3590 },
  },
];
const applied = accounts.flatMap((p, account) =>
  results.map((result, index) => {
    const a = applyMatchResult(p, result, now);
    return {
      account, result: index, changed: diff(p, a.profile), rewards: a.rewards, levelBefore: a.levelBefore,
      levelAfter: a.levelAfter, achievements: a.newAchievements.map((x) => x.id), points: a.tournamentPointsGained,
    };
  }),
);

// Missions: a new day and a new week, then everything done and claimed once.
const later = [now, now + 24 * 3600_000, now + 7 * 24 * 3600_000];
const played: Profile = { ...accounts[2], stats: Object.fromEntries(Object.entries(accounts[2].stats).map(([k, v]) => [k, v + 100])) as unknown as Profile['stats'] };
const missions = later.map((at) => {
  const renewed = ensureMissions(played, at);
  const current = currentMissions(at);
  const done: Profile = { ...renewed, stats: Object.fromEntries(Object.entries(renewed.stats).map(([k, v]) => [k, v + 1000])) as unknown as Profile['stats'] };
  const claimed = claimMission(done, current.daily[0], 'daily')!;
  return { now: at, renewed: diff(played, renewed), claimable: claimableCount(done, at), claimed: diff(done, claimed), after: claimableCount(claimed, at) };
});

writeFileSync(join(golden, 'progression.json'), `${JSON.stringify({ schedule, now, tournament: live.id, results, accounts, applied, played, missions })}\n`);
console.log(`progression.json: ${applied.length} applied results, ${schedule.length} moments`);
