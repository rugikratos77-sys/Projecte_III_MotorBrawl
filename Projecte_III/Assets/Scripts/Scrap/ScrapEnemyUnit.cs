using MotorBrawl.Core;
using UnityEngine;

namespace MotorBrawl.Scrap
{
    /// <summary>
    /// F-187: Thin pooled enemy runtime component with zero Update() loop (driven centrally by ScrapGameManager.FixedUpdate).
    /// Tagged "vehicleElement" on layer 3 ("Player") so respawning immune players pass cleanly and item boxes ignore enemies.
    /// </summary>
    public sealed class ScrapEnemyUnit : MonoBehaviour
    {
        public int PoolIndex { get; internal set; }
        public int EnemyId { get; internal set; }
        public int Generation { get; internal set; }
        public bool IsActive { get; internal set; }
        public ScrapEnemyKind Kind { get; internal set; }
        public ScrapEnemyDef Def { get; internal set; }
        public float Hp { get; internal set; }
        public float MaxHp { get; internal set; }

        public Rigidbody Rb { get; internal set; }
        public BoxCollider BoxCol { get; internal set; }
        public Transform VisualRoot { get; internal set; }
        public MeshFilter MeshFilterRef { get; internal set; }
        public MeshRenderer MeshRendererRef { get; internal set; }
        public MeshFilter[] WheelFilters { get; internal set; }
        public MeshRenderer[] WheelRenderers { get; internal set; }
        public Transform[] WheelTransforms { get; internal set; }
        public MeshFilter AttachmentFilter { get; internal set; }
        public MeshRenderer AttachmentRenderer { get; internal set; }
        public GameObject TelegraphStripeObj { get; internal set; }
        public GameObject GuardianAuraRingObj { get; internal set; }

        private Material _normalBodyMat;
        private Material _normalAttachmentMat;
        private Quaternion[] _wheelBaseRots = new Quaternion[4];
        private float _wheelSpinDeg;
        private bool _isHitFlashing;

        // Combat & status state (all updated centrally by ScrapGameManager.FixedUpdate)
        public Vector3 CachedVelocity;
        public float StunTimer;
        public float OilTimer;
        public float PaintTimer;
        public float HitFlashTimer;
        public float ReactorAttackCooldown;
        public float KamikazeBlinkTimer;
        public bool ForceTargetReactor;
        public bool IsThreateningReactor;
        public int LastAttackerSlot = -1;
        public float LastAttackerTime = -99f;

        // M2 Special Enemy state (Rammer / Mechanic / Guardian / Splitter)
        public ScrapRammerPhase RammerPhase;
        public float RammerTimer;
        public Vector3 RammerChargeDir;
        public float MechanicHealSuppressTimer;
        public float MechanicHealFxCooldown;
        public bool IsGuardianShielded;
        public bool HasSplit;

        // M3 Objective path state (Convoy spiral / Escort / Fugitive / Boss)
        public float PathProgress01;
        public float PathStartAngleRad;

        // Hot Potato Bomb handed onto this enemy (explodes after 2.0s!)
        public bool HasHotPotatoBomb;
        public float HotPotatoFuseRemaining;
        public int HotPotatoOwnerSlot = -1;

        // Per-player hit cooldowns (prevents multi-collider double-hits within 0.35s)
        private readonly float[] _lastPlayerHitTime = new float[ScrapMatchEngine.MaxPlayers];

