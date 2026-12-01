// The desktop shop of the regular game (src/screens/ShopScreen.tsx). Prices and rules are ShopLogic's.
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using ZombieTag.Logic;
using ZombieTag.Services;
using static ZombieTag.UI.Kit;
using static ZombieTag.UI.Widgets;

namespace ZombieTag.UI
{
    public sealed class ShopScreen
    {
        static readonly string[] TabIds = { "skins", "outfits", "abilities", "upgrades", "filters", "lenses", "coins" };
        static readonly string[] TabTitles = { "Skins", "Outfits", "Abilities", "Upgrades", "Zombie filters", "Flashlight", "Medal shop" };
        static readonly string[] TabIcons = { "tshirt-crew-outline", "hat-fedora", "flash-outline", "arrow-up-bold-circle-outline", "virus-outline", "flashlight", "medal-outline" };
        static readonly string[] ShowIds = { "all", "coins", "medals", "owned" };
        static readonly string[] ShowTitles = { "All", "Coins", "Medals", "Owned" };

        static readonly Dictionary<string, string> UpgradeIcons = new Dictionary<string, string>
        {
            { "speed", "run-fast" }, { "cooldown", "lightning-bolt" }, { "vision", "flashlight" }, { "taskSpeed", "toolbox-outline" },
            { "stealth", "shoe-print" }, { "firstAid", "medical-bag" }, { "reach", "hand-back-right-outline" }, { "rotLegs", "walk" },
            { "deadEyes", "eye-outline" }, { "keenEars", "ear-hearing" }, { "bloodPump", "heart-pulse" },
        };

        readonly IMenu menu;
        string tab, show = "all";
        float offset;

        public ShopScreen(IMenu menu, string tab = "skins")
        {
            this.menu = menu;
            this.tab = tab;
        }

        public string Tab => tab;
        public static string TabKey(string id) => "shop/" + id;

        static JObject Me => ProfileStore.Current;
        static ShopLogic Logic => ProfileStore.Shop;
        static Core.GameData Data => Settings.Data;
        static int Level => Progression.Level(Data.Rewards, (int)Me["xp"]).Level;

        static bool Owns(string list, string id) => ShopLogic.Has(Me, list, id);

        public void Build(VisualElement content, Action back)
        {
            content.Pad(0);
            var scroll = new Scroller(content, offset, o => offset = o);
            var page = scroll.Content.Pad(28);
            page.style.paddingBottom = 40;
            Shell.Header(page, "Shop", back);

            var row = Row(page);
            row.style.flexGrow = 1;
            Rail(row);
            var body = Box(row).Top(12);
            body.Flex();
            switch (tab)
            {
                case "outfits": Outfits(body); break;
                case "abilities": Abilities(body); break;
                case "upgrades": Upgrades(body); break;
                case "filters": Filters(body); break;
                case "lenses": LensShop(body); break; // VR only
                case "coins": Medals(body); break;
                default: Skins(body); break;
            }
            row.Gap(24);
        }

        void Rail(VisualElement parent)
        {
            var rail = Box(parent).Size(220, -1).Fill(Panel).Round(Radius("lg")).Pad(10);
            var items = Box(rail);
            for (var i = 0; i < TabIds.Length; i++)
            {
                var id = TabIds[i];
                var on = id == tab;
                var item = Row(items, Align.Center).Size(-1, 48).Pad(14, 0).Round(Radius("md")).Button(TabKey(id), () =>
                {
                    tab = id;
                    show = "all"; // each tab of the regular shop starts unfiltered
                    offset = 0;
                    menu.Redraw();
                });
                if (on) item.Fill(Toxic);
                Icon(item, TabIcons[i], 22, on ? Ink : Dim);
                Text(item, TabTitles[i], 15, 800, on ? Ink : Dim, false, false);
                item.Gap(12);
            }
            items.Gap(6);
            Box(rail).Flex();

            var locker = Box(rail).Fill(BgAlt).Round(Radius("md")).Pad(12).Border(2, White(0.1f));
            locker.style.alignItems = Align.Center;
            var art = Box(locker).Size(124, 124).Round(62).Fill(Panel).Center();
            Drawings.Player(art, Me, 96);
            var level = Progression.Level(Data.Rewards, (int)Me["xp"]);
            Text(locker, $"Level {level.Level}", 16, 900);
            var bar = ProgressBar(locker, level.Progress, 10);
            bar.style.alignSelf = Align.Stretch;
            var chips = Row(locker, Align.Center);
            var coins = Row(chips, Align.Center).Fill(Panel).Round(14).Pad(10, 4);
            Coin(coins);
            Raw(coins, Number((int)Me["coins"]), 14, 900, Theme("coin"), false, false);
            coins.Gap(5);
            var medals = Row(chips, Align.Center).Fill(Panel).Round(14).Pad(10, 4);
            Icon(medals, "medal", 16, Theme("medal"));
            Raw(medals, Number((int)Me["medals"]), 14, 900, Theme("medal"), false, false);
            medals.Gap(5);
            chips.Gap(8);
            locker.Gap(8);
        }

