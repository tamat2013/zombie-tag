// The in-match HUD: a see-through panel that floats in front of the player's head and is always drawn on top.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace ZombieTag.Run
{
    public sealed class Hud
    {
        public Text Role, Timer, Counts, Center, Prompt, Stone, Controls;
        readonly (Image Back, Image Cooling, Text Text)[] abilities = new (Image, Image, Text)[3];
        readonly Text feed;
        readonly Image tint, barBack, bar;
        readonly Transform root, head;
        readonly Material onTop;
        readonly List<(string Text, float Until)> lines = new List<(string, float)>();
        float flashUntil;
        Color flashColor;

        public static Text MakeText(Transform parent, int size, TextAnchor anchor)
        {
            var t = new GameObject("Text").AddComponent<Text>();
            t.transform.SetParent(parent, false);
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = size;
            t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            t.raycastTarget = false;
            var shadow = t.gameObject.AddComponent<Outline>();
            shadow.effectColor = new Color(0, 0, 0, 0.9f);
            shadow.effectDistance = new Vector2(2, -2);
            return t;
        }

        public static void Fill(RectTransform r)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
        }

        public Hud(Camera camera)
        {
            head = camera.transform;
            var canvas = new GameObject("HUD").AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = camera;
            canvas.sortingOrder = 100;
            root = canvas.transform;
            var rt = (RectTransform)root;
            rt.sizeDelta = new Vector2(1600, 900);
            rt.localScale = Vector3.one * (2.2f / 1600f);
            canvas.gameObject.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 2;

            onTop = new Material(Shader.Find("UI/Default"));
            onTop.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);

            tint = Box(0, 0, 4000, 2600, Color.clear);

            Role = Label(-480, 340, 560, 100, 44, TextAnchor.UpperLeft);
            Timer = Label(0, 360, 400, 100, 72, TextAnchor.UpperCenter);
            Counts = Label(480, 340, 560, 100, 40, TextAnchor.UpperRight);
            feed = Label(0, 210, 1300, 200, 36, TextAnchor.UpperCenter);
            Center = Label(0, 40, 1300, 260, 60, TextAnchor.MiddleCenter);
            Prompt = Label(0, -170, 1200, 100, 42, TextAnchor.MiddleCenter);
            barBack = Box(0, -235, 520, 26, new Color(0, 0, 0, 0.7f));
            bar = Box(0, -235, 512, 18, new Color(0.4f, 0.95f, 0.45f));
            bar.rectTransform.pivot = new Vector2(0, 0.5f);
            bar.rectTransform.anchoredPosition = new Vector2(-256, -235);
            // Three ability buttons along the bottom of the view.
            for (int i = 0; i < 3; i++)
            {
                float x = (i - 1) * 290;
                var back = Box(x, -335, 270, 104, Color.clear);
                var cooling = Box(x - 135, -335, 270, 104, new Color(0, 0, 0, 0.6f));
                cooling.rectTransform.pivot = new Vector2(0, 0.5f);
                cooling.rectTransform.anchoredPosition = new Vector2(x - 135, -335);
                abilities[i] = (back, cooling, Label(x, -335, 260, 100, 34, TextAnchor.MiddleCenter));
            }
            Stone = Label(-480, -240, 500, 60, 30, TextAnchor.MiddleLeft);
            Controls = Label(0, -420, 1500, 50, 24, TextAnchor.MiddleCenter);
            Controls.color = new Color(1, 1, 1, 0.55f);
            SetProgress(0);
        }

        Image Box(float x, float y, float w, float h, Color color)
        {
            var i = new GameObject("Box").AddComponent<Image>();
            i.transform.SetParent(root, false);
            i.rectTransform.sizeDelta = new Vector2(w, h);
            i.rectTransform.anchoredPosition = new Vector2(x, y);
            i.color = color;
            i.material = onTop;
            i.raycastTarget = false;
            return i;
        }

        Text Label(float x, float y, float w, float h, int size, TextAnchor anchor)
        {
            var t = MakeText(root, size, anchor);
            t.rectTransform.sizeDelta = new Vector2(w, h);
            t.rectTransform.anchoredPosition = new Vector2(x, y);
            t.material = onTop;
            return t;
        }

        /** `cooling` is the share of the cooldown still left (0 = ready); an empty name hides the button. */
        public void Ability(int i, string key, string name, float cooling, int seconds)
        {
            var (back, shade, text) = abilities[i];
            var shown = name.Length > 0;
            back.enabled = shown;
            shade.enabled = shown && cooling > 0;
            back.color = cooling > 0 ? new Color(0.16f, 0.17f, 0.2f, 0.8f) : new Color(0.29f, 0.12f, 0.66f, 0.85f);
            shade.rectTransform.sizeDelta = new Vector2(270 * Mathf.Clamp01(cooling), 104);
            text.text = !shown ? "" : $"<size=26>[{key}]</size>\n{name}{(seconds > 0 ? $" {seconds}s" : "")}";
        }

        public void Push(string text, Color color)
        {
            lines.Add(($"<color=#{ColorUtility.ToHtmlStringRGB(color)}>{text}</color>", Time.time + 3.5f));
            if (lines.Count > 4) lines.RemoveAt(0);
        }

        public void Flash(Color color, float seconds)
        {
            flashColor = color;
            flashUntil = Time.time + seconds;
        }

        public void SetProgress(float k)
        {
            barBack.enabled = bar.enabled = k > 0;
            bar.rectTransform.sizeDelta = new Vector2(512 * Mathf.Clamp01(k), 18);
        }

        public void Update(bool headset, Color background)
        {
            tint.color = Time.time < flashUntil ? flashColor : background;
            lines.RemoveAll(l => l.Until < Time.time);
            feed.text = string.Join("\n", lines.ConvertAll(l => l.Text));

            // 1.7 m ahead. In a headset it follows softly (comfort); on a flat screen it is locked to the view.
            var target = head.position + head.rotation * new Vector3(0, 0, 1.7f);
            var k = headset ? 1 - Mathf.Exp(-Time.deltaTime * 9) : 1;
            if ((root.position - target).sqrMagnitude > 4) k = 1;
            root.position = Vector3.Lerp(root.position, target, k);
            root.rotation = Quaternion.Slerp(root.rotation, head.rotation, k);
        }
    }
}
