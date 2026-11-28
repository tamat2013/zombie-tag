# Zombie Tag

This repository has **two versions of the same game**:

- **Regular** (phone, web, Windows): Expo / React Native, code in `src/`. See `README.md`.
- **VR** (Meta Quest, PC VR): Unity + Blender, everything in `Zombietag-VR/`. See `Zombietag-VR/CLAUDE.md` and `Zombietag-VR/PROMPT.md`.

## The parity rule: outside the match both versions, inside the match each on its own

- **Outside the match** (menus and screens, accounts, profiles, shop, skins and outfits you can get, missions, achievements, tournaments, leaderboard, settings, strings and languages): every change and removal is made in **both** versions in the same task, even if the request names only one. The menus of both versions look the same. A screen change in `src/screens/` or `src/components/` needs the same change in `Zombietag-VR/Assets/Scripts/UI/` and a new reference screenshot.
- **Inside the match** (what happens in the run: how characters, maps and effects look, sounds, controls, in-match HUD, tasks, feel): each version is changed **only on its own**. Change only the version the request is about and never carry it over to the other. If it is not clear which version is meant, ask. While the work is on VR, the 2D version must not change.
- **Match rules and numbers** (speeds, cooldowns, abilities, win conditions): ask whether the change is for one version or both before making it. Do not change the other version through shared data (`npm run export:vr`) or the C# port without that answer.
- The one other exception is code that only makes sense on one platform (touch joystick, keyboard keys, Android update APK, Electron, VR comfort settings, XR input, headset performance).
- Say in the reply what changed in each version.
- VR gets data from the regular game's TypeScript (`src/engine/constants.ts`, `src/data/`, `src/engine/abilities.ts`, `src/logic/`, `src/i18n/`) through `npm run export:vr`. After changing any of it, run the export and, when engine behavior changed, regenerate the golden tests (`scripts/export-vr-golden.ts`) and update the C# port until the Unity tests pass.
- Before finishing, run the checks of the changed versions: `npm test` and `npm run typecheck` for the regular game, and the Unity EditMode tests for VR. Update `Zombietag-VR/PARITY.md` when a feature is added or changed.

## Accounts and multiplayer

- Both versions use the same Firebase project and the same accounts and profiles (`users/{uid}`). Never drop or overwrite profile fields the other version uses.
- Phone / PC players and VR players never play in the same match. Regular rooms live at `rooms/{code}`, VR rooms at `vrRooms/{code}` in Realtime Database. Keep it that way in every change to rooms, quick join, friends, tournaments and knockout.
- Changes to `database.rules.json` or `firestore.rules` must work for both versions. Ask before deploying them.

## Releases

Both versions share one version number (`app.json`) and are released together; the release must keep every existing file (APK, IPA, Windows installer, web zip, checksums) and add the VR builds.
