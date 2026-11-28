// Writes all game data the VR version needs into Zombietag-VR/Assets/Shared/ (run: npm run export:vr).
// Files there are generated: never edit them by hand.
import { copyFileSync, mkdirSync, readdirSync, rmSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { VR_SHARED_DIR, buildVrData } from './vr-data.ts';

const root = join(dirname(fileURLToPath(import.meta.url)), '..');
const outDir = join(root, VR_SHARED_DIR);
const files = buildVrData();

// Remove JSON files that are no longer produced (keep Unity's .meta files for the ones that stay).
function prune(dir: string, rel = '') {
  let entries: string[] = [];
  try { entries = readdirSync(dir, { withFileTypes: true }).map((e) => (e.isDirectory() ? e.name + '/' : e.name)); } catch { return; }
  for (const e of entries) {
    if (e.endsWith('/')) prune(join(dir, e), rel + e);
    else if (e.endsWith('.json') && !(rel + e in files)) {
      rmSync(join(dir, e));
      rmSync(join(dir, e + '.meta'), { force: true });
    }
  }
}
prune(outDir);

for (const [rel, text] of Object.entries(files)) {
  const path = join(outDir, rel);
  mkdirSync(dirname(path), { recursive: true });
  writeFileSync(path, text);
}
// Sound effects are the regular game's files, loaded in Unity with Resources.Load("Sounds/<name>").
const soundsIn = join(root, 'assets/sounds');
const soundsOut = join(outDir, 'Resources/Sounds');
mkdirSync(soundsOut, { recursive: true });
const sounds = readdirSync(soundsIn).filter((f) => f.endsWith('.wav'));
for (const f of sounds) copyFileSync(join(soundsIn, f), join(soundsOut, f));

console.log(`Wrote ${Object.keys(files).length} files and ${sounds.length} sounds to ${VR_SHARED_DIR}`);
