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

    // Stuck detection & lane personality
    private float stuckTimer = 0f;
    private float unstuckReverseTimer = 0f;
    private float laneBiasOffset = 0f;

    // Pre-allocated physics buffers (zero GC per FixedUpdate)
    private readonly Collider[] _overlapBuf = new Collider[24];
    private readonly RaycastHit[] _rayBuf = new RaycastHit[12];
    private readonly float[] _probeSafety = new float[5];

    private int playerNum;

    public bool parsecEnabled = true;
    PlayerVehicleScript.InitialTurbo initialTurbo;

    // Start is called before the first frame update
    void Start()
    {
        itemEvalTimer = 0.4f;
        inputs = GetComponent<PlayerInputs>();
        vehicleScript = GetComponent<PlayerVehicleScript>();
        playersManager = GameObject.FindGameObjectWithTag("PlayersManager").GetComponent<PlayersManager>();
        randomModifierScript = GetComponent<RandomModifierGet>();
        playerNum = transform.parent.GetComponent<PlayerData>().id;

        // Distinct lane bias per CPU slot so bots spread across the road naturally instead of conga-lining
        float[] laneOffsets = { -3.2f, -1.1f, 1.1f, 3.2f };
        laneBiasOffset = laneOffsets[Mathf.Abs(playerNum) % laneOffsets.Length];
    }

    // Update is called once per frame
    void FixedUpdate()
    {
        if (playersManager == null)
        {
            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            if (pmObj != null) playersManager = pmObj.GetComponent<PlayersManager>();
        }

        if (vehicleScript.iaEnabled)
        {
            if (target == null && !SceneManager.GetActiveScene().name.Equals("Current Building Scene"))
            {
                GameObject targetObj = GameObject.Find("Target");
                if (targetObj != null)
                {
                    target = targetObj.transform;
                    cameraNav = targetObj.GetComponent<CameraNavFollowScript>();
                }
            }

            if (!enableMovement && vehicleScript.timerStartRace <= 0)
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

            if (vehicleScript.timerStartRace <= 0)
                IAMovement();
        }
    }

    public void ActivateStartTurbo()
    {
        initialTurbo = (PlayerVehicleScript.InitialTurbo)Random.Range(0, (int)PlayerVehicleScript.InitialTurbo.COUNT);
        Debug.Log("IA turbo: " + initialTurbo);
        vehicleScript.bounceScript.Activate(new Vector3(1, 1, 0));
        vehicleScript.smokeBoostParticlesStart.Play();
    }

    void ParsecInputsDetect()
    {
        forward = inputs.parsecP.forward;
        backward = inputs.parsecP.backward;
        left = inputs.parsecP.left;
        right = inputs.parsecP.right;

        randomModifierScript.IADown = inputs.parsecP.downArrow;
        randomModifierScript.IAUp = inputs.parsecP.upArrow;
        randomModifierScript.IALeft = inputs.parsecP.leftArrow;
        randomModifierScript.IARight = inputs.parsecP.rightArrow;
        randomModifierScript.IAItemTrigger = inputs.parsecP.upArrow || inputs.parsecP.downArrow || inputs.parsecP.leftArrow || inputs.parsecP.rightArrow;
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

        if (playersManager != null)
        {
            for (int i = 0; i < playersManager.numOfPlayers; i++)
            {
                if (i == playerNum) continue;
                Transform rival = playersManager.GetPlayer(i);
                if (rival == null || rival.parent == null || !rival.parent.gameObject.activeSelf) continue;
                PlayerVehicleScript rv = rival.GetComponent<PlayerVehicleScript>();
                if (rv != null && rv.lifes <= 0) continue;

                float dist = Vector3.Distance(transform.position, rival.position);
                if (dist < nearestRivalDist)
                {
                    nearestRivalDist = dist;
                    nearestRival = rival;
                    nearestRivalLocal = transform.InverseTransformPoint(rival.position);
                }

                if (dist <= ShockwaveCalculator.DefaultRadius * 0.88f)
                    rivalsWithinShockwave++;
                if (dist <= GravityChaosEngine.DefaultPullRadius * 0.90f)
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

        // 3. Mode-aware tactical goal selection (Hot Potato vs Crown Rush vs Deathmatch + Item Box / Boost Pad hunting)
        var hotPotato = MotorBrawl.HotPotato.HotPotatoManager.Instance;
        bool inHotPotato = hotPotato != null && hotPotato.IsActive;
        bool isBombHolder = inHotPotato && hotPotato.CurrentHolderId == playerNum;
        bool evadingBombHolder = false;

        var crownRush = MotorBrawl.CrownRush.CrownRushManager.Instance;
        bool inCrownRush = crownRush != null && crownRush.IsActive;
        bool isCrownHolder = inCrownRush && crownRush.CurrentHolderId == playerNum;
        bool huntingCrownHolder = false;
        bool defendingCrown = false;

        bool urgentCatchUp = !MotorBrawl.Derby.DerbyArenaManager.IsDerbyActive && signedAheadOfCamera < -5.5f;

        if (MotorBrawl.Derby.DerbyArenaManager.IsDerbyActive)
        {
            var derby = MotorBrawl.Derby.DerbyArenaManager.Instance;
            Vector3? primaryObj = null;
            bool evadeThreat = false;
            Vector3? threatOrRival = nearestRival != null ? (Vector3?)nearestRival.position : null;

            if (isBombHolder && nearestRival != null)
            {
                primaryObj = nearestRival.position;
            }
            else if (inHotPotato && !isBombHolder)
            {
                Transform holderT = hotPotato.GetBombHolderTransform();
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
                }
                else
                {
                    Transform holderT = crownRush.GetCrownHolderTransform();
                    if (holderT != null)
                    {
                        huntingCrownHolder = true;
                        primaryObj = holderT.position;
                    }
                }
            }

            UpdateCachedPickupTarget(transform.forward);
            Vector3? boxPos = cachedPickupTarget != null ? (Vector3?)cachedPickupTarget.position : null;

            desiredWorldGoal = DerbyArenaEngine.ComputeDerbyAiGoal(
                transform.position,
                derby.ArenaCenter,
                derby.ArenaRadius,
                primaryObj,
                threatOrRival,
                boxPos,
                evadeThreat);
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

        aiSteer = ctrl.Steer;
        aiThrottle = ctrl.Throttle;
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

    private void UpdateCachedPickupTarget(Vector3 roadForward)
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

        Vector3 scanCenter = transform.position + transform.forward * 9f;
        int hitCount = Physics.OverlapSphereNonAlloc(scanCenter, 12f, _overlapBuf, ~0, QueryTriggerInteraction.Collide);

        float bestScore = float.NegativeInfinity;
        for (int i = 0; i < hitCount; i++)
        {
            Collider col = _overlapBuf[i];
            if (col == null) continue;

            bool isBox = wantsBox && col.GetComponent<BoxModifierScript>() != null;
            bool isBoostPad = col.CompareTag("Boost Pad");
            if (!isBox && !isBoostPad) continue;

            Vector3 toItem = col.transform.position - transform.position;
            toItem.y = 0f;
            float dist = toItem.magnitude;
            if (dist < 1.5f || dist > 17f) continue;

            // Must be roughly ahead along the road and within a reachable steering cone
            float alongRoad = Vector3.Dot(toItem / dist, roadForward);
            if (alongRoad < 0.45f) continue;

            Vector3 localItem = transform.InverseTransformPoint(col.transform.position);
            if (localItem.z < 1.5f || Mathf.Abs(localItem.x) > 7.5f) continue;

            // Never detour into a pickup sitting next to or across a void hole!
            if (HasVoidHazardAt(col.transform.position)) continue;

            float score = (isBox ? 16f : 9f) - dist + alongRoad * 4f;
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
        float[] depths = { 0.38f, 0.72f, 1.0f };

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

            for (int r = 0; r < rayHits; r++)
            {
                Collider c = _rayBuf[r].collider;
                if (c == null || c.transform.IsChildOf(transform.parent)) continue;
                if (c.CompareTag("Road") || c.CompareTag("ground")) continue;
                if (c.CompareTag("PlayerVehicle") || c.CompareTag("vehicleElement")) continue;

                float hitFrac = _rayBuf[r].distance / (maxDist * 0.75f);
                safety = Mathf.Min(safety, Mathf.Lerp(0.08f, 0.35f, hitFrac));
            }

            // 2. Check ground existence and void-hole/oil/paint hazards at multiple forward depths
            for (int d = 0; d < depths.Length; d++)
            {
                Vector3 samplePos = transform.position + dir * (maxDist * depths[d]);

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
        Vector3 rayOrigin = new Vector3(worldPos.x, transform.position.y + 2.2f, worldPos.z);
        int hits = Physics.RaycastNonAlloc(rayOrigin, Vector3.down, _rayBuf, 5.5f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits; i++)
        {
            Collider c = _rayBuf[i].collider;
            if (c == null || c.transform.IsChildOf(transform.parent)) continue;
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
        int count = Physics.OverlapSphereNonAlloc(worldPos, 1.55f, _overlapBuf, ~0, QueryTriggerInteraction.Collide);
        float safety = 1.0f;
        for (int i = 0; i < count; i++)
        {
            Collider c = _overlapBuf[i];
            if (c == null || c.transform.IsChildOf(transform.parent)) continue;

            if (c.CompareTag("VoidObstacle") || c.CompareTag("Death Zone"))
                return 0.0f;

            if (c.CompareTag("Oil") || c.CompareTag("Painting") || c.CompareTag("Sand"))
                safety = Mathf.Min(safety, 0.35f);
            else if (c.GetComponent<ExplosionScript>() != null)
                safety = Mathf.Min(safety, 0.18f);
        }
        return safety;
    }

    void IAMovement()
    {
        if (vehicleScript.dash || vehicleScript.dashCollided) return;

        bool disableReverse = (vehicleScript.vehicleMaxSpeed > vehicleScript.savedMaxSpeed);

        if (vehicleScript.speedIncrementEnabled && vehicleScript.savedMaxSpeed < vehicleScript.baseMaxSpeed)
        {
            vehicleScript.savedMaxSpeed += Time.deltaTime * 0.04f;
            if (vehicleScript.refreshMaxSpeed) vehicleScript.vehicleMaxSpeed = vehicleScript.savedMaxSpeed;
        }

        if (vehicleScript.touchingGround)
        {
            if (useAnalogAiControl)
            {
                // Smooth proportional acceleration & steering for smart CPU bots
                if (aiThrottle > 0.05f)
                {
                    if (vehicleScript.vehicleRB.velocity.y <= vehicleScript.vehicleMaxSpeed * 0.5f)
                        vehicleScript.vehicleRB.velocity += transform.forward * (vehicleScript.vehicleAcceleration * aiThrottle);
                }
                else if (aiThrottle < -0.05f && !disableReverse)
                {
                    float revScale = vehicleScript.vehicleRB.velocity.y > -vehicleScript.minDriftSpeed * 0.5f ? 1f : 0.1f;
                    vehicleScript.vehicleRB.velocity += transform.forward * (vehicleScript.vehicleAcceleration * aiThrottle * revScale);
                }

                if (Mathf.Abs(aiSteer) > 0.05f)
                {
                    float torqueDir = aiThrottle < -0.1f ? -aiSteer : aiSteer;
                    vehicleScript.vehicleRB.AddTorque(new Vector3(0f, vehicleScript.vehicleTorque * torqueDir, 0f));
                }
                else
                {
                    // Damp yaw smoothly when aligned so bots track straight without fishtailing
                    Vector3 av = vehicleScript.vehicleRB.angularVelocity;
                    vehicleScript.vehicleRB.angularVelocity = new Vector3(av.x, av.y * 0.45f, av.z);
                }

                // Gently align lateral slide into car heading for crisp cornering grip
                Vector3 vel = vehicleScript.vehicleRB.velocity;
                Vector3 flatVel = new Vector3(vel.x, 0f, vel.z);
                if (flatVel.sqrMagnitude > 1f && aiThrottle > 0.1f)
                {
                    float speed = flatVel.magnitude;
                    Vector3 aligned = Vector3.Lerp(flatVel, transform.forward * speed, Mathf.Clamp01(Time.fixedDeltaTime * 3.8f));
                    vehicleScript.vehicleRB.velocity = new Vector3(aligned.x, vel.y, aligned.z);
                }
            }
            else
            {
                // Original digital control path preserved for Parsec / Online remote guests
                if (forward && !backward)
                {
                    if (vehicleScript.vehicleRB.velocity.y <= vehicleScript.vehicleMaxSpeed / 2)
                        vehicleScript.vehicleRB.velocity += transform.TransformDirection(new Vector3(0, 0, vehicleScript.vehicleAcceleration));

                    if (!right && left)
                        vehicleScript.vehicleRB.AddTorque(new Vector3(0, -vehicleScript.vehicleTorque, 0));
                    else if (right && !left)
                        vehicleScript.vehicleRB.AddTorque(new Vector3(0, vehicleScript.vehicleTorque, 0));
                }
                if (!forward && !backward)
                {
                    if (left)
                        vehicleScript.vehicleRB.AddTorque(new Vector3(0, -vehicleScript.vehicleTorque, 0));
                    else if (right)
                        vehicleScript.vehicleRB.AddTorque(new Vector3(0, vehicleScript.vehicleTorque, 0));
                }
                if (backward && !forward && !disableReverse)
                {
                    if (vehicleScript.vehicleRB.velocity.y > -vehicleScript.minDriftSpeed / 2 && vehicleScript.vehicleRB.velocity.y <= vehicleScript.vehicleMaxSpeed / 2)
                        vehicleScript.vehicleRB.velocity += transform.TransformDirection(new Vector3(0, 0, -vehicleScript.vehicleAcceleration));
                    else if (vehicleScript.vehicleRB.velocity.y <= vehicleScript.vehicleMaxSpeed / 2)
                        vehicleScript.vehicleRB.velocity += transform.TransformDirection(new Vector3(0, 0, -vehicleScript.vehicleAcceleration / 10));

                    if (left && !right)
                        vehicleScript.vehicleRB.AddTorque(new Vector3(0, vehicleScript.vehicleTorque, 0));
                    else if (!left && right)
                        vehicleScript.vehicleRB.AddTorque(new Vector3(0, -vehicleScript.vehicleTorque, 0));
                }
            }

            SpeedRegulation(disableReverse);
            vehicleScript.savedVelocity = vehicleScript.vehicleRB.velocity;
        }
        else
        {
            vehicleScript.FallFunction();
        }

        vehicleScript.VehicleSoundPitchFunction();
    }

    void SpeedRegulation(bool disableReverse)
    {
        if (!left && !right)
            vehicleScript.vehicleRB.angularVelocity = new Vector3(vehicleScript.vehicleRB.angularVelocity.x, 0, vehicleScript.vehicleRB.angularVelocity.z);

        if (vehicleScript.vehicleRB.angularVelocity.y > vehicleScript.vehicleMaxTorque)
        {
            vehicleScript.vehicleRB.angularVelocity = new Vector3(vehicleScript.vehicleRB.angularVelocity.x, vehicleScript.vehicleMaxTorque, vehicleScript.vehicleRB.angularVelocity.z);
        }
        else if (vehicleScript.vehicleRB.angularVelocity.y < -vehicleScript.vehicleMaxTorque)
        {
            vehicleScript.vehicleRB.angularVelocity = new Vector3(vehicleScript.vehicleRB.angularVelocity.x, -vehicleScript.vehicleMaxTorque, vehicleScript.vehicleRB.angularVelocity.z);
        }

        // Clamp horizontal speed smoothly along actual heading (works equally well on 0°, 90°, 180°, 270° turns!)
        Vector3 vel = vehicleScript.vehicleRB.velocity;
        Vector3 flat = new Vector3(vel.x, 0f, vel.z);
        float maxSpd = vehicleScript.vehicleMaxSpeed;
        if (flat.magnitude > maxSpd && maxSpd > 0.1f)
        {
            Vector3 clamped = flat.normalized * maxSpd;
            vehicleScript.vehicleRB.velocity = new Vector3(clamped.x, vel.y, clamped.z);
        }
    }
}
