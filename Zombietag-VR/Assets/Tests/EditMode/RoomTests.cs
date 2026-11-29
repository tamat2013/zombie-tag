// Online rooms: the pure rules and the stream, and (when a Firebase emulator with a database is given with
// -zt-firebase <config file>) two players meeting in a VR room, under the repository's own rules.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using ZombieTag.Core;
using ZombieTag.Logic;
using ZombieTag.Services;

namespace ZombieTag.Tests
{
    public class RoomTests
    {
        static RoomRules Rules => RoomService.Rules;

        static JObject Room(string mode, params (string Uid, double Seen)[] players)
        {
            var list = new JObject();
            var joined = 0;
            foreach (var (uid, seen) in players) list[uid] = new JObject { ["name"] = uid, ["seen"] = seen, ["joinedAt"] = joined++ };
            return new JObject
            {
                ["code"] = "ABCDE", ["mode"] = mode, ["status"] = "lobby", ["public"] = true, ["createdAt"] = 1000,
                ["hostId"] = players.Length > 0 ? players[0].Uid : null, ["players"] = list,
            };
        }

        [Test]
        public void VrRoomsAreApartFromTheRegularOnes()
        {
            Assert.AreEqual("vrRooms", Rules.Root);
            Assert.AreEqual(5, Rules.Code(() => 0.999999999).Length);
            Assert.AreEqual("AAAAA", Rules.Code(() => 0));
            Assert.AreEqual(8, Rules.Capacity("tournament"));
        }

        [Test]
        public void JoiningIsRefusedForTheReasonsOfTheRegularGame()
        {
            const double now = 2000;
            var room = Room("classic", ("a", now));
            Assert.IsNull(Rules.JoinError(room, "b", now));
            Assert.AreEqual("Room not found", Rules.JoinError(null, "b", now));
            room["status"] = "playing";
            Assert.AreEqual("The match in this room has already started", Rules.JoinError(room, "b", now));
            room["status"] = "lobby";
            room["joinUntil"] = now - 1;
            Assert.AreEqual("Joining this tournament group has closed", Rules.JoinError(room, "b", now));
            Assert.IsNull(Rules.JoinError(room, "a", now), "Who is inside may come back");
            room["joinUntil"] = null;
            room["knockout"] = new JObject { ["alive"] = new JArray("a") };
            Assert.AreEqual("The tournament in this room is already underway", Rules.JoinError(room, "b", now));
            Assert.IsTrue(RoomRules.KnockedOut(room, "b"));
            Assert.IsFalse(RoomRules.KnockedOut(room, "a"));
            var full = Room("classic", Enumerable.Range(0, Rules.MaxPlayers).Select(i => ("p" + i, now)).ToArray());
            Assert.AreEqual("The room is full", Rules.JoinError(full, "b", now));
        }

        [Test]
        public void SilentPlayersCountAsGone()
        {
            const double now = 1_000_000;
            var room = Room("classic", ("a", now - 60_000), ("b", now - 1000), ("c", now));
            CollectionAssert.AreEqual(new[] { "a" }, Rules.Silent(room, now));
            Assert.AreEqual("b", Rules.Janitor(room, now));
            Assert.AreEqual("b", RoomRules.NextHost(room, new[] { "a" }));
            room["knockout"] = new JObject { ["alive"] = new JArray("c") };
            Assert.AreEqual("c", RoomRules.NextHost(room, new[] { "a" }));
            Assert.IsNull(RoomRules.NextHost(room, new[] { "a", "b", "c" }));
            Assert.IsFalse(Rules.Alive(Room("classic", ("a", 0)), now));
        }

        [Test]
        public void QuickJoinPicksTheFullestRoomOfItsKind()
        {
            const double now = 2000;
            var one = Room("classic", ("a", now));
            var two = Room("classic", ("b", now), ("c", now));
            var cup = Room("tournament", ("d", now), ("e", now), ("f", now));
            var hidden = Room("classic", ("g", now));
            hidden["public"] = null;
            var open = Rules.Open(new JObject { ["a"] = one, ["b"] = two, ["c"] = cup, ["d"] = hidden }, now);
            Assert.AreEqual(4, open.Count, "The list shows private rooms too");
            var picked = Rules.QuickCandidates(open, "classic", null, null, now);
            Assert.AreEqual(2, picked.Count);
            Assert.AreEqual("b", (string)picked[0]["hostId"]);
            Assert.AreEqual(0, Rules.Open(new JObject { ["a"] = one }, now + 3_600_000).Count, "Nobody signs it any more");
        }

