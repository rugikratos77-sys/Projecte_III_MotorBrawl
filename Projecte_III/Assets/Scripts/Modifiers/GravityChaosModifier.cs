using System.Collections;
using System.Collections.Generic;
using MotorBrawl.Core;
using UnityEngine;

namespace MotorBrawl.Modifiers
{
    /// <summary>
    /// Gravity Chaos modifier item: spawns a short-range black hole with a space-distortion shader,
    /// a visible glowing range aura, and inward-sucked particles. Pulls only nearby rival cars
    /// inside its short absorption radius (excluding the activator), then explodes and launches
    /// caught rivals in random directions.
    /// </summary>
    public class GravityChaosModifier : MonoBehaviour
    {
        [Header("Gravity Chaos Settings")]
        [SerializeField] public float pullDuration = GravityChaosEngine.DefaultPullDuration;
        [SerializeField] public float pullRadius = GravityChaosEngine.DefaultPullRadius;
        [SerializeField] public float pullSpeed = GravityChaosEngine.DefaultPullSpeed;
        [SerializeField] public float minLaunchSpeed = GravityChaosEngine.DefaultMinLaunchSpeed;
        [SerializeField] public float maxLaunchSpeed = GravityChaosEngine.DefaultMaxLaunchSpeed;
        [SerializeField] public float minUpwardLaunch = GravityChaosEngine.DefaultMinUpwardLaunch;
        [SerializeField] public float maxUpwardLaunch = GravityChaosEngine.DefaultMaxUpwardLaunch;

        [ContextMenu("SetGravityChaosModifier")]
        public void SetGravityChaosModifier()
        {
            RandomModifierGet.ModifierTypes modType = RandomModifierGet.ModifierTypes.GRAVITY_CHAOS;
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
                Debug.LogWarning("[GravityChaos] PlayersHUD not found.");
            }
        }

        /// <summary>
        /// Spawns the short-range Gravity Chaos singularity at the activator's position and begins
        /// absorbing nearby rival cars inside pullRadius (excluding the activator).
        /// Returns the spawned singularity controller.
        /// </summary>
        public GravityChaosSingularity Activate(List<Rigidbody> explicitTargets = null, int? seed = null)
        {
            return ActivateInternal(explicitTargets, seed, explicitOrigin: null);
        }

        /// <summary>
        /// F-141: Spawns the Gravity Chaos singularity visual/audio at Host's exact world origin on Online Clients
        /// with zero local rival physics overrides so kinematic Client car interpolation stays silky smooth.
        /// </summary>
        public GravityChaosSingularity ActivateNetworkMirror(Vector3 explicitOrigin, int? seed = null)
        {
            return ActivateInternal(new List<Rigidbody>(), seed, explicitOrigin);
        }

