// Realtime Database over its REST API: reads, writes, conditional writes and a live stream. Uses the same project and
// keys as the rest of the cloud (Cloud.cs).
using System;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;
using ZombieTag.Logic;

namespace ZombieTag.Services
{
    public static class Realtime
    {
        const int TimeoutSeconds = 15;
        const double SilenceSeconds = 70; // the server sends a keep-alive every 30

        public struct Reply
        {
            /** 0 when the server was not reached. */
            public long Status;
            /** Null both for nothing at that path and for an unreadable answer. */
            public JToken Body;
            public string ETag;
            public bool Ok => Status >= 200 && Status < 300;
        }

        /** Stands for the server's clock in a written value. */
        public static JObject ServerTime => new JObject { [".sv"] = "timestamp" };

        public static Task<Reply> Get(string path, string idToken, bool etag = false) => Send("GET", path, null, idToken, etag, null);

        public static Task<Reply> Put(string path, JToken value, string idToken, string ifMatch = null) =>
            Send("PUT", path, value, idToken, false, ifMatch);

        public static Task<Reply> Patch(string path, JObject values, string idToken) => Send("PATCH", path, values, idToken, false, null);

        /** Adds a child with a new key. */
        public static Task<Reply> Post(string path, JToken value, string idToken) => Send("POST", path, value, idToken, false, null);

        public static Task<Reply> Delete(string path, string idToken) => Send("DELETE", path, null, idToken, false, null);

        static string Url(string path, string idToken)
        {
            var query = Cloud.DatabaseNamespace is string ns ? "?ns=" + Uri.EscapeDataString(ns) : "";
            if (idToken != null) query += (query.Length == 0 ? "?" : "&") + "auth=" + Uri.EscapeDataString(idToken);
            return Cloud.DatabaseUrl + "/" + path + ".json" + query;
        }

        static async Task<Reply> Send(string method, string path, JToken body, string idToken, bool etag, string ifMatch)
        {
            if (Cloud.DatabaseUrl == null) return new Reply();
            using var request = new UnityWebRequest(Url(path, idToken), method)
            {
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = TimeoutSeconds,
            };
            if (body != null)
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body.ToString(Formatting.None)));
                request.SetRequestHeader("Content-Type", "application/json");
            }
            if (etag) request.SetRequestHeader("X-Firebase-ETag", "true");
            if (ifMatch != null) request.SetRequestHeader("if-match", ifMatch);
            await request.SendWebRequest();
            return new Reply
            {
                Status = request.result == UnityWebRequest.Result.ConnectionError ? 0 : request.responseCode,
                ETag = request.GetResponseHeader("ETag"),
                Body = Parse(request.downloadHandler.text),
            };
        }

        static JToken Parse(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            try
            {
                var token = JToken.Parse(text);
                return token.Type == JTokenType.Null ? null : token;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        /**
         * Follows what is at `path`: `changed` gets the whole value now and after every change (null when there is
         * nothing), until the result is disposed. A broken connection is made again.
         */
        public static IDisposable Listen(string path, Action<JToken> changed)
        {
            var listener = new Listener(path, changed);
            listener.Run();
            return listener;
        }

        sealed class Listener : IDisposable
        {
            readonly string path;
            readonly Action<JToken> changed;
            JToken value;
            DateTime heard;
            bool done, restart;

            public Listener(string path, Action<JToken> changed)
            {
                this.path = path;
                this.changed = changed;
            }

            // The loop below sees it and ends the request itself.
            public void Dispose() => done = true;

            public async void Run()
            {
                var wait = 500;
                while (!done)
                {
                    var token = await Account.Token();
                    if (done) return;
                    if (token != null && Cloud.DatabaseUrl != null)
                    {
                        using var request = UnityWebRequest.Get(Url(path, token));
                        request.downloadHandler = new Chunks(this);
                        request.SetRequestHeader("Accept", "text/event-stream");
                        heard = DateTime.UtcNow;
                        restart = false;
                        var running = request.SendWebRequest();
                        while (!running.isDone)
                        {
                            if (done || restart || (DateTime.UtcNow - heard).TotalSeconds > SilenceSeconds)
                            {
                                request.Abort();
                                break;
                            }
                            await Task.Delay(100);
                        }
                        if (request.responseCode == 200) wait = 500;
                    }
                    if (done) return;
                    await Task.Delay(wait);
                    wait = Math.Min(wait * 2, 8000);
                }
            }

            void Take(string name, string data)
            {
                if (done) return;
                // The token ran out: connect again with a new one.
                if (name == "auth_revoked" || name == "cancel")
                {
                    restart = true;
                    return;
                }
                if (name != "put" && name != "patch") return;
                if (!(Parse(data) is JObject change)) return;
                value = EventStream.Apply(value, name, (string)change["path"], change["data"]);
                try
                {
                    changed(value?.DeepClone());
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            }

            sealed class Chunks : DownloadHandlerScript
            {
                readonly Listener owner;
                readonly EventStream stream = new EventStream();

                public Chunks(Listener owner) => this.owner = owner;

                protected override bool ReceiveData(byte[] data, int dataLength)
                {
                    owner.heard = DateTime.UtcNow;
                    foreach (var (name, text) in stream.Feed(data, dataLength)) owner.Take(name, text);
                    return !owner.done;
                }
            }
        }
    }
}