        [Test]
        public void TheStreamBuildsTheRoomFromItsEvents()
        {
            var stream = new EventStream();
            var bytes = Encoding.UTF8.GetBytes("event: put\r\ndata: {\"path\":\"/\",\"data\":{\"name\":\"דנה\"}}\r\n\r\nevent: keep-alive\ndata: null\n\n");
            // Cut inside a Hebrew letter and inside a line.
            var cut = Array.IndexOf(bytes, (byte)0xD7) + 1;
            Assert.AreEqual(0, stream.Feed(bytes.Take(cut).ToArray(), cut).Count);
            var rest = bytes.Skip(cut).ToArray();
            var events = stream.Feed(rest, rest.Length);
            CollectionAssert.AreEqual(new[] { "put", "keep-alive" }, events.Select(e => e.Name));
            Assert.AreEqual("דנה", (string)JObject.Parse(events[0].Data)["data"]["name"]);

            var room = EventStream.Apply(null, "put", "/", JObject.Parse(@"{""status"":""lobby"",""players"":{""a"":{""ready"":false}}}"));
            room = EventStream.Apply(room, "patch", "/", JObject.Parse(@"{""status"":""playing"",""players/b"":{""ready"":true}}"));
            room = EventStream.Apply(room, "put", "/players/a/ready", new JValue(true));
            Assert.AreEqual("playing", (string)room["status"]);
            Assert.IsTrue((bool)room["players"]["a"]["ready"]);
            room = EventStream.Apply(room, "put", "/players/a", JValue.CreateNull());
            room = EventStream.Apply(room, "patch", "/players", new JObject { ["b"] = null });
            Assert.IsNull(room["players"]);
            Assert.IsNull(EventStream.Apply(room, "put", "/", JValue.CreateNull()));
        }

        /** Two devices of one room: they spawn the same match and tell each other what happens to their players. */
        [Test]
        public void TwoDevicesPlayTheSameMatch()
        {
            var rules = new Core.Rules(Settings.Data);
            var room = new JObject
            {
                ["code"] = "ABCDE", ["mode"] = "classic", ["mapId"] = "hospital", ["hostId"] = "h", ["status"] = "playing",
                ["players"] = new JObject
                {
                    ["h"] = new JObject { ["name"] = "Dana", ["skin"] = Settings.Data.Skins["skins"][0].DeepClone() },
                    ["g"] = new JObject { ["name"] = "Noa", ["skin"] = Settings.Data.Skins["skins"][0].DeepClone() },
                },
                ["match"] = new JObject
                {
                    ["seed"] = 7, ["startedAt"] = 1_000_000, ["durationSec"] = 300,
                    ["bots"] = new JObject { ["bot-0"] = new JObject { ["name"] = "Bot", ["skin"] = Settings.Data.Skins["skins"][0].DeepClone() } },
                    ["roles"] = new JObject { ["h"] = "zombie", ["g"] = "survivor", ["bot-0"] = "survivor" },
                },
            };
            Assert.IsNull(MatchSetup.Online(rules, room, "stranger"));
            var host = new GameEngine(rules, MatchSetup.Online(rules, room, "h"));
            var guest = new GameEngine(rules, MatchSetup.Online(rules, room, "g"));
            Assert.AreEqual(1_000_000 + Settings.Data.Num("COUNTDOWN_MS"), guest.StartTime);
            CollectionAssert.AreEqual(host.Players.Select(p => $"{p.Id} {p.X} {p.Y} {p.Doctor}"), guest.Players.Select(p => $"{p.Id} {p.X} {p.Y} {p.Doctor}"));
            CollectionAssert.AreEquivalent(new[] { "h", "bot-0" }, host.OwnedPlayers().Select(p => p.Id));
            CollectionAssert.AreEquivalent(new[] { "g" }, guest.OwnedPlayers().Select(p => p.Id));

            // Movement: what one device publishes is where the other draws the player.
            var now = host.ReleaseAt + 1000;
            var buffs = new List<OutgoingBuff>();
            void Step()
            {
                now += 50;
                host.Update(now, default);
                guest.Update(now, default);
                foreach (var p in host.OwnedPlayers().ToList()) guest.ApplyRemoteState(p.Id, host.Serialize(p));
                foreach (var p in guest.OwnedPlayers().ToList()) host.ApplyRemoteState(p.Id, guest.Serialize(p));
                buffs.AddRange(host.DrainOutbox());
            }
            host.Now = guest.Now = now;
            var victim = guest.GetPlayer("g");
            victim.X += 20;
            for (var i = 0; i < 20; i++) Step();
            Assert.AreEqual(victim.X, host.GetPlayer("g").X, 2);

            // A touch on the other device's player is sent there, and comes back as a zombie.
            buffs.Clear();
            host.Local.X = victim.X;
            host.Local.Y = victim.Y;
            Step();
            var bite = buffs.FirstOrDefault(b => b.Kind == "infect" && b.TargetId == "g");
            Assert.IsNotNull(bite, "The infection was not sent");
            guest.ApplyBuff(bite.TargetId, bite.Kind, bite.DurationMs, bite.FromId);
            Assert.AreEqual(Core.Role.Zombie, guest.GetPlayer("g").Role);
            Step();
            Assert.AreEqual(Core.Role.Zombie, host.GetPlayer("g").Role);
            Assert.AreEqual(1, host.Local.Infections);
            host.DrainEvents();

            // A packet without the fields the database drops is fine, and a leaver is gone.
            host.ApplyRemoteState("g", new JObject { ["x"] = 100, ["y"] = 100, ["r"] = "z" });
            host.RemovePlayer("g");
            Assert.IsNull(host.GetPlayer("g"));
        }

