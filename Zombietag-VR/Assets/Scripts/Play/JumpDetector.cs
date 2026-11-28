// Notices a real jump from the height of the head. VR only.
// Heights are relative to the play space, so the stick and turning do not count.
using System.Collections.Generic;
using UnityEngine;

namespace ZombieTag.Play
{
    public sealed class JumpDetector
    {
        const float Rise = 0.08f, Speed = 0.6f, Window = 0.15f, Landed = 0.03f, Crouch = 0.15f, SatDown = 15f;
        readonly List<(float Time, float Height)> samples = new List<(float, float)>();
        float standing, low;
        bool started, armed = true;

        /** Feed the head height every frame; true on the frame a jump takes off. */
        public bool Add(float time, float height)
        {
            if (!started)
            {
                started = true;
                standing = height;
            }
            float dt = samples.Count > 0 ? time - samples[samples.Count - 1].Time : 0;
            samples.Add((time, height));
            while (samples[0].Time < time - Window) samples.RemoveAt(0);
            var span = time - samples[0].Time;
            var speed = span > 0.03f ? (height - samples[0].Height) / span : 0;
            var still = Mathf.Abs(speed) < 0.2f;

            // The standing height follows slow changes only: a crouch keeps it, staying down for long moves it.
            low = still && height < standing - Crouch ? low + dt : 0;
            if (still && height > standing) standing = Mathf.Lerp(standing, height, 1 - Mathf.Exp(-dt * 3));
            else if (still && (height > standing - Crouch || low > SatDown))
                standing = Mathf.Lerp(standing, height, 1 - Mathf.Exp(-dt * 0.3f));

            if (height < standing + Landed) armed = true;
            if (!armed || height < standing + Rise || speed < Speed) return false;
            armed = false;
            return true;
        }
    }
}
