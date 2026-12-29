using MotorBrawl.Core;
using UnityEngine;

namespace MotorBrawl.Scrap
{
    /// <summary>
    /// F-187: Binds a PlayersManager slot (0..3) to SCRAP co-op mechanics:
    /// - Downed kinematic/control lock with guaranteed cleanup on revive, wave reset, and OnDestroy.
    /// - Shop control lock (cars stay put while shopping; time is never paused).
    /// - Drift-key Turbo burst (1.45x speed, 1.60x accel for 1.2s on upgraded cooldown) + permanent Turbo in Frenzy.
    /// </summary>
    public sealed class ScrapPlayerBinding
    {
        public readonly int SlotIndex;
        public readonly Transform CarTransform;
        public readonly PlayerVehicleScript Vehicle;
        public readonly VehicleTriggerAndCollisionEvents Events;
        public readonly RandomModifierGet ModifierHolder;
        public readonly PlayerInputs Inputs;
        public readonly Rigidbody Rb;
        public readonly Color AccentColor;
        public bool IsCpu => Vehicle != null && Vehicle.iaEnabled;
        public string DisplayLabel => IsCpu ? $"CPU {SlotIndex + 1}" : $"P{SlotIndex + 1}";

        public float TurboActiveRemaining { get; private set; }
        public float TurboCooldownRemaining { get; private set; }
        public float EffectiveTurboCooldown { get; private set; } = ScrapCatalog.TurboBaseCooldownSec;
        public float DownedElapsed { get; private set; }
        public float FlippedElapsed { get; private set; }
        public float SelfRightCooldown { get; private set; }
        public bool WasRockingOverturned { get; private set; }
        public bool IsDownedLocked { get; private set; }
        public bool IsShopLocked { get; private set; }
        public float HurtGraceRemaining { get; private set; }
        public bool IsHurtFlashing => _hurtFlashRemaining > 0f;
        public bool IsDamageImmune => (Events != null && Events.inmunity) || HurtGraceRemaining > 0f;

        private Vector3 _downedAnchorPos;
        private Quaternion _downedAnchorRot;
        private bool _hasDownedAnchor;
        private float _downedSparkTimer;
        private float _hurtFlashRemaining;
        private MeshRenderer _bodyRenderer;
        private Material _savedBodyMaterial;

        public float TurboCooldownRatio01 =>
            EffectiveTurboCooldown > 0.01f
                ? 1f - Mathf.Clamp01(TurboCooldownRemaining / EffectiveTurboCooldown)
                : 1f;

        public ScrapPlayerBinding(int slotIndex, Transform carTransform, Color accentColor)
        {
            SlotIndex = slotIndex;
            CarTransform = carTransform;
            AccentColor = accentColor;
            Vehicle = carTransform != null ? carTransform.GetComponent<PlayerVehicleScript>() : null;
            Events = carTransform != null ? carTransform.GetComponent<VehicleTriggerAndCollisionEvents>() : null;
            ModifierHolder = carTransform != null ? carTransform.GetComponent<RandomModifierGet>() : null;
            Inputs = carTransform != null ? carTransform.GetComponent<PlayerInputs>() : null;
            Rb = Vehicle != null && Vehicle.vehicleRB != null
                ? Vehicle.vehicleRB
                : (carTransform != null ? carTransform.GetComponent<Rigidbody>() : null);
            if (carTransform != null && carTransform.childCount > 0 && carTransform.GetChild(0).childCount > 0)
                _bodyRenderer = carTransform.GetChild(0).GetChild(0).GetComponent<MeshRenderer>();

            if (Events != null)
            {
                Events.infiniteLifes = true;
                Events.ClearScrapImmunityAndRestoreLayer();
            }
            if (ModifierHolder != null)
                ModifierHolder.canUseModifier = true;
            if (Vehicle != null)
            {
                Vehicle.ExternalControlLock = false;
                Vehicle.SetExternalDriveMultipliers(1f, 1f);
            }
        }

