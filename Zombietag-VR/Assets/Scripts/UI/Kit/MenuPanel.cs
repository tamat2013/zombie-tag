// The menu screen: a 1280×800 page (the regular game's desktop layout) drawn into a texture and shown 2.5 m in front
// of the player, curved around them in a headset and flat in a PC window. Pointing with the controller or the mouse,
// or moving with the stick / arrow keys, selects the pressable elements of the page.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using ZombieTag.XR;

namespace ZombieTag.UI
{
    public sealed class MenuPanel : MonoBehaviour
    {
        public const float Width = 1280, Height = 800;
        const float Distance = 2.5f, ScreenWidth = 3f, ScreenHeight = ScreenWidth * Height / Width, EyeHeight = 1.65f, Scale = 1.5f;

        XRRig rig;
        UIDocument document;
        RenderTexture texture;
        VisualElement page, ring, toasts;
        VisualElement selected;
        readonly List<(VisualElement Box, float At)> messages = new List<(VisualElement, float)>();
        const float ToastSeconds = 2.6f;
        bool curved;
        float centerY;
        Transform dot;

        /** The element pages are built into. */
        public VisualElement Page => page;
        public VisualElement Selected => selected;

        public static MenuPanel Create(XRRig rig, Color background)
        {
            var template = Resources.Load<PanelSettings>("Menu/MenuPanel");
            if (template == null)
            {
                Debug.LogError("Menu panel settings missing: run Zombie Tag > Setup Project");
                return null;
            }
            var go = new GameObject("Menu Panel");
            go.SetActive(false);
            var panel = go.AddComponent<MenuPanel>();
            panel.rig = rig;
            panel.texture = new RenderTexture((int)(Width * Scale), (int)(Height * Scale), 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
            {
                name = "Menu", antiAliasing = 1, filterMode = FilterMode.Trilinear, useMipMap = false,
            };
            var settings = Instantiate(template);
            settings.targetTexture = panel.texture;
            settings.scaleMode = PanelScaleMode.ConstantPixelSize;
            settings.scale = Scale;
            settings.clearColor = true;
            settings.colorClearValue = background;
            panel.document = go.AddComponent<UIDocument>();
            panel.document.panelSettings = settings;
            go.SetActive(true);

            var root = panel.document.rootVisualElement;
            root.style.width = Width;
            root.style.height = Height;
            panel.page = Kit.Box(root, "page").Size(Width, Height);
            panel.ring = Kit.Box(root, "ring").Border(3, Color.white).Round(14);
            panel.ring.style.position = Position.Absolute;
            panel.ring.pickingMode = PickingMode.Ignore;
            panel.ring.style.display = DisplayStyle.None;
            panel.toasts = Kit.Box(root, "toasts");
            panel.toasts.style.position = Position.Absolute;
            panel.toasts.style.left = panel.toasts.style.right = 0;
            panel.toasts.style.top = 18;
            panel.toasts.style.alignItems = Align.Center;
            panel.toasts.pickingMode = PickingMode.Ignore;

            panel.BuildScreen();
            return panel;
        }

        void BuildScreen()
        {
            curved = XRRig.HeadsetActive;
            centerY = curved ? 1.5f : EyeHeight;
            var mesh = new Mesh { name = "Menu Screen" };
            int columns = curved ? 48 : 1;
            var vertices = new Vector3[(columns + 1) * 2];
            var uv = new Vector2[vertices.Length];
            var triangles = new List<int>();
            var arc = ScreenWidth / Distance;
            for (int i = 0; i <= columns; i++)
            {
                var u = i / (float)columns;
                var angle = (u - 0.5f) * arc;
                var x = curved ? Mathf.Sin(angle) * Distance : (u - 0.5f) * ScreenWidth;
                var z = curved ? Mathf.Cos(angle) * Distance : Distance;
                vertices[i * 2] = new Vector3(x, centerY - ScreenHeight / 2, z);
                vertices[i * 2 + 1] = new Vector3(x, centerY + ScreenHeight / 2, z);
                uv[i * 2] = new Vector2(u, 0);
                uv[i * 2 + 1] = new Vector2(u, 1);
                if (i < columns) triangles.AddRange(new[] { i * 2, i * 2 + 1, i * 2 + 3, i * 2, i * 2 + 3, i * 2 + 2 });
            }
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();

            var screen = new GameObject("Screen", typeof(MeshFilter), typeof(MeshRenderer));
            screen.transform.SetParent(transform, false);
            screen.GetComponent<MeshFilter>().sharedMesh = mesh;
            var material = new Material(Resources.Load<Shader>("Menu/Screen")) { mainTexture = texture };
            screen.GetComponent<MeshRenderer>().sharedMaterial = material;

            if (!curved)
            {
                // A PC window shows the page head-on and filling it, like the desktop game.
                if (rig.Head.TryGetComponent<DesktopLook>(out var look)) look.enabled = false;
                rig.Head.transform.localRotation = Quaternion.identity;
                FitCamera();
            }
            else
            {
                var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(sphere.GetComponent<Collider>());
                sphere.name = "Pointer Dot";
                sphere.transform.SetParent(transform, false);
                sphere.transform.localScale = Vector3.one * 0.016f;
                sphere.GetComponent<MeshRenderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = Color.white };
                dot = sphere.transform;
            }
        }

