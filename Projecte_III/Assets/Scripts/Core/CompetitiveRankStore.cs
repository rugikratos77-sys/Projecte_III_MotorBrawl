using System;
using System.IO;
using UnityEngine;

namespace MotorBrawl.Core
{
    public enum CompetitiveRankTier
    {
        Bronze = 0,
        Silver = 1,
        Gold = 2,
        Platinum = 3,
        Diamond = 4,
        Champion = 5
    }

    [Serializable]
    public class CompetitiveProfileData
    {
        public int rating = CompetitiveRankStore.DefaultRating;
        public int peakRating = CompetitiveRankStore.DefaultRating;
        public int winStreak;
        public int bestWinStreak;
        public int crownRushMatches;
        public int crownRushWins;
        public int totalCrownSteals;
        public int totalKoBounties;
        public int bestScore;
    }

    public struct CompetitiveMatchOutcome
    {
        public int Placement0To3;
        public int OldRating;
        public int NewRating;
        public int RatingDelta;
        public CompetitiveRankTier OldTier;
        public CompetitiveRankTier NewTier;
        public bool Promoted;
        public bool Demoted;
        public int WinStreak;
        public int MatchScore;
        public int MatchSteals;
        public int MatchKoBounties;
    }

    /// <summary>
    /// Persistent local Competitive League & RP progression store for Crown Rush.
    /// Tracks Rank Tier (Bronze -> Champion), Rating Points (RP), Win Streaks, and career stats.
    /// </summary>
    public class CompetitiveRankStore
    {
        public const int DefaultRating = 1000;

        public static readonly int[] TierThresholds =
        {
            0,     // Bronze
            1100,  // Silver
            1300,  // Gold
            1550,  // Platinum
            1850,  // Diamond
            2200   // Champion
        };

        private static CompetitiveRankStore _shared;
        public static CompetitiveRankStore Shared
        {
            get
            {
                if (_shared == null)
                {
                    string defaultPath = Path.Combine(Application.persistentDataPath, "motorbrawl_competitive.json");
                    _shared = new CompetitiveRankStore(defaultPath);
                    _shared.Load();
                }
                return _shared;
            }
        }

        public string SaveFilePath { get; }
        public CompetitiveProfileData Data { get; private set; } = new CompetitiveProfileData();

        public event Action OnRankChanged;

        public CompetitiveRankStore(string saveFilePath)
        {
            SaveFilePath = saveFilePath;
        }

        public CompetitiveRankTier CurrentTier => GetTierForRating(Data.rating);

        public static CompetitiveRankTier GetTierForRating(int rating)
        {
            for (int i = TierThresholds.Length - 1; i >= 0; i--)
            {
                if (rating >= TierThresholds[i])
                    return (CompetitiveRankTier)i;
            }
            return CompetitiveRankTier.Bronze;
        }

        public static string GetTierName(CompetitiveRankTier tier)
        {
            switch (tier)
            {
                case CompetitiveRankTier.Bronze: return "BRONZE";
                case CompetitiveRankTier.Silver: return "SILVER";
                case CompetitiveRankTier.Gold: return "GOLD";
                case CompetitiveRankTier.Platinum: return "PLATINUM";
                case CompetitiveRankTier.Diamond: return "DIAMOND";
                case CompetitiveRankTier.Champion: return "CHAMPION";
                default: return "BRONZE";
            }
        }

        public static Color GetTierColor(CompetitiveRankTier tier)
        {
            switch (tier)
            {
                case CompetitiveRankTier.Bronze: return new Color(0.84f, 0.50f, 0.22f, 1f);
                case CompetitiveRankTier.Silver: return new Color(0.84f, 0.89f, 0.96f, 1f);
                case CompetitiveRankTier.Gold: return new Color(1.00f, 0.816f, 0.180f, 1f);
                case CompetitiveRankTier.Platinum: return new Color(0.22f, 0.88f, 0.96f, 1f);
                case CompetitiveRankTier.Diamond: return new Color(0.32f, 0.58f, 1.00f, 1f);
                case CompetitiveRankTier.Champion: return new Color(0.75f, 0.34f, 1.00f, 1f);
                default: return Color.white;
            }
        }

        public static int GetNextTierThreshold(int rating)
        {
            CompetitiveRankTier tier = GetTierForRating(rating);
            int nextIdx = (int)tier + 1;
            if (nextIdx >= TierThresholds.Length)
                return TierThresholds[TierThresholds.Length - 1];
            return TierThresholds[nextIdx];
        }

