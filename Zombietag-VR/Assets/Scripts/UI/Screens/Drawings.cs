// The two flat drawings of the menus: a player from its skin (src/components/Character.tsx) and the
// zombie head on the home screen (ZombieArt in src/screens/HomeScreen.tsx).
using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using ZombieTag.Services;
using static ZombieTag.UI.Kit;

namespace ZombieTag.UI
{
    public static class Drawings
    {
        /** The player of a profile: its skin, wearing its outfit. */
        public static VisualElement Player(VisualElement parent, JObject profile, float size)
        {
            var worn = (string)profile["equippedOutfit"];
            var outfit = Settings.Data.Outfits["outfits"].FirstOrDefault(o => (string)o["id"] == worn);
            return Character(parent, ProfileStore.Shop.FindSkin(profile, (string)profile["selectedSkinId"]), size, (string)outfit?["emoji"]);
        }

        public static VisualElement Character(VisualElement parent, JToken skin, float size, string outfit = null, bool zombie = false)
        {
            var root = Box(parent).Size(size, size);
            var accent = Hex((string)skin["accent"]);
            var tint = Hex((string)skin["body"]);
            if (zombie)
            {
                tint = Color.Lerp(tint, Hex("#6b8f3a"), 0.55f);
                accent = Color.Lerp(accent, Hex("#2d3b16"), 0.5f);
            }
            var pattern = (string)skin["pattern"];
            var eyes = (string)skin["eyes"];
            var accessory = EmojiIcon((string)skin["accessory"]);
            var edge = Mathf.Max(1.5f, size * 0.07f);

            var body = Box(root).Size(size, size).Round(size / 2).Fill(tint).Border(edge, accent).Place(0, 0);
            body.style.overflow = Overflow.Hidden;

            // Positions below are measured on the whole circle; absolute children start inside the border.
            VisualElement Mark(VisualElement on, float left, float top, float width, float height, Color color, float inset)
            {
                var mark = Box(on).Size(width, height).Fill(color);
                return mark.Place(left - inset, top - inset);
            }

            if (pattern == "stripes")
            {
                Mark(body, 0, size * 0.62f, size, size * 0.1f, accent, 0);
                Mark(body, 0, size * 0.8f, size, size * 0.1f, accent, 0);
            }
            else if (pattern == "spots")
            {
                Mark(body, size * 0.18f, size * 0.62f, size * 0.16f, size * 0.16f, accent, 0).Round(size);
                Mark(body, size * 0.58f, size * 0.7f, size * 0.12f, size * 0.12f, accent, 0).Round(size);
                Mark(body, size * 0.66f, size * 0.12f, size * 0.1f, size * 0.1f, accent, 0).Round(size);
            }
            else if (pattern == "split") Mark(body, size * 0.46f, 0, size * 0.54f, size, accent, 0).style.opacity = 0.55f;
            else if (pattern == "ring")
            {
                var ring = Box(body).Size(size * 0.8f, size * 0.8f).Round(size).Border(size * 0.05f, accent).Place(size * 0.1f - edge, size * 0.1f - edge);
                ring.style.opacity = 0.7f;
            }

            if (zombie)
            {
                var stitched = Hex("#3a1010");
                var mouth = Mark(body, size * 0.28f, size * 0.62f, size * 0.44f, size * 0.06f, stitched, edge);
                for (var i = 0; i < 4; i++)
                    Mark(mouth, i * size * 0.44f / 4 + size * 0.03f, -size * 0.04f, size * 0.03f, size * 0.14f, stitched, 0);
            }

            var eye = size * 0.2f;
            void Eye(float left, float top, float width, float height, float pupil, bool brow)
            {
                var white = Box(root).Size(width, height).Round(eye).Fill(zombie ? Hex("#d4ff3a") : Color.white).Center().Place(left, top);
                Box(white).Size(pupil, pupil).Round(pupil).Fill(Hex(zombie ? "#ff2a2a" : "#111111"));
                if (!brow) return;
                var line = Box(white).Size(eye * 1.1f, size * 0.05f).Fill(accent).Place(null, -size * 0.04f);
                var turned = (left < size / 2) != Kit.Rtl;
                line.style.rotate = new Rotate(new Angle(turned ? 20 : -20));
            }

            if (eyes == "cyclops") Eye(size / 2 - eye * 0.7f, size * 0.26f, eye * 1.4f, eye * 1.4f, eye * 0.6f, false);
            else
                foreach (var left in new[] { size * 0.2f, size * 0.6f })
                    Eye(left, size * 0.3f, eye, eyes == "sleepy" ? eye * 0.55f : eye, eye * 0.45f, eyes == "angry");

            if (accessory != null) Icon(root, accessory, size * 0.42f, Hex("#ffd23f")).Place(size * 0.55f, -size * 0.22f);
            var worn = EmojiIcon(outfit);
            if (worn != null) Icon(root, worn, size * 0.5f, Hex("#ffd23f")).Place(size * 0.22f, -size * 0.42f);
            return root;
        }

        public static VisualElement Zombie(VisualElement parent)
        {
            var box = Box(parent).Size(120, 130);

            void Arm(float left, float top, float angle)
            {
                var arm = Box(box).Size(54, 20).Round(10).Fill(ToxicDark).Border(2.5f, Ink).Place(left, top);
                arm.style.rotate = new Rotate(new Angle(Kit.Rtl ? -angle : angle));
            }

            Arm(0, 58, -10);
            Arm(6, 86, 7);
            Box(box).Size(100, 116).Fill(Toxic).Border(3, Ink).Corners(50, 50, 42, 42).Place(null, 10, 0);
            var brow = Box(box).Size(30, 3).Fill(Ink).Place(null, 28, 34);
            brow.style.rotate = new Rotate(new Angle(Kit.Rtl ? 14 : -14));

            void Eye(float right, float top, float size, float pupil)
            {
                var white = Box(box).Size(size, size).Round(20).Fill(Color.white).Border(2.5f, Ink).Center().Place(null, top, right);
                Box(white).Size(pupil, pupil).Round(6).Fill(Ink);
            }

            Eye(50, 40, 28, 10);
            Eye(20, 48, 19, 6);
            var mouth = Row(box).Size(50, 15).Round(8).Fill(Ink).Place(null, 88, 24);
            mouth.style.justifyContent = Justify.SpaceAround;
            mouth.style.alignItems = Align.FlexStart;
            for (var i = 0; i < 3; i++) Box(mouth).Size(7, 6).Fill(Color.white);
            return box;
        }
    }
}
