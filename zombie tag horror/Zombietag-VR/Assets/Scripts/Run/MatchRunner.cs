// Run scene: a full match, first person, against bots or in an online room. The rules are the shared engine
// (Scripts/Core); this file only turns headset input into engine input and shows, sounds and vibrates what the
// engine says. In a room it also passes the players between the engine and the network (MatchTransport).
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using ZombieTag.Art;
using ZombieTag.Core;
using ZombieTag.Logic;
using ZombieTag.Play;
using ZombieTag.Services;
using ZombieTag.XR;

namespace ZombieTag.Run
{
    public sealed class MatchRunner : MonoBehaviour
    {
        static readonly Color Zombie = new Color(0.6f, 1f, 0.35f), Blood = new Color(1f, 0.35f, 0.3f),
            Survivor = new Color(0.45f, 0.75f, 1f), Gold = new Color(1f, 0.82f, 0.25f), Toxic = new Color(0.5f, 1f, 0.55f);

        GameData data;
        Rules rules;
        ArtLibrary art;
        XRRig rig;
        Hud hud;
        MatchAudio sound;
        Light flashlight;
        Lens lens;
        readonly List<CharacterView> views = new List<CharacterView>();
        readonly Dictionary<string, Transform> beams = new Dictionary<string, Transform>();
        readonly Dictionary<string, Vector3> waded = new Dictionary<string, Vector3>();
        Material markerMat, beamMat, limestone, dust;
        SoundWaves waves;
        InputAction move, turn, back, use, stone, jump, rightGrip, rightTrigger, leftGrip, leftTrigger;
        readonly JumpDetector hops = new JumpDetector();
        bool jumpedForReal;
        float groundY;
        VrPrefs vr;
        ComfortVignette vignette, filterTint;
        // Zombie eyes are low in contrast: nothing is pitch black and nothing glares.
        static readonly Color SurvivorFog = new Color(0.008f, 0.012f, 0.014f), ZombieFog = new Color(0.09f, 0.12f, 0.085f);
        Volume zombieGrade;
        Material sky; // outdoor maps only
        float seatLift;
        bool seatMeasured;
        InputAction[] abilityKeys;

        public GameEngine Engine { get; private set; }
        public LevelBuilder Level { get; private set; }
        /** The screenshot tour sets this to hold the camera still. */
        public bool Frozen { get; set; }
        /** The screenshot tour shows the comfort vignette, which otherwise only appears in a headset. */
        public bool PreviewVignette { get; set; }

        double clockBase;
        bool turnReady = true, over;
        const float ResultsDelay = 1.8f; // as long as the regular game waits
        float resultsAt;
        Vector3 lastHead;
        TaskPanel panel;
        int panelStation;
        bool wasHeld;
        float lastProgress;
        GameObject heldStone;
        Transform stoneHand;
        InputAction stoneGrip;
        bool stoneRight;
        float swung; // PC test mode: time left of the throwing arm movement
        PlayerBody body;
        BiteScene bites;
        bool bittenNow; // the bite being shown is on the player
        /** The bites being shown (the screenshot tour holds them still and starts its own). */
        public BiteScene Bites => bites;
        /** The screenshot tour: a bite between two players, null for the player themself. */
        public void PreviewBite(string biterId, string victimId) =>
            bites.Begin(views.Find(v => v.Id == biterId), views.Find(v => v.Id == victimId));
        InputAction rightPull, leftPull, fistKey;
        /** The screenshot tour closes the fists without a controller. */
        public float PreviewClench { get; set; }
        ThrowDetector swing;
        Vector3? thrownFrom;
        readonly List<Vector3> flying = new List<Vector3>(); // where stones still in the air will land
        /** The task panel that is open, if any (the screenshot tour plays it). */
        public TaskPanel Panel => panel;

        // Same bookkeeping as the regular game's footsteps, heartbeat, groans and beacon.
        double walked, nextBeat, nextGroan, nextBeacon;
        Vec lastStep;
        int lastTick;
        bool foot;

        List<RosterEntry> roster;
        // Online only; `net` is null against bots and once the room is done with.
        MatchTransport net;
        string roomCode;
        bool isHost, announced;
        double nextPublish;
        double NowMs => clockBase + Time.timeAsDouble * 1000;

