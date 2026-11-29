// The bite you can see (VR only): the zombie lunges, opens a mouth full of teeth and gets hold of the neck. The bitten
// player sees the face come at them; the zombie player sees their own jaws close on the victim. Looks only: nothing in
// the match, and never the camera, is moved by it.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using ZombieTag.Art;

namespace ZombieTag.Run
{
    public sealed class BiteScene
    {
        // Seconds, in step with the "Bite" and "Bitten" animations.
        public const float Length = 1.5f;
        const float Contact = 0.33f, Release = 1.15f, Opening = 0.11f;
        static readonly float[] Chomps = { Contact, 0.65f, 0.9f };
        const float JawsAway = 0.32f, JawsSize = 1.15f;

        sealed class Act
        {
            public CharacterView Biter, Victim; // null for the player themself
            public float Start;
            public int Chomped;
            public Vector3 Way; // flat, from the player's eyes to the other one
            public Light Glow;
            public GameObject Jaws;
            public Transform Upper, Lower;
            public Vector3 UpperRest, LowerRest;
            public bool Mine => Biter == null || Victim == null;
        }

        readonly ArtLibrary art;
        readonly Transform head;
        readonly List<Act> acts = new List<Act>();

        /** The screenshot tour holds every bite at this moment. */
        public float? Hold { get; set; }

        public BiteScene(ArtLibrary library, Transform eyes)
        {
            art = library;
            head = eyes;
        }

        /** `biter` or `victim` is null when that one is the player themself. */
        public void Begin(CharacterView biter, CharacterView victim)
        {
            if (biter == null && victim == null) return;
            for (var i = acts.Count - 1; i >= 0; i--)
                if (Uses(acts[i], biter) || Uses(acts[i], victim)) End(i);

            var ahead = head.forward;
            ahead.y = 0;
            ahead = ahead.sqrMagnitude < 0.01f ? Vector3.forward : ahead.normalized;
            var act = new Act { Biter = biter, Victim = victim, Start = Time.time, Way = ahead };
            var turned = Quaternion.LookRotation(ahead).eulerAngles.y;
            biter?.Begin("Bite");
            victim?.Begin("Bitten");
            // Toward the player's eyes, or with the neck turned toward them.
            if (victim == null) biter.Yaw = turned + 180;
            if (biter == null) victim.Yaw = turned + 150;

            if (act.Mine)
            {
                act.Glow = new GameObject("Bite Light").AddComponent<Light>();
                act.Glow.type = LightType.Point;
                act.Glow.color = new Color(1f, 0.72f, 0.62f);
                act.Glow.range = 0.9f;
                act.Glow.intensity = 0;
            }
            if (biter == null) MakeJaws(act);
            acts.Add(act);
        }

        static bool Uses(Act act, CharacterView view) => view != null && (act.Biter == view || act.Victim == view);

