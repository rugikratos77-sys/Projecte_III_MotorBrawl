using System;
using System.Collections.Generic;
using UnityEngine;

namespace MotorBrawl.Core
{
    public struct ScrapHitRecord
    {
        public int PlayerSlot;
        public float TimeSec;
        public Vector3 Direction; // normalized horizontal direction of impact
        public bool WasLaunch;
    }

    public struct ScrapComboHitResult
    {
        public ScrapCombo PrimaryCombo;
        public float DamageMultiplier;     // Highest combo multiplier (never stacked: Sandwich 3x, Pass 2x, else 1x)
        public bool TriggerPinballBlast;   // 6m radius 80 damage AoE explosion!
        public bool TriggerSaveBonus;      // +10 scrap to every player once per enemy!
        public float RageGain;
        public string DetailSuffix;
    }

    public struct ScrapDominoResult
    {
        public bool Triggered;
        public int ChainCount;
        public float ScrapMultiplier; // 1 + 0.25*(n-1), max 2.5x
        public float RageGain;        // 3 per link, max 12
    }

    /// <summary>
    /// F-187 (M2): Pure deterministic tracker for all 6 physical co-op combos:
    /// Sandwich (3x), Pass/Alley-Oop (2x), Pinball (AoE blast, 2P-compatible), Save (+10 team scrap),
    /// Domino (chain scrap mult), and Revenge (-6s downed ally respawn).
    /// </summary>
    public sealed class ScrapComboTracker
    {
        public const float SandwichWindowSec = 0.60f;
        public const float SandwichMinOppositeDot = -0.50f; // >= 120 deg apart
        public const float SandwichDamageMult = 3.0f;
        public const float SandwichRage = 8f;

        public const float PassWindowSec = 1.50f;
        public const float PassDamageMult = 2.0f;
        public const float PassRage = 6f;

        public const float PinballWindowSec = 4.00f;
        public const float PinballBlastRadius = 6.0f;
        public const float PinballBlastDamage = 80f;
        public const float PinballRage = 12f;

        public const float SaveReactorDistance = 12.0f;
        public const float SaveTurnAwayAngleDeg = 60.0f;
        public const int SaveBonusScrap = 10;
        public const float SaveRage = 8f;

        public const float DominoWindowSec = 2.00f;
        public const float DominoMaxScrapMult = 2.50f;
        public const float DominoRagePerLink = 3f;
        public const float DominoMaxRage = 12f;

        public const float RevengeRespawnReductionSec = 6.0f;
        public const float RevengeMinRemainingSec = 1.0f;
        public const float RevengeRage = 10f;

        private sealed class EnemyHitHistory
        {
            public readonly ScrapHitRecord[] Ring = new ScrapHitRecord[4];
            public int Count;
            public bool SaveAwarded;
            public float LastPinballTime = -99f;
        }

        private readonly Dictionary<int, EnemyHitHistory> _histories = new Dictionary<int, EnemyHitHistory>(32);
        private float _lastDominoKillTime = -99f;
        private int _dominoChainCount;

        public void Reset()
        {
            _histories.Clear();
            _lastDominoKillTime = -99f;
            _dominoChainCount = 0;
        }

        public void ForgetEnemy(int enemyId)
        {
            _histories.Remove(enemyId);
        }

