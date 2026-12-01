// Port of src/services/tournamentService.ts: Firestore `tournaments/{id}/entries/{uid}` online, simulated rivals offline.
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;
using ZombieTag.Logic;

namespace ZombieTag.Services
{
    public sealed class Standing
    {
        public string Uid, Name;
        public long Points;
    }

    public static class TournamentService
    {
        const int Size = 50;

        static string Path(string id) => "tournaments/" + id;

        static async Task<string> Token()
        {
            await Cloud.Load();
            return Cloud.Configured && Account.Current?.IsCloud == true ? await Account.Token() : null;
        }

        static async Task Add(string id, JObject profile, long points)
        {
            var token = await Token();
            if (token == null) return;
            var uid = (string)profile["uid"];
            var entry = new JObject { ["uid"] = uid, ["name"] = (string)profile["displayName"] };
            // Adding to the number never resets the points that are already there.
            var reply = await Cloud.Increment($"{Path(id)}/entries/{uid}", entry, "points", points, token);
            if (!reply.Ok) Debug.LogWarning("[Tournament] Score sync failed: " + reply.Error);
        }

        public static async void Register(string id, JObject profile) => await Add(id, profile, 0);

        public static async void AddPoints(string id, JObject profile, long points)
        {
            if (points > 0) await Add(id, profile, points);
        }

        /** The best players of a tournament, the local one included when registered. */
        public static async Task<List<Standing>> Leaderboard(Tournament t, JObject profile, double now)
        {
            var entry = profile["tournaments"]?[t.Id];
            var mine = new Standing
            {
                Uid = (string)profile["uid"],
                Name = (string)profile["displayName"],
                Points = entry == null ? 0 : (long)entry["points"],
            };
            await Cloud.Load();
            if (!Cloud.Configured)
            {
                var offline = ProfileStore.Tournaments.SimulatedRivals(t, now)
                    .Select(r => new Standing { Uid = r.Uid, Name = r.Name, Points = r.Points }).ToList();
                if (entry != null) offline.Add(mine);
                return offline.OrderByDescending(s => s.Points).ToList();
            }
            var token = await Token();
            var rows = token == null ? null : await Cloud.Top("entries", "points", Size, token, Path(t.Id));
            if (rows == null)
            {
                Debug.LogWarning("[Tournament] Leaderboard load failed");
                return entry != null ? new List<Standing> { mine } : new List<Standing>();
            }
            var list = rows.Select(r => new Standing { Uid = (string)r["uid"], Name = (string)r["name"], Points = (long?)r["points"] ?? 0 }).ToList();
            if (entry != null && list.All(s => s.Uid != mine.Uid)) list.Add(mine);
            return list.OrderByDescending(s => s.Points).ToList();
        }
    }
}
