// Turns the Blender exports in Assets/Art into what the game loads: import settings, URP materials (named like the
// Blender materials), the post-processing profile and the ArtLibrary asset. Repeatable; part of ProjectSetup.Run.
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using ZombieTag.Art;

namespace ZombieTag.EditorTools
{
    public static class ArtSetup
    {
        const string Models = "Assets/Art/Models";
        const string Textures = "Assets/Art/Textures";
        const string Out = "Assets/Resources/Art";
        public const string LibraryPath = Out + "/ArtLibrary.asset";

        public static void Run()
        {
            Directory.CreateDirectory(Out + "/Materials");
            ImportTextures();
            ImportModels();

            var lib = AssetDatabase.LoadAssetAtPath<ArtLibrary>(LibraryPath);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<ArtLibrary>();
                AssetDatabase.CreateAsset(lib, LibraryPath);
            }
            lib.models = Directory.GetFiles(Models, "*.fbx").Select(p => AssetDatabase.LoadAssetAtPath<GameObject>(p.Replace('\\', '/'))).ToList();
            lib.materials.Clear();

            // Surfaces of the level.
            lib.materials.Add(Lit("Wall", Color.white, 0.18f, 0, "wall"));
            lib.materials.Add(Lit("Floor", Color.white, 0.45f, 0, "floor"));
            lib.materials.Add(Lit("Ceiling", new Color(0.8f, 0.8f, 0.8f), 0.05f, 0, "ceiling"));
            // The slow spill, thick and wet, with a faint sick glow so it reads in the dark.
            var ooze = Wet("Sludge", new Color(0.62f, 0.66f, 0.5f), new Color(0.09f, 0.12f, 0.02f), 0.66f, "sludge");
            ooze.SetTexture("_BaseMap", Tex("sludge_color"));
            ooze.SetTexture("_EmissionMap", Tex("sludge_color")); // the bright swirls glow
            lib.materials.Add(ooze);
            lib.materials.Add(Wet("SludgeBubble", new Color(0.25f, 0.36f, 0.05f), new Color(0.03f, 0.075f, 0.005f), 0.93f, null));
            lib.materials.Add(Lit("Limestone", new Color(0.57f, 0.54f, 0.45f), 0.05f, 0, null));
            for (int i = 0; i < 3; i++) lib.materials.Add(Decal("Blood" + i, "blood" + i));

            // Names used by the Blender models.
            lib.materials.Add(Lit("Metal", new Color(0.8f, 0.82f, 0.84f), 0.55f, 0.8f, "metal"));
            lib.materials.Add(Lit("DarkMetal", new Color(0.28f, 0.29f, 0.3f), 0.45f, 0.7f, "metal"));
            lib.materials.Add(Lit("Paint", new Color(0.75f, 0.8f, 0.74f), 0.35f, 0.1f, "metal"));
            lib.materials.Add(Lit("Mattress", new Color(0.55f, 0.66f, 0.62f), 0.1f, 0, "fabric"));
            lib.materials.Add(Lit("Sheet", new Color(0.82f, 0.79f, 0.7f), 0.08f, 0, "fabric"));
            lib.materials.Add(Lit("Wood", Color.white, 0.2f, 0, "wood"));
            lib.materials.Add(Lit("Rubber", new Color(0.03f, 0.03f, 0.03f), 0.2f, 0, null));
            lib.materials.Add(Lit("Plastic", new Color(0.18f, 0.2f, 0.2f), 0.5f, 0, null));
            lib.materials.Add(Lit("Glass", new Color(0.3f, 0.48f, 0.5f), 0.92f, 0.2f, null));
            lib.materials.Add(Lit("Red", new Color(0.5f, 0.03f, 0.03f), 0.4f, 0, null));
            lib.materials.Add(Lit("Paper", new Color(0.7f, 0.67f, 0.56f), 0.05f, 0, null));
            lib.materials.Add(Lit("Fluid", new Color(0.45f, 0.07f, 0.05f), 0.85f, 0, null));
            lib.materials.Add(Lit("Hazard", new Color(0.8f, 0.55f, 0.04f), 0.35f, 0.2f, "metal"));
            lib.materials.Add(Glow("Light", new Color(0.9f, 0.95f, 1f), new Color(1.6f, 1.75f, 1.9f), null));
            lib.materials.Add(Glow("LightOff", new Color(0.25f, 0.26f, 0.27f), Color.black, null));
            lib.materials.Add(Glow("Screen", Color.white, new Color(1.2f, 1.2f, 1.2f), "screen_color"));
            lib.materials.Add(Glow("ScreenDone", new Color(0.12f, 0.12f, 0.12f), new Color(0.08f, 0.08f, 0.08f), "screen_color"));

