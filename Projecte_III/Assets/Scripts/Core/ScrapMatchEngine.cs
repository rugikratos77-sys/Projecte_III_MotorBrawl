using System;
using System.Collections.Generic;
using UnityEngine;

namespace MotorBrawl.Core
{
    public struct ScrapPlayerState
    {
        public bool Active;
        public float Hp;
        public float MaxHp;
        public int Scrap;
        public bool IsDowned;
        public float ReviveProgressSec;
        public float AutoRespawnRemaining;
        public int DownedByEnemyId;
        public bool Ready;
        public int Kills;
        public int RevivesGiven;
    }

    /// <summary>
    /// F-187: Pure deterministic match state machine for FERRALLA / SCRAP (2-4 player co-op PvE).
    /// Owns wave progression, persistent central Reactor HP, per-player HP/wallets/downed/revive/auto-respawn,
    /// deterministic spawn scheduling with alive-cap queuing, and wave retry snapshots.
    /// Zero Unity Transform/Scene access — 100% unit-testable and host-authoritative.
    /// </summary>
    public sealed class ScrapMatchEngine
    {
        public const int MaxPlayers = 4;
        public const float IntroDurationSec = 3.2f;
        public const float WaveClearedDurationSec = 2.4f;
        public const float M1BreakDurationSec = 8.0f; // M1 short break before M2 Shop replaces it
        public const float M1BreakReactorFreeHealFraction = 0.15f;
        public const float WaveLostPauseSec = 2.6f;

        public ScrapPhase Phase { get; private set; } = ScrapPhase.Boot;
        public ScrapDifficulty Difficulty { get; private set; } = ScrapDifficulty.Normal;
        public int Wave { get; private set; } = 1;
        public int TotalWaves { get; private set; } = ScrapWaveTable.CurrentTotalWaves;
        public ScrapObjective CurrentObjective { get; private set; } = ScrapObjective.Elimination;
        public float ReactorHp { get; private set; } = ScrapCatalog.BaseReactorMaxHp;
        public float ReactorMaxHp { get; private set; } = ScrapCatalog.BaseReactorMaxHp;
        public float PhaseElapsed { get; private set; }
        public float CombatElapsed { get; private set; }
        public float SurvivalDuration { get; private set; }
        public int RetriesRemaining { get; private set; } = -1; // -1 = unlimited
        public int AliveEnemiesCount { get; private set; }
        public int TotalKills { get; private set; }
        public int TotalScrapEarned { get; private set; }
        public int MatchSeed { get; private set; }
        public string DefeatReasonKey { get; private set; } = string.Empty;

        public bool IsEnded => Phase == ScrapPhase.Victory || Phase == ScrapPhase.Defeat;
        public bool CanRetryWave => RetriesRemaining < 0 || RetriesRemaining > 0;
        public int PendingSpawnsCount => Math.Max(0, _waveSchedule.Count - _nextSpawnCursor);
        public int TotalEnemiesRemaining => AliveEnemiesCount + PendingSpawnsCount;

        public event Action<ScrapPhase> OnPhaseChanged;
        public event Action<int> OnPlayerDowned;
        public event Action<int, int> OnPlayerRevived; // revivedSlot, helperSlot (-1 = auto respawn)
        public event Action<ScrapEnemyKind, int> OnSpawnRequested; // kind, gateIndex
        public event Action<int> OnScrapAwarded; // amount per player
        public event Action OnSurvivalTimeUpClearEnemies;

        private readonly ScrapPlayerState[] _players = new ScrapPlayerState[MaxPlayers];
        private readonly List<ScrapScheduledSpawn> _waveSchedule = new List<ScrapScheduledSpawn>(64);
        private int _nextSpawnCursor;
        private int _activeTeamSize = 2;

        // Wave-start retry snapshot so retrying restores wallets & Reactor (clamped >= 35%) cleanly
        private float _waveStartReactorHp = ScrapCatalog.BaseReactorMaxHp;
        private readonly int[] _waveStartWallets = new int[MaxPlayers];

        public int ActivePlayerCount => _activeTeamSize;

        public ScrapPlayerState GetPlayerState(int slot)
        {
            if (slot < 0 || slot >= MaxPlayers) return default;
            return _players[slot];
        }

