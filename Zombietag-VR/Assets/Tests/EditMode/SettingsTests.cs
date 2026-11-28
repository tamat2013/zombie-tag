// The saved settings, the player level and the menu texts.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using ZombieTag.Logic;

namespace ZombieTag.Tests
{
    public class SettingsTests
    {
        static JObject Shared(string name) =>
            JObject.Parse(File.ReadAllText(Path.Combine(Application.dataPath, "Shared", name)));

        [Test]
        public void NothingSavedGivesTheDefaults()
        {
            var vr = VrPrefs.Load(Shared("vr.json"), null);
            Assert.IsTrue(vr.SpatialAudio);
            Assert.IsFalse(vr.SmoothTurn);
            Assert.AreEqual(45, vr.SnapAngle);
            Assert.IsFalse(vr.LeftFlashlight);
        }

        [Test]
        public void BrokenSavedValuesFallBack()
        {
            var data = Shared("vr.json");
            foreach (var saved in new[] { "not json", "{\"snapAngle\":17,\"turn\":5,\"spatialAudio\":\"no\",\"moveBy\":\"foot\"}" })
            {
                var vr = VrPrefs.Load(data, saved);
                Assert.AreEqual(45, vr.SnapAngle, saved);
                Assert.IsFalse(vr.SmoothTurn, saved);
                Assert.IsTrue(vr.SpatialAudio, saved);
                Assert.IsFalse(vr.WalkByHand, saved);
            }
        }

        [Test]
        public void SettingsSurviveSaving()
        {
            var data = Shared("vr.json");
            var vr = VrPrefs.Load(data, null);
            vr.SpatialAudio = false;
            vr.SmoothTurn = true;
            vr.SnapAngle = 90;
            vr.TurnSpeed = 150;
            vr.WalkByHand = true;
            vr.Seated = true;
            vr.LeftFlashlight = true;
            Assert.AreEqual(vr.Save(), VrPrefs.Load(data, vr.Save()).Save());

            var settings = Shared("settings.json");
            var sound = AudioPrefs.Load(settings, "{\"music\":3,\"sfx\":-1,\"muted\":true}");
            Assert.AreEqual(1, sound.Music);
            Assert.AreEqual(0, sound.Sfx);
            Assert.IsTrue(sound.Muted);
            Assert.AreEqual(sound.Save(), AudioPrefs.Load(settings, sound.Save()).Save());
        }

        [Test]
        public void LevelsFollowTheXpTable()
        {
            var rewards = Shared("rewards.json");
            var first = (int)rewards["xpToNext"][0];
            Assert.AreEqual(1, Progression.Level(rewards, 0).Level);
            Assert.AreEqual(1, Progression.Level(rewards, first - 1).Level);
            Assert.AreEqual(2, Progression.Level(rewards, first).Level);
            var top = Progression.Level(rewards, int.MaxValue);
            Assert.AreEqual((int)rewards["maxLevel"], top.Level);
            Assert.AreEqual(1, top.Progress);
        }

        /** A text typed into a screen that the regular game does not have would stay English in every language. */
        [Test]
        public void EveryMenuTextIsTranslated()
        {
            var tables = new Dictionary<string, Dictionary<string, string>>();
            foreach (var path in Directory.GetFiles(Path.Combine(Application.dataPath, "Shared", "strings"), "*.json"))
                tables[Path.GetFileNameWithoutExtension(path)] = JObject.Parse(File.ReadAllText(path)).ToObject<Dictionary<string, string>>();
            var translator = new Translator(tables);
            var literal = new Regex("(?:\\bText\\(\\w+, |\\bT\\()\"([^\"]+)\"");
            var texts = Directory.GetFiles(Path.Combine(Application.dataPath, "Scripts", "UI"), "*.cs", SearchOption.AllDirectories)
                .SelectMany(path => literal.Matches(File.ReadAllText(path)).Cast<Match>().Select(m => m.Groups[1].Value))
                .Where(text => text != "ZOMBIE TAG")
                .Distinct().ToList();
            Assert.Greater(texts.Count, 8, "the screens were not read");
            var missing = texts.Where(text => translator.Translate(text, "he") == text).ToList();
            Assert.IsEmpty(missing, "No Hebrew for: " + string.Join(" | ", missing));
        }
    }
}
