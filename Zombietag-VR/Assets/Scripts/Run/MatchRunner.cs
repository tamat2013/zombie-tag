// Run scene: a full classic match against bots, first person. The rules are the shared engine (Scripts/Core);
// this file only turns headset input into engine input and shows, sounds and vibrates what the engine says.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using ZombieTag.Art;
using ZombieTag.Core;
using ZombieTag.Logic;
using ZombieTag.Services;
using ZombieTag.XR;

namespace ZombieTag.Run
{
    public sealed class MatchRunner : MonoBehaviour
    {
        public string mapId = "hospital";

        static readonly Color Zombie = new Color(0.6f, 1f, 0.35f), Blood = new Color(1f, 0.35f, 0.3f),
            Survivor = new Color(0.45f, 0.75f, 1f), Gold = new Color(1f, 0.82f, 0.25f), Toxic = new Color(0.5f, 1f, 0.55f);

        GameData data;
        Rules rules;
        ArtLibrary art;
        XRRig rig;
        Hud hud;
        MatchAudio sound;
        Light flashlight;
        readonly List<CharacterView> views = new List<CharacterView>();
        readonly List<Transform> rings = new List<Transform>();
        readonly Dictionary<string, Transform> beams = new Dictionary<string, Transform>();
        readonly Dictionary<string, GameObject> stones = new Dictionary<string, GameObject>();
        Material markerMat, ringBlue, ringGold, beamMat;
        Mesh ringMesh;
        InputAction move, turn, back, use, stone, again;
        InputAction[] abilityKeys;

        public GameEngine Engine { get; private set; }
        public LevelBuilder Level { get; private set; }
        /** The screenshot tour sets this to hold the camera still. */
        public bool Frozen { get; set; }

        double clockBase;
        bool turnReady = true, over;
        Vector3 lastHead;
        double taskProgress;
        int taskStation = -1;

        // Same bookkeeping as the regular game's footsteps, heartbeat, groans and beacon.
        double walked, nextBeat, nextGroan, nextBeacon;
        Vec lastStep;
        int lastTick;
        bool foot;

        double NowMs => clockBase + Time.timeAsDouble * 1000;

        void Start()
        {
            data = SharedDataBundle.Load();
            rules = new Rules(data);
            art = ArtLibrary.Load();

            var seed = SeedFromArgs() ?? UnityEngine.Random.Range(1, int.MaxValue);
            clockBase = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - Time.timeAsDouble * 1000;
            var map = GameMap.BuiltIn(data, mapId);
            var me = MatchSetup.Entry(rules, "me", "You", false, Core.Role.Survivor, "rookie");
            var cfg = MatchSetup.Local(rules, me, "classic", map, (int)data.Num("DEFAULT_BOT_COUNT"), "normal", seed,
                NowMs + data.Num("COUNTDOWN_MS"));
            Engine = new GameEngine(rules, cfg);

            Level = new LevelBuilder(art, Engine.Grid, map);
            Level.Build();

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.008f, 0.012f, 0.014f);
            RenderSettings.ambientMode = AmbientMode.Flat;

            var local = Engine.Local;
            var start = Level.World(local.X, local.Y);
            rig = XRRig.Create(start, RenderSettings.fogColor);
            lastHead = rig.Head.transform.position;
            // Look toward the middle of the map, not into the wall behind the spawn.
            var toMiddle = new Vector3(Level.WorldSize.x / 2, 0, Level.WorldSize.y / 2) - start;
            rig.Origin.transform.rotation = Quaternion.Euler(0, Mathf.Round(Quaternion.LookRotation(toMiddle).eulerAngles.y / 90) * 90, 0);
            lastStep = new Vec(local.X, local.Y);

            PostProcessing();
            flashlight = Flashlight(XRRig.HeadsetActive ? rig.Right : rig.Head.transform);

