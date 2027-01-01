using System;
using UnityEngine;

namespace MotorBrawl.Core
{
    public enum MatchMode
    {
        Deathmatch = 0,
        HotPotato = 1,
        CrownRush = 2,
        RaceMode = 3,
        Scrap = 4
    }

    public enum ArenaMapType
    {
        Road = 0,
        DerbyArena = 1,
        ToiletArena = 2,
        FallingPlatforms = 3,
        VolcanoArena = 4,
        IceArena = 5,
        RooftopArena = 6,
        PirateArena = 7,
        BuilderArena = 8,
        FryingPanArena = 9,
        PoolTableArena = 10,
        SoccerArena = 11,
        NukeDeskArena = 12
    }

    public enum RaceMapType
    {
        CoastalCircuit = 0,
        ConstructionYard = 1,
        DesertCanyon = 2,
        SnowCircuit = 3,
        NeonCircuit = 4,
        CustomCircuit = 5,
        WipeoutCircuit = 6,
        KitchenCircuit = 7,
        PinballCircuit = 8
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
        private const string PrefRandomMatch = "MotorBrawl_RandomMatch";
        private const string PrefRandomMap = "MotorBrawl_RandomMap";
        private const string PrefTournamentMode = "MotorBrawl_TournamentMode";
        private const string PrefTournamentRounds = "MotorBrawl_TournamentRounds";
        private const string PrefTournamentCup = "MotorBrawl_TournamentCup";
        private const string PrefScrapDifficulty = "MotorBrawl_ScrapDifficulty";
        private const string PrefHotPotatoRule = "MotorBrawl_HotPotatoRule";
        private const string PrefHotPotatoDuration = "MotorBrawl_HotPotatoDuration";
        private const string PrefCrownRushTarget = "MotorBrawl_CrownRushTarget_v2";
        private const string PrefCrownRushDuration = "MotorBrawl_CrownRushDuration_v2";
        private const string PrefAiPlayerCount = "MotorBrawl_AiPlayerCount";
        private const string PrefScrapAiPlayerCount = "MotorBrawl_ScrapAiPlayerCount";
        private const string PrefOnlineChatTts = "MotorBrawl_OnlineChatTts";

        public const float DefaultBombDuration = 15f;
        public const float DefaultPassCooldown = 0.75f;
        public const int DefaultCrownRushTarget = CrownRushEngine.DefaultTargetScore;
        public const float DefaultCrownRushDuration = CrownRushEngine.DefaultMatchDuration;
        public const int MinAiPlayers = 0;
        public const int MaxAiPlayers = 3;
        public const int DefaultAiPlayers = 3;
        public const int DefaultScrapAiPlayers = 0; // F-194: FERRALLA / SCRAP defaults to 0 AI bots (pure 1-4 player co-op; opt-in 1-3 bots!)
        public const int HotPotatoBombPvpRollWeight = 18;   // F-198: Rare ~2.2% roll weight in Derby & Road Mode (vs ~100 for standard items)
        public const int HotPotatoBombScrapRollWeight = 100; // Standard weight in SCRAP co-op (passes onto enemies for 120 AoE!)
        public const bool ScrapOnlineEnabled = true; // F-187 (M4): Online co-op SCRAP enabled!

        private static bool _loaded;
        private static MatchMode _currentMode = MatchMode.Deathmatch;
        private static ArenaMapType _currentMapType = ArenaMapType.Road;
        private static RaceMapType _currentRaceMapType = RaceMapType.CoastalCircuit;
        private static bool _randomMatchEnabled;
        private static bool _randomMapEnabled;
        private static bool _tournamentModeEnabled;
        private static int _tournamentRoundCount = TournamentEngine.DefaultRounds;
        private static TournamentCupPreset _tournamentCup = TournamentCupPreset.AllModesGrandPrix;
        private static ScrapDifficulty _scrapDifficulty = ScrapDifficulty.Normal;
        private static int _lastRandomComboIndex = -1;
        private static int _lastRandomMapIndex = -1;
        private static HotPotatoExplosionRule _hotPotatoRule = HotPotatoExplosionRule.EliminateHolder;
        private static float _bombDuration = DefaultBombDuration;
        private static float _passCooldown = DefaultPassCooldown;
        private static int _crownRushTargetScore = DefaultCrownRushTarget;
        private static float _crownRushMatchDuration = DefaultCrownRushDuration;
        private static int _aiPlayerCount = DefaultAiPlayers;
        private static int _scrapAiPlayerCount = DefaultScrapAiPlayers;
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
                float safeVal = (float.IsNaN(value) || float.IsInfinity(value)) ? DefaultBombDuration : value;
                float clamped = Mathf.Clamp(safeVal, 5f, 45f);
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
            set => _passCooldown = Mathf.Clamp((float.IsNaN(value) || float.IsInfinity(value)) ? DefaultPassCooldown : value, 0.1f, 5f);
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
                float safeVal = (float.IsNaN(value) || float.IsInfinity(value)) ? DefaultCrownRushDuration : value;
                float clamped = Mathf.Clamp(safeVal, 30f, 360f);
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

