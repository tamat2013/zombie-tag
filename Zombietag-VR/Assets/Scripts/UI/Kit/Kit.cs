// Building blocks of the menus, with the look of the regular game: colors and icons from ui.json (src/theme.ts), the
// same fonts, translated texts, and right-to-left mirroring the way src/i18n/direction.ts does it (left and right
// margins, paddings, positions, borders and corners swap, rows run the other way, text starts on the right).
using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using ZombieTag.Services;

namespace ZombieTag.UI
{
    /** What pressing an element does. Found by the menu pointer through element.userData. */
    public sealed class Press
    {
        public Action Run;
        public float Click = 0.6f;
    }

    public static class Kit
    {
        public static bool Rtl { get; private set; }

        static JObject ui;
        static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();

        /** Call before building a page: reads the theme and the direction of the chosen language. */
        public static void Refresh()
        {
            ui = Settings.Data.Ui;
            Rtl = false;
            foreach (var l in Settings.Data.Languages["languages"])
                if ((string)l["code"] == Settings.Language) Rtl = (bool)l["rtl"];
        }

        public static string T(string text) => Settings.Translate(text);

        public static string Number(int n) => n.ToString("N0", CultureInfo.InvariantCulture);

        // ---- colors ----

        public static Color Theme(string name) => Hex((string)ui["colors"][name]);

        /** A tile in the drawing of a map; a saw (10) is grey on its rail, as in src/components/MapPreview.tsx. */
        public static Color TileColor(int code) => code == 10 ? Hex("#888888") : Hex((string)ui["tileColors"][code.ToString()]);

        public static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;

        public static Color Black(float alpha) => new Color(0, 0, 0, alpha);
        public static Color White(float alpha) => new Color(1, 1, 1, alpha);

        public static Color Bg => Theme("bg");
        public static Color BgAlt => Theme("bgAlt");
        public static Color Panel => Theme("panel");
        public static Color PanelLight => Theme("panelLight");
        public static Color Line => Theme("border");
        public static Color Ink => Theme("ink");
        public static Color Main => Theme("text");
        public static Color Dim => Theme("textDim");
        public static Color Muted => Theme("textMuted");
        public static Color Toxic => Theme("toxic");
        public static Color ToxicDark => Theme("toxicDark");
        public static Color Blood => Theme("blood");
        public static Color Gold => Theme("gold");
        public static Color Blue => Theme("blue");
        public static Color Purple => Theme("purple");

        public static float Radius(string size) => (float)ui["radius"][size];

        // ---- elements ----

        public static VisualElement Box(VisualElement parent, string name = null)
        {
            var e = new VisualElement { name = name };
            e.style.flexShrink = 0;
            parent?.Add(e);
            return e;
        }

        public static VisualElement Row(VisualElement parent, Align items = Align.Stretch)
        {
            var e = Box(parent);
            e.style.flexDirection = Rtl ? FlexDirection.RowReverse : FlexDirection.Row;
            e.style.alignItems = items;
            return e;
        }

        /** `flex: n` of React Native: take n shares of the free space, whatever the content. */
        public static T Flex<T>(this T e, float n = 1) where T : VisualElement
        {
            e.style.flexGrow = n;
            e.style.flexShrink = 1;
            e.style.flexBasis = 0;
            e.style.minWidth = 0;
            e.style.minHeight = e.style.minHeight.keyword == StyleKeyword.Null ? 0 : e.style.minHeight;
            return e;
        }

        public static T Size<T>(this T e, float width, float height) where T : VisualElement
        {
            if (width >= 0) e.style.width = width;
            if (height >= 0) e.style.height = height;
            return e;
        }

        public static T Center<T>(this T e) where T : VisualElement
        {
            e.style.alignItems = Align.Center;
            e.style.justifyContent = Justify.Center;
            return e;
        }

        public static T Fill<T>(this T e, Color color) where T : VisualElement
        {
            e.style.backgroundColor = color;
            return e;
        }

        public static T Round<T>(this T e, float r) where T : VisualElement
        {
            e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = r;
            return e;
        }

        /** Corner radii as written for left-to-right; mirrored for right-to-left. */
        public static T Corners<T>(this T e, float topLeft, float topRight, float bottomRight, float bottomLeft) where T : VisualElement
        {
            e.style.borderTopLeftRadius = Rtl ? topRight : topLeft;
            e.style.borderTopRightRadius = Rtl ? topLeft : topRight;
            e.style.borderBottomRightRadius = Rtl ? bottomLeft : bottomRight;
            e.style.borderBottomLeftRadius = Rtl ? bottomRight : bottomLeft;
            return e;
        }

