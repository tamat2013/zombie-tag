// Port of src/logic/leaderboard.ts: the public rows ranked by a stat, and what the screen draws of them. The simulated
// players of the offline board come with the exported data.
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace ZombieTag.Logic
{
    public sealed class BoardView
    {
        /** The best players with a value above zero (plus the local one below the cut), each with its "rank". */
        public List<JObject> Rows;
        /** The local player's place, 0 when their value is zero. */
        public int OwnRank;
    }

    public static class Leaderboard
    {
        static long Value(JObject entry, string metric) => (long?)entry[metric] ?? 0;

        /** Highest value first. Ties go to the player with more XP, then by uid so the order never flickers. */
        public static List<JObject> Sort(IEnumerable<JObject> entries, string metric) => entries
            .OrderByDescending(e => Value(e, metric))
            .ThenByDescending(e => Value(e, "xp"))
            .ThenBy(e => (string)e["uid"], StringComparer.Ordinal)
            .ToList();

        /** 1-based place of `uid`, or 0 when the player is not on the board. */
        public static int RankIn(IEnumerable<JObject> entries, string metric, string uid) =>
            Sort(entries, metric).FindIndex(e => (string)e["uid"] == uid) + 1;

        public static BoardView View(IEnumerable<JObject> entries, string metric, JObject own, int ownRank, int size)
        {
            var ranked = Sort(entries, metric).Where(e => Value(e, metric) > 0).Take(size)
                .Select((e, i) => Ranked(e, i + 1)).ToList();
            var inList = ranked.Any(e => (string)e["uid"] == (string)own["uid"]);
            if (!inList && Value(own, metric) > 0 && ownRank > 0) ranked.Add(Ranked(own, ownRank));
            return new BoardView { Rows = ranked, OwnRank = Value(own, metric) > 0 ? ownRank : 0 };
        }

        static JObject Ranked(JObject entry, int rank)
        {
            var row = (JObject)entry.DeepClone();
            row["rank"] = rank;
            return row;
        }
    }
}
