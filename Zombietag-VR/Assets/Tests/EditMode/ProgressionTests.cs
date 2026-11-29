// Replays match rewards, missions and the tournament schedule recorded from the regular game
// (scripts/export-vr-logic-golden.ts, which works dates out in UTC).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using ZombieTag.Core;
using ZombieTag.Logic;

namespace ZombieTag.Tests
{
    public class ProgressionTests
    {
        static JObject Read(string path) => JObject.Parse(File.ReadAllText(Path.Combine(Application.dataPath, path)));

        static JObject golden;
        static JObject Golden => golden ??= Read("Tests/Golden/progression.json");

        static Tournaments Schedule() => new Tournaments(Read("Shared/tournaments.json"), TimeZoneInfo.Utc);

        static Missions Daily() => new Missions(Read("Shared/missions.json"), TimeZoneInfo.Utc);

        static MatchRewards Rules()
        {
            var shop = new ShopLogic(Read("Shared/skins.json"), Read("Shared/outfits.json"), Read("Shared/filters.json"),
                Read("Shared/upgrades.json"), Read("Shared/abilities.json"), Read("Shared/rewards.json"));
            return new MatchRewards(Read("Shared/rewards.json"), Read("Shared/achievements.json"), Read("Shared/maps.json"), shop, Schedule());
        }

        static MatchResult Result(JToken r) => new MatchResult
        {
            Mode = (string)r["mode"],
            MapId = (string)r["mapId"],
            Won = (bool)r["won"],
            Winner = (string)r["winner"],
            FinalRole = (string)r["finalRole"] == "zombie" ? Role.Zombie : Role.Survivor,
            StartRole = (string)r["startRole"] == "zombie" ? Role.Zombie : Role.Survivor,
            Tasks = (int)r["tasks"],
            TasksByType = r["tasksByType"].ToObject<Dictionary<string, int>>(),
            Infections = (int)r["infections"],
            Cures = (int)r["cures"],
            SecondsSurvived = (int)r["secondsSurvived"],
            AbilitiesUsed = (int)r["abilitiesUsed"],
            DurationSec = (int)r["durationSec"],
            ObstacleTimeMs = (double?)r["obstacleTimeMs"],
            TournamentId = (string)r["tournamentId"],
            RoundSize = (int?)r["roundSize"],
            Advancing = (int?)r["advancing"],
        };

        /** Numbers compare by value, so 3 and 3.0 are the same. */
        static bool Same(JToken a, JToken b)
        {
            if (a is JObject x && b is JObject y)
                return x.Count == y.Count && x.Properties().All(p => y[p.Name] != null && Same(p.Value, y[p.Name]));
            if (a is JArray u && b is JArray v) return u.Count == v.Count && u.Zip(v, Same).All(ok => ok);
            if (a?.Type is JTokenType.Integer or JTokenType.Float && b?.Type is JTokenType.Integer or JTokenType.Float)
                return (double)a == (double)b;
            return JToken.DeepEquals(a, b);
        }

        static JObject Apply(JToken profile, JToken changed)
        {
            var next = (JObject)profile.DeepClone();
            foreach (var field in ((JObject)changed).Properties()) next[field.Name] = field.Value.DeepClone();
            return next;
        }

        static string Show(JToken t) => t.ToString(Formatting.None);

