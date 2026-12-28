using System;
using UnityEngine;

namespace MotorBrawl.Core
{
    public struct ScrapAllyGoalInput
    {
        public int SlotIndex;
        public Vector3 CarPos;
        public Vector3 CarVel;
        public Vector3 ArenaCenter;
        public float ArenaRadius;
        public bool HasItem;
        public Vector3? AssignedDownedAllyPos;
        public Vector3? ReactorThreatEnemyPos;
        public Vector3? ObjectiveTargetPos;
        public Vector3? NearestEnemyPos;
        public Vector3 NearestEnemyVel;
        public Vector3? NearestScrapPos;
        public Vector3? NearestBoxPos;
    }

    /// <summary>
    /// F-187: Co-op AI teammate goal planner for FERRALLA / SCRAP.
    /// Priority order: (1) rescue downed ally, (2) intercept Reactor threat / Kamikaze,
    /// (3) intercept nearest enemy, (4) grab nearby scrap or item box — never targets allies
    /// and never drives into the central Reactor or off the cliff rim!
    /// </summary>
    public static class ScrapAllyPlanner
    {
        public static Vector3 ComputeGoal(ScrapAllyGoalInput input)
        {
            Vector3 center = input.ArenaCenter;
            float radius = Mathf.Max(20f, input.ArenaRadius);

            // Safety 1: Recover inward from cliff rim first!
            float distOuter = DerbyArenaEngine.DistanceFromCenterXZ(input.CarPos, center);
            if (distOuter > radius * 0.78f)
            {
                return RouteAroundReactor(input.CarPos, center + new Vector3(0f, 0f, -12f), center);
            }

            // Priority 1: Rescue assigned downed teammate!
            if (input.AssignedDownedAllyPos.HasValue)
            {
                return RouteAroundReactor(input.CarPos, ClampSafeArena(input.AssignedDownedAllyPos.Value, center, radius), center);
            }

            // Priority 2: Smash any enemy threatening or charging the Reactor!
            if (input.ReactorThreatEnemyPos.HasValue)
            {
                return RouteAroundReactor(input.CarPos, ClampSafeArena(input.ReactorThreatEnemyPos.Value, center, radius), center);
            }

            // Priority 3: Advance the active wave objective (Convoy, Escort Truck, unheld Territory zone, Fugitive)
            if (input.ObjectiveTargetPos.HasValue)
            {
                return RouteAroundReactor(input.CarPos, ClampSafeArena(input.ObjectiveTargetPos.Value, center, radius), center);
            }

            // Priority 4: Grab an item box if empty-handed and one is close
            if (!input.HasItem && input.NearestBoxPos.HasValue && Vector3.Distance(input.CarPos, input.NearestBoxPos.Value) < 12f)
            {
                return RouteAroundReactor(input.CarPos, ClampSafeArena(input.NearestBoxPos.Value, center, radius), center);
            }

            // Priority 4: Aggressively intercept nearest enemy!
            if (input.NearestEnemyPos.HasValue)
            {
                Vector3 intercept = DerbyArenaEngine.ComputeDerbyInterceptPoint(
                    input.CarPos, input.CarVel,
                    input.NearestEnemyPos.Value, input.NearestEnemyVel,
                    center, radius);
                return RouteAroundReactor(input.CarPos, ClampSafeArena(intercept, center, radius), center);
            }

            // Priority 5: Collect loose Scrap pickups
            if (input.NearestScrapPos.HasValue)
            {
                return RouteAroundReactor(input.CarPos, ClampSafeArena(input.NearestScrapPos.Value, center, radius), center);
            }

            // Patrol a clean ring around the Reactor waiting for the next wave
            float patrolAngle = (input.SlotIndex * 90f + 45f) * Mathf.Deg2Rad;
            Vector3 patrolPoint = center + new Vector3(Mathf.Cos(patrolAngle) * 14f, 0f, Mathf.Sin(patrolAngle) * 14f);
            return RouteAroundReactor(input.CarPos, patrolPoint, center);
        }

        private static Vector3 ClampSafeArena(Vector3 point, Vector3 center, float radius)
        {
            Vector3 clamped = DerbyArenaEngine.ClampInsideRadius(point, center, radius * 0.80f);
            Vector3 fromCenter = clamped - center;
            fromCenter.y = 0f;
            float d = fromCenter.magnitude;
            if (d < ScrapCatalog.ReactorExclusionRadius)
            {
                Vector3 dir = d > 0.01f ? (fromCenter / d) : Vector3.back;
                clamped = center + dir * (ScrapCatalog.ReactorExclusionRadius + 1.0f);
            }
            return clamped;
        }

        private static Vector3 RouteAroundReactor(Vector3 fromPos, Vector3 goalPos, Vector3 center)
        {
            Vector2 a = new Vector2(fromPos.x, fromPos.z);
            Vector2 b = new Vector2(goalPos.x, goalPos.z);
            Vector2 c = new Vector2(center.x, center.z);
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 0.01f) return goalPos;

            float proj = Mathf.Clamp01(Vector2.Dot(c - a, ab) / lenSq);
            Vector2 closest = a + ab * proj;
            if (Vector2.Distance(closest, c) >= ScrapCatalog.ReactorExclusionRadius - 0.5f)
                return goalPos;

            Vector2 side = new Vector2(-ab.y, ab.x).normalized;
            Vector2 left = c + side * (ScrapCatalog.ReactorExclusionRadius + 2.5f);
            Vector2 right = c - side * (ScrapCatalog.ReactorExclusionRadius + 2.5f);
            Vector2 chosen = Vector2.Distance(a, left) <= Vector2.Distance(a, right) ? left : right;
            return new Vector3(chosen.x, center.y, chosen.y);
        }
    }
}
