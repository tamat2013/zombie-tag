// Records matches played by the regular game's engine, so the VR (C#) engine can be checked against them:
//   node --experimental-strip-types scripts/export-vr-golden.ts
// Writes Zombietag-VR/Assets/Tests/Golden/matches.json. The EditMode test GoldenMatchTests replays it.
import { mkdirSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { BUILT_IN_MAPS } from '../src/data/maps.ts';
import { UPGRADES, ZOMBIE_FILTERS } from '../src/data/catalog.ts';
import { BUILT_IN_SKINS } from '../src/data/skins.ts';
import { ABILITIES } from '../src/engine/abilities.ts';
import { GameEngine, assignRoles, knockoutRoles } from '../src/engine/GameEngine.ts';
import type { RosterEntry } from '../src/engine/entities.ts';

const START = 1_000_000;
const STEP_MS = 50;
const SAMPLE_EVERY = 40;

function lcg(seed: number) {
  let a = seed;
  return () => {
    a = (a * 48271) % 2147483647;
    return a / 2147483647;
  };
}

const abilityIds = (role: string) => Object.values(ABILITIES).filter((a) => a.role === role).map((a) => a.id);

function record(index: number, mapId: string, mode: string, players: number, difficulty: string, seconds: number) {
  const map = BUILT_IN_MAPS.find((m) => m.id === mapId)!;
  const seed = 1000 + index * 7919;
  const rand = lcg(seed);
  const pick = <T,>(list: readonly T[]) => list[Math.floor(rand() * list.length)];
  const some = <T,>(list: T[], n: number) => {
    const pool = [...list];
    return Array.from({ length: n }, () => pool.splice(Math.floor(rand() * pool.length), 1)[0]);
  };
  const ids = Array.from({ length: players }, (_, i) => `bot-${i}`);
  // An obstacle run is one local player steered by scripted inputs; everything else is bots only.
  const obstacle = mode === 'obstacle';
  const roles = obstacle ? { 'bot-0': 'survivor' as const } : mode === 'tournament' ? knockoutRoles(ids, lcg(seed + 1)) : assignRoles(ids, lcg(seed + 1));
  const specs = ids.map((id) => ({
    id,
    role: roles[id],
    skinId: pick(BUILT_IN_SKINS).id,
    upgrades: Object.fromEntries(UPGRADES.map((u) => [u.id, Math.floor(rand() * 3)])),
    filter: rand() < 0.5 ? pick(ZOMBIE_FILTERS).id : null,
    survivorLoadout: some(abilityIds('survivor'), 3),
    zombieLoadout: some(abilityIds('zombie'), 3),
  }));
  const roster: RosterEntry[] = specs.map((s) => ({
    id: s.id,
    name: s.id,
    isBot: !obstacle,
    role: s.role,
    skin: BUILT_IN_SKINS.find((k) => k.id === s.skinId)!,
    upgrades: s.upgrades,
    filter: s.filter,
    loadout: { survivor: s.survivorLoadout, zombie: s.zombieLoadout },
  }));
  const rules = index % 4 === 3 ? { zombieSpeed: 1.15, fastAbilities: true, doctors: 3, releaseDelaySec: 2 } : undefined;
  const engine = new GameEngine({
    map,
    mode: mode as never,
    roster,
    localId: obstacle ? 'bot-0' : 'nobody',
    isAuthority: true,
    startTime: START,
    difficulty: difficulty as never,
    seed,
    rules,
  });
  const frames: unknown[] = [];
  const events: unknown[] = [];
  const inputs: number[][] = [];
  let input = [1, 0];
  const steps = Math.round((seconds * 1000) / STEP_MS);
  for (let i = 1; i <= steps && !engine.ended; i++) {
    if (obstacle) {
      if (i % 12 === 1) input = pick([[1, 0], [1, 0], [0, 1], [0, -1], [-1, 0], [0.7, 0.7], [0.7, -0.7]]);
      inputs.push(input);
    }
    engine.update(START + i * STEP_MS, { x: input[0], y: input[1] });
    for (const e of engine.drainEvents() as unknown as Record<string, unknown>[]) {
      events.push({ i, type: e.type, playerId: e.playerId ?? e.victimId ?? null, byId: e.byId ?? null, ability: e.ability ?? null, winner: e.winner ?? null });
    }
    if (i % SAMPLE_EVERY === 0 || engine.ended) {
      frames.push({
        i,
        timeLeft: Number.isFinite(engine.timeLeftMs) ? engine.timeLeftMs : -1,
        players: engine.players.map((p) => ({
          x: p.x, y: p.y, role: p.role, doctor: p.doctor, tasks: p.completedStations.length, stone: p.stoneUsed,
        })),
      });
    }
  }
  // The result screen's numbers, as every player would get them.
  const results = (obstacle ? ['bot-0'] : ids).map((id) => {
    engine.localId = id;
    return { id, ...engine.result(mode === 'tournament' ? 'night-20260101' : undefined) };
  });
  return { name: `${mapId}-${mode}-${difficulty}`, mapId, mode, difficulty, seed, rules: rules ?? null, specs, inputs, steps, events, frames, results };
}

const arenas = BUILT_IN_MAPS.filter((m) => m.kind !== 'obstacle');
const courses = BUILT_IN_MAPS.filter((m) => m.kind === 'obstacle');
const modes = ['classic', 'classic', 'training', 'tournament'];
const levels = ['normal', 'hard', 'easy', 'dummy', 'hard', 'normal'];
const matches = [
  ...arenas.map((m, i) => record(i, m.id, modes[i % modes.length], 6 + (i % 5), levels[i % levels.length], 150)),
  ...courses.slice(0, 4).map((m, i) => record(arenas.length + i, m.id, 'obstacle', 1, 'normal', 40)),
];

const root = join(dirname(fileURLToPath(import.meta.url)), '..');
const dir = join(root, 'zombie tag horror/Zombietag-VR/Assets/Tests/Golden');
mkdirSync(dir, { recursive: true });
writeFileSync(join(dir, 'matches.json'), JSON.stringify({ start: START, stepMs: STEP_MS, matches }) + '\n');

const count: Record<string, number> = {};
for (const m of matches) for (const e of m.events as { type: string }[]) count[e.type] = (count[e.type] ?? 0) + 1;
console.log(`Wrote ${matches.length} matches`, count);