        public static float GetTierProgress01(int rating)
        {
            CompetitiveRankTier tier = GetTierForRating(rating);
            int idx = (int)tier;
            if (idx >= TierThresholds.Length - 1)
                return 1f;

            int floor = TierThresholds[idx];
            int ceil = TierThresholds[idx + 1];
            if (ceil <= floor) return 1f;
            return Mathf.Clamp01((rating - floor) / (float)(ceil - floor));
        }

        public CompetitiveMatchOutcome RecordCrownRushResult(
            int placement0To3,
            int score,
            int steals,
            int koBounties)
        {
            int clampedPlace = Mathf.Clamp(placement0To3, 0, 3);
            int oldRating = Data.rating;
            CompetitiveRankTier oldTier = GetTierForRating(oldRating);

            int newStreak = clampedPlace == 0 ? Data.winStreak + 1 : 0;
            int baseDelta;
            int maxHustle;
            switch (clampedPlace)
            {
                case 0:
                    int streakBonus = Mathf.Min(15, Mathf.Max(0, (newStreak - 1) * 5));
                    baseDelta = 32 + streakBonus;
                    maxHustle = 8;
                    break;
                case 1:
                    baseDelta = 12;
                    maxHustle = 6;
                    break;
                case 2:
                    baseDelta = -6;
                    maxHustle = 4;
                    break;
                default:
                    baseDelta = -14;
                    maxHustle = 4;
                    break;
            }

            int hustleBonus = Mathf.Clamp(steals + koBounties, 0, maxHustle);
            int rawDelta = baseDelta + hustleBonus;
            int newRating = Mathf.Max(0, oldRating + rawDelta);
            int actualDelta = newRating - oldRating;
            CompetitiveRankTier newTier = GetTierForRating(newRating);

            Data.rating = newRating;
            if (newRating > Data.peakRating) Data.peakRating = newRating;
            Data.winStreak = newStreak;
            if (newStreak > Data.bestWinStreak) Data.bestWinStreak = newStreak;
            Data.crownRushMatches++;
            if (clampedPlace == 0) Data.crownRushWins++;
            Data.totalCrownSteals += Mathf.Max(0, steals);
            Data.totalKoBounties += Mathf.Max(0, koBounties);
            if (score > Data.bestScore) Data.bestScore = score;

            Save();
            OnRankChanged?.Invoke();

            return new CompetitiveMatchOutcome
            {
                Placement0To3 = clampedPlace,
                OldRating = oldRating,
                NewRating = newRating,
                RatingDelta = actualDelta,
                OldTier = oldTier,
                NewTier = newTier,
                Promoted = newTier > oldTier,
                Demoted = newTier < oldTier,
                WinStreak = newStreak,
                MatchScore = score,
                MatchSteals = steals,
                MatchKoBounties = koBounties
            };
        }

        public void ResetProfile()
        {
            Data = new CompetitiveProfileData();
            Save();
            OnRankChanged?.Invoke();
        }

        public void Load()
        {
            if (string.IsNullOrEmpty(SaveFilePath) || !File.Exists(SaveFilePath))
            {
                Data = new CompetitiveProfileData();
                return;
            }

            try
            {
                string json = File.ReadAllText(SaveFilePath);
                CompetitiveProfileData parsed = JsonUtility.FromJson<CompetitiveProfileData>(json);
                Data = parsed ?? new CompetitiveProfileData();
                if (Data.rating < 0) Data.rating = 0;
                if (Data.peakRating < Data.rating) Data.peakRating = Data.rating;
                if (Data.winStreak < 0) Data.winStreak = 0;
                if (Data.bestWinStreak < Data.winStreak) Data.bestWinStreak = Data.winStreak;
                if (Data.crownRushMatches < 0) Data.crownRushMatches = 0;
                if (Data.crownRushWins < 0) Data.crownRushWins = 0;
                if (Data.totalCrownSteals < 0) Data.totalCrownSteals = 0;
                if (Data.totalKoBounties < 0) Data.totalKoBounties = 0;
                if (Data.bestScore < 0) Data.bestScore = 0;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[CompetitiveRank] Failed to load '{SaveFilePath}', using defaults: {ex.Message}");
                Data = new CompetitiveProfileData();
            }
        }

        public void Save()
        {
            if (string.IsNullOrEmpty(SaveFilePath)) return;
            try
            {
                string dir = Path.GetDirectoryName(SaveFilePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                File.WriteAllText(SaveFilePath, JsonUtility.ToJson(Data, true));
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[CompetitiveRank] Failed to save '{SaveFilePath}': {ex.Message}");
            }
        }
    }
}
