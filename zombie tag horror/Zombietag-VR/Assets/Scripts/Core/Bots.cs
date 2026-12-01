// Port of src/engine/bots.ts. Keep the order of every random draw: the golden tests depend on it.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ZombieTag.Core
{
    public static class Bots
    {
        /** Survivor bots notice a zombie this close even without line of sight. */
        const double SURVIVOR_HEAR_RADIUS = 140;

        public static Vec Steer(Grid g, EnginePlayer p, BotBrain brain)
        {
            // VR: a waypoint covered by furniture is taken from beside it.
            while (brain.Path.Count > 0)
            {
                var first = g.Reachable(brain.Path[0]);
                if (JsMath.Hypot(first.X - p.X, first.Y - p.Y) >= 10) break;
                brain.Path.RemoveAt(0);
            }
            var next = brain.Path.Count > 0 ? brain.Path[0] : brain.Goal;
            if (next == null) return new Vec(0, 0);
            next = g.Reachable(next.Value);
            double dx = next.Value.X - p.X, dy = next.Value.Y - p.Y, d = JsMath.Hypot(dx, dy);
            return d < 4 ? new Vec(0, 0) : new Vec(dx / d, dy / d);
        }

        static void PathTo(GameEngine w, EnginePlayer p, BotBrain brain, Vec goal)
        {
            var g = w.Grid;
            var path = g.FindPath(g.ToTile(p.X), g.ToTile(p.Y), g.ToTile(goal.X), g.ToTile(goal.Y));
            brain.Goal = goal;
            brain.Path = path ?? new List<Vec>();
            if (path != null && path.Count > 0) brain.Path[brain.Path.Count - 1] = goal;
        }

        /** Free tile next to a station that is closest to the player. */
        static Vec? StationApproach(GameEngine w, TaskStation s, EnginePlayer from)
        {
            Vec? best = null;
            var bestD = double.PositiveInfinity;
            foreach (var side in Grid.Sides)
            {
                int tx = s.Tx + side[0], ty = s.Ty + side[1];
                if (Grid.IsSolid(w.Grid.TileAt(tx, ty))) continue;
                var c = w.Grid.TileCenter(tx, ty);
                var d = JsMath.Hypot(c.X - from.X, c.Y - from.Y);
                if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }

        static Vec RandomFloor(GameEngine w)
        {
            var tiles = w.Grid.WalkableTiles();
            var t = tiles[(int)Math.Floor(w.Rng() * tiles.Count)];
            return w.Grid.TileCenter(t.X, t.Y);
        }

        static double NearestDist(List<EnginePlayer> threats, Vec v) => threats.Min(t => JsMath.Hypot(t.X - v.X, t.Y - v.Y));

        /** Far from zombies at the end, and never closing in on one along the way. */
        static double ScoreFlee(GameEngine w, List<EnginePlayer> threats, EnginePlayer p, Vec goal, List<Vec> path)
        {
            var here = NearestDist(threats, new Vec(p.X, p.Y));
            double danger = 0;
            for (int i = 0; i < Math.Min(6, path.Count); i++)
            {
                var margin = NearestDist(threats, path[i]) - (here - i * w.R.TILE * 0.2);
                if (margin < 0) danger -= margin;
            }
            return NearestDist(threats, goal) - danger * 4 - path.Count * w.R.TILE * 0.05;
        }

        static void PickFlee(GameEngine w, EnginePlayer p, BotBrain brain, List<EnginePlayer> threats)
        {
            var g = w.Grid;
            int tx0 = g.ToTile(p.X), ty0 = g.ToTile(p.Y);
            (Vec Goal, List<Vec> Path)? best = null;
            var bestScore = double.NegativeInfinity;
            void Consider(Vec goal, double bonus)
            {
                var path = g.FindPath(tx0, ty0, g.ToTile(goal.X), g.ToTile(goal.Y));
                if (path == null || path.Count == 0) return;
                var score = ScoreFlee(w, threats, p, goal, path) + bonus;
                if (score > bestScore) { bestScore = score; best = (goal, path); }
            }
            // Sticking with a still-good goal stops the bot zigzagging between random picks.
            if (brain.Mode == "flee" && brain.Goal != null && JsMath.Hypot(brain.Goal.Value.X - p.X, brain.Goal.Value.Y - p.Y) > w.R.TILE * 1.5)
                Consider(brain.Goal.Value, 80);
            for (int i = 0; i < 16; i++)
            {
                var r = 4 + w.Rng() * 8;
                var a = w.Rng() * Math.PI * 2;
                var tx = (int)JsMath.Round(tx0 + Math.Cos(a) * r);
                var ty = (int)JsMath.Round(ty0 + Math.Sin(a) * r);
                if (Grid.IsSolid(g.TileAt(tx, ty))) continue;
                Consider(g.TileCenter(tx, ty), 0);
            }
            if (best != null)
            {
                brain.Goal = best.Value.Goal;
                brain.Path = best.Value.Path;
                brain.Path[brain.Path.Count - 1] = best.Value.Goal;
                return;
            }
            var t = threats[0];
            var d = JsMath.Hypot(p.X - t.X, p.Y - t.Y);
            if (d == 0) d = 1;
            brain.Path = new List<Vec>();
            brain.Goal = new Vec(p.X + ((p.X - t.X) / d) * w.R.TILE * 4, p.Y + ((p.Y - t.Y) / d) * w.R.TILE * 4);
        }

        static void MaybeUseAbility(GameEngine w, EnginePlayer p, BotLevel level, double now)
        {
            if (level.AbilityChance <= 0) return;
            var suggestion = AbilityManager.Suggest(w, p, now);
            if (suggestion != null && w.Rng() < level.AbilityChance) w.ActivateAbility(p, suggestion);
        }

        static EnginePlayer NearestPatient(GameEngine w, EnginePlayer p, BotLevel level, double now)
        {
            EnginePlayer best = null;
            // The frozen player's beep carries across the map, so doctors don't need to see them.
            var bestD = 1000 * level.Vision;
            foreach (var o in w.Players)
            {
                if (!w.IsFrozen(o, now) || o.StartRole != Role.Survivor) continue;
                var d = JsMath.Hypot(o.X - p.X, o.Y - p.Y);
                if (d < bestD) { best = o; bestD = d; }
            }
            return best;
        }

        static Vec ThinkSurvivor(GameEngine w, EnginePlayer p, BotBrain brain, BotLevel level, double now)
        {
            var none = new Vec(0, 0);
            double Dist(EnginePlayer o) => JsMath.Hypot(o.X - p.X, o.Y - p.Y);
            var threats = w.Players.Where(o =>
            {
                if (o.Role != Role.Zombie || w.IsFrozen(o, now)) return false;
                var d = Dist(o);
                // Footsteps right behind a wall give a zombie away too.
                return d < 300 * level.Vision && (w.CanSee(p, o, now) || d < SURVIVOR_HEAR_RADIUS * level.Vision);
            }).ToList();
            var nearestThreat = threats.Count > 0 ? threats.Min(Dist) : double.PositiveInfinity;

            if (brain.Mode == "work")
            {
                if (nearestThreat < level.PanicDistance)
                {
                    p.InTask = false;
                    brain.Mode = "flee";
                    brain.RepathAt = 0;
                }
                else if (p.Doctor && NearestPatient(w, p, level, now) != null)
                {
                    p.InTask = false;
                    brain.Mode = "idle";
                    brain.StationIndex = null;
                }
                else
                {
                    if (now >= (brain.WorkUntil ?? 0) && brain.StationIndex != null)
                    {
                        w.CompleteTask(p, brain.StationIndex.Value);
                        p.InTask = false;
                        brain.Mode = "idle";
                        brain.StationIndex = null;
                    }
                    return none;
                }
            }

            if (threats.Count > 0)
            {
                if (brain.Mode != "flee" || now >= brain.RepathAt || brain.Path.Count == 0)
                {
                    PickFlee(w, p, brain, threats);
                    brain.Mode = "flee";
                    brain.RepathAt = now + 700 * level.Think + 250;
                }
                MaybeUseAbility(w, p, level, now);
                // Throw the stone to the side so the zombie goes after the noise instead.
                if (!p.StoneUsed && nearestThreat < 230 && level.AbilityChance > 0 && w.Rng() < 0.03 * level.AbilityChance)
                {
                    var t = threats.Aggregate((a, b) => Dist(a) <= Dist(b) ? a : b);
                    var side = w.Rng() < 0.5 ? 1 : -1;
                    w.ThrowStone(p, Math.Atan2(t.Y - p.Y, t.X - p.X) + (side * Math.PI) / 2);
                }
                return Steer(w.Grid, p, brain);
            }

            if (brain.Mode == "flee") brain.Mode = "idle";

            // Doctors run to heal a frozen zombie they can see.
            if (p.Doctor)
            {
                var target = NearestPatient(w, p, level, now);
                if (target != null)
                {
                    brain.Mode = "chase";
                    brain.TargetId = target.Id;
                    if (w.Grid.HasLineOfSight(p.X, p.Y, target.X, target.Y))
                    {
                        brain.Path = new List<Vec>();
                        brain.Goal = new Vec(target.X, target.Y);
                    }
                    else if (now >= brain.RepathAt || brain.Path.Count == 0)
                    {
                        PathTo(w, p, brain, new Vec(target.X, target.Y));
                        brain.RepathAt = now + 500;
                    }
                    return Steer(w.Grid, p, brain);
                }
                if (brain.Mode == "chase") brain.Mode = "idle";
            }

            if (brain.Mode == "task" && brain.StationIndex != null)
            {
                var s = w.Stations[brain.StationIndex.Value];
                if (JsMath.Hypot(s.X - p.X, s.Y - p.Y) <= w.R.TASK_USE_RANGE)
                {
                    brain.Mode = "work";
                    p.InTask = true;
                    var sec = w.R.TaskDurationSec.TryGetValue(s.Type, out var v) ? v : 4;
                    brain.WorkUntil = now + (sec * 1000) / p.Mods.Task;
                    return none;
                }
                if (brain.Path.Count == 0 && now >= brain.RepathAt) brain.Mode = "idle";
                return Steer(w.Grid, p, brain);
            }

            if (brain.Mode == "idle" || (brain.Mode == "wander" && brain.Path.Count == 0))
            {
                var todo = w.Stations
                    .Where(s => !p.CompletedStations.Contains(s.Index))
                    .OrderBy(s => JsMath.Hypot(s.X - p.X, s.Y - p.Y))
                    .ToList();
                // Slight randomness so bots don't all queue at the same console.
                var draw = w.Rng();
                var pick = todo.Count > 0 ? todo[Math.Min(todo.Count - 1, (int)Math.Floor(draw * 2))] : null;
                var approach = pick != null ? StationApproach(w, pick, p) : null;
                if (pick != null && approach != null)
                {
                    brain.Mode = "task";
                    brain.StationIndex = pick.Index;
                    PathTo(w, p, brain, approach.Value);
                    brain.RepathAt = now + 1500;
                }
                else
                {
                    brain.Mode = "wander";
                    PathTo(w, p, brain, RandomFloor(w));
                }
            }
            if (w.Rng() < 0.05) MaybeUseAbility(w, p, level, now);
            return Steer(w.Grid, p, brain);
        }

        static Vec ThinkZombie(GameEngine w, EnginePlayer p, BotBrain brain, BotLevel level, double now)
        {
            if (w.IsFrozen(p, now)) return new Vec(0, 0);
            double Dist(EnginePlayer o) => JsMath.Hypot(o.X - p.X, o.Y - p.Y);
            // A stone noise nearby pulls the zombie over and distracts it for a few seconds.
            foreach (var n in w.ActiveNoises())
            {
                var key = $"{n.By}:{JsMath.Round(n.At)}";
                if (brain.HeardNoise == key || JsMath.Hypot(n.X - p.X, n.Y - p.Y) > w.R.NOISE_HEAR_RADIUS) continue;
                brain.HeardNoise = key;
                brain.DistractedUntil = now + 3000;
                brain.LastSeen = (n.X, n.Y, now);
                brain.Mode = "wander";
                brain.Path = new List<Vec>();
            }
            var distracted = now < (brain.DistractedUntil ?? 0);
            var visible = w.Players.Where(o => o.Role == Role.Survivor && w.CanSee(p, o, now) && (!distracted || Dist(o) < 110)).ToList();
            if (visible.Count > 0)
            {
                var target = visible.Aggregate((a, b) => Dist(a) <= Dist(b) ? a : b);
                brain.Mode = "chase";
                brain.TargetId = target.Id;
                brain.LastSeen = (target.X, target.Y, now);
                MaybeUseAbility(w, p, level, now);
                if (w.Grid.HasLineOfSight(p.X, p.Y, target.X, target.Y))
                {
                    brain.Path = new List<Vec>();
                    brain.Goal = new Vec(target.X, target.Y);
                    return Steer(w.Grid, p, brain);
                }
                if (now >= brain.RepathAt || brain.Path.Count == 0)
                {
                    PathTo(w, p, brain, new Vec(target.X, target.Y));
                    brain.RepathAt = now + 500 * level.Think + 150;
                }
                return Steer(w.Grid, p, brain);
            }
            if (brain.LastSeen != null && now - brain.LastSeen.Value.At < 5000)
            {
                var seen = brain.LastSeen.Value;
                if (brain.Mode != "hunt")
                {
                    brain.Mode = "hunt";
                    PathTo(w, p, brain, new Vec(seen.X, seen.Y));
                }
                if (brain.Path.Count == 0 && JsMath.Hypot(seen.X - p.X, seen.Y - p.Y) < 20) brain.LastSeen = null;
                return Steer(w.Grid, p, brain);
            }
            if (w.Rng() < 0.04) MaybeUseAbility(w, p, level, now);
            if (brain.Mode != "wander" || brain.Path.Count == 0)
            {
                brain.Mode = "wander";
                // Patrol task consoles half the time: that's where survivors gather.
                var s = w.Stations.Count > 0 && w.Rng() < 0.5 ? w.Stations[(int)Math.Floor(w.Rng() * w.Stations.Count)] : null;
                var goal = s != null ? StationApproach(w, s, p) ?? RandomFloor(w) : RandomFloor(w);
                PathTo(w, p, brain, goal);
            }
            return Steer(w.Grid, p, brain);
        }

        public static Vec Update(GameEngine w, EnginePlayer p, double now)
        {
            var level = w.R.BotLevels[p.Difficulty];
            if (level.Speed == 0) return new Vec(0, 0);
            if (p.Brain == null) p.Brain = new BotBrain { NextThinkAt = now, Stuck = (p.X, p.Y, now) };
            var brain = p.Brain;
            // Stuck detection: if we haven't moved for a while, drop the path.
            if (now - brain.Stuck.At > 1200)
            {
                if (JsMath.Hypot(brain.Stuck.X - p.X, brain.Stuck.Y - p.Y) < 6 && brain.Mode != "work")
                {
                    brain.Path = new List<Vec>();
                    brain.RepathAt = 0;
                    if (brain.Mode == "task" || brain.Mode == "wander") brain.Mode = "idle";
                }
                brain.Stuck = (p.X, p.Y, now);
            }
            var intent = p.Role == Role.Survivor ? ThinkSurvivor(w, p, brain, level, now) : ThinkZombie(w, p, brain, level, now);
            return new Vec(intent.X * level.Speed, intent.Y * level.Speed);
        }
    }
}
