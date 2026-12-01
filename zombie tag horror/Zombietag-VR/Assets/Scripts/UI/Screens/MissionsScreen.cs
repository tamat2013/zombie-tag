// The desktop missions screen of the regular game (src/screens/MissionsScreen.tsx): daily and weekly missions side by
// side, with their progress, rewards and the time until they start over.
using System;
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
    public static class MissionsScreen
    {
        /** Returns the name of the button to start on. */
        public static string Build(VisualElement content, IMenu menu, Action back)
        {
            ProfileStore.Renew();
            Shell.Header(content, "Missions", back);
            var boards = Row(content).Flex();
            var first = Board(boards, menu, "daily", "Daily missions", "weather-sunny", ProfileStore.Missions.NextDailyReset);
            var weekly = Board(boards, menu, "weekly", "Weekly missions", "calendar-week", ProfileStore.Missions.NextWeeklyReset);
            boards.Gap(24);
            Text(content, "Progress counts in every mode — Classic, Tournaments, Obstacle Course and Training.", 14, 400, Dim, true).Top(14);
            return first ?? weekly ?? "Back";
        }

        /** One period; returns its first button that can be claimed. */
        static string Board(VisualElement parent, IMenu menu, string period, string title, string icon, Func<double, long> reset)
        {
            var board = Box(parent).Flex();
            var head = Row(board, Align.Center);
            head.style.justifyContent = Justify.SpaceBetween;
            var named = Row(head, Align.Center);
            Icon(named, icon, 22, Gold);
            Text(named, title, 20, 900);
            named.Gap(8);
            Countdown(head, menu, reset);

            var list = Box(board).Flex();
            string first = null;
            foreach (var mission in ProfileStore.Missions.Current(period, ProfileStore.Now))
            {
                var claimable = Mission(list, menu, mission, period);
                first ??= claimable;
            }
            list.Gap(12);
            board.Gap(12);
            return first;
        }

        static string Left(double ms)
        {
            var s = (long)Math.Max(0, ms / 1000);
            long d = s / 86400, h = s % 86400 / 3600, m = s % 3600 / 60;
            return d > 0 ? $"{d}d {h}h" : $"{h:00}:{m:00}:{s % 60:00}";
        }

        static void Countdown(VisualElement parent, IMenu menu, Func<double, long> reset)
        {
            var row = Row(parent, Align.Center);
            Icon(row, "timer-sand", 16, Dim);
            var until = reset(ProfileStore.Now);
            var label = Text(row, Left(until - ProfileStore.Now), 14, 700, Dim);
            label.schedule.Execute(() =>
            {
                if (ProfileStore.Now >= until) menu.Redraw(); // a new day or week
                else label.text = T(Left(until - ProfileStore.Now));
            }).Every(1000);
            row.Gap(5);
        }

        static string Mission(VisualElement list, IMenu menu, JObject mission, string period)
        {
            var profile = ProfileStore.Current;
            var target = (int)mission["target"];
            var progress = Missions.Progress(profile, mission, period);
            var claimed = Missions.IsClaimed(profile, mission, period);
            var done = progress >= target;
            var reward = $"+{(int)mission["coins"]} coins · +{(int)mission["xp"]} XP";

            var card = Card(list).Flex();
            card.style.flexDirection = Kit.Rtl ? FlexDirection.RowReverse : FlexDirection.Row;
            card.style.alignItems = Align.Center;
            if (claimed) card.style.opacity = 0.55f;
            if (done && !claimed) card.style.borderTopColor = card.style.borderLeftColor = card.style.borderRightColor = Toxic;

            Glyph(card, (string)mission["icon"], 30, Gold);
            var body = Box(card).Flex();
            Text(body, (string)mission["title"], 15, 900);
            Bar(body, (double)progress / target, 8, done ? Toxic : Blue);
            var meta = Row(body);
            meta.style.justifyContent = Justify.SpaceBetween;
            Text(meta, reward, 12, 800, Theme("coin"));
            Raw(meta, $"{progress}/{target}", 12, 800, Dim, false, false).languageDirection = LanguageDirection.LTR;
            body.Gap(3);

            string name = null;
            if (claimed)
            {
                var mark = Box(card).Size(50, -1);
                mark.style.alignItems = Align.Center;
                Icon(mark, "check-circle", 30, Toxic);
            }
            else
            {
                var id = "claim/" + period + "/" + (string)mission["id"];
                if (done) name = id;
                PushButton(card, id, "Claim", Look.Gold, !done ? null : () =>
                {
                    var next = Missions.Claim(ProfileStore.Current, mission, period);
                    if (next == null) return;
                    ProfileStore.Save(next);
                    menu.Toast(reward, true, (string)mission["icon"]);
                    menu.Redraw();
                }, true);
            }
            card.Gap(12);
            return name;
        }
    }
}
