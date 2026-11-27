// Fails when the game data was changed but `npm run export:vr` was not run, so the VR version
// can never silently fall behind the regular game.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { existsSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import { VR_SHARED_DIR, buildVrData } from '../scripts/vr-data.ts';

const files = buildVrData();

test('VR shared data is up to date (run `npm run export:vr` if this fails)', () => {
  const stale: string[] = [];
  for (const [rel, text] of Object.entries(files)) {
    const path = join(VR_SHARED_DIR, rel);
    if (!existsSync(path) || readFileSync(path, 'utf8').replace(/\r\n/g, '\n') !== text) stale.push(rel);
  }
  assert.deepEqual(stale, [], `out of date: ${stale.join(', ')}`);
});

test('VR export has every language, map, skin and ability', () => {
  assert.equal(Object.keys(files).filter((f) => f.startsWith('strings/')).length, 16);
  const maps = JSON.parse(files['maps.json']).maps;
  assert.equal(maps.length, 28);
  for (const m of maps) assert.equal(m.rows.length, m.height, m.id);
  assert.equal(JSON.parse(files['skins.json']).skins.length, 48);
  assert.equal(JSON.parse(files['abilities.json']).abilities.length, 19);
  assert.equal(JSON.parse(files['upgrades.json']).upgrades.length, 11);
  assert.equal(JSON.parse(files['filters.json']).filters.length, 16);
  assert.equal(JSON.parse(files['tournaments.json']).kinds.length, 3);
});
