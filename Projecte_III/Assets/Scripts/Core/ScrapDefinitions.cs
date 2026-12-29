using System;
using UnityEngine;

namespace MotorBrawl.Core
{
    /// <summary>
    /// F-187 / F-192: Core enums, immutable definitions, and difficulty/enemy tables for FERRALLA / SCRAP
    /// (1-4 player co-op PvE wave mode). Pure C#, zero scene dependencies.
    /// </summary>
    public enum ScrapPhase : byte
    {
        Boot = 0,
        Intro = 1,
        Combat = 2,
        WaveCleared = 3,
        Vote = 4,
        Shop = 5,
        WaveLost = 6,
        Victory = 7,
        Defeat = 8
    }

    public enum ScrapObjective : byte
    {
        Elimination = 0,
        Defense = 1,
        Survival = 2,
        Interception = 3,
        Escort = 4,
        Territory = 5,
        Hunt = 6,
        Boss = 7
    }

    public enum ScrapEnemyKind : byte
    {
        Rookie = 0,
        Sprinter = 1,
        Hunter = 2,
        Kamikaze = 3,
        Tank = 4,
        Mechanic = 5,
        Rammer = 6,
        Guardian = 7,
        Splitter = 8,
        Titan = 9,
        Mini = 10,
        Convoy = 11,
        Fugitive = 12,
        Boss = 13,
        EscortTruck = 14
    }

    public enum ScrapUpgrade : byte
    {
        Engine = 0,
        Acceleration = 1,
        Armor = 2,
        Mass = 3,
        Resistance = 4,
        Stability = 5,
        Turbo = 6,
        Regeneration = 7,
        Repair = 8,
        Destruction = 9,
        Lifesteal = 10
    }

    public enum ScrapCombo : byte
    {
        None = 0,
        Sandwich = 1,
        Pass = 2,
        Pinball = 3,
        Save = 4,
        Domino = 5,
        Revenge = 6
    }

    public enum ScrapDifficulty : byte
    {
        Normal = 0,
        Hard = 1,
        Expert = 2,
        Nightmare = 3,
        Endless = 4
    }

    public enum ScrapTargetPolicy : byte
    {
        NearestAny = 0,
        Reactor = 1,
        Player = 2,
        Support = 3,
        Path = 4
    }

    public readonly struct ScrapEnemyDef
    {
        public readonly ScrapEnemyKind Kind;
        public readonly float Hp;
        public readonly float Speed;
        public readonly float MassKg;
        public readonly float KnockbackTaken;
        public readonly float ContactDamage;
        public readonly float ReactorDamage;
        public readonly float AttackInterval;
        public readonly float Radius;
        public readonly int Scrap;
        public readonly ScrapTargetPolicy Policy;

        public ScrapEnemyDef(
            ScrapEnemyKind kind,
            float hp,
            float speed,
            float massKg,
            float knockbackTaken,
            float contactDamage,
            float reactorDamage,
            float attackInterval,
            float radius,
            int scrap,
            ScrapTargetPolicy policy)
        {
            Kind = kind;
            Hp = hp;
            Speed = speed;
            MassKg = massKg;
            KnockbackTaken = knockbackTaken;
            ContactDamage = contactDamage;
            ReactorDamage = reactorDamage;
            AttackInterval = attackInterval;
            Radius = radius;
            Scrap = scrap;
            Policy = policy;
        }
    }

    public readonly struct ScrapDifficultyDef
    {
        public readonly ScrapDifficulty Difficulty;
        public readonly int Retries; // -1 = unlimited
        public readonly float EnemyHpMult;
        public readonly float EnemyDamageMult;
        public readonly float EnemyCountMult;
        public readonly float SpecialSwapFraction;
        public readonly string LocalizationKey;

        public ScrapDifficultyDef(
            ScrapDifficulty difficulty,
            int retries,
            float enemyHpMult,
            float enemyDamageMult,
            float enemyCountMult,
            float specialSwapFraction,
            string localizationKey)
        {
            Difficulty = difficulty;
            Retries = retries;
            EnemyHpMult = enemyHpMult;
            EnemyDamageMult = enemyDamageMult;
            EnemyCountMult = enemyCountMult;
            SpecialSwapFraction = specialSwapFraction;
            LocalizationKey = localizationKey;
        }
    }

    public static class ScrapCatalog
    {
        public const float BaseEnemyHpUnit = 60f;
        public const float BasePlayerMaxHp = 100f;
        public const float BaseReactorMaxHp = 1500f;
        public const float ReactorExclusionRadius = 5.5f;
        public const float ReactorAttackReach = 4.6f;
        public const float SpawnGateRadius = 32.5f;
        public const int SpawnGateCount = 8;
        public const int DefaultMaxAliveEnemies = 24;
        public const int HardMaxAliveEnemies = 30;
        public const int EnemyPoolCapacity = 32;

