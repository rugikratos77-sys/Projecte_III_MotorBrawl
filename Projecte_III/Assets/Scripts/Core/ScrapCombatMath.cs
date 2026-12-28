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
        public const float PlayerContactDamageThreshold = 0.45f;
        public const float PairHitCooldownSec = 0.35f;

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

            // 3. Damage & knockback back onto player (hitting first is safe!)
            float totalDrive = playerClosing + enemyClosing + 0.001f;
            float enemyShare = enemyClosing / totalDrive;
            bool enemyInitiated = !playerDashing && enemyShare > PlayerContactDamageThreshold && closingSpeed >= 2.5f;

            if (enemyInitiated && enemyDef.ContactDamage > 0f)
            {
                float scaledContact = ScrapCatalog.ComputeScaledEnemyDamage(enemyDef.ContactDamage, wave1Based, difficulty);
                impact.DamageToPlayer = scaledContact * Mathf.Clamp(playerResistanceMult, 0.25f, 2.0f);
            }

            if (!frenzyActive && !playerDashing)
            {
                Vector3 rawPlayerKb = DerbyArenaEngine.ComputeSmashKnockbackImpulse(
                    enemyPos, enemyPreVel, playerPos, playerPreVel, out float pStun);
                float stab = Mathf.Clamp(playerStabilityMult, 0f, 1.5f);
                // Keep light enemy recoil mild so players feel powerful ramming crowds
                float recoilWeight = enemyDef.MassKg >= 1400f ? 0.85f : 0.35f;
                impact.PlayerImpulse = rawPlayerKb * (stab * recoilWeight);
                impact.PlayerStun = enemyInitiated ? pStun * stab * 0.7f : 0f;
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
