using System.Collections.Generic;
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
        public static bool IsDerbyActive => Instance != null && Instance.enabled && GameModeConfig.IsDerbyArenaMapOnly;
        public static bool IsToiletArenaActive => IsDerbyActive && Instance._isToiletArena;
        public static bool IsFallingPlatformsActive => IsDerbyActive && Instance._isFallingPlatformsArena;
        public static bool IsBuilderArenaActive => IsDerbyActive && Instance._isBuilderArena;
        public static bool IsBuilderBuildPhaseActive => IsBuilderArenaActive && Instance._creativeController != null && Instance._creativeController.IsBuildPhaseActive;

        public static bool IsPointOnCreativeIceTile(Vector3 worldPos)
        {
            return IsBuilderArenaActive && Instance._creativeController != null && Instance._creativeController.IsPointOnIceTile(worldPos);
        }

        public Vector3 ArenaCenter => _arenaCenter;
        public float ArenaRadius => _arenaRadius;
        public GameObject ArenaRoot => _arenaRoot;
        public bool IsToiletArena => _isToiletArena;
        public bool IsFallingPlatformsArena => _isFallingPlatformsArena;
        public bool IsBuilderArena => _isBuilderArena;
        public CreativeArenaController CreativeController => _creativeController;
        public FallingPlatformPhase CurrentFallingPhase => _fallingCycle.Phase;
        public ushort CurrentFallingSafeMask => _fallingCycle.SafeMask;
        public float CurrentFallingPhaseNormalizedT => _fallingCycle.PhaseNormalizedT;
        public float CurrentFallingPhaseElapsed => _fallingCycle.PhaseElapsed;
        public int CurrentFallingCycleIndex => _fallingCycle.CycleIndex;
        public FallingPlatformsArenaRig FallingPlatformsRig => _fallingPlatformsRig;
        public int ToiletFlushCount { get; private set; }
        public float CurrentFlushLeverAngle { get; private set; }
        public int SpawnedBoxesCount { get; private set; }
        public int ActiveBoxesCount => _activeBoxes.Count;
        public int SpawnedObstaclesCount { get; private set; }
        public DerbyChaosEventType ActiveChaosEvent { get; private set; } = DerbyChaosEventType.None;
        public Vector3 CurrentCameraFocus => _currentCameraFocus;
        public Vector3 CurrentCameraOffset => _currentCameraOffset;
        public bool IsTurboOverdriveActive => ActiveChaosEvent == DerbyChaosEventType.TurboOverdrive;

        private readonly Vector3 _arenaCenter = Vector3.zero;
        private float _arenaRadius = DerbyArenaEngine.DefaultArenaRadius;
        private bool _isToiletArena;
        private bool _isFallingPlatformsArena;
        private bool _isBuilderArena;
        private CreativeArenaController _creativeController;
        private ToiletArenaRig _toiletRig;
        private FallingPlatformsArenaRig _fallingPlatformsRig;
        private readonly FallingPlatformsEngine.CycleController _fallingCycle = new FallingPlatformsEngine.CycleController();
        private AudioSource _fallingAudioSource;
        private int _lastFallingWarningCountdownSec = -1;
        private AudioSource _toiletAudioSource;
        private float _toiletFlushEffectTimer;
        private float _toiletWaterAngle;
        private readonly List<FlushingCarState> _flushingCars = new List<FlushingCarState>(4);

        private sealed class FlushingCarState
        {
            public int SlotIndex;
            public Transform Car;
            public Rigidbody Rb;
            public VehicleTriggerAndCollisionEvents TriggerEvents;
            public float StartAngleRad;
            public float StartRadius;
            public float Elapsed;
            public float SplashCooldown;
        }

        public static bool IsCarBeingFlushed(Transform car)
        {
            if (car == null || Instance == null || !Instance._isToiletArena) return false;
            var list = Instance._flushingCars;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Car == car) return true;
            }
            return false;
        }

        private GameObject _arenaRoot;
        private PlayersManager _playersManager;
        private MapWarningObstacle _warningSystem;
        private System.Random _rng;

        // Cached camera references (zero per-frame reflection or Find calls!)
        private Transform _cameraTarget;
        private Camera _mainCam;
        private CameraFollow _cameraFollow;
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
        private bool _finishMenuLookedUp;
        private float _bannerPopTimer;

        // Prefabs
        private GameObject _boxPrefab;
        private GameObject _explosiveBarrelPrefab;
        private GameObject _mobileBarrelPrefab;
        private GameObject _puddlePrefab;

        // Pooled/tracked arena objects & owned GPU assets (destroyed cleanly in OnDestroy for 0 memory leak!)
        private readonly List<GameObject> _activeBoxes = new List<GameObject>();
        private readonly List<BoxModifierScript> _activeBoxScripts = new List<BoxModifierScript>();
        private readonly List<DerbyTimedObstacle> _activeObstacles = new List<DerbyTimedObstacle>();
        private readonly List<Object> _ownedAssets = new List<Object>();
        private readonly Dictionary<string, Material> _cachedMats = new Dictionary<string, Material>();
        private Material _bombardmentRingMat;
        private readonly List<int> _deadBoxIdsBuffer = new List<int>(16);
        private static Material _sharedSparkParticleMat;

        private float _boxSpawnTimer = 0.45f;
        private float _obstacleSpawnTimer = 2.0f;
        private int _obstacleCycleIndex;
        private bool _carsPositioned;
        private bool _cameraSnappedFirstFrame;
        private float _clientToiletSplashCooldown;

        // F-042: Host-authoritative Derby world object replication registry
        private int _nextNetObjectId;
        private readonly Dictionary<int, GameObject> _netBoxes = new Dictionary<int, GameObject>();
        private readonly Dictionary<int, BoxModifierScript> _netBoxScripts = new Dictionary<int, BoxModifierScript>();
        private readonly Dictionary<int, GameObject> _netObstacles = new Dictionary<int, GameObject>();

        private struct DerbyTimedObstacle
        {
            public GameObject Obj;
            public float ExpireTime;
            public int NetId;
        }

        public static void TriggerCameraShake(float intensity, float duration = 0.28f)
        {
            if (MotorBrawl.Race.RaceCircuitManager.IsRaceActive)
            {
                MotorBrawl.Race.RaceCircuitManager.TriggerCameraShake(intensity, duration);
                return;
            }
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
            if (MotorBrawl.Race.RaceCircuitManager.IsRaceActive)
            {
                MotorBrawl.Race.RaceCircuitManager.NotifyCarRingOut(worldPos);
                return;
            }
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
            _isToiletArena = GameModeConfig.IsToiletArena;
            _isFallingPlatformsArena = GameModeConfig.IsFallingPlatformsArena;
            _isBuilderArena = GameModeConfig.IsBuilderArena;
            _arenaRadius = _isBuilderArena
                ? CreativeArenaEngine.EffectiveArenaRadius
                : (_isToiletArena
                    ? ToiletArenaEngine.ArenaRadius
                    : (_isFallingPlatformsArena ? FallingPlatformsEngine.EffectiveArenaRadius : DerbyArenaEngine.DefaultArenaRadius));
            _fallingCycle.Reset();
            _lastFallingWarningCountdownSec = -1;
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

            if (VisualPolishManager.Instance != null && _arenaRoot != null)
                VisualPolishManager.Instance.StylizeHierarchy(_arenaRoot.transform);
            ProceduralTileBeautifier.EnsureAmbientSunMotes();

            // Spawn abundant starter pickup boxes on Host/Offline (Online Clients mirror Host's exact boxes — F-042!)
            bool isOnlineClient = MotorBrawl.Online.OnlineMultiplayerManager.Instance != null
                && MotorBrawl.Online.OnlineMultiplayerManager.Instance.IsClientOnly;
            if (!isOnlineClient && !_isBuilderArena)
            {
                for (int b = 0; b < DerbyArenaEngine.StarterBoxCount; b++)
                    SpawnModifierBox();
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            for (int i = 0; i < _flushingCars.Count; i++)
            {
                FlushingCarState st = _flushingCars[i];
                if (st != null && st.Rb != null)
                {
                    st.Rb.isKinematic = false;
                    st.Rb.useGravity = true;
                }
            }
            _flushingCars.Clear();
            if (_eventBannerCanvas != null) Destroy(_eventBannerCanvas);
            if (_arenaRoot != null) Destroy(_arenaRoot);
            for (int i = 0; i < _ownedAssets.Count; i++)
            {
                if (_ownedAssets[i] != null)
                    Destroy(_ownedAssets[i]);
            }
            _ownedAssets.Clear();
            _cachedMats.Clear();
            _bombardmentRingMat = null;
            _activeBoxes.Clear();
            _activeBoxScripts.Clear();
            _netBoxes.Clear();
            _netBoxScripts.Clear();
            _netObstacles.Clear();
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
            _arenaRoot = new GameObject(
                _isBuilderArena
                    ? "CreativeSandboxArenaWorld"
                    : (GameModeConfig.IsFryingPanArena
                        ? "FryingPanArenaWorld"
                        : (GameModeConfig.IsPoolTableArena
                            ? "PoolTableArenaWorld"
                            : (GameModeConfig.IsSoccerArena
                                ? "SoccerArenaWorld"
                                : (GameModeConfig.IsNukeDeskArena
                                    ? "NukeDeskArenaWorld"
                                    : (_isToiletArena
                                        ? "ToiletDerbyArenaWorld"
                                        : (_isFallingPlatformsArena
                                            ? "FallingPlatformsArenaWorld"
                                            : (GameModeConfig.IsVolcanoArena
                                                ? "VolcanoArenaWorld"
                                                : (GameModeConfig.IsIceArena
                                                    ? "IceGlacierArenaWorld"
                                                    : (GameModeConfig.IsRooftopArena
                                                        ? "NeonRooftopArenaWorld"
                                                        : (GameModeConfig.IsPirateArena ? "PirateGalleonArenaWorld" : "DerbyArenaWorld")))))))))));
            _arenaRoot.transform.position = _arenaCenter;

            if (GameModeConfig.IsSoccerArena || GameModeConfig.IsNukeDeskArena)
            {
                _boostPads.Clear();
                SoccerAndNukeArenasBuilder.BuildArena(
                    GameModeConfig.CurrentMapType,
                    _arenaRoot,
                    _ownedAssets,
                    GetCachedSolidMat,
                    CreateTransparentUnlitMaterial,
                    CreateRoadStyleTexturedMaterial);
                BuildCenterOverdriveRing();
                return;
            }

            if (GameModeConfig.IsFryingPanArena || GameModeConfig.IsPoolTableArena)
            {
                _boostPads.Clear();
                AbsurdArenasBuilder.BuildAbsurdArena(
                    GameModeConfig.CurrentMapType,
                    _arenaRoot,
                    _arenaCenter,
                    _arenaRadius,
                    _ownedAssets,
                    GetCachedSolidMat,
                    CreateTransparentUnlitMaterial,
                    CreateRoadStyleTexturedMaterial,
                    CreateCylinderMesh,
                    CreateFlatDiscMesh);
                BuildCenterOverdriveRing();
                return;
            }

            if (_isBuilderArena)
            {
                _boostPads.Clear();
                _creativeController = _arenaRoot.AddComponent<CreativeArenaController>();
                _creativeController.Initialize(
                    this,
                    _arenaRoot,
                    _arenaCenter,
                    _playersManager,
                    _ownedAssets,
                    GetCachedSolidMat,
                    CreateTransparentUnlitMaterial,
                    CreateRoadStyleTexturedMaterial,
                    CreateBumperPillar,
                    CreateJumpPad,
                    _explosiveBarrelPrefab,
                    _puddlePrefab);
                return;
            }

            if (GameModeConfig.IsVolcanoArena
                || GameModeConfig.IsIceArena
                || GameModeConfig.IsRooftopArena
                || GameModeConfig.IsPirateArena)
            {
                _boostPads.Clear();
                NewArenasBuilder.BuildThemedArena(
                    GameModeConfig.CurrentMapType,
                    _arenaRoot,
                    _arenaCenter,
                    _arenaRadius,
                    _ownedAssets,
                    _cachedMats,
                    GetCachedSolidMat,
                    CreateTransparentUnlitMaterial,
                    CreateRoadStyleTexturedMaterial,
                    CreateCylinderMesh,
                    CreateFlatDiscMesh,
                    CreateBumperPillar,
                    CreateThemedBoostPad);

                BuildSweeperHazardRig();
                BuildCenterOverdriveRing();
                return;
            }

            if (_isFallingPlatformsArena)
            {
                _fallingPlatformsRig = FallingPlatformsArenaBuilder.BuildFallingPlatformsArena(
                    _arenaRoot,
                    _arenaCenter,
                    _ownedAssets,
                    _cachedMats,
                    GetCachedSolidMat,
                    CreateTransparentUnlitMaterial,
                    CreateRoadStyleTexturedMaterial);

                _fallingAudioSource = gameObject.GetComponent<AudioSource>();
                if (_fallingAudioSource == null)
                    _fallingAudioSource = gameObject.AddComponent<AudioSource>();
                _fallingAudioSource.playOnAwake = false;
                _fallingAudioSource.loop = false;
                AudioManager.ConfigureExternalSfxSource(_fallingAudioSource, 0.24f);

                _boostPads.Clear();
                return;
            }

            if (_isToiletArena)
            {
                _toiletRig = ToiletArenaBuilder.BuildToiletDerbyArena(
                    _arenaRoot,
                    _arenaCenter,
                    _ownedAssets,
                    _cachedMats,
                    GetCachedSolidMat,
                    CreateTransparentUnlitMaterial,
                    CreateRoadStyleTexturedMaterial);

                _toiletAudioSource = gameObject.GetComponent<AudioSource>();
                if (_toiletAudioSource == null)
                    _toiletAudioSource = gameObject.AddComponent<AudioSource>();
                _toiletAudioSource.playOnAwake = false;
                _toiletAudioSource.loop = false;
                AudioManager.ConfigureExternalSfxSource(_toiletAudioSource, 0.24f);

                _boostPads.Clear();

                // Two fun bumpers on the southern side only, keeping the giant Toilet Bowl approaches wide open!
                Vector3[] southBumpers =
                {
                    new Vector3(-23.5f, 0f, -19.0f),
                    new Vector3( 23.5f, 0f, -19.0f)
                };
                for (int i = 0; i < southBumpers.Length; i++)
                {
                    GameObject bumper = CreateBumperPillar(southBumpers[i], $"DerbyCornerBumper_{i}", scaleMultiplier: 1.08f);
                    bumper.GetComponent<DerbyBumperBehaviour>().BounceForce = 14.5f;
                }

                BuildCenterOverdriveRing();
                if (_centerOverdriveRing != null)
                    _centerOverdriveRing.transform.localPosition = new Vector3(0f, 0.08f, -8.5f);
                return;
            }

            // 1. Main circular solid platform (48-segment cylinder, top face at y=0, tagged "Road" for wheel physics).
            //    F-120: Keep the full closed cylinder mesh on MeshCollider for rock-solid wheel physics, while rendering
            //    a top-cap-free rim cylinder on MeshFilter so zero coplanar triangles sit under DerbyArenaSurfaceOverlay
            //    (permanently eliminating PS1 clip-snap Z-fighting black wedges across the circular arena floor!).
            GameObject deck = new GameObject("DerbyArenaDeck");
            deck.transform.SetParent(_arenaRoot.transform, false);
            deck.tag = "Road";

            Mesh deckColliderMesh = CreateCylinderMesh(_arenaRadius, 2.8f, 48, includeTopCap: true);
            Mesh deckVisualMesh = CreateCylinderMesh(_arenaRadius, 2.8f, 48, includeTopCap: false);
            _ownedAssets.Add(deckColliderMesh);
            _ownedAssets.Add(deckVisualMesh);

            deck.AddComponent<MeshFilter>().sharedMesh = deckVisualMesh;
            deck.AddComponent<MeshRenderer>().sharedMaterial = CreateDerbySurfaceMaterial();

            MeshCollider deckCol = deck.AddComponent<MeshCollider>();
            deckCol.sharedMesh = deckColliderMesh;
            deckCol.convex = true;

            // 2. Road-Mode Mediterranean Grand Prix Piazza surface overlay (stylized cel tarmac, cream limestone center, red/cream curbs)
            GameObject overlay = new GameObject("DerbyArenaSurfaceOverlay");
            overlay.transform.SetParent(_arenaRoot.transform, false);
            overlay.transform.localPosition = new Vector3(0f, 0.035f, 0f);

            Mesh discMesh = CreateFlatDiscMesh(_arenaRadius + 0.06f, 64);
            _ownedAssets.Add(discMesh);
            overlay.AddComponent<MeshFilter>().sharedMesh = discMesh;

            Texture2D arenaTex = BuildDerbyArenaTexture(1024);
            _ownedAssets.Add(arenaTex);
            overlay.AddComponent<MeshRenderer>().sharedMaterial = CreateRoadStyleTexturedMaterial(arenaTex);

            // 3. Raised alternating Cherry-Red & Cream-White 3D Racing Rumble Curbs around the cliff edge + warm rim trim
            BuildCircularRacingCurbs();
            BuildRimEnergyRing();

            // 4. Mediterranean Cream-Limestone Retaining Viaduct & Arched Stone Buttresses + Sunlit Meadow Valley below (ZERO collider!)
            BuildMediterraneanViaductAndValley();

            // 5. Scenic Mediterranean Coastal Village Rim: real LowPolyMegapolis houses, cartoon trees, retro lamps, planters & bunting!
            BuildMediterraneanVillageRim();

            // 6. F-025: Floor turbo boost pads removed cleanly so Derby driving stays pure & controllable!
            _boostPads.Clear();

            // 7. Four permanent Cardinal-Rim Motorsport Stacked Tire Barriers (leaving all 4 diagonal corner spawns wide open!)
            BuildPermanentCornerBumpers();

            // 8. Retractable Center Racing Crossing-Gate Sweeper Barrier (skipped in SCRAP where the central Reactor sits!)
            if (!GameModeConfig.IsScrapMode)
                BuildSweeperHazardRig();

            // 9. Center Turbo Overdrive Ring (skipped in SCRAP where the central Reactor sits!)
            if (!GameModeConfig.IsScrapMode)
                BuildCenterOverdriveRing();
        }

        private void BuildCircularRacingCurbs()
        {
            Material curbRedMat = GetCachedSolidMat("CurbRed", new Color(0.95f, 0.24f, 0.24f, 1f), 0.25f);
            Material curbWhiteMat = GetCachedSolidMat("CurbWhite", new Color(0.99f, 0.97f, 0.91f, 1f), 0.25f);

            GameObject curbRoot = new GameObject("DerbyRacingCurbs");
            curbRoot.transform.SetParent(_arenaRoot.transform, false);

            const int segCount = 48;
            float curbR = _arenaRadius - 0.55f;
            float arcLen = (2f * Mathf.PI * curbR) / segCount;

            for (int i = 0; i < segCount; i++)
            {
                float rad = (i + 0.5f) * (2f * Mathf.PI / segCount);
                // F-120: Bottom of 0.11m tall curb sits at y=0.042m (strictly above DerbyArenaSurfaceOverlay at 0.035m)
                Vector3 pos = new Vector3(Mathf.Cos(rad) * curbR, 0.097f, Mathf.Sin(rad) * curbR);
                Vector3 tangent = new Vector3(-Mathf.Sin(rad), 0f, Mathf.Cos(rad));

                GameObject seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                seg.name = $"DerbyCurb_{i}";
                Destroy(seg.GetComponent<Collider>());
                seg.transform.SetParent(curbRoot.transform, false);
                seg.transform.localPosition = pos;
                seg.transform.localRotation = Quaternion.LookRotation(tangent, Vector3.up);
                seg.transform.localScale = new Vector3(0.95f, 0.11f, arcLen + 0.06f);
                MeshRenderer mr = seg.GetComponent<MeshRenderer>();
                mr.sharedMaterial = (i % 2 == 0) ? curbRedMat : curbWhiteMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private void BuildMediterraneanViaductAndValley()
        {
            Material limestoneMat = GetCachedSolidMat("ViaductLimestone", new Color(0.91f, 0.86f, 0.75f, 1f), 0.18f);
            Material terracottaMat = GetCachedSolidMat("ViaductTerracotta", new Color(0.84f, 0.41f, 0.27f, 1f), 0.22f);
            Material stoneDarkMat = GetCachedSolidMat("ViaductStoneBase", new Color(0.68f, 0.63f, 0.54f, 1f), 0.15f);
            // F-108: Rich twilight coastal bay harmonized with RetroCursedSky sunset skybox
            Material coastalSeaMat = GetCachedSolidMat("CoastalTurquoise", new Color(0.15f, 0.42f, 0.62f, 1f), 0.58f, unlit: false);

            // Warm Mediterranean limestone retaining drum directly beneath the circular asphalt deck
            GameObject hull = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            hull.name = "DerbyArenaUnderHull";
            Destroy(hull.GetComponent<Collider>());
            hull.transform.SetParent(_arenaRoot.transform, false);
            hull.transform.localPosition = new Vector3(0f, -3.1f, 0f);
            hull.transform.localScale = new Vector3(_arenaRadius * 1.96f, 2.8f, _arenaRadius * 1.96f);
            hull.GetComponent<MeshRenderer>().sharedMaterial = limestoneMat;

            // Terracotta cornice molding band hugging the top of the stone cliff wall
            GameObject cornice = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cornice.name = "DerbyStoneCornice";
            Destroy(cornice.GetComponent<Collider>());
            cornice.transform.SetParent(_arenaRoot.transform, false);
            cornice.transform.localPosition = new Vector3(0f, -0.55f, 0f);
            cornice.transform.localScale = new Vector3(_arenaRadius * 2.02f, 0.32f, _arenaRadius * 2.02f);
            cornice.GetComponent<MeshRenderer>().sharedMaterial = terracottaMat;

            // Lower stone foundation plinth tapering gracefully down into the sunlit meadow valley
            GameObject lowerCore = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            lowerCore.name = "DerbyArenaThrusterCore";
            Destroy(lowerCore.GetComponent<Collider>());
            lowerCore.transform.SetParent(_arenaRoot.transform, false);
            lowerCore.transform.localPosition = new Vector3(0f, -8.2f, 0f);
            lowerCore.transform.localScale = new Vector3(_arenaRadius * 1.84f, 4.8f, _arenaRadius * 1.84f);
            lowerCore.GetComponent<MeshRenderer>().sharedMaterial = stoneDarkMat;

            // 20 Mediterranean stone buttress pilasters around the circular viaduct wall
            const int buttressCount = 20;
            for (int i = 0; i < buttressCount; i++)
            {
                float rad = (i * 2f * Mathf.PI) / buttressCount;
                Vector3 dir = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad));
                GameObject pilaster = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pilaster.name = $"ViaductButtress_{i}";
                Destroy(pilaster.GetComponent<Collider>());
                pilaster.transform.SetParent(_arenaRoot.transform, false);
                pilaster.transform.localPosition = dir * (_arenaRadius - 0.1f) + Vector3.up * -4.2f;
                pilaster.transform.localRotation = Quaternion.LookRotation(dir, Vector3.up);
                pilaster.transform.localScale = new Vector3(1.55f, 7.2f, 1.45f);
                pilaster.GetComponent<MeshRenderer>().sharedMaterial = limestoneMat;
            }

            // Sparkling turquoise coastal moat / bay far below the cliff (keeps DerbyThrusterHalo name for test compatibility!)
            GameObject waterRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            waterRing.name = "DerbyThrusterHalo";
            Destroy(waterRing.GetComponent<Collider>());
            waterRing.transform.SetParent(_arenaRoot.transform, false);
            waterRing.transform.localPosition = new Vector3(0f, -13.2f, 0f);
            waterRing.transform.localScale = new Vector3(_arenaRadius * 3.1f, 0.35f, _arenaRadius * 3.1f);
            _thrusterHaloMat = coastalSeaMat;
            waterRing.GetComponent<MeshRenderer>().sharedMaterial = _thrusterHaloMat;

            // Sweeping Road-Mode Hand-Painted Meadow Turf Valley (MotorBrawl/URP/StylizedGrass) far below (ZERO collider!)
            GameObject meadow = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            meadow.name = "DerbyStylizedMeadowValley";
            Destroy(meadow.GetComponent<Collider>());
            meadow.transform.SetParent(_arenaRoot.transform, false);
            meadow.transform.localPosition = new Vector3(0f, -13.8f, 0f);
            meadow.transform.localScale = new Vector3(_arenaRadius * 7.5f, 0.3f, _arenaRadius * 7.5f);
            meadow.GetComponent<MeshRenderer>().sharedMaterial = CreateStylizedGrassMaterial();
        }

        private void BuildRimEnergyRing()
        {
            GameObject rimObj = new GameObject("DerbyRimEnergyRing");
            rimObj.transform.SetParent(_arenaRoot.transform, false);
            rimObj.transform.localPosition = new Vector3(0f, 0.12f, 0f);

            LineRenderer lr = rimObj.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.startWidth = 0.24f;
            lr.endWidth = 0.24f;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;

            const int segs = 64;
            lr.positionCount = segs;
            float r = _arenaRadius - 0.08f;
            for (int i = 0; i < segs; i++)
            {
                float rad = (i / (float)segs) * Mathf.PI * 2f;
                lr.SetPosition(i, new Vector3(Mathf.Cos(rad) * r, 0f, Mathf.Sin(rad) * r));
            }

            _rimEnergyMat = CreateTransparentUnlitMaterial(new Color(0.98f, 0.86f, 0.54f, 0.72f));
            lr.sharedMaterial = _rimEnergyMat;
        }

        private void BuildMediterraneanVillageRim()
        {
            Material grassMat = CreateStylizedGrassMaterial();
            Material limestoneMat = GetCachedSolidMat("TerraceStone", new Color(0.92f, 0.87f, 0.76f, 1f), 0.18f);
            Material poleMat = GetCachedSolidMat("LampPole", new Color(0.18f, 0.22f, 0.32f, 1f), 0.30f);
            Material lampGlowMat = GetCachedSolidMat("LampGlow", new Color(1.0f, 0.90f, 0.52f, 1f), 0.9f, unlit: true);
            Material trunkMat = GetCachedSolidMat("TreeTrunk", new Color(0.54f, 0.34f, 0.20f, 1f), 0.25f);
            Material planterMat = GetCachedSolidMat("TerracottaPlanter", new Color(0.86f, 0.48f, 0.30f, 1f), 0.25f);
            Material whiteMat = GetCachedSolidMat("UmbrellaWhite", new Color(0.99f, 0.97f, 0.92f, 1f), 0.2f);

            Color[] treeColors =
            {
                new Color(0.28f, 0.78f, 0.32f, 1f),
                new Color(0.52f, 0.84f, 0.22f, 1f),
                new Color(0.20f, 0.70f, 0.38f, 1f),
                new Color(0.96f, 0.58f, 0.22f, 1f),
            };
            Color[] flowerColors =
            {
                new Color(1.00f, 0.42f, 0.54f, 1f),
                new Color(1.00f, 0.84f, 0.22f, 1f),
                new Color(0.99f, 0.97f, 0.93f, 1f),
                new Color(0.70f, 0.46f, 0.96f, 1f),
            };
            Color[] bannerColors =
            {
                new Color(0.96f, 0.26f, 0.26f, 1f),
                new Color(1.00f, 0.80f, 0.16f, 1f),
                new Color(0.16f, 0.78f, 0.96f, 1f),
                new Color(0.28f, 0.85f, 0.42f, 1f),
                new Color(0.98f, 0.42f, 0.74f, 1f),
            };

            // Load real LowPolyMegapolis Mediterranean house templates from Road Mode's Obstacle_Straight_1 prefab!
            List<Transform> houseTemplates = ExtractRoadHouseTemplates();

            _spotlightGoldMat = CreateTransparentUnlitMaterial(new Color(1.0f, 0.92f, 0.56f, 0.06f));
            _spotlightCyanMat = CreateTransparentUnlitMaterial(new Color(1.0f, 0.84f, 0.44f, 0.05f));
            _spotlightPivots.Clear();

            // 1. Six Scenic Sunlit Meadow & Limestone Overlook Islands around the outer perimeter (r = 49m, ZERO collision!)
            //    South side (angle ~270 deg) stays low meadow/flowers so the camera view is NEVER obstructed!
            float[] islandAnglesDeg = { 18f, 65f, 115f, 162f, 212f, 328f };
            float islandR = _arenaRadius + 15.5f;

            for (int idx = 0; idx < islandAnglesDeg.Length; idx++)
            {
                float rad = islandAnglesDeg[idx] * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad));
                Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
                Vector3 islandCenter = dir * islandR + Vector3.up * -2.2f;
                Quaternion lookIn = Quaternion.LookRotation(-dir, Vector3.up);

                // Stone cliff base + lush StylizedGrass hillside cap
                GameObject rockBase = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                rockBase.name = $"CoastalTerraceBase_{idx}";
                Destroy(rockBase.GetComponent<Collider>());
                rockBase.transform.SetParent(_arenaRoot.transform, false);
                rockBase.transform.localPosition = islandCenter + Vector3.up * -5.2f;
                rockBase.transform.localScale = new Vector3(17.5f, 5.2f, 14.5f);
                rockBase.GetComponent<MeshRenderer>().sharedMaterial = limestoneMat;

                GameObject turfCap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                turfCap.name = $"CoastalTerraceMeadow_{idx}";
                Destroy(turfCap.GetComponent<Collider>());
                turfCap.transform.SetParent(_arenaRoot.transform, false);
                turfCap.transform.localPosition = islandCenter + Vector3.up * 0.1f;
                turfCap.transform.localScale = new Vector3(18.5f, 0.75f, 15.5f);
                turfCap.GetComponent<MeshRenderer>().sharedMaterial = grassMat;

                // Place 1-2 REAL Road Mode LowPolyMegapolis Mediterranean houses on the northern/east/west overlooks!
                bool isNorthernSide = islandAnglesDeg[idx] > 10f && islandAnglesDeg[idx] < 175f;
                if (houseTemplates.Count > 0 && isNorthernSide)
                {
                    int housesHere = (idx == 1 || idx == 2) ? 2 : 1;
                    for (int h = 0; h < housesHere; h++)
                    {
                        Transform tpl = houseTemplates[(idx * 3 + h) % houseTemplates.Count];
                        GameObject houseClone = Instantiate(tpl.gameObject, _arenaRoot.transform, false);
                        houseClone.name = $"DerbyVillageHouse_{idx}_{h}";
                        StripCollidersAndScripts(houseClone);

                        float lateral = housesHere == 2 ? (h == 0 ? -4.8f : 4.8f) : 0f;
                        houseClone.transform.localPosition = islandCenter + Vector3.up * 0.75f + right * lateral + dir * 1.4f;
                        houseClone.transform.localRotation = lookIn * Quaternion.Euler(0f, (h == 0 ? -12f : 14f), 0f);
                        houseClone.transform.localScale = tpl.lossyScale * 0.92f;
                    }
                }
                else
                {
                    // Sunny café patio terrace with colorful Mediterranean umbrellas on lower SE/SW overlooks
                    for (int u = -1; u <= 1; u += 2)
                    {
                        Vector3 umbPos = islandCenter + Vector3.up * 0.8f + right * (u * 3.2f);
                        Material umbMat = GetCachedSolidMat($"CafeUmb_{(idx + u + 4) % bannerColors.Length}", bannerColors[(idx + u + 4) % bannerColors.Length], 0.35f);
                        CreateDecoPrimitive(PrimitiveType.Cylinder, "CafePole", umbPos + Vector3.up * 1.2f, Quaternion.identity, new Vector3(0.18f, 1.2f, 0.18f), whiteMat);
                        CreateDecoPrimitive(PrimitiveType.Cylinder, "CafeCanopy", umbPos + Vector3.up * 2.4f, Quaternion.Euler(6f, idx * 45f, 0f), new Vector3(3.6f, 0.18f, 3.6f), umbMat);
                    }
                }

                // Flanking Road-Mode fluffy multi-puff cartoon trees on each scenic terrace
                for (int tSide = -1; tSide <= 1; tSide += 2)
                {
                    Vector3 treeBase = islandCenter + Vector3.up * 0.7f + right * (tSide * 6.8f) - dir * 1.6f;
                    int cIdx = (idx + (tSide > 0 ? 1 : 2)) % treeColors.Length;
                    BuildDerbyCartoonTree(treeBase, trunkMat, treeColors[cIdx], 1.15f + (idx % 2) * 0.25f);
                }

                // Terracotta flower planter facing the Derby arena
                Vector3 planterPos = islandCenter + Vector3.up * 0.85f - dir * 5.2f;
                CreateDecoPrimitive(PrimitiveType.Cube, $"TerracePlanter_{idx}", planterPos + Vector3.up * 0.35f, lookIn, new Vector3(3.2f, 0.65f, 1.1f), planterMat);
                Material flMat = GetCachedSolidMat($"TerraceFlower_{idx % flowerColors.Length}", flowerColors[idx % flowerColors.Length], 0.3f);
                Material lfMat = GetCachedSolidMat($"TerraceBush_{idx % treeColors.Length}", treeColors[idx % treeColors.Length], 0.3f);
                CreateDecoPrimitive(PrimitiveType.Sphere, "PlanterBush", planterPos + Vector3.up * 0.95f, Quaternion.identity, new Vector3(2.8f, 0.85f, 1.15f), lfMat);
                CreateDecoPrimitive(PrimitiveType.Sphere, "PlanterBloomA", planterPos + Vector3.up * 1.32f + right * 0.65f, Quaternion.identity, new Vector3(0.55f, 0.45f, 0.55f), flMat);
                CreateDecoPrimitive(PrimitiveType.Sphere, "PlanterBloomB", planterPos + Vector3.up * 1.30f - right * 0.65f, Quaternion.identity, new Vector3(0.50f, 0.42f, 0.50f), flMat);
            }

            // 2. Eight Retro Road-Mode Glowing Streetlamps + Festive Carnival Pennant Bunting around the outer scenic ring!
            const int lampCount = 8;
            float lampRingR = _arenaRadius + 5.8f;
            Vector3[] lampTops = new Vector3[lampCount];

            for (int i = 0; i < lampCount; i++)
            {
                float rad = (i * 360f / lampCount) * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad));
                Vector3 pos = dir * lampRingR + Vector3.up * -1.4f;
                Quaternion lookIn = Quaternion.LookRotation(-dir, Vector3.up);

                // Stone base plinth + classic slim arcade streetlamp pole + curved arm + warm golden globe
                CreateDecoPrimitive(PrimitiveType.Cylinder, $"DerbyLampPlinth_{i}", pos + Vector3.up * 0.6f, Quaternion.identity, new Vector3(1.1f, 1.8f, 1.1f), limestoneMat);
                CreateDecoPrimitive(PrimitiveType.Cylinder, $"DerbyStadiumPylon_{i}", pos + Vector3.up * 4.4f, Quaternion.identity, new Vector3(0.28f, 3.8f, 0.28f), poleMat);
                CreateDecoPrimitive(PrimitiveType.Cube, $"LampArm_{i}", pos + Vector3.up * 8.1f - dir * 0.95f, lookIn, new Vector3(0.22f, 0.22f, 2.0f), poleMat);
                CreateDecoPrimitive(PrimitiveType.Sphere, $"PylonBeacon_{i}", pos + Vector3.up * 7.75f - dir * 1.85f, Quaternion.identity, new Vector3(0.95f, 0.95f, 0.95f), lampGlowMat, castShadows: false);
                lampTops[i] = pos + Vector3.up * 7.6f;

                // Subtle warm afternoon sun-glow cone (keeps DerbySpotlightCone_0 name for test compatibility, ultra-subtle warm glow!)
                GameObject beamPivot = new GameObject($"DerbySpotlightPivot_{i}");
                beamPivot.transform.SetParent(_arenaRoot.transform, false);
                beamPivot.transform.localPosition = pos + Vector3.up * 7.7f - dir * 1.8f;
                beamPivot.transform.localRotation = lookIn * Quaternion.Euler(52f, 0f, 0f);
                _spotlightPivots.Add(beamPivot.transform);

                GameObject beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                beam.name = $"DerbySpotlightCone_{i}";
                Destroy(beam.GetComponent<Collider>());
                beam.transform.SetParent(beamPivot.transform, false);
                beam.transform.localPosition = new Vector3(0f, 0f, 8.5f);
                beam.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                beam.transform.localScale = new Vector3(2.4f, 8.5f, 2.4f);
                Renderer beamR = beam.GetComponent<Renderer>();
                beamR.sharedMaterial = (i % 2 == 0) ? _spotlightGoldMat : _spotlightCyanMat;
                beamR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // Festive Road-Mode pennant flags strung gracefully between northern/side lamp posts!
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = lampTops[i];
                Vector3 b = lampTops[(i + 1) % lampCount];
                Vector3 span = b - a;
                Quaternion lineRot = Quaternion.LookRotation(span.normalized, Vector3.up);
                const int flagCount = 7;
                for (int f = 1; f <= flagCount; f++)
                {
                    float t = f / (float)(flagCount + 1);
                    float sag = Mathf.Sin(t * Mathf.PI) * 1.15f;
                    Vector3 fPos = Vector3.Lerp(a, b, t) - Vector3.up * sag;
                    Material flagMat = GetCachedSolidMat($"Pennant_{(i * 3 + f) % bannerColors.Length}", bannerColors[(i * 3 + f) % bannerColors.Length], 0.3f);
                    CreateDecoPrimitive(PrimitiveType.Cube, $"DerbyPennant_{i}_{f}", fPos - Vector3.up * 0.45f,
                        lineRot * Quaternion.Euler(0f, 0f, (f % 2 == 0 ? 10f : -10f)),
                        new Vector3(0.12f, 0.95f, 0.85f), flagMat, castShadows: false);
                }
            }
        }

        internal static List<Transform> ExtractRoadHouseTemplates()
        {
            var list = new List<Transform>();
            GameObject straightPrefab = Resources.Load<GameObject>("Prefabs/ProceduralMap/Obstacle_Straight_1");
            if (straightPrefab == null) return list;

            var seenNames = new HashSet<string>();
            foreach (MeshRenderer mr in straightPrefab.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (mr == null) continue;
                string n = mr.gameObject.name;
                if (!IsBuildingRootName(n)) continue;

                // F-039: Never pick child sub-parts (e.g. SmallHouse_02_Door01) inside a building prefab!
                bool hasBuildingAncestor = false;
                Transform p = mr.transform.parent;
                while (p != null && p != straightPrefab.transform)
                {
                    if (IsBuildingRootName(p.name))
                    {
                        hasBuildingAncestor = true;
                        break;
                    }
                    p = p.parent;
                }
                if (hasBuildingAncestor) continue;

                // F-039: Require a real 3D building volume so flat standalone doors/signs can never spawn alone.
                MeshFilter mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                Vector3 meshSize = Vector3.Scale(mf.sharedMesh.bounds.size, mr.transform.lossyScale);
                float minHoriz = Mathf.Min(Mathf.Abs(meshSize.x), Mathf.Abs(meshSize.z));
                float maxHoriz = Mathf.Max(Mathf.Abs(meshSize.x), Mathf.Abs(meshSize.z));
                if (minHoriz < 2.0f || maxHoriz < 2.5f || Mathf.Abs(meshSize.y) < 1.8f) continue;

                string baseName = n.Split('(')[0].Trim();
                if (seenNames.Add(baseName))
                    list.Add(mr.transform);
            }
            return list;
        }

        private static bool IsBuildingRootName(string objectName)
        {
            if (string.IsNullOrEmpty(objectName)) return false;
            bool matchesBuilding =
                objectName.IndexOf("House", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                objectName.IndexOf("Market", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                objectName.IndexOf("Shop", System.StringComparison.OrdinalIgnoreCase) >= 0;
            if (!matchesBuilding) return false;

            // Exclude standalone sub-parts such as SmallHouse_01_Door01, windows, awnings, frames, signs, etc.
            string[] excludedTokens = { "Door", "Window", "Sign", "Awning", "Roof", "Glass", "Frame", "Fence", "Lamp", "Prop" };
            for (int i = 0; i < excludedTokens.Length; i++)
            {
                if (objectName.IndexOf(excludedTokens[i], System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return false;
            }
            return true;
        }

        internal static void StripCollidersAndScripts(GameObject root)
        {
            if (root == null) return;
            foreach (Collider c in root.GetComponentsInChildren<Collider>(true))
                if (c != null) Destroy(c);
            foreach (MonoBehaviour mb in root.GetComponentsInChildren<MonoBehaviour>(true))
                if (mb != null) Destroy(mb);
            foreach (Rigidbody rb in root.GetComponentsInChildren<Rigidbody>(true))
                if (rb != null) Destroy(rb);
        }

        private void BuildDerbyCartoonTree(Vector3 basePos, Material trunkMat, Color crownColor, float scale)
        {
            Material crownMat = GetCachedSolidMat($"DerbyTreeCrown_{crownColor.r:F2}_{crownColor.g:F2}", crownColor, 0.25f);
            Color hiCol = Color.Lerp(crownColor, new Color(0.92f, 0.97f, 0.36f, 1f), 0.35f);
            Material hiMat = GetCachedSolidMat($"DerbyTreeHi_{hiCol.r:F2}_{hiCol.g:F2}", hiCol, 0.25f);

            CreateDecoPrimitive(PrimitiveType.Cylinder, "DerbyTreeTrunk", basePos + Vector3.up * (1.25f * scale), Quaternion.identity,
                new Vector3(0.45f * scale, 1.25f * scale, 0.45f * scale), trunkMat);
            CreateDecoPrimitive(PrimitiveType.Sphere, "DerbyTreeCrownA", basePos + Vector3.up * (2.75f * scale), Quaternion.identity,
                new Vector3(2.65f * scale, 2.15f * scale, 2.65f * scale), crownMat);
            CreateDecoPrimitive(PrimitiveType.Sphere, "DerbyTreeCrownB", basePos + new Vector3(0.75f, 3.25f, -0.5f) * scale, Quaternion.identity,
                new Vector3(1.85f * scale, 1.65f * scale, 1.85f * scale), hiMat);
            CreateDecoPrimitive(PrimitiveType.Sphere, "DerbyTreeCrownC", basePos + new Vector3(-0.75f, 2.95f, 0.55f) * scale, Quaternion.identity,
                new Vector3(1.75f * scale, 1.55f * scale, 1.75f * scale), crownMat);
        }

        private void CreateDecoPrimitive(PrimitiveType type, string objName, Vector3 localPos, Quaternion localRot, Vector3 localScale, Material mat, bool castShadows = true)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = objName;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(_arenaRoot.transform, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = castShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private void BuildPermanentTurboBoostPads()
        {
            _boostPads.Clear();
            _turboPadMat = GetCachedSolidMat("GrandPrixBoostStrip", new Color(0.98f, 0.78f, 0.22f, 1f), 0.35f, unlit: false);
            Material frameMat = GetCachedSolidMat("BoostTarmacBevel", new Color(0.16f, 0.19f, 0.27f, 1f), 0.25f);
            Material chevronMat = GetCachedSolidMat("BoostCreamChevron", new Color(1.0f, 0.96f, 0.84f, 1f), 0.65f, unlit: true);

            float padRadius = 18.5f;
            for (int i = 0; i < 4; i++)
            {
                float angleDeg = 22.5f + i * 90f;
                float rad = angleDeg * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(Mathf.Cos(rad) * padRadius, 0.055f, Mathf.Sin(rad) * padRadius);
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
                frame.transform.localScale = new Vector3(3.3f, 0.08f, 5.1f);
                frame.GetComponent<MeshRenderer>().sharedMaterial = frameMat;

                GameObject glow = GameObject.CreatePrimitive(PrimitiveType.Cube);
                glow.name = "PadGlowStrip";
                Destroy(glow.GetComponent<Collider>());
                glow.transform.SetParent(pad.transform, false);
                glow.transform.localPosition = new Vector3(0f, 0.03f, 0f);
                glow.transform.localScale = new Vector3(2.75f, 0.06f, 4.45f);
                glow.GetComponent<MeshRenderer>().sharedMaterial = _turboPadMat;

                // Crisp painted angled V-chevrons (authentic Road Mode racing strip look!)
                for (int c = -1; c <= 1; c++)
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        bar.name = $"Chevron_{c + 1}_{side}";
                        Destroy(bar.GetComponent<Collider>());
                        bar.transform.SetParent(pad.transform, false);
                        bar.transform.localPosition = new Vector3(side * 0.48f, 0.07f, c * 1.25f);
                        bar.transform.localRotation = Quaternion.Euler(0f, side * 34f, 0f);
                        bar.transform.localScale = new Vector3(1.15f, 0.05f, 0.34f);
                        bar.GetComponent<MeshRenderer>().sharedMaterial = chevronMat;
                    }
                }

                BoxCollider trig = pad.AddComponent<BoxCollider>();
                trig.isTrigger = true;
                trig.center = new Vector3(0f, 0.65f, 0f);
                trig.size = new Vector3(3.3f, 1.4f, 5.0f);

                DerbyBoostPadBehaviour beh = pad.AddComponent<DerbyBoostPadBehaviour>();
                _boostPads.Add(beh);
            }
        }

        private void CreateThemedBoostPad(Vector3 localPos, Vector3 boostDir, string padName)
        {
            Material stripMat = GetCachedSolidMat("ThemedBoostCyan", new Color(0.14f, 0.96f, 1.00f, 1f), 0.95f, true);
            Material frameMat = GetCachedSolidMat("ThemedBoostMagenta", new Color(1.00f, 0.22f, 0.78f, 1f), 0.90f, true);

            GameObject pad = new GameObject(padName);
            pad.transform.SetParent(_arenaRoot.transform, false);
            pad.transform.localPosition = localPos;
            pad.transform.localRotation = Quaternion.LookRotation(boostDir.sqrMagnitude > 0.01f ? boostDir.normalized : Vector3.forward, Vector3.up);

            GameObject basePlate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            basePlate.name = "BoostPlate";
            Destroy(basePlate.GetComponent<Collider>());
            basePlate.transform.SetParent(pad.transform, false);
            basePlate.transform.localScale = new Vector3(3.4f, 0.10f, 5.2f);
            MeshRenderer bpmr = basePlate.GetComponent<MeshRenderer>();
            bpmr.sharedMaterial = frameMat;
            bpmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            for (int c = -1; c <= 1; c++)
            {
                GameObject chev = GameObject.CreatePrimitive(PrimitiveType.Cube);
                chev.name = $"BoostChevron_{c}";
                Destroy(chev.GetComponent<Collider>());
                chev.transform.SetParent(pad.transform, false);
                chev.transform.localPosition = new Vector3(0f, 0.12f, c * 1.4f);
                chev.transform.localScale = new Vector3(2.5f, 0.08f, 0.55f);
                MeshRenderer cmr = chev.GetComponent<MeshRenderer>();
                cmr.sharedMaterial = stripMat;
                cmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            BoxCollider trig = pad.AddComponent<BoxCollider>();
            trig.isTrigger = true;
            trig.center = new Vector3(0f, 0.65f, 0f);
            trig.size = new Vector3(3.4f, 1.4f, 5.2f);

            DerbyBoostPadBehaviour beh = pad.AddComponent<DerbyBoostPadBehaviour>();
            beh.BaseBoostSpeed = 24f;
            _boostPads.Add(beh);
        }

        private void BuildPermanentCornerBumpers()
        {
            // F-025: Placed on cardinal rim edges (0°, 90°, 180°, 270°) so the 4 diagonal corner player spawns
            // (45°, 135°, 225°, 315°) have completely unobstructed runways toward center!
            float bumperRadius = 27.5f;
            for (int i = 0; i < 4; i++)
            {
                float rad = (i * 90f) * Mathf.Deg2Rad;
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

            Material hubMat = GetCachedSolidMat("SweeperIronHub", new Color(0.18f, 0.22f, 0.32f, 1f), 0.35f);
            Material armRed = GetCachedSolidMat("CurbRed", new Color(0.95f, 0.24f, 0.24f, 1f), 0.25f);
            Material armCream = GetCachedSolidMat("CurbWhite", new Color(0.99f, 0.97f, 0.91f, 1f), 0.25f);
            Material beaconGold = GetCachedSolidMat("SweeperBeaconGold", new Color(1.0f, 0.80f, 0.16f, 1f), 0.85f, unlit: true);

            GameObject hub = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            hub.name = "SweeperCenterHub";
            Destroy(hub.GetComponent<Collider>());
            hub.transform.SetParent(_sweeperPivot, false);
            hub.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            hub.transform.localScale = new Vector3(2.8f, 1.2f, 2.8f);
            hub.GetComponent<MeshRenderer>().sharedMaterial = hubMat;

            GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            cap.name = "SweeperHubCap";
            Destroy(cap.GetComponent<Collider>());
            cap.transform.SetParent(_sweeperPivot, false);
            cap.transform.localPosition = new Vector3(0f, 1.65f, 0f);
            cap.transform.localScale = new Vector3(1.8f, 1.0f, 1.8f);
            cap.GetComponent<MeshRenderer>().sharedMaterial = beaconGold;

            // Two opposite Motorsport Red-and-Cream Striped Crossing-Gate Barrier Arms
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject arm = new GameObject(side > 0 ? "DerbySweeperArm_A" : "DerbySweeperArm_B");
                arm.transform.SetParent(_sweeperPivot, false);
                arm.transform.localPosition = new Vector3(side * 8.0f, 0.85f, 0f);

                const int stripeCount = 7;
                float segW = 14.0f / stripeCount;
                for (int s = 0; s < stripeCount; s++)
                {
                    GameObject seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    seg.name = $"SweeperStripe_{s}";
                    Destroy(seg.GetComponent<Collider>());
                    seg.transform.SetParent(arm.transform, false);
                    seg.transform.localPosition = new Vector3(-7.0f + segW * (s + 0.5f), 0f, 0f);
                    seg.transform.localScale = new Vector3(segW - 0.03f, 0.72f, 0.88f);
                    seg.GetComponent<MeshRenderer>().sharedMaterial = (s % 2 == 0) ? armRed : armCream;
                }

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
            // Positioned cleanly below Crown Rush / Hot Potato / Scrap HUD dashboards (or near top in Deathmatch!)
            bool hasTopModeBanner = GameModeConfig.IsHotPotato || GameModeConfig.IsCrownRush || GameModeConfig.IsScrapMode;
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
            _currentCameraOffset = _isFallingPlatformsArena
                ? new Vector3(0f, FallingPlatformsEngine.CameraMinHeight, FallingPlatformsEngine.CameraMinBackOffset)
                : (_isToiletArena
                    ? new Vector3(0f, DerbyArenaEngine.ToiletCameraMinHeight, DerbyArenaEngine.ToiletCameraMinBackOffset)
                    : new Vector3(0f, 29f, -25.5f));
            if (_mainCam != null)
            {
                _cameraFollow = _mainCam.GetComponent<CameraFollow>();
                if (_cameraFollow != null)
                {
                    _cameraFollow.SetPosOffset(_currentCameraOffset);
                    _cameraFollow.SetRotOffset(new Vector3(0f, -1.2f, 0f));
                    _cameraFollow.SetMaxLerpSpeed(6.5f);
                }

                _currentFov = _isFallingPlatformsArena
                    ? FallingPlatformsEngine.CameraMinFov
                    : (_isToiletArena ? DerbyArenaEngine.ToiletCameraMinFov : 58f);
                _mainCam.fieldOfView = _currentFov;
                _mainCam.transform.position = _currentCameraFocus + _currentCameraOffset;
                _mainCam.transform.LookAt(_currentCameraFocus);
            }
        }

        private void PositionCarsInDerbyRing()
        {
            if (_playersManager == null || _playersManager.players == null || _playersManager.players.Length == 0) return;

            var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
            bool useExplicitSlots = (onlineNet != null && onlineNet.IsOnlineSessionActive) || _playersManager.HasExplicitLocalSlotLayout;

            int activeCount = 0;
            if (useExplicitSlots)
            {
                for (int i = 0; i < _playersManager.players.Length; i++)
                    if (_playersManager.IsSlotActiveForCurrentSession(i)) activeCount++;
            }
            else
            {
                activeCount = _playersManager.numOfPlayers;
            }
            int count = Mathf.Clamp(activeCount, 1, _playersManager.players.Length);

            Vector3[] spawns = _isBuilderArena
                ? CreativeArenaEngine.ComputeSpawnPositions(count, _arenaCenter, 1.35f)
                : (GameModeConfig.IsPoolTableArena
                    ? PoolTableArenaBehaviour.ComputePoolSpawnPositions(count, _arenaCenter, 1.35f)
                    : (GameModeConfig.IsSoccerArena
                        ? SoccerArenaBehaviour.ComputeSoccerSpawnPositions(count, _arenaCenter, 1.35f)
                        : (GameModeConfig.IsNukeDeskArena
                            ? NukeDeskArenaBehaviour.ComputeNukeDeskSpawnPositions(count, _arenaCenter, 1.35f)
                            : (_isFallingPlatformsArena
                                ? FallingPlatformsEngine.ComputeSpawnPositions(count, _arenaCenter, 1.35f)
                                : (_isToiletArena
                                    ? ToiletArenaEngine.ComputeToiletCarSpawnPositions(count, _arenaCenter, 1.35f)
                                    : DerbyArenaEngine.ComputeCarSpawnPositions(count, _arenaCenter, DerbyArenaEngine.CarSpawnRingRadius, 1.35f))))));
            Vector3 lookTarget = _isToiletArena
                ? ToiletArenaEngine.GetToiletArenaFocalPoint(_arenaCenter)
                : _arenaCenter;

            int spawnIdx = 0;
            int loopEnd = useExplicitSlots ? _playersManager.players.Length : count;
            for (int i = 0; i < loopEnd; i++)
            {
                if (useExplicitSlots && !_playersManager.IsSlotActiveForCurrentSession(i)) continue;
                Transform car = _playersManager.GetPlayer(i);
                if (car == null || spawnIdx >= spawns.Length) continue;

                Vector3 spawnPos = spawns[spawnIdx++];
                Quaternion spawnRot = DerbyArenaEngine.ComputeInwardFacingRotation(spawnPos, lookTarget);
                if (car.parent != null)
                {
                    car.parent.localScale = Vector3.one;
                    car.parent.position = spawnPos;
                    car.parent.rotation = spawnRot;
                    car.localScale = Vector3.one;
                    car.localPosition = Vector3.zero;
                    car.localRotation = Quaternion.identity;

                    if (car.parent.childCount > 1)
                    {
                        Transform wheelsRoot = car.parent.GetChild(1);
                        wheelsRoot.localPosition = Vector3.zero;
                        wheelsRoot.localRotation = Quaternion.identity;
                        wheelsRoot.localScale = Vector3.one;
                    }
                }
                car.position = spawnPos;
                car.rotation = spawnRot;

                Rigidbody rb = car.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    if (!rb.isKinematic)
                    {
                        rb.constraints = RigidbodyConstraints.None;
                        rb.useGravity = true;
                        rb.velocity = Vector3.zero;
                        rb.angularVelocity = Vector3.zero;
                    }
                    rb.position = spawnPos;
                    rb.rotation = spawnRot;
                }

                PlayerVehicleScript pv = car.GetComponent<PlayerVehicleScript>();
                if (pv != null)
                    pv.SetCountdownGridAnchor(spawnPos, spawnRot);
            }
            Physics.SyncTransforms();
            _carsPositioned = true;
        }

        public void RepositionCarsAfterCreativeBuild()
        {
            _carsPositioned = false;
            PositionCarsInDerbyRing();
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
            bool matchStarted = HasDerbyMatchStarted();
            if (_isToiletArena)
                UpdateToiletArena(dt, isOnlineClient);
            if (_isFallingPlatformsArena)
                UpdateFallingPlatformsArena(dt, isOnlineClient, matchStarted);
            CleanupLists();

            if (!isOnlineClient)
            {
                bool inCreativeBuild = _isBuilderArena && _creativeController != null && _creativeController.IsBuildPhaseActive;
                bool skipChaosAndObstacles = _isFallingPlatformsArena || _isBuilderArena || GameModeConfig.IsScrapMode;
                if (!skipChaosAndObstacles && matchStarted)
                    UpdateChaosEvents(dt);

                if (!inCreativeBuild && (!_isBuilderArena || matchStarted))
                {
                    _boxSpawnTimer -= dt;
                    if (_boxSpawnTimer <= 0f)
                    {
                        bool isFrenzy = ActiveChaosEvent == DerbyChaosEventType.BoxFrenzy;
                        bool isScrapBossWave = GameModeConfig.IsScrapMode && MotorBrawl.Scrap.ScrapGameManager.IsBossOrTitanActiveStatic;
                        bool isScrapWave = GameModeConfig.IsScrapMode;
                        // F-226: Brisker & richer item boxes in SCRAP (especially during Titan/Boss waves) so players always have items!
                        _boxSpawnTimer = isFrenzy
                            ? DerbyArenaEngine.BoxFrenzySpawnInterval
                            : (isScrapBossWave ? 0.45f : (isScrapWave ? 0.65f : (_isBuilderArena ? 2.4f : DerbyArenaEngine.BoxSpawnInterval)));
                        int maxBoxes = isFrenzy
                            ? DerbyArenaEngine.MaxActiveBoxes + DerbyArenaEngine.BoxFrenzyBonusCap
                            : (isScrapBossWave ? 22 : (isScrapWave ? 18 : (_isBuilderArena ? 6 : (_isFallingPlatformsArena ? 12 : DerbyArenaEngine.MaxActiveBoxes))));
                        int spawnBatch = (isFrenzy || isScrapBossWave || _activeBoxes.Count < DerbyArenaEngine.BoxLowStockThreshold) ? 2 : 1;
                        for (int s = 0; s < spawnBatch && _activeBoxes.Count < maxBoxes; s++)
                            SpawnModifierBox();
                    }
                }

                if (!skipChaosAndObstacles && matchStarted)
                {
                    _obstacleSpawnTimer -= dt;
                    if (_obstacleSpawnTimer <= 0f)
                    {
                        _obstacleSpawnTimer = DerbyArenaEngine.ObstacleSpawnInterval;
                        if (_activeObstacles.Count < DerbyArenaEngine.MaxActiveObstacles)
                            SpawnDerbyObstacle();
                    }
                }
            }
        }

        /// <summary>
        /// F-232: True only once intro/tutorial/pause/victory modals are closed AND the 3-2-1-GO countdown
        /// has finished on at least one active car (raceStarted && timerStartRace <= 0).
        /// Prevents Falling Platforms, Chaos Events, and arena obstacles from acting before the race begins!
        /// </summary>
        public bool HasDerbyMatchStarted()
        {
            if (_isBuilderArena && _creativeController != null && _creativeController.IsBuildPhaseActive)
                return false;
            if (MotorBrawl.Visuals.SceneUIBeautifier.IsBlockingArenaModalOpen())
                return false;
            if (_playersManager == null || _playersManager.players == null)
                return false;

            bool foundAnyVehicle = false;
            int limit = Mathf.Min(4, _playersManager.players.Length);
            for (int i = 0; i < limit; i++)
            {
                Transform car = _playersManager.GetPlayer(i);
                if (car == null || !car.gameObject.activeInHierarchy) continue;
                PlayerVehicleScript pv = car.GetComponent<PlayerVehicleScript>();
                if (pv == null) continue;
                foundAnyVehicle = true;
                if (pv.raceStarted && pv.timerStartRace <= 0f)
                    return true;
            }
            return !foundAnyVehicle;
        }

        // =========================================================================
        // F-186: FALLING PLATFORMS ARENA ("PLATAFORMES QUE CAUEN") CYCLE & VISUALS
        // =========================================================================

        public void ForceFallingPlatformsStateForTest(FallingPlatformPhase phase, ushort safeMask, float phaseElapsed = 0f, int cycleIndex = 0)
        {
            if (!_isFallingPlatformsArena) return;
            _fallingCycle.ApplyNetworkState(phase, safeMask, cycleIndex, phaseElapsed);
            ApplyFallingPlatformsVisualsAndColliders(isOnlineClient: false);
            UpdateFallingPlatformsBanner();
        }

        private void UpdateFallingPlatformsArena(float dt, bool isOnlineClient, bool matchStarted)
        {
            if (_fallingPlatformsRig == null || _fallingPlatformsRig.Tiles == null) return;

            bool transitioned;
            FallingPlatformPhase newPhase;
            if (!isOnlineClient)
            {
                // F-232: Never tick the Falling Platforms cycle while Tutorial is open or during the 3-2-1 countdown!
                if (matchStarted)
                {
                    transitioned = _fallingCycle.Step(dt, _rng, out newPhase);
                    if (transitioned)
                    {
                        OnFallingPlatformsPhaseEntered(newPhase);
                        BroadcastFallingPlatformsState();
                    }
                }
            }
            else if (matchStarted || _fallingCycle.Phase != FallingPlatformPhase.Idle)
            {
                // Online client interpolates smoothly within current phase; Host broadcasts authoritative transitions!
                float maxLocalElapsed = Mathf.Max(0.01f, _fallingCycle.PhaseDuration - 0.02f);
                if (_fallingCycle.PhaseElapsed < maxLocalElapsed)
                    _fallingCycle.ApplyNetworkState(
                        _fallingCycle.Phase,
                        _fallingCycle.SafeMask,
                        _fallingCycle.CycleIndex,
                        Mathf.Min(maxLocalElapsed, _fallingCycle.PhaseElapsed + dt));
            }

            // Crisp countdown warning beeps on 4..3..2..1!
            if (_fallingCycle.Phase == FallingPlatformPhase.Warning)
            {
                int secLeft = Mathf.Clamp(Mathf.CeilToInt(_fallingCycle.PhaseRemaining), 1, 9);
                if (secLeft != _lastFallingWarningCountdownSec)
                {
                    _lastFallingWarningCountdownSec = secLeft;
                    PlayFallingPlatformsSfx(_fallingPlatformsRig.WarningBeepClip, secLeft <= 2 ? 1.28f : 1.0f, 0.85f);
                }
            }
            else
            {
                _lastFallingWarningCountdownSec = -1;
            }

            ApplyFallingPlatformsVisualsAndColliders(isOnlineClient);
            UpdateFallingPlatformsBanner();
        }

        private void OnFallingPlatformsPhaseEntered(FallingPlatformPhase phase)
        {
            if (_fallingPlatformsRig == null) return;
            switch (phase)
            {
                case FallingPlatformPhase.Warning:
                    _lastFallingWarningCountdownSec = -1;
                    PlayFallingPlatformsSfx(_fallingPlatformsRig.WarningBeepClip, 0.92f, 0.90f);
                    break;

                case FallingPlatformPhase.Dropping:
                    PlayFallingPlatformsSfx(_fallingPlatformsRig.DropRumbleClip, 1.0f, 0.95f);
                    TriggerCameraShake(1.05f, 0.36f);
                    for (int i = 0; i < FallingPlatformsEngine.TileCount; i++)
                    {
                        if (!FallingPlatformsEngine.IsTileSafe(i, _fallingCycle.SafeMask))
                        {
                            Vector3 tc = FallingPlatformsEngine.GetTileCenterWorld(i, _arenaCenter) + Vector3.up * 0.6f;
                            SpawnDerbySparkBurst(tc, CartoonUITheme.HotOrange, CartoonUITheme.SunGold, 10, 10f);
                        }
                    }
                    break;

                case FallingPlatformPhase.Rising:
                    PlayFallingPlatformsSfx(_fallingPlatformsRig.RiseChimeClip, 1.0f, 0.85f);
                    break;
            }
        }

        private void BroadcastFallingPlatformsState()
        {
            var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
            if (onlineNet == null || !onlineNet.IsHost) return;

            int packed = ((_fallingCycle.CycleIndex & 0xFFFF) << 16) | (_fallingCycle.SafeMask & 0xFFFF);
            onlineNet.RecordAndBroadcastWorldObject(new OnlineWorldObjectPacket
            {
                Action = OnlineWorldObjectAction.FallingPlatformsState,
                NetId = packed,
                SubType = (byte)_fallingCycle.Phase,
                Position = _arenaCenter,
                Rotation = Quaternion.identity,
                ExtraFloat = _fallingCycle.PhaseElapsed
            });
        }

        private void ApplyFallingPlatformsVisualsAndColliders(bool isOnlineClient)
        {
            if (_fallingPlatformsRig == null || _fallingPlatformsRig.Tiles == null) return;

            FallingPlatformPhase phase = _fallingCycle.Phase;
            ushort safeMask = _fallingCycle.SafeMask;
            float elapsed = _fallingCycle.PhaseElapsed;
            float normT = _fallingCycle.PhaseNormalizedT;
            bool dangerPhase = phase == FallingPlatformPhase.Warning
                || phase == FallingPlatformPhase.Dropping
                || phase == FallingPlatformPhase.DroppedHold;
            bool warningFlashAlt = phase == FallingPlatformPhase.Warning && (((int)(elapsed * 9.0f)) & 1) == 1;

            for (int i = 0; i < _fallingPlatformsRig.Tiles.Length; i++)
            {
                FallingPlatformTileRig tile = _fallingPlatformsRig.Tiles[i];
                if (tile == null || tile.Pivot == null) continue;

                bool isSafe = FallingPlatformsEngine.IsTileSafe(i, safeMask);
                bool isSolid = FallingPlatformsEngine.IsTileSolid(i, phase, safeMask, normT);

                FallingPlatformsEngine.EvaluateTileTransformOffsets(
                    i, phase, safeMask, elapsed, out Vector3 offset, out Vector3 euler);
                tile.Pivot.localPosition = tile.BaseLocalPos + offset;
                tile.Pivot.localRotation = Quaternion.Euler(euler);

                if (tile.DeckCollider != null && tile.DeckCollider.enabled != isSolid)
                    tile.DeckCollider.enabled = isSolid;

                // Perimeter LED state
                Material targetRim = _fallingPlatformsRig.IdleRimMat;
                if (dangerPhase)
                {
                    if (isSafe)
                        targetRim = _fallingPlatformsRig.SafeRimMat;
                    else
                        targetRim = warningFlashAlt ? _fallingPlatformsRig.DangerFlashAltMat : _fallingPlatformsRig.DangerRimMat;
                }
                if (tile.RimLedRenderers != null)
                {
                    for (int r = 0; r < tile.RimLedRenderers.Length; r++)
                    {
                        if (tile.RimLedRenderers[r] != null && tile.RimLedRenderers[r].sharedMaterial != targetRim)
                            tile.RimLedRenderers[r].sharedMaterial = targetRim;
                    }
                }

                // Bright Emerald-Gold SAFE pillar & spinning overhead beacon diamond on safe tiles only
                bool showSafe = dangerPhase && isSafe;
                if (tile.SafeBeamRoot != null && tile.SafeBeamRoot.activeSelf != showSafe)
                    tile.SafeBeamRoot.SetActive(showSafe);
                if (showSafe && tile.SafeBeaconDiamond != null)
                {
                    float bob = 7.5f + Mathf.Sin(Time.time * 5.2f + i) * 0.65f;
                    tile.SafeBeaconDiamond.localPosition = new Vector3(0f, bob, 0f);
                    tile.SafeBeaconDiamond.Rotate(Vector3.up, 135f * Time.deltaTime, Space.World);
                }

                // Flashing Crimson X-overlay on doomed tiles during Warning
                bool showDanger = phase == FallingPlatformPhase.Warning && !isSafe;
                if (tile.DangerOverlayRoot != null && tile.DangerOverlayRoot.activeSelf != showDanger)
                    tile.DangerOverlayRoot.SetActive(showDanger);
            }

            // Host/Offline: remove any item boxes hanging mid-air over a tile that just dropped!
            if (!isOnlineClient && (phase == FallingPlatformPhase.Dropping || phase == FallingPlatformPhase.DroppedHold))
            {
                for (int b = _activeBoxes.Count - 1; b >= 0; b--)
                {
                    GameObject box = _activeBoxes[b];
                    if (box == null) continue;
                    if (!FallingPlatformsEngine.IsPointOverSolidPlatform(box.transform.position, _arenaCenter, phase, safeMask, normT, 0.2f))
                    {
                        Destroy(box);
                        _activeBoxes.RemoveAt(b);
                        if (b < _activeBoxScripts.Count) _activeBoxScripts.RemoveAt(b);
                    }
                }
            }
        }

        private void UpdateFallingPlatformsBanner()
        {
            if (_eventBannerPill == null || _eventBannerText == null || _eventBannerBg == null) return;

            FallingPlatformPhase phase = _fallingCycle.Phase;
            if (phase == FallingPlatformPhase.Idle)
            {
                if (_eventBannerPill.gameObject.activeSelf)
                    _eventBannerPill.gameObject.SetActive(false);
                return;
            }

            string rawBanner = FallingPlatformsEngine.FormatSafeTilesBanner(phase, _fallingCycle.SafeMask, _fallingCycle.PhaseRemaining);
            string localized = LocalizationManager.TranslateText(rawBanner);

            Color bgCol;
            if (phase == FallingPlatformPhase.Warning)
                bgCol = _fallingCycle.PhaseRemaining <= 1.5f ? CartoonUITheme.HotCrimson : CartoonUITheme.Emerald;
            else if (phase == FallingPlatformPhase.Dropping)
                bgCol = CartoonUITheme.HotCrimson;
            else if (phase == FallingPlatformPhase.DroppedHold)
                bgCol = CartoonUITheme.SunGold;
            else
                bgCol = CartoonUITheme.ArcadeBlue;

            bool needsPop = !_eventBannerPill.gameObject.activeSelf || _eventBannerBg.color != bgCol;
            _eventBannerText.text = localized;
            _eventBannerText.color = (bgCol == CartoonUITheme.SunGold) ? CartoonUITheme.InkNavy : Color.white;
            _eventBannerBg.color = bgCol;
            _eventBannerPill.sizeDelta = new Vector2(490f, 56f);
            if (needsPop)
                _bannerPopTimer = 0.35f;
            _eventBannerPill.gameObject.SetActive(true);
        }

        private void PlayFallingPlatformsSfx(AudioClip clip, float pitch, float volumeScale)
        {
            if (_fallingAudioSource == null || clip == null) return;
            float vol = Mathf.Clamp(PlayerPrefs.GetFloat("SFX_Volume", 0.88f), 0.2f, 1.0f) * volumeScale;
            _fallingAudioSource.pitch = pitch;
            _fallingAudioSource.PlayOneShot(clip, vol);
        }

        // =========================================================================
        // F-073: TOILET ARENA ("ARENA VÀTER") FLUSH VORTEX, LEVER & SPLASH ENGINE
        // =========================================================================

        private void UpdateToiletArena(float dt, bool isOnlineClient)
        {
            if (_toiletFlushEffectTimer > 0f)
                _toiletFlushEffectTimer = Mathf.Max(0f, _toiletFlushEffectTimer - dt);

            bool anyFlushing = _flushingCars.Count > 0 || _toiletFlushEffectTimer > 0f;

            // 1. Animate swirling crystal-blue water & surging frothy white vortex foam ring
            if (_toiletRig != null)
            {
                float swirlSpeed = anyFlushing ? 460f : 36f;
                _toiletWaterAngle = (_toiletWaterAngle + swirlSpeed * dt) % 360f;
                if (_toiletRig.WaterSurfaceTransform != null)
                {
                    _toiletRig.WaterSurfaceTransform.localRotation = Quaternion.Euler(0f, _toiletWaterAngle, 0f);
                    float yDrop = anyFlushing ? -0.35f : 0f;
                    Vector3 wp = _toiletRig.WaterSurfaceTransform.localPosition;
                    wp.y = Mathf.MoveTowards(wp.y, ToiletArenaEngine.WaterSurfaceY + yDrop, dt * 1.8f);
                    _toiletRig.WaterSurfaceTransform.localPosition = wp;
                }
                if (_toiletRig.VortexFoamTransform != null)
                {
                    _toiletRig.VortexFoamTransform.localRotation = Quaternion.Euler(0f, -_toiletWaterAngle * 1.45f, 0f);
                    float targetScale = anyFlushing ? (1.0f + Mathf.Sin(Time.time * 18f) * 0.08f) : 0.86f;
                    _toiletRig.VortexFoamTransform.localScale = Vector3.Lerp(_toiletRig.VortexFoamTransform.localScale, Vector3.one * targetScale, dt * 6f);
                }
                if (_toiletRig.VortexFoamMat != null)
                {
                    float targetAlpha = anyFlushing ? 0.90f : 0.24f;
                    Color c = _toiletRig.VortexFoamMat.color;
                    c.a = Mathf.MoveTowards(c.a, targetAlpha, dt * 3.5f);
                    _toiletRig.VortexFoamMat.color = c;
                    if (_toiletRig.VortexFoamMat.HasProperty("_BaseColor"))
                        _toiletRig.VortexFoamMat.SetColor("_BaseColor", c);
                }

                // 2. Animate chrome flush lever pulling down ("s'activa la cadena")
                float leverElapsed = anyFlushing
                    ? (ToiletArenaEngine.FlushDuration - _toiletFlushEffectTimer)
                    : -1f;
                float targetAngle = anyFlushing
                    ? ToiletArenaEngine.ComputeFlushLeverAngle(leverElapsed, ToiletArenaEngine.FlushDuration)
                    : 0f;
                CurrentFlushLeverAngle = Mathf.MoveTowards(CurrentFlushLeverAngle, targetAngle, dt * 340f);
                if (_toiletRig.FlushLeverPivot != null)
                {
                    // Lever arm extends along local -X, so rotating by -CurrentFlushLeverAngle (+Z) pushes the grip cleanly DOWNWARD!
                    _toiletRig.FlushLeverPivot.localRotation = Quaternion.Euler(0f, 0f, -CurrentFlushLeverAngle);
                }
            }

            if (isOnlineClient)
            {
                if (_toiletFlushEffectTimer > 0.25f)
                {
                    _clientToiletSplashCooldown -= dt;
                    if (_clientToiletSplashCooldown <= 0f)
                    {
                        _clientToiletSplashCooldown = 0.24f;
                        Vector3 tcClient = ToiletArenaEngine.GetToiletCenterWorld(_arenaCenter);
                        float ang = _toiletWaterAngle * Mathf.Deg2Rad;
                        Vector3 splashPos = tcClient + new Vector3(
                            Mathf.Cos(ang) * 3.8f,
                            ToiletArenaEngine.WaterSurfaceY + 0.35f,
                            Mathf.Sin(ang) * 3.8f);
                        ToiletArenaBuilder.SpawnWaterSplashBurst(splashPos, 22, 12f, 0.78f);
                    }
                }
                else
                {
                    _clientToiletSplashCooldown = 0f;
                }
                return;
            }

            // 3. Detect any active car falling into the open toilet bowl (Host / Offline authoritative!)
            if (_playersManager != null && _playersManager.players != null)
            {
                int limit = Mathf.Min(4, _playersManager.players.Length);
                for (int i = 0; i < limit; i++)
                {
                    Transform car = _playersManager.GetPlayer(i);
                    if (car == null || !car.gameObject.activeInHierarchy) continue;
                    if (car.parent != null && !car.parent.gameObject.activeSelf) continue;
                    if (IsCarBeingFlushed(car)) continue;

                    if (ToiletArenaEngine.ShouldTriggerToiletFlush(car.position, _arenaCenter))
                    {
                        StartToiletFlushForCar(i, car);
                    }
                }
            }

            // 4. Advance all currently flushing cars along the accelerating tumbling whirlpool spiral!
            Vector3 tcWorld = ToiletArenaEngine.GetToiletCenterWorld(_arenaCenter);
            for (int i = _flushingCars.Count - 1; i >= 0; i--)
            {
                FlushingCarState st = _flushingCars[i];
                if (st.Car == null || !st.Car.gameObject.activeInHierarchy)
                {
                    if (st.Rb != null)
                    {
                        st.Rb.isKinematic = false;
                        st.Rb.useGravity = true;
                    }
                    _flushingCars.RemoveAt(i);
                    continue;
                }

                st.Elapsed += dt;
                float normT = Mathf.Clamp01(st.Elapsed / ToiletArenaEngine.FlushDuration);
                ToiletArenaEngine.EvaluateFlushVortexPose(
                    _arenaCenter, st.StartAngleRad, st.StartRadius, normT,
                    out Vector3 vortexPos, out Quaternion vortexRot);

                st.Car.position = vortexPos;
                st.Car.rotation = vortexRot;
                if (st.Rb != null)
                {
                    st.Rb.position = vortexPos;
                    st.Rb.rotation = vortexRot;
                }
                if (st.Car.parent != null && st.Car.parent.childCount > 1)
                {
                    Transform wheelsRoot = st.Car.parent.GetChild(1);
                    wheelsRoot.localPosition = st.Car.localPosition;
                    wheelsRoot.localRotation = st.Car.localRotation;
                }

                // Continuous frothy cartoon water splashes while swirling down the drain!
                st.SplashCooldown -= dt;
                if (st.SplashCooldown <= 0f && normT < 0.85f)
                {
                    st.SplashCooldown = 0.22f;
                    Vector3 splashPos = new Vector3(vortexPos.x, _arenaCenter.y + ToiletArenaEngine.WaterSurfaceY + 0.35f, vortexPos.z);
                    ToiletArenaBuilder.SpawnWaterSplashBurst(splashPos, 24, 12f, 0.78f);
                }

                if (st.Elapsed >= ToiletArenaEngine.FlushDuration)
                {
                    _flushingCars.RemoveAt(i);

                    if (st.Rb != null)
                    {
                        st.Rb.isKinematic = false;
                        st.Rb.useGravity = true;
                        st.Rb.velocity = Vector3.zero;
                        st.Rb.angularVelocity = Vector3.zero;
                    }

                    // Final drain gulp water burst + camera shake + authoritative death/respawn!
                    ToiletArenaBuilder.SpawnWaterSplashBurst(
                        tcWorld + Vector3.up * (ToiletArenaEngine.WaterSurfaceY + 0.5f), 46, 15f, 1.15f);
                    TriggerCameraShake(1.25f, 0.35f);

                    if (st.TriggerEvents != null)
                        st.TriggerEvents.KillFromToiletFlush();
                }
            }
        }

        private void StartToiletFlushForCar(int slotIdx, Transform car)
        {
            Vector3 tcWorld = ToiletArenaEngine.GetToiletCenterWorld(_arenaCenter);
            Vector3 rel = car.position - tcWorld;
            float startAngle = Mathf.Atan2(rel.z, rel.x);
            float startRadius = Mathf.Clamp(new Vector2(rel.x, rel.z).magnitude, 3.5f, ToiletArenaEngine.BowlHoleRadius - 1.2f);

            Rigidbody rb = car.GetComponent<Rigidbody>();
            if (rb != null)
            {
                if (!rb.isKinematic)
                {
                    rb.velocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
                rb.isKinematic = true;
                rb.useGravity = false;
            }

            _flushingCars.Add(new FlushingCarState
            {
                SlotIndex = slotIdx,
                Car = car,
                Rb = rb,
                TriggerEvents = car.GetComponent<VehicleTriggerAndCollisionEvents>(),
                StartAngleRad = startAngle,
                StartRadius = startRadius,
                Elapsed = 0f,
                SplashCooldown = 0.16f
            });

            TriggerToiletFlushEffects(slotIdx, car.position);

            var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
            if (onlineNet != null && onlineNet.IsHost)
            {
                onlineNet.BroadcastItemEvent(new OnlineItemEventPacket
                {
                    EventType = OnlineItemEventType.ToiletFlush,
                    CasterSlot = (byte)Mathf.Clamp(slotIdx, 0, 3),
                    Origin = car.position,
                    Seed = ToiletFlushCount
                });
            }
        }

        public void TriggerNetworkToiletFlush(int slotIdx, Vector3 entryPos)
        {
            if (!_isToiletArena) return;
            TriggerToiletFlushEffects(slotIdx, entryPos);
        }

        private void TriggerToiletFlushEffects(int slotIdx, Vector3 entryPos)
        {
            ToiletFlushCount++;
            _toiletFlushEffectTimer = ToiletArenaEngine.FlushDuration;

            // Big dramatic entry water splash fountain ("esquitxarà aigua")!
            Vector3 splashOrigin = new Vector3(
                entryPos.x,
                _arenaCenter.y + ToiletArenaEngine.WaterSurfaceY + 0.45f,
                entryPos.z);
            ToiletArenaBuilder.SpawnWaterSplashBurst(splashOrigin, 68, 19f, 1.25f);

            // Second splash burst right at the bowl rim for unmistakable visual punch!
            Vector3 tcWorld = ToiletArenaEngine.GetToiletCenterWorld(_arenaCenter);
            ToiletArenaBuilder.SpawnWaterSplashBurst(
                tcWorld + Vector3.up * (ToiletArenaEngine.WaterSurfaceY + 0.8f), 42, 16f, 1.0f);

            TriggerCameraShake(1.15f, 0.34f);

            // Play synthesized water splash + toilet flush lever/vortex/glug audio!
            if (_toiletAudioSource != null && _toiletRig != null)
            {
                float vol = Mathf.Clamp(PlayerPrefs.GetFloat("SFX_Volume", 0.88f), 0.2f, 1.0f);
                if (_toiletRig.SplashClip != null)
                    _toiletAudioSource.PlayOneShot(_toiletRig.SplashClip, vol);
                if (_toiletRig.FlushClip != null)
                    _toiletAudioSource.PlayOneShot(_toiletRig.FlushClip, vol * 0.95f);
            }

            ShowEventBanner($"P{slotIdx + 1} FLUSHED!!", new Color(0.10f, 0.72f, 0.92f, 1f));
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

            DerbyCameraRigTarget rig = (_isBuilderArena && _creativeController != null)
                ? _creativeController.GetActiveCameraRig(_activeCarPosBuffer)
                : (_isFallingPlatformsArena
                    ? FallingPlatformsEngine.ComputeCameraRig(_activeCarPosBuffer, _arenaCenter)
                    : (_isToiletArena
                        ? DerbyArenaEngine.ComputeToiletDynamicCameraRig(_activeCarPosBuffer, _arenaCenter, _arenaRadius)
                        : DerbyArenaEngine.ComputeDynamicCameraRig(_activeCarPosBuffer, _arenaCenter, _arenaRadius)));

            float focusSmooth = Mathf.Clamp01(dt * 5.2f);
            float zoomSmooth = Mathf.Clamp01(dt * 4.0f);
            if (!_cameraSnappedFirstFrame)
            {
                _currentCameraFocus = rig.FocusPoint;
                _currentCameraOffset = rig.CameraOffset;
                _currentFov = rig.TargetFov;
            }
            else
            {
                _currentCameraFocus = Vector3.Lerp(_currentCameraFocus, rig.FocusPoint, focusSmooth);
                _currentCameraOffset = Vector3.Lerp(_currentCameraOffset, rig.CameraOffset, zoomSmooth);
                _currentFov = Mathf.Lerp(_currentFov, rig.TargetFov, zoomSmooth);
            }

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

            if (_cameraFollow != null)
            {
                _cameraFollow.SetPosOffset(_currentCameraOffset);
            }

            if (_mainCam != null)
            {
                _mainCam.fieldOfView = _currentFov;
                if (!_cameraSnappedFirstFrame)
                {
                    _cameraSnappedFirstFrame = true;
                    _mainCam.transform.position = _currentCameraFocus + _currentCameraOffset;
                    _mainCam.transform.LookAt(_currentCameraFocus + new Vector3(0f, -1.2f, 0f));
                }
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

            // 3. Gently pulse Grand Prix boost strip gold warmth (flares sunny orange-gold during TURBO OVERDRIVE!)
            if (_turboPadMat != null)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(t * (IsTurboOverdriveActive ? 10f : 3.5f));
                Color padCol = IsTurboOverdriveActive
                    ? Color.Lerp(CartoonUITheme.SunGold, new Color(1.0f, 0.48f, 0.14f, 1f), pulse)
                    : Color.Lerp(new Color(0.92f, 0.72f, 0.22f, 1f), new Color(1.0f, 0.84f, 0.34f, 1f), pulse);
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
                if (!_finishMenuLookedUp && _finishMenu == null)
                {
                    _finishMenuLookedUp = true;
                    _finishMenu = FindObjectOfType<FinishRoundMenu>(true);
                }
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
                    if (_isToiletArena && next == DerbyChaosEventType.SpinningSweeper)
                        next = DerbyChaosEventType.BoxFrenzy;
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

            var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
            if (onlineNet != null && onlineNet.IsHost)
            {
                onlineNet.RecordAndBroadcastWorldObject(new OnlineWorldObjectPacket
                {
                    Action = OnlineWorldObjectAction.DerbyChaosEvent,
                    SubType = (byte)eventType,
                    Position = _arenaCenter,
                    Rotation = Quaternion.identity,
                    ExtraFloat = _sweeperSpinSpeed
                });
            }
        }

        private void EndActiveChaosEvent()
        {
            bool wasActive = ActiveChaosEvent != DerbyChaosEventType.None;
            ActiveChaosEvent = DerbyChaosEventType.None;
            _sweeperTargetY = -3.2f;
            if (_centerOverdriveRing != null)
                _centerOverdriveRing.SetActive(false);
            if (_eventBannerPill != null)
                _eventBannerPill.gameObject.SetActive(false);

            var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
            if (wasActive && onlineNet != null && onlineNet.IsHost)
            {
                onlineNet.RecordAndBroadcastWorldObject(new OnlineWorldObjectPacket
                {
                    Action = OnlineWorldObjectAction.DerbyChaosEvent,
                    SubType = (byte)DerbyChaosEventType.None,
                    Position = _arenaCenter,
                    Rotation = Quaternion.identity,
                    ExtraFloat = 0f
                });
            }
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
            GameObject dropObj = InstantiateDerbyObstacleBySubType(5, dropPos, Quaternion.identity);
            if (dropObj == null) return;

            int netId = ++_nextNetObjectId;
            _netObstacles[netId] = dropObj;
            _activeObstacles.Add(new DerbyTimedObstacle { Obj = dropObj, ExpireTime = Time.time + 5.0f, NetId = netId });
            SpawnedObstaclesCount++;

            var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
            if (onlineNet != null && onlineNet.IsHost)
            {
                onlineNet.RecordAndBroadcastWorldObject(new OnlineWorldObjectPacket
                {
                    Action = OnlineWorldObjectAction.SpawnDerbyObstacle,
                    NetId = netId,
                    SubType = 5,
                    Position = dropPos,
                    Rotation = Quaternion.identity
                });
            }
        }

        private void CleanupLists()
        {
            var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
            bool isHost = onlineNet != null && onlineNet.IsHost;
            bool isOnlineClient = onlineNet != null && onlineNet.IsClientOnly;

            for (int i = _activeBoxes.Count - 1; i >= 0; i--)
            {
                GameObject box = _activeBoxes[i];
                BoxModifierScript bms = i < _activeBoxScripts.Count ? _activeBoxScripts[i] : null;
                if (box == null)
                {
                    _activeBoxes.RemoveAt(i);
                    if (i < _activeBoxScripts.Count) _activeBoxScripts.RemoveAt(i);
                }
                else if (bms == null)
                {
                    // F-018: ObjectRoll wrapper lost its picked-up BoxModifierScript child -> destroy empty shell & free cap!
                    Destroy(box);
                    _activeBoxes.RemoveAt(i);
                    if (i < _activeBoxScripts.Count) _activeBoxScripts.RemoveAt(i);
                }
            }

            if (isHost && _netBoxes.Count > 0)
            {
                _deadBoxIdsBuffer.Clear();
                foreach (var kv in _netBoxes)
                {
                    _netBoxScripts.TryGetValue(kv.Key, out BoxModifierScript bms);
                    if (kv.Value == null || bms == null)
                        _deadBoxIdsBuffer.Add(kv.Key);
                }
                for (int i = 0; i < _deadBoxIdsBuffer.Count; i++)
                {
                    int id = _deadBoxIdsBuffer[i];
                    _netBoxes.Remove(id);
                    _netBoxScripts.Remove(id);
                    onlineNet.RecordAndBroadcastWorldObject(new OnlineWorldObjectPacket
                    {
                        Action = OnlineWorldObjectAction.RemoveDerbyBox,
                        NetId = id,
                        Position = _arenaCenter,
                        Rotation = Quaternion.identity
                    });
                }
            }

            if (isOnlineClient) return;

            float now = Time.time;
            for (int i = _activeObstacles.Count - 1; i >= 0; i--)
            {
                var entry = _activeObstacles[i];
                if (entry.Obj == null)
                {
                    _activeObstacles.RemoveAt(i);
                    if (entry.NetId > 0)
                    {
                        _netObstacles.Remove(entry.NetId);
                        if (isHost)
                        {
                            onlineNet.RecordAndBroadcastWorldObject(new OnlineWorldObjectPacket
                            {
                                Action = OnlineWorldObjectAction.RemoveDerbyObstacle,
                                NetId = entry.NetId,
                                Position = _arenaCenter,
                                Rotation = Quaternion.identity
                            });
                        }
                    }
                }
                else if (now >= entry.ExpireTime)
                {
                    Destroy(entry.Obj);
                    _activeObstacles.RemoveAt(i);
                    if (entry.NetId > 0)
                    {
                        _netObstacles.Remove(entry.NetId);
                        if (isHost)
                        {
                            onlineNet.RecordAndBroadcastWorldObject(new OnlineWorldObjectPacket
                            {
                                Action = OnlineWorldObjectAction.RemoveDerbyObstacle,
                                NetId = entry.NetId,
                                Position = _arenaCenter,
                                Rotation = Quaternion.identity
                            });
                        }
                    }
                }
            }
        }

        private GameObject CreateDerbyBoxAt(Vector3 spawnPos, int netId)
        {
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

            BoxModifierScript bms = box.GetComponentInChildren<BoxModifierScript>(true);
            if (bms != null) bms.NetworkBoxId = netId;

            _activeBoxes.Add(box);
            _activeBoxScripts.Add(bms);
            if (netId > 0)
            {
                _netBoxes[netId] = box;
                _netBoxScripts[netId] = bms;
            }
            SpawnedBoxesCount++;
            return box;
        }

        public GameObject SpawnModifierBox()
        {
            Vector3 spawnPos = FindOpenDerbySpot(2.2f, 25.5f, 1.35f, 3.2f);
            return SpawnModifierBoxAt(spawnPos);
        }

        public GameObject SpawnModifierBoxAt(Vector3 spawnPos)
        {
            int netId = ++_nextNetObjectId;
            GameObject box = CreateDerbyBoxAt(spawnPos, netId);

            var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
            if (onlineNet != null && onlineNet.IsHost)
            {
                onlineNet.RecordAndBroadcastWorldObject(new OnlineWorldObjectPacket
                {
                    Action = OnlineWorldObjectAction.SpawnDerbyBox,
                    NetId = netId,
                    Position = spawnPos,
                    Rotation = Quaternion.identity
                });
            }
            return box;
        }

        private GameObject InstantiateDerbyObstacleBySubType(byte subType, Vector3 pos, Quaternion rot)
        {
            if (subType == 0 && _explosiveBarrelPrefab != null)
                return Instantiate(_explosiveBarrelPrefab, pos, rot, _arenaRoot != null ? _arenaRoot.transform : null);
            if (subType == 1 && _mobileBarrelPrefab != null)
                return Instantiate(_mobileBarrelPrefab, pos, rot, _arenaRoot != null ? _arenaRoot.transform : null);
            if (subType == 2)
                return CreateJumpPad(pos);
            if (subType == 3 && _puddlePrefab != null)
            {
                // F-052 / F-137: Puddle.prefab's WaterPuddle mesh has localPosition.y = -0.40, FixPuddlePosition's
                // DownCol sinks it underground, AND CartoonPuddleWater_Material has _Alpha=0.15 pale sky-blue which
                // becomes invisible against Toilet Arena's white/aqua ceramic tiles! Seat cleanly at y=+0.12, apply
                // a high-contrast cached cobalt/ink-rimmed PSX water material, and add a bathroom Wet Floor A-frame sign!
                Vector3 surfacePos = new Vector3(pos.x, _arenaCenter.y + 0.12f, pos.z);
                GameObject puddle = Instantiate(_puddlePrefab, surfacePos, rot, _arenaRoot != null ? _arenaRoot.transform : null);
                FixPuddlePosition fixPos = puddle.GetComponent<FixPuddlePosition>();
                if (fixPos != null) fixPos.enabled = false;
                foreach (Rigidbody childRb in puddle.GetComponentsInChildren<Rigidbody>(true))
                {
                    if (childRb != null)
                    {
                        childRb.isKinematic = true;
                        childRb.useGravity = false;
                    }
                }
                Transform waterChild = puddle.transform.Find("WaterPuddle");
                Material wetMat = GetCachedWetPuddleMaterial();
                if (waterChild != null)
                {
                    waterChild.localPosition = new Vector3(0f, 0.01f, 0f);
                    SphereCollider sc = waterChild.GetComponent<SphereCollider>();
                    if (sc != null) sc.center = new Vector3(0f, 0f, 0.25f);

                    MeshRenderer waterMr = waterChild.GetComponent<MeshRenderer>();
                    if (waterMr != null)
                    {
                        waterMr.enabled = true;
                        waterMr.sharedMaterial = wetMat;
                        waterMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        waterMr.receiveShadows = false;
                    }
                }

                // Bold dark-navy ink rim strictly below the puddle surface (never covers bright water disc!)
                Mesh puddleDiscMesh = GetCachedPuddleDiscMesh();
                GameObject inkRim = new GameObject("WetPuddleInkRim");
                inkRim.transform.SetParent(puddle.transform, false);
                inkRim.transform.localPosition = new Vector3(0f, -0.01f, 0f);
                inkRim.transform.localRotation = Quaternion.identity;
                inkRim.transform.localScale = Vector3.one * 2.82f;
                inkRim.AddComponent<MeshFilter>().sharedMesh = puddleDiscMesh;
                MeshRenderer rimMr = inkRim.AddComponent<MeshRenderer>();
                rimMr.sharedMaterial = GetCachedSolidMat("WetPuddleInkRim", CartoonUITheme.InkNavy, 0.2f, unlit: true);
                rimMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                rimMr.receiveShadows = false;

                // Crisp exact-UV vivid azure/cobalt water puddle disc strictly ABOVE WaterPuddle (y = +0.055)
                GameObject waterDisc = new GameObject("WetPuddleVisualDisc");
                waterDisc.transform.SetParent(puddle.transform, false);
                waterDisc.transform.localPosition = new Vector3(0f, 0.055f, 0f);
                waterDisc.transform.localRotation = Quaternion.identity;
                waterDisc.transform.localScale = Vector3.one * 2.58f;
                waterDisc.AddComponent<MeshFilter>().sharedMesh = puddleDiscMesh;
                MeshRenderer discMr = waterDisc.AddComponent<MeshRenderer>();
                discMr.sharedMaterial = wetMat;
                discMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                discMr.receiveShadows = false;

                if (_isToiletArena)
                    AttachToiletWetFloorSign(puddle.transform);

                return puddle;
            }
            if (subType == 5)
            {
                GameObject dropObj = new GameObject("DerbyBombardmentDrop");
                dropObj.transform.SetParent(_arenaRoot != null ? _arenaRoot.transform : null, false);
                dropObj.transform.position = pos;

                GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                ring.name = "WarningTargetRing";
                Destroy(ring.GetComponent<Collider>());
                ring.transform.SetParent(dropObj.transform, false);
                ring.transform.localPosition = new Vector3(0f, 0.06f, 0f);
                ring.transform.localScale = new Vector3(7.6f, 0.04f, 7.6f);
                if (_bombardmentRingMat == null)
                    _bombardmentRingMat = CreateTransparentUnlitMaterial(new Color(0.98f, 0.16f, 0.20f, 0.42f));
                ring.GetComponent<MeshRenderer>().sharedMaterial = _bombardmentRingMat;

                GameObject bomb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                bomb.name = "FallingBomb";
                Destroy(bomb.GetComponent<Collider>());
                bomb.transform.SetParent(dropObj.transform, false);
                bomb.transform.localPosition = new Vector3(0f, 22f, 0f);
                bomb.transform.localScale = Vector3.one * 1.9f;
                bomb.GetComponent<MeshRenderer>().sharedMaterial = GetCachedSolidMat("DerbyBombardmentBomb", CartoonUITheme.HotCrimson, 0.6f);

                DerbyBombardmentBehaviour beh = dropObj.AddComponent<DerbyBombardmentBehaviour>();
                beh.Initialize(bomb.transform, ring.transform, blastRadius: 6.2f, blastForce: 15.5f);
                return dropObj;
            }
            return CreateBumperPillar(pos);
        }

        public GameObject SpawnDerbyObstacle()
        {
            int choice = (_obstacleCycleIndex++) % 5;
            Vector3 spawnPos = FindOpenDerbySpot(3.5f, DerbyArenaEngine.SafeInteriorSpawnRadius + 1.5f, 0.9f, 4.5f);
            byte subType = 4;
            Vector3 finalPos = new Vector3(spawnPos.x, 0f, spawnPos.z);
            Quaternion finalRot = Quaternion.identity;

            if (choice == 0 && _explosiveBarrelPrefab != null)
            {
                subType = 0;
                finalPos = spawnPos + Vector3.up * 0.4f;
            }
            else if (choice == 1 && _mobileBarrelPrefab != null && !_isToiletArena)
            {
                subType = 1;
                float edgeAngle = (float)(_rng.NextDouble() * Mathf.PI * 2.0);
                finalPos = new Vector3(Mathf.Cos(edgeAngle) * (_arenaRadius * 0.72f), 1.3f, Mathf.Sin(edgeAngle) * (_arenaRadius * 0.72f));
                finalRot = DerbyArenaEngine.ComputeInwardFacingRotation(finalPos, _arenaCenter);
            }
            else if (choice == 2)
            {
                subType = 2;
                finalPos = new Vector3(spawnPos.x, 0.06f, spawnPos.z);
            }
            else if (choice == 3 && _puddlePrefab != null)
            {
                subType = 3;
                finalPos = new Vector3(spawnPos.x, 0.06f, spawnPos.z);
                finalRot = Quaternion.Euler(0f, (float)(_rng.NextDouble() * 360.0), 0f);
            }
            else
            {
                subType = 4;
                finalPos = new Vector3(spawnPos.x, 0f, spawnPos.z);
            }

            GameObject spawned = InstantiateDerbyObstacleBySubType(subType, finalPos, finalRot);
            if (spawned != null)
            {
                int netId = ++_nextNetObjectId;
                _netObstacles[netId] = spawned;
                _activeObstacles.Add(new DerbyTimedObstacle { Obj = spawned, ExpireTime = Time.time + 14f, NetId = netId });
                SpawnedObstaclesCount++;

                var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
                if (onlineNet != null && onlineNet.IsHost)
                {
                    onlineNet.RecordAndBroadcastWorldObject(new OnlineWorldObjectPacket
                    {
                        Action = OnlineWorldObjectAction.SpawnDerbyObstacle,
                        NetId = netId,
                        SubType = subType,
                        Position = finalPos,
                        Rotation = finalRot
                    });
                }
            }

            return spawned;
        }

        /// <summary>
        /// F-042: Applies an authoritative Host world object packet on Online Clients so Derby boxes,
        /// obstacles, bombardment drops, and Chaos Events/Sweeper match Host 100%.
        /// </summary>
        public void ApplyNetworkWorldObject(OnlineWorldObjectPacket pkt)
        {
            switch (pkt.Action)
            {
                case OnlineWorldObjectAction.SpawnDerbyBox:
                    if (_netBoxes.ContainsKey(pkt.NetId) && _netBoxes[pkt.NetId] != null) return;
                    CreateDerbyBoxAt(pkt.Position, pkt.NetId);
                    break;

                case OnlineWorldObjectAction.RemoveDerbyBox:
                    if (_netBoxes.TryGetValue(pkt.NetId, out GameObject boxObj))
                    {
                        _netBoxes.Remove(pkt.NetId);
                        _netBoxScripts.Remove(pkt.NetId);
                        if (boxObj != null)
                        {
                            int idx = _activeBoxes.IndexOf(boxObj);
                            if (idx >= 0)
                            {
                                _activeBoxes.RemoveAt(idx);
                                if (idx < _activeBoxScripts.Count) _activeBoxScripts.RemoveAt(idx);
                            }
                            BoxModifierScript bms = boxObj.GetComponentInChildren<BoxModifierScript>(true);
                            if (bms != null) bms.TriggerNetworkPickup();
                            else Destroy(boxObj);
                        }
                    }
                    break;

                case OnlineWorldObjectAction.SpawnDerbyObstacle:
                    if (_netObstacles.ContainsKey(pkt.NetId) && _netObstacles[pkt.NetId] != null) return;
                    GameObject obs = InstantiateDerbyObstacleBySubType(pkt.SubType, pkt.Position, pkt.Rotation);
                    if (obs != null)
                    {
                        _netObstacles[pkt.NetId] = obs;
                        SpawnedObstaclesCount++;
                    }
                    break;

                case OnlineWorldObjectAction.RemoveDerbyObstacle:
                    if (_netObstacles.TryGetValue(pkt.NetId, out GameObject deadObs))
                    {
                        _netObstacles.Remove(pkt.NetId);
                        if (deadObs != null) Destroy(deadObs);
                    }
                    break;

                case OnlineWorldObjectAction.DerbyChaosEvent:
                    ApplyNetworkChaosEvent((DerbyChaosEventType)pkt.SubType, pkt.ExtraFloat);
                    break;

                case OnlineWorldObjectAction.FallingPlatformsState:
                    if (_isFallingPlatformsArena)
                    {
                        FallingPlatformPhase prevPhase = _fallingCycle.Phase;
                        FallingPlatformPhase nextPhase = (FallingPlatformPhase)Mathf.Clamp(pkt.SubType, 0, (int)FallingPlatformPhase.Rising);
                        ushort safeMask = (ushort)(pkt.NetId & 0xFFFF);
                        int cycleIdx = (pkt.NetId >> 16) & 0xFFFF;
                        _fallingCycle.ApplyNetworkState(nextPhase, safeMask, cycleIdx, pkt.ExtraFloat);
                        if (nextPhase != prevPhase)
                            OnFallingPlatformsPhaseEntered(nextPhase);
                        ApplyFallingPlatformsVisualsAndColliders(isOnlineClient: true);
                        UpdateFallingPlatformsBanner();
                    }
                    break;

                case OnlineWorldObjectAction.CreativeCellUpdate:
                    if (_isBuilderArena && _creativeController != null)
                        _creativeController.ApplyNetworkCellUpdate(pkt.NetId);
                    break;

                case OnlineWorldObjectAction.CreativePhaseState:
                    if (_isBuilderArena && _creativeController != null)
                        _creativeController.ApplyNetworkPhaseState(pkt.SubType, pkt.ExtraFloat);
                    break;
            }
        }

        private void ApplyNetworkChaosEvent(DerbyChaosEventType eventType, float sweeperSpinSpeed)
        {
            ActiveChaosEvent = eventType;
            if (eventType == DerbyChaosEventType.None)
            {
                _sweeperTargetY = -3.2f;
                if (_centerOverdriveRing != null) _centerOverdriveRing.SetActive(false);
                if (_eventBannerPill != null) _eventBannerPill.gameObject.SetActive(false);
                return;
            }

            Color bannerCol = CartoonUITheme.HotCrimson;
            _sweeperTargetY = -3.2f;
            if (_centerOverdriveRing != null) _centerOverdriveRing.SetActive(false);

            switch (eventType)
            {
                case DerbyChaosEventType.SpinningSweeper:
                    _sweeperTargetY = 0.0f;
                    _sweeperSpinSpeed = Mathf.Abs(sweeperSpinSpeed) > 0.1f ? sweeperSpinSpeed : 54f;
                    bannerCol = CartoonUITheme.HotCrimson;
                    TriggerCameraShake(0.65f, 0.25f);
                    break;
                case DerbyChaosEventType.BoxFrenzy:
                    bannerCol = CartoonUITheme.SunGold;
                    TriggerCameraShake(0.65f, 0.25f);
                    break;
                case DerbyChaosEventType.TurboOverdrive:
                    bannerCol = CartoonUITheme.ArcadeBlue;
                    if (_centerOverdriveRing != null) _centerOverdriveRing.SetActive(true);
                    TriggerCameraShake(0.8f, 0.28f);
                    break;
                case DerbyChaosEventType.BombardmentBarrage:
                    bannerCol = CartoonUITheme.HotOrange;
                    TriggerCameraShake(0.85f, 0.3f);
                    break;
            }

            ShowEventBanner(DerbyArenaEngine.GetChaosEventBannerTitle(eventType), bannerCol);
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("CountdownNumbers_SFX", 1.25f);
        }

        private GameObject CreateBumperPillar(Vector3 basePos, string objectName = "DerbyBumperPillar", float scaleMultiplier = 1f)
        {
            GameObject root = new GameObject(objectName);
            root.transform.SetParent(_arenaRoot != null ? _arenaRoot.transform : null, false);
            root.transform.position = basePos;

            // Classic Motorsport Stacked Tire Barrier in Road Mode's Cherry-Red / Cream-White / Charcoal-Rubber palette (F-019)
            Material tireRubber = GetCachedSolidMat("TireRubber", new Color(0.16f, 0.18f, 0.24f, 1f), 0.25f);
            Material tireRed = GetCachedSolidMat("TireStripeRed", new Color(0.95f, 0.24f, 0.24f, 1f), 0.30f);
            Material tireCream = GetCachedSolidMat("TireStripeCream", new Color(0.99f, 0.96f, 0.89f, 1f), 0.28f);
            Material capGold = GetCachedSolidMat("TireCapGold", new Color(0.98f, 0.78f, 0.22f, 1f), 0.45f);

            float[] tierY = { 0.42f, 1.08f, 1.72f };
            float[] tierRadius = { 2.75f, 2.60f, 2.45f };
            Material[] tierMats = { tireRed, tireCream, tireRed };

            for (int t = 0; t < 3; t++)
            {
                GameObject tire = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                tire.name = $"TireTier_{t}";
                Destroy(tire.GetComponent<Collider>());
                tire.transform.SetParent(root.transform, false);
                tire.transform.localPosition = new Vector3(0f, tierY[t] * scaleMultiplier, 0f);
                tire.transform.localScale = new Vector3(tierRadius[t], 0.30f, tierRadius[t]) * scaleMultiplier;
                tire.GetComponent<MeshRenderer>().sharedMaterial = tierMats[t];

                // Rubber tread recess ring between painted tires
                GameObject tread = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                tread.name = $"TireTread_{t}";
                Destroy(tread.GetComponent<Collider>());
                tread.transform.SetParent(root.transform, false);
                tread.transform.localPosition = new Vector3(0f, (tierY[t] - 0.26f) * scaleMultiplier, 0f);
                tread.transform.localScale = new Vector3(tierRadius[t] * 0.92f, 0.08f, tierRadius[t] * 0.92f) * scaleMultiplier;
                tread.GetComponent<MeshRenderer>().sharedMaterial = tireRubber;
            }

            // Inner dark tire core + sunny golden bollard cap
            GameObject core = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            core.name = "BumperCore";
            Destroy(core.GetComponent<Collider>());
            core.transform.SetParent(root.transform, false);
            core.transform.localPosition = new Vector3(0f, 1.05f * scaleMultiplier, 0f);
            core.transform.localScale = new Vector3(1.55f, 1.05f, 1.55f) * scaleMultiplier;
            core.GetComponent<MeshRenderer>().sharedMaterial = tireRubber;

            GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            cap.name = "BumperBounceRing";
            Destroy(cap.GetComponent<Collider>());
            cap.transform.SetParent(root.transform, false);
            cap.transform.localPosition = new Vector3(0f, 2.08f * scaleMultiplier, 0f);
            cap.transform.localScale = new Vector3(1.65f, 0.52f, 1.65f) * scaleMultiplier;
            cap.GetComponent<MeshRenderer>().sharedMaterial = capGold;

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

            Material frameMat = GetCachedSolidMat("JumpWoodFrame", new Color(0.60f, 0.38f, 0.22f, 1f), 0.25f);
            Material redMat = GetCachedSolidMat("CurbRed", new Color(0.95f, 0.24f, 0.24f, 1f), 0.25f);
            Material creamMat = GetCachedSolidMat("CurbWhite", new Color(0.99f, 0.97f, 0.91f, 1f), 0.25f);

            GameObject baseRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            baseRing.name = "JumpPadBase";
            Destroy(baseRing.GetComponent<Collider>());
            baseRing.transform.SetParent(root.transform, false);
            baseRing.transform.localScale = new Vector3(3.8f, 0.14f, 3.8f);
            baseRing.GetComponent<MeshRenderer>().sharedMaterial = frameMat;

            GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cap.name = "JumpPadSpring";
            Destroy(cap.GetComponent<Collider>());
            cap.transform.SetParent(root.transform, false);
            cap.transform.localPosition = new Vector3(0f, 0.12f, 0f);
            cap.transform.localScale = new Vector3(3.2f, 0.10f, 3.2f);
            cap.GetComponent<MeshRenderer>().sharedMaterial = creamMat;

            GameObject bullseye = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bullseye.name = "JumpPadBullseye";
            Destroy(bullseye.GetComponent<Collider>());
            bullseye.transform.SetParent(root.transform, false);
            bullseye.transform.localPosition = new Vector3(0f, 0.16f, 0f);
            bullseye.transform.localScale = new Vector3(1.85f, 0.08f, 1.85f);
            bullseye.GetComponent<MeshRenderer>().sharedMaterial = redMat;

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
            if (_isBuilderArena && _creativeController != null)
                return _creativeController.PickSafeRespawnOrBoxSpot(ignoreCar != null ? (Vector3?)ignoreCar.position : null, y);
            if (GameModeConfig.IsPoolTableArena)
                return PoolTableArenaBehaviour.SampleSafePoolPoint(_arenaCenter, y, _rng);
            if (GameModeConfig.IsSoccerArena)
                return SoccerArenaBehaviour.SampleSafeSoccerPoint(_arenaCenter, y, _rng);
            if (GameModeConfig.IsNukeDeskArena)
                return NukeDeskArenaBehaviour.SampleSafeDeskPoint(_arenaCenter, y, _rng);

            bool isScrap = GameModeConfig.IsScrapMode;
            float effectiveMinR = isScrap ? Mathf.Max(minR, ScrapCatalog.ReactorExclusionRadius + 1.0f) : minR;
            Vector3 fallback = _isFallingPlatformsArena
                ? FallingPlatformsEngine.SampleSafePlatformPoint(_arenaCenter, y, _fallingCycle.SafeMask, _fallingCycle.Phase, _rng, 3.2f)
                : (_isToiletArena
                    ? ToiletArenaEngine.GetToiletArenaFocalPoint(_arenaCenter) + new Vector3(0f, y, 0f)
                    : (isScrap
                        ? _arenaCenter + new Vector3(0f, y, -12.0f)
                        : _arenaCenter + new Vector3(0f, y, 0f)));
            for (int attempt = 0; attempt < 24; attempt++)
            {
                Vector3 candidate = _isFallingPlatformsArena
                    ? FallingPlatformsEngine.SampleSafePlatformPoint(_arenaCenter, y, _fallingCycle.SafeMask, _fallingCycle.Phase, _rng, 3.2f)
                    : (_isToiletArena
                        ? ToiletArenaEngine.SampleSafeToiletDeckPoint(_arenaCenter, y, _rng, 2.0f)
                        : DerbyArenaEngine.SampleUniformDiskPoint(_arenaCenter, effectiveMinR, maxR, y, _rng));
                if (isScrap && DerbyArenaEngine.DistanceFromCenterXZ(candidate, _arenaCenter) < ScrapCatalog.ReactorExclusionRadius)
                    continue;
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
            _sharedSparkParticleMat = CartoonParticleMaterials.GetSparkBurstMaterial("DerbySpark", Color.white, additive: true);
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

        private Material GetCachedSolidMat(string key, Color color, float smoothness = 0.35f, bool unlit = false)
        {
            if (_cachedMats.TryGetValue(key, out Material existing) && existing != null)
                return existing;
            Material m = CreateSolidMaterial(color, smoothness, unlit);
            _cachedMats[key] = m;
            return m;
        }

        private Mesh _cachedPuddleDiscMesh;

        private Mesh GetCachedPuddleDiscMesh()
        {
            if (_cachedPuddleDiscMesh != null) return _cachedPuddleDiscMesh;
            const int segs = 32;
            Vector3[] verts = new Vector3[segs + 1];
            Vector3[] norms = new Vector3[segs + 1];
            Vector2[] uvs = new Vector2[segs + 1];
            int[] tris = new int[segs * 3];

            verts[0] = Vector3.zero;
            norms[0] = Vector3.up;
            uvs[0] = new Vector2(0.5f, 0.5f);
            for (int i = 0; i < segs; i++)
            {
                float ang = (i / (float)segs) * Mathf.PI * 2f;
                float ca = Mathf.Cos(ang);
                float sa = Mathf.Sin(ang);
                // Organic cartoon splash silhouette (wobbly puddle contour!)
                float rad = 0.94f + 0.08f * Mathf.Sin(ang * 3f + 0.4f) + 0.05f * Mathf.Cos(ang * 5f - 0.8f);
                verts[i + 1] = new Vector3(ca * rad, 0f, sa * rad);
                norms[i + 1] = Vector3.up;
                uvs[i + 1] = new Vector2(0.5f + ca * 0.48f, 0.5f + sa * 0.48f);

                int next = (i + 1) % segs + 1;
                int ti = i * 3;
                // CW from +Y (angle increases CCW in XZ) -> front-facing +Y upward normal!
                tris[ti] = 0;
                tris[ti + 1] = next;
                tris[ti + 2] = i + 1;
            }
            Mesh m = new Mesh { name = "MB_WetPuddleDiscMesh" };
            m.vertices = verts;
            m.normals = norms;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateBounds();
            _ownedAssets.Add(m);
            _cachedPuddleDiscMesh = m;
            return m;
        }

        private Material GetCachedWetPuddleMaterial()
        {
            const string key = "WetPuddleSurface";
            if (_cachedMats.TryGetValue(key, out Material existing) && existing != null)
                return existing;

            const int sz = 128;
            Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.name = "MB_WetPuddlePsxTex";
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color deepCobalt = new Color(0.05f, 0.34f, 0.90f, 1f);
            Color vividAzure = new Color(0.09f, 0.54f, 1.00f, 1f);
            Color foamCyan = new Color(0.54f, 0.96f, 1.00f, 1f);
            Color glintWhite = new Color(0.99f, 1.00f, 1.00f, 1f);
            Color borderCobalt = new Color(0.03f, 0.20f, 0.65f, 1f);

            Color[] px = new Color[sz * sz];
            for (int y = 0; y < sz; y++)
            {
                float ny = (y / (float)(sz - 1)) * 2f - 1f;
                for (int x = 0; x < sz; x++)
                {
                    float nx = (x / (float)(sz - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);

                    Color col = deepCobalt;
                    if (r > 0.85f)
                        col = borderCobalt;
                    else if (r > 0.62f)
                        col = vividAzure;
                    else if (Mathf.Abs(r - 0.50f) < 0.085f || Mathf.Abs(r - 0.22f) < 0.065f)
                        col = foamCyan;

                    // Crisp glossy cartoon specular highlights on top-left & lower-right
                    float dxG = nx + 0.30f;
                    float dyG = ny - 0.28f;
                    float dxG2 = nx - 0.32f;
                    float dyG2 = ny + 0.24f;
                    if ((dxG * dxG * 1.15f + dyG * dyG * 2.1f) < 0.095f || (dxG2 * dxG2 + dyG2 * dyG2) < 0.025f)
                        col = glintWhite;

                    px[y * sz + x] = col;
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, false);
            _ownedAssets.Add(tex);

            Shader s = Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Sprites/Default")
                ?? Shader.Find("Standard");
            Material mat = new Material(s);
            mat.name = "MB_WetPuddleMat";
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            mat.color = Color.white;
            _ownedAssets.Add(mat);
            _cachedMats[key] = mat;
            return mat;
        }

        private void AttachToiletWetFloorSign(Transform puddleRoot)
        {
            // Zero-collider iconic yellow bathroom "WET FLOOR" A-frame caution sign on the puddle's edge!
            GameObject signRoot = new GameObject("WetFloorCautionSign");
            signRoot.transform.SetParent(puddleRoot, false);
            signRoot.transform.localPosition = new Vector3(2.35f, 0f, 1.35f);
            signRoot.transform.localRotation = Quaternion.Euler(0f, -24f, 0f);
            signRoot.transform.localScale = Vector3.one * 1.25f;

            Material yellowMat = GetCachedSolidMat("WetSignYellow", CartoonUITheme.SunGold, 0.45f);
            Material inkMat = GetCachedSolidMat("WetSignInk", CartoonUITheme.InkNavy, 0.25f);
            Material redMat = GetCachedSolidMat("WetSignRed", CartoonUITheme.HotCrimson, 0.4f);

            // Front & back tilted yellow A-frame boards
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
                panel.name = side < 0 ? "SignPanelA" : "SignPanelB";
                Destroy(panel.GetComponent<Collider>());
                panel.transform.SetParent(signRoot.transform, false);
                panel.transform.localPosition = new Vector3(0f, 0.72f, side * 0.22f);
                panel.transform.localRotation = Quaternion.Euler(side * -16f, 0f, 0f);
                panel.transform.localScale = new Vector3(0.92f, 1.48f, 0.08f);
                panel.GetComponent<MeshRenderer>().sharedMaterial = yellowMat;

                // Bold crimson hazard triangle/exclamation mark on the front face
                GameObject mark = GameObject.CreatePrimitive(PrimitiveType.Cube);
                mark.name = side < 0 ? "SignMarkA" : "SignMarkB";
                Destroy(mark.GetComponent<Collider>());
                mark.transform.SetParent(panel.transform, false);
                mark.transform.localPosition = new Vector3(0f, 0.06f, side * 0.56f);
                mark.transform.localScale = new Vector3(0.22f, 0.44f, 0.20f);
                mark.GetComponent<MeshRenderer>().sharedMaterial = redMat;

                GameObject dot = GameObject.CreatePrimitive(PrimitiveType.Cube);
                dot.name = side < 0 ? "SignDotA" : "SignDotB";
                Destroy(dot.GetComponent<Collider>());
                dot.transform.SetParent(panel.transform, false);
                dot.transform.localPosition = new Vector3(0f, -0.28f, side * 0.56f);
                dot.transform.localScale = new Vector3(0.22f, 0.16f, 0.20f);
                dot.GetComponent<MeshRenderer>().sharedMaterial = inkMat;
            }
        }

        private Material CreateStylizedGrassMaterial()
        {
            if (_cachedMats.TryGetValue("DerbyStylizedGrass", out Material existing) && existing != null)
                return existing;

            Shader s = Shader.Find("MotorBrawl/URP/StylizedGrass")
                ?? Shader.Find("MotorBrawl/URP/WorldToonCel")
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard");
            Material m = new Material(s);
            m.color = new Color(0.42f, 0.78f, 0.28f, 1f);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            _ownedAssets.Add(m);
            _cachedMats["DerbyStylizedGrass"] = m;
            return m;
        }

        private Material CreateRoadStyleTexturedMaterial(Texture2D tex)
        {
            Shader s = Shader.Find("MotorBrawl/URP/WorldToonCel")
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard");
            Material m = new Material(s);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.16f);
            _ownedAssets.Add(m);
            return m;
        }

        private static Texture2D BuildDerbyArenaTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            // Curated sunny Mediterranean Road-Mode Grand Prix Piazza palette (NO debug neon grid!)
            Color32[] pixels = new Color32[size * size];
            Color asphaltBase = new Color(0.27f, 0.31f, 0.41f, 1f);
            Color asphaltWarm = new Color(0.30f, 0.34f, 0.45f, 1f);
            Color limestone = new Color(0.93f, 0.89f, 0.78f, 1f);
            Color limestoneSeam = new Color(0.79f, 0.74f, 0.63f, 1f);
            Color terracotta = new Color(0.88f, 0.43f, 0.29f, 1f);
            Color curbRed = new Color(0.95f, 0.24f, 0.24f, 1f);
            Color curbCream = new Color(0.99f, 0.97f, 0.91f, 1f);
            Color sunnyGold = new Color(0.97f, 0.78f, 0.24f, 1f);
            Color ink = new Color(0.11f, 0.13f, 0.20f, 1f);

            float half = size * 0.5f;
            float warnStart = DerbyArenaEngine.EdgeWarningInnerRadius / DerbyArenaEngine.DefaultArenaRadius; // ~0.843

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f - half) / half;
                    float ny = (y + 0.5f - half) / half;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float angle = Mathf.Atan2(ny, nx);

                    // Subtle hand-painted tarmac grain matching MotorBrawl_StylizedTrack
                    float grain = Mathf.Sin(nx * 47f + ny * 31f) * Mathf.Cos(nx * 29f - ny * 53f) * 0.5f + 0.5f;
                    Color c = Color.Lerp(asphaltBase, asphaltWarm, grain * 0.45f);

                    // Outer dark ink edge + Road-Mode alternating Cherry-Red & Cream-White Racing Curbs
                    if (r > 0.980f)
                    {
                        c = ink;
                    }
                    else if (r >= warnStart)
                    {
                        float bandT = (r - warnStart) / Mathf.Max(0.01f, 0.980f - warnStart);
                        if (bandT < 0.08f)
                        {
                            // Crisp painted white inner boundary line separating tarmac from danger curb shoulder
                            c = curbCream;
                        }
                        else if (bandT < 0.55f)
                        {
                            // Warm sunlit limestone warning shoulder with paving seams
                            int stoneSeg = Mathf.FloorToInt(((angle + Mathf.PI) / (2f * Mathf.PI)) * 64f);
                            float seamFrac = (((angle + Mathf.PI) / (2f * Mathf.PI)) * 64f) - stoneSeg;
                            c = (seamFrac < 0.06f) ? limestoneSeam : limestone;
                        }
                        else
                        {
                            // Crisp Motorsport alternating Cherry-Red & Cream-White rumble curb strip
                            int curbSeg = Mathf.FloorToInt(((angle + Mathf.PI) / (2f * Mathf.PI)) * 48f);
                            c = (curbSeg & 1) == 0 ? curbRed : curbCream;
                        }
                    }
                    else if (r <= 0.235f)
                    {
                        // European Cream-Limestone Grand Prix Roundabout Center Piazza with terracotta compass medallion
                        if (r > 0.222f)
                        {
                            c = ink;
                        }
                        else if (r > 0.188f)
                        {
                            // Checkered racing ring hugging the center roundabout
                            int chk = Mathf.FloorToInt(((angle + Mathf.PI) / (2f * Mathf.PI)) * 32f);
                            int sub = r > 0.205f ? 0 : 1;
                            c = ((chk + sub) & 1) == 0 ? curbCream : ink;
                        }
                        else if (r > 0.178f)
                        {
                            c = ink;
                        }
                        else if (r <= 0.095f)
                        {
                            // Warm terracotta + sunny gold Mediterranean compass rose
                            float star = 0.072f + 0.018f * Mathf.Cos(angle * 8f);
                            c = (r <= star) ? sunnyGold : terracotta;
                            if (r <= 0.028f) c = curbCream;
                        }
                        else
                        {
                            // Limestone paving stone radial blocks
                            int tileA = Mathf.FloorToInt(((angle + Mathf.PI) / (2f * Mathf.PI)) * 24f);
                            float fA = (((angle + Mathf.PI) / (2f * Mathf.PI)) * 24f) - tileA;
                            bool radialSeam = fA < 0.05f || Mathf.Abs(r - 0.136f) < 0.004f;
                            c = radialSeam ? limestoneSeam : limestone;
                        }
                    }
                    else
                    {
                        // Road-Mode cream-white dashed circular lane markings at mid-track (r ~ 0.54)
                        if (Mathf.Abs(r - 0.54f) < 0.011f)
                        {
                            int dash = Mathf.FloorToInt(((angle + Mathf.PI) / (2f * Mathf.PI)) * 36f);
                            if ((dash & 1) == 0)
                                c = curbCream;
                        }

                        // Subtle N/S/E/W checkered Grand Prix approach bars between inner & mid rings
                        bool onXAxis = Mathf.Abs(ny) < 0.036f && Mathf.Abs(nx) > 0.25f && Mathf.Abs(nx) < 0.34f;
                        bool onYAxis = Mathf.Abs(nx) < 0.036f && Mathf.Abs(ny) > 0.25f && Mathf.Abs(ny) < 0.34f;
                        if (onXAxis || onYAxis)
                        {
                            int cx = Mathf.FloorToInt((nx + 1f) * 32f);
                            int cy = Mathf.FloorToInt((ny + 1f) * 32f);
                            c = ((cx + cy) & 1) == 0 ? curbCream : Color.Lerp(c, ink, 0.55f);
                        }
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

        private static Mesh CreateCylinderMesh(float radius, float height, int segments, bool includeTopCap = true)
        {
            Mesh mesh = new Mesh { name = includeTopCap ? "DerbyCylinderMesh" : "DerbyCylinderRimVisualMesh" };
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
                if (includeTopCap)
                {
                    tris.Add(topCenter);
                    tris.Add(topStart + i + 1);
                    tris.Add(topStart + i);
                }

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
            // F-227: Only bounce vehicles (never Plunger projectiles or stray debris!)
            if (collision.collider == null || collision.collider.CompareTag("Plunger")) return;
            if (collision.collider.GetComponentInParent<PlayerVehicleScript>() == null) return;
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
            // F-242: Never fire boost pads or spam Boost_SFX during Tutorial modal or 3-2-1 countdown!
            if (DerbyArenaManager.Instance != null && !DerbyArenaManager.Instance.HasDerbyMatchStarted())
                return;
            PlayerVehicleScript car = other.GetComponentInParent<PlayerVehicleScript>();
            if (car == null || car.vehicleRB == null || car.vehicleRB.isKinematic || !car.raceStarted) return;

            int id = car.GetInstanceID();
            float now = Time.time;
            if (_cooldowns.TryGetValue(id, out float nextAllowed) && now < nextAllowed)
                return;
            _cooldowns[id] = now + 0.85f;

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
                    int limit = Mathf.Min(4, pm.players.Length);
                    for (int i = 0; i < limit; i++)
                    {
                        Transform p = pm.GetPlayer(i);
                        if (p == null || !p.gameObject.activeInHierarchy) continue;
                        if (p.parent != null && !p.parent.gameObject.activeSelf) continue;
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
