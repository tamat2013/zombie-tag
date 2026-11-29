// Keeps the player's place in an online room while its lobby is not on the screen (during the match and on the
// results): without a sign every few seconds the others remove them. Lives across scenes.
using System;
using System.Threading.Tasks;
using UnityEngine;

namespace ZombieTag.Services
{
    public sealed class RoomPresence : MonoBehaviour
    {
        static RoomPresence current;
        string code, uid;
        double next;

        /** The room being held, or null. */
        public static string Code => current != null ? current.code : null;

        public static void Hold(string code, string uid)
        {
            if (current == null)
            {
                var go = new GameObject("Room Presence");
                DontDestroyOnLoad(go);
                current = go.AddComponent<RoomPresence>();
            }
            current.code = code;
            current.uid = uid;
            current.next = 0;
        }

        /** The lobby takes the room back: it signs from now on. */
        public static void Release()
        {
            if (current != null) current.code = null;
        }

        /** The player is done with the room. */
        public static void Leave()
        {
            if (Code == null) return;
            Send(RoomService.Leave(current.code, current.uid));
            current.code = null;
        }

        void Update()
        {
            if (code == null || Time.realtimeSinceStartupAsDouble < next) return;
            next = Time.realtimeSinceStartupAsDouble + RoomService.Rules.HeartbeatMs / 1000.0;
            Send(Beat(code, uid));
        }

        static async Task Beat(string code, string uid)
        {
            var room = await RoomService.Read(code);
            if (room != null && Code == code) await RoomService.Heartbeat(code, room, uid);
        }

        static async void Send(Task task)
        {
            try
            {
                await task;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Room] " + e.Message);
            }
        }
    }
}