        public static int ScrapAiPlayerCount
        {
            get
            {
                EnsureLoaded();
                return _scrapAiPlayerCount;
            }
            set
            {
                EnsureLoaded();
                int clamped = Mathf.Clamp(value, MinAiPlayers, MaxAiPlayers);
                if (_scrapAiPlayerCount == clamped) return;
                _scrapAiPlayerCount = clamped;
                PlayerPrefs.SetInt(PrefScrapAiPlayerCount, _scrapAiPlayerCount);
                PlayerPrefs.Save();
                OnConfigChanged?.Invoke();
            }
        }

        /// <summary>
        /// F-194: Returns the configured AI bot count for the active mode (SCRAP defaults to 0 / OFF; PvP modes default to 3).
        /// </summary>
        public static int EffectiveAiPlayerCount => IsScrapMode ? ScrapAiPlayerCount : AiPlayerCount;

        public static void SetEffectiveAiPlayerCount(int value)
        {
            if (IsScrapMode) ScrapAiPlayerCount = value;
            else AiPlayerCount = value;
        }

        public static void CycleEffectiveAiPlayerCount(int direction = 1)
        {
            int cur = EffectiveAiPlayerCount;
            int range = MaxAiPlayers - MinAiPlayers + 1;
            int step = direction >= 0 ? 1 : -1;
            int next = ((cur - MinAiPlayers + step) % range + range) % range + MinAiPlayers;
            SetEffectiveAiPlayerCount(next);
        }

        public static bool IsRandomMatchEnabled
        {
            get
            {
                EnsureLoaded();
                return _randomMatchEnabled;
            }
            set
            {
                EnsureLoaded();
                bool changed = _randomMatchEnabled != value || (value && _tournamentModeEnabled);
                if (!changed) return;
                _randomMatchEnabled = value;
                if (_randomMatchEnabled)
                    _tournamentModeEnabled = false;
                PlayerPrefs.SetInt(PrefRandomMatch, _randomMatchEnabled ? 1 : 0);
                PlayerPrefs.SetInt(PrefTournamentMode, _tournamentModeEnabled ? 1 : 0);
                PlayerPrefs.Save();
                OnConfigChanged?.Invoke();
            }
        }

        public static bool IsRandomMapEnabled
        {
            get
            {
                EnsureLoaded();
                return _randomMapEnabled;
            }
            set
            {
                EnsureLoaded();
                if (_randomMapEnabled == value) return;
                _randomMapEnabled = value;
                PlayerPrefs.SetInt(PrefRandomMap, _randomMapEnabled ? 1 : 0);
                PlayerPrefs.Save();
                OnConfigChanged?.Invoke();
            }
        }

        public static void SelectExplicitArenaMap(ArenaMapType mapType)
        {
            EnsureLoaded();
            bool changed = _randomMapEnabled || _currentMapType != mapType;
            _randomMapEnabled = false;
            _currentMapType = mapType;
            PlayerPrefs.SetInt(PrefRandomMap, 0);
            PlayerPrefs.SetInt(PrefMapType, (int)_currentMapType);
            PlayerPrefs.Save();
            if (changed) OnConfigChanged?.Invoke();
        }

        /// <summary>
        /// F-263: Neon Speedway and Kitchen Chaos are disabled from playable Race Mode selection, cycling, Random, and Tournaments.
        /// </summary>
        public static bool IsRaceMapSelectable(RaceMapType raceMapType)
        {
            return raceMapType != RaceMapType.NeonCircuit && raceMapType != RaceMapType.KitchenCircuit;
        }

        private static readonly RaceMapType[] SelectableRaceMaps =
        {
            RaceMapType.CoastalCircuit,
            RaceMapType.ConstructionYard,
            RaceMapType.DesertCanyon,
            RaceMapType.SnowCircuit,
            RaceMapType.WipeoutCircuit,
            RaceMapType.PinballCircuit,
            RaceMapType.CustomCircuit
        };

        public static void SelectExplicitRaceMap(RaceMapType raceMapType)
        {
            EnsureLoaded();
            if (!IsRaceMapSelectable(raceMapType))
                raceMapType = RaceMapType.CoastalCircuit;
            bool changed = _randomMapEnabled || _currentRaceMapType != raceMapType;
            _randomMapEnabled = false;
            _currentRaceMapType = raceMapType;
            PlayerPrefs.SetInt(PrefRandomMap, 0);
            PlayerPrefs.SetInt(PrefRaceMapType, (int)_currentRaceMapType);
            PlayerPrefs.Save();
            if (changed) OnConfigChanged?.Invoke();
        }

        /// <summary>
        /// F-241 / F-263: Cycles across all active selectable maps for the active mode PLUS a final "Random Map" slot!
        /// </summary>
        public static void CycleMapOrRandom()
        {
            EnsureLoaded();
            if (IsRaceMode)
            {
                if (_randomMapEnabled)
                {
                    SelectExplicitRaceMap(SelectableRaceMaps[0]);
                }
                else
                {
                    int curIdx = Array.IndexOf(SelectableRaceMaps, _currentRaceMapType);
                    if (curIdx < 0 || curIdx >= SelectableRaceMaps.Length - 1)
                        IsRandomMapEnabled = true;
                    else
                        SelectExplicitRaceMap(SelectableRaceMaps[curIdx + 1]);
                }
            }
            else
            {
                if (_randomMapEnabled)
                {
                    SelectExplicitArenaMap(ArenaMapType.Road);
                }
                else if (_currentMapType == ArenaMapType.NukeDeskArena)
                {
                    IsRandomMapEnabled = true;
                }
                else
                {
                    SelectExplicitArenaMap((ArenaMapType)((int)_currentMapType + 1));
                }
            }
        }

