using System;
using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.Visuals;
using UnityEngine;

namespace MotorBrawl.Derby
{
    /// <summary>
    /// F-238: Periodic Volcanic Lava Geyser hazard for Volcano Crater Arena.
    /// Cycles smoothly: Idle -> Orange Rumble Warning (1.6s) -> Erupting Magma Plume (1.5s) launching cars skyward!
    /// </summary>
    public sealed class VolcanoGeyserBehaviour : MonoBehaviour
    {
        public float PhaseOffset;
        public Transform PlumeVisual;
        public Renderer RingRenderer;
        public Material IdleMat;
        public Material WarnMat;
        public Material EruptMat;

        private const float CycleSeconds = 8.5f;
        private const float WarnStart = 5.4f;
        private const float EruptStart = 7.0f;
        private const float GeyserRadius = 4.4f;
        private float _clock;
        private float _lastBlastCooldown;
        private bool _wasErupting;

        private void Start()
        {
            _clock = PhaseOffset;
        }

        private void Update()
        {
            if (DerbyArenaManager.Instance == null || !DerbyArenaManager.Instance.HasDerbyMatchStarted())
            {
                if (PlumeVisual != null) PlumeVisual.gameObject.SetActive(false);
                if (RingRenderer != null && IdleMat != null) RingRenderer.sharedMaterial = IdleMat;
                return;
            }

            _clock = (_clock + Time.deltaTime) % CycleSeconds;
            if (_lastBlastCooldown > 0f) _lastBlastCooldown -= Time.deltaTime;

            bool isWarning = _clock >= WarnStart && _clock < EruptStart;
            bool isErupting = _clock >= EruptStart;

            if (RingRenderer != null)
            {
                if (isErupting && EruptMat != null)
                    RingRenderer.sharedMaterial = EruptMat;
                else if (isWarning && WarnMat != null)
                    RingRenderer.sharedMaterial = (Mathf.FloorToInt(_clock * 10f) % 2 == 0) ? WarnMat : EruptMat;
                else if (IdleMat != null)
                    RingRenderer.sharedMaterial = IdleMat;
            }

            if (PlumeVisual != null)
            {
                PlumeVisual.gameObject.SetActive(isErupting);
                if (isErupting)
                {
                    float t = Mathf.Clamp01((_clock - EruptStart) / (CycleSeconds - EruptStart));
                    float h = Mathf.Sin(t * Mathf.PI) * 9.5f + 1.5f;
                    PlumeVisual.localScale = new Vector3(2.8f + 0.5f * Mathf.Sin(t * 20f), h, 2.8f + 0.5f * Mathf.Cos(t * 20f));
                    PlumeVisual.localPosition = new Vector3(0f, h * 0.5f, 0f);
                }
            }

            if (isErupting && !_wasErupting)
            {
                DerbyArenaManager.SpawnDerbySparkBurst(transform.position + Vector3.up * 1.4f, CartoonUITheme.HotOrange, CartoonUITheme.SunGold, 28, 15f);
                DerbyArenaManager.TriggerCameraShake(0.45f, 0.22f);
            }
            _wasErupting = isErupting;

            if (isErupting && _lastBlastCooldown <= 0f)
            {
                var cars = FindObjectsOfType<PlayerVehicleScript>();
                for (int i = 0; i < cars.Length; i++)
                {
                    PlayerVehicleScript car = cars[i];
                    if (car == null || !car.gameObject.activeInHierarchy) continue;
                    Vector3 d = car.transform.position - transform.position;
                    d.y = 0f;
                    if (d.magnitude <= GeyserRadius && car.transform.position.y < 4.5f)
                    {
                        Rigidbody rb = car.GetComponent<Rigidbody>();
                        if (rb != null && !rb.isKinematic)
                        {
                            Vector3 pushDir = d.sqrMagnitude > 0.04f ? d.normalized : Vector3.forward;
                            rb.velocity = new Vector3(pushDir.x * 16.5f, 16.0f, pushDir.z * 16.5f);
                            car.ApplyDerbyKnockbackStun(0.32f);
                            DerbyArenaManager.SpawnDerbySparkBurst(car.transform.position + Vector3.up, CartoonUITheme.HotOrange, CartoonUITheme.SunGold, 24, 14f);
                            _lastBlastCooldown = 0.45f;
                        }
                    }
                }
            }
        }
    }

    /// <summary>
    /// F-256: Absurd Comedy Pirate Galleon live chaos controller ("VAIXELL PIRATA"):
    /// - Giant Googly-Eyed Purple Kraken (wearing a tiny Captain's hat!) slamming giant suction-cup tentacles onto the deck!
    /// - Pirate Cannons firing Giant Bouncing Yellow Rubber Duckies (with pirate eyepatches & synthesized squeak-honk SFX!)
    /// - Center Jack-in-the-Box Giant Treasure Chest bursting golden doubloons & launching rivals!
    /// - Tipped Rum Barrels spilling bubbly 0.26x tipsy-drunk Rum Puddles!
    /// - Bobbing Giant Cartoon Parrot & circling Shark Fin slicing around the hull!
    /// </summary>
    public sealed class PirateComedyArenaBehaviour : MonoBehaviour
    {
        public static PirateComedyArenaBehaviour Instance { get; private set; }

        public Vector3[] RumPuddleCenters;
        public float RumPuddleRadius = 5.4f;

        public Transform KrakenHeadPivot;
        public Transform KrakenPupilL;
        public Transform KrakenPupilR;
        public Transform[] TentaclePivots;
        public GameObject[] TentacleWarnStrips;
        public Vector3[] TentacleHitCenters;
        public Transform TreasureChestLid;
        public Transform ParrotPivot;
        public Transform ParrotWingL;
        public Transform ParrotWingR;
        public Transform SharkOrbitPivot;
        public Transform[] SeaDuckies;

        public sealed class FlyingDuckyState
        {
            public Transform Root;
            public Vector3 Position;
            public Vector3 Velocity;
            public bool Active;
            public float LifeTimer;
        }

        public readonly List<FlyingDuckyState> Duckies = new List<FlyingDuckyState>(3);
        public Transform[] CannonBarrels;
        public AudioSource ComedyAudioSource;
        public AudioClip DuckySqueakClip;
        public AudioClip KrakenSlamClip;

        public int DuckiesFired { get; private set; }
        public int KrakenSlams { get; private set; }

        private float _krakenClock = 1.6f;
        private int _activeTentacleIdx = -1;
        private int _tentacleStage; // 0=idle, 1=warn/raise, 2=slam, 3=retract
        private float _tentacleStageTimer;
        private bool _tentacleHitFired;

        private float _cannonClock = 2.2f;
        private int _nextCannonIdx;
        private float _chestLidTimer;
        private float _chestCooldown;
        private readonly Dictionary<int, float> _duckyHitCooldowns = new Dictionary<int, float>();

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public static bool IsPointOnSpilledRum(Vector3 worldPos)
        {
            if (Instance == null || Instance.RumPuddleCenters == null) return false;
            float rSq = Instance.RumPuddleRadius * Instance.RumPuddleRadius;
            for (int i = 0; i < Instance.RumPuddleCenters.Length; i++)
            {
                Vector3 c = Instance.RumPuddleCenters[i];
                float dx = worldPos.x - c.x;
                float dz = worldPos.z - c.z;
                if (dx * dx + dz * dz <= rSq) return true;
            }
            return false;
        }

        public void FireGiantRubberDuckyNow(int cannonIndex = 0)
        {
            if (CannonBarrels == null || CannonBarrels.Length == 0 || Duckies.Count == 0) return;
            FlyingDuckyState slot = null;
            for (int i = 0; i < Duckies.Count; i++)
            {
                if (!Duckies[i].Active) { slot = Duckies[i]; break; }
            }
            if (slot == null) slot = Duckies[0];

            Transform cannon = CannonBarrels[((cannonIndex % CannonBarrels.Length) + CannonBarrels.Length) % CannonBarrels.Length];
            if (cannon == null) return;

            Vector3 spawnPos = cannon.position;
            spawnPos.y = 2.4f;
            Vector3 toCenter = new Vector3(-spawnPos.x, 0f, -spawnPos.z);
            if (toCenter.sqrMagnitude < 0.05f) toCenter = Vector3.forward;
            toCenter.Normalize();
            float spreadDeg = ((DuckiesFired % 3) - 1) * 16f;
            Vector3 dir = Quaternion.Euler(0f, spreadDeg, 0f) * toCenter;

            slot.Active = true;
            slot.LifeTimer = 4.6f;
            slot.Position = spawnPos + dir * 2.2f;
            slot.Velocity = dir * 25.5f + Vector3.up * 11.5f;
            if (slot.Root != null)
            {
                slot.Root.position = slot.Position;
                slot.Root.rotation = Quaternion.LookRotation(dir, Vector3.up);
                slot.Root.gameObject.SetActive(true);
            }

            DuckiesFired++;
            DerbyArenaManager.SpawnDerbySparkBurst(spawnPos + dir * 1.5f, CartoonUITheme.SunGold, Color.white, 18, 12f);
            if (ComedyAudioSource != null && DuckySqueakClip != null)
            {
                float vol = Mathf.Clamp(PlayerPrefs.GetFloat("SFX_Volume", 0.88f), 0.2f, 1.0f);
                ComedyAudioSource.PlayOneShot(DuckySqueakClip, vol * 0.72f);
            }
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            float t = Time.time;

            if (KrakenHeadPivot != null)
            {
                KrakenHeadPivot.localPosition = new Vector3(0f, -1.8f + Mathf.Sin(t * 2.1f) * 1.4f, 42.5f);
                KrakenHeadPivot.localRotation = Quaternion.Euler(0f, Mathf.Sin(t * 1.2f) * 12f, Mathf.Sin(t * 1.8f) * 5f);
            }
            if (KrakenPupilL != null && KrakenPupilR != null)
            {
                float gx = Mathf.Sin(t * 3.7f) * 0.55f;
                float gy = Mathf.Cos(t * 4.5f) * 0.45f;
                KrakenPupilL.localPosition = new Vector3(gx, gy, -0.82f);
                KrakenPupilR.localPosition = new Vector3(-gx * 0.8f, -gy * 0.9f, -0.82f);
            }
            if (ParrotPivot != null)
            {
                ParrotPivot.localRotation = Quaternion.Euler(Mathf.Sin(t * 5.2f) * 11f, 32f + Mathf.Sin(t * 2.2f) * 18f, 0f);
                float flap = Mathf.Sin(t * 11f) * 32f;
                if (ParrotWingL != null) ParrotWingL.localRotation = Quaternion.Euler(0f, 0f, 20f + flap);
                if (ParrotWingR != null) ParrotWingR.localRotation = Quaternion.Euler(0f, 0f, -20f - flap);
            }
            if (SharkOrbitPivot != null)
                SharkOrbitPivot.Rotate(Vector3.up, 26f * dt, Space.World);
            if (SeaDuckies != null)
            {
                for (int i = 0; i < SeaDuckies.Length; i++)
                {
                    if (SeaDuckies[i] == null) continue;
                    Vector3 lp = SeaDuckies[i].localPosition;
                    lp.y = -10.0f + Mathf.Sin(t * 2.4f + i * 1.7f) * 0.55f;
                    SeaDuckies[i].localPosition = lp;
                    SeaDuckies[i].Rotate(Vector3.up, (i % 2 == 0 ? 18f : -15f) * dt, Space.World);
                }
            }

            bool started = DerbyArenaManager.Instance != null && DerbyArenaManager.Instance.HasDerbyMatchStarted();
            if (!started)
            {
                if (TentacleWarnStrips != null)
                    for (int i = 0; i < TentacleWarnStrips.Length; i++)
                        if (TentacleWarnStrips[i] != null) TentacleWarnStrips[i].SetActive(false);
                if (TentaclePivots != null)
                    for (int i = 0; i < TentaclePivots.Length; i++)
                        if (TentaclePivots[i] != null) TentaclePivots[i].gameObject.SetActive(false);
                return;
            }

            var cars = FindObjectsOfType<PlayerVehicleScript>();
            UpdateKrakenTentacleSlam(dt, cars);
            UpdateDuckyCannons(dt, cars);
            UpdateTreasureChestJackInBox(dt, cars);
        }

