using System;
using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.Derby;
using MotorBrawl.Visuals;
using UnityEngine;

namespace MotorBrawl.Scrap
{
    /// <summary>
    /// F-187 (M3): Central runtime orchestrator for FERRALLA / SCRAP (2-4 player co-op PvE wave mode).
    /// Owns the deterministic ScrapMatchEngine (10 waves + seeded Endless, all 8 objectives, Titan + 3-phase Shredder boss,
    /// roguelite 1-of-3 mutator votes & 5 difficulties), central ScrapReactor, pooled enemies/pickups/FX,
    /// player bindings, Upgrade Shop, Mutator Vote UI, Combo/Frenzy HUD, Boss/Objective HUD, and Victory/Defeat UI.
    /// Runs the ONLY enemy FixedUpdate loop in SCRAP.
    /// </summary>
    public sealed class ScrapGameManager : MonoBehaviour
    {
        public static ScrapGameManager Instance { get; private set; }
        public static bool IsScrapActive => Instance != null && Instance.enabled && GameModeConfig.IsScrapMode;
        public static bool IsDuplicationActiveStatic =>
            Instance != null && (
                (Instance.NetworkClientMirror && (Instance.ClientMutatorBits & (1 << (int)ScrapMutator.Duplication)) != 0)
                || (!Instance.NetworkClientMirror && Instance.Engine != null && Instance.Engine.Mutators.Has(ScrapMutator.Duplication)));

        public static bool IsBossOrTitanActiveStatic =>
            Instance != null && Instance.Engine != null && Instance.Engine.Phase == ScrapPhase.Combat
            && ((Instance._activeBoss != null && Instance._activeBoss.IsActive)
                || (Instance._activeTitan != null && Instance._activeTitan.IsActive));

        public ushort ClientMutatorBits { get; set; }

        public ScrapMatchEngine Engine { get; private set; }
        public ScrapReactor Reactor { get; private set; }
        public ScrapEnemyPool EnemyPool { get; private set; }
        public ScrapPickupPool PickupPool { get; private set; }
        public ScrapFxPool FxPool { get; private set; }
        public ScrapObjectiveActors ObjectiveActors { get; private set; }
        public ScrapBossController BossController { get; private set; }
        public ScrapHud Hud { get; private set; }
        public ScrapShopUI ShopUI { get; private set; }
        public ScrapVoteUI VoteUI { get; private set; }
        public ScrapComboFrenzyFX ComboFrenzyFX { get; private set; }
        public ScrapBossHud BossHud { get; private set; }
        public ScrapResultUI ResultUI { get; private set; }
        public ScrapNetSync NetSync { get; private set; }
        public bool NetworkClientMirror { get; set; }
        private bool _frenzyOstPlaying;

        private GameObject _worldRoot;
        private PlayersManager _playersManager;
        private FinishRoundMenu _finishMenu;
        private readonly ScrapPlayerBinding[] _bindings = new ScrapPlayerBinding[ScrapMatchEngine.MaxPlayers];
        private readonly PlayerInputs[] _playerInputsBuf = new PlayerInputs[ScrapMatchEngine.MaxPlayers];
        private readonly bool[] _humanFlagsBuf = new bool[ScrapMatchEngine.MaxPlayers];
        private readonly Vector3[] _carPositionsBuf = new Vector3[ScrapMatchEngine.MaxPlayers];
        private readonly bool[] _carAliveBuf = new bool[ScrapMatchEngine.MaxPlayers];
        private readonly bool[] _carDownedBuf = new bool[ScrapMatchEngine.MaxPlayers];
        private readonly float[] _carReviveProgBuf = new float[ScrapMatchEngine.MaxPlayers];
        private readonly ScrapHud.PlayerHudSnapshot[] _hudSnapshots = new ScrapHud.PlayerHudSnapshot[ScrapMatchEngine.MaxPlayers];
        private readonly ScrapShopUI.PlayerShopView[] _shopViews = new ScrapShopUI.PlayerShopView[ScrapMatchEngine.MaxPlayers];
        private readonly ScrapVoteUI.PlayerVoteView[] _voteViews = new ScrapVoteUI.PlayerVoteView[ScrapMatchEngine.MaxPlayers];
        private readonly int[] _aiReviveAssignment = new int[ScrapMatchEngine.MaxPlayers];
        private readonly int[] _aiClaimedEnemyIds = new int[ScrapMatchEngine.MaxPlayers];
        private readonly Vector3[] _humanPosBuf = new Vector3[ScrapMatchEngine.MaxPlayers];
        private readonly List<(Collider a, Collider b)> _ignoredAllyColliderPairs = new List<(Collider, Collider)>(64);

        // Fixed-capacity FixedUpdate scratch buffers (zero heap allocations per physics tick)
        private readonly Vector3[] _enemyPosBuf = new Vector3[ScrapCatalog.EnemyPoolCapacity];
        private readonly float[] _enemyHpBuf = new float[ScrapCatalog.EnemyPoolCapacity];
        private readonly float[] _enemyMaxHpBuf = new float[ScrapCatalog.EnemyPoolCapacity];
        private readonly ScrapEnemyKind[] _enemyKindBuf = new ScrapEnemyKind[ScrapCatalog.EnemyPoolCapacity];
        private readonly bool[] _enemyActiveBuf = new bool[ScrapCatalog.EnemyPoolCapacity];

        // Special wave objective actors currently alive in pool
        private ScrapEnemyUnit _activeEscortTruck;
        private ScrapEnemyUnit _activeTitan;
        private ScrapEnemyUnit _activeBoss;
        private ScrapEnemyUnit _activeFugitive;
        private float _escortDamageCooldown;

        private bool _started;
        private bool _matchBegun;
        private bool _anyRevivedOnWaveClear;
        private float _hudRefreshTimer;
        private float _aiReviveReassignTimer;
        private int _matchSeed;
        private ushort _lastPushedMutatorBits = ushort.MaxValue;

        // F-203: Per-channel combat SFX throttling so simultaneous hits, explosions & pickup clusters never spike!
        private enum ScrapSfxChannel { Hit, ReactorHit, Blast, Pickup, Event, PlayerHurt }
        private readonly float[] _lastChannelSfxTime = { -10f, -10f, -10f, -10f, -10f, -10f };

        private void PlayBalancedScrapSfx(ScrapSfxChannel channel, string sfxName, float pitch = -1f)
        {
            if (AudioManager.Instance == null || string.IsNullOrEmpty(sfxName)) return;
            float now = Time.unscaledTime;
            int idx = (int)channel;
            float minGap;
            switch (channel)
            {
                case ScrapSfxChannel.ReactorHit: minGap = 0.24f; break;
                case ScrapSfxChannel.PlayerHurt: minGap = 0.18f; break;
                case ScrapSfxChannel.Blast:      minGap = 0.16f; break;
                case ScrapSfxChannel.Pickup:     minGap = 0.12f; break;
                case ScrapSfxChannel.Hit:        minGap = 0.10f; break;
                default:                         minGap = 0.05f; break;
            }
            if ((now - _lastChannelSfxTime[idx]) < minGap) return;
            _lastChannelSfxTime[idx] = now;
            AudioManager.Instance.Play_SFX(sfxName, pitch);
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            if (!GameModeConfig.IsScrapMode)
            {
                enabled = false;
                return;
            }

            RoundManager rm = FindObjectOfType<RoundManager>(true);
            if (rm != null) rm.enabled = false;

            _finishMenu = FindObjectOfType<FinishRoundMenu>(true);

            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            if (pmObj != null) _playersManager = pmObj.GetComponent<PlayersManager>();

            _worldRoot = new GameObject("ScrapWorld");
            GameObject enemiesRoot = new GameObject("Enemies");
            enemiesRoot.transform.SetParent(_worldRoot.transform, false);

            Vector3 arenaCenter = DerbyArenaManager.Instance != null ? DerbyArenaManager.Instance.ArenaCenter : Vector3.zero;
            Reactor = ScrapReactor.Create(_worldRoot.transform, arenaCenter);
            EnemyPool = new ScrapEnemyPool(enemiesRoot.transform, ScrapCatalog.EnemyPoolCapacity);
            PickupPool = ScrapPickupPool.Create(_worldRoot.transform, 48);
            FxPool = ScrapFxPool.Create(_worldRoot.transform);
            ObjectiveActors = ScrapObjectiveActors.Create(_worldRoot.transform, arenaCenter);
            BossController = ScrapBossController.Create(_worldRoot.transform);
            Hud = ScrapHud.Create();
            ComboFrenzyFX = ScrapComboFrenzyFX.Create();
            BossHud = ScrapBossHud.Create();
            VoteUI = ScrapVoteUI.Create(HandlePlayerCastVote);
            ShopUI = ScrapShopUI.Create(
                HandleShopBuyUpgrade,
                HandleShopRefundUpgrade,
                HandleShopRefundAll,
                HandleShopRepairReactor,
                HandleShopToggleReady,
                HandleShopHealCar);
            ResultUI = ScrapResultUI.Create(OnRetryWaveClicked, OnPlayAgainClicked, OnBackToLobbyClicked);

            for (int i = 0; i < ScrapMatchEngine.MaxPlayers; i++)
            {
                _shopViews[i] = new ScrapShopUI.PlayerShopView
                {
                    Upgrades = new ScrapShopUI.UpgradeSlotView[ScrapUpgradeLedger.UpgradeCount]
                };
            }

            Engine = new ScrapMatchEngine();
            Engine.OnPhaseChanged += HandlePhaseChanged;
            Engine.OnPlayerDowned += HandlePlayerDowned;
            Engine.OnPlayerDamaged += HandlePlayerDamaged;
            Engine.OnPlayerHealed += HandlePlayerHealed;
            Engine.OnPlayerRevived += HandlePlayerRevived;
            Engine.OnSpawnRequested += HandleSpawnRequested;
            Engine.OnSurvivalTimeUpClearEnemies += HandleSurvivalTimeUpClearEnemies;
            Engine.OnComboTriggered += HandleEngineComboTriggered;
            Engine.OnMutatorChosen += HandleMutatorChosen;
            Engine.OnReactorLastChanceTriggered += HandleLastChanceSaved;
            Engine.RageMeter.OnFrenzyStarted += HandleFrenzyStarted;
            Engine.RageMeter.OnFrenzyEnded += HandleFrenzyEnded;
            Engine.BossState.OnPhaseChanged += HandleBossPhaseChanged;
            Engine.BossState.OnStompDetonated += HandleBossStompDetonated;
            Engine.BossState.OnSummonKamikazes += HandleBossSummonKamikazes;

            BindActivePlayers();
            _matchSeed = unchecked(Environment.TickCount ^ 20261228);

            var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
            if (onlineNet != null && onlineNet.IsOnlineSessionActive)
            {
                NetSync = gameObject.AddComponent<ScrapNetSync>();
                NetSync.Initialize(this, onlineNet);
            }

            _started = true;
        }

        public ScrapNetSync EnsureNetSyncForTests()
        {
            if (NetSync == null)
            {
                NetSync = gameObject.AddComponent<ScrapNetSync>();
                NetSync.Initialize(this, MotorBrawl.Online.OnlineMultiplayerManager.Instance);
            }
            return NetSync;
        }

        public bool IsSlotCpu(int slot) => slot < 0 || slot >= _bindings.Length || _bindings[slot] == null || _bindings[slot].IsCpu;
        public bool IsSlotTurboActive(int slot) => slot >= 0 && slot < _bindings.Length && _bindings[slot] != null && _bindings[slot].TurboActiveRemaining > 0f;
        public Vector3 GetPlayerWorldPosSafe(int slot) => (slot >= 0 && slot < _bindings.Length && _bindings[slot] != null && _bindings[slot].CarTransform != null) ? _bindings[slot].CarTransform.position : Vector3.zero;
        public PlayerInputs[] GetPlayerInputsArray() => _playerInputsBuf;

        public void HandleDisconnectedSlotBecameCpu(int slot)
        {
            if (Engine == null || slot < 0 || slot >= ScrapMatchEngine.MaxPlayers) return;
            SyncHumanFlagsToEngine();
            if (Engine.Phase == ScrapPhase.Shop && Engine.GetPlayerState(slot).Active)
            {
                Engine.ApplyAutoAiShopping(slot);
                RefreshShopUI();
            }
        }

        private void BindActivePlayers()
        {
            bool[] activeSlots = new bool[ScrapMatchEngine.MaxPlayers];
            int boundCount = 0;
            if (_playersManager != null && _playersManager.players != null)
            {
                int limit = Mathf.Min(ScrapMatchEngine.MaxPlayers, _playersManager.players.Length);
                for (int i = 0; i < limit; i++)
                {
                    if (!_playersManager.IsSlotActiveForCurrentSession(i)) continue;
                    Transform car = _playersManager.GetPlayer(i);
                    if (car == null) continue;
                    activeSlots[i] = true;
                    Color accent = GetSlotAccentColor(i);
                    _bindings[i] = new ScrapPlayerBinding(i, car, accent);
                    _playerInputsBuf[i] = _bindings[i].Inputs;
                    boundCount++;
                }

                // F-195: When playing solo (1 human), ALWAYS bring at least 1 co-op AI teammate!
                if (boundCount == 1 && limit >= 2)
                {
                    for (int i = 0; i < limit; i++)
                    {
                        if (activeSlots[i]) continue;
                        Transform aiCar = _playersManager.GetPlayer(i);
                        if (aiCar == null) continue;
                        GameObject slotRoot = aiCar.parent != null ? aiCar.parent.gameObject : aiCar.gameObject;
                        slotRoot.SetActive(true);
                        PlayerVehicleScript aiPv = aiCar.GetComponent<PlayerVehicleScript>();
                        if (aiPv != null) aiPv.iaEnabled = true;
                        _playersManager.numOfPlayers = Mathf.Max(2, _playersManager.numOfPlayers);
                        activeSlots[i] = true;
                        Color accent = GetSlotAccentColor(i);
                        _bindings[i] = new ScrapPlayerBinding(i, aiCar, accent);
                        _playerInputsBuf[i] = _bindings[i].Inputs;
                        boundCount++;
                        break;
                    }
                }
            }

            bool isCampaignScrap = CampaignSession.IsActive
                && CampaignSession.CurrentLevel != null
                && CampaignSession.CurrentLevel.Mode == MatchMode.Scrap;
            int configuredWaves = isCampaignScrap && CampaignSession.CurrentLevel.ScrapTotalWaves > 0
                ? CampaignSession.CurrentLevel.ScrapTotalWaves
                : ScrapWaveTable.CurrentTotalWaves;
            ScrapDifficulty configuredDiff = isCampaignScrap
                ? CampaignSession.CurrentLevel.ScrapDifficulty
                : GameModeConfig.CurrentScrapDifficulty;

            Engine.Begin(configuredDiff, activeSlots, _matchSeed, configuredWaves, campaignFinale: isCampaignScrap);
            SyncHumanFlagsToEngine();
            SetAlliedPlayerCollisionsIgnored(true);
        }

        /// <summary>
        /// F-194: Disables physical collider-vs-collider collisions between allied player/AI cars during SCRAP co-op
        /// so teammates and AI bots NEVER block, jam, or shove each other off the arena (restored cleanly on OnDestroy).
        /// </summary>
        private void SetAlliedPlayerCollisionsIgnored(bool ignore)
        {
            if (!ignore)
            {
                for (int i = 0; i < _ignoredAllyColliderPairs.Count; i++)
                {
                    var pair = _ignoredAllyColliderPairs[i];
                    if (pair.a != null && pair.b != null)
                        Physics.IgnoreCollision(pair.a, pair.b, false);
                }
                _ignoredAllyColliderPairs.Clear();
                return;
            }

            SetAlliedPlayerCollisionsIgnored(false);
            var perSlotCols = new List<Collider>[ScrapMatchEngine.MaxPlayers];
            for (int i = 0; i < ScrapMatchEngine.MaxPlayers; i++)
            {
                if (_bindings[i] == null || _bindings[i].CarTransform == null) continue;
                Transform root = _bindings[i].CarTransform.parent != null ? _bindings[i].CarTransform.parent : _bindings[i].CarTransform;
                Collider[] cols = root.GetComponentsInChildren<Collider>(true);
                perSlotCols[i] = new List<Collider>(cols.Length);
                for (int c = 0; c < cols.Length; c++)
                {
                    if (cols[c] != null && !cols[c].isTrigger)
                        perSlotCols[i].Add(cols[c]);
                }
            }

            for (int i = 0; i < ScrapMatchEngine.MaxPlayers; i++)
            {
                if (perSlotCols[i] == null) continue;
                for (int j = i + 1; j < ScrapMatchEngine.MaxPlayers; j++)
                {
                    if (perSlotCols[j] == null) continue;
                    for (int a = 0; a < perSlotCols[i].Count; a++)
                    {
                        Collider ca = perSlotCols[i][a];
                        if (ca == null) continue;
                        for (int b = 0; b < perSlotCols[j].Count; b++)
                        {
                            Collider cb = perSlotCols[j][b];
                            if (cb == null || ca == cb) continue;
                            Physics.IgnoreCollision(ca, cb, true);
                            _ignoredAllyColliderPairs.Add((ca, cb));
                        }
                    }
                }
            }
        }

        private void SyncHumanFlagsToEngine()
        {
            for (int i = 0; i < ScrapMatchEngine.MaxPlayers; i++)
                _humanFlagsBuf[i] = _bindings[i] != null && !_bindings[i].IsCpu;
            Engine.SetSlotHumanFlags(_humanFlagsBuf);
        }

