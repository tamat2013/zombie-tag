# Zombie Tag VR: parity with the regular game

The definition of done is `PROMPT.md` section 12. A line is checked only when it is verified, and the note says how.

## Progress by stage (PROMPT.md section 10)

| Stage | State | How it was verified |
|---|---|---|
| 1. Unity project, packages, XR rig, scenes | In progress | `Zombie Tag > Setup Project` runs in batch mode with no errors; Menu and Run scenes created; F5 in VS Code plays them |
| 2. Data export and loading | Done | `npm run export:vr` writes 32 files to `Assets/Shared/`; `tests/vrExport.test.ts` (regular) and `SharedDataTests` (Unity EditMode) pass |
| 3. Engine port and golden tests | Done | `Assets/Scripts/Core` matches the TypeScript engine in the golden tests (Unity EditMode) |
| 4. Logic port | In progress | Sound volume, heartbeat rules, saved sound settings, player level, the translator (checked against the regular game's answers in 16 languages) and the shop: buying, upgrades, medals to coins, loadouts, achievement progress (checked against the regular game's answers) |
| 5. Menus | In progress | The regular game's look as a UI Toolkit kit (same colors, fonts, icons, RTL, 16 languages) with Home, Shop (all 6 tabs, and VR's own Flashlight tab), My skins, Profile (name, stats, achievements, abilities), Settings (sound, language, VR tab), the VR character editor and the play flow (Choose skin, then Choose a map with the 23 official arena maps; the chosen map is the one played). Also the sign-in screen (log in, sign up, forgot password, guest, language) and sign out. Checked on PC with the screenshot tour against `Tests/Reference/`; not tried on a headset. Missing: every other screen (no lobby yet, so "Continue to lobby" starts the match), own maps, share codes, the map creator, the skin designer; the buttons that lead to them are faded or do nothing |
| 6. Run (first-person) | In progress | A classic match on any official arena map against bots (Dead Mall, Secret Lab, Max Security Prison, Haunted School, Army Camp, Ghost Town and Giant Bunker have a look of their own (the camp and the town are outdoors under a night sky, lit by moonlight, lamp posts and wall lamps), the other 15 maps still wear the hospital look; a test sends a bot to every task and spawn of each map): infection, abilities on three buttons at the bottom of the view (A, B, left X), the player sees their own body from the character editor (without a head) and two rigged hands that close into fists with the triggers, stone taken by pulling a trigger with that hand over the shoulder and thrown by a real swing (let go of the trigger), turning by body or stick, five hand-played task games of VR's own (drag wires, crank a wheel, hold a drive in its port, carry trash bags to a chute, set a temperature dial) on Blender-made panels, the flashlight dimming while a panel is open, end screen. Checked on PC with the screenshot tour (`-zt-shots`); not tried on a headset. Missing: translated in-match texts (English only), other modes, a look of its own for the other 15 arena maps |
| 7. Blender art | In progress | Hospital props, textures and one animated character built from separate body and clothing parts, dirty skin and clothes, blood wounds on zombies, a sculpted and painted face with eyelids and irises, layered hair in five colors picked by the skin, the task panel parts and the Dead Mall theme (shop fronts with 3D neon signs, columns, shutters, banners, mall furniture, cardboard stock, an information kiosk for tasks, its own wall, floor and ceiling), the Secret Lab, prison and school themes (`Tools/blender_make_themes.py`: wall pieces, furniture, crate stacks, a task station, litter, hanging things and wall, floor and ceiling textures for each), the Army Camp, Ghost Town and Giant Bunker themes (`Tools/blender_make_field_themes.py`: the same set, with lamp posts and wall lamps instead of ceiling lamps outdoors; the night sky is a shader) (sources in `Art/Blender/`). This realism is VR only by the owner's decision: the regular game's 2D characters and symbol stay as they were, and VR menus must show that original 2D look. Two hands with a fist animation and the flashlight. Missing: skins, outfits, the other map themes, LODs |
| 8. Firebase and multiplayer (`vrRooms/`) | In progress | Accounts, the shared profile (`users/{uid}`, merge writes) and the leaderboard row over the Firebase REST APIs. Checked against the local Auth and Firestore emulators with the repository's rules (`CloudTests`, run with `-zt-firebase <config>`), and the real project accepts the REST calls; no real account was created or signed in, and not tried on a headset. Missing: multiplayer rooms, friends, tournaments |
| 9. Performance on Quest | Not started | |
| 10. Release | Not started | |

## Platform setup (VR only)

