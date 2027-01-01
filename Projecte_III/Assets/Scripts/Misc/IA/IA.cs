using System.Collections;
using System.Collections.Generic;
using MotorBrawl.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

public class IA : MonoBehaviour
{
    private PlayerVehicleScript vehicleScript;
    private PlayerInputs inputs;
    private Transform target;
    private CameraNavFollowScript cameraNav;
    private PlayersManager playersManager;
    private RandomModifierGet randomModifierScript;

    // Digital inputs used by Parsec/Online remote guests and fallback movement
    private bool forward, backward, left, right;
    // Smooth analog controls used by the Smart CPU AI
    private float aiSteer = 0f;
    private float aiThrottle = 0f;
    private bool useAnalogAiControl = false;

    private bool enableMovement = false;

    public int ItemThrowProbability = 85;
    private float itemEvalTimer = 0.25f;
    private float pickupScanTimer = 0f;
    private Transform cachedPickupTarget;

    // Stuck detection, Derby circular-orbit deadlock breaker & lane personality
    private float stuckTimer = 0f;
    private float unstuckReverseTimer = 0f;
    private float laneBiasOffset = 0f;
    private DerbyArenaEngine.DerbyOrbitDeadlockTracker _derbyOrbitTracker;

    // Pre-allocated physics buffers (zero GC per FixedUpdate)
    private static readonly float[] ProbeDepths = { 0.38f, 0.72f, 1.0f };
    private static readonly float[] LaneOffsets = { -3.2f, -1.1f, 1.1f, 3.2f };
    private readonly Collider[] _overlapBuf = new Collider[96];
    private readonly RaycastHit[] _rayBuf = new RaycastHit[12];
    private readonly float[] _probeSafety = new float[5];
    private readonly PlayerVehicleScript[] _cachedRivalVehicles = new PlayerVehicleScript[4];
    private int _cachedTargetSceneHandle = -1;
    private bool _cachedInBuildingScene;

    private int playerNum;

    public bool parsecEnabled = true;
    PlayerVehicleScript.InitialTurbo initialTurbo;

    // Start is called before the first frame update
    void Start()
    {
        itemEvalTimer = 0.4f;
        inputs = GetComponent<PlayerInputs>();
        vehicleScript = GetComponent<PlayerVehicleScript>();
        GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
        if (pmObj != null) playersManager = pmObj.GetComponent<PlayersManager>();
        randomModifierScript = GetComponent<RandomModifierGet>();
        PlayerData pd = transform.parent != null ? transform.parent.GetComponent<PlayerData>() : GetComponentInParent<PlayerData>();
        playerNum = pd != null ? pd.id : 0;

        // Distinct lane bias per CPU slot so bots spread across the road naturally instead of conga-lining
        laneBiasOffset = LaneOffsets[Mathf.Abs(playerNum) % LaneOffsets.Length];
    }

    public void ResetForNewRound()
    {
        enableMovement = false;
        forward = false;
        backward = false;
        left = false;
        right = false;
        aiSteer = 0f;
        aiThrottle = 0f;
        stuckTimer = 0f;
        unstuckReverseTimer = 0f;
        _derbyOrbitTracker.Reset();
        itemEvalTimer = 0.4f;
        pickupScanTimer = 0f;
        cachedPickupTarget = null;
        target = null;
        cameraNav = null;
        initialTurbo = PlayerVehicleScript.InitialTurbo.NONE;
    }

    // Update is called once per frame
    void FixedUpdate()
    {
        if (vehicleScript == null) return;
        if (MotorBrawl.Derby.DerbyArenaManager.IsCarBeingFlushed(transform))
            return;

        Scene activeScene = SceneManager.GetActiveScene();
        if (activeScene.handle != _cachedTargetSceneHandle)
        {
            _cachedTargetSceneHandle = activeScene.handle;
            _cachedInBuildingScene = activeScene.name == "Current Building Scene" || !activeScene.name.Contains("ProceduralMap");
        }
        if (_cachedInBuildingScene)
        {
            enableMovement = false;
            return;
        }

        if (playersManager == null)
        {
            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            if (pmObj != null) playersManager = pmObj.GetComponent<PlayersManager>();
        }

        if (vehicleScript.iaEnabled)
        {
            if (target == null)
            {
                GameObject targetObj = GameObject.Find("Target");
                if (targetObj != null)
                {
                    target = targetObj.transform;
                    cameraNav = targetObj.GetComponent<CameraNavFollowScript>();
                }
            }

            // F-177 / F-197: Never allow CPU bots to move, steer, or run stuck-reverse before GO! or while locked/downed!
            if (!vehicleScript.raceStarted || vehicleScript.timerStartRace > 0f || vehicleScript.ExternalControlLock)
            {
                enableMovement = false;
                forward = backward = left = right = false;
                aiSteer = 0f;
                aiThrottle = 0f;
                stuckTimer = 0f;
                unstuckReverseTimer = 0f;
                return;
            }

            if (!enableMovement)
            {
                enableMovement = true;
                vehicleScript.SetInitialTurbo(initialTurbo);
            }

            useAnalogAiControl = true;
            IABrain();

            if (enableMovement)
                IAMovement();
        }
        else if (parsecEnabled)
        {
            useAnalogAiControl = false;
            ParsecInputsDetect();

            if (vehicleScript.raceStarted && vehicleScript.timerStartRace <= 0f)
                IAMovement();
        }
    }