            // The VR task panels. The game copies "Tint" and "Lamp" per color, so their glow stays switched on.
            var tint = Glow("Tint", Color.white, Color.black, null);
            tint.SetFloat("_Smoothness", 0.12f); // a glossy one washes the colors out under the work light
            lib.materials.Add(tint);
            lib.materials.Add(Glow("Lamp", Color.white, Color.black, null));
            lib.materials.Add(Lit("PanelFloor", new Color(0.13f, 0.16f, 0.15f), 0.15f, 0, "grime"));
            lib.materials.Add(Lit("Brass", new Color(0.85f, 0.6f, 0.2f), 0.6f, 0.85f, "metal"));
            lib.materials.Add(Lit("Bag", new Color(0.025f, 0.032f, 0.028f), 0.45f, 0, null));

            // Character.
            lib.materials.Add(NoShadows(Lit("Skin", new Color(0.7f, 0.5f, 0.38f), 0.3f, 0, "skin")));
            lib.materials.Add(Lit("Shirt", new Color(0.3f, 0.5f, 0.9f), 0.08f, 0, "grime"));
            lib.materials.Add(Lit("Accent", new Color(0.1f, 0.2f, 0.5f), 0.08f, 0, "grime"));
            lib.materials.Add(Lit("Pants", new Color(0.22f, 0.2f, 0.19f), 0.06f, 0, "grime"));
            lib.materials.Add(NoShadows(Lit("Face", new Color(0.7f, 0.5f, 0.38f), 0.32f, 0, "face")));
            var hair = Lit("Hair", new Color(0.09f, 0.058f, 0.038f), 0.28f, 0, null);
            hair.SetTexture("_BaseMap", Tex("hair_color"));
            lib.materials.Add(Matte(hair));
            var locks = Decal("HairCards", "locks_color");
            locks.SetColor("_BaseColor", new Color(0.13f, 0.085f, 0.055f));
            locks.SetFloat("_Smoothness", 0.28f);
            locks.SetFloat("_Cull", 0); // hairs are seen from both sides
            lib.materials.Add(Matte(locks));
            var iris = Glow("Iris", Color.white, Color.black, "iris_color"); // glows in zombies
            iris.SetFloat("_Smoothness", 0.85f);
            lib.materials.Add(NoShadows(iris));
            lib.materials.Add(Lit("Shoe", new Color(0.14f, 0.1f, 0.07f), 0.18f, 0, "grime"));
            lib.materials.Add(Glow("Eye", new Color(0.62f, 0.6f, 0.57f), Color.black, null));
            lib.materials.Add(NoShadows(Lit("Wound", new Color(0.26f, 0.018f, 0.012f), 0.5f, 0, "skin")));

            // Chosen clothes (the game colors its own copies) and bite marks.
            lib.materials.Add(Lit("Coat", new Color(0.8f, 0.8f, 0.78f), 0.1f, 0, "grime"));
            lib.materials.Add(Lit("Hat", new Color(0.55f, 0.15f, 0.12f), 0.1f, 0, "grime"));
            lib.materials.Add(Lit("Frame", new Color(0.02f, 0.02f, 0.022f), 0.55f, 0.3f, null));
            lib.materials.Add(Matte(NoShadows(Lit("Bite", new Color(0.04f, 0.0f, 0.0f), 0.35f, 0, null))));
            lib.materials.Add(Matte(NoShadows(Lit("Bruise", new Color(0.12f, 0.008f, 0.016f), 0.1f, 0, null))));
            // The open mouth of a biting zombie, and the biter's own teeth.
            lib.materials.Add(Matte(NoShadows(Lit("Maw", new Color(0.025f, 0.002f, 0.002f), 0.15f, 0, null))));
            lib.materials.Add(NoShadows(Lit("Tooth", new Color(0.52f, 0.43f, 0.27f), 0.55f, 0, null)));
            lib.materials.Add(Matte(NoShadows(Lit("Gum", new Color(0.09f, 0.001f, 0.003f), 0.1f, 0, null))));

