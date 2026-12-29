using System;
using UnityEngine;

namespace MotorBrawl.Core
{
    public struct ScrapImpact
    {
        public float DamageToEnemy;
        public float DamageToPlayer;
        public float EnemyStun;
        public float PlayerStun;
        public Vector3 EnemyImpulse;
        public Vector3 PlayerImpulse;
        public bool CancelPlayerDash;
    }

    /// <summary>
    /// F-187: Pure deterministic ramming, knockback, falloff, and enemy-to-enemy collision math
    /// for FERRALLA / SCRAP. Adapted from Derby Arena Smash physics for gratifying PvE co-op combat.
    /// </summary>
    public static class ScrapCombatMath
    {
        public const float MinRamClosingSpeed = 4.0f;
        public const float MaxHorizontalEnemyLaunch = 54.0f;
        public const float PlayerContactDamageThreshold = 0.48f;
        public const float FastRamSafePlayerClosingSpeed = 10.5f;
        public const float BossRamSafePlayerClosingSpeed = 5.5f;
        public const float MaxRegularContactDamagePerHit = 18.0f;
        public const float MaxBossContactDamagePerHit = 20.0f;
        public const float PairHitCooldownSec = 0.35f;
        public const float ActivePushMinClosingSpeed = 9.5f;
        public const float TurboPushMinClosingSpeed = 15.5f;

        // F-193 / F-194: Flipped / overturned car rock-to-roll self-righting constants in SCRAP co-op
        public const float SelfRightTiltDotThreshold = 0.58f;       // > 54 deg tilt (on side or upside-down)
        public const float SelfRightSevereTiltDotThreshold = 0.35f; // > 70 deg tilt (stuck even if a wheel grazes floor!)
        public const float RockRollAngularAccel = 18.0f;            // rad/s^2 roll torque when steering/moving overturned
        public const float RockRollMaxAngularSpeed = 6.5f;          // capped roll speed so landing on wheels doesn't double-flip
        public const float RockRollUpwardAssist = 2.6f;             // gentle lift so roof corners clear the deck smoothly
        public const float AutoRightDelaySec = 3.00f;               // untouched fallback safety upright hop
        public const float WedgedRightDelaySec = 2.20f;             // fallback safety hop if wedged despite rocking
        public const float SelfRightMaxVerticalSpeed = 4.0f;

        /// <summary>
        /// F-193: Guarantees that actively driving, boosting, or grinding bumper-to-bumper into an enemy
        /// still delivers full closing velocity even when PhysX contact damping drops Rigidbody.velocity near 0.
        /// </summary>
        public static Vector3 ComputeEffectiveRamVelocity(
            Vector3 playerPos,
            Vector3 playerVel,
            Vector3 enemyPos,
            Vector3 playerForward,
            bool holdingForward,
            bool holdingBackward,
            bool turboOrFrenzy)
        {
            Vector3 toEnemy = enemyPos - playerPos;
            toEnemy.y = 0f;
            if (toEnemy.sqrMagnitude < 0.0001f) return playerVel;
            Vector3 dirToEnemy = toEnemy.normalized;

            Vector3 fwd = new Vector3(playerForward.x, 0f, playerForward.z);
            if (fwd.sqrMagnitude < 0.0001f) fwd = dirToEnemy;
            else fwd.Normalize();

            float fwdDot = Vector3.Dot(fwd, dirToEnemy);
            bool pushingIntoEnemy = (holdingForward && fwdDot >= 0.20f)
                || (holdingBackward && fwdDot <= -0.20f)
                || turboOrFrenzy;
            if (!pushingIntoEnemy) return playerVel;

            float minClosing = turboOrFrenzy ? TurboPushMinClosingSpeed : ActivePushMinClosingSpeed;
            float currentClosing = Vector3.Dot(new Vector3(playerVel.x, 0f, playerVel.z), dirToEnemy);
            if (currentClosing >= minClosing) return playerVel;

            Vector3 boosted = playerVel + dirToEnemy * (minClosing - currentClosing);
            return boosted;
        }

