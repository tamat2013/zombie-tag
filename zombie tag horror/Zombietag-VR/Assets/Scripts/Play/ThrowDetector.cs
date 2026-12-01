// Reads a throwing motion from the positions of a hand holding the stone. VR only.
// Positions are relative to the play space, so walking with the stick is not a throw.
using System.Collections.Generic;
using UnityEngine;

namespace ZombieTag.Play
{
    public sealed class ThrowDetector
    {
        const float Memory = 0.2f, MinStep = 0.04f, MaxStep = 0.12f, MinSpeed = 1.2f, MinForward = 0.5f;
        readonly List<(float Time, Vector3 At)> samples = new List<(float, Vector3)>();

        public void Add(float time, Vector3 at)
        {
            samples.Add((time, at));
            samples.RemoveAll(s => s.Time < time - Memory);
        }

        /** True when the hand was swinging fast enough just before the stone was let go; `direction` is flat. */
        public bool TryRelease(out Vector3 direction)
        {
            var fastest = Vector3.zero;
            for (int i = 0; i < samples.Count; i++)
                for (int j = i + 1; j < samples.Count; j++)
                {
                    var dt = samples[j].Time - samples[i].Time;
                    if (dt < MinStep || dt > MaxStep) continue;
                    var v = (samples[j].At - samples[i].At) / dt;
                    if (v.sqrMagnitude > fastest.sqrMagnitude) fastest = v;
                }
            var flat = new Vector3(fastest.x, 0, fastest.z);
            direction = flat.normalized;
            return fastest.magnitude >= MinSpeed && flat.magnitude >= MinForward;
        }
    }
}