        // Downed / rescue / fall constants
        public const float ReviveRadius = 3.6f;
        public const float ReviveDurationSec = 2.0f;
        public const float ReviveDrainMultiplier = 2.0f;
        public const float AutoRespawnDurationSec = 15.0f;
        public const float ReviveHpFraction = 0.50f;
        public const float AutoRespawnHpFraction = 0.35f;
        public const float FallDamageFraction = 0.35f;
        public const int ReviveBonusScrap = 15;
        public const float RetryReactorMinFraction = 0.30f;

        // Turbo (bound to Drift)
        public const float TurboDurationSec = 1.2f;
        public const float TurboBaseCooldownSec = 8.0f;
        public const float TurboSpeedMult = 1.45f;
        public const float TurboAccelMult = 1.60f;

        // Kamikaze blast
        public const float KamikazeWarnDistance = 8.0f;
        public const float KamikazeBlastRadius = 4.5f;
        public const float KamikazePlayerDamage = 32f;
        public const float KamikazeEnemySplashDamage = 60f;

        private static readonly ScrapEnemyDef[] EnemyDefs =
        {
            // Kind,                     HP,   Spd,  Mass,   KB,  CntD, RctD, Intv,  Rad, Scrp, Policy
            new ScrapEnemyDef(ScrapEnemyKind.Rookie,       60f,  9.6f,  600f, 1.00f, 12f,  10f, 1.05f, 0.9f,  4, ScrapTargetPolicy.NearestAny),
            new ScrapEnemyDef(ScrapEnemyKind.Sprinter,     36f, 15.2f,  400f, 1.20f,  9f,   8f, 0.90f, 0.8f,  5, ScrapTargetPolicy.Reactor),
            new ScrapEnemyDef(ScrapEnemyKind.Hunter,       90f, 12.6f,  700f, 0.90f, 18f,  10f, 1.05f, 1.0f,  7, ScrapTargetPolicy.Player),
            new ScrapEnemyDef(ScrapEnemyKind.Kamikaze,     30f, 11.8f,  400f, 1.20f, 28f, 165f, 0.45f, 0.8f,  5, ScrapTargetPolicy.Reactor),
            new ScrapEnemyDef(ScrapEnemyKind.Tank,        300f,  5.6f, 3000f, 0.35f, 26f,  38f, 1.45f, 1.6f, 18, ScrapTargetPolicy.Reactor),
            new ScrapEnemyDef(ScrapEnemyKind.Mechanic,    120f,  9.8f,  700f, 0.90f,  7f,   0f, 1.35f, 1.0f, 12, ScrapTargetPolicy.Support),
            new ScrapEnemyDef(ScrapEnemyKind.Rammer,      180f,  8.5f, 1400f, 0.60f, 38f,  65f, 1.75f, 1.2f, 14, ScrapTargetPolicy.Player),
            new ScrapEnemyDef(ScrapEnemyKind.Guardian,    240f,  7.2f, 1800f, 0.50f, 15f,  14f, 1.35f, 1.3f, 16, ScrapTargetPolicy.Support),
            new ScrapEnemyDef(ScrapEnemyKind.Splitter,    120f, 10.0f,  900f, 0.80f, 15f,  13f, 1.05f, 1.2f,  8, ScrapTargetPolicy.NearestAny),
            new ScrapEnemyDef(ScrapEnemyKind.Titan,       900f,  6.2f, 6000f, 0.10f, 20f,  32f, 2.60f, 2.4f, 80, ScrapTargetPolicy.Reactor),
            new ScrapEnemyDef(ScrapEnemyKind.Mini,         24f, 12.8f,  300f, 1.30f,  7f,   6f, 0.90f, 0.6f,  2, ScrapTargetPolicy.NearestAny),
            new ScrapEnemyDef(ScrapEnemyKind.Convoy,      360f,  4.6f, 3500f, 0.15f, 22f, 450f, 1.80f, 1.8f, 20, ScrapTargetPolicy.Path),
            new ScrapEnemyDef(ScrapEnemyKind.Fugitive,    420f, 15.5f,  900f, 0.50f, 12f,   0f, 1.40f, 1.0f, 60, ScrapTargetPolicy.Path),
            new ScrapEnemyDef(ScrapEnemyKind.Boss,       3600f,  6.6f, 9000f, 0.00f, 24f,  38f, 2.80f, 3.2f,200, ScrapTargetPolicy.Reactor),
            new ScrapEnemyDef(ScrapEnemyKind.EscortTruck, 600f,  2.2f, 4000f, 0.00f,  0f,   0f, 9.9f,  2.0f,  0, ScrapTargetPolicy.Path)
        };