        /// <summary>
        /// F-194: Computes physical rock-to-roll angular velocity delta & stabilizing upward assist when a car is
        /// overturned/sideways and the player steers or accelerates (rolling the car physically back onto its wheels!).
        /// </summary>
        public static bool ComputeOverturnedRollAssist(
            Vector3 carForward,
            Vector3 carUp,
            Vector3 carRight,
            float steerInput,
            bool throttleOrDrift,
            float fixedDt,
            out Vector3 angularVelDelta,
            out float upwardAssist)
        {
            angularVelDelta = Vector3.zero;
            upwardAssist = 0f;
            if (fixedDt <= 0f) return false;

            float upDot = Vector3.Dot(carUp, Vector3.up);
            if (upDot >= SelfRightTiltDotThreshold) return false;

            float rollSign;
            if (Mathf.Abs(steerInput) > 0.05f)
            {
                // Steering Right (+1) rolls clockwise (-forward axis); Left (-1) rolls counter-clockwise (+forward axis)
                rollSign = -Mathf.Sign(steerInput);
            }
            else if (throttleOrDrift)
            {
                // Auto-pick the shortest roll direction back onto all 4 wheels!
                float rightUp = Vector3.Dot(carRight, Vector3.up);
                rollSign = rightUp < -0.05f ? 1f : -1f;
            }
            else
            {
                return false;
            }

            Vector3 rollAxis = new Vector3(carForward.x, 0f, carForward.z);
            if (rollAxis.sqrMagnitude < 0.01f) rollAxis = carForward;
            if (rollAxis.sqrMagnitude < 0.01f) rollAxis = Vector3.forward;
            rollAxis.Normalize();

            angularVelDelta = rollAxis * (rollSign * RockRollAngularAccel * fixedDt);
            upwardAssist = RockRollUpwardAssist * fixedDt;
            return true;
        }

        /// <summary>
        /// F-193 / F-194: Safety fallback check for whether a long-overturned or wedged car should perform
        /// an in-place upright hop (after 3.0s untouched or 2.2s if wedged while actively rocking).
        /// </summary>
        public static bool ShouldTriggerSelfRight(
            float upDot,
            bool touchingGround,
            float absVerticalSpeed,
            float flippedElapsedSec,
            bool hasActiveDriveInput)
        {
            if (upDot >= SelfRightTiltDotThreshold) return false;
            if (touchingGround && upDot >= SelfRightSevereTiltDotThreshold) return false;
            if (absVerticalSpeed > SelfRightMaxVerticalSpeed) return false;
            if (flippedElapsedSec >= AutoRightDelaySec) return true;
            return hasActiveDriveInput && flippedElapsedSec >= WedgedRightDelaySec;
        }

        /// <summary>
        /// Ram damage from closing speed (m/s). Below 4 m/s deals 0 damage so gentle nudges aren't attacks.
        /// </summary>
        public static float RamDamage(float closingSpeed, float destructionMult = 1.0f)
        {
            if (closingSpeed < MinRamClosingSpeed) return 0f;
            float raw = Mathf.Min(12f + 3.2f * (closingSpeed - MinRamClosingSpeed), 130f);
            return raw * Mathf.Max(0.1f, destructionMult);
        }

