using System.Collections.Generic;
using MotorBrawl.Core;
using UnityEngine;

namespace MotorBrawl.Scrap
{
    /// <summary>
    /// F-187: Static co-op item bridge so ALL 9 existing MotorBrawl items damage, launch, slow,
    /// or bomb SCRAP enemies cleanly while NEVER hurting or launching allied players!
    /// </summary>
    public static class ScrapItemBridge
    {
        public static bool IsActive => GameModeConfig.IsScrapMode && ScrapGameManager.Instance != null;

        public static int ApplyShockwaveToEnemies(int casterSlot, Vector3 origin, float radius)
        {
            ScrapGameManager mgr = ScrapGameManager.Instance;
            if (mgr == null) return 0;
            return mgr.ApplyAreaItemBlast(casterSlot, origin, radius, 40f, 40f, pushSpeed: 28f, upwardSpeed: 10.5f, stunSec: 0.70f);
        }

        public static bool HasEnemyInSpatulaZone(Transform caster, Vector3 tipPos, float reach)
        {
            ScrapGameManager mgr = ScrapGameManager.Instance;
            if (mgr == null || caster == null) return false;
            return mgr.FindEnemiesInSpatulaZone(caster, tipPos, reach, null) > 0;
        }

        public static int ThrowEnemiesWithSpatula(int casterSlot, Transform caster, Vector3 tipPos, float reach)
        {
            ScrapGameManager mgr = ScrapGameManager.Instance;
            if (mgr == null || caster == null) return 0;
            return mgr.ApplySpatulaToEnemies(casterSlot, caster, tipPos, reach);
        }

        public static int ApplyBombJumpToEnemies(int casterSlot, Vector3 origin, float radius)
        {
            ScrapGameManager mgr = ScrapGameManager.Instance;
            if (mgr == null) return 0;
            return mgr.ApplyAreaItemBlast(casterSlot, origin, radius, 70f, 35f, pushSpeed: 30f, upwardSpeed: 14.5f, stunSec: 0.65f);
        }

        public static List<Rigidbody> CollectActiveEnemyRigidbodies()
        {
            var list = new List<Rigidbody>(ScrapCatalog.EnemyPoolCapacity);
            ScrapGameManager mgr = ScrapGameManager.Instance;
            if (mgr != null && mgr.EnemyPool != null)
                mgr.EnemyPool.FillActiveEnemyRigidbodies(list);
            return list;
        }

        public static void NotifyBlackHoleDetonated(int casterSlot, Vector3 origin, float radius)
        {
            ScrapGameManager mgr = ScrapGameManager.Instance;
            if (mgr == null) return;
            mgr.ApplyAreaItemBlast(casterSlot, origin, radius, 60f, 35f, pushSpeed: 32f, upwardSpeed: 13.0f, stunSec: 0.75f);
        }

        public static bool TryHitEnemyWithPlunger(int casterSlot, Collider hitCollider, Vector3 shooterPos, out Transform enemyTransform, out Rigidbody enemyRb, out bool heavyAnchor)
        {
            enemyTransform = null;
            enemyRb = null;
            heavyAnchor = false;
            ScrapGameManager mgr = ScrapGameManager.Instance;
            if (mgr == null || hitCollider == null) return false;

            ScrapEnemyUnit unit = hitCollider.GetComponentInParent<ScrapEnemyUnit>();
            if (unit == null || !unit.IsActive || ScrapCatalog.IsAlliedActor(unit.Kind)) return false;

            enemyTransform = unit.transform;
            enemyRb = unit.Rb;
            heavyAnchor = ScrapCatalog.IsBossOrHeavyUnringoutable(unit.Kind);
            mgr.ApplyDirectItemHitToEnemy(casterSlot, unit, 40f, Vector3.zero, heavyAnchor ? 0f : 1.15f);
            return true;
        }

        public static bool ApplyPlungerWhipToEnemy(int casterSlot, GameObject enemyGo, Vector3 whipVelocity)
        {
            ScrapGameManager mgr = ScrapGameManager.Instance;
            if (mgr == null || enemyGo == null) return false;
            ScrapEnemyUnit unit = enemyGo.GetComponentInParent<ScrapEnemyUnit>();
            if (unit == null || !unit.IsActive || ScrapCatalog.IsAlliedActor(unit.Kind)) return false;
            bool heavy = ScrapCatalog.IsBossOrHeavyUnringoutable(unit.Kind);
            mgr.ApplyDirectItemHitToEnemy(casterSlot, unit, 25f, heavy ? Vector3.zero : whipVelocity, heavy ? 0f : 0.75f);
            return true;
        }

        public static bool TryApplyOilToEnemyCollider(Collider col, float durationSec = 1.6f)
        {
            if (col == null || ScrapGameManager.Instance == null) return false;
            ScrapEnemyUnit unit = col.GetComponentInParent<ScrapEnemyUnit>();
            if (unit == null || !unit.IsActive || ScrapCatalog.IsAlliedActor(unit.Kind)) return false;

            float effDur = ScrapCatalog.IsBossOrHeavyUnringoutable(unit.Kind) ? 0.5f : durationSec;
            unit.OilTimer = Mathf.Max(unit.OilTimer, effDur);
            return true;
        }

        public static bool TryApplyPaintToEnemyCollider(int casterSlot, Collider col, float durationSec = 5.5f, float damage = 4f)
        {
            ScrapGameManager mgr = ScrapGameManager.Instance;
            if (col == null || mgr == null) return false;
            ScrapEnemyUnit unit = col.GetComponentInParent<ScrapEnemyUnit>();
            if (unit == null || !unit.IsActive || ScrapCatalog.IsAlliedActor(unit.Kind)) return false;

            unit.PaintTimer = Mathf.Max(unit.PaintTimer, durationSec);
            if (damage > 0f)
                mgr.ApplyDirectItemHitToEnemy(casterSlot, unit, damage, Vector3.zero, 0f);
            return true;
        }

        public static void NotifyPlayerHotPotatoSelfDetonated(int playerSlot)
        {
            ScrapGameManager mgr = ScrapGameManager.Instance;
            if (mgr == null) return;
            mgr.Engine.DamagePlayer(playerSlot, 40f, -1);
        }

        public static void NotifyPlayerFellOffArena(int playerSlot)
        {
            ScrapGameManager mgr = ScrapGameManager.Instance;
            if (mgr == null) return;
            mgr.Engine.ApplyFallDamage(playerSlot);
        }

        public static bool TryGetAiNearestEnemyAndGoal(
            int slotIndex,
            Vector3 carPos,
            Vector3 carVel,
            bool hasItem,
            Vector3? nearestBoxPos,
            out Vector3 worldGoal,
            out Transform nearestEnemyTransform,
            out float nearestEnemyDist,
            out int enemiesWithinShockwave,
            out int enemiesWithinGravity)
        {
            worldGoal = Vector3.zero;
            nearestEnemyTransform = null;
            nearestEnemyDist = float.MaxValue;
            enemiesWithinShockwave = 0;
            enemiesWithinGravity = 0;
            ScrapGameManager mgr = ScrapGameManager.Instance;
            if (mgr == null) return false;
            return mgr.ComputeAiTeammateDecision(slotIndex, carPos, carVel, hasItem, nearestBoxPos,
                out worldGoal, out nearestEnemyTransform, out nearestEnemyDist,
                out enemiesWithinShockwave, out enemiesWithinGravity);
        }
    }
}