        void Start()
        {
            data = SharedDataBundle.Load();
            rules = new Rules(data);
            art = ArtLibrary.Load();

            var room = MatchChoice.Room;
            MatchChoice.Room = null;
            // Everyone in a room plays by the server's clock.
            clockBase = (room != null ? RoomService.Now : DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()) - Time.timeAsDouble * 1000;
            var cfg = room != null ? MatchSetup.Online(rules, room, (string)ProfileStore.Current["uid"]) : AgainstBots();
            if (cfg == null)
            {
                RoomPresence.Leave();
                SceneManager.LoadScene("Menu");
                return;
            }
            var map = cfg.Map;
            roster = cfg.Roster;
            isHost = cfg.IsAuthority;
            Engine = new GameEngine(rules, cfg);

            Level = new LevelBuilder(art, Engine.Grid, map);
            Level.Build();

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = SurvivorFog;
            RenderSettings.ambientMode = AmbientMode.Flat;

            var local = Engine.Local;
            var start = Level.World(local.X, local.Y);
            rig = XRRig.Create(start, RenderSettings.fogColor);
            if (Level.OpenSky)
            {
                sky = new Material(Resources.Load<Shader>("Art/NightSky"));
                RenderSettings.skybox = sky;
                rig.Head.clearFlags = CameraClearFlags.Skybox;
            }
            lastHead = rig.Head.transform.position;
            // Look toward the middle of the map, not into the wall behind the spawn.
            var toMiddle = new Vector3(Level.WorldSize.x / 2, 0, Level.WorldSize.y / 2) - start;
            rig.Origin.transform.rotation = Quaternion.Euler(0, Mathf.Round(Quaternion.LookRotation(toMiddle).eulerAngles.y / 90) * 90, 0);
            groundY = rig.Origin.transform.position.y;
            lastStep = new Vec(local.X, local.Y);

            PostProcessing();
            vr = Settings.Vr;
            vignette = new ComfortVignette(rig.Head.transform, (float)Settings.Data.Vr["vignetteStrength"]);
            filterTint = Filter();

            var xray = Resources.Load<Shader>("Art/XRay");
            markerMat = Overlay(xray, new Color(1f, 0.25f, 0.2f, 0.35f));
            beamMat = Overlay(xray, new Color(0.3f, 0.7f, 1f, 0.3f));
            waves = new SoundWaves(Resources.Load<Shader>("Art/SoundWave"), Resources.Load<Shader>("Art/SoundMark"), Level);
            limestone = art.Mat("Limestone");
            dust = new Material(Resources.Load<Shader>("Art/Puff"));

            var actors = new GameObject("Players").transform;
            foreach (var p in Engine.Players)
                if (p != local)
                    views.Add(new CharacterView(art, actors, data, p, markerMat, null, SharedSkin(room, p.Id),
                        (string)room?["players"]?[p.Id]?["outfit"]));

            var mine = ProfileStore.Current;
            body = new PlayerBody(art, data, actors, local, rig, markerMat, vr.LeftFlashlight,
                ProfileStore.Shop.FindSkin(mine, (string)mine["selectedSkinId"]), (string)mine["equippedOutfit"]);
            lens = Lens.Fitted(data.Flashlight, ProfileStore.Current);
            flashlight = Flashlight(body.Lens, lens);
            hud = new Hud(rig.Head);
            sound = new MatchAudio(rig.Head.transform, Level.SoundReach);
            bites = new BiteScene(art, rig.Head.transform);
            Bind();
            if (room != null) Connect((string)room["code"], cfg.LocalId, (double)room["match"]["startedAt"]);
        }

        EngineConfig AgainstBots()
        {
            var seed = SeedFromArgs() ?? UnityEngine.Random.Range(1, int.MaxValue);
            var map = GameMap.BuiltIn(data, MatchChoice.MapId);
            var start = NowMs + data.Num("COUNTDOWN_MS");
            return MatchChoice.Roster != null
                ? MatchSetup.Round(rules, MatchChoice.Roster.Select(e => e.Copy()).ToList(), "me", map, MatchChoice.Difficulty, seed, start)
                : MatchSetup.Local(rules, LocalEntry(), MatchChoice.Mode, map, MatchChoice.BotCount ?? (int)data.Num("DEFAULT_BOT_COUNT"),
                    MatchChoice.Difficulty, seed, start, null, MatchChoice.DurationSec, MatchChoice.Rules);
        }

        // ---- Online ----------------------------------------------------------------------------------

        void Connect(string code, string uid, double startedAt)
        {
            roomCode = code;
            net = new MatchTransport(code, uid, startedAt, id => Engine.GetPlayer(id) is { } p && p.Control != Control.Remote)
            {
                State = Engine.ApplyRemoteState,
                Buff = b => Engine.ApplyBuff(b.TargetId, b.Kind, b.DurationMs, b.FromId),
                End = Engine.ForceEnd,
                Left = PlayerLeft,
            };
            net.Open();
        }

        /** Sends what this device's players did; the host also says when the match is over. */
        void Send(double now)
        {
            if (net == null) return;
            foreach (var buff in Engine.DrainOutbox()) net.SendBuff(buff);
            if (now >= nextPublish)
            {
                nextPublish = now + 1000 / data.Num("NETWORK_SEND_HZ");
                net.Publish(Engine.OwnedPlayers().ToDictionary(p => p.Id, Engine.Serialize));
            }
            if (!Engine.Ended || !isHost || announced || Engine.Winner == "finish") return;
            announced = true;
            net.AnnounceEnd(Engine.Winner);
        }

        void PlayerLeft(string id)
        {
            var p = Engine.GetPlayer(id);
            if (p == null || p.Control != Control.Remote) return;
            hud.Push(T("{1} left the match", p.Name), Blood);
            Engine.RemovePlayer(id);
            var view = views.Find(v => v.Id == id);
            if (view != null)
            {
                views.Remove(view);
                Destroy(view.Root.gameObject);
            }
            if (beams.TryGetValue(id, out var beam))
            {
                Destroy(beam.gameObject);
                beams.Remove(id);
            }
            waded.Remove(id);
        }

        /** The match is over for this device: the host notes who moves on in a knockout, and the match goes quiet. */
        void Disconnect()
        {
            if (net == null) return;
            if (Engine.Ended && isHost && Engine.Mode == "tournament") SaveKnockout();
            net.Dispose();
            net = null;
        }

        /** Players whose starting team won move on; if the host is out, the room goes to one who is still in. */
        async void SaveKnockout()
        {
            var winner = Engine.Winner == "zombie" ? Core.Role.Zombie : Core.Role.Survivor;
            var alive = roster.Where(e => e.Role == winner).ToList();
            var humans = alive.Where(e => !e.IsBot).ToList();
            var local = Engine.LocalId;
            JObject knockout = null;
            string newHost = null;
            if (alive.Count >= 2 && humans.Count > 0)
            {
                var bots = new JObject();
                foreach (var bot in alive.Where(e => e.IsBot))
                    bots[bot.Id] = new JObject
                    {
                        ["name"] = bot.Name,
                        ["skin"] = data.Skins["skins"].First(s => (string)s["id"] == bot.SkinId).DeepClone(),
                    };
                knockout = new JObject { ["alive"] = new JArray(alive.Select(e => e.Id)), ["bots"] = bots };
                if (humans.All(e => e.Id != local)) newHost = humans[0].Id;
            }
            try
            {
                await RoomService.SetKnockout(roomCode, knockout, newHost);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Match] " + e.Message);
            }
        }

