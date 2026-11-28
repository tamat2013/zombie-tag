// Things that only exist in the 3D view: broken pieces that fly and settle, dust, and the sound waves in the air.
// None of it touches the rules: where something lands and who hears it is decided by the engine.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace ZombieTag.Run
{
    /** Small rough pieces that fly, bounce off the floor and walls and come to rest, all drawn as one mesh. */
    public sealed class Bits : MonoBehaviour
    {
        sealed class Bit
        {
            public Vector3 At, Velocity, Spin;
            public Quaternion Turn;
            public float Rest;
            public bool Resting;
            public readonly Vector3[] Corners = new Vector3[6]; // a lopsided eight-sided lump
        }

        // Corners: +x, -x, +y, -y, +z, -z. Each face clockwise seen from outside.
        static readonly int[] Faces = { 2, 4, 0, 2, 1, 4, 2, 0, 5, 2, 5, 1, 3, 0, 4, 3, 4, 1, 3, 5, 0, 3, 1, 5 };

        readonly List<Bit> bits = new List<Bit>();
        Func<Vector3, bool> solid;
        bool vanish;
        Mesh mesh;

        /** `vanishOnLanding` is for liquid drops: they disappear into the floor instead of lying there. */
        public static Bits Create(Transform parent, Material material, Func<Vector3, bool> solid, bool vanishOnLanding = false)
        {
            var go = new GameObject("Bits");
            go.transform.SetParent(parent, false);
            var b = go.AddComponent<Bits>();
            b.solid = solid;
            b.vanish = vanishOnLanding;
            b.mesh = new Mesh { name = "bits" };
            b.mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = b.mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return b;
        }

        public void Add(Vector3 at, Vector3 velocity, float size, float flatness = 0.6f)
        {
            var bit = new Bit { At = at, Velocity = velocity, Turn = Random.rotation, Spin = Random.insideUnitSphere * 900 };
            for (int i = 0; i < 6; i++)
            {
                var axis = new Vector3(i < 2 ? 1 : 0, i == 2 || i == 3 ? 1 : 0, i > 3 ? 1 : 0) * (i % 2 == 0 ? 1 : -1);
                var thin = i == 2 || i == 3 ? flatness : 1f;
                bit.Corners[i] = (axis + Random.insideUnitSphere * 0.45f) * (size * thin * Random.Range(0.6f, 1.2f));
            }
            bit.Rest = size * flatness * 0.55f;
            bits.Add(bit);
            enabled = true;
        }

        void Update()
        {
            var dt = Mathf.Min(Time.deltaTime, 0.033f);
            var moving = false;
            for (int i = bits.Count - 1; i >= 0; i--)
            {
                var b = bits[i];
                if (b.Resting) continue;
                moving = true;
                b.Velocity += Vector3.down * (9.8f * dt);
                var next = b.At + b.Velocity * dt;
                if (solid != null && solid(new Vector3(next.x, 0, b.At.z))) { b.Velocity.x *= -0.35f; next.x = b.At.x; }
                if (solid != null && solid(new Vector3(next.x, 0, next.z))) { b.Velocity.z *= -0.35f; next.z = b.At.z; }
                b.Turn = Quaternion.Euler(b.Spin * dt) * b.Turn;
                if (next.y <= b.Rest)
                {
                    if (vanish) { bits.RemoveAt(i); continue; }
                    next.y = b.Rest;
                    b.Velocity = new Vector3(b.Velocity.x * 0.55f, -b.Velocity.y * 0.28f, b.Velocity.z * 0.55f);
                    b.Spin *= 0.5f;
                    if (b.Velocity.y < 0.35f)
                    {
                        // Lie down on the flat side.
                        b.Resting = true;
                        b.Turn = Quaternion.Euler(Random.Range(-12f, 12f), b.Turn.eulerAngles.y, Random.Range(-12f, 12f));
                    }
                }
                b.At = next;
            }
            Rebuild();
            if (!moving) enabled = false; // everything lies still (or sank): the mesh stays as it is
        }

        void Rebuild()
        {
            var v = new Vector3[bits.Count * Faces.Length];
            var n = new Vector3[v.Length];
            var tri = new int[v.Length];
            for (int i = 0; i < bits.Count; i++)
            {
                var b = bits[i];
                for (int f = 0; f < Faces.Length; f += 3)
                {
                    int k = i * Faces.Length + f;
                    for (int c = 0; c < 3; c++)
                    {
                        v[k + c] = b.At + b.Turn * b.Corners[Faces[f + c]];
                        tri[k + c] = k + c;
                    }
                    n[k] = n[k + 1] = n[k + 2] = Vector3.Cross(v[k + 1] - v[k], v[k + 2] - v[k]).normalized;
                }
            }
            mesh.Clear();
            mesh.vertices = v;
            mesh.normals = n;
            mesh.triangles = tri;
            mesh.RecalculateBounds();
        }
    }

    /**
     * Soft puffs of dust that burst and fade, and powder that lies on the floor for the rest of the match. Over time
     * thin wisps keep lifting off the powder into the air, and what lies there spreads out and thins a little. One mesh.
     */
    public sealed class Dust : MonoBehaviour
    {
        sealed class Puff
        {
            public Vector3 At, Velocity;
            public float Size, Grow, Age, Life, Angle;
            public Color Color;
            public bool Floor, Rising;
        }

        const float Settling = 90f; // seconds until the powder has spread as far as it will

        readonly List<Puff> puffs = new List<Puff>();
        Transform viewer;
        Mesh mesh;
        Vector3 pile;
        Color wisp;
        float lifting, nextWisp;

        public static Dust Create(Transform parent, Material material, Transform viewer)
        {
            var go = new GameObject("Dust");
            go.transform.SetParent(parent, false);
            var d = go.AddComponent<Dust>();
            d.viewer = viewer;
            d.mesh = new Mesh { name = "dust" };
            d.mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = d.mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return d;
        }

        /** A cloud puff in the air. */
        public void Cloud(Vector3 at, Vector3 velocity, float size, float life, Color color) => puffs.Add(new Puff
        {
            At = at, Velocity = velocity, Size = size, Grow = size * 2.2f, Life = life, Angle = Random.Range(0, 360f), Color = color,
        });

        /** Powder on the floor. It never goes away. */
        public void Powder(Vector3 at, float size, Color color) => puffs.Add(new Puff
        {
            At = at, Size = size, Floor = true, Angle = Random.Range(0, 360f), Color = color,
        });

        /** From now on, dust keeps lifting off the powder around `at`: often at first, then now and then. */
        public void Lift(Vector3 at, Color color)
        {
            pile = at;
            wisp = color;
            lifting = Time.time;
            nextWisp = Time.time + 1.2f;
        }

        void Wisp()
        {
            if (lifting <= 0 || Time.time < nextWisp) return;
            var age = Mathf.Clamp01((Time.time - lifting) / Settling);
            nextWisp = Time.time + Mathf.Lerp(0.18f, 0.9f, age) * Random.Range(0.6f, 1.4f);
            var side = Random.insideUnitCircle * Mathf.Lerp(0.35f, 0.65f, age);
            var c = wisp;
            c.a = Mathf.Lerp(0.36f, 0.22f, age) * Random.Range(0.7f, 1.2f);
            puffs.Add(new Puff
            {
                At = pile + new Vector3(side.x, 0.04f, side.y),
                Velocity = new Vector3(Random.Range(-0.07f, 0.07f), Random.Range(0.12f, 0.32f), Random.Range(-0.07f, 0.07f)),
                Size = Random.Range(0.07f, 0.16f), Grow = Random.Range(0.2f, 0.4f), Life = Random.Range(2.5f, 5f),
                Angle = Random.Range(0, 360f), Color = c, Rising = true,
            });
        }

        void LateUpdate()
        {
            var dt = Time.deltaTime;
            Wisp();
            for (int i = puffs.Count - 1; i >= 0; i--)
            {
                var p = puffs[i];
                p.Age += dt;
                if (p.Floor) continue;
                if (p.Age >= p.Life) { puffs.RemoveAt(i); continue; }
                if (p.Rising)
                {
                    // Wafts up, swaying a little.
                    p.At += (p.Velocity + new Vector3(Mathf.Sin(p.Age * 1.7f + p.Angle), 0, Mathf.Cos(p.Age * 1.3f + p.Angle)) * 0.04f) * dt;
                    p.Angle += 14 * dt;
                    continue;
                }
                p.Velocity *= Mathf.Exp(-dt * 2.6f);
                p.At += (p.Velocity + Vector3.down * 0.05f) * dt;
                p.At.y = Mathf.Max(p.At.y, 0.05f);
            }
            Rebuild();
        }

        void Rebuild()
        {
            var v = new Vector3[puffs.Count * 4];
            var uv = new Vector2[v.Length];
            var colors = new Color[v.Length];
            var tri = new int[puffs.Count * 6];
            for (int i = 0; i < puffs.Count; i++)
            {
                var p = puffs[i];
                var k = p.Floor ? 1 : p.Age / p.Life;
                var spread = p.Floor ? Mathf.Clamp01(p.Age / Settling) : 0;
                var half = (p.Floor ? p.Size * (1 + 0.35f * spread) : p.Size + p.Grow * Mathf.Sqrt(k)) * 0.5f;
                var facing = p.Floor || viewer == null ? Quaternion.Euler(90, 0, 0) : viewer.rotation;
                var turn = facing * Quaternion.Euler(0, 0, p.Angle);
                Vector3 right = turn * Vector3.right * half, up = turn * Vector3.up * half;
                int a = i * 4;
                v[a] = p.At - right - up; v[a + 1] = p.At - right + up; v[a + 2] = p.At + right + up; v[a + 3] = p.At + right - up;
                uv[a] = new Vector2(0, 0); uv[a + 1] = new Vector2(0, 1); uv[a + 2] = new Vector2(1, 1); uv[a + 3] = new Vector2(1, 0);
                var c = p.Color;
                c.a *= p.Floor ? 1 - 0.4f * spread : Mathf.Min(1, k * 12) * (1 - k);
                colors[a] = colors[a + 1] = colors[a + 2] = colors[a + 3] = c;
                Array.Copy(new[] { a, a + 1, a + 2, a, a + 2, a + 3 }, 0, tri, i * 6, 6);
            }
            mesh.Clear();
            mesh.vertices = v;
            mesh.uv = uv;
            mesh.colors = colors;
            mesh.triangles = tri;
            mesh.RecalculateBounds();
        }
    }

    /** A thrown limestone breaking apart. Chips and powder stay for the rest of the match, giving off dust. */
    public static class StoneBurst
    {
        static readonly Color Pale = new Color(0.5f, 0.47f, 0.37f);

        public static void At(Transform parent, Vector3 point, Vector3 forward, Material stone, Material dust,
            Transform viewer, Func<Vector3, bool> solid)
        {
            var floor = new Vector3(point.x, 0, point.z);
            var bits = Bits.Create(parent, stone, solid);
            void Piece(int count, float small, float big, float speed)
            {
                for (int i = 0; i < count; i++)
                {
                    var side = Random.insideUnitCircle;
                    var velocity = new Vector3(side.x, 0, side.y) * (speed * Random.Range(0.4f, 1f))
                        + forward * Random.Range(0, 1.2f) + Vector3.up * Random.Range(0.4f, 2.4f);
                    bits.Add(floor + new Vector3(side.x * 0.04f, 0.08f, side.y * 0.04f), velocity, Random.Range(small, big));
                }
            }
            Piece(4, 0.05f, 0.07f, 0.7f); // the broken core
            Piece(16, 0.022f, 0.04f, 1.5f);
            Piece(34, 0.007f, 0.018f, 2.2f); // grit

            var cloud = Dust.Create(parent, dust, viewer);
            for (int i = 0; i < 14; i++)
            {
                var side = Random.insideUnitCircle;
                var velocity = new Vector3(side.x, 0, side.y) * 1.4f + Vector3.up * Random.Range(0.1f, 1.3f) + forward * 0.4f;
                cloud.Cloud(floor + Vector3.up * 0.1f, velocity, Random.Range(0.12f, 0.22f), Random.Range(1.4f, 3.2f),
                    new Color(Pale.r, Pale.g, Pale.b, Random.Range(0.35f, 0.6f)));
            }
            cloud.Lift(floor, Pale);
            cloud.Powder(floor + Vector3.up * 0.007f, 0.75f, new Color(Pale.r, Pale.g, Pale.b, 0.65f));
            for (int i = 0; i < 9; i++)
            {
                var side = Random.insideUnitCircle * 0.65f + new Vector2(forward.x, forward.z) * 0.2f;
                var at = floor + new Vector3(side.x, 0.008f + i * 0.0002f, side.y);
                if (solid == null || !solid(at))
                    cloud.Powder(at, Random.Range(0.18f, 0.4f), new Color(Pale.r, Pale.g, Pale.b, Random.Range(0.3f, 0.55f)));
            }
        }
    }

    /**
     * Noises you can "see": hollow shells of sound that swell out from where the noise is, in the air. Being round
     * in space, they show direction and distance to both eyes. Each shell is fainter the farther it has travelled,
     * and it does not pass through things: where it meets a wall, a crate, the floor or the ceiling it stops and
     * flattens against it. A noise behind a wall leaves a rippling mark on the viewer's side of that wall.
     */
    public sealed class SoundWaves
    {
        const int Shells = 3, Around = 32, Down = 18, Corners = (Around + 1) * (Down + 1);
        const float MarkSize = 1.2f;

        sealed class Shell
        {
            public Renderer Renderer;
            public Mesh Mesh;
            public readonly Vector3[] Points = new Vector3[Corners];
            public readonly Vector2[] Stuck = new Vector2[Corners];
        }

        readonly List<Shell> shells = new List<Shell>();
        readonly List<Renderer> marks = new List<Renderer>();
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        readonly Material wave, mark;
        readonly LevelBuilder level;
        readonly Transform root;
        readonly Vector3[] directions = new Vector3[Corners];
        readonly float[] reach = new float[Corners];
        readonly int[] triangles = new int[Around * Down * 6];
        readonly Mesh quad;
        int used, usedMarks;

        public SoundWaves(Shader waveShader, Shader markShader, LevelBuilder level)
        {
            wave = new Material(waveShader);
            mark = new Material(markShader);
            this.level = level;
            root = new GameObject("Sound Waves").transform;

            int v = 0, t = 0;
            for (int y = 0; y <= Down; y++)
                for (int x = 0; x <= Around; x++)
                {
                    float down = Mathf.PI * y / Down, around = 2 * Mathf.PI * x / Around;
                    directions[v++] = new Vector3(Mathf.Sin(down) * Mathf.Cos(around), Mathf.Cos(down), Mathf.Sin(down) * Mathf.Sin(around));
                }
            for (int y = 0; y < Down; y++)
                for (int x = 0; x < Around; x++)
                {
                    int a = y * (Around + 1) + x, b = a + Around + 1;
                    triangles[t++] = a; triangles[t++] = a + 1; triangles[t++] = b;
                    triangles[t++] = a + 1; triangles[t++] = b + 1; triangles[t++] = b;
                }

            quad = new Mesh
            {
                vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f), new Vector3(0.5f, -0.5f) },
                uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) },
                triangles = new[] { 0, 1, 2, 0, 2, 3 },
            };
        }

        public void Begin() => used = usedMarks = 0;

        /** One noise: `radius` is how far each shell swells, in meters; `viewer` is where it is looked at from. */
        public void Add(Vector3 at, float radius, Color color, float time, Vector3 viewer)
        {
            for (int i = 0; i < Corners; i++) reach[i] = level.SoundReach(at, directions[i], radius);

            for (int k = 0; k < Shells; k++)
            {
                var phase = Mathf.Repeat(time * 0.85f + k / (float)Shells, 1f);
                if (used == shells.Count) shells.Add(NewShell());
                var shell = shells[used++];
                var size = Mathf.Lerp(0.1f, radius, phase);
                for (int i = 0; i < Corners; i++)
                {
                    var stopped = size > reach[i];
                    shell.Points[i] = directions[i] * (stopped ? reach[i] : size);
                    shell.Stuck[i] = new Vector2(stopped ? 1 : 0, 0);
                }
                shell.Mesh.vertices = shell.Points;
                shell.Mesh.uv = shell.Stuck;
                shell.Mesh.bounds = new Bounds(Vector3.zero, Vector3.one * (2 * radius));
                shell.Renderer.gameObject.SetActive(true);
                shell.Renderer.transform.position = at;
                var c = color;
                c.a *= Mathf.Pow(1 - phase, 1.5f) * Mathf.Min(1, phase * 7);
                block.Clear();
                block.SetColor("_BaseColor", c);
                shell.Renderer.SetPropertyBlock(block);
            }

            if (level.WallBetween(viewer, at, out var face, out var normal)) Mark(face, normal, at, color, time);
        }

        Shell NewShell()
        {
            var shell = new Shell { Mesh = new Mesh() };
            shell.Mesh.MarkDynamic();
            shell.Mesh.vertices = shell.Points;
            shell.Mesh.normals = directions; // the shading follows the round wave, also where it is flattened
            shell.Mesh.triangles = triangles;
            shell.Renderer = Part("Shell", shell.Mesh, wave);
            return shell;
        }

        void Mark(Vector3 face, Vector3 normal, Vector3 source, Color color, float time)
        {
            if (usedMarks == marks.Count) marks.Add(Part("Wall Mark", quad, mark));
            var m = marks[usedMarks++];
            m.gameObject.SetActive(true);
            m.transform.position = face + normal * 0.03f;
            m.transform.rotation = Quaternion.LookRotation(normal);
            m.transform.localScale = new Vector3(MarkSize, MarkSize, 1);
            var c = color;
            c.a = Mathf.Lerp(1, 0.45f, Vector3.Distance(face, source) / 14); // farther behind the wall, fainter
            block.Clear();
            block.SetColor("_BaseColor", c);
            block.SetFloat("_Phase", Mathf.Repeat(time * 0.85f, 1f));
            m.SetPropertyBlock(block);
        }

        Renderer Part(string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        public void End()
        {
            for (int i = used; i < shells.Count; i++) shells[i].Renderer.gameObject.SetActive(false);
            for (int i = usedMarks; i < marks.Count; i++) marks[i].gameObject.SetActive(false);
        }
    }
}
