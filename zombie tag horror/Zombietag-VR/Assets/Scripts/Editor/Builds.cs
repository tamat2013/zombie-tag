// Player builds. Batch mode:
//   Unity -batchmode -quit -projectPath Zombietag-VR -buildTarget Android -executeMethod ZombieTag.EditorTools.Builds.BuildQuest
//   Unity -batchmode -quit -projectPath Zombietag-VR -buildTarget Win64   -executeMethod ZombieTag.EditorTools.Builds.BuildPC
// Every build writes Builds/last-build.txt ("ok <path>" or "fail <reason>") so scripts/vr-run.js can follow it.
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ZombieTag.EditorTools
{
    public static class Builds
    {
        public const string QuestApk = "Builds/ZombieTag-VR-Quest.apk";
        public const string PcExe = "Builds/PC/ZombieTagVR.exe";
        public const string ResultFile = "Builds/last-build.txt";

        [MenuItem("Zombie Tag/Build/Meta Quest (APK)")]
        public static void BuildQuest() => BuildQuestAndReport(Application.isBatchMode);

        [MenuItem("Zombie Tag/Build/PC VR (Windows)")]
        public static void BuildPC() => Build(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64, PcExe, Application.isBatchMode);

        public static void BuildQuestAndReport(bool exitWhenDone)
        {
            EditorUserBuildSettings.androidBuildSystem = AndroidBuildSystem.Gradle;
            EditorUserBuildSettings.buildAppBundle = false;
            Build(BuildTargetGroup.Android, BuildTarget.Android, QuestApk, exitWhenDone);
        }

        static readonly (string Env, string Name)[] FirebaseKeys =
        {
            ("EXPO_PUBLIC_FIREBASE_API_KEY", "apiKey"), ("EXPO_PUBLIC_FIREBASE_PROJECT_ID", "projectId"),
            ("EXPO_PUBLIC_FIREBASE_DATABASE_URL", "databaseURL"), ("EXPO_PUBLIC_FIREBASE_EMULATOR_HOST", "emulatorHost"),
        };

        /**
         * StreamingAssets/firebase.json from the .env the regular game uses (not committed, either of them). Without a
         * .env the file that is there stays.
         */
        // Playing in the editor (F5) needs the keys too, not only a build.
        [InitializeOnLoadMethod]
        static void KeysForPlayMode()
        {
            if (!UnityEngine.Application.isBatchMode) EditorApplication.delayCall += WriteFirebaseConfig;
        }

        [MenuItem("Zombie Tag/Write Firebase keys from .env")]
        public static void WriteFirebaseConfig()
        {
            const string env = "../../.env", folder = "Assets/StreamingAssets";
            if (!File.Exists(env)) return;
            var values = File.ReadAllLines(env)
                .Select(l => l.Trim())
                .Where(l => !l.StartsWith("#") && l.Contains('='))
                .GroupBy(l => l.Substring(0, l.IndexOf('=')).Trim())
                .ToDictionary(g => g.Key, g => g.Last().Substring(g.Last().IndexOf('=') + 1).Trim().Trim('"', '\''));
            var json = new Newtonsoft.Json.Linq.JObject();
            foreach (var (key, name) in FirebaseKeys)
                if (values.TryGetValue(key, out var value) && value.Length > 0) json[name] = value;
            if (json["apiKey"] == null || json["projectId"] == null) return;
            Directory.CreateDirectory(folder);
            if (File.Exists(folder + "/firebase.json") && File.ReadAllText(folder + "/firebase.json") == json.ToString()) return;
            File.WriteAllText(folder + "/firebase.json", json.ToString());
            AssetDatabase.ImportAsset(folder + "/firebase.json");
        }

        static void Build(BuildTargetGroup group, BuildTarget target, string path, bool exitWhenDone)
        {
            Directory.CreateDirectory("Builds");
            if (File.Exists(ResultFile)) File.Delete(ResultFile);
            string result;
            try
            {
                ProjectSetup.Run();
                SharedDataPostprocessor.Refresh(); // every shared file ships, a new one too
                WriteFirebaseConfig();
                if (EditorUserBuildSettings.activeBuildTarget != target) EditorUserBuildSettings.SwitchActiveBuildTarget(group, target);
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                    locationPathName = path,
                    target = target,
                    targetGroup = group,
                    options = BuildOptions.None,
                });
                var s = report.summary;
                result = s.result == BuildResult.Succeeded
                    ? $"ok {Path.GetFullPath(path)}"
                    : $"fail {s.result}: {s.totalErrors} errors";
                Debug.Log($"[Builds] {target}: {result} ({s.totalSize / (1024 * 1024)} MB, {s.totalTime})");
            }
            catch (System.Exception e)
            {
                result = "fail " + e.Message;
                Debug.LogException(e);
            }
            File.WriteAllText(ResultFile, result);
            if (exitWhenDone) EditorApplication.Exit(result.StartsWith("ok") ? 0 : 1);
        }
    }
}