        /** The menu button: back to the menu. Leaving before the end also leaves the room. */
        void Quit()
        {
            if (net != null && !Engine.Ended) RoomPresence.Leave();
            Disconnect();
            SceneManager.LoadScene("Menu");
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
            stone = XRRig.Input("stone", InputActionType.Button, "<Keyboard>/g", "<Gamepad>/buttonNorth"); // in a headset the stone is thrown by hand
            rightGrip = XRRig.Input("rightGrip", InputActionType.Button, right + "{GripButton}");
            rightTrigger = XRRig.Input("rightTrigger", InputActionType.Button, right + "{TriggerButton}");
            leftGrip = XRRig.Input("leftGrip", InputActionType.Button, left + "{GripButton}");
            leftTrigger = XRRig.Input("leftTrigger", InputActionType.Button, left + "{TriggerButton}");
            jump = XRRig.Input("jump", InputActionType.Button, left + "{SecondaryButton}", "<Keyboard>/space", "<Gamepad>/leftShoulder");
            rightPull = XRRig.Input("rightPull", InputActionType.Value, right + "trigger");
            leftPull = XRRig.Input("leftPull", InputActionType.Value, left + "trigger");
            fistKey = XRRig.Input("fist", InputActionType.Button, "<Keyboard>/c");
            abilityKeys = new[]
            {
                XRRig.Input("ability1", InputActionType.Button, right + "{PrimaryButton}", "<Keyboard>/1", "<Gamepad>/buttonSouth"),
                XRRig.Input("ability2", InputActionType.Button, right + "{SecondaryButton}", "<Keyboard>/2", "<Gamepad>/buttonEast"),
                XRRig.Input("ability3", InputActionType.Button, left + "{PrimaryButton}", "<Keyboard>/3", "<Gamepad>/rightShoulder"),
            };
        }

        void OnDestroy()
        {
            net?.Dispose();
            foreach (var a in new[] { move, turn, back, use, stone, jump, rightGrip, rightTrigger, leftGrip, leftTrigger, rightPull, leftPull, fistKey }.Concat(abilityKeys ?? new InputAction[0])) a?.Dispose();
        }

        // ---- Frame -----------------------------------------------------------------------------------

        void Update()
        {
            if (Engine == null) return; // the room's match could not be set up: the menu is loading
            if (back.WasPressedThisFrame()) { Quit(); return; }
            var local = Engine.Local;
            var now = NowMs;
            Sit();
            Turn();
            sound.Tick();
            Comfort();

            if (!Frozen && now >= Engine.StartTime)
            {
                Jumping(local);
                var input = RoomScale(local);
                var before = new Vec(local.X, local.Y);
                Engine.Update(now, input);
                Follow(local, before);
                foreach (var e in Engine.DrainEvents()) Handle(e);
                Send(now);
                if (!Engine.Ended)
                {
                    Actions(local);
                    Ambient(local, now);
                }
                else if (!over) Finish(local);
                else if (Time.time >= resultsAt) { Quit(); return; }
            }
            else if (Frozen)
            {
                Engine.Now = Math.Max(Engine.Now, Math.Min(now, Engine.Now + 16));
                if (panel != null) TaskStep(local);
            }

            Show(local, now);
        }

        /** Bones are posed after the animation has run. */
        void LateUpdate()
        {
            if (Engine == null) return;
            body?.LateUpdate();
            foreach (var view in views) view.LateUpdate();
            bites.LateUpdate();
        }

        /** Real light from the few nearest flashlights in sight; every survivor shows the flashlight itself. */
        void Beams(EnginePlayer local)
        {
            const int Most = 3;
            const float Reach = 9f;
            var lit = 0;
            foreach (var view in views.OrderBy(v => (v.Root.position - rig.Head.transform.position).sqrMagnitude))
            {
                var p = Engine.GetPlayer(view.Id);
                var near = (view.Root.position - rig.Head.transform.position).magnitude < 22;
                if (!view.HoldsTorch || !near || lit >= Most || !Engine.Grid.HasLineOfSight(local.X, local.Y, p.X, p.Y))
                {
                    view.Beam(0);
                    continue;
                }
                lit++;
                // Without shadows the light would pass through walls: end it at the first one ahead.
                var tile = Engine.R.TILE;
                var range = 0.5f;
                while (range < Reach)
                {
                    var at = (range + 0.5f) / LevelBuilder.MetersPerTile * tile;
                    if (!Engine.Grid.HasLineOfSight(p.X, p.Y, p.X + System.Math.Cos(p.Facing) * at, p.Y + System.Math.Sin(p.Facing) * at)) break;
                    range += 0.5f;
                }
                view.Beam(range + 0.6f);
            }
        }

        void Turn()
        {
            var t = turn.ReadValue<Vector2>().x;
            if (vr.SmoothTurn)
            {
                if (Mathf.Abs(t) < 0.2f) return;
                rig.Origin.RotateAroundCameraUsingOriginUp(vr.TurnSpeed * t * Time.deltaTime);
                lastHead = rig.Head.transform.position;
                return;
            }
            if (turnReady && Mathf.Abs(t) > 0.7f)
            {
                rig.Origin.RotateAroundCameraUsingOriginUp(vr.SnapAngle * Mathf.Sign(t));
                lastHead = rig.Head.transform.position;
                turnReady = false;
            }
            else if (Mathf.Abs(t) < 0.3f) turnReady = true;
        }

