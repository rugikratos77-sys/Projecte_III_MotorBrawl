using System;
using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.Derby;
using MotorBrawl.Visuals;
using UnityEngine;

namespace MotorBrawl.Scrap
{
    /// <summary>
    /// F-187: Central runtime orchestrator for FERRALLA / SCRAP (2-4 player co-op PvE wave mode).
    /// Owns the deterministic ScrapMatchEngine, central ScrapReactor, pooled enemies/pickups/FX,
    /// player bindings, between-wave Upgrade Shop, Combo/Rage/Frenzy HUD, and Victory/Defeat UI.
    /// Runs the ONLY enemy FixedUpdate loop in SCRAP.
    /// </summary>
    public sealed class ScrapGameManager : MonoBehaviour
    {
        public static ScrapGameManager Instance { get; private set; }
        public static bool IsScrapActive => Instance != null && Instance.enabled && GameModeConfig.IsScrapMode;

        public ScrapMatchEngine Engine { get; private set; }
        public ScrapReactor Reactor { get; private set; }
        public ScrapEnemyPool EnemyPool { get; private set; }
        public ScrapPickupPool PickupPool { get; private set; }
        public ScrapFxPool FxPool { get; private set; }
        public ScrapHud Hud { get; private set; }
        public ScrapShopUI ShopUI { get; private set; }
        public ScrapComboFrenzyFX ComboFrenzyFX { get; private set; }
        public ScrapResultUI ResultUI { get; private set; }
        public bool NetworkClientMirror { get; set; }

        private GameObject _worldRoot;
        private PlayersManager _playersManager;
        private FinishRoundMenu _finishMenu;
        private readonly ScrapPlayerBinding[] _bindings = new ScrapPlayerBinding[ScrapMatchEngine.MaxPlayers];
        private readonly PlayerInputs[] _playerInputsBuf = new PlayerInputs[ScrapMatchEngine.MaxPlayers];
        private readonly Vector3[] _carPositionsBuf = new Vector3[ScrapMatchEngine.MaxPlayers];
        private readonly bool[] _carAliveBuf = new bool[ScrapMatchEngine.MaxPlayers];
        private readonly ScrapHud.PlayerHudSnapshot[] _hudSnapshots = new ScrapHud.PlayerHudSnapshot[ScrapMatchEngine.MaxPlayers];
        private readonly ScrapShopUI.PlayerShopView[] _shopViews = new ScrapShopUI.PlayerShopView[ScrapMatchEngine.MaxPlayers];
        private readonly int[] _aiReviveAssignment = new int[ScrapMatchEngine.MaxPlayers]; // downedSlot -> assigned bot slot

        // Fixed-capacity FixedUpdate scratch buffers (zero heap allocations per physics tick)
        private readonly Vector3[] _enemyPosBuf = new Vector3[ScrapCatalog.EnemyPoolCapacity];
        private readonly float[] _enemyHpBuf = new float[ScrapCatalog.EnemyPoolCapacity];
        private readonly float[] _enemyMaxHpBuf = new float[ScrapCatalog.EnemyPoolCapacity];
        private readonly ScrapEnemyKind[] _enemyKindBuf = new ScrapEnemyKind[ScrapCatalog.EnemyPoolCapacity];
        private readonly bool[] _enemyActiveBuf = new bool[ScrapCatalog.EnemyPoolCapacity];

        private bool _started;
        private bool _matchBegun;
        private float _hudRefreshTimer;
        private float _aiReviveReassignTimer;
        private int _matchSeed;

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

            // Disable last-man-standing RoundManager so co-op mode controls Victory/Defeat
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
            Hud = ScrapHud.Create();
            ComboFrenzyFX = ScrapComboFrenzyFX.Create();
            ShopUI = ScrapShopUI.Create(
                HandleShopBuyUpgrade,
                HandleShopRefundUpgrade,
                HandleShopRefundAll,
                HandleShopRepairReactor,
                HandleShopToggleReady);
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
            Engine.OnPlayerRevived += HandlePlayerRevived;
            Engine.OnSpawnRequested += HandleSpawnRequested;
            Engine.OnSurvivalTimeUpClearEnemies += HandleSurvivalTimeUpClearEnemies;
            Engine.OnComboTriggered += HandleEngineComboTriggered;
            Engine.RageMeter.OnFrenzyStarted += HandleFrenzyStarted;
            Engine.RageMeter.OnFrenzyEnded += HandleFrenzyEnded;

            BindActivePlayers();
            _matchSeed = unchecked(Environment.TickCount ^ 20261228);
            _started = true;
        }

