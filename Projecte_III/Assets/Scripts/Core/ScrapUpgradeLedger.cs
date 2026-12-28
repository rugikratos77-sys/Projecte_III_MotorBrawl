using System;
using UnityEngine;

namespace MotorBrawl.Core
{
    public readonly struct ScrapUpgradeDef
    {
        public readonly ScrapUpgrade Upgrade;
        public readonly int MaxLevel;
        public readonly int BaseCost;
        public readonly float PerLevelDelta;
        public readonly bool IsReduction;
        public readonly string LocalizationKey;

        public ScrapUpgradeDef(
            ScrapUpgrade upgrade,
            int maxLevel,
            int baseCost,
            float perLevelDelta,
            bool isReduction,
            string localizationKey)
        {
            Upgrade = upgrade;
            MaxLevel = maxLevel;
            BaseCost = baseCost;
            PerLevelDelta = perLevelDelta;
            IsReduction = isReduction;
            LocalizationKey = localizationKey;
        }
    }

    public struct ScrapPlayerEffectiveStats
    {
        public float SpeedMult;         // 1 + 0.08 * Engine
        public float AccelMult;         // 1 + 0.12 * Acceleration
        public float MaxHpMult;         // 1 + 0.20 * Armor
        public float ImpactForceMult;   // 1 + 0.15 * Mass
        public float DamageTakenMult;   // 1 - 0.10 * Resistance
        public float KnockbackTakenMult;// 1 - 0.15 * Stability
        public float TurboCooldownMult; // 1 - 0.10 * Turbo
        public float RegenPctPerSec;    // 0.01 * Regeneration (after 4.5s without taking damage)
        public float ReviveSpeedMult;   // 1 + 0.25 * Repair
        public float RamDamageMult;     // 1 + 0.15 * Destruction
        public float LifestealPct;      // 0.03 * Lifesteal (steals % of damage dealt as HP)

        public static ScrapPlayerEffectiveStats Default => new ScrapPlayerEffectiveStats
        {
            SpeedMult = 1f,
            AccelMult = 1f,
            MaxHpMult = 1f,
            ImpactForceMult = 1f,
            DamageTakenMult = 1f,
            KnockbackTakenMult = 1f,
            TurboCooldownMult = 1f,
            RegenPctPerSec = 0f,
            ReviveSpeedMult = 1f,
            RamDamageMult = 1f,
            LifestealPct = 0f
        };
    }

    /// <summary>
    /// F-187 (M2): Pure deterministic per-player upgrade ledger with exact paid-price storage,
    /// Shop-only single-level and full refunds, additive stat computation, and wave-start snapshots.
    /// </summary>
    public sealed class ScrapUpgradeLedger
    {
        public const int UpgradeCount = 11;
        public const int MaxUpgradeLevel = 5;
        public const int ReactorRepairCost = 10;
        public const float ReactorRepairHp = 40f;
        public const int CarHealCost = 15;
        public const float CarHealFraction = 0.50f;

        private static readonly float[] LevelPriceMult = { 1.0f, 1.5f, 2.2f, 3.0f, 4.0f };

        private static readonly ScrapUpgradeDef[] Defs =
        {
            new ScrapUpgradeDef(ScrapUpgrade.Engine,       5, 30, 0.08f,  false, "scrap.upgrade.engine"),
            new ScrapUpgradeDef(ScrapUpgrade.Acceleration, 5, 25, 0.12f,  false, "scrap.upgrade.acceleration"),
            new ScrapUpgradeDef(ScrapUpgrade.Armor,        5, 35, 0.20f,  false, "scrap.upgrade.armor"),
            new ScrapUpgradeDef(ScrapUpgrade.Mass,         5, 30, 0.15f,  false, "scrap.upgrade.mass"),
            new ScrapUpgradeDef(ScrapUpgrade.Resistance,   4, 40, 0.10f,  true,  "scrap.upgrade.resistance"),
            new ScrapUpgradeDef(ScrapUpgrade.Stability,    5, 25, 0.15f,  true,  "scrap.upgrade.stability"),
            new ScrapUpgradeDef(ScrapUpgrade.Turbo,        5, 25, 0.10f,  true,  "scrap.upgrade.turbo"),
            new ScrapUpgradeDef(ScrapUpgrade.Regeneration, 3, 65, 0.01f,  false, "scrap.upgrade.regeneration"),
            new ScrapUpgradeDef(ScrapUpgrade.Repair,       3, 25, 0.25f,  false, "scrap.upgrade.repair"),
            new ScrapUpgradeDef(ScrapUpgrade.Destruction,  5, 40, 0.15f,  false, "scrap.upgrade.destruction"),
            new ScrapUpgradeDef(ScrapUpgrade.Lifesteal,    3, 55, 0.03f,  false, "scrap.upgrade.lifesteal")
        };