            // Damage modeled on the walls.
            // Costumes (VR skins and outfits): the colors here are only defaults, each piece is tinted from the data.
            lib.materials.Add(Lit("SuitA", new Color(0.55f, 0.08f, 0.1f), 0.12f, 0, "grime"));
            lib.materials.Add(Lit("SuitB", new Color(0.08f, 0.1f, 0.25f), 0.12f, 0, "grime"));
            lib.materials.Add(Lit("SuitMetal", new Color(0.6f, 0.63f, 0.67f), 0.6f, 0.8f, "metal"));
            lib.materials.Add(Glow("SuitGlow", new Color(1f, 0.8f, 0.25f), new Color(1.2f, 0.8f, 0.15f), null));
            lib.materials.Add(Lit("CrackDark", new Color(0.035f, 0.03f, 0.022f), 0.02f, 0, null));
            lib.materials.Add(Lit("Plaster", new Color(0.62f, 0.65f, 0.56f), 0.06f, 0, "grime"));
            lib.materials.Add(Lit("Brick", new Color(0.55f, 0.22f, 0.15f), 0.08f, 0, "grime"));
            lib.materials.Add(Lit("TileShard", new Color(0.55f, 0.7f, 0.66f), 0.4f, 0, "grime"));

            Mall(lib);
            Themes(lib);
            FieldThemes(lib);
            MoreThemes(lib);

            lib.post = PostProfile();
            EditorUtility.SetDirty(lib);
        }

        /** The Secret Lab, prison and school themes (Tools/blender_make_themes.py). */
        static void Themes(ArtLibrary lib)
        {
            lib.materials.Add(Lit("LabWall", Color.white, 0.2f, 0f, "lab_wall"));
            lib.materials.Add(Lit("LabFloor", Color.white, 0.6f, 0f, "lab_floor"));
            lib.materials.Add(Lit("LabCeiling", new Color(0.8f, 0.8f, 0.8f), 0.05f, 0f, "lab_ceiling"));
            lib.materials.Add(Lit("PrisonWall", Color.white, 0.2f, 0f, "prison_wall"));
            lib.materials.Add(Lit("PrisonFloor", Color.white, 0.25f, 0f, "prison_floor"));
            lib.materials.Add(Lit("PrisonCeiling", new Color(0.8f, 0.8f, 0.8f), 0.05f, 0f, "prison_ceiling"));
            lib.materials.Add(Lit("SchoolWall", Color.white, 0.2f, 0f, "school_wall"));
            lib.materials.Add(Lit("SchoolFloor", Color.white, 0.4f, 0f, "school_floor"));
            lib.materials.Add(Lit("SchoolCeiling", new Color(0.8f, 0.8f, 0.8f), 0.05f, 0f, "school_ceiling"));
            lib.materials.Add(Lit("LabWhite", new Color(0.6f, 0.64f, 0.66f), 0.55f, 0.1f, null));
            lib.materials.Add(Lit("LabSteel", new Color(0.55f, 0.59f, 0.62f), 0.55f, 0.75f, null));
            lib.materials.Add(Lit("LabDark", new Color(0.025f, 0.032f, 0.038f), 0.8f, 0.2f, null));
            lib.materials.Add(Lit("LabTeal", new Color(0.04f, 0.34f, 0.36f), 0.5f, 0.2f, null));
            lib.materials.Add(Glow("Specimen", new Color(0.05f, 0.34f, 0.14f), new Color(0.03f, 0.3f, 0.1f), null));
            lib.materials.Add(Lit("SpecimenBody", new Color(0.015f, 0.07f, 0.035f), 0.3f, 0f, null));
            lib.materials.Add(Glow("LedRed", new Color(0.8f, 0.05f, 0.03f), new Color(1.9f, 0.1f, 0.06f), null));
            lib.materials.Add(Glow("LedGreen", new Color(0.08f, 0.8f, 0.25f), new Color(0.15f, 1.5f, 0.45f), null));
            lib.materials.Add(Glow("LedBlue", new Color(0.08f, 0.4f, 0.8f), new Color(0.12f, 0.7f, 1.6f), null));
            lib.materials.Add(Lit("Concrete", new Color(0.62f, 0.6f, 0.55f), 0.1f, 0f, "mall_stone"));
            lib.materials.Add(Lit("Bars", new Color(0.16f, 0.17f, 0.19f), 0.5f, 0.8f, "metal"));
            lib.materials.Add(Lit("Rust", new Color(0.38f, 0.15f, 0.06f), 0.2f, 0.4f, "metal"));
            lib.materials.Add(Lit("Orange", new Color(0.85f, 0.3f, 0.03f), 0.08f, 0f, "fabric"));
            lib.materials.Add(Lit("CellDark", new Color(0.016f, 0.014f, 0.013f), 0.05f, 0f, null));
            lib.materials.Add(Lit("LockerBlue", new Color(0.1f, 0.27f, 0.45f), 0.45f, 0.4f, "metal"));
            lib.materials.Add(Lit("Chalkboard", new Color(0.02f, 0.085f, 0.055f), 0.15f, 0f, null));
            lib.materials.Add(Lit("Chalk", new Color(0.78f, 0.79f, 0.76f), 0.05f, 0f, null));
            lib.materials.Add(Lit("Cork", new Color(0.55f, 0.34f, 0.15f), 0.05f, 0f, "mall_stone"));
            lib.materials.Add(Lit("BookRed", new Color(0.45f, 0.05f, 0.05f), 0.2f, 0f, null));
            lib.materials.Add(Lit("BookGreen", new Color(0.05f, 0.27f, 0.11f), 0.2f, 0f, null));
            lib.materials.Add(Lit("BookBlue", new Color(0.05f, 0.12f, 0.38f), 0.2f, 0f, null));
            lib.materials.Add(Lit("NightGlass", new Color(0.012f, 0.028f, 0.065f), 0.95f, 0.3f, null));
        }

