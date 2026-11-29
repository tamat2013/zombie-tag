// What every skin and outfit looks like on the 3D characters of the VR version (the phone / PC game draws them flat and
// does not import this file). It reaches Unity through `npm run export:vr`. Only the look is here: ids, prices and
// powers stay in skins.ts and catalog.ts. Each mesh is built in Zombietag-VR/Tools/costume_pieces.py.

/** One mesh worn by a character, with its colors. */
export interface VrPiece {
  mesh: string;
  /** Cloth colors; the skin's accent and body colors when left out. */
  a?: string;
  b?: string;
  /** Color of its metal parts, and of its glowing parts. */
  m?: string;
  g?: string;
}

export interface VrCostume {
  /** Clothes over the shirt; when left out the player's own choice from the character editor stays. */
  top?: 'none' | 'coat' | 'hoodie' | 'vest';
  topColor?: string;
  shirt?: string;
  accent?: string;
  pants?: string;
  /** Skin color of the living character, and glowing eyes. */
  skin?: string;
  eyes?: string;
  pieces: VrPiece[];
}

export interface VrMesh {
  /** An outfit takes the place of the skin's pieces in the same slot. */
  slot: 'head' | 'face' | 'neck' | 'chest' | 'body' | 'pads' | 'back' | 'shoulder' | 'above' | 'hip' | 'pattern' | 'eyes';
  /** What the hair does under it: cut short, or hidden. */
  hair?: 'short' | 'none';
  /** Covers the mouth: no beard or mustache. */
  bare?: boolean;
  /** Covers the eyes: no glasses. */
  noGlasses?: boolean;
}

const head: VrMesh = { slot: 'head', hair: 'short' };
const closed: VrMesh = { slot: 'head', hair: 'none', bare: true, noGlasses: true };
const onHair: VrMesh = { slot: 'head' };
const eyewear: VrMesh = { slot: 'face', noGlasses: true };
const muzzle: VrMesh = { slot: 'face', bare: true };
const neck: VrMesh = { slot: 'neck' };
const chest: VrMesh = { slot: 'chest' };
const body: VrMesh = { slot: 'body' };
const back: VrMesh = { slot: 'back' };
const shoulder: VrMesh = { slot: 'shoulder' };
const above: VrMesh = { slot: 'above' };
const hip: VrMesh = { slot: 'hip' };
const pattern: VrMesh = { slot: 'pattern' };
const eyes: VrMesh = { slot: 'eyes' };

export const VR_MESHES: Record<string, VrMesh> = {
  // Head
  TopHat: head, Cap: head, Crown: head, GradCap: head, SunHat: head, Cowboy: head, ChefHat: head, WizardHat: head,
  Tricorn: head, NurseCap: head, Mushroom: head, Frog: head, Octopus: head, GhostHat: head,
  Helmet: { slot: 'head', hair: 'none' }, FireHelmet: { slot: 'head', hair: 'none' }, Hood: { slot: 'head', hair: 'none' },
  BananaHat: { slot: 'head', hair: 'none' }, Brain: { slot: 'head', hair: 'none' },
  NinjaHood: closed, RobotHead: closed, PumpkinHead: closed, SpaceHelmet: { slot: 'head', hair: 'none' },
  Headphones: onHair, Horns: onHair, WolfEars: onHair, Grapes: onHair, Flames: onHair, Feather: onHair, Flower: onHair,
  StarClip: onHair, HeadBow: onHair, Bone: onHair, Skull: onHair, Unicorn: onHair, Clover: onHair, Antennae: onHair,
  Rainbow: onHair, Cloud: onHair, Leaf: onHair, Icicles: onHair, Headband: onHair, Cactus: onHair,
  // Face
  Shades: eyewear, Goggles: eyewear, EyePatch: eyewear, HalfMask: eyewear, Visor: eyewear, Monocle: eyewear,
  Snorkel: { slot: 'face', noGlasses: true, bare: true },
  Snout: muzzle, SurgicalMask: muzzle, PlagueBeak: { slot: 'face', bare: true, noGlasses: true }, Fangs: { slot: 'face' },
  // Neck and chest
  Scarf: neck, BowTie: neck, Stethoscope: neck, Necklace: neck, HighCollar: neck,
  Medal: chest, Badge: chest, Radiation: chest, Biohazard: chest, Target: chest, Bolt: chest, Diamond: chest,
  Cross: chest, Apron: chest, ChestPlate: chest, Reflective: chest, Core: chest, Cracks: chest,
  Bandages: body,
  ShoulderPads: { slot: 'pads' },
  // Back
  Cape: back, Wings: back, Backpack: back, AirTank: back, Guitar: back, Axe: back, Swords: back, Jetpack: back,
  Trident: back, Scythe: back, Tail: back, Spikes: back, Tentacles: back, Extinguisher: back, Shield: back,
  // Companions
  Bat: shoulder, Spider: shoulder, Trex: shoulder, Moai: shoulder, CactusPot: shoulder, Pizza: shoulder,
  Donut: shoulder, Trophy: shoulder,
  Planet: above, Moon: above, Ufo: above, Comet: above,
  // Hips
  Wrench: hip, Torch: hip, Magnet: hip, Wand: hip, Magnifier: hip, Syringe: hip, Potion: hip, Spyglass: hip, Belt: hip,
  // Patterns on the shirt, and the shape of the eyes
  Stripes: pattern, Spots: pattern, Ring: pattern, Split: pattern, BrowsAngry: eyes, Lids: eyes,
};

