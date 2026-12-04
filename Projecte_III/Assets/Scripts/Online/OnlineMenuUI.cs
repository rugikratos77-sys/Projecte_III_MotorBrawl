using System.Collections.Generic;
using MotorBrawl.Core;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MotorBrawl.Online
{
    /// <summary>
    /// Full standalone Online Multiplayer UI:
    /// - Main Menu "ONLINE MULTIPLAYER" button (next to Local Play)
    /// - Server Browser modal: Host Room, live LAN Server List, Direct IP connect, and Connected Lobby view
    /// - Compact "Standalone Online (LAN / IP)" shortcut in Current Building Scene alongside legacy Parsec
    /// </summary>
    public class OnlineMenuUI : MonoBehaviour
    {
        private GameObject _canvasObj;
        private GameObject _entryButtonObj;
        private GameObject _modalRoot;
        private GameObject _browserPanel;
        private GameObject _lobbyPanel;

        private TMP_InputField _roomNameInput;
        private TMP_InputField _hostPortInput;
        private TMP_InputField _directIpInput;
        private TMP_InputField _directPortInput;

        private TextMeshProUGUI _statusText;
        private TextMeshProUGUI _hostIpHintText;
        private TextMeshProUGUI _hostModeButtonText;
        private Transform _serverListContainer;
        private TextMeshProUGUI _emptyListLabel;

        // Connected lobby widgets
        private TextMeshProUGUI _lobbyTitleText;
        private TextMeshProUGUI _lobbySlotsText;
        private TextMeshProUGUI _lobbyHatText;
        private GameObject _hostControlsGroup;
        private TextMeshProUGUI _lobbyModeButtonText;

        private MainMenuManageInputs _mainMenuInputs;
        private bool _isMainMenu;

        public bool IsModalOpen => _modalRoot != null && _modalRoot.activeSelf;

        private void Start()
        {
            _isMainMenu = SceneManager.GetActiveScene().name == "Menu";
            if (_isMainMenu)
                _mainMenuInputs = FindObjectOfType<MainMenuManageInputs>();

            OnlineMultiplayerManager net = OnlineMultiplayerManager.EnsureInstance();
            net.OnLobbyStateChanged += RefreshView;
            net.OnStatusChanged += UpdateStatusText;
            net.Discovery.OnServerListUpdated += RebuildServerListRows;

            BuildUI();
            RefreshView();
        }

        private void OnDestroy()
        {
            if (OnlineMultiplayerManager.Instance != null)
            {
                OnlineMultiplayerManager.Instance.OnLobbyStateChanged -= RefreshView;
                OnlineMultiplayerManager.Instance.OnStatusChanged -= UpdateStatusText;
                if (OnlineMultiplayerManager.Instance.Discovery != null)
                {
                    OnlineMultiplayerManager.Instance.Discovery.OnServerListUpdated -= RebuildServerListRows;
                    OnlineMultiplayerManager.Instance.Discovery.StopListening();
                }
            }
            if (_canvasObj != null) Destroy(_canvasObj);
        }

        private void Update()
        {
            if (_isMainMenu && _entryButtonObj != null && !IsModalOpen)
            {
                bool show = _mainMenuInputs == null || _mainMenuInputs.menuState == MainMenuManageInputs.MenuState.MAIN;
                if (_entryButtonObj.activeSelf != show)
                    _entryButtonObj.SetActive(show);
            }

            if (IsModalOpen && Input.GetKeyDown(KeyCode.Escape))
            {
                CloseModal();
            }
        }

        public void OpenModal()
        {
            if (_modalRoot == null) return;
            _modalRoot.SetActive(true);
            OnlineMultiplayerManager.EnsureInstance().Discovery.StartListening();
            RebuildServerListRows();
            RefreshView();
            PlayClickSfx();
        }

        public void CloseModal()
        {
            if (_modalRoot == null) return;
            _modalRoot.SetActive(false);
            if (OnlineMultiplayerManager.Instance != null && OnlineMultiplayerManager.Instance.Discovery != null)
                OnlineMultiplayerManager.Instance.Discovery.StopListening();
            PlayClickSfx();
        }

        public void OnHostClicked()
        {
            string roomName = _roomNameInput != null ? _roomNameInput.text : "MotorBrawl Room";
            ushort port = ParsePort(_hostPortInput != null ? _hostPortInput.text : "7777");
            OnlineMultiplayerManager.EnsureInstance().StartHost(roomName, port);
            PlayClickSfx();
            RefreshView();
        }

        public void OnDirectConnectClicked()
        {
            string ip = _directIpInput != null ? _directIpInput.text : "127.0.0.1";
            ushort port = ParsePort(_directPortInput != null ? _directPortInput.text : "7777");
            OnlineMultiplayerManager.EnsureInstance().StartClient(ip, port);
            PlayClickSfx();
            RefreshView();
        }

        public void OnJoinDiscoveredServer(DiscoveredServerInfo server)
        {
            if (server == null) return;
            OnlineMultiplayerManager.EnsureInstance().StartClient(server.HostAddress, server.GamePort);
            PlayClickSfx();
            RefreshView();
        }

        public void OnRefreshServersClicked()
        {
            var net = OnlineMultiplayerManager.EnsureInstance();
            net.Discovery.ClearServers();
            net.Discovery.StartListening();
            PlayClickSfx();
        }

        public void OnToggleOnlineMatchMode()
        {
            GameModeConfig.ToggleMatchMode();
            if (OnlineMultiplayerManager.Instance != null && OnlineMultiplayerManager.Instance.IsHost)
                OnlineMultiplayerManager.Instance.UpdateHostMatchSettings();
            PlayClickSfx();
            RefreshView();
        }

        public void OnStartOnlineMatchClicked()
        {
            if (OnlineMultiplayerManager.Instance != null && OnlineMultiplayerManager.Instance.IsHost)
            {
                PlayClickSfx();
                OnlineMultiplayerManager.Instance.HostStartMatch();
            }
        }

        public void OnDisconnectClicked()
        {
            if (OnlineMultiplayerManager.Instance != null)
                OnlineMultiplayerManager.Instance.Disconnect();
            PlayClickSfx();
            RefreshView();
        }

        private void BuildUI()
        {
            _canvasObj = new GameObject("OnlineMultiplayerCanvas");
            Canvas canvas = _canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 18;

            CanvasScaler scaler = _canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            _canvasObj.AddComponent<GraphicRaycaster>();

            // Entry button: bottom-left on Main Menu (or top-right in Current Building Scene next to Parsec)
            Vector2 entryAnchor = _isMainMenu ? new Vector2(0f, 0f) : new Vector2(1f, 1f);
            Vector2 entryPos = _isMainMenu ? new Vector2(42f, 42f) : new Vector2(-18f, -14f);
            Vector2 entrySize = _isMainMenu ? new Vector2(360f, 68f) : new Vector2(280f, 42f);

            Button entryBtn = CreateButton("OnlineMultiplayerEntryBtn", _canvasObj.transform,
                entryAnchor, entryPos, entrySize,
                new Color(0.14f, 0.56f, 0.42f, 0.95f),
                _isMainMenu ? "ONLINE MULTIPLAYER\n<size=14>LAN Discovery & Direct IP</size>" : "ONLINE (LAN / DIRECT IP)",
                _isMainMenu ? 22f : 16f, OpenModal);
            _entryButtonObj = entryBtn.gameObject;

            BuildModal();
        }

        private void BuildModal()
        {
            _modalRoot = new GameObject("OnlineMultiplayerModal");
            _modalRoot.transform.SetParent(_canvasObj.transform, false);
            RectTransform backdropRt = _modalRoot.AddComponent<RectTransform>();
            backdropRt.anchorMin = Vector2.zero;
            backdropRt.anchorMax = Vector2.one;
            backdropRt.offsetMin = Vector2.zero;
            backdropRt.offsetMax = Vector2.zero;
            Image backdrop = _modalRoot.AddComponent<Image>();
            backdrop.color = new Color(0.03f, 0.04f, 0.07f, 0.86f);

            GameObject window = new GameObject("Window");
            window.transform.SetParent(_modalRoot.transform, false);
            RectTransform winRt = window.AddComponent<RectTransform>();
            winRt.anchorMin = new Vector2(0.5f, 0.5f);
            winRt.anchorMax = new Vector2(0.5f, 0.5f);
            winRt.pivot = new Vector2(0.5f, 0.5f);
            winRt.sizeDelta = new Vector2(1120f, 700f);
            Image winBg = window.AddComponent<Image>();
            winBg.color = new Color(0.09f, 0.11f, 0.16f, 0.98f);

            // Title bar
            CreateText("Title", window.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(24f, -54f), new Vector2(-140f, -12f),
                "ONLINE MULTIPLAYER  (DIRECT IP & LAN DISCOVERY)", 28f, new Color(0.35f, 0.95f, 0.72f, 1f), TextAlignmentOptions.MidlineLeft, true);

            CreateButton("CloseModalBtn", window.transform, new Vector2(1f, 1f), new Vector2(-18f, -14f),
                new Vector2(110f, 40f), new Color(0.75f, 0.22f, 0.22f, 0.95f), "BACK", 18f, CloseModal);

            // Status strip at bottom
            _statusText = CreateText("StatusText", window.transform, new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(24f, 12f), new Vector2(-24f, 44f),
                "Local Play | Parsec remains available in the lobby screen.", 18f, new Color(0.92f, 0.94f, 0.98f, 0.92f), TextAlignmentOptions.MidlineLeft, false);

            // Browser Panel (Host + Server List + Direct IP)
            _browserPanel = new GameObject("BrowserPanel");
            _browserPanel.transform.SetParent(window.transform, false);
            RectTransform bpRt = _browserPanel.AddComponent<RectTransform>();
            bpRt.anchorMin = Vector2.zero;
            bpRt.anchorMax = Vector2.one;
            bpRt.offsetMin = new Vector2(24f, 56f);
            bpRt.offsetMax = new Vector2(-24f, -68f);

            BuildHostColumn(_browserPanel.transform);
            BuildServerBrowserColumn(_browserPanel.transform);

            // Connected Lobby Panel
            _lobbyPanel = new GameObject("LobbyPanel");
            _lobbyPanel.transform.SetParent(window.transform, false);
            RectTransform lpRt = _lobbyPanel.AddComponent<RectTransform>();
            lpRt.anchorMin = Vector2.zero;
            lpRt.anchorMax = Vector2.one;
            lpRt.offsetMin = new Vector2(24f, 56f);
            lpRt.offsetMax = new Vector2(-24f, -68f);

            BuildConnectedLobbyPanel(_lobbyPanel.transform);

            _modalRoot.SetActive(false);
        }

        private void BuildHostColumn(Transform parent)
        {
            GameObject col = new GameObject("HostAndDirectColumn");
            col.transform.SetParent(parent, false);
            RectTransform rt = col.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0.43f, 1f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = new Vector2(-12f, 0f);
            Image bg = col.AddComponent<Image>();
            bg.color = new Color(0.12f, 0.14f, 0.20f, 0.92f);

            // Host section
            CreateText("HostHeader", col.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(18f, -44f), new Vector2(-18f, -12f),
                "HOST A GAME", 22f, new Color(1f, 0.85f, 0.30f, 1f), TextAlignmentOptions.MidlineLeft, true);

            _hostIpHintText = CreateText("HostIpHint", col.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(18f, -72f), new Vector2(-18f, -44f),
                $"Your LAN IP: {LanDiscoveryService.GetLocalLanIPv4()}", 16f, new Color(0.76f, 0.84f, 0.92f, 1f), TextAlignmentOptions.MidlineLeft, false);

            _roomNameInput = CreateInputField("RoomNameInput", col.transform, new Vector2(18f, -124f), new Vector2(260f, 42f), "MotorBrawl Room", "Room Name");
            _hostPortInput = CreateInputField("HostPortInput", col.transform, new Vector2(290f, -124f), new Vector2(120f, 42f), "7777", "Port");

            Button modeBtn = CreateButton("HostModeBtn", col.transform, new Vector2(0f, 1f), new Vector2(18f, -178f),
                new Vector2(392f, 42f), new Color(0.22f, 0.32f, 0.52f, 0.95f), "Mode: DEATHMATCH", 18f, OnToggleOnlineMatchMode);
            _hostModeButtonText = modeBtn.GetComponentInChildren<TextMeshProUGUI>();

            CreateButton("HostStartBtn", col.transform, new Vector2(0f, 1f), new Vector2(18f, -234f),
                new Vector2(392f, 50f), new Color(0.16f, 0.62f, 0.38f, 0.98f), "HOST GAME", 21f, OnHostClicked);

            // Direct IP section
            CreateText("DirectHeader", col.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(18f, -342f), new Vector2(-18f, -308f),
                "DIRECT IP CONNECT", 22f, new Color(0.45f, 0.82f, 1f, 1f), TextAlignmentOptions.MidlineLeft, true);

            _directIpInput = CreateInputField("DirectIpInput", col.transform, new Vector2(18f, -396f), new Vector2(260f, 42f), "127.0.0.1", "Host IP");
            _directPortInput = CreateInputField("DirectPortInput", col.transform, new Vector2(290f, -396f), new Vector2(120f, 42f), "7777", "Port");

            CreateButton("DirectConnectBtn", col.transform, new Vector2(0f, 1f), new Vector2(18f, -452f),
                new Vector2(392f, 50f), new Color(0.18f, 0.48f, 0.86f, 0.98f), "CONNECT BY IP", 21f, OnDirectConnectClicked);
        }

        private void BuildServerBrowserColumn(Transform parent)
        {
            GameObject col = new GameObject("ServerListColumn");
            col.transform.SetParent(parent, false);
            RectTransform rt = col.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.44f, 0f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.offsetMin = new Vector2(12f, 0f);
            rt.offsetMax = Vector2.zero;
            Image bg = col.AddComponent<Image>();
            bg.color = new Color(0.12f, 0.14f, 0.20f, 0.92f);

            CreateText("ServerListHeader", col.transform, new Vector2(0f, 1f), new Vector2(0.75f, 1f),
                new Vector2(18f, -48f), new Vector2(0f, -10f),
                "LAN SERVER LIST (AUTO-DISCOVERY)", 22f, new Color(0.35f, 0.95f, 0.72f, 1f), TextAlignmentOptions.MidlineLeft, true);

            CreateButton("RefreshServersBtn", col.transform, new Vector2(1f, 1f), new Vector2(-16f, -12f),
                new Vector2(124f, 36f), new Color(0.26f, 0.34f, 0.46f, 0.95f), "REFRESH", 16f, OnRefreshServersClicked);

            GameObject listHost = new GameObject("ServerRows");
            listHost.transform.SetParent(col.transform, false);
            RectTransform lhRt = listHost.AddComponent<RectTransform>();
            lhRt.anchorMin = Vector2.zero;
            lhRt.anchorMax = Vector2.one;
            lhRt.offsetMin = new Vector2(16f, 16f);
            lhRt.offsetMax = new Vector2(-16f, -62f);

            VerticalLayoutGroup vlg = listHost.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 10f;
            vlg.childControlHeight = false;
            vlg.childControlWidth = true;
            vlg.childForceExpandHeight = false;
            vlg.childForceExpandWidth = true;
            _serverListContainer = listHost.transform;

            _emptyListLabel = CreateText("EmptyListLabel", col.transform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(20f, -40f), new Vector2(-20f, 40f),
                "Searching LAN for MotorBrawl hosts...\nClick HOST GAME or use Direct IP to connect.", 19f, new Color(0.70f, 0.75f, 0.84f, 0.9f), TextAlignmentOptions.Center, false);
        }

        private void BuildConnectedLobbyPanel(Transform parent)
        {
            Image bg = parent.gameObject.AddComponent<Image>();
            bg.color = new Color(0.11f, 0.14f, 0.20f, 0.95f);

            _lobbyTitleText = CreateText("LobbyTitle", parent, new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(24f, -54f), new Vector2(-24f, -14f),
                "ONLINE ROOM LOBBY", 26f, new Color(1f, 0.86f, 0.28f, 1f), TextAlignmentOptions.MidlineLeft, true);

            _lobbySlotsText = CreateText("LobbySlots", parent, new Vector2(0f, 0f), new Vector2(1f, 1f),
                new Vector2(28f, 160f), new Vector2(-28f, -74f),
                "", 22f, Color.white, TextAlignmentOptions.TopLeft, false);

            // Local Hat & Ready buttons
            CreateButton("LobbyPrevHatBtn", parent, new Vector2(0f, 0f), new Vector2(28f, 92f),
                new Vector2(56f, 44f), new Color(0.95f, 0.78f, 0.16f, 0.95f), "<", 22f,
                () => OnlineMultiplayerManager.EnsureInstance().CycleLocalHat(-1));
            CreateButton("LobbyNextHatBtn", parent, new Vector2(0f, 0f), new Vector2(320f, 92f),
                new Vector2(56f, 44f), new Color(0.95f, 0.78f, 0.16f, 0.95f), ">", 22f,
                () => OnlineMultiplayerManager.EnsureInstance().CycleLocalHat(1));

            _lobbyHatText = CreateText("LobbyHatLabel", parent, new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(92f, 92f), new Vector2(312f, 136f),
                "Hat: No Hat", 19f, new Color(1f, 0.92f, 0.45f, 1f), TextAlignmentOptions.Center, true);

            CreateButton("LobbyReadyBtn", parent, new Vector2(0f, 0f), new Vector2(400f, 92f),
                new Vector2(190f, 44f), new Color(0.20f, 0.52f, 0.84f, 0.95f), "TOGGLE READY", 18f,
                () => OnlineMultiplayerManager.EnsureInstance().ToggleLocalReady());

            // Host-only controls (Mode toggle + Start Match)
            _hostControlsGroup = new GameObject("HostControls");
            _hostControlsGroup.transform.SetParent(parent, false);
            RectTransform hcRt = _hostControlsGroup.AddComponent<RectTransform>();
            hcRt.anchorMin = Vector2.zero;
            hcRt.anchorMax = Vector2.one;
            hcRt.offsetMin = Vector2.zero;
            hcRt.offsetMax = Vector2.zero;

            Button lobbyModeBtn = CreateButton("LobbyModeBtn", _hostControlsGroup.transform, new Vector2(1f, 0f), new Vector2(-280f, 92f),
                new Vector2(240f, 44f), new Color(0.24f, 0.34f, 0.54f, 0.95f), "Mode: DEATHMATCH", 17f, OnToggleOnlineMatchMode);
            _lobbyModeButtonText = lobbyModeBtn.GetComponentInChildren<TextMeshProUGUI>();

            CreateButton("StartOnlineMatchBtn", _hostControlsGroup.transform, new Vector2(1f, 0f), new Vector2(-24f, 22f),
                new Vector2(260f, 54f), new Color(0.16f, 0.68f, 0.36f, 0.98f), "START MATCH", 22f, OnStartOnlineMatchClicked);

            CreateButton("DisconnectBtn", parent, new Vector2(0f, 0f), new Vector2(28f, 22f),
                new Vector2(220f, 50f), new Color(0.76f, 0.22f, 0.22f, 0.95f), "LEAVE ROOM", 19f, OnDisconnectClicked);
        }

        private void RebuildServerListRows()
        {
            if (_serverListContainer == null || OnlineMultiplayerManager.Instance == null) return;

            for (int i = _serverListContainer.childCount - 1; i >= 0; i--)
                Destroy(_serverListContainer.GetChild(i).gameObject);

            List<DiscoveredServerInfo> servers = OnlineMultiplayerManager.Instance.Discovery.GetDiscoveredServers();
            if (_emptyListLabel != null)
                _emptyListLabel.gameObject.SetActive(servers.Count == 0);

            foreach (DiscoveredServerInfo srv in servers)
            {
                DiscoveredServerInfo captured = srv;
                GameObject row = new GameObject($"ServerRow_{srv.ServerId}");
                row.transform.SetParent(_serverListContainer, false);
                RectTransform rRt = row.AddComponent<RectTransform>();
                rRt.sizeDelta = new Vector2(0f, 64f);
                Image rBg = row.AddComponent<Image>();
                rBg.color = new Color(0.16f, 0.20f, 0.28f, 0.95f);

                string modeLabel = srv.Mode == MatchMode.HotPotato ? "Hot Potato" : "Deathmatch";
                string statusLabel = srv.InProgress ? "In Match" : "Open";
                CreateText("Info", row.transform, new Vector2(0f, 0f), new Vector2(0.76f, 1f),
                    new Vector2(14f, 4f), new Vector2(-8f, -4f),
                    $"<b>{srv.RoomName}</b>   ({srv.CurrentPlayers}/{srv.MaxPlayers})\n<size=15>{srv.HostAddress}:{srv.GamePort}  |  {modeLabel}  |  {statusLabel}</size>",
                    18f, Color.white, TextAlignmentOptions.MidlineLeft, false);

                CreateButton("JoinBtn", row.transform, new Vector2(1f, 0.5f), new Vector2(-12f, 0f),
                    new Vector2(110f, 42f), new Color(0.18f, 0.58f, 0.36f, 0.98f), "JOIN", 18f,
                    () => OnJoinDiscoveredServer(captured));
            }
        }

        private void RefreshView()
        {
            var net = OnlineMultiplayerManager.Instance;
            bool connected = net != null && net.IsOnlineSessionActive;

            if (_browserPanel != null) _browserPanel.SetActive(!connected);
            if (_lobbyPanel != null) _lobbyPanel.SetActive(connected);

            string modeStr = GameModeConfig.IsHotPotato ? "Mode: HOT POTATO" : "Mode: DEATHMATCH";
            if (_hostModeButtonText != null) _hostModeButtonText.text = modeStr;
            if (_lobbyModeButtonText != null) _lobbyModeButtonText.text = modeStr;

            if (net != null)
                UpdateStatusText(net.StatusMessage);

            if (connected && net != null)
            {
                if (_lobbyTitleText != null)
                    _lobbyTitleText.text = $"ROOM: {net.LobbyState.RoomName}   ({net.LobbyState.OccupiedCount}/4)   |   {(net.LobbyState.Mode == MatchMode.HotPotato ? "HOT POTATO" : "DEATHMATCH")}";

                if (_hostControlsGroup != null)
                    _hostControlsGroup.SetActive(net.IsHost);

                var lines = new List<string>();
                for (int i = 0; i < OnlineLobbyState.MaxSlots; i++)
                {
                    var s = net.LobbyState.Slots[i];
                    if (s.Occupied)
                    {
                        string hatName = CosmeticProgressStore.GetDefinition(s.Hat).DisplayName;
                        string readyTag = s.Ready ? "<color=#55FF88>[READY]</color>" : "<color=#FFCC55>[WAITING]</color>";
                        string youTag = i == net.LocalSlotIndex ? " <b>(YOU)</b>" : "";
                        lines.Add($"Slot P{i + 1}: <b>{s.PlayerName}</b>{youTag}  —  Hat: {hatName}  {readyTag}");
                    }
                    else
                    {
                        lines.Add($"<color=#8894AA>Slot P{i + 1}: Open (CPU bot if unfilled)</color>");
                    }
                }
                if (_lobbySlotsText != null)
                    _lobbySlotsText.text = string.Join("\n\n", lines);

                if (_lobbyHatText != null && net.LocalSlotIndex >= 0 && net.LocalSlotIndex < OnlineLobbyState.MaxSlots)
                {
                    HatId myHat = net.LobbyState.Slots[net.LocalSlotIndex].Hat;
                    _lobbyHatText.text = "Hat: " + CosmeticProgressStore.GetDefinition(myHat).DisplayName;
                }
            }
        }

        private void UpdateStatusText(string msg)
        {
            if (_statusText != null)
                _statusText.text = msg;
        }

        private static ushort ParsePort(string text)
        {
            if (ushort.TryParse(text, out ushort p) && p >= 1024)
                return p;
            return LanDiscoveryProtocol.DefaultGamePort;
        }

        private static TextMeshProUGUI CreateText(
            string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 offsetMin, Vector2 offsetMax, string content, float fontSize,
            Color color, TextAlignmentOptions align, bool bold)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = content;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = align;
            if (bold) tmp.fontStyle = FontStyles.Bold;
            return tmp;
        }

        private static Button CreateButton(
            string name, Transform parent, Vector2 anchorPivot, Vector2 pos,
            Vector2 size, Color bgColor, string label, float fontSize, UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorPivot;
            rt.anchorMax = anchorPivot;
            rt.pivot = anchorPivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            Image bg = go.AddComponent<Image>();
            bg.color = bgColor;
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(onClick);

            CreateText("Label", go.transform, Vector2.zero, Vector2.one, new Vector2(6f, 2f), new Vector2(-6f, -2f),
                label, fontSize, Color.white, TextAlignmentOptions.Center, true);
            return btn;
        }

        private static TMP_InputField CreateInputField(string name, Transform parent, Vector2 pos, Vector2 size, string defaultValue, string placeholder)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            Image bg = go.AddComponent<Image>();
            bg.color = new Color(0.06f, 0.08f, 0.12f, 0.96f);

            GameObject textArea = new GameObject("TextArea");
            textArea.transform.SetParent(go.transform, false);
            RectTransform taRt = textArea.AddComponent<RectTransform>();
            taRt.anchorMin = Vector2.zero;
            taRt.anchorMax = Vector2.one;
            taRt.offsetMin = new Vector2(10f, 4f);
            taRt.offsetMax = new Vector2(-10f, -4f);

            TextMeshProUGUI phTxt = CreateText("Placeholder", textArea.transform, Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero, placeholder, 18f, new Color(0.55f, 0.6f, 0.7f, 0.7f), TextAlignmentOptions.MidlineLeft, false);
            TextMeshProUGUI txt = CreateText("Text", textArea.transform, Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero, defaultValue, 18f, Color.white, TextAlignmentOptions.MidlineLeft, false);

            TMP_InputField input = go.AddComponent<TMP_InputField>();
            input.textViewport = taRt;
            input.textComponent = txt;
            input.placeholder = phTxt;
            input.text = defaultValue;
            return input;
        }

        private static void PlayClickSfx()
        {
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Click_SFX");
        }
    }
}