        /** The Army Camp, Ghost Town and bunker themes (Tools/blender_make_field_themes.py). */
        static void FieldThemes(ArtLibrary lib)
        {
            lib.materials.Add(Lit("BaseWall", Color.white, 0.1f, 0f, "base_wall"));
            lib.materials.Add(Lit("BaseFloor", Color.white, 0.35f, 0f, "base_floor"));
            lib.materials.Add(Lit("CityWall", Color.white, 0.12f, 0f, "city_wall"));
            lib.materials.Add(Lit("CityFloor", Color.white, 0.45f, 0f, "city_floor"));
            lib.materials.Add(Lit("BunkerWall", Color.white, 0.2f, 0f, "bunker_wall"));
            lib.materials.Add(Lit("BunkerFloor", Color.white, 0.4f, 0f, "bunker_floor"));
            lib.materials.Add(Lit("BunkerCeiling", new Color(0.8f, 0.8f, 0.8f), 0.1f, 0f, "bunker_ceiling"));
            lib.materials.Add(Lit("Canvas", new Color(0.24f, 0.27f, 0.13f), 0.05f, 0f, "fabric"));
            lib.materials.Add(Lit("Olive", new Color(0.15f, 0.19f, 0.08f), 0.25f, 0.1f, "grime"));
            lib.materials.Add(Lit("Sandbag", new Color(0.55f, 0.45f, 0.25f), 0.04f, 0f, "fabric"));
            lib.materials.Add(Lit("Corrugated", new Color(0.42f, 0.45f, 0.42f), 0.4f, 0.6f, "metal"));
            lib.materials.Add(Lit("CityBrick", Color.white, 0.1f, 0f, "city_wall"));
            lib.materials.Add(Lit("CityTrim", new Color(0.55f, 0.51f, 0.43f), 0.15f, 0f, "mall_stone"));
            lib.materials.Add(Lit("CityPaint", new Color(0.1f, 0.27f, 0.33f), 0.35f, 0.3f, "metal"));
            lib.materials.Add(Glow("WindowGlow", new Color(0.7f, 0.45f, 0.18f), new Color(0.9f, 0.5f, 0.14f), null));
            lib.materials.Add(Lit("BunkerSteel", new Color(0.3f, 0.35f, 0.33f), 0.45f, 0.65f, "metal"));
            lib.materials.Add(Lit("BunkerPaint", new Color(0.34f, 0.4f, 0.25f), 0.35f, 0.2f, "grime"));
        }

