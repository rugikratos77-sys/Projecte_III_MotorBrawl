using System;
using UnityEngine;

namespace MotorBrawl.Core
{
    /// <summary>
    /// Pure, deterministic logic for the circular Derby Arena (F-009):
    /// radial car spawn ring, area-uniform pickup/obstacle placement, ring-out boundary detection,
    /// arcade knockback boost, and edge-safe Derby AI steering goals.
    /// </summary>
    public static class DerbyArenaEngine
    {
        public const float DefaultArenaRadius = 26f;
        public const float EdgeWarningInnerRadius = 22.0f;
        public const float SafeInteriorSpawnRadius = 17.5f;
        public const float CarSpawnRingRadius = 12.5f;
        public const float FallDeathHeightY = -6.5f;

        public const int MaxActiveBoxes = 4;
        public const float BoxSpawnInterval = 4.0f;
        public const int MaxActiveObstacles = 5;
        public const float ObstacleSpawnInterval = 5.2f;

        public static Vector3[] ComputeCarSpawnPositions(int count, Vector3 center, float spawnRadius = CarSpawnRingRadius, float spawnY = 1.25f)
        {
            int n = Mathf.Clamp(count, 1, 8);
            var positions = new Vector3[n];
            float startAngleDeg = 45f;
            float stepDeg = 360f / n;

            for (int i = 0; i < n; i++)
            {
                float rad = (startAngleDeg + i * stepDeg) * Mathf.Deg2Rad;
                positions[i] = new Vector3(
                    center.x + Mathf.Cos(rad) * spawnRadius,
                    center.y + spawnY,
                    center.z + Mathf.Sin(rad) * spawnRadius);
            }
            return positions;
        }

        public static Quaternion ComputeInwardFacingRotation(Vector3 spawnPos, Vector3 center)
        {
            Vector3 toCenter = center - spawnPos;
            toCenter.y = 0f;
            if (toCenter.sqrMagnitude < 0.0001f)
                return Quaternion.identity;
            return Quaternion.LookRotation(toCenter.normalized, Vector3.up);
        }

        /// <summary>
        /// Samples an area-uniform point in the annulus [minRadius, maxRadius] around center.
        /// </summary>
        public static Vector3 SampleUniformDiskPoint(Vector3 center, float minRadius, float maxRadius, float y, System.Random rng)
        {
            float rMin = Mathf.Max(0f, minRadius);
            float rMax = Mathf.Max(rMin + 0.1f, maxRadius);
            double u = rng != null ? rng.NextDouble() : UnityEngine.Random.value;
            double v = rng != null ? rng.NextDouble() : UnityEngine.Random.value;

            float r = Mathf.Sqrt(Mathf.Lerp(rMin * rMin, rMax * rMax, (float)u));
            float theta = (float)(v * Math.PI * 2.0);
            return new Vector3(
                center.x + Mathf.Cos(theta) * r,
                center.y + y,
                center.z + Mathf.Sin(theta) * r);
        }

        public static bool IsOutsideArena(Vector3 position, Vector3 center, float radius = DefaultArenaRadius)
        {
            float dx = position.x - center.x;
            float dz = position.z - center.z;
            return (dx * dx + dz * dz) > radius * radius;
        }

        public static float DistanceFromCenterXZ(Vector3 position, Vector3 center)
        {
            float dx = position.x - center.x;
            float dz = position.z - center.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>
        /// Computes an extra horizontal ring-out shove impulse when two cars collide in Derby Arena.
        /// Scales cleanly with closing impact speed so ramming opponents off the edge feels punchy.
        /// </summary>
        public static Vector3 ComputeRingOutImpulse(Vector3 attackerPos, Vector3 victimPos, Vector3 relativeVelocity, float baseImpulse = 5.5f, float maxImpulse = 13.5f)
        {
            Vector3 dir = victimPos - attackerPos;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f)
                return Vector3.zero;
            dir.Normalize();

            float impactSpeed = new Vector2(relativeVelocity.x, relativeVelocity.z).magnitude;
            if (impactSpeed < 1.8f)
                return Vector3.zero;

            float mag = Mathf.Clamp(baseImpulse + impactSpeed * 0.42f, baseImpulse, maxImpulse);
            return new Vector3(dir.x * mag, 0.9f, dir.z * mag);
        }

        /// <summary>
        /// Computes an edge-safe target world point for CPU bots inside the circular Derby Arena:
        /// prioritizes recovering inward when close to the cliff rim, otherwise hunts boxes/rivals/objectives.
        /// </summary>
        public static Vector3 ComputeDerbyAiGoal(
            Vector3 carPos,
            Vector3 arenaCenter,
            float arenaRadius,
            Vector3? primaryObjective,
            Vector3? nearestRival,
            Vector3? nearestBox,
            bool evadeRival)
        {
            float distFromCenter = DistanceFromCenterXZ(carPos, arenaCenter);
            float safeMargin = arenaRadius * 0.74f;

            // Priority 1: Stay safely inside the circular deck! Never drive off the cliff.
            if (distFromCenter > safeMargin)
            {
                Vector3 inward = arenaCenter - carPos;
                inward.y = 0f;
                if (inward.sqrMagnitude > 0.001f)
                    return arenaCenter + inward.normalized * 2.5f;
                return arenaCenter;
            }

            // Priority 2: Explicit mode objective (loose Crown, bomb target, etc.) if safely inside arena
            if (primaryObjective.HasValue)
            {
                Vector3 obj = ClampInsideRadius(primaryObjective.Value, arenaCenter, arenaRadius * 0.78f);
                return obj;
            }

            // Priority 3: Evade threat (e.g. Hot Potato bomb holder or Crown Rush defender) along a safe circular arc
            if (evadeRival && nearestRival.HasValue)
            {
                Vector3 away = carPos - nearestRival.Value;
                away.y = 0f;
                if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
                away.Normalize();
                Vector3 candidate = carPos + away * 10f;
                return ClampInsideRadius(candidate, arenaCenter, arenaRadius * 0.68f);
            }

            // Priority 4: Grab a nearby pickup box if within comfortable reach
            if (nearestBox.HasValue && Vector3.Distance(carPos, nearestBox.Value) < 13f)
            {
                return ClampInsideRadius(nearestBox.Value, arenaCenter, arenaRadius * 0.78f);
            }

            // Priority 5: Aggressively ram the nearest rival (aim slightly through them to knock them off!)
            if (nearestRival.HasValue)
            {
                return ClampInsideRadius(nearestRival.Value, arenaCenter, arenaRadius * 0.80f);
            }

            return arenaCenter;
        }

        public static Vector3 ClampInsideRadius(Vector3 point, Vector3 center, float maxRadius)
        {
            Vector3 offset = point - center;
            offset.y = 0f;
            float mag = offset.magnitude;
            if (mag <= maxRadius || mag < 0.0001f)
                return new Vector3(point.x, center.y, point.z);
            offset = offset * (maxRadius / mag);
            return new Vector3(center.x + offset.x, center.y, center.z + offset.z);
        }
    }
}
