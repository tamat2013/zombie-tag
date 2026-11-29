// The JSON of the game as Firestore's REST API writes it (every value carries its type), and the public leaderboard row
// of src/logic/leaderboard.ts. Whole numbers are stored as integers, as the web SDK of the regular game stores them.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace ZombieTag.Logic
{
    public static class CloudData
    {
        const double SafeInteger = 9007199254740991;
        static readonly Regex Plain = new Regex("^[A-Za-z_][A-Za-z0-9_]*$");

        public static JObject Fields(JObject json)
        {
            var fields = new JObject();
            foreach (var p in json.Properties()) fields[p.Name] = Value(p.Value);
            return fields;
        }

        /** A document as it is sent: { "fields": { ... } }. */
        public static JObject Document(JObject json) => new JObject { ["fields"] = Fields(json) };

        static JObject Value(JToken token)
        {
            switch (token.Type)
            {
                case JTokenType.Null:
                case JTokenType.Undefined:
                    return new JObject { ["nullValue"] = null };
                case JTokenType.Boolean:
                    return new JObject { ["booleanValue"] = (bool)token };
                case JTokenType.Integer:
                    return new JObject { ["integerValue"] = ((long)token).ToString(CultureInfo.InvariantCulture) };
                case JTokenType.Float:
                    var number = (double)token;
                    return number == Math.Floor(number) && Math.Abs(number) <= SafeInteger
                        ? new JObject { ["integerValue"] = ((long)number).ToString(CultureInfo.InvariantCulture) }
                        : new JObject { ["doubleValue"] = number };
                case JTokenType.Array:
                    return new JObject { ["arrayValue"] = new JObject { ["values"] = new JArray(token.Select(Value)) } };
                case JTokenType.Object:
                    return new JObject { ["mapValue"] = new JObject { ["fields"] = Fields((JObject)token) } };
                default:
                    return new JObject { ["stringValue"] = (string)token };
            }
        }

        /** The game's JSON from a document the server sent. */
        public static JObject Read(JObject document)
        {
            var json = new JObject();
            if (document?["fields"] is JObject fields)
                foreach (var p in fields.Properties()) json[p.Name] = Back((JObject)p.Value);
            return json;
        }

        static JToken Back(JObject value)
        {
            var p = value.Properties().FirstOrDefault();
            if (p == null) return JValue.CreateNull();
            switch (p.Name)
            {
                case "nullValue": return JValue.CreateNull();
                case "booleanValue": return new JValue((bool)p.Value);
                case "integerValue": return new JValue(long.Parse((string)p.Value, CultureInfo.InvariantCulture));
                case "doubleValue": return new JValue((double)p.Value);
                case "arrayValue":
                    return p.Value["values"] is JArray values ? new JArray(values.Select(v => Back((JObject)v))) : new JArray();
                case "mapValue": return Read((JObject)p.Value);
                default: return p.Value.DeepClone();
            }
        }

        /** The query that writes only these fields, so fields this version does not send stay as they are. */
        public static string Mask(JObject json) => string.Join("&", json.Properties().Select(p =>
            "updateMask.fieldPaths=" + Uri.EscapeDataString(Plain.IsMatch(p.Name) ? p.Name : "`" + p.Name.Replace("\\", "\\\\").Replace("`", "\\`") + "`")));

        /** Port of boardEntryOf: the only fields firestore.rules lets into the leaderboard. */
        public static JObject BoardEntry(JObject profile, int nameMax)
        {
            long Whole(JToken n) => n == null || n.Type != JTokenType.Integer && n.Type != JTokenType.Float
                ? 0
                : (long)Math.Max(0, Math.Floor((double)n));
            var name = ((string)profile["displayName"] ?? "").Trim();
            if (name.Length > nameMax) name = name.Substring(0, nameMax);
            var stats = profile["stats"] as JObject ?? new JObject();
            return new JObject
            {
                ["uid"] = (string)profile["uid"],
                ["name"] = name.Length > 0 ? name : "Player",
                ["xp"] = Whole(profile["xp"]),
                ["wins"] = Whole(stats["wins"]),
                ["infections"] = Whole(stats["infections"]),
                ["tasks"] = Whole(stats["tasksCompleted"]),
            };
        }
    }
}
