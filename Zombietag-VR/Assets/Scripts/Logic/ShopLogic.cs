// Port of src/logic/shop.ts, plus what the shop and profile screens need from src/logic/progression.ts. Prices, level
// requirements and limits come from the shared JSON. A profile is the same JSON object the regular game saves: every
// change is made on a copy and fields this version does not know are carried along.
using System;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace ZombieTag.Logic
{
    public sealed class ShopResult
    {
        public bool Ok => Error == null;
        public JObject Profile;
        public string Error;
    }

    public sealed class ShopLogic
    {
        readonly JObject skins, outfits, filters, upgrades, abilities, rewards;

        public ShopLogic(JObject skins, JObject outfits, JObject filters, JObject upgrades, JObject abilities, JObject rewards)
        {
            this.skins = skins;
            this.outfits = outfits;
            this.filters = filters;
            this.upgrades = upgrades;
            this.abilities = abilities;
            this.rewards = rewards;
        }

        public static bool Has(JObject p, string list, JToken value) => ((JArray)p[list]).Any(v => JToken.DeepEquals(v, value));

        static ShopResult Fail(string error) => new ShopResult { Error = error };

        static ShopResult Done(JObject p) => new ShopResult { Profile = p };

        static JToken Find(JObject data, string list, string id) => data[list].FirstOrDefault(x => (string)x["id"] == id);

        static JObject Copy(JObject p) => (JObject)p.DeepClone();

        static void Add(JObject p, string list, JToken value) => ((JArray)p[list]).Add(value);

        static void Spend(JObject p, string currency, int amount) => p[currency] = (int)p[currency] - amount;

        int Level(JObject p) => Progression.Level(rewards, (int)p["xp"]).Level;

        static int MedalPrice(JToken item) => (int?)item["medalPrice"] ?? 0;

        /** Pays with medals when the item has a medal price, otherwise with coins. Returns the error, or null. */
        static string Pay(JObject p, JToken item)
        {
            var medals = MedalPrice(item);
            if (medals > 0)
            {
                if ((int)p["medals"] < medals) return "Not enough medals";
                Spend(p, "medals", medals);
                return null;
            }
            var price = (int)item["price"];
            if ((int)p["coins"] < price) return "Not enough coins";
            Spend(p, "coins", price);
            return null;
        }

        public ShopResult BuySkin(JObject profile, string id)
        {
            var skin = Find(skins, "skins", id);
            if (skin == null) return Fail("Skin not found");
            if ((string)skin["rarity"] == "exclusive") return Fail("Exclusive skin – it can only be won in a tournament");
            if (Has(profile, "ownedSkins", id)) return Fail("You already own this skin");
            if (MedalPrice(skin) > 0) return Fail("This skin can only be bought with medals");
            var p = Copy(profile);
            if ((int)p["coins"] < (int)skin["price"]) return Fail("Not enough coins");
            Spend(p, "coins", (int)skin["price"]);
            Add(p, "ownedSkins", id);
            return Done(p);
        }

        public ShopResult BuySkinWithMedals(JObject profile, string id)
        {
            var skin = Find(skins, "skins", id);
            if (skin == null || MedalPrice(skin) == 0) return Fail("Skin not found");
            if (Has(profile, "ownedSkins", id)) return Fail("You already own this skin");
            if ((int)profile["medals"] < MedalPrice(skin)) return Fail("Not enough medals");
            var p = Copy(profile);
            Spend(p, "medals", MedalPrice(skin));
            Add(p, "ownedSkins", id);
            return Done(p);
        }

        public ShopResult BuyOutfit(JObject profile, string id)
        {
            var o = Find(outfits, "outfits", id);
            if (o == null) return Fail("Item not found");
            if (Has(profile, "ownedOutfits", id)) return Fail("You already bought this item");
            if (Level(profile) < (int)o["minLevel"]) return Fail($"Requires level {(int)o["minLevel"]}");
            var p = Copy(profile);
            var error = Pay(p, o);
            if (error != null) return Fail(error);
            Add(p, "ownedOutfits", id);
            return Done(p);
        }

        public ShopResult BuyFilter(JObject profile, string id)
        {
            var f = Find(filters, "filters", id);
            if (f == null) return Fail("Filter not found");
            if (Has(profile, "ownedFilters", id)) return Fail("You already own this filter");
            var p = Copy(profile);
            var error = Pay(p, f);
            if (error != null) return Fail(error);
            Add(p, "ownedFilters", id);
            return Done(p);
        }

        public ShopResult BuyUpgrade(JObject profile, string id)
        {
            var def = Find(upgrades, "upgrades", id);
            if (def == null) return Fail("Upgrade not found");
            var cur = (int?)profile["upgrades"][id] ?? 0;
            if (cur >= (int)def["maxLevel"]) return Fail("This upgrade is maxed out");
            var need = (int)def["minLevels"][cur];
            if (Level(profile) < need) return Fail($"Requires player level {need}");
            var price = (int)def["prices"][cur];
            if ((int)profile["coins"] < price) return Fail("Not enough coins");
            var p = Copy(profile);
            Spend(p, "coins", price);
            p["upgrades"][id] = cur + 1;
            return Done(p);
        }

        public ShopResult BuyAbility(JObject profile, string id)
        {
            var price = abilities["prices"][id];
            if (price == null) return Fail("This ability is not for sale");
            if (Has(profile, "ownedAbilities", id)) return Fail("You already own this ability");
            if (Level(profile) < (int)price["minLevel"]) return Fail($"Requires level {(int)price["minLevel"]}");
            if ((int)profile["coins"] < (int)price["price"]) return Fail("Not enough coins");
            var p = Copy(profile);
            Spend(p, "coins", (int)price["price"]);
            Add(p, "ownedAbilities", id);
            return Done(p);
        }

        public ShopResult ConvertMedals(JObject profile, double medals)
        {
            if (medals <= 0 || medals != Math.Floor(medals)) return Fail("Invalid amount");
            if ((int)profile["medals"] < medals) return Fail("Not enough medals");
            var p = Copy(profile);
            Spend(p, "medals", (int)medals);
            p["coins"] = (int)p["coins"] + (int)medals * (int)rewards["medalToCoins"];
            return Done(p);
        }

        public ShopResult ToggleLoadout(JObject profile, string role, string id)
        {
            var ability = Find(abilities, "abilities", id);
            if (ability == null || (string)ability["role"] != role) return Fail("This ability does not fit this role");
            if (!Has(profile, "ownedAbilities", id)) return Fail("You do not own this ability");
            var p = Copy(profile);
            var current = (JArray)p["loadout"][role];
            var worn = current.FirstOrDefault(v => (string)v == id);
            var max = (int)abilities["maxLoadout"];
            if (worn != null)
            {
                if (current.Count <= 1) return Fail("You need at least one ability");
                worn.Remove();
            }
            else
            {
                if (current.Count >= max) return Fail($"You can equip up to {max} abilities");
                current.Add(id);
            }
            return Done(p);
        }

        /** The built-in or custom skin with this id; the first built-in one when it is gone. */
        public JToken FindSkin(JObject profile, string id) =>
            (profile?["customSkins"] as JArray)?.FirstOrDefault(s => (string)s["id"] == id)
            ?? Find(skins, "skins", id)
            ?? skins["skins"][0];

        /** [how far, target] of one entry of achievements.json. */
        public (int Value, int Target) AchievementProgress(JObject profile, JToken achievement)
        {
            var stat = (string)achievement["stat"];
            var target = (int)achievement["target"];
            var value = stat == "level" ? Level(profile)
                : stat == "skins" ? ((JArray)profile["ownedSkins"]).Count + ((JArray)profile["customSkins"]).Count
                : (int?)profile["stats"][stat] ?? 0;
            return (Math.Min(value, target), target);
        }

        /**
         * normalizeProfile: a saved account over a fresh one, so fields added later exist in old saves. Stats, upgrades,
         * loadout and missions are merged one level deeper. Renewing the missions comes with the missions screen.
         */
        public static JObject Normalize(JObject fresh, JObject saved)
        {
            var merged = Copy(fresh);
            if (saved == null) return merged;
            foreach (var field in saved.Properties())
            {
                if (field.Name is "stats" or "upgrades" or "loadout" or "missions")
                {
                    if (!(field.Value is JObject inner)) continue;
                    var target = merged[field.Name] as JObject ?? new JObject();
                    foreach (var entry in inner.Properties()) target[entry.Name] = entry.Value.DeepClone();
                    merged[field.Name] = target;
                }
                else merged[field.Name] = field.Value.DeepClone();
            }
            return merged;
        }

        /** m:ss, like formatSeconds. */
        public static string FormatSeconds(double seconds) => $"{(int)Math.Floor(seconds / 60)}:{(int)Math.Floor(seconds % 60):00}";
    }
}
