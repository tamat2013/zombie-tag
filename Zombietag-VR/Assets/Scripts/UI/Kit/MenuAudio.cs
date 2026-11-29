// Menu music and button sounds, by the same rules as src/services/sound.ts: the saved volumes, mute all, and the
// same sound not starting twice within 45 ms.
using System.Collections.Generic;
using UnityEngine;
using ZombieTag.Services;

namespace ZombieTag.UI
{
    public sealed class MenuAudio
    {
        readonly AudioSource effects, music;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>();

        public MenuAudio(Transform parent)
        {
            effects = Source(parent);
            music = Source(parent);
            music.clip = Clip("vr-music-menu");
            music.loop = true;
            Update();
            music.Play();
        }

        static AudioSource Source(Transform parent)
        {
            var source = new GameObject("Menu Audio").AddComponent<AudioSource>();
            source.transform.SetParent(parent, false);
            source.playOnAwake = false;
            source.spatialBlend = 0;
            return source;
        }

        AudioClip Clip(string id)
        {
            if (!clips.TryGetValue(id, out var clip)) clips[id] = clip = Resources.Load<AudioClip>("Sounds/" + id);
            return clip;
        }

        /** Follows the volume settings while they are being changed. */
        public void Update()
        {
            var sound = Settings.Sound;
            music.volume = sound.Muted ? 0 : (float)(sound.Music * (double)Settings.Data.Ui["musicGains"]["menu"]);
        }

        public void Play(string id, double volume = 1)
        {
            var sound = Settings.Sound;
            var loud = Mathf.Min(1, (float)(sound.Sfx * volume));
            if (sound.Muted || loud <= 0.01f) return;
            if (lastPlayed.TryGetValue(id, out var at) && Time.unscaledTime - at < 0.045f) return;
            var clip = Clip(id);
            if (clip == null) return;
            lastPlayed[id] = Time.unscaledTime;
            effects.PlayOneShot(clip, loud);
        }
    }
}
