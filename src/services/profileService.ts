// Player profile persistence: Firestore `users/{uid}` online, AsyncStorage offline.
// A local copy is always kept so the app opens instantly and survives flaky connections.
// The rules for when each one is read and written are in profileSync.ts.
import { doc, getDoc, setDoc } from 'firebase/firestore';
import type { Profile } from '../types';
import { firestore, isFirebaseConfigured } from './firebase';
import { leaderboardService } from './leaderboardService';
import { createProfileSync } from './profileSync';
import { readJson, writeJson } from './storage';

const localKey = (uid: string) => `profile:${uid}`;

export const profileService = createProfileSync({
  online: isFirebaseConfigured,
  readLocal: (uid) => readJson<Profile | null>(localKey(uid), null),
  writeLocal: (p) => writeJson(localKey(p.uid), p),
  async readCloud(uid) {
    const snap = await getDoc(doc(firestore(), 'users', uid));
    return snap.exists() ? (snap.data() as Profile) : null;
  },
  writeCloud: (p) => setDoc(doc(firestore(), 'users', p.uid), JSON.parse(JSON.stringify(p))),
  syncBoard: (p) => leaderboardService.sync(p),
});
