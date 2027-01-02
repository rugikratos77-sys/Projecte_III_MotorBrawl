using System;
using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.Derby;
using MotorBrawl.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MotorBrawl.Race
{
    /// <summary>
    /// F-250: Live Race Mode Neon Turbo Strip placed on the Creative Race Circuit!
    /// Launches cars forward along the track direction once the 3-2-1 countdown finishes.
    /// </summary>
    public sealed class RaceCreativeTurboBehaviour : MonoBehaviour
    {
        public float BoostSpeed = 34.5f;
        private readonly Dictionary<int, float> _cooldowns = new Dictionary<int, float>();

        private void OnTriggerEnter(Collider other) => TryBoost(other);
        private void OnTriggerStay(Collider other) => TryBoost(other);

        private void TryBoost(Collider other)
        {
            if (other == null) return;
            if (RaceCircuitManager.Instance == null || !RaceCircuitManager.Instance.HasRaceMatchStarted()) return;
            PlayerVehicleScript car = other.GetComponentInParent<PlayerVehicleScript>();
            if (car == null || car.vehicleRB == null || car.vehicleRB.isKinematic || !car.raceStarted) return;

            int id = car.GetInstanceID();
            float now = Time.time;
            if (_cooldowns.TryGetValue(id, out float nextAllowed) && now < nextAllowed) return;
            _cooldowns[id] = now + 0.70f;

            Vector3 dir = transform.forward;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = Vector3.right;
            dir.Normalize();

            car.vehicleRB.velocity = new Vector3(dir.x * BoostSpeed, Mathf.Max(car.vehicleRB.velocity.y, 1.0f), dir.z * BoostSpeed);
            DerbyArenaManager.SpawnDerbySparkBurst(car.transform.position + Vector3.up * 0.6f, CartoonUITheme.ArcadeBlue, CartoonUITheme.SunGold, 16, 13f);
            RaceCircuitManager.TriggerCameraShake(0.30f, 0.14f);
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Boost_SFX", 1.20f);
        }
    }

    /// <summary>
    /// F-250: Live Race Mode Jump Pad launching racers skyward + forward along the circuit!
    /// </summary>
    public sealed class RaceCreativeJumpBehaviour : MonoBehaviour
    {
        public float LaunchUp = 13.8f;
        public float LaunchForward = 24.0f;
        private readonly Dictionary<int, float> _cooldowns = new Dictionary<int, float>();

        private void OnTriggerEnter(Collider other) => TryJump(other);
        private void OnTriggerStay(Collider other) => TryJump(other);

        private void TryJump(Collider other)
        {
            if (other == null) return;
            if (RaceCircuitManager.Instance == null || !RaceCircuitManager.Instance.HasRaceMatchStarted()) return;
            PlayerVehicleScript car = other.GetComponentInParent<PlayerVehicleScript>();
            if (car == null || car.vehicleRB == null || car.vehicleRB.isKinematic || !car.raceStarted) return;

            int id = car.GetInstanceID();
            float now = Time.time;
            if (_cooldowns.TryGetValue(id, out float nextAllowed) && now < nextAllowed) return;
            _cooldowns[id] = now + 0.85f;

            Vector3 fwd = transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.right;
            fwd.Normalize();

            Vector3 cur = car.vehicleRB.velocity;
            float fwdSpeed = Mathf.Max(LaunchForward, Vector3.Dot(new Vector3(cur.x, 0f, cur.z), fwd));
            car.vehicleRB.velocity = new Vector3(fwd.x * fwdSpeed, LaunchUp, fwd.z * fwdSpeed);
            DerbyArenaManager.SpawnDerbySparkBurst(car.transform.position + Vector3.up * 0.5f, CartoonUITheme.SunGold, CartoonUITheme.HotOrange, 18, 12f);
            RaceCircuitManager.TriggerCameraShake(0.36f, 0.16f);
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Boost_SFX", 1.32f);
        }
    }

    /// <summary>
    /// F-250: Live Race Mode Pinball Bumper Pillar bouncing cars dynamically off the pillar!
    /// </summary>
    public sealed class RaceCreativeBumperBehaviour : MonoBehaviour
    {
        public float BounceForce = 15.0f;
        public Transform VisualRoot;
        private float _popTimer;
        private readonly Dictionary<int, float> _cooldowns = new Dictionary<int, float>();

        private void Update()
        {
            if (_popTimer > 0f && VisualRoot != null)
            {
                _popTimer = Mathf.Max(0f, _popTimer - Time.deltaTime);
                float s = 1f + Mathf.Sin((_popTimer / 0.20f) * Mathf.PI) * 0.24f;
                VisualRoot.localScale = new Vector3(s, 1f / Mathf.Sqrt(s), s);
                if (_popTimer <= 0f) VisualRoot.localScale = Vector3.one;
            }
        }

        private void OnCollisionEnter(Collision col)
        {
            if (col == null || col.collider == null) return;
            if (RaceCircuitManager.Instance == null || !RaceCircuitManager.Instance.HasRaceMatchStarted()) return;
            PlayerVehicleScript car = col.collider.GetComponentInParent<PlayerVehicleScript>();
            if (car == null || car.vehicleRB == null || car.vehicleRB.isKinematic || !car.raceStarted) return;

            int id = car.GetInstanceID();
            float now = Time.time;
            if (_cooldowns.TryGetValue(id, out float nextAllowed) && now < nextAllowed) return;
            _cooldowns[id] = now + 0.35f;

            Vector3 away = car.transform.position - transform.position;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = transform.right;
            away.Normalize();

            car.vehicleRB.velocity = new Vector3(away.x * BounceForce, Mathf.Max(car.vehicleRB.velocity.y, 2.8f), away.z * BounceForce);
            _popTimer = 0.20f;
            DerbyArenaManager.SpawnDerbySparkBurst(transform.position + Vector3.up * 1.1f, CartoonUITheme.HotCrimson, CartoonUITheme.SunGold, 18, 12f);
            RaceCircuitManager.TriggerCameraShake(0.40f, 0.16f);
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Collision_SFX", 1.18f);
        }
    }

    /// <summary>
    /// F-250: Live Race Mode Volcano Magma Geyser cycling Idle -> Warning -> Erupt once the race begins!
    /// </summary>
    public sealed class RaceCreativeGeyserBehaviour : MonoBehaviour
    {
        public float PhaseOffset;
        public Transform PlumeVisual;
        public Renderer RingRenderer;
        public Material IdleMat;
        public Material WarnMat;
        public Material EruptMat;

        private const float CycleSeconds = 7.4f;
        private const float WarnStart = 3.6f;
        private const float EruptStart = 5.2f;
        private float _clock;
        private readonly Dictionary<int, float> _cooldowns = new Dictionary<int, float>();

        private void Start()
        {
            _clock = PhaseOffset % CycleSeconds;
        }

        private void Update()
        {
            if (RaceCircuitManager.Instance == null || !RaceCircuitManager.Instance.HasRaceMatchStarted())
            {
                if (PlumeVisual != null && PlumeVisual.gameObject.activeSelf) PlumeVisual.gameObject.SetActive(false);
                if (RingRenderer != null && IdleMat != null) RingRenderer.sharedMaterial = IdleMat;
                return;
            }

            _clock = (_clock + Time.deltaTime) % CycleSeconds;
            if (_clock < WarnStart)
            {
                if (PlumeVisual != null && PlumeVisual.gameObject.activeSelf) PlumeVisual.gameObject.SetActive(false);
                if (RingRenderer != null && IdleMat != null) RingRenderer.sharedMaterial = IdleMat;
            }
            else if (_clock < EruptStart)
            {
                if (PlumeVisual != null && PlumeVisual.gameObject.activeSelf) PlumeVisual.gameObject.SetActive(false);
                if (RingRenderer != null)
                    RingRenderer.sharedMaterial = ((int)(_clock * 10f) % 2 == 0) ? WarnMat : EruptMat;
            }
            else
            {
                if (RingRenderer != null && EruptMat != null) RingRenderer.sharedMaterial = EruptMat;
                if (PlumeVisual != null)
                {
                    if (!PlumeVisual.gameObject.activeSelf) PlumeVisual.gameObject.SetActive(true);
                    float pulse = 1.0f + Mathf.Sin(_clock * 32f) * 0.14f;
                    PlumeVisual.localScale = new Vector3(2.2f * pulse, 5.4f * pulse, 2.2f * pulse);
                }

                var cars = FindObjectsOfType<PlayerVehicleScript>();
                float now = Time.time;
                for (int i = 0; i < cars.Length; i++)
                {
                    PlayerVehicleScript car = cars[i];
                    if (car == null || !car.gameObject.activeInHierarchy || car.vehicleRB == null || car.vehicleRB.isKinematic || !car.raceStarted)
                        continue;
                    Vector3 d = car.transform.position - transform.position;
                    d.y = 0f;
                    if (d.magnitude > 3.1f || car.transform.position.y > 4.5f) continue;

                    int id = car.GetInstanceID();
                    if (_cooldowns.TryGetValue(id, out float nextAllowed) && now < nextAllowed) continue;
                    _cooldowns[id] = now + 1.4f;

                    Vector3 push = d.sqrMagnitude > 0.04f ? d.normalized : transform.forward;
                    car.vehicleRB.velocity = new Vector3(push.x * 11.5f, 15.2f, push.z * 11.5f);
                    DerbyArenaManager.SpawnDerbySparkBurst(transform.position + Vector3.up * 1.4f, CartoonUITheme.HotOrange, CartoonUITheme.SunGold, 26, 14f);
                    RaceCircuitManager.TriggerCameraShake(0.55f, 0.22f);
                }
            }
        }
    }

    /// <summary>
    /// F-250: Sculpted 3D Porcelain Flushing Toilet Trap ("VÀTER TRAMPA") placed right on the Race Circuit!
    /// Swirls water, pulls its golden chrome flush lever, erupts a cartoon water fountain, plays splash+flush SFX,
    /// and blasts nearby racers spinning skyward!
    /// </summary>
    public sealed class RaceCreativeToiletBehaviour : MonoBehaviour
    {
        public Transform WaterDisc;
        public Transform FlushLeverPivot;
        public AudioSource AudioSrc;
        public AudioClip SplashClip;
        public AudioClip FlushClip;

        private const float TriggerRadius = 3.0f;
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

            if (RaceCircuitManager.Instance == null || !RaceCircuitManager.Instance.HasRaceMatchStarted())
                return;

            var cars = FindObjectsOfType<PlayerVehicleScript>();
            float now = Time.time;
            for (int i = 0; i < cars.Length; i++)
            {
                PlayerVehicleScript car = cars[i];
                if (car == null || !car.gameObject.activeInHierarchy || car.vehicleRB == null || car.vehicleRB.isKinematic || !car.raceStarted)
                    continue;
                Vector3 d = car.transform.position - transform.position;
                d.y = 0f;
                if (d.magnitude > TriggerRadius || car.transform.position.y > 4.2f) continue;

                int id = car.GetInstanceID();
                if (_cooldowns.TryGetValue(id, out float nextAllowed) && now < nextAllowed) continue;
                _cooldowns[id] = now + 1.55f;

                Vector3 pushDir = d.sqrMagnitude > 0.04f ? d.normalized : transform.forward;
                car.vehicleRB.velocity = new Vector3(pushDir.x * 15.5f, 14.8f, pushDir.z * 15.5f);
                car.vehicleRB.angularVelocity += new Vector3(0f, 10.5f, 0f);
                car.ApplyDerbyKnockbackStun(0.32f);

                _flushAnimTimer = 1.15f;
                ToiletArenaBuilder.SpawnWaterSplashBurst(transform.position + Vector3.up * 1.35f, 40, 14f, 0.90f);
                RaceCircuitManager.TriggerCameraShake(0.60f, 0.24f);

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
    /// F-250: Respawning Extra Item Box or TNT Barrel station placed on the Creative Race Circuit!
    /// </summary>
    public sealed class RaceCreativeRespawnStationBehaviour : MonoBehaviour
    {
        public GameObject Prefab;
        public float RespawnInterval = 6.5f;
        public float SpawnYOffset = 1.25f;
        public bool IsItemBox;

        private GameObject _activeInstance;
        private float _respawnTimer;
        private bool _spawnedInitial;

        private void Update()
        {
            if (RaceCircuitManager.Instance == null || !RaceCircuitManager.Instance.HasRaceMatchStarted())
                return;

            bool isOnlineClient = MotorBrawl.Online.OnlineMultiplayerManager.Instance != null
                && MotorBrawl.Online.OnlineMultiplayerManager.Instance.IsClientOnly;
            if (isOnlineClient && IsItemBox)
                return;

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
            if (IsItemBox && RaceCircuitManager.Instance != null)
            {
                _activeInstance = RaceCircuitManager.Instance.SpawnCreativeRaceBoxAt(pos);
            }
            else if (Prefab != null)
            {
                _activeInstance = Instantiate(Prefab, pos, Quaternion.identity, transform);
            }
        }
    }

    /// <summary>
    /// F-250: Collaborative 22-Second Arcade Creative Race Circuit ("CIRCUIT CREATIU") controller!
    /// - Runs a snappy pre-race 22s collaborative Build Phase over 24 spline stations x 3 lanes (72 spots)
    ///   around the 3-lap Grand Prix circuit.
    /// - Simultaneous 1-4 Gamepads + Keyboard/Mouse on P1 + Online Host/Client live sync:
    ///   [STICK/DPAD] zip around track stations & lanes, [A] Drop (+auto-deals fresh piece!), [Y/RB] Swap piece,
    ///   [X] Erase, [START/B] Ready!
    /// - Seamlessly drops straight into the 3-lap Grand Prix race on the exact custom circuit players built!
    /// - Registers 100% of generated Materials & AudioClips into ownedAssets (0 leaks!).
    /// </summary>
    public sealed class CreativeRaceController : MonoBehaviour
    {
        public static CreativeRaceController Instance { get; private set; }
        public static bool IsBuildPhaseActiveStatic => Instance != null && Instance.IsBuildPhaseActive;

        public bool IsBuildPhaseActive { get; private set; }
        public float BuildTimeRemaining { get; private set; }
        public CreativeRaceEngine.CreativeRaceBlueprint Blueprint { get; private set; }
        public int ActiveBuilderCount => _builders.Count;

        private RaceCircuitManager _raceManager;
        private GameObject _circuitRoot;
        private PlayersManager _playersManager;
        private TutorialWindow _tutorialWindow;
        private List<UnityEngine.Object> _ownedAssets;
        private Func<string, Color, float, bool, Material> _getSolidMat;

        private GameObject _explosiveBarrelPrefab;
        private GameObject _puddlePrefab;

        private readonly GameObject[] _spotRoots = new GameObject[CreativeRaceEngine.TotalSpotCount];
        private readonly float[] _spotPopTimers = new float[CreativeRaceEngine.TotalSpotCount];
        private GameObject _spotsOverlayRoot;
        private GameObject _cursorsRoot;
        private AudioSource _sfxSource;
        private AudioClip _toiletSplashClip;
        private AudioClip _toiletFlushClip;
        private System.Random _rng;

        private Material _geyserPlumeMat;

        private sealed class BuilderCursorSlot
        {
            public int SlotIndex;
            public int DeviceId = -1;
            public bool AcceptKeyboardMouse;
            public int StationIdx;
            public int LaneIdx = 1;
            public CreativeRacePieceId SelectedPiece = CreativeRacePieceId.TurboStrip;
            public CreativeRacePieceId NextPiece = CreativeRacePieceId.FlushToilet;
            public float HandPopTimer;
            public bool IsReady;
            public Color AccentColor;

            public int LastMoveX;
            public int LastMoveZ;
            public float NextRepeatTime;
            public bool PrevPlace;
            public bool PrevErase;
            public bool PrevSwap;
            public bool PrevReady;
            public bool PrevRandom;

            public GameObject CursorRoot;
            public GameObject GhostRoot;
            public CreativeRacePieceId GhostBuiltPiece = (CreativeRacePieceId)255;
            public Material CursorFrameMat;
            public Material GhostMat;
            public TextMeshPro CursorLabel;

            public Image StatusPillBg;
            public TextMeshProUGUI StatusPillText;
            public RectTransform HandCardRect;
            public Image HandCardBorder;
            public Image HandPieceSwatchBg;
            public TextMeshProUGUI HandPieceBadgeTxt;
            public TextMeshProUGUI HandPieceNameTxt;
            public Image HandNextBg;
            public TextMeshProUGUI HandNextTxt;
        }

        private readonly List<BuilderCursorSlot> _builders = new List<BuilderCursorSlot>(4);

        private GameObject _hudCanvasObj;
        private TextMeshProUGUI _timerText;
        private Image _timerBg;
        private GameObject _handCardsContainer;
        private float _lastTickSecond = -1f;
        private bool _initialized;

        private static readonly Color[] SlotColors =
        {
            new Color(1.00f, 0.30f, 0.24f, 1f), // P1 Crimson-Red
            new Color(0.18f, 0.68f, 1.00f, 1f), // P2 Arcade Blue
            new Color(1.00f, 0.84f, 0.14f, 1f), // P3 Sun Gold
            new Color(0.16f, 0.86f, 0.48f, 1f)  // P4 Emerald
        };

        public CreativeRacePieceId GetBuilderSelectedPiece(int slotIndex)
        {
            for (int i = 0; i < _builders.Count; i++)
            {
                if (_builders[i].SlotIndex == slotIndex)
                    return _builders[i].SelectedPiece;
            }
            return CreativeRacePieceId.TurboStrip;
        }

        public void Initialize(
            RaceCircuitManager raceManager,
            GameObject circuitRoot,
            PlayersManager playersManager,
            List<UnityEngine.Object> ownedAssets,
            Func<string, Color, float, bool, Material> getSolidMat)
        {
            Instance = this;
            _raceManager = raceManager;
            _circuitRoot = circuitRoot;
            _playersManager = playersManager;
            _ownedAssets = ownedAssets;
            _getSolidMat = getSolidMat;
            _rng = new System.Random(Environment.TickCount ^ 20270101);

            _explosiveBarrelPrefab = Resources.Load<GameObject>("Prefabs/Obstacles/ExplosiveBarrel");
            _puddlePrefab = Resources.Load<GameObject>("Prefabs/Obstacles/Puddle");

            Blueprint = new CreativeRaceEngine.CreativeRaceBlueprint();
            BuildTimeRemaining = CreativeRaceEngine.DefaultBuildDuration;
            IsBuildPhaseActive = true;

            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.loop = false;
            AudioManager.ConfigureExternalSfxSource(_sfxSource, 0.28f);

            _toiletSplashClip = ToiletArenaBuilder.SynthesizeWaterSplashClip();
            _toiletFlushClip = ToiletArenaBuilder.SynthesizeToiletFlushClip();
            _ownedAssets.Add(_toiletSplashClip);
            _ownedAssets.Add(_toiletFlushClip);

            _geyserPlumeMat = CreateTransparentMat(new Color(1.00f, 0.44f, 0.06f, 0.82f));

            BuildTrackSpotsOverlay();

            _tutorialWindow = FindObjectOfType<TutorialWindow>(true);
            if (_tutorialWindow != null)
                _tutorialWindow.DeferForCreativeBuildPhase();

            InitBuilderCursors();
            BuildCreativeRaceHud();
            FreezeCarsForBuildPhase(true);

            _initialized = true;
            BroadcastFullBlueprintIfHost();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_hudCanvasObj != null) Destroy(_hudCanvasObj);
            if (_cursorsRoot != null) Destroy(_cursorsRoot);
            if (_spotsOverlayRoot != null) Destroy(_spotsOverlayRoot);
        }

        public DerbyCameraRigTarget GetBuildCameraRig()
        {
            return CreativeRaceEngine.ComputeBuildCameraRig();
        }

        public bool IsPointOnPlacedIce(Vector3 worldPos)
        {
            return Blueprint != null && Blueprint.IsPointOnPlacedIce(worldPos);
        }

        // =========================================================================
        // PUBLIC PROGRAMMATIC API (UI Buttons, Online Sync & Tests)
        // =========================================================================

        public bool PlacePieceAt(int stationIndex, int laneIndex, CreativeRacePieceId piece, bool broadcast = true)
        {
            if (Blueprint == null || piece == CreativeRacePieceId.None) return false;
            int spotIdx = CreativeRaceEngine.ToSpotIndex(stationIndex, laneIndex);

            bool isOnlineClient = MotorBrawl.Online.OnlineMultiplayerManager.Instance != null
                && MotorBrawl.Online.OnlineMultiplayerManager.Instance.IsClientOnly;
            if (isOnlineClient && broadcast)
            {
                int packedReq = CreativeRaceEngine.PackSpotUpdate(spotIdx, piece) | (1 << 24);
                MotorBrawl.Online.OnlineMultiplayerManager.Instance.SendClientCreativeEdit(packedReq);
            }

            if (!Blueprint.TryPlace(stationIndex, laneIndex, piece))
                return false;

            RebuildSingleSpotVisual(spotIdx, withPop: true);
            if (broadcast && !isOnlineClient)
                BroadcastSpotUpdateIfHost(spotIdx);
            return true;
        }

        public bool EraseSpotAt(int stationIndex, int laneIndex, bool broadcast = true)
        {
            if (Blueprint == null) return false;
            int spotIdx = CreativeRaceEngine.ToSpotIndex(stationIndex, laneIndex);

            bool isOnlineClient = MotorBrawl.Online.OnlineMultiplayerManager.Instance != null
                && MotorBrawl.Online.OnlineMultiplayerManager.Instance.IsClientOnly;
            if (isOnlineClient && broadcast)
            {
                int packedReq = (spotIdx & 0xFF);
                MotorBrawl.Online.OnlineMultiplayerManager.Instance.SendClientCreativeEdit(packedReq);
            }

            if (!Blueprint.TryErase(stationIndex, laneIndex))
                return false;

            RebuildSingleSpotVisual(spotIdx, withPop: false);
            if (broadcast && !isOnlineClient)
                BroadcastSpotUpdateIfHost(spotIdx);
            return true;
        }

        public void ApplyRandomPresetNow()
        {
            if (!IsBuildPhaseActive || Blueprint == null) return;
            bool isOnlineClient = MotorBrawl.Online.OnlineMultiplayerManager.Instance != null
                && MotorBrawl.Online.OnlineMultiplayerManager.Instance.IsClientOnly;
            if (isOnlineClient) return;

            Blueprint.ApplyRandomChaosPreset(_rng);
            RebuildAllSpotsVisuals();
            BroadcastFullBlueprintIfHost();
            PlayPlaceSfx(1.22f);
        }

        public void ForceFinishBuildPhaseNow()
        {
            if (!IsBuildPhaseActive) return;
            FinishBuildPhase(broadcastIfHost: true);
        }

        public void ApplyNetworkSpotUpdate(int packedSpot)
        {
            if (Blueprint == null) return;
            CreativeRaceEngine.UnpackSpotUpdate(packedSpot, out int spotIdx, out CreativeRacePieceId piece);
            Blueprint.SetSpotDirect(spotIdx, piece);
            RebuildSingleSpotVisual(spotIdx, withPop: IsBuildPhaseActive);
        }

        public void ApplyNetworkPhaseState(byte phaseSubType, float remainingSeconds)
        {
            if (phaseSubType == 0)
            {
                if (IsBuildPhaseActive)
                    BuildTimeRemaining = Mathf.Clamp(remainingSeconds, 0f, CreativeRaceEngine.DefaultBuildDuration);
            }
            else if (phaseSubType == 1 && IsBuildPhaseActive)
            {
                FinishBuildPhase(broadcastIfHost: false);
            }
        }

        public void HandleHostClientEditRequest(int packedReq)
        {
            if (!IsBuildPhaseActive || Blueprint == null) return;
            bool isPlace = ((packedReq >> 24) & 1) != 0;
            CreativeRaceEngine.UnpackSpotUpdate(packedReq, out int spotIdx, out CreativeRacePieceId piece);
            CreativeRaceEngine.FromSpotIndex(spotIdx, out int st, out int ln);
            if (isPlace && piece != CreativeRacePieceId.None)
                PlacePieceAt(st, ln, piece, broadcast: true);
            else
                EraseSpotAt(st, ln, broadcast: true);
        }

        // =========================================================================
        // UPDATE LOOP: SIMULTANEOUS GAMEPAD + KEYBOARD + MOUSE BUILDING
        // =========================================================================

        private void Update()
        {
            if (!_initialized) return;

            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < CreativeRaceEngine.TotalSpotCount; i++)
            {
                if (_spotPopTimers[i] > 0f && _spotRoots[i] != null)
                {
                    _spotPopTimers[i] = Mathf.Max(0f, _spotPopTimers[i] - dt);
                    float u = 1f - (_spotPopTimers[i] / 0.22f);
                    float s = 0.70f + 0.30f * u + Mathf.Sin(u * Mathf.PI) * 0.16f;
                    _spotRoots[i].transform.localScale = new Vector3(s, s, s);
                    if (_spotPopTimers[i] <= 0f)
                        _spotRoots[i].transform.localScale = Vector3.one;
                }
            }

            if (!IsBuildPhaseActive) return;

            HoldCarsDuringBuildPhase();

            // F-269 (#14): Never let builder cursor, obstacle placement, or Ready bleed behind an open Pause menu!
            bool allReady = _builders.Count > 0;
            if (!InGameMenu.IsPauseOpenStatic)
            {
                CheckDropInGamepads();

                for (int i = 0; i < _builders.Count; i++)
                {
                    UpdateBuilderCursorInput(_builders[i], dt);
                    UpdateBuilderCursorVisual(_builders[i], dt);
                    if (!_builders[i].IsReady) allReady = false;
                }

                for (int i = 0; i < _builders.Count; i++)
                {
                    if (_builders[i].AcceptKeyboardMouse)
                    {
                        UpdateMouseTrackControls(_builders[i]);
                        break;
                    }
                }
            }
            else
            {
                allReady = false;
            }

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

            if (_spotsOverlayRoot != null) _spotsOverlayRoot.SetActive(false);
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
                        Position = Vector3.zero,
                        Rotation = Quaternion.identity,
                        ExtraFloat = 0f
                    });
                }
            }

            FreezeCarsForBuildPhase(false);
            if (_raceManager != null)
                _raceManager.RepositionCarsAfterCreativeBuild();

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
            int limit = Mathf.Min(4, _playersManager.players.Length);
            int gridIdx = 0;
            for (int i = 0; i < limit; i++)
            {
                Transform car = _playersManager.GetPlayer(i);
                if (car == null) continue;
                Rigidbody rb = car.GetComponent<Rigidbody>();
                PlayerVehicleScript pv = car.GetComponent<PlayerVehicleScript>();
                if (freeze)
                {
                    RaceCircuitEngine.ComputeStartingGridPose(gridIdx++, RaceMapType.CustomCircuit, out Vector3 sp, out Quaternion sr);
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
                        pv.SetCountdownGridAnchor(sp, sr);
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

            int limit = Mathf.Min(4, _playersManager.players.Length);
            int gridIdx = 0;
            for (int i = 0; i < limit; i++)
            {
                Transform car = _playersManager.GetPlayer(i);
                if (car == null || !car.gameObject.activeInHierarchy) continue;

                RaceCircuitEngine.ComputeStartingGridPose(gridIdx++, RaceMapType.CustomCircuit, out Vector3 sp, out Quaternion sr);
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
        // SIMULTANEOUS MULTI-GAMEPAD + KEYBOARD INPUT ROUTING
        // =========================================================================

        private void InitBuilderCursors()
        {
            _cursorsRoot = new GameObject("CreativeRaceCursors");
            _cursorsRoot.transform.SetParent(_circuitRoot.transform, false);
            _builders.Clear();

            var usedDevices = new HashSet<int>();
            var pads = Gamepad.all;
            int[] startStations = { 2, 8, 14, 20 };

            var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
            bool isOnline = onlineNet != null && onlineNet.IsOnlineSessionActive;

            if (isOnline)
            {
                int mySlot = Mathf.Clamp(onlineNet.LocalSlotIndex, 0, 3);
                int padId = pads.Count > 0 && pads[0] != null ? pads[0].deviceId : -1;
                CreateBuilderSlot(mySlot, padId, acceptKbMouse: true, startStations[mySlot], 1);
                return;
            }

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
                    bool usesKeyboard = false;
                    PlayerInputs pi = car.GetComponent<PlayerInputs>();
                    if (pi != null && pi.ControlData != null && pi.ControlData.Length > 0 && pi.ControlData[0] != null)
                    {
                        hasBoundControlData = true;
                        usesKeyboard = pi.UsesKeyboard();
                        if (!usesKeyboard)
                        {
                            int candidate = pi.ControlData[0].mainDeviceId;
                            if (FindGamepadById(candidate) != null && !usedDevices.Contains(candidate))
                            {
                                devId = candidate;
                                usedDevices.Add(devId);
                            }
                        }
                    }

                    // F-268 (#8): Only assign a fallback Gamepad when the slot has NO bound ControlData —
                    // NEVER steal P2's Gamepad for a Keyboard-bound P1!
                    if (devId < 0 && !hasBoundControlData)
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

                    if (humanSlotsFound > 0 && devId < 0 && !hasBoundControlData)
                        continue;

                    bool acceptKbMouse = hasBoundControlData ? usesKeyboard : (humanSlotsFound == 0);
                    CreateBuilderSlot(i, devId, acceptKbMouse: acceptKbMouse, startStations[i], 1);
                    humanSlotsFound++;
                }
            }

            if (humanSlotsFound == 0)
            {
                int padId = pads.Count > 0 && pads[0] != null ? pads[0].deviceId : -1;
                CreateBuilderSlot(0, padId, acceptKbMouse: true, startStations[0], 1);
            }
        }

        private void CheckDropInGamepads()
        {
            if (_builders.Count >= 4) return;
            var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
            if (onlineNet != null && onlineNet.IsOnlineSessionActive) return;

            var pads = Gamepad.all;
            int[] startStations = { 2, 8, 14, 20 };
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

                Vector2 ls = gp.leftStick.ReadValue();
                bool active = ls.sqrMagnitude > 0.30f || gp.dpad.ReadValue().sqrMagnitude > 0.25f
                    || gp.buttonSouth.isPressed || gp.buttonWest.isPressed || gp.buttonNorth.isPressed || gp.rightShoulder.isPressed;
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
                    CreateBuilderSlot(newIdx, gp.deviceId, acceptKbMouse: false, startStations[newIdx], 1);
                    RebuildStatusPills();
                    RebuildArcadeHandCards();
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

        private void CreateBuilderSlot(int slotIndex, int deviceId, bool acceptKbMouse, int startStation, int startLane)
        {
            Color col = SlotColors[Mathf.Clamp(slotIndex, 0, SlotColors.Length - 1)];
            CreativeRacePieceId[] starters =
            {
                CreativeRacePieceId.TurboStrip,
                CreativeRacePieceId.FlushToilet,
                CreativeRacePieceId.JumpRamp,
                CreativeRacePieceId.VolcanoVent
            };
            CreativeRacePieceId firstPiece = starters[slotIndex % starters.Length];
            CreativeRacePieceId nextPiece = CreativeRaceEngine.PickNextArcadePiece(firstPiece, _rng);

            var slot = new BuilderCursorSlot
            {
                SlotIndex = slotIndex,
                DeviceId = deviceId,
                AcceptKeyboardMouse = acceptKbMouse,
                StationIdx = ((startStation % CreativeRaceEngine.StationCount) + CreativeRaceEngine.StationCount) % CreativeRaceEngine.StationCount,
                LaneIdx = Mathf.Clamp(startLane, 0, CreativeRaceEngine.LaneCount - 1),
                SelectedPiece = firstPiece,
                NextPiece = nextPiece,
                AccentColor = col
            };

            GameObject root = new GameObject($"RaceBuilderCursor_P{slotIndex + 1}");
            root.transform.SetParent(_cursorsRoot.transform, false);
            slot.CursorRoot = root;

            slot.CursorFrameMat = CreateTransparentMat(new Color(col.r, col.g, col.b, 0.94f));
            slot.GhostMat = CreateTransparentMat(new Color(col.r, col.g, col.b, 0.54f));

            // Bold high-visibility aerial track bracket frame + glowing locator beacon!
            float halfW = 2.15f;
            float halfL = 3.15f;
            float thick = 0.56f;
            float h = 0.72f;
            CreateDecoCube("BarF", root.transform, new Vector3(0f, 0.42f,  halfL), Quaternion.identity, new Vector3(halfW * 2f + thick, h, thick), slot.CursorFrameMat, false);
            CreateDecoCube("BarB", root.transform, new Vector3(0f, 0.42f, -halfL), Quaternion.identity, new Vector3(halfW * 2f + thick, h, thick), slot.CursorFrameMat, false);
            CreateDecoCube("BarR", root.transform, new Vector3( halfW, 0.42f, 0f), Quaternion.identity, new Vector3(thick, h, halfL * 2f + thick), slot.CursorFrameMat, false);
            CreateDecoCube("BarL", root.transform, new Vector3(-halfW, 0.42f, 0f), Quaternion.identity, new Vector3(thick, h, halfL * 2f + thick), slot.CursorFrameMat, false);

            // Crisp floating world-space P1..P4 badge tilted toward the overhead camera
            GameObject lblObj = new GameObject("CursorBadge");
            lblObj.transform.SetParent(root.transform, false);
            lblObj.transform.localPosition = new Vector3(0f, 5.6f, 0f);
            TextMeshPro tmp = lblObj.AddComponent<TextMeshPro>();
            tmp.text = $"P{slotIndex + 1}";
            tmp.fontSize = 24f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.enableWordWrapping = false;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.outlineWidth = 0.24f;
            tmp.outlineColor = CartoonUITheme.InkNavy;
            slot.CursorLabel = tmp;

            GameObject ghost = new GameObject("GhostPreview");
            ghost.transform.SetParent(root.transform, false);
            slot.GhostRoot = ghost;
            RebuildCursorGhost(slot);

            CreativeRaceEngine.ComputeSpotPose(slot.StationIdx, slot.LaneIdx, out Vector3 wp, out Quaternion wr);
            root.transform.position = wp + Vector3.up * 0.16f;
            root.transform.rotation = wr;
            _builders.Add(slot);
        }

        private void RotateSlotHandToNext(BuilderCursorSlot slot, bool sequentialCycle)
        {
            if (sequentialCycle)
            {
                slot.SelectedPiece = CreativeRaceEngine.NextSequentialPiece(slot.SelectedPiece);
                slot.NextPiece = CreativeRaceEngine.PickNextArcadePiece(slot.SelectedPiece, _rng);
            }
            else
            {
                slot.SelectedPiece = slot.NextPiece;
                slot.NextPiece = CreativeRaceEngine.PickNextArcadePiece(slot.SelectedPiece, _rng);
            }
            slot.HandPopTimer = 0.24f;
        }

        private void UpdateBuilderCursorInput(BuilderCursorSlot slot, float dt)
        {
            int moveStation = 0;
            int moveLane = 0;
            bool placeHeld = false;
            bool eraseHeld = false;
            bool swapHeld = false;
            bool readyHeld = false;
            bool randomHeld = false;

            Gamepad gp = FindGamepadById(slot.DeviceId);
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
                if (ax > 0.50f) moveStation = 1;
                else if (ax < -0.50f) moveStation = -1;
                if (az > 0.50f) moveLane = 1;
                else if (az < -0.50f) moveLane = -1;

                placeHeld |= gp.buttonSouth.isPressed;
                eraseHeld |= gp.buttonWest.isPressed;
                swapHeld |= gp.buttonNorth.isPressed || gp.rightShoulder.isPressed || gp.leftShoulder.isPressed;
                readyHeld |= gp.startButton.isPressed || gp.buttonEast.isPressed;
                randomHeld |= gp.selectButton.isPressed;
            }

            if (slot.AcceptKeyboardMouse)
            {
                var kb = Keyboard.current;
                if (kb != null)
                {
                    if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) moveStation = 1;
                    else if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) moveStation = -1;
                    if (kb.wKey.isPressed || kb.upArrowKey.isPressed) moveLane = 1;
                    else if (kb.sKey.isPressed || kb.downArrowKey.isPressed) moveLane = -1;

                    placeHeld |= kb.spaceKey.isPressed;
                    eraseHeld |= kb.backspaceKey.isPressed || kb.deleteKey.isPressed;
                    swapHeld |= kb.eKey.isPressed || kb.qKey.isPressed;
                    readyHeld |= kb.enterKey.isPressed || kb.numpadEnterKey.isPressed || kb.tabKey.isPressed;
                    randomHeld |= kb.fKey.isPressed;
                }
            }

            bool placePressed = placeHeld && !slot.PrevPlace;
            bool erasePressed = eraseHeld && !slot.PrevErase;
            bool swapPressed = swapHeld && !slot.PrevSwap;
            bool readyPressed = readyHeld && !slot.PrevReady;
            bool randomPressed = randomHeld && !slot.PrevRandom;

            slot.PrevPlace = placeHeld;
            slot.PrevErase = eraseHeld;
            slot.PrevSwap = swapHeld;
            slot.PrevReady = readyHeld;
            slot.PrevRandom = randomHeld;

            if (readyPressed)
            {
                slot.IsReady = !slot.IsReady;
                PlayPlaceSfx(slot.IsReady ? 1.32f : 0.85f);
                return;
            }

            if (slot.IsReady) return;

            float now = Time.unscaledTime;
            if (moveStation != 0 || moveLane != 0)
            {
                bool dirChanged = moveStation != slot.LastMoveX || moveLane != slot.LastMoveZ;
                if (dirChanged || now >= slot.NextRepeatTime)
                {
                    int nextSt = ((slot.StationIdx + moveStation) % CreativeRaceEngine.StationCount + CreativeRaceEngine.StationCount) % CreativeRaceEngine.StationCount;
                    int nextLn = Mathf.Clamp(slot.LaneIdx + moveLane, 0, CreativeRaceEngine.LaneCount - 1);
                    if (nextSt != slot.StationIdx || nextLn != slot.LaneIdx)
                    {
                        slot.StationIdx = nextSt;
                        slot.LaneIdx = nextLn;
                        PlayTickSfx(1.06f);
                    }
                    slot.NextRepeatTime = now + (dirChanged ? 0.15f : 0.075f);
                }
            }
            slot.LastMoveX = moveStation;
            slot.LastMoveZ = moveLane;

            if (swapPressed)
            {
                RotateSlotHandToNext(slot, sequentialCycle: true);
                PlayTickSfx(1.12f);
            }

            if (placePressed)
            {
                if (PlacePieceAt(slot.StationIdx, slot.LaneIdx, slot.SelectedPiece, broadcast: true))
                {
                    CreativeRaceEngine.ComputeSpotPose(slot.StationIdx, slot.LaneIdx, out Vector3 wp, out _);
                    DerbyArenaManager.SpawnDerbySparkBurst(wp + Vector3.up * 0.8f, slot.AccentColor, CartoonUITheme.SunGold, 16, 11f);
                    PlayPlaceSfx(1.10f);
                    RotateSlotHandToNext(slot, sequentialCycle: false);
                }
            }

            if (erasePressed)
            {
                if (EraseSpotAt(slot.StationIdx, slot.LaneIdx, broadcast: true))
                {
                    CreativeRaceEngine.ComputeSpotPose(slot.StationIdx, slot.LaneIdx, out Vector3 wp, out _);
                    DerbyArenaManager.SpawnDerbySparkBurst(wp + Vector3.up * 0.8f, CartoonUITheme.CreamCard, CartoonUITheme.SoftSlate, 10, 8f);
                    PlayTickSfx(0.75f);
                }
            }

            if (randomPressed && slot.SlotIndex == 0)
            {
                ApplyRandomPresetNow();
            }
        }

        private void UpdateMouseTrackControls(BuilderCursorSlot p1)
        {
            if (p1.IsReady) return;
            var mouse = Mouse.current;
            Camera cam = Camera.main;
            if (mouse == null || cam == null) return;

            float scrollY = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scrollY) > 0.5f)
            {
                RotateSlotHandToNext(p1, sequentialCycle: true);
                PlayTickSfx(1.10f);
            }

            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            if (overUi) return;

            Vector2 mPos = mouse.position.ReadValue();
            if (mPos.x < 0f || mPos.y < 0f || mPos.x > Screen.width || mPos.y > Screen.height) return;

            bool mouseActive = mouse.delta.ReadValue().sqrMagnitude > 1.5f
                || mouse.leftButton.wasPressedThisFrame
                || mouse.rightButton.wasPressedThisFrame;
            if (!mouseActive) return;

            Ray ray = cam.ScreenPointToRay(mPos);
            Plane deckPlane = new Plane(Vector3.up, Vector3.zero);
            if (deckPlane.Raycast(ray, out float enter))
            {
                Vector3 hit = ray.GetPoint(enter);
                if (CreativeRaceEngine.FindNearestSpot(hit, 9.5f, out int st, out int ln))
                {
                    p1.StationIdx = st;
                    p1.LaneIdx = ln;
                    if (mouse.leftButton.wasPressedThisFrame)
                    {
                        if (PlacePieceAt(st, ln, p1.SelectedPiece, broadcast: true))
                        {
                            CreativeRaceEngine.ComputeSpotPose(st, ln, out Vector3 wp, out _);
                            DerbyArenaManager.SpawnDerbySparkBurst(wp + Vector3.up * 0.8f, p1.AccentColor, CartoonUITheme.SunGold, 16, 11f);
                            PlayPlaceSfx(1.10f);
                            RotateSlotHandToNext(p1, sequentialCycle: false);
                        }
                    }
                    else if (mouse.rightButton.wasPressedThisFrame)
                    {
                        if (EraseSpotAt(st, ln, broadcast: true))
                            PlayTickSfx(0.75f);
                    }
                }
            }
        }

        private void UpdateBuilderCursorVisual(BuilderCursorSlot slot, float dt)
        {
            if (slot.CursorRoot == null) return;
            CreativeRaceEngine.ComputeSpotPose(slot.StationIdx, slot.LaneIdx, out Vector3 targetPos, out Quaternion targetRot);
            targetPos.y = 0.16f + Mathf.Sin(Time.unscaledTime * 6f + slot.SlotIndex) * 0.08f;

            slot.CursorRoot.transform.position = Vector3.Lerp(slot.CursorRoot.transform.position, targetPos, Mathf.Clamp01(dt * 28f));
            slot.CursorRoot.transform.rotation = Quaternion.Slerp(slot.CursorRoot.transform.rotation, targetRot, Mathf.Clamp01(dt * 24f));

            if (slot.HandPopTimer > 0f)
                slot.HandPopTimer = Mathf.Max(0f, slot.HandPopTimer - dt);

            Color frameCol = slot.IsReady ? CartoonUITheme.Emerald : slot.AccentColor;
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
                slot.GhostRoot.SetActive(!slot.IsReady);

            if (slot.CursorLabel != null)
            {
                // Keep label upright facing the overhead camera regardless of track curve heading!
                slot.CursorLabel.transform.rotation = Quaternion.Euler(68f, 0f, 0f);
                string pieceShort = LocalizationManager.TranslateText(CreativeRaceEngine.GetPieceDisplayKey(slot.SelectedPiece));
                slot.CursorLabel.text = slot.IsReady
                    ? $"P{slot.SlotIndex + 1} OK!"
                    : $"P{slot.SlotIndex + 1}: {pieceShort}";
                slot.CursorLabel.color = frameCol;
            }
        }

        private void RebuildCursorGhost(BuilderCursorSlot slot)
        {
            if (slot.GhostRoot == null) return;
            slot.GhostBuiltPiece = slot.SelectedPiece;
            for (int c = slot.GhostRoot.transform.childCount - 1; c >= 0; c--)
                Destroy(slot.GhostRoot.transform.GetChild(c).gameObject);

            Color cAcc = CreativeRaceEngine.GetPieceAccentColor(slot.SelectedPiece);
            Color ghostTint = new Color(cAcc.r, cAcc.g, cAcc.b, 0.54f);
            if (slot.GhostMat != null)
            {
                slot.GhostMat.color = ghostTint;
                if (slot.GhostMat.HasProperty("_BaseColor"))
                    slot.GhostMat.SetColor("_BaseColor", ghostTint);
            }

            Transform p = slot.GhostRoot.transform;
            switch (slot.SelectedPiece)
            {
                case CreativeRacePieceId.TurboStrip:
                    CreateDecoCube("GhostTurbo", p, new Vector3(0f, 0.25f, 0f), Quaternion.identity, new Vector3(3.4f, 0.22f, 5.8f), slot.GhostMat, false);
                    break;
                case CreativeRacePieceId.JumpRamp:
                    CreateDecoCube("GhostRamp", p, new Vector3(0f, 0.55f, 0f), Quaternion.Euler(-14f, 0f, 0f), new Vector3(3.6f, 0.45f, 4.8f), slot.GhostMat, false);
                    break;
                case CreativeRacePieceId.IcePatch:
                    CreateDecoCube("GhostIce", p, new Vector3(0f, 0.16f, 0f), Quaternion.identity, new Vector3(3.6f, 0.18f, 6.2f), slot.GhostMat, false);
                    break;
                case CreativeRacePieceId.OilSlick:
                    CreateDecoCylinder("GhostOil", p, new Vector3(0f, 0.16f, 0f), new Vector3(4.2f, 0.10f, 4.2f), slot.GhostMat, false);
                    break;
                case CreativeRacePieceId.BumperPillar:
                    CreateDecoCylinder("GhostBumper", p, new Vector3(0f, 1.15f, 0f), new Vector3(2.8f, 1.15f, 2.8f), slot.GhostMat, false);
                    break;
                case CreativeRacePieceId.TntBarrel:
                    CreateDecoCylinder("GhostTnt", p, new Vector3(0f, 1.0f, 0f), new Vector3(1.8f, 1.0f, 1.8f), slot.GhostMat, false);
                    break;
                case CreativeRacePieceId.VolcanoVent:
                    CreateDecoCylinder("GhostVent", p, new Vector3(0f, 0.5f, 0f), new Vector3(3.4f, 0.45f, 3.4f), slot.GhostMat, false);
                    CreateDecoCylinder("GhostPlume", p, new Vector3(0f, 2.4f, 0f), new Vector3(1.6f, 2.0f, 1.6f), slot.GhostMat, false);
                    break;
                case CreativeRacePieceId.FlushToilet:
                    CreateDecoCylinder("GhostBowl", p, new Vector3(0f, 0.95f, 0.4f), new Vector3(2.6f, 0.95f, 2.8f), slot.GhostMat, false);
                    CreateDecoCube("GhostTank", p, new Vector3(0f, 2.2f, -1.25f), Quaternion.identity, new Vector3(2.6f, 2.4f, 1.1f), slot.GhostMat, false);
                    break;
                case CreativeRacePieceId.ChicaneWall:
                    CreateDecoCube("GhostWall", p, new Vector3(0f, 1.1f, 0f), Quaternion.identity, new Vector3(4.2f, 2.0f, 1.1f), slot.GhostMat, false);
                    break;
                case CreativeRacePieceId.ExtraItemBox:
                    CreateDecoCube("GhostBox", p, new Vector3(0f, 1.35f, 0f), Quaternion.Euler(0f, 45f, 0f), new Vector3(1.9f, 1.9f, 1.9f), slot.GhostMat, false);
                    break;
            }
        }

        // =========================================================================
        // 3D TRACK SPOTS OVERLAY & LIVE PROP CONSTRUCTION
        // =========================================================================

        private void BuildTrackSpotsOverlay()
        {
            _spotsOverlayRoot = new GameObject("CreativeRaceSpotsOverlay");
            _spotsOverlayRoot.transform.SetParent(_circuitRoot.transform, false);

            Material dotMat = CreateTransparentMat(new Color(0.28f, 0.90f, 1.00f, 0.42f));
            Material ringMat = CreateTransparentMat(new Color(1.00f, 0.86f, 0.24f, 0.34f));

            for (int s = 0; s < CreativeRaceEngine.StationCount; s++)
            {
                for (int l = 0; l < CreativeRaceEngine.LaneCount; l++)
                {
                    CreativeRaceEngine.ComputeSpotPose(s, l, out Vector3 wp, out Quaternion wr);
                    Material m = (l == 1) ? ringMat : dotMat;
                    GameObject marker = CreateDecoCube($"SpotHint_{s}_{l}", _spotsOverlayRoot.transform,
                        wp + Vector3.up * 0.12f, wr, new Vector3(2.2f, 0.06f, 2.8f), m, false);
                    marker.transform.position = wp + Vector3.up * 0.12f;
                    marker.transform.rotation = wr;
                }
            }
        }

        private void RebuildAllSpotsVisuals()
        {
            for (int i = 0; i < CreativeRaceEngine.TotalSpotCount; i++)
                RebuildSingleSpotVisual(i, withPop: false);
        }

        private void RebuildSingleSpotVisual(int spotIndex, bool withPop)
        {
            if (_spotRoots[spotIndex] != null)
            {
                Destroy(_spotRoots[spotIndex]);
                _spotRoots[spotIndex] = null;
            }

            CreativeRacePieceId piece = Blueprint.GetSpotByIndex(spotIndex);
            if (piece == CreativeRacePieceId.None) return;

            CreativeRaceEngine.FromSpotIndex(spotIndex, out int st, out int ln);
            CreativeRaceEngine.ComputeSpotPose(st, ln, out Vector3 wp, out Quaternion wr);

            GameObject root = new GameObject($"CreativeRaceSpot_{st}_{ln}");
            root.transform.SetParent(_circuitRoot.transform, false);
            root.transform.position = wp;
            root.transform.rotation = wr;
            _spotRoots[spotIndex] = root;
            if (withPop) _spotPopTimers[spotIndex] = 0.22f;

            switch (piece)
            {
                case CreativeRacePieceId.TurboStrip:
                    BuildTurboStripProp(root.transform);
                    break;
                case CreativeRacePieceId.JumpRamp:
                    BuildJumpRampProp(root.transform);
                    break;
                case CreativeRacePieceId.IcePatch:
                    BuildIcePatchProp(root.transform);
                    break;
                case CreativeRacePieceId.OilSlick:
                    BuildOilSlickProp(root.transform);
                    break;
                case CreativeRacePieceId.BumperPillar:
                    BuildBumperPillarProp(root.transform);
                    break;
                case CreativeRacePieceId.TntBarrel:
                    BuildTntBarrelProp(root.transform);
                    break;
                case CreativeRacePieceId.VolcanoVent:
                    BuildVolcanoVentProp(root.transform, st, ln);
                    break;
                case CreativeRacePieceId.FlushToilet:
                    BuildSculptedFlushToiletProp(root.transform);
                    break;
                case CreativeRacePieceId.ChicaneWall:
                    BuildChicaneWallProp(root.transform);
                    break;
                case CreativeRacePieceId.ExtraItemBox:
                    BuildExtraItemBoxProp(root.transform);
                    break;
            }
        }

        private void BuildTurboStripProp(Transform parent)
        {
            Material baseMat = _getSolidMat("CRaceTurboBase", new Color(0.12f, 0.14f, 0.24f, 1f), 0.35f, false);
            Material cyanMat = _getSolidMat("CRaceTurboCyan", new Color(0.10f, 0.94f, 1.00f, 1f), 0.92f, true);
            Material magMat = _getSolidMat("CRaceTurboMag", new Color(1.00f, 0.22f, 0.86f, 1f), 0.92f, true);

            GameObject pad = new GameObject("CreativeRaceTurboStrip");
            pad.transform.SetParent(parent, false);
            pad.transform.localPosition = new Vector3(0f, 0.11f, 0f);

            CreateDecoCube("Base", pad.transform, Vector3.zero, Quaternion.identity, new Vector3(3.4f, 0.10f, 6.2f), baseMat, false);
            CreateDecoCube("RailL", pad.transform, new Vector3(-1.62f, 0.08f, 0f), Quaternion.identity, new Vector3(0.24f, 0.14f, 6.2f), magMat, false);
            CreateDecoCube("RailR", pad.transform, new Vector3( 1.62f, 0.08f, 0f), Quaternion.identity, new Vector3(0.24f, 0.14f, 6.2f), magMat, false);

            for (int c = -1; c <= 1; c++)
            {
                float cz = c * 1.75f;
                CreateDecoCube($"ChevL_{c}", pad.transform, new Vector3(-0.56f, 0.10f, cz), Quaternion.Euler(0f, 38f, 0f), new Vector3(0.36f, 0.08f, 1.7f), cyanMat, false);
                CreateDecoCube($"ChevR_{c}", pad.transform, new Vector3( 0.56f, 0.10f, cz), Quaternion.Euler(0f, -38f, 0f), new Vector3(0.36f, 0.08f, 1.7f), cyanMat, false);
            }

            BoxCollider trig = pad.AddComponent<BoxCollider>();
            trig.isTrigger = true;
            trig.center = new Vector3(0f, 0.85f, 0f);
            trig.size = new Vector3(3.5f, 1.8f, 6.2f);
            pad.AddComponent<RaceCreativeTurboBehaviour>();
        }

        private void BuildJumpRampProp(Transform parent)
        {
            Material goldMat = _getSolidMat("CRaceJumpGold", CartoonUITheme.SunGold, 0.85f, true);
            Material orangeMat = _getSolidMat("CRaceJumpOrange", CartoonUITheme.HotOrange, 0.65f, false);
            Material navyMat = _getSolidMat("CRaceJumpNavy", CartoonUITheme.NavyPanel, 0.30f, false);

            GameObject ramp = new GameObject("CreativeRaceJumpRamp");
            ramp.transform.SetParent(parent, false);
            ramp.transform.localPosition = new Vector3(0f, 0.12f, 0f);

            CreateDecoCube("RampFrame", ramp.transform, new Vector3(0f, 0.08f, 0f), Quaternion.identity, new Vector3(3.6f, 0.16f, 4.8f), navyMat, false);
            CreateDecoCube("RampSlope", ramp.transform, new Vector3(0f, 0.42f, 0.15f), Quaternion.Euler(-13f, 0f, 0f), new Vector3(3.2f, 0.24f, 4.4f), orangeMat, false);
            CreateDecoCube("ChevL", ramp.transform, new Vector3(-0.55f, 0.60f, 0.35f), Quaternion.Euler(-13f, 36f, 0f), new Vector3(0.34f, 0.12f, 1.6f), goldMat, false);
            CreateDecoCube("ChevR", ramp.transform, new Vector3( 0.55f, 0.60f, 0.35f), Quaternion.Euler(-13f, -36f, 0f), new Vector3(0.34f, 0.12f, 1.6f), goldMat, false);

            BoxCollider trig = ramp.AddComponent<BoxCollider>();
            trig.isTrigger = true;
            trig.center = new Vector3(0f, 0.9f, 0f);
            trig.size = new Vector3(3.6f, 1.9f, 4.8f);
            ramp.AddComponent<RaceCreativeJumpBehaviour>();
        }

        private void BuildIcePatchProp(Transform parent)
        {
            Material iceMain = _getSolidMat("CRaceIceMain", new Color(0.54f, 0.88f, 1.00f, 1f), 0.90f, true);
            Material iceRim = _getSolidMat("CRaceIceRim", new Color(0.92f, 0.99f, 1.00f, 1f), 0.95f, true);

            GameObject patch = new GameObject("CreativeRaceIcePatch");
            patch.transform.SetParent(parent, false);
            CreateDecoCube("IceOuter", patch.transform, new Vector3(0f, 0.10f, 0f), Quaternion.identity, new Vector3(3.9f, 0.08f, 6.8f), iceRim, false);
            CreateDecoCube("IceCore", patch.transform, new Vector3(0f, 0.15f, 0f), Quaternion.identity, new Vector3(3.3f, 0.08f, 6.1f), iceMain, false);
        }

        private void BuildOilSlickProp(Transform parent)
        {
            if (_puddlePrefab != null)
            {
                GameObject puddle = Instantiate(_puddlePrefab, parent.position + Vector3.up * 0.12f, parent.rotation, parent);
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

            Material oilInk = _getSolidMat("CRaceOilInk", new Color(0.10f, 0.12f, 0.22f, 1f), 0.85f, false);
            Material oilSheen = _getSolidMat("CRaceOilSheen", new Color(0.46f, 0.24f, 0.86f, 1f), 0.90f, true);
            CreateDecoCylinder("OilMainDisc", parent, new Vector3(0f, 0.10f, 0f), new Vector3(4.2f, 0.05f, 4.6f), oilInk, false);
            CreateDecoCylinder("OilSheen", parent, new Vector3(0.45f, 0.15f, 0.35f), new Vector3(1.9f, 0.04f, 1.8f), oilSheen, false);
        }

        private void BuildBumperPillarProp(Transform parent)
        {
            Material redMat = _getSolidMat("CRaceBumperRed", CartoonUITheme.HotCrimson, 0.65f, false);
            Material goldMat = _getSolidMat("CRaceBumperGold", CartoonUITheme.SunGold, 0.90f, true);
            Material whiteMat = _getSolidMat("CRaceBumperWhite", CartoonUITheme.CreamCard, 0.45f, false);

            GameObject pillar = new GameObject("CreativeRaceBumper");
            pillar.transform.SetParent(parent, false);

            GameObject phys = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            phys.name = "BumperCore";
            phys.transform.SetParent(pillar.transform, false);
            phys.transform.localPosition = new Vector3(0f, 1.15f, 0f);
            phys.transform.localScale = new Vector3(2.4f, 1.15f, 2.4f);
            phys.GetComponent<MeshRenderer>().sharedMaterial = redMat;

            GameObject vis = new GameObject("BumperVisual");
            vis.transform.SetParent(pillar.transform, false);
            CreateDecoCylinder("RingTop", vis.transform, new Vector3(0f, 2.15f, 0f), new Vector3(2.85f, 0.24f, 2.85f), goldMat);
            CreateDecoCylinder("RingMid", vis.transform, new Vector3(0f, 1.15f, 0f), new Vector3(2.65f, 0.30f, 2.65f), whiteMat);
            CreateDecoSphere("CapOrb", vis.transform, new Vector3(0f, 2.65f, 0f), Vector3.one * 1.35f, goldMat);

            var behav = pillar.AddComponent<RaceCreativeBumperBehaviour>();
            behav.VisualRoot = vis.transform;
        }

        private void BuildTntBarrelProp(Transform parent)
        {
            Material hazardMat = _getSolidMat("CRaceTntPad", CartoonUITheme.HotCrimson, 0.72f, true);
            Material darkMat = _getSolidMat("CRaceTntBase", new Color(0.18f, 0.14f, 0.16f, 1f), 0.25f, false);
            Material tntRed = _getSolidMat("CRaceTntRed", new Color(0.92f, 0.16f, 0.14f, 1f), 0.45f, false);
            Material tntGold = _getSolidMat("CRaceTntBand", CartoonUITheme.SunGold, 0.55f, true);

            GameObject st = new GameObject("CreativeRaceTntStation");
            st.transform.SetParent(parent, false);
            CreateDecoCylinder("TntPadOuter", st.transform, new Vector3(0f, 0.08f, 0f), new Vector3(2.9f, 0.05f, 2.9f), hazardMat, false);
            CreateDecoCylinder("TntPadInner", st.transform, new Vector3(0f, 0.12f, 0f), new Vector3(2.0f, 0.05f, 2.0f), darkMat, false);

            GameObject preview = new GameObject("BuildPreviewBarrel");
            preview.transform.SetParent(st.transform, false);
            CreateDecoCylinder("B1", preview.transform, new Vector3(0f, 1.0f, 0f), new Vector3(1.55f, 0.95f, 1.55f), tntRed);
            CreateDecoCylinder("Band", preview.transform, new Vector3(0f, 1.0f, 0f), new Vector3(1.62f, 0.26f, 1.62f), tntGold);

            st.AddComponent<HideOnRaceStart>().Target = preview;
            var sp = st.AddComponent<RaceCreativeRespawnStationBehaviour>();
            sp.Prefab = _explosiveBarrelPrefab;
            sp.RespawnInterval = 11.0f;
            sp.SpawnYOffset = 0.85f;
            sp.IsItemBox = false;
        }

        private void BuildVolcanoVentProp(Transform parent, int st, int ln)
        {
            Material rockMat = _getSolidMat("CRaceGeyserRock", new Color(0.16f, 0.12f, 0.16f, 1f), 0.25f, false);
            Material idleMat = _getSolidMat("CRaceGeyserIdle", new Color(0.45f, 0.22f, 0.14f, 1f), 0.30f, false);
            Material warnMat = _getSolidMat("CRaceGeyserWarn", new Color(1.00f, 0.56f, 0.08f, 1f), 0.90f, true);
            Material eruptMat = _getSolidMat("CRaceGeyserErupt", new Color(1.00f, 0.82f, 0.14f, 1f), 0.95f, true);

            GameObject gObj = new GameObject("CreativeRaceVolcanoGeyser");
            gObj.transform.SetParent(parent, false);

            CreateDecoCylinder("VentRim", gObj.transform, new Vector3(0f, 0.14f, 0f), new Vector3(3.4f, 0.16f, 3.4f), rockMat, false);
            GameObject ring = CreateDecoCylinder("VentCore", gObj.transform, new Vector3(0f, 0.24f, 0f), new Vector3(2.4f, 0.12f, 2.4f), idleMat, false);
            GameObject plume = CreateDecoCylinder("MagmaPlume", gObj.transform, new Vector3(0f, 2.9f, 0f), new Vector3(2.2f, 5.4f, 2.2f), _geyserPlumeMat, false);
            plume.SetActive(false);

            var behav = gObj.AddComponent<RaceCreativeGeyserBehaviour>();
            behav.PhaseOffset = ((st + ln * 2) % 4) * 1.85f;
            behav.PlumeVisual = plume.transform;
            behav.RingRenderer = ring.GetComponent<MeshRenderer>();
            behav.IdleMat = idleMat;
            behav.WarnMat = warnMat;
            behav.EruptMat = eruptMat;
        }

        private void BuildSculptedFlushToiletProp(Transform parent)
        {
            Material porcelainMat = _getSolidMat("CRacePorcelain", new Color(0.98f, 0.99f, 1.00f, 1f), 0.72f, false);
            Material porcelainShadeMat = _getSolidMat("CRacePorcelainShade", new Color(0.86f, 0.90f, 0.95f, 1f), 0.55f, false);
            Material waterMat = _getSolidMat("CRaceToiletWater", new Color(0.10f, 0.74f, 0.96f, 1f), 0.92f, true);
            Material foamMat = _getSolidMat("CRaceToiletFoam", new Color(0.88f, 0.98f, 1.00f, 1f), 0.90f, true);
            Material chromeGoldMat = _getSolidMat("CRaceFlushGold", CartoonUITheme.SunGold, 0.85f, true);
            Material hazardRingMat = _getSolidMat("CRaceToiletHazard", new Color(0.12f, 0.78f, 0.92f, 1f), 0.75f, true);

            GameObject root = new GameObject("CreativeRaceFlushToilet");
            root.transform.SetParent(parent, false);

            CreateDecoCylinder("FloorRing", root.transform, new Vector3(0f, 0.08f, 0.2f), new Vector3(4.1f, 0.05f, 4.4f), hazardRingMat, false);

            GameObject physCore = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            physCore.name = "ToiletPedestal";
            physCore.transform.SetParent(root.transform, false);
            physCore.transform.localPosition = new Vector3(0f, 0.75f, 0.30f);
            physCore.transform.localScale = new Vector3(2.0f, 0.75f, 2.2f);
            physCore.GetComponent<MeshRenderer>().sharedMaterial = porcelainShadeMat;

            CreateDecoCylinder("BowlBody", root.transform, new Vector3(0f, 1.25f, 0.40f), new Vector3(2.70f, 0.46f, 3.05f), porcelainMat);
            CreateDecoCylinder("BowlRim", root.transform, new Vector3(0f, 1.62f, 0.40f), new Vector3(2.98f, 0.14f, 3.35f), porcelainMat);

            GameObject waterPivot = new GameObject("WaterSwirlPivot");
            waterPivot.transform.SetParent(root.transform, false);
            waterPivot.transform.localPosition = new Vector3(0f, 1.72f, 0.40f);
            CreateDecoCylinder("WaterDisc", waterPivot.transform, Vector3.zero, new Vector3(2.25f, 0.06f, 2.55f), waterMat, false);
            CreateDecoCube("FoamCrossA", waterPivot.transform, new Vector3(0f, 0.06f, 0f), Quaternion.Euler(0f, 25f, 0f), new Vector3(1.65f, 0.05f, 0.26f), foamMat, false);
            CreateDecoCube("FoamCrossB", waterPivot.transform, new Vector3(0f, 0.06f, 0f), Quaternion.Euler(0f, -65f, 0f), new Vector3(1.30f, 0.05f, 0.22f), foamMat, false);

            CreateDecoCylinder("RaisedLid", root.transform, new Vector3(0f, 2.72f, -0.72f), new Vector3(2.45f, 0.12f, 2.15f), porcelainShadeMat)
                .transform.localRotation = Quaternion.Euler(78f, 0f, 0f);

            CreateDecoCube("CisternTank", root.transform, new Vector3(0f, 2.25f, -1.35f), Quaternion.identity, new Vector3(2.85f, 2.40f, 1.08f), porcelainMat);
            CreateDecoCube("CisternLid", root.transform, new Vector3(0f, 3.52f, -1.35f), Quaternion.identity, new Vector3(3.12f, 0.22f, 1.28f), porcelainShadeMat);

            GameObject leverPivot = new GameObject("FlushLeverPivot");
            leverPivot.transform.SetParent(root.transform, false);
            leverPivot.transform.localPosition = new Vector3(-1.45f, 3.06f, -1.15f);
            CreateDecoCube("LeverArm", leverPivot.transform, new Vector3(-0.38f, 0f, 0f), Quaternion.identity, new Vector3(0.78f, 0.15f, 0.15f), chromeGoldMat);
            CreateDecoSphere("LeverKnob", leverPivot.transform, new Vector3(-0.80f, 0f, 0f), Vector3.one * 0.34f, chromeGoldMat);

            var behav = root.AddComponent<RaceCreativeToiletBehaviour>();
            behav.WaterDisc = waterPivot.transform;
            behav.FlushLeverPivot = leverPivot.transform;
            behav.AudioSrc = _sfxSource;
            behav.SplashClip = _toiletSplashClip;
            behav.FlushClip = _toiletFlushClip;
        }

        private void BuildChicaneWallProp(Transform parent)
        {
            Material plankMat = _getSolidMat("CRaceWallPlank", new Color(0.64f, 0.38f, 0.16f, 1f), 0.25f, false);
            Material trimMat = _getSolidMat("CRaceWallTrim", new Color(0.36f, 0.20f, 0.08f, 1f), 0.22f, false);
            Material goldMat = _getSolidMat("CRaceWallGold", CartoonUITheme.SunGold, 0.60f, false);

            GameObject wall = new GameObject("CreativeRaceChicaneWall");
            wall.transform.SetParent(parent, false);

            GameObject core = GameObject.CreatePrimitive(PrimitiveType.Cube);
            core.name = "WallBeam";
            core.transform.SetParent(wall.transform, false);
            core.transform.localPosition = new Vector3(0f, 0.98f, 0f);
            core.transform.localScale = new Vector3(4.1f, 1.95f, 1.05f);
            core.GetComponent<MeshRenderer>().sharedMaterial = plankMat;

            CreateDecoCube("TopCap", wall.transform, new Vector3(0f, 2.02f, 0f), Quaternion.identity, new Vector3(4.3f, 0.22f, 1.22f), trimMat);
            CreateDecoCube("PostL", wall.transform, new Vector3(-1.95f, 1.15f, 0f), Quaternion.identity, new Vector3(0.75f, 2.3f, 1.28f), trimMat);
            CreateDecoCube("PostR", wall.transform, new Vector3( 1.95f, 1.15f, 0f), Quaternion.identity, new Vector3(0.75f, 2.3f, 1.28f), trimMat);
            CreateDecoSphere("FinialL", wall.transform, new Vector3(-1.95f, 2.52f, 0f), Vector3.one * 0.56f, goldMat);
            CreateDecoSphere("FinialR", wall.transform, new Vector3( 1.95f, 2.52f, 0f), Vector3.one * 0.56f, goldMat);
        }

        private void BuildExtraItemBoxProp(Transform parent)
        {
            Material goldMat = _getSolidMat("CRaceBoxPadGold", CartoonUITheme.SunGold, 0.85f, true);
            Material navyMat = _getSolidMat("CRaceBoxPadNavy", CartoonUITheme.NavyPanel, 0.30f, false);

            GameObject st = new GameObject("CreativeRaceItemBoxStation");
            st.transform.SetParent(parent, false);
            CreateDecoCylinder("BoxPadRing", st.transform, new Vector3(0f, 0.08f, 0f), new Vector3(2.9f, 0.05f, 2.9f), goldMat, false);
            CreateDecoCylinder("BoxPadCore", st.transform, new Vector3(0f, 0.12f, 0f), new Vector3(2.0f, 0.05f, 2.0f), navyMat, false);

            GameObject preview = CreateDecoCube("BuildPreviewBox", st.transform,
                new Vector3(0f, 1.35f, 0f), Quaternion.Euler(22f, 45f, 18f), Vector3.one * 1.45f, goldMat);
            st.AddComponent<HideOnRaceStart>().Target = preview;

            var sp = st.AddComponent<RaceCreativeRespawnStationBehaviour>();
            sp.RespawnInterval = 6.0f;
            sp.SpawnYOffset = 1.35f;
            sp.IsItemBox = true;
        }

        private sealed class HideOnRaceStart : MonoBehaviour
        {
            public GameObject Target;
            private void Update()
            {
                if (Target != null && RaceCircuitManager.Instance != null && RaceCircuitManager.Instance.HasRaceMatchStarted())
                {
                    Target.SetActive(false);
                    enabled = false;
                }
            }
        }

        // =========================================================================
        // SNAPPY 22s ARCADE BUILD PHASE HUD (TOP BAR + 5 BUTTON PILLS + HAND CARDS)
        // =========================================================================

        private void BuildCreativeRaceHud()
        {
            _hudCanvasObj = new GameObject("CreativeRaceHudCanvas");
            Canvas canvas = _hudCanvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 60;
            CanvasScaler scaler = _hudCanvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _hudCanvasObj.AddComponent<GraphicRaycaster>();

            // 1. Top Header Bar
            GameObject topBar = new GameObject("CreativeRaceTopBar", typeof(RectTransform));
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
                new Vector2(30f, 6f), new Vector2(510f, -6f),
                LocalizationManager.TranslateText("BUILD YOUR CIRCUIT!"),
                30f, CartoonUITheme.SunGold, TextAlignmentOptions.MidlineLeft, true, false);
            titleTxt.enableWordWrapping = false;
            titleTxt.enableAutoSizing = true;
            titleTxt.fontSizeMin = 20f;
            titleTxt.fontSizeMax = 30f;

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
                $"{Mathf.CeilToInt(CreativeRaceEngine.DefaultBuildDuration)}s", 34f, Color.white, TextAlignmentOptions.Center, true, false);

            CartoonUITheme.CreateComicButton("RandomPresetBtn", topBar.transform,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-248f, 0f), new Vector2(204f, 52f),
                CartoonUITheme.RoyalPurple, LocalizationManager.TranslateText("RANDOMIZE"), 19f, Color.white,
                ApplyRandomPresetNow, out _, out TextMeshProUGUI randTxt, pill: true, shadowY: -4f);
            if (randTxt != null) { randTxt.enableWordWrapping = false; randTxt.enableAutoSizing = true; randTxt.fontSizeMin = 13f; randTxt.fontSizeMax = 19f; }

            CartoonUITheme.CreateComicButton("StartRaceNowBtn", topBar.transform,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-26f, 0f), new Vector2(208f, 52f),
                CartoonUITheme.Emerald, LocalizationManager.TranslateText("START NOW!"), 21f, Color.white,
                ForceFinishBuildPhaseNow, out _, out TextMeshProUGUI startTxt, pill: true, shadowY: -4f);
            if (startTxt != null) { startTxt.enableWordWrapping = false; startTxt.enableAutoSizing = true; startTxt.fontSizeMin = 14f; startTxt.fontSizeMax = 21f; }

            RebuildStatusPills();

            // 2. 5 Chunky Color-Coded Gamepad Button Pills
            GameObject legendObj = new GameObject("CreativeRaceControlsLegend", typeof(RectTransform));
            legendObj.transform.SetParent(_hudCanvasObj.transform, false);
            RectTransform lgRt = legendObj.GetComponent<RectTransform>();
            lgRt.anchorMin = new Vector2(0.5f, 0f);
            lgRt.anchorMax = new Vector2(0.5f, 0f);
            lgRt.pivot = new Vector2(0.5f, 0f);
            lgRt.anchoredPosition = new Vector2(0f, 108f);
            lgRt.sizeDelta = new Vector2(1540f, 52f);
            Image lgBg = legendObj.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(lgBg, new Color(0.06f, 0.08f, 0.16f, 0.92f), pill: true, shadowOffsetY: -4f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);

            BuildControlPromptPill(legendObj.transform, -595f, 250f, "STICK", CartoonUITheme.CreamCard, CartoonUITheme.InkNavy, LocalizationManager.TranslateText("CTRL_MOVE"));
            BuildControlPromptPill(legendObj.transform, -305f, 290f, "A", CartoonUITheme.Emerald, Color.white, LocalizationManager.TranslateText("CTRL_DROP"));
            BuildControlPromptPill(legendObj.transform,    5f, 300f, "Y / RB", CartoonUITheme.SunGold, CartoonUITheme.InkNavy, LocalizationManager.TranslateText("CTRL_SWAP"));
            BuildControlPromptPill(legendObj.transform,  310f, 270f, "X", CartoonUITheme.ArcadeBlue, Color.white, LocalizationManager.TranslateText("CTRL_ERASE"));
            BuildControlPromptPill(legendObj.transform,  595f, 260f, "START / B", CartoonUITheme.RoyalPurple, Color.white, LocalizationManager.TranslateText("CTRL_READY"));

            // 3. Sleek Arcade Player Hand Cards
            _handCardsContainer = new GameObject("CreativeRaceHandBar", typeof(RectTransform));
            _handCardsContainer.transform.SetParent(_hudCanvasObj.transform, false);
            RectTransform hcRt = _handCardsContainer.GetComponent<RectTransform>();
            hcRt.anchorMin = new Vector2(0.5f, 0f);
            hcRt.anchorMax = new Vector2(0.5f, 0f);
            hcRt.pivot = new Vector2(0.5f, 0f);
            hcRt.anchoredPosition = new Vector2(0f, 14f);
            hcRt.sizeDelta = new Vector2(1820f, 86f);
            RebuildArcadeHandCards();

            Selectable[] sels = _hudCanvasObj.GetComponentsInChildren<Selectable>(true);
            for (int i = 0; i < sels.Length; i++)
            {
                if (sels[i] == null) continue;
                Navigation nav = sels[i].navigation;
                nav.mode = Navigation.Mode.None;
                sels[i].navigation = nav;
            }
        }

        private static void BuildControlPromptPill(
            Transform parent, float posX, float totalWidth,
            string keyLabel, Color capColor, Color capTextColor, string actionLabel)
        {
            GameObject group = new GameObject($"CtrlPrompt_{keyLabel}", typeof(RectTransform));
            group.transform.SetParent(parent, false);
            RectTransform gRt = group.GetComponent<RectTransform>();
            gRt.anchorMin = new Vector2(0.5f, 0.5f);
            gRt.anchorMax = new Vector2(0.5f, 0.5f);
            gRt.pivot = new Vector2(0.5f, 0.5f);
            gRt.anchoredPosition = new Vector2(posX, 0f);
            gRt.sizeDelta = new Vector2(totalWidth, 40f);

            float capW = keyLabel.Length <= 2 ? 42f : (keyLabel.Length <= 5 ? 86f : 96f);
            GameObject cap = new GameObject("KeyCap", typeof(RectTransform));
            cap.transform.SetParent(group.transform, false);
            RectTransform cRt = cap.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0f, 0.5f);
            cRt.anchorMax = new Vector2(0f, 0.5f);
            cRt.pivot = new Vector2(0f, 0.5f);
            cRt.anchoredPosition = new Vector2(4f, 0f);
            cRt.sizeDelta = new Vector2(capW, 36f);
            Image cImg = cap.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(cImg, capColor, pill: true, shadowOffsetY: -2f, addInkBorder: true);
            TextMeshProUGUI capTxt = CartoonUITheme.CreateComicText("CapTxt", cap.transform,
                Vector2.zero, Vector2.one, new Vector2(4f, 0f), new Vector2(-4f, 0f),
                keyLabel, 18f, capTextColor, TextAlignmentOptions.Center, true, false);
            capTxt.enableWordWrapping = false;
            capTxt.enableAutoSizing = true;
            capTxt.fontSizeMin = 12f;
            capTxt.fontSizeMax = 18f;

            TextMeshProUGUI actTxt = CartoonUITheme.CreateComicText("ActionTxt", group.transform,
                new Vector2(0f, 0f), new Vector2(1f, 1f),
                new Vector2(capW + 12f, 0f), new Vector2(-4f, 0f),
                actionLabel, 19f, Color.white, TextAlignmentOptions.MidlineLeft, true, false);
            actTxt.enableWordWrapping = false;
            actTxt.enableAutoSizing = true;
            actTxt.fontSizeMin = 13f;
            actTxt.fontSizeMax = 19f;
        }

        private void RebuildArcadeHandCards()
        {
            if (_handCardsContainer == null) return;
            for (int c = _handCardsContainer.transform.childCount - 1; c >= 0; c--)
                Destroy(_handCardsContainer.transform.GetChild(c).gameObject);

            int count = Mathf.Max(1, _builders.Count);
            float cardW = count <= 2 ? 490f : 420f;
            float gap = 18f;
            float totalW = count * cardW + (count - 1) * gap;
            float startX = -totalW * 0.5f + cardW * 0.5f;

            for (int i = 0; i < _builders.Count; i++)
            {
                BuilderCursorSlot b = _builders[i];
                GameObject card = new GameObject($"ArcadeHandCard_P{b.SlotIndex + 1}", typeof(RectTransform));
                card.transform.SetParent(_handCardsContainer.transform, false);
                RectTransform cRt = card.GetComponent<RectTransform>();
                cRt.anchorMin = new Vector2(0.5f, 0.5f);
                cRt.anchorMax = new Vector2(0.5f, 0.5f);
                cRt.pivot = new Vector2(0.5f, 0.5f);
                cRt.anchoredPosition = new Vector2(startX + i * (cardW + gap), 0f);
                cRt.sizeDelta = new Vector2(cardW, 82f);
                b.HandCardRect = cRt;

                Image cBg = card.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(cBg, CartoonUITheme.NavyPanel, pill: true, shadowOffsetY: -5f, addInkBorder: true, borderColor: b.AccentColor);
                Transform brd = card.transform.Find("MB_ComicBorder");
                b.HandCardBorder = brd != null ? brd.GetComponent<Image>() : null;

                GameObject pBadge = new GameObject("PBadge", typeof(RectTransform));
                pBadge.transform.SetParent(card.transform, false);
                RectTransform pbRt = pBadge.GetComponent<RectTransform>();
                pbRt.anchorMin = new Vector2(0f, 0.5f);
                pbRt.anchorMax = new Vector2(0f, 0.5f);
                pbRt.pivot = new Vector2(0f, 0.5f);
                pbRt.anchoredPosition = new Vector2(14f, 0f);
                pbRt.sizeDelta = new Vector2(56f, 56f);
                Image pbImg = pBadge.AddComponent<Image>();
                CartoonUITheme.StyleComicCircle(pbImg, b.AccentColor, shadowOffsetY: -3f, addInkBorder: true);
                CartoonUITheme.CreateComicText("PTxt", pBadge.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    $"P{b.SlotIndex + 1}", 22f, b.SlotIndex == 2 ? CartoonUITheme.InkNavy : Color.white, TextAlignmentOptions.Center, true, false);

                GameObject swatch = new GameObject("ActiveSwatch", typeof(RectTransform));
                swatch.transform.SetParent(card.transform, false);
                RectTransform swRt = swatch.GetComponent<RectTransform>();
                swRt.anchorMin = new Vector2(0f, 0.5f);
                swRt.anchorMax = new Vector2(0f, 0.5f);
                swRt.pivot = new Vector2(0f, 0.5f);
                swRt.anchoredPosition = new Vector2(82f, 0f);
                swRt.sizeDelta = new Vector2(86f, 52f);
                b.HandPieceSwatchBg = swatch.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(b.HandPieceSwatchBg, CreativeRaceEngine.GetPieceAccentColor(b.SelectedPiece), pill: true, shadowOffsetY: -3f, addInkBorder: true);
                b.HandPieceBadgeTxt = CartoonUITheme.CreateComicText("Badge", swatch.transform, Vector2.zero, Vector2.one, new Vector2(6f, 0f), new Vector2(-6f, 0f),
                    CreativeRaceEngine.GetPieceShortBadge(b.SelectedPiece), 18f, Color.white, TextAlignmentOptions.Center, true, false);
                b.HandPieceBadgeTxt.enableWordWrapping = false;
                b.HandPieceBadgeTxt.enableAutoSizing = true;
                b.HandPieceBadgeTxt.fontSizeMin = 12f;
                b.HandPieceBadgeTxt.fontSizeMax = 18f;

                b.HandPieceNameTxt = CartoonUITheme.CreateComicText("PieceName", card.transform,
                    new Vector2(0f, 0f), new Vector2(1f, 1f),
                    new Vector2(178f, 6f), new Vector2(-128f, -6f),
                    LocalizationManager.TranslateText(CreativeRaceEngine.GetPieceDisplayKey(b.SelectedPiece)),
                    22f, Color.white, TextAlignmentOptions.MidlineLeft, true, false);
                b.HandPieceNameTxt.enableWordWrapping = false;
                b.HandPieceNameTxt.enableAutoSizing = true;
                b.HandPieceNameTxt.fontSizeMin = 14f;
                b.HandPieceNameTxt.fontSizeMax = 22f;

                GameObject nextChip = new GameObject("NextChip", typeof(RectTransform));
                nextChip.transform.SetParent(card.transform, false);
                RectTransform nRt = nextChip.GetComponent<RectTransform>();
                nRt.anchorMin = new Vector2(1f, 0.5f);
                nRt.anchorMax = new Vector2(1f, 0.5f);
                nRt.pivot = new Vector2(1f, 0.5f);
                nRt.anchoredPosition = new Vector2(-14f, 0f);
                nRt.sizeDelta = new Vector2(106f, 52f);
                b.HandNextBg = nextChip.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(b.HandNextBg, CartoonUITheme.NavyPanelMid, pill: true, shadowOffsetY: -2f, addInkBorder: true);
                b.HandNextTxt = CartoonUITheme.CreateComicText("NextTxt", nextChip.transform,
                    Vector2.zero, Vector2.one, new Vector2(8f, 0f), new Vector2(-8f, 0f),
                    "NEXT", 14f, CartoonUITheme.SunGold, TextAlignmentOptions.Center, true, false);
                b.HandNextTxt.enableWordWrapping = false;
                b.HandNextTxt.enableAutoSizing = true;
                b.HandNextTxt.fontSizeMin = 10f;
                b.HandNextTxt.fontSizeMax = 14f;

                BuilderCursorSlot captured = b;
                Button swapBtn = nextChip.AddComponent<Button>();
                swapBtn.transition = Selectable.Transition.None;
                Navigation nav = swapBtn.navigation;
                nav.mode = Navigation.Mode.None;
                swapBtn.navigation = nav;
                swapBtn.onClick.AddListener(() =>
                {
                    if (!captured.IsReady)
                    {
                        RotateSlotHandToNext(captured, sequentialCycle: true);
                        PlayTickSfx(1.12f);
                    }
                });
            }
        }

        private void RebuildStatusPills()
        {
            if (_hudCanvasObj == null) return;
            Transform topBar = _hudCanvasObj.transform.Find("CreativeRaceTopBar");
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
            string nextWord = LocalizationManager.TranslateText("NEXT");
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

                Color pieceCol = CreativeRaceEngine.GetPieceAccentColor(b.SelectedPiece);
                if (b.HandPieceSwatchBg != null)
                    b.HandPieceSwatchBg.color = b.IsReady ? CartoonUITheme.Emerald : pieceCol;
                if (b.HandPieceBadgeTxt != null)
                {
                    b.HandPieceBadgeTxt.text = b.IsReady ? "OK" : CreativeRaceEngine.GetPieceShortBadge(b.SelectedPiece);
                    b.HandPieceBadgeTxt.color = (!b.IsReady && b.SelectedPiece == CreativeRacePieceId.JumpRamp)
                        ? CartoonUITheme.InkNavy : Color.white;
                }
                if (b.HandPieceNameTxt != null)
                {
                    b.HandPieceNameTxt.text = b.IsReady
                        ? readyWord
                        : LocalizationManager.TranslateText(CreativeRaceEngine.GetPieceDisplayKey(b.SelectedPiece));
                    b.HandPieceNameTxt.color = b.IsReady ? CartoonUITheme.Emerald : Color.white;
                }
                if (b.HandNextTxt != null && b.HandNextBg != null)
                {
                    b.HandNextTxt.text = $"{nextWord}: {CreativeRaceEngine.GetPieceShortBadge(b.NextPiece)}";
                    b.HandNextBg.color = Color.Lerp(CartoonUITheme.NavyPanelMid, CreativeRaceEngine.GetPieceAccentColor(b.NextPiece), 0.30f);
                }
                if (b.HandCardBorder != null)
                    b.HandCardBorder.color = b.IsReady ? CartoonUITheme.Emerald : b.AccentColor;
                if (b.HandCardRect != null)
                {
                    float pop = b.HandPopTimer > 0f ? (1f + Mathf.Sin((b.HandPopTimer / 0.24f) * Mathf.PI) * 0.10f) : 1f;
                    b.HandCardRect.localScale = new Vector3(pop, pop, 1f);
                }
            }
        }

        // =========================================================================
        // ONLINE SYNC HELPERS
        // =========================================================================

        private void BroadcastSpotUpdateIfHost(int spotIndex)
        {
            var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
            if (onlineNet == null || !onlineNet.IsHost || Blueprint == null) return;

            CreativeRacePieceId piece = Blueprint.GetSpotByIndex(spotIndex);
            onlineNet.RecordAndBroadcastWorldObject(new OnlineWorldObjectPacket
            {
                Action = OnlineWorldObjectAction.CreativeCellUpdate,
                NetId = CreativeRaceEngine.PackSpotUpdate(spotIndex, piece),
                SubType = (byte)spotIndex,
                Position = Vector3.zero,
                Rotation = Quaternion.identity,
                ExtraFloat = BuildTimeRemaining
            });
        }

        private void BroadcastFullBlueprintIfHost()
        {
            var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
            if (onlineNet == null || !onlineNet.IsHost || Blueprint == null) return;

            for (int i = 0; i < CreativeRaceEngine.TotalSpotCount; i++)
            {
                if (Blueprint.GetSpotByIndex(i) != CreativeRacePieceId.None)
                    BroadcastSpotUpdateIfHost(i);
            }

            onlineNet.RecordAndBroadcastWorldObject(new OnlineWorldObjectPacket
            {
                Action = OnlineWorldObjectAction.CreativePhaseState,
                SubType = IsBuildPhaseActive ? (byte)0 : (byte)1,
                Position = Vector3.zero,
                Rotation = Quaternion.identity,
                ExtraFloat = BuildTimeRemaining
            });
        }

        // =========================================================================
        // TRANSPARENT MATERIAL & PRIMITIVE HELPERS
        // =========================================================================

        private Material CreateTransparentMat(Color col)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Sprites/Default")
                ?? Shader.Find("Standard");
            Material m = new Material(s);
            m.color = col;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            _ownedAssets.Add(m);
            return m;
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
