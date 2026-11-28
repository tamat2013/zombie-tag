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
        readonly List<(string Id, float Volume, float At)> later = new List<(string, float, float)>();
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
            if (!clips.TryGetValue(id, out var c)) clips[id] = c = Resources.Load<AudioClip>("Sounds/" + id);
            return c;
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

        public void PlayLater(string id, double volume, float seconds) => later.Add((id, (float)volume, Time.time + seconds));

        public void Update()
        {
            for (int i = later.Count - 1; i >= 0; i--)
                if (Time.time >= later[i].At)
                {
                    Play(later[i].Id, later[i].Volume);
                    later.RemoveAt(i);
                }
        }

        public void StopMusic() => music.Stop();
    }
}