        // ---- buying ----

        void Apply(ShopResult result, string success, string emoji = null)
        {
            if (result.Ok)
            {
                ProfileStore.Save(result.Profile);
                menu.Toast(success, true, emoji);
            }
            else menu.Toast(result.Error, false);
            menu.Redraw();
        }

        void Change(Action<JObject> change)
        {
            var next = (JObject)Me.DeepClone();
            change(next);
            ProfileStore.Save(next);
            menu.Redraw();
        }

        void PriceButton(VisualElement parent, string name, int price, bool medals, int needLevel, Action buy)
        {
            if (needLevel > 0 && Level < needLevel)
            {
                PushButton(parent, name, $"Level {needLevel}", Look.Dark, null, true, f => Icon(f, "lock-outline", 14, Dim));
                return;
            }
            var enough = (int)Me[medals ? "medals" : "coins"] >= price;
            PushButton(parent, name, Number(price), Look.Gold, enough ? buy : null, true, f =>
            {
                if (medals) Icon(f, "medal", 15, Ink);
                else Coin(f, 13);
            });
        }

        // ---- the two kinds of entries ----

        /** A show tile: the item on a coloured stage, its name and one button. */
        static VisualElement Tile(VisualElement cell, Color accent, string tag, bool selected, Action<VisualElement> art, string title,
            string sub, Action<VisualElement> action)
        {
            var tile = Box(cell).Fill(Panel).Round(Radius("lg")).Border(2, selected ? Toxic : White(0.08f)).BorderBottom(5, selected ? Toxic : White(0.08f));
            tile.style.overflow = Overflow.Hidden;
            tile.style.flexGrow = 1;
            var stage = Box(tile).Size(-1, 104).Fill(Alpha(accent, 0x33)).Center();
            stage.style.overflow = Overflow.Hidden;
            var glow = Box(stage).Size(120, 120).Round(60).Fill(Alpha(accent, 0x40));
            glow.style.position = Position.Absolute;
            art(stage);
            if (tag != null)
            {
                var ribbon = Box(tile).Fill(accent).Pad(9, 2).Corners(0, 8, 8, 0).Place(0, 8);
                var label = Raw(ribbon, T(tag).ToUpperInvariant(), 10, 900, Ink, false, false);
                label.style.letterSpacing = 0.5f;
                label.style.overflow = Overflow.Visible;
            }
            if (selected)
            {
                var tick = Box(tile).Size(22, 22).Round(11).Fill(Toxic).Center().Place(null, 8, 8);
                Icon(tick, "check-bold", 14, Ink);
            }
            var body = Box(tile).Pad(10);
            body.style.alignItems = Align.Center;
            body.style.flexGrow = 1;
            var name = Text(body, title, 14, 800, Main, true, false);
            name.style.alignSelf = Align.Stretch;
            var line = sub == null ? Raw(body, "", 11, 400, Dim, true) : Text(body, sub, 11, 400, Dim, true);
            line.style.alignSelf = Align.Stretch;
            line.style.minHeight = 28;
            action(body);
            body.Gap(5);
            return tile;
        }

