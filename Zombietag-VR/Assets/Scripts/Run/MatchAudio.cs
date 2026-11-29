// The regular game's sound effects, played in 3D. How loud each one is follows the same rules as the regular game,
// including the player's sound settings; the position adds the direction it comes from. With spatial audio on, a sound
// from behind the head or from the other side of a wall is also muffled.
using System;
using System.Collections.Generic;
using UnityEngine;
using ZombieTag.Services;

namespace ZombieTag.Run
{
    public sealed class MatchAudio
    {
        const float Open = 22000;

        readonly Transform head;
        readonly Func<Vector3, Vector3, float, float> reach;
        readonly bool spatial;
        readonly float sfx, behindHz, wallHz;
        readonly Transform root;
        readonly AudioSource flat, music;
        readonly List<AudioSource> pool = new List<AudioSource>();
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        int next;

        /** `reach` says how far a sound gets from a point toward a direction (LevelBuilder.SoundReach). */
        public MatchAudio(Transform head, Func<Vector3, Vector3, float, float> reach)
        {
            this.head = head;
            this.reach = reach;
            var prefs = Settings.Sound;
            sfx = prefs.Muted ? 0 : (float)prefs.Sfx;
            spatial = Settings.Vr.SpatialAudio;
            behindHz = (float)Settings.Data.Vr["spatial"]["behindHz"];
            wallHz = (float)Settings.Data.Vr["spatial"]["wallHz"];
            root = new GameObject("Audio").transform;
            flat = Source("Flat", 0);
            music = Source("Music", 0);
            for (int i = 0; i < 12; i++)
            {
                var source = Source("3D", spatial ? 1 : 0);
                if (spatial) source.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency = Open;
                pool.Add(source);
            }
            music.clip = Clip("vr-music-game");
            music.loop = true;
            music.volume = prefs.Muted ? 0 : (float)(prefs.Music * (double)Settings.Data.Ui["musicGains"]["game"]);
            music.Play();
        }

        AudioSource Source(string name, float spatial)
        {
            var s = new GameObject(name).AddComponent<AudioSource>();
            s.transform.SetParent(root, false);
            s.playOnAwake = false;
            s.spatialBlend = spatial;
            s.dopplerLevel = 0;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 500; // no extra falloff from Unity: the volume passed in already includes distance
            s.maxDistance = 600;
            return s;
        }

        AudioClip Clip(string id)
        {
            if (!clips.TryGetValue(id, out var c))
                clips[id] = c = id == "squelch" ? Squelch() : id == "crumble" ? Crumble() : Resources.Load<AudioClip>("Sounds/" + id);
            return c;
        }

        // ---- Sounds only the 3D view has, made here ----------------------------------------------------

        const int Rate = 22050;

        static AudioClip Made(string name, float[] samples)
        {
            var clip = AudioClip.Create(name, samples.Length, 1, Rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /** A foot sinking into something thick: muffled wet noise and a few rising blips. */
        static AudioClip Squelch()
        {
            var r = new System.Random(5);
            var s = new float[(int)(Rate * 0.34f)];
            var low = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                var t = i / (float)Rate;
                low += ((float)(r.NextDouble() * 2 - 1) - low) * Mathf.Lerp(0.22f, 0.03f, t / 0.34f);
                s[i] = low * 1.7f * Mathf.Min(1, t * 60) * Mathf.Exp(-t * 11);
            }
            foreach (var (start, pitch) in new[] { (0.05f, 170f), (0.12f, 260f), (0.2f, 140f) })
            {
                var phase = 0f;
                for (int i = (int)(start * Rate), n = 0; n < Rate / 20 && i < s.Length; i++, n++)
                {
                    var k = n / (Rate / 20f);
                    phase += 2 * Mathf.PI * pitch * (1 + k * 1.6f) / Rate;
                    s[i] += Mathf.Sin(phase) * Mathf.Sin(k * Mathf.PI) * 0.28f;
                }
            }
            return Made("squelch", s);
        }

        /** Chips of limestone skittering: a spray of short dry clicks that thins out. */
        static AudioClip Crumble()
        {
            var r = new System.Random(8);
            var s = new float[(int)(Rate * 0.7f)];
            for (int c = 0; c < 70; c++)
            {
                var when = (float)r.NextDouble();
                var start = (int)(when * when * 0.6f * Rate);
                var length = 40 + r.Next(220);
                var loud = (0.15f + 0.45f * (float)r.NextDouble()) * (1 - when * 0.7f);
                var last = 0f;
                for (int n = 0; n < length && start + n < s.Length; n++)
                {
                    var noise = (float)(r.NextDouble() * 2 - 1);
                    s[start + n] = Mathf.Clamp(s[start + n] + (noise - last) * 0.5f * loud * Mathf.Exp(-4f * n / length), -1, 1);
                    last = noise;
                }
            }
            return Made("crumble", s);
        }

        /** A sound of your own (no direction). */
        public void Play(string id, double volume = 1)
        {
            var c = Clip(id);
            if (c != null && volume > 0.01 && sfx > 0) flat.PlayOneShot(c, Mathf.Min(1, (float)volume * sfx));
        }

        /** A sound coming from a place in the level. */
        public void At(string id, Vector3 position, double volume)
        {
            var c = Clip(id);
            if (c == null || volume <= 0.01 || sfx <= 0) return;
            var s = pool[next++ % pool.Count];
            s.transform.position = position;
            s.clip = c;
            s.volume = Mathf.Min(1, (float)volume * sfx);
            Muffle(s);
            s.Play();
        }

        /** The head turns while a sound is playing, so what muffles it is looked at again every frame. */
        public void Tick()
        {
            if (!spatial) return;
            foreach (var s in pool)
                if (s.isPlaying) Muffle(s);
        }

        void Muffle(AudioSource s)
        {
            if (!spatial) return;
            var from = head.position;
            var to = s.transform.position;
            to.y = Mathf.Max(to.y, 0.15f); // a sound on the floor is not "behind" the floor
            var way = to - from;
            var far = way.magnitude;
            var cutoff = Open;
            if (far > 0.3f)
            {
                if (Vector3.Dot(head.forward, way / far) < 0) cutoff = behindHz;
                if (reach(from, way / far, far) < far - 0.3f) cutoff = wallHz;
            }
            s.GetComponent<AudioLowPassFilter>().cutoffFrequency = cutoff;
        }

        public void StopMusic() => music.Stop();
    }
}
