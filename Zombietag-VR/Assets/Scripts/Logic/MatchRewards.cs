// Port of computeRewards, applyMatchResult and the achievements of src/logic/progression.ts. A profile is the JSON
// object the regular game saves; every change is made on a copy.
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using ZombieTag.Core;

namespace ZombieTag.Logic
{
    public sealed class RewardLine
    {
        public string Label;
        /** Data emoji drawn as line icons before the label. */
        public List<string> Icons;
        public int Xp, Coins, Medals;
    }

    public sealed class Rewards
    {
        public int Xp, Coins, Medals;
        public List<RewardLine> Lines = new List<RewardLine>();
    }

    public sealed class AppliedMatch
    {
        public JObject Profile;
        public Rewards Rewards;
        public int LevelBefore, LevelAfter, TournamentPointsGained;
        /** Entries of achievements.json unlocked by this match. */
        public List<JObject> NewAchievements;
    }

    public sealed class MatchRewards
    {
        readonly JObject rewards, achievements, maps;
        readonly ShopLogic shop;
        readonly Tournaments tournaments;

        /** `rewards`, `achievements` and `maps` are the files of the same names. */
        public MatchRewards(JObject rewards, JObject achievements, JObject maps, ShopLogic shop, Tournaments tournaments)
        {
            this.rewards = rewards;
            this.achievements = achievements;
            this.maps = maps;
            this.shop = shop;
            this.tournaments = tournaments;
        }

        static readonly Dictionary<string, string> TASK_STAT = new Dictionary<string, string>
        {
            ["wires"] = "wiresTasks",
            ["machine"] = "machineTasks",
            ["download"] = "downloadTasks",
            ["trash"] = "trashTasks",
            ["temperature"] = "temperatureTasks",
        };

        /** Math.round of JavaScript: halves go up. */
        static int Round(double value) => (int)Math.Floor(value + 0.5);

        /** "gold", "silver", "bronze" or null. */
        public string ObstacleMedal(string mapId, double timeMs)
        {
            var times = maps["maps"].FirstOrDefault(m => (string)m["id"] == mapId)?["medalTimes"] as JArray
                ?? (JArray)rewards["match"]["defaultMedalTimes"];
            var s = timeMs / 1000;
            if (s <= (double)times[0]) return "gold";
            if (s <= (double)times[1]) return "silver";
            if (s <= (double)times[2]) return "bronze";
            return null;
        }

        public static string MedalName(string medal) => medal == "gold" ? "Gold" : medal == "silver" ? "Silver" : "Bronze";

        int MedalValue(string medal) => medal == null ? 0 : (int)rewards["medalValue"][medal];

        /** Started as a survivor, got infected, and the zombies won: the win only counts half. */
        static bool TurnedAndWon(MatchResult r) =>
            r.Mode != "obstacle" && r.Won && r.Winner == "zombie" && r.StartRole == Role.Survivor && r.FinalRole == Role.Zombie;