        [Test]
        public void PaysMatchesLikeTheRegularGame()
        {
            var rules = Rules();
            var now = (double)Golden["now"];
            var wrong = new List<string>();
            foreach (var c in Golden["applied"])
            {
                var profile = (JObject)Golden["accounts"][(int)c["account"]];
                var before = Show(profile);
                var got = rules.Apply(profile, Result(Golden["results"][(int)c["result"]]), now);
                var name = $"result {c["result"]} on account {c["account"]}";
                Assert.AreEqual(before, Show(profile), $"{name} changed the profile it was given");

                var rewards = c["rewards"];
                var want = $"{rewards["xp"]}/{rewards["coins"]}/{rewards["medals"]} " + string.Join(", ", rewards["lines"].Select(l =>
                    $"{l["label"]} {l["xp"]}/{l["coins"]}/{(int?)l["medals"] ?? 0} {string.Join("", l["icons"]?.Select(i => (string)i) ?? new string[0])}"));
                var had = $"{got.Rewards.Xp}/{got.Rewards.Coins}/{got.Rewards.Medals} " + string.Join(", ", got.Rewards.Lines.Select(l =>
                    $"{l.Label} {l.Xp}/{l.Coins}/{l.Medals} {string.Join("", l.Icons ?? new List<string>())}"));
                if (want != had) wrong.Add($"{name}: rewards \"{had}\" instead of \"{want}\"");
                var expected = Apply(profile, c["changed"]);
                if (!Same(got.Profile, expected)) wrong.Add($"{name}: a different profile {Show(got.Profile)} instead of {Show(expected)}");
                var levels = $"{c["levelBefore"]} {c["levelAfter"]} {c["points"]} {string.Join(",", c["achievements"].Select(a => (string)a))}";
                var gotLevels = $"{got.LevelBefore} {got.LevelAfter} {got.TournamentPointsGained} {string.Join(",", got.NewAchievements.Select(a => (string)a["id"]))}";
                if (levels != gotLevels) wrong.Add($"{name}: \"{gotLevels}\" instead of \"{levels}\"");
            }
            Assert.Greater(Golden["applied"].Count(), 40, "the cases were not read");
            Assert.IsEmpty(wrong, $"{wrong.Count} different, first:\n{string.Join("\n", wrong.Take(4))}");
        }

        [Test]
        public void KeepsTheSameCalendarAsTheRegularGame()
        {
            var tournaments = Schedule();
            var missions = Daily();
            foreach (var m in Golden["schedule"])
            {
                var now = (double)m["now"];
                var at = $"at {now}";
                Assert.AreEqual((string)m["day"], missions.DayKey(now), at);
                Assert.AreEqual((string)m["week"], missions.WeekKey(now), at);
                Assert.AreEqual((long)m["nextDay"], missions.NextDailyReset(now), at);
                Assert.AreEqual((long)m["nextWeek"], missions.NextWeeklyReset(now), at);
                foreach (var period in new[] { "daily", "weekly" })
                    CollectionAssert.AreEqual(m[period].Select(x => (string)x), missions.Current(period, now).Select(x => (string)x["id"]), $"{period} {at}");

                var list = tournaments.List(now);
                CollectionAssert.AreEqual(m["tournaments"].Select(t => (string)t["id"]), list.Select(t => t.Id), at);
                for (var i = 0; i < list.Count; i++)
                {
                    var want = m["tournaments"][i];
                    var t = list[i];
                    var who = $"{t.Id} {at}";
                    Assert.AreEqual((long)want["startsAt"], t.StartsAt, who);
                    Assert.AreEqual((long)want["endsAt"], t.EndsAt, who);
                    Assert.AreEqual((int?)want["open"], tournaments.OpenGroup(t, now)?.Index, who + " open group");
                    Assert.AreEqual((int?)want["next"], tournaments.NextGroup(t, now)?.Index, who + " next group");
                    CollectionAssert.AreEqual(want["rivals"].Select(p => (int)p), tournaments.SimulatedRivals(t, now).Select(r => r.Points), who + " rivals");
                }
            }
        }

        [Test]
        public void RenewsAndClaimsMissionsLikeTheRegularGame()
        {
            var missions = Daily();
            var played = (JObject)Golden["played"];
            foreach (var c in Golden["missions"])
            {
                var now = (double)c["now"];
                var renewed = missions.Ensure(played, now);
                Assert.IsTrue(Same(Apply(played, c["renewed"]), renewed), $"renewed at {now}: {Show(renewed["missions"])}");
                var done = (JObject)renewed.DeepClone();
                foreach (var stat in ((JObject)done["stats"]).Properties().ToList()) done["stats"][stat.Name] = (int)stat.Value + 1000;
                Assert.AreEqual((int)c["claimable"], missions.ClaimableCount(done, now), "claimable");
                var claimed = Missions.Claim(done, missions.Current("daily", now)[0], "daily");
                Assert.IsTrue(Same(Apply(done, c["claimed"]), claimed), $"claimed at {now}");
                Assert.IsNull(Missions.Claim(claimed, missions.Current("daily", now)[0], "daily"), "claimed twice");
                Assert.AreEqual((int)c["after"], missions.ClaimableCount(claimed, now), "claimable after");
            }
        }
    }
}
