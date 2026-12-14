using System;
using UnityEngine;

namespace MotorBrawl.Core
{
    public enum MatchMode
    {
        Deathmatch = 0,
        HotPotato = 1,
        CrownRush = 2,
        RaceMode = 3
    }

    public enum ArenaMapType
    {
        Road = 0,
        DerbyArena = 1,
        ToiletArena = 2
    }

    public enum RaceMapType
    {
        CoastalCircuit = 0,
        ConstructionYard = 1
    }

    public enum HotPotatoExplosionRule
    {
        EliminateHolder = 0,
        LoseLife = 1
    }

    /// <summary>
    /// Persistent match configuration shared between Menu, Lobby, Arena, and Tests.
    /// </summary>
    public static class GameModeConfig
    {
        private const string PrefMatchMode = "MotorBrawl_MatchMode";
        private const string PrefMapType = "MotorBrawl_MapType";
        private const string PrefRaceMapType = "MotorBrawl_RaceMapType";
        private const string PrefHotPotatoRule = "MotorBrawl_HotPotatoRule";
        private const string PrefHotPotatoDuration = "MotorBrawl_HotPotatoDuration";
        private const string PrefCrownRushTarget = "MotorBrawl_CrownRushTarget_v2";
        private const string PrefCrownRushDuration = "MotorBrawl_CrownRushDuration_v2";
        private const string PrefAiPlayerCount = "MotorBrawl_AiPlayerCount";
        private const string PrefOnlineChatTts = "MotorBrawl_OnlineChatTts";

        public const float DefaultBombDuration = 15f;
        public const float DefaultPassCooldown = 0.75f;
        public const int DefaultCrownRushTarget = CrownRushEngine.DefaultTargetScore;
        public const float DefaultCrownRushDuration = CrownRushEngine.DefaultMatchDuration;
        public const int MinAiPlayers = 0;
        public const int MaxAiPlayers = 3;
        public const int DefaultAiPlayers = 3;

        private static bool _loaded;
        private static MatchMode _currentMode = MatchMode.Deathmatch;
        private static ArenaMapType _currentMapType = ArenaMapType.Road;
        private static RaceMapType _currentRaceMapType = RaceMapType.CoastalCircuit;
        private static HotPotatoExplosionRule _hotPotatoRule = HotPotatoExplosionRule.EliminateHolder;
        private static float _bombDuration = DefaultBombDuration;
        private static float _passCooldown = DefaultPassCooldown;
        private static int _crownRushTargetScore = DefaultCrownRushTarget;
        private static float _crownRushMatchDuration = DefaultCrownRushDuration;
        private static int _aiPlayerCount = DefaultAiPlayers;
        private static bool _onlineChatTtsEnabled = true;

        public static event Action OnConfigChanged;

        public static MatchMode CurrentMode
        {
            get
            {
                EnsureLoaded();
                return _currentMode;
            }
            set
            {
                EnsureLoaded();
                if (_currentMode == value) return;
                _currentMode = value;
                PlayerPrefs.SetInt(PrefMatchMode, (int)_currentMode);
                PlayerPrefs.Save();
                OnConfigChanged?.Invoke();
            }
        }

        public static HotPotatoExplosionRule HotPotatoRule
        {
            get
            {
                EnsureLoaded();
                return _hotPotatoRule;
            }
            set
            {
                EnsureLoaded();
                if (_hotPotatoRule == value) return;
                _hotPotatoRule = value;
                PlayerPrefs.SetInt(PrefHotPotatoRule, (int)_hotPotatoRule);
                PlayerPrefs.Save();
                OnConfigChanged?.Invoke();
            }
        }

        public static float HotPotatoBombDuration
        {
            get
            {
                EnsureLoaded();
                return _bombDuration;
            }
            set
            {
                EnsureLoaded();
                float clamped = Mathf.Clamp(value, 5f, 45f);
                if (Mathf.Approximately(_bombDuration, clamped)) return;
                _bombDuration = clamped;
                PlayerPrefs.SetFloat(PrefHotPotatoDuration, _bombDuration);
                PlayerPrefs.Save();
                OnConfigChanged?.Invoke();
            }
        }

