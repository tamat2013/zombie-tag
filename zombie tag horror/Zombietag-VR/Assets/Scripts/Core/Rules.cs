// The numbers and tables of the regular game (src/engine/constants.ts, abilities.ts, bots.ts, catalog.ts),
// read from the exported JSON. Nothing here is typed by hand. Also the JavaScript math the port relies on.
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace ZombieTag.Core
{
    public static class JsMath
    {
        /** Math.hypot as V8 computes it (scaled, compensated sum), so distances match to the last bit. */
        public static double Hypot(double a, double b)
        {
            double x = Math.Abs(a), y = Math.Abs(b), max = Math.Max(x, y);
            if (max == 0) return 0;
            double sum = 0, comp = 0;
            foreach (var v in stackalloc double[] { x, y })
            {
                double n = v / max, summand = n * n - comp, preliminary = sum + summand;
                comp = (preliminary - sum) - summand;
                sum = preliminary;
            }
            return Math.Sqrt(sum) * max;
        }

        /** Math.round: halves go up. */
        public static double Round(double v) => Math.Floor(v + 0.5);

        /** mulberry32, the seeded random generator of the engine. */
        public static Func<double> Mulberry32(long seed)
        {
            uint a = unchecked((uint)seed);
            return () =>
            {
                unchecked
                {
                    a += 0x6d2b79f5;
                    uint t = a;
                    t = (t ^ (t >> 15)) * (t | 1);
                    t ^= t + (t ^ (t >> 7)) * (t | 61);
                    return (t ^ (t >> 14)) / 4294967296.0;
                }
            };
        }

        /** list.sort(() => rng() - 0.5) as V8 does it for short lists (binary insertion sort). */
        public static List<T> Shuffle<T>(IEnumerable<T> items, Func<double> rng)
        {
            var a = items.ToList();
            for (int start = 1; start < a.Count; start++)
            {
                var pivot = a[start];
                int left = 0, right = start;
                while (left < right)
                {
                    int mid = (left + right) >> 1;
                    if (rng() - 0.5 < 0) right = mid;
                    else left = mid + 1;
                }
                a.RemoveAt(start);
                a.Insert(left, pivot);
            }
            return a;
        }
    }

    public sealed class AbilityDef
    {
        public string Id, Role, Name, Icon, Description;
        public double CooldownSec, DurationSec, Radius;
    }

    public sealed class BotLevel
    {
        public double Speed, Vision, Think, AbilityChance, PanicDistance;
    }

    public sealed class Rules
    {
        public readonly double TILE, PLAYER_RADIUS, SURVIVOR_SPEED, ZOMBIE_SPEED, SURVIVOR_VISION, ZOMBIE_VISION,
            INFECT_REACH, TASK_USE_RANGE, CLASSIC_DURATION_SEC, TRAINING_DURATION_SEC, TASK_TIME_BONUS_SEC,
            TASK_TIME_MAX_SHARE, MUD_SLOW, SAW_RADIUS, SAW_SPAN_TILES, SAW_PERIOD_SEC, INFECT_FREEZE_MS, DOCTOR_COUNT,
            HEAL_REACH, STONE_RANGE, NOISE_MS, NOISE_HEAR_RADIUS, SOUND_WAVE_RADIUS, TOURNAMENT_SURVIVOR_SPEED_MUL,
            TOURNAMENT_ZOMBIE_SPEED_MUL, TOURNAMENT_ROUND_SEC, KNOCKOUT_SIZE, LEAP_DISTANCE, LUNGE_DISTANCE;

        public readonly Dictionary<string, AbilityDef> Abilities;
        public readonly List<string> DefaultSurvivorLoadout, DefaultZombieLoadout;
        public readonly Dictionary<string, BotLevel> BotLevels;
        public readonly Dictionary<string, double> TaskDurationSec;
        public readonly List<string> BotNames;
        public readonly GameData Data;

        /** VR only (jump.json). */
        public readonly double JUMP_MS, JUMP_COOLDOWN_MS, JUMP_MAX_HEIGHT_M;

        public Rules(GameData d)
        {
            JUMP_MS = (double)d.Jump["durationMs"];
            JUMP_COOLDOWN_MS = (double)d.Jump["cooldownMs"];
            JUMP_MAX_HEIGHT_M = (double)d.Jump["maxHeightM"];
            Data = d;
            TILE = d.Num("TILE");
            PLAYER_RADIUS = d.Num("PLAYER_RADIUS");
            SURVIVOR_SPEED = d.Num("SURVIVOR_SPEED");
            ZOMBIE_SPEED = d.Num("ZOMBIE_SPEED");
            SURVIVOR_VISION = d.Num("SURVIVOR_VISION");
            ZOMBIE_VISION = d.Num("ZOMBIE_VISION");
            INFECT_REACH = d.Num("INFECT_REACH");
            TASK_USE_RANGE = d.Num("TASK_USE_RANGE");
            CLASSIC_DURATION_SEC = d.Num("CLASSIC_DURATION_SEC");
            TRAINING_DURATION_SEC = d.Num("TRAINING_DURATION_SEC");
            TASK_TIME_BONUS_SEC = d.Num("TASK_TIME_BONUS_SEC");
            TASK_TIME_MAX_SHARE = d.Num("TASK_TIME_MAX_SHARE");
            MUD_SLOW = d.Num("MUD_SLOW");
            SAW_RADIUS = d.Num("SAW_RADIUS");
            SAW_SPAN_TILES = d.Num("SAW_SPAN_TILES");
            SAW_PERIOD_SEC = d.Num("SAW_PERIOD_SEC");
            INFECT_FREEZE_MS = d.Num("INFECT_FREEZE_MS");
            DOCTOR_COUNT = d.Num("DOCTOR_COUNT");
            HEAL_REACH = d.Num("HEAL_REACH");
            STONE_RANGE = d.Num("STONE_RANGE");
            NOISE_MS = d.Num("NOISE_MS");
            NOISE_HEAR_RADIUS = d.Num("NOISE_HEAR_RADIUS");
            SOUND_WAVE_RADIUS = d.Num("SOUND_WAVE_RADIUS");
            TOURNAMENT_SURVIVOR_SPEED_MUL = d.Num("TOURNAMENT_SURVIVOR_SPEED_MUL");
            TOURNAMENT_ZOMBIE_SPEED_MUL = d.Num("TOURNAMENT_ZOMBIE_SPEED_MUL");
            TOURNAMENT_ROUND_SEC = d.Num("TOURNAMENT_ROUND_SEC");
            KNOCKOUT_SIZE = d.Num("KNOCKOUT_SIZE");
            LEAP_DISTANCE = d.Num("LEAP_DISTANCE");
            LUNGE_DISTANCE = d.Num("LUNGE_DISTANCE");

            Abilities = d.Abilities["abilities"].ToDictionary(a => (string)a["id"], a => new AbilityDef
            {
                Id = (string)a["id"], Role = (string)a["role"], Name = (string)a["name"], Icon = (string)a["icon"],
                Description = (string)a["description"], CooldownSec = (double)a["cooldownSec"],
                DurationSec = (double)a["durationSec"], Radius = (double?)a["radius"] ?? 0,
            });
            DefaultSurvivorLoadout = d.Abilities["defaultLoadout"]["survivor"].ToObject<List<string>>();
            DefaultZombieLoadout = d.Abilities["defaultLoadout"]["zombie"].ToObject<List<string>>();
            BotLevels = ((JObject)d.Bots["levels"]).Properties().ToDictionary(p => p.Name, p => p.Value.ToObject<BotLevel>());
            TaskDurationSec = d.Bots["taskDurationSec"].ToObject<Dictionary<string, double>>();
            BotNames = d.Bots["names"].ToObject<List<string>>();
        }
    }
}