        public float GetPhaseRemainingSeconds()
        {
            switch (Phase)
            {
                case ScrapPhase.Intro: return Mathf.Max(0f, IntroDurationSec - PhaseElapsed);
                case ScrapPhase.WaveCleared: return Mathf.Max(0f, WaveClearedDurationSec - PhaseElapsed);
                case ScrapPhase.Shop: return Mathf.Max(0f, M1BreakDurationSec - PhaseElapsed);
                case ScrapPhase.WaveLost: return Mathf.Max(0f, WaveLostPauseSec - PhaseElapsed);
                case ScrapPhase.Combat:
                    return CurrentObjective == ScrapObjective.Survival
                        ? Mathf.Max(0f, SurvivalDuration - CombatElapsed)
                        : CombatElapsed;
                default: return 0f;
            }
        }

        public void Begin(ScrapDifficulty difficulty, bool[] activeSlots, int seed, int totalWaves = ScrapWaveTable.CurrentTotalWaves)
        {
            Difficulty = difficulty;
            MatchSeed = seed;
            TotalWaves = Mathf.Max(1, totalWaves);
            Wave = 1;
            ReactorMaxHp = ScrapCatalog.BaseReactorMaxHp;
            ReactorHp = ReactorMaxHp;
            RetriesRemaining = ScrapCatalog.GetDifficulty(difficulty).Retries;
            AliveEnemiesCount = 0;
            TotalKills = 0;
            TotalScrapEarned = 0;
            DefeatReasonKey = string.Empty;

            int activeCount = 0;
            for (int i = 0; i < MaxPlayers; i++)
            {
                bool active = activeSlots != null && i < activeSlots.Length ? activeSlots[i] : (i < 2);
                _players[i] = new ScrapPlayerState
                {
                    Active = active,
                    MaxHp = ScrapCatalog.BasePlayerMaxHp,
                    Hp = ScrapCatalog.BasePlayerMaxHp,
                    Scrap = 0,
                    IsDowned = false,
                    ReviveProgressSec = 0f,
                    AutoRespawnRemaining = 0f,
                    DownedByEnemyId = -1,
                    Ready = false,
                    Kills = 0,
                    RevivesGiven = 0
                };
                if (active) activeCount++;
            }

            if (activeCount < 2)
            {
                _players[0].Active = true;
                _players[1].Active = true;
                activeCount = 2;
            }
            _activeTeamSize = Mathf.Clamp(activeCount, 2, MaxPlayers);

            PrepareWave(1, captureSnapshot: true);
            SetPhase(ScrapPhase.Intro);
        }

        private void PrepareWave(int waveNumber, bool captureSnapshot)
        {
            Wave = waveNumber;
            ScrapWaveSpec spec = ScrapWaveTable.GetWaveSpec(waveNumber);
            CurrentObjective = spec.Objective;
            SurvivalDuration = spec.DurationSec;
            CombatElapsed = 0f;
            AliveEnemiesCount = 0;
            _nextSpawnCursor = 0;
            _waveSchedule.Clear();
            _waveSchedule.AddRange(ScrapWaveTable.BuildSpawnSchedule(waveNumber, _activeTeamSize, Difficulty, MatchSeed));

            // Revive/reset all active players to full HP at wave start (Reactor HP intentionally persists!)
            for (int i = 0; i < MaxPlayers; i++)
            {
                if (!_players[i].Active) continue;
                _players[i].IsDowned = false;
                _players[i].Hp = _players[i].MaxHp;
                _players[i].ReviveProgressSec = 0f;
                _players[i].AutoRespawnRemaining = 0f;
                _players[i].DownedByEnemyId = -1;
                _players[i].Ready = false;
            }

            if (captureSnapshot)
            {
                _waveStartReactorHp = ReactorHp;
                for (int i = 0; i < MaxPlayers; i++)
                    _waveStartWallets[i] = _players[i].Scrap;
            }
        }

        public void Tick(float dt, Vector3[] carPositions, int maxAliveCap = ScrapCatalog.DefaultMaxAliveEnemies)
        {
            if (dt <= 0f || IsEnded || Phase == ScrapPhase.Boot) return;

            PhaseElapsed += dt;

            switch (Phase)
            {
                case ScrapPhase.Intro:
                    if (PhaseElapsed >= IntroDurationSec)
                        SetPhase(ScrapPhase.Combat);
                    break;

                case ScrapPhase.Combat:
                    TickCombat(dt, carPositions, Mathf.Clamp(maxAliveCap, 1, ScrapCatalog.HardMaxAliveEnemies));
                    break;

                case ScrapPhase.WaveCleared:
                    if (PhaseElapsed >= WaveClearedDurationSec)
                    {
                        if (Wave >= TotalWaves)
                        {
                            SetPhase(ScrapPhase.Victory);
                        }
                        else
                        {
                            // M1 brief intermission with free 15% Reactor maintenance (M2 opens full Shop here)
                            ReactorHp = Mathf.Min(ReactorMaxHp, ReactorHp + ReactorMaxHp * M1BreakReactorFreeHealFraction);
                            SetPhase(ScrapPhase.Shop);
                        }
                    }
                    break;

                case ScrapPhase.Shop:
                    if (AllActivePlayersReady() || PhaseElapsed >= M1BreakDurationSec)
                    {
                        PrepareWave(Wave + 1, captureSnapshot: true);
                        SetPhase(ScrapPhase.Intro);
                    }
                    break;

                case ScrapPhase.WaveLost:
                    if (PhaseElapsed >= WaveLostPauseSec)
                    {
                        if (CanRetryWave)
                        {
                            RetryCurrentWave();
                        }
                        else
                        {
                            SetPhase(ScrapPhase.Defeat);
                        }
                    }
                    break;
            }
        }

