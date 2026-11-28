// Builds the player's XR rig in code: tracking origin, head camera and both controllers.
// Works with any OpenXR headset (Meta Quest 2/3/3S/Pro standalone, Quest Link, SteamVR, WMR).
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;

namespace ZombieTag.XR
{
    public sealed class XRRig
    {
        public XROrigin Origin;
        public Camera Head;
        public Transform Left;
        public Transform Right;

        public static XRRig Create(Vector3 position, Color background)
        {
            var root = new GameObject("XR Origin");
            root.SetActive(false); // XROrigin must not wake up before its camera is assigned
            root.transform.position = position;
            var offset = new GameObject("Camera Offset");
            offset.transform.SetParent(root.transform, false);

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.SetParent(offset.transform, false);
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 200f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = background;
            camGo.AddComponent<AudioListener>();
            var headPose = camGo.AddComponent<TrackedPoseDriver>();
            headPose.positionInput = Action("<XRHMD>/centerEyePosition", "<HandheldARInputDevice>/devicePosition");
            headPose.rotationInput = Action("<XRHMD>/centerEyeRotation", "<HandheldARInputDevice>/deviceRotation");
            headPose.trackingStateInput = Action("<XRHMD>/trackingState");
            // Seated / no headset (editor without XR): eye height so the scene is not seen from the floor.
            camGo.transform.localPosition = new Vector3(0, 1.65f, 0);

            var origin = root.AddComponent<XROrigin>();
            origin.Origin = root; // only filled in automatically inside the editor
            origin.Camera = cam;
            origin.CameraFloorOffsetObject = offset;
            origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;

            // Without a headset the camera already sits at eye height: no extra offset on top of it.
            if (!HeadsetActive) origin.CameraYOffset = 0;

            var rig = new XRRig
            {
                Origin = origin,
                Head = cam,
                Left = Controller(offset.transform, "LeftHand"),
                Right = Controller(offset.transform, "RightHand"),
            };
            root.SetActive(true);
            if (!HeadsetActive) offset.transform.localPosition = Vector3.zero;
            // Desktop test mode: no controllers are tracked, so do not leave two boxes lying on the floor.
            if (!HeadsetActive)
            {
                rig.Left.gameObject.SetActive(false);
                rig.Right.gameObject.SetActive(false);
                headPose.enabled = false;
                camGo.AddComponent<DesktopLook>().origin = origin;
            }
            return rig;
        }

        /** True when an OpenXR headset is running (Quest standalone, Link / Air Link, SteamVR). */
        public static bool HeadsetActive => UnityEngine.XR.XRSettings.isDeviceActive;

        static Transform Controller(Transform parent, string hand)
        {
            var go = new GameObject(hand + " Controller");
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            var pose = go.AddComponent<TrackedPoseDriver>();
            pose.positionInput = Action($"<XRController>{{{hand}}}/devicePosition");
            pose.rotationInput = Action($"<XRController>{{{hand}}}/deviceRotation");
            pose.trackingStateInput = Action($"<XRController>{{{hand}}}/trackingState");

            // Simple visible controller until the Blender hands replace it (stage 7).
            var model = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(model.GetComponent<Collider>());
            model.name = "Model";
            model.transform.SetParent(go.transform, false);
            model.transform.localScale = new Vector3(0.04f, 0.03f, 0.12f);
            go.SetActive(true);
            return go.transform;
        }

        static InputActionProperty Action(params string[] bindings)
        {
            var a = new InputAction(expectedControlType: null);
            foreach (var b in bindings) a.AddBinding(b);
            return new InputActionProperty(a);
        }

        /** A button or axis read from either hand, plus an optional keyboard / gamepad fallback for testing on a PC. */
        public static InputAction Input(string name, InputActionType type, params string[] bindings)
        {
            var a = new InputAction(name, type);
            foreach (var b in bindings) a.AddBinding(b);
            a.Enable();
            return a;
        }
    }
}
