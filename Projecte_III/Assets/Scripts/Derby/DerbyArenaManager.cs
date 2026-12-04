using System.Collections.Generic;
using System.Reflection;
using MotorBrawl.Core;
using MotorBrawl.Visuals;
using UnityEngine;

namespace MotorBrawl.Derby
{
    /// <summary>
    /// Transforms ProceduralMapSceneTest into a floating circular Derby Arena (F-009)
    /// compatible with Deathmatch, Hot Potato, Crown Rush, Smart CPU AI, and Online Multiplayer.
    /// Periodically spawns pickup modifier boxes and dynamic arena obstacles while players
    /// ram each other off the open 360-degree cliff rim!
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

        private readonly Vector3 _arenaCenter = Vector3.zero;
        private readonly float _arenaRadius = DerbyArenaEngine.DefaultArenaRadius;

        private GameObject _arenaRoot;
        private PlayersManager _playersManager;
        private MapWarningObstacle _warningSystem;
        private System.Random _rng;

        private GameObject _boxPrefab;
        private GameObject _explosiveBarrelPrefab;
        private GameObject _mobileBarrelPrefab;
        private GameObject _puddlePrefab;

        private readonly List<GameObject> _activeBoxes = new List<GameObject>();
        private readonly List<DerbyTimedObstacle> _activeObstacles = new List<DerbyTimedObstacle>();
        private readonly List<Object> _ownedAssets = new List<Object>();

        private float _boxSpawnTimer = 1.0f;
        private float _obstacleSpawnTimer = 2.6f;
        private int _obstacleCycleIndex;
        private bool _carsPositioned;

        private struct DerbyTimedObstacle
        {
            public GameObject Obj;
            public float ExpireTime;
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
            _rng = new System.Random(20261204);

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
            ConfigureDerbyCamera();
            PositionCarsInDerbyRing();

            // Spawn 2 starter pickup boxes immediately so players can rush the center right away
            SpawnModifierBox();
            SpawnModifierBox();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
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

            // Also ensure no stray RoadData tiles or road InvisibleWalls remain active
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

            // 1. Main circular solid platform (48-segment cylinder, top face at y=0, tagged "Road" for car wheels & decals)
            GameObject deck = new GameObject("DerbyArenaDeck");
            deck.transform.SetParent(_arenaRoot.transform, false);
            deck.tag = "Road";

            Mesh deckMesh = CreateCylinderMesh(_arenaRadius, 2.6f, 48);
            _ownedAssets.Add(deckMesh);

            MeshFilter deckMf = deck.AddComponent<MeshFilter>();
            deckMf.sharedMesh = deckMesh;

            MeshRenderer deckMr = deck.AddComponent<MeshRenderer>();
            Material deckMat = CreateDerbySurfaceMaterial();
            deckMr.sharedMaterial = deckMat;

            MeshCollider deckCol = deck.AddComponent<MeshCollider>();
            deckCol.sharedMesh = deckMesh;
            deckCol.convex = true;

            // 2. Stylized circular arena surface overlay (hazard crimson-gold danger rim + center SunGold medallion)
            GameObject overlay = new GameObject("DerbyArenaSurfaceOverlay");
            overlay.transform.SetParent(_arenaRoot.transform, false);
            overlay.transform.localPosition = new Vector3(0f, 0.035f, 0f);

            Mesh discMesh = CreateFlatDiscMesh(_arenaRadius + 0.05f, 64);
            _ownedAssets.Add(discMesh);
            overlay.AddComponent<MeshFilter>().sharedMesh = discMesh;

            MeshRenderer ovMr = overlay.AddComponent<MeshRenderer>();
            Texture2D arenaTex = BuildDerbyArenaTexture(512);
            _ownedAssets.Add(arenaTex);
            Material ovMat = CreateUnlitOrLitTexturedMaterial(arenaTex);
            ovMr.sharedMaterial = ovMat;

