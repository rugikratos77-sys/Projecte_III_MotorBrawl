using System.Collections;
using System.Collections.Generic;
using MotorBrawl.Core;
using UnityEngine;

namespace MotorBrawl.Modifiers
{
    /// <summary>
    /// Gravity Chaos modifier item: spawns a brief black hole with a space-distortion shader
    /// and inward-sucked particles. Pulls rival cars (excluding the activator) to one point
    /// briefly, allowing chain collisions (and Hot Potato bomb swaps), then explodes
    /// launching rivals in random directions.
    /// </summary>
    public class GravityChaosModifier : MonoBehaviour
    {
        [Header("Gravity Chaos Settings")]
        [SerializeField] public float pullDuration = GravityChaosEngine.DefaultPullDuration;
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
        /// Spawns the Gravity Chaos singularity and begins pulling rival cars (excluding the activator).
        /// Returns the spawned singularity controller.
        /// </summary>
        public GravityChaosSingularity Activate(List<Rigidbody> explicitTargets = null, int? seed = null)
        {
            Rigidbody selfRb = GetComponent<Rigidbody>();
            List<Rigidbody> rawTargets = explicitTargets ?? CollectAllActiveRivalRigidbodies(selfRb);
            List<Rigidbody> targets = new List<Rigidbody>(rawTargets.Count);
            for (int i = 0; i < rawTargets.Count; i++)
            {
                Rigidbody rb = rawTargets[i];
                if (rb == null || rb == selfRb || rb.transform == transform) continue;
                targets.Add(rb);

                if (MotorBrawl.CrownRush.CrownRushManager.Instance != null)
                {
                    PlayerVehicleScript selfVehicle = GetComponent<PlayerVehicleScript>();
                    PlayerVehicleScript rivalVehicle = rb.GetComponent<PlayerVehicleScript>();
                    if (selfVehicle != null && rivalVehicle != null)
                        MotorBrawl.CrownRush.CrownRushManager.Instance.NotifyPlayerAttacked(selfVehicle.playerNum, rivalVehicle.playerNum);
                }
            }

            Vector3 singularityCenter = ComputeSingularityCenter(targets);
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

            GravityChaosSingularity singularity = host.AddComponent<GravityChaosSingularity>();
            singularity.Begin(
                singularityCenter,
                targets,
                pullDuration,
                pullSpeed,
                minLaunchSpeed,
                maxLaunchSpeed,
                minUpwardLaunch,
                maxUpwardLaunch,
                actualSeed);

            return singularity;
        }