    public void ActivateStartTurbo()
    {
        initialTurbo = (PlayerVehicleScript.InitialTurbo)Random.Range(0, (int)PlayerVehicleScript.InitialTurbo.COUNT);
        if (vehicleScript != null)
        {
            if (vehicleScript.bounceScript != null)
                vehicleScript.bounceScript.Activate(new Vector3(1, 1, 0));
            if (vehicleScript.smokeBoostParticlesStart != null)
                vehicleScript.smokeBoostParticlesStart.Play();
        }
    }

    void ParsecInputsDetect()
    {
        if (inputs == null) return;
        forward = inputs.parsecP.forward;
        backward = inputs.parsecP.backward;
        left = inputs.parsecP.left;
        right = inputs.parsecP.right;

        if (randomModifierScript != null)
        {
            randomModifierScript.IADown = inputs.parsecP.downArrow;
            randomModifierScript.IAUp = inputs.parsecP.upArrow;
            randomModifierScript.IALeft = inputs.parsecP.leftArrow;
            randomModifierScript.IARight = inputs.parsecP.rightArrow;
            randomModifierScript.IAItemTrigger = inputs.parsecP.upArrow || inputs.parsecP.downArrow || inputs.parsecP.leftArrow || inputs.parsecP.rightArrow;
        }
    }

