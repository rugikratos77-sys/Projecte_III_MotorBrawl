using System.Collections;
using MotorBrawl.Core;
using UnityEngine;

namespace MotorBrawl.Modifiers
{
    /// <summary>
    /// Shockwave modifier item: emits a radial blast around the car that pushes away
    /// nearby rivals with distance falloff (closer = stronger push), paired with a
    /// circular URP distortion shader dome and electric energy particles.
    /// </summary>
    public class ShockwaveModifier : MonoBehaviour
    {
        [Header("Shockwave Physics")]
        [SerializeField] public float radius = ShockwaveCalculator.DefaultRadius;
        [SerializeField] public float maxPushSpeed = ShockwaveCalculator.DefaultMaxPushSpeed;
        [SerializeField] public float minPushSpeed = ShockwaveCalculator.DefaultMinPushSpeed;
        [SerializeField] public float upwardBoost = ShockwaveCalculator.DefaultUpwardBoost;
        [SerializeField] public float knockbackOverrideTime = 0.35f;

        [Header("Shockwave Visuals")]
        [SerializeField] public float visualDuration = 0.42f;

        private readonly System.Collections.Generic.List<PlayerVehicleScript> _lockedVehicles =
            new System.Collections.Generic.List<PlayerVehicleScript>();

        private void OnDisable()
        {
            ReleaseAllLockedVehicles();
        }

        private void OnDestroy()
        {
            ReleaseAllLockedVehicles();
        }

        private void ReleaseAllLockedVehicles()
        {
            for (int i = 0; i < _lockedVehicles.Count; i++)
            {
                if (_lockedVehicles[i] != null)
                    _lockedVehicles[i].dashCollided = false;
            }
            _lockedVehicles.Clear();
        }

        [ContextMenu("SetShockwaveModifier")]
        public void SetShockwaveModifier()
        {
            RandomModifierGet.ModifierTypes modType = RandomModifierGet.ModifierTypes.SHOCKWAVE;
            RandomModifierGet modGetter = GetComponent<RandomModifierGet>();
            if (modGetter == null) return;
            modGetter.ResetModifiers();
            modGetter.SetModifier(modType);

            try
            {
                int playerId = GetComponentInParent<PlayerData>().id;
                GameObject.Find("HUD").GetComponentInChildren<PlayersHUDManager>().GetPlayerHUD(playerId).SetModifierImage((int)modType);
            }
            catch
            {
                Debug.LogWarning("[Shockwave] PlayersHUD not found.");
            }
        }