        /// <summary>
        /// F-241: Rolls a fresh random map strictly within the active concrete mode (8 Arenas for Deathmatch/CrownRush,
        /// 5 Circuits for Race Mode) while preserving CurrentMode and keeping IsRandomMapEnabled = true for rematches!
        /// </summary>
        public static string RollRandomMapForCurrentMode(System.Random rng = null)
        {
            EnsureLoaded();
            if (IsRaceMode)
            {
                // F-259 / F-263: Active instant-play Race circuit pool (excludes CustomCircuit & disabled Neon/Kitchen!)
                RaceMapType[] instantRaces =
                {
                    RaceMapType.CoastalCircuit, RaceMapType.ConstructionYard,
                    RaceMapType.DesertCanyon, RaceMapType.SnowCircuit,
                    RaceMapType.WipeoutCircuit, RaceMapType.PinballCircuit
                };
                int picked = 0;
                for (int attempt = 0; attempt < 6; attempt++)
                {
                    picked = rng != null ? rng.Next(0, instantRaces.Length) : UnityEngine.Random.Range(0, instantRaces.Length);
                    if (rng != null || picked != _lastRandomMapIndex) break;
                }
                _lastRandomMapIndex = picked;
                _currentRaceMapType = instantRaces[picked];
                PlayerPrefs.SetInt(PrefRaceMapType, (int)_currentRaceMapType);
                PlayerPrefs.Save();
                OnConfigChanged?.Invoke();
                return $"{GetModeDisplayName(_currentMode)} - {GetRaceMapDisplayName(_currentRaceMapType)}";
            }
            else
            {
                // Instant-play Arena pool (excludes explicit-only BuilderArena so Random stays instant action!)
                ArenaMapType[] instantArenas =
                {
                    ArenaMapType.Road, ArenaMapType.DerbyArena, ArenaMapType.ToiletArena,
                    ArenaMapType.FallingPlatforms, ArenaMapType.VolcanoArena, ArenaMapType.IceArena,
                    ArenaMapType.RooftopArena, ArenaMapType.PirateArena,
                    ArenaMapType.FryingPanArena, ArenaMapType.PoolTableArena,
                    ArenaMapType.SoccerArena, ArenaMapType.NukeDeskArena
                };
                int picked = 0;
                for (int attempt = 0; attempt < 6; attempt++)
                {
                    picked = rng != null ? rng.Next(0, instantArenas.Length) : UnityEngine.Random.Range(0, instantArenas.Length);
                    if (rng != null || picked != _lastRandomMapIndex) break;
                }
                _lastRandomMapIndex = picked;
                _currentMapType = instantArenas[picked];
                PlayerPrefs.SetInt(PrefMapType, (int)_currentMapType);
                PlayerPrefs.Save();
                OnConfigChanged?.Invoke();
                return $"{GetModeDisplayName(_currentMode)} - {GetMapDisplayName(_currentMapType)}";
            }
        }

        public static bool IsTournamentModeEnabled
        {
            get
            {
                EnsureLoaded();
                return _tournamentModeEnabled;
            }
            set
            {
                EnsureLoaded();
                bool changed = _tournamentModeEnabled != value || (value && _randomMatchEnabled);
                if (!changed) return;
                _tournamentModeEnabled = value;
                if (_tournamentModeEnabled)
                    _randomMatchEnabled = false;
                PlayerPrefs.SetInt(PrefTournamentMode, _tournamentModeEnabled ? 1 : 0);
                PlayerPrefs.SetInt(PrefRandomMatch, _randomMatchEnabled ? 1 : 0);
                PlayerPrefs.Save();
                OnConfigChanged?.Invoke();
            }
        }

        public static int TournamentRoundCount
        {
            get
            {
                EnsureLoaded();
                return _tournamentRoundCount;
            }
            set
            {
                EnsureLoaded();
                int clamped = Mathf.Clamp(value, TournamentEngine.MinRounds, TournamentEngine.MaxRounds);
                if (_tournamentRoundCount == clamped) return;
                _tournamentRoundCount = clamped;
                PlayerPrefs.SetInt(PrefTournamentRounds, _tournamentRoundCount);
                PlayerPrefs.Save();
                OnConfigChanged?.Invoke();
            }
        }

        public static TournamentCupPreset CurrentTournamentCup
        {
            get
            {
                EnsureLoaded();
                return _tournamentCup;
            }
            set
            {
                EnsureLoaded();
                TournamentCupPreset clamped = (TournamentCupPreset)Mathf.Clamp((int)value, 0, 5);
                if (_tournamentCup == clamped) return;
                _tournamentCup = clamped;
                PlayerPrefs.SetInt(PrefTournamentCup, (int)_tournamentCup);
                PlayerPrefs.Save();
                OnConfigChanged?.Invoke();
            }
        }