        /** A slot: plate with an icon, name and description, then a line of facts and one button. */
        static VisualElement Slot(VisualElement cell, Color accent, Action<VisualElement> plate, string title, string description,
            bool selected, Action<VisualElement> meta, Action<VisualElement> action)
        {
            var slot = Box(cell).Fill(Panel).Round(Radius("lg")).Pad(12).Border(2, selected ? Toxic : White(0.08f)).BorderBottom(5, selected ? Toxic : White(0.08f));
            slot.style.flexGrow = 1;
            var head = Row(slot, Align.Center);
            var box = Box(head).Size(52, 52).Round(14).Fill(accent).Center();
            box.style.overflow = Overflow.Hidden;
            plate(box);
            var words = Box(head);
            words.Flex();
            Text(words, title, 15, 900);
            Text(words, description, 12, 400, Dim).Top(2);
            head.Gap(12);
            Box(slot).Flex();
            var foot = Row(slot, Align.Center);
            var facts = Box(foot);
            facts.Flex();
            meta?.Invoke(facts);
            action(foot);
            foot.Gap(8);
            slot.Gap(10);
            return slot;
        }

        static Color Alpha(Color color, int alpha) => new Color(color.r, color.g, color.b, alpha / 255f);

        static VisualElement Group(VisualElement parent, string title, Color color, string count = null)
        {
            var group = Box(parent);
            SectionTitle(group, title, color, count);
            return group;
        }

        static VisualElement Tiles(VisualElement group) => WrapGrid(group, 10).Top(3);
        static VisualElement TileCell(VisualElement grid) => Cell(grid, 168, 168, 10);
        static VisualElement Slots(VisualElement group) => WrapGrid(group, 10).Top(3);

        static VisualElement SlotCell(VisualElement grid)
        {
            var cell = Cell(grid, 0, 280, 10);
            cell.style.flexBasis = Length.Percent(47);
            return cell;
        }

        // ---- skins ----

        static string RarityName(string rarity) => char.ToUpperInvariant(rarity[0]) + rarity.Substring(1);

        static Color RarityColor(string rarity) => Hex((string)Data.Skins["rarityColors"][rarity]);

        static int MedalPrice(JToken item) => (int?)item["medalPrice"] ?? 0;

        static string Power(JToken skin)
        {
            var power = (string)skin["power"];
            return power == null ? null : (string)Data.Skins["powers"][power]["description"];
        }

        void SkinAction(VisualElement parent, JToken s)
        {
            var id = (string)s["id"];
            var name = "item/" + id;
            void Bought(ShopResult r) => Apply(r, $"The {(string)s["name"]} skin is yours!");
            if (Owns("ownedSkins", id))
            {
                var selected = (string)Me["selectedSkinId"] == id;
                PushButton(parent, name, selected ? "Selected" : "Select", selected ? Look.Dark : Look.Primary,
                    selected ? null : () => Change(p => p["selectedSkinId"] = id), true);
            }
            else if ((string)s["rarity"] == "exclusive")
                PushButton(parent, name, "Tournament prize", Look.Dark, null, true, f => Icon(f, "trophy-outline", 14, Gold));
            else if (MedalPrice(s) > 0) PriceButton(parent, name, MedalPrice(s), true, 0, () => Bought(Logic.BuySkinWithMedals(Me, id)));
            else PriceButton(parent, name, (int)s["price"], false, 0, () => Bought(Logic.BuySkin(Me, id)));
        }

        void SkinTile(VisualElement grid, JToken s)
        {
            var rarity = (string)s["rarity"];
            Tile(TileCell(grid), RarityColor(rarity), RarityName(rarity), (string)Me["selectedSkinId"] == (string)s["id"],
                stage => Drawings.Character(stage, s, 64), (string)s["name"], Power(s), body => SkinAction(body, s));
        }

        void Skins(VisualElement body)
        {
            var all = Data.Skins["skins"].ToList();
            var featured = all.Where(s => MedalPrice(s) > 0 && !Owns("ownedSkins", (string)s["id"])).OrderByDescending(MedalPrice).FirstOrDefault();
            if (featured != null && show == "all") Featured(body, featured);

            ShowFilter(body);

            var list = all.Where(s => show switch
            {
                "owned" => Owns("ownedSkins", (string)s["id"]),
                "medals" => MedalPrice(s) > 0,
                "coins" => MedalPrice(s) == 0 && (string)s["rarity"] != "exclusive",
                _ => true,
            }).ToList();
            var owned = all.Count(s => Owns("ownedSkins", (string)s["id"]));
            var grid = Tiles(Group(body, "Skins", Gold, $"{owned}/{all.Count}"));
            foreach (var s in list) SkinTile(grid, s);
            body.Gap(16);
        }

