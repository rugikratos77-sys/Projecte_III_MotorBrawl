using System;
using UnityEngine;

namespace MotorBrawl.Core
{
    public enum ScrapRammerPhase : byte
    {
        Approach = 0,
        Telegraph = 1,
        Charge = 2,
        Stunned = 3
    }

    public struct ScrapEnemySteerOutput
    {
        public Vector3 DesiredVelocity;
        public bool WantsAttackReactor;
        public bool WantsKamikazeDetonate;
        public bool IsKamikazeWarning;
        public bool IsChargingReactor;
    }

    public struct ScrapRammerStepOutput
    {
        public ScrapRammerPhase NextPhase;
        public float NextPhaseTimer;
        public Vector3 NextChargeDir;
        public Vector3 DesiredVelocity;
        public bool WantsAttackReactor;
        public bool EnteredTelegraph;
        public bool EnteredCharge;
    }

    public struct ScrapMechanicStepOutput
    {
        public Vector3 DesiredVelocity;
        public int HealTargetIndex;
        public float HealAmount;
    }

    /// <summary>
    /// F-187: Pure stateless target selection, velocity steering, and M2 special-enemy behavior brain
    /// (Mechanic, Rammer, Guardian, Kamikaze) for SCRAP enemies.
    /// Zero Unity Transform/Scene lookups — deterministic and unit-testable.
    /// </summary>
    public static class ScrapEnemyBrain
    {
        // M2 Special Enemy constants (Plan Section 3.2)
        public const float MechanicHealRatePerSec = 12.0f;
        public const float MechanicHealRange = 7.0f;
        public const float MechanicKeepAwayPlayerDist = 9.0f;
        public const float MechanicHitSuppressSec = 2.0f;

        public const float RammerTriggerRange = 15.0f;
        public const float RammerTelegraphSec = 0.9f;
        public const float RammerChargeSec = 1.4f;
        public const float RammerChargeSpeed = 22.0f;
        public const float RammerPostStunSec = 1.5f;
        public const float RammerStunnedDamageMult = 1.5f;

        public const float GuardianAuraRadius = 6.0f;
        public const float GuardianDamageTakenMult = 0.50f;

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
            dir = ApplyArenaRimGuard(enemyPos, arenaCenter, dir);

            float speed = def.Speed * Mathf.Max(0.2f, speedMultiplier);
            output.DesiredVelocity = dir * speed;
            output.IsChargingReactor = targetingReactor;
            return output;
        }

        /// <summary>
        /// Pure state machine for the Rammer: Approach -> 0.9s Telegraph -> 1.4s 22 m/s Charge -> 1.5s Stunned (1.5x dmg).
        /// </summary>
        public static ScrapRammerStepOutput StepRammer(
            ScrapEnemyDef def,
            ScrapRammerPhase phase,
            float phaseTimer,
            Vector3 chargeDir,
            Vector3 enemyPos,
            Vector3 arenaCenter,
            Vector3[] playerPositions,
            bool[] playerAlive,
            bool forceReactorTarget,
            float dt,
            float speedMultiplier = 1.0f,
            bool paintedConfused = false)
        {
            var res = new ScrapRammerStepOutput
            {
                NextPhase = phase,
                NextPhaseTimer = phaseTimer,
                NextChargeDir = chargeDir.sqrMagnitude > 0.01f ? chargeDir.normalized : Vector3.forward
            };

            if (paintedConfused && phase != ScrapRammerPhase.Stunned)
            {
                ScrapEnemySteerOutput confused = ComputeSteering(def, enemyPos, arenaCenter, playerPositions, playerAlive, false, speedMultiplier, true);
                res.NextPhase = ScrapRammerPhase.Approach;
                res.NextPhaseTimer = 0f;
                res.DesiredVelocity = confused.DesiredVelocity;
                return res;
            }

            switch (phase)
            {
                case ScrapRammerPhase.Telegraph:
                    res.NextPhaseTimer = phaseTimer - dt;
                    res.DesiredVelocity = Vector3.zero;
                    if (res.NextPhaseTimer <= 0f)
                    {
                        res.NextPhase = ScrapRammerPhase.Charge;
                        res.NextPhaseTimer = RammerChargeSec;
                        res.EnteredCharge = true;
                        res.DesiredVelocity = res.NextChargeDir * (RammerChargeSpeed * Mathf.Max(0.4f, speedMultiplier));
                    }
                    return res;

                case ScrapRammerPhase.Charge:
                {
                    res.NextPhaseTimer = phaseTimer - dt;
                    float distReactor = DerbyArenaEngine.DistanceFromCenterXZ(enemyPos, arenaCenter);
                    float distCenter = distReactor;
                    bool hitReactor = distReactor <= ScrapCatalog.ReactorAttackReach + def.Radius * 0.5f;
                    bool nearRim = distCenter >= DerbyArenaEngine.DefaultArenaRadius - 2.6f;

                    if (hitReactor)
                    {
                        res.WantsAttackReactor = true;
                        res.NextPhase = ScrapRammerPhase.Stunned;
                        res.NextPhaseTimer = RammerPostStunSec;
                        res.DesiredVelocity = Vector3.zero;
                        return res;
                    }

                    if (res.NextPhaseTimer <= 0f || nearRim)
                    {
                        res.NextPhase = ScrapRammerPhase.Stunned;
                        res.NextPhaseTimer = RammerPostStunSec;
                        res.DesiredVelocity = Vector3.zero;
                        return res;
                    }

                    res.DesiredVelocity = res.NextChargeDir * (RammerChargeSpeed * Mathf.Max(0.4f, speedMultiplier));
                    return res;
                }

                case ScrapRammerPhase.Stunned:
                    res.NextPhaseTimer = phaseTimer - dt;
                    res.DesiredVelocity = Vector3.zero;
                    if (res.NextPhaseTimer <= 0f)
                    {
                        res.NextPhase = ScrapRammerPhase.Approach;
                        res.NextPhaseTimer = 0f;
                    }
                    return res;

                default: // Approach
                {
                    Vector3 targetPos = arenaCenter;
                    if (!forceReactorTarget)
                    {
                        int nearestPlayer = FindNearestAlivePlayer(enemyPos, playerPositions, playerAlive, out float nearestDist);
                        if (nearestPlayer >= 0 && nearestDist <= 22f)
                            targetPos = playerPositions[nearestPlayer];
                    }

                    Vector3 toTarget = targetPos - enemyPos;
                    toTarget.y = 0f;
                    float dist = toTarget.magnitude;
                    if (dist <= RammerTriggerRange && dist >= 2.2f)
                    {
                        res.NextPhase = ScrapRammerPhase.Telegraph;
                        res.NextPhaseTimer = RammerTelegraphSec;
                        res.NextChargeDir = toTarget / dist;
                        res.DesiredVelocity = Vector3.zero;
                        res.EnteredTelegraph = true;
                        return res;
                    }

                    Vector3 dir = dist > 0.05f ? (toTarget / dist) : Vector3.forward;
                    dir = ApplyArenaRimGuard(enemyPos, arenaCenter, dir);
                    res.DesiredVelocity = dir * (def.Speed * Mathf.Max(0.2f, speedMultiplier));
                    return res;
                }
            }
        }

