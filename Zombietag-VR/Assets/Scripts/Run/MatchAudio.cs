// The regular game's sound effects, played in 3D. How loud each one is follows the same rules as the regular game;
// the position only adds the direction it comes from.
using System.Collections.Generic;
using UnityEngine;

namespace ZombieTag.Run
{
    public sealed class MatchAudio
    {
        // Default volumes of the regular game's sound settings (the settings screen is not ported yet).
        const float Sfx = 0.8f, Music = 0.5f;

        readonly Transform root;
        readonly AudioSource flat, music;
        readonly List<AudioSource> pool = new List<AudioSource>();
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        int next;

        public MatchAudio()
        {
            root = new GameObject("Audio").transform;
            flat = Source("Flat", 0);
            music = Source("Music", 0);
            for (int i = 0; i < 12; i++) pool.Add(Source("3D", 1));
            music.clip = Clip("music-game");
            music.loop = true;
            music.volume = Music * 0.5f;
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
            if (c != null && volume > 0.01) flat.PlayOneShot(c, (float)volume * Sfx);
        }

        /** A sound coming from a place in the level. */
        public void At(string id, Vector3 position, double volume)
        {
            var c = Clip(id);
            if (c == null || volume <= 0.01) return;
            var s = pool[next++ % pool.Count];
            s.transform.position = position;
            s.clip = c;
            s.volume = (float)volume * Sfx;
            s.Play();
        }

        public void StopMusic() => music.Stop();
    }
}