        /** Playing seated: the view is raised to a standing player's height, measured once the headset is tracking. */
        void Sit()
        {
            if (seatMeasured || !vr.Seated || !XRRig.HeadsetActive) return;
            var height = rig.Head.transform.localPosition.y;
            if (height < 0.3f) return;
            seatMeasured = true;
            seatLift = Mathf.Max(0, (float)Settings.Data.Vr["standingEyeM"] - height);
            rig.Origin.transform.position += Vector3.up * seatLift;
        }

        /** The skin another player or a room's bot brought into the room, designed ones included. */
        static JToken SharedSkin(JObject room, string id) => (room?["players"]?[id]?["skin"] ?? room?["match"]?["bots"]?[id]?["skin"]) as JObject;

        /** The local player with what the profile has selected: skin, abilities, upgrades and zombie filter. */
        RosterEntry LocalEntry()
        {
            var profile = ProfileStore.Current;
            var skin = ProfileStore.Shop.FindSkin(profile, (string)profile["selectedSkinId"]);
            var me = MatchSetup.Entry(rules, "me", ProfileStore.Name, false, Core.Role.Survivor, (string)skin["id"]);
            me.SkinPower = (string)skin["power"];
            me.SurvivorLoadout = profile["loadout"]["survivor"].Values<string>().ToList();
            me.ZombieLoadout = profile["loadout"]["zombie"].Values<string>().ToList();
            me.Upgrades = profile["upgrades"].ToObject<Dictionary<string, int>>();
            me.Filter = (string)profile["equippedFilter"];
            return me;
        }

        /** The colors a zombie sees the world through, from the equipped filter. */
        ComfortVignette Filter()
        {
            var filters = Settings.Data.Filters["filters"];
            var id = (string)ProfileStore.Current["equippedFilter"];
            var filter = filters.FirstOrDefault(f => (string)f["id"] == id) ?? filters[0];
            ColorUtility.TryParseHtmlString((string)filter["vignette"], out var edge);
            ColorUtility.TryParseHtmlString((string)filter["color"], out var wash);
            wash.a = (float)filter["opacity"];
            return new ComfortVignette(rig.Head.transform, 0.35f, edge, wash);
        }

        /** Darkens the edges of the view while the stick moves or smoothly turns the player. */
        void Comfort()
        {
            var moving = XRRig.HeadsetActive && !Engine.Ended
                && (move.ReadValue<Vector2>().magnitude > 0.15f || (vr.SmoothTurn && Mathf.Abs(turn.ReadValue<Vector2>().x) > 0.2f));
            vignette.Show((vr.Vignette && moving) || PreviewVignette, Time.deltaTime);
            filterTint.Show(Engine.Local.Role == Core.Role.Zombie, Time.deltaTime);
        }

        /** A real hop in the headset, or the button: either one carries the player over low furniture. */
        void Jumping(EnginePlayer local)
        {
            var real = XRRig.HeadsetActive && vr.RealJump && !vr.Seated && hops.Add(Time.time, rig.Head.transform.localPosition.y);
            if (!real && !jump.WasPressedThisFrame()) return;
            if (!Engine.Jump(local)) return;
            jumpedForReal = real;
            Haptic(0.25f, 0.05f);
        }

        /** How high the arc of a jump is right now, 0 to 1. */
        float Hop(EnginePlayer p)
        {
            if (Engine.Ended || !Engine.IsJumping(p)) return 0;
            return Mathf.Sin(Mathf.PI * Mathf.Clamp01(1 - (float)((p.JumpUntil - Engine.Now) / rules.JUMP_MS)));
        }

        /** Applies real steps to the engine position and returns the stick as a map direction. */
        Vec RoomScale(EnginePlayer local)
        {
            var head = rig.Head.transform;
            if (Engine.CanMove(local))
            {
                var real = head.position - lastHead;
                var px = rules.TILE / LevelBuilder.MetersPerTile;
                if (real.sqrMagnitude < 0.25f) Engine.Grid.MoveWithCollision(ref local.X, ref local.Y, real.x * px, real.z * px, Engine.IsJumping(local));
            }
            var stick = move.ReadValue<Vector2>();
            if (stick.sqrMagnitude < 0.02f) return new Vec(0, 0);
            var fwd = Flat(vr.WalkByHand && XRRig.HeadsetActive ? rig.Left.forward : head.forward);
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
            // A button jump lifts the view a little; a real jump already moves the head.
            var up = origin.position;
            up.y = groundY + seatLift + (jumpedForReal ? 0 : 0.35f * Hop(local));
            origin.position = up;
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
            Stone(local);

            if (panel != null) TaskStep(local);
            else if (heldStone == null && use.WasPressedThisFrame() && !Engine.IsFrozen(local) && Engine.UsableStation() is TaskStation station) OpenTask(station);
        }

        // ---- Stone -----------------------------------------------------------------------------------