        /// <summary>
        /// Pure Mechanic behavior: heals the most-damaged ally within 7m at 12 HP/s (unless hit-suppressed for 2s)
        /// while keeping 9m distance from players.
        /// </summary>
        public static ScrapMechanicStepOutput ComputeMechanicStep(
            int selfIndex,
            ScrapEnemyDef def,
            Vector3 selfPos,
            Vector3 arenaCenter,
            Vector3[] enemyPositions,
            float[] enemyHp,
            float[] enemyMaxHp,
            ScrapEnemyKind[] enemyKinds,
            bool[] enemyActive,
            int enemyCount,
            Vector3[] playerPositions,
            bool[] playerAlive,
            float healSuppressTimer,
            float dt,
            float speedMultiplier = 1.0f)
        {
            var res = new ScrapMechanicStepOutput { HealTargetIndex = -1, HealAmount = 0f };

            // 1. Find most-damaged ally (within heal range first, else anywhere on the arena to drive toward)
            int bestInRange = -1;
            float bestInRangeMissing = 0f;
            int bestAny = -1;
            float bestAnyScore = float.MinValue;

            for (int i = 0; i < enemyCount; i++)
            {
                if (i == selfIndex || !enemyActive[i] || ScrapCatalog.IsAlliedActor(enemyKinds[i])) continue;
                float missing = enemyMaxHp[i] - enemyHp[i];
                if (missing <= 0.5f) continue;

                Vector3 d = enemyPositions[i] - selfPos;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist <= MechanicHealRange && missing > bestInRangeMissing)
                {
                    bestInRangeMissing = missing;
                    bestInRange = i;
                }

                float score = missing - dist * 2.0f;
                if (score > bestAnyScore)
                {
                    bestAnyScore = score;
                    bestAny = i;
                }
            }

            if (bestInRange >= 0 && healSuppressTimer <= 0f)
            {
                res.HealTargetIndex = bestInRange;
                res.HealAmount = MechanicHealRatePerSec * Mathf.Max(0f, dt);
            }

            // 2. Steering: approach injured ally (or orbit behind a teammate) while keeping >= 9m from nearest player
            Vector3 steer = Vector3.zero;
            int nearestPlayer = FindNearestAlivePlayer(selfPos, playerPositions, playerAlive, out float nearestPlayerDist);
            if (nearestPlayer >= 0 && nearestPlayerDist < MechanicKeepAwayPlayerDist)
            {
                Vector3 away = selfPos - playerPositions[nearestPlayer];
                away.y = 0f;
                if (away.sqrMagnitude > 0.01f)
                    steer += away.normalized * 1.4f;
            }

