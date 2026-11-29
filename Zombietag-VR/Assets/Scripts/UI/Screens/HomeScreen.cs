// The desktop home screen of the regular game (src/screens/HomeScreen.tsx): player card, the classic mode card, the
// other modes and the three tools. What the VR version does not have yet is shown faded.
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using ZombieTag.Logic;
using ZombieTag.Services;
using static ZombieTag.UI.Kit;

namespace ZombieTag.UI
{
    public sealed class HomeScreen
    {
        /** The two things that bob up and down. */
        public VisualElement Face, Art;

        public void Build(VisualElement content, Action play, Action leaderboard, Action tournaments, Action obstacle)
        {
            PlayerCard(content);
            if (!Account.Online) Text(content, "Offline mode · playing against bots", 12, 400, Muted).Top(4);

            var desk = Row(content).Top(14);
            desk.Flex();
            Hero(desk, play);
            Modes(desk, tournaments, obstacle);
            desk.Gap(20);

            var quick = Row(content).Top(14);
            Quick(quick, "Skin designer", "pencil-outline");
            Quick(quick, "Map creator", "map-outline");
            Quick(quick, "Leaderboard", "podium", leaderboard);
            quick.Gap(10);
        }

        public void Animate(float time)
        {
            var bob = 0.5f - 0.5f * Mathf.Cos(time * Mathf.PI / 1.1f);
            if (Face != null) Face.style.translate = new Translate(0, -3 * bob);
            if (Art != null) Art.style.translate = new Translate(0, -5 * bob);
        }

        void PlayerCard(VisualElement content)
        {
            var profile = Shell.Profile;
            var level = Progression.Level(Settings.Data.Rewards, (int)profile["xp"]);

            var card = Row(content, Align.Center).Fill(Panel).Round(Radius("lg")).Pad(12).Border(2, White(0.12f)).BorderBottom(5, White(0.12f)).Top(14);
            var avatar = Box(card).Size(56, 56).Round(14).Fill(PanelLight).Border(2, White(0.12f)).Center();
            Face = Box(avatar);
            Drawings.Player(Face, profile, 40);
            var badge = Box(avatar).Fill(Toxic).Round(8).Border(2, White(0.12f)).Center().Pad(4, 0).Place(-8, null, null, -8);
            badge.style.minWidth = 26;
            badge.style.height = 26;
            Raw(badge, level.Level.ToString(), 13, 900, Ink, true);

            var middle = Box(card).Flex();
            Raw(middle, Shell.PlayerName, 16, 700, Main, false, false);
            ProgressBar(middle, level.Progress, 10);
            Text(middle, $"{level.Into} / {level.Needed} XP", 12, 400, Dim);
            middle.Gap(6);

            var stats = Box(card);
            var coins = Stat(stats);
            Coin(coins);
            Raw(coins, Number((int)profile["coins"]), 14, 700, Theme("coin"));
            coins.Gap(6);
            var medals = Stat(stats);
            Icon(medals, "medal-outline", 15, Theme("medal"));
            Raw(medals, ((int)profile["medals"]).ToString(), 14, 700, Theme("medal"));
            medals.Gap(6);
            stats.Gap(6);
            card.Gap(12);
        }

        static VisualElement Stat(VisualElement parent) =>
            Row(parent, Align.Center).Fill(BgAlt).Round(10).Border(2, White(0.12f)).Pad(9, 3);

