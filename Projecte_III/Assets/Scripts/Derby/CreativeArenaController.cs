using System;
using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MotorBrawl.Derby
{
    /// <summary>
    /// F-246: Live runtime Falling Platform tile placed inside the Creative Sandbox Arena.
    /// Stays solid during Build Phase and 3-2-1 countdown, then cycles Warning -> Drop -> Rise during combat!
    /// </summary>
    public sealed class CreativeFallingTileBehaviour : MonoBehaviour
    {
        public float PhaseOffset;
        public Collider DeckCollider;
        public Renderer RimRenderer;
        public Material IdleMat;
        public Material WarnMat;
        public Material DangerMat;
        public Vector3 BaseLocalPos;

        private const float CycleSeconds = 9.0f;
        private const float WarnStart = 4.2f;
        private const float DropStart = 6.2f;
        private const float RiseStart = 8.0f;
        private float _clock;

        private void Start()
        {
            _clock = PhaseOffset % CycleSeconds;
        }

        private void Update()
        {
            if (DerbyArenaManager.Instance == null || !DerbyArenaManager.Instance.HasDerbyMatchStarted())
            {
                transform.localPosition = BaseLocalPos;
                transform.localRotation = Quaternion.identity;
                if (DeckCollider != null && !DeckCollider.enabled) DeckCollider.enabled = true;
                if (RimRenderer != null && IdleMat != null) RimRenderer.sharedMaterial = IdleMat;
                return;
            }

            _clock = (_clock + Time.deltaTime) % CycleSeconds;

            if (_clock < WarnStart)
            {
                transform.localPosition = BaseLocalPos;
                transform.localRotation = Quaternion.identity;
                if (DeckCollider != null) DeckCollider.enabled = true;
                if (RimRenderer != null && IdleMat != null) RimRenderer.sharedMaterial = IdleMat;
            }
            else if (_clock < DropStart)
            {
                float t = (_clock - WarnStart) / (DropStart - WarnStart);
                float shake = (0.08f + t * 0.16f);
                float freq = 34f + t * 22f;
                transform.localPosition = BaseLocalPos + new Vector3(
                    Mathf.Sin(_clock * freq) * shake,
                    Mathf.Cos(_clock * freq * 1.3f) * shake * 0.45f,
                    Mathf.Cos(_clock * freq * 0.9f) * shake);
                transform.localRotation = Quaternion.Euler(
                    Mathf.Sin(_clock * freq) * (2.5f + t * 4f), 0f, Mathf.Cos(_clock * freq) * (2.5f + t * 4f));
                if (DeckCollider != null) DeckCollider.enabled = true;
                if (RimRenderer != null)
                    RimRenderer.sharedMaterial = ((int)(_clock * 10f) % 2 == 0) ? WarnMat : DangerMat;
            }
            else if (_clock < RiseStart)
            {
                float t = Mathf.Clamp01((_clock - DropStart) / 0.55f);
                float dropY = -16f * t * t;
                transform.localPosition = BaseLocalPos + new Vector3(0f, dropY, 0f);
                transform.localRotation = Quaternion.Euler(14f * t, 0f, -10f * t);
                if (DeckCollider != null) DeckCollider.enabled = t < 0.18f;
                if (RimRenderer != null && DangerMat != null) RimRenderer.sharedMaterial = DangerMat;
            }
            else
            {
                float t = Mathf.Clamp01((_clock - RiseStart) / (CycleSeconds - RiseStart));
                float ease = 1f - Mathf.Pow(1f - t, 3f);
                transform.localPosition = BaseLocalPos + new Vector3(0f, Mathf.Lerp(-16f, 0f, ease), 0f);
                transform.localRotation = Quaternion.Euler(Mathf.Lerp(14f, 0f, ease), 0f, Mathf.Lerp(-10f, 0f, ease));
                if (DeckCollider != null) DeckCollider.enabled = ease > 0.72f;
                if (RimRenderer != null && IdleMat != null) RimRenderer.sharedMaterial = IdleMat;
            }
        }
    }

    /// <summary>
    /// F-246: Directional Neon Turbo Launch Strip placed by players in the Creative Sandbox Arena.
    /// Launches cars swiftly along the player's chosen rotated arrow direction!
    /// </summary>
    public sealed class CreativeTurboPadBehaviour : MonoBehaviour
    {
        public float BoostSpeed = 23.5f;
        private readonly Dictionary<int, float> _cooldowns = new Dictionary<int, float>();

        private void OnTriggerEnter(Collider other) => TryBoost(other);
        private void OnTriggerStay(Collider other) => TryBoost(other);

        private void TryBoost(Collider other)
        {
            if (other == null) return;
            if (DerbyArenaManager.Instance == null || !DerbyArenaManager.Instance.HasDerbyMatchStarted()) return;
            PlayerVehicleScript car = other.GetComponentInParent<PlayerVehicleScript>();
            if (car == null || car.vehicleRB == null || car.vehicleRB.isKinematic || !car.raceStarted) return;

            int id = car.GetInstanceID();
            float now = Time.time;
            if (_cooldowns.TryGetValue(id, out float nextAllowed) && now < nextAllowed) return;
            _cooldowns[id] = now + 0.75f;

            Vector3 dir = transform.forward;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
            dir.Normalize();

            car.vehicleRB.velocity = new Vector3(dir.x * BoostSpeed, Mathf.Max(car.vehicleRB.velocity.y, 1.0f), dir.z * BoostSpeed);
            DerbyArenaManager.SpawnDerbySparkBurst(car.transform.position + Vector3.up * 0.6f, CartoonUITheme.ArcadeBlue, CartoonUITheme.SunGold, 16, 12f);
            DerbyArenaManager.TriggerCameraShake(0.32f, 0.14f);
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Boost_SFX", 1.18f);
        }
    }

    /// <summary>
    /// F-246: Sculpted 3D Porcelain Flushing Toilet Trap ("VÀTER TRAMPA") placed by players!
    /// Swirls water, pulls its golden chrome flush lever, erupts a huge cartoon water splash fountain,
    /// plays synthesized flush/splash audio, and launches nearby cars spinning skyward!
    /// </summary>
    public sealed class CreativeToiletTrapBehaviour : MonoBehaviour
    {
        public Transform WaterDisc;
        public Transform FlushLeverPivot;
        public AudioSource AudioSrc;
        public AudioClip SplashClip;
        public AudioClip FlushClip;

        private const float TriggerRadius = 3.15f;
        private float _flushAnimTimer;
        private float _waterAngle;
        private readonly Dictionary<int, float> _cooldowns = new Dictionary<int, float>();

        private void Update()
        {
            float dt = Time.deltaTime;
            bool flushing = _flushAnimTimer > 0f;
            if (flushing)
                _flushAnimTimer = Mathf.Max(0f, _flushAnimTimer - dt);

            _waterAngle = (_waterAngle + (flushing ? 540f : 42f) * dt) % 360f;
            if (WaterDisc != null)
                WaterDisc.localRotation = Quaternion.Euler(0f, _waterAngle, 0f);

            if (FlushLeverPivot != null)
            {
                float targetAngle = flushing ? 44f * Mathf.Sin(Mathf.Clamp01(_flushAnimTimer / 1.1f) * Mathf.PI) : 0f;
                FlushLeverPivot.localRotation = Quaternion.Euler(0f, 0f, -targetAngle);
            }

            if (DerbyArenaManager.Instance == null || !DerbyArenaManager.Instance.HasDerbyMatchStarted())
                return;

            var cars = FindObjectsOfType<PlayerVehicleScript>();
            float now = Time.time;
            for (int i = 0; i < cars.Length; i++)
            {
                PlayerVehicleScript car = cars[i];
                if (car == null || !car.gameObject.activeInHierarchy || car.vehicleRB == null || car.vehicleRB.isKinematic)
                    continue;
                Vector3 d = car.transform.position - transform.position;
                d.y = 0f;
                if (d.magnitude > TriggerRadius || car.transform.position.y > 4.2f) continue;

                int id = car.GetInstanceID();
                if (_cooldowns.TryGetValue(id, out float nextAllowed) && now < nextAllowed) continue;
                _cooldowns[id] = now + 1.55f;

                Vector3 pushDir = d.sqrMagnitude > 0.04f ? d.normalized : transform.forward;
                car.vehicleRB.velocity = new Vector3(pushDir.x * 17.5f, 15.8f, pushDir.z * 17.5f);
                car.vehicleRB.angularVelocity += new Vector3(0f, 11.5f, 0f);
                car.ApplyDerbyKnockbackStun(0.38f);

                _flushAnimTimer = 1.15f;
                ToiletArenaBuilder.SpawnWaterSplashBurst(transform.position + Vector3.up * 1.4f, 44, 15f, 0.92f);
                DerbyArenaManager.TriggerCameraShake(0.65f, 0.24f);

                if (AudioSrc != null)
                {
                    float vol = Mathf.Clamp(PlayerPrefs.GetFloat("SFX_Volume", 0.88f), 0.2f, 1.0f);
                    if (SplashClip != null) AudioSrc.PlayOneShot(SplashClip, vol * 0.9f);
                    if (FlushClip != null) AudioSrc.PlayOneShot(FlushClip, vol * 0.8f);
                }
            }
        }
    }

    /// <summary>
    /// F-246: Respawning Item Box & TNT Barrel station placed on a player-built Creative Arena tile!
    /// </summary>
    public sealed class CreativeRespawnStationBehaviour : MonoBehaviour
    {
        public GameObject Prefab;
        public float RespawnInterval = 6.5f;
        public float SpawnYOffset = 1.35f;
        public bool IsItemBox;

        private GameObject _activeInstance;
        private float _respawnTimer;
        private bool _spawnedInitial;

        private void Update()
        {
            if (DerbyArenaManager.Instance == null || !DerbyArenaManager.Instance.HasDerbyMatchStarted())
                return;

            bool isOnlineClient = MotorBrawl.Online.OnlineMultiplayerManager.Instance != null
                && MotorBrawl.Online.OnlineMultiplayerManager.Instance.IsClientOnly;
            if (isOnlineClient && IsItemBox)
                return; // Host spawns authoritative boxes via DerbyArenaManager

            if (_activeInstance != null)
            {
                if (IsItemBox && _activeInstance.GetComponentInChildren<BoxModifierScript>(true) == null)
                {
                    Destroy(_activeInstance);
                    _activeInstance = null;
                    _respawnTimer = RespawnInterval;
                }
                return;
            }

            if (!_spawnedInitial)
            {
                _spawnedInitial = true;
                SpawnNow();
                return;
            }

            _respawnTimer -= Time.deltaTime;
            if (_respawnTimer <= 0f)
            {
                _respawnTimer = RespawnInterval;
                SpawnNow();
            }
        }

        private void SpawnNow()
        {
            Vector3 pos = transform.position + Vector3.up * SpawnYOffset;
            if (IsItemBox && DerbyArenaManager.Instance != null)
            {
                _activeInstance = DerbyArenaManager.Instance.SpawnModifierBoxAt(pos);
            }
            else if (Prefab != null)
            {
                _activeInstance = Instantiate(Prefab, pos, Quaternion.identity, transform);
            }
        }
    }

    /// <summary>
    /// F-246: Full collaborative Creative Sandbox Arena ("ARENA CREATIVA") controller!
    /// - Runs a pre-match 45s (or instant all-Ready) collaborative Build Phase over a 7x7 sky-workshop grid.
    /// - Supports 1–4 simultaneous local players with Gamepads (each gets their own colored 3D cursor + hologram
    ///   ghost!), plus Keyboard + Mouse on P1, AND Online Host/Client live grid sync!
    /// - Seamlessly transitions straight into Deathmatch or Crown Rush on the exact arena players just constructed!
    /// - Registers 100% of generated Meshes, Texture2Ds, Materials & AudioClips into ownedAssets (0 leaks!).
    /// </summary>
    public sealed class CreativeArenaController : MonoBehaviour
    {
        public static CreativeArenaController Instance { get; private set; }
        public static bool IsBuildPhaseActiveStatic => Instance != null && Instance.IsBuildPhaseActive;

        public bool IsBuildPhaseActive { get; private set; }
        public float BuildTimeRemaining { get; private set; }
        public CreativeArenaEngine.CreativeArenaBlueprint Blueprint { get; private set; }
        public int ActiveBuilderCount => _builders.Count;

        private DerbyArenaManager _derbyManager;
        private GameObject _arenaRoot;
        private Vector3 _arenaCenter;
        private PlayersManager _playersManager;
        private TutorialWindow _tutorialWindow;
        private List<UnityEngine.Object> _ownedAssets;
        private Func<string, Color, float, bool, Material> _getSolidMat;
        private Func<Color, Material> _createTransparentMat;
        private Func<Texture2D, Material> _createTexturedMat;
        private Func<Vector3, string, float, GameObject> _createBumperPillar;
        private Func<Vector3, GameObject> _createJumpPad;
        private GameObject _explosiveBarrelPrefab;
        private GameObject _puddlePrefab;

        private readonly GameObject[] _cellRoots = new GameObject[CreativeArenaEngine.CellCount];
        private readonly float[] _cellPopTimers = new float[CreativeArenaEngine.CellCount];
        private GameObject _gridOverlayRoot;
        private GameObject _cursorsRoot;
        private AudioSource _sfxSource;
        private AudioClip _toiletSplashClip;
        private AudioClip _toiletFlushClip;
        private System.Random _rng;

        // Cached shared textures & materials for tiles (all registered in _ownedAssets)
        private Material _tarmacTileMat;
        private Material _iceTileMat;
        private Material _obsidianTileMat;
        private Material _fallingTileMat;
        private Material _fallingIdleRimMat;
        private Material _fallingWarnRimMat;
        private Material _fallingDangerRimMat;
        private Material _spawnPadBaseMat;
        private Material _geyserPlumeMat;

        // Simultaneous Multi-Player Builder Cursors (P1..P4)
        private sealed class BuilderCursorSlot
        {
            public int SlotIndex;
            public int DeviceId = -1; // -1 = keyboard/mouse or unassigned
            public bool AcceptKeyboardMouse;
            public int GridX;
            public int GridZ;
            public CreativePieceId SelectedPiece = CreativePieceId.SolidFloor;
            public byte RotationQuarter;
            public bool IsReady;
            public Color AccentColor;

            // Input edge & repeat state
            public int LastMoveX;
            public int LastMoveZ;
            public float NextRepeatTime;
            public bool PrevPlace;
            public bool PrevErase;
            public bool PrevRotate;
            public bool PrevLeft;
            public bool PrevRight;
            public bool PrevReady;
            public bool PrevRandom;
            public float DenyFlashTimer;

            // 3D visuals
            public GameObject CursorRoot;
            public GameObject GhostRoot;
            public CreativePieceId GhostBuiltPiece = (CreativePieceId)255;
            public Material CursorFrameMat;
            public Material GhostMat;
            public TextMeshPro CursorLabel;

            // HUD badge
            public Image StatusPillBg;
            public TextMeshProUGUI StatusPillText;
        }

        private readonly List<BuilderCursorSlot> _builders = new List<BuilderCursorSlot>(4);

        // Build Phase HUD
        private GameObject _hudCanvasObj;
        private TextMeshProUGUI _timerText;
        private Image _timerBg;
        private Image[] _paletteCardBgs;
        private Image[] _paletteBorders;
        private TextMeshProUGUI[] _paletteCursorTags;
        private TextMeshProUGUI _selectedPieceBannerText;
        private float _lastTickSecond = -1f;
        private bool _initialized;

        private static readonly Color[] SlotColors =
        {
            new Color(1.00f, 0.30f, 0.24f, 1f), // P1 Crimson-Red
            new Color(0.18f, 0.68f, 1.00f, 1f), // P2 Arcade Blue
            new Color(1.00f, 0.84f, 0.14f, 1f), // P3 Sun Gold
            new Color(0.16f, 0.86f, 0.48f, 1f)  // P4 Emerald
        };

        public void Initialize(
            DerbyArenaManager derbyManager,
            GameObject arenaRoot,
            Vector3 arenaCenter,
            PlayersManager playersManager,
            List<UnityEngine.Object> ownedAssets,
            Func<string, Color, float, bool, Material> getSolidMat,
            Func<Color, Material> createTransparentMat,
            Func<Texture2D, Material> createTexturedMat,
            Func<Vector3, string, float, GameObject> createBumperPillar,
            Func<Vector3, GameObject> createJumpPad,
            GameObject explosiveBarrelPrefab,
            GameObject puddlePrefab)
        {
            Instance = this;
            _derbyManager = derbyManager;
            _arenaRoot = arenaRoot;
            _arenaCenter = arenaCenter;
            _playersManager = playersManager;
            _ownedAssets = ownedAssets;
            _getSolidMat = getSolidMat;
            _createTransparentMat = createTransparentMat;
            _createTexturedMat = createTexturedMat;
            _createBumperPillar = createBumperPillar;
            _createJumpPad = createJumpPad;
            _explosiveBarrelPrefab = explosiveBarrelPrefab;
            _puddlePrefab = puddlePrefab;
            _rng = new System.Random(Environment.TickCount ^ 20270101);

            Blueprint = new CreativeArenaEngine.CreativeArenaBlueprint();
            BuildTimeRemaining = CreativeArenaEngine.DefaultBuildDuration;
            IsBuildPhaseActive = true;

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.loop = false;
            AudioManager.ConfigureExternalSfxSource(_sfxSource, 0.28f);

            _toiletSplashClip = ToiletArenaBuilder.SynthesizeWaterSplashClip();
            _toiletFlushClip = ToiletArenaBuilder.SynthesizeToiletFlushClip();
            _ownedAssets.Add(_toiletSplashClip);
            _ownedAssets.Add(_toiletFlushClip);

            PrepareTileMaterials();
            BuildSkyWorkshopSurroundings();
            BuildBlueprintGridOverlay();
            RebuildAllCellsVisuals();

            // Defer TutorialWindow cleanly so we jump STRAIGHT into the Creative Build Phase!
            _tutorialWindow = FindObjectOfType<TutorialWindow>(true);
            if (_tutorialWindow != null)
                _tutorialWindow.DeferForCreativeBuildPhase();

            InitBuilderCursors();
            BuildCreativeHud();
            FreezeCarsForBuildPhase(true);

            _initialized = true;
            BroadcastFullGridIfHost();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_hudCanvasObj != null) Destroy(_hudCanvasObj);
            if (_cursorsRoot != null) Destroy(_cursorsRoot);
        }

        public DerbyCameraRigTarget GetActiveCameraRig(IReadOnlyList<Vector3> activeCarPositions)
        {
            return IsBuildPhaseActive
                ? CreativeArenaEngine.ComputeBuildCameraRig(_arenaCenter)
                : CreativeArenaEngine.ComputeCombatCameraRig(activeCarPositions, _arenaCenter);
        }

        public bool IsPointOnIceTile(Vector3 worldPos)
        {
            return Blueprint != null && Blueprint.IsPointOnIce(worldPos, _arenaCenter);
        }

        public Vector3 PickSafeRespawnOrBoxSpot(Vector3? avoidPos = null, float y = 1.65f)
        {
            if (Blueprint == null) return _arenaCenter + Vector3.up * y;
            return Blueprint.PickSafeSolidPosition(_arenaCenter, _rng, avoidPos, y, allowFalling: false);
        }

        public Vector3 ComputeAiGoal(Vector3 carPos, Vector3? rivalPos, Vector3? boxPos, bool evadeThreat)
        {
            if (Blueprint == null) return _arenaCenter;
            return Blueprint.ComputeAiGoal(carPos, _arenaCenter, rivalPos, boxPos, evadeThreat);
        }

        // =========================================================================
        // PUBLIC PROGRAMMATIC API (for UI buttons, Online Sync & Automated Tests)
        // =========================================================================

        public bool PlacePieceAt(int x, int z, CreativePieceId piece, byte rotationQuarter, bool broadcast = true)
        {
            if (Blueprint == null) return false;
            bool isOnlineClient = MotorBrawl.Online.OnlineMultiplayerManager.Instance != null
                && MotorBrawl.Online.OnlineMultiplayerManager.Instance.IsClientOnly;

            if (isOnlineClient && broadcast)
            {
                // Ask Host to apply our edit authoritatively (and apply optimistically on client too!)
                int idx = CreativeArenaEngine.ToCellIndex(x, z);
                int packedReq = (idx & 0xFF) | (((int)piece & 0xFF) << 8) | ((rotationQuarter & 0x03) << 16) | (1 << 24);
                MotorBrawl.Online.OnlineMultiplayerManager.Instance.SendClientCreativeEdit(packedReq);
            }

            if (!Blueprint.TryPlacePiece(x, z, piece, rotationQuarter))
                return false;

            int cellIdx = CreativeArenaEngine.ToCellIndex(x, z);
            RebuildSingleCellVisual(cellIdx, withPop: true);
            if (broadcast && !isOnlineClient)
                BroadcastCellUpdateIfHost(cellIdx);
            return true;
        }

        public bool EraseCellAt(int x, int z, bool broadcast = true)
        {
            if (Blueprint == null) return false;
            bool isOnlineClient = MotorBrawl.Online.OnlineMultiplayerManager.Instance != null
                && MotorBrawl.Online.OnlineMultiplayerManager.Instance.IsClientOnly;

            if (isOnlineClient && broadcast)
            {
                int idx = CreativeArenaEngine.ToCellIndex(x, z);
                int packedReq = (idx & 0xFF) | (0 << 24); // bit 24 == 0 -> erase
                MotorBrawl.Online.OnlineMultiplayerManager.Instance.SendClientCreativeEdit(packedReq);
            }

            if (!Blueprint.TryEraseCell(x, z))
                return false;

            int cellIdx = CreativeArenaEngine.ToCellIndex(x, z);
            RebuildSingleCellVisual(cellIdx, withPop: true);
            if (broadcast && !isOnlineClient)
                BroadcastCellUpdateIfHost(cellIdx);
            return true;
        }

        public void ApplyRandomPresetNow()
        {
            if (!IsBuildPhaseActive || Blueprint == null) return;
            bool isOnlineClient = MotorBrawl.Online.OnlineMultiplayerManager.Instance != null
                && MotorBrawl.Online.OnlineMultiplayerManager.Instance.IsClientOnly;
            if (isOnlineClient) return;

            Blueprint.ApplyRandomChaosPreset(_rng);
            RebuildAllCellsVisuals();
            BroadcastFullGridIfHost();
            PlayPlaceSfx(1.22f);
        }

        public void ForceFinishBuildPhaseNow()
        {
            if (!IsBuildPhaseActive) return;
            FinishBuildPhase(broadcastIfHost: true);
        }

        public void ApplyNetworkCellUpdate(int packedCell)
        {
            if (Blueprint == null) return;
            CreativeCellData.UnpackWithCellIndex(packedCell, out int cellIdx, out CreativeCellData cell);
            Blueprint.SetCellDirect(cellIdx, cell);
            RebuildSingleCellVisual(cellIdx, withPop: IsBuildPhaseActive);
        }

        public void ApplyNetworkPhaseState(byte phaseSubType, float remainingSeconds)
        {
            if (phaseSubType == 0)
            {
                if (IsBuildPhaseActive)
                    BuildTimeRemaining = Mathf.Clamp(remainingSeconds, 0f, CreativeArenaEngine.DefaultBuildDuration);
            }
            else if (phaseSubType == 1 && IsBuildPhaseActive)
            {
                FinishBuildPhase(broadcastIfHost: false);
            }
        }

        public void HandleHostClientEditRequest(int packedReq)
        {
            if (!IsBuildPhaseActive || Blueprint == null) return;
            int cellIdx = Mathf.Clamp(packedReq & 0xFF, 0, CreativeArenaEngine.CellCount - 1);
            CreativeArenaEngine.FromCellIndex(cellIdx, out int x, out int z);
            bool isPlace = ((packedReq >> 24) & 1) != 0;
            if (isPlace)
            {
                byte pieceRaw = (byte)((packedReq >> 8) & 0xFF);
                byte rot = (byte)((packedReq >> 16) & 0x03);
                if (pieceRaw < CreativeArenaEngine.PieceCount)
                    PlacePieceAt(x, z, (CreativePieceId)pieceRaw, rot, broadcast: true);
            }
            else
            {
                EraseCellAt(x, z, broadcast: true);
            }
        }

        // =========================================================================
        // UPDATE LOOP: SIMULTANEOUS GAMEPAD + KEYBOARD + MOUSE BUILDING
        // =========================================================================

        private void Update()
        {
            if (!_initialized) return;

            // Animate bouncy tile placement pop-in
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < CreativeArenaEngine.CellCount; i++)
            {
                if (_cellPopTimers[i] > 0f && _cellRoots[i] != null)
                {
                    _cellPopTimers[i] = Mathf.Max(0f, _cellPopTimers[i] - dt);
                    float u = 1f - (_cellPopTimers[i] / 0.22f);
                    float s = 0.72f + 0.28f * u + Mathf.Sin(u * Mathf.PI) * 0.14f;
                    _cellRoots[i].transform.localScale = new Vector3(s, s, s);
                    if (_cellPopTimers[i] <= 0f)
                        _cellRoots[i].transform.localScale = Vector3.one;
                }
            }

            if (!IsBuildPhaseActive) return;

            // Keep cars safely anchored on their 4 spawn pads while building
            HoldCarsDuringBuildPhase();

            // Allow drop-in of any newly pressed Gamepad so ANYONE holding a controller can build!
            CheckDropInGamepads();

            // Process EVERY active builder cursor simultaneously!
            bool allReady = _builders.Count > 0;
            for (int i = 0; i < _builders.Count; i++)
            {
                UpdateBuilderCursorInput(_builders[i], dt);
                UpdateBuilderCursorVisual(_builders[i], dt);
                if (!_builders[i].IsReady) allReady = false;
            }

            // Mouse hover + click for P1 (when not clicking UI buttons)
            if (_builders.Count > 0 && _builders[0].AcceptKeyboardMouse)
                UpdateMouseGridControls(_builders[0]);

            // Countdown timer (Host / Offline authoritative!)
            bool isOnlineClient = MotorBrawl.Online.OnlineMultiplayerManager.Instance != null
                && MotorBrawl.Online.OnlineMultiplayerManager.Instance.IsClientOnly;

            BuildTimeRemaining = Mathf.Max(0f, BuildTimeRemaining - dt);
            int secCeil = Mathf.CeilToInt(BuildTimeRemaining);
            if (secCeil <= 5 && secCeil >= 1 && !Mathf.Approximately(secCeil, _lastTickSecond))
            {
                _lastTickSecond = secCeil;
                if (AudioManager.Instance != null)
                    AudioManager.Instance.Play_SFX("CountdownNumbers_SFX", secCeil <= 2 ? 1.25f : 1.0f);
            }

            UpdateCreativeHudVisuals();

            if (!isOnlineClient && (allReady || BuildTimeRemaining <= 0f))
            {
                FinishBuildPhase(broadcastIfHost: true);
            }
        }

        private void FinishBuildPhase(bool broadcastIfHost)
        {
            if (!IsBuildPhaseActive) return;
            IsBuildPhaseActive = false;

            if (_gridOverlayRoot != null) _gridOverlayRoot.SetActive(false);
            if (_cursorsRoot != null) _cursorsRoot.SetActive(false);
            if (_hudCanvasObj != null) _hudCanvasObj.SetActive(false);

            if (broadcastIfHost)
            {
                var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
                if (onlineNet != null && onlineNet.IsHost)
                {
                    onlineNet.RecordAndBroadcastWorldObject(new OnlineWorldObjectPacket
                    {
                        Action = OnlineWorldObjectAction.CreativePhaseState,
                        SubType = 1,
                        Position = _arenaCenter,
                        Rotation = Quaternion.identity,
                        ExtraFloat = 0f
                    });
                }
            }

            // Unfreeze cars cleanly on the 4 corner spawn pads and trigger 3-2-1-GO!
            FreezeCarsForBuildPhase(false);
            if (_derbyManager != null)
                _derbyManager.RepositionCarsAfterCreativeBuild();

            if (_tutorialWindow != null)
            {
                _tutorialWindow.ResumeCountdownAfterCreativeBuild();
            }
            else
            {
                Time.timeScale = 1f;
                PlayerVehicleScript[] vehicles = FindObjectsOfType<PlayerVehicleScript>(true);
                for (int i = 0; i < vehicles.Length; i++)
                {
                    if (vehicles[i] != null && !vehicles[i].raceStarted)
                        vehicles[i].timerStartRace = PlayerVehicleScript.CountdownLaunchSeconds;
                }
            }

            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("CountdownNumbers_SFX", 1.35f);
        }

        private void FreezeCarsForBuildPhase(bool freeze)
        {
            if (_playersManager == null || _playersManager.players == null) return;
            Vector3[] spawns = CreativeArenaEngine.ComputeSpawnPositions(4, _arenaCenter, 1.35f);
            int limit = Mathf.Min(4, _playersManager.players.Length);
            for (int i = 0; i < limit; i++)
            {
                Transform car = _playersManager.GetPlayer(i);
                if (car == null) continue;
                Rigidbody rb = car.GetComponent<Rigidbody>();
                PlayerVehicleScript pv = car.GetComponent<PlayerVehicleScript>();
                if (freeze)
                {
                    Vector3 sp = spawns[i];
                    Quaternion sr = DerbyArenaEngine.ComputeInwardFacingRotation(sp, _arenaCenter);
                    if (car.parent != null)
                    {
                        car.parent.position = sp;
                        car.parent.rotation = sr;
                        car.localPosition = Vector3.zero;
                        car.localRotation = Quaternion.identity;
                    }
                    car.position = sp;
                    car.rotation = sr;
                    if (rb != null)
                    {
                        if (!rb.isKinematic)
                        {
                            rb.velocity = Vector3.zero;
                            rb.angularVelocity = Vector3.zero;
                        }
                        rb.isKinematic = true;
                        rb.useGravity = false;
                        rb.position = sp;
                        rb.rotation = sr;
                    }
                    if (pv != null)
                    {
                        pv.raceStarted = false;
                        pv.timerStartRace = 999f;
                    }
                }
                else
                {
                    bool isOnlineClient = MotorBrawl.Online.OnlineMultiplayerManager.Instance != null
                        && MotorBrawl.Online.OnlineMultiplayerManager.Instance.IsClientOnly;
                    if (rb != null && !isOnlineClient)
                    {
                        rb.isKinematic = false;
                        rb.useGravity = true;
                        rb.velocity = Vector3.zero;
                        rb.angularVelocity = Vector3.zero;
                    }
                }
            }
            Physics.SyncTransforms();
        }

        private void HoldCarsDuringBuildPhase()
        {
            if (_playersManager == null)
            {
                GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
                if (pmObj != null) _playersManager = pmObj.GetComponent<PlayersManager>();
            }
            if (_playersManager == null || _playersManager.players == null) return;

            Vector3[] spawns = CreativeArenaEngine.ComputeSpawnPositions(4, _arenaCenter, 1.35f);
            int limit = Mathf.Min(4, _playersManager.players.Length);
            for (int i = 0; i < limit; i++)
            {
                Transform car = _playersManager.GetPlayer(i);
                if (car == null || !car.gameObject.activeInHierarchy) continue;

                Vector3 sp = spawns[i];
                Quaternion sr = DerbyArenaEngine.ComputeInwardFacingRotation(sp, _arenaCenter);
                if (car.parent != null)
                {
                    car.parent.position = sp;
                    car.parent.rotation = sr;
                    car.localPosition = Vector3.zero;
                    car.localRotation = Quaternion.identity;
                }
                car.position = sp;
                car.rotation = sr;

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
                    rb.position = sp;
                    rb.rotation = sr;
                }

                PlayerVehicleScript pv = car.GetComponent<PlayerVehicleScript>();
                if (pv != null)
                {
                    pv.raceStarted = false;
                    if (pv.timerStartRace < 100f) pv.timerStartRace = 999f;
                    pv.SetCountdownGridAnchor(sp, sr);
                }
            }
        }

        // =========================================================================
        // MULTI-PLAYER SIMULTANEOUS GAMEPAD + KEYBOARD INPUT ROUTING
        // =========================================================================

        private void InitBuilderCursors()
        {
            _cursorsRoot = new GameObject("CreativeBuilderCursors");
            _cursorsRoot.transform.SetParent(_arenaRoot.transform, false);
            _builders.Clear();

            var usedDevices = new HashSet<int>();
            var pads = Gamepad.all;
            int[,] startCoords = { { 2, 2 }, { 4, 4 }, { 2, 4 }, { 4, 2 } };

            var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
            bool isOnline = onlineNet != null && onlineNet.IsOnlineSessionActive;

            if (isOnline)
            {
                int mySlot = Mathf.Clamp(onlineNet.LocalSlotIndex, 0, 3);
                int padId = pads.Count > 0 && pads[0] != null ? pads[0].deviceId : -1;
                CreateBuilderSlot(mySlot, padId, acceptKbMouse: true, startCoords[mySlot, 0], startCoords[mySlot, 1]);
                return;
            }

            // Local play: spawn a simultaneous cursor for EVERY active human player who has a real controller/keyboard!
            int humanSlotsFound = 0;
            if (_playersManager != null && _playersManager.players != null)
            {
                int limit = Mathf.Min(4, _playersManager.players.Length);
                for (int i = 0; i < limit; i++)
                {
                    Transform car = _playersManager.GetPlayer(i);
                    if (car == null || !car.gameObject.activeInHierarchy) continue;
                    PlayerVehicleScript pv = car.GetComponent<PlayerVehicleScript>();
                    if (pv != null && pv.iaEnabled) continue;

                    int devId = -1;
                    bool hasBoundControlData = false;
                    PlayerInputs pi = car.GetComponent<PlayerInputs>();
                    if (pi != null && pi.ControlData != null && pi.ControlData.Length > 0 && pi.ControlData[0] != null)
                    {
                        hasBoundControlData = true;
                        int candidate = pi.ControlData[0].mainDeviceId;
                        if (FindGamepadById(candidate) != null && !usedDevices.Contains(candidate))
                        {
                            devId = candidate;
                            usedDevices.Add(devId);
                        }
                    }

                    // If no bound gamepad yet, assign the next free connected Gamepad!
                    if (devId < 0)
                    {
                        for (int p = 0; p < pads.Count; p++)
                        {
                            if (pads[p] != null && !usedDevices.Contains(pads[p].deviceId))
                            {
                                devId = pads[p].deviceId;
                                usedDevices.Add(devId);
                                break;
                            }
                        }
                    }

                    // Never spawn an orphaned extra cursor for P2..P4 if it has neither a bound device nor a free gamepad
                    // (e.g. direct scene load where all 4 cars default to iaEnabled=false with only 1 player/gamepad).
                    if (humanSlotsFound > 0 && devId < 0 && !hasBoundControlData)
                        continue;

                    CreateBuilderSlot(i, devId, acceptKbMouse: (humanSlotsFound == 0), startCoords[i, 0], startCoords[i, 1]);
                    humanSlotsFound++;
                }
            }

            if (humanSlotsFound == 0)
            {
                int padId = pads.Count > 0 && pads[0] != null ? pads[0].deviceId : -1;
                CreateBuilderSlot(0, padId, acceptKbMouse: true, 2, 2);
            }
        }

        private void CheckDropInGamepads()
        {
            if (_builders.Count >= 4) return;
            var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
            if (onlineNet != null && onlineNet.IsOnlineSessionActive) return;

            var pads = Gamepad.all;
            int[,] startCoords = { { 1, 1 }, { 5, 5 }, { 1, 5 }, { 5, 1 } };
            for (int p = 0; p < pads.Count && _builders.Count < 4; p++)
            {
                Gamepad gp = pads[p];
                if (gp == null) continue;
                bool alreadyBound = false;
                for (int b = 0; b < _builders.Count; b++)
                {
                    if (_builders[b].DeviceId == gp.deviceId) { alreadyBound = true; break; }
                }
                if (alreadyBound) continue;

                // Bind to an unassigned slot if one exists with DeviceId == -1, or drop-in a new helper cursor on press!
                Vector2 ls = gp.leftStick.ReadValue();
                bool active = ls.sqrMagnitude > 0.30f || gp.dpad.ReadValue().sqrMagnitude > 0.25f
                    || gp.buttonSouth.isPressed || gp.buttonWest.isPressed || gp.leftShoulder.isPressed || gp.rightShoulder.isPressed;
                if (!active) continue;

                bool assignedExisting = false;
                for (int b = 0; b < _builders.Count; b++)
                {
                    if (_builders[b].DeviceId < 0)
                    {
                        _builders[b].DeviceId = gp.deviceId;
                        assignedExisting = true;
                        break;
                    }
                }
                if (!assignedExisting)
                {
                    int newIdx = _builders.Count;
                    CreateBuilderSlot(newIdx, gp.deviceId, acceptKbMouse: false, startCoords[newIdx, 0], startCoords[newIdx, 1]);
                    RebuildStatusPills();
                }
            }
        }

        private static Gamepad FindGamepadById(int deviceId)
        {
            if (deviceId < 0) return null;
            var pads = Gamepad.all;
            for (int i = 0; i < pads.Count; i++)
            {
                if (pads[i] != null && pads[i].deviceId == deviceId)
                    return pads[i];
            }
            return null;
        }

        private void CreateBuilderSlot(int slotIndex, int deviceId, bool acceptKbMouse, int startX, int startZ)
        {
            Color col = SlotColors[Mathf.Clamp(slotIndex, 0, SlotColors.Length - 1)];
            var slot = new BuilderCursorSlot
            {
                SlotIndex = slotIndex,
                DeviceId = deviceId,
                AcceptKeyboardMouse = acceptKbMouse,
                GridX = Mathf.Clamp(startX, 0, CreativeArenaEngine.GridSize - 1),
                GridZ = Mathf.Clamp(startZ, 0, CreativeArenaEngine.GridSize - 1),
                SelectedPiece = (CreativePieceId)(slotIndex % CreativeArenaEngine.PieceCount),
                AccentColor = col
            };

            // Build glowing 3D neon frame cursor hovering around the cell!
            GameObject root = new GameObject($"BuilderCursor_P{slotIndex + 1}");
            root.transform.SetParent(_cursorsRoot.transform, false);
            slot.CursorRoot = root;

            slot.CursorFrameMat = _createTransparentMat(new Color(col.r, col.g, col.b, 0.92f));
            slot.GhostMat = _createTransparentMat(new Color(col.r, col.g, col.b, 0.42f));

            float half = CreativeArenaEngine.TileDeckSize * 0.5f;
            float thick = 0.34f;
            float h = 0.45f;
            CreateDecoCube("BarN", root.transform, new Vector3(0f, 0.25f, half), Quaternion.identity, new Vector3(CreativeArenaEngine.TileDeckSize + thick, h, thick), slot.CursorFrameMat, false);
            CreateDecoCube("BarS", root.transform, new Vector3(0f, 0.25f, -half), Quaternion.identity, new Vector3(CreativeArenaEngine.TileDeckSize + thick, h, thick), slot.CursorFrameMat, false);
            CreateDecoCube("BarE", root.transform, new Vector3(half, 0.25f, 0f), Quaternion.identity, new Vector3(thick, h, CreativeArenaEngine.TileDeckSize + thick), slot.CursorFrameMat, false);
            CreateDecoCube("BarW", root.transform, new Vector3(-half, 0.25f, 0f), Quaternion.identity, new Vector3(thick, h, CreativeArenaEngine.TileDeckSize + thick), slot.CursorFrameMat, false);

            // Floating world-space P1..P4 badge hovering above the cursor corner
            GameObject lblObj = new GameObject("CursorBadge");
            lblObj.transform.SetParent(root.transform, false);
            lblObj.transform.localPosition = new Vector3(0f, 2.2f, -half - 0.6f);
            lblObj.transform.localRotation = Quaternion.Euler(55f, 0f, 0f);
            TextMeshPro tmp = lblObj.AddComponent<TextMeshPro>();
            tmp.text = $"P{slotIndex + 1}";
            tmp.fontSize = 18f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = col;
            slot.CursorLabel = tmp;

            // Live 3D hologram ghost root
            GameObject ghost = new GameObject("GhostPreview");
            ghost.transform.SetParent(root.transform, false);
            slot.GhostRoot = ghost;
            RebuildCursorGhost(slot);

            root.transform.position = CreativeArenaEngine.CellToWorld(slot.GridX, slot.GridZ, _arenaCenter, 0.12f);
            _builders.Add(slot);
        }

        private void UpdateBuilderCursorInput(BuilderCursorSlot slot, float dt)
        {
            int moveX = 0;
            int moveZ = 0;
            bool placeHeld = false;
            bool eraseHeld = false;
            bool rotHeld = false;
            bool prevPieceHeld = false;
            bool nextPieceHeld = false;
            bool readyHeld = false;
            bool randomHeld = false;

            Gamepad gp = FindGamepadById(slot.DeviceId);
            // If solo player has a single connected gamepad that got reconnected, grab it automatically!
            if (gp == null && slot.SlotIndex == 0 && _builders.Count == 1 && Gamepad.all.Count > 0)
            {
                gp = Gamepad.all[0];
                if (gp != null) slot.DeviceId = gp.deviceId;
            }

            if (gp != null)
            {
                Vector2 ls = gp.leftStick.ReadValue();
                Vector2 dp = gp.dpad.ReadValue();
                float ax = Mathf.Abs(dp.x) > 0.4f ? dp.x : ls.x;
                float az = Mathf.Abs(dp.y) > 0.4f ? dp.y : ls.y;
                if (ax > 0.52f) moveX = 1;
                else if (ax < -0.52f) moveX = -1;
                if (az > 0.52f) moveZ = 1;
                else if (az < -0.52f) moveZ = -1;

                placeHeld |= gp.buttonSouth.isPressed;
                eraseHeld |= gp.buttonWest.isPressed;
                rotHeld |= gp.buttonNorth.isPressed;
                prevPieceHeld |= gp.leftShoulder.isPressed || gp.leftTrigger.ReadValue() > 0.65f;
                nextPieceHeld |= gp.rightShoulder.isPressed || gp.rightTrigger.ReadValue() > 0.65f;
                readyHeld |= gp.startButton.isPressed || gp.buttonEast.isPressed;
                randomHeld |= gp.selectButton.isPressed;
            }

            if (slot.AcceptKeyboardMouse)
            {
                var kb = Keyboard.current;
                if (kb != null)
                {
                    if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) moveX = 1;
                    else if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) moveX = -1;
                    if (kb.wKey.isPressed || kb.upArrowKey.isPressed) moveZ = 1;
                    else if (kb.sKey.isPressed || kb.downArrowKey.isPressed) moveZ = -1;

                    placeHeld |= kb.spaceKey.isPressed;
                    eraseHeld |= kb.backspaceKey.isPressed || kb.deleteKey.isPressed;
                    rotHeld |= kb.rKey.isPressed;
                    prevPieceHeld |= kb.qKey.isPressed;
                    nextPieceHeld |= kb.eKey.isPressed;
                    readyHeld |= kb.enterKey.isPressed || kb.numpadEnterKey.isPressed || kb.tabKey.isPressed;
                    randomHeld |= kb.fKey.isPressed;
                }
            }

            // Rising-edge detection
            bool placePressed = placeHeld && !slot.PrevPlace;
            bool erasePressed = eraseHeld && !slot.PrevErase;
            bool rotPressed = rotHeld && !slot.PrevRotate;
            bool prevPressed = prevPieceHeld && !slot.PrevLeft;
            bool nextPressed = nextPieceHeld && !slot.PrevRight;
            bool readyPressed = readyHeld && !slot.PrevReady;
            bool randomPressed = randomHeld && !slot.PrevRandom;

            slot.PrevPlace = placeHeld;
            slot.PrevErase = eraseHeld;
            slot.PrevRotate = rotHeld;
            slot.PrevLeft = prevPieceHeld;
            slot.PrevRight = nextPieceHeld;
            slot.PrevReady = readyHeld;
            slot.PrevRandom = randomHeld;

            if (readyPressed)
            {
                slot.IsReady = !slot.IsReady;
                PlayPlaceSfx(slot.IsReady ? 1.32f : 0.85f);
                return;
            }

            if (slot.IsReady) return; // Locked in READY state until toggled back

            // Crisp grid stepping with hold-repeat (0.22s initial delay, 0.11s repeat)
            float now = Time.unscaledTime;
            if (moveX != 0 || moveZ != 0)
            {
                bool dirChanged = moveX != slot.LastMoveX || moveZ != slot.LastMoveZ;
                if (dirChanged || now >= slot.NextRepeatTime)
                {
                    int nx = Mathf.Clamp(slot.GridX + moveX, 0, CreativeArenaEngine.GridSize - 1);
                    int nz = Mathf.Clamp(slot.GridZ + moveZ, 0, CreativeArenaEngine.GridSize - 1);
                    if (nx != slot.GridX || nz != slot.GridZ)
                    {
                        slot.GridX = nx;
                        slot.GridZ = nz;
                        PlayTickSfx(1.0f);
                    }
                    slot.NextRepeatTime = now + (dirChanged ? 0.22f : 0.11f);
                }
            }
            slot.LastMoveX = moveX;
            slot.LastMoveZ = moveZ;

            if (prevPressed)
            {
                int nextIdx = ((int)slot.SelectedPiece - 1 + CreativeArenaEngine.PieceCount) % CreativeArenaEngine.PieceCount;
                slot.SelectedPiece = (CreativePieceId)nextIdx;
                PlayTickSfx(0.92f);
            }
            else if (nextPressed)
            {
                int nextIdx = ((int)slot.SelectedPiece + 1) % CreativeArenaEngine.PieceCount;
                slot.SelectedPiece = (CreativePieceId)nextIdx;
                PlayTickSfx(1.08f);
            }

            if (rotPressed)
            {
                slot.RotationQuarter = (byte)((slot.RotationQuarter + 1) & 0x03);
                PlayTickSfx(1.22f);
            }

            if (placePressed)
            {
                if (PlacePieceAt(slot.GridX, slot.GridZ, slot.SelectedPiece, slot.RotationQuarter, broadcast: true))
                {
                    Vector3 wp = CreativeArenaEngine.CellToWorld(slot.GridX, slot.GridZ, _arenaCenter, 0.6f);
                    DerbyArenaManager.SpawnDerbySparkBurst(wp, slot.AccentColor, CartoonUITheme.SunGold, 12, 9f);
                    PlayPlaceSfx(1.05f);
                }
                else if (CreativeArenaEngine.IsSpawnCorner(slot.GridX, slot.GridZ))
                {
                    slot.DenyFlashTimer = 0.35f;
                    PlayTickSfx(0.55f);
                }
            }

            if (erasePressed)
            {
                if (EraseCellAt(slot.GridX, slot.GridZ, broadcast: true))
                {
                    Vector3 wp = CreativeArenaEngine.CellToWorld(slot.GridX, slot.GridZ, _arenaCenter, 0.6f);
                    DerbyArenaManager.SpawnDerbySparkBurst(wp, CartoonUITheme.CreamCard, CartoonUITheme.SoftSlate, 10, 7f);
                    PlayTickSfx(0.75f);
                }
                else if (CreativeArenaEngine.IsSpawnCorner(slot.GridX, slot.GridZ))
                {
                    slot.DenyFlashTimer = 0.35f;
                    PlayTickSfx(0.55f);
                }
            }

            if (randomPressed && slot.SlotIndex == 0)
            {
                ApplyRandomPresetNow();
            }
        }

        private void UpdateMouseGridControls(BuilderCursorSlot p1)
        {
            if (p1.IsReady) return;
            var mouse = Mouse.current;
            Camera cam = Camera.main;
            if (mouse == null || cam == null) return;

            // Scroll wheel cycles piece cleanly
            float scrollY = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scrollY) > 0.5f)
            {
                int dir = scrollY > 0f ? 1 : -1;
                int nextIdx = ((int)p1.SelectedPiece + dir + CreativeArenaEngine.PieceCount) % CreativeArenaEngine.PieceCount;
                p1.SelectedPiece = (CreativePieceId)nextIdx;
                PlayTickSfx(dir > 0 ? 1.08f : 0.92f);
            }

            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            if (overUi) return;

            Vector2 mPos = mouse.position.ReadValue();
            if (mPos.x < 0f || mPos.y < 0f || mPos.x > Screen.width || mPos.y > Screen.height) return;

            // Only snap cursor to mouse when mouse actually moved or clicked (so gamepad cursor never gets yanked back!)
            bool mouseActive = mouse.delta.ReadValue().sqrMagnitude > 1.5f
                || mouse.leftButton.wasPressedThisFrame
                || mouse.rightButton.wasPressedThisFrame;
            if (!mouseActive) return;

            Ray ray = cam.ScreenPointToRay(mPos);
            Plane deckPlane = new Plane(Vector3.up, _arenaCenter);
            if (deckPlane.Raycast(ray, out float enter))
            {
                Vector3 hit = ray.GetPoint(enter);
                if (CreativeArenaEngine.WorldToCell(hit, _arenaCenter, out int gx, out int gz))
                {
                    p1.GridX = gx;
                    p1.GridZ = gz;
                    if (mouse.leftButton.wasPressedThisFrame)
                    {
                        if (PlacePieceAt(gx, gz, p1.SelectedPiece, p1.RotationQuarter, broadcast: true))
                        {
                            Vector3 wp = CreativeArenaEngine.CellToWorld(gx, gz, _arenaCenter, 0.6f);
                            DerbyArenaManager.SpawnDerbySparkBurst(wp, p1.AccentColor, CartoonUITheme.SunGold, 12, 9f);
                            PlayPlaceSfx(1.05f);
                        }
                        else if (CreativeArenaEngine.IsSpawnCorner(gx, gz))
                        {
                            p1.DenyFlashTimer = 0.35f;
                            PlayTickSfx(0.55f);
                        }
                    }
                    else if (mouse.rightButton.wasPressedThisFrame)
                    {
                        if (EraseCellAt(gx, gz, broadcast: true))
                        {
                            PlayTickSfx(0.75f);
                        }
                        else if (CreativeArenaEngine.IsSpawnCorner(gx, gz))
                        {
                            p1.DenyFlashTimer = 0.35f;
                            PlayTickSfx(0.55f);
                        }
                    }
                }
            }
        }

        private void UpdateBuilderCursorVisual(BuilderCursorSlot slot, float dt)
        {
            if (slot.CursorRoot == null) return;
            Vector3 targetPos = CreativeArenaEngine.CellToWorld(slot.GridX, slot.GridZ, _arenaCenter, 0.14f + Mathf.Sin(Time.unscaledTime * 6f + slot.SlotIndex) * 0.06f);
            slot.CursorRoot.transform.position = Vector3.Lerp(slot.CursorRoot.transform.position, targetPos, Mathf.Clamp01(dt * 22f));

            if (slot.DenyFlashTimer > 0f)
                slot.DenyFlashTimer = Mathf.Max(0f, slot.DenyFlashTimer - dt);

            bool onSpawn = CreativeArenaEngine.IsSpawnCorner(slot.GridX, slot.GridZ);
            Color frameCol = slot.DenyFlashTimer > 0f
                ? CartoonUITheme.HotCrimson
                : (slot.IsReady ? CartoonUITheme.Emerald : (onSpawn ? CartoonUITheme.SoftSlate : slot.AccentColor));
            frameCol.a = 0.94f;
            if (slot.CursorFrameMat != null)
            {
                slot.CursorFrameMat.color = frameCol;
                if (slot.CursorFrameMat.HasProperty("_BaseColor"))
                    slot.CursorFrameMat.SetColor("_BaseColor", frameCol);
            }

            if (slot.GhostBuiltPiece != slot.SelectedPiece)
                RebuildCursorGhost(slot);

            if (slot.GhostRoot != null)
            {
                slot.GhostRoot.SetActive(!slot.IsReady && !onSpawn);
                slot.GhostRoot.transform.localRotation = Quaternion.Euler(0f, slot.RotationQuarter * 90f, 0f);
            }

            if (slot.CursorLabel != null)
            {
                slot.CursorLabel.text = slot.IsReady
                    ? $"P{slot.SlotIndex + 1} OK!"
                    : (onSpawn ? $"P{slot.SlotIndex + 1} LOCKED" : $"P{slot.SlotIndex + 1}");
                slot.CursorLabel.color = frameCol;
            }
        }

        private void RebuildCursorGhost(BuilderCursorSlot slot)
        {
            if (slot.GhostRoot == null) return;
            slot.GhostBuiltPiece = slot.SelectedPiece;
            for (int c = slot.GhostRoot.transform.childCount - 1; c >= 0; c--)
                Destroy(slot.GhostRoot.transform.GetChild(c).gameObject);

            Color cAcc = CreativeArenaEngine.GetPieceAccentColor(slot.SelectedPiece);
            Color ghostTint = new Color(cAcc.r, cAcc.g, cAcc.b, 0.48f);
            if (slot.GhostMat != null)
            {
                slot.GhostMat.color = ghostTint;
                if (slot.GhostMat.HasProperty("_BaseColor"))
                    slot.GhostMat.SetColor("_BaseColor", ghostTint);
            }

            Transform p = slot.GhostRoot.transform;
            switch (slot.SelectedPiece)
            {
                case CreativePieceId.SolidFloor:
                case CreativePieceId.FallingTile:
                case CreativePieceId.IceTile:
                    CreateDecoCube("GhostSlab", p, new Vector3(0f, 0.10f, 0f), Quaternion.identity, new Vector3(7.6f, 0.22f, 7.6f), slot.GhostMat, false);
                    break;
                case CreativePieceId.VolcanoGeyser:
                    CreateDecoCylinder("GhostVent", p, new Vector3(0f, 0.4f, 0f), new Vector3(3.4f, 0.4f, 3.4f), slot.GhostMat, false);
                    CreateDecoCylinder("GhostPlume", p, new Vector3(0f, 2.2f, 0f), new Vector3(1.6f, 1.8f, 1.6f), slot.GhostMat, false);
                    break;
                case CreativePieceId.TurboPad:
                    CreateDecoCube("GhostStrip", p, new Vector3(0f, 0.16f, 0f), Quaternion.identity, new Vector3(3.4f, 0.18f, 6.2f), slot.GhostMat, false);
                    CreateDecoCube("GhostArrowL", p, new Vector3(-0.75f, 0.30f, 1.6f), Quaternion.Euler(0f, 40f, 0f), new Vector3(0.45f, 0.16f, 2.2f), slot.GhostMat, false);
                    CreateDecoCube("GhostArrowR", p, new Vector3( 0.75f, 0.30f, 1.6f), Quaternion.Euler(0f, -40f, 0f), new Vector3(0.45f, 0.16f, 2.2f), slot.GhostMat, false);
                    break;
                case CreativePieceId.JumpPad:
                    CreateDecoCube("GhostJump", p, new Vector3(0f, 0.35f, 0f), Quaternion.identity, new Vector3(4.2f, 0.55f, 4.2f), slot.GhostMat, false);
                    break;
                case CreativePieceId.Bumper:
                    CreateDecoCylinder("GhostBumper", p, new Vector3(0f, 1.0f, 0f), new Vector3(2.8f, 1.0f, 2.8f), slot.GhostMat, false);
                    break;
                case CreativePieceId.ExplosiveBarrel:
                    CreateDecoCylinder("GhostTNT1", p, new Vector3(-0.9f, 0.85f, -0.5f), new Vector3(1.3f, 0.85f, 1.3f), slot.GhostMat, false);
                    CreateDecoCylinder("GhostTNT2", p, new Vector3( 0.9f, 0.85f,  0.5f), new Vector3(1.3f, 0.85f, 1.3f), slot.GhostMat, false);
                    break;
                case CreativePieceId.OilPuddle:
                    CreateDecoCylinder("GhostOil", p, new Vector3(0f, 0.12f, 0f), new Vector3(4.8f, 0.08f, 4.8f), slot.GhostMat, false);
                    break;
                case CreativePieceId.WoodenWall:
                    CreateDecoCube("GhostWall", p, new Vector3(0f, 1.1f, 0f), Quaternion.identity, new Vector3(7.4f, 2.1f, 1.2f), slot.GhostMat, false);
                    break;
                case CreativePieceId.FlushToilet:
                    CreateDecoCylinder("GhostBowl", p, new Vector3(0f, 0.9f, 0.5f), new Vector3(2.8f, 0.9f, 3.0f), slot.GhostMat, false);
                    CreateDecoCube("GhostTank", p, new Vector3(0f, 2.1f, -1.35f), Quaternion.identity, new Vector3(2.8f, 2.4f, 1.15f), slot.GhostMat, false);
                    break;
                case CreativePieceId.ItemBoxSpawner:
                    CreateDecoCube("GhostBox", p, new Vector3(0f, 1.25f, 0f), Quaternion.Euler(0f, 45f, 0f), new Vector3(1.85f, 1.85f, 1.85f), slot.GhostMat, false);
                    break;
            }
        }

        // =========================================================================
        // 3D WORLD & CELL VISUAL + COLLIDER CONSTRUCTION
        // =========================================================================

        private void PrepareTileMaterials()
        {
            Texture2D tarmacTex = BuildTarmacTileTexture(256);
            _ownedAssets.Add(tarmacTex);
            _tarmacTileMat = _createTexturedMat(tarmacTex);

            Texture2D iceTex = BuildIceTileTexture(256);
            _ownedAssets.Add(iceTex);
            _iceTileMat = _createTexturedMat(iceTex);

            Texture2D obsidianTex = BuildObsidianTileTexture(256);
            _ownedAssets.Add(obsidianTex);
            _obsidianTileMat = _createTexturedMat(obsidianTex);

            Texture2D fallingTex = BuildFallingTileTexture(256);
            _ownedAssets.Add(fallingTex);
            _fallingTileMat = _createTexturedMat(fallingTex);

            _fallingIdleRimMat = _getSolidMat("CreativeFallIdleRim", new Color(0.14f, 0.86f, 0.54f, 1f), 0.78f, true);
            _fallingWarnRimMat = _getSolidMat("CreativeFallWarnRim", CartoonUITheme.SunGold, 0.92f, true);
            _fallingDangerRimMat = _getSolidMat("CreativeFallDangerRim", CartoonUITheme.HotCrimson, 0.92f, true);
            _spawnPadBaseMat = _getSolidMat("CreativeSpawnPad", new Color(0.99f, 0.96f, 0.88f, 1f), 0.35f, false);
            _geyserPlumeMat = _createTransparentMat(new Color(1.00f, 0.44f, 0.06f, 0.80f));
        }

        private void BuildSkyWorkshopSurroundings()
        {
            Material seaMat = _getSolidMat("CreativeSkyOcean", new Color(0.12f, 0.44f, 0.70f, 1f), 0.55f, false);
            Material cloudMat = _getSolidMat("CreativeCloudWhite", new Color(0.98f, 0.97f, 0.95f, 1f), 0.15f, false);
            Material goldTrimMat = _getSolidMat("CreativeFrameGold", CartoonUITheme.SunGold, 0.65f, true);
            Material navyHullMat = _getSolidMat("CreativeFrameNavy", new Color(0.14f, 0.18f, 0.28f, 1f), 0.30f, false);

            // Distant sunlit turquoise sky-sea far below (ZERO collider, zero jagged sea shadows!)
            CreateDecoCylinder("CreativeSkySea", _arenaRoot.transform, new Vector3(0f, -18.5f, 0f), new Vector3(420f, 0.5f, 420f), seaMat, false);

            // Fluffy cartoon low-poly clouds ringing the outer horizon (ZERO colliders!)
            Vector3[] cloudRing =
            {
                new Vector3(-68f, -7.5f,  58f), new Vector3( 72f, -6.5f,  54f),
                new Vector3( 74f, -8.0f, -52f), new Vector3(-70f, -7.0f, -56f),
                new Vector3(  0f, -9.0f,  76f), new Vector3(  0f, -8.5f, -74f)
            };
            for (int c = 0; c < cloudRing.Length; c++)
            {
                GameObject cl = new GameObject($"CreativeCloud_{c}");
                cl.transform.SetParent(_arenaRoot.transform, false);
                cl.transform.localPosition = cloudRing[c];
                CreateDecoSphere("PuffA", cl.transform, Vector3.zero, new Vector3(16f, 6.5f, 12f), cloudMat);
                CreateDecoSphere("PuffB", cl.transform, new Vector3(-7f, 1.2f, 2f), new Vector3(11f, 5.5f, 9f), cloudMat);
                CreateDecoSphere("PuffC", cl.transform, new Vector3( 7.5f, 0.8f, -1.5f), new Vector3(12f, 5.0f, 10f), cloudMat);
            }

            // Four subtle glowing corner sky-buoys marking the outer build boundary
            float bound = CreativeArenaEngine.ArenaHalfExtent + 2.8f;
            Vector3[] cornerBuoys =
            {
                new Vector3(-bound, -1.0f, -bound),
                new Vector3( bound, -1.0f,  bound),
                new Vector3(-bound, -1.0f,  bound),
                new Vector3( bound, -1.0f, -bound)
            };
            for (int b = 0; b < cornerBuoys.Length; b++)
            {
                CreateDecoCylinder($"CreativeBuoyBase_{b}", _arenaRoot.transform, cornerBuoys[b], new Vector3(2.2f, 2.2f, 2.2f), navyHullMat);
                CreateDecoSphere($"CreativeBuoyOrb_{b}", _arenaRoot.transform, cornerBuoys[b] + Vector3.up * 2.5f, Vector3.one * 1.6f, goldTrimMat);
            }
        }

        private void BuildBlueprintGridOverlay()
        {
            _gridOverlayRoot = new GameObject("CreativeBlueprintGridOverlay");
            _gridOverlayRoot.transform.SetParent(_arenaRoot.transform, false);

            Material lineMat = _createTransparentMat(new Color(0.45f, 0.88f, 1.00f, 0.34f));
            Material slotHintMat = _createTransparentMat(new Color(0.20f, 0.56f, 0.82f, 0.14f));

            float full = CreativeArenaEngine.GridSize * CreativeArenaEngine.TileSize;
            float half = full * 0.5f;

            for (int i = 0; i <= CreativeArenaEngine.GridSize; i++)
            {
                float offset = -half + i * CreativeArenaEngine.TileSize;
                CreateDecoCube($"GridLineX_{i}", _gridOverlayRoot.transform, new Vector3(0f, 0.04f, offset), Quaternion.identity, new Vector3(full, 0.05f, 0.14f), lineMat, false);
                CreateDecoCube($"GridLineZ_{i}", _gridOverlayRoot.transform, new Vector3(offset, 0.04f, 0f), Quaternion.identity, new Vector3(0.14f, 0.05f, full), lineMat, false);
            }

            // Subtle faint translucent blueprint cell centers over empty space so cursor placement is crystal clear
            for (int z = 0; z < CreativeArenaEngine.GridSize; z++)
            {
                for (int x = 0; x < CreativeArenaEngine.GridSize; x++)
                {
                    Vector3 wp = CreativeArenaEngine.CellToWorld(x, z, Vector3.zero, -0.04f);
                    CreateDecoCube($"GridHint_{x}_{z}", _gridOverlayRoot.transform, wp, Quaternion.identity, new Vector3(7.6f, 0.03f, 7.6f), slotHintMat, false);
                }
            }
        }

        private void RebuildAllCellsVisuals()
        {
            for (int i = 0; i < CreativeArenaEngine.CellCount; i++)
                RebuildSingleCellVisual(i, withPop: false);
        }

        private void RebuildSingleCellVisual(int cellIndex, bool withPop)
        {
            if (_cellRoots[cellIndex] != null)
            {
                Destroy(_cellRoots[cellIndex]);
                _cellRoots[cellIndex] = null;
            }

            CreativeCellData data = Blueprint.GetCellByIndex(cellIndex);
            if (!data.IsSolidFloor) return;

            CreativeArenaEngine.FromCellIndex(cellIndex, out int gx, out int gz);
            Vector3 worldPos = CreativeArenaEngine.CellToWorld(gx, gz, _arenaCenter, 0f);

            GameObject cellRoot = new GameObject($"CreativeCell_{gx}_{gz}");
            cellRoot.transform.SetParent(_arenaRoot.transform, false);
            cellRoot.transform.position = worldPos;
            _cellRoots[cellIndex] = cellRoot;
            if (withPop) _cellPopTimers[cellIndex] = 0.22f;

            // 1. Floor Deck (tagged "Road" so WheelColliders drive cleanly!)
            Material floorMat = _tarmacTileMat;
            if (data.Floor == CreativeFloorKind.Ice) floorMat = _iceTileMat;
            else if (data.Floor == CreativeFloorKind.VolcanoObsidian) floorMat = _obsidianTileMat;
            else if (data.Floor == CreativeFloorKind.Falling) floorMat = _fallingTileMat;

            GameObject deck = GameObject.CreatePrimitive(PrimitiveType.Cube);
            deck.name = "TileDeck";
            deck.tag = "Road";
            deck.transform.SetParent(cellRoot.transform, false);
            deck.transform.localPosition = new Vector3(0f, -CreativeArenaEngine.TileThickness * 0.5f, 0f);
            deck.transform.localScale = new Vector3(CreativeArenaEngine.TileDeckSize, CreativeArenaEngine.TileThickness, CreativeArenaEngine.TileDeckSize);
            deck.GetComponent<MeshRenderer>().sharedMaterial = floorMat;

            // Subtle underside stone/tech rim
            Material trimMat = data.Floor == CreativeFloorKind.Falling
                ? _fallingIdleRimMat
                : (data.Floor == CreativeFloorKind.Ice
                    ? _getSolidMat("CreativeIceTrim", new Color(0.76f, 0.94f, 1.00f, 1f), 0.72f, true)
                    : (data.Floor == CreativeFloorKind.VolcanoObsidian
                        ? _getSolidMat("CreativeLavaTrim", new Color(1.00f, 0.42f, 0.06f, 1f), 0.85f, true)
                        : _getSolidMat("CreativeTileTrim", new Color(0.86f, 0.82f, 0.72f, 1f), 0.22f, false)));

            GameObject rim = CreateDecoCube("TileRim", cellRoot.transform,
                new Vector3(0f, -0.18f, 0f), Quaternion.identity,
                new Vector3(CreativeArenaEngine.TileDeckSize + 0.12f, 0.22f, CreativeArenaEngine.TileDeckSize + 0.12f), trimMat);

            // Falling Platform runtime behaviour
            if (data.Floor == CreativeFloorKind.Falling)
            {
                var fb = cellRoot.AddComponent<CreativeFallingTileBehaviour>();
                fb.PhaseOffset = ((gx * 3 + gz * 5) % 9) * 1.15f;
                fb.DeckCollider = deck.GetComponent<Collider>();
                fb.RimRenderer = rim.GetComponent<MeshRenderer>();
                fb.IdleMat = _fallingIdleRimMat;
                fb.WarnMat = _fallingWarnRimMat;
                fb.DangerMat = _fallingDangerRimMat;
                fb.BaseLocalPos = cellRoot.transform.localPosition;
            }

            // Protected Spawn Corner visual chevron badge
            int spawnSlot = CreativeArenaEngine.GetSpawnCornerSlotIndex(gx, gz);
            if (spawnSlot >= 0)
            {
                Material spCol = _getSolidMat($"SpawnCornerCol_{spawnSlot}", SlotColors[spawnSlot], 0.65f, true);
                CreateDecoCube("SpawnPadTrim", cellRoot.transform, new Vector3(0f, 0.04f, 0f), Quaternion.identity, new Vector3(5.6f, 0.06f, 5.6f), spCol);
                CreateDecoCube("SpawnPadInner", cellRoot.transform, new Vector3(0f, 0.06f, 0f), Quaternion.identity, new Vector3(4.6f, 0.06f, 4.6f), _spawnPadBaseMat);
            }

            // 2. Placed Trap / Prop
            if (data.Prop != CreativePropKind.None)
            {
                BuildCellProp(cellRoot.transform, data.Prop, data.RotationQuarter, gx, gz);
            }
        }

        private void BuildCellProp(Transform cellTransform, CreativePropKind prop, byte rotationQuarter, int gx, int gz)
        {
            Quaternion rot = Quaternion.Euler(0f, rotationQuarter * 90f, 0f);
            switch (prop)
            {
                case CreativePropKind.VolcanoGeyser:
                    BuildVolcanoGeyserProp(cellTransform, gx, gz);
                    break;

                case CreativePropKind.TurboPad:
                    BuildTurboPadProp(cellTransform, rot);
                    break;

                case CreativePropKind.JumpPad:
                    if (_createJumpPad != null)
                    {
                        GameObject jp = _createJumpPad(cellTransform.position);
                        if (jp != null) jp.transform.SetParent(cellTransform, true);
                    }
                    break;

                case CreativePropKind.Bumper:
                    if (_createBumperPillar != null)
                    {
                        GameObject bm = _createBumperPillar(cellTransform.position, $"CreativeBumper_{gx}_{gz}", 1.05f);
                        if (bm != null)
                        {
                            bm.transform.SetParent(cellTransform, true);
                            var comp = bm.GetComponent<DerbyBumperBehaviour>();
                            if (comp != null) comp.BounceForce = 16.5f;
                        }
                    }
                    break;

                case CreativePropKind.ExplosiveBarrel:
                    BuildExplosiveBarrelStationProp(cellTransform);
                    break;

                case CreativePropKind.OilPuddle:
                    BuildOilPuddleProp(cellTransform);
                    break;

                case CreativePropKind.WoodenWall:
                    BuildWoodenWallProp(cellTransform, rot);
                    break;

                case CreativePropKind.FlushToilet:
                    BuildSculptedFlushToiletProp(cellTransform, rot);
                    break;

                case CreativePropKind.ItemBoxSpawner:
                    BuildItemBoxStationProp(cellTransform);
                    break;
            }
        }

        private void BuildVolcanoGeyserProp(Transform parent, int gx, int gz)
        {
            Material obsidianMat = _getSolidMat("CreativeGeyserRock", new Color(0.16f, 0.12f, 0.16f, 1f), 0.25f, false);
            Material idleRingMat = _getSolidMat("CreativeGeyserIdle", new Color(0.45f, 0.22f, 0.14f, 1f), 0.30f, false);
            Material warnRingMat = _getSolidMat("CreativeGeyserWarn", new Color(1.00f, 0.56f, 0.08f, 1f), 0.90f, true);
            Material eruptMat = _getSolidMat("CreativeGeyserErupt", new Color(1.00f, 0.80f, 0.12f, 1f), 0.95f, true);
            Material plumeMat = _geyserPlumeMat;

            GameObject gObj = new GameObject("CreativeVolcanoGeyser");
            gObj.transform.SetParent(parent, false);

            CreateDecoCylinder("VentRim", gObj.transform, new Vector3(0f, 0.12f, 0f), new Vector3(3.9f, 0.16f, 3.9f), obsidianMat);
            GameObject ring = CreateDecoCylinder("VentCore", gObj.transform, new Vector3(0f, 0.22f, 0f), new Vector3(2.8f, 0.12f, 2.8f), idleRingMat);
            GameObject plume = CreateDecoCylinder("MagmaPlume", gObj.transform, new Vector3(0f, 3.2f, 0f), new Vector3(2.4f, 6.2f, 2.4f), plumeMat);
            plume.SetActive(false);

            var behav = gObj.AddComponent<VolcanoGeyserBehaviour>();
            behav.PhaseOffset = ((gx + gz * 2) % 4) * 2.1f;
            behav.PlumeVisual = plume.transform;
            behav.RingRenderer = ring.GetComponent<MeshRenderer>();
            behav.IdleMat = idleRingMat;
            behav.WarnMat = warnRingMat;
            behav.EruptMat = eruptMat;
        }

        private void BuildTurboPadProp(Transform parent, Quaternion rot)
        {
            Material baseMat = _getSolidMat("CreativeTurboBase", new Color(0.12f, 0.14f, 0.24f, 1f), 0.35f, false);
            Material cyanMat = _getSolidMat("CreativeTurboCyan", new Color(0.10f, 0.92f, 1.00f, 1f), 0.92f, true);
            Material magMat = _getSolidMat("CreativeTurboMag", new Color(1.00f, 0.22f, 0.86f, 1f), 0.92f, true);

            GameObject pad = new GameObject("CreativeTurboPad");
            pad.transform.SetParent(parent, false);
            pad.transform.localPosition = new Vector3(0f, 0.10f, 0f);
            pad.transform.localRotation = rot;

            CreateDecoCube("Base", pad.transform, Vector3.zero, Quaternion.identity, new Vector3(3.8f, 0.12f, 6.6f), baseMat);
            CreateDecoCube("RailL", pad.transform, new Vector3(-1.82f, 0.08f, 0f), Quaternion.identity, new Vector3(0.24f, 0.16f, 6.6f), magMat);
            CreateDecoCube("RailR", pad.transform, new Vector3( 1.82f, 0.08f, 0f), Quaternion.identity, new Vector3(0.24f, 0.16f, 6.6f), magMat);

            // 3 unmistakable glowing forward chevrons pointing along +Z (local forward!)
            for (int c = -1; c <= 1; c++)
            {
                float cz = c * 1.85f;
                CreateDecoCube($"ChevL_{c}", pad.transform, new Vector3(-0.62f, 0.10f, cz), Quaternion.Euler(0f, 38f, 0f), new Vector3(0.38f, 0.08f, 1.8f), cyanMat);
                CreateDecoCube($"ChevR_{c}", pad.transform, new Vector3( 0.62f, 0.10f, cz), Quaternion.Euler(0f, -38f, 0f), new Vector3(0.38f, 0.08f, 1.8f), cyanMat);
            }

            BoxCollider trig = pad.AddComponent<BoxCollider>();
            trig.isTrigger = true;
            trig.center = new Vector3(0f, 0.8f, 0f);
            trig.size = new Vector3(3.8f, 1.8f, 6.6f);
            pad.AddComponent<CreativeTurboPadBehaviour>();
        }

        private void BuildExplosiveBarrelStationProp(Transform parent)
        {
            Material hazardMat = _getSolidMat("CreativeTntPad", CartoonUITheme.HotCrimson, 0.72f, true);
            Material darkMat = _getSolidMat("CreativeTntBase", new Color(0.18f, 0.14f, 0.16f, 1f), 0.25f, false);

            GameObject st = new GameObject("CreativeTntStation");
            st.transform.SetParent(parent, false);
            CreateDecoCylinder("TntPadOuter", st.transform, new Vector3(0f, 0.06f, 0f), new Vector3(3.2f, 0.06f, 3.2f), hazardMat);
            CreateDecoCylinder("TntPadInner", st.transform, new Vector3(0f, 0.08f, 0f), new Vector3(2.2f, 0.06f, 2.2f), darkMat);

            // Show an unmistakable preview barrel right during Build Phase too; live prefab spawns on combat start!
            if (_explosiveBarrelPrefab != null && !IsBuildPhaseActive)
            {
                var sp = st.AddComponent<CreativeRespawnStationBehaviour>();
                sp.Prefab = _explosiveBarrelPrefab;
                sp.RespawnInterval = 11.0f;
                sp.SpawnYOffset = 0.85f;
                sp.IsItemBox = false;
            }
            else
            {
                Material tntRed = _getSolidMat("CreativeTntRed", new Color(0.92f, 0.16f, 0.14f, 1f), 0.45f, false);
                Material tntGold = _getSolidMat("CreativeTntBand", CartoonUITheme.SunGold, 0.55f, true);
                GameObject preview = new GameObject("BuildPreviewBarrel");
                preview.transform.SetParent(st.transform, false);
                CreateDecoCylinder("B1", preview.transform, new Vector3(0f, 0.95f, 0f), new Vector3(1.55f, 0.95f, 1.55f), tntRed);
                CreateDecoCylinder("Band", preview.transform, new Vector3(0f, 0.95f, 0f), new Vector3(1.62f, 0.26f, 1.62f), tntGold);

                var sp = st.AddComponent<CreativeRespawnStationBehaviour>();
                sp.Prefab = _explosiveBarrelPrefab;
                sp.RespawnInterval = 11.0f;
                sp.SpawnYOffset = 0.85f;
                sp.IsItemBox = false;
                // Hide static preview cylinder once match starts so only the live ExplosiveBarrel prefab sits there
                st.AddComponent<HideOnCombatStart>().Target = preview;
            }
        }

        private sealed class HideOnCombatStart : MonoBehaviour
        {
            public GameObject Target;
            private void Update()
            {
                if (Target != null && DerbyArenaManager.Instance != null && DerbyArenaManager.Instance.HasDerbyMatchStarted())
                {
                    Target.SetActive(false);
                    enabled = false;
                }
            }
        }

        private void BuildOilPuddleProp(Transform parent)
        {
            if (_puddlePrefab != null)
            {
                GameObject puddle = Instantiate(_puddlePrefab, parent.position + Vector3.up * 0.12f, Quaternion.identity, parent);
                FixPuddlePosition fixPos = puddle.GetComponent<FixPuddlePosition>();
                if (fixPos != null) fixPos.enabled = false;
                foreach (Rigidbody childRb in puddle.GetComponentsInChildren<Rigidbody>(true))
                {
                    if (childRb != null) { childRb.isKinematic = true; childRb.useGravity = false; }
                }
                Transform waterChild = puddle.transform.Find("WaterPuddle");
                if (waterChild != null)
                    waterChild.localPosition = new Vector3(0f, 0.01f, 0f);
            }
            // High-contrast glossy cartoon rainbow-ink oil sheen disc strictly visible from top-down!
            Material oilInk = _getSolidMat("CreativeOilInk", new Color(0.10f, 0.12f, 0.22f, 1f), 0.85f, false);
            Material oilSheen = _getSolidMat("CreativeOilSheen", new Color(0.42f, 0.24f, 0.82f, 1f), 0.90f, true);
            CreateDecoCylinder("OilMainDisc", parent, new Vector3(0f, 0.07f, 0f), new Vector3(5.2f, 0.05f, 4.6f), oilInk);
            CreateDecoCylinder("OilSheenA", parent, new Vector3(0.6f, 0.10f, 0.4f), new Vector3(2.2f, 0.04f, 1.8f), oilSheen);
        }

        private void BuildWoodenWallProp(Transform parent, Quaternion rot)
        {
            Material plankMat = _getSolidMat("CreativeWallPlank", new Color(0.64f, 0.38f, 0.16f, 1f), 0.25f, false);
            Material trimMat = _getSolidMat("CreativeWallTrim", new Color(0.36f, 0.20f, 0.08f, 1f), 0.22f, false);
            Material goldMat = _getSolidMat("CreativeWallGold", CartoonUITheme.SunGold, 0.60f, false);

            GameObject wall = new GameObject("CreativeWoodenWall");
            wall.transform.SetParent(parent, false);
            wall.transform.localRotation = rot;

            // Solid barrier collider
            GameObject core = GameObject.CreatePrimitive(PrimitiveType.Cube);
            core.name = "WallBeam";
            core.transform.SetParent(wall.transform, false);
            core.transform.localPosition = new Vector3(0f, 1.05f, 0f);
            core.transform.localScale = new Vector3(7.6f, 2.1f, 1.15f);
            core.GetComponent<MeshRenderer>().sharedMaterial = plankMat;

            // Pirate wooden end posts & brass caps (visuals only)
            CreateDecoCube("TopCap", wall.transform, new Vector3(0f, 2.18f, 0f), Quaternion.identity, new Vector3(7.8f, 0.24f, 1.35f), trimMat);
            CreateDecoCube("PostL", wall.transform, new Vector3(-3.55f, 1.25f, 0f), Quaternion.identity, new Vector3(0.95f, 2.5f, 1.45f), trimMat);
            CreateDecoCube("PostR", wall.transform, new Vector3( 3.55f, 1.25f, 0f), Quaternion.identity, new Vector3(0.95f, 2.5f, 1.45f), trimMat);
            CreateDecoSphere("FinialL", wall.transform, new Vector3(-3.55f, 2.75f, 0f), Vector3.one * 0.65f, goldMat);
            CreateDecoSphere("FinialR", wall.transform, new Vector3( 3.55f, 2.75f, 0f), Vector3.one * 0.65f, goldMat);
        }

        /// <summary>
        /// F-246 Showstopper: Sculpted 3D Porcelain Cartoon Toilet Trap ("VÀTER TRAMPA")!
        /// Glossy white ceramic pedestal, flared rim bowl, swirling turquoise water disc, raised seat/lid,
        /// porcelain back cistern tank, and animated golden chrome flush lever!
        /// </summary>
        private void BuildSculptedFlushToiletProp(Transform parent, Quaternion rot)
        {
            Material porcelainMat = _getSolidMat("CreativePorcelain", new Color(0.98f, 0.99f, 1.00f, 1f), 0.72f, false);
            Material porcelainShadeMat = _getSolidMat("CreativePorcelainShade", new Color(0.86f, 0.90f, 0.95f, 1f), 0.55f, false);
            Material waterMat = _getSolidMat("CreativeToiletWater", new Color(0.10f, 0.74f, 0.96f, 1f), 0.92f, true);
            Material foamMat = _getSolidMat("CreativeToiletFoam", new Color(0.88f, 0.98f, 1.00f, 1f), 0.90f, true);
            Material chromeGoldMat = _getSolidMat("CreativeFlushGold", CartoonUITheme.SunGold, 0.85f, true);
            Material hazardRingMat = _getSolidMat("CreativeToiletHazard", new Color(0.12f, 0.78f, 0.92f, 1f), 0.75f, true);

            GameObject root = new GameObject("CreativeFlushToilet");
            root.transform.SetParent(parent, false);
            root.transform.localRotation = rot;

            // Floor aqua splash ring
            CreateDecoCylinder("FloorRing", root.transform, new Vector3(0f, 0.05f, 0.2f), new Vector3(4.8f, 0.05f, 5.2f), hazardRingMat);

            // Solid central physics core so cars bounce cleanly while triggering the flush geyser!
            GameObject physCore = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            physCore.name = "ToiletPedestal";
            physCore.transform.SetParent(root.transform, false);
            physCore.transform.localPosition = new Vector3(0f, 0.75f, 0.35f);
            physCore.transform.localScale = new Vector3(2.2f, 0.75f, 2.4f);
            physCore.GetComponent<MeshRenderer>().sharedMaterial = porcelainShadeMat;

            // Flared porcelain bowl & rounded ceramic rim
            CreateDecoCylinder("BowlBody", root.transform, new Vector3(0f, 1.28f, 0.45f), new Vector3(2.95f, 0.48f, 3.35f), porcelainMat);
            CreateDecoCylinder("BowlRim", root.transform, new Vector3(0f, 1.68f, 0.45f), new Vector3(3.25f, 0.14f, 3.65f), porcelainMat);

            // Swirling crystal-blue toilet water disc + frothy swirl bar
            GameObject waterPivot = new GameObject("WaterSwirlPivot");
            waterPivot.transform.SetParent(root.transform, false);
            waterPivot.transform.localPosition = new Vector3(0f, 1.76f, 0.45f);
            CreateDecoCylinder("WaterDisc", waterPivot.transform, Vector3.zero, new Vector3(2.45f, 0.06f, 2.75f), waterMat);
            CreateDecoCube("FoamCrossA", waterPivot.transform, new Vector3(0f, 0.05f, 0f), Quaternion.Euler(0f, 25f, 0f), new Vector3(1.8f, 0.05f, 0.28f), foamMat);
            CreateDecoCube("FoamCrossB", waterPivot.transform, new Vector3(0f, 0.05f, 0f), Quaternion.Euler(0f, -65f, 0f), new Vector3(1.4f, 0.05f, 0.24f), foamMat);

            // Raised porcelain toilet lid propped up behind the bowl
            CreateDecoCylinder("RaisedLid", root.transform, new Vector3(0f, 2.85f, -0.78f), new Vector3(2.65f, 0.12f, 2.35f), porcelainShadeMat)
                .transform.localRotation = Quaternion.Euler(78f, 0f, 0f);

            // Porcelain cistern water tank + beveled tank lid
            CreateDecoCube("CisternTank", root.transform, new Vector3(0f, 2.35f, -1.48f), Quaternion.identity, new Vector3(3.1f, 2.55f, 1.15f), porcelainMat);
            CreateDecoCube("CisternLid", root.transform, new Vector3(0f, 3.70f, -1.48f), Quaternion.identity, new Vector3(3.38f, 0.24f, 1.38f), porcelainShadeMat);

            // Animated Golden Chrome Flush Lever on the left side of the tank!
            GameObject leverPivot = new GameObject("FlushLeverPivot");
            leverPivot.transform.SetParent(root.transform, false);
            leverPivot.transform.localPosition = new Vector3(-1.58f, 3.22f, -1.25f);
            CreateDecoCube("LeverArm", leverPivot.transform, new Vector3(-0.42f, 0f, 0f), Quaternion.identity, new Vector3(0.85f, 0.16f, 0.16f), chromeGoldMat);
            CreateDecoSphere("LeverKnob", leverPivot.transform, new Vector3(-0.88f, 0f, 0f), Vector3.one * 0.36f, chromeGoldMat);

            var behav = root.AddComponent<CreativeToiletTrapBehaviour>();
            behav.WaterDisc = waterPivot.transform;
            behav.FlushLeverPivot = leverPivot.transform;
            behav.AudioSrc = _sfxSource;
            behav.SplashClip = _toiletSplashClip;
            behav.FlushClip = _toiletFlushClip;
        }

        private void BuildItemBoxStationProp(Transform parent)
        {
            Material goldMat = _getSolidMat("CreativeBoxPadGold", CartoonUITheme.SunGold, 0.85f, true);
            Material navyMat = _getSolidMat("CreativeBoxPadNavy", CartoonUITheme.NavyPanel, 0.30f, false);

            GameObject st = new GameObject("CreativeItemBoxStation");
            st.transform.SetParent(parent, false);
            CreateDecoCylinder("BoxPadRing", st.transform, new Vector3(0f, 0.06f, 0f), new Vector3(3.2f, 0.06f, 3.2f), goldMat);
            CreateDecoCylinder("BoxPadCore", st.transform, new Vector3(0f, 0.08f, 0f), new Vector3(2.2f, 0.06f, 2.2f), navyMat);

            // Floating gold cube preview during Build Phase, replaced by live ObjectRoll on combat start!
            GameObject preview = CreateDecoCube("BuildPreviewBox", st.transform,
                new Vector3(0f, 1.35f, 0f), Quaternion.Euler(22f, 45f, 18f), Vector3.one * 1.45f, goldMat);
            st.AddComponent<HideOnCombatStart>().Target = preview;

            var sp = st.AddComponent<CreativeRespawnStationBehaviour>();
            sp.RespawnInterval = 6.5f;
            sp.SpawnYOffset = 1.35f;
            sp.IsItemBox = true;
        }

        // =========================================================================
        // CRISP CARTOON BUILD PHASE HUD (TOP BAR + 12-PIECE BOTTOM PALETTE)
        // =========================================================================

        private void BuildCreativeHud()
        {
            _hudCanvasObj = new GameObject("CreativeBuildHudCanvas");
            Canvas canvas = _hudCanvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32;
            CanvasScaler scaler = _hudCanvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _hudCanvasObj.AddComponent<GraphicRaycaster>();

            // 1. Top Header Bar: Title | Big Countdown Timer | Player Status Pills | RANDOMIZE | START NOW!
            GameObject topBar = new GameObject("CreativeTopBar", typeof(RectTransform));
            topBar.transform.SetParent(_hudCanvasObj.transform, false);
            RectTransform tbRt = topBar.GetComponent<RectTransform>();
            tbRt.anchorMin = new Vector2(0.5f, 1f);
            tbRt.anchorMax = new Vector2(0.5f, 1f);
            tbRt.pivot = new Vector2(0.5f, 1f);
            tbRt.anchoredPosition = new Vector2(0f, -14f);
            tbRt.sizeDelta = new Vector2(1820f, 78f);
            Image tbImg = topBar.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(tbImg, CartoonUITheme.NavyPanel, pill: true, shadowOffsetY: -6f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);

            TextMeshProUGUI titleTxt = CartoonUITheme.CreateComicText("BuildTitle", topBar.transform,
                new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(30f, 6f), new Vector2(460f, -6f),
                LocalizationManager.TranslateText("BUILD YOUR ARENA!"),
                30f, CartoonUITheme.SunGold, TextAlignmentOptions.MidlineLeft, true, false);
            titleTxt.enableWordWrapping = false;
            titleTxt.enableAutoSizing = true;
            titleTxt.fontSizeMin = 20f;
            titleTxt.fontSizeMax = 30f;

            // Countdown Timer Pill in exact center
            GameObject timerPill = new GameObject("BuildTimerPill", typeof(RectTransform));
            timerPill.transform.SetParent(topBar.transform, false);
            RectTransform tRt = timerPill.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0.5f, 0.5f);
            tRt.anchorMax = new Vector2(0.5f, 0.5f);
            tRt.pivot = new Vector2(0.5f, 0.5f);
            tRt.anchoredPosition = new Vector2(-110f, 0f);
            tRt.sizeDelta = new Vector2(148f, 56f);
            _timerBg = timerPill.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(_timerBg, CartoonUITheme.ArcadeBlue, pill: true, shadowOffsetY: -4f, addInkBorder: true);
            _timerText = CartoonUITheme.CreateComicText("TimerTxt", timerPill.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                "45s", 34f, Color.white, TextAlignmentOptions.Center, true, false);

            // Right Action Buttons: RANDOMIZE & START NOW!
            CartoonUITheme.CreateComicButton("RandomPresetBtn", topBar.transform,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-248f, 0f), new Vector2(204f, 52f),
                CartoonUITheme.RoyalPurple, LocalizationManager.TranslateText("RANDOMIZE"), 19f, Color.white,
                ApplyRandomPresetNow, out _, out TextMeshProUGUI randTxt, pill: true, shadowY: -4f);
            if (randTxt != null) { randTxt.enableWordWrapping = false; randTxt.enableAutoSizing = true; randTxt.fontSizeMin = 13f; randTxt.fontSizeMax = 19f; }

            CartoonUITheme.CreateComicButton("StartMatchNowBtn", topBar.transform,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-26f, 0f), new Vector2(208f, 52f),
                CartoonUITheme.Emerald, LocalizationManager.TranslateText("START NOW!"), 21f, Color.white,
                ForceFinishBuildPhaseNow, out _, out TextMeshProUGUI startTxt, pill: true, shadowY: -4f);
            if (startTxt != null) { startTxt.enableWordWrapping = false; startTxt.enableAutoSizing = true; startTxt.fontSizeMin = 14f; startTxt.fontSizeMax = 21f; }

            RebuildStatusPills();

            // 2. Controls Legend Ribbon right above Bottom Palette
            GameObject legendObj = new GameObject("CreativeControlsLegend", typeof(RectTransform));
            legendObj.transform.SetParent(_hudCanvasObj.transform, false);
            RectTransform lgRt = legendObj.GetComponent<RectTransform>();
            lgRt.anchorMin = new Vector2(0.5f, 0f);
            lgRt.anchorMax = new Vector2(0.5f, 0f);
            lgRt.pivot = new Vector2(0.5f, 0f);
            lgRt.anchoredPosition = new Vector2(0f, 126f);
            lgRt.sizeDelta = new Vector2(1560f, 38f);
            Image lgBg = legendObj.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(lgBg, new Color(0.06f, 0.08f, 0.16f, 0.90f), pill: true, shadowOffsetY: -3f, addInkBorder: true);
            _selectedPieceBannerText = CartoonUITheme.CreateComicText("LegendTxt", legendObj.transform,
                Vector2.zero, Vector2.one, new Vector2(20f, 0f), new Vector2(-20f, 0f),
                LocalizationManager.TranslateText("CREATIVE_CONTROLS_HINT"),
                17f, CartoonUITheme.CreamCard, TextAlignmentOptions.Center, true, false);
            _selectedPieceBannerText.enableWordWrapping = false;
            _selectedPieceBannerText.enableAutoSizing = true;
            _selectedPieceBannerText.fontSizeMin = 12f;
            _selectedPieceBannerText.fontSizeMax = 17f;

            // 3. Bottom 12-Piece Palette Strip (clickable + shows P1-P4 live cursor tags!)
            GameObject palBar = new GameObject("CreativePaletteBar", typeof(RectTransform));
            palBar.transform.SetParent(_hudCanvasObj.transform, false);
            RectTransform pbRt = palBar.GetComponent<RectTransform>();
            pbRt.anchorMin = new Vector2(0.5f, 0f);
            pbRt.anchorMax = new Vector2(0.5f, 0f);
            pbRt.pivot = new Vector2(0.5f, 0f);
            pbRt.anchoredPosition = new Vector2(0f, 14f);
            pbRt.sizeDelta = new Vector2(1860f, 104f);
            Image pbImg = palBar.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(pbImg, CartoonUITheme.NavyPanel, pill: false, shadowOffsetY: -6f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);

            _paletteCardBgs = new Image[CreativeArenaEngine.PieceCount];
            _paletteBorders = new Image[CreativeArenaEngine.PieceCount];
            _paletteCursorTags = new TextMeshProUGUI[CreativeArenaEngine.PieceCount];

            const float cardW = 144f;
            const float cardH = 84f;
            const float gap = 9f;
            float totalW = CreativeArenaEngine.PieceCount * cardW + (CreativeArenaEngine.PieceCount - 1) * gap;
            float startX = -totalW * 0.5f + cardW * 0.5f;

            for (int i = 0; i < CreativeArenaEngine.PieceCount; i++)
            {
                CreativePieceId pieceId = (CreativePieceId)i;
                Color accent = CreativeArenaEngine.GetPieceAccentColor(pieceId);

                GameObject card = new GameObject($"PaletteCard_{pieceId}", typeof(RectTransform));
                card.transform.SetParent(palBar.transform, false);
                RectTransform cRt = card.GetComponent<RectTransform>();
                cRt.anchorMin = new Vector2(0.5f, 0.5f);
                cRt.anchorMax = new Vector2(0.5f, 0.5f);
                cRt.pivot = new Vector2(0.5f, 0.5f);
                cRt.anchoredPosition = new Vector2(startX + i * (cardW + gap), 0f);
                cRt.sizeDelta = new Vector2(cardW, cardH);

                Image cBg = card.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(cBg, CartoonUITheme.NavyPanelMid, pill: false, shadowOffsetY: -3f, addInkBorder: true);
                _paletteCardBgs[i] = cBg;
                Transform bTr = card.transform.Find("MB_ComicBorder");
                _paletteBorders[i] = bTr != null ? bTr.GetComponent<Image>() : null;

                // Top color swatch bar with short icon badge
                GameObject swatch = new GameObject("Swatch", typeof(RectTransform));
                swatch.transform.SetParent(card.transform, false);
                RectTransform sRt = swatch.GetComponent<RectTransform>();
                sRt.anchorMin = new Vector2(0f, 1f);
                sRt.anchorMax = new Vector2(1f, 1f);
                sRt.pivot = new Vector2(0.5f, 1f);
                sRt.anchoredPosition = new Vector2(0f, -5f);
                sRt.sizeDelta = new Vector2(-12f, 34f);
                Image sImg = swatch.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(sImg, accent, pill: true, shadowOffsetY: -2f, addInkBorder: true);

                TextMeshProUGUI badgeTxt = CartoonUITheme.CreateComicText("Badge", swatch.transform,
                    Vector2.zero, Vector2.one, new Vector2(6f, 0f), new Vector2(-6f, 0f),
                    CreativeArenaEngine.GetPieceShortBadge(pieceId), 16f,
                    (accent == CartoonUITheme.SunGold || pieceId == CreativePieceId.JumpPad) ? CartoonUITheme.InkNavy : Color.white,
                    TextAlignmentOptions.Center, true, false);
                badgeTxt.enableWordWrapping = false;
                badgeTxt.enableAutoSizing = true;
                badgeTxt.fontSizeMin = 11f;
                badgeTxt.fontSizeMax = 16f;

                // Piece Name
                TextMeshProUGUI nameTxt = CartoonUITheme.CreateComicText("Name", card.transform,
                    new Vector2(0f, 0f), new Vector2(1f, 0f),
                    new Vector2(6f, 16f), new Vector2(-6f, 42f),
                    LocalizationManager.TranslateText(CreativeArenaEngine.GetPieceDisplayKey(pieceId)),
                    13.5f, Color.white, TextAlignmentOptions.Center, true, false);
                nameTxt.enableWordWrapping = false;
                nameTxt.enableAutoSizing = true;
                nameTxt.fontSizeMin = 9.5f;
                nameTxt.fontSizeMax = 13.5f;

                // Active player cursor tags ("P1 P2") at bottom edge
                TextMeshProUGUI tagTxt = CartoonUITheme.CreateComicText("PlayerTags", card.transform,
                    new Vector2(0f, 0f), new Vector2(1f, 0f),
                    new Vector2(4f, 1f), new Vector2(-4f, 18f),
                    "", 12f, CartoonUITheme.SunGold, TextAlignmentOptions.Center, true, false);
                _paletteCursorTags[i] = tagTxt;

                Button btn = card.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                int capturedIdx = i;
                btn.onClick.AddListener(() =>
                {
                    if (_builders.Count > 0)
                    {
                        _builders[0].SelectedPiece = (CreativePieceId)capturedIdx;
                        _builders[0].IsReady = false;
                        PlayTickSfx(1.06f);
                    }
                });
            }

            // Disable EventSystem navigation so gamepad stick never steals UI button focus from our 3D cursors!
            Selectable[] sels = _hudCanvasObj.GetComponentsInChildren<Selectable>(true);
            for (int i = 0; i < sels.Length; i++)
            {
                if (sels[i] == null) continue;
                Navigation nav = sels[i].navigation;
                nav.mode = Navigation.Mode.None;
                sels[i].navigation = nav;
            }
        }

        private void RebuildStatusPills()
        {
            if (_hudCanvasObj == null) return;
            Transform topBar = _hudCanvasObj.transform.Find("CreativeTopBar");
            if (topBar == null) return;

            Transform oldGroup = topBar.Find("BuilderStatusGroup");
            if (oldGroup != null) Destroy(oldGroup.gameObject);

            GameObject grp = new GameObject("BuilderStatusGroup", typeof(RectTransform));
            grp.transform.SetParent(topBar, false);
            RectTransform gRt = grp.GetComponent<RectTransform>();
            gRt.anchorMin = new Vector2(0.5f, 0.5f);
            gRt.anchorMax = new Vector2(0.5f, 0.5f);
            gRt.pivot = new Vector2(0f, 0.5f);
            gRt.anchoredPosition = new Vector2(-18f, 0f);
            gRt.sizeDelta = new Vector2(460f, 52f);

            float pillW = _builders.Count <= 2 ? 185f : 110f;
            float gap = 8f;
            for (int i = 0; i < _builders.Count; i++)
            {
                BuilderCursorSlot b = _builders[i];
                GameObject pill = new GameObject($"StatusPill_P{b.SlotIndex + 1}", typeof(RectTransform));
                pill.transform.SetParent(grp.transform, false);
                RectTransform pRt = pill.GetComponent<RectTransform>();
                pRt.anchorMin = new Vector2(0f, 0.5f);
                pRt.anchorMax = new Vector2(0f, 0.5f);
                pRt.pivot = new Vector2(0f, 0.5f);
                pRt.anchoredPosition = new Vector2(i * (pillW + gap), 0f);
                pRt.sizeDelta = new Vector2(pillW, 44f);
                Image pBg = pill.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(pBg, b.AccentColor, pill: true, shadowOffsetY: -3f, addInkBorder: true);
                TextMeshProUGUI pTxt = CartoonUITheme.CreateComicText("Txt", pill.transform,
                    Vector2.zero, Vector2.one, new Vector2(8f, 0f), new Vector2(-8f, 0f),
                    $"P{b.SlotIndex + 1}", 16f, Color.white, TextAlignmentOptions.Center, true, false);
                pTxt.enableWordWrapping = false;
                pTxt.enableAutoSizing = true;
                pTxt.fontSizeMin = 11f;
                pTxt.fontSizeMax = 16f;
                b.StatusPillBg = pBg;
                b.StatusPillText = pTxt;
            }
        }

        private void UpdateCreativeHudVisuals()
        {
            if (_timerText != null && _timerBg != null)
            {
                int secs = Mathf.Max(0, Mathf.CeilToInt(BuildTimeRemaining));
                _timerText.text = $"{secs}s";
                bool urgent = secs <= 8;
                _timerBg.color = urgent
                    ? ((secs % 2 == 0) ? CartoonUITheme.HotCrimson : CartoonUITheme.HotOrange)
                    : CartoonUITheme.ArcadeBlue;
            }

            string readyWord = LocalizationManager.TranslateText("READY!");
            string buildWord = LocalizationManager.TranslateText("BUILDING");
            for (int i = 0; i < _builders.Count; i++)
            {
                BuilderCursorSlot b = _builders[i];
                if (b.StatusPillBg != null)
                    b.StatusPillBg.color = b.IsReady ? CartoonUITheme.Emerald : b.AccentColor;
                if (b.StatusPillText != null)
                {
                    b.StatusPillText.text = _builders.Count <= 2
                        ? $"P{b.SlotIndex + 1}: {(b.IsReady ? readyWord : buildWord)}"
                        : $"P{b.SlotIndex + 1} {(b.IsReady ? "OK" : "...")}";
                    b.StatusPillText.color = (!b.IsReady && b.SlotIndex == 2) ? CartoonUITheme.InkNavy : Color.white;
                }
            }

            if (_paletteCardBgs == null) return;
            for (int p = 0; p < CreativeArenaEngine.PieceCount; p++)
            {
                CreativePieceId pid = (CreativePieceId)p;
                string tags = "";
                Color highlightCol = CartoonUITheme.NavyPanelMid;
                bool anySelected = false;
                for (int i = 0; i < _builders.Count; i++)
                {
                    if (_builders[i].SelectedPiece == pid)
                    {
                        if (!anySelected)
                        {
                            anySelected = true;
                            highlightCol = _builders[i].AccentColor;
                        }
                        tags += (tags.Length > 0 ? " " : "") + $"P{_builders[i].SlotIndex + 1}";
                    }
                }

                if (_paletteCardBgs[p] != null)
                {
                    _paletteCardBgs[p].color = anySelected
                        ? Color.Lerp(CartoonUITheme.NavyPanelMid, highlightCol, 0.38f)
                        : CartoonUITheme.NavyPanelMid;
                    _paletteCardBgs[p].transform.localScale = anySelected ? Vector3.one * 1.06f : Vector3.one;
                }
                if (_paletteBorders[p] != null)
                    _paletteBorders[p].color = anySelected ? CartoonUITheme.SunGold : CartoonUITheme.InkNavy;
                if (_paletteCursorTags[p] != null)
                    _paletteCursorTags[p].text = tags;
            }
        }

        // =========================================================================
        // ONLINE SYNC HELPERS
        // =========================================================================

        private void BroadcastCellUpdateIfHost(int cellIndex)
        {
            var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
            if (onlineNet == null || !onlineNet.IsHost || Blueprint == null) return;

            CreativeCellData cell = Blueprint.GetCellByIndex(cellIndex);
            onlineNet.RecordAndBroadcastWorldObject(new OnlineWorldObjectPacket
            {
                Action = OnlineWorldObjectAction.CreativeCellUpdate,
                NetId = cell.PackWithCellIndex(cellIndex),
                SubType = (byte)cellIndex,
                Position = _arenaCenter,
                Rotation = Quaternion.identity,
                ExtraFloat = BuildTimeRemaining
            });
        }

        private void BroadcastFullGridIfHost()
        {
            var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
            if (onlineNet == null || !onlineNet.IsHost || Blueprint == null) return;

            for (int i = 0; i < CreativeArenaEngine.CellCount; i++)
                BroadcastCellUpdateIfHost(i);

            onlineNet.RecordAndBroadcastWorldObject(new OnlineWorldObjectPacket
            {
                Action = OnlineWorldObjectAction.CreativePhaseState,
                SubType = IsBuildPhaseActive ? (byte)0 : (byte)1,
                Position = _arenaCenter,
                Rotation = Quaternion.identity,
                ExtraFloat = BuildTimeRemaining
            });
        }

        // =========================================================================
        // PROCEDURAL TILE TEXTURES & PRIMITIVE HELPERS
        // =========================================================================

        private static Texture2D BuildTarmacTileTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "CreativeTarmacTileTex", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            Color asphalt = new Color(0.26f, 0.29f, 0.36f, 1f);
            Color asphaltLight = new Color(0.31f, 0.34f, 0.42f, 1f);
            Color borderCream = new Color(0.96f, 0.92f, 0.82f, 1f);
            Color borderRed = new Color(0.92f, 0.26f, 0.24f, 1f);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1);
                    float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                    if (edge < 0.055f)
                    {
                        bool stripe = (((int)((u + v) * 8f)) & 1) == 0;
                        px[y * size + x] = stripe ? borderCream : borderRed;
                    }
                    else
                    {
                        bool grid = Mathf.Abs(u - 0.5f) < 0.012f || Mathf.Abs(v - 0.5f) < 0.012f;
                        px[y * size + x] = grid ? asphaltLight : asphalt;
                    }
                }
            }
            tex.SetPixels(px);
            tex.Apply(true, false);
            return tex;
        }

        private static Texture2D BuildIceTileTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "CreativeIceTileTex", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            Color iceA = new Color(0.56f, 0.88f, 0.99f, 1f);
            Color iceB = new Color(0.76f, 0.95f, 1.00f, 1f);
            Color frost = new Color(0.94f, 0.99f, 1.00f, 1f);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1);
                    float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                    bool streak = Mathf.Abs((u + v * 0.65f) % 0.34f - 0.17f) < 0.025f;
                    px[y * size + x] = edge < 0.06f ? frost : (streak ? iceB : iceA);
                }
            }
            tex.SetPixels(px);
            tex.Apply(true, false);
            return tex;
        }

        private static Texture2D BuildObsidianTileTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "CreativeObsidianTileTex", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            Color rock = new Color(0.18f, 0.14f, 0.18f, 1f);
            Color magma = new Color(1.00f, 0.42f, 0.06f, 1f);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1);
                    float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                    float diag = Mathf.Min(Mathf.Abs(u - v), Mathf.Abs(u + v - 1f));
                    px[y * size + x] = (edge < 0.05f || diag < 0.026f) ? magma : rock;
                }
            }
            tex.SetPixels(px);
            tex.Apply(true, false);
            return tex;
        }

        private static Texture2D BuildFallingTileTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "CreativeFallingTileTex", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            Color slate = new Color(0.18f, 0.24f, 0.34f, 1f);
            Color emerald = new Color(0.14f, 0.84f, 0.50f, 1f);
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1);
                    float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                    bool warnChevron = edge >= 0.06f && edge < 0.12f && ((((int)((u + v) * 10f)) & 1) == 0);
                    px[y * size + x] = (edge < 0.05f || warnChevron) ? emerald : slate;
                }
            }
            tex.SetPixels(px);
            tex.Apply(true, false);
            return tex;
        }

        private static GameObject CreateDecoCube(string name, Transform parent, Vector3 localPos, Quaternion localRot, Vector3 scale, Material mat, bool castShadows = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = scale;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            if (!castShadows)
            {
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            return go;
        }

        private static GameObject CreateDecoCylinder(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool castShadows = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            if (!castShadows)
            {
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            return go;
        }

        private static GameObject CreateDecoSphere(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        private static void PlayPlaceSfx(float pitch)
        {
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("MenuClick_SFX", pitch);
        }

        private static void PlayTickSfx(float pitch)
        {
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("MenuHover_SFX", pitch);
        }
    }
}