        /**
         * In a headset: bring a hand up over its shoulder and pull the trigger to take the stone, swing, let go of the
         * trigger. On a PC: hold G to hold the stone, release it to throw where you look.
         */
        void Stone(EnginePlayer local)
        {
            if (heldStone == null)
            {
                bool right;
                if (XRRig.HeadsetActive)
                {
                    if (panel != null) return;
                    if (rightTrigger.WasPressedThisFrame() && OverShoulder(rig.Right)) right = true;
                    else if (leftTrigger.WasPressedThisFrame() && OverShoulder(rig.Left)) right = false;
                    else return;
                }
                else if (stone.WasPressedThisFrame()) right = vr.LeftFlashlight;
                else return;
                if (!Engine.CanThrowStone(local)) return;
                stoneRight = right;
                stoneHand = right ? rig.Right : rig.Left;
                stoneGrip = XRRig.HeadsetActive ? (right ? rightTrigger : leftTrigger) : stone;
                heldStone = art.Spawn("stone", null, Vector3.zero, 0);
                heldStone.transform.localScale = Vector3.one * StoneInHand; // fits in a fist
                heldStone.transform.SetParent(body.Palm(right), false);
                // The model stands on its origin: bring its middle into the palm.
                heldStone.transform.localPosition = PlayerBody.InPalm(right) + Vector3.down * 0.07f * StoneInHand;
                body.DesktopHand(right, new Vector3(0.06f, 0.2f, -0.02f), Quaternion.Euler(-30, 0, 0));
                swung = 0;
                swing = new ThrowDetector();
                Haptic(0.3f, 0.05f);
            }
            var play = rig.Origin.transform;
            if (XRRig.HeadsetActive) swing.Add(Time.time, play.InverseTransformPoint(stoneHand.position));
            var can = Engine.CanThrowStone(local);
            if (stoneGrip.IsPressed() && can) return;
            var thrown = false;
            if (can && !XRRig.HeadsetActive)
            {
                thrown = true;
                Throw(local, HeadFacing(), heldStone.transform.position);
            }
            else if (can && swing.TryRelease(out var direction))
            {
                var way = play.TransformDirection(direction);
                Throw(local, Math.Atan2(way.z, way.x), heldStone.transform.position);
            }
            Destroy(heldStone); // not swung: it goes back on the belt
            heldStone = null;
            if (thrown) swung = SwingS;
            else body.RestDesktopHand(stoneRight);
        }

        const float SwingS = 0.25f, StoneInHand = 0.36f;

        /** The hand is up by the shoulder or behind it, not out in front. */
        bool OverShoulder(Transform hand)
        {
            var head = rig.Head.transform;
            var from = hand.position - head.position;
            if (from.y < -0.22f) return false;
            var flat = new Vector3(from.x, 0, from.z);
            var ahead = new Vector3(head.forward.x, 0, head.forward.z).normalized;
            return flat.magnitude < 0.5f && Vector3.Dot(flat, ahead) < 0.2f;
        }

        /** Triggers close the fists; a hand with the stone stays wrapped around it. */
        void Hands()
        {
            for (var i = 0; i < 2; i++)
            {
                var right = i == 0;
                var pull = (right ? rightPull : leftPull).ReadValue<float>();
                if (fistKey.IsPressed()) pull = 1;
                pull = Mathf.Max(pull, PreviewClench);
                if (heldStone != null && stoneRight == right) pull = 0.5f;
                body.Clench(right, pull);
            }
            if (swung <= 0) return;
            swung -= Time.deltaTime;
            var k = 1 - Mathf.Max(0, swung) / SwingS;
            body.DesktopHand(stoneRight, new Vector3(0.02f, 0.2f - 0.25f * k, 0.25f * Mathf.Sin(k * Mathf.PI)), Quaternion.Euler(-30 + 70 * k, 0, 0));
            if (swung <= 0) body.RestDesktopHand(stoneRight);
        }

        void Throw(EnginePlayer local, double angle, Vector3 from)
        {
            thrownFrom = from;
            if (Engine.ThrowStone(local, angle)) Haptic(0.5f, 0.08f);
        }

        /** The stone flies in an arc to where the engine says it lands, and there the limestone bursts apart. */
        System.Collections.IEnumerator Fly(Vector3 from, Vector3 to, double volume)
        {
            var rock = art.Spawn("stone", null, from, 0).transform;
            flying.Add(to);
            const float time = 0.45f;
            for (float t = 0; t < time; t += Time.deltaTime)
            {
                var k = t / time;
                rock.position = Vector3.Lerp(from, to, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.5f);
                rock.Rotate(500 * Time.deltaTime, 300 * Time.deltaTime, 0);
                yield return null;
            }
            Destroy(rock.gameObject);
            flying.Remove(to);
            sound.At("stoneHit", to, volume);
            sound.At("crumble", to, volume);
            var burst = new GameObject("Stone Burst").transform;
            StoneBurst.At(burst, to, Flat(to - from), limestone, dust, rig.Head.transform, Level.Solid);
        }

        // ---- Tasks -----------------------------------------------------------------------------------

        public void OpenTask(TaskStation station)
        {
            CloseTask();
            var head = rig.Head.transform;
            var headset = XRRig.HeadsetActive;
            // Within reach of the hands; on a flat screen straight in the middle of the view.
            var forward = headset ? Flat(head.forward) : head.forward;
            var at = head.position + forward * (headset ? 0.5f : 0.6f) + (headset ? Vector3.down * 0.25f : head.up * -0.07f);
            var facing = Quaternion.LookRotation(at - head.position);
            var title = T((string)data.Tasks["tasks"][station.Type]["title"]);
            var game = MiniGame.Create(station.Type, (float)Engine.Local.Mods.Task, UnityEngine.Random.Range(1, int.MaxValue));
            panel = new TaskPanel(art, at, facing, title, game);
            panelStation = station.Index;
            wasHeld = false;
            lastProgress = 0;
            Engine.SetInTask(true);
            if (!headset && rig.Head.TryGetComponent<DesktopLook>(out var look)) look.enabled = false; // the mouse plays the task
            sound.Play("click");
        }

