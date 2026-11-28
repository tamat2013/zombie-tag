// The slow tiles of a map in 3D: a thick, sticky chemical spill that leaked from burst pipes in the ceiling. It
// has real thickness, bubbles, drips and splashes underfoot, so it is clear why walking through it is slow. Only
// the look is here: which tiles slow you and by how much comes from the engine.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using ZombieTag.Art;
using ZombieTag.Core;
using Grid = ZombieTag.Core.Grid;
using Random = UnityEngine.Random;

namespace ZombieTag.Run
{
    public sealed class Sludge
    {
        const float Tile = LevelBuilder.MetersPerTile;
        const float Under = -0.012f; // below the floor: where the spill ends
        const int Cells = 12;
        const int BubbleCount = 14;

        sealed class Bubble
        {
            public Transform Body;
            public float Age, Life, Radius;
        }

        sealed class Drip
        {
            public Transform Drop, Stream;
            public Vector3 Mouth;
            public float Fall, Wait;
        }

        readonly Grid grid;
        readonly Transform root;
        readonly List<Vector2Int> tiles = new List<Vector2Int>();
        readonly List<Bubble> bubbles = new List<Bubble>();
        readonly List<Drip> drips = new List<Drip>();
        readonly List<Vector2Int> near = new List<Vector2Int>();
        Bits drops;
        float lastTime = -1;

        public Sludge(ArtLibrary art, Grid grid, GameMap map, Transform parent, Transform props)
        {
            this.grid = grid;
            root = new GameObject("Sludge").transform;
            root.SetParent(parent, false);

            var seen = new HashSet<Vector2Int>();
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    if (!Mud(x, y) || seen.Contains(new Vector2Int(x, y))) continue;
                    var spill = Flood(new Vector2Int(x, y), seen);
                    tiles.AddRange(spill);
                    Surface(spill, art.Mat("Sludge"));
                    Pipes(art, spill, props);
                }
            if (tiles.Count == 0) return;

            drops = Bits.Create(root, art.Mat("SludgeBubble"), null, true);
            var ball = PrimitiveMesh(PrimitiveType.Sphere);
            for (int i = 0; i < BubbleCount; i++)
                bubbles.Add(new Bubble { Body = Ball("Bubble", ball, art.Mat("SludgeBubble")) });
            var tube = PrimitiveMesh(PrimitiveType.Cylinder);
            foreach (var d in drips)
            {
                d.Drop = Ball("Drip", ball, art.Mat("SludgeBubble"));
                d.Stream = Ball("Stream", tube, art.Mat("SludgeBubble"));
                d.Stream.position = new Vector3(d.Mouth.x, d.Mouth.y * 0.5f, d.Mouth.z);
                d.Stream.gameObject.SetActive(true);
            }
        }

        bool Mud(int x, int y) => grid.TileAt(x, y) == T.MUD;

        public bool Covers(Vector3 p) => Mud(Mathf.FloorToInt(p.x / Tile), Mathf.FloorToInt(p.z / Tile));

        List<Vector2Int> Flood(Vector2Int start, HashSet<Vector2Int> seen)
        {
            var found = new List<Vector2Int> { start };
            seen.Add(start);
            for (int i = 0; i < found.Count; i++)
                foreach (var side in Grid.Sides)
                {
                    var next = found[i] + new Vector2Int(side[0], side[1]);
                    if (Mud(next.x, next.y) && seen.Add(next)) found.Add(next);
                }
            return found;
        }

