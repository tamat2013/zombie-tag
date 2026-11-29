// What the player sees of themself (VR only): their own body from the character editor, without a head, with arms that
// reach to two hands that follow the controllers and close into fists.
using Newtonsoft.Json.Linq;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using ZombieTag.Art;
using ZombieTag.Core;
using ZombieTag.XR;

namespace ZombieTag.Run
{
    public sealed class PlayerBody
    {
        /** Where the neck is kept, from the eyes: behind and below, so looking down shows the chest and legs. */
        const float NeckBack = 0.25f, NeckBelow = 0.2f;

        sealed class Hand
        {
            public float Side; // +1 right, -1 left
            public Transform Pivot;
            public Animation Anim;
            public AvatarLook Look;
            public Transform Upper, Lower, Wrist;
            public Vector3 Shoulder; // where the upper arm sits on the body
            public float Closed;
            public bool Torch; // the flashlight is in this hand and shows
        }

        readonly CharacterView view;
        readonly XRRig rig;
        readonly Transform neck;
        readonly Hand left, right;
        readonly Light glow;
        float yaw;
        bool posed;
        float turned;
        readonly GameObject torch;
        readonly bool leftTorch;
        /** Where the beam comes out of the flashlight. */
        public Transform Lens { get; }

        public PlayerBody(ArtLibrary art, GameData data, Transform parent, EnginePlayer local, XRRig xr, Material marker, bool torchLeft,
            JToken skin, string outfit)
        {
            rig = xr;
            leftTorch = torchLeft;
            var chosen = AvatarLook.Saved(data);
            view = new CharacterView(art, parent, data, local, marker, chosen, skin, outfit);
            if (view.Animation != null) view.Animation.cullingType = AnimationCullingType.AlwaysAnimate;
            neck = Bone("Neck");

            right = MakeHand(art, data, chosen, view.Skin, 1);
            left = MakeHand(art, data, chosen, view.Skin, -1);
            NoShadows(view.Body);

            // The flashlight lies across the palm, tipped toward the fingers.
            var holder = leftTorch ? left : right;
            torch = art.Spawn("flashlight", null, Vector3.zero);
            torch.transform.SetParent(holder.Pivot, false);
            torch.transform.localPosition = new Vector3(-0.012f * holder.Side, 0, 0.014f);
            torch.transform.localRotation = Quaternion.Euler(-60, 0, 0);
            NoShadows(torch.transform);
            Lens = new GameObject("Lens").transform;
            Lens.SetParent(torch.transform, false);
            Lens.localPosition = new Vector3(0, 0, 0.115f);
            holder.Torch = true;
            if (!XRRig.HeadsetActive) Rest(holder);
            // A faint light of their own, so the player can make out their body in the dark.
            glow = new GameObject("Self Light").AddComponent<Light>();
            glow.transform.SetParent(xr.Head.transform, false);
            glow.transform.localPosition = new Vector3(0, 0.1f, 0.15f);
            glow.type = LightType.Point;
            glow.color = new Color(0.75f, 0.8f, 0.9f);
            glow.range = 1.8f;
            glow.intensity = 0.25f;
            yaw = xr.Head.transform.eulerAngles.y;
        }

        Transform Bone(string name) => view.Body.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        Hand MakeHand(ArtLibrary art, GameData data, Play.Avatar chosen, JToken skin, float side)
        {
            var letter = side > 0 ? "R" : "L";
            var go = art.Spawn("hand_" + letter.ToLowerInvariant(), null, Vector3.zero);
            var look = new AvatarLook(art, data, go);
            ColorUtility.TryParseHtmlString((string)skin["body"], out var shirt);
            ColorUtility.TryParseHtmlString((string)skin["accent"], out var accent);
            look.Apply(chosen, shirt, accent, view.Costume);
            var hand = new Hand
            {
                Side = side,
                Pivot = go.transform,
                Anim = go.GetComponentInChildren<Animation>(),
                Look = look,
                Upper = Bone("UpperArm." + letter),
                Lower = Bone("LowerArm." + letter),
                Wrist = Bone("Hand." + letter),
            };
            if (hand.Upper != null) hand.Shoulder = hand.Upper.localPosition;
            if (XRRig.HeadsetActive)
            {
                var controller = side > 0 ? rig.Right : rig.Left;
                var box = controller.Find("Model");
                if (box != null) box.gameObject.SetActive(false);
                go.transform.SetParent(controller, false);
                // The grip pose: thumb side along its +Z, fingers along its -Y.
                go.transform.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            }
            else
            {
                go.transform.SetParent(rig.Head.transform, false);
                Rest(hand);
            }
            if (hand.Anim != null && hand.Anim["Clench"] != null)
            {
                hand.Anim.cullingType = AnimationCullingType.AlwaysAnimate;
                hand.Anim.Play("Clench");
                hand.Anim["Clench"].speed = 0;
            }
            NoShadows(go.transform);
            return hand;
        }

