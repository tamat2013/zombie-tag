// The saved choices of this headset: sound, VR settings and language. Read once, written on every change.
using System;
using UnityEngine;
using ZombieTag.Core;
using ZombieTag.Logic;

namespace ZombieTag.Services
{
    public static class Settings
    {
        const string SoundKey = "zt.soundSettings", VrKey = "zt.vrSettings", LanguageKey = "zt.language";

        static GameData data;
        static AudioPrefs sound;
        static VrPrefs vr;
        static Translator translator;

        /** Raised after any setting or the language changes. */
        public static event Action Changed;

        public static GameData Data => data ??= SharedDataBundle.Load();

        public static AudioPrefs Sound => sound ??= AudioPrefs.Load(Data.Settings, PlayerPrefs.GetString(SoundKey, ""));

        public static VrPrefs Vr => vr ??= VrPrefs.Load(Data.Vr, PlayerPrefs.GetString(VrKey, ""));

        public static string Language
        {
            get
            {
                var saved = PlayerPrefs.GetString(LanguageKey, "");
                return Data.Strings.ContainsKey(saved) ? saved : Translator.DefaultLanguage;
            }
            set
            {
                PlayerPrefs.SetString(LanguageKey, value);
                Store();
            }
        }

        public static string Translate(string text) => (translator ??= new Translator(Data.Strings)).Translate(text, Language);

        public static void SaveSound()
        {
            PlayerPrefs.SetString(SoundKey, Sound.Save());
            Store();
        }

        public static void SaveVr()
        {
            PlayerPrefs.SetString(VrKey, Vr.Save());
            Store();
        }

        static void Store()
        {
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        /** Forgets what was read, so the next use reads the saved values again (tests, screenshot tour). */
        public static void Reload()
        {
            sound = null;
            vr = null;
            translator = null;
        }
    }
}