        // Bot shopping priority order per Section 2.8
        public static readonly ScrapUpgrade[] AiBuyOrder =
        {
            ScrapUpgrade.Destruction,
            ScrapUpgrade.Lifesteal,
            ScrapUpgrade.Armor,
            ScrapUpgrade.Engine,
            ScrapUpgrade.Mass,
            ScrapUpgrade.Resistance,
            ScrapUpgrade.Acceleration,
            ScrapUpgrade.Turbo,
            ScrapUpgrade.Stability,
            ScrapUpgrade.Repair,
            ScrapUpgrade.Regeneration
        };

        private readonly int[,] _levels = new int[ScrapMatchEngine.MaxPlayers, UpgradeCount];
        private readonly int[,,] _paidPrices = new int[ScrapMatchEngine.MaxPlayers, UpgradeCount, MaxUpgradeLevel];
        private readonly int[,] _snapshotLevels = new int[ScrapMatchEngine.MaxPlayers, UpgradeCount];
        private readonly int[,,] _snapshotPaid = new int[ScrapMatchEngine.MaxPlayers, UpgradeCount, MaxUpgradeLevel];

        public static ScrapUpgradeDef GetDef(ScrapUpgrade upgrade)
        {
            int idx = Mathf.Clamp((int)upgrade, 0, Defs.Length - 1);
            return Defs[idx];
        }

        public static int LevelCost(int baseCost, int level1Based)
        {
            int idx = Mathf.Clamp(level1Based - 1, 0, LevelPriceMult.Length - 1);
            return Mathf.RoundToInt(baseCost * LevelPriceMult[idx]);
        }

        public void ResetAll()
        {
            Array.Clear(_levels, 0, _levels.Length);
            Array.Clear(_paidPrices, 0, _paidPrices.Length);
            Array.Clear(_snapshotLevels, 0, _snapshotLevels.Length);
            Array.Clear(_snapshotPaid, 0, _snapshotPaid.Length);
        }

        public void CaptureWaveSnapshot()
        {
            Array.Copy(_levels, _snapshotLevels, _levels.Length);
            Array.Copy(_paidPrices, _snapshotPaid, _paidPrices.Length);
        }

        public void RestoreWaveSnapshot()
        {
            Array.Copy(_snapshotLevels, _levels, _levels.Length);
            Array.Copy(_snapshotPaid, _paidPrices, _paidPrices.Length);
        }

        public int GetLevel(int slot, ScrapUpgrade upgrade)
        {
            if (slot < 0 || slot >= ScrapMatchEngine.MaxPlayers) return 0;
            return _levels[slot, (int)upgrade];
        }

        public int GetNextLevelCost(int slot, ScrapUpgrade upgrade)
        {
            ScrapUpgradeDef def = GetDef(upgrade);
            int cur = GetLevel(slot, upgrade);
            if (cur >= def.MaxLevel) return 0;
            return LevelCost(def.BaseCost, cur + 1);
        }

        public bool CanRefund(int slot, ScrapUpgrade upgrade, ScrapPhase phase)
        {
            return phase == ScrapPhase.Shop && GetLevel(slot, upgrade) > 0;
        }

        public bool TryBuy(int slot, ScrapUpgrade upgrade, ScrapPhase phase, ref int walletScrap, out int spent)
        {
            spent = 0;
            if (phase != ScrapPhase.Shop) return false;
            if (slot < 0 || slot >= ScrapMatchEngine.MaxPlayers) return false;

            ScrapUpgradeDef def = GetDef(upgrade);
            int u = (int)upgrade;
            int cur = _levels[slot, u];
            if (cur >= def.MaxLevel) return false;

            int cost = LevelCost(def.BaseCost, cur + 1);
            if (walletScrap < cost) return false;

            walletScrap -= cost;
            _paidPrices[slot, u, cur] = cost;
            _levels[slot, u] = cur + 1;
            spent = cost;
            return true;
        }

        public bool TryRefundOne(int slot, ScrapUpgrade upgrade, ScrapPhase phase, ref int walletScrap, out int refunded)
        {
            refunded = 0;
            if (phase != ScrapPhase.Shop) return false;
            if (slot < 0 || slot >= ScrapMatchEngine.MaxPlayers) return false;

            int u = (int)upgrade;
            int cur = _levels[slot, u];
            if (cur <= 0) return false;

            int idx = cur - 1;
            int paid = _paidPrices[slot, u, idx];
            _paidPrices[slot, u, idx] = 0;
            _levels[slot, u] = idx;
            walletScrap += paid;
            refunded = paid;
            return true;
        }