        public Rewards Compute(MatchResult result, JObject profile)
        {
            var pay = rewards["match"];
            var lines = new List<RewardLine>();
            void Add(string label, int xp, int coins, int medals = 0, params string[] icons) =>
                lines.Add(new RewardLine { Label = label, Xp = xp, Coins = coins, Medals = medals, Icons = icons.Length > 0 ? icons.ToList() : null });
            void Fixed(string label, JToken reward) => Add(label, (int)reward["xp"], (int)reward["coins"]);

            if (result.Mode == "obstacle")
            {
                var obstacle = pay["obstacle"];
                if (result.ObstacleTimeMs == null) Add("Participation", (int)obstacle["participationXp"], 0);
                else
                {
                    var time = result.ObstacleTimeMs.Value;
                    Fixed("Course finished", obstacle["finished"]);
                    var medal = ObstacleMedal(result.MapId, time);
                    if (medal != null)
                    {
                        var gained = MedalValue(medal) - MedalValue((string)profile["obstacleMedals"]?[result.MapId]);
                        if (gained > 0) Add($"New medal ({MedalName(medal)})", (int)obstacle["xpPerMedal"] * gained, 0, gained);
                    }
                    var best = (double?)profile["bestObstacleTimes"]?[result.MapId];
                    if (best != null && time < best) Fixed("Personal best!", obstacle["personalBest"]);
                }
            }
            else
            {
                Fixed("Participation", pay["participation"]);
                if (result.Tasks > 0) Add($"{result.Tasks} tasks", result.Tasks * (int)pay["taskXp"], result.Tasks * (int)rewards["taskCoins"]);
                if (result.Cures > 0) Add($"{result.Cures} cures", result.Cures * (int)rewards["cureXp"], result.Cures * (int)rewards["cureCoins"], 0, "🩺");
                if (result.Infections > 0) Add($"{result.Infections} infections", result.Infections * (int)pay["infectionXp"], result.Infections * (int)pay["infectionCoins"]);
                if (result.SecondsSurvived > 0)
                {
                    Add($"Survived {ShopLogic.FormatSeconds(result.SecondsSurvived)}",
                        Math.Min((int)pay["survivedMaxXp"], result.SecondsSurvived / (int)pay["survivedSecondsPerXp"]),
                        result.SecondsSurvived / (int)pay["survivedSecondsPerCoin"]);
                }
                if (result.Won) Fixed("Victory!", pay["victory"]);
            }
            var total = new Rewards { Lines = lines, Xp = lines.Sum(l => l.Xp), Coins = lines.Sum(l => l.Coins), Medals = lines.Sum(l => l.Medals) };
            if (TurnedAndWon(result))
            {
                total.Xp = Round(total.Xp / 2.0);
                total.Coins = Round(total.Coins / 2.0);
                Add("Infected and the zombies won: half reward", 0, 0);
            }
            if (result.Mode == "training")
            {
                total.Xp = Round(total.Xp * (double)pay["training"]["xp"]);
                total.Coins = Round(total.Coins * (double)pay["training"]["coins"]);
                Add("Training: 50% XP, 30% coins", 0, 0);
            }
            return total;
        }

        static JObject Object(JObject p, string name)
        {
            if (!(p[name] is JObject o)) p[name] = o = new JObject();
            return o;
        }

        static JArray Array(JObject p, string name)
        {
            if (!(p[name] is JArray a)) p[name] = a = new JArray();
            return a;
        }

        static void Bump(JObject o, string name, int by) => o[name] = ((int?)o[name] ?? 0) + by;

        int Level(JObject p) => Progression.Level(rewards, (int?)p["xp"] ?? 0).Level;