        public void ResetForSpawn(
            int enemyId,
            ScrapEnemyKind kind,
            ScrapEnemyDef def,
            float scaledHp,
            Vector3 worldPos,
            Quaternion worldRot,
            ScrapVehicleSpec spec,
            bool forceTargetReactor)
        {
            EnemyId = enemyId;
            Generation++;
            IsActive = true;
            Kind = kind;
            Def = def;
            MaxHp = Mathf.Max(1f, scaledHp);
            Hp = MaxHp;
            ForceTargetReactor = forceTargetReactor;
            IsThreateningReactor = false;

            StunTimer = 0f;
            OilTimer = 0f;
            PaintTimer = 0f;
            HitFlashTimer = 0f;
            _isHitFlashing = false;
            _wheelSpinDeg = 0f;
            ReactorAttackCooldown = 0.4f;
            KamikazeBlinkTimer = 0f;
            LastAttackerSlot = -1;
            LastAttackerTime = -99f;

            RammerPhase = ScrapRammerPhase.Approach;
            RammerTimer = 0f;
            RammerChargeDir = worldRot * Vector3.forward;
            MechanicHealSuppressTimer = 0f;
            MechanicHealFxCooldown = 0f;
            IsGuardianShielded = false;
            HasSplit = false;
            PathProgress01 = 0f;
            PathStartAngleRad = Mathf.Atan2(worldPos.z, worldPos.x);

            HasHotPotatoBomb = false;
            HotPotatoFuseRemaining = 0f;
            HotPotatoOwnerSlot = -1;
            CachedVelocity = Vector3.zero;
            for (int i = 0; i < _lastPlayerHitTime.Length; i++)
                _lastPlayerHitTime[i] = -99f;

            _normalBodyMat = spec.BodyMaterial;
            _normalAttachmentMat = spec.AttachmentMaterial;

            if (VisualRoot != null)
            {
                VisualRoot.localScale = spec.RootScale;
                VisualRoot.localPosition = spec.VisualOffset;
                VisualRoot.localRotation = Quaternion.identity;
            }

            if (MeshFilterRef != null)
            {
                MeshFilterRef.sharedMesh = spec.BodyMesh;
                MeshFilterRef.transform.localPosition = spec.BodyLocalPos;
                MeshFilterRef.transform.localRotation = spec.BodyLocalRot;
                MeshFilterRef.transform.localScale = spec.BodyLocalScale;
            }
            if (MeshRendererRef != null)
                MeshRendererRef.sharedMaterial = spec.BodyMaterial;

            if (WheelFilters != null && WheelRenderers != null && WheelTransforms != null)
            {
                int wheelCount = (spec.WheelMesh != null && spec.WheelLocalPositions != null)
                    ? Mathf.Min(WheelFilters.Length, spec.WheelLocalPositions.Length)
                    : 0;
                for (int w = 0; w < WheelFilters.Length; w++)
                {
                    bool activeW = w < wheelCount;
                    WheelTransforms[w].gameObject.SetActive(activeW);
                    if (!activeW) continue;
                    WheelFilters[w].sharedMesh = spec.WheelMesh;
                    WheelRenderers[w].sharedMaterial = spec.BodyMaterial;
                    WheelTransforms[w].localPosition = spec.WheelLocalPositions[w];
                    Quaternion baseRot = (spec.WheelLocalRotations != null && w < spec.WheelLocalRotations.Length)
                        ? spec.WheelLocalRotations[w]
                        : Quaternion.identity;
                    _wheelBaseRots[w] = baseRot;
                    WheelTransforms[w].localRotation = baseRot;
                    WheelTransforms[w].localScale = (spec.WheelLocalScales != null && w < spec.WheelLocalScales.Length)
                        ? spec.WheelLocalScales[w]
                        : Vector3.one;
                }
            }

            if (AttachmentFilter != null && AttachmentRenderer != null)
            {
                bool hasAttach = spec.AttachmentMesh != null;
                AttachmentFilter.gameObject.SetActive(hasAttach);
                if (hasAttach)
                {
                    AttachmentFilter.sharedMesh = spec.AttachmentMesh;
                    AttachmentRenderer.sharedMaterial = spec.AttachmentMaterial;
                }
            }

            Vector3 colliderSize = spec.ColliderSize;
            if (TelegraphStripeObj != null) TelegraphStripeObj.SetActive(false);
            if (GuardianAuraRingObj != null)
            {
                GuardianAuraRingObj.SetActive(kind == ScrapEnemyKind.Guardian);
                if (kind == ScrapEnemyKind.Guardian)
                    GuardianAuraRingObj.transform.localPosition = new Vector3(0f, -colliderSize.y * 0.5f + 0.08f, 0f);
            }

            if (BoxCol != null)
            {
                BoxCol.size = colliderSize;
                BoxCol.center = Vector3.zero;
            }

            Vector3 seatedPos = new Vector3(worldPos.x, Mathf.Max(worldPos.y, colliderSize.y * 0.5f + 0.08f), worldPos.z);
            transform.position = seatedPos;
            transform.rotation = worldRot;

            if (Rb != null)
            {
                Rb.mass = Mathf.Clamp(def.MassKg, 250f, 9500f);
                Rb.drag = 0.35f;
                Rb.angularDrag = 2.0f;
                Rb.isKinematic = false;
                Rb.useGravity = true;
                Rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
                Rb.position = seatedPos;
                Rb.rotation = worldRot;
                Rb.velocity = Vector3.zero;
                Rb.angularVelocity = Vector3.zero;
            }

            gameObject.SetActive(true);
        }

        public void SetHitFlash(bool flash, Material hitFlashMaterial)
        {
            if (_isHitFlashing == flash) return;
            _isHitFlashing = flash;
            Material bodyMat = flash && hitFlashMaterial != null ? hitFlashMaterial : _normalBodyMat;
            Material attachMat = flash && hitFlashMaterial != null ? hitFlashMaterial : _normalAttachmentMat;

            if (MeshRendererRef != null && bodyMat != null)
                MeshRendererRef.sharedMaterial = bodyMat;
            if (WheelRenderers != null && bodyMat != null)
            {
                for (int w = 0; w < WheelRenderers.Length; w++)
                {
                    if (WheelRenderers[w] != null && WheelRenderers[w].gameObject.activeSelf)
                        WheelRenderers[w].sharedMaterial = bodyMat;
                }
            }
            if (AttachmentRenderer != null && AttachmentRenderer.gameObject.activeSelf && attachMat != null)
                AttachmentRenderer.sharedMaterial = attachMat;
        }

