// Port of src/engine/entities.ts and the modifiers of src/engine/abilities.ts.
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace ZombieTag.Core
{
    public enum Role { Survivor, Zombie }

    public enum Effect { Sprint, Shield, Scan, Invisible, Dash, Vision, Slowed, Frenzy, Blinded }

    public enum Control { Local, Remote, Ai }

    public sealed class Modifiers
    {
        public double Speed, Cooldown, Vision, Task, Reach, MedicCooldown, DashCooldown, Detectability;
        public bool TankShield;
        public double ZombieSpeed, ZombieVision, Hearing, WallSight;

        public static Modifiers Build(Rules r, string skinPower, IReadOnlyDictionary<string, int> upgrades, string filter)
        {
            double Lvl(string id) => upgrades != null && upgrades.TryGetValue(id, out var v) ? Math.Max(0, v) : 0;
            double Per(string id) => (double)r.Data.Upgrades["upgrades"].First(u => (string)u["id"] == id)["perLevel"];
            var m = new Modifiers
            {
                Speed = 1 + Lvl("speed") * Per("speed"),
                Cooldown = 1 - Lvl("cooldown") * Per("cooldown"),
                Vision = 1 + Lvl("vision") * Per("vision"),
                Task = 1 + Lvl("taskSpeed") * Per("taskSpeed"),
                Reach = 1 + Lvl("reach") * Per("reach"),
                MedicCooldown = 1 - Lvl("firstAid") * Per("firstAid"),
                DashCooldown = 1 - Lvl("bloodPump") * Per("bloodPump"),
                Detectability = 1 - Lvl("stealth") * Per("stealth"),
                TankShield = false,
                ZombieSpeed = 1 + Lvl("rotLegs") * Per("rotLegs"),
                ZombieVision = 1 + Lvl("deadEyes") * Per("deadEyes"),
                Hearing = 1 + Lvl("keenEars") * Per("keenEars"),
                WallSight = 0,
            };
            // Filter perks only touch zombie-side stats, so they never help a survivor.
            var bonus = r.Data.Filters["filters"].FirstOrDefault(f => (string)f["id"] == filter)?["bonus"] as JObject ?? new JObject();
            m.ZombieVision *= (double?)bonus["zombieVision"] ?? 1;
            m.ZombieSpeed *= (double?)bonus["zombieSpeed"] ?? 1;
            m.Hearing *= (double?)bonus["hearing"] ?? 1;
            m.Reach *= (double?)bonus["reach"] ?? 1;
            m.DashCooldown *= (double?)bonus["dashCooldown"] ?? 1;
            m.WallSight = (double?)bonus["wallSight"] ?? 0;
            switch (skinPower)
            {
                case "swift": m.Speed *= 1.08; break;
                case "healer": m.MedicCooldown *= 0.7; break;
                case "tank": m.TankShield = true; break;
                case "ghost": m.Detectability *= 0.7; break;
                case "alpha": m.DashCooldown *= 0.7; break;
                case "hunter": m.Reach *= 1.15; break;
                case "scout": m.Vision *= 1.15; break;
                case "engineer": m.Task *= 1.25; break;
                case "master": m.Cooldown *= 0.85; break;
                case "brute": m.ZombieSpeed *= 1.08; break;
            }
            return m;
        }
    }

    public sealed class Noise
    {
        public double X, Y, At, Until;
        public string By;
    }

    public sealed class BotBrain
    {
        public string Mode = "idle";
        public List<Vec> Path = new List<Vec>();
        public Vec? Goal;
        public double RepathAt, NextThinkAt;
        public string TargetId;
        public (double X, double Y, double At)? LastSeen;
        public int? StationIndex;
        public double? WorkUntil;
        public (double X, double Y, double At) Stuck;
        public string HeardNoise;
        public double? DistractedUntil;
    }

    public sealed class RosterEntry
    {
        public string Id, Name, SkinId, SkinPower, Outfit, Filter;
        public bool IsBot;
        public Role Role;
        public List<string> SurvivorLoadout, ZombieLoadout;
        public Dictionary<string, int> Upgrades;
        public RosterEntry Copy() => (RosterEntry)MemberwiseClone();
    }

    public sealed class EnginePlayer
    {
        public string Id, Name, SkinId, Outfit, Difficulty, InfectedBy, CuredBy;
        public bool IsBot, TankShieldAvailable, Doctor, StoneUsed, InTask;
        public Control Control;
        public Role Role, StartRole;
        public double X, Y, Vx, Vy, Facing, LastNetUpdate, RespawnUntil;
        /** VR only: in the air over low scenery until this time. */
        public double JumpUntil;
        public List<string> SurvivorLoadout, ZombieLoadout;
        public readonly Dictionary<string, double> Cooldowns = new Dictionary<string, double>();
        public double[] Effects = new double[9];
        public Modifiers Mods;
        public readonly List<int> CompletedStations = new List<int>();
        public readonly Dictionary<string, int> TasksByType = new Dictionary<string, int>();
        public int Infections, Cures, Deaths, AbilitiesUsed;
        public double? InfectedAt, FinishedAt, NetDelayMs;
        public Noise Noise;
        public Vec Checkpoint;
        public Vec? NetTarget;
        /** The last packet of a remote player: where it was and when it was sent. */
        public (double X, double Y, double T)? NetPrev;
        public BotBrain Brain;

        public bool IsActive(Effect e, double now) => Effects[(int)e] > now;
        public void ClearEffects() => Effects = new double[9];
    }
}
