// Origin stories ("how it started") shown before the role reveal. Pure data so the VR export can read it.

export interface Story {
  /** The thing that infects patient zero. */
  cause: string;
  /** How the cause travels: falls from above, flies in from the side, or creeps along the floor. */
  path: 'fall' | 'fly' | 'creep' | 'cloud';
  place: string;
  what: string;
  /** Background tint of the scene. */
  tint: string;
}

export const STORIES: Story[] = [
  { cause: '🧪', path: 'fall', place: 'Lab 3 · 02:14 AM', what: 'A test tube slips and shatters...', tint: '#14210f' },
  { cause: '🐀', path: 'creep', place: 'The basement · 11:47 PM', what: 'Something crawls out of the vents...', tint: '#1d1610' },
  { cause: '☄️', path: 'fall', place: 'The parking lot · 04:03 AM', what: 'A glowing rock falls from the sky...', tint: '#1a1022' },
  { cause: '🥫', path: 'fall', place: 'The cafeteria · 12:30 PM', what: 'That can of beans expired in 1987...', tint: '#221a0e' },
  { cause: '🦇', path: 'fly', place: 'The rooftop · 03:33 AM', what: 'A bat flies in through a broken window...', tint: '#120f1c' },
  { cause: '🦟', path: 'fly', place: 'The swamp camp · 07:20 PM', what: 'One tiny bite. No big deal... right?', tint: '#10201a' },
  { cause: '🍄', path: 'cloud', place: 'The greenhouse · 09:12 AM', what: 'Strange spores drift through the air...', tint: '#18200d' },
  { cause: '💉', path: 'fall', place: 'Clinic · Trial day 1', what: 'The new vaccine has side effects...', tint: '#0f1a22' },
  { cause: '🛢️', path: 'creep', place: 'The sewers · 01:05 AM', what: 'A barrel of green goo starts to leak...', tint: '#132012' },
  { cause: '🐍', path: 'creep', place: 'The zoo · 05:50 PM', what: 'The reptile house door was left open...', tint: '#1b1d0f' },
];

export function storyFor(seed: number): Story {
  return STORIES[Math.abs(Math.floor(seed)) % STORIES.length];
}
