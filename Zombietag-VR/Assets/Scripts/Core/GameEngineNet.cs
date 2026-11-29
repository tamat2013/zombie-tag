// The networking half of src/engine/GameEngine.ts: what a client publishes about the players it owns
// and how it applies what others publish. The packet has the same fields as the regular game's
// NetPlayerState, plus `j` (VR only: milliseconds left in a jump).
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace ZombieTag.Core
{
    /** A buff for a player another device owns. */
    public sealed class OutgoingBuff
    {
        public string TargetId, Kind, FromId;
        public double DurationMs;
    }

    public sealed partial class GameEngine
    {
        const double MAX_REMOTE_LEAD_MS = 500;
        /** The effect names on the wire, in the order of the Effect enum. */
        static readonly string[] EffectKeys = { "sprint", "shield", "scan", "invisible", "dash", "vision", "slowed", "frenzy", "blinded" };

        List<OutgoingBuff> outbox = new List<OutgoingBuff>();
        readonly Dictionary<string, double> lastInfectSent = new Dictionary<string, double>();
        /** Touches on remote players that are not yet confirmed: resent until the victim turns into a zombie. */
        readonly Dictionary<string, (string FromId, double Until)> pendingInfect = new Dictionary<string, (string, double)>();

        // Math.round of JavaScript: halves go up.
        static long Round(double v) => (long)Math.Floor(v + 0.5);

        public JObject Serialize(EnginePlayer p)
        {
            var e = new JObject();
            for (int k = 0; k < EffectKeys.Length; k++)
            {
                var rem = p.Effects[k] - Now;
                if (rem > 0) e[EffectKeys[k]] = Round(rem);
            }
            var packet = new JObject
            {
                ["x"] = Round(p.X),
                ["y"] = Round(p.Y),
                ["f"] = Round(p.Facing * 100) / 100.0,
                ["r"] = p.Role == Role.Survivor ? "s" : "z",
                ["e"] = e,
                ["t"] = p.CompletedStations.Count,
                ["i"] = p.Infections,
                ["ib"] = p.InfectedBy,
                ["ia"] = p.InfectedAt == null ? JValue.CreateNull() : new JValue(Round(Now - p.InfectedAt.Value)),
                ["it"] = p.InTask,
                ["d"] = p.Doctor ? 1 : 0,
                ["cb"] = p.CuredBy,
                ["su"] = p.StoneUsed ? 1 : 0,
                ["ts"] = Round(Now),
                ["n"] = p.Noise != null && p.Noise.Until > Now
                    ? new JArray(Round(p.Noise.X), Round(p.Noise.Y), Round(p.Noise.Until - Now))
                    : (JToken)JValue.CreateNull(),
            };
            if (IsJumping(p)) packet["j"] = Round(p.JumpUntil - Now);
            return packet;
        }

        /** Players whose state this client publishes: itself, plus bots when authoritative. */
        public IEnumerable<EnginePlayer> OwnedPlayers() => Players.Where(p => p.Control != Control.Remote);

        /** Applies another device's packet. Missing fields count as empty: the database drops nulls. */
        public void ApplyRemoteState(string id, JObject s)
        {
            var p = GetPlayer(id);
            if (p == null || p.Control != Control.Remote || s == null) return;
            if (s["x"] == null || s["y"] == null) return;
            var newRole = (string)s["r"] == "s" ? Role.Survivor : Role.Zombie;
            var infectedBy = (string)s["ib"];
            var curedBy = (string)s["cb"];
            if (p.Role == Role.Survivor && newRole == Role.Zombie)
            {
                p.InfectedAt = Now - ((double?)s["ia"] ?? 0);
                p.InfectedBy = infectedBy;
                var by = string.IsNullOrEmpty(infectedBy) ? null : GetPlayer(infectedBy);
                if (by != null && by.Control != Control.Remote) by.Infections++;
                events.Add(new EngineEvent { Type = "infected", PlayerId = p.Id, ById = infectedBy });
            }
            else if (p.Role == Role.Zombie && newRole == Role.Survivor)
            {
                p.InfectedAt = null;
                p.InfectedBy = null;
                if (!string.IsNullOrEmpty(curedBy))
                {
                    p.CuredBy = curedBy;
                    var doc = GetPlayer(curedBy);
                    if (doc != null && doc.Control != Control.Remote) doc.Cures++;
                    events.Add(new EngineEvent { Type = "cured", PlayerId = p.Id, ById = curedBy });
                }
            }
            p.Role = newRole;
            // Dead reckoning: a packet is already old when it arrives. Measure how old (from the server
            // timestamp it carries) and draw the player that far ahead along their movement.
            double sx = (double)s["x"], sy = (double)s["y"];
            double tx = sx, ty = sy;
            var ts = (double?)s["ts"];
            var stamp = ts ?? Now;
            if (ts != null)
            {
                var age = Math.Min(MAX_REMOTE_LEAD_MS, Math.Max(0, Now - ts.Value));
                p.NetDelayMs = p.NetDelayMs == null ? age : p.NetDelayMs.Value * 0.8 + age * 0.2;
            }
            var jumpLeft = (double?)s["j"] ?? 0;
            p.JumpUntil = jumpLeft > 0 ? Now + jumpLeft : 0;
            if (p.NetPrev is { } prev && stamp > prev.T && stamp - prev.T < 400)
            {
                var dtSec = (stamp - prev.T) / 1000;
                double vx = (sx - prev.X) / dtSec, vy = (sy - prev.Y) / dtSec;
                var v = JsMath.Hypot(vx, vy);
                const double maxV = 420;
                if (v > maxV) { vx *= maxV / v; vy *= maxV / v; }
                var leadMs = Math.Min(MAX_REMOTE_LEAD_MS, (p.NetDelayMs ?? DEFAULT_REMOTE_LEAD_MS) + 50);
                Grid.MoveWithCollision(ref tx, ref ty, vx * leadMs / 1000, vy * leadMs / 1000, IsJumping(p));
            }
            p.NetPrev = (sx, sy, stamp);
            p.NetTarget = new Vec(tx, ty);
            p.Facing = (double?)s["f"] ?? p.Facing;
            p.InTask = (bool?)s["it"] ?? false;
            if (s["d"] != null) p.Doctor = (int)s["d"] == 1;
            if (((int?)s["su"] ?? 0) == 1) p.StoneUsed = true;
            if (s["n"] is JArray n && n.Count == 3 && !(p.Noise != null && p.Noise.Until > Now))
            {
                double nx = (double)n[0], ny = (double)n[1], left = (double)n[2];
                p.Noise = new Noise { X = nx, Y = ny, At = Now - (R.NOISE_MS - left), Until = Now + left };
                events.Add(new EngineEvent { Type = "stone", PlayerId = p.Id, X = nx, Y = ny });
            }
            p.ClearEffects();
            if (s["e"] is JObject effects)
                for (int k = 0; k < EffectKeys.Length; k++)
                {
                    var rem = (double?)effects[EffectKeys[k]] ?? 0;
                    if (rem > 0) p.Effects[k] = Now + rem;
                }
            p.Infections = Math.Max(p.Infections, (int?)s["i"] ?? 0);
            var tasks = (int?)s["t"] ?? 0;
            // A task finished on another device cuts the shared clock here too, so tell the player.
            if (tasks > p.CompletedStations.Count) events.Add(new EngineEvent { Type = "teamTask", PlayerId = p.Id });
            while (p.CompletedStations.Count < tasks) p.CompletedStations.Add(-1 - p.CompletedStations.Count);
            p.LastNetUpdate = Now;
        }

        public void RemovePlayer(string id) => Players.RemoveAll(p => p.Id == id);

        /** Moves a remote player towards the last place its owner reported. */
        void FollowNet(EnginePlayer p, double dt)
        {
            if (p.NetTarget is not { } target) return;
            double dx = target.X - p.X, dy = target.Y - p.Y;
            if (JsMath.Hypot(dx, dy) > 160)
            {
                p.X = target.X;
                p.Y = target.Y;
                return;
            }
            var k = Math.Min(1, dt * 18);
            p.X += dx * k;
            p.Y += dy * k;
        }

        /** A touch is never lost: keep telling the victim's device until the infection shows up there. */
        void ResendInfections()
        {
            foreach (var victimId in pendingInfect.Keys.ToList())
            {
                var pend = pendingInfect[victimId];
                var v = GetPlayer(victimId);
                if (v == null || v.Role != Role.Survivor || Now > pend.Until)
                {
                    pendingInfect.Remove(victimId);
                    lastInfectSent.Remove(victimId);
                }
                else if (!lastInfectSent.TryGetValue(victimId, out var sent) || sent + 250 <= Now)
                {
                    lastInfectSent[victimId] = Now;
                    outbox.Add(new OutgoingBuff { TargetId = victimId, Kind = "infect", DurationMs = 0, FromId = pend.FromId });
                }
            }
        }

        public List<OutgoingBuff> DrainOutbox()
        {
            var o = outbox;
            outbox = new List<OutgoingBuff>();
            return o;
        }
    }
}