        private GravityChaosSingularity ActivateInternal(List<Rigidbody> explicitTargets, int? seed, Vector3? explicitOrigin)
        {
            Rigidbody selfRb = GetComponent<Rigidbody>();
            PlayerVehicleScript selfVehicle = GetComponent<PlayerVehicleScript>();
            List<Rigidbody> rawTargets = explicitTargets ?? CollectAllActiveRivalRigidbodies(selfRb);
            List<Rigidbody> candidateTargets = new List<Rigidbody>(rawTargets.Count);
            for (int i = 0; i < rawTargets.Count; i++)
            {
                Rigidbody rb = rawTargets[i];
                if (rb == null || rb == selfRb || rb.transform == transform) continue;
                candidateTargets.Add(rb);
            }

            Vector3 singularityCenter = explicitOrigin.HasValue ? explicitOrigin.Value : ComputeSingularityCenter(candidateTargets);
            int actualSeed = seed ?? UnityEngine.Random.Range(1, int.MaxValue);

            if (MotorBrawl.Online.OnlineMultiplayerManager.Instance != null && MotorBrawl.Online.OnlineMultiplayerManager.Instance.IsHost)
            {
                PlayerData pd = GetComponentInParent<PlayerData>();
                MotorBrawl.Online.OnlineMultiplayerManager.Instance.BroadcastItemEvent(new OnlineItemEventPacket
                {
                    EventType = OnlineItemEventType.GravityChaos,
                    CasterSlot = (byte)(pd != null ? pd.id : 0),
                    Origin = singularityCenter,
                    Seed = actualSeed
                });
            }

            GameObject host = new GameObject("GravityChaosSingularity");
            host.transform.position = singularityCenter;

            bool isDerby = GameModeConfig.IsDerbyArena;
            float baseRadius = pullRadius > 0f ? pullRadius : GravityChaosEngine.DefaultPullRadius;
            float effDuration = isDerby ? pullDuration * DerbyArenaEngine.DerbyBlackHolePullDurationMultiplier : pullDuration;
            float effRadius = isDerby ? baseRadius * DerbyArenaEngine.DerbyBlackHoleRadiusMultiplier : baseRadius;
            float effPullSpeed = isDerby ? pullSpeed * DerbyArenaEngine.DerbyBlackHolePullSpeedMultiplier : pullSpeed;
            float effMinLaunch = isDerby ? minLaunchSpeed * DerbyArenaEngine.DerbyBlackHoleLaunchMultiplier : minLaunchSpeed;
            float effMaxLaunch = isDerby ? maxLaunchSpeed * DerbyArenaEngine.DerbyBlackHoleLaunchMultiplier : maxLaunchSpeed;
            float effMinUp = isDerby ? minUpwardLaunch * DerbyArenaEngine.DerbyBlackHoleUpwardMultiplier : minUpwardLaunch;
            float effMaxUp = isDerby ? maxUpwardLaunch * DerbyArenaEngine.DerbyBlackHoleUpwardMultiplier : maxUpwardLaunch;

            GravityChaosSingularity singularity = host.AddComponent<GravityChaosSingularity>();
            singularity.Begin(
                singularityCenter,
                candidateTargets,
                effDuration,
                effPullSpeed,
                effMinLaunch,
                effMaxLaunch,
                effMinUp,
                effMaxUp,
                actualSeed,
                effRadius,
                selfVehicle != null ? selfVehicle.playerNum : -1);

            if (isDerby)
                MotorBrawl.Derby.DerbyArenaManager.TriggerCameraShake(0.85f, 0.35f);

            return singularity;
        }

        private List<Rigidbody> CollectAllActiveRivalRigidbodies(Rigidbody selfRb)
        {
            if (MotorBrawl.Core.GameModeConfig.IsScrapMode)
                return MotorBrawl.Scrap.ScrapItemBridge.CollectActiveEnemyRigidbodies();

            List<Rigidbody> list = new List<Rigidbody>();

            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            if (pmObj != null)
            {
                PlayersManager pm = pmObj.GetComponent<PlayersManager>();
                if (pm != null && pm.players != null)
                {
                    for (int i = 0; i < pm.players.Length; i++)
                    {
                        Transform p = pm.GetPlayer(i);
                        if (p == null || p == transform) continue;
                        if (p.parent != null && !p.parent.gameObject.activeSelf) continue;
                        if (!p.gameObject.activeInHierarchy) continue;

                        Rigidbody rb = p.GetComponent<Rigidbody>();
                        if (rb != null && rb != selfRb) list.Add(rb);
                    }
                    return list;
                }
            }

            return list;
        }

