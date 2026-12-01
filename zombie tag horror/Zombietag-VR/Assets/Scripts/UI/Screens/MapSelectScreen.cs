// The desktop map choice of the regular game (src/screens/MapSelectScreen.tsx): the chosen map on one side, pages of
// maps on the other. Own maps, share codes and the map creator are not in the VR version yet.
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using ZombieTag.Services;
using static ZombieTag.UI.Kit;
using static ZombieTag.UI.Widgets;

namespace ZombieTag.UI
{
    public sealed class MapSelectScreen
    {
        static readonly string[] SourceIds = { "builtin", "mine" };

        readonly IMenu menu;
        string source = "builtin", selected;
        int page;

        // A tournament is played on official maps only.
        readonly bool officialOnly;

        // Obstacle courses instead of arenas.
        readonly bool courses;

        public MapSelectScreen(IMenu menu, bool officialOnly = false, bool courses = false)
        {
            this.menu = menu;
            this.officialOnly = officialOnly;
            this.courses = courses;
            selected = (string)Listed[0]["id"];
        }

        /** The official maps a classic match can be played on. */
        public static List<JToken> Maps => BuiltIn("arena");

        static List<JToken> BuiltIn(string kind) =>
            Settings.Data.Maps["maps"].Where(m => (string)m["kind"] == kind && (bool)m["builtIn"]).ToList();

        List<JToken> Listed => courses ? BuiltIn("obstacle") : Maps;

        static Color MedalColor(string medal) =>
            medal == "gold" ? Gold : Hex(medal == "silver" ? "#d6dbe6" : "#d98a4a");

        public void Build(VisualElement content, Action back, Action<string> start)
        {
            Shell.Header(content, courses ? "Choose a course" : "Choose a map", back);
            var row = Row(content);
            row.Flex();
            Chosen(row, start);
            var right = Box(row);
            right.Flex();
            if (officialOnly) Text(right, "Tournaments use official maps only.", 14, 400, Dim);
            else
                Tabs(right, "source", SourceIds, new[] { "Official", "Mine (0)" }, source, id =>
                {
                    source = id;
                    page = 0;
                    menu.Redraw();
                }, Toxic);
            var body = Box(right).Top(8);
            body.Flex();
            if (source == "mine") Text(body, "You have not made any maps of this kind yet.", 14, 400, Dim);
            else Cards(body);
            if (!officialOnly) Import(right);
            row.Gap(28);
        }

        void Chosen(VisualElement parent, Action<string> start)
        {
            var map = Listed.First(m => (string)m["id"] == selected);
            var left = Box(parent).Size(400, -1);
            left.style.alignItems = Align.Center;
            MapPreview.Draw(left, map, 360);
            var info = Box(left).Top(8);
            info.style.alignSelf = Align.Stretch;
            Text(info, (string)map["name"], 18, 900);
            // The regular game does not translate this line either.
            // English in every language, so it reads left to right: otherwise "64×40" comes out as "40×64".
            Raw(info, $"{map["width"]}×{map["height"]} · by {map["author"]}", 13, 400, Dim, false, false).Top(2).languageDirection = LanguageDirection.LTR;
            Times(info, map);
            Box(left).Flex();
            PushButton(left, "Continue to lobby", "Continue to lobby", Look.Primary, () => start(selected), false, null,
                f => Icon(f, "play", 18, Ink, true));
        }

        /** The gold time of a course and the player's own best. */
        void Times(VisualElement info, JToken map)
        {
            var gold = map["medalTimes"]?[0];
            var best = (double?)ProfileStore.Current["bestObstacleTimes"]?[selected];
            if (gold == null && best == null) return;
            var row = Row(info, Align.Center).Top(2);
            void Item(string icon, Color color, double seconds)
            {
                var item = Row(row, Align.Center);
                Icon(item, icon, 13, color);
                Raw(item, Logic.ShopLogic.FormatSeconds(seconds), 13, 400, Dim, false, false);
                item.Gap(4);
            }
            if (gold != null) Item("medal", Gold, (double)gold);
            if (best != null) Item("timer-outline", Dim, (double)best / 1000);
            row.Gap(12);
        }

        void Cards(VisualElement body)
        {
            var maps = Listed;
            Paged(body, maps.Count, 3, 2, 257, 12, page, p =>
            {
                page = p;
                menu.Redraw();
            }, (cell, i) =>
            {
                var map = maps[i];
                var id = (string)map["id"];
                var on = id == selected;
                var card = Box(cell).Fill(Panel).Round(Radius("md")).Pad(8).Border(on ? 2 : 1, on ? Toxic : Line)
                    .Button("map/" + id, () =>
                    {
                        selected = id;
                        menu.Redraw();
                    });
                card.style.flexGrow = 1;
                card.style.overflow = Overflow.Hidden;
                card.style.alignItems = Align.Center;
                // The widest drawing that fits the card and keeps the shape of the map.
                MapPreview.Draw(card, map, Mathf.Min(238, 201f * (int)map["width"] / (int)map["height"]));
                var words = Box(card).Top(6);
                words.style.alignSelf = Align.Stretch;
                Text(words, (string)map["name"], 14, 800, Main, false, false);
                var sub = Row(words, Align.Center);
                Text(sub, "Official", 11, 400, Dim, false, false);
                var medal = (string)ProfileStore.Current["obstacleMedals"]?[id];
                if (medal != null) Icon(sub, "medal", 12, MedalColor(medal));
                sub.Gap(4);
            });
        }

        static void Import(VisualElement parent)
        {
            var row = Row(parent, Align.Center).Top(8);
            PushButton(row, "Load", "Load", Look.Blue, null, true);
            var input = Box(row).Fill(Hex("#0a0f09")).Round(Radius("sm")).Border(1, Line).Pad(12, 9);
            input.Flex();
            input.style.opacity = 0.45f;
            Text(input, "Map share code", 15, 400, Muted, false, false).style.letterSpacing = 2;
            PushButton(row, "Create map", "Create map", Look.Dark, null, true);
            row.Gap(8);
        }
    }
}