        /// <summary>
        /// Triggers the radial shockwave around this vehicle, pushing all nearby rivals away.
        /// Returns the number of rivals pushed.
        /// </summary>
        public int Activate()
        {
            bool isDerby = GameModeConfig.IsDerbyArena;
            float effectiveRadius = isDerby ? radius * DerbyArenaEngine.DerbyShockwaveRadiusMultiplier : radius;
            float effectiveMaxPush = isDerby ? maxPushSpeed * DerbyArenaEngine.DerbyShockwaveForceMultiplier : maxPushSpeed;
            float effectiveMinPush = isDerby ? minPushSpeed * DerbyArenaEngine.DerbyShockwaveForceMultiplier : minPushSpeed;
            float effectiveUpward = isDerby ? upwardBoost * DerbyArenaEngine.DerbyShockwaveUpwardMultiplier : upwardBoost;
            float effectiveLock = isDerby ? knockbackOverrideTime * DerbyArenaEngine.DerbyShockwaveLockMultiplier : knockbackOverrideTime;

            Vector3 origin = transform.position;
            PlaySfxSafe("ExplodingBarrel_SFX", isDerby ? 1.15f : 1.38f);
            SpawnShockwaveVisual(origin, effectiveRadius, isDerby ? visualDuration * 1.25f : visualDuration);
            if (isDerby)
                MotorBrawl.Derby.DerbyArenaManager.TriggerCameraShake(1.25f, 0.34f);

            if (MotorBrawl.Online.OnlineMultiplayerManager.Instance != null && MotorBrawl.Online.OnlineMultiplayerManager.Instance.IsHost)
            {
                PlayerData pd = GetComponentInParent<PlayerData>();
                MotorBrawl.Online.OnlineMultiplayerManager.Instance.BroadcastItemEvent(new OnlineItemEventPacket
                {
                    EventType = OnlineItemEventType.Shockwave,
                    CasterSlot = (byte)(pd != null ? pd.id : 0),
                    Origin = origin,
                    Seed = 0
                });
            }

            int pushedCount = 0;

            // F-187: In SCRAP co-op mode, Shockwave blasts enemies cleanly and NEVER launches allied players!
            if (MotorBrawl.Core.GameModeConfig.IsScrapMode)
            {
                PlayerVehicleScript casterPv = GetComponent<PlayerVehicleScript>();
                int casterSlot = casterPv != null ? casterPv.playerNum : 0;
                return MotorBrawl.Scrap.ScrapItemBridge.ApplyShockwaveToEnemies(casterSlot, origin, effectiveRadius);
            }

            // Push registered PlayersManager rivals first
            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            if (pmObj != null)
            {
                PlayersManager pm = pmObj.GetComponent<PlayersManager>();
                if (pm != null && pm.players != null)
                {
                    for (int i = 0; i < pm.players.Length; i++)
                    {
                        Transform rival = pm.GetPlayer(i);
                        if (rival == null || rival == transform) continue;
                        if (rival.parent != null && !rival.parent.gameObject.activeSelf) continue;
                        if (!rival.gameObject.activeInHierarchy) continue;

                        if (ApplyShockwaveToTarget(origin, rival, effectiveRadius, effectiveMaxPush, effectiveMinPush, effectiveUpward, effectiveLock))
                            pushedCount++;
                    }
                    return pushedCount;
                }
            }

            // Fallback for standalone/PlayMode physics tests without PlayersManager: scan nearby Rigidbodies
            Collider[] hits = Physics.OverlapSphere(origin, effectiveRadius);
            var processed = new System.Collections.Generic.HashSet<Rigidbody>();
            foreach (Collider hit in hits)
            {
                Rigidbody rb = hit.attachedRigidbody;
                if (rb == null || rb.transform == transform || processed.Contains(rb))
                    continue;
                processed.Add(rb);
                if (ApplyShockwaveToTarget(origin, rb.transform, effectiveRadius, effectiveMaxPush, effectiveMinPush, effectiveUpward, effectiveLock))
                    pushedCount++;
            }

            return pushedCount;
        }

        private bool ApplyShockwaveToTarget(
            Vector3 origin,
            Transform target,
            float effectiveRadius,
            float effectiveMaxPush,
            float effectiveMinPush,
            float effectiveUpward,
            float effectiveLock)
        {
            Vector3 pushVelocity = ShockwaveCalculator.ComputePushVelocity(
                origin,
                target.position,
                effectiveRadius,
                effectiveMaxPush,
                effectiveMinPush,
                effectiveUpward);

            if (pushVelocity.sqrMagnitude <= 0.0001f)
                return false;

            Rigidbody rb = target.GetComponent<Rigidbody>();
            if (rb == null) return false;

            PlayerVehicleScript rivalVehicle = target.GetComponent<PlayerVehicleScript>();
            if (rivalVehicle != null)
            {
                rivalVehicle.dashCollided = true;
                rivalVehicle.savedVelocity = pushVelocity;
                if (!_lockedVehicles.Contains(rivalVehicle))
                    _lockedVehicles.Add(rivalVehicle);
                if (GameModeConfig.IsDerbyArena)
                {
                    // F-027: Grant flight stun in Derby so wheel grip & speed clamp do NOT brake the amplified Force Field throw!
                    rivalVehicle.ApplyDerbyKnockbackStun(Mathf.Max(0.55f, effectiveLock));
                    if (!rb.isKinematic)
                        rb.angularVelocity += new Vector3(0f, Random.Range(-9f, 9f), 0f);
                }
                StartCoroutine(ReleaseKnockbackLock(rivalVehicle, effectiveLock));

                if (MotorBrawl.CrownRush.CrownRushManager.Instance != null)
                {
                    PlayerVehicleScript selfVehicle = GetComponent<PlayerVehicleScript>();
                    if (selfVehicle != null)
                        MotorBrawl.CrownRush.CrownRushManager.Instance.NotifyPlayerAttacked(selfVehicle.playerNum, rivalVehicle.playerNum);
                }
            }

            if (!rb.isKinematic)
                rb.velocity = pushVelocity;
            return true;
        }

