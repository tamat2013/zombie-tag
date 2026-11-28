// Desktop test mode only (no headset): hold a mouse button and drag to look around.
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ZombieTag.XR
{
    public sealed class DesktopLook : MonoBehaviour
    {
        const float DegreesPerPixel = 0.15f;
        public XROrigin origin;
        float pitch;

        void Update()
        {
            var mouse = Mouse.current;
            if (mouse == null || !(mouse.leftButton.isPressed || mouse.rightButton.isPressed)) return;
            var d = mouse.delta.ReadValue() * DegreesPerPixel;
            origin.RotateAroundCameraUsingOriginUp(d.x);
            pitch = Mathf.Clamp(pitch - d.y, -80f, 80f);
            transform.localRotation = Quaternion.Euler(pitch, 0, 0);
        }
    }
}
