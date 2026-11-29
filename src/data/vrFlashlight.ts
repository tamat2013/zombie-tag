// Flashlight lenses, sold in the shop of the VR version only (the phone / PC game has no 3D flashlight and does not
// import this file). It reaches Unity through `npm run export:vr`; the words are translated in vrStrings.ts. Lenses
// change how the light looks, not the match rules. Owned and fitted lenses are saved on the profile as `vrOwnedLenses`
// and `vrLens`; the phone / PC game carries these fields along untouched.
export interface VrLens {
  id: string;
  name: string;
  description: string;
  /** Coins; 0 is the lens everyone has. */
  price: number;
  color: string;
  /** Width of the beam and of its bright middle, in degrees. */
  angle: number;
  inner: number;
  /** How far it reaches, in meters, and how bright it is. */
  range: number;
  intensity: number;
  /** 'flicker' wavers like an old bulb, 'cycle' runs through all colors. */
  effect?: 'flicker' | 'cycle';
}

const plain = { color: '#fff2d1', angle: 62, inner: 20, range: 17, intensity: 14 };
const tinted = (id: string, name: string, color: string, price: number): VrLens => ({
  ...plain,
  id,
  name,
  description: 'Colored light',
  price,
  color,
  intensity: 18,
});

export const VR_FLASHLIGHT: { title: string; hint: string; defaultLens: string; lenses: VrLens[] } = {
  title: 'Flashlight',
  hint: 'A lens changes the light of your flashlight in the match.',
  defaultLens: 'standard',
  lenses: [
    { ...plain, id: 'standard', name: 'Standard', description: 'Your ordinary flashlight', price: 0 },
    { id: 'focus', name: 'Focus', description: 'Narrow and strong: reaches far', price: 300, color: '#f4f8ff', angle: 28, inner: 12, range: 30, intensity: 42 },
    { id: 'wide', name: 'Wide', description: 'Wide and soft: lights up around you', price: 250, color: '#fff2d1', angle: 112, inner: 60, range: 11, intensity: 7 },
    { ...plain, id: 'cold', name: 'Cold white', description: 'Colored light', price: 100, color: '#cfe6ff' },
    tinted('red', 'Red', '#ff4438', 150),
    tinted('green', 'Green', '#52ff74', 150),
    tinted('blue', 'Blue', '#4f9dff', 150),
    tinted('amber', 'Amber', '#ffab2e', 150),
    tinted('violet', 'Violet', '#9b55ff', 250),
    { ...plain, id: 'oldbulb', name: 'Old bulb', description: 'Warm light that flickers like an old bulb', price: 200, color: '#ffc37a', effect: 'flicker' },
    { ...plain, id: 'rainbow', name: 'Rainbow', description: 'The colors keep changing', price: 600, intensity: 18, effect: 'cycle' },
  ],
};