const p = (mesh: string, colors: Omit<VrPiece, 'mesh'> = {}): VrPiece => ({ mesh, ...colors });

/** Meshes for a skin's pattern and eyes, on built-in and own skins alike. */
export const VR_PATTERNS: Record<string, string> = { stripes: 'Stripes', spots: 'Spots', ring: 'Ring', split: 'Split' };
export const VR_EYES: Record<string, string> = { angry: 'BrowsAngry', sleepy: 'Lids', cyclops: 'Monocle' };

/** The accessories of the skin designer, and the plain colored skins. */
export const VR_ACCESSORIES: Record<string, VrPiece[]> = {
  '🎩': [p('TopHat', { a: '#17151c', b: '#8e1b2b' })],
  '🧢': [p('Cap')],
  '👑': [p('Crown', { m: '#e8b923', g: '#e63946' })],
  '🪖': [p('Helmet', { a: '#4b5a32', b: '#2c3320' })],
  '🎧': [p('Headphones', { a: '#1c1c22', b: '#e8475f' })],
  '🕶️': [p('Shades')],
  '🌸': [p('Flower', { a: '#ff8fc7', b: '#ffd23f' })],
  '⭐': [p('StarClip', { m: '#ffcf33' })],
  '🔥': [p('Flames', { g: '#ff7a14' })],
  '🦴': [p('Bone', { a: '#e8e0c8' })],
  '🎀': [p('HeadBow', { a: '#ff4f9a' })],
  '🪶': [p('Feather', { a: '#2fb5c9', b: '#f4f1e6' })],
  '💀': [p('Skull', { a: '#e6dfc9' })],
};