        public void SetShopLocked(bool locked)
        {
            IsShopLocked = locked;
            if (Vehicle != null)
                Vehicle.ExternalControlLock = IsDownedLocked || IsShopLocked;
            if (locked && Rb != null && !Rb.isKinematic)
            {
                Rb.velocity = new Vector3(0f, Rb.velocity.y, 0f);
            }
            else if (!locked && !IsDownedLocked)
            {
                // F-201 fail-safe: leaving Shop/Vote for a living car must always release brakes & kinematic lock!
                SetWheelBrakesLocked(false);
                if (Rb != null && Rb.isKinematic)
                {
                    Rb.isKinematic = false;
                    Rb.useGravity = true;
                }
                if (ModifierHolder != null)
                    ModifierHolder.canUseModifier = true;
            }
        }

        public void GrantHurtGrace(float graceSec)
        {
            HurtGraceRemaining = Mathf.Max(HurtGraceRemaining, graceSec);
        }

        public void NudgeDownedAnchor(Vector3 newPos)
        {
            if (_hasDownedAnchor)
                _downedAnchorPos = newPos;
        }

        /// <summary>
        /// F-204: Flashes the player's car bright crimson red briefly when taking damage and grants a short
        /// post-hit grace window so multi-enemy bumps never melt HP silently in one frame.
        /// </summary>
        public void TriggerHurtFlash(Material hurtFlashMat, float flashDurationSec = 0.22f, float graceSec = 0.65f)
        {
            HurtGraceRemaining = Mathf.Max(HurtGraceRemaining, graceSec);
            if (_bodyRenderer == null || hurtFlashMat == null) return;
            if (_hurtFlashRemaining <= 0f)
                _savedBodyMaterial = (Events != null && Events.DefaultMaterial != null) ? Events.DefaultMaterial : _bodyRenderer.sharedMaterial;
            _hurtFlashRemaining = Mathf.Max(_hurtFlashRemaining, flashDurationSec);
            _bodyRenderer.sharedMaterial = hurtFlashMat;
        }

        private void ClearHurtFlashNow()
        {
            if (_hurtFlashRemaining <= 0f) return;
            _hurtFlashRemaining = 0f;
            if (_bodyRenderer != null)
            {
                Material restore = (Events != null && Events.DefaultMaterial != null) ? Events.DefaultMaterial : _savedBodyMaterial;
                if (restore != null)
                    _bodyRenderer.sharedMaterial = restore;
            }
            _savedBodyMaterial = null;
        }

