// Screenshot tour for reviews and reference images: start the player with  -zt-shots <folder>
// and it saves the menu, the role reveal, views from inside a running match and a top-down overview, then quits.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using ZombieTag.Core;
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
            public string dir;
            MatchRunner match;
            XROrigin origin;

            IEnumerator Start()
            {
                Directory.CreateDirectory(dir);
                yield return Frames(60);
                yield return Shot("1-menu");

                // Enter the match the way a player on a PC does, so the input path is checked too.
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                var keyboard = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
                InputSystem.EnableDevice(keyboard); // a window without focus has its keyboard switched off
                yield return Frames(5);

                // The character editor, used with the keys: open it, change a few things, try a bite, close it.
                var chosen = PlayerPrefs.GetString(AvatarLook.SaveKey, "");
                PlayerPrefs.DeleteKey(AvatarLook.SaveKey);
                yield return Keys(keyboard, Key.RightArrow, Key.Space);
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
                yield return Keys(keyboard, Key.DownArrow, Key.Space); // preview a bite
                yield return Frames(20);
                yield return Shot("1d-bitten");
                yield return PreviewClose("Bite_Neck_L", "1d-bite-close");
                yield return PreviewClose("Bite_Arm_R", "1d-bite-arm");
                yield return Keys(keyboard, Key.Space); // healed: scars
                yield return Frames(20);
                yield return Shot("1e-scar");
                yield return PreviewClose("Bite_Neck_L", "1e-scar-close");
                yield return Keys(keyboard, Key.Escape);
                yield return Frames(5);
                PlayerPrefs.SetString(AvatarLook.SaveKey, chosen);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
                yield return Frames(5);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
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
                    yield return FaceShot(survivor.Name, "7b-survivor-face");

                    // Bitten: down on the knees while frozen, then back on the feet as a zombie.
                    Stand(survivor.X, survivor.Y, 2.4f);
                    survivor.Role = Role.Zombie;
                    survivor.InfectedAt = engine.Now;
                    yield return new WaitForSeconds(0.8f);
                    Posture(survivor.Name, "bitten");
                    yield return Shot("7c-bitten-down");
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
                    yield return new WaitForSeconds(0.8f);
                    yield return Shot("7e-healed-scar");
                    yield return BiteShot(survivor.Name, "7g-scar-close");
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
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.G));
                yield return Frames(3);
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
                    local.Role = Role.Survivor;
                }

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

                Debug.Log($"[ScreenshotTour] Saved to {dir}");
                Application.Quit();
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
                    if (i >= 0 && i <= 6) state = state.WithButton(MouseButton.Left);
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
