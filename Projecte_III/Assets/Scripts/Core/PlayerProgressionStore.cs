using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MotorBrawl.Core
{
    public enum TrailId : byte
    {
        None = 0,
        TurboSparks = 1,
        BlazeFlame = 2,
        ToxicSlime = 3,
        CyberLightning = 4,
        StarlightConfetti = 5,
        RoyalPlasma = 6,
        RainbowNitro = 7
    }

    public enum UnderglowId : byte
    {
        None = 0,
        NeonCyan = 1,
        SunGold = 2,
        HotCrimson = 3,
        EmeraldPulse = 4,
        RoyalViolet = 5,
        ArcticFrost = 6,
        RainbowShift = 7
    }

    public enum TitleId : byte
    {
        RookieDriver = 0,
        BumperBrawler = 1,
        RingOutKing = 2,
        CrownThief = 3,
        SpeedDemon = 4,
        ScrapSurvivor = 5,
        ChaosMaster = 6,
        BossSlayer = 7,
        Unstoppable = 8,
        ArenaLegend = 9,
        GrandChampion = 10,
        MythicBrawler = 11
    }

    public enum MasteryModeId : byte
    {
        Deathmatch = 0,
        CrownRush = 1,
        RaceMode = 2,
        Scrap = 3,
        Tournament = 4
    }

    public enum CareerRankTier : byte
    {
        Rookie = 0,
        Brawler = 1,
        Contender = 2,
        Ace = 3,
        Champion = 4,
        Legend = 5,
        Mythic = 6
    }

    public enum ContractMetric : byte
    {
        MatchesPlayed = 0,
        Wins = 1,
        Eliminations = 2,
        CrownSteals = 3,
        RacePodiums = 4,
        ScrapWaves = 5,
        ScrapEnemies = 6,
        ItemsUsed = 7,
        ArenaMatches = 8
    }

    public sealed class TrailDefinition
    {
        public TrailId Id { get; }
        public string NameKey { get; }
        public string FallbackName { get; }
        public int UnlockLevel { get; }
        public int CoinCost { get; }
        public Color PrimaryColor { get; }
        public Color SecondaryColor { get; }

        public TrailDefinition(TrailId id, string nameKey, string fallbackName, int unlockLevel, int coinCost, Color primary, Color secondary)
        {
            Id = id;
            NameKey = nameKey;
            FallbackName = fallbackName;
            UnlockLevel = unlockLevel;
            CoinCost = coinCost;
            PrimaryColor = primary;
            SecondaryColor = secondary;
        }
    }

    public sealed class UnderglowDefinition
    {
        public UnderglowId Id { get; }
        public string NameKey { get; }
        public string FallbackName { get; }
        public int UnlockLevel { get; }
        public int CoinCost { get; }
        public Color GlowColor { get; }
        public bool IsRainbow { get; }

        public UnderglowDefinition(UnderglowId id, string nameKey, string fallbackName, int unlockLevel, int coinCost, Color glowColor, bool isRainbow = false)
        {
            Id = id;
            NameKey = nameKey;
            FallbackName = fallbackName;
            UnlockLevel = unlockLevel;
            CoinCost = coinCost;
            GlowColor = glowColor;
            IsRainbow = isRainbow;
        }
    }

    public sealed class TitleDefinition
    {
        public TitleId Id { get; }
        public string NameKey { get; }
        public string FallbackName { get; }
        public int UnlockLevel { get; }
        public int CoinCost { get; }
        public Color BannerColor { get; }
        public bool RequiresPrestige { get; }

        public TitleDefinition(TitleId id, string nameKey, string fallbackName, int unlockLevel, int coinCost, Color bannerColor, bool requiresPrestige = false)
        {
            Id = id;
            NameKey = nameKey;
            FallbackName = fallbackName;
            UnlockLevel = unlockLevel;
            CoinCost = coinCost;
            BannerColor = bannerColor;
            RequiresPrestige = requiresPrestige;
        }
    }

    public sealed class ContractTemplate
    {
        public int TemplateId { get; }
        public string TitleKey { get; }
        public string FallbackTitle { get; }
        public ContractMetric Metric { get; }
        public int Target { get; }
        public int RewardXp { get; }
        public int RewardCoins { get; }

        public ContractTemplate(int templateId, string titleKey, string fallbackTitle, ContractMetric metric, int target, int rewardXp, int rewardCoins)
        {
            TemplateId = templateId;
            TitleKey = titleKey;
            FallbackTitle = fallbackTitle;
            Metric = metric;
            Target = target;
            RewardXp = rewardXp;
            RewardCoins = rewardCoins;
        }
    }

    [Serializable]
    public class ActiveContractState
    {
        public int templateId;
        public int progress;
    }

    [Serializable]
    public class PlayerProgressionData
    {
        public int level = 1;
        public int xpInLevel;
        public int totalXpEarned;
        public int prestige;
        public int coins = 100;
        public int totalMatches;
        public int totalWins;
        public int currentWinStreak;
        public int bestWinStreak;
        public int totalEliminations;
        public int totalCrownSteals;
        public int totalScrapWaves;
        public int totalScrapEnemies;
        public int totalItemsUsed;
        public int contractsCompleted;
        public int nextContractSeed = 101;
        public string lastDailyWinDate = "";
        public int equippedTrail;
        public int equippedUnderglow;
        public int equippedTitle;
        public int[] modeMasteryXp = new int[5];
        public List<int> purchasedTrails = new List<int>();
        public List<int> purchasedUnderglows = new List<int>();
        public List<int> purchasedTitles = new List<int>();
        public List<ActiveContractState> activeContracts = new List<ActiveContractState>();
    }

    public struct MatchPerformanceReport
    {
        public MasteryModeId Mode;
        public bool IsArenaVariant;
        public bool IsOnline;
        public bool Won;
        public int Placement0To3; // 0 = 1st, 1 = 2nd, etc.
        public int Eliminations;
        public int CrownSteals;
        public int ScrapWavesCleared;
        public int ScrapEnemiesDefeated;
        public int ItemsUsed;
        public bool CampaignStageCleared;
    }

    public sealed class MatchRewardSummary
    {
        public int BaseXp;
        public int WinXp;
        public int PerformanceXp;
        public int StreakXp;
        public int DailyBonusXp;
        public int ContractXp;
        public int PrestigeBonusXp;
        public int TotalXp;
        public int TotalCoins;
        public int OldLevel;
        public int NewLevel;
        public int OldXpInLevel;
        public int NewXpInLevel;
        public int NewLevelXpRequired;
        public bool LeveledUp => NewLevel > OldLevel;
        public int NewWinStreak;
        public bool DailyBonusTriggered;
        public MasteryModeId Mode;
        public int OldMasteryRank;
        public int NewMasteryRank;
        public bool MasteryRankedUp => NewMasteryRank > OldMasteryRank;
        public readonly List<string> CompletedContractLabels = new List<string>();
        public readonly List<string> NewlyUnlockedLabels = new List<string>();
        public string NextUnlockHint = "";
        public int XpToNextLevel;
    }

    /// <summary>
    /// F-233: Deep, persistent MotorBrawl Career & Engagement Store (pure C#, zero scene dependencies).
    /// Powers Driver XP Levels (1..50+) & Prestige Stars, Brawl Coins, Unlockable Exhaust Trails,
    /// Car Underglows, Driver Titles, 3 Rotating Active Contracts, 5 Mode Mastery Tracks, Win Streaks,
    /// Daily First-Win Bonus, and Multiplayer Showcase metadata.
    /// </summary>
    public sealed class PlayerProgressionStore
    {
        public const int MaxLevelBeforePrestige = 50;
        public const int MaxMasteryRank = 10;
        public const int ActiveContractSlots = 3;
        public const int ContractRerollCost = 25;
        public const int PrestigeCoinBonus = 500;
        public const string DefaultSaveFileName = "motorbrawl_progression_v1.json";

        public static readonly TrailDefinition[] Trails =
        {
            new TrailDefinition(TrailId.None, "prog.trail.none", "Standard Exhaust", 1, 0, new Color(0.75f, 0.78f, 0.85f, 1f), Color.white),
            new TrailDefinition(TrailId.TurboSparks, "prog.trail.turbo_sparks", "Turbo Sparks", 2, 120, new Color(1.00f, 0.82f, 0.16f, 1f), new Color(1.00f, 0.52f, 0.10f, 1f)),
            new TrailDefinition(TrailId.BlazeFlame, "prog.trail.blaze_flame", "Blaze Flame", 4, 220, new Color(1.00f, 0.34f, 0.10f, 1f), new Color(1.00f, 0.84f, 0.18f, 1f)),
            new TrailDefinition(TrailId.ToxicSlime, "prog.trail.toxic_slime", "Acid Slime", 7, 320, new Color(0.28f, 0.96f, 0.24f, 1f), new Color(0.78f, 1.00f, 0.20f, 1f)),
            new TrailDefinition(TrailId.CyberLightning, "prog.trail.cyber_lightning", "Cyber Bolts", 10, 450, new Color(0.12f, 0.88f, 1.00f, 1f), new Color(0.45f, 0.62f, 1.00f, 1f)),
            new TrailDefinition(TrailId.StarlightConfetti, "prog.trail.starlight_confetti", "Party Confetti", 14, 550, new Color(1.00f, 0.30f, 0.68f, 1f), new Color(1.00f, 0.84f, 0.18f, 1f)),
            new TrailDefinition(TrailId.RoyalPlasma, "prog.trail.royal_plasma", "Royal Plasma", 18, 700, new Color(0.68f, 0.26f, 1.00f, 1f), new Color(1.00f, 0.36f, 0.82f, 1f)),
            new TrailDefinition(TrailId.RainbowNitro, "prog.trail.rainbow_nitro", "Rainbow Nitro", 25, 950, new Color(1.00f, 0.28f, 0.38f, 1f), new Color(0.20f, 0.92f, 0.98f, 1f))
        };

        public static readonly UnderglowDefinition[] Underglows =
        {
            new UnderglowDefinition(UnderglowId.None, "prog.glow.none", "No Underglow", 1, 0, new Color(0.55f, 0.60f, 0.72f, 1f)),
            new UnderglowDefinition(UnderglowId.NeonCyan, "prog.glow.neon_cyan", "Street Cyan", 3, 150, new Color(0.10f, 0.90f, 1.00f, 1f)),
            new UnderglowDefinition(UnderglowId.SunGold, "prog.glow.sun_gold", "Champion Gold", 6, 280, new Color(1.00f, 0.82f, 0.16f, 1f)),
            new UnderglowDefinition(UnderglowId.HotCrimson, "prog.glow.hot_crimson", "Inferno Red", 9, 380, new Color(0.98f, 0.20f, 0.24f, 1f)),
            new UnderglowDefinition(UnderglowId.EmeraldPulse, "prog.glow.emerald_pulse", "Radioactive Green", 12, 480, new Color(0.16f, 0.92f, 0.44f, 1f)),
            new UnderglowDefinition(UnderglowId.RoyalViolet, "prog.glow.royal_violet", "Royal Amethyst", 16, 620, new Color(0.68f, 0.30f, 1.00f, 1f)),
            new UnderglowDefinition(UnderglowId.ArcticFrost, "prog.glow.arctic_frost", "Arctic Crystal", 20, 780, new Color(0.66f, 0.94f, 1.00f, 1f)),
            new UnderglowDefinition(UnderglowId.RainbowShift, "prog.glow.rainbow_shift", "Chroma RGB", 30, 1200, new Color(1.00f, 0.42f, 0.82f, 1f), isRainbow: true)
        };

        public static readonly TitleDefinition[] Titles =
        {
            new TitleDefinition(TitleId.RookieDriver, "prog.title.rookie", "Rookie Driver", 1, 0, new Color(0.36f, 0.44f, 0.62f, 1f)),
            new TitleDefinition(TitleId.BumperBrawler, "prog.title.brawler", "Bumper Brawler", 2, 80, new Color(0.16f, 0.72f, 0.42f, 1f)),
            new TitleDefinition(TitleId.RingOutKing, "prog.title.ringout_king", "Ring-Out King", 5, 180, new Color(0.96f, 0.48f, 0.12f, 1f)),
            new TitleDefinition(TitleId.CrownThief, "prog.title.crown_thief", "Crown Thief", 8, 260, new Color(0.96f, 0.76f, 0.12f, 1f)),
            new TitleDefinition(TitleId.SpeedDemon, "prog.title.speed_demon", "Speed Demon", 11, 340, new Color(0.12f, 0.66f, 0.98f, 1f)),
            new TitleDefinition(TitleId.ScrapSurvivor, "prog.title.scrap_survivor", "Scrap Survivor", 14, 420, new Color(0.84f, 0.36f, 0.14f, 1f)),
            new TitleDefinition(TitleId.ChaosMaster, "prog.title.chaos_master", "Chaos Master", 18, 550, new Color(0.68f, 0.26f, 0.96f, 1f)),
            new TitleDefinition(TitleId.BossSlayer, "prog.title.boss_slayer", "Boss Slayer", 22, 680, new Color(0.92f, 0.20f, 0.28f, 1f)),
            new TitleDefinition(TitleId.Unstoppable, "prog.title.unstoppable", "Unstoppable", 26, 800, new Color(0.98f, 0.34f, 0.62f, 1f)),
            new TitleDefinition(TitleId.ArenaLegend, "prog.title.arena_legend", "Arena Legend", 35, 1100, new Color(0.98f, 0.72f, 0.10f, 1f)),
            new TitleDefinition(TitleId.GrandChampion, "prog.title.grand_champion", "Grand Champion", 45, 1500, new Color(0.14f, 0.86f, 0.94f, 1f)),
            new TitleDefinition(TitleId.MythicBrawler, "prog.title.mythic", "Mythic Brawler", 50, 0, new Color(0.94f, 0.16f, 0.24f, 1f), requiresPrestige: true)
        };

        public static readonly ContractTemplate[] ContractCatalog =
        {
            new ContractTemplate(1, "prog.contract.play_2", "Play {0} matches", ContractMetric.MatchesPlayed, 2, 160, 90),
            new ContractTemplate(2, "prog.contract.win_1", "Win {0} match in any mode", ContractMetric.Wins, 1, 220, 130),
            new ContractTemplate(3, "prog.contract.ko_3", "Score {0} knockouts", ContractMetric.Eliminations, 3, 210, 125),
            new ContractTemplate(4, "prog.contract.items_4", "Use {0} power-up items", ContractMetric.ItemsUsed, 4, 170, 100),
            new ContractTemplate(5, "prog.contract.arena_2", "Play {0} Arena matches", ContractMetric.ArenaMatches, 2, 180, 110),
            new ContractTemplate(6, "prog.contract.steal_2", "Steal the Crown {0} times", ContractMetric.CrownSteals, 2, 240, 145),
            new ContractTemplate(7, "prog.contract.race_podium", "Finish on the Race podium", ContractMetric.RacePodiums, 1, 220, 135),
            new ContractTemplate(8, "prog.contract.scrap_waves_3", "Clear {0} SCRAP co-op waves", ContractMetric.ScrapWaves, 3, 260, 160),
            new ContractTemplate(9, "prog.contract.scrap_kills_20", "Wreck {0} SCRAP enemies", ContractMetric.ScrapEnemies, 20, 240, 150),
            new ContractTemplate(10, "prog.contract.win_2", "Win {0} matches", ContractMetric.Wins, 2, 320, 190),
            new ContractTemplate(11, "prog.contract.ko_6", "Score {0} total knockouts", ContractMetric.Eliminations, 6, 300, 180),
            new ContractTemplate(12, "prog.contract.play_4", "Complete {0} matches", ContractMetric.MatchesPlayed, 4, 280, 165)
        };

        private static PlayerProgressionStore _shared;
        public static PlayerProgressionStore Shared
        {
            get
            {
                if (_shared == null)
                {
                    _shared = new PlayerProgressionStore(ResolveDefaultSavePath());
                    _shared.Load();
                }
                return _shared;
            }
        }

        private static string ResolveDefaultSavePath()
        {
            bool isAutomatedTest = Application.isBatchMode
                || GameObject.Find("Code-based tests runner") != null;
            if (isAutomatedTest)
            {
                return Path.Combine(
                    Path.GetTempPath(),
                    $"motorbrawl_progression_test_session_{System.Diagnostics.Process.GetCurrentProcess().Id}.json");
            }
            return Path.Combine(Application.persistentDataPath, DefaultSaveFileName);
        }

        public string SaveFilePath { get; }
        public PlayerProgressionData Data { get; private set; } = new PlayerProgressionData();
        public MatchRewardSummary LastMatchSummary { get; private set; }

        private readonly TrailId[] _sessionSlotTrails = new TrailId[4];
        private readonly UnderglowId[] _sessionSlotUnderglows = new UnderglowId[4];

        public event Action OnProgressionChanged;

        public PlayerProgressionStore(string saveFilePath)
        {
            SaveFilePath = saveFilePath;
            EnsureIntegrity();
        }

        public int Level => Mathf.Max(1, Data.level);
        public int Prestige => Mathf.Max(0, Data.prestige);
        public int Coins => Mathf.Max(0, Data.coins);
        public int XpRequiredForCurrentLevel => GetXpRequiredForLevel(Level);
        public float CurrentLevelProgress01 => Level >= MaxLevelBeforePrestige
            ? 1f
            : Mathf.Clamp01((float)Data.xpInLevel / Mathf.Max(1, XpRequiredForCurrentLevel));
        public bool CanPrestige => Level >= MaxLevelBeforePrestige;
        public float PrestigeXpMultiplier => 1f + Prestige * 0.15f;

        public TrailId EquippedTrail
        {
            get
            {
                TrailId id = (TrailId)Mathf.Clamp(Data.equippedTrail, 0, Trails.Length - 1);
                return IsTrailUnlocked(id) ? id : TrailId.None;
            }
        }

        public UnderglowId EquippedUnderglow
        {
            get
            {
                UnderglowId id = (UnderglowId)Mathf.Clamp(Data.equippedUnderglow, 0, Underglows.Length - 1);
                return IsUnderglowUnlocked(id) ? id : UnderglowId.None;
            }
        }

        public TitleId EquippedTitle
        {
            get
            {
                TitleId id = (TitleId)Mathf.Clamp(Data.equippedTitle, 0, Titles.Length - 1);
                return IsTitleUnlocked(id) ? id : TitleId.RookieDriver;
            }
        }

        public static int GetXpRequiredForLevel(int level)
        {
            int lv = Mathf.Clamp(level, 1, MaxLevelBeforePrestige);
            return 250 + (lv - 1) * 95 + (lv - 1) * (lv - 1) * 6;
        }

        public static int GetLevelUpCoinBonus(int newLevel)
        {
            return Mathf.Min(350, 100 + Mathf.Max(1, newLevel) * 12);
        }

        public static int GetMasteryRankForXp(int masteryXp)
        {
            if (masteryXp <= 0) return 0;
            int rank = 0;
            int remaining = masteryXp;
            while (rank < MaxMasteryRank)
            {
                int need = GetMasteryXpStep(rank);
                if (remaining < need) break;
                remaining -= need;
                rank++;
            }
            return rank;
        }

        public static int GetMasteryXpStep(int currentRank)
        {
            return 180 + Mathf.Clamp(currentRank, 0, MaxMasteryRank) * 110;
        }

        public static float GetMasteryProgress01(int masteryXp)
        {
            int rank = 0;
            int remaining = Mathf.Max(0, masteryXp);
            while (rank < MaxMasteryRank)
            {
                int need = GetMasteryXpStep(rank);
                if (remaining < need) return Mathf.Clamp01((float)remaining / need);
                remaining -= need;
                rank++;
            }
            return 1f;
        }

        public static CareerRankTier GetCareerRankTier(int level, int prestige)
        {
            if (prestige > 0 || level >= 50) return CareerRankTier.Mythic;
            if (level >= 40) return CareerRankTier.Legend;
            if (level >= 30) return CareerRankTier.Champion;
            if (level >= 20) return CareerRankTier.Ace;
            if (level >= 10) return CareerRankTier.Contender;
            if (level >= 5) return CareerRankTier.Brawler;
            return CareerRankTier.Rookie;
        }

        public static string GetCareerRankLabel(int level, int prestige)
        {
            CareerRankTier tier = GetCareerRankTier(level, prestige);
            switch (tier)
            {
                case CareerRankTier.Brawler: return LocalizationManager.Get("prog.rank.brawler", "BRAWLER");
                case CareerRankTier.Contender: return LocalizationManager.Get("prog.rank.contender", "CONTENDER");
                case CareerRankTier.Ace: return LocalizationManager.Get("prog.rank.ace", "ACE");
                case CareerRankTier.Champion: return LocalizationManager.Get("prog.rank.champion", "CHAMPION");
                case CareerRankTier.Legend: return LocalizationManager.Get("prog.rank.legend", "LEGEND");
                case CareerRankTier.Mythic: return LocalizationManager.Get("prog.rank.mythic", "MYTHIC");
                default: return LocalizationManager.Get("prog.rank.rookie", "ROOKIE");
            }
        }

        public static Color GetCareerRankColor(int level, int prestige)
        {
            switch (GetCareerRankTier(level, prestige))
            {
                case CareerRankTier.Brawler: return new Color(0.16f, 0.80f, 0.44f, 1f);
                case CareerRankTier.Contender: return new Color(0.18f, 0.60f, 1.00f, 1f);
                case CareerRankTier.Ace: return new Color(0.68f, 0.30f, 1.00f, 1f);
                case CareerRankTier.Champion: return new Color(1.00f, 0.80f, 0.16f, 1f);
                case CareerRankTier.Legend: return new Color(1.00f, 0.48f, 0.12f, 1f);
                case CareerRankTier.Mythic: return new Color(0.96f, 0.18f, 0.28f, 1f);
                default: return new Color(0.58f, 0.66f, 0.80f, 1f);
            }
        }

        public static string FormatLevelBadge(int level, int prestige)
        {
            int safeLv = Mathf.Max(1, level);
            return prestige > 0 ? $"P{prestige} LV {safeLv}" : $"LV {safeLv}";
        }

        public static TrailDefinition GetTrailDef(TrailId id)
        {
            int idx = Mathf.Clamp((int)id, 0, Trails.Length - 1);
            return Trails[idx];
        }

        public static UnderglowDefinition GetUnderglowDef(UnderglowId id)
        {
            int idx = Mathf.Clamp((int)id, 0, Underglows.Length - 1);
            return Underglows[idx];
        }

        public static TitleDefinition GetTitleDef(TitleId id)
        {
            int idx = Mathf.Clamp((int)id, 0, Titles.Length - 1);
            return Titles[idx];
        }

        public static string GetLocalizedTitle(TitleId id)
        {
            TitleDefinition def = GetTitleDef(id);
            return LocalizationManager.Get(def.NameKey, def.FallbackName);
        }

        public static string GetLocalizedTrailName(TrailId id)
        {
            TrailDefinition def = GetTrailDef(id);
            return LocalizationManager.Get(def.NameKey, def.FallbackName);
        }

        public static string GetLocalizedUnderglowName(UnderglowId id)
        {
            UnderglowDefinition def = GetUnderglowDef(id);
            return LocalizationManager.Get(def.NameKey, def.FallbackName);
        }

        public static ContractTemplate GetContractTemplate(int templateId)
        {
            for (int i = 0; i < ContractCatalog.Length; i++)
                if (ContractCatalog[i].TemplateId == templateId) return ContractCatalog[i];
            return ContractCatalog[0];
        }

        public static string GetModeName(MasteryModeId mode)
        {
            switch (mode)
            {
                case MasteryModeId.CrownRush: return LocalizationManager.Get("mode.crownrush", "CROWN RUSH");
                case MasteryModeId.RaceMode: return LocalizationManager.Get("mode.racemode", "RACE MODE");
                case MasteryModeId.Scrap: return LocalizationManager.Get("mode.scrap", "FERRALLA CO-OP");
                case MasteryModeId.Tournament: return LocalizationManager.Get("mode.tournament", "TOURNAMENT");
                default: return LocalizationManager.Get("mode.deathmatch", "DEATHMATCH");
            }
        }

        public bool IsTrailUnlocked(TrailId id)
        {
            if (id == TrailId.None) return true;
            TrailDefinition def = GetTrailDef(id);
            if (Prestige > 0 || Level >= def.UnlockLevel) return true;
            return Data.purchasedTrails != null && Data.purchasedTrails.Contains((int)id);
        }

        public bool IsUnderglowUnlocked(UnderglowId id)
        {
            if (id == UnderglowId.None) return true;
            UnderglowDefinition def = GetUnderglowDef(id);
            if (Prestige > 0 || Level >= def.UnlockLevel) return true;
            return Data.purchasedUnderglows != null && Data.purchasedUnderglows.Contains((int)id);
        }

        public bool IsTitleUnlocked(TitleId id)
        {
            if (id == TitleId.RookieDriver) return true;
            TitleDefinition def = GetTitleDef(id);
            if (def.RequiresPrestige) return Prestige > 0 || Level >= MaxLevelBeforePrestige;
            if (Prestige > 0 || Level >= def.UnlockLevel) return true;
            return Data.purchasedTitles != null && Data.purchasedTitles.Contains((int)id);
        }

        public bool TryPurchaseTrail(TrailId id)
        {
            if (IsTrailUnlocked(id)) return false;
            TrailDefinition def = GetTrailDef(id);
            if (def.CoinCost <= 0 || Data.coins < def.CoinCost) return false;
            Data.coins -= def.CoinCost;
            if (!Data.purchasedTrails.Contains((int)id))
                Data.purchasedTrails.Add((int)id);
            Data.equippedTrail = (int)id;
            Save();
            OnProgressionChanged?.Invoke();
            return true;
        }

        public bool TryPurchaseUnderglow(UnderglowId id)
        {
            if (IsUnderglowUnlocked(id)) return false;
            UnderglowDefinition def = GetUnderglowDef(id);
            if (def.CoinCost <= 0 || Data.coins < def.CoinCost) return false;
            Data.coins -= def.CoinCost;
            if (!Data.purchasedUnderglows.Contains((int)id))
                Data.purchasedUnderglows.Add((int)id);
            Data.equippedUnderglow = (int)id;
            Save();
            OnProgressionChanged?.Invoke();
            return true;
        }

        public bool TryPurchaseTitle(TitleId id)
        {
            if (IsTitleUnlocked(id)) return false;
            TitleDefinition def = GetTitleDef(id);
            if (def.RequiresPrestige || def.CoinCost <= 0 || Data.coins < def.CoinCost) return false;
            Data.coins -= def.CoinCost;
            if (!Data.purchasedTitles.Contains((int)id))
                Data.purchasedTitles.Add((int)id);
            Data.equippedTitle = (int)id;
            Save();
            OnProgressionChanged?.Invoke();
            return true;
        }

        public bool EquipTrail(TrailId id)
        {
            if (!IsTrailUnlocked(id)) return false;
            if (Data.equippedTrail == (int)id) return true;
            Data.equippedTrail = (int)id;
            Save();
            OnProgressionChanged?.Invoke();
            return true;
        }

        public bool EquipUnderglow(UnderglowId id)
        {
            if (!IsUnderglowUnlocked(id)) return false;
            if (Data.equippedUnderglow == (int)id) return true;
            Data.equippedUnderglow = (int)id;
            Save();
            OnProgressionChanged?.Invoke();
            return true;
        }

        public bool EquipTitle(TitleId id)
        {
            if (!IsTitleUnlocked(id)) return false;
            if (Data.equippedTitle == (int)id) return true;
            Data.equippedTitle = (int)id;
            Save();
            OnProgressionChanged?.Invoke();
            return true;
        }

        public TrailId GetEquippedTrail(int playerIndex)
        {
            if (playerIndex <= 0) return EquippedTrail;
            if (playerIndex >= _sessionSlotTrails.Length) return TrailId.None;
            TrailId id = _sessionSlotTrails[playerIndex];
            return IsTrailUnlocked(id) ? id : TrailId.None;
        }

        public UnderglowId GetEquippedUnderglow(int playerIndex)
        {
            if (playerIndex <= 0) return EquippedUnderglow;
            if (playerIndex >= _sessionSlotUnderglows.Length) return UnderglowId.None;
            UnderglowId id = _sessionSlotUnderglows[playerIndex];
            return IsUnderglowUnlocked(id) ? id : UnderglowId.None;
        }

        public TrailId CycleUnlockedTrail(int playerIndex, int direction)
        {
            var unlocked = new List<TrailId>(Trails.Length);
            for (int i = 0; i < Trails.Length; i++)
                if (IsTrailUnlocked(Trails[i].Id)) unlocked.Add(Trails[i].Id);
            if (unlocked.Count == 0) return TrailId.None;

            TrailId cur = GetEquippedTrail(playerIndex);
            int idx = unlocked.IndexOf(cur);
            if (idx < 0) idx = 0;
            int step = direction >= 0 ? 1 : -1;
            TrailId next = unlocked[(idx + step + unlocked.Count) % unlocked.Count];
            if (playerIndex <= 0)
            {
                EquipTrail(next);
            }
            else if (playerIndex < _sessionSlotTrails.Length)
            {
                _sessionSlotTrails[playerIndex] = next;
                OnProgressionChanged?.Invoke();
            }
            return next;
        }

        public UnderglowId CycleUnlockedUnderglow(int playerIndex, int direction)
        {
            var unlocked = new List<UnderglowId>(Underglows.Length);
            for (int i = 0; i < Underglows.Length; i++)
                if (IsUnderglowUnlocked(Underglows[i].Id)) unlocked.Add(Underglows[i].Id);
            if (unlocked.Count == 0) return UnderglowId.None;

            UnderglowId cur = GetEquippedUnderglow(playerIndex);
            int idx = unlocked.IndexOf(cur);
            if (idx < 0) idx = 0;
            int step = direction >= 0 ? 1 : -1;
            UnderglowId next = unlocked[(idx + step + unlocked.Count) % unlocked.Count];
            if (playerIndex <= 0)
            {
                EquipUnderglow(next);
            }
            else if (playerIndex < _sessionSlotUnderglows.Length)
            {
                _sessionSlotUnderglows[playerIndex] = next;
                OnProgressionChanged?.Invoke();
            }
            return next;
        }

        public bool TryPrestige()
        {
            if (!CanPrestige) return false;
            Data.prestige++;
            Data.level = 1;
            Data.xpInLevel = 0;
            Data.coins += PrestigeCoinBonus;
            Save();
            OnProgressionChanged?.Invoke();
            return true;
        }

        public bool TryRerollContract(int slotIndex)
        {
            EnsureIntegrity();
            if (slotIndex < 0 || slotIndex >= Data.activeContracts.Count) return false;
            if (Data.coins < ContractRerollCost) return false;

            Data.coins -= ContractRerollCost;
            int currentId = Data.activeContracts[slotIndex].templateId;
            int nextTemplateId = PickFreshContractTemplateId(excludeTemplateId: currentId);
            Data.activeContracts[slotIndex] = new ActiveContractState { templateId = nextTemplateId, progress = 0 };
            Save();
            OnProgressionChanged?.Invoke();
            return true;
        }

        public int GetModeMasteryXp(MasteryModeId mode)
        {
            EnsureIntegrity();
            int idx = Mathf.Clamp((int)mode, 0, Data.modeMasteryXp.Length - 1);
            return Data.modeMasteryXp[idx];
        }

        public int GetModeMasteryRank(MasteryModeId mode) => GetMasteryRankForXp(GetModeMasteryXp(mode));

        public string GetNextLevelUnlockTeaser()
        {
            int curLv = Level;
            int bestLv = int.MaxValue;
            string bestName = null;

            for (int i = 1; i < Trails.Length; i++)
            {
                if (!IsTrailUnlocked(Trails[i].Id) && Trails[i].UnlockLevel > curLv && Trails[i].UnlockLevel < bestLv)
                {
                    bestLv = Trails[i].UnlockLevel;
                    bestName = GetLocalizedTrailName(Trails[i].Id);
                }
            }
            for (int i = 1; i < Underglows.Length; i++)
            {
                if (!IsUnderglowUnlocked(Underglows[i].Id) && Underglows[i].UnlockLevel > curLv && Underglows[i].UnlockLevel < bestLv)
                {
                    bestLv = Underglows[i].UnlockLevel;
                    bestName = GetLocalizedUnderglowName(Underglows[i].Id);
                }
            }
            for (int i = 1; i < Titles.Length; i++)
            {
                if (!IsTitleUnlocked(Titles[i].Id) && Titles[i].UnlockLevel > curLv && Titles[i].UnlockLevel < bestLv)
                {
                    bestLv = Titles[i].UnlockLevel;
                    bestName = GetLocalizedTitle(Titles[i].Id);
                }
            }

            if (bestName == null)
                return CanPrestige
                    ? LocalizationManager.Get("prog.next.prestige_ready", "PRESTIGE READY IN CAREER HUB!")
                    : LocalizationManager.Get("prog.next.all_unlocked", "ALL LEVEL REWARDS UNLOCKED!");

            string fmt = LocalizationManager.Get("prog.next.unlock_fmt", "NEXT AT LV {0}: {1}");
            return string.Format(fmt, bestLv, bestName.ToUpperInvariant());
        }

        /// <summary>
        /// Records a completed match in ANY game mode, calculates itemized XP, Coins, Win Streaks,
        /// Daily First-Win Bonus, Mode Mastery rank-ups, and Contract completions, unlocks level milestones,
        /// persists immediately to JSON, and returns a complete summary for the animated Post-Match UI.
        /// </summary>
        public MatchRewardSummary RecordMatchCompleted(MatchPerformanceReport report, string utcDateOverride = null)
        {
            EnsureIntegrity();
            var summary = new MatchRewardSummary
            {
                Mode = report.Mode,
                OldLevel = Level,
                OldXpInLevel = Data.xpInLevel,
                OldMasteryRank = GetModeMasteryRank(report.Mode)
            };

            // Track unlocked items BEFORE XP award so we report exact new unlocks!
            var beforeUnlocked = SnapshotUnlockedLabels();

            // 1. Career totals & streak
            Data.totalMatches++;
            if (report.Won)
            {
                Data.totalWins++;
                Data.currentWinStreak++;
                if (Data.currentWinStreak > Data.bestWinStreak)
                    Data.bestWinStreak = Data.currentWinStreak;
            }
            else
            {
                Data.currentWinStreak = 0;
            }
            summary.NewWinStreak = Data.currentWinStreak;

            int elim = Mathf.Max(0, report.Eliminations);
            int steals = Mathf.Max(0, report.CrownSteals);
            int waves = Mathf.Max(0, report.ScrapWavesCleared);
            int scrapKills = Mathf.Max(0, report.ScrapEnemiesDefeated);
            int items = Mathf.Max(0, report.ItemsUsed);

            Data.totalEliminations += elim;
            Data.totalCrownSteals += steals;
            Data.totalScrapWaves += waves;
            Data.totalScrapEnemies += scrapKills;
            Data.totalItemsUsed += items;

            // 2. Itemized Match XP & Coins
            summary.BaseXp = report.IsOnline ? 95 : 80;
            summary.WinXp = report.Won ? 115 : (report.Placement0To3 == 1 ? 55 : 20);
            summary.PerformanceXp = Mathf.Min(260,
                elim * 28
                + steals * 24
                + waves * 38
                + Mathf.Min(80, scrapKills * 2)
                + Mathf.Min(45, items * 6)
                + (report.CampaignStageCleared ? 90 : 0));

            int preStreak = summary.BaseXp + summary.WinXp + summary.PerformanceXp;
            float streakPct = report.Won ? Mathf.Min(0.50f, Mathf.Max(0, Data.currentWinStreak - 1) * 0.10f) : 0f;
            summary.StreakXp = Mathf.RoundToInt(preStreak * streakPct);

            int matchCoins = 35 + (report.Won ? 55 : 20) + Mathf.Min(80, elim * 10 + steals * 10 + waves * 14 + items * 2);

            // Daily First-Win Bonus
            string todayKey = string.IsNullOrEmpty(utcDateOverride)
                ? DateTime.UtcNow.ToString("yyyy-MM-dd")
                : utcDateOverride;
            if (report.Won && !string.Equals(Data.lastDailyWinDate, todayKey, StringComparison.Ordinal))
            {
                Data.lastDailyWinDate = todayKey;
                summary.DailyBonusTriggered = true;
                summary.DailyBonusXp = 120;
                matchCoins += 75;
            }

            // 3. Advance & complete active Contracts
            int contractXp = 0;
            int contractCoins = 0;
            for (int i = 0; i < Data.activeContracts.Count; i++)
            {
                ActiveContractState cs = Data.activeContracts[i];
                ContractTemplate tpl = GetContractTemplate(cs.templateId);
                int delta = ComputeContractDelta(tpl.Metric, report);
                if (delta <= 0) continue;
                cs.progress += delta;
                if (cs.progress >= tpl.Target)
                {
                    contractXp += tpl.RewardXp;
                    contractCoins += tpl.RewardCoins;
                    Data.contractsCompleted++;
                    string titleText = string.Format(LocalizationManager.Get(tpl.TitleKey, tpl.FallbackTitle), tpl.Target);
                    summary.CompletedContractLabels.Add($"{titleText} (+{tpl.RewardXp} XP, +{tpl.RewardCoins})");
                    int replacementId = PickFreshContractTemplateId(excludeTemplateId: tpl.TemplateId);
                    Data.activeContracts[i] = new ActiveContractState { templateId = replacementId, progress = 0 };
                }
            }
            summary.ContractXp = contractXp;

            // 4. Prestige XP multiplier
            int subtotalXp = preStreak + summary.StreakXp + summary.DailyBonusXp + summary.ContractXp;
            summary.PrestigeBonusXp = Prestige > 0 ? Mathf.RoundToInt(subtotalXp * (PrestigeXpMultiplier - 1f)) : 0;
            summary.TotalXp = subtotalXp + summary.PrestigeBonusXp;

            // 5. Apply XP -> Level-ups & Level-up Coins
            int levelCoins = ApplyXpAndCountLevelCoins(summary.TotalXp);
            summary.NewLevel = Level;
            summary.NewXpInLevel = Data.xpInLevel;
            summary.NewLevelXpRequired = XpRequiredForCurrentLevel;
            summary.XpToNextLevel = Level >= MaxLevelBeforePrestige ? 0 : Mathf.Max(0, XpRequiredForCurrentLevel - Data.xpInLevel);

            // 6. Mode Mastery XP & Rank-Up Coins
            int modeIdx = Mathf.Clamp((int)report.Mode, 0, Data.modeMasteryXp.Length - 1);
            int oldRank = GetMasteryRankForXp(Data.modeMasteryXp[modeIdx]);
            int masteryGain = 50 + (report.Won ? 65 : 20) + Mathf.Min(120, summary.PerformanceXp / 2);
            Data.modeMasteryXp[modeIdx] += masteryGain;
            int newRank = GetMasteryRankForXp(Data.modeMasteryXp[modeIdx]);
            summary.NewMasteryRank = newRank;
            int masteryCoins = 0;
            for (int r = oldRank + 1; r <= newRank; r++)
                masteryCoins += 150 + r * 35;

            summary.TotalCoins = matchCoins + contractCoins + levelCoins + masteryCoins;
            Data.coins += summary.TotalCoins;

            // 7. Collect newly unlocked level rewards
            var afterUnlocked = SnapshotUnlockedLabels();
            for (int i = 0; i < afterUnlocked.Count; i++)
            {
                if (!beforeUnlocked.Contains(afterUnlocked[i]))
                    summary.NewlyUnlockedLabels.Add(afterUnlocked[i]);
            }
            summary.NextUnlockHint = GetNextLevelUnlockTeaser();

            LastMatchSummary = summary;
            Save();
            OnProgressionChanged?.Invoke();
            return summary;
        }

        private int ApplyXpAndCountLevelCoins(int xpGain)
        {
            if (xpGain <= 0) return 0;
            Data.totalXpEarned += xpGain;
            if (Data.level >= MaxLevelBeforePrestige)
            {
                Data.xpInLevel = GetXpRequiredForLevel(MaxLevelBeforePrestige);
                return 0;
            }

            Data.xpInLevel += xpGain;
            int bonusCoins = 0;
            while (Data.level < MaxLevelBeforePrestige)
            {
                int need = GetXpRequiredForLevel(Data.level);
                if (Data.xpInLevel < need) break;
                Data.xpInLevel -= need;
                Data.level++;
                bonusCoins += GetLevelUpCoinBonus(Data.level);
            }
            if (Data.level >= MaxLevelBeforePrestige)
                Data.xpInLevel = GetXpRequiredForLevel(MaxLevelBeforePrestige);
            return bonusCoins;
        }

        private static int ComputeContractDelta(ContractMetric metric, MatchPerformanceReport r)
        {
            switch (metric)
            {
                case ContractMetric.MatchesPlayed: return 1;
                case ContractMetric.Wins: return r.Won ? 1 : 0;
                case ContractMetric.Eliminations: return Mathf.Max(0, r.Eliminations);
                case ContractMetric.CrownSteals: return Mathf.Max(0, r.CrownSteals);
                case ContractMetric.RacePodiums: return (r.Mode == MasteryModeId.RaceMode && (r.Won || r.Placement0To3 <= 2)) ? 1 : 0;
                case ContractMetric.ScrapWaves: return Mathf.Max(0, r.ScrapWavesCleared);
                case ContractMetric.ScrapEnemies: return Mathf.Max(0, r.ScrapEnemiesDefeated);
                case ContractMetric.ItemsUsed: return Mathf.Max(0, r.ItemsUsed);
                case ContractMetric.ArenaMatches: return r.IsArenaVariant ? 1 : 0;
                default: return 0;
            }
        }

        private List<string> SnapshotUnlockedLabels()
        {
            var list = new List<string>(24);
            for (int i = 1; i < Trails.Length; i++)
                if (IsTrailUnlocked(Trails[i].Id)) list.Add(GetLocalizedTrailName(Trails[i].Id));
            for (int i = 1; i < Underglows.Length; i++)
                if (IsUnderglowUnlocked(Underglows[i].Id)) list.Add(GetLocalizedUnderglowName(Underglows[i].Id));
            for (int i = 1; i < Titles.Length; i++)
                if (IsTitleUnlocked(Titles[i].Id)) list.Add(GetLocalizedTitle(Titles[i].Id));
            return list;
        }

        private int PickFreshContractTemplateId(int excludeTemplateId = -1)
        {
            var used = new HashSet<int>();
            if (excludeTemplateId > 0) used.Add(excludeTemplateId);
            for (int i = 0; i < Data.activeContracts.Count; i++)
                used.Add(Data.activeContracts[i].templateId);

            int start = Mathf.Abs(Data.nextContractSeed) % ContractCatalog.Length;
            Data.nextContractSeed += 5;
            for (int k = 0; k < ContractCatalog.Length; k++)
            {
                int id = ContractCatalog[(start + k) % ContractCatalog.Length].TemplateId;
                if (!used.Contains(id)) return id;
            }
            return ContractCatalog[start].TemplateId;
        }

        public void ResetProgression()
        {
            Data = new PlayerProgressionData();
            LastMatchSummary = null;
            for (int i = 0; i < _sessionSlotTrails.Length; i++) _sessionSlotTrails[i] = TrailId.None;
            for (int i = 0; i < _sessionSlotUnderglows.Length; i++) _sessionSlotUnderglows[i] = UnderglowId.None;
            EnsureIntegrity();
            Save();
            OnProgressionChanged?.Invoke();
        }

        public void Load()
        {
            if (string.IsNullOrEmpty(SaveFilePath) || !File.Exists(SaveFilePath))
            {
                Data = new PlayerProgressionData();
                EnsureIntegrity();
                return;
            }

            try
            {
                string json = File.ReadAllText(SaveFilePath);
                PlayerProgressionData parsed = JsonUtility.FromJson<PlayerProgressionData>(json);
                Data = parsed ?? new PlayerProgressionData();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Progression] Failed to load '{SaveFilePath}', using defaults: {ex.Message}");
                Data = new PlayerProgressionData();
            }
            EnsureIntegrity();
        }

        public void Save()
        {
            if (string.IsNullOrEmpty(SaveFilePath)) return;
            try
            {
                EnsureIntegrity();
                string dir = Path.GetDirectoryName(SaveFilePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                File.WriteAllText(SaveFilePath, JsonUtility.ToJson(Data, true));
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Progression] Failed to save '{SaveFilePath}': {ex.Message}");
            }
        }

        private void EnsureIntegrity()
        {
            if (Data == null) Data = new PlayerProgressionData();
            if (Data.level < 1) Data.level = 1;
            if (Data.level > MaxLevelBeforePrestige) Data.level = MaxLevelBeforePrestige;
            if (Data.xpInLevel < 0) Data.xpInLevel = 0;
            if (Data.prestige < 0) Data.prestige = 0;
            if (Data.coins < 0) Data.coins = 0;
            if (Data.modeMasteryXp == null || Data.modeMasteryXp.Length < 5)
            {
                int[] resized = new int[5];
                if (Data.modeMasteryXp != null)
                {
                    for (int i = 0; i < Mathf.Min(5, Data.modeMasteryXp.Length); i++)
                        resized[i] = Mathf.Max(0, Data.modeMasteryXp[i]);
                }
                Data.modeMasteryXp = resized;
            }
            if (Data.purchasedTrails == null) Data.purchasedTrails = new List<int>();
            if (Data.purchasedUnderglows == null) Data.purchasedUnderglows = new List<int>();
            if (Data.purchasedTitles == null) Data.purchasedTitles = new List<int>();
            if (Data.activeContracts == null) Data.activeContracts = new List<ActiveContractState>();

            while (Data.activeContracts.Count < ActiveContractSlots)
            {
                int tplId = PickFreshContractTemplateId();
                Data.activeContracts.Add(new ActiveContractState { templateId = tplId, progress = 0 });
            }
            if (Data.activeContracts.Count > ActiveContractSlots)
                Data.activeContracts.RemoveRange(ActiveContractSlots, Data.activeContracts.Count - ActiveContractSlots);
        }
    }
}