        public void CloseTask()
        {
            if (panel == null) return;
            panel.Destroy();
            panel = null;
            Engine.SetInTask(false);
            if (rig.Head.TryGetComponent<DesktopLook>(out var look)) look.enabled = true;
        }

        void TaskStep(EnginePlayer local)
        {
            var station = Engine.IsFrozen(local) ? null : Engine.UsableStation();
            // Bitten, out of reach, or pushing the stick (to run away): the panel closes.
            if (station == null || station.Index != panelStation || move.ReadValue<Vector2>().sqrMagnitude > 0.4f)
            {
                CloseTask();
                return;
            }
            Engine.SetInTask(true);

            var down = false;
            var point = Vector2.zero;
            if (XRRig.HeadsetActive)
            {
                if ((rightTrigger.IsPressed() || rightGrip.IsPressed()) && panel.Touch(rig.Right.position, out point)) down = true;
                else if ((leftTrigger.IsPressed() || leftGrip.IsPressed()) && panel.Touch(rig.Left.position, out point)) down = true;
            }
            else if (Mouse.current != null)
                down = panel.Aim(rig.Head.ScreenPointToRay(Mouse.current.position.ReadValue()), out point) && Mouse.current.leftButton.isPressed;

            if (panel.Tick(down, point, Time.deltaTime))
            {
                CloseTask();
                return;
            }
            var game = panel.Game;
            if (game.Held && !wasHeld) Haptic(0.35f, 0.04f);
            wasHeld = game.Held;
            // A click for every wire or bag that is in.
            if (game.Progress - lastProgress > 0.2f && !game.Done) { sound.Play("click"); Haptic(0.5f, 0.08f); }
            lastProgress = game.Progress;
            if (!game.Done) return;
            Engine.CompleteTask(local, panelStation);
            Level.SetDone(panelStation);
            CloseTask();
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

        /** What the player feels each time teeth close, as the biter or the bitten. */
        void Chomp(int number)
        {
            if (number < 0) return;
            Haptic(number == 0 ? 1f : 0.75f, number == 0 ? 0.28f : 0.12f);
            if (number == 0 && bittenNow) hud.Flash(new Color(0.6f, 0, 0, 0.45f), 0.45f);
        }

        CharacterView ViewOf(string id) => views.Find(v => v.Id == id);

        void Handle(EngineEvent e)
        {
            var local = Engine.Local;
            var me = local.Id;
            switch (e.Type)
            {
                case "infected":
                    // The bite itself, when it is known who bit: the zombie lunges and gets hold.
                    var seen = e.ById != null && (e.ById == me || ViewOf(e.ById) != null) && (e.PlayerId == me || ViewOf(e.PlayerId) != null);
                    if (seen) bites.Begin(e.ById == me ? null : ViewOf(e.ById), e.PlayerId == me ? null : ViewOf(e.PlayerId));
                    if (seen && (e.PlayerId == me || e.ById == me)) bittenNow = e.PlayerId == me;
                    if (e.PlayerId == me)
                    {
                        sound.Play("infected");
                        if (seen) sound.Play("vr-bite");
                        else
                        {
                            Haptic(1f, 0.5f);
                            hud.Flash(new Color(0.6f, 0, 0, 0.55f), 0.45f);
                        }
                        hud.Push(T("You were bitten! Frozen for 10 seconds – only a doctor can cure you"), Zombie);
                    }
                    else if (e.ById == me)
                    {
                        if (!seen) Haptic(0.7f, 0.25f);
                        sound.Play("vr-bite");
                        hud.Push(T("You infected {1}!", NameOf(e.PlayerId)), Zombie);
                    }
                    else
                    {
                        SoundAt("vr-bite", e.PlayerId);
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
                case "teamTask":
                    if (e.PlayerId == me) break;
                    hud.Push(T("{1} finished a task · timer cut by {2}s for everyone", NameOf(e.PlayerId), data.Num("TASK_TIME_BONUS_SEC")), Toxic);
                    break;
                case "stone":
                    if (Engine.GetPlayer(e.PlayerId) == null) break; // left meanwhile
                    var dist = Distance(local, e.X, e.Y);
                    var range = data.Num("NOISE_HEAR_RADIUS");
                    var hears = local.Role == Core.Role.Zombie && dist <= range;
                    double volume;
                    if (e.PlayerId == me)
                    {
                        sound.Play("throw");
                        volume = 0.6;
                        hud.Push(T("You threw a stone! Zombies will hear a noise there"), Gold);
                    }
                    else
                    {
                        volume = hears ? Math.Max(0.45, SoundSettings.DistanceVolume(dist, range)) : SoundSettings.DistanceVolume(dist, 600);
                        if (hears)
                        {
                            Haptic(0.3f, 0.1f);
                            hud.Push(T("You heard a noise!"), Gold);
                        }
                    }
                    var from = e.PlayerId == me && thrownFrom is Vector3 hand ? hand : PositionOf(Engine.GetPlayer(e.PlayerId));
                    StartCoroutine(Fly(from, Level.World(e.X, e.Y, 0.08f), volume));
                    break;
                case "checkpoint":
                    if (e.PlayerId != Engine.LocalId) break;
                    Level.ReachCheckpoint(Engine.Local.Checkpoint);
                    Haptic(0.5f, 0.15f);
                    sound.Play("checkpoint");
                    hud.Push(T("Checkpoint!"), Toxic);
                    break;
                case "hazard":
                    if (e.PlayerId != Engine.LocalId) break;
                    Haptic(1f, 0.4f);
                    sound.Play("hurt");
                    hud.Flash(new Color(1f, 0.42f, 0f, 0.5f), 0.3f);
                    hud.Push(T("Ouch! Back to the checkpoint"), Blood);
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
            if (!Settings.Sound.Vibration) return;
            foreach (var device in InputSystem.devices)
                if (device is XRControllerWithRumble rumble) rumble.SendImpulse(amplitude, seconds);
        }

        void Finish(EnginePlayer local)
        {
            over = true;
            CloseTask();
            if (heldStone != null) Destroy(heldStone);
            sound.StopMusic();
            Reward(local);
            resultsAt = Time.time + ResultsDelay;
        }

        /**
         * Pays the match into the profile and hands it to the results screen. Done the moment the match ends, so leaving
         * during the last words loses nothing.
         */
        void Reward(EnginePlayer local)
        {
            var result = Engine.Result(MatchChoice.TournamentId);
            var applied = ProfileStore.Rewards.Apply(ProfileStore.Current, result, ProfileStore.Now);
            ProfileStore.Save(applied.Profile);
            if (applied.TournamentPointsGained > 0)
                TournamentService.AddPoints(result.TournamentId, applied.Profile, applied.TournamentPointsGained);
            MatchChoice.Finished = new FinishedMatch
            {
                Result = result,
                Applied = applied,
                Roster = roster,
                LocalId = local.Id,
                RoomCode = roomCode,
                Players = Engine.Players.Select(p => new FinishedPlayer
                {
                    Name = p.Name,
                    SkinId = p.SkinId,
                    Role = p.Role,
                    IsBot = p.IsBot,
                    IsLocal = p == local,
                    Infections = p.Infections,
                    Tasks = p.CompletedStations.Count,
                }).ToList(),
            };
        }

        /** The screenshot tour: the match clock runs out now. */
        public void PreviewEnd()
        {
            Frozen = false;
            if (!Obstacle) clockBase += Engine.EndsAt - NowMs + 1000;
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
                var feet = Level.World(local.X, local.Y);
                if (Level.Wading(feet))
                {
                    if (Settings.Sound.Footsteps) sound.Play("squelch", 0.8);
                    Level.Splash(feet);
                    Haptic(0.2f, 0.06f);
                }
                else if (Settings.Sound.Footsteps) sound.Play(zombie ? "zstep" : foot ? "step1" : "step2", zombie ? 0.55 : 0.4);
            }

            if (Obstacle) return; // alone on the course: no countdown, nobody to hear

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
            Level.SoftLight = local.Role == Core.Role.Zombie;
            Level.Tick(head.position, Time.time);
            if (Obstacle) Level.MoveSaws(Engine.SawPositions, Time.time);
            Chomp(bites.Tick());
            body.Update(Engine, Engine.Local, Level.World(Engine.Local.X, Engine.Local.Y, 0.9f * Hop(Engine.Local)), Time.deltaTime);
            Hands();
            foreach (var view in views)
            {
                var p = Engine.GetPlayer(view.Id);
                view.Update(Engine, p, local, Level.World(p.X, p.Y, 0.9f * Hop(p)), head, Time.deltaTime);
            }
            Beams(local);

            var zombie = local.Role == Core.Role.Zombie;
            // The engine's vision radius becomes fog: what is farther than that fades into the dark.
            var vision = (float)(Engine.VisionRadius(local) / rules.TILE) * LevelBuilder.MetersPerTile;
            if (Obstacle) vision = CourseSight; // nothing hunts here: see the traps coming
            RenderSettings.fogDensity = Mathf.Lerp(RenderSettings.fogDensity, 1.15f / vision, 1 - Mathf.Exp(-Time.deltaTime * 4));
            RenderSettings.ambientLight = zombie ? new Color(0.52f, 0.62f, 0.48f) : new Color(0.15f, 0.165f, 0.195f);
            RenderSettings.fogColor = rig.Head.backgroundColor = zombie ? ZombieFog : SurvivorFog;
            if (sky != null) sky.SetColor("_Horizon", RenderSettings.fogColor);
            if (zombieGrade != null) zombieGrade.enabled = zombie;
            flashlight.enabled = !zombie;
            // At arm's length the full beam burns the task panel white.
            lens.Shine(flashlight, panel == null ? 1f : 1.5f / lens.Intensity, Time.time);
            body.ShowTorch(!zombie && (heldStone == null || stoneRight == vr.LeftFlashlight));

            Markers(local, now);
            Texts(local, now);

            var tint = Color.clear;
            if (Engine.IsFrozen(local)) tint = new Color(0.2f, 0.45f, 0.8f, 0.25f);
            else if (local.IsActive(Effect.Blinded, Engine.Now)) tint = new Color(1, 1, 1, 0.35f);
            hud.Update(XRRig.HeadsetActive, tint);
        }

        void Markers(EnginePlayer local, double now)
        {
            // What can be heard shows as shells of sound in the air, bigger when far so they still read.
            // A thrown stone looks exactly like a survivor, so a zombie cannot tell the decoy from the real thing.
            var head = rig.Head.transform.position;
            void Hear(double x, double y)
            {
                var at = Level.World(x, y, 1.15f);
                waves.Add(at, 1.5f * (1 + Vector3.Distance(head, at) * 0.05f), new Color(0.3f, 0.65f, 1f, 0.75f), Time.time, head);
            }
            waves.Begin();
            if (local.Role == Core.Role.Zombie)
                foreach (var p in Engine.HeardSurvivors(local)) Hear(p.X, p.Y);
            foreach (var n in Engine.ActiveNoises())
                if (local.Role == Core.Role.Survivor || Distance(local, n.X, n.Y) <= data.Num("NOISE_HEAR_RADIUS"))
                {
                    // Nothing to hear until the stone lands.
                    var ground = Level.World(n.X, n.Y);
                    if (flying.Any(f => Mathf.Abs(f.x - ground.x) + Mathf.Abs(f.z - ground.z) < 0.1f)) continue;
                    Hear(n.X, n.Y);
                }
            waves.End();
            Wade(head);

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
        }

        /** Others splash too when they walk through the spill near you. */
        void Wade(Vector3 head)
        {
            foreach (var view in views)
            {
                var p = Engine.GetPlayer(view.Id);
                var feet = Level.World(p.X, p.Y);
                if (!Level.Wading(feet) || (feet - head).sqrMagnitude > 144) continue;
                if (waded.TryGetValue(view.Id, out var last) && (feet - last).sqrMagnitude < 0.8f) continue;
                waded[view.Id] = feet;
                Level.Splash(feet);
            }
        }

        void Texts(EnginePlayer local, double now)
        {
            if (Obstacle) { CourseTexts(local, now); return; }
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
                    + $"\n<size=36>Tasks {local.CompletedStations.Count} · Infections {local.Infections} · Cures {local.Cures}</size>";
            }
            else if (Engine.IsFrozen(local))
                center = T("Frozen! A doctor can still cure you: {1}s", (int)Math.Ceiling(Engine.FrozenLeftMs(local) / 1000));
            else if (!Engine.ZombiesReleased)
                center = $"<size=44>{T(zombie ? "Getting ready to hunt... {1}" : "Run! Zombies released in {1}", (int)Math.Ceiling((Engine.ReleaseAt - now) / 1000))}</size>";
            hud.Center.text = center;

            var station = panel == null && now >= Engine.StartTime && !Engine.IsFrozen(local) ? Engine.UsableStation() : null;
            hud.Prompt.text = station == null ? ""
                : $"{(XRRig.HeadsetActive ? "Trigger" : "F")}: {T((string)data.Tasks["tasks"][station.Type]["title"])}";
            hud.SetProgress(0); // the panel shows its own progress

            var loadout = AbilityManager.Available(local);
            var buttons = XRRig.HeadsetActive ? new[] { "A", "B", "X" } : new[] { "1", "2", "3" };
            for (int i = 0; i < 3; i++)
            {
                if (i >= loadout.Count || panel != null) { hud.Ability(i, "", "", 0, 0); continue; }
                var id = loadout[i];
                var left = AbilityManager.RemainingMs(local, id, Engine.Now);
                var cooling = left > 0 ? (float)(left / AbilityManager.CooldownMs(Engine, local, id)) : 0;
                hud.Ability(i, buttons[i], T(rules.Abilities[id].Name), cooling, (int)Math.Ceiling(left / 1000));
            }
            hud.Stone.text = zombie ? "" : local.StoneUsed ? $"<color=#808080>{T("Thrown")}</color>" : $"[{(XRRig.HeadsetActive ? "Trigger over shoulder" : "G")}] {T("Stone")}";
            hud.Controls.text = XRRig.HeadsetActive ? "" : "WASD move · mouse drag / Q E turn · F task (mouse) · hold G stone · C fists · Space jump · 1 2 3 abilities · Esc menu";
            if (panel != null) hud.Stone.text = hud.Controls.text = ""; // keep the panel clear
        }

        bool Obstacle => Engine.Mode == "obstacle";
        const float CourseSight = 22f; // meters

        /** An obstacle course: the time so far, how often a trap sent you back, and the three medal times. */
        void CourseTexts(EnginePlayer local, double now)
        {
            hud.Role.text = T("Obstacle Course");
            hud.Role.color = Survivor;
            var passed = now < Engine.StartTime ? 0 : (local.FinishedAt ?? now) - Engine.StartTime;
            hud.Timer.text = ShopLogic.FormatSeconds(passed / 1000);
            hud.Timer.color = Color.white;
            var times = data.Maps["maps"].First(m => (string)m["id"] == Engine.Map.Id)["medalTimes"];
            var medals = times == null ? "" : $"\n<color=#ffd23f>{times[0]}s</color>  <color=#d6dbe6>{times[1]}s</color>  <color=#d98a4a>{times[2]}s</color>";
            hud.Counts.text = $"<color=#b4b4c0>✖ {local.Deaths}</color>{medals}";
            hud.Center.text = Engine.Ended ? $"<color=#ffd23f>{T("Finished!")}</color>" : "";
            hud.Prompt.text = hud.Stone.text = "";
            hud.SetProgress(0);
            for (int i = 0; i < 3; i++) hud.Ability(i, "", "", 0, 0);
            hud.Controls.text = XRRig.HeadsetActive ? "" : "WASD move · mouse drag / Q E turn · Space jump · Esc menu";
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

            // Over it while the player is a zombie: flat, without the dark corners.
            zombieGrade = new GameObject("Zombie Grade").AddComponent<Volume>();
            zombieGrade.isGlobal = true;
            zombieGrade.priority = 1;
            var flat = zombieGrade.profile;
            flat.Add<ColorAdjustments>().contrast.Override(-30f);
            flat.Add<UnityEngine.Rendering.Universal.Vignette>().intensity.Override(0.05f);
            flat.Add<Bloom>().intensity.Override(0.25f);
            zombieGrade.enabled = false;
        }

        static Light Flashlight(Transform parent, Lens lens)
        {
            var l = new GameObject("Flashlight").AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.type = LightType.Spot;
            l.shadows = LightShadows.Soft;
            lens.Shine(l, 1, 0);
            return l;
        }

        static Material Overlay(Shader shader, Color color)
        {
            var m = new Material(shader) { enableInstancing = true };
            m.SetColor("_BaseColor", color);
            return m;
        }
    }
}
