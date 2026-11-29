// The look of the fitted flashlight lens in a match.
using Newtonsoft.Json.Linq;
using UnityEngine;
using ZombieTag.Logic;

namespace ZombieTag.Run
{
    public sealed class Lens
    {
        Color color;
        float angle, inner, range;
        string effect;
        public float Intensity { get; private set; }

        public static Lens Fitted(JObject data, JObject profile)
        {
            var l = Lenses.Fitted(data, profile);
            ColorUtility.TryParseHtmlString((string)l["color"], out var color);
            return new Lens
            {
                color = color,
                angle = (float)l["angle"],
                inner = (float)l["inner"],
                range = (float)l["range"],
                Intensity = (float)l["intensity"],
                effect = (string)l["effect"],
            };
        }

        /** Sets up the light for this frame; `dim` lowers it (1 = full). */
        public void Shine(Light light, float dim, float time)
        {
            light.spotAngle = angle;
            light.innerSpotAngle = inner;
            light.range = range;
            light.color = effect == "cycle" ? Color.HSVToRGB(time * 0.12f % 1f, 0.65f, 1f) : color;
            // An old bulb wavers all the time and now and then nearly goes out.
            var flicker = 1f;
            if (effect == "flicker")
            {
                flicker = 0.75f + 0.35f * Mathf.PerlinNoise(time * 7f, 0.5f);
                if (Mathf.PerlinNoise(time * 2.3f, 3.1f) > 0.76f) flicker *= 0.35f;
            }
            light.intensity = Intensity * dim * flicker;
        }
    }
}
