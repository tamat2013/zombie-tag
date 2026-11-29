// FirebaseTransport of src/services/matchTransport.ts, over `vrRooms/{code}` only: during a match every device
// publishes the players it owns, and hears what the others publish, their buffs, who left and who won.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;
using ZombieTag.Core;

namespace ZombieTag.Services
{
    public sealed class MatchTransport : IDisposable
    {
        /** A player's packet changed. */
        public Action<string, JObject> State = (id, packet) => { };
        /** A buff for one of this device's players. */
        public Action<OutgoingBuff> Buff = buff => { };
        /** A player is no longer in the room. */
        public Action<string> Left = id => { };
        /** Someone who may end the match did: "zombie" or "survivor". */
        public Action<string> End = winner => { };

        public readonly string Code;
        readonly string uid;
        readonly double startedAt;
        readonly Func<string, bool> owns;
        readonly Dictionary<string, JToken> heard = new Dictionary<string, JToken>();
        readonly HashSet<string> taken = new HashSet<string>();
        HashSet<string> players;
        IDisposable subscription;
        bool publishing, closed;

        /** `owns` says whether this device plays a player, so it should take the buffs sent to them. */
        public MatchTransport(string code, string uid, double startedAt, Func<string, bool> owns)
        {
            Code = code;
            this.uid = uid;
            this.startedAt = startedAt;
            this.owns = owns;
        }

        string Root => RoomService.Rules.Root + "/" + Code;

        /** Starts listening; set the callbacks first. */
        public void Open() => subscription = Realtime.Listen(Root, value => Changed(value as JObject));

        void Changed(JObject room)
        {
            // Nothing to learn from a closed room, nor from the match after this one.
            if (closed || room == null) return;
            var started = (double?)room["match"]?["startedAt"];
            if (started != null && started != startedAt) return;

            var now = new HashSet<string>(room["players"] is JObject list ? list.Properties().Select(p => p.Name) : Enumerable.Empty<string>());
            if (players != null)
                foreach (var gone in players.Where(id => !now.Contains(id))) Left(gone);
            players = now;

            if (room["live"] is JObject live)
                foreach (var entry in live.Properties())
                {
                    if (entry.Name == uid || !(entry.Value is JObject packet)) continue;
                    if (heard.TryGetValue(entry.Name, out var last) && JToken.DeepEquals(last, packet)) continue;
                    heard[entry.Name] = packet;
                    State(entry.Name, packet);
                }

            if (room["buffs"] is JObject buffs)
                foreach (var target in buffs.Properties())
                {
                    if (!owns(target.Name) || !(target.Value is JObject waiting)) continue;
                    foreach (var one in waiting.Properties())
                    {
                        if (!taken.Add(one.Name)) continue;
                        Buff(new OutgoingBuff
                        {
                            TargetId = target.Name,
                            Kind = (string)one.Value["kind"],
                            DurationMs = (double?)one.Value["durationMs"] ?? 0,
                            FromId = (string)one.Value["fromId"],
                        });
                        Run(token => Realtime.Delete($"{Root}/buffs/{target.Name}/{one.Name}", token));
                    }
                }

            if (started != null && (string)room["result"]?["winner"] is string winner) End(winner);
        }

        /**
         * Writes the packets of this device's players. A call while the last one is still on its way is skipped: packets
         * must arrive in order, and the next one carries everything anyway.
         */
        public async void Publish(Dictionary<string, JObject> states)
        {
            if (closed || publishing || states.Count == 0) return;
            publishing = true;
            var values = new JObject();
            foreach (var state in states) values[state.Key] = state.Value;
            await Request(token => Realtime.Patch(Root + "/live", values, token));
            publishing = false;
        }

        public void SendBuff(OutgoingBuff buff) => Run(token => Realtime.Post($"{Root}/buffs/{buff.TargetId}", new JObject
        {
            ["targetId"] = buff.TargetId, ["kind"] = buff.Kind, ["durationMs"] = buff.DurationMs, ["fromId"] = buff.FromId,
        }, token));

        public void AnnounceEnd(string winner)
        {
            Run(token => Realtime.Put(Root + "/result", new JObject { ["winner"] = winner, ["at"] = Math.Floor(RoomService.Now) }, token));
            Run(token => Realtime.Patch(Root, new JObject { ["status"] = "ended" }, token));
        }

        /** Stops listening and takes this player's movement out of the room. */
        public void Dispose()
        {
            if (closed) return;
            closed = true;
            subscription?.Dispose();
            Run(token => Realtime.Delete($"{Root}/live/{uid}", token));
        }

        static async void Run(Func<string, Task<Realtime.Reply>> request) => await Request(request);

        // A match goes on when a write fails: the next one may well get through.
        static async Task Request(Func<string, Task<Realtime.Reply>> request)
        {
            try
            {
                var token = await Account.Token();
                if (token == null) return;
                var reply = await request(token);
                if (!reply.Ok) Debug.LogWarning("[Match] request failed: " + reply.Status + " " + reply.Body);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Match] " + e.Message);
            }
        }
    }
}
