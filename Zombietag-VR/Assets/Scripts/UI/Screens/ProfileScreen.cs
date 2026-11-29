// The desktop profile of the regular game (src/screens/ProfileScreen.tsx): the player on one side; statistics,
// achievements and equipped abilities on the other.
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
    public sealed class ProfileScreen
    {
        public const int NameLength = 16;

        static readonly string[] TabIds = { "stats", "achievements", "loadout" };
        static readonly string[] TabTitles = { "Stats", "Achievements", "Abilities" };

        static readonly (string Stat, string Title, string Icon)[] StatRows =
        {
            ("matchesPlayed", "Matches", "gamepad-variant-outline"), ("wins", "Wins", "trophy-outline"),
            ("survivorWins", "Survivor wins", "shield-account-outline"), ("zombieWins", "Zombie wins", "skull-outline"),
            ("infections", "Infections", "biohazard"), ("tasksCompleted", "Tasks", "wrench-outline"),
            ("secondsSurvived", "Time survived", "timer-outline"), ("abilitiesUsed", "Abilities used", "lightning-bolt-outline"),
            ("obstacleRuns", "Obstacle runs", "flag-checkered"), ("obstacleGolds", "Gold medals", "medal"),
            ("tournamentMatches", "Tournament matches", "podium"), ("skinsCreated", "Skins designed", "palette-outline"),
            ("mapsCreated", "Maps created", "map-outline"),
        };

        readonly IMenu menu;
        string tab = "stats";
        int page, survivorPage, zombiePage;
        Label nameLabel;

        /** The name being typed, or null when the name is not being edited. */
        public string Editing { get; private set; }

        public ProfileScreen(IMenu menu) => this.menu = menu;

        static JObject Me => ProfileStore.Current;

        // ---- the name ----

        public void StartEditing()
        {
            Editing = (string)Me["displayName"] ?? "";
            menu.Redraw();
        }

        public void CancelEditing()
        {
            Editing = null;
            menu.Redraw();
        }

        /** Replaces the typed name; the field is updated in place. */
        public void Type(string text)
        {
            if (Editing == null) return;
            Editing = text.Length > NameLength ? text.Substring(0, NameLength) : text;
            if (nameLabel != null) nameLabel.text = Editing + "|";
        }

        public void SaveName()
        {
            if (Editing == null) return;
            var name = Editing.Trim();
            if (name.Length < 2)
            {
                menu.Toast("Name is too short", false);
                return;
            }
            var next = (JObject)Me.DeepClone();
            next["displayName"] = name;
            ProfileStore.Save(next);
            Editing = null;
            menu.Toast("Name updated", true, "✏️");
            menu.Redraw();
        }

        // ---- the page ----

        public void Build(VisualElement content, Action back)
        {
            Shell.Header(content, "Profile", back);
            var row = Row(content);
            row.Flex();
            Player(row);
            var right = Box(row);
            right.Flex();
            Tabs(right, "tab", TabIds, TabTitles, tab, id =>
            {
                tab = id;
                page = 0;
                menu.Redraw();
            }, Toxic);
            var body = Box(right).Top(14);
            body.Flex();
            if (tab == "achievements") Achievements(body);
            else if (tab == "loadout") Loadout(body);
            else Stats(body);
            row.Gap(24);
        }

        static int Unlocked => Settings.Data.Achievements["achievements"].Count(a => ShopLogic.Has(Me, "achievements", (string)a["id"]));

        void Player(VisualElement parent)
        {
            var left = Box(parent).Size(340, -1);
            var level = Progression.Level(Settings.Data.Rewards, (int)Me["xp"]);
            var hero = Row(left, Align.Center).Fill(Panel).Round(Radius("md")).Pad(14).Border(2, White(0.1f)).BorderBottom(5, Black(0.35f));
            Drawings.Player(hero, Me, 96);
            var words = Box(hero);
            words.Flex();
            nameLabel = null;
            if (Editing != null)
            {
                var edit = Row(words, Align.Center);
                var field = Box(edit).Fill(BgAlt).Round(10).Border(2, Toxic).Pad(8, 6);
                field.Flex();
                nameLabel = Raw(field, Editing + "|", 16, 800, Main, false, false);
                PushButton(edit, "Save", "Save", Look.Primary, SaveName, true);
                edit.Gap(8);
            }
            else
            {
                var name = Box(words).Button("Name", StartEditing);
                Raw(name, ProfileStore.Name, 22, 900, Main, false, false);
            }
            var email = (string)Me["email"];
            if (!string.IsNullOrEmpty(email)) Raw(words, email, 12, 400, Dim, false, false);
            var max = level.Level >= (int)Settings.Data.Rewards["maxLevel"];
            Text(words, $"Level {level.Level}" + (max ? " (max)" : ""), 16, 900, Gold);
            Bar(words, level.Progress, 9, Gold);
            Text(words, max ? "You reached the top level!" : $"{level.Into}/{level.Needed} XP to the next level", 12, 400, Dim);
            words.Gap(3);
            hero.Gap(16);

            var pills = Row(left);
            pills.style.flexWrap = Wrap.Wrap;
            void Fact(string icon, string text, Color color)
            {
                var pill = Pill(pills);
                Icon(pill, icon, 15, color);
                Raw(pill, T(text), 14, 800, color, false, false).style.overflow = Overflow.Visible;
                pill.Gap(6);
            }
            var matches = (int)Me["stats"]["matchesPlayed"];
            var rate = matches > 0 ? Mathf.RoundToInt((int)Me["stats"]["wins"] * 100f / matches) : 0;
            Fact("trophy-award", $"{Unlocked}/{Settings.Data.Achievements["achievements"].Count()}", Purple);
            Fact("chart-line", $"{rate}% wins", Toxic);
            Fact(Account.Online ? "cloud-check-outline" : "cloud-off-outline", Account.Online ? "Cloud synced" : "Local mode",
                Account.Online ? Theme("survivor") : Dim);
            pills.Gap(6);

            if (Unlocked == 0) Text(left, "No badges yet. Play to unlock achievements!", 12, 400, Dim);
            else
            {
                var badges = WrapGrid(left, 8);
                foreach (var a in Settings.Data.Achievements["achievements"].Where(a => ShopLogic.Has(Me, "achievements", (string)a["id"])))
                {
                    var glyph = Glyph(badges, (string)a["badge"], 28, Gold);
                    glyph.style.marginLeft = glyph.style.marginRight = glyph.style.marginTop = glyph.style.marginBottom = 4;
                }
            }
            left.Gap(14);

            Box(left).Flex();
            var actions = Box(left);
            // The skin designer is not in the VR version yet.
            PushButton(actions, "Design a skin", "Design a skin", Look.Dark, null, false, f => Icon(f, "palette-outline", 20, Main));
            PushButton(actions, "Sign out", "Sign out", Look.Danger, menu.SignOut, false, f => Icon(f, "logout", 20, Ink, true));
            actions.Gap(10);
        }

        void Turn(int next)
        {
            page = next;
            menu.Redraw();
        }

        static VisualElement CardIn(VisualElement cell, Color? highlight = null)
        {
            var card = Box(cell).Fill(Panel).Round(Radius("md")).Pad(10).Border(2, highlight ?? White(0.1f)).BorderBottom(5, highlight ?? Black(0.35f));
            card.style.flexGrow = 1;
            card.style.overflow = Overflow.Hidden;
            return card;
        }

        void Stats(VisualElement body)
        {
            Paged(body, StatRows.Length, 2, 5, 100, 17, page, Turn, (cell, i) =>
            {
                var (stat, title, icon) = StatRows[i];
                var value = (int?)Me["stats"][stat] ?? 0;
                var card = CardIn(cell).Center();
                Icon(card, icon, 28, Toxic);
                Raw(card, stat == "secondsSurvived" ? ShopLogic.FormatSeconds(value) : value.ToString(), 22, 900, Main, true, false);
                Text(card, title, 13, 400, Dim, true, false);
                card.Gap(2);
            });
        }

        void Achievements(VisualElement body)
        {
            var all = (JArray)Settings.Data.Achievements["achievements"];
            Paged(body, all.Count, 2, 5, 100, 17, page, Turn, (cell, i) =>
            {
                var a = all[i];
                var done = ShopLogic.Has(Me, "achievements", (string)a["id"]);
                var (value, target) = ProfileStore.Shop.AchievementProgress(Me, a);
                var card = CardIn(cell, done ? Gold : (Color?)null);
                var row = Row(card, Align.Center);
                row.style.flexGrow = 1;
                var badge = Glyph(row, (string)a["badge"], 34, Gold);
                if (!done) badge.style.opacity = 0.35f;
                var words = Box(row);
                words.Flex();
                Text(words, (string)a["title"], 15, 900, Main, false, false);
                Text(words, (string)a["description"], 12, 400, Dim, false, false);
                if (!done) Bar(words, target > 0 ? (double)value / target : 0, 6, Purple);
                words.Gap(3);
                var side = Box(row);
                side.style.alignItems = Rtl ? Align.FlexStart : Align.FlexEnd;
                if (done) Icon(side, "check-circle", 24, Toxic);
                else Raw(side, $"{value}/{target}", 12, 800, Dim, false, false).languageDirection = LanguageDirection.LTR;
                Reward(side, (int)a["coins"], (int)a["medals"]);
                side.Gap(2);
                row.Gap(12);
            });
        }

        static void Reward(VisualElement parent, int coins, int medals)
        {
            var row = Row(parent, Align.Center);
            void Part(string icon, int amount, Color color)
            {
                if (amount <= 0) return;
                var part = Row(row, Align.Center);
                Icon(part, icon, 11, color);
                Raw(part, amount.ToString(), 11, 700, Theme("coin"), false, false).style.overflow = Overflow.Visible;
                part.Gap(2);
            }
            Part("circle-multiple", coins, Theme("coin"));
            Part("medal-outline", medals, Theme("medal"));
            row.Gap(6);
        }

        void Loadout(VisualElement body)
        {
            Text(body, "Selected abilities show up in matches. You can buy more in the shop.", 12, 400, Dim);
            var columns = Row(body).Top(10);
            columns.Flex();
            Role(columns, "survivor", "Survivor", survivorPage, p => survivorPage = p);
            Role(columns, "zombie", "Zombie", zombiePage, p => zombiePage = p);
            columns.Gap(14);
        }

        void Role(VisualElement parent, string role, string title, int shown, Action<int> turn)
        {
            var column = Box(parent);
            column.Flex();
            var max = (int)Settings.Data.Abilities["maxLoadout"];
            Raw(column, $"{T(title)} · {Me["loadout"][role].Count()}/{max}", 16, 900).Bottom(8);
            var owned = Me["ownedAbilities"]
                .Select(id => Settings.Data.Abilities["abilities"].FirstOrDefault(a => (string)a["id"] == (string)id))
                .Where(a => a != null && (string)a["role"] == role)
                .ToList();
            Paged(column, owned.Count, 1, 4, 130, 12, shown, p =>
            {
                turn(p);
                menu.Redraw();
            }, (cell, i) =>
            {
                var a = owned[i];
                var id = (string)a["id"];
                var on = ShopLogic.Has((JObject)Me["loadout"], role, id);
                var card = CardIn(cell, on ? Toxic : (Color?)null).Center().Button("ability/" + id, () =>
                {
                    var result = ProfileStore.Shop.ToggleLoadout(Me, role, id);
                    if (result.Ok) ProfileStore.Save(result.Profile);
                    else menu.Toast(result.Error, false);
                    menu.Redraw();
                });
                var icon = Glyph(card, (string)a["icon"], 34, Main);
                if (!on) icon.style.opacity = 0.35f;
                Text(card, (string)a["name"], 14, 800, Main, true, false);
                Text(card, on ? "Equipped" : "Not equipped", 12, 800, on ? Toxic : Muted, true, false);
                card.Gap(4);
            });
        }
    }
}
