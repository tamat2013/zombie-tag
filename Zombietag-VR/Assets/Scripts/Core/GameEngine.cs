// Port of src/engine/GameEngine.ts. The network packet code (serialize / applyRemoteState) is in
// GameEngineNet.cs.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ZombieTag.Core
{
    public sealed class EngineEvent
    {
        public string Type, PlayerId, ById, Ability, TaskType, Winner;
        public double X, Y, TimeMs;
    }

    public sealed class EngineConfig
    {
        public GameMap Map;
        public string Mode = "classic";
        public List<RosterEntry> Roster;
        public string LocalId;
        public bool IsAuthority = true;
        public double StartTime;
        public double? DurationSec, ReleaseDelaySec;
        public string Difficulty = "normal";
        public long Seed;
        public double ZombieSpeed = 1;
        public bool FastAbilities;
        public int? Doctors;
        public int? RulesReleaseDelaySec;
    }

    /** How the match went for one player: what progression pays and counts (MatchResult of src/types.ts). */
    public sealed class MatchResult
    {
        public string Mode, MapId, Winner, TournamentId;
        public bool Won;
        public Role FinalRole, StartRole;
        public int Tasks, Infections, Cures, SecondsSurvived, AbilitiesUsed, DurationSec;
        public Dictionary<string, int> TasksByType = new Dictionary<string, int>();
        public double? ObstacleTimeMs;
        public int? RoundSize, Advancing;
    }

    public sealed partial class GameEngine
    {
        /** Extra infection distance (px) so near-touches count. */
        const double INFECT_SLACK = 34;
        /** Extra infection distance per second of measured network delay (px). */
        const double INFECT_LAG_PX_PER_S = 80;
        const double DEFAULT_REMOTE_LEAD_MS = 100;

        public readonly Rules R;
        public readonly Grid Grid;
        public readonly GameMap Map;
        public readonly string Mode, LocalId;
        public List<EnginePlayer> Players = new List<EnginePlayer>();
        public readonly List<TaskStation> Stations;
        public readonly List<Saw> Saws;
        public List<Vec> SawPositions = new List<Vec>();
        public readonly double StartTime, EndsAt, ReleaseAt, CooldownScale, ZombieSpeedMul;
        public readonly int DoctorCount;
        public double Now;
        public string Winner;
        public double EndedAt;
        public bool Ended => Winner != null;
        public readonly Func<double> Rng;

        List<EngineEvent> events = new List<EngineEvent>();
        readonly Dictionary<string, Vec> prevPos = new Dictionary<string, Vec>();
        readonly List<Vec> survivorSpawns;
        bool released;

        public GameEngine(Rules rules, EngineConfig cfg)
        {
            R = rules;
            Map = cfg.Map;
            Grid = new Grid(rules, cfg.Map);
            Mode = cfg.Mode;
            LocalId = cfg.LocalId;
            StartTime = cfg.StartTime;
            Now = cfg.StartTime;
            Rng = JsMath.Mulberry32(cfg.Seed);
            var duration = cfg.DurationSec ?? (Mode == "training" ? R.TRAINING_DURATION_SEC : R.CLASSIC_DURATION_SEC);
            EndsAt = Mode == "obstacle" ? double.PositiveInfinity : cfg.StartTime + duration * 1000;
            var releaseDelay = cfg.ReleaseDelaySec ?? (Mode == "obstacle" ? 0 : cfg.RulesReleaseDelaySec ?? 5);
            ReleaseAt = cfg.StartTime + releaseDelay * 1000;
            CooldownScale = Mode == "training" || cfg.FastAbilities ? 0.5 : 1;
            ZombieSpeedMul = cfg.ZombieSpeed > 0 ? cfg.ZombieSpeed : 1;
            DoctorCount = cfg.Doctors ?? (int)R.DOCTOR_COUNT;
            Stations = Mode == "obstacle" ? new List<TaskStation>() : Grid.TaskStations();
            Saws = Grid.Saws();

            survivorSpawns = Grid.Spawns(T.SURVIVOR_SPAWN);
            var zSpawns = Grid.Spawns(T.ZOMBIE_SPAWN);
            int zi = 0, si = 0;
            for (int idx = 0; idx < cfg.Roster.Count; idx++)
            {
                var r = cfg.Roster[idx];
                var spawn = r.Role == Role.Zombie && Mode != "obstacle" ? zSpawns[zi++ % zSpawns.Count] : survivorSpawns[si++ % survivorSpawns.Count];
                // Spread players sharing a spawn tile so they don't stack.
                double Jitter(int n) => ((n % 3) - 1) * 10;
                var mods = Modifiers.Build(R, r.SkinPower, r.Upgrades, r.Filter);
                Players.Add(new EnginePlayer
                {
                    Id = r.Id,
                    Name = r.Name,
                    IsBot = r.IsBot,
                    Control = r.Id == cfg.LocalId ? Control.Local : r.IsBot && cfg.IsAuthority ? Control.Ai : Control.Remote,
                    Role = r.Role,
                    StartRole = r.Role,
                    X = spawn.X + Jitter(idx),
                    Y = spawn.Y + Jitter(idx / 3),
                    SkinId = r.SkinId,
                    Outfit = r.Outfit,
                    SurvivorLoadout = r.SurvivorLoadout ?? R.DefaultSurvivorLoadout,
                    ZombieLoadout = r.ZombieLoadout ?? R.DefaultZombieLoadout,
                    Mods = mods,
                    TankShieldAvailable = mods.TankShield,
                    LastNetUpdate = cfg.StartTime,
                    Checkpoint = new Vec(spawn.X, spawn.Y),
                    Difficulty = cfg.Difficulty ?? "normal",
                });
            }
            if (Mode != "obstacle") PickDoctors(cfg.Seed);
        }

        /** Same doctors on every client: survivors sorted by id, shuffled with the shared seed. */
        void PickDoctors(long seed)
        {
            var rng = JsMath.Mulberry32(seed ^ 0x5eed);
            var survivors = Players.Where(p => p.Role == Role.Survivor).OrderBy(p => p.Id, StringComparer.Ordinal).ToList();
            for (int i = survivors.Count - 1; i > 0; i--)
            {
                var j = (int)Math.Floor(rng() * (i + 1));
                (survivors[i], survivors[j]) = (survivors[j], survivors[i]);
            }
            foreach (var p in survivors.Take(DoctorCount)) p.Doctor = true;
        }

        public bool IsFrozen(EnginePlayer p) => IsFrozen(p, Now);

        /** A freshly infected player stays frozen for a few seconds, waiting for a doctor. */
        public bool IsFrozen(EnginePlayer p, double now) =>
            p.Role == Role.Zombie && p.InfectedAt != null && now - p.InfectedAt.Value < R.INFECT_FREEZE_MS;

        public double FrozenLeftMs(EnginePlayer p) => IsFrozen(p) ? R.INFECT_FREEZE_MS - (Now - p.InfectedAt.Value) : 0;

        public EnginePlayer Local => GetPlayer(LocalId);

        public EnginePlayer GetPlayer(string id) => Players.FirstOrDefault(p => p.Id == id);

        /** Time taken off the clock by finished tasks. */
        public double TaskTimeCutMs
        {
            get
            {
                if (double.IsInfinity(EndsAt)) return 0;
                var done = Players.Sum(p => p.CompletedStations.Count);
                return Math.Min(done * R.TASK_TIME_BONUS_SEC * 1000, (EndsAt - StartTime) * R.TASK_TIME_MAX_SHARE);
            }
        }

        public double TimeLeftMs => Math.Max(0, EndsAt - TaskTimeCutMs - Now);
        public double ElapsedMs => Now - StartTime;
        public bool ZombiesReleased => Now >= ReleaseAt;
        public int SurvivorCount => Players.Count(p => p.Role == Role.Survivor);
        public int ZombieCount => Players.Count(p => p.Role == Role.Zombie);

        public double VisionRadius(EnginePlayer p)
        {
            var r = (p.Role == Role.Survivor ? R.SURVIVOR_VISION : R.ZOMBIE_VISION * p.Mods.ZombieVision) * p.Mods.Vision;
            return p.IsActive(Effect.Blinded, Now) ? r * 0.3 : r;
        }

        /** Whether `viewer` can currently see `target` (used for rendering and bot AI). */
        public bool CanSee(EnginePlayer viewer, EnginePlayer target, double now)
        {
            if (viewer == target) return true;
            var d = JsMath.Hypot(viewer.X - target.X, viewer.Y - target.Y);
            if (viewer.Role == target.Role) return d <= VisionRadius(viewer) * 1.4;
            bool Sight() => Grid.HasLineOfSight(viewer.X, viewer.Y, target.X, target.Y);
            if (viewer.Role == Role.Survivor)
            {
                if (viewer.IsActive(Effect.Scan, now)) return true;
                return d <= VisionRadius(viewer) && Sight();
            }
            if (target.IsActive(Effect.Invisible, now)) return d < R.PLAYER_RADIUS * 3;
            if (viewer.IsActive(Effect.Vision, now) && !viewer.IsActive(Effect.Blinded, now)) return true;
            if (d <= viewer.Mods.WallSight && !viewer.IsActive(Effect.Blinded, now)) return true;
            var radius = VisionRadius(viewer) * target.Mods.Detectability;
            return d <= radius && Sight();
        }

        public double SpeedOf(EnginePlayer p)
        {
            var s = (p.Role == Role.Survivor ? R.SURVIVOR_SPEED : R.ZOMBIE_SPEED * p.Mods.ZombieSpeed * ZombieSpeedMul) * p.Mods.Speed;
            if (Mode == "tournament") s *= p.Role == Role.Survivor ? R.TOURNAMENT_SURVIVOR_SPEED_MUL : R.TOURNAMENT_ZOMBIE_SPEED_MUL;
            if (p.IsActive(Effect.Sprint, Now)) s *= 1.6;
            if (p.IsActive(Effect.Frenzy, Now)) s *= 1.35;
            if (p.IsActive(Effect.Dash, Now)) s *= 1.7;
            if (p.IsActive(Effect.Slowed, Now)) s *= 0.5;
            if (Grid.TileAt(Grid.ToTile(p.X), Grid.ToTile(p.Y)) == T.MUD) s *= R.MUD_SLOW;
            return s;
        }

        public bool CanMove(EnginePlayer p)
        {
            if (p.InTask || Ended) return false;
            if (p.RespawnUntil > Now) return false;
            if (IsFrozen(p)) return false;
            if (p.Role == Role.Zombie && p.StartRole == Role.Zombie && !ZombiesReleased) return false;
            return !(Mode == "obstacle" && p.FinishedAt != null);
        }

        /** VR only: in the air over low scenery. */
        public bool IsJumping(EnginePlayer p) => p.JumpUntil > Now;

        /** VR only: a hop over low scenery. False when the player cannot jump right now. */
        public bool Jump(EnginePlayer p)
        {
            if (!CanMove(p) || (p.JumpUntil > 0 && Now < p.JumpUntil + R.JUMP_COOLDOWN_MS)) return false;
            p.JumpUntil = Now + R.JUMP_MS;
            return true;
        }

        void Move(EnginePlayer p, double x, double y)
        {
            double nx = p.X, ny = p.Y;
            Grid.MoveWithCollision(ref nx, ref ny, x, y, IsJumping(p));
            p.X = nx;
            p.Y = ny;
        }

        public void MovePlayer(EnginePlayer p, Vec input, double dt)
        {
            double ix = input.X, iy = input.Y;
            var mag = JsMath.Hypot(ix, iy);
            if (mag > 1) { ix /= mag; iy /= mag; }
            if (!CanMove(p) || mag < 0.05)
            {
                p.Vx = 0;
                p.Vy = 0;
                return;
            }
            var speed = SpeedOf(p);
            p.Vx = ix * speed;
            p.Vy = iy * speed;
            p.Facing = Math.Atan2(iy, ix);
            double fromX = p.X, fromY = p.Y;
            Move(p, p.Vx * dt, p.Vy * dt);
            // VR: bots jump when something low holds them up.
            if (p.Control == Control.Ai && JsMath.Hypot(p.X - fromX, p.Y - fromY) < speed * dt * 0.5
                && Grid.LowAhead(p.X, p.Y, ix, iy)) Jump(p);
        }

        // ---- Abilities, tasks -------------------------------------------------------------------

        /** Applies a buff to a target this client owns. Remote targets get it over the network (VR rooms). */
        public void ApplyEffect(EnginePlayer target, string kind, double durationMs, EnginePlayer from)
        {
            if (target.Control != Control.Remote) ApplyBuff(target.Id, kind, durationMs, from.Id);
            else outbox.Add(new OutgoingBuff { TargetId = target.Id, Kind = kind, DurationMs = durationMs, FromId = from.Id });
        }

        public void ApplyBuff(string targetId, string kind, double durationMs, string fromId)
        {
            var t = GetPlayer(targetId);
            if (t == null || t.Control == Control.Remote) return;
            if (kind == "shield" && t.Role == Role.Survivor) t.Effects[(int)Effect.Shield] = Math.Max(t.Effects[(int)Effect.Shield], Now + durationMs);
            if (kind == "slow" && t.Role == Role.Survivor && !t.IsActive(Effect.Shield, Now)) t.Effects[(int)Effect.Slowed] = Now + durationMs;
            if (kind == "blind" && t.Role == Role.Zombie) t.Effects[(int)Effect.Blinded] = Now + durationMs;
            if (kind == "cure") Cure(t, fromId);
            if (kind == "infect")
            {
                var z = GetPlayer(fromId);
                if (z != null && z.Role == Role.Zombie) Infect(t, z);
            }
        }

        public void Leap(EnginePlayer p, double distance) => Move(p, Math.Cos(p.Facing) * distance, Math.Sin(p.Facing) * distance);

        public void TeleportToSafety(EnginePlayer p)
        {
            var zombies = Players.Where(o => o.Role == Role.Zombie).ToList();
            Vec? best = null;
            double bestD = -1;
            foreach (var s in survivorSpawns)
            {
                var d = zombies.Count > 0 ? zombies.Min(z => JsMath.Hypot(z.X - s.X, z.Y - s.Y)) : 0;
                if (d > bestD) { bestD = d; best = s; }
            }
            if (best == null) return;
            p.X = best.Value.X;
            p.Y = best.Value.Y;
            p.Vx = 0;
            p.Vy = 0;
            if (p.Brain != null) p.Brain.Path = new List<Vec>();
        }

        void Cure(EnginePlayer t, string byId)
        {
            if (!IsFrozen(t) || t.StartRole != Role.Survivor) return;
            t.Role = Role.Survivor;
            t.InfectedAt = null;
            t.InfectedBy = null;
            t.CuredBy = byId;
            var doc = GetPlayer(byId);
            if (doc != null && doc.Control != Control.Remote) doc.Cures++;
            // A doctor healed by another doctor can no longer heal.
            t.Doctor = false;
            t.ClearEffects();
            t.Effects[(int)Effect.Shield] = Now + 2000;
            t.Brain = null;
            events.Add(new EngineEvent { Type = "cured", PlayerId = t.Id, ById = byId });
        }

        public void ActivateAbility(EnginePlayer p, string id)
        {
            if (AbilityManager.Activate(this, p, id, Now)) events.Add(new EngineEvent { Type = "ability", PlayerId = p.Id, Ability = id });
        }

        public void CompleteTask(EnginePlayer p, int stationIndex)
        {
            if (p.Role != Role.Survivor || p.CompletedStations.Contains(stationIndex)) return;
            if (stationIndex < 0 || stationIndex >= Stations.Count) return;
            var s = Stations[stationIndex];
            p.CompletedStations.Add(stationIndex);
            p.TasksByType[s.Type] = (p.TasksByType.TryGetValue(s.Type, out var n) ? n : 0) + 1;
            p.InTask = false;
            events.Add(new EngineEvent { Type = "task", PlayerId = p.Id, TaskType = s.Type });
        }

        // ---- Stone ------------------------------------------------------------------------------

        public bool CanThrowStone(EnginePlayer p) =>
            Mode != "obstacle" && !Ended && p.Role == Role.Survivor && !p.StoneUsed && !p.InTask && Now >= StartTime;

        /** Throws the player's one stone along `angle` (default: facing); it stops before walls. */
        public bool ThrowStone(EnginePlayer p, double? angle = null)
        {
            if (!CanThrowStone(p)) return false;
            var a = angle ?? p.Facing;
            double dx = Math.Cos(a), dy = Math.Sin(a), x = p.X, y = p.Y;
            for (double d = 8; d <= R.STONE_RANGE; d += 8)
            {
                double nx = p.X + dx * d, ny = p.Y + dy * d;
                if (Grid.IsSolid(Grid.TileAt(Grid.ToTile(nx), Grid.ToTile(ny)))) break;
                x = nx;
                y = ny;
            }
            p.StoneUsed = true;
            p.Noise = new Noise { X = x, Y = y, At = Now, Until = Now + R.NOISE_MS };
            events.Add(new EngineEvent { Type = "stone", PlayerId = p.Id, X = x, Y = y });
            return true;
        }

        public IEnumerable<Noise> ActiveNoises() => Players
            .Where(p => p.Noise != null && p.Noise.Until > Now)
            .Select(p => new Noise { X = p.Noise.X, Y = p.Noise.Y, At = p.Noise.At, Until = p.Noise.Until, By = p.Id })
            .ToList();

        /** Survivors close enough to a zombie that it "hears" them. */
        public IEnumerable<EnginePlayer> HeardSurvivors(EnginePlayer z) => z.Role != Role.Zombie
            ? Enumerable.Empty<EnginePlayer>()
            : Players.Where(o => o.Role == Role.Survivor && !o.IsActive(Effect.Invisible, Now)
                && JsMath.Hypot(o.X - z.X, o.Y - z.Y) <= R.SOUND_WAVE_RADIUS * o.Mods.Detectability * z.Mods.Hearing);

        // ---- Local player -----------------------------------------------------------------------

        public bool UseAbility(string id)
        {
            var p = Local;
            if (p == null || Ended) return false;
            var before = p.AbilitiesUsed;
            ActivateAbility(p, id);
            return p.AbilitiesUsed > before;
        }

        /** Station the local player is standing next to and hasn't completed yet. */
        public TaskStation UsableStation()
        {
            var p = Local;
            if (p == null || p.Role != Role.Survivor || Ended) return null;
            TaskStation best = null;
            var bestD = R.TASK_USE_RANGE;
            foreach (var s in Stations)
            {
                if (p.CompletedStations.Contains(s.Index)) continue;
                var d = JsMath.Hypot(s.X - p.X, s.Y - p.Y);
                if (d <= bestD) { best = s; bestD = d; }
            }
            return best;
        }

        public void SetInTask(bool value)
        {
            var p = Local;
            if (p != null) p.InTask = value && p.Role == Role.Survivor;
        }

        // ---- Infection --------------------------------------------------------------------------

        void Infect(EnginePlayer victim, EnginePlayer by)
        {
            if (victim.Role != Role.Survivor) return;
            if (victim.IsActive(Effect.Shield, Now)) return;
            if (victim.TankShieldAvailable)
            {
                victim.TankShieldAvailable = false;
                victim.Effects[(int)Effect.Shield] = Now + 1500;
                events.Add(new EngineEvent { Type = "blocked", PlayerId = victim.Id });
                return;
            }
            victim.Role = Role.Zombie;
            victim.InTask = false;
            victim.InfectedAt = Now;
            victim.InfectedBy = by?.Id;
            victim.ClearEffects();
            victim.Brain = null;
            if (by != null && by.Control != Control.Remote) by.Infections++;
            events.Add(new EngineEvent { Type = "infected", PlayerId = victim.Id, ById = by?.Id });
        }

        void CheckInfections()
        {
            if (Mode == "obstacle") return;
            foreach (var victim in Players)
            {
                if (victim.Role != Role.Survivor) continue;
                var remoteVictim = victim.Control == Control.Remote;
                foreach (var z in Players)
                {
                    if (z.Role != Role.Zombie) continue;
                    if (remoteVictim && z.Control == Control.Remote) continue;
                    if (z.StartRole == Role.Zombie && !ZombiesReleased) continue;
                    if (IsFrozen(z)) continue;
                    var remoteOne = remoteVictim ? victim : z.Control == Control.Remote ? z : null;
                    var lagMs = remoteOne != null ? Math.Min(400, remoteOne.NetDelayMs ?? DEFAULT_REMOTE_LEAD_MS) : 0;
                    var reach = R.PLAYER_RADIUS * 2 + R.INFECT_REACH * z.Mods.Reach * 2 + INFECT_SLACK + (lagMs / 1000) * INFECT_LAG_PX_PER_S;
                    if (ClosestApproach(victim, z) <= reach)
                    {
                        if (!remoteVictim) Infect(victim, z);
                        else pendingInfect[victim.Id] = (z.Id, Now + 1200);
                        break;
                    }
                }
            }
            ResendInfections();
            foreach (var p in Players) prevPos[p.Id] = new Vec(p.X, p.Y);
        }

        /** Smallest distance between two players during the last tick, so a quick touch is never missed. */
        double ClosestApproach(EnginePlayer a, EnginePlayer b)
        {
            var end = JsMath.Hypot(a.X - b.X, a.Y - b.Y);
            if (!prevPos.TryGetValue(a.Id, out var pa) || !prevPos.TryGetValue(b.Id, out var pb)) return end;
            double r0x = pa.X - pb.X, r0y = pa.Y - pb.Y;
            double dx = a.X - b.X - r0x, dy = a.Y - b.Y - r0y;
            var len2 = dx * dx + dy * dy;
            if (len2 < 1e-6) return end;
            var t = Math.Max(0, Math.Min(1, -(r0x * dx + r0y * dy) / len2));
            return Math.Min(end, JsMath.Hypot(r0x + t * dx, r0y + t * dy));
        }

        /** Doctors heal frozen zombies by touching them. */
        void CheckCures()
        {
            if (Mode == "obstacle") return;
            foreach (var z in Players)
            {
                if (z.Control == Control.Remote || !IsFrozen(z) || z.StartRole != Role.Survivor) continue;
                var doc = Players.FirstOrDefault(d => d.Doctor && d.Role == Role.Survivor
                    && JsMath.Hypot(d.X - z.X, d.Y - z.Y) <= R.PLAYER_RADIUS * 2 + R.HEAL_REACH);
                if (doc != null) Cure(z, doc.Id);
            }
        }

        void ObstacleInteractions(EnginePlayer p)
        {
            if (p.FinishedAt != null || p.RespawnUntil > Now) return;
            int cx = Grid.ToTile(p.X), cy = Grid.ToTile(p.Y);
            var tile = Grid.TileAt(cx, cy);
            if (tile == T.CHECKPOINT && (Grid.ToTile(p.Checkpoint.X) != cx || Grid.ToTile(p.Checkpoint.Y) != cy))
            {
                p.Checkpoint = Grid.TileCenter(cx, cy);
                events.Add(new EngineEvent { Type = "checkpoint", PlayerId = p.Id });
            }
            if (tile == T.FINISH)
            {
                p.FinishedAt = Now;
                events.Add(new EngineEvent { Type = "finish", PlayerId = p.Id, TimeMs = Now - StartTime });
                return;
            }
            var hitSaw = SawPositions.Any(s => JsMath.Hypot(s.X - p.X, s.Y - p.Y) < R.SAW_RADIUS + R.PLAYER_RADIUS - 4);
            if (tile == T.HAZARD || hitSaw)
            {
                p.Deaths++;
                p.X = p.Checkpoint.X;
                p.Y = p.Checkpoint.Y;
                p.RespawnUntil = Now + 700;
                p.ClearEffects();
                events.Add(new EngineEvent { Type = "hazard", PlayerId = p.Id });
            }
        }

        public void ForceEnd(string winner)
        {
            if (Ended) return;
            Winner = winner;
            EndedAt = Now;
            events.Add(new EngineEvent { Type = "end", Winner = winner });
        }

        // ---- Main loop --------------------------------------------------------------------------

        public void Update(double now, Vec input)
        {
            var dt = Math.Min(0.05, Math.Max(0, (now - Now) / 1000));
            Now = now;
            if (Ended) return;

            if (!released && ZombiesReleased)
            {
                released = true;
                if (Mode != "obstacle") events.Add(new EngineEvent { Type = "released" });
            }

            var t = (now - StartTime) / 1000;
            SawPositions = Saws.Select(s => Grid.SawPosition(s, t, R.SAW_PERIOD_SEC)).ToList();

            foreach (var p in Players)
            {
                if (p.Control == Control.Local) MovePlayer(p, input, dt);
                else if (p.Control == Control.Ai) MovePlayer(p, Bots.Update(this, p, now), dt);
                else FollowNet(p, dt);
                if (Mode == "obstacle" && p.Control != Control.Remote) ObstacleInteractions(p);
            }

            CheckCures();
            CheckInfections();
            CheckEnd();
        }

        void CheckEnd()
        {
            if (Ended) return;
            if (Mode == "obstacle")
            {
                if (Local != null && Local.FinishedAt != null) ForceEnd("finish");
                return;
            }
            int survivors = SurvivorCount, zombies = ZombieCount;
            if (survivors == 0) ForceEnd("zombie");
            else if (TimeLeftMs <= 0) ForceEnd("survivor");
            else if (zombies == 0 && ZombiesReleased) ForceEnd("survivor");
        }

        /** The result of the local player, or of `playerId`. */
        public MatchResult Result(string tournamentId = null, string playerId = null)
        {
            var p = GetPlayer(playerId ?? LocalId);
            var winner = Winner ?? "none";
            var end = Ended ? EndedAt : Now;
            // Math.round of JavaScript: halves go up.
            int Seconds(double ms) => (int)Math.Floor(ms / 1000 + 0.5);
            string Side(Role role) => role == Role.Zombie ? "zombie" : "survivor";
            var won = false;
            if (winner == "finish") won = true;
            // Knockout tournament: you advance with the team you started on, even if you got infected.
            else if (Mode == "tournament") won = winner == Side(p.StartRole);
            else if (winner == "survivor") won = p.Role == Role.Survivor;
            else if (winner == "zombie") won = p.Role == Role.Zombie;
            return new MatchResult
            {
                Mode = Mode,
                MapId = Map.Id,
                Won = won,
                Winner = winner,
                FinalRole = p.Role,
                StartRole = p.StartRole,
                Tasks = p.CompletedStations.Count(i => i >= 0),
                TasksByType = new Dictionary<string, int>(p.TasksByType),
                Infections = p.Infections,
                Cures = p.Cures,
                SecondsSurvived = p.StartRole == Role.Survivor ? Math.Max(0, Seconds((p.InfectedAt ?? end) - StartTime)) : 0,
                AbilitiesUsed = p.AbilitiesUsed,
                DurationSec = Seconds(end - StartTime),
                ObstacleTimeMs = p.FinishedAt - StartTime,
                TournamentId = tournamentId,
                RoundSize = Mode == "tournament" ? Players.Count : (int?)null,
                Advancing = Mode == "tournament" ? Players.Count(o => Side(o.StartRole) == winner) : (int?)null,
            };
        }

        public List<EngineEvent> DrainEvents()
        {
            var e = events;
            events = new List<EngineEvent>();
            return e;
        }

        /** Picks starting zombies: roughly one per five players, at least one. */
        public static Dictionary<string, Role> AssignRoles(IList<string> ids, Func<double> rng, int count = 0)
        {
            var auto = Math.Max(1, (int)JsMath.Round(ids.Count / 5.0));
            var zombieCount = count > 0 ? Math.Max(1, Math.Min(count, ids.Count - 1)) : auto;
            var zombies = new HashSet<string>(JsMath.Shuffle(ids, rng).Take(zombieCount));
            return ids.ToDictionary(id => id, id => zombies.Contains(id) ? Role.Zombie : Role.Survivor);
        }
    }
}
