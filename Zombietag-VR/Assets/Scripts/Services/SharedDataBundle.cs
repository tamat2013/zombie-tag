// Holds references to every JSON file in Assets/Shared so they ship inside the build (Quest APK and PC).
// Filled automatically by the editor (SharedDataPostprocessor) whenever Assets/Shared changes.
using System.Collections.Generic;
using UnityEngine;
using ZombieTag.Core;

namespace ZombieTag.Services
{
    public sealed class SharedDataBundle : ScriptableObject
    {
        public const string ResourcePath = "SharedDataBundle";

        [System.Serializable]
        public struct Entry
        {
            public string path;
            public TextAsset asset;
        }

        public List<Entry> files = new List<Entry>();

        static GameData cached;

        /** Loads (once) all game data shipped with the app. */
        public static GameData Load()
        {
            if (cached != null) return cached;
            var bundle = Resources.Load<SharedDataBundle>(ResourcePath);
            if (bundle == null) throw new System.InvalidOperationException("SharedDataBundle missing: run Zombie Tag > Setup Project");
            var texts = new Dictionary<string, string>();
            foreach (var e in bundle.files) if (e.asset != null) texts[e.path] = e.asset.text;
            cached = GameData.Parse(texts);
            return cached;
        }
    }
}
