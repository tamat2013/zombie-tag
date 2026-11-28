export const TILE = 48;
export const PLAYER_RADIUS = 16;
export const SURVIVOR_SPEED = 170; // px / s
export const ZOMBIE_SPEED = 126;
export const SURVIVOR_VISION = 230;
export const ZOMBIE_VISION = 200;
export const INFECT_REACH = 8;
export const TASK_USE_RANGE = TILE * 1.1;
export const CLASSIC_DURATION_SEC = 600; // 10 minutes
export const TRAINING_DURATION_SEC = 300;
// Every finished task, by any survivor, takes this long off the clock (never more than the cap).
export const TASK_TIME_BONUS_SEC = 15;
export const TASK_TIME_MAX_SHARE = 0.5;
export const MUD_SLOW = 0.55;
export const SAW_RADIUS = 18;
export const SAW_SPAN_TILES = 3;
export const SAW_PERIOD_SEC = 2.6;
export const NETWORK_SEND_HZ = 10;
/** A freshly infected player is frozen this long; only a doctor can heal them meanwhile. */
export const INFECT_FREEZE_MS = 10_000;
export const DOCTOR_COUNT = 2;
/** Extra distance (beyond touching) at which a doctor heals a frozen zombie. */
export const HEAL_REACH = 10;
/** How far a survivor can throw their one stone. */
export const STONE_RANGE = TILE * 6;
/** How long a stone's noise lasts. */
export const NOISE_MS = 5000;
/** Zombies within this distance of a stone hear it. */
export const NOISE_HEAR_RADIUS = 560;
/** Zombies see blue sound waves from survivors closer than this. */
export const SOUND_WAVE_RADIUS = 300;
/** Knockout tournament: survivors run faster and zombies slower than in a normal match. */
export const TOURNAMENT_SURVIVOR_SPEED_MUL = 1.1;
export const TOURNAMENT_ZOMBIE_SPEED_MUL = 0.9;
/** Each knockout round is shorter than a classic match. */
export const TOURNAMENT_ROUND_SEC = 180;
/** Players at the start of a knockout run (8 → 4 → 2). */
export const KNOCKOUT_SIZE = 8;
/** Lobby house rules when nobody changes them. */
export const DEFAULT_RULES = { zombies: 0, releaseDelaySec: 5, zombieSpeed: 1, fastAbilities: false, doctors: DOCTOR_COUNT };

/** Bots in a new match against bots, before the player changes it. */
export const DEFAULT_BOT_COUNT = 7;
/** Milliseconds of the role reveal right before the match starts. */
export const COUNTDOWN_MS = 3500;
/** A survivor hears their heartbeat when an active zombie is this close, and zombie groans a bit farther out. */
export const HEARTBEAT_RANGE = 320;
export const GROAN_RANGE = 520;
/** The frozen-player beep is loudest within this range but never fades out completely. */
export const BEACON_RANGE = 1400;
/** Distance walked between footsteps. */
export const STRIDE_SURVIVOR = 44;
export const STRIDE_ZOMBIE = 58;