        public void SetDowned(bool downed, bool teleportToSafeRespawn = false, Vector3 respawnPos = default, Quaternion respawnRot = default, Vector3 arenaCenter = default, bool grantImmunity = true)
        {
            IsDownedLocked = downed;
            FlippedElapsed = 0f;
            WasRockingOverturned = false;
            ClearHurtFlashNow();
            if (downed) HurtGraceRemaining = 0f;
            if (downed)
            {
                DownedElapsed = 0f;
                _downedSparkTimer = 0.6f;
                _hasDownedAnchor = false;
                TurboActiveRemaining = 0f;
                if (Vehicle != null)
                {
                    Vehicle.ExternalControlLock = true;
                    Vehicle.dash = false;
                    Vehicle.ClearDerbyKnockbackStun();
                    Vehicle.SetExternalDriveMultipliers(1f, 1f);
                    BoostModifierScript boost = Vehicle.GetComponent<BoostModifierScript>();
                    if (boost != null) boost.CancelDashOnImpact(0f);
                }
                SetWheelBrakesLocked(true);
                if (ModifierHolder != null)
                    ModifierHolder.canUseModifier = false;
                if (Rb != null && CarTransform != null)
                {
                    // F-197: Stop dead cars immediately so downed players NEVER drive, roll, or drift!
                    bool nearDeck = Vehicle != null && Vehicle.touchingGround
                        || CarTransform.position.y <= arenaCenter.y + 1.85f;
                    if (nearDeck)
                    {
                        LockDownedKinematicNow();
                    }
                    else if (!Rb.isKinematic)
                    {
                        Rb.velocity = new Vector3(0f, Mathf.Min(0f, Rb.velocity.y), 0f);
                        Rb.angularVelocity = Vector3.zero;
                    }
                }
            }
            else
            {
                DownedElapsed = 0f;
                _hasDownedAnchor = false;
                SetWheelBrakesLocked(false);
                if (Rb != null)
                {
                    Rb.isKinematic = false;
                    Rb.useGravity = true;
                    Rb.velocity = Vector3.zero;
                    Rb.angularVelocity = Vector3.zero;
                }
                if (teleportToSafeRespawn && CarTransform != null)
                {
                    CarTransform.position = respawnPos;
                    CarTransform.rotation = respawnRot;
                    if (Rb != null)
                    {
                        Rb.position = respawnPos;
                        Rb.rotation = respawnRot;
                    }
                    if (CarTransform.parent != null && CarTransform.parent.childCount > 1)
                    {
                        Transform wheels = CarTransform.parent.GetChild(1);
                        wheels.localPosition = CarTransform.localPosition;
                        wheels.localRotation = CarTransform.localRotation;
                    }
                    Physics.SyncTransforms();
                }
                else if (CarTransform != null && Vector3.Dot(CarTransform.up, Vector3.up) < 0.70f)
                {
                    // F-193: Never leave a player revived in-place stuck upside-down!
                    RightCarInPlace(arenaCenter, playSfx: false);
                }
                if (Vehicle != null)
                {
                    Vehicle.ExternalControlLock = IsShopLocked;
                    Vehicle.SetExternalDriveMultipliers(1f, 1f);
                }
                if (ModifierHolder != null)
                    ModifierHolder.canUseModifier = true;
                if (Events != null)
                {
                    if (grantImmunity) Events.GrantScrapReviveImmunity(2.0f);
                    else Events.ClearScrapImmunityAndRestoreLayer();
                }
            }
        }

        private void LockDownedKinematicNow()
        {
            if (Rb == null || CarTransform == null) return;
            if (!Rb.isKinematic)
            {
                Rb.velocity = Vector3.zero;
                Rb.angularVelocity = Vector3.zero;
                Rb.isKinematic = true;
            }
            _downedAnchorPos = CarTransform.position;
            _downedAnchorRot = CarTransform.rotation;
            _hasDownedAnchor = true;
        }

        private void SetWheelBrakesLocked(bool locked)
        {
            if (Vehicle == null || Vehicle.wheelCollider == null) return;
            for (int i = 0; i < Vehicle.wheelCollider.Length; i++)
            {
                WheelCollider wc = Vehicle.wheelCollider[i];
                if (wc == null) continue;
                wc.motorTorque = 0f;
                wc.brakeTorque = locked ? 5000f : 0f;
            }
        }

        public bool ConsumeDownedDistressSparkDue(float dt)
        {
            if (!IsDownedLocked) return false;
            _downedSparkTimer -= dt;
            if (_downedSparkTimer <= 0f)
            {
                _downedSparkTimer = 1.15f;
                return true;
            }
            return false;
        }

