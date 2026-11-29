// Firebase over its REST APIs (the Firebase Unity SDK does not support Windows players). The keys are in
// StreamingAssets/firebase.json, written by the build from the repository's .env and never committed. Without that file
// the game runs offline, like the regular game without its keys.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;
using ZombieTag.Logic;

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

        /** Realtime Database, or null when the project has none. */
        public static string DatabaseUrl
        {
            get
            {
                if (config == null) return null;
                if (!string.IsNullOrEmpty(Emulator)) return $"http://{Emulator}:9000";
                var url = (string)config["databaseURL"];
                return string.IsNullOrEmpty(url) ? null : url.TrimEnd('/');
            }
        }

        /** The emulator serves every database on one address and is told which by name; null online. */
        public static string DatabaseNamespace =>
            config == null || string.IsNullOrEmpty(Emulator) ? null : (string)config["projectId"] + "-default-rtdb";

        static string Google(string host, int emulatorPort) =>
            string.IsNullOrEmpty(Emulator) ? "https://" + host : $"http://{Emulator}:{emulatorPort}/{host}";

        static string Key => "?key=" + Uri.EscapeDataString((string)config["apiKey"]);

        /** An Identity Toolkit call such as "accounts:signUp". */
        public static Task<Reply> Auth(string method, JObject body) =>
            Send("POST", Google("identitytoolkit.googleapis.com", 9099) + "/v1/" + method + Key, body.ToString(Formatting.None), "application/json", null);

        public static Task<Reply> Refresh(string refreshToken) =>
            Send("POST", Google("securetoken.googleapis.com", 9099) + "/v1/token" + Key,
                "grant_type=refresh_token&refresh_token=" + Uri.EscapeDataString(refreshToken), "application/x-www-form-urlencoded", null);

        static string Database => $"projects/{(string)config["projectId"]}/databases/(default)/documents/";

        static string Documents => (string.IsNullOrEmpty(Emulator) ? "https://firestore.googleapis.com" : $"http://{Emulator}:8080")
            + "/v1/" + Database;

        public static Task<Reply> GetDocument(string path, string idToken) => Send("GET", Documents + path, null, null, idToken);

        /** Writes a document; with a `mask` only the named fields change. */
        public static Task<Reply> PatchDocument(string path, JObject document, string mask, string idToken) =>
            Send("PATCH", Documents + path + (string.IsNullOrEmpty(mask) ? "" : "?" + mask), document.ToString(Formatting.None), "application/json", idToken);

        /**
         * Merges `data` into a document (creating it) and adds `by` to its number `field`, in one write: the regular game's
         * setDoc with merge and increment().
         */
        public static Task<Reply> Increment(string path, JObject data, string field, long by, string idToken)
        {
            var write = new JObject
            {
                ["update"] = new JObject { ["name"] = Database + path, ["fields"] = CloudData.Fields(data) },
                ["updateMask"] = new JObject { ["fieldPaths"] = new JArray(data.Properties().Select(p => p.Name)) },
                ["updateTransforms"] = new JArray(new JObject
                {
                    ["fieldPath"] = field,
                    ["increment"] = new JObject { ["integerValue"] = by.ToString(CultureInfo.InvariantCulture) },
                }),
            };
            return Post(":commit", new JObject { ["writes"] = new JArray(write) }, idToken);
        }

        static JObject Query(string collection) =>
            new JObject { ["from"] = new JArray(new JObject { ["collectionId"] = collection }) };

        static Task<Reply> Post(string method, JObject body, string idToken) =>
            Send("POST", Documents.TrimEnd('/') + method, body.ToString(Formatting.None), "application/json", idToken);

        /**
         * The documents of a collection with the highest `field`, or null when the server refused or was not reached.
         * `parent` is the document the collection is under, such as "tournaments/rush-1".
         */
        public static async Task<List<JObject>> Top(string collection, string field, int limit, string idToken, string parent = null)
        {
            var query = Query(collection);
            query["orderBy"] = new JArray(new JObject { ["field"] = new JObject { ["fieldPath"] = field }, ["direction"] = "DESCENDING" });
            query["limit"] = limit;
            var reply = await Post((parent == null ? "" : "/" + parent) + ":runQuery", new JObject { ["structuredQuery"] = query }, idToken);
            return !reply.Ok || reply.Body?["items"] == null
                ? null
                : reply.Body["items"].Select(i => i["document"] as JObject).Where(d => d != null).Select(CloudData.Read).ToList();
        }

        /** At most `limit` documents whose text `field` is one of `values`, or null when that could not be asked. */
        public static async Task<List<JObject>> WhereIn(string collection, string field, IEnumerable<string> values, int limit, string idToken)
        {
            var query = Query(collection);
            query["where"] = new JObject
            {
                ["fieldFilter"] = new JObject
                {
                    ["field"] = new JObject { ["fieldPath"] = field },
                    ["op"] = "IN",
                    ["value"] = new JObject
                    {
                        ["arrayValue"] = new JObject { ["values"] = new JArray(values.Select(v => new JObject { ["stringValue"] = v })) },
                    },
                },
            };
            query["limit"] = limit;
            var reply = await Post(":runQuery", new JObject { ["structuredQuery"] = query }, idToken);
            return !reply.Ok || reply.Body?["items"] == null
                ? null
                : reply.Body["items"].Select(i => i["document"] as JObject).Where(d => d != null).Select(CloudData.Read).ToList();
        }

        /** How many documents have a higher `field` than `value`; -1 when that could not be asked. */
        public static async Task<long> CountAbove(string collection, string field, long value, string idToken)
        {
            var query = Query(collection);
            query["where"] = new JObject
            {
                ["fieldFilter"] = new JObject
                {
                    ["field"] = new JObject { ["fieldPath"] = field },
                    ["op"] = "GREATER_THAN",
                    ["value"] = new JObject { ["integerValue"] = value.ToString(CultureInfo.InvariantCulture) },
                },
            };
            var body = new JObject
            {
                ["structuredAggregationQuery"] = new JObject
                {
                    ["structuredQuery"] = query,
                    ["aggregations"] = new JArray(new JObject { ["alias"] = "n", ["count"] = new JObject() }),
                },
            };
            var reply = await Post(":runAggregationQuery", body, idToken);
            var counted = reply.Ok ? reply.Body?["items"]?.FirstOrDefault()?["result"]?["aggregateFields"]?["n"]?["integerValue"] : null;
            return counted == null ? -1 : long.Parse((string)counted, CultureInfo.InvariantCulture);
        }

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
                // Queries answer with a list; it is put under "items".
                if (!string.IsNullOrEmpty(text))
                    reply.Body = text.TrimStart().StartsWith("[") ? new JObject { ["items"] = JArray.Parse(text) } : JObject.Parse(text);
            }
            catch (JsonException)
            {
                reply.Body = null;
            }
            return reply;
        }
    }
}