        private Color GetSlotAccentColor(int slot)
        {
            switch (slot)
            {
                case 0: return CartoonUITheme.HotCrimson;
                case 1: return CartoonUITheme.ArcadeBlue;
                case 2: return CartoonUITheme.Emerald;
                default: return CartoonUITheme.SunGold;
            }
        }

        private void Update()
        {
            if (!_started || Engine == null) return;

            float dt = Time.deltaTime;
            if (!_matchBegun)
            {
                if (HasAnyCarStartedRace())
                {
                    _matchBegun = true;
                    HandlePhaseChanged(Engine.Phase);
                }
                else
                {
                    PushHudSnapshot();
                    return;
                }
            }

            Vector3 arenaCenter = DerbyArenaManager.Instance != null ? DerbyArenaManager.Instance.ArenaCenter : Vector3.zero;

            if (!NetworkClientMirror)
            {
                SyncHumanFlagsToEngine();
                CollectPlayerPositionBuffers();

                ScrapMutatorModifiers mut = Engine.GetMutatorModifiers();
                bool combatActive = Engine.Phase == ScrapPhase.Combat;
                bool frenzyActive = Engine.RageMeter.IsFrenzyActive;
                for (int i = 0; i < ScrapMatchEngine.MaxPlayers; i++)
                {
                    if (_bindings[i] != null)
                    {
                        // F-201 fail-safe: a living player must NEVER stay frozen/kinematic/braked across wave transitions!
                        if (!Engine.GetPlayerState(i).IsDowned && _bindings[i].IsDownedLocked)
                            _bindings[i].SetDowned(false, arenaCenter: arenaCenter, grantImmunity: false);

                        ScrapPlayerEffectiveStats stats = Engine.GetPlayerEffectiveStats(i);
                        _bindings[i].Tick(dt, combatActive, stats, frenzyActive, mut.PlayerSpeedMult, mut.PlayerBrakeReverseMult, arenaCenter);
                        if (combatActive && _bindings[i].ConsumeDownedDistressSparkDue(dt) && FxPool != null && _bindings[i].CarTransform != null)
                            FxPool.PlayImpactSparks(_bindings[i].CarTransform.position + Vector3.up * 0.9f, CartoonUITheme.HotCrimson);
                    }
                }

                if (PickupPool != null && !Engine.IsEnded)
                {
                    int collected = PickupPool.TickAndCollect(dt, _carPositionsBuf, _carAliveBuf);
                    if (collected > 0)
                    {
                        Engine.CollectScrap(collected);
                        PlayBalancedScrapSfx(ScrapSfxChannel.Pickup, "ModifierBox_SFX", 1.32f);
                    }
                }

                int enemyCount = FillEnemyScratchBuffers();
                int splitterReserve = EnemyPool != null ? EnemyPool.CountActiveSplitters() * 2 : 0;
                int effectiveAliveCap = Mathf.Max(6, ScrapCatalog.DefaultMaxAliveEnemies - splitterReserve);
                Engine.Tick(dt, _carPositionsBuf, arenaCenter, _enemyPosBuf, _enemyKindBuf, _enemyActiveBuf, enemyCount, effectiveAliveCap);

                _aiReviveReassignTimer -= dt;
                if (_aiReviveReassignTimer <= 0f)
                {
                    _aiReviveReassignTimer = 0.25f;
                    RecomputeAiReviveAssignments();
                }
            }

            if (Reactor != null && Engine.ReactorMaxHp > 0.1f)
                Reactor.SetHealthRatio(Engine.ReactorHp / Engine.ReactorMaxHp);

            if (ObjectiveActors != null)
            {
                ObjectiveActors.SetActiveObjective(Engine.CurrentObjective, Engine.Phase == ScrapPhase.Combat);
                if (Engine.Phase == ScrapPhase.Combat && Engine.CurrentObjective == ScrapObjective.Territory)
                    ObjectiveActors.UpdateTerritoryVisuals(Engine.ObjectiveState.TerritoryZoneMask, Time.time);
                if (Engine.Phase == ScrapPhase.Combat && Engine.CurrentObjective == ScrapObjective.Hunt)
                    ObjectiveActors.UpdateHuntBeacon(_activeFugitive != null && _activeFugitive.IsActive ? (Vector3?)_activeFugitive.transform.position : null, Time.time);

                // F-197: Always draw 3D 3.6m Rescue Rings & SOS Beacons around downed teammates during Combat!
                for (int i = 0; i < ScrapMatchEngine.MaxPlayers; i++)
                {
                    ScrapPlayerState pst = Engine.GetPlayerState(i);
                    _carDownedBuf[i] = pst.Active && pst.IsDowned;
                    _carReviveProgBuf[i] = ScrapCatalog.ReviveDurationSec > 0.01f
                        ? Mathf.Clamp01(pst.ReviveProgressSec / ScrapCatalog.ReviveDurationSec)
                        : 0f;
                }
                ObjectiveActors.UpdateDownedRescueRings(_carPositionsBuf, _carDownedBuf, _carReviveProgBuf, arenaCenter, Time.time, Engine.Phase == ScrapPhase.Combat);
            }

            if (BossController != null && _activeBoss != null && _activeBoss.IsActive)
                BossController.UpdateShredderVisuals(_activeBoss, Engine.BossState, arenaCenter, Time.time);

            _hudRefreshTimer -= dt;
            if (_hudRefreshTimer <= 0f)
            {
                _hudRefreshTimer = 0.08f;
                PushHudSnapshot();
                if (VoteUI != null && VoteUI.IsOpen && Engine.Phase == ScrapPhase.Vote)
                    RefreshVoteUI();
                if (ShopUI != null && ShopUI.IsOpen && Engine.Phase == ScrapPhase.Shop)
                    RefreshShopUI();
            }
        }

        private int FillEnemyScratchBuffers()
        {
            if (EnemyPool == null) return 0;
            var active = EnemyPool.ActiveUnits;
            int count = Mathf.Min(active.Count, ScrapCatalog.EnemyPoolCapacity);
            for (int i = 0; i < count; i++)
            {
                ScrapEnemyUnit u = active[i];
                bool ok = u != null && u.IsActive;
                _enemyActiveBuf[i] = ok;
                if (ok)
                {
                    _enemyPosBuf[i] = u.transform.position;
                    _enemyHpBuf[i] = u.Hp;
                    _enemyMaxHpBuf[i] = u.MaxHp;
                    _enemyKindBuf[i] = u.Kind;
                }
            }
            return count;
        }

        private void FixedUpdate()
        {
            if (!_started || !_matchBegun || NetworkClientMirror || Engine == null || EnemyPool == null) return;

            float dt = Time.fixedDeltaTime;
            Vector3 arenaCenter = DerbyArenaManager.Instance != null ? DerbyArenaManager.Instance.ArenaCenter : Vector3.zero;

            // F-193 / F-194: Physics rock-to-roll self-righting runs on every FixedUpdate whenever cars are live!
            for (int i = 0; i < ScrapMatchEngine.MaxPlayers; i++)
            {
                if (_bindings[i] != null)
                    _bindings[i].FixedTickOverturnedRoll(dt, arenaCenter);
            }

            // F-222: Guarantee no player car can ever wedge inside or against the central Reactor collider!
            EnforceReactorAntiWedge(arenaCenter);

            if (Engine.Phase != ScrapPhase.Combat) return;

            CollectPlayerPositionBuffers();

            var active = EnemyPool.ActiveUnits;
            int count = FillEnemyScratchBuffers();
            ScrapMutatorModifiers mut = Engine.GetMutatorModifiers();

            // Evaluate Guardian 6m damage-reduction aura (non-stacking, never self-protecting)
            for (int i = 0; i < count; i++)
            {
                if (_enemyActiveBuf[i])
                    active[i].IsGuardianShielded = ScrapEnemyBrain.IsProtectedByGuardian(i, _enemyPosBuf, _enemyKindBuf, _enemyActiveBuf, count);
            }

            if (_escortDamageCooldown > 0f)
                _escortDamageCooldown = Mathf.Max(0f, _escortDamageCooldown - dt);

            bool defenseWave = Engine.CurrentObjective == ScrapObjective.Defense;

            // F-193: Safety proximity pass for Hot Potato Bomb onto nearby enemies so tight bumper touches never miss!
            for (int p = 0; p < ScrapMatchEngine.MaxPlayers; p++)
            {
                if (!_carAliveBuf[p]) continue;
                ScrapEnemyUnit nearby = EnemyPool.FindNearestEnemy(_carPositionsBuf[p], 2.8f);
                if (nearby != null && !nearby.HasHotPotatoBomb && MotorBrawl.Modifiers.HotPotatoBombModifier.TryTakeBombFrom(p))
                {
                    nearby.HasHotPotatoBomb = true;
                    nearby.HotPotatoFuseRemaining = 2.0f;
                    nearby.HotPotatoOwnerSlot = p;
                    if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("CountdownNumbers_SFX", 1.45f);
                }
            }

            for (int i = count - 1; i >= 0; i--)
            {
                ScrapEnemyUnit unit = active[i];
                if (unit == null || !unit.IsActive) continue;

                Rigidbody rb = unit.Rb;
                if (rb == null) continue;
                unit.CachedVelocity = rb.velocity;
                unit.IsThreateningReactor = false;

                // 1. Hit-flash material restore & rolling wheel spin (zero material allocation!)
                if (unit.HitFlashTimer > 0f)
                {
                    unit.HitFlashTimer -= dt;
                    if (unit.HitFlashTimer <= 0f)
                        unit.SetHitFlash(false, EnemyPool.MeshFactory.HitFlashMaterial);
                }
                unit.SpinWheels(Vector3.Dot(rb.velocity, unit.transform.forward), dt);

                // 2. Status timers
                if (unit.OilTimer > 0f) unit.OilTimer = Mathf.Max(0f, unit.OilTimer - dt);
                if (unit.PaintTimer > 0f) unit.PaintTimer = Mathf.Max(0f, unit.PaintTimer - dt);
                if (unit.MechanicHealSuppressTimer > 0f) unit.MechanicHealSuppressTimer = Mathf.Max(0f, unit.MechanicHealSuppressTimer - dt);
                if (unit.MechanicHealFxCooldown > 0f) unit.MechanicHealFxCooldown = Mathf.Max(0f, unit.MechanicHealFxCooldown - dt);

                // 3. Hot Potato Bomb fuse attached to enemy (2.0s -> 120 AoE damage!)
                if (unit.HasHotPotatoBomb)
                {
                    unit.HotPotatoFuseRemaining -= dt;
                    if (unit.HotPotatoFuseRemaining <= 0f)
                    {
                        unit.HasHotPotatoBomb = false;
                        int bombOwner = unit.HotPotatoOwnerSlot;
                        Vector3 blastPos = unit.transform.position;
                        if (FxPool != null) FxPool.PlayKamikazeBlast(blastPos);
                        DerbyArenaManager.TriggerCameraShake(1.1f, 0.30f);
                        PlayBalancedScrapSfx(ScrapSfxChannel.Blast, "ExplodingBarrel_SFX", 1.05f);
                        ApplyAreaItemBlast(bombOwner, blastPos, 6.0f, 120f, 80f, 22f, 10f, 0.55f, causedByChainOrExplosion: true);
                        if (!unit.IsActive) continue;
                    }
                }

                // 4. Allied ESCORT TRUCK (lives in pool, 2 laps at r=20m, cannot hit Reactor, damaged only by enemies!)
                if (unit.Kind == ScrapEnemyKind.EscortTruck)
                {
                    _activeEscortTruck = unit;
                    Vector3 targetPos = ScrapObjectiveTracker.ComputeEscortPosition(Engine.ObjectiveState.EscortProgress01, arenaCenter, out Vector3 fwd);
                    float ySeat = unit.BoxCol != null ? unit.BoxCol.size.y * 0.5f + 0.08f : 1.1f;
                    targetPos.y = arenaCenter.y + ySeat;
                    rb.isKinematic = true;
                    rb.MovePosition(targetPos);
                    if (fwd.sqrMagnitude > 0.01f) rb.MoveRotation(Quaternion.LookRotation(fwd, Vector3.up));
                    Engine.ObjectiveState.SetEscortTruckHp(unit.Hp, unit.MaxHp);
                    continue;
                }

                // 5. Ring-out check (Titan/Boss clamped inside arena; regular enemies ring out cleanly without splitting!)
                if (unit.transform.position.y < DerbyArenaEngine.FallDeathHeightY
                    || (ScrapCatalog.IsBossOrHeavyUnringoutable(unit.Kind)
                        && DerbyArenaEngine.DistanceFromCenterXZ(unit.transform.position, arenaCenter) > DerbyArenaEngine.DefaultArenaRadius - 4.2f))
                {
                    if (ScrapCatalog.IsBossOrHeavyUnringoutable(unit.Kind))
                    {
                        Vector3 safePos = DerbyArenaEngine.ClampInsideRadius(unit.transform.position, arenaCenter, DerbyArenaEngine.DefaultArenaRadius - 4.8f);
                        float seatY = unit.BoxCol != null ? unit.BoxCol.size.y * 0.5f + 0.1f : 1.4f;
                        safePos.y = arenaCenter.y + seatY;
                        rb.position = safePos;
                        rb.velocity = new Vector3(0f, 0f, 0f);
                    }
                    else
                    {
                        int killer = (Time.time - unit.LastAttackerTime <= 4.0f) ? unit.LastAttackerSlot : -1;
                        KillEnemy(unit, killer, awardScrap: true, dropAtEdge: true);
                        continue;
                    }
                }

                // 6. Stun / airborne tumble recovery
                if (unit.StunTimer > 0f)
                {
                    unit.SetTelegraphVisible(false, Vector3.forward);
                    unit.StunTimer -= dt;
                    if (unit.StunTimer <= 0f && unit.transform.position.y <= arenaCenter.y + 1.4f)
                    {
                        unit.SetLaunchedConstraints(false);
                        Vector3 euler = unit.transform.eulerAngles;
                        unit.transform.rotation = Quaternion.Euler(0f, euler.y, 0f);
                    }
                    continue;
                }

                // 7. Oil spin-out suppresses steering cleanly
                if (unit.OilTimer > 0f)
                {
                    unit.SetTelegraphVisible(false, Vector3.forward);
                    rb.angularVelocity = new Vector3(0f, 7.5f, 0f);
                    Vector3 curH = new Vector3(rb.velocity.x, 0f, rb.velocity.z);
                    if (curH.magnitude > unit.Def.Speed * 0.65f)
                        curH = curH.normalized * (unit.Def.Speed * 0.65f);
                    rb.velocity = new Vector3(curH.x, rb.velocity.y, curH.z);
                    continue;
                }

                float spdMult = (unit.PaintTimer > 0f ? 0.68f : 1.0f)
                    * mut.EnemySpeedMult
                    * ScrapCatalog.GetEnemySpeedScale(Engine.Wave, Engine.Difficulty);
                bool forceReactor = unit.ForceTargetReactor || (defenseWave && (unit.PoolIndex & 1) == 0);

                // 8A. INTERCEPTION CONVOY: spirals in from rim over ~70s, deals 400 Reactor damage on arrival!
                if (unit.Kind == ScrapEnemyKind.Convoy)
                {
                    unit.PathProgress01 += (dt * spdMult) / ScrapObjectiveTracker.ConvoySpiralDurationSec;
                    unit.IsThreateningReactor = unit.PathProgress01 >= 0.72f;
                    if (unit.PathProgress01 >= 0.995f)
                    {
                        float rDmg = ScrapCatalog.ComputeScaledEnemyDamage(unit.Def.ReactorDamage, Engine.Wave, Engine.Difficulty);
                        Engine.DamageReactor(rDmg);
                        Engine.ObjectiveState.NotifyConvoyArrived();
                        if (Reactor != null) Reactor.TriggerHitFlash();
                        if (FxPool != null) FxPool.PlayKamikazeBlast(arenaCenter + Vector3.up * 1.4f);
                        DerbyArenaManager.TriggerCameraShake(1.1f, 0.32f);
                        PlayBalancedScrapSfx(ScrapSfxChannel.Blast, "ExplodingBarrel_SFX", 0.95f);
                        KillEnemy(unit, -1, awardScrap: false, dropAtEdge: false);
                        continue;
                    }
                    Vector3 nextSpot = ScrapObjectiveTracker.ComputeConvoySpiralPosition(unit.PathProgress01, unit.PathStartAngleRad, arenaCenter, unit.transform.position.y);
                    Vector3 toSpot = nextSpot - unit.transform.position;
                    toSpot.y = 0f;
                    Vector3 desired = toSpot.sqrMagnitude > 0.01f ? toSpot.normalized * (unit.Def.Speed * spdMult) : Vector3.zero;
                    SteerRigidbody(rb, desired, dt, 22f);
                    continue;
                }

                // 8B. HUNT FUGITIVE: weaves across 3 preset routes pausing 2s between routes!
                if (unit.Kind == ScrapEnemyKind.Fugitive)
                {
                    _activeFugitive = unit;
                    Vector3 nextSpot = ScrapObjectiveTracker.ComputeFugitivePosition(Engine.ObjectiveState.ElapsedSec, arenaCenter, out bool isPaused, out Vector3 fwd, unit.transform.position.y);
                    if (isPaused)
                    {
                        rb.velocity = new Vector3(0f, rb.velocity.y, 0f);
                    }
                    else
                    {
                        Vector3 toSpot = nextSpot - unit.transform.position;
                        toSpot.y = 0f;
                        Vector3 desired = toSpot.sqrMagnitude > 0.05f
                            ? toSpot.normalized * (unit.Def.Speed * spdMult)
                            : fwd * (unit.Def.Speed * spdMult);
                        SteerRigidbody(rb, desired, dt, 42f);
                    }
                    continue;
                }

                // 8C. WAVE 5 TITAN MINI-BOSS: alternates 9m 25dmg Stomp (1.1s warning) & 3-Rookie summon every 7s!
                if (unit.Kind == ScrapEnemyKind.Titan)
                {
                    _activeTitan = unit;
                    if (BossController != null)
                    {
                        ScrapTitanStepOutput titanStep = BossController.TickTitanVisualsAndTimers(unit, arenaCenter, dt);
                        if (titanStep.TriggerStompBlast)
                            ExecuteBossStompBlast(unit.transform.position, ScrapTitanBrain.StompRadius, ScrapTitanBrain.StompDamage, unit.EnemyId);
                        if (titanStep.TriggerSummonRookies)
                            SpawnReinforcementsAround(unit.transform.position, ScrapEnemyKind.Rookie, ScrapTitanBrain.SummonRookieCount);
                    }
                    ScrapEnemySteerOutput titanSteer = ScrapEnemyBrain.ComputeSteering(
                        unit.Def, unit.transform.position, arenaCenter, _carPositionsBuf, _carAliveBuf, true, spdMult, unit.PaintTimer > 0f);
                    if (titanSteer.WantsAttackReactor)
                        TickReactorAttack(unit, rb, arenaCenter, dt);
                    else
                        SteerRigidbody(rb, titanSteer.DesiredVelocity, dt, 16f);
                    continue;
                }

                // 8D. WAVE 10 FINAL BOSS: THE SHREDDER / LA TRITURADORA (3 phases!)
                if (unit.Kind == ScrapEnemyKind.Boss)
                {
                    _activeBoss = unit;
                    StepFinalBossPhysics(unit, rb, arenaCenter, dt, spdMult);
                    continue;
                }

                // 8E. MECHANIC (M2)
                if (unit.Kind == ScrapEnemyKind.Mechanic)
                {
                    ScrapMechanicStepOutput mech = ScrapEnemyBrain.ComputeMechanicStep(
                        i, unit.Def, unit.transform.position, arenaCenter,
                        _enemyPosBuf, _enemyHpBuf, _enemyMaxHpBuf, _enemyKindBuf, _enemyActiveBuf, count,
                        _carPositionsBuf, _carAliveBuf, unit.MechanicHealSuppressTimer, dt, spdMult);

                    if (mech.HealTargetIndex >= 0 && mech.HealTargetIndex < count && active[mech.HealTargetIndex] != null && active[mech.HealTargetIndex].IsActive)
                    {
                        ScrapEnemyUnit target = active[mech.HealTargetIndex];
                        target.Hp = Mathf.Min(target.MaxHp, target.Hp + mech.HealAmount);
                        _enemyHpBuf[mech.HealTargetIndex] = target.Hp;
                        if (unit.MechanicHealFxCooldown <= 0f)
                        {
                            unit.MechanicHealFxCooldown = 0.85f;
                            if (FxPool != null) FxPool.PlayRepairPulse(target.transform.position + Vector3.up * 0.7f);
                        }
                    }

                    SteerRigidbody(rb, mech.DesiredVelocity, dt, 24f);
                    continue;
                }

                // 8F. RAMMER (M2)
                if (unit.Kind == ScrapEnemyKind.Rammer)
                {
                    ScrapRammerStepOutput ram = ScrapEnemyBrain.StepRammer(
                        unit.Def, unit.RammerPhase, unit.RammerTimer, unit.RammerChargeDir,
                        unit.transform.position, arenaCenter, _carPositionsBuf, _carAliveBuf,
                        forceReactor, dt, spdMult, paintedConfused: unit.PaintTimer > 0f);

                    unit.RammerPhase = ram.NextPhase;
                    unit.RammerTimer = ram.NextPhaseTimer;
                    unit.RammerChargeDir = ram.NextChargeDir;
                    unit.SetTelegraphVisible(ram.NextPhase == ScrapRammerPhase.Telegraph, ram.NextChargeDir);

                    Vector3 toReactor = arenaCenter - unit.transform.position;
                    toReactor.y = 0f;
                    if ((ram.NextPhase == ScrapRammerPhase.Telegraph || ram.NextPhase == ScrapRammerPhase.Charge)
                        && toReactor.sqrMagnitude > 0.01f
                        && Vector3.Dot(toReactor.normalized, ram.NextChargeDir) >= 0.45f)
                    {
                        unit.IsThreateningReactor = true;
                    }

                    if (ram.EnteredCharge)
                        PlayBalancedScrapSfx(ScrapSfxChannel.Event, "Boost_SFX", 0.92f);

                    if (ram.WantsAttackReactor)
                    {
                        float dmg = ScrapCatalog.ComputeScaledEnemyDamage(unit.Def.ReactorDamage, Engine.Wave, Engine.Difficulty);
                        Engine.DamageReactor(dmg);
                        if (Reactor != null) Reactor.TriggerHitFlash();
                        if (FxPool != null) FxPool.PlayImpactSparks(arenaCenter + Vector3.up * 1.4f, CartoonUITheme.HotCrimson);
                        DerbyArenaManager.TriggerCameraShake(0.55f, 0.22f);
                        PlayBalancedScrapSfx(ScrapSfxChannel.ReactorHit, "HitCar_SFX", 0.85f);
                    }

                    if (ram.NextPhase == ScrapRammerPhase.Telegraph || ram.NextPhase == ScrapRammerPhase.Stunned)
                    {
                        rb.velocity = new Vector3(0f, rb.velocity.y, 0f);
                        if (ram.NextChargeDir.sqrMagnitude > 0.01f)
                        {
                            Quaternion face = Quaternion.LookRotation(ram.NextChargeDir, Vector3.up);
                            rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, face, dt * 540f));
                        }
                    }
                    else
                    {
                        float accel = ram.NextPhase == ScrapRammerPhase.Charge ? 75f : 26f;
                        SteerRigidbody(rb, ram.DesiredVelocity, dt, accel);
                    }
                    continue;
                }