            int followIdx = bestInRange >= 0 ? bestInRange : bestAny;
            if (followIdx >= 0)
            {
                Vector3 toAlly = enemyPositions[followIdx] - selfPos;
                toAlly.y = 0f;
                if (toAlly.magnitude > 4.2f)
                    steer += toAlly.normalized;
            }
            else
            {
                // Orbit at safe mid-ring (14m) when everyone is full HP
                Vector3 fromCenter = selfPos - arenaCenter;
                fromCenter.y = 0f;
                float r = fromCenter.magnitude;
                Vector3 tangent = r > 0.1f ? new Vector3(-fromCenter.z / r, 0f, fromCenter.x / r) : Vector3.right;
                steer += tangent * 0.7f;
                if (r > 20f) steer -= (fromCenter / r) * 0.8f;
                else if (r < 11f && r > 0.1f) steer += (fromCenter / r) * 0.6f;
            }

            if (steer.sqrMagnitude > 0.01f)
            {
                Vector3 dir = ApplyArenaRimGuard(selfPos, arenaCenter, steer.normalized);
                res.DesiredVelocity = dir * (def.Speed * Mathf.Max(0.2f, speedMultiplier));
            }
            return res;
        }

        /// <summary>
        /// Pure Guardian aura check: returns true iff the enemy is NOT a Guardian itself and has at least one
        /// living Guardian within 6m. Non-stacking (always 50% damage taken when true).
        /// </summary>
        public static bool IsProtectedByGuardian(
            int targetIndex,
            Vector3[] enemyPositions,
            ScrapEnemyKind[] enemyKinds,
            bool[] enemyActive,
            int enemyCount)
        {
            if (targetIndex < 0 || targetIndex >= enemyCount || !enemyActive[targetIndex]) return false;
            if (enemyKinds[targetIndex] == ScrapEnemyKind.Guardian || ScrapCatalog.IsAlliedActor(enemyKinds[targetIndex]))
                return false;

            Vector3 pos = enemyPositions[targetIndex];
            float rSq = GuardianAuraRadius * GuardianAuraRadius;
            for (int i = 0; i < enemyCount; i++)
            {
                if (i == targetIndex || !enemyActive[i] || enemyKinds[i] != ScrapEnemyKind.Guardian) continue;
                Vector3 d = enemyPositions[i] - pos;
                d.y = 0f;
                if (d.sqrMagnitude <= rSq)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Pure Guardian escort steering: follows the nearest combat ally toward the Reactor so its 6m shield protects the squad.
        /// </summary>
        public static ScrapEnemySteerOutput ComputeGuardianSteering(
            int selfIndex,
            ScrapEnemyDef def,
            Vector3 selfPos,
            Vector3 arenaCenter,
            Vector3[] enemyPositions,
            ScrapEnemyKind[] enemyKinds,
            bool[] enemyActive,
            int enemyCount,
            float speedMultiplier = 1.0f)
        {
            int bestAlly = -1;
            float bestDist = float.MaxValue;
            for (int i = 0; i < enemyCount; i++)
            {
                if (i == selfIndex || !enemyActive[i]) continue;
                ScrapEnemyKind k = enemyKinds[i];
                if (k == ScrapEnemyKind.Guardian || ScrapCatalog.IsAlliedActor(k)) continue;
                Vector3 d = enemyPositions[i] - selfPos;
                d.y = 0f;
                float dist = d.magnitude;
                float weight = (k == ScrapEnemyKind.Tank || k == ScrapEnemyKind.Rammer || k == ScrapEnemyKind.Splitter) ? 0.65f : 1.0f;
                if (dist * weight < bestDist)
                {
                    bestDist = dist * weight;
                    bestAlly = i;
                }
            }

            if (bestAlly >= 0)
            {
                Vector3 toAlly = enemyPositions[bestAlly] - selfPos;
                toAlly.y = 0f;
                if (toAlly.magnitude > 2.8f)
                {
                    Vector3 dir = ApplyArenaRimGuard(selfPos, arenaCenter, toAlly.normalized);
                    return new ScrapEnemySteerOutput
                    {
                        DesiredVelocity = dir * (def.Speed * Mathf.Max(0.2f, speedMultiplier)),
                        IsChargingReactor = false
                    };
                }
            }

            // Fallback: advance slowly toward the Reactor and bash it
            return ComputeSteering(def, selfPos, arenaCenter, null, null, forceReactorTarget: true, speedMultiplier: speedMultiplier);
        }

        private static Vector3 ApplyArenaRimGuard(Vector3 enemyPos, Vector3 arenaCenter, Vector3 dir)
        {
            float distCenter = DerbyArenaEngine.DistanceFromCenterXZ(enemyPos, arenaCenter);
            if (distCenter > DerbyArenaEngine.DefaultArenaRadius - 3.0f)
            {
                Vector3 inward = arenaCenter - enemyPos;
                inward.y = 0f;
                if (inward.sqrMagnitude > 0.01f)
                    dir = Vector3.Lerp(dir, inward.normalized, 0.75f).normalized;
            }
            return dir;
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
