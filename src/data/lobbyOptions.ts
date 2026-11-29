// The choices of the lobby's setting tiles, in both versions of the game.
import type { BotDifficulty } from '../types';

export const DIFFICULTIES: { id: BotDifficulty; label: string }[] = [
  { id: 'dummy', label: 'Dummies' },
  { id: 'easy', label: 'Easy' },
  { id: 'normal', label: 'Normal' },
  { id: 'hard', label: 'Hard' },
];
export const ZOMBIE_COUNTS = [0, 1, 2, 3];
export const RELEASE_DELAYS = [3, 5, 10, 20];
export const ZOMBIE_SPEEDS: { v: number; label: string }[] = [
  { v: 0.85, label: 'Slow' },
  { v: 1, label: 'Normal' },
  { v: 1.15, label: 'Fast' },
];
export const DOCTOR_COUNTS = [0, 1, 2, 3];
export const CLASSIC_MINUTES = [3, 5, 10, 15];