        public int RefundAll(int slot, ScrapPhase phase, ref int walletScrap)
        {
            if (phase != ScrapPhase.Shop) return 0;
            if (slot < 0 || slot >= ScrapMatchEngine.MaxPlayers) return 0;

            int total = 0;
            for (int u = 0; u < UpgradeCount; u++)
            {
                while (_levels[slot, u] > 0)
                {
                    int idx = _levels[slot, u] - 1;
                    total += _paidPrices[slot, u, idx];
                    _paidPrices[slot, u, idx] = 0;
                    _levels[slot, u] = idx;
                }
            }
            walletScrap += total;
            return total;
        }

        public ScrapPlayerEffectiveStats GetEffectiveStats(int slot)
        {
            if (slot < 0 || slot >= ScrapMatchEngine.MaxPlayers)
                return ScrapPlayerEffectiveStats.Default;

            return new ScrapPlayerEffectiveStats
            {
                SpeedMult = 1f + Defs[(int)ScrapUpgrade.Engine].PerLevelDelta * _levels[slot, (int)ScrapUpgrade.Engine],
                AccelMult = 1f + Defs[(int)ScrapUpgrade.Acceleration].PerLevelDelta * _levels[slot, (int)ScrapUpgrade.Acceleration],
                MaxHpMult = 1f + Defs[(int)ScrapUpgrade.Armor].PerLevelDelta * _levels[slot, (int)ScrapUpgrade.Armor],
                ImpactForceMult = 1f + Defs[(int)ScrapUpgrade.Mass].PerLevelDelta * _levels[slot, (int)ScrapUpgrade.Mass],
                DamageTakenMult = Mathf.Max(0.25f, 1f - Defs[(int)ScrapUpgrade.Resistance].PerLevelDelta * _levels[slot, (int)ScrapUpgrade.Resistance]),
                KnockbackTakenMult = Mathf.Max(0.10f, 1f - Defs[(int)ScrapUpgrade.Stability].PerLevelDelta * _levels[slot, (int)ScrapUpgrade.Stability]),
                TurboCooldownMult = Mathf.Max(0.30f, 1f - Defs[(int)ScrapUpgrade.Turbo].PerLevelDelta * _levels[slot, (int)ScrapUpgrade.Turbo]),
                RegenPctPerSec = Defs[(int)ScrapUpgrade.Regeneration].PerLevelDelta * _levels[slot, (int)ScrapUpgrade.Regeneration],
                ReviveSpeedMult = 1f + Defs[(int)ScrapUpgrade.Repair].PerLevelDelta * _levels[slot, (int)ScrapUpgrade.Repair],
                RamDamageMult = 1f + Defs[(int)ScrapUpgrade.Destruction].PerLevelDelta * _levels[slot, (int)ScrapUpgrade.Destruction],
                LifestealPct = Defs[(int)ScrapUpgrade.Lifesteal].PerLevelDelta * _levels[slot, (int)ScrapUpgrade.Lifesteal]
            };
        }

        public string FormatEffectLabel(int slot, ScrapUpgrade upgrade)
        {
            ScrapUpgradeDef def = GetDef(upgrade);
            int lvl = GetLevel(slot, upgrade);
            float pctVal = def.PerLevelDelta * lvl * 100f;
            if (upgrade == ScrapUpgrade.Regeneration)
                return $"+{pctVal:0.#}%/s";
            int pct = Mathf.RoundToInt(pctVal);
            return def.IsReduction ? $"-{pct}%" : $"+{pct}%";
        }

        // Exact compact bit widths (maxLevel <= 3 uses 2 bits; maxLevel 4..5 uses 3 bits) -> 30 bits total inside uint32!
        private static int BitWidthForUpgrade(int u) => Defs[u].MaxLevel <= 3 ? 2 : 3;

        public uint PackLevelsForNetwork(int slot)
        {
            if (slot < 0 || slot >= ScrapMatchEngine.MaxPlayers) return 0u;
            uint bits = 0u;
            int shift = 0;
            for (int u = 0; u < UpgradeCount; u++)
            {
                int w = BitWidthForUpgrade(u);
                uint mask = (1u << w) - 1u;
                bits |= ((uint)_levels[slot, u] & mask) << shift;
                shift += w;
            }
            return bits;
        }

        public void UnpackLevelsFromNetwork(int slot, uint bits)
        {
            if (slot < 0 || slot >= ScrapMatchEngine.MaxPlayers) return;
            int shift = 0;
            for (int u = 0; u < UpgradeCount; u++)
            {
                int w = BitWidthForUpgrade(u);
                uint mask = (1u << w) - 1u;
                int max = Defs[u].MaxLevel;
                _levels[slot, u] = Mathf.Clamp((int)((bits >> shift) & mask), 0, max);
                shift += w;
            }
        }
    }
}
