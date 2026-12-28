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
    /// F-187 / F-192: Pure deterministic match state machine for FERRALLA / SCRAP (1-4 player co-op PvE).
    /// Owns all 10 waves + seeded Endless mode, all 8 objectives, Titan + 3-phase Shredder boss state,
    /// roguelite 1-of-3 mutator votes every 2 waves + Nightmare adverse mutators, persistent Reactor HP,
    /// upgrades, combos, Rage/Frenzy, downed/rescue/auto-respawn, and wave retry snapshots.
    /// Zero Unity Transform/Scene access — 100% unit-testable and host-authoritative.
    /// </summary>
    public sealed class ScrapMatchEngine
    {
        public const int MaxPlayers = 4;
        public const float IntroDurationSec = 3.2f;
        public const float WaveClearedDurationSec = 2.4f;
        public const float VoteDurationSec = 12.0f;
        public const float ShopDurationSec = 35.0f;
        public const float WaveClearedFreeReactorHealFraction = 0.03f;
        public const float WaveLostPauseSec = 2.6f;
        public const float RegenOutOfCombatDelaySec = 4.5f;
        public const int WaveClearReviveHelperSlot = -2;
        public const float WaveClearReviveHpFraction = 0.50f;

        public ScrapPhase Phase { get; private set; } = ScrapPhase.Boot;
        public ScrapDifficulty Difficulty { get; private set; } = ScrapDifficulty.Normal;
        public int Wave { get; private set; } = 1;
        public int TotalWaves { get; private set; } = ScrapWaveTable.CurrentTotalWaves;
        public bool IsEndlessMode => Difficulty == ScrapDifficulty.Endless;
        public bool IsCampaignFinale { get; private set; }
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
        public ScrapMutatorState Mutators { get; } = new ScrapMutatorState();
        public ScrapObjectiveTracker ObjectiveState { get; } = new ScrapObjectiveTracker();
        public ScrapBossState BossState { get; } = new ScrapBossState();

        public bool IsEnded => Phase == ScrapPhase.Victory || Phase == ScrapPhase.Defeat;
        public bool CanRetryWave => RetriesRemaining < 0 || RetriesRemaining > 0;
        public int PendingSpawnsCount => Math.Max(0, _waveSchedule.Count - _nextSpawnCursor);
        public int TotalEnemiesRemaining => AliveEnemiesCount + PendingSpawnsCount;

        public event Action<ScrapPhase> OnPhaseChanged;
        public event Action<int> OnPlayerDowned;
        public event Action<int, float> OnPlayerDamaged; // slot, damageAmount
        public event Action<int, float> OnPlayerHealed; // slot, healAmount (lifesteal / vampirism)
        public event Action<int, int> OnPlayerRevived; // revivedSlot, helperSlot (-1 = auto respawn, -2 = wave clear)
        public event Action<ScrapEnemyKind, int> OnSpawnRequested; // kind, gateIndex
        public event Action<int> OnScrapAwarded; // amount per player
        public event Action OnSurvivalTimeUpClearEnemies;
        public event Action<ScrapCombo, string> OnComboTriggered;
        public event Action<int> OnMutatorChosen; // winning mutator bit index
        public event Action OnReactorLastChanceTriggered;

        private readonly ScrapPlayerState[] _players = new ScrapPlayerState[MaxPlayers];
        private readonly bool[] _slotIsHuman = new bool[MaxPlayers];
        private readonly List<ScrapScheduledSpawn> _waveSchedule = new List<ScrapScheduledSpawn>(80);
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

        public ScrapMutatorModifiers GetMutatorModifiers()
        {
            return Mutators.ComputeModifiers();
        }

        public float GetPhaseRemainingSeconds()
        {
            switch (Phase)
            {
                case ScrapPhase.Intro: return Mathf.Max(0f, IntroDurationSec - PhaseElapsed);
                case ScrapPhase.WaveCleared: return Mathf.Max(0f, WaveClearedDurationSec - PhaseElapsed);
                case ScrapPhase.Vote: return Mathf.Max(0f, VoteDurationSec - PhaseElapsed);
                case ScrapPhase.Shop: return Mathf.Max(0f, ShopDurationSec - PhaseElapsed);
                case ScrapPhase.WaveLost: return Mathf.Max(0f, WaveLostPauseSec - PhaseElapsed);
                case ScrapPhase.Combat:
                    if (CurrentObjective == ScrapObjective.Survival)
                        return Mathf.Max(0f, SurvivalDuration - CombatElapsed);
                    if (CurrentObjective == ScrapObjective.Territory)
                        return Mathf.Max(0f, ScrapObjectiveTracker.TerritoryTimeLimitSec - ObjectiveState.ElapsedSec);
                    if (CurrentObjective == ScrapObjective.Hunt)
                        return Mathf.Max(0f, ScrapObjectiveTracker.HuntEscapeTotalSec - ObjectiveState.ElapsedSec);
                    return CombatElapsed;
                default: return 0f;
            }
        }

        public void SetSlotHumanFlags(bool[] isHuman)
        {
            for (int i = 0; i < MaxPlayers; i++)
                _slotIsHuman[i] = isHuman != null && i < isHuman.Length ? isHuman[i] : (i == 0);
        }

        public void Begin(ScrapDifficulty difficulty, bool[] activeSlots, int seed, int totalWaves = ScrapWaveTable.CurrentTotalWaves, bool campaignFinale = false)
        {
            Difficulty = difficulty;
            MatchSeed = seed;
            IsCampaignFinale = campaignFinale && difficulty != ScrapDifficulty.Endless;
            TotalWaves = difficulty == ScrapDifficulty.Endless
                ? 999
                : (IsCampaignFinale ? ScrapWaveTable.CampaignFinaleTotalWaves : Mathf.Max(1, totalWaves));
            Wave = 1;
            RetriesRemaining = ScrapCatalog.GetDifficulty(difficulty).Retries;
            AliveEnemiesCount = 0;
            TotalKills = 0;
            TotalScrapEarned = 0;
            DefeatReasonKey = string.Empty;

            Upgrades.ResetAll();
            Combos.Reset();
            RageMeter.Reset();
            Mutators.Reset();

            // Section 3.9: Nightmare starts with 1 adverse mutator (and adds a 2nd after wave 5!)
            if (difficulty == ScrapDifficulty.Nightmare)
                Mutators.EnableRandomNightmareAdverse(MatchSeed, stageIndex: 0);

            SyncReactorMaxHpFromMutators(preserveRatio: false);
            ReactorHp = ReactorMaxHp;

            int activeCount = 0;
            for (int i = 0; i < MaxPlayers; i++)
            {
                bool active = activeSlots != null && i < activeSlots.Length ? activeSlots[i] : (i < 2);
                _slotIsHuman[i] = active;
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

            if (activeCount < 1)
            {
                _players[0].Active = true;
                _slotIsHuman[0] = true;
                activeCount = 1;
            }
            _activeTeamSize = Mathf.Clamp(activeCount, 1, MaxPlayers);

            PrepareWave(1, captureSnapshot: true);
            SetPhase(ScrapPhase.Intro);
        }

        private void PrepareWave(int waveNumber, bool captureSnapshot)
        {
            Wave = waveNumber;
            ScrapWaveSpec spec = ScrapWaveTable.GetWaveSpec(waveNumber, MatchSeed, IsCampaignFinale);
            CurrentObjective = spec.Objective;
            SurvivalDuration = spec.DurationSec;
            CombatElapsed = 0f;
            AliveEnemiesCount = 0;
            _nextSpawnCursor = 0;
            Mutators.LastChanceUsedThisWave = false;
            ObjectiveState.ResetForWave(CurrentObjective);

            if (CurrentObjective == ScrapObjective.Boss)
            {
                float bossHp = ScrapCatalog.ComputeScaledEnemyHp(ScrapEnemyKind.Boss, waveNumber, _activeTeamSize, Difficulty);
                BossState.Begin(bossHp);
            }

            _waveSchedule.Clear();
            _waveSchedule.AddRange(ScrapWaveTable.BuildSpawnSchedule(waveNumber, _activeTeamSize, Difficulty, MatchSeed, Mutators.ActiveBits, IsCampaignFinale));
            Combos.Reset();

            bool resetFullHp = waveNumber <= 1 || !captureSnapshot;
            for (int i = 0; i < MaxPlayers; i++)
            {
                if (!_players[i].Active) continue;
                ScrapPlayerEffectiveStats stats = Upgrades.GetEffectiveStats(i);
                float nextMaxHp = Mathf.Max(1f, Mathf.Round(ScrapCatalog.BasePlayerMaxHp * stats.MaxHpMult));
                _players[i].MaxHp = nextMaxHp;
                if (resetFullHp)
                {
                    _players[i].Hp = nextMaxHp;
                }
                else
                {
                    // F-200: Preserve HP carried out of the Shop (e.g. 50% HP after wave-end revive,
                    // or 100% if the player bought Car Heal in the Shop!).
                    float carried = _players[i].IsDowned || _players[i].Hp <= 0f
                        ? Mathf.Max(1f, Mathf.Round(nextMaxHp * WaveClearReviveHpFraction))
                        : _players[i].Hp;
                    _players[i].Hp = Mathf.Clamp(carried, 1f, nextMaxHp);
                }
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
            Tick(dt, carPositions, Vector3.zero, null, null, null, 0, maxAliveCap);
        }

        public void Tick(
            float dt,
            Vector3[] carPositions,
            Vector3 arenaCenter,
            Vector3[] enemyPositions,
            ScrapEnemyKind[] enemyKinds,
            bool[] enemyActive,
            int enemyCount,
            int maxAliveCap = ScrapCatalog.DefaultMaxAliveEnemies)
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
                    TickCombat(dt, carPositions, arenaCenter, enemyPositions, enemyKinds, enemyActive, enemyCount,
                        Mathf.Clamp(maxAliveCap, 1, ScrapCatalog.HardMaxAliveEnemies));
                    break;

                case ScrapPhase.WaveCleared:
                    if (PhaseElapsed >= WaveClearedDurationSec)
                    {
                        if (!IsEndlessMode && Wave >= TotalWaves)
                        {
                            SetPhase(ScrapPhase.Victory);
                        }
                        else
                        {
                            // Nightmare adds a 2nd adverse mutator after Wave 5!
                            if (Difficulty == ScrapDifficulty.Nightmare && Wave == 5)
                            {
                                int added = Mutators.EnableRandomNightmareAdverse(MatchSeed, stageIndex: 1);
                                if (added >= 0)
                                {
                                    SyncReactorMaxHpFromMutators(preserveRatio: true);
                                    OnMutatorChosen?.Invoke(added);
                                }
                            }

                            // Section 3.6: WaveCleared restores 5% Reactor HP for free
                            ReactorHp = Mathf.Min(ReactorMaxHp, ReactorHp + ReactorMaxHp * WaveClearedFreeReactorHealFraction);
                            for (int i = 0; i < MaxPlayers; i++)
                                _players[i].Ready = false;

                            // Section 3.8: Mutator vote after waves 2, 4, 6, 8 (and even Endless waves) before Shop!
                            bool shouldVote = (Wave % 2 == 0) && Mutators.OpenVote(MatchSeed, Wave);
                            if (shouldVote)
                                SetPhase(ScrapPhase.Vote);
                            else
                                SetPhase(ScrapPhase.Shop);
                        }
                    }
                    break;

                case ScrapPhase.Vote:
                    if (AllActiveHumansVoted() || PhaseElapsed >= VoteDurationSec)
                    {
                        FinalizeVoteAndOpenShop();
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
                            RetryCurrentWave();
                        else
                            SetPhase(ScrapPhase.Defeat);
                    }
                    break;
            }
        }

        private void TickCombat(
            float dt,
            Vector3[] carPositions,
            Vector3 arenaCenter,
            Vector3[] enemyPositions,
            ScrapEnemyKind[] enemyKinds,
            bool[] enemyActive,
            int enemyCount,
            int maxAliveCap)
        {
            CombatElapsed += dt;
            RageMeter.Tick(dt);
            ScrapMutatorModifiers mut = Mutators.ComputeModifiers();

            // 1. Dispatch scheduled enemy spawns respecting the alive cap
            while (_nextSpawnCursor < _waveSchedule.Count
                && _waveSchedule[_nextSpawnCursor].TimeSec <= CombatElapsed
                && AliveEnemiesCount < maxAliveCap)
            {
                ScrapScheduledSpawn sp = _waveSchedule[_nextSpawnCursor++];
                AliveEnemiesCount++;
                OnSpawnRequested?.Invoke(sp.Kind, sp.GateIndex);
            }

            // 2. Tick out-of-damage Regeneration (1%/2%/3% HP/s after 4.5s without taking damage)
            for (int i = 0; i < MaxPlayers; i++)
            {
                if (!_players[i].Active || _players[i].IsDowned) continue;
                _players[i].TimeSinceCombatSec += dt;
                if (_players[i].TimeSinceCombatSec > RegenOutOfCombatDelaySec && _players[i].Hp < _players[i].MaxHp)
                {
                    float regenPct = Upgrades.GetEffectiveStats(i).RegenPctPerSec;
                    if (regenPct > 0f)
                    {
                        float activeDt = Mathf.Min(dt, _players[i].TimeSinceCombatSec - RegenOutOfCombatDelaySec);
                        _players[i].Hp = Mathf.Min(_players[i].MaxHp, _players[i].Hp + _players[i].MaxHp * regenPct * activeDt);
                    }
                }
            }

            // 3. Tick downed allies: 2s rescue (accelerated by Repair upgrade & Pro Mechanics 2x mutator!)
            bool[] aliveFlags = new bool[MaxPlayers];
            for (int i = 0; i < MaxPlayers; i++)
                aliveFlags[i] = _players[i].Active && !_players[i].IsDowned;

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
                                totalRate += Upgrades.GetEffectiveStats(j).ReviveSpeedMult * mut.ReviveSpeedMult;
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

            // 4. Tick & evaluate all 8 objectives cleanly!
            ObjectiveState.TickObjective(dt, arenaCenter, carPositions, aliveFlags, enemyPositions, enemyKinds, enemyActive, enemyCount);
            ScrapObjectiveOutcome outcome = ObjectiveState.EvaluateOutcome(
                CombatElapsed, SurvivalDuration, PendingSpawnsCount, AliveEnemiesCount, out string failReason);

            if (outcome == ScrapObjectiveOutcome.Won)
            {
                if (CurrentObjective == ScrapObjective.Survival
                    || CurrentObjective == ScrapObjective.Escort
                    || CurrentObjective == ScrapObjective.Territory
                    || CurrentObjective == ScrapObjective.Hunt
                    || CurrentObjective == ScrapObjective.Boss
                    || CurrentObjective == ScrapObjective.Interception)
                {
                    AliveEnemiesCount = 0;
                    _nextSpawnCursor = _waveSchedule.Count;
                    OnSurvivalTimeUpClearEnemies?.Invoke();
                }
                CompleteCurrentWave();
            }
            else if (outcome == ScrapObjectiveOutcome.Lost)
            {
                TriggerWaveLost(string.IsNullOrEmpty(failReason) ? "scrap.defeat.reactor_destroyed" : failReason);
            }
        }

        private void CompleteRevive(int revivedSlot, int helperSlot)
        {
            ScrapMutatorModifiers mut = Mutators.ComputeModifiers();
            _players[revivedSlot].IsDowned = false;
            _players[revivedSlot].ReviveProgressSec = 0f;
            _players[revivedSlot].AutoRespawnRemaining = 0f;
            _players[revivedSlot].DownedByEnemyId = -1;
            _players[revivedSlot].TimeSinceCombatSec = 0f;

            if (helperSlot >= 0 && helperSlot < MaxPlayers)
            {
                _players[revivedSlot].Hp = _players[revivedSlot].MaxHp * mut.ReviveHpFraction;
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
            // F-200 / F-201: If any teammate died mid-wave while surviving teammates finished the round,
            // revive every downed player immediately at 50% HP (firing OnPlayerRevived so physics unlocks cleanly!)
            // so they can purchase full HP restoration in the between-wave Shop menu.
            for (int i = 0; i < MaxPlayers; i++)
            {
                if (!_players[i].Active || !_players[i].IsDowned) continue;
                _players[i].IsDowned = false;
                _players[i].ReviveProgressSec = 0f;
                _players[i].AutoRespawnRemaining = 0f;
                _players[i].DownedByEnemyId = -1;
                _players[i].TimeSinceCombatSec = 0f;
                _players[i].Hp = Mathf.Max(1f, Mathf.Round(_players[i].MaxHp * WaveClearReviveHpFraction));
                OnPlayerRevived?.Invoke(i, WaveClearReviveHelperSlot);
            }

            ScrapWaveSpec spec = ScrapWaveTable.GetWaveSpec(Wave, MatchSeed, IsCampaignFinale);
            if (spec.CompletionBonusScrap > 0)
                CollectScrap(spec.CompletionBonusScrap);

            SetPhase(ScrapPhase.WaveCleared);
        }

        // =========================================================================
        // ROGUELITE MUTATOR VOTE (EVERY 2 WAVES)
        // =========================================================================

        public bool CastMutatorVote(int slot, int optionIndex)
        {
            if (Phase != ScrapPhase.Vote) return false;
            if (slot < 0 || slot >= MaxPlayers || !_players[slot].Active) return false;
            return Mutators.CastVote(slot, optionIndex);
        }

        public void FinalizeVoteAndOpenShop()
        {
            if (Phase != ScrapPhase.Vote) return;
            int chosenBit = Mutators.ResolveVote(MatchSeed, Wave);
            if (chosenBit >= 0)
            {
                SyncReactorMaxHpFromMutators(preserveRatio: true);
                OnMutatorChosen?.Invoke(chosenBit);
            }
            SetPhase(ScrapPhase.Shop);
        }

        private bool AllActiveHumansVoted()
        {
            int humans = 0;
            for (int i = 0; i < MaxPlayers; i++)
            {
                if (!_players[i].Active || !_slotIsHuman[i]) continue;
                humans++;
                if (Mutators.GetPlayerVote(i) < 0) return false;
            }
            return humans > 0;
        }

        private void SyncReactorMaxHpFromMutators(bool preserveRatio)
        {
            float ratio = ReactorMaxHp > 0.1f ? Mathf.Clamp01(ReactorHp / ReactorMaxHp) : 1f;
            ScrapMutatorModifiers mut = Mutators.ComputeModifiers();
            ReactorMaxHp = Mathf.Max(200f, Mathf.Round(ScrapCatalog.BaseReactorMaxHp * mut.ReactorMaxHpMult));
            if (preserveRatio)
                ReactorHp = Mathf.Clamp(Mathf.Round(ReactorMaxHp * ratio), 1f, ReactorMaxHp);
            else
                ReactorHp = Mathf.Min(ReactorHp, ReactorMaxHp);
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

            float repairAmount = ScrapUpgradeLedger.ReactorRepairHp * Mutators.ComputeModifiers().ReactorRepairMult;
            _players[slot].Scrap -= ScrapUpgradeLedger.ReactorRepairCost;
            ReactorHp = Mathf.Min(ReactorMaxHp, ReactorHp + repairAmount);
            return true;
        }

        /// <summary>
        /// F-200: Allows a player in the between-wave Shop to purchase personal car HP restoration
        /// (+50% MaxHP for 15 Scrap, so a player revived at 50% HP on wave clear restores straight to 100%).
        /// </summary>
        public bool TryHealPlayer(int slot)
        {
            if (Phase != ScrapPhase.Shop || slot < 0 || slot >= MaxPlayers || !_players[slot].Active || _players[slot].IsDowned)
                return false;
            if (_players[slot].Hp >= _players[slot].MaxHp - 0.01f) return false;
            if (_players[slot].Scrap < ScrapUpgradeLedger.CarHealCost) return false;

            float healAmount = Mathf.Max(1f, Mathf.Round(_players[slot].MaxHp * ScrapUpgradeLedger.CarHealFraction));
            _players[slot].Scrap -= ScrapUpgradeLedger.CarHealCost;
            _players[slot].Hp = Mathf.Min(_players[slot].MaxHp, _players[slot].Hp + healAmount);
            return true;
        }

        public void ApplyAutoAiShopping(int slot)
        {
            if (Phase != ScrapPhase.Shop || slot < 0 || slot >= MaxPlayers || !_players[slot].Active) return;

            int healSteps = 2;
            while (healSteps-- > 0 && _players[slot].Hp < _players[slot].MaxHp * 0.85f && _players[slot].Scrap >= ScrapUpgradeLedger.CarHealCost)
            {
                if (!TryHealPlayer(slot)) break;
            }

            int repairBudgetSteps = 3;
            while (repairBudgetSteps-- > 0 && ReactorHp < ReactorMaxHp * 0.75f && _players[slot].Scrap >= ScrapUpgradeLedger.ReactorRepairCost)
            {
                if (!TryRepairReactor(slot)) break;
            }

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
        // COMBAT, COMBOS, RAGE, MUTATORS & RETRY
        // =========================================================================

        /// <summary>
        /// F-213: Dealing damage no longer cancels Regeneration (only taking damage resets the 2.5s Regen timer!)
        /// and applies both Shop Lifesteal (+6%/+12%/+18%) and Vampirism mutator (+8%) hit healing!
        /// </summary>
        public float NotifyPlayerDealtDamage(int slot, float damageDealt = 0f)
        {
            if (slot < 0 || slot >= MaxPlayers || !_players[slot].Active || _players[slot].IsDowned) return 0f;
            if (damageDealt <= 0f) return 0f;

            float stealPct = Upgrades.GetEffectiveStats(slot).LifestealPct + Mutators.ComputeModifiers().HitLifestealPct;
            if (stealPct <= 0f) return 0f;

            float healAmt = damageDealt * stealPct;
            return HealPlayer(slot, healAmt, notifyPopup: true);
        }

        public float HealPlayer(int slot, float amount, bool notifyPopup = false)
        {
            if (slot < 0 || slot >= MaxPlayers || !_players[slot].Active || _players[slot].IsDowned || amount <= 0f) return 0f;
            float before = _players[slot].Hp;
            _players[slot].Hp = Mathf.Min(_players[slot].MaxHp, before + amount);
            float applied = _players[slot].Hp - before;
            if (notifyPopup && applied >= 1.5f)
                OnPlayerHealed?.Invoke(slot, applied);
            return applied;
        }

        public void AddRage(float amount)
        {
            if (amount > 0f)
                RageMeter.AddRage(amount);
        }

        public int ComputeEffectiveScrapDrop(int baseScrap, float extraMultiplier = 1.0f)
        {
            if (baseScrap <= 0) return 0;
            float mult = Mathf.Max(0.1f, extraMultiplier) * Mutators.ComputeModifiers().ScrapMult;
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
            float prevHp = _players[slot].Hp;
            _players[slot].Hp = Mathf.Max(0f, prevHp - amount);
            float applied = prevHp - _players[slot].Hp;
            if (applied > 0.01f)
                OnPlayerDamaged?.Invoke(slot, applied);
            if (_players[slot].Hp <= 0f)
            {
                ScrapMutatorModifiers mut = Mutators.ComputeModifiers();
                _players[slot].IsDowned = true;
                _players[slot].ReviveProgressSec = 0f;
                _players[slot].AutoRespawnRemaining = mut.AutoRespawnDurationSec;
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
                ScrapMutatorModifiers mut = Mutators.ComputeModifiers();
                if (mut.HasLastChance && !Mutators.LastChanceUsedThisWave)
                {
                    Mutators.LastChanceUsedThisWave = true;
                    ReactorHp = Mathf.Max(1f, Mathf.Round(ReactorMaxHp * 0.15f));
                    OnReactorLastChanceTriggered?.Invoke();
                    return;
                }
                TriggerWaveLost("scrap.defeat.reactor_destroyed");
            }
        }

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
            {
                _players[killerSlot].Kills++;
                float vampHeal = Mutators.ComputeModifiers().KillHealHp;
                if (vampHeal > 0f) HealPlayer(killerSlot, vampHeal, notifyPopup: true);
            }

            if (kind == ScrapEnemyKind.Convoy) ObjectiveState.NotifyConvoyDestroyed();
            else if (kind == ScrapEnemyKind.Fugitive) ObjectiveState.NotifyFugitiveDestroyed();
            else if (kind == ScrapEnemyKind.Boss) ObjectiveState.NotifyBossDefeated();

            if (awardRage)
                RageMeter.AddRage(ScrapRageMeter.RagePerKill);

            if (enemyId >= 0)
            {
                Combos.ForgetEnemy(enemyId);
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
            // F-195: Always show the Defeat screen immediately when the Reactor breaks,
            // all players are downed, or an objective fails (players can choose Retry Wave from it if retries remain!).
            DefeatReasonKey = reasonKey;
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