        void Hero(VisualElement desk, Action play)
        {
            var hero = Box(desk).Fill(Panel).Round(Radius("lg")).Border(2, White(0.12f)).BorderBottom(6, White(0.12f));
            hero.Flex(1.4f);
            hero.style.overflow = Overflow.Hidden;
            HazardStripe(hero, 14).BorderBottom(2, White(0.12f));

            var body = Box(hero).Pad(18);
            body.style.paddingBottom = 20;
            body.style.minHeight = 240;
            body.style.flexGrow = 1;
            body.style.justifyContent = Justify.Center;
            body.style.alignItems = Align.FlexStart;

            var tag = Box(body).Fill(Toxic).Round(12).Pad(10, 3);
            tag.style.rotate = new Rotate(new Angle(-3));
            var tagText = Raw(tag, T("Main mode · 10 minutes").ToUpperInvariant(), 11, 900, Ink);
            tagText.style.letterSpacing = 0.8f;

            var title = Text(body, "Classic", 46, 900).Top(4);
            title.style.letterSpacing = -1;
            var sub = Text(body, "Survivors vs zombies. Get caught and you join the infection.", 14, 400, Dim);
            sub.style.maxWidth = 196;

            var shadow = Box(body).Fill(Ink).Round(18).Top(8).Button("Play now", play, 0.7f);
            shadow.style.paddingBottom = 4;
            var button = Row(shadow, Align.Center).Size(-1, 56).Pad(30, 0).Round(18).Fill(Toxic).Border(2, White(0.12f));
            button.style.justifyContent = Justify.Center;
            Text(button, "Play now", 17, 800, Ink);
            Icon(button, "play", 18, Ink, true);
            button.Gap(8);
            body.Gap(8);
            title.style.marginTop = 12;
            shadow.style.marginTop = 16;

            // The art stays on the right in every language; only the drawing itself is mirrored.
            Art = Box(body);
            Art.style.position = Position.Absolute;
            Art.style.right = 12;
            Art.style.bottom = 14;
            Drawings.Zombie(Art);
        }

        static void Modes(VisualElement desk, Action tournaments, Action obstacle)
        {
            var list = Box(desk);
            list.Flex();
            var now = ProfileStore.Now;
            var live = ProfileStore.Tournaments.List(now).Any(t => Logic.Tournaments.Status(t, now) == "live");
            Mode(list, "Tournaments", "Scheduled competitions with prizes", "trophy-outline", Gold, tournaments, live);
            Mode(list, "Obstacle Course", "Race the clock, collect medals", "flag-outline", Blue, obstacle);
            Mode(list, "Training", "Practice against bots, no pressure", "target", Purple);
            list.Gap(12);
        }

        static void Mode(VisualElement list, string title, string subtitle, string icon, Color tint, Action open = null, bool live = false)
        {
            var row = Row(list, Align.Center).Fill(Panel).Round(Radius("md")).Border(2, White(0.12f)).BorderBottom(5, White(0.12f)).Pad(14, 0);
            row.style.flexGrow = 1;
            row.style.minHeight = 70;
            var box = Box(row).Size(44, 44).Round(12).Fill(tint).Border(2, White(0.12f)).Center();
            Icon(box, icon, 22, Ink);
            var words = Box(row);
            words.Flex();
            Text(words, title, 17, 700);
            Text(words, subtitle, 13, 400, Dim, false, false).Top(2);
            if (live)
            {
                var badge = Row(row, Align.Center).Fill(Blood).Round(6).Border(2, White(0.12f)).Pad(7, 3);
                Box(badge).Size(6, 6).Round(3).Fill(Ink);
                var now = Raw(badge, T("Live now").ToUpperInvariant(), 11, 900, Ink, false, false);
                now.style.letterSpacing = 0.5f;
                badge.Gap(5);
            }
            Icon(row, "chevron-right", 22, Muted, true);
            row.Gap(14);
            if (open != null) row.Button(title, open);
            else row.NotYet();
        }

        static void Quick(VisualElement row, string title, string icon, Action open = null)
        {
            var button = Row(row, Align.Center).Size(-1, 48).Round(12);
            button.Flex();
            button.style.justifyContent = Justify.Center;
            Widgets.Dashed(button, Line, 12);
            Icon(button, icon, 18, Dim);
            Text(button, title, 14, 500, Dim, false, false);
            button.Gap(8);
            if (open != null) button.Button(title, open);
            else button.NotYet();
        }
    }
}