            // 3. Chunky underside steel-navy stadium hull (visual depth beneath the floating ring)
            GameObject hull = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            hull.name = "DerbyArenaUnderHull";
            Destroy(hull.GetComponent<Collider>());
            hull.transform.SetParent(_arenaRoot.transform, false);
            hull.transform.localPosition = new Vector3(0f, -2.2f, 0f);
            hull.transform.localScale = new Vector3(_arenaRadius * 1.72f, 1.5f, _arenaRadius * 1.72f);
            hull.GetComponent<MeshRenderer>().sharedMaterial = CreateSolidMaterial(CartoonUITheme.NavyPanel, 0.25f);

            // 4. Eight floating outer stadium beacons outside the drop-off edge (pure decoration, zero collision!)
            Material pylonBodyMat = CreateSolidMaterial(CartoonUITheme.NavyPanelMid, 0.35f);
            Material pylonGlowGold = CreateSolidMaterial(CartoonUITheme.SunGold, 0.7f, unlit: true);
            Material pylonGlowBlue = CreateSolidMaterial(CartoonUITheme.ArcadeBlue, 0.7f, unlit: true);

            const int pylonCount = 8;
            float pylonRingR = _arenaRadius + 7.5f;
            for (int i = 0; i < pylonCount; i++)
            {
                float rad = (i * 360f / pylonCount) * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(Mathf.Cos(rad) * pylonRingR, -2.5f, Mathf.Sin(rad) * pylonRingR);

                GameObject pylon = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pylon.name = $"DerbyStadiumPylon_{i}";
                Destroy(pylon.GetComponent<Collider>());
                pylon.transform.SetParent(_arenaRoot.transform, false);
                pylon.transform.localPosition = pos;
                pylon.transform.localScale = new Vector3(2.2f, 5.5f, 2.2f);
                pylon.GetComponent<MeshRenderer>().sharedMaterial = pylonBodyMat;

                GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                cap.name = $"PylonBeacon_{i}";
                Destroy(cap.GetComponent<Collider>());
                cap.transform.SetParent(pylon.transform, false);
                cap.transform.localPosition = new Vector3(0f, 1.05f, 0f);
                cap.transform.localScale = new Vector3(1.15f, 0.45f, 1.15f);
                cap.GetComponent<MeshRenderer>().sharedMaterial = (i % 2 == 0) ? pylonGlowGold : pylonGlowBlue;
            }
        }

