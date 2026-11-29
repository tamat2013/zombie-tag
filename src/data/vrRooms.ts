// How the VR version keeps its rooms alive. VR only: it talks to Realtime Database over REST, which cannot remove a
// player who drops off by itself, so every player signs the room and the silent ones are taken out. It reaches Unity
// through `npm run export:vr`.
export const VR_ROOMS = {
  /** Where the VR rooms live: phone / PC rooms are at `rooms`, so the two never meet. */
  root: 'vrRooms',
  /** How often a player signs that they are still there. */
  heartbeatMs: 5000,
  /** A player silent for this long left. */
  staleMs: 20000,
};
