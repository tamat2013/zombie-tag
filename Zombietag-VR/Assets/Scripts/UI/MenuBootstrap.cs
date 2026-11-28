// Menu scene: the big flat screen floating 2.5 m in front of the player on a near-black background.
// Stage 1 shows a check screen (data loaded, headset found); stage 5 replaces it with the real menus.
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Management;
using ZombieTag.Services;
using ZombieTag.XR;

namespace ZombieTag.UI
{
    public sealed class MenuBootstrap : MonoBehaviour
    {
        // Background of the regular game (src/theme.ts colors.bg) is used once the theme is exported; near-black for now.
        static readonly Color Background = new Color(0.02f, 0.02f, 0.03f);

        InputAction start;
        Text status;

        void Start()
        {
            var rig = XRRig.Create(Vector3.zero, Background);
            RenderSettings.ambientLight = Color.gray;

            status = BuildScreen(rig.Head.transform);
            start = XRRig.Input("start", InputActionType.Button,
                "<XRController>/{TriggerButton}", "<Keyboard>/space", "<Keyboard>/enter", "<Mouse>/leftButton", "<Gamepad>/buttonSouth");
            Refresh();
        }

        void Refresh()
        {
            string dataLine;
            try
            {
                var d = SharedDataBundle.Load();
                dataLine = $"{d.MapCount} maps · {d.SkinCount} skins · {d.AbilityCount} abilities · {d.Strings.Count} languages";
            }
            catch (System.Exception e)
            {
                dataLine = "Game data missing: " + e.Message;
            }
            var loader = XRGeneralSettings.Instance?.Manager?.activeLoader;
            var headset = loader != null ? "Headset: " + UnityEngine.XR.XRSettings.loadedDeviceName : "No headset found (desktop test mode)";
            var how = XRRig.HeadsetActive
                ? "Pull the trigger to play a match against bots (hospital)"
                : "Click or press Space to play a match against bots (hospital)\nW A S D walk · drag the mouse to look · Q E turn\n1 2 3 abilities · hold F task · G stone · Esc back";
            status.text = $"ZOMBIE TAG VR\n<size=40>v{Application.version}</size>\n\n<size=36>{dataLine}\n{headset}\n\n{how}</size>";
        }

        void Update()
        {
            if (Time.frameCount % 90 == 0) Refresh();
            if (start != null && start.WasPressedThisFrame()) SceneManager.LoadScene("Run");
        }

        void OnDestroy() => start?.Dispose();

        /** A 2.4 m wide screen at eye height, 2.5 m ahead (PROMPT.md section 5). */
        static Text BuildScreen(Transform head)
        {
            var go = new GameObject("Menu Screen");
            go.transform.position = new Vector3(0, 1.6f, 2.5f);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = head.GetComponent<Camera>();
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(1600, 900);
            rt.localScale = Vector3.one * (2.4f / 1600f);
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 3;

            var bg = new GameObject("Background").AddComponent<Image>();
            bg.transform.SetParent(go.transform, false);
            bg.color = new Color(0.07f, 0.09f, 0.08f);
            Stretch(bg.rectTransform);

            var text = new GameObject("Status").AddComponent<Text>();
            text.transform.SetParent(go.transform, false);
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 96;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = new Color(0.55f, 0.95f, 0.45f);
            text.supportRichText = true;
            Stretch(text.rectTransform);
            return text;
        }

        static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
        }
    }
}