        public static void CycleTournamentRoundCount(int direction = 1)
        {
            int range = TournamentEngine.MaxRounds - TournamentEngine.MinRounds + 1;
            int step = direction >= 0 ? 1 : -1;
            int next = ((TournamentRoundCount - TournamentEngine.MinRounds + step) % range + range) % range + TournamentEngine.MinRounds;
            TournamentRoundCount = next;
        }

        public static void CycleTournamentCupPreset(int direction = 1)
        {
            const int presetCount = 6;
            int step = direction >= 0 ? 1 : -1;
            int next = (((int)CurrentTournamentCup + step) % presetCount + presetCount) % presetCount;
            CurrentTournamentCup = (TournamentCupPreset)next;
        }

        /// <summary>
        /// F-173: Applies a tournament round's concrete Mode + Map while keeping Tournament Mode enabled.
        /// </summary>
        public static void ApplyTournamentRoundConfig(MatchMode mode, ArenaMapType arenaMap, RaceMapType raceMap)
        {
            EnsureLoaded();
            _currentMode = mode;
            _currentMapType = arenaMap;
            _currentRaceMapType = raceMap;
            _tournamentModeEnabled = true;
            _randomMatchEnabled = false;
            PlayerPrefs.SetInt(PrefMatchMode, (int)_currentMode);
            PlayerPrefs.SetInt(PrefMapType, (int)_currentMapType);
            PlayerPrefs.SetInt(PrefRaceMapType, (int)_currentRaceMapType);
            PlayerPrefs.SetInt(PrefTournamentMode, 1);
            PlayerPrefs.SetInt(PrefRandomMatch, 0);
            PlayerPrefs.Save();
            OnConfigChanged?.Invoke();
        }

        public static ScrapDifficulty CurrentScrapDifficulty
        {
            get
            {
                EnsureLoaded();
                return _scrapDifficulty;
            }
            set
            {
                EnsureLoaded();
                ScrapDifficulty clamped = (ScrapDifficulty)Mathf.Clamp((int)value, 0, 4);
                if (_scrapDifficulty == clamped) return;
                _scrapDifficulty = clamped;
                PlayerPrefs.SetInt(PrefScrapDifficulty, (int)_scrapDifficulty);
                PlayerPrefs.Save();
                OnConfigChanged?.Invoke();
            }
        }

        public static void CycleScrapDifficulty(int direction = 1)
        {
            const int diffCount = 5;
            int step = direction >= 0 ? 1 : -1;
            int next = (((int)CurrentScrapDifficulty + step) % diffCount + diffCount) % diffCount;
            CurrentScrapDifficulty = (ScrapDifficulty)next;
        }

        public static bool IsHotPotato => CurrentMode == MatchMode.HotPotato;
        public static bool IsCrownRush => CurrentMode == MatchMode.CrownRush;
        public static bool IsRaceMode => CurrentMode == MatchMode.RaceMode;
        public static bool IsScrapMode => CurrentMode == MatchMode.Scrap;
        /// <summary>
        /// F-206: Co-op (FERRALLA / SCRAP) and Crown Rush use infinite lives (HP/revive or Crown timer),
        /// so top-right PlayersHUD cards hide the 3 stock life icons and compact down to item-only badges.
        /// </summary>
        public static bool ShouldHidePlayerLivesHud => IsScrapMode || IsCrownRush;
        public static bool IsConstructionRaceMap => CurrentRaceMapType == RaceMapType.ConstructionYard;
        public static bool IsSnowRaceMap => IsRaceMode && CurrentRaceMapType == RaceMapType.SnowCircuit;
        public static bool IsCustomRaceMap => IsRaceMode && CurrentRaceMapType == RaceMapType.CustomCircuit;
        public static bool IsAnyDerbyArenaMap =>
            IsScrapMode
            || CurrentMapType == ArenaMapType.DerbyArena
            || CurrentMapType == ArenaMapType.ToiletArena
            || CurrentMapType == ArenaMapType.FallingPlatforms
            || CurrentMapType == ArenaMapType.VolcanoArena
            || CurrentMapType == ArenaMapType.IceArena
            || CurrentMapType == ArenaMapType.RooftopArena
            || CurrentMapType == ArenaMapType.PirateArena
            || CurrentMapType == ArenaMapType.BuilderArena
            || CurrentMapType == ArenaMapType.FryingPanArena
            || CurrentMapType == ArenaMapType.PoolTableArena
            || CurrentMapType == ArenaMapType.SoccerArena
            || CurrentMapType == ArenaMapType.NukeDeskArena;
        public static bool IsToiletArena => CurrentMapType == ArenaMapType.ToiletArena && !IsRaceMode && !IsScrapMode;
        public static bool IsFallingPlatformsArena => CurrentMapType == ArenaMapType.FallingPlatforms && !IsRaceMode && !IsScrapMode;
        public static bool IsVolcanoArena => CurrentMapType == ArenaMapType.VolcanoArena && !IsRaceMode && !IsScrapMode;
        public static bool IsIceArena => CurrentMapType == ArenaMapType.IceArena && !IsRaceMode && !IsScrapMode;
        public static bool IsRooftopArena => CurrentMapType == ArenaMapType.RooftopArena && !IsRaceMode && !IsScrapMode;
        public static bool IsPirateArena => CurrentMapType == ArenaMapType.PirateArena && !IsRaceMode && !IsScrapMode;
        public static bool IsBuilderArena => CurrentMapType == ArenaMapType.BuilderArena && !IsRaceMode && !IsScrapMode;
        public static bool IsFryingPanArena => CurrentMapType == ArenaMapType.FryingPanArena && !IsRaceMode && !IsScrapMode;
        public static bool IsPoolTableArena => CurrentMapType == ArenaMapType.PoolTableArena && !IsRaceMode && !IsScrapMode;
        public static bool IsSoccerArena => CurrentMapType == ArenaMapType.SoccerArena && !IsRaceMode && !IsScrapMode;
        public static bool IsNukeDeskArena => CurrentMapType == ArenaMapType.NukeDeskArena && !IsRaceMode && !IsScrapMode;
        // F-045 / F-073 / F-186 / F-187 / F-238: Derby arenas, Race Mode, and Scrap Co-op share Derby handling & Smash physics!
        public static bool IsDerbyArena => IsAnyDerbyArenaMap || IsRaceMode;
        public static bool IsDerbyArenaMapOnly => IsAnyDerbyArenaMap && !IsRaceMode;

