// Checks the C# translator against the answers recorded from the regular game (scripts/export-vr-logic-golden.ts).
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using ZombieTag.Logic;

namespace ZombieTag.Tests
{
    public class TranslatorTests
    {
        static Translator Load()
        {
            var tables = new Dictionary<string, Dictionary<string, string>>();
            foreach (var path in Directory.GetFiles(Path.Combine(Application.dataPath, "Shared", "strings"), "*.json"))
                tables[Path.GetFileNameWithoutExtension(path)] = JObject.Parse(File.ReadAllText(path)).ToObject<Dictionary<string, string>>();
            return new Translator(tables);
        }

        [Test]
        public void TranslatesLikeTheRegularGame()
        {
            var golden = JObject.Parse(File.ReadAllText(Path.Combine(Application.dataPath, "Tests/Golden/translate.json")));
            var inputs = golden["inputs"].Select(t => (string)t).ToList();
            var translator = Load();
            var wrong = new List<string>();
            foreach (var c in golden["cases"])
            {
                string lang = (string)c["lang"];
                int step = (int)c["step"];
                var expected = c["expected"].Select(t => (string)t).ToList();
                for (int i = 0; i < expected.Count; i++)
                {
                    var text = inputs[i * step];
                    var got = translator.Translate(text, lang);
                    if (got != expected[i]) wrong.Add($"{lang} \"{text}\": \"{got}\" instead of \"{expected[i]}\"");
                }
            }
            Assert.IsEmpty(wrong, $"{wrong.Count} different, first:\n{string.Join("\n", wrong.Take(8))}");
        }
    }
}