        /** The other 15 map looks (Tools/blender_make_more_themes.py). */
        static void MoreThemes(ArtLibrary lib)
        {
            foreach (var (theme, floorShine, hasCeiling) in new[] { ("arcade", .25f, true), ("cabins", .1f, false), ("mansion", .45f, true), ("hotel", .15f, true), ("farm", .08f, false), ("mine", .12f, true), ("swamp", .4f, false), ("office", .12f, true), ("subway", .35f, true), ("ship", .5f, true), ("stadium", .08f, false), ("factory", .4f, true), ("sewer", .65f, true), ("airport", .6f, true), ("campus", .45f, true) })
            {
                var cap = char.ToUpperInvariant(theme[0]) + theme.Substring(1);
                lib.materials.Add(Lit(cap + "Wall", Color.white, .15f, 0, theme + "_wall"));
                lib.materials.Add(Lit(cap + "Floor", Color.white, floorShine, 0, theme + "_floor"));
                if (hasCeiling) lib.materials.Add(Lit(cap + "Ceiling", new Color(.8f, .8f, .8f), .08f, 0, theme + "_ceiling"));
            }
            // The 5 obstacle courses (Tools/blender_make_courses.py).
            foreach (var (theme, floorShine, hasCeiling) in new[] { ("rookie", .35f, true), ("sawyard", .08f, false), ("snake", .2f, true), ("marsh", .5f, false), ("gauntlet", .45f, true) })
            {
                var cap = char.ToUpperInvariant(theme[0]) + theme.Substring(1);
                lib.materials.Add(Lit(cap + "Wall", Color.white, .15f, 0, theme + "_wall"));
                lib.materials.Add(Lit(cap + "Floor", Color.white, floorShine, 0, theme + "_floor"));
                if (hasCeiling) lib.materials.Add(Lit(cap + "Ceiling", new Color(.8f, .8f, .8f), .08f, 0, theme + "_ceiling"));
            }
            lib.materials.Add(Lit("White", new Color(.78f, .78f, .75f), .35f, 0, null));
            lib.materials.Add(Lit("Water", new Color(.03f, .12f, .14f), .95f, .2f, null));
            lib.materials.Add(Lit("Leaf", new Color(.11f, .24f, .06f), .15f, 0, null));
            lib.materials.Add(Glow("Toxic", new Color(.3f, .8f, .08f), new Color(.35f, 1.3f, .08f), null));
        }