        /** How high the spill stands at a point: a lumpy blot with a ragged edge that stays inside its tiles. */
        float Height(float x, float z)
        {
            int tx = Mathf.FloorToInt(x / Tile), ty = Mathf.FloorToInt(z / Tile);
            if (!Mud(tx, ty)) return Under;
            var edge = 1f;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (Mud(tx + dx, ty + dy)) continue;
                    var ox = Mathf.Max(0, Mathf.Max((tx + dx) * Tile - x, x - (tx + dx + 1) * Tile));
                    var oz = Mathf.Max(0, Mathf.Max((ty + dy) * Tile - z, z - (ty + dy + 1) * Tile));
                    edge = Mathf.Min(edge, Mathf.Sqrt(ox * ox + oz * oz));
                }
            // Round off the corners that stick out.
            const float round = 0.7f;
            for (int sy = -1; sy <= 1; sy += 2)
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    if (Mud(tx + sx, ty) || Mud(tx, ty + sy)) continue;
                    var cx = (tx + (sx + 1) / 2) * Tile - sx * round;
                    var cz = (ty + (sy + 1) / 2) * Tile - sy * round;
                    float px = (x - cx) * sx, pz = (z - cz) * sy;
                    if (px > 0 && pz > 0) edge = Mathf.Min(edge, round - Mathf.Sqrt(px * px + pz * pz));
                }
            var inside = edge - 0.02f - 0.5f * Mathf.PerlinNoise(x * 1.5f + 7.3f, z * 1.5f + 1.9f)
                - 0.1f * Mathf.PerlinNoise(x * 6f, z * 6f);
            if (inside <= 0) return Under;
            var body = Mathf.SmoothStep(0, 1, inside / 0.14f);
            var lumps = (Mathf.PerlinNoise(x * 2.2f, z * 2.2f) - 0.5f) * 0.09f + (Mathf.PerlinNoise(x * 5f, z * 5f) - 0.5f) * 0.025f;
            return Under + body * (0.07f + lumps);
        }

        void Surface(List<Vector2Int> spill, Material material)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();
            const float step = Tile / Cells, e = 0.03f;
            foreach (var t in spill)
            {
                var first = v.Count;
                for (int j = 0; j <= Cells; j++)
                    for (int i = 0; i <= Cells; i++)
                    {
                        float x = t.x * Tile + i * step, z = t.y * Tile + j * step;
                        v.Add(new Vector3(x, Height(x, z), z));
                        n.Add(new Vector3(Height(x - e, z) - Height(x + e, z), 2 * e, Height(x, z - e) - Height(x, z + e)).normalized);
                        uv.Add(new Vector2(x, z) * 0.45f);
                    }
                for (int j = 0; j < Cells; j++)
                    for (int i = 0; i < Cells; i++)
                    {
                        int a = first + j * (Cells + 1) + i, b = a + Cells + 1, c = b + 1, d = a + 1;
                        if (v[a].y <= Under && v[b].y <= Under && v[c].y <= Under && v[d].y <= Under) continue;
                        tri.AddRange(new[] { a, b, c, a, c, d });
                    }
            }
            var mesh = new Mesh { name = "sludge" };
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tri, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            var go = new GameObject("Spill");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        /** Where it came from: one burst pipe in the ceiling for every sixteen tiles, still dripping. */
        void Pipes(ArtLibrary art, List<Vector2Int> spill, Transform props)
        {
            var count = Mathf.Max(1, spill.Count / 16);
            var sorted = new List<Vector2Int>(spill);
            sorted.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            for (int i = 0; i < count; i++)
            {
                var t = sorted[(2 * i + 1) * sorted.Count / (2 * count)];
                var at = new Vector3((t.x + 0.5f) * Tile + 0.2f, LevelBuilder.WallHeight, (t.y + 0.5f) * Tile - 0.15f);
                art.Spawn("broken_pipe", props, at, (t.x * 67 + t.y * 31) % 360);
                drips.Add(new Drip { Mouth = at + Vector3.down * 0.52f, Wait = Random.value });
            }
        }

        static Mesh PrimitiveMesh(PrimitiveType type)
        {
            var primitive = GameObject.CreatePrimitive(type);
            var mesh = primitive.GetComponent<MeshFilter>().sharedMesh;
            UnityEngine.Object.Destroy(primitive);
            return mesh;
        }

        Transform Ball(string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            go.SetActive(false);
            return go.transform;
        }

        /** Drops thrown up out of the spill, by a foot, a bursting bubble or a drip. */
        public void Splash(Vector3 at, int count = 8, float strength = 1)
        {
            if (drops == null) return;
            for (int i = 0; i < count; i++)
            {
                var side = Random.insideUnitCircle;
                drops.Add(new Vector3(at.x + side.x * 0.08f, 0.05f, at.z + side.y * 0.08f),
                    new Vector3(side.x * 0.8f, Random.Range(0.7f, 1.7f), side.y * 0.8f) * strength,
                    Random.Range(0.008f, 0.022f) * Mathf.Max(0.6f, strength), 1f);
            }
        }

        /** Bubbles swell and pop near the player; drips fall from the pipes. */
        public void Tick(Vector3 viewer, float time)
        {
            if (tiles.Count == 0) return;
            var dt = lastTime < 0 ? 0 : Mathf.Min(time - lastTime, 0.05f);
            lastTime = time;

            near.Clear();
            foreach (var t in tiles)
            {
                float dx = (t.x + 0.5f) * Tile - viewer.x, dz = (t.y + 0.5f) * Tile - viewer.z;
                if (dx * dx + dz * dz < 81) near.Add(t);
            }

            foreach (var b in bubbles)
            {
                b.Age += dt;
                if (b.Age >= b.Life)
                {
                    if (b.Body.gameObject.activeSelf) Splash(b.Body.position, 3, 0.45f);
                    b.Body.gameObject.SetActive(false);
                    if (near.Count == 0) continue;
                    var t = near[Random.Range(0, near.Count)];
                    float x = (t.x + Random.value) * Tile, z = (t.y + Random.value) * Tile;
                    var h = Height(x, z);
                    if (h < 0.025f) continue; // tries again next frame
                    b.Age = 0;
                    b.Life = Random.Range(0.8f, 2.4f);
                    b.Radius = Random.Range(0.035f, 0.11f);
                    b.Body.position = new Vector3(x, h - 0.006f, z);
                    b.Body.gameObject.SetActive(true);
                }
                var size = b.Radius * 2 * Mathf.Sqrt(Mathf.Clamp01(b.Age / b.Life) * 0.85f + 0.15f);
                b.Body.localScale = new Vector3(size, size * 0.75f, size);
            }

            foreach (var d in drips)
            {
                // The stream sags and swells as it pours (the cylinder is 2 m tall and 1 m wide).
                var thick = 0.028f + 0.012f * Mathf.Sin(time * 7 + d.Mouth.x * 3) * Mathf.Sin(time * 2.3f + d.Mouth.z);
                d.Stream.localScale = new Vector3(thick, d.Mouth.y * 0.5f, thick);
                if (d.Wait > 0)
                {
                    // A drop gathers at the torn end before it falls.
                    d.Wait -= dt;
                    d.Drop.gameObject.SetActive(true);
                    d.Drop.position = d.Mouth;
                    d.Drop.localScale = Vector3.one * (0.045f * Mathf.Clamp01(1 - d.Wait));
                    d.Fall = 0;
                    continue;
                }
                d.Fall += dt;
                var y = d.Mouth.y - 4.9f * d.Fall * d.Fall;
                if (y <= 0.05f)
                {
                    Splash(new Vector3(d.Mouth.x, 0, d.Mouth.z), 6, 0.8f);
                    d.Wait = Random.Range(0.6f, 1.8f);
                    continue;
                }
                d.Drop.position = new Vector3(d.Mouth.x, y, d.Mouth.z);
                d.Drop.localScale = new Vector3(0.035f, 0.035f + d.Fall * 0.1f, 0.035f);
            }
        }
    }
}
