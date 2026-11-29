// F5 in VS Code (scripts/vr-run.js) drives the editor through this class:
//  - Unity closed: vr-run.js starts Unity with -executeMethod ZombieTag.EditorTools.PlayTest.Run.
//  - Unity already open on this project: vr-run.js writes Temp/zt-request.txt ("play" or "build-quest"),
//    and the watcher below picks it up within a second.
// A course id ("-zt-course obstacle_saw", or the request "play obstacle_saw") starts straight in that obstacle course.
// Play mode uses the headset when a Quest 3 is connected through Link / Air Link (or any OpenXR runtime),
// otherwise the desktop test mode (WASD, Q/E, space).
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using ZombieTag.Services;

namespace ZombieTag.EditorTools
{
    [InitializeOnLoad]
    public static class PlayTest
    {
        public const string RequestFile = "Temp/zt-request.txt";
        // SessionState, because entering Play mode reloads the scripts and clears static fields.
        const string CourseKey = "zt.course";
        static double nextCheck;

        static PlayTest()
        {
            EditorApplication.update += Watch;
            EditorApplication.playModeStateChanged += StartCourse;
        }

        static void StartCourse(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredPlayMode) return;
            var course = SessionState.GetString(CourseKey, "");
            if (course.Length == 0) return;
            SessionState.EraseString(CourseKey);
            Debug.Log($"[PlayTest] Starting the course {course}");
            MatchChoice.MapId = course;
            MatchChoice.Mode = "obstacle";
            MatchChoice.TournamentId = null;
            MatchChoice.Roster = null;
            MatchChoice.Room = null;
            MatchChoice.Finished = null;
            SceneManager.LoadScene("Run");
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
            else if (request.StartsWith("play ")) Play(request.Substring(5));
            else if (request == "build-quest") EditorApplication.delayCall += () => Builds.BuildQuestAndReport(false);
        }

        /** Entry point for -executeMethod (Unity started by F5). */
        public static void Run()
        {
            var args = Environment.GetCommandLineArgs();
            var at = Array.IndexOf(args, "-zt-course");
            var course = at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
            EditorApplication.delayCall += () => Play(course);
        }

        [MenuItem("Zombie Tag/Play From Menu Scene %#p")]
        public static void Play() => Play(null);

        static void Play(string course)
        {
            if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; EditorApplication.delayCall += () => Play(course); return; }
            if (!ProjectSetup.IsSetUp) ProjectSetup.Run();
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ProjectSetup.MenuScene);
            EditorApplication.ExecuteMenuItem("Window/General/Game"); // keyboard and mouse go to the game
            SessionState.SetString(CourseKey, course ?? "");
            EditorApplication.isPlaying = true;
        }
    }
}
