using System.Collections.Generic;
using System.Reflection;
using MotorBrawl.Core;
using MotorBrawl.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MotorBrawl.Derby
{
    /// <summary>
    /// Transforms ProceduralMapSceneTest into a spectacular, exaggerated circular Derby Colosseum (F-009 / F-012):
    /// - Dynamic Smash-Bros-style camera following the live centroid of all active cars with smooth auto-zoom & impact shake.
    /// - High-energy floating stadium with animated sweeping floodlights, glowing cliff danger rim, under-thruster halo,
    ///   4 built-in Turbo Boost Pads, and 4 corner Super Pinball Bumpers.
    /// - Rotating live Chaos Events (Spinning Sweeper, Item Box Frenzy, Turbo Overdrive, Bomb Barrage) + pop-up Jump Pads
    ///   so matches stay wild and never feel monotonous.
    /// - Compatible with Deathmatch, Hot Potato, Crown Rush, Smart CPU AI, and Online Multiplayer with zero memory leaks.
    /// </summary>
    public class DerbyArenaManager : MonoBehaviour
    {
        public static DerbyArenaManager Instance { get; private set; }
        public static bool IsDerbyActive => Instance != null && Instance.enabled && GameModeConfig.IsDerbyArena;

        public Vector3 ArenaCenter => _arenaCenter;
        public float ArenaRadius => _arenaRadius;
        public GameObject ArenaRoot => _arenaRoot;
        public int SpawnedBoxesCount { get; private set; }
        public int SpawnedObstaclesCount { get; private set; }
        public DerbyChaosEventType ActiveChaosEvent { get; private set; } = DerbyChaosEventType.None;
        public Vector3 CurrentCameraFocus => _currentCameraFocus;
        public Vector3 CurrentCameraOffset => _currentCameraOffset;
        public bool IsTurboOverdriveActive => ActiveChaosEvent == DerbyChaosEventType.TurboOverdrive;

        private readonly Vector3 _arenaCenter = Vector3.zero;
        private readonly float _arenaRadius = DerbyArenaEngine.DefaultArenaRadius;

        private GameObject _arenaRoot;
        private PlayersManager _playersManager;
        private MapWarningObstacle _warningSystem;
        private System.Random _rng;

        // Cached camera references (zero per-frame reflection or Find calls!)
        private Transform _cameraTarget;
        private Camera _mainCam;
        private CameraFollow _cameraFollow;
        private FieldInfo _camPosOffsetField;
        private FieldInfo _camRotOffsetField;
        private FieldInfo _camLerpSpeedField;
        private Vector3 _currentCameraFocus;
        private Vector3 _currentCameraOffset;
        private float _currentFov = 58f;
        private float _shakeIntensity;
        private float _shakeTimer;
        private float _shakeDuration;
        private readonly List<Vector3> _activeCarPosBuffer = new List<Vector3>(8);

        // Dynamic stadium visual animation references
        private Material _rimEnergyMat;
        private Material _thrusterHaloMat;
        private Material _turboPadMat;
        private Material _spotlightGoldMat;
        private Material _spotlightCyanMat;
        private readonly List<Transform> _spotlightPivots = new List<Transform>();
        private readonly List<DerbyBoostPadBehaviour> _boostPads = new List<DerbyBoostPadBehaviour>();

        // Rotating Sweeper hazard (raised during SpinningSweeper Chaos Event)
        private Transform _sweeperPivot;
        private float _sweeperTargetY = -3.2f;
        private float _sweeperSpinSpeed = 95f;

        // Center Overdrive Ring (active during TurboOverdrive Chaos Event)
        private GameObject _centerOverdriveRing;

        // Chaos Event state
        private float _chaosEventTimer = DerbyArenaEngine.FirstChaosEventDelay;
        private float _chaosEventRemaining;
        private float _barrageDropTimer;
        private int _chaosEventCycle;

        // Event Banner HUD
        private GameObject _eventBannerCanvas;
        private RectTransform _eventBannerPill;
        private TMP_Text _eventBannerText;
        private Image _eventBannerBg;
        private FinishRoundMenu _finishMenu;
        private float _bannerPopTimer;

        // Prefabs
        private GameObject _boxPrefab;
        private GameObject _explosiveBarrelPrefab;
        private GameObject _mobileBarrelPrefab;
        private GameObject _puddlePrefab;

        // Pooled/tracked arena objects & owned GPU assets (destroyed cleanly in OnDestroy for 0 memory leak!)
        private readonly List<GameObject> _activeBoxes = new List<GameObject>();
        private readonly List<DerbyTimedObstacle> _activeObstacles = new List<DerbyTimedObstacle>();
        private readonly List<Object> _ownedAssets = new List<Object>();
        private static Material _sharedSparkParticleMat;

        private float _boxSpawnTimer = 0.45f;
        private float _obstacleSpawnTimer = 2.0f;
        private int _obstacleCycleIndex;
        private bool _carsPositioned;

        private struct DerbyTimedObstacle
        {
            public GameObject Obj;
            public float ExpireTime;
        }

        public static void TriggerCameraShake(float intensity, float duration = 0.28f)
        {
            if (Instance == null || !IsDerbyActive) return;
            if (intensity > Instance._shakeIntensity || Instance._shakeTimer <= 0f)
            {
                Instance._shakeIntensity = Mathf.Clamp(intensity, 0.1f, 3.2f);
                Instance._shakeDuration = Mathf.Max(0.08f, duration);
                Instance._shakeTimer = Instance._shakeDuration;
            }
        }

        public static void NotifyCarRingOut(Vector3 worldPos)
        {
            if (Instance == null || !IsDerbyActive) return;
            Vector3 edgePos = DerbyArenaEngine.ClampInsideRadius(worldPos, Instance._arenaCenter, Instance._arenaRadius + 0.5f);
            edgePos.y = Instance._arenaCenter.y + 1.8f;
            SpawnDerbySparkBurst(edgePos, CartoonUITheme.HotCrimson, CartoonUITheme.SunGold, 44, 18f);
            TriggerCameraShake(1.35f, 0.36f);
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            // Immediately stop procedural road generation and road camera scrolling BEFORE their Start() runs!
            GenerateNewTile gen = FindObjectOfType<GenerateNewTile>();
            if (gen != null) gen.enabled = false;

            CameraNavFollowScript camNav = FindObjectOfType<CameraNavFollowScript>();
            if (camNav != null) camNav.enabled = false;

            GameObject targetObj = GameObject.FindGameObjectWithTag("CameraObjective");
            if (targetObj != null)
            {
                Transform camLimitsGroup = targetObj.transform.Find("CamLimits");
                if (camLimitsGroup != null)
                    camLimitsGroup.gameObject.SetActive(false);
            }
        }

        private void Start()
        {
            _rng = new System.Random(20261207);

            _boxPrefab = Resources.Load<GameObject>("Prefabs/Obstacles/ObjectRoll");
            _explosiveBarrelPrefab = Resources.Load<GameObject>("Prefabs/Obstacles/ExplosiveBarrel");
            _mobileBarrelPrefab = Resources.Load<GameObject>("Prefabs/Obstacles/MobileBarrel");
            _puddlePrefab = Resources.Load<GameObject>("Prefabs/Obstacles/Puddle");

            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            if (pmObj != null) _playersManager = pmObj.GetComponent<PlayersManager>();

            GameObject hudObj = GameObject.Find("HUD");
            if (hudObj != null)
            {
                Transform wt = hudObj.transform.Find("MapEventWarning");
                if (wt != null) _warningSystem = wt.GetComponent<MapWarningObstacle>();
            }

            HideLegacyRoadAndCameraLimits();
            BuildCircularDerbyArena();
            BuildDerbyEventBannerHUD();
            ConfigureDerbyCamera();
            PositionCarsInDerbyRing();

            // Spawn abundant starter pickup boxes immediately so Derby Arena starts packed with item chaos (F-014)!
            for (int b = 0; b < DerbyArenaEngine.StarterBoxCount; b++)
                SpawnModifierBox();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_eventBannerCanvas != null) Destroy(_eventBannerCanvas);
            for (int i = 0; i < _ownedAssets.Count; i++)
            {
                if (_ownedAssets[i] != null)
                    Destroy(_ownedAssets[i]);
            }
            _ownedAssets.Clear();
        }

        private void HideLegacyRoadAndCameraLimits()
        {
            GenerateNewTile gen = FindObjectOfType<GenerateNewTile>();
            if (gen != null) gen.enabled = false;

            GameObject startRoad = GameObject.Find("StartRoad");
            if (startRoad != null)
                startRoad.SetActive(false);

            // Disable procedural grass/ground planes that would prevent ring-out falls into the void
            foreach (MeshRenderer mr in FindObjectsOfType<MeshRenderer>(false))
            {
                if (mr == null || mr.gameObject == null) continue;
                string n = mr.gameObject.name.ToLowerInvariant();
                if (n.Contains("plane") || n.Contains("ground") || n.Contains("grass") || n.Contains("floor") || n.Contains("terrain"))
                {
                    if (mr.transform.parent == null || !mr.transform.IsChildOf(transform))
                        mr.gameObject.SetActive(false);
                }
            }

            // Disable ALL legacy Road Mode camera limits & triggers (CamLimits, Forward, Backward, TopCollider)
            // so cars drive freely across the entire 360-degree circular Derby Arena including the upper/north half!
            GameObject targetObj = GameObject.FindGameObjectWithTag("CameraObjective");
            if (targetObj != null)
            {
                Transform camLimitsGroup = targetObj.transform.Find("CamLimits");
                if (camLimitsGroup != null)
                    camLimitsGroup.gameObject.SetActive(false);

                foreach (Collider col in targetObj.GetComponentsInChildren<Collider>(true))
                {
                    if (col != null) col.enabled = false;
                }
            }

            GameObject[] camLimits = GameObject.FindGameObjectsWithTag("CamLimit");
            for (int i = 0; i < camLimits.Length; i++)
            {
                if (camLimits[i] != null)
                    camLimits[i].SetActive(false);
            }

            GameObject[] topColliders = GameObject.FindGameObjectsWithTag("TopCollider");
            for (int i = 0; i < topColliders.Length; i++)
            {
                if (topColliders[i] != null)
                    topColliders[i].SetActive(false);
            }

            foreach (RoadData rd in FindObjectsOfType<RoadData>(false))
            {
                if (rd != null && rd.gameObject != null)
                    rd.gameObject.SetActive(false);
            }
        }

        private void BuildCircularDerbyArena()
        {
            _arenaRoot = new GameObject("DerbyArenaWorld");
            _arenaRoot.transform.position = _arenaCenter;

            // 1. Main circular solid platform (48-segment cylinder, top face at y=0, tagged "Road" for wheel physics)
            GameObject deck = new GameObject("DerbyArenaDeck");
            deck.transform.SetParent(_arenaRoot.transform, false);
            deck.tag = "Road";

            Mesh deckMesh = CreateCylinderMesh(_arenaRadius, 2.8f, 48);
            _ownedAssets.Add(deckMesh);

            deck.AddComponent<MeshFilter>().sharedMesh = deckMesh;
            deck.AddComponent<MeshRenderer>().sharedMaterial = CreateDerbySurfaceMaterial();

            MeshCollider deckCol = deck.AddComponent<MeshCollider>();
            deckCol.sharedMesh = deckMesh;
            deckCol.convex = true;

            // 2. Vibrant Colosseum Arena surface overlay (checkered sectors, neon lanes, bold cliff hazard chevrons, star bullring)
            GameObject overlay = new GameObject("DerbyArenaSurfaceOverlay");
            overlay.transform.SetParent(_arenaRoot.transform, false);
            overlay.transform.localPosition = new Vector3(0f, 0.035f, 0f);

            Mesh discMesh = CreateFlatDiscMesh(_arenaRadius + 0.06f, 64);
            _ownedAssets.Add(discMesh);
            overlay.AddComponent<MeshFilter>().sharedMesh = discMesh;

            Texture2D arenaTex = BuildDerbyArenaTexture(512);
            _ownedAssets.Add(arenaTex);
            overlay.AddComponent<MeshRenderer>().sharedMaterial = CreateUnlitOrLitTexturedMaterial(arenaTex);

            // 3. Glowing animated cliff-rim neon hazard energy ring (visual only, zero collision)
            BuildRimEnergyRing();

            // 4. Chunky multi-tiered floating stadium hull + glowing cyan hover thruster halo beneath the deck
            GameObject hull = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            hull.name = "DerbyArenaUnderHull";
            Destroy(hull.GetComponent<Collider>());
            hull.transform.SetParent(_arenaRoot.transform, false);
            hull.transform.localPosition = new Vector3(0f, -2.5f, 0f);
            hull.transform.localScale = new Vector3(_arenaRadius * 1.78f, 1.55f, _arenaRadius * 1.78f);
            hull.GetComponent<MeshRenderer>().sharedMaterial = CreateSolidMaterial(CartoonUITheme.NavyPanel, 0.25f);

            GameObject lowerCore = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            lowerCore.name = "DerbyArenaThrusterCore";
            Destroy(lowerCore.GetComponent<Collider>());
            lowerCore.transform.SetParent(_arenaRoot.transform, false);
            lowerCore.transform.localPosition = new Vector3(0f, -4.4f, 0f);
            lowerCore.transform.localScale = new Vector3(_arenaRadius * 1.05f, 1.15f, _arenaRadius * 1.05f);
            lowerCore.GetComponent<MeshRenderer>().sharedMaterial = CreateSolidMaterial(CartoonUITheme.InkNavy, 0.35f);

            GameObject thrusterHalo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            thrusterHalo.name = "DerbyThrusterHalo";
            Destroy(thrusterHalo.GetComponent<Collider>());
            thrusterHalo.transform.SetParent(_arenaRoot.transform, false);
            thrusterHalo.transform.localPosition = new Vector3(0f, -3.55f, 0f);
            thrusterHalo.transform.localScale = new Vector3(_arenaRadius * 1.52f, 0.26f, _arenaRadius * 1.52f);
            _thrusterHaloMat = CreateSolidMaterial(new Color(0.18f, 0.85f, 1.0f, 1f), 0.85f, unlit: true);
            thrusterHalo.GetComponent<MeshRenderer>().sharedMaterial = _thrusterHaloMat;

            // 5. Eight grand floating Stadium Floodlight Towers with sweeping animated volumetric light cones!
            BuildStadiumFloodlightTowers();

            // 6. Four built-in Arena Turbo Boost Pads (N/S/E/W at r=13.5m, launching cars around the arena!)
            BuildPermanentTurboBoostPads();

            // 7. Four permanent Corner Super Pinball Bumpers (NE/NW/SE/SW at r=19.2m, safely outside 12.5m car spawn ring!)
            BuildPermanentCornerBumpers();

            // 8. Retractable Center Spinning Sweeper Beam (rises during SpinningSweeper Chaos Event)
            BuildSweeperHazardRig();

            // 9. Center Turbo Overdrive Ring (activates during TurboOverdrive Chaos Event)
            BuildCenterOverdriveRing();
        }

        private void BuildRimEnergyRing()
        {
            GameObject rimObj = new GameObject("DerbyRimEnergyRing");
            rimObj.transform.SetParent(_arenaRoot.transform, false);
            rimObj.transform.localPosition = new Vector3(0f, 0.14f, 0f);

            LineRenderer lr = rimObj.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.startWidth = 0.55f;
            lr.endWidth = 0.55f;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;

            const int segs = 64;
            lr.positionCount = segs;
            float r = _arenaRadius - 0.12f;
            for (int i = 0; i < segs; i++)
            {
                float rad = (i / (float)segs) * Mathf.PI * 2f;
                lr.SetPosition(i, new Vector3(Mathf.Cos(rad) * r, 0f, Mathf.Sin(rad) * r));
            }

            _rimEnergyMat = CreateTransparentUnlitMaterial(new Color(1.0f, 0.72f, 0.16f, 0.92f));
            lr.sharedMaterial = _rimEnergyMat;
        }

        private void BuildStadiumFloodlightTowers()
        {
            Material pylonBodyMat = CreateSolidMaterial(CartoonUITheme.NavyPanelMid, 0.35f);
            Material pylonTrimMat = CreateSolidMaterial(CartoonUITheme.InkNavy, 0.25f);
            Material pylonGlowGold = CreateSolidMaterial(CartoonUITheme.SunGold, 0.8f, unlit: true);
            Material pylonGlowBlue = CreateSolidMaterial(CartoonUITheme.ArcadeBlue, 0.8f, unlit: true);
            Material bannerRed = CreateSolidMaterial(CartoonUITheme.HotCrimson, 0.4f);
            Material bannerGold = CreateSolidMaterial(CartoonUITheme.SunGold, 0.4f);

            _spotlightGoldMat = CreateTransparentUnlitMaterial(new Color(1.0f, 0.86f, 0.28f, 0.11f));
            _spotlightCyanMat = CreateTransparentUnlitMaterial(new Color(0.22f, 0.78f, 1.0f, 0.11f));
            _spotlightPivots.Clear();

            const int pylonCount = 8;
            float pylonRingR = _arenaRadius + 8.0f;

            for (int i = 0; i < pylonCount; i++)
            {
                float rad = (i * 360f / pylonCount) * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(Mathf.Cos(rad) * pylonRingR, -1.5f, Mathf.Sin(rad) * pylonRingR);
                Vector3 inward = (_arenaCenter - pos);
                inward.y = 0f;
                Quaternion lookIn = inward.sqrMagnitude > 0.001f ? Quaternion.LookRotation(inward.normalized, Vector3.up) : Quaternion.identity;

                GameObject pylon = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pylon.name = $"DerbyStadiumPylon_{i}";
                Destroy(pylon.GetComponent<Collider>());
                pylon.transform.SetParent(_arenaRoot.transform, false);
                pylon.transform.localPosition = pos;
                pylon.transform.localRotation = lookIn;
                pylon.transform.localScale = new Vector3(2.4f, 7.2f, 2.4f);
                pylon.GetComponent<MeshRenderer>().sharedMaterial = pylonBodyMat;

                // Decorative stadium gantry crossbar + vibrant banner pennant
                GameObject gantry = GameObject.CreatePrimitive(PrimitiveType.Cube);
                gantry.name = $"StadiumLightBar_{i}";
                Destroy(gantry.GetComponent<Collider>());
                gantry.transform.SetParent(_arenaRoot.transform, false);
                gantry.transform.localPosition = pos + Vector3.up * 7.6f;
                gantry.transform.localRotation = lookIn;
                gantry.transform.localScale = new Vector3(5.2f, 1.15f, 1.1f);
                gantry.GetComponent<MeshRenderer>().sharedMaterial = pylonTrimMat;

                GameObject banner = GameObject.CreatePrimitive(PrimitiveType.Cube);
                banner.name = $"StadiumBanner_{i}";
                Destroy(banner.GetComponent<Collider>());
                banner.transform.SetParent(_arenaRoot.transform, false);
                banner.transform.localPosition = pos + Vector3.up * 4.4f + (lookIn * Vector3.forward * 1.35f);
                banner.transform.localRotation = lookIn;
                banner.transform.localScale = new Vector3(3.4f, 1.35f, 0.18f);
                banner.GetComponent<MeshRenderer>().sharedMaterial = (i % 2 == 0) ? bannerRed : bannerGold;

                GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                cap.name = $"PylonBeacon_{i}";
                Destroy(cap.GetComponent<Collider>());
                cap.transform.SetParent(_arenaRoot.transform, false);
                cap.transform.localPosition = pos + Vector3.up * 8.45f;
                cap.transform.localScale = new Vector3(2.8f, 1.4f, 1.8f);
                cap.transform.localRotation = lookIn;
                cap.GetComponent<MeshRenderer>().sharedMaterial = (i % 2 == 0) ? pylonGlowGold : pylonGlowBlue;

                // Sweeping translucent stadium spotlight beam pointing down toward the arena!
                GameObject beamPivot = new GameObject($"DerbySpotlightPivot_{i}");
                beamPivot.transform.SetParent(_arenaRoot.transform, false);
                beamPivot.transform.localPosition = pos + Vector3.up * 7.8f;
                beamPivot.transform.localRotation = lookIn * Quaternion.Euler(48f, 0f, 0f);
                _spotlightPivots.Add(beamPivot.transform);

                GameObject beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                beam.name = $"DerbySpotlightCone_{i}";
                Destroy(beam.GetComponent<Collider>());
                beam.transform.SetParent(beamPivot.transform, false);
                beam.transform.localPosition = new Vector3(0f, 0f, 11.5f);
                beam.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                beam.transform.localScale = new Vector3(3.8f, 11.5f, 3.8f);
                Renderer beamR = beam.GetComponent<Renderer>();
                beamR.sharedMaterial = (i % 2 == 0) ? _spotlightGoldMat : _spotlightCyanMat;
                beamR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private void BuildPermanentTurboBoostPads()
        {
            _boostPads.Clear();
            _turboPadMat = CreateSolidMaterial(new Color(0.10f, 0.90f, 1.0f, 1f), 0.85f, unlit: true);
            Material frameMat = CreateSolidMaterial(CartoonUITheme.InkNavy, 0.3f);
            Material chevronMat = CreateSolidMaterial(CartoonUITheme.SunGold, 0.85f, unlit: true);

            float padRadius = 18.5f;
            for (int i = 0; i < 4; i++)
            {
                // Offset cleanly at 22.5/112.5/202.5/292.5 deg (clear of both cardinal lanes and 45-deg spawn ring!)
                float angleDeg = 22.5f + i * 90f;
                float rad = angleDeg * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(Mathf.Cos(rad) * padRadius, 0.07f, Mathf.Sin(rad) * padRadius);
                // Tangential counter-clockwise racing flow around the circular colosseum!
                Vector3 tangent = new Vector3(-Mathf.Sin(rad), 0f, Mathf.Cos(rad));
                Quaternion rot = Quaternion.LookRotation(tangent, Vector3.up);

                GameObject pad = new GameObject($"DerbyBoostPad_{i}");
                pad.transform.SetParent(_arenaRoot.transform, false);
                pad.transform.localPosition = pos;
                pad.transform.localRotation = rot;

                GameObject frame = GameObject.CreatePrimitive(PrimitiveType.Cube);
                frame.name = "PadFrame";
                Destroy(frame.GetComponent<Collider>());
                frame.transform.SetParent(pad.transform, false);
                frame.transform.localPosition = Vector3.zero;
                frame.transform.localScale = new Vector3(3.4f, 0.12f, 5.2f);
                frame.GetComponent<MeshRenderer>().sharedMaterial = frameMat;

                GameObject glow = GameObject.CreatePrimitive(PrimitiveType.Cube);
                glow.name = "PadGlowStrip";
                Destroy(glow.GetComponent<Collider>());
                glow.transform.SetParent(pad.transform, false);
                glow.transform.localPosition = new Vector3(0f, 0.05f, 0f);
                glow.transform.localScale = new Vector3(2.85f, 0.08f, 4.6f);
                glow.GetComponent<MeshRenderer>().sharedMaterial = _turboPadMat;

                // 3 forward chevron bars indicating exact turbo direction
                for (int c = -1; c <= 1; c++)
                {
                    GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    bar.name = $"Chevron_{c + 1}";
                    Destroy(bar.GetComponent<Collider>());
                    bar.transform.SetParent(pad.transform, false);
                    bar.transform.localPosition = new Vector3(0f, 0.09f, c * 1.25f);
                    bar.transform.localScale = new Vector3(2.15f, 0.06f, 0.42f);
                    bar.GetComponent<MeshRenderer>().sharedMaterial = chevronMat;
                }

                BoxCollider trig = pad.AddComponent<BoxCollider>();
                trig.isTrigger = true;
                trig.center = new Vector3(0f, 0.65f, 0f);
                trig.size = new Vector3(3.3f, 1.4f, 5.0f);

                DerbyBoostPadBehaviour beh = pad.AddComponent<DerbyBoostPadBehaviour>();
                _boostPads.Add(beh);
            }
        }

        private void BuildPermanentCornerBumpers()
        {
            float bumperRadius = 26.5f;
            for (int i = 0; i < 4; i++)
            {
                float rad = (45f + i * 90f) * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(Mathf.Cos(rad) * bumperRadius, 0f, Mathf.Sin(rad) * bumperRadius);
                GameObject bumper = CreateBumperPillar(pos, $"DerbyCornerBumper_{i}", scaleMultiplier: 1.15f);
                bumper.GetComponent<DerbyBumperBehaviour>().BounceForce = 14.5f;
            }
        }

        private void BuildSweeperHazardRig()
        {
            GameObject pivotObj = new GameObject("DerbySweeperPivot");
            pivotObj.transform.SetParent(_arenaRoot.transform, false);
            pivotObj.transform.localPosition = new Vector3(0f, _sweeperTargetY, 0f);
            _sweeperPivot = pivotObj.transform;

            Material hubMat = CreateSolidMaterial(CartoonUITheme.InkNavy, 0.45f);
            Material armCrimson = CreateSolidMaterial(CartoonUITheme.HotCrimson, 0.65f);
            Material armGold = CreateSolidMaterial(CartoonUITheme.SunGold, 0.85f, unlit: true);

            GameObject hub = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            hub.name = "SweeperCenterHub";
            Destroy(hub.GetComponent<Collider>());
            hub.transform.SetParent(_sweeperPivot, false);
            hub.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            hub.transform.localScale = new Vector3(3.2f, 1.2f, 3.2f);
            hub.GetComponent<MeshRenderer>().sharedMaterial = hubMat;

            GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            cap.name = "SweeperHubCap";
            Destroy(cap.GetComponent<Collider>());
            cap.transform.SetParent(_sweeperPivot, false);
            cap.transform.localPosition = new Vector3(0f, 1.65f, 0f);
            cap.transform.localScale = new Vector3(2.2f, 1.1f, 2.2f);
            cap.GetComponent<MeshRenderer>().sharedMaterial = armGold;

            // Two opposite spinning crimson-gold hazard beams spanning radius ~15m (leaving generous outer driving lane!)
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject arm = new GameObject(side > 0 ? "DerbySweeperArm_A" : "DerbySweeperArm_B");
                arm.transform.SetParent(_sweeperPivot, false);
                arm.transform.localPosition = new Vector3(side * 8.0f, 0.85f, 0f);

                GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bar.name = "SweeperBeam";
                Destroy(bar.GetComponent<Collider>());
                bar.transform.SetParent(arm.transform, false);
                bar.transform.localScale = new Vector3(14.0f, 0.82f, 1.05f);
                bar.GetComponent<MeshRenderer>().sharedMaterial = armCrimson;

                GameObject stripe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                stripe.name = "SweeperGlowTrim";
                Destroy(stripe.GetComponent<Collider>());
                stripe.transform.SetParent(arm.transform, false);
                stripe.transform.localPosition = new Vector3(0f, 0.45f, 0f);
                stripe.transform.localScale = new Vector3(14.1f, 0.16f, 0.55f);
                stripe.GetComponent<MeshRenderer>().sharedMaterial = armGold;

                BoxCollider trig = arm.AddComponent<BoxCollider>();
                trig.isTrigger = true;
                trig.size = new Vector3(14.0f, 1.3f, 1.35f);

                arm.AddComponent<DerbySweeperArmBehaviour>();
            }
        }

        private void BuildCenterOverdriveRing()
        {
            _centerOverdriveRing = new GameObject("DerbyCenterOverdriveRing");
            _centerOverdriveRing.transform.SetParent(_arenaRoot.transform, false);
            _centerOverdriveRing.transform.localPosition = new Vector3(0f, 0.08f, 0f);

            GameObject ringDisc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ringDisc.name = "OverdriveGlowDisc";
            Destroy(ringDisc.GetComponent<Collider>());
            ringDisc.transform.SetParent(_centerOverdriveRing.transform, false);
            ringDisc.transform.localScale = new Vector3(10.5f, 0.06f, 10.5f);
            ringDisc.GetComponent<MeshRenderer>().sharedMaterial = CreateTransparentUnlitMaterial(new Color(1.0f, 0.82f, 0.14f, 0.42f));

            SphereCollider trig = _centerOverdriveRing.AddComponent<SphereCollider>();
            trig.isTrigger = true;
            trig.radius = 5.2f;
            DerbyBoostPadBehaviour overdrivePad = _centerOverdriveRing.AddComponent<DerbyBoostPadBehaviour>();
            overdrivePad.RadialOutwardBoost = true;
            overdrivePad.BaseBoostSpeed = 20f;

            _centerOverdriveRing.SetActive(false);
        }

        private void BuildDerbyEventBannerHUD()
        {
            _eventBannerCanvas = new GameObject("DerbyEventBannerCanvas");
            Canvas canvas = _eventBannerCanvas.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 55;

            CanvasScaler scaler = _eventBannerCanvas.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            GameObject pillObj = new GameObject("DerbyEventBanner");
            pillObj.transform.SetParent(_eventBannerCanvas.transform, false);
            _eventBannerPill = pillObj.AddComponent<RectTransform>();
            _eventBannerPill.anchorMin = new Vector2(0.5f, 1f);
            _eventBannerPill.anchorMax = new Vector2(0.5f, 1f);
            _eventBannerPill.pivot = new Vector2(0.5f, 1f);
            // Positioned cleanly below Crown Rush / Hot Potato HUD dashboards (or near top in Deathmatch!)
            bool hasTopModeBanner = GameModeConfig.IsHotPotato || GameModeConfig.IsCrownRush;
            _eventBannerPill.anchoredPosition = new Vector2(0f, hasTopModeBanner ? -156f : -24f);
            _eventBannerPill.sizeDelta = new Vector2(410f, 54f);

            _eventBannerBg = pillObj.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(_eventBannerBg, CartoonUITheme.HotCrimson, pill: true, shadowOffsetY: -5f, addInkBorder: true);

            GameObject txtObj = new GameObject("EventBannerLabel");
            txtObj.transform.SetParent(pillObj.transform, false);
            RectTransform txtRt = txtObj.AddComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = new Vector2(16f, 4f);
            txtRt.offsetMax = new Vector2(-16f, -4f);

            _eventBannerText = txtObj.AddComponent<TextMeshProUGUI>();
            TMP_FontAsset font = CartoonUITheme.GetCartoonFont();
            if (font != null) _eventBannerText.font = font;
            _eventBannerText.alignment = TextAlignmentOptions.Center;
            _eventBannerText.fontSize = 26f;
            _eventBannerText.fontStyle = FontStyles.Bold;
            _eventBannerText.color = Color.white;
            _eventBannerText.enableWordWrapping = false;
            _eventBannerText.text = "DERBY OVERDRIVE!";

            pillObj.SetActive(false);
        }

        private void ConfigureDerbyCamera()
        {
            GameObject targetObj = GameObject.FindGameObjectWithTag("CameraObjective");
            if (targetObj != null)
            {
                _cameraTarget = targetObj.transform;
                CameraNavFollowScript nav = targetObj.GetComponent<CameraNavFollowScript>();
                if (nav != null) nav.enabled = false;
                _currentCameraFocus = _arenaCenter + new Vector3(0f, 1.0f, 0f);
                _cameraTarget.position = _currentCameraFocus;
                _cameraTarget.rotation = Quaternion.identity;
            }

            _mainCam = Camera.main;
            _currentCameraOffset = new Vector3(0f, 29f, -25.5f);
            if (_mainCam != null)
            {
                _cameraFollow = _mainCam.GetComponent<CameraFollow>();
                if (_cameraFollow != null)
                {
                    var flags = BindingFlags.NonPublic | BindingFlags.Instance;
                    _camPosOffsetField = _cameraFollow.GetType().GetField("posOffset", flags);
                    _camRotOffsetField = _cameraFollow.GetType().GetField("rotOffset", flags);
                    _camLerpSpeedField = _cameraFollow.GetType().GetField("maxLerpSpeed", flags);

                    _camPosOffsetField?.SetValue(_cameraFollow, _currentCameraOffset);
                    _camRotOffsetField?.SetValue(_cameraFollow, new Vector3(0f, -1.2f, 0f));
                    _camLerpSpeedField?.SetValue(_cameraFollow, 6.5f);
                }

                _currentFov = 58f;
                _mainCam.fieldOfView = _currentFov;
                _mainCam.transform.position = _currentCameraFocus + _currentCameraOffset;
                _mainCam.transform.LookAt(_currentCameraFocus);
            }
        }

        private void PositionCarsInDerbyRing()
        {
            if (_playersManager == null || _playersManager.players == null) return;

            int count = Mathf.Min(4, _playersManager.players.Length);
            Vector3[] spawns = DerbyArenaEngine.ComputeCarSpawnPositions(count, _arenaCenter, DerbyArenaEngine.CarSpawnRingRadius, 1.35f);

            for (int i = 0; i < count; i++)
            {
                Transform car = _playersManager.GetPlayer(i);
                if (car == null) continue;

                car.position = spawns[i];
                car.rotation = DerbyArenaEngine.ComputeInwardFacingRotation(spawns[i], _arenaCenter);

                Rigidbody rb = car.GetComponent<Rigidbody>();
                if (rb != null && !rb.isKinematic)
                {
                    rb.velocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
            }
            _carsPositioned = true;
        }

        private void Update()
        {
            if (!_carsPositioned && _playersManager != null)
                PositionCarsInDerbyRing();

            float dt = Time.deltaTime;
            bool isOnlineClient = MotorBrawl.Online.OnlineMultiplayerManager.Instance != null
                && MotorBrawl.Online.OnlineMultiplayerManager.Instance.IsClientOnly;

            UpdateDynamicDerbyCamera(dt, isOnlineClient);
            UpdateStadiumAnimations(dt);
            CleanupLists();

            if (!isOnlineClient)
            {
                UpdateChaosEvents(dt);

                _boxSpawnTimer -= dt;
                if (_boxSpawnTimer <= 0f)
                {
                    bool isFrenzy = ActiveChaosEvent == DerbyChaosEventType.BoxFrenzy;
                    _boxSpawnTimer = isFrenzy
                        ? DerbyArenaEngine.BoxFrenzySpawnInterval
                        : DerbyArenaEngine.BoxSpawnInterval;
                    int maxBoxes = isFrenzy
                        ? DerbyArenaEngine.MaxActiveBoxes + DerbyArenaEngine.BoxFrenzyBonusCap
                        : DerbyArenaEngine.MaxActiveBoxes;
                    int spawnBatch = (isFrenzy || _activeBoxes.Count < DerbyArenaEngine.BoxLowStockThreshold) ? 2 : 1;
                    for (int s = 0; s < spawnBatch && _activeBoxes.Count < maxBoxes; s++)
                        SpawnModifierBox();
                }

                _obstacleSpawnTimer -= dt;
                if (_obstacleSpawnTimer <= 0f)
                {
                    _obstacleSpawnTimer = DerbyArenaEngine.ObstacleSpawnInterval;
                    if (_activeObstacles.Count < DerbyArenaEngine.MaxActiveObstacles)
                        SpawnDerbyObstacle();
                }
            }
        }

        private void UpdateDynamicDerbyCamera(float dt, bool isOnlineClient)
        {
            if (_cameraTarget == null)
            {
                GameObject targetObj = GameObject.FindGameObjectWithTag("CameraObjective");
                if (targetObj != null) _cameraTarget = targetObj.transform;
            }
            if (_mainCam == null)
            {
                _mainCam = Camera.main;
                if (_mainCam != null && _cameraFollow == null)
                    _cameraFollow = _mainCam.GetComponent<CameraFollow>();
            }

            // Collect all active cars' live positions into reusable buffer (0 GC allocs!)
            _activeCarPosBuffer.Clear();
            if (_playersManager != null && _playersManager.players != null)
            {
                int limit = Mathf.Min(4, _playersManager.players.Length);
                for (int i = 0; i < limit; i++)
                {
                    Transform p = _playersManager.GetPlayer(i);
                    if (p == null) continue;
                    if (p.parent != null && !p.parent.gameObject.activeSelf) continue;
                    if (!p.gameObject.activeInHierarchy) continue;
                    _activeCarPosBuffer.Add(p.position);
                }
            }

            DerbyCameraRigTarget rig = DerbyArenaEngine.ComputeDynamicCameraRig(_activeCarPosBuffer, _arenaCenter, _arenaRadius);

            float focusSmooth = Mathf.Clamp01(dt * 5.2f);
            float zoomSmooth = Mathf.Clamp01(dt * 4.0f);
            _currentCameraFocus = Vector3.Lerp(_currentCameraFocus, rig.FocusPoint, focusSmooth);
            _currentCameraOffset = Vector3.Lerp(_currentCameraOffset, rig.CameraOffset, zoomSmooth);
            _currentFov = Mathf.Lerp(_currentFov, rig.TargetFov, zoomSmooth);

            // Compute decaying punchy arcade camera shake
            Vector3 shakeOffset = Vector3.zero;
            if (_shakeTimer > 0f)
            {
                _shakeTimer = Mathf.Max(0f, _shakeTimer - Time.unscaledDeltaTime);
                float falloff = _shakeDuration > 0.001f ? (_shakeTimer / _shakeDuration) : 0f;
                float amp = _shakeIntensity * falloff;
                float t = Time.unscaledTime * 55f;
                shakeOffset = new Vector3(Mathf.Sin(t * 1.1f) * amp, Mathf.Cos(t * 1.7f) * amp * 0.45f, Mathf.Sin(t * 1.4f + 1.3f) * amp);
            }

            if (_cameraTarget != null && !isOnlineClient)
            {
                _cameraTarget.position = _currentCameraFocus + shakeOffset;
                _cameraTarget.rotation = Quaternion.identity;
            }

            if (_cameraFollow != null && _camPosOffsetField != null)
            {
                _camPosOffsetField.SetValue(_cameraFollow, _currentCameraOffset);
            }

            if (_mainCam != null)
            {
                _mainCam.fieldOfView = _currentFov;
            }
        }

        private void UpdateStadiumAnimations(float dt)
        {
            float t = Time.time;

            // 1. Gently sweep stadium volumetric spotlights across the arena
            for (int i = 0; i < _spotlightPivots.Count; i++)
            {
                Transform pivot = _spotlightPivots[i];
                if (pivot == null) continue;
                float yawWave = Mathf.Sin(t * 0.85f + i * 0.9f) * 22f;
                float pitchWave = 46f + Mathf.Cos(t * 0.65f + i * 1.2f) * 8f;
                Vector3 toCenter = _arenaCenter - pivot.localPosition;
                toCenter.y = 0f;
                Quaternion baseLook = toCenter.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toCenter.normalized, Vector3.up) : Quaternion.identity;
                pivot.localRotation = baseLook * Quaternion.Euler(pitchWave, yawWave, 0f);
            }

            // 2. Pulse glowing cliff danger rim (accelerates & shifts fiery crimson during Chaos Events!)
            if (_rimEnergyMat != null)
            {
                bool chaosActive = ActiveChaosEvent != DerbyChaosEventType.None;
                float pulse = 0.5f + 0.5f * Mathf.Sin(t * (chaosActive ? 10f : 4.2f));
                Color rimCol = chaosActive
                    ? Color.Lerp(CartoonUITheme.HotCrimson, CartoonUITheme.SunGold, pulse)
                    : Color.Lerp(new Color(1.0f, 0.55f, 0.12f, 0.88f), new Color(1.0f, 0.88f, 0.25f, 0.98f), pulse);
                _rimEnergyMat.color = rimCol;
                if (_rimEnergyMat.HasProperty("_BaseColor")) _rimEnergyMat.SetColor("_BaseColor", rimCol);
            }

            // 3. Pulse turbo boost pad neon glow (flares blazing SunGold during TURBO OVERDRIVE!)
            if (_turboPadMat != null)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(t * (IsTurboOverdriveActive ? 14f : 6f));
                Color padCol = IsTurboOverdriveActive
                    ? Color.Lerp(CartoonUITheme.SunGold, new Color(1f, 0.45f, 0.12f, 1f), pulse)
                    : Color.Lerp(new Color(0.08f, 0.72f, 1.0f, 1f), new Color(0.32f, 1.0f, 0.96f, 1f), pulse);
                _turboPadMat.color = padCol;
                if (_turboPadMat.HasProperty("_BaseColor")) _turboPadMat.SetColor("_BaseColor", padCol);
            }

            // 4. Animate retractable Spinning Sweeper Arm
            if (_sweeperPivot != null)
            {
                Vector3 pos = _sweeperPivot.localPosition;
                pos.y = Mathf.MoveTowards(pos.y, _sweeperTargetY, dt * 6.5f);
                _sweeperPivot.localPosition = pos;

                if (pos.y > -2.4f)
                {
                    _sweeperPivot.Rotate(Vector3.up, _sweeperSpinSpeed * dt, Space.World);
                }
            }

            // 5. Animate Event Banner HUD spring pop (auto-hide cleanly if Victory modal opens)
            if (_eventBannerPill != null && _eventBannerPill.gameObject.activeSelf)
            {
                if (_finishMenu == null) _finishMenu = FindObjectOfType<FinishRoundMenu>(true);
                if (_finishMenu != null && _finishMenu.gameObject.activeInHierarchy)
                {
                    _eventBannerPill.gameObject.SetActive(false);
                }
                else if (_bannerPopTimer > 0f)
                {
                    _bannerPopTimer = Mathf.Max(0f, _bannerPopTimer - Time.unscaledDeltaTime);
                    float s = 1f + Mathf.Sin((_bannerPopTimer / 0.4f) * Mathf.PI) * 0.22f;
                    _eventBannerPill.localScale = Vector3.one * s;
                }
                else
                {
                    float breathe = 1f + Mathf.Sin(t * 6.5f) * 0.035f;
                    _eventBannerPill.localScale = Vector3.one * breathe;
                }
            }
        }

        private void UpdateChaosEvents(float dt)
        {
            if (ActiveChaosEvent != DerbyChaosEventType.None)
            {
                _chaosEventRemaining -= dt;

                if (ActiveChaosEvent == DerbyChaosEventType.BombardmentBarrage)
                {
                    _barrageDropTimer -= dt;
                    if (_barrageDropTimer <= 0f)
                    {
                        _barrageDropTimer = 2.45f;
                        SpawnBombardmentDrop();
                    }
                }

                if (_chaosEventRemaining <= 0f)
                {
                    EndActiveChaosEvent();
                }
            }
            else
            {
                _chaosEventTimer -= dt;
                if (_chaosEventTimer <= 0f)
                {
                    DerbyChaosEventType next = DerbyArenaEngine.GetChaosEventForCycle(_chaosEventCycle++);
                    TriggerChaosEvent(next);
                }
            }
        }

        public void TriggerChaosEvent(DerbyChaosEventType eventType)
        {
            EndActiveChaosEvent();
            if (eventType == DerbyChaosEventType.None) return;

            ActiveChaosEvent = eventType;
            _chaosEventRemaining = DerbyArenaEngine.ChaosEventDuration;
            _chaosEventTimer = DerbyArenaEngine.ChaosEventCooldown;

            Color bannerCol = CartoonUITheme.HotCrimson;
            switch (eventType)
            {
                case DerbyChaosEventType.SpinningSweeper:
                    _sweeperTargetY = 0.0f;
                    _sweeperSpinSpeed = (_chaosEventCycle % 2 == 0) ? 54f : -54f;
                    bannerCol = CartoonUITheme.HotCrimson;
                    TriggerCameraShake(0.65f, 0.25f);
                    break;

                case DerbyChaosEventType.BoxFrenzy:
                    bannerCol = CartoonUITheme.SunGold;
                    for (int i = 0; i < DerbyArenaEngine.BoxFrenzyBurstCount; i++)
                    {
                        GameObject b = SpawnModifierBox();
                        if (b != null)
                            SpawnDerbySparkBurst(b.transform.position, CartoonUITheme.SunGold, Color.white, 14, 8f);
                    }
                    TriggerCameraShake(0.65f, 0.25f);
                    break;

                case DerbyChaosEventType.TurboOverdrive:
                    bannerCol = CartoonUITheme.ArcadeBlue;
                    if (_centerOverdriveRing != null) _centerOverdriveRing.SetActive(true);
                    TriggerCameraShake(0.8f, 0.28f);
                    break;

                case DerbyChaosEventType.BombardmentBarrage:
                    bannerCol = CartoonUITheme.HotOrange;
                    _barrageDropTimer = 0.35f;
                    TriggerCameraShake(0.85f, 0.3f);
                    break;
            }

            ShowEventBanner(DerbyArenaEngine.GetChaosEventBannerTitle(eventType), bannerCol);
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("CountdownNumbers_SFX", 1.25f);
        }

        private void EndActiveChaosEvent()
        {
            ActiveChaosEvent = DerbyChaosEventType.None;
            _sweeperTargetY = -3.2f;
            if (_centerOverdriveRing != null)
                _centerOverdriveRing.SetActive(false);
            if (_eventBannerPill != null)
                _eventBannerPill.gameObject.SetActive(false);
        }

        private void ShowEventBanner(string title, Color color)
        {
            if (_eventBannerPill == null || _eventBannerText == null || _eventBannerBg == null) return;
            _eventBannerText.text = title;
            _eventBannerText.color = (color == CartoonUITheme.SunGold) ? CartoonUITheme.InkNavy : Color.white;
            _eventBannerBg.color = color;
            _bannerPopTimer = 0.4f;
            _eventBannerPill.gameObject.SetActive(true);
        }

        private void SpawnBombardmentDrop()
        {
            Vector3 dropPos = FindOpenDerbySpot(2.0f, DerbyArenaEngine.SafeInteriorSpawnRadius, 0.1f, 3.0f);
            GameObject dropObj = new GameObject("DerbyBombardmentDrop");
            dropObj.transform.SetParent(_arenaRoot != null ? _arenaRoot.transform : null, false);
            dropObj.transform.position = dropPos;

            // Glowing crimson warning target ring on the floor before the bomb slams down!
            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "WarningTargetRing";
            Destroy(ring.GetComponent<Collider>());
            ring.transform.SetParent(dropObj.transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            ring.transform.localScale = new Vector3(7.6f, 0.04f, 7.6f);
            Material ringMat = CreateTransparentUnlitMaterial(new Color(0.98f, 0.16f, 0.20f, 0.42f));
            ring.GetComponent<MeshRenderer>().sharedMaterial = ringMat;

            GameObject bomb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bomb.name = "FallingBomb";
            Destroy(bomb.GetComponent<Collider>());
            bomb.transform.SetParent(dropObj.transform, false);
            bomb.transform.localPosition = new Vector3(0f, 22f, 0f);
            bomb.transform.localScale = Vector3.one * 1.9f;
            bomb.GetComponent<MeshRenderer>().sharedMaterial = CreateSolidMaterial(CartoonUITheme.HotCrimson, 0.6f);

            DerbyBombardmentBehaviour beh = dropObj.AddComponent<DerbyBombardmentBehaviour>();
            beh.Initialize(bomb.transform, ring.transform, blastRadius: 6.2f, blastForce: 15.5f);

            _activeObstacles.Add(new DerbyTimedObstacle { Obj = dropObj, ExpireTime = Time.time + 5.0f });
            SpawnedObstaclesCount++;
        }

        private void CleanupLists()
        {
            for (int i = _activeBoxes.Count - 1; i >= 0; i--)
            {
                if (_activeBoxes[i] == null)
                    _activeBoxes.RemoveAt(i);
            }

            float now = Time.time;
            for (int i = _activeObstacles.Count - 1; i >= 0; i--)
            {
                var entry = _activeObstacles[i];
                if (entry.Obj == null)
                {
                    _activeObstacles.RemoveAt(i);
                }
                else if (now >= entry.ExpireTime)
                {
                    Destroy(entry.Obj);
                    _activeObstacles.RemoveAt(i);
                }
            }
        }

        public GameObject SpawnModifierBox()
        {
            Vector3 spawnPos = FindOpenDerbySpot(2.2f, 25.5f, 1.35f, 3.2f);
            GameObject box;
            if (_boxPrefab != null)
            {
                box = Instantiate(_boxPrefab, spawnPos, Quaternion.identity, _arenaRoot != null ? _arenaRoot.transform : null);
            }
            else
            {
                box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.name = "DerbyModifierBox";
                box.transform.SetParent(_arenaRoot != null ? _arenaRoot.transform : null, false);
                box.transform.position = spawnPos;
                box.transform.localScale = Vector3.one * 1.4f;
                Collider col = box.GetComponent<Collider>();
                if (col != null) col.isTrigger = true;
                box.AddComponent<BoxModifierScript>();
            }

            _activeBoxes.Add(box);
            SpawnedBoxesCount++;
            return box;
        }

        public GameObject SpawnDerbyObstacle()
        {
            int choice = (_obstacleCycleIndex++) % 5;
            Vector3 spawnPos = FindOpenDerbySpot(3.5f, DerbyArenaEngine.SafeInteriorSpawnRadius + 1.5f, 0.9f, 4.5f);
            GameObject spawned = null;
            string warnLabel = "HAZARD!";
            Color warnColor = CartoonUITheme.HotOrange;

            if (choice == 0 && _explosiveBarrelPrefab != null)
            {
                spawned = Instantiate(_explosiveBarrelPrefab, spawnPos + Vector3.up * 0.4f, Quaternion.identity, _arenaRoot != null ? _arenaRoot.transform : null);
                warnLabel = "BOMB!";
                warnColor = CartoonUITheme.HotCrimson;
            }
            else if (choice == 1 && _mobileBarrelPrefab != null)
            {
                float edgeAngle = (float)(_rng.NextDouble() * Mathf.PI * 2.0);
                Vector3 edgePos = new Vector3(Mathf.Cos(edgeAngle) * (_arenaRadius * 0.72f), 1.3f, Mathf.Sin(edgeAngle) * (_arenaRadius * 0.72f));
                Quaternion inwardRot = DerbyArenaEngine.ComputeInwardFacingRotation(edgePos, _arenaCenter);
                spawned = Instantiate(_mobileBarrelPrefab, edgePos, inwardRot, _arenaRoot != null ? _arenaRoot.transform : null);
                spawnPos = edgePos;
                warnLabel = "BARREL!";
                warnColor = CartoonUITheme.HotOrange;
            }
            else if (choice == 2)
            {
                spawned = CreateJumpPad(new Vector3(spawnPos.x, 0.06f, spawnPos.z));
                warnLabel = "JUMP PAD!";
                warnColor = CartoonUITheme.Emerald;
            }
            else if (choice == 3 && _puddlePrefab != null)
            {
                spawned = Instantiate(_puddlePrefab, new Vector3(spawnPos.x, 0.06f, spawnPos.z), Quaternion.Euler(0f, (float)(_rng.NextDouble() * 360.0), 0f), _arenaRoot != null ? _arenaRoot.transform : null);
                warnLabel = "SLIPPERY!";
                warnColor = CartoonUITheme.ArcadeBlue;
            }
            else
            {
                spawned = CreateBumperPillar(new Vector3(spawnPos.x, 0f, spawnPos.z));
                warnLabel = "BUMPER!";
                warnColor = CartoonUITheme.RoyalPurple;
            }

            if (spawned != null)
            {
                _activeObstacles.Add(new DerbyTimedObstacle { Obj = spawned, ExpireTime = Time.time + 14f });
                SpawnedObstaclesCount++;

                if (_warningSystem != null)
                {
                    float uiX = Mathf.Clamp((spawnPos.x / _arenaRadius) * 440f, -420f, 420f);
                    _warningSystem.InstantiateWarning(new Vector3(uiX, 430f, 0f), 1.35f, warnLabel, warnColor);
                }
            }

            return spawned;
        }

        private GameObject CreateBumperPillar(Vector3 basePos, string objectName = "DerbyBumperPillar", float scaleMultiplier = 1f)
        {
            GameObject root = new GameObject(objectName);
            root.transform.SetParent(_arenaRoot != null ? _arenaRoot.transform : null, false);
            root.transform.position = basePos;

            GameObject core = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            core.name = "BumperCore";
            Destroy(core.GetComponent<Collider>());
            core.transform.SetParent(root.transform, false);
            core.transform.localPosition = new Vector3(0f, 1.15f * scaleMultiplier, 0f);
            core.transform.localScale = new Vector3(2.2f, 1.15f, 2.2f) * scaleMultiplier;
            core.GetComponent<MeshRenderer>().sharedMaterial = CreateSolidMaterial(CartoonUITheme.HotOrange, 0.55f);

            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "BumperBounceRing";
            Destroy(ring.GetComponent<Collider>());
            ring.transform.SetParent(root.transform, false);
            ring.transform.localPosition = new Vector3(0f, 1.25f * scaleMultiplier, 0f);
            ring.transform.localScale = new Vector3(2.85f, 0.30f, 2.85f) * scaleMultiplier;
            ring.GetComponent<MeshRenderer>().sharedMaterial = CreateSolidMaterial(CartoonUITheme.SunGold, 0.8f, unlit: true);

            CapsuleCollider col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 1.15f * scaleMultiplier, 0f);
            col.radius = 1.45f * scaleMultiplier;
            col.height = 2.4f * scaleMultiplier;

            root.AddComponent<DerbyBumperBehaviour>();
            return root;
        }

        private GameObject CreateJumpPad(Vector3 basePos)
        {
            GameObject root = new GameObject("DerbyJumpPad");
            root.transform.SetParent(_arenaRoot != null ? _arenaRoot.transform : null, false);
            root.transform.position = basePos;

            GameObject baseRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            baseRing.name = "JumpPadBase";
            Destroy(baseRing.GetComponent<Collider>());
            baseRing.transform.SetParent(root.transform, false);
            baseRing.transform.localScale = new Vector3(3.8f, 0.14f, 3.8f);
            baseRing.GetComponent<MeshRenderer>().sharedMaterial = CreateSolidMaterial(CartoonUITheme.InkNavy, 0.3f);

            GameObject glowCap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            glowCap.name = "JumpPadSpring";
            Destroy(glowCap.GetComponent<Collider>());
            glowCap.transform.SetParent(root.transform, false);
            glowCap.transform.localPosition = new Vector3(0f, 0.12f, 0f);
            glowCap.transform.localScale = new Vector3(3.1f, 0.12f, 3.1f);
            glowCap.GetComponent<MeshRenderer>().sharedMaterial = CreateSolidMaterial(CartoonUITheme.Emerald, 0.8f, unlit: true);

            SphereCollider trig = root.AddComponent<SphereCollider>();
            trig.isTrigger = true;
            trig.center = new Vector3(0f, 0.65f, 0f);
            trig.radius = 2.0f;

            root.AddComponent<DerbyJumpPadBehaviour>();
            return root;
        }

        public Vector3 PickSafeDerbyRespawnPosition(Transform requester)
        {
            return FindOpenDerbySpot(1.5f, 13.5f, 1.65f, 3.8f, requester);
        }

        private Vector3 FindOpenDerbySpot(float minR, float maxR, float y, float minCarDist, Transform ignoreCar = null)
        {
            Vector3 fallback = _arenaCenter + new Vector3(0f, y, 0f);
            for (int attempt = 0; attempt < 16; attempt++)
            {
                Vector3 candidate = DerbyArenaEngine.SampleUniformDiskPoint(_arenaCenter, minR, maxR, y, _rng);
                bool clear = true;

                if (_playersManager != null && _playersManager.players != null)
                {
                    for (int i = 0; i < _playersManager.players.Length; i++)
                    {
                        Transform p = _playersManager.GetPlayer(i);
                        if (p == null || p == ignoreCar) continue;
                        if (p.parent != null && !p.parent.gameObject.activeSelf) continue;
                        if (Vector3.Distance(p.position, candidate) < minCarDist)
                        {
                            clear = false;
                            break;
                        }
                    }
                }

                if (clear)
                {
                    for (int i = 0; i < _activeBoxes.Count; i++)
                    {
                        if (_activeBoxes[i] != null && Vector3.Distance(_activeBoxes[i].transform.position, candidate) < 3.2f)
                        {
                            clear = false;
                            break;
                        }
                    }
                }

                if (clear) return candidate;
            }
            return fallback;
        }

        public static void SpawnDerbySparkBurst(Vector3 pos, Color colA, Color colB, int count = 24, float speed = 13f)
        {
            GameObject fxObj = new GameObject("DerbySparkBurstFX");
            fxObj.transform.position = pos;

            ParticleSystem ps = fxObj.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.duration = 0.55f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.58f);
            main.startColor = new ParticleSystem.MinMaxGradient(colA, colB);
            main.gravityModifier = 0.7f;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Clamp(count, 6, 80)) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.45f;

            var renderer = fxObj.GetComponent<ParticleSystemRenderer>();
            if (_sharedSparkParticleMat == null)
            {
                Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Universal Render Pipeline/Unlit")
                    ?? Shader.Find("Sprites/Default");
                if (pShader != null)
                {
                    _sharedSparkParticleMat = new Material(pShader);
                    _sharedSparkParticleMat.color = Color.white;
                    if (_sharedSparkParticleMat.HasProperty("_BaseColor")) _sharedSparkParticleMat.SetColor("_BaseColor", Color.white);
                }
            }
            if (_sharedSparkParticleMat != null)
                renderer.sharedMaterial = _sharedSparkParticleMat;

            ps.Play();
            Destroy(fxObj, 1.4f);
        }

        private Material CreateDerbySurfaceMaterial()
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material m = new Material(s);
            Color col = new Color(0.18f, 0.21f, 0.30f, 1f);
            m.color = col;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.22f);
            _ownedAssets.Add(m);
            return m;
        }

        private Material CreateSolidMaterial(Color color, float smoothness = 0.4f, bool unlit = false)
        {
            Shader s = unlit
                ? (Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"))
                : (Shader.Find("MotorBrawl/URP/CarToonOutline") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            Material m = new Material(s);
            m.color = color;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_OutlinePixels")) m.SetFloat("_OutlinePixels", 2.2f);
            if (m.HasProperty("_OutlineWidth")) m.SetFloat("_OutlineWidth", 0.02f);
            if (m.HasProperty("_OutlineColor")) m.SetColor("_OutlineColor", CartoonUITheme.InkNavy);
            _ownedAssets.Add(m);
            return m;
        }

        private Material CreateTransparentUnlitMaterial(Color color)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
            Material m = new Material(s);
            if (m.HasProperty("_Surface"))
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            m.color = color;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            _ownedAssets.Add(m);
            return m;
        }

        private Material CreateUnlitOrLitTexturedMaterial(Texture2D tex)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Standard");
            Material m = new Material(s);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.25f);
            _ownedAssets.Add(m);
            return m;
        }

        private static Texture2D BuildDerbyArenaTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            Color32[] pixels = new Color32[size * size];
            Color asphalt = new Color(0.18f, 0.22f, 0.32f, 1f);
            Color asphaltLight = new Color(0.24f, 0.29f, 0.42f, 1f);
            Color innerRingCol = new Color(0.13f, 0.16f, 0.25f, 1f);
            Color neonCyan = new Color(0.14f, 0.82f, 1.0f, 1f);
            Color dangerRed = CartoonUITheme.HotCrimson;
            Color dangerGold = CartoonUITheme.SunGold;
            Color ink = CartoonUITheme.InkNavy;
            Color cream = CartoonUITheme.CreamCard;

            float half = size * 0.5f;
            float warnStart = DerbyArenaEngine.EdgeWarningInnerRadius / DerbyArenaEngine.DefaultArenaRadius; // ~0.846

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f - half) / half;
                    float ny = (y + 0.5f - half) / half;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float angle = Mathf.Atan2(ny, nx);

                    Color c = asphalt;

                    // Vibrant checkered colosseum sector panels
                    int sector = Mathf.FloorToInt(((angle + Mathf.PI) / (2f * Mathf.PI)) * 16f);
                    int ringBand = Mathf.FloorToInt(r * 6f);
                    if (((sector + ringBand) & 1) == 0)
                        c = Color.Lerp(asphalt, asphaltLight, 0.55f);

                    if (r > 0.965f)
                    {
                        c = ink;
                    }
                    else if (r >= warnStart)
                    {
                        // Bold angled hazard chevrons around the open cliff rim
                        float chevronPhase = ((angle + Mathf.PI) / (2f * Mathf.PI)) * 28f + (r - warnStart) * 8f;
                        int stripe = Mathf.FloorToInt(chevronPhase);
                        c = (stripe & 1) == 0 ? dangerRed : dangerGold;
                        if (r < warnStart + 0.018f)
                            c = ink;
                    }
                    else if (Mathf.Abs(r - 0.52f) < 0.016f)
                    {
                        // Glowing neon-cyan racing lane ring
                        int dash = Mathf.FloorToInt(((angle + Mathf.PI) / (2f * Mathf.PI)) * 36f);
                        c = (dash & 1) == 0 ? neonCyan : Color.Lerp(c, cream, 0.35f);
                    }
                    else if (r <= 0.22f)
                    {
                        // Bold championship star bullring center medallion
                        float starWave = 0.145f + 0.032f * Mathf.Cos(angle * 8f);
                        if (r > 0.202f) c = ink;
                        else if (r > 0.168f) c = dangerGold;
                        else if (r > 0.154f) c = ink;
                        else if (r <= starWave && r > 0.06f) c = Color.Lerp(innerRingCol, neonCyan, 0.45f);
                        else if (r <= 0.06f) c = dangerGold;
                        else c = innerRingCol;
                    }

                    if (r > 0.22f && r < warnStart - 0.02f)
                    {
                        if (Mathf.Abs(nx) < 0.010f || Mathf.Abs(ny) < 0.010f)
                            c = Color.Lerp(c, cream, 0.28f);
                    }

                    pixels[y * size + x] = c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(true, false);
            return tex;
        }

        private static Mesh CreateFlatDiscMesh(float radius, int segments)
        {
            Mesh mesh = new Mesh { name = "DerbyDiscMesh" };
            Vector3[] verts = new Vector3[segments + 1];
            Vector2[] uvs = new Vector2[segments + 1];
            int[] tris = new int[segments * 3];

            verts[0] = Vector3.zero;
            uvs[0] = new Vector2(0.5f, 0.5f);

            for (int i = 0; i < segments; i++)
            {
                float rad = (i * 2f * Mathf.PI) / segments;
                float cx = Mathf.Cos(rad);
                float sz = Mathf.Sin(rad);
                verts[i + 1] = new Vector3(cx * radius, 0f, sz * radius);
                uvs[i + 1] = new Vector2(0.5f + cx * 0.5f, 0.5f + sz * 0.5f);

                int next = (i + 1) % segments;
                tris[i * 3] = 0;
                tris[i * 3 + 1] = next + 1;
                tris[i * 3 + 2] = i + 1;
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh CreateCylinderMesh(float radius, float height, int segments)
        {
            Mesh mesh = new Mesh { name = "DerbyCylinderMesh" };
            int vCount = (segments + 1) * 2 + 2;
            Vector3[] verts = new Vector3[vCount];
            Vector2[] uvs = new Vector2[vCount];
            List<int> tris = new List<int>(segments * 12);

            int topCenter = 0;
            int botCenter = 1;
            verts[topCenter] = new Vector3(0f, 0f, 0f);
            verts[botCenter] = new Vector3(0f, -height, 0f);
            uvs[topCenter] = new Vector2(0.5f, 0.5f);
            uvs[botCenter] = new Vector2(0.5f, 0.5f);

            int topStart = 2;
            int botStart = topStart + segments + 1;

            for (int i = 0; i <= segments; i++)
            {
                float t = (float)i / segments;
                float rad = t * 2f * Mathf.PI;
                float cx = Mathf.Cos(rad);
                float sz = Mathf.Sin(rad);

                verts[topStart + i] = new Vector3(cx * radius, 0f, sz * radius);
                uvs[topStart + i] = new Vector2(0.5f + cx * 0.5f, 0.5f + sz * 0.5f);

                verts[botStart + i] = new Vector3(cx * radius, -height, sz * radius);
                uvs[botStart + i] = new Vector2(t, 0f);
            }

            for (int i = 0; i < segments; i++)
            {
                tris.Add(topCenter);
                tris.Add(topStart + i + 1);
                tris.Add(topStart + i);

                tris.Add(botCenter);
                tris.Add(botStart + i);
                tris.Add(botStart + i + 1);

                int t0 = topStart + i;
                int t1 = topStart + i + 1;
                int b0 = botStart + i;
                int b1 = botStart + i + 1;
                tris.Add(t0); tris.Add(t1); tris.Add(b0);
                tris.Add(t1); tris.Add(b1); tris.Add(b0);
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    /// <summary>
    /// Exaggerated cartoon super-pinball bumper inside Derby Arena that ricochets cars with huge knockback,
    /// squash-and-stretch pop, golden spark burst, and screen shake!
    /// </summary>
    public class DerbyBumperBehaviour : MonoBehaviour
    {
        public float BounceForce = 14f;
        private float _popTimer;

        private void OnCollisionEnter(Collision collision)
        {
            if (collision == null || collision.rigidbody == null || collision.rigidbody.isKinematic) return;
            Vector3 pushDir = collision.transform.position - transform.position;
            pushDir.y = 0f;
            if (pushDir.sqrMagnitude < 0.001f) pushDir = Vector3.forward;
            pushDir.Normalize();

            // Bias outer bumpers slightly toward arena center so they act as lively pinball guard-posts instead of cliff traps!
            Vector3 toCenter = Vector3.zero - transform.position;
            toCenter.y = 0f;
            if (toCenter.magnitude > 16f && toCenter.sqrMagnitude > 0.01f)
            {
                Vector3 inward = toCenter.normalized;
                if (Vector3.Dot(pushDir, inward) < 0.1f)
                    pushDir = (pushDir * 0.45f + inward * 0.85f).normalized;
            }

            collision.rigidbody.AddForce(pushDir * BounceForce + Vector3.up * 2.6f, ForceMode.VelocityChange);
            _popTimer = 0.28f;

            DerbyArenaManager.SpawnDerbySparkBurst(collision.transform.position + Vector3.up * 0.8f, CartoonUITheme.SunGold, CartoonUITheme.HotOrange, 16, 12f);
            DerbyArenaManager.TriggerCameraShake(0.45f, 0.18f);

            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("HitCar_SFX", 1.35f);
        }

        private void Update()
        {
            if (_popTimer > 0f)
            {
                _popTimer = Mathf.Max(0f, _popTimer - Time.deltaTime);
                float bump = 1f + Mathf.Sin((_popTimer / 0.28f) * Mathf.PI) * 0.34f;
                transform.localScale = new Vector3(bump, 1f / Mathf.Sqrt(bump), bump);
            }
            else if (transform.localScale != Vector3.one)
            {
                transform.localScale = Vector3.one;
            }
        }
    }

    /// <summary>
    /// High-energy Derby Turbo Boost Pad (or Center Overdrive Ring) that slings cars into blazing speed!
    /// </summary>
    public class DerbyBoostPadBehaviour : MonoBehaviour
    {
        public float BaseBoostSpeed = 24f;
        public bool RadialOutwardBoost = false;
        private readonly Dictionary<int, float> _cooldowns = new Dictionary<int, float>();

        private void OnTriggerEnter(Collider other)
        {
            ApplyPadBoost(other);
        }

        private void OnTriggerStay(Collider other)
        {
            ApplyPadBoost(other);
        }

        private void ApplyPadBoost(Collider other)
        {
            if (other == null) return;
            PlayerVehicleScript car = other.GetComponentInParent<PlayerVehicleScript>();
            if (car == null || car.vehicleRB == null || car.vehicleRB.isKinematic) return;

            int id = car.GetInstanceID();
            float now = Time.time;
            if (_cooldowns.TryGetValue(id, out float nextAllowed) && now < nextAllowed)
                return;
            _cooldowns[id] = now + 0.55f;

            // Always boost cleanly along the car's own aimed forward direction so players keep full steering control!
            Vector3 boostDir = car.transform.forward;
            boostDir.y = 0f;
            if (boostDir.sqrMagnitude < 0.01f)
            {
                boostDir = transform.forward;
                boostDir.y = 0f;
            }
            boostDir.Normalize();

            // Bias boost vector safely inward if car is pointed straight toward the outer cliff rim (F-017)
            Vector3 toCenter = Vector3.zero - car.transform.position;
            toCenter.y = 0f;
            float distFromCenter = toCenter.magnitude;
            if (distFromCenter > 16f && toCenter.sqrMagnitude > 0.01f)
            {
                Vector3 inward = toCenter / distFromCenter;
                if (Vector3.Dot(boostDir, inward) < 0.15f)
                    boostDir = (boostDir + inward * 0.65f).normalized;
            }

            float clampedBase = Mathf.Min(BaseBoostSpeed, 20f);
            float mult = (DerbyArenaManager.Instance != null && DerbyArenaManager.Instance.IsTurboOverdriveActive) ? 1.24f : 1.0f;
            float speed = clampedBase * mult;
            car.vehicleRB.velocity = new Vector3(boostDir.x * speed, Mathf.Max(car.vehicleRB.velocity.y, 0.8f), boostDir.z * speed);

            DerbyArenaManager.SpawnDerbySparkBurst(car.transform.position + Vector3.up * 0.5f, CartoonUITheme.ArcadeBlue, CartoonUITheme.SunGold, 16, 12f);
            DerbyArenaManager.TriggerCameraShake(0.35f, 0.14f);

            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Boost_SFX", 1.15f);
        }
    }

    /// <summary>
    /// Pop-up Derby Spring Jump Pad that vaults cars sky-high across the arena!
    /// </summary>
    public class DerbyJumpPadBehaviour : MonoBehaviour
    {
        private readonly Dictionary<int, float> _cooldowns = new Dictionary<int, float>();
        private float _popTimer;

        private void OnTriggerEnter(Collider other)
        {
            if (other == null) return;
            PlayerVehicleScript car = other.GetComponentInParent<PlayerVehicleScript>();
            if (car == null || car.vehicleRB == null || car.vehicleRB.isKinematic) return;

            int id = car.GetInstanceID();
            float now = Time.time;
            if (_cooldowns.TryGetValue(id, out float nextAllowed) && now < nextAllowed)
                return;
            _cooldowns[id] = now + 0.65f;

            Vector3 fwd = car.transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            fwd.Normalize();

            // Bias Jump Pad launch slightly inward when near the rim so jumping vaults you into the brawl instead of off the cliff!
            Vector3 toCenter = Vector3.zero - car.transform.position;
            toCenter.y = 0f;
            if (toCenter.magnitude > 16f && Vector3.Dot(fwd, toCenter.normalized) < 0.25f)
                fwd = (fwd * 0.55f + toCenter.normalized * 0.85f).normalized;

            car.vehicleRB.velocity = new Vector3(fwd.x * 10.5f, 12.0f, fwd.z * 10.5f);
            _popTimer = 0.25f;

            DerbyArenaManager.SpawnDerbySparkBurst(transform.position + Vector3.up * 0.4f, CartoonUITheme.Emerald, CartoonUITheme.SunGold, 20, 12f);
            DerbyArenaManager.TriggerCameraShake(0.45f, 0.18f);

            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("JumpSpring_SFX", 1.2f);
        }

        private void Update()
        {
            if (_popTimer > 0f)
            {
                _popTimer = Mathf.Max(0f, _popTimer - Time.deltaTime);
                float s = 1f + Mathf.Sin((_popTimer / 0.25f) * Mathf.PI) * 0.35f;
                transform.localScale = new Vector3(s, 1f + (s - 1f) * 2.0f, s);
            }
            else if (transform.localScale != Vector3.one)
            {
                transform.localScale = Vector3.one;
            }
        }
    }

    /// <summary>
    /// Giant rotating Sweeper Arm hazard (SpinningSweeper Chaos Event) that smashes cars toward the cliff!
    /// </summary>
    public class DerbySweeperArmBehaviour : MonoBehaviour
    {
        private readonly Dictionary<int, float> _hitCooldowns = new Dictionary<int, float>();

        private void OnTriggerEnter(Collider other)
        {
            SmashCar(other);
        }

        private void OnTriggerStay(Collider other)
        {
            SmashCar(other);
        }

        private void SmashCar(Collider other)
        {
            if (other == null) return;
            PlayerVehicleScript car = other.GetComponentInParent<PlayerVehicleScript>();
            if (car == null || car.vehicleRB == null || car.vehicleRB.isKinematic) return;

            int id = car.GetInstanceID();
            float now = Time.time;
            if (_hitCooldowns.TryGetValue(id, out float nextAllowed) && now < nextAllowed)
                return;
            _hitCooldowns[id] = now + 0.45f;

            Vector3 outward = car.transform.position - Vector3.zero;
            outward.y = 0f;
            if (outward.sqrMagnitude < 0.01f) outward = transform.forward;
            outward.Normalize();

            Vector3 tangent = Vector3.Cross(Vector3.up, outward).normalized;
            Vector3 launchDir = (outward * 0.72f + tangent * 0.68f).normalized;

            car.vehicleRB.AddForce(launchDir * 13.5f + Vector3.up * 3.8f, ForceMode.VelocityChange);

            DerbyArenaManager.SpawnDerbySparkBurst(car.transform.position + Vector3.up * 0.9f, CartoonUITheme.HotCrimson, CartoonUITheme.SunGold, 28, 17f);
            DerbyArenaManager.TriggerCameraShake(0.95f, 0.28f);

            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("ExplodingBarrel_SFX", 1.15f);
        }
    }

    /// <summary>
    /// Telegraphing aerial bomb drop during BombardmentBarrage Chaos Event: pulses warning ring,
    /// drops sphere onto the deck, and blasts nearby cars outward with massive knockback!
    /// </summary>
    public class DerbyBombardmentBehaviour : MonoBehaviour
    {
        private Transform _bomb;
        private Transform _ring;
        private float _blastRadius = 6.2f;
        private float _blastForce = 15.5f;
        private float _elapsed;
        private const float FallTime = 1.55f;
        private bool _detonated;

        public void Initialize(Transform bomb, Transform ring, float blastRadius, float blastForce)
        {
            _bomb = bomb;
            _ring = ring;
            _blastRadius = blastRadius;
            _blastForce = blastForce;
        }

        private void Update()
        {
            if (_detonated) return;

            _elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_elapsed / FallTime);

            if (_bomb != null)
            {
                float y = Mathf.Lerp(22f, 0.85f, t * t);
                _bomb.localPosition = new Vector3(0f, y, 0f);
                _bomb.Rotate(Vector3.up, 320f * Time.deltaTime, Space.Self);
            }

            if (_ring != null)
            {
                float pulse = 1f + Mathf.Sin(t * 24f) * 0.08f;
                float diameter = _blastRadius * 1.1f * pulse;
                _ring.localScale = new Vector3(diameter, 0.04f, diameter);
            }

            if (t >= 1f)
            {
                Detonate();
            }
        }

        private void Detonate()
        {
            _detonated = true;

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
                        if (p == null || !p.gameObject.activeInHierarchy) continue;
                        Rigidbody rb = p.GetComponent<Rigidbody>();
                        if (rb == null || rb.isKinematic) continue;

                        Vector3 delta = p.position - transform.position;
                        delta.y = 0f;
                        float dist = delta.magnitude;
                        if (dist <= _blastRadius)
                        {
                            Vector3 dir = dist > 0.05f ? (delta / dist) : Vector3.forward;
                            float strength = Mathf.Lerp(_blastForce, _blastForce * 0.45f, dist / _blastRadius);
                            rb.AddForce(dir * strength + Vector3.up * 6.5f, ForceMode.VelocityChange);
                        }
                    }
                }
            }

            DerbyArenaManager.SpawnDerbySparkBurst(transform.position + Vector3.up * 1.0f, CartoonUITheme.HotCrimson, CartoonUITheme.SunGold, 40, 20f);
            DerbyArenaManager.TriggerCameraShake(1.1f, 0.3f);

            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("ExplodingBarrel_SFX", 0.92f);

            Destroy(gameObject);
        }
    }
}