        private void TickCombat(float dt, Vector3[] carPositions, int maxAliveCap)
        {
            CombatElapsed += dt;

            // 1. Dispatch scheduled enemy spawns respecting the hard alive budget
            while (_nextSpawnCursor < _waveSchedule.Count
                && _waveSchedule[_nextSpawnCursor].TimeSec <= CombatElapsed
                && AliveEnemiesCount < maxAliveCap)
            {
                ScrapScheduledSpawn sp = _waveSchedule[_nextSpawnCursor++];
                AliveEnemiesCount++;
                OnSpawnRequested?.Invoke(sp.Kind, sp.GateIndex);
            }

            // 2. Tick downed allies: 2s rescue by any alive teammate within 3.6m (max 2x with 2 helpers),
            //    2x drain when alone, or 15s automatic respawn!
            for (int i = 0; i < MaxPlayers; i++)
            {
                if (!_players[i].Active || !_players[i].IsDowned) continue;

                int helperCount = 0;
                int primaryHelper = -1;
                if (carPositions != null && i < carPositions.Length)
                {
                    Vector3 downedPos = carPositions[i];
                    for (int j = 0; j < MaxPlayers && j < carPositions.Length; j++)
                    {
                        if (j == i || !_players[j].Active || _players[j].IsDowned) continue;
                        Vector3 d = carPositions[j] - downedPos;
                        d.y = 0f;
                        if (d.magnitude <= ScrapCatalog.ReviveRadius)
                        {
                            helperCount++;
                            if (primaryHelper < 0) primaryHelper = j;
                        }
                    }
                }

                if (helperCount > 0)
                {
                    float rate = Mathf.Min(2.0f, helperCount);
                    _players[i].ReviveProgressSec += dt * rate;
                    if (_players[i].ReviveProgressSec >= ScrapCatalog.ReviveDurationSec)
                    {
                        CompleteRevive(i, primaryHelper);
                        continue;
                    }
                }
                else
                {
                    _players[i].ReviveProgressSec = Mathf.Max(0f, _players[i].ReviveProgressSec - dt * ScrapCatalog.ReviveDrainMultiplier);
                }

                _players[i].AutoRespawnRemaining -= dt;
                if (_players[i].AutoRespawnRemaining <= 0f)
                {
                    CompleteRevive(i, -1);
                }
            }

            // 3. Check objective completion
            if (CurrentObjective == ScrapObjective.Survival)
            {
                if (CombatElapsed >= SurvivalDuration)
                {
                    AliveEnemiesCount = 0;
                    _nextSpawnCursor = _waveSchedule.Count;
                    OnSurvivalTimeUpClearEnemies?.Invoke();
                    CompleteCurrentWave();
                }
            }
            else
            {
                if (_nextSpawnCursor >= _waveSchedule.Count && AliveEnemiesCount <= 0)
                {
                    CompleteCurrentWave();
                }
            }
        }

        private void CompleteRevive(int revivedSlot, int helperSlot)
        {
            _players[revivedSlot].IsDowned = false;
            _players[revivedSlot].ReviveProgressSec = 0f;
            _players[revivedSlot].AutoRespawnRemaining = 0f;
            _players[revivedSlot].DownedByEnemyId = -1;

            if (helperSlot >= 0 && helperSlot < MaxPlayers)
            {
                _players[revivedSlot].Hp = _players[revivedSlot].MaxHp * ScrapCatalog.ReviveHpFraction;
                _players[revivedSlot].Scrap += ScrapCatalog.ReviveBonusScrap;
                _players[helperSlot].Scrap += ScrapCatalog.ReviveBonusScrap;
                _players[helperSlot].RevivesGiven++;
                TotalScrapEarned += ScrapCatalog.ReviveBonusScrap;
            }
            else
            {
                _players[revivedSlot].Hp = _players[revivedSlot].MaxHp * ScrapCatalog.AutoRespawnHpFraction;
            }

            OnPlayerRevived?.Invoke(revivedSlot, helperSlot);
        }

