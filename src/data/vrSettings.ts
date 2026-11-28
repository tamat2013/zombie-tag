// Settings only the VR version has (sound in space, comfort and controls). The phone / PC game does not import this
// file. It reaches Unity through `npm run export:vr`; the words are translated in vrStrings.ts.
export const VR_SETTINGS = {
  defaults: {
    spatialAudio: true,
    /** 'snap' turns in jumps, 'smooth' turns while the stick is held. */
    turn: 'snap',
    snapAngle: 45,
    /** Degrees a second when turning smoothly. */
    turnSpeed: 90,
    /** Which way "forward" on the stick walks: where the 'head' looks or where the left 'hand' points. */
    moveBy: 'head',
    vignette: true,
    seated: false,
    realJump: true,
    flashlightHand: 'right',
  },
  snapAngles: [30, 45, 90],
  turnSpeeds: [
    { value: 60, label: 'Slow' },
    { value: 90, label: 'Medium' },
    { value: 150, label: 'Fast' },
  ],
  /** Eye height a seated player is raised to, in meters. */
  standingEyeM: 1.65,
  /** How much of the view's edge the comfort vignette darkens at full walking speed, 0 to 1. */
  vignetteStrength: 0.65,
  spatial: {
    /** Highest frequency left in a sound that comes from behind the player, in Hz. */
    behindHz: 6000,
    /** The same for a sound with a wall in the way. */
    wallHz: 1200,
  },
};

/** Icons only the VR settings use; written here so the icon export picks them up. */
export const VR_SETTING_ICONS = ['ear-hearing', 'walk', 'shield-check-outline', 'blur', 'seat-outline', 'arrow-up-bold', 'flashlight'];