        private static readonly ScrapDifficultyDef[] DifficultyDefs =
        {
            new ScrapDifficultyDef(ScrapDifficulty.Normal,     3, 1.45f, 1.65f, 1.32f, 0.25f, "scrap.difficulty.normal"),
            new ScrapDifficultyDef(ScrapDifficulty.Hard,       2, 1.68f, 1.90f, 1.42f, 0.40f, "scrap.difficulty.hard"),
            new ScrapDifficultyDef(ScrapDifficulty.Expert,     1, 1.92f, 2.15f, 1.52f, 0.55f, "scrap.difficulty.expert"),
            new ScrapDifficultyDef(ScrapDifficulty.Nightmare,  0, 2.25f, 2.50f, 1.62f, 0.70f, "scrap.difficulty.nightmare"),
            new ScrapDifficultyDef(ScrapDifficulty.Endless,    0, 1.48f, 1.68f, 1.35f, 0.40f, "scrap.difficulty.endless")
        };

        public static ScrapEnemyDef GetEnemy(ScrapEnemyKind kind)
        {
            int idx = Mathf.Clamp((int)kind, 0, EnemyDefs.Length - 1);
            return EnemyDefs[idx];
        }

        public static ScrapDifficultyDef GetDifficulty(ScrapDifficulty difficulty)
        {
            int idx = Mathf.Clamp((int)difficulty, 0, DifficultyDefs.Length - 1);
            return DifficultyDefs[idx];
        }

        public static bool IsBossOrHeavyUnringoutable(ScrapEnemyKind kind)
        {
            return kind == ScrapEnemyKind.Titan || kind == ScrapEnemyKind.Boss || kind == ScrapEnemyKind.EscortTruck;
        }

        public static bool IsAlliedActor(ScrapEnemyKind kind)
        {
            return kind == ScrapEnemyKind.EscortTruck;
        }

        public static float GetTeamCountScale(int teamSize)
        {
            int n = Mathf.Clamp(teamSize, 1, 4);
            if (n == 1) return 0.85f;
            if (n == 3) return 1.25f;
            if (n >= 4) return 1.50f;
            return 1.00f;
        }

        public static float GetTeamHpScale(int teamSize)
        {
            int n = Mathf.Clamp(teamSize, 1, 4);
            if (n == 1) return 0.90f;
            if (n == 3) return 1.15f;
            if (n >= 4) return 1.30f;
            return 1.00f;
        }

        /// <summary>
        /// F-218: Smooth early-wave ramp so Wave 1 (zero Shop upgrades, 100 HP) is fair and approachable
        /// while Wave 3+ delivers full F-217 Normal+ challenge once players have upgrades.
        /// </summary>
        public static float GetEarlyWaveDamageRamp(int wave1Based)
        {
            if (wave1Based <= 1) return 0.55f;
            if (wave1Based == 2) return 0.80f;
            return 1.00f;
        }

        public static float GetEarlyWaveHpRamp(int wave1Based)
        {
            if (wave1Based <= 1) return 0.78f;
            if (wave1Based == 2) return 0.90f;
            return 1.00f;
        }

        public static float ComputeScaledEnemyHp(ScrapEnemyKind kind, int wave1Based, int teamSize, ScrapDifficulty difficulty)
        {
            ScrapEnemyDef def = GetEnemy(kind);
            if (IsAlliedActor(kind)) return def.Hp;
            ScrapDifficultyDef diff = GetDifficulty(difficulty);
            float waveMult = (1f + 0.12f * Mathf.Max(0, wave1Based - 1)) * GetEarlyWaveHpRamp(wave1Based);
            // F-231: Keep Titan & Boss challenging multi-phase fights without turning into 10,800 HP unkillable walls!
            float bossBalanceMult = kind == ScrapEnemyKind.Boss ? 0.36f
                : (kind == ScrapEnemyKind.Titan ? 0.58f : 1.00f);
            return Mathf.Round(def.Hp * bossBalanceMult * GetTeamHpScale(teamSize) * diff.EnemyHpMult * waveMult);
        }

        public static float ComputeScaledEnemyDamage(float baseDamage, int wave1Based, ScrapDifficulty difficulty)
        {
            ScrapDifficultyDef diff = GetDifficulty(difficulty);
            float waveMult = (1f + 0.11f * Mathf.Max(0, wave1Based - 1)) * GetEarlyWaveDamageRamp(wave1Based);
            return baseDamage * diff.EnemyDamageMult * waveMult;
        }

