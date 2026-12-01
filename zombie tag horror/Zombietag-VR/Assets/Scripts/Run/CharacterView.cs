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
        /** How far toward a zombie this player looks right now (0..1), and what was last painted. */
        public float Turn { get; private set; }
        float painted = -1;
        /** A cured player comes back to their own colors over this long. */
        const float CureSeconds = 3;
        bool first = true;
        readonly bool own;
        /** The player's own body turns with the headset, not with where the engine last walked. */
        public float? Yaw;
        readonly GameObject torch;
        readonly Light beam;
        readonly Transform upperArm, lowerArm, hand;
        readonly float height;
        bool holding;
        readonly Transform neckBone;
        readonly Transform mouth;
        readonly Transform skull;
        readonly Vector3 faceAhead, faceUp; // which way the face looks, as the head bone sees it
        string act; // "Bite" or "Bitten" while a bite is being shown
        float? yawBefore;

        public bool Gone => root == null;
        public JToken Skin { get; }
        public ZombieTag.Play.Costume Costume { get; }
        public Transform Neck => neckBone;
        /** Where this character's teeth are. */
        public Transform Mouth => mouth;
        /** The mark the last bite left. */
        public string BittenSpot { get; private set; }

        public Transform Root => root.transform;
        public Transform Body => body.transform;
        public Animation Animation => anim;

        public CharacterView(ArtLibrary art, Transform parent, GameData data, EnginePlayer p, Material markerMaterial, Avatar chosen = null,
            JToken skin = null, string outfit = null)
        {
            Id = p.Id;
            own = chosen != null;
            root = new GameObject("Player " + p.Name);
            root.transform.SetParent(parent, false);
            body = art.Spawn("character", root.transform, Vector3.zero);
            body.transform.localPosition = Vector3.zero;
            anim = body.GetComponentInChildren<Animation>();

            // A designed skin is not in the shared list: whoever knows it hands it in.
            var def = skin ?? data.Skins["skins"].FirstOrDefault(s => (string)s["id"] == p.SkinId) ?? data.Skins["skins"][0];
            Skin = def;
            Costume = ZombieTag.Play.Costume.For(data.Costumes, data.Outfits, def, outfit ?? p.Outfit);
            // Bots each get their own look, the same one every match. The shirt stays the skin's color.
            look = new AvatarLook(art, data, body);
            look.Apply(chosen ?? Avatar.Random(p.Id + p.Name, AvatarLook.Rows(data)), Hex((string)def["body"]), Hex((string)def["accent"]), Costume);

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

            Transform Bone(string bone) => body.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == bone);
            neckBone = Bone("Neck");
            var headBone = Bone("Head");
            if (headBone != null)
            {
                // The painted lips of the model, in its rest pose; the anchor then rides on the head.
                mouth = new GameObject("Mouth").transform;
                mouth.position = body.transform.TransformPoint(new Vector3(0, 1.608f, 0.12f));
                mouth.SetParent(headBone, true);
                skull = headBone;
                faceAhead = Quaternion.Inverse(headBone.rotation) * body.transform.forward;
                faceUp = Quaternion.Inverse(headBone.rotation) * body.transform.up;
            }
            if (own) return; // the player's own flashlight is in their posable hand (PlayerBody)
            height = look.HeightScale;
            upperArm = Bone("UpperArm.R");
            lowerArm = Bone("LowerArm.R");
            hand = Bone("Hand.R");
            torch = art.Spawn("flashlight", root.transform, Vector3.zero);
            foreach (var r in torch.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            beam = new GameObject("Beam").AddComponent<Light>();
            beam.transform.SetParent(torch.transform, false);
            beam.transform.localPosition = new Vector3(0, 0, 0.115f);
            beam.type = LightType.Spot;
            beam.color = new Color(1f, 0.95f, 0.82f);
            beam.spotAngle = 55;
            beam.innerSpotAngle = 18;
            beam.intensity = 9;
            beam.shadows = LightShadows.None; // the headset affords no more shadows: the range stops at walls instead
            beam.enabled = false;
            torch.SetActive(false);
        }

        /** Whether this player is holding a lit flashlight right now. */
        public bool HoldsTorch => holding;

        /** Turns on the light itself, reaching `range` meters (0 turns it off). */
        public void Beam(float range)
        {
            if (beam == null) return;
            beam.enabled = holding && range > 0;
            beam.range = range;
        }

        /** A bite takes the character over until End. */
        public void Begin(string animation)
        {
            if (act == null) yawBefore = Yaw;
            act = animation;
            clip = null;
        }

        public void End()
        {
            act = null;
            Yaw = yawBefore;
            look.Maw(false, 0);
        }

        public void Maw(bool shown, float shut) => look.Maw(shown, shut);

        /** After the animation: the face turns to a point, the head a little to one side. */
        public void FaceToward(Vector3 point, float weight)
        {
            if (skull == null) return;
            var now = Quaternion.LookRotation(skull.rotation * faceAhead, skull.rotation * faceUp);
            var way = (point - skull.position).normalized;
            var wanted = Quaternion.LookRotation(way, Quaternion.AngleAxis(16, way) * Vector3.up);
            skull.rotation = Quaternion.Slerp(Quaternion.identity, wanted * Quaternion.Inverse(now), weight) * skull.rotation;
        }

        /** After the animation: the right arm comes up and points the flashlight ahead. */
        public void LateUpdate()
        {
            if (!holding || upperArm == null || lowerArm == null || hand == null) return;
            var turn = Quaternion.Euler(0, yaw, 0);
            var target = upperArm.position + turn * new Vector3(-0.02f, -0.24f, 0.3f) * height;
            Arms.Reach(upperArm, lowerArm, hand, target, turn * new Vector3(0.6f, -1f, -0.3f));
            var along = turn * Quaternion.Euler(6, 0, 0) * Vector3.forward;
            // In the middle of the palm: a little past the wrist, on the inner side of the hand.
            var palm = hand.position + (hand.position - lowerArm.position).normalized * 0.075f * height - turn * Vector3.right * 0.012f;
            torch.transform.SetPositionAndRotation(palm, Quaternion.LookRotation(along));
        }

        static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.gray;

        /** Turns bit by bit for as long as a bite keeps them down; a cure runs it back. */
        void Dress(GameEngine engine, EnginePlayer p, float dt)
        {
            var wanted = p.Role != Role.Zombie ? 0
                : engine.IsFrozen(p) ? 1 - (float)(engine.FrozenLeftMs(p) / engine.R.INFECT_FREEZE_MS)
                : 1;
            Turn = painted >= 0 && wanted < Turn ? Mathf.MoveTowards(Turn, wanted, dt / CureSeconds) : wanted;
            // Repainting every frame would be waste; the ends are always reached exactly.
            if (Turn == painted || Mathf.Abs(Turn - painted) < 0.01f && Turn > 0 && Turn < 1) return;
            painted = Turn;
            look.Tone(Turn);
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
            // A bite that is seen goes for the neck; without a known biter the mark is where they could have reached.
            BittenSpot = by != null
                ? BiteSpots.AtNeck(right, look.Marked)
                : BiteSpots.Pick(forward, right, (int)(p.InfectedAt.Value % 100000) + Id.Length, look.Marked);
            look.Bite(BittenSpot);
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

        void PlayOnce(string name)
        {
            if (clip == name || anim == null || anim[name] == null || !anim.gameObject.activeInHierarchy) return;
            anim[name].speed = 1;
            anim[name].wrapMode = WrapMode.ClampForever;
            anim.Rewind(name);
            anim.CrossFade(name, 0.1f);
            clip = name;
        }

        public void Update(GameEngine engine, EnginePlayer p, EnginePlayer local, Vector3 position, Transform head, float dt)
        {
            Dress(engine, p, dt);
            Marks(engine, p);
            var moved = first || (position - lastPos).magnitude > 2f ? 0 : (position - lastPos).magnitude / Mathf.Max(dt, 0.001f);
            speed = Mathf.Lerp(speed, moved, 1 - Mathf.Exp(-dt * 12));
            lastPos = position;

            // Engine facing is atan2(map y, map x); world yaw is measured from +Z.
            var target = Yaw ?? 90 - (float)p.Facing * Mathf.Rad2Deg;
            yaw = first || own ? target : Mathf.LerpAngle(yaw, target, 1 - Mathf.Exp(-dt * 10));
            first = false;
            root.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));

            var visible = own || act != null || engine.CanSee(local, p, engine.Now);
            var inSight = visible && engine.Grid.HasLineOfSight(local.X, local.Y, p.X, p.Y);
            body.SetActive(visible);
            tag.gameObject.SetActive(inSight && !own && act == null);
            // Visible without a line of sight (scan, zombie vision, wall sight, team mates): show them through the wall.
            marker.SetActive(!own && act == null && visible && !inSight && p.Role != local.Role);

            var zombie = p.Role == Role.Zombie;
            if (act != null) PlayOnce(act);
            else if (engine.IsFrozen(p)) Play("Frozen");
            else if (p.InTask || (p.Brain != null && p.Brain.WorkUntil != null && p.Brain.WorkUntil > engine.Now && speed < 0.3f)) Play("Work");
            else
            {
                var full = (float)(engine.SpeedOf(p) / engine.R.TILE) * LevelBuilder.MetersPerTile;
                var prefix = zombie ? "Zombie" : "";
                if (speed < 0.25f) Play(zombie ? "ZombieIdle" : "Idle");
                else if (speed < full * 0.6f) Play(prefix + "Walk", Mathf.Clamp(speed / 1.5f, 0.7f, 1.8f));
                else Play(prefix + "Run", Mathf.Clamp(speed / (zombie ? 3.5f : 4.5f), 0.8f, 1.5f));
            }

            if (torch != null)
            {
                // Survivors carry one; both hands are busy at a task.
                holding = visible && !zombie && clip != "Work";
                torch.SetActive(holding);
                if (!holding) beam.enabled = false;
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
