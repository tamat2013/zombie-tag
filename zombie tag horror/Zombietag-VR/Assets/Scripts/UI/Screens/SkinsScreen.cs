// "My skins" of the regular game (src/screens/SkinSelectScreen.tsx). VR adds one button: the editor of the 3D character.
using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using ZombieTag.Services;
using static ZombieTag.UI.Kit;
using static ZombieTag.UI.Widgets;

namespace ZombieTag.UI
{
    public sealed class SkinsScreen
    {
        readonly IMenu menu;
        int page;

        /** The mode being started, or null when this is the "My skins" page itself. */
        readonly string flow;

        public SkinsScreen(IMenu menu, string flow = null)
        {
            this.menu = menu;
            this.flow = flow;
        }

        static JObject Me => ProfileStore.Current;

        static bool IsCustom(JToken skin) => Me["customSkins"].Any(s => (string)s["id"] == (string)skin["id"]);

        static Color RarityColor(JToken skin) =>
            IsCustom(skin) ? Purple : Hex((string)Settings.Data.Skins["rarityColors"][(string)skin["rarity"] ?? "common"]);

        static Label Name(VisualElement parent, JToken skin, float size, int weight, bool center = false) =>
            // A designed skin carries the player's own words; the built-in ones are translated.
            IsCustom(skin) ? Raw(parent, (string)skin["name"], size, weight, Main, center, false)
                : Text(parent, (string)skin["name"], size, weight, Main, center, false);

        void Change(Action<JObject> change)
        {
            var next = (JObject)Me.DeepClone();
            change(next);
            ProfileStore.Save(next);
            menu.Redraw();
        }

        public void Build(VisualElement content, Action back)
        {
            Shell.Header(content, flow == null ? "My skins" : flow == "tournament" ? "Choose skin · Tournament" : "Choose skin · Classic", back);
            var row = Row(content);
            row.Flex();
            Preview(row);
            var right = Box(row);
            right.Flex();
            Grid(right);
            row.Gap(28);
        }

        void Preview(VisualElement parent)
        {
            var left = Box(parent).Size(360, -1);
            var skin = ProfileStore.Shop.FindSkin(Me, (string)Me["selectedSkinId"]);
            var card = Row(left, Align.Center).Fill(Panel).Round(Radius("md")).Pad(16).Border(2, White(0.1f)).BorderBottom(5, Black(0.35f));
            Drawings.Player(card, Me, 110);
            var words = Box(card);
            words.Flex();
            Name(words, skin, 22, 900);
            var rarity = IsCustom(skin) ? "Custom design" : (string)skin["rarity"];
            rarity = char.ToUpperInvariant(rarity[0]) + rarity.Substring(1);
            Raw(words, T(rarity).ToUpperInvariant(), 12, 900, RarityColor(skin)).Bottom(4);
            var power = (string)skin["power"];
            if (power == null) Text(words, "No special power", 14, 400, Dim);
            else
            {
                var info = Settings.Data.Skins["powers"][power];
                Raw(words, $"{T((string)info["name"])}: {T((string)info["description"])}", 14, 400, Dim);
            }
            var zombie = Row(words, Align.Center).Top(6);
            Drawings.Character(zombie, skin, 44, null, true);
            var says = Text(zombie, "This is how you look as a zombie", 14, 400, Dim);
            says.style.flexShrink = 1;
            says.style.flexGrow = 1;
            zombie.Gap(0);
            says.style.marginLeft = says.style.marginRight = 8;
            card.Gap(16);

            // VR only: the 3D body, face, hair and clothes seen in a match.
            PushButton(left, "My character", "My character", Look.Dark, menu.EditCharacter, false, f => Icon(f, "account-outline", 20, Main));
            left.Gap(10);
            if (flow == null) return;
            Box(left).Flex();
            PushButton(left, "Continue to map select", "Continue to map select", Look.Primary, menu.ChooseMap, false, null,
                f => Icon(f, "map-outline", 18, Ink));
        }

