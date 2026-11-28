// The VR character editor: what a player can change and the words on its screen. VR only: the phone / PC game does
// not import this file. It reaches Unity through `npm run export:vr`. The order of the options is saved on the
// headset by position, so add new ones at the end.

export interface VrCharacterRow {
  id: string;
  label: string;
  options: string[];
  /** One color per option, for the rows that pick a color. */
  colors?: string[];
  /** The option a new character starts with. */
  start: number;
}

const CLOTH = ['White', 'Black', 'Red', 'Blue', 'Green', 'Yellow', 'Brown', 'Gray'];
const CLOTH_COLORS = ['#d8d6cf', '#1d1d20', '#8f2420', '#254a82', '#2f5d34', '#c39a2b', '#5a3a24', '#6d6f72'];

export const VR_CHARACTER = {
  title: 'My character',
  play: 'Play',
  done: 'Done',
  random: 'Random',
  bite: 'Preview a bite',
  help: 'Stick or arrow keys: choose · Trigger or click: press',
  rows: [
    { id: 'height', label: 'Height', options: ['Very short', 'Short', 'Medium', 'Tall', 'Very tall'], start: 2 },
    { id: 'build', label: 'Body', options: ['Very thin', 'Thin', 'Medium', 'Heavy', 'Very heavy'], start: 2 },
    {
      id: 'skin', label: 'Skin color', options: ['Pale', 'Light', 'Medium', 'Tan', 'Brown', 'Dark'], start: 2,
      colors: ['#e0b49a', '#c9936f', '#b38061', '#96603f', '#6e4029', '#4a2a1c'],
    },
    { id: 'face', label: 'Face', options: ['Classic', 'Wide', 'Narrow', 'Big nose', 'Strong jaw'], start: 0 },
    {
      id: 'eyes', label: 'Eye color', options: ['Brown', 'Blue', 'Green', 'Gray'], start: 0,
      colors: ['#ffffff', '#6fb4ff', '#8ee07a', '#c4d2dc'],
    },
    { id: 'hair', label: 'Hair', options: ['Bald', 'Short', 'Long', 'Bun', 'Ponytail', 'Mohawk'], start: 1 },
    {
      id: 'hairColor', label: 'Hair color', options: ['Dark brown', 'Brown', 'Blond', 'Red', 'Black', 'Gray'], start: 0,
      colors: ['#241710', '#4a2e1a', '#8a6a3a', '#5c2414', '#151414', '#8d8a85'],
    },
    { id: 'beard', label: 'Beard', options: ['None', 'Beard', 'Mustache', 'Both'], start: 0 },
    { id: 'top', label: 'Top', options: ['Shirt', 'Coat', 'Hoodie', 'Vest'], start: 0 },
    { id: 'topColor', label: 'Top color', options: CLOTH, colors: CLOTH_COLORS, start: 0 },
    {
      id: 'pants', label: 'Pants', options: ['Dark', 'Black', 'Jeans', 'Khaki', 'Gray', 'Green'], start: 0,
      colors: ['#38332f', '#1b1b1d', '#34496b', '#8a7a56', '#5f6164', '#39482f'],
    },
    { id: 'hat', label: 'Hat', options: ['None', 'Cap', 'Beanie'], start: 0 },
    { id: 'hatColor', label: 'Hat color', options: CLOTH, colors: CLOTH_COLORS, start: 2 },
    { id: 'glasses', label: 'Glasses', options: ['None', 'Glasses'], start: 0 },
  ] as VrCharacterRow[],
  /** How tall the shortest and the tallest character look, as a share of the normal size. Looks only. */
  heightScale: [0.91, 1.09],
  /** How far the body shape goes at the thinnest and the heaviest option, in percent. Looks only. */
  buildRange: [-100, 100],
};