            var xray = Resources.Load<Shader>("Art/XRay");
            markerMat = Overlay(xray, new Color(1f, 0.25f, 0.2f, 0.35f));
            ringBlue = Overlay(xray, new Color(0.3f, 0.65f, 1f, 0.55f));
            ringGold = Overlay(xray, new Color(1f, 0.78f, 0.2f, 0.6f));
            beamMat = Overlay(xray, new Color(0.3f, 0.7f, 1f, 0.3f));
            ringMesh = RingMesh(0.75f, 1f, 40);

            var actors = new GameObject("Players").transform;
            foreach (var p in Engine.Players)
                if (p != local) views.Add(new CharacterView(art, actors, data, p, markerMat));

            hud = new Hud(rig.Head);
            sound = new MatchAudio();
            Bind();
        }

        static long? SeedFromArgs()
        {
            var args = Environment.GetCommandLineArgs();
            var i = Array.IndexOf(args, "-zt-seed");
            return i >= 0 && i + 1 < args.Length && long.TryParse(args[i + 1], out var s) ? s : (long?)null;
        }

        void Bind()
        {
            const string left = "<XRController>{LeftHand}/", right = "<XRController>{RightHand}/";
            move = XRRig.Input("move", InputActionType.Value, left + "{Primary2DAxis}", "<Gamepad>/leftStick");
            move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s").With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            turn = XRRig.Input("turn", InputActionType.Value, right + "{Primary2DAxis}", "<Gamepad>/rightStick");
            turn.AddCompositeBinding("2DVector").With("Left", "<Keyboard>/q").With("Right", "<Keyboard>/e");
            back = XRRig.Input("back", InputActionType.Button, left + "menu", "<Keyboard>/escape", "<Gamepad>/start");
            use = XRRig.Input("use", InputActionType.Button, right + "{TriggerButton}", "<Keyboard>/f", "<Gamepad>/buttonWest");
            stone = XRRig.Input("stone", InputActionType.Button, left + "{PrimaryButton}", "<Keyboard>/g", "<Gamepad>/buttonNorth");
            again = XRRig.Input("again", InputActionType.Button, right + "{TriggerButton}", "<Keyboard>/enter", "<Keyboard>/space", "<Gamepad>/buttonSouth");
            abilityKeys = new[]
            {
                XRRig.Input("ability1", InputActionType.Button, right + "{PrimaryButton}", "<Keyboard>/1", "<Gamepad>/buttonSouth"),
                XRRig.Input("ability2", InputActionType.Button, right + "{SecondaryButton}", "<Keyboard>/2", "<Gamepad>/buttonEast"),
                XRRig.Input("ability3", InputActionType.Button, right + "{GripButton}", "<Keyboard>/3", "<Gamepad>/rightShoulder"),
            };
        }

        void OnDestroy()
        {
            foreach (var a in new[] { move, turn, back, use, stone, again }.Concat(abilityKeys ?? new InputAction[0])) a?.Dispose();
        }

        // ---- Frame -----------------------------------------------------------------------------------

        void Update()
        {
            if (back.WasPressedThisFrame()) { SceneManager.LoadScene("Menu"); return; }
            var local = Engine.Local;
            var now = NowMs;
            Turn();

            if (!Frozen && now >= Engine.StartTime)
            {
                var input = RoomScale(local);
                var before = new Vec(local.X, local.Y);
                Engine.Update(now, input);
                Follow(local, before);
                foreach (var e in Engine.DrainEvents()) Handle(e);
                if (!Engine.Ended)
                {
                    Actions(local);
                    Ambient(local, now);
                }
                else if (!over) Finish(local);
                else if (again.WasPressedThisFrame()) { SceneManager.LoadScene("Run"); return; }
            }
            else if (Frozen) Engine.Now = Math.Max(Engine.Now, Math.Min(now, Engine.Now + 16));

            Show(local, now);
        }

        void Turn()
        {
            var t = turn.ReadValue<Vector2>().x;
            if (turnReady && Mathf.Abs(t) > 0.7f)
            {
                rig.Origin.RotateAroundCameraUsingOriginUp(45f * Mathf.Sign(t));
                lastHead = rig.Head.transform.position;
                turnReady = false;
            }
            else if (Mathf.Abs(t) < 0.3f) turnReady = true;
        }

