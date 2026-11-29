// Port of leaderboardService.load: Firestore `leaderboard` online, the simulated players offline.
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;
using ZombieTag.Logic;

namespace ZombieTag.Services
{
    public static class BoardService
    {
        static JToken Data => Settings.Data.Settings["leaderboard"];

        static JObject Own() => CloudData.BoardEntry(ProfileStore.Current, (int)Data["nameMax"]);

        /** The board without a server, which is also what shows when there are no keys. */
        static BoardView Offline(string metric)
        {
            var own = Own();
            var all = Data["simulated"].Cast<JObject>().Append(own).ToList();
            return Leaderboard.View(all, metric, own, Leaderboard.RankIn(all, metric, (string)own["uid"]), (int)Data["size"]);
        }

        public static async Task<BoardView> Load(string metric)
        {
            await Cloud.Load();
            if (!Cloud.Configured) return Offline(metric);
            var own = Own();
            var uid = (string)own["uid"];
            var size = (int)Data["size"];
            var token = Account.Current?.IsCloud == true ? await Account.Token() : null;
            var rows = token == null ? null : await Cloud.Top("leaderboard", metric, size, token);
            if (rows == null)
            {
                Debug.LogWarning("[Leaderboard] Load failed");
                return Leaderboard.View(new[] { own }, metric, own, 1, size);
            }
            // The local numbers are always at least as new as the stored row, so they replace it.
            var all = rows.Where(e => (string)e["uid"] != uid).Append(own).ToList();
            var rank = Leaderboard.RankIn(all, metric, uid);
            var value = (long)own[metric];
            if (rank > size && value > 0)
            {
                // Below the cut: ask the server how many players are ahead.
                var ahead = await Cloud.CountAbove("leaderboard", metric, value, token);
                if (ahead >= 0) rank = (int)ahead + 1;
            }
            return Leaderboard.View(all, metric, own, rank, size);
        }
    }
}