        /// <summary>
        /// F-217 / F-218: Difficulty &amp; wave-scaled enemy movement pace — gentler on Wave 1, full pace from Wave 3+.
        /// </summary>
        public static float GetEnemySpeedScale(int wave1Based, ScrapDifficulty difficulty)
        {
            float baseMult;
            switch (difficulty)
            {
                case ScrapDifficulty.Hard: baseMult = 1.14f; break;
                case ScrapDifficulty.Expert: baseMult = 1.20f; break;
                case ScrapDifficulty.Nightmare: baseMult = 1.26f; break;
                case ScrapDifficulty.Endless: baseMult = 1.10f; break;
                default: baseMult = 1.08f; break;
            }
            float earlyScale = wave1Based <= 1 ? 0.92f : (wave1Based == 2 ? 0.97f : 1.00f);
            float waveBonus = Mathf.Min(0.15f, 0.015f * Mathf.Max(0, wave1Based - 1));
            return (baseMult + waveBonus) * earlyScale;
        }

        public static Vector3 GetSpawnGatePosition(int gateIndex, Vector3 arenaCenter, float y = 1.0f)
        {
            int g = ((gateIndex % SpawnGateCount) + SpawnGateCount) % SpawnGateCount;
            float deg = 22.5f + g * 45f;
            float rad = deg * Mathf.Deg2Rad;
            return new Vector3(
                arenaCenter.x + Mathf.Cos(rad) * SpawnGateRadius,
                arenaCenter.y + y,
                arenaCenter.z + Mathf.Sin(rad) * SpawnGateRadius);
        }

        public static string GetObjectiveKey(ScrapObjective obj)
        {
            switch (obj)
            {
                case ScrapObjective.Defense: return "scrap.objective.defense";
                case ScrapObjective.Survival: return "scrap.objective.survival";
                case ScrapObjective.Interception: return "scrap.objective.interception";
                case ScrapObjective.Escort: return "scrap.objective.escort";
                case ScrapObjective.Territory: return "scrap.objective.territory";
                case ScrapObjective.Hunt: return "scrap.objective.hunt";
                case ScrapObjective.Boss: return "scrap.objective.boss";
                default: return "scrap.objective.elimination";
            }
        }

        /// <summary>
        /// F-208: Formats wave counter as "WAVE 3 / 10" in finite runs or "WAVE 3 / ∞" in Endless mode (totalWaves &lt;= 0).
        /// </summary>
        public static string FormatWaveLabel(string waveFormat, int wave, int totalWaves)
        {
            string fmt = string.IsNullOrEmpty(waveFormat) ? "WAVE {0} / {1}" : waveFormat;
            return totalWaves <= 0
                ? string.Format(fmt, wave, "\u221E")
                : string.Format(fmt, wave, totalWaves);
        }

        /// <summary>
        /// F-212: Exact count of completed/survived waves shown prominently on SCRAP Victory &amp; Defeat screens.
        /// Winning on wave W means all W waves were cleared; falling on wave W means W - 1 waves were survived.
        /// </summary>
        public static int ComputeWavesSurvived(bool victory, int waveReached)
        {
            return victory ? Mathf.Max(1, waveReached) : Mathf.Max(0, waveReached - 1);
        }

        public static string GetEnemyNameKey(ScrapEnemyKind kind)
        {
            switch (kind)
            {
                case ScrapEnemyKind.Sprinter: return "scrap.enemy.sprinter";
                case ScrapEnemyKind.Hunter: return "scrap.enemy.hunter";
                case ScrapEnemyKind.Kamikaze: return "scrap.enemy.kamikaze";
                case ScrapEnemyKind.Tank: return "scrap.enemy.tank";
                case ScrapEnemyKind.Mechanic: return "scrap.enemy.mechanic";
                case ScrapEnemyKind.Rammer: return "scrap.enemy.rammer";
                case ScrapEnemyKind.Guardian: return "scrap.enemy.guardian";
                case ScrapEnemyKind.Splitter: return "scrap.enemy.splitter";
                case ScrapEnemyKind.Titan: return "scrap.enemy.titan";
                case ScrapEnemyKind.Convoy: return "scrap.enemy.convoy";
                case ScrapEnemyKind.Fugitive: return "scrap.enemy.fugitive";
                case ScrapEnemyKind.Mini: return "scrap.enemy.mini";
                case ScrapEnemyKind.EscortTruck: return "scrap.enemy.escort_truck";
                case ScrapEnemyKind.Boss: return "scrap.enemy.boss";
                default: return "scrap.enemy.rookie";
            }
        }
    }
}
