// What a skin and an outfit put on a 3D character (VR only), worked out from costumes.json.
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace ZombieTag.Play
{
    public sealed class CostumePiece
    {
        public string Mesh, Slot, Hair, A, B, M, G;
        public bool Bare, NoGlasses;
    }

    public sealed class Costume
    {
        static readonly string[] Tops = { "none", "coat", "hoodie", "vest" };

        public readonly List<CostumePiece> Pieces = new List<CostumePiece>();
        /** Clothes over the shirt; null keeps the player's own choice. The colors work the same way. */
        public int? Top;
        public string TopColor, Shirt, Accent, Pants, Skin, Eyes;

        public bool HidesHat => Pieces.Any(p => p.Slot == "head");
        public bool NoHair => Pieces.Any(p => p.Hair == "none");
        public bool ShortHair => Pieces.Any(p => p.Hair == "short");
        public bool Bare => Pieces.Any(p => p.Bare);
        public bool NoGlasses => Pieces.Any(p => p.NoGlasses);

        /** `outfit` is an outfit's id (profiles and rooms) or its emoji (match rosters); null or empty for none. */
        public static Costume For(JObject costumes, JObject outfits, JToken skin, string outfit)
        {
            var look = new Costume();
            var body = (string)skin?["body"] ?? "#888888";
            var accent = (string)skin?["accent"] ?? "#444444";

            CostumePiece Make(JToken piece)
            {
                var name = (string)piece["mesh"];
                var mesh = costumes["meshes"][name];
                return new CostumePiece
                {
                    Mesh = name,
                    Slot = (string)mesh["slot"],
                    Hair = (string)mesh["hair"],
                    Bare = (bool?)mesh["bare"] ?? false,
                    NoGlasses = (bool?)mesh["noGlasses"] ?? false,
                    A = (string)piece["a"] ?? accent,
                    B = (string)piece["b"] ?? body,
                    M = (string)piece["m"] ?? "#9aa0a8",
                    G = (string)piece["g"] ?? "#ffd23f",
                };
            }

            void Wear(JToken pieces)
            {
                foreach (var piece in (JArray)pieces) look.Pieces.Add(Make(piece));
            }

            void Add(string mesh) => look.Pieces.Add(Make(new JObject { ["mesh"] = mesh }));

            var id = (string)skin?["id"];
            if (id != null && costumes["skins"][id] is JObject def)
            {
                var top = System.Array.IndexOf(Tops, (string)def["top"]);
                if (top >= 0) look.Top = top;
                look.TopColor = (string)def["topColor"];
                look.Shirt = (string)def["shirt"];
                look.Accent = (string)def["accent"];
                look.Pants = (string)def["pants"];
                look.Skin = (string)def["skin"];
                look.Eyes = (string)def["eyes"];
                Wear(def["pieces"]);
            }
            // The plain skins and the player's own designs wear their accessory.
            var accessory = (string)skin?["accessory"];
            if (look.Pieces.Count == 0 && !string.IsNullOrEmpty(accessory) && costumes["accessories"][accessory] is JArray worn)
                Wear(worn);

            var pattern = (string)costumes["patterns"][(string)skin?["pattern"] ?? "none"];
            if (pattern != null) Add(pattern);
            var eyes = (string)costumes["eyes"][(string)skin?["eyes"] ?? "round"];
            if (eyes != null && !look.NoGlasses)
            {
                var slot = (string)costumes["meshes"][eyes]["slot"];
                if (look.Pieces.All(p => p.Slot != slot)) Add(eyes);
            }

            var item = string.IsNullOrEmpty(outfit) ? null
                : outfits["outfits"].FirstOrDefault(o => (string)o["id"] == outfit || (string)o["emoji"] == outfit);
            if (item != null && costumes["outfits"][(string)item["id"]] is JArray extra)
            {
                // The outfit takes the place of whatever the skin had in the same spot.
                var pieces = extra.Select(Make).ToList();
                look.Pieces.RemoveAll(p => pieces.Any(n => n.Slot == p.Slot || n.NoGlasses && p.Slot == "eyes"));
                look.Pieces.AddRange(pieces);
            }
            return look;
        }
    }
}
