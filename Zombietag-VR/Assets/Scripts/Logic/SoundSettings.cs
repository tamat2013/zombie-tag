// Port of the distance helpers of src/logic/soundSettings.ts.
using System;

namespace ZombieTag.Logic
{
    public static class SoundSettings
    {
        /** How loud a sound heard from `distance` px away should be: full up close, silent at `range`. */
        public static double DistanceVolume(double distance, double range)
        {
            if (distance >= range) return 0;
            var k = 1 - Math.Max(0, distance) / range;
            return k * k;
        }

        /** Milliseconds between heartbeats: faster the closer a zombie is. */
        public static double HeartbeatInterval(double distance, double range)
        {
            var k = Math.Min(1, Math.Max(0, distance / range));
            return Math.Floor(380 + k * 720 + 0.5);
        }
    }
}