export const VR_SKINS: Record<string, VrCostume> = {
  rookie: { pieces: [] },
  camper: { pieces: [] },
  mint: { pieces: [] },
  cherry: { pieces: [] },
  ninja: { top: 'hoodie', topColor: '#1d1f2e', pants: '#171926', pieces: [p('NinjaHood', { a: '#1d1f2e', b: '#ef233c' }), p('Swords', { a: '#1b1b20', b: '#ef233c', m: '#c9ced6' }), p('Belt', { a: '#ef233c', b: '#1d1f2e' })] },
  doc: { top: 'coat', topColor: '#f4f6f8', pieces: [p('Stethoscope', { a: '#23272f', m: '#c3c9d1' }), p('SurgicalMask', { a: '#8fd0d8' }), p('Bandages', { a: '#e9e2cf' })] },
  tank: { top: 'vest', topColor: '#3c4a24', pants: '#4a4f33', pieces: [p('Helmet', { a: '#556b2f', b: '#2f3b1a' }), p('ShoulderPads', { a: '#46552a', m: '#7b8264' }), p('ChestPlate', { a: '#4d5c2c', m: '#8a9070' })] },
  ghost: { top: 'hoodie', topColor: '#d7e3fc', pants: '#c3d2f0', skin: '#dfe8f7', eyes: '#9fc4ff', pieces: [p('Hood', { a: '#d7e3fc', b: '#8ea8d8' }), p('Cape', { a: '#d7e3fc', b: '#8ea8d8' })] },
  scout: { top: 'vest', topColor: '#7a6212', pants: '#4d4226', pieces: [p('SunHat', { a: '#c9a227', b: '#6b5208' }), p('Spyglass', { a: '#4a3418', m: '#c9a227' }), p('Backpack', { a: '#6b5208', b: '#c9a227' })] },
  alpha: { top: 'none', pants: '#3a2d22', skin: '#7f9a52', eyes: '#ff5a14', pieces: [p('Necklace', { a: '#e8e0c8' }), p('Bone', { a: '#e8e0c8' }), p('Spikes', { a: '#d9d0b4' }), p('Fangs')] },
  hunter: { top: 'coat', topColor: '#2c1247', pants: '#1d0b2e', pieces: [p('Hood', { a: '#2c1247', b: '#5b2a86' }), p('Monocle', { m: '#6d6f7a', g: '#d14bff' }), p('Swords', { a: '#1d0b2e', b: '#5b2a86', m: '#b9bfd0' }), p('Belt', { a: '#3a2416', b: '#5b2a86' })] },
  pumpkin: { pants: '#3d2a10', pieces: [p('PumpkinHead', { a: '#f77f00', b: '#2f7d32', g: '#ffd23f' })] },
  ice: { top: 'vest', topColor: '#5fb3dc', skin: '#b9dcef', eyes: '#7fe4ff', pieces: [p('Icicles', { a: '#cdf2ff', g: '#7fe4ff' }), p('ShoulderPads', { a: '#a8e6ff', m: '#e6fbff' }), p('Scarf', { a: '#1d6fa3', b: '#e6fbff' })] },
  pirate: { top: 'coat', topColor: '#5e1c1c', pants: '#111827', pieces: [p('Tricorn', { a: '#15151c', b: '#e8e0c8', m: '#d4a017' }), p('EyePatch'), p('Swords', { a: '#3a2416', b: '#111827', m: '#c9ced6' }), p('Belt', { a: '#111827', b: '#8d5524', m: '#d4a017' })] },
  rainbow: { pants: '#6366f1', pieces: [p('Rainbow'), p('Scarf', { a: '#ffd23f', b: '#38bdf8' })] },
  robot: { top: 'none', pants: '#5b616b', skin: '#a9b0bb', pieces: [p('RobotHead', { a: '#9ca3af', b: '#4b5563', m: '#aab3c0', g: '#00d4ff' }), p('ChestPlate', { a: '#6b7280', m: '#c3cad4' }), p('Core', { m: '#7d858f', g: '#00d4ff' }), p('ShoulderPads', { a: '#6b7280', m: '#c3cad4' })] },
  astronaut: { top: 'none', shirt: '#e5e7eb', pants: '#d5d8de', pieces: [p('SpaceHelmet', { a: '#e5e7eb', b: '#1e3a8a', m: '#c9ced6' }), p('AirTank', { a: '#e5e7eb', b: '#1e3a8a', m: '#c9ced6' }), p('Badge', { a: '#1e3a8a', m: '#d4a017' }), p('Belt', { a: '#1e3a8a', b: '#e5e7eb' })] },
  lava: { top: 'none', shirt: '#5a1410', pants: '#2a1210', eyes: '#ff9a1f', pieces: [p('Cracks', { g: '#ff6a00' }), p('ShoulderPads', { a: '#33201c', m: '#4a342d' }), p('Flames', { g: '#ff6a00' })] },
  dragon: { top: 'none', pants: '#064e3b', eyes: '#ffd23f', pieces: [p('Horns', { a: '#e8d9a0' }), p('Wings', { a: '#0e8f82', b: '#064e3b' }), p('Tail', { a: '#14b8a6', b: '#064e3b' }), p('Spikes', { a: '#e8d9a0' })] },
  banana: { pants: '#7a5c00', pieces: [p('BananaHat', { a: '#ffe14d', b: '#7a5c00' })] },
  grape: { pants: '#2e0f52', pieces: [p('Grapes', { a: '#7b3fbf', b: '#3f8f3a' })] },
  sky: { pants: '#25507a', pieces: [p('Cloud', { a: '#ffffff', b: '#cfe8ff' })] },
  coal: { pants: '#1f1f1f', eyes: '#ff7b00', pieces: [p('Cracks', { g: '#ff7b00' })] },
  peach: { pants: '#a34a1c', pieces: [p('Leaf', { a: '#58a942', b: '#7a4a21' })] },
  cactus: { pants: '#1b5e20', pieces: [p('Cactus', { a: '#4caf50', b: '#ff6fa8' }), p('Spikes', { a: '#f2efd0' })] },
  chef: { top: 'coat', topColor: '#fafafa', pants: '#3b3f46', pieces: [p('ChefHat', { a: '#fafafa', b: '#d32f2f' }), p('Apron', { a: '#d32f2f', b: '#fafafa' }), p('Scarf', { a: '#d32f2f', b: '#fafafa' })] },
  firefighter: { top: 'coat', topColor: '#8f1d1d', pants: '#2b2b2f', pieces: [p('FireHelmet', { a: '#d62828', b: '#fcbf49', m: '#d4a017' }), p('Reflective', { a: '#fcbf49', m: '#d9dde3' }), p('Extinguisher', { a: '#d62828', b: '#15151a', m: '#c9ced6' })] },
  mechanic: { top: 'none', pants: '#3d5a80', pieces: [p('Cap', { a: '#ee6c4d', b: '#3d5a80' }), p('Apron', { a: '#3d5a80', b: '#ee6c4d' }), p('Wrench', { m: '#aeb4bd' }), p('Belt', { a: '#5a3a1e', b: '#ee6c4d' })] },
  detective: { top: 'coat', topColor: '#8a6a4c', pants: '#3b2a1a', pieces: [p('Cowboy', { a: '#5c4430', b: '#2a1d12' }), p('Monocle', { m: '#c9a227', g: '#fff1c2' }), p('Magnifier', { a: '#3b2a1a', m: '#c9a227' })] },
  runner: { top: 'none', pants: '#00453b', pieces: [p('Headband', { a: '#ffffff', b: '#ff5a36' }), p('Badge', { a: '#ffffff', m: '#c9ced6' }), p('Belt', { a: '#00453b', b: '#ffffff' })] },
  nurse: { top: 'none', pants: '#f4d3dc', pieces: [p('NurseCap', { a: '#ffffff', b: '#c9184a' }), p('Apron', { a: '#ffffff', b: '#c9184a' }), p('Syringe', { a: '#9fe3ff', b: '#c9184a', m: '#c9ced6' })] },
  werewolf: { top: 'none', pants: '#2c2420', skin: '#7a5a48', eyes: '#ffb000', pieces: [p('WolfEars', { a: '#4e342e', b: '#c98f7a' }), p('Snout', { a: '#6d4c41', b: '#1b120f' }), p('ShoulderPads', { a: '#4e342e', m: '#6d4c41' }), p('Tail', { a: '#5a3f36', b: '#2c1f1a' })] },
  vampire: { top: 'coat', topColor: '#16060a', pants: '#100507', skin: '#d9cfd0', eyes: '#ff1f2d', pieces: [p('HighCollar', { a: '#16060a', b: '#b3111f' }), p('Cape', { a: '#16060a', b: '#b3111f' }), p('Fangs'), p('Medal', { a: '#b3111f', m: '#d4a017' })] },
  mummy: { top: 'none', pants: '#cdbf9f', skin: '#b9a98a', eyes: '#8affc1', pieces: [p('Bandages', { a: '#e9dcc0' }), p('Monocle', { m: '#8a7a55', g: '#8affc1' })] },
  wizard: { top: 'coat', topColor: '#3a0ca3', pants: '#24086b', pieces: [p('WizardHat', { a: '#3a0ca3', b: '#f9c74f', m: '#f9c74f' }), p('Cape', { a: '#2a0a7a', b: '#f9c74f' }), p('Wand', { a: '#3a2416', g: '#ffe27a' })] },
  shadow: { top: 'hoodie', topColor: '#101012', shirt: '#141414', pants: '#0c0c0e', skin: '#2a2a2e', eyes: '#d9d9ff', pieces: [p('Hood', { a: '#101012', b: '#2c2c33' }), p('Cape', { a: '#101012', b: '#34343c' })] },
  cyborg: { top: 'vest', topColor: '#343a40', pants: '#343a40', pieces: [p('Visor', { m: '#aeb5bf', g: '#ff006e' }), p('ShoulderPads', { a: '#495057', m: '#adb5bd' }), p('Core', { m: '#8d949c', g: '#ff006e' }), p('Antennae', { a: '#6c757d', g: '#ff006e' })] },
  reaper: { top: 'coat', topColor: '#12121f', pants: '#0d0d17', skin: '#b9b4a6', eyes: '#e8f1ff', pieces: [p('Hood', { a: '#12121f', b: '#26263a' }), p('Cape', { a: '#12121f', b: '#26263a' }), p('Scythe', { a: '#3a2a1c', m: '#c0c0c0' })] },
  phoenix: { top: 'none', pants: '#8a2b00', eyes: '#ffbd00', pieces: [p('Wings', { a: '#ff5400', b: '#ffbd00' }), p('Flames', { g: '#ff9a00' }), p('Core', { m: '#d4a017', g: '#ffbd00' })] },
  kraken: { top: 'none', pants: '#08415c', eyes: '#d6ff4a', pieces: [p('Octopus', { a: '#0f8a68', b: '#08415c', g: '#d6ff4a' }), p('Tentacles', { a: '#0b6e4f', b: '#7fd4b5' }), p('Monocle', { m: '#35606f', g: '#d6ff4a' })] },
  champion: { top: 'vest', topColor: '#b8860b', pants: '#4a3708', pieces: [p('Crown', { m: '#ffd166', g: '#4cc9f0' }), p('Cape', { a: '#8e1b2b', b: '#ffd166' }), p('Medal', { a: '#1d4ed8', m: '#ffd166' }), p('ShoulderPads', { a: '#b8860b', m: '#ffd166' })] },
  medalist: { top: 'none', pants: '#92400e', pieces: [p('Medal', { a: '#d62828', m: '#fbbf24' }), p('Headband', { a: '#fbbf24', b: '#92400e' }), p('Trophy', { a: '#92400e', m: '#fbbf24' })] },
  phantom: { top: 'coat', topColor: '#201e5a', pants: '#1a184a', eyes: '#c9d4ff', pieces: [p('HalfMask', { a: '#eef0fa' }), p('TopHat', { a: '#17152f', b: '#a5b4fc' }), p('Cape', { a: '#17152f', b: '#a5b4fc' })] },
  overlord: { top: 'coat', topColor: '#450a0a', pants: '#2b0707', eyes: '#ff3b30', pieces: [p('Horns', { a: '#241012' }), p('ShoulderPads', { a: '#591010', m: '#fca5a5' }), p('Cape', { a: '#2b0707', b: '#7f1d1d' }), p('Trident', { a: '#2b0707', m: '#c9a227' })] },
  veteran: { top: 'vest', topColor: '#3f4a26', pants: '#4a5230', pieces: [p('Helmet', { a: '#5c6b3a', b: '#38421f' }), p('Medal', { a: '#9b1c1c', m: '#d4a017' }), p('Backpack', { a: '#4a5528', b: '#d4a017' }), p('Belt', { a: '#5a4a2a', b: '#38421f' })] },
  sentinel: { top: 'none', pants: '#1d4ed8', eyes: '#7db4ff', pieces: [p('Helmet', { a: '#e0e7ff', b: '#1d4ed8' }), p('Visor', { m: '#e0e7ff', g: '#3b82f6' }), p('ChestPlate', { a: '#1d4ed8', m: '#e0e7ff' }), p('Shield', { a: '#1d4ed8', b: '#e0e7ff', m: '#c9ced6' }), p('ShoulderPads', { a: '#1d4ed8', m: '#e0e7ff' })] },
  plaguedoc: { top: 'coat', topColor: '#17171a', pants: '#121214', pieces: [p('PlagueBeak', { a: '#2a231c', b: '#17171a', m: '#8a7a55', g: '#94d84a' }), p('TopHat', { a: '#101012', b: '#2f2a22' }), p('Cape', { a: '#17171a', b: '#2f2a22' }), p('Potion', { a: '#94d84a', g: '#94d84a' })] },
  patientzero: { top: 'none', pants: '#3b4a2a', skin: '#8fc552', eyes: '#ee4a3b', pieces: [p('Biohazard', { a: '#ffd23f', b: '#17171a' }), p('Bandages', { a: '#cfc9b0' }), p('Spikes', { a: '#94d84a' }), p('Syringe', { a: '#94d84a', b: '#ee4a3b', m: '#aeb4bd' })] },
};

