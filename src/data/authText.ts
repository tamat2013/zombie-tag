// Sign-in texts and ids shared with the VR version (exported to Zombietag-VR/Assets/Shared/auth.json).

// One fixed guest per device, so the guest's progress survives restarts.
export const LOCAL_GUEST_UID = 'local-guest';

export const AUTH_ERRORS: Record<string, string> = {
  'auth/invalid-email': 'Invalid email address',
  'auth/email-already-in-use': 'That email is already registered – try logging in',
  'auth/weak-password': 'Password is too weak (at least 6 characters)',
  'auth/invalid-credential': 'Wrong email or password',
  'auth/wrong-password': 'Wrong email or password',
  'auth/user-not-found': 'Wrong email or password',
  'auth/missing-email': 'Type your email above first',
  'auth/offline-reset': 'Password reset works only online. Offline accounts are saved on this device only.',
  'auth/too-many-requests': 'Too many attempts. Try again in a few minutes',
  'auth/network-request-failed': 'No network connection',
  'auth/operation-not-allowed': 'Guest login is not enabled in Firebase (Authentication > Sign-in method > Anonymous)',
};
