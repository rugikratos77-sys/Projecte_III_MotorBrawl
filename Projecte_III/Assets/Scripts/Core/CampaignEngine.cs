using System;
using UnityEngine;

namespace MotorBrawl.Core
{
    public sealed class CampaignLevelDefinition
    {
        public int LevelNumber { get; }
        public string Title { get; }
        public string Subtitle { get; }
        public MatchMode Mode { get; }
        public ArenaMapType MapType { get; }
        public RaceMapType RaceMap { get; }
        public int AiCount { get; }
        public int CrownTargetScore { get; }
        public int ScrapTotalWaves { get; }
        public ScrapDifficulty ScrapDifficulty { get; }
        public HatId RewardHat { get; }
        public bool IsFinalLevel { get; }

        public CampaignLevelDefinition(
            int levelNumber,
            string title,
            string subtitle,
            MatchMode mode,
            ArenaMapType mapType,
            int aiCount,
            HatId rewardHat,
            int crownTargetScore = 150,
            bool isFinalLevel = false,
            RaceMapType raceMap = RaceMapType.CoastalCircuit,
            int scrapTotalWaves = 0,
            ScrapDifficulty scrapDifficulty = ScrapDifficulty.Normal)
        {
            LevelNumber = levelNumber;
            Title = title;
            Subtitle = subtitle;
            Mode = mode;
            MapType = mapType;
            RaceMap = raceMap;
            AiCount = Mathf.Clamp(aiCount, 1, 3);
            RewardHat = rewardHat;
            CrownTargetScore = crownTargetScore;
            ScrapTotalWaves = Mathf.Max(0, scrapTotalWaves);
            ScrapDifficulty = scrapDifficulty;
            IsFinalLevel = isFinalLevel;
        }
    }

    /// <summary>
    /// F-074 / F-211: Pure deterministic Single-Player Campaign catalog (9 stages, 3x3 grid), progression rules,
    /// and Road Mode Team Fortress 2-style Unusual Hat Easter Egg probability logic.
    /// Covers EVERY modern MotorBrawl mode &amp; map (Road, Derby Arena, Toilet Arena, Falling Platforms,
    /// Crown Rush, Coastal Circuit Race, Construction Yard Race, and FERRALLA / SCRAP Boss Siege)
    /// and rewards a unique sculpted cosmetic hat after each level clear, culminating in the Golden Hat!
    /// </summary>
    public static class CampaignEngine
    {
        public const int TotalLevels = 9;
        // Small exciting rare spawn chance per spawned road tile in Campaign Road Mode (Levels 1 & 2)
        public const float UnusualRoadEasterEggChancePerTile = 0.08f;

        public static readonly CampaignLevelDefinition[] Levels =
        {
            new CampaignLevelDefinition(
                1, "HIGHWAY BRAWL", "ROAD MODE  |  DEATHMATCH",
                MatchMode.Deathmatch, ArenaMapType.Road, aiCount: 2, rewardHat: HatId.TopHat),
            new CampaignLevelDefinition(
                2, "ROAD CROWN HEIST", "ROAD MODE  |  CROWN RUSH",
                MatchMode.CrownRush, ArenaMapType.Road, aiCount: 2, rewardHat: HatId.VikingHelmet, crownTargetScore: 150),
            new CampaignLevelDefinition(
                3, "COLOSSEUM SMASH", "DERBY ARENA  |  DEATHMATCH",
                MatchMode.Deathmatch, ArenaMapType.DerbyArena, aiCount: 3, rewardHat: HatId.PropellerCap),
            new CampaignLevelDefinition(
                4, "ROYAL COLOSSEUM", "DERBY ARENA  |  CROWN RUSH",
                MatchMode.CrownRush, ArenaMapType.DerbyArena, aiCount: 3, rewardHat: HatId.RoyalCrown, crownTargetScore: 200),
            new CampaignLevelDefinition(
                5, "FLUSH ROYALE", "TOILET ARENA  |  DEATHMATCH",
                MatchMode.Deathmatch, ArenaMapType.ToiletArena, aiCount: 3, rewardHat: HatId.ChampionHalo),
            new CampaignLevelDefinition(
                6, "HEX COLLAPSE", "FALLING PLATFORMS  |  DEATHMATCH",
                MatchMode.Deathmatch, ArenaMapType.FallingPlatforms, aiCount: 3, rewardHat: HatId.HardHat),
            new CampaignLevelDefinition(
                7, "COASTAL GRAND PRIX", "COASTAL CIRCUIT  |  RACE MODE",
                MatchMode.RaceMode, ArenaMapType.Road, aiCount: 3, rewardHat: HatId.RacingHelmet,
                raceMap: RaceMapType.CoastalCircuit),
            new CampaignLevelDefinition(
                8, "CONSTRUCTION RALLY", "CONSTRUCTION YARD  |  RACE MODE",
                MatchMode.RaceMode, ArenaMapType.Road, aiCount: 3, rewardHat: HatId.ScrapWelder,
                raceMap: RaceMapType.ConstructionYard),
            new CampaignLevelDefinition(
                9, "SCRAPYARD SIEGE", "SCRAPYARD  |  SCRAP BOSS SIEGE",
                MatchMode.Scrap, ArenaMapType.DerbyArena, aiCount: 1, rewardHat: HatId.GoldenHat,
                isFinalLevel: true, scrapTotalWaves: ScrapWaveTable.CampaignFinaleTotalWaves, scrapDifficulty: ScrapDifficulty.Normal)
        };

