// The panel of a task game, standing in the world in front of the player: shows the game and turns a hand
// position or a mouse ray into a point on it.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using ZombieTag.Art;
using ZombieTag.Play;

namespace ZombieTag.Run
{
    public sealed class TaskPanel
    {
        const float Width = 0.6f, Height = 0.4f;
        static readonly Vector2 CloseAt = new Vector2(0.265f, 0.165f);

        public readonly MiniGame Game;
        readonly Transform root;
        readonly ArtLibrary art;
        readonly Text label;
        /** A model on the panel and the surfaces of it that take a color. */
        sealed class Piece
        {
            public GameObject Object;
            public readonly List<(Renderer Renderer, int Slot, Material Base)> Colored = new List<(Renderer, int, Material)>();
        }

        readonly Dictionary<(Material, Color), Material> materials = new Dictionary<(Material, Color), Material>();
        readonly Dictionary<string, List<Piece>> pool = new Dictionary<string, List<Piece>>();
        readonly Dictionary<string, int> used = new Dictionary<string, int>();
        readonly List<Part> parts = new List<Part>();
        bool wasDown = true;

        public TaskPanel(ArtLibrary art, Vector3 position, Quaternion facing, string title, MiniGame game)
        {
            this.art = art;
            Game = game;
            root = new GameObject("Task Panel").transform;
            root.SetPositionAndRotation(position, facing);

            var canvas = new GameObject("Texts").AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)canvas.transform;
            rt.SetParent(root, false);
            rt.sizeDelta = new Vector2(600, 400);
            rt.localScale = Vector3.one * 0.001f;
            rt.localPosition = new Vector3(0, 0, -0.034f);
            canvas.gameObject.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 4;
            Write(rt, title, 30, new Vector2(-20, 165));
            Write(rt, "X", 32, CloseAt * 1000);
            label = Write(rt, "", 30, new Vector2(0, 118));

            // A small work light over the case, so it reads in the dark.
            var lamp = new GameObject("Light").AddComponent<Light>();
            lamp.transform.SetParent(root, false);
            lamp.transform.localPosition = new Vector3(0f, 0.15f, -0.55f);
            lamp.type = LightType.Point;
            lamp.color = new Color(1f, 0.93f, 0.82f);
            lamp.range = 0.9f;
            lamp.intensity = 0.018f;
            lamp.shadows = LightShadows.None;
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
            parts.Add(new Part { Model = "panel_board", Scale = Vector2.one });
            parts.Add(new Part { Model = "panel_close", Pos = CloseAt, Height = MiniGame.Floor, Scale = Vector2.one });
            Game.Draw(parts);
            label.text = Game.Label;

            used.Clear();
            foreach (var p in parts)
            {
                if (!pool.TryGetValue(p.Model, out var pieces)) pool[p.Model] = pieces = new List<Piece>();
                used.TryGetValue(p.Model, out var n);
                if (n == pieces.Count) pieces.Add(Make(p.Model));
                used[p.Model] = n + 1;

                var piece = pieces[n];
                piece.Object.SetActive(true);
                var t = piece.Object.transform;
                t.localPosition = new Vector3(p.Pos.x, p.Pos.y, -p.Height);
                // The models face away from the player as imported: turn them round.
                t.localRotation = Quaternion.Euler(0, 0, p.Angle) * Quaternion.Euler(0, 180, 0);
                t.localScale = new Vector3(p.Scale.x, p.Scale.y, 1);
                if (p.Tint is Color color)
                    foreach (var (renderer, slot, template) in piece.Colored)
                    {
                        var list = renderer.sharedMaterials;
                        var wanted = Colored(template, color);
                        if (list[slot] == wanted) continue;
                        list[slot] = wanted;
                        renderer.sharedMaterials = list;
                    }
            }
            foreach (var entry in pool)
            {
                used.TryGetValue(entry.Key, out var n);
                for (int i = n; i < entry.Value.Count; i++) entry.Value[i].Object.SetActive(false);
            }
        }

        Piece Make(string model)
        {
            var piece = new Piece { Object = art.Spawn(model, root, root.position) };
            foreach (var r in piece.Object.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                var list = r.sharedMaterials;
                for (int i = 0; i < list.Length; i++)
                    if (list[i] != null && (list[i] == art.Mat("Tint") || list[i] == art.Mat("Lamp"))) piece.Colored.Add((r, i, list[i]));
            }
            return piece;
        }

        Material Colored(Material template, Color color)
        {
            if (materials.TryGetValue((template, color), out var m)) return m;
            m = new Material(template);
            // Lamps shine; colored plastic glows only a little. Both stay deep enough that blue and green are told apart.
            var lamp = template.name == "Lamp";
            var body = color * (lamp ? 0.25f : 0.65f);
            body.a = 1;
            m.SetColor("_BaseColor", body);
            m.SetColor("_EmissionColor", color * (lamp ? 0.85f : 0.28f));
            return materials[(template, color)] = m;
        }

        public void Destroy()
        {
            foreach (var m in materials.Values) Object.Destroy(m);
            Object.Destroy(root.gameObject);
        }
    }
}
