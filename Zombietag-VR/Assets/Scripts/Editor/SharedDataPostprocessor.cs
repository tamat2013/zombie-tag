// Keeps Resources/SharedDataBundle pointing at every JSON file in Assets/Shared, so the files ship in builds.
using System.Linq;
using UnityEditor;
using UnityEngine;
using ZombieTag.Services;

namespace ZombieTag.EditorTools
{
    public sealed class SharedDataPostprocessor : AssetPostprocessor
    {
        const string SharedDir = "Assets/Shared/";
        const string BundlePath = "Assets/Resources/SharedDataBundle.asset";

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (imported.Concat(deleted).Concat(moved).Concat(movedFrom).Any(p => p.StartsWith(SharedDir)))
                EditorApplication.delayCall += Refresh;
        }

        [MenuItem("Zombie Tag/Refresh Shared Data")]
        public static void Refresh()
        {
            var bundle = AssetDatabase.LoadAssetAtPath<SharedDataBundle>(BundlePath);
            if (bundle == null)
            {
                System.IO.Directory.CreateDirectory("Assets/Resources");
                bundle = ScriptableObject.CreateInstance<SharedDataBundle>();
                AssetDatabase.CreateAsset(bundle, BundlePath);
            }
            bundle.files = AssetDatabase.FindAssets("t:TextAsset", new[] { "Assets/Shared" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.EndsWith(".json"))
                .OrderBy(p => p)
                .Select(p => new SharedDataBundle.Entry { path = p.Substring(SharedDir.Length), asset = AssetDatabase.LoadAssetAtPath<TextAsset>(p) })
                .ToList();
            EditorUtility.SetDirty(bundle);
            AssetDatabase.SaveAssets();
        }
    }
}