        public static void CycleAiPlayerCount(int direction = 1)
        {
            int range = MaxAiPlayers - MinAiPlayers + 1; // 4 values: 0, 1, 2, 3
            int step = direction >= 0 ? 1 : -1;
            int next = ((AiPlayerCount - MinAiPlayers + step) % range + range) % range + MinAiPlayers;
            AiPlayerCount = next;
        }

        public static int GetHotPotatoBombRollWeight(bool isScrapMode)
        {
            return isScrapMode ? HotPotatoBombScrapRollWeight : HotPotatoBombPvpRollWeight;
        }

        public static string GetAiCountDisplayLabel(int aiCount)
        {
            int clamped = Mathf.Clamp(aiCount, MinAiPlayers, MaxAiPlayers);
            return clamped == 0 ? "AI BOTS: OFF (0)" : $"AI BOTS: {clamped}";
        }

        public static string GetScrapAiCountDisplayLabel(int aiCount)
        {
            int clamped = Mathf.Clamp(aiCount, MinAiPlayers, MaxAiPlayers);
            return clamped == 0 ? "AI BOTS: AUTO (1 SOLO)" : $"AI BOTS: {clamped}";
        }

        /// <summary>
        /// Computes total active players (1..4) from joined human players and the configured AI bot count (0..3).
        /// F-195: In SCRAP co-op, solo play (1 human) always includes at least 1 co-op AI teammate,
        /// while 2-4 human players can play with 0 CPUs.
        /// </summary>
        public static int ComputeTotalActivePlayers(int humanCount, int aiCount)
        {
            int humans = Mathf.Clamp(humanCount, 1, 4);
            int minBots = (IsScrapMode && humans == 1) ? 1 : MinAiPlayers;
            int bots = Mathf.Clamp(aiCount, minBots, Mathf.Min(MaxAiPlayers, 4 - humans));
            return Mathf.Clamp(humans + bots, 1, 4);
        }

        public static string GetMapDisplayName(ArenaMapType mapType)
        {
            switch (mapType)
            {
                case ArenaMapType.DerbyArena: return "DERBY ARENA";
                case ArenaMapType.ToiletArena: return "TOILET ARENA";
                case ArenaMapType.FallingPlatforms: return "FALLING PLATFORMS";
                case ArenaMapType.VolcanoArena: return "VOLCANO CRATER";
                case ArenaMapType.IceArena: return "ICE GLACIER";
                case ArenaMapType.RooftopArena: return "NEON ROOFTOP";
                case ArenaMapType.PirateArena: return "PIRATE GALLEON";
                case ArenaMapType.BuilderArena: return "CREATIVE ARENA";
                case ArenaMapType.FryingPanArena: return "FRYING PAN";
                case ArenaMapType.PoolTableArena: return "POOL TABLE";
                case ArenaMapType.SoccerArena: return "SOCCER STADIUM";
                case ArenaMapType.NukeDeskArena: return "NUKE DESK";
                default: return "ROAD MODE";
            }
        }

        public static string GetRaceMapDisplayName(RaceMapType raceMapType)
        {
            switch (raceMapType)
            {
                case RaceMapType.ConstructionYard: return "CONSTRUCTION YARD";
                case RaceMapType.DesertCanyon: return "DESERT CANYON";
                case RaceMapType.SnowCircuit: return "ALPINE SNOW PASS";
                case RaceMapType.NeonCircuit: return "NEON SPEEDWAY";
                case RaceMapType.CustomCircuit: return "CREATIVE CIRCUIT";
                case RaceMapType.WipeoutCircuit: return "WIPEOUT CARNIVAL";
                case RaceMapType.KitchenCircuit: return "KITCHEN CHAOS";
                case RaceMapType.PinballCircuit: return "PINBALL MADNESS";
                default: return "COASTAL CIRCUIT";
            }
        }