        private void ConfigureDerbyCamera()
        {
            GameObject targetObj = GameObject.FindGameObjectWithTag("CameraObjective");
            if (targetObj != null)
            {
                CameraNavFollowScript nav = targetObj.GetComponent<CameraNavFollowScript>();
                if (nav != null) nav.enabled = false;
                targetObj.transform.position = _arenaCenter + new Vector3(0f, 1.0f, 0f);
                targetObj.transform.rotation = Quaternion.identity;
            }

            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                CameraFollow follow = mainCam.GetComponent<CameraFollow>();
                if (follow != null)
                {
                    var flags = BindingFlags.NonPublic | BindingFlags.Instance;
                    follow.GetType().GetField("posOffset", flags)?.SetValue(follow, new Vector3(0f, 34f, -29f));
                    follow.GetType().GetField("rotOffset", flags)?.SetValue(follow, new Vector3(0f, -1.5f, 0f));
                    follow.GetType().GetField("maxLerpSpeed", flags)?.SetValue(follow, 6f);
                }

                mainCam.transform.position = _arenaCenter + new Vector3(0f, 35f, -29f);
                mainCam.transform.LookAt(_arenaCenter);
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

            // Keep CameraObjective pinned cleanly to center of circular Derby Arena
            GameObject targetObj = GameObject.FindGameObjectWithTag("CameraObjective");
            if (targetObj != null && (targetObj.transform.position - new Vector3(0f, 1f, 0f)).sqrMagnitude > 0.01f)
            {
                targetObj.transform.position = _arenaCenter + new Vector3(0f, 1f, 0f);
                targetObj.transform.rotation = Quaternion.identity;
            }

            // On online clients, Host drives authoritative spawning & physics
            bool isOnlineClient = MotorBrawl.Online.OnlineMultiplayerManager.Instance != null
                && MotorBrawl.Online.OnlineMultiplayerManager.Instance.IsClientOnly;

            CleanupLists();

            if (!isOnlineClient)
            {
                float dt = Time.deltaTime;
                _boxSpawnTimer -= dt;
                if (_boxSpawnTimer <= 0f)
                {
                    _boxSpawnTimer = DerbyArenaEngine.BoxSpawnInterval;
                    if (_activeBoxes.Count < DerbyArenaEngine.MaxActiveBoxes)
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
            Vector3 spawnPos = FindOpenDerbySpot(2.5f, DerbyArenaEngine.SafeInteriorSpawnRadius, 1.35f, 3.8f);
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
            int choice = (_obstacleCycleIndex++) % 4;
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
                // Spawn rolling barrel near one side aimed across the center of the arena
                float edgeAngle = (float)(_rng.NextDouble() * Mathf.PI * 2.0);
                Vector3 edgePos = new Vector3(Mathf.Cos(edgeAngle) * (_arenaRadius * 0.72f), 1.3f, Mathf.Sin(edgeAngle) * (_arenaRadius * 0.72f));
                Quaternion inwardRot = DerbyArenaEngine.ComputeInwardFacingRotation(edgePos, _arenaCenter);
                spawned = Instantiate(_mobileBarrelPrefab, edgePos, inwardRot, _arenaRoot != null ? _arenaRoot.transform : null);
                spawnPos = edgePos;
                warnLabel = "BARREL!";
                warnColor = CartoonUITheme.HotOrange;
            }
            else if (choice == 2 && _puddlePrefab != null)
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
                _activeObstacles.Add(new DerbyTimedObstacle { Obj = spawned, ExpireTime = Time.time + 15f });
                SpawnedObstaclesCount++;

                if (_warningSystem != null)
                {
                    float uiX = Mathf.Clamp((spawnPos.x / _arenaRadius) * 440f, -420f, 420f);
                    _warningSystem.InstantiateWarning(new Vector3(uiX, 430f, 0f), 1.4f, warnLabel, warnColor);
                }
            }

            return spawned;
        }

        private GameObject CreateBumperPillar(Vector3 basePos)
        {
            GameObject root = new GameObject("DerbyBumperPillar");
            root.transform.SetParent(_arenaRoot != null ? _arenaRoot.transform : null, false);
            root.transform.position = basePos;

            GameObject core = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            core.name = "BumperCore";
            Destroy(core.GetComponent<Collider>());
            core.transform.SetParent(root.transform, false);
            core.transform.localPosition = new Vector3(0f, 1.15f, 0f);
            core.transform.localScale = new Vector3(2.2f, 1.15f, 2.2f);
            core.GetComponent<MeshRenderer>().sharedMaterial = CreateSolidMaterial(CartoonUITheme.HotOrange, 0.55f);

            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "BumperBounceRing";
            Destroy(ring.GetComponent<Collider>());
            ring.transform.SetParent(root.transform, false);
            ring.transform.localPosition = new Vector3(0f, 1.25f, 0f);
            ring.transform.localScale = new Vector3(2.75f, 0.28f, 2.75f);
            ring.GetComponent<MeshRenderer>().sharedMaterial = CreateSolidMaterial(CartoonUITheme.SunGold, 0.75f, unlit: true);

            CapsuleCollider col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 1.15f, 0f);
            col.radius = 1.4f;
            col.height = 2.4f;

            root.AddComponent<DerbyBumperBehaviour>();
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