        void FitCamera()
        {
            var half = Mathf.Max(ScreenHeight / 2, ScreenWidth / 2 / rig.Head.aspect);
            rig.Head.fieldOfView = 2 * Mathf.Atan(half / Distance) * Mathf.Rad2Deg;
        }

        /** The world position `depth` meters short of the screen that covers the page point (x, y). */
        public Vector3 World(float x, float y, float depth)
        {
            var u = x / Width - 0.5f;
            var onScreen = new Vector3(u * ScreenWidth, centerY + (0.5f - y / Height) * ScreenHeight, Distance);
            if (curved)
            {
                var angle = u * ScreenWidth / Distance;
                onScreen.x = Mathf.Sin(angle) * Distance;
                onScreen.z = Mathf.Cos(angle) * Distance;
            }
            var eye = new Vector3(0, EyeHeight, 0);
            return Vector3.Lerp(onScreen, eye, depth / Distance);
        }

        /** Where a ray meets the screen: the point on the page, or false when it misses. */
        public bool Hit(Ray ray, out Vector2 point, out Vector3 world)
        {
            point = default;
            world = ray.GetPoint(Distance);
            float u;
            if (curved)
            {
                var a = ray.direction.x * ray.direction.x + ray.direction.z * ray.direction.z;
                var b = 2 * (ray.origin.x * ray.direction.x + ray.origin.z * ray.direction.z);
                var c = ray.origin.x * ray.origin.x + ray.origin.z * ray.origin.z - Distance * Distance;
                var root = b * b - 4 * a * c;
                if (a < 1e-6f || root < 0) return false;
                var t = (-b + Mathf.Sqrt(root)) / (2 * a);
                if (t <= 0) return false;
                world = ray.GetPoint(t);
                u = Mathf.Atan2(world.x, world.z) / (ScreenWidth / Distance) + 0.5f;
            }
            else
            {
                if (ray.direction.z < 1e-4f) return false;
                world = ray.GetPoint((Distance - ray.origin.z) / ray.direction.z);
                u = world.x / ScreenWidth + 0.5f;
            }
            var v = (world.y - centerY) / ScreenHeight + 0.5f;
            if (u < 0 || u > 1 || v < 0 || v > 1) return false;
            point = new Vector2(u * Width, (1 - v) * Height);
            return true;
        }

        /** The pressable element under a page point. */
        public VisualElement Pick(Vector2 point)
        {
            for (var e = document.rootVisualElement.panel?.Pick(point); e != null; e = e.parent)
                if (e.userData is Press)
                {
                    // What has been scrolled out of its window cannot be pointed at.
                    var scroller = Scroller.Of(e);
                    return scroller == null || scroller.View.worldBound.Contains(point) ? e : null;
                }
            return null;
        }

