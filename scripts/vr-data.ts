// Builds the JSON files the VR version (Zombietag-VR) loads for all game data, so numbers and texts are
// never typed into C# by hand. `scripts/export-vr-data.ts` writes them; `tests/vrExport.test.ts` checks
// that the committed files are up to date.
import * as C from '../src/engine/constants.ts';
import { AUTH_ERRORS, LOCAL_GUEST_UID } from '../src/data/authText.ts';
import { ABILITIES, DEFAULT_LOADOUT, FREE_ABILITIES, LEAP_DISTANCE, LUNGE_DISTANCE, MAX_LOADOUT } from '../src/engine/abilities.ts';
import { BOT_LEVELS, BOT_NAMES, TASK_DURATION_SEC } from '../src/engine/bots.ts';
import { ABILITY_PRICES, MEDAL_TO_COINS, OUTFITS, UPGRADES, ZOMBIE_FILTERS, upgradeMinLevel, upgradePrice } from '../src/data/catalog.ts';
import { ASCII_TO_TILE, BUILT_IN_MAPS, mapToAscii } from '../src/data/maps.ts';
import { BUILT_IN_SKINS, DEFAULT_SKIN_ID, RARITY_COLORS, SKIN_ACCESSORIES, SKIN_COLOR_PALETTE, SKIN_POWERS, STARTER_SKINS } from '../src/data/skins.ts';
import { STORIES } from '../src/data/stories.ts';
import { VR_CHARACTER } from '../src/data/vrCharacter.ts';
import { VR_ACCESSORIES, VR_EYES, VR_MESHES, VR_OUTFITS, VR_PATTERNS, VR_SKINS } from '../src/data/vrCostumes.ts';
import { VR_FLASHLIGHT } from '../src/data/vrFlashlight.ts';
import { VR_JUMP } from '../src/data/vrJump.ts';
import { CLASSIC_MINUTES, DIFFICULTIES, DOCTOR_COUNTS, RELEASE_DELAYS, ZOMBIE_COUNTS, ZOMBIE_SPEEDS } from '../src/data/lobbyOptions.ts';
import { VR_ROOMS } from '../src/data/vrRooms.ts';
import { MAX_ROOM_PLAYERS, PUBLIC_ROOM_MAX_AGE_MS, ROOM_CODE_LENGTH, ROOM_CODE_LETTERS, ROOM_ERRORS, ROOM_LIST_LIMIT } from '../src/logic/rooms.ts';
import { VR_SETTINGS } from '../src/data/vrSettings.ts';
import { VR_ROWS } from '../src/data/vrStrings.ts';
import { buildVrUi } from './vr-ui.ts';
import { DAILY_POOL, MISSIONS_PER_PERIOD, WEEKLY_POOL } from '../src/logic/missions.ts';
import { TASK_INFO } from '../src/tasks/taskInfo.ts';
import { ACHIEVEMENTS, CURE_COINS, CURE_XP, MATCH_REWARDS, MAX_LEVEL, MEDAL_VALUE, TASK_COINS, createDefaultProfile, xpToNext } from '../src/logic/progression.ts';
import { CHAMPION_POINTS, GROUP_JOIN_MS, MATCH_POINTS, SCHEDULE, PRIZE_LABELS, RIVALS, TOURNAMENT_GROUPS, getTournaments } from '../src/logic/tournaments.ts';
import { RATING_FIRST_ASK_MS, RATING_REPEAT_MS, REVIEW_MAX } from '../src/logic/rating.ts';
import { DEFAULT_SOUND_SETTINGS, VOLUME_STEPS } from '../src/logic/soundSettings.ts';
import { BOARD_METRICS, BOARD_SIZE, NAME_MAX, simulatedPlayers } from '../src/logic/leaderboard.ts';
import { LANGUAGES } from '../src/i18n/languages.ts';
import { isRtl } from '../src/i18n/direction.ts';
import { ROWS } from '../src/i18n/strings.ts';

/** Folder (relative to the repository root) the files are written to. */

export const VR_SHARED_DIR = 'zombie tag horror/Zombietag-VR/Assets/Shared';

const json = (value: unknown) => JSON.stringify(value, null, 2) + '\n';

/** One of each tournament kind, found by walking a fixed week so the output never depends on today. */
function tournamentKinds() {
  const kinds = new Map<string, unknown>();
  const start = new Date(2024, 0, 1, 0, 0, 0).getTime(); // a Monday
  for (let day = 0; day < 8; day++) {
    for (const t of getTournaments(start + day * 24 * 3600_000)) {
      const kind = t.id.split('-')[0];
      if (kinds.has(kind)) continue;
      const { id: _id, startsAt, endsAt, ...rest } = t;
      kinds.set(kind, { kind, ...rest, durationMs: endsAt - startsAt });
    }
  }
  return [...kinds.values()];
}

function achievements() {
  const empty = createDefaultProfile('x', 'x', '', 0);
  return ACHIEVEMENTS.map(({ id, title, description, badge, coins, medals, stat, progress }) => ({
    id, title, description, badge, coins, medals, stat, target: progress(empty)[1],
  }));
}

function strings(): Record<string, string> {
  const files: Record<string, string> = {};
  LANGUAGES.forEach((lang, i) => {
    const table: Record<string, string> = {};
    for (const row of ROWS) if (row[i]) table[row[0]] = row[i];
    // VR-only words never replace a translation the regular game already has.
    for (const row of VR_ROWS) if (row[i] && !(row[0] in table)) table[row[0]] = row[i];
    files[`strings/${lang.code}.json`] = json(table);
  });
  return files;
}

