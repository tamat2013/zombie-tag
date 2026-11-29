// Puts a chosen look, the zombie tones and the bite marks on one spawned character. Used by the other players in a
// match and by the preview in the character editor.
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using ZombieTag.Art;
using ZombieTag.Core;
using ZombieTag.Play;
using Avatar = ZombieTag.Play.Avatar;

namespace ZombieTag.Run
{
    public sealed class AvatarLook
    {
        public const string SaveKey = "zt.avatar";

        static readonly string[] Personal =
            { "Skin", "Face", "Shirt", "Accent", "Eye", "Iris", "Hair", "HairCards", "Coat", "Hat", "Pants", "Bite", "Bruise" };
        static readonly string[] HairMeshes = { null, "Hair_Short", "Hair_Long", "Hair_Bun", "Hair_Tail", "Hair_Mohawk" };
        static readonly string[] TopMeshes = { null, "Top_Coat", "Top_Hoodie", "Top_Vest" };
        static readonly string[] HatMeshes = { null, "Hat_Cap", "Hat_Beanie" };
        static readonly string[] FaceKeys = { null, "FaceWide", "FaceSlim", "BigNose", "StrongJaw" };

        readonly JObject data;
        readonly Transform body;
        readonly Vector3 baseScale;
        readonly Dictionary<string, Renderer> parts = new Dictionary<string, Renderer>();
        readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        readonly Material scar, scarSkin;
        /** Bite mesh name → healed. A mark never goes away; healing turns it into a scar. */
        readonly Dictionary<string, bool> bites = new Dictionary<string, bool>();
        Avatar avatar;
        bool zombie;

        public float HeightScale { get; private set; } = 1;
        public ICollection<string> Marked => bites.Keys;

        public static List<AvatarRow> Rows(GameData data) =>
            data.Character["rows"].Select(r => new AvatarRow((string)r["id"], ((JArray)r["options"]).Count, (int)r["start"])).ToList();

        public static Avatar Saved(GameData data) => Avatar.Parse(PlayerPrefs.GetString(SaveKey, ""), Rows(data));

        public AvatarLook(ArtLibrary art, GameData gameData, GameObject spawned)
        {
            data = gameData.Character;
            body = spawned.transform;
            baseScale = body.localScale;
            foreach (var name in Personal) mats[name] = new Material(art.Mat(name));
            scar = new Material(art.Mat("Bite"));
            scarSkin = new Material(art.Mat("Bruise"));
            foreach (var r in spawned.GetComponentsInChildren<Renderer>(true))
            {
                parts[r.name] = r;
                if (r is SkinnedMeshRenderer skinned) skinned.updateWhenOffscreen = true;
                var shared = r.sharedMaterials;
                for (var i = 0; i < shared.Length; i++)
                    foreach (var name in Personal)
                        if (shared[i] == art.Mat(name)) shared[i] = mats[name];
                r.sharedMaterials = shared;
            }
        }

        static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.gray;

        Color Picked(string row) => Hex((string)data["rows"].First(r => (string)r["id"] == row)["colors"][avatar[row]]);

        void Show(string part, bool on)
        {
            if (part != null && parts.TryGetValue(part, out var r)) r.enabled = on;
        }

        void Choose(string[] names, int pick)
        {
            for (var i = 0; i < names.Length; i++) Show(names[i], i == pick);
        }

        public void Apply(Avatar look, Color shirt, Color accent)
        {
            avatar = look;
            // A hat sits on short hair: long styles would poke through it.
            var hat = look["hat"];
            var hair = hat > 0 && look["hair"] > 0 ? 1 : look["hair"];
            Choose(HairMeshes, hair);
            Show("Beard", look["beard"] == 1 || look["beard"] == 3);
            Show("Mustache", look["beard"] >= 2);
            Choose(TopMeshes, look["top"]);
            Choose(HatMeshes, hat);
            Show("Glasses", look["glasses"] == 1);
            Show("Maw", false); // only while biting

            var range = (JArray)data["heightScale"];
            HeightScale = Mathf.Lerp((float)range[0], (float)range[1], look["height"] / 4f);
            body.localScale = baseScale * HeightScale;
            var build = (JArray)data["buildRange"];
            var shape = Mathf.Lerp((float)build[0], (float)build[1], look["build"] / 4f);
            foreach (var r in parts.Values.OfType<SkinnedMeshRenderer>())
            {
                var mesh = r.sharedMesh;
                for (var i = 0; i < mesh.blendShapeCount; i++)
                {
                    var name = mesh.GetBlendShapeName(i);
                    name = name.Substring(name.LastIndexOf('.') + 1);
                    var weight = name == "Heavy" ? Mathf.Max(0, shape)
                        : name == "Thin" ? Mathf.Max(0, -shape)
                        : name == "OverCoat" ? (look["top"] == 1 || look["top"] == 2 ? 100 : 0)
                        : name == "OverVest" ? (look["top"] == 3 ? 100 : 0)
                        : name == FaceKeys[look["face"]] ? 100 : 0;
                    r.SetBlendShapeWeight(i, weight);
                }
            }

            mats["Shirt"].SetColor("_BaseColor", shirt);
            mats["Accent"].SetColor("_BaseColor", accent);
            mats["Coat"].SetColor("_BaseColor", Picked("topColor"));
            mats["Hat"].SetColor("_BaseColor", Picked("hatColor"));
            mats["Pants"].SetColor("_BaseColor", Picked("pants"));
            Tone(zombie);
        }