        private IEnumerator ReleaseKnockbackLock(PlayerVehicleScript vehicle, float duration)
        {
            yield return new WaitForSeconds(duration);
            if (vehicle != null)
                vehicle.dashCollided = false;
            _lockedVehicles.Remove(vehicle);
        }

        private static Material _sharedShockwaveParticleMat;

        private static void SpawnShockwaveVisual(Vector3 origin, float maxRadius, float duration)
        {
            GameObject fxRoot = new GameObject("ShockwaveFX");
            fxRoot.transform.position = origin + Vector3.up * 0.6f;

            // 1. Expanding distortion dome using custom URP ShockwaveDistortion shader
            GameObject dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dome.name = "ShockwaveDistortionDome";
            DestroyImmediate(dome.GetComponent<Collider>());
            dome.transform.SetParent(fxRoot.transform, false);
            dome.transform.localScale = Vector3.one * 1.2f;

            Shader distShader = Shader.Find("MotorBrawl/URP/ShockwaveDistortion")
                ?? Shader.Find("Universal Render Pipeline/Unlit");
            Material mat = new Material(distShader);
            dome.GetComponent<Renderer>().sharedMaterial = mat;

            ShockwaveVisualRunner runner = fxRoot.AddComponent<ShockwaveVisualRunner>();
            runner.Initialize(dome.transform, mat, maxRadius * 1.6f, duration);

            // 2. Energy ring particles blasting outward
            GameObject psObj = new GameObject("ShockwaveParticles");
            psObj.transform.SetParent(fxRoot.transform, false);
            ParticleSystem ps = psObj.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.duration = duration;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.42f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(maxRadius * 1.0f, maxRadius * 1.65f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.65f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.2f, 0.92f, 1f, 1f),
                new Color(0.85f, 0.98f, 1f, 1f));

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 64) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.8f;
            shape.rotation = new Vector3(90f, 0f, 0f);

            var psRenderer = psObj.GetComponent<ParticleSystemRenderer>();
            _sharedShockwaveParticleMat = MotorBrawl.Visuals.CartoonParticleMaterials.GetSparkBurstMaterial(
                "ShockwaveBurst", new Color(0.55f, 0.96f, 1f, 1f), additive: true);
            psRenderer.sharedMaterial = _sharedShockwaveParticleMat;

            ps.Play();
            Destroy(fxRoot, duration + 1.2f);
        }

        private static void PlaySfxSafe(string sfxName, float pitch = -1f)
        {
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX(sfxName, pitch);
        }
    }

    public class ShockwaveVisualRunner : MonoBehaviour
    {
        private Transform _dome;
        private Material _material;
        private float _targetScale;
        private float _duration;
        private float _elapsed;

        public void Initialize(Transform dome, Material mat, float targetScale, float duration)
        {
            _dome = dome;
            _material = mat;
            _targetScale = targetScale;
            _duration = Mathf.Max(0.1f, duration);
            _elapsed = 0f;
        }

        private void Update()
        {
            if (_dome == null) return;
            _elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_elapsed / _duration);
            float easeOut = 1f - Mathf.Pow(1f - t, 2.2f);

            float currentScale = Mathf.Lerp(1.2f, _targetScale, easeOut);
            _dome.localScale = new Vector3(currentScale, currentScale * 0.42f, currentScale);

            if (_material != null && _material.HasProperty("_Progress"))
            {
                _material.SetFloat("_Progress", t);
            }
        }

        private void OnDestroy()
        {
            if (_material != null)
            {
                Destroy(_material);
                _material = null;
            }
        }
    }
}
