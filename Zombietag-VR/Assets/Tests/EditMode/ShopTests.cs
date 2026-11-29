// Replays the shop and profile answers recorded from the regular game (scripts/export-vr-logic-golden.ts).
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using ZombieTag.Logic;

namespace ZombieTag.Tests
{
    public class ShopTests
    {
        static JObject Read(string path) => JObject.Parse(File.ReadAllText(Path.Combine(Application.dataPath, path)));

        static ShopLogic Load() => new ShopLogic(Read("Shared/skins.json"), Read("Shared/outfits.json"), Read("Shared/filters.json"),
            Read("Shared/upgrades.json"), Read("Shared/abilities.json"), Read("Shared/rewards.json"));

        static ShopResult Run(ShopLogic shop, JObject profile, string action, JArray args)
        {
            var id = (string)args[0];
            switch (action)
            {
                case "buySkin": return shop.BuySkin(profile, id);
                case "buySkinWithMedals": return shop.BuySkinWithMedals(profile, id);
                case "buyOutfit": return shop.BuyOutfit(profile, id);
                case "buyFilter": return shop.BuyFilter(profile, id);
                case "buyUpgrade": return shop.BuyUpgrade(profile, id);
                case "buyAbility": return shop.BuyAbility(profile, id);
                case "convertMedals": return shop.ConvertMedals(profile, (double)args[0]);
                case "toggleLoadout": return shop.ToggleLoadout(profile, id, (string)args[1]);
                default: throw new AssertionException($"Unknown action {action}");
            }
        }

        [Test]
        public void BuysLikeTheRegularGame()
        {
            var golden = Read("Tests/Golden/shop.json");
            var shop = Load();
            var wrong = new List<string>();
            foreach (var c in golden["cases"])
            {
                var profile = (JObject)golden["profiles"][(int)c["profile"]];
                var before = profile.ToString();
                var got = Run(shop, profile, (string)c["action"], (JArray)c["args"]);
                var name = $"{c["action"]} {c["args"].ToString(Newtonsoft.Json.Formatting.None)} on profile {c["profile"]}";
                if (got.Error != (string)c["error"]) wrong.Add($"{name}: \"{got.Error}\" instead of \"{c["error"]}\"");
                else if (got.Ok && !JToken.DeepEquals(got.Profile, Apply(profile, (JObject)c["changed"]))) wrong.Add($"{name}: a different profile");
                Assert.AreEqual(before, profile.ToString(), $"{name} changed the profile it was given");
            }
            Assert.Greater(golden["cases"].Count(), 200, "the cases were not read");
            Assert.IsEmpty(wrong, $"{wrong.Count} different, first:\n{string.Join("\n", wrong.Take(8))}");
        }

        static JObject Apply(JObject profile, JObject changed)
        {
            var next = (JObject)profile.DeepClone();
            foreach (var field in changed.Properties()) next[field.Name] = field.Value.DeepClone();
            return next;
        }

        [Test]
        public void CountsProfileProgressLikeTheRegularGame()
        {
            var golden = Read("Tests/Golden/shop.json");
            var shop = Load();
            var achievements = (JArray)Read("Shared/achievements.json")["achievements"];
            for (var i = 0; i < golden["profiles"].Count(); i++)
            {
                var profile = (JObject)golden["profiles"][i];
                var got = achievements.Select(a => shop.AchievementProgress(profile, a)).Select(p => $"{p.Value}/{p.Target}").ToList();
                var expected = golden["progress"][i].Select(p => $"{p[0]}/{p[1]}").ToList();
                CollectionAssert.AreEqual(expected, got, $"profile {i}");
            }
            foreach (var time in golden["times"])
                Assert.AreEqual((string)time[1], ShopLogic.FormatSeconds((double)time[0]), $"{time[0]} seconds");
        }

        [Test]
        public void OldSavesKeepUnknownFieldsAndGainNewOnes()
        {
            var fresh = Read("Shared/profile.json");
            var saved = JObject.Parse("{\"coins\":7,\"stats\":{\"wins\":3},\"loadout\":{\"zombie\":[\"sniff\"]},\"madeBy\":\"the phone\"}");
            var p = ShopLogic.Normalize(fresh, saved);
            Assert.AreEqual(7, (int)p["coins"]);
            Assert.AreEqual(3, (int)p["stats"]["wins"]);
            Assert.AreEqual(0, (int)p["stats"]["matchesPlayed"]);
            Assert.AreEqual("sniff", (string)p["loadout"]["zombie"].Single());
            Assert.AreEqual(fresh["loadout"]["survivor"].Count(), p["loadout"]["survivor"].Count());
            Assert.AreEqual("the phone", (string)p["madeBy"]);
        }
    }
}
