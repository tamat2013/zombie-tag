// The panel of a task game, standing in the world in front of the player: shows the game and turns a hand
// position or a mouse ray into a point on it.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using ZombieTag.Play;

namespace ZombieTag.Run
{
    public sealed class TaskPanel
    {
        const float Width = 0.6f, Height = 0.4f;
        static readonly Vector2 CloseAt = new Vector2(0.265f, 0.165f);

        public readonly MiniGame Game;
        readonly Transform root;
        readonly Shader shader;
        readonly Text label;
        readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();
        readonly List<(MeshFilter Mesh, MeshRenderer Renderer)> pool = new List<(MeshFilter, MeshRenderer)>();
        readonly List<Part> parts = new List<Part>();
        readonly Mesh cube, cylinder;
        bool wasDown = true;

        public TaskPanel(Vector3 position, Quaternion facing, string title, MiniGame game)
        {
            Game = game;
            shader = Resources.Load<Shader>("Art/Panel");
            cube = MeshOf(PrimitiveType.Cube);
            cylinder = MeshOf(PrimitiveType.Cylinder);
            root = new GameObject("Task Panel").transform;
            root.SetPositionAndRotation(position, facing);

            var canvas = new GameObject("Texts").AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)canvas.transform;
            rt.SetParent(root, false);
            rt.sizeDelta = new Vector2(600, 400);
            rt.localScale = Vector3.one * 0.001f;
            rt.localPosition = new Vector3(0, 0, -0.065f);
            canvas.gameObject.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 4;
            Write(rt, title, 30, new Vector2(-20, 165));
            Write(rt, "X", 32, CloseAt * 1000);
            label = Write(rt, "", 30, new Vector2(0, 118));
            Draw();
        }

        static Text Write(Transform parent, string text, int size, Vector2 at)
        {
            var t = Hud.MakeText(parent, size, TextAnchor.MiddleCenter);
            t.rectTransform.sizeDelta = new Vector2(480, 50);
            t.rectTransform.anchoredPosition = at;
            t.text = text;
            return t;
        }

        static Mesh MeshOf(PrimitiveType type)
        {
            var go = GameObject.CreatePrimitive(type);
            var mesh = go.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(go);
            return mesh;
        }

        /** The point under a hand that is close enough to the panel to touch it. */
        public bool Touch(Vector3 hand, out Vector2 point)
        {
            var local = root.InverseTransformPoint(hand);
            point = local;
            return Mathf.Abs(local.z) < 0.14f && Mathf.Abs(local.x) < Width / 2 + 0.06f && Mathf.Abs(local.y) < Height / 2 + 0.06f;
        }

        /** The point a mouse ray hits. */
        public bool Aim(Ray ray, out Vector2 point)
        {
            point = default;
            // The games stand a little out of the panel, so aim at their height, not at the back plate.
            var plane = new Plane(root.forward, root.position - root.forward * 0.03f);
            if (!plane.Raycast(ray, out var d)) return false;
            point = root.InverseTransformPoint(ray.GetPoint(d));
            return true;
        }

        public Vector3 WorldPoint(Vector2 point) => root.TransformPoint(new Vector3(point.x, point.y, -0.03f));

        /** Moves the game on; true when the player pressed the close button. */
        public bool Tick(bool down, Vector2 point, float dt)
        {
            var close = down && !wasDown && Vector2.Distance(point, CloseAt) < 0.035f;
            wasDown = down;
            if (close) return true;
            Game.Tick(down, point, dt);
            Draw();
            return false;
        }

        void Draw()
        {
            parts.Clear();
            parts.Add(new Part { Size = new Vector2(Width + 0.02f, Height + 0.02f), Color = new Color(0.45f, 0.5f, 0.2f), Height = 0.002f });
            parts.Add(new Part { Size = new Vector2(Width, Height), Color = new Color(0.045f, 0.06f, 0.07f), Height = 0.004f });
            parts.Add(new Part { Pos = CloseAt, Size = new Vector2(0.05f, 0.05f), Color = new Color(0.6f, 0.12f, 0.1f), Height = 0.02f });
            Game.Draw(parts);
            label.text = Game.Label;

            for (int i = 0; i < parts.Count; i++)
            {
                if (i == pool.Count)
                {
                    var go = new GameObject("Part");
                    go.transform.SetParent(root, false);
                    var made = (go.AddComponent<MeshFilter>(), go.AddComponent<MeshRenderer>());
                    made.Item2.shadowCastingMode = ShadowCastingMode.Off;
                    pool.Add(made);
                }
                var p = parts[i];
                var (mesh, renderer) = pool[i];
                var t = mesh.transform;
                renderer.gameObject.SetActive(true);
                mesh.sharedMesh = p.Round ? cylinder : cube;
                renderer.sharedMaterial = MaterialOf(p.Color);
                t.localPosition = new Vector3(p.Pos.x, p.Pos.y, -p.Height / 2);
                // A cylinder stands along Y and is 2 tall; lay it flat against the panel.
                t.localRotation = p.Round ? Quaternion.Euler(90, 0, 0) : Quaternion.Euler(0, 0, p.Angle);
                t.localScale = p.Round ? new Vector3(p.Size.x, p.Height / 2, p.Size.y) : new Vector3(p.Size.x, p.Size.y, p.Height);
            }
            for (int i = parts.Count; i < pool.Count; i++) pool[i].Renderer.gameObject.SetActive(false);
        }

        Material MaterialOf(Color color)
        {
            if (materials.TryGetValue(color, out var m)) return m;
            m = new Material(shader) { enableInstancing = true };
            m.SetColor("_BaseColor", color);
            return materials[color] = m;
        }

        public void Destroy()
        {
            foreach (var m in materials.Values) Object.Destroy(m);
            Object.Destroy(root.gameObject);
        }
    }
}
