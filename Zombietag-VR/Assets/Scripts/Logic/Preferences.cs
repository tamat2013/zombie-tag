// What the player chose in Settings: sound (port of normalizeSoundSettings in src/logic/soundSettings.ts) and the
// VR-only settings (vr.json). Missing or broken saved values fall back to the defaults.
using System;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace ZombieTag.Logic
{
    public sealed class AudioPrefs
    {
        public double Music;
        public double Sfx;
        public bool Footsteps;
        public bool Vibration;
        public bool Muted;

        /** `settings` is settings.json, `saved` the stored text (or null). */
        public static AudioPrefs Load(JObject settings, string saved)
        {
            var raw = Prefs.Parse(saved);
            var d = settings["defaultSound"];
            var steps = (int)settings["volumeSteps"];
            double Volume(string key)
            {
                var v = raw[key];
                if (v == null || (v.Type != JTokenType.Float && v.Type != JTokenType.Integer)) return (double)d[key];
                var n = (double)v;
                if (double.IsNaN(n) || double.IsInfinity(n)) return (double)d[key];
                return Math.Floor(Math.Min(1, Math.Max(0, n)) * steps + 0.5) / steps;
            }
            return new AudioPrefs
            {
                Music = Volume("music"),
                Sfx = Volume("sfx"),
                Footsteps = Prefs.Flag(raw, d, "footsteps"),
                Vibration = Prefs.Flag(raw, d, "vibration"),
                Muted = Prefs.Flag(raw, d, "muted"),
            };
        }

        public string Save() => new JObject
        {
            ["music"] = Music, ["sfx"] = Sfx, ["footsteps"] = Footsteps, ["vibration"] = Vibration, ["muted"] = Muted,
        }.ToString(Newtonsoft.Json.Formatting.None);
    }

    public sealed class VrPrefs
    {
        public bool SpatialAudio;
        public bool SmoothTurn;
        public int SnapAngle;
        public int TurnSpeed;
        public bool WalkByHand;
        public bool Vignette;
        public bool Seated;
        public bool RealJump;
        public bool LeftFlashlight;

        /** `vr` is vr.json, `saved` the stored text (or null). */
        public static VrPrefs Load(JObject vr, string saved)
        {
            var raw = Prefs.Parse(saved);
            var d = vr["defaults"];
            string Choice(string key, params string[] allowed)
            {
                var v = raw[key]?.Type == JTokenType.String ? (string)raw[key] : null;
                return allowed.Contains(v) ? v : (string)d[key];
            }
            int Number(string key, int[] allowed)
            {
                var v = raw[key]?.Type == JTokenType.Integer ? (int)raw[key] : int.MinValue;
                return allowed.Contains(v) ? v : (int)d[key];
            }
            return new VrPrefs
            {
                SpatialAudio = Prefs.Flag(raw, d, "spatialAudio"),
                SmoothTurn = Choice("turn", "snap", "smooth") == "smooth",
                SnapAngle = Number("snapAngle", vr["snapAngles"].Select(a => (int)a).ToArray()),
                TurnSpeed = Number("turnSpeed", vr["turnSpeeds"].Select(s => (int)s["value"]).ToArray()),
                WalkByHand = Choice("moveBy", "head", "hand") == "hand",
                Vignette = Prefs.Flag(raw, d, "vignette"),
                Seated = Prefs.Flag(raw, d, "seated"),
                RealJump = Prefs.Flag(raw, d, "realJump"),
                LeftFlashlight = Choice("flashlightHand", "left", "right") == "left",
            };
        }

        public string Save() => new JObject
        {
            ["spatialAudio"] = SpatialAudio, ["turn"] = SmoothTurn ? "smooth" : "snap", ["snapAngle"] = SnapAngle,
            ["turnSpeed"] = TurnSpeed, ["moveBy"] = WalkByHand ? "hand" : "head", ["vignette"] = Vignette,
            ["seated"] = Seated, ["realJump"] = RealJump, ["flashlightHand"] = LeftFlashlight ? "left" : "right",
        }.ToString(Newtonsoft.Json.Formatting.None);
    }

    static class Prefs
    {
        public static JObject Parse(string saved)
        {
            if (string.IsNullOrEmpty(saved)) return new JObject();
            try { return JObject.Parse(saved); }
            catch (Newtonsoft.Json.JsonException) { return new JObject(); }
        }

        public static bool Flag(JObject raw, JToken defaults, string key) =>
            raw[key]?.Type == JTokenType.Boolean ? (bool)raw[key] : (bool)defaults[key];
    }
}