        /** The Dead Mall theme (Tools/blender_make_mall.py). */
        static void Mall(ArtLibrary lib)
        {
            lib.materials.Add(Lit("MallWall", Color.white, 0.2f, 0, "mall_wall"));
            lib.materials.Add(Lit("MallFloor", Color.white, 0.62f, 0, "mall_floor"));
            lib.materials.Add(Lit("MallCeiling", new Color(0.8f, 0.8f, 0.8f), 0.05f, 0, "mall_ceiling"));
            lib.materials.Add(Lit("MallStone", new Color(0.62f, 0.56f, 0.46f), 0.25f, 0, "mall_stone"));
            lib.materials.Add(Lit("MallTrim", new Color(0.22f, 0.18f, 0.15f), 0.4f, 0.1f, "mall_stone"));
            lib.materials.Add(Lit("ShopGlass", new Color(0.12f, 0.2f, 0.23f), 0.95f, 0.3f, null));
            lib.materials.Add(Lit("ShopDark", new Color(0.012f, 0.012f, 0.014f), 0.1f, 0, null));
            lib.materials.Add(Lit("Shutter", new Color(0.55f, 0.57f, 0.58f), 0.45f, 0.65f, "metal"));
            lib.materials.Add(Lit("Chrome", new Color(0.78f, 0.8f, 0.82f), 0.75f, 0.9f, null));
            lib.materials.Add(Lit("Mannequin", new Color(0.74f, 0.65f, 0.54f), 0.55f, 0, null));
            lib.materials.Add(Lit("Cardboard", new Color(0.6f, 0.42f, 0.22f), 0.05f, 0, "mall_stone"));
            lib.materials.Add(Lit("Tape", new Color(0.62f, 0.5f, 0.28f), 0.6f, 0, null));
            lib.materials.Add(Lit("ClothRed", new Color(0.55f, 0.06f, 0.08f), 0.08f, 0, "fabric"));
            lib.materials.Add(Lit("ClothBlue", new Color(0.08f, 0.18f, 0.42f), 0.08f, 0, "fabric"));
            lib.materials.Add(Lit("ClothCream", new Color(0.75f, 0.69f, 0.55f), 0.08f, 0, "fabric"));
            lib.materials.Add(Lit("Soil", new Color(0.09f, 0.06f, 0.035f), 0.02f, 0, null));
            lib.materials.Add(Lit("DryLeaf", new Color(0.36f, 0.25f, 0.07f), 0.1f, 0, null));
            lib.materials.Add(Lit("SignBoard", new Color(0.03f, 0.025f, 0.035f), 0.35f, 0, null));
            lib.materials.Add(Lit("Crack", new Color(0.7f, 0.82f, 0.86f), 0.8f, 0, null));
            lib.materials.Add(Lit("VendBody", new Color(0.4f, 0.03f, 0.045f), 0.55f, 0.2f, "metal"));
            lib.materials.Add(Glow("VendGlow", new Color(0.3f, 0.45f, 0.55f), new Color(0.35f, 0.6f, 0.75f), null));
            lib.materials.Add(Glow("NeonPink", new Color(0.8f, 0.1f, 0.4f), new Color(1.7f, 0.15f, 0.8f), null));
            lib.materials.Add(Glow("NeonBlue", new Color(0.1f, 0.5f, 0.8f), new Color(0.15f, 0.95f, 1.7f), null));
            lib.materials.Add(Glow("NeonYellow", new Color(0.8f, 0.6f, 0.08f), new Color(1.6f, 1.1f, 0.1f), null));
            lib.materials.Add(Glow("NeonRed", new Color(0.8f, 0.07f, 0.04f), new Color(1.8f, 0.14f, 0.08f), null));
            lib.materials.Add(Lit("NeonOff", new Color(0.16f, 0.15f, 0.16f), 0.6f, 0, null));
        }

        static void ImportTextures()
        {
            foreach (var file in Directory.GetFiles(Textures, "*.png"))
            {
                var path = file.Replace('\\', '/');
                AssetDatabase.ImportAsset(path);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                var name = Path.GetFileNameWithoutExtension(path);
                var type = name.EndsWith("_normal") ? TextureImporterType.NormalMap : TextureImporterType.Default;
                var wrap = name.StartsWith("blood") ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                if (imp.textureType == type && imp.wrapMode == wrap && imp.anisoLevel == 4) continue;
                imp.textureType = type;
                imp.wrapMode = wrap;
                imp.anisoLevel = 4;
                imp.alphaIsTransparency = name.StartsWith("blood");
                imp.SaveAndReimport();
            }
        }

        static void ImportModels()
        {
            foreach (var file in Directory.GetFiles(Models, "*.fbx"))
            {
                var path = file.Replace('\\', '/');
                AssetDatabase.ImportAsset(path);
                var imp = (ModelImporter)AssetImporter.GetAtPath(path);
                // Costumes are skinned to the character's skeleton too.
                var character = path.EndsWith("/character.fbx") || path.EndsWith("/costumes.fbx");
                var hand = Path.GetFileName(path).StartsWith("hand_");
                var animated = character || hand;
                imp.isReadable = !animated; // static batching at runtime
                imp.importCameras = false;
                imp.importLights = false;
                imp.importAnimation = animated;
                imp.animationType = animated ? ModelImporterAnimationType.Legacy : ModelImporterAnimationType.None;
                if (animated)
                {
                    var clips = imp.defaultClipAnimations;
                    foreach (var c in clips)
                    {
                        c.name = c.takeName.Substring(c.takeName.LastIndexOf('|') + 1);
                        // A hand is posed between open and fist and a bite happens once: neither loops.
                        var once = hand || c.name == "Bite" || c.name == "Bitten";
                        c.loopTime = !once;
                        c.wrapMode = once ? WrapMode.ClampForever : WrapMode.Loop;
                    }
                    imp.clipAnimations = clips;
                }
                imp.SaveAndReimport();
            }
        }

