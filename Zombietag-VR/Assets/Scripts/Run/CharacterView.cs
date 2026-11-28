// One other player in 3D: the animated character, tinted by skin and role, its name tag and its see-through marker.
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UI;
using ZombieTag.Art;
using ZombieTag.Core;

namespace ZombieTag.Run
{
    public sealed class CharacterView
    {
        public readonly string Id;
        readonly GameObject root, body, marker;
        readonly Animation anim;
        readonly Canvas tag;
        readonly Text label;
        readonly Renderer[] renderers;
        readonly Material skin, face, shirt, accent, eye, iris, hair, locks;
        readonly Color hairColor;
        readonly Renderer gore;
        string clip;
        Vector3 lastPos;
        float yaw, speed;
        Role? shownRole;
        bool first = true;

        public CharacterView(ArtLibrary art, Transform parent, GameData data, EnginePlayer p, Material markerMaterial)
        {
            Id = p.Id;
            root = new GameObject("Player " + p.Name);
            root.transform.SetParent(parent, false);
            body = art.Spawn("character", root.transform, Vector3.zero);
            body.transform.localPosition = Vector3.zero;
            anim = body.GetComponentInChildren<Animation>();
            renderers = body.GetComponentsInChildren<Renderer>(true);
            foreach (var r in renderers.OfType<SkinnedMeshRenderer>()) r.updateWhenOffscreen = true;
            gore = renderers.FirstOrDefault(r => r.name == "Gore");

            var def = data.Skins["skins"].FirstOrDefault(s => (string)s["id"] == p.SkinId) ?? data.Skins["skins"][0];
            skin = new Material(art.Mat("Skin"));
            shirt = new Material(art.Mat("Shirt"));
            accent = new Material(art.Mat("Accent"));
            eye = new Material(art.Mat("Eye"));
            face = new Material(art.Mat("Face"));
            iris = new Material(art.Mat("Iris"));
            hair = new Material(art.Mat("Hair"));
            locks = new Material(art.Mat("HairCards"));
            // The hair color goes with the skin, by the same rule as in the regular game (Character.tsx).
            hairColor = Hex(HairColors[((string)def["id"]).Sum(c => c) % HairColors.Length]);
            shirt.SetColor("_BaseColor", Hex((string)def["body"]));
            accent.SetColor("_BaseColor", Hex((string)def["accent"]));
            foreach (var r in renderers)
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == art.Mat("Skin")) mats[i] = skin;
                    else if (mats[i] == art.Mat("Shirt")) mats[i] = shirt;
                    else if (mats[i] == art.Mat("Accent")) mats[i] = accent;
                    else if (mats[i] == art.Mat("Eye")) mats[i] = eye;
                    else if (mats[i] == art.Mat("Face")) mats[i] = face;
                    else if (mats[i] == art.Mat("Iris")) mats[i] = iris;
                    else if (mats[i] == art.Mat("Hair")) mats[i] = hair;
                    else if (mats[i] == art.Mat("HairCards")) mats[i] = locks;
                }
                r.sharedMaterials = mats;
            }

            tag = new GameObject("Name").AddComponent<Canvas>();
            tag.transform.SetParent(root.transform, false);
            tag.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)tag.transform;
            rt.sizeDelta = new Vector2(500, 70);
            rt.localScale = Vector3.one * 0.0026f;
            rt.localPosition = new Vector3(0, 2.05f, 0);
            tag.gameObject.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 2;
            label = Hud.MakeText(rt, 48, TextAnchor.MiddleCenter);
            Hud.Fill(label.rectTransform);

            marker = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Object.Destroy(marker.GetComponent<Collider>());
            marker.name = "Seen Through Walls";
            marker.transform.SetParent(root.transform, false);
            marker.transform.localPosition = new Vector3(0, 0.9f, 0);
            marker.transform.localScale = new Vector3(0.5f, 0.88f, 0.4f);
            marker.GetComponent<Renderer>().sharedMaterial = markerMaterial;
            marker.SetActive(false);
        }

        static readonly string[] HairColors = { "#241710", "#4a2e1a", "#8a6a3a", "#5c2414", "#151414" };

        static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.gray;

        void Dress(Role role)
        {
            if (shownRole == role) return;
            shownRole = role;
            var zombie = role == Role.Zombie;
            if (gore != null) gore.enabled = zombie; // wounds and blood
            var tone = zombie ? new Color(0.36f, 0.5f, 0.28f) : new Color(0.7f, 0.5f, 0.38f);
            skin.SetColor("_BaseColor", tone);
            face.SetColor("_BaseColor", tone);
            // Dead hair is dull and grayish.
            var strands = zombie ? Color.Lerp(hairColor, new Color(0.22f, 0.23f, 0.2f), 0.55f) : hairColor;
            hair.SetColor("_BaseColor", strands * 0.8f);
            locks.SetColor("_BaseColor", strands);
            eye.SetColor("_BaseColor", zombie ? new Color(1f, 0.75f, 0.1f) : new Color(0.62f, 0.6f, 0.57f));
            eye.SetColor("_EmissionColor", zombie ? new Color(3f, 1.6f, 0.1f) : Color.black);
            iris.SetColor("_BaseColor", zombie ? new Color(1f, 0.35f, 0.15f) : Color.white);
            iris.SetColor("_EmissionColor", zombie ? new Color(5f, 0.9f, 0.1f) : Color.black);
        }

        void Play(string name, float rate = 1)
        {
            // A hidden body cannot start a clip, and hiding it stops the one it had.
            if (anim == null || anim[name] == null || !anim.gameObject.activeInHierarchy) return;
            anim[name].speed = rate;
            anim[name].wrapMode = WrapMode.Loop;
            if (clip == name && anim.isPlaying) return;
            if (anim.isPlaying) anim.CrossFade(name, 0.2f);
            else anim.Play(name);
            clip = name;
        }

        public void Update(GameEngine engine, EnginePlayer p, EnginePlayer local, Vector3 position, Transform head, float dt)
        {
            Dress(p.Role);
            var moved = first || (position - lastPos).magnitude > 2f ? 0 : (position - lastPos).magnitude / Mathf.Max(dt, 0.001f);
            speed = Mathf.Lerp(speed, moved, 1 - Mathf.Exp(-dt * 12));
            lastPos = position;

            // Engine facing is atan2(map y, map x); world yaw is measured from +Z.
            var target = 90 - (float)p.Facing * Mathf.Rad2Deg;
            yaw = first ? target : Mathf.LerpAngle(yaw, target, 1 - Mathf.Exp(-dt * 10));
            first = false;
            root.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));

            var visible = engine.CanSee(local, p, engine.Now);
            var inSight = visible && engine.Grid.HasLineOfSight(local.X, local.Y, p.X, p.Y);
            body.SetActive(visible);
            tag.gameObject.SetActive(inSight);
            // Visible without a line of sight (scan, zombie vision, wall sight, team mates): show them through the wall.
            marker.SetActive(visible && !inSight && p.Role != local.Role);

            var zombie = p.Role == Role.Zombie;
            if (engine.IsFrozen(p)) Play("Frozen");
            else if (p.InTask || (p.Brain != null && p.Brain.WorkUntil != null && p.Brain.WorkUntil > engine.Now && speed < 0.3f)) Play("Work");
            else
            {
                var full = (float)(engine.SpeedOf(p) / engine.R.TILE) * LevelBuilder.MetersPerTile;
                var prefix = zombie ? "Zombie" : "";
                if (speed < 0.25f) Play(zombie ? "ZombieIdle" : "Idle");
                else if (speed < full * 0.6f) Play(prefix + "Walk", Mathf.Clamp(speed / 1.5f, 0.7f, 1.8f));
                else Play(prefix + "Run", Mathf.Clamp(speed / (zombie ? 3.5f : 4.5f), 0.8f, 1.5f));
            }

            if (tag.gameObject.activeSelf)
            {
                label.text = p.Doctor && p.Role == Role.Survivor && local.Role == Role.Survivor ? p.Name + "  +" : p.Name;
                label.color = zombie ? new Color(0.65f, 1f, 0.4f) : p.Doctor && local.Role == Role.Survivor ? new Color(0.5f, 0.8f, 1f) : Color.white;
                tag.transform.rotation = Quaternion.LookRotation(tag.transform.position - head.position);
            }
        }

        public void Destroy()
        {
            Object.Destroy(root);
            Object.Destroy(skin);
            Object.Destroy(face);
            Object.Destroy(iris);
            Object.Destroy(hair);
            Object.Destroy(locks);
            Object.Destroy(shirt);
            Object.Destroy(accent);
            Object.Destroy(eye);
        }
    }
}
