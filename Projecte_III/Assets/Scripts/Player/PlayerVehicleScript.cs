using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class PlayerVehicleScript : MonoBehaviour
{
    public enum InitialTurbo { STUN = 0, SMALL_TURBO, MID_TURBO, BIG_TURBO, NONE, COUNT };

    internal int playerNum;

    [SerializeField] Vector3 centerOfMass = new Vector3(0.0f, -0.7f, 0.0f);

    [SerializeField] internal int lifes;

    private Material chasisMat;

    internal float timerReversed;
    internal float savedMaxSpeed;
    [HideInInspector] public float savedAngularDrag;

    //internal QuadControlSystem controls;
    internal PlayerInputs inputs;

    public Rigidbody vehicleRB;
    internal float vehicleAcceleration;
    public float vehicleTorque;
    internal float savedVehicleTorque;
    public float vehicleMaxSpeed;

    [Header("Shared speed tuning")]
    [SerializeField, Min(0f)] private float driveAcceleration = 0.75f;
    [SerializeField, Min(0.01f)] private float topSpeedMultiplier = 1.25f;
    private float configuredMaxSpeed;
    private bool hasConfiguredMaxSpeed;
    public float vehicleMaxTorque;
    internal WheelCollider[] wheelCollider;
    private GameObject wheelsModels;
    public bool touchingGround;
    public bool vehicleReversed;
    public float minDriftSpeed;
    [SerializeField] internal float sandVelocityMultiplier;
    [SerializeField] internal float sandAccelerationMultiplier;
    //[HideInInspector] public bool affectedByOil, affectedByPaint;
    //[HideInInspector] public Dictionary<Transform, FloorDecalScript> oilObstacles = new Dictionary<Transform, FloorDecalScript>();
    //[HideInInspector] public Dictionary<Transform, FloorDecalScript> paintObstacles = new Dictionary<Transform, FloorDecalScript>();

    [SerializeField] private GameObject wheelsPivot;

    internal List<Transform> listOfModifiers;
    internal float savedAcceleration;
    [SerializeField] internal Material particleMat;
    [SerializeField] private ParticleSystemRenderer smokeBoostParticles;
    public ParticleSystem smokeBoostParticlesStart;
    public ParticleSystem smokeBoostParticlesMenu;
    [SerializeField] private ParticleSystem stunParticles;
    [SerializeField] private Transform quadChasisShake;
    private float timerShake;
    internal Color defaultColorMat;
    
    //public bool onWater;

    public Vector3 savedVelocity;
    /// <summary>F-139: Exact countdown duration from StartAnimation activation to "DRIVE THEM WILD!" GO beat.</summary>
    public const float CountdownLaunchSeconds = 4.05f;

    internal float timerStartRace;
    [HideInInspector] public bool raceStarted = false;
    private bool startAcceleration;
    private float startTurboTimer = -1;
    private bool _hasCountdownGridAnchor;
    private Vector3 _countdownAnchorPos;
    private Quaternion _countdownAnchorRot = Quaternion.identity;

    public void SetCountdownGridAnchor(Vector3 pos, Quaternion rot)
    {
        _countdownAnchorPos = pos;
        _countdownAnchorRot = rot;
        _hasCountdownGridAnchor = true;
    }

    public void ClearCountdownGridAnchor()
    {
        _hasCountdownGridAnchor = false;
    }

    public readonly MotorBrawl.Core.StartBoostEngine StartBoost = new MotorBrawl.Core.StartBoostEngine();
    private MotorBrawl.Player.RoadStartBoostFeedback _startBoostFeedback;
    public bool IsStartBoostCountdownActive =>
        !raceStarted && timerStartRace > 0f && !iaEnabled && !MotorBrawl.Core.GameModeConfig.IsDerbyArenaMapOnly
        && IsInArenaScene();

    [SerializeField] private AudioClip normalClip;

    private Transform outTransform;
    private Rigidbody outVehicleRB;
    internal float baseMaxSpeed;
    internal bool speedIncrementEnabled, refreshMaxSpeed;
    [HideInInspector]
    public float
        reinitTorqueTimer = -1,
        targetFloorTorque = -1,
        targetCarTorque = -1,
        votesForMaintingFloorTorque = 0;

    public BounceScript bounceScript;

    private VehicleTriggerAndCollisionEvents events;

    internal bool dash = false, dashCollided = false;

    private float _derbyKnockbackStunTimer;
    public float DerbyKnockbackStunRemaining => _derbyKnockbackStunTimer;
    public Vector3 PreCollisionVelocity { get; private set; }

    private float _overturnedElapsed;
    private float _overturnedSelfRightCooldown;
    private bool _wasRockingOverturned;
    private float _externalSpeedMult = 1f;
    private float _externalAccelMult = 1f;
    private float _baseConfiguredSpeed;
    private float _baseConfiguredAccel;
    private bool _hasCapturedBaseDrive;

    // F-271: Race Mode Arcade Thrill (3-tier Drift Mini-Turbo, Slipstream Drafting, Airtime Landing Boost, Turbo Surge)
    private float _raceDriftChargeSec;
    private bool _raceDriftWasActive;
    private float _raceDriftSparkTimer;
    private float _raceTurboTimer;
    private float _raceTurboMult = 1f;
    private float _raceAirtimeSec;
    private bool _raceWasAirborne;
    private float _raceSlipstreamCharge;
    private float _raceSlipstreamSparkTimer;

    public float RaceTurboRemaining => _raceTurboTimer;
    public int RaceDriftChargeTier => MotorBrawl.Core.RaceCircuitEngine.ComputeDriftMiniTurboTier(_raceDriftChargeSec);

    public void TriggerRaceArcadeBoost(
        float speedMultiplier,
        float durationSec,
        string calloutLocKey,
        string calloutFallback,
        Color sparkA,
        Color sparkB)
    {
        if (!MotorBrawl.Core.GameModeConfig.IsRaceMode) return;
        _raceTurboMult = Mathf.Max(_raceTurboMult, Mathf.Clamp(speedMultiplier, 1.08f, 1.65f));
        _raceTurboTimer = Mathf.Max(_raceTurboTimer, Mathf.Clamp(durationSec, 0.35f, 2.5f));

        if (vehicleRB != null && !vehicleRB.isKinematic)
        {
            Vector3 fwd = new Vector3(transform.forward.x, 0f, transform.forward.z);
            if (fwd.sqrMagnitude > 0.001f)
            {
                fwd.Normalize();
                float targetSpd = Mathf.Max(vehicleMaxSpeed * _raceTurboMult, 28f);
                Vector3 v = vehicleRB.velocity;
                Vector3 flat = new Vector3(v.x, 0f, v.z);
                float curSpd = flat.magnitude;
                if (curSpd < targetSpd)
                {
                    Vector3 boosted = Vector3.Lerp(flat, fwd * targetSpd, 0.65f);
                    if (boosted.magnitude < targetSpd * 0.90f) boosted = fwd * (targetSpd * 0.92f);
                    vehicleRB.velocity = new Vector3(boosted.x, v.y, boosted.z);
                }
            }
        }

        MotorBrawl.Derby.DerbyArenaManager.SpawnDerbySparkBurst(
            transform.position - transform.forward * 1.4f + Vector3.up * 0.55f,
            sparkA, sparkB, 18, 12f);

        if (!iaEnabled && AudioManager.Instance != null)
            AudioManager.Instance.Play_SFX("Boost_SFX", Mathf.Clamp(0.95f + (_raceTurboMult - 1f) * 0.7f, 0.9f, 1.4f));

        if (!iaEnabled && !string.IsNullOrEmpty(calloutFallback) && MotorBrawl.Race.RaceCircuitManager.IsRaceActive)
        {
            string label = MotorBrawl.Core.LocalizationManager.Get(calloutLocKey, calloutFallback);
            MotorBrawl.Race.RaceCircuitManager.Instance.ShowActionCallout(playerNum, label, sparkA);
        }
    }

    /// <summary>
    /// F-187: Allows SCRAP mode to lock car driving cleanly when downed or in shop without touching inputs.
    /// </summary>
    public bool ExternalControlLock { get; set; }

    /// <summary>
    /// F-187 (M3): Scales Derby braking & reverse strength (e.g. 0.35x for No Brakes mutator; 1.0x default).
    /// </summary>
    public float ExternalBrakeReverseMult { get; set; } = 1.0f;

    /// <summary>
    /// F-187: Recomputes speed & acceleration from configured baseline so repeated calls (Turbo/Upgrades) never stack.
    /// </summary>
    public void SetExternalDriveMultipliers(float speedMult, float accelMult, float brakeReverseMult = 1.0f)
    {
        float safeSpd = Mathf.Clamp(speedMult, 0.35f, 2.5f);
        float safeAcc = Mathf.Clamp(accelMult, 0.35f, 2.8f);
        ExternalBrakeReverseMult = Mathf.Clamp(brakeReverseMult, 0.20f, 2.0f);
        _externalSpeedMult = safeSpd;
        _externalAccelMult = safeAcc;
        if (!_hasCapturedBaseDrive)
        {
            _baseConfiguredSpeed = baseMaxSpeed > 0.1f ? baseMaxSpeed : savedMaxSpeed;
            _baseConfiguredAccel = vehicleAcceleration > 0.01f ? vehicleAcceleration : 1.0f;
            _hasCapturedBaseDrive = true;
        }
        baseMaxSpeed = _baseConfiguredSpeed * _externalSpeedMult;
        savedMaxSpeed = baseMaxSpeed;
        if (refreshMaxSpeed && !dash)
            vehicleMaxSpeed = savedMaxSpeed;
        vehicleAcceleration = _baseConfiguredAccel * _externalAccelMult;
    }

    // F-185: Tracks active/recent Plunger hook caster so a yanked rival slamming into the shooter
    // in Derby/Toilet Arena never Smash-launches the shooter off the cliff!
    private int _plungerHookedBySlot = -1;
    private float _plungerHookedUntilTime = -10f;

    public void MarkPlungerHookedBy(int shooterSlot, float graceDuration = 0.45f)
    {
        _plungerHookedBySlot = shooterSlot;
        _plungerHookedUntilTime = Time.time + Mathf.Max(0.1f, graceDuration);
    }

    public bool IsRecentlyPlungerHookedBy(int shooterSlot)
    {
        return _plungerHookedBySlot == shooterSlot && Time.time <= _plungerHookedUntilTime;
    }

    public void ClearPlungerHook()
    {
        _plungerHookedBySlot = -1;
        _plungerHookedUntilTime = -10f;
    }

    private float _oilSlipTimer;
    private float _oilSpinDirection = 1f;
    private bool _isPuddleSlip;
    private float _paintSlowTimer;
    private int _paintColorIndex;
    private float _derbyVisualSteerAngle;
    private float _groundCoyoteTimer;
    private float _initialTurboTimer;
    private float _dashCollidedTimer;
    private float _configuredDrag;
    private bool _hasConfiguredDrag;

    public bool IsOilSlipping => _oilSlipTimer > 0f;
    public float OilSlipRemaining => _oilSlipTimer;
    public bool IsPaintCoated => _paintSlowTimer > 0f;
    public float PaintCoatedRemaining => _paintSlowTimer;

    /// <summary>
    /// Temporarily suspends ground steering/grip/speed-clamping during a Smash Bros-style Derby knockback launch
    /// so launched cars carry their full arc across the colosseum instead of getting braked on the next FixedUpdate.
    /// </summary>
    public void ApplyDerbyKnockbackStun(float duration)
    {
        if (duration <= 0f) return;
        _derbyKnockbackStunTimer = Mathf.Max(_derbyKnockbackStunTimer, duration);
        startAcceleration = true;
        if (vehicleRB != null)
            savedVelocity = vehicleRB.velocity;
    }

    public void ClearDerbyKnockbackStun()
    {
        _derbyKnockbackStunTimer = 0f;
    }

    /// <summary>
    /// Triggers unmistakable oil-slick hydroplaning & spinout physics for both human players and AI bots (F-016).
    /// </summary>
    public void ApplyOilSlip(float duration, float forcedSpinDir = 0f)
    {
        if (duration <= 0f) return;
        bool isRace = MotorBrawl.Core.GameModeConfig.IsRaceMode;
        float effectiveDuration = isRace
            ? Mathf.Min(duration * MotorBrawl.Core.RaceCircuitEngine.RaceOilSlipDurationMultiplier, 0.70f)
            : duration;
        bool wasSlipping = _oilSlipTimer > 0f;
        _oilSlipTimer = Mathf.Max(_oilSlipTimer, effectiveDuration);
        _isPuddleSlip = false;

        if (!wasSlipping)
        {
            if (Mathf.Abs(forcedSpinDir) > 0.01f)
            {
                _oilSpinDirection = Mathf.Sign(forcedSpinDir);
            }
            else if (vehicleRB != null && Mathf.Abs(vehicleRB.angularVelocity.y) > 0.35f)
            {
                _oilSpinDirection = Mathf.Sign(vehicleRB.angularVelocity.y);
            }
            else
            {
                _oilSpinDirection = ((playerNum + Time.frameCount) % 2 == 0) ? 1f : -1f;
            }

            if (vehicleRB != null && !vehicleRB.isKinematic)
            {
                bool isDerbyOnly = MotorBrawl.Core.GameModeConfig.IsDerbyArenaMapOnly;
                float spinRate = isRace
                    ? MotorBrawl.Core.RaceCircuitEngine.RaceOilSpinRate
                    : (isDerbyOnly ? 8.2f : 6.2f);
                Vector3 av = vehicleRB.angularVelocity;
                vehicleRB.angularVelocity = new Vector3(av.x, _oilSpinDirection * spinRate, av.z);

                // Sideways hydroplane kick (nerfed in Race Mode so oil causes a brief skid rather than a cliff KO!)
                float sideKick = isRace
                    ? MotorBrawl.Core.RaceCircuitEngine.RaceOilSidewaysKick
                    : (isDerbyOnly ? 5.5f : 3.8f);
                Vector3 sideDir = Vector3.Cross(Vector3.up, transform.forward).normalized;
                vehicleRB.velocity += sideDir * (_oilSpinDirection * sideKick);
            }
        }
    }

    /// <summary>
    /// F-152: Puddle-specific slipping tuned so Road Mode puddles feel smooth and recoverable
    /// (much less abrupt spin & lateral snap) and Arena Mode puddles last a significantly shorter time.
    /// </summary>
    public void ApplyPuddleSlip(float duration, float forcedSpinDir = 0f)
    {
        if (duration <= 0f) return;
        bool isRace = MotorBrawl.Core.GameModeConfig.IsRaceMode;
        bool isDerbyOnly = MotorBrawl.Core.GameModeConfig.IsDerbyArenaMapOnly;
        float effectiveDuration = isRace
            ? Mathf.Min(duration * MotorBrawl.Core.RaceCircuitEngine.RaceOilSlipDurationMultiplier, 0.50f)
            : (isDerbyOnly ? Mathf.Min(duration, 0.65f) : Mathf.Min(duration, 0.75f));

        bool wasSlipping = _oilSlipTimer > 0f;
        _oilSlipTimer = Mathf.Max(_oilSlipTimer, effectiveDuration);
        if (!wasSlipping) _isPuddleSlip = true;

        if (!wasSlipping)
        {
            if (Mathf.Abs(forcedSpinDir) > 0.01f)
                _oilSpinDirection = Mathf.Sign(forcedSpinDir);
            else if (vehicleRB != null && Mathf.Abs(vehicleRB.angularVelocity.y) > 0.35f)
                _oilSpinDirection = Mathf.Sign(vehicleRB.angularVelocity.y);
            else
                _oilSpinDirection = ((playerNum + Time.frameCount) % 2 == 0) ? 1f : -1f;

            if (vehicleRB != null && !vehicleRB.isKinematic)
            {
                float spinRate = isRace
                    ? MotorBrawl.Core.RaceCircuitEngine.RaceOilSpinRate * 0.85f
                    : (isDerbyOnly ? 5.2f : 2.35f);
                Vector3 av = vehicleRB.angularVelocity;
                vehicleRB.angularVelocity = new Vector3(av.x, _oilSpinDirection * spinRate, av.z);

                float sideKick = isRace
                    ? MotorBrawl.Core.RaceCircuitEngine.RaceOilSidewaysKick * 0.85f
                    : (isDerbyOnly ? 3.2f : 1.45f);
                Vector3 sideDir = Vector3.Cross(Vector3.up, transform.forward).normalized;
                vehicleRB.velocity += sideDir * (_oilSpinDirection * sideKick);
            }
        }
    }

    public void TrimPuddleSlipOnExit()
    {
        if (!_isPuddleSlip) return;
        if (MotorBrawl.Core.GameModeConfig.IsDerbyArenaMapOnly)
            _oilSlipTimer = Mathf.Min(_oilSlipTimer, 0.28f);
        else
            _oilSlipTimer = Mathf.Min(_oilSlipTimer, 0.35f);
    }

    /// <summary>
    /// Coats the car in vivid cartoon paint splatters and applies sticky slow/heavy handling (F-016).
    /// </summary>
    public void ApplyPaintEffect(float duration, int colorIndex = 0)
    {
        if (duration <= 0f) return;
        _paintSlowTimer = Mathf.Max(_paintSlowTimer, duration);
        _paintColorIndex = Mathf.Abs(colorIndex) % MotorBrawl.Modifiers.ModifierSplatVisuals.PaintPalette.Length;

        var coat = GetComponent<MotorBrawl.Modifiers.CarPaintCoatEffect>();
        if (coat == null)
            coat = gameObject.AddComponent<MotorBrawl.Modifiers.CarPaintCoatEffect>();
        coat.ApplyCoat(_paintSlowTimer, _paintColorIndex);

        var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
        if (onlineNet != null && onlineNet.IsHost)
        {
            onlineNet.BroadcastItemEvent(new MotorBrawl.Core.OnlineItemEventPacket
            {
                EventType = MotorBrawl.Core.OnlineItemEventType.PaintCoatCar,
                CasterSlot = (byte)Mathf.Clamp(playerNum, 0, 3),
                Origin = transform.position,
                Seed = _paintColorIndex
            });
        }
    }

    private IA iaComponent;
    private AudioSource _engineAudio;
    private bool[] _isFrontWheelCollider;
    private bool[] _isFrontVisualWheel;
    private Transform _cachedWheelsGroup;
    private int _cachedArenaSceneHandle = -1;
    private bool _cachedInArenaScene;

    public bool iaEnabled = false;

    private bool IsInArenaScene()
    {
        Scene active = SceneManager.GetActiveScene();
        if (active.handle != _cachedArenaSceneHandle)
        {
            _cachedArenaSceneHandle = active.handle;
            _cachedInArenaScene = !string.IsNullOrEmpty(active.name) && active.name.Contains("ProceduralMap");
        }
        return _cachedInArenaScene;
    }

    private void Awake()
    {
        PlayerData pd = GetComponentInParent<PlayerData>();
        if (pd != null) playerNum = pd.id;
        _engineAudio = GetComponent<AudioSource>();
    }

    void Start()
    {
        Init();

    }
    public void Init()
    {
        StopAllCoroutines();

        iaComponent = GetComponent<IA>();
        if (iaComponent != null) iaComponent.ResetForNewRound();

        events = GetComponent<VehicleTriggerAndCollisionEvents>();

        if (bounceScript != null) bounceScript.Deactivate();
        if (smokeBoostParticlesStart != null) smokeBoostParticlesStart.Stop();
        if (smokeBoostParticlesMenu != null) smokeBoostParticlesMenu.Stop();
        
        // F-141: Only run AI random start-turbo coroutine for actual AI bots (iaEnabled), never for
        // remote Online human players on Host whose IA component is enabled for parsecP input routing!
        if (iaEnabled && iaComponent != null && iaComponent.enabled && IsInArenaScene())
            StartCoroutine(ActivateIAStartTurbo());
        //Debug.Log("currScene"+SceneManager.GetActiveScene().name);

        speedIncrementEnabled = refreshMaxSpeed = true;

        if (!hasConfiguredHandling)
        {
            configuredTorque = vehicleTorque;
            configuredMaxTorque = vehicleMaxTorque;
            hasConfiguredHandling = true;
        }

        bool isRace = MotorBrawl.Core.GameModeConfig.IsRaceMode;
        bool isDerby = MotorBrawl.Core.GameModeConfig.IsDerbyArena;
        float torqueMult = isRace
            ? MotorBrawl.Core.RaceCircuitEngine.RaceTorqueMultiplier
            : (isDerby ? MotorBrawl.Core.DerbyArenaEngine.DerbyTorqueMultiplier : 1f);
        float maxTorqueMult = isRace
            ? MotorBrawl.Core.RaceCircuitEngine.RaceMaxAngularVelocityMultiplier
            : (isDerby ? MotorBrawl.Core.DerbyArenaEngine.DerbyMaxAngularVelocityMultiplier : 1f);
        float accelMult = isRace
            ? MotorBrawl.Core.RaceCircuitEngine.RaceAccelerationMultiplier
            : (isDerby ? MotorBrawl.Core.DerbyArenaEngine.DerbyAccelerationMultiplier : 1f);
        float speedMult = isRace
            ? MotorBrawl.Core.RaceCircuitEngine.RaceMaxSpeedMultiplier
            : (isDerby ? MotorBrawl.Core.DerbyArenaEngine.DerbyMaxSpeedMultiplier : 1f);

        vehicleTorque = configuredTorque * torqueMult;
        vehicleMaxTorque = configuredMaxTorque * maxTorqueMult;
        savedVehicleTorque = vehicleTorque;
        ExternalControlLock = false;
        ExternalBrakeReverseMult = 1.0f;
        _externalSpeedMult = 1f;
        _externalAccelMult = 1f;
        _hasCapturedBaseDrive = false;

        lifes = 3;
        timerStartRace = CountdownLaunchSeconds + 0.70f;
        raceStarted = false;
        startAcceleration = false;
        startTurboTimer = -1f;
        vehicleReversed = false;
        timerReversed = 0f;
        _overturnedElapsed = 0f;
        _overturnedSelfRightCooldown = 0f;
        _wasRockingOverturned = false;
        dash = false;
        dashCollided = false;
        StartBoost.Reset();
        if (_startBoostFeedback != null) _startBoostFeedback.HideImmediate();
        _oilSlipTimer = 0f;
        _isPuddleSlip = false;
        _paintSlowTimer = 0f;
        _derbyKnockbackStunTimer = 0f;
        _groundCoyoteTimer = 0f;
        _initialTurboTimer = 0f;
        _dashCollidedTimer = 0f;
        _raceDriftChargeSec = 0f;
        _raceDriftWasActive = false;
        _raceDriftSparkTimer = 0f;
        _raceTurboTimer = 0f;
        _raceTurboMult = 1f;
        _raceAirtimeSec = 0f;
        _raceWasAirborne = false;
        _raceSlipstreamCharge = 0f;
        _raceSlipstreamSparkTimer = 0f;
        ClearPlungerHook();
        targetFloorTorque = -1f;
        targetCarTorque = -1f;
        reinitTorqueTimer = -1f;
        votesForMaintingFloorTorque = 0f;
        var existingCoat = GetComponent<MotorBrawl.Modifiers.CarPaintCoatEffect>();
        if (existingCoat != null) existingCoat.ClearCoat();

        //controls = new QuadControlSystem();

        inputs = GetComponent<PlayerInputs>();

        //inputs.SetGameMode(gameMode);

        defaultColorMat = Color.white;
        if (_runtimeOwnedParticleMat != null)
        {
            _runtimeOwnedParticleMat.color = defaultColorMat;
            if (smokeBoostParticles != null)
                smokeBoostParticles.sharedMaterial = _runtimeOwnedParticleMat;
            particleMat = _runtimeOwnedParticleMat;
        }
        else if (particleMat != null)
        {
            Material mat = new Material(particleMat);
            mat.color = defaultColorMat;
            if (smokeBoostParticles != null)
                smokeBoostParticles.sharedMaterial = mat;
            particleMat = mat;
            _runtimeOwnedParticleMat = mat;
        }

        vehicleAcceleration = driveAcceleration * accelMult;

        savedAcceleration = vehicleAcceleration;

        wheelCollider = new WheelCollider[4];
        _isFrontWheelCollider = new bool[4];
        Transform _wheels = transform.Find("Wheels Colliders");
        if (_wheels != null)
        {
            int count = Mathf.Min(wheelCollider.Length, _wheels.childCount);
            for (int i = 0; i < count; i++)
            {
                WheelCollider wc = _wheels.GetChild(i).GetComponent<WheelCollider>();
                wheelCollider[i] = wc;
                if (wc != null)
                {
                    _isFrontWheelCollider[i] = wc.transform.localPosition.z > 0f
                        || wc.name.IndexOf("Front", StringComparison.OrdinalIgnoreCase) >= 0;
                    wc.steerAngle = 0f;
                    wc.motorTorque = 0f;
                    wc.brakeTorque = 0f;
                    WheelFrictionCurve side = wc.sidewaysFriction;
                    side.stiffness = isDerby ? MotorBrawl.Core.DerbyArenaEngine.DerbyWheelSidewaysStiffness : 1f;
                    wc.sidewaysFriction = side;

                    WheelFrictionCurve fwd = wc.forwardFriction;
                    fwd.stiffness = isDerby ? MotorBrawl.Core.DerbyArenaEngine.DerbyWheelForwardStiffness : 1f;
                    wc.forwardFriction = fwd;
                }
            }
            wheelsPivot = _wheels.gameObject;
        }
        _derbyVisualSteerAngle = 0f;

        if (_engineAudio == null) _engineAudio = GetComponent<AudioSource>();
        if (_engineAudio != null) _engineAudio.enabled = false;
        Physics.gravity = new Vector3(0, -9.8f * 2, 0);
        vehicleRB = GetComponent<Rigidbody>();
        if (vehicleRB != null)
            vehicleRB.centerOfMass = centerOfMass;
        // Cache the original configured speed so repeated Init calls do not stack the multiplier.
        if (!hasConfiguredMaxSpeed)
        {
            configuredMaxSpeed = vehicleMaxSpeed;
            hasConfiguredMaxSpeed = true;
        }
        vehicleMaxSpeed = configuredMaxSpeed * topSpeedMultiplier * speedMult;
        baseMaxSpeed = vehicleMaxSpeed;
        savedMaxSpeed = isRace ? baseMaxSpeed : Mathf.Max(0f, baseMaxSpeed - 3f);
        if (vehicleRB != null)
        {
            if (!hasConfiguredAngularDrag)
            {
                configuredAngularDrag = vehicleRB.angularDrag;
                hasConfiguredAngularDrag = true;
            }
            vehicleRB.angularDrag = isDerby ? MotorBrawl.Core.DerbyArenaEngine.DerbyAngularDrag : configuredAngularDrag;
            savedAngularDrag = vehicleRB.angularDrag;
            if (!_hasConfiguredDrag)
            {
                _configuredDrag = vehicleRB.drag;
                _hasConfiguredDrag = true;
            }
            vehicleRB.drag = _configuredDrag;
        }

        if (transform.parent != null && transform.parent.childCount > 1)
            wheelsModels = transform.parent.GetChild(1).gameObject;
        _cachedWheelsGroup = null;
        _isFrontVisualWheel = null;

        //StartCoroutine(ReinitTorqueOverTime());
    }

    bool InmunityCheck()
    {
        return events.inmunity;
    }

    void Update()
    {
        bool hasControlData = inputs != null && inputs.ControlData != null;

        if (wheelsPivot != null && wheelCollider != null && wheelsModels != null && wheelsModels.transform.childCount > 0)
        {
            bool rawWheelGrounded = events != null && InmunityCheck();

            if (timerShake < 10000)
                timerShake += Time.deltaTime;
            else
                timerShake = 0;

            //quadChasisShake.localPosition += new Vector3(0, Mathf.Sin(timerShake * 75) / 400, 0);

            //Here we set the position and rotation from the wheel renderers
            Vector3 wheelPosition;
            Quaternion wheelRotation;

            Transform wheelsGroup = wheelsModels.transform.GetChild(0);
            int wheelCount = Mathf.Min(wheelsPivot.transform.childCount, wheelCollider.Length, wheelsGroup.childCount);
            if (_cachedWheelsGroup != wheelsGroup || _isFrontVisualWheel == null || _isFrontVisualWheel.Length != wheelCount)
            {
                _cachedWheelsGroup = wheelsGroup;
                _isFrontVisualWheel = new bool[wheelCount];
                for (int i = 0; i < wheelCount; i++)
                    _isFrontVisualWheel[i] = wheelsGroup.GetChild(i).name.Contains("Front");
            }

            bool steeringLeft = (hasControlData && inputs.Left) || (iaComponent != null && iaComponent.parsecEnabled && inputs != null && inputs.parsecP.left);
            bool steeringRight = (hasControlData && inputs.Right) || (iaComponent != null && iaComponent.parsecEnabled && inputs != null && inputs.parsecP.right);
            bool isDerbyArena = MotorBrawl.Core.GameModeConfig.IsDerbyArena;

            for (int i = 0; i < wheelCount; i++)
            {
                WheelCollider wc = wheelCollider[i];
                if (wc == null) continue;

                Transform wheel = wheelsGroup.GetChild(i);
                wc.GetWorldPose(out wheelPosition, out wheelRotation);
                if (wc.GetGroundHit(out var touchingGroundV))
                {
                    rawWheelGrounded = true;
                }

                wheel.position = wheelPosition;

                bool isFront = _isFrontVisualWheel[i];
                if (isDerbyArena && isFront)
                {
                    wheel.transform.localRotation = Quaternion.Euler(0f, _derbyVisualSteerAngle, 0f);
                }
                else if (isFront && (steeringRight || steeringLeft))
                {
                    int left = steeringLeft ? 1 : 0;
                    int right = steeringRight ? 1 : 0;
                    Quaternion targetQ = new Quaternion(0, Mathf.Clamp(right, -0.2f, 0.2f) - Mathf.Clamp(left, -0.2f, 0.2f), 0, 1).normalized;
                    wheel.transform.localRotation = Quaternion.Lerp(wheel.transform.localRotation, targetQ, Time.deltaTime * 3);
                }
                else
                    wheel.transform.rotation = wheelRotation;
            }

            // F-221: High-speed Race/Derby WheelCollider micro-bounce protection (coyote grace + short deck raycast)
            // so 32+ m/s triangle seams or curbs never flicker touchingGround=false and dump throttle into FallFunction drag!
            if (rawWheelGrounded)
            {
                touchingGround = true;
                _groundCoyoteTimer = isDerbyArena ? 0.14f : 0f;
            }
            else if (isDerbyArena && vehicleRB != null && !vehicleRB.isKinematic)
            {
                float vy = vehicleRB.velocity.y;
                bool uprightAndNearDeck = transform.up.y > 0.72f && transform.position.y > -0.45f && vy > -5.5f && vy < 4.5f;
                if (uprightAndNearDeck)
                {
                    if (_groundCoyoteTimer > 0f)
                    {
                        _groundCoyoteTimer = Mathf.Max(0f, _groundCoyoteTimer - Time.deltaTime);
                        touchingGround = true;
                    }
                    else if (MotorBrawl.Core.GameModeConfig.IsRaceMode
                        && Physics.Raycast(transform.position + Vector3.up * 0.45f, Vector3.down, out RaycastHit deckHit, 1.55f, ~0, QueryTriggerInteraction.Ignore)
                        && deckHit.transform != transform && !deckHit.transform.IsChildOf(transform))
                    {
                        touchingGround = true;
                        _groundCoyoteTimer = 0.08f;
                    }
                    else
                    {
                        touchingGround = false;
                    }
                }
                else
                {
                    _groundCoyoteTimer = 0f;
                    touchingGround = false;
                }
            }
            else
            {
                _groundCoyoteTimer = 0f;
                touchingGround = false;
            }

            wheelsModels.transform.localPosition = transform.localPosition;
            wheelsModels.transform.localRotation = transform.localRotation;

            if (touchingGround && vehicleRB != null && vehicleRB.constraints != RigidbodyConstraints.None)
                vehicleRB.constraints = RigidbodyConstraints.None;

            //transform.parent.GetChild(2).localPosition = transform.localPosition;
        }

        ReinitTorqueOverTime();
    }

    void FixedUpdate()
    {
        if (vehicleRB != null)
            PreCollisionVelocity = vehicleRB.velocity;

        if (_derbyKnockbackStunTimer > 0f)
            _derbyKnockbackStunTimer = Mathf.Max(0f, _derbyKnockbackStunTimer - Time.fixedDeltaTime);
        if (_oilSlipTimer > 0f)
        {
            _oilSlipTimer = Mathf.Max(0f, _oilSlipTimer - Time.fixedDeltaTime);
            if (_oilSlipTimer <= 0f) _isPuddleSlip = false;
        }
        if (_paintSlowTimer > 0f)
            _paintSlowTimer = Mathf.Max(0f, _paintSlowTimer - Time.fixedDeltaTime);

        // F-221: Deterministic initial-turbo / overheat timer (never leaks or overlaps coroutines!)
        if (_initialTurboTimer > 0f)
        {
            _initialTurboTimer -= Time.fixedDeltaTime;
            if (_initialTurboTimer <= 0f)
            {
                _initialTurboTimer = 0f;
                refreshMaxSpeed = true;
                vehicleMaxSpeed = savedMaxSpeed;
                if (bounceScript != null) bounceScript.Deactivate();
            }
        }

        // F-221: Self-heal dashCollided & Race Mode speed/accel/drag floors so no legacy trigger/coroutine can permanently slow a car!
        if (dashCollided)
        {
            _dashCollidedTimer += Time.fixedDeltaTime;
            float maxDashLock = MotorBrawl.Core.GameModeConfig.IsRaceMode ? 0.24f : 1.05f;
            if (_dashCollidedTimer >= maxDashLock)
            {
                dashCollided = false;
                _dashCollidedTimer = 0f;
            }
        }
        else
        {
            _dashCollidedTimer = 0f;
        }

        if (MotorBrawl.Core.GameModeConfig.IsRaceMode && _initialTurboTimer <= 0f && savedMaxSpeed > 1f)
        {
            if (vehicleMaxSpeed < savedMaxSpeed - 0.01f)
                vehicleMaxSpeed = savedMaxSpeed;
            if (vehicleAcceleration < savedAcceleration - 0.001f)
                vehicleAcceleration = savedAcceleration;
            if (!dash && _hasConfiguredDrag && vehicleRB != null && vehicleRB.drag > _configuredDrag + 0.05f)
                vehicleRB.drag = _configuredDrag;
        }

        if (MotorBrawl.Derby.DerbyArenaManager.IsCarBeingFlushed(transform))
            return;

        //------Movement------
        bool inArenaSceneNow = IsInArenaScene();
        if (!inArenaSceneNow)
        {
            if (_startBoostFeedback != null) _startBoostFeedback.HideImmediate();
            return;
        }

        bool isParsec = iaComponent != null && iaComponent.parsecEnabled;
        if (raceStarted && !iaEnabled && !isParsec)
        {
            vehicleMovement();
            if (!startAcceleration && !dash && _derbyKnockbackStunTimer <= 0f)
            {
                if (vehicleRB != null && !vehicleRB.isKinematic)
                    vehicleRB.velocity = Vector3.zero;
                if (inputs != null && (inputs.Forward || inputs.Backward))
                    startAcceleration = true;
            }
        }
        else if (!raceStarted && timerStartRace <= 0)
        {
            bool inArenaScene = inArenaSceneNow;
            raceStarted = true;
            _hasCountdownGridAnchor = false;
            if (inArenaScene && !MotorBrawl.Core.GameModeConfig.IsDerbyArenaMapOnly && !iaEnabled)
            {
                if (smokeBoostParticlesStart != null) smokeBoostParticlesStart.Stop();
                if (bounceScript != null) bounceScript.Deactivate();

                MotorBrawl.Core.StartBoostResult boostRes = StartBoost.EvaluateLaunch();
                if (_startBoostFeedback == null)
                    _startBoostFeedback = GetComponent<MotorBrawl.Player.RoadStartBoostFeedback>()
                        ?? gameObject.AddComponent<MotorBrawl.Player.RoadStartBoostFeedback>();
                _startBoostFeedback.ShowLaunchResult(boostRes);

                var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
                if (onlineNet != null && onlineNet.IsHost && boostRes != MotorBrawl.Core.StartBoostResult.None)
                {
                    onlineNet.BroadcastItemEvent(new MotorBrawl.Core.OnlineItemEventPacket
                    {
                        EventType = MotorBrawl.Core.OnlineItemEventType.StartBoostLaunch,
                        CasterSlot = (byte)Mathf.Clamp(playerNum, 0, 3),
                        Origin = transform.position,
                        Seed = (int)boostRes
                    });
                }

                Vector3 launchFwd = new Vector3(transform.forward.x, 0f, transform.forward.z);
                if (launchFwd.sqrMagnitude < 0.001f) launchFwd = Vector3.forward;
                launchFwd.Normalize();

                switch (boostRes)
                {
                    case MotorBrawl.Core.StartBoostResult.BigTurbo:
                        SetInitialTurbo(InitialTurbo.BIG_TURBO);
                        if (vehicleRB != null && !vehicleRB.isKinematic)
                            vehicleRB.velocity = new Vector3(launchFwd.x * 22f, vehicleRB.velocity.y, launchFwd.z * 22f);
                        startAcceleration = true;
                        break;
                    case MotorBrawl.Core.StartBoostResult.SmallTurbo:
                        SetInitialTurbo(InitialTurbo.MID_TURBO);
                        if (vehicleRB != null && !vehicleRB.isKinematic)
                            vehicleRB.velocity = new Vector3(launchFwd.x * 14f, vehicleRB.velocity.y, launchFwd.z * 14f);
                        startAcceleration = true;
                        break;
                    case MotorBrawl.Core.StartBoostResult.OverheatStall:
                        SetInitialTurbo(InitialTurbo.STUN);
                        break;
                    default:
                        if (inputs != null && (inputs.Forward || inputs.Backward))
                            startAcceleration = true;
                        break;
                }
            }
            else if (startTurboTimer > 0)
            {
                startTurboTimer = -1;
                if (smokeBoostParticlesStart != null) smokeBoostParticlesStart.Stop();
            }
        }
        else if (!raceStarted)
        {
            bool canTickCountdown = touchingGround || MotorBrawl.Race.RaceCircuitManager.IsRaceActive || _hasCountdownGridAnchor;
            if (canTickCountdown)
                timerStartRace -= Time.fixedDeltaTime;

            var onlineNetCountdown = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
            bool isOnlineClientCountdown = onlineNetCountdown != null && onlineNetCountdown.IsOnlineSessionActive && onlineNetCountdown.IsClientOnly;

            if (vehicleRB != null && !vehicleRB.isKinematic)
            {
                vehicleRB.angularVelocity = Vector3.zero;
                if (touchingGround && vehicleRB.velocity.y > -20f)
                    vehicleRB.velocity = Vector3.zero;
                else
                    vehicleRB.velocity = new Vector3(0f, Mathf.Min(0f, vehicleRB.velocity.y), 0f);

                // F-177: Hold exact horizontal grid lane & upright spawn heading during 3-2-1 countdown
                // so suspension settling, neighbor touches, or multi-round reloads can NEVER push or twist a car off-grid!
                // If an external system/test intentionally teleports the car far away or off a cliff, release the anchor cleanly.
                if (_hasCountdownGridAnchor && !isOnlineClientCountdown)
                {
                    float dxA = vehicleRB.position.x - _countdownAnchorPos.x;
                    float dzA = vehicleRB.position.z - _countdownAnchorPos.z;
                    bool stillNearGrid = (dxA * dxA + dzA * dzA) <= 16f
                        && vehicleRB.position.y > -4.0f
                        && vehicleRB.velocity.y > -20f;
                    if (!stillNearGrid)
                    {
                        _hasCountdownGridAnchor = false;
                    }
                    else
                    {
                        float holdY = Mathf.Clamp(vehicleRB.position.y, _countdownAnchorPos.y - 1.5f, _countdownAnchorPos.y + 0.5f);
                        Vector3 lockedPos = new Vector3(_countdownAnchorPos.x, holdY, _countdownAnchorPos.z);
                        if ((vehicleRB.position - lockedPos).sqrMagnitude > 0.0004f || Quaternion.Angle(vehicleRB.rotation, _countdownAnchorRot) > 0.25f)
                        {
                            vehicleRB.position = lockedPos;
                            vehicleRB.rotation = _countdownAnchorRot;
                            transform.position = lockedPos;
                            transform.rotation = _countdownAnchorRot;
                        }
                    }
                }
            }

            // F-032 / F-035: Road Mode Mario-Kart-style 3-2-1 countdown engine-heat start turbo + live feedback gauge
            // Strictly active in ProceduralMapSceneTest only (never in Current Building Scene / Player Selector lobby!)
            bool inArenaScene = inArenaSceneNow;
            if (!inArenaScene)
            {
                if (_startBoostFeedback != null) _startBoostFeedback.HideImmediate();
            }
            else if (!MotorBrawl.Core.GameModeConfig.IsDerbyArenaMapOnly && !iaEnabled)
            {
                bool holdingGas = inputs != null && (inputs.Forward || inputs.parsecP.forward);
                StartBoost.Step(holdingGas, Time.fixedDeltaTime);

                if (holdingGas && startTurboTimer <= 0)
                {
                    startTurboTimer = Time.timeSinceLevelLoad;
                    if (bounceScript != null) bounceScript.Activate(new Vector3(1, 1, 0));
                    if (smokeBoostParticlesStart != null && !smokeBoostParticlesStart.isPlaying)
                        smokeBoostParticlesStart.Play();
                }
                else if (!holdingGas && startTurboTimer > 0)
                {
                    startTurboTimer = -1;
                    if (bounceScript != null) bounceScript.Deactivate();
                    if (smokeBoostParticlesStart != null && smokeBoostParticlesStart.isPlaying)
                        smokeBoostParticlesStart.Stop();
                }

                if (_startBoostFeedback == null)
                    _startBoostFeedback = GetComponent<MotorBrawl.Player.RoadStartBoostFeedback>()
                        ?? gameObject.AddComponent<MotorBrawl.Player.RoadStartBoostFeedback>();
                _startBoostFeedback.UpdateCountdownGauge(
                    StartBoost.Heat, StartBoost.CurrentZone, StartBoost.IsRevving, smokeBoostParticlesStart);
            }
        }

        //ReinitTorqueOverTime();
        // F-199: Physics rock-to-roll self-righting for Race Mode and all Derby arenas
        // (Derby, Toilet, Falling Platforms; SCRAP runs its own in ScrapPlayerBinding).
        if (raceStarted
            && MotorBrawl.Core.GameModeConfig.IsDerbyArena
            && !MotorBrawl.Core.GameModeConfig.IsScrapMode)
        {
            TickOverturnedRockToRoll(Time.fixedDeltaTime);
        }
    }

    /// <summary>
    /// F-199: Physics-driven rock-to-roll overturned recovery across Race Mode and all Derby arenas.
    /// Moving/steering while flipped rocks and rolls the car physically back onto its wheels,
    /// damps landing roll spin, and includes a wedged/untouched in-place safety hop.
    /// </summary>
    public void TickOverturnedRockToRoll(float fixedDt)
    {
        if (_overturnedSelfRightCooldown > 0f)
            _overturnedSelfRightCooldown = Mathf.Max(0f, _overturnedSelfRightCooldown - fixedDt);

        if (ExternalControlLock || vehicleRB == null || vehicleRB.isKinematic
            || MotorBrawl.Derby.DerbyArenaManager.IsCarBeingFlushed(transform)
            || transform.position.y <= MotorBrawl.Core.DerbyArenaEngine.FallDeathHeightY + 2.0f)
        {
            _overturnedElapsed = 0f;
            _wasRockingOverturned = false;
            return;
        }

        float upDot = Vector3.Dot(transform.up, Vector3.up);
        float absVertSpeed = Mathf.Abs(vehicleRB.velocity.y);

        if (upDot >= 0.72f)
        {
            if (_wasRockingOverturned)
            {
                Vector3 ang = vehicleRB.angularVelocity;
                vehicleRB.angularVelocity = new Vector3(ang.x * 0.25f, ang.y * 0.7f, ang.z * 0.25f);
                _wasRockingOverturned = false;
            }
            _overturnedElapsed = Mathf.Max(0f, _overturnedElapsed - fixedDt * 3f);
            return;
        }

        bool stuckTilted = upDot < MotorBrawl.Core.ScrapCombatMath.SelfRightTiltDotThreshold
            && (!touchingGround || upDot < MotorBrawl.Core.ScrapCombatMath.SelfRightSevereTiltDotThreshold)
            && absVertSpeed <= MotorBrawl.Core.ScrapCombatMath.SelfRightMaxVerticalSpeed;
        if (!stuckTilted)
        {
            _overturnedElapsed = Mathf.Max(0f, _overturnedElapsed - fixedDt * 2f);
            return;
        }

        _overturnedElapsed += fixedDt;

        float steerInput = 0f;
        bool throttleOrDrift = false;
        if (iaEnabled)
        {
            throttleOrDrift = true;
        }
        else if (inputs != null)
        {
            bool steerL = inputs.Left || inputs.parsecP.left;
            bool steerR = inputs.Right || inputs.parsecP.right;
            if (steerR) steerInput += 1f;
            if (steerL) steerInput -= 1f;
            throttleOrDrift = inputs.Forward || inputs.Backward || inputs.Drift
                || inputs.parsecP.forward || inputs.parsecP.backward || inputs.parsecP.drift;
        }

        bool hasActiveInput = Mathf.Abs(steerInput) > 0.05f || throttleOrDrift;
        if (hasActiveInput)
        {
            if (MotorBrawl.Core.ScrapCombatMath.ComputeOverturnedRollAssist(
                transform.forward, transform.up, transform.right,
                steerInput, throttleOrDrift, fixedDt,
                out Vector3 angDelta, out float upAssist))
            {
                vehicleRB.WakeUp();
                Vector3 nextAng = vehicleRB.angularVelocity + angDelta;
                float mag = nextAng.magnitude;
                if (mag > MotorBrawl.Core.ScrapCombatMath.RockRollMaxAngularSpeed)
                    nextAng = nextAng * (MotorBrawl.Core.ScrapCombatMath.RockRollMaxAngularSpeed / mag);
                vehicleRB.angularVelocity = nextAng;

                if (vehicleRB.velocity.y < 1.8f)
                    vehicleRB.velocity = new Vector3(vehicleRB.velocity.x, vehicleRB.velocity.y + upAssist, vehicleRB.velocity.z);
                _wasRockingOverturned = true;
            }
        }

        if (_overturnedSelfRightCooldown <= 0f
            && MotorBrawl.Core.ScrapCombatMath.ShouldTriggerSelfRight(upDot, touchingGround, absVertSpeed, _overturnedElapsed, hasActiveInput))
        {
            RightVehicleInPlaceNow();
        }
    }

    private void RightVehicleInPlaceNow()
    {
        Vector3 flatFwd = new Vector3(transform.forward.x, 0f, transform.forward.z);
        float yaw = flatFwd.sqrMagnitude > 0.01f
            ? Mathf.Atan2(flatFwd.x, flatFwd.z) * Mathf.Rad2Deg
            : transform.eulerAngles.y;
        Quaternion uprightRot = Quaternion.Euler(0f, yaw, 0f);
        Vector3 liftedPos = new Vector3(transform.position.x, transform.position.y + 0.45f, transform.position.z);

        transform.position = liftedPos;
        transform.rotation = uprightRot;
        if (vehicleRB != null && !vehicleRB.isKinematic)
        {
            vehicleRB.constraints = RigidbodyConstraints.None;
            vehicleRB.position = liftedPos;
            vehicleRB.rotation = uprightRot;
            vehicleRB.angularVelocity = Vector3.zero;
            vehicleRB.velocity = new Vector3(vehicleRB.velocity.x * 0.25f, 3.8f, vehicleRB.velocity.z * 0.25f);
        }
        if (transform.parent != null && transform.parent.childCount > 1)
        {
            Transform wheels = transform.parent.GetChild(1);
            wheels.localPosition = transform.localPosition;
            wheels.localRotation = transform.localRotation;
        }

        ClearDerbyKnockbackStun();
        vehicleReversed = false;
        timerReversed = 0f;
        _overturnedElapsed = 0f;
        _wasRockingOverturned = false;
        _overturnedSelfRightCooldown = 0.65f;
        Physics.SyncTransforms();

        if (AudioManager.Instance != null)
            AudioManager.Instance.Play_SFX("JumpSpring_SFX", 1.45f);
    }

    // Local player input uses the same physics as CPU and remote input.
    void vehicleMovement()
    {
        if (inputs == null) return;
        if (MotorBrawl.Core.GameModeConfig.IsDerbyArena)
        {
            // F-040: Use true analog steer strengths on gamepad (and crisp 1.0 on keyboard) instead of legacy forward+backward.
            float leftStr = inputs.Left ? Mathf.Max(inputs.SteerLeftStrength, 0.25f) : 0f;
            float rightStr = inputs.Right ? Mathf.Max(inputs.SteerRightStrength, 0.25f) : 0f;
            ApplyMovement(inputs.Forward, inputs.Backward, inputs.Left, inputs.Right, leftStr, rightStr);
            return;
        }
        ApplyMovement(inputs.Forward, inputs.Backward, inputs.Left, inputs.Right,
            inputs.LeftFloat, inputs.RightFloat);
    }

    internal void ApplyMovement(bool forward, bool backward, bool left, bool right,
        float leftStrength, float rightStrength)
    {
        if (ExternalControlLock || dash || dashCollided || _derbyKnockbackStunTimer > 0f) return;
        if (vehicleRB == null || vehicleRB.isKinematic || MotorBrawl.Derby.DerbyArenaManager.IsCarBeingFlushed(transform))
            return;

        bool disableReverse = (vehicleMaxSpeed > savedMaxSpeed);

        if(speedIncrementEnabled && savedMaxSpeed < baseMaxSpeed)
        {
            savedMaxSpeed = Mathf.Min(savedMaxSpeed + Time.fixedDeltaTime * 0.04f, baseMaxSpeed);
            if(refreshMaxSpeed) vehicleMaxSpeed = savedMaxSpeed;
        }

        if (touchingGround)
        {
            // Unit horizontal heading vector guarantees identical acceleration in every 360-degree direction
            Vector3 forwardHoriz = new Vector3(transform.forward.x, 0f, transform.forward.z);
            if (forwardHoriz.sqrMagnitude > 0.0001f) forwardHoriz.Normalize();
            else forwardHoriz = Vector3.forward;

            bool slippingOnOil = _oilSlipTimer > 0f;
            bool softRoadPuddle = slippingOnOil && _isPuddleSlip && !MotorBrawl.Core.GameModeConfig.IsDerbyArena;
            bool coatedInPaint = _paintSlowTimer > 0f;
            float oilAccel = MotorBrawl.Core.GameModeConfig.IsRaceMode
                ? MotorBrawl.Core.RaceCircuitEngine.RaceOilAccelScale
                : (softRoadPuddle ? 0.66f : 0.30f);
            float accelScale = slippingOnOil ? oilAccel : (coatedInPaint ? 0.68f : 1.0f);
            float activeTorque = slippingOnOil
                ? (softRoadPuddle ? savedVehicleTorque * 1.06f : savedVehicleTorque * 1.45f)
                : (coatedInPaint ? savedVehicleTorque * 0.50f : vehicleTorque);

            //Main Movement Keys______________________________________________________________________________________________________________________
            if (MotorBrawl.Core.GameModeConfig.IsDerbyArena)
            {
                ApplyDerbyGroundedDriving(forward, backward, left, right, leftStrength, rightStrength,
                    forwardHoriz, slippingOnOil, coatedInPaint, accelScale);
            }
            else
            {
            //Forward
            if (forward && !backward)
            {
                if (vehicleRB.velocity.y <= vehicleMaxSpeed / 2)
                    vehicleRB.velocity += forwardHoriz * (vehicleAcceleration * accelScale);

                if (!right && left)
                    vehicleRB.AddTorque(new Vector3(0, -activeTorque * leftStrength, 0));
                else if (right && !left)
                    vehicleRB.AddTorque(new Vector3(0, activeTorque * rightStrength, 0));

                // Gently redirect lateral slide along current car heading so turning maintains consistent speed.
                // When slipping on oil, drop lateral grip to near zero so cars hydroplane uncontrollably!
                Vector3 v = vehicleRB.velocity;
                Vector3 flatV = new Vector3(v.x, 0f, v.z);
                if (flatV.sqrMagnitude > 0.5f)
                {
                    float spd = flatV.magnitude;
                    float gripRate = slippingOnOil
                        ? (softRoadPuddle ? 2.45f : 0.16f)
                        : MotorBrawl.Core.DerbyArenaEngine.RoadLateralGripRate;
                    Vector3 aligned = Vector3.Lerp(flatV, forwardHoriz * spd, Mathf.Clamp01(Time.fixedDeltaTime * gripRate));
                    vehicleRB.velocity = new Vector3(aligned.x, v.y, aligned.z);
                }
            }
            //Left Or Right
            if (!forward && !backward)
            {
                //Left
                if (left)
                    vehicleRB.AddTorque(new Vector3(0, -activeTorque /** leftStrength*/, 0));
                //Right
                else if (right)
                    vehicleRB.AddTorque(new Vector3(0, activeTorque /** rightStrength*/, 0));
            }

            //Backwards
            if (backward && !forward && !disableReverse)
            {
                if (vehicleRB.velocity.y > -minDriftSpeed / 2 && vehicleRB.velocity.y <= vehicleMaxSpeed / 2)
                    vehicleRB.velocity -= forwardHoriz * (vehicleAcceleration * accelScale);
                else if (vehicleRB.velocity.y <= vehicleMaxSpeed / 2)
                    vehicleRB.velocity -= forwardHoriz * ((vehicleAcceleration * accelScale) / 10f);

                if (left && !right)
                    vehicleRB.AddTorque(new Vector3(0, activeTorque * leftStrength, 0));
                else if (!left && right)
                    vehicleRB.AddTorque(new Vector3(0, -activeTorque * rightStrength, 0));
            }
            }

            // Continuous oil spinout yaw drive (F-059: heavily nerfed in Race Mode so racers can counter-steer & recover!)
            if (slippingOnOil)
            {
                bool isRace = MotorBrawl.Core.GameModeConfig.IsRaceMode;
                bool isDerbyOnly = MotorBrawl.Core.GameModeConfig.IsDerbyArenaMapOnly;
                float targetSpin = _oilSpinDirection * (isRace ? MotorBrawl.Core.RaceCircuitEngine.RaceOilSpinRate : (isDerbyOnly ? 7.8f : 5.8f));
                float blendRate = isRace ? 2.4f : 5.5f;
                Vector3 av = vehicleRB.angularVelocity;
                float blendedYaw = Mathf.Lerp(av.y, targetSpin, Mathf.Clamp01(Time.fixedDeltaTime * blendRate));
                vehicleRB.angularVelocity = new Vector3(av.x, blendedYaw, av.z);
            }
            //Main Movements Keys______________________________________________________________________________________________________________________

            //Speed Regulation Function
            SpeedRegulation(left, right);

            // Subtle rim-grip assist on the outer Derby danger stripe when driving normally (NOT stunned, oil-slipping, or on square Falling Platforms!)
            // so normal cornering never accidentally slides off the edge, while Smash hits still ring-out cleanly (F-017).
            if (MotorBrawl.Derby.DerbyArenaManager.IsDerbyActive
                && !MotorBrawl.Derby.DerbyArenaManager.IsFallingPlatformsActive
                && !MotorBrawl.Core.GameModeConfig.IsRooftopArena
                && !slippingOnOil
                && _derbyKnockbackStunTimer <= 0f)
            {
                Vector3 posXZ = new Vector3(transform.position.x, 0f, transform.position.z);
                float dist = posXZ.magnitude;
                if (dist > MotorBrawl.Core.DerbyArenaEngine.EdgeWarningInnerRadius - 0.5f &&
                    dist < MotorBrawl.Core.DerbyArenaEngine.DefaultArenaRadius)
                {
                    Vector3 outward = posXZ / dist;
                    Vector3 vel = vehicleRB.velocity;
                    float outwardSpeed = vel.x * outward.x + vel.z * outward.z;
                    if (outwardSpeed > 7.5f)
                    {
                        float excess = outwardSpeed - 7.5f;
                        float damp = Mathf.Min(excess, excess * Mathf.Clamp01(Time.fixedDeltaTime * 7.5f));
                        vehicleRB.velocity = new Vector3(vel.x - outward.x * damp, vel.y, vel.z - outward.z * damp);
                    }
                }
            }

            savedVelocity = vehicleRB.velocity;
        }
        else
        {
            //Fall Function
            FallFunction();
        }
        //Vehicle sound pitch function
        VehicleSoundPitchFunction();
    }

    /// <summary>
    /// F-040: Responsive arcade steering & driving for Derby Mode only (Road Mode remains untouched).
    /// Drives real front WheelCollider steer angles, smooth target yaw velocity with instant counter-damping,
    /// brake-before-reverse handling, and full lateral grip alignment while accelerating, coasting, braking, or reversing.
    /// </summary>
    private void ApplyDerbyGroundedDriving(
        bool forward, bool backward, bool left, bool right,
        float leftStrength, float rightStrength,
        Vector3 forwardHoriz, bool slippingOnOil, bool coatedInPaint, float accelScale)
    {
        Vector3 v = vehicleRB.velocity;
        Vector3 flatV = new Vector3(v.x, 0f, v.z);
        float forwardDot = Vector3.Dot(flatV, forwardHoriz);

        float lMag = left ? Mathf.Clamp01(leftStrength > 0.01f ? leftStrength : 1f) : 0f;
        float rMag = right ? Mathf.Clamp01(rightStrength > 0.01f ? rightStrength : 1f) : 0f;
        float rawSteer = Mathf.Clamp(rMag - lMag, -1f, 1f);

        bool isRaceMode = MotorBrawl.Core.GameModeConfig.IsRaceMode;
        float raceCatchUpMult = (isRaceMode && MotorBrawl.Race.RaceCircuitManager.IsRaceActive)
            ? MotorBrawl.Race.RaceCircuitManager.Instance.GetCatchUpSpeedMultiplier(playerNum)
            : 1f;
        float finalLapMult = (isRaceMode && MotorBrawl.Race.RaceCircuitManager.IsRaceActive
            && MotorBrawl.Race.RaceCircuitManager.Instance.IsFinalLapFeverActive)
            ? MotorBrawl.Core.RaceCircuitEngine.FinalLapFeverSpeedMult
            : 1f;

        // F-271: Tick active Race Turbo surge, Airtime Landing Boost, 3-Tier Drift Mini-Turbo & Slipstream!
        bool raceDriftingNow = false;
        if (isRaceMode && raceStarted)
        {
            float fdt = Time.fixedDeltaTime;
            if (_raceTurboTimer > 0f)
            {
                _raceTurboTimer = Mathf.Max(0f, _raceTurboTimer - fdt);
                if (_raceTurboTimer <= 0f) _raceTurboMult = 1f;
            }

            if (_raceWasAirborne)
            {
                _raceWasAirborne = false;
                if (_raceAirtimeSec >= MotorBrawl.Core.RaceCircuitEngine.AirtimeMinSec)
                {
                    TriggerRaceArcadeBoost(
                        MotorBrawl.Core.RaceCircuitEngine.AirtimeBoostMult,
                        MotorBrawl.Core.RaceCircuitEngine.AirtimeBoostDuration,
                        "race.callout.airtime", "AIRTIME BOOST!",
                        MotorBrawl.Visuals.CartoonUITheme.SunGold, new Color(0.14f, 0.96f, 1.0f, 1f));
                }
                _raceAirtimeSec = 0f;
            }

            bool driftHeld = !iaEnabled && inputs != null && (inputs.Drift || inputs.parsecP.drift);
            bool onSlippery = MotorBrawl.Race.RaceObstacleCourseBehaviour.IsPointOnSlipperyHazard(transform.position, out _)
                || MotorBrawl.Core.GameModeConfig.IsSnowRaceMap
                || MotorBrawl.Race.RaceCircuitManager.IsPointOnCreativeRaceIce(transform.position);
            raceDriftingNow = driftHeld && forward && !backward && !slippingOnOil
                && flatV.magnitude >= 9.5f && Mathf.Abs(rawSteer) >= 0.18f;

            if (raceDriftingNow)
            {
                _raceDriftWasActive = true;
                _raceDriftChargeSec += fdt * (onSlippery ? 1.65f : 1.0f);
                int tier = MotorBrawl.Core.RaceCircuitEngine.ComputeDriftMiniTurboTier(_raceDriftChargeSec);
                _raceDriftSparkTimer -= fdt;
                if (tier >= 1 && _raceDriftSparkTimer <= 0f)
                {
                    _raceDriftSparkTimer = 0.11f;
                    Color sA = tier == 3 ? new Color(1.0f, 0.22f, 0.82f, 1f) : (tier == 2 ? MotorBrawl.Visuals.CartoonUITheme.HotOrange : new Color(0.14f, 0.96f, 1.0f, 1f));
                    Color sB = tier == 3 ? MotorBrawl.Visuals.CartoonUITheme.SunGold : Color.white;
                    MotorBrawl.Derby.DerbyArenaManager.SpawnDerbySparkBurst(
                        transform.position - forwardHoriz * 1.4f + Vector3.up * 0.35f, sA, sB, 8 + tier * 3, 8.5f);
                }
            }
            else if (_raceDriftWasActive)
            {
                int tier = MotorBrawl.Core.RaceCircuitEngine.ComputeDriftMiniTurboTier(_raceDriftChargeSec);
                _raceDriftWasActive = false;
                _raceDriftChargeSec = 0f;
                if (tier >= 1)
                {
                    MotorBrawl.Core.RaceCircuitEngine.GetDriftTurboBurst(tier, out float mult, out float dur);
                    string key = tier == 3 ? "race.callout.ultra_turbo" : (tier == 2 ? "race.callout.super_turbo" : "race.callout.mini_turbo");
                    string fb = tier == 3 ? "ULTRA TURBO!!!" : (tier == 2 ? "SUPER TURBO!!" : "MINI TURBO!");
                    Color cA = tier == 3 ? new Color(1.0f, 0.22f, 0.82f, 1f) : (tier == 2 ? MotorBrawl.Visuals.CartoonUITheme.HotOrange : new Color(0.14f, 0.96f, 1.0f, 1f));
                    TriggerRaceArcadeBoost(mult, dur, key, fb, cA, MotorBrawl.Visuals.CartoonUITheme.SunGold);
                }
            }

            // Slipstream Drafting behind a rival car ahead
            if (!iaEnabled && forward && flatV.magnitude >= 12f
                && MotorBrawl.Race.RaceCircuitManager.IsRaceActive
                && MotorBrawl.Race.RaceCircuitManager.Instance.IsCarDraftingRival(playerNum, transform.position, forwardHoriz))
            {
                _raceSlipstreamCharge += fdt;
                _raceSlipstreamSparkTimer -= fdt;
                if (_raceSlipstreamSparkTimer <= 0f)
                {
                    _raceSlipstreamSparkTimer = 0.14f;
                    MotorBrawl.Derby.DerbyArenaManager.SpawnDerbySparkBurst(
                        transform.position + forwardHoriz * 1.1f + Vector3.up * 0.9f,
                        new Color(0.24f, 0.94f, 1.0f, 1f), Color.white, 6, 7f);
                }
                if (_raceSlipstreamCharge >= MotorBrawl.Core.RaceCircuitEngine.SlipstreamChargeSec)
                {
                    _raceSlipstreamCharge = 0f;
                    TriggerRaceArcadeBoost(
                        MotorBrawl.Core.RaceCircuitEngine.SlipstreamBoostMult,
                        MotorBrawl.Core.RaceCircuitEngine.SlipstreamBoostDuration,
                        "race.callout.slipstream", "SLIPSTREAM!",
                        new Color(0.14f, 0.96f, 1.0f, 1f), Color.white);
                }
            }
            else
            {
                _raceSlipstreamCharge = Mathf.Max(0f, _raceSlipstreamCharge - fdt * 1.5f);
            }
        }

        // 1. Throttle / Brake / Reverse (braking never locks out in Derby/Race!)
        bool activelyReversing = false;
        if (forward && !backward)
        {
            if (v.y <= vehicleMaxSpeed * 0.5f)
            {
                float turboAccel = _raceTurboTimer > 0f ? _raceTurboMult : 1f;
                flatV += forwardHoriz * (vehicleAcceleration * accelScale * raceCatchUpMult * finalLapMult * turboAccel);
            }
        }
        else if (backward && !forward)
        {
            float brakeRevScale = Mathf.Clamp(ExternalBrakeReverseMult, 0.20f, 2.0f);
            if (forwardDot > 0.75f)
            {
                // Smooth brake first while moving forward (steer stays normal!)
                float brakeMult = isRaceMode ? MotorBrawl.Core.RaceCircuitEngine.RaceBrakeMultiplier : 1.85f;
                float brakeStep = vehicleAcceleration * accelScale * brakeMult * brakeRevScale;
                flatV = Vector3.MoveTowards(flatV, Vector3.zero, brakeStep);
            }
            else
            {
                // Reverse smoothly once slowed down, capped at Derby reverse speed
                activelyReversing = true;
                float maxRev = vehicleMaxSpeed * MotorBrawl.Core.DerbyArenaEngine.DerbyReverseSpeedFraction * brakeRevScale;
                flatV -= forwardHoriz * (vehicleAcceleration * accelScale * 0.85f * brakeRevScale);
                float revSpeed = flatV.magnitude;
                if (revSpeed > maxRev && Vector3.Dot(flatV, forwardHoriz) < 0f)
                    flatV *= maxRev / revSpeed;
            }
        }
        else
        {
            // Gentle natural coasting slowdown when releasing throttle
            flatV = Vector3.MoveTowards(flatV, Vector3.zero, MotorBrawl.Core.DerbyArenaEngine.DerbyCoastDragRate * Time.fixedDeltaTime);
        }

        // 2. Steer front WheelColliders & visual front wheels smoothly in the actual turn direction
        float wheelTargetDeg = rawSteer * MotorBrawl.Core.DerbyArenaEngine.DerbyMaxWheelSteerAngle;
        _derbyVisualSteerAngle = Mathf.MoveTowards(_derbyVisualSteerAngle, wheelTargetDeg, (isRaceMode ? 320f : 240f) * Time.fixedDeltaTime);
        if (wheelCollider != null)
        {
            for (int i = 0; i < wheelCollider.Length; i++)
            {
                WheelCollider wc = wheelCollider[i];
                if (wc == null) continue;
                bool isFront = _isFrontWheelCollider != null && i < _isFrontWheelCollider.Length
                    ? _isFrontWheelCollider[i]
                    : (wc.transform.localPosition.z > 0f || wc.name.IndexOf("Front", StringComparison.OrdinalIgnoreCase) >= 0);
                wc.steerAngle = isFront ? _derbyVisualSteerAngle : 0f;
            }
        }

        // 3. Crisp, predictable yaw velocity (F-059: in Race Mode players keep partial steering control during oil skid!)
        if (!slippingOnOil || isRaceMode)
        {
            float effectiveSteer = activelyReversing ? -rawSteer : rawSteer;
            if (slippingOnOil && isRaceMode)
                effectiveSteer *= 0.55f;
            float targetYaw = isRaceMode
                ? MotorBrawl.Core.RaceCircuitEngine.ComputeRaceTargetYawRate(effectiveSteer, flatV.magnitude, vehicleMaxSpeed, coatedInPaint)
                : MotorBrawl.Core.DerbyArenaEngine.ComputeDerbyTargetYawRate(effectiveSteer, flatV.magnitude, vehicleMaxSpeed, coatedInPaint);
            if (raceDriftingNow) targetYaw *= 1.18f; // F-271: Extra snappy corner carve while holding Drift!
            float nextYaw = isRaceMode
                ? MotorBrawl.Core.RaceCircuitEngine.StepRaceYawVelocity(vehicleRB.angularVelocity.y, targetYaw, Time.fixedDeltaTime)
                : MotorBrawl.Core.DerbyArenaEngine.StepDerbyYawVelocity(vehicleRB.angularVelocity.y, targetYaw, Time.fixedDeltaTime);
            vehicleRB.angularVelocity = new Vector3(vehicleRB.angularVelocity.x, nextYaw, vehicleRB.angularVelocity.z);
        }

        // 4. Redirect momentum along the car's heading during accelerating, coasting, braking, AND reversing!
        float planarSpeed = flatV.magnitude;
        if (planarSpeed > 0.25f)
        {
            float gripRate = slippingOnOil
                ? (isRaceMode ? MotorBrawl.Core.RaceCircuitEngine.RaceOilLateralGripRate : 0.16f)
                : (isRaceMode ? MotorBrawl.Core.RaceCircuitEngine.RaceLateralGripRate : MotorBrawl.Core.DerbyArenaEngine.DerbyLateralGripRate);
            if (raceDriftingNow) gripRate *= 0.64f; // F-271: Playful powerslide angle while charging Mini-Turbo!
            // F-238: Controllable thrilling icy drift on Ice Glacier Arena & crisp alpine rally slide on Snow Circuit!
            if (!slippingOnOil)
            {
                if (MotorBrawl.Derby.FryingPanArenaBehaviour.IsPointOnMeltingButter(transform.position))
                    gripRate *= 0.28f;
                else if (MotorBrawl.Derby.PirateComedyArenaBehaviour.IsPointOnSpilledRum(transform.position))
                    gripRate *= 0.52f;
                else if (MotorBrawl.Derby.NukeDeskArenaBehaviour.IsPointOnSpilledCoffee(transform.position))
                    gripRate *= 0.38f;
                else if (MotorBrawl.Race.RaceObstacleCourseBehaviour.IsPointOnSlipperyHazard(transform.position, out float raceSlipMult))
                    gripRate *= raceSlipMult;
                else if (MotorBrawl.Core.GameModeConfig.IsIceArena
                    || MotorBrawl.Derby.DerbyArenaManager.IsPointOnCreativeIceTile(transform.position)
                    || MotorBrawl.Race.RaceCircuitManager.IsPointOnCreativeRaceIce(transform.position))
                    gripRate *= 0.48f;
                else if (MotorBrawl.Core.GameModeConfig.IsSnowRaceMap)
                    gripRate *= 0.78f;
            }
            bool movingBackward = Vector3.Dot(flatV, forwardHoriz) < -0.35f;
            Vector3 travelDir = movingBackward ? -forwardHoriz : forwardHoriz;
            flatV = Vector3.Lerp(flatV, travelDir * planarSpeed, Mathf.Clamp01(Time.fixedDeltaTime * gripRate));
        }

        // F-271: Forgiving Race outer-curb grip assist while driving normally (NOT stunned by rival items!)
        // so casual cornering hugs the curb cleanly instead of cheaply dropping off the track, while
        // rival Smash items still knock cars cleanly off-map for Need-for-Madness KOs!
        if (isRaceMode && raceStarted && !slippingOnOil && _derbyKnockbackStunTimer <= 0f
            && MotorBrawl.Race.RaceCircuitManager.IsRaceActive)
        {
            var rMap = MotorBrawl.Race.RaceCircuitManager.Instance.ActiveRaceMapType;
            float halfW = MotorBrawl.Core.RaceCircuitEngine.GetTrackHalfWidth(rMap);
            var proj = MotorBrawl.Core.RaceCircuitEngine.ProjectPosition(transform.position, -1f, out float latDist, rMap);
            if (latDist > halfW - 1.85f && latDist < halfW + 1.0f)
            {
                Vector3 toEdge = transform.position - proj.Position;
                toEdge.y = 0f;
                float sideSign = Vector3.Dot(toEdge, proj.Right) >= 0f ? 1f : -1f;
                Vector3 outward = proj.Right * sideSign;
                float outSpd = Vector3.Dot(flatV, outward);
                if (outSpd > 2.5f)
                {
                    float damp = Mathf.Min(outSpd - 2.0f, outSpd * Mathf.Clamp01(Time.fixedDeltaTime * 10.5f));
                    flatV -= outward * damp;
                }
            }
        }

        vehicleRB.velocity = new Vector3(flatV.x, v.y, flatV.z);
    }

    internal void VehicleSoundPitchFunction()
    {
        if (_engineAudio == null) _engineAudio = GetComponent<AudioSource>();
        if (_engineAudio == null || vehicleRB == null) return;

        float speed = vehicleRB.velocity.magnitude;
        if (speed > 1f && !_engineAudio.enabled)
            _engineAudio.enabled = true;
        else if (speed <= 1f && _engineAudio.enabled)
            _engineAudio.enabled = false;

        if (_engineAudio.enabled)
            _engineAudio.pitch = vehicleMaxSpeed > 0.01f ? (speed / vehicleMaxSpeed) * 0.5f : 0f;
    }


    internal void FallFunction()
    {
        if (MotorBrawl.Core.GameModeConfig.IsRaceMode && raceStarted && transform.position.y > -2.5f)
        {
            _raceWasAirborne = true;
            _raceAirtimeSec += Time.fixedDeltaTime;
        }
        // Preserve external launch impulses (Jump Pads, Bumpers, Sweeper, Ring-Outs) instead of wiping them with stale savedVelocity
        Vector3 curHoriz = new Vector3(vehicleRB.velocity.x, 0f, vehicleRB.velocity.z);
        Vector3 savedHoriz = new Vector3(savedVelocity.x, 0f, savedVelocity.z);
        Vector3 horiz = curHoriz.sqrMagnitude > savedHoriz.sqrMagnitude ? curHoriz : savedHoriz;

        // Isotropic horizontal air drag so falling behaves identically regardless of heading angle
        float airDrag = 0.1f + Mathf.Clamp(vehicleRB.velocity.y, 0f, 0.2f);
        horiz = Vector3.MoveTowards(horiz, Vector3.zero, airDrag);
        savedVelocity = new Vector3(horiz.x, vehicleRB.velocity.y, horiz.z);

        if (vehicleRB.velocity.y >= 0)
            vehicleRB.velocity = new Vector3(savedVelocity.x, vehicleRB.velocity.y, savedVelocity.z);
        else
            vehicleRB.velocity = new Vector3(savedVelocity.x, vehicleRB.velocity.y - 0.5f, savedVelocity.z);
    }

    /// <summary>
    /// Direction-invariant Euclidean horizontal speed clamp: ensures top speed is identical
    /// whether driving straight (0/90/180/270 deg) or turned at any diagonal angle, while preserving vertical velocity.
    /// </summary>
    public static Vector3 ClampHorizontalVelocity(Vector3 velocity, float maxSpeed)
    {
        if (maxSpeed <= 0f)
            return new Vector3(0f, velocity.y, 0f);

        Vector3 horiz = new Vector3(velocity.x, 0f, velocity.z);
        float sqrMag = horiz.sqrMagnitude;
        if (sqrMag > maxSpeed * maxSpeed)
        {
            horiz *= maxSpeed / Mathf.Sqrt(sqrMag);
        }
        return new Vector3(horiz.x, velocity.y, horiz.z);
    }

    void SpeedRegulation(bool left, bool right)
    {
        bool slippingOnOil = _oilSlipTimer > 0f;
        bool isRace = MotorBrawl.Core.GameModeConfig.IsRaceMode;
        bool softRoadPuddle = slippingOnOil && _isPuddleSlip && !MotorBrawl.Core.GameModeConfig.IsDerbyArena;
        float maxYaw = slippingOnOil
            ? (isRace
                ? MotorBrawl.Core.RaceCircuitEngine.RaceOilMaxYawCap
                : (softRoadPuddle ? 3.4f : Mathf.Max(vehicleMaxTorque * 2.4f, 9.0f)))
            : vehicleMaxTorque;
        if (!slippingOnOil && isRace)
            maxYaw = Mathf.Max(maxYaw, MotorBrawl.Core.RaceCircuitEngine.RaceLowSpeedYawRate + 0.25f);

        if (!slippingOnOil && !left && !right)
            vehicleRB.angularVelocity = new Vector3(vehicleRB.angularVelocity.x, 0, vehicleRB.angularVelocity.z);

        if (vehicleRB.angularVelocity.y > maxYaw)
        {
            vehicleRB.angularVelocity = new Vector3(vehicleRB.angularVelocity.x, maxYaw, vehicleRB.angularVelocity.z);
        }
        else if (vehicleRB.angularVelocity.y < -maxYaw)
        {
            vehicleRB.angularVelocity = new Vector3(vehicleRB.angularVelocity.x, -maxYaw, vehicleRB.angularVelocity.z);
        }

        // Direction-invariant horizontal magnitude clamp (sticky paint slows max speed clearly; F-055 Race catch-up boosts trailing cars!)
        float effectiveMaxSpeed = _paintSlowTimer > 0f ? vehicleMaxSpeed * 0.68f : vehicleMaxSpeed;
        if (MotorBrawl.Race.RaceCircuitManager.IsRaceActive)
        {
            effectiveMaxSpeed *= MotorBrawl.Race.RaceCircuitManager.Instance.GetCatchUpSpeedMultiplier(playerNum);
            if (MotorBrawl.Race.RaceCircuitManager.Instance.IsFinalLapFeverActive)
                effectiveMaxSpeed *= MotorBrawl.Core.RaceCircuitEngine.FinalLapFeverSpeedMult;
            if (_raceTurboTimer > 0f)
                effectiveMaxSpeed *= _raceTurboMult;
        }
        vehicleRB.velocity = ClampHorizontalVelocity(vehicleRB.velocity, effectiveMaxSpeed);
    }


    void ReinitTorqueOverTime()
    {
        if (reinitTorqueTimer > -0.5f)
        {
            reinitTorqueTimer -= Time.deltaTime;
            if (reinitTorqueTimer <= 0f)
            {
                targetCarTorque = -1;
                reinitTorqueTimer = -1;
                //vehicleTorque = savedVehicleTorque;
            }
        }

        if (targetFloorTorque >= 0f) 
            vehicleTorque = targetFloorTorque;
        else if (targetCarTorque >= 0f) 
            vehicleTorque = targetCarTorque;
        else 
            vehicleTorque = savedVehicleTorque;

        if (playerNum > 0) return;
        //Debug.Log("Player " + playerNum + " =>  FloorTorque: " + targetFloorTorque + ", CarTorque: " + targetCarTorque + ", FinalTorque: " + vehicleTorque);
        //Debug.Log("Player " + playerNum + " =>  TorqueTimer: " + reinitTorqueTimer);
        //Debug.Log("Player " + playerNum + " =>  Votes: " + votesForMaintingFloorTorque);
    }


    public void SetInitialTurbo(InitialTurbo _turboType)
    {
        switch (_turboType)
        {
            case InitialTurbo.STUN:
                SetInitialTurbo(0.22f, 0.85f);
                if (stunParticles != null) stunParticles.Play();
                break;

            case InitialTurbo.BIG_TURBO:
                SetInitialTurbo(1.42f, 2.6f);
                break;
            
            case InitialTurbo.MID_TURBO:
                SetInitialTurbo(1.22f, 2.0f);
                break;
            
            case InitialTurbo.SMALL_TURBO:
                SetInitialTurbo(1.15f, 1.5f);
                break;

            default:
                break;
        }
    }
    void SetInitialTurbo(float _speed, float _time)
    {
        refreshMaxSpeed = false;
        vehicleMaxSpeed = savedMaxSpeed * _speed;
        _initialTurboTimer = Mathf.Max(0.05f, _time);
    }
    private Material _runtimeOwnedParticleMat;
    private bool hasConfiguredHandling;
    private float configuredTorque;
    private float configuredMaxTorque;
    private bool hasConfiguredAngularDrag;
    private float configuredAngularDrag;

    private void OnDestroy()
    {
        if (_runtimeOwnedParticleMat != null)
        {
            Destroy(_runtimeOwnedParticleMat);
            _runtimeOwnedParticleMat = null;
        }
    }

    IEnumerator ActivateIAStartTurbo()
    {
        yield return new WaitForSeconds(UnityEngine.Random.Range(2f, 4f));
        IA ia = iaComponent != null ? iaComponent : GetComponent<IA>();
        if (ia != null) ia.ActivateStartTurbo();
    }

}
