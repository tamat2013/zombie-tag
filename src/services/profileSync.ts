// When the profile is read from and written to the device and the cloud. The storage itself is passed in,
// so these rules are tested without Firebase.
//
// The one thing that must never happen: the cloud could not be read, this device has no copy, and the new
// empty profile made to keep the app usable is written over the player's real one.
import type { Profile } from '../types.ts';
import { createDefaultProfile, normalizeProfile } from '../logic/progression.ts';
import { LOCAL_GUEST_UID } from '../data/authText.ts';
import type { AppUser } from './authService.ts';

export interface ProfileStorage {
  online: boolean;
  readLocal(uid: string): Promise<Profile | null>;
  writeLocal(p: Profile): Promise<void>;
  /** null when the cloud has no profile for this user; throws when it cannot be read. */
  readCloud(uid: string): Promise<Profile | null>;
  writeCloud(p: Profile): Promise<void>;
  syncBoard(p: Profile): unknown;
}

export function createProfileSync(storage: ProfileStorage, now: () => number = Date.now) {
  /** Players whose empty stand-in profile is only in memory, until the cloud answers. */
  const unconfirmed = new Set<string>();
  // The device-only guest has no cloud account, so there is nothing in the cloud to protect.
  const hasCloud = (uid: string) => storage.online && uid !== LOCAL_GUEST_UID;

  async function adopt(raw: Profile, uid: string): Promise<Profile> {
    const remote = normalizeProfile({ ...raw, uid }, now());
    await storage.writeLocal(remote);
    storage.syncBoard(remote); // players who already have progress appear on the board without waiting for a save
    return remote;
  }

  async function write(p: Profile): Promise<void> {
    await storage.writeLocal(p);
    if (!hasCloud(p.uid)) return;
    try {
      await storage.writeCloud(p);
    } catch (e) {
      console.warn('Profile sync failed (kept locally)', e);
    }
    await storage.syncBoard(p);
  }

  return {
    async load(user: AppUser): Promise<Profile> {
      unconfirmed.delete(user.uid);
      const cached = await storage.readLocal(user.uid);
      let cloudFailed = false;
      if (hasCloud(user.uid)) {
        try {
          const raw = await storage.readCloud(user.uid);
          if (raw) return await adopt(raw, user.uid);
        } catch (e) {
          console.warn('Profile load failed, using local copy', e);
          cloudFailed = true;
        }
      }
      if (cached) return normalizeProfile(cached, now());
      const fresh = createDefaultProfile(user.uid, user.displayName, user.email, now());
      if (cloudFailed) unconfirmed.add(user.uid);
      else await write(fresh); // a new player
      return fresh;
    },

    /** Returns the player's real profile when it replaces the stand-in that was about to be saved, else null. */
    async save(p: Profile): Promise<Profile | null> {
      if (unconfirmed.has(p.uid)) {
        let raw: Profile | null;
        try {
          raw = await storage.readCloud(p.uid);
        } catch (e) {
          console.warn('Profile not saved: the cloud profile is still unreadable', e);
          return null;
        }
        if (raw) {
          // Another save may have fetched it while this one waited.
          if (!unconfirmed.delete(p.uid)) return null;
          return await adopt(raw, p.uid);
        }
        unconfirmed.delete(p.uid); // there really is no profile yet
      }
      await write(p);
      return null;
    },
  };
}