        /** The gaping mouth of a biting zombie; `shut` 1 is the jaws snapped closed. */
        public void Maw(bool shown, float shut)
        {
            Show("Maw", shown);
            if (!shown || !parts.TryGetValue("Maw", out var r) || !(r is SkinnedMeshRenderer skinned)) return;
            var mesh = skinned.sharedMesh;
            for (var i = 0; i < mesh.blendShapeCount; i++)
                if (mesh.GetBlendShapeName(i).EndsWith("Shut")) skinned.SetBlendShapeWeight(i, shut * 100);
        }

        /** Skin, hair and eyes, living or turned. */
        public void Tone(bool turned)
        {
            zombie = turned;
            Show("Gore", zombie); // wounds and blood
            var living = Picked("skin");
            var tone = zombie ? Color.Lerp(living, new Color(0.30f, 0.52f, 0.26f), 0.78f) : living;
            mats["Skin"].SetColor("_BaseColor", tone);
            mats["Face"].SetColor("_BaseColor", tone);
            // Dead hair is dull and grayish.
            var strands = zombie ? Color.Lerp(Picked("hairColor"), new Color(0.22f, 0.23f, 0.2f), 0.55f) : Picked("hairColor");
            mats["Hair"].SetColor("_BaseColor", strands * 0.8f);
            mats["HairCards"].SetColor("_BaseColor", strands);
            mats["Eye"].SetColor("_BaseColor", zombie ? new Color(1f, 0.75f, 0.1f) : new Color(0.62f, 0.6f, 0.57f));
            mats["Eye"].SetColor("_EmissionColor", zombie ? new Color(3f, 1.6f, 0.1f) : Color.black);
            mats["Iris"].SetColor("_BaseColor", zombie ? new Color(1f, 0.35f, 0.15f) : Picked("eyes"));
            mats["Iris"].SetColor("_EmissionColor", zombie ? new Color(5f, 0.9f, 0.1f) : Color.black);
            // A scar is pale ridges on pinkish new skin.
            scarSkin.SetColor("_BaseColor", Color.Lerp(tone, new Color(0.5f, 0.2f, 0.22f), 0.4f) * 0.7f);
            scar.SetColor("_BaseColor", Color.Lerp(tone, new Color(0.75f, 0.42f, 0.42f), 0.5f) * 0.85f);
            scar.SetFloat("_Smoothness", 0.25f);
            PaintBites();
        }

        /** A fresh bite on this spot. */
        public void Bite(string spot)
        {
            bites[spot] = false;
            PaintBites();
        }

        /** Healed by a doctor: every wound closes and stays as a scar. */
        public void Heal()
        {
            foreach (var spot in bites.Keys.ToArray()) bites[spot] = true;
            PaintBites();
        }

        /** Only the editor's preview takes marks off again; in a match they stay. */
        public void Clear()
        {
            bites.Clear();
            PaintBites();
        }

        void PaintBites()
        {
            foreach (var spot in BiteSpots.All)
            {
                var marked = bites.TryGetValue(spot, out var healed);
                Show(spot, marked);
                if (!marked || !parts.TryGetValue(spot, out var r)) continue;
                var shared = r.sharedMaterials;
                for (var i = 0; i < shared.Length; i++)
                {
                    if (shared[i] == mats["Bite"] || shared[i] == scar) shared[i] = healed ? scar : mats["Bite"];
                    else if (shared[i] == mats["Bruise"] || shared[i] == scarSkin) shared[i] = healed ? scarSkin : mats["Bruise"];
                }
                r.sharedMaterials = shared;
                // The blood is washed away once the wound has closed.
                if (!(r is SkinnedMeshRenderer skinned)) continue;
                for (var i = 0; i < skinned.sharedMesh.blendShapeCount; i++)
                    if (skinned.sharedMesh.GetBlendShapeName(i).EndsWith("Healed"))
                        skinned.SetBlendShapeWeight(i, healed ? 100 : 0);
            }
        }

        public void Destroy()
        {
            foreach (var m in mats.Values) Object.Destroy(m);
            Object.Destroy(scar);
            Object.Destroy(scarSkin);
        }
    }
}