        public void SpinWheels(float forwardSpeedMps, float dt)
        {
            if (WheelTransforms == null || Mathf.Abs(forwardSpeedMps) < 0.25f) return;
            _wheelSpinDeg = (_wheelSpinDeg + forwardSpeedMps * dt * 155f) % 360f;
            for (int w = 0; w < WheelTransforms.Length; w++)
            {
                Transform wt = WheelTransforms[w];
                if (wt == null || !wt.gameObject.activeSelf) continue;
                // Right-side wheels are flipped 180 deg around Y in Toon Vehicles Free prefabs, so invert local X spin for them!
                float sign = wt.localPosition.x > 0f ? -1f : 1f;
                wt.localRotation = _wheelBaseRots[w] * Quaternion.Euler(_wheelSpinDeg * sign, 0f, 0f);
            }
        }

        public void SetTelegraphVisible(bool visible, Vector3 chargeDir)
        {
            if (TelegraphStripeObj == null) return;
            if (TelegraphStripeObj.activeSelf != visible)
                TelegraphStripeObj.SetActive(visible);
            if (visible && chargeDir.sqrMagnitude > 0.01f)
            {
                float halfY = BoxCol != null ? BoxCol.size.y * 0.5f : 0.6f;
                TelegraphStripeObj.transform.localPosition = new Vector3(0f, -halfY + 0.09f, 0f);
                TelegraphStripeObj.transform.rotation = Quaternion.LookRotation(new Vector3(chargeDir.x, 0f, chargeDir.z).normalized, Vector3.up);
            }
        }

        public void Deactivate()
        {
            IsActive = false;
            IsThreateningReactor = false;
            IsGuardianShielded = false;
            HasHotPotatoBomb = false;
            HotPotatoFuseRemaining = 0f;
            if (TelegraphStripeObj != null) TelegraphStripeObj.SetActive(false);
            if (GuardianAuraRingObj != null) GuardianAuraRingObj.SetActive(false);
            if (Rb != null && !Rb.isKinematic)
            {
                Rb.velocity = Vector3.zero;
                Rb.angularVelocity = Vector3.zero;
            }
            gameObject.SetActive(false);
        }

        public bool CanBeHitByPlayer(int playerSlot, float now)
        {
            if (playerSlot < 0 || playerSlot >= _lastPlayerHitTime.Length) return true;
            return (now - _lastPlayerHitTime[playerSlot]) >= ScrapCombatMath.PairHitCooldownSec;
        }

        public void RecordHitByPlayer(int playerSlot, float now)
        {
            if (playerSlot >= 0 && playerSlot < _lastPlayerHitTime.Length)
            {
                _lastPlayerHitTime[playerSlot] = now;
                LastAttackerSlot = playerSlot;
                LastAttackerTime = now;
            }
        }

        public void SetLaunchedConstraints(bool launched)
        {
            if (Rb == null) return;
            Rb.constraints = launched
                ? RigidbodyConstraints.None
                : (RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ);
        }

        private void OnCollisionEnter(Collision collision)
        {
            HandlePhysicalCollision(collision, allowEnemyEnemy: true);
        }

        private void OnCollisionStay(Collision collision)
        {
            // F-193: Continuous contact check so pushing, boosting, or grinding bumper-to-bumper
            // against an enemy still deals ram hits every PairHitCooldownSec instead of stalling at 0 dmg!
            HandlePhysicalCollision(collision, allowEnemyEnemy: false);
        }

        private void HandlePhysicalCollision(Collision collision, bool allowEnemyEnemy)
        {
            if (!IsActive || collision == null || collision.collider == null) return;
            ScrapGameManager mgr = ScrapGameManager.Instance;
            if (mgr == null) return;

            PlayerVehicleScript player = Decals.ResolvePlayer(collision.collider)
                ?? collision.transform.GetComponentInParent<PlayerVehicleScript>();
            if (player != null)
            {
                mgr.HandlePlayerEnemyCollision(player, this);
                return;
            }

            if (!allowEnemyEnemy) return;
            ScrapEnemyUnit otherEnemy = collision.transform.GetComponentInParent<ScrapEnemyUnit>();
            if (otherEnemy != null && otherEnemy != this && otherEnemy.IsActive && PoolIndex < otherEnemy.PoolIndex)
            {
                mgr.HandleEnemyEnemyCollision(this, otherEnemy);
            }
        }
    }
}