export const VR_OUTFITS: Record<string, VrPiece[]> = {
  cap: [p('Cap', { a: '#2563eb', b: '#f1f5f9' })],
  tophat: [p('TopHat', { a: '#17151c', b: '#8e1b2b' })],
  headphones: [p('Headphones', { a: '#1c1c22', b: '#e8475f' })],
  shades: [p('Shades')],
  helmet: [p('FireHelmet', { a: '#f1f3f5', b: '#d62828', m: '#c9ced6' })],
  crown: [p('Crown', { m: '#e8b923', g: '#e63946' })],
  flame: [p('Flames', { g: '#ff7a14' })],
  skull: [p('Skull', { a: '#e6dfc9' })],
  bow: [p('BowTie', { a: '#e11d48', b: '#9f1239' })],
  gradcap: [p('GradCap', { a: '#15151c', b: '#e8b923' })],
  star: [p('StarClip', { m: '#ffcf33' })],
  unicorn: [p('Unicorn', { a: '#f4e8ff', b: '#d58cff' })],
  sunhat: [p('SunHat', { a: '#e0bd6a', b: '#c0392b' })],
  clover: [p('Clover', { a: '#2f9e44', b: '#1e6b2f' })],
  bone: [p('Bone', { a: '#e8e0c8' })],
  army: [p('Helmet', { a: '#4b5a32', b: '#2c3320' })],
  pumpkin: [p('PumpkinHead', { a: '#f77f00', b: '#2f7d32', g: '#ffd23f' })],
  brain: [p('Brain', { a: '#e79aa8', b: '#b8596c' })],
  alien: [p('Antennae', { a: '#6fd44a', g: '#b6ff5a' })],
  diamond: [p('Diamond', { m: '#d4a017', g: '#7fe4ff' })],
  cowboy: [p('Cowboy', { a: '#8a5a2b', b: '#3b2411' })],
  scarf: [p('Scarf', { a: '#d62828', b: '#f1f5f9' })],
  goggles: [p('Goggles', { a: '#1f2937', m: '#c9ced6', g: '#7fd6ff' })],
  mask: [p('SurgicalMask', { a: '#8fc4e8' })],
  snorkel: [p('Snorkel', { a: '#ffb703', b: '#1f2937', g: '#7fd6ff' })],
  wand: [p('Wand', { a: '#3a2416', g: '#ffe27a' })],
  guitar: [p('Guitar', { a: '#b5541c', b: '#2a160a', m: '#c9ced6' })],
  axe: [p('Axe', { a: '#d62828', b: '#8a5a2b', m: '#c9ced6' })],
  flashlight: [p('Torch', { a: '#23272f', m: '#aeb4bd', g: '#fff2b0' })],
  magnet: [p('Magnet', { a: '#d62828', m: '#c9ced6' })],
  pizza: [p('Pizza', { a: '#f2c14e', b: '#b5381f' })],
  donut: [p('Donut', { a: '#ff7eb6', b: '#c98a45' })],
  cactus: [p('CactusPot', { a: '#4caf50', b: '#b5622f' })],
  mushroom: [p('Mushroom', { a: '#d62828', b: '#f4efe0' })],
  frog: [p('Frog', { a: '#57b84a', b: '#d9f2a8' })],
  octopus: [p('Octopus', { a: '#d9548c', b: '#a8356a', g: '#ffe27a' })],
  bat: [p('Bat', { a: '#26202e', b: '#4a3a56', g: '#ff3b30' })],
  spider: [p('Spider', { a: '#17151a', b: '#8e1b2b', g: '#ff3b30' })],
  planet: [p('Planet', { a: '#e8963a', b: '#f2d28a' })],
  bolt: [p('Bolt', { g: '#ffd60a' })],
  moon: [p('Moon', { g: '#ffe9a3' })],
  radioactive: [p('Radiation', { a: '#ffd60a', b: '#17171a' })],
  potion: [p('Potion', { a: '#b15cff', g: '#b15cff' })],
  target: [p('Target', { a: '#d62828', b: '#f8fafc' })],
  ufo: [p('Ufo', { a: '#7fd6ff', m: '#aeb6c2', g: '#8affc1' })],
  trex: [p('Trex', { a: '#5a9e3a', b: '#d9c58a' })],
  moai: [p('Moai', { a: '#8b8a80', b: '#5f5e57' })],
  rocket: [p('Jetpack', { a: '#e5e7eb', b: '#d62828', m: '#aeb4bd', g: '#ff9a1f' })],
  ghosthat: [p('GhostHat', { a: '#eef2ff', b: '#17151c' })],
  biohazard: [p('Biohazard', { a: '#ffd23f', b: '#17171a' })],
  trophy: [p('Trophy', { a: '#5a3a1e', m: '#ffcf33' })],
  military: [p('Medal', { a: '#2f5e3a', m: '#d4a017' })],
  trident: [p('Trident', { a: '#1d4e6b', m: '#e0b32c' })],
  wings: [p('Wings', { a: '#f4f6fb', b: '#c9d4ea' })],
  comet: [p('Comet', { a: '#6fd0ff', g: '#bfeeff' })],
};
