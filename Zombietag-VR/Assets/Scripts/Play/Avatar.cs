// The player's chosen look and where a bite lands. Plain C#: no Unity types, tested in EditMode.
// The rows and their options come from the shared data (character.json); a look is one number per row.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ZombieTag.Play
{
    public sealed class AvatarRow
    {
        public readonly string Id;
        public readonly int Count, Start;

        public AvatarRow(string id, int count, int start)
        {
            Id = id;
            Count = count;
            Start = start;
        }
    }

    public sealed class Avatar
    {
        readonly IReadOnlyList<AvatarRow> rows;
        readonly int[] picks;

        public Avatar(IReadOnlyList<AvatarRow> rows)
        {
            this.rows = rows;
            picks = rows.Select(r => r.Start).ToArray();
        }

        public int this[string id] => picks[Index(id)];

        int Index(string id)
        {
            for (var i = 0; i < rows.Count; i++)
                if (rows[i].Id == id) return i;
            throw new KeyNotFoundException("No avatar row " + id);
        }

        /** Next or previous option, around the ends. */
        public void Step(string id, int delta)
        {
            var i = Index(id);
            picks[i] = ((picks[i] + delta) % rows[i].Count + rows[i].Count) % rows[i].Count;
        }

        public override string ToString() => string.Join(";", rows.Select((r, i) => r.Id + "=" + picks[i]));

        /** Reads a saved look. Anything missing, unknown or out of range keeps the starting option. */
        public static Avatar Parse(string text, IReadOnlyList<AvatarRow> rows)
        {
            var avatar = new Avatar(rows);
            foreach (var part in (text ?? "").Split(';'))
            {
                var pair = part.Split('=');
                if (pair.Length != 2 || !int.TryParse(pair[1], out var pick)) continue;
                for (var i = 0; i < rows.Count; i++)
                    if (rows[i].Id == pair[0] && pick >= 0 && pick < rows[i].Count) avatar.picks[i] = pick;
            }
            return avatar;
        }

        /** A random look, the same every time for the same seed: how each bot looks. */
        public static Avatar Random(string seed, IReadOnlyList<AvatarRow> rows)
        {
            var hash = 2166136261u;
            foreach (var c in seed) hash = unchecked((hash ^ c) * 16777619u);
            var random = new System.Random((int)(hash & 0x7fffffff));
            var avatar = new Avatar(rows);
            for (var i = 0; i < rows.Count; i++) avatar.picks[i] = random.Next(rows[i].Count);
            return avatar;
        }
    }

    public static class BiteSpots
    {
        /** The mesh names in the character model. */
        public static readonly string[] All =
        {
            "Bite_Neck_L", "Bite_Neck_R", "Bite_Chest", "Bite_Back", "Bite_Shoulder_L", "Bite_Shoulder_R",
            "Bite_Arm_L", "Bite_Arm_R", "Bite_Leg_L", "Bite_Leg_R",
        };

        /** The places a zombie can reach, coming from a direction given as the victim sees it. */
        public static string[] Reachable(float forward, float right)
        {
            var side = right >= 0 ? "_R" : "_L";
            if (Math.Abs(forward) < Math.Abs(right))
                return new[] { "Bite_Arm" + side, "Bite_Shoulder" + side, "Bite_Neck" + side, "Bite_Leg" + side };
            return forward >= 0
                ? new[] { "Bite_Neck" + side, "Bite_Shoulder" + side, "Bite_Arm" + side, "Bite_Chest" }
                : new[] { "Bite_Back", "Bite_Neck" + side, "Bite_Leg" + side, "Bite_Shoulder" + side };
        }

        /** How many places one character carries marks on; later bites reopen one of them (Quest triangle budget). */
        public const int Most = 3;

        /** A bite the match shows goes for the neck or shoulder, on the side the zombie came from. */
        public static string AtNeck(float right, ICollection<string> marked)
        {
            var side = right >= 0 ? "_R" : "_L";
            var other = right >= 0 ? "_L" : "_R";
            var near = new[] { "Bite_Neck" + side, "Bite_Shoulder" + side, "Bite_Neck" + other, "Bite_Shoulder" + other };
            if (marked.Count < Most) return near.FirstOrDefault(s => !marked.Contains(s)) ?? near[0];
            return near.FirstOrDefault(marked.Contains) ?? marked.First();
        }

        /** Where the new bite lands: a reachable place that has no mark yet, when there is one. */
        public static string Pick(float forward, float right, int seed, ICollection<string> marked)
        {
            var near = Reachable(forward, right);
            if (marked.Count >= Most)
            {
                var old = near.Where(marked.Contains).ToArray();
                if (old.Length == 0) old = marked.ToArray();
                return old[(seed & 0x7fffffff) % old.Length];
            }
            var free = near.Where(s => !marked.Contains(s)).ToArray();
            if (free.Length == 0) free = All.Where(s => !marked.Contains(s)).ToArray();
            if (free.Length == 0) free = near;
            return free[(seed & 0x7fffffff) % free.Length];
        }
    }
}