- OpenXR for PC VR (Oculus Touch, Quest Touch Plus, Valve Index, HTC Vive, simple controller) and Meta Quest standalone (Meta Quest feature, Android, IL2CPP, ARM64, Vulkan, ASTC, min API 32). Set by `Assets/Scripts/Editor/ProjectSetup.cs`.
- F5 in VS Code (`scripts/vr-run.js`): "VR - בדיקה ב-Unity" plays in the editor (in a Quest 3 over Link / Air Link, otherwise desktop test mode: click or Space to start, W A S D walk, mouse drag to look, Q/E turn, Esc back); "VR - בנייה והתקנה על Meta Quest 3" builds the APK and installs it over USB.
- VR only by the owner's decision, in the match: a thrown stone is limestone that bursts into chips and dust which stay for the rest of the match, with thin dust still lifting off; what can be heard shows as shells of sound in the air (survivors a zombie hears and thrown stones look exactly the same, so a stone works as a decoy) instead of rings on the floor; each shell fades as it swells, stops at walls, crates, consoles, floor and ceiling instead of passing through, and a noise behind a wall leaves a rippling mark on the listener's side of it (who is heard, and from how far, stays the engine's rule); the slow tiles are a thick chemical spill that leaked from burst ceiling pipes, with bubbles, drips, splashes and a wet step sound. Rules and numbers are the engine's. Not tried on a headset.
- VR only by the owner's decision, in the match: the hospital furniture is solid; beds, gurneys, benches, bins and wheelchairs (up to 1.1 m) can be jumped over with a real jump or the left Y button (Space on a PC), cabinets, lockers and IV stands cannot; bots walk around or jump. The numbers are in `src/data/vrJump.ts`. Real-jump detection is not tried on a headset.
- VR only by the owner's decision: a character editor (clothes, height, body width, skin tone, hair, face; editor words in English and Hebrew only for now), a 3D bite mark on the bitten body part that a doctor's heal turns into a scar (at most 3 marks), and small 3D wall damage (cracks, holes, broken tiles). Checked with the screenshot tour on PC and the Unity EditMode tests, not on a headset.

- VR only by the owner's decision: survivors hold a flashlight model, in the player's own hand (the side chosen in Settings) and in the other survivors' right hand, where the nearest three also cast light; the shop has a Flashlight tab with 11 lenses (narrow and far, wide and soft, colors, flickering, rainbow), bought with coins, that change the player's own beam. The numbers and prices are in `src/data/vrFlashlight.ts`. A lens does not change match rules. Checked with the screenshot tour on PC and the Unity EditMode tests; how the hand and flashlight sit on a real controller is not tried on a headset.
- VR only (platform settings): Settings has a VR tab, and each choice changes the match: spatial audio (direction, muffled from behind and through walls; Unity panning, no HRTF), snap or smooth turning with its angle or speed, walking where the head or the left hand points, comfort vignette, seated play (view raised to standing height), real jump on or off, flashlight hand. The regular game's sound settings (mute, music, effects, footsteps, vibration) apply in the match too. Headset-only parts (hand direction, seated height, real jump, vignette while moving, vibration, how spatial audio sounds) are not tried on a headset.

- Accounts are the regular game's: sign up, log in, password reset, guest and sign out; offline (no keys) accounts stay on the device. The profile is the same `users/{uid}` document the phone / PC game uses, so coins, owned items and the name are shared; VR writes only top-level fields it has and keeps the rest. A profile that could not be read from the server and has no copy on the device is never written over it. The keys are written to `Assets/StreamingAssets/firebase.json` from the repository's `.env` (editor and builds, not committed; see `firebase.example.json`). In a match the chosen skin's power, the loadouts, upgrades and zombie filter apply; bought outfits and skin looks are not on the 3D characters yet. Match results are not saved to the profile yet. Typing uses the PC keyboard or the Quest system keyboard (the keyboard is not tried on a headset).

## Parity checklist

- [ ] Sign up, sign in, password reset, guest, sign out, offline local accounts
- [ ] Same profile on both versions: coins, XP, level, medals, every owned item, loadouts, upgrades, filter, stats, missions, achievements, obstacle bests and medals, tournaments, friends
- [ ] Intro, Auth, Home, SkinSelect, SkinDesigner, MapSelect, MapCreator, Lobby, Game, Results, Shop (all 6 tabs), Missions, Tournaments, Leaderboard, Profile, Settings
- [ ] Menus match the regular game's screenshots in all 16 languages, RTL included
- [ ] Classic, tournament (groups, join window, knockout 8 → 4 → 2, prizes, points), obstacle (medals, best times), training
- [ ] Bot difficulties dummy / easy / normal / hard
- [ ] Rooms: create, join by code, public rooms, quick join, auto-start when full, bots fill seats, house rules, match length, ready, back to lobby, leave
- [ ] VR and regular players cannot meet: rooms, codes, public list, quick join, friends join, tournaments, knockout
- [ ] Infection, 10 s freeze, doctors and cures, release delay, win conditions, task time bonus
- [ ] All 5 task types as hand games (VR's own, by the owner's decision; the upgrade makes each one quicker), with final Blender art, tried on a headset
- [ ] Stone, noise, sound waves, heartbeat
- [ ] All 19 abilities with 3D effects, cooldowns, loadouts, perks
- [ ] All 11 upgrades, all 10 skin powers, all 16 filters with perks
- [ ] All 48 skins and custom skins in 3D, survivor and zombie versions; all 55 outfits as 3D props
- [ ] All 28 built-in maps with their own theme; custom and community maps; share codes (data exported: all 28 maps load in Unity)
- [ ] Mud, hazards, saws, crates, checkpoints, finish
- [ ] Rewards, levels, missions (daily and weekly), achievements, leaderboard, tournament leaderboard (data exported)
- [ ] Friends: add, remove, see where they are, join
- [ ] Sound settings, vibration → haptics, all sound events, music (settings done and used in menus and match; haptics not tried on a headset; events of missing modes not there yet)
- [ ] Rating prompt (source 'vr'), app update check
- [ ] Golden engine tests and logic tests pass; regular game tests pass
- [ ] Quest 2 at 72 fps, Quest 3 at 90 fps in the heaviest map
- [ ] Release files built and attached; README and guide updated
