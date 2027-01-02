using System;
using System.Collections;
using MotorBrawl.Core;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MotorBrawl.Online
{
    public enum OnlineRole
    {
        OfflineLocal = 0,
        Host = 1,
        Client = 2
    }

    /// <summary>
    /// Standalone online multiplayer session manager built on Unity Netcode for GameObjects (1.12.0)
    /// and Unity Transport (1.5.0). Independent of Parsec, with LAN discovery + Direct IP support.
    /// </summary>
    public class OnlineMultiplayerManager : MonoBehaviour
    {
        public const string MsgLobbyUpdate = "MB_LobbyUpdate";
        public const string MsgLobbySnapshot = "MB_LobbySnapshot";
        public const string MsgStartMatch = "MB_StartMatch";
        public const string MsgReturnToLobby = "MB_ReturnToLobby";
        public const string MsgClientInput = "MB_ClientInput";
        public const string MsgWorldSnapshot = "MB_WorldSnapshot";
        public const string MsgItemEvent = "MB_ItemEvent";
        public const string MsgTileSpawned = "MB_TileSpawned";
        public const string MsgWorldObject = "MB_WorldObject";
        public const string MsgClientArenaReady = "MB_ClientArenaReady";
        public const string MsgChat = "MB_Chat";
        public const string MsgTournamentState = "MB_TournamentState";
        public const string MsgTournamentNextRound = "MB_TournamentNextRound";
        public const string MsgScrapState = "MB_ScrapState";
        public const string MsgScrapEnemies = "MB_ScrapEnemies";
        public const string MsgScrapEvent = "MB_ScrapEvent";
        public const string MsgScrapCommand = "MB_ScrapCommand";
        public const string MsgCreativeEdit = "MB_CreativeEdit";

        public static OnlineMultiplayerManager Instance { get; private set; }

        public OnlineRole Role { get; private set; } = OnlineRole.OfflineLocal;
        public bool IsOnlineSessionActive => Role != OnlineRole.OfflineLocal && _networkManager != null && _networkManager.IsListening;
        public bool IsHost => Role == OnlineRole.Host && _networkManager != null && _networkManager.IsHost;
        public bool IsClientOnly => Role == OnlineRole.Client && _networkManager != null && _networkManager.IsClient && !_networkManager.IsHost;
        /// <summary>F-141: True only once Host is running OR Client has received an authoritative slot from Host.</summary>
        public bool IsConnectedToRoom => IsHost || (IsClientOnly && LocalSlotIndex >= 0 && LocalSlotIndex < OnlineLobbyState.MaxSlots);
        /// <summary>F-141: True while a Client is still attempting its initial handshake with Host.</summary>
        public bool IsConnecting => IsClientOnly && LocalSlotIndex < 0;
        public bool MatchInProgress { get; private set; }

        public OnlineLobbyState LobbyState { get; private set; } = new OnlineLobbyState();
        public int LocalSlotIndex { get; private set; } = 0;
        public string StatusMessage { get; private set; } = "Local Play";
        public ushort ActivePort { get; private set; } = LanDiscoveryProtocol.DefaultGamePort;
        public LanDiscoveryService Discovery { get; private set; }

        public event Action OnLobbyStateChanged;
        public event Action<string> OnStatusChanged;
        public event Action<OnlineInputPacket> OnRemoteInputReceived;
        public event Action<OnlineWorldSnapshot> OnWorldSnapshotReceived;
        public event Action<OnlineItemEventPacket> OnItemEventReceived;
        public event Action<OnlineTileSpawnPacket> OnTileSpawnedReceived;
        public event Action<OnlineWorldObjectPacket> OnWorldObjectReceived;
        public event Action<OnlineChatPacket> OnChatMessageReceived;
        public event Action<OnlineTournamentSyncPacket> OnTournamentStateReceived;
        public event Action<ScrapStatePacket> OnScrapStateReceived;
        public event Action<ScrapEnemySnapshotPacket> OnScrapEnemiesReceived;
        public event Action<ScrapEventPacket> OnScrapEventReceived;
        public event Action<int, ScrapCommandPacket> OnScrapCommandReceived;
        public event Action<ulong> OnHostClientArenaReady;
        public event Action<int> OnHostSlotHandedToCpu;

        private const int MaxChatHistory = 30;
        public System.Collections.Generic.List<OnlineChatPacket> ChatHistory { get; } = new System.Collections.Generic.List<OnlineChatPacket>();
        public bool IsChatTtsEnabled => LobbyState != null ? LobbyState.ChatTtsEnabled : GameModeConfig.OnlineChatTtsEnabled;

        private const int MaxStoredHostTileHistory = 32;
        private int _nextHostTileSequence;
        private readonly System.Collections.Generic.List<OnlineTileSpawnPacket> _hostSpawnedTiles = new System.Collections.Generic.List<OnlineTileSpawnPacket>();
        private readonly System.Collections.Generic.List<OnlineTileSpawnPacket> _pendingClientTiles = new System.Collections.Generic.List<OnlineTileSpawnPacket>();

        // F-042: Live Host world object state (Derby boxes, obstacles & active Chaos Event) replayed to late-joining/loading Clients!
        private readonly System.Collections.Generic.Dictionary<int, OnlineWorldObjectPacket> _hostActiveWorldObjects = new System.Collections.Generic.Dictionary<int, OnlineWorldObjectPacket>();
        private readonly System.Collections.Generic.List<OnlineWorldObjectPacket> _pendingClientWorldObjects = new System.Collections.Generic.List<OnlineWorldObjectPacket>();
        private bool _hasHostActiveChaosEvent;
        private OnlineWorldObjectPacket _hostActiveChaosEvent;
        private bool _hasHostFallingPlatformsState;
        private OnlineWorldObjectPacket _hostFallingPlatformsState;
        private readonly System.Collections.Generic.Dictionary<int, OnlineWorldObjectPacket> _hostCreativeCells = new System.Collections.Generic.Dictionary<int, OnlineWorldObjectPacket>();
        private bool _hasHostCreativePhaseState;
        private OnlineWorldObjectPacket _hostCreativePhaseState;
        private ScrapStatePacket _pendingClientScrapState;
        private readonly System.Collections.Generic.List<ScrapEventPacket> _pendingClientScrapEvents = new System.Collections.Generic.List<ScrapEventPacket>(16);

        public ScrapStatePacket ConsumePendingClientScrapState()
        {
            ScrapStatePacket s = _pendingClientScrapState;
            _pendingClientScrapState = null;
            return s;
        }

        public System.Collections.Generic.List<ScrapEventPacket> DrainPendingClientScrapEvents()
        {
            var copy = new System.Collections.Generic.List<ScrapEventPacket>(_pendingClientScrapEvents);
            _pendingClientScrapEvents.Clear();
            return copy;
        }

        public System.Collections.Generic.List<OnlineTileSpawnPacket> DrainPendingClientTiles()
        {
            var copy = new System.Collections.Generic.List<OnlineTileSpawnPacket>(_pendingClientTiles);
            _pendingClientTiles.Clear();
            return copy;
        }

        public System.Collections.Generic.List<OnlineWorldObjectPacket> DrainPendingClientWorldObjects()
        {
            var copy = new System.Collections.Generic.List<OnlineWorldObjectPacket>(_pendingClientWorldObjects);
            _pendingClientWorldObjects.Clear();
            return copy;
        }

        private void ClearWorldReplicationBuffers()
        {
            _hostSpawnedTiles.Clear();
            _nextHostTileSequence = 0;
            _pendingClientTiles.Clear();
            _hostActiveWorldObjects.Clear();
            _pendingClientWorldObjects.Clear();
            _hasHostActiveChaosEvent = false;
            _hasHostFallingPlatformsState = false;
            _hostCreativeCells.Clear();
            _hasHostCreativePhaseState = false;
            _pendingClientScrapState = null;
            _pendingClientScrapEvents.Clear();
        }

        private NetworkManager _networkManager;
        private UnityTransport _transport;
        private string _serverId;
        private bool _messagesRegistered;
        private HatId _localPreferredHat = HatId.None;
        private int _localPreferredColorIndex = 0;
        private bool _hasExplicitLocalColor;
        private bool _clientInitialSyncSent;
        private bool _returningToLobby;
        private bool _transitioningToArena;
        private Coroutine _activeTransitionCoroutine;
        private bool _autoOpenRoomOnLobbyLoad;

        private const int MaxPendingClientTiles = 128;
        private const int MaxPendingClientWorldObjects = 256;

        public bool ConsumeAutoOpenRoomOnLobbyLoad()
        {
            if (!_autoOpenRoomOnLobbyLoad) return false;
            _autoOpenRoomOnLobbyLoad = false;
            return true;
        }

        public static OnlineMultiplayerManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            GameObject go = new GameObject("OnlineMultiplayerManager");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<OnlineMultiplayerManager>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            // Keep both host and client windows ticking smoothly when testing 2 instances side-by-side!
            Application.runInBackground = true;

            _serverId = Guid.NewGuid().ToString("N").Substring(0, 8);
            Discovery = gameObject.AddComponent<LanDiscoveryService>();
            EnsureNetcodeComponents();
            OnlineChatUI.EnsureAttached(this);
            SceneManager.sceneLoaded += HandleSceneLoaded;
            PlayerProgressionStore.Shared.OnProgressionChanged += HandleLocalProgressionChanged;
        }

        private static void ApplyLocalProgressionToSlot(OnlineSlotInfo slot)
        {
            if (slot == null) return;
            var prog = PlayerProgressionStore.Shared;
            slot.PlayerLevel = (ushort)Mathf.Clamp(prog.Level, 1, PlayerProgressionStore.MaxLevelBeforePrestige);
            slot.Prestige = (byte)Mathf.Clamp(prog.Prestige, 0, 255);
            slot.Title = prog.EquippedTitle;
            slot.Trail = prog.EquippedTrail;
            slot.Underglow = prog.EquippedUnderglow;
            slot.PaintFinish = prog.EquippedPaintFinish;
            slot.WheelStyle = prog.EquippedWheelStyle;
            slot.SpoilerStyle = prog.EquippedSpoiler;
            slot.KoExplosion = prog.EquippedKoExplosion;
        }

        private void HandleLocalProgressionChanged()
        {
            if (!IsOnlineSessionActive || LocalSlotIndex < 0 || LocalSlotIndex >= OnlineLobbyState.MaxSlots)
                return;
            var slot = LobbyState.Slots[LocalSlotIndex];
            ApplyLocalProgressionToSlot(slot);
            if (IsHost)
            {
                BroadcastLobbySnapshot();
                OnLobbyStateChanged?.Invoke();
            }
            else if (IsClientOnly)
            {
                SendClientLobbyUpdate(slot.Hat, slot.Ready, slot.ColorIndex, includeColor: true);
                OnLobbyStateChanged?.Invoke();
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name.Contains("Building Scene"))
            {
                // F-146: When TransitionToOnlineArenaCoroutine temporarily loads Current Building Scene to acquire
                // PlayersManager before loading ProceduralMapSceneTest, never wipe MatchInProgress or tile/world buffers!
                if (_transitioningToArena) return;
                MatchInProgress = false;
                _returningToLobby = false;
                ClearWorldReplicationBuffers();
                Time.timeScale = 1f;
                if (IsHost)
                {
                    BroadcastLobbySnapshot();
                    OnLobbyStateChanged?.Invoke();
                }
            }
            else if (scene.name == "Menu" && IsOnlineSessionActive)
            {
                Disconnect();
            }
        }

        private void EnsureNetcodeComponents()
        {
            if (_transport == null)
            {
                _transport = gameObject.GetComponent<UnityTransport>();
                if (_transport == null) _transport = gameObject.AddComponent<UnityTransport>();
            }

            if (_networkManager == null)
            {
                _networkManager = gameObject.GetComponent<NetworkManager>();
                if (_networkManager == null) _networkManager = gameObject.AddComponent<NetworkManager>();
            }

            if (_networkManager.NetworkConfig == null)
                _networkManager.NetworkConfig = new NetworkConfig();

            _networkManager.NetworkConfig.NetworkTransport = _transport;
            _networkManager.NetworkConfig.TickRate = 60;
            _networkManager.NetworkConfig.EnableSceneManagement = false;
            _networkManager.NetworkConfig.ForceSamePrefabs = false;
            // F-041: Generous timeouts so scene transitions between Arena <-> Lobby never drop clients!
            _transport.HeartbeatTimeoutMS = 30000;
            _transport.DisconnectTimeoutMS = 30000;
        }

        public bool StartHost(string roomName, ushort port = LanDiscoveryProtocol.DefaultGamePort, int? discoveryPortOverride = null)
        {
            CampaignSession.ExitCampaign(openCampaignModalNext: false);
            Disconnect();
            EnsureNetcodeComponents();

            ActivePort = port == 0 ? LanDiscoveryProtocol.DefaultGamePort : port;
            _transport.SetConnectionData("127.0.0.1", ActivePort, "0.0.0.0");

            LobbyState = new OnlineLobbyState
            {
                RoomName = string.IsNullOrWhiteSpace(roomName) ? "MotorBrawl Room" : roomName.Trim(),
                Mode = (!GameModeConfig.ScrapOnlineEnabled && GameModeConfig.IsScrapMode) ? MatchMode.Deathmatch : GameModeConfig.CurrentMode,
                MapType = GameModeConfig.CurrentMapType,
                RaceMapType = GameModeConfig.CurrentRaceMapType,
                RandomMatchEnabled = GameModeConfig.IsRandomMatchEnabled,
                RandomMapEnabled = GameModeConfig.IsRandomMapEnabled,
                TournamentModeEnabled = GameModeConfig.IsTournamentModeEnabled,
                TournamentRoundCount = (byte)GameModeConfig.TournamentRoundCount,
                TournamentCup = GameModeConfig.CurrentTournamentCup,
                ScrapDifficulty = GameModeConfig.CurrentScrapDifficulty,
                HotPotatoRule = GameModeConfig.HotPotatoRule,
                BombDuration = GameModeConfig.HotPotatoBombDuration,
                CrownRushTargetScore = (ushort)GameModeConfig.CrownRushTargetScore,
                AiPlayerCount = (byte)GameModeConfig.EffectiveAiPlayerCount,
                ChatTtsEnabled = GameModeConfig.OnlineChatTtsEnabled
            };

            MatchInProgress = false;
            CaptureLocalLobbyCustomization();
            HookNetworkCallbacks();

            bool started = _networkManager.StartHost();
            if (!started)
            {
                UnhookNetworkCallbacks();
                SetStatus($"Failed to host on port {ActivePort}.");
                return false;
            }

            Role = OnlineRole.Host;
            LocalSlotIndex = LobbyState.AssignClient(_networkManager.LocalClientId, "Host (P1)", _localPreferredHat, _localPreferredColorIndex);
            if (LocalSlotIndex >= 0 && LocalSlotIndex < OnlineLobbyState.MaxSlots)
                ApplyLocalProgressionToSlot(LobbyState.Slots[LocalSlotIndex]);
            LobbyState.EnsureDistinctBotColors(OnlineCarColorUtility.Count);
            RegisterNamedMessages();

            Discovery.StartAdvertising(() => LanDiscoveryProtocol.EncodeBeacon(
                _serverId,
                LobbyState.RoomName,
                ActivePort,
                LobbyState.Mode,
                LobbyState.OccupiedCount,
                OnlineLobbyState.MaxSlots,
                MatchInProgress), discoveryPortOverride);

            SetStatus($"Hosting '{LobbyState.RoomName}' on {LanDiscoveryService.GetLocalLanIPv4()}:{ActivePort}");
            OnLobbyStateChanged?.Invoke();
            return true;
        }

        public bool StartClient(string ipAddress, ushort port = LanDiscoveryProtocol.DefaultGamePort)
        {
            CampaignSession.ExitCampaign(openCampaignModalNext: false);
            Disconnect();
            EnsureNetcodeComponents();

            string targetIp = string.IsNullOrWhiteSpace(ipAddress) ? "127.0.0.1" : ipAddress.Trim();
            ActivePort = port == 0 ? LanDiscoveryProtocol.DefaultGamePort : port;
            _transport.SetConnectionData(targetIp, ActivePort);

            MatchInProgress = false;
            CaptureLocalLobbyCustomization();
            _clientInitialSyncSent = false;
            HookNetworkCallbacks();

            bool started = _networkManager.StartClient();
            if (!started)
            {
                UnhookNetworkCallbacks();
                SetStatus($"Failed to start client for {targetIp}:{ActivePort}.");
                return false;
            }

            Role = OnlineRole.Client;
            LocalSlotIndex = -1;
            ClearWorldReplicationBuffers();
            RegisterNamedMessages();
            SetStatus($"Connecting to {targetIp}:{ActivePort}...");
            OnLobbyStateChanged?.Invoke();
            return true;
        }

        public void Disconnect()
        {
            if (_activeTransitionCoroutine != null)
            {
                StopCoroutine(_activeTransitionCoroutine);
                _activeTransitionCoroutine = null;
            }
            _transitioningToArena = false;

            if (Discovery != null)
            {
                Discovery.StopAdvertising();
            }

            UnregisterNamedMessages();
            UnhookNetworkCallbacks();

            if (_networkManager != null && _networkManager.IsListening)
            {
                _networkManager.Shutdown();
            }

            Role = OnlineRole.OfflineLocal;
            MatchInProgress = false;
            _returningToLobby = false;
            _autoOpenRoomOnLobbyLoad = false;
            LocalSlotIndex = 0;
            ClearWorldReplicationBuffers();
            ChatHistory.Clear();
            TournamentSession.EndTournament();
            LobbyState = new OnlineLobbyState();
            SetStatus("Local Play");
            OnLobbyStateChanged?.Invoke();
        }

        public void UpdateHostMatchSettings()
        {
            if (!IsHost) return;
            LobbyState.Mode = (!GameModeConfig.ScrapOnlineEnabled && GameModeConfig.IsScrapMode) ? MatchMode.Deathmatch : GameModeConfig.CurrentMode;
            LobbyState.MapType = GameModeConfig.CurrentMapType;
            LobbyState.RaceMapType = GameModeConfig.CurrentRaceMapType;
            LobbyState.RandomMatchEnabled = GameModeConfig.IsRandomMatchEnabled;
            LobbyState.RandomMapEnabled = GameModeConfig.IsRandomMapEnabled;
            LobbyState.TournamentModeEnabled = GameModeConfig.IsTournamentModeEnabled;
            LobbyState.TournamentRoundCount = (byte)GameModeConfig.TournamentRoundCount;
            LobbyState.TournamentCup = GameModeConfig.CurrentTournamentCup;
            LobbyState.ScrapDifficulty = GameModeConfig.CurrentScrapDifficulty;
            LobbyState.HotPotatoRule = GameModeConfig.HotPotatoRule;
            LobbyState.BombDuration = GameModeConfig.HotPotatoBombDuration;
            LobbyState.CrownRushTargetScore = (ushort)GameModeConfig.CrownRushTargetScore;
            LobbyState.AiPlayerCount = (byte)GameModeConfig.EffectiveAiPlayerCount;
            LobbyState.ChatTtsEnabled = GameModeConfig.OnlineChatTtsEnabled;
            BroadcastLobbySnapshot();
            OnLobbyStateChanged?.Invoke();
        }

        public void SetHostChatTtsEnabled(bool enabled)
        {
            GameModeConfig.OnlineChatTtsEnabled = enabled;
            if (!IsHost) return;
            LobbyState.ChatTtsEnabled = enabled;
            BroadcastLobbySnapshot();
            OnLobbyStateChanged?.Invoke();
        }

        public void SendChatMessage(string rawMessage)
        {
            if (!IsOnlineSessionActive) return;
            string clean = OnlineChatPacket.SanitizeMessage(rawMessage);
            if (string.IsNullOrEmpty(clean)) return;

            int slot = Mathf.Clamp(LocalSlotIndex, 0, OnlineLobbyState.MaxSlots - 1);
            string senderName = (LobbyState != null && slot < LobbyState.Slots.Length && !string.IsNullOrWhiteSpace(LobbyState.Slots[slot].PlayerName))
                ? LobbyState.Slots[slot].PlayerName
                : (IsHost ? "Host (P1)" : $"Player {slot + 1}");

            var pkt = new OnlineChatPacket
            {
                SenderSlot = (byte)slot,
                SenderName = senderName,
                Message = clean,
                VoiceStyle = (byte)slot
            };

            if (IsHost)
            {
                RecordAndDeliverChatLocally(pkt);
                SendNamedMessageToAllClients(MsgChat, pkt.Serialize(), NetworkDelivery.ReliableSequenced);
            }
            else if (IsClientOnly)
            {
                SendNamedMessage(MsgChat, NetworkManager.ServerClientId, pkt.Serialize(), NetworkDelivery.ReliableSequenced);
            }
        }

        private void RecordAndDeliverChatLocally(OnlineChatPacket pkt)
        {
            ChatHistory.Add(pkt);
            while (ChatHistory.Count > MaxChatHistory)
                ChatHistory.RemoveAt(0);
            OnChatMessageReceived?.Invoke(pkt);
        }

        public void CycleLocalHat(int direction)
        {
            HatId hat = CosmeticProgressStore.Shared.CycleEquippedHat(0, direction);
            SetLocalHat(hat);
        }

        public void SetLocalHat(HatId hat)
        {
            _localPreferredHat = hat;
            if (CosmeticProgressStore.Shared.IsUnlocked(hat) && CosmeticProgressStore.Shared.GetEquippedHat(0) != hat)
                CosmeticProgressStore.Shared.SetEquippedHat(0, hat);

            if (!IsOnlineSessionActive || LocalSlotIndex < 0 || LocalSlotIndex >= OnlineLobbyState.MaxSlots) return;
            LobbyState.Slots[LocalSlotIndex].Hat = hat;
            if (IsHost)
            {
                BroadcastLobbySnapshot();
                OnLobbyStateChanged?.Invoke();
            }
            else if (IsClientOnly)
            {
                SendClientLobbyUpdate(hat, LobbyState.Slots[LocalSlotIndex].Ready, LobbyState.Slots[LocalSlotIndex].ColorIndex);
                OnLobbyStateChanged?.Invoke();
            }
        }

        public void CycleLocalColor(int direction)
        {
            int currentColor = (IsOnlineSessionActive && LocalSlotIndex >= 0 && LocalSlotIndex < OnlineLobbyState.MaxSlots)
                ? LobbyState.Slots[LocalSlotIndex].ColorIndex
                : _localPreferredColorIndex;
            int step = direction >= 0 ? 1 : -1;
            SetLocalColor(OnlineCarColorUtility.WrapIndex(currentColor + step));
        }

        public void SetLocalColor(int colorIndex)
        {
            int wrapped = OnlineCarColorUtility.WrapIndex(colorIndex);
            _localPreferredColorIndex = wrapped;
            _hasExplicitLocalColor = true;

            if (!IsOnlineSessionActive || LocalSlotIndex < 0 || LocalSlotIndex >= OnlineLobbyState.MaxSlots) return;
            LobbyState.Slots[LocalSlotIndex].ColorIndex = wrapped;
            if (IsHost)
            {
                LobbyState.EnsureDistinctBotColors(OnlineCarColorUtility.Count);
                BroadcastLobbySnapshot();
                OnLobbyStateChanged?.Invoke();
            }
            else if (IsClientOnly)
            {
                SendClientLobbyUpdate(LobbyState.Slots[LocalSlotIndex].Hat, LobbyState.Slots[LocalSlotIndex].Ready, wrapped);
                OnLobbyStateChanged?.Invoke();
            }
        }

        public void NotifyLocalLobbyCarColorChanged(int bayIndex, Transform carTransform)
        {
            if (carTransform == null) return;
            int resolved = OnlineCarColorUtility.ResolveCarColorIndex(carTransform);
            if (!IsOnlineSessionActive)
            {
                if (bayIndex == 0)
                {
                    _localPreferredColorIndex = resolved;
                    _hasExplicitLocalColor = true;
                }
                return;
            }
            if (bayIndex == LocalSlotIndex || bayIndex == 0)
                SetLocalColor(resolved);
        }

        public void NotifyLocalLobbyHatChanged(int bayIndex, HatId hat)
        {
            if (!IsOnlineSessionActive)
            {
                if (bayIndex == 0) _localPreferredHat = hat;
                return;
            }
            if (bayIndex == LocalSlotIndex || bayIndex == 0)
                SetLocalHat(hat);
        }

        public void ToggleLocalReady()
        {
            if (!IsOnlineSessionActive || LocalSlotIndex < 0 || LocalSlotIndex >= OnlineLobbyState.MaxSlots) return;
            bool nextReady = !LobbyState.Slots[LocalSlotIndex].Ready;
            LobbyState.Slots[LocalSlotIndex].Ready = nextReady;
            if (IsHost)
            {
                BroadcastLobbySnapshot();
                OnLobbyStateChanged?.Invoke();
            }
            else if (IsClientOnly)
            {
                SendClientLobbyUpdate(LobbyState.Slots[LocalSlotIndex].Hat, nextReady, LobbyState.Slots[LocalSlotIndex].ColorIndex);
                OnLobbyStateChanged?.Invoke();
            }
        }

        private void CaptureLocalLobbyCustomization()
        {
            _localPreferredHat = CosmeticProgressStore.Shared.GetEquippedHat(0);
            _hasExplicitLocalColor = false;
            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            if (pmObj != null && pmObj.activeInHierarchy)
            {
                PlayersManager pm = pmObj.GetComponent<PlayersManager>();
                if (pm != null)
                {
                    Transform p0 = pm.GetPlayer(0);
                    if (p0 != null)
                    {
                        VehicleTriggerAndCollisionEvents ev = p0.GetComponent<VehicleTriggerAndCollisionEvents>();
                        bool hasRealPaint = ev != null && ev.DefaultMaterial != null
                            && ev.DefaultMaterial.name.StartsWith("Cars_", StringComparison.OrdinalIgnoreCase);
                        if (hasRealPaint)
                        {
                            _localPreferredColorIndex = OnlineCarColorUtility.ResolveCarColorIndex(p0);
                            _hasExplicitLocalColor = true;
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Host launches the match for everyone in the room (all clients transition together).
        /// </summary>
        public void HostStartMatch()
        {
            if (!IsHost || MatchInProgress) return;

            CampaignSession.ExitCampaign(openCampaignModalNext: false);
            LobbyState.CompactOccupiedSlots();
            LobbyState.EnsureDistinctBotColors(OnlineCarColorUtility.Count);
            LobbyState.AiPlayerCount = (byte)GameModeConfig.EffectiveAiPlayerCount;

            OnlineTournamentSyncPacket initialTournamentPkt = null;
            if (GameModeConfig.IsTournamentModeEnabled)
            {
                var eng = MotorBrawl.Tournament.TournamentBootstrap.CaptureRosterAndStartTournament(null, isOnlineHost: true);
                initialTournamentPkt = eng != null ? eng.BuildNetworkPacket() : null;
            }
            else
            {
                TournamentSession.EndTournament();
                // F-084 / F-241: Roll full Random Mode+Map OR per-mode Random Map once on Host
                // so every connected Client receives the exact same rolled match!
                if (GameModeConfig.IsRandomMatchEnabled)
                    GameModeConfig.RollRandomMatch();
                else if (GameModeConfig.IsRandomMapEnabled && !GameModeConfig.IsScrapMode)
                    GameModeConfig.RollRandomMapForCurrentMode();
            }

            MatchInProgress = true;
            _returningToLobby = false;
            _autoOpenRoomOnLobbyLoad = false;
            ClearWorldReplicationBuffers();
            LobbyState.Mode = (!GameModeConfig.ScrapOnlineEnabled && GameModeConfig.IsScrapMode) ? MatchMode.Deathmatch : GameModeConfig.CurrentMode;
            LobbyState.MapType = GameModeConfig.CurrentMapType;
            LobbyState.RaceMapType = GameModeConfig.CurrentRaceMapType;
            LobbyState.RandomMatchEnabled = GameModeConfig.IsRandomMatchEnabled;
            LobbyState.RandomMapEnabled = GameModeConfig.IsRandomMapEnabled;
            LobbyState.TournamentModeEnabled = GameModeConfig.IsTournamentModeEnabled;
            LobbyState.TournamentRoundCount = (byte)GameModeConfig.TournamentRoundCount;
            LobbyState.TournamentCup = GameModeConfig.CurrentTournamentCup;
            LobbyState.ScrapDifficulty = GameModeConfig.CurrentScrapDifficulty;
            LobbyState.HotPotatoRule = GameModeConfig.HotPotatoRule;
            LobbyState.BombDuration = GameModeConfig.HotPotatoBombDuration;
            LobbyState.CrownRushTargetScore = (ushort)GameModeConfig.CrownRushTargetScore;
            LobbyState.AiPlayerCount = (byte)GameModeConfig.EffectiveAiPlayerCount;
            LobbyState.ChatTtsEnabled = GameModeConfig.OnlineChatTtsEnabled;

            BroadcastLobbySnapshot();
            if (initialTournamentPkt != null)
                SendNamedMessageToAllClients(MsgTournamentState, initialTournamentPkt.Serialize(), NetworkDelivery.ReliableSequenced);
            SendNamedMessageToAllClients(MsgStartMatch, LobbyState.Serialize(), NetworkDelivery.ReliableSequenced);
            StartTransitionCoroutine(TransitionToOnlineArenaCoroutine());
        }

        public void HostBroadcastTournamentState(OnlineTournamentSyncPacket pkt)
        {
            if (!IsHost || pkt == null) return;
            SendNamedMessageToAllClients(MsgTournamentState, pkt.Serialize(), NetworkDelivery.ReliableSequenced);
        }

        /// <summary>
        /// F-173: Host advances the active Online Tournament to the next Grand Prix round and transitions all peers together.
        /// </summary>
        public void HostStartNextTournamentRound()
        {
            if (!IsHost || !TournamentSession.IsActive || TournamentSession.ActiveEngine == null) return;
            if (!TournamentSession.ActiveEngine.AdvanceToNextRound(out _)) return;

            TournamentSession.ApplyCurrentRoundToGameModeConfig();
            LaunchSyncedOnlineTournamentRound();
        }

        /// <summary>
        /// F-173: Host starts a fresh Online Tournament with the same room roster straight from the 3D Cup Podium!
        /// </summary>
        public void HostRestartTournament()
        {
            if (!IsHost) return;
            TournamentSession.RestartSameRoster();
            LaunchSyncedOnlineTournamentRound();
        }

        private void LaunchSyncedOnlineTournamentRound()
        {
            MatchInProgress = true;
            _returningToLobby = false;
            _autoOpenRoomOnLobbyLoad = false;
            ClearWorldReplicationBuffers();

            LobbyState.Mode = GameModeConfig.CurrentMode;
            LobbyState.MapType = GameModeConfig.CurrentMapType;
            LobbyState.RaceMapType = GameModeConfig.CurrentRaceMapType;
            LobbyState.TournamentModeEnabled = true;
            LobbyState.TournamentRoundCount = (byte)GameModeConfig.TournamentRoundCount;
            LobbyState.TournamentCup = GameModeConfig.CurrentTournamentCup;

            if (TournamentSession.ActiveEngine != null)
                SendNamedMessageToAllClients(MsgTournamentNextRound, TournamentSession.ActiveEngine.BuildNetworkPacket().Serialize(), NetworkDelivery.ReliableSequenced);

            StartTransitionCoroutine(TransitionToNextTournamentRoundCoroutine());
        }

        private IEnumerator TransitionToNextTournamentRoundCoroutine()
        {
            _transitioningToArena = true;
            try
            {
                Time.timeScale = 1f;
                if (IsHost)
                {
                    yield return new WaitForSecondsRealtime(0.14f);
                    if (!IsOnlineSessionActive) yield break;
                }
                SceneManager.LoadScene("ProceduralMapSceneTest");
            }
            finally
            {
                _transitioningToArena = false;
                _activeTransitionCoroutine = null;
            }
        }

        /// <summary>
        /// F-041: Host brings everyone back to the Lobby after a match finishes while keeping every
        /// connected client in the same online room ready for the next match!
        /// </summary>
        public void HostReturnToLobby()
        {
            if (!IsHost || _returningToLobby) return;

            TournamentSession.EndTournament();

            _returningToLobby = true;
            _transitioningToArena = false;
            MatchInProgress = false;
            _autoOpenRoomOnLobbyLoad = true;
            ClearWorldReplicationBuffers();

            SendNamedMessageToAllClients(MsgReturnToLobby, LobbyState.Serialize(), NetworkDelivery.ReliableSequenced);
            StartTransitionCoroutine(ReturnToOnlineLobbyCoroutine());
        }

        private void StartTransitionCoroutine(IEnumerator routine)
        {
            if (_activeTransitionCoroutine != null)
                StopCoroutine(_activeTransitionCoroutine);
            _activeTransitionCoroutine = StartCoroutine(routine);
        }

        public void RecordAndBroadcastTileSpawn(string prefabName, Vector3 pos, Quaternion rot, int obstacleSeed)
        {
            if (!IsHost) return;
            var pkt = new OnlineTileSpawnPacket
            {
                SequenceIndex = _nextHostTileSequence++,
                PrefabName = prefabName,
                Position = pos,
                Rotation = rot,
                ObstacleSeed = obstacleSeed
            };
            _hostSpawnedTiles.Add(pkt);
            if (_hostSpawnedTiles.Count > MaxStoredHostTileHistory)
                _hostSpawnedTiles.RemoveAt(0);
            SendNamedMessageToAllClients(MsgTileSpawned, pkt.Serialize(), NetworkDelivery.ReliableSequenced);
        }

        /// <summary>
        /// F-042: Host records active world object state (Derby boxes, obstacles, Chaos Events, Road box pickups)
        /// and broadcasts reliably to all Clients so everyone sees the exact same world!
        /// </summary>
        public void RecordAndBroadcastWorldObject(OnlineWorldObjectPacket pkt)
        {
            if (!IsHost) return;

            switch (pkt.Action)
            {
                case OnlineWorldObjectAction.SpawnDerbyBox:
                case OnlineWorldObjectAction.SpawnDerbyObstacle:
                    _hostActiveWorldObjects[pkt.NetId] = pkt;
                    break;
                case OnlineWorldObjectAction.RemoveDerbyBox:
                case OnlineWorldObjectAction.RemoveDerbyObstacle:
                    _hostActiveWorldObjects.Remove(pkt.NetId);
                    break;
                case OnlineWorldObjectAction.DerbyChaosEvent:
                    _hasHostActiveChaosEvent = pkt.SubType != 0;
                    _hostActiveChaosEvent = pkt;
                    break;
                case OnlineWorldObjectAction.FallingPlatformsState:
                    _hasHostFallingPlatformsState = true;
                    _hostFallingPlatformsState = pkt;
                    break;
                case OnlineWorldObjectAction.CreativeCellUpdate:
                    _hostCreativeCells[pkt.SubType] = pkt;
                    break;
                case OnlineWorldObjectAction.CreativePhaseState:
                    _hasHostCreativePhaseState = true;
                    _hostCreativePhaseState = pkt;
                    break;
            }

            SendNamedMessageToAllClients(MsgWorldObject, pkt.Serialize(), NetworkDelivery.ReliableSequenced);
        }

        public void SendClientCreativeEdit(int packedReq)
        {
            if (!IsClientOnly || _networkManager == null || _networkManager.CustomMessagingManager == null) return;
            byte[] payload = BitConverter.GetBytes(packedReq);
            SendNamedMessage(MsgCreativeEdit, NetworkManager.ServerClientId, payload, NetworkDelivery.ReliableSequenced);
        }

        public void SendClientArenaReady()
        {
            if (!IsClientOnly) return;
            SendNamedMessage(MsgClientArenaReady, NetworkManager.ServerClientId, new byte[] { 1 }, NetworkDelivery.ReliableSequenced);
        }

        public void SendClientInput(OnlineInputPacket packet)
        {
            if (!IsClientOnly || _networkManager.CustomMessagingManager == null) return;
            SendNamedMessage(MsgClientInput, NetworkManager.ServerClientId, packet.Serialize(), NetworkDelivery.Unreliable);
        }

        public void BroadcastWorldSnapshot(OnlineWorldSnapshot snapshot)
        {
            if (!IsHost || snapshot == null) return;
            SendNamedMessageToAllClients(MsgWorldSnapshot, snapshot.Serialize(), NetworkDelivery.Unreliable);
        }

        public void BroadcastItemEvent(OnlineItemEventPacket ev)
        {
            if (!IsHost) return;
            SendNamedMessageToAllClients(MsgItemEvent, ev.Serialize(), NetworkDelivery.ReliableSequenced);
        }

        public void BroadcastScrapState(ScrapStatePacket pkt, bool reliable)
        {
            if (!IsHost || pkt == null) return;
            SendNamedMessageToAllClients(MsgScrapState, pkt.Serialize(),
                reliable ? NetworkDelivery.ReliableSequenced : NetworkDelivery.Unreliable);
        }

        public void SendScrapStateToClient(ulong clientId, ScrapStatePacket pkt)
        {
            if (!IsHost || pkt == null) return;
            SendNamedMessage(MsgScrapState, clientId, pkt.Serialize(), NetworkDelivery.ReliableSequenced);
        }

        public void BroadcastScrapEnemies(ScrapEnemySnapshotPacket pkt)
        {
            if (!IsHost || pkt == null) return;
            SendNamedMessageToAllClients(MsgScrapEnemies, pkt.Serialize(), NetworkDelivery.Unreliable);
        }

        public void BroadcastScrapEvent(ScrapEventPacket ev)
        {
            if (!IsHost) return;
            SendNamedMessageToAllClients(MsgScrapEvent, ev.Serialize(), NetworkDelivery.ReliableSequenced);
        }

        public void SendScrapEventToClient(ulong clientId, ScrapEventPacket ev)
        {
            if (!IsHost) return;
            SendNamedMessage(MsgScrapEvent, clientId, ev.Serialize(), NetworkDelivery.ReliableSequenced);
        }

        public void SendScrapCommand(ScrapCommandPacket cmd)
        {
            if (!IsClientOnly || _networkManager.CustomMessagingManager == null) return;
            SendNamedMessage(MsgScrapCommand, NetworkManager.ServerClientId, cmd.Serialize(), NetworkDelivery.ReliableSequenced);
        }

        private void HookNetworkCallbacks()
        {
            if (_networkManager == null) return;
            _networkManager.OnClientConnectedCallback -= HandleClientConnected;
            _networkManager.OnClientDisconnectCallback -= HandleClientDisconnected;
            _networkManager.OnClientConnectedCallback += HandleClientConnected;
            _networkManager.OnClientDisconnectCallback += HandleClientDisconnected;
        }

        private void UnhookNetworkCallbacks()
        {
            if (_networkManager == null) return;
            _networkManager.OnClientConnectedCallback -= HandleClientConnected;
            _networkManager.OnClientDisconnectCallback -= HandleClientDisconnected;
        }

        private void RegisterNamedMessages()
        {
            if (_messagesRegistered || _networkManager == null || _networkManager.CustomMessagingManager == null)
                return;

            var cmm = _networkManager.CustomMessagingManager;
            cmm.RegisterNamedMessageHandler(MsgLobbyUpdate, OnReceiveLobbyUpdate);
            cmm.RegisterNamedMessageHandler(MsgLobbySnapshot, OnReceiveLobbySnapshot);
            cmm.RegisterNamedMessageHandler(MsgStartMatch, OnReceiveStartMatch);
            cmm.RegisterNamedMessageHandler(MsgReturnToLobby, OnReceiveReturnToLobby);
            cmm.RegisterNamedMessageHandler(MsgClientInput, OnReceiveClientInput);
            cmm.RegisterNamedMessageHandler(MsgWorldSnapshot, OnReceiveWorldSnapshot);
            cmm.RegisterNamedMessageHandler(MsgItemEvent, OnReceiveItemEvent);
            cmm.RegisterNamedMessageHandler(MsgTileSpawned, OnReceiveTileSpawned);
            cmm.RegisterNamedMessageHandler(MsgWorldObject, OnReceiveWorldObject);
            cmm.RegisterNamedMessageHandler(MsgClientArenaReady, OnReceiveClientArenaReady);
            cmm.RegisterNamedMessageHandler(MsgChat, OnReceiveChat);
            cmm.RegisterNamedMessageHandler(MsgTournamentState, OnReceiveTournamentState);
            cmm.RegisterNamedMessageHandler(MsgTournamentNextRound, OnReceiveTournamentNextRound);
            cmm.RegisterNamedMessageHandler(MsgScrapState, OnReceiveScrapState);
            cmm.RegisterNamedMessageHandler(MsgScrapEnemies, OnReceiveScrapEnemies);
            cmm.RegisterNamedMessageHandler(MsgScrapEvent, OnReceiveScrapEvent);
            cmm.RegisterNamedMessageHandler(MsgScrapCommand, OnReceiveScrapCommand);
            cmm.RegisterNamedMessageHandler(MsgCreativeEdit, OnReceiveCreativeEdit);
            _messagesRegistered = true;
        }

        private void UnregisterNamedMessages()
        {
            if (!_messagesRegistered || _networkManager == null || _networkManager.CustomMessagingManager == null)
            {
                _messagesRegistered = false;
                return;
            }

            var cmm = _networkManager.CustomMessagingManager;
            cmm.UnregisterNamedMessageHandler(MsgLobbyUpdate);
            cmm.UnregisterNamedMessageHandler(MsgLobbySnapshot);
            cmm.UnregisterNamedMessageHandler(MsgStartMatch);
            cmm.UnregisterNamedMessageHandler(MsgReturnToLobby);
            cmm.UnregisterNamedMessageHandler(MsgClientInput);
            cmm.UnregisterNamedMessageHandler(MsgWorldSnapshot);
            cmm.UnregisterNamedMessageHandler(MsgItemEvent);
            cmm.UnregisterNamedMessageHandler(MsgTileSpawned);
            cmm.UnregisterNamedMessageHandler(MsgWorldObject);
            cmm.UnregisterNamedMessageHandler(MsgClientArenaReady);
            cmm.UnregisterNamedMessageHandler(MsgChat);
            cmm.UnregisterNamedMessageHandler(MsgTournamentState);
            cmm.UnregisterNamedMessageHandler(MsgTournamentNextRound);
            cmm.UnregisterNamedMessageHandler(MsgScrapState);
            cmm.UnregisterNamedMessageHandler(MsgScrapEnemies);
            cmm.UnregisterNamedMessageHandler(MsgScrapEvent);
            cmm.UnregisterNamedMessageHandler(MsgScrapCommand);
            cmm.UnregisterNamedMessageHandler(MsgCreativeEdit);
            _messagesRegistered = false;
        }

        private void HandleClientConnected(ulong clientId)
        {
            RegisterNamedMessages();

            if (IsHost)
            {
                if (clientId != _networkManager.LocalClientId)
                {
                    // F-141: Reject late mid-match joiners cleanly instead of trapping them in an eternal Lobby!
                    if (MatchInProgress)
                    {
                        _networkManager.DisconnectClient(clientId);
                        return;
                    }
                    // Pass null name so AssignClient derives "Player {slot+1}" from the actual slot index (no duplicate names!)
                    int assigned = LobbyState.AssignClient(clientId, null, HatId.None);
                    if (assigned < 0)
                    {
                        _networkManager.DisconnectClient(clientId);
                        return;
                    }
                    LobbyState.EnsureDistinctBotColors(OnlineCarColorUtility.Count);
                    SetStatus($"Player joined slot P{assigned + 1} ({LobbyState.OccupiedCount}/4)");
                }
                BroadcastLobbySnapshot();
                OnLobbyStateChanged?.Invoke();
            }
            else if (IsClientOnly && clientId == _networkManager.LocalClientId)
            {
                SetStatus("Connected to Host! Syncing lobby...");
                SendClientLobbyUpdate(_localPreferredHat, true, _localPreferredColorIndex, includeColor: _hasExplicitLocalColor);
            }
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            if (IsHost)
            {
                int droppedSlot = LobbyState.FindSlotByClientId(clientId);
                if (LobbyState.RemoveClient(clientId))
                {
                    // F-141: If a remote human Client drops mid-match, immediately clear any stuck parsecP inputs
                    // and hand their car over to Smart CPU so the match never stalls with a frozen/spinning zombie car!
                    if (MatchInProgress && droppedSlot > 0 && droppedSlot < OnlineLobbyState.MaxSlots)
                    {
                        HandOverDisconnectedSlotToCpu(droppedSlot);
                    }
                    else if (!MatchInProgress)
                    {
                        LobbyState.CompactOccupiedSlots();
                        LobbyState.EnsureDistinctBotColors(OnlineCarColorUtility.Count);
                    }
                    SetStatus($"Player P{droppedSlot + 1} disconnected ({LobbyState.OccupiedCount}/4)");
                    BroadcastLobbySnapshot();
                    OnLobbyStateChanged?.Invoke();
                }
            }
            else if (IsClientOnly && clientId == _networkManager.LocalClientId)
            {
                if (_activeTransitionCoroutine != null)
                {
                    StopCoroutine(_activeTransitionCoroutine);
                    _activeTransitionCoroutine = null;
                }
                _transitioningToArena = false;
                UnregisterNamedMessages();
                UnhookNetworkCallbacks();
                SetStatus("Disconnected from server.");
                Role = OnlineRole.OfflineLocal;
                MatchInProgress = false;
                _returningToLobby = false;
                _autoOpenRoomOnLobbyLoad = false;
                LocalSlotIndex = 0;
                ClearWorldReplicationBuffers();
                ChatHistory.Clear();
                LobbyState = new OnlineLobbyState();
                OnLobbyStateChanged?.Invoke();

                // F-043: Never leave a disconnected Client stranded with frozen kinematic cars in the Arena!
                if (SceneManager.GetActiveScene().name.Contains("ProceduralMap"))
                {
                    Time.timeScale = 1f;
                    foreach (GameObject oldPm in GameObject.FindGameObjectsWithTag("PlayersManager"))
                    {
                        if (oldPm != null) Destroy(oldPm);
                    }
                    SceneManager.LoadScene("Menu");
                }
            }
        }

        private void SendClientLobbyUpdate(HatId hat, bool ready, int colorIndex, bool includeColor = true)
        {
            if (!IsClientOnly) return;
            var prog = PlayerProgressionStore.Shared;
            var pkt = new OnlineLobbyUpdatePacket
            {
                Hat = hat,
                Ready = ready,
                ColorIndex = (byte)OnlineCarColorUtility.WrapIndex(colorIndex),
                HasColor = includeColor,
                HasProgression = true,
                PlayerLevel = (ushort)Mathf.Clamp(prog.Level, 1, PlayerProgressionStore.MaxLevelBeforePrestige),
                Prestige = (byte)Mathf.Clamp(prog.Prestige, 0, 255),
                Title = prog.EquippedTitle,
                Trail = prog.EquippedTrail,
                Underglow = prog.EquippedUnderglow,
                PaintFinish = prog.EquippedPaintFinish,
                WheelStyle = prog.EquippedWheelStyle,
                SpoilerStyle = prog.EquippedSpoiler,
                KoExplosion = prog.EquippedKoExplosion
            };
            SendNamedMessage(MsgLobbyUpdate, NetworkManager.ServerClientId, pkt.Serialize(), NetworkDelivery.ReliableSequenced);
        }

        private void BroadcastLobbySnapshot()
        {
            if (!IsHost) return;
            SendNamedMessageToAllClients(MsgLobbySnapshot, LobbyState.Serialize(), NetworkDelivery.ReliableSequenced);
        }

        private void SendNamedMessage(string messageName, ulong targetClientId, byte[] payload, NetworkDelivery delivery)
        {
            if (_networkManager == null || _networkManager.CustomMessagingManager == null || payload == null)
                return;

            using (var writer = new FastBufferWriter(payload.Length + 4, Allocator.Temp))
            {
                writer.WriteValueSafe(payload.Length);
                writer.WriteBytesSafe(payload, payload.Length);
                _networkManager.CustomMessagingManager.SendNamedMessage(messageName, targetClientId, writer, delivery);
            }
        }

        private void SendNamedMessageToAllClients(string messageName, byte[] payload, NetworkDelivery delivery)
        {
            if (_networkManager == null || _networkManager.CustomMessagingManager == null || payload == null)
                return;

            using (var writer = new FastBufferWriter(payload.Length + 4, Allocator.Temp))
            {
                writer.WriteValueSafe(payload.Length);
                writer.WriteBytesSafe(payload, payload.Length);
                _networkManager.CustomMessagingManager.SendNamedMessageToAll(messageName, writer, delivery);
            }
        }

        private static byte[] ReadBytes(FastBufferReader reader)
        {
            if (!reader.TryBeginRead(sizeof(int))) return Array.Empty<byte>();
            reader.ReadValue(out int len);
            if (len <= 0 || len > 65536 || !reader.TryBeginRead(len)) return Array.Empty<byte>();
            byte[] buf = new byte[len];
            reader.ReadBytes(ref buf, len);
            return buf;
        }

        private void OnReceiveLobbyUpdate(ulong senderClientId, FastBufferReader reader)
        {
            if (!IsHost) return;
            byte[] data = ReadBytes(reader);
            if (data.Length < 2) return;
            int slot = LobbyState.FindSlotByClientId(senderClientId);
            if (slot < 0) return;

            OnlineLobbyUpdatePacket pkt = OnlineLobbyUpdatePacket.Deserialize(data);
            LobbyState.Slots[slot].Hat = pkt.Hat;
            LobbyState.Slots[slot].Ready = pkt.Ready;
            if (pkt.HasColor)
            {
                LobbyState.Slots[slot].ColorIndex = OnlineCarColorUtility.WrapIndex(pkt.ColorIndex);
                LobbyState.EnsureDistinctBotColors(OnlineCarColorUtility.Count);
            }
            if (pkt.HasProgression)
            {
                LobbyState.Slots[slot].PlayerLevel = pkt.PlayerLevel < 1 ? (ushort)1 : pkt.PlayerLevel;
                LobbyState.Slots[slot].Prestige = pkt.Prestige;
                LobbyState.Slots[slot].Title = pkt.Title;
                LobbyState.Slots[slot].Trail = pkt.Trail;
                LobbyState.Slots[slot].Underglow = pkt.Underglow;
                LobbyState.Slots[slot].PaintFinish = pkt.PaintFinish;
                LobbyState.Slots[slot].WheelStyle = pkt.WheelStyle;
                LobbyState.Slots[slot].SpoilerStyle = pkt.SpoilerStyle;
                LobbyState.Slots[slot].KoExplosion = pkt.KoExplosion;
            }
            BroadcastLobbySnapshot();
            OnLobbyStateChanged?.Invoke();
        }

        private void OnReceiveLobbySnapshot(ulong senderClientId, FastBufferReader reader)
        {
            if (IsHost) return;
            byte[] data = ReadBytes(reader);
            if (!OnlineLobbyState.TryDeserialize(data, out OnlineLobbyState parsedLobby)) return;
            LobbyState = parsedLobby;
            LocalSlotIndex = LobbyState.FindSlotByClientId(_networkManager.LocalClientId);

            if (IsClientOnly && LocalSlotIndex >= 0 && LocalSlotIndex < OnlineLobbyState.MaxSlots)
            {
                var mySlot = LobbyState.Slots[LocalSlotIndex];
                if (!_clientInitialSyncSent)
                {
                    _clientInitialSyncSent = true;
                    if (!_hasExplicitLocalColor)
                        _localPreferredColorIndex = mySlot.ColorIndex;

                    if (mySlot.Hat != _localPreferredHat || (_hasExplicitLocalColor && mySlot.ColorIndex != _localPreferredColorIndex))
                    {
                        mySlot.Hat = _localPreferredHat;
                        if (_hasExplicitLocalColor)
                            mySlot.ColorIndex = _localPreferredColorIndex;
                        SendClientLobbyUpdate(_localPreferredHat, mySlot.Ready, _localPreferredColorIndex, includeColor: _hasExplicitLocalColor);
                    }
                }
                else
                {
                    _localPreferredHat = mySlot.Hat;
                    _localPreferredColorIndex = mySlot.ColorIndex;
                }
            }

            GameModeConfig.CurrentMode = LobbyState.Mode;
            GameModeConfig.CurrentMapType = LobbyState.MapType;
            GameModeConfig.CurrentRaceMapType = LobbyState.RaceMapType;
            if (LobbyState.TournamentModeEnabled)
            {
                GameModeConfig.TournamentRoundCount = LobbyState.TournamentRoundCount;
                GameModeConfig.CurrentTournamentCup = LobbyState.TournamentCup;
                GameModeConfig.IsTournamentModeEnabled = true;
            }
            else
            {
                GameModeConfig.IsTournamentModeEnabled = false;
                GameModeConfig.IsRandomMatchEnabled = LobbyState.RandomMatchEnabled;
                GameModeConfig.IsRandomMapEnabled = LobbyState.RandomMapEnabled;
            }
            GameModeConfig.HotPotatoRule = LobbyState.HotPotatoRule;
            GameModeConfig.HotPotatoBombDuration = LobbyState.BombDuration;
            if (LobbyState.CrownRushTargetScore >= 25)
                GameModeConfig.CrownRushTargetScore = LobbyState.CrownRushTargetScore;
            GameModeConfig.CurrentScrapDifficulty = LobbyState.ScrapDifficulty;
            GameModeConfig.SetEffectiveAiPlayerCount(LobbyState.AiPlayerCount);
            GameModeConfig.OnlineChatTtsEnabled = LobbyState.ChatTtsEnabled;

            SetStatus($"Connected to '{LobbyState.RoomName}' as P{LocalSlotIndex + 1}");
            OnLobbyStateChanged?.Invoke();
        }

        private void OnReceiveStartMatch(ulong senderClientId, FastBufferReader reader)
        {
            if (IsHost || MatchInProgress || _transitioningToArena) return;
            byte[] data = ReadBytes(reader);
            if (!OnlineLobbyState.TryDeserialize(data, out OnlineLobbyState parsedLobby)) return;
            CampaignSession.ExitCampaign(openCampaignModalNext: false);
            LobbyState = parsedLobby;
            LocalSlotIndex = LobbyState.FindSlotByClientId(_networkManager.LocalClientId);

            GameModeConfig.CurrentMode = LobbyState.Mode;
            GameModeConfig.CurrentMapType = LobbyState.MapType;
            GameModeConfig.CurrentRaceMapType = LobbyState.RaceMapType;
            if (LobbyState.TournamentModeEnabled)
            {
                GameModeConfig.TournamentRoundCount = LobbyState.TournamentRoundCount;
                GameModeConfig.CurrentTournamentCup = LobbyState.TournamentCup;
                GameModeConfig.IsTournamentModeEnabled = true;
            }
            else
            {
                TournamentSession.EndTournament();
                GameModeConfig.IsTournamentModeEnabled = false;
                GameModeConfig.IsRandomMatchEnabled = LobbyState.RandomMatchEnabled;
                GameModeConfig.IsRandomMapEnabled = LobbyState.RandomMapEnabled;
            }
            GameModeConfig.HotPotatoRule = LobbyState.HotPotatoRule;
            GameModeConfig.HotPotatoBombDuration = LobbyState.BombDuration;
            if (LobbyState.CrownRushTargetScore >= 25)
                GameModeConfig.CrownRushTargetScore = LobbyState.CrownRushTargetScore;
            GameModeConfig.CurrentScrapDifficulty = LobbyState.ScrapDifficulty;
            GameModeConfig.SetEffectiveAiPlayerCount(LobbyState.AiPlayerCount);
            GameModeConfig.OnlineChatTtsEnabled = LobbyState.ChatTtsEnabled;
            MatchInProgress = true;
            _returningToLobby = false;
            _autoOpenRoomOnLobbyLoad = false;
            ClearWorldReplicationBuffers();

            StartTransitionCoroutine(TransitionToOnlineArenaCoroutine());
        }

        private void OnReceiveTournamentState(ulong senderClientId, FastBufferReader reader)
        {
            if (IsHost) return;
            byte[] data = ReadBytes(reader);
            if (!OnlineTournamentSyncPacket.TryDeserialize(data, out OnlineTournamentSyncPacket pkt)) return;
            TournamentSession.ApplyNetworkSnapshot(pkt);
            OnTournamentStateReceived?.Invoke(pkt);
        }

        private void OnReceiveTournamentNextRound(ulong senderClientId, FastBufferReader reader)
        {
            if (IsHost) return;
            byte[] data = ReadBytes(reader);
            if (!OnlineTournamentSyncPacket.TryDeserialize(data, out OnlineTournamentSyncPacket pkt)) return;
            TournamentSession.ApplyNetworkSnapshot(pkt);
            LobbyState.Mode = GameModeConfig.CurrentMode;
            LobbyState.MapType = GameModeConfig.CurrentMapType;
            LobbyState.RaceMapType = GameModeConfig.CurrentRaceMapType;
            LobbyState.TournamentModeEnabled = true;
            MatchInProgress = true;
            _returningToLobby = false;
            ClearWorldReplicationBuffers();
            StartTransitionCoroutine(TransitionToNextTournamentRoundCoroutine());
        }

        private void OnReceiveChat(ulong senderClientId, FastBufferReader reader)
        {
            byte[] data = ReadBytes(reader);
            if (!OnlineChatPacket.TryDeserialize(data, out OnlineChatPacket pkt)) return;
            if (string.IsNullOrEmpty(pkt.Message)) return;

            if (IsHost)
            {
                // Host already delivered its own local broadcast when SendChatMessage ran
                if (_networkManager != null && senderClientId == _networkManager.LocalClientId)
                    return;

                int verifiedSlot = LobbyState.FindSlotByClientId(senderClientId);
                if (verifiedSlot < 0 || verifiedSlot >= OnlineLobbyState.MaxSlots)
                    return;

                pkt.SenderSlot = (byte)verifiedSlot;
                pkt.SenderName = OnlineChatPacket.SanitizeName(LobbyState.Slots[verifiedSlot].PlayerName, verifiedSlot);
                pkt.VoiceStyle = (byte)verifiedSlot;

                RecordAndDeliverChatLocally(pkt);
                SendNamedMessageToAllClients(MsgChat, pkt.Serialize(), NetworkDelivery.ReliableSequenced);
            }
            else if (IsClientOnly)
            {
                RecordAndDeliverChatLocally(pkt);
            }
        }

        private void OnReceiveReturnToLobby(ulong senderClientId, FastBufferReader reader)
        {
            if (IsHost) return;
            byte[] data = ReadBytes(reader);
            if (OnlineLobbyState.TryDeserialize(data, out OnlineLobbyState parsedLobby))
            {
                LobbyState = parsedLobby;
                LocalSlotIndex = LobbyState.FindSlotByClientId(_networkManager.LocalClientId);
                GameModeConfig.CurrentMode = LobbyState.Mode;
                GameModeConfig.CurrentMapType = LobbyState.MapType;
                GameModeConfig.CurrentRaceMapType = LobbyState.RaceMapType;
                if (LobbyState.TournamentModeEnabled)
                {
                    GameModeConfig.TournamentRoundCount = LobbyState.TournamentRoundCount;
                    GameModeConfig.CurrentTournamentCup = LobbyState.TournamentCup;
                    GameModeConfig.IsTournamentModeEnabled = true;
                }
                else
                {
                    GameModeConfig.IsTournamentModeEnabled = false;
                    GameModeConfig.IsRandomMatchEnabled = LobbyState.RandomMatchEnabled;
                }
                GameModeConfig.HotPotatoRule = LobbyState.HotPotatoRule;
                GameModeConfig.HotPotatoBombDuration = LobbyState.BombDuration;
                if (LobbyState.CrownRushTargetScore >= 25)
                    GameModeConfig.CrownRushTargetScore = LobbyState.CrownRushTargetScore;
                GameModeConfig.SetEffectiveAiPlayerCount(LobbyState.AiPlayerCount);
                GameModeConfig.OnlineChatTtsEnabled = LobbyState.ChatTtsEnabled;
            }

            TournamentSession.EndTournament();

            if (_returningToLobby) return;
            _returningToLobby = true;
            _transitioningToArena = false;
            MatchInProgress = false;
            _autoOpenRoomOnLobbyLoad = true;
            ClearWorldReplicationBuffers();
            SetStatus($"Returning to '{LobbyState.RoomName}' lobby...");
            OnLobbyStateChanged?.Invoke();

            StartTransitionCoroutine(ReturnToOnlineLobbyCoroutine());
        }

        private void OnReceiveClientInput(ulong senderClientId, FastBufferReader reader)
        {
            if (!IsHost) return;
            byte[] data = ReadBytes(reader);
            if (!OnlineInputPacket.TryDeserialize(data, out OnlineInputPacket packet)) return;
            int slot = LobbyState.FindSlotByClientId(senderClientId);
            if (slot >= 0)
            {
                packet.SlotIndex = (byte)slot;
                OnRemoteInputReceived?.Invoke(packet);
            }
        }

        private void OnReceiveWorldSnapshot(ulong senderClientId, FastBufferReader reader)
        {
            if (IsHost || !MatchInProgress) return;
            byte[] data = ReadBytes(reader);
            if (!OnlineWorldSnapshot.TryDeserialize(data, out OnlineWorldSnapshot snap)) return;
            OnWorldSnapshotReceived?.Invoke(snap);
        }

        private void OnReceiveItemEvent(ulong senderClientId, FastBufferReader reader)
        {
            if (IsHost) return;
            byte[] data = ReadBytes(reader);
            if (!OnlineItemEventPacket.TryDeserialize(data, out OnlineItemEventPacket ev)) return;
            OnItemEventReceived?.Invoke(ev);
        }

        private void OnReceiveTileSpawned(ulong senderClientId, FastBufferReader reader)
        {
            if (IsHost) return;
            byte[] data = ReadBytes(reader);
            if (!OnlineTileSpawnPacket.TryDeserialize(data, out OnlineTileSpawnPacket pkt)) return;
            if (OnTileSpawnedReceived != null)
                OnTileSpawnedReceived.Invoke(pkt);
            else
            {
                if (_pendingClientTiles.Count >= MaxPendingClientTiles)
                    _pendingClientTiles.RemoveAt(0);
                _pendingClientTiles.Add(pkt);
            }
        }

        private void OnReceiveWorldObject(ulong senderClientId, FastBufferReader reader)
        {
            if (IsHost) return;
            byte[] data = ReadBytes(reader);
            if (!OnlineWorldObjectPacket.TryDeserialize(data, out OnlineWorldObjectPacket pkt)) return;
            if (OnWorldObjectReceived != null)
                OnWorldObjectReceived.Invoke(pkt);
            else
            {
                if (_pendingClientWorldObjects.Count >= MaxPendingClientWorldObjects)
                    _pendingClientWorldObjects.RemoveAt(0);
                _pendingClientWorldObjects.Add(pkt);
            }
        }

        private void OnReceiveClientArenaReady(ulong senderClientId, FastBufferReader reader)
        {
            if (!IsHost) return;
            ReadBytes(reader);
            // Replay every procedural tile already spawned by the Host so late-loading Clients build the exact same road!
            for (int i = 0; i < _hostSpawnedTiles.Count; i++)
            {
                SendNamedMessage(MsgTileSpawned, senderClientId, _hostSpawnedTiles[i].Serialize(), NetworkDelivery.ReliableSequenced);
            }
            // F-042: Replay every active Derby box, obstacle, and Chaos Event so late-loading Clients match Host 100%!
            foreach (var kv in _hostActiveWorldObjects)
            {
                SendNamedMessage(MsgWorldObject, senderClientId, kv.Value.Serialize(), NetworkDelivery.ReliableSequenced);
            }
            if (_hasHostActiveChaosEvent)
            {
                SendNamedMessage(MsgWorldObject, senderClientId, _hostActiveChaosEvent.Serialize(), NetworkDelivery.ReliableSequenced);
            }
            if (_hasHostFallingPlatformsState)
            {
                SendNamedMessage(MsgWorldObject, senderClientId, _hostFallingPlatformsState.Serialize(), NetworkDelivery.ReliableSequenced);
            }
            foreach (var kv in _hostCreativeCells)
            {
                SendNamedMessage(MsgWorldObject, senderClientId, kv.Value.Serialize(), NetworkDelivery.ReliableSequenced);
            }
            if (_hasHostCreativePhaseState)
            {
                SendNamedMessage(MsgWorldObject, senderClientId, _hostCreativePhaseState.Serialize(), NetworkDelivery.ReliableSequenced);
            }
            OnHostClientArenaReady?.Invoke(senderClientId);
        }

        private void OnReceiveCreativeEdit(ulong senderClientId, FastBufferReader reader)
        {
            if (!IsHost) return;
            byte[] data = ReadBytes(reader);
            if (data == null || data.Length < 4) return;
            int packedReq = BitConverter.ToInt32(data, 0);
            if (MotorBrawl.Derby.CreativeArenaController.Instance != null)
                MotorBrawl.Derby.CreativeArenaController.Instance.HandleHostClientEditRequest(packedReq);
            else if (MotorBrawl.Race.CreativeRaceController.Instance != null)
                MotorBrawl.Race.CreativeRaceController.Instance.HandleHostClientEditRequest(packedReq);
        }

        private void OnReceiveScrapState(ulong senderClientId, FastBufferReader reader)
        {
            if (IsHost) return;
            byte[] data = ReadBytes(reader);
            if (!ScrapStatePacket.TryDeserialize(data, out ScrapStatePacket pkt)) return;
            if (OnScrapStateReceived != null)
                OnScrapStateReceived.Invoke(pkt);
            else
                _pendingClientScrapState = pkt;
        }

        private void OnReceiveScrapEnemies(ulong senderClientId, FastBufferReader reader)
        {
            if (IsHost) return;
            byte[] data = ReadBytes(reader);
            if (!ScrapEnemySnapshotPacket.TryDeserialize(data, out ScrapEnemySnapshotPacket pkt)) return;
            OnScrapEnemiesReceived?.Invoke(pkt);
        }

        private void OnReceiveScrapEvent(ulong senderClientId, FastBufferReader reader)
        {
            if (IsHost) return;
            byte[] data = ReadBytes(reader);
            if (!ScrapEventPacket.TryDeserialize(data, out ScrapEventPacket ev)) return;
            if (OnScrapEventReceived != null)
                OnScrapEventReceived.Invoke(ev);
            else
            {
                if (_pendingClientScrapEvents.Count >= 32)
                    _pendingClientScrapEvents.RemoveAt(0);
                _pendingClientScrapEvents.Add(ev);
            }
        }

        private void OnReceiveScrapCommand(ulong senderClientId, FastBufferReader reader)
        {
            if (!IsHost) return;
            int verifiedSlot = LobbyState.FindSlotByClientId(senderClientId);
            if (verifiedSlot < 0 || verifiedSlot >= OnlineLobbyState.MaxSlots) return;
            byte[] data = ReadBytes(reader);
            if (!ScrapCommandPacket.TryDeserialize(data, out ScrapCommandPacket cmd)) return;
            OnScrapCommandReceived?.Invoke(verifiedSlot, cmd);
        }

        private IEnumerator TransitionToOnlineArenaCoroutine()
        {
            _transitioningToArena = true;
            try
            {
                Time.timeScale = 1f;
                // On Host, allow a brief transport flush so MsgStartMatch reaches Clients cleanly before synchronous scene load
                if (IsHost)
                {
                    yield return new WaitForSecondsRealtime(0.12f);
                    if (!IsOnlineSessionActive || !MatchInProgress) yield break;
                }

                // Reuse the active Lobby's PlayersManager directly when already in Current Building Scene
                // (preserving chosen car colors & hats with zero stale DontDestroyOnLoad duplicates!)
                GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
                if (pmObj == null || !pmObj.activeInHierarchy)
                {
                    SceneManager.LoadScene("Current Building Scene");
                    yield return null;
                    yield return null;
                    if (!IsOnlineSessionActive || !MatchInProgress) yield break;
                    pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
                }

                if (pmObj != null)
                {
                    PlayersManager pm = pmObj.GetComponent<PlayersManager>();
                    if (pm != null && pm.players != null)
                    {
                        int maxSlots = Mathf.Min(OnlineLobbyState.MaxSlots, pm.players.Length);
                        int humans = Mathf.Max(1, LobbyState.OccupiedCount);
                        // F-195: In online SCRAP, solo host (1 human) always gets at least 1 co-op AI; 2+ humans can play with 0 CPUs!
                        int requestedBots = (LobbyState.Mode == MatchMode.Scrap && humans == 1)
                            ? Mathf.Max(1, (int)LobbyState.AiPlayerCount)
                            : LobbyState.AiPlayerCount;
                        int botsAllowed = Mathf.Clamp(requestedBots, GameModeConfig.MinAiPlayers, Mathf.Min(GameModeConfig.MaxAiPlayers, OnlineLobbyState.MaxSlots - humans));
                        int botsAssigned = 0;
                        int activeSlots = 0;

                        for (int i = 0; i < maxSlots; i++)
                        {
                            Transform p = pm.GetPlayer(i);
                            if (p == null) continue;
                            var slot = LobbyState.Slots[i];
                            PlayerVehicleScript v = p.GetComponent<PlayerVehicleScript>();
                            IA ia = p.GetComponent<IA>();
                            PlayerInputs pInputs = p.GetComponent<PlayerInputs>();
                            GameObject slotRoot = p.parent != null ? p.parent.gameObject : p.gameObject;

                            bool isHuman = slot.Occupied || i == 0;
                            bool isBot = !isHuman && botsAssigned < botsAllowed;
                            if (isBot) botsAssigned++;

                            bool slotEnabled = isHuman || isBot;
                            slotRoot.SetActive(slotEnabled);
                            if (!slotEnabled)
                            {
                                if (v != null) v.iaEnabled = false;
                                if (ia != null) ia.parsecEnabled = false;
                                continue;
                            }

                            activeSlots++;
                            if (IsHost)
                            {
                                bool isRemoteHuman = i > 0 && slot.Occupied;
                                if (v != null) v.iaEnabled = isBot;
                                bool hostNeedsFallbackDrive = (i == 0) && (pInputs == null || !pInputs.Inited());
                                if (ia != null) ia.parsecEnabled = isRemoteHuman || hostNeedsFallbackDrive;
                                // F-078: Prevent local Host controllers from ever hijacking remote Client or AI cars!
                                if ((isRemoteHuman || isBot) && pInputs != null)
                                {
                                    pInputs.EnableGeneralInputs(false);
                                    pInputs.EnableMenuInputs(false);
                                }
                            }
                            else
                            {
                                if (v != null) v.iaEnabled = false;
                                if (ia != null) ia.parsecEnabled = false;
                                if (pInputs != null)
                                {
                                    pInputs.EnableGeneralInputs(false);
                                    pInputs.EnableMenuInputs(false);
                                }
                            }

                            // F-078 / F-144: Keep car roof labels crisp, single-line, and accurate (P1..P4 for humans, CPU for bots)
                            Transform chasis = p.Find("vehicleChasis");
                            Transform numTxt = chasis != null ? chasis.Find("PlayerNumText") : null;
                            TMPro.TextMeshPro tmPro = numTxt != null ? numTxt.GetComponent<TMPro.TextMeshPro>() : null;
                            if (tmPro != null)
                            {
                                tmPro.text = isBot ? "CPU" : $"P{i + 1}";
                                tmPro.enableWordWrapping = false;
                                tmPro.overflowMode = TMPro.TextOverflowModes.Overflow;
                                if (isBot)
                                    tmPro.fontSize = 22f;
                            }

                            OnlineCarColorUtility.ApplyColorToCar(p, slot.ColorIndex, applyToonIfEnabled: true);

                            var hat = p.GetComponent<MotorBrawl.Cosmetics.CarHatAttachment>();
                            if (hat == null) hat = p.gameObject.AddComponent<MotorBrawl.Cosmetics.CarHatAttachment>();
                            hat.EquipHat(slot.Hat);
                        }

                        pm.numOfPlayers = Mathf.Clamp(activeSlots, 1, OnlineLobbyState.MaxSlots);
                    }
                }

                SceneManager.LoadScene("ProceduralMapSceneTest");
            }
            finally
            {
                _transitioningToArena = false;
                _activeTransitionCoroutine = null;
            }
        }

        private IEnumerator ReturnToOnlineLobbyCoroutine()
        {
            try
            {
                Time.timeScale = 1f;
                // Allow reliable MsgReturnToLobby packet to flush over transport before Host loads scene
                if (IsHost)
                {
                    yield return new WaitForSecondsRealtime(0.14f);
                    if (!IsOnlineSessionActive) yield break;
                }

                // Destroy stale DontDestroyOnLoad PlayersManagers from the finished match so Lobby spawns fresh cars cleanly
                foreach (GameObject oldPm in GameObject.FindGameObjectsWithTag("PlayersManager"))
                {
                    if (oldPm != null)
                    {
                        oldPm.tag = "Untagged";
                        oldPm.SetActive(false);
                        Destroy(oldPm);
                    }
                }
                yield return null;
                if (!IsOnlineSessionActive) yield break;

                SceneManager.LoadScene("Current Building Scene");
            }
            finally
            {
                _activeTransitionCoroutine = null;
            }
        }

        /// <summary>
        /// F-141: Clears stuck remote inputs and smoothly transfers a mid-match disconnected Client's car
        /// to Smart CPU control on Host so remaining players finish the round cleanly.
        /// </summary>
        public void HandOverDisconnectedSlotToCpu(int slotIndex)
        {
            if (slotIndex <= 0 || slotIndex >= OnlineLobbyState.MaxSlots) return;

            // F-269 (#10): Persist CPU takeover in Active Tournament Engine so Rounds 2..N keep driving this slot!
            if (TournamentSession.IsActive && TournamentSession.ActiveEngine != null)
            {
                TournamentSession.ActiveEngine.SetSlotCpu(slotIndex, true);
                if (IsHost)
                    HostBroadcastTournamentState(TournamentSession.ActiveEngine.BuildNetworkPacket());
            }

            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            if (pmObj == null) return;
            PlayersManager pm = pmObj.GetComponent<PlayersManager>();
            if (pm == null || pm.players == null || slotIndex >= pm.players.Length) return;

            Transform p = pm.GetPlayer(slotIndex);
            if (p == null) return;

            PlayerInputs pInputs = p.GetComponent<PlayerInputs>();
            if (pInputs != null)
            {
                pInputs.parsecP.forward = false;
                pInputs.parsecP.backward = false;
                pInputs.parsecP.left = false;
                pInputs.parsecP.right = false;
                pInputs.parsecP.drift = false;
                pInputs.parsecP.upArrow = false;
                pInputs.parsecP.downArrow = false;
                pInputs.parsecP.leftArrow = false;
                pInputs.parsecP.rightArrow = false;
            }

            IA ia = p.GetComponent<IA>();
            if (ia != null) ia.parsecEnabled = false;

            PlayerVehicleScript pv = p.GetComponent<PlayerVehicleScript>();
            if (pv != null) pv.iaEnabled = true;

            Transform chasis = p.Find("vehicleChasis");
            Transform numTxt = chasis != null ? chasis.Find("PlayerNumText") : null;
            TMPro.TextMeshPro tmPro = numTxt != null ? numTxt.GetComponent<TMPro.TextMeshPro>() : null;
            if (tmPro != null)
            {
                tmPro.text = "CPU";
                tmPro.enableWordWrapping = false;
                tmPro.overflowMode = TMPro.TextOverflowModes.Overflow;
                tmPro.fontSize = 22f;
            }
            OnHostSlotHandedToCpu?.Invoke(slotIndex);
        }

        private void SetStatus(string status)
        {
            StatusMessage = status;
            OnStatusChanged?.Invoke(status);
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            PlayerProgressionStore.Shared.OnProgressionChanged -= HandleLocalProgressionChanged;
            if (Instance == this)
            {
                Disconnect();
                Instance = null;
            }
        }
    }
}
