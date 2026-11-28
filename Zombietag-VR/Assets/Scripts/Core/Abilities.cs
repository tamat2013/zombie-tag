// Port of the AbilityManager in src/engine/abilities.ts.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ZombieTag.Core
{
    public static class AbilityManager
    {
        /** Abilities whose cooldown the medic perks (Healer skin, First Aid upgrade) shorten. */
        static readonly string[] MEDIC_LIKE = { "medic", "bubble" };
        /** Abilities whose cooldown the dash perks (Alpha skin, Blood Pump upgrade, Frost filter) shorten. */
        static readonly string[] DASH_LIKE = { "dash", "rage", "lunge" };

        static readonly Dictionary<string, Effect> EFFECT_FOR = new Dictionary<string, Effect>
        {
            { "sprint", Effect.Sprint }, { "scan", Effect.Scan }, { "invisibility", Effect.Invisible }, { "dash", Effect.Dash },
            { "zombieVision", Effect.Vision }, { "frenzy", Effect.Frenzy }, { "bubble", Effect.Shield },
            { "adrenaline", Effect.Sprint }, { "cloak", Effect.Invisible }, { "rage", Effect.Dash }, { "sniff", Effect.Vision },
        };

        public static List<string> Available(EnginePlayer p) => p.Role == Role.Survivor ? p.SurvivorLoadout : p.ZombieLoadout;

        public static double CooldownMs(GameEngine w, EnginePlayer p, string id)
        {
            var mul = p.Mods.Cooldown * w.CooldownScale;
            if (MEDIC_LIKE.Contains(id)) mul *= p.Mods.MedicCooldown;
            if (DASH_LIKE.Contains(id)) mul *= p.Mods.DashCooldown;
            return w.R.Abilities[id].CooldownSec * 1000 * mul;
        }

        public static double RemainingMs(EnginePlayer p, string id, double now) =>
            Math.Max(0, (p.Cooldowns.TryGetValue(id, out var at) ? at : 0) - now);

        public static bool CanUse(GameEngine w, EnginePlayer p, string id, double now)
        {
            if (!w.R.Abilities.TryGetValue(id, out var def) || def.Role != (p.Role == Role.Survivor ? "survivor" : "zombie")) return false;
            if (!Available(p).Contains(id)) return false;
            if (p.InTask || p.RespawnUntil > now) return false;
            return RemainingMs(p, id, now) <= 0;
        }

        public static bool Activate(GameEngine w, EnginePlayer p, string id, double now)
        {
            if (!CanUse(w, p, id, now)) return false;
            var def = w.R.Abilities[id];
            var dur = def.DurationSec * 1000;
            p.Cooldowns[id] = now + CooldownMs(w, p, id);
            p.AbilitiesUsed++;
            if (EFFECT_FOR.TryGetValue(id, out var effect)) p.Effects[(int)effect] = now + dur;
            bool Near(EnginePlayer o) => !(JsMath.Hypot(o.X - p.X, o.Y - p.Y) > def.Radius);
            if (id == "medic")
            {
                p.Effects[(int)Effect.Shield] = Math.Max(p.Effects[(int)Effect.Shield], now + dur);
                foreach (var other in w.Players)
                {
                    if (other == p || !Near(other)) continue;
                    if (other.Role == Role.Survivor) w.ApplyEffect(other, "shield", dur, p);
                }
            }
            if (id == "roar" || id == "howl")
                foreach (var other in w.Players)
                    if (other.Role == Role.Survivor && Near(other)) w.ApplyEffect(other, "slow", dur, p);
            if (id == "smoke" || id == "flashbang")
                foreach (var other in w.Players)
                    if (other.Role == Role.Zombie && Near(other)) w.ApplyEffect(other, "blind", dur, p);
            if (id == "teleport") w.TeleportToSafety(p);
            if (id == "leap") w.Leap(p, w.R.LEAP_DISTANCE);
            if (id == "lunge") w.Leap(p, w.R.LUNGE_DISTANCE);
            return true;
        }

        /** Recommendation for the current moment, or null when nothing is worth using. */
        public static string Suggest(GameEngine w, EnginePlayer p, double now)
        {
            var ready = Available(p).Where(id => CanUse(w, p, id, now)).ToList();
            if (ready.Count == 0) return null;
            double Dist(EnginePlayer o) => JsMath.Hypot(o.X - p.X, o.Y - p.Y);
            var enemies = w.Players.Where(o => o.Role != p.Role && !w.IsFrozen(o, now) && w.CanSee(p, o, now)).ToList();
            double nd = double.PositiveInfinity;
            EnginePlayer no = null;
            foreach (var o in enemies)
            {
                var d = Dist(o);
                if (d < nd) { nd = d; no = o; }
            }
            bool Has(string id) => ready.Contains(id);
            if (p.Role == Role.Survivor)
            {
                if (p.IsActive(Effect.Shield, now) || p.IsActive(Effect.Sprint, now) || p.IsActive(Effect.Invisible, now)) return null;
                var allies = w.Players.Count(o => o != p && o.Role == Role.Survivor && Dist(o) < 170);
                if (nd < 110)
                {
                    if (Has("medic") && allies > 0) return "medic";
                    foreach (var id in new[] { "flashbang", "smoke", "bubble", "invisibility", "cloak", "sprint", "adrenaline", "teleport", "medic" })
                        if (Has(id)) return id;
                }
                if (nd < 170 && Has("sprint")) return "sprint";
                if (nd < 200 && Has("adrenaline")) return "adrenaline";
                if (enemies.Count == 0 && Has("scan")) return "scan";
                return null;
            }
            if (p.IsActive(Effect.Dash, now) || p.IsActive(Effect.Frenzy, now)) return null;
            var close = w.Players.Count(o => o.Role == Role.Survivor && Dist(o) < 170);
            var far = w.Players.Count(o => o.Role == Role.Survivor && !w.IsFrozen(o, now) && Dist(o) < 300);
            if (close > 0 && Has("roar")) return "roar";
            if (far >= 2 && Has("howl")) return "howl";
            if (no != null && nd < 190 && Has("dash")) return "dash";
            if (no != null && nd < 220 && Has("rage")) return "rage";
            if (no != null && nd > 60 && nd < 120 && Has("lunge"))
                if (Math.Cos(Math.Atan2(no.Y - p.Y, no.X - p.X) - p.Facing) > 0.9) return "lunge";
            if (no != null && nd > 90 && nd < 170 && Has("leap"))
                if (Math.Cos(Math.Atan2(no.Y - p.Y, no.X - p.X) - p.Facing) > 0.9) return "leap";
            if (no != null && nd < 320 && Has("frenzy")) return "frenzy";
            if (enemies.Count == 0 && Has("zombieVision")) return "zombieVision";
            if (enemies.Count == 0 && Has("sniff")) return "sniff";
            return null;
        }
    }
}