        public static void ToggleRaceMapType()
        {
            int curIdx = Array.IndexOf(SelectableRaceMaps, CurrentRaceMapType);
            int nextIdx = (curIdx < 0) ? 0 : ((curIdx + 1) % SelectableRaceMaps.Length);
            CurrentRaceMapType = SelectableRaceMaps[nextIdx];
        }

        public static void ToggleMapType()
        {
            int next = (((int)CurrentMapType + 1) % 13);
            CurrentMapType = (ArenaMapType)next;
        }

        public static string GetModeDisplayName(MatchMode mode)
        {
            switch (mode)
            {
                case MatchMode.HotPotato: return "HOT POTATO";
                case MatchMode.CrownRush: return "CROWN RUSH";
                case MatchMode.RaceMode: return "RACE MODE";
                case MatchMode.Scrap: return "SCRAP";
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

        public static string GetActiveConcreteMapDisplayName()
        {
            if (IsScrapMode) return "SCRAPYARD";
            return IsRaceMode
                ? GetRaceMapDisplayName(CurrentRaceMapType)
                : GetMapDisplayName(CurrentMapType);
        }

        public static void SelectExplicitMode(MatchMode mode)
        {
            EnsureLoaded();
            bool changed = _randomMatchEnabled || _tournamentModeEnabled || _currentMode != mode;
            _randomMatchEnabled = false;
            _tournamentModeEnabled = false;
            _currentMode = mode;
            PlayerPrefs.SetInt(PrefRandomMatch, 0);
            PlayerPrefs.SetInt(PrefRandomMap, 0);
            PlayerPrefs.SetInt(PrefTournamentMode, 0);
            PlayerPrefs.SetInt(PrefMatchMode, (int)_currentMode);
            PlayerPrefs.Save();
            if (changed) OnConfigChanged?.Invoke();
        }

        public static void SelectRandomMatchMode()
        {
            IsRandomMatchEnabled = true;
        }

        public static void SelectTournamentMode()
        {
            IsTournamentModeEnabled = true;
        }

        /// <summary>
        /// F-084 / F-173 / F-187: Cycles Multiplayer mode selection across Deathmatch -> Crown Rush -> Race Mode
        /// -> Random -> Tournament (-> Scrap when includeScrap is true) -> Deathmatch.
        /// </summary>
        public static void CycleMultiplayerModeSelection(int direction = 1, bool includeScrap = true)
        {
            EnsureLoaded();
            int curSlot = 0;
            if (_tournamentModeEnabled)
            {
                curSlot = SelectableModes.Length + 1;
            }
            else if (_randomMatchEnabled)
            {
                curSlot = SelectableModes.Length;
            }
            else if (_currentMode == MatchMode.Scrap)
            {
                curSlot = includeScrap ? (SelectableModes.Length + 2) : 0;
            }
            else
            {
                for (int i = 0; i < SelectableModes.Length; i++)
                {
                    if (SelectableModes[i] == _currentMode)
                    {
                        curSlot = i;
                        break;
                    }
                }
            }

            int totalSlots = SelectableModes.Length + (includeScrap ? 3 : 2); // Random, Tournament, (+ Scrap)
            int step = direction >= 0 ? 1 : -1;
            int nextSlot = (curSlot + step + totalSlots) % totalSlots;

            if (nextSlot == SelectableModes.Length)
                SelectRandomMatchMode();
            else if (nextSlot == SelectableModes.Length + 1)
                SelectTournamentMode();
            else if (includeScrap && nextSlot == SelectableModes.Length + 2)
                SelectExplicitMode(MatchMode.Scrap);
            else
                SelectExplicitMode(SelectableModes[nextSlot]);
        }

        private static readonly (MatchMode Mode, ArenaMapType ArenaMap, RaceMapType RaceMap)[] RandomMatchCombos =
        {
            (MatchMode.Deathmatch, ArenaMapType.Road,             RaceMapType.CoastalCircuit),
            (MatchMode.Deathmatch, ArenaMapType.DerbyArena,       RaceMapType.CoastalCircuit),
            (MatchMode.Deathmatch, ArenaMapType.ToiletArena,      RaceMapType.CoastalCircuit),
            (MatchMode.Deathmatch, ArenaMapType.FallingPlatforms, RaceMapType.CoastalCircuit),
            (MatchMode.Deathmatch, ArenaMapType.VolcanoArena,     RaceMapType.CoastalCircuit),
            (MatchMode.Deathmatch, ArenaMapType.IceArena,         RaceMapType.CoastalCircuit),
            (MatchMode.Deathmatch, ArenaMapType.RooftopArena,     RaceMapType.CoastalCircuit),
            (MatchMode.Deathmatch, ArenaMapType.PirateArena,      RaceMapType.CoastalCircuit),
            (MatchMode.Deathmatch, ArenaMapType.FryingPanArena,   RaceMapType.CoastalCircuit),
            (MatchMode.Deathmatch, ArenaMapType.PoolTableArena,   RaceMapType.CoastalCircuit),
            (MatchMode.Deathmatch, ArenaMapType.SoccerArena,      RaceMapType.CoastalCircuit),
            (MatchMode.Deathmatch, ArenaMapType.NukeDeskArena,    RaceMapType.CoastalCircuit),
            (MatchMode.CrownRush,  ArenaMapType.Road,             RaceMapType.CoastalCircuit),
            (MatchMode.CrownRush,  ArenaMapType.DerbyArena,       RaceMapType.CoastalCircuit),
            (MatchMode.CrownRush,  ArenaMapType.ToiletArena,      RaceMapType.CoastalCircuit),
            (MatchMode.CrownRush,  ArenaMapType.FallingPlatforms, RaceMapType.CoastalCircuit),
            (MatchMode.CrownRush,  ArenaMapType.VolcanoArena,     RaceMapType.CoastalCircuit),
            (MatchMode.CrownRush,  ArenaMapType.IceArena,         RaceMapType.CoastalCircuit),
            (MatchMode.CrownRush,  ArenaMapType.RooftopArena,     RaceMapType.CoastalCircuit),
            (MatchMode.CrownRush,  ArenaMapType.PirateArena,      RaceMapType.CoastalCircuit),
            (MatchMode.CrownRush,  ArenaMapType.FryingPanArena,   RaceMapType.CoastalCircuit),
            (MatchMode.CrownRush,  ArenaMapType.PoolTableArena,   RaceMapType.CoastalCircuit),
            (MatchMode.CrownRush,  ArenaMapType.SoccerArena,      RaceMapType.CoastalCircuit),
            (MatchMode.CrownRush,  ArenaMapType.NukeDeskArena,    RaceMapType.CoastalCircuit),
            (MatchMode.RaceMode,   ArenaMapType.Road,             RaceMapType.CoastalCircuit),
            (MatchMode.RaceMode,   ArenaMapType.Road,             RaceMapType.ConstructionYard),
            (MatchMode.RaceMode,   ArenaMapType.Road,             RaceMapType.DesertCanyon),
            (MatchMode.RaceMode,   ArenaMapType.Road,             RaceMapType.SnowCircuit),
            (MatchMode.RaceMode,   ArenaMapType.Road,             RaceMapType.WipeoutCircuit),
            (MatchMode.RaceMode,   ArenaMapType.Road,             RaceMapType.PinballCircuit),
        };

        public static int RandomComboCount => RandomMatchCombos.Length;

        /// <summary>
        /// F-084 / F-186 / F-238 / F-259 / F-263: Rolls a random playable Multiplayer mode & matching map across all 30 active combos
        /// (giving each of the 3 modes equal 1/3 probability, then picking uniformly among its 12 arenas or 6 active instant circuits).
        /// Keeps IsRandomMatchEnabled true so the next match rolls a fresh surprise combo!
        /// </summary>
        public static string RollRandomMatch(System.Random rng = null)
        {
            EnsureLoaded();
            int pickedIdx = 0;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                int modeBucket = rng != null ? rng.Next(0, 3) : UnityEngine.Random.Range(0, 3);
                if (modeBucket == 0)
                    pickedIdx = rng != null ? rng.Next(0, 12) : UnityEngine.Random.Range(0, 12); // Deathmatch: 12 instant arenas
                else if (modeBucket == 1)
                    pickedIdx = 12 + (rng != null ? rng.Next(0, 12) : UnityEngine.Random.Range(0, 12)); // CrownRush: 12 instant arenas
                else
                    pickedIdx = 24 + (rng != null ? rng.Next(0, 6) : UnityEngine.Random.Range(0, 6)); // RaceMode: 6 active instant circuits

                if (rng != null || pickedIdx != _lastRandomComboIndex)
                    break;
            }

            _lastRandomComboIndex = pickedIdx;
            var combo = RandomMatchCombos[pickedIdx];

            _currentMode = combo.Mode;
            _currentMapType = combo.ArenaMap;
            _currentRaceMapType = combo.RaceMap;
            PlayerPrefs.SetInt(PrefMatchMode, (int)_currentMode);
            PlayerPrefs.SetInt(PrefMapType, (int)_currentMapType);
            PlayerPrefs.SetInt(PrefRaceMapType, (int)_currentRaceMapType);
            PlayerPrefs.Save();
            OnConfigChanged?.Invoke();

            return $"{GetModeDisplayName(combo.Mode)} - {GetActiveConcreteMapDisplayName()}";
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
            _randomMatchEnabled = false;
            _randomMapEnabled = false;
            _tournamentModeEnabled = false;
            _tournamentRoundCount = TournamentEngine.DefaultRounds;
            _tournamentCup = TournamentCupPreset.AllModesGrandPrix;
            _scrapDifficulty = ScrapDifficulty.Normal;
            _lastRandomComboIndex = -1;
            _lastRandomMapIndex = -1;
            TournamentSession.EndTournament();
            _hotPotatoRule = HotPotatoExplosionRule.EliminateHolder;
            _bombDuration = DefaultBombDuration;
            _passCooldown = DefaultPassCooldown;
            _crownRushTargetScore = DefaultCrownRushTarget;
            _crownRushMatchDuration = DefaultCrownRushDuration;
            _aiPlayerCount = DefaultAiPlayers;
            _scrapAiPlayerCount = DefaultScrapAiPlayers;
            _onlineChatTtsEnabled = true;
            PlayerPrefs.SetInt(PrefMatchMode, (int)_currentMode);
            PlayerPrefs.SetInt(PrefMapType, (int)_currentMapType);
            PlayerPrefs.SetInt(PrefRaceMapType, (int)_currentRaceMapType);
            PlayerPrefs.SetInt(PrefRandomMatch, 0);
            PlayerPrefs.SetInt(PrefRandomMap, 0);
            PlayerPrefs.SetInt(PrefTournamentMode, 0);
            PlayerPrefs.SetInt(PrefTournamentRounds, _tournamentRoundCount);
            PlayerPrefs.SetInt(PrefTournamentCup, (int)_tournamentCup);
            PlayerPrefs.SetInt(PrefScrapDifficulty, (int)_scrapDifficulty);
            PlayerPrefs.SetInt(PrefHotPotatoRule, (int)_hotPotatoRule);
            PlayerPrefs.SetFloat(PrefHotPotatoDuration, _bombDuration);
            PlayerPrefs.SetInt(PrefCrownRushTarget, _crownRushTargetScore);
            PlayerPrefs.SetFloat(PrefCrownRushDuration, _crownRushMatchDuration);
            PlayerPrefs.SetInt(PrefAiPlayerCount, _aiPlayerCount);
            PlayerPrefs.SetInt(PrefScrapAiPlayerCount, _scrapAiPlayerCount);
            PlayerPrefs.SetInt(PrefOnlineChatTts, 1);
            PlayerPrefs.Save();
            OnConfigChanged?.Invoke();
        }

        private static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            _currentMode = (MatchMode)Mathf.Clamp(PlayerPrefs.GetInt(PrefMatchMode, (int)MatchMode.Deathmatch), 0, 4);
            // F-024: Upgrade any legacy saved HotPotato mode cleanly to Deathmatch (Hot Potato is now an item pickup).
            if (_currentMode == MatchMode.HotPotato)
                _currentMode = MatchMode.Deathmatch;
            _currentMapType = (ArenaMapType)Mathf.Clamp(PlayerPrefs.GetInt(PrefMapType, (int)ArenaMapType.Road), 0, 12);
            _currentRaceMapType = (RaceMapType)Mathf.Clamp(PlayerPrefs.GetInt(PrefRaceMapType, (int)RaceMapType.CoastalCircuit), 0, 8);
            if (!IsRaceMapSelectable(_currentRaceMapType))
                _currentRaceMapType = RaceMapType.CoastalCircuit;
            _randomMatchEnabled = PlayerPrefs.GetInt(PrefRandomMatch, 0) != 0;
            _randomMapEnabled = PlayerPrefs.GetInt(PrefRandomMap, 0) != 0;
            _tournamentModeEnabled = !_randomMatchEnabled && (PlayerPrefs.GetInt(PrefTournamentMode, 0) != 0);
            _tournamentRoundCount = Mathf.Clamp(
                PlayerPrefs.GetInt(PrefTournamentRounds, TournamentEngine.DefaultRounds),
                TournamentEngine.MinRounds,
                TournamentEngine.MaxRounds);
            _tournamentCup = (TournamentCupPreset)Mathf.Clamp(
                PlayerPrefs.GetInt(PrefTournamentCup, (int)TournamentCupPreset.AllModesGrandPrix), 0, 5);
            _scrapDifficulty = (ScrapDifficulty)Mathf.Clamp(
                PlayerPrefs.GetInt(PrefScrapDifficulty, (int)ScrapDifficulty.Normal), 0, 4);
            _hotPotatoRule = (HotPotatoExplosionRule)Mathf.Clamp(
                PlayerPrefs.GetInt(PrefHotPotatoRule, (int)HotPotatoExplosionRule.EliminateHolder), 0, 1);
            float rawBomb = PlayerPrefs.GetFloat(PrefHotPotatoDuration, DefaultBombDuration);
            _bombDuration = Mathf.Clamp((float.IsNaN(rawBomb) || float.IsInfinity(rawBomb)) ? DefaultBombDuration : rawBomb, 5f, 45f);
            _crownRushTargetScore = Mathf.Clamp(PlayerPrefs.GetInt(PrefCrownRushTarget, DefaultCrownRushTarget), 25, 1000);
            float rawCrDur = PlayerPrefs.GetFloat(PrefCrownRushDuration, DefaultCrownRushDuration);
            _crownRushMatchDuration = Mathf.Clamp((float.IsNaN(rawCrDur) || float.IsInfinity(rawCrDur)) ? DefaultCrownRushDuration : rawCrDur, 30f, 360f);
            _aiPlayerCount = Mathf.Clamp(PlayerPrefs.GetInt(PrefAiPlayerCount, DefaultAiPlayers), MinAiPlayers, MaxAiPlayers);
            _scrapAiPlayerCount = Mathf.Clamp(PlayerPrefs.GetInt(PrefScrapAiPlayerCount, DefaultScrapAiPlayers), MinAiPlayers, MaxAiPlayers);
            _onlineChatTtsEnabled = PlayerPrefs.GetInt(PrefOnlineChatTts, 1) != 0;
        }
    }
}
