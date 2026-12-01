// The desktop tournaments screen of the regular game (src/screens/TournamentsScreen.tsx): the rules and a leaderboard on
// one side, the live, upcoming and ended tournaments on the other.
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
    public sealed class TournamentsScreen
    {
        static readonly string[] Groups = { "live", "upcoming", "ended" };
        static readonly string[] Titles = { "Live", "Upcoming", "Ended" };
        static readonly string[] Empty = { "No tournament is live right now.", "No tournament is scheduled yet.", "No finished tournaments yet." };
        static readonly string[] PrizeIcons = { "trophy", "trophy-outline", "medal-outline", "ticket-outline" };
        static readonly string[] Days = { "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat" };
        const int Top = 10;

        readonly IMenu menu;
        // Says whether this screen is still the one shown, so a late answer redraws nothing else.
        readonly Func<TournamentsScreen, bool> shown;
        readonly Action<string> play;
        readonly Dictionary<string, List<Standing>> boards = new Dictionary<string, List<Standing>>();
        readonly HashSet<string> asked = new HashSet<string>();
        // The countdowns on the screen, and where each tournament stood when it was drawn.
        readonly List<(Label Label, Tournament Tournament, string Status)> clocks = new List<(Label, Tournament, string)>();
        string tab = Groups[0], openId;
        int page;

        public TournamentsScreen(IMenu menu, Func<TournamentsScreen, bool> shown, Action<string> play)
        {
            this.menu = menu;
            this.shown = shown;
            this.play = play;
        }

        static double Now => ProfileStore.Now;
        static JObject Me => ProfileStore.Current;

        async void Fetch(Tournament t)
        {
            if (!asked.Add(t.Id)) return;
            var board = await TournamentService.Leaderboard(t, Me, Now);
            boards[t.Id] = board;
            if (shown(this)) menu.Redraw();
        }

        public static string TimeLeft(double ms)
        {
            var s = Math.Max(0, (long)Math.Floor(ms / 1000));
            long d = s / 86400, h = s % 86400 / 3600, m = s % 3600 / 60;
            if (d > 0) return $"{d}d {h}h";
            if (h > 0) return $"{h}h {m}m";
            return $"{m}:{s % 60:00}";
        }

        static string ClockTime(long ms)
        {
            var d = DateTimeOffset.FromUnixTimeMilliseconds(ms).ToLocalTime();
            return $"{T(Days[(int)d.DayOfWeek])} {d.Hour:00}:{d.Minute:00}";
        }

        static string StatusText(Tournament t, string status) =>
            status == "live" ? $"Live · {TimeLeft(t.EndsAt - Now)} left"
            : status == "upcoming" ? $"Starts in {TimeLeft(t.StartsAt - Now)}" : "Ended";

        /** Counts the pills down; a tournament that starts or ends rebuilds the screen. */
        public void Tick()
        {
            foreach (var (label, t, status) in clocks)
            {
                if (Logic.Tournaments.Status(t, Now) != status)
                {
                    menu.Redraw();
                    return;
                }
                var text = T(StatusText(t, status));
                if (label.text != text) label.text = text;
            }
        }

        public void Build(VisualElement content, Action back)
        {
            clocks.Clear();
            Shell.Header(content, "Tournaments", back);
            var list = ProfileStore.Tournaments.List(Now);
            var groups = Groups.Select(g => list.Where(t => Logic.Tournaments.Status(t, Now) == g).ToList()).ToArray();
            var focus = list.FirstOrDefault(t => t.Id == openId) ?? groups.SelectMany(g => g).FirstOrDefault();

            var split = Row(content);
            split.Flex();
            Side(Box(split).Size(360, -1), focus);

            var main = Box(split);
            main.Flex();
            var at = Array.IndexOf(Groups, tab);
            Tabs(main, "tournaments", Groups, Titles.Select((title, i) => $"{title} ({groups[i].Count})").ToArray(), tab, id =>
            {
                tab = id;
                page = 0;
                menu.Redraw();
            }, Toxic);
            var listing = Box(main).Top(10);
            listing.Flex();
            if (groups[at].Count == 0) Text(listing, Empty[at], 14, 400, Dim);
            else
                Paged(listing, groups[at].Count, 1, 2, 290, 14, page, p =>
                {
                    page = p;
                    menu.Redraw();
                }, (cell, i) => Entry(cell, groups[at][i]));
            split.Gap(28);
        }

        void Side(VisualElement column, Tournament focus)
        {
            var rules = Card(column);
            Text(rules, "Rules", 17, 900).Bottom(6);
            var champion = (int)Settings.Data.Tournaments["championPoints"];
            Text(rules, $"Knockout tournament: 8 players, half zombies and half survivors. You advance only if the team you started on wins, all the way to a 2-player final. In tournaments survivors are faster and zombies are slower. You get your prize as soon as your run ends. Every match also earns leaderboard points (win 100, task 10, infection 15, champion +{champion}).", 14, 400, Dim);
            if (focus == null) return;
            Fetch(focus);
            var card = Card(column).Top(14);
            card.Flex();
            card.style.overflow = Overflow.Hidden;
            Text(card, "Leaderboard", 17, 900);
            Text(card, focus.Name, 12, 400, Dim).Top(6).Bottom(6);
            Standings(card, focus);
        }

        void Standings(VisualElement card, Tournament t)
        {
            var body = Box(card);
            body.Flex();
            if (!boards.TryGetValue(t.Id, out var board) || board.Count == 0)
            {
                body.style.justifyContent = Justify.Center;
                // The regular game spins a wheel while it waits; here it is an hour glass.
                if (board == null) Icon(body, "timer-sand", 32, Toxic).style.alignSelf = Align.Center;
                else Text(body, "No players yet. Be the first!", 14, 400, Dim, true);
                return;
            }
            var uid = (string)Me["uid"];
            var rows = board.Take(Top).Select((s, i) => (Standing: s, Rank: i + 1)).ToList();
            var own = board.FindIndex(s => s.Uid == uid);
            if (own >= Top && Me["tournaments"]?[t.Id] != null) rows.Add((board[own], own + 1));
            // The rows share the height that is left, as the regular game's grid does.
            foreach (var (s, rank) in rows)
            {
                var mine = s.Uid == uid;
                var row = Row(body, Align.Center).Round(8).Pad(8, 0).Fill(mine ? new Color(124 / 255f, 1, 79 / 255f, 0.14f) : BgAlt);
                row.style.flexGrow = 1;
                row.style.flexShrink = 1;
                row.style.maxHeight = 34;
                row.style.marginBottom = 6;
                var place = Box(row).Size(26, -1).Center();
                if (rank <= 3) Icon(place, "medal", 18, rank == 1 ? Gold : rank == 2 ? Main : Theme("medal"));
                else Raw(place, rank.ToString(), 14, 900, Dim, true);
                Raw(row, s.Name, 14, 700, mine ? Toxic : Main, false, false).Flex();
                Raw(row, s.Points.ToString(), 14, 900, Gold, false, false);
                row.Gap(8);
            }
        }

        void Entry(VisualElement cell, Tournament t)
        {
            var status = Logic.Tournaments.Status(t, Now);
            var entry = Me["tournaments"]?[t.Id];
            var card = Card(cell);
            card.style.flexGrow = 1;
            card.style.overflow = Overflow.Hidden;
            if (status == "live") card.style.borderTopColor = card.style.borderLeftColor = card.style.borderRightColor = Blood;

            var head = Row(card, Align.Center);
            Glyph(head, t.Icon, 36, Gold);
            var words = Box(head);
            words.Flex();
            Text(words, t.Name, 17, 900);
            Raw(words, $"{ClockTime(t.StartsAt)} – {ClockTime(t.EndsAt)}", 12, 400, Dim);
            var color = status == "live" ? Blood : status == "upcoming" ? Gold : Dim;
            var pill = Pill(head);
            Icon(pill, status == "live" ? "record-circle" : status == "upcoming" ? "timer-sand" : "flag-checkered", 14, color);
            var left = Text(pill, StatusText(t, status), 13, 800, color, false, false);
            if (status != "ended") clocks.Add((left, t, status));
            pill.Gap(6);
            head.Gap(10);

            var about = Text(card, t.Description, 13, 400, Dim);
            about.style.maxHeight = 36;
            about.style.overflow = Overflow.Hidden;
            about.style.marginTop = 6;
            Prizes(card, t);
            if (entry != null) Text(card, $"Registered · {(long)entry["points"]} points", 12, 800, Toxic).Top(6);
            Box(card).Flex();

            var actions = Row(card);
            if (status == "live")
                PushButton(actions, "play/" + t.Id, "Play now", Look.Primary, () => Play(t), true, f => Icon(f, "play", 16, Ink, true)).Flex();
            else if (status == "upcoming" && entry == null)
                PushButton(actions, "register/" + t.Id, "Register", Look.Blue, () =>
                {
                    Register(t);
                    menu.Redraw();
                }, true, f => Icon(f, "pencil-outline", 16, Ink)).Flex();
            PushButton(actions, "board/" + t.Id, "Leaderboard", Look.Dark, () =>
            {
                openId = t.Id;
                asked.Remove(t.Id);
                menu.Redraw();
            }, true, f => Icon(f, "podium", 16, Main)).Flex();
            actions.Gap(8);
        }

        static void Prizes(VisualElement card, Tournament t)
        {
            var row = Row(card).Top(6);
            var labels = Settings.Data.Tournaments["prizeLabels"];
            for (var i = 0; i < t.Prizes.Count; i++)
            {
                var prize = t.Prizes[i];
                var box = Box(row).Fill(BgAlt).Round(10).Pad(6);
                box.Flex();
                var head = Row(box, Align.Center);
                Icon(head, i < PrizeIcons.Length ? PrizeIcons[i] : "ticket-outline", 16, Gold);
                Text(head, i < labels.Count() ? (string)labels[i] : "Participation", 10, 700, Muted, false, false).style.flexShrink = 1;
                head.Gap(4);
                Text(box, $"{(int)prize["coins"]} coins", 12, 800, Theme("coin"));
                if (((int?)prize["medals"] ?? 0) > 0) Text(box, $"{(int)prize["medals"]} medals", 12, 800, Theme("coin"));
                if (prize["skin"] != null) Text(box, "Skin!", 12, 800, Purple);
            }
            row.Gap(6);
        }

        void Register(Tournament t)
        {
            ProfileStore.Save(Logic.Tournaments.Register(Me, t));
            TournamentService.Register(t.Id, Me);
            asked.Remove(t.Id);
            menu.Toast($"Registered for {t.Name}", true, t.Icon);
        }

        void Play(Tournament t)
        {
            if (Me["tournaments"]?[t.Id] == null) Register(t);
            play(t.Id);
        }
    }
}