        public static float HotPotatoPassCooldown
        {
            get => _passCooldown;
            set => _passCooldown = Mathf.Clamp(value, 0.1f, 5f);
        }

        public static int CrownRushTargetScore
        {
            get
            {
                EnsureLoaded();
                return _crownRushTargetScore;
            }
            set
            {
                EnsureLoaded();
                int clamped = Mathf.Clamp(value, 25, 1000);
                if (_crownRushTargetScore == clamped) return;
                _crownRushTargetScore = clamped;
                PlayerPrefs.SetInt(PrefCrownRushTarget, _crownRushTargetScore);
                PlayerPrefs.Save();
                OnConfigChanged?.Invoke();
            }
        }

        public static float CrownRushMatchDuration
        {
            get
            {
                EnsureLoaded();
                return _crownRushMatchDuration;
            }
            set
            {
                EnsureLoaded();
                float clamped = Mathf.Clamp(value, 30f, 360f);
                if (Mathf.Approximately(_crownRushMatchDuration, clamped)) return;
                _crownRushMatchDuration = clamped;
                PlayerPrefs.SetFloat(PrefCrownRushDuration, _crownRushMatchDuration);
                PlayerPrefs.Save();
                OnConfigChanged?.Invoke();
            }
        }

        public static ArenaMapType CurrentMapType
        {
            get
            {
                EnsureLoaded();
                return _currentMapType;
            }
            set
            {
                EnsureLoaded();
                if (_currentMapType == value) return;
                _currentMapType = value;
                PlayerPrefs.SetInt(PrefMapType, (int)_currentMapType);
                PlayerPrefs.Save();
                OnConfigChanged?.Invoke();
            }
        }

        public static RaceMapType CurrentRaceMapType
        {
            get
            {
                EnsureLoaded();
                return _currentRaceMapType;
            }
            set
            {
                EnsureLoaded();
                if (_currentRaceMapType == value) return;
                _currentRaceMapType = value;
                PlayerPrefs.SetInt(PrefRaceMapType, (int)_currentRaceMapType);
                PlayerPrefs.Save();
                OnConfigChanged?.Invoke();
            }
        }

        public static int AiPlayerCount
        {
            get
            {
                EnsureLoaded();
                return _aiPlayerCount;
            }
            set
            {
                EnsureLoaded();
                int clamped = Mathf.Clamp(value, MinAiPlayers, MaxAiPlayers);
                if (_aiPlayerCount == clamped) return;
                _aiPlayerCount = clamped;
                PlayerPrefs.SetInt(PrefAiPlayerCount, _aiPlayerCount);
                PlayerPrefs.Save();
                OnConfigChanged?.Invoke();
            }
        }

        public static bool IsHotPotato => CurrentMode == MatchMode.HotPotato;
        public static bool IsCrownRush => CurrentMode == MatchMode.CrownRush;
        public static bool IsRaceMode => CurrentMode == MatchMode.RaceMode;
        public static bool IsConstructionRaceMap => CurrentRaceMapType == RaceMapType.ConstructionYard;
        public static bool IsAnyDerbyArenaMap => CurrentMapType == ArenaMapType.DerbyArena || CurrentMapType == ArenaMapType.ToiletArena;
        public static bool IsToiletArena => CurrentMapType == ArenaMapType.ToiletArena && !IsRaceMode;
        // F-045 / F-073: Both Derby arenas and Race Mode share Derby physics, steering, Smash knockback & exaggerated items!
        public static bool IsDerbyArena => IsAnyDerbyArenaMap || IsRaceMode;
        public static bool IsDerbyArenaMapOnly => IsAnyDerbyArenaMap && !IsRaceMode;

        public static void CycleAiPlayerCount(int direction = 1)
        {
            int range = MaxAiPlayers - MinAiPlayers + 1; // 4 values: 0, 1, 2, 3
            int step = direction >= 0 ? 1 : -1;
            int next = ((AiPlayerCount - MinAiPlayers + step) % range + range) % range + MinAiPlayers;
            AiPlayerCount = next;
        }