        private List<Rigidbody> CollectAllActiveRivalRigidbodies(Rigidbody selfRb)
        {
            List<Rigidbody> list = new List<Rigidbody>();

            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            if (pmObj != null)
            {
                PlayersManager pm = pmObj.GetComponent<PlayersManager>();
                if (pm != null && pm.players != null)
                {
                    int limit = Mathf.Min(pm.numOfPlayers, pm.players.Length);
                    for (int i = 0; i < limit; i++)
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

        private readonly List<Rigidbody> _targets = new List<Rigidbody>();
        private readonly List<PlayerVehicleScript> _lockedVehicles = new List<PlayerVehicleScript>();

        private float _pullSpeed;
        private float _minLaunchSpeed;
        private float _maxLaunchSpeed;
        private float _minUpwardLaunch;
        private float _maxUpwardLaunch;

        private Transform _blackHoleSphere;
        private Material _blackHoleMat;
        private ParticleSystem _suctionParticles;

        public void Begin(
            Vector3 center,
            List<Rigidbody> targets,
            float pullDuration,
            float pullSpeed,
            float minLaunchSpeed,
            float maxLaunchSpeed,
            float minUpwardLaunch,
            float maxUpwardLaunch,
            int? seed = null)
        {
            transform.position = center;
            _pullSpeed = pullSpeed;
            _minLaunchSpeed = minLaunchSpeed;
            _maxLaunchSpeed = maxLaunchSpeed;
            _minUpwardLaunch = minUpwardLaunch;
            _maxUpwardLaunch = maxUpwardLaunch;

            _targets.Clear();
            _lockedVehicles.Clear();
            if (targets != null)
            {
                foreach (Rigidbody rb in targets)
                {
                    if (rb == null) continue;
                    _targets.Add(rb);
                    PlayerVehicleScript v = rb.GetComponent<PlayerVehicleScript>();
                    if (v != null)
                    {
                        v.dashCollided = true;
                        _lockedVehicles.Add(v);
                    }
                }
            }

            Engine = new GravityChaosEngine();
            Engine.Begin(center, pullDuration, seed);

            BuildBlackHoleVisuals();
            PlaySfxSafe("CountdownNumbers_SFX", 0.7f);
        }

        private void FixedUpdate()
        {
            if (Engine == null || Engine.Phase != GravityChaosPhase.Pulling)
                return;

            // Pull every car (activator included) toward the singularity center
            for (int i = 0; i < _targets.Count; i++)
            {
                Rigidbody rb = _targets[i];
                if (rb == null || !rb.gameObject.activeInHierarchy) continue;

                Vector3 desiredVel = Engine.ComputePullVelocity(rb.position, _pullSpeed);
                rb.velocity = Vector3.Lerp(rb.velocity, desiredVel, Mathf.Clamp01(Time.fixedDeltaTime * 7.5f));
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
                {
                    _blackHoleMat.SetFloat("_Pulse", Mathf.Lerp(0.9f, 2.2f, progress));
                }
            }
        }

        private void DetonateAndLaunchAll()
        {
            PlaySfxSafe("ExplodingBarrel_SFX", 0.85f);

            Vector3[] launches = Engine.ComputeRandomLaunchVelocities(
                _targets.Count,
                _minLaunchSpeed,
                _maxLaunchSpeed,
                _minUpwardLaunch,
                _maxUpwardLaunch);

            for (int i = 0; i < _targets.Count; i++)
            {
                Rigidbody rb = _targets[i];
                if (rb == null || !rb.gameObject.activeInHierarchy) continue;

                rb.velocity = launches[i];
                PlayerVehicleScript v = rb.GetComponent<PlayerVehicleScript>();
                if (v != null)
                {
                    v.savedVelocity = launches[i];
                }
            }

            if (_suctionParticles != null)
                _suctionParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (_blackHoleSphere != null)
                _blackHoleSphere.gameObject.SetActive(false);

            SpawnChaosExplosionBurst(transform.position);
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
            // Safety release if destroyed early (e.g., scene unload)
            foreach (PlayerVehicleScript v in _lockedVehicles)
            {
                if (v != null)
                    v.dashCollided = false;
            }
        }

        private void BuildBlackHoleVisuals()
        {
            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "BlackHoleCore";
            DestroyImmediate(sphere.GetComponent<Collider>());
            sphere.transform.SetParent(transform, false);
            sphere.transform.localScale = Vector3.one * 2.2f;
            _blackHoleSphere = sphere.transform;

            Shader bhShader = Shader.Find("MotorBrawl/URP/BlackHoleDistortion")
                ?? Shader.Find("Universal Render Pipeline/Unlit");
            _blackHoleMat = new Material(bhShader);
            sphere.GetComponent<Renderer>().material = _blackHoleMat;

            // Particles sucked radially inward toward the black hole center
            GameObject suctionObj = new GameObject("BlackHoleSuctionParticles");
            suctionObj.transform.SetParent(transform, false);
            _suctionParticles = suctionObj.AddComponent<ParticleSystem>();
            _suctionParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = _suctionParticles.main;
            main.playOnAwake = false;
            main.duration = 0.8f;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.55f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.55f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.75f, 0.25f, 1f, 1f),
                new Color(1f, 0.55f, 0.18f, 1f));

            var emission = _suctionParticles.emission;
            emission.rateOverTime = 80f;

            var shape = _suctionParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 9f;
            shape.radiusThickness = 0.25f;

            var vel = _suctionParticles.velocityOverLifetime;
            vel.enabled = true;
            vel.radial = new ParticleSystem.MinMaxCurve(-22f);
            vel.orbitalY = new ParticleSystem.MinMaxCurve(4.5f);

            var renderer = suctionObj.GetComponent<ParticleSystemRenderer>();
            Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Sprites/Default");
            if (pShader != null)
            {
                Material pMat = new Material(pShader);
                Color pCol = new Color(0.85f, 0.35f, 1f, 1f);
                pMat.color = pCol;
                if (pMat.HasProperty("_BaseColor")) pMat.SetColor("_BaseColor", pCol);
                renderer.material = pMat;
            }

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
            Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Sprites/Default");
            if (pShader != null)
            {
                Material pMat = new Material(pShader);
                Color pCol = new Color(0.95f, 0.45f, 1f, 1f);
                pMat.color = pCol;
                if (pMat.HasProperty("_BaseColor")) pMat.SetColor("_BaseColor", pCol);
                renderer.material = pMat;
            }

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
