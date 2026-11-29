// The rules of an online room that need no server: src/logic/rooms.ts and the pure parts of
// src/services/roomService.ts. A room is the same JSON the regular game writes, under `vrRooms` instead of `rooms`, plus
// `seen` on every player: the REST API cannot take out a player who drops off, so silent players are removed.
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace ZombieTag.Logic
{
    /** The text is one of the room errors of the regular game, ready to translate. */
    public sealed class RoomError : Exception
    {
        public RoomError(string message) : base(message) { }
    }

    public sealed class RoomRules
    {
        readonly JObject data;
        readonly int knockoutSize;

        /** `data` is rooms.json. */
        public RoomRules(JObject data, int knockoutSize)
        {
            this.data = data;
            this.knockoutSize = knockoutSize;
        }

        public string Root => (string)data["root"];
        public int MaxPlayers => (int)data["maxPlayers"];
        public int CodeLength => (int)data["codeLength"];
        public double HeartbeatMs => (double)data["heartbeatMs"];
        public string Error(string key) => (string)data["errors"][key];

        public int Capacity(string mode) => mode == "tournament" ? knockoutSize : MaxPlayers;

        public static JObject Players(JObject room) => room?["players"] as JObject ?? new JObject();

        static double? Number(JToken t) =>
            t != null && (t.Type == JTokenType.Integer || t.Type == JTokenType.Float) ? (double?)t : null;

        static bool Underway(JObject room) => room["knockout"] is JObject k && k["alive"] is JArray alive && alive.Count > 0;

        /** True when the knockout already started and `uid` was knocked out. */
        public static bool KnockedOut(JObject room, string uid) => Underway(room) && room["knockout"]["alive"].All(a => (string)a != uid);

        /** A five letter code; `random` gives numbers from 0 up to 1. */
        public string Code(Func<double> random)
        {
            var letters = (string)data["codeLetters"];
            return new string(Enumerable.Range(0, CodeLength)
                .Select(_ => letters[Math.Min(letters.Length - 1, (int)(random() * letters.Length))]).ToArray());
        }

        /** Players who stopped signing: they left without saying so. */
        public List<string> Silent(JObject room, double now) =>
            Players(room).Properties()
                .Where(p => now - (Number(p.Value["seen"]) ?? now) > (double)data["staleMs"])
                .Select(p => p.Name).ToList();

        /** Whether anyone in the room is still signing; a room of silent players is abandoned. */
        public bool Alive(JObject room, double now) => Players(room).Count > Silent(room, now).Count;

        /** The player who takes the silent ones out: the first to join of those still there. */
        public string Janitor(JObject room, double now)
        {
            var silent = new HashSet<string>(Silent(room, now));
            return Players(room).Properties().Where(p => !silent.Contains(p.Name))
                .OrderBy(p => Number(p.Value["joinedAt"]) ?? 0).ThenBy(p => p.Name, StringComparer.Ordinal)
                .Select(p => p.Name).FirstOrDefault();
        }

        /** Who the room passes to when players leave, preferring one still in the knockout; null when nobody is left. */
        public static string NextHost(JObject room, ICollection<string> leaving)
        {
            var others = Players(room).Properties().Select(p => p.Name).Where(id => !leaving.Contains(id)).ToList();
            return others.FirstOrDefault(id => Underway(room) && !KnockedOut(room, id)) ?? others.FirstOrDefault();
        }

        /** True for an open room that can still take players and has not been left behind. */
        public bool IsJoinableOpen(JObject room, double now)
        {
            if (Number(room["joinUntil"]) is double until && now >= until) return false;
            var created = Number(room["createdAt"]) ?? now;
            return (bool?)room["public"] == true && (string)room["status"] == "lobby"
                && now - created < (double)data["publicMaxAgeMs"] && Players(room).Count < Capacity((string)room["mode"]);
        }

        /** Every room still waiting for players (private ones too), newest first. `all` is the whole `vrRooms`. */
        public List<JObject> Open(JObject all, double now) =>
            (all?.Properties().Select(p => p.Value).OfType<JObject>() ?? Enumerable.Empty<JObject>())
                .Where(r => (string)r["status"] == "lobby" && !Underway(r) && Alive(r, now) && Players(r).Count < Capacity((string)r["mode"]))
                .OrderByDescending(r => Number(r["createdAt"]) ?? 0)
                .Take((int)data["listLimit"])
                .ToList();

        /** The open rooms of this kind that quick join tries, the fullest first. */
        public List<JObject> QuickCandidates(IEnumerable<JObject> open, string mode, string tournamentId, int? group, double now) =>
            open.Where(r => IsJoinableOpen(r, now) && (string)r["mode"] == mode
                    && (string)r["tournamentId"] == tournamentId && (int?)r["group"] == group)
                .OrderByDescending(r => Players(r).Count)
                .ToList();

        /** Why `uid` cannot join this room, or null when they can. */
        public string JoinError(JObject room, string uid, double now)
        {
            if (room == null) return Error("notFound");
            if ((string)room["status"] != "lobby") return Error("started");
            var inside = Players(room)[uid] != null;
            if (Number(room["joinUntil"]) is double until && now >= until && !inside) return Error("closed");
            if (Underway(room) && !inside) return Error("underway");
            // A silent player's place is free.
            if (Players(room).Count - Silent(room, now).Count >= Capacity((string)room["mode"]) && !inside) return Error("full");
            return null;
        }

        /** This player as the room keeps them. `skins` is skins.json. */
        public static JObject Player(JObject profile, JObject skins, double now)
        {
            var id = (string)profile["selectedSkinId"];
            var skin = (profile["customSkins"] as JArray)?.FirstOrDefault(s => (string)s["id"] == id)
                ?? skins["skins"].FirstOrDefault(s => (string)s["id"] == id)
                ?? skins["skins"][0];
            return new JObject
            {
                ["name"] = (string)profile["displayName"],
                ["skin"] = skin.DeepClone(),
                ["outfit"] = profile["equippedOutfit"]?.DeepClone(),
                ["loadout"] = profile["loadout"]?.DeepClone(),
                ["upgrades"] = profile["upgrades"]?.DeepClone(),
                ["filter"] = profile["equippedFilter"]?.DeepClone(),
                ["ready"] = false,
                ["joinedAt"] = now,
            };
        }
    }
}
