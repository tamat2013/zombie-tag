import test from 'node:test';
import assert from 'node:assert/strict';
import { createProfileSync } from '../src/services/profileSync.ts';
import { createDefaultProfile } from '../src/logic/progression.ts';
import { LOCAL_GUEST_UID } from '../src/data/authText.ts';
import type { Profile } from '../src/types.ts';

const user = { uid: 'u1', email: 'a@b.co', displayName: 'Dana' };
const real: Profile = { ...createDefaultProfile('u1', 'Dana', 'a@b.co', 1), coins: 999 };

function setup() {
  const state = { local: new Map<string, Profile>(), cloud: new Map<string, Profile>(), down: false, cloudWrites: 0, boardSyncs: 0 };
  const sync = createProfileSync({
    online: true,
    readLocal: async (uid) => state.local.get(uid) ?? null,
    writeLocal: async (p) => void state.local.set(p.uid, p),
    readCloud: async (uid) => {
      if (state.down) throw new Error('offline');
      return state.cloud.get(uid) ?? null;
    },
    writeCloud: async (p) => {
      state.cloudWrites++;
      state.cloud.set(p.uid, p);
    },
    syncBoard: () => void state.boardSyncs++,
  });
  return { state, sync };
}

test('a failed load with no local copy never writes over the cloud profile', async () => {
  const { state, sync } = setup();
  state.cloud.set('u1', real);
  state.down = true;
  const standIn = await sync.load(user);
  assert.equal(await sync.save(standIn), null);
  assert.equal(state.cloudWrites, 0);
  assert.equal(state.boardSyncs, 0);
  assert.equal(state.local.size, 0);

  // Once the cloud answers, the next save hands back the real profile and writes nothing over it.
  state.down = false;
  const got = await sync.save({ ...standIn, coins: 5 });
  assert.equal(got?.coins, 999);
  assert.equal(state.cloudWrites, 0);
  assert.equal(state.cloud.get('u1')?.coins, 999);
  assert.equal(state.local.get('u1')?.coins, 999);

  // From then on saving works as usual.
  await sync.save({ ...got!, coins: 1000 });
  assert.equal(state.cloud.get('u1')?.coins, 1000);
});

test('two saves waiting for the cloud hand back the real profile once', async () => {
  const { state, sync } = setup();
  state.cloud.set('u1', real);
  state.down = true;
  const standIn = await sync.load(user);
  state.down = false;
  const results = await Promise.all([sync.save(standIn), sync.save(standIn)]);
  assert.equal(results.filter(Boolean).length, 1);
  assert.equal(state.cloudWrites, 0);
});

test('a player who turns out to have no cloud profile keeps what they did meanwhile', async () => {
  const { state, sync } = setup();
  state.down = true;
  const standIn = await sync.load(user);
  state.down = false;
  assert.equal(await sync.save({ ...standIn, coins: 7 }), null);
  assert.equal(state.cloud.get('u1')?.coins, 7);
});

test('a new player gets a profile right away', async () => {
  const { state, sync } = setup();
  await sync.load(user);
  assert.equal(state.cloudWrites, 1);
  assert.ok(state.local.has('u1'));
});

test('a failed load uses the local copy', async () => {
  const { state, sync } = setup();
  state.local.set('u1', real);
  state.down = true;
  assert.equal((await sync.load(user)).coins, 999);
});

test('the device-only guest is saved on the device without touching the cloud', async () => {
  const { state, sync } = setup();
  state.down = true;
  const guest = await sync.load({ uid: LOCAL_GUEST_UID, email: '', displayName: 'Guest' });
  await sync.save({ ...guest, coins: 3 });
  assert.equal(state.local.get(LOCAL_GUEST_UID)?.coins, 3);
  assert.equal(state.cloudWrites, 0);
});
