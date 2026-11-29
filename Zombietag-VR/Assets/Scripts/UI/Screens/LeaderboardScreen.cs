// The leaderboard screen of the regular game (src/screens/LeaderboardScreen.tsx): the best players by XP, wins,
// infections or tasks, with the local player's own row marked.
using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using ZombieTag.Logic;
using ZombieTag.Services;
using static ZombieTag.UI.Kit;
using static ZombieTag.UI.Widgets;

namespace ZombieTag.UI
{
    public sealed class LeaderboardScreen
    {
        static readonly string[] Metrics = { "xp", "wins", "infections", "tasks" };
        static readonly string[] Titles = { "XP", "Wins", "Infections", "Tasks" };
        const float RowHeight = 34, RowGap = 6;
        const int Columns = 3, Rows = 13;

        readonly IMenu menu;
        // Says whether this screen is still the one shown, so a late answer redraws nothing else.
        readonly Func<LeaderboardScreen, bool> shown;
        readonly Dictionary<string, BoardView> boards = new Dictionary<string, BoardView>();
        readonly HashSet<string> asked = new HashSet<string>();
        string metric = Metrics[0];
        int page;

        public LeaderboardScreen(IMenu menu, Func<LeaderboardScreen, bool> shown)
        {
            this.menu = menu;
            this.shown = shown;
        }

        async void Fetch(string wanted)
        {
            if (!asked.Add(wanted)) return;
            var view = await BoardService.Load(wanted);
            boards[wanted] = view;
            if (shown(this) && wanted == metric) menu.Redraw();
        }

        public void Build(VisualElement content, Action back)
        {
            Shell.Header(content, "Leaderboard", back);
            Fetch(metric);
            Tabs(content, "board", Metrics, Titles, metric, id =>
            {
                metric = id;
                page = 0;
                menu.Redraw();
            }, Toxic);
            boards.TryGetValue(metric, out var view);
            if (view != null && view.OwnRank > 0) Text(content, $"Your rank: #{view.OwnRank}", 13, 800, Toxic).Top(8);
            if (!Account.Online) Text(content, "Offline: these are simulated players", 12, 400, Muted).Top(8);

            var listing = Box(content).Flex().Top(8);
            if (view == null || view.Rows.Count == 0)
            {
                listing.style.justifyContent = Justify.Center;
                // The regular game spins a wheel while it waits; here it is an hour glass.
                if (view == null) Icon(listing, "timer-sand", 32, Toxic).style.alignSelf = Align.Center;
                else Text(listing, "No players yet. Be the first!", 14, 400, Dim, true);
                return;
            }
            var uid = (string)ProfileStore.Current["uid"];
            Paged(listing, view.Rows.Count, Columns, Rows, RowHeight, RowGap, page, p =>
            {
                page = p;
                menu.Redraw();
            }, (cell, i) => Standing(cell, view.Rows[i], (string)view.Rows[i]["uid"] == uid, metric));
        }

        static void Standing(VisualElement cell, JObject entry, bool own, string metric)
        {
            var row = Row(cell, Align.Center).Round(8).Pad(8, 0).Fill(own ? new Color(124 / 255f, 1, 79 / 255f, 0.14f) : BgAlt);
            row.style.flexGrow = 1;
            var rank = (int)entry["rank"];
            var place = Box(row).Size(26, -1).Center();
            if (rank <= 3) Icon(place, "medal", 18, rank == 1 ? Gold : rank == 2 ? Main : Theme("medal"));
            else Raw(place, rank.ToString(), 14, 900, Dim, true);
            Raw(row, (string)entry["name"], 14, 700, own ? Toxic : Main, false, false).Flex();
            Raw(row, ((long)entry[metric]).ToString(), 14, 900, Gold, false, false);
            row.Gap(8);
        }
    }
}
