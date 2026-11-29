// Port of the local (bots) part of src/utils/matchSetup.ts and of knockoutRoles.
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace ZombieTag.Core
{
    /** The house rules of a classic match (MatchRules of src/types.ts). */
    public sealed class MatchRules
    {
        /** 0 starting zombies means automatic. */
        public int Zombies, ReleaseDelaySec, Doctors;
        public double ZombieSpeed;
        public bool FastAbilities;

        /** The rules as the shared data and the rooms write them. */
        public static MatchRules From(JToken json) => new MatchRules
        {
            Zombies = (int)json["zombies"],
            ReleaseDelaySec = (int)json["releaseDelaySec"],
            ZombieSpeed = (double)json["zombieSpeed"],
            FastAbilities = (bool)json["fastAbilities"],
            Doctors = (int)json["doctors"],
        };

        public JObject ToJson() => new JObject
        {
            ["zombies"] = Zombies, ["releaseDelaySec"] = ReleaseDelaySec, ["zombieSpeed"] = ZombieSpeed,
            ["fastAbilities"] = FastAbilities, ["doctors"] = Doctors,
        };

        public void Apply(EngineConfig cfg)
        {
            cfg.RulesReleaseDelaySec = ReleaseDelaySec;
            cfg.ZombieSpeed = ZombieSpeed;
            cfg.FastAbilities = FastAbilities;
            cfg.Doctors = Doctors;
        }
    }

    public static class MatchSetup
    {
        public static RosterEntry Entry(Rules r, string id, string name, bool isBot, Role role, string skinId)
        {
            var skin = r.Data.Skins["skins"].FirstOrDefault(s => (string)s["id"] == skinId) ?? r.Data.Skins["skins"][0];
            return new RosterEntry { Id = id, Name = name, IsBot = isBot, Role = role, SkinId = (string)skin["id"], SkinPower = (string)skin["power"] };
        }

        /** Random bots with distinct names and non-exclusive skins. */
        public static List<RosterEntry> MakeBots(Rules r, int count, Func<double> rng, ICollection<string> taken = null)
        {
            var free = taken == null ? r.BotNames : r.BotNames.Where(n => !taken.Contains(n)).ToList();
            var names = JsMath.Shuffle(free, rng);
            var skins = r.Data.Skins["skins"].Where(s => (string)s["rarity"] != "exclusive").ToList();
            var bots = new List<RosterEntry>();
            for (int i = 0; i < count; i++)
            {
                var skin = skins[(int)Math.Floor(rng() * skins.Count)];
                bots.Add(Entry(r, $"bot-{i}", names.Count > 0 ? names[i % names.Count] : $"Bot {i + 1}", true, Role.Survivor, (string)skin["id"]));
            }
            return bots;
        }

        /** Half zombies, half survivors. */
        public static Dictionary<string, Role> KnockoutRoles(IList<string> ids, Func<double> rng)
        {
            var zombies = new HashSet<string>(JsMath.Shuffle(ids, rng).Take(ids.Count / 2));
            return ids.ToDictionary(id => id, id => zombies.Contains(id) ? Role.Zombie : Role.Survivor);
        }

        /**
         * The next knockout round against bots (nextKnockoutSetup): only players whose starting team won move on, and
         * they are split half zombies, half survivors again. Null when the run is over.
         */
        public static List<RosterEntry> NextKnockout(IList<RosterEntry> roster, string localId, Role winner, long seed)
        {
            var alive = roster.Where(e => e.Role == winner).ToList();
            if (alive.Count < 2 || alive.All(e => e.Id != localId)) return null;
            var roles = KnockoutRoles(alive.Select(e => e.Id).ToList(), JsMath.Mulberry32(seed));
            return alive.Select(e =>
            {
                var next = e.Copy();
                next.Role = roles[e.Id];
                return next;
            }).ToList();
        }

        /** A knockout round after the first one: the players who moved on, on the same map. */
        public static EngineConfig Round(Rules r, List<RosterEntry> roster, string localId, GameMap map, string difficulty,
            long seed, double startTime) => new EngineConfig
        {
            Map = map, Mode = "tournament", LocalId = localId, IsAuthority = true, StartTime = startTime,
            Difficulty = difficulty, Seed = seed, Roster = roster, DurationSec = r.TOURNAMENT_ROUND_SEC,
        };

        /** A match against bots on this device (also used for training and obstacle runs). */
        public static EngineConfig Local(Rules r, RosterEntry me, string mode, GameMap map, int botCount, string difficulty,
            long seed, double startTime, Role? trainingRole = null, double? durationSec = null, MatchRules house = null)
        {
            var rng = JsMath.Mulberry32(seed);
            var cfg = new EngineConfig
            {
                Map = map, Mode = mode, LocalId = me.Id, IsAuthority = true, StartTime = startTime,
                Difficulty = difficulty, Seed = seed,
            };
            if (mode == "obstacle")
            {
                me.Role = Role.Survivor;
                cfg.Roster = new List<RosterEntry> { me };
                return cfg;
            }
            var knockout = mode == "tournament";
            // A knockout is always played by the same rules.
            if (knockout) house = null;
            var zombieCount = house?.Zombies ?? 0;
            var bots = MakeBots(r, knockout ? (int)r.KNOCKOUT_SIZE - 1 : botCount, rng);
            var botIds = bots.Select(b => b.Id).ToList();
            var all = new[] { me.Id }.Concat(botIds).ToList();
            Dictionary<string, Role> roles;
            if (knockout) roles = KnockoutRoles(all, rng);
            else if (mode == "training" && trainingRole == Role.Survivor)
            {
                roles = GameEngine.AssignRoles(botIds, rng, zombieCount);
                roles[me.Id] = Role.Survivor;
            }
            else if (mode == "training" && trainingRole == Role.Zombie)
            {
                roles = botIds.ToDictionary(id => id, _ => Role.Survivor);
                roles[me.Id] = Role.Zombie;
            }
            else roles = GameEngine.AssignRoles(all, rng, zombieCount);
            me.Role = roles[me.Id];
            foreach (var b in bots) b.Role = roles[b.Id];
            cfg.Roster = new List<RosterEntry> { me };
            cfg.Roster.AddRange(bots);
            cfg.DurationSec = knockout ? r.TOURNAMENT_ROUND_SEC : durationSec;
            house?.Apply(cfg);
            return cfg;
        }
    }
}