        private Material CreateDerbySurfaceMaterial()
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material m = new Material(s);
            Color col = new Color(0.20f, 0.23f, 0.30f, 1f);
            m.color = col;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.18f);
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

        private Material CreateUnlitOrLitTexturedMaterial(Texture2D tex)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Standard");
            Material m = new Material(s);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.22f);
            _ownedAssets.Add(m);
            return m;
        }

        private static Texture2D BuildDerbyArenaTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            Color32[] pixels = new Color32[size * size];
            Color asphalt = new Color(0.22f, 0.25f, 0.33f, 1f);
            Color asphaltLight = new Color(0.26f, 0.30f, 0.39f, 1f);
            Color innerRingCol = new Color(0.16f, 0.19f, 0.27f, 1f);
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
                    float angle = Mathf.Atan2(ny, nx); // -pi..pi

                    Color c = asphalt;

                    // Subtle radial stadium panels
                    int sector = Mathf.FloorToInt(((angle + Mathf.PI) / (2f * Mathf.PI)) * 16f);
                    if ((sector & 1) == 0)
                        c = Color.Lerp(asphalt, asphaltLight, 0.45f);

                    // Outer dark border rim
                    if (r > 0.965f)
                    {
                        c = ink;
                    }
                    // Bold crimson/gold hazard danger zone around the drop-off edge
                    else if (r >= warnStart)
                    {
                        int stripe = Mathf.FloorToInt(((angle + Mathf.PI) / (2f * Mathf.PI)) * 32f);
                        c = (stripe & 1) == 0 ? dangerRed : dangerGold;
                        if (r < warnStart + 0.018f)
                            c = ink;
                    }
                    // Mid-arena crisp dashed lane ring
                    else if (Mathf.Abs(r - 0.55f) < 0.012f)
                    {
                        int dash = Mathf.FloorToInt(((angle + Mathf.PI) / (2f * Mathf.PI)) * 48f);
                        if ((dash & 1) == 0)
                            c = Color.Lerp(c, cream, 0.65f);
                    }
                    // Center brawling bullring medallion
                    else if (r <= 0.21f)
                    {
                        if (r > 0.192f) c = ink;
                        else if (r > 0.155f) c = dangerGold;
                        else if (r > 0.140f) c = ink;
                        else c = innerRingCol;
                    }

                    // Crisp subtle center cross lines outside medallion
                    if (r > 0.21f && r < warnStart - 0.02f)
                    {
                        if (Mathf.Abs(nx) < 0.008f || Mathf.Abs(ny) < 0.008f)
                            c = Color.Lerp(c, cream, 0.22f);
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
                // Top cap (facing +Y)
                tris.Add(topCenter);
                tris.Add(topStart + i + 1);
                tris.Add(topStart + i);

                // Bottom cap (facing -Y)
                tris.Add(botCenter);
                tris.Add(botStart + i);
                tris.Add(botStart + i + 1);

                // Side wall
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
    /// Cartoon spring bumper obstacle inside Derby Arena that launches colliding cars outward with punchy bounce feedback.
    /// </summary>
    public class DerbyBumperBehaviour : MonoBehaviour
    {
        private float _popTimer;

        private void OnCollisionEnter(Collision collision)
        {
            if (collision == null || collision.rigidbody == null) return;
            Vector3 pushDir = collision.transform.position - transform.position;
            pushDir.y = 0f;
            if (pushDir.sqrMagnitude < 0.001f) pushDir = Vector3.forward;
            pushDir.Normalize();

            collision.rigidbody.AddForce(pushDir * 17f + Vector3.up * 2.5f, ForceMode.VelocityChange);
            _popTimer = 0.25f;

            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("HitCar_SFX", 1.35f);
        }

        private void Update()
        {
            if (_popTimer > 0f)
            {
                _popTimer = Mathf.Max(0f, _popTimer - Time.deltaTime);
                float bump = 1f + Mathf.Sin((_popTimer / 0.25f) * Mathf.PI) * 0.28f;
                transform.localScale = new Vector3(bump, 1f / Mathf.Sqrt(bump), bump);
            }
            else if (transform.localScale != Vector3.one)
            {
                transform.localScale = Vector3.one;
            }
        }
    }
}