        private void UpdateKrakenTentacleSlam(float dt, PlayerVehicleScript[] cars)
        {
            if (TentaclePivots == null || TentaclePivots.Length == 0) return;

            if (_tentacleStage == 0)
            {
                _krakenClock -= dt;
                if (_krakenClock <= 0f)
                {
                    _activeTentacleIdx = (_activeTentacleIdx + 1) % TentaclePivots.Length;
                    _tentacleStage = 1;
                    _tentacleStageTimer = 0f;
                    _tentacleHitFired = false;
                    if (TentacleWarnStrips != null && _activeTentacleIdx < TentacleWarnStrips.Length && TentacleWarnStrips[_activeTentacleIdx] != null)
                        TentacleWarnStrips[_activeTentacleIdx].SetActive(true);
                    if (TentaclePivots[_activeTentacleIdx] != null)
                    {
                        TentaclePivots[_activeTentacleIdx].gameObject.SetActive(true);
                        TentaclePivots[_activeTentacleIdx].localRotation = Quaternion.Euler(-85f, 0f, 0f);
                    }
                }
            }
            else if (_tentacleStage == 1)
            {
                _tentacleStageTimer += dt;
                float u = Mathf.Clamp01(_tentacleStageTimer / 1.45f);
                Transform tp = TentaclePivots[_activeTentacleIdx];
                if (tp != null)
                {
                    float pitch = Mathf.Lerp(-85f, -55f, u) + Mathf.Sin(_tentacleStageTimer * 28f) * 6f;
                    tp.localRotation = Quaternion.Euler(pitch, Mathf.Sin(_tentacleStageTimer * 18f) * 8f, 0f);
                }
                if (_tentacleStageTimer >= 1.45f)
                {
                    _tentacleStage = 2;
                    _tentacleStageTimer = 0f;
                }
            }
            else if (_tentacleStage == 2)
            {
                _tentacleStageTimer += dt;
                float u = Mathf.Clamp01(_tentacleStageTimer / 0.22f);
                Transform tp = TentaclePivots[_activeTentacleIdx];
                if (tp != null)
                {
                    float pitch = Mathf.Lerp(-55f, 0f, u * u);
                    tp.localRotation = Quaternion.Euler(pitch, 0f, 0f);
                }

                if (u >= 0.85f && !_tentacleHitFired)
                {
                    _tentacleHitFired = true;
                    KrakenSlams++;
                    if (TentacleWarnStrips != null && _activeTentacleIdx < TentacleWarnStrips.Length && TentacleWarnStrips[_activeTentacleIdx] != null)
                        TentacleWarnStrips[_activeTentacleIdx].SetActive(false);

                    Vector3 hitPos = (TentacleHitCenters != null && _activeTentacleIdx < TentacleHitCenters.Length)
                        ? TentacleHitCenters[_activeTentacleIdx]
                        : Vector3.zero;
                    DerbyArenaManager.SpawnDerbySparkBurst(hitPos + Vector3.up * 1.4f, new Color(0.72f, 0.22f, 0.96f, 1f), CartoonUITheme.ArcadeBlue, 42, 18f);
                    DerbyArenaManager.TriggerCameraShake(0.95f, 0.30f);
                    if (ComedyAudioSource != null && KrakenSlamClip != null)
                    {
                        float vol = Mathf.Clamp(PlayerPrefs.GetFloat("SFX_Volume", 0.88f), 0.2f, 1.0f);
                        ComedyAudioSource.PlayOneShot(KrakenSlamClip, vol * 0.9f);
                    }

                    for (int c = 0; c < cars.Length; c++)
                    {
                        PlayerVehicleScript car = cars[c];
                        if (car == null || !car.gameObject.activeInHierarchy || car.vehicleRB == null || car.vehicleRB.isKinematic)
                            continue;
                        Vector3 d = car.transform.position - hitPos;
                        d.y = 0f;
                        if (d.magnitude <= 10.5f)
                        {
                            Vector3 away = d.sqrMagnitude > 0.04f ? d.normalized : Vector3.back;
                            car.vehicleRB.velocity = new Vector3(away.x * 23.5f, 16.5f, away.z * 23.5f);
                            car.vehicleRB.angularVelocity += new Vector3(0f, 11f, 0f);
                            car.ApplyDerbyKnockbackStun(0.38f);
                        }
                    }
                }

                if (_tentacleStageTimer >= 1.15f)
                {
                    _tentacleStage = 3;
                    _tentacleStageTimer = 0f;
                }
            }
            else if (_tentacleStage == 3)
            {
                _tentacleStageTimer += dt;
                float u = Mathf.Clamp01(_tentacleStageTimer / 0.85f);
                Transform tp = TentaclePivots[_activeTentacleIdx];
                if (tp != null)
                    tp.localRotation = Quaternion.Euler(Mathf.Lerp(0f, -92f, u), 0f, 0f);
                if (u >= 1f)
                {
                    if (tp != null) tp.gameObject.SetActive(false);
                    _tentacleStage = 0;
                    _krakenClock = 4.8f;
                }
            }
        }

        private void UpdateDuckyCannons(float dt, PlayerVehicleScript[] cars)
        {
            _cannonClock -= dt;
            if (_cannonClock <= 0f)
            {
                _cannonClock = 4.4f;
                FireGiantRubberDuckyNow(_nextCannonIdx++);
            }

            float now = Time.time;
            for (int i = 0; i < Duckies.Count; i++)
            {
                var d = Duckies[i];
                if (!d.Active || d.Root == null) continue;
                d.LifeTimer -= dt;
                if (d.LifeTimer <= 0f || d.Position.y < -12f)
                {
                    d.Active = false;
                    d.Root.gameObject.SetActive(false);
                    continue;
                }

                d.Velocity.y -= 28.0f * dt;
                d.Position += d.Velocity * dt;
                if (d.Position.y < 1.85f && d.Position.x * d.Position.x + d.Position.z * d.Position.z <= 34.5f * 34.5f)
                {
                    d.Position.y = 1.85f;
                    if (d.Velocity.y < -2.0f)
                    {
                        d.Velocity.y = -d.Velocity.y * 0.78f;
                        if (ComedyAudioSource != null && DuckySqueakClip != null)
                            ComedyAudioSource.PlayOneShot(DuckySqueakClip, 0.35f);
                    }
                    else
                    {
                        d.Velocity.y = 5.5f;
                    }
                }

                d.Root.position = d.Position;
                d.Root.Rotate(Vector3.up, 260f * dt, Space.World);

                for (int c = 0; c < cars.Length; c++)
                {
                    PlayerVehicleScript car = cars[c];
                    if (car == null || !car.gameObject.activeInHierarchy || car.vehicleRB == null || car.vehicleRB.isKinematic)
                        continue;
                    Vector3 diff = car.transform.position - d.Position;
                    diff.y = 0f;
                    if (diff.magnitude <= 3.6f && Mathf.Abs(car.transform.position.y - d.Position.y) <= 3.4f)
                    {
                        int key = (i << 16) ^ car.GetInstanceID();
                        if (_duckyHitCooldowns.TryGetValue(key, out float okAt) && now < okAt) continue;
                        _duckyHitCooldowns[key] = now + 0.55f;

                        Vector3 push = new Vector3(d.Velocity.x, 0f, d.Velocity.z);
                        if (push.sqrMagnitude < 0.1f) push = diff.sqrMagnitude > 0.01f ? diff.normalized : Vector3.forward;
                        else push.Normalize();

                        car.vehicleRB.velocity = new Vector3(push.x * 20.5f, 9.5f, push.z * 20.5f);
                        car.ApplyDerbyKnockbackStun(0.28f);
                        d.Velocity = (-push) * 14f + Vector3.up * 12f;

                        DerbyArenaManager.SpawnDerbySparkBurst(d.Position, CartoonUITheme.SunGold, Color.white, 20, 14f);
                        DerbyArenaManager.TriggerCameraShake(0.45f, 0.18f);
                        if (ComedyAudioSource != null && DuckySqueakClip != null)
                        {
                            float vol = Mathf.Clamp(PlayerPrefs.GetFloat("SFX_Volume", 0.88f), 0.2f, 1.0f);
                            ComedyAudioSource.PlayOneShot(DuckySqueakClip, vol * 0.85f);
                        }
                    }
                }
            }
        }

        private void UpdateTreasureChestJackInBox(float dt, PlayerVehicleScript[] cars)
        {
            if (_chestCooldown > 0f) _chestCooldown = Mathf.Max(0f, _chestCooldown - dt);
            if (_chestLidTimer > 0f)
            {
                _chestLidTimer = Mathf.Max(0f, _chestLidTimer - dt);
                if (TreasureChestLid != null)
                {
                    float angle = Mathf.Sin((_chestLidTimer / 1.15f) * Mathf.PI) * 105f;
                    TreasureChestLid.localRotation = Quaternion.Euler(-angle, 0f, 0f);
                }
            }
            else if (TreasureChestLid != null)
            {
                float chatter = Mathf.Abs(Mathf.Sin(Time.time * 5.0f)) * 10f;
                TreasureChestLid.localRotation = Quaternion.Euler(-chatter, 0f, 0f);
            }

            if (_chestCooldown > 0f) return;

            for (int c = 0; c < cars.Length; c++)
            {
                PlayerVehicleScript car = cars[c];
                if (car == null || !car.gameObject.activeInHierarchy || car.vehicleRB == null || car.vehicleRB.isKinematic || !car.raceStarted)
                    continue;
                Vector3 d = car.transform.position;
                d.y = 0f;
                if (d.magnitude <= 4.7f && car.transform.position.y < 4.0f)
                {
                    _chestCooldown = 3.4f;
                    _chestLidTimer = 1.15f;
                    DerbyArenaManager.SpawnDerbySparkBurst(new Vector3(0f, 2.2f, 0f), CartoonUITheme.SunGold, CartoonUITheme.CreamCard, 48, 20f);
                    DerbyArenaManager.TriggerCameraShake(0.68f, 0.24f);
                    if (AudioManager.Instance != null)
                        AudioManager.Instance.Play_SFX("CountdownNumbers_SFX", 1.38f);

                    for (int j = 0; j < cars.Length; j++)
                    {
                        PlayerVehicleScript target = cars[j];
                        if (target == null || !target.gameObject.activeInHierarchy || target.vehicleRB == null || target.vehicleRB.isKinematic)
                            continue;
                        Vector3 away = target.transform.position;
                        away.y = 0f;
                        if (away.magnitude <= 11.5f)
                        {
                            Vector3 dir = away.sqrMagnitude > 0.04f ? away.normalized : Vector3.forward;
                            target.vehicleRB.velocity = new Vector3(dir.x * 21.5f, 15.2f, dir.z * 21.5f);
                            target.ApplyDerbyKnockbackStun(0.32f);
                        }
                    }
                    break;
                }
            }
        }
    }

