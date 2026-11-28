// Menu scene: the big flat screen floating 2.5 m in front of the player on a near-black background.
// Stage 1 shows a check screen (data loaded, headset found) with Play and the character editor; stage 5 replaces it
// with the real menus. Everything is pressed by pointing (right controller or mouse) or by stick / arrow keys.
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Management;
using ZombieTag.Art;
using ZombieTag.Core;
using ZombieTag.Play;
using ZombieTag.Run;
using ZombieTag.Services;
using ZombieTag.XR;
using Avatar = ZombieTag.Play.Avatar;

namespace ZombieTag.UI
{
    public sealed class MenuBootstrap : MonoBehaviour
    {
        // Background of the regular game (src/theme.ts colors.bg) is used once the theme is exported; near-black for now.
        static readonly Color Background = new Color(0.02f, 0.02f, 0.03f);
        static readonly Color Ink = new Color(0.55f, 0.95f, 0.45f);
        static readonly Color Idle = new Color(0.13f, 0.18f, 0.15f);
        static readonly Color Lit = new Color(0.22f, 0.45f, 0.24f);

        sealed class Button
        {
            public Image Image;
            public Action Press;
            public int Line;
        }

        XRRig rig;
        RectTransform screen;
        GameObject page;
        readonly List<Button> buttons = new List<Button>();
        InputAction press, point, trigger, up, down, left, right, back;
        int line, column;
        Text status;

        GameData data;
        JObject character;
        Avatar avatar;
        AvatarLook look;
        GameObject preview;
        readonly Dictionary<string, Text> values = new Dictionary<string, Text>();
        float turn;
        int biteStep;
        bool editing, stickHeld;
        LineRenderer beam;

        void Start()
        {
            rig = XRRig.Create(Vector3.zero, Background);
            RenderSettings.ambientLight = new Color(0.45f, 0.45f, 0.48f);
            BuildScreen();

            press = XRRig.Input("press", InputActionType.Button, "<Keyboard>/space", "<Keyboard>/enter", "<Gamepad>/buttonSouth", "<XRController>{RightHand}/primaryButton");
            point = XRRig.Input("point", InputActionType.Button, "<Mouse>/leftButton");
            trigger = XRRig.Input("trigger", InputActionType.Button, "<XRController>/{TriggerButton}");
            up = XRRig.Input("up", InputActionType.Button, "<Keyboard>/upArrow", "<Keyboard>/w", "<Gamepad>/dpad/up");
            down = XRRig.Input("down", InputActionType.Button, "<Keyboard>/downArrow", "<Keyboard>/s", "<Gamepad>/dpad/down");
            left = XRRig.Input("left", InputActionType.Button, "<Keyboard>/leftArrow", "<Keyboard>/a", "<Gamepad>/dpad/left");
            right = XRRig.Input("right", InputActionType.Button, "<Keyboard>/rightArrow", "<Keyboard>/d", "<Gamepad>/dpad/right");
            back = XRRig.Input("back", InputActionType.Button, "<Keyboard>/escape", "<XRController>{RightHand}/secondaryButton");

            if (XRRig.HeadsetActive)
            {
                beam = new GameObject("Pointer").AddComponent<LineRenderer>();
                beam.material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = Ink };
                beam.widthMultiplier = 0.004f;
                beam.positionCount = 2;
            }

            try
            {
                data = SharedDataBundle.Load();
                character = data.Character;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            ShowMain();
        }

        // ---- the two pages ----

        void NewPage(float x)
        {
            if (page != null) Destroy(page);
            buttons.Clear();
            values.Clear();
            status = null;
            line = column = 0;
            screen.position = new Vector3(x, 1.5f, 2.5f);
            screen.rotation = Quaternion.LookRotation(new Vector3(x, 0, 2.5f));
            page = new GameObject("Page", typeof(RectTransform));
            page.transform.SetParent(screen, false);
            Stretch((RectTransform)page.transform);
        }

        void ShowMain()
        {
            editing = false;
            if (preview != null) Destroy(preview);
            look?.Destroy();
            look = null;
            NewPage(0);
            status = Label("", new Vector2(0, 110), new Vector2(1500, 640), 40);
            status.supportRichText = true;
            AddButton((string)character?["play"] ?? "Play", new Vector2(-240, -330), new Vector2(420, 110), 0, () => SceneManager.LoadScene("Run"));
            if (character != null)
                AddButton((string)character["title"], new Vector2(240, -330), new Vector2(420, 110), 0, ShowEditor);
            Refresh();
        }

        void Refresh()
        {
            if (status == null) return;
            var dataLine = data == null ? "Game data missing (see the log)"
                : $"{data.MapCount} maps · {data.SkinCount} skins · {data.AbilityCount} abilities · {data.Strings.Count} languages";
            var loader = XRGeneralSettings.Instance?.Manager?.activeLoader;
            var headset = loader != null ? "Headset: " + UnityEngine.XR.XRSettings.loadedDeviceName : "No headset found (desktop test mode)";
            var how = XRRig.HeadsetActive
                ? "Point and pull the trigger. Play starts a match against bots (hospital)"
                : "Click a button, or press Space to play a match against bots (hospital)\nW A S D walk · drag the mouse to look · Q E turn\n1 2 3 abilities · hold F task · G stone · Esc back";
            status.text = $"<size=96>ZOMBIE TAG VR</size>\n<size=40>v{Application.version}</size>\n\n{dataLine}\n{headset}\n\n{how}";
        }