        /** Applies real steps to the engine position and returns the stick as a map direction. */
        Vec RoomScale(EnginePlayer local)
        {
            var head = rig.Head.transform;
            if (Engine.CanMove(local))
            {
                var real = head.position - lastHead;
                var px = rules.TILE / LevelBuilder.MetersPerTile;
                if (real.sqrMagnitude < 0.25f) Engine.Grid.MoveWithCollision(ref local.X, ref local.Y, real.x * px, real.z * px);
            }
            var stick = move.ReadValue<Vector2>();
            if (stick.sqrMagnitude < 0.02f) return new Vec(0, 0);
            var fwd = Flat(head.forward);
            var dir = Vector3.ClampMagnitude(fwd * stick.y + new Vector3(fwd.z, 0, -fwd.x) * stick.x, 1f);
            return new Vec(dir.x, dir.z);
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0;
            return v.sqrMagnitude < 0.0001f ? Vector3.forward : v.normalized;
        }

        /** Keeps the view over the player the engine moved. While frozen or busy, real head movement stays free. */
        void Follow(EnginePlayer local, Vec before)
        {
            var origin = rig.Origin.transform;
            var head = rig.Head.transform;
            Vector3 delta;
            if (Engine.CanMove(local)) delta = Level.World(local.X, local.Y) - head.position;
            else delta = Level.World(local.X, local.Y) - Level.World(before.X, before.Y);
            delta.y = 0;
            origin.position += delta;
            lastHead = head.position;
        }

        double HeadFacing()
        {
            var f = Flat(rig.Head.transform.forward);
            return Math.Atan2(f.z, f.x);
        }

        void Actions(EnginePlayer local)
        {
            var loadout = AbilityManager.Available(local);
            for (int i = 0; i < abilityKeys.Length && i < loadout.Count; i++)
                if (abilityKeys[i].WasPressedThisFrame())
                {
                    local.Facing = HeadFacing();
                    var id = loadout[i];
                    if (Engine.UseAbility(id))
                    {
                        sound.Play(id == "roar" || id == "howl" ? "groan" : "ability");
                        Haptic(0.4f, 0.1f);
                    }
                }
            if (stone.WasPressedThisFrame() && Engine.CanThrowStone(local)) Engine.ThrowStone(local, HeadFacing());

            // Tasks: hold the button next to a console. (The five mini-games of the regular game are not ported yet.)
            var station = Engine.IsFrozen(local) ? null : Engine.UsableStation();
            if (station != null && use.IsPressed())
            {
                if (taskStation != station.Index) { taskStation = station.Index; taskProgress = 0; }
                Engine.SetInTask(true);
                taskProgress += Time.deltaTime * local.Mods.Task / rules.TaskDurationSec[station.Type];
                if (taskProgress >= 1)
                {
                    Engine.CompleteTask(local, station.Index);
                    Level.SetDone(station.Index);
                    Engine.SetInTask(false);
                    taskStation = -1;
                    taskProgress = 0;
                }
            }
            else
            {
                if (local.InTask) Engine.SetInTask(false);
                taskStation = -1;
                taskProgress = 0;
            }
        }

        // ---- Events ----------------------------------------------------------------------------------

        /** A UI string of the regular game (same English keys, {1} placeholders). */
        string T(string key, params object[] args)
        {
            var text = data.Strings["en"].TryGetValue(key, out var v) ? v : key;
            for (int i = 0; i < args.Length; i++) text = text.Replace("{" + (i + 1) + "}", Convert.ToString(args[i]));
            return text;
        }

        string NameOf(string id) => id != null ? Engine.GetPlayer(id)?.Name ?? "???" : "Trap";

        Vector3 PositionOf(EnginePlayer p) => Level.World(p.X, p.Y, 1.4f);

