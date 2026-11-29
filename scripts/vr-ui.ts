// The look of the menus for the VR version: theme colors, corner radii and the line icons the screens use.
import { readFileSync, readdirSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { colors, radius, tileColors } from '../src/theme.ts';
import { GLYPH_MAP } from '../src/components/glyphMap.ts';

const root = join(dirname(fileURLToPath(import.meta.url)), '..');
const GLYPH_FILE = 'node_modules/@expo/vector-icons/build/vendor/react-native-vector-icons/glyphmaps/MaterialCommunityIcons.json';

function sources(dir: string): string[] {
  return readdirSync(join(root, dir), { withFileTypes: true }).flatMap((e) => {
    const rel = dir + '/' + e.name;
    return e.isDirectory() ? sources(rel) : /\.tsx?$/.test(e.name) ? [rel] : [];
  });
}

/** Every icon name written anywhere in the app, with its code point in MaterialCommunityIcons.ttf. */
function icons(): Record<string, number> {
  const glyphs = JSON.parse(readFileSync(join(root, GLYPH_FILE), 'utf8')) as Record<string, number>;
  const used = new Set<string>(Object.values(GLYPH_MAP));
  for (const file of ['App.tsx', ...sources('src')]) {
    for (const [, name] of readFileSync(join(root, file), 'utf8').matchAll(/['"]([a-z0-9]+(?:-[a-z0-9]+)*)['"]/g)) used.add(name);
  }
  return Object.fromEntries([...used].filter((n) => Object.hasOwn(glyphs, n)).sort().map((n) => [n, glyphs[n]]));
}

/** The name a guest plays under, read from the sign-in service so it is written in one place only. */
function guestName(): string {
  const match = /signInGuest[\s\S]*?const name = '([^']+)'/.exec(readFileSync(join(root, 'src/services/authService.ts'), 'utf8'));
  if (!match) throw new Error('guest name not found in src/services/authService.ts');
  return match[1];
}

/** How loud the menu and match music are next to the music volume setting. */
function musicGains(): Record<string, number> {
  const block = /const MUSIC[^=]*=\s*\{([\s\S]*?)\};/.exec(readFileSync(join(root, 'src/services/sound.ts'), 'utf8'));
  const gains = Object.fromEntries([...(block?.[1] ?? '').matchAll(/(\w+):\s*\{[^}]*?(?:gain|volume):\s*([\d.]+)/g)].map((m) => [m[1], Number(m[2])]));
  if (!gains.menu || !gains.game) throw new Error('music gains not found in src/services/sound.ts');
  return gains;
}

export function buildVrUi() {
  return { colors, radius, tileColors, icons: icons(), emojiIcons: GLYPH_MAP, guestName: guestName(), musicGains: musicGains() };
}