        private void CompleteCurrentWave()
        {
            ScrapWaveSpec spec = ScrapWaveTable.GetWaveSpec(Wave);
            if (spec.CompletionBonusScrap > 0)
                CollectScrap(spec.CompletionBonusScrap);

            SetPhase(ScrapPhase.WaveCleared);
        }

        public bool DamagePlayer(int slot, float amount, int enemyId = -1)
        {
            if (Phase != ScrapPhase.Combat) return false;
            if (slot < 0 || slot >= MaxPlayers || !_players[slot].Active || _players[slot].IsDowned) return false;
            if (amount <= 0f) return false;

            _players[slot].Hp = Mathf.Max(0f, _players[slot].Hp - amount);
            if (_players[slot].Hp <= 0f)
            {
                _players[slot].IsDowned = true;
                _players[slot].ReviveProgressSec = 0f;
                _players[slot].AutoRespawnRemaining = ScrapCatalog.AutoRespawnDurationSec;
                _players[slot].DownedByEnemyId = enemyId;
                OnPlayerDowned?.Invoke(slot);

                if (AreAllActivePlayersDowned())
                {
                    TriggerWaveLost("scrap.defeat.team_wiped");
                }
                return true;
            }
            return false;
        }

        public bool ApplyFallDamage(int slot)
        {
            if (slot < 0 || slot >= MaxPlayers || !_players[slot].Active || _players[slot].IsDowned) return false;
            return DamagePlayer(slot, _players[slot].MaxHp * ScrapCatalog.FallDamageFraction, -1);
        }

        public void DamageReactor(float amount)
        {
            if (Phase != ScrapPhase.Combat || amount <= 0f) return;
            ReactorHp = Mathf.Max(0f, ReactorHp - amount);
            if (ReactorHp <= 0f)
            {
                TriggerWaveLost("scrap.defeat.reactor_destroyed");
            }
        }

        public void NotifyEnemyKilled(ScrapEnemyKind kind, int killerSlot)
        {
            if (ScrapCatalog.IsAlliedActor(kind)) return;
            AliveEnemiesCount = Mathf.Max(0, AliveEnemiesCount - 1);
            TotalKills++;
            if (killerSlot >= 0 && killerSlot < MaxPlayers && _players[killerSlot].Active)
                _players[killerSlot].Kills++;
        }

        /// <summary>
        /// Awards identical shared scrap to EVERY active player's individual wallet!
        /// </summary>
        public void CollectScrap(int amount)
        {
            if (amount <= 0) return;
            TotalScrapEarned += amount;
            for (int i = 0; i < MaxPlayers; i++)
            {
                if (_players[i].Active)
                    _players[i].Scrap += amount;
            }
            OnScrapAwarded?.Invoke(amount);
        }

        public bool SetReady(int slot, bool ready)
        {
            if (slot < 0 || slot >= MaxPlayers || !_players[slot].Active) return false;
            _players[slot].Ready = ready;
            return true;
        }

        public bool RetryCurrentWave()
        {
            if (!CanRetryWave) return false;
            if (RetriesRemaining > 0) RetriesRemaining--;

            // Restore wave-start wallets & Reactor HP (minimum 35% so retries stay fair)
            ReactorHp = Mathf.Max(_waveStartReactorHp, ReactorMaxHp * ScrapCatalog.RetryReactorMinFraction);
            for (int i = 0; i < MaxPlayers; i++)
                _players[i].Scrap = _waveStartWallets[i];

            DefeatReasonKey = string.Empty;
            PrepareWave(Wave, captureSnapshot: false);
            SetPhase(ScrapPhase.Intro);
            return true;
        }

        private void TriggerWaveLost(string reasonKey)
        {
            DefeatReasonKey = reasonKey;
            if (CanRetryWave)
                SetPhase(ScrapPhase.WaveLost);
            else
                SetPhase(ScrapPhase.Defeat);
        }

        private bool AreAllActivePlayersDowned()
        {
            for (int i = 0; i < MaxPlayers; i++)
            {
                if (_players[i].Active && !_players[i].IsDowned)
                    return false;
            }
            return true;
        }

        private bool AllActivePlayersReady()
        {
            for (int i = 0; i < MaxPlayers; i++)
            {
                if (_players[i].Active && !_players[i].Ready)
                    return false;
            }
            return true;
        }

        private void SetPhase(ScrapPhase next)
        {
            if (Phase == next) return;
            Phase = next;
            PhaseElapsed = 0f;
            OnPhaseChanged?.Invoke(next);
        }
    }
}
