using MotorBrawl.Core;
using MotorBrawl.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MotorBrawl.HotPotato
{
    /// <summary>
    /// Stylized Cartoon Arcade Game Mode selector integrated seamlessly into:
    /// - Main Menu: triggered cleanly upon pressing Play (full-screen 3-card Mode Selection Menu with
    ///   full Gamepad/Keyboard/Mouse support, live Competitive League progress, and zero clutter on the title screen).
    /// - Lobby / Current Building Scene: sleek top-center arcade ribbon with inline mode-specific toggles & live League badge.
    /// </summary>
    public class MainMenuModeSelectorUI : MonoBehaviour
    {
        public static MainMenuModeSelectorUI Instance { get; private set; }
        public static bool IsLobbyModePanelFocused { get; private set; }
        public static int LastLobbyModeClosedFrame { get; private set; } = -1;
        public static int LastLobbyModeOpenedFrame { get; private set; } = -1;
        public static int LastModeMenuClosedFrame { get; private set; } = -1;

        public bool IsMainMenuModal => _isMainMenu;
        public bool IsModeMenuOpen => _isMainMenu && _modalBackdrop != null && _modalBackdrop.activeSelf && !_modalFadingOut;
        public bool IsModeInfoOpen => _modeInfoModal != null && _modeInfoModal.activeSelf;
        public Button PrevModeArrowButton => _prevArrowBtn;
        public Button NextModeArrowButton => _nextArrowBtn;
        public Button ModeInfoButton => _modeInfoBtn;
        public int VisibleModeCardCount
        {
            get
            {
                if (_modeCardCanvasGroups == null) return 0;
                int visible = 0;
                for (int i = 0; i < _modeCardCanvasGroups.Length; i++)
                    if (_modeCardCanvasGroups[i] != null && _modeCardCanvasGroups[i].alpha > 0.5f) visible++;
                return visible;
            }
        }

        private GameObject _canvasObj;

        // Main Menu full-screen Mode Selection Modal widgets (F-125: clean single-card carousel!)
        private GameObject _modalBackdrop;
        private CanvasGroup _modalBackdropCg;
        private RectTransform _modalPanelRect;
        private bool _modalFadingOut;
        private float _modalFadeOutTimer;
        private RectTransform[] _modeCardRects;
        private CanvasGroup[] _modeCardCanvasGroups;
        private Image[] _modeCardBgs;
        private Color[] _modeCardColors;
        private Image[] _modeCardHeaderBgs;
        private Image[] _modeCardSelectPills;
        private TextMeshProUGUI[] _modeCardSelectLabels;
        private Button _prevArrowBtn;
        private Button _nextArrowBtn;
        private Button _modeInfoBtn;
        private GameObject _modeInfoModal;
        private Image _modeInfoHeaderBg;
        private TextMeshProUGUI _modeInfoTitleText;
        private TextMeshProUGUI _modeInfoBodyText;
        private Image[] _carouselDotImages;
        private TextMeshProUGUI _carouselCounterText;
        private float _cardSlideOffsetX;
        private int _lastSwitchFrame = -1;
        private float _lastInputSwitchTime = -10f;
        private bool _modalPrevRightHeld;
        private bool _modalPrevLeftHeld;
        private bool _modalPrevUpHeld;
        private bool _modalPrevDownHeld;
        private bool _modalPrevAcceptHeld;
        private bool _modalPrevDeclineHeld;
        private bool _modalPrevMapToggleHeld;
        private bool _modalPrevInfoHeld;
        private bool _modalPrevAiCycleHeld;
        private TextMeshProUGUI _startMatchBtnText;
        private Image _rankProgressFill;
        private TextMeshProUGUI _rankNextGoalText;
        private Image _modalRoadMapBg;
        private TextMeshProUGUI _modalRoadMapText;
        private Image _modalDerbyMapBg;
        private TextMeshProUGUI _modalDerbyMapText;
        private Image _modalToiletMapBg;
        private TextMeshProUGUI _modalToiletMapText;
        private Image _modalFallingMapBg;
        private TextMeshProUGUI _modalFallingMapText;
        private GameObject _modalMapRow2Group;
        private Image _modalVolcanoMapBg;
        private TextMeshProUGUI _modalVolcanoMapText;
        private Image _modalIceMapBg;
        private TextMeshProUGUI _modalIceMapText;
        private Image _modalRooftopMapBg;
        private TextMeshProUGUI _modalRooftopMapText;
        private Image _modalPirateMapBg;
        private TextMeshProUGUI _modalPirateMapText;
        private Image _modalBuilderMapBg;
        private TextMeshProUGUI _modalBuilderMapText;
        private Image _modalFryingPanMapBg;
        private TextMeshProUGUI _modalFryingPanMapText;
        private Image _modalPoolTableMapBg;
        private TextMeshProUGUI _modalPoolTableMapText;
        private Image _modalSoccerMapBg;
        private TextMeshProUGUI _modalSoccerMapText;
        private Image _modalNukeDeskMapBg;
        private TextMeshProUGUI _modalNukeDeskMapText;
        private Image _modalMapPackBadgeBg;
        private TextMeshProUGUI _modalMapPackBadgeText;
        private Image _modalAiCountBg;
        private TextMeshProUGUI _modalAiCountText;

        // Lobby top-center ribbon widgets
        private GameObject _panelRoot;
        private RectTransform _panelRect;
        private Image _panelBg;
        private Image _lobbyModeTagBg;
        private TextMeshProUGUI _lobbyModeTagText;
        private TextMeshProUGUI _modeButtonText;
        private Image _modeButtonBg;
        private TextMeshProUGUI _lobbyMapButtonText;
        private Image _lobbyMapButtonBg;
        private TextMeshProUGUI _lobbyAiButtonText;
        private Image _lobbyAiButtonBg;
        private Image _lobbyGoalButtonBg;
        private GameObject _hotPotatoSettingsGroup;
        private GameObject _crownRushSettingsGroup;
        private GameObject _tournamentSettingsGroup;
        private Image _lobbyTournamentRoundsBg;
        private TextMeshProUGUI _lobbyTournamentRoundsText;
        private Image _tournamentCupButtonBg;
        private TextMeshProUGUI _tournamentCupButtonText;
        private Image _tournamentRoundsButtonBg;
        private TextMeshProUGUI _tournamentRoundsButtonText;
        private int _lobbyFocusedControl;
        private bool _lobbyPrevStickLeft;
        private bool _lobbyPrevStickRight;
        private bool _lobbyPrevStickUp;
        private bool _lobbyPrevStickDown;
        private float _lobbyLastActionTime = -10f;
        private float _lobbyLastToggleTime = -10f;
        private float _lobbyLastMapUiClickTime = -10f;

        // Shared configurable option readouts
        private TextMeshProUGUI _ruleButtonText;
        private TextMeshProUGUI _timerButtonText;
        private TextMeshProUGUI _targetScoreButtonText;
        private Image _raceMapButtonBg;
        private TextMeshProUGUI _raceMapButtonText;
        private Image _rankPillBg;
        private TextMeshProUGUI _rankPillText;

        private MenuFunctions _menuFunctions;
        private MainMenuManageInputs _mainMenuInputs;
        private GlobalMenuInputs _globalInputs;
        private bool _isMainMenu;
        private int _openedFrame = -1;
        private float _openAnimTimer;

        private const int RandomCardSlotIndex = 4;
        private const int TournamentCardSlotIndex = 5;
        private const int ScrapCardSlotIndex = 6;
        private static readonly int[] CarouselOrder = { 0, 2, 3, RandomCardSlotIndex, TournamentCardSlotIndex, ScrapCardSlotIndex };
        private static readonly Color RandomAccentMagenta = new Color(0.86f, 0.22f, 0.66f, 1f);
        private static readonly Color TournamentAccentGold = new Color(0.95f, 0.56f, 0.04f, 1f);
        private static readonly Color ScrapAccentRust = new Color(0.84f, 0.34f, 0.12f, 1f);
        private Image _scrapDifficultyButtonBg;
        private TextMeshProUGUI _scrapDifficultyButtonText;
        private Image _scrapAlliesButtonBg;
        private TextMeshProUGUI _scrapAlliesButtonText;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            IsLobbyModePanelFocused = false;
        }

        private void Start()
        {
            CartoonUITheme.RefreshFontCache();
            string sceneName = SceneManager.GetActiveScene().name;
            _isMainMenu = sceneName == "Menu";

            if (_isMainMenu)
            {
                _mainMenuInputs = FindObjectOfType<MainMenuManageInputs>();
                _menuFunctions = FindObjectOfType<MenuFunctions>();
                if (_mainMenuInputs != null)
                    _globalInputs = _mainMenuInputs.GetComponent<GlobalMenuInputs>();
            }

            BuildUI();
            RefreshLabels();
            GameModeConfig.OnConfigChanged += RefreshLabels;
            CompetitiveRankStore.Shared.OnRankChanged += RefreshLabels;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            IsLobbyModePanelFocused = false;
            GameModeConfig.OnConfigChanged -= RefreshLabels;
            CompetitiveRankStore.Shared.OnRankChanged -= RefreshLabels;
            if (_canvasObj != null) Destroy(_canvasObj);
        }

        public void SetLobbyModePanelFocused(bool focused)
        {
            if (_isMainMenu) return;
            if (IsLobbyModePanelFocused == focused) return;
            IsLobbyModePanelFocused = focused;
            if (!focused)
                LastLobbyModeClosedFrame = Time.frameCount;
            else
            {
                LastLobbyModeOpenedFrame = Time.frameCount;
                _lobbyFocusedControl = Mathf.Clamp(_lobbyFocusedControl, 0, GetLobbyControlCount() - 1);
            }
            RefreshLobbyFocusVisuals();
            PlayHoverSfx();
        }

        private int GetLobbyControlCount()
        {
            bool isTournament = GameModeConfig.IsTournamentModeEnabled;
            bool isCrownRush = !GameModeConfig.IsRandomMatchEnabled && !isTournament && GameModeConfig.CurrentMode == MatchMode.CrownRush;
            return (isCrownRush || isTournament) ? 4 : 3;
        }

        private static int GetSelectedCarouselSlotIndex()
        {
            if (GameModeConfig.IsTournamentModeEnabled) return TournamentCardSlotIndex;
            if (GameModeConfig.IsRandomMatchEnabled) return RandomCardSlotIndex;
            if (GameModeConfig.CurrentMode == MatchMode.Scrap) return ScrapCardSlotIndex;
            return GameModeConfig.CurrentMode == MatchMode.HotPotato ? 0 : (int)GameModeConfig.CurrentMode;
        }

        private void UpdateLobbyModeGamepadNavigation()
        {
            if (_panelRoot == null || !_panelRoot.activeInHierarchy)
            {
                if (IsLobbyModePanelFocused) IsLobbyModePanelFocused = false;
                return;
            }

            if (MotorBrawl.Online.OnlineMenuUI.IsAnyModalOpen
                || MotorBrawl.Cosmetics.HatPickerLobbyUI.IsAnyGalleryOpen
                || MotorBrawl.Engagement.ProgressionHubUI.IsAnyModalOpen)
            {
                if (IsLobbyModePanelFocused)
                {
                    IsLobbyModePanelFocused = false;
                    RefreshLobbyFocusVisuals();
                }
                return;
            }

            // F-150 / F-270: Pressing SELECT/View/Back, LB, RB, or Tab focuses the Lobby top Mode/Map/AI bar!
            // Also debounce toggle (0.22s) so duplicate events can NEVER open and immediately close the top bar.
            var kbNow = UnityEngine.InputSystem.Keyboard.current;
            bool toggleSelect = Input.GetKeyDown(KeyCode.Tab) || (kbNow != null && kbNow.tabKey.wasPressedThisFrame);
            bool padLeft = false, padRight = false, padUp = false, padDown = false;
            bool padAccept = false, padBack = false, padStart = false, padLb = false, padRb = false;
            bool stickLeftHeld = false, stickRightHeld = false, stickUpHeld = false, stickDownHeld = false;

            var pads = UnityEngine.InputSystem.Gamepad.all;
            for (int i = 0; i < pads.Count; i++)
            {
                var g = pads[i];
                if (g == null) continue;
                if (g.selectButton.wasPressedThisFrame) toggleSelect = true;
                if (g.dpad.left.wasPressedThisFrame) padLeft = true;
                if (g.dpad.right.wasPressedThisFrame) padRight = true;
                if (g.dpad.up.wasPressedThisFrame) padUp = true;
                if (g.dpad.down.wasPressedThisFrame) padDown = true;
                if (g.buttonSouth.wasPressedThisFrame) padAccept = true;
                if (g.buttonEast.wasPressedThisFrame) padBack = true;
                if (g.startButton.wasPressedThisFrame) padStart = true;
                if (g.leftShoulder.wasPressedThisFrame) padLb = true;
                if (g.rightShoulder.wasPressedThisFrame) padRb = true;
                Vector2 ls = g.leftStick.ReadValue();
                // F-243: Stick hysteresis (engage at 0.62, release below 0.30) prevents bouncy analog double-taps!
                if (ls.x < (_lobbyPrevStickLeft ? -0.30f : -0.62f)) stickLeftHeld = true;
                if (ls.x > (_lobbyPrevStickRight ? 0.30f : 0.62f)) stickRightHeld = true;
                if (ls.y > (_lobbyPrevStickUp ? 0.30f : 0.62f)) stickUpHeld = true;
                if (ls.y < (_lobbyPrevStickDown ? -0.30f : -0.62f)) stickDownHeld = true;
            }

            bool stickLeftPressed = stickLeftHeld && !_lobbyPrevStickLeft;
            bool stickRightPressed = stickRightHeld && !_lobbyPrevStickRight;
            bool stickUpPressed = stickUpHeld && !_lobbyPrevStickUp;
            bool stickDownPressed = stickDownHeld && !_lobbyPrevStickDown;
            _lobbyPrevStickLeft = stickLeftHeld;
            _lobbyPrevStickRight = stickRightHeld;
            _lobbyPrevStickUp = stickUpHeld;
            _lobbyPrevStickDown = stickDownHeld;

            if (toggleSelect)
            {
                if (Time.unscaledTime - _lobbyLastToggleTime >= 0.22f)
                {
                    _lobbyLastToggleTime = Time.unscaledTime;
                    SetLobbyModePanelFocused(!IsLobbyModePanelFocused);
                }
                return;
            }

            if (!IsLobbyModePanelFocused)
            {
                // F-270: Make top Mode Bar effortlessly reachable on ANY gamepad via LB / RB (works even when
                // Select/Share is intercepted by OS/Steam!) or Up when 0 players are joined yet!
                if (!DoneButtonManager.IsLaunchingMatchStatic && Time.unscaledTime - _lobbyLastToggleTime >= 0.22f)
                {
                    bool openViaShoulder = padLb || padRb;
                    bool openViaUpEmpty = false;
                    if (padUp || stickUpPressed)
                    {
                        InactiveScreensManager ism = FindObjectOfType<InactiveScreensManager>();
                        if (ism != null && ism.PlayersInited == 0)
                            openViaUpEmpty = true;
                    }
                    if (openViaShoulder || openViaUpEmpty)
                    {
                        _lobbyLastToggleTime = Time.unscaledTime;
                        _lobbyLastActionTime = Time.unscaledTime;
                        SetLobbyModePanelFocused(true);
                    }
                }
                return;
            }

            // Never consume the exact opening frame's button press as an immediate cycle or close
            if (Time.frameCount <= LastLobbyModeOpenedFrame) return;

            bool kbBack = Input.GetKeyDown(KeyCode.Escape) || (kbNow != null && kbNow.escapeKey.wasPressedThisFrame);
            bool navDown = padDown || stickDownPressed || Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S);
            if (padBack || padStart || kbBack || navDown)
            {
                _lobbyLastToggleTime = Time.unscaledTime;
                SetLobbyModePanelFocused(false);
                PlayClickSfx(0.7f);
                return;
            }

            int controlCount = GetLobbyControlCount();
            _lobbyFocusedControl = Mathf.Clamp(_lobbyFocusedControl, 0, controlCount - 1);

            bool navLeft = padLeft || stickLeftPressed || Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A);
            bool navRight = padRight || stickRightPressed || Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D);
            bool navUp = padUp || stickUpPressed || Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W);
            bool accept = padAccept || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space);

            if (Time.unscaledTime - _lobbyLastActionTime < 0.16f)
                return;

            if (navLeft)
            {
                _lobbyLastActionTime = Time.unscaledTime;
                _lobbyFocusedControl = (_lobbyFocusedControl - 1 + controlCount) % controlCount;
                PlayHoverSfx();
                RefreshLobbyFocusVisuals();
            }
            else if (navRight)
            {
                _lobbyLastActionTime = Time.unscaledTime;
                _lobbyFocusedControl = (_lobbyFocusedControl + 1) % controlCount;
                PlayHoverSfx();
                RefreshLobbyFocusVisuals();
            }
            else if (accept || navUp || padLb || padRb)
            {
                _lobbyLastActionTime = Time.unscaledTime;
                ClearLobbyEventSystemSelection();
                int dir = padLb ? -1 : 1;
                switch (_lobbyFocusedControl)
                {
                    case 0:
                        GameModeConfig.CycleMultiplayerModeSelection(dir);
                        PlayClickSfx();
                        break;
                    case 1:
                        OnToggleMapTypeClicked();
                        break;
                    case 2:
                        GameModeConfig.CycleEffectiveAiPlayerCount(dir);
                        PlayClickSfx();
                        break;
                    case 3:
                        if (GameModeConfig.IsTournamentModeEnabled)
                            OnCycleTournamentRoundsClicked();
                        else
                            OnCycleCrownTargetClicked();
                        break;
                }
                _lobbyFocusedControl = Mathf.Clamp(_lobbyFocusedControl, 0, GetLobbyControlCount() - 1);
                RefreshLobbyFocusVisuals();
            }
        }

        private void RefreshLobbyFocusVisuals()
        {
            if (_isMainMenu) return;
            bool focused = IsLobbyModePanelFocused;

            if (_panelBg != null)
            {
                Transform pb = _panelBg.transform.Find("MB_ComicBorder");
                Image pbImg = pb != null ? pb.GetComponent<Image>() : null;
                if (pbImg != null)
                    pbImg.color = focused ? CartoonUITheme.SunGold : CartoonUITheme.InkNavy;
            }
            if (_panelRect != null)
                _panelRect.localScale = focused ? Vector3.one * 1.035f : Vector3.one;

            if (_lobbyModeTagBg != null && _lobbyModeTagText != null)
            {
                _lobbyModeTagBg.color = focused ? CartoonUITheme.SunGold : CartoonUITheme.NavyPanel;
                _lobbyModeTagText.color = focused ? CartoonUITheme.InkNavy : CartoonUITheme.SunGold;
                _lobbyModeTagText.text = focused
                    ? LocalizationManager.Get("lobby.topbar.focused_hint", "< > MOVE  |  A CHANGE  |  B / DOWN DONE")
                    : LocalizationManager.Get("lobby.topbar.idle_hint", "LB / RB / SELECT  -  MODE  |  MAP  |  AI");
            }

            Image fourthCtrl = GameModeConfig.IsTournamentModeEnabled ? _lobbyTournamentRoundsBg : _lobbyGoalButtonBg;
            Image[] controls = { _modeButtonBg, _lobbyMapButtonBg, _lobbyAiButtonBg, fourthCtrl };
            for (int i = 0; i < controls.Length; i++)
            {
                if (controls[i] == null) continue;
                bool isSel = focused && (_lobbyFocusedControl == i);
                controls[i].transform.localScale = isSel ? Vector3.one * 1.08f : Vector3.one;
                Transform b = controls[i].transform.Find("MB_ComicBorder");
                Image bImg = b != null ? b.GetComponent<Image>() : null;
                if (bImg != null)
                {
                    if (isSel)
                    {
                        Color face = controls[i].color;
                        bool yellowFace = face.r > 0.85f && face.g > 0.65f && face.b < 0.35f;
                        bImg.color = yellowFace ? Color.white : CartoonUITheme.SunGold;
                    }
                    else
                    {
                        bImg.color = CartoonUITheme.InkNavy;
                    }
                }
            }
        }

        private void Update()
        {
            if (!_isMainMenu)
            {
                UpdateLobbyModeGamepadNavigation();
                return;
            }
            if (_modalBackdrop == null || !_modalBackdrop.activeSelf) return;

            // F-091: Smooth fade-out animation when closing Mode Selection modal
            if (_modalFadingOut)
            {
                _modalFadeOutTimer += Time.unscaledDeltaTime;
                float ft = Mathf.Clamp01(_modalFadeOutTimer / 0.16f);
                float ease = ft * ft;
                if (_modalBackdropCg != null) _modalBackdropCg.alpha = 1f - ease;
                if (_modalPanelRect != null)
                {
                    float s = Mathf.Lerp(1f, 0.92f, ease);
                    _modalPanelRect.localScale = new Vector3(s, s, 1f);
                }
                if (ft >= 1f)
                {
                    _modalFadingOut = false;
                    _modalBackdrop.SetActive(false);
                }
                return;
            }

            // Smooth spring pop-in + fade-in animation when modal opens
            if (_openAnimTimer < 1f && _modalPanelRect != null)
            {
                _openAnimTimer = Mathf.Min(1f, _openAnimTimer + Time.unscaledDeltaTime * 5.6f);
                float t = _openAnimTimer;
                float ease = 1f - Mathf.Pow(1f - t, 3f);
                float overshoot = 1f + Mathf.Sin(t * Mathf.PI) * 0.040f * (1f - t * 0.5f);
                float scale = Mathf.Lerp(0.90f, 1f, ease) * overshoot;
                _modalPanelRect.localScale = new Vector3(scale, scale, 1f);
                if (_modalBackdropCg != null) _modalBackdropCg.alpha = ease;
            }
            else if (_modalBackdropCg != null && _modalBackdropCg.alpha < 1f)
            {
                _modalBackdropCg.alpha = 1f;
            }

            // F-125: Smooth single-card carousel slide + gentle pop for the active card ONLY
            if (_modeCardRects != null)
            {
                int selectedIdx = GetSelectedCarouselSlotIndex();
                float dtLerp = Mathf.Clamp01(Time.unscaledDeltaTime * 16f);
                _cardSlideOffsetX = Mathf.Lerp(_cardSlideOffsetX, 0f, dtLerp);

                for (int i = 0; i < _modeCardRects.Length; i++)
                {
                    if (_modeCardRects[i] == null) continue;
                    bool isSel = (i == selectedIdx);
                    if (isSel)
                    {
                        float cur = _modeCardRects[i].localScale.x;
                        float next = Mathf.Lerp(cur, 1.0f, dtLerp);
                        _modeCardRects[i].localScale = new Vector3(next, next, 1f);
                        _modeCardRects[i].anchoredPosition = new Vector2(_cardSlideOffsetX, -10f);
                    }
                    else
                    {
                        _modeCardRects[i].localScale = Vector3.one * 0.94f;
                        _modeCardRects[i].anchoredPosition = new Vector2(0f, -10f);
                    }
                }
            }

            // Prevent the same Accept frame that pressed Play from immediately confirming the modal!
            if (Time.frameCount <= _openedFrame) return;

            if (_globalInputs == null && _mainMenuInputs != null)
                _globalInputs = _mainMenuInputs.GetComponent<GlobalMenuInputs>();

            // F-161 / F-236: Unified single rising-edge input detection across Keyboard, ALL Gamepads, and GlobalMenuInputs!
            ReadModalHeldInputs(
                out bool rightHeld, out bool leftHeld, out bool upHeld, out bool downHeld,
                out bool acceptHeld, out bool declineHeld, out bool mapToggleHeld, out bool infoHeld, out bool aiCycleHeld);

            bool rightPressed = rightHeld && !_modalPrevRightHeld;
            bool leftPressed = leftHeld && !_modalPrevLeftHeld;
            bool upPressed = upHeld && !_modalPrevUpHeld;
            bool downPressed = downHeld && !_modalPrevDownHeld;
            bool acceptPressed = acceptHeld && !_modalPrevAcceptHeld;
            bool declinePressed = declineHeld && !_modalPrevDeclineHeld;
            bool mapTogglePressed = mapToggleHeld && !_modalPrevMapToggleHeld;
            bool infoPressed = infoHeld && !_modalPrevInfoHeld;
            bool aiCyclePressed = aiCycleHeld && !_modalPrevAiCycleHeld;

            _modalPrevRightHeld = rightHeld;
            _modalPrevLeftHeld = leftHeld;
            _modalPrevUpHeld = upHeld;
            _modalPrevDownHeld = downHeld;
            _modalPrevAcceptHeld = acceptHeld;
            _modalPrevDeclineHeld = declineHeld;
            _modalPrevMapToggleHeld = mapToggleHeld;
            _modalPrevInfoHeld = infoHeld;
            _modalPrevAiCycleHeld = aiCycleHeld;

            // F-156: Separate "?" Info Popup toggle (I key or Gamepad Y/Triangle button)
            if (_modeInfoModal != null && _modeInfoModal.activeSelf)
            {
                if (infoPressed || declinePressed || acceptPressed)
                    CloseModeInfoModal();
                return;
            }
            if (infoPressed)
            {
                OpenModeInfoModal();
                return;
            }

            if (mapTogglePressed)
            {
                OnToggleMapTypeClicked();
            }

            if (aiCyclePressed)
            {
                OnCycleAiCountClicked();
            }

            if (rightPressed && (Time.unscaledTime - _lastInputSwitchTime) >= 0.14f)
            {
                _lastInputSwitchTime = Time.unscaledTime;
                OnCycleModeCarousel(1);
            }
            else if (leftPressed && (Time.unscaledTime - _lastInputSwitchTime) >= 0.14f)
            {
                _lastInputSwitchTime = Time.unscaledTime;
                OnCycleModeCarousel(-1);
            }
            else if (upPressed)
            {
                if (GameModeConfig.IsTournamentModeEnabled)
                {
                    OnCycleTournamentCupClicked();
                }
                else if (GameModeConfig.IsRandomMatchEnabled)
                {
                    OnCycleAiCountClicked();
                }
                else
                {
                    if (GameModeConfig.IsHotPotato) OnToggleRuleClicked();
                    else if (GameModeConfig.IsCrownRush) OnCycleCrownTargetClicked();
                    else if (GameModeConfig.IsRaceMode) OnToggleRaceMapClicked();
                    else if (GameModeConfig.IsScrapMode) OnCycleScrapDifficultyClicked();
                    else OnToggleMapTypeClicked();
                }
            }
            else if (downPressed)
            {
                if (GameModeConfig.IsTournamentModeEnabled)
                {
                    OnCycleTournamentRoundsClicked();
                }
                else if (GameModeConfig.IsRandomMatchEnabled)
                {
                    OnCycleAiCountClicked();
                }
                else
                {
                    if (GameModeConfig.IsHotPotato) OnCycleTimerClicked();
                    else if (GameModeConfig.IsCrownRush) OnCycleCrownTargetClicked();
                    else if (GameModeConfig.IsRaceMode) OnToggleRaceMapClicked();
                    else if (GameModeConfig.IsScrapMode) OnCycleAiCountClicked();
                    else OnCycleAiCountClicked();
                }
            }
            else if (acceptPressed)
            {
                ConfirmModeAndPlay();
            }
            else if (declinePressed)
            {
                CloseModeMenu();
            }
        }

        private void ReadModalHeldInputs(
            out bool rightHeld, out bool leftHeld, out bool upHeld, out bool downHeld,
            out bool acceptHeld, out bool declineHeld, out bool mapToggleHeld, out bool infoHeld, out bool aiCycleHeld)
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            var pads = UnityEngine.InputSystem.Gamepad.all;

            rightHeld = Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D)
                || (kb != null && (kb.rightArrowKey.isPressed || kb.dKey.isPressed))
                || (_globalInputs != null && _globalInputs.Right);
            leftHeld = Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A)
                || (kb != null && (kb.leftArrowKey.isPressed || kb.aKey.isPressed))
                || (_globalInputs != null && _globalInputs.Left);
            upHeld = Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W)
                || (kb != null && (kb.upArrowKey.isPressed || kb.wKey.isPressed))
                || (_globalInputs != null && _globalInputs.Up);
            downHeld = Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.S)
                || (kb != null && (kb.downArrowKey.isPressed || kb.sKey.isPressed))
                || (_globalInputs != null && _globalInputs.Down);
            acceptHeld = Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.KeypadEnter) || Input.GetKey(KeyCode.Space)
                || (kb != null && (kb.enterKey.isPressed || kb.numpadEnterKey.isPressed || kb.spaceKey.isPressed))
                || (_globalInputs != null && _globalInputs.Accept);
            declineHeld = Input.GetKey(KeyCode.Escape)
                || (kb != null && kb.escapeKey.isPressed)
                || (_globalInputs != null && (_globalInputs.Decline || _globalInputs.EscapeBttn));
            mapToggleHeld = Input.GetKey(KeyCode.Tab)
                || (kb != null && kb.tabKey.isPressed);
            infoHeld = Input.GetKey(KeyCode.I)
                || (kb != null && kb.iKey.isPressed);
            aiCycleHeld = Input.GetKey(KeyCode.B)
                || (kb != null && kb.bKey.isPressed);

            for (int i = 0; i < pads.Count; i++)
            {
                var g = pads[i];
                if (g == null) continue;
                Vector2 ls = g.leftStick.ReadValue();
                if (g.dpad.right.isPressed || ls.x > 0.55f) rightHeld = true;
                if (g.dpad.left.isPressed || ls.x < -0.55f) leftHeld = true;
                if (g.dpad.up.isPressed || ls.y > 0.55f) upHeld = true;
                if (g.dpad.down.isPressed || ls.y < -0.55f) downHeld = true;
                if (g.buttonSouth.isPressed) acceptHeld = true;
                if (g.buttonEast.isPressed) declineHeld = true;
                if (g.leftShoulder.isPressed || g.rightShoulder.isPressed) mapToggleHeld = true;
                if (g.buttonNorth.isPressed) infoHeld = true;
                if (g.buttonWest.isPressed) aiCycleHeld = true;
            }
        }

        private static void DisableEventSystemNavigation(GameObject root)
        {
            if (root == null) return;
            Selectable[] selectables = root.GetComponentsInChildren<Selectable>(true);
            for (int i = 0; i < selectables.Length; i++)
            {
                if (selectables[i] == null) continue;
                Navigation nav = selectables[i].navigation;
                nav.mode = Navigation.Mode.None;
                selectables[i].navigation = nav;
            }
        }

        public void OnCycleModeCarousel(int direction)
        {
            if (Time.frameCount == _lastSwitchFrame) return;
            _lastSwitchFrame = Time.frameCount;
            if (UnityEngine.EventSystems.EventSystem.current != null)
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
            int step = direction >= 0 ? 1 : -1;
            _cardSlideOffsetX = step > 0 ? 58f : -58f;
            GameModeConfig.CycleMultiplayerModeSelection(step);
            if (_modeCardRects != null)
            {
                int selectedIdx = GetSelectedCarouselSlotIndex();
                if (selectedIdx >= 0 && selectedIdx < _modeCardRects.Length && _modeCardRects[selectedIdx] != null)
                    _modeCardRects[selectedIdx].localScale = Vector3.one * 0.94f;
            }
            PlayHoverSfx();
        }

        public void OpenModeMenu(MenuFunctions menuFunctions = null, MainMenuManageInputs mainMenuInputs = null)
        {
            if (!_isMainMenu || _modalBackdrop == null) return;
            if (menuFunctions != null) _menuFunctions = menuFunctions;
            if (mainMenuInputs != null) _mainMenuInputs = mainMenuInputs;
            if (_mainMenuInputs != null && _globalInputs == null)
                _globalInputs = _mainMenuInputs.GetComponent<GlobalMenuInputs>();
            if (_mainMenuInputs != null)
                _mainMenuInputs.menuState = MainMenuManageInputs.MenuState.GAMEMODE;

            _openedFrame = Time.frameCount;
            _openAnimTimer = 0f;
            _modalFadingOut = false;
            _modalFadeOutTimer = 0f;
            if (_modeInfoModal != null) _modeInfoModal.SetActive(false);
            if (_modalBackdropCg != null) _modalBackdropCg.alpha = 0f;
            if (_modalPanelRect != null) _modalPanelRect.localScale = Vector3.one * 0.90f;
            _modalBackdrop.SetActive(true);
            // F-161: Snapshot live held states on open and clear EventSystem selection so opening Accept never double-fires!
            ReadModalHeldInputs(
                out _modalPrevRightHeld, out _modalPrevLeftHeld, out _modalPrevUpHeld, out _modalPrevDownHeld,
                out _modalPrevAcceptHeld, out _modalPrevDeclineHeld, out _modalPrevMapToggleHeld, out _modalPrevInfoHeld, out _modalPrevAiCycleHeld);
            _modalPrevAcceptHeld = true;
            if (UnityEngine.EventSystems.EventSystem.current != null)
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
            RefreshLabels();
        }

        public void OpenModeInfoModal()
        {
            if (!_isMainMenu || _modeInfoModal == null) return;
            UpdateModeInfoContent();
            _modeInfoModal.SetActive(true);
            _modeInfoModal.transform.SetAsLastSibling();
            PlayClickSfx();
        }

        public void CloseModeInfoModal()
        {
            if (_modeInfoModal == null) return;
            _modeInfoModal.SetActive(false);
            PlayClickSfx(0.75f);
        }

        private void UpdateModeInfoContent()
        {
            if (_modeInfoTitleText == null || _modeInfoBodyText == null) return;
            bool isTournament = GameModeConfig.IsTournamentModeEnabled;
            bool isRandom = !isTournament && GameModeConfig.IsRandomMatchEnabled;
            MatchMode mode = GameModeConfig.CurrentMode;

            string titleKey;
            string[] ruleKeys;
            Color accent;
            if (isTournament)
            {
                titleKey = "TOURNAMENT";
                accent = TournamentAccentGold;
                ruleKeys = new[]
                {
                    "- Multi-round Grand Prix across Road, Derby, Toilet, Crown & Race!",
                    "- Mario Kart points every round: 1st +10, 2nd +6, 3rd +3, 4th +1!",
                    "- Final 3D Podium: 1st wins the Golden Cup, 4th stands off the podium!"
                };
            }
            else if (isRandom)
            {
                titleKey = "RANDOM";
                accent = RandomAccentMagenta;
                ruleKeys = new[]
                {
                    "- Random mode & map every round!",
                    "- Includes every circuit & arena!"
                };
            }
            else if (mode == MatchMode.CrownRush)
            {
                titleKey = "CROWN RUSH";
                accent = CartoonUITheme.RoyalPurple;
                ruleKeys = new[]
                {
                    "- Grab and hold the Golden Crown!",
                    "- Ram rivals to steal it and score!"
                };
            }
            else if (mode == MatchMode.Scrap)
            {
                titleKey = "SCRAP";
                accent = ScrapAccentRust;
                ruleKeys = new[]
                {
                    "- Team up with 1-4 players to defend the central Reactor against waves!",
                    "- Ram enemies, use all items co-op (no friendly fire), and collect shared Scrap!",
                    "- Drive near downed teammates for 2s to rescue them and hold Drift for Turbo!"
                };
            }
            else if (mode == MatchMode.RaceMode)
            {
                titleKey = "RACE MODE";
                accent = CartoonUITheme.Emerald;
                ruleKeys = new[]
                {
                    "- Finish 3 laps first to win!",
                    "- Or KO every rival on track!"
                };
            }
            else
            {
                titleKey = "DEATHMATCH";
                accent = CartoonUITheme.ArcadeBlue;
                ruleKeys = new[]
                {
                    "- 3 lives per racer.",
                    "- Grab items and smash rivals off!"
                };
            }

            if (_modeInfoHeaderBg != null) _modeInfoHeaderBg.color = accent;
            string infoPrefix = LocalizationManager.TranslateText("MODE INFO");
            _modeInfoTitleText.text = $"{infoPrefix}: {LocalizationManager.TranslateText(titleKey)}";

            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int i = 0; i < ruleKeys.Length; i++)
            {
                if (i > 0) sb.Append("\n\n");
                sb.Append(LocalizationManager.TranslateText(ruleKeys[i]));
            }
            _modeInfoBodyText.text = sb.ToString();
        }

        public void CloseModeMenu()
        {
            if (!_isMainMenu || _modalBackdrop == null) return;
            LastModeMenuClosedFrame = Time.frameCount;
            _modalFadingOut = true;
            _modalFadeOutTimer = 0f;
            PlayClickSfx(0.7f);

            if (_globalInputs != null)
                _globalInputs.ConsumePressedEdges(1);

            if (_mainMenuInputs == null)
                _mainMenuInputs = FindObjectOfType<MainMenuManageInputs>();

            if (_mainMenuInputs != null)
            {
                _mainMenuInputs.menuState = MainMenuManageInputs.MenuState.MAIN;
                if (_mainMenuInputs.mainButtons != null && _mainMenuInputs.mainButtons.Length > 0 && _mainMenuInputs.mainButtons[0] != null)
                {
                    _mainMenuInputs.mainIdx = 0;
                    _mainMenuInputs.SelectCurrentMainButton();
                }
            }
        }

        public void ConfirmModeAndPlay()
        {
            if (!_isMainMenu) return;
            CampaignSession.ExitCampaign(openCampaignModalNext: false);
            PlayClickSfx();
            if (_modalBackdrop != null) _modalBackdrop.SetActive(false);

            if (_menuFunctions == null)
                _menuFunctions = FindObjectOfType<MenuFunctions>();

            if (_menuFunctions != null)
            {
                _menuFunctions.LaunchSelectedModeToLobby();
            }
            else
            {
                GameObject sm = GameObject.FindGameObjectWithTag("SceneManager");
                if (sm != null)
                    sm.GetComponent<LoadSceneManager>()?.ChangeScene("Current Building Scene");
                else
                    SceneManager.LoadScene("Current Building Scene");
            }
        }

        public void SelectMode(MatchMode mode)
        {
            bool alreadySelected = !GameModeConfig.IsRandomMatchEnabled && !GameModeConfig.IsTournamentModeEnabled && GameModeConfig.CurrentMode == mode;
            GameModeConfig.SelectExplicitMode(mode);
            if (alreadySelected) PlayClickSfx();
            else PlayHoverSfx();
        }

        public void SelectRandomMode()
        {
            bool alreadySelected = GameModeConfig.IsRandomMatchEnabled;
            GameModeConfig.SelectRandomMatchMode();
            if (alreadySelected) PlayClickSfx();
            else PlayHoverSfx();
        }

        public void SelectTournamentMode()
        {
            bool alreadySelected = GameModeConfig.IsTournamentModeEnabled;
            GameModeConfig.SelectTournamentMode();
            if (alreadySelected) PlayClickSfx();
            else PlayHoverSfx();
        }

        public void OnCycleTournamentRoundsClicked()
        {
            GameModeConfig.CycleTournamentRoundCount(1);
            PlayClickSfx();
        }

        public void OnCycleTournamentCupClicked()
        {
            GameModeConfig.CycleTournamentCupPreset(1);
            PlayClickSfx();
        }

        private void BuildUI()
        {
            _canvasObj = new GameObject("GameModeSelectorCanvas");
            Canvas canvas = _canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 22;

            CanvasScaler scaler = _canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _canvasObj.AddComponent<GraphicRaycaster>();

            if (_isMainMenu)
                BuildMainMenuModal();
            else
                BuildLobbyHeaderRibbon();
        }

        private void BuildMainMenuModal()
        {
            // Full-screen dark vignette backdrop (hidden until player presses Play!)
            _modalBackdrop = new GameObject("GameModeMenuModal");
            _modalBackdrop.transform.SetParent(_canvasObj.transform, false);
            RectTransform bdRt = _modalBackdrop.AddComponent<RectTransform>();
            bdRt.anchorMin = Vector2.zero;
            bdRt.anchorMax = Vector2.one;
            bdRt.offsetMin = Vector2.zero;
            bdRt.offsetMax = Vector2.zero;
            _modalBackdropCg = _modalBackdrop.AddComponent<CanvasGroup>();
            Image bdImg = _modalBackdrop.AddComponent<Image>();
            bdImg.color = new Color(0.035f, 0.050f, 0.115f, 0.80f);

            // Centered Showcase Window (F-125: Sleek uncluttered 1220x748 single-card carousel frame!)
            GameObject window = new GameObject("GameModeShowcasePanel");
            window.transform.SetParent(_modalBackdrop.transform, false);
            _modalPanelRect = window.AddComponent<RectTransform>();
            _modalPanelRect.anchorMin = new Vector2(0.5f, 0.5f);
            _modalPanelRect.anchorMax = new Vector2(0.5f, 0.5f);
            _modalPanelRect.pivot = new Vector2(0.5f, 0.5f);
            _modalPanelRect.anchoredPosition = new Vector2(0f, -6f);
            _modalPanelRect.sizeDelta = new Vector2(1220f, 748f);

            Image winBg = window.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(winBg, CartoonUITheme.NavyPanel, pill: false, shadowOffsetY: -12f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);

            // Floating Top Header Ribbon
            GameObject headerBadge = new GameObject("ModeMenuHeaderBadge");
            headerBadge.transform.SetParent(window.transform, false);
            RectTransform hbRt = headerBadge.AddComponent<RectTransform>();
            hbRt.anchorMin = new Vector2(0.5f, 1f);
            hbRt.anchorMax = new Vector2(0.5f, 1f);
            hbRt.pivot = new Vector2(0.5f, 0.5f);
            hbRt.anchoredPosition = new Vector2(0f, 4f);
            hbRt.sizeDelta = new Vector2(500f, 62f);
            Image hbImg = headerBadge.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(hbImg, CartoonUITheme.SunGold, pill: true, shadowOffsetY: -5f, addInkBorder: true);
            TextMeshProUGUI modalTitleTxt = CartoonUITheme.CreateComicText("Title", headerBadge.transform,
                Vector2.zero, Vector2.one, new Vector2(18f, 0f), new Vector2(-18f, 0f),
                "SELECT GAME MODE", 30f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center, true, false);
            modalTitleTxt.enableWordWrapping = false;
            modalTitleTxt.enableAutoSizing = true;
            modalTitleTxt.fontSizeMin = 20f;
            modalTitleTxt.fontSizeMax = 30f;

            // F-249: Crisp AI Bots pill tucked cleanly in the upper-right header flanking SELECT GAME MODE (109px clear!)
            CartoonUITheme.CreateComicButton(
                "AiBotCountButton", window.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
                new Vector2(462f, 4f), new Vector2(206f, 44f),
                CartoonUITheme.SunGold, "AI BOTS: 3", 15.5f, CartoonUITheme.InkNavy,
                OnCycleAiCountClicked, out _modalAiCountBg, out _modalAiCountText, pill: true, shadowY: -4f);

            // F-252 / F-253: Symmetrical 7 + 7 Map Grid (156px pills across 1140px — fits ALL 13 Arenas + Random Map cleanly!)
            CartoonUITheme.CreateComicButton(
                "MapRoadModeButton", window.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(-492f, -50f), new Vector2(156f, 36f),
                CartoonUITheme.ArcadeBlue, "ROAD MODE", 12.5f, Color.white,
                () => SelectMapType(ArenaMapType.Road), out _modalRoadMapBg, out _modalRoadMapText, pill: true, shadowY: -3f);

            CartoonUITheme.CreateComicButton(
                "MapDerbyArenaButton", window.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(-328f, -50f), new Vector2(156f, 36f),
                CartoonUITheme.NavyPanelMid, "DERBY ARENA", 12.5f, CartoonUITheme.SoftSlate,
                () => SelectMapType(ArenaMapType.DerbyArena), out _modalDerbyMapBg, out _modalDerbyMapText, pill: true, shadowY: -3f);

            CartoonUITheme.CreateComicButton(
                "MapToiletArenaButton", window.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(-164f, -50f), new Vector2(156f, 36f),
                CartoonUITheme.NavyPanelMid, "TOILET ARENA", 12.5f, CartoonUITheme.SoftSlate,
                () => SelectMapType(ArenaMapType.ToiletArena), out _modalToiletMapBg, out _modalToiletMapText, pill: true, shadowY: -3f);

            CartoonUITheme.CreateComicButton(
                "MapFallingPlatformsButton", window.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -50f), new Vector2(156f, 36f),
                CartoonUITheme.NavyPanelMid, "FALLING PLATFORMS", 12.5f, CartoonUITheme.SoftSlate,
                () => SelectMapType(ArenaMapType.FallingPlatforms), out _modalFallingMapBg, out _modalFallingMapText, pill: true, shadowY: -3f);

            CartoonUITheme.CreateComicButton(
                "MapVolcanoArenaButton", window.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(164f, -50f), new Vector2(156f, 36f),
                CartoonUITheme.NavyPanelMid, "VOLCANO CRATER", 12.5f, CartoonUITheme.SoftSlate,
                () => SelectMapType(ArenaMapType.VolcanoArena), out _modalVolcanoMapBg, out _modalVolcanoMapText, pill: true, shadowY: -3f);

            CartoonUITheme.CreateComicButton(
                "MapIceArenaButton", window.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(328f, -50f), new Vector2(156f, 36f),
                CartoonUITheme.NavyPanelMid, "ICE GLACIER", 12.5f, CartoonUITheme.SoftSlate,
                () => SelectMapType(ArenaMapType.IceArena), out _modalIceMapBg, out _modalIceMapText, pill: true, shadowY: -3f);

            CartoonUITheme.CreateComicButton(
                "MapSoccerArenaButton", window.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(492f, -50f), new Vector2(156f, 36f),
                CartoonUITheme.NavyPanelMid, "SOCCER STADIUM", 12.5f, CartoonUITheme.SoftSlate,
                () => SelectMapType(ArenaMapType.SoccerArena), out _modalSoccerMapBg, out _modalSoccerMapText, pill: true, shadowY: -3f);

            // Row 2: Rooftop, Pirate, Creative Arena, Frying Pan, Pool Table, Nuke Desk + Random Map (7 clean 156px pills!)
            _modalMapRow2Group = new GameObject("MapRow2Group", typeof(RectTransform));
            _modalMapRow2Group.transform.SetParent(window.transform, false);
            RectTransform row2Rt = _modalMapRow2Group.GetComponent<RectTransform>();
            row2Rt.anchorMin = new Vector2(0.5f, 1f);
            row2Rt.anchorMax = new Vector2(0.5f, 1f);
            row2Rt.pivot = new Vector2(0.5f, 1f);
            row2Rt.anchoredPosition = new Vector2(0f, -94f);
            row2Rt.sizeDelta = new Vector2(1152f, 38f);

            CartoonUITheme.CreateComicButton(
                "MapRooftopArenaButton", _modalMapRow2Group.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-492f, 0f), new Vector2(156f, 36f),
                CartoonUITheme.NavyPanelMid, "NEON ROOFTOP", 12.5f, CartoonUITheme.SoftSlate,
                () => SelectMapType(ArenaMapType.RooftopArena), out _modalRooftopMapBg, out _modalRooftopMapText, pill: true, shadowY: -3f);

            CartoonUITheme.CreateComicButton(
                "MapPirateArenaButton", _modalMapRow2Group.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-328f, 0f), new Vector2(156f, 36f),
                CartoonUITheme.NavyPanelMid, "PIRATE GALLEON", 12.5f, CartoonUITheme.SoftSlate,
                () => SelectMapType(ArenaMapType.PirateArena), out _modalPirateMapBg, out _modalPirateMapText, pill: true, shadowY: -3f);

            CartoonUITheme.CreateComicButton(
                "MapBuilderArenaButton", _modalMapRow2Group.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-164f, 0f), new Vector2(156f, 36f),
                CartoonUITheme.NavyPanelMid, "CREATIVE ARENA", 12.5f, CartoonUITheme.SoftSlate,
                () => SelectMapType(ArenaMapType.BuilderArena), out _modalBuilderMapBg, out _modalBuilderMapText, pill: true, shadowY: -3f);

            CartoonUITheme.CreateComicButton(
                "MapFryingPanArenaButton", _modalMapRow2Group.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 0f), new Vector2(156f, 36f),
                CartoonUITheme.NavyPanelMid, "FRYING PAN", 12.5f, CartoonUITheme.SoftSlate,
                () => SelectMapType(ArenaMapType.FryingPanArena), out _modalFryingPanMapBg, out _modalFryingPanMapText, pill: true, shadowY: -3f);

            CartoonUITheme.CreateComicButton(
                "MapPoolTableArenaButton", _modalMapRow2Group.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(164f, 0f), new Vector2(156f, 36f),
                CartoonUITheme.NavyPanelMid, "POOL TABLE", 12.5f, CartoonUITheme.SoftSlate,
                () => SelectMapType(ArenaMapType.PoolTableArena), out _modalPoolTableMapBg, out _modalPoolTableMapText, pill: true, shadowY: -3f);

            CartoonUITheme.CreateComicButton(
                "MapNukeDeskArenaButton", _modalMapRow2Group.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(328f, 0f), new Vector2(156f, 36f),
                CartoonUITheme.NavyPanelMid, "NUKE DESK", 12.5f, CartoonUITheme.SoftSlate,
                () => SelectMapType(ArenaMapType.NukeDeskArena), out _modalNukeDeskMapBg, out _modalNukeDeskMapText, pill: true, shadowY: -3f);

            CartoonUITheme.CreateComicButton(
                "MapRandomToggleButton", _modalMapRow2Group.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(492f, 0f), new Vector2(156f, 36f),
                CartoonUITheme.NavyPanelMid, "RANDOM MAP", 12.5f, CartoonUITheme.SoftSlate,
                OnTogglePerModeRandomMapClicked, out _modalMapPackBadgeBg, out _modalMapPackBadgeText, pill: true, shadowY: -3f);

            foreach (var pillTxt in new[]
            {
                _modalRoadMapText, _modalDerbyMapText, _modalToiletMapText, _modalFallingMapText, _modalAiCountText,
                _modalVolcanoMapText, _modalIceMapText, _modalSoccerMapText, _modalRooftopMapText, _modalPirateMapText,
                _modalBuilderMapText, _modalFryingPanMapText, _modalPoolTableMapText, _modalNukeDeskMapText, _modalMapPackBadgeText
            })
            {
                if (pillTxt != null)
                {
                    pillTxt.enableWordWrapping = false;
                    pillTxt.enableAutoSizing = true;
                    pillTxt.fontSizeMin = 9.5f;
                    pillTxt.fontSizeMax = 14.5f;
                }
            }

            // F-125 / F-156 / F-173 / F-187: Single-Card Centered Pure-Colored Mode Button Carousel (incl. Tournament & Scrap!)
            _modeCardRects = new RectTransform[7];
            _modeCardCanvasGroups = new CanvasGroup[7];
            _modeCardBgs = new Image[7];
            _modeCardColors = new Color[7];
            _modeCardHeaderBgs = new Image[7];
            _modeCardSelectPills = new Image[7];
            _modeCardSelectLabels = new TextMeshProUGUI[7];

            BuildDeathmatchCard(window.transform, 0f);
            BuildCrownRushCard(window.transform, 0f);
            BuildRaceModeCard(window.transform, 0f);
            BuildRandomModeCard(window.transform, 0f);
            BuildTournamentModeCard(window.transform, 0f);
            BuildScrapModeCard(window.transform, 0f);

            // F-156: Separate "?" info button next to the mode card so players can inspect full rules on demand!
            _modeInfoBtn = CartoonUITheme.CreateComicButton(
                "ModeInfoButton", window.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(452f, 138f), new Vector2(68f, 68f),
                CartoonUITheme.SunGold, "?", 42f, CartoonUITheme.InkNavy,
                OpenModeInfoModal, out _, out TextMeshProUGUI infoBtnTxt, pill: false, shadowY: -6f);
            if (infoBtnTxt != null)
            {
                infoBtnTxt.font = CartoonUITheme.GetHighResCountdownFont();
                infoBtnTxt.fontStyle = FontStyles.Normal;
            }

            // F-125: Two bold, chunky, clickable retro Left (<) & Right (>) carousel arrows flanking the single card!
            _prevArrowBtn = CartoonUITheme.CreateComicButton(
                "ModeCarouselPrevButton", window.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-452f, -10f), new Vector2(96f, 128f),
                CartoonUITheme.SunGold, "<", 56f, CartoonUITheme.InkNavy,
                () => OnCycleModeCarousel(-1), out _, out TextMeshProUGUI prevArrowTxt, pill: false, shadowY: -7f);
            if (prevArrowTxt != null)
            {
                prevArrowTxt.font = CartoonUITheme.GetHighResCountdownFont();
                prevArrowTxt.fontStyle = FontStyles.Normal;
            }

            _nextArrowBtn = CartoonUITheme.CreateComicButton(
                "ModeCarouselNextButton", window.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(452f, -10f), new Vector2(96f, 128f),
                CartoonUITheme.SunGold, ">", 56f, CartoonUITheme.InkNavy,
                () => OnCycleModeCarousel(1), out _, out TextMeshProUGUI nextArrowTxt, pill: false, shadowY: -7f);
            if (nextArrowTxt != null)
            {
                nextArrowTxt.font = CartoonUITheme.GetHighResCountdownFont();
                nextArrowTxt.fontStyle = FontStyles.Normal;
            }

            // Crisp clickable page dots (1/6 .. 6/6) directly beneath the centered mode card
            _carouselDotImages = new Image[CarouselOrder.Length];
            float dotHalf = (CarouselOrder.Length - 1) * 0.5f;
            for (int d = 0; d < CarouselOrder.Length; d++)
            {
                int slot = CarouselOrder[d];
                GameObject dotObj = new GameObject($"CarouselDot_{d}", typeof(RectTransform));
                dotObj.transform.SetParent(window.transform, false);
                RectTransform dRt = dotObj.GetComponent<RectTransform>();
                dRt.anchorMin = new Vector2(0.5f, 0f);
                dRt.anchorMax = new Vector2(0.5f, 0f);
                dRt.pivot = new Vector2(0.5f, 0.5f);
                dRt.anchoredPosition = new Vector2((d - dotHalf) * 30f - 40f, 108f);
                dRt.sizeDelta = new Vector2(20f, 20f);
                Image dImg = dotObj.AddComponent<Image>();
                CartoonUITheme.StyleComicCircle(dImg, CartoonUITheme.NavyPanelMid, shadowOffsetY: -2f, addInkBorder: true);
                Button dBtn = dotObj.AddComponent<Button>();
                dBtn.targetGraphic = dImg;
                dBtn.onClick.AddListener(() =>
                {
                    if (slot == TournamentCardSlotIndex) SelectTournamentMode();
                    else if (slot == RandomCardSlotIndex) SelectRandomMode();
                    else if (slot == ScrapCardSlotIndex) SelectMode(MatchMode.Scrap);
                    else SelectMode((MatchMode)slot);
                });
                _carouselDotImages[d] = dImg;
            }

            _carouselCounterText = CartoonUITheme.CreateComicText("CarouselCounter", window.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(68f, 94f), new Vector2(158f, 122f),
                "1 / 6", 20f, CartoonUITheme.SunGold, TextAlignmentOptions.MidlineLeft, true, false);

            // Bottom Action Bar: BACK | Controls Legend | START MATCH
            CartoonUITheme.CreateComicButton(
                "ModeMenuBackButton", window.transform,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(36f, 22f), new Vector2(200f, 58f),
                CartoonUITheme.CreamCard, "<  BACK", 23f, CartoonUITheme.InkNavy,
                CloseModeMenu, out _, out _, pill: true, shadowY: -5f);

            TextMeshProUGUI legendTxt = CartoonUITheme.CreateComicText("ControlsLegend", window.transform,
                new Vector2(0.19f, 0f), new Vector2(0.63f, 0f),
                new Vector2(0f, 24f), new Vector2(0f, 76f),
                "A/D / D-PAD: Mode  |  LB/RB: Map  |  Y / ?: Info  |  A / ENTER: Play",
                17f, CartoonUITheme.SoftSlate, TextAlignmentOptions.Center, true, false);
            legendTxt.enableWordWrapping = false;
            legendTxt.enableAutoSizing = true;
            legendTxt.fontSizeMin = 13f;
            legendTxt.fontSizeMax = 17f;

            CartoonUITheme.CreateComicButton(
                "ModeMenuPlayButton", window.transform,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-36f, 22f), new Vector2(420f, 62f),
                CartoonUITheme.Emerald, "START MATCH  >", 23f, Color.white,
                ConfirmModeAndPlay, out _, out _startMatchBtnText, pill: true, shadowY: -6f);
            if (_startMatchBtnText != null)
            {
                _startMatchBtnText.enableWordWrapping = false;
                _startMatchBtnText.enableAutoSizing = true;
                _startMatchBtnText.fontSizeMin = 17f;
                _startMatchBtnText.fontSizeMax = 23f;
            }

            Transform winBorder = window.transform.Find("MB_ComicBorder");
            if (winBorder != null) winBorder.SetAsLastSibling();
            headerBadge.transform.SetAsLastSibling();

            // F-156: Clean "?" Mode Info Overlay Popup (hidden until player presses "?" / I / Y)
            BuildModeInfoModal(_modalBackdrop.transform);

            // Hidden by default so Main Menu stays clean until player presses Play!
            _modalBackdrop.SetActive(false);
        }

        private void BuildModeInfoModal(Transform parent)
        {
            _modeInfoModal = new GameObject("ModeInfoModal");
            _modeInfoModal.transform.SetParent(parent, false);
            RectTransform bdRt = _modeInfoModal.AddComponent<RectTransform>();
            bdRt.anchorMin = Vector2.zero;
            bdRt.anchorMax = Vector2.one;
            bdRt.offsetMin = Vector2.zero;
            bdRt.offsetMax = Vector2.zero;
            Image bdImg = _modeInfoModal.AddComponent<Image>();
            bdImg.color = new Color(0.02f, 0.01f, 0.06f, 0.72f);
            Button bdClose = _modeInfoModal.AddComponent<Button>();
            bdClose.transition = Selectable.Transition.None;
            bdClose.onClick.AddListener(CloseModeInfoModal);

            GameObject card = new GameObject("ModeInfoCard");
            card.transform.SetParent(_modeInfoModal.transform, false);
            RectTransform cRt = card.AddComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.5f, 0.5f);
            cRt.anchorMax = new Vector2(0.5f, 0.5f);
            cRt.pivot = new Vector2(0.5f, 0.5f);
            cRt.sizeDelta = new Vector2(720f, 360f);
            Image cBg = card.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(cBg, CartoonUITheme.NavyPanel, pill: false, shadowOffsetY: -10f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);

            GameObject hdr = new GameObject("ModeInfoHeader");
            hdr.transform.SetParent(card.transform, false);
            RectTransform hRt = hdr.AddComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0f, 1f);
            hRt.anchorMax = new Vector2(1f, 1f);
            hRt.pivot = new Vector2(0.5f, 1f);
            hRt.anchoredPosition = new Vector2(0f, -14f);
            hRt.sizeDelta = new Vector2(-28f, 64f);
            _modeInfoHeaderBg = hdr.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(_modeInfoHeaderBg, CartoonUITheme.ArcadeBlue, pill: true, shadowOffsetY: -4f, addInkBorder: true);
            _modeInfoTitleText = CartoonUITheme.CreateComicText("Title", hdr.transform,
                Vector2.zero, Vector2.one, new Vector2(18f, 0f), new Vector2(-18f, 0f),
                "MODE INFO", 30f, Color.white, TextAlignmentOptions.Center, true, false);
            CartoonUITheme.ApplyCrispTextOutline(_modeInfoTitleText, 0.22f, CartoonUITheme.InkNavy, true, 0.04f);

            _modeInfoBodyText = CartoonUITheme.CreateComicText("Body", card.transform,
                new Vector2(0f, 0f), new Vector2(1f, 1f),
                new Vector2(44f, 92f), new Vector2(-44f, -94f),
                "", 26f, CartoonUITheme.CreamCard, TextAlignmentOptions.Center, true, false);
            _modeInfoBodyText.enableWordWrapping = true;
            _modeInfoBodyText.enableAutoSizing = true;
            _modeInfoBodyText.fontSizeMin = 18f;
            _modeInfoBodyText.fontSizeMax = 26f;

            CartoonUITheme.CreateComicButton("ModeInfoCloseButton", card.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 22f), new Vector2(220f, 54f),
                CartoonUITheme.SunGold, "GOT IT!", 24f, CartoonUITheme.InkNavy,
                CloseModeInfoModal, out _, out _, pill: true, shadowY: -5f);

            Transform cBorder = card.transform.Find("MB_ComicBorder");
            if (cBorder != null) cBorder.SetAsLastSibling();
            _modeInfoModal.SetActive(false);
            DisableEventSystemNavigation(_modalBackdrop);
        }

        private GameObject CreateBaseModeCard(
            Transform parent,
            int modeIndex,
            string objName,
            float centerX,
            Color headerColor,
            string modeTitle,
            string badgeLabel,
            Color badgeBgColor,
            Color badgeTextColor,
            string tagline,
            bool hasBottomControls)
        {
            GameObject card = new GameObject(objName);
            card.transform.SetParent(parent, false);
            RectTransform rt = card.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(centerX, -10f);
            // F-156: Pure bold colored arcade button card (no cream italic description sheet below!)
            rt.sizeDelta = new Vector2(700f, 408f);
            _modeCardRects[modeIndex] = rt;

            CanvasGroup cg = card.AddComponent<CanvasGroup>();
            _modeCardCanvasGroups[modeIndex] = cg;

            Image bg = card.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(bg, headerColor, pill: false, shadowOffsetY: -10f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);
            _modeCardBgs[modeIndex] = bg;
            _modeCardColors[modeIndex] = headerColor;
            _modeCardHeaderBgs[modeIndex] = bg;

            Button cardBtn = card.AddComponent<Button>();
            cardBtn.transition = Selectable.Transition.None;
            if (modeIndex == TournamentCardSlotIndex)
            {
                cardBtn.onClick.AddListener(SelectTournamentMode);
            }
            else if (modeIndex == RandomCardSlotIndex)
            {
                cardBtn.onClick.AddListener(SelectRandomMode);
            }
            else if (modeIndex == ScrapCardSlotIndex)
            {
                cardBtn.onClick.AddListener(() => SelectMode(MatchMode.Scrap));
            }
            else
            {
                MatchMode targetMode = (MatchMode)modeIndex;
                cardBtn.onClick.AddListener(() => SelectMode(targetMode));
            }
            CartoonUITheme.AttachButtonJuice(card, 1.03f);

            // Top category pill inside pure colored button
            GameObject badge = new GameObject("Badge");
            badge.transform.SetParent(card.transform, false);
            RectTransform bRt = badge.AddComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0.5f, 1f);
            bRt.anchorMax = new Vector2(0.5f, 1f);
            bRt.pivot = new Vector2(0.5f, 1f);
            bRt.anchoredPosition = new Vector2(0f, hasBottomControls ? -24f : -46f);
            bRt.sizeDelta = new Vector2(360f, 38f);
            Image bImg = badge.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(bImg, badgeBgColor, pill: true, shadowOffsetY: -3f, addInkBorder: true);
            TextMeshProUGUI badgeTmp = CartoonUITheme.CreateComicText("BadgeTxt", badge.transform,
                Vector2.zero, Vector2.one, new Vector2(14f, 0f), new Vector2(-14f, 0f),
                badgeLabel, 19f, badgeTextColor, TextAlignmentOptions.Center, true, false);
            badgeTmp.enableWordWrapping = false;
            badgeTmp.enableAutoSizing = true;
            badgeTmp.fontSizeMin = 13f;
            badgeTmp.fontSizeMax = 19f;

            // Bold razor-sharp Mode Title (HD Jersey10, zero glitch blur!)
            float titleTop = hasBottomControls ? -72f : -106f;
            float titleBottom = hasBottomControls ? -168f : -236f;
            TextMeshProUGUI titleTmp = CartoonUITheme.CreateComicText("ModeTitle", card.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(28f, titleBottom), new Vector2(-28f, titleTop),
                modeTitle, hasBottomControls ? 68f : 86f, (modeIndex == 2) ? CartoonUITheme.SunGold : Color.white, TextAlignmentOptions.Center, true, false);
            titleTmp.font = CartoonUITheme.GetHighResCountdownFont();
            titleTmp.fontStyle = FontStyles.Normal;
            titleTmp.enableWordWrapping = false;
            titleTmp.enableAutoSizing = true;
            titleTmp.fontSizeMin = 36f;
            titleTmp.fontSizeMax = hasBottomControls ? 68f : 86f;
            CartoonUITheme.ApplyCrispTextOutline(titleTmp, outlineWidth: 0.26f, outlineColor: CartoonUITheme.InkNavy, withUnderlayShadow: true, faceDilate: 0.04f);

            // Crisp mini-tagline pill cleanly below the title (the ONLY subtitle on the pure colored card!)
            GameObject tagObj = new GameObject("TaglinePill");
            tagObj.transform.SetParent(card.transform, false);
            RectTransform tRt = tagObj.AddComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0.5f, 1f);
            tRt.anchorMax = new Vector2(0.5f, 1f);
            tRt.pivot = new Vector2(0.5f, 1f);
            tRt.anchoredPosition = new Vector2(0f, hasBottomControls ? -174f : -262f);
            tRt.sizeDelta = new Vector2(540f, hasBottomControls ? 44f : 56f);
            Image tBg = tagObj.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(tBg, new Color(0.06f, 0.02f, 0.16f, 0.72f), pill: true, shadowOffsetY: 0f, addInkBorder: false);
            TextMeshProUGUI tagTmp = CartoonUITheme.CreateComicText("Tagline", tagObj.transform,
                Vector2.zero, Vector2.one, new Vector2(18f, 0f), new Vector2(-18f, 0f),
                tagline, hasBottomControls ? 22f : 27f, CartoonUITheme.SunGold, TextAlignmentOptions.Center, true, false);
            tagTmp.enableWordWrapping = false;
            tagTmp.enableAutoSizing = true;
            tagTmp.fontSizeMin = 15f;
            tagTmp.fontSizeMax = hasBottomControls ? 22f : 27f;

            return card;
        }

        private void BuildDeathmatchCard(Transform parent, float centerX)
        {
            GameObject card = CreateBaseModeCard(
                parent, 0, "ModeCard_Deathmatch", centerX,
                CartoonUITheme.ArcadeBlue,
                "DEATHMATCH",
                "CLASSIC  |  3 LIVES",
                CartoonUITheme.NavyPanel, CartoonUITheme.SunGold,
                "LAST CAR STANDING!",
                hasBottomControls: false);

            Transform border = card.transform.Find("MB_ComicBorder");
            if (border != null) border.SetAsLastSibling();
        }

        private void BuildHotPotatoCard(Transform parent, float centerX)
        {
            GameObject card = CreateBaseModeCard(
                parent, 1, "ModeCard_HotPotato", centerX,
                CartoonUITheme.HotOrange,
                "HOT POTATO",
                "CHAOTIC BOMB TAG",
                CartoonUITheme.NavyPanel, CartoonUITheme.SunGold,
                "PASS THE TICKING BOMB!",
                hasBottomControls: true);

            // Interactive rule toggles right on the Hot Potato card
            CartoonUITheme.CreateComicButton(
                "HotPotatoRuleButton", card.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 84f), new Vector2(440f, 44f),
                CartoonUITheme.NavyPanelMid, "ON BOOM: ELIMINATE HOLDER", 17f, CartoonUITheme.CreamCard,
                () =>
                {
                    GameModeConfig.CurrentMode = MatchMode.HotPotato;
                    OnToggleRuleClicked();
                },
                out _, out _ruleButtonText, pill: true, shadowY: -3f);

            CartoonUITheme.CreateComicButton(
                "HotPotatoTimerButton", card.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 28f), new Vector2(440f, 44f),
                CartoonUITheme.SunGold, "BOMB FUSE: 15s", 17.5f, CartoonUITheme.InkNavy,
                () =>
                {
                    GameModeConfig.CurrentMode = MatchMode.HotPotato;
                    OnCycleTimerClicked();
                },
                out _, out _timerButtonText, pill: true, shadowY: -3f);

            Transform border = card.transform.Find("MB_ComicBorder");
            if (border != null) border.SetAsLastSibling();
        }

        private void BuildCrownRushCard(Transform parent, float centerX)
        {
            GameObject card = CreateBaseModeCard(
                parent, 2, "ModeCard_CrownRush", centerX,
                CartoonUITheme.RoyalPurple,
                "CROWN RUSH",
                "COMPETITIVE LEAGUE",
                CartoonUITheme.SunGold, CartoonUITheme.InkNavy,
                "HOLD THE CROWN TO WIN!",
                hasBottomControls: true);

            // Live Competitive League Badge + Progress Bar neatly nested inside the purple button card
            GameObject rankObj = new GameObject("CompetitiveRankPill");
            rankObj.transform.SetParent(card.transform, false);
            RectTransform rkRt = rankObj.AddComponent<RectTransform>();
            rkRt.anchorMin = new Vector2(0.5f, 0f);
            rkRt.anchorMax = new Vector2(0.5f, 0f);
            rkRt.pivot = new Vector2(0.5f, 0f);
            rkRt.anchoredPosition = new Vector2(0f, 88f);
            rkRt.sizeDelta = new Vector2(520f, 68f);
            _rankPillBg = rankObj.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(_rankPillBg, CartoonUITheme.NavyPanel, pill: false, shadowOffsetY: -3f, addInkBorder: true);

            _rankPillText = CartoonUITheme.CreateComicText("RankText", rankObj.transform,
                new Vector2(0f, 0.45f), new Vector2(1f, 1f),
                new Vector2(12f, 0f), new Vector2(-12f, -4f),
                "BRONZE LEAGUE  |  1000 RP", 18f, CartoonUITheme.SunGold, TextAlignmentOptions.Center, true, false);
            _rankPillText.enableWordWrapping = false;
            _rankPillText.enableAutoSizing = true;
            _rankPillText.fontSizeMin = 13f;
            _rankPillText.fontSizeMax = 18f;

            // Mini rank progress bar inside the pill
            GameObject pTrack = new GameObject("MiniRankTrack");
            pTrack.transform.SetParent(rankObj.transform, false);
            RectTransform ptRt = pTrack.AddComponent<RectTransform>();
            ptRt.anchorMin = new Vector2(0f, 0f);
            ptRt.anchorMax = new Vector2(1f, 0f);
            ptRt.pivot = new Vector2(0.5f, 0f);
            ptRt.anchoredPosition = new Vector2(0f, 7f);
            ptRt.sizeDelta = new Vector2(-24f, 20f);
            Image ptImg = pTrack.AddComponent<Image>();

            GameObject pFill = new GameObject("MiniRankFill");
            pFill.transform.SetParent(pTrack.transform, false);
            RectTransform pfRt = pFill.AddComponent<RectTransform>();
            pfRt.anchorMin = new Vector2(0f, 0f);
            pfRt.anchorMax = new Vector2(0.25f, 1f);
            pfRt.offsetMin = new Vector2(2f, 2f);
            pfRt.offsetMax = new Vector2(-2f, -2f);
            _rankProgressFill = pFill.AddComponent<Image>();
            CartoonUITheme.StyleProgressBar(ptImg, _rankProgressFill, CartoonUITheme.NavyDeep, CartoonUITheme.SunGold, 20f);

            _rankNextGoalText = CartoonUITheme.CreateComicText("NextTierTxt", pTrack.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                "NEXT: 1100 RP", 14f, Color.white, TextAlignmentOptions.Center, true, false);

            Transform rkBorder = rankObj.transform.Find("MB_ComicBorder");
            if (rkBorder != null) rkBorder.SetAsLastSibling();

            // Configurable Target Score toggle (150 / 200 / 300 / 400 PTS)
            CartoonUITheme.CreateComicButton(
                "CrownTargetScoreButton", card.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 26f), new Vector2(520f, 50f),
                CartoonUITheme.SunGold, $"TARGET SCORE: {CrownRushEngine.DefaultTargetScore} PTS", 18.5f, CartoonUITheme.InkNavy,
                () =>
                {
                    GameModeConfig.SelectExplicitMode(MatchMode.CrownRush);
                    OnCycleCrownTargetClicked();
                },
                out _, out _targetScoreButtonText, pill: true, shadowY: -4f);

            Transform border = card.transform.Find("MB_ComicBorder");
            if (border != null) border.SetAsLastSibling();
        }

        private void BuildRaceModeCard(Transform parent, float centerX)
        {
            GameObject card = CreateBaseModeCard(
                parent, (int)MatchMode.RaceMode, "ModeCard_RaceMode", centerX,
                CartoonUITheme.Emerald,
                "RACE MODE",
                "3 LAPS  |  CIRCUIT BRAWL",
                CartoonUITheme.SunGold, CartoonUITheme.InkNavy,
                "RACE FAST OR SMASH ALL!",
                hasBottomControls: true);

            CartoonUITheme.CreateComicButton(
                "RaceMapToggleButton", card.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 44f), new Vector2(520f, 56f),
                CartoonUITheme.SunGold, "MAP: COASTAL CIRCUIT", 19f, CartoonUITheme.InkNavy,
                () =>
                {
                    GameModeConfig.SelectExplicitMode(MatchMode.RaceMode);
                    OnToggleRaceMapClicked();
                },
                out _raceMapButtonBg, out _raceMapButtonText, pill: true, shadowY: -4f);
            if (_raceMapButtonText != null)
            {
                _raceMapButtonText.enableWordWrapping = false;
                _raceMapButtonText.enableAutoSizing = true;
                _raceMapButtonText.fontSizeMin = 14f;
                _raceMapButtonText.fontSizeMax = 19f;
            }

            Transform border = card.transform.Find("MB_ComicBorder");
            if (border != null) border.SetAsLastSibling();
        }

        private void BuildRandomModeCard(Transform parent, float centerX)
        {
            GameObject card = CreateBaseModeCard(
                parent, RandomCardSlotIndex, "ModeCard_Random", centerX,
                RandomAccentMagenta,
                "RANDOM",
                "MYSTERY  |  ALL MAPS",
                CartoonUITheme.SunGold, CartoonUITheme.InkNavy,
                "SURPRISE EVERY MATCH!",
                hasBottomControls: false);

            Transform border = card.transform.Find("MB_ComicBorder");
            if (border != null) border.SetAsLastSibling();
        }

        private void BuildTournamentModeCard(Transform parent, float centerX)
        {
            GameObject card = CreateBaseModeCard(
                parent, TournamentCardSlotIndex, "ModeCard_Tournament", centerX,
                TournamentAccentGold,
                "TOURNAMENT",
                "GRAND PRIX CUP  |  ALL MODES",
                CartoonUITheme.NavyPanel, CartoonUITheme.SunGold,
                "EARN POINTS EVERY ROUND & WIN THE CUP!",
                hasBottomControls: true);

            // Cup mode filter button (All Modes / Road / Derby / Race / Crown / Random Mix)
            CartoonUITheme.CreateComicButton(
                "TournamentCupPresetButton", card.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 94f), new Vector2(540f, 52f),
                CartoonUITheme.NavyPanel, "CUP: ALL MODES", 19f, CartoonUITheme.SunGold,
                () =>
                {
                    GameModeConfig.SelectTournamentMode();
                    OnCycleTournamentCupClicked();
                },
                out _tournamentCupButtonBg, out _tournamentCupButtonText, pill: true, shadowY: -4f);

            // Round count toggle button (3 / 4 / 5 Rounds)
            CartoonUITheme.CreateComicButton(
                "TournamentRoundsButton", card.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 30f), new Vector2(540f, 50f),
                CartoonUITheme.SunGold, "ROUNDS: 4", 19f, CartoonUITheme.InkNavy,
                () =>
                {
                    GameModeConfig.SelectTournamentMode();
                    OnCycleTournamentRoundsClicked();
                },
                out _tournamentRoundsButtonBg, out _tournamentRoundsButtonText, pill: true, shadowY: -4f);

            foreach (var txt in new[] { _tournamentCupButtonText, _tournamentRoundsButtonText })
            {
                if (txt != null)
                {
                    txt.enableWordWrapping = false;
                    txt.enableAutoSizing = true;
                    txt.fontSizeMin = 14f;
                    txt.fontSizeMax = 19f;
                }
            }

            Transform border = card.transform.Find("MB_ComicBorder");
            if (border != null) border.SetAsLastSibling();
        }

        private void BuildScrapModeCard(Transform parent, float centerX)
        {
            GameObject card = CreateBaseModeCard(
                parent, ScrapCardSlotIndex, "ModeCard_Scrap", centerX,
                ScrapAccentRust,
                "SCRAP",
                "CO-OP PVE  |  1-4 PLAYERS",
                CartoonUITheme.NavyPanel, CartoonUITheme.SunGold,
                "DEFEND THE REACTOR TOGETHER!",
                hasBottomControls: true);

            CartoonUITheme.CreateComicButton(
                "ScrapDifficultyButton", card.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 94f), new Vector2(540f, 52f),
                CartoonUITheme.NavyPanel, "DIFFICULTY: NORMAL", 19f, CartoonUITheme.SunGold,
                () =>
                {
                    GameModeConfig.SelectExplicitMode(MatchMode.Scrap);
                    OnCycleScrapDifficultyClicked();
                },
                out _scrapDifficultyButtonBg, out _scrapDifficultyButtonText, pill: true, shadowY: -4f);

            CartoonUITheme.CreateComicButton(
                "ScrapAlliesButton", card.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 30f), new Vector2(540f, 50f),
                CartoonUITheme.SunGold, "AI BOTS: 3", 19f, CartoonUITheme.InkNavy,
                () =>
                {
                    GameModeConfig.SelectExplicitMode(MatchMode.Scrap);
                    OnCycleAiCountClicked();
                },
                out _scrapAlliesButtonBg, out _scrapAlliesButtonText, pill: true, shadowY: -4f);

            foreach (var txt in new[] { _scrapDifficultyButtonText, _scrapAlliesButtonText })
            {
                if (txt != null)
                {
                    txt.enableWordWrapping = false;
                    txt.enableAutoSizing = true;
                    txt.fontSizeMin = 14f;
                    txt.fontSizeMax = 19f;
                }
            }

            Transform border = card.transform.Find("MB_ComicBorder");
            if (border != null) border.SetAsLastSibling();
        }

        public void OnCycleScrapDifficultyClicked()
        {
            GameModeConfig.CycleScrapDifficulty(1);
            PlayClickSfx();
        }

        private void BuildLobbyHeaderRibbon()
        {
            _panelRoot = new GameObject("GameModePanel");
            _panelRoot.transform.SetParent(_canvasObj.transform, false);
            _panelRect = _panelRoot.AddComponent<RectTransform>();
            _panelRect.anchorMin = new Vector2(0.5f, 1f);
            _panelRect.anchorMax = new Vector2(0.5f, 1f);
            _panelRect.pivot = new Vector2(0.5f, 1f);
            _panelRect.anchoredPosition = new Vector2(0f, -14f);
            _panelRect.sizeDelta = new Vector2(780f, 70f);

            _panelBg = _panelRoot.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(_panelBg, CartoonUITheme.CreamCard, pill: false, shadowOffsetY: -7f, addInkBorder: true);

            // F-196: Clean 3-button Lobby header ribbon (< MODE > | MAP | AI) — removed redundant [B] DONE / MODE [SELECT] pill!
            // (Gamepad Select / B shortcut still toggles ribbon focus seamlessly via the gold border highlight.)
            CartoonUITheme.CreateComicButton(
                "ModeToggleButton", _panelRoot.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(14f, -12f), new Vector2(290f, 44f),
                CartoonUITheme.ArcadeBlue, "<  DEATHMATCH  >", 18f, Color.white,
                OnToggleModeClicked, out _modeButtonBg, out _modeButtonText, pill: true, shadowY: -4f);

            // Center map / difficulty toggle pill (F-243: debounced UI click wrapper + EventSystem selection clear)
            CartoonUITheme.CreateComicButton(
                "MapTypeToggleButton", _panelRoot.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(316f, -12f), new Vector2(276f, 44f),
                CartoonUITheme.Emerald, "MAP: ROAD", 17f, Color.white,
                OnLobbyMapButtonPointerClick, out _lobbyMapButtonBg, out _lobbyMapButtonText, pill: true, shadowY: -4f);

            // Far-right AI Bots (0..3) toggle pill (F-021 / F-195)
            CartoonUITheme.CreateComicButton(
                "LobbyAiCountButton", _panelRoot.transform,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-14f, -12f), new Vector2(162f, 44f),
                CartoonUITheme.SunGold, "AI: 3", 17.5f, CartoonUITheme.InkNavy,
                OnCycleAiCountClicked, out _lobbyAiButtonBg, out _lobbyAiButtonText, pill: true, shadowY: -4f);

            // 1. Hot Potato inline row
            _hotPotatoSettingsGroup = new GameObject("HotPotatoSettings");
            _hotPotatoSettingsGroup.transform.SetParent(_panelRoot.transform, false);
            RectTransform hpRt = _hotPotatoSettingsGroup.AddComponent<RectTransform>();
            hpRt.anchorMin = Vector2.zero;
            hpRt.anchorMax = Vector2.one;
            hpRt.offsetMin = Vector2.zero;
            hpRt.offsetMax = Vector2.zero;

            CartoonUITheme.CreateComicButton(
                "HotPotatoRuleButton", _hotPotatoSettingsGroup.transform,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(12f, 10f), new Vector2(386f, 34f),
                CartoonUITheme.NavyPanelMid, "BOOM: ELIMINATE HOLDER", 15f, CartoonUITheme.CreamCard,
                OnToggleRuleClicked, out _, out _ruleButtonText, pill: true, shadowY: -3f);

            CartoonUITheme.CreateComicButton(
                "HotPotatoTimerButton", _hotPotatoSettingsGroup.transform,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-12f, 10f), new Vector2(282f, 34f),
                CartoonUITheme.SunGold, "FUSE: 15s", 16f, CartoonUITheme.InkNavy,
                OnCycleTimerClicked, out _, out _timerButtonText, pill: true, shadowY: -3f);

            // 2. Crown Rush inline row (Live Rank Pill + Target Score toggle symmetrically aligned with top row!)
            _crownRushSettingsGroup = new GameObject("CrownRushSettings");
            _crownRushSettingsGroup.transform.SetParent(_panelRoot.transform, false);
            RectTransform crRt = _crownRushSettingsGroup.AddComponent<RectTransform>();
            crRt.anchorMin = Vector2.zero;
            crRt.anchorMax = Vector2.one;
            crRt.offsetMin = Vector2.zero;
            crRt.offsetMax = Vector2.zero;

            GameObject rankObj = new GameObject("CompetitiveRankPill");
            rankObj.transform.SetParent(_crownRushSettingsGroup.transform, false);
            RectTransform rkRt = rankObj.AddComponent<RectTransform>();
            rkRt.anchorMin = new Vector2(0f, 0f);
            rkRt.anchorMax = new Vector2(0f, 0f);
            rkRt.pivot = new Vector2(0f, 0f);
            rkRt.anchoredPosition = new Vector2(12f, 10f);
            rkRt.sizeDelta = new Vector2(386f, 34f);
            _rankPillBg = rankObj.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(_rankPillBg, CartoonUITheme.NavyPanel, pill: true, shadowOffsetY: -2f, addInkBorder: true);
            _rankPillText = CartoonUITheme.CreateComicText("RankText", rankObj.transform,
                Vector2.zero, Vector2.one, new Vector2(10f, 0f), new Vector2(-10f, 0f),
                "BRONZE  1000 RP", 15f, CartoonUITheme.SunGold, TextAlignmentOptions.Center, true, false);
            Transform rkBorder = rankObj.transform.Find("MB_ComicBorder");
            if (rkBorder != null) rkBorder.SetAsLastSibling();

            CartoonUITheme.CreateComicButton(
                "CrownTargetScoreButton", _crownRushSettingsGroup.transform,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-12f, 10f), new Vector2(318f, 34f),
                CartoonUITheme.SunGold, $"GOAL: {CrownRushEngine.DefaultTargetScore} PTS", 16f, CartoonUITheme.InkNavy,
                OnCycleCrownTargetClicked, out _lobbyGoalButtonBg, out _targetScoreButtonText, pill: true, shadowY: -3f);

            // 3. Tournament inline row (Scoring overview pill + Rounds toggle)
            _tournamentSettingsGroup = new GameObject("TournamentSettings");
            _tournamentSettingsGroup.transform.SetParent(_panelRoot.transform, false);
            RectTransform trRt = _tournamentSettingsGroup.AddComponent<RectTransform>();
            trRt.anchorMin = Vector2.zero;
            trRt.anchorMax = Vector2.one;
            trRt.offsetMin = Vector2.zero;
            trRt.offsetMax = Vector2.zero;

            GameObject ptsInfoObj = new GameObject("TournamentPointsInfoPill");
            ptsInfoObj.transform.SetParent(_tournamentSettingsGroup.transform, false);
            RectTransform piRt = ptsInfoObj.AddComponent<RectTransform>();
            piRt.anchorMin = new Vector2(0f, 0f);
            piRt.anchorMax = new Vector2(0f, 0f);
            piRt.pivot = new Vector2(0f, 0f);
            piRt.anchoredPosition = new Vector2(12f, 10f);
            piRt.sizeDelta = new Vector2(436f, 34f);
            Image piBg = ptsInfoObj.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(piBg, CartoonUITheme.NavyPanel, pill: true, shadowOffsetY: -2f, addInkBorder: true);
            TextMeshProUGUI piTxt = CartoonUITheme.CreateComicText("PtsScaleTxt", ptsInfoObj.transform,
                Vector2.zero, Vector2.one, new Vector2(10f, 0f), new Vector2(-10f, 0f),
                "1ST +10  |  2ND +6  |  3RD +3  |  4TH +1", 14.5f, CartoonUITheme.SunGold, TextAlignmentOptions.Center, true, false);
            piTxt.enableWordWrapping = false;
            piTxt.enableAutoSizing = true;
            piTxt.fontSizeMin = 11f;
            piTxt.fontSizeMax = 14.5f;

            CartoonUITheme.CreateComicButton(
                "LobbyTournamentRoundsButton", _tournamentSettingsGroup.transform,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-12f, 10f), new Vector2(268f, 34f),
                CartoonUITheme.SunGold, "ROUNDS: 4", 16f, CartoonUITheme.InkNavy,
                OnCycleTournamentRoundsClicked, out _lobbyTournamentRoundsBg, out _lobbyTournamentRoundsText, pill: true, shadowY: -3f);

            // F-270: Compact, zero-overlap gamepad hint ribbon anchored directly under the top Mode Bar
            // so players immediately see how to reach and edit Mode / Map / AI with any controller!
            GameObject hintPill = new GameObject("LobbyModeGamepadHint");
            hintPill.transform.SetParent(_panelRoot.transform, false);
            RectTransform hpHintRt = hintPill.AddComponent<RectTransform>();
            hpHintRt.anchorMin = new Vector2(0.5f, 0f);
            hpHintRt.anchorMax = new Vector2(0.5f, 0f);
            hpHintRt.pivot = new Vector2(0.5f, 1f);
            hpHintRt.anchoredPosition = new Vector2(0f, -4f);
            hpHintRt.sizeDelta = new Vector2(460f, 24f);
            _lobbyModeTagBg = hintPill.AddComponent<Image>();
            _lobbyModeTagBg.raycastTarget = false;
            CartoonUITheme.StyleComicBox(_lobbyModeTagBg, CartoonUITheme.NavyPanel, pill: true, shadowOffsetY: -2f, addInkBorder: true);
            _lobbyModeTagText = CartoonUITheme.CreateComicText("HintText", hintPill.transform,
                Vector2.zero, Vector2.one, new Vector2(12f, 0f), new Vector2(-12f, 0f),
                "LB / RB / SELECT  -  MODE  |  MAP  |  AI", 13.5f, CartoonUITheme.SunGold, TextAlignmentOptions.Center, true, false);
            _lobbyModeTagText.enableWordWrapping = false;
            _lobbyModeTagText.enableAutoSizing = true;
            _lobbyModeTagText.fontSizeMin = 10.5f;
            _lobbyModeTagText.fontSizeMax = 13.5f;
            _lobbyModeTagText.raycastTarget = false;

            Transform border = _panelRoot.transform.Find("MB_ComicBorder");
            if (border != null) border.SetAsLastSibling();
            DisableEventSystemNavigation(_panelRoot);
        }

        private void ClearLobbyEventSystemSelection()
        {
            var es = UnityEngine.EventSystems.EventSystem.current;
            if (es != null && es.currentSelectedGameObject != null && _panelRoot != null
                && es.currentSelectedGameObject.transform.IsChildOf(_panelRoot.transform))
            {
                es.SetSelectedGameObject(null);
            }
        }

        private void OnLobbyMapButtonPointerClick()
        {
            ClearLobbyEventSystemSelection();
            if (Time.unscaledTime - _lobbyLastMapUiClickTime < 0.18f)
                return;
            _lobbyLastMapUiClickTime = Time.unscaledTime;
            OnToggleMapTypeClicked();
        }

        public void OnToggleModeClicked()
        {
            ClearLobbyEventSystemSelection();
            GameModeConfig.CycleMultiplayerModeSelection(1);
            PlayClickSfx();
        }

        public void OnToggleMapTypeClicked()
        {
            if (GameModeConfig.IsTournamentModeEnabled)
            {
                OnCycleTournamentCupClicked();
                return;
            }
            if (GameModeConfig.IsRandomMatchEnabled)
            {
                PlayClickSfx();
                return;
            }
            if (GameModeConfig.IsScrapMode)
            {
                OnCycleScrapDifficultyClicked();
                return;
            }
            GameModeConfig.CycleMapOrRandom();
            PlayClickSfx();
        }

        public void OnTogglePerModeRandomMapClicked()
        {
            if (GameModeConfig.IsTournamentModeEnabled || GameModeConfig.IsRandomMatchEnabled || GameModeConfig.IsScrapMode)
            {
                PlayClickSfx();
                return;
            }
            GameModeConfig.IsRandomMapEnabled = !GameModeConfig.IsRandomMapEnabled;
            PlayClickSfx();
        }

        public void OnToggleRaceMapClicked()
        {
            GameModeConfig.CycleMapOrRandom();
            PlayClickSfx();
        }

        public void SelectMapType(ArenaMapType mapType)
        {
            if (GameModeConfig.IsTournamentModeEnabled)
            {
                if (mapType == ArenaMapType.Road)
                    OnCycleTournamentCupClicked();
                else if (mapType == ArenaMapType.DerbyArena)
                    OnCycleTournamentRoundsClicked();
                else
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
                OnCycleScrapDifficultyClicked();
                return;
            }
            if (GameModeConfig.IsRaceMode)
            {
                if (mapType == ArenaMapType.Road)
                    GameModeConfig.SelectExplicitRaceMap(RaceMapType.CoastalCircuit);
                else if (mapType == ArenaMapType.DerbyArena)
                    GameModeConfig.SelectExplicitRaceMap(RaceMapType.ConstructionYard);
                else if (mapType == ArenaMapType.ToiletArena)
                    GameModeConfig.SelectExplicitRaceMap(RaceMapType.DesertCanyon);
                else if (mapType == ArenaMapType.FallingPlatforms)
                    GameModeConfig.SelectExplicitRaceMap(RaceMapType.SnowCircuit);
                else if (mapType == ArenaMapType.RooftopArena)
                    GameModeConfig.SelectExplicitRaceMap(RaceMapType.WipeoutCircuit);
                else if (mapType == ArenaMapType.BuilderArena)
                    GameModeConfig.SelectExplicitRaceMap(RaceMapType.PinballCircuit);
                else if (mapType == ArenaMapType.FryingPanArena || mapType == ArenaMapType.IceArena)
                    GameModeConfig.SelectExplicitRaceMap(RaceMapType.CustomCircuit);
                else
                    GameModeConfig.CycleMapOrRandom();
                PlayClickSfx();
                return;
            }
            GameModeConfig.SelectExplicitArenaMap(mapType);
            PlayClickSfx();
        }

        public void OnCycleAiCountClicked()
        {
            GameModeConfig.CycleEffectiveAiPlayerCount(1);
            PlayClickSfx();
        }

        public void OnToggleRuleClicked()
        {
            GameModeConfig.ToggleHotPotatoRule();
            PlayClickSfx();
        }

        public void OnCycleTimerClicked()
        {
            GameModeConfig.CycleBombDuration();
            PlayClickSfx();
        }

        public void OnCycleCrownTargetClicked()
        {
            GameModeConfig.CycleCrownRushTargetScore();
            PlayClickSfx();
        }

        private static void AlignModalMapPillX(Image bg, float x)
        {
            if (bg == null) return;
            RectTransform rt = bg.rectTransform;
            if (rt == null) return;
            Vector2 p = rt.anchoredPosition;
            if (Mathf.Abs(p.x - x) > 0.1f)
                rt.anchoredPosition = new Vector2(x, p.y);
        }

        private static void PlayClickSfx(float pitch = -1f)
        {
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Click_SFX", pitch);
        }

        private static void PlayHoverSfx()
        {
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Hover_SFX");
        }

        public void RefreshLabels()
        {
            MatchMode mode = GameModeConfig.CurrentMode;
            bool isTournament = GameModeConfig.IsTournamentModeEnabled;
            bool isRandom = !isTournament && GameModeConfig.IsRandomMatchEnabled;
            bool isHotPotato = !isRandom && !isTournament && mode == MatchMode.HotPotato;
            bool isCrownRush = !isRandom && !isTournament && mode == MatchMode.CrownRush;
            bool hasSubRows = isHotPotato || isCrownRush || isTournament;

            if (_isMainMenu)
            {
                int selectedIdx = GetSelectedCarouselSlotIndex();
                if (_modeCardBgs != null)
                {
                    for (int i = 0; i < _modeCardBgs.Length; i++)
                    {
                        bool sel = (i == selectedIdx);
                        if (_modeCardCanvasGroups != null && _modeCardCanvasGroups[i] != null)
                        {
                            _modeCardCanvasGroups[i].alpha = sel ? 1f : 0f;
                            _modeCardCanvasGroups[i].interactable = sel;
                            _modeCardCanvasGroups[i].blocksRaycasts = sel;
                        }
                        if (_modeCardBgs[i] != null)
                        {
                            if (_modeCardColors != null && i < _modeCardColors.Length && _modeCardColors[i].a > 0.01f)
                                _modeCardBgs[i].color = _modeCardColors[i];
                            Transform b = _modeCardBgs[i].transform.Find("MB_ComicBorder");
                            if (b != null)
                            {
                                Image bImg = b.GetComponent<Image>();
                                if (bImg != null)
                                    bImg.color = CartoonUITheme.SunGold;
                            }
                            if (sel) _modeCardBgs[i].transform.SetAsLastSibling();
                        }
                    }
                }

                // Keep arrows, "?" info button, dots, window border & header ribbon cleanly on top of the active card!
                if (_prevArrowBtn != null) _prevArrowBtn.transform.SetAsLastSibling();
                if (_nextArrowBtn != null) _nextArrowBtn.transform.SetAsLastSibling();
                if (_modeInfoBtn != null) _modeInfoBtn.transform.SetAsLastSibling();
                if (_modalPanelRect != null)
                {
                    Transform wb = _modalPanelRect.Find("MB_ComicBorder");
                    if (wb != null) wb.SetAsLastSibling();
                    Transform hb = _modalPanelRect.Find("ModeMenuHeaderBadge");
                    if (hb != null) hb.SetAsLastSibling();
                }
                if (_modeInfoModal != null && _modeInfoModal.activeSelf)
                {
                    UpdateModeInfoContent();
                    _modeInfoModal.transform.SetAsLastSibling();
                }

                // Update carousel dots & 1/6..6/6 page indicator
                int activePage = 0;
                for (int d = 0; d < CarouselOrder.Length; d++)
                {
                    bool isCur = (CarouselOrder[d] == selectedIdx);
                    if (isCur) activePage = d;
                    if (_carouselDotImages != null && d < _carouselDotImages.Length && _carouselDotImages[d] != null)
                    {
                        _carouselDotImages[d].color = isCur ? CartoonUITheme.SunGold : CartoonUITheme.NavyPanelMid;
                        _carouselDotImages[d].transform.localScale = Vector3.one * (isCur ? 1.25f : 0.90f);
                    }
                }
                if (_carouselCounterText != null)
                    _carouselCounterText.text = $"{activePage + 1} / {CarouselOrder.Length}";

                bool isScrap = !isRandom && !isTournament && mode == MatchMode.Scrap;
                if (_startMatchBtnText != null)
                {
                    if (isTournament)
                    {
                        string playWord = LocalizationManager.TranslateText("PLAY");
                        string tourneyWord = LocalizationManager.TranslateText("TOURNAMENT");
                        string roundsWord = LocalizationManager.TranslateText("ROUNDS");
                        _startMatchBtnText.text = $"{playWord} {tourneyWord} ({GameModeConfig.TournamentRoundCount} {roundsWord}) >";
                    }
                    else if (isRandom)
                    {
                        _startMatchBtnText.text = "PLAY RANDOM (SURPRISE!) >";
                    }
                    else if (isScrap)
                    {
                        string playWord = LocalizationManager.TranslateText("PLAY");
                        string scrapWord = LocalizationManager.TranslateText("SCRAP");
                        string diffWord = LocalizationManager.Get(ScrapCatalog.GetDifficulty(GameModeConfig.CurrentScrapDifficulty).LocalizationKey, GameModeConfig.CurrentScrapDifficulty.ToString().ToUpperInvariant());
                        _startMatchBtnText.text = $"{playWord} {scrapWord} ({diffWord}) >";
                    }
                    else
                    {
                        string mapTag = GameModeConfig.IsRandomMapEnabled
                            ? LocalizationManager.TranslateText("RANDOM MAP")
                            : (mode == MatchMode.RaceMode
                                ? GameModeConfig.GetRaceMapDisplayName(GameModeConfig.CurrentRaceMapType)
                                : GameModeConfig.GetMapDisplayName(GameModeConfig.CurrentMapType));
                        _startMatchBtnText.text = $"PLAY {GameModeConfig.GetModeDisplayName(mode)} ({mapTag}) >";
                    }
                }

                ArenaMapType curMap = GameModeConfig.CurrentMapType;
                RaceMapType curRaceMap = GameModeConfig.CurrentRaceMapType;
                bool isRace = !isRandom && !isTournament && !isScrap && mode == MatchMode.RaceMode;
                bool isPerModeRandMap = !isRandom && !isTournament && !isScrap && GameModeConfig.IsRandomMapEnabled;
                if (_modalRoadMapBg != null && _modalRoadMapText != null)
                {
                    if (isScrap)
                    {
                        _modalRoadMapBg.color = ScrapAccentRust;
                        _modalRoadMapText.text = LocalizationManager.TranslateText("CO-OP DERBY ARENA");
                        _modalRoadMapText.color = Color.white;
                        Transform rb = _modalRoadMapBg.transform.Find("MB_ComicBorder");
                        if (rb != null && rb.GetComponent<Image>() != null)
                            rb.GetComponent<Image>().color = CartoonUITheme.SunGold;
                    }
                    else if (isTournament)
                    {
                        _modalRoadMapBg.color = TournamentAccentGold;
                        _modalRoadMapText.text = LocalizationManager.TranslateText(TournamentEngine.GetCupPresetDisplayKey(GameModeConfig.CurrentTournamentCup));
                        _modalRoadMapText.color = Color.white;
                        Transform rb = _modalRoadMapBg.transform.Find("MB_ComicBorder");
                        if (rb != null && rb.GetComponent<Image>() != null)
                            rb.GetComponent<Image>().color = CartoonUITheme.SunGold;
                    }
                    else if (isRandom)
                    {
                        _modalRoadMapBg.color = RandomAccentMagenta;
                        _modalRoadMapText.text = "RANDOM MODE (AUTO)";
                        _modalRoadMapText.color = Color.white;
                        Transform rb = _modalRoadMapBg.transform.Find("MB_ComicBorder");
                        if (rb != null && rb.GetComponent<Image>() != null)
                            rb.GetComponent<Image>().color = CartoonUITheme.SunGold;
                    }
                    else
                    {
                        bool active = !isPerModeRandMap && (isRace
                            ? (curRaceMap == RaceMapType.CoastalCircuit)
                            : (curMap == ArenaMapType.Road));
                        _modalRoadMapBg.color = active
                            ? (isRace ? CartoonUITheme.Emerald : CartoonUITheme.ArcadeBlue)
                            : CartoonUITheme.NavyPanelMid;
                        _modalRoadMapText.text = isRace
                            ? (active ? "COASTAL CIRCUIT  (ACTIVE)" : "COASTAL CIRCUIT")
                            : (active ? "ROAD MODE  (ACTIVE)" : "ROAD MODE");
                        _modalRoadMapText.color = active ? Color.white : CartoonUITheme.SoftSlate;
                        Transform rb = _modalRoadMapBg.transform.Find("MB_ComicBorder");
                        if (rb != null && rb.GetComponent<Image>() != null)
                            rb.GetComponent<Image>().color = active ? CartoonUITheme.SunGold : CartoonUITheme.InkNavy;
                    }
                }
                if (_modalDerbyMapBg != null && _modalDerbyMapText != null)
                {
                    if (isScrap)
                    {
                        _modalDerbyMapBg.color = CartoonUITheme.SunGold;
                        string diffWord = LocalizationManager.Get(ScrapCatalog.GetDifficulty(GameModeConfig.CurrentScrapDifficulty).LocalizationKey, GameModeConfig.CurrentScrapDifficulty.ToString().ToUpperInvariant());
                        _modalDerbyMapText.text = $"{LocalizationManager.TranslateText("DIFFICULTY")}: {diffWord}";
                        _modalDerbyMapText.color = CartoonUITheme.InkNavy;
                        Transform db = _modalDerbyMapBg.transform.Find("MB_ComicBorder");
                        if (db != null && db.GetComponent<Image>() != null)
                            db.GetComponent<Image>().color = CartoonUITheme.InkNavy;
                    }
                    else if (isTournament)
                    {
                        _modalDerbyMapBg.color = CartoonUITheme.SunGold;
                        string roundsWord = LocalizationManager.TranslateText("ROUNDS");
                        _modalDerbyMapText.text = $"{roundsWord}: {GameModeConfig.TournamentRoundCount}";
                        _modalDerbyMapText.color = CartoonUITheme.InkNavy;
                        Transform db = _modalDerbyMapBg.transform.Find("MB_ComicBorder");
                        if (db != null && db.GetComponent<Image>() != null)
                            db.GetComponent<Image>().color = CartoonUITheme.InkNavy;
                    }
                    else if (isRandom)
                    {
                        _modalDerbyMapBg.color = CartoonUITheme.SunGold;
                        _modalDerbyMapText.text = "RANDOM MAP (AUTO)";
                        _modalDerbyMapText.color = CartoonUITheme.InkNavy;
                        Transform db = _modalDerbyMapBg.transform.Find("MB_ComicBorder");
                        if (db != null && db.GetComponent<Image>() != null)
                            db.GetComponent<Image>().color = CartoonUITheme.InkNavy;
                    }
                    else
                    {
                        bool active = !isPerModeRandMap && (isRace
                            ? (curRaceMap == RaceMapType.ConstructionYard)
                            : (curMap == ArenaMapType.DerbyArena));
                        _modalDerbyMapBg.color = active ? CartoonUITheme.HotOrange : CartoonUITheme.NavyPanelMid;
                        _modalDerbyMapText.text = isRace
                            ? (active ? "CONSTRUCTION YARD  (ACTIVE)" : "CONSTRUCTION YARD")
                            : (active ? "DERBY ARENA  (ACTIVE)" : "DERBY ARENA");
                        _modalDerbyMapText.color = active ? Color.white : CartoonUITheme.SoftSlate;
                        Transform db = _modalDerbyMapBg.transform.Find("MB_ComicBorder");
                        if (db != null && db.GetComponent<Image>() != null)
                            db.GetComponent<Image>().color = active ? CartoonUITheme.SunGold : CartoonUITheme.InkNavy;
                    }
                }
                if (_modalToiletMapBg != null && _modalToiletMapText != null)
                {
                    if (isScrap)
                    {
                        _modalToiletMapBg.color = CartoonUITheme.NavyPanelMid;
                        _modalToiletMapText.text = LocalizationManager.TranslateText("NO FRIENDLY FIRE");
                        _modalToiletMapText.color = CartoonUITheme.SunGold;
                        Transform tb = _modalToiletMapBg.transform.Find("MB_ComicBorder");
                        if (tb != null && tb.GetComponent<Image>() != null)
                            tb.GetComponent<Image>().color = CartoonUITheme.SunGold;
                    }
                    else if (isTournament)
                    {
                        _modalToiletMapBg.color = CartoonUITheme.NavyPanelMid;
                        _modalToiletMapText.text = LocalizationManager.TranslateText("3D CUP PODIUM");
                        _modalToiletMapText.color = CartoonUITheme.SunGold;
                        Transform tb = _modalToiletMapBg.transform.Find("MB_ComicBorder");
                        if (tb != null && tb.GetComponent<Image>() != null)
                            tb.GetComponent<Image>().color = CartoonUITheme.SunGold;
                    }
                    else if (isRandom)
                    {
                        _modalToiletMapBg.color = CartoonUITheme.NavyPanelMid;
                        _modalToiletMapText.text = "ALL 21 COMBOS";
                        _modalToiletMapText.color = CartoonUITheme.SunGold;
                        Transform tb = _modalToiletMapBg.transform.Find("MB_ComicBorder");
                        if (tb != null && tb.GetComponent<Image>() != null)
                            tb.GetComponent<Image>().color = CartoonUITheme.InkNavy;
                    }
                    else
                    {
                        bool active = !isPerModeRandMap && (isRace
                            ? (curRaceMap == RaceMapType.DesertCanyon)
                            : (curMap == ArenaMapType.ToiletArena));
                        _modalToiletMapBg.color = active
                            ? (isRace ? new Color(0.86f, 0.42f, 0.14f, 1f) : new Color(0.10f, 0.72f, 0.88f, 1f))
                            : CartoonUITheme.NavyPanelMid;
                        _modalToiletMapText.text = isRace
                            ? (active ? "DESERT CANYON  (ACTIVE)" : "DESERT CANYON")
                            : (active ? "TOILET ARENA  (ACTIVE)" : "TOILET ARENA");
                        _modalToiletMapText.color = active ? Color.white : CartoonUITheme.SoftSlate;
                        Transform tb = _modalToiletMapBg.transform.Find("MB_ComicBorder");
                        if (tb != null && tb.GetComponent<Image>() != null)
                            tb.GetComponent<Image>().color = active ? CartoonUITheme.SunGold : CartoonUITheme.InkNavy;
                    }
                }
                if (_modalFallingMapBg != null && _modalFallingMapText != null)
                {
                    if (isScrap)
                    {
                        _modalFallingMapBg.color = CartoonUITheme.NavyPanelMid;
                        _modalFallingMapText.text = LocalizationManager.TranslateText("1-4 CO-OP");
                        _modalFallingMapText.color = CartoonUITheme.SunGold;
                        Transform fb = _modalFallingMapBg.transform.Find("MB_ComicBorder");
                        if (fb != null && fb.GetComponent<Image>() != null)
                            fb.GetComponent<Image>().color = CartoonUITheme.SunGold;
                    }
                    else if (isTournament)
                    {
                        _modalFallingMapBg.color = CartoonUITheme.NavyPanelMid;
                        _modalFallingMapText.text = LocalizationManager.TranslateText("MARIO KART PTS");
                        _modalFallingMapText.color = CartoonUITheme.SunGold;
                        Transform fb = _modalFallingMapBg.transform.Find("MB_ComicBorder");
                        if (fb != null && fb.GetComponent<Image>() != null)
                            fb.GetComponent<Image>().color = CartoonUITheme.SunGold;
                    }
                    else if (isRandom)
                    {
                        _modalFallingMapBg.color = CartoonUITheme.NavyPanelMid;
                        _modalFallingMapText.text = LocalizationManager.TranslateText("AUTO SHUFFLE");
                        _modalFallingMapText.color = CartoonUITheme.SunGold;
                        Transform fb = _modalFallingMapBg.transform.Find("MB_ComicBorder");
                        if (fb != null && fb.GetComponent<Image>() != null)
                            fb.GetComponent<Image>().color = CartoonUITheme.InkNavy;
                    }
                    else
                    {
                        bool active = !isPerModeRandMap && (isRace
                            ? (curRaceMap == RaceMapType.SnowCircuit)
                            : (curMap == ArenaMapType.FallingPlatforms));
                        _modalFallingMapBg.color = active
                            ? (isRace ? new Color(0.18f, 0.68f, 0.96f, 1f) : CartoonUITheme.Emerald)
                            : CartoonUITheme.NavyPanelMid;
                        _modalFallingMapText.text = isRace
                            ? (active ? "ALPINE SNOW PASS  (ACTIVE)" : "ALPINE SNOW PASS")
                            : (active ? "FALLING PLATFORMS  (ACTIVE)" : "FALLING PLATFORMS");
                        _modalFallingMapText.color = active ? Color.white : CartoonUITheme.SoftSlate;
                        Transform fb = _modalFallingMapBg.transform.Find("MB_ComicBorder");
                        if (fb != null && fb.GetComponent<Image>() != null)
                            fb.GetComponent<Image>().color = active ? CartoonUITheme.SunGold : CartoonUITheme.InkNavy;
                    }
                }
                bool showMapExtras = !isScrap && !isTournament && !isRandom;
                if (_modalVolcanoMapBg != null && _modalVolcanoMapText != null)
                {
                    _modalVolcanoMapBg.gameObject.SetActive(showMapExtras && !isRace);
                    if (showMapExtras && !isRace)
                    {
                        bool act = !isPerModeRandMap && curMap == ArenaMapType.VolcanoArena;
                        _modalVolcanoMapBg.color = act ? new Color(0.92f, 0.28f, 0.08f, 1f) : CartoonUITheme.NavyPanelMid;
                        _modalVolcanoMapText.text = act ? "VOLCANO CRATER  (ACTIVE)" : "VOLCANO CRATER";
                        _modalVolcanoMapText.color = act ? Color.white : CartoonUITheme.SoftSlate;
                        Transform b = _modalVolcanoMapBg.transform.Find("MB_ComicBorder");
                        if (b != null && b.GetComponent<Image>() != null)
                            b.GetComponent<Image>().color = act ? CartoonUITheme.SunGold : CartoonUITheme.InkNavy;
                    }
                }
                if (_modalIceMapBg != null && _modalIceMapText != null)
                {
                    _modalIceMapBg.gameObject.SetActive(showMapExtras && !isRace);
                    if (showMapExtras && !isRace)
                    {
                        bool act = !isPerModeRandMap && curMap == ArenaMapType.IceArena;
                        _modalIceMapBg.color = act ? new Color(0.18f, 0.72f, 0.96f, 1f) : CartoonUITheme.NavyPanelMid;
                        _modalIceMapText.text = act ? "ICE GLACIER  (ACTIVE)" : "ICE GLACIER";
                        _modalIceMapText.color = act ? Color.white : CartoonUITheme.SoftSlate;
                        Transform b = _modalIceMapBg.transform.Find("MB_ComicBorder");
                        if (b != null && b.GetComponent<Image>() != null)
                            b.GetComponent<Image>().color = act ? CartoonUITheme.SunGold : CartoonUITheme.InkNavy;
                    }
                }
                if (_modalSoccerMapBg != null && _modalSoccerMapText != null)
                {
                    _modalSoccerMapBg.gameObject.SetActive(showMapExtras && !isRace);
                    if (showMapExtras && !isRace)
                    {
                        bool act = !isPerModeRandMap && curMap == ArenaMapType.SoccerArena;
                        _modalSoccerMapBg.color = act ? new Color(0.14f, 0.68f, 0.24f, 1f) : CartoonUITheme.NavyPanelMid;
                        _modalSoccerMapText.text = act ? "SOCCER STADIUM  (ACTIVE)" : "SOCCER STADIUM";
                        _modalSoccerMapText.color = act ? Color.white : CartoonUITheme.SoftSlate;
                        Transform b = _modalSoccerMapBg.transform.Find("MB_ComicBorder");
                        if (b != null && b.GetComponent<Image>() != null)
                            b.GetComponent<Image>().color = act ? CartoonUITheme.SunGold : CartoonUITheme.InkNavy;
                    }
                }
                if (_modalMapRow2Group != null)
                {
                    _modalMapRow2Group.SetActive(showMapExtras);
                    if (showMapExtras)
                    {
                        if (_modalRooftopMapBg != null && _modalRooftopMapText != null)
                        {
                            _modalRooftopMapBg.gameObject.SetActive(true);
                            bool act = !isPerModeRandMap && (isRace ? (curRaceMap == RaceMapType.WipeoutCircuit) : (curMap == ArenaMapType.RooftopArena));
                            _modalRooftopMapBg.color = act
                                ? (isRace ? CartoonUITheme.HotCrimson : new Color(0.78f, 0.18f, 0.86f, 1f))
                                : CartoonUITheme.NavyPanelMid;
                            _modalRooftopMapText.text = isRace
                                ? (act ? "WIPEOUT CARNIVAL  (ACTIVE)" : "WIPEOUT CARNIVAL")
                                : (act ? "NEON ROOFTOP  (ACTIVE)" : "NEON ROOFTOP");
                            _modalRooftopMapText.color = act ? Color.white : CartoonUITheme.SoftSlate;
                            Transform b = _modalRooftopMapBg.transform.Find("MB_ComicBorder");
                            if (b != null && b.GetComponent<Image>() != null)
                                b.GetComponent<Image>().color = act ? CartoonUITheme.SunGold : CartoonUITheme.InkNavy;
                        }
                        if (_modalPirateMapBg != null && _modalPirateMapText != null)
                        {
                            _modalPirateMapBg.gameObject.SetActive(!isRace);
                            bool act = !isPerModeRandMap && !isRace && curMap == ArenaMapType.PirateArena;
                            _modalPirateMapBg.color = act ? new Color(0.66f, 0.40f, 0.14f, 1f) : CartoonUITheme.NavyPanelMid;
                            _modalPirateMapText.text = act ? "PIRATE GALLEON  (ACTIVE)" : "PIRATE GALLEON";
                            _modalPirateMapText.color = act ? Color.white : CartoonUITheme.SoftSlate;
                            Transform b = _modalPirateMapBg.transform.Find("MB_ComicBorder");
                            if (b != null && b.GetComponent<Image>() != null)
                                b.GetComponent<Image>().color = act ? CartoonUITheme.SunGold : CartoonUITheme.InkNavy;
                        }
                        if (_modalBuilderMapBg != null && _modalBuilderMapText != null)
                        {
                            _modalBuilderMapBg.gameObject.SetActive(true);
                            bool act = !isPerModeRandMap && (isRace ? (curRaceMap == RaceMapType.PinballCircuit) : (curMap == ArenaMapType.BuilderArena));
                            _modalBuilderMapBg.color = act
                                ? (isRace ? new Color(0.42f, 0.22f, 0.96f, 1f) : new Color(0.08f, 0.72f, 0.86f, 1f))
                                : CartoonUITheme.NavyPanelMid;
                            _modalBuilderMapText.text = isRace
                                ? (act ? "PINBALL MADNESS  (ACTIVE)" : "PINBALL MADNESS")
                                : (act ? "CREATIVE ARENA  (ACTIVE)" : "CREATIVE ARENA");
                            _modalBuilderMapText.color = act ? Color.white : CartoonUITheme.SoftSlate;
                            Transform b = _modalBuilderMapBg.transform.Find("MB_ComicBorder");
                            if (b != null && b.GetComponent<Image>() != null)
                                b.GetComponent<Image>().color = act ? CartoonUITheme.SunGold : CartoonUITheme.InkNavy;
                        }
                        if (_modalFryingPanMapBg != null && _modalFryingPanMapText != null)
                        {
                            _modalFryingPanMapBg.gameObject.SetActive(true);
                            bool act = !isPerModeRandMap && (isRace ? (curRaceMap == RaceMapType.CustomCircuit) : (curMap == ArenaMapType.FryingPanArena));
                            _modalFryingPanMapBg.color = act
                                ? (isRace ? new Color(0.08f, 0.72f, 0.86f, 1f) : new Color(0.95f, 0.44f, 0.08f, 1f))
                                : CartoonUITheme.NavyPanelMid;
                            _modalFryingPanMapText.text = isRace
                                ? (act ? "CREATIVE CIRCUIT  (ACTIVE)" : "CREATIVE CIRCUIT")
                                : (act ? "FRYING PAN  (ACTIVE)" : "FRYING PAN");
                            _modalFryingPanMapText.color = act ? Color.white : CartoonUITheme.SoftSlate;
                            Transform b = _modalFryingPanMapBg.transform.Find("MB_ComicBorder");
                            if (b != null && b.GetComponent<Image>() != null)
                                b.GetComponent<Image>().color = act ? CartoonUITheme.SunGold : CartoonUITheme.InkNavy;
                        }
                        if (_modalPoolTableMapBg != null && _modalPoolTableMapText != null)
                        {
                            _modalPoolTableMapBg.gameObject.SetActive(!isRace);
                            bool act = !isPerModeRandMap && !isRace && curMap == ArenaMapType.PoolTableArena;
                            _modalPoolTableMapBg.color = act ? new Color(0.08f, 0.58f, 0.30f, 1f) : CartoonUITheme.NavyPanelMid;
                            _modalPoolTableMapText.text = act ? "POOL TABLE  (ACTIVE)" : "POOL TABLE";
                            _modalPoolTableMapText.color = act ? Color.white : CartoonUITheme.SoftSlate;
                            Transform b = _modalPoolTableMapBg.transform.Find("MB_ComicBorder");
                            if (b != null && b.GetComponent<Image>() != null)
                                b.GetComponent<Image>().color = act ? CartoonUITheme.SunGold : CartoonUITheme.InkNavy;
                        }
                        if (_modalNukeDeskMapBg != null && _modalNukeDeskMapText != null)
                        {
                            _modalNukeDeskMapBg.gameObject.SetActive(!isRace);
                            bool act = !isPerModeRandMap && !isRace && curMap == ArenaMapType.NukeDeskArena;
                            _modalNukeDeskMapBg.color = act ? CartoonUITheme.HotCrimson : CartoonUITheme.NavyPanelMid;
                            _modalNukeDeskMapText.text = act ? "NUKE DESK  (ACTIVE)" : "NUKE DESK";
                            _modalNukeDeskMapText.color = act ? Color.white : CartoonUITheme.SoftSlate;
                            Transform b = _modalNukeDeskMapBg.transform.Find("MB_ComicBorder");
                            if (b != null && b.GetComponent<Image>() != null)
                                b.GetComponent<Image>().color = act ? CartoonUITheme.SunGold : CartoonUITheme.InkNavy;
                        }
                        if (_modalMapPackBadgeBg != null && _modalMapPackBadgeText != null)
                        {
                            _modalMapPackBadgeBg.color = isPerModeRandMap ? RandomAccentMagenta : CartoonUITheme.NavyPanelMid;
                            _modalMapPackBadgeText.text = isPerModeRandMap ? "RANDOM MAP  (ACTIVE)" : "RANDOM MAP";
                            _modalMapPackBadgeText.color = isPerModeRandMap ? Color.white : CartoonUITheme.SunGold;
                            Transform b = _modalMapPackBadgeBg.transform.Find("MB_ComicBorder");
                            if (b != null && b.GetComponent<Image>() != null)
                                b.GetComponent<Image>().color = isPerModeRandMap ? CartoonUITheme.SunGold : CartoonUITheme.InkNavy;
                        }
                    }
                }
                // F-259 / F-263: Center the clean 4+4 Race Mode map pills symmetrically while preserving the exact 7+7 Arena pill alignment!
                AlignModalMapPillX(_modalRoadMapBg,      isRace ? -273f : -492f);
                AlignModalMapPillX(_modalDerbyMapBg,     isRace ?  -91f : -328f);
                AlignModalMapPillX(_modalToiletMapBg,    isRace ?   91f : -164f);
                AlignModalMapPillX(_modalFallingMapBg,   isRace ?  273f :    0f);
                AlignModalMapPillX(_modalVolcanoMapBg,   164f);
                AlignModalMapPillX(_modalRooftopMapBg,   isRace ? -273f : -492f);
                AlignModalMapPillX(_modalPirateMapBg,   -328f);
                AlignModalMapPillX(_modalBuilderMapBg,   isRace ?  -91f : -164f);
                AlignModalMapPillX(_modalFryingPanMapBg, isRace ?   91f :    0f);
                AlignModalMapPillX(_modalMapPackBadgeBg, isRace ?  273f :  492f);
                if (_raceMapButtonBg != null && _raceMapButtonText != null)
                {
                    if (isPerModeRandMap)
                    {
                        _raceMapButtonBg.color = RandomAccentMagenta;
                        _raceMapButtonText.color = Color.white;
                        _raceMapButtonText.text = "MAP: RANDOM";
                    }
                    else
                    {
                        switch (curRaceMap)
                        {
                            case RaceMapType.ConstructionYard: _raceMapButtonBg.color = CartoonUITheme.HotOrange; break;
                            case RaceMapType.DesertCanyon:     _raceMapButtonBg.color = new Color(0.86f, 0.42f, 0.14f, 1f); break;
                            case RaceMapType.SnowCircuit:      _raceMapButtonBg.color = new Color(0.18f, 0.68f, 0.96f, 1f); break;
                            case RaceMapType.NeonCircuit:      _raceMapButtonBg.color = new Color(0.76f, 0.18f, 0.88f, 1f); break;
                            case RaceMapType.CustomCircuit:    _raceMapButtonBg.color = new Color(0.08f, 0.72f, 0.86f, 1f); break;
                            case RaceMapType.WipeoutCircuit:   _raceMapButtonBg.color = CartoonUITheme.HotCrimson; break;
                            case RaceMapType.KitchenCircuit:   _raceMapButtonBg.color = new Color(0.95f, 0.44f, 0.08f, 1f); break;
                            case RaceMapType.PinballCircuit:   _raceMapButtonBg.color = new Color(0.42f, 0.22f, 0.96f, 1f); break;
                            default:                           _raceMapButtonBg.color = CartoonUITheme.SunGold; break;
                        }
                        _raceMapButtonText.color = curRaceMap == RaceMapType.CoastalCircuit ? CartoonUITheme.InkNavy : Color.white;
                        _raceMapButtonText.text = "MAP: " + GameModeConfig.GetRaceMapDisplayName(curRaceMap);
                    }
                }
                if (_modalAiCountBg != null && _modalAiCountText != null)
                {
                    int aiCount = GameModeConfig.EffectiveAiPlayerCount;
                    _modalAiCountBg.color = aiCount == 0 ? CartoonUITheme.CoralRed : CartoonUITheme.SunGold;
                    _modalAiCountText.text = GameModeConfig.GetAiCountDisplayLabel(aiCount);
                    _modalAiCountText.color = aiCount == 0 ? Color.white : CartoonUITheme.InkNavy;
                }
            }
            else
            {
                if (_panelRect != null)
                    _panelRect.sizeDelta = hasSubRows ? new Vector2(780f, 108f) : new Vector2(780f, 68f);

                if (_lobbyMapButtonBg != null && _lobbyMapButtonText != null)
                {
                    if (isTournament)
                    {
                        _lobbyMapButtonBg.color = CartoonUITheme.SunGold;
                        _lobbyMapButtonText.text = LocalizationManager.TranslateText(TournamentEngine.GetCupPresetDisplayKey(GameModeConfig.CurrentTournamentCup));
                        _lobbyMapButtonText.color = CartoonUITheme.InkNavy;
                    }
                    else if (isRandom)
                    {
                        _lobbyMapButtonBg.color = CartoonUITheme.SunGold;
                        _lobbyMapButtonText.text = "MAP: RANDOM";
                        _lobbyMapButtonText.color = CartoonUITheme.InkNavy;
                    }
                    else if (mode == MatchMode.Scrap)
                    {
                        string diffWord = LocalizationManager.Get(ScrapCatalog.GetDifficulty(GameModeConfig.CurrentScrapDifficulty).LocalizationKey, GameModeConfig.CurrentScrapDifficulty.ToString().ToUpperInvariant());
                        _lobbyMapButtonBg.color = ScrapAccentRust;
                        _lobbyMapButtonText.text = diffWord;
                        _lobbyMapButtonText.color = Color.white;
                    }
                    else if (GameModeConfig.IsRandomMapEnabled)
                    {
                        _lobbyMapButtonBg.color = RandomAccentMagenta;
                        _lobbyMapButtonText.text = "MAP: RANDOM";
                        _lobbyMapButtonText.color = Color.white;
                    }
                    else if (mode == MatchMode.RaceMode)
                    {
                        RaceMapType rm = GameModeConfig.CurrentRaceMapType;
                        _lobbyMapButtonText.color = Color.white;
                        switch (rm)
                        {
                            case RaceMapType.ConstructionYard:
                                _lobbyMapButtonBg.color = CartoonUITheme.HotOrange;
                                _lobbyMapButtonText.text = "MAP: CONSTRUCTION"; break;
                            case RaceMapType.DesertCanyon:
                                _lobbyMapButtonBg.color = new Color(0.86f, 0.42f, 0.14f, 1f);
                                _lobbyMapButtonText.text = "MAP: DESERT CANYON"; break;
                            case RaceMapType.SnowCircuit:
                                _lobbyMapButtonBg.color = new Color(0.18f, 0.68f, 0.96f, 1f);
                                _lobbyMapButtonText.text = "MAP: ALPINE SNOW"; break;
                            case RaceMapType.NeonCircuit:
                                _lobbyMapButtonBg.color = new Color(0.76f, 0.18f, 0.88f, 1f);
                                _lobbyMapButtonText.text = "MAP: NEON SPEEDWAY"; break;
                            case RaceMapType.CustomCircuit:
                                _lobbyMapButtonBg.color = new Color(0.08f, 0.72f, 0.86f, 1f);
                                _lobbyMapButtonText.text = "MAP: CREATIVE CIRCUIT"; break;
                            case RaceMapType.WipeoutCircuit:
                                _lobbyMapButtonBg.color = CartoonUITheme.HotCrimson;
                                _lobbyMapButtonText.text = "MAP: WIPEOUT CARNIVAL"; break;
                            case RaceMapType.KitchenCircuit:
                                _lobbyMapButtonBg.color = new Color(0.95f, 0.44f, 0.08f, 1f);
                                _lobbyMapButtonText.text = "MAP: KITCHEN CHAOS"; break;
                            case RaceMapType.PinballCircuit:
                                _lobbyMapButtonBg.color = new Color(0.42f, 0.22f, 0.96f, 1f);
                                _lobbyMapButtonText.text = "MAP: PINBALL MADNESS"; break;
                            default:
                                _lobbyMapButtonBg.color = CartoonUITheme.Emerald;
                                _lobbyMapButtonText.text = "MAP: COASTAL"; break;
                        }
                    }
                    else
                    {
                        ArenaMapType curMap = GameModeConfig.CurrentMapType;
                        _lobbyMapButtonText.color = Color.white;
                        switch (curMap)
                        {
                            case ArenaMapType.FallingPlatforms:
                                _lobbyMapButtonBg.color = new Color(0.16f, 0.76f, 0.44f, 1f);
                                _lobbyMapButtonText.text = "MAP: PLATFORMS"; break;
                            case ArenaMapType.ToiletArena:
                                _lobbyMapButtonBg.color = new Color(0.10f, 0.72f, 0.88f, 1f);
                                _lobbyMapButtonText.text = "MAP: TOILET"; break;
                            case ArenaMapType.DerbyArena:
                                _lobbyMapButtonBg.color = CartoonUITheme.HotOrange;
                                _lobbyMapButtonText.text = "MAP: DERBY"; break;
                            case ArenaMapType.VolcanoArena:
                                _lobbyMapButtonBg.color = new Color(0.92f, 0.28f, 0.08f, 1f);
                                _lobbyMapButtonText.text = "MAP: VOLCANO"; break;
                            case ArenaMapType.IceArena:
                                _lobbyMapButtonBg.color = new Color(0.18f, 0.72f, 0.96f, 1f);
                                _lobbyMapButtonText.text = "MAP: ICE GLACIER"; break;
                            case ArenaMapType.RooftopArena:
                                _lobbyMapButtonBg.color = new Color(0.78f, 0.18f, 0.86f, 1f);
                                _lobbyMapButtonText.text = "MAP: NEON ROOFTOP"; break;
                            case ArenaMapType.PirateArena:
                                _lobbyMapButtonBg.color = new Color(0.66f, 0.40f, 0.14f, 1f);
                                _lobbyMapButtonText.text = "MAP: PIRATE"; break;
                            case ArenaMapType.BuilderArena:
                                _lobbyMapButtonBg.color = new Color(0.08f, 0.72f, 0.86f, 1f);
                                _lobbyMapButtonText.text = "MAP: CREATIVE"; break;
                            case ArenaMapType.FryingPanArena:
                                _lobbyMapButtonBg.color = new Color(0.95f, 0.44f, 0.08f, 1f);
                                _lobbyMapButtonText.text = "MAP: FRYING PAN"; break;
                            case ArenaMapType.PoolTableArena:
                                _lobbyMapButtonBg.color = new Color(0.08f, 0.58f, 0.30f, 1f);
                                _lobbyMapButtonText.text = "MAP: POOL TABLE"; break;
                            case ArenaMapType.SoccerArena:
                                _lobbyMapButtonBg.color = new Color(0.14f, 0.68f, 0.24f, 1f);
                                _lobbyMapButtonText.text = "MAP: SOCCER STADIUM"; break;
                            case ArenaMapType.NukeDeskArena:
                                _lobbyMapButtonBg.color = CartoonUITheme.HotCrimson;
                                _lobbyMapButtonText.text = "MAP: NUKE DESK"; break;
                            default:
                                _lobbyMapButtonBg.color = CartoonUITheme.Emerald;
                                _lobbyMapButtonText.text = "MAP: ROAD"; break;
                        }
                    }
                }

                if (_lobbyAiButtonBg != null && _lobbyAiButtonText != null)
                {
                    int aiCount = GameModeConfig.EffectiveAiPlayerCount;
                    if (GameModeConfig.IsScrapMode && aiCount == 0)
                    {
                        _lobbyAiButtonBg.color = CartoonUITheme.NavyPanelMid;
                        _lobbyAiButtonText.text = LocalizationManager.TranslateText("AI: AUTO");
                        _lobbyAiButtonText.color = CartoonUITheme.SunGold;
                    }
                    else
                    {
                        _lobbyAiButtonBg.color = aiCount == 0 ? CartoonUITheme.CoralRed : CartoonUITheme.SunGold;
                        _lobbyAiButtonText.text = aiCount == 0 ? "AI: OFF" : $"AI: {aiCount}";
                        _lobbyAiButtonText.color = aiCount == 0 ? Color.white : CartoonUITheme.InkNavy;
                    }
                }

                if (_modeButtonText != null)
                {
                    _modeButtonText.text = isTournament
                        ? $"<   {LocalizationManager.TranslateText("TOURNAMENT")}   >"
                        : (isRandom
                            ? "<   RANDOM   >"
                            : $"<   {GameModeConfig.GetModeDisplayName(mode)}   >");
                    _modeButtonText.color = isCrownRush ? CartoonUITheme.SunGold : Color.white;
                }

                if (_modeButtonBg != null)
                {
                    _modeButtonBg.color = isTournament
                        ? TournamentAccentGold
                        : (isRandom
                            ? RandomAccentMagenta
                            : (mode == MatchMode.Scrap
                                ? ScrapAccentRust
                                : (mode == MatchMode.RaceMode
                                    ? CartoonUITheme.Emerald
                                    : (isHotPotato
                                        ? CartoonUITheme.HotOrange
                                        : (isCrownRush ? CartoonUITheme.RoyalPurple : CartoonUITheme.ArcadeBlue)))));
                }

                if (_hotPotatoSettingsGroup != null)
                    _hotPotatoSettingsGroup.SetActive(false);

                if (_crownRushSettingsGroup != null)
                    _crownRushSettingsGroup.SetActive(isCrownRush);

                if (_tournamentSettingsGroup != null)
                    _tournamentSettingsGroup.SetActive(isTournament);

                RefreshLobbyFocusVisuals();
            }

            string roundsLabel = $"{LocalizationManager.TranslateText("ROUNDS")}: {GameModeConfig.TournamentRoundCount}";
            if (_tournamentRoundsButtonText != null)
                _tournamentRoundsButtonText.text = roundsLabel;
            if (_lobbyTournamentRoundsText != null)
                _lobbyTournamentRoundsText.text = roundsLabel;
            if (_tournamentCupButtonText != null)
                _tournamentCupButtonText.text = LocalizationManager.TranslateText(TournamentEngine.GetCupPresetDisplayKey(GameModeConfig.CurrentTournamentCup));

            if (_scrapDifficultyButtonText != null)
            {
                string diffWord = LocalizationManager.Get(ScrapCatalog.GetDifficulty(GameModeConfig.CurrentScrapDifficulty).LocalizationKey, GameModeConfig.CurrentScrapDifficulty.ToString().ToUpperInvariant());
                _scrapDifficultyButtonText.text = $"{LocalizationManager.TranslateText("DIFFICULTY")}: {diffWord}";
            }
            if (_scrapAlliesButtonText != null)
            {
                int scrapAi = GameModeConfig.ScrapAiPlayerCount;
                _scrapAlliesButtonText.text = LocalizationManager.TranslateText(GameModeConfig.GetScrapAiCountDisplayLabel(scrapAi));
                if (_scrapAlliesButtonBg != null)
                    _scrapAlliesButtonBg.color = scrapAi == 0 ? CartoonUITheme.NavyPanelMid : CartoonUITheme.SunGold;
                _scrapAlliesButtonText.color = scrapAi == 0 ? CartoonUITheme.SunGold : CartoonUITheme.InkNavy;
            }

            if (_ruleButtonText != null)
            {
                _ruleButtonText.text = GameModeConfig.HotPotatoRule == HotPotatoExplosionRule.EliminateHolder
                    ? "ON BOOM: ELIMINATE HOLDER"
                    : "ON BOOM: -1 LIFE (3 LIVES)";
            }

            if (_timerButtonText != null)
            {
                _timerButtonText.text = _isMainMenu
                    ? $"BOMB FUSE: {GameModeConfig.HotPotatoBombDuration:0}s"
                    : $"FUSE: {GameModeConfig.HotPotatoBombDuration:0}s";
            }

            if (_targetScoreButtonText != null)
            {
                _targetScoreButtonText.text = _isMainMenu
                    ? $"TARGET SCORE: {GameModeConfig.CrownRushTargetScore} PTS"
                    : $"GOAL: {GameModeConfig.CrownRushTargetScore} PTS";
            }

            if (_rankPillText != null && _rankPillBg != null)
            {
                var rankStore = CompetitiveRankStore.Shared;
                CompetitiveRankTier tier = rankStore.CurrentTier;
                string tierName = CompetitiveRankStore.GetTierName(tier);
                Color tierColor = CompetitiveRankStore.GetTierColor(tier);
                int rp = rankStore.Data.rating;
                int streak = rankStore.Data.winStreak;

                _rankPillBg.color = CartoonUITheme.NavyPanel;
                _rankPillText.color = tierColor;
                _rankPillText.text = streak >= 2
                    ? $"{tierName}  {rp} RP  |  {streak}x STREAK"
                    : $"{tierName} LEAGUE  |  {rp} RP";

                if (_rankProgressFill != null)
                {
                    float prog = CompetitiveRankStore.GetTierProgress01(rp);
                    _rankProgressFill.rectTransform.anchorMax = new Vector2(Mathf.Max(0.06f, prog), 1f);
                    _rankProgressFill.color = tierColor;
                }

                if (_rankNextGoalText != null)
                {
                    int nextThresh = CompetitiveRankStore.GetNextTierThreshold(rp);
                    _rankNextGoalText.text = tier == CompetitiveRankTier.Champion
                        ? "CHAMPION MAX LEAGUE!"
                        : $"NEXT LEAGUE: {nextThresh} RP";
                }
            }
        }
    }
}