        static double Distance(EnginePlayer a, double x, double y) => JsMath.Hypot(a.X - x, a.Y - y);

        void SoundAt(string id, string playerId, double range = 700)
        {
            var local = Engine.Local;
            var p = playerId != null ? Engine.GetPlayer(playerId) : null;
            if (p != null) sound.At(id, PositionOf(p), SoundSettings.DistanceVolume(Distance(local, p.X, p.Y), range));
        }

        void Handle(EngineEvent e)
        {
            var local = Engine.Local;
            var me = local.Id;
            switch (e.Type)
            {
                case "infected":
                    if (e.PlayerId == me)
                    {
                        Haptic(1f, 0.5f);
                        hud.Flash(new Color(0.6f, 0, 0, 0.55f), 0.45f);
                        sound.Play("infected");
                        hud.Push(T("You were bitten! Frozen for 10 seconds – only a doctor can cure you"), Zombie);
                    }
                    else if (e.ById == me)
                    {
                        Haptic(0.7f, 0.25f);
                        sound.Play("bite");
                        hud.Push(T("You infected {1}!", NameOf(e.PlayerId)), Zombie);
                    }
                    else
                    {
                        SoundAt("bite", e.PlayerId);
                        hud.Push(T("{1} turned into a zombie", NameOf(e.PlayerId)), Blood);
                    }
                    break;
                case "cured":
                    if (e.PlayerId == me || e.ById == me)
                    {
                        sound.Play("heal");
                        Haptic(0.6f, 0.2f);
                    }
                    else SoundAt("heal", e.PlayerId);
                    if (e.PlayerId == me) hud.Push(T("Doctor {1} cured you!", NameOf(e.ById)), Survivor);
                    else if (e.ById == me) hud.Push(T("You cured {1}!", NameOf(e.PlayerId)), Survivor);
                    else hud.Push(T("{1} cured {2}", NameOf(e.ById), NameOf(e.PlayerId)), Survivor);
                    break;
                case "blocked":
                    if (e.PlayerId != me) break;
                    sound.Play("shield");
                    hud.Push(T("Tank armor blocked the infection!"), Gold);
                    break;
                case "task":
                    if (e.PlayerId != me) break;
                    Haptic(0.6f, 0.2f);
                    sound.Play("task");
                    hud.Push(T("{1} done · timer cut by {2}s", T((string)data.Tasks["tasks"][e.TaskType]["title"]), data.Num("TASK_TIME_BONUS_SEC")), Toxic);
                    break;
                case "stone":
                    var dist = Distance(local, e.X, e.Y);
                    var range = data.Num("NOISE_HEAR_RADIUS");
                    var hears = local.Role == Core.Role.Zombie && dist <= range;
                    var at = Level.World(e.X, e.Y, 0.1f);
                    if (e.PlayerId == me)
                    {
                        sound.Play("throw");
                        sound.PlayLater("stoneHit", 0.6, 0.38f);
                        hud.Push(T("You threw a stone! Zombies will hear a noise there"), Gold);
                    }
                    else
                    {
                        sound.At("stoneHit", at, hears ? Math.Max(0.45, SoundSettings.DistanceVolume(dist, range)) : SoundSettings.DistanceVolume(dist, 600));
                        if (hears)
                        {
                            Haptic(0.3f, 0.1f);
                            hud.Push(T("You heard a noise!"), Gold);
                        }
                    }
                    if (stones.TryGetValue(e.PlayerId, out var old)) Destroy(old);
                    stones[e.PlayerId] = art.Spawn("stone", null, Level.World(e.X, e.Y), UnityEngine.Random.Range(0, 360));
                    break;
                case "released":
                    Haptic(0.5f, 0.3f);
                    sound.Play("released");
                    hud.Push(T("The zombies are loose!"), Blood);
                    break;
            }
        }

        void Haptic(float amplitude, float seconds)
        {
            foreach (var device in InputSystem.devices)
                if (device is XRControllerWithRumble rumble) rumble.SendImpulse(amplitude, seconds);
        }