    /// <summary>
    /// F-238 (Pillar 2): Procedural 3D builder for 4 brand-new vibrant themed Derby Arenas:
    /// 1) Volcano Crater (obsidian island over glowing magma sea, volcanic peaks & erupting lava geysers)
    /// 2) Ice Glacier (translucent polar rink over arctic fjord, icebergs, pine/snowmen floes & ice-drift feel)
    /// 3) Neon Rooftop (retro '98 skyscraper helipad deck over glowing skyline towers + corner turbo launch strips)
    /// 4) Pirate Galleon (wooden plank compass deck over turquoise Caribbean sea, palm islands, masts, cannons & gangplank chutes)
    /// Registers 100% of generated Meshes, Texture2Ds & Materials in ownedAssets -> guaranteed 0 leaked materials!
    /// </summary>
    public static class NewArenasBuilder
    {
        public static void BuildThemedArena(
            ArenaMapType mapType,
            GameObject arenaRoot,
            Vector3 arenaCenter,
            float arenaRadius,
            List<UnityEngine.Object> ownedAssets,
            Dictionary<string, Material> cachedMats,
            Func<string, Color, float, bool, Material> getSolidMat,
            Func<Color, Material> createTransparentUnlitMat,
            Func<Texture2D, Material> createRoadTexturedMat,
            Func<float, float, int, bool, Mesh> createCylinderMesh,
            Func<float, int, Mesh> createFlatDiscMesh,
            Func<Vector3, string, float, GameObject> createBumperPillar,
            Action<Vector3, Vector3, string> createBoostPad)
        {
            switch (mapType)
            {
                case ArenaMapType.VolcanoArena:
                    BuildVolcanoCraterArena(arenaRoot, arenaRadius, ownedAssets, getSolidMat, createTransparentUnlitMat, createRoadTexturedMat, createCylinderMesh, createFlatDiscMesh, createBumperPillar);
                    break;
                case ArenaMapType.IceArena:
                    BuildIceGlacierArena(arenaRoot, arenaRadius, ownedAssets, getSolidMat, createTransparentUnlitMat, createRoadTexturedMat, createCylinderMesh, createFlatDiscMesh, createBumperPillar);
                    break;
                case ArenaMapType.RooftopArena:
                    BuildNeonRooftopArena(arenaRoot, arenaRadius, ownedAssets, getSolidMat, createTransparentUnlitMat, createRoadTexturedMat, createBumperPillar, createBoostPad);
                    break;
                case ArenaMapType.PirateArena:
                    BuildPirateGalleonArena(arenaRoot, arenaRadius, ownedAssets, getSolidMat, createTransparentUnlitMat, createRoadTexturedMat, createCylinderMesh, createFlatDiscMesh, createBumperPillar);
                    break;
            }
        }

