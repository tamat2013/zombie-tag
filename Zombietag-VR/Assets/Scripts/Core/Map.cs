// Port of src/engine/map.ts and src/engine/pathfinding.ts. World units are the regular game's pixels.
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace ZombieTag.Core
{
    /** Tile codes (T in src/types.ts). */
    public static class T
    {
        public const int FLOOR = 0, WALL = 1, CRATE = 2, TASK = 3, SURVIVOR_SPAWN = 4, ZOMBIE_SPAWN = 5,
            HAZARD = 6, FINISH = 7, MUD = 8, CHECKPOINT = 9, SAW = 10;
    }

    public struct Vec
    {
        public double X, Y;
        public Vec(double x, double y) { X = x; Y = y; }
    }

    public sealed class TaskStation
    {
        public int Index, Tx, Ty;
        public double X, Y;
        public string Type;
    }

    public sealed class Saw
    {
        public double OriginX, Y, MinX, MaxX, Phase;
    }

    public sealed class GameMap
    {
        public string Id, Name, Kind;
        public int Width, Height;
        public int[] Tiles;

        /** A built-in map from maps.json. */
        public static GameMap FromJson(JToken m, JToken asciiToTile)
        {
            var rows = m["rows"].ToObject<string[]>();
            var map = new GameMap
            {
                Id = (string)m["id"], Name = (string)m["name"], Kind = (string)m["kind"],
                Width = (int)m["width"], Height = (int)m["height"],
            };
            map.Tiles = new int[map.Width * map.Height];
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                    map.Tiles[y * map.Width + x] = (int?)asciiToTile[rows[y][x].ToString()] ?? T.FLOOR;
            return map;
        }

        public static GameMap BuiltIn(GameData data, string id)
        {
            var m = data.Maps["maps"].First(x => (string)x["id"] == id);
            return FromJson(m, data.Maps["asciiToTile"]);
        }
    }

    /** VR only: furniture standing on a floor tile, as a rectangle in engine pixels. Low ones can be jumped over. */
    public struct Obstacle
    {
        public double MinX, MinY, MaxX, MaxY;
        public bool Low;

        public double Gap(double x, double y) =>
            JsMath.Hypot(x - Math.Max(MinX, Math.Min(x, MaxX)), y - Math.Max(MinY, Math.Min(y, MaxY)));
    }

    public sealed class Grid
    {
        public static readonly string[] TASK_TYPES = { "wires", "machine", "download", "trash", "temperature" };
        static readonly int[][] Neighbours = { new[] { 1, 0 }, new[] { -1, 0 }, new[] { 0, 1 }, new[] { 0, -1 } };

        public readonly Rules R;
        public readonly GameMap Map;

        public Grid(Rules rules, GameMap map) { R = rules; Map = map; }

        public static int[][] Sides => Neighbours;

        public int TileAt(int tx, int ty) =>
            tx < 0 || ty < 0 || tx >= Map.Width || ty >= Map.Height ? T.WALL : Map.Tiles[ty * Map.Width + tx];

        /** Tiles that block movement. Task stations are solid consoles you stand next to. */
        public static bool IsSolid(int code) => code == T.WALL || code == T.CRATE || code == T.TASK;

        /** Tiles that block line of sight. */
        public static bool BlocksSight(int code) => code == T.WALL;

        public Vec TileCenter(int tx, int ty) => new Vec(tx * R.TILE + R.TILE / 2, ty * R.TILE + R.TILE / 2);

        public int ToTile(double v) => (int)Math.Floor(v / R.TILE);

        public List<(int X, int Y)> FindTiles(int code)
        {
            var found = new List<(int, int)>();
            for (int ty = 0; ty < Map.Height; ty++)
                for (int tx = 0; tx < Map.Width; tx++)
                    if (Map.Tiles[ty * Map.Width + tx] == code) found.Add((tx, ty));
            return found;
        }

        public List<TaskStation> TaskStations() => FindTiles(T.TASK).Select((t, i) =>
        {
            var c = TileCenter(t.X, t.Y);
            return new TaskStation { Index = i, Tx = t.X, Ty = t.Y, X = c.X, Y = c.Y, Type = TASK_TYPES[i % TASK_TYPES.Length] };
        }).ToList();

        public List<Vec> Spawns(int code)
        {
            var spawns = FindTiles(code).Select(t => TileCenter(t.X, t.Y)).ToList();
            if (spawns.Count > 0) return spawns;
            var floors = WalkableTiles();
            return new List<Vec> { floors.Count > 0 ? TileCenter(floors[0].X, floors[0].Y) : new Vec(R.TILE * 1.5, R.TILE * 1.5) };
        }

        List<(int X, int Y)> walkable;

        public List<(int X, int Y)> WalkableTiles()
        {
            if (walkable != null) return walkable;
            walkable = new List<(int, int)>();
            for (int ty = 0; ty < Map.Height; ty++)
                for (int tx = 0; tx < Map.Width; tx++)
                {
                    var c = Map.Tiles[ty * Map.Width + tx];
                    if (!IsSolid(c) && c != T.HAZARD && c != T.SAW) walkable.Add((tx, ty));
                }
            return walkable;
        }

        public List<Saw> Saws() => FindTiles(T.SAW).Select((t, i) =>
        {
            int minTx = t.X, maxTx = t.X;
            while (minTx - 1 >= t.X - R.SAW_SPAN_TILES && !IsSolid(TileAt(minTx - 1, t.Y))) minTx--;
            while (maxTx + 1 <= t.X + R.SAW_SPAN_TILES && !IsSolid(TileAt(maxTx + 1, t.Y))) maxTx++;
            return new Saw
            {
                OriginX = TileCenter(t.X, t.Y).X, Y = TileCenter(t.X, t.Y).Y,
                MinX = TileCenter(minTx, t.Y).X, MaxX = TileCenter(maxTx, t.Y).X, Phase = (i * 0.37) % 1,
            };
        }).ToList();

        public static Vec SawPosition(Saw saw, double timeSec, double periodSec)
        {
            var t = ((timeSec / periodSec + saw.Phase) % 1) * Math.PI * 2;
            var mid = (saw.MinX + saw.MaxX) / 2;
            var amp = (saw.MaxX - saw.MinX) / 2;
            return new Vec(mid + Math.Sin(t) * amp, saw.Y);
        }

        /** Pushes a circle out of any solid tiles it overlaps. */
        public void ResolveCollision(ref double x, ref double y, double radius)
        {
            int minTx = ToTile(x - radius), maxTx = ToTile(x + radius), minTy = ToTile(y - radius), maxTy = ToTile(y + radius);
            for (int ty = minTy; ty <= maxTy; ty++)
                for (int tx = minTx; tx <= maxTx; tx++)
                {
                    if (!IsSolid(TileAt(tx, ty))) continue;
                    double rx = tx * R.TILE, ry = ty * R.TILE;
                    double cx = Math.Max(rx, Math.Min(x, rx + R.TILE)), cy = Math.Max(ry, Math.Min(y, ry + R.TILE));
                    double dx = x - cx, dy = y - cy, d2 = dx * dx + dy * dy;
                    if (d2 >= radius * radius) continue;
                    if (d2 == 0)
                    {
                        double left = x - rx, right = rx + R.TILE - x, top = y - ry, bottom = ry + R.TILE - y;
                        var m = Math.Min(Math.Min(left, right), Math.Min(top, bottom));
                        if (m == left) x = rx - radius;
                        else if (m == right) x = rx + R.TILE + radius;
                        else if (m == top) y = ry - radius;
                        else y = ry + R.TILE + radius;
                        continue;
                    }
                    var d = Math.Sqrt(d2);
                    dx /= d;
                    dy /= d;
                    x = cx + dx * radius;
                    y = cy + dy * radius;
                }
        }

        // ---- Scenery (VR only: the regular game has none, and without any everything works as there) -------

        readonly List<Obstacle> obstacles = new List<Obstacle>();

        public IReadOnlyList<Obstacle> Obstacles => obstacles;

        public void AddObstacle(Obstacle o) => obstacles.Add(o);

        readonly HashSet<(int, int)> posts = new HashSet<(int, int)>();

        /**
         * A thin thing in the middle of an open tile. Paths go around the whole tile: a bot walking straight at its
         * flat side would stand there for good.
         */
        public void AddPost(Obstacle o, int tx, int ty)
        {
            obstacles.Add(o);
            posts.Add((tx, ty));
        }

        /**
         * Pushes a circle out of the scenery. Low things are passed over while in the air, and a player who is already
         * over one (landed on it) may walk off it.
         */
        void PushOut(ref double x, ref double y, double radius, bool airborne, double startX, double startY)
        {
            foreach (var o in obstacles)
            {
                if (o.Low && (airborne || o.Gap(startX, startY) < radius - 0.5)) continue;
                double cx = Math.Max(o.MinX, Math.Min(x, o.MaxX)), cy = Math.Max(o.MinY, Math.Min(y, o.MaxY));
                double dx = x - cx, dy = y - cy, d = JsMath.Hypot(dx, dy);
                if (d >= radius) continue;
                if (d > 0)
                {
                    x = cx + dx / d * radius;
                    y = cy + dy / d * radius;
                    continue;
                }
                // The middle is inside: leave by the nearest side that is not into a wall.
                var best = double.PositiveInfinity;
                double bx = x, by = y;
                foreach (var (px, py) in new[] { (o.MinX - radius, y), (o.MaxX + radius, y), (x, o.MinY - radius), (x, o.MaxY + radius) })
                {
                    var far = Math.Abs(px - x) + Math.Abs(py - y);
                    if (far >= best || IsSolid(TileAt(ToTile(px), ToTile(py)))) continue;
                    best = far;
                    bx = px;
                    by = py;
                }
                x = bx;
                y = by;
            }
        }

        /** The nearest place to a point where a player standing there does not touch the scenery. */
        public Vec Reachable(Vec at)
        {
            double x = at.X, y = at.Y;
            PushOut(ref x, ref y, R.PLAYER_RADIUS, false, double.MaxValue, double.MaxValue);
            return new Vec(x, y);
        }

        /** Whether something low enough to jump over is right in front of a player heading (dirX, dirY). */
        public bool LowAhead(double x, double y, double dirX, double dirY)
        {
            var r = R.PLAYER_RADIUS;
            foreach (var o in obstacles)
                if (o.Low && o.Gap(x + dirX * r * 0.5, y + dirY * r * 0.5) < r) return true;
            return false;
        }

        /** Moves a circle with axis-separated collision so it slides along walls. */
        public void MoveWithCollision(ref double x, ref double y, double dx, double dy, bool airborne = false)
        {
            double startX = x, startY = y;
            var radius = R.PLAYER_RADIUS;
            var steps = Math.Max(1, (int)Math.Ceiling(Math.Max(Math.Abs(dx), Math.Abs(dy)) / (radius * 0.5)));
            for (int i = 0; i < steps; i++)
            {
                x += dx / steps;
                ResolveCollision(ref x, ref y, radius);
                PushOut(ref x, ref y, radius, airborne, startX, startY);
                y += dy / steps;
                ResolveCollision(ref x, ref y, radius);
                PushOut(ref x, ref y, radius, airborne, startX, startY);
            }
        }

        public bool HasLineOfSight(double ax, double ay, double bx, double by)
        {
            var dist = JsMath.Hypot(bx - ax, by - ay);
            var steps = (int)Math.Ceiling(dist / (R.TILE / 4));
            for (int i = 1; i < steps; i++)
            {
                var t = (double)i / steps;
                var x = ax + (bx - ax) * t;
                var y = ay + (by - ay) * t;
                if (BlocksSight(TileAt(ToTile(x), ToTile(y)))) return false;
            }
            return true;
        }

        // ---- Pathfinding ---------------------------------------------------------------------------

        sealed class Heap
        {
            readonly List<(int I, double F)> a = new List<(int, double)>();
            public int Size => a.Count;

            public void Push(int i, double f)
            {
                a.Add((i, f));
                int n = a.Count - 1;
                while (n > 0)
                {
                    int p = (n - 1) >> 1;
                    if (a[p].F <= a[n].F) break;
                    (a[p], a[n]) = (a[n], a[p]);
                    n = p;
                }
            }

            public int Pop()
            {
                var top = a[0].I;
                var last = a[a.Count - 1];
                a.RemoveAt(a.Count - 1);
                if (a.Count > 0)
                {
                    a[0] = last;
                    int n = 0;
                    for (;;)
                    {
                        int l = n * 2 + 1, r = l + 1, m = n;
                        if (l < a.Count && a[l].F < a[m].F) m = l;
                        if (r < a.Count && a[r].F < a[m].F) m = r;
                        if (m == n) break;
                        (a[m], a[n]) = (a[n], a[m]);
                        n = m;
                    }
                }
                return top;
            }
        }

        bool Passable(int tx, int ty, bool avoidHazards)
        {
            var c = TileAt(tx, ty);
            if (IsSolid(c) || posts.Contains((tx, ty))) return false;
            return !(avoidHazards && (c == T.HAZARD || c == T.SAW));
        }

        /** 8-directional A* without corner cutting: tile centers, excluding the start tile; null when there is no way. */
        public List<Vec> FindPath(int startTx, int startTy, int goalTx, int goalTy, bool avoidHazards = true, int maxExpanded = 2500)
        {
            int W = Map.Width, H = Map.Height;
            if (!Passable(goalTx, goalTy, false)) return null;
            int startI = startTy * W + startTx, goalI = goalTy * W + goalTx;
            if (startI == goalI) return new List<Vec>();
            var g = new float[W * H];
            var from = new int[W * H];
            for (int i = 0; i < g.Length; i++) { g[i] = float.PositiveInfinity; from[i] = -1; }
            var closed = new bool[W * H];
            var heap = new Heap();
            double Estimate(int i)
            {
                double dx = Math.Abs((i % W) - goalTx), dy = Math.Abs(i / W - goalTy);
                return Math.Max(dx, dy) + 0.414 * Math.Min(dx, dy);
            }
            g[startI] = 0;
            heap.Push(startI, Estimate(startI));
            int expanded = 0;
            while (heap.Size > 0)
            {
                var cur = heap.Pop();
                if (cur == goalI) break;
                if (closed[cur]) continue;
                closed[cur] = true;
                if (++expanded > maxExpanded) return null;
                int cx = cur % W, cy = cur / W;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        int nx = cx + dx, ny = cy + dy;
                        if (!Passable(nx, ny, avoidHazards && nx + ny * W != goalI)) continue;
                        if (dx != 0 && dy != 0 && (!Passable(cx + dx, cy, avoidHazards) || !Passable(cx, cy + dy, avoidHazards))) continue;
                        var ni = ny * W + nx;
                        if (closed[ni]) continue;
                        var mud = TileAt(nx, ny) == T.MUD ? 1.6 : 1;
                        var cost = (double)g[cur] + (dx != 0 && dy != 0 ? 1.414 : 1) * mud;
                        if (cost < g[ni])
                        {
                            g[ni] = (float)cost;
                            from[ni] = cur;
                            heap.Push(ni, cost + Estimate(ni));
                        }
                    }
            }
            if (from[goalI] < 0) return null;
            var path = new List<Vec>();
            for (var i = goalI; i != startI; i = from[i]) path.Add(TileCenter(i % W, i / W));
            path.Reverse();
            return path;
        }
    }
}