        private void BindActivePlayers()
        {
            bool[] activeSlots = new bool[ScrapMatchEngine.MaxPlayers];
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
                }
            }

            // Ensure PlayersHUD stays clean and cars have infiniteLifes (HP drives downed state instead)
            Engine.Begin(GameModeConfig.CurrentScrapDifficulty, activeSlots, _matchSeed, ScrapWaveTable.CurrentTotalWaves);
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

            if (!NetworkClientMirror)
            {
                CollectPlayerPositionBuffers();

                // Tick player bindings (Upgraded Engine/Accel/Turbo + Frenzy permanent Turbo + Downed/Shop locks)
                bool combatActive = Engine.Phase == ScrapPhase.Combat;
                bool frenzyActive = Engine.RageMeter.IsFrenzyActive;
                for (int i = 0; i < ScrapMatchEngine.MaxPlayers; i++)
                {
                    if (_bindings[i] != null)
                    {
                        ScrapPlayerEffectiveStats stats = Engine.GetPlayerEffectiveStats(i);
                        _bindings[i].Tick(dt, combatActive, stats, frenzyActive);
                    }
                }

                // Tick pooled Scrap pickups (magnetized collection awards shared scrap to every active player!)
                if (PickupPool != null && Engine.Phase != ScrapPhase.Victory && Engine.Phase != ScrapPhase.Defeat)
                {
                    int collected = PickupPool.TickAndCollect(dt, _carPositionsBuf, _carAliveBuf);
                    if (collected > 0)
                    {
                        Engine.CollectScrap(collected);
                        if (AudioManager.Instance != null)
                            AudioManager.Instance.Play_SFX("ModifierBox_SFX", 1.35f);
                    }
                }

                // Reserve 2 pool slots per living Splitter so Minis always fit cleanly inside the 32-unit pool!
                int splitterReserve = EnemyPool != null ? EnemyPool.CountActiveSplitters() * 2 : 0;
                int effectiveAliveCap = Mathf.Max(6, ScrapCatalog.DefaultMaxAliveEnemies - splitterReserve);
                Engine.Tick(dt, _carPositionsBuf, effectiveAliveCap);

                _aiReviveReassignTimer -= dt;
                if (_aiReviveReassignTimer <= 0f)
                {
                    _aiReviveReassignTimer = 0.25f;
                    RecomputeAiReviveAssignments();
                }
            }

            if (Reactor != null && Engine.ReactorMaxHp > 0.1f)
                Reactor.SetHealthRatio(Engine.ReactorHp / Engine.ReactorMaxHp);

            _hudRefreshTimer -= dt;
            if (_hudRefreshTimer <= 0f)
            {
                _hudRefreshTimer = 0.08f;
                PushHudSnapshot();
                if (ShopUI != null && ShopUI.IsOpen && Engine.Phase == ScrapPhase.Shop)
                    RefreshShopUI();
            }
        }

        private void FixedUpdate()
        {
            if (!_started || !_matchBegun || NetworkClientMirror || Engine == null || EnemyPool == null) return;
            if (Engine.Phase != ScrapPhase.Combat) return;

            float dt = Time.fixedDeltaTime;
            Vector3 arenaCenter = DerbyArenaManager.Instance != null ? DerbyArenaManager.Instance.ArenaCenter : Vector3.zero;
            CollectPlayerPositionBuffers();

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

            // Evaluate Guardian 6m damage-reduction aura (non-stacking, never self-protecting)
            for (int i = 0; i < count; i++)
            {
                if (_enemyActiveBuf[i])
                    active[i].IsGuardianShielded = ScrapEnemyBrain.IsProtectedByGuardian(i, _enemyPosBuf, _enemyKindBuf, _enemyActiveBuf, count);
            }

            bool defenseWave = Engine.CurrentObjective == ScrapObjective.Defense;

            for (int i = count - 1; i >= 0; i--)
            {
                ScrapEnemyUnit unit = active[i];
                if (unit == null || !unit.IsActive) continue;

                Rigidbody rb = unit.Rb;
                if (rb == null) continue;
                unit.CachedVelocity = rb.velocity;
                unit.IsThreateningReactor = false;

                // 1. Hit-flash material restore (zero material allocation!)
                if (unit.HitFlashTimer > 0f)
                {
                    unit.HitFlashTimer -= dt;
                    if (unit.HitFlashTimer <= 0f && unit.MeshRendererRef != null)
                        unit.MeshRendererRef.sharedMaterial = EnemyPool.MeshFactory.SharedMaterial;
                }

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
                        if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("ExplodingBarrel_SFX", 1.05f);
                        ApplyAreaItemBlast(bombOwner, blastPos, 6.0f, 120f, 80f, 22f, 10f, 0.55f, causedByChainOrExplosion: true);
                        if (!unit.IsActive) continue;
                    }
                }

                // 4. Ring-out check (enemies knocked off the circular Derby deck die cleanly; Splitters do NOT split on ring-out!)
                if (unit.transform.position.y < DerbyArenaEngine.FallDeathHeightY)
                {
                    if (ScrapCatalog.IsBossOrHeavyUnringoutable(unit.Kind))
                    {
                        Vector3 safePos = DerbyArenaEngine.ClampInsideRadius(unit.transform.position, arenaCenter, DerbyArenaEngine.DefaultArenaRadius - 4f);
                        safePos.y = arenaCenter.y + 1.2f;
                        rb.position = safePos;
                        rb.velocity = Vector3.zero;
                    }
                    else
                    {
                        int killer = (Time.time - unit.LastAttackerTime <= 4.0f) ? unit.LastAttackerSlot : -1;
                        KillEnemy(unit, killer, awardScrap: true, dropAtEdge: true);
                        continue;
                    }
                }

                // 5. Stun / airborne tumble recovery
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

                // 6. Oil spin-out suppresses steering cleanly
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

                float spdMult = unit.PaintTimer > 0f ? 0.68f : 1.0f;
                bool forceReactor = unit.ForceTargetReactor || (defenseWave && (unit.PoolIndex & 1) == 0);

                // 7A. MECHANIC (M2): heals most-damaged ally 12 HP/s within 7m (pauses 2s on hit), keeps 9m from players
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

                // 7B. RAMMER (M2): 0.9s telegraph stripe -> 1.4s 22 m/s straight charge -> 1.5s vulnerable stun (1.5x dmg!)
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

                    if (ram.EnteredCharge && AudioManager.Instance != null)
                        AudioManager.Instance.Play_SFX("Boost_SFX", 0.92f);

                    if (ram.WantsAttackReactor)
                    {
                        float dmg = ScrapCatalog.ComputeScaledEnemyDamage(unit.Def.ReactorDamage, Engine.Wave, Engine.Difficulty);
                        Engine.DamageReactor(dmg);
                        if (Reactor != null) Reactor.TriggerHitFlash();
                        if (FxPool != null) FxPool.PlayImpactSparks(arenaCenter + Vector3.up * 1.4f, CartoonUITheme.HotCrimson);
                        DerbyArenaManager.TriggerCameraShake(0.55f, 0.22f);
                        if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("HitCar_SFX", 0.85f);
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

                // 7C. GUARDIAN (M2): escorts combat allies with 6m 50% DR aura ring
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

                // 7D. STANDARD / KAMIKAZE / SPLITTER / TANK / MINI steering
                ScrapEnemySteerOutput steer = ScrapEnemyBrain.ComputeSteering(
                    unit.Def,
                    unit.transform.position,
                    arenaCenter,
                    _carPositionsBuf,
                    _carAliveBuf,
                    forceReactor,
                    spdMult,
                    paintedConfused: unit.PaintTimer > 0f);

                float distReactorNow = DerbyArenaEngine.DistanceFromCenterXZ(unit.transform.position, arenaCenter);
                unit.IsThreateningReactor = steer.WantsAttackReactor || steer.IsKamikazeWarning
                    || (steer.IsChargingReactor && distReactorNow <= ScrapComboTracker.SaveReactorDistance);

                if (steer.IsKamikazeWarning)
                {
                    unit.KamikazeBlinkTimer += dt;
                    bool flashWhite = (((int)(unit.KamikazeBlinkTimer * 12f)) & 1) == 0;
                    if (unit.MeshRendererRef != null)
                        unit.MeshRendererRef.sharedMaterial = flashWhite
                            ? EnemyPool.MeshFactory.HitFlashMaterial
                            : EnemyPool.MeshFactory.SharedMaterial;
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

        private void TickReactorAttack(ScrapEnemyUnit unit, Rigidbody rb, Vector3 arenaCenter, float dt)
        {
            rb.velocity = new Vector3(0f, rb.velocity.y, 0f);
            unit.ReactorAttackCooldown -= dt;
            if (unit.ReactorAttackCooldown <= 0f)
            {
                unit.ReactorAttackCooldown = Mathf.Max(0.4f, unit.Def.AttackInterval);
                float dmg = ScrapCatalog.ComputeScaledEnemyDamage(unit.Def.ReactorDamage, Engine.Wave, Engine.Difficulty);
                Engine.DamageReactor(dmg);
                if (Reactor != null) Reactor.TriggerHitFlash();
                if (FxPool != null) FxPool.PlayImpactSparks(arenaCenter + Vector3.up * 1.4f, CartoonUITheme.HotCrimson);
                if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("HitCar_SFX", 0.85f);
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
        // COLLISIONS, UPGRADED COMBAT, 6 COMBOS, KAMIKAZE & ITEM BRIDGE EXECUTION
        // =========================================================================

        public void HandlePlayerEnemyCollision(PlayerVehicleScript player, ScrapEnemyUnit enemy)
        {
            if (player == null || enemy == null || !enemy.IsActive || Engine == null || Engine.Phase != ScrapPhase.Combat) return;
            if (ScrapCatalog.IsAlliedActor(enemy.Kind)) return;

            int slot = Mathf.Clamp(player.playerNum, 0, ScrapMatchEngine.MaxPlayers - 1);
            if (Engine.GetPlayerState(slot).IsDowned) return;
            float now = Time.time;
            if (!enemy.CanBeHitByPlayer(slot, now)) return;
            enemy.RecordHitByPlayer(slot, now);

            // Check if player is carrying a Hot Potato Bomb item -> hand it straight onto the enemy (2s blast!)
            if (MotorBrawl.Modifiers.HotPotatoBombModifier.TryTakeBombFrom(slot))
            {
                enemy.HasHotPotatoBomb = true;
                enemy.HotPotatoFuseRemaining = 2.0f;
                enemy.HotPotatoOwnerSlot = slot;
                if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("CountdownNumbers_SFX", 1.45f);
            }

            Vector3 playerVel = player.PreCollisionVelocity.sqrMagnitude > (player.vehicleRB != null ? player.vehicleRB.velocity.sqrMagnitude : 0f)
                ? player.PreCollisionVelocity
                : (player.vehicleRB != null ? player.vehicleRB.velocity : Vector3.zero);
            Vector3 enemyVel = enemy.CachedVelocity.sqrMagnitude > (enemy.Rb != null ? enemy.Rb.velocity.sqrMagnitude : 0f)
                ? enemy.CachedVelocity
                : (enemy.Rb != null ? enemy.Rb.velocity : Vector3.zero);

            ScrapPlayerEffectiveStats stats = Engine.GetPlayerEffectiveStats(slot);
            bool frenzy = Engine.RageMeter.IsFrenzyActive;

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
                massForceMult: stats.ImpactForceMult,
                playerResistanceMult: stats.DamageTakenMult,
                playerStabilityMult: stats.KnockbackTakenMult);

            if (impact.CancelPlayerDash)
            {
                BoostModifierScript boost = player.GetComponent<BoostModifierScript>();
                if (boost != null) boost.CancelDashOnImpact(6.0f);
            }

            if (impact.DamageToPlayer > 0f)
            {
                Engine.DamagePlayer(slot, impact.DamageToPlayer, enemy.EnemyId);
                if (impact.PlayerImpulse.sqrMagnitude > 0.1f && player.vehicleRB != null && !player.vehicleRB.isKinematic)
                {
                    player.vehicleRB.AddForce(impact.PlayerImpulse, ForceMode.VelocityChange);
                    if (impact.PlayerStun > 0.05f) player.ApplyDerbyKnockbackStun(impact.PlayerStun);
                }
            }

            if (impact.DamageToEnemy > 0f || impact.EnemyImpulse.sqrMagnitude > 0.1f)
            {
                bool isLaunch = impact.EnemyStun >= 0.25f || impact.EnemyImpulse.magnitude >= 10f;
                ApplyHitToEnemyInternal(slot, enemy, impact.DamageToEnemy, impact.EnemyImpulse, impact.EnemyStun, isLaunch, causedByChainOrExplosion: false, allowCombo: true);
                if (impact.DamageToEnemy >= 35f)
                    DerbyArenaManager.TriggerCameraShake(0.45f, 0.16f);
                if (AudioManager.Instance != null)
                    AudioManager.Instance.Play_SFX("HitCar_SFX", 1.15f);
            }
        }

        public void HandleEnemyEnemyCollision(ScrapEnemyUnit a, ScrapEnemyUnit b)
        {
            if (a == null || b == null || !a.IsActive || !b.IsActive) return;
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
            bool isLaunch = stunSec >= 0.3f || impulse.magnitude >= 10f;
            ApplyHitToEnemyInternal(casterSlot, unit, damage, impulse, stunSec, isLaunch, causedByChainOrExplosion: false, allowCombo: true);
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
            bool triggerPinball = false;
            Vector3 pinballPos = unit.transform.position;

            if (casterSlot >= 0 && casterSlot < ScrapMatchEngine.MaxPlayers)
            {
                unit.LastAttackerSlot = casterSlot;
                unit.LastAttackerTime = Time.time;
                Engine.NotifyPlayerDealtDamage(casterSlot);

                if (allowCombo && (damage > 0f || impulse.sqrMagnitude > 0.25f))
                {
                    Vector3 hitDir = new Vector3(impulse.x, 0f, impulse.z);
                    if (hitDir.sqrMagnitude < 0.01f && _bindings[casterSlot] != null && _bindings[casterSlot].CarTransform != null)
                        hitDir = unit.transform.position - _bindings[casterSlot].CarTransform.position;
                    hitDir.y = 0f;
                    if (hitDir.sqrMagnitude < 0.01f) hitDir = Vector3.forward;

                    bool airborneOrStunned = unit.StunTimer > 0f || unit.transform.position.y > arenaCenter.y + 1.15f;
                    ScrapComboHitResult combo = Engine.Combos.RecordPlayerHit(
                        unit.EnemyId,
                        casterSlot,
                        Time.time,
                        hitDir.normalized,
                        airborneOrStunned,
                        isLaunch,
                        Engine.ActivePlayerCount,
                        unit.IsThreateningReactor,
                        unit.transform.position,
                        arenaCenter);

                    damage *= combo.DamageMultiplier;
                    if (combo.RageGain > 0f) Engine.AddRage(combo.RageGain);
                    if (combo.TriggerSaveBonus) Engine.CollectScrap(ScrapComboTracker.SaveBonusScrap);
                    if (combo.PrimaryCombo != ScrapCombo.None && ComboFrenzyFX != null)
                        ComboFrenzyFX.ShowCombo(combo.PrimaryCombo, combo.DetailSuffix);

                    triggerPinball = combo.TriggerPinballBlast;
                }
            }

            // M2 special enemy modifiers: Guardian 50% DR aura, Rammer stunned 1.5x vulnerability, Mechanic 2s heal pause
            if (damage > 0f)
            {
                if (unit.IsGuardianShielded)
                    damage *= ScrapEnemyBrain.GuardianDamageTakenMult;
                if (unit.Kind == ScrapEnemyKind.Rammer && unit.RammerPhase == ScrapRammerPhase.Stunned)
                    damage *= ScrapEnemyBrain.RammerStunnedDamageMult;
                if (unit.Kind == ScrapEnemyKind.Mechanic)
                    unit.MechanicHealSuppressTimer = ScrapEnemyBrain.MechanicHitSuppressSec;

                unit.Hp -= damage;
                unit.HitFlashTimer = 0.08f;
                if (unit.MeshRendererRef != null && EnemyPool != null)
                    unit.MeshRendererRef.sharedMaterial = EnemyPool.MeshFactory.HitFlashMaterial;
                if (FxPool != null)
                    FxPool.PlayImpactSparks(unit.transform.position + Vector3.up * 0.8f, unit.IsGuardianShielded ? CartoonUITheme.ArcadeBlue : CartoonUITheme.SunGold);
            }

            if (impulse.sqrMagnitude > 0.05f && unit.Rb != null && !unit.Rb.isKinematic && unit.Def.KnockbackTaken > 0.01f)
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
                    Engine.CollectScrap(ScrapComboTracker.SaveBonusScrap);
                    Engine.AddRage(ScrapComboTracker.SaveRage);
                    if (ComboFrenzyFX != null) ComboFrenzyFX.ShowCombo(ScrapCombo.Save, $"+{ScrapComboTracker.SaveBonusScrap}");
                }

                float scrapExtraMult = 1.0f;
                ScrapDominoResult domino = Engine.Combos.RecordChainKill(Time.time, causedByChainOrExplosion);
                if (domino.Triggered)
                {
                    scrapExtraMult = domino.ScrapMultiplier;
                    Engine.AddRage(domino.RageGain);
                    if (ComboFrenzyFX != null)
                        ComboFrenzyFX.ShowCombo(ScrapCombo.Domino, $"x{domino.ScrapMultiplier:0.##}");
                }

                if (unit.Kind == ScrapEnemyKind.Kamikaze)
                    DetonateKamikaze(unit, hitReactorDirectly: false);
                else
                    KillEnemy(unit, casterSlot, awardScrap: true, dropAtEdge: false, scrapExtraMult: scrapExtraMult);
            }

            if (triggerPinball)
            {
                if (FxPool != null) FxPool.PlayKamikazeBlast(pinballPos);
                DerbyArenaManager.TriggerCameraShake(0.9f, 0.25f);
                if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("ExplodingBarrel_SFX", 1.2f);
                ApplyAreaItemBlast(
                    casterSlot,
                    pinballPos,
                    ScrapComboTracker.PinballBlastRadius,
                    ScrapComboTracker.PinballBlastDamage,
                    ScrapComboTracker.PinballBlastDamage,
                    20f,
                    8f,
                    0.55f,
                    causedByChainOrExplosion: true);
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
                Vector3 dir = dist > 0.05f ? (delta / dist) : Vector3.forward;
                float kb = u.Def.KnockbackTaken;
                Vector3 imp = kb > 0.01f
                    ? new Vector3(dir.x * pushSpeed * kb, upwardSpeed * Mathf.Clamp(kb, 0.2f, 1.2f), dir.z * pushSpeed * kb)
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
            for (int i = 0; i < hits.Count; i++)
            {
                ScrapEnemyUnit u = hits[i];
                if (u == null || !u.IsActive) continue;
                Vector3 dir = u.transform.position - caster.position;
                dir.y = 0f;
                if (dir.sqrMagnitude < 0.01f) dir = caster.forward;
                dir.Normalize();
                float kb = u.Def.KnockbackTaken;
                Vector3 imp = kb > 0.01f
                    ? new Vector3(dir.x * 38f * kb, 21f * Mathf.Clamp(kb, 0.25f, 1.1f), dir.z * 38f * kb)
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

            // Splash damage to nearby players (respecting player Resistance upgrade!)
            float basePDmg = ScrapCatalog.ComputeScaledEnemyDamage(ScrapCatalog.KamikazePlayerDamage, Engine.Wave, Engine.Difficulty);
            for (int i = 0; i < ScrapMatchEngine.MaxPlayers; i++)
            {
                if (_bindings[i] == null || _bindings[i].CarTransform == null) continue;
                float d = Vector3.Distance(_bindings[i].CarTransform.position, pos);
                if (d <= ScrapCatalog.KamikazeBlastRadius)
                {
                    float dmg = basePDmg * Engine.GetPlayerEffectiveStats(i).DamageTakenMult;
                    Engine.DamagePlayer(i, dmg, unit.EnemyId);
                }
            }

            if (FxPool != null) FxPool.PlayKamikazeBlast(pos);
            DerbyArenaManager.TriggerCameraShake(1.05f, 0.30f);
            if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("ExplodingBarrel_SFX", 1.15f);

            KillEnemy(unit, hitReactorDirectly ? -1 : killer, awardScrap: !hitReactorDirectly, dropAtEdge: false);

            // Splash damage to other nearby enemies (chains into Domino!)
            ApplyAreaItemBlast(
                hitReactorDirectly ? -1 : killer,
                pos,
                ScrapCatalog.KamikazeBlastRadius,
                ScrapCatalog.KamikazeEnemySplashDamage,
                30f, 18f, 7f, 0.45f,
                causedByChainOrExplosion: true);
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

            EnemyPool.Despawn(unit);
            Engine.NotifyEnemyKilled(kind, killerSlot, enemyId, awardRage: awardScrap);

            if (FxPool != null)
                FxPool.PlayEnemyExplosion(deathPos, kind == ScrapEnemyKind.Tank ? 1.5f : 1.0f);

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

            // M2 Splitter: spawns 2 sideways Minis on combat death (never on cliff ring-out, respecting pool cap!)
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
        // SHOP UI CALLBACKS & SYNC
        // =========================================================================

        private bool HandleShopBuyUpgrade(int slot, ScrapUpgrade upgrade)
        {
            if (Engine == null || !Engine.TryBuyUpgrade(slot, upgrade)) return false;
            if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("ModifierBox_SFX", 1.35f);
            RefreshShopUI();
            PushHudSnapshot();
            return true;
        }

        private bool HandleShopRefundUpgrade(int slot, ScrapUpgrade upgrade)
        {
            if (Engine == null || !Engine.TryRefundUpgrade(slot, upgrade)) return false;
            if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("HitCar_SFX", 1.15f);
            RefreshShopUI();
            PushHudSnapshot();
            return true;
        }

        private bool HandleShopRefundAll(int slot)
        {
            if (Engine == null || Engine.TryRefundAllUpgrades(slot) <= 0) return false;
            if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("HitCar_SFX", 1.0f);
            RefreshShopUI();
            PushHudSnapshot();
            return true;
        }

        private bool HandleShopRepairReactor(int slot)
        {
            if (Engine == null || !Engine.TryRepairReactor(slot)) return false;
            if (Reactor != null) Reactor.TriggerRepairPulse();
            if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("ModifierBox_SFX", 1.45f);
            RefreshShopUI();
            PushHudSnapshot();
            return true;
        }

        private void HandleShopToggleReady(int slot)
        {
            if (Engine == null) return;
            ScrapPlayerState st = Engine.GetPlayerState(slot);
            Engine.SetReady(slot, !st.Ready);
            if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("CountdownNumbers_SFX", 1.2f);
            RefreshShopUI();
        }

        private void OpenShopPanel()
        {
            if (ShopUI == null || Engine == null) return;
            if (Hud != null) Hud.gameObject.SetActive(false);

            for (int i = 0; i < ScrapMatchEngine.MaxPlayers; i++)
            {
                if (!Engine.GetPlayerState(i).Active) continue;
                if (_bindings[i] != null)
                    _bindings[i].SetShopLocked(true);
                if (_bindings[i] == null || _bindings[i].IsCpu)
                    Engine.ApplyAutoAiShopping(i);
            }

            int nextWave = Mathf.Min(Engine.Wave + 1, Engine.TotalWaves);
            ScrapWaveSpec nextSpec = ScrapWaveTable.GetWaveSpec(nextWave);
            List<ScrapWaveGroup> groups = ScrapWaveTable.GetWavePreviewCounts(nextWave, Engine.ActivePlayerCount, Engine.Difficulty, Engine.MatchSeed);
            var previewEntries = new ScrapShopUI.WavePreviewEntry[groups.Count];
            for (int i = 0; i < groups.Count; i++)
                previewEntries[i] = new ScrapShopUI.WavePreviewEntry { Kind = groups[i].Kind, Count = groups[i].Count };

            BuildPlayerShopViews();
            ShopUI.Open(
                nextWave,
                Engine.TotalWaves,
                nextSpec.Objective,
                previewEntries,
                Engine.GetPhaseRemainingSeconds(),
                Engine.ReactorHp,
                Engine.ReactorMaxHp,
                _shopViews,
                _playerInputsBuf);
        }

        private void RefreshShopUI()
        {
            if (ShopUI == null || !ShopUI.IsOpen || Engine == null) return;
            BuildPlayerShopViews();
            ShopUI.Refresh(Engine.GetPhaseRemainingSeconds(), Engine.ReactorHp, Engine.ReactorMaxHp, _shopViews);
        }

        private void CloseShopPanelAndUnlockCars()
        {
            if (ShopUI != null && ShopUI.IsOpen)
                ShopUI.Close();
            if (Hud != null && !Hud.gameObject.activeSelf)
                Hud.gameObject.SetActive(true);
            for (int i = 0; i < _bindings.Length; i++)
            {
                if (_bindings[i] != null && _bindings[i].IsShopLocked)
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
                _shopViews[i].IsCpu = b != null && b.IsCpu;
                _shopViews[i].Label = b != null ? b.DisplayLabel : $"P{i + 1}";
                _shopViews[i].AccentColor = b != null ? b.AccentColor : CartoonUITheme.ArcadeBlue;
                _shopViews[i].Scrap = st.Scrap;
                _shopViews[i].Ready = st.Ready;
            }
        }

        // =========================================================================
        // ENGINE EVENT HANDLERS
        // =========================================================================

        private void HandleEngineComboTriggered(ScrapCombo combo, string suffix)
        {
            if (ComboFrenzyFX != null)
                ComboFrenzyFX.ShowCombo(combo, suffix);
        }

        private void HandleFrenzyStarted()
        {
            if (Hud != null)
                Hud.ShowBanner(LocalizationManager.Get("scrap.frenzy", "FRENZY!"), CartoonUITheme.SunGold, 2.2f);
            DerbyArenaManager.TriggerCameraShake(0.65f, 0.25f);
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Boost_SFX", 1.35f);
            PushHudSnapshot();
        }

        private void HandleFrenzyEnded()
        {
            PushHudSnapshot();
        }

        private void HandlePhaseChanged(ScrapPhase phase)
        {
            if (phase != ScrapPhase.Shop)
                CloseShopPanelAndUnlockCars();

            if (Hud == null) return;
            switch (phase)
            {
                case ScrapPhase.Intro:
                {
                    string objLabel = LocalizationManager.Get(ScrapCatalog.GetObjectiveKey(Engine.CurrentObjective), Engine.CurrentObjective.ToString().ToUpperInvariant());
                    string waveFmt = LocalizationManager.Get("scrap.hud.wave", "WAVE {0} / {1}");
                    Hud.ShowBanner($"{string.Format(waveFmt, Engine.Wave, Engine.TotalWaves)}  |  {objLabel}", CartoonUITheme.ArcadeBlue, 2.8f);
                    if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("CountdownNumbers_SFX", 1.1f);
                    break;
                }
                case ScrapPhase.WaveCleared:
                    Hud.ShowBanner(LocalizationManager.Get("scrap.wave_cleared", "WAVE CLEARED!"), CartoonUITheme.Emerald, 2.4f);
                    if (Reactor != null) Reactor.TriggerRepairPulse();
                    if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("ModifierBox_SFX", 1.25f);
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
        }

        private void HandlePlayerDowned(int slot)
        {
            if (slot >= 0 && slot < _bindings.Length && _bindings[slot] != null)
                _bindings[slot].SetDowned(true);
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("HitCar_SFX", 0.72f);
        }

        private void HandlePlayerRevived(int revivedSlot, int helperSlot)
        {
            if (revivedSlot < 0 || revivedSlot >= _bindings.Length || _bindings[revivedSlot] == null) return;
            bool autoRespawn = helperSlot < 0;
            Vector3 respawnPos = Vector3.zero;
            Quaternion respawnRot = Quaternion.identity;
            if (autoRespawn && DerbyArenaManager.Instance != null)
            {
                respawnPos = DerbyArenaManager.Instance.PickSafeDerbyRespawnPosition(_bindings[revivedSlot].CarTransform);
                respawnRot = DerbyArenaEngine.ComputeInwardFacingRotation(respawnPos, DerbyArenaManager.Instance.ArenaCenter);
            }
            _bindings[revivedSlot].SetDowned(false, autoRespawn, respawnPos, respawnRot);
            if (FxPool != null && _bindings[revivedSlot].CarTransform != null)
                FxPool.PlayRepairPulse(_bindings[revivedSlot].CarTransform.position + Vector3.up * 0.8f);
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("ModifierBox_SFX", 1.4f);
        }

        private void HandleSpawnRequested(ScrapEnemyKind kind, int gateIndex)
        {
            if (EnemyPool == null) return;
            Vector3 arenaCenter = DerbyArenaManager.Instance != null ? DerbyArenaManager.Instance.ArenaCenter : Vector3.zero;
            Vector3 spawnPos = ScrapCatalog.GetSpawnGatePosition(gateIndex, arenaCenter, 1.0f);
            Quaternion spawnRot = DerbyArenaEngine.ComputeInwardFacingRotation(spawnPos, arenaCenter);
            float scaledHp = ScrapCatalog.ComputeScaledEnemyHp(kind, Engine.Wave, Engine.ActivePlayerCount, Engine.Difficulty);
            bool forceReactor = Engine.CurrentObjective == ScrapObjective.Defense;

            if (FxPool != null)
                FxPool.PlaySpawnGateWarning(spawnPos, 1.1f);

            EnemyPool.Spawn(kind, scaledHp, spawnPos, spawnRot, forceReactor);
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
        }

        private void ClearCombatActorsForRetry()
        {
            CloseShopPanelAndUnlockCars();
            if (EnemyPool != null) EnemyPool.ClearAll();
            if (PickupPool != null) PickupPool.ClearAll();
            for (int i = 0; i < _bindings.Length; i++)
            {
                if (_bindings[i] != null && _bindings[i].IsDownedLocked)
                    _bindings[i].SetDowned(false);
            }
        }

        private void ShowResultModal(bool victory)
        {
            if (ResultUI == null || Engine == null) return;
            if (ComboFrenzyFX != null) ComboFrenzyFX.SetVisible(false);
            float ratio = Engine.ReactorMaxHp > 0.1f ? (Engine.ReactorHp / Engine.ReactorMaxHp) : 0f;
            ResultUI.Show(
                victory,
                victory ? "scrap.victory.subtitle" : Engine.DefeatReasonKey,
                Engine.Wave,
                Engine.TotalWaves,
                Engine.TotalKills,
                Engine.TotalScrapEarned,
                ratio,
                canRetryWave: !victory && Engine.CanRetryWave);
        }

        private void OnRetryWaveClicked()
        {
            if (ResultUI != null) ResultUI.Hide();
            if (ComboFrenzyFX != null) ComboFrenzyFX.SetVisible(true);
            ClearCombatActorsForRetry();
            Engine.RetryCurrentWave();
        }

        private void OnPlayAgainClicked()
        {
            if (ResultUI != null) ResultUI.Hide();
            if (_finishMenu != null)
                _finishMenu.ResetGame();
            else
                UnityEngine.SceneManagement.SceneManager.LoadScene("ProceduralMapSceneTest");
        }

        private void OnBackToLobbyClicked()
        {
            if (ResultUI != null) ResultUI.Hide();
            if (_finishMenu != null)
                _finishMenu.ExitButton();
            else
                UnityEngine.SceneManagement.SceneManager.LoadScene("Current Building Scene");
        }

        // =========================================================================
        // AI TEAMMATE PLANNER BRIDGE & HUD SNAPSHOT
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
            out float nearestEnemyDist)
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

            ScrapEnemyUnit threat = EnemyPool != null ? EnemyPool.FindReactorThreat(arenaCenter) : null;
            ScrapEnemyUnit nearest = EnemyPool != null ? EnemyPool.FindNearestEnemy(carPos) : null;

            nearestEnemyTransform = nearest != null ? nearest.transform : null;
            nearestEnemyDist = nearest != null ? Vector3.Distance(carPos, nearest.transform.position) : float.MaxValue;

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
                NearestEnemyPos = nearest != null ? (Vector3?)nearest.transform.position : null,
                NearestEnemyVel = nearest != null ? nearest.CachedVelocity : Vector3.zero,
                NearestScrapPos = null,
                NearestBoxPos = nearestBoxPos
            });
            return true;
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
                    IsCpu = b != null && b.IsCpu,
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

            Hud.Refresh(
                Engine.Phase,
                Engine.Wave,
                Engine.TotalWaves,
                Engine.CurrentObjective,
                Engine.ReactorHp,
                Engine.ReactorMaxHp,
                Engine.TotalEnemiesRemaining,
                Engine.GetPhaseRemainingSeconds(),
                Engine.RetriesRemaining,
                _hudSnapshots);

            if (ComboFrenzyFX != null)
            {
                bool showOverlay = !Engine.IsEnded && Engine.Phase != ScrapPhase.Shop;
                ComboFrenzyFX.SetVisible(showOverlay);
                ComboFrenzyFX.RefreshRage(
                    Engine.RageMeter.Rage,
                    Engine.RageMeter.IsFrenzyActive,
                    Engine.RageMeter.FrenzyRemainingSec);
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
                Engine.RageMeter.OnFrenzyStarted -= HandleFrenzyStarted;
                Engine.RageMeter.OnFrenzyEnded -= HandleFrenzyEnded;
            }
            for (int i = 0; i < _bindings.Length; i++)
            {
                if (_bindings[i] != null) _bindings[i].RestoreOnDestroy();
                _bindings[i] = null;
            }
            if (EnemyPool != null) EnemyPool.DisposeOwnedAssets();
            if (ShopUI != null) Destroy(ShopUI.gameObject);
            if (ComboFrenzyFX != null) Destroy(ComboFrenzyFX.gameObject);
            if (Hud != null) Destroy(Hud.gameObject);
            if (ResultUI != null) Destroy(ResultUI.gameObject);
            if (_worldRoot != null) Destroy(_worldRoot);
        }
    }
}