        /** Needs `firebase emulators:start --only auth,database` and -zt-firebase with its address. */
        [UnityTest]
        public IEnumerator TwoPlayersMeetInAVrRoomOnTheEmulator()
        {
            if (!Environment.GetCommandLineArgs().Contains("-zt-firebase")) Assert.Ignore("No Firebase emulator given");
            var keys = new[] { "zt.session", "zt.profile", "zt.accounts" };
            var before = keys.Select(k => PlayerPrefs.GetString(k, "")).ToArray();
            var run = Journey();
            while (!run.IsCompleted) yield return null;
            Account.SignOut();
            for (var i = 0; i < keys.Length; i++)
                if (before[i].Length > 0) PlayerPrefs.SetString(keys[i], before[i]);
                else PlayerPrefs.DeleteKey(keys[i]);
            if (run.IsFaulted) throw run.Exception.InnerException;
        }

        static async Task Journey()
        {
            await Cloud.Load();
            var stamp = DateTime.UtcNow.Ticks;
            await Account.SignUp($"host{stamp}@example.com", "secret-pass", "Dana");
            await ProfileStore.Load();
            var dana = (JObject)ProfileStore.Current.DeepClone();
            var host = (string)dana["uid"];

            // Nobody signed out reads the rooms: the repository's rules are the ones in force.
            Assert.AreEqual(401, (await Realtime.Get(Rules.Root, null)).Status);

            var code = await RoomService.Create(dana, new RoomOptions { MapId = "hospital", BotCount = 5 });
            var room = await RoomService.Read(code);
            Assert.AreEqual(host, (string)room["hostId"]);
            Assert.AreEqual("lobby", (string)room["status"]);
            Assert.AreEqual(JTokenType.Integer, room["createdAt"].Type);
            Assert.AreEqual("Dana", (string)room["players"][host]["name"]);
            Assert.IsNotNull(room["players"][host]["skin"]["id"]);
            var phone = await Realtime.Get("rooms/" + code, await Account.Token());
            Assert.IsTrue(phone.Ok);
            Assert.IsNull(phone.Body, "A VR room must not appear among the phone rooms");

            JObject heard = null;
            var times = 0;
            using (RoomService.Subscribe(code, r => { heard = r; times++; }))
            {
                await Until(() => heard != null, "the first snapshot");

                // A second player. Someone outside the room cannot change it.
                Account.SignOut();
                await Account.SignUp($"guest{stamp}@example.com", "secret-pass", "Noa");
                await ProfileStore.Load();
                var noa = (JObject)ProfileStore.Current.DeepClone();
                var guest = (string)noa["uid"];
                var intruder = await Realtime.Patch(Rules.Root + "/" + code, new JObject { ["status"] = "playing" }, await Account.Token());
                Assert.AreEqual(401, intruder.Status);
                Assert.IsTrue((await RoomService.ListOpen()).Any(r => (string)r["code"] == code));

                await RoomService.Join(code.ToLowerInvariant(), noa);
                await Until(() => heard["players"]?[guest] != null, "the join");
                await RoomService.SetReady(code, guest, true);
                await Until(() => (bool?)heard["players"][guest]["ready"] == true, "ready");

                await RoomService.Start(code, new JObject
                {
                    ["seed"] = 7, ["durationSec"] = 300, ["bots"] = new JObject(),
                    ["roles"] = new JObject { [host] = "zombie", [guest] = "survivor" },
                });
                await Until(() => (string)heard["status"] == "playing", "the start");
                Assert.AreEqual(JTokenType.Integer, heard["match"]["startedAt"].Type);
                Assert.Less(Math.Abs((double)heard["match"]["startedAt"] - RoomService.Now), 5000);
                try
                {
                    await RoomService.Join(code, dana);
                    Assert.Fail("A started room was joined");
                }
                catch (RoomError e)
                {
                    Assert.AreEqual("The match in this room has already started", e.Message);
                }

                await MatchTraffic(code, guest, (double)heard["match"]["startedAt"]);

                await RoomService.BackToLobby(code);
                await Until(() => (string)heard["status"] == "lobby" && heard["match"] == null, "the lobby again");

                // The host goes silent: the one who stays takes them out and has the room.
                var silenced = await Realtime.Patch($"{Rules.Root}/{code}/players/{host}", new JObject { ["seen"] = 1 }, await Account.Token());
                Assert.IsTrue(silenced.Ok);
                await Until(() => (long)heard["players"][host]["seen"] == 1, "the old signature");
                var left = new List<string>();
                using var watching = new MatchTransport(code, guest, 0, id => false) { Left = left.Add };
                watching.Open();
                await Task.Delay(1000);
                await RoomService.Heartbeat(code, heard, guest);
                await Until(() => left.Contains(host), "the match hearing of the leaver");
                await Until(() => heard["players"][host] == null, "the removal");
                Assert.AreEqual(guest, (string)heard["hostId"]);

                // The last one to leave closes the room, and the stream says so.
                await RoomService.Leave(code, guest);
                await Until(() => heard == null, "the closing");
                Assert.Greater(times, 5);

                // Quick join: no room of this kind, so one is made; it is public and has no bots.
                var made = await RoomService.QuickJoin(noa, new RoomOptions { MapId = "city", Mode = "tournament", TournamentId = "t" + stamp, Group = 3 });
                var open = await RoomService.Read(made);
                Assert.IsTrue((bool)open["public"]);
                Assert.AreEqual(0, (int)open["botCount"]);
                Assert.AreEqual(3, (int)open["group"]);
                await RoomService.Leave(made, guest);
                Assert.IsNull(await RoomService.Read(made));
            }
        }

