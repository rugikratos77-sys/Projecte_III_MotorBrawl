using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.Derby;
using MotorBrawl.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MotorBrawl.Race
{
    /// <summary>
    /// F-045 Race Mode Arena & Match Manager:
    /// - Builds a sunny Mediterranean top-down 3-lap Grand Prix circuit (open drop-off cliff edges,
    ///   red/cream racing curbs, checkered Start/Finish gantry, infield & coastal village scenery)
    ///   with ZERO leaked runtime GPU assets.
    /// - Uses the exact same driving physics, F-040 steering, Smash Bros knockback, items, and dynamic
    ///   centroid auto-zoom top-down camera as Derby Mode.
    /// - Enforces the dual Need-for-Madness win condition:
    ///     1) First car to complete 3 laps wins the race, OR
    ///     2) Last car standing after knocking all opponents off the circuit wins by KO!
    /// - Spawns 12 respawning item boxes around the circuit and replicates boxes & lap standings online.
    /// </summary>
    public class RaceCircuitManager : MonoBehaviour
    {
        public static RaceCircuitManager Instance { get; private set; }
        public static bool IsRaceActive => Instance != null && Instance.enabled && GameModeConfig.IsRaceMode;
        public static bool IsCustomRaceActive => IsRaceActive && Instance._activeRaceMapType == RaceMapType.CustomCircuit;
        public static bool IsCustomRaceBuildPhaseActive => IsCustomRaceActive && Instance._creativeRaceController != null && Instance._creativeRaceController.IsBuildPhaseActive;

        public static bool IsPointOnCreativeRaceIce(Vector3 worldPos)
        {
            return IsCustomRaceActive && Instance._creativeRaceController != null && Instance._creativeRaceController.IsPointOnPlacedIce(worldPos);
        }

        public GameObject CircuitRoot => _circuitRoot;
        public RaceMapType ActiveRaceMapType => _activeRaceMapType;
        public CreativeRaceController CreativeController => _creativeRaceController;
        public RaceCircuitEngine.RaceProgressTracker ProgressTracker => _tracker;
        public RaceCircuitEngine.RaceStandingsHudSmoother StandingsSmoother => _standingsSmoother;
        public int ActiveBoxCount => CountActiveBoxes();
        public int TotalSpawnedBoxes { get; private set; }
        public Vector3 CurrentCameraFocus => _currentCameraFocus;
        public Vector3 CurrentCameraOffset => _currentCameraOffset;
        public bool HasDeclaredWinner => _winnerDeclared;
        public bool IsFinalLapFeverActive => _finalLapFeverActive;

        private bool _finalLapFeverActive;
        private float _calloutLastTime = -10f;

        private GameObject _circuitRoot;
        private PlayersManager _playersManager;
        private RoundManager _roundManager;
        private FinishRoundMenu _finishMenu;
        private TutorialWindow _tutorialWindow;
        private Image _tutorialImage;
        private GameObject _pauseMenuSet;
        private float _nextModalLookupTime;
        private readonly PlayerVehicleScript[] _cachedVehicles = new PlayerVehicleScript[4];
        private readonly Color[] _cachedSlotColors = new Color[4];
        private readonly bool[] _slotColorResolved = new bool[4];
        private float _colorRefreshTimer;
        private GameObject _boxPrefab;

        private RaceMapType _activeRaceMapType = RaceMapType.CoastalCircuit;
        private CreativeRaceController _creativeRaceController;
        private RaceCircuitEngine.RaceProgressTracker _tracker;
        private readonly float[] _slotCatchUpMultipliers = { 1f, 1f, 1f, 1f };
        private bool _carsPositioned;
        private bool _winnerDeclared;

        // Cached dynamic Derby-style camera references (0 per-frame reflection/Find)
        private Transform _cameraTarget;
        private Camera _mainCam;
        private CameraFollow _cameraFollow;
        private Vector3 _currentCameraFocus;
        private Vector3 _currentCameraOffset;
        private float _currentFov = 58f;
        private float _shakeIntensity;
        private float _shakeTimer;
        private float _shakeDuration;
        private readonly List<Vector3> _allCarPosBuffer = new List<Vector3>(8);
        private readonly List<Vector3> _humanCarPosBuffer = new List<Vector3>(8);

        // Respawning circuit item box stations (Host-authoritative online sync via DerbyBox packets!)
        private Vector3[] _boxStationPositions;
        private GameObject[] _stationBoxes;
        private BoxModifierScript[] _stationBoxScripts;
        private int[] _stationNetIds;
        private float[] _stationRespawnTimers;
        private int _nextNetBoxId;
        private readonly Dictionary<int, GameObject> _clientNetBoxes = new Dictionary<int, GameObject>();
        private static readonly string[] StandingsOrdinals = { "1ST", "2ND", "3RD", "4TH" };
        private readonly bool[] _seenSlotBuffer = new bool[4];

        // Race Mode Cartoon Comic HUD (F-090 / F-135 / F-165: per-player persistent gliding pills with serialized swap lock + F-091 fading lap banner!)
        public const float StandingSlideSmoothTime = 0.42f;
        private RaceCircuitEngine.RaceStandingsHudSmoother _standingsSmoother;
        private GameObject _hudCanvasObj;
        private GameObject _hudTopPanel;
        private TMP_Text _lapText;
        private TMP_Text _subtitleText;
        private readonly TMP_Text[] _standingTexts = new TMP_Text[4]; // Rank-ordered view for backwards compat
        private readonly Image[] _standingBgs = new Image[4];         // Rank-ordered view for backwards compat
        private readonly RectTransform[] _slotPillRects = new RectTransform[4];
        private readonly Image[] _slotPillBgs = new Image[4];
        private readonly TMP_Text[] _slotPillTexts = new TMP_Text[4];
        private readonly float[] _slotPillStartX = new float[4];
        private readonly float[] _slotPillStartY = new float[4];
        private readonly float[] _slotPillTargetX = new float[4];
        private readonly float[] _slotPillArcSign = new float[4];
        private readonly int[] _slotLastRank = { -1, -1, -1, -1 };
        private readonly float[] _slotOvertakePop = new float[4];
        private readonly bool[] _slotPillInitialized = new bool[4];
        private RectTransform _lapPopBanner;
        private CanvasGroup _lapPopCanvasGroup;
        private TMP_Text _lapPopText;
        private Image _lapPopBg;
        private float _lapPopTimer;
        private int _lastHudDisplayLap = -1;
        private readonly string[] _lastHudStandings = new string[4];

        // Tracked GPU assets destroyed cleanly in OnDestroy (0 leaked materials/meshes/textures!)
        private readonly List<Object> _ownedAssets = new List<Object>();
        private readonly Dictionary<string, Material> _cachedMats = new Dictionary<string, Material>();

        private static readonly Color[] SlotBadgeColors =
        {
            new Color(0.95f, 0.28f, 0.28f, 1f), // P1 Coral Red
            new Color(0.18f, 0.62f, 0.98f, 1f), // P2 Sky Blue
            new Color(0.24f, 0.80f, 0.40f, 1f), // P3 Emerald
            new Color(0.98f, 0.74f, 0.16f, 1f), // P4 Sun Gold
        };

        public static void TriggerCameraShake(float intensity, float duration = 0.28f)
        {
            if (Instance == null || !IsRaceActive) return;
            if (intensity > Instance._shakeIntensity || Instance._shakeTimer <= 0f)
            {
                Instance._shakeIntensity = Mathf.Clamp(intensity, 0.1f, 3.2f);
                Instance._shakeDuration = Mathf.Max(0.08f, duration);
                Instance._shakeTimer = Instance._shakeDuration;
            }
        }

        public static void NotifyCarRingOut(Vector3 worldPos)
        {
            if (Instance == null || !IsRaceActive) return;
            RaceTrackSample edge = RaceCircuitEngine.ProjectPosition(worldPos, out _);
            Vector3 sparkPos = edge.Position + Vector3.up * 1.8f;
            DerbyArenaManager.SpawnDerbySparkBurst(sparkPos, CartoonUITheme.HotCrimson, CartoonUITheme.SunGold, 44, 18f);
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
            _activeRaceMapType = GameModeConfig.CurrentRaceMapType;
            _tracker = new RaceCircuitEngine.RaceProgressTracker(RaceCircuitEngine.TotalLaps, _activeRaceMapType);
            _standingsSmoother = new RaceCircuitEngine.RaceStandingsHudSmoother();

            // Immediately stop Road Mode tile generation & camera scrolling BEFORE their Start() runs!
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
            // F-160: Keep Race Mode shaders tremor-free even before RetroCrtOverlay refreshes (or if F8 toggles CRT off).
            Shader.SetGlobalFloat("_MB_DisablePsxJitter", 1f);
            _boxPrefab = Resources.Load<GameObject>("Prefabs/Obstacles/ObjectRoll");

            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            if (pmObj != null) _playersManager = pmObj.GetComponent<PlayersManager>();
            _roundManager = FindObjectOfType<RoundManager>();

            HideLegacyRoadAndCameraLimits();
            BuildRaceCircuitWorld();
            BuildRaceHud();

            if (_activeRaceMapType == RaceMapType.CustomCircuit)
            {
                _creativeRaceController = gameObject.AddComponent<CreativeRaceController>();
                _creativeRaceController.Initialize(
                    this,
                    _circuitRoot,
                    _playersManager,
                    _ownedAssets,
                    (k, col, sm, unlit) => GetCachedSolidMat(k, col, sm, unlit));
            }

            ConfigureRaceCamera();
            PositionCarsOnStartingGrid();

            if (VisualPolishManager.Instance != null && _circuitRoot != null)
                VisualPolishManager.Instance.StylizeHierarchy(_circuitRoot.transform);
            ProceduralTileBeautifier.EnsureAmbientSunMotes();

            InitItemBoxStations();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
                Shader.SetGlobalFloat("_MB_DisablePsxJitter", 0f);
            }
            if (_hudCanvasObj != null) Destroy(_hudCanvasObj);
            if (_circuitRoot != null) Destroy(_circuitRoot);

            for (int i = 0; i < _ownedAssets.Count; i++)
            {
                if (_ownedAssets[i] != null)
                    Destroy(_ownedAssets[i]);
            }
            _ownedAssets.Clear();
            _cachedMats.Clear();
            _clientNetBoxes.Clear();
        }

        private void HideLegacyRoadAndCameraLimits()
        {
            GenerateNewTile gen = FindObjectOfType<GenerateNewTile>();
            if (gen != null) gen.enabled = false;

            GameObject startRoad = GameObject.Find("StartRoad");
            if (startRoad != null)
                startRoad.SetActive(false);

            // Disable procedural grass/ground planes and legacy Road Mode fog boxes that would interfere with Race Mode visuals or ring-outs
            foreach (MeshRenderer mr in FindObjectsOfType<MeshRenderer>(false))
            {
                if (mr == null || mr.gameObject == null) continue;
                string n = mr.gameObject.name.ToLowerInvariant();
                if (n.Contains("plane") || n.Contains("ground") || n.Contains("grass") || n.Contains("floor") || n.Contains("terrain") || n.Contains("fog"))
                {
                    if (mr.transform.parent == null || !mr.transform.IsChildOf(transform))
                        mr.gameObject.SetActive(false);
                }
            }

            // Ensure linear fog never washes out the circuit when the dynamic camera zooms high to frame all cars
            if (RenderSettings.fog)
            {
                RenderSettings.fogStartDistance = 260f;
                RenderSettings.fogEndDistance = 720f;
            }

            // Disable Road Mode camera limit walls & triggers so cars race freely around the full circuit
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
                if (camLimits[i] != null) camLimits[i].SetActive(false);

            GameObject[] topColliders = GameObject.FindGameObjectsWithTag("TopCollider");
            for (int i = 0; i < topColliders.Length; i++)
                if (topColliders[i] != null) topColliders[i].SetActive(false);

            foreach (RoadData rd in FindObjectsOfType<RoadData>(false))
                if (rd != null && rd.gameObject != null) rd.gameObject.SetActive(false);
        }

        private void BuildRaceCircuitWorld()
        {
            _circuitRoot = new GameObject("RaceCircuitWorld");
            _circuitRoot.transform.position = Vector3.zero;

            RaceTrackSample[] samples = RaceCircuitEngine.GetCenterlineSamples(_activeRaceMapType);

            if (_activeRaceMapType == RaceMapType.ConstructionYard)
            {
                ConstructionCircuitBuilder.Build(_circuitRoot.transform, samples, _ownedAssets, _cachedMats);
                return;
            }

            if (_activeRaceMapType == RaceMapType.DesertCanyon
                || _activeRaceMapType == RaceMapType.SnowCircuit
                || _activeRaceMapType == RaceMapType.NeonCircuit)
            {
                NewRaceCircuitsBuilder.Build(_activeRaceMapType, _circuitRoot.transform, samples, _ownedAssets, _cachedMats);
                return;
            }

            if (_activeRaceMapType == RaceMapType.WipeoutCircuit
                || _activeRaceMapType == RaceMapType.KitchenCircuit
                || _activeRaceMapType == RaceMapType.PinballCircuit)
            {
                AbsurdRaceCircuitsBuilder.Build(_activeRaceMapType, _circuitRoot.transform, samples, _ownedAssets, _cachedMats);
                return;
            }

            // 1. Extruded solid drivable Circuit Tarmac Deck (tagged "Road" for WheelCollider grip!)
            GameObject deck = new GameObject("RaceCircuitDeck");
            deck.transform.SetParent(_circuitRoot.transform, false);
            deck.tag = "Road";

            Mesh deckMesh = BuildCircuitRibbonMesh(samples, RaceCircuitEngine.TrackHalfWidth, RaceCircuitEngine.TrackDeckThickness);
            _ownedAssets.Add(deckMesh);

            deck.AddComponent<MeshFilter>().sharedMesh = deckMesh;

            Texture2D tarmacTex = BuildCircuitTarmacTexture(512);
            _ownedAssets.Add(tarmacTex);
            Material tarmacMat = CreateTexturedRoadMaterial(tarmacTex);
            Material limestoneSideMat = GetCachedSolidMat("RaceViaductLimestone", new Color(0.91f, 0.86f, 0.75f, 1f), 0.18f);

            MeshRenderer deckRenderer = deck.AddComponent<MeshRenderer>();
            deckRenderer.sharedMaterials = new[] { tarmacMat, limestoneSideMat };

            MeshCollider deckCol = deck.AddComponent<MeshCollider>();
            deckCol.sharedMesh = deckMesh;
            deckCol.convex = false;

            // 2. Visual-only alternating Cherry-Red & Cream-White 3D Racing Curbs along inner & outer rims (open cliff drop-offs!)
            BuildCircuitRacingCurbs(samples);

            // 3. Checkered Start/Finish Strip, Grand Prix Overhead Gantry Arch & 2x2 F1 Grid Markings (visual-only!)
            BuildStartFinishGantryAndGrid();

            // 4. Sunlit Coastal Bay, Limestone Viaduct Piers & Mediterranean Infield/Perimeter Village Scenery (visual-only!)
            BuildMediterraneanCircuitScenery(samples);
        }

        private static Mesh BuildCircuitRibbonMesh(RaceTrackSample[] samples, float halfWidth, float thickness)
        {
            int n = samples.Length;
            int ringCount = n + 1; // Duplicate first ring at end for seamless tiled UV wrap
            float totalLen = RaceCircuitEngine.GetTotalTrackLength();

            // Top surface: 2 verts per ring (left, right)
            // Outer-left wall, outer-right wall, bottom underside: separate submesh 1 (limestone) for crisp edge normals!
            int topVertCount = ringCount * 2;
            int sideVertCount = ringCount * 4; // 2 left wall (top/bot) + 2 right wall (top/bot)
            int botVertCount = ringCount * 2;
            int totalVerts = topVertCount + sideVertCount + botVertCount;

            Vector3[] verts = new Vector3[totalVerts];
            Vector2[] uvs = new Vector2[totalVerts];

            int topStart = 0;
            int leftWallStart = topVertCount;
            int rightWallStart = leftWallStart + ringCount * 2;
            int botStart = topVertCount + sideVertCount;

            for (int i = 0; i < ringCount; i++)
            {
                RaceTrackSample s = samples[i % n];
                float dist = (i == n) ? totalLen : s.DistanceFromStart;
                float vCoord = dist / 10.5f;

                Vector3 leftTop = s.Position - s.Right * halfWidth;
                Vector3 rightTop = s.Position + s.Right * halfWidth;
                Vector3 leftBot = leftTop + Vector3.down * thickness;
                Vector3 rightBot = rightTop + Vector3.down * thickness;

                // Submesh 0: Top tarmac deck
                verts[topStart + i * 2] = leftTop;
                verts[topStart + i * 2 + 1] = rightTop;
                uvs[topStart + i * 2] = new Vector2(0f, vCoord);
                uvs[topStart + i * 2 + 1] = new Vector2(1f, vCoord);

                // Submesh 1: Left limestone cliff edge
                verts[leftWallStart + i * 2] = leftTop;
                verts[leftWallStart + i * 2 + 1] = leftBot;
                uvs[leftWallStart + i * 2] = new Vector2(vCoord, 1f);
                uvs[leftWallStart + i * 2 + 1] = new Vector2(vCoord, 0f);

                // Submesh 1: Right limestone cliff edge
                verts[rightWallStart + i * 2] = rightTop;
                verts[rightWallStart + i * 2 + 1] = rightBot;
                uvs[rightWallStart + i * 2] = new Vector2(vCoord, 1f);
                uvs[rightWallStart + i * 2 + 1] = new Vector2(vCoord, 0f);

                // Submesh 1: Underside
                verts[botStart + i * 2] = leftBot;
                verts[botStart + i * 2 + 1] = rightBot;
                uvs[botStart + i * 2] = new Vector2(0f, vCoord);
                uvs[botStart + i * 2 + 1] = new Vector2(1f, vCoord);
            }

            var topTris = new List<int>(n * 6);
            var sideTris = new List<int>(n * 18);

            for (int i = 0; i < n; i++)
            {
                int t0 = topStart + i * 2;
                int t1 = t0 + 1;
                int t2 = topStart + (i + 1) * 2;
                int t3 = t2 + 1;
                // Winding facing +Y up (left -> nextLeft -> right, right -> nextLeft -> nextRight)
                topTris.Add(t0); topTris.Add(t2); topTris.Add(t1);
                topTris.Add(t1); topTris.Add(t2); topTris.Add(t3);

                // Left outer wall (facing -Right)
                int l0 = leftWallStart + i * 2;
                int l1 = l0 + 1;
                int l2 = leftWallStart + (i + 1) * 2;
                int l3 = l2 + 1;
                sideTris.Add(l0); sideTris.Add(l1); sideTris.Add(l2);
                sideTris.Add(l2); sideTris.Add(l1); sideTris.Add(l3);

                // Right outer wall (facing +Right)
                int r0 = rightWallStart + i * 2;
                int r1 = r0 + 1;
                int r2 = rightWallStart + (i + 1) * 2;
                int r3 = r2 + 1;
                sideTris.Add(r0); sideTris.Add(r2); sideTris.Add(r1);
                sideTris.Add(r1); sideTris.Add(r2); sideTris.Add(r3);

                // Underside (facing -Y)
                int b0 = botStart + i * 2;
                int b1 = b0 + 1;
                int b2 = botStart + (i + 1) * 2;
                int b3 = b2 + 1;
                sideTris.Add(b0); sideTris.Add(b1); sideTris.Add(b2);
                sideTris.Add(b1); sideTris.Add(b3); sideTris.Add(b2);
            }

            Mesh mesh = new Mesh { name = "RaceCircuitRibbonMesh" };
            mesh.subMeshCount = 2;
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.SetTriangles(topTris, 0);
            mesh.SetTriangles(sideTris, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void BuildCircuitRacingCurbs(RaceTrackSample[] samples)
        {
            Material curbRed = GetCachedSolidMat("RaceCurbRed", new Color(0.95f, 0.24f, 0.24f, 1f), 0.25f);
            Material curbCream = GetCachedSolidMat("RaceCurbCream", new Color(0.99f, 0.97f, 0.91f, 1f), 0.25f);

            // F-047: Build BOTH left & right 3D racing curbs as ONE seamless extruded ribbon mesh
            // (submesh 0 = Cherry Red, submesh 1 = Cream White) -> ZERO overlapping cubes, ZERO z-fighting, ZERO jagged seams!
            GameObject curbObj = new GameObject("RaceCircuitCurbs");
            curbObj.transform.SetParent(_circuitRoot.transform, false);

            Mesh curbMesh = BuildCircuitCurbsMesh(samples, RaceCircuitEngine.TrackHalfWidth);
            _ownedAssets.Add(curbMesh);

            curbObj.AddComponent<MeshFilter>().sharedMesh = curbMesh;
            MeshRenderer mr = curbObj.AddComponent<MeshRenderer>();
            mr.sharedMaterials = new[] { curbRed, curbCream };
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static Mesh BuildCircuitCurbsMesh(RaceTrackSample[] samples, float halfWidth)
        {
            int n = samples.Length;
            float innerOff = halfWidth - 0.82f;
            float outerOff = halfWidth - 0.02f;
            float topY = 0.14f;
            float baseY = 0.02f;

            var verts = new List<Vector3>(n * 16);
            var uvs = new List<Vector2>(n * 16);
            var redTris = new List<int>(n * 18);
            var creamTris = new List<int>(n * 18);

            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < n; i++)
                {
                    RaceTrackSample a = samples[i];
                    RaceTrackSample b = samples[(i + 1) % n];

                    // Keep edge ordering consistent so top faces always point +Y!
                    Vector3 aIn = a.Position + a.Right * (side * innerOff);
                    Vector3 aOut = a.Position + a.Right * (side * outerOff);
                    Vector3 bIn = b.Position + b.Right * (side * innerOff);
                    Vector3 bOut = b.Position + b.Right * (side * outerOff);

                    Vector3 aInB = aIn + Vector3.up * baseY;
                    Vector3 aInT = aIn + Vector3.up * topY;
                    Vector3 aOutT = aOut + Vector3.up * topY;
                    Vector3 aOutB = aOut + Vector3.up * baseY;

                    Vector3 bInB = bIn + Vector3.up * baseY;
                    Vector3 bInT = bIn + Vector3.up * topY;
                    Vector3 bOutT = bOut + Vector3.up * topY;
                    Vector3 bOutB = bOut + Vector3.up * baseY;

                    List<int> targetTris = (((i / 2) % 2) == 0) ? redTris : creamTris;
                    int vBase = verts.Count;

                    // 4 profile vertices at ring a, 4 at ring b: 0=inBase, 1=inTop, 2=outTop, 3=outBase
                    verts.Add(aInB); verts.Add(aInT); verts.Add(aOutT); verts.Add(aOutB);
                    verts.Add(bInB); verts.Add(bInT); verts.Add(bOutT); verts.Add(bOutB);
                    for (int u = 0; u < 8; u++) uvs.Add(Vector2.zero);

                    if (side > 0)
                    {
                        // Right curb: inner -> outer goes in +Right direction
                        // Inner bevel face (inBase -> inTop)
                        targetTris.Add(vBase + 0); targetTris.Add(vBase + 4); targetTris.Add(vBase + 1);
                        targetTris.Add(vBase + 1); targetTris.Add(vBase + 4); targetTris.Add(vBase + 5);
                        // Top face (inTop -> outTop, normal +Y)
                        targetTris.Add(vBase + 1); targetTris.Add(vBase + 5); targetTris.Add(vBase + 2);
                        targetTris.Add(vBase + 2); targetTris.Add(vBase + 5); targetTris.Add(vBase + 6);
                        // Outer face (outTop -> outBase)
                        targetTris.Add(vBase + 2); targetTris.Add(vBase + 6); targetTris.Add(vBase + 3);
                        targetTris.Add(vBase + 3); targetTris.Add(vBase + 6); targetTris.Add(vBase + 7);
                    }
                    else
                    {
                        // Left curb: inner -> outer goes in -Right direction (flip winding so normals face outward/+Y)
                        targetTris.Add(vBase + 0); targetTris.Add(vBase + 1); targetTris.Add(vBase + 4);
                        targetTris.Add(vBase + 1); targetTris.Add(vBase + 5); targetTris.Add(vBase + 4);

                        targetTris.Add(vBase + 1); targetTris.Add(vBase + 2); targetTris.Add(vBase + 5);
                        targetTris.Add(vBase + 2); targetTris.Add(vBase + 6); targetTris.Add(vBase + 5);

                        targetTris.Add(vBase + 2); targetTris.Add(vBase + 3); targetTris.Add(vBase + 6);
                        targetTris.Add(vBase + 3); targetTris.Add(vBase + 7); targetTris.Add(vBase + 6);
                    }
                }
            }

            Mesh mesh = new Mesh { name = "RaceCircuitCurbsMesh" };
            mesh.subMeshCount = 2;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(redTris, 0);
            mesh.SetTriangles(creamTris, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void BuildStartFinishGantryAndGrid()
        {
            RaceCheckpoint startCp = RaceCircuitEngine.GetCheckpoints()[0];
            Quaternion startRot = Quaternion.LookRotation(startCp.Forward, Vector3.up);

            GameObject gantry = new GameObject("RaceStartFinishGantry");
            gantry.transform.SetParent(_circuitRoot.transform, false);
            gantry.transform.position = startCp.Position;
            gantry.transform.rotation = startRot;

            // 1. Crisp flat Start/Finish checkered tarmac quad (y = 0.045f -> ZERO z-fighting & ZERO stretched cube sides!)
            Texture2D stripCheckerTex = BuildCheckerboardTexture(512, 96, 16, 3);
            _ownedAssets.Add(stripCheckerTex);
            Material stripCheckerMat = CreateTexturedRoadMaterial(stripCheckerTex);

            GameObject strip = new GameObject("StartFinishLineStrip");
            strip.transform.SetParent(gantry.transform, false);
            // F-120: Generous 0.08m clearance prevents PS1 clip-snap depth Z-fighting on wide Race cameras
            strip.transform.localPosition = new Vector3(0f, 0.080f, 0f);
            Mesh stripMesh = BuildFlatTopQuadMesh(RaceCircuitEngine.TrackHalfWidth * 1.82f, 2.5f);
            _ownedAssets.Add(stripMesh);
            strip.AddComponent<MeshFilter>().sharedMesh = stripMesh;
            MeshRenderer stripMr = strip.AddComponent<MeshRenderer>();
            stripMr.sharedMaterial = stripCheckerMat;
            stripMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // 2. Twin Grand Prix pillars safely outside cliff edges + solid Cream/Red arch with crisp front/back checkered signs!
            Material pillarRed = GetCachedSolidMat("GantryRed", new Color(0.94f, 0.22f, 0.24f, 1f), 0.3f);
            Material pillarCream = GetCachedSolidMat("GantryCream", new Color(0.99f, 0.96f, 0.90f, 1f), 0.3f);
            Material goldAccent = GetCachedSolidMat("GantryGold", new Color(0.98f, 0.80f, 0.18f, 1f), 0.45f);

            Texture2D bannerCheckerTex = BuildCheckerboardTexture(512, 64, 16, 2);
            _ownedAssets.Add(bannerCheckerTex);
            Material bannerCheckerMat = CreateTexturedRoadMaterial(bannerCheckerTex);

            float pillarX = RaceCircuitEngine.TrackHalfWidth + 1.35f;
            float beamWidth = pillarX * 2f + 1.2f;
            for (int side = -1; side <= 1; side += 2)
            {
                CreateVisualBox(gantry.transform, $"GantryPillar_{(side < 0 ? "L" : "R")}",
                    new Vector3(side * pillarX, 3.9f, 0f), new Vector3(1.1f, 8.2f, 1.1f), pillarCream);
                CreateVisualBox(gantry.transform, $"GantryBase_{(side < 0 ? "L" : "R")}",
                    new Vector3(side * pillarX, 0.4f, 0f), new Vector3(1.5f, 1.6f, 1.5f), pillarRed);
                CreateVisualBox(gantry.transform, $"GantryTopFlag_{(side < 0 ? "L" : "R")}",
                    new Vector3(side * pillarX, 8.55f, 0f), new Vector3(1.4f, 0.7f, 1.4f), goldAccent);
            }

            CreateVisualBox(gantry.transform, "GantryOverheadBanner",
                new Vector3(0f, 7.65f, 0f), new Vector3(beamWidth, 1.75f, 0.82f), pillarCream);
            CreateVisualBox(gantry.transform, "GantryTopTrim",
                new Vector3(0f, 8.68f, 0f), new Vector3(beamWidth + 0.25f, 0.36f, 0.98f), pillarRed);
            CreateVisualBox(gantry.transform, "GantryBottomTrim",
                new Vector3(0f, 6.68f, 0f), new Vector3(beamWidth + 0.15f, 0.24f, 0.92f), goldAccent);

            // Crisp non-stretched front & back checkered banner panels (Quad primitives facing -Z and +Z)
            CreateGantrySignPanel(gantry.transform, "GantrySignFront", new Vector3(0f, 7.65f, -0.44f), Quaternion.identity, new Vector3(beamWidth - 0.8f, 1.45f, 1f), bannerCheckerMat);
            CreateGantrySignPanel(gantry.transform, "GantrySignBack", new Vector3(0f, 7.65f, 0.44f), Quaternion.Euler(0f, 180f, 0f), new Vector3(beamWidth - 0.8f, 1.45f, 1f), bannerCheckerMat);

            // 3. 4 Painted White F1 Starting Grid Boxes cleanly above tarmac (y = 0.085f, ZERO z-fighting!)
            Material gridWhite = GetCachedSolidMat("GridPaintWhite", new Color(0.98f, 0.97f, 0.93f, 1f), 0.15f, unlit: true);
            for (int slot = 0; slot < 4; slot++)
            {
                RaceCircuitEngine.ComputeStartingGridPose(slot, out Vector3 posePos, out Quaternion poseRot);
                Vector3 gridFloor = new Vector3(posePos.x, 0.085f, posePos.z);

                GameObject boxRoot = new GameObject($"StartingGridBox_{slot}");
                boxRoot.transform.SetParent(_circuitRoot.transform, false);
                boxRoot.transform.position = gridFloor;
                boxRoot.transform.rotation = poseRot;

                CreateVisualBox(boxRoot.transform, "GridFront", new Vector3(0f, 0f, 2.2f), new Vector3(3.0f, 0.045f, 0.28f), gridWhite, false);
                CreateVisualBox(boxRoot.transform, "GridLeft", new Vector3(-1.45f, 0f, 1.1f), new Vector3(0.24f, 0.045f, 2.2f), gridWhite, false);
                CreateVisualBox(boxRoot.transform, "GridRight", new Vector3(1.45f, 0f, 1.1f), new Vector3(0.24f, 0.045f, 2.2f), gridWhite, false);
            }
        }

        private static Mesh BuildFlatTopQuadMesh(float widthX, float lengthZ)
        {
            float hx = widthX * 0.5f;
            float hz = lengthZ * 0.5f;
            Mesh m = new Mesh { name = "RaceFlatTopQuad" };
            m.vertices = new[]
            {
                new Vector3(-hx, 0f, -hz),
                new Vector3(-hx, 0f,  hz),
                new Vector3( hx, 0f,  hz),
                new Vector3( hx, 0f, -hz),
            };
            m.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 0f),
            };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static void CreateGantrySignPanel(Transform parent, string name, Vector3 localPos, Quaternion localRot, Vector3 localScale, Material mat)
        {
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name;
            Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(parent, false);
            q.transform.localPosition = localPos;
            q.transform.localRotation = localRot;
            q.transform.localScale = localScale;
            MeshRenderer mr = q.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void BuildMediterraneanCircuitScenery(RaceTrackSample[] samples)
        {
            // F-108: Deep golden-hour twilight Mediterranean coastal bay reflecting RetroCursedSky
            Material seaMat = GetCachedSolidMat("RaceCoastalSea", new Color(0.15f, 0.42f, 0.62f, 1f), 0.58f);
            Material limestoneMat = GetCachedSolidMat("RacePierLimestone", new Color(0.89f, 0.84f, 0.73f, 1f), 0.18f);
            Material grassMat = CreateStylizedGrassMaterial();
            Material trunkMat = GetCachedSolidMat("RaceTreeTrunk", new Color(0.54f, 0.34f, 0.20f, 1f), 0.25f);
            Material poleMat = GetCachedSolidMat("RaceLampPole", new Color(0.18f, 0.22f, 0.32f, 1f), 0.30f);
            Material lampGlowMat = GetCachedSolidMat("RaceLampGlow", new Color(1.0f, 0.90f, 0.52f, 1f), 0.9f, unlit: true);

            Color[] treeColors =
            {
                new Color(0.28f, 0.78f, 0.32f, 1f),
                new Color(0.50f, 0.84f, 0.22f, 1f),
                new Color(0.20f, 0.70f, 0.38f, 1f),
                new Color(0.95f, 0.58f, 0.22f, 1f),
            };

            // 1. Wide sunlit turquoise coastal sea stretching seamlessly to the horizon even at max zoom-out (ZERO collider!)
            GameObject sea = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sea.name = "RaceCoastalBay";
            Destroy(sea.GetComponent<Collider>());
            sea.transform.SetParent(_circuitRoot.transform, false);
            sea.transform.localPosition = new Vector3(0f, -13.5f, 0f);
            sea.transform.localScale = new Vector3(950f, 0.5f, 950f);
            sea.GetComponent<MeshRenderer>().sharedMaterial = seaMat;

            // 2. Limestone viaduct support piers cleanly recessed below the 2.6m deck down into the bay
            for (int i = 0; i < samples.Length; i += 10)
            {
                RaceTrackSample s = samples[i];
                GameObject pier = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pier.name = $"RaceViaductPier_{i}";
                Destroy(pier.GetComponent<Collider>());
                pier.transform.SetParent(_circuitRoot.transform, false);
                pier.transform.localPosition = new Vector3(s.Position.x, -8.3f, s.Position.z);
                pier.transform.localScale = new Vector3(3.4f, 5.9f, 3.4f);
                pier.GetComponent<MeshRenderer>().sharedMaterial = limestoneMat;
            }

            // 3. Scenic Green Grass Islands (safely below track height y = -3.0f with clean margin from deck & ZERO colliders!)
            List<Transform> houseTemplates = DerbyArenaManager.ExtractRoadHouseTemplates();

            Vector3[] scenicIslands =
            {
                new Vector3( 22f, -3.0f, -28.0f), // South infield pocket
                new Vector3( 22f, -3.0f,  30.0f), // North infield pocket
                new Vector3(-34f, -3.0f,   2.0f), // West infield meadow (facing middle hairpin)
                new Vector3(-82f, -2.5f,  28.0f), // NW outer coastal terrace
                new Vector3(-82f, -2.5f, -24.0f), // SW outer coastal terrace
                new Vector3( 86f, -2.5f,  32.0f), // NE outer coastal terrace
                new Vector3( 86f, -2.5f, -28.0f), // SE outer coastal terrace
                new Vector3(  0f, -2.5f,  72.0f), // North grand village overlook
            };
            Vector3[] islandScales =
            {
                new Vector3(24f, 0.8f, 10.0f),
                new Vector3(24f, 0.8f, 10.0f),
                new Vector3(15f, 0.8f, 34.0f),
                new Vector3(22f, 0.8f, 22f),
                new Vector3(22f, 0.8f, 22f),
                new Vector3(22f, 0.8f, 22f),
                new Vector3(22f, 0.8f, 22f),
                new Vector3(38f, 0.8f, 18f),
            };

            for (int idx = 0; idx < scenicIslands.Length; idx++)
            {
                Vector3 pos = scenicIslands[idx];
                Vector3 sc = islandScales[idx];

                // Stone cliff base + lush stylized grass cap
                CreateVisualCylinder(_circuitRoot.transform, $"CircuitIslandCliff_{idx}",
                    pos + Vector3.up * -5.0f, new Vector3(sc.x * 0.94f, 5.0f, sc.z * 0.94f), limestoneMat);
                CreateVisualCylinder(_circuitRoot.transform, $"CircuitIslandGrass_{idx}",
                    pos, sc, grassMat);

                // Place cloned full LowPolyMegapolis houses on outer overlooks & spacious west meadow
                bool allowHouse = idx >= 2 && houseTemplates.Count > 0;
                if (allowHouse)
                {
                    Transform tpl = houseTemplates[idx % houseTemplates.Count];
                    GameObject houseClone = Instantiate(tpl.gameObject, _circuitRoot.transform, false);
                    houseClone.name = $"RaceVillageHouse_{idx}";
                    DerbyArenaManager.StripCollidersAndScripts(houseClone);

                    Vector3 lookDir = -new Vector3(pos.x, 0f, pos.z);
                    if (lookDir.sqrMagnitude < 0.01f) lookDir = Vector3.back;
                    houseClone.transform.localPosition = pos + Vector3.up * 0.75f;
                    houseClone.transform.localRotation = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
                    houseClone.transform.localScale = tpl.lossyScale * 0.85f;
                }

                // Flanking cheerful multi-puff cartoon trees on every grass island
                for (int t = -1; t <= 1; t += 2)
                {
                    Vector3 offset = (sc.x >= sc.z)
                        ? new Vector3(t * sc.x * 0.32f, 0.7f, 0f)
                        : new Vector3(0f, 0.7f, t * sc.z * 0.30f);
                    BuildCartoonTree(pos + offset, trunkMat, treeColors[(idx + (t > 0 ? 1 : 0)) % treeColors.Length], 1.05f);
                }

                // F-069: Seat retro glowing streetlamps firmly ON each scenic grass island (never floating in the sea!)
                Vector3 lampBase = pos + new Vector3(0f, 0.7f, sc.z * 0.24f);
                CreateVisualCylinder(_circuitRoot.transform, $"RaceLampPole_{idx}",
                    lampBase + Vector3.up * 2.6f, new Vector3(0.24f, 2.6f, 0.24f), poleMat);
                CreateVisualSphere(_circuitRoot.transform, $"RaceLampGlow_{idx}",
                    lampBase + Vector3.up * 5.2f, new Vector3(0.85f, 0.85f, 0.85f), lampGlowMat, castShadows: false);
            }
        }

        private void BuildCartoonTree(Vector3 basePos, Material trunkMat, Color crownColor, float scale)
        {
            Material crownMat = GetCachedSolidMat($"RaceTreeCrown_{crownColor.r:F2}_{crownColor.g:F2}", crownColor, 0.25f);
            Color hiCol = Color.Lerp(crownColor, new Color(0.92f, 0.97f, 0.36f, 1f), 0.35f);
            Material hiMat = GetCachedSolidMat($"RaceTreeHi_{hiCol.r:F2}_{hiCol.g:F2}", hiCol, 0.25f);

            CreateVisualCylinder(_circuitRoot.transform, "RaceTreeTrunk",
                basePos + Vector3.up * (1.2f * scale), new Vector3(0.45f * scale, 1.2f * scale, 0.45f * scale), trunkMat);
            CreateVisualSphere(_circuitRoot.transform, "RaceTreeCrownA",
                basePos + Vector3.up * (2.65f * scale), new Vector3(2.55f * scale, 2.05f * scale, 2.55f * scale), crownMat);
            CreateVisualSphere(_circuitRoot.transform, "RaceTreeCrownB",
                basePos + new Vector3(0.7f, 3.1f, -0.45f) * scale, new Vector3(1.75f * scale, 1.55f * scale, 1.75f * scale), hiMat);
        }

        private void ConfigureRaceCamera()
        {
            GameObject targetObj = GameObject.FindGameObjectWithTag("CameraObjective");
            if (targetObj != null)
            {
                _cameraTarget = targetObj.transform;
                CameraNavFollowScript nav = targetObj.GetComponent<CameraNavFollowScript>();
                if (nav != null) nav.enabled = false;

                RaceCircuitEngine.ComputeStartingGridPose(0, _activeRaceMapType, out Vector3 startFocus, out _);
                _currentCameraFocus = new Vector3(startFocus.x, 1.0f, startFocus.z);
                _cameraTarget.position = _currentCameraFocus;
                _cameraTarget.rotation = Quaternion.identity;
            }

            _mainCam = Camera.main;
            if (IsCustomRaceBuildPhaseActive && _creativeRaceController != null)
            {
                DerbyCameraRigTarget buildRig = _creativeRaceController.GetBuildCameraRig();
                _currentCameraFocus = buildRig.FocusPoint;
                _currentCameraOffset = buildRig.CameraOffset;
                _currentFov = buildRig.TargetFov;
                if (_cameraTarget != null) _cameraTarget.position = _currentCameraFocus;
            }
            else
            {
                _currentCameraOffset = new Vector3(0f, 30f, -23f);
                _currentFov = 58f;
            }
            if (_mainCam != null)
            {
                _cameraFollow = _mainCam.GetComponent<CameraFollow>();
                if (_cameraFollow != null)
                {
                    _cameraFollow.SetPosOffset(_currentCameraOffset);
                    _cameraFollow.SetRotOffset(new Vector3(0f, -1.2f, 0f));
                    _cameraFollow.SetMaxLerpSpeed(6.8f);
                }

                _mainCam.fieldOfView = _currentFov;
                if (_mainCam.farClipPlane < 650f) _mainCam.farClipPlane = 650f;
                _mainCam.transform.position = _currentCameraFocus + _currentCameraOffset;
                _mainCam.transform.LookAt(_currentCameraFocus);
            }
        }

        private void PositionCarsOnStartingGrid()
        {
            if (_playersManager == null || _playersManager.players == null || _playersManager.players.Length == 0) return;

            var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
            bool isOnline = onlineNet != null && onlineNet.IsOnlineSessionActive;
            bool useExplicitSlots = isOnline || _playersManager.HasExplicitLocalSlotLayout;

            if (useExplicitSlots)
            {
                bool[] activeMask = new bool[4];
                int limit = Mathf.Min(4, _playersManager.players.Length);
                for (int i = 0; i < limit; i++)
                    activeMask[i] = _playersManager.IsSlotActiveForCurrentSession(i);
                _tracker.RegisterActiveSlots(activeMask);
            }
            else
            {
                int count = Mathf.Clamp(_playersManager.numOfPlayers, 1, _playersManager.players.Length);
                _tracker.RegisterActiveCars(count);
            }

            int gridIdx = 0;
            int loopEnd = useExplicitSlots ? Mathf.Min(4, _playersManager.players.Length) : Mathf.Clamp(_playersManager.numOfPlayers, 1, _playersManager.players.Length);
            for (int i = 0; i < loopEnd; i++)
            {
                if (useExplicitSlots && !_playersManager.IsSlotActiveForCurrentSession(i)) continue;
                Transform car = _playersManager.GetPlayer(i);
                if (car == null) continue;

                RaceCircuitEngine.ComputeStartingGridPose(gridIdx++, _activeRaceMapType, out Vector3 spawnPos, out Quaternion spawnRot);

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
            PositionCarsOnStartingGrid();
        }

        public bool HasRaceMatchStarted()
        {
            if (IsCustomRaceBuildPhaseActive)
                return false;
            if (MotorBrawl.Visuals.SceneUIBeautifier.IsBlockingArenaModalOpen())
                return false;
            if (_playersManager == null || _playersManager.players == null)
                return false;

            bool foundAny = false;
            int limit = Mathf.Min(4, _playersManager.players.Length);
            for (int i = 0; i < limit; i++)
            {
                Transform car = _playersManager.GetPlayer(i);
                if (car == null || !car.gameObject.activeInHierarchy) continue;
                PlayerVehicleScript pv = GetCachedVehicle(i, car);
                if (pv == null) continue;
                foundAny = true;
                if (pv.raceStarted && pv.timerStartRace <= 0f)
                    return true;
            }
            return !foundAny;
        }

        public GameObject SpawnCreativeRaceBoxAt(Vector3 worldPos)
        {
            int netId = ++_nextNetBoxId;
            GameObject box = CreateRaceBoxAt(worldPos, netId, out _);
            var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
            if (onlineNet != null && onlineNet.IsHost)
            {
                onlineNet.RecordAndBroadcastWorldObject(new OnlineWorldObjectPacket
                {
                    Action = OnlineWorldObjectAction.SpawnDerbyBox,
                    NetId = netId,
                    Position = worldPos,
                    Rotation = Quaternion.identity
                });
            }
            return box;
        }

        private void InitItemBoxStations()
        {
            _boxStationPositions = RaceCircuitEngine.ComputeItemBoxPositions(_activeRaceMapType);
            int n = _boxStationPositions.Length;
            _stationBoxes = new GameObject[n];
            _stationBoxScripts = new BoxModifierScript[n];
            _stationNetIds = new int[n];
            _stationRespawnTimers = new float[n];

            bool isOnlineClient = MotorBrawl.Online.OnlineMultiplayerManager.Instance != null
                && MotorBrawl.Online.OnlineMultiplayerManager.Instance.IsClientOnly;
            if (isOnlineClient) return;

            for (int i = 0; i < n; i++)
                SpawnBoxAtStation(i);
        }

        private void SpawnBoxAtStation(int stationIdx)
        {
            if (_boxStationPositions == null || stationIdx < 0 || stationIdx >= _boxStationPositions.Length) return;

            Vector3 pos = _boxStationPositions[stationIdx];
            int netId = ++_nextNetBoxId;
            GameObject box = CreateRaceBoxAt(pos, netId, out BoxModifierScript bms);

            _stationBoxes[stationIdx] = box;
            _stationBoxScripts[stationIdx] = bms;
            _stationNetIds[stationIdx] = netId;
            _stationRespawnTimers[stationIdx] = 0f;

            var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
            if (onlineNet != null && onlineNet.IsHost)
            {
                onlineNet.RecordAndBroadcastWorldObject(new OnlineWorldObjectPacket
                {
                    Action = OnlineWorldObjectAction.SpawnDerbyBox,
                    NetId = netId,
                    Position = pos,
                    Rotation = Quaternion.identity
                });
            }
        }

        private GameObject CreateRaceBoxAt(Vector3 pos, int netId, out BoxModifierScript bms)
        {
            GameObject box;
            if (_boxPrefab != null)
            {
                box = Instantiate(_boxPrefab, pos, Quaternion.identity, _circuitRoot != null ? _circuitRoot.transform : null);
            }
            else
            {
                box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.name = "RaceModifierBox";
                box.transform.SetParent(_circuitRoot != null ? _circuitRoot.transform : null, false);
                box.transform.position = pos;
                box.transform.localScale = Vector3.one * 1.4f;
                Collider col = box.GetComponent<Collider>();
                if (col != null) col.isTrigger = true;
                box.AddComponent<BoxModifierScript>();
            }

            bms = box.GetComponentInChildren<BoxModifierScript>(true);
            if (bms != null) bms.NetworkBoxId = netId;

            TotalSpawnedBoxes++;
            return box;
        }

        private GameObject CreateRaceBoxAt(Vector3 pos, int netId)
        {
            return CreateRaceBoxAt(pos, netId, out _);
        }

        /// <summary>
        /// Mirrors Host's item box spawn/removal packets on Online Clients in Race Mode.
        /// </summary>
        public void ApplyNetworkWorldObject(OnlineWorldObjectPacket pkt)
        {
            if (pkt.Action == OnlineWorldObjectAction.CreativeCellUpdate)
            {
                if (_creativeRaceController != null)
                    _creativeRaceController.ApplyNetworkSpotUpdate(pkt.NetId);
            }
            else if (pkt.Action == OnlineWorldObjectAction.CreativePhaseState)
            {
                if (_creativeRaceController != null)
                    _creativeRaceController.ApplyNetworkPhaseState(pkt.SubType, pkt.ExtraFloat);
            }
            else if (pkt.Action == OnlineWorldObjectAction.SpawnDerbyBox)
            {
                if (_clientNetBoxes.ContainsKey(pkt.NetId) && _clientNetBoxes[pkt.NetId] != null) return;
                GameObject box = CreateRaceBoxAt(pkt.Position, pkt.NetId);
                _clientNetBoxes[pkt.NetId] = box;
            }
            else if (pkt.Action == OnlineWorldObjectAction.RemoveDerbyBox)
            {
                if (_clientNetBoxes.TryGetValue(pkt.NetId, out GameObject boxObj))
                {
                    _clientNetBoxes.Remove(pkt.NetId);
                    if (boxObj != null)
                    {
                        BoxModifierScript bms = boxObj.GetComponentInChildren<BoxModifierScript>(true);
                        if (bms != null) bms.TriggerNetworkPickup();
                        else Destroy(boxObj);
                    }
                }
            }
        }

        public void FillHostProgressSnapshot(ushort[] targetScores)
        {
            if (targetScores == null) return;
            int len = Mathf.Min(targetScores.Length, 4);
            for (int i = 0; i < len; i++)
                targetScores[i] = _tracker.GetEncodedProgress(i);
        }

        public void ApplyNetworkProgressSnapshot(ushort[] encodedScores)
        {
            if (encodedScores == null) return;
            int len = Mathf.Min(encodedScores.Length, 4);
            for (int i = 0; i < len; i++)
            {
                int prevLaps = _tracker.GetCompletedLaps(i);
                _tracker.ApplyEncodedProgress(i, encodedScores[i]);
                int newLaps = _tracker.GetCompletedLaps(i);

                // Mirror celebratory lap pop banner & fanfare SFX on Online Clients when any racer completes a lap!
                if (newLaps > prevLaps && newLaps < RaceCircuitEngine.TotalLaps)
                {
                    bool isFinal = newLaps == RaceCircuitEngine.TotalLaps - 1;
                    if (isFinal) _finalLapFeverActive = true;
                    string banner = isFinal
                        ? $"P{i + 1}: {LocalizationManager.Get("race.final_lap_fever", "FINAL LAP FEVER!!")}"
                        : $"P{i + 1}: LAP {newLaps + 1} / {RaceCircuitEngine.TotalLaps}!";
                    Color col = isFinal
                        ? CartoonUITheme.HotCrimson
                        : CartoonUITheme.SunGold;
                    ShowLapPopBanner(banner, col);
                    if (AudioManager.Instance != null)
                        AudioManager.Instance.Play_SFX("CountdownNumbers_SFX", isFinal ? 1.40f : 1.25f);
                }
            }
        }

        public float GetCatchUpSpeedMultiplier(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _slotCatchUpMultipliers.Length) return 1f;
            return _slotCatchUpMultipliers[slotIndex];
        }

        private void UpdateCatchUpMultipliers(List<RaceCarStanding> standings)
        {
            int aliveCount = 0;
            for (int i = 0; i < standings.Count; i++)
                if (standings[i].Alive) aliveCount++;

            for (int i = 0; i < _slotCatchUpMultipliers.Length; i++)
                _slotCatchUpMultipliers[i] = 1f;

            int aliveRank = 0;
            for (int i = 0; i < standings.Count; i++)
            {
                RaceCarStanding s = standings[i];
                if (!s.Alive || s.SlotIndex < 0 || s.SlotIndex >= _slotCatchUpMultipliers.Length) continue;
                aliveRank++;
                _slotCatchUpMultipliers[s.SlotIndex] = RaceCircuitEngine.GetRankCatchUpSpeedMultiplier(aliveRank, aliveCount);
            }
        }

        private PlayerVehicleScript GetCachedVehicle(int slot, Transform car)
        {
            if (slot < 0 || slot >= _cachedVehicles.Length || car == null) return null;
            PlayerVehicleScript pv = _cachedVehicles[slot];
            if (pv == null || pv.transform != car)
            {
                pv = car.GetComponent<PlayerVehicleScript>();
                _cachedVehicles[slot] = pv;
            }
            return pv;
        }

        private void Update()
        {
            if (!_carsPositioned && _playersManager != null)
                PositionCarsOnStartingGrid();

            float dt = Time.deltaTime;
            bool isOnlineClient = MotorBrawl.Online.OnlineMultiplayerManager.Instance != null
                && MotorBrawl.Online.OnlineMultiplayerManager.Instance.IsClientOnly;

            UpdateDynamicRaceCamera(dt, isOnlineClient);

            bool inCreativeBuild = IsCustomRaceBuildPhaseActive;
            if (!isOnlineClient && !inCreativeBuild)
            {
                UpdateItemBoxStations(dt);
                UpdateRaceProgressAndWinCondition();
            }

            List<RaceCarStanding> standings = _tracker.GetRankedStandings();
            UpdateCatchUpMultipliers(standings);
            UpdateRaceHud(standings);
        }

        private void UpdateItemBoxStations(float dt)
        {
            if (_stationBoxes == null) return;
            var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
            bool isHost = onlineNet != null && onlineNet.IsHost;

            for (int i = 0; i < _stationBoxes.Length; i++)
            {
                GameObject box = _stationBoxes[i];
                BoxModifierScript bms = _stationBoxScripts != null && i < _stationBoxScripts.Length ? _stationBoxScripts[i] : null;
                bool boxWasConsumed = (box == null && _stationNetIds[i] > 0)
                    || (box != null && bms == null);

                if (boxWasConsumed)
                {
                    if (box != null) Destroy(box);
                    _stationBoxes[i] = null;
                    if (_stationBoxScripts != null && i < _stationBoxScripts.Length)
                        _stationBoxScripts[i] = null;
                    _stationRespawnTimers[i] = RaceCircuitEngine.RaceItemBoxRespawnSeconds;

                    int deadNetId = _stationNetIds[i];
                    _stationNetIds[i] = 0;
                    if (isHost && deadNetId > 0)
                    {
                        onlineNet.RecordAndBroadcastWorldObject(new OnlineWorldObjectPacket
                        {
                            Action = OnlineWorldObjectAction.RemoveDerbyBox,
                            NetId = deadNetId,
                            Position = _boxStationPositions[i],
                            Rotation = Quaternion.identity
                        });
                    }
                }
                else if (box == null)
                {
                    _stationRespawnTimers[i] -= dt;
                    if (_stationRespawnTimers[i] <= 0f)
                        SpawnBoxAtStation(i);
                }
            }
        }

        private void UpdateRaceProgressAndWinCondition()
        {
            if (_playersManager == null || _playersManager.players == null || _playersManager.players.Length == 0 || _winnerDeclared) return;

            // F-141: Scan all 4 slots so non-contiguous Online slots (e.g. P1 + P3 after P2 left) are always tracked!
            int count = Mathf.Min(4, _playersManager.players.Length);
            for (int i = 0; i < count; i++)
            {
                Transform car = _playersManager.GetPlayer(i);
                if (car == null)
                {
                    _tracker.MarkEliminated(i);
                    continue;
                }

                PlayerVehicleScript pv = GetCachedVehicle(i, car);
                bool alive = car.parent != null && car.parent.gameObject.activeSelf && (pv == null || pv.lifes > 0);
                bool completedLap = _tracker.UpdateCar(i, car.position, alive);

                if (completedLap)
                {
                    int doneLaps = _tracker.GetCompletedLaps(i);
                    if (doneLaps < RaceCircuitEngine.TotalLaps)
                    {
                        bool isFinal = doneLaps == RaceCircuitEngine.TotalLaps - 1;
                        if (isFinal) _finalLapFeverActive = true;
                        string banner = isFinal
                            ? $"P{i + 1}: {LocalizationManager.Get("race.final_lap_fever", "FINAL LAP FEVER!!")}"
                            : $"P{i + 1}: LAP {doneLaps + 1} / {RaceCircuitEngine.TotalLaps}!";
                        Color col = isFinal
                            ? CartoonUITheme.HotCrimson
                            : CartoonUITheme.SunGold;
                        ShowLapPopBanner(banner, col);
                        if (AudioManager.Instance != null)
                            AudioManager.Instance.Play_SFX("CountdownNumbers_SFX", isFinal ? 1.40f : 1.25f);
                    }
                }
            }

            if (_tracker.TryGetWinner(out int winnerSlot, out bool wonByRace))
            {
                _winnerDeclared = true;
                if (_roundManager == null) _roundManager = FindObjectOfType<RoundManager>();
                if (_roundManager != null && !_roundManager.roundFinished)
                {
                    string headline = wonByRace
                        ? $"PLAYER {winnerSlot + 1} WINS THE RACE!"
                        : $"PLAYER {winnerSlot + 1} WINS BY KO!";
                    _roundManager.FinishRoundWithWinner(winnerSlot, headline);
                }
            }
        }

        private void UpdateDynamicRaceCamera(float dt, bool isOnlineClient)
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

            _allCarPosBuffer.Clear();
            _humanCarPosBuffer.Clear();
            if (_playersManager != null && _playersManager.players != null)
            {
                int limit = Mathf.Min(4, _playersManager.players.Length);
                for (int i = 0; i < limit; i++)
                {
                    Transform p = _playersManager.GetPlayer(i);
                    if (p == null) continue;
                    if (p.parent != null && !p.parent.gameObject.activeSelf) continue;
                    if (!p.gameObject.activeInHierarchy) continue;

                    // F-160: Ignore cars plunging deep off the cliff (y < -2.2f) so falling cars don't jerk the Race camera zoom out and back!
                    if (p.position.y < -2.2f) continue;

                    _allCarPosBuffer.Add(p.position);
                    // F-141: On Online Clients, PlayerVehicleScript.iaEnabled is false for ALL cars (including bots).
                    // Use LobbyState.Slots[i].Occupied so Client camera zoom matches Host's human-only framing!
                    bool isHumanCar;
                    if (isOnlineClient && MotorBrawl.Online.OnlineMultiplayerManager.Instance != null
                        && MotorBrawl.Online.OnlineMultiplayerManager.Instance.LobbyState != null
                        && i < MotorBrawl.Online.OnlineMultiplayerManager.Instance.LobbyState.Slots.Length)
                    {
                        isHumanCar = MotorBrawl.Online.OnlineMultiplayerManager.Instance.LobbyState.Slots[i].Occupied;
                    }
                    else
                    {
                        PlayerVehicleScript pv = GetCachedVehicle(i, p);
                        isHumanCar = pv != null && !pv.iaEnabled;
                    }
                    if (isHumanCar)
                        _humanCarPosBuffer.Add(p.position);
                }
            }

            // Fallback if every active car fell off simultaneously: include all active positions so camera never snaps to default.
            if (_allCarPosBuffer.Count == 0 && _playersManager != null && _playersManager.players != null)
            {
                int limit = Mathf.Min(4, _playersManager.players.Length);
                for (int i = 0; i < limit; i++)
                {
                    Transform p = _playersManager.GetPlayer(i);
                    if (p != null && (p.parent == null || p.parent.gameObject.activeSelf) && p.gameObject.activeInHierarchy)
                        _allCarPosBuffer.Add(p.position);
                }
            }

            DerbyCameraRigTarget rig = (IsCustomRaceBuildPhaseActive && _creativeRaceController != null)
                ? _creativeRaceController.GetBuildCameraRig()
                : RaceCircuitEngine.ComputeRaceCameraRig(_allCarPosBuffer, _humanCarPosBuffer);

            float focusSmooth = 1f - Mathf.Exp(-5.2f * dt);
            float zoomSmooth = 1f - Mathf.Exp(-3.8f * dt);
            _currentCameraFocus = Vector3.Lerp(_currentCameraFocus, rig.FocusPoint, focusSmooth);
            _currentCameraOffset = Vector3.Lerp(_currentCameraOffset, rig.CameraOffset, zoomSmooth);
            _currentFov = Mathf.Lerp(_currentFov, rig.TargetFov, zoomSmooth);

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
                _cameraFollow.SetPosOffset(_currentCameraOffset);

            if (_mainCam != null)
                _mainCam.fieldOfView = _currentFov;
        }

        /// <summary>
        /// Picks a safe checkpoint centerline respawn position and forward track rotation for a car that fell off.
        /// </summary>
        public void PickSafeRaceRespawnPose(Transform car, out Vector3 respawnPos, out Quaternion respawnRot)
        {
            int slot = 0;
            if (car != null)
            {
                PlayerVehicleScript pv = car.GetComponent<PlayerVehicleScript>();
                if (pv != null) slot = pv.playerNum;
            }

            RaceCheckpoint cp = _tracker.GetRespawnCheckpoint(slot);
            respawnRot = Quaternion.LookRotation(cp.Forward, Vector3.up);

            // Slight per-slot lateral offset so simultaneous falls don't stack on the exact same pixel
            float[] offsets = { -2.2f, 2.2f, -1.0f, 1.0f };
            float lat = offsets[Mathf.Abs(slot) % offsets.Length];
            respawnPos = cp.Position + cp.Right * lat + Vector3.up * 1.35f;
        }

        public Vector3 PickSafeRaceRespawnPosition(Transform car)
        {
            PickSafeRaceRespawnPose(car, out Vector3 pos, out _);
            return pos;
        }

        private int CountActiveBoxes()
        {
            bool isOnlineClient = MotorBrawl.Online.OnlineMultiplayerManager.Instance != null
                && MotorBrawl.Online.OnlineMultiplayerManager.Instance.IsClientOnly;
            if (isOnlineClient)
            {
                int c = 0;
                foreach (var kv in _clientNetBoxes)
                    if (kv.Value != null) c++;
                return c;
            }

            if (_stationBoxes == null) return 0;
            int count = 0;
            for (int i = 0; i < _stationBoxes.Length; i++)
                if (_stationBoxes[i] != null) count++;
            return count;
        }

        private void BuildRaceHud()
        {
            _hudCanvasObj = new GameObject("RaceHudCanvas");
            Canvas canvas = _hudCanvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 55;

            CanvasScaler scaler = _hudCanvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // Top-center compact comic strip: LAP X / 3 + 4 standings badges
            _hudTopPanel = new GameObject("RaceTopBar", typeof(RectTransform));
            _hudTopPanel.transform.SetParent(_hudCanvasObj.transform, false);
            RectTransform barRt = _hudTopPanel.GetComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0.5f, 1f);
            barRt.anchorMax = new Vector2(0.5f, 1f);
            barRt.pivot = new Vector2(0.5f, 1f);
            barRt.anchoredPosition = new Vector2(0f, -14f);
            barRt.sizeDelta = new Vector2(640f, 94f);

            // F-069: Crisp opaque NavyPanel comic box with SunGold border (eliminates olive-brown alpha+Outline bleed!)
            Image barBg = _hudTopPanel.AddComponent<Image>();
            barBg.raycastTarget = false;
            CartoonUITheme.StyleComicBox(barBg, CartoonUITheme.NavyPanel, pill: false, shadowOffsetY: -6f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);

            // F-105 / F-113: Bold retro cursed arcade lap counter headline
            _lapText = CreateHudText(_hudTopPanel.transform, "LapHeadline", "LAP 1 / 3",
                new Vector2(-190f, 14f), new Vector2(236f, 44f), 32f, CartoonUITheme.SunGold, TextAlignmentOptions.MidlineLeft);
            TMP_FontAsset glitchLapFont = CartoonUITheme.GetCursedDisplayFont();
            if (glitchLapFont != null) { _lapText.font = glitchLapFont; _lapText.fontStyle = FontStyles.Normal; }

            // Dual win-condition subtitle
            _subtitleText = CreateHudText(_hudTopPanel.transform, "RaceGoalHint", "3 LAPS OR KO ALL!",
                new Vector2(115f, 16f), new Vector2(360f, 34f), 22f, new Color(0.86f, 0.98f, 0.90f, 1f), TextAlignmentOptions.MidlineRight);
            _subtitleText.fontStyle = FontStyles.Bold | FontStyles.Italic;

            // 4 persistent per-player standing pills that smoothly slide to their target rank slot (F-090: ZERO flicker!)
            for (int slot = 0; slot < 4; slot++)
            {
                GameObject pill = new GameObject($"StandingPill_{slot}", typeof(RectTransform));
                pill.transform.SetParent(_hudTopPanel.transform, false);
                RectTransform prt = pill.GetComponent<RectTransform>();
                prt.anchorMin = new Vector2(0.5f, 0.5f);
                prt.anchorMax = new Vector2(0.5f, 0.5f);
                float initX = -225f + slot * 150f;
                prt.anchoredPosition = new Vector2(initX, -24f);
                prt.sizeDelta = new Vector2(138f, 32f);

                Image pBg = pill.AddComponent<Image>();
                pBg.sprite = CartoonUITheme.CompactBarFillSprite;
                pBg.type = Image.Type.Sliced;
                pBg.color = ResolvePlayerCarColor(slot);
                pBg.raycastTarget = false;

                TMP_Text pTxt = CreateHudText(pill.transform, "Txt", $"{slot + 1}ST  P{slot + 1}",
                    Vector2.zero, new Vector2(134f, 30f), 19.5f, Color.white, TextAlignmentOptions.Center);
                pTxt.fontStyle = FontStyles.Bold | FontStyles.Italic;

                _slotPillRects[slot] = prt;
                _slotPillBgs[slot] = pBg;
                _slotPillTexts[slot] = pTxt;
                _slotPillTargetX[slot] = initX;
                _standingBgs[slot] = pBg;
                _standingTexts[slot] = pTxt;
            }

            // Celebratory Lap Pop Banner with CanvasGroup fade-in & fade-out (F-091!)
            GameObject popObj = new GameObject("RaceLapPopBanner", typeof(RectTransform));
            popObj.transform.SetParent(_hudCanvasObj.transform, false);
            _lapPopBanner = popObj.GetComponent<RectTransform>();
            _lapPopCanvasGroup = popObj.AddComponent<CanvasGroup>();
            _lapPopCanvasGroup.alpha = 0f;
            _lapPopBanner.anchorMin = new Vector2(0.5f, 1f);
            _lapPopBanner.anchorMax = new Vector2(0.5f, 1f);
            _lapPopBanner.pivot = new Vector2(0.5f, 0.5f);
            _lapPopBanner.anchoredPosition = new Vector2(0f, -148f);
            _lapPopBanner.sizeDelta = new Vector2(440f, 58f);

            _lapPopBg = popObj.AddComponent<Image>();
            _lapPopBg.color = CartoonUITheme.SunGold;
            _lapPopBg.raycastTarget = false;
            Outline popOut = popObj.AddComponent<Outline>();
            popOut.effectColor = CartoonUITheme.InkNavy;
            popOut.effectDistance = new Vector2(3f, -3f);

            _lapPopText = CreateHudText(popObj.transform, "PopText", "LAP 2 / 3!",
                Vector2.zero, new Vector2(420f, 52f), 32f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center);
            popObj.SetActive(false);
        }

        /// <summary>
        /// F-271: Zero-allocation check whether racer slotIdx is drafting in the slipstream behind any active rival.
        /// </summary>
        public bool IsCarDraftingRival(int slotIdx, Vector3 myPos, Vector3 myForward)
        {
            if (_playersManager == null || _playersManager.players == null) return false;
            int n = Mathf.Min(4, _playersManager.players.Length);
            for (int i = 0; i < n; i++)
            {
                if (i == slotIdx) continue;
                Transform other = _playersManager.GetPlayer(i);
                if (other == null || !other.gameObject.activeInHierarchy) continue;
                if (RaceCircuitEngine.IsCarInSlipstream(myPos, myForward, other.position))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// F-271: Snappy arcade action callout toast (Drift Turbo, Slipstream, Airtime, Pinball Boost)
        /// that never clobbers important Lap / Final Lap Fever banners!
        /// </summary>
        public void ShowActionCallout(int slotIdx, string text, Color accentColor)
        {
            if (_lapPopBanner == null || _lapPopText == null || _lapPopBg == null) return;
            if (_lapPopTimer > 1.0f) return; // Don't overwrite an active Lap / Final Lap banner
            if (Time.unscaledTime - _calloutLastTime < 0.45f) return;
            _calloutLastTime = Time.unscaledTime;

            _lapPopText.text = $"P{slotIdx + 1}  {text}";
            _lapPopBg.color = accentColor;
            bool bright = (accentColor.r * 0.299f + accentColor.g * 0.587f + accentColor.b * 0.114f) > 0.62f;
            _lapPopText.color = bright ? CartoonUITheme.InkNavy : Color.white;
            _lapPopTimer = 1.15f;
            if (_lapPopCanvasGroup != null) _lapPopCanvasGroup.alpha = 0f;
            _lapPopBanner.gameObject.SetActive(true);
        }

        private void ShowLapPopBanner(string text, Color bgColor)
        {
            if (_lapPopBanner == null || _lapPopText == null || _lapPopBg == null) return;
            _lapPopText.text = text;
            _lapPopBg.color = bgColor;
            _lapPopText.color = (bgColor == CartoonUITheme.SunGold) ? CartoonUITheme.InkNavy : Color.white;
            _lapPopTimer = 2.15f;
            if (_lapPopCanvasGroup != null) _lapPopCanvasGroup.alpha = 0f;
            _lapPopBanner.gameObject.SetActive(true);
        }

        private Color ResolvePlayerCarColor(int slotIdx)
        {
            int idx = Mathf.Clamp(slotIdx, 0, 3);
            if (_slotColorResolved[idx])
                return _cachedSlotColors[idx];

            Color resolved = SlotBadgeColors[idx];
            bool foundMaterial = false;
            if (_playersManager != null)
            {
                Transform car = _playersManager.GetPlayer(idx);
                if (car != null)
                {
                    string matName = null;
                    VehicleTriggerAndCollisionEvents ev = car.GetComponent<VehicleTriggerAndCollisionEvents>();
                    if (ev != null && ev.DefaultMaterial != null && !string.IsNullOrEmpty(ev.DefaultMaterial.name))
                    {
                        matName = ev.DefaultMaterial.name;
                    }
                    else if (car.childCount > 0 && car.GetChild(0).childCount > 0)
                    {
                        MeshRenderer mr = car.GetChild(0).GetChild(0).GetComponent<MeshRenderer>();
                        if (mr != null && mr.sharedMaterial != null && !string.IsNullOrEmpty(mr.sharedMaterial.name))
                            matName = mr.sharedMaterial.name;
                    }

                    if (!string.IsNullOrEmpty(matName))
                    {
                        int colorIdx = MotorBrawl.Online.OnlineCarColorUtility.ResolveColorIndex(matName);
                        resolved = MotorBrawl.Online.OnlineCarColorUtility.GetSwatchColor(colorIdx);
                        foundMaterial = true;
                    }
                }
            }

            if (foundMaterial)
            {
                _cachedSlotColors[idx] = resolved;
                _slotColorResolved[idx] = true;
            }
            return resolved;
        }

        private void UpdateRaceHud(List<RaceCarStanding> standings)
        {
            if (_hudTopPanel == null) return;

            // Refresh car colors periodically so Online synced car colors update on Clients seamlessly
            _colorRefreshTimer -= Time.unscaledDeltaTime;
            if (_colorRefreshTimer <= 0f)
            {
                _colorRefreshTimer = 0.45f;
                for (int c = 0; c < _slotColorResolved.Length; c++)
                    _slotColorResolved[c] = false;
            }

            if ((_finishMenu == null || _tutorialWindow == null || _pauseMenuSet == null) && Time.unscaledTime >= _nextModalLookupTime)
            {
                _nextModalLookupTime = Time.unscaledTime + 0.75f;
                if (_finishMenu == null) _finishMenu = FindObjectOfType<FinishRoundMenu>(true);
                if (_tutorialWindow == null)
                {
                    _tutorialWindow = FindObjectOfType<TutorialWindow>(true);
                    if (_tutorialWindow != null) _tutorialImage = _tutorialWindow.GetComponent<Image>();
                }
                if (_pauseMenuSet == null)
                {
                    InGameMenu igm = FindObjectOfType<InGameMenu>(true);
                    if (igm != null)
                    {
                        Transform ms = igm.transform.Find("MenuSet");
                        if (ms != null) _pauseMenuSet = ms.gameObject;
                    }
                }
            }

            bool hideForVictory = _finishMenu != null && _finishMenu.gameObject.activeInHierarchy;
            bool hideForTutorial = _tutorialWindow != null && _tutorialImage != null && _tutorialImage.enabled && _tutorialWindow.gameObject.activeInHierarchy;
            bool hideForPause = _pauseMenuSet != null && _pauseMenuSet.activeInHierarchy;
            bool shouldHide = hideForVictory || hideForTutorial || hideForPause || IsCustomRaceBuildPhaseActive;
            if (_hudTopPanel.activeSelf == shouldHide)
                _hudTopPanel.SetActive(!shouldHide);

            if (shouldHide)
            {
                if (_lapPopBanner != null && _lapPopBanner.gameObject.activeSelf)
                    _lapPopBanner.gameObject.SetActive(false);
                return;
            }

            // Display leader's lap (or P1/local player's lap if alive!)
            int displayLap = 1;
            int localSlot = 0;
            var net = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
            if (net != null && net.IsOnlineSessionActive && net.LocalSlotIndex >= 0)
                localSlot = net.LocalSlotIndex;

            if (_tracker.IsCarAlive(localSlot))
                displayLap = _tracker.GetDisplayLap(localSlot);
            else if (standings.Count > 0)
                displayLap = Mathf.Clamp(standings[0].CompletedLaps + 1, 1, RaceCircuitEngine.TotalLaps);

            if (_lapText != null && _lastHudDisplayLap != displayLap)
            {
                _lastHudDisplayLap = displayLap;
                _lapText.text = $"LAP {displayLap} / {RaceCircuitEngine.TotalLaps}";
            }

            for (int k = 0; k < 4; k++) _seenSlotBuffer[k] = false;
            float dtUnscaled = Mathf.Clamp(Time.unscaledDeltaTime, 0.0001f, 0.08f);
            if (_standingsSmoother == null)
                _standingsSmoother = new RaceCircuitEngine.RaceStandingsHudSmoother();

            // F-165: Serialize Race HUD position swaps so every swap finishes its full smooth glide + settle hold
            // before another position swap can start, and close side-by-side traffic never causes epileptic flicker!
            RaceCircuitEngine.StandingsHudUpdateResult hudResult = _standingsSmoother.Update(standings, dtUnscaled);
            IReadOnlyList<RaceCarStanding> displayStandings = _standingsSmoother.DisplayedStandings;

            int totalShown = Mathf.Clamp(displayStandings.Count, 1, 4);
            float startX = -((totalShown - 1) * 150f) * 0.5f;
            bool isTransitioning = _standingsSmoother.IsTransitioning;
            float transU = _standingsSmoother.TransitionProgress01;
            float easedU = transU * transU * (3f - 2f * transU);
            float arcWave = Mathf.Sin(transU * Mathf.PI);

            for (int rankIdx = 0; rankIdx < displayStandings.Count && rankIdx < 4; rankIdx++)
            {
                RaceCarStanding s = displayStandings[rankIdx];
                int slotIdx = Mathf.Clamp(s.SlotIndex, 0, 3);
                _seenSlotBuffer[slotIdx] = true;

                RectTransform prt = _slotPillRects[slotIdx];
                Image pBg = _slotPillBgs[slotIdx];
                TMP_Text pTxt = _slotPillTexts[slotIdx];
                if (prt == null || pBg == null || pTxt == null) continue;

                if (!prt.gameObject.activeSelf) prt.gameObject.SetActive(true);

                // Keep rank-ordered views synced for tests & external readers
                _standingBgs[rankIdx] = pBg;
                _standingTexts[rankIdx] = pTxt;

                Color badgeCol = s.Alive ? ResolvePlayerCarColor(slotIdx) : new Color(0.28f, 0.30f, 0.36f, 0.85f);
                pBg.color = badgeCol;
                bool brightBg = s.Alive && (badgeCol.r * 0.299f + badgeCol.g * 0.587f + badgeCol.b * 0.114f) > 0.65f;
                pTxt.color = brightBg ? CartoonUITheme.InkNavy : Color.white;

                string nextStanding = s.Alive
                    ? $"{StandingsOrdinals[Mathf.Clamp(s.Rank - 1, 0, 3)]} P{slotIdx + 1} L{Mathf.Clamp(s.CompletedLaps + 1, 1, RaceCircuitEngine.TotalLaps)}"
                    : $"KO   P{slotIdx + 1}";
                if (_lastHudStandings[slotIdx] != nextStanding)
                {
                    _lastHudStandings[slotIdx] = nextStanding;
                    pTxt.text = nextStanding;
                }

                float targetX = startX + rankIdx * 150f;
                _slotPillTargetX[slotIdx] = targetX;

                if (hudResult == RaceCircuitEngine.StandingsHudUpdateResult.Initialized || !_slotPillInitialized[slotIdx])
                {
                    _slotPillInitialized[slotIdx] = true;
                    _slotPillStartX[slotIdx] = targetX;
                    _slotPillStartY[slotIdx] = -24f;
                    _slotPillArcSign[slotIdx] = 0f;
                    _slotOvertakePop[slotIdx] = 0f;
                    _slotLastRank[slotIdx] = rankIdx;
                    prt.anchoredPosition = new Vector2(targetX, -24f);
                    prt.localScale = Vector3.one;
                    continue;
                }

                if (hudResult == RaceCircuitEngine.StandingsHudUpdateResult.Swapped)
                {
                    Vector2 curPos = prt.anchoredPosition;
                    _slotPillStartX[slotIdx] = curPos.x;
                    _slotPillStartY[slotIdx] = curPos.y;

                    int prevRank = _standingsSmoother.GetPreviousRank(slotIdx);
                    if (prevRank >= 0 && rankIdx < prevRank)
                    {
                        _slotPillArcSign[slotIdx] = 1f;
                        _slotOvertakePop[slotIdx] = 1f;
                        prt.SetAsLastSibling();
                    }
                    else if (prevRank >= 0 && rankIdx > prevRank)
                    {
                        _slotPillArcSign[slotIdx] = -0.65f;
                        _slotOvertakePop[slotIdx] = 0f;
                    }
                    else
                    {
                        _slotPillArcSign[slotIdx] = 0f;
                        _slotOvertakePop[slotIdx] = 0f;
                    }
                    _slotLastRank[slotIdx] = rankIdx;
                }

                if (isTransitioning)
                {
                    float nextX = Mathf.Lerp(_slotPillStartX[slotIdx], targetX, easedU);
                    float baseY = Mathf.Lerp(_slotPillStartY[slotIdx], -24f, easedU);
                    float nextY = baseY + arcWave * 8.5f * _slotPillArcSign[slotIdx];
                    prt.anchoredPosition = new Vector2(nextX, nextY);
                }
                else
                {
                    prt.anchoredPosition = new Vector2(targetX, -24f);
                    _slotPillStartX[slotIdx] = targetX;
                    _slotPillStartY[slotIdx] = -24f;
                    _slotPillArcSign[slotIdx] = 0f;
                }

                if (_slotOvertakePop[slotIdx] > 0f)
                {
                    _slotOvertakePop[slotIdx] = Mathf.Max(0f, _slotOvertakePop[slotIdx] - (dtUnscaled / RaceCircuitEngine.StandingsSwapTransitionDuration));
                    float popScale = 1f + Mathf.Sin(_slotOvertakePop[slotIdx] * Mathf.PI) * 0.13f;
                    prt.localScale = Vector3.one * popScale;
                }
                else
                {
                    prt.localScale = Vector3.one;
                }
            }

            for (int slot = 0; slot < 4; slot++)
            {
                if (!_seenSlotBuffer[slot] && _slotPillRects[slot] != null && _slotPillRects[slot].gameObject.activeSelf)
                    _slotPillRects[slot].gameObject.SetActive(false);
            }

            // F-091: Smooth fade-in, elastic bounce, and gentle fade-out for RaceLapPopBanner!
            if (_lapPopBanner != null && _lapPopBanner.gameObject.activeSelf)
            {
                _lapPopTimer -= dtUnscaled;
                if (_lapPopTimer <= 0f)
                {
                    if (_lapPopCanvasGroup != null) _lapPopCanvasGroup.alpha = 0f;
                    _lapPopBanner.gameObject.SetActive(false);
                }
                else
                {
                    float elapsed = 2.15f - _lapPopTimer;
                    float fadeIn = Mathf.Clamp01(elapsed / 0.22f);
                    float fadeOut = Mathf.Clamp01(_lapPopTimer / 0.42f);
                    if (_lapPopCanvasGroup != null)
                        _lapPopCanvasGroup.alpha = Mathf.Min(fadeIn, fadeOut);

                    float pop = elapsed < 0.35f
                        ? Mathf.Lerp(0.84f, 1.0f, fadeIn) + Mathf.Sin((elapsed / 0.35f) * Mathf.PI) * 0.16f
                        : 1f;
                    _lapPopBanner.localScale = Vector3.one * pop;
                    float slideY = -148f + (1f - fadeIn) * 18f - (1f - fadeOut) * 14f;
                    _lapPopBanner.anchoredPosition = new Vector2(0f, slideY);
                }
            }
        }

        private static TMP_Text CreateHudText(Transform parent, string name, string text, Vector2 pos, Vector2 size,
            float fontSize, Color color, TextAlignmentOptions align)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform));
            obj.transform.SetParent(parent, false);
            RectTransform rt = obj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            tmp.enableWordWrapping = false;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = Mathf.Max(11f, fontSize * 0.65f);
            tmp.fontSizeMax = fontSize;
            LocalizationUIBridge.MarkDirty();
            return tmp;
        }

        private void CreateVisualBox(Transform parent, string objName, Vector3 localPos, Vector3 localScale, Material mat, bool castShadows = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = objName;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void CreateVisualCylinder(Transform parent, string objName, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = objName;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private void CreateVisualSphere(Transform parent, string objName, Vector3 localPos, Vector3 localScale, Material mat, bool castShadows = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = objName;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private Material GetCachedSolidMat(string key, Color color, float smoothness = 0.35f, bool unlit = false)
        {
            if (_cachedMats.TryGetValue(key, out Material existing) && existing != null)
                return existing;

            Shader s = unlit
                ? (Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"))
                : (Shader.Find("MotorBrawl/URP/CarToonOutline") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            Material m = new Material(s);
            m.color = color;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_OutlinePixels")) m.SetFloat("_OutlinePixels", 2.0f);
            if (m.HasProperty("_OutlineWidth")) m.SetFloat("_OutlineWidth", 0.018f);
            if (m.HasProperty("_OutlineColor")) m.SetColor("_OutlineColor", CartoonUITheme.InkNavy);
            if (m.HasProperty("_PsxCrushScale")) m.SetFloat("_PsxCrushScale", 0f);
            if (m.HasProperty("_PsxGrimeStrength")) m.SetFloat("_PsxGrimeStrength", 0.04f);
            _ownedAssets.Add(m);
            _cachedMats[key] = m;
            return m;
        }

        private Material CreateStylizedGrassMaterial()
        {
            if (_cachedMats.TryGetValue("RaceStylizedGrass", out Material existing) && existing != null)
                return existing;

            Shader s = Shader.Find("MotorBrawl/URP/StylizedGrass")
                ?? Shader.Find("MotorBrawl/URP/WorldToonCel")
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard");
            Material m = new Material(s);
            m.color = new Color(0.40f, 0.78f, 0.28f, 1f);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            _ownedAssets.Add(m);
            _cachedMats["RaceStylizedGrass"] = m;
            return m;
        }

        private Material CreateTexturedRoadMaterial(Texture2D tex)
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

        private static Texture2D BuildCircuitTarmacTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 8;

            Color32[] pixels = new Color32[size * size];
            Color asphaltBase = new Color(0.26f, 0.30f, 0.40f, 1f);
            Color asphaltGrain = new Color(0.30f, 0.34f, 0.45f, 1f);
            Color edgeCream = new Color(0.98f, 0.96f, 0.90f, 1f);
            Color centerDash = new Color(0.96f, 0.84f, 0.38f, 1f);
            Color edgeInk = new Color(0.12f, 0.14f, 0.22f, 1f);

            for (int y = 0; y < size; y++)
            {
                float v = (float)y / size;
                bool isDash = (v < 0.45f);
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float grain = Mathf.Sin(u * 62f + v * 48f) * Mathf.Cos(u * 37f - v * 51f) * 0.5f + 0.5f;
                    Color c = Color.Lerp(asphaltBase, asphaltGrain, grain * 0.42f);

                    // Crisp ink cliff rim + cream-white edge lines + golden dashed racing centerline
                    if (u < 0.02f || u > 0.98f)
                        c = edgeInk;
                    else if ((u >= 0.055f && u <= 0.080f) || (u >= 0.920f && u <= 0.945f))
                        c = edgeCream;
                    else if (isDash && u >= 0.486f && u <= 0.514f)
                        c = centerDash;

                    pixels[y * size + x] = c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(true, false);
            return tex;
        }

        private static Texture2D BuildCheckerboardTexture(int width, int height, int cols, int rows)
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, true);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 8;

            Color32 white = new Color32(252, 248, 236, 255);
            Color32 black = new Color32(26, 30, 44, 255);
            Color32[] pixels = new Color32[width * height];

            for (int y = 0; y < height; y++)
            {
                int r = (y * rows) / height;
                for (int x = 0; x < width; x++)
                {
                    int c = (x * cols) / width;
                    pixels[y * width + x] = ((r + c) & 1) == 0 ? white : black;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(true, false);
            return tex;
        }
    }
}