/** Map of file path (relative to VR_SHARED_DIR) to its exact contents. */
export function buildVrData(): Record<string, string> {
  return {
    'constants.json': json({ ...C, LEAP_DISTANCE, LUNGE_DISTANCE }),
    'abilities.json': json({
      abilities: Object.values(ABILITIES),
      free: FREE_ABILITIES,
      defaultLoadout: DEFAULT_LOADOUT,
      maxLoadout: MAX_LOADOUT,
      prices: ABILITY_PRICES,
    }),
    'tasks.json': json({ tasks: TASK_INFO }),
    'bots.json': json({ levels: BOT_LEVELS, taskDurationSec: TASK_DURATION_SEC, names: BOT_NAMES }),
    'upgrades.json': json({
      // prices[n] and minLevels[n]: what buying level n+1 costs and the player level it needs.
      upgrades: UPGRADES.map((u) => ({
        ...u,
        prices: Array.from({ length: u.maxLevel }, (_, i) => upgradePrice(u, i)),
        minLevels: Array.from({ length: u.maxLevel }, (_, i) => upgradeMinLevel(i)),
      })),
    }),
    'skins.json': json({
      skins: BUILT_IN_SKINS,
      powers: SKIN_POWERS,
      defaultSkinId: DEFAULT_SKIN_ID,
      starterSkins: STARTER_SKINS,
      rarityColors: RARITY_COLORS,
      colorPalette: SKIN_COLOR_PALETTE,
      accessories: SKIN_ACCESSORIES,
    }),
    'outfits.json': json({ outfits: OUTFITS }),
    'filters.json': json({ filters: ZOMBIE_FILTERS }),
    'maps.json': json({
      asciiToTile: ASCII_TO_TILE,
      maps: BUILT_IN_MAPS.map(({ tiles: _tiles, ...m }) => ({ ...m, rows: mapToAscii({ ...m, tiles: _tiles }) })),
    }),
    'missions.json': json({ perPeriod: MISSIONS_PER_PERIOD, daily: DAILY_POOL, weekly: WEEKLY_POOL }),
    'achievements.json': json({ achievements: achievements() }),
    'tournaments.json': json({
      groups: TOURNAMENT_GROUPS,
      groupJoinMs: GROUP_JOIN_MS,
      championPoints: CHAMPION_POINTS,
      matchPoints: MATCH_POINTS,
      schedule: SCHEDULE,
      prizeLabels: PRIZE_LABELS,
      kinds: tournamentKinds(),
      rivals: RIVALS,
    }),
    'rewards.json': json({
      maxLevel: MAX_LEVEL,
      xpToNext: Array.from({ length: MAX_LEVEL }, (_, i) => xpToNext(i + 1)),
      taskCoins: TASK_COINS,
      cureCoins: CURE_COINS,
      cureXp: CURE_XP,
      medalToCoins: MEDAL_TO_COINS,
      match: MATCH_REWARDS,
      medalValue: MEDAL_VALUE,
    }),
    'settings.json': json({
      defaultSound: DEFAULT_SOUND_SETTINGS,
      volumeSteps: VOLUME_STEPS,
      rating: { firstAskMs: RATING_FIRST_ASK_MS, repeatMs: RATING_REPEAT_MS, reviewMax: REVIEW_MAX },
      leaderboard: { size: BOARD_SIZE, metrics: BOARD_METRICS, nameMax: NAME_MAX, simulated: simulatedPlayers() },
    }),
    'languages.json': json({ languages: LANGUAGES.map((l) => ({ ...l, rtl: isRtl(l.code) })) }),
    'stories.json': json({ stories: STORIES }),
    'character.json': json(VR_CHARACTER),
    'auth.json': json({ errors: AUTH_ERRORS, localGuestUid: LOCAL_GUEST_UID }),
    'jump.json': json(VR_JUMP),
    'lobby.json': json({
      // A match against bots needs at least one bot.
      botCounts: Array.from({ length: MAX_ROOM_PLAYERS - 1 }, (_, i) => i + 1),
      difficulties: DIFFICULTIES,
      zombieCounts: ZOMBIE_COUNTS,
      releaseDelays: RELEASE_DELAYS,
      zombieSpeeds: ZOMBIE_SPEEDS,
      doctorCounts: DOCTOR_COUNTS,
      classicMinutes: CLASSIC_MINUTES,
    }),
    'rooms.json': json({
      ...VR_ROOMS,
      maxPlayers: MAX_ROOM_PLAYERS,
      publicMaxAgeMs: PUBLIC_ROOM_MAX_AGE_MS,
      listLimit: ROOM_LIST_LIMIT,
      codeLetters: ROOM_CODE_LETTERS,
      codeLength: ROOM_CODE_LENGTH,
      errors: ROOM_ERRORS,
    }),
    'flashlight.json': json(VR_FLASHLIGHT),
    'costumes.json': json({
      meshes: VR_MESHES, patterns: VR_PATTERNS, eyes: VR_EYES,
      accessories: VR_ACCESSORIES, skins: VR_SKINS, outfits: VR_OUTFITS,
    }),
    'vr.json': json(VR_SETTINGS),
    'ui.json': json(buildVrUi()),
    // A fresh account. uid, name, email, creation time and the mission period are filled in by the game.
    'profile.json': json({
      ...createDefaultProfile('', '', '', 0),
      missions: { ...createDefaultProfile('', '', '', 0).missions, dailyKey: '', weeklyKey: '' },
    }),
    ...strings(),
  };
}
