using MotorBrawl.Core;
using UnityEngine;

namespace MotorBrawl.Scrap
{
    /// <summary>
    /// F-187: Binds a PlayersManager slot (0..3) to SCRAP co-op mechanics:
    /// - Downed kinematic/control lock with guaranteed cleanup on revive, wave reset, and OnDestroy.
    /// - Drift-key Turbo burst (1.45x speed, 1.60x accel for 1.2s on 8s cooldown) via SetExternalDriveMultipliers.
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
        public readonly bool IsCpu;
        public readonly Color AccentColor;
        public readonly string DisplayLabel;

        public float TurboActiveRemaining { get; private set; }
        public float TurboCooldownRemaining { get; private set; }
        public float DownedElapsed { get; private set; }
        public bool IsDownedLocked { get; private set; }

        public float TurboCooldownRatio01 =>
            ScrapCatalog.TurboBaseCooldownSec > 0.01f
                ? 1f - Mathf.Clamp01(TurboCooldownRemaining / ScrapCatalog.TurboBaseCooldownSec)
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
            IsCpu = Vehicle != null && Vehicle.iaEnabled;
            DisplayLabel = IsCpu ? $"CPU {slotIndex + 1}" : $"P{slotIndex + 1}";

            if (Events != null)
                Events.infiniteLifes = true;
            if (Vehicle != null)
            {
                Vehicle.ExternalControlLock = false;
                Vehicle.SetExternalDriveMultipliers(1f, 1f);
            }
        }

        public void SetDowned(bool downed, bool teleportToSafeRespawn = false, Vector3 respawnPos = default, Quaternion respawnRot = default)
        {
            IsDownedLocked = downed;
            if (downed)
            {
                DownedElapsed = 0f;
                TurboActiveRemaining = 0f;
                if (Vehicle != null)
                {
                    Vehicle.ExternalControlLock = true;
                    Vehicle.SetExternalDriveMultipliers(1f, 1f);
                }
                if (ModifierHolder != null)
                    ModifierHolder.canUseModifier = false;
            }
            else
            {
                DownedElapsed = 0f;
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
                if (Vehicle != null)
                {
                    Vehicle.ExternalControlLock = false;
                    Vehicle.SetExternalDriveMultipliers(1f, 1f);
                }
                if (ModifierHolder != null)
                    ModifierHolder.canUseModifier = true;
                if (Events != null)
                    Events.GrantScrapReviveImmunity(2.0f);
            }
        }

        public void Tick(float dt, bool combatActive, float baseSpeedUpgradeMult = 1f, float baseAccelUpgradeMult = 1f)
        {
            if (Vehicle == null || CarTransform == null || !CarTransform.gameObject.activeInHierarchy) return;

            if (IsDownedLocked)
            {
                DownedElapsed += dt;
                // Lock kinematic once settled on deck (or after 1.5s) so enemies can't shove downed allies off the map
                if (Rb != null && !Rb.isKinematic && ((Vehicle.touchingGround && DownedElapsed > 0.25f) || DownedElapsed >= 1.5f))
                {
                    Rb.velocity = Vector3.zero;
                    Rb.angularVelocity = Vector3.zero;
                    Rb.isKinematic = true;
                }
                return;
            }

            if (TurboCooldownRemaining > 0f)
                TurboCooldownRemaining = Mathf.Max(0f, TurboCooldownRemaining - dt);

            bool wantsTurbo = combatActive && Vehicle.raceStarted && !IsCpu && Inputs != null && Inputs.Drift;
            if (wantsTurbo && TurboCooldownRemaining <= 0f && TurboActiveRemaining <= 0f)
            {
                TurboActiveRemaining = ScrapCatalog.TurboDurationSec;
                TurboCooldownRemaining = ScrapCatalog.TurboBaseCooldownSec;
                if (AudioManager.Instance != null)
                    AudioManager.Instance.Play_SFX("Boost_SFX", 1.25f);
            }

            if (TurboActiveRemaining > 0f)
            {
                TurboActiveRemaining = Mathf.Max(0f, TurboActiveRemaining - dt);
                Vehicle.SetExternalDriveMultipliers(
                    baseSpeedUpgradeMult * ScrapCatalog.TurboSpeedMult,
                    baseAccelUpgradeMult * ScrapCatalog.TurboAccelMult);
            }
            else
            {
                Vehicle.SetExternalDriveMultipliers(baseSpeedUpgradeMult, baseAccelUpgradeMult);
            }
        }

        public void RestoreOnDestroy()
        {
            IsDownedLocked = false;
            TurboActiveRemaining = 0f;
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
