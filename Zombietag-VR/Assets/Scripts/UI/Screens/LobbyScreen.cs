// The desktop lobby of the regular game (src/screens/LobbyScreen.tsx): the map and who is playing on one side, the
// match setup on the other. The VR version has only the tournament lobby against bots so far; the classic settings and
// online rooms are not there yet.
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
    public sealed class LobbyScreen
    {
        static readonly string[] Difficulties = { "easy", "normal", "hard" };
        static readonly string[] DifficultyTitles = { "Easy", "Normal", "Hard" };

        readonly IMenu menu;
        readonly Action start;
        string drawnStatus;

        public readonly string TournamentId, MapId;
        public string Difficulty { get; private set; } = "normal";

        public LobbyScreen(IMenu menu, string tournamentId, string mapId, Action start)
        {
            this.menu = menu;
            TournamentId = tournamentId;
            MapId = mapId;
            this.start = start;
        }

        Tournament Tournament => ProfileStore.Tournaments.ById(TournamentId, ProfileStore.Now);

        string Status()
        {
            var t = Tournament;
            return t == null ? "ended" : Logic.Tournaments.Status(t, ProfileStore.Now);
        }

        /** The tournament can start or end while the player waits here. */
        public void Tick()
        {
            if (drawnStatus != null && Status() != drawnStatus) menu.Redraw();
        }

        public void Build(VisualElement content, Action back)
        {
            Shell.Header(content, "Lobby · Tournament", back);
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

            DifficultyTile(column);
            Box(column).Flex();
            drawnStatus = Status();
            PushButton(column, "Start match", "Start match", Look.Primary, drawnStatus == "live" ? Start : (Action)null,
                lead: face => Glyph(face, "▶️", 18, Ink));
        }

        void DifficultyTile(VisualElement column)
        {
            var tile = Box(column).Fill(Panel).Round(Radius("lg")).Pad(12).Border(2, White(0.08f)).BorderBottom(5, White(0.08f)).Top(12);
            var head = Row(tile, Align.Center);
            var badge = Box(head).Size(30, 30).Round(9).Fill(Toxic).Center();
            Icon(badge, "speedometer", 18, Ink);
            Text(head, "Difficulty", 14, 900).Flex();
            head.Gap(8);
            var bar = Row(tile).Fill(BgAlt).Round(12).Pad(3).Top(10);
            for (var i = 0; i < Difficulties.Length; i++)
            {
                var id = Difficulties[i];
                var on = id == Difficulty;
                var segment = Box(bar).Round(9).Center().Button("difficulty/" + id, () =>
                {
                    Difficulty = id;
                    menu.Redraw();
                });
                segment.Flex();
                segment.style.minHeight = 34;
                if (on) segment.Fill(id == "hard" ? Blood : Toxic);
                Text(segment, DifficultyTitles[i], 13, 800, on ? Ink : Dim, true, false);
            }
            bar.Gap(3);
        }

        void Start()
        {
            // The status may have changed since the screen was drawn.
            if (Status() != "live") menu.Toast("The tournament is not live right now", false);
            else start();
        }
    }
}
