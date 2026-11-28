// Screenshot tour for reviews and reference images: start the player with  -zt-shots <folder>
// and it saves the Menu screen, two first-person views of the test map and a top-down overview, then quits.
using System;
using System.Collections;
using System.IO;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace ZombieTag.Run
{
    public static class ScreenshotTour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-zt-shots");
            if (i < 0 || i + 1 >= args.Length) return;
            var go = new GameObject("Screenshot Tour");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<Runner>().dir = args[i + 1];
        }

        sealed class Runner : MonoBehaviour
        {
            public string dir;

            IEnumerator Start()
            {
                Directory.CreateDirectory(dir);
                yield return Frames(60);
                yield return Shot("1-menu", false);

                // Enter the map the way a player on a PC does, so the input path is checked too.
                var keyboard = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
                yield return Frames(5);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return Frames(5);
                Debug.Log($"[ScreenshotTour] After Space the scene is {SceneManager.GetActiveScene().name}");
                if (SceneManager.GetActiveScene().name != "Run") SceneManager.LoadScene("Run");
                yield return Frames(90);
                yield return Shot("2-run-first-person", false);
                var origin = FindAnyObjectByType<XROrigin>();
                origin.transform.Rotate(0, 90, 0);
                yield return Frames(10);
                yield return Shot("3-run-turned", false);

                // Top-down overview of the whole map: no fog, soft overhead light, orthographic camera.
                var boot = FindAnyObjectByType<RunTestBootstrap>();
                RenderSettings.fog = false;
                RenderSettings.ambientLight = new Color(0.45f, 0.45f, 0.45f);
                var sun = new GameObject("Overview Light").AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.intensity = 1.2f;
                sun.transform.rotation = Quaternion.Euler(60, 30, 0);
                origin.Camera.gameObject.SetActive(false);
                var cam = new GameObject("Overview Camera").AddComponent<Camera>();
                var size = boot.WorldSize;
                cam.orthographic = true;
                cam.orthographicSize = Mathf.Max(size.y / 2, size.x / 2 / cam.aspect) * 1.03f;
                cam.transform.position = new Vector3(size.x / 2, 60, size.y / 2);
                cam.transform.rotation = Quaternion.Euler(90, 0, 0);
                cam.farClipPlane = 200;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
                yield return Frames(10);
                yield return Shot("4-map-overview", true); // flipped so row 0 is on top, like the regular game's 2D map

                Debug.Log($"[ScreenshotTour] Saved to {dir}");
                Application.Quit();
            }

            static IEnumerator Frames(int n)
            {
                for (int i = 0; i < n; i++) yield return null;
            }

            IEnumerator Shot(string name, bool flipRows)
            {
                yield return new WaitForEndOfFrame();
                var tex = ScreenCapture.CaptureScreenshotAsTexture();
                if (flipRows)
                {
                    var px = tex.GetPixels32();
                    var flipped = new Color32[px.Length];
                    int w = tex.width, h = tex.height;
                    for (int y = 0; y < h; y++) Array.Copy(px, y * w, flipped, (h - 1 - y) * w, w);
                    tex.SetPixels32(flipped);
                    tex.Apply();
                }
                File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
                Destroy(tex);
            }
        }
    }
}
