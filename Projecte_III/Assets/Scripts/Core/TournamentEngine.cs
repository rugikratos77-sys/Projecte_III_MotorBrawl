using System;
using System.Collections.Generic;
using UnityEngine;

namespace MotorBrawl.Core
{
    /// <summary>
    /// F-173: Selectable Cup presets for Mario Kart-style Tournament Mode.
    /// Allows playing a Grand Prix across ALL modes/maps or focusing on Road, Derby/Toilet, Race, Crown Rush, or Random Mix.
    /// </summary>
    public enum TournamentCupPreset
    {
        AllModesGrandPrix = 0,
        RoadCup = 1,
        DerbyCup = 2,
        RaceCup = 3,
        CrownCup = 4,
        RandomMixCup = 5
    }

    public enum TournamentPhase : byte
    {
        Playing = 0,
        BetweenRounds = 1,
        FinalPodium = 2
    }

    public struct TournamentRoundSpec
    {
        public int RoundNumber;
        public MatchMode Mode;
        public ArenaMapType ArenaMap;
        public RaceMapType RaceMap;
        public string StageTitleKey;

        public string GetMapDisplayKey()
        {
            return Mode == MatchMode.RaceMode
                ? GameModeConfig.GetRaceMapDisplayName(RaceMap)
                : GameModeConfig.GetMapDisplayName(ArenaMap);
        }

        public string GetModeDisplayKey()
        {
            return GameModeConfig.GetModeDisplayName(Mode);
        }
    }

    public struct TournamentStandingEntry
    {
        public int SlotIndex;
        public int Rank;                // 1..4 (1-based overall Cup rank)
        public int PreviousRank;        // 1..4 (1-based overall Cup rank BEFORE the most recent round)
        public int Points;              // Cumulative Mario Kart Grand Prix points
        public int PreviousPoints;      // Cumulative points BEFORE the most recent round
        public int LastRoundDelta;      // Points earned in the most recent round (+10/+6/+3/+1)
        public int LastRoundPlacement;  // 1..4 placement in the most recent round (0 if none yet)
        public int RoundWins;           // Number of 1st-place round finishes
        public int LastWinRound;        // Most recent round number won (tie-breaker)
        public bool IsCpu;
        public string DisplayName;
        public int ColorIndex;
        public HatId Hat;

        public int RankChange => PreviousRank > 0 ? (PreviousRank - Rank) : 0;
        public bool WinsCup => Rank == 1;
        public bool IsOnPodium => Rank >= 1 && Rank <= 3;
        public bool IsOffPodium => Rank >= 4;
    }

    /// <summary>
    /// Pure C# Mario Kart-style Grand Prix Tournament engine (F-173).
    /// - Awards descending Mario Kart placement points to EVERY player each round (1st: +10, 2nd: +6, 3rd: +3, 4th: +1).
    /// - Supports 3, 4 (default), or 5 rounds across ANY MotorBrawl mode and map (Road, Derby, Toilet, Crown Rush, Race Circuits).
    /// - Produces deterministic 1st/2nd/3rd/4th standings where 1st wins the Golden Cup, 1st..3rd stand on the 3-step podium,
    ///   and 4th stands off the podium.
    /// </summary>
    public sealed class TournamentEngine
    {
        public const int MaxPlayers = 4;
        public const int MinRounds = 3;
        public const int DefaultRounds = 4;
        public const int MaxRounds = 5;

        /// <summary>
        /// Mario Kart-style descending placement points: 1st earns the most, stepping down to 4th.
        /// </summary>
        public static readonly int[] PlacementPointsTable = { 10, 6, 3, 1 };

