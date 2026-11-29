// Firebase over its REST APIs (the Firebase Unity SDK does not support Windows players). The keys are in
// StreamingAssets/firebase.json, written by the build from the repository's .env and never committed. Without that file
// the game runs offline, like the regular game without its keys.
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

namespace ZombieTag.Services
{
    public static class Cloud
    {
        public const string ConfigFile = "firebase.json";
        const int TimeoutSeconds = 15;

        public struct Reply
        {
            /** 0 when the server was not reached. */
            public long Status;
            public JObject Body;
            public bool Ok => Status >= 200 && Status < 300;
            public string Error => (string)Body?["error"]?["message"] ?? (Status == 0 ? "auth/network-request-failed" : "HTTP " + Status);
        }

        static Task loading;
        static JObject config;

        /** Whether there is a Firebase project to talk to. Right after `Load` has finished. */
        public static bool Configured => config != null;

        public static Task Load() => loading ??= Read();

        /** Test runs never reach a real project. */
        static bool ForcedOffline => Application.isBatchMode || Environment.GetCommandLineArgs().Any(a => a is "-zt-shots" or "-zt-offline");

        static async Task Read()
        {
            var args = Environment.GetCommandLineArgs();
            var i = Array.IndexOf(args, "-zt-firebase"); // another config file, for tests against the local emulators
            var path = i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
            if (path == null && ForcedOffline) return;
            path ??= Path.Combine(Application.streamingAssetsPath, ConfigFile);
            var text = "";
            if (path.Contains("://")) // inside the APK
            {
                using var request = UnityWebRequest.Get(path);
                await request.SendWebRequest();
                if (request.result == UnityWebRequest.Result.Success) text = request.downloadHandler.text;
            }
            else if (File.Exists(path)) text = File.ReadAllText(path);
            if (text.Length == 0) return;
            try
            {
                var read = JObject.Parse(text);
                if (!string.IsNullOrEmpty((string)read["apiKey"]) && !string.IsNullOrEmpty((string)read["projectId"])) config = read;
            }
            catch (JsonException e)
            {
                Debug.LogError("[Cloud] firebase.json cannot be read: " + e.Message);
            }
        }

        static string Emulator => (string)config["emulatorHost"];

        static string Google(string host, int emulatorPort) =>
            string.IsNullOrEmpty(Emulator) ? "https://" + host : $"http://{Emulator}:{emulatorPort}/{host}";

        static string Key => "?key=" + Uri.EscapeDataString((string)config["apiKey"]);

        /** An Identity Toolkit call such as "accounts:signUp". */
        public static Task<Reply> Auth(string method, JObject body) =>
            Send("POST", Google("identitytoolkit.googleapis.com", 9099) + "/v1/" + method + Key, body.ToString(Formatting.None), "application/json", null);

        public static Task<Reply> Refresh(string refreshToken) =>
            Send("POST", Google("securetoken.googleapis.com", 9099) + "/v1/token" + Key,
                "grant_type=refresh_token&refresh_token=" + Uri.EscapeDataString(refreshToken), "application/x-www-form-urlencoded", null);

        static string Documents => (string.IsNullOrEmpty(Emulator) ? "https://firestore.googleapis.com" : $"http://{Emulator}:8080")
            + $"/v1/projects/{(string)config["projectId"]}/databases/(default)/documents/";

        public static Task<Reply> GetDocument(string path, string idToken) => Send("GET", Documents + path, null, null, idToken);

        /** Writes a document; with a `mask` only the named fields change. */
        public static Task<Reply> PatchDocument(string path, JObject document, string mask, string idToken) =>
            Send("PATCH", Documents + path + (string.IsNullOrEmpty(mask) ? "" : "?" + mask), document.ToString(Formatting.None), "application/json", idToken);

        static async Task<Reply> Send(string method, string url, string body, string type, string idToken)
        {
            using var request = new UnityWebRequest(url, method)
            {
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = TimeoutSeconds,
            };
            if (body != null)
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                request.SetRequestHeader("Content-Type", type);
            }
            if (idToken != null) request.SetRequestHeader("Authorization", "Bearer " + idToken);
            await request.SendWebRequest();
            var reply = new Reply { Status = request.responseCode };
            if (request.result == UnityWebRequest.Result.ConnectionError) reply.Status = 0;
            try
            {
                var text = request.downloadHandler.text;
                if (!string.IsNullOrEmpty(text)) reply.Body = JObject.Parse(text);
            }
            catch (JsonException)
            {
                reply.Body = null;
            }
            return reply;
        }
    }
}