        public static T Border<T>(this T e, float width, Color color) where T : VisualElement
        {
            e.style.borderTopWidth = e.style.borderBottomWidth = e.style.borderLeftWidth = e.style.borderRightWidth = width;
            e.style.borderTopColor = e.style.borderBottomColor = e.style.borderLeftColor = e.style.borderRightColor = color;
            return e;
        }

        public static T BorderBottom<T>(this T e, float width, Color color) where T : VisualElement
        {
            e.style.borderBottomWidth = width;
            e.style.borderBottomColor = color;
            return e;
        }

        public static T Pad<T>(this T e, float all) where T : VisualElement => e.Pad(all, all);

        public static T Pad<T>(this T e, float horizontal, float vertical) where T : VisualElement
        {
            e.style.paddingLeft = e.style.paddingRight = horizontal;
            e.style.paddingTop = e.style.paddingBottom = vertical;
            return e;
        }

        public static T Top<T>(this T e, float margin) where T : VisualElement
        {
            e.style.marginTop = margin;
            return e;
        }

        public static T Bottom<T>(this T e, float margin) where T : VisualElement
        {
            e.style.marginBottom = margin;
            return e;
        }

        /** Absolute position as written for left-to-right (null = not set); left and right swap for right-to-left. */
        public static T Place<T>(this T e, float? left = null, float? top = null, float? right = null, float? bottom = null) where T : VisualElement
        {
            e.style.position = Position.Absolute;
            var l = Rtl ? right : left;
            var r = Rtl ? left : right;
            if (l.HasValue) e.style.left = l.Value;
            if (r.HasValue) e.style.right = r.Value;
            if (top.HasValue) e.style.top = top.Value;
            if (bottom.HasValue) e.style.bottom = bottom.Value;
            return e;
        }

        /** `gap` of React Native: call after the children are added. */
        public static T Gap<T>(this T e, float gap) where T : VisualElement
        {
            var direction = e.style.flexDirection.keyword == StyleKeyword.Null ? FlexDirection.Column : e.style.flexDirection.value;
            var first = true;
            foreach (var child in e.Children())
            {
                if (child.style.position.keyword != StyleKeyword.Null && child.style.position.value == Position.Absolute) continue;
                if (!first)
                {
                    if (direction == FlexDirection.Row) child.style.marginLeft = gap;
                    else if (direction == FlexDirection.RowReverse) child.style.marginRight = gap;
                    else child.style.marginTop = gap;
                }
                first = false;
            }
            return e;
        }

        // ---- text and icons ----

        public static Font Face(string file)
        {
            if (!fonts.TryGetValue(file, out var f)) fonts[file] = f = Resources.Load<Font>("Menu/Fonts/" + file);
            return f;
        }

        static string Weight(int weight) => weight >= 900 ? "Rubik_900Black" : weight >= 800 ? "Rubik_800ExtraBold"
            : weight >= 700 ? "Rubik_700Bold" : weight >= 500 ? "Rubik_500Medium" : "Rubik_400Regular";

        /** A text that is already in the player's language (names, numbers). */
        public static Label Raw(VisualElement parent, string text, float size, int weight = 400, Color? color = null, bool center = false, bool wrap = true)
        {
            var label = new Label(text);
            var s = label.style;
            s.flexShrink = 0;
            s.marginLeft = s.marginRight = s.marginTop = s.marginBottom = 0;
            s.paddingLeft = s.paddingRight = s.paddingTop = s.paddingBottom = 0;
            s.fontSize = size;
            s.color = color ?? Main;
            s.unityFontDefinition = FontDefinition.FromFont(Face(Weight(weight)));
            s.unityFontStyleAndWeight = FontStyle.Normal;
            s.unityTextGenerator = TextGeneratorType.Advanced;
            label.languageDirection = Rtl ? LanguageDirection.RTL : LanguageDirection.LTR;
            s.unityTextAlign = center ? TextAnchor.MiddleCenter : Rtl ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            s.whiteSpace = wrap ? WhiteSpace.Normal : WhiteSpace.NoWrap;
            if (!wrap)
            {
                s.overflow = Overflow.Hidden;
                s.textOverflow = TextOverflow.Ellipsis;
            }
            parent?.Add(label);
            return label;
        }

        /** An English text of the regular game, shown in the chosen language. */
        public static Label Text(VisualElement parent, string english, float size, int weight = 400, Color? color = null, bool center = false, bool wrap = true) =>
            Raw(parent, T(english), size, weight, color, center, wrap);

