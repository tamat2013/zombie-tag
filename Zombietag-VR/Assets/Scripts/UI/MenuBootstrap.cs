// Menu scene: the menus of the regular game on a big screen in front of the player. Everything is pressed by pointing
// (right controller or mouse) or by moving with the stick / arrow keys and pressing the trigger, A, Space or Enter.
using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using ZombieTag.Services;
using ZombieTag.XR;

namespace ZombieTag.UI
{
    public sealed class MenuBootstrap : MonoBehaviour
    {
        XRRig rig;
        MenuPanel panel;
        MenuAudio sound;
        HomeScreen home;
        CharacterScreen editor;
        Page page = Page.Home;
        bool vrTab, stickHeld;
        LineRenderer beam;
        InputAction press, point, trigger, up, down, left, right, back, leftStick, rightStick;

        /** The page on the screen (the screenshot tour looks at it). */
        public Page Current => page;
        public MenuPanel Panel => panel;

        void Start()
        {
            Kit.Refresh();
            rig = XRRig.Create(Vector3.zero, Kit.Bg);
            RenderSettings.ambientLight = new Color(0.45f, 0.45f, 0.48f);
            panel = MenuPanel.Create(rig, Kit.Bg);
            sound = new MenuAudio(transform);

            press = XRRig.Input("press", InputActionType.Button, "<Keyboard>/space", "<Keyboard>/enter", "<Gamepad>/buttonSouth", "<XRController>{RightHand}/primaryButton");
            point = XRRig.Input("point", InputActionType.Button, "<Mouse>/leftButton");
            trigger = XRRig.Input("trigger", InputActionType.Button, "<XRController>/{TriggerButton}");
            up = XRRig.Input("up", InputActionType.Button, "<Keyboard>/upArrow", "<Keyboard>/w", "<Gamepad>/dpad/up");
            down = XRRig.Input("down", InputActionType.Button, "<Keyboard>/downArrow", "<Keyboard>/s", "<Gamepad>/dpad/down");
            left = XRRig.Input("left", InputActionType.Button, "<Keyboard>/leftArrow", "<Keyboard>/a", "<Gamepad>/dpad/left");
            right = XRRig.Input("right", InputActionType.Button, "<Keyboard>/rightArrow", "<Keyboard>/d", "<Gamepad>/dpad/right");
            back = XRRig.Input("back", InputActionType.Button, "<Keyboard>/escape", "<XRController>{RightHand}/secondaryButton");
            leftStick = XRRig.Input("menuMove", InputActionType.Value, "<XRController>{LeftHand}/{Primary2DAxis}");
            rightStick = XRRig.Input("menuTurn", InputActionType.Value, "<XRController>{RightHand}/{Primary2DAxis}");

            if (XRRig.HeadsetActive)
            {
                beam = new GameObject("Pointer").AddComponent<LineRenderer>();
                beam.material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = Kit.Toxic };
                beam.widthMultiplier = 0.004f;
                beam.positionCount = 2;
            }
            Show(null);
        }

        void Open(Page next)
        {
            page = next;
            Show(null);
        }

        void Home() => Open(Page.Home);

        /** Builds the current page again, keeping `keep` selected. */
        void Show(string keep)
        {
            if (panel == null) return;
            editor?.Close();
            editor = null;
            home = null;
            Kit.Refresh();
            panel.Select(null);
            panel.Page.Clear();
            var content = Shell.Build(panel.Page, page, Open);
            var first = "Back";
            if (page == Page.Settings)
            {
                SettingsScreen.Build(content, vrTab, tab =>
                {
                    vrTab = tab;
                    Redraw();
                }, Redraw, id => sound.Play(id), Home);
                first = vrTab ? "VR" : "General";
            }
            else if (page == Page.Skins)
            {
                editor = new CharacterScreen();
                editor.Build(content, panel, Home);
                first = "height:next";
            }
            else
            {
                home = new HomeScreen();
                home.Build(content, () => SceneManager.LoadScene("Run"));
                first = "Play now";
            }
            panel.Select(panel.Find(keep ?? first) ?? panel.Find(first));
        }

        void Redraw() => Show(panel.Selected?.name);

        void Update()
        {
            if (panel == null) return;
            sound.Update();
            home?.Animate(Time.time);
            editor?.Update(XRRig.HeadsetActive ? rightStick.ReadValue<Vector2>().x : 0);

            var move = XRRig.HeadsetActive ? leftStick.ReadValue<Vector2>() : Vector2.zero;
            var flicked = move.magnitude > 0.65f && !stickHeld;
            stickHeld = move.magnitude > 0.4f;
            if (up.WasPressedThisFrame() || (flicked && move.y > 0.65f)) panel.Move(new Vector2(0, -1));
            if (down.WasPressedThisFrame() || (flicked && move.y < -0.65f)) panel.Move(new Vector2(0, 1));
            if (left.WasPressedThisFrame() || (flicked && move.x < -0.65f)) Side(-1);
            if (right.WasPressedThisFrame() || (flicked && move.x > 0.65f)) Side(1);
            if (page != Page.Home && back.WasPressedThisFrame())
            {
                Home();
                return;
            }

            var pointed = Pointed();
            if (point.WasPressedThisFrame()) Activate(pointed);
            else if (trigger.WasPressedThisFrame()) Activate(pointed ?? panel.Selected);
            else if (press.WasPressedThisFrame()) Activate(panel.Selected);
        }

        /** What the controller or the mouse points at; pointing at something selects it. */
        VisualElement Pointed()
        {
            Ray ray;
            var moved = true;
            if (XRRig.HeadsetActive) ray = new Ray(rig.Right.position, rig.Right.forward);
            else if (Mouse.current != null)
            {
                ray = rig.Head.ScreenPointToRay(Mouse.current.position.ReadValue());
                // A mouse left lying still must not take the selection back from the arrow keys.
                moved = Mouse.current.delta.ReadValue() != Vector2.zero;
            }
            else return null;

            var onScreen = panel.Hit(ray, out var at, out var world);
            if (beam != null)
            {
                beam.SetPosition(0, rig.Right.position);
                beam.SetPosition(1, world);
                panel.ShowPointer(world, onScreen);
            }
            var pointed = onScreen ? panel.Pick(at) : null;
            if (pointed != null && moved) panel.Select(pointed);
            return pointed;
        }

        /** Left and right: change the value on an editor row, otherwise move along the page. */
        void Side(int delta)
        {
            var name = panel.Selected?.name;
            var split = name?.IndexOf(':') ?? -1;
            if (split < 0)
            {
                panel.Move(new Vector2(delta, 0));
                return;
            }
            // The arrow on that side of the row; right-to-left pages have "next" on the left.
            var next = (delta > 0) != Kit.Rtl;
            var arrow = panel.Find(name.Substring(0, split) + (next ? ":next" : ":prev"));
            panel.Select(arrow);
            Activate(arrow);
        }

        /** Presses an element of the page by its name, as the pointer would (the screenshot tour). */
        public void PressByName(string key)
        {
            var element = panel.Find(key);
            if (element == null) Debug.LogError("[Menu] Nothing to press called " + key);
            else Activate(element);
        }

        void Activate(VisualElement element)
        {
            if (!(element?.userData is Press pressed)) return;
            panel.Select(element);
            if (pressed.Click > 0) sound.Play("click", pressed.Click);
            pressed.Run();
        }

        void OnDestroy()
        {
            editor?.Close();
            foreach (var a in new[] { press, point, trigger, up, down, left, right, back, leftStick, rightStick }) a?.Dispose();
        }
    }
}
