// Port of src/services/roomService.ts over Realtime Database, in `vrRooms/{code}` only: VR players and phone / PC
// players never meet. The one difference: every player signs the room (`seen`) and the silent ones are removed.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using ZombieTag.Logic;

namespace ZombieTag.Services
{
    public sealed class RoomOptions
    {
        public string MapId, Difficulty = "normal", Mode = "classic", TournamentId;
        public int BotCount;
        public bool Public;
        public int? Group;
        public double? JoinUntil;
    }

    public static class RoomService
    {
        static RoomRules rules;
        static double offset; // the server's clock minus this device's

        public static RoomRules Rules => rules ??= new RoomRules(Settings.Data.Rooms, (int)Settings.Data.Constants["KNOCKOUT_SIZE"]);

        /** The server's clock, as far as this device knows it. */
        public static double Now => ProfileStore.Now + offset;

        /** Online rooms need a signed in cloud account and a database. */
        public static bool Available => Cloud.Configured && Cloud.DatabaseUrl != null && Account.Current?.IsCloud == true;

        static string Path(string code) => Rules.Root + "/" + code;

        static async Task<string> Token()
        {
            await Cloud.Load();
            var token = Available ? await Account.Token() : null;
            return token ?? throw new InvalidOperationException("Not signed in to the cloud");
        }

        static void Check(Realtime.Reply reply)
        {
            if (!reply.Ok) throw new InvalidOperationException("Room request failed: " + reply.Status + " " + reply.Body);
        }

        /** A player record, signed with the server's clock. */
        static JObject Me(JObject profile)
        {
            var player = RoomRules.Player(profile, Settings.Data.Skins, Math.Floor(Now));
            player["seen"] = Realtime.ServerTime;
            return player;
        }

        /** Every answer to a signature tells the server's time. */
        static void Clock(JToken seen, double asked)
        {
            if (seen != null && seen.Type == JTokenType.Integer) offset = (double)seen - (asked + ProfileStore.Now) / 2;
        }

        public static async Task<string> Create(JObject profile, RoomOptions options)
        {
            var token = await Token();
            var uid = (string)profile["uid"];
            var random = new Random();
            for (var attempt = 0; attempt < 6; attempt++)
            {
                var code = Rules.Code(random.NextDouble);
                var taken = await Realtime.Get(Path(code), token, true);
                Check(taken);
                if (taken.Body != null) continue;
                var room = new JObject
                {
                    ["code"] = code,
                    ["hostId"] = uid,
                    ["mode"] = options.Mode,
                    ["tournamentId"] = options.TournamentId,
                    ["group"] = options.Group,
                    ["joinUntil"] = options.JoinUntil,
                    ["mapId"] = options.MapId,
                    ["botCount"] = options.BotCount,
                    ["difficulty"] = options.Difficulty,
                    ["status"] = "lobby",
                    ["public"] = options.Public ? true : (bool?)null,
                    ["createdAt"] = Realtime.ServerTime,
                    ["players"] = new JObject { [uid] = Me(profile) },
                };
                var asked = ProfileStore.Now;
                // Written only if the place is still empty.
                var made = await Realtime.Put(Path(code), room, token, taken.ETag);
                if (made.Status == 412) continue;
                Check(made);
                Clock(made.Body?["createdAt"], asked);
                return code;
            }
            throw new RoomError(Rules.Error("create"));
        }

        /** Throws a RoomError when the room cannot be joined. Returns the code as the room has it. */
        public static async Task<string> Join(string roomCode, JObject profile)
        {
            var token = await Token();
            var code = (roomCode ?? "").Trim().ToUpperInvariant();
            // Anything else could name another place in the database.
            if (code.Length != Rules.CodeLength || code.Any(c => c < 'A' || c > 'Z')) throw new RoomError(Rules.Error("notFound"));
            var found = await Realtime.Get(Path(code), token);
            Check(found);
            var uid = (string)profile["uid"];
            var why = Rules.JoinError(found.Body as JObject, uid, Now);
            if (why != null) throw new RoomError(why);
            var asked = ProfileStore.Now;
            var wrote = await Realtime.Put($"{Path(code)}/players/{uid}", Me(profile), token);
            Check(wrote);
            Clock(wrote.Body?["seen"], asked);
            return code;
        }

