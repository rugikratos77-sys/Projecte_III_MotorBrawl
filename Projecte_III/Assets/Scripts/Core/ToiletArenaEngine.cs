using System;
using UnityEngine;

namespace MotorBrawl.Core
{
    /// <summary>
    /// F-073: Pure, deterministic core geometry, whirlpool flush physics, spawn safety & smart AI logic
    /// for the Toilet Arena ("Arena Vàter") Derby map.
    /// - Playable circular bathroom-tile Derby deck (r = 34m) with a giant recessed open porcelain
    ///   toilet bowl integrated into the northern section (center z = +15.5m, hole r = 9.8m).
    /// - Falling into the bowl activates the flush lever, splashes water, swirls & tumbles the car
    ///   down the draining whirlpool vortex, and eliminates/kills it at the bottom of the drain.
    /// </summary>
    public static class ToiletArenaEngine
    {
        public const float ArenaRadius = 34.0f;
        public static readonly Vector3 ToiletCenterLocal = new Vector3(0f, 0f, 15.5f);
        public const float BowlHoleRadius = 9.8f;
        public const float BowlRimRadius = 11.4f;
        public const float ToiletExclusionRadius = 12.8f;

        // Tank backing sits neatly at the back of the toilet bowl so players smash rivals INTO the water
        public const float TankHalfWidth = 10.5f;
        public const float TankMinZ = 24.4f;

        // Flush trigger & vortex constants
        public const float ToiletTriggerY = -0.55f;
        public const float WaterSurfaceY = -1.35f;
        public const float DrainBottomY = -7.25f;
        public const float DrainRadius = 0.42f;
        public const float FlushDuration = 1.65f;
        public const float FlushLeverPulledAngleDeg = -52f;

        public static Vector3 GetToiletCenterWorld(Vector3 arenaCenter)
        {
            return arenaCenter + ToiletCenterLocal;
        }

