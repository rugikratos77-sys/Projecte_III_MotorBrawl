using UnityEngine;

namespace MotorBrawl.Core
{
    /// <summary>
    /// Pure distance-falloff force calculator for the Shockwave item.
    /// Closer rivals receive a strictly stronger radial push away from the caster.
    /// </summary>
    public static class ShockwaveCalculator
    {
        public const float DefaultRadius = 7.5f;
        public const float DefaultMaxPushSpeed = 22f;
        public const float DefaultMinPushSpeed = 5f;
        public const float DefaultUpwardBoost = 4.5f;

        /// <summary>
        /// Computes normalized falloff in [0, 1]: 1 at distance 0, 0 at distance >= radius.
        /// Strictly monotonically decreasing within (0, radius).
        /// </summary>
        public static float ComputeFalloff(float distance, float radius)
        {
            if (radius <= 0f || distance >= radius) return 0f;
            float clampedDist = Mathf.Max(0f, distance);
            float t = clampedDist / radius;
            // Smooth nonlinear falloff: strong close-range punch, gentle outer edge
            return Mathf.Pow(1f - t, 1.35f);
        }

        /// <summary>
        /// Computes the world-space launch velocity applied to a rival at targetPos from a blast at origin.
        /// Returns Vector3.zero if outside radius.
        /// </summary>
        public static Vector3 ComputePushVelocity(
            Vector3 origin,
            Vector3 targetPos,
            float radius = DefaultRadius,
            float maxPushSpeed = DefaultMaxPushSpeed,
            float minPushSpeed = DefaultMinPushSpeed,
            float upwardBoost = DefaultUpwardBoost)
        {
            Vector3 delta = targetPos - origin;
            Vector3 flatDelta = new Vector3(delta.x, 0f, delta.z);
            float dist = flatDelta.magnitude;

            if (radius <= 0f || dist >= radius)
                return Vector3.zero;

            float falloff = ComputeFalloff(dist, radius);
            Vector3 dir = dist > 0.001f ? (flatDelta / dist) : Vector3.forward;
            float horizontalSpeed = Mathf.Lerp(minPushSpeed, maxPushSpeed, falloff);
            float verticalSpeed = upwardBoost * falloff;

            return dir * horizontalSpeed + Vector3.up * verticalSpeed;
        }
    }
}