        void ShowFilter(VisualElement body) => Tabs(body, "show", ShowIds, ShowTitles, show, id =>
        {
            show = id;
            menu.Redraw();
        }, Gold, true);

        void Featured(VisualElement body, JToken s)
        {
            var medal = Theme("medal");
            var card = Row(body).Fill(Panel).Round(16).Border(2, White(0.12f)).BorderBottom(6, White(0.12f));
            card.style.overflow = Overflow.Hidden;
            var stage = Box(card).Size(170, -1).Pad(0, 16).Fill(Alpha(medal, 0x33)).Center();
            stage.style.overflow = Overflow.Hidden;
            Box(stage).Size(170, 170).Round(85).Fill(Alpha(medal, 0x45)).style.position = Position.Absolute;
            Drawings.Character(stage, s, 96);
            var info = Box(card).Pad(16);
            info.Flex();
            info.style.justifyContent = Justify.Center;
            var kicker = Row(info, Align.Center);
            Icon(kicker, "star-four-points", 14, medal);
            var label = Raw(kicker, T("Featured medal skin").ToUpperInvariant(), 12, 900, medal, false, false);
            label.style.letterSpacing = 1;
            kicker.Gap(6);
            var name = Text(info, (string)s["name"], 26, 900);
            name.style.unityFontDefinition = FontDefinition.FromFont(Face("LilitaOne_400Regular"));
            var power = Power(s);
            if (power != null) Text(info, power, 13, 400, Dim);
            var action = Box(info).Top(6);
            action.style.alignSelf = Rtl ? Align.FlexEnd : Align.FlexStart;
            var id = (string)s["id"];
            PriceButton(action, "featured", MedalPrice(s), true, 0, () => Apply(Logic.BuySkinWithMedals(Me, id), $"The {(string)s["name"]} skin is yours!"));
            info.Gap(4);
        }

        // ---- flashlight lenses (VR only) ----

        /** The spot the lens throws on a wall: as wide, bright and colored as the lens. */
        static void LensArt(VisualElement stage, JToken lens)
        {
            var wall = Box(stage).Size(132, 90).Round(14).Fill(Ink).Center();
            wall.style.overflow = Overflow.Hidden;
            var size = Mathf.Lerp(30, 118, Mathf.InverseLerp(28, 112, (float)lens["angle"]));
            var bright = Mathf.Lerp(0.45f, 1f, Mathf.InverseLerp(7, 42, (float)lens["intensity"]));
            var rainbow = (string)lens["effect"] == "cycle";
            for (var ring = 0; ring < 6; ring++)
            {
                var across = size * (1f - ring * 0.14f);
                var color = rainbow ? Color.HSVToRGB(ring / 6f, 0.7f, 1f) : Hex((string)lens["color"]);
                color.a = Mathf.Clamp01((rainbow ? 0.55f : 0.16f + ring * 0.05f) * (0.5f + bright));
                var circle = Box(wall).Size(across, across).Round(across / 2).Fill(color);
                circle.style.position = Position.Absolute;
                circle.style.left = (132 - across) / 2;
                circle.style.top = (90 - across) / 2;
            }
        }

