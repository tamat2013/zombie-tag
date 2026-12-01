// Realtime Database streaming: the server-sent events of its REST API, and the changes they make to a local copy.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;

namespace ZombieTag.Logic
{
    public sealed class EventStream
    {
        readonly Decoder decoder = Encoding.UTF8.GetDecoder();
        readonly StringBuilder line = new StringBuilder();
        string name, data;

        /** Takes the next bytes from the server and returns the events they completed, as (event, data). */
        public List<(string Name, string Data)> Feed(byte[] bytes, int length)
        {
            var chars = new char[decoder.GetCharCount(bytes, 0, length)];
            var count = decoder.GetChars(bytes, 0, length, chars, 0);
            var done = new List<(string, string)>();
            for (var i = 0; i < count; i++)
            {
                var c = chars[i];
                if (c == '\r') continue;
                if (c != '\n')
                {
                    line.Append(c);
                    continue;
                }
                var text = line.ToString();
                line.Clear();
                if (text.StartsWith("event:")) name = text.Substring(6).Trim();
                else if (text.StartsWith("data:")) data = text.Substring(5).Trim();
                else if (text.Length == 0)
                {
                    if (name != null) done.Add((name, data));
                    name = data = null;
                }
            }
            return done;
        }

        /**
         * Applies a "put" (replace what is at `path`) or a "patch" (replace each child named in `value`) to `root`, and
         * returns the new root. Null removes, and an object left empty is removed too, as in the database.
         */
        public static JToken Apply(JToken root, string kind, string path, JToken value)
        {
            var keys = path.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries).ToList();
            if (kind == "put") return Set(root, keys, 0, value);
            if (value is JObject children)
                foreach (var child in children.Properties().ToList())
                    root = Set(root, keys.Concat(child.Name.Split('/')).ToList(), 0, child.Value);
            return root;
        }

        static JToken Set(JToken node, List<string> keys, int at, JToken value)
        {
            if (at == keys.Count) return value == null || value.Type == JTokenType.Null ? null : value.DeepClone();
            var o = node as JObject;
            if (o == null)
            {
                // The database sends lists as arrays; a change inside one addresses it by number.
                o = new JObject();
                if (node is JArray list)
                    for (var i = 0; i < list.Count; i++)
                        if (list[i].Type != JTokenType.Null) o[i.ToString()] = list[i].DeepClone();
            }
            var next = Set(o[keys[at]], keys, at + 1, value);
            if (next == null) o.Remove(keys[at]);
            else o[keys[at]] = next;
            return o.Count > 0 ? o : null;
        }
    }
}
