using System;
using UnityEngine;

namespace MotorBrawl.Core
{
    public struct ScrapEnemySteerOutput
    {
        public Vector3 DesiredVelocity;
        public bool WantsAttackReactor;
        public bool WantsKamikazeDetonate;
        public bool IsKamikazeWarning;
    }

    /// <summary>
    /// F-187: Pure stateless target selection & velocity steering brain for SCRAP enemies.
    /// Zero Unity Transform/Scene lookups — deterministic and unit-testable.
    /// </summary>
    public static class ScrapEnemyBrain
    {
        public static ScrapEnemySteerOutput ComputeSteering(
            ScrapEnemyDef def,
            Vector3 enemyPos,
            Vector3 arenaCenter,
            Vector3[] playerPositions,
            bool[] playerAlive,
            bool forceReactorTarget,
            float speedMultiplier = 1.0f,
            bool paintedConfused = false)
        {
            var output = new ScrapEnemySteerOutput();

            Vector3 toReactor = arenaCenter - enemyPos;
            toReactor.y = 0f;
            float distReactor = toReactor.magnitude;

            // Kamikaze telegraph & detonation near the central Reactor
            if (def.Kind == ScrapEnemyKind.Kamikaze)
            {
                if (distReactor <= ScrapCatalog.KamikazeWarnDistance)
                    output.IsKamikazeWarning = true;
                if (distReactor <= ScrapCatalog.ReactorAttackReach + 0.5f)
                {
                    output.WantsKamikazeDetonate = true;
                    output.DesiredVelocity = Vector3.zero;
                    return output;
                }
            }

            // Pick target position according to enemy policy
            Vector3 targetPos = arenaCenter;
            bool targetingReactor = true;

            if (!forceReactorTarget && !paintedConfused)
            {
                int nearestPlayer = FindNearestAlivePlayer(enemyPos, playerPositions, playerAlive, out float nearestPlayerDist);
                if (def.Policy == ScrapTargetPolicy.Player && nearestPlayer >= 0)
                {
                    targetPos = playerPositions[nearestPlayer];
                    targetingReactor = false;
                }
                else if (def.Policy == ScrapTargetPolicy.NearestAny && nearestPlayer >= 0)
                {
                    // Prefer chasing a nearby player if closer than Reactor + small bias
                    if (nearestPlayerDist < distReactor * 0.85f && nearestPlayerDist < 18f)
                    {
                        targetPos = playerPositions[nearestPlayer];
                        targetingReactor = false;
                    }
                }
            }

            if (paintedConfused)
            {
                // Paint gun disorients the enemy into drifting tangentially around the arena
                Vector3 tangent = new Vector3(-toReactor.z, 0f, toReactor.x);
                if (tangent.sqrMagnitude < 0.01f) tangent = Vector3.right;
                targetPos = enemyPos + tangent.normalized * 8f;
                targetingReactor = false;
            }

            if (targetingReactor && distReactor <= ScrapCatalog.ReactorAttackReach + def.Radius * 0.4f)
            {
                output.WantsAttackReactor = true;
                output.DesiredVelocity = Vector3.zero;
                return output;
            }

            Vector3 dir = targetPos - enemyPos;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f)
            {
                output.DesiredVelocity = Vector3.zero;
                return output;
            }
            dir.Normalize();

            // Stay safely inside the circular Derby cliff rim unless pushed off by players
            float distCenter = DerbyArenaEngine.DistanceFromCenterXZ(enemyPos, arenaCenter);
            if (distCenter > DerbyArenaEngine.DefaultArenaRadius - 3.0f)
            {
                Vector3 inward = (arenaCenter - enemyPos);
                inward.y = 0f;
                if (inward.sqrMagnitude > 0.01f)
                    dir = Vector3.Lerp(dir, inward.normalized, 0.7f).normalized;
            }

            float speed = def.Speed * Mathf.Max(0.2f, speedMultiplier);
            output.DesiredVelocity = dir * speed;
            return output;
        }

        private static int FindNearestAlivePlayer(Vector3 fromPos, Vector3[] playerPositions, bool[] playerAlive, out float bestDist)
        {
            bestDist = float.MaxValue;
            int bestIdx = -1;
            if (playerPositions == null || playerAlive == null) return -1;
            int n = Mathf.Min(playerPositions.Length, playerAlive.Length);
            for (int i = 0; i < n; i++)
            {
                if (!playerAlive[i]) continue;
                Vector3 d = playerPositions[i] - fromPos;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist < bestDist)
                {
                    bestDist = dist;
                    bestIdx = i;
                }
            }
            return bestIdx;
        }
    }
}