        public static string GetAiCountDisplayLabel(int aiCount)
        {
            int clamped = Mathf.Clamp(aiCount, MinAiPlayers, MaxAiPlayers);
            return clamped == 0 ? "AI BOTS: OFF (0)" : $"AI BOTS: {clamped}";
        }

        /// <summary>
        /// Computes total active players (1..4) from joined human players and the configured AI bot count (0..3).
        /// </summary>
        public static int ComputeTotalActivePlayers(int humanCount, int aiCount)
        {
            int humans = Mathf.Clamp(humanCount, 1, 4);
            int bots = Mathf.Clamp(aiCount, MinAiPlayers, Mathf.Min(MaxAiPlayers, 4 - humans));
            return Mathf.Clamp(humans + bots, 1, 4);
        }

        public static string GetMapDisplayName(ArenaMapType mapType)
        {
            switch (mapType)
            {
                case ArenaMapType.DerbyArena: return "DERBY ARENA";
                case ArenaMapType.ToiletArena: return "TOILET ARENA";
                default: return "ROAD MODE";
            }
        }

        public static string GetRaceMapDisplayName(RaceMapType raceMapType)
        {
            switch (raceMapType)
            {
                case RaceMapType.ConstructionYard: return "CONSTRUCTION YARD";
                default: return "COASTAL CIRCUIT";
            }
        }

        public static void ToggleRaceMapType()
        {
            CurrentRaceMapType = CurrentRaceMapType == RaceMapType.CoastalCircuit
                ? RaceMapType.ConstructionYard
                : RaceMapType.CoastalCircuit;
        }

        public static void ToggleMapType()
        {
            switch (CurrentMapType)
            {
                case ArenaMapType.Road:
                    CurrentMapType = ArenaMapType.DerbyArena;
                    break;
                case ArenaMapType.DerbyArena:
                    CurrentMapType = ArenaMapType.ToiletArena;
                    break;
                default:
                    CurrentMapType = ArenaMapType.Road;
                    break;
            }
        }

        public static string GetModeDisplayName(MatchMode mode)
        {
            switch (mode)
            {
                case MatchMode.HotPotato: return "HOT POTATO";
                case MatchMode.CrownRush: return "CROWN RUSH";
                case MatchMode.RaceMode: return "RACE MODE";
                default: return "DEATHMATCH";
            }
        }

        private static readonly MatchMode[] SelectableModes =
        {
            MatchMode.Deathmatch,
            MatchMode.CrownRush,
            MatchMode.RaceMode
        };

        public static void CycleMatchMode(int direction = 1)
        {
            // F-024 / F-045: Cycle cleanly across Deathmatch, Crown Rush, and Race Mode (Hot Potato is an item pickup).
            int idx = 0;
            for (int i = 0; i < SelectableModes.Length; i++)
            {
                if (SelectableModes[i] == CurrentMode)
                {
                    idx = i;
                    break;
                }
            }
            int step = direction >= 0 ? 1 : -1;
            int next = (idx + step + SelectableModes.Length) % SelectableModes.Length;
            CurrentMode = SelectableModes[next];
        }

        public static void ToggleMatchMode()
        {
            CycleMatchMode(1);
        }

        public static void CycleCrownRushTargetScore()
        {
            if (CrownRushTargetScore < 200) CrownRushTargetScore = 200;
            else if (CrownRushTargetScore < 300) CrownRushTargetScore = 300;
            else if (CrownRushTargetScore < 400) CrownRushTargetScore = 400;
            else CrownRushTargetScore = 150;
        }

        public static void ToggleHotPotatoRule()
        {
            HotPotatoRule = HotPotatoRule == HotPotatoExplosionRule.EliminateHolder
                ? HotPotatoExplosionRule.LoseLife
                : HotPotatoExplosionRule.EliminateHolder;
        }

        public static void CycleBombDuration()
        {
            if (HotPotatoBombDuration < 12f) HotPotatoBombDuration = 15f;
            else if (HotPotatoBombDuration < 18f) HotPotatoBombDuration = 20f;
            else HotPotatoBombDuration = 10f;
        }