        private static readonly (MatchMode Mode, ArenaMapType Arena, RaceMapType Race, string TitleKey)[] AllCombos =
        {
            (MatchMode.Deathmatch, ArenaMapType.Road,             RaceMapType.CoastalCircuit,   "HIGHWAY BRAWL"),
            (MatchMode.Deathmatch, ArenaMapType.DerbyArena,       RaceMapType.CoastalCircuit,   "COLOSSEUM SMASH"),
            (MatchMode.Deathmatch, ArenaMapType.ToiletArena,      RaceMapType.CoastalCircuit,   "FLUSH ROYALE"),
            (MatchMode.Deathmatch, ArenaMapType.FallingPlatforms, RaceMapType.CoastalCircuit,   "DROP ZONE"),
            (MatchMode.Deathmatch, ArenaMapType.VolcanoArena,     RaceMapType.CoastalCircuit,   "VOLCANO CRATER"),
            (MatchMode.Deathmatch, ArenaMapType.IceArena,         RaceMapType.CoastalCircuit,   "ICE GLACIER"),
            (MatchMode.Deathmatch, ArenaMapType.RooftopArena,     RaceMapType.CoastalCircuit,   "NEON ROOFTOP"),
            (MatchMode.Deathmatch, ArenaMapType.PirateArena,      RaceMapType.CoastalCircuit,   "PIRATE GALLEON"),
            (MatchMode.CrownRush,  ArenaMapType.Road,             RaceMapType.CoastalCircuit,   "ROAD CROWN HEIST"),
            (MatchMode.CrownRush,  ArenaMapType.DerbyArena,       RaceMapType.CoastalCircuit,   "ROYAL COLOSSEUM"),
            (MatchMode.CrownRush,  ArenaMapType.ToiletArena,      RaceMapType.CoastalCircuit,   "FLUSH ROYALE"),
            (MatchMode.CrownRush,  ArenaMapType.FallingPlatforms, RaceMapType.CoastalCircuit,   "DROP ZONE CROWN"),
            (MatchMode.CrownRush,  ArenaMapType.VolcanoArena,     RaceMapType.CoastalCircuit,   "VOLCANO CRATER"),
            (MatchMode.CrownRush,  ArenaMapType.IceArena,         RaceMapType.CoastalCircuit,   "ICE GLACIER"),
            (MatchMode.CrownRush,  ArenaMapType.RooftopArena,     RaceMapType.CoastalCircuit,   "NEON ROOFTOP"),
            (MatchMode.CrownRush,  ArenaMapType.PirateArena,      RaceMapType.CoastalCircuit,   "PIRATE GALLEON"),
            (MatchMode.RaceMode,   ArenaMapType.Road,             RaceMapType.CoastalCircuit,   "COASTAL CIRCUIT"),
            (MatchMode.RaceMode,   ArenaMapType.Road,             RaceMapType.ConstructionYard, "CONSTRUCTION YARD"),
            (MatchMode.RaceMode,   ArenaMapType.Road,             RaceMapType.DesertCanyon,     "DESERT CANYON"),
            (MatchMode.RaceMode,   ArenaMapType.Road,             RaceMapType.SnowCircuit,      "ALPINE SNOW PASS"),
            (MatchMode.RaceMode,   ArenaMapType.Road,             RaceMapType.WipeoutCircuit,   "WIPEOUT CARNIVAL"),
            (MatchMode.RaceMode,   ArenaMapType.Road,             RaceMapType.PinballCircuit,   "PINBALL MADNESS"),
        };

        private readonly TournamentRoundSpec[] _schedule;
        private readonly bool[] _activeSlots = new bool[MaxPlayers];
        private readonly bool[] _isCpu = new bool[MaxPlayers];
        private readonly string[] _names = new string[MaxPlayers];
        private readonly int[] _colorIndices = new int[MaxPlayers];
        private readonly HatId[] _hats = new HatId[MaxPlayers];
        private readonly int[] _points = new int[MaxPlayers];
        private readonly int[] _previousPoints = new int[MaxPlayers];
        private readonly int[] _previousRanks = new int[MaxPlayers];
        private readonly int[] _lastRoundDelta = new int[MaxPlayers];
        private readonly int[] _lastRoundPlacement = new int[MaxPlayers];
        private readonly int[] _roundWins = new int[MaxPlayers];
        private readonly int[] _lastWinRound = new int[MaxPlayers];

        public TournamentCupPreset CupPreset { get; }
        public int TotalRounds => _schedule.Length;
        public int CurrentRoundIndex { get; private set; }
        public int CompletedRounds { get; private set; }
        public int LastRoundWinnerSlot { get; private set; } = -1;
        public TournamentPhase Phase { get; private set; } = TournamentPhase.Playing;
        public bool IsFinished => CompletedRounds >= TotalRounds;