        /** A MaterialCommunityIcons line icon; `directional` ones point the other way in right-to-left languages. */
        public static Label Icon(VisualElement parent, string name, float size, Color color, bool directional = false)
        {
            var code = (int?)ui["icons"][name];
            var label = new Label(code.HasValue ? char.ConvertFromUtf32(code.Value) : "?");
            var s = label.style;
            s.flexShrink = 0;
            s.marginLeft = s.marginRight = s.marginTop = s.marginBottom = 0;
            s.paddingLeft = s.paddingRight = s.paddingTop = s.paddingBottom = 0;
            s.fontSize = size;
            s.color = color;
            s.width = size;
            s.height = size;
            s.unityFontDefinition = FontDefinition.FromFont(Face("MaterialCommunityIcons"));
            s.unityTextAlign = TextAnchor.MiddleCenter;
            s.whiteSpace = WhiteSpace.NoWrap;
            if (directional && Rtl) s.scale = new Scale(new Vector3(-1, 1, 1));
            parent?.Add(label);
            return label;
        }

        /** The icon standing for an emoji the regular game stores (skin accessories, outfits). */
        // The table lists emoji without the "show as emoji" mark, as in src/components/Glyph.tsx.
        public static string EmojiIcon(string emoji) => string.IsNullOrEmpty(emoji) ? null : (string)ui["emojiIcons"][emoji.Replace("\uFE0F", "")];

        // ---- pressing ----

        /** Makes an element pressable by the pointer and the stick. `key` is its English name, used to find it again. */
        public static T Button<T>(this T e, string key, Action run, float click = 0.6f) where T : VisualElement
        {
            e.name = key;
            e.userData = new Press { Run = run, Click = click };
            return e;
        }

        /** Something the VR version does not have yet: shown, but faded and not pressable. */
        public static T NotYet<T>(this T e) where T : VisualElement
        {
            e.style.opacity = 0.45f;
            return e;
        }

        // ---- shared components of src/components/ui.tsx ----

        public static VisualElement Card(VisualElement parent)
        {
            return Box(parent).Fill(Panel).Round(Radius("md")).Pad(14).Border(2, White(0.1f)).BorderBottom(5, Black(0.35f));
        }

        public static VisualElement Chip(VisualElement parent, string key, string text, bool active, Action run)
        {
            var chip = Box(parent).Fill(active ? Toxic : Panel).Round(18).Pad(14, 8).Border(2, White(0.1f)).Button(key, run);
            Raw(chip, text, 13, 800, active ? Ink : Main, true, false).style.overflow = Overflow.Visible;
            return chip;
        }

        public static VisualElement Coin(VisualElement parent, float size = 14) =>
            Box(parent).Size(size, size).Round(size / 2).Fill(Theme("coin")).Border(2, Hex("#b8860b"));

        public static VisualElement ProgressBar(VisualElement parent, double value, float height)
        {
            var track = Box(parent).Size(-1, height).Round(height / 2).Fill(Black(0.35f));
            track.style.overflow = Overflow.Hidden;
            track.style.alignItems = Rtl ? Align.FlexEnd : Align.FlexStart;
            var bar = Box(track).Size(-1, height).Round(height / 2).Fill(Toxic);
            bar.style.width = Length.Percent((float)Math.Min(1, Math.Max(0, value)) * 100);
            return track;
        }

        public static VisualElement Divider(VisualElement parent) => Box(parent).Size(-1, 1).Fill(Line).Top(10).Bottom(10);

        /** The slanted warning stripe on top of the main card. */
        public static VisualElement HazardStripe(VisualElement parent, float height)
        {
            var stripe = Box(parent).Size(-1, height).Fill(Ink).BorderBottom(2, Ink);
            var color = Gold;
            stripe.style.overflow = Overflow.Hidden;
            stripe.generateVisualContent += context =>
            {
                var width = stripe.contentRect.width;
                var h = stripe.contentRect.height;
                var p = context.painter2D;
                p.fillColor = color;
                for (var x = -h; x < width + h; x += h * 2.8f)
                {
                    p.BeginPath();
                    p.MoveTo(new Vector2(x + h, 0));
                    p.LineTo(new Vector2(x + h * 2.4f, 0));
                    p.LineTo(new Vector2(x + h * 1.4f, h));
                    p.LineTo(new Vector2(x, h));
                    p.ClosePath();
                    p.Fill();
                }
            };
            return stripe;
        }
    }
}