        void ShowEditor()
        {
            editing = true;
            avatar = AvatarLook.Saved(data);
            NewPage(-0.62f);
            Label((string)character["title"], new Vector2(0, 405), new Vector2(900, 80), 60);
            var rows = (JArray)character["rows"];
            var n = 0;
            foreach (var row in rows)
            {
                var id = (string)row["id"];
                var y = 325 - n * 48;
                Label((string)row["label"], new Vector2(-270, y), new Vector2(330, 44), 32).alignment = TextAnchor.MiddleLeft;
                AddButton("<", new Vector2(-60, y), new Vector2(80, 42), n, () => Change(id, -1));
                values[id] = Label("", new Vector2(140, y), new Vector2(310, 44), 32);
                AddButton(">", new Vector2(340, y), new Vector2(80, 42), n, () => Change(id, 1));
                n++;
            }
            AddButton((string)character["random"], new Vector2(-300, -380), new Vector2(240, 70), n, () =>
            {
                avatar = Avatar.Random(Guid.NewGuid().ToString(), AvatarLook.Rows(data));
                Changed();
            });
            AddButton((string)character["bite"], new Vector2(0, -380), new Vector2(320, 70), n, PreviewBite);
            AddButton((string)character["done"], new Vector2(300, -380), new Vector2(240, 70), n, ShowMain);
            Label((string)character["help"], new Vector2(0, -435), new Vector2(950, 36), 24);
            SpawnPreview();
            Changed();
        }

        void SpawnPreview()
        {
            var art = ArtLibrary.Load();
            preview = new GameObject("Preview");
            preview.transform.position = new Vector3(0.75f, 0.05f, 2.3f);
            var body = art.Spawn("character", preview.transform, Vector3.zero);
            body.transform.localPosition = Vector3.zero;
            look = new AvatarLook(art, data, body);
            var anim = body.GetComponentInChildren<Animation>();
            if (anim != null && anim["Idle"] != null)
            {
                anim["Idle"].wrapMode = WrapMode.Loop;
                anim.Play("Idle");
            }
            var lamp = new GameObject("Key Light").AddComponent<Light>();
            lamp.type = LightType.Directional;
            lamp.intensity = 1.1f;
            lamp.transform.SetParent(preview.transform, false);
            lamp.transform.rotation = Quaternion.Euler(30, 25, 0);
            turn = 0;
            biteStep = 0;
        }

        void Change(string id, int delta)
        {
            avatar.Step(id, delta);
            Changed();
        }

        void Changed()
        {
            PlayerPrefs.SetString(AvatarLook.SaveKey, avatar.ToString());
            PlayerPrefs.Save();
            foreach (var row in (JArray)character["rows"])
            {
                var id = (string)row["id"];
                // A plain shirt takes its color from the game's skin, so there is no top color to choose.
                values[id].text = id == "topColor" && avatar["top"] == 0 ? "-" : (string)row["options"][avatar[id]];
            }
            // The shirt is the game skin's own; the editor shows the starting skin.
            var skin = data.Skins["skins"].First(s => (string)s["id"] == (string)data.Skins["defaultSkinId"]);
            look.Apply(avatar, Hex((string)skin["body"]), Hex((string)skin["accent"]));
        }

        /** Shows what a bite does: the fresh wound on a zombie, then the scar once healed, then clean again. */
        void PreviewBite()
        {
            biteStep = (biteStep + 1) % 3;
            if (biteStep == 1)
            {
                look.Bite("Bite_Neck_L");
                look.Bite("Bite_Arm_R");
                look.Tone(true);
            }
            else if (biteStep == 2)
            {
                look.Heal();
                look.Tone(false);
            }
            else
            {
                look.Clear();
                look.Tone(false);
            }
            turn = 0;
        }

        static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.gray;

        // ---- input ----