        public static float DistanceToToiletXZ(Vector3 worldPos, Vector3 arenaCenter)
        {
            Vector3 tc = GetToiletCenterWorld(arenaCenter);
            float dx = worldPos.x - tc.x;
            float dz = worldPos.z - tc.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        public static bool IsInsideToiletBowlHole(Vector3 worldPos, Vector3 arenaCenter)
        {
            return DistanceToToiletXZ(worldPos, arenaCenter) <= (BowlHoleRadius - 0.35f);
        }

        public static bool ShouldTriggerToiletFlush(Vector3 worldPos, Vector3 arenaCenter)
        {
            return IsInsideToiletBowlHole(worldPos, arenaCenter)
                && worldPos.y <= arenaCenter.y + ToiletTriggerY;
        }

        public static bool IsInsideTankFootprint(Vector3 worldPos, Vector3 arenaCenter, float extraMargin = 0.5f)
        {
            float dx = Mathf.Abs(worldPos.x - arenaCenter.x);
            float dz = worldPos.z - arenaCenter.z;
            return dx <= (TankHalfWidth + extraMargin) && dz >= (TankMinZ - extraMargin);
        }

        /// <summary>
        /// Returns true iff worldPos lies on dry, open, drivable bathroom deck safely away from
        /// the outer cliff edge, the open toilet bowl hole, and the porcelain cistern tank.
        /// </summary>
        public static bool IsSpotSafeOnToiletDeck(Vector3 worldPos, Vector3 arenaCenter, float margin = 1.6f)
        {
            float distArena = DerbyArenaEngine.DistanceFromCenterXZ(worldPos, arenaCenter);
            if (distArena > ArenaRadius - margin) return false;

            float distToilet = DistanceToToiletXZ(worldPos, arenaCenter);
            if (distToilet < BowlRimRadius + margin) return false;

            if (IsInsideTankFootprint(worldPos, arenaCenter, margin)) return false;

            return true;
        }

        /// <summary>
        /// Returns 4+ symmetric dry bathroom-tile spawn positions flanking & facing the open arena
        /// in front of the giant toilet bowl.
        /// </summary>
        public static Vector3[] ComputeToiletCarSpawnPositions(int count, Vector3 arenaCenter, float spawnY = 1.35f)
        {
            int n = Mathf.Clamp(count, 1, 8);
            var positions = new Vector3[n];
            Vector3[] presets =
            {
                new Vector3(-17.5f, spawnY, -15.5f), // P1 SW bathroom tiles
                new Vector3( 17.5f, spawnY, -15.5f), // P2 SE bathroom tiles
                new Vector3(-21.5f, spawnY,   4.2f), // P3 West flank beside the toilet
                new Vector3( 21.5f, spawnY,   4.2f), // P4 East flank beside the toilet
                new Vector3(  0.0f, spawnY, -22.0f), // Extra South
                new Vector3(-24.0f, spawnY,  -5.5f),
                new Vector3( 24.0f, spawnY,  -5.5f),
                new Vector3(  0.0f, spawnY,  -6.5f)
            };

            for (int i = 0; i < n; i++)
                positions[i] = arenaCenter + presets[i % presets.Length];

            return positions;
        }

        public static Vector3 GetToiletArenaFocalPoint(Vector3 arenaCenter)
        {
            // Center of the main dry brawling area directly south of the toilet rim
            return arenaCenter + new Vector3(0f, 0f, -2.5f);
        }

        /// <summary>
        /// Samples a guaranteed dry, safe position on the Bathroom Derby deck for boxes, obstacles, or respawns.
        /// </summary>
        public static Vector3 SampleSafeToiletDeckPoint(Vector3 arenaCenter, float y, System.Random rng, float margin = 2.0f)
        {
            for (int attempt = 0; attempt < 32; attempt++)
            {
                Vector3 candidate = DerbyArenaEngine.SampleUniformDiskPoint(arenaCenter, 1.5f, ArenaRadius - margin, y, rng);
                if (IsSpotSafeOnToiletDeck(candidate, arenaCenter, margin))
                    return candidate;
            }
            return arenaCenter + new Vector3(0f, y, -7.5f);
        }

        /// <summary>
        /// Evaluates the hilarious accelerating whirlpool spiral & wild car tumbling pose
        /// as a trapped vehicle swirls down the flushed toilet drain (normalizedT in [0, 1]).
        /// </summary>
        public static void EvaluateFlushVortexPose(
            Vector3 arenaCenter,
            float startAngleRad,
            float startRadius,
            float normalizedT,
            out Vector3 worldPos,
            out Quaternion worldRot)
        {
            float t = Mathf.Clamp01(normalizedT);
            Vector3 tc = GetToiletCenterWorld(arenaCenter);

            float r0 = Mathf.Clamp(startRadius, 3.2f, BowlHoleRadius - 1.2f);
            float shrinkT = Mathf.SmoothStep(0f, 1f, t);
            float radius = Mathf.Lerp(r0, DrainRadius, shrinkT);

            // Accelerating whirlpool spin (conservation of angular momentum as radius collapses!)
            float totalSpinRad = (t * 2.15f + t * t * 3.05f) * Mathf.PI * 2f;
            float angle = startAngleRad - totalSpinRad; // clockwise swirl down the drain

            // Brief splash bob on water impact, then accelerating plunge down the funnel throat
            float splashBob = Mathf.Sin(Mathf.Clamp01(t / 0.22f) * Mathf.PI) * 0.45f;
            float sinkT = t * t * (0.35f + 0.65f * t);
            float y = Mathf.Lerp(WaterSurfaceY, DrainBottomY, sinkT) + splashBob;

            worldPos = new Vector3(
                tc.x + Mathf.Cos(angle) * radius,
                arenaCenter.y + y,
                tc.z + Mathf.Sin(angle) * radius);

            // Tangential heading along the spiral + wild rolling/pitching tumble ("el cotxe rodolarà per la cadena")
            Vector3 tangent = new Vector3(Mathf.Sin(angle), -0.35f - t * 0.45f, -Mathf.Cos(angle)).normalized;
            Quaternion swirlLook = Quaternion.LookRotation(tangent, Vector3.up);
            float rollDeg = t * 1180f;
            float pitchDeg = Mathf.Lerp(18f, 72f, t) + Mathf.Sin(t * 22f) * 28f;
            worldRot = swirlLook * Quaternion.Euler(pitchDeg, 0f, rollDeg);
        }

        /// <summary>
        /// Computes the chrome flush lever angle (degrees around local X/Z pivot) given flush progress.
        /// Snaps sharply down on activation, holds briefly, then springs back up.
        /// </summary>
        public static float ComputeFlushLeverAngle(float flushElapsedSec, float totalDurationSec = FlushDuration)
        {
            if (flushElapsedSec < 0f || flushElapsedSec > totalDurationSec) return 0f;
            if (flushElapsedSec < 0.14f)
            {
                float k = flushElapsedSec / 0.14f;
                return Mathf.Lerp(0f, FlushLeverPulledAngleDeg, k * k);
            }
            if (flushElapsedSec < totalDurationSec * 0.72f)
            {
                return FlushLeverPulledAngleDeg + Mathf.Sin(flushElapsedSec * 24f) * 2.5f;
            }
            float releaseT = Mathf.Clamp01((flushElapsedSec - totalDurationSec * 0.72f) / (totalDurationSec * 0.28f));
            return Mathf.Lerp(FlushLeverPulledAngleDeg, 0f, Mathf.SmoothStep(0f, 1f, releaseT));
        }

        /// <summary>
        /// Toilet-aware Derby AI navigation: avoids driving straight into the open toilet bowl
        /// and avoids the outer cliff edge, while opportunistically lining up rivals near the
        /// toilet rim to smash them straight into the water!
        /// </summary>
        public static Vector3 ComputeToiletAiGoal(
            Vector3 carPos,
            Vector3 arenaCenter,
            Vector3? primaryObjective,
            Vector3? nearestRival,
            Vector3? nearestBox,
            bool evadeRival)
        {
            Vector3 tc = GetToiletCenterWorld(arenaCenter);
            Vector3 focal = GetToiletArenaFocalPoint(arenaCenter);

            // Priority 1: If dangerously close to the toilet hole rim, steer cleanly away onto dry tiles!
            float distToilet = DistanceToToiletXZ(carPos, arenaCenter);
            if (distToilet < BowlRimRadius + 3.2f)
            {
                Vector3 awayFromToilet = carPos - tc;
                awayFromToilet.y = 0f;
                if (awayFromToilet.sqrMagnitude < 0.01f) awayFromToilet = Vector3.back;
                awayFromToilet.Normalize();
                Vector3 escape = tc + awayFromToilet * (BowlRimRadius + 7.0f);
                return ClampGoalToSafeToiletDeck(escape, arenaCenter, focal);
            }

            // Priority 2: Stay away from outer cliff rim
            float distOuter = DerbyArenaEngine.DistanceFromCenterXZ(carPos, arenaCenter);
            if (distOuter > ArenaRadius * 0.76f)
            {
                return focal;
            }

            // Priority 3: Standard Derby AI goal, safely routed around the toilet cutout
            Vector3 rawGoal = DerbyArenaEngine.ComputeDerbyAiGoal(
                carPos, arenaCenter, ArenaRadius, primaryObjective, nearestRival, nearestBox, evadeRival);

            // Opportunistic flush shove: if a rival is near the toilet rim and we are on the dry side, drive right through them into the bowl!
            if (!evadeRival && nearestRival.HasValue)
            {
                float rivalToToilet = DistanceToToiletXZ(nearestRival.Value, arenaCenter);
                if (rivalToToilet < BowlRimRadius + 5.5f && distToilet > rivalToToilet + 2.5f)
                {
                    Vector3 toRival = nearestRival.Value - carPos;
                    toRival.y = 0f;
                    if (toRival.magnitude < 16f)
                        return nearestRival.Value;
                }
            }

            return RouteAroundToiletIfNeeded(carPos, ClampGoalToSafeToiletDeck(rawGoal, arenaCenter, focal), arenaCenter);
        }

        private static Vector3 ClampGoalToSafeToiletDeck(Vector3 candidate, Vector3 arenaCenter, Vector3 fallback)
        {
            Vector3 clamped = DerbyArenaEngine.ClampInsideRadius(candidate, arenaCenter, ArenaRadius * 0.78f);
            Vector3 tc = GetToiletCenterWorld(arenaCenter);
            Vector3 fromToilet = clamped - tc;
            fromToilet.y = 0f;
            float d = fromToilet.magnitude;
            if (d < BowlRimRadius + 3.0f)
            {
                Vector3 dir = d > 0.01f ? (fromToilet / d) : Vector3.back;
                clamped = tc + dir * (BowlRimRadius + 3.6f);
                clamped = DerbyArenaEngine.ClampInsideRadius(clamped, arenaCenter, ArenaRadius * 0.78f);
            }
            if (IsInsideTankFootprint(clamped, arenaCenter, 1.5f))
                return fallback;
            return clamped;
        }

        private static Vector3 RouteAroundToiletIfNeeded(Vector3 fromPos, Vector3 goalPos, Vector3 arenaCenter)
        {
            Vector3 tc = GetToiletCenterWorld(arenaCenter);
            Vector2 a = new Vector2(fromPos.x, fromPos.z);
            Vector2 b = new Vector2(goalPos.x, goalPos.z);
            Vector2 c = new Vector2(tc.x, tc.z);
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 0.01f) return goalPos;

            float proj = Mathf.Clamp01(Vector2.Dot(c - a, ab) / lenSq);
            Vector2 closest = a + ab * proj;
            float distToCenter = Vector2.Distance(closest, c);
            if (distToCenter >= BowlRimRadius + 2.0f)
                return goalPos;

            // Steer cleanly around the left or right flank of the toilet bowl
            Vector2 side = new Vector2(-ab.y, ab.x).normalized;
            Vector2 pLeft = c + side * (BowlRimRadius + 4.5f);
            Vector2 pRight = c - side * (BowlRimRadius + 4.5f);
            Vector2 chosen = Vector2.Distance(a, pLeft) <= Vector2.Distance(a, pRight) ? pLeft : pRight;
            Vector3 waypoint = new Vector3(chosen.x, arenaCenter.y, chosen.y);
            return DerbyArenaEngine.ClampInsideRadius(waypoint, arenaCenter, ArenaRadius * 0.78f);
        }
    }
}
