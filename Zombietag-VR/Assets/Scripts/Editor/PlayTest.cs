// F5 in VS Code (scripts/vr-run.js) drives the editor through this class:
//  - Unity closed: vr-run.js starts Unity with -executeMethod ZombieTag.EditorTools.PlayTest.Run.
//  - Unity already open on this project: vr-run.js writes Temp/zt-request.txt ("play" or "build-quest"),
//    and the watcher below picks it up within a second.
// Play mode uses the headset when a Quest 3 is connected through Link / Air Link (or any OpenXR runtime),
// otherwise the desktop test mode (WASD, Q/E, space).
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ZombieTag.EditorTools
{
    [InitializeOnLoad]
    public static class PlayTest
    {
        public const string RequestFile = "Temp/zt-request.txt";
        static double nextCheck;

        static PlayTest()
        {
            EditorApplication.update += Watch;
        }

        static void Watch()
        {
            if (EditorApplication.timeSinceStartup < nextCheck) return;
            nextCheck = EditorApplication.timeSinceStartup + 1;
            if (!File.Exists(RequestFile) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            // Pick up code changed outside Unity first; if that starts a compile, handle the request after it.
            if (!EditorApplication.isPlaying) AssetDatabase.Refresh();
            if (EditorApplication.isCompiling) return;
            var request = File.ReadAllText(RequestFile).Trim();
            File.Delete(RequestFile);
            Debug.Log($"[PlayTest] Request from VS Code: {request}");
            if (request == "play") Play();
            else if (request == "build-quest") EditorApplication.delayCall += () => Builds.BuildQuestAndReport(false);
        }

        /** Entry point for -executeMethod (Unity started by F5). */
        public static void Run() => EditorApplication.delayCall += Play;

        [MenuItem("Zombie Tag/Play From Menu Scene %#p")]
        public static void Play()
        {
            if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; EditorApplication.delayCall += Play; return; }
            if (!ProjectSetup.IsSetUp) ProjectSetup.Run();
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ProjectSetup.MenuScene);
            EditorApplication.ExecuteMenuItem("Window/General/Game"); // keyboard and mouse go to the game
            EditorApplication.isPlaying = true;
        }
    }
}
