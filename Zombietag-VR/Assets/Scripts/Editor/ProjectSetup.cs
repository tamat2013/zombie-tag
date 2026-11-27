// One-time (and repeatable) project setup: URP, XR (OpenXR for PC VR and Meta Quest), player settings,
// test materials, scenes and build list. Run from the menu "Zombie Tag > Setup Project" or in batch mode:
//   Unity -batchmode -quit -projectPath Zombietag-VR -executeMethod ZombieTag.EditorTools.ProjectSetup.Run
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;
using ZombieTag.Run;
using ZombieTag.UI;

namespace ZombieTag.EditorTools
{
    public static class ProjectSetup
    {
        public const string MenuScene = "Assets/Scenes/Menu.unity";
        public const string RunScene = "Assets/Scenes/Run.unity";
        public const string AppId = "com.zombieoutbreak.game.vr";

        [MenuItem("Zombie Tag/Setup Project")]
        public static void Run()
        {
            Version();
            Rendering();
            Player();
            XR(BuildTargetGroup.Standalone);
            if (BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android)) XR(BuildTargetGroup.Android);
            else Debug.LogWarning("[Setup] Android Build Support is not installed: Quest builds are not set up yet.");
            TestMaterials();
            SharedDataPostprocessor.Refresh();
            Scenes();
            AssetDatabase.SaveAssets();
            Debug.Log("[Setup] Zombie Tag VR project setup done.");
        }

        /** True once Run() has produced everything the scenes need. */
        public static bool IsSetUp => File.Exists(MenuScene) && File.Exists(RunScene) && File.Exists("Assets/Resources/SharedDataBundle.asset");

        /** The VR version number always equals `version` in ../app.json. */
        static void Version()
        {
            var appJson = File.ReadAllText(Path.Combine("..", "app.json"));
            var v = Regex.Match(appJson, "\"version\"\\s*:\\s*\"(\\d+)\\.(\\d+)\\.(\\d+)\"");
            PlayerSettings.bundleVersion = $"{v.Groups[1]}.{v.Groups[2]}.{v.Groups[3]}";
            PlayerSettings.Android.bundleVersionCode = int.Parse(v.Groups[1].Value) * 10000 + int.Parse(v.Groups[2].Value) * 100 + int.Parse(v.Groups[3].Value);
        }

