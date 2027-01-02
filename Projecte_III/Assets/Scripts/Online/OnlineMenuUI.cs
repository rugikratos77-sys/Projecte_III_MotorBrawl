using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MotorBrawl.Online
{
    /// <summary>
    /// Steam-storefront stylized Cartoon Arcade Online Multiplayer UI:
    /// - Main Menu glossy Emerald "ONLINE MULTIPLAYER" pill button (bottom-left)
    /// - Lobby compact "ONLINE (LAN / IP)" pill cleanly docked to the left of the Parsec button (zero overlap!)
    /// - Styled Cartoon Comic Server Browser & Connected Room Lobby modal
    /// </summary>
    public class OnlineMenuUI : MonoBehaviour
    {
        private GameObject _canvasObj;
        private GameObject _entryButtonObj;
        private Image _entryButtonBg;
        private TextMeshProUGUI _entryButtonText;
        private GameObject _modalRoot;
        private CanvasGroup _modalCg;
        private RectTransform _modalWindowRt;
        private float _modalAnimTimer;
        private bool _modalFadingOut;
        private GameObject _browserPanel;
        private GameObject _lobbyPanel;

        private TMP_InputField _roomNameInput;
        private TMP_InputField _hostPortInput;
        private TMP_InputField _directIpInput;
        private TMP_InputField _directPortInput;

        private TextMeshProUGUI _statusText;
        private TextMeshProUGUI _hostIpHintText;
        private TextMeshProUGUI _hostModeButtonText;
        private Image _hostModeButtonBg;
        private TextMeshProUGUI _hostAiButtonText;
        private Image _hostAiButtonBg;
        private TextMeshProUGUI _hostTtsButtonText;
        private Image _hostTtsButtonBg;
        private Image _directConnectBtnBg;
        private TextMeshProUGUI _directConnectBtnText;
        private Transform _serverListContainer;
        private TextMeshProUGUI _emptyListLabel;

        // Connected lobby widgets
        private TextMeshProUGUI _lobbyTitleText;
        private Transform _lobbySlotsContainer;
        private Image _lobbyColorPillBg;
        private TextMeshProUGUI _lobbyColorText;
        private TextMeshProUGUI _lobbyHatText;
        private GameObject _hostControlsGroup;
        private TextMeshProUGUI _lobbyModeButtonText;
        private Image _lobbyModeButtonBg;
        private TextMeshProUGUI _lobbyMapButtonText;
        private Image _lobbyMapButtonBg;
        private TextMeshProUGUI _lobbyAiButtonText;
        private Image _lobbyAiButtonBg;
        private TextMeshProUGUI _lobbyTtsButtonText;
        private Image _lobbyTtsButtonBg;

        // F-269 (#6): Gamepad navigable button cursor across Browser & Connected Lobby panels
        private Button _closeModalBtn;
        private Button _hostModeBtn;
        private Button _hostAiBtn;
        private Button _hostTtsBtn;
        private Button _hostStartBtn;
        private Button _directConnectBtn;
        private Button _refreshServersBtn;
        private readonly List<Button> _serverJoinButtons = new List<Button>(8);
        private Button _lobbyPrevColorBtn;
        private Button _lobbyNextColorBtn;
        private Button _lobbyPrevHatBtn;
        private Button _lobbyNextHatBtn;
        private Button _lobbyReadyBtn;
        private Button _lobbyModeBtn;
        private Button _lobbyTtsBtn;
        private Button _lobbyAiBtn;
        private Button _lobbyMapBtn;
        private Button _startOnlineMatchBtn;
        private Button _disconnectBtn;
        private readonly List<Button> _navButtons = new List<Button>(24);
        private int _navFocusIndex = -1;
        private bool _navPanelWasConnected;
        private bool _navStickHeld;
        private float _navRepeatTimer;
        private int _modalOpenedFrame = -1;

        private MainMenuManageInputs _mainMenuInputs;
        private bool _isMainMenu;

        public static OnlineMenuUI Instance { get; private set; }
        public static bool IsAnyModalOpen => Instance != null && Instance.IsModalOpen;
        public static int LastModalClosedFrame { get; private set; } = -1;
        public int NavFocusIndex => _navFocusIndex;
        public int NavButtonCount => _navButtons.Count;

        public bool IsModalOpen => _modalRoot != null && _modalRoot.activeSelf && !_modalFadingOut;

        private void Awake()
        {
            Instance = this;
        }

        private void Start()
        {
            CartoonUITheme.RefreshFontCache();
            _isMainMenu = SceneManager.GetActiveScene().name == "Menu";
            if (_isMainMenu)
                _mainMenuInputs = FindObjectOfType<MainMenuManageInputs>();

            OnlineMultiplayerManager net = OnlineMultiplayerManager.EnsureInstance();
            net.OnLobbyStateChanged += RefreshView;
            net.OnStatusChanged += UpdateStatusText;
            net.Discovery.OnServerListUpdated += RebuildServerListRows;
            GameModeConfig.OnConfigChanged += HandleGameModeChanged;

            BuildUI();
            RefreshView();

            // F-041: After returning from an online match, re-open the connected Online Room modal automatically
            // so Host & Clients immediately see everyone still connected and ready for the next match!
            if (net.IsOnlineSessionActive && net.ConsumeAutoOpenRoomOnLobbyLoad())
            {
                OpenModal();
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            GameModeConfig.OnConfigChanged -= HandleGameModeChanged;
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

        private void HandleGameModeChanged()
        {
            if (OnlineMultiplayerManager.Instance != null && OnlineMultiplayerManager.Instance.IsHost)
            {
                // UpdateHostMatchSettings invokes OnLobbyStateChanged -> RefreshView(), avoiding redundant rebuilds
                OnlineMultiplayerManager.Instance.UpdateHostMatchSettings();
                return;
            }
            RefreshView();
        }

        private void Update()
        {
            if (_modalRoot != null && _modalRoot.activeSelf)
            {
                if (_modalFadingOut)
                {
                    _modalAnimTimer += Time.unscaledDeltaTime;
                    float ft = Mathf.Clamp01(_modalAnimTimer / 0.16f);
                    float ease = ft * ft;
                    if (_modalCg != null) _modalCg.alpha = 1f - ease;
                    if (_modalWindowRt != null) _modalWindowRt.localScale = Vector3.one * Mathf.Lerp(1f, 0.92f, ease);
                    if (ft >= 1f)
                    {
                        _modalFadingOut = false;
                        _modalRoot.SetActive(false);
                    }
                }
                else if (_modalAnimTimer < 0.22f)
                {
                    _modalAnimTimer += Time.unscaledDeltaTime;
                    float t = Mathf.Clamp01(_modalAnimTimer / 0.22f);
                    float ease = 1f - Mathf.Pow(1f - t, 3f);
                    float overshoot = 1f + Mathf.Sin(t * Mathf.PI) * 0.035f * (1f - t * 0.4f);
                    if (_modalCg != null) _modalCg.alpha = ease;
                    if (_modalWindowRt != null) _modalWindowRt.localScale = Vector3.one * (Mathf.Lerp(0.90f, 1f, ease) * overshoot);
                }
                else
                {
                    if (_modalCg != null && _modalCg.alpha < 1f) _modalCg.alpha = 1f;
                    if (_modalWindowRt != null && _modalWindowRt.localScale != Vector3.one) _modalWindowRt.localScale = Vector3.one;
                }
            }

            if (_isMainMenu && _entryButtonObj != null && !IsModalOpen)
            {
                bool show = (_mainMenuInputs == null || _mainMenuInputs.menuState == MainMenuManageInputs.MenuState.MAIN)
                    && !MotorBrawl.Campaign.CampaignMenuUI.IsAnyModalOpen
                    && !MotorBrawl.Engagement.ProgressionHubUI.IsAnyModalOpen;
                if (_entryButtonObj.activeSelf != show)
                    _entryButtonObj.SetActive(show);
            }

            // F-269 (#6): Lobby gamepad X / Square opens Online Play directly (mirrors Y for Garage Hub)
            // whenever no modal/Mode Bar is open, no match is launching, and no player is Ready!
            if (!_isMainMenu && !IsModalOpen && !OnlineChatUI.IsTypingChat && !OnlineChatUI.WasClosedThisFrame
                && !MotorBrawl.HotPotato.MainMenuModeSelectorUI.IsLobbyModePanelFocused
                && !MotorBrawl.Engagement.ProgressionHubUI.IsAnyModalOpen
                && !DoneButtonManager.IsLaunchingMatchStatic
                && !DoneButtonManager.IsAnySlotReady()
                && LastModalClosedFrame < Time.frameCount - 1
                && MotorBrawl.Engagement.ProgressionHubUI.LastModalClosedFrame < Time.frameCount - 1
                && MotorBrawl.HotPotato.MainMenuModeSelectorUI.LastLobbyModeClosedFrame < Time.frameCount - 1)
            {
                var openPads = UnityEngine.InputSystem.Gamepad.all;
                for (int i = 0; i < openPads.Count; i++)
                {
                    var g = openPads[i];
                    if (g != null && g.buttonWest.wasPressedThisFrame)
                    {
                        OpenModal();
                        return;
                    }
                }
            }

            if (IsModalOpen && !OnlineChatUI.IsTypingChat && !OnlineChatUI.WasClosedThisFrame)
            {
                bool typingInField = EventSystem.current != null
                    && EventSystem.current.currentSelectedGameObject != null
                    && EventSystem.current.currentSelectedGameObject.GetComponent<TMP_InputField>() != null;

                bool close = Input.GetKeyDown(KeyCode.Escape);
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb != null && kb.escapeKey.wasPressedThisFrame) close = true;
                bool startMatch = false;
                bool cycleColor = false;
                bool cycleHat = false;
                bool navPrev = false;
                bool navNext = false;
                bool navSubmit = false;
                bool stickNow = false;
                int stickDir = 0;

                var pads = UnityEngine.InputSystem.Gamepad.all;
                for (int i = 0; i < pads.Count; i++)
                {
                    var g = pads[i];
                    if (g == null) continue;
                    if (g.buttonEast.wasPressedThisFrame) close = true;
                    if (g.startButton.wasPressedThisFrame) startMatch = true;
                    if (g.leftShoulder.wasPressedThisFrame) cycleColor = true;
                    if (g.rightShoulder.wasPressedThisFrame) cycleHat = true;
                    if (g.dpad.up.wasPressedThisFrame || g.dpad.left.wasPressedThisFrame) navPrev = true;
                    if (g.dpad.down.wasPressedThisFrame || g.dpad.right.wasPressedThisFrame) navNext = true;
                    if (g.buttonSouth.wasPressedThisFrame) navSubmit = true;

                    Vector2 stick = g.leftStick.ReadValue();
                    if (stick.y > 0.55f || stick.x < -0.55f) { stickNow = true; stickDir = -1; }
                    else if (stick.y < -0.55f || stick.x > 0.55f) { stickNow = true; stickDir = 1; }
                }

                if (stickNow)
                {
                    if (!_navStickHeld)
                    {
                        if (stickDir < 0) navPrev = true; else navNext = true;
                        _navRepeatTimer = 0.28f;
                    }
                    else
                    {
                        _navRepeatTimer -= Time.unscaledDeltaTime;
                        if (_navRepeatTimer <= 0f)
                        {
                            if (stickDir < 0) navPrev = true; else navNext = true;
                            _navRepeatTimer = 0.16f;
                        }
                    }
                }
                _navStickHeld = stickNow;

                if (close)
                {
                    if (typingInField && EventSystem.current != null)
                        EventSystem.current.SetSelectedGameObject(null);
                    else
                        CloseModal();
                    return;
                }

                var net = OnlineMultiplayerManager.Instance;
                if (_lobbyPanel != null && _lobbyPanel.activeSelf && net != null && net.IsOnlineSessionActive)
                {
                    if (startMatch)
                    {
                        if (net.IsHost) OnStartOnlineMatchClicked();
                        else { net.ToggleLocalReady(); PlayClickSfx(); }
                        return;
                    }
                    if (cycleColor)
                    {
                        net.CycleLocalColor(1);
                        PlayClickSfx();
                        return;
                    }
                    if (cycleHat)
                    {
                        net.CycleLocalHat(1);
                        PlayClickSfx();
                        return;
                    }
                }

                if (navPrev != navNext)
                {
                    if (typingInField && EventSystem.current != null)
                        EventSystem.current.SetSelectedGameObject(null);
                    StepNavFocus(navNext ? 1 : -1);
                }

                if (navSubmit && Time.frameCount > _modalOpenedFrame)
                {
                    if (typingInField && EventSystem.current != null)
                        EventSystem.current.SetSelectedGameObject(null);
                    InvokeFocusedNavButton();
                }
            }
        }

        public void OpenModal()
        {
            if (_modalRoot == null) return;
            _modalFadingOut = false;
            _modalAnimTimer = 0f;
            _modalOpenedFrame = Time.frameCount;
            _navStickHeld = false;
            _navFocusIndex = 0;
            if (_modalCg != null) _modalCg.alpha = 0f;
            if (_modalWindowRt != null) _modalWindowRt.localScale = Vector3.one * 0.90f;
            _modalRoot.SetActive(true);
            OnlineMultiplayerManager.EnsureInstance().Discovery.StartListening();
            RebuildServerListRows();
            RefreshView();
            RebuildNavigableButtons(resetFocus: true);
            PlayClickSfx();
        }

        public void CloseModal()
        {
            if (_modalRoot == null) return;
            LastModalClosedFrame = Time.frameCount;
            _modalFadingOut = true;
            _modalAnimTimer = 0f;
            if (OnlineMultiplayerManager.Instance != null && OnlineMultiplayerManager.Instance.Discovery != null)
                OnlineMultiplayerManager.Instance.Discovery.StopListening();
            if (_isMainMenu && _mainMenuInputs != null)
            {
                GlobalMenuInputs gmi = _mainMenuInputs.GetComponent<GlobalMenuInputs>();
                if (gmi != null) gmi.ConsumePressedEdges(1);
                _mainMenuInputs.SelectCurrentMainButton();
            }
            PlayClickSfx();
        }

        public void OnHostClicked()
        {
            CampaignSession.ExitCampaign(openCampaignModalNext: false);
            string roomName = _roomNameInput != null ? _roomNameInput.text : "MotorBrawl Room";
            ushort port = ParsePort(_hostPortInput != null ? _hostPortInput.text : "7777");
            OnlineMultiplayerManager.EnsureInstance().StartHost(roomName, port);
            PlayClickSfx();
            RefreshView();
        }

        public void OnDirectConnectClicked()
        {
            var net = OnlineMultiplayerManager.EnsureInstance();
            if (net.IsConnecting)
            {
                net.Disconnect();
                PlayClickSfx();
                RefreshView();
                return;
            }
            CampaignSession.ExitCampaign(openCampaignModalNext: false);
            string ip = _directIpInput != null ? _directIpInput.text : "127.0.0.1";
            ushort port = ParsePort(_directPortInput != null ? _directPortInput.text : "7777");
            net.StartClient(ip, port);
            PlayClickSfx();
            RefreshView();
        }

        public void OnJoinDiscoveredServer(DiscoveredServerInfo server)
        {
            if (server == null) return;
            CampaignSession.ExitCampaign(openCampaignModalNext: false);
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
            GameModeConfig.CycleMultiplayerModeSelection(1, includeScrap: GameModeConfig.ScrapOnlineEnabled);
            PlayClickSfx();
        }

        public void OnToggleOnlineMapType()
        {
            if (GameModeConfig.IsTournamentModeEnabled)
            {
                GameModeConfig.CycleTournamentCupPreset(1);
                PlayClickSfx();
                return;
            }
            if (GameModeConfig.IsRandomMatchEnabled)
            {
                PlayClickSfx();
                return;
            }
            if (GameModeConfig.IsScrapMode)
            {
                GameModeConfig.CycleScrapDifficulty(1);
                PlayClickSfx();
                return;
            }
            GameModeConfig.CycleMapOrRandom();
            PlayClickSfx();
        }

        public void OnCycleOnlineAiCount()
        {
            GameModeConfig.CycleEffectiveAiPlayerCount(1);
            PlayClickSfx();
        }

        public void OnToggleOnlineChatTts()
        {
            bool next = !GameModeConfig.OnlineChatTtsEnabled;
            if (OnlineMultiplayerManager.Instance != null && OnlineMultiplayerManager.Instance.IsHost)
                OnlineMultiplayerManager.Instance.SetHostChatTtsEnabled(next);
            else
                GameModeConfig.OnlineChatTtsEnabled = next;
            PlayClickSfx();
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
            // F-127: Render cleanly ABOVE HatPickerLobbyCanvas (26) and GameModeSelectorCanvas (22)
            // so the Online Multiplayer modal & dark backdrop are never overlapped by Lobby Hat bars!
            canvas.sortingOrder = 32;

            CanvasScaler scaler = _canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _canvasObj.AddComponent<GraphicRaycaster>();

            // F-210: Legacy Parsec button ("Online Button") is hidden on all platforms; dock Online entry flush at top-right!
            GameObject legacyOnlineBtn = GameObject.Find("Online Button");
            if (legacyOnlineBtn != null) legacyOnlineBtn.SetActive(false);

            Vector2 entryAnchor = new Vector2(1f, 1f);
            Vector2 entryPos = new Vector2(-20f, -14f);
            Vector2 entrySize = new Vector2(264f, 58f);

            Button entryBtn = CartoonUITheme.CreateComicButton(
                "OnlineMultiplayerEntryBtn", _canvasObj.transform,
                entryAnchor, entryAnchor, entryAnchor, entryPos, entrySize,
                CartoonUITheme.Emerald, "ONLINE PLAY  (LAN / IP)", 17.5f, Color.white,
                OpenModal, out _entryButtonBg, out _entryButtonText, pill: true, shadowY: -6f);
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
            _modalCg = _modalRoot.AddComponent<CanvasGroup>();
            Image backdrop = _modalRoot.AddComponent<Image>();
            backdrop.color = new Color(0.04f, 0.05f, 0.11f, 0.84f);

            GameObject window = new GameObject("Window");
            window.transform.SetParent(_modalRoot.transform, false);
            RectTransform winRt = window.AddComponent<RectTransform>();
            _modalWindowRt = winRt;
            winRt.anchorMin = new Vector2(0.5f, 0.5f);
            winRt.anchorMax = new Vector2(0.5f, 0.5f);
            winRt.pivot = new Vector2(0.5f, 0.5f);
            winRt.sizeDelta = new Vector2(1180f, 728f);
            Image winBg = window.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(winBg, CartoonUITheme.NavyPanel, pill: false, shadowOffsetY: -12f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);

            // Top golden-emerald comic title ribbon perched across top edge
            GameObject ribbon = new GameObject("HeaderRibbon");
            ribbon.transform.SetParent(window.transform, false);
            RectTransform ribRt = ribbon.AddComponent<RectTransform>();
            ribRt.anchorMin = new Vector2(0.5f, 1f);
            ribRt.anchorMax = new Vector2(0.5f, 1f);
            ribRt.pivot = new Vector2(0.5f, 0.5f);
            ribRt.anchoredPosition = new Vector2(0f, 2f);
            ribRt.sizeDelta = new Vector2(540f, 56f);
            Image ribBg = ribbon.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(ribBg, CartoonUITheme.Emerald, pill: true, shadowOffsetY: -5f, addInkBorder: true);

            CartoonUITheme.CreateComicText("Title", ribbon.transform,
                Vector2.zero, Vector2.one, new Vector2(16f, 0f), new Vector2(-16f, 0f),
                "ONLINE MULTIPLAYER", 27f, Color.white, TextAlignmentOptions.Center, bold: true, addShadow: true);

            // Dedicated top-right BACK pill safely above content panels (zero overlap with ServerListColumn!)
            _closeModalBtn = CartoonUITheme.CreateComicButton(
                "CloseModalBtn", window.transform,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-24f, -18f), new Vector2(126f, 40f),
                CartoonUITheme.CoralRed, "BACK", 18.5f, Color.white,
                CloseModal, out _, out _, pill: true, shadowY: -4f);

            // Status strip pill at bottom
            GameObject statusBar = new GameObject("StatusStrip");
            statusBar.transform.SetParent(window.transform, false);
            RectTransform stRt = statusBar.AddComponent<RectTransform>();
            stRt.anchorMin = new Vector2(0f, 0f);
            stRt.anchorMax = new Vector2(1f, 0f);
            stRt.pivot = new Vector2(0.5f, 0f);
            stRt.anchoredPosition = new Vector2(0f, 16f);
            stRt.sizeDelta = new Vector2(-52f, 40f);
            Image stBg = statusBar.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(stBg, CartoonUITheme.NavyDeep, pill: true, shadowOffsetY: 0f, addInkBorder: true);

            _statusText = CartoonUITheme.CreateComicText("StatusText", statusBar.transform,
                Vector2.zero, Vector2.one, new Vector2(20f, 0f), new Vector2(-20f, 0f),
                "Local Play & Parsec remain available in the Lobby.", 16f,
                CartoonUITheme.SoftSlate, TextAlignmentOptions.MidlineLeft, bold: true, addShadow: false);

            // Browser Panel (Host + Direct IP + LAN Server List) — starts cleanly at -74px below BACK button!
            _browserPanel = new GameObject("BrowserPanel");
            _browserPanel.transform.SetParent(window.transform, false);
            RectTransform bpRt = _browserPanel.AddComponent<RectTransform>();
            bpRt.anchorMin = Vector2.zero;
            bpRt.anchorMax = Vector2.one;
            bpRt.offsetMin = new Vector2(26f, 68f);
            bpRt.offsetMax = new Vector2(-26f, -74f);

            BuildHostColumn(_browserPanel.transform);
            BuildServerBrowserColumn(_browserPanel.transform);

            // Connected Lobby Panel — starts cleanly at -74px below BACK button!
            _lobbyPanel = new GameObject("LobbyPanel");
            _lobbyPanel.transform.SetParent(window.transform, false);
            RectTransform lpRt = _lobbyPanel.AddComponent<RectTransform>();
            lpRt.anchorMin = Vector2.zero;
            lpRt.anchorMax = Vector2.one;
            lpRt.offsetMin = new Vector2(26f, 68f);
            lpRt.offsetMax = new Vector2(-26f, -74f);

            BuildConnectedLobbyPanel(_lobbyPanel.transform);

            Transform wBorder = window.transform.Find("MB_ComicBorder");
            if (wBorder != null) wBorder.SetAsLastSibling();
            ribbon.transform.SetAsLastSibling();

            _modalRoot.SetActive(false);
        }

        private void BuildHostColumn(Transform parent)
        {
            GameObject col = new GameObject("HostAndDirectColumn");
            col.transform.SetParent(parent, false);
            RectTransform rt = col.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0.44f, 1f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = new Vector2(-12f, 0f);
            Image bg = col.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(bg, CartoonUITheme.CreamCard, pill: false, shadowOffsetY: -6f, addInkBorder: true);

            // Host section
            CartoonUITheme.CreateComicText("HostHeader", col.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(22f, -52f), new Vector2(-22f, -14f),
                "HOST A ROOM", 23f, CartoonUITheme.InkNavy, TextAlignmentOptions.MidlineLeft, true, false);

            _hostIpHintText = CartoonUITheme.CreateComicText("HostIpHint", col.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(22f, -80f), new Vector2(-22f, -50f),
                $"LAN IP: {LanDiscoveryService.GetLocalLanIPv4()}", 16f, CartoonUITheme.ArcadeBlueDark, TextAlignmentOptions.MidlineLeft, true, false);

            _roomNameInput = CreateComicInputField("RoomNameInput", col.transform, new Vector2(22f, -92f), new Vector2(292f, 46f), "MotorBrawl Room", "Room Name");
            _hostPortInput = CreateComicInputField("HostPortInput", col.transform, new Vector2(326f, -92f), new Vector2(126f, 46f), "7777", "Port");

            _hostModeBtn = CartoonUITheme.CreateComicButton(
                "HostModeBtn", col.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(22f, -152f), new Vector2(198f, 46f),
                CartoonUITheme.ArcadeBlue, "MODE: DEATHMATCH", 14.5f, Color.white,
                OnToggleOnlineMatchMode, out _hostModeButtonBg, out _hostModeButtonText, pill: true, shadowY: -4f);

            _hostAiBtn = CartoonUITheme.CreateComicButton(
                "HostAiBtn", col.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(228f, -152f), new Vector2(110f, 46f),
                CartoonUITheme.SunGold, "AI BOTS: 3", 14.5f, CartoonUITheme.InkNavy,
                OnCycleOnlineAiCount, out _hostAiButtonBg, out _hostAiButtonText, pill: true, shadowY: -4f);

            _hostTtsBtn = CartoonUITheme.CreateComicButton(
                "HostTtsBtn", col.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(346f, -152f), new Vector2(106f, 46f),
                CartoonUITheme.Emerald, "TTS: ON", 14.5f, Color.white,
                OnToggleOnlineChatTts, out _hostTtsButtonBg, out _hostTtsButtonText, pill: true, shadowY: -4f);

            _hostStartBtn = CartoonUITheme.CreateComicButton(
                "HostStartBtn", col.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(22f, -210f), new Vector2(430f, 54f),
                CartoonUITheme.Emerald, "HOST GAME", 22f, Color.white,
                OnHostClicked, out _, out _, pill: true, shadowY: -5f);

            // Subtle divider line
            GameObject div = new GameObject("Divider");
            div.transform.SetParent(col.transform, false);
            RectTransform dRt = div.AddComponent<RectTransform>();
            dRt.anchorMin = new Vector2(0f, 1f);
            dRt.anchorMax = new Vector2(1f, 1f);
            dRt.offsetMin = new Vector2(22f, -288f);
            dRt.offsetMax = new Vector2(-22f, -284f);
            Image dImg = div.AddComponent<Image>();
            dImg.color = new Color(0.07f, 0.08f, 0.15f, 0.22f);

            // Direct IP section
            CartoonUITheme.CreateComicText("DirectHeader", col.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(22f, -340f), new Vector2(-22f, -300f),
                "DIRECT IP CONNECT", 23f, CartoonUITheme.InkNavy, TextAlignmentOptions.MidlineLeft, true, false);

            _directIpInput = CreateComicInputField("DirectIpInput", col.transform, new Vector2(22f, -352f), new Vector2(292f, 46f), "127.0.0.1", "Host IP");
            _directPortInput = CreateComicInputField("DirectPortInput", col.transform, new Vector2(326f, -352f), new Vector2(126f, 46f), "7777", "Port");

            _directConnectBtn = CartoonUITheme.CreateComicButton(
                "DirectConnectBtn", col.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(22f, -412f), new Vector2(430f, 54f),
                CartoonUITheme.ArcadeBlue, "CONNECT BY IP", 22f, Color.white,
                OnDirectConnectClicked, out _directConnectBtnBg, out _directConnectBtnText, pill: true, shadowY: -5f);

            Transform border = col.transform.Find("MB_ComicBorder");
            if (border != null) border.SetAsLastSibling();
        }

        private void BuildServerBrowserColumn(Transform parent)
        {
            GameObject col = new GameObject("ServerListColumn");
            col.transform.SetParent(parent, false);
            RectTransform rt = col.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.45f, 0f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.offsetMin = new Vector2(12f, 0f);
            rt.offsetMax = Vector2.zero;
            Image bg = col.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(bg, CartoonUITheme.NavyPanelMid, pill: false, shadowOffsetY: -6f, addInkBorder: true);

            CartoonUITheme.CreateComicText("ServerListHeader", col.transform,
                new Vector2(0f, 1f), new Vector2(0.74f, 1f), new Vector2(22f, -56f), new Vector2(0f, -14f),
                "LAN SERVER BROWSER", 23f, CartoonUITheme.SunGold, TextAlignmentOptions.MidlineLeft, true, true);

            _refreshServersBtn = CartoonUITheme.CreateComicButton(
                "RefreshServersBtn", col.transform,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-18f, -14f), new Vector2(138f, 40f),
                CartoonUITheme.SunGold, "REFRESH", 16f, CartoonUITheme.InkNavy,
                OnRefreshServersClicked, out _, out _, pill: true, shadowY: -3f);

            GameObject listHost = new GameObject("ServerRows");
            listHost.transform.SetParent(col.transform, false);
            RectTransform lhRt = listHost.AddComponent<RectTransform>();
            lhRt.anchorMin = Vector2.zero;
            lhRt.anchorMax = Vector2.one;
            lhRt.offsetMin = new Vector2(18f, 18f);
            lhRt.offsetMax = new Vector2(-18f, -68f);

            VerticalLayoutGroup vlg = listHost.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 12f;
            vlg.childControlHeight = false;
            vlg.childControlWidth = true;
            vlg.childForceExpandHeight = false;
            vlg.childForceExpandWidth = true;
            _serverListContainer = listHost.transform;

            _emptyListLabel = CartoonUITheme.CreateComicText("EmptyListLabel", col.transform,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(28f, -50f), new Vector2(-28f, 50f),
                "Scanning local network for MotorBrawl rooms...\nHost a room on the left or connect by IP.", 19f,
                CartoonUITheme.SoftSlate, TextAlignmentOptions.Center, true, false);

            Transform border = col.transform.Find("MB_ComicBorder");
            if (border != null) border.SetAsLastSibling();
        }

        private void BuildConnectedLobbyPanel(Transform parent)
        {
            Image bg = parent.gameObject.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(bg, CartoonUITheme.NavyPanelMid, pill: false, shadowOffsetY: -6f, addInkBorder: true);

            _lobbyTitleText = CartoonUITheme.CreateComicText("LobbyTitle", parent,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(26f, -58f), new Vector2(-26f, -14f),
                "ONLINE ROOM LOBBY", 24f, CartoonUITheme.SunGold, TextAlignmentOptions.MidlineLeft, true, true);
            _lobbyTitleText.enableWordWrapping = false;
            _lobbyTitleText.enableAutoSizing = true;
            _lobbyTitleText.fontSizeMin = 13f;
            _lobbyTitleText.fontSizeMax = 24f;

            // 4 vertical player bay columns mirroring the Players Lobby layout (P1 | P2 | P3 | P4)
            GameObject slotsHost = new GameObject("LobbySlotCards");
            slotsHost.transform.SetParent(parent, false);
            RectTransform shRt = slotsHost.AddComponent<RectTransform>();
            shRt.anchorMin = Vector2.zero;
            shRt.anchorMax = Vector2.one;
            shRt.offsetMin = new Vector2(24f, 152f);
            shRt.offsetMax = new Vector2(-24f, -70f);
            HorizontalLayoutGroup hlg = slotsHost.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 14f;
            hlg.childControlHeight = true;
            hlg.childControlWidth = true;
            hlg.childForceExpandHeight = true;
            hlg.childForceExpandWidth = true;
            _lobbySlotsContainer = slotsHost.transform;

            // Local Color selector, Hat selector & Ready button (clean single row, zero overlap)
            _lobbyPrevColorBtn = CartoonUITheme.CreateComicButton("LobbyPrevColorBtn", parent,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(22f, 88f), new Vector2(44f, 46f), CartoonUITheme.SunGold, "<", 22f, CartoonUITheme.InkNavy,
                () => OnlineMultiplayerManager.EnsureInstance().CycleLocalColor(-1), out _, out _, pill: true, shadowY: -3f);

            GameObject colorPill = new GameObject("LobbyColorPill");
            colorPill.transform.SetParent(parent, false);
            RectTransform cpRt = colorPill.AddComponent<RectTransform>();
            cpRt.anchorMin = new Vector2(0f, 0f);
            cpRt.anchorMax = new Vector2(0f, 0f);
            cpRt.pivot = new Vector2(0f, 0f);
            cpRt.anchoredPosition = new Vector2(72f, 88f);
            cpRt.sizeDelta = new Vector2(186f, 46f);
            _lobbyColorPillBg = colorPill.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(_lobbyColorPillBg, CartoonUITheme.ArcadeBlue, pill: true, shadowOffsetY: -3f, addInkBorder: true);

            _lobbyColorText = CartoonUITheme.CreateComicText("LobbyColorLabel", colorPill.transform,
                Vector2.zero, Vector2.one, new Vector2(10f, 0f), new Vector2(-10f, 0f),
                "COLOR: BLUE", 16f, Color.white, TextAlignmentOptions.Center, true, true);
            _lobbyColorText.enableWordWrapping = false;
            _lobbyColorText.enableAutoSizing = true;
            _lobbyColorText.fontSizeMin = 11.5f;
            _lobbyColorText.fontSizeMax = 16f;

            _lobbyNextColorBtn = CartoonUITheme.CreateComicButton("LobbyNextColorBtn", parent,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(264f, 88f), new Vector2(44f, 46f), CartoonUITheme.SunGold, ">", 22f, CartoonUITheme.InkNavy,
                () => OnlineMultiplayerManager.EnsureInstance().CycleLocalColor(1), out _, out _, pill: true, shadowY: -3f);

            _lobbyPrevHatBtn = CartoonUITheme.CreateComicButton("LobbyPrevHatBtn", parent,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(324f, 88f), new Vector2(44f, 46f), CartoonUITheme.SunGold, "<", 22f, CartoonUITheme.InkNavy,
                () => OnlineMultiplayerManager.EnsureInstance().CycleLocalHat(-1), out _, out _, pill: true, shadowY: -3f);

            GameObject hatPill = new GameObject("LobbyHatPill");
            hatPill.transform.SetParent(parent, false);
            RectTransform hpRt = hatPill.AddComponent<RectTransform>();
            hpRt.anchorMin = new Vector2(0f, 0f);
            hpRt.anchorMax = new Vector2(0f, 0f);
            hpRt.pivot = new Vector2(0f, 0f);
            hpRt.anchoredPosition = new Vector2(374f, 88f);
            hpRt.sizeDelta = new Vector2(220f, 46f);
            Image hpImg = hatPill.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(hpImg, CartoonUITheme.CreamCard, pill: true, shadowOffsetY: -3f, addInkBorder: true);

            _lobbyHatText = CartoonUITheme.CreateComicText("LobbyHatLabel", hatPill.transform,
                Vector2.zero, Vector2.one, new Vector2(10f, 0f), new Vector2(-10f, 0f),
                "HAT: NO HAT", 16f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center, true, false);
            _lobbyHatText.enableWordWrapping = false;
            _lobbyHatText.enableAutoSizing = true;
            _lobbyHatText.fontSizeMin = 11f;
            _lobbyHatText.fontSizeMax = 16f;

            _lobbyNextHatBtn = CartoonUITheme.CreateComicButton("LobbyNextHatBtn", parent,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(600f, 88f), new Vector2(44f, 46f), CartoonUITheme.SunGold, ">", 22f, CartoonUITheme.InkNavy,
                () => OnlineMultiplayerManager.EnsureInstance().CycleLocalHat(1), out _, out _, pill: true, shadowY: -3f);

            _lobbyReadyBtn = CartoonUITheme.CreateComicButton("LobbyReadyBtn", parent,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(660f, 88f), new Vector2(176f, 46f), CartoonUITheme.ArcadeBlue, "TOGGLE READY", 16.5f, Color.white,
                () => OnlineMultiplayerManager.EnsureInstance().ToggleLocalReady(), out _, out _, pill: true, shadowY: -4f);

            // Host-only controls
            _hostControlsGroup = new GameObject("HostControls");
            _hostControlsGroup.transform.SetParent(parent, false);
            RectTransform hcRt = _hostControlsGroup.AddComponent<RectTransform>();
            hcRt.anchorMin = Vector2.zero;
            hcRt.anchorMax = Vector2.one;
            hcRt.offsetMin = Vector2.zero;
            hcRt.offsetMax = Vector2.zero;

            _lobbyModeBtn = CartoonUITheme.CreateComicButton("LobbyModeBtn", _hostControlsGroup.transform,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-22f, 88f), new Vector2(248f, 46f), CartoonUITheme.ArcadeBlue, "MODE: DEATHMATCH", 16f, Color.white,
                OnToggleOnlineMatchMode, out _lobbyModeButtonBg, out _lobbyModeButtonText, pill: true, shadowY: -4f);

            _lobbyTtsBtn = CartoonUITheme.CreateComicButton("LobbyTtsBtn", _hostControlsGroup.transform,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-680f, 20f), new Vector2(162f, 54f), CartoonUITheme.Emerald, "TTS: ON", 16.5f, Color.white,
                OnToggleOnlineChatTts, out _lobbyTtsButtonBg, out _lobbyTtsButtonText, pill: true, shadowY: -4f);

            _lobbyAiBtn = CartoonUITheme.CreateComicButton("LobbyAiBtn", _hostControlsGroup.transform,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-494f, 20f), new Vector2(174f, 54f), CartoonUITheme.SunGold, "AI BOTS: 3", 16.5f, CartoonUITheme.InkNavy,
                OnCycleOnlineAiCount, out _lobbyAiButtonBg, out _lobbyAiButtonText, pill: true, shadowY: -4f);

            _lobbyMapBtn = CartoonUITheme.CreateComicButton("LobbyMapBtn", _hostControlsGroup.transform,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-264f, 20f), new Vector2(218f, 54f), CartoonUITheme.Emerald, "MAP: ROAD MODE", 16.5f, Color.white,
                OnToggleOnlineMapType, out _lobbyMapButtonBg, out _lobbyMapButtonText, pill: true, shadowY: -4f);
            if (_lobbyMapButtonText != null)
            {
                _lobbyMapButtonText.enableWordWrapping = false;
                _lobbyMapButtonText.enableAutoSizing = true;
                _lobbyMapButtonText.fontSizeMin = 11.5f;
                _lobbyMapButtonText.fontSizeMax = 16.5f;
            }

            _startOnlineMatchBtn = CartoonUITheme.CreateComicButton("StartOnlineMatchBtn", _hostControlsGroup.transform,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-22f, 20f), new Vector2(230f, 54f), CartoonUITheme.Emerald, "START MATCH", 21f, Color.white,
                OnStartOnlineMatchClicked, out _, out _, pill: true, shadowY: -5f);

            _disconnectBtn = CartoonUITheme.CreateComicButton("DisconnectBtn", parent,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(22f, 20f), new Vector2(190f, 52f), CartoonUITheme.CoralRed, "LEAVE ROOM", 18f, Color.white,
                OnDisconnectClicked, out _, out _, pill: true, shadowY: -5f);

            Transform border = parent.Find("MB_ComicBorder");
            if (border != null) border.SetAsLastSibling();
        }

        private void RebuildServerListRows()
        {
            if (_serverListContainer == null || OnlineMultiplayerManager.Instance == null) return;

            _serverJoinButtons.Clear();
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
                rRt.sizeDelta = new Vector2(0f, 74f);
                Image rBg = row.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(rBg, CartoonUITheme.CreamCard, pill: false, shadowOffsetY: -4f, addInkBorder: true);

                string safeRoomName = (srv.RoomName ?? "MotorBrawl Room").Replace("<", "").Replace(">", "");
                string modeLabel = GameModeConfig.GetModeDisplayName(srv.Mode);
                string statusLabel = srv.InProgress ? "In Match" : "Open";
                CartoonUITheme.CreateComicText("Info", row.transform,
                    new Vector2(0f, 0f), new Vector2(0.76f, 1f), new Vector2(18f, 4f), new Vector2(-8f, -4f),
                    $"<b>{safeRoomName}</b>   ({srv.CurrentPlayers}/{srv.MaxPlayers})\n<size=14>{srv.HostAddress}:{srv.GamePort}  |  {modeLabel}  |  {statusLabel}</size>",
                    18f, CartoonUITheme.InkNavy, TextAlignmentOptions.MidlineLeft, true, false);

                bool joinBlocked = srv.InProgress || srv.CurrentPlayers >= srv.MaxPlayers;
                string joinLabel = srv.InProgress ? "IN MATCH" : (srv.CurrentPlayers >= srv.MaxPlayers ? "FULL" : "JOIN");
                Color joinCol = joinBlocked ? CartoonUITheme.SoftSlate : CartoonUITheme.Emerald;
                Button joinBtn = CartoonUITheme.CreateComicButton("JoinBtn", row.transform,
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                    new Vector2(-14f, 0f), new Vector2(118f, 46f), joinCol, joinLabel, joinBlocked ? 15f : 19f, Color.white,
                    () => OnJoinDiscoveredServer(captured), out _, out _, pill: true, shadowY: -4f);
                joinBtn.interactable = !joinBlocked;
                if (!joinBlocked) _serverJoinButtons.Add(joinBtn);

                Transform border = row.transform.Find("MB_ComicBorder");
                if (border != null) border.SetAsLastSibling();
            }

            if (IsModalOpen) RebuildNavigableButtons(resetFocus: false);
        }

        private void RefreshView()
        {
            var net = OnlineMultiplayerManager.Instance;
            // F-141: Only flip into Connected Lobby Panel once Host is live OR Client received an actual slot!
            // While Client is still connecting (LocalSlotIndex == -1), keep BrowserPanel open with a Cancel button.
            bool connected = net != null && net.IsConnectedToRoom;
            bool connecting = net != null && net.IsConnecting;

            if (_browserPanel != null) _browserPanel.SetActive(!connected);
            if (_lobbyPanel != null) _lobbyPanel.SetActive(connected);

            if (_directConnectBtnText != null && _directConnectBtnBg != null)
            {
                _directConnectBtnText.text = connecting ? "CANCEL CONNECT" : "CONNECT BY IP";
                _directConnectBtnBg.color = connecting ? CartoonUITheme.CoralRed : CartoonUITheme.ArcadeBlue;
            }

            bool isTournament = (connected && net != null) ? net.LobbyState.TournamentModeEnabled : GameModeConfig.IsTournamentModeEnabled;
            bool isRandom = !isTournament && ((connected && net != null) ? net.LobbyState.RandomMatchEnabled : GameModeConfig.IsRandomMatchEnabled);
            MatchMode curMode = (connected && net != null) ? net.LobbyState.Mode : GameModeConfig.CurrentMode;
            string modeStr = isTournament
                ? $"MODE: {LocalizationManager.TranslateText("TOURNAMENT")}"
                : (isRandom ? "MODE: RANDOM" : ("MODE: " + GameModeConfig.GetModeDisplayName(curMode)));
            Color modeCol = isTournament
                ? new Color(0.95f, 0.56f, 0.04f, 1f)
                : (isRandom
                    ? new Color(0.86f, 0.22f, 0.66f, 1f)
                    : (curMode == MatchMode.Scrap
                        ? new Color(0.84f, 0.34f, 0.14f, 1f)
                        : (curMode == MatchMode.RaceMode
                            ? CartoonUITheme.Emerald
                            : (curMode == MatchMode.HotPotato
                                ? CartoonUITheme.HotOrange
                                : (curMode == MatchMode.CrownRush ? CartoonUITheme.RoyalPurple : CartoonUITheme.ArcadeBlue)))));
            if (_hostModeButtonText != null) _hostModeButtonText.text = modeStr;
            if (_hostModeButtonBg != null) _hostModeButtonBg.color = modeCol;
            if (_lobbyModeButtonText != null) _lobbyModeButtonText.text = modeStr;
            if (_lobbyModeButtonBg != null) _lobbyModeButtonBg.color = modeCol;
            if (_lobbyMapButtonText != null && _lobbyMapButtonBg != null)
            {
                if (isTournament)
                {
                    TournamentCupPreset cup = (connected && net != null) ? net.LobbyState.TournamentCup : GameModeConfig.CurrentTournamentCup;
                    int rounds = (connected && net != null) ? net.LobbyState.TournamentRoundCount : GameModeConfig.TournamentRoundCount;
                    _lobbyMapButtonText.text = $"{LocalizationManager.TranslateText(TournamentEngine.GetCupPresetDisplayKey(cup))} ({rounds}R)";
                    _lobbyMapButtonBg.color = CartoonUITheme.SunGold;
                    _lobbyMapButtonText.color = CartoonUITheme.InkNavy;
                }
                else if (isRandom)
                {
                    _lobbyMapButtonText.text = "MAP: RANDOM";
                    _lobbyMapButtonBg.color = CartoonUITheme.SunGold;
                    _lobbyMapButtonText.color = CartoonUITheme.InkNavy;
                }
                else if (curMode == MatchMode.Scrap)
                {
                    ScrapDifficulty curDiff = (connected && net != null) ? net.LobbyState.ScrapDifficulty : GameModeConfig.CurrentScrapDifficulty;
                    string diffWord = LocalizationManager.Get(ScrapCatalog.GetDifficulty(curDiff).LocalizationKey, curDiff.ToString().ToUpperInvariant());
                    _lobbyMapButtonText.text = $"SCRAP: {diffWord}";
                    _lobbyMapButtonBg.color = new Color(0.84f, 0.34f, 0.14f, 1f);
                    _lobbyMapButtonText.color = Color.white;
                }
                else if ((connected && net != null) ? net.LobbyState.RandomMapEnabled : GameModeConfig.IsRandomMapEnabled)
                {
                    _lobbyMapButtonText.text = "MAP: RANDOM";
                    _lobbyMapButtonBg.color = new Color(0.86f, 0.22f, 0.66f, 1f);
                    _lobbyMapButtonText.color = Color.white;
                }
                else if (curMode == MatchMode.RaceMode)
                {
                    RaceMapType curRaceMap = (connected && net != null) ? net.LobbyState.RaceMapType : GameModeConfig.CurrentRaceMapType;
                    _lobbyMapButtonText.text = "MAP: " + GameModeConfig.GetRaceMapDisplayName(curRaceMap);
                    switch (curRaceMap)
                    {
                        case RaceMapType.ConstructionYard:
                            _lobbyMapButtonBg.color = CartoonUITheme.HotOrange; break;
                        case RaceMapType.DesertCanyon:
                            _lobbyMapButtonBg.color = new Color(0.86f, 0.42f, 0.14f, 1f); break;
                        case RaceMapType.SnowCircuit:
                            _lobbyMapButtonBg.color = new Color(0.18f, 0.68f, 0.96f, 1f); break;
                        case RaceMapType.NeonCircuit:
                            _lobbyMapButtonBg.color = new Color(0.76f, 0.18f, 0.88f, 1f); break;
                        case RaceMapType.CustomCircuit:
                            _lobbyMapButtonBg.color = new Color(0.08f, 0.72f, 0.86f, 1f); break;
                        case RaceMapType.WipeoutCircuit:
                            _lobbyMapButtonBg.color = CartoonUITheme.HotCrimson; break;
                        case RaceMapType.KitchenCircuit:
                            _lobbyMapButtonBg.color = new Color(0.95f, 0.44f, 0.08f, 1f); break;
                        case RaceMapType.PinballCircuit:
                            _lobbyMapButtonBg.color = new Color(0.42f, 0.22f, 0.96f, 1f); break;
                        default:
                            _lobbyMapButtonBg.color = CartoonUITheme.Emerald; break;
                    }
                    _lobbyMapButtonText.color = Color.white;
                }
                else
                {
                    ArenaMapType curMap = (connected && net != null) ? net.LobbyState.MapType : GameModeConfig.CurrentMapType;
                    _lobbyMapButtonText.color = Color.white;
                    _lobbyMapButtonText.text = "MAP: " + GameModeConfig.GetMapDisplayName(curMap);
                    switch (curMap)
                    {
                        case ArenaMapType.FallingPlatforms:
                            _lobbyMapButtonBg.color = new Color(0.16f, 0.76f, 0.44f, 1f); break;
                        case ArenaMapType.ToiletArena:
                            _lobbyMapButtonBg.color = new Color(0.10f, 0.72f, 0.88f, 1f); break;
                        case ArenaMapType.DerbyArena:
                            _lobbyMapButtonBg.color = CartoonUITheme.HotOrange; break;
                        case ArenaMapType.VolcanoArena:
                            _lobbyMapButtonBg.color = new Color(0.92f, 0.28f, 0.08f, 1f); break;
                        case ArenaMapType.IceArena:
                            _lobbyMapButtonBg.color = new Color(0.18f, 0.72f, 0.96f, 1f); break;
                        case ArenaMapType.RooftopArena:
                            _lobbyMapButtonBg.color = new Color(0.78f, 0.18f, 0.86f, 1f); break;
                        case ArenaMapType.PirateArena:
                            _lobbyMapButtonBg.color = new Color(0.66f, 0.40f, 0.14f, 1f); break;
                        case ArenaMapType.BuilderArena:
                            _lobbyMapButtonBg.color = new Color(0.08f, 0.72f, 0.86f, 1f); break;
                        case ArenaMapType.FryingPanArena:
                            _lobbyMapButtonBg.color = new Color(0.95f, 0.44f, 0.08f, 1f); break;
                        case ArenaMapType.PoolTableArena:
                            _lobbyMapButtonBg.color = new Color(0.08f, 0.58f, 0.30f, 1f); break;
                        case ArenaMapType.SoccerArena:
                            _lobbyMapButtonBg.color = new Color(0.14f, 0.68f, 0.24f, 1f); break;
                        case ArenaMapType.NukeDeskArena:
                            _lobbyMapButtonBg.color = CartoonUITheme.HotCrimson; break;
                        default:
                            _lobbyMapButtonBg.color = CartoonUITheme.Emerald; break;
                    }
                }
            }

            int aiCount = (connected && net != null) ? net.LobbyState.AiPlayerCount : GameModeConfig.EffectiveAiPlayerCount;
            string aiLabel = GameModeConfig.GetAiCountDisplayLabel(aiCount);
            Color aiBg = aiCount == 0 ? CartoonUITheme.CoralRed : CartoonUITheme.SunGold;
            Color aiFg = aiCount == 0 ? Color.white : CartoonUITheme.InkNavy;
            if (_hostAiButtonText != null && _hostAiButtonBg != null)
            {
                _hostAiButtonText.text = aiLabel;
                _hostAiButtonBg.color = aiBg;
                _hostAiButtonText.color = aiFg;
            }
            if (_lobbyAiButtonText != null && _lobbyAiButtonBg != null)
            {
                _lobbyAiButtonText.text = aiLabel;
                _lobbyAiButtonBg.color = aiBg;
                _lobbyAiButtonText.color = aiFg;
            }

            bool ttsOn = (connected && net != null) ? net.IsChatTtsEnabled : GameModeConfig.OnlineChatTtsEnabled;
            string ttsLabel = ttsOn ? "TTS: ON" : "TTS: OFF";
            Color ttsBg = ttsOn ? CartoonUITheme.Emerald : CartoonUITheme.CoralRed;
            if (_hostTtsButtonText != null && _hostTtsButtonBg != null)
            {
                _hostTtsButtonText.text = ttsLabel;
                _hostTtsButtonBg.color = ttsBg;
                _hostTtsButtonText.color = Color.white;
            }
            if (_lobbyTtsButtonText != null && _lobbyTtsButtonBg != null)
            {
                _lobbyTtsButtonText.text = ttsLabel;
                _lobbyTtsButtonBg.color = ttsBg;
                _lobbyTtsButtonText.color = Color.white;
            }

            if (net != null)
                UpdateStatusText(net.StatusMessage);

            if (_entryButtonText != null && _entryButtonBg != null)
            {
                if (connected && net != null)
                {
                    _entryButtonText.text = net.IsHost
                        ? $"HOSTING ROOM ({net.LobbyState.OccupiedCount}/4)"
                        : $"ONLINE ROOM ({net.LobbyState.OccupiedCount}/4)";
                    _entryButtonBg.color = CartoonUITheme.SunGold;
                    _entryButtonText.color = CartoonUITheme.InkNavy;
                }
                else if (connecting)
                {
                    _entryButtonText.text = "CONNECTING...";
                    _entryButtonBg.color = CartoonUITheme.HotOrange;
                    _entryButtonText.color = Color.white;
                }
                else
                {
                    _entryButtonText.text = "ONLINE PLAY  (LAN / IP)";
                    _entryButtonBg.color = CartoonUITheme.Emerald;
                    _entryButtonText.color = Color.white;
                }
            }

            if (connected && net != null)
            {
                if (_lobbyTitleText != null)
                {
                    string modeTitle = net.LobbyState.TournamentModeEnabled
                        ? LocalizationManager.TranslateText("TOURNAMENT")
                        : (net.LobbyState.RandomMatchEnabled
                            ? "RANDOM"
                            : GameModeConfig.GetModeDisplayName(net.LobbyState.Mode));
                    string mapTitle = net.LobbyState.TournamentModeEnabled
                        ? $"{LocalizationManager.TranslateText(TournamentEngine.GetCupPresetDisplayKey(net.LobbyState.TournamentCup))} ({net.LobbyState.TournamentRoundCount}R)"
                        : (net.LobbyState.RandomMatchEnabled
                            ? "MAP: RANDOM"
                            : (net.LobbyState.Mode == MatchMode.Scrap
                                ? LocalizationManager.Get(ScrapCatalog.GetDifficulty(net.LobbyState.ScrapDifficulty).LocalizationKey, net.LobbyState.ScrapDifficulty.ToString().ToUpperInvariant())
                                : (net.LobbyState.Mode == MatchMode.RaceMode
                                    ? GameModeConfig.GetRaceMapDisplayName(net.LobbyState.RaceMapType)
                                    : GameModeConfig.GetMapDisplayName(net.LobbyState.MapType))));
                    string ttsTitle = net.IsChatTtsEnabled ? "TTS: ON" : "TTS: OFF";
                    string roomUpper = (net.LobbyState.RoomName ?? "MotorBrawl Room").ToUpperInvariant();
                    _lobbyTitleText.text = $"ROOM: {roomUpper} ({net.LobbyState.OccupiedCount}/4) | {modeTitle} | {mapTitle} | {GameModeConfig.GetAiCountDisplayLabel(net.LobbyState.AiPlayerCount)} | {ttsTitle}";
                }

                if (_hostControlsGroup != null)
                    _hostControlsGroup.SetActive(net.IsHost);

                RebuildLobbySlotCards(net);
                MirrorOnlineCustomizationToLobbyCars(net);

                if (net.LocalSlotIndex >= 0 && net.LocalSlotIndex < OnlineLobbyState.MaxSlots)
                {
                    var localSlot = net.LobbyState.Slots[net.LocalSlotIndex];
                    if (_lobbyHatText != null)
                        _lobbyHatText.text = "HAT: " + CosmeticProgressStore.GetDefinition(localSlot.Hat).DisplayName.ToUpperInvariant();

                    Color colSwatch = OnlineCarColorUtility.GetSwatchColor(localSlot.ColorIndex);
                    bool brightBg = (colSwatch.r * 0.299f + colSwatch.g * 0.587f + colSwatch.b * 0.114f) > 0.65f;
                    if (_lobbyColorPillBg != null)
                        _lobbyColorPillBg.color = colSwatch;
                    if (_lobbyColorText != null)
                    {
                        _lobbyColorText.text = "COLOR: " + OnlineCarColorUtility.GetDisplayName(localSlot.ColorIndex).ToUpperInvariant();
                        _lobbyColorText.color = brightBg ? CartoonUITheme.InkNavy : Color.white;
                    }
                }
            }

            bool panelSwitched = connected != _navPanelWasConnected;
            _navPanelWasConnected = connected;
            if (IsModalOpen)
                RebuildNavigableButtons(resetFocus: panelSwitched);
        }

        private void RebuildNavigableButtons(bool resetFocus)
        {
            ClearNavHighlights();
            _navButtons.Clear();

            void TryAdd(Button b)
            {
                if (b != null && b.gameObject.activeInHierarchy && b.interactable)
                    _navButtons.Add(b);
            }

            if (_lobbyPanel != null && _lobbyPanel.activeSelf)
            {
                TryAdd(_startOnlineMatchBtn);
                TryAdd(_lobbyReadyBtn);
                TryAdd(_lobbyModeBtn);
                TryAdd(_lobbyMapBtn);
                TryAdd(_lobbyAiBtn);
                TryAdd(_lobbyTtsBtn);
                TryAdd(_lobbyPrevColorBtn);
                TryAdd(_lobbyNextColorBtn);
                TryAdd(_lobbyPrevHatBtn);
                TryAdd(_lobbyNextHatBtn);
                TryAdd(_disconnectBtn);
                TryAdd(_closeModalBtn);
            }
            else if (_browserPanel != null && _browserPanel.activeSelf)
            {
                TryAdd(_hostStartBtn);
                TryAdd(_hostModeBtn);
                TryAdd(_hostAiBtn);
                TryAdd(_hostTtsBtn);
                TryAdd(_directConnectBtn);
                TryAdd(_refreshServersBtn);
                for (int i = 0; i < _serverJoinButtons.Count; i++)
                    TryAdd(_serverJoinButtons[i]);
                TryAdd(_closeModalBtn);
            }

            if (_navButtons.Count == 0)
            {
                _navFocusIndex = -1;
                return;
            }

            if (resetFocus || _navFocusIndex < 0 || _navFocusIndex >= _navButtons.Count)
                _navFocusIndex = 0;

            ApplyNavHighlight();
        }

        private void StepNavFocus(int delta)
        {
            if (_navButtons.Count == 0) RebuildNavigableButtons(resetFocus: true);
            if (_navButtons.Count == 0) return;

            ClearNavHighlights();
            _navFocusIndex = (_navFocusIndex + delta + _navButtons.Count) % _navButtons.Count;
            ApplyNavHighlight();
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Hover_SFX");
        }

        private void InvokeFocusedNavButton()
        {
            if (_navFocusIndex < 0 || _navFocusIndex >= _navButtons.Count) return;
            Button focused = _navButtons[_navFocusIndex];
            if (focused != null && focused.gameObject.activeInHierarchy && focused.interactable)
                focused.onClick.Invoke();
        }

        private void ClearNavHighlights()
        {
            for (int i = 0; i < _navButtons.Count; i++)
                SetButtonNavVisual(_navButtons[i], false);
        }

        private void ApplyNavHighlight()
        {
            for (int i = 0; i < _navButtons.Count; i++)
                SetButtonNavVisual(_navButtons[i], i == _navFocusIndex);
        }

        private static void SetButtonNavVisual(Button btn, bool focused)
        {
            if (btn == null) return;
            btn.transform.localScale = focused ? new Vector3(1.055f, 1.055f, 1f) : Vector3.one;
            Transform border = btn.transform.Find("MB_ComicBorder");
            Image borderImg = border != null ? border.GetComponent<Image>() : null;
            if (borderImg != null)
            {
                if (focused)
                {
                    Image bg = btn.GetComponent<Image>();
                    bool yellowFace = bg != null && bg.color.r > 0.85f && bg.color.g > 0.65f && bg.color.b < 0.35f;
                    borderImg.color = yellowFace ? Color.white : CartoonUITheme.SunGold;
                }
                else
                {
                    borderImg.color = CartoonUITheme.InkNavy;
                }
            }
        }

        private static void MirrorOnlineCustomizationToLobbyCars(OnlineMultiplayerManager net)
        {
            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            if (pmObj == null) return;
            PlayersManager pm = pmObj.GetComponent<PlayersManager>();
            if (pm == null || pm.players == null) return;

            for (int i = 0; i < Mathf.Min(OnlineLobbyState.MaxSlots, pm.players.Length); i++)
            {
                Transform p = pm.GetPlayer(i);
                if (p == null) continue;
                var slot = net.LobbyState.Slots[i];
                if (!slot.Occupied) continue;

                OnlineCarColorUtility.ApplyColorToCar(p, slot.ColorIndex, applyToonIfEnabled: true);

                var hat = p.GetComponent<MotorBrawl.Cosmetics.CarHatAttachment>()
                    ?? p.gameObject.AddComponent<MotorBrawl.Cosmetics.CarHatAttachment>();
                if (hat.CurrentHat != slot.Hat)
                    hat.EquipHat(slot.Hat);
            }
        }

        private void RebuildLobbySlotCards(OnlineMultiplayerManager net)
        {
            if (_lobbySlotsContainer == null) return;
            for (int i = _lobbySlotsContainer.childCount - 1; i >= 0; i--)
                Destroy(_lobbySlotsContainer.GetChild(i).gameObject);

            int openBaysFilledByAi = Mathf.Clamp(net.LobbyState.AiPlayerCount, 0, OnlineLobbyState.MaxSlots - net.LobbyState.OccupiedCount);
            int openBayCounter = 0;

            for (int i = 0; i < OnlineLobbyState.MaxSlots; i++)
            {
                var s = net.LobbyState.Slots[i];
                Color bayColor = s.Occupied
                    ? OnlineCarColorUtility.GetSwatchColor(s.ColorIndex)
                    : CartoonUITheme.GetPlayerAccentColor(i);
                bool brightHeader = (bayColor.r * 0.299f + bayColor.g * 0.587f + bayColor.b * 0.114f) > 0.65f;
                bool isLocal = s.Occupied && i == net.LocalSlotIndex;

                GameObject card = new GameObject($"OnlineSlot_{i + 1}");
                card.transform.SetParent(_lobbySlotsContainer, false);
                Image cBg = card.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(cBg, s.Occupied ? CartoonUITheme.CreamCard : CartoonUITheme.NavyDeep,
                    pill: false, shadowOffsetY: -5f, addInkBorder: true,
                    borderColor: isLocal ? CartoonUITheme.SunGold : CartoonUITheme.InkNavy);

                // Colored top bay header reflecting the player's synced car color
                GameObject topStrip = new GameObject("BayHeader");
                topStrip.transform.SetParent(card.transform, false);
                RectTransform tsRt = topStrip.AddComponent<RectTransform>();
                tsRt.anchorMin = new Vector2(0f, 1f);
                tsRt.anchorMax = new Vector2(1f, 1f);
                tsRt.pivot = new Vector2(0.5f, 1f);
                tsRt.anchoredPosition = new Vector2(0f, -10f);
                tsRt.sizeDelta = new Vector2(-20f, 54f);
                Image tsImg = topStrip.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(tsImg, s.Occupied ? bayColor : CartoonUITheme.NavyPanelMid,
                    pill: true, shadowOffsetY: -3f, addInkBorder: true);
                CartoonUITheme.CreateComicText("PNum", topStrip.transform,
                    Vector2.zero, Vector2.one, new Vector2(8f, 0f), new Vector2(-8f, 0f),
                    isLocal ? $"PLAYER {i + 1} (YOU)" : $"PLAYER {i + 1}", 19f,
                    (s.Occupied && brightHeader) ? CartoonUITheme.InkNavy : Color.white,
                    TextAlignmentOptions.Center, true, !(s.Occupied && brightHeader));

                if (s.Occupied)
                {
                    string colorName = OnlineCarColorUtility.GetDisplayName(s.ColorIndex).ToUpperInvariant();
                    string hatName = CosmeticProgressStore.GetDefinition(s.Hat).DisplayName.ToUpperInvariant();
                    int slotLv = s.PlayerLevel < 1 ? 1 : s.PlayerLevel;
                    int slotPrestige = s.Prestige;
                    Color rankColor = PlayerProgressionStore.GetCareerRankColor(slotLv, slotPrestige);
                    bool brightRank = (rankColor.r * 0.299f + rankColor.g * 0.587f + rankColor.b * 0.114f) > 0.62f;
                    TitleDefinition titleDef = PlayerProgressionStore.GetTitleDef(s.Title);
                    string titleLabel = PlayerProgressionStore.GetLocalizedTitle(s.Title).ToUpperInvariant();
                    bool brightTitle = (titleDef.BannerColor.r * 0.299f + titleDef.BannerColor.g * 0.587f + titleDef.BannerColor.b * 0.114f) > 0.62f;

                    // Player name + synced Career Level badge row
                    CartoonUITheme.CreateComicText("PlayerLabel", card.transform,
                        new Vector2(0f, 1f), new Vector2(0.62f, 1f), new Vector2(12f, -98f), new Vector2(-4f, -68f),
                        (s.PlayerName ?? $"Player {i + 1}").ToUpperInvariant(), 16.5f, CartoonUITheme.InkNavy, TextAlignmentOptions.MidlineLeft, true, false);

                    GameObject lvBadge = new GameObject("SlotLevelBadge");
                    lvBadge.transform.SetParent(card.transform, false);
                    RectTransform lvRt = lvBadge.AddComponent<RectTransform>();
                    lvRt.anchorMin = new Vector2(1f, 1f);
                    lvRt.anchorMax = new Vector2(1f, 1f);
                    lvRt.pivot = new Vector2(1f, 1f);
                    lvRt.anchoredPosition = new Vector2(-12f, -69f);
                    lvRt.sizeDelta = new Vector2(88f, 28f);
                    Image lvImg = lvBadge.AddComponent<Image>();
                    CartoonUITheme.StyleComicBox(lvImg, rankColor, pill: true, shadowOffsetY: -2f, addInkBorder: true);
                    TextMeshProUGUI lvTxt = CartoonUITheme.CreateComicText("LevelLabel", lvBadge.transform,
                        Vector2.zero, Vector2.one, new Vector2(4f, 0f), new Vector2(-4f, 0f),
                        PlayerProgressionStore.FormatLevelBadge(slotLv, slotPrestige), 14.5f,
                        brightRank ? CartoonUITheme.InkNavy : Color.white, TextAlignmentOptions.Center, true, !brightRank);
                    lvTxt.enableWordWrapping = false;
                    lvTxt.enableAutoSizing = true;
                    lvTxt.fontSizeMin = 10.5f;
                    lvTxt.fontSizeMax = 14.5f;

                    // Synced Driver Title banner
                    GameObject titleBox = new GameObject("SlotTitleBadge");
                    titleBox.transform.SetParent(card.transform, false);
                    RectTransform tbRt = titleBox.AddComponent<RectTransform>();
                    tbRt.anchorMin = new Vector2(0.5f, 1f);
                    tbRt.anchorMax = new Vector2(0.5f, 1f);
                    tbRt.pivot = new Vector2(0.5f, 1f);
                    tbRt.anchoredPosition = new Vector2(0f, -102f);
                    tbRt.sizeDelta = new Vector2(216f, 28f);
                    Image tbImg = titleBox.AddComponent<Image>();
                    CartoonUITheme.StyleComicBox(tbImg, titleDef.BannerColor, pill: true, shadowOffsetY: -2f, addInkBorder: true);
                    TextMeshProUGUI tbTxt = CartoonUITheme.CreateComicText("TitleLabel", titleBox.transform,
                        Vector2.zero, Vector2.one, new Vector2(8f, 0f), new Vector2(-8f, 0f),
                        titleLabel, 13.5f, brightTitle ? CartoonUITheme.InkNavy : Color.white,
                        TextAlignmentOptions.Center, true, !brightTitle);
                    tbTxt.enableWordWrapping = false;
                    tbTxt.enableAutoSizing = true;
                    tbTxt.fontSizeMin = 10f;
                    tbTxt.fontSizeMax = 13.5f;

                    // Synced Car Color pill inside vertical bay column
                    GameObject colorBox = new GameObject("SlotColorBox");
                    colorBox.transform.SetParent(card.transform, false);
                    RectTransform cbRt = colorBox.AddComponent<RectTransform>();
                    cbRt.anchorMin = new Vector2(0.5f, 1f);
                    cbRt.anchorMax = new Vector2(0.5f, 1f);
                    cbRt.pivot = new Vector2(0.5f, 1f);
                    cbRt.anchoredPosition = new Vector2(0f, -138f);
                    cbRt.sizeDelta = new Vector2(216f, 40f);
                    Image cbImg = colorBox.AddComponent<Image>();
                    CartoonUITheme.StyleComicBox(cbImg, bayColor, pill: true, shadowOffsetY: -2f, addInkBorder: true);
                    CartoonUITheme.CreateComicText("ColorLabel", colorBox.transform,
                        Vector2.zero, Vector2.one, new Vector2(8f, 2f), new Vector2(-8f, -2f),
                        $"CAR: {colorName}", 15f,
                        brightHeader ? CartoonUITheme.InkNavy : Color.white,
                        TextAlignmentOptions.Center, true, !brightHeader);

                    // Synced Hat + Trail/Underglow kit card inside vertical bay column
                    string kitTail = "";
                    if (s.Trail != TrailId.None)
                        kitTail = PlayerProgressionStore.GetLocalizedTrailName(s.Trail).ToUpperInvariant();
                    if (s.Underglow != UnderglowId.None)
                        kitTail = string.IsNullOrEmpty(kitTail)
                            ? PlayerProgressionStore.GetLocalizedUnderglowName(s.Underglow).ToUpperInvariant()
                            : $"{kitTail} + {PlayerProgressionStore.GetLocalizedUnderglowName(s.Underglow).ToUpperInvariant()}";

                    GameObject hatBox = new GameObject("SlotHatBox");
                    hatBox.transform.SetParent(card.transform, false);
                    RectTransform hbRt = hatBox.AddComponent<RectTransform>();
                    hbRt.anchorMin = new Vector2(0.5f, 1f);
                    hbRt.anchorMax = new Vector2(0.5f, 1f);
                    hbRt.pivot = new Vector2(0.5f, 1f);
                    hbRt.anchoredPosition = new Vector2(0f, -186f);
                    hbRt.sizeDelta = new Vector2(216f, 58f);
                    Image hbImg = hatBox.AddComponent<Image>();
                    CartoonUITheme.StyleComicBox(hbImg, CartoonUITheme.CreamWarm, pill: false, shadowOffsetY: -2f, addInkBorder: true);
                    string hatTextBody = string.IsNullOrEmpty(kitTail)
                        ? $"<size=11><color=#253053>EQUIPPED HAT</color></size>\n{hatName}"
                        : $"<size=10.5><color=#253053>HAT & FX</color></size>\n{hatName}\n<size=11><color=#42188A>{kitTail}</color></size>";
                    TextMeshProUGUI hbTxt = CartoonUITheme.CreateComicText("HatLabel", hatBox.transform,
                        Vector2.zero, Vector2.one, new Vector2(8f, 3f), new Vector2(-8f, -3f),
                        hatTextBody, 14.5f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center, true, false);
                    hbTxt.enableAutoSizing = true;
                    hbTxt.fontSizeMin = 10.5f;
                    hbTxt.fontSizeMax = 14.5f;

                    // Bottom Ready pill
                    GameObject statusPill = new GameObject("ReadyPill");
                    statusPill.transform.SetParent(card.transform, false);
                    RectTransform spRt = statusPill.AddComponent<RectTransform>();
                    spRt.anchorMin = new Vector2(0.5f, 0f);
                    spRt.anchorMax = new Vector2(0.5f, 0f);
                    spRt.pivot = new Vector2(0.5f, 0f);
                    spRt.anchoredPosition = new Vector2(0f, 14f);
                    spRt.sizeDelta = new Vector2(194f, 42f);
                    Image spImg = statusPill.AddComponent<Image>();
                    CartoonUITheme.StyleComicBox(spImg, s.Ready ? CartoonUITheme.Emerald : CartoonUITheme.SunGold,
                        pill: true, shadowOffsetY: -3f, addInkBorder: true);
                    CartoonUITheme.CreateComicText("ReadyTxt", statusPill.transform,
                        Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                        s.Ready ? "READY!" : "WAITING...", 17f,
                        s.Ready ? Color.white : CartoonUITheme.InkNavy, TextAlignmentOptions.Center, true, s.Ready);
                }
                else
                {
                    bool willFillWithCpu = openBayCounter < openBaysFilledByAi;
                    openBayCounter++;
                    string openMsg = willFillWithCpu
                        ? "OPEN BAY\n\n<size=15>Filled by Smart CPU\nif no player joins</size>"
                        : "OPEN BAY\n\n<size=15>Empty slot\n(AI Bots off for this bay)</size>";
                    CartoonUITheme.CreateComicText("SlotInfo", card.transform,
                        new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(16f, 24f), new Vector2(-16f, -80f),
                        openMsg,
                        18f, CartoonUITheme.SoftSlate, TextAlignmentOptions.Center, true, false);
                }

                Transform cBorder = card.transform.Find("MB_ComicBorder");
                if (cBorder != null) cBorder.SetAsLastSibling();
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

        private static TMP_InputField CreateComicInputField(string name, Transform parent, Vector2 pos, Vector2 size, string defaultValue, string placeholder)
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
            CartoonUITheme.StyleComicBox(bg, Color.white, pill: true, shadowOffsetY: -3f, addInkBorder: true);

            GameObject textArea = new GameObject("TextArea");
            textArea.transform.SetParent(go.transform, false);
            RectTransform taRt = textArea.AddComponent<RectTransform>();
            taRt.anchorMin = Vector2.zero;
            taRt.anchorMax = Vector2.one;
            taRt.offsetMin = new Vector2(16f, 4f);
            taRt.offsetMax = new Vector2(-16f, -4f);

            TextMeshProUGUI phTxt = CartoonUITheme.CreateComicText("Placeholder", textArea.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                placeholder, 17f, new Color(0.45f, 0.50f, 0.62f, 0.75f), TextAlignmentOptions.MidlineLeft, false, false);
            TextMeshProUGUI txt = CartoonUITheme.CreateComicText("Text", textArea.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                defaultValue, 18f, CartoonUITheme.InkNavy, TextAlignmentOptions.MidlineLeft, true, false);

            TMP_InputField input = go.AddComponent<TMP_InputField>();
            input.textViewport = taRt;
            input.textComponent = txt;
            input.placeholder = phTxt;
            input.text = defaultValue;

            Transform border = go.transform.Find("MB_ComicBorder");
            if (border != null) border.SetAsLastSibling();
            return input;
        }

        private static void PlayClickSfx()
        {
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Click_SFX");
        }
    }
}