        void Finish(EnginePlayer local)
        {
            over = true;
            sound.StopMusic();
            var won = (Engine.Winner == "zombie") == (local.Role == Core.Role.Zombie);
            sound.Play(won ? "win" : "lose");
        }

        /** Footsteps, heartbeat, zombie groans, the release countdown and the frozen player's beep. */
        void Ambient(EnginePlayer local, double now)
        {
            var zombie = local.Role == Core.Role.Zombie;
            var moved = Distance(local, lastStep.X, lastStep.Y);
            if (moved < 60) walked += moved; // larger jumps are respawns, not steps
            lastStep = new Vec(local.X, local.Y);
            if (walked >= data.Num(zombie ? "STRIDE_ZOMBIE" : "STRIDE_SURVIVOR"))
            {
                walked = 0;
                foot = !foot;
                sound.Play(zombie ? "zstep" : foot ? "step1" : "step2", zombie ? 0.55 : 0.4);
            }

            var left = (int)Math.Ceiling((Engine.ReleaseAt - now) / 1000);
            if (left >= 1 && left <= 5 && left != lastTick)
            {
                lastTick = left;
                sound.Play("tick", 0.7);
            }

            EnginePlayer frozen = null;
            var frozenD = double.PositiveInfinity;
            foreach (var p in Engine.Players)
            {
                if (p == local || !Engine.IsFrozen(p, now)) continue;
                var d = Distance(local, p.X, p.Y);
                if (d < frozenD) { frozen = p; frozenD = d; }
            }
            if (frozen != null && now >= nextBeacon)
            {
                sound.At("beacon", PositionOf(frozen), Math.Max(local.Doctor ? 0.6 : 0.3, SoundSettings.DistanceVolume(frozenD, data.Num("BEACON_RANGE"))));
                nextBeacon = now + (Engine.FrozenLeftMs(frozen) < 3000 ? 700 : 1500);
            }

            if (zombie || now < Engine.ReleaseAt) return;
            EnginePlayer hunter = null;
            var nearest = double.PositiveInfinity;
            foreach (var p in Engine.Players)
            {
                if (p.Role != Core.Role.Zombie || Engine.IsFrozen(p, now)) continue;
                var d = Distance(local, p.X, p.Y);
                if (d < nearest) { hunter = p; nearest = d; }
            }
            var heart = data.Num("HEARTBEAT_RANGE");
            var groan = data.Num("GROAN_RANGE");
            if (nearest < heart && now >= nextBeat)
            {
                sound.Play("heartbeat", 0.35 + 0.65 * (1 - nearest / heart));
                Haptic((float)(0.15 + 0.45 * (1 - nearest / heart)), 0.08f);
                nextBeat = now + SoundSettings.HeartbeatInterval(nearest, heart);
            }
            if (hunter != null && nearest < groan && now >= nextGroan)
            {
                sound.At("groan", PositionOf(hunter), 0.25 + 0.75 * SoundSettings.DistanceVolume(nearest, groan));
                nextGroan = now + 4000 + UnityEngine.Random.value * 5000;
            }
        }

        // ---- What the player sees --------------------------------------------------------------------

        void Show(EnginePlayer local, double now)
        {
            var head = rig.Head.transform;
            Level.Tick(head.position, Time.time);
            foreach (var view in views)
            {
                var p = Engine.GetPlayer(view.Id);
                view.Update(Engine, p, local, Level.World(p.X, p.Y), head, Time.deltaTime);
            }

            var zombie = local.Role == Core.Role.Zombie;
            // The engine's vision radius becomes fog: what is farther than that fades into the dark.
            var vision = (float)(Engine.VisionRadius(local) / rules.TILE) * LevelBuilder.MetersPerTile;
            RenderSettings.fogDensity = Mathf.Lerp(RenderSettings.fogDensity, 1.15f / vision, 1 - Mathf.Exp(-Time.deltaTime * 4));
            RenderSettings.ambientLight = zombie ? new Color(0.2f, 0.3f, 0.17f) : new Color(0.15f, 0.165f, 0.195f);
            flashlight.enabled = !zombie;

            Markers(local, now);
            Texts(local, now);

            var tint = Color.clear;
            if (Engine.IsFrozen(local)) tint = new Color(0.2f, 0.45f, 0.8f, 0.25f);
            else if (local.IsActive(Effect.Blinded, Engine.Now)) tint = new Color(1, 1, 1, 0.35f);
            hud.Update(XRRig.HeadsetActive, tint);
            sound.Update();
        }

