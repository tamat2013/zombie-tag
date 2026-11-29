// The frame every desktop screen of the regular game has: the side bar on one side and the page next to it,
// plus the screen header with its coins and medals.
using System;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using ZombieTag.Logic;
using ZombieTag.Services;
using static ZombieTag.UI.Kit;

namespace ZombieTag.UI
{
    public enum Page { Home, Shop, Missions, Skins, Profile, Settings, MapSelect, Auth, Results, Leaderboard, Tournaments, Lobby }

    public static class Shell
    {
        /** The player shown by the menus: the one saved on this device. */
        public static JObject Profile => ProfileStore.Current;
        public static string PlayerName => ProfileStore.Name;

        /** Builds the side bar into `root` and returns the area of the page. */
        public static VisualElement Build(VisualElement root, Page page, Action<Page> open)
        {
            var row = Row(root).Size(MenuPanel.Width, MenuPanel.Height).Fill(Bg);
            SideBar(row, page, open);
            var content = Box(row).Flex().Pad(28);
            return content;
        }

        /** A screen of the play flow: no side bar, the page has the whole panel. */
        public static VisualElement Plain(VisualElement root) =>
            Box(root).Size(MenuPanel.Width, MenuPanel.Height).Fill(Bg).Pad(28);

        static void SideBar(VisualElement parent, Page active, Action<Page> open)
        {
            var bar = Box(parent).Size(248, -1).Fill(BgAlt).Pad(18);
            if (Kit.Rtl) { bar.style.borderLeftWidth = 2; bar.style.borderLeftColor = Line; }
            else { bar.style.borderRightWidth = 2; bar.style.borderRightColor = Line; }

            var logo = Text(bar, "ZOMBIE TAG", 28, 400, Toxic).Bottom(8);
            logo.style.unityFontDefinition = FontDefinition.FromFont(Face("LilitaOne_400Regular"));

            var level = Progression.Level(Settings.Data.Rewards, (int)Profile["xp"]);
            var me = Row(bar, Align.Center).Fill(Panel).Round(Radius("md")).Pad(10).Top(10);
            var badge = Box(me).Size(38, 38).Round(19).Fill(Blood).Center();
            Raw(badge, level.Level.ToString(), 15, 900, Main, true);
            var who = Box(me).Flex();
            Raw(who, PlayerName, 15, 800, Main, false, false);
            Raw(who, T($"{Number((int)Profile["coins"])} coins · {(int)Profile["medals"]} medals"), 12, 400, Dim, false, false);
            me.Gap(10);

            var items = Box(bar).Top(16);
            Item(items, active, open, Page.Home, "Home", "home-variant-outline", true);
            Item(items, active, open, Page.Shop, "Shop", "shopping-outline", true);
            Item(items, active, open, Page.Missions, "Missions", "clipboard-check-outline", true,
                ProfileStore.Missions.ClaimableCount(Profile, ProfileStore.Now));
            Item(items, active, open, Page.Skins, "Skins", "tshirt-crew-outline", true);
            Item(items, active, open, Page.Profile, "Profile", "account-outline", true);
            items.Gap(6);

            Box(bar).Flex();
            Item(bar, active, open, Page.Settings, "Settings", "cog-outline", true);
        }

        static void Item(VisualElement parent, Page active, Action<Page> open, Page page, string title, string icon, bool ready, int badge = 0)
        {
            var item = Row(parent, Align.Center).Size(-1, 48).Pad(14, 0).Round(Radius("md"));
            var on = page == active;
            if (on) item.Fill(Toxic);
            Icon(item, icon, 22, on ? Ink : Dim);
            Text(item, title, 15, 800, on ? Ink : Dim);
            item.Gap(12);
            if (badge > 0)
            {
                var mark = Box(item).Size(-1, 22).Round(11).Fill(Blood).Border(2, BgAlt).Pad(5, 0).Center();
                mark.style.minWidth = 22;
                if (Kit.Rtl) mark.style.marginRight = StyleKeyword.Auto;
                else mark.style.marginLeft = StyleKeyword.Auto;
                Raw(mark, badge.ToString(), 12, 900, Main, true);
            }
            if (ready) item.Button(title, () => open(page));
            else item.NotYet();
        }

        /** Back button, title and the coins and medals pills. */
        public static void Header(VisualElement content, string title, Action back)
        {
            var header = Row(content, Align.Center).Bottom(16);
            var button = Box(header).Size(48, 48).Round(24).Fill(PanelLight).BorderBottom(4, Black(0.3f)).Center().Button("Back", back);
            Icon(button, "arrow-left", 24, Main, true);
            Text(header, title, 28, 900).Flex();
            var coins = Widgets.Pill(header);
            Coin(coins);
            Raw(coins, Number((int)Profile["coins"]), 14, 800, Theme("coin"));
            coins.Gap(6);
            var medals = Widgets.Pill(header);
            Icon(medals, "medal-outline", 15, Theme("medal"));
            Raw(medals, Number((int)Profile["medals"]), 14, 800, Theme("medal"));
            medals.Gap(6);
            header.Gap(12);
            medals.style.marginLeft = Kit.Rtl ? 0 : 6;
            medals.style.marginRight = Kit.Rtl ? 6 : 0;
        }
    }
}
