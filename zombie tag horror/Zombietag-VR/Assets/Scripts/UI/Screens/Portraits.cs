// The menus' pictures of players (VR only): the 3D character in its costume, rendered once and kept.
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using ZombieTag.Art;
using ZombieTag.Play;
using ZombieTag.Run;
using ZombieTag.Services;

namespace ZombieTag.UI
{
    public static class Portraits
    {
        const int Size = 256;
        /** Far under the menu room, where only the portrait camera looks. */
        static readonly Vector3 Stage = new Vector3(0, -200, 0);
        static readonly Dictionary<string, Texture2D> kept = new Dictionary<string, Texture2D>();

        /** `full` shows the whole character, otherwise head and chest. */
        public static Texture2D Of(JToken skin, string outfit = null, bool zombie = false, bool full = false, float amount = -1)
        {
            var data = Settings.Data;
            var avatar = AvatarLook.Saved(data);
            var key = string.Join("|", skin.ToString(Formatting.None), outfit, zombie, full, amount, avatar.ToString());
            if (kept.TryGetValue(key, out var done) && done != null) return done;

            var art = ArtLibrary.Load();
            var root = new GameObject("Portrait");
            root.transform.position = Stage;
            var body = art.Spawn("character", root.transform, Vector3.zero);
            body.transform.localPosition = Vector3.zero;
            var look = new AvatarLook(art, data, body);
            var costume = Costume.For(data.Costumes, data.Outfits, skin, outfit);
            ColorUtility.TryParseHtmlString((string)skin["body"], out var shirt);
            ColorUtility.TryParseHtmlString((string)skin["accent"], out var accent);
            look.Apply(avatar, shirt, accent, costume);
            look.Tone(amount >= 0 ? amount : zombie ? 1 : 0); // `amount` is a step on the way
            var anim = body.GetComponentInChildren<Animation>();
            if (anim != null && anim["Idle"] != null)
            {
                anim.Play("Idle");
                anim.Sample();
            }

            // An outfit is shown from where it can be seen: the back, or down at the hips.
            var item = string.IsNullOrEmpty(outfit) ? null
                : data.Outfits["outfits"].FirstOrDefault(o => (string)o["id"] == outfit || (string)o["emoji"] == outfit);
            var slot = item == null ? null : (string)data.Costumes["meshes"][(string)data.Costumes["outfits"][(string)item["id"]]?[0]?["mesh"] ?? ""]?["slot"];
            var turn = slot == "back" ? 145f : 18f;
            float middle = 1.55f, half = 0.52f;
            if (slot == "hip") { middle = 1.2f; half = 0.72f; }
            else if (slot == "back" || slot == "shoulder") { middle = 1.45f; half = 0.7f; }
            else if (slot == "above") { middle = 1.7f; half = 0.65f; }
            if (full) { middle = 1.12f; half = 1.28f; }
            root.transform.rotation = Quaternion.Euler(0, turn, 0);

            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.transform.SetParent(root.transform, true);
            camera.enabled = false;
            camera.fieldOfView = 18;
            var distance = half / Mathf.Tan(9 * Mathf.Deg2Rad);
            camera.transform.position = Stage + new Vector3(0, middle * look.HeightScale, distance);
            camera.transform.rotation = Quaternion.Euler(0, 180, 0);
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = distance + 3;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0, 0, 0, 0);
            camera.allowHDR = false;
            camera.stereoTargetEye = StereoTargetEyeMask.None;

            void Lamp(Vector3 angles, float strength, Color color)
            {
                var lamp = new GameObject("Lamp").AddComponent<Light>();
                lamp.transform.SetParent(root.transform, false);
                lamp.transform.rotation = Quaternion.Euler(angles);
                lamp.type = LightType.Point;
                lamp.transform.position = Stage + new Vector3(0, middle, 0) - lamp.transform.forward * 2.5f;
                lamp.color = color;
                lamp.range = 7;
                lamp.intensity = strength;
            }

            Lamp(new Vector3(30, 150, 0), 7, new Color(1f, 0.95f, 0.88f));
            Lamp(new Vector3(10, 235, 0), 4, new Color(0.75f, 0.82f, 1f));
            Lamp(new Vector3(35, -20, 0), 6, new Color(0.6f, 0.8f, 1f));

            var target = RenderTexture.GetTemporary(Size, Size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
            var fog = RenderSettings.fog;
            RenderSettings.fog = false;
            RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = target });
            RenderSettings.fog = fog;

            var before = RenderTexture.active;
            RenderTexture.active = target;
            var picture = new Texture2D(Size, Size, TextureFormat.RGBA32, true);
            picture.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
            picture.Apply();
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(target);

            look.Destroy();
            // At once: the next portrait is taken on the same spot.
            Object.DestroyImmediate(root);
            return kept[key] = picture;
        }
    }
}