        private Vector3 ComputeSingularityCenter(List<Rigidbody> targets)
        {
            // Spawn directly at the triggering player's exact world position (elevated slightly for clean visual readability)
            Vector3 triggerPos = transform.position;
            return new Vector3(triggerPos.x, triggerPos.y + 1.4f, triggerPos.z);
        }
    }

    public class GravityChaosSingularity : MonoBehaviour
    {
        public GravityChaosEngine Engine { get; private set; }
        public bool HasExploded => Engine != null && Engine.Phase == GravityChaosPhase.Exploded;
        public float PullRadius => _pullRadius;
        public int CaughtTargetCount => _caughtTargets.Count;

        private readonly List<Rigidbody> _candidates = new List<Rigidbody>();
        private readonly List<Rigidbody> _caughtTargets = new List<Rigidbody>();
        private readonly HashSet<Rigidbody> _caughtSet = new HashSet<Rigidbody>();
        private readonly List<PlayerVehicleScript> _lockedVehicles = new List<PlayerVehicleScript>();

        private float _pullRadius = GravityChaosEngine.DefaultPullRadius;
        private float _pullSpeed;
        private float _minLaunchSpeed;
        private float _maxLaunchSpeed;
        private float _minUpwardLaunch;
        private float _maxUpwardLaunch;
        private int _casterPlayerNum = -1;

        private Transform _blackHoleSphere;
        private Transform _auraFillDisk;
        private Transform _auraDome;
        private LineRenderer _auraRimLine;
        private Material _blackHoleMat;
        private Material _auraFillMat;
        private Material _auraRimMat;
        private Material _auraDomeMat;
        private ParticleSystem _suctionParticles;

        private static Material _sharedSuctionParticleMat;
        private static Material _sharedBurstParticleMat;

        public void Begin(
            Vector3 center,
            List<Rigidbody> candidates,
            float pullDuration,
            float pullSpeed,
            float minLaunchSpeed,
            float maxLaunchSpeed,
            float minUpwardLaunch,
            float maxUpwardLaunch,
            int? seed = null,
            float pullRadius = GravityChaosEngine.DefaultPullRadius,
            int casterPlayerNum = -1)
        {
            transform.position = center;
            _pullRadius = pullRadius > 0f ? pullRadius : GravityChaosEngine.DefaultPullRadius;
            _pullSpeed = pullSpeed;
            _minLaunchSpeed = minLaunchSpeed;
            _maxLaunchSpeed = maxLaunchSpeed;
            _minUpwardLaunch = minUpwardLaunch;
            _maxUpwardLaunch = maxUpwardLaunch;
            _casterPlayerNum = casterPlayerNum;

            _candidates.Clear();
            _caughtTargets.Clear();
            _caughtSet.Clear();
            _lockedVehicles.Clear();

            Engine = new GravityChaosEngine();
            Engine.Begin(center, pullDuration, seed, _pullRadius);

            if (candidates != null)
            {
                for (int i = 0; i < candidates.Count; i++)
                {
                    Rigidbody rb = candidates[i];
                    if (rb == null) continue;
                    _candidates.Add(rb);
                    if (Engine.IsWithinPullRange(rb.transform.position))
                        CaptureTarget(rb);
                }
            }

            BuildBlackHoleVisuals();
            PlaySfxSafe("CountdownNumbers_SFX", 0.7f);
        }

        private void CaptureTarget(Rigidbody rb)
        {
            if (rb == null || !_caughtSet.Add(rb)) return;
            _caughtTargets.Add(rb);

            PlayerVehicleScript v = rb.GetComponent<PlayerVehicleScript>();
            if (v != null)
            {
                v.dashCollided = true;
                _lockedVehicles.Add(v);

                if (_casterPlayerNum >= 0 && MotorBrawl.CrownRush.CrownRushManager.Instance != null)
                    MotorBrawl.CrownRush.CrownRushManager.Instance.NotifyPlayerAttacked(_casterPlayerNum, v.playerNum);
            }
        }

        private void FixedUpdate()
        {
            if (Engine == null || Engine.Phase != GravityChaosPhase.Pulling)
                return;

            // Dynamically absorb ONLY rivals inside the visible short-range aura!
            for (int i = 0; i < _candidates.Count; i++)
            {
                Rigidbody rb = _candidates[i];
                if (rb == null || !rb.gameObject.activeInHierarchy) continue;

                if (Engine.IsWithinPullRange(rb.position))
                {
                    CaptureTarget(rb);
                }

                if (_caughtSet.Contains(rb) && !rb.isKinematic)
                {
                    Vector3 desiredVel = Engine.ComputePullVelocity(rb.position, _pullSpeed);
                    if (desiredVel.sqrMagnitude > 0.0001f)
                        rb.velocity = Vector3.Lerp(rb.velocity, desiredVel, Mathf.Clamp01(Time.fixedDeltaTime * 7.5f));
                }
            }

            bool detonated = Engine.Step(Time.fixedDeltaTime);
            if (detonated)
            {
                DetonateAndLaunchAll();
            }
        }

        private void Update()
        {
            if (Engine == null || _blackHoleSphere == null) return;

            if (Engine.Phase == GravityChaosPhase.Pulling)
            {
                float progress = Engine.NormalizedPullProgress;
                float pulse = 1f + 0.14f * Mathf.Sin(Time.time * Mathf.Lerp(10f, 28f, progress));
                float scale = Mathf.Lerp(1.2f, 2.8f, progress) * pulse;
                _blackHoleSphere.localScale = Vector3.one * scale;
                _blackHoleSphere.Rotate(Vector3.up, Time.deltaTime * Mathf.Lerp(120f, 420f, progress), Space.World);

                if (_blackHoleMat != null && _blackHoleMat.HasProperty("_Pulse"))
                    _blackHoleMat.SetFloat("_Pulse", Mathf.Lerp(0.9f, 2.2f, progress));

                float auraPulse = 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.Lerp(9f, 22f, progress));
                if (_auraFillMat != null)
                {
                    Color fillCol = new Color(0.58f, 0.18f, 0.96f, Mathf.Lerp(0.18f, 0.34f, auraPulse));
                    _auraFillMat.color = fillCol;
                    if (_auraFillMat.HasProperty("_BaseColor")) _auraFillMat.SetColor("_BaseColor", fillCol);
                }
                if (_auraRimMat != null)
                {
                    Color rimCol = Color.Lerp(
                        new Color(0.82f, 0.30f, 1.00f, 0.95f),
                        new Color(1.00f, 0.58f, 0.22f, 1.00f),
                        progress * 0.65f + auraPulse * 0.35f);
                    _auraRimMat.color = rimCol;
                    if (_auraRimMat.HasProperty("_BaseColor")) _auraRimMat.SetColor("_BaseColor", rimCol);
                }
                if (_auraDomeMat != null)
                {
                    Color domeCol = new Color(0.66f, 0.22f, 1.00f, Mathf.Lerp(0.06f, 0.13f, auraPulse));
                    _auraDomeMat.color = domeCol;
                    if (_auraDomeMat.HasProperty("_BaseColor")) _auraDomeMat.SetColor("_BaseColor", domeCol);
                }
            }
        }

        private void DetonateAndLaunchAll()
        {
            PlaySfxSafe("ExplodingBarrel_SFX", 0.85f);

            // Only launch rivals that were actually absorbed inside the short-range aura
            Vector3[] launches = Engine.ComputeRandomLaunchVelocities(
                _caughtTargets.Count,
                _minLaunchSpeed,
                _maxLaunchSpeed,
                _minUpwardLaunch,
                _maxUpwardLaunch);

            bool isDerby = GameModeConfig.IsDerbyArena;
            for (int i = 0; i < _caughtTargets.Count; i++)
            {
                Rigidbody rb = _caughtTargets[i];
                if (rb == null || !rb.gameObject.activeInHierarchy) continue;

                if (!rb.isKinematic)
                    rb.velocity = launches[i];
                PlayerVehicleScript v = rb.GetComponent<PlayerVehicleScript>();
                if (v != null)
                {
                    v.savedVelocity = launches[i];
                    if (isDerby)
                    {
                        // F-027: Grant flight stun & spin in Derby so wheel grip does NOT dampen the amplified Black Hole throw!
                        v.ApplyDerbyKnockbackStun(0.60f);
                        if (!rb.isKinematic)
                            rb.angularVelocity += new Vector3(0f, Random.Range(-11f, 11f), 0f);
                    }
                }
            }

            if (GameModeConfig.IsScrapMode)
            {
                MotorBrawl.Scrap.ScrapItemBridge.NotifyBlackHoleDetonated(_casterPlayerNum, transform.position, _pullRadius);
            }

            if (isDerby && _caughtTargets.Count > 0)
                MotorBrawl.Derby.DerbyArenaManager.TriggerCameraShake(1.25f, 0.34f);

            if (_suctionParticles != null)
                _suctionParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (_blackHoleSphere != null)
                _blackHoleSphere.gameObject.SetActive(false);
            if (_auraFillDisk != null)
                _auraFillDisk.gameObject.SetActive(false);
            if (_auraDome != null)
                _auraDome.gameObject.SetActive(false);
            if (_auraRimLine != null)
                _auraRimLine.gameObject.SetActive(false);

            SpawnChaosExplosionBurst(transform.position);
            if (GameModeConfig.IsDerbyArena)
                MotorBrawl.Derby.DerbyArenaManager.TriggerCameraShake(1.45f, 0.4f);
            StartCoroutine(ReleaseLocksAndCleanup());
        }

        private IEnumerator ReleaseLocksAndCleanup()
        {
            yield return new WaitForSeconds(0.2f);
            foreach (PlayerVehicleScript v in _lockedVehicles)
            {
                if (v != null)
                    v.dashCollided = false;
            }
            yield return new WaitForSeconds(0.7f);
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (_blackHoleMat != null) { Destroy(_blackHoleMat); _blackHoleMat = null; }
            if (_auraFillMat != null) { Destroy(_auraFillMat); _auraFillMat = null; }
            if (_auraRimMat != null) { Destroy(_auraRimMat); _auraRimMat = null; }
            if (_auraDomeMat != null) { Destroy(_auraDomeMat); _auraDomeMat = null; }

            // Safety release if destroyed early (e.g., scene unload)
            foreach (PlayerVehicleScript v in _lockedVehicles)
            {
                if (v != null)
                    v.dashCollided = false;
            }
        }

        private static void ConfigureTransparentUnlit(Material mat, Color color, int renderQueueOffset = 0)
        {
            if (mat.HasProperty("_Surface"))
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + renderQueueOffset;
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        }

        private void BuildBlackHoleVisuals()
        {
            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Sprites/Default")
                ?? Shader.Find("Standard");

            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "BlackHoleCore";
            DestroyImmediate(sphere.GetComponent<Collider>());
            sphere.transform.SetParent(transform, false);
            sphere.transform.localScale = Vector3.one * 2.2f;
            _blackHoleSphere = sphere.transform;

            Shader bhShader = Shader.Find("MotorBrawl/URP/BlackHoleDistortion") ?? unlitShader;
            _blackHoleMat = new Material(bhShader);
            sphere.GetComponent<Renderer>().sharedMaterial = _blackHoleMat;

            // 1. Visible translucent ground aura disk showing exact absorption range
            GameObject auraFill = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            auraFill.name = "BlackHoleAuraFill";
            DestroyImmediate(auraFill.GetComponent<Collider>());
            auraFill.transform.SetParent(transform, false);
            auraFill.transform.localPosition = new Vector3(0f, -1.25f, 0f);
            auraFill.transform.localScale = new Vector3(_pullRadius * 2f, 0.04f, _pullRadius * 2f);
            _auraFillDisk = auraFill.transform;
            if (unlitShader != null)
            {
                _auraFillMat = new Material(unlitShader);
                ConfigureTransparentUnlit(_auraFillMat, new Color(0.58f, 0.18f, 0.96f, 0.24f), 0);
                Renderer fillR = auraFill.GetComponent<Renderer>();
                fillR.sharedMaterial = _auraFillMat;
                fillR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // 2. Crisp glowing circular range perimeter ring at exact _pullRadius
            GameObject rimObj = new GameObject("BlackHoleAuraRim");
            rimObj.transform.SetParent(transform, false);
            rimObj.transform.localPosition = new Vector3(0f, -1.12f, 0f);
            _auraRimLine = rimObj.AddComponent<LineRenderer>();
            _auraRimLine.useWorldSpace = false;
            _auraRimLine.loop = true;
            _auraRimLine.startWidth = 0.45f;
            _auraRimLine.endWidth = 0.45f;
            _auraRimLine.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _auraRimLine.receiveShadows = false;
            const int ringSegments = 48;
            _auraRimLine.positionCount = ringSegments;
            for (int i = 0; i < ringSegments; i++)
            {
                float rad = (i / (float)ringSegments) * Mathf.PI * 2f;
                _auraRimLine.SetPosition(i, new Vector3(Mathf.Cos(rad) * _pullRadius, 0f, Mathf.Sin(rad) * _pullRadius));
            }
            if (unlitShader != null)
            {
                _auraRimMat = new Material(unlitShader);
                ConfigureTransparentUnlit(_auraRimMat, new Color(0.86f, 0.34f, 1.00f, 0.95f), 2);
                _auraRimLine.sharedMaterial = _auraRimMat;
            }

            // 3. Subtle 3D translucent forcefield sphere matching _pullRadius
            GameObject dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dome.name = "BlackHoleAuraDome";
            DestroyImmediate(dome.GetComponent<Collider>());
            dome.transform.SetParent(transform, false);
            dome.transform.localPosition = Vector3.zero;
            dome.transform.localScale = Vector3.one * (_pullRadius * 2f);
            _auraDome = dome.transform;
            if (unlitShader != null)
            {
                _auraDomeMat = new Material(unlitShader);
                ConfigureTransparentUnlit(_auraDomeMat, new Color(0.66f, 0.22f, 1.00f, 0.09f), 1);
                Renderer domeR = dome.GetComponent<Renderer>();
                domeR.sharedMaterial = _auraDomeMat;
                domeR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // 4. Particles sucked radially inward from the aura rim toward the black hole center
            GameObject suctionObj = new GameObject("BlackHoleSuctionParticles");
            suctionObj.transform.SetParent(transform, false);
            _suctionParticles = suctionObj.AddComponent<ParticleSystem>();
            _suctionParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = _suctionParticles.main;
            main.playOnAwake = false;
            main.duration = 0.8f;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.50f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.55f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.75f, 0.25f, 1f, 1f),
                new Color(1f, 0.55f, 0.18f, 1f));

            var emission = _suctionParticles.emission;
            emission.rateOverTime = 80f;

            var shape = _suctionParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = Mathf.Max(2f, _pullRadius * 0.92f);
            shape.radiusThickness = 0.2f;

            var vel = _suctionParticles.velocityOverLifetime;
            vel.enabled = true;
            vel.radial = new ParticleSystem.MinMaxCurve(-22f);
            vel.orbitalY = new ParticleSystem.MinMaxCurve(4.5f);

            var renderer = suctionObj.GetComponent<ParticleSystemRenderer>();
            _sharedSuctionParticleMat = MotorBrawl.Visuals.CartoonParticleMaterials.GetSoftOrbMaterial(
                "BlackHoleSuction", new Color(0.88f, 0.48f, 1f, 1f), additive: true);
            renderer.sharedMaterial = _sharedSuctionParticleMat;

            _suctionParticles.Play();
        }

        private static void SpawnChaosExplosionBurst(Vector3 pos)
        {
            GameObject burstObj = new GameObject("GravityChaosExplosionFX");
            burstObj.transform.position = pos;
            ParticleSystem ps = burstObj.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.duration = 0.9f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(14f, 32f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 1.15f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.85f, 0.25f, 1f, 1f),
                new Color(1f, 0.6f, 0.12f, 1f));

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 80) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.8f;

            var renderer = burstObj.GetComponent<ParticleSystemRenderer>();
            _sharedBurstParticleMat = MotorBrawl.Visuals.CartoonParticleMaterials.GetSparkBurstMaterial(
                "BlackHoleBurst", new Color(0.95f, 0.55f, 1f, 1f), additive: true);
            renderer.sharedMaterial = _sharedBurstParticleMat;

            ps.Play();
            Destroy(burstObj, 2.2f);
        }

        private static void PlaySfxSafe(string sfxName, float pitch = -1f)
        {
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX(sfxName, pitch);
        }
    }
}
