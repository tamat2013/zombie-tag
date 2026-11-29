// Every official arena map can be chosen in VR: it builds with its furniture and nothing walls off a task or a spawn.
using System.Collections.Generic;
using NUnit.Framework;
using ZombieTag.Art;
using ZombieTag.Core;
using ZombieTag.Play;
using ZombieTag.Run;
using ZombieTag.Services;
using ZombieTag.UI;

namespace ZombieTag.Tests
{
    public class MapTests
    {
        static IEnumerable<string> OfficialMaps()
        {
            foreach (var map in MapSelectScreen.Maps) yield return (string)map["id"];
        }

        [TestCaseSource(nameof(OfficialMaps))]
        public void BotsReachEveryTaskAndSpawn(string id)
        {
            var data = SharedDataBundle.Load();
            var rules = new Rules(data);
            var map = GameMap.BuiltIn(data, id);
            var cfg = MatchSetup.Local(rules, MatchSetup.Entry(rules, "me", "You", false, Role.Survivor, "rookie"),
                "classic", map, 3, "normal", 5, 0);
            var engine = new GameEngine(rules, cfg);
            var level = new LevelBuilder(ArtLibrary.Load(), engine.Grid, map);
            // The level is made for play mode: it tidies up with Destroy, which only complains here.
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            level.Build();
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
            try
            {
                var grid = engine.Grid;
                var goals = new List<(int X, int Y)>();
                for (var y = 0; y < map.Height; y++)
                    for (var x = 0; x < map.Width; x++)
                    {
                        var code = grid.TileAt(x, y);
                        if (code == T.TASK || code == T.SURVIVOR_SPAWN || code == T.ZOMBIE_SPAWN) goals.Add((x, y));
                    }
                Assert.IsNotEmpty(goals);

                var bot = engine.Players[1];
                var from = grid.Reachable(new Vec(bot.X, bot.Y));
                var stuck = new List<string>();
                double now = 100000;
                foreach (var goalTile in goals)
                {
                    // A task console is solid: a player stands on one of the tiles beside it.
                    var stands = new List<(int X, int Y)>();
                    if (grid.TileAt(goalTile.X, goalTile.Y) != T.TASK) stands.Add(goalTile);
                    else
                        foreach (var side in Grid.Sides)
                        {
                            var next = (X: goalTile.X + side[0], Y: goalTile.Y + side[1]);
                            if (!Grid.IsSolid(grid.TileAt(next.X, next.Y))) stands.Add(next);
                        }
                    var failure = "no path";
                    foreach (var stand in stands)
                    {
                        // The whole map may be searched: this asks whether there is a way, not how a bot plans it.
                        List<Vec> Find(bool avoid) => grid.FindPath(grid.ToTile(from.X), grid.ToTile(from.Y),
                            stand.X, stand.Y, avoid, int.MaxValue);
                        var path = Find(true) ?? Find(false);
                        if (path == null) continue;
                        if (path.Count == 0) { failure = null; break; }
                        bot.X = from.X;
                        bot.Y = from.Y;
                        bot.JumpUntil = 0;
                        var end = grid.Reachable(path[path.Count - 1]);
                        var brain = new BotBrain { Goal = path[path.Count - 1], Path = path };
                        var limit = path.Count * 20 + 100;
                        var step = 0;
                        for (; step < limit && JsMath.Hypot(end.X - bot.X, end.Y - bot.Y) >= 12; step++)
                        {
                            engine.Now = now += 50;
                            engine.MovePlayer(bot, Bots.Steer(grid, bot, brain), 0.05);
                        }
                        if (step < limit) { failure = null; break; }
                        failure = $"stopped at ({grid.ToTile(bot.X)}, {grid.ToTile(bot.Y)})";
                    }
                    if (failure != null) stuck.Add($"to tile {goalTile}: {failure}");
                }
                Assert.IsEmpty(stuck, $"{id}: {stuck.Count} of {goals.Count} trips stuck:\n{string.Join("\n", stuck.GetRange(0, System.Math.Min(8, stuck.Count)))}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(level.Root.gameObject);
            }
        }
    }
}