        public static bool OnlineChatTtsEnabled
        {
            get
            {
                EnsureLoaded();
                return _onlineChatTtsEnabled;
            }
            set
            {
                EnsureLoaded();
                if (_onlineChatTtsEnabled == value) return;
                _onlineChatTtsEnabled = value;
                PlayerPrefs.SetInt(PrefOnlineChatTts, _onlineChatTtsEnabled ? 1 : 0);
                PlayerPrefs.Save();
                OnConfigChanged?.Invoke();
            }
        }

        public static void ToggleOnlineChatTts()
        {
            OnlineChatTtsEnabled = !OnlineChatTtsEnabled;
        }

        public static void ResetToDefaults()
        {
            _loaded = true;
            _currentMode = MatchMode.Deathmatch;
            _currentMapType = ArenaMapType.Road;
            _currentRaceMapType = RaceMapType.CoastalCircuit;
            _hotPotatoRule = HotPotatoExplosionRule.EliminateHolder;
            _bombDuration = DefaultBombDuration;
            _passCooldown = DefaultPassCooldown;
            _crownRushTargetScore = DefaultCrownRushTarget;
            _crownRushMatchDuration = DefaultCrownRushDuration;
            _aiPlayerCount = DefaultAiPlayers;
            _onlineChatTtsEnabled = true;
            PlayerPrefs.SetInt(PrefMatchMode, (int)_currentMode);
            PlayerPrefs.SetInt(PrefMapType, (int)_currentMapType);
            PlayerPrefs.SetInt(PrefRaceMapType, (int)_currentRaceMapType);
            PlayerPrefs.SetInt(PrefHotPotatoRule, (int)_hotPotatoRule);
            PlayerPrefs.SetFloat(PrefHotPotatoDuration, _bombDuration);
            PlayerPrefs.SetInt(PrefCrownRushTarget, _crownRushTargetScore);
            PlayerPrefs.SetFloat(PrefCrownRushDuration, _crownRushMatchDuration);
            PlayerPrefs.SetInt(PrefAiPlayerCount, _aiPlayerCount);
            PlayerPrefs.SetInt(PrefOnlineChatTts, 1);
            PlayerPrefs.Save();
            OnConfigChanged?.Invoke();
        }

        private static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            _currentMode = (MatchMode)Mathf.Clamp(PlayerPrefs.GetInt(PrefMatchMode, (int)MatchMode.Deathmatch), 0, 3);
            // F-024: Upgrade any legacy saved HotPotato mode cleanly to Deathmatch (Hot Potato is now an item pickup).
            if (_currentMode == MatchMode.HotPotato)
                _currentMode = MatchMode.Deathmatch;
            _currentMapType = (ArenaMapType)Mathf.Clamp(PlayerPrefs.GetInt(PrefMapType, (int)ArenaMapType.Road), 0, 2);
            _currentRaceMapType = (RaceMapType)Mathf.Clamp(PlayerPrefs.GetInt(PrefRaceMapType, (int)RaceMapType.CoastalCircuit), 0, 1);
            _hotPotatoRule = (HotPotatoExplosionRule)Mathf.Clamp(
                PlayerPrefs.GetInt(PrefHotPotatoRule, (int)HotPotatoExplosionRule.EliminateHolder), 0, 1);
            _bombDuration = Mathf.Clamp(PlayerPrefs.GetFloat(PrefHotPotatoDuration, DefaultBombDuration), 5f, 45f);
            _crownRushTargetScore = Mathf.Clamp(PlayerPrefs.GetInt(PrefCrownRushTarget, DefaultCrownRushTarget), 25, 1000);
            _crownRushMatchDuration = Mathf.Clamp(PlayerPrefs.GetFloat(PrefCrownRushDuration, DefaultCrownRushDuration), 30f, 360f);
            _aiPlayerCount = Mathf.Clamp(PlayerPrefs.GetInt(PrefAiPlayerCount, DefaultAiPlayers), MinAiPlayers, MaxAiPlayers);
            _onlineChatTtsEnabled = PlayerPrefs.GetInt(PrefOnlineChatTts, 1) != 0;
        }
    }
}
