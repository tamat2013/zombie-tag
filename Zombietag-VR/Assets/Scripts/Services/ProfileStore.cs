// The signed in player's profile, saved as the same JSON the regular game saves (src/services/profileService.ts):
// Firestore `users/{uid}` online with a copy on the device, the device alone offline. Fields this version does not know
// are kept. A made up profile is never sent over one the server could not be asked about.
using System;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using ZombieTag.Logic;

namespace ZombieTag.Services
{
    public static class ProfileStore
    {
        const string DeviceKey = "zt.profile";

        static ShopLogic shop;
        static Missions missions;
        static Tournaments tournaments;
        static MatchRewards rewards;
        static JObject current;
        // The profile in memory is the player's real one (read from the server or from the copy of it).
        static bool trusted = true;
        static bool sending, unsent;
        static string boardSent;

        /** Raised when the profile of the server replaced the one on the screen. */
        public static event Action Loaded;

        /** Where this player's copy is saved. The device guest keeps the place used before there were accounts. */
        public static string Key
        {
            get
            {
                var user = Account.Current;
                return user == null || user.Uid == Account.LocalGuestUid ? DeviceKey : DeviceKey + "." + user.Uid;
            }
        }

        public static ShopLogic Shop => shop ??= new ShopLogic(Settings.Data.Skins, Settings.Data.Outfits, Settings.Data.Filters,
            Settings.Data.Upgrades, Settings.Data.Abilities, Settings.Data.Rewards);

        public static Missions Missions => missions ??= new Missions(Settings.Data.Missions);

        public static Tournaments Tournaments => tournaments ??= new Tournaments(Settings.Data.Tournaments);

        public static MatchRewards Rewards => rewards ??= new MatchRewards(Settings.Data.Rewards, Settings.Data.Achievements,
            Settings.Data.Maps, Shop, Tournaments);

        public static double Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() + ClockShift;
        /** Only the screenshot tour moves the clock, to reach a tournament that is not live yet. */
        public static double ClockShift;

        public static JObject Current => current ??= Renewed(Cached() ?? Fresh());

        /** Daily and weekly missions start over when their day or week has passed, as in the regular game. */
        static JObject Renewed(JObject profile) => Missions.Ensure(profile, Now);

        /** Saves the new day or week of the missions when one started while the game was open. */
        public static void Renew()
        {
            var renewed = Renewed(Current);
            if (renewed != Current) Save(renewed);
        }

        public static string Name
        {
            get
            {
                var name = (string)Current["displayName"];
                return string.IsNullOrEmpty(name) ? (string)Settings.Data.Ui["guestName"] : name;
            }
        }

        public static void Save(JObject next)
        {
            current = next = Renewed(next);
            if (trusted) Keep(next);
            if (Account.Current?.IsCloud != true) return;
            if (trusted) _ = Send();
            else _ = Load(); // ask the server again first
        }

        /** Reads the saved account again (after something else changed it). */
        public static void Reload()
        {
            current = null;
            trusted = true;
            boardSent = null;
        }

        /** Gets the profile of a Firebase user from the server; a new player's profile is made and sent. */
        public static async Task Load()
        {
            var user = Account.Current;
            if (user == null || !user.IsCloud) return;
            var token = await Account.Token();
            var reply = token == null ? default : await Cloud.GetDocument("users/" + user.Uid, token);
            if (Account.Current != user)
            {
                if (Account.Current == null) Loaded?.Invoke(); // the server ended the session
                return;
            }
            if (reply.Ok)
            {
                current = Renewed(Complete(CloudData.Read(reply.Body), user));
                trusted = true;
                Keep(current);
                _ = SendBoard(token);
            }
            else if (reply.Status == 404)
            {
                current = Renewed(Cached() ?? Fresh());
                trusted = true;
                Keep(current);
                await Send();
            }
            else
            {
                var cached = Cached();
                current = cached != null ? Renewed(cached) : Current;
                trusted = cached != null;
                Debug.LogWarning("[Profile] Profile load failed, using the copy on this device");
            }
            Loaded?.Invoke();
        }

        static JObject Cached()
        {
            var json = PlayerPrefs.GetString(Key, "");
            if (json.Length == 0) return null;
            try
            {
                return Complete(JObject.Parse(json), Account.Current);
            }
            catch (JsonException e)
            {
                Debug.LogError("[Profile] The saved profile cannot be read: " + e.Message);
                return null;
            }
        }

        /** The saved fields over a new player's profile, so profiles from older versions keep working. */
        static JObject Complete(JObject saved, User user)
        {
            var merged = ShopLogic.Normalize(Settings.Data.Profile, saved);
            if (user != null) merged["uid"] = user.Uid;
            return merged;
        }

        static JObject Fresh()
        {
            var fresh = ShopLogic.Normalize(Settings.Data.Profile, null);
            fresh["createdAt"] = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var user = Account.Current;
            if (user == null) return fresh;
            fresh["uid"] = user.Uid;
            fresh["displayName"] = user.Name;
            fresh["email"] = user.Email;
            return fresh;
        }

        static void Keep(JObject profile)
        {
            PlayerPrefs.SetString(Key, profile.ToString(Formatting.None));
            PlayerPrefs.Save();
        }

        /** One write at a time, always of the newest profile. */
        static async Task Send()
        {
            unsent = true;
            if (sending) return;
            sending = true;
            try
            {
                while (unsent)
                {
                    unsent = false;
                    var user = Account.Current;
                    var token = await Account.Token();
                    if (token == null || user == null || Account.Current != user) break;
                    var profile = (JObject)Current.DeepClone();
                    if ((string)profile["uid"] != user.Uid) break;
                    var reply = await Cloud.PatchDocument("users/" + user.Uid, CloudData.Document(profile), CloudData.Mask(profile), token);
                    if (!reply.Ok) Debug.LogWarning("[Profile] Profile sync failed (kept on this device): " + reply.Error);
                    if (Account.Current == user) await SendBoard(token);
                }
            }
            finally
            {
                sending = false;
            }
        }

        /** The player's public row of the leaderboard, when something public changed. */
        static async Task SendBoard(string token)
        {
            var user = Account.Current;
            if (user == null) return;
            var entry = CloudData.BoardEntry(Current, (int)Settings.Data.Settings["leaderboard"]["nameMax"]);
            var signature = entry.ToString(Formatting.None);
            if (signature == boardSent || (string)entry["uid"] != user.Uid) return;
            var reply = await Cloud.PatchDocument("leaderboard/" + user.Uid, CloudData.Document(entry), null, token);
            if (reply.Ok) boardSent = signature;
            else Debug.LogWarning("[Profile] Leaderboard sync failed: " + reply.Error);
        }
    }
}
