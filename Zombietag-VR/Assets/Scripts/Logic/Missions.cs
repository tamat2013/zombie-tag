// Port of src/logic/missions.ts: daily and weekly missions. Progress is a lifetime stat minus the value it had when the
// period started. Days and weeks are those of the player's clock; the tests pass a fixed time zone.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace ZombieTag.Logic
{
    /** Times as the regular game keeps them (milliseconds since 1970) and the player's wall clock. */
    public static class Clock
    {
        public static DateTime Wall(double ms, TimeZoneInfo zone) =>
            TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeMilliseconds((long)ms), zone).DateTime;

        /** Like new Date(...) of JavaScript: a time the clock skips moves forward, a repeated one is its first. */
        public static long Epoch(DateTime wall, TimeZoneInfo zone)
        {
            wall = DateTime.SpecifyKind(wall, DateTimeKind.Unspecified);
            var offset = zone.IsAmbiguousTime(wall) ? zone.GetAmbiguousTimeOffsets(wall).Max()
                : zone.IsInvalidTime(wall) ? zone.GetUtcOffset(wall.AddHours(-3))
                : zone.GetUtcOffset(wall);
            return new DateTimeOffset(wall, offset).ToUnixTimeMilliseconds();
        }

        public static string Format(DateTime wall, string format) => wall.ToString(format, CultureInfo.InvariantCulture);
    }

    public sealed class Missions
    {
        readonly JObject data;
        readonly TimeZoneInfo zone;

        /** `data` is missions.json. */
        public Missions(JObject data, TimeZoneInfo zone = null)
        {
            this.data = data;
            this.zone = zone ?? TimeZoneInfo.Local;
        }

        static uint Hash(string s)
        {
            var h = 2166136261u;
            foreach (var c in s)
            {
                h ^= c;
                h = unchecked(h * 16777619u);
            }
            return h;
        }

        /** The same missions for every player in one period. */
        public List<JObject> Pick(string period, string key) =>
            data[period].Cast<JObject>().OrderBy(m => Hash(key + (string)m["id"])).Take((int)data["perPeriod"]).ToList();

        public string DayKey(double now) => Clock.Format(Clock.Wall(now, zone), "yyyy-MM-dd");

        DateTime Sunday(double now)
        {
            var day = Clock.Wall(now, zone).Date;
            return day.AddDays(-(int)day.DayOfWeek);
        }

        /** Rolls over on Sunday 00:00 local time. */
        public string WeekKey(double now) => "W" + Clock.Format(Sunday(now), "yyyy-MM-dd");

        public long NextDailyReset(double now) => Clock.Epoch(Clock.Wall(now, zone).Date.AddDays(1), zone);

        public long NextWeeklyReset(double now) => Clock.Epoch(Sunday(now).AddDays(7), zone);

        public List<JObject> Current(string period, double now) => Pick(period, period == "daily" ? DayKey(now) : WeekKey(now));

        /** Starts a new period (a fresh baseline) when the day or the week has changed. Returns the same object if not. */
        public JObject Ensure(JObject p, double now)
        {
            string day = DayKey(now), week = WeekKey(now);
            if ((string)p["missions"]?["dailyKey"] == day && (string)p["missions"]?["weeklyKey"] == week) return p;
            var next = (JObject)p.DeepClone();
            var m = next["missions"] as JObject;
            if (m == null) next["missions"] = m = new JObject();
            void Start(string period, string key)
            {
                if ((string)m[period + "Key"] == key) return;
                m[period + "Key"] = key;
                m[period + "Baseline"] = next["stats"]?.DeepClone() ?? new JObject();
                m[period + "Claimed"] = new JArray();
            }
            Start("daily", day);
            Start("weekly", week);
            return next;
        }

        public static int Progress(JObject p, JToken mission, string period)
        {
            var stat = (string)mission["stat"];
            var done = ((int?)p["stats"]?[stat] ?? 0) - ((int?)p["missions"]?[period + "Baseline"]?[stat] ?? 0);
            return Math.Max(0, Math.Min((int)mission["target"], done));
        }

        public static bool IsClaimed(JObject p, JToken mission, string period) =>
            (p["missions"]?[period + "Claimed"] as JArray)?.Any(id => (string)id == (string)mission["id"]) == true;

        public static bool CanClaim(JObject p, JToken mission, string period) =>
            !IsClaimed(p, mission, period) && Progress(p, mission, period) >= (int)mission["target"];

        /** The profile with the reward, or null when there is nothing to claim. */
        public static JObject Claim(JObject p, JToken mission, string period)
        {
            if (!CanClaim(p, mission, period)) return null;
            var next = (JObject)p.DeepClone();
            var list = next["missions"][period + "Claimed"] as JArray;
            if (list == null) next["missions"][period + "Claimed"] = list = new JArray();
            list.Add((string)mission["id"]);
            next["coins"] = (int)next["coins"] + (int)mission["coins"];
            next["xp"] = (int)next["xp"] + (int)mission["xp"];
            return next;
        }

        public int ClaimableCount(JObject p, double now) =>
            new[] { "daily", "weekly" }.Sum(period => Current(period, now).Count(m => CanClaim(p, m, period)));
    }
}