        void Markers(EnginePlayer local, double now)
        {
            var used = 0;
            void Ring(Vector3 at, float radius, Material m)
            {
                if (used == rings.Count)
                {
                    var go = new GameObject("Ring");
                    go.AddComponent<MeshFilter>().sharedMesh = ringMesh;
                    go.AddComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                    rings.Add(go.transform);
                }
                var t = rings[used++];
                t.gameObject.SetActive(true);
                t.position = at;
                t.localScale = new Vector3(radius, 1, radius);
                t.GetComponent<Renderer>().sharedMaterial = m;
            }

            var pulse = Mathf.Repeat(Time.time, 1f);
            if (local.Role == Core.Role.Zombie)
                foreach (var p in Engine.HeardSurvivors(local))
                    Ring(Level.World(p.X, p.Y, 0.05f), 0.35f + pulse * 0.8f, ringBlue);
            foreach (var n in Engine.ActiveNoises())
                if (local.Role == Core.Role.Survivor || Distance(local, n.X, n.Y) <= data.Num("NOISE_HEAR_RADIUS"))
                    Ring(Level.World(n.X, n.Y, 0.06f), 0.3f + pulse * 1.3f, ringGold);
            for (int i = used; i < rings.Count; i++) rings[i].gameObject.SetActive(false);

            // A blue pillar over bitten players, so survivors can find them.
            foreach (var p in Engine.Players)
            {
                var show = p != local && local.Role == Core.Role.Survivor && p.StartRole == Core.Role.Survivor && Engine.IsFrozen(p)
                    && Distance(local, p.X, p.Y) > rules.TILE * 1.5;
                if (!beams.TryGetValue(p.Id, out var beam))
                {
                    if (!show) continue;
                    var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    Destroy(go.GetComponent<Collider>());
                    go.name = "Cure Beacon";
                    go.GetComponent<Renderer>().sharedMaterial = beamMat;
                    go.transform.localScale = new Vector3(0.12f, 1.5f, 0.12f);
                    beams[p.Id] = beam = go.transform;
                }
                beam.gameObject.SetActive(show);
                if (show) beam.position = Level.World(p.X, p.Y, 1.5f);
            }

            foreach (var s in stones.ToList())
                if (Engine.GetPlayer(s.Key)?.Noise is Noise noise && noise.Until < Engine.Now)
                {
                    Destroy(s.Value);
                    stones.Remove(s.Key);
                }
        }

