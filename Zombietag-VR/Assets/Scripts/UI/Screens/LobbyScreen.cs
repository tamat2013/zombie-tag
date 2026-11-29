// The desktop lobby of the regular game (src/screens/LobbyScreen.tsx): the map and who is playing on one side, the
// match setup on the other. Online rooms are not there yet.
using System;
using System.Collections.Generic;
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
    public sealed class LobbyScreen
    {
        sealed class Option
        {
            public string Key, Label;
            public bool Active;
            public Color? On;
            public Action Pick;
        }

        readonly IMenu menu;
        readonly Action start;
        string drawnStatus;

        /** The tournament this lobby is for; null for a classic match. */
        public readonly string TournamentId, MapId;
        public string Difficulty { get; private set; } = "normal";
        public int BotCount { get; private set; } = (int)Settings.Data.Num("DEFAULT_BOT_COUNT");
        public int Minutes { get; private set; } = (int)(Settings.Data.Num("CLASSIC_DURATION_SEC") / 60);
        public MatchRules Rules { get; } = MatchRules.From(Settings.Data.Constants["DEFAULT_RULES"]);

        public LobbyScreen(IMenu menu, string tournamentId, string mapId, Action start)
        {
            this.menu = menu;
            TournamentId = tournamentId;
            MapId = mapId;
            this.start = start;
        }

        bool Knockout => TournamentId != null;

        Tournament Tournament => Knockout ? ProfileStore.Tournaments.ById(TournamentId, ProfileStore.Now) : null;

        string Status()
        {
            var t = Tournament;
            return t == null ? "ended" : Logic.Tournaments.Status(t, ProfileStore.Now);
        }

        /** The tournament can start or end while the player waits here. */
        public void Tick()
        {
            if (Knockout && drawnStatus != null && Status() != drawnStatus) menu.Redraw();
        }

        public void Build(VisualElement content, Action back)
        {
            Shell.Header(content, Knockout ? "Lobby · Tournament" : "Lobby · Classic", back);
            var split = Row(content);
            split.Flex();
            Summary(Box(split).Size(320, -1));
            var right = Box(split);
            right.Flex();
            Setup(right);
            split.Gap(28);
        }

        void Summary(VisualElement column)
        {
            var profile = ProfileStore.Current;
            var map = MapSelectScreen.Maps.First(m => (string)m["id"] == MapId);
            var card = Card(column);
            card.style.alignItems = Align.Center;
            MapPreview.Draw(card, map, Mathf.Min(288, 200f * (int)map["width"] / (int)map["height"]));
            Text(card, (string)map["name"], 17, 900);
            var t = Tournament;
            if (t != null)
            {
                var row = Row(card, Align.Center);
                Glyph(row, t.Icon, 14, Gold);
                Text(row, t.Name, 12, 400, Dim);
                row.Gap(6);
            }
            var who = Row(card, Align.Center).Top(4);
            Drawings.Player(who, profile, 38);
            Raw(who, ProfileStore.Name, 14, 800, Main, false, false);
            who.Gap(8);
            var abilities = Row(card, Align.Center);
            abilities.style.flexWrap = Wrap.Wrap;
            Loadout(abilities, profile, "survivor");
            Box(abilities).Size(2, 16).Fill(Line);
            Loadout(abilities, profile, "zombie");
            abilities.Gap(8);
            card.Gap(6);
        }

        static void Loadout(VisualElement row, JObject profile, string role)
        {
            foreach (var id in profile["loadout"][role])
            {
                var ability = Settings.Data.Abilities["abilities"].FirstOrDefault(a => (string)a["id"] == (string)id);
                if (ability != null) Glyph(row, (string)ability["icon"], 16, Theme(role));
            }
        }

        void Setup(VisualElement column)
        {
            if (Knockout) KnockoutNote(column);
            Tiles(column);
            Box(column).Flex();
            if (Knockout) drawnStatus = Status();
            var open = !Knockout || drawnStatus == "live";
            PushButton(column, "Start match", "Start match", Look.Primary, open ? Start : (Action)null,
                lead: face => Glyph(face, "▶️", 18, Ink));
        }

        void KnockoutNote(VisualElement column)
        {
            var size = (int)Settings.Data.Num("KNOCKOUT_SIZE");
            var minutes = Settings.Data.Num("TOURNAMENT_ROUND_SEC") / 60;

            var note = Card(column);
            var head = Row(note, Align.Center).Bottom(8);
            var badge = Box(head).Size(30, 30).Round(9).Fill(Gold).Center();
            Icon(badge, "trophy-outline", 18, Ink);
            Text(head, "Knockout tournament", 16, 900);
            head.Gap(8);
            Text(note, $"{size} players, half zombies and half survivors. You advance only if the team you started on wins (even if you got infected along the way). Quarter-final → Semi-final → a 2-player Final. The champion wins the big prize!", 14, 400, Dim);
            Text(note, $"{minutes} min per round · faster survivors · slower zombies", 14, 400, Dim).Top(8);
        }

        /** The setting tiles of the regular game: a knockout only lets the bot level be chosen. */
        void Tiles(VisualElement column)
        {
            const float gap = 12;
            var data = Settings.Data.Lobby;
            var grid = WrapGrid(column, gap).Top(12);
            VisualElement Cell() => Widgets.Cell(grid, 230, 230, gap);

            if (!Knockout)
                Tile(Cell(), "robot-outline", "Bots", Theme("blue"), BotCount.ToString(),
                    Numbers("bots", data["botCounts"], BotCount, n => BotCount = n, n => n.ToString()));
            Tile(Cell(), "speedometer", "Difficulty", Toxic, null,
                data["difficulties"].Where(d => (string)d["id"] != "dummy").Select(d => new Option
                {
                    Key = "difficulty/" + (string)d["id"], Label = (string)d["label"], Active = (string)d["id"] == Difficulty,
                    On = (string)d["id"] == "hard" ? Blood : Toxic, Pick = () => Difficulty = (string)d["id"],
                }));
            if (Knockout) return;
            Tile(Cell(), "timer-outline", "Match length", Gold, $"{Minutes} min",
                Numbers("minutes", data["classicMinutes"], Minutes, n => Minutes = n, n => n.ToString()));
            Tile(Cell(), "virus-outline", "Starting zombies", Theme("zombie"), Rules.Zombies == 0 ? "Auto" : Rules.Zombies.ToString(),
                Numbers("zombies", data["zombieCounts"], Rules.Zombies, n => Rules.Zombies = n, n => n == 0 ? "Auto" : n.ToString()));
            Tile(Cell(), "lock-open-outline", "Zombies released after", Theme("blue"), $"{Rules.ReleaseDelaySec}s",
                Numbers("release", data["releaseDelays"], Rules.ReleaseDelaySec, n => Rules.ReleaseDelaySec = n, n => $"{n}s"));
            Tile(Cell(), "run-fast", "Zombie speed", Blood, null,
                data["zombieSpeeds"].Select(speed => new Option
                {
                    Key = "speed/" + (string)speed["label"], Label = (string)speed["label"], Active = Rules.ZombieSpeed == (double)speed["v"],
                    On = (double)speed["v"] > 1 ? Blood : Toxic, Pick = () => Rules.ZombieSpeed = (double)speed["v"],
                }));
            Tile(Cell(), "medical-bag", "Doctors", Theme("blue"), Rules.Doctors == 0 ? "None" : Rules.Doctors.ToString(),
                Numbers("doctors", data["doctorCounts"], Rules.Doctors, n => Rules.Doctors = n, n => n == 0 ? "None" : n.ToString()));
            Tile(Cell(), "flash-outline", "Ability recharge", Theme("purple"), null, new[]
            {
                new Option { Key = "recharge/normal", Label = "Normal", Active = !Rules.FastAbilities, Pick = () => Rules.FastAbilities = false },
                new Option { Key = "recharge/fast", Label = "2x faster", Active = Rules.FastAbilities, Pick = () => Rules.FastAbilities = true },
            });
        }

        static IEnumerable<Option> Numbers(string prefix, JToken values, int current, Action<int> pick, Func<int, string> label) =>
            values.Select(v => (int)v).Select(n => new Option
            {
                Key = prefix + "/" + n, Label = label(n), Active = n == current, Pick = () => pick(n),
            });

        /** One setting: icon, title and current value on top, the options as a segmented bar below. */
        void Tile(VisualElement cell, string icon, string title, Color color, string value, IEnumerable<Option> options)
        {
            var tile = Box(cell).Fill(Panel).Round(Radius("lg")).Pad(12).Border(2, White(0.08f)).BorderBottom(5, White(0.08f));
            tile.style.flexGrow = 1;
            var head = Row(tile, Align.Center);
            var badge = Box(head).Size(30, 30).Round(9).Fill(color).Center();
            Icon(badge, icon, 18, Ink);
            Text(head, title, 14, 900, null, false, false).Flex();
            if (value != null) Text(head, value, 18, 900, color, false, false);
            head.Gap(8);
            var bar = Row(tile).Fill(BgAlt).Round(12).Pad(3).Top(10);
            foreach (var option in options)
            {
                var chosen = option;
                var segment = Box(bar).Round(9).Center().Button(chosen.Key, () =>
                {
                    chosen.Pick();
                    menu.Redraw();
                });
                segment.Flex();
                segment.style.minHeight = 34;
                if (chosen.Active) segment.Fill(chosen.On ?? color);
                Text(segment, chosen.Label, 13, 800, chosen.Active ? Ink : Dim, true, false);
            }
            bar.Gap(3);
        }

        void Start()
        {
            // The status may have changed since the screen was drawn.
            if (Knockout && Status() != "live") menu.Toast("The tournament is not live right now", false);
            else start();
        }
    }
}