        // =========================================================================
        // 1. VOLCANO CRATER ARENA
        // =========================================================================
        private static void BuildVolcanoCraterArena(
            GameObject arenaRoot,
            float radius,
            List<UnityEngine.Object> ownedAssets,
            Func<string, Color, float, bool, Material> getSolidMat,
            Func<Color, Material> createTransparentUnlitMat,
            Func<Texture2D, Material> createRoadTexturedMat,
            Func<float, float, int, bool, Mesh> createCylinderMesh,
            Func<float, int, Mesh> createFlatDiscMesh,
            Func<Vector3, string, float, GameObject> createBumperPillar)
        {
            Material obsidianMat = getSolidMat("VolcanoObsidian", new Color(0.15f, 0.12f, 0.16f, 1f), 0.25f, false);
            Material basaltMat = getSolidMat("VolcanoBasalt", new Color(0.24f, 0.18f, 0.20f, 1f), 0.18f, false);
            Material lavaGlowMat = getSolidMat("VolcanoLavaGlow", new Color(1.00f, 0.36f, 0.04f, 1f), 0.90f, true);
            Material magmaCoreMat = getSolidMat("VolcanoMagmaCore", new Color(1.00f, 0.80f, 0.12f, 1f), 0.95f, true);
            Material warnRingMat = getSolidMat("VolcanoWarnRing", new Color(1.00f, 0.56f, 0.08f, 1f), 0.90f, true);
            Material idleRingMat = getSolidMat("VolcanoIdleRing", new Color(0.45f, 0.22f, 0.14f, 1f), 0.30f, false);
            Material plumeMat = createTransparentUnlitMat(new Color(1.00f, 0.44f, 0.06f, 0.78f));

            // Solid circular collider deck + textured volcanic basalt & magma cracks top surface
            BuildCircularDeckAndOverlay(arenaRoot, radius, ownedAssets, obsidianMat, BuildVolcanoFloorTexture(512), createRoadTexturedMat, createCylinderMesh, createFlatDiscMesh);

            // Molten lava caldera sea far below (ZERO collider so fallen cars drop into lava!)
            GameObject lavaSea = CreateDecoPrimitive(PrimitiveType.Cylinder, "VolcanoLavaSea", arenaRoot.transform,
                new Vector3(0f, -11.5f, 0f), Quaternion.identity, new Vector3(radius * 7.8f, 0.4f, radius * 7.8f), lavaGlowMat);
            // Bright yellow-orange glowing magma cracks floating slightly above the lava sea
            for (int r = 0; r < 6; r++)
            {
                float ang = r * 60f * Mathf.Deg2Rad;
                CreateDecoPrimitive(PrimitiveType.Cube, $"LavaSeaVein_{r}", arenaRoot.transform,
                    new Vector3(Mathf.Cos(ang) * 58f, -11.2f, Mathf.Sin(ang) * 58f),
                    Quaternion.Euler(0f, r * 30f, 0f),
                    new Vector3(3.2f, 0.25f, 74f), magmaCoreMat);
            }

            // Volcanic basalt cliff underside & jagged rim pillars with glowing lava streams
            CreateDecoPrimitive(PrimitiveType.Cylinder, "VolcanoUnderCliff", arenaRoot.transform,
                new Vector3(0f, -4.8f, 0f), Quaternion.identity, new Vector3(radius * 1.92f, 4.4f, radius * 1.92f), obsidianMat);
            CreateDecoPrimitive(PrimitiveType.Cylinder, "VolcanoLavaRimGlow", arenaRoot.transform,
                new Vector3(0f, -0.50f, 0f), Quaternion.identity, new Vector3(radius * 2.02f, 0.28f, radius * 2.02f), lavaGlowMat);

            for (int i = 0; i < 20; i++)
            {
                float rad = i * (Mathf.PI * 2f / 20f);
                Vector3 dir = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad));
                CreateDecoPrimitive(PrimitiveType.Cube, $"VolcanoRockSpire_{i}", arenaRoot.transform,
                    dir * (radius - 0.15f) + Vector3.up * -4.2f,
                    Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0f, 0f, (i % 2 == 0 ? 6f : -6f)),
                    new Vector3(2.4f, 7.6f, 2.2f), (i % 3 == 0) ? basaltMat : obsidianMat);
                if (i % 4 == 0)
                {
                    CreateDecoPrimitive(PrimitiveType.Cube, $"VolcanoLavaFall_{i}", arenaRoot.transform,
                        dir * (radius + 0.6f) + Vector3.up * -5.8f,
                        Quaternion.LookRotation(dir, Vector3.up),
                        new Vector3(1.15f, 11.2f, 0.45f), magmaCoreMat);
                }
            }

            // 4 Towering Volcano Peak Cones ringing the outer caldera skyline
            Vector3[] peakPositions =
            {
                new Vector3(-76f, -12f,  66f),
                new Vector3( 78f, -12f,  62f),
                new Vector3( 82f, -12f, -54f),
                new Vector3(-80f, -12f, -58f)
            };
            float[] peakHeights = { 34f, 38f, 30f, 32f };
            for (int p = 0; p < peakPositions.Length; p++)
            {
                BuildVolcanoPeak(arenaRoot.transform, $"VolcanoPeak_{p}", peakPositions[p], peakHeights[p], obsidianMat, basaltMat, lavaGlowMat, magmaCoreMat);
            }

            // 4 Lava-Rock Cardinal Bumpers (leaving all 4 diagonal corner spawns wide open!)
            Vector3[] bumpers =
            {
                new Vector3( 26f, 0f,   0f),
                new Vector3(-26f, 0f,   0f),
                new Vector3(  0f, 0f,  26f),
                new Vector3(  0f, 0f, -26f)
            };
            for (int b = 0; b < bumpers.Length; b++)
            {
                GameObject bm = createBumperPillar(bumpers[b], $"VolcanoLavaBumper_{b}", 1.15f);
                var comp = bm.GetComponent<DerbyBumperBehaviour>();
                if (comp != null) comp.BounceForce = 16.5f;
            }

            // 4 Live Cycling Magma Geyser Vents
            Vector3[] geyserSpots =
            {
                new Vector3( 13.5f, 0f,  13.5f),
                new Vector3(-13.5f, 0f,  13.5f),
                new Vector3( 13.5f, 0f, -13.5f),
                new Vector3(-13.5f, 0f, -13.5f)
            };
            for (int g = 0; g < geyserSpots.Length; g++)
            {
                GameObject gObj = new GameObject($"VolcanoGeyser_{g}");
                gObj.transform.SetParent(arenaRoot.transform, false);
                gObj.transform.localPosition = geyserSpots[g];

                GameObject ring = CreateDecoPrimitive(PrimitiveType.Cylinder, "GeyserVentRing", gObj.transform,
                    new Vector3(0f, 0.08f, 0f), Quaternion.identity, new Vector3(4.8f, 0.09f, 4.8f), idleRingMat);
                CreateDecoPrimitive(PrimitiveType.Cylinder, "GeyserVentCore", gObj.transform,
                    new Vector3(0f, 0.11f, 0f), Quaternion.identity, new Vector3(2.8f, 0.07f, 2.8f), lavaGlowMat);
                GameObject plume = CreateDecoPrimitive(PrimitiveType.Cylinder, "GeyserMagmaPlume", gObj.transform,
                    new Vector3(0f, 3.0f, 0f), Quaternion.identity, new Vector3(2.8f, 6.0f, 2.8f), plumeMat);
                plume.SetActive(false);

                var beh = gObj.AddComponent<VolcanoGeyserBehaviour>();
                beh.PhaseOffset = g * 2.15f;
                beh.PlumeVisual = plume.transform;
                beh.RingRenderer = ring.GetComponent<MeshRenderer>();
                beh.IdleMat = idleRingMat;
                beh.WarnMat = warnRingMat;
                beh.EruptMat = magmaCoreMat;
            }

            // Rising golden-orange volcanic ember particles
            SpawnAmbientWeatherParticles(arenaRoot.transform, "VolcanoEmbers", new Color(1.00f, 0.56f, 0.12f, 0.85f), rising: true, radius: radius * 1.4f);
        }

        private static void BuildVolcanoPeak(Transform parent, string name, Vector3 pos, float height, Material obsidian, Material basalt, Material lava, Material core)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = pos;

            // Stacked stepped volcanic cone (classic retro PS1 low-poly aesthetic, zero collider)
            CreateDecoPrimitive(PrimitiveType.Cylinder, "Base", root.transform, new Vector3(0f, height * 0.20f, 0f), Quaternion.identity, new Vector3(34f, height * 0.22f, 34f), obsidian);
            CreateDecoPrimitive(PrimitiveType.Cylinder, "Mid", root.transform, new Vector3(0f, height * 0.52f, 0f), Quaternion.identity, new Vector3(23f, height * 0.22f, 23f), basalt);
            CreateDecoPrimitive(PrimitiveType.Cylinder, "Top", root.transform, new Vector3(0f, height * 0.82f, 0f), Quaternion.identity, new Vector3(14f, height * 0.18f, 14f), obsidian);
            CreateDecoPrimitive(PrimitiveType.Cylinder, "CraterGlow", root.transform, new Vector3(0f, height * 0.99f, 0f), Quaternion.identity, new Vector3(10.5f, 0.45f, 10.5f), core);
            // Diagonal lava river running down the cone face
            CreateDecoPrimitive(PrimitiveType.Cube, "LavaStream", root.transform, new Vector3(0f, height * 0.50f, 0f), Quaternion.Euler(22f, 35f, 0f), new Vector3(2.8f, height * 0.92f, 2.8f), lava);
        }

        // =========================================================================
        // 2. ICE GLACIER ARENA
        // =========================================================================
        private static void BuildIceGlacierArena(
            GameObject arenaRoot,
            float radius,
            List<UnityEngine.Object> ownedAssets,
            Func<string, Color, float, bool, Material> getSolidMat,
            Func<Color, Material> createTransparentUnlitMat,
            Func<Texture2D, Material> createRoadTexturedMat,
            Func<float, float, int, bool, Mesh> createCylinderMesh,
            Func<float, int, Mesh> createFlatDiscMesh,
            Func<Vector3, string, float, GameObject> createBumperPillar)
        {
            Material glacierWallMat = getSolidMat("IceGlacierWall", new Color(0.62f, 0.88f, 0.98f, 1f), 0.55f, false);
            Material deepIceMat = getSolidMat("IceDeepBase", new Color(0.32f, 0.68f, 0.90f, 1f), 0.45f, false);
            Material snowWhiteMat = getSolidMat("IceSnowWhite", new Color(0.95f, 0.98f, 1.00f, 1f), 0.25f, false);
            Material arcticSeaMat = getSolidMat("IceArcticFjord", new Color(0.08f, 0.28f, 0.52f, 1f), 0.65f, false);
            Material crystalGlowMat = getSolidMat("IceCrystalGlow", new Color(0.45f, 0.96f, 1.00f, 1f), 0.90f, true);
            Material pineMat = getSolidMat("IcePineGreen", new Color(0.16f, 0.46f, 0.36f, 1f), 0.20f, false);
            Material trunkMat = getSolidMat("IcePineTrunk", new Color(0.42f, 0.28f, 0.18f, 1f), 0.18f, false);
            Material carrotMat = getSolidMat("SnowmanCarrot", new Color(1.00f, 0.48f, 0.10f, 1f), 0.35f, false);
            Material coalMat = getSolidMat("SnowmanCoal", new Color(0.10f, 0.12f, 0.16f, 1f), 0.25f, false);

            BuildCircularDeckAndOverlay(arenaRoot, radius, ownedAssets, glacierWallMat, BuildIceGlacierFloorTexture(512), createRoadTexturedMat, createCylinderMesh, createFlatDiscMesh);

            // Deep arctic fjord water far below
            CreateDecoPrimitive(PrimitiveType.Cylinder, "IceArcticOcean", arenaRoot.transform,
                new Vector3(0f, -12.0f, 0f), Quaternion.identity, new Vector3(radius * 8.0f, 0.4f, radius * 8.0f), arcticSeaMat);

            // Sculpted glacier shelf hull beneath the ice rink
            CreateDecoPrimitive(PrimitiveType.Cylinder, "IceUnderShelf", arenaRoot.transform,
                new Vector3(0f, -3.6f, 0f), Quaternion.identity, new Vector3(radius * 1.94f, 3.2f, radius * 1.94f), glacierWallMat);
            CreateDecoPrimitive(PrimitiveType.Cylinder, "IceDeepKeel", arenaRoot.transform,
                new Vector3(0f, -8.2f, 0f), Quaternion.identity, new Vector3(radius * 1.65f, 3.5f, radius * 1.65f), deepIceMat);

            // Icy cyan & snow-white 3D perimeter curbs around the rink edge
            const int segs = 40;
            float curbR = radius - 0.55f;
            float arcLen = (2f * Mathf.PI * curbR) / segs;
            for (int i = 0; i < segs; i++)
            {
                float rad = (i + 0.5f) * (2f * Mathf.PI / segs);
                Vector3 pos = new Vector3(Mathf.Cos(rad) * curbR, 0.095f, Mathf.Sin(rad) * curbR);
                Vector3 tan = new Vector3(-Mathf.Sin(rad), 0f, Mathf.Cos(rad));
                CreateDecoPrimitive(PrimitiveType.Cube, $"IceCurb_{i}", arenaRoot.transform,
                    pos, Quaternion.LookRotation(tan, Vector3.up),
                    new Vector3(0.95f, 0.11f, arcLen + 0.05f), (i % 2 == 0) ? crystalGlowMat : snowWhiteMat);
            }

            // 8 Floating Scenic Icebergs & Snow-Covered Floes with Pine Trees & Snowmen around the fjord!
            for (int f = 0; f < 8; f++)
            {
                float ang = (f * 45f + 22.5f) * Mathf.Deg2Rad;
                float dist = (f % 2 == 0) ? 56f : 68f;
                Vector3 fPos = new Vector3(Mathf.Cos(ang) * dist, -11.4f, Mathf.Sin(ang) * dist);
                GameObject floe = new GameObject($"IceFloe_{f}");
                floe.transform.SetParent(arenaRoot.transform, false);
                floe.transform.localPosition = fPos;

                CreateDecoPrimitive(PrimitiveType.Cylinder, "FloeBase", floe.transform, Vector3.zero, Quaternion.identity, new Vector3(22f, 2.2f, 22f), snowWhiteMat);
                CreateDecoPrimitive(PrimitiveType.Cube, "IcebergPeak", floe.transform,
                    new Vector3(0f, 9f, 0f), Quaternion.Euler(8f, f * 37f, -6f), new Vector3(9f, 18f, 9f), glacierWallMat);

                // Snow-capped evergreen pine + cheerful cartoon snowman on alternating floes!
                BuildSnowPine(floe.transform, new Vector3(-5.2f, 1.8f, 3.8f), 1.35f, pineMat, snowWhiteMat, trunkMat);
                BuildSnowPine(floe.transform, new Vector3(5.6f, 1.8f, -2.6f), 1.05f, pineMat, snowWhiteMat, trunkMat);
                if (f % 2 == 0)
                    BuildCartoonSnowman(floe.transform, new Vector3(3.2f, 2.2f, 4.4f), snowWhiteMat, carrotMat, coalMat);
            }

            // 4 Ice-Crystal Cardinal Bumpers
            Vector3[] bumpers =
            {
                new Vector3( 24f, 0f,   0f),
                new Vector3(-24f, 0f,   0f),
                new Vector3(  0f, 0f,  24f),
                new Vector3(  0f, 0f, -24f)
            };
            for (int b = 0; b < bumpers.Length; b++)
            {
                GameObject bm = createBumperPillar(bumpers[b], $"IceCrystalBumper_{b}", 1.12f);
                // Add gleaming cyan crystal prism cap on top!
                CreateDecoPrimitive(PrimitiveType.Cube, "IceCrystalCap", bm.transform,
                    new Vector3(0f, 3.0f, 0f), Quaternion.Euler(45f, 45f, 0f), new Vector3(1.5f, 1.5f, 1.5f), crystalGlowMat);
            }

            // Falling polar snowfall particles
            SpawnAmbientWeatherParticles(arenaRoot.transform, "IceSnowfall", new Color(0.95f, 0.99f, 1.00f, 0.85f), rising: false, radius: radius * 1.5f);
        }

        private static void BuildSnowPine(Transform parent, Vector3 pos, float scale, Material pine, Material snow, Material trunk)
        {
            GameObject t = new GameObject("SnowPine");
            t.transform.SetParent(parent, false);
            t.transform.localPosition = pos;
            t.transform.localScale = Vector3.one * scale;
            CreateDecoPrimitive(PrimitiveType.Cylinder, "Trunk", t.transform, new Vector3(0f, 1.4f, 0f), Quaternion.identity, new Vector3(0.9f, 1.4f, 0.9f), trunk);
            CreateDecoPrimitive(PrimitiveType.Cylinder, "Tier1", t.transform, new Vector3(0f, 3.6f, 0f), Quaternion.identity, new Vector3(4.2f, 1.2f, 4.2f), pine);
            CreateDecoPrimitive(PrimitiveType.Cylinder, "Tier2", t.transform, new Vector3(0f, 5.6f, 0f), Quaternion.identity, new Vector3(3.1f, 1.1f, 3.1f), pine);
            CreateDecoPrimitive(PrimitiveType.Cylinder, "SnowCap", t.transform, new Vector3(0f, 7.2f, 0f), Quaternion.identity, new Vector3(1.9f, 0.9f, 1.9f), snow);
        }

        private static void BuildCartoonSnowman(Transform parent, Vector3 pos, Material snow, Material carrot, Material coal)
        {
            GameObject sm = new GameObject("Snowman");
            sm.transform.SetParent(parent, false);
            sm.transform.localPosition = pos;
            CreateDecoPrimitive(PrimitiveType.Sphere, "Body", sm.transform, new Vector3(0f, 1.5f, 0f), Quaternion.identity, Vector3.one * 3.0f, snow);
            CreateDecoPrimitive(PrimitiveType.Sphere, "Head", sm.transform, new Vector3(0f, 3.7f, 0f), Quaternion.identity, Vector3.one * 2.0f, snow);
            CreateDecoPrimitive(PrimitiveType.Cube, "CarrotNose", sm.transform, new Vector3(0f, 3.7f, -1.25f), Quaternion.identity, new Vector3(0.32f, 0.32f, 1.1f), carrot);
            CreateDecoPrimitive(PrimitiveType.Cylinder, "TopHat", sm.transform, new Vector3(0f, 5.05f, 0f), Quaternion.identity, new Vector3(1.5f, 0.65f, 1.5f), coal);
        }

        // =========================================================================
        // 3. NEON ROOFTOP ARENA
        // =========================================================================
        private static void BuildNeonRooftopArena(
            GameObject arenaRoot,
            float radius,
            List<UnityEngine.Object> ownedAssets,
            Func<string, Color, float, bool, Material> getSolidMat,
            Func<Color, Material> createTransparentUnlitMat,
            Func<Texture2D, Material> createRoadTexturedMat,
            Func<Vector3, string, float, GameObject> createBumperPillar,
            Action<Vector3, Vector3, string> createBoostPad)
        {
            Material roofConcreteMat = getSolidMat("RooftopConcrete", new Color(0.16f, 0.17f, 0.24f, 1f), 0.28f, false);
            Material towerBodyMat = getSolidMat("RooftopTowerBody", new Color(0.10f, 0.11f, 0.20f, 1f), 0.22f, false);
            Material towerAltMat = getSolidMat("RooftopTowerAlt", new Color(0.16f, 0.12f, 0.28f, 1f), 0.24f, false);
            Material neonCyanMat = getSolidMat("RooftopNeonCyan", new Color(0.12f, 0.96f, 1.00f, 1f), 0.95f, true);
            Material neonMagentaMat = getSolidMat("RooftopNeonMagenta", new Color(1.00f, 0.20f, 0.78f, 1f), 0.95f, true);
            Material neonGoldMat = getSolidMat("RooftopNeonGold", new Color(1.00f, 0.86f, 0.16f, 1f), 0.92f, true);
            Material steelMat = getSolidMat("RooftopSteel", new Color(0.32f, 0.36f, 0.46f, 1f), 0.42f, false);

            const float deckSize = 70f;
            const float deckThick = 3.6f;

            // 1. Solid 70m x 70m Skyscraper Helipad Deck (tagged "Road", top face strictly flush at y = 0!)
            GameObject deckColObj = new GameObject("DerbyArenaDeck");
            deckColObj.transform.SetParent(arenaRoot.transform, false);
            deckColObj.tag = "Road";
            BoxCollider box = deckColObj.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, -deckThick * 0.5f, 0f);
            box.size = new Vector3(deckSize, deckThick, deckSize);

            // Tall skyscraper tower body cleanly recessed below top deck (top at y = -0.85m -> ZERO PSX Z-fighting!)
            CreateDecoPrimitive(PrimitiveType.Cube, "RooftopMainSkyscraper", arenaRoot.transform,
                new Vector3(0f, -24.85f, 0f), Quaternion.identity, new Vector3(deckSize - 0.6f, 48.0f, deckSize - 0.6f), roofConcreteMat);

            // Helipad subdivided 16x16 surface mesh at y = +0.04f (eliminates PSX giant-triangle warping & Z-fighting!)
            Texture2D helipadTex = BuildRooftopHelipadTexture(512);
            ownedAssets.Add(helipadTex);
            Mesh quadMesh = CreateSquareTopQuadMesh(deckSize, ownedAssets);
            GameObject surface = new GameObject("DerbyArenaSurfaceOverlay");
            surface.transform.SetParent(arenaRoot.transform, false);
            surface.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            surface.AddComponent<MeshFilter>().sharedMesh = quadMesh;
            MeshRenderer smr = surface.AddComponent<MeshRenderer>();
            smr.sharedMaterial = createRoadTexturedMat(helipadTex);
            smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Glowing Cyan & Magenta neon perimeter LED rails raised cleanly above the roof deck (bottom at y = +0.16f -> ZERO Z-fighting!)
            float half = deckSize * 0.5f - 0.35f;
            CreateDecoPrimitive(PrimitiveType.Cube, "NeonEdgeN", arenaRoot.transform, new Vector3(0f, 0.28f,  half), Quaternion.identity, new Vector3(deckSize, 0.24f, 0.72f), neonCyanMat);
            CreateDecoPrimitive(PrimitiveType.Cube, "NeonEdgeS", arenaRoot.transform, new Vector3(0f, 0.28f, -half), Quaternion.identity, new Vector3(deckSize, 0.24f, 0.72f), neonCyanMat);
            CreateDecoPrimitive(PrimitiveType.Cube, "NeonEdgeE", arenaRoot.transform, new Vector3( half, 0.28f, 0f), Quaternion.identity, new Vector3(0.72f, 0.24f, deckSize), neonMagentaMat);
            CreateDecoPrimitive(PrimitiveType.Cube, "NeonEdgeW", arenaRoot.transform, new Vector3(-half, 0.28f, 0f), Quaternion.identity, new Vector3(0.72f, 0.24f, deckSize), neonMagentaMat);

            // Deep midnight city floor far below
            CreateDecoPrimitive(PrimitiveType.Cube, "RooftopCityFloor", arenaRoot.transform,
                new Vector3(0f, -46f, 0f), Quaternion.identity, new Vector3(380f, 1f, 380f), towerBodyMat);

            // 18 Surrounding Glowing Cyber-Arcade Skyscraper Towers ringing all 4 sides
            Material[] winMats = { neonCyanMat, neonMagentaMat, neonGoldMat };
            for (int t = 0; t < 18; t++)
            {
                float ang = (t * 20f + 8f) * Mathf.Deg2Rad;
                float dist = (t % 2 == 0) ? 58f : 76f;
                float towerH = 38f + (t % 5) * 9f;
                float towerW = 14f + (t % 3) * 4f;
                Vector3 tPos = new Vector3(Mathf.Cos(ang) * dist, -46f + towerH * 0.5f, Mathf.Sin(ang) * dist);
                GameObject tw = new GameObject($"SkylineTower_{t}");
                tw.transform.SetParent(arenaRoot.transform, false);
                tw.transform.localPosition = tPos;
                CreateDecoPrimitive(PrimitiveType.Cube, "Shaft", tw.transform, Vector3.zero, Quaternion.identity,
                    new Vector3(towerW, towerH, towerW), (t % 2 == 0) ? towerBodyMat : towerAltMat);
                // Glowing neon crown stripe & window bands
                Material wm = winMats[t % winMats.Length];
                CreateDecoPrimitive(PrimitiveType.Cube, "Crown", tw.transform, new Vector3(0f, towerH * 0.48f, 0f), Quaternion.identity,
                    new Vector3(towerW + 0.4f, 1.2f, towerW + 0.4f), wm);
                CreateDecoPrimitive(PrimitiveType.Cube, "WinBandA", tw.transform, new Vector3(0f, towerH * 0.25f, 0f), Quaternion.identity,
                    new Vector3(towerW + 0.3f, 1.4f, towerW + 0.3f), wm);
                CreateDecoPrimitive(PrimitiveType.Cube, "WinBandB", tw.transform, new Vector3(0f, towerH * 0.04f, 0f), Quaternion.identity,
                    new Vector3(towerW + 0.3f, 1.4f, towerW + 0.3f), winMats[(t + 1) % winMats.Length]);
            }

            // Iconic Retro Neon Rooftop Arch Billboard on the far North edge (outside playfield)
            CreateDecoPrimitive(PrimitiveType.Cube, "RoofBillboardL", arenaRoot.transform, new Vector3(-16f, 6.5f, 33.2f), Quaternion.identity, new Vector3(1.6f, 13f, 1.6f), steelMat);
            CreateDecoPrimitive(PrimitiveType.Cube, "RoofBillboardR", arenaRoot.transform, new Vector3( 16f, 6.5f, 33.2f), Quaternion.identity, new Vector3(1.6f, 13f, 1.6f), steelMat);
            CreateDecoPrimitive(PrimitiveType.Cube, "RoofBillboardBar", arenaRoot.transform, new Vector3(0f, 12.2f, 33.2f), Quaternion.identity, new Vector3(34f, 2.2f, 1.4f), neonMagentaMat);
            CreateDecoPrimitive(PrimitiveType.Cube, "RoofBillboardTrim", arenaRoot.transform, new Vector3(0f, 10.7f, 33.2f), Quaternion.identity, new Vector3(30f, 0.7f, 1.6f), neonCyanMat);

            // 4 Cardinal HVAC Generator Bumpers
            Vector3[] bumpers =
            {
                new Vector3( 23f, 0f,   0f),
                new Vector3(-23f, 0f,   0f),
                new Vector3(  0f, 0f,  23f),
                new Vector3(  0f, 0f, -23f)
            };
            for (int b = 0; b < bumpers.Length; b++)
                createBumperPillar(bumpers[b], $"RooftopHvacBumper_{b}", 1.05f);

            // F-242: Place Neon Turbo Launch Strips on the 4 INNER CARDINAL runways (±12m) — completely clear of
            // the 4 diagonal corner spawn points (±17.32, ±17.32) and cleanly raised at y = 0.20f (0 Z-fighting!)
            if (createBoostPad != null)
            {
                createBoostPad(new Vector3( 12.5f, 0.20f,   0f), Vector3.left,    "RooftopTurbo_E");
                createBoostPad(new Vector3(-12.5f, 0.20f,   0f), Vector3.right,   "RooftopTurbo_W");
                createBoostPad(new Vector3(   0f,  0.20f,  12.5f), Vector3.back,  "RooftopTurbo_N");
                createBoostPad(new Vector3(   0f,  0.20f, -12.5f), Vector3.forward, "RooftopTurbo_S");
            }
        }

        // =========================================================================
        // 4. PIRATE GALLEON ARENA
        // =========================================================================
        private static void BuildPirateGalleonArena(
            GameObject arenaRoot,
            float radius,
            List<UnityEngine.Object> ownedAssets,
            Func<string, Color, float, bool, Material> getSolidMat,
            Func<Color, Material> createTransparentUnlitMat,
            Func<Texture2D, Material> createRoadTexturedMat,
            Func<float, float, int, bool, Mesh> createCylinderMesh,
            Func<float, int, Mesh> createFlatDiscMesh,
            Func<Vector3, string, float, GameObject> createBumperPillar)
        {
            Material darkWoodMat = getSolidMat("PirateDarkWood", new Color(0.32f, 0.19f, 0.10f, 1f), 0.22f, false);
            Material warmWoodMat = getSolidMat("PirateWarmWood", new Color(0.54f, 0.34f, 0.17f, 1f), 0.20f, false);
            Material sailCreamMat = getSolidMat("PirateSailCream", new Color(0.98f, 0.94f, 0.84f, 1f), 0.15f, false);
            Material sailRedMat = getSolidMat("PirateSailCrimson", new Color(0.86f, 0.18f, 0.18f, 1f), 0.25f, false);
            Material brassGoldMat = getSolidMat("PirateBrassGold", new Color(0.98f, 0.78f, 0.18f, 1f), 0.65f, false);
            Material oceanMat = getSolidMat("PirateCaribbeanSea", new Color(0.08f, 0.62f, 0.78f, 1f), 0.58f, false);
            Material sandMat = getSolidMat("PirateIslandSand", new Color(0.96f, 0.86f, 0.56f, 1f), 0.18f, false);
            Material palmGreenMat = getSolidMat("PiratePalmGreen", new Color(0.22f, 0.72f, 0.28f, 1f), 0.22f, false);
            Material ironMat = getSolidMat("PirateCannonIron", new Color(0.16f, 0.18f, 0.22f, 1f), 0.45f, false);

            BuildCircularDeckAndOverlay(arenaRoot, radius, ownedAssets, darkWoodMat, BuildPirateDeckFloorTexture(512), createRoadTexturedMat, createCylinderMesh, createFlatDiscMesh);

            // Turquoise Caribbean ocean sea far below
            CreateDecoPrimitive(PrimitiveType.Cylinder, "PirateCaribbeanSea", arenaRoot.transform,
                new Vector3(0f, -11.5f, 0f), Quaternion.identity, new Vector3(radius * 8.2f, 0.4f, radius * 8.2f), oceanMat);

            // Wooden galleon hull below the deck + brass portholes
            CreateDecoPrimitive(PrimitiveType.Cylinder, "PirateShipHull", arenaRoot.transform,
                new Vector3(0f, -4.2f, 0f), Quaternion.identity, new Vector3(radius * 1.96f, 3.8f, radius * 1.96f), darkWoodMat);
            CreateDecoPrimitive(PrimitiveType.Cylinder, "PirateGoldTrim", arenaRoot.transform,
                new Vector3(0f, -0.55f, 0f), Quaternion.identity, new Vector3(radius * 2.02f, 0.34f, radius * 2.02f), brassGoldMat);

            // Segmented Wooden Ship Railings (with 4 WIDE open diagonal "Walk-the-Plank" ring-out chutes!)
            for (int seg = 0; seg < 24; seg++)
            {
                float deg = seg * 15f;
                // Keep 4 wide 30-degree ring-out plank openings at 45°, 135°, 225°, 315°!
                bool isChute = Mathf.Abs(Mathf.DeltaAngle(deg, 45f)) < 16f
                    || Mathf.Abs(Mathf.DeltaAngle(deg, 135f)) < 16f
                    || Mathf.Abs(Mathf.DeltaAngle(deg, 225f)) < 16f
                    || Mathf.Abs(Mathf.DeltaAngle(deg, 315f)) < 16f;
                if (isChute) continue;

                float rad = deg * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(Mathf.Cos(rad) * (radius - 0.55f), 0.75f, Mathf.Sin(rad) * (radius - 0.55f));
                Vector3 tan = new Vector3(-Mathf.Sin(rad), 0f, Mathf.Cos(rad));

                // Physical low wooden rail guard so cars can bounce off rails OR get blasted out the 4 chutes!
                GameObject rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
                rail.name = $"PirateShipRail_{seg}";
                rail.transform.SetParent(arenaRoot.transform, false);
                rail.transform.localPosition = pos;
                rail.transform.localRotation = Quaternion.LookRotation(tan, Vector3.up);
                rail.transform.localScale = new Vector3(0.75f, 1.35f, 8.6f);
                rail.GetComponent<MeshRenderer>().sharedMaterial = warmWoodMat;

                CreateDecoPrimitive(PrimitiveType.Cylinder, $"PirateRailPost_{seg}", arenaRoot.transform,
                    new Vector3(Mathf.Cos(rad) * (radius - 0.55f), 1.05f, Mathf.Sin(rad) * (radius - 0.55f)),
                    Quaternion.identity, new Vector3(1.1f, 1.15f, 1.1f), darkWoodMat);
            }

            // 4 Iconic "Walk-the-Plank" wooden boarding ramps jutting out at the 4 diagonal ring-out chutes!
            float[] plankAngles = { 45f, 135f, 225f, 315f };
            for (int p = 0; p < plankAngles.Length; p++)
            {
                float rad = plankAngles[p] * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad));
                CreateDecoPrimitive(PrimitiveType.Cube, $"PiratePlank_{p}", arenaRoot.transform,
                    dir * (radius + 2.4f) + Vector3.up * 0.06f,
                    Quaternion.LookRotation(dir, Vector3.up),
                    new Vector3(4.2f, 0.25f, 6.2f), warmWoodMat);
            }

            // 2 Grand Pirate Masts with striped billowing sails on the far Northern edge (outside camera view obstruction!)
            Vector3[] mastPos = { new Vector3(-16f, 0f, 35.8f), new Vector3(16f, 0f, 35.8f) };
            for (int m = 0; m < mastPos.Length; m++)
            {
                GameObject mast = new GameObject($"PirateMast_{m}");
                mast.transform.SetParent(arenaRoot.transform, false);
                mast.transform.localPosition = mastPos[m];
                CreateDecoPrimitive(PrimitiveType.Cylinder, "Pole", mast.transform, new Vector3(0f, 11f, 0f), Quaternion.identity, new Vector3(1.4f, 11f, 1.4f), darkWoodMat);
                CreateDecoPrimitive(PrimitiveType.Cube, "Yardarm", mast.transform, new Vector3(0f, 15.5f, 0f), Quaternion.identity, new Vector3(14f, 0.8f, 0.8f), darkWoodMat);
                CreateDecoPrimitive(PrimitiveType.Cube, "MainSail", mast.transform, new Vector3(0f, 11.2f, 0.6f), Quaternion.Euler(8f, 0f, 0f), new Vector3(12.5f, 8.2f, 0.35f), sailCreamMat);
                CreateDecoPrimitive(PrimitiveType.Cube, "SailStripe", mast.transform, new Vector3(0f, 11.2f, 0.85f), Quaternion.Euler(8f, 0f, 0f), new Vector3(12.5f, 2.2f, 0.25f), sailRedMat);
                CreateDecoPrimitive(PrimitiveType.Cube, "TopFlag", mast.transform, new Vector3(2.2f, 21.5f, 0f), Quaternion.identity, new Vector3(4.5f, 1.8f, 0.25f), sailRedMat);
            }

            // 4 Tropical Palm-Tree Sandbar Islands in the Caribbean Sea!
            Vector3[] islands =
            {
                new Vector3(-68f, -11.2f,  52f),
                new Vector3( 72f, -11.2f,  48f),
                new Vector3( 70f, -11.2f, -54f),
                new Vector3(-66f, -11.2f, -52f)
            };
            for (int idx = 0; idx < islands.Length; idx++)
            {
                GameObject isl = new GameObject($"PirateIsland_{idx}");
                isl.transform.SetParent(arenaRoot.transform, false);
                isl.transform.localPosition = islands[idx];
                CreateDecoPrimitive(PrimitiveType.Cylinder, "Sandbar", isl.transform, Vector3.zero, Quaternion.identity, new Vector3(26f, 2.4f, 26f), sandMat);
                // Palm tree with curved trunk & 4 radiating fronds
                CreateDecoPrimitive(PrimitiveType.Cylinder, "PalmTrunk", isl.transform, new Vector3(1f, 6.2f, 0f), Quaternion.Euler(0f, 0f, 12f), new Vector3(1.1f, 5.5f, 1.1f), warmWoodMat);
                for (int fr = 0; fr < 4; fr++)
                {
                    CreateDecoPrimitive(PrimitiveType.Cube, $"Frond_{fr}", isl.transform,
                        new Vector3(-0.2f, 11.2f, 0f) + Quaternion.Euler(0f, fr * 90f, 0f) * new Vector3(3.2f, 0f, 0f),
                        Quaternion.Euler(18f, fr * 90f, 0f),
                        new Vector3(6.8f, 0.45f, 2.4f), palmGreenMat);
                }
            }

            // 4 Pirate Cannon-Barrel Bumpers + Live Absurd Comedy Mayhem (F-256)!
            Material krakenPurpleMat = getSolidMat("PirateKrakenPurple", new Color(0.56f, 0.16f, 0.78f, 1f), 0.45f, false);
            Material krakenSuckerMat = getSolidMat("PirateKrakenSucker", new Color(1.00f, 0.56f, 0.78f, 1f), 0.40f, false);
            Material krakenEyeWhiteMat = getSolidMat("PirateGooglyWhite", Color.white, 0.80f, true);
            Material krakenPupilMat = getSolidMat("PirateGooglyPupil", new Color(0.06f, 0.06f, 0.10f, 1f), 0.90f, true);
            Material duckYellowMat = getSolidMat("PirateRubberDuck", new Color(1.00f, 0.88f, 0.08f, 1f), 0.65f, false);
            Material duckOrangeMat = getSolidMat("PirateDuckBeak", new Color(1.00f, 0.46f, 0.06f, 1f), 0.55f, false);
            Material rumPoolMat = createTransparentUnlitMat(new Color(0.88f, 0.48f, 0.08f, 0.74f));
            Material tentacleWarnMat = createTransparentUnlitMat(new Color(0.82f, 0.18f, 0.96f, 0.52f));
            Material parrotRedMat = getSolidMat("PirateParrotRed", CartoonUITheme.HotCrimson, 0.45f, false);
            Material parrotBlueMat = getSolidMat("PirateParrotBlue", CartoonUITheme.ArcadeBlue, 0.45f, false);
            Material sharkFinMat = getSolidMat("PirateSharkFin", new Color(0.32f, 0.44f, 0.56f, 1f), 0.52f, false);

            Vector3[] bumpers =
            {
                new Vector3( 24.5f, 0f,   0f),
                new Vector3(-24.5f, 0f,   0f),
                new Vector3(  0f, 0f,  24.5f),
                new Vector3(  0f, 0f, -24.5f)
            };
            Transform[] cannonBarrels = new Transform[bumpers.Length];
            for (int b = 0; b < bumpers.Length; b++)
            {
                GameObject bm = createBumperPillar(bumpers[b], $"PirateCannonBumper_{b}", 1.05f);
                Vector3 toCenter = (-bumpers[b]).normalized;
                GameObject barrel = CreateDecoPrimitive(PrimitiveType.Cylinder, "CannonBarrel", bm.transform,
                    new Vector3(0f, 2.35f, 0f), Quaternion.LookRotation(toCenter, Vector3.up) * Quaternion.Euler(78f, 0f, 0f),
                    new Vector3(1.45f, 2.6f, 1.45f), ironMat);
                CreateDecoPrimitive(PrimitiveType.Cylinder, "CannonGoldRim", barrel.transform,
                    new Vector3(0f, 0.95f, 0f), Quaternion.identity, new Vector3(1.18f, 0.14f, 1.18f), brassGoldMat);
                cannonBarrels[b] = barrel.transform;
            }

            // 1. GIANT GOOGLY-EYED PURPLE KRAKEN wearing a tiny Pirate Captain Hat on the North Sea Rim!
            GameObject krakenRoot = new GameObject("GiantPirateKraken");
            krakenRoot.transform.SetParent(arenaRoot.transform, false);
            krakenRoot.transform.localPosition = new Vector3(0f, -1.8f, 42.5f);
            CreateDecoPrimitive(PrimitiveType.Sphere, "KrakenDome", krakenRoot.transform, new Vector3(0f, 8.5f, 0f), Quaternion.identity, new Vector3(16.5f, 18.5f, 15.0f), krakenPurpleMat);
            GameObject eyeL = CreateDecoPrimitive(PrimitiveType.Sphere, "GooglyEyeL", krakenRoot.transform, new Vector3(-3.8f, 10.2f, -6.2f), Quaternion.identity, new Vector3(4.6f, 4.6f, 2.8f), krakenEyeWhiteMat);
            GameObject eyeR = CreateDecoPrimitive(PrimitiveType.Sphere, "GooglyEyeR", krakenRoot.transform, new Vector3( 3.8f, 10.2f, -6.2f), Quaternion.identity, new Vector3(4.6f, 4.6f, 2.8f), krakenEyeWhiteMat);
            GameObject pupilL = CreateDecoPrimitive(PrimitiveType.Sphere, "GooglyPupilL", eyeL.transform, new Vector3(0f, 0f, -0.82f), Quaternion.identity, new Vector3(0.46f, 0.46f, 0.42f), krakenPupilMat);
            GameObject pupilR = CreateDecoPrimitive(PrimitiveType.Sphere, "GooglyPupilR", eyeR.transform, new Vector3(0f, 0f, -0.82f), Quaternion.identity, new Vector3(0.56f, 0.56f, 0.42f), krakenPupilMat);
            CreateDecoPrimitive(PrimitiveType.Cube, "KrakenHatBrim", krakenRoot.transform, new Vector3(0f, 17.5f, -0.5f), Quaternion.Euler(-8f, 0f, 10f), new Vector3(8.5f, 1.2f, 6.2f), ironMat);
            CreateDecoPrimitive(PrimitiveType.Cube, "KrakenHatCrown", krakenRoot.transform, new Vector3(0f, 19.6f, -0.5f), Quaternion.Euler(-8f, 0f, 10f), new Vector3(5.2f, 3.4f, 4.2f), ironMat);
            CreateDecoPrimitive(PrimitiveType.Sphere, "KrakenSkullBadge", krakenRoot.transform, new Vector3(0f, 19.6f, -2.7f), Quaternion.identity, new Vector3(2.0f, 2.0f, 0.8f), krakenEyeWhiteMat);

            // 2. 3 SLAMMING GIANT KRAKEN TENTACLES + Glowing Deck Warning Strips!
            Vector3[] tentacleBaseSpots = { new Vector3(-12.5f, 0.5f, 33.5f), new Vector3(0f, 0.5f, 33.5f), new Vector3(12.5f, 0.5f, 33.5f) };
            Vector3[] tentacleHitCenters = { new Vector3(-12.5f, 0f, 11.5f), new Vector3(0f, 0f, 10.0f), new Vector3(12.5f, 0f, 11.5f) };
            Transform[] tentaclePivots = new Transform[3];
            GameObject[] tentacleWarns = new GameObject[3];
            for (int t = 0; t < 3; t++)
            {
                GameObject warn = CreateDecoPrimitive(PrimitiveType.Cube, $"KrakenWarnLane_{t}", arenaRoot.transform,
                    tentacleHitCenters[t] + Vector3.up * 0.14f, Quaternion.identity, new Vector3(7.6f, 0.06f, 28.0f), tentacleWarnMat);
                warn.SetActive(false);
                tentacleWarns[t] = warn;

                GameObject piv = new GameObject($"KrakenTentaclePivot_{t}");
                piv.transform.SetParent(arenaRoot.transform, false);
                piv.transform.localPosition = tentacleBaseSpots[t];
                for (int seg = 0; seg < 6; seg++)
                {
                    float frac = seg / 5f;
                    float segLen = -3.8f - seg * 4.5f;
                    float thick = Mathf.Lerp(4.4f, 1.8f, frac);
                    CreateDecoPrimitive(PrimitiveType.Sphere, $"Seg_{seg}", piv.transform, new Vector3(0f, 1.2f, segLen), Quaternion.identity, new Vector3(thick, thick * 0.85f, 5.2f), krakenPurpleMat);
                    CreateDecoPrimitive(PrimitiveType.Cylinder, $"Sucker_{seg}", piv.transform, new Vector3(0f, 0.45f, segLen), Quaternion.identity, new Vector3(thick * 0.65f, 0.35f, thick * 0.65f), krakenSuckerMat);
                }
                piv.SetActive(false);
                tentaclePivots[t] = piv.transform;
            }

            // 3. GIANT JACK-IN-THE-BOX EXPLODING PIRATE TREASURE CHEST at Center (0, 0, 0)!
            GameObject chestRoot = new GameObject("GiantPirateTreasureChest");
            chestRoot.transform.SetParent(arenaRoot.transform, false);
            chestRoot.transform.localPosition = Vector3.zero;
            CreateDecoPrimitive(PrimitiveType.Cylinder, "ChestGlowRing", chestRoot.transform, new Vector3(0f, 0.08f, 0f), Quaternion.identity, new Vector3(8.4f, 0.05f, 8.4f), brassGoldMat);
            CreateDecoPrimitive(PrimitiveType.Cube, "ChestBase", chestRoot.transform, new Vector3(0f, 1.15f, 0f), Quaternion.identity, new Vector3(5.6f, 2.2f, 3.8f), darkWoodMat);
            CreateDecoPrimitive(PrimitiveType.Cube, "ChestBandL", chestRoot.transform, new Vector3(-2.1f, 1.15f, 0f), Quaternion.identity, new Vector3(0.55f, 2.35f, 4.0f), brassGoldMat);
            CreateDecoPrimitive(PrimitiveType.Cube, "ChestBandR", chestRoot.transform, new Vector3( 2.1f, 1.15f, 0f), Quaternion.identity, new Vector3(0.55f, 2.35f, 4.0f), brassGoldMat);
            CreateDecoPrimitive(PrimitiveType.Sphere, "GoldPileA", chestRoot.transform, new Vector3(-0.9f, 2.25f, 0f), Quaternion.identity, new Vector3(2.4f, 1.1f, 2.2f), brassGoldMat);
            CreateDecoPrimitive(PrimitiveType.Sphere, "GoldPileB", chestRoot.transform, new Vector3( 1.0f, 2.35f, 0.2f), Quaternion.identity, new Vector3(2.3f, 1.2f, 2.0f), brassGoldMat);
            GameObject chestLidPivot = new GameObject("ChestLidPivot");
            chestLidPivot.transform.SetParent(chestRoot.transform, false);
            chestLidPivot.transform.localPosition = new Vector3(0f, 2.25f, 1.9f);
            CreateDecoPrimitive(PrimitiveType.Cube, "ChestLid", chestLidPivot.transform, new Vector3(0f, 0.65f, -1.9f), Quaternion.identity, new Vector3(5.8f, 1.35f, 3.95f), warmWoodMat);
            CreateDecoPrimitive(PrimitiveType.Cube, "ChestLock", chestLidPivot.transform, new Vector3(0f, 0.2f, -3.95f), Quaternion.identity, new Vector3(1.1f, 1.1f, 0.45f), brassGoldMat);

            // 4. TWO GIANT TIPPED-OVER SPILLED RUM BARRELS (0.26x Drunk Rum Drift Puddles!)
            Vector3[] rumSpots = { new Vector3(-14.5f, 0f, -6.5f), new Vector3(14.5f, 0f, -6.5f) };
            for (int r = 0; r < rumSpots.Length; r++)
            {
                GameObject rumObj = new GameObject($"PirateSpilledRum_{r}");
                rumObj.transform.SetParent(arenaRoot.transform, false);
                rumObj.transform.localPosition = rumSpots[r];
                CreateDecoPrimitive(PrimitiveType.Cylinder, "RumPuddle", rumObj.transform, new Vector3(0f, 0.10f, 0f), Quaternion.identity, new Vector3(10.6f, 0.05f, 9.8f), rumPoolMat);
                CreateDecoPrimitive(PrimitiveType.Cylinder, "TippedBarrel", rumObj.transform, new Vector3((r == 0 ? -2.8f : 2.8f), 1.05f, 1.4f), Quaternion.Euler(0f, r * 140f + 25f, 82f), new Vector3(2.2f, 2.1f, 2.2f), warmWoodMat);
                CreateDecoPrimitive(PrimitiveType.Cylinder, "BarrelHoop", rumObj.transform, new Vector3((r == 0 ? -2.8f : 2.8f), 1.05f, 1.4f), Quaternion.Euler(0f, r * 140f + 25f, 82f), new Vector3(2.35f, 0.45f, 2.35f), ironMat);
            }

            // 5. GIANT CARTOON PIRATE PARROT perched on the Port Rim + CIRCLING CARTOON SHARK FIN + SEA RUBBER DUCKIES!
            GameObject parrotRoot = new GameObject("GiantPirateParrot");
            parrotRoot.transform.SetParent(arenaRoot.transform, false);
            parrotRoot.transform.localPosition = new Vector3(-31.5f, 2.5f, 16.5f);
            CreateDecoPrimitive(PrimitiveType.Sphere, "ParrotBody", parrotRoot.transform, new Vector3(0f, 3.2f, 0f), Quaternion.identity, new Vector3(4.6f, 6.2f, 4.4f), parrotRedMat);
            CreateDecoPrimitive(PrimitiveType.Sphere, "ParrotHead", parrotRoot.transform, new Vector3(0f, 7.2f, -0.4f), Quaternion.identity, new Vector3(3.6f, 3.4f, 3.6f), parrotRedMat);
            CreateDecoPrimitive(PrimitiveType.Sphere, "ParrotBeak", parrotRoot.transform, new Vector3(0f, 7.0f, -2.5f), Quaternion.identity, new Vector3(1.6f, 1.9f, 2.4f), duckYellowMat);
            CreateDecoPrimitive(PrimitiveType.Sphere, "ParrotEyePatch", parrotRoot.transform, new Vector3(1.2f, 7.6f, -1.5f), Quaternion.identity, new Vector3(1.1f, 1.1f, 0.7f), krakenPupilMat);
            GameObject wingL = CreateDecoPrimitive(PrimitiveType.Cube, "ParrotWingL", parrotRoot.transform, new Vector3(-2.6f, 3.8f, 0.4f), Quaternion.identity, new Vector3(3.8f, 0.75f, 2.8f), parrotBlueMat);
            GameObject wingR = CreateDecoPrimitive(PrimitiveType.Cube, "ParrotWingR", parrotRoot.transform, new Vector3( 2.6f, 3.8f, 0.4f), Quaternion.identity, new Vector3(3.8f, 0.75f, 2.8f), parrotBlueMat);

            GameObject sharkOrbit = new GameObject("CirclingSharkOrbit");
            sharkOrbit.transform.SetParent(arenaRoot.transform, false);
            sharkOrbit.transform.localPosition = new Vector3(0f, -10.0f, 0f);
            CreateDecoPrimitive(PrimitiveType.Cube, "GiantSharkFin", sharkOrbit.transform, new Vector3(44.5f, 3.2f, 0f), Quaternion.Euler(-16f, 0f, 0f), new Vector3(1.1f, 6.8f, 5.4f), sharkFinMat);

            Vector3[] seaDuckSpots = { new Vector3(-48f, -10f, -26f), new Vector3(50f, -10f, -22f), new Vector3(46f, -10f, 24f) };
            Transform[] seaDucks = new Transform[seaDuckSpots.Length];
            for (int sd = 0; sd < seaDuckSpots.Length; sd++)
            {
                GameObject dObj = BuildGiantRubberDucky($"SeaRubberDucky_{sd}", arenaRoot.transform, duckYellowMat, duckOrangeMat, krakenEyeWhiteMat, krakenPupilMat, 2.4f);
                dObj.transform.localPosition = seaDuckSpots[sd];
                seaDucks[sd] = dObj.transform;
            }

            // 6. Pool of 3 Flying Giant Cannon-Fired Rubber Duckies (with pirate eyepatches!) + Synthesized SFX!
            var comedy = arenaRoot.AddComponent<PirateComedyArenaBehaviour>();
            comedy.RumPuddleCenters = rumSpots;
            comedy.KrakenHeadPivot = krakenRoot.transform;
            comedy.KrakenPupilL = pupilL.transform;
            comedy.KrakenPupilR = pupilR.transform;
            comedy.TentaclePivots = tentaclePivots;
            comedy.TentacleWarnStrips = tentacleWarns;
            comedy.TentacleHitCenters = tentacleHitCenters;
            comedy.TreasureChestLid = chestLidPivot.transform;
            comedy.ParrotPivot = parrotRoot.transform;
            comedy.ParrotWingL = wingL.transform;
            comedy.ParrotWingR = wingR.transform;
            comedy.SharkOrbitPivot = sharkOrbit.transform;
            comedy.SeaDuckies = seaDucks;
            comedy.CannonBarrels = cannonBarrels;

            for (int fd = 0; fd < 3; fd++)
            {
                GameObject flyingDuck = BuildGiantRubberDucky($"GiantCannonRubberDucky_{fd}", arenaRoot.transform, duckYellowMat, duckOrangeMat, krakenEyeWhiteMat, krakenPupilMat, 1.0f);
                flyingDuck.SetActive(false);
                comedy.Duckies.Add(new PirateComedyArenaBehaviour.FlyingDuckyState { Root = flyingDuck.transform, Active = false });
            }

            AudioSource audioSrc = arenaRoot.AddComponent<AudioSource>();
            audioSrc.playOnAwake = false;
            audioSrc.loop = false;
            AudioManager.ConfigureExternalSfxSource(audioSrc, 0.28f);
            AudioClip squeakClip = SynthesizeDuckySqueakClip();
            AudioClip slamClip = SynthesizeKrakenSlamClip();
            ownedAssets.Add(squeakClip);
            ownedAssets.Add(slamClip);
            comedy.ComedyAudioSource = audioSrc;
            comedy.DuckySqueakClip = squeakClip;
            comedy.KrakenSlamClip = slamClip;
        }

        private static GameObject BuildGiantRubberDucky(string name, Transform parent, Material yellowMat, Material orangeMat, Material whiteMat, Material blackMat, float scale)
        {
            GameObject duck = new GameObject(name);
            duck.transform.SetParent(parent, false);
            duck.transform.localScale = Vector3.one * scale;
            CreateDecoPrimitive(PrimitiveType.Sphere, "Body", duck.transform, new Vector3(0f, 0f, 0f), Quaternion.identity, new Vector3(3.1f, 2.3f, 3.8f), yellowMat);
            CreateDecoPrimitive(PrimitiveType.Sphere, "Head", duck.transform, new Vector3(0f, 1.75f, 1.25f), Quaternion.identity, new Vector3(2.2f, 2.1f, 2.2f), yellowMat);
            CreateDecoPrimitive(PrimitiveType.Cube, "Beak", duck.transform, new Vector3(0f, 1.55f, 2.55f), Quaternion.identity, new Vector3(1.25f, 0.55f, 1.35f), orangeMat);
            CreateDecoPrimitive(PrimitiveType.Sphere, "EyeL", duck.transform, new Vector3(-0.78f, 2.05f, 1.85f), Quaternion.identity, Vector3.one * 0.62f, whiteMat);
            CreateDecoPrimitive(PrimitiveType.Sphere, "PupilL", duck.transform, new Vector3(-0.90f, 2.08f, 2.08f), Quaternion.identity, Vector3.one * 0.30f, blackMat);
            CreateDecoPrimitive(PrimitiveType.Sphere, "PirateEyepatch", duck.transform, new Vector3(0.80f, 2.05f, 1.85f), Quaternion.identity, new Vector3(0.75f, 0.72f, 0.45f), blackMat);
            CreateDecoPrimitive(PrimitiveType.Cube, "WingL", duck.transform, new Vector3(-1.55f, 0.25f, -0.1f), Quaternion.Euler(0f, 0f, 18f), new Vector3(0.55f, 1.25f, 2.1f), yellowMat);
            CreateDecoPrimitive(PrimitiveType.Cube, "WingR", duck.transform, new Vector3( 1.55f, 0.25f, -0.1f), Quaternion.Euler(0f, 0f, -18f), new Vector3(0.55f, 1.25f, 2.1f), yellowMat);
            return duck;
        }

        private static AudioClip SynthesizeDuckySqueakClip()
        {
            const int sr = 22050;
            const float dur = 0.28f;
            int n = Mathf.CeilToInt(sr * dur);
            float[] data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float u = t / dur;
                float env = Mathf.Sin(u * Mathf.PI);
                float freq = Mathf.Lerp(1180f, 1920f, Mathf.Sin(u * Mathf.PI));
                data[i] = (Mathf.Sin(2f * Mathf.PI * freq * t) * 0.6f + Mathf.Sin(4f * Mathf.PI * freq * t) * 0.25f) * env * 0.48f;
            }
            AudioClip clip = AudioClip.Create("PirateDuckySqueakSfx", n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip SynthesizeKrakenSlamClip()
        {
            const int sr = 22050;
            const float dur = 0.65f;
            int n = Mathf.CeilToInt(sr * dur);
            float[] data = new float[n];
            var rng = new System.Random(20270101);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Exp(-t * 5.2f);
                float thud = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(130f, 42f, t / dur) * t) * 0.72f;
                float splash = (float)(rng.NextDouble() * 2.0 - 1.0) * 0.42f;
                data[i] = Mathf.Clamp((thud + splash) * env, -0.92f, 0.92f);
            }
            AudioClip clip = AudioClip.Create("PirateKrakenSlamSfx", n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        // =========================================================================
        // SHARED ZERO-LEAK DECK, MESH, PARTICLE & PROCEDURAL TEXTURE HELPERS
        // =========================================================================
        private static void BuildCircularDeckAndOverlay(
            GameObject arenaRoot,
            float radius,
            List<UnityEngine.Object> ownedAssets,
            Material sideMat,
            Texture2D topTex,
            Func<Texture2D, Material> createRoadTexturedMat,
            Func<float, float, int, bool, Mesh> createCylinderMesh,
            Func<float, int, Mesh> createFlatDiscMesh)
        {
            ownedAssets.Add(topTex);

            GameObject deck = new GameObject("DerbyArenaDeck");
            deck.transform.SetParent(arenaRoot.transform, false);
            deck.tag = "Road";

            Mesh colMesh = createCylinderMesh(radius, 2.8f, 48, true);
            Mesh visMesh = createCylinderMesh(radius, 2.8f, 48, false);
            ownedAssets.Add(colMesh);
            ownedAssets.Add(visMesh);

            deck.AddComponent<MeshFilter>().sharedMesh = visMesh;
            deck.AddComponent<MeshRenderer>().sharedMaterial = sideMat;
            MeshCollider mc = deck.AddComponent<MeshCollider>();
            mc.sharedMesh = colMesh;
            mc.convex = true;

            GameObject overlay = new GameObject("DerbyArenaSurfaceOverlay");
            overlay.transform.SetParent(arenaRoot.transform, false);
            overlay.transform.localPosition = new Vector3(0f, 0.035f, 0f);
            Mesh discMesh = createFlatDiscMesh(radius + 0.05f, 64);
            ownedAssets.Add(discMesh);
            overlay.AddComponent<MeshFilter>().sharedMesh = discMesh;
            MeshRenderer omr = overlay.AddComponent<MeshRenderer>();
            omr.sharedMaterial = createRoadTexturedMat(topTex);
            omr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static Mesh CreateSquareTopQuadMesh(float size, List<UnityEngine.Object> ownedAssets)
        {
            // F-242: Subdivided 16x16 grid mesh eliminates PSX clip-snap giant-triangle distortion & depth Z-fighting!
            const int divs = 16;
            int vertsPerSide = divs + 1;
            float half = size * 0.5f;
            Vector3[] verts = new Vector3[vertsPerSide * vertsPerSide];
            Vector2[] uvs = new Vector2[verts.Length];
            int[] tris = new int[divs * divs * 6];

            for (int z = 0; z < vertsPerSide; z++)
            {
                float vz = (float)z / divs;
                float wz = Mathf.Lerp(-half, half, vz);
                for (int x = 0; x < vertsPerSide; x++)
                {
                    float vx = (float)x / divs;
                    float wx = Mathf.Lerp(-half, half, vx);
                    int idx = z * vertsPerSide + x;
                    verts[idx] = new Vector3(wx, 0f, wz);
                    uvs[idx] = new Vector2(vx, vz);
                }
            }

            int ti = 0;
            for (int z = 0; z < divs; z++)
            {
                for (int x = 0; x < divs; x++)
                {
                    int v0 = z * vertsPerSide + x;
                    int v1 = v0 + 1;
                    int v2 = v0 + vertsPerSide;
                    int v3 = v2 + 1;
                    tris[ti++] = v0; tris[ti++] = v2; tris[ti++] = v1;
                    tris[ti++] = v1; tris[ti++] = v2; tris[ti++] = v3;
                }
            }

            Mesh m = new Mesh { name = "RooftopSurfaceGrid" };
            m.vertices = verts;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            ownedAssets.Add(m);
            return m;
        }

        private static GameObject CreateDecoPrimitive(PrimitiveType type, string name, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Collider c = go.GetComponent<Collider>();
            if (c != null) UnityEngine.Object.Destroy(c);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return go;
        }

        private static void SpawnAmbientWeatherParticles(Transform parent, string name, Color tint, bool rising, float radius)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, rising ? -4f : 26f, 0f);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = CartoonParticleMaterials.GetSoftOrbMaterial(name, Color.white, additive: rising);
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var main = ps.main;
            main.playOnAwake = true;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 6.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(rising ? 3.2f : 4.5f, rising ? 6.5f : 7.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            main.startColor = tint;
            main.maxParticles = 90;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius;
            shape.rotation = new Vector3(rising ? -90f : 90f, 0f, 0f);

            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = 16f;
            ps.Play();
        }

        private static Texture2D BuildVolcanoFloorTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "VolcanoFloorTex", wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[size * size];
            Color basaltA = new Color(0.20f, 0.16f, 0.19f, 1f);
            Color basaltB = new Color(0.28f, 0.21f, 0.22f, 1f);
            Color magmaOrange = new Color(1.00f, 0.42f, 0.05f, 1f);
            Color magmaGold = new Color(1.00f, 0.85f, 0.18f, 1f);

            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                float dy = (y - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);
                    float n = Mathf.Sin(dx * 16f + Mathf.Cos(dy * 14f)) * 0.5f + 0.5f;
                    Color c = Color.Lerp(basaltA, basaltB, n);

                    // Glowing magma cracks radiating across the volcanic floor + fiery danger rim
                    float crack = Mathf.Abs(Mathf.Sin(ang * 6f + Mathf.Sin(r * 10f) * 0.55f));
                    float ringCrack = Mathf.Abs(r - 0.52f);
                    if (r > 0.85f)
                        c = Color.Lerp(magmaOrange, magmaGold, Mathf.Clamp01((r - 0.85f) / 0.12f));
                    else if ((crack < 0.065f && r > 0.18f) || ringCrack < 0.022f)
                        c = Color.Lerp(magmaOrange, magmaGold, 0.45f);
                    else if (r < 0.16f)
                        c = Color.Lerp(c, magmaOrange, 0.55f);

                    px[y * size + x] = (Color32)c;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        private static Texture2D BuildIceGlacierFloorTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "IceGlacierFloorTex", wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[size * size];
            Color iceBase = new Color(0.76f, 0.93f, 1.00f, 1f);
            Color iceDeep = new Color(0.56f, 0.84f, 0.98f, 1f);
            Color snowRing = new Color(0.96f, 0.99f, 1.00f, 1f);
            Color rinkBlue = new Color(0.18f, 0.58f, 0.94f, 1f);

            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                float dy = (y - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float shimmer = Mathf.Sin((dx + dy) * 18f) * 0.5f + 0.5f;
                    Color c = Color.Lerp(iceDeep, iceBase, shimmer * 0.65f + 0.35f);

                    // Crisp rink circles & geometric frost fracture lines
                    float frost = Mathf.Abs(Mathf.Sin(dx * 12f - dy * 9f));
                    if (frost < 0.03f) c = Color.Lerp(c, snowRing, 0.8f);
                    if (Mathf.Abs(r - 0.84f) < 0.035f || Mathf.Abs(r - 0.32f) < 0.025f)
                        c = rinkBlue;
                    else if (r > 0.88f)
                        c = snowRing;

                    px[y * size + x] = (Color32)c;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        private static Texture2D BuildRooftopHelipadTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "RooftopHelipadTex", wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[size * size];
            Color slate = new Color(0.18f, 0.20f, 0.28f, 1f);
            Color slateDark = new Color(0.14f, 0.15f, 0.22f, 1f);
            Color yellow = new Color(1.00f, 0.84f, 0.14f, 1f);
            Color cyan = new Color(0.14f, 0.94f, 1.00f, 1f);
            Color magenta = new Color(0.98f, 0.22f, 0.72f, 1f);

            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                float ny = (y - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - half) / half;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    bool grid = ((x % 32) < 2) || ((y % 32) < 2);
                    Color c = grid ? slateDark : slate;

                    // Outer hazard yellow/black stripe border along the rooftop ledge!
                    float edge = Mathf.Max(Mathf.Abs(nx), Mathf.Abs(ny));
                    if (edge > 0.88f)
                    {
                        bool stripe = (((x + y) / 14) & 1) == 0;
                        c = stripe ? yellow : slateDark;
                    }
                    else if (edge > 0.84f)
                    {
                        c = cyan;
                    }
                    else
                    {
                        // Bold Center Helipad Circle + Giant Yellow "H"
                        if (Mathf.Abs(r - 0.42f) < 0.036f)
                            c = yellow;
                        else if (Mathf.Abs(r - 0.47f) < 0.016f)
                            c = magenta;

                        bool hLeft = Mathf.Abs(nx + 0.14f) < 0.048f && Mathf.Abs(ny) < 0.22f;
                        bool hRight = Mathf.Abs(nx - 0.14f) < 0.048f && Mathf.Abs(ny) < 0.22f;
                        bool hBar = Mathf.Abs(nx) < 0.16f && Mathf.Abs(ny) < 0.046f;
                        if (hLeft || hRight || hBar)
                            c = yellow;
                    }

                    px[y * size + x] = (Color32)c;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        private static Texture2D BuildPirateDeckFloorTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "PirateDeckFloorTex", wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[size * size];
            Color woodA = new Color(0.62f, 0.40f, 0.21f, 1f);
            Color woodB = new Color(0.52f, 0.33f, 0.16f, 1f);
            Color seam = new Color(0.26f, 0.15f, 0.08f, 1f);
            Color gold = new Color(0.98f, 0.80f, 0.22f, 1f);
            Color cream = new Color(0.98f, 0.94f, 0.82f, 1f);

            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                float dy = (y - half) / half;
                int plankRow = y / 22;
                bool horizSeam = (y % 22) < 2;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    bool vertSeam = ((x + plankRow * 47) % 88) < 2;
                    float grain = Mathf.Sin(x * 0.15f + plankRow * 1.7f) * 0.5f + 0.5f;
                    Color c = (horizSeam || vertSeam) ? seam : Color.Lerp(woodB, woodA, grain);

                    // Golden Compass Rose painted in the center of the Pirate Galleon deck!
                    if (Mathf.Abs(r - 0.34f) < 0.024f || Mathf.Abs(r - 0.88f) < 0.032f)
                        c = gold;
                    else if (r < 0.32f)
                    {
                        float ax = Mathf.Abs(dx), ay = Mathf.Abs(dy);
                        if (ax + ay * 3.5f < 0.30f || ay + ax * 3.5f < 0.30f)
                            c = (dx * dy >= 0f) ? gold : cream;
                    }

                    px[y * size + x] = (Color32)c;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }
    }
}
