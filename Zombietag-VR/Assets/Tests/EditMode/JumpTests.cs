// VR only: solid furniture, jumping over the low pieces, noticing a real jump, and bots not getting stuck.
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using ZombieTag.Art;
using ZombieTag.Core;
using ZombieTag.Play;
using ZombieTag.Run;
using ZombieTag.Services;
using Grid = ZombieTag.Core.Grid;

namespace ZombieTag.Tests
{
    public class JumpTests
    {
        static (Rules Rules, GameMap Map) Hospital()
        {
            var data = SharedDataBundle.Load();
            return (new Rules(data), GameMap.BuiltIn(data, "hospital"));
        }

        /** An open room, 5 x 3 tiles, with walls around it. */
        static Grid Room()
        {
            var map = new GameMap { Id = "room", Width = 7, Height = 5, Tiles = new int[35] };
            for (int y = 0; y < 5; y++)
                for (int x = 0; x < 7; x++)
                    map.Tiles[y * 7 + x] = x == 0 || y == 0 || x == 6 || y == 4 ? T.WALL : T.FLOOR;
            return new Grid(Hospital().Rules, map);
        }

        /** Walks east through the middle of the room toward a thing that reaches across all of it. */
        static double Walk(bool low, bool airborne)
        {
            var grid = Room();
            grid.AddObstacle(new Obstacle { MinX = 150, MinY = 48, MaxX = 180, MaxY = 192, Low = low });
            double x = 90, y = 120;
            for (int i = 0; i < 40; i++) grid.MoveWithCollision(ref x, ref y, 5, 0, airborne);
            return x;
        }

        [Test]
        public void FurnitureIsSolidAndOnlyLowPiecesCanBeJumped()
        {
            Assert.Less(Walk(true, false), 150);
            Assert.Less(Walk(false, false), 150);
            Assert.Less(Walk(false, true), 150);
            Assert.Greater(Walk(true, true), 200);
        }

        [Test]
        public void LandingOnSomethingLowStillLetsYouWalkOff()
        {
            var grid = Room();
            grid.AddObstacle(new Obstacle { MinX = 150, MinY = 48, MaxX = 180, MaxY = 192, Low = true });
            double x = 165, y = 120;
            grid.MoveWithCollision(ref x, ref y, 4, 0);
            Assert.AreEqual(169, x, 0.01);
        }

        static int Jumps(Func<float, float> height, float seconds)
        {
            var detector = new JumpDetector();
            var jumps = 0;
            for (int i = 0; i <= seconds * 72; i++)
                if (detector.Add(i / 72f, height(i / 72f))) jumps++;
            return jumps;
        }

        [Test]
        public void ARealJumpIsNoticedOnce()
        {
            // Standing at 1.65 m, then a 25 cm hop lasting 0.45 s.
            Assert.AreEqual(1, Jumps(t => 1.65f + (t > 2 && t < 2.45f ? 0.25f * Mathf.Sin((t - 2) / 0.45f * Mathf.PI) : 0), 4));
        }

        [Test]
        public void CrouchingAndStandingUpIsNotAJump()
        {
            // Down half a meter, three seconds there, back up quickly.
            Assert.AreEqual(0, Jumps(t => 1.65f - 0.5f * (Mathf.Clamp01((t - 1) / 0.4f) - Mathf.Clamp01((t - 4.4f) / 0.4f)), 7));
        }

        [Test]
        public void BotsGetThroughTheFurnishedHospital()
        {
            var (rules, map) = Hospital();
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
                Assert.Greater(grid.Obstacles.Count, 5, "the hospital has furniture");
                var bot = engine.Players.First(p => p.Control == Control.Ai && p.Role == Role.Survivor);
                var floor = grid.WalkableTiles();
                var random = new System.Random(3);
                var stuck = new List<string>();
                double now = 100000;
                for (int trip = 0; trip < 300; trip++)
                {
                    var a = floor[random.Next(floor.Count)];
                    var b = floor[random.Next(floor.Count)];
                    var path = grid.FindPath(a.X, a.Y, b.X, b.Y);
                    if (path == null || path.Count == 0) continue;
                    var start = grid.Reachable(grid.TileCenter(a.X, a.Y));
                    bot.X = start.X;
                    bot.Y = start.Y;
                    bot.JumpUntil = 0;
                    var goal = grid.Reachable(path[path.Count - 1]);
                    var limit = path.Count * 20 + 100;
                    var brain = new BotBrain { Goal = path[path.Count - 1], Path = path };
                    int step = 0;
                    for (; step < limit && JsMath.Hypot(goal.X - bot.X, goal.Y - bot.Y) >= 12; step++)
                    {
                        engine.Now = now += 50;
                        engine.MovePlayer(bot, Bots.Steer(grid, bot, brain), 0.05);
                    }
                    if (step == limit) stuck.Add($"from {a} to {b}, stopped at tile ({grid.ToTile(bot.X)}, {grid.ToTile(bot.Y)})");
                }
                Assert.IsEmpty(stuck, $"{stuck.Count} trips stuck:\n{string.Join("\n", stuck.Take(8))}");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(level.Root.gameObject);
            }
        }
    }
}
