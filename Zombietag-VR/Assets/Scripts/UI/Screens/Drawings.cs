// The two pictures of the menus: a player in its skin (3D here, drawn flat in src/components/Character.tsx) and the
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

        /** The 3D character in the skin's costume, on a disc of the skin's colors. `outfit` is its emoji. */
        public static VisualElement Character(VisualElement parent, JToken skin, float size, string outfit = null, bool zombie = false)
        {
            var root = Box(parent).Size(size, size);
            var accent = Hex((string)skin["accent"]);
            var tint = Color.Lerp(Hex((string)skin["body"]), Color.black, 0.45f);
            if (zombie)
            {
                tint = Color.Lerp(tint, Hex("#6b8f3a"), 0.55f);
                accent = Color.Lerp(accent, Hex("#2d3b16"), 0.5f);
            }
            Box(root).Size(size, size).Round(size / 2).Fill(tint).Border(Mathf.Max(1.5f, size * 0.07f), accent).Place(0, 0);
            // A little larger than the disc, so hats stand out above it.
            var picture = Box(root).Size(size * 1.3f, size * 1.3f).Place(-size * 0.15f, -size * 0.34f);
            picture.style.backgroundImage = new StyleBackground(Portraits.Of(skin, outfit, zombie));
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
