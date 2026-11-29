// Screenshot tour for reviews and reference images: start the player with  -zt-shots <folder>
// and it saves the menu, the role reveal, views from inside a running match and a top-down overview, then quits.
// With  -zt-online -zt-firebase <emulator config>  it walks through the online lobby and an online match instead (never a real project).
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using ZombieTag.Core;
using ZombieTag.Services;
using ZombieTag.UI;
using Grid = ZombieTag.Core.Grid;

namespace ZombieTag.Run
{
    public static class ScreenshotTour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-zt-shots");
            if (i < 0 || i + 1 >= args.Length) return;
            var go = new GameObject("Screenshot Tour");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<Runner>().dir = args[i + 1];
        }

        sealed class Runner : MonoBehaviour
        {
            /** Every menu page, also right to left and in other scripts; the saved language and profile are put back. */
            IEnumerator MenuPages(MenuBootstrap menu)
            {
                var language = Settings.Language;
                var saved = PlayerPrefs.GetString(ProfileStore.Key, "");
                // A player with something to spend and something owned, so buying and wearing can be seen.
                var rich = (JObject)ProfileStore.Current.DeepClone();
                rich["coins"] = 2500;
                rich["medals"] = 12;
                ProfileStore.Save(rich);

                var steps = new (string Press, string Shot)[]
                {
                    ("Shop", "2a-shop"), ("shop/outfits", "2b-shop-outfits"), ("shop/abilities", "2c-shop-abilities"),
                    ("shop/upgrades", "2d-shop-upgrades"), ("shop/filters", "2e-shop-filters"), ("shop/lenses", "2e2-shop-flashlight"), ("shop/coins", "2f-shop-medals"),
                    ("shop/outfits", null), ("buy-first", "2g-shop-bought"), ("Skins", "2h-skins"), ("Profile", "2i-profile"),
                    ("tab/achievements", "2j-achievements"), ("tab/loadout", "2k-loadout"), ("Name", "2l-name"),
                    ("Settings", "1f-settings"), ("VR", "1g-settings-vr"), ("General", null), ("lang-he", "1h-settings-he"),
                    ("VR", "1i-settings-vr-he"), ("Home", "1j-home-he"), ("Shop", "2m-shop-he"), ("Skins", "2n-skins-he"),
                    ("Profile", "2o-profile-he"), ("Skins", null), ("My character", "1k-character-he"), ("Back", null),
                    ("Settings", null), ("General", null), ("lang-ja", "1l-settings-ja"), ("lang-hi", "1m-settings-hi"),
                    ("lang-ar", "1n-settings-ar"), ("lang-" + language, null), ("Home", null),
                    // The play flow: skin, then map.
                    ("Play now", "1o-play-skins"), ("Continue to map select", "1p-map-select"), ("Continue to lobby", "1t-lobby-classic"),
                    ("minutes/3", null), ("speed/Fast", null), ("zombies/2", "1u-lobby-rules"), ("Back", null), ("source/mine", "1q-map-mine"),
                    ("source/builtin", null), ("Next page", null), ("map/school", "1r-map-picked"), ("Back", null), ("Back", null),
                    ("Settings", null), ("lang-he", null), ("Home", null), ("Play now", null),
                    ("Continue to map select", "1s-map-select-he"), ("Continue to lobby", "1v-lobby-he"),
                    ("Back", null), ("Back", null), ("Back", null), ("Settings", null),
                    ("lang-" + language, null), ("Home", null),
                };
                foreach (var (press, shot) in steps)
                {
                    if (press == "buy-first") BuyFirstOutfit(menu);
                    else menu.PressByName(press);
                    yield return Frames(15);
                    if (shot != null) yield return Shot(shot);
                }

                if (saved.Length > 0) PlayerPrefs.SetString(ProfileStore.Key, saved);
                else PlayerPrefs.DeleteKey(ProfileStore.Key);
                ProfileStore.Reload();
                menu.PressByName("Home");
                yield return Costumes();
                menu.Redraw();
            }

            /** Every skin, alive and turned, and every outfit, head to toe, a page at a time. */
            IEnumerator Costumes()
            {
                var skins = Settings.Data.Skins["skins"].ToList();
                var outfits = Settings.Data.Outfits["outfits"].ToList();
                var plain = skins[0];
                var pages = new List<(string Name, List<Func<Texture2D>> Cells)>();

                void Add(string name, IEnumerable<Func<Texture2D>> cells)
                {
                    var all = cells.ToList();
                    for (var i = 0; i < all.Count; i += 16) pages.Add(($"{name}-{i / 16 + 1}", all.Skip(i).Take(16).ToList()));
                }

                Add("12a-skins", skins.Select(s => (Func<Texture2D>)(() => Portraits.Of(s, null, false, true))));
                Add("12b-zombies", skins.Take(16).Select(s => (Func<Texture2D>)(() => Portraits.Of(s, null, true, true))));
                Add("12c-outfits", outfits.Select(o => (Func<Texture2D>)(() => Portraits.Of(plain, (string)o["id"]))));

                // The way from living to zombie, in quarters.
                Add("12d-turning", Enumerable.Range(0, 5).Select(i => (Func<Texture2D>)(() => Portraits.Of(plain, null, false, false, i / 4f))));

                var screen = FindAnyObjectByType<UIDocument>().rootVisualElement;
                foreach (var (name, cells) in pages)
                {
                    var sheet = new VisualElement();
                    sheet.style.position = Position.Absolute;
                    sheet.style.left = sheet.style.top = sheet.style.right = sheet.style.bottom = 0;
                    sheet.style.backgroundColor = new Color(0.16f, 0.17f, 0.2f);
                    sheet.style.flexDirection = FlexDirection.Row;
                    sheet.style.flexWrap = Wrap.Wrap;
                    foreach (var cell in cells)
                    {
                        var box = new VisualElement();
                        box.style.width = Length.Percent(12.5f);
                        box.style.height = Length.Percent(50);
                        box.style.backgroundImage = new StyleBackground(cell());
                        box.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
                        sheet.Add(box);
                    }
                    screen.Add(sheet);
                    yield return Frames(8);
                    yield return Shot(name);
                    sheet.RemoveFromHierarchy();
                }
            }

            /** A match played to its end: the results screen, also right to left. The profile is put back. */
            IEnumerator Results()
            {
                var language = Settings.Language;
                var saved = PlayerPrefs.GetString(ProfileStore.Key, "");
                SceneManager.LoadScene("Run");
                yield return new WaitForSeconds(1.2f);
                match = FindAnyObjectByType<MatchRunner>();
                var engine = match.Engine;
                // Something to show: tasks done and an infection, enough for first achievements.
                engine.Local.Role = engine.Local.StartRole = Role.Survivor;
                for (var i = 0; i < 3 && i < engine.Stations.Count; i++) engine.Local.CompletedStations.Add(i);
                yield return new WaitForSeconds(5f);
                match.PreviewEnd();
                yield return new WaitForSeconds(3f);
                var menu = FindAnyObjectByType<MenuBootstrap>();
                Debug.Log($"[ScreenshotTour] After the match the page is {menu?.Current}, coins {ProfileStore.Current["coins"]}, xp {ProfileStore.Current["xp"]}");
                yield return Shot("11-results");
                Settings.Language = "he";
                menu.Redraw();
                yield return Frames(15);
                yield return Shot("11b-results-he");
                Settings.Language = language;
                menu.PressByName("Menu");
                yield return Frames(15);

                // The way into an obstacle course, in both reading directions.
                foreach (var (suffix, shown) in new[] { ("", language), ("-he", "he") })
                {
                    Settings.Language = shown;
                    menu.Open(Page.Home);
                    yield return Frames(15);
                    menu.PressByName("Obstacle Course");
                    yield return Frames(15);
                    menu.PressByName("Continue to map select");
                    yield return Frames(15);
                    yield return Shot("12-course-select" + suffix);
                    menu.PressByName("Continue to lobby");
                    yield return Frames(15);
                    yield return Shot("12b-course-lobby" + suffix);
                }
                Settings.Language = language;

                // Enough of everything for every mission, so the claim buttons can be tried.
                var rich = (JObject)ProfileStore.Current.DeepClone();
                foreach (var stat in ((JObject)rich["stats"]).Properties().ToList()) rich["stats"][stat.Name] = (int)stat.Value + 1000;
                ProfileStore.Save(rich);
                menu.Open(Page.Missions);
                yield return Frames(15);
                yield return Shot("11c-missions");
                var coins = (int)ProfileStore.Current["coins"];
                menu.PressByName("claim/daily/" + ProfileStore.Missions.Current("daily", ProfileStore.Now)
                    .Where(m => Logic.Missions.CanClaim(ProfileStore.Current, m, "daily")).Select(m => (string)m["id"]).FirstOrDefault());
                yield return Frames(15);
                Debug.Log($"[ScreenshotTour] Claimed a mission: {coins} -> {ProfileStore.Current["coins"]} coins");
                Settings.Language = "he";
                menu.Redraw();
                yield return Frames(15);
                yield return Shot("11d-missions-he");
                Settings.Language = language;
                menu.Open(Page.Leaderboard);
                yield return Frames(20);
                yield return Shot("11e-leaderboard");
                menu.PressByName("board/wins");
                Settings.Language = "he";
                menu.Redraw();
                yield return Frames(20);
                yield return Shot("11f-leaderboard-he");
                Settings.Language = language;
                menu.Open(Page.Tournaments);
                yield return Frames(20);
                yield return Shot("11g-tournaments");
                Settings.Language = "he";
                menu.Redraw();
                yield return Frames(20);
                yield return Shot("11h-tournaments-he");
                Settings.Language = language;
                menu.Redraw();
                yield return Frames(15);

                // The knockout: lobby, a first round, its results and the round after it.
                var now = ProfileStore.Now;
                var live = ProfileStore.Tournaments.List(now).FirstOrDefault(t => Logic.Tournaments.Status(t, now) == "live");
                if (live == null)
                {
                    // None is on at this hour: the tour jumps to the start of the next one.
                    var next = ProfileStore.Tournaments.List(now).First(t => t.StartsAt > now);
                    ProfileStore.ClockShift = next.StartsAt + 60000 - now;
                    menu.Redraw();
                    yield return Frames(15);
                    live = ProfileStore.Tournaments.List(ProfileStore.Now).First(t => t.Id == next.Id);
                }
                {
                    menu.PressByName("play/" + live.Id);
                    yield return Frames(15);
                    menu.PressByName("Continue to map select");
                    yield return Frames(15);
                    yield return Shot("11i-tournament-maps");
                    menu.PressByName("Continue to lobby");
                    yield return Frames(15);
                    yield return Shot("11j-lobby");
                    menu.PressByName("Start match");
                    yield return new WaitForSeconds(2f);
                    match = FindAnyObjectByType<MatchRunner>();
                    engine = match.Engine;
                    Debug.Log($"[ScreenshotTour] Tournament round: {engine.Mode}, {engine.Players.Count} players");
                    // The team the player started on takes the match: everyone else changes sides.
                    yield return new WaitForSeconds(4f);
                    var side = engine.Local.StartRole;
                    foreach (var p in engine.Players) p.Role = side;
                    yield return new WaitForSeconds(4f);
                    menu = FindAnyObjectByType<MenuBootstrap>();
                    if (menu == null)
                    {
                        match.PreviewEnd();
                        yield return new WaitForSeconds(3f);
                        menu = FindAnyObjectByType<MenuBootstrap>();
                    }
                    yield return Shot("11k-tournament-results");
                    Debug.Log($"[ScreenshotTour] Tournament entry: {ProfileStore.Current["tournaments"]?[live.Id]?["points"]} points");
                    menu.PressByName("again");
                    yield return new WaitForSeconds(2f);
                    match = FindAnyObjectByType<MatchRunner>();
                    if (match != null)
                    {
                        Debug.Log($"[ScreenshotTour] Next round: {match.Engine.Mode}, {match.Engine.Players.Count} players");
                        yield return new WaitForSeconds(3f);
                        match.PreviewEnd();
                        yield return new WaitForSeconds(3f);
                        menu = FindAnyObjectByType<MenuBootstrap>();
                    }
                    else Debug.Log($"[ScreenshotTour] No next round, the page is {menu.Current}");
                }
                ProfileStore.ClockShift = 0;
                menu.Open(Page.Home);
                yield return Frames(15);

                if (saved.Length > 0) PlayerPrefs.SetString(ProfileStore.Key, saved);
                else PlayerPrefs.DeleteKey(ProfileStore.Key);
                ProfileStore.Reload();
            }

            /** The online tab against the local emulators: a room is created, looked at, played in and left. */
            IEnumerator Online()
            {
                var args = Environment.GetCommandLineArgs();
                var i = Array.IndexOf(args, "-zt-firebase");
                if (i < 0 || i + 1 >= args.Length || !File.ReadAllText(args[i + 1]).Contains("emulatorHost"))
                {
                    Debug.LogError("[ScreenshotTour] The online tour only runs against the emulators.");
                    yield break;
                }
                yield return Frames(60);
                var menu = FindAnyObjectByType<MenuBootstrap>();
                var session = PlayerPrefs.GetString("zt.session", "");
                var saved = PlayerPrefs.GetString(ProfileStore.Key, "");
                var language = Settings.Language;
                Settings.Language = "en";
                menu.SignOut();
                yield return Frames(15);
                menu.PressByName("guest");
                yield return new WaitForSeconds(4f);

                IEnumerator Step(string press, string shot, float seconds = 0.5f)
                {
                    if (press != null) menu.PressByName(press);
                    yield return new WaitForSeconds(seconds);
                    if (shot != null) yield return Shot(shot);
                }

                yield return Step("Play now", null);
                yield return Step("Continue to map select", null);
                yield return Step("Continue to lobby", "o1-lobby-bots");
                yield return Step("lobby/online", "o2-online", 3f);
                yield return Step("Create room", "o3-room", 4f);
                yield return Step("room/settings", "o4-room-settings");
                yield return Step("bots/3", null, 2f);
                yield return Step("room/players", "o5-room-players", 1f);
                Settings.Language = "he";
                menu.Redraw();
                yield return Step(null, "o6-room-he");
                yield return Step("Leave room", "o7-online-he", 3f);
                Settings.Language = "en";
                menu.Redraw();
                yield return Step("field/join", null);
                var keyboard = Keyboard.current;
                foreach (var c in "zzzzz") InputSystem.QueueTextEvent(keyboard, c);
                yield return Step(null, "o8-join-code", 1f);
                yield return Step("online/join", "o9-join-wrong", 2f);
                yield return Step("Create room", null, 4f);
                // The match of the room, ended early, and from its results back into the same room.
                yield return Step("Start match", null, 8f);
                match = FindAnyObjectByType<MatchRunner>();
                var engine = match != null ? match.Engine : null;
                if (engine == null) Debug.LogError("[ScreenshotTour] The online match did not start.");
                else
                {
                    Debug.Log($"[ScreenshotTour] Online match: {engine.Mode}, {engine.Players.Count} players");
                    yield return Shot("o10-match");
                    match.PreviewEnd();
                    yield return new WaitForSeconds(3f);
                    menu = FindAnyObjectByType<MenuBootstrap>();
                    Debug.Log($"[ScreenshotTour] After the online match the page is {menu.Current}, room held {RoomPresence.Code != null}");
                    yield return Shot("o11-results");
                    yield return Step("again", "o12-room-again", 4f);
                    yield return Step("Leave room", null, 3f);
                    yield return Step("Back", null, 2f);
                }

                Settings.Language = language;
                if (session.Length > 0) PlayerPrefs.SetString("zt.session", session);
                else PlayerPrefs.DeleteKey("zt.session");
                if (saved.Length > 0) PlayerPrefs.SetString(ProfileStore.Key, saved);
                else PlayerPrefs.DeleteKey(ProfileStore.Key);
                PlayerPrefs.Save();
            }

            static void BuyFirstOutfit(MenuBootstrap menu)
            {
                var id = (string)Settings.Data.Outfits["outfits"].First(o => ((int?)o["price"] ?? 0) > 0)["id"];
                menu.PressByName("item/" + id);
                Debug.Log($"[ScreenshotTour] Bought {id}: coins {ProfileStore.Current["coins"]}, wearing {ProfileStore.Current["equippedOutfit"]}");
            }

            public string dir;
            MatchRunner match;
            XROrigin origin;

            IEnumerator Start()
            {
                Directory.CreateDirectory(dir);
                if (Environment.GetCommandLineArgs().Contains("-zt-online"))
                {
                    yield return Online();
                    Application.Quit();
                    yield break;
                }
                yield return Frames(60);
                var menu = FindAnyObjectByType<MenuBootstrap>();
                var session = PlayerPrefs.GetString("zt.session", "");
                menu.SignOut();
                yield return Frames(15);
                yield return Shot("0-auth");
                menu.PressByName("mode/register");
                yield return Frames(10);
                yield return Shot("0b-auth-register");
                menu.PressByName("lang-he");
                yield return Frames(15);
                yield return Shot("0c-auth-he");
                menu.PressByName("lang-en");
                menu.PressByName("guest");
                yield return Frames(30);
                // The tour plays as the guest of this device; the player who was signed in stays signed in.
                if (session.Length > 0) PlayerPrefs.SetString("zt.session", session);
                else PlayerPrefs.DeleteKey("zt.session");
                yield return Shot("1-home");
                yield return MenuPages(menu);

                // Enter the match the way a player on a PC does, so the input path is checked too.
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                var keyboard = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
                InputSystem.EnableDevice(keyboard); // a window without focus has its keyboard switched off
                yield return Frames(5);

                // The character editor, used with the keys: open it, change a few things, try a bite, close it.
                var chosen = PlayerPrefs.GetString(AvatarLook.SaveKey, "");
                PlayerPrefs.DeleteKey(AvatarLook.SaveKey);
                menu.PressByName("Skins");
                yield return Frames(5);
                menu.PressByName("My character");
                yield return Frames(20);
                yield return Shot("1b-character");
                // Heavier, long blond hair, a beard, a coat and glasses.
                yield return Keys(keyboard, Key.DownArrow, Key.RightArrow, Key.RightArrow, Key.DownArrow, Key.DownArrow,
                    Key.DownArrow, Key.DownArrow, Key.RightArrow, Key.DownArrow, Key.RightArrow, Key.RightArrow, Key.DownArrow,
                    Key.RightArrow, Key.DownArrow, Key.RightArrow, Key.DownArrow, Key.RightArrow, Key.RightArrow, Key.RightArrow,
                    Key.DownArrow, Key.DownArrow, Key.DownArrow, Key.DownArrow, Key.RightArrow);
                yield return Frames(20);
                yield return Shot("1c-character-changed");
                Debug.Log($"[ScreenshotTour] Saved look: {PlayerPrefs.GetString(AvatarLook.SaveKey)}");
                menu.PressByName("Bite"); // preview a bite
                yield return Frames(20);
                yield return Shot("1d-bitten");
                yield return PreviewClose("Bite_Neck_L", "1d-bite-close");
                yield return PreviewClose("Bite_Arm_R", "1d-bite-arm");
                yield return Keys(keyboard, Key.Space); // healed: scars
                yield return Frames(20);
                yield return Shot("1e-scar");
                yield return PreviewClose("Bite_Neck_L", "1e-scar-close");
                yield return Keys(keyboard, Key.Escape); // back to "My skins"
                yield return Frames(5);
                PlayerPrefs.SetString(AvatarLook.SaveKey, chosen);
                menu.PressByName("Home");
                yield return Frames(5);
                // Play now, continue to the map, continue to the match: the selected button each time.
                yield return Keys(keyboard, Key.Space, Key.Space, Key.Space);
                yield return Frames(5);
                Debug.Log($"[ScreenshotTour] After Space the scene is {SceneManager.GetActiveScene().name}");
                if (SceneManager.GetActiveScene().name != "Run") SceneManager.LoadScene("Run");
                yield return new WaitForSeconds(1.2f);
                match = FindAnyObjectByType<MatchRunner>();
                origin = FindAnyObjectByType<XROrigin>();
                yield return Shot("2-role-reveal");

                // Let the real match run for a while (bots move, tasks, infections).
                yield return new WaitForSeconds(5f);
                yield return Shot("3-match-start");
                yield return new WaitForSeconds(9f);
                yield return Shot("4-match-running");
                match.PreviewVignette = true;
                yield return new WaitForSeconds(0.5f);
                yield return Shot("4b-vignette");
                match.PreviewVignette = false;
                var engine = match.Engine;
                var local = engine.Local;
                Debug.Log($"[ScreenshotTour] survivors {engine.SurvivorCount} zombies {engine.ZombieCount} time left {engine.TimeLeftMs}");

                // Hold the match still and walk the camera to a few spots.
                match.Frozen = true;
                var station = engine.Stations[0];
                Stand(station.X, station.Y, 2.2f);
                FaceFront(match.Level.World(station.X, station.Y), 2f);
                yield return Frames(20);
                Debug.Log($"[ScreenshotTour] Eye height {origin.Camera.transform.position.y:0.00} m");
                yield return Shot("5-task-console");

                var zombie = engine.Players.FirstOrDefault(p => p != local && p.Role == Role.Zombie);
                if (zombie != null)
                {
                    Stand(zombie.X, zombie.Y, 2.4f);
                    zombie.Facing = Math.Atan2(local.Y - zombie.Y, local.X - zombie.X);
                    yield return new WaitForSeconds(0.8f);
                    yield return Shot("6-zombie");
                    Stand(zombie.X, zombie.Y, 1.6f);
                    zombie.Facing = Math.Atan2(local.Y - zombie.Y, local.X - zombie.X);
                    yield return new WaitForSeconds(0.8f);
                    yield return Shot("6b-zombie-close");
                    yield return FaceShot(zombie.Name, "6b-zombie-face");
                }

                var survivor = engine.Players.FirstOrDefault(p => p != local && p.Role == Role.Survivor);
                if (survivor != null)
                {
                    Stand(survivor.X, survivor.Y, 2.4f);
                    survivor.Facing = Math.Atan2(local.Y - survivor.Y, local.X - survivor.X);
                    yield return new WaitForSeconds(0.8f);
                    yield return Shot("7-survivor");
                    Stand(survivor.X, survivor.Y, 1.6f);
                    survivor.Facing = Math.Atan2(local.Y - survivor.Y, local.X - survivor.X);
                    yield return new WaitForSeconds(0.8f);
                    yield return Shot("7b-survivor-close");
                    // Their flashlight from the side: turned a quarter away.
                    survivor.Facing += 1.1;
                    yield return new WaitForSeconds(0.8f);
                    yield return Shot("7b2-survivor-flashlight");
                    survivor.Facing -= 1.1;
                    yield return FaceShot(survivor.Name, "7b-survivor-face");

                    // Bitten: down on the knees while frozen, then back on the feet as a zombie.
                    Stand(survivor.X, survivor.Y, 2.4f);
                    survivor.Role = Role.Zombie;
                    survivor.InfectedAt = engine.Now;
                    yield return new WaitForSeconds(0.8f);
                    Posture(survivor.Name, "bitten");
                    yield return Shot("7c-bitten-down");
                    // Halfway through the freeze they are halfway to a zombie.
                    survivor.InfectedAt = engine.Now - engine.R.INFECT_FREEZE_MS * 0.55;
                    yield return new WaitForSeconds(0.4f);
                    yield return FaceShot(survivor.Name, "7c2-turning-face");
                    survivor.InfectedAt = engine.Now - engine.R.INFECT_FREEZE_MS - 1;
                    yield return new WaitForSeconds(0.8f);
                    Posture(survivor.Name, "turned");
                    yield return Shot("7d-turned-up");
                    yield return BiteShot(survivor.Name, "7f-bite-close");

                    // Healed by a doctor: the bite stays as a scar.
                    survivor.Role = Role.Survivor;
                    survivor.InfectedAt = null;
                    Stand(survivor.X, survivor.Y, 1.6f);
                    survivor.Facing = Math.Atan2(local.Y - survivor.Y, local.X - survivor.X);
                    yield return new WaitForSeconds(1.2f);
                    yield return FaceShot(survivor.Name, "7d2-curing-face");
                    yield return new WaitForSeconds(2.5f);
                    yield return Shot("7e-healed-scar");
                    yield return BiteShot(survivor.Name, "7g-scar-close");

                    // The bite itself, held at the moment the teeth are open and again closed: watched, suffered and given.
                    var biter = engine.Players.FirstOrDefault(p => p != local && p.Role == Role.Zombie);
                    if (biter != null)
                    {
                        Stand(survivor.X, survivor.Y, 2.1f);
                        // The two stand side on to the camera.
                        var toCamera = Math.Atan2(local.Y - survivor.Y, local.X - survivor.X);
                        var beside = toCamera + Math.PI / 2;
                        var home = (X: biter.X, Y: biter.Y);
                        biter.X = survivor.X + Math.Cos(beside) * engine.R.TILE * 0.35;
                        biter.Y = survivor.Y + Math.Sin(beside) * engine.R.TILE * 0.35;
                        biter.Facing = beside + Math.PI;
                        survivor.Facing = beside - 0.6;
                        survivor.Role = Role.Zombie;
                        survivor.InfectedAt = engine.Now;
                        survivor.InfectedBy = biter.Id;
                        yield return new WaitForSeconds(0.6f);
                        match.Bites.Hold = 0.7f;
                        match.PreviewBite(biter.Id, survivor.Id);
                        yield return new WaitForSeconds(1f);
                        yield return Shot("7h-bite-watched");
                        match.Bites.Hold = BiteScene.Length;
                        yield return Frames(5);

                        // Who bites or is bitten sees it as a zombie does.
                        local.Role = Role.Zombie;
                        Stand(biter.X, biter.Y, 1.6f);
                        match.Bites.Hold = 0.54f;
                        match.PreviewBite(biter.Id, local.Id);
                        yield return new WaitForSeconds(0.9f);
                        yield return Shot("7i-bitten-me-open");
                        match.Bites.Hold = 0.9f;
                        yield return new WaitForSeconds(0.6f);
                        yield return Shot("7j-bitten-me-shut");
                        match.Bites.Hold = BiteScene.Length;
                        yield return Frames(5);

                        Stand(survivor.X, survivor.Y, 1.6f);
                        match.Bites.Hold = 0.54f;
                        match.PreviewBite(local.Id, survivor.Id);
                        yield return new WaitForSeconds(0.9f);
                        yield return Shot("7k-my-bite-open");
                        match.Bites.Hold = 0.9f;
                        yield return new WaitForSeconds(0.6f);
                        yield return Shot("7l-my-bite-shut");
                        match.Bites.Hold = BiteScene.Length;
                        yield return Frames(5);
                        match.Bites.Hold = null;
                        local.Role = Role.Survivor;

                        survivor.Role = Role.Survivor;
                        survivor.InfectedAt = null;
                        survivor.InfectedBy = null;
                        biter.X = home.X;
                        biter.Y = home.Y;
                    }
                }

                // Close to damaged walls, seen at an angle so the depth shows.
                var damage = match.Level.Root.GetComponentsInChildren<Transform>(true);
                foreach (var wanted in new[] { "crack_a", "wall_hole", "tile_broken" })
                {
                    var found = damage.FirstOrDefault(t => t.name.StartsWith(wanted));
                    if (found == null) { Debug.Log($"[ScreenshotTour] no {wanted} on this map"); continue; }
                    yield return CloseUp(found.position, found.position + found.forward * 0.8f + found.right * 0.35f, 45, "wall-" + wanted);
                }

                // Every task panel, and the wires really played with the mouse.
                local.Role = Role.Survivor;
                // A mouse of the tour's own: the real one is switched off, so moving it cannot spoil the test.
                foreach (var real in InputSystem.devices.OfType<Mouse>().Where(m => m.native).ToList()) InputSystem.DisableDevice(real);
                var mouse = InputSystem.AddDevice<Mouse>();
                mouse.MakeCurrent();
                foreach (var group in engine.Stations.GroupBy(s => s.Type))
                {
                    var s = group.First();
                    Stand(s.X, s.Y, 0.9f);
                    local.X = s.X;
                    local.Y = s.Y + engine.R.TASK_USE_RANGE * 0.6;
                    FaceFront(match.Level.World(s.X, s.Y), 1.4f);
                    local.CompletedStations.Remove(s.Index);
                    match.OpenTask(s);
                    yield return Frames(15);
                    Debug.Log($"[ScreenshotTour] Task panel {s.Type} open: {match.Panel != null}, usable {engine.UsableStation()?.Index} wanted {s.Index}, frozen {engine.IsFrozen(local)}");
                    yield return Shot("task-" + s.Type);
                    if (match.Panel?.Game is ZombieTag.Play.WiresGame wires)
                    {
                        for (int c = 0; c < 4 && match.Panel != null; c++)
                        {
                            yield return Drag(mouse, wires.Plug(c), wires.Socket(c));
                            if (c == 1) yield return Shot("task-wires-half");
                        }
                        Debug.Log($"[ScreenshotTour] Wires played with the mouse, completed: {local.CompletedStations.Contains(s.Index)}");
                    }
                    match.CloseTask();
                }

                var open = engine.Grid.TileCenter(30, 34);
                Stand(open.X, open.Y, 5f);
                match.Frozen = false; // the keys only act in a running match
                yield return Frames(3);
                // The player's own body and hands, as a survivor with every zombie sent far away.
                var exile = engine.Grid.TileCenter(3, 3);
                foreach (var z in engine.Players.Where(p => p != local && p.Role == Role.Zombie))
                {
                    z.X = exile.X;
                    z.Y = exile.Y;
                }
                local.Role = Role.Survivor;
                local.InfectedAt = null;
                yield return new WaitForSeconds(0.5f);
                yield return Shot("hands-flashlight");
                var eyes = Camera.main.transform;
                var lookAhead = eyes.localRotation;
                match.PreviewClench = 1;
                yield return new WaitForSeconds(0.4f);
                yield return Shot("hands-fists");
                match.PreviewClench = 0;
                eyes.localRotation = Quaternion.Euler(68, 0, 0);
                yield return new WaitForSeconds(0.4f);
                yield return Shot("body-look-down");
                eyes.localRotation = lookAhead;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.G));
                yield return new WaitForSeconds(0.3f);
                yield return Shot("stone-in-hand");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return new WaitForSeconds(0.15f);
                yield return Shot("stone-flying");
                match.Frozen = true;
                Debug.Log($"[ScreenshotTour] Stone thrown with G: {local.StoneUsed}");
                if (local.Noise != null)
                {
                    var hit = match.Level.World(local.Noise.X, local.Noise.Y);
                    var back = match.Level.World(local.X, local.Y) - hit;
                    back = new Vector3(back.x, 0, back.z).normalized;
                    yield return new WaitForSeconds(0.45f);
                    yield return CloseUp(hit + Vector3.up * 0.15f, hit + back * 1.8f + Vector3.up * 1.2f, 50, "stone-burst");
                    // Long after: the noise is over, the chips and powder are still there and dust still lifts off.
                    engine.Now += engine.R.NOISE_MS;
                    yield return new WaitForSeconds(6f);
                    yield return CloseUp(hit + Vector3.up * 0.2f, hit + back * 1.4f + Vector3.up * 1.1f, 50, "stone-chips-later");
                }

                // The slow spill.
                var spill = engine.Grid.TileCenter(30, 14);
                Stand(spill.X, spill.Y, 4.5f);
                yield return new WaitForSeconds(1f);
                yield return Shot("sludge");
                var pool = match.Level.World(spill.X, spill.Y);
                yield return CloseUp(pool, pool + new Vector3(0.2f, 1.1f, -1.5f), 55, "sludge-close");

                // As a zombie: survivors it hears give off waves in the air.
                var heard = engine.Players.FirstOrDefault(p => p != local && p.Role == Role.Survivor);
                if (heard != null)
                {
                    local.Role = Role.Zombie;
                    var spot = engine.Grid.TileCenter(30, 34);
                    heard.X = spot.X;
                    heard.Y = spot.Y;
                    Stand(heard.X, heard.Y, 4f);
                    yield return new WaitForSeconds(0.5f);
                    Debug.Log($"[ScreenshotTour] Survivors the zombie hears: {engine.HeardSurvivors(local).Count()}");
                    yield return Shot("noise-waves");

                    // A survivor and a stone noise side by side: the zombie must see the same thing.
                    double dx = local.X - spot.X, dy = local.Y - spot.Y, away = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
                    double sideX = -dy / away * engine.R.TILE * 0.8, sideY = dx / away * engine.R.TILE * 0.8;
                    heard.X = spot.X - sideX;
                    heard.Y = spot.Y - sideY;
                    var before = local.Noise;
                    local.Noise = new Noise { X = spot.X + sideX, Y = spot.Y + sideY, At = engine.Now, Until = engine.Now + engine.R.NOISE_MS };
                    yield return new WaitForSeconds(0.5f);
                    yield return Shot("noise-same");
                    local.Noise = before;

                    // The same noise from behind a wall: it stops there and marks the near side.
                    if (BehindWall(out var near, out var far))
                    {
                        Debug.Log($"[ScreenshotTour] Wall between {near} and {far}");
                        heard.X = far.X;
                        heard.Y = far.Y;
                        local.X = near.X;
                        local.Y = near.Y;
                        Look(match.Level.World(far.X, far.Y));
                        yield return new WaitForSeconds(0.5f);
                        Debug.Log($"[ScreenshotTour] Behind a wall, heard: {engine.HeardSurvivors(local).Count()}");
                        yield return Shot("noise-wall-mark");
                        yield return new WaitForSeconds(0.4f);
                        yield return Shot("noise-wall-mark-2");

                        // And on the side of the noise: the waves pressed against the wall.
                        foreach (var (sx, sy) in new[] { (1, 1), (-1, 1), (1, -1), (-1, -1), (2, 0), (-2, 0), (0, 2), (0, -2), (1, 0), (-1, 0) })
                        {
                            int tx = engine.Grid.ToTile(far.X) + sx, ty = engine.Grid.ToTile(far.Y) + sy;
                            var tile = engine.Grid.TileAt(tx, ty);
                            if (tile == T.WALL || Grid.IsSolid(tile)) continue;
                            var side = engine.Grid.TileCenter(tx, ty);
                            local.X = side.X;
                            local.Y = side.Y;
                            break;
                        }
                        Look(match.Level.World(far.X, far.Y));
                        yield return new WaitForSeconds(0.5f);
                        yield return Shot("noise-stopped");
                    }
                    local.Role = Role.Survivor;
                }

                // Furniture is solid; a survivor in mid jump over a low piece.
                var low = engine.Grid.Obstacles.Where(o => o.Low)
                    .OrderByDescending(o => (o.MaxX - o.MinX) * (o.MaxY - o.MinY)).First();
                double lx = (low.MinX + low.MaxX) / 2, ly = (low.MinY + low.MaxY) / 2;
                Stand(lx, ly, 2.8f);
                var jumper = engine.Players.First(p => p != local && p.Role == Role.Survivor);
                jumper.X = lx;
                jumper.Y = ly;
                jumper.RespawnUntil = 0;
                jumper.ClearEffects();
                yield return Frames(20);
                jumper.JumpUntil = engine.Now + engine.R.JUMP_MS * 0.6;
                yield return Frames(2);
                yield return Shot("jump-over");

                // Long view down a hall.
                Stand(engine.Grid.TileCenter(30, 34).X, engine.Grid.TileCenter(30, 34).Y, 5f);
                yield return Frames(20);
                yield return Shot("8-hall");

                // Top-down overview of the whole map: no fog or ceiling, soft overhead light, orthographic camera.
                RenderSettings.fog = false;
                RenderSettings.ambientLight = new Color(0.5f, 0.5f, 0.5f);
                match.enabled = false;
                match.Level.Ceiling.gameObject.SetActive(false);
                foreach (var t in match.Level.Root.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Lamps") t.gameObject.SetActive(false);
                var hud = GameObject.Find("HUD");
                if (hud != null) hud.SetActive(false);
                var sun = new GameObject("Overview Light").AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.intensity = 0.8f;
                sun.transform.rotation = Quaternion.Euler(60, 30, 0);
                origin.Camera.gameObject.SetActive(false);
                var cam = new GameObject("Overview Camera").AddComponent<Camera>();
                var size = match.Level.WorldSize;
                cam.orthographic = true;
                cam.orthographicSize = Mathf.Max(size.y / 2, size.x / 2 / cam.aspect) * 1.03f;
                cam.transform.position = new Vector3(size.x / 2, 60, size.y / 2);
                cam.transform.rotation = Quaternion.Euler(90, 0, 0);
                cam.farClipPlane = 200;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
                yield return Frames(10);
                yield return Shot("9-map-overview", true); // flipped so row 0 is on top, like the regular game's 2D map

                // Other maps than the hospital, as chosen on the map screen: a view in a room of each.
                foreach (var id in new[] { "base", "city", "bunker", "arcade", "cabins", "mansion", "hotel", "farm", "mine", "swamp", "office", "subway", "ship", "stadium", "factory", "sewer", "airport", "campus" })
                {
                    MatchChoice.MapId = id;
                    SceneManager.LoadScene("Run");
                    yield return new WaitForSeconds(1.2f);
                    match = FindAnyObjectByType<MatchRunner>();
                    origin = FindAnyObjectByType<XROrigin>();
                    match.Frozen = true;
                    match.Engine.Local.Role = Role.Survivor; // roles are dealt at random: show the true colors
                    var at = match.Engine.Stations[0];
                    Stand(at.X, at.Y, 4f);
                    yield return new WaitForSeconds(1.5f);
                    Debug.Log($"[ScreenshotTour] Map {match.Engine.Grid.Map.Id}: {match.Engine.Stations.Count} tasks, {match.Engine.Grid.Obstacles.Count} pieces of furniture");
                    yield return Shot("10-map-" + id);
                    // The theme's own art: a stretch of wall, a crate tile and some of what stands around.
                    var grid = match.Engine.Grid;
                    double tile = match.Engine.R.TILE;
                    var views = new List<(string Name, double X, double Y, float Meters)>();
                    for (int y = 1; y < grid.Map.Height - 4 && views.Count == 0; y++)
                        for (int x = 4; x < grid.Map.Width - 4 && views.Count == 0; x++)
                        {
                            var shops = true;
                            for (int i = -2; i <= 2; i++)
                                shops &= grid.TileAt(x + i, y - 1) == T.WALL && grid.TileAt(x + i, y) == T.FLOOR
                                    && grid.TileAt(x + i, y + 3) == T.FLOOR;
                            if (shops) views.Add(("walls", (x + 0.5) * tile, (y + 0.3) * tile, 4.2f));
                        }
                    for (int y = 0; y < grid.Map.Height && views.Count < 2; y++)
                        for (int x = 0; x < grid.Map.Width && views.Count < 2; x++)
                            if (grid.TileAt(x, y) == T.CRATE) views.Add(("boxes", (x + 0.5) * tile, (y + 0.5) * tile, 3.2f));
                    var pieces = grid.Obstacles;
                    for (int i = 0; i < 4; i++)
                    {
                        var piece = pieces[(i * pieces.Count / 4 + 3) % pieces.Count];
                        views.Add(("prop" + i, (piece.MinX + piece.MaxX) / 2, (piece.MinY + piece.MaxY) / 2, 2.4f));
                    }
                    foreach (var view in views)
                    {
                        Stand(view.X, view.Y, view.Meters);
                        yield return new WaitForSeconds(0.8f);
                        yield return Shot("10-" + id + "-" + view.Name);
                    }
                    if (match.Level.OpenSky)
                    {
                        Stand(at.X, at.Y, 4f);
                        var level = origin.Camera.transform.rotation;
                        origin.Camera.transform.rotation = Quaternion.Euler(-25, level.eulerAngles.y, 0);
                        yield return new WaitForSeconds(0.5f);
                        yield return Shot("10-" + id + "-sky");
                    }
                }
                yield return Courses();
                MatchChoice.MapId = "hospital";
                MatchChoice.Mode = "classic";
                yield return Results();

                Debug.Log($"[ScreenshotTour] Saved to {dir}");
                Application.Quit();
            }

            /** The 5 obstacle courses: the HUD, each kind of trap, and one run to the finish and its results. */
            IEnumerator Courses()
            {
                var saved = PlayerPrefs.GetString(ProfileStore.Key, "");
                MatchChoice.Mode = "obstacle";
                foreach (var id in new[] { "rookie", "saw", "snake", "marsh", "gauntlet" })
                {
                    MatchChoice.MapId = "obstacle_" + id;
                    SceneManager.LoadScene("Run");
                    yield return new WaitForSeconds(5f);
                    match = FindAnyObjectByType<MatchRunner>();
                    origin = FindAnyObjectByType<XROrigin>();
                    var engine = match.Engine;
                    var grid = engine.Grid;
                    Debug.Log($"[ScreenshotTour] Course {grid.Map.Id}: {engine.Mode}, {grid.Saws().Count()} saws");
                    yield return Shot("13-" + id + "-start");
                    match.Frozen = true;
                    (double X, double Y)? Find(int code)
                    {
                        for (int y = 0; y < grid.Map.Height; y++)
                            for (int x = 0; x < grid.Map.Width; x++)
                                if (grid.TileAt(x, y) == code) { var c = grid.TileCenter(x, y); return (c.X, c.Y); }
                        return null;
                    }
                    var saw = grid.Saws().Select(w => ((double X, double Y)?)(w.OriginX, w.Y)).FirstOrDefault();
                    foreach (var (name, at) in new[] { ("spikes", Find(T.HAZARD)), ("saws", saw), ("checkpoint", Find(T.CHECKPOINT)), ("finish", Find(T.FINISH)) })
                    {
                        if (at == null) continue;
                        Stand(at.Value.X, at.Value.Y, 3.6f);
                        yield return new WaitForSeconds(0.8f);
                        yield return Shot("13-" + id + "-" + name);
                    }
                    if (id != "rookie") continue;

                    // Step on a checkpoint, then on the finish line: the engine does the rest.
                    foreach (var code in new[] { T.CHECKPOINT, T.FINISH })
                    {
                        var at = Find(code).Value;
                        engine.Local.X = at.X;
                        engine.Local.Y = at.Y;
                        match.Frozen = false;
                        yield return new WaitForSeconds(0.4f);
                        yield return Shot("14-" + (code == T.FINISH ? "finished" : "reached"));
                    }
                    yield return new WaitForSeconds(3.5f);
                    var menu = FindAnyObjectByType<MenuBootstrap>();
                    Debug.Log($"[ScreenshotTour] After the course the page is {menu?.Current}, best {ProfileStore.Current["bestObstacleTimes"]}");
                    yield return Shot("14b-course-results");
                    menu.PressByName("again");
                    yield return Frames(15);
                    yield return Shot("14c-course-again");
                }
                if (saved.Length > 0) ProfileStore.Save(JObject.Parse(saved));
            }

            static IEnumerator Keys(Keyboard keyboard, params Key[] keys)
            {
                foreach (var key in keys)
                {
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
                    yield return Frames(3);
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    yield return Frames(3);
                }
            }

            /** Two open tiles with a wall between them, the one nearest the middle of the map. */
            bool BehindWall(out (double X, double Y) near, out (double X, double Y) far)
            {
                var grid = match.Engine.Grid;
                var size = match.Level.WorldSize / LevelBuilder.MetersPerTile;
                bool Open(int x, int y) => grid.TileAt(x, y) != T.WALL && !Grid.IsSolid(grid.TileAt(x, y));
                near = far = default;
                float best = float.MaxValue;
                for (int y = 2; y < size.y - 2; y++)
                    for (int x = 2; x < size.x - 2; x++)
                        foreach (var (ax, ay) in new[] { (0, 1), (1, 0), (0, -1), (-1, 0) }) // from the viewer into the wall
                        {
                            if (grid.TileAt(x, y) != T.WALL || !Open(x - ax, y - ay) || !Open(x - 2 * ax, y - 2 * ay)) continue;
                            // The wall may be a few tiles thick; the noise is on the first open tile past it.
                            int thick = 1;
                            while (thick < 4 && grid.TileAt(x + thick * ax, y + thick * ay) == T.WALL) thick++;
                            if (!Open(x + thick * ax, y + thick * ay)) continue;
                            // Wide enough to see: wall on both sides of the middle.
                            if (grid.TileAt(x + ay, y + ax) != T.WALL || grid.TileAt(x - ay, y - ax) != T.WALL) continue;
                            var score = Vector2.Distance(new Vector2(x, y), size / 2) + 20 * thick;
                            if (score >= best) continue;
                            best = score;
                            var from = grid.TileCenter(x - 2 * ax, y - 2 * ay);
                            var to = grid.TileCenter(x + thick * ax, y + thick * ay);
                            near = (from.X, from.Y);
                            far = (to.X, to.Y);
                        }
                return best < float.MaxValue;
            }

            void Look(Vector3 point)
            {
                var head = origin.Camera.transform;
                var from = match.Level.World(match.Engine.Local.X, match.Engine.Local.Y);
                origin.transform.rotation = Quaternion.identity;
                head.localRotation = Quaternion.Euler(8, 0, 0);
                origin.transform.rotation = Quaternion.LookRotation(new Vector3(point.x - from.x, 0, point.z - from.z));
                // The view does not follow a player who cannot move, so carry it there.
                var shift = from - head.position;
                shift.y = 0;
                origin.transform.position += shift;
            }

            /** Puts the local player `meters` away from a point, with a clear view of it, and turns the view to it. */
            void Stand(double x, double y, float meters)
            {
                var engine = match.Engine;
                var local = engine.Local;
                var d = meters / LevelBuilder.MetersPerTile * engine.R.TILE;
                double bx = x, by = y + d, best = -1;
                for (int i = 0; i < 16; i++)
                {
                    var a = i * Math.PI / 8;
                    double px = x, py = y, reach = 0;
                    for (double r = 8; r <= d; r += 8)
                    {
                        var nx = x + Math.Cos(a) * r;
                        var ny = y + Math.Sin(a) * r;
                        var tile = engine.Grid.TileAt(engine.Grid.ToTile(nx), engine.Grid.ToTile(ny));
                        if (tile == T.WALL || (r > engine.R.TILE && Grid.IsSolid(tile))) break;
                        if (!Grid.IsSolid(tile)) { px = nx; py = ny; reach = r; }
                    }
                    if (reach > best) { best = reach; bx = px; by = py; }
                }
                local.X = bx;
                local.Y = by;
                var from = match.Level.World(bx, by);
                var to = match.Level.World(x, y) - from;
                var head = origin.Camera.transform;
                origin.transform.rotation = Quaternion.identity;
                head.localRotation = Quaternion.Euler(8, 0, 0);
                origin.transform.rotation = Quaternion.LookRotation(new Vector3(to.x, 0, to.z));
                var offset = head.position - origin.transform.position;
                origin.transform.position = new Vector3(from.x - offset.x, 0, from.z - offset.z);
            }

            /** Moves the view to the front of the console at `at`, so its screen is seen. */
            void FaceFront(Vector3 at, float meters)
            {
                var screen = match.Level.Root.GetComponentsInChildren<Transform>(true)
                    .Where(t => t.name == "console_screen").OrderBy(t => (t.position - at).sqrMagnitude).First();
                var head = origin.Camera.transform;
                head.localRotation = Quaternion.Euler(14, 0, 0);
                origin.transform.rotation = Quaternion.LookRotation(-screen.forward);
                var offset = head.position - origin.transform.position;
                var from = at + screen.forward * meters;
                origin.transform.position = new Vector3(from.x - offset.x, 0, from.z - offset.z);
            }

            /** Logs how high a character's head is and how far its back leans from upright. */
            static void Posture(string player, string state)
            {
                var bones = GameObject.Find("Player " + player)?.GetComponentsInChildren<Transform>();
                var hips = bones?.FirstOrDefault(t => t.name == "Hips");
                var neck = bones?.FirstOrDefault(t => t.name == "Neck");
                if (hips == null || neck == null) return;
                var root = GameObject.Find("Player " + player).transform;
                Debug.Log($"[ScreenshotTour] {state}: head {neck.position.y - root.position.y:0.00} m, back leans {Vector3.Angle(neck.position - hips.position, Vector3.up):0} degrees");
            }

            /** One mark on the editor's character, close and evenly lit. */
            IEnumerator PreviewClose(string spot, string name)
            {
                var mark = FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)
                    .FirstOrDefault(r => r.enabled && r.name == spot);
                if (mark == null) { Debug.Log($"[ScreenshotTour] {name}: no {spot}"); yield break; }
                var at = mark.bounds.center;
                var root = mark.transform.root;
                var outward = at - root.position;
                outward.y = 0;
                var close = new GameObject("CloseUpCamera").AddComponent<Camera>();
                close.depth = 50;
                close.nearClipPlane = 0.02f;
                close.fieldOfView = 24;
                close.clearFlags = CameraClearFlags.SolidColor;
                close.backgroundColor = Color.black;
                close.transform.position = at + (outward.normalized + root.forward).normalized * 0.55f + Vector3.up * 0.04f;
                close.transform.rotation = Quaternion.LookRotation(at - close.transform.position);
                var lamp = close.gameObject.AddComponent<Light>();
                lamp.type = LightType.Point;
                lamp.range = 3;
                lamp.intensity = 0.5f;
                yield return Frames(10);
                yield return Shot(name);
                Destroy(close.gameObject);
                yield return Frames(3);
            }

            /** The bite mark of one character from close up. */
            IEnumerator BiteShot(string player, string name)
            {
                var root = GameObject.Find("Player " + player)?.transform;
                var mark = root == null ? null : root.GetComponentsInChildren<SkinnedMeshRenderer>()
                    .FirstOrDefault(r => r.enabled && r.name.StartsWith("Bite_"));
                if (mark == null) { Debug.Log($"[ScreenshotTour] {name}: no bite mark on {player}"); yield break; }
                Debug.Log($"[ScreenshotTour] {name}: {mark.name}");
                var at = mark.bounds.center;
                var outward = at - root.position;
                outward.y = 0;
                var front = mark.name.Contains("Back") ? -root.forward : root.forward;
                yield return CloseUp(at, at + (outward.normalized + front).normalized * 0.65f, 28, name);
            }

            IEnumerator CloseUp(Vector3 at, Vector3 from, float fov, string name)
            {
                var camera = origin.Camera;
                var before = camera.fieldOfView;
                var home = origin.transform.position;
                origin.transform.position += from - camera.transform.position;
                camera.fieldOfView = fov;
                camera.transform.rotation = Quaternion.LookRotation(at - from);
                // The flashlight would burn out anything this near.
                var lamps = camera.GetComponentsInChildren<Light>();
                foreach (var lamp in lamps) lamp.intensity *= 0.25f;
                yield return Frames(15);
                camera.transform.rotation = Quaternion.LookRotation(at - camera.transform.position);
                yield return Shot(name);
                foreach (var lamp in lamps) lamp.intensity *= 4;
                camera.fieldOfView = before;
                origin.transform.position = home;
            }

            /** A zoomed picture of one character's face, to judge the model. */
            IEnumerator FaceShot(string player, string name)
            {
                var bone = GameObject.Find("Player " + player)?.GetComponentsInChildren<Transform>()
                    .FirstOrDefault(t => t.name == "Head");
                if (bone == null) yield break;
                var camera = origin.Camera;
                var fov = camera.fieldOfView;
                camera.fieldOfView = 16;
                yield return Frames(5);
                camera.transform.rotation = Quaternion.LookRotation(bone.position + Vector3.up * 0.08f - camera.transform.position);
                yield return Shot(name);
                camera.fieldOfView = fov;
            }

            IEnumerator Drag(Mouse mouse, Vector2 from, Vector2 to)
            {
                for (int i = -1; i <= 7; i++)
                {
                    if (match.Panel == null) yield break;
                    var point = Vector2.Lerp(from, to, Mathf.Clamp01(i / 6f));
                    var screen = (Vector2)origin.Camera.WorldToScreenPoint(match.Panel.WorldPoint(point));
                    var state = new MouseState { position = screen };
                    if (i >= 0 && i <= 6) state = state.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left);
                    InputSystem.QueueStateEvent(mouse, state);
                    yield return Frames(3);
                }
            }

            static IEnumerator Frames(int n)
            {
                for (int i = 0; i < n; i++) yield return null;
            }

            IEnumerator Shot(string name, bool flipRows = false)
            {
                yield return new WaitForEndOfFrame();
                var tex = ScreenCapture.CaptureScreenshotAsTexture();
                if (flipRows)
                {
                    var px = tex.GetPixels32();
                    var flipped = new Color32[px.Length];
                    int w = tex.width, h = tex.height;
                    for (int y = 0; y < h; y++) Array.Copy(px, y * w, flipped, (h - 1 - y) * w, w);
                    tex.SetPixels32(flipped);
                    tex.Apply();
                }
                File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
                Destroy(tex);
            }
        }
    }
}