        void LensShop(VisualElement body)
        {
            var all = Data.Flashlight["lenses"].ToList();
            var fitted = (string)Lenses.Fitted(Data.Flashlight, Me)["id"];
            var owned = all.Count(l => Lenses.Owns(Data.Flashlight, Me, (string)l["id"]));
            var group = Group(body, (string)Data.Flashlight["title"], Gold, $"{owned}/{all.Count}");
            Text(group, (string)Data.Flashlight["hint"], 13, 400, Dim);
            var grid = Tiles(group);
            foreach (var l in all)
            {
                var id = (string)l["id"];
                Tile(TileCell(grid), (string)l["effect"] == "cycle" ? Theme("medal") : Hex((string)l["color"]), null, fitted == id,
                    stage => LensArt(stage, l), (string)l["name"], (string)l["description"], action =>
                    {
                        var name = "item/" + id;
                        if (Lenses.Owns(Data.Flashlight, Me, id))
                            PushButton(action, name, fitted == id ? "Selected" : "Select", fitted == id ? Look.Dark : Look.Primary,
                                fitted == id ? (Action)null : () => Change(p => p[Lenses.FittedKey] = id), true);
                        else
                            PriceButton(action, name, (int)l["price"], false, 0,
                                () => Apply(Lenses.Buy(Data.Flashlight, Me, id), $"Bought {(string)l["name"]}", "🔦"));
                    });
            }
            body.Gap(16);
        }

        // ---- outfits ----

        void OutfitTile(VisualElement grid, JToken o)
        {
            var id = (string)o["id"];
            var medals = MedalPrice(o) > 0;
            var equipped = (string)Me["equippedOutfit"] == id;
            var skin = Logic.FindSkin(Me, (string)Me["selectedSkinId"]);
            Tile(TileCell(grid), medals ? Theme("medal") : Blue, medals ? "Medals" : null, equipped,
                stage => Drawings.Character(stage, skin, 60, (string)o["emoji"]), (string)o["name"], null, body =>
                {
                    var name = "item/" + id;
                    if (Owns("ownedOutfits", id))
                        PushButton(body, name, equipped ? "Remove" : "Wear", equipped ? Look.Dark : Look.Primary,
                            () => Change(p => p["equippedOutfit"] = equipped ? JValue.CreateNull() : new JValue(id)), true);
                    else
                        PriceButton(body, name, medals ? MedalPrice(o) : (int)o["price"], medals, medals ? 0 : (int)o["minLevel"],
                            () => Apply(Logic.BuyOutfit(Me, id), $"Bought {(string)o["name"]}", (string)o["emoji"]));
                });
        }

        void Outfits(VisualElement body)
        {
            var all = Data.Outfits["outfits"].ToList();
            var owned = all.Count(o => Owns("ownedOutfits", (string)o["id"]));
            ShowFilter(body);
            var list = all.Where(o => show switch
            {
                "owned" => Owns("ownedOutfits", (string)o["id"]),
                "medals" => MedalPrice(o) > 0,
                "coins" => MedalPrice(o) == 0,
                _ => true,
            });
            var grid = Tiles(Group(body, "Outfits", Gold, $"{owned}/{all.Count}"));
            foreach (var o in list.OrderBy(o => MedalPrice(o) > 0 ? 1 : 0).ThenBy(o => (int)o["minLevel"]).ThenBy(o => (int)o["price"]))
                OutfitTile(grid, o);
            body.Gap(16);
        }

        // ---- abilities ----

        void AbilitySlot(VisualElement grid, JToken a)
        {
            var id = (string)a["id"];
            var role = (string)a["role"];
            var price = Data.Abilities["prices"][id];
            var equipped = ShopLogic.Has((JObject)Me["loadout"], role, id);
            Slot(SlotCell(grid), Theme(role == "survivor" ? "survivor" : "zombie"), plate => Glyph(plate, (string)a["icon"], 26, Ink),
                (string)a["name"], (string)a["description"], equipped, facts =>
                {
                    var line = Row(facts, Align.Center);
                    Icon(line, "timer-sand", 13, Muted);
                    Text(line, $"{(int)a["cooldownSec"]}s", 12, 600, Muted, false, false);
                    line.Gap(4);
                }, foot =>
                {
                    var name = "item/" + id;
                    if (Owns("ownedAbilities", id))
                        PushButton(foot, name, equipped ? "Equipped" : "Equip", equipped ? Look.Dark : Look.Primary,
                            () => Apply(Logic.ToggleLoadout(Me, role, id), equipped ? $"{(string)a["name"]} removed" : $"{(string)a["name"]} equipped", (string)a["icon"]),
                            true, equipped ? f => Icon(f, "check-bold", 14, Main) : (Action<VisualElement>)null);
                    else
                        PriceButton(foot, name, (int?)price?["price"] ?? 0, false, (int?)price?["minLevel"] ?? 0,
                            () => Apply(Logic.BuyAbility(Me, id), $"{(string)a["name"]} unlocked!", (string)a["icon"]));
                });
        }

