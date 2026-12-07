using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MotorBrawl.Core
{
    public enum HatId
    {
        None = 0,
        TrafficCone = 1,
        TopHat = 2,
        VikingHelmet = 3,
        PropellerCap = 4,
        RoyalCrown = 5,
        ChampionHalo = 6
    }

    public enum HatUnlockMetric
    {
        AlwaysUnlocked = 0,
        MatchesPlayed = 1,
        Wins = 2,
        Eliminations = 3
    }

    public sealed class HatDefinition
    {
        public HatId Id { get; }
        public string DisplayName { get; }
        public HatUnlockMetric Metric { get; }
        public int Threshold { get; }
        public string UnlockHint { get; }

        public HatDefinition(HatId id, string displayName, HatUnlockMetric metric, int threshold, string unlockHint)
        {
            Id = id;
            DisplayName = displayName;
            Metric = metric;
            Threshold = threshold;
            UnlockHint = unlockHint;
        }
    }

    [Serializable]
    public class CosmeticProgressData
    {
        public int matchesPlayed;
        public int wins;
        public int eliminations;
        public int[] equippedHats = new int[4];
        public List<int> pendingLobbyUnlocks = new List<int>();

        public CosmeticProgressData Clone()
        {
            var copy = new CosmeticProgressData
            {
                matchesPlayed = matchesPlayed,
                wins = wins,
                eliminations = eliminations,
                equippedHats = new int[4],
                pendingLobbyUnlocks = new List<int>()
            };
            if (equippedHats != null)
            {
                for (int i = 0; i < Mathf.Min(4, equippedHats.Length); i++)
                    copy.equippedHats[i] = equippedHats[i];
            }
            if (pendingLobbyUnlocks != null)
            {
                for (int i = 0; i < pendingLobbyUnlocks.Count; i++)
                    copy.pendingLobbyUnlocks.Add(pendingLobbyUnlocks[i]);
            }
            return copy;
        }
    }

    /// <summary>
    /// Hat catalog, unlock threshold evaluation, and local JSON persistence.
    /// Supports custom save paths for isolated unit tests.
    /// </summary>
    public class CosmeticProgressStore
    {
        public const int MaxPlayers = 4;

        public static readonly HatDefinition[] Catalog =
        {
            new HatDefinition(HatId.None, "No Hat", HatUnlockMetric.AlwaysUnlocked, 0, "Unlocked by default"),
            new HatDefinition(HatId.TrafficCone, "Traffic Cone", HatUnlockMetric.AlwaysUnlocked, 0, "Unlocked by default"),
            new HatDefinition(HatId.TopHat, "Top Hat", HatUnlockMetric.MatchesPlayed, 1, "Play 1 match"),
            new HatDefinition(HatId.VikingHelmet, "Viking Helmet", HatUnlockMetric.Eliminations, 3, "Get 3 eliminations"),
            new HatDefinition(HatId.PropellerCap, "Propeller Cap", HatUnlockMetric.MatchesPlayed, 3, "Play 3 matches"),
            new HatDefinition(HatId.RoyalCrown, "Royal Crown", HatUnlockMetric.Wins, 1, "Win 1 match"),
            new HatDefinition(HatId.ChampionHalo, "Champion Halo", HatUnlockMetric.Wins, 3, "Win 3 matches")
        };

        public const string DefaultSaveFileName = "motorbrawl_cosmetics_v2.json";

        private static CosmeticProgressStore _shared;
        public static CosmeticProgressStore Shared
        {
            get
            {
                if (_shared == null)
                {
                    string defaultPath = ResolveDefaultSavePath();
                    _shared = new CosmeticProgressStore(defaultPath);
                    _shared.Load();
                }
                return _shared;
            }
        }

        private static string ResolveDefaultSavePath()
        {
            // Keep automated test runs isolated so PlayMode tests never pollute the player's real save file.
            bool isAutomatedTest = Application.isBatchMode
                || GameObject.Find("Code-based tests runner") != null;
            if (isAutomatedTest)
            {
                return Path.Combine(
                    Path.GetTempPath(),
                    $"motorbrawl_cosmetics_test_session_{System.Diagnostics.Process.GetCurrentProcess().Id}.json");
            }
            return Path.Combine(Application.persistentDataPath, DefaultSaveFileName);
        }

        public string SaveFilePath { get; }
        public CosmeticProgressData Data { get; private set; } = new CosmeticProgressData();

        public event Action OnProgressChanged;

        public CosmeticProgressStore(string saveFilePath)
        {
            SaveFilePath = saveFilePath;
        }

        public static HatDefinition GetDefinition(HatId id)
        {
            for (int i = 0; i < Catalog.Length; i++)
            {
                if (Catalog[i].Id == id)
                    return Catalog[i];
            }
            return Catalog[0];
        }

        public bool IsUnlocked(HatId id)
        {
            return IsUnlocked(id, Data);
        }

        public static bool IsUnlocked(HatId id, CosmeticProgressData data)
        {
            if (data == null) return id == HatId.None || id == HatId.TrafficCone;
            HatDefinition def = GetDefinition(id);
            switch (def.Metric)
            {
                case HatUnlockMetric.AlwaysUnlocked:
                    return true;
                case HatUnlockMetric.MatchesPlayed:
                    return data.matchesPlayed >= def.Threshold;
                case HatUnlockMetric.Wins:
                    return data.wins >= def.Threshold;
                case HatUnlockMetric.Eliminations:
                    return data.eliminations >= def.Threshold;
                default:
                    return false;
            }
        }

        public List<HatId> GetUnlockedHats()
        {
            var list = new List<HatId>(Catalog.Length);
            for (int i = 0; i < Catalog.Length; i++)
            {
                if (IsUnlocked(Catalog[i].Id))
                    list.Add(Catalog[i].Id);
            }
            return list;
        }

        public int GetCurrentMetricValue(HatDefinition def)
        {
            switch (def.Metric)
            {
                case HatUnlockMetric.MatchesPlayed: return Data.matchesPlayed;
                case HatUnlockMetric.Wins: return Data.wins;
                case HatUnlockMetric.Eliminations: return Data.eliminations;
                default: return def.Threshold;
            }
        }

        public HatId GetEquippedHat(int playerIndex)
        {
            EnsureEquippedArray();
            if (playerIndex < 0 || playerIndex >= MaxPlayers) return HatId.None;
            HatId id = (HatId)Data.equippedHats[playerIndex];
            return IsUnlocked(id) ? id : HatId.None;
        }

        public bool SetEquippedHat(int playerIndex, HatId hatId)
        {
            EnsureEquippedArray();
            if (playerIndex < 0 || playerIndex >= MaxPlayers) return false;
            if (!IsUnlocked(hatId)) return false;

            Data.equippedHats[playerIndex] = (int)hatId;
            Save();
            OnProgressChanged?.Invoke();
            return true;
        }

        public HatId CycleEquippedHat(int playerIndex, int direction)
        {
            List<HatId> unlocked = GetUnlockedHats();
            if (unlocked.Count == 0) return HatId.None;

            HatId current = GetEquippedHat(playerIndex);
            int idx = unlocked.IndexOf(current);
            if (idx < 0) idx = 0;

            int step = direction >= 0 ? 1 : -1;
            int nextIdx = (idx + step + unlocked.Count) % unlocked.Count;
            HatId nextHat = unlocked[nextIdx];
            SetEquippedHat(playerIndex, nextHat);
            return nextHat;
        }

        /// <summary>
        /// Records a completed match and returns any hats newly unlocked by this update.
        /// </summary>
        public List<HatId> RecordMatchResult(bool playerWon, int eliminationsEarned)
        {
            var before = new HashSet<HatId>(GetUnlockedHats());

            Data.matchesPlayed = Math.Max(0, Data.matchesPlayed + 1);
            if (playerWon)
                Data.wins = Math.Max(0, Data.wins + 1);
            if (eliminationsEarned > 0)
                Data.eliminations = Math.Max(0, Data.eliminations + eliminationsEarned);

            var newlyUnlocked = new List<HatId>();
            foreach (HatId id in GetUnlockedHats())
            {
                if (!before.Contains(id))
                    newlyUnlocked.Add(id);
            }

            AppendPendingLobbyUnlocksInternal(newlyUnlocked);
            Save();

            OnProgressChanged?.Invoke();
            return newlyUnlocked;
        }

        /// <summary>
        /// Records mid-match eliminations immediately (persisted to JSON).
        /// </summary>
        public List<HatId> RecordEliminations(int count)
        {
            if (count <= 0) return new List<HatId>();
            var before = new HashSet<HatId>(GetUnlockedHats());

            Data.eliminations += count;

            var newlyUnlocked = new List<HatId>();
            foreach (HatId id in GetUnlockedHats())
            {
                if (!before.Contains(id))
                    newlyUnlocked.Add(id);
            }

            AppendPendingLobbyUnlocksInternal(newlyUnlocked);
            Save();

            OnProgressChanged?.Invoke();
            return newlyUnlocked;
        }

        public bool HasPendingLobbyUnlocks
        {
            get
            {
                EnsureEquippedArray();
                return Data.pendingLobbyUnlocks.Count > 0;
            }
        }

        public void QueueLobbyUnlocks(IEnumerable<HatId> hats)
        {
            if (hats == null) return;
            if (AppendPendingLobbyUnlocksInternal(hats))
                Save();
        }

        public List<HatId> ConsumePendingLobbyUnlocks()
        {
            EnsureEquippedArray();
            var result = new List<HatId>();
            if (Data.pendingLobbyUnlocks.Count == 0) return result;

            var seen = new HashSet<HatId>();
            for (int i = 0; i < Data.pendingLobbyUnlocks.Count; i++)
            {
                HatId id = (HatId)Data.pendingLobbyUnlocks[i];
                if (seen.Add(id) && IsUnlocked(id) && GetDefinition(id).Metric != HatUnlockMetric.AlwaysUnlocked)
                    result.Add(id);
            }

            Data.pendingLobbyUnlocks.Clear();
            Save();
            return result;
        }

        private bool AppendPendingLobbyUnlocksInternal(IEnumerable<HatId> hats)
        {
            EnsureEquippedArray();
            bool added = false;
            foreach (HatId id in hats)
            {
                if (GetDefinition(id).Metric == HatUnlockMetric.AlwaysUnlocked) continue;
                int raw = (int)id;
                if (!Data.pendingLobbyUnlocks.Contains(raw))
                {
                    Data.pendingLobbyUnlocks.Add(raw);
                    added = true;
                }
            }
            return added;
        }

        public void ResetProgress()
        {
            Data = new CosmeticProgressData();
            Save();
            OnProgressChanged?.Invoke();
        }

        public void Load()
        {
            if (string.IsNullOrEmpty(SaveFilePath) || !File.Exists(SaveFilePath))
            {
                Data = new CosmeticProgressData();
                return;
            }

            try
            {
                string json = File.ReadAllText(SaveFilePath);
                CosmeticProgressData parsed = JsonUtility.FromJson<CosmeticProgressData>(json);
                Data = parsed ?? new CosmeticProgressData();
                EnsureEquippedArray();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Cosmetics] Failed to load '{SaveFilePath}', using defaults: {ex.Message}");
                Data = new CosmeticProgressData();
            }
        }

        public void Save()
        {
            if (string.IsNullOrEmpty(SaveFilePath)) return;
            try
            {
                EnsureEquippedArray();
                string dir = Path.GetDirectoryName(SaveFilePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                string json = JsonUtility.ToJson(Data, true);
                File.WriteAllText(SaveFilePath, json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Cosmetics] Failed to save '{SaveFilePath}': {ex.Message}");
            }
        }

        private void EnsureEquippedArray()
        {
            if (Data == null) Data = new CosmeticProgressData();
            if (Data.equippedHats == null || Data.equippedHats.Length < MaxPlayers)
            {
                int[] resized = new int[MaxPlayers];
                if (Data.equippedHats != null)
                {
                    for (int i = 0; i < Mathf.Min(Data.equippedHats.Length, MaxPlayers); i++)
                        resized[i] = Data.equippedHats[i];
                }
                Data.equippedHats = resized;
            }
            if (Data.pendingLobbyUnlocks == null)
            {
                Data.pendingLobbyUnlocks = new List<int>();
            }
        }
    }
}