        /// <summary>
        /// Evaluates Sandwich, Pass, Pinball, and Save upon a player hit against an enemy.
        /// Damage multipliers NEVER stack (takes the highest: Sandwich 3x > Pass 2x > 1x).
        /// </summary>
        public ScrapComboHitResult RecordPlayerHit(
            int enemyId,
            int playerSlot,
            float nowSec,
            Vector3 hitDirection,
            bool enemyAirborneOrStunned,
            bool thisHitLaunches,
            int teamSize,
            bool enemyThreateningReactor,
            Vector3 enemyPos,
            Vector3 arenaCenter)
        {
            var result = new ScrapComboHitResult
            {
                PrimaryCombo = ScrapCombo.None,
                DamageMultiplier = 1.0f,
                DetailSuffix = string.Empty
            };

            if (playerSlot < 0 || playerSlot >= ScrapMatchEngine.MaxPlayers)
                return result;

            Vector3 dir = new Vector3(hitDirection.x, 0f, hitDirection.z);
            if (dir.sqrMagnitude < 0.0001f) dir = Vector3.forward;
            else dir.Normalize();

            if (!_histories.TryGetValue(enemyId, out EnemyHitHistory hist))
            {
                hist = new EnemyHitHistory();
                _histories[enemyId] = hist;
            }

            // 1. Check SANDWICH (2 different players within 0.60s, directions >= 120 deg apart: dot <= -0.5)
            bool sandwich = false;
            for (int i = 0; i < hist.Count; i++)
            {
                ScrapHitRecord prev = hist.Ring[i];
                if (prev.PlayerSlot == playerSlot) continue;
                if ((nowSec - prev.TimeSec) <= SandwichWindowSec && Vector3.Dot(prev.Direction, dir) <= SandwichMinOppositeDot)
                {
                    sandwich = true;
                    break;
                }
            }

            // 2. Check PASS / ALLEY-OOP (different player hits airborne/stunned enemy within 1.5s of ally's launch)
            bool pass = false;
            if (enemyAirborneOrStunned)
            {
                for (int i = 0; i < hist.Count; i++)
                {
                    ScrapHitRecord prev = hist.Ring[i];
                    if (prev.PlayerSlot == playerSlot) continue;
                    if (prev.WasLaunch && (nowSec - prev.TimeSec) <= PassWindowSec)
                    {
                        pass = true;
                        break;
                    }
                }
            }

            // Push current hit into 4-entry FIFO ring buffer
            if (hist.Count < 4)
            {
                hist.Ring[hist.Count++] = new ScrapHitRecord
                {
                    PlayerSlot = playerSlot,
                    TimeSec = nowSec,
                    Direction = dir,
                    WasLaunch = thisHitLaunches
                };
            }
            else
            {
                hist.Ring[0] = hist.Ring[1];
                hist.Ring[1] = hist.Ring[2];
                hist.Ring[2] = hist.Ring[3];
                hist.Ring[3] = new ScrapHitRecord
                {
                    PlayerSlot = playerSlot,
                    TimeSec = nowSec,
                    Direction = dir,
                    WasLaunch = thisHitLaunches
                };
            }

            // 3. Check PINBALL: 3 sequential hits within 4.0s from min(3, teamSize) distinct players, never twice in a row by same player!
            bool pinball = false;
            int requiredDistinct = Mathf.Clamp(teamSize, 2, 3);
            if (hist.Count >= 3 && (nowSec - hist.LastPinballTime) >= 1.5f)
            {
                ScrapHitRecord h0 = hist.Ring[hist.Count - 3];
                ScrapHitRecord h1 = hist.Ring[hist.Count - 2];
                ScrapHitRecord h2 = hist.Ring[hist.Count - 1];
                bool inWindow = (h2.TimeSec - h0.TimeSec) <= PinballWindowSec;
                bool noConsecutiveSame = (h0.PlayerSlot != h1.PlayerSlot) && (h1.PlayerSlot != h2.PlayerSlot);
                int distinct = 1;
                if (h1.PlayerSlot != h0.PlayerSlot) distinct++;
                if (h2.PlayerSlot != h0.PlayerSlot && h2.PlayerSlot != h1.PlayerSlot) distinct++;
                if (inWindow && noConsecutiveSame && distinct >= requiredDistinct)
                {
                    pinball = true;
                    hist.LastPinballTime = nowSec;
                }
            }

            // 4. Check SAVE: enemy within 12m threatening Reactor knocked > 60 deg away from Reactor!
            bool save = false;
            if (!hist.SaveAwarded && enemyThreateningReactor)
            {
                float distToReactor = DerbyArenaEngine.DistanceFromCenterXZ(enemyPos, arenaCenter);
                Vector3 toReactor = arenaCenter - enemyPos;
                toReactor.y = 0f;
                if (distToReactor <= SaveReactorDistance && toReactor.sqrMagnitude > 0.01f)
                {
                    float angleAway = Vector3.Angle(toReactor.normalized, dir);
                    if (angleAway >= SaveTurnAwayAngleDeg)
                    {
                        save = true;
                        hist.SaveAwarded = true;
                    }
                }
            }

            // Resolve highest damage multiplier (NEVER stack!)
            if (sandwich)
            {
                result.PrimaryCombo = ScrapCombo.Sandwich;
                result.DamageMultiplier = SandwichDamageMult;
                result.RageGain += SandwichRage;
                result.DetailSuffix = "x3";
            }
            else if (pass)
            {
                result.PrimaryCombo = ScrapCombo.Pass;
                result.DamageMultiplier = PassDamageMult;
                result.RageGain += PassRage;
                result.DetailSuffix = "x2";
            }

            if (pinball)
            {
                result.TriggerPinballBlast = true;
                result.RageGain += PinballRage;
                if (result.PrimaryCombo == ScrapCombo.None)
                {
                    result.PrimaryCombo = ScrapCombo.Pinball;
                    result.DetailSuffix = "BOOM!";
                }
            }

            if (save)
            {
                result.TriggerSaveBonus = true;
                result.RageGain += SaveRage;
                if (result.PrimaryCombo == ScrapCombo.None)
                {
                    result.PrimaryCombo = ScrapCombo.Save;
                    result.DetailSuffix = $"+{SaveBonusScrap}";
                }
            }

            return result;
        }

        /// <summary>
        /// Checks Save bonus when killing an enemy right next to the Reactor (< 12m) if not already awarded.
        /// </summary>
        public bool TryAwardSaveOnKill(int enemyId, bool wasThreateningReactor, Vector3 enemyPos, Vector3 arenaCenter)
        {
            if (!wasThreateningReactor) return false;
            if (DerbyArenaEngine.DistanceFromCenterXZ(enemyPos, arenaCenter) > SaveReactorDistance) return false;
            if (_histories.TryGetValue(enemyId, out EnemyHitHistory hist) && hist.SaveAwarded) return false;

            if (hist != null) hist.SaveAwarded = true;
            return true;
        }

        /// <summary>
        /// Records a kill caused by an explosion or launched enemy collision for Domino chain multipliers.
        /// </summary>
        public ScrapDominoResult RecordChainKill(float nowSec, bool causedByChainOrExplosion)
        {
            if (!causedByChainOrExplosion)
                return default;

            if ((nowSec - _lastDominoKillTime) <= DominoWindowSec)
                _dominoChainCount++;
            else
                _dominoChainCount = 1;

            _lastDominoKillTime = nowSec;
            if (_dominoChainCount < 2)
                return default;

            float mult = Mathf.Min(DominoMaxScrapMult, 1.0f + 0.25f * (_dominoChainCount - 1));
            float rage = Mathf.Min(DominoMaxRage, DominoRagePerLink * (_dominoChainCount - 1));
            return new ScrapDominoResult
            {
                Triggered = true,
                ChainCount = _dominoChainCount,
                ScrapMultiplier = mult,
                RageGain = rage
            };
        }
    }
}
