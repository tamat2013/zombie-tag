// Jumping over low scenery. VR only: the phone / PC game does not import this file. It reaches Unity through
// `npm run export:vr`.
export const VR_JUMP = {
  /** How long a jump keeps the player above low things. */
  durationMs: 600,
  /** Rest after landing before the next jump. */
  cooldownMs: 300,
  /** Scenery up to this height can be jumped over; anything taller can only be walked around. */
  maxHeightM: 1.1,
};
