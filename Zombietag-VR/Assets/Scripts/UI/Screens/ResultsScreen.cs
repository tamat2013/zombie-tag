// The desktop results screen of the regular game (src/screens/ResultsScreen.tsx): how the match ended and the buttons on
// one side; the rewards, new achievements and the scoreboard on the other.
using System;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using ZombieTag.Core;
using ZombieTag.Logic;
using ZombieTag.Services;
using static ZombieTag.UI.Kit;
using static ZombieTag.UI.Widgets;

namespace ZombieTag.UI
{
    public sealed class ResultsScreen
    {
        const int Columns = 3;

        readonly IMenu menu;
        readonly FinishedMatch match;
        int page;

        public ResultsScreen(IMenu menu, FinishedMatch match)
        {
            this.menu = menu;
            this.match = match;
        }

        MatchResult Result => match.Result;
        bool Obstacle => Result.Mode == "obstacle";

        public void Build(VisualElement content, Action again, Action home)
        {
            var row = Row(content).Flex();
            Left(Box(row).Size(360, -1), again, home);
            Right(Box(row).Flex());
            row.Gap(28);
        }

        // ---- the result and what to do next ----

        void Left(VisualElement column, Action again, Action home)
        {
            var applied = match.Applied;
            var medal = Obstacle && Result.ObstacleTimeMs != null
                ? ProfileStore.Rewards.ObstacleMedal(Result.MapId, Result.ObstacleTimeMs.Value)
                : null;
            var title = Obstacle
                ? Result.Won ? "You finished!" : "Time is up"
                : Result.Winner == "survivor" ? "Survivors win!" : Result.Winner == "zombie" ? "Zombies took over!" : "Match over";
            var tint = Obstacle ? Gold : Theme(Result.Winner == "zombie" ? "zombie" : "survivor");
            var icon = Obstacle ? medal != null ? "medal" : Result.Won ? "flag-checkered" : "timer-sand" : Result.Won ? "trophy" : "skull";

            var banner = Box(column);
            banner.style.alignItems = Align.Center;
            var badge = Box(banner).Size(112, 112).Round(56).Fill(tint).BorderBottom(6, Black(0.35f)).Center().Bottom(6);
            Icon(badge, icon, 64, Ink);
            var heading = Text(banner, title, 34, 900, tint, true);
            heading.style.textShadow = new TextShadow { offset = new Vector2(0, 4), color = Ink };
            Text(banner, Result.Won ? "Victory" : "Defeat", 18, 900, Result.Won ? Toxic : Blood, true);

            var knockout = Tournaments.Outcome(Result);
            if (knockout != null)
            {
                var text = knockout.Kind == "champion" ? "Tournament champion!"
                    : knockout.Kind == "advance" ? $"Advanced to the {Tournaments.RoundName(knockout.NextSize)}!"
                    : knockout.Place == 2 ? "Second place in the tournament"
                    : knockout.Place == 3 ? "Knocked out in the semi-final"
                    : "Knocked out of the tournament";
                Text(banner, text, 18, 900, knockout.Kind == "out" ? Blood : Gold, true);
            }

            var detail = Obstacle && Result.ObstacleTimeMs != null
                ? $"Time: {(Result.ObstacleTimeMs.Value / 1000).ToString("F2", CultureInfo.InvariantCulture)}s"
                    + (medal != null ? $" · {MatchRewards.MedalName(medal)} medal" : "")
                : (Result.StartRole == Role.Zombie ? "Started as a zombie" : Result.FinalRole == Role.Zombie ? "Infected during the match" : "Survived to the end")
                    + $" · {ShopLogic.FormatSeconds(Result.DurationSec)}";
            Text(banner, detail, 15, 400, Dim, true);
            banner.Gap(6);

            if (applied.LevelAfter > applied.LevelBefore)
            {
                var card = Highlight(Box(column), Gold);
                card.style.alignItems = Align.Center;
                Text(card, $"Level up! You are now level {applied.LevelAfter}!", 20, 900, Gold, true);
                Text(card, "New items may have unlocked in the shop", 14, 400, Dim, true);
                card.Gap(4);
            }
            if (applied.TournamentPointsGained > 0)
                Text(column, $"+{applied.TournamentPointsGained} tournament points", 14, 900, Gold, true).Top(6);

            Box(column).Flex();

            var advance = knockout?.Kind == "advance";
            var label = advance ? $"To the {Tournaments.RoundName(knockout.NextSize)}" : knockout != null ? "New tournament" : "Play again";
            PushButton(column, "again", label, advance ? Look.Gold : Look.Primary, again,
                lead: face => Glyph(face, advance ? "⏭️" : "🔁", 18, Ink));
            PushButton(column, "Menu", "Menu", Look.Dark, home, lead: face => Glyph(face, "🏠", 18, Main));
            column.Gap(14);
        }

        // ---- the panels ----

        static VisualElement Highlight(VisualElement parent, Color color)
        {
            var card = Card(parent);
            card.style.borderTopColor = card.style.borderLeftColor = card.style.borderRightColor = color;
            return card;
        }

