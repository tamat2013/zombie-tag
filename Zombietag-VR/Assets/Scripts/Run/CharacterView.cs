// One other player in 3D: the animated character, tinted by skin and role, its name tag and its see-through marker.
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UI;
using ZombieTag.Art;
using ZombieTag.Core;
using ZombieTag.Play;
using Avatar = ZombieTag.Play.Avatar;

namespace ZombieTag.Run
{
    public sealed class CharacterView
    {
        public readonly string Id;
        readonly GameObject root, body, marker;
        readonly Animation anim;
        readonly Canvas tag;
        readonly Text label;
        readonly AvatarLook look;
        double? bittenAt;
        string clip;
        Vector3 lastPos;
        float yaw, speed;
        Role? shownRole;
        bool first = true;
        readonly bool own;
        /** The player's own body turns with the headset, not with where the engine last walked. */
        public float? Yaw;

        public Transform Root => root.transform;
        public Transform Body => body.transform;
        public Animation Animation => anim;

        public CharacterView(ArtLibrary art, Transform parent, GameData data, EnginePlayer p, Material markerMaterial, Avatar chosen = null)
        {
            Id = p.Id;
            own = chosen != null;
            root = new GameObject("Player " + p.Name);
            root.transform.SetParent(parent, false);
            body = art.Spawn("character", root.transform, Vector3.zero);
            body.transform.localPosition = Vector3.zero;
            anim = body.GetComponentInChildren<Animation>();

            var def = data.Skins["skins"].FirstOrDefault(s => (string)s["id"] == p.SkinId) ?? data.Skins["skins"][0];
            // Bots each get their own look, the same one every match. The shirt stays the skin's color.
            look = new AvatarLook(art, data, body);
            look.Apply(chosen ?? Avatar.Random(p.Id + p.Name, AvatarLook.Rows(data)), Hex((string)def["body"]), Hex((string)def["accent"]));

            tag = new GameObject("Name").AddComponent<Canvas>();
            tag.transform.SetParent(root.transform, false);
            tag.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)tag.transform;
            rt.sizeDelta = new Vector2(500, 70);
            rt.localScale = Vector3.one * 0.0026f;
            rt.localPosition = new Vector3(0, 2.05f * look.HeightScale, 0);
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

        static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.gray;

        void Dress(Role role)
        {
            if (shownRole == role) return;
            shownRole = role;
            look.Tone(role == Role.Zombie);
        }

        /** A bite shows where the zombie got hold; once healed it stays on as a scar. */
        void Marks(GameEngine engine, EnginePlayer p)
        {
            if (p.Role != Role.Zombie)
            {
                if (bittenAt != null) look.Heal();
                bittenAt = null;
                return;
            }
            if (p.InfectedAt == null || p.InfectedAt == bittenAt) return;
            bittenAt = p.InfectedAt;
            var by = p.InfectedBy == null ? null : engine.GetPlayer(p.InfectedBy);
            float forward = 1, right = 0;
            if (by != null)
            {
                // Engine facing is atan2(map y, map x); the player's right is (sin, -cos) of it.
                var dir = new Vector2((float)(by.X - p.X), (float)(by.Y - p.Y)).normalized;
                float cos = Mathf.Cos((float)p.Facing), sin = Mathf.Sin((float)p.Facing);
                forward = dir.x * cos + dir.y * sin;
                right = dir.x * sin - dir.y * cos;
            }
            look.Bite(BiteSpots.Pick(forward, right, (int)(p.InfectedAt.Value % 100000) + Id.Length, look.Marked));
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
            Marks(engine, p);
            var moved = first || (position - lastPos).magnitude > 2f ? 0 : (position - lastPos).magnitude / Mathf.Max(dt, 0.001f);
            speed = Mathf.Lerp(speed, moved, 1 - Mathf.Exp(-dt * 12));
            lastPos = position;

            // Engine facing is atan2(map y, map x); world yaw is measured from +Z.
            var target = Yaw ?? 90 - (float)p.Facing * Mathf.Rad2Deg;
            yaw = first || own ? target : Mathf.LerpAngle(yaw, target, 1 - Mathf.Exp(-dt * 10));
            first = false;
            root.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));

            var visible = own || engine.CanSee(local, p, engine.Now);
            var inSight = visible && engine.Grid.HasLineOfSight(local.X, local.Y, p.X, p.Y);
            body.SetActive(visible);
            tag.gameObject.SetActive(inSight && !own);
            // Visible without a line of sight (scan, zombie vision, wall sight, team mates): show them through the wall.
            marker.SetActive(!own && visible && !inSight && p.Role != local.Role);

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
            look.Destroy();
        }
    }
}
