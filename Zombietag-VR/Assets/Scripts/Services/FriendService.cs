// Port of src/services/friendService.ts: players are found by username in the public leaderboard rows
// (Firestore `leaderboard/{uid}`), which every signed in player can read.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ZombieTag.Services
{
    public sealed class FriendMatch
    {
        public string Uid, Name;
        public long Xp;
    }

    public static class FriendService
    {
        /** The same text in the spellings a player is likely to have typed their name with. */
        public static string[] NameVariants(string name)
        {
            var n = name.Trim();
            var capital = n.Length == 0 ? n : n.Substring(0, 1).ToUpperInvariant() + n.Substring(1).ToLowerInvariant();
            return new[] { n, n.ToLowerInvariant(), n.ToUpperInvariant(), capital }.Distinct().ToArray();
        }

        /** Players whose username is `name` (ignoring capitals), not counting `selfUid`. */
        public static async Task<List<FriendMatch>> Find(string name, string selfUid)
        {
            var n = (name ?? "").Trim();
            await Cloud.Load();
            if (n.Length == 0 || !Cloud.Configured) return new List<FriendMatch>();
            var token = Account.Current?.IsCloud == true ? await Account.Token() : null;
            var rows = token == null ? null : await Cloud.WhereIn("leaderboard", "name", NameVariants(n), 10, token);
            if (rows == null) throw new InvalidOperationException("Friend search failed");
            return rows
                .Select(e => new FriendMatch { Uid = (string)e["uid"], Name = (string)e["name"], Xp = (long?)e["xp"] ?? 0 })
                .Where(e => e.Uid != selfUid && string.Equals(e.Name?.Trim(), n, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(e => e.Xp)
                .ToList();
        }
    }
}