        /// <summary>
        /// Resolves a car-vs-enemy collision using pre-collision velocities so PhysX contact damping
        /// never dulls ramming hits. Hitting first is always safe (player only takes contact damage when
        /// the enemy contributes > 45% of closing speed).
        /// </summary>
        public static ScrapImpact ResolvePlayerEnemyCollision(
            Vector3 playerPos,
            Vector3 playerPreVel,
            Vector3 enemyPos,
            Vector3 enemyPreVel,
            ScrapEnemyDef enemyDef,
            int wave1Based,
            ScrapDifficulty difficulty,
            bool playerDashing,
            bool frenzyActive = false,
            float destructionMult = 1.0f,
            float massForceMult = 1.0f,
            float playerResistanceMult = 1.0f,
            float playerStabilityMult = 1.0f,
            float enemyKnockbackMutatorMult = 1.0f)
        {
            var impact = new ScrapImpact();

            Vector3 dirToEnemy = enemyPos - playerPos;
            dirToEnemy.y = 0f;
            if (dirToEnemy.sqrMagnitude < 0.0001f)
                dirToEnemy = Vector3.forward;
            else
                dirToEnemy.Normalize();

            float playerClosing = Mathf.Max(0f, playerPreVel.x * dirToEnemy.x + playerPreVel.z * dirToEnemy.z);
            float enemyClosing = Mathf.Max(0f, -(enemyPreVel.x * dirToEnemy.x + enemyPreVel.z * dirToEnemy.z));
            Vector3 rel = playerPreVel - enemyPreVel;
            float relPlanar = new Vector2(rel.x, rel.z).magnitude;
            float closingSpeed = Mathf.Max(relPlanar, playerClosing + enemyClosing);

            if (playerDashing)
                closingSpeed = Mathf.Max(closingSpeed, 29.0f);

            // 1. Damage to enemy
            float dmgToEnemy = RamDamage(closingSpeed, destructionMult);
            if (frenzyActive) dmgToEnemy *= 1.35f;
            impact.DamageToEnemy = dmgToEnemy;

            // 2. Smash knockback on enemy
            Vector3 rawEnemyKb = DerbyArenaEngine.ComputeSmashKnockbackImpulse(
                playerPos,
                playerDashing ? dirToEnemy * Mathf.Max(29f, playerPreVel.magnitude) : playerPreVel,
                enemyPos,
                enemyPreVel,
                out float enemyStun);

            float kbScale = Mathf.Max(0f, massForceMult) * Mathf.Max(0f, enemyDef.KnockbackTaken) * Mathf.Max(0f, enemyKnockbackMutatorMult) * (frenzyActive ? 2.0f : 1.0f);
            Vector3 scaledEnemyKb = new Vector3(rawEnemyKb.x * kbScale, rawEnemyKb.y * Mathf.Clamp(kbScale, 0f, 1.35f), rawEnemyKb.z * kbScale);
            float horizMag = new Vector2(scaledEnemyKb.x, scaledEnemyKb.z).magnitude;
            if (horizMag > MaxHorizontalEnemyLaunch && horizMag > 0.01f)
            {
                float clampScale = MaxHorizontalEnemyLaunch / horizMag;
                scaledEnemyKb.x *= clampScale;
                scaledEnemyKb.z *= clampScale;
            }
            impact.EnemyImpulse = scaledEnemyKb;
            impact.EnemyStun = enemyDef.KnockbackTaken > 0.05f ? Mathf.Max(enemyStun, playerDashing ? 0.65f : 0.25f) : 0f;

            // 3. F-226 / F-231: Damage & knockback back onto player — offensive ramming is genuinely safe & rewarding!
            // - Dashing, Frenzy, or driving aggressively (>= 8 m/s regular / >= 5.5 m/s Boss-Titan) deals 0 self-damage!
            // - Ramming Bosses/Titans deals +40% bonus ram damage and grants a clean stun-free peel-away rebound!
            // - Even when caught stationary/flanked, cap single-hit contact damage (18 regular / 20 Boss-Titan)!
            float totalDrive = playerClosing + enemyClosing + 0.001f;
            float enemyShare = enemyClosing / totalDrive;
            bool isBossOrTitan = enemyDef.MassKg >= 5000f;
            if (isBossOrTitan && impact.DamageToEnemy > 0f)
                impact.DamageToEnemy *= 1.40f;
            bool playerAggressiveRam = playerDashing || frenzyActive
                || (playerClosing >= FastRamSafePlayerClosingSpeed && playerClosing >= enemyClosing * 0.75f)
                || (isBossOrTitan && playerClosing >= BossRamSafePlayerClosingSpeed && playerClosing >= enemyClosing * 0.70f);
            bool enemyInitiated = !playerAggressiveRam && enemyShare > PlayerContactDamageThreshold && closingSpeed >= 2.5f;

            if (enemyInitiated && enemyDef.ContactDamage > 0f)
            {
                float scaledContact = ScrapCatalog.ComputeScaledEnemyDamage(enemyDef.ContactDamage, wave1Based, difficulty);
                float maxCap = isBossOrTitan ? MaxBossContactDamagePerHit : MaxRegularContactDamagePerHit;
                impact.DamageToPlayer = Mathf.Min(scaledContact, maxCap) * Mathf.Clamp(playerResistanceMult, 0.25f, 2.0f);
            }

            if (isBossOrTitan && playerClosing >= 4.5f && !playerDashing)
            {
                // Clean stun-free peel-away rebound off heavy Boss/Titan chassis so ramming feels punchy & escapable!
                float bounceSpeed = Mathf.Clamp(9.5f + playerClosing * 0.25f, 9.5f, 14.0f);
                impact.PlayerImpulse = -dirToEnemy * bounceSpeed + Vector3.up * 1.4f;
                impact.PlayerStun = 0f;
            }
            else if (!frenzyActive && !playerDashing)
            {
                Vector3 rawPlayerKb = DerbyArenaEngine.ComputeSmashKnockbackImpulse(
                    enemyPos, enemyPreVel, playerPos, playerPreVel, out float pStun);
                float stab = Mathf.Clamp(playerStabilityMult, 0f, 1.5f);
                // Keep light enemy recoil mild so players feel powerful ramming crowds
                float recoilWeight = enemyDef.MassKg >= 1400f ? 0.65f : 0.30f;
                impact.PlayerImpulse = rawPlayerKb * (stab * recoilWeight);
                impact.PlayerStun = enemyInitiated ? pStun * stab * 0.55f : 0f;
            }

            // During Boost dash: plow right through light/medium enemies; cancel dash only on Heavy/Tank/Titan/Boss
            impact.CancelPlayerDash = playerDashing && enemyDef.MassKg >= 2000f;
            return impact;
        }

        /// <summary>
        /// Computes area blast damage with linear falloff from center to radius edge.
        /// </summary>
        public static float ComputeAreaDamage(float distance, float radius, float centerDamage, float edgeDamage)
        {
            if (radius <= 0.01f || distance > radius) return 0f;
            float t = Mathf.Clamp01(distance / radius);
            return Mathf.Lerp(centerDamage, edgeDamage, t);
        }

        /// <summary>
        /// Domino collision damage when a launched enemy (> 10 m/s) smashes into another enemy.
        /// </summary>
        public static float ComputeLaunchedEnemyPinDamage(float launchedPlanarSpeed)
        {
            if (launchedPlanarSpeed <= 10.0f) return 0f;
            return Mathf.Min(20f + 2.0f * (launchedPlanarSpeed - 10.0f), 60f);
        }
    }
}
