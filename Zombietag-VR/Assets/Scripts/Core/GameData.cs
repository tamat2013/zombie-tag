// All game data, loaded from the JSON the regular game exports into Assets/Shared (npm run export:vr).
// Plain C#, no Unity types: the caller hands in the file texts, keyed by their path inside Assets/Shared.
using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace ZombieTag.Core
{
    public sealed class GameData
    {
        public JObject Constants { get; private set; }
        public JObject Abilities { get; private set; }
        public JObject Upgrades { get; private set; }
        public JObject Skins { get; private set; }
        public JObject Outfits { get; private set; }
        public JObject Filters { get; private set; }
        public JObject Maps { get; private set; }
        public JObject Missions { get; private set; }
        public JObject Achievements { get; private set; }
        public JObject Tournaments { get; private set; }
        public JObject Rewards { get; private set; }
        public JObject Settings { get; private set; }
        public JObject Languages { get; private set; }
        public JObject Stories { get; private set; }
        public JObject Bots { get; private set; }
        public JObject Tasks { get; private set; }
        public JObject Character { get; private set; }
        public JObject Auth { get; private set; }
        /** VR only: jumping over low scenery. */
        public JObject Jump { get; private set; }
        /** Online rooms: their limits, codes and error texts. */
        public JObject Rooms { get; private set; }
        public JObject Lobby { get; private set; }
        /** VR only: the flashlight lenses of the shop. */
        public JObject Flashlight { get; private set; }
        /** VR only: what every skin and outfit looks like on the 3D characters. */
        public JObject Costumes { get; private set; }
        /** VR only: defaults and choices of the VR settings. */
        public JObject Vr { get; private set; }
        /** Menu look: theme colors, corner radii and icon code points. */
        public JObject Ui { get; private set; }
        /** A fresh account (progression.createDefaultProfile). */
        public JObject Profile { get; private set; }

        /** Language code → (English text → translated text). */
        public Dictionary<string, Dictionary<string, string>> Strings { get; } = new Dictionary<string, Dictionary<string, string>>();

        public static readonly string[] RequiredFiles =
        {
            "constants.json", "abilities.json", "upgrades.json", "skins.json", "outfits.json", "filters.json",
            "maps.json", "missions.json", "achievements.json", "tournaments.json", "rewards.json",
            "settings.json", "languages.json", "stories.json", "bots.json", "tasks.json", "character.json", "jump.json", "rooms.json", "lobby.json", "flashlight.json", "costumes.json", "auth.json", "profile.json", "ui.json", "vr.json",
        };

        /** `files` maps a path inside Assets/Shared (e.g. "maps.json", "strings/he.json") to its text. */
        public static GameData Parse(IReadOnlyDictionary<string, string> files)
        {
            JObject Get(string name)
            {
                if (!files.TryGetValue(name, out var text)) throw new InvalidOperationException($"Shared data file missing: {name} (run npm run export:vr)");
                return JObject.Parse(text);
            }

            var d = new GameData
            {
                Constants = Get("constants.json"),
                Abilities = Get("abilities.json"),
                Upgrades = Get("upgrades.json"),
                Skins = Get("skins.json"),
                Outfits = Get("outfits.json"),
                Filters = Get("filters.json"),
                Maps = Get("maps.json"),
                Missions = Get("missions.json"),
                Achievements = Get("achievements.json"),
                Tournaments = Get("tournaments.json"),
                Rewards = Get("rewards.json"),
                Settings = Get("settings.json"),
                Languages = Get("languages.json"),
                Stories = Get("stories.json"),
                Auth = Get("auth.json"),
                Bots = Get("bots.json"),
                Tasks = Get("tasks.json"),
                Character = Get("character.json"),
                Jump = Get("jump.json"),
                Rooms = Get("rooms.json"),
                Lobby = Get("lobby.json"),
                Profile = Get("profile.json"),
                Ui = Get("ui.json"),
                Vr = Get("vr.json"),
                Flashlight = Get("flashlight.json"),
                Costumes = Get("costumes.json"),
            };
            foreach (var lang in (JArray)d.Languages["languages"])
            {
                var code = (string)lang["code"];
                d.Strings[code] = Get($"strings/{code}.json").ToObject<Dictionary<string, string>>();
            }
            return d;
        }

        /** A number from constants.json, e.g. Num("TILE"). */
        public double Num(string name)
        {
            var token = Constants[name] ?? throw new KeyNotFoundException($"Unknown constant {name}");
            return (double)token;
        }

        public int MapCount => ((JArray)Maps["maps"]).Count;
        public int SkinCount => ((JArray)Skins["skins"]).Count;
        public int AbilityCount => ((JArray)Abilities["abilities"]).Count;
    }
}