        void Grid(VisualElement right)
        {
            var owned = Me["customSkins"].ToList();
            owned.AddRange(Settings.Data.Skins["skins"].Where(s => ShopLogicHas((string)s["id"])));
            var locked = Settings.Data.Skins["skins"].Count(s => !ShopLogicHas((string)s["id"]));

            Text(right, $"Skins ({owned.Count})", 17, 900).Top(18).Bottom(8);
            var count = owned.Count + 1 + (locked > 0 ? 1 : 0);
            Paged(right, count, 4, 3, 162, 12, page, p =>
            {
                page = p;
                menu.Redraw();
            }, (cell, i) =>
            {
                if (i < owned.Count) Tile(cell, owned[i]);
                else if (i == owned.Count) Dashed(cell, "Design skin", "plus", 32, "Design skin", null);
                else Dashed(cell, "locked", "lock", 30, $"{locked} in shop", () => menu.OpenShop("skins"));
            }, Outfits);
        }

        static bool ShopLogicHas(string id) => Logic.ShopLogic.Has(Me, "ownedSkins", id);

        void Tile(VisualElement cell, JToken skin)
        {
            var id = (string)skin["id"];
            var on = (string)Me["selectedSkinId"] == id;
            var tile = Box(cell).Fill(Panel).Round(Radius("md")).Border(on ? 3 : 1, on ? Toxic : Line).Pad(4).Center()
                .Button("item/" + id, () => Change(p => p["selectedSkinId"] = id));
            tile.style.flexGrow = 1;
            Drawings.Character(tile, skin, 54);
            Name(tile, skin, 12, 800, true).style.alignSelf = Align.Stretch;
            Box(tile).Size(8, 8).Round(4).Fill(RarityColor(skin)).Place(7, 7);
            tile.Gap(6);
        }

        /** A dashed tile; without `run` it stands for something the VR version does not have yet. */
        void Dashed(VisualElement cell, string name, string icon, float size, string title, Action run)
        {
            var tile = Box(cell).Fill(Panel).Round(Radius("md")).Pad(4).Center().Button(name, run, run == null ? 0 : 0.6f);
            tile.style.flexGrow = 1;
            Widgets.Dashed(tile, Line, Radius("md"));
            Icon(tile, icon, size, run == null && icon == "plus" ? Dim : icon == "lock" ? Muted : Dim);
            Text(tile, title, 12, 800, Main, true, false).style.alignSelf = Align.Stretch;
            tile.Gap(6);
            if (run == null) tile.style.opacity = 0.45f;
        }

        void Outfits(VisualElement parent)
        {
            Text(parent, "Outfit", 17, 900).Top(18).Bottom(8);
            var row = WrapGrid(parent, 8);
            var worn = (string)Me["equippedOutfit"];

            void Chip(string name, Action<VisualElement> art, string label, bool on, Action run)
            {
                var chip = Box(row).Size(78, -1).Pad(2, 8).Fill(on ? new Color(198 / 255f, 1, 61 / 255f, 0.16f) : Panel)
                    .Round(Radius("md")).Border(2, on ? Toxic : Line).Button(name, run);
                chip.style.alignItems = Align.Center;
                chip.style.marginLeft = chip.style.marginRight = chip.style.marginTop = chip.style.marginBottom = 4;
                art(chip);
                Text(chip, label, 11, 700, Main, true, false).style.alignSelf = Align.Stretch;
                chip.Gap(4);
            }

            Chip("outfit/none", c => Icon(c, "cancel", 26, Gold), "None", string.IsNullOrEmpty(worn),
                () => Change(p => p["equippedOutfit"] = JValue.CreateNull()));
            foreach (var o in Settings.Data.Outfits["outfits"].Where(o => Logic.ShopLogic.Has(Me, "ownedOutfits", (string)o["id"])))
            {
                var id = (string)o["id"];
                var emoji = (string)o["emoji"];
                Chip("outfit/" + id, c => Glyph(c, emoji, 26, Gold), (string)o["name"], worn == id, () => Change(p => p["equippedOutfit"] = id));
            }
            Chip("outfit/more", c => Icon(c, "cart-outline", 26, Gold), "More in shop", false, () => menu.OpenShop("outfits"));
        }
    }
}
