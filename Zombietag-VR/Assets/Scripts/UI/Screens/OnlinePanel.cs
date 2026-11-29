// The "Online" tab of the lobby (OnlineLobby of src/screens/LobbyScreen.tsx): open rooms, friends, creating and joining a
// room, and the room itself. VR rooms only (`vrRooms`).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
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
    public sealed class OnlinePanel
    {
        public const string JoinField = "join", FriendField = "friend";
        const string NoRooms = "No one is waiting right now. Tap \"Find a match\" to open a room!";

        readonly IMenu menu;
        readonly string mode, tournamentId, mapId;
        /** Called with the room once its match starts. */
        readonly Action<JObject> playing;
        /** False once the player left the lobby: late answers from the server are dropped. */
        bool open = true, leavingToGame, busy, autoStarting;
        string code, joinCode = "", friendName = "", roomTab = "players", drawn;
        JObject room;
        List<JObject> openRooms;
        List<FriendMatch> matches = new List<FriendMatch>();
        IDisposable subscription;
        // The first snapshot may still hold the previous match: never jump into that one.
        bool seenFirst;
        double? ignoreStart;
        double nextSecond, nextBeat;
        float browseScroll, roomScroll;
        Label typing;

        /** The field being typed in, or null. */
        public string Editing { get; private set; }

        public OnlinePanel(IMenu menu, string tournamentId, string mapId, Action<JObject> playing)
        {
            this.menu = menu;
            this.tournamentId = tournamentId;
            this.mapId = mapId;
            this.playing = playing;
            mode = tournamentId != null ? "tournament" : "classic";
            LoadOpen();
        }

        bool Knockout => mode == "tournament";
        static string Uid => (string)ProfileStore.Current["uid"];
        static int KnockoutSize => (int)Settings.Data.Num("KNOCKOUT_SIZE");
        int Capacity => RoomService.Rules.Capacity(mode);
        Tournament Tournament => Knockout ? ProfileStore.Tournaments.ById(tournamentId, ProfileStore.Now) : null;

        static string Clock(double ms)
        {
            var seconds = Math.Max(0, (int)Math.Ceiling(ms / 1000));
            return $"{seconds / 60}:{seconds % 60:00}";
        }

        // ---- typing ----

        public string Value => Editing == JoinField ? joinCode : Editing == FriendField ? friendName : null;

        public int MaxLength => Editing == JoinField ? RoomService.Rules.CodeLength : 30;

        void Edit(string field)
        {
            Editing = field;
            menu.Redraw();
        }

        public void Type(string text)
        {
            if (Editing == null) return;
            var next = Editing == JoinField ? text.ToUpperInvariant() : text;
            if (next.Length > MaxLength) next = next.Substring(0, MaxLength);
            if (next == Value) return;
            if (Editing == JoinField) joinCode = next;
            else friendName = next;
            if (typing != null) typing.text = next + "|";
        }

        public void Done()
        {
            var field = Editing;
            Editing = null;
            menu.Redraw();
            if (field == FriendField) SearchFriend();
            else if (field == JoinField) Join(joinCode);
        }

        public void Stop()
        {
            Editing = null;
            menu.Redraw();
        }

        // ---- rooms ----

        async void LoadOpen()
        {
            List<JObject> found;
            try
            {
                found = await RoomService.ListOpen();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Online] " + e.Message);
                found = new List<JObject>();
            }
            if (!open) return;
            openRooms = found;
            if (code == null) menu.Redraw();
        }

        /** Creates or joins a room and goes into it. */
        async void Enter(Func<Task<string>> get, string fail)
        {
            if (busy) return;
            busy = true;
            menu.Redraw();
            try
            {
                var entered = await get();
                if (!open)
                {
                    // The player left the lobby meanwhile.
                    Send(RoomService.Leave(entered, Uid));
                    return;
                }
                Watch(entered);
            }
            catch (RoomError e)
            {
                if (open) menu.Toast(e.Message, false);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Online] " + e.Message);
                if (open) menu.Toast(fail, false);
            }
            finally
            {
                busy = false;
                if (open) menu.Redraw();
            }
        }

        static async void Send(Task task)
        {
            try
            {
                await task;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Online] " + e.Message);
            }
        }

        void Watch(string entered)
        {
            subscription?.Dispose();
            code = entered;
            room = null;
            drawn = null;
            roomTab = "players";
            seenFirst = false;
            autoStarting = false;
            Editing = null;
            nextBeat = 0;
            subscription = RoomService.Subscribe(entered, value =>
            {
                if (open && code == entered) Changed(value);
            });
        }

        void Forget()
        {
            subscription?.Dispose();
            subscription = null;
            code = null;
            room = null;
            openRooms = null;
            LoadOpen();
        }

        async void Rejoin(string at)
        {
            try
            {
                await RoomService.Join(at, ProfileStore.Current);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Online] " + e.Message);
                if (!open || code != at) return;
                Forget();
                menu.Redraw();
            }
        }

        void Changed(JObject value)
        {
            if (value == null)
            {
                menu.Toast("The room was closed", false);
                Forget();
                menu.Redraw();
                return;
            }
            // Removed from the room (or our join was lost): rejoin if it is still open.
            if (RoomRules.Players(value)[Uid] == null && (string)value["status"] == "lobby") Rejoin(code);
            var startedAt = value["match"]?["startedAt"];
            var started = startedAt != null && (startedAt.Type == JTokenType.Integer || startedAt.Type == JTokenType.Float)
                ? (double?)startedAt : null;
            if (!seenFirst)
            {
                seenFirst = true;
                ignoreStart = started;
                if ((string)value["hostId"] == Uid && (string)value["status"] != "lobby") Send(RoomService.BackToLobby(code));
            }
            // The match is over and the room is now this player's to run (they hosted it, or took over from who did).
            else if ((string)value["hostId"] == Uid && (string)value["status"] == "ended" && (string)room?["status"] != "ended")
                Send(RoomService.BackToLobby(code));
            room = value;
            if ((string)value["status"] == "playing" && started != null && started != ignoreStart && !leavingToGame)
                playing?.Invoke(value);
            // The signatures of the players change all the time; the page is built again only when something shown did.
            var shown = (JObject)value.DeepClone();
            foreach (var player in RoomRules.Players(shown).Properties()) (player.Value as JObject)?.Remove("seen");
            var next = shown.ToString(Newtonsoft.Json.Formatting.None);
            if (next == drawn) return;
            drawn = next;
            menu.Redraw();
        }

        public void Tick()
        {
            var now = ProfileStore.Now;
            if (code != null && room != null && now >= nextBeat)
            {
                nextBeat = now + RoomService.Rules.HeartbeatMs;
                Send(RoomService.Heartbeat(code, room, Uid));
            }
            if (now < nextSecond) return;
            nextSecond = now + 1000;
            AutoStart();
            // Countdowns of the tournament groups.
            if (Knockout && Editing == null && (code == null || (bool?)room?["public"] == true)) menu.Redraw();
        }

        /** An open room starts by itself once it is full or its join time is over. The host's device starts it. */
        async void AutoStart()
        {
            if (autoStarting || room == null || (bool?)room["public"] != true || (string)room["status"] != "lobby") return;
            if ((string)room["hostId"] != Uid) return;
            var full = RoomRules.Players(room).Count >= Capacity;
            var closed = (double?)room["joinUntil"] is double until && RoomService.Now >= until;
            if (!full && !closed) return;
            autoStarting = true;
            if (!await StartMatch()) autoStarting = false;
        }

        /** Leaving the lobby (but not for the match) takes the player out of the room. */
        public void Close()
        {
            if (!open) return;
            open = false;
            Editing = null;
            subscription?.Dispose();
            subscription = null;
            if (code != null && !leavingToGame) Send(RoomService.Leave(code, Uid));
        }

        /** Back in the room after its match. */
        public void Return(string at) => Watch(at);

        /** The room goes on without this screen: the player is heading into its match. */
        public void Keep() => leavingToGame = true;

        void PlayOpen()
        {
            if (!Knockout)
            {
                Enter(() => RoomService.QuickJoin(ProfileStore.Current, new RoomOptions { MapId = mapId, Mode = mode }),
                    "Could not join a room");
                return;
            }
            // Players who join in the same minute play the same run together.
            var t = Tournament;
            var group = t == null ? null : ProfileStore.Tournaments.OpenGroup(t, ProfileStore.Now);
            if (group == null)
            {
                var upcoming = t == null ? null : ProfileStore.Tournaments.NextGroup(t, ProfileStore.Now);
                menu.Toast(upcoming != null
                    ? $"The next group opens in {Clock(upcoming.Value.StartsAt - ProfileStore.Now)}"
                    : "No more groups in this tournament", false);
                return;
            }
            Enter(() => RoomService.QuickJoin(ProfileStore.Current, new RoomOptions
            {
                MapId = mapId, Mode = mode, TournamentId = tournamentId, Group = group.Value.Index, JoinUntil = group.Value.JoinEndsAt,
            }), "Could not join a room");
        }

        void Create() => Enter(() => RoomService.Create(ProfileStore.Current, new RoomOptions
        {
            MapId = mapId, BotCount = 5, Difficulty = "normal", Mode = mode, TournamentId = tournamentId,
        }), "Could not create the room");

        void Join(string roomCode)
        {
            if ((roomCode ?? "").Trim().Length < RoomService.Rules.CodeLength) return;
            Enter(() => RoomService.Join(roomCode, ProfileStore.Current), "Could not join");
        }

        void Leave()
        {
            if (code != null) Send(RoomService.Leave(code, Uid));
            Forget();
            menu.Redraw();
        }

        // ---- friends ----

        static IEnumerable<JToken> Friends => (ProfileStore.Current["friends"] as JArray) ?? new JArray();

        void SaveFriends(IEnumerable<JToken> list)
        {
            var next = (JObject)ProfileStore.Current.DeepClone();
            next["friends"] = new JArray(list.Select(f => f.DeepClone()));
            ProfileStore.Save(next);
        }

        void AddFriend(FriendMatch f)
        {
            SaveFriends(Friends.Where(x => (string)x["uid"] != f.Uid).Append(new JObject { ["uid"] = f.Uid, ["name"] = f.Name }));
            friendName = "";
            matches = new List<FriendMatch>();
            menu.Toast("Friend added", true);
            menu.Redraw();
        }

        void RemoveFriend(string uid)
        {
            SaveFriends(Friends.Where(x => (string)x["uid"] != uid));
            menu.Redraw();
        }

        async void SearchFriend()
        {
            var name = friendName.Trim();
            if (name.Length == 0 || busy) return;
            Editing = null;
            if (string.Equals(name, ProfileStore.Name.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                menu.Toast("That is your own username", false);
                return;
            }
            busy = true;
            menu.Redraw();
            try
            {
                var found = (await FriendService.Find(name, Uid)).Where(m => Friends.All(f => (string)f["uid"] != m.Uid)).ToList();
                if (!open) return;
                if (found.Count == 0) menu.Toast("No player found with that username", false);
                else if (found.Count == 1) AddFriend(found[0]);
                else matches = found;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Online] " + e.Message);
                if (open) menu.Toast("Could not search right now", false);
            }
            finally
            {
                busy = false;
                if (open) menu.Redraw();
            }
        }

        // ---- the page ----

        /** `left` already holds the tabs; `summary` draws the map card of the lobby under them. */
        public void Build(VisualElement left, VisualElement right, Action<VisualElement> summary)
        {
            typing = null;
            if (code == null)
            {
                summary(Box(left));
                left.Gap(10);
                Browse(right);
            }
            else if (room == null)
            {
                summary(Box(left));
                left.Gap(10);
                Text(right, "Loading...", 14, 700, Dim, true).Top(30);
            }
            else
            {
                Room(left, right);
                left.Gap(10);
            }
        }

        static VisualElement Title(VisualElement card, string text)
        {
            Text(card, text, 16, 900);
            return card;
        }

        static VisualElement Small(VisualElement parent, string key, string title, Look look, Action run) =>
            PushButton(parent, key, title, look, run, true);

        void Input(VisualElement row, string field, string placeholder)
        {
            var on = Editing == field;
            var value = field == JoinField ? joinCode : friendName;
            var box = Box(row).Fill(BgAlt).Round(Radius("sm")).Border(2, on ? Toxic : White(0.12f)).Pad(12, 0)
                .Button("field/" + field, () => Edit(field));
            box.Flex();
            box.style.minHeight = 40;
            box.style.justifyContent = Justify.Center;
            var code_ = field == JoinField;
            var label = Raw(box, on ? value + "|" : value.Length > 0 ? value : code_ ? "ABCDE" : T(placeholder), code_ ? 18 : 16,
                400, on || value.Length > 0 ? Main : Muted, code_, false);
            if (code_)
            {
                label.style.letterSpacing = 4;
                label.languageDirection = LanguageDirection.LTR;
            }
            if (on) typing = label;
        }

        void Browse(VisualElement right)
        {
            var scroller = new Scroller(right, browseScroll, v => browseScroll = v);
            var column = scroller.Content;
            RoomsCard(column);
            FriendsCard(column);
            CreateCard(column);
            JoinCard(column);
            column.Gap(8);
        }

        void RoomsCard(VisualElement column)
        {
            var card = Card(column);
            var head = Row(card, Align.Center);
            head.style.justifyContent = Justify.SpaceBetween;
            Text(head, "Open rooms", 16, 900);
            var refresh = Box(head).Size(32, 32).Center().Button("online/refresh", LoadOpen);
            Icon(refresh, "refresh", 20, Main);

            if (Knockout)
            {
                var t = Tournament;
                var groups = ProfileStore.Tournaments.Groups;
                var seconds = 60;
                if (t != null)
                {
                    var first = ProfileStore.Tournaments.Group(t, 0);
                    seconds = (int)Math.Round((first.JoinEndsAt - first.StartsAt) / 1000);
                }
                Text(card, $"Each tournament has {groups} start groups. A group opens for {seconds} seconds, then it starts and everyone who joined plays the same run together.", 14, 400, Dim);
                var openNow = t == null ? null : ProfileStore.Tournaments.OpenGroup(t, ProfileStore.Now);
                var upcoming = t == null || openNow != null ? null : ProfileStore.Tournaments.NextGroup(t, ProfileStore.Now);
                var line = openNow != null
                    ? $"Group {openNow.Value.Index + 1} of {groups} is open · {Clock(openNow.Value.JoinEndsAt - ProfileStore.Now)} left to join"
                    : upcoming != null
                        ? $"The next group opens in {Clock(upcoming.Value.StartsAt - ProfileStore.Now)}"
                        : "No more groups in this tournament";
                Text(card, line, 14, 800, Gold, true).Top(4);
            }
            else Text(card, $"Open rooms are made automatically. The match starts when {Capacity} players are in.", 14, 400, Dim);

            PushButton(card, "Find a match", "Find a match", Look.Primary, busy ? (Action)null : PlayOpen,
                lead: face => Glyph(face, "🎮", 18, Ink)).Top(10);

            var list = Box(card).Top(8);
            var waiting = openRooms?.Where(r => RoomService.Rules.IsJoinableOpen(r, RoomService.Now)).ToList();
            if (waiting == null) Text(list, "Loading...", 14, 400, Dim, true);
            else if (waiting.Count == 0) Text(list, NoRooms, 14, 400, Dim);
            else
            {
                var grid = WrapGrid(list, 12);
                foreach (var r in waiting) OpenRoom(Cell(grid, 220, 220, 12), r);
            }
        }

        static VisualElement Entry(VisualElement parent)
        {
            var row = Row(parent, Align.Center).Fill(BgAlt).Round(Radius("md")).Pad(8).Border(1, Line);
            row.style.minHeight = 56;
            return row;
        }

        static string MapName(JToken mapIdOfRoom)
        {
            var id = (string)mapIdOfRoom;
            var map = MapSelectScreen.Maps.FirstOrDefault(m => (string)m["id"] == id);
            return map == null ? id : T((string)map["name"]);
        }

        void OpenRoom(VisualElement cell, JObject r)
        {
            var roomCode = (string)r["code"];
            var row = Entry(cell).Button("room/" + roomCode, () => Join(roomCode));
            var count = Raw(row, $"{RoomRules.Players(r).Count}/{RoomService.Rules.Capacity((string)r["mode"])}", 15, 900, Toxic, false, false);
            count.style.minWidth = 40;
            var info = Box(row);
            info.Flex();
            var host = (string)RoomRules.Players(r)[(string)r["hostId"]]?["name"] ?? T("Room");
            Raw(info, host + " · " + MapName(r["mapId"]), 14, 800, Main, false, false);
            var tag = Raw(info, (string)r["mode"] == "tournament" ? roomCode + " · " + T("Tournament") : roomCode, 12, 400, Dim, false, false);
            tag.style.letterSpacing = 2;
            row.Gap(10);
        }

        void FriendsCard(VisualElement column)
        {
            var card = Title(Card(column), "Friends");
            Text(card, "Type a friend's username to add them. When they wait in a room, you can join them with one tap.", 14, 400, Dim);
            var row = Row(card, Align.Center).Top(8);
            // The page is not drawn again for every letter, so the button must work while the name is being typed.
            var empty = Editing != FriendField && friendName.Trim().Length == 0;
            Small(row, "online/add", "Add", Look.Blue, busy || empty ? (Action)null : SearchFriend);
            Input(row, FriendField, "Username");
            row.Gap(8);

            if (matches.Count > 0)
            {
                var found = Box(card).Top(8);
                Text(found, "Several players have this username. Pick yours:", 14, 400, Dim);
                foreach (var match in matches)
                {
                    var picked = match;
                    var line = Entry(found).Button("match/" + picked.Uid, () => AddFriend(picked));
                    Raw(line, picked.Xp + " XP", 15, 900, Toxic, false, false).style.minWidth = 40;
                    Raw(line, picked.Name, 14, 800, Main, false, false).Flex();
                    line.Gap(10);
                }
                found.Gap(8);
            }

            var list = Box(card).Top(8);
            var friends = Friends.ToList();
            if (friends.Count == 0) Text(list, "No friends yet.", 14, 400, Dim);
            foreach (var friend in friends)
            {
                var uid = (string)friend["uid"];
                var there = openRooms?.FirstOrDefault(r => RoomRules.Players(r)[uid] != null && (string)r["status"] == "lobby");
                var line = Entry(list);
                var remove = Box(line).Size(30, 30).Center().Button("unfriend/" + uid, () => RemoveFriend(uid));
                Icon(remove, "close", 18, Muted);
                var info = Box(line);
                info.Flex();
                Raw(info, (string)friend["name"], 14, 800, Main, false, false);
                Text(info, there != null ? "Waiting in a room" : "Not in a room", 12, 400, there != null ? Toxic : Dim, false, false);
                if (there != null)
                {
                    var theirs = (string)there["code"];
                    Small(line, "join/" + uid, "Join", Look.Blue, busy ? (Action)null : () => Join(theirs));
                }
                line.Gap(10);
            }
            list.Gap(8);
        }

        void CreateCard(VisualElement column)
        {
            var card = Title(Card(column), "Create a new room");
            Text(card, $"Friends join with a 5-letter code. Up to {Capacity} players; bots fill empty spots.", 14, 400, Dim);
            PushButton(card, "Create room", "Create room", Look.Primary, busy ? (Action)null : Create,
                lead: face => Glyph(face, "➕", 18, Ink)).Top(10);
        }

        void JoinCard(VisualElement column)
        {
            var card = Title(Card(column), "Join with a code");
            var row = Row(card, Align.Center).Top(8);
            Small(row, "online/join", "Join", Look.Blue, busy ? (Action)null : () => Join(joinCode));
            Input(row, JoinField, "ABCDE");
            row.Gap(8);
        }

        // ---- inside a room ----

        /** Who takes part in the next run and how many bots join them. */
        sealed class Party
        {
            public List<JProperty> Players, InRun;
            public List<string> Alive;
            public int Bots;
        }

        Party Lineup()
        {
            var players = RoomRules.Players(room).Properties()
                .OrderBy(p => (double?)p.Value["joinedAt"] ?? 0).ThenBy(p => p.Name, StringComparer.Ordinal).ToList();
            var alive = (room["knockout"]?["alive"] as JArray)?.Select(a => (string)a).ToList();
            if (alive != null && alive.Count == 0) alive = null;
            // Between knockout rounds only the players still in take part.
            var inRun = alive != null ? players.Where(p => alive.Contains(p.Name)).ToList() : players.Take(Capacity).ToList();
            var botMap = room["knockout"]?["bots"] as JObject;
            var bots = alive != null ? botMap?.Properties().Count(b => alive.Contains(b.Name)) ?? 0
                : (bool?)room["public"] == true && !Knockout ? 0
                : Knockout ? KnockoutSize - inRun.Count
                : Math.Min((int?)room["botCount"] ?? 0, RoomService.Rules.MaxPlayers - players.Count);
            return new Party { Players = players, InRun = inRun, Alive = alive, Bots = Math.Max(0, bots) };
        }

        LobbySetup Setup()
        {
            var json = (JObject)Settings.Data.Constants["DEFAULT_RULES"].DeepClone();
            if (room["rules"] is JObject chosen) json.Merge(chosen);
            return new LobbySetup
            {
                BotCount = (int?)room["botCount"] ?? 0,
                Difficulty = (string)room["difficulty"] ?? "normal",
                Minutes = (int)(((double?)room["durationSec"] ?? Settings.Data.Num("CLASSIC_DURATION_SEC")) / 60),
                Rules = MatchRules.From(json),
            };
        }

        void Room(VisualElement left, VisualElement right)
        {
            var line = Lineup();
            var uid = Uid;
            var host = (string)room["hostId"] == uid;
            var open_ = (bool?)room["public"] == true;
            var out_ = RoomRules.KnockedOut(room, uid);
            var hasSettings = !open_ && (host || !Knockout);

            var card = Card(left);
            card.Border(2, Toxic);
            card.style.alignItems = Align.Center;
            Text(card, "Room code", 14, 400, Dim);
            var big = Raw(card, code, 40, 900, Toxic, true, false);
            big.style.letterSpacing = 8;
            big.style.overflow = Overflow.Visible;
            big.languageDirection = LanguageDirection.LTR;
            Raw(card, T($"{line.InRun.Count} players · {line.Bots} bots · {MapName(room["mapId"])}"), 14, 400, Dim, true);
            if (Knockout)
            {
                var name = Logic.Tournaments.RoundName(line.InRun.Count + line.Bots);
                var minutes = Settings.Data.Num("TOURNAMENT_ROUND_SEC") / 60;
                Raw(card, T($"{T(name)} · {minutes} min · half zombies, half survivors"), 14, 800, Gold, true).Top(4);
            }
            Box(left).Flex();
            PushButton(left, "Leave room", "Leave room", Look.Danger, Leave, true, lead: face => Glyph(face, "🚪", 14, Ink));

            if (out_)
            {
                var gone = Title(Card(right), "You are out of the tournament");
                gone.Border(2, Blood);
                Text(gone, "Your team lost the last round. You already got your prize. You can leave the room or wait for the tournament to end.", 14, 400, Dim);
            }
            if (hasSettings && !out_)
                Tabs(right, "room", new[] { "players", "settings" }, new[] { T("Players"), T("Settings") }, roomTab, tab =>
                {
                    roomTab = tab;
                    menu.Redraw();
                }, Toxic).Bottom(8);

            var scroller = new Scroller(right, roomScroll, v => roomScroll = v);
            var panel = scroller.Content;
            if (hasSettings && roomTab == "settings" && !out_)
            {
                if (host) HostSettings(panel);
                else RulesCard(panel);
            }
            else Grid(panel, line);

            if (!out_) Footer(right, line, host, open_);
        }

        void HostSettings(VisualElement panel)
        {
            var setup = Setup();
            var at = code;
            LobbySetup.Tiles(menu, panel, setup, Knockout, "Bot level", () =>
            {
                var patch = new JObject { ["difficulty"] = setup.Difficulty };
                if (!Knockout)
                {
                    patch["botCount"] = setup.BotCount;
                    patch["durationSec"] = setup.Minutes * 60;
                    patch["rules"] = setup.Rules.ToJson();
                }
                // Shown at once; the room confirms it a moment later.
                if (room != null) room.Merge(patch);
                Send(RoomService.UpdateSettings(at, patch));
            });
        }

        void RulesCard(VisualElement panel)
        {
            var setup = Setup();
            var rules = setup.Rules;
            var card = Title(Card(panel), "Match rules");
            var speed = rules.ZombieSpeed > 1 ? "fast zombies" : rules.ZombieSpeed < 1 ? "slow zombies" : "normal zombies";
            var parts = new List<string>
            {
                T($"{setup.Minutes} min"),
                rules.Zombies > 0 ? T($"{rules.Zombies} starting zombies") : T("auto zombies"),
                T($"release after {rules.ReleaseDelaySec}s"),
                T(speed),
                T($"{rules.Doctors} doctors"),
            };
            if (rules.FastAbilities) parts.Add(T("fast abilities"));
            Raw(card, string.Join(" · ", parts), 14, 400, Dim).Top(4);
        }

        void Grid(VisualElement panel, Party line)
        {
            var grid = WrapGrid(panel, 12);
            var uid = Uid;
            foreach (var player in line.Players)
            {
                var data = player.Value;
                var slot = Slot(Cell(grid, 220, 220, 12));
                var worn = (string)data["outfit"];
                var outfit = Settings.Data.Outfits["outfits"].FirstOrDefault(o => (string)o["id"] == worn);
                var skin = data["skin"] ?? Settings.Data.Skins["skins"][0];
                Drawings.Character(slot, skin, 40, (string)outfit?["emoji"]);
                var info = Box(slot);
                info.Flex();
                var name = (string)data["name"] ?? "";
                Raw(info, player.Name == uid ? name + T(" (you)") : name, 14, 800, Main, false, false);
                var isOut = line.Alive != null && !line.Alive.Contains(player.Name);
                var isHost = player.Name == (string)room["hostId"];
                var ready = (bool?)data["ready"] == true;
                var status = isOut ? "Out" : isHost ? "Host" : ready ? "Ready" : "… Waiting";
                Text(info, status, 12, 800, isHost ? Gold : ready ? Toxic : Muted, false, false);
                slot.Gap(10);
                if (isOut) slot.style.opacity = 0.4f;
            }
            for (var i = 0; i < line.Bots; i++)
            {
                var slot = Slot(Cell(grid, 220, 220, 12));
                var badge = Box(slot).Size(40, 40).Center();
                Icon(badge, "robot-outline", 24, Muted);
                Text(slot, "Bot", 14, 800, Main, false, false);
                slot.Gap(10);
                slot.style.opacity = 0.55f;
            }
        }

        static VisualElement Slot(VisualElement cell)
        {
            var slot = Row(cell, Align.Center).Fill(Panel).Round(Radius("md")).Pad(8).Border(1, Line);
            slot.style.minHeight = 84;
            return slot;
        }

        void Footer(VisualElement right, Party line, bool host, bool openRoom)
        {
            var uid = Uid;
            if (openRoom)
            {
                var title = (double?)room["joinUntil"] is double until
                    ? $"Starts in {Clock(until - RoomService.Now)} · {line.Players.Count}/{Capacity} players"
                    : $"Waiting for players {line.Players.Count}/{Capacity}";
                PushButton(right, "room/waiting", title, Look.Primary, null, lead: face => Glyph(face, "⏳", 18, Ink)).Top(8);
            }
            else if (host)
            {
                var ready = line.InRun.Where(p => p.Name != (string)room["hostId"]).All(p => (bool?)p.Value["ready"] == true);
                PushButton(right, "Start match", ready ? "Start match" : "Waiting for everyone to be ready", Look.Primary,
                    ready && !busy ? () => _ = StartMatch() : (Action)null, lead: face => Glyph(face, "▶️", 18, Ink)).Top(8);
            }
            else
            {
                var ready = (bool?)RoomRules.Players(room)[uid]?["ready"] == true;
                var at = code;
                PushButton(right, "room/ready", ready ? "Not ready" : "I am ready!", ready ? Look.Dark : Look.Primary,
                    () => Send(RoomService.SetReady(at, uid, !ready)), lead: face => Glyph(face, ready ? "✋" : "✅", 18, ready ? Main : Ink)).Top(8);
            }
        }

        /** Host only: deals the roles and the bots and starts the match for everyone in the room. */
        async Task<bool> StartMatch()
        {
            if (room == null || busy) return false;
            var line = Lineup();
            if (line.InRun.Count + line.Bots < 2)
            {
                menu.Toast("Need at least 2 participants (players or bots)", false);
                return false;
            }
            var seed = UnityEngine.Random.Range(0, 1_000_000_000);
            var rng = JsMath.Mulberry32(seed);
            var bots = new JObject();
            if (line.Alive != null)
            {
                foreach (var bot in (room["knockout"]?["bots"] as JObject ?? new JObject()).Properties())
                    if (line.Alive.Contains(bot.Name)) bots[bot.Name] = bot.Value.DeepClone();
            }
            else
            {
                var rules = new Core.Rules(Settings.Data);
                var taken = line.Players.Select(p => (string)p.Value["name"]).ToList();
                foreach (var bot in MatchSetup.MakeBots(rules, line.Bots, rng, taken))
                    bots[bot.Id] = new JObject
                    {
                        ["name"] = bot.Name,
                        ["skin"] = Settings.Data.Skins["skins"].First(s => (string)s["id"] == bot.SkinId).DeepClone(),
                    };
            }
            var ids = line.InRun.Select(p => p.Name).Concat(bots.Properties().Select(b => b.Name)).ToList();
            var setup = Setup();
            var roles = Knockout ? MatchSetup.KnockoutRoles(ids, rng) : GameEngine.AssignRoles(ids, rng, setup.Rules.Zombies);
            var match = new JObject
            {
                ["seed"] = seed,
                ["roles"] = new JObject(roles.Select(r => new JProperty(r.Key, r.Value == Role.Zombie ? "zombie" : "survivor"))),
                ["bots"] = bots,
                ["durationSec"] = Knockout ? Settings.Data.Num("TOURNAMENT_ROUND_SEC") : setup.Minutes * 60,
                ["rules"] = Knockout ? null : (JToken)setup.Rules.ToJson(),
            };
            try
            {
                await RoomService.Start(code, match);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Online] " + e.Message);
                if (open) menu.Toast("Could not start", false);
                return false;
            }
        }
    }
}