        void Update()
        {
            if (Time.frameCount % 90 == 0) Refresh();
            if (preview != null)
            {
                // Faces the player, swinging far enough to see the sides; the right stick turns it all the way round.
                var stick = rig.Right != null && XRRig.HeadsetActive ? RightStick().x : 0;
                turn += stick * 140 * Time.deltaTime;
                preview.transform.rotation = Quaternion.Euler(0, 180 + 18 + turn + Mathf.Sin(Time.time * 0.45f) * 60, 0);
            }

            var move = XRRig.HeadsetActive ? LeftStick() : Vector2.zero;
            var flicked = move.magnitude > 0.65f && !stickHeld;
            stickHeld = move.magnitude > 0.4f;
            if (up.WasPressedThisFrame() || (flicked && move.y > 0.65f)) Select(line - 1, column);
            if (down.WasPressedThisFrame() || (flicked && move.y < -0.65f)) Select(line + 1, column);
            if (left.WasPressedThisFrame() || (flicked && move.x < -0.65f)) Side(-1);
            if (right.WasPressedThisFrame() || (flicked && move.x > 0.65f)) Side(1);
            if (editing && back.WasPressedThisFrame())
            {
                ShowMain();
                return;
            }

            Button pointed = null;
            if (XRRig.HeadsetActive)
            {
                pointed = Under(new Ray(rig.Right.position, rig.Right.forward), out var hit);
                beam.SetPosition(0, rig.Right.position);
                beam.SetPosition(1, hit);
            }
            else if (Mouse.current != null) pointed = Under(rig.Head.ScreenPointToRay(Mouse.current.position.ReadValue()), out _);
            if (pointed != null && (XRRig.HeadsetActive || Mouse.current.delta.ReadValue() != Vector2.zero))
            {
                line = pointed.Line;
                column = InLine(line).IndexOf(pointed);
                Highlight();
            }

            if (point.WasPressedThisFrame()) pointed?.Press();
            else if (trigger.WasPressedThisFrame()) (pointed ?? Selected())?.Press();
            else if (press.WasPressedThisFrame()) Selected()?.Press();
        }

        InputAction leftStick, rightStick;

        Vector2 LeftStick() => (leftStick ??= XRRig.Input("menuMove", InputActionType.Value, "<XRController>{LeftHand}/{Primary2DAxis}")).ReadValue<Vector2>();
        Vector2 RightStick() => (rightStick ??= XRRig.Input("menuTurn", InputActionType.Value, "<XRController>{RightHand}/{Primary2DAxis}")).ReadValue<Vector2>();

        List<Button> InLine(int l) => buttons.Where(b => b.Line == l).ToList();

        Button Selected()
        {
            var row = InLine(line);
            return row.Count == 0 ? null : row[Mathf.Clamp(column, 0, row.Count - 1)];
        }

        void Select(int l, int c)
        {
            if (buttons.Count == 0) return;
            var lines = buttons.Max(b => b.Line) + 1;
            line = (l % lines + lines) % lines;
            column = Mathf.Clamp(c, 0, InLine(line).Count - 1);
            Highlight();
        }

        /** Left and right: change the value on an editor row, otherwise move along the buttons. */
        void Side(int delta)
        {
            var row = InLine(line);
            if (row.Count == 0) return;
            if (editing && row.Count == 2)
            {
                column = delta < 0 ? 0 : 1;
                Highlight();
                row[column].Press();
            }
            else Select(line, (column + delta + row.Count) % row.Count);
        }

        void Highlight()
        {
            var selected = Selected();
            foreach (var b in buttons) b.Image.color = b == selected ? Lit : Idle;
        }

        /** The button a ray from the controller or the mouse hits, and where the ray meets the screen. */
        Button Under(Ray ray, out Vector3 hit)
        {
            hit = ray.GetPoint(3);
            if (!new Plane(screen.forward, screen.position).Raycast(ray, out var distance)) return null;
            hit = ray.GetPoint(distance);
            var local = screen.InverseTransformPoint(hit);
            foreach (var b in buttons)
            {
                var r = b.Image.rectTransform;
                var p = r.InverseTransformPoint(screen.TransformPoint(local));
                if (r.rect.Contains(p)) return b;
            }
            return null;
        }

        // ---- building blocks ----

        /** A 2.4 m wide screen at about eye height, 2.5 m ahead (PROMPT.md section 5). */
        void BuildScreen()
        {
            var go = new GameObject("Menu Screen");
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = rig.Head;
            screen = (RectTransform)go.transform;
            screen.sizeDelta = new Vector2(1000, 940);
            screen.localScale = Vector3.one * 0.0016f;
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 3;

            var bg = new GameObject("Background").AddComponent<Image>();
            bg.transform.SetParent(go.transform, false);
            bg.color = new Color(0.07f, 0.09f, 0.08f);
            Stretch(bg.rectTransform);
        }

        Text Label(string content, Vector2 at, Vector2 size, int fontSize)
        {
            var text = new GameObject("Text").AddComponent<Text>();
            text.transform.SetParent(page.transform, false);
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Ink;
            text.text = content;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.rectTransform.sizeDelta = size;
            text.rectTransform.anchoredPosition = at;
            return text;
        }

        void AddButton(string content, Vector2 at, Vector2 size, int onLine, Action act)
        {
            var image = new GameObject("Button " + content).AddComponent<Image>();
            image.transform.SetParent(page.transform, false);
            image.rectTransform.sizeDelta = size;
            image.rectTransform.anchoredPosition = at;
            var text = Label(content, Vector2.zero, size, size.y > 60 ? 40 : 30);
            text.transform.SetParent(image.transform, false);
            text.rectTransform.anchoredPosition = Vector2.zero;
            text.color = Color.white;
            buttons.Add(new Button { Image = image, Press = act, Line = onLine });
            Highlight();
        }

        static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
        }

        void OnDestroy()
        {
            look?.Destroy();
            foreach (var a in new[] { press, point, trigger, up, down, left, right, back, leftStick, rightStick }) a?.Dispose();
        }
    }
}