        void Abilities(VisualElement body)
        {
            var max = (int)Data.Abilities["maxLoadout"];
            Hint(body, $"Pick up to {max} abilities per role. They show up as buttons in the match, and the smart ability helper highlights when each one is worth using.");
            foreach (var role in new[] { "survivor", "zombie" })
            {
                var title = role == "survivor" ? "Survivor abilities" : "Zombie abilities";
                var count = $"{Me["loadout"][role].Count()}/{max}";
                var grid = Slots(Group(body, title, Theme(role), count));
                foreach (var a in Data.Abilities["abilities"].Where(a => (string)a["role"] == role)
                             .OrderBy(a => (int?)Data.Abilities["prices"][(string)a["id"]]?["price"] ?? 0)
                             .ThenBy(a => (int?)Data.Abilities["prices"][(string)a["id"]]?["minLevel"] ?? 0))
                    AbilitySlot(grid, a);
            }
            body.Gap(16);
        }

        // ---- upgrades ----

        void UpgradeSlot(VisualElement grid, JToken u, Color color)
        {
            var id = (string)u["id"];
            var max = (int)u["maxLevel"];
            var current = (int?)Me["upgrades"][id] ?? 0;
            Slot(SlotCell(grid), color, plate => Icon(plate, UpgradeIcons[id], 24, Ink), (string)u["name"], (string)u["description"], false,
                facts =>
                {
                    var pips = Row(facts, Align.Center);
                    for (var i = 0; i < max; i++)
                    {
                        var pip = Box(pips).Size(-1, 8).Round(3).Fill(i < current ? color : BgAlt).Border(2, White(0.12f));
                        pip.style.flexGrow = 1;
                        pip.style.flexShrink = 1;
                        pip.style.maxWidth = 28;
                    }
                    pips.Gap(4);
                }, foot =>
                {
                    if (current >= max) Tag(foot, "MAX");
                    else
                        PriceButton(foot, "item/" + id, (int)u["prices"][current], false, (int)u["minLevels"][current],
                            () => Apply(Logic.BuyUpgrade(Me, id), $"{(string)u["name"]} upgraded to level {current + 1}", (string)u["icon"]));
                });
        }

        void Upgrades(VisualElement body)
        {
            void Section(string title, Color color, params string[] ids)
            {
                var grid = Slots(Group(body, title, color));
                foreach (var id in ids) UpgradeSlot(grid, Data.Upgrades["upgrades"].First(u => (string)u["id"] == id), color);
            }
            Section("Everyone", Gold, "speed", "cooldown", "vision");
            Section("Survivor", Theme("survivor"), "taskSpeed", "stealth", "firstAid");
            Section("Zombie", Theme("zombie"), "reach", "rotLegs", "deadEyes", "keenEars", "bloodPump");
            body.Gap(16);
        }

        // ---- zombie filters ----

        void FilterSlot(VisualElement grid, JToken f)
        {
            var id = (string)f["id"];
            var medals = MedalPrice(f) > 0;
            var equipped = (string)Me["equippedFilter"] == id;
            Slot(SlotCell(grid), Theme(medals ? "medal" : "zombie"), plate =>
                {
                    var swatch = Box(plate).Size(48, 48).Round(12).Fill(Hex((string)f["vignette"])).Border(2, White(0.12f)).Center();
                    swatch.style.overflow = Overflow.Hidden;
                    var color = Hex((string)f["color"]);
                    color.a = Mathf.Min(1, (float)f["opacity"] * 3);
                    Box(swatch).Fill(color).Place(0, 0, 0, 0);
                    Icon(swatch, "virus-outline", 22, Toxic);
                }, (string)f["name"], (string)f["description"], equipped, facts =>
                {
                    var perk = (string)f["perk"];
                    if (string.IsNullOrEmpty(perk) || !(f["bonus"] is JObject bonus) || !bonus.HasValues) return;
                    var line = Row(facts, Align.Center);
                    Icon(line, "arrow-up-bold", 13, Toxic);
                    Text(line, perk, 12, 700, Toxic).style.flexShrink = 1;
                    line.Gap(4);
                }, foot =>
                {
                    var name = "item/" + id;
                    if (Owns("ownedFilters", id))
                        PushButton(foot, name, equipped ? "Active" : "Use", equipped ? Look.Dark : Look.Primary,
                            equipped ? null : () => Change(p => p["equippedFilter"] = id), true);
                    else
                        PriceButton(foot, name, medals ? MedalPrice(f) : (int)f["price"], medals, 0,
                            () => Apply(Logic.BuyFilter(Me, id), $"Bought the {(string)f["name"]} filter"));
                });
        }

