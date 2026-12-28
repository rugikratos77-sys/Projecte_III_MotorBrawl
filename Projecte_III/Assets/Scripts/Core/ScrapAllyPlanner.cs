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
        public Vector3? NearestHumanPos;
    }

    /// <summary>
    /// F-187 / F-194: Co-op AI teammate goal planner for FERRALLA / SCRAP.
    /// Priority order: (1) rescue downed ally, (2) intercept Reactor threat / Kamikaze right up to the core,
    /// (3) wave objective, (4) smash distinct enemy (spreading across threats without crowding human players),
    /// (5) collect dropped golden Scrap or nearby item box.
    /// </summary>
    public static class ScrapAllyPlanner
    {
        // Physical Reactor pillar is ~2.7m radius; bots MUST reach attackers at 4.6m cleanly!
        private const float ReactorPhysicalClearRadius = 3.1f;
        private const float HumanPersonalSpaceRadius = 4.6f;

        public static Vector3 ComputeGoal(ScrapAllyGoalInput input)
        {
            Vector3 center = input.ArenaCenter;
            float radius = Mathf.Max(20f, input.ArenaRadius);

            // Safety 1: Recover inward from cliff rim first!
            float distOuter = DerbyArenaEngine.DistanceFromCenterXZ(input.CarPos, center);
            if (distOuter > radius * 0.80f)
            {
                return RouteAroundReactor(input.CarPos, center + new Vector3(0f, 0f, -12f), center);
            }

            // Priority 1: Rescue assigned downed teammate! (Never yield away from the teammate we're rescuing!)
            if (input.AssignedDownedAllyPos.HasValue)
            {
                return RouteAroundReactor(input.CarPos, ClampSafeArena(input.AssignedDownedAllyPos.Value, center, radius), center);
            }

            Vector3 rawGoal;
            // Priority 2: Smash any enemy threatening or charging the Reactor!
            if (input.ReactorThreatEnemyPos.HasValue)
            {
                rawGoal = ClampSafeArena(input.ReactorThreatEnemyPos.Value, center, radius);
            }
            // Priority 3: Advance the active wave objective (Convoy, Escort Truck, unheld Territory zone, Fugitive)
            else if (input.ObjectiveTargetPos.HasValue)
            {
                rawGoal = ClampSafeArena(input.ObjectiveTargetPos.Value, center, radius);
            }
            // Priority 4: Grab a nearby dropped Scrap pickup if right next to us (< 9m)
            else if (input.NearestScrapPos.HasValue && Vector3.Distance(input.CarPos, input.NearestScrapPos.Value) < 9.5f)
            {
                rawGoal = ClampSafeArena(input.NearestScrapPos.Value, center, radius);
            }
            // Priority 5: Grab an item box if empty-handed and one is close
            else if (!input.HasItem && input.NearestBoxPos.HasValue && Vector3.Distance(input.CarPos, input.NearestBoxPos.Value) < 11f)
            {
                rawGoal = ClampSafeArena(input.NearestBoxPos.Value, center, radius);
            }
            // Priority 6: Aggressively intercept distinct enemy!
            else if (input.NearestEnemyPos.HasValue)
            {
                Vector3 intercept = DerbyArenaEngine.ComputeDerbyInterceptPoint(
                    input.CarPos, input.CarVel,
                    input.NearestEnemyPos.Value, input.NearestEnemyVel,
                    center, radius);
                rawGoal = ClampSafeArena(intercept, center, radius);
            }
            // Priority 7: Collect loose Scrap pickups anywhere in arena
            else if (input.NearestScrapPos.HasValue)
            {
                rawGoal = ClampSafeArena(input.NearestScrapPos.Value, center, radius);
            }
            else
            {
                // Patrol outer defensive lanes spread around the Reactor
                float patrolAngle = (input.SlotIndex * 90f + 45f) * Mathf.Deg2Rad;
                rawGoal = center + new Vector3(Mathf.Cos(patrolAngle) * 15f, 0f, Mathf.Sin(patrolAngle) * 15f);
            }

            // F-194: Keep personal space around alive human players so bots never crowd or visually block them!
            if (input.NearestHumanPos.HasValue)
                rawGoal = ApplyHumanClearance(input.CarPos, rawGoal, input.NearestHumanPos.Value, center, radius);

            return RouteAroundReactor(input.CarPos, rawGoal, center);
        }

        private static Vector3 ApplyHumanClearance(Vector3 carPos, Vector3 goalPos, Vector3 humanPos, Vector3 center, float radius)
        {
            Vector3 fromHuman = carPos - humanPos;
            fromHuman.y = 0f;
            float distToHuman = fromHuman.magnitude;
            if (distToHuman >= HumanPersonalSpaceRadius) return goalPos;

            Vector3 pushOut = distToHuman > 0.05f ? (fromHuman / distToHuman) : Vector3.right;
            float weight = 1f - Mathf.Clamp01(distToHuman / HumanPersonalSpaceRadius);
            Vector3 nudged = goalPos + pushOut * (4.5f * weight);
            return ClampSafeArena(nudged, center, radius);
        }

        private static Vector3 ClampSafeArena(Vector3 point, Vector3 center, float radius)
        {
            Vector3 clamped = DerbyArenaEngine.ClampInsideRadius(point, center, radius * 0.82f);
            Vector3 fromCenter = clamped - center;
            fromCenter.y = 0f;
            float d = fromCenter.magnitude;
            if (d < ReactorPhysicalClearRadius)
            {
                Vector3 dir = d > 0.01f ? (fromCenter / d) : Vector3.back;
                clamped = center + dir * (ReactorPhysicalClearRadius + 0.35f);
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
            if (Vector2.Distance(closest, c) >= ReactorPhysicalClearRadius)
                return goalPos;

            Vector2 side = new Vector2(-ab.y, ab.x).normalized;
            Vector2 left = c + side * (ReactorPhysicalClearRadius + 1.8f);
            Vector2 right = c - side * (ReactorPhysicalClearRadius + 1.8f);
            Vector2 chosen = Vector2.Distance(a, left) <= Vector2.Distance(a, right) ? left : right;
            return new Vector3(chosen.x, center.y, chosen.y);
        }
    }
}
