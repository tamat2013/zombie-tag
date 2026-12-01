// Checks that the JSON exported from the regular game loads and has everything the VR version needs.
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using ZombieTag.Core;

namespace ZombieTag.Tests
{
    public class SharedDataTests
    {
        static GameData Load()
        {
            var dir = Path.Combine(Application.dataPath, "Shared");
            var files = new Dictionary<string, string>();
            foreach (var path in Directory.GetFiles(dir, "*.json", SearchOption.AllDirectories))
                files[Path.GetRelativePath(dir, path).Replace('\\', '/')] = File.ReadAllText(path);
            return GameData.Parse(files);
        }

        [Test]
        public void LoadsEveryFile()
        {
            var d = Load();
            Assert.AreEqual(48, d.Num("TILE"));
            Assert.AreEqual(28, d.MapCount);
            Assert.AreEqual(48, d.SkinCount);
            Assert.AreEqual(19, d.AbilityCount);
            Assert.AreEqual(16, d.Strings.Count);
        }

        [Test]
        public void MapsHaveFullRows()
        {
            foreach (var m in Load().Maps["maps"])
            {
                var rows = (Newtonsoft.Json.Linq.JArray)m["rows"];
                Assert.AreEqual((int)m["height"], rows.Count, (string)m["id"]);
                foreach (var r in rows) Assert.AreEqual((int)m["width"], ((string)r).Length, (string)m["id"]);
            }
        }

        [Test]
        public void HebrewIsTranslatedAndRtl()
        {
            var data = Load();
            Assert.AreEqual("אסוף", data.Strings["he"]["Claim"]);
            foreach (var l in data.Languages["languages"])
                Assert.AreEqual((string)l["code"] == "he" || (string)l["code"] == "ar", (bool)l["rtl"]);
        }
    }
}