    void IABrain()
    {
        forward = false;
        backward = false;
        left = false;
        right = false;
        aiSteer = 0f;
        aiThrottle = 0f;

        if (randomModifierScript != null)
        {
            randomModifierScript.IADown = false;
            randomModifierScript.IAUp = false;
            randomModifierScript.IALeft = false;
            randomModifierScript.IARight = false;
            randomModifierScript.IAItemTrigger = false;
        }

        if (target == null || vehicleScript == null || vehicleScript.vehicleRB == null)
            return;

        // 1. Road look-ahead point along upcoming procedural checkpoints (anticipates left/right turns early!)
        Vector3 roadForward = target.forward;
        roadForward.y = 0f;
        if (roadForward.sqrMagnitude < 0.001f) roadForward = Vector3.forward;
        roadForward.Normalize();
        Vector3 roadRight = Vector3.Cross(Vector3.up, roadForward).normalized;

        Vector3 toCarFromTarget = transform.position - target.position;
        float signedAheadOfCamera = Vector3.Dot(new Vector3(toCarFromTarget.x, 0f, toCarFromTarget.z), roadForward);

        float lookAheadDist = signedAheadOfCamera < -3f ? 11f : 14f;
        Vector3 baseRoadGoal = cameraNav != null
            ? cameraNav.GetLookAheadPoint(lookAheadDist)
            : target.position + roadForward * lookAheadDist;

        // Detect whether a sharp curve is coming up so we can modulate throttle smoothly
        Vector3 farRoadPoint = cameraNav != null
            ? cameraNav.GetLookAheadPoint(24f)
            : baseRoadGoal + roadForward * 10f;
        Vector3 farDir = farRoadPoint - baseRoadGoal;
        farDir.y = 0f;
        bool sharpTurnAhead = farDir.sqrMagnitude > 1f && Vector3.Angle(roadForward, farDir.normalized) > 25f;

        // Subtle per-bot lane offset (reduced in tight corners so bots hug the safe centerline)
        float effectiveLaneBias = sharpTurnAhead ? laneBiasOffset * 0.35f : laneBiasOffset;
        Vector3 desiredWorldGoal = baseRoadGoal + roadRight * effectiveLaneBias;

        // 2. Analyze alive rivals (closest rival, combat opportunities, Hot Potato status)
        Transform nearestRival = null;
        float nearestRivalDist = float.MaxValue;
        Vector3 nearestRivalLocal = Vector3.zero;
        int rivalsWithinShockwave = 0;
        int rivalsWithinGravity = 0;
        Transform ramCandidate = null;
        float bestRamDist = 9.5f;

        if (playersManager != null && playersManager.players != null)
        {
            for (int i = 0; i < playersManager.players.Length; i++)
            {
                if (i == playerNum) continue;
                Transform rival = playersManager.GetPlayer(i);
                if (rival == null || !rival.gameObject.activeInHierarchy) continue;
                if (rival.parent != null && !rival.parent.gameObject.activeSelf) continue;
                PlayerVehicleScript rv = i < _cachedRivalVehicles.Length ? _cachedRivalVehicles[i] : null;
                if (rv == null || rv.transform != rival)
                {
                    rv = rival.GetComponent<PlayerVehicleScript>();
                    if (i < _cachedRivalVehicles.Length) _cachedRivalVehicles[i] = rv;
                }
                if (rv != null && rv.lifes <= 0) continue;

                float dist = Vector3.Distance(transform.position, rival.position);
                if (dist < nearestRivalDist)
                {
                    nearestRivalDist = dist;
                    nearestRival = rival;
                    nearestRivalLocal = transform.InverseTransformPoint(rival.position);
                }

                float shockRange = ShockwaveCalculator.DefaultRadius * (GameModeConfig.IsDerbyArena ? DerbyArenaEngine.DerbyShockwaveRadiusMultiplier : 1f);
                float gravRange = GravityChaosEngine.DefaultPullRadius * (GameModeConfig.IsDerbyArena ? DerbyArenaEngine.DerbyBlackHoleRadiusMultiplier : 1f);
                if (dist <= shockRange * 0.88f)
                    rivalsWithinShockwave++;
                if (dist <= gravRange * 0.90f)
                    rivalsWithinGravity++;

                // Opportunistic Deathmatch ramming target: rival ahead/beside us and not behind the camera danger line
                Vector3 rel = transform.InverseTransformPoint(rival.position);
                if (rel.z > -1.0f && rel.z < 8.5f && Mathf.Abs(rel.x) < 5.5f && dist < bestRamDist)
                {
                    bestRamDist = dist;
                    ramCandidate = rival;
                }
            }
        }

        // 3. Mode-aware tactical goal selection (Hot Potato item/mode vs Crown Rush vs Deathmatch + Item Box hunting)
        var hotPotato = MotorBrawl.HotPotato.HotPotatoManager.Instance;
        bool inHotPotato = hotPotato != null && hotPotato.IsActive;
        bool hasBombItemTag = MotorBrawl.Modifiers.HotPotatoBombModifier.ActiveBombCount > 0;
        bool isBombHolder = (inHotPotato && hotPotato.CurrentHolderId == playerNum)
            || MotorBrawl.Modifiers.HotPotatoBombModifier.IsPlayerHoldingBomb(playerNum);
        bool evadingBombHolder = false;

        var crownRush = MotorBrawl.CrownRush.CrownRushManager.Instance;
        bool inCrownRush = crownRush != null && crownRush.IsActive;
        bool isCrownHolder = inCrownRush && crownRush.CurrentHolderId == playerNum;
        bool huntingCrownHolder = false;
        bool defendingCrown = false;

        bool urgentCatchUp = !MotorBrawl.Derby.DerbyArenaManager.IsDerbyActive
            && !MotorBrawl.Race.RaceCircuitManager.IsRaceActive
            && signedAheadOfCamera < -5.5f;

        if (MotorBrawl.Scrap.ScrapItemBridge.IsActive)
        {
            UpdateCachedPickupTarget(transform.forward, derby360Scan: true, wideScan: true);
            Vector3? boxPos = cachedPickupTarget != null ? (Vector3?)cachedPickupTarget.position : null;
            bool hasItem = randomModifierScript != null && randomModifierScript.currentModifier != RandomModifierGet.ModifierTypes.NONE;
            if (MotorBrawl.Scrap.ScrapItemBridge.TryGetAiNearestEnemyAndGoal(
                playerNum,
                transform.position,
                vehicleScript.vehicleRB.velocity,
                hasItem,
                boxPos,
                out desiredWorldGoal,
                out Transform scrapEnemy,
                out float scrapEnemyDist,
                out int scrapShockCount,
                out int scrapGravCount))
            {
                nearestRival = scrapEnemy;
                nearestRivalDist = scrapEnemyDist;
                nearestRivalLocal = scrapEnemy != null ? transform.InverseTransformPoint(scrapEnemy.position) : Vector3.zero;
                rivalsWithinShockwave = scrapShockCount;
                rivalsWithinGravity = scrapGravCount;
            }
            signedAheadOfCamera = 0f;
            sharpTurnAhead = false;
        }
        else if (MotorBrawl.Race.RaceCircuitManager.IsRaceActive)
        {
            UpdateCachedPickupTarget(transform.forward);
            Vector3? boxPos = cachedPickupTarget != null ? (Vector3?)cachedPickupTarget.position : null;
            Vector3? rivalPos = (nearestRival != null && nearestRivalDist < 8.0f) ? (Vector3?)nearestRival.position : null;

            float progressHint = -1f;
            var raceMgr = MotorBrawl.Race.RaceCircuitManager.Instance;
            if (raceMgr != null && raceMgr.ProgressTracker != null)
                progressHint = raceMgr.ProgressTracker.GetSplineProgress(playerNum);

            desiredWorldGoal = RaceCircuitEngine.ComputeRaceAiTarget(
                transform.position,
                laneBiasOffset * 0.65f,
                boxPos,
                rivalPos,
                progressHint);
            signedAheadOfCamera = 0f;
            sharpTurnAhead = false;
        }
        else if (MotorBrawl.Derby.DerbyArenaManager.IsDerbyActive)
        {
            var derby = MotorBrawl.Derby.DerbyArenaManager.Instance;
            Vector3? primaryObj = null;
            bool evadeThreat = false;
            Vector3? threatOrRival = null;
            Vector3 rivalVel = Vector3.zero;
            if (nearestRival != null)
            {
                Rigidbody rRb = nearestRival.GetComponent<Rigidbody>();
                if (rRb != null) rivalVel = rRb.velocity;
                // F-179: Predictively lead the rival instead of blindly chasing their tail in circles!
                threatOrRival = DerbyArenaEngine.ComputeDerbyInterceptPoint(
                    transform.position,
                    vehicleScript.vehicleRB.velocity,
                    nearestRival.position,
                    rivalVel,
                    derby.ArenaCenter,
                    derby.ArenaRadius);
            }

            if (isBombHolder && nearestRival != null)
            {
                primaryObj = threatOrRival ?? nearestRival.position;
            }
            else if ((inHotPotato || hasBombItemTag) && !isBombHolder)
            {
                Transform holderT = inHotPotato
                    ? hotPotato.GetBombHolderTransform()
                    : (playersManager != null && MotorBrawl.Modifiers.HotPotatoBombModifier.GetFirstActiveBombHolderId() >= 0
                        ? playersManager.GetPlayer(MotorBrawl.Modifiers.HotPotatoBombModifier.GetFirstActiveBombHolderId())
                        : null);
                if (holderT != null && Vector3.Distance(transform.position, holderT.position) < 15f)
                {
                    evadingBombHolder = true;
                    evadeThreat = true;
                    threatOrRival = holderT.position;
                }
            }
            else if (inCrownRush)
            {
                if (crownRush.IsCrownLoose)
                {
                    primaryObj = crownRush.GetCrownWorldPosition();
                }
                else if (isCrownHolder)
                {
                    defendingCrown = true;
                    evadeThreat = nearestRival != null && nearestRivalDist < 14f;
                    if (nearestRival != null) threatOrRival = nearestRival.position;
                }
                else
                {
                    Transform holderT = crownRush.GetCrownHolderTransform();
                    if (holderT != null)
                    {
                        huntingCrownHolder = true;
                        Rigidbody hRb = holderT.GetComponent<Rigidbody>();
                        Vector3 hVel = hRb != null ? hRb.velocity : Vector3.zero;
                        primaryObj = DerbyArenaEngine.ComputeDerbyInterceptPoint(
                            transform.position, vehicleScript.vehicleRB.velocity,
                            holderT.position, hVel, derby.ArenaCenter, derby.ArenaRadius);
                    }
                }
            }

            // F-179: Detect and break mutual circular-orbit deadlocks in Derby/Toilet Arena!
            float derbyPlanarSpeed = new Vector2(vehicleScript.vehicleRB.velocity.x, vehicleScript.vehicleRB.velocity.z).magnitude;
            bool orbitBreaking = !evadeThreat && nearestRival != null
                && _derbyOrbitTracker.Step(Time.fixedDeltaTime, aiSteer, derbyPlanarSpeed, nearestRivalDist, playerNum);

            UpdateCachedPickupTarget(transform.forward, derby360Scan: true, wideScan: orbitBreaking);
            Vector3? boxPos = cachedPickupTarget != null ? (Vector3?)cachedPickupTarget.position : null;

            if (derby.IsBuilderArena && derby.CreativeController != null)
            {
                desiredWorldGoal = derby.CreativeController.ComputeAiGoal(
                    transform.position,
                    threatOrRival,
                    boxPos,
                    evadeThreat);
            }
            else if (derby.IsFallingPlatformsArena)
            {
                desiredWorldGoal = FallingPlatformsEngine.ComputeFallingPlatformsAiGoal(
                    transform.position,
                    derby.ArenaCenter,
                    derby.CurrentFallingPhase,
                    derby.CurrentFallingSafeMask,
                    derby.CurrentFallingPhaseNormalizedT,
                    primaryObj,
                    threatOrRival,
                    boxPos,
                    evadeThreat);
            }
            else if (orbitBreaking && primaryObj == null)
            {
                Vector3 breakGoal = DerbyArenaEngine.ComputeDerbyOrbitBreakGoal(
                    transform.position,
                    nearestRival.position,
                    rivalVel,
                    derby.ArenaCenter,
                    derby.ArenaRadius,
                    boxPos,
                    _derbyOrbitTracker.BreakPhase - 1);
                desiredWorldGoal = derby.IsToiletArena
                    ? ToiletArenaEngine.ComputeToiletAiGoal(
                        transform.position, derby.ArenaCenter, breakGoal, threatOrRival, boxPos, false)
                    : DerbyArenaEngine.ComputeDerbyAiGoal(
                        transform.position, derby.ArenaCenter, derby.ArenaRadius, breakGoal, threatOrRival, boxPos, false);
            }
            else
            {
                desiredWorldGoal = derby.IsToiletArena
                    ? ToiletArenaEngine.ComputeToiletAiGoal(
                        transform.position,
                        derby.ArenaCenter,
                        primaryObj,
                        threatOrRival,
                        boxPos,
                        evadeThreat)
                    : DerbyArenaEngine.ComputeDerbyAiGoal(
                        transform.position,
                        derby.ArenaCenter,
                        derby.ArenaRadius,
                        primaryObj,
                        threatOrRival,
                        boxPos,
                        evadeThreat);
            }
            signedAheadOfCamera = 0f;
            sharpTurnAhead = false;
        }
        else if (urgentCatchUp)
        {
            // Priority #1: never get eliminated by the Backward camera limit! Sprint straight to safe centerline ahead.
            desiredWorldGoal = baseRoadGoal;
        }
        else if (isBombHolder && nearestRival != null && nearestRivalDist < 22f)
        {
            // Lead the nearest rival's velocity to intercept and pass the bomb quickly!
            Rigidbody rivalRb = nearestRival.GetComponent<Rigidbody>();
            Vector3 leadVel = rivalRb != null ? new Vector3(rivalRb.velocity.x, 0f, rivalRb.velocity.z) * 0.35f : Vector3.zero;
            Vector3 intercept = nearestRival.position + leadVel;
            // Blend slightly with road goal if intercept is far off-track
            desiredWorldGoal = Vector3.Lerp(intercept, baseRoadGoal, 0.15f);
        }
        else if (inHotPotato && !isBombHolder)
        {
            Transform holderTransform = hotPotato.GetBombHolderTransform();
            if (holderTransform != null)
            {
                float holderDist = Vector3.Distance(transform.position, holderTransform.position);
                if (holderDist < 14f)
                {
                    evadingBombHolder = true;
                    Vector3 awayFromHolder = transform.position - holderTransform.position;
                    awayFromHolder.y = 0f;
                    if (awayFromHolder.sqrMagnitude > 0.01f)
                    {
                        awayFromHolder.Normalize();
                        // Pick lateral escape offset away from holder while advancing along road
                        float escapeSide = Mathf.Sign(Vector3.Dot(awayFromHolder, roadRight));
                        if (Mathf.Approximately(escapeSide, 0f)) escapeSide = 1f;
                        desiredWorldGoal = baseRoadGoal + roadRight * (escapeSide * 5.2f) + awayFromHolder * 4f;
                    }
                }
            }
        }
        else if (inCrownRush)
        {
            if (crownRush.IsCrownLoose)
            {
                // Race straight for the loose Golden Crown on the track!
                Vector3 crownPos = crownRush.GetCrownWorldPosition();
                desiredWorldGoal = Vector3.Lerp(crownPos, baseRoadGoal, 0.10f);
            }
            else if (isCrownHolder)
            {
                // Keep the Crown safe: weave laterally away from the closest chasing rival while advancing!
                if (nearestRival != null && nearestRivalDist < 13.5f)
                {
                    defendingCrown = true;
                    Vector3 away = transform.position - nearestRival.position;
                    away.y = 0f;
                    if (away.sqrMagnitude > 0.01f)
                    {
                        away.Normalize();
                        float escapeSide = Mathf.Sign(Vector3.Dot(away, roadRight));
                        if (Mathf.Approximately(escapeSide, 0f)) escapeSide = 1f;
                        desiredWorldGoal = baseRoadGoal + roadRight * (escapeSide * 5.4f) + away * 3.5f;
                    }
                }
                else
                {
                    // Grab boost pads / defensive item boxes while safely leading
                    UpdateCachedPickupTarget(roadForward);
                    if (cachedPickupTarget != null)
                        desiredWorldGoal = cachedPickupTarget.position;
                }
            }
            else
            {
                // Hunt and ram the Crown holder with velocity lead to steal the Crown!
                Transform holderTransform = crownRush.GetCrownHolderTransform();
                if (holderTransform != null && Vector3.Distance(transform.position, holderTransform.position) < 26f)
                {
                    huntingCrownHolder = true;
                    Rigidbody holderRb = holderTransform.GetComponent<Rigidbody>();
                    Vector3 leadVel = holderRb != null ? new Vector3(holderRb.velocity.x, 0f, holderRb.velocity.z) * 0.32f : Vector3.zero;
                    desiredWorldGoal = Vector3.Lerp(holderTransform.position + leadVel, baseRoadGoal, 0.14f);
                }
                else
                {
                    UpdateCachedPickupTarget(roadForward);
                    if (cachedPickupTarget != null)
                        desiredWorldGoal = cachedPickupTarget.position;
                }
            }
        }
        else
        {
            // Deathmatch tactical layer: hunt nearby Item Boxes / Boost Pads or pressure a nearby rival
            UpdateCachedPickupTarget(roadForward);
            if (cachedPickupTarget != null)
            {
                desiredWorldGoal = cachedPickupTarget.position;
            }
            else if (ramCandidate != null && vehicleScript.lifes > 1 && signedAheadOfCamera > -3f && signedAheadOfCamera < 7f)
            {
                // Aggressively nudge nearby rivals while staying aligned with the road
                Rigidbody rivalRb = ramCandidate.GetComponent<Rigidbody>();
                Vector3 lead = rivalRb != null ? new Vector3(rivalRb.velocity.x, 0f, rivalRb.velocity.z) * 0.22f : Vector3.zero;
                desiredWorldGoal = Vector3.Lerp(baseRoadGoal, ramCandidate.position + lead, 0.58f);
            }
        }

        // 4. Multi-angle ground, void-hole, obstacle, and hazard probing
        float horizSpeed = new Vector2(vehicleScript.vehicleRB.velocity.x, vehicleScript.vehicleRB.velocity.z).magnitude;
        float probeRange = Mathf.Clamp(7.5f + horizSpeed * 0.32f, 7.5f, 13.5f);
        EvaluateProbeSafety(probeRange);

        Vector3 desiredLocalDir = transform.InverseTransformPoint(desiredWorldGoal);
        desiredLocalDir.y = 0f;
        float bestSteerAngle = SmartAiPlanner.ChooseBestSteerAngleDeg(
            desiredLocalDir,
            SmartAiPlanner.DefaultProbeAnglesDeg,
            _probeSafety);

        // 5. Stuck detection & recovery (if pinned against an obstacle/wall after race start)
        if (enableMovement && vehicleScript.touchingGround && !vehicleScript.dash && !vehicleScript.dashCollided)
        {
            if (unstuckReverseTimer > 0f)
            {
                unstuckReverseTimer -= Time.fixedDeltaTime;
            }
            else if (horizSpeed < 1.1f && signedAheadOfCamera < 8.5f)
            {
                stuckTimer += Time.fixedDeltaTime;
                if (stuckTimer > 0.65f)
                {
                    unstuckReverseTimer = 0.45f;
                    stuckTimer = 0f;
                }
            }
            else
            {
                stuckTimer = Mathf.Max(0f, stuckTimer - Time.fixedDeltaTime * 2f);
            }
        }

        AiControlOutput ctrl = SmartAiPlanner.ComputeControl(
            bestSteerAngle,
            signedAheadOfCamera,
            unstuckReverseTimer > 0f,
            sharpTurnAhead);

        if (vehicleScript.IsOilSlipping)
        {
            // While slipping on oil, AI loses precision counter-steer authority and visibly fishtails/slides!
            aiSteer = Mathf.Clamp(ctrl.Steer * 0.25f, -0.35f, 0.35f);
            aiThrottle = Mathf.Clamp(ctrl.Throttle, 0f, 0.55f);
        }
        else if (MotorBrawl.Derby.DerbyArenaManager.IsDerbyActive && _derbyOrbitTracker.IsPivotBraking && horizSpeed > 6.5f)
        {
            // F-179: Tight brake-pivot snaps turning radius sharply to cut across circular stalemates!
            aiSteer = Mathf.Abs(ctrl.Steer) > 0.1f ? Mathf.Sign(ctrl.Steer) : 1f;
            aiThrottle = -0.35f;
        }
        else
        {
            aiSteer = ctrl.Steer;
            aiThrottle = ctrl.Throttle;
        }
        forward = aiThrottle > 0.1f;
        backward = aiThrottle < -0.1f;
        right = aiSteer > 0.08f;
        left = aiSteer < -0.08f;

        // 6. Smart context-aware item usage (all 8 modifiers, evaluated at 4 Hz)
        itemEvalTimer -= Time.fixedDeltaTime;
        if (itemEvalTimer <= 0f && randomModifierScript != null && randomModifierScript.canUseModifier &&
            randomModifierScript.currentModifier != RandomModifierGet.ModifierTypes.NONE &&
            enableMovement && vehicleScript.touchingGround)
        {
            itemEvalTimer = 0.25f;
            bool clearAhead = _probeSafety[2] >= 0.78f;
            AiItemDecision itemDec = SmartAiPlanner.EvaluateItemUse(
                (int)randomModifierScript.currentModifier,
                nearestRival != null,
                nearestRivalLocal,
                nearestRivalDist,
                rivalsWithinShockwave,
                rivalsWithinGravity,
                clearAhead,
                urgentCatchUp,
                isBombHolder || huntingCrownHolder,
                evadingBombHolder || defendingCrown);

            if (itemDec.ShouldTrigger)
            {
                randomModifierScript.IAUp = itemDec.Up;
                randomModifierScript.IADown = itemDec.Down;
                randomModifierScript.IALeft = itemDec.Left;
                randomModifierScript.IARight = itemDec.Right;
                randomModifierScript.IAItemTrigger = true;
                itemEvalTimer = 0.8f; // brief cooldown before next evaluation
            }
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (collision != null && collision.transform.GetComponentInParent<PlayerVehicleScript>() != null)
            _derbyOrbitTracker.NotifyCollision();
    }

    private void UpdateCachedPickupTarget(Vector3 roadForward, bool derby360Scan = false, bool wideScan = false)
    {
        pickupScanTimer -= Time.fixedDeltaTime;
        if (pickupScanTimer > 0f)
        {
            if (cachedPickupTarget != null && !cachedPickupTarget.gameObject.activeInHierarchy)
                cachedPickupTarget = null;
            return;
        }
        pickupScanTimer = 0.25f;
        cachedPickupTarget = null;

        bool wantsBox = randomModifierScript != null &&
                        randomModifierScript.currentModifier == RandomModifierGet.ModifierTypes.NONE;

        Vector3 scanCenter = derby360Scan ? transform.position : (transform.position + transform.forward * 9f);
        float scanRadius = derby360Scan ? (wideScan ? 34f : 24f) : 12f;
        int hitCount = Physics.OverlapSphereNonAlloc(scanCenter, scanRadius, _overlapBuf, ~0, QueryTriggerInteraction.Collide);

        float bestScore = float.NegativeInfinity;
        for (int i = 0; i < hitCount; i++)
        {
            Collider col = _overlapBuf[i];
            if (col == null) continue;

            bool isBox = wantsBox && col.GetComponent<BoxModifierScript>() != null;
            bool isBoostPad = !derby360Scan && col.CompareTag("Boost Pad");
            if (!isBox && !isBoostPad) continue;

            Vector3 toItem = col.transform.position - transform.position;
            toItem.y = 0f;
            float dist = toItem.magnitude;
            if (dist < 1.5f || dist > (derby360Scan ? scanRadius : 17f)) continue;

            float alongRoad = Vector3.Dot(toItem / dist, roadForward);
            if (!derby360Scan)
            {
                // Road Mode: must be roughly ahead along the road and within a reachable steering cone
                if (alongRoad < 0.45f) continue;

                Vector3 localItem = transform.InverseTransformPoint(col.transform.position);
                if (localItem.z < 1.5f || Mathf.Abs(localItem.x) > 7.5f) continue;
            }

            // Never detour into a pickup sitting next to or across a void hole!
            if (HasVoidHazardAt(col.transform.position)) continue;

            float score = (isBox ? 16f : 9f) - dist + (derby360Scan ? alongRoad * 2f : alongRoad * 4f);
            if (score > bestScore)
            {
                bestScore = score;
                cachedPickupTarget = col.transform;
            }
        }
    }

    private void EvaluateProbeSafety(float maxDist)
    {
        float[] angles = SmartAiPlanner.DefaultProbeAnglesDeg;
        Transform selfRoot = transform.parent != null ? transform.parent : transform;

        for (int i = 0; i < angles.Length; i++)
        {
            Vector3 dir = Quaternion.AngleAxis(angles[i], Vector3.up) * transform.forward;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) dir = transform.forward;
            dir.Normalize();

            float safety = 1.0f;

            // 1. Check forward solid obstacles / walls along this direction
            int rayHits = Physics.RaycastNonAlloc(
                transform.position + Vector3.up * 0.55f,
                dir,
                _rayBuf,
                maxDist * 0.75f,
                ~0,
                QueryTriggerInteraction.Ignore);

            bool inScrapCoop = MotorBrawl.Scrap.ScrapItemBridge.IsActive;
            for (int r = 0; r < rayHits; r++)
            {
                Collider c = _rayBuf[r].collider;
                if (c == null || c.transform.IsChildOf(selfRoot)) continue;
                if (c.CompareTag("Road") || c.CompareTag("ground")) continue;
                if (c.CompareTag("PlayerVehicle") || c.CompareTag("vehicleElement")) continue;
                if (inScrapCoop && (c.CompareTag("Player") || c.CompareTag("Player2"))) continue;

                float hitFrac = _rayBuf[r].distance / (maxDist * 0.75f);
                safety = Mathf.Min(safety, Mathf.Lerp(0.08f, 0.35f, hitFrac));
            }

            // 2. Check ground existence and void-hole/oil/paint hazards at multiple forward depths
            for (int d = 0; d < ProbeDepths.Length; d++)
            {
                Vector3 samplePos = transform.position + dir * (maxDist * ProbeDepths[d]);

                if (!HasSolidGroundBelow(samplePos))
                {
                    safety = Mathf.Min(safety, d == 0 ? 0.0f : 0.08f);
                    break;
                }

                float hazardSafety = EvaluateHazardsAt(samplePos);
                safety = Mathf.Min(safety, hazardSafety);
                if (safety <= 0.05f) break;
            }

            _probeSafety[i] = safety;
        }
    }