        /** Shows a short message at the top of the screen, over whatever page is open. */
        public void Toast(string text, bool good, string emoji = null)
        {
            var color = good ? Kit.Toxic : Kit.Blood;
            var box = Kit.Row(toasts, Align.Center).Fill(Kit.Panel).Round(22).Pad(18, 12).Border(2, color).BorderBottom(5, color);
            box.pickingMode = PickingMode.Ignore;
            box.style.maxWidth = Width * 0.8f;
            if (Kit.EmojiIcon(emoji) != null) Widgets.Glyph(box, emoji, 18, color);
            var label = Kit.Raw(box, text, 14, 700, Kit.Main, true);
            label.style.flexShrink = 1;
            box.Gap(8);
            box.style.marginBottom = 6;
            messages.Add((box, Time.unscaledTime));
            while (messages.Count > 3) RemoveToast(0);
        }

        void RemoveToast(int index)
        {
            messages[index].Box.RemoveFromHierarchy();
            messages.RemoveAt(index);
        }

        void AnimateToasts()
        {
            for (var i = messages.Count - 1; i >= 0; i--)
            {
                var age = Time.unscaledTime - messages[i].At;
                if (age >= ToastSeconds)
                {
                    RemoveToast(i);
                    continue;
                }
                var shown = Mathf.Clamp01(Mathf.Min(age / 0.2f, (ToastSeconds - age) / 0.3f));
                messages[i].Box.style.opacity = shown;
                messages[i].Box.style.translate = new Translate(0, -20 * (1 - Mathf.Clamp01(age / 0.2f)));
            }
        }

        public void ShowPointer(Vector3 at, bool visible)
        {
            if (dot == null) return;
            dot.gameObject.SetActive(visible);
            dot.position = at * 0.998f + new Vector3(0, centerY * 0.002f, 0);
        }

        public List<VisualElement> Pressables() => page.Query<VisualElement>().Where(e => e.userData is Press).ToList();

        public VisualElement Find(string key) => Pressables().FirstOrDefault(e => e.name == key);

        public void Select(VisualElement e) => selected = e;

        /** Moves the selection to the nearest pressable element in a direction (x right, y down). */
        public void Move(Vector2 direction)
        {
            var all = Pressables();
            if (all.Count == 0) return;
            if (selected == null || selected.panel == null)
            {
                selected = all[0];
                return;
            }
            var from = selected.worldBound;
            var current = Scroller.Of(selected);
            VisualElement best = null;
            var bestScore = float.MaxValue;
            foreach (var e in all)
            {
                if (e == selected) continue;
                // Coming from outside a scrolling page, only what shows of it can be reached.
                var scroller = Scroller.Of(e);
                if (scroller != null && scroller != current && !scroller.View.worldBound.Overlaps(e.worldBound)) continue;
                var to = e.worldBound;
                var delta = to.center - from.center;
                var along = Vector2.Dot(delta, direction);
                if (along <= 4) continue;
                // How far apart the two are sideways: nothing when they overlap in that axis.
                var across = direction.x != 0
                    ? Mathf.Max(0, Mathf.Max(to.yMin - from.yMax, from.yMin - to.yMax))
                    : Mathf.Max(0, Mathf.Max(to.xMin - from.xMax, from.xMin - to.xMax));
                var side = Mathf.Abs(direction.x != 0 ? delta.y : delta.x);
                var score = along + across * 3 + side * 0.4f;
                if (score < bestScore) { bestScore = score; best = e; }
            }
            if (best == null) return;
            selected = best;
            Scroller.Of(best)?.Reveal(best);
        }

        void LateUpdate()
        {
            if (!curved && rig != null) FitCamera();
            AnimateToasts();
            if (selected == null || selected.panel == null || float.IsNaN(selected.worldBound.width))
            {
                ring.style.display = DisplayStyle.None;
                return;
            }
            var r = selected.worldBound;
            var scroller = Scroller.Of(selected);
            if (scroller != null)
            {
                var view = scroller.View.worldBound;
                r = Rect.MinMaxRect(r.xMin, Mathf.Max(r.yMin, view.yMin), r.xMax, Mathf.Min(r.yMax, view.yMax));
                if (r.height <= 0)
                {
                    ring.style.display = DisplayStyle.None;
                    return;
                }
            }
            ring.style.display = DisplayStyle.Flex;
            ring.style.left = r.x - 3;
            ring.style.top = r.y - 3;
            ring.style.width = r.width + 6;
            ring.style.height = r.height + 6;
        }

        void OnDestroy()
        {
            if (document != null && document.panelSettings != null) Destroy(document.panelSettings);
            if (texture != null) texture.Release();
        }
    }
}