        public AppliedMatch Apply(JObject profile, MatchResult result, double now)
        {
            var earned = Compute(result, profile);
            var p = (JObject)profile.DeepClone();
            var stats = Object(p, "stats");
            if (result.Mode == "obstacle")
            {
                Bump(stats, "obstacleRuns", 1);
                if (result.ObstacleTimeMs != null)
                {
                    var time = result.ObstacleTimeMs.Value;
                    var times = Object(p, "bestObstacleTimes");
                    var best = (double?)times[result.MapId];
                    // Whole milliseconds stay whole numbers, as the regular game writes them.
                    if (best == null || time < best) times[result.MapId] = time == Math.Floor(time) ? new JValue((long)time) : new JValue(time);
                    var medal = ObstacleMedal(result.MapId, time);
                    var medals = Object(p, "obstacleMedals");
                    if (medal != null && MedalValue(medal) > MedalValue((string)medals[result.MapId])) medals[result.MapId] = medal;
                    if (medal == "gold") Bump(stats, "obstacleGolds", 1);
                }
            }
            else
            {
                Bump(stats, "matchesPlayed", 1);
                Bump(stats, "tasksCompleted", result.Tasks);
                Bump(stats, "infections", result.Infections);
                Bump(stats, "secondsSurvived", result.SecondsSurvived);
                Bump(stats, "abilitiesUsed", result.AbilitiesUsed);
                foreach (var task in result.TasksByType)
                    if (TASK_STAT.TryGetValue(task.Key, out var stat)) Bump(stats, stat, task.Value);
                if (result.Won)
                {
                    Bump(stats, "wins", 1);
                    Bump(stats, result.FinalRole == Role.Survivor ? "survivorWins" : "zombieWins", 1);
                }
            }

            var points = 0;
            if (result.Mode == "tournament" && !string.IsNullOrEmpty(result.TournamentId))
            {
                var t = tournaments.ById(result.TournamentId, now);
                var entry = p["tournaments"]?[result.TournamentId] as JObject;
                if (t != null && entry != null && now >= t.StartsAt && now <= t.EndsAt)
                {
                    points = tournaments.Points(result);
                    Bump(entry, "points", points);
                    Bump(stats, "tournamentMatches", 1);
                }
                // Knockout prize, paid as soon as the run ends (champion or knocked out).
                var outcome = Tournaments.Outcome(result);
                if (outcome?.Kind == "advance")
                {
                    earned.Lines.Add(new RewardLine { Label = $"Advanced to the {Tournaments.RoundName(outcome.NextSize)}!", Icons = new List<string> { "⏭️" } });
                }
                else if (t != null && outcome != null)
                {
                    var prize = Tournaments.Prize(t, outcome);
                    var place = outcome.Kind == "champion" ? 0 : outcome.Place - 1;
                    var owned = Array(p, "ownedSkins");
                    var skin = (string)prize["skin"];
                    var newSkin = skin != null && !owned.Any(s => (string)s == skin);
                    if (newSkin) owned.Add(skin);
                    var icons = new List<string>();
                    if (place == 0) icons.Add("🏆");
                    if (newSkin) icons.Add("👑");
                    var line = new RewardLine
                    {
                        Label = $"Tournament prize: {tournaments.PrizeLabel(place)}{(newSkin ? " + exclusive skin" : "")}",
                        Icons = icons,
                        Coins = (int)prize["coins"],
                        Medals = (int)prize["medals"],
                    };
                    earned.Lines.Add(line);
                    earned.Coins += line.Coins;
                    earned.Medals += line.Medals;
                }
            }

            var levelBefore = Level(profile);
            Bump(p, "xp", earned.Xp);
            Bump(p, "coins", earned.Coins);
            Bump(p, "medals", earned.Medals);
            var unlocked = CheckAchievements(p);
            Grant(p, unlocked);
            return new AppliedMatch
            {
                Profile = p,
                Rewards = earned,
                LevelBefore = levelBefore,
                LevelAfter = Level(p),
                NewAchievements = unlocked,
                TournamentPointsGained = points,
            };
        }

        public List<JObject> CheckAchievements(JObject p)
        {
            var have = Array(p, "achievements");
            return achievements["achievements"].Cast<JObject>().Where(a =>
            {
                if (have.Any(id => (string)id == (string)a["id"])) return false;
                var (value, target) = shop.AchievementProgress(p, a);
                return value >= target;
            }).ToList();
        }

        static void Grant(JObject p, List<JObject> list)
        {
            foreach (var a in list)
            {
                Array(p, "achievements").Add((string)a["id"]);
                Bump(p, "coins", (int)a["coins"]);
                Bump(p, "medals", (int)a["medals"]);
            }
        }

        /** Bumps a stat outside a match (e.g. a skin was created) and grants any achievements. */
        public (JObject Profile, List<JObject> Unlocked) BumpStat(JObject profile, string stat, int by = 1)
        {
            var next = (JObject)profile.DeepClone();
            Bump(Object(next, "stats"), stat, by);
            var unlocked = CheckAchievements(next);
            Grant(next, unlocked);
            return (next, unlocked);
        }
    }
}
