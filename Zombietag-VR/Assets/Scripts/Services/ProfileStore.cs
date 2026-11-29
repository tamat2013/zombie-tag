// The player's account on this headset or PC, saved as the same JSON the regular game saves. Accounts and cloud sync are
// not ported yet, so this is the local guest. Fields this version does not know are kept.
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using ZombieTag.Logic;

namespace ZombieTag.Services
{
    public static class ProfileStore
    {
        public const string Key = "zt.profile";

        static ShopLogic shop;
        static JObject current;

        public static ShopLogic Shop => shop ??= new ShopLogic(Settings.Data.Skins, Settings.Data.Outfits, Settings.Data.Filters,
            Settings.Data.Upgrades, Settings.Data.Abilities, Settings.Data.Rewards);

        public static JObject Current => current ??= Load();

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
            current = next;
            PlayerPrefs.SetString(Key, next.ToString(Formatting.None));
            PlayerPrefs.Save();
        }

        /** Reads the saved account again (after something else changed it). */
        public static void Reload() => current = null;

        static JObject Load()
        {
            var json = PlayerPrefs.GetString(Key, "");
            JObject saved = null;
            if (json.Length > 0)
            {
                try
                {
                    saved = JObject.Parse(json);
                }
                catch (JsonException e)
                {
                    Debug.LogError("[Profile] The saved profile cannot be read: " + e.Message);
                }
            }
            return ShopLogic.Normalize(Settings.Data.Profile, saved);
        }
    }
}