    private bool HasSolidGroundBelow(Vector3 worldPos)
    {
        Transform selfRoot = transform.parent != null ? transform.parent : transform;
        Vector3 rayOrigin = new Vector3(worldPos.x, transform.position.y + 2.2f, worldPos.z);
        int hits = Physics.RaycastNonAlloc(rayOrigin, Vector3.down, _rayBuf, 5.5f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits; i++)
        {
            Collider c = _rayBuf[i].collider;
            if (c == null || c.transform.IsChildOf(selfRoot)) continue;
            if (c.CompareTag("PlayerVehicle") || c.CompareTag("vehicleElement")) continue;
            return true;
        }
        return false;
    }

    private bool HasVoidHazardAt(Vector3 worldPos)
    {
        return EvaluateHazardsAt(worldPos) < 0.15f;
    }

    private float EvaluateHazardsAt(Vector3 worldPos)
    {
        Transform selfRoot = transform.parent != null ? transform.parent : transform;
        int count = Physics.OverlapSphereNonAlloc(worldPos, 1.55f, _overlapBuf, ~0, QueryTriggerInteraction.Collide);
        float safety = 1.0f;
        for (int i = 0; i < count; i++)
        {
            Collider c = _overlapBuf[i];
            if (c == null || c.transform.IsChildOf(selfRoot)) continue;

            if (c.CompareTag("VoidObstacle") || c.CompareTag("Death Zone"))
                return 0.0f;

            if (c.CompareTag("Oil"))
                safety = Mathf.Min(safety, 0.22f);
            else if (c.CompareTag("Painting") || c.CompareTag("Sand"))
                safety = Mathf.Min(safety, 0.35f);
            else if (c.GetComponent<ExplosionScript>() != null)
                safety = Mathf.Min(safety, 0.18f);
        }
        return safety;
    }

    void IAMovement()
    {
        // CPU retains its planner and analog steering. Acceleration is full
        // whenever the planner requests forward or reverse, just like local input.
        float leftStrength = useAnalogAiControl ? Mathf.Clamp01(-aiSteer) : 1f;
        float rightStrength = useAnalogAiControl ? Mathf.Clamp01(aiSteer) : 1f;

        vehicleScript.ApplyMovement(forward, backward, left, right,
            leftStrength, rightStrength);
    }
}