        public static CampaignLevelDefinition GetLevel(int levelNumber)
        {
            int idx = Mathf.Clamp(levelNumber - 1, 0, Levels.Length - 1);
            return Levels[idx];
        }

        public static bool IsLevelUnlocked(int levelNumber, int highestCleared)
        {
            if (levelNumber <= 1) return true;
            return levelNumber <= Mathf.Clamp(highestCleared, 0, TotalLevels) + 1;
        }

        public static bool IsLevelCleared(int levelNumber, int highestCleared)
        {
            return levelNumber >= 1 && levelNumber <= highestCleared;
        }

        public static bool IsCampaignComplete(int highestCleared)
        {
            return highestCleared >= TotalLevels;
        }

        public static bool IsRoadCampaignEasterEggEligible(CampaignLevelDefinition level)
        {
            return level != null && level.MapType == ArenaMapType.Road && level.Mode != MatchMode.RaceMode;
        }

        public static bool RollUnusualHatEasterEgg(double sample01, bool alreadySpawnedThisMatch, bool alreadyOwned)
        {
            if (alreadySpawnedThisMatch || alreadyOwned) return false;
            return sample01 >= 0.0 && sample01 < UnusualRoadEasterEggChancePerTile;
        }
    }

    /// <summary>
    /// F-074: Lightweight static runtime session state tracking an active Single-Player Campaign run
    /// across Menu -> Lobby auto-setup -> Arena -> Retry / Next Level transitions.
    /// </summary>
    public static class CampaignSession
    {
        public static bool IsActive { get; private set; }
        public static int CurrentLevelNumber { get; private set; } = 1;
        public static bool PendingAutoLaunch { get; set; }
        public static bool OpenCampaignModalOnMenuLoad { get; set; }

        public static CampaignLevelDefinition CurrentLevel =>
            IsActive ? CampaignEngine.GetLevel(CurrentLevelNumber) : null;

        public static void PrepareLevel(int levelNumber, bool pendingAutoLaunch = true)
        {
            CampaignLevelDefinition def = CampaignEngine.GetLevel(levelNumber);
            IsActive = true;
            CurrentLevelNumber = def.LevelNumber;
            PendingAutoLaunch = pendingAutoLaunch;
            OpenCampaignModalOnMenuLoad = false;

            ApplyLevelToGameModeConfig(def);
        }

        public static void ApplyLevelToGameModeConfig(CampaignLevelDefinition def)
        {
            if (def == null) return;
            TournamentSession.EndTournament();
            GameModeConfig.IsRandomMatchEnabled = false;
            GameModeConfig.IsRandomMapEnabled = false;
            GameModeConfig.IsTournamentModeEnabled = false;
            GameModeConfig.CurrentMode = def.Mode;
            GameModeConfig.CurrentMapType = def.MapType;
            GameModeConfig.CurrentRaceMapType = def.RaceMap;
            if (def.Mode == MatchMode.Scrap)
            {
                GameModeConfig.CurrentScrapDifficulty = def.ScrapDifficulty;
                GameModeConfig.ScrapAiPlayerCount = def.AiCount;
            }
            else
            {
                GameModeConfig.AiPlayerCount = def.AiCount;
            }
            if (def.Mode == MatchMode.CrownRush)
                GameModeConfig.CrownRushTargetScore = def.CrownTargetScore;
        }

        public static void ExitCampaign(bool openCampaignModalNext = false)
        {
            IsActive = false;
            PendingAutoLaunch = false;
            OpenCampaignModalOnMenuLoad = openCampaignModalNext;
        }

        public static void ResetForTests()
        {
            IsActive = false;
            CurrentLevelNumber = 1;
            PendingAutoLaunch = false;
            OpenCampaignModalOnMenuLoad = false;
        }
    }
}
