// Port of src/logic/tournaments.ts. The schedule is computed from the clock so every player agrees on it without a
// server. Everything it counts comes from tournaments.json.
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using ZombieTag.Core;

namespace ZombieTag.Logic
{
    public sealed class Tournament
    {
        public string Id, Name, Description, Icon;
        public long StartsAt, EndsAt;
        /** [champion, final loser, semi-final loser, everyone else]. */
        public JArray Prizes;
    }

    public struct TournamentGroup
    {
        public int Index;
        public double StartsAt, JoinEndsAt;
    }

    /** What a knockout round means: "advance" (to NextSize players), "champion" or "out" (Place 2, 3 or 4). */
    public sealed class Knockout
    {
        public string Kind;
        public int NextSize, Place;
    }

    public sealed class Tournaments
    {
        const long HOUR = 3600_000;

        readonly JObject data;
        readonly TimeZoneInfo zone;

        /** `data` is tournaments.json. */
        public Tournaments(JObject data, TimeZoneInfo zone = null)
        {
            this.data = data;
            this.zone = zone ?? TimeZoneInfo.Local;
        }

        Tournament Make(string kind, long start)
        {
            var def = data["kinds"].First(k => (string)k["kind"] == kind);
            var wall = Clock.Wall(start, zone);
            return new Tournament
            {
                Id = kind + "-" + Clock.Format(wall, kind == "rush" ? "yyyyMMdd-HH" : "yyyyMMdd"),
                Name = (string)def["name"],
                Description = (string)def["description"],
                Icon = (string)def["icon"],
                StartsAt = start,
                EndsAt = start + (long)def["durationMs"],
                Prizes = (JArray)def["prizes"],
            };
        }

        /** Tournaments that ended lately, are running, or start soon. */
        public List<Tournament> List(double now)
        {
            var list = new List<Tournament>();
            var wall = Clock.Wall(now, zone);
            var schedule = data["schedule"];

            var rush = schedule["rush"];
            var every = (int)rush["everyHours"];
            var first = Clock.Epoch(wall.Date.AddHours(wall.Hour - wall.Hour % every), zone);
            for (var i = (int)rush["from"]; i <= (int)rush["to"]; i++) list.Add(Make("rush", first + i * every * HOUR));

            var night = schedule["night"];
            for (var i = (int)night["from"]; i <= (int)night["to"]; i++)
                list.Add(Make("night", Clock.Epoch(wall.Date.AddDays(i).AddHours((int)night["hour"]), zone)));

            var cup = schedule["cup"];
            var back = ((int)wall.DayOfWeek + 7 - (int)cup["weekday"]) % 7;
            for (var i = (int)cup["from"]; i <= (int)cup["to"]; i++)
                list.Add(Make("cup", Clock.Epoch(wall.Date.AddDays(i * 7 - back).AddHours((int)cup["hour"]), zone)));

            var past = (int)schedule["listPastHours"] * HOUR;
            var ahead = (int)schedule["listAheadHours"] * HOUR;
            return list.Where(t => t.EndsAt > now - past && t.StartsAt < now + ahead).OrderBy(t => t.StartsAt).ToList();
        }

        public Tournament ById(string id, double now)
        {
            // Look a week around `now` so recently ended tournaments can still be claimed.
            for (var off = -7; off <= 2; off++)
            {
                var found = List(now + off * 24 * HOUR).FirstOrDefault(t => t.Id == id);
                if (found != null) return found;
            }
            return null;
        }

        public static string Status(Tournament t, double now) => now < t.StartsAt ? "upcoming" : now <= t.EndsAt ? "live" : "ended";

        // ---- Start groups: equal time slots, each open for joining for a minute ---------------------

        public int Groups => (int)data["groups"];

        public TournamentGroup Group(Tournament t, int index)
        {
            var len = (double)(t.EndsAt - t.StartsAt) / Groups;
            var startsAt = t.StartsAt + index * len;
            return new TournamentGroup { Index = index, StartsAt = startsAt, JoinEndsAt = startsAt + Math.Min((double)data["groupJoinMs"], len) };
        }