        /** The flashlight sits in a hand: the player's own body must not black it out. */
        static void NoShadows(Transform root)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                if (r is SkinnedMeshRenderer skinned) skinned.updateWhenOffscreen = true;
            }
        }

        // ---- Hands -------------------------------------------------------------------------------------

        static void Rest(Hand hand)
        {
            if (hand.Torch)
            {
                // Held from below: the arm comes in from the side, the fingers wrap across and the beam points ahead.
                hand.Pivot.localPosition = new Vector3(0.19f * hand.Side, -0.2f, 0.4f);
                hand.Pivot.localRotation = Quaternion.LookRotation(new Vector3(-0.757f * hand.Side, 0.42f, 0.5f), new Vector3(0.437f * hand.Side, -0.243f, 0.866f));
                return;
            }
            hand.Pivot.localPosition = new Vector3(0.2f * hand.Side, -0.2f, 0.39f);
            hand.Pivot.localRotation = Quaternion.Euler(-14, -8 * hand.Side, 12 * hand.Side);
        }

        /** Without a headset there are no controllers: the screen test mode moves a hand itself. */
        public void DesktopHand(bool rightHand, Vector3 fromRest, Quaternion turn)
        {
            if (XRRig.HeadsetActive) return;
            var hand = rightHand ? right : left;
            Rest(hand);
            hand.Pivot.localPosition += Vector3.Scale(fromRest, new Vector3(hand.Side, 1, 1));
            hand.Pivot.localRotation = turn * hand.Pivot.localRotation;
        }

        public void RestDesktopHand(bool rightHand)
        {
            if (!XRRig.HeadsetActive) Rest(rightHand ? right : left);
        }

        /** Hidden for zombies, and while its hand holds a stone. */
        public void ShowTorch(bool shown)
        {
            foreach (var r in torch.GetComponentsInChildren<Renderer>(true)) r.enabled = shown;
            var holder = leftTorch ? left : right;
            if (holder.Torch == shown) return;
            holder.Torch = shown;
            if (!XRRig.HeadsetActive) Rest(holder);
        }

        /** 0 an open hand, 1 a fist. */
        public void Clench(bool rightHand, float amount)
        {
            var hand = rightHand ? right : left;
            if (hand.Torch) amount = Mathf.Max(amount, 0.8f); // wrapped around the flashlight
            hand.Closed = Mathf.MoveTowards(hand.Closed, Mathf.Clamp01(amount), Time.deltaTime * 9);
            if (hand.Anim != null && hand.Anim["Clench"] != null)
                hand.Anim["Clench"].normalizedTime = Mathf.Min(hand.Closed, 0.999f);
        }

        /** Where a held stone sits: in the middle of the palm. */
        public Transform Palm(bool rightHand) => (rightHand ? right : left).Pivot;

        public static Vector3 InPalm(bool rightHand) => new Vector3(rightHand ? -0.028f : 0.028f, -0.002f, 0.012f);

        // ---- Body --------------------------------------------------------------------------------------

        /** Walking, tasks, bites and zombie skin, like everyone else's body. */
        public void Update(GameEngine engine, EnginePlayer local, Vector3 floor, float dt)
        {
            var head = rig.Head.transform;
            var ahead = head.forward;
            if (ahead.y < -0.7f) ahead = head.up; // looking straight down: the top of the head points ahead
            else if (ahead.y > 0.7f) ahead = -head.up;
            ahead.y = 0;
            var wanted = Quaternion.LookRotation(ahead.sqrMagnitude < 0.001f ? Vector3.forward : ahead).eulerAngles.y;
            // The head may look around a little before the shoulders follow.
            var off = Mathf.DeltaAngle(yaw, wanted);
            if (Mathf.Abs(off) > 40) yaw = wanted - 40 * Mathf.Sign(off);
            yaw = Mathf.LerpAngle(yaw, wanted, 1 - Mathf.Exp(-dt * 3));

            view.Yaw = yaw;
            view.Update(engine, local, local, floor, head, dt);
            // The hands turn with the rest of the body.
            if (turned != view.Turn)
            {
                turned = view.Turn;
                right.Look.Tone(turned);
                left.Look.Tone(turned);
            }
            posed = true;
        }

        /** After the animation: keep the body under the eyes, take the head away and reach the arms to the hands. */
        public void LateUpdate()
        {
            if (!posed || neck == null) return;
            var head = rig.Head.transform;
            var root = view.Root;
            var forward = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            var wanted = head.position - forward * NeckBack + Vector3.down * NeckBelow;
            var move = wanted - neck.position;
            move.y = Mathf.Min(move.y, 0); // crouching or bent over goes down; it never floats
            // The animation puts the bones back every frame, the root only moves when the engine moves it.
            root.position += move;
            neck.localScale = Vector3.one * 0.001f;
            Reach(right);
            Reach(left);
        }

        /** Two-bone reach: shoulder and elbow turn so the arm ends at the hand's wrist. */
        void Reach(Hand hand)
        {
            if (hand.Upper == null || hand.Lower == null || hand.Wrist == null) return;
            var target = hand.Pivot.TransformPoint(new Vector3(0.012f * hand.Side, -0.005f, -0.085f));
            // A hand held out far takes the shoulder with it, so the arm never ends short of the hand.
            hand.Upper.localPosition = hand.Shoulder;
            var reach = Vector3.Distance(hand.Upper.position, hand.Lower.position) + Vector3.Distance(hand.Lower.position, hand.Wrist.position);
            var gap = target - hand.Upper.position;
            var over = gap.magnitude - reach * 0.98f;
            if (over > 0) hand.Upper.position += gap.normalized * Mathf.Min(over, 0.2f);
            // Elbows hang down, out and a little back.
            Arms.Reach(hand.Upper, hand.Lower, hand.Wrist, target, Quaternion.Euler(0, yaw, 0) * new Vector3(0.7f * hand.Side, -1f, -0.4f));
            hand.Wrist.localScale = Vector3.one * 0.001f; // the posable hand takes its place
        }

        public void Destroy()
        {
            view.Destroy();
            Object.Destroy(glow.gameObject);
            right.Look.Destroy();
            left.Look.Destroy();
            Object.Destroy(right.Pivot.gameObject);
            Object.Destroy(left.Pivot.gameObject);
        }
    }
}
