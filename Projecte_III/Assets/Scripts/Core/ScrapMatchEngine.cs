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
        public float TimeSinceCombatSec;
        public bool Ready;
        public int Kills;
        public int RevivesGiven;
    }

    /// <summary>
    /// F-187: Pure deterministic match state machine for FERRALLA / SCRAP (2-4 player co-op PvE).
    /// Owns wave progression, persistent central Reactor HP, per-player HP/wallets/upgrades/downed/revive/auto-respawn,
    /// shared Rage/Frenzy, combo tracking, deterministic spawn scheduling with alive-cap queuing, and wave retry snapshots.
    /// Zero Unity Transform/Scene access — 100% unit-testable and host-authoritative.
    /// </summary>
    public sealed class ScrapMatchEngine
    {
        public const int MaxPlayers = 4;
        public const float IntroDurationSec = 3.2f;
        public const float WaveClearedDurationSec = 2.4f;
        public const float ShopDurationSec = 35.0f;
        public const float WaveClearedFreeReactorHealFraction = 0.05f;
        public const float WaveLostPauseSec = 2.6f;
        public const float RegenOutOfCombatDelaySec = 5.0f;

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

        public ScrapUpgradeLedger Upgrades { get; } = new ScrapUpgradeLedger();
        public ScrapComboTracker Combos { get; } = new ScrapComboTracker();
        public ScrapRageMeter RageMeter { get; } = new ScrapRageMeter();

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
        public event Action<ScrapCombo, string> OnComboTriggered;

        private readonly ScrapPlayerState[] _players = new ScrapPlayerState[MaxPlayers];
        private readonly List<ScrapScheduledSpawn> _waveSchedule = new List<ScrapScheduledSpawn>(64);
        private int _nextSpawnCursor;
        private int _activeTeamSize = 2;

        // Wave-start retry snapshot so retrying restores wallets, upgrades & Reactor (clamped >= 35%) cleanly
        private float _waveStartReactorHp = ScrapCatalog.BaseReactorMaxHp;
        private readonly int[] _waveStartWallets = new int[MaxPlayers];

        public int ActivePlayerCount => _activeTeamSize;

        public ScrapPlayerState GetPlayerState(int slot)
        {
            if (slot < 0 || slot >= MaxPlayers) return default;
            return _players[slot];
        }

        public ScrapPlayerEffectiveStats GetPlayerEffectiveStats(int slot)
        {
            return Upgrades.GetEffectiveStats(slot);
        }

        public float GetPhaseRemainingSeconds()
        {
            switch (Phase)
            {
                case ScrapPhase.Intro: return Mathf.Max(0f, IntroDurationSec - PhaseElapsed);
                case ScrapPhase.WaveCleared: return Mathf.Max(0f, WaveClearedDurationSec - PhaseElapsed);
                case ScrapPhase.Shop: return Mathf.Max(0f, ShopDurationSec - PhaseElapsed);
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

            Upgrades.ResetAll();
            Combos.Reset();
            RageMeter.Reset();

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
                    TimeSinceCombatSec = 0f,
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
            Combos.Reset();

            // Revive/reset all active players to full upgraded MaxHP at wave start (Reactor HP intentionally persists!)
            for (int i = 0; i < MaxPlayers; i++)
            {
                if (!_players[i].Active) continue;
                ScrapPlayerEffectiveStats stats = Upgrades.GetEffectiveStats(i);
                _players[i].MaxHp = Mathf.Round(ScrapCatalog.BasePlayerMaxHp * stats.MaxHpMult);
                _players[i].Hp = _players[i].MaxHp;
                _players[i].IsDowned = false;
                _players[i].ReviveProgressSec = 0f;
                _players[i].AutoRespawnRemaining = 0f;
                _players[i].DownedByEnemyId = -1;
                _players[i].TimeSinceCombatSec = 0f;
                _players[i].Ready = false;
            }

            if (captureSnapshot)
            {
                _waveStartReactorHp = ReactorHp;
                for (int i = 0; i < MaxPlayers; i++)
                    _waveStartWallets[i] = _players[i].Scrap;
                Upgrades.CaptureWaveSnapshot();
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
                            // Section 3.6: WaveCleared restores 5% Reactor HP for free; Shop opens for 35s
                            ReactorHp = Mathf.Min(ReactorMaxHp, ReactorHp + ReactorMaxHp * WaveClearedFreeReactorHealFraction);
                            for (int i = 0; i < MaxPlayers; i++)
                                _players[i].Ready = false;
                            SetPhase(ScrapPhase.Shop);
                        }
                    }
                    break;

                case ScrapPhase.Shop:
                    if (AllActivePlayersReady() || PhaseElapsed >= ShopDurationSec)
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
            RageMeter.Tick(dt);

            // 1. Dispatch scheduled enemy spawns respecting the alive cap (which also accounts for Splitter reservations)
            while (_nextSpawnCursor < _waveSchedule.Count
                && _waveSchedule[_nextSpawnCursor].TimeSec <= CombatElapsed
                && AliveEnemiesCount < maxAliveCap)
            {
                ScrapScheduledSpawn sp = _waveSchedule[_nextSpawnCursor++];
                AliveEnemiesCount++;
                OnSpawnRequested?.Invoke(sp.Kind, sp.GateIndex);
            }

            // 2. Tick out-of-combat Regeneration (+1% HP/s per level after 5s without taking or dealing damage)
            for (int i = 0; i < MaxPlayers; i++)
            {
                if (!_players[i].Active || _players[i].IsDowned) continue;
                _players[i].TimeSinceCombatSec += dt;
                if (_players[i].TimeSinceCombatSec >= RegenOutOfCombatDelaySec && _players[i].Hp < _players[i].MaxHp)
                {
                    float regenPct = Upgrades.GetEffectiveStats(i).RegenPctPerSec;
                    if (regenPct > 0f)
                        _players[i].Hp = Mathf.Min(_players[i].MaxHp, _players[i].Hp + _players[i].MaxHp * regenPct * dt);
                }
            }

            // 3. Tick downed allies: 2s rescue by alive teammates within 3.6m (Repair upgrade accelerates rescue!)
            for (int i = 0; i < MaxPlayers; i++)
            {
                if (!_players[i].Active || !_players[i].IsDowned) continue;

                int helperCount = 0;
                int primaryHelper = -1;
                float totalRate = 0f;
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
                            if (helperCount <= 2)
                                totalRate += Upgrades.GetEffectiveStats(j).ReviveSpeedMult;
                        }
                    }
                }

                if (helperCount > 0)
                {
                    _players[i].ReviveProgressSec += dt * totalRate;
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

            // 4. Check objective completion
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
            _players[revivedSlot].TimeSinceCombatSec = 0f;

            if (helperSlot >= 0 && helperSlot < MaxPlayers)
            {
                _players[revivedSlot].Hp = _players[revivedSlot].MaxHp * ScrapCatalog.ReviveHpFraction;
                _players[revivedSlot].Scrap += ScrapCatalog.ReviveBonusScrap;
                _players[helperSlot].Scrap += ScrapCatalog.ReviveBonusScrap;
                _players[helperSlot].RevivesGiven++;
                TotalScrapEarned += ScrapCatalog.ReviveBonusScrap;
                RageMeter.AddRage(ScrapRageMeter.RagePerRevive);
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

        // =========================================================================
        // SHOP: UPGRADES, EXACT REFUNDS, REACTOR REPAIR & BOT AUTO-SHOPPING
        // =========================================================================

        public bool TryBuyUpgrade(int slot, ScrapUpgrade upgrade)
        {
            if (Phase != ScrapPhase.Shop || slot < 0 || slot >= MaxPlayers || !_players[slot].Active) return false;
            if (!Upgrades.TryBuy(slot, upgrade, Phase, ref _players[slot].Scrap, out _)) return false;
            SyncPlayerMaxHpPreservingRatio(slot);
            return true;
        }

        public bool TryRefundUpgrade(int slot, ScrapUpgrade upgrade)
        {
            if (Phase != ScrapPhase.Shop || slot < 0 || slot >= MaxPlayers || !_players[slot].Active) return false;
            if (!Upgrades.TryRefundOne(slot, upgrade, Phase, ref _players[slot].Scrap, out _)) return false;
            SyncPlayerMaxHpPreservingRatio(slot);
            return true;
        }

        public int TryRefundAllUpgrades(int slot)
        {
            if (Phase != ScrapPhase.Shop || slot < 0 || slot >= MaxPlayers || !_players[slot].Active) return 0;
            int refunded = Upgrades.RefundAll(slot, Phase, ref _players[slot].Scrap);
            if (refunded > 0)
                SyncPlayerMaxHpPreservingRatio(slot);
            return refunded;
        }

        public bool TryRepairReactor(int slot)
        {
            if (Phase != ScrapPhase.Shop || slot < 0 || slot >= MaxPlayers || !_players[slot].Active) return false;
            if (ReactorHp >= ReactorMaxHp - 0.01f) return false;
            if (_players[slot].Scrap < ScrapUpgradeLedger.ReactorRepairCost) return false;

            _players[slot].Scrap -= ScrapUpgradeLedger.ReactorRepairCost;
            ReactorHp = Mathf.Min(ReactorMaxHp, ReactorHp + ScrapUpgradeLedger.ReactorRepairHp);
            return true;
        }

        public void ApplyAutoAiShopping(int slot)
        {
            if (Phase != ScrapPhase.Shop || slot < 0 || slot >= MaxPlayers || !_players[slot].Active) return;

            // Pitch in on Reactor repair first if Reactor is below 75% HP
            int repairBudgetSteps = 3;
            while (repairBudgetSteps-- > 0 && ReactorHp < ReactorMaxHp * 0.75f && _players[slot].Scrap >= ScrapUpgradeLedger.ReactorRepairCost)
            {
                if (!TryRepairReactor(slot)) break;
            }

            // Spend scrap following Plan Section 2.8 priority order
            bool boughtAny = true;
            int guard = 30;
            while (boughtAny && guard-- > 0)
            {
                boughtAny = false;
                for (int i = 0; i < ScrapUpgradeLedger.AiBuyOrder.Length; i++)
                {
                    if (TryBuyUpgrade(slot, ScrapUpgradeLedger.AiBuyOrder[i]))
                    {
                        boughtAny = true;
                        break;
                    }
                }
            }

            SetReady(slot, true);
        }

        private void SyncPlayerMaxHpPreservingRatio(int slot)
        {
            if (slot < 0 || slot >= MaxPlayers || !_players[slot].Active) return;
            float ratio = _players[slot].MaxHp > 0.01f ? Mathf.Clamp01(_players[slot].Hp / _players[slot].MaxHp) : 1f;
            float newMax = Mathf.Round(ScrapCatalog.BasePlayerMaxHp * Upgrades.GetEffectiveStats(slot).MaxHpMult);
            _players[slot].MaxHp = Mathf.Max(1f, newMax);
            _players[slot].Hp = Mathf.Clamp(Mathf.Round(_players[slot].MaxHp * ratio), _players[slot].IsDowned ? 0f : 1f, _players[slot].MaxHp);
        }

        // =========================================================================
        // COMBAT, COMBOS, RAGE & RETRY
        // =========================================================================

        public void NotifyPlayerDealtDamage(int slot)
        {
            if (slot >= 0 && slot < MaxPlayers && _players[slot].Active)
                _players[slot].TimeSinceCombatSec = 0f;
        }

        public void AddRage(float amount)
        {
            if (amount > 0f)
                RageMeter.AddRage(amount);
        }

        public int ComputeEffectiveScrapDrop(int baseScrap, float extraMultiplier = 1.0f)
        {
            if (baseScrap <= 0) return 0;
            float mult = Mathf.Max(0.1f, extraMultiplier);
            if (RageMeter.IsFrenzyActive)
                mult *= ScrapRageMeter.FrenzyScrapMult;
            return Mathf.Max(1, Mathf.RoundToInt(baseScrap * mult));
        }

        public bool DamagePlayer(int slot, float amount, int enemyId = -1)
        {
            if (Phase != ScrapPhase.Combat) return false;
            if (slot < 0 || slot >= MaxPlayers || !_players[slot].Active || _players[slot].IsDowned) return false;
            if (amount <= 0f) return false;

            _players[slot].TimeSinceCombatSec = 0f;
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

        /// <summary>
        /// Tracks dynamic reinforcement spawns (e.g. Splitter spawning 2 Minis or Titan summons)
        /// so wave completion waits until all spawned children are cleared.
        /// </summary>
        public void NotifyDynamicEnemySpawned(ScrapEnemyKind kind)
        {
            if (!ScrapCatalog.IsAlliedActor(kind))
                AliveEnemiesCount++;
        }

        public void NotifyEnemyKilled(ScrapEnemyKind kind, int killerSlot, int enemyId = -1, bool awardRage = true)
        {
            if (ScrapCatalog.IsAlliedActor(kind)) return;
            AliveEnemiesCount = Mathf.Max(0, AliveEnemiesCount - 1);
            TotalKills++;
            if (killerSlot >= 0 && killerSlot < MaxPlayers && _players[killerSlot].Active)
                _players[killerSlot].Kills++;

            if (awardRage)
                RageMeter.AddRage(ScrapRageMeter.RagePerKill);

            if (enemyId >= 0)
            {
                Combos.ForgetEnemy(enemyId);
                // Check REVENGE combo: killing the exact enemy that downed a still-downed teammate!
                bool revengeTriggered = false;
                for (int i = 0; i < MaxPlayers; i++)
                {
                    if (_players[i].Active && _players[i].IsDowned && _players[i].DownedByEnemyId == enemyId)
                    {
                        _players[i].AutoRespawnRemaining = Mathf.Max(
                            ScrapComboTracker.RevengeMinRemainingSec,
                            _players[i].AutoRespawnRemaining - ScrapComboTracker.RevengeRespawnReductionSec);
                        _players[i].DownedByEnemyId = -1;
                        revengeTriggered = true;
                    }
                }
                if (revengeTriggered)
                {
                    RageMeter.AddRage(ScrapComboTracker.RevengeRage);
                    OnComboTriggered?.Invoke(ScrapCombo.Revenge, "-6s");
                }
            }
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

            // Restore wave-start wallets, upgrades & Reactor HP (minimum 35%); halve Rage per Plan 3.8!
            Upgrades.RestoreWaveSnapshot();
            RageMeter.OnWaveRetry();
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