                // 8G. GUARDIAN (M2)
                if (unit.Kind == ScrapEnemyKind.Guardian)
                {
                    ScrapEnemySteerOutput guardSteer = ScrapEnemyBrain.ComputeGuardianSteering(
                        i, unit.Def, unit.transform.position, arenaCenter,
                        _enemyPosBuf, _enemyKindBuf, _enemyActiveBuf, count, spdMult);

                    if (guardSteer.WantsAttackReactor)
                    {
                        unit.IsThreateningReactor = true;
                        TickReactorAttack(unit, rb, arenaCenter, dt);
                        continue;
                    }
                    SteerRigidbody(rb, guardSteer.DesiredVelocity, dt, 22f);
                    continue;
                }

                // 8H. STANDARD / KAMIKAZE / SPLITTER / TANK / MINI steering (in Escort, enemies bias toward attacking the Escort Truck!)
                if (Engine.CurrentObjective == ScrapObjective.Escort && _activeEscortTruck != null && _activeEscortTruck.IsActive && (unit.PoolIndex & 1) == 0)
                {
                    Vector3 toTruck = _activeEscortTruck.transform.position - unit.transform.position;
                    toTruck.y = 0f;
                    if (toTruck.magnitude <= 3.6f)
                    {
                        rb.velocity = new Vector3(0f, rb.velocity.y, 0f);
                        unit.ReactorAttackCooldown -= dt;
                        if (unit.ReactorAttackCooldown <= 0f)
                        {
                            unit.ReactorAttackCooldown = Mathf.Max(0.6f, unit.Def.AttackInterval);
                            float dmg = ScrapCatalog.ComputeScaledEnemyDamage(Mathf.Max(10f, unit.Def.ContactDamage), Engine.Wave, Engine.Difficulty);
                            _activeEscortTruck.Hp = Mathf.Max(0f, _activeEscortTruck.Hp - dmg);
                            Engine.ObjectiveState.SetEscortTruckHp(_activeEscortTruck.Hp, _activeEscortTruck.MaxHp);
                            if (FxPool != null) FxPool.PlayImpactSparks(_activeEscortTruck.transform.position + Vector3.up * 1.1f, CartoonUITheme.HotCrimson);
                        }
                        continue;
                    }
                    SteerRigidbody(rb, toTruck.normalized * (unit.Def.Speed * spdMult), dt, 24f);
                    continue;
                }

                ScrapEnemySteerOutput steer = ScrapEnemyBrain.ComputeSteering(
                    unit.Def, unit.transform.position, arenaCenter,
                    _carPositionsBuf, _carAliveBuf, forceReactor, spdMult,
                    paintedConfused: unit.PaintTimer > 0f);

                float distReactorNow = DerbyArenaEngine.DistanceFromCenterXZ(unit.transform.position, arenaCenter);
                unit.IsThreateningReactor = steer.WantsAttackReactor || steer.IsKamikazeWarning
                    || (steer.IsChargingReactor && distReactorNow <= ScrapComboTracker.SaveReactorDistance);

                if (steer.IsKamikazeWarning)
                {
                    unit.KamikazeBlinkTimer += dt;
                    bool flashWhite = (((int)(unit.KamikazeBlinkTimer * 12f)) & 1) == 0;
                    unit.SetHitFlash(flashWhite, EnemyPool.MeshFactory.HitFlashMaterial);
                }

                if (steer.WantsKamikazeDetonate)
                {
                    DetonateKamikaze(unit, hitReactorDirectly: true);
                    continue;
                }

                if (steer.WantsAttackReactor)
                {
                    TickReactorAttack(unit, rb, arenaCenter, dt);
                    continue;
                }

