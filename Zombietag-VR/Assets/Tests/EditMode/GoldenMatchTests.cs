// Replays the matches recorded from the regular game's engine (scripts/export-vr-golden.ts) in the C# port
// and checks that every event and every player position comes out the same.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using ZombieTag.Core;

namespace ZombieTag.Tests
{
    public class GoldenMatchTests
    {
        static GameData LoadData()
        {
            var dir = Path.Combine(Application.dataPath, "Shared");
            var files = new Dictionary<string, string>();
            foreach (var path in Directory.GetFiles(dir, "*.json", SearchOption.AllDirectories))
                files[Path.GetRelativePath(dir, path).Replace('\\', '/')] = File.ReadAllText(path);
            return GameData.Parse(files);
        }

        static JObject golden;
        static JObject Golden => golden ??= JObject.Parse(File.ReadAllText(Path.Combine(Application.dataPath, "Tests/Golden/matches.json")));

        static IEnumerable<string> Names() => Golden["matches"].Select(m => (string)m["name"]);

        [TestCaseSource(nameof(Names))]
        public void ReplaysLikeTheRegularGame(string name)
        {
            var data = LoadData();
            var rules = new Rules(data);
            var m = Golden["matches"].First(x => (string)x["name"] == name);
            var start = (double)Golden["start"];
            var stepMs = (double)Golden["stepMs"];
            var mode = (string)m["mode"];
            var obstacle = mode == "obstacle";

            var roster = m["specs"].Select(s =>
            {
                var e = MatchSetup.Entry(rules, (string)s["id"], (string)s["id"], !obstacle,
                    (string)s["role"] == "zombie" ? Role.Zombie : Role.Survivor, (string)s["skinId"]);
                e.Upgrades = s["upgrades"].ToObject<Dictionary<string, int>>();
                e.Filter = (string)s["filter"];
                e.SurvivorLoadout = s["survivorLoadout"].ToObject<List<string>>();
                e.ZombieLoadout = s["zombieLoadout"].ToObject<List<string>>();
                return e;
            }).ToList();

            var cfg = new EngineConfig
            {
                Map = GameMap.BuiltIn(data, (string)m["mapId"]), Mode = mode, Roster = roster,
                LocalId = obstacle ? "bot-0" : "nobody", StartTime = start,
                Difficulty = (string)m["difficulty"], Seed = (long)m["seed"],
            };
            if (m["rules"] is JObject house)
            {
                cfg.ZombieSpeed = (double)house["zombieSpeed"];
                cfg.FastAbilities = (bool)house["fastAbilities"];
                cfg.Doctors = (int)house["doctors"];
                cfg.RulesReleaseDelaySec = (int)house["releaseDelaySec"];
            }
            var engine = new GameEngine(rules, cfg);

            var events = (JArray)m["events"];
            var frames = (JArray)m["frames"];
            var inputs = (JArray)m["inputs"];
            int steps = (int)m["steps"], nextEvent = 0, nextFrame = 0;
            for (int i = 1; i <= steps && !engine.Ended; i++)
            {
                var input = obstacle ? new Vec((double)inputs[i - 1][0], (double)inputs[i - 1][1]) : new Vec(1, 0);
                engine.Update(start + i * stepMs, input);
                foreach (var e in engine.DrainEvents())
                {
                    Assert.Less(nextEvent, events.Count, $"step {i}: extra event {e.Type}");
                    var x = events[nextEvent++];
                    Assert.AreEqual(
                        $"{x["i"]} {x["type"]} {(string)x["playerId"]} {(string)x["byId"]} {(string)x["ability"]} {(string)x["winner"]}",
                        $"{i} {e.Type} {e.PlayerId} {e.ById} {e.Ability} {e.Winner}", $"event {nextEvent}");
                }
                if (nextFrame >= frames.Count || (int)frames[nextFrame]["i"] != i) continue;
                var frame = frames[nextFrame++];
                var left = double.IsInfinity(engine.TimeLeftMs) ? -1 : engine.TimeLeftMs;
                Assert.AreEqual((double)frame["timeLeft"], left, 0.001, $"step {i}: time left");
                for (int p = 0; p < engine.Players.Count; p++)
                {
                    var want = frame["players"][p];
                    var got = engine.Players[p];
                    var who = $"step {i}, {got.Id}";
                    Assert.AreEqual((double)want["x"], got.X, 0.01, who + " x");
                    Assert.AreEqual((double)want["y"], got.Y, 0.01, who + " y");
                    Assert.AreEqual((string)want["role"], got.Role == Role.Zombie ? "zombie" : "survivor", who + " role");
                    Assert.AreEqual((bool)want["doctor"], got.Doctor, who + " doctor");
                    Assert.AreEqual((int)want["tasks"], got.CompletedStations.Count, who + " tasks");
                    Assert.AreEqual((bool)want["stone"], got.StoneUsed, who + " stone");
                }
            }
            Assert.AreEqual(events.Count, nextEvent, "events");
            Assert.AreEqual(frames.Count, nextFrame, "frames");
            foreach (var want in m["results"])
            {
                var r = engine.Result((string)want["tournamentId"], (string)want["id"]);
                var who = $"result of {want["id"]}";
                Assert.AreEqual((string)want["mode"], r.Mode, who);
                Assert.AreEqual((string)want["mapId"], r.MapId, who);
                Assert.AreEqual((bool)want["won"], r.Won, who + " won");
                Assert.AreEqual((string)want["winner"], r.Winner, who + " winner");
                Assert.AreEqual((string)want["startRole"], r.StartRole.ToString().ToLowerInvariant(), who + " start role");
                Assert.AreEqual((string)want["finalRole"], r.FinalRole.ToString().ToLowerInvariant(), who + " final role");
                Assert.AreEqual((int)want["tasks"], r.Tasks, who + " tasks");
                Assert.IsTrue(JToken.DeepEquals(want["tasksByType"], JObject.FromObject(r.TasksByType)), who + " tasks by type");
                Assert.AreEqual((int)want["infections"], r.Infections, who + " infections");
                Assert.AreEqual((int)want["cures"], r.Cures, who + " cures");
                Assert.AreEqual((int)want["secondsSurvived"], r.SecondsSurvived, who + " seconds survived");
                Assert.AreEqual((int)want["abilitiesUsed"], r.AbilitiesUsed, who + " abilities used");
                Assert.AreEqual((int)want["durationSec"], r.DurationSec, who + " duration");
                Assert.AreEqual((double?)want["obstacleTimeMs"] ?? -1, r.ObstacleTimeMs ?? -1, 0.001, who + " course time");
                Assert.AreEqual((int?)want["roundSize"], r.RoundSize, who + " round size");
                Assert.AreEqual((int?)want["advancing"], r.Advancing, who + " advancing");
            }
        }
    }
}