        void MakeJaws(Act act)
        {
            act.Jaws = art.Spawn("jaws", head, Vector3.zero);
            act.Jaws.transform.localPosition = new Vector3(0, 0, JawsAway);
            act.Jaws.transform.localRotation = Quaternion.identity;
            act.Jaws.transform.localScale = Vector3.one * JawsSize;
            foreach (var r in act.Jaws.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Transform Part(string name) => act.Jaws.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
            act.Upper = Part("Jaw_Upper");
            act.Lower = Part("Jaw_Lower");
            if (act.Upper != null) act.UpperRest = act.Jaws.transform.InverseTransformPoint(act.Upper.position);
            if (act.Lower != null) act.LowerRest = act.Jaws.transform.InverseTransformPoint(act.Lower.position);
            act.Jaws.SetActive(false);
        }

        float Elapsed(Act act) => Hold.HasValue ? Mathf.Min(Time.time - act.Start, Hold.Value) : Time.time - act.Start;

        /** How far the mouth is closed, 0 gaping to 1 snapped shut. */
        static float Shut(float t)
        {
            var shut = t < Contact ? Mathf.InverseLerp(Contact - 0.08f, Contact, t) : 1;
            for (var i = 1; i < Chomps.Length; i++)
                shut -= Mathf.Max(0, 1 - Mathf.Abs(t - (Chomps[i] - Opening)) / Opening);
            return Mathf.Clamp01(shut);
        }

        static float Weight(float t) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.06f, Contact, t)) * (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Release, Length, t)));

        /** Before the characters update. Returns the number of the player's own chomp that lands now (0 the first), or -1. */
        public int Tick()
        {
            var chomp = -1;
            for (var i = acts.Count - 1; i >= 0; i--)
            {
                var act = acts[i];
                var t = Elapsed(act);
                if (t >= Length || (act.Biter != null && act.Biter.Gone) || (act.Victim != null && act.Victim.Gone))
                {
                    End(i);
                    continue;
                }
                var shut = Shut(t);
                act.Biter?.Maw(true, shut);
                if (act.Chomped < Chomps.Length && t >= Chomps[act.Chomped])
                {
                    if (act.Mine) chomp = act.Chomped;
                    act.Chomped++;
                }
                if (act.Jaws == null) continue;
                act.Jaws.SetActive(t > 0.12f);
                var open = Mathf.Max(1 - shut, Mathf.InverseLerp(Release, Length, t));
                var gap = Vector3.up * (open * 0.11f);
                if (act.Upper != null) act.Upper.position = act.Jaws.transform.TransformPoint(act.UpperRest + gap);
                if (act.Lower != null) act.Lower.position = act.Jaws.transform.TransformPoint(act.LowerRest - gap);
            }
            return chomp;
        }

        /** After the animations: the mouth and the neck are brought together. */
        public void LateUpdate()
        {
            foreach (var act in acts)
            {
                if ((act.Biter != null && act.Biter.Gone) || (act.Victim != null && act.Victim.Gone)) continue;
                var w = Weight(Elapsed(act));
                var eyes = head.position;
                var light = eyes;
                if (act.Victim == null)
                {
                    // Right in front of the player's face, a little to one side.
                    var target = eyes + Quaternion.Euler(0, 7, 0) * act.Way * 0.34f + Vector3.down * 0.07f;
                    act.Biter.FaceToward(eyes, w); // before moving: the mouth turns with the head
                    Bring(act.Biter.Root, act.Biter.Mouth, target, w, -0.9f, 0.4f);
                    light = Vector3.Lerp(eyes, target, 0.4f) + Vector3.up * 0.14f;
                }
                else if (act.Biter == null)
                {
                    var target = eyes + act.Way * 0.55f + Vector3.down * 0.2f;
                    Bring(act.Victim.Root, act.Victim.Neck, target, w, -0.9f, 0.4f);
                    light = eyes + act.Way * 0.46f + Vector3.up * 0.14f; // beyond the teeth, on the victim
                }
                else
                {
                    var neck = act.Victim.Neck;
                    if (neck == null) continue;
                    var side = act.Victim.BittenSpot != null && act.Victim.BittenSpot.EndsWith("_L") ? -1 : 1;
                    var target = neck.position + act.Victim.Root.right * (0.075f * side);
                    Bring(act.Biter.Root, act.Biter.Mouth, target, w, -0.4f, 0.15f);
                }
                if (act.Glow == null) continue;
                act.Glow.transform.position = light;
                act.Glow.intensity = 0.3f * w;
            }
        }

        static void Bring(Transform root, Transform part, Vector3 target, float w, float down, float up)
        {
            if (part == null) return;
            var move = (target - part.position) * w;
            move.y = Mathf.Clamp(move.y, down, up);
            root.position += move;
        }

        void End(int index)
        {
            var act = acts[index];
            acts.RemoveAt(index);
            if (act.Biter != null && !act.Biter.Gone) act.Biter.End();
            if (act.Victim != null && !act.Victim.Gone) act.Victim.End();
            if (act.Glow != null) Object.Destroy(act.Glow.gameObject);
            if (act.Jaws != null) Object.Destroy(act.Jaws);
        }
    }
}