        void Texts(EnginePlayer local, double now)
        {
            var zombie = local.Role == Core.Role.Zombie;
            hud.Role.text = zombie ? T("Zombie") : local.Doctor ? T("Survivor · Doctor") : T("Survivor");
            hud.Role.color = zombie ? Zombie : Survivor;
            var seconds = (int)Math.Ceiling(Engine.TimeLeftMs / 1000);
            hud.Timer.text = $"{seconds / 60}:{seconds % 60:00}";
            hud.Counts.text = $"<color=#73bfff>{T("Survivor")}: {Engine.SurvivorCount}</color>\n<color=#99ff59>{T("Zombie")}: {Engine.ZombieCount}</color>";

            var center = "";
            if (now < Engine.StartTime)
            {
                center = zombie ? $"<color=#99ff59>{T("You are a zombie!")}</color>" : $"<color=#73bfff>{T("You are a survivor!")}</color>";
                if (local.Doctor) center += "\n" + T("You are a doctor!");
            }
            else if (Engine.Ended)
            {
                center = (Engine.Winner == "zombie" ? $"<color=#99ff59>{T("Zombies win!")}</color>" : $"<color=#73bfff>{T("Survivors win!")}</color>")
                    + $"\n<size=36>Tasks {local.CompletedStations.Count} · Infections {local.Infections} · Cures {local.Cures}\n\n"
                    + (XRRig.HeadsetActive ? "Trigger: play again · Menu button: exit" : "Enter: play again · Esc: exit") + "</size>";
            }
            else if (Engine.IsFrozen(local))
                center = T("Frozen! A doctor can still cure you: {1}s", (int)Math.Ceiling(Engine.FrozenLeftMs(local) / 1000));
            else if (!Engine.ZombiesReleased)
                center = $"<size=44>{T(zombie ? "Getting ready to hunt... {1}" : "Run! Zombies released in {1}", (int)Math.Ceiling((Engine.ReleaseAt - now) / 1000))}</size>";
            hud.Center.text = center;

            var station = now >= Engine.StartTime && !Engine.IsFrozen(local) ? Engine.UsableStation() : null;
            hud.Prompt.text = station == null ? ""
                : $"{(XRRig.HeadsetActive ? "Hold trigger" : "Hold F")}: {T((string)data.Tasks["tasks"][station.Type]["title"])}";
            hud.SetProgress((float)taskProgress);

            var loadout = AbilityManager.Available(local);
            var buttons = XRRig.HeadsetActive ? new[] { "A", "B", "Grip" } : new[] { "1", "2", "3" };
            hud.Abilities.text = string.Join("     ", loadout.Take(3).Select((id, i) =>
            {
                var left = (int)Math.Ceiling(AbilityManager.RemainingMs(local, id, Engine.Now) / 1000);
                var name = $"[{buttons[i]}] {T(rules.Abilities[id].Name)}";
                return left > 0 ? $"<color=#808080>{name} {left}s</color>" : name;
            }));
            hud.Stone.text = zombie ? "" : local.StoneUsed ? $"<color=#808080>{T("Thrown")}</color>" : $"[{(XRRig.HeadsetActive ? "X" : "G")}] {T("Stone")}";
            hud.Controls.text = XRRig.HeadsetActive ? "" : "WASD move · mouse drag / Q E turn · F task · Esc menu";
        }

        // ---- Helpers ---------------------------------------------------------------------------------

        void PostProcessing()
        {
            // Standalone headsets keep the frame budget; PC gets the film-like grade.
            if (Application.platform == RuntimePlatform.Android || art.post == null) return;
            rig.Head.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            var volume = new GameObject("Post Processing").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = art.post;
        }

        static Light Flashlight(Transform parent)
        {
            var l = new GameObject("Flashlight").AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.transform.localPosition = new Vector3(0.12f, -0.15f, 0);
            l.type = LightType.Spot;
            l.color = new Color(1f, 0.95f, 0.82f);
            l.range = 17f;
            l.spotAngle = 62f;
            l.innerSpotAngle = 20f;
            l.intensity = 14f;
            l.shadows = LightShadows.Soft;
            return l;
        }

        static Material Overlay(Shader shader, Color color)
        {
            var m = new Material(shader) { enableInstancing = true };
            m.SetColor("_BaseColor", color);
            return m;
        }

        static Mesh RingMesh(float inner, float outer, int sides)
        {
            var v = new Vector3[sides * 2];
            var tri = new int[sides * 6];
            for (int i = 0; i < sides; i++)
            {
                var a = i * Mathf.PI * 2 / sides;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                v[i * 2] = dir * inner;
                v[i * 2 + 1] = dir * outer;
                int a0 = i * 2, a1 = i * 2 + 1, b0 = (i + 1) % sides * 2, b1 = b0 + 1;
                Array.Copy(new[] { a0, b0, b1, a0, b1, a1 }, 0, tri, i * 6, 6);
            }
            var mesh = new Mesh { vertices = v, triangles = tri };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