        static VisualElement Titled(VisualElement card, string title)
        {
            card.Pad(16);
            Text(card, title, 16, 900).Bottom(8);
            return card;
        }

        void Right(VisualElement column)
        {
            var applied = match.Applied;
            var top = Row(column).Flex(3);
            var rewards = Titled(Card(top).Flex(), "Rewards");
            RewardLines(rewards, applied.Rewards);
            if (applied.NewAchievements.Count > 0)
            {
                var card = Titled(Highlight(top, Purple).Flex(), "New achievements!");
                var list = Box(card);
                foreach (var a in applied.NewAchievements) Achievement(list, a);
                list.Gap(2);
            }
            top.Gap(14);

            if (!Obstacle) Scoreboard(Titled(Card(column).Flex(2), "Scoreboard"));
            column.Gap(14);
        }

        /** A row with its values on one side and what they are for on the other, over a hairline. */
        static VisualElement Line(VisualElement parent)
        {
            var line = Row(parent, Align.Center).Pad(0, 5).BorderBottom(1, Kit.Line);
            line.style.justifyContent = Justify.SpaceBetween;
            return line;
        }

        /** Text of several parts, as the regular game translates it: as a whole if it is known, else part by part. */
        static string Joined(params string[] parts)
        {
            var whole = string.Concat(parts);
            var known = T(whole);
            return known != whole ? known : string.Concat(parts.Select(p => p.Length > 0 ? T(p) : p));
        }

        static void Values(VisualElement line, int xp, int coins, int medals)
        {
            var text = Joined(xp != 0 ? $"+{xp} XP " : "", coins != 0 ? $"+{coins} coins " : "", medals != 0 ? $"+{medals} medals" : "");
            Raw(line, text.Trim(), 14, 800, Theme("coin"), false, false);
        }

        static VisualElement Named(VisualElement line)
        {
            var named = Row(line, Align.Center);
            named.style.flexShrink = 1;
            return named;
        }

        static void RewardLines(VisualElement card, Rewards rewards)
        {
            var body = Box(card);
            foreach (var l in rewards.Lines)
            {
                var line = Line(body);
                Values(line, l.Xp, l.Coins, l.Medals);
                var named = Named(line);
                if (l.Icons != null)
                    foreach (var emoji in l.Icons) Glyph(named, emoji, 16, Gold);
                Text(named, l.Label, 14, 700).style.flexShrink = 1;
                named.Gap(6);
            }

            var total = Row(body, Align.Center);
            total.style.justifyContent = Justify.SpaceBetween;
            total.style.paddingTop = 8;
            var values = Row(total, Align.Center);
            Text(values, $"+{rewards.Xp} XP · +{rewards.Coins}", 15, 900, Toxic);
            Coin(values);
            if (rewards.Medals != 0) Text(values, $"· +{rewards.Medals} medals", 15, 900, Toxic);
            values.Gap(5);
            Text(total, "Total", 14, 700);
            body.Gap(2);
        }

        static void Achievement(VisualElement list, JObject a)
        {
            var line = Line(list);
            Values(line, 0, (int)a["coins"], (int)a["medals"]);
            var named = Named(line);
            Glyph(named, (string)a["badge"], 16, Gold);
            Text(named, (string)a["title"], 14, 700).style.flexShrink = 1;
            named.Gap(6);
        }

        void Scoreboard(VisualElement card)
        {
            var sorted = match.Players.OrderByDescending(p => p.Infections * 15 + p.Tasks * 10).ToList();
            // Three rows when everyone fits; otherwise two, which leaves room for the pager.
            var all = sorted.Count <= Columns * 3;
            var area = Box(card).Flex();
            Paged(area, sorted.Count, Columns, all ? 3 : 2, all ? 64 : 82, 10, page, p =>
            {
                page = p;
                menu.Redraw();
            }, (cell, i) => Player(cell, sorted[i]));
        }

        static void Player(VisualElement cell, FinishedPlayer p)
        {
            var box = Row(cell, Align.Center).Flex().Pad(6, 0).Round(Radius("sm")).Fill(Panel).Border(1, Kit.Line);
            if (p.IsLocal)
            {
                box.Border(1, Toxic);
                box.Fill(new Color(124 / 255f, 1, 79 / 255f, 0.08f));
            }
            var zombie = p.Role == Role.Zombie;
            Drawings.Character(box, ProfileStore.Shop.FindSkin(ProfileStore.Current, p.SkinId), 34, null, zombie);
            var who = Box(box).Flex();
            Raw(who, Joined(p.Name, p.IsBot ? " (bot)" : ""), 13, 800, p.IsLocal ? Toxic : Main, false, false);
            Text(who, zombie ? "Zombie" : "Survivor", 11, 700, Theme(zombie ? "zombie" : "survivor"));
            Stat(box, "virus", p.Infections);
            Stat(box, "wrench", p.Tasks);
            box.Gap(6);
        }

        static void Stat(VisualElement parent, string icon, int value)
        {
            var stat = Row(parent, Align.Center);
            Icon(stat, icon, 14, Dim);
            Raw(stat, value.ToString(), 12, 800, Main, false, false);
            stat.Gap(2);
        }
    }
}