        /** The group that is open for joining right now, or null. */
        public TournamentGroup? OpenGroup(Tournament t, double now)
        {
            if (now < t.StartsAt || now >= t.EndsAt) return null;
            var len = (double)(t.EndsAt - t.StartsAt) / Groups;
            var g = Group(t, Math.Min(Groups - 1, (int)Math.Floor((now - t.StartsAt) / len)));
            return now < g.JoinEndsAt ? g : (TournamentGroup?)null;
        }

        /** The next group that will open, or null when the tournament has no more groups. */
        public TournamentGroup? NextGroup(Tournament t, double now)
        {
            for (var i = 0; i < Groups; i++)
            {
                var g = Group(t, i);
                if (g.StartsAt > now) return g;
            }
            return null;
        }

        // ---- Knockout ---------------------------------------------------------------------------

        public static Knockout Outcome(MatchResult r)
        {
            if (r.Mode != "tournament") return null;
            var size = r.RoundSize ?? 2;
            if (r.Won)
            {
                var next = r.Advancing ?? 1;
                return next <= 1 ? new Knockout { Kind = "champion" } : new Knockout { Kind = "advance", NextSize = next };
            }
            return new Knockout { Kind = "out", Place = size <= 2 ? 2 : size <= 4 ? 3 : 4 };
        }

        /** Name of the round played with `size` players. */
        public static string RoundName(int size) => size <= 2 ? "Final" : size <= 4 ? "Semi-final" : size <= 8 ? "Quarter-final" : "Opening round";

        /** The prize for finishing a run, or null while the run is still going. */
        public static JToken Prize(Tournament t, Knockout o)
        {
            if (o.Kind == "advance") return null;
            if (o.Kind == "champion") return t.Prizes[0];
            return o.Place - 1 < t.Prizes.Count ? t.Prizes[o.Place - 1] : t.Prizes[t.Prizes.Count - 1];
        }

        public string PrizeLabel(int place) => (string)data["prizeLabels"][place];

        public int Points(MatchResult r)
        {
            var m = data["matchPoints"];
            var champion = Outcome(r)?.Kind == "champion" ? (int)data["championPoints"] : 0;
            return (r.Won ? (int)m["win"] : 0) + r.Tasks * (int)m["task"] + r.Infections * (int)m["infection"]
                + r.SecondsSurvived / (int)m["survivedSecondsPerPoint"] + champion;
        }

        /** Offline rivals whose scores grow over the tournament window. */
        public List<(string Uid, string Name, int Points)> SimulatedRivals(Tournament t, double now)
        {
            var h = 0u;
            foreach (var c in t.Id) h = unchecked(h * 31u + c);
            var seed = h;
            var frac = Math.Max(0, Math.Min(1, (now - t.StartsAt) / (t.EndsAt - t.StartsAt)));
            var scale = (double)(t.EndsAt - t.StartsAt) / HOUR;
            return data["rivals"].Take(7)
                .Select((name, i) => ($"rival-{i}", (string)name, (int)Math.Floor(Next(ref seed) * 900 * Math.Sqrt(scale) * frac + 0.5)))
                .ToList();
        }

        /** mulberry32 */
        static double Next(ref uint a)
        {
            unchecked
            {
                a += 0x6d2b79f5u;
                var t = a;
                t = (t ^ (t >> 15)) * (t | 1u);
                t ^= t + (t ^ (t >> 7)) * (t | 61u);
                return (t ^ (t >> 14)) / 4294967296.0;
            }
        }

        /** The profile with an entry for `t`; the same object when it already has one. */
        public static JObject Register(JObject p, Tournament t)
        {
            if (p["tournaments"]?[t.Id] != null) return p;
            var next = (JObject)p.DeepClone();
            if (!(next["tournaments"] is JObject)) next["tournaments"] = new JObject();
            next["tournaments"][t.Id] = new JObject { ["tournamentId"] = t.Id, ["points"] = 0, ["claimed"] = false, ["endsAt"] = t.EndsAt };
            return next;
        }
    }
}