        public static IDisposable Subscribe(string code, Action<JObject> changed) =>
            Realtime.Listen(Path(code), value => changed(value as JObject));

        public static async Task<JObject> Read(string code)
        {
            var reply = await Realtime.Get(Path(code), await Token());
            Check(reply);
            return reply.Body as JObject;
        }

        static async Task Patch(string path, JObject values) => Check(await Realtime.Patch(path, values, await Token()));

        public static Task SetReady(string code, string uid, bool ready) =>
            Patch($"{Path(code)}/players/{uid}", new JObject { ["ready"] = ready });

        /** botCount, difficulty, mapId, rules or durationSec. */
        public static Task UpdateSettings(string code, JObject patch) => Patch(Path(code), patch);

        /** `match` is seed, roles, bots, durationSec and rules; the server's clock says when it started. */
        public static Task Start(string code, JObject match)
        {
            var started = (JObject)match.DeepClone();
            started["startedAt"] = Realtime.ServerTime;
            return Patch(Path(code), new JObject
            {
                ["match"] = started, ["status"] = "playing", ["public"] = null, ["live"] = null, ["buffs"] = null, ["result"] = null,
            });
        }

        /** Host only: who moves on to the next knockout round (null when the run is over). */
        public static Task SetKnockout(string code, JObject knockout, string newHostId = null)
        {
            var patch = new JObject { ["knockout"] = knockout };
            if (newHostId != null) patch["hostId"] = newHostId;
            return Patch(Path(code), patch);
        }

        public static Task BackToLobby(string code) => Patch(Path(code), new JObject
        {
            ["status"] = "lobby", ["match"] = null, ["live"] = null, ["buffs"] = null, ["result"] = null,
        });

        public static async Task Leave(string code, string uid)
        {
            var room = await Read(code);
            if (room != null) await Remove(code, room, new[] { uid });
        }

        static async Task Remove(string code, JObject room, ICollection<string> gone)
        {
            var next = RoomRules.NextHost(room, gone);
            if (next == null)
            {
                Check(await Realtime.Delete(Path(code), await Token()));
                return;
            }
            var patch = new JObject();
            foreach (var uid in gone)
            {
                patch["players/" + uid] = null;
                patch["live/" + uid] = null;
            }
            if (gone.Contains((string)room["hostId"])) patch["hostId"] = next;
            await Patch(Path(code), patch);
        }

        /**
         * Called every few seconds while in a room: signs this player and, when it falls to them, removes the players
         * who went silent. A player no longer in the room signs nothing (that would make a record without a name).
         */
        public static async Task Heartbeat(string code, JObject room, string uid)
        {
            if (RoomRules.Players(room)[uid] == null) return;
            var token = await Token();
            var asked = ProfileStore.Now;
            var signed = await Realtime.Patch($"{Path(code)}/players/{uid}", new JObject { ["seen"] = Realtime.ServerTime }, token);
            Check(signed);
            Clock(signed.Body?["seen"], asked);
            var silent = Rules.Silent(room, Now);
            if (silent.Count == 0 || silent.Contains(uid) || Rules.Janitor(room, Now) != uid) return;
            // Look again before removing anyone: what this device has may be old.
            var fresh = await Read(code);
            if (fresh == null) return;
            silent = Rules.Silent(fresh, Now);
            if (silent.Count > 0 && !silent.Contains(uid)) await Remove(code, fresh, silent);
        }

        public static async Task<List<JObject>> ListOpen()
        {
            var reply = await Realtime.Get(Rules.Root, await Token());
            Check(reply);
            return Rules.Open(reply.Body as JObject, Now);
        }

        /** Joins the fullest open room of this kind, or makes a new one when there is none. Returns the room code. */
        public static async Task<string> QuickJoin(JObject profile, RoomOptions options)
        {
            var open = await ListOpen();
            foreach (var room in Rules.QuickCandidates(open, options.Mode, options.TournamentId, options.Group, Now))
            {
                try
                {
                    return await Join((string)room["code"], profile);
                }
                catch (RoomError)
                {
                    // It filled up or started meanwhile: try the next one.
                }
            }
            options.Public = true;
            options.BotCount = 0;
            options.Difficulty = "normal";
            return await Create(profile, options);
        }
    }
}