        public int ActivePlayerCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < MaxPlayers; i++)
                {
                    if (_activeSlots[i]) count++;
                }
                return count;
            }
        }

        public TournamentRoundSpec CurrentRoundSpec =>
            _schedule[Mathf.Clamp(CurrentRoundIndex, 0, _schedule.Length - 1)];

        public TournamentRoundSpec NextRoundSpec =>
            _schedule[Mathf.Clamp(CompletedRounds, 0, _schedule.Length - 1)];

        public TournamentRoundSpec GetRoundSpec(int index)
        {
            return _schedule[Mathf.Clamp(index, 0, _schedule.Length - 1)];
        }

        public static int GetPointsForPlacement(int placement1Based)
        {
            int idx = Mathf.Clamp(placement1Based - 1, 0, PlacementPointsTable.Length - 1);
            return PlacementPointsTable[idx];
        }

        public static string GetCupPresetDisplayKey(TournamentCupPreset preset)
        {
            switch (preset)
            {
                case TournamentCupPreset.RoadCup: return "CUP: ROAD";
                case TournamentCupPreset.DerbyCup: return "CUP: DERBY";
                case TournamentCupPreset.RaceCup: return "CUP: RACE";
                case TournamentCupPreset.CrownCup: return "CUP: CROWN";
                case TournamentCupPreset.RandomMixCup: return "CUP: RANDOM MIX";
                default: return "CUP: ALL MODES";
            }
        }

        public static string GetCupPresetShortNameKey(TournamentCupPreset preset)
        {
            switch (preset)
            {
                case TournamentCupPreset.RoadCup: return "ROAD CUP";
                case TournamentCupPreset.DerbyCup: return "DERBY CUP";
                case TournamentCupPreset.RaceCup: return "RACE CUP";
                case TournamentCupPreset.CrownCup: return "CROWN CUP";
                case TournamentCupPreset.RandomMixCup: return "RANDOM MIX";
                default: return "ALL MODES";
            }
        }

        public static TournamentRoundSpec[] BuildSchedule(
            int totalRounds,
            TournamentCupPreset preset = TournamentCupPreset.AllModesGrandPrix,
            System.Random rng = null)
        {
            int count = Mathf.Clamp(totalRounds, MinRounds, MaxRounds);
            var schedule = new TournamentRoundSpec[count];

            if (preset == TournamentCupPreset.RandomMixCup)
            {
                var pool = new List<int>(AllCombos.Length);
                for (int i = 0; i < AllCombos.Length; i++) pool.Add(i);

                for (int r = 0; r < count; r++)
                {
                    if (pool.Count == 0)
                    {
                        for (int i = 0; i < AllCombos.Length; i++) pool.Add(i);
                    }
                    int pickIdx = rng != null ? rng.Next(0, pool.Count) : UnityEngine.Random.Range(0, pool.Count);
                    int comboIdx = pool[pickIdx];
                    pool.RemoveAt(pickIdx);
                    var c = AllCombos[comboIdx];
                    schedule[r] = new TournamentRoundSpec
                    {
                        RoundNumber = r + 1,
                        Mode = c.Mode,
                        ArenaMap = c.Arena,
                        RaceMap = c.Race,
                        StageTitleKey = c.TitleKey
                    };
                }
                return schedule;
            }

            (MatchMode Mode, ArenaMapType Arena, RaceMapType Race, string TitleKey)[] curated;
            switch (preset)
            {
                case TournamentCupPreset.RoadCup:
                    curated = new[]
                    {
                        (MatchMode.Deathmatch, ArenaMapType.Road, RaceMapType.CoastalCircuit, "HIGHWAY BRAWL"),
                        (MatchMode.CrownRush,  ArenaMapType.Road, RaceMapType.CoastalCircuit, "ROAD CROWN HEIST"),
                        (MatchMode.Deathmatch, ArenaMapType.Road, RaceMapType.CoastalCircuit, "HIGHWAY BRAWL"),
                        (MatchMode.CrownRush,  ArenaMapType.Road, RaceMapType.CoastalCircuit, "ROAD CROWN HEIST"),
                        (MatchMode.Deathmatch, ArenaMapType.Road, RaceMapType.CoastalCircuit, "GRAND PRIX FINALE"),
                    };
                    break;
                case TournamentCupPreset.DerbyCup:
                    curated = new[]
                    {
                        (MatchMode.Deathmatch, ArenaMapType.DerbyArena,       RaceMapType.CoastalCircuit, "COLOSSEUM SMASH"),
                        (MatchMode.Deathmatch, ArenaMapType.VolcanoArena,     RaceMapType.CoastalCircuit, "VOLCANO CRATER"),
                        (MatchMode.Deathmatch, ArenaMapType.IceArena,         RaceMapType.CoastalCircuit, "ICE GLACIER"),
                        (MatchMode.Deathmatch, ArenaMapType.RooftopArena,     RaceMapType.CoastalCircuit, "NEON ROOFTOP"),
                        (MatchMode.Deathmatch, ArenaMapType.PirateArena,      RaceMapType.CoastalCircuit, "PIRATE GALLEON"),
                    };
                    break;
                case TournamentCupPreset.RaceCup:
                    curated = new[]
                    {
                        (MatchMode.RaceMode, ArenaMapType.Road, RaceMapType.CoastalCircuit,   "COASTAL CIRCUIT"),
                        (MatchMode.RaceMode, ArenaMapType.Road, RaceMapType.DesertCanyon,     "DESERT CANYON"),
                        (MatchMode.RaceMode, ArenaMapType.Road, RaceMapType.SnowCircuit,      "ALPINE SNOW PASS"),
                        (MatchMode.RaceMode, ArenaMapType.Road, RaceMapType.ConstructionYard, "CONSTRUCTION YARD"),
                        (MatchMode.RaceMode, ArenaMapType.Road, RaceMapType.WipeoutCircuit,   "WIPEOUT CARNIVAL"),
                    };
                    break;
                case TournamentCupPreset.CrownCup:
                    curated = new[]
                    {
                        (MatchMode.CrownRush, ArenaMapType.Road,             RaceMapType.CoastalCircuit, "ROAD CROWN HEIST"),
                        (MatchMode.CrownRush, ArenaMapType.VolcanoArena,     RaceMapType.CoastalCircuit, "VOLCANO CRATER"),
                        (MatchMode.CrownRush, ArenaMapType.IceArena,         RaceMapType.CoastalCircuit, "ICE GLACIER"),
                        (MatchMode.CrownRush, ArenaMapType.PirateArena,      RaceMapType.CoastalCircuit, "PIRATE GALLEON"),
                        (MatchMode.CrownRush, ArenaMapType.RooftopArena,     RaceMapType.CoastalCircuit, "NEON ROOFTOP"),
                    };
                    break;
                default:
                    // Default All-Modes Mario Kart Grand Prix: covers Road, Derby, Toilet, Crown Rush & Race circuits!
                    if (count == 3)
                    {
                        curated = new[]
                        {
                            (MatchMode.Deathmatch, ArenaMapType.Road,       RaceMapType.CoastalCircuit, "HIGHWAY BRAWL"),
                            (MatchMode.Deathmatch, ArenaMapType.DerbyArena, RaceMapType.CoastalCircuit, "COLOSSEUM SMASH"),
                            (MatchMode.RaceMode,   ArenaMapType.Road,       RaceMapType.CoastalCircuit, "GRAND PRIX FINALE"),
                        };
                    }
                    else if (count == 4)
                    {
                        curated = new[]
                        {
                            (MatchMode.Deathmatch, ArenaMapType.Road,        RaceMapType.CoastalCircuit, "HIGHWAY BRAWL"),
                            (MatchMode.Deathmatch, ArenaMapType.DerbyArena,  RaceMapType.CoastalCircuit, "COLOSSEUM SMASH"),
                            (MatchMode.CrownRush,  ArenaMapType.ToiletArena, RaceMapType.CoastalCircuit, "FLUSH ROYALE"),
                            (MatchMode.RaceMode,   ArenaMapType.Road,        RaceMapType.CoastalCircuit, "GRAND PRIX FINALE"),
                        };
                    }
                    else
                    {
                        curated = new[]
                        {
                            (MatchMode.Deathmatch, ArenaMapType.Road,             RaceMapType.CoastalCircuit,   "HIGHWAY BRAWL"),
                            (MatchMode.Deathmatch, ArenaMapType.DerbyArena,       RaceMapType.CoastalCircuit,   "COLOSSEUM SMASH"),
                            (MatchMode.Deathmatch, ArenaMapType.FallingPlatforms, RaceMapType.CoastalCircuit,   "DROP ZONE"),
                            (MatchMode.CrownRush,  ArenaMapType.ToiletArena,      RaceMapType.CoastalCircuit,   "FLUSH ROYALE"),
                            (MatchMode.RaceMode,   ArenaMapType.Road,             RaceMapType.ConstructionYard, "GRAND PRIX FINALE"),
                        };
                    }
                    break;
            }

            for (int r = 0; r < count; r++)
            {
                var c = curated[r % curated.Length];
                schedule[r] = new TournamentRoundSpec
                {
                    RoundNumber = r + 1,
                    Mode = c.Mode,
                    ArenaMap = c.Arena,
                    RaceMap = c.Race,
                    StageTitleKey = c.TitleKey
                };
            }
            return schedule;
        }

        public TournamentEngine(
            int totalRounds = DefaultRounds,
            TournamentCupPreset cupPreset = TournamentCupPreset.AllModesGrandPrix,
            bool[] activeSlots = null,
            bool[] isCpu = null,
            string[] names = null,
            int[] colorIndices = null,
            HatId[] hats = null,
            System.Random rng = null,
            TournamentRoundSpec[] explicitSchedule = null)
        {
            CupPreset = cupPreset;
            _schedule = (explicitSchedule != null && explicitSchedule.Length > 0)
                ? (TournamentRoundSpec[])explicitSchedule.Clone()
                : BuildSchedule(totalRounds, cupPreset, rng);

            int[] defaultColors = { 7, 0, 4, 11 }; // Red, Blue, Green, Yellow
            int anyActive = 0;
            for (int i = 0; i < MaxPlayers; i++)
            {
                bool active = activeSlots != null && i < activeSlots.Length ? activeSlots[i] : true;
                _activeSlots[i] = active;
                if (active) anyActive++;

                bool cpu = isCpu != null && i < isCpu.Length ? isCpu[i] : (i > 0);
                _isCpu[i] = cpu;

                string fallbackName = cpu ? $"CPU {i + 1}" : $"P{i + 1}";
                _names[i] = (names != null && i < names.Length && !string.IsNullOrWhiteSpace(names[i]))
                    ? names[i].Trim()
                    : fallbackName;

                _colorIndices[i] = (colorIndices != null && i < colorIndices.Length)
                    ? colorIndices[i]
                    : defaultColors[i];

                _hats[i] = (hats != null && i < hats.Length) ? hats[i] : HatId.None;
            }

            if (anyActive == 0)
            {
                for (int i = 0; i < MaxPlayers; i++)
                    _activeSlots[i] = true;
            }

            int initRank = 1;
            for (int i = 0; i < MaxPlayers; i++)
            {
                if (_activeSlots[i])
                    _previousRanks[i] = initRank++;
            }
        }

        public bool IsSlotActive(int slotIndex) =>
            slotIndex >= 0 && slotIndex < MaxPlayers && _activeSlots[slotIndex];

        public bool IsSlotCpu(int slotIndex) =>
            slotIndex >= 0 && slotIndex < MaxPlayers && _isCpu[slotIndex];

        /// <summary>
        /// F-269 (#10): Marks a Tournament slot as CPU (or human) mid-Cup so a disconnected online Client
        /// remains CPU-driven across all subsequent Tournament rounds instead of reverting to an uncontrolled car.
        /// </summary>
        public void SetSlotCpu(int slotIndex, bool isCpu, string overrideName = null)
        {
            if (slotIndex < 0 || slotIndex >= MaxPlayers) return;
            _isCpu[slotIndex] = isCpu;
            if (!string.IsNullOrWhiteSpace(overrideName))
                _names[slotIndex] = overrideName.Trim();
            else if (isCpu)
                _names[slotIndex] = $"CPU {slotIndex + 1}";
        }

        public string GetSlotName(int slotIndex) =>
            (slotIndex >= 0 && slotIndex < MaxPlayers) ? _names[slotIndex] : $"P{slotIndex + 1}";

        public int GetSlotColorIndex(int slotIndex) =>
            (slotIndex >= 0 && slotIndex < MaxPlayers) ? _colorIndices[slotIndex] : 0;

        public HatId GetSlotHat(int slotIndex) =>
            (slotIndex >= 0 && slotIndex < MaxPlayers) ? _hats[slotIndex] : HatId.None;

        public int GetScore(int slotIndex) =>
            (slotIndex >= 0 && slotIndex < MaxPlayers) ? _points[slotIndex] : 0;

        public int GetLastRoundDelta(int slotIndex) =>
            (slotIndex >= 0 && slotIndex < MaxPlayers) ? _lastRoundDelta[slotIndex] : 0;

        public int GetLastRoundPlacement(int slotIndex) =>
            (slotIndex >= 0 && slotIndex < MaxPlayers) ? _lastRoundPlacement[slotIndex] : 0;

        public int GetRoundWins(int slotIndex) =>
            (slotIndex >= 0 && slotIndex < MaxPlayers) ? _roundWins[slotIndex] : 0;

        public int GetLastWinRound(int slotIndex) =>
            (slotIndex >= 0 && slotIndex < MaxPlayers) ? _lastWinRound[slotIndex] : 0;

        public void UpdateSlotVisuals(int slotIndex, int colorIndex, HatId hat, string displayName = null)
        {
            if (slotIndex < 0 || slotIndex >= MaxPlayers) return;
            _colorIndices[slotIndex] = colorIndex;
            _hats[slotIndex] = hat;
            if (!string.IsNullOrWhiteSpace(displayName))
                _names[slotIndex] = displayName.Trim();
        }

        /// <summary>
        /// Builds a complete valid 1st..Nth placement order from a round winner + optional partial finishing order
        /// (e.g. elimination order in Deathmatch, score order in Crown Rush, or lap-progress order in Race Mode).
        /// </summary>
        public int[] ResolveRoundOrder(int winnerSlot, IReadOnlyList<int> rankedHints = null)
        {
            var result = new List<int>(MaxPlayers);
            var seen = new HashSet<int>();

            if (winnerSlot >= 0 && winnerSlot < MaxPlayers && _activeSlots[winnerSlot])
            {
                result.Add(winnerSlot);
                seen.Add(winnerSlot);
            }

            if (rankedHints != null)
            {
                for (int i = 0; i < rankedHints.Count; i++)
                {
                    int s = rankedHints[i];
                    if (s >= 0 && s < MaxPlayers && _activeSlots[s] && seen.Add(s))
                        result.Add(s);
                }
            }

            for (int i = 0; i < MaxPlayers; i++)
            {
                if (_activeSlots[i] && seen.Add(i))
                    result.Add(i);
            }

            return result.ToArray();
        }

        /// <summary>
        /// Records a completed round using full 1st..Nth finishing placements, awarding Mario Kart points
        /// (+10 for 1st, +6 for 2nd, +3 for 3rd, +1 for 4th) to EVERY active player in the round.
        /// Returns true when the final round has completed (ready for the 3D Cup Podium Ceremony).
        /// </summary>
        public bool RecordRoundPlacements(IReadOnlyList<int> orderedSlots)
        {
            if (IsFinished) return true;

            // F-175: Snapshot pre-round ranks and points BEFORE applying this round's scores so the
            // Mario Kart post-round scoreboard animates from exact previous standings -> count-up -> row swaps!
            TournamentStandingEntry[] preStandings = GetRankedStandings();
            for (int i = 0; i < preStandings.Length; i++)
            {
                int slot = preStandings[i].SlotIndex;
                _previousRanks[slot] = preStandings[i].Rank;
                _previousPoints[slot] = preStandings[i].Points;
            }

            int winnerSlot = (orderedSlots != null && orderedSlots.Count > 0) ? orderedSlots[0] : 0;
            int[] resolved = ResolveRoundOrder(winnerSlot, orderedSlots);

            for (int i = 0; i < MaxPlayers; i++)
            {
                _lastRoundDelta[i] = 0;
                _lastRoundPlacement[i] = 0;
            }

            int finishedRoundNumber = CompletedRounds + 1;
            for (int pos = 0; pos < resolved.Length; pos++)
            {
                int slot = resolved[pos];
                int placement = pos + 1;
                int pts = GetPointsForPlacement(placement);
                _points[slot] += pts;
                _lastRoundDelta[slot] = pts;
                _lastRoundPlacement[slot] = placement;

                if (placement == 1)
                {
                    LastRoundWinnerSlot = slot;
                    _roundWins[slot]++;
                    _lastWinRound[slot] = finishedRoundNumber;
                }
            }

            CompletedRounds++;
            Phase = IsFinished ? TournamentPhase.FinalPodium : TournamentPhase.BetweenRounds;
            return IsFinished;
        }

        /// <summary>
        /// Convenience overload when only the round winner is known (fills remaining active slots deterministically).
        /// </summary>
        public bool RecordRoundWin(int winnerSlot, IReadOnlyList<int> rankedHints = null)
        {
            int[] resolved = ResolveRoundOrder(winnerSlot, rankedHints);
            return RecordRoundPlacements(resolved);
        }

        /// <summary>
        /// Advances from BetweenRounds to the next scheduled Grand Prix round.
        /// </summary>
        public bool AdvanceToNextRound(out TournamentRoundSpec nextSpec)
        {
            if (IsFinished)
            {
                nextSpec = CurrentRoundSpec;
                Phase = TournamentPhase.FinalPodium;
                return false;
            }

            CurrentRoundIndex = Mathf.Clamp(CompletedRounds, 0, TotalRounds - 1);
            Phase = TournamentPhase.Playing;
            nextSpec = _schedule[CurrentRoundIndex];
            return true;
        }

        /// <summary>
        /// Returns all active contestants sorted from 1st to 4th (deterministic tie-breaking:
        /// Total Points desc -> Round Wins desc -> Most Recent Win Round desc -> Human before CPU -> Slot Index asc).
        /// Rank 1 wins the Golden Cup, Ranks 1..3 stand on the podium, and Rank 4 stands OFF the podium.
        /// </summary>
        public TournamentStandingEntry[] GetRankedStandings()
        {
            var list = new List<TournamentStandingEntry>(MaxPlayers);
            for (int i = 0; i < MaxPlayers; i++)
            {
                if (!_activeSlots[i]) continue;
                list.Add(new TournamentStandingEntry
                {
                    SlotIndex = i,
                    PreviousRank = _previousRanks[i],
                    Points = _points[i],
                    PreviousPoints = _previousPoints[i],
                    LastRoundDelta = _lastRoundDelta[i],
                    LastRoundPlacement = _lastRoundPlacement[i],
                    RoundWins = _roundWins[i],
                    LastWinRound = _lastWinRound[i],
                    IsCpu = _isCpu[i],
                    DisplayName = _names[i],
                    ColorIndex = _colorIndices[i],
                    Hat = _hats[i]
                });
            }

            list.Sort((a, b) =>
            {
                int cmp = b.Points.CompareTo(a.Points);
                if (cmp != 0) return cmp;
                cmp = b.RoundWins.CompareTo(a.RoundWins);
                if (cmp != 0) return cmp;
                cmp = b.LastWinRound.CompareTo(a.LastWinRound);
                if (cmp != 0) return cmp;
                cmp = a.IsCpu.CompareTo(b.IsCpu);
                if (cmp != 0) return cmp;
                return a.SlotIndex.CompareTo(b.SlotIndex);
            });

            for (int i = 0; i < list.Count; i++)
            {
                TournamentStandingEntry e = list[i];
                e.Rank = i + 1;
                list[i] = e;
            }
            return list.ToArray();
        }

        public OnlineTournamentSyncPacket BuildNetworkPacket()
        {
            var pkt = new OnlineTournamentSyncPacket
            {
                CupPreset = (byte)CupPreset,
                TotalRounds = (byte)TotalRounds,
                CompletedRounds = (byte)CompletedRounds,
                CurrentRoundIndex = (byte)CurrentRoundIndex,
                LastRoundWinnerSlot = (sbyte)LastRoundWinnerSlot,
                Phase = (byte)Phase
            };

            byte activeMask = 0;
            byte cpuMask = 0;
            for (int i = 0; i < MaxPlayers; i++)
            {
                if (_activeSlots[i]) activeMask |= (byte)(1 << i);
                if (_isCpu[i]) cpuMask |= (byte)(1 << i);
                pkt.Points[i] = (ushort)Mathf.Clamp(_points[i], 0, ushort.MaxValue);
                pkt.LastRoundDelta[i] = (byte)Mathf.Clamp(_lastRoundDelta[i], 0, 255);
                pkt.LastRoundPlacement[i] = (byte)Mathf.Clamp(_lastRoundPlacement[i], 0, 4);
                pkt.RoundWins[i] = (byte)Mathf.Clamp(_roundWins[i], 0, 255);
                pkt.LastWinRound[i] = (byte)Mathf.Clamp(_lastWinRound[i], 0, 255);
                pkt.ColorIndices[i] = (byte)Mathf.Clamp(_colorIndices[i], 0, 255);
                pkt.Hats[i] = (byte)_hats[i];
                pkt.Names[i] = _names[i] ?? $"P{i + 1}";
            }
            pkt.ActiveMask = activeMask;
            pkt.CpuMask = cpuMask;

            pkt.ScheduleCount = (byte)_schedule.Length;
            for (int r = 0; r < _schedule.Length && r < OnlineTournamentSyncPacket.MaxScheduleRounds; r++)
            {
                pkt.RoundModes[r] = (byte)_schedule[r].Mode;
                pkt.RoundArenaMaps[r] = (byte)_schedule[r].ArenaMap;
                pkt.RoundRaceMaps[r] = (byte)_schedule[r].RaceMap;
                pkt.RoundTitleKeys[r] = _schedule[r].StageTitleKey ?? "HIGHWAY BRAWL";
            }
            return pkt;
        }

        public static TournamentEngine FromNetworkPacket(OnlineTournamentSyncPacket pkt)
        {
            int count = Mathf.Clamp(pkt.ScheduleCount > 0 ? pkt.ScheduleCount : pkt.TotalRounds, MinRounds, MaxRounds);
            var schedule = new TournamentRoundSpec[count];
            for (int r = 0; r < count; r++)
            {
                schedule[r] = new TournamentRoundSpec
                {
                    RoundNumber = r + 1,
                    Mode = (MatchMode)Mathf.Clamp(pkt.RoundModes[r], 0, 3),
                    ArenaMap = (ArenaMapType)Mathf.Clamp(pkt.RoundArenaMaps[r], 0, 3),
                    RaceMap = (RaceMapType)Mathf.Clamp(pkt.RoundRaceMaps[r], 0, 1),
                    StageTitleKey = string.IsNullOrWhiteSpace(pkt.RoundTitleKeys[r]) ? "HIGHWAY BRAWL" : pkt.RoundTitleKeys[r]
                };
            }

            bool[] active = new bool[MaxPlayers];
            bool[] cpu = new bool[MaxPlayers];
            string[] names = new string[MaxPlayers];
            int[] colors = new int[MaxPlayers];
            HatId[] hats = new HatId[MaxPlayers];
            for (int i = 0; i < MaxPlayers; i++)
            {
                active[i] = (pkt.ActiveMask & (1 << i)) != 0;
                cpu[i] = (pkt.CpuMask & (1 << i)) != 0;
                names[i] = pkt.Names[i];
                colors[i] = pkt.ColorIndices[i];
                hats[i] = (HatId)pkt.Hats[i];
            }

            var engine = new TournamentEngine(
                count,
                (TournamentCupPreset)Mathf.Clamp(pkt.CupPreset, 0, 5),
                active, cpu, names, colors, hats,
                explicitSchedule: schedule);

            engine.CompletedRounds = Mathf.Clamp(pkt.CompletedRounds, 0, count);
            engine.CurrentRoundIndex = Mathf.Clamp(pkt.CurrentRoundIndex, 0, count - 1);
            engine.LastRoundWinnerSlot = pkt.LastRoundWinnerSlot;
            engine.Phase = (TournamentPhase)Mathf.Clamp(pkt.Phase, 0, 2);
            for (int i = 0; i < MaxPlayers; i++)
            {
                engine._points[i] = pkt.Points[i];
                engine._lastRoundDelta[i] = pkt.LastRoundDelta[i];
                engine._previousPoints[i] = Mathf.Max(0, pkt.Points[i] - pkt.LastRoundDelta[i]);
                engine._lastRoundPlacement[i] = pkt.LastRoundPlacement[i];
                engine._roundWins[i] = pkt.RoundWins[i];
                engine._lastWinRound[i] = pkt.LastWinRound[i];
            }
            // Reconstruct deterministic pre-round ranks for Online Clients so Mario Kart row-swap animations mirror Host!
            var prevOrder = new List<int>(MaxPlayers);
            for (int i = 0; i < MaxPlayers; i++)
            {
                if (engine._activeSlots[i]) prevOrder.Add(i);
            }
            prevOrder.Sort((a, b) =>
            {
                int cmp = engine._previousPoints[b].CompareTo(engine._previousPoints[a]);
                if (cmp != 0) return cmp;
                cmp = engine._isCpu[a].CompareTo(engine._isCpu[b]);
                return cmp != 0 ? cmp : a.CompareTo(b);
            });
            for (int r = 0; r < prevOrder.Count; r++)
                engine._previousRanks[prevOrder[r]] = r + 1;
            return engine;
        }
    }

    /// <summary>
    /// Persistent runtime session state across multi-round Tournament scene reloads.
    /// </summary>
    public static class TournamentSession
    {
        public static bool IsActive { get; private set; }
        public static TournamentEngine ActiveEngine { get; private set; }

        public static TournamentEngine StartNewTournament(
            int totalRounds,
            TournamentCupPreset cupPreset,
            bool[] activeSlots,
            bool[] isCpu,
            string[] names,
            int[] colorIndices,
            HatId[] hats,
            System.Random rng = null)
        {
            CampaignSession.ExitCampaign(openCampaignModalNext: false);
            ActiveEngine = new TournamentEngine(totalRounds, cupPreset, activeSlots, isCpu, names, colorIndices, hats, rng);
            IsActive = true;
            ApplyCurrentRoundToGameModeConfig();
            return ActiveEngine;
        }

        public static void RestartSameRoster(System.Random rng = null)
        {
            if (ActiveEngine == null)
            {
                StartNewTournament(
                    GameModeConfig.TournamentRoundCount,
                    GameModeConfig.CurrentTournamentCup,
                    null, null, null, null, null, rng);
                return;
            }

            bool[] active = new bool[TournamentEngine.MaxPlayers];
            bool[] cpu = new bool[TournamentEngine.MaxPlayers];
            string[] names = new string[TournamentEngine.MaxPlayers];
            int[] colors = new int[TournamentEngine.MaxPlayers];
            HatId[] hats = new HatId[TournamentEngine.MaxPlayers];
            for (int i = 0; i < TournamentEngine.MaxPlayers; i++)
            {
                active[i] = ActiveEngine.IsSlotActive(i);
                cpu[i] = ActiveEngine.IsSlotCpu(i);
                names[i] = ActiveEngine.GetSlotName(i);
                colors[i] = ActiveEngine.GetSlotColorIndex(i);
                hats[i] = ActiveEngine.GetSlotHat(i);
            }

            StartNewTournament(
                ActiveEngine.TotalRounds,
                ActiveEngine.CupPreset,
                active, cpu, names, colors, hats, rng);
        }

        public static void ApplyCurrentRoundToGameModeConfig()
        {
            if (!IsActive || ActiveEngine == null) return;
            TournamentRoundSpec spec = ActiveEngine.CurrentRoundSpec;
            GameModeConfig.ApplyTournamentRoundConfig(spec.Mode, spec.ArenaMap, spec.RaceMap);
        }

        public static void ApplyNetworkSnapshot(OnlineTournamentSyncPacket pkt)
        {
            CampaignSession.ExitCampaign(openCampaignModalNext: false);
            ActiveEngine = TournamentEngine.FromNetworkPacket(pkt);
            IsActive = true;
            ApplyCurrentRoundToGameModeConfig();
        }

        public static void EndTournament()
        {
            IsActive = false;
            ActiveEngine = null;
        }

        public static void ResetForTests()
        {
            EndTournament();
        }
    }
}
