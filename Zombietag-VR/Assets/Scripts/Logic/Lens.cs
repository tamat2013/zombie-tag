// Flashlight lenses (VR only; src/data/vrFlashlight.ts through flashlight.json). Buying and fitting them changes two
// profile fields only this version reads, `vrOwnedLenses` and `vrLens`; everything else on the profile is carried along.
using System.Linq;
using Newtonsoft.Json.Linq;

namespace ZombieTag.Logic
{
    public static class Lenses
    {
        public const string OwnedKey = "vrOwnedLenses", FittedKey = "vrLens";

        static JToken Find(JObject data, string id) => data["lenses"].FirstOrDefault(l => (string)l["id"] == id);

        public static bool Owns(JObject data, JObject profile, string id) =>
            id == (string)data["defaultLens"] || (profile[OwnedKey] is JArray owned && owned.Any(v => (string)v == id));

        /** The lens on the flashlight: the fitted one, or the plain one. */
        public static JToken Fitted(JObject data, JObject profile)
        {
            var id = (string)profile[FittedKey];
            var lens = id == null || !Owns(data, profile, id) ? null : Find(data, id);
            return lens ?? Find(data, (string)data["defaultLens"]);
        }

        public static ShopResult Buy(JObject data, JObject profile, string id)
        {
            var lens = Find(data, id);
            if (lens == null) return new ShopResult { Error = "Item not found" };
            if (Owns(data, profile, id)) return new ShopResult { Error = "You already own this item" };
            var price = (int)lens["price"];
            if ((int)profile["coins"] < price) return new ShopResult { Error = "Not enough coins" };
            var next = (JObject)profile.DeepClone();
            next["coins"] = (int)next["coins"] - price;
            if (!(next[OwnedKey] is JArray owned)) next[OwnedKey] = owned = new JArray();
            owned.Add(id);
            next[FittedKey] = id; // a new lens goes straight on
            return new ShopResult { Profile = next };
        }
    }
}