        void Filters(VisualElement body)
        {
            Hint(body, "A filter tints your screen while you are a zombie, and each filter gives your zombie a bonus in the match.");
            var all = Data.Filters["filters"].ToList();
            var owned = all.Count(f => Owns("ownedFilters", (string)f["id"]));
            var grid = Slots(Group(body, "Zombie filters", Theme("zombie"), $"{owned}/{all.Count}"));
            foreach (var f in all.OrderBy(f => MedalPrice(f) > 0 ? 1 : 0).ThenBy(f => (int)f["price"])) FilterSlot(grid, f);
            body.Gap(16);
        }

        // ---- medal shop ----

        void Medals(VisualElement body)
        {
            var medal = Theme("medal");
            var rate = (int)Data.Rewards["medalToCoins"];
            var have = (int)Me["medals"];

            var hero = Row(body, Align.Center).Fill(medal).Round(16).Pad(16).Border(2, White(0.12f)).BorderBottom(6, White(0.12f));
            var disc = Box(hero).Size(68, 68).Round(34).Fill(Ink).Center();
            Icon(disc, "medal", 40, medal);
            var words = Box(hero);
            words.Flex();
            Raw(words, Number(have), 34, 900, Ink);
            var hint = Text(words, "Earn medals in tournaments and obstacle runs. Spend them on items you cannot buy with coins.", 13, 500, Ink);
            hint.style.opacity = 0.8f;
            hero.Gap(14);

            var skins = Tiles(Group(body, "Medal skins", medal));
            foreach (var s in Data.Skins["skins"].Where(s => MedalPrice(s) > 0).OrderBy(MedalPrice)) SkinTile(skins, s);
            var outfits = Tiles(Group(body, "Medal outfits", medal));
            foreach (var o in Data.Outfits["outfits"].Where(o => MedalPrice(o) > 0).OrderBy(MedalPrice)) OutfitTile(outfits, o);
            var filters = Slots(Group(body, "Medal filters", medal));
            foreach (var f in Data.Filters["filters"].Where(f => MedalPrice(f) > 0)) FilterSlot(filters, f);

            var swap = Group(body, "Swap medals for coins", Gold);
            var card = Box(swap).Fill(Panel).Round(Radius("lg")).Pad(12).Border(2, White(0.08f)).BorderBottom(5, White(0.08f)).Top(8);
            var head = Row(card, Align.Center);
            var plate = Box(head).Size(52, 52).Round(14).Fill(Gold).Center();
            Icon(plate, "swap-horizontal-bold", 26, Ink);
            var text = Box(head);
            text.Flex();
            Text(text, "Medal exchange", 15, 900);
            Text(text, $"Each medal is worth {rate} coins.", 12, 400, Dim).Top(2);
            head.Gap(12);

            var buttons = Row(card);
            foreach (var n in new[] { 1, 5, 10 })
            {
                var amount = n;
                var button = PushButton(buttons, "swap/" + n, $"{n} → {n * rate}", Look.Dark,
                    have < n ? null : () => Apply(Logic.ConvertMedals(Me, amount), $"You got {amount * rate} coins"), true, f => Coin(f, 12));
                button.style.flexGrow = 1;
            }
            var all = PushButton(buttons, "swap/all", "Convert all", Look.Gold,
                have < 1 ? null : () => Apply(Logic.ConvertMedals(Me, have), $"You got {have * rate} coins"), true);
            all.style.flexGrow = 1;
            buttons.Gap(8);
            card.Gap(10);
            body.Gap(16);
        }
    }
}
