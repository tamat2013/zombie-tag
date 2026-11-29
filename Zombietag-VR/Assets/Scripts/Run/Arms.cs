// Posing an arm of the character by where its hand should be.
using UnityEngine;

namespace ZombieTag.Run
{
    public static class Arms
    {
        /** Two-bone reach: shoulder and elbow turn so the arm ends at `target`, the elbow bending toward `elbowWay`. */
        public static void Reach(Transform upperArm, Transform lowerArm, Transform wrist, Vector3 target, Vector3 elbowWay)
        {
            var shoulder = upperArm.position;
            float upper = (lowerArm.position - shoulder).magnitude, lower = (wrist.position - lowerArm.position).magnitude;
            var to = target - shoulder;
            var far = Mathf.Clamp(to.magnitude, Mathf.Abs(upper - lower) + 0.01f, upper + lower - 0.001f);
            var along = to.sqrMagnitude < 0.0001f ? Vector3.down : to.normalized;
            var pole = Vector3.ProjectOnPlane(elbowWay, along).normalized;
            var cos = Mathf.Clamp((upper * upper + far * far - lower * lower) / (2 * upper * far), -1, 1);
            var elbow = shoulder + (along * cos + pole * Mathf.Sqrt(1 - cos * cos)) * upper;
            upperArm.rotation = Quaternion.FromToRotation(lowerArm.position - shoulder, elbow - shoulder) * upperArm.rotation;
            lowerArm.rotation = Quaternion.FromToRotation(wrist.position - lowerArm.position, shoulder + along * far - lowerArm.position) * lowerArm.rotation;
        }
    }
}