        /** What a match sends and hears, as the player who is signed in. */
        static async Task MatchTraffic(string code, string uid, double startedAt)
        {
            var buffs = new List<OutgoingBuff>();
            string winner = null;
            using (var net = new MatchTransport(code, uid, startedAt, id => id == uid) { Buff = buffs.Add, End = w => winner = w })
            {
                net.Open();
                net.Publish(new Dictionary<string, JObject> { [uid] = new JObject { ["x"] = 3, ["y"] = 4, ["r"] = "s" } });
                net.SendBuff(new OutgoingBuff { TargetId = uid, Kind = "shield", DurationMs = 500, FromId = uid });
                await Until(() => buffs.Count > 0, "the buff");
                Assert.AreEqual("shield", buffs[0].Kind);
                Assert.AreEqual(500, buffs[0].DurationMs);
                await Task.Delay(500);
                var room = await RoomService.Read(code);
                Assert.AreEqual(3, (int)room["live"][uid]["x"]);
                Assert.IsNull(room["buffs"], "A taken buff is removed");
                Assert.AreEqual(1, buffs.Count);

                net.AnnounceEnd("survivor");
                await Until(() => winner == "survivor", "the winner");
            }
            await Task.Delay(500);
            var after = await RoomService.Read(code);
            Assert.IsNull(after["live"]);
            Assert.AreEqual("ended", (string)after["status"]);
        }

        static async Task Until(Func<bool> done, string what)
        {
            for (var i = 0; i < 100; i++)
            {
                if (done()) return;
                await Task.Delay(100);
            }
            Assert.Fail("Waited for " + what);
        }
    }
}