        static Material Asset(string name)
        {
            var path = $"{Out}/Materials/{name}.mat";
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.enableInstancing = true;
            return m;
        }

        static Texture2D Tex(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Textures}/{name}.png");

        static Material Lit(string name, Color color, float smoothness, float metallic, string textures)
        {
            var m = Asset(name);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            if (textures != null)
            {
                m.SetTexture("_BaseMap", Tex(textures + "_color"));
                m.SetTexture("_BumpMap", Tex(textures + "_normal"));
                m.EnableKeyword("_NORMALMAP");
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        /** Faces take no realtime shadows: the nose's hard shadow looked like a moustache. */
        static Material NoShadows(Material m)
        {
            m.SetFloat("_ReceiveShadows", 0);
            m.EnableKeyword("_RECEIVE_SHADOWS_OFF");
            return m;
        }

        /// <summary>No shine or reflections: on hair they show as a gray rim around the head.</summary>
        static Material Matte(Material m)
        {
            m.SetFloat("_Smoothness", 0.1f);
            m.SetFloat("_SpecularHighlights", 0);
            m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            m.SetFloat("_EnvironmentReflections", 0);
            m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            return m;
        }

        static Material Glow(string name, Color color, Color emission, string texture)
        {
            var m = Asset(name);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", 0.5f);
            if (texture != null)
            {
                m.SetTexture("_BaseMap", Tex(texture));
                m.SetTexture("_EmissionMap", Tex(texture));
            }
            // The keyword stays on even when black, so the game can light up a copy (zombie eyes) in a build.
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.SetColor("_EmissionColor", emission);
            EditorUtility.SetDirty(m);
            return m;
        }

        /** Glossy and slightly glowing, with an optional bumpy surface. */
        static Material Wet(string name, Color color, Color emission, float smoothness, string bumps)
        {
            var m = Glow(name, color, emission, null);
            m.SetFloat("_Smoothness", smoothness);
            if (bumps != null)
            {
                m.SetTexture("_BumpMap", Tex(bumps + "_normal"));
                m.SetFloat("_BumpScale", 0.9f);
                m.EnableKeyword("_NORMALMAP");
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Decal(string name, string texture)
        {
            var m = Asset(name);
            m.SetTexture("_BaseMap", Tex(texture));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.7f);
            m.SetFloat("_AlphaClip", 1);
            m.SetFloat("_Cutoff", 0.35f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.renderQueue = (int)RenderQueue.AlphaTest;
            EditorUtility.SetDirty(m);
            return m;
        }

        /** Film-like look for PC VR; headsets running standalone (Quest) skip post-processing. */
        static VolumeProfile PostProfile()
        {
            const string path = Out + "/PostProfile.asset";
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (p != null) return p;
            p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, path);
            T Add<T>() where T : VolumeComponent
            {
                var c = p.Add<T>(true);
                AssetDatabase.AddObjectToAsset(c, p);
                return c;
            }
            Add<Tonemapping>().mode.value = TonemappingMode.Neutral;
            var v = Add<Vignette>();
            v.intensity.value = 0.28f;
            v.smoothness.value = 0.5f;
            var grade = Add<ColorAdjustments>();
            grade.contrast.value = 14f;
            grade.saturation.value = -12f;
            grade.postExposure.value = 0.15f;
            var bloom = Add<Bloom>();
            bloom.threshold.value = 0.95f;
            bloom.intensity.value = 0.6f;
            EditorUtility.SetDirty(p);
            return p;
        }
    }
}