                SteerRigidbody(rb, steer.DesiredVelocity, dt, 26f);
            }
        }

        private void StepFinalBossPhysics(ScrapEnemyUnit boss, Rigidbody rb, Vector3 arenaCenter, float dt, float spdMult)
        {
            ScrapBossState bs = Engine.BossState;
            boss.Hp = bs.Hp;
            boss.MaxHp = bs.MaxHp;

            // Choose target: Reactor in Phase 1, nearest alive player in Phase 2/3
            Vector3 targetPos = arenaCenter;
            if (bs.Phase >= 2)
            {
                float bestDist = float.MaxValue;
                for (int p = 0; p < ScrapMatchEngine.MaxPlayers; p++)
                {
                    if (!_carAliveBuf[p]) continue;
                    float d = Vector3.Distance(boss.transform.position, _carPositionsBuf[p]);
                    if (d < bestDist) { bestDist = d; targetPos = _carPositionsBuf[p]; }
                }
            }

            bs.Tick(dt, boss.transform.position, targetPos);

            if (bs.IsInvulnerable)
            {
                bool flash = (((int)(Time.time * 14f)) & 1) == 0;
                boss.SetHitFlash(flash, EnemyPool.MeshFactory.HitFlashMaterial);
                rb.velocity = new Vector3(0f, rb.velocity.y, 0f);
                return;
            }

            if (bs.Action == ScrapBossAction.BumperStunned || bs.Action == ScrapBossAction.StompTelegraph || bs.Action == ScrapBossAction.StompImpact || bs.Action == ScrapBossAction.Idle)
            {
                rb.velocity = new Vector3(0f, rb.velocity.y, 0f);
                return;
            }

            if (bs.Action == ScrapBossAction.VacuumPull)
            {
                rb.velocity = new Vector3(0f, rb.velocity.y, 0f);
                bool frenzy = Engine.RageMeter.IsFrenzyActive;
                // Pull players within 18m toward boss UNLESS they are using Turbo (Section 3.5: "turbo escapes it"!)
                for (int p = 0; p < ScrapMatchEngine.MaxPlayers; p++)
                {
                    if (!_carAliveBuf[p] || _bindings[p] == null || _bindings[p].Rb == null || _bindings[p].Rb.isKinematic) continue;
                    bool escapingWithTurbo = frenzy || _bindings[p].TurboActiveRemaining > 0f;
                    if (escapingWithTurbo) continue;
                    Vector3 toBoss = boss.transform.position - _carPositionsBuf[p];
                    toBoss.y = 0f;
                    float dist = toBoss.magnitude;
                    if (dist > 3.5f && dist <= 18.0f)
                        _bindings[p].Rb.AddForce(toBoss.normalized * (ScrapBossState.Phase2VacuumPullSpeed * dt), ForceMode.VelocityChange);
                }
                return;
            }

            if (bs.Action == ScrapBossAction.MeltdownCharge)
            {
                float chargeSpeed = boss.Def.Speed * ScrapBossState.Phase3SpeedMult * 2.2f * spdMult;
                SteerRigidbody(rb, bs.ChargeDirection * chargeSpeed, dt, 55f);
                if (ScrapBossController.IsNearArenaBumper(boss.transform.position, arenaCenter))
                {
                    bs.NotifyHitArenaBumper();
                    if (FxPool != null) FxPool.PlayImpactSparks(boss.transform.position + Vector3.up * 1.6f, CartoonUITheme.SunGold);
                    DerbyArenaManager.TriggerCameraShake(0.9f, 0.30f);
                    if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("HitCar_SFX", 0.72f);
                }
                return;
            }

            // Phase 1 ChargeReactor
            Vector3 toReactor = arenaCenter - boss.transform.position;
            toReactor.y = 0f;
            if (toReactor.magnitude <= ScrapCatalog.ReactorAttackReach + boss.Def.Radius * 0.55f)
            {
                TickReactorAttack(boss, rb, arenaCenter, dt);
            }
            else
            {
                SteerRigidbody(rb, toReactor.normalized * (boss.Def.Speed * spdMult), dt, 18f);
            }
        }

        /// <summary>
        /// F-222 / F-230: Orientation-aware Reactor anti-wedge guard. Computes exact car footprint clearance
        /// (~4.33m broadside, ~5.31m nose-in, ~5.45m corner-in) so a car's 3.90m nose or front corner can NEVER
        /// wedge inside or tilt onto the 3.15m central Reactor, including downed cars for clean ally revives.
        /// </summary>
        public void EnforceReactorAntiWedge(Vector3 arenaCenter)
        {
            Vector3 center = Reactor != null ? Reactor.Position : arenaCenter;
            bool movedAny = false;

            for (int i = 0; i < _bindings.Length; i++)
            {
                ScrapPlayerBinding b = _bindings[i];
                if (b == null || b.CarTransform == null) continue;
                Transform tr = b.CarTransform;
                if (!tr.gameObject.activeInHierarchy) continue;
                if (tr.position.y < center.y - 0.6f || tr.position.y > center.y + 6.5f) continue;

                Vector3 delta = tr.position - center;
                delta.y = 0f;
                float dist = delta.magnitude;
                Vector3 dir = dist > 0.01f
                    ? (delta / dist)
                    : new Vector3(Mathf.Cos(i * 1.57f + 0.4f), 0f, Mathf.Sin(i * 1.57f + 0.4f));

                float minClearance = ScrapReactor.ComputeOrientedPlayerClearance(dir, tr.forward, tr.right);
                if (dist >= minClearance) continue;

                float targetR = minClearance + 0.14f;
                Vector3 safePos = new Vector3(
                    center.x + dir.x * targetR,
                    Mathf.Max(tr.position.y, center.y + 0.48f),
                    center.z + dir.z * targetR);

                tr.position = safePos;
                bool tilted = Vector3.Dot(tr.up, Vector3.up) < 0.90f;
                Quaternion levelRot = Quaternion.Euler(0f, tr.eulerAngles.y, 0f);
                if (tilted) tr.rotation = levelRot;

                if (b.IsDownedLocked)
                {
                    b.NudgeDownedAnchor(safePos);
                }

                Rigidbody rb = b.Rb;
                if (rb != null && !rb.isKinematic)
                {
                    rb.position = safePos;
                    if (tilted)
                    {
                        rb.rotation = levelRot;
                        rb.angularVelocity *= 0.2f;
                    }
                    Vector3 v = rb.velocity;
                    float radial = v.x * dir.x + v.z * dir.z;
                    if (radial < 4.5f)
                    {
                        float pushOut = 4.5f - radial;
                        rb.velocity = new Vector3(v.x + dir.x * pushOut, Mathf.Max(0f, v.y), v.z + dir.z * pushOut);
                    }
                }
                if (tr.parent != null && tr.parent.childCount > 1)
                {
                    Transform wheels = tr.parent.GetChild(1);
                    wheels.localPosition = tr.localPosition;
                }
                movedAny = true;
            }

            if (movedAny) Physics.SyncTransforms();
        }

        private bool IsPlayerDamageImmune(int slot)
        {
            return slot >= 0 && slot < _bindings.Length && _bindings[slot] != null && _bindings[slot].IsDamageImmune;
        }

        private void ExecuteBossStompBlast(Vector3 origin, float radius, float baseDamage, int sourceEnemyId)
        {
            // F-226 / F-231: Keep Boss stomp punchy (~24-26 HP) without unfair deletions!
            float scaledDmg = Mathf.Min(26f, ScrapCatalog.ComputeScaledEnemyDamage(baseDamage, Engine.Wave, Engine.Difficulty));
            for (int p = 0; p < ScrapMatchEngine.MaxPlayers; p++)
            {
                if (!_carAliveBuf[p] || _bindings[p] == null || IsPlayerDamageImmune(p)) continue;
                Vector3 delta = _carPositionsBuf[p] - origin;
                delta.y = 0f;
                float dist = delta.magnitude;
                if (dist <= radius)
                {
                    ScrapPlayerEffectiveStats stats = Engine.GetPlayerEffectiveStats(p);
                    Engine.DamagePlayer(p, scaledDmg * stats.DamageTakenMult, sourceEnemyId);
                    if (!Engine.RageMeter.IsFrenzyActive && _bindings[p].Rb != null && !_bindings[p].Rb.isKinematic)
                    {
                        Vector3 push = (dist > 0.05f ? delta / dist : Vector3.forward) * (16f * stats.KnockbackTakenMult) + Vector3.up * 5.5f;
                        _bindings[p].Rb.AddForce(push, ForceMode.VelocityChange);
                    }
                }
            }
            if (FxPool != null) FxPool.PlayKamikazeBlast(origin);
            DerbyArenaManager.TriggerCameraShake(1.1f, 0.35f);
            PlayBalancedScrapSfx(ScrapSfxChannel.Blast, "ExplodingBarrel_SFX", 0.85f);
        }

        private void SpawnReinforcementsAround(Vector3 origin, ScrapEnemyKind kind, int desiredCount)
        {
            if (EnemyPool == null) return;
            Vector3 arenaCenter = DerbyArenaManager.Instance != null ? DerbyArenaManager.Instance.ArenaCenter : Vector3.zero;
            int toSpawn = Mathf.Min(desiredCount, EnemyPool.FreeSlotsCount);
            float hp = ScrapCatalog.ComputeScaledEnemyHp(kind, Engine.Wave, Engine.ActivePlayerCount, Engine.Difficulty);
            for (int k = 0; k < toSpawn; k++)
            {
                float ang = (k / (float)Mathf.Max(1, toSpawn)) * Mathf.PI * 2f;
                Vector3 pos = DerbyArenaEngine.ClampInsideRadius(
                    origin + new Vector3(Mathf.Cos(ang) * 4.5f, 0f, Mathf.Sin(ang) * 4.5f),
                    arenaCenter, DerbyArenaEngine.DefaultArenaRadius - 5f);
                pos.y = arenaCenter.y + 1.0f;
                ScrapEnemyUnit spawned = EnemyPool.Spawn(kind, hp, pos, Quaternion.LookRotation((arenaCenter - pos).normalized, Vector3.up), false);
                if (spawned != null)
                {
                    Engine.NotifyDynamicEnemySpawned(kind);
                    if (FxPool != null) FxPool.PlaySpawnGateWarning(pos, 0.7f);
                }
            }
        }

        private void TickReactorAttack(ScrapEnemyUnit unit, Rigidbody rb, Vector3 arenaCenter, float dt)
        {
            rb.velocity = new Vector3(0f, rb.velocity.y, 0f);
            unit.ReactorAttackCooldown -= dt;
            if (unit.ReactorAttackCooldown <= 0f)
            {
                unit.ReactorAttackCooldown = Mathf.Max(0.4f, unit.Def.AttackInterval);
                float dmg = ScrapCatalog.ComputeScaledEnemyDamage(unit.Def.ReactorDamage, Engine.Wave, Engine.Difficulty);
                // F-231: Cap single-hit Boss/Titan Reactor damage so they threaten the Reactor over 45-55s instead of melting it in 8s!
                if (unit.Kind == ScrapEnemyKind.Boss) dmg = Mathf.Min(dmg, 95f);
                else if (unit.Kind == ScrapEnemyKind.Titan) dmg = Mathf.Min(dmg, 75f);
                Engine.DamageReactor(dmg);
                if (Reactor != null) Reactor.TriggerHitFlash();
                if (FxPool != null) FxPool.PlayImpactSparks(arenaCenter + Vector3.up * 1.4f, CartoonUITheme.HotCrimson);
                PlayBalancedScrapSfx(ScrapSfxChannel.ReactorHit, "HitCar_SFX", 0.85f);
            }
        }

        private static void SteerRigidbody(Rigidbody rb, Vector3 desiredVel, float dt, float accelRate)
        {
            Vector3 nextHoriz = Vector3.MoveTowards(new Vector3(rb.velocity.x, 0f, rb.velocity.z), desiredVel, dt * accelRate);
            rb.velocity = new Vector3(nextHoriz.x, rb.velocity.y, nextHoriz.z);

            if (desiredVel.sqrMagnitude > 0.25f)
            {
                Quaternion targetRot = Quaternion.LookRotation(desiredVel.normalized, Vector3.up);
                rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, targetRot, dt * 360f));
            }
        }

        // =========================================================================
        // COLLISIONS, UPGRADED COMBAT, 6 COMBOS, MUTATORS, BOSS DAMAGE & ITEMS
        // =========================================================================

        public void HandlePlayerEnemyCollision(PlayerVehicleScript player, ScrapEnemyUnit enemy)
        {
            if (player == null || enemy == null || !enemy.IsActive || Engine == null || Engine.Phase != ScrapPhase.Combat) return;
            if (ScrapCatalog.IsAlliedActor(enemy.Kind)) return;

            int slot = Mathf.Clamp(player.playerNum, 0, ScrapMatchEngine.MaxPlayers - 1);
            if (Engine.GetPlayerState(slot).IsDowned) return;
            float now = Time.time;
            if (!enemy.CanBeHitByPlayer(slot, now)) return;

            bool passedBomb = false;
            if (!enemy.HasHotPotatoBomb && MotorBrawl.Modifiers.HotPotatoBombModifier.TryTakeBombFrom(slot))
            {
                enemy.HasHotPotatoBomb = true;
                enemy.HotPotatoFuseRemaining = 2.0f;
                enemy.HotPotatoOwnerSlot = slot;
                passedBomb = true;
                if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("CountdownNumbers_SFX", 1.45f);
            }

            Vector3 rawPlayerVel = player.PreCollisionVelocity.sqrMagnitude > (player.vehicleRB != null ? player.vehicleRB.velocity.sqrMagnitude : 0f)
                ? player.PreCollisionVelocity
                : (player.vehicleRB != null ? player.vehicleRB.velocity : Vector3.zero);
            Vector3 enemyVel = enemy.CachedVelocity.sqrMagnitude > (enemy.Rb != null ? enemy.Rb.velocity.sqrMagnitude : 0f)
                ? enemy.CachedVelocity
                : (enemy.Rb != null ? enemy.Rb.velocity : Vector3.zero);

            ScrapPlayerBinding binding = _bindings[slot];
            bool frenzy = Engine.RageMeter.IsFrenzyActive;
            bool turboActive = frenzy || (binding != null && binding.TurboActiveRemaining > 0f);
            bool holdingFwd = (binding != null && binding.IsCpu)
                || (binding != null && binding.Inputs != null && (binding.Inputs.Forward || binding.Inputs.parsecP.forward));
            bool holdingBack = binding != null && binding.Inputs != null && (binding.Inputs.Backward || binding.Inputs.parsecP.backward);

            Vector3 playerVel = ScrapCombatMath.ComputeEffectiveRamVelocity(
                player.transform.position,
                rawPlayerVel,
                enemy.transform.position,
                player.transform.forward,
                holdingFwd,
                holdingBack,
                turboActive);

            ScrapPlayerEffectiveStats stats = Engine.GetPlayerEffectiveStats(slot);
            ScrapMutatorModifiers mut = Engine.GetMutatorModifiers();

            ScrapImpact impact = ScrapCombatMath.ResolvePlayerEnemyCollision(
                player.transform.position,
                playerVel,
                enemy.transform.position,
                enemyVel,
                enemy.Def,
                Engine.Wave,
                Engine.Difficulty,
                player.dash,
                frenzyActive: frenzy,
                destructionMult: stats.RamDamageMult,
                massForceMult: stats.ImpactForceMult * mut.PlayerImpactForceMult,
                playerResistanceMult: stats.DamageTakenMult,
                playerStabilityMult: stats.KnockbackTakenMult,
                enemyKnockbackMutatorMult: mut.EnemyKnockbackTakenMult);

            bool anyImpact = passedBomb || impact.DamageToEnemy > 0f || impact.DamageToPlayer > 0f || impact.EnemyImpulse.sqrMagnitude > 0.1f;
            if (!anyImpact) return;
            enemy.RecordHitByPlayer(slot, now);

            if (impact.CancelPlayerDash)
            {
                BoostModifierScript boost = player.GetComponent<BoostModifierScript>();
                if (boost != null) boost.CancelDashOnImpact(6.0f);
            }

            if (impact.DamageToPlayer > 0f && !IsPlayerDamageImmune(slot))
            {
                Engine.DamagePlayer(slot, impact.DamageToPlayer, enemy.EnemyId);
                if (impact.PlayerImpulse.sqrMagnitude > 0.1f && player.vehicleRB != null && !player.vehicleRB.isKinematic)
                {
                    player.vehicleRB.AddForce(impact.PlayerImpulse, ForceMode.VelocityChange);
                    if (impact.PlayerStun > 0.05f) player.ApplyDerbyKnockbackStun(impact.PlayerStun);
                }
            }
            else if (impact.PlayerImpulse.sqrMagnitude > 0.1f && enemy.Def.MassKg >= 5000f
                && player.vehicleRB != null && !player.vehicleRB.isKinematic)
            {
                // F-226 / F-231: Clean Boss/Titan peel-away bounce + 0.85s post-ram grace so hit-and-run ramming feels heroic!
                player.vehicleRB.AddForce(impact.PlayerImpulse, ForceMode.VelocityChange);
                if (binding != null) binding.GrantHurtGrace(0.85f);
            }

            if (impact.DamageToEnemy > 0f || impact.EnemyImpulse.sqrMagnitude > 0.1f)
            {
                bool isLaunch = impact.EnemyStun >= 0.25f || impact.EnemyImpulse.magnitude >= 10f;
                ApplyHitToEnemyInternal(slot, enemy, impact.DamageToEnemy, impact.EnemyImpulse, impact.EnemyStun, isLaunch, causedByChainOrExplosion: false, allowCombo: true);
                if (impact.DamageToEnemy >= 35f)
                    DerbyArenaManager.TriggerCameraShake(0.45f, 0.16f);
                PlayBalancedScrapSfx(ScrapSfxChannel.Hit, "HitCar_SFX", 1.15f);
            }
        }

        public void HandleEnemyEnemyCollision(ScrapEnemyUnit a, ScrapEnemyUnit b)
        {
            if (a == null || b == null || !a.IsActive || !b.IsActive) return;

            // Enemy colliding with allied Escort Truck damages it (players never damage the Escort Truck!)
            if (ScrapCatalog.IsAlliedActor(a.Kind) || ScrapCatalog.IsAlliedActor(b.Kind))
            {
                if (_escortDamageCooldown > 0f) return;
                ScrapEnemyUnit truck = ScrapCatalog.IsAlliedActor(a.Kind) ? a : b;
                ScrapEnemyUnit attacker = truck == a ? b : a;
                if (ScrapCatalog.IsAlliedActor(attacker.Kind)) return;
                _escortDamageCooldown = 0.65f;
                float dmg = ScrapCatalog.ComputeScaledEnemyDamage(Mathf.Max(8f, attacker.Def.ContactDamage), Engine.Wave, Engine.Difficulty);
                truck.Hp = Mathf.Max(0f, truck.Hp - dmg);
                Engine.ObjectiveState.SetEscortTruckHp(truck.Hp, truck.MaxHp);
                if (FxPool != null) FxPool.PlayImpactSparks(truck.transform.position + Vector3.up * 1.1f, CartoonUITheme.HotCrimson);
                return;
            }

            float speedA = new Vector2(a.CachedVelocity.x, a.CachedVelocity.z).magnitude;
            float speedB = new Vector2(b.CachedVelocity.x, b.CachedVelocity.z).magnitude;

            if (a.StunTimer > 0f && speedA > 10.0f)
            {
                float dmg = ScrapCombatMath.ComputeLaunchedEnemyPinDamage(speedA);
                int credit = a.LastAttackerSlot;
                ApplyHitToEnemyInternal(credit, b, dmg, a.CachedVelocity * 0.45f + Vector3.up * 3f, 0.35f, isLaunch: true, causedByChainOrExplosion: true, allowCombo: false);
                ApplyHitToEnemyInternal(credit, a, dmg * 0.5f, Vector3.zero, 0f, isLaunch: false, causedByChainOrExplosion: true, allowCombo: false);
            }
            else if (b.StunTimer > 0f && speedB > 10.0f)
            {
                float dmg = ScrapCombatMath.ComputeLaunchedEnemyPinDamage(speedB);
                int credit = b.LastAttackerSlot;
                ApplyHitToEnemyInternal(credit, a, dmg, b.CachedVelocity * 0.45f + Vector3.up * 3f, 0.35f, isLaunch: true, causedByChainOrExplosion: true, allowCombo: false);
                ApplyHitToEnemyInternal(credit, b, dmg * 0.5f, Vector3.zero, 0f, isLaunch: false, causedByChainOrExplosion: true, allowCombo: false);
            }
        }

        public void ApplyDirectItemHitToEnemy(int casterSlot, ScrapEnemyUnit unit, float damage, Vector3 impulse, float stunSec)
        {
            float scaledDamage = ScalePlayerItemDamage(casterSlot, unit, damage);
            bool isLaunch = stunSec >= 0.3f || impulse.magnitude >= 10f;
            ApplyHitToEnemyInternal(casterSlot, unit, scaledDamage, impulse, stunSec, isLaunch, causedByChainOrExplosion: false, allowCombo: true);
        }

        private float ScalePlayerItemDamage(int casterSlot, ScrapEnemyUnit unit, float baseDamage)
        {
            if (baseDamage <= 0f || unit == null || Engine == null || casterSlot < 0 || casterSlot >= ScrapMatchEngine.MaxPlayers)
                return baseDamage;

            float dmg = baseDamage * Mathf.Max(1.0f, Engine.GetPlayerEffectiveStats(casterSlot).RamDamageMult);
            // F-226 / F-231: Items cannot ring-out Bosses/Titans, so give them strong Boss-Breaker bonus damage!
            if (unit.Kind == ScrapEnemyKind.Boss)
                dmg *= 3.4f;
            else if (unit.Kind == ScrapEnemyKind.Titan)
                dmg *= 2.4f;
            return dmg;
        }

        private void ApplyHitToEnemyInternal(
            int casterSlot,
            ScrapEnemyUnit unit,
            float damage,
            Vector3 impulse,
            float stunSec,
            bool isLaunch,
            bool causedByChainOrExplosion,
            bool allowCombo)
        {
            if (unit == null || !unit.IsActive || ScrapCatalog.IsAlliedActor(unit.Kind) || Engine == null) return;

            Vector3 arenaCenter = DerbyArenaManager.Instance != null ? DerbyArenaManager.Instance.ArenaCenter : Vector3.zero;
            ScrapMutatorModifiers mut = Engine.GetMutatorModifiers();
            bool triggerPinball = false;
            Vector3 pinballPos = unit.transform.position;
            Vector3 hitFromDir = Vector3.back;

            if (casterSlot >= 0 && casterSlot < ScrapMatchEngine.MaxPlayers)
            {
                unit.LastAttackerSlot = casterSlot;
                unit.LastAttackerTime = Time.time;

                if (_bindings[casterSlot] != null && _bindings[casterSlot].CarTransform != null)
                {
                    Vector3 from = _bindings[casterSlot].CarTransform.position - unit.transform.position;
                    from.y = 0f;
                    if (from.sqrMagnitude > 0.01f) hitFromDir = from.normalized;
                }

                if (allowCombo && (damage > 0f || impulse.sqrMagnitude > 0.25f))
                {
                    Vector3 hitDir = new Vector3(impulse.x, 0f, impulse.z);
                    if (hitDir.sqrMagnitude < 0.01f) hitDir = -hitFromDir;
                    hitDir.y = 0f;
                    if (hitDir.sqrMagnitude < 0.01f) hitDir = Vector3.forward;

                    bool airborneOrStunned = unit.StunTimer > 0f || unit.transform.position.y > arenaCenter.y + 1.15f;
                    ScrapComboHitResult combo = Engine.Combos.RecordPlayerHit(
                        unit.EnemyId, casterSlot, Time.time, hitDir.normalized, airborneOrStunned, isLaunch,
                        Engine.ActivePlayerCount, unit.IsThreateningReactor, unit.transform.position, arenaCenter);

                    // All or Nothing mutator: combos +50% effect, non-combo hits -20% damage!
                    if (combo.PrimaryCombo != ScrapCombo.None)
                    {
                        float boostedComboMult = 1f + (combo.DamageMultiplier - 1f) * mut.ComboEffectMult;
                        damage *= boostedComboMult;
                        if (combo.RageGain > 0f) Engine.AddRage(combo.RageGain * mut.ComboEffectMult);
                        if (ComboFrenzyFX != null) ComboFrenzyFX.ShowCombo(combo.PrimaryCombo, combo.DetailSuffix);
                    }
                    else
                    {
                        damage *= mut.NonComboDamageMult;
                    }

                    if (combo.TriggerSaveBonus)
                        Engine.CollectScrap(Mathf.RoundToInt(ScrapComboTracker.SaveBonusScrap * mut.ComboEffectMult));

                    triggerPinball = combo.TriggerPinballBlast;
                }
            }

            if (damage > 0f)
            {
                if (unit.IsGuardianShielded)
                    damage *= ScrapEnemyBrain.GuardianDamageTakenMult;
                if (unit.Kind == ScrapEnemyKind.Rammer && unit.RammerPhase == ScrapRammerPhase.Stunned)
                    damage *= ScrapEnemyBrain.RammerStunnedDamageMult;
                if (unit.Kind == ScrapEnemyKind.Mechanic)
                    unit.MechanicHealSuppressTimer = ScrapEnemyBrain.MechanicHitSuppressSec;

                float appliedDamage = 0f;
                if (unit.Kind == ScrapEnemyKind.Boss)
                {
                    float dealt = Engine.BossState.ApplyDamage(damage, hitFromDir, unit.transform.forward);
                    appliedDamage = dealt;
                    unit.Hp = Engine.BossState.Hp;
                    if (dealt > 0f)
                    {
                        unit.HitFlashTimer = 0.08f;
                        if (EnemyPool != null)
                            unit.SetHitFlash(true, EnemyPool.MeshFactory.HitFlashMaterial);
                    }
                    if (FxPool != null)
                        FxPool.PlayImpactSparks(unit.transform.position + Vector3.up * 1.4f, dealt < damage * 0.5f ? CartoonUITheme.ArcadeBlue : CartoonUITheme.SunGold);
                }
                else
                {
                    appliedDamage = Mathf.Min(unit.Hp, damage);
                    unit.Hp -= damage;
                    unit.HitFlashTimer = 0.08f;
                    if (EnemyPool != null)
                        unit.SetHitFlash(true, EnemyPool.MeshFactory.HitFlashMaterial);
                    if (FxPool != null)
                        FxPool.PlayImpactSparks(unit.transform.position + Vector3.up * 0.8f, unit.IsGuardianShielded ? CartoonUITheme.ArcadeBlue : CartoonUITheme.SunGold);
                }

                // F-213: Trigger Shop Lifesteal & Vampirism hit healing from real damage dealt!
                if (casterSlot >= 0 && casterSlot < ScrapMatchEngine.MaxPlayers && appliedDamage > 0f)
                    Engine.NotifyPlayerDealtDamage(casterSlot, appliedDamage);
            }

            if (impulse.sqrMagnitude > 0.05f && unit.Rb != null && !unit.Rb.isKinematic && unit.Def.KnockbackTaken > 0.01f && !ScrapCatalog.IsBossOrHeavyUnringoutable(unit.Kind))
            {
                if (stunSec > 0.05f)
                {
                    unit.StunTimer = Mathf.Max(unit.StunTimer, stunSec);
                    unit.SetLaunchedConstraints(true);
                    unit.SetTelegraphVisible(false, Vector3.forward);
                }
                unit.Rb.velocity = new Vector3(impulse.x, Mathf.Max(unit.Rb.velocity.y, impulse.y), impulse.z);
                unit.Rb.angularVelocity += new Vector3(UnityEngine.Random.Range(-6f, 6f), UnityEngine.Random.Range(-10f, 10f), UnityEngine.Random.Range(-6f, 6f));
            }

            if (unit.Hp <= 0f)
            {
                if (casterSlot >= 0 && Engine.Combos.TryAwardSaveOnKill(unit.EnemyId, unit.IsThreateningReactor, unit.transform.position, arenaCenter))
                {
                    int saveBonus = Mathf.RoundToInt(ScrapComboTracker.SaveBonusScrap * mut.ComboEffectMult);
                    Engine.CollectScrap(saveBonus);
                    Engine.AddRage(ScrapComboTracker.SaveRage * mut.ComboEffectMult);
                    if (ComboFrenzyFX != null) ComboFrenzyFX.ShowCombo(ScrapCombo.Save, $"+{saveBonus}");
                }

                float scrapExtraMult = 1.0f;
                ScrapDominoResult domino = Engine.Combos.RecordChainKill(Time.time, causedByChainOrExplosion);
                if (domino.Triggered)
                {
                    // F-213: Scale Domino combo scrap & Rage cleanly by AllOrNothing ComboEffectMult!
                    scrapExtraMult = 1f + (domino.ScrapMultiplier - 1f) * mut.ComboEffectMult;
                    Engine.AddRage(domino.RageGain * mut.ComboEffectMult);
                    if (ComboFrenzyFX != null)
                        ComboFrenzyFX.ShowCombo(ScrapCombo.Domino, $"x{scrapExtraMult:0.##}");
                }

                if (unit.Kind == ScrapEnemyKind.Kamikaze)
                    DetonateKamikaze(unit, hitReactorDirectly: false);
                else
                    KillEnemy(unit, casterSlot, awardScrap: true, dropAtEdge: false, scrapExtraMult: scrapExtraMult);
            }

            if (triggerPinball)
            {
                float pinballDmg = ScrapComboTracker.PinballBlastDamage * mut.ComboEffectMult;
                if (FxPool != null) FxPool.PlayKamikazeBlast(pinballPos);
                DerbyArenaManager.TriggerCameraShake(0.9f, 0.25f);
                PlayBalancedScrapSfx(ScrapSfxChannel.Blast, "ExplodingBarrel_SFX", 1.15f);
                ApplyAreaItemBlast(
                    casterSlot, pinballPos, ScrapComboTracker.PinballBlastRadius,
                    pinballDmg, pinballDmg, 20f, 8f, 0.55f, causedByChainOrExplosion: true);
            }
        }

        public int ApplyAreaItemBlast(
            int casterSlot,
            Vector3 origin,
            float radius,
            float centerDamage,
            float edgeDamage,
            float pushSpeed,
            float upwardSpeed,
            float stunSec,
            bool causedByChainOrExplosion = false)
        {
            if (EnemyPool == null) return 0;
            ScrapMutatorModifiers mut = Engine != null ? Engine.GetMutatorModifiers() : ScrapMutatorModifiers.Default;
            float forceScale = casterSlot >= 0 ? mut.PlayerImpactForceMult : 1.0f;
            float enemyKbScale = mut.EnemyKnockbackTakenMult;
            int hitCount = 0;
            var active = EnemyPool.ActiveUnits;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                ScrapEnemyUnit u = active[i];
                if (u == null || !u.IsActive || ScrapCatalog.IsAlliedActor(u.Kind)) continue;
                Vector3 delta = u.transform.position - origin;
                delta.y = 0f;
                float dist = delta.magnitude;
                if (dist > radius) continue;

                float dmg = ScrapCombatMath.ComputeAreaDamage(dist, radius, centerDamage, edgeDamage);
                if (!causedByChainOrExplosion && casterSlot >= 0)
                    dmg = ScalePlayerItemDamage(casterSlot, u, dmg);
                Vector3 dir = dist > 0.05f ? (delta / dist) : Vector3.forward;
                float kb = ScrapCatalog.IsBossOrHeavyUnringoutable(u.Kind) ? 0f : (u.Def.KnockbackTaken * enemyKbScale * forceScale);
                Vector3 imp = kb > 0.01f
                    ? new Vector3(dir.x * pushSpeed * kb, upwardSpeed * Mathf.Clamp(kb, 0.2f, 1.3f), dir.z * pushSpeed * kb)
                    : Vector3.zero;
                ApplyHitToEnemyInternal(
                    casterSlot, u, dmg, imp, kb > 0.01f ? stunSec : 0f,
                    isLaunch: kb > 0.01f && stunSec > 0.25f,
                    causedByChainOrExplosion: causedByChainOrExplosion,
                    allowCombo: !causedByChainOrExplosion);
                hitCount++;
            }
            return hitCount;
        }

        public int FindEnemiesInSpatulaZone(Transform caster, Vector3 tipPos, float reach, List<ScrapEnemyUnit> results)
        {
            if (EnemyPool == null || caster == null) return 0;
            int count = 0;
            Vector3 origin = caster.position;
            Vector3 fwd = caster.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            fwd.Normalize();

            var active = EnemyPool.ActiveUnits;
            for (int i = 0; i < active.Count; i++)
            {
                ScrapEnemyUnit u = active[i];
                if (u == null || !u.IsActive || ScrapCatalog.IsAlliedActor(u.Kind)) continue;
                Vector3 toEnemy = u.transform.position - origin;
                toEnemy.y = 0f;
                float dTip = Vector3.Distance(new Vector3(u.transform.position.x, 0f, u.transform.position.z), new Vector3(tipPos.x, 0f, tipPos.z));
                bool inZone = dTip <= reach + u.Def.Radius
                    || (toEnemy.magnitude <= reach * 1.15f + u.Def.Radius && Vector3.Dot(toEnemy.normalized, fwd) >= 0.15f);
                if (inZone)
                {
                    count++;
                    if (results != null) results.Add(u);
                }
            }
            return count;
        }

        public int ApplySpatulaToEnemies(int casterSlot, Transform caster, Vector3 tipPos, float reach)
        {
            var hits = new List<ScrapEnemyUnit>(8);
            FindEnemiesInSpatulaZone(caster, tipPos, reach, hits);
            ScrapMutatorModifiers mut = Engine != null ? Engine.GetMutatorModifiers() : ScrapMutatorModifiers.Default;
            for (int i = 0; i < hits.Count; i++)
            {
                ScrapEnemyUnit u = hits[i];
                if (u == null || !u.IsActive) continue;
                Vector3 dir = u.transform.position - caster.position;
                dir.y = 0f;
                if (dir.sqrMagnitude < 0.01f) dir = caster.forward;
                dir.Normalize();
                float kb = ScrapCatalog.IsBossOrHeavyUnringoutable(u.Kind) ? 0f : (u.Def.KnockbackTaken * mut.EnemyKnockbackTakenMult * mut.PlayerImpactForceMult);
                Vector3 imp = kb > 0.01f
                    ? new Vector3(dir.x * 38f * kb, 21f * Mathf.Clamp(kb, 0.25f, 1.25f), dir.z * 38f * kb)
                    : Vector3.zero;
                ApplyDirectItemHitToEnemy(casterSlot, u, 45f, imp, kb > 0.01f ? 0.75f : 0f);
            }
            return hits.Count;
        }

        private void DetonateKamikaze(ScrapEnemyUnit unit, bool hitReactorDirectly)
        {
            Vector3 pos = unit.transform.position;
            int killer = unit.LastAttackerSlot;

            if (hitReactorDirectly)
            {
                float rDmg = ScrapCatalog.ComputeScaledEnemyDamage(unit.Def.ReactorDamage, Engine.Wave, Engine.Difficulty);
                Engine.DamageReactor(rDmg);
                if (Reactor != null) Reactor.TriggerHitFlash();
            }

            float basePDmg = ScrapCatalog.ComputeScaledEnemyDamage(ScrapCatalog.KamikazePlayerDamage, Engine.Wave, Engine.Difficulty);
            for (int i = 0; i < ScrapMatchEngine.MaxPlayers; i++)
            {
                if (_bindings[i] == null || _bindings[i].CarTransform == null || IsPlayerDamageImmune(i)) continue;
                float d = Vector3.Distance(_bindings[i].CarTransform.position, pos);
                if (d <= ScrapCatalog.KamikazeBlastRadius)
                {
                    float dmg = basePDmg * Engine.GetPlayerEffectiveStats(i).DamageTakenMult;
                    Engine.DamagePlayer(i, dmg, unit.EnemyId);
                }
            }

            if (FxPool != null) FxPool.PlayKamikazeBlast(pos);
            DerbyArenaManager.TriggerCameraShake(1.05f, 0.30f);
            PlayBalancedScrapSfx(ScrapSfxChannel.Blast, "ExplodingBarrel_SFX", 1.10f);

            KillEnemy(unit, hitReactorDirectly ? -1 : killer, awardScrap: !hitReactorDirectly, dropAtEdge: false);

            ApplyAreaItemBlast(
                hitReactorDirectly ? -1 : killer, pos, ScrapCatalog.KamikazeBlastRadius,
                ScrapCatalog.KamikazeEnemySplashDamage, 30f, 18f, 7f, 0.45f, causedByChainOrExplosion: true);
        }

        private void KillEnemy(ScrapEnemyUnit unit, int killerSlot, bool awardScrap, bool dropAtEdge, float scrapExtraMult = 1.0f)
        {
            if (unit == null || !unit.IsActive) return;
            Vector3 deathPos = unit.transform.position;
            Quaternion deathRot = unit.transform.rotation;
            Vector3 deathRight = unit.transform.right;
            ScrapEnemyKind kind = unit.Kind;
            int enemyId = unit.EnemyId;
            bool shouldSplit = !dropAtEdge && kind == ScrapEnemyKind.Splitter && !unit.HasSplit;
            if (shouldSplit) unit.HasSplit = true;
            int scrapVal = unit.Def.Scrap;

            if (_activeTitan == unit) _activeTitan = null;
            if (_activeBoss == unit) _activeBoss = null;
            if (_activeFugitive == unit) _activeFugitive = null;
            if (_activeEscortTruck == unit) _activeEscortTruck = null;

            EnemyPool.Despawn(unit);
            Engine.NotifyEnemyKilled(kind, killerSlot, enemyId, awardRage: awardScrap);
            if (NetSync != null && NetSync.IsHostAuthority)
                NetSync.BroadcastHostEvent(ScrapNetEventType.EnemyDied, (byte)kind, (byte)Mathf.Clamp(killerSlot, 0, 255), 0, deathPos);

            if (FxPool != null)
            {
                float scale = (kind == ScrapEnemyKind.Boss || kind == ScrapEnemyKind.Titan) ? 2.2f : (kind == ScrapEnemyKind.Tank ? 1.5f : 1.0f);
                FxPool.PlayEnemyExplosion(deathPos, scale);
            }

            if (awardScrap && scrapVal > 0 && PickupPool != null)
            {
                int finalScrap = Engine.ComputeEffectiveScrapDrop(scrapVal, scrapExtraMult);
                Vector3 dropPos = deathPos;
                if (dropAtEdge)
                {
                    Vector3 center = DerbyArenaManager.Instance != null ? DerbyArenaManager.Instance.ArenaCenter : Vector3.zero;
                    dropPos = DerbyArenaEngine.ClampInsideRadius(deathPos, center, DerbyArenaEngine.DefaultArenaRadius - 5f);
                    dropPos.y = center.y + 1.0f;
                }
                PickupPool.Spawn(dropPos, finalScrap);
            }

            if (shouldSplit && EnemyPool != null)
            {
                Vector3 side = new Vector3(deathRight.x, 0f, deathRight.z);
                if (side.sqrMagnitude < 0.01f) side = Vector3.right;
                side.Normalize();
                float miniHp = ScrapCatalog.ComputeScaledEnemyHp(ScrapEnemyKind.Mini, Engine.Wave, Engine.ActivePlayerCount, Engine.Difficulty);
                int toSpawn = Mathf.Min(2, EnemyPool.FreeSlotsCount);
                for (int s = 0; s < toSpawn; s++)
                {
                    float sign = s == 0 ? -1f : 1f;
                    Vector3 spawnPos = deathPos + side * (sign * 1.4f);
                    ScrapEnemyUnit mini = EnemyPool.Spawn(ScrapEnemyKind.Mini, miniHp, spawnPos, deathRot, Engine.CurrentObjective == ScrapObjective.Defense);
                    if (mini != null)
                    {
                        Engine.NotifyDynamicEnemySpawned(ScrapEnemyKind.Mini);
                        mini.StunTimer = 0.35f;
                        if (mini.Rb != null && !mini.Rb.isKinematic)
                            mini.Rb.velocity = side * (sign * 7.5f) + Vector3.up * 4.2f;
                    }
                }
            }
        }

        // =========================================================================
        // BOSS PHASE TRANSITIONS, VOTE UI & SHOP UI CALLBACKS
        // =========================================================================

        private void HandleBossPhaseChanged(int nextPhase)
        {
            if (EnemyPool == null) return;
            Vector3 bossPos = _activeBoss != null ? _activeBoss.transform.position : Vector3.zero;
            Vector3 arenaCenter = DerbyArenaManager.Instance != null ? DerbyArenaManager.Instance.ArenaCenter : Vector3.zero;

            // Section 3.5: Destroy all current reinforcements on phase change & rain a Scrap Shower!
            var active = EnemyPool.ActiveUnits;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                ScrapEnemyUnit u = active[i];
                if (u == null || !u.IsActive || u.Kind == ScrapEnemyKind.Boss) continue;
                if (FxPool != null) FxPool.PlayEnemyExplosion(u.transform.position, 0.9f);
                EnemyPool.Despawn(u);
                Engine.NotifyEnemyKilled(u.Kind, -1, u.EnemyId, awardRage: false);
            }

            if (PickupPool != null)
            {
                for (int s = 0; s < 8; s++)
                {
                    float ang = (s / 8f) * Mathf.PI * 2f;
                    Vector3 drop = DerbyArenaEngine.ClampInsideRadius(
                        bossPos + new Vector3(Mathf.Cos(ang) * 5.5f, 0f, Mathf.Sin(ang) * 5.5f),
                        arenaCenter, DerbyArenaEngine.DefaultArenaRadius - 5f);
                    drop.y = arenaCenter.y + 1.0f;
                    PickupPool.Spawn(drop, 12);
                }
            }

            if (Hud != null)
            {
                string label = LocalizationManager.Get(Engine.BossState.GetPhaseLocalizationKey(), Engine.BossState.GetPhaseFallbackLabel());
                Hud.ShowBanner(label, CartoonUITheme.HotCrimson, 2.5f);
            }
            DerbyArenaManager.TriggerCameraShake(1.1f, 0.35f);
            if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("ExplodingBarrel_SFX", 0.9f);
            if (NetSync != null && NetSync.IsHostAuthority)
                NetSync.BroadcastHostEvent(ScrapNetEventType.BossPhase, (byte)nextPhase, 0, 0, bossPos);
        }

        private void HandleBossStompDetonated()
        {
            if (_activeBoss != null && _activeBoss.IsActive)
                ExecuteBossStompBlast(_activeBoss.transform.position, ScrapBossState.Phase2StompRadius, ScrapBossState.Phase2StompDamage, _activeBoss.EnemyId);
        }

        private void HandleBossSummonKamikazes()
        {
            if (_activeBoss != null && _activeBoss.IsActive)
                SpawnReinforcementsAround(_activeBoss.transform.position, ScrapEnemyKind.Kamikaze, 3);
        }

        private void HandlePlayerCastVote(int slot, int optionIdx)
        {
            if (NetworkClientMirror)
            {
                if (NetSync != null) NetSync.SendClientCommand(ScrapCommandType.Vote, (byte)optionIdx);
                return;
            }
            ExecuteHostCastVote(slot, optionIdx);
        }

        public void ExecuteHostCastVote(int slot, int optionIdx)
        {
            if (Engine == null || !Engine.CastMutatorVote(slot, optionIdx)) return;
            if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("CountdownNumbers_SFX", 1.25f);
            RefreshVoteUI();
            if (NetSync != null && NetSync.IsHostAuthority) NetSync.BroadcastHostState(reliable: true);
        }

        private void OpenVotePanel()
        {
            if (VoteUI == null || Engine == null) return;
            if (Hud != null) Hud.gameObject.SetActive(false);
            if (ComboFrenzyFX != null) ComboFrenzyFX.SetVisible(false);
            if (BossHud != null) BossHud.SetVisible(false);
            SyncHumanFlagsToEngine();

            for (int i = 0; i < ScrapMatchEngine.MaxPlayers; i++)
            {
                if (_bindings[i] != null) _bindings[i].SetShopLocked(true);
            }

            var options = new ScrapVoteUI.MutatorOptionView[ScrapMutatorState.VoteOptionCount];
            for (int o = 0; o < options.Length; o++)
            {
                int bit = Engine.Mutators.GetVoteOption(o);
                if (bit < 0) continue;
                ScrapMutatorDef def = ScrapMutatorState.GetDef(bit);
                options[o] = new ScrapVoteUI.MutatorOptionView
                {
                    MutatorBit = bit,
                    NameKey = def.NameKey,
                    GainKey = def.GainKey,
                    CostKey = def.CostKey,
                    NameFallback = def.NameFallback,
                    GainFallback = def.GainFallback,
                    CostFallback = def.CostFallback
                };
            }

            BuildPlayerVoteViews();
            VoteUI.Open(Engine.Wave, options, Engine.GetPhaseRemainingSeconds(), _voteViews, _playerInputsBuf);
            if (NetSync != null && NetSync.IsHostAuthority)
                NetSync.BroadcastVoteOpened(Engine.Mutators.GetVoteOption(0), Engine.Mutators.GetVoteOption(1), Engine.Mutators.GetVoteOption(2));
        }

        private void RefreshVoteUI()
        {
            if (VoteUI == null || !VoteUI.IsOpen || Engine == null) return;
            BuildPlayerVoteViews();
            VoteUI.Refresh(Engine.GetPhaseRemainingSeconds(), _voteViews);
        }

        private void CloseVotePanel()
        {
            if (VoteUI != null && VoteUI.IsOpen)
                VoteUI.Close();
        }

        private void BuildPlayerVoteViews()
        {
            for (int i = 0; i < ScrapMatchEngine.MaxPlayers; i++)
            {
                ScrapPlayerState st = Engine.GetPlayerState(i);
                ScrapPlayerBinding b = _bindings[i];
                _voteViews[i] = new ScrapVoteUI.PlayerVoteView
                {
                    Active = st.Active,
                    IsCpu = b == null || b.IsCpu,
                    Label = b != null ? b.DisplayLabel : $"P{i + 1}",
                    AccentColor = b != null ? b.AccentColor : CartoonUITheme.ArcadeBlue,
                    ChosenOption = Engine.Mutators.GetPlayerVote(i)
                };
            }
        }

        private bool HandleShopBuyUpgrade(int slot, ScrapUpgrade upgrade)
        {
            if (NetworkClientMirror)
            {
                if (NetSync != null) NetSync.SendClientCommand(ScrapCommandType.Buy, (byte)upgrade);
                return false;
            }
            return ExecuteHostShopBuy(slot, upgrade);
        }

        public bool ExecuteHostShopBuy(int slot, ScrapUpgrade upgrade)
        {
            if (Engine == null || !Engine.TryBuyUpgrade(slot, upgrade)) return false;
            if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("ModifierBox_SFX", 1.35f);
            RefreshShopUI();
            PushHudSnapshot();
            if (NetSync != null && NetSync.IsHostAuthority) NetSync.BroadcastHostState(reliable: true);
            return true;
        }

        private bool HandleShopRefundUpgrade(int slot, ScrapUpgrade upgrade)
        {
            if (NetworkClientMirror)
            {
                if (NetSync != null) NetSync.SendClientCommand(ScrapCommandType.Refund, (byte)upgrade);
                return false;
            }
            return ExecuteHostShopRefund(slot, upgrade);
        }

        public bool ExecuteHostShopRefund(int slot, ScrapUpgrade upgrade)
        {
            if (Engine == null || !Engine.TryRefundUpgrade(slot, upgrade)) return false;
            if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("HitCar_SFX", 1.15f);
            RefreshShopUI();
            PushHudSnapshot();
            if (NetSync != null && NetSync.IsHostAuthority) NetSync.BroadcastHostState(reliable: true);
            return true;
        }

        private bool HandleShopRefundAll(int slot)
        {
            if (NetworkClientMirror)
            {
                if (NetSync != null) NetSync.SendClientCommand(ScrapCommandType.RefundAll);
                return false;
            }
            return ExecuteHostShopRefundAll(slot);
        }

        public bool ExecuteHostShopRefundAll(int slot)
        {
            if (Engine == null || Engine.TryRefundAllUpgrades(slot) <= 0) return false;
            if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("HitCar_SFX", 1.0f);
            RefreshShopUI();
            PushHudSnapshot();
            if (NetSync != null && NetSync.IsHostAuthority) NetSync.BroadcastHostState(reliable: true);
            return true;
        }

        private bool HandleShopRepairReactor(int slot)
        {
            if (NetworkClientMirror)
            {
                if (NetSync != null) NetSync.SendClientCommand(ScrapCommandType.RepairReactor);
                return false;
            }
            return ExecuteHostShopRepair(slot);
        }

        public bool ExecuteHostShopRepair(int slot)
        {
            if (Engine == null || !Engine.TryRepairReactor(slot)) return false;
            if (Reactor != null) Reactor.TriggerRepairPulse();
            PlayBalancedScrapSfx(ScrapSfxChannel.Event, "ModifierBox_SFX", 1.45f);
            RefreshShopUI();
            PushHudSnapshot();
            if (NetSync != null && NetSync.IsHostAuthority) NetSync.BroadcastHostState(reliable: true);
            return true;
        }

        private bool HandleShopHealCar(int slot)
        {
            if (NetworkClientMirror)
            {
                if (NetSync != null) NetSync.SendClientCommand(ScrapCommandType.HealCar);
                return false;
            }
            return ExecuteHostShopHealCar(slot);
        }

        public bool ExecuteHostShopHealCar(int slot)
        {
            if (Engine == null || !Engine.TryHealPlayer(slot)) return false;
            if (FxPool != null && slot >= 0 && slot < _bindings.Length && _bindings[slot] != null && _bindings[slot].CarTransform != null)
                FxPool.PlayRepairPulse(_bindings[slot].CarTransform.position + Vector3.up * 0.8f);
            PlayBalancedScrapSfx(ScrapSfxChannel.Event, "ModifierBox_SFX", 1.40f);
            RefreshShopUI();
            PushHudSnapshot();
            if (NetSync != null && NetSync.IsHostAuthority) NetSync.BroadcastHostState(reliable: true);
            return true;
        }

        private void HandleShopToggleReady(int slot)
        {
            if (NetworkClientMirror)
            {
                if (NetSync != null) NetSync.SendClientCommand(ScrapCommandType.Ready);
                return;
            }
            ExecuteHostShopToggleReady(slot);
        }

        public void ExecuteHostShopToggleReady(int slot)
        {
            if (Engine == null) return;
            ScrapPlayerState st = Engine.GetPlayerState(slot);
            Engine.SetReady(slot, !st.Ready);
            if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("CountdownNumbers_SFX", 1.2f);
            RefreshShopUI();
            if (NetSync != null && NetSync.IsHostAuthority) NetSync.BroadcastHostState(reliable: true);
        }

        private void OpenShopPanel()
        {
            if (ShopUI == null || Engine == null) return;
            if (Hud != null) Hud.gameObject.SetActive(false);
            if (ComboFrenzyFX != null) ComboFrenzyFX.SetVisible(false);
            if (BossHud != null) BossHud.SetVisible(false);

            for (int i = 0; i < ScrapMatchEngine.MaxPlayers; i++)
            {
                if (!Engine.GetPlayerState(i).Active) continue;
                if (_bindings[i] != null)
                    _bindings[i].SetShopLocked(true);
                if (_bindings[i] == null || _bindings[i].IsCpu)
                    Engine.ApplyAutoAiShopping(i);
            }

            int nextWave = Engine.IsEndlessMode ? (Engine.Wave + 1) : Mathf.Min(Engine.Wave + 1, Engine.TotalWaves);
            ScrapWaveSpec nextSpec = ScrapWaveTable.GetWaveSpec(nextWave, Engine.MatchSeed, Engine.IsCampaignFinale);
            List<ScrapWaveGroup> groups = ScrapWaveTable.GetWavePreviewCounts(
                nextWave, Engine.ActivePlayerCount, Engine.Difficulty, Engine.MatchSeed, Engine.Mutators.ActiveBits, Engine.IsCampaignFinale);
            var previewEntries = new ScrapShopUI.WavePreviewEntry[groups.Count];
            for (int i = 0; i < groups.Count; i++)
                previewEntries[i] = new ScrapShopUI.WavePreviewEntry { Kind = groups[i].Kind, Count = groups[i].Count };

            BuildPlayerShopViews();
            int effectiveRepairHp = Mathf.RoundToInt(ScrapUpgradeLedger.ReactorRepairHp * Engine.GetMutatorModifiers().ReactorRepairMult);
            ShopUI.Open(
                nextWave, Engine.IsEndlessMode ? 0 : Engine.TotalWaves, nextSpec.Objective,
                previewEntries, Engine.GetPhaseRemainingSeconds(),
                Engine.ReactorHp, Engine.ReactorMaxHp, _shopViews, _playerInputsBuf, effectiveRepairHp);
        }

        private void RefreshShopUI()
        {
            if (ShopUI == null || !ShopUI.IsOpen || Engine == null) return;
            BuildPlayerShopViews();
            ShopUI.Refresh(Engine.GetPhaseRemainingSeconds(), Engine.ReactorHp, Engine.ReactorMaxHp, _shopViews);
        }

        private void CloseShopAndVoteAndUnlockCars()
        {
            CloseVotePanel();
            if (ShopUI != null && ShopUI.IsOpen)
                ShopUI.Close();
            if (Hud != null && !Hud.gameObject.activeSelf)
                Hud.gameObject.SetActive(true);
            Vector3 arenaCenter = DerbyArenaManager.Instance != null ? DerbyArenaManager.Instance.ArenaCenter : Vector3.zero;
            for (int i = 0; i < _bindings.Length; i++)
            {
                if (_bindings[i] == null) continue;
                // F-201: Guarantee any revived/living car clears BOTH IsDownedLocked and IsShopLocked when a new wave starts!
                if (Engine != null && !Engine.GetPlayerState(i).IsDowned && _bindings[i].IsDownedLocked)
                    _bindings[i].SetDowned(false, arenaCenter: arenaCenter, grantImmunity: false);
                if (_bindings[i].IsShopLocked)
                    _bindings[i].SetShopLocked(false);
            }
        }

        private void BuildPlayerShopViews()
        {
            for (int i = 0; i < ScrapMatchEngine.MaxPlayers; i++)
            {
                ScrapPlayerState st = Engine.GetPlayerState(i);
                ScrapPlayerBinding b = _bindings[i];
                var slots = _shopViews[i].Upgrades;
                for (int u = 0; u < ScrapUpgradeLedger.UpgradeCount; u++)
                {
                    var upg = (ScrapUpgrade)u;
                    ScrapUpgradeDef def = ScrapUpgradeLedger.GetDef(upg);
                    slots[u] = new ScrapShopUI.UpgradeSlotView
                    {
                        Upgrade = upg,
                        Level = Engine.Upgrades.GetLevel(i, upg),
                        MaxLevel = def.MaxLevel,
                        NextCost = Engine.Upgrades.GetNextLevelCost(i, upg),
                        CanRefund = Engine.Upgrades.CanRefund(i, upg, Engine.Phase),
                        EffectLabel = Engine.Upgrades.FormatEffectLabel(i, upg)
                    };
                }

                _shopViews[i].Active = st.Active;
                _shopViews[i].IsCpu = b == null || b.IsCpu;
                _shopViews[i].Label = b != null ? b.DisplayLabel : $"P{i + 1}";
                _shopViews[i].AccentColor = b != null ? b.AccentColor : CartoonUITheme.ArcadeBlue;
                _shopViews[i].Scrap = st.Scrap;
                _shopViews[i].Hp = st.Hp;
                _shopViews[i].MaxHp = st.MaxHp;
                _shopViews[i].Ready = st.Ready;
            }
        }

        // =========================================================================
        // ENGINE EVENT HANDLERS
        // =========================================================================

        private void HandleEngineComboTriggered(ScrapCombo combo, string suffix)
        {
            if (ComboFrenzyFX != null) ComboFrenzyFX.ShowCombo(combo, suffix);
            if (NetSync != null && NetSync.IsHostAuthority)
                NetSync.BroadcastHostEvent(ScrapNetEventType.Combo, (byte)combo, 0, 0, Vector3.zero);
        }

        private void HandleMutatorChosen(int bitIndex)
        {
            _lastPushedMutatorBits = ushort.MaxValue;
            if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("ModifierBox_SFX", 1.3f);
        }

        private void HandlePlayerHealed(int slot, float healAmount)
        {
            if (slot < 0 || slot >= _bindings.Length || _bindings[slot] == null || _bindings[slot].CarTransform == null) return;
            Vector3 pos = _bindings[slot].CarTransform.position;
            if (Hud != null)
                Hud.ShowPlayerHealFeedback(slot, healAmount, pos);
            if (FxPool != null && healAmount >= 3f)
                FxPool.PlayRepairPulse(pos + Vector3.up * 0.7f);
        }

        private void HandleLastChanceSaved()
        {
            Vector3 arenaCenter = DerbyArenaManager.Instance != null ? DerbyArenaManager.Instance.ArenaCenter : Vector3.zero;
            if (Reactor != null) Reactor.TriggerRepairPulse();
            if (FxPool != null) FxPool.PlayKamikazeBlast(arenaCenter + Vector3.up * 1.4f);
            // F-213: Fire a real protective shockwave around the Reactor so camping enemies get blasted clear!
            ApplyAreaItemBlast(-1, arenaCenter, 14f, 65f, 30f, 26f, 9f, 0.75f, causedByChainOrExplosion: true);
            if (Hud != null)
                Hud.ShowBanner(LocalizationManager.Get("scrap.mutator.last_chance_saved", "LAST CHANCE! REACTOR SAVED!"), CartoonUITheme.SunGold, 2.6f);
            DerbyArenaManager.TriggerCameraShake(0.95f, 0.30f);
            if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("ModifierBox_SFX", 1.45f);
        }

        private void HandleFrenzyStarted()
        {
            if (Hud != null)
                Hud.ShowBanner(LocalizationManager.Get("scrap.frenzy", "FRENZY!"), CartoonUITheme.SunGold, 2.2f);
            DerbyArenaManager.TriggerCameraShake(0.65f, 0.25f);
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.Play_SFX("Boost_SFX", 1.35f);
                AudioManager.Instance.Play_OST("ScrapFrenzy_OST");
                _frenzyOstPlaying = true;
            }
            if (NetSync != null && NetSync.IsHostAuthority)
                NetSync.BroadcastHostEvent(ScrapNetEventType.FrenzyStarted, 0, 0, 0, Vector3.zero);
            PushHudSnapshot();
        }

        private void HandleFrenzyEnded()
        {
            RestoreNormalGameplayOstIfFrenzy();
            PushHudSnapshot();
        }

        private void RestoreNormalGameplayOstIfFrenzy()
        {
            if (!_frenzyOstPlaying) return;
            _frenzyOstPlaying = false;
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_OST("InGameMusic_OST");
        }

        private void HandlePhaseChanged(ScrapPhase phase)
        {
            if (phase != ScrapPhase.Shop && phase != ScrapPhase.Vote)
                CloseShopAndVoteAndUnlockCars();
            else if (phase == ScrapPhase.Shop)
                CloseVotePanel();

            if (BossController != null && (phase == ScrapPhase.Intro || phase == ScrapPhase.WaveCleared || phase == ScrapPhase.WaveLost))
                BossController.ResetForWave();

            if (Hud == null) return;
            switch (phase)
            {
                case ScrapPhase.Intro:
                {
                    _activeEscortTruck = null;
                    _activeTitan = null;
                    _activeBoss = null;
                    _activeFugitive = null;
                    string objLabel = LocalizationManager.Get(ScrapCatalog.GetObjectiveKey(Engine.CurrentObjective), Engine.CurrentObjective.ToString().ToUpperInvariant());
                    string waveFmt = LocalizationManager.Get("scrap.hud.wave", "WAVE {0} / {1}");
                    int displayTotal = Engine.IsEndlessMode ? 0 : Engine.TotalWaves;
                    Hud.ShowBanner($"{ScrapCatalog.FormatWaveLabel(waveFmt, Engine.Wave, displayTotal)}  |  {objLabel}", CartoonUITheme.ArcadeBlue, 2.8f);
                    if (Engine.Wave == 1)
                        Hud.ShowCombatRuleTip(5.5f);
                    if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("CountdownNumbers_SFX", 1.1f);
                    break;
                }
                case ScrapPhase.Combat:
                    if (!NetworkClientMirror && Engine.CurrentObjective == ScrapObjective.Escort && EnemyPool != null)
                    {
                        Vector3 arenaCenter = DerbyArenaManager.Instance != null ? DerbyArenaManager.Instance.ArenaCenter : Vector3.zero;
                        Vector3 pos = ScrapObjectiveTracker.ComputeEscortPosition(0f, arenaCenter, out Vector3 fwd);
                        _activeEscortTruck = EnemyPool.Spawn(
                            ScrapEnemyKind.EscortTruck,
                            ScrapCatalog.GetEnemy(ScrapEnemyKind.EscortTruck).Hp,
                            pos, Quaternion.LookRotation(fwd, Vector3.up), false);
                    }
                    break;

                case ScrapPhase.WaveCleared:
                {
                    ScrapWaveSpec clearedSpec = ScrapWaveTable.GetWaveSpec(Engine.Wave, Engine.MatchSeed, Engine.IsCampaignFinale);
                    int bonusScrap = clearedSpec.CompletionBonusScrap;
                    int freeHealHp = Mathf.RoundToInt(Engine.ReactorMaxHp * ScrapMatchEngine.WaveClearedFreeReactorHealFraction);
                    int displayTotal = Engine.IsEndlessMode ? 0 : Engine.TotalWaves;
                    Hud.ShowWaveClearCelebration(Engine.Wave, displayTotal, bonusScrap, freeHealHp, _anyRevivedOnWaveClear);
                    _anyRevivedOnWaveClear = false;

                    Vector3 center = Reactor != null
                        ? Reactor.Position
                        : (DerbyArenaManager.Instance != null ? DerbyArenaManager.Instance.ArenaCenter : Vector3.zero);
                    if (Reactor != null) Reactor.TriggerRepairPulse();
                    if (FxPool != null)
                    {
                        FxPool.PlayWaveClearedCelebration(center);
                        for (int p = 0; p < _bindings.Length; p++)
                        {
                            if (_bindings[p] != null && _bindings[p].CarTransform != null && _bindings[p].CarTransform.gameObject.activeInHierarchy)
                                FxPool.PlayScrapCollect(_bindings[p].CarTransform.position + Vector3.up * 1.1f);
                        }
                    }
                    DerbyArenaManager.TriggerCameraShake(0.32f, 0.16f);
                    break;
                }

                case ScrapPhase.Vote:
                    OpenVotePanel();
                    break;

                case ScrapPhase.Shop:
                    OpenShopPanel();
                    break;

                case ScrapPhase.WaveLost:
                    ClearCombatActorsForRetry();
                    Hud.ShowBanner(LocalizationManager.Get("scrap.retrying_wave", "RETRYING WAVE..."), CartoonUITheme.HotCrimson, 2.4f);
                    break;

                case ScrapPhase.Victory:
                    ClearCombatActorsForRetry();
                    ShowResultModal(victory: true);
                    break;

                case ScrapPhase.Defeat:
                    ClearCombatActorsForRetry();
                    ShowResultModal(victory: false);
                    break;
            }
            PushHudSnapshot();
            if (NetSync != null && NetSync.IsHostAuthority)
                NetSync.BroadcastHostState(reliable: true);
        }

        private void HandlePlayerDamaged(int slot, float damageAmount)
        {
            TriggerPlayerHurtFeedback(slot, damageAmount, isLocalHuman: slot >= 0 && slot < _bindings.Length && _bindings[slot] != null && !_bindings[slot].IsCpu);
        }

        /// <summary>
        /// F-204: Plays unmistakable synchronized hurt cues (crimson car flash + post-hit grace, overhead "-HP" popup,
        /// crimson sparks, HUD card red flash + punch, human screen-edge vignette & distinct heavy hull-thud SFX).
        /// </summary>
        public void TriggerPlayerHurtFeedback(int slot, float damageAmount, bool isLocalHuman)
        {
            if (slot < 0 || slot >= _bindings.Length || damageAmount <= 0.5f) return;
            ScrapPlayerBinding b = _bindings[slot];
            Vector3 worldPos = (b != null && b.CarTransform != null) ? b.CarTransform.position : Vector3.zero;
            if (b != null && EnemyPool != null)
                b.TriggerHurtFlash(EnemyPool.MeshFactory.PlayerHurtFlashMaterial, 0.22f, 0.40f);
            if (FxPool != null && b != null && b.CarTransform != null)
                FxPool.PlayImpactSparks(worldPos + Vector3.up * 0.9f, CartoonUITheme.HotCrimson);
            if (Hud != null)
                Hud.ShowPlayerDamageFeedback(slot, damageAmount, worldPos, isLocalHuman);
            if (isLocalHuman)
            {
                DerbyArenaManager.TriggerCameraShake(0.38f, 0.14f);
                PlayBalancedScrapSfx(ScrapSfxChannel.PlayerHurt, "JumpFall_SFX", 0.78f);
            }
        }

        private void HandlePlayerDowned(int slot)
        {
            Vector3 arenaCenter = DerbyArenaManager.Instance != null ? DerbyArenaManager.Instance.ArenaCenter : Vector3.zero;
            if (slot >= 0 && slot < _bindings.Length && _bindings[slot] != null)
            {
                _bindings[slot].SetDowned(true, arenaCenter: arenaCenter);
                if (FxPool != null && _bindings[slot].CarTransform != null)
                    FxPool.PlayEnemyExplosion(_bindings[slot].CarTransform.position + Vector3.up * 0.6f, 0.75f);
            }
            if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("HitCar_SFX", 0.72f);

            // F-197: Unmistakable top alert telling teammates to drive into the rescue ring to revive!
            if (Hud != null && Engine != null && !Engine.IsEnded)
            {
                string label = (slot >= 0 && slot < _bindings.Length && _bindings[slot] != null)
                    ? _bindings[slot].DisplayLabel
                    : $"P{slot + 1}";
                string fmt = LocalizationManager.Get("scrap.revive.banner", "{0} DOWN! DRIVE INTO THE RING TO REVIVE!");
                Hud.ShowBanner(string.Format(fmt, label), CartoonUITheme.HotCrimson, 3.0f);
            }
        }

        private void HandlePlayerRevived(int revivedSlot, int helperSlot)
        {
            if (revivedSlot < 0 || revivedSlot >= _bindings.Length || _bindings[revivedSlot] == null) return;
            bool waveClearRevive = helperSlot == ScrapMatchEngine.WaveClearReviveHelperSlot;
            if (waveClearRevive) _anyRevivedOnWaveClear = true;
            bool teleportToSafe = helperSlot < 0;
            Vector3 respawnPos = Vector3.zero;
            Quaternion respawnRot = Quaternion.identity;
            if (teleportToSafe && DerbyArenaManager.Instance != null)
            {
                respawnPos = DerbyArenaManager.Instance.PickSafeDerbyRespawnPosition(_bindings[revivedSlot].CarTransform);
                respawnRot = DerbyArenaEngine.ComputeInwardFacingRotation(respawnPos, DerbyArenaManager.Instance.ArenaCenter);
            }
            Vector3 arenaCenter = DerbyArenaManager.Instance != null ? DerbyArenaManager.Instance.ArenaCenter : Vector3.zero;
            _bindings[revivedSlot].SetDowned(false, teleportToSafe, respawnPos, respawnRot, arenaCenter, grantImmunity: !waveClearRevive);
            if (FxPool != null && _bindings[revivedSlot].CarTransform != null)
                FxPool.PlayRepairPulse(_bindings[revivedSlot].CarTransform.position + Vector3.up * 0.8f);
            PlayBalancedScrapSfx(ScrapSfxChannel.Event, "ModifierBox_SFX", 1.4f);
        }

        private void HandleSpawnRequested(ScrapEnemyKind kind, int gateIndex)
        {
            if (EnemyPool == null) return;
            Vector3 arenaCenter = DerbyArenaManager.Instance != null ? DerbyArenaManager.Instance.ArenaCenter : Vector3.zero;
            Vector3 spawnPos = ScrapCatalog.GetSpawnGatePosition(gateIndex, arenaCenter, 1.0f);
            Quaternion spawnRot = DerbyArenaEngine.ComputeInwardFacingRotation(spawnPos, arenaCenter);
            float scaledHp = ScrapCatalog.ComputeScaledEnemyHp(kind, Engine.Wave, Engine.ActivePlayerCount, Engine.Difficulty);
            bool forceReactor = Engine.CurrentObjective == ScrapObjective.Defense;

            if (FxPool != null) FxPool.PlaySpawnGateWarning(spawnPos, 1.1f);

            ScrapEnemyUnit spawned = EnemyPool.Spawn(kind, scaledHp, spawnPos, spawnRot, forceReactor);
            if (spawned != null)
            {
                if (kind == ScrapEnemyKind.Titan) _activeTitan = spawned;
                else if (kind == ScrapEnemyKind.Boss) _activeBoss = spawned;
                else if (kind == ScrapEnemyKind.Fugitive) _activeFugitive = spawned;
            }
        }

        private void HandleSurvivalTimeUpClearEnemies()
        {
            if (EnemyPool == null) return;
            var active = EnemyPool.ActiveUnits;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                if (active[i] != null && FxPool != null)
                    FxPool.PlayEnemyExplosion(active[i].transform.position, 0.8f);
            }
            EnemyPool.ClearAll();
            _activeEscortTruck = null;
            _activeTitan = null;
            _activeBoss = null;
            _activeFugitive = null;
        }

        private void ClearCombatActorsForRetry()
        {
            RestoreNormalGameplayOstIfFrenzy();
            CloseShopAndVoteAndUnlockCars();
            if (BossController != null) BossController.HideAllOverlays();
            if (ObjectiveActors != null) ObjectiveActors.SetActiveObjective(Engine.CurrentObjective, false);
            if (EnemyPool != null) EnemyPool.ClearAll();
            if (PickupPool != null) PickupPool.ClearAll();
            _activeEscortTruck = null;
            _activeTitan = null;
            _activeBoss = null;
            _activeFugitive = null;
            Vector3 arenaCenter = DerbyArenaManager.Instance != null ? DerbyArenaManager.Instance.ArenaCenter : Vector3.zero;
            for (int i = 0; i < _bindings.Length; i++)
            {
                if (_bindings[i] != null && _bindings[i].IsDownedLocked)
                    _bindings[i].SetDowned(false, arenaCenter: arenaCenter);
            }
        }

        private void ShowResultModal(bool victory)
        {
            if (ResultUI == null || Engine == null) return;
            if (Hud != null) Hud.gameObject.SetActive(false);
            if (ComboFrenzyFX != null) ComboFrenzyFX.SetVisible(false);
            if (BossHud != null) BossHud.SetVisible(false);
            for (int i = 0; i < _bindings.Length; i++)
            {
                if (_bindings[i] != null) _bindings[i].SetShopLocked(true);
            }
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX(victory ? "ModifierBox_SFX" : "PlayerEliminated_SFX");

            // F-211: In Campaign Stage 9 (Scrapyard Siege), hand Victory (and final out-of-retries Defeat)
            // directly to CampaignRuntimeManager so the full Golden Hat celebration / Level Failed modal opens cleanly!
            if (CampaignSession.IsActive && MotorBrawl.Campaign.CampaignRuntimeManager.Instance != null)
            {
                if (victory || !Engine.CanRetryWave)
                {
                    MotorBrawl.Campaign.CampaignRuntimeManager.Instance.HandleScrapCampaignOutcome(
                        victory, Engine.Wave, Engine.TotalKills, Engine.DefeatReasonKey);
                    return;
                }
            }

            float ratio = Engine.ReactorMaxHp > 0.1f ? (Engine.ReactorHp / Engine.ReactorMaxHp) : 0f;
            ResultUI.Show(
                victory,
                victory ? "scrap.victory.subtitle" : Engine.DefeatReasonKey,
                Engine.Wave,
                Engine.IsEndlessMode ? 0 : Engine.TotalWaves,
                Engine.TotalKills,
                Engine.TotalScrapEarned,
                ratio,
                canRetryWave: !victory && Engine.CanRetryWave,
                retriesRemaining: Engine.RetriesRemaining);
        }

        private void OnRetryWaveClicked()
        {
            if (ResultUI != null) ResultUI.Hide();
            if (ComboFrenzyFX != null) ComboFrenzyFX.SetVisible(true);
            if (BossHud != null) BossHud.SetVisible(true);
            ClearCombatActorsForRetry();
            Engine.RetryCurrentWave();
        }

        private void OnPlayAgainClicked()
        {
            if (CampaignSession.IsActive && MotorBrawl.Campaign.CampaignRuntimeManager.Instance != null)
            {
                if (ResultUI != null) ResultUI.Hide();
                MotorBrawl.Campaign.CampaignRuntimeManager.Instance.RetryCurrentLevel();
                return;
            }

            // F-268 (#9): PLAY AGAIN restarts SCRAP immediately (never kicks back to Lobby!);
            // Online Host restarts for everyone via HostStartMatch, Online Client waits for Host.
            var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
            if (onlineNet != null && onlineNet.IsOnlineSessionActive)
            {
                if (onlineNet.IsClientOnly)
                {
                    if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("Hover_SFX");
                    return;
                }
                if (ResultUI != null) ResultUI.Hide();
                Time.timeScale = 1f;
                onlineNet.HostStartMatch();
                return;
            }

            if (ResultUI != null) ResultUI.Hide();
            Time.timeScale = 1f;
            if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("Click_SFX");
            GameObject smObj = GameObject.FindGameObjectWithTag("SceneManager");
            LoadSceneManager lsm = smObj != null ? smObj.GetComponent<LoadSceneManager>() : null;
            if (lsm != null) lsm.ChangeScene("ProceduralMapSceneTest");
            else UnityEngine.SceneManagement.SceneManager.LoadScene("ProceduralMapSceneTest");
        }

        private void OnBackToLobbyClicked()
        {
            if (CampaignSession.IsActive && MotorBrawl.Campaign.CampaignRuntimeManager.Instance != null)
            {
                if (ResultUI != null) ResultUI.Hide();
                MotorBrawl.Campaign.CampaignRuntimeManager.Instance.ReturnToCampaignMap();
                return;
            }

            // F-268 (#9): BACK TO LOBBY goes to Current Building Scene (via ResetGame / HostReturnToLobby),
            // NEVER disconnecting Online rooms or dumping local players back to Main Menu!
            var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
            if (onlineNet != null && onlineNet.IsOnlineSessionActive && onlineNet.IsClientOnly)
            {
                if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("Hover_SFX");
                return;
            }

            if (ResultUI != null) ResultUI.Hide();
            Time.timeScale = 1f;
            if (_finishMenu != null)
                _finishMenu.ResetGame();
            else
                UnityEngine.SceneManagement.SceneManager.LoadScene("Current Building Scene");
        }

        // =========================================================================
        // AI TEAMMATE PLANNER BRIDGE (ALL 8 OBJECTIVES!) & HUD SNAPSHOT
        // =========================================================================

        private void RecomputeAiReviveAssignments()
        {
            for (int d = 0; d < ScrapMatchEngine.MaxPlayers; d++)
                _aiReviveAssignment[d] = -1;

            for (int downed = 0; downed < ScrapMatchEngine.MaxPlayers; downed++)
            {
                ScrapPlayerState st = Engine.GetPlayerState(downed);
                if (!st.Active || !st.IsDowned || _bindings[downed] == null || _bindings[downed].CarTransform == null)
                    continue;
                Vector3 downedPos = _bindings[downed].CarTransform.position;

                int bestBot = -1;
                float bestDist = float.MaxValue;
                for (int b = 0; b < ScrapMatchEngine.MaxPlayers; b++)
                {
                    if (b == downed || _bindings[b] == null || !_bindings[b].IsCpu) continue;
                    ScrapPlayerState bst = Engine.GetPlayerState(b);
                    if (!bst.Active || bst.IsDowned) continue;

                    bool alreadyAssigned = false;
                    for (int prev = 0; prev < downed; prev++)
                    {
                        if (_aiReviveAssignment[prev] == b) { alreadyAssigned = true; break; }
                    }
                    if (alreadyAssigned) continue;

                    float dist = Vector3.Distance(_bindings[b].CarTransform.position, downedPos);
                    if (dist < bestDist)
                    {
                        bestDist = dist;
                        bestBot = b;
                    }
                }
                _aiReviveAssignment[downed] = bestBot;
            }
        }

        public bool ComputeAiTeammateDecision(
            int slotIndex,
            Vector3 carPos,
            Vector3 carVel,
            bool hasItem,
            Vector3? nearestBoxPos,
            out Vector3 worldGoal,
            out Transform nearestEnemyTransform,
            out float nearestEnemyDist,
            out int enemiesWithinShockwave,
            out int enemiesWithinGravity)
        {
            Vector3 arenaCenter = DerbyArenaManager.Instance != null ? DerbyArenaManager.Instance.ArenaCenter : Vector3.zero;
            float arenaRadius = DerbyArenaManager.Instance != null ? DerbyArenaManager.Instance.ArenaRadius : DerbyArenaEngine.DefaultArenaRadius;

            Vector3? assignedDowned = null;
            for (int d = 0; d < ScrapMatchEngine.MaxPlayers; d++)
            {
                if (_aiReviveAssignment[d] == slotIndex && _bindings[d] != null && _bindings[d].CarTransform != null)
                {
                    assignedDowned = _bindings[d].CarTransform.position;
                    break;
                }
            }

            // Collect alive human positions so bots cover flanks & give human drivers clean personal space!
            int humanCount = 0;
            Vector3? nearestHumanPos = null;
            float nearestHumanDistSq = float.MaxValue;
            for (int h = 0; h < ScrapMatchEngine.MaxPlayers; h++)
            {
                if (h == slotIndex || _bindings[h] == null || _bindings[h].IsCpu || _bindings[h].CarTransform == null) continue;
                ScrapPlayerState hst = Engine.GetPlayerState(h);
                if (!hst.Active || hst.IsDowned) continue;
                Vector3 hp = _bindings[h].CarTransform.position;
                _humanPosBuf[humanCount++] = hp;
                float dSq = (hp - carPos).sqrMagnitude;
                if (dSq < nearestHumanDistSq)
                {
                    nearestHumanDistSq = dSq;
                    nearestHumanPos = hp;
                }
            }

            int safeSlot = Mathf.Clamp(slotIndex, 0, ScrapMatchEngine.MaxPlayers - 1);
            ScrapEnemyUnit threat = EnemyPool != null
                ? EnemyPool.FindBestTargetForAiBot(safeSlot, carPos, arenaCenter, _aiClaimedEnemyIds, _humanPosBuf, humanCount, reactorThreatsOnly: true)
                : null;
            ScrapEnemyUnit nearest = EnemyPool != null
                ? EnemyPool.FindBestTargetForAiBot(safeSlot, carPos, arenaCenter, _aiClaimedEnemyIds, _humanPosBuf, humanCount, reactorThreatsOnly: false)
                : null;

            ScrapEnemyUnit primaryEnemy = threat ?? nearest;
            _aiClaimedEnemyIds[safeSlot] = primaryEnemy != null ? primaryEnemy.EnemyId : 0;

            Vector3? objectiveTarget = ComputeAiObjectiveTarget(slotIndex, carPos, arenaCenter);
            Vector3? nearestScrap = PickupPool != null ? PickupPool.FindNearestPickup(carPos, 16f) : null;

            ScrapEnemyUnit closestAny = EnemyPool != null ? EnemyPool.FindNearestEnemy(carPos) : null;
            nearestEnemyTransform = closestAny != null ? closestAny.transform : (primaryEnemy != null ? primaryEnemy.transform : null);
            nearestEnemyDist = nearestEnemyTransform != null ? Vector3.Distance(carPos, nearestEnemyTransform.position) : float.MaxValue;
            enemiesWithinShockwave = EnemyPool != null ? EnemyPool.CountEnemiesWithin(carPos, 11.6f) : 0;
            enemiesWithinGravity = EnemyPool != null ? EnemyPool.CountEnemiesWithin(carPos, 8.75f) : 0;

            // F-194: Let AI teammates trigger Drift Turbo when aligned on an enemy ram (6..18m ahead) so they score real kills!
            ScrapPlayerBinding selfBinding = _bindings[safeSlot];
            if (selfBinding != null && selfBinding.IsCpu && primaryEnemy != null && Engine.Phase == ScrapPhase.Combat)
            {
                Vector3 toTarget = primaryEnemy.transform.position - carPos;
                toTarget.y = 0f;
                float d = toTarget.magnitude;
                if (d >= 5.5f && d <= 18.0f && selfBinding.CarTransform != null)
                {
                    Vector3 fwd = new Vector3(selfBinding.CarTransform.forward.x, 0f, selfBinding.CarTransform.forward.z);
                    if (fwd.sqrMagnitude > 0.01f && Vector3.Dot(fwd.normalized, toTarget / d) >= 0.85f)
                        selfBinding.TryTriggerAiTurbo();
                }
            }

            worldGoal = ScrapAllyPlanner.ComputeGoal(new ScrapAllyGoalInput
            {
                SlotIndex = slotIndex,
                CarPos = carPos,
                CarVel = carVel,
                ArenaCenter = arenaCenter,
                ArenaRadius = arenaRadius,
                HasItem = hasItem,
                AssignedDownedAllyPos = assignedDowned,
                ReactorThreatEnemyPos = threat != null ? (Vector3?)threat.transform.position : null,
                ObjectiveTargetPos = objectiveTarget,
                NearestEnemyPos = nearest != null ? (Vector3?)nearest.transform.position : null,
                NearestEnemyVel = nearest != null ? nearest.CachedVelocity : Vector3.zero,
                NearestScrapPos = nearestScrap,
                NearestBoxPos = nearestBoxPos,
                NearestHumanPos = nearestHumanPos
            });
            return true;
        }

        private Vector3? ComputeAiObjectiveTarget(int slotIndex, Vector3 carPos, Vector3 arenaCenter)
        {
            if (Engine == null || Engine.Phase != ScrapPhase.Combat) return null;
            switch (Engine.CurrentObjective)
            {
                case ScrapObjective.Interception:
                {
                    if (EnemyPool == null) return null;
                    ScrapEnemyUnit bestConvoy = null;
                    float bestProg = -1f;
                    var active = EnemyPool.ActiveUnits;
                    for (int i = 0; i < active.Count; i++)
                    {
                        if (active[i] != null && active[i].IsActive && active[i].Kind == ScrapEnemyKind.Convoy && active[i].PathProgress01 > bestProg)
                        {
                            bestProg = active[i].PathProgress01;
                            bestConvoy = active[i];
                        }
                    }
                    return bestConvoy != null ? (Vector3?)bestConvoy.transform.position : null;
                }
                case ScrapObjective.Escort:
                    if (_activeEscortTruck != null && _activeEscortTruck.IsActive)
                    {
                        ScrapEnemyUnit attacker = EnemyPool != null ? EnemyPool.FindNearestEnemy(_activeEscortTruck.transform.position, 10f) : null;
                        return attacker != null ? attacker.transform.position : _activeEscortTruck.transform.position;
                    }
                    return null;

                case ScrapObjective.Territory:
                {
                    int mask = Engine.ObjectiveState.TerritoryZoneMask;
                    int preferred = slotIndex % ScrapObjectiveTracker.TerritoryZoneCount;
                    for (int k = 0; k < ScrapObjectiveTracker.TerritoryZoneCount; k++)
                    {
                        int z = (preferred + k) % ScrapObjectiveTracker.TerritoryZoneCount;
                        var ctrl = (ScrapZoneControl)((mask >> (z * 2)) & 0x3);
                        if (ctrl != ScrapZoneControl.Players)
                            return ScrapObjectiveTracker.GetTerritoryZoneCenter(z, arenaCenter);
                    }
                    return ScrapObjectiveTracker.GetTerritoryZoneCenter(preferred, arenaCenter);
                }

                case ScrapObjective.Hunt:
                    return (_activeFugitive != null && _activeFugitive.IsActive) ? (Vector3?)_activeFugitive.transform.position : null;

                case ScrapObjective.Boss:
                    return (_activeBoss != null && _activeBoss.IsActive) ? (Vector3?)_activeBoss.transform.position : null;

                default:
                    return null;
            }
        }

        private bool HasAnyCarStartedRace()
        {
            for (int i = 0; i < _bindings.Length; i++)
            {
                if (_bindings[i] != null && _bindings[i].Vehicle != null && _bindings[i].Vehicle.raceStarted)
                    return true;
            }
            return false;
        }

        private void CollectPlayerPositionBuffers()
        {
            for (int i = 0; i < ScrapMatchEngine.MaxPlayers; i++)
            {
                ScrapPlayerBinding b = _bindings[i];
                ScrapPlayerState st = Engine.GetPlayerState(i);
                bool alive = st.Active && !st.IsDowned && b != null && b.CarTransform != null && b.CarTransform.gameObject.activeInHierarchy;
                _carAliveBuf[i] = alive;
                _carPositionsBuf[i] = (b != null && b.CarTransform != null) ? b.CarTransform.position : Vector3.zero;
            }
        }

        private void PushHudSnapshot()
        {
            if (Hud == null || Engine == null) return;
            for (int i = 0; i < ScrapMatchEngine.MaxPlayers; i++)
            {
                ScrapPlayerState st = Engine.GetPlayerState(i);
                ScrapPlayerBinding b = _bindings[i];
                _hudSnapshots[i] = new ScrapHud.PlayerHudSnapshot
                {
                    Active = st.Active,
                    IsCpu = b == null || b.IsCpu,
                    Label = b != null ? b.DisplayLabel : $"P{i + 1}",
                    AccentColor = b != null ? b.AccentColor : CartoonUITheme.ArcadeBlue,
                    Hp = st.Hp,
                    MaxHp = st.MaxHp,
                    Scrap = st.Scrap,
                    IsDowned = st.IsDowned,
                    ReviveProgress01 = ScrapCatalog.ReviveDurationSec > 0.01f
                        ? Mathf.Clamp01(st.ReviveProgressSec / ScrapCatalog.ReviveDurationSec)
                        : 0f,
                    AutoRespawnRemaining = st.AutoRespawnRemaining,
                    TurboCooldown01 = b != null ? b.TurboCooldownRatio01 : 1f,
                    WorldPos = (b != null && b.CarTransform != null) ? b.CarTransform.position : Vector3.zero
                };
            }

            if (Hud.gameObject.activeSelf)
            {
                Hud.Refresh(
                    Engine.Phase, Engine.Wave, Engine.IsEndlessMode ? 0 : Engine.TotalWaves,
                    Engine.CurrentObjective, Engine.ReactorHp, Engine.ReactorMaxHp,
                    Engine.TotalEnemiesRemaining, Engine.GetPhaseRemainingSeconds(),
                    Engine.RetriesRemaining, _hudSnapshots);
            }

            bool showCombatOverlays = !Engine.IsEnded
                && Engine.Phase != ScrapPhase.Shop
                && Engine.Phase != ScrapPhase.Vote
                && (ResultUI == null || !ResultUI.IsOpen);

            if (ComboFrenzyFX != null)
            {
                ComboFrenzyFX.SetVisible(showCombatOverlays);
                ComboFrenzyFX.RefreshRage(Engine.RageMeter.Rage, Engine.RageMeter.IsFrenzyActive, Engine.RageMeter.FrenzyRemainingSec);
            }

            if (BossHud != null)
            {
                BossHud.SetVisible(showCombatOverlays);
                if (showCombatOverlays)
                    PushBossAndObjectiveHud();
            }
        }

        private void PushBossAndObjectiveHud()
        {
            // 1. Boss / Titan lower-center dramatic health bar
            if (_activeBoss != null && _activeBoss.IsActive && !Engine.BossState.IsDead)
            {
                BossHud.SetBossState(
                    true, "scrap.enemy.boss", "THE SHREDDER",
                    Engine.BossState.Hp, Engine.BossState.MaxHp,
                    Engine.BossState.Phase, Engine.BossState.GetPhaseLocalizationKey(), Engine.BossState.GetPhaseFallbackLabel(),
                    Engine.BossState.IsInvulnerable);
            }
            else if (_activeTitan != null && _activeTitan.IsActive)
            {
                BossHud.SetBossState(
                    true, "scrap.enemy.titan", "TITAN",
                    _activeTitan.Hp, _activeTitan.MaxHp,
                    1, "scrap.boss.titan_phase", "MINI-BOSS",
                    false);
            }
            else
            {
                BossHud.SetBossState(false, string.Empty, string.Empty, 0f, 1f, 1, string.Empty, string.Empty, false);
            }

            // 2. Special objective progress widget (Interception, Escort, Territory, Hunt)
            ScrapObjectiveTracker ot = Engine.ObjectiveState;
            switch (Engine.CurrentObjective)
            {
                case ScrapObjective.Interception:
                {
                    string fmt = LocalizationManager.Get("scrap.obj.interception_detail", "CONVOYS: {0} / 3");
                    BossHud.SetObjectiveProgress(
                        true, "scrap.objective.interception", "INTERCEPTION",
                        string.Format(fmt, ot.ConvoysDestroyed),
                        ot.ConvoysDestroyed / (float)ScrapObjectiveTracker.InterceptionTotalConvoys,
                        CartoonUITheme.SunGold);
                    break;
                }
                case ScrapObjective.Escort:
                {
                    string fmt = LocalizationManager.Get("scrap.obj.escort_detail", "TRUCK {0}/{1}  |  LAP {2}/2");
                    int lap = ot.EscortProgress01 >= 0.5f ? 2 : 1;
                    BossHud.SetObjectiveProgress(
                        true, "scrap.objective.escort", "ESCORT",
                        string.Format(fmt, Mathf.CeilToInt(ot.EscortTruckHp), Mathf.CeilToInt(ot.EscortTruckMaxHp), lap),
                        ot.EscortProgress01,
                        CartoonUITheme.ArcadeBlue);
                    break;
                }
                case ScrapObjective.Territory:
                {
                    string fmt = LocalizationManager.Get("scrap.obj.territory_detail", "POINTS: {0} / 100");
                    BossHud.SetObjectiveProgress(
                        true, "scrap.objective.territory", "TERRITORY",
                        string.Format(fmt, Mathf.FloorToInt(ot.TerritoryPoints)),
                        ot.TerritoryPoints / ScrapObjectiveTracker.TerritoryTargetPoints,
                        CartoonUITheme.Emerald,
                        ot.TerritoryZoneMask);
                    break;
                }
                case ScrapObjective.Hunt:
                {
                    int hp = _activeFugitive != null && _activeFugitive.IsActive ? Mathf.CeilToInt(_activeFugitive.Hp) : 0;
                    int maxHp = _activeFugitive != null ? Mathf.CeilToInt(_activeFugitive.MaxHp) : 420;
                    string fmt = LocalizationManager.Get("scrap.obj.hunt_detail", "FUGITIVE: {0} / {1}");
                    BossHud.SetObjectiveProgress(
                        true, "scrap.objective.hunt", "HUNT",
                        string.Format(fmt, hp, maxHp),
                        maxHp > 0 ? hp / (float)maxHp : 0f,
                        CartoonUITheme.SunGold);
                    break;
                }
                default:
                    BossHud.SetObjectiveProgress(false, string.Empty, string.Empty, string.Empty, 0f, Color.white);
                    break;
            }

            // 3. Active mutator chips (updated only when bitmask changes!)
            if (Engine.Mutators.ActiveBits != _lastPushedMutatorBits)
            {
                _lastPushedMutatorBits = Engine.Mutators.ActiveBits;
                var keys = new List<string>(8);
                var fallbacks = new List<string>(8);
                var adverse = new List<bool>(8);
                for (int b = 0; b < ScrapMutatorState.TotalMutatorCount; b++)
                {
                    if (!Engine.Mutators.Has((ScrapMutator)b)) continue;
                    ScrapMutatorDef d = ScrapMutatorState.GetDef(b);
                    keys.Add(d.NameKey);
                    fallbacks.Add(d.NameFallback);
                    adverse.Add(d.IsAdverse);
                }
                BossHud.SetActiveMutators(keys.ToArray(), fallbacks.ToArray(), adverse.ToArray());
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (Engine != null)
            {
                Engine.OnPhaseChanged -= HandlePhaseChanged;
                Engine.OnPlayerDowned -= HandlePlayerDowned;
                Engine.OnPlayerRevived -= HandlePlayerRevived;
                Engine.OnSpawnRequested -= HandleSpawnRequested;
                Engine.OnSurvivalTimeUpClearEnemies -= HandleSurvivalTimeUpClearEnemies;
                Engine.OnComboTriggered -= HandleEngineComboTriggered;
                Engine.OnMutatorChosen -= HandleMutatorChosen;
                Engine.OnReactorLastChanceTriggered -= HandleLastChanceSaved;
                Engine.RageMeter.OnFrenzyStarted -= HandleFrenzyStarted;
                Engine.RageMeter.OnFrenzyEnded -= HandleFrenzyEnded;
                Engine.BossState.OnPhaseChanged -= HandleBossPhaseChanged;
                Engine.BossState.OnStompDetonated -= HandleBossStompDetonated;
                Engine.BossState.OnSummonKamikazes -= HandleBossSummonKamikazes;
            }
            SetAlliedPlayerCollisionsIgnored(false);
            for (int i = 0; i < _bindings.Length; i++)
            {
                if (_bindings[i] != null) _bindings[i].RestoreOnDestroy();
                _bindings[i] = null;
            }
            if (EnemyPool != null) EnemyPool.DisposeOwnedAssets();
            if (VoteUI != null) Destroy(VoteUI.gameObject);
            if (ShopUI != null) Destroy(ShopUI.gameObject);
            if (BossHud != null) Destroy(BossHud.gameObject);
            if (ComboFrenzyFX != null) Destroy(ComboFrenzyFX.gameObject);
            if (Hud != null) Destroy(Hud.gameObject);
            if (ResultUI != null) Destroy(ResultUI.gameObject);
            if (_worldRoot != null) Destroy(_worldRoot);
        }
    }
}