        static void Rendering()
        {
            const string dir = "Assets/Settings";
            Directory.CreateDirectory(dir);
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>($"{dir}/URP-VR.asset");
            if (asset == null)
            {
                var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, $"{dir}/URP-VR-Renderer.asset");
                asset = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(asset, $"{dir}/URP-VR.asset");
            }
            // Quest-friendly defaults (PROMPT.md section 7): MSAA 4x, no HDR, few real-time shadowed lights.
            asset.msaaSampleCount = 4;
            asset.supportsHDR = false;
            asset.renderScale = 1f;
            asset.shadowDistance = 20f;
            asset.maxAdditionalLightsCount = 2;
            EditorUtility.SetDirty(asset);
            GraphicsSettings.defaultRenderPipeline = asset;
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = asset;
            }
        }

        static void Player()
        {
            PlayerSettings.companyName = "Zombie Outbreak";
            PlayerSettings.productName = "Zombie Tag VR";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, AppId);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, AppId);

            // Input System only (XR input goes through it).
            var ps = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            var input = ps.FindProperty("activeInputHandler");
            if (input != null) { input.intValue = 1; ps.ApplyModifiedPropertiesWithoutUndo(); }

            // Meta Quest 2 / 3 / 3S / Pro: Android, IL2CPP, ARM64, Vulkan, ASTC.
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel32;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
            PlayerSettings.Android.forceInternetPermission = true; // Firebase
            PlayerSettings.Android.preferredInstallLocation = AndroidPreferredInstallLocation.Auto;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;

            // PC VR.
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.runInBackground = true;
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });
        }

        static void XR(BuildTargetGroup group)
        {
            Directory.CreateDirectory("Assets/XR");
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget perTarget))
            {
                perTarget = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>("Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
                if (perTarget == null)
                {
                    perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                    AssetDatabase.CreateAsset(perTarget, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
                }
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, perTarget, true);
            }
            if (!perTarget.HasSettingsForBuildTarget(group)) perTarget.CreateDefaultSettingsForBuildTarget(group);
            if (!perTarget.HasManagerSettingsForBuildTarget(group)) perTarget.CreateDefaultManagerSettingsForBuildTarget(group);
            var general = perTarget.SettingsForBuildTarget(group);
            general.InitManagerOnStart = true;
            var manager = perTarget.ManagerSettingsForBuildTarget(group);
            XRPackageMetadataStore.AssignLoader(manager, "UnityEngine.XR.OpenXR.OpenXRLoader", group);
            EditorUtility.SetDirty(general);
            EditorUtility.SetDirty(manager);
            EditorUtility.SetDirty(perTarget);

            FeatureHelpers.RefreshFeatures(group);
            var openxr = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
            if (openxr == null) { Debug.LogWarning($"[Setup] No OpenXR settings for {group} yet; run setup again after the import finishes."); return; }
            openxr.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
            Enable<OculusTouchControllerProfile>(openxr);
            if (group == BuildTargetGroup.Android)
            {
                Enable<MetaQuestTouchPlusControllerProfile>(openxr); // Quest 3 / 3S controllers
                Enable<MetaQuestFeature>(openxr);
            }
            else
            {
                Enable<MetaQuestTouchPlusControllerProfile>(openxr); // Quest 3 over Link / Air Link
                Enable<ValveIndexControllerProfile>(openxr);
                Enable<HTCViveControllerProfile>(openxr);
                Enable<KHRSimpleControllerProfile>(openxr);
            }
            EditorUtility.SetDirty(openxr);
        }

        static void Enable<T>(OpenXRSettings s) where T : UnityEngine.XR.OpenXR.Features.OpenXRFeature
        {
            var f = s.GetFeature<T>();
            if (f == null) { Debug.LogWarning($"[Setup] OpenXR feature {typeof(T).Name} not found"); return; }
            f.enabled = true;
            EditorUtility.SetDirty(f);
        }

        static void TestMaterials()
        {
            const string dir = "Assets/Resources/TestMaterials";
            Directory.CreateDirectory(dir);
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            void Make(string name, Color c, Color emission)
            {
                var path = $"{dir}/{name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) { m = new Material(lit); AssetDatabase.CreateAsset(m, path); }
                m.shader = lit;
                m.SetColor("_BaseColor", c);
                m.SetFloat("_Smoothness", 0.15f);
                m.enableInstancing = true;
                if (emission != Color.black) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emission); }
                EditorUtility.SetDirty(m);
            }
            Make("Wall", new Color(0.32f, 0.33f, 0.31f), Color.black);
            Make("Floor", new Color(0.16f, 0.17f, 0.16f), Color.black);
            Make("Crate", new Color(0.38f, 0.25f, 0.13f), Color.black);
            Make("Task", new Color(0.9f, 0.75f, 0.1f), new Color(0.6f, 0.45f, 0.05f));
            Make("Mud", new Color(0.18f, 0.12f, 0.06f), Color.black);
        }

        static void Scenes()
        {
            Directory.CreateDirectory("Assets/Scenes");
            MakeScene(MenuScene, "Menu", go => go.AddComponent<MenuBootstrap>());
            MakeScene(RunScene, "Run", go => go.AddComponent<RunTestBootstrap>());
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MenuScene, true), new EditorBuildSettingsScene(RunScene, true) };
        }

        static void MakeScene(string path, string name, System.Action<GameObject> addBootstrap)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject(name + " Bootstrap");
            addBootstrap(go);
            EditorSceneManager.SaveScene(scene, path);
        }
    }
}