        /// <summary>
        /// F-193: Cleanly rights an overturned or sideways car in-place (preserving position & heading)
        /// with a crisp upright hop so players never get stranded upside-down on the SCRAP deck.
        /// </summary>
        public bool RightCarInPlace(Vector3 arenaCenter, bool playSfx = true)
        {
            if (CarTransform == null) return false;

            Vector3 flatFwd = new Vector3(CarTransform.forward.x, 0f, CarTransform.forward.z);
            float yaw = flatFwd.sqrMagnitude > 0.01f
                ? Mathf.Atan2(flatFwd.x, flatFwd.z) * Mathf.Rad2Deg
                : CarTransform.eulerAngles.y;
            Quaternion uprightRot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 liftedPos = new Vector3(
                CarTransform.position.x,
                Mathf.Max(CarTransform.position.y + 0.45f, arenaCenter.y + 1.15f),
                CarTransform.position.z);

            CarTransform.position = liftedPos;
            CarTransform.rotation = uprightRot;

            if (Rb != null)
            {
                Rb.isKinematic = false;
                Rb.useGravity = true;
                Rb.constraints = RigidbodyConstraints.None;
                Rb.position = liftedPos;
                Rb.rotation = uprightRot;
                Rb.angularVelocity = Vector3.zero;
                Rb.velocity = new Vector3(Rb.velocity.x * 0.25f, 3.8f, Rb.velocity.z * 0.25f);
            }

            if (CarTransform.parent != null && CarTransform.parent.childCount > 1)
            {
                Transform wheels = CarTransform.parent.GetChild(1);
                wheels.localPosition = CarTransform.localPosition;
                wheels.localRotation = CarTransform.localRotation;
            }

            if (Vehicle != null)
            {
                Vehicle.ClearDerbyKnockbackStun();
                Vehicle.vehicleReversed = false;
                Vehicle.timerReversed = 0f;
            }

            Physics.SyncTransforms();
            FlippedElapsed = 0f;
            SelfRightCooldown = 0.65f;

            if (playSfx && AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("JumpSpring_SFX", 1.45f);
            return true;
        }

        public void Tick(
            float dt,
            bool combatActive,
            ScrapPlayerEffectiveStats stats,
            bool frenzyActive,
            float mutatorSpeedMult = 1.0f,
            float mutatorBrakeReverseMult = 1.0f,
            Vector3 arenaCenter = default)
        {
            if (Vehicle == null || CarTransform == null || !CarTransform.gameObject.activeInHierarchy) return;

            // F-193 fail-safe: guarantee SCRAP player cars are NEVER stuck on layer 9 (which ignores layer-3 enemies!)
            if (CarTransform.gameObject.layer == 9 && Events != null)
                Events.ForceRestoreScrapCollisionLayer();

            // F-204: Tick post-hit hurt flash & brief damage grace timer cleanly!
            if (HurtGraceRemaining > 0f)
                HurtGraceRemaining = Mathf.Max(0f, HurtGraceRemaining - dt);
            if (_hurtFlashRemaining > 0f)
            {
                _hurtFlashRemaining -= dt;
                if (_hurtFlashRemaining <= 0f)
                    ClearHurtFlashNow();
            }

            EffectiveTurboCooldown = Mathf.Max(1.0f, ScrapCatalog.TurboBaseCooldownSec * Mathf.Clamp(stats.TurboCooldownMult, 0.3f, 1.5f));
            float totalBaseSpd = stats.SpeedMult * Mathf.Clamp(mutatorSpeedMult, 0.5f, 2.0f);

            if (IsDownedLocked)
            {
                DownedElapsed += dt;
                FlippedElapsed = 0f;
                Vehicle.ExternalControlLock = true;
                Vehicle.dash = false;
                SetWheelBrakesLocked(true);

                // F-197: Keep downed cars 100% immobilized in place so they never drift, drive, or get shoved!
                if (Rb != null)
                {
                    if (!Rb.isKinematic)
                    {
                        if (Vehicle.touchingGround || CarTransform.position.y <= arenaCenter.y + 1.65f || DownedElapsed >= 0.45f)
                        {
                            LockDownedKinematicNow();
                        }
                        else
                        {
                            Rb.velocity = new Vector3(0f, Mathf.Min(0f, Rb.velocity.y), 0f);
                            Rb.angularVelocity = Vector3.zero;
                        }
                    }
                    else if (_hasDownedAnchor)
                    {
                        CarTransform.position = _downedAnchorPos;
                        CarTransform.rotation = _downedAnchorRot;
                        if (CarTransform.parent != null && CarTransform.parent.childCount > 1)
                        {
                            Transform wheels = CarTransform.parent.GetChild(1);
                            wheels.localPosition = CarTransform.localPosition;
                            wheels.localRotation = CarTransform.localRotation;
                        }
                    }
                }
                return;
            }

            if (IsShopLocked)
            {
                FlippedElapsed = 0f;
                Vehicle.ExternalControlLock = true;
                Vehicle.SetExternalDriveMultipliers(totalBaseSpd, stats.AccelMult, mutatorBrakeReverseMult);
                if (Rb != null && !Rb.isKinematic)
                    Rb.velocity = new Vector3(Rb.velocity.x * 0.85f, Rb.velocity.y, Rb.velocity.z * 0.85f);
                return;
            }

            // F-193 / F-194: Flipped timer tracking is driven cleanly inside FixedTickOverturnedRoll()
            // so physical roll torque and landing stabilization stay locked to PhysX FixedUpdate!

            if (TurboCooldownRemaining > 0f)
                TurboCooldownRemaining = Mathf.Max(0f, TurboCooldownRemaining - dt);

            if (combatActive && frenzyActive)
            {
                // Section 3.8: Frenzy grants permanent Turbo for 12s!
                TurboCooldownRemaining = 0f;
                TurboActiveRemaining = 0f;
                Vehicle.SetExternalDriveMultipliers(
                    totalBaseSpd * ScrapCatalog.TurboSpeedMult,
                    stats.AccelMult * ScrapCatalog.TurboAccelMult,
                    mutatorBrakeReverseMult);
                return;
            }

            bool wantsTurbo = combatActive && Vehicle.raceStarted && !IsCpu && Inputs != null && (Inputs.Drift || Inputs.parsecP.drift);
            if (wantsTurbo && TurboCooldownRemaining <= 0f && TurboActiveRemaining <= 0f)
            {
                ActivateTurboNow();
            }

            if (TurboActiveRemaining > 0f)
            {
                TurboActiveRemaining = Mathf.Max(0f, TurboActiveRemaining - dt);
                Vehicle.SetExternalDriveMultipliers(
                    totalBaseSpd * ScrapCatalog.TurboSpeedMult,
                    stats.AccelMult * ScrapCatalog.TurboAccelMult,
                    mutatorBrakeReverseMult);
            }
            else
            {
                Vehicle.SetExternalDriveMultipliers(totalBaseSpd, stats.AccelMult, mutatorBrakeReverseMult);
            }
        }

        public bool TryTriggerAiTurbo()
        {
            if (!IsCpu || IsDownedLocked || IsShopLocked || Vehicle == null || !Vehicle.raceStarted || !Vehicle.touchingGround)
                return false;
            if (TurboCooldownRemaining > 0f || TurboActiveRemaining > 0f)
                return false;
            ActivateTurboNow();
            return true;
        }

        private void ActivateTurboNow()
        {
            TurboActiveRemaining = ScrapCatalog.TurboDurationSec;
            TurboCooldownRemaining = EffectiveTurboCooldown;
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Boost_SFX", 1.25f);
        }

        /// <summary>
        /// F-193 / F-194: Physics-driven rock-to-roll self-righting while overturned/sideways in SCRAP co-op!
        /// Steering Left/Right or holding throttle/Drift physically rocks and rolls the car back onto its wheels,
        /// damps roll spin once upright so it settles cleanly, and keeps a safety upright hop if wedged/untouched.
        /// </summary>
        public void FixedTickOverturnedRoll(float fixedDt, Vector3 arenaCenter)
        {
            if (SelfRightCooldown > 0f)
                SelfRightCooldown = Mathf.Max(0f, SelfRightCooldown - fixedDt);

            if (Vehicle == null || CarTransform == null || !CarTransform.gameObject.activeInHierarchy) return;
            if (IsDownedLocked || IsShopLocked || !Vehicle.raceStarted)
            {
                FlippedElapsed = 0f;
                WasRockingOverturned = false;
                return;
            }
            if (CarTransform.position.y <= DerbyArenaEngine.FallDeathHeightY + 2.0f)
            {
                FlippedElapsed = 0f;
                WasRockingOverturned = false;
                return;
            }

            float upDot = Vector3.Dot(CarTransform.up, Vector3.up);
            float absVertSpeed = Rb != null ? Mathf.Abs(Rb.velocity.y) : 0f;

            // Once we finish rolling upright onto our wheels, damp excess roll spin so we land planted!
            if (upDot >= 0.72f)
            {
                if (WasRockingOverturned && Rb != null && !Rb.isKinematic)
                {
                    Vector3 ang = Rb.angularVelocity;
                    Rb.angularVelocity = new Vector3(ang.x * 0.25f, ang.y * 0.7f, ang.z * 0.25f);
                    WasRockingOverturned = false;
                }
                FlippedElapsed = Mathf.Max(0f, FlippedElapsed - fixedDt * 3f);
                return;
            }

            bool stuckTilted = upDot < ScrapCombatMath.SelfRightTiltDotThreshold
                && (!Vehicle.touchingGround || upDot < ScrapCombatMath.SelfRightSevereTiltDotThreshold)
                && absVertSpeed <= ScrapCombatMath.SelfRightMaxVerticalSpeed;
            if (!stuckTilted)
            {
                FlippedElapsed = Mathf.Max(0f, FlippedElapsed - fixedDt * 2f);
                return;
            }

            FlippedElapsed += fixedDt;

            float steerInput = 0f;
            bool throttleOrDrift = false;
            if (IsCpu)
            {
                // AI teammates automatically roll themselves upright whenever overturned!
                throttleOrDrift = true;
            }
            else if (Inputs != null)
            {
                bool steerL = Inputs.Left || Inputs.parsecP.left;
                bool steerR = Inputs.Right || Inputs.parsecP.right;
                if (steerR) steerInput += 1f;
                if (steerL) steerInput -= 1f;
                throttleOrDrift = Inputs.Forward || Inputs.Backward || Inputs.Drift
                    || Inputs.parsecP.forward || Inputs.parsecP.backward || Inputs.parsecP.drift;
            }

            bool hasActiveInput = Mathf.Abs(steerInput) > 0.05f || throttleOrDrift;

            if (hasActiveInput && Rb != null && !Rb.isKinematic)
            {
                if (ScrapCombatMath.ComputeOverturnedRollAssist(
                    CarTransform.forward, CarTransform.up, CarTransform.right,
                    steerInput, throttleOrDrift, fixedDt,
                    out Vector3 angDelta, out float upAssist))
                {
                    Rb.WakeUp();
                    Vector3 nextAng = Rb.angularVelocity + angDelta;
                    float mag = nextAng.magnitude;
                    if (mag > ScrapCombatMath.RockRollMaxAngularSpeed)
                        nextAng = nextAng * (ScrapCombatMath.RockRollMaxAngularSpeed / mag);
                    Rb.angularVelocity = nextAng;

                    // Gentle stabilizing lift so roof corners roll smoothly onto the tires without snagging
                    if (Rb.velocity.y < 1.8f)
                        Rb.velocity = new Vector3(Rb.velocity.x, Rb.velocity.y + upAssist, Rb.velocity.z);
                    WasRockingOverturned = true;
                }
            }

            // Safety fallback: if wedged in geometry after 2.2s rocking or untouched for 3.0s, pop cleanly upright!
            if (SelfRightCooldown <= 0f && ScrapCombatMath.ShouldTriggerSelfRight(upDot, Vehicle.touchingGround, absVertSpeed, FlippedElapsed, hasActiveInput))
            {
                RightCarInPlace(arenaCenter, playSfx: true);
                WasRockingOverturned = false;
            }
        }

        public void RestoreOnDestroy()
        {
            ClearHurtFlashNow();
            HurtGraceRemaining = 0f;
            IsDownedLocked = false;
            IsShopLocked = false;
            _hasDownedAnchor = false;
            TurboActiveRemaining = 0f;
            SetWheelBrakesLocked(false);
            if (Rb != null)
            {
                Rb.isKinematic = false;
                Rb.useGravity = true;
            }
            if (Vehicle != null)
            {
                Vehicle.ExternalControlLock = false;
                Vehicle.SetExternalDriveMultipliers(1f, 1f);
            }
            if (ModifierHolder != null)
                ModifierHolder.canUseModifier = true;
        }
    }
}
