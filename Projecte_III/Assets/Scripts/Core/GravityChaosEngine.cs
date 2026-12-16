using System;
using UnityEngine;

namespace MotorBrawl.Core
{
    public enum GravityChaosPhase
    {
        Idle = 0,
        Pulling = 1,
        Exploded = 2
    }

    /// <summary>
    /// Pure state machine and physics math for the Gravity Chaos black-hole item:
    /// briefly pulls rival cars toward a singularity, then detonates and launches
    /// them in random directions (without affecting the activator).
    /// </summary>
    public class GravityChaosEngine
    {
        public const float DefaultPullDuration = 0.65f;
        public const float DefaultPullRadius = 5.0f;
        public const float DefaultPullSpeed = 18f;
        public const float DefaultMinLaunchSpeed = 13f;
        public const float DefaultMaxLaunchSpeed = 21f;
        public const float DefaultMinUpwardLaunch = 4f;
        public const float DefaultMaxUpwardLaunch = 7.5f;

        public GravityChaosPhase Phase { get; private set; } = GravityChaosPhase.Idle;
        public Vector3 SingularityCenter { get; private set; }
        public float PullDuration { get; private set; } = DefaultPullDuration;
        public float PullRadius { get; private set; } = DefaultPullRadius;
        public float ElapsedPullTime { get; private set; }
        public float NormalizedPullProgress => PullDuration > 0f ? Mathf.Clamp01(ElapsedPullTime / PullDuration) : 1f;

        private System.Random _rng;

        public void Begin(
            Vector3 singularityCenter,
            float pullDuration = DefaultPullDuration,
            int? seed = null,
            float pullRadius = DefaultPullRadius)
        {
            SingularityCenter = singularityCenter;
            PullDuration = (!float.IsNaN(pullDuration) && !float.IsInfinity(pullDuration) && pullDuration > 0f) ? pullDuration : DefaultPullDuration;
            PullRadius = (!float.IsNaN(pullRadius) && !float.IsInfinity(pullRadius) && pullRadius > 0f) ? pullRadius : DefaultPullRadius;
            ElapsedPullTime = 0f;
            Phase = GravityChaosPhase.Pulling;
            _rng = seed.HasValue ? new System.Random(seed.Value) : new System.Random();
        }

        /// <summary>
        /// Returns true when a car is within the black hole's short horizontal (XZ) absorption aura.
        /// </summary>
        public bool IsWithinPullRange(Vector3 carPosition)
        {
            Vector2 deltaXZ = new Vector2(SingularityCenter.x - carPosition.x, SingularityCenter.z - carPosition.z);
            return deltaXZ.sqrMagnitude <= PullRadius * PullRadius;
        }

        /// <summary>
        /// Advances the pull timer. Returns true on the exact tick the singularity transitions
        /// from Pulling to Exploded.
        /// </summary>
        public bool Step(float deltaTime)
        {
            if (Phase != GravityChaosPhase.Pulling || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime <= 0f)
                return false;

            ElapsedPullTime += deltaTime;
            if (ElapsedPullTime >= PullDuration)
            {
                ElapsedPullTime = PullDuration;
                Phase = GravityChaosPhase.Exploded;
                return true;
            }
            return false;
        }

        /// <summary>
        /// Computes target pull velocity drawing a nearby car (inside PullRadius) toward the singularity center,
        /// ramping up as the collapse nears detonation. Returns Vector3.zero for cars outside the aura range.
        /// </summary>
        public Vector3 ComputePullVelocity(Vector3 carPosition, float basePullSpeed = DefaultPullSpeed)
        {
            if (!IsWithinPullRange(carPosition))
                return Vector3.zero;

            Vector3 toCenter = SingularityCenter - carPosition;
            float dist = toCenter.magnitude;
            if (dist < 0.15f)
                return Vector3.zero;

            Vector3 inwardDir = toCenter / dist;
            // Subtle tangential swirl so converging cars collide chaotically
            Vector3 swirl = Vector3.Cross(Vector3.up, inwardDir).normalized * 0.2f;
            Vector3 combinedDir = (inwardDir + swirl).normalized;

            float ramp = Mathf.Lerp(0.75f, 1.55f, NormalizedPullProgress);
            float horizDist = new Vector2(toCenter.x, toCenter.z).magnitude;
            float normalizedEdge = PullRadius > 0.01f ? Mathf.Clamp01(1f - horizDist / PullRadius) : 1f;
            float rangeFalloff = Mathf.Lerp(0.55f, 1.25f, normalizedEdge);
            return combinedDir * (basePullSpeed * ramp * rangeFalloff);
        }

        /// <summary>
        /// Generates randomized explosion launch velocities for all cars when the black hole detonates.
        /// </summary>
        public Vector3[] ComputeRandomLaunchVelocities(
            int carCount,
            float minHorizontalSpeed = DefaultMinLaunchSpeed,
            float maxHorizontalSpeed = DefaultMaxLaunchSpeed,
            float minUpwardSpeed = DefaultMinUpwardLaunch,
            float maxUpwardSpeed = DefaultMaxUpwardLaunch)
        {
            if (carCount <= 0) return Array.Empty<Vector3>();
            if (_rng == null) _rng = new System.Random();

            Vector3[] results = new Vector3[carCount];
            // Spread base angles around the circle with random jitter so cars scatter dramatically
            float baseOffset = (float)(_rng.NextDouble() * Math.PI * 2.0);
            float sector = (float)(Math.PI * 2.0 / Math.Max(1, carCount));

            for (int i = 0; i < carCount; i++)
            {
                float jitter = (float)((_rng.NextDouble() - 0.5) * sector * 0.85);
                float angle = baseOffset + i * sector + jitter;
                float horizSpeed = Mathf.Lerp(minHorizontalSpeed, maxHorizontalSpeed, (float)_rng.NextDouble());
                float upSpeed = Mathf.Lerp(minUpwardSpeed, maxUpwardSpeed, (float)_rng.NextDouble());

                results[i] = new Vector3(
                    Mathf.Cos(angle) * horizSpeed,
                    upSpeed,
                    Mathf.Sin(angle) * horizSpeed);
            }

            return results;
        }
    }
}
