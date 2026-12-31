using System;
using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MotorBrawl.Engagement
{
    /// <summary>
    /// F-233: Cartoon Arcade Driver Career & Armory Hub UI.
    /// - Main Menu: Sleek top-left Driver Profile & XP Card (opens the 5-tab Career & Armory Hub).
    /// - Lobby: Compact top-left Career Pill aligned cleanly right next to the Back Button (zero overlap!).
    /// - Full 5-Tab Modal: CAREER & MISSIONS | TRAILS | UNDERGLOW | TITLES | MILESTONES.
    /// Fully EN/CA localized with zero leaked GPU materials.
    /// </summary>
    public sealed class ProgressionHubUI : MonoBehaviour
    {
        public static ProgressionHubUI Instance { get; private set; }
        public static bool IsAnyModalOpen => Instance != null && Instance.IsModalOpen;
        public static int LastModalClosedFrame { get; private set; } = -1;

        public enum HubTab
        {
            Career = 0,
            Trails = 1,
            Underglow = 2,
            Titles = 3,
            Milestones = 4
        }

        public bool IsModalOpen => _modalRoot != null && _modalRoot.activeSelf && !_modalFadingOut;
        public HubTab ActiveTab => _activeTab;
        public bool IsEntryWidgetVisible => _entryObj != null && _entryObj.activeSelf;

        private bool _isMainMenu;
        private MainMenuManageInputs _mainMenuInputs;
        private MenuFunctions _menuFunctions;
        private HubTab _activeTab = HubTab.Career;

        private GameObject _canvasObj;
        private GameObject _entryObj;
        private Image _entryLevelCircleBg;
        private TextMeshProUGUI _entryLevelText;
        private TextMeshProUGUI _entryHeadlineText;
        private TextMeshProUGUI _entryCoinsText;
        private Image _entryXpFill;
        private TextMeshProUGUI _entryXpLabel;
        private TextMeshProUGUI _entryFooterHint;

        private GameObject _modalRoot;
        private CanvasGroup _modalCg;
        private RectTransform _modalWindowRt;
        private float _modalAnimTimer;
        private bool _modalFadingOut;

        private TextMeshProUGUI _headerRibbonTitle;
        private TextMeshProUGUI _headerCoinsText;
        private TextMeshProUGUI _backBtnText;
        private readonly Image[] _tabBgs = new Image[5];
        private readonly TextMeshProUGUI[] _tabTexts = new TextMeshProUGUI[5];
        private Transform _contentRoot;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            CartoonUITheme.RefreshFontCache();
            _isMainMenu = SceneManager.GetActiveScene().name == "Menu";
            if (_isMainMenu)
            {
                _mainMenuInputs = FindObjectOfType<MainMenuManageInputs>();
                _menuFunctions = FindObjectOfType<MenuFunctions>();
            }

            BuildUI();
            RefreshAll();

            PlayerProgressionStore.Shared.OnProgressionChanged += RefreshAll;
            LocalizationManager.OnLanguageChanged += HandleLanguageChanged;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            PlayerProgressionStore.Shared.OnProgressionChanged -= RefreshAll;
            LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
            if (_canvasObj != null) Destroy(_canvasObj);
        }

        private void HandleLanguageChanged(GameLanguage _)
        {
            RefreshAll();
        }

        private void Update()
        {
            if (_modalRoot != null && _modalRoot.activeSelf)
            {
                if (_modalFadingOut)
                {
                    _modalAnimTimer += Time.unscaledDeltaTime;
                    float ft = Mathf.Clamp01(_modalAnimTimer / 0.15f);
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
                    float overshoot = 1f + Mathf.Sin(t * Mathf.PI) * 0.03f * (1f - t * 0.4f);
                    if (_modalCg != null) _modalCg.alpha = ease;
                    if (_modalWindowRt != null) _modalWindowRt.localScale = Vector3.one * (Mathf.Lerp(0.90f, 1f, ease) * overshoot);
                }
                else
                {
                    if (_modalCg != null && _modalCg.alpha < 1f) _modalCg.alpha = 1f;
                    if (_modalWindowRt != null && _modalWindowRt.localScale != Vector3.one) _modalWindowRt.localScale = Vector3.one;
                }
            }

            UpdateEntryVisibility();

            if (IsModalOpen)
            {
                bool close = Input.GetKeyDown(KeyCode.Escape)
                    || (UnityEngine.InputSystem.Gamepad.current != null
                        && UnityEngine.InputSystem.Gamepad.current.buttonEast.wasPressedThisFrame);
                if (close)
                    CloseModal();
            }
        }

        private void UpdateEntryVisibility()
        {
            if (_entryObj == null) return;
            bool blockedByOtherModal = MotorBrawl.Online.OnlineMenuUI.IsAnyModalOpen
                || MotorBrawl.Campaign.CampaignMenuUI.IsAnyModalOpen
                || MotorBrawl.Cosmetics.HatPickerLobbyUI.IsAnyGalleryOpen
                || IsModalOpen;

            bool show = !blockedByOtherModal;
            if (_isMainMenu)
            {
                bool splashFinished = _menuFunctions == null || _menuFunctions.IsReadyForInput;
                bool mainState = _mainMenuInputs == null || _mainMenuInputs.menuState == MainMenuManageInputs.MenuState.MAIN;
                bool modeMenuOpen = MotorBrawl.HotPotato.MainMenuModeSelectorUI.Instance != null
                    && MotorBrawl.HotPotato.MainMenuModeSelectorUI.Instance.IsModeMenuOpen;
                show = show && splashFinished && mainState && !modeMenuOpen;
            }

            if (_entryObj.activeSelf != show)
                _entryObj.SetActive(show);
        }

        public void OpenModal(HubTab initialTab = HubTab.Career)
        {
            if (_modalRoot == null) return;
            _activeTab = initialTab;
            _modalFadingOut = false;
            _modalAnimTimer = 0f;
            if (_modalCg != null) _modalCg.alpha = 0f;
            if (_modalWindowRt != null) _modalWindowRt.localScale = Vector3.one * 0.90f;
            _modalRoot.SetActive(true);
            RefreshAll();
            PlayClickSfx();
        }

        public void CloseModal()
        {
            if (_modalRoot == null || !IsModalOpen) return;
            LastModalClosedFrame = Time.frameCount;
            _modalFadingOut = true;
            _modalAnimTimer = 0f;
            PlayClickSfx();
        }

        public void SelectTab(HubTab tab)
        {
            _activeTab = tab;
            RefreshModalContent();
            PlayClickSfx();
        }

        private void BuildUI()
        {
            _canvasObj = new GameObject("ProgressionHubCanvas");
            Canvas canvas = _canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 34;

            CanvasScaler scaler = _canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _canvasObj.AddComponent<GraphicRaycaster>();

            if (_isMainMenu)
                BuildMainMenuEntryCard();
            else
                BuildLobbyEntryPill();

            BuildModal();
        }

        private void BuildMainMenuEntryCard()
        {
            _entryObj = new GameObject("DriverProfileEntryCard", typeof(RectTransform));
            _entryObj.transform.SetParent(_canvasObj.transform, false);
            RectTransform rt = _entryObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(18f, -10f);
            rt.sizeDelta = new Vector2(384f, 74f);

            Image bg = _entryObj.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(bg, CartoonUITheme.NavyPanel, pill: false, shadowOffsetY: -6f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);

            Button btn = _entryObj.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(() => OpenModal(HubTab.Career));
            CartoonUITheme.AttachButtonJuice(_entryObj, 1.03f);

            // Left Rank Level Medallion
            GameObject lvObj = new GameObject("LevelCircle", typeof(RectTransform));
            lvObj.transform.SetParent(_entryObj.transform, false);
            RectTransform lvRt = lvObj.GetComponent<RectTransform>();
            lvRt.anchorMin = new Vector2(0f, 0.5f);
            lvRt.anchorMax = new Vector2(0f, 0.5f);
            lvRt.pivot = new Vector2(0f, 0.5f);
            lvRt.anchoredPosition = new Vector2(10f, 0f);
            lvRt.sizeDelta = new Vector2(54f, 54f);
            _entryLevelCircleBg = lvObj.AddComponent<Image>();
            _entryLevelCircleBg.raycastTarget = false;
            CartoonUITheme.StyleComicCircle(_entryLevelCircleBg, CartoonUITheme.ArcadeBlue, -3f, true, CartoonUITheme.InkNavy);

            _entryLevelText = CartoonUITheme.CreateComicText("LevelTxt", lvObj.transform,
                Vector2.zero, Vector2.one, new Vector2(4f, 2f), new Vector2(-4f, -2f),
                "LV 1", 20f, Color.white, TextAlignmentOptions.Center, true, true);
            _entryLevelText.enableWordWrapping = false;
            _entryLevelText.enableAutoSizing = true;
            _entryLevelText.fontSizeMin = 12f;
            _entryLevelText.fontSizeMax = 20f;
            _entryLevelText.raycastTarget = false;

            // Top line: Rank + Equipped Title
            _entryHeadlineText = CartoonUITheme.CreateComicText("DriverHeadline", _entryObj.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(74f, -30f), new Vector2(-102f, -5f),
                "ROOKIE · ROOKIE DRIVER", 16f, CartoonUITheme.CreamCard, TextAlignmentOptions.MidlineLeft, true, false);
            _entryHeadlineText.enableWordWrapping = false;
            _entryHeadlineText.enableAutoSizing = true;
            _entryHeadlineText.fontSizeMin = 12f;
            _entryHeadlineText.fontSizeMax = 17.5f;
            _entryHeadlineText.raycastTarget = false;

            // Top-right Gold Coin pill
            GameObject coinPill = new GameObject("CoinPill", typeof(RectTransform));
            coinPill.transform.SetParent(_entryObj.transform, false);
            RectTransform cpRt = coinPill.GetComponent<RectTransform>();
            cpRt.anchorMin = new Vector2(1f, 1f);
            cpRt.anchorMax = new Vector2(1f, 1f);
            cpRt.pivot = new Vector2(1f, 1f);
            cpRt.anchoredPosition = new Vector2(-10f, -7f);
            cpRt.sizeDelta = new Vector2(88f, 22f);
            Image cpBg = coinPill.AddComponent<Image>();
            cpBg.raycastTarget = false;
            CartoonUITheme.StyleComicBox(cpBg, CartoonUITheme.SunGold, pill: true, shadowOffsetY: -2f, addInkBorder: true);
            _entryCoinsText = CartoonUITheme.CreateComicText("CoinTxt", coinPill.transform,
                Vector2.zero, Vector2.one, new Vector2(6f, 0f), new Vector2(-6f, 0f),
                "100 C", 15f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center, true, false);
            _entryCoinsText.enableWordWrapping = false;
            _entryCoinsText.enableAutoSizing = true;
            _entryCoinsText.fontSizeMin = 11f;
            _entryCoinsText.fontSizeMax = 15f;
            _entryCoinsText.raycastTarget = false;

            // Middle XP Progress Bar
            GameObject track = new GameObject("XpTrack", typeof(RectTransform));
            track.transform.SetParent(_entryObj.transform, false);
            RectTransform trRt = track.GetComponent<RectTransform>();
            trRt.anchorMin = new Vector2(0f, 1f);
            trRt.anchorMax = new Vector2(1f, 1f);
            trRt.pivot = new Vector2(0.5f, 1f);
            trRt.offsetMin = new Vector2(74f, -49f);
            trRt.offsetMax = new Vector2(-12f, -33f);
            Image trackImg = track.AddComponent<Image>();
            trackImg.raycastTarget = false;

            GameObject fill = new GameObject("XpFill", typeof(RectTransform));
            fill.transform.SetParent(track.transform, false);
            RectTransform fRt = fill.GetComponent<RectTransform>();
            fRt.anchorMin = new Vector2(0f, 0f);
            fRt.anchorMax = new Vector2(0.35f, 1f);
            fRt.offsetMin = new Vector2(2f, 2f);
            fRt.offsetMax = new Vector2(-2f, -2f);
            _entryXpFill = fill.AddComponent<Image>();
            _entryXpFill.raycastTarget = false;
            CartoonUITheme.StyleProgressBar(trackImg, _entryXpFill, CartoonUITheme.NavyDeep, CartoonUITheme.ArcadeBlue, 20f);

            _entryXpLabel = CartoonUITheme.CreateComicText("XpLabel", track.transform,
                Vector2.zero, Vector2.one, new Vector2(6f, 0f), new Vector2(-6f, 0f),
                "0 / 250 XP", 13.5f, Color.white, TextAlignmentOptions.Center, true, false);
            _entryXpLabel.enableWordWrapping = false;
            _entryXpLabel.raycastTarget = false;

            // Bottom hint row
            _entryFooterHint = CartoonUITheme.CreateComicText("FooterHint", _entryObj.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(74f, 4f), new Vector2(-12f, 22f),
                "CAREER & ARMORY  ·  3 CONTRACTS", 13.5f, CartoonUITheme.SunGold, TextAlignmentOptions.MidlineLeft, true, false);
            _entryFooterHint.enableWordWrapping = false;
            _entryFooterHint.enableAutoSizing = true;
            _entryFooterHint.fontSizeMin = 11f;
            _entryFooterHint.fontSizeMax = 14.5f;
            _entryFooterHint.raycastTarget = false;

            Transform border = _entryObj.transform.Find("MB_ComicBorder");
            if (border != null) border.SetAsLastSibling();
        }

        private void BuildLobbyEntryPill()
        {
            _entryObj = new GameObject("LobbyCareerPill", typeof(RectTransform));
            _entryObj.transform.SetParent(_canvasObj.transform, false);
            RectTransform rt = _entryObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(202f, -14f);
            rt.sizeDelta = new Vector2(288f, 58f);

            Image bg = _entryObj.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(bg, CartoonUITheme.NavyPanel, pill: true, shadowOffsetY: -5f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);

            Button btn = _entryObj.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(() => OpenModal(HubTab.Career));
            CartoonUITheme.AttachButtonJuice(_entryObj, 1.04f);

            GameObject lvObj = new GameObject("LevelCircle", typeof(RectTransform));
            lvObj.transform.SetParent(_entryObj.transform, false);
            RectTransform lvRt = lvObj.GetComponent<RectTransform>();
            lvRt.anchorMin = new Vector2(0f, 0.5f);
            lvRt.anchorMax = new Vector2(0f, 0.5f);
            lvRt.pivot = new Vector2(0f, 0.5f);
            lvRt.anchoredPosition = new Vector2(10f, 0f);
            lvRt.sizeDelta = new Vector2(44f, 44f);
            _entryLevelCircleBg = lvObj.AddComponent<Image>();
            _entryLevelCircleBg.raycastTarget = false;
            CartoonUITheme.StyleComicCircle(_entryLevelCircleBg, CartoonUITheme.ArcadeBlue, -2f, true, CartoonUITheme.InkNavy);

            _entryLevelText = CartoonUITheme.CreateComicText("LevelTxt", lvObj.transform,
                Vector2.zero, Vector2.one, new Vector2(2f, 0f), new Vector2(-2f, 0f),
                "LV 1", 14.5f, Color.white, TextAlignmentOptions.Center, true, false);
            _entryLevelText.enableWordWrapping = false;
            _entryLevelText.enableAutoSizing = true;
            _entryLevelText.fontSizeMin = 10f;
            _entryLevelText.fontSizeMax = 14.5f;
            _entryLevelText.raycastTarget = false;

            _entryHeadlineText = CartoonUITheme.CreateComicText("LobbyCareerLabel", _entryObj.transform,
                new Vector2(0f, 0.42f), new Vector2(1f, 1f), new Vector2(62f, 0f), new Vector2(-14f, -4f),
                "CAREER & ARMORY", 16f, CartoonUITheme.SunGold, TextAlignmentOptions.MidlineLeft, true, false);
            _entryHeadlineText.enableWordWrapping = false;
            _entryHeadlineText.enableAutoSizing = true;
            _entryHeadlineText.fontSizeMin = 11.5f;
            _entryHeadlineText.fontSizeMax = 16f;
            _entryHeadlineText.raycastTarget = false;

            // Slim bottom XP strip
            GameObject track = new GameObject("XpTrack", typeof(RectTransform));
            track.transform.SetParent(_entryObj.transform, false);
            RectTransform trRt = track.GetComponent<RectTransform>();
            trRt.anchorMin = new Vector2(0f, 0f);
            trRt.anchorMax = new Vector2(1f, 0f);
            trRt.offsetMin = new Vector2(62f, 9f);
            trRt.offsetMax = new Vector2(-18f, 19f);
            Image trackImg = track.AddComponent<Image>();
            trackImg.raycastTarget = false;

            GameObject fill = new GameObject("XpFill", typeof(RectTransform));
            fill.transform.SetParent(track.transform, false);
            RectTransform fRt = fill.GetComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = new Vector2(0.35f, 1f);
            fRt.offsetMin = new Vector2(1f, 1f);
            fRt.offsetMax = new Vector2(-1f, -1f);
            _entryXpFill = fill.AddComponent<Image>();
            _entryXpFill.raycastTarget = false;
            CartoonUITheme.StyleProgressBar(trackImg, _entryXpFill, CartoonUITheme.NavyDeep, CartoonUITheme.ArcadeBlue, 10f);

            Transform border = _entryObj.transform.Find("MB_ComicBorder");
            if (border != null) border.SetAsLastSibling();
        }

        private void BuildModal()
        {
            _modalRoot = new GameObject("CareerArmoryModal", typeof(RectTransform));
            _modalRoot.transform.SetParent(_canvasObj.transform, false);
            RectTransform bRt = _modalRoot.GetComponent<RectTransform>();
            bRt.anchorMin = Vector2.zero;
            bRt.anchorMax = Vector2.one;
            bRt.offsetMin = Vector2.zero;
            bRt.offsetMax = Vector2.zero;
            _modalCg = _modalRoot.AddComponent<CanvasGroup>();
            Image backdrop = _modalRoot.AddComponent<Image>();
            backdrop.color = new Color(0.03f, 0.02f, 0.09f, 0.86f);

            GameObject window = new GameObject("Window", typeof(RectTransform));
            window.transform.SetParent(_modalRoot.transform, false);
            _modalWindowRt = window.GetComponent<RectTransform>();
            _modalWindowRt.anchorMin = new Vector2(0.5f, 0.5f);
            _modalWindowRt.anchorMax = new Vector2(0.5f, 0.5f);
            _modalWindowRt.pivot = new Vector2(0.5f, 0.5f);
            _modalWindowRt.sizeDelta = new Vector2(1180f, 708f);
            Image winBg = window.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(winBg, CartoonUITheme.NavyPanel, pill: false, shadowOffsetY: -12f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);

            // Top centered title ribbon
            GameObject ribbon = new GameObject("HeaderRibbon", typeof(RectTransform));
            ribbon.transform.SetParent(window.transform, false);
            RectTransform ribRt = ribbon.GetComponent<RectTransform>();
            ribRt.anchorMin = new Vector2(0.5f, 1f);
            ribRt.anchorMax = new Vector2(0.5f, 1f);
            ribRt.pivot = new Vector2(0.5f, 0.5f);
            ribRt.anchoredPosition = new Vector2(0f, 2f);
            ribRt.sizeDelta = new Vector2(520f, 56f);
            Image ribBg = ribbon.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(ribBg, CartoonUITheme.RoyalPurple, pill: true, shadowOffsetY: -5f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);

            _headerRibbonTitle = CartoonUITheme.CreateComicText("RibbonTitle", ribbon.transform,
                Vector2.zero, Vector2.one, new Vector2(16f, 0f), new Vector2(-16f, 0f),
                "CAREER & ARMORY", 27f, Color.white, TextAlignmentOptions.Center, true, true);

            // Top-left live Gold Coins pill
            GameObject coinBar = new GameObject("HeaderCoinsPill", typeof(RectTransform));
            coinBar.transform.SetParent(window.transform, false);
            RectTransform cbRt = coinBar.GetComponent<RectTransform>();
            cbRt.anchorMin = new Vector2(0f, 1f);
            cbRt.anchorMax = new Vector2(0f, 1f);
            cbRt.pivot = new Vector2(0f, 1f);
            cbRt.anchoredPosition = new Vector2(26f, -18f);
            cbRt.sizeDelta = new Vector2(214f, 40f);
            Image cbBg = coinBar.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(cbBg, CartoonUITheme.SunGold, pill: true, shadowOffsetY: -4f, addInkBorder: true);
            _headerCoinsText = CartoonUITheme.CreateComicText("CoinsValue", coinBar.transform,
                Vector2.zero, Vector2.one, new Vector2(12f, 0f), new Vector2(-12f, 0f),
                "COINS: 100", 18.5f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center, true, false);
            _headerCoinsText.enableWordWrapping = false;
            _headerCoinsText.enableAutoSizing = true;
            _headerCoinsText.fontSizeMin = 13f;
            _headerCoinsText.fontSizeMax = 18.5f;

            // Top-right BACK button
            CartoonUITheme.CreateComicButton("CloseHubBtn", window.transform,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-26f, -18f), new Vector2(132f, 40f),
                CartoonUITheme.CoralRed, "BACK", 18.5f, Color.white,
                CloseModal, out _, out _backBtnText, pill: true, shadowY: -4f);

            // 5 Tab bar
            GameObject tabRow = new GameObject("TabRow", typeof(RectTransform));
            tabRow.transform.SetParent(window.transform, false);
            RectTransform trRt = tabRow.GetComponent<RectTransform>();
            trRt.anchorMin = new Vector2(0f, 1f);
            trRt.anchorMax = new Vector2(1f, 1f);
            trRt.offsetMin = new Vector2(26f, -118f);
            trRt.offsetMax = new Vector2(-26f, -72f);
            HorizontalLayoutGroup hlg = tabRow.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            for (int i = 0; i < 5; i++)
            {
                HubTab tab = (HubTab)i;
                GameObject tbObj = new GameObject($"TabBtn_{tab}", typeof(RectTransform));
                tbObj.transform.SetParent(tabRow.transform, false);
                Image tbBg = tbObj.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(tbBg, CartoonUITheme.NavyPanelMid, pill: true, shadowOffsetY: -3f, addInkBorder: true);
                Button btn = tbObj.AddComponent<Button>();
                btn.targetGraphic = tbBg;
                btn.onClick.AddListener(() => SelectTab(tab));
                CartoonUITheme.AttachButtonJuice(tbObj, 1.03f);

                TextMeshProUGUI lbl = CartoonUITheme.CreateComicText("Label", tbObj.transform,
                    Vector2.zero, Vector2.one, new Vector2(8f, 0f), new Vector2(-8f, 0f),
                    tab.ToString().ToUpperInvariant(), 17.5f, Color.white, TextAlignmentOptions.Center, true, false);
                lbl.enableWordWrapping = false;
                lbl.enableAutoSizing = true;
                lbl.fontSizeMin = 12f;
                lbl.fontSizeMax = 17.5f;

                _tabBgs[i] = tbBg;
                _tabTexts[i] = lbl;
            }

            // Tab content root (1128 x 558 workspace)
            GameObject content = new GameObject("ContentRoot", typeof(RectTransform));
            content.transform.SetParent(window.transform, false);
            RectTransform cRt = content.GetComponent<RectTransform>();
            cRt.anchorMin = Vector2.zero;
            cRt.anchorMax = Vector2.one;
            cRt.offsetMin = new Vector2(26f, 22f);
            cRt.offsetMax = new Vector2(-26f, -128f);
            _contentRoot = content.transform;

            Transform wBorder = window.transform.Find("MB_ComicBorder");
            if (wBorder != null) wBorder.SetAsLastSibling();
            ribbon.transform.SetAsLastSibling();

            _modalRoot.SetActive(false);
        }

        private void RefreshAll()
        {
            RefreshEntryWidget();
            RefreshModalChrome();
            if (_modalRoot != null && _modalRoot.activeSelf)
                RefreshModalContent();
        }

        private void RefreshEntryWidget()
        {
            PlayerProgressionStore store = PlayerProgressionStore.Shared;
            Color rankCol = PlayerProgressionStore.GetCareerRankColor(store.Level, store.Prestige);
            bool brightRank = IsBright(rankCol);
            string lvStr = PlayerProgressionStore.FormatLevelBadge(store.Level, store.Prestige);

            if (_entryLevelCircleBg != null) _entryLevelCircleBg.color = rankCol;
            if (_entryLevelText != null)
            {
                _entryLevelText.text = lvStr;
                _entryLevelText.color = brightRank ? CartoonUITheme.InkNavy : Color.white;
            }

            if (_entryXpFill != null)
            {
                RectTransform fRt = _entryXpFill.rectTransform;
                float pct = Mathf.Max(0.04f, store.CurrentLevelProgress01);
                fRt.anchorMax = new Vector2(pct, 1f);
            }

            string coinsWord = LocalizationManager.Get("prog.coins_short", "C");
            if (_isMainMenu)
            {
                string rankName = PlayerProgressionStore.GetCareerRankLabel(store.Level, store.Prestige);
                string titleName = PlayerProgressionStore.GetLocalizedTitle(store.EquippedTitle).ToUpperInvariant();
                if (_entryHeadlineText != null)
                    _entryHeadlineText.text = $"{rankName}  ·  {titleName}";
                if (_entryCoinsText != null)
                    _entryCoinsText.text = $"{store.Coins} {coinsWord}";
                if (_entryXpLabel != null)
                {
                    _entryXpLabel.text = store.CanPrestige
                        ? LocalizationManager.Get("prog.max_level_prestige", "MAX LV · PRESTIGE READY!")
                        : $"{store.Data.xpInLevel} / {store.XpRequiredForCurrentLevel} XP";
                }
                if (_entryFooterHint != null)
                {
                    string cta = LocalizationManager.Get("prog.entry_cta", "CAREER & ARMORY");
                    string miss = LocalizationManager.Get("prog.contracts_short", "3 MISSIONS");
                    _entryFooterHint.text = $"{cta}  ·  {miss}";
                }
            }
            else
            {
                string cta = LocalizationManager.Get("prog.lobby_pill", "CAREER");
                if (_entryHeadlineText != null)
                    _entryHeadlineText.text = $"{cta}  ·  {store.Coins} {coinsWord}";
            }
        }

        private void RefreshModalChrome()
        {
            PlayerProgressionStore store = PlayerProgressionStore.Shared;
            if (_headerRibbonTitle != null)
                _headerRibbonTitle.text = LocalizationManager.Get("prog.hub_title", "CAREER & ARMORY");
            if (_headerCoinsText != null)
                _headerCoinsText.text = string.Format(LocalizationManager.Get("prog.coins_fmt", "COINS: {0}"), store.Coins);
            if (_backBtnText != null)
                _backBtnText.text = LocalizationManager.Get("prog.back", "BACK");

            string[] tabLabels =
            {
                LocalizationManager.Get("prog.tab.career", "CAREER"),
                LocalizationManager.Get("prog.tab.trails", "TRAILS"),
                LocalizationManager.Get("prog.tab.underglow", "UNDERGLOW"),
                LocalizationManager.Get("prog.tab.titles", "TITLES"),
                LocalizationManager.Get("prog.tab.milestones", "MILESTONES")
            };

            for (int i = 0; i < 5; i++)
            {
                bool selected = (int)_activeTab == i;
                if (_tabBgs[i] != null)
                    _tabBgs[i].color = selected ? CartoonUITheme.SunGold : CartoonUITheme.NavyPanelMid;
                if (_tabTexts[i] != null)
                {
                    _tabTexts[i].text = tabLabels[i];
                    _tabTexts[i].color = selected ? CartoonUITheme.InkNavy : Color.white;
                }
            }
        }

        private void RefreshModalContent()
        {
            RefreshModalChrome();
            if (_contentRoot == null) return;
            for (int i = _contentRoot.childCount - 1; i >= 0; i--)
                Destroy(_contentRoot.GetChild(i).gameObject);

            switch (_activeTab)
            {
                case HubTab.Career: BuildCareerTab(); break;
                case HubTab.Trails: BuildTrailsTab(); break;
                case HubTab.Underglow: BuildUnderglowTab(); break;
                case HubTab.Titles: BuildTitlesTab(); break;
                case HubTab.Milestones: BuildMilestonesTab(); break;
            }
        }

        private void BuildCareerTab()
        {
            PlayerProgressionStore store = PlayerProgressionStore.Shared;
            PlayerProgressionData d = store.Data;
            Color rankCol = PlayerProgressionStore.GetCareerRankColor(store.Level, store.Prestige);
            bool brightRank = IsBright(rankCol);
            TitleDefinition titleDef = PlayerProgressionStore.GetTitleDef(store.EquippedTitle);
            bool brightTitle = IsBright(titleDef.BannerColor);

            // LEFT COLUMN: Driver Career Card
            GameObject leftCol = new GameObject("DriverProfileColumn", typeof(RectTransform));
            leftCol.transform.SetParent(_contentRoot, false);
            RectTransform lRt = leftCol.GetComponent<RectTransform>();
            lRt.anchorMin = new Vector2(0f, 0f);
            lRt.anchorMax = new Vector2(0.42f, 1f);
            lRt.offsetMin = Vector2.zero;
            lRt.offsetMax = new Vector2(-10f, 0f);
            Image lBg = leftCol.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(lBg, CartoonUITheme.CreamCard, pill: false, shadowOffsetY: -6f, addInkBorder: true);

            // Hero Level Medallion
            GameObject med = new GameObject("HeroLevelCircle", typeof(RectTransform));
            med.transform.SetParent(leftCol.transform, false);
            RectTransform mRt = med.GetComponent<RectTransform>();
            mRt.anchorMin = new Vector2(0f, 1f);
            mRt.anchorMax = new Vector2(0f, 1f);
            mRt.pivot = new Vector2(0f, 1f);
            mRt.anchoredPosition = new Vector2(20f, -20f);
            mRt.sizeDelta = new Vector2(96f, 96f);
            Image mImg = med.AddComponent<Image>();
            CartoonUITheme.StyleComicCircle(mImg, rankCol, -4f, true, CartoonUITheme.InkNavy);
            TextMeshProUGUI mTxt = CartoonUITheme.CreateComicText("HeroLvTxt", med.transform,
                Vector2.zero, Vector2.one, new Vector2(6f, 4f), new Vector2(-6f, -4f),
                PlayerProgressionStore.FormatLevelBadge(store.Level, store.Prestige), 25f,
                brightRank ? CartoonUITheme.InkNavy : Color.white, TextAlignmentOptions.Center, true, !brightRank);
            mTxt.enableWordWrapping = false;
            mTxt.enableAutoSizing = true;
            mTxt.fontSizeMin = 14f;
            mTxt.fontSizeMax = 25f;

            // Rank label + Prestige badge
            string rankLine = store.Prestige > 0
                ? $"{PlayerProgressionStore.GetCareerRankLabel(store.Level, store.Prestige)}  [P{store.Prestige} +{store.Prestige * 15}% XP]"
                : PlayerProgressionStore.GetCareerRankLabel(store.Level, store.Prestige);
            TextMeshProUGUI rankTxt = CartoonUITheme.CreateComicText("RankLine", leftCol.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(130f, -56f), new Vector2(-18f, -20f),
                rankLine, 22f, CartoonUITheme.InkNavy, TextAlignmentOptions.MidlineLeft, true, false);
            rankTxt.enableWordWrapping = false;
            rankTxt.enableAutoSizing = true;
            rankTxt.fontSizeMin = 14f;
            rankTxt.fontSizeMax = 22f;

            // Equipped Driver Title pill
            GameObject titlePill = new GameObject("EquippedTitlePill", typeof(RectTransform));
            titlePill.transform.SetParent(leftCol.transform, false);
            RectTransform tpRt = titlePill.GetComponent<RectTransform>();
            tpRt.anchorMin = new Vector2(0f, 1f);
            tpRt.anchorMax = new Vector2(1f, 1f);
            tpRt.offsetMin = new Vector2(130f, -98f);
            tpRt.offsetMax = new Vector2(-18f, -62f);
            Image tpBg = titlePill.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(tpBg, titleDef.BannerColor, pill: true, shadowOffsetY: -3f, addInkBorder: true);
            TextMeshProUGUI tpTxt = CartoonUITheme.CreateComicText("TitleName", titlePill.transform,
                Vector2.zero, Vector2.one, new Vector2(10f, 0f), new Vector2(-10f, 0f),
                PlayerProgressionStore.GetLocalizedTitle(store.EquippedTitle).ToUpperInvariant(), 16.5f,
                brightTitle ? CartoonUITheme.InkNavy : Color.white, TextAlignmentOptions.Center, true, !brightTitle);
            tpTxt.enableWordWrapping = false;
            tpTxt.enableAutoSizing = true;
            tpTxt.fontSizeMin = 11.5f;
            tpTxt.fontSizeMax = 16.5f;

            // XP Progress Bar
            GameObject xpTrack = new GameObject("HeroXpTrack", typeof(RectTransform));
            xpTrack.transform.SetParent(leftCol.transform, false);
            RectTransform xtRt = xpTrack.GetComponent<RectTransform>();
            xtRt.anchorMin = new Vector2(0f, 1f);
            xtRt.anchorMax = new Vector2(1f, 1f);
            xtRt.offsetMin = new Vector2(20f, -158f);
            xtRt.offsetMax = new Vector2(-20f, -130f);
            Image xtImg = xpTrack.AddComponent<Image>();

            GameObject xpFill = new GameObject("HeroXpFill", typeof(RectTransform));
            xpFill.transform.SetParent(xpTrack.transform, false);
            RectTransform xfRt = xpFill.GetComponent<RectTransform>();
            xfRt.anchorMin = Vector2.zero;
            xfRt.anchorMax = new Vector2(Mathf.Max(0.04f, store.CurrentLevelProgress01), 1f);
            xfRt.offsetMin = new Vector2(2f, 2f);
            xfRt.offsetMax = new Vector2(-2f, -2f);
            Image xfImg = xpFill.AddComponent<Image>();
            CartoonUITheme.StyleProgressBar(xtImg, xfImg, CartoonUITheme.NavyDeep, CartoonUITheme.ArcadeBlue, 28f);

            string xpStr = store.CanPrestige
                ? LocalizationManager.Get("prog.max_level_prestige", "MAX LV · PRESTIGE READY!")
                : $"{d.xpInLevel} / {store.XpRequiredForCurrentLevel} XP  ({Mathf.RoundToInt(store.CurrentLevelProgress01 * 100f)}%)";
            CartoonUITheme.CreateComicText("HeroXpText", xpTrack.transform,
                Vector2.zero, Vector2.one, new Vector2(8f, 0f), new Vector2(-8f, 0f),
                xpStr, 15.5f, Color.white, TextAlignmentOptions.Center, true, false);

            // Next Unlock Teaser Banner
            GameObject nextBox = new GameObject("NextUnlockTeaser", typeof(RectTransform));
            nextBox.transform.SetParent(leftCol.transform, false);
            RectTransform nbRt = nextBox.GetComponent<RectTransform>();
            nbRt.anchorMin = new Vector2(0f, 1f);
            nbRt.anchorMax = new Vector2(1f, 1f);
            nbRt.offsetMin = new Vector2(20f, -206f);
            nbRt.offsetMax = new Vector2(-20f, -168f);
            Image nbImg = nextBox.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(nbImg, CartoonUITheme.NavyPanelMid, pill: true, shadowOffsetY: -2f, addInkBorder: true);
            TextMeshProUGUI nbTxt = CartoonUITheme.CreateComicText("NextTxt", nextBox.transform,
                Vector2.zero, Vector2.one, new Vector2(12f, 0f), new Vector2(-12f, 0f),
                store.GetNextLevelUnlockTeaser(), 15f, CartoonUITheme.SunGold, TextAlignmentOptions.Center, true, false);
            nbTxt.enableWordWrapping = false;
            nbTxt.enableAutoSizing = true;
            nbTxt.fontSizeMin = 11f;
            nbTxt.fontSizeMax = 15f;

            // Career Stats 2x2 Grid
            GameObject statsGrid = new GameObject("StatsGrid", typeof(RectTransform));
            statsGrid.transform.SetParent(leftCol.transform, false);
            RectTransform sgRt = statsGrid.GetComponent<RectTransform>();
            sgRt.anchorMin = new Vector2(0f, 0f);
            sgRt.anchorMax = new Vector2(1f, 1f);
            sgRt.offsetMin = new Vector2(20f, 92f);
            sgRt.offsetMax = new Vector2(-20f, -220f);
            GridLayoutGroup glg = statsGrid.AddComponent<GridLayoutGroup>();
            glg.cellSize = new Vector2(205f, 108f);
            glg.spacing = new Vector2(12f, 12f);
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 2;

            CreateStatCard(statsGrid.transform, LocalizationManager.Get("prog.stat.matches", "MATCHES / WINS"), $"{d.totalMatches} / {d.totalWins}", CartoonUITheme.ArcadeBlueDark);
            CreateStatCard(statsGrid.transform, LocalizationManager.Get("prog.stat.streak", "WIN STREAK (BEST)"), $"{d.currentWinStreak}  ({d.bestWinStreak})", CartoonUITheme.HotOrange);
            CreateStatCard(statsGrid.transform, LocalizationManager.Get("prog.stat.kos", "KNOCKOUTS"), d.totalEliminations.ToString(), CartoonUITheme.CoralRed);
            CreateStatCard(statsGrid.transform, LocalizationManager.Get("prog.stat.contracts", "CONTRACTS / WAVES"), $"{d.contractsCompleted} / {d.totalScrapWaves}", CartoonUITheme.EmeraldDark);

            // Bottom Prestige Action / Info Button
            bool canPrestige = store.CanPrestige;
            string prestigeLabel = canPrestige
                ? LocalizationManager.Get("prog.prestige_btn", "PRESTIGE NOW! (+15% XP & +500 C)")
                : LocalizationManager.Get("prog.prestige_locked", "PRESTIGE AT LV 50 (+15% XP FOREVER)");
            Button pBtn = CartoonUITheme.CreateComicButton("PrestigeBtn", leftCol.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 18f), new Vector2(-40f, 56f),
                canPrestige ? CartoonUITheme.SunGold : CartoonUITheme.NavyPanelMid,
                prestigeLabel, 16.5f, canPrestige ? CartoonUITheme.InkNavy : CartoonUITheme.SoftSlate,
                () =>
                {
                    if (store.TryPrestige())
                        PlayUnlockSfx();
                },
                out _, out TextMeshProUGUI pBtnTxt, pill: true, shadowY: -4f);
            pBtn.interactable = canPrestige;
            if (pBtnTxt != null)
            {
                pBtnTxt.enableWordWrapping = false;
                pBtnTxt.enableAutoSizing = true;
                pBtnTxt.fontSizeMin = 11.5f;
                pBtnTxt.fontSizeMax = 16.5f;
            }

            Transform lBorder = leftCol.transform.Find("MB_ComicBorder");
            if (lBorder != null) lBorder.SetAsLastSibling();

            // RIGHT-TOP: Active Contracts (3 mission cards)
            GameObject contractsBox = new GameObject("ContractsPanel", typeof(RectTransform));
            contractsBox.transform.SetParent(_contentRoot, false);
            RectTransform cRt = contractsBox.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.43f, 0.44f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.offsetMin = new Vector2(10f, 8f);
            cRt.offsetMax = Vector2.zero;
            Image cBg = contractsBox.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(cBg, CartoonUITheme.NavyPanelMid, pill: false, shadowOffsetY: -6f, addInkBorder: true);

            CartoonUITheme.CreateComicText("ContractsHeader", contractsBox.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(18f, -44f), new Vector2(-18f, -8f),
                LocalizationManager.Get("prog.contracts_header", "ACTIVE CONTRACTS (PLAY ANY MODE)"),
                19.5f, CartoonUITheme.SunGold, TextAlignmentOptions.MidlineLeft, true, true);

            GameObject listObj = new GameObject("ContractCards", typeof(RectTransform));
            listObj.transform.SetParent(contractsBox.transform, false);
            RectTransform lcRt = listObj.GetComponent<RectTransform>();
            lcRt.anchorMin = Vector2.zero;
            lcRt.anchorMax = Vector2.one;
            lcRt.offsetMin = new Vector2(14f, 12f);
            lcRt.offsetMax = new Vector2(-14f, -48f);
            VerticalLayoutGroup vlg = listObj.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 8f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = true;

            for (int i = 0; i < d.activeContracts.Count; i++)
            {
                BuildContractRow(listObj.transform, i, d.activeContracts[i], store);
            }

            Transform cBorder = contractsBox.transform.Find("MB_ComicBorder");
            if (cBorder != null) cBorder.SetAsLastSibling();

            // RIGHT-BOTTOM: 5 Mode Mastery Tracks
            GameObject masteryBox = new GameObject("MasteryPanel", typeof(RectTransform));
            masteryBox.transform.SetParent(_contentRoot, false);
            RectTransform maRt = masteryBox.GetComponent<RectTransform>();
            maRt.anchorMin = new Vector2(0.43f, 0f);
            maRt.anchorMax = new Vector2(1f, 0.44f);
            maRt.offsetMin = new Vector2(10f, 0f);
            maRt.offsetMax = new Vector2(0f, -8f);
            Image maBg = masteryBox.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(maBg, CartoonUITheme.NavyPanelMid, pill: false, shadowOffsetY: -6f, addInkBorder: true);

            CartoonUITheme.CreateComicText("MasteryHeader", masteryBox.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(18f, -40f), new Vector2(-18f, -6f),
                LocalizationManager.Get("prog.mastery_header", "MODE MASTERY RANKS"),
                18.5f, CartoonUITheme.ArcadeBlue, TextAlignmentOptions.MidlineLeft, true, true);

            GameObject mList = new GameObject("MasteryRows", typeof(RectTransform));
            mList.transform.SetParent(masteryBox.transform, false);
            RectTransform mlRt = mList.GetComponent<RectTransform>();
            mlRt.anchorMin = Vector2.zero;
            mlRt.anchorMax = Vector2.one;
            mlRt.offsetMin = new Vector2(16f, 10f);
            mlRt.offsetMax = new Vector2(-16f, -42f);
            VerticalLayoutGroup mvlg = mList.AddComponent<VerticalLayoutGroup>();
            mvlg.spacing = 6f;
            mvlg.childControlWidth = true;
            mvlg.childControlHeight = true;
            mvlg.childForceExpandWidth = true;
            mvlg.childForceExpandHeight = true;

            Color[] modeColors =
            {
                CartoonUITheme.ArcadeBlue,
                CartoonUITheme.RoyalPurple,
                CartoonUITheme.Emerald,
                CartoonUITheme.HotOrange,
                CartoonUITheme.SunGold
            };

            for (int m = 0; m < 5; m++)
            {
                MasteryModeId mid = (MasteryModeId)m;
                BuildMasteryRow(mList.transform, mid, store.GetModeMasteryXp(mid), modeColors[m]);
            }

            Transform mBorder = masteryBox.transform.Find("MB_ComicBorder");
            if (mBorder != null) mBorder.SetAsLastSibling();
        }

        private void BuildContractRow(Transform parent, int slotIdx, ActiveContractState state, PlayerProgressionStore store)
        {
            ContractTemplate tpl = PlayerProgressionStore.GetContractTemplate(state.templateId);
            GameObject row = new GameObject($"ContractRow_{slotIdx}", typeof(RectTransform));
            row.transform.SetParent(parent, false);
            Image bg = row.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(bg, CartoonUITheme.CreamCard, pill: false, shadowOffsetY: -3f, addInkBorder: true);

            string desc = string.Format(LocalizationManager.Get(tpl.TitleKey, tpl.FallbackTitle), tpl.Target);
            TextMeshProUGUI titleTxt = CartoonUITheme.CreateComicText("Desc", row.transform,
                new Vector2(0f, 0.45f), new Vector2(0.76f, 1f), new Vector2(14f, 0f), new Vector2(-6f, -4f),
                desc.ToUpperInvariant(), 16f, CartoonUITheme.InkNavy, TextAlignmentOptions.MidlineLeft, true, false);
            titleTxt.enableWordWrapping = false;
            titleTxt.enableAutoSizing = true;
            titleTxt.fontSizeMin = 11.5f;
            titleTxt.fontSizeMax = 16f;

            // Progress bar
            float ratio = Mathf.Clamp01((float)state.progress / Mathf.Max(1, tpl.Target));
            GameObject track = new GameObject("ProgTrack", typeof(RectTransform));
            track.transform.SetParent(row.transform, false);
            RectTransform trRt = track.GetComponent<RectTransform>();
            trRt.anchorMin = new Vector2(0f, 0f);
            trRt.anchorMax = new Vector2(0.50f, 0.42f);
            trRt.offsetMin = new Vector2(14f, 8f);
            trRt.offsetMax = new Vector2(0f, -2f);
            Image trImg = track.AddComponent<Image>();

            GameObject fill = new GameObject("ProgFill", typeof(RectTransform));
            fill.transform.SetParent(track.transform, false);
            RectTransform fRt = fill.GetComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = new Vector2(Mathf.Max(ratio > 0f ? 0.06f : 0f, ratio), 1f);
            fRt.offsetMin = new Vector2(1f, 1f);
            fRt.offsetMax = new Vector2(-1f, -1f);
            Image fImg = fill.AddComponent<Image>();
            CartoonUITheme.StyleProgressBar(trImg, fImg, CartoonUITheme.NavyDeep, CartoonUITheme.Emerald, 18f);

            CartoonUITheme.CreateComicText("ProgNum", track.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                $"{state.progress} / {tpl.Target}", 13f, Color.white, TextAlignmentOptions.Center, true, false);

            // Reward badge
            string coinsShort = LocalizationManager.Get("prog.coins_short", "C");
            CartoonUITheme.CreateComicText("Reward", row.transform,
                new Vector2(0.52f, 0f), new Vector2(0.77f, 0.46f), new Vector2(4f, 4f), new Vector2(-4f, -2f),
                $"+{tpl.RewardXp} XP  +{tpl.RewardCoins}{coinsShort}", 13.5f, CartoonUITheme.RoyalPurpleDark, TextAlignmentOptions.Center, true, false);

            // Reroll button (25 C)
            int capturedSlot = slotIdx;
            bool canAfford = store.Coins >= PlayerProgressionStore.ContractRerollCost;
            string rerollFmt = LocalizationManager.Get("prog.reroll_fmt", "REROLL ({0})");
            Button rerollBtn = CartoonUITheme.CreateComicButton("RerollBtn", row.transform,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-10f, 0f), new Vector2(124f, 38f),
                canAfford ? CartoonUITheme.SunGold : CartoonUITheme.SoftSlate,
                string.Format(rerollFmt, PlayerProgressionStore.ContractRerollCost), 13.5f, CartoonUITheme.InkNavy,
                () =>
                {
                    if (store.TryRerollContract(capturedSlot))
                        PlayClickSfx();
                },
                out _, out TextMeshProUGUI rbTxt, pill: true, shadowY: -3f);
            rerollBtn.interactable = canAfford;
            if (rbTxt != null)
            {
                rbTxt.enableWordWrapping = false;
                rbTxt.enableAutoSizing = true;
                rbTxt.fontSizeMin = 10f;
                rbTxt.fontSizeMax = 13.5f;
            }

            Transform border = row.transform.Find("MB_ComicBorder");
            if (border != null) border.SetAsLastSibling();
        }

        private static void BuildMasteryRow(Transform parent, MasteryModeId mode, int masteryXp, Color fillColor)
        {
            int rank = PlayerProgressionStore.GetMasteryRankForXp(masteryXp);
            float prog = PlayerProgressionStore.GetMasteryProgress01(masteryXp);

            GameObject row = new GameObject($"Mastery_{mode}", typeof(RectTransform));
            row.transform.SetParent(parent, false);

            TextMeshProUGUI nameTxt = CartoonUITheme.CreateComicText("ModeName", row.transform,
                new Vector2(0f, 0f), new Vector2(0.32f, 1f), Vector2.zero, new Vector2(-6f, 0f),
                PlayerProgressionStore.GetModeName(mode), 15f, CartoonUITheme.CreamCard, TextAlignmentOptions.MidlineLeft, true, false);
            nameTxt.enableWordWrapping = false;
            nameTxt.enableAutoSizing = true;
            nameTxt.fontSizeMin = 11f;
            nameTxt.fontSizeMax = 15f;

            GameObject track = new GameObject("Track", typeof(RectTransform));
            track.transform.SetParent(row.transform, false);
            RectTransform trRt = track.GetComponent<RectTransform>();
            trRt.anchorMin = new Vector2(0.33f, 0.14f);
            trRt.anchorMax = new Vector2(0.80f, 0.86f);
            trRt.offsetMin = Vector2.zero;
            trRt.offsetMax = Vector2.zero;
            Image trImg = track.AddComponent<Image>();

            GameObject fill = new GameObject("Fill", typeof(RectTransform));
            fill.transform.SetParent(track.transform, false);
            RectTransform fRt = fill.GetComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = new Vector2(Mathf.Max(prog > 0f ? 0.05f : 0f, prog), 1f);
            fRt.offsetMin = new Vector2(1f, 1f);
            fRt.offsetMax = new Vector2(-1f, -1f);
            Image fImg = fill.AddComponent<Image>();
            CartoonUITheme.StyleProgressBar(trImg, fImg, CartoonUITheme.NavyDeep, fillColor, 18f);

            string rankFmt = LocalizationManager.Get("prog.mastery_rank_fmt", "RANK {0}/{1}");
            CartoonUITheme.CreateComicText("RankTxt", row.transform,
                new Vector2(0.82f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero,
                string.Format(rankFmt, rank, PlayerProgressionStore.MaxMasteryRank),
                14.5f, CartoonUITheme.SunGold, TextAlignmentOptions.MidlineRight, true, false);
        }

        private void BuildTrailsTab()
        {
            PlayerProgressionStore store = PlayerProgressionStore.Shared;
            Transform grid = CreateArmoryGrid(2, new Vector2(552f, 128f), new Vector2(16f, 12f));

            for (int i = 0; i < PlayerProgressionStore.Trails.Length; i++)
            {
                TrailDefinition def = PlayerProgressionStore.Trails[i];
                bool unlocked = store.IsTrailUnlocked(def.Id);
                bool equipped = store.EquippedTrail == def.Id;
                string name = PlayerProgressionStore.GetLocalizedTrailName(def.Id).ToUpperInvariant();
                string rule = BuildUnlockRuleString(unlocked, def.UnlockLevel, def.CoinCost, requiresPrestige: false);

                BuildArmoryCard(grid, $"TrailCard_{def.Id}", name, rule, def.PrimaryColor, def.SecondaryColor,
                    unlocked, equipped, def.CoinCost, canBuy: !unlocked && def.CoinCost > 0 && store.Coins >= def.CoinCost,
                    onClick: () =>
                    {
                        if (unlocked) { store.EquipTrail(def.Id); PlayClickSfx(); }
                        else if (store.TryPurchaseTrail(def.Id)) { PlayUnlockSfx(); }
                    });
            }
        }

        private void BuildUnderglowTab()
        {
            PlayerProgressionStore store = PlayerProgressionStore.Shared;
            Transform grid = CreateArmoryGrid(2, new Vector2(552f, 128f), new Vector2(16f, 12f));

            for (int i = 0; i < PlayerProgressionStore.Underglows.Length; i++)
            {
                UnderglowDefinition def = PlayerProgressionStore.Underglows[i];
                bool unlocked = store.IsUnderglowUnlocked(def.Id);
                bool equipped = store.EquippedUnderglow == def.Id;
                string name = PlayerProgressionStore.GetLocalizedUnderglowName(def.Id).ToUpperInvariant();
                string rule = BuildUnlockRuleString(unlocked, def.UnlockLevel, def.CoinCost, requiresPrestige: false);
                Color secondary = def.IsRainbow ? CartoonUITheme.ArcadeBlue : Color.Lerp(def.GlowColor, Color.white, 0.45f);

                BuildArmoryCard(grid, $"GlowCard_{def.Id}", name, rule, def.GlowColor, secondary,
                    unlocked, equipped, def.CoinCost, canBuy: !unlocked && def.CoinCost > 0 && store.Coins >= def.CoinCost,
                    onClick: () =>
                    {
                        if (unlocked) { store.EquipUnderglow(def.Id); PlayClickSfx(); }
                        else if (store.TryPurchaseUnderglow(def.Id)) { PlayUnlockSfx(); }
                    });
            }
        }

        private void BuildTitlesTab()
        {
            PlayerProgressionStore store = PlayerProgressionStore.Shared;
            Transform grid = CreateArmoryGrid(2, new Vector2(552f, 84f), new Vector2(16f, 10f));

            for (int i = 0; i < PlayerProgressionStore.Titles.Length; i++)
            {
                TitleDefinition def = PlayerProgressionStore.Titles[i];
                bool unlocked = store.IsTitleUnlocked(def.Id);
                bool equipped = store.EquippedTitle == def.Id;
                string name = PlayerProgressionStore.GetLocalizedTitle(def.Id).ToUpperInvariant();
                string rule = BuildUnlockRuleString(unlocked, def.UnlockLevel, def.CoinCost, def.RequiresPrestige);

                BuildArmoryCard(grid, $"TitleCard_{def.Id}", name, rule, def.BannerColor, def.BannerColor,
                    unlocked, equipped, def.CoinCost,
                    canBuy: !unlocked && !def.RequiresPrestige && def.CoinCost > 0 && store.Coins >= def.CoinCost,
                    onClick: () =>
                    {
                        if (unlocked) { store.EquipTitle(def.Id); PlayClickSfx(); }
                        else if (store.TryPurchaseTitle(def.Id)) { PlayUnlockSfx(); }
                    },
                    compact: true);
            }
        }

        private void BuildMilestonesTab()
        {
            PlayerProgressionStore store = PlayerProgressionStore.Shared;
            Transform grid = CreateArmoryGrid(2, new Vector2(552f, 84f), new Vector2(16f, 10f));

            var rows = new List<(int lv, string reward, Color accent, bool reached)>
            {
                (2,  PlayerProgressionStore.GetLocalizedTrailName(TrailId.TurboSparks) + " + " + PlayerProgressionStore.GetLocalizedTitle(TitleId.BumperBrawler), PlayerProgressionStore.GetTrailDef(TrailId.TurboSparks).PrimaryColor, store.Level >= 2 || store.Prestige > 0),
                (3,  PlayerProgressionStore.GetLocalizedUnderglowName(UnderglowId.NeonCyan), PlayerProgressionStore.GetUnderglowDef(UnderglowId.NeonCyan).GlowColor, store.Level >= 3 || store.Prestige > 0),
                (4,  PlayerProgressionStore.GetLocalizedTrailName(TrailId.BlazeFlame), PlayerProgressionStore.GetTrailDef(TrailId.BlazeFlame).PrimaryColor, store.Level >= 4 || store.Prestige > 0),
                (6,  PlayerProgressionStore.GetLocalizedUnderglowName(UnderglowId.SunGold) + " + " + PlayerProgressionStore.GetLocalizedTitle(TitleId.RingOutKing), CartoonUITheme.SunGold, store.Level >= 6 || store.Prestige > 0),
                (8,  PlayerProgressionStore.GetLocalizedTrailName(TrailId.ToxicSlime) + " + " + PlayerProgressionStore.GetLocalizedTitle(TitleId.CrownThief), PlayerProgressionStore.GetTrailDef(TrailId.ToxicSlime).PrimaryColor, store.Level >= 8 || store.Prestige > 0),
                (10, PlayerProgressionStore.GetLocalizedTrailName(TrailId.CyberLightning) + " + " + PlayerProgressionStore.GetCareerRankLabel(10, 0), CartoonUITheme.ArcadeBlue, store.Level >= 10 || store.Prestige > 0),
                (14, PlayerProgressionStore.GetLocalizedTrailName(TrailId.StarlightConfetti) + " + " + PlayerProgressionStore.GetLocalizedTitle(TitleId.ScrapSurvivor), PlayerProgressionStore.GetTrailDef(TrailId.StarlightConfetti).PrimaryColor, store.Level >= 14 || store.Prestige > 0),
                (18, PlayerProgressionStore.GetLocalizedTrailName(TrailId.RoyalPlasma) + " + " + PlayerProgressionStore.GetLocalizedTitle(TitleId.ChaosMaster), CartoonUITheme.RoyalPurple, store.Level >= 18 || store.Prestige > 0),
                (20, PlayerProgressionStore.GetLocalizedUnderglowName(UnderglowId.ArcticFrost) + " + " + PlayerProgressionStore.GetCareerRankLabel(20, 0), PlayerProgressionStore.GetUnderglowDef(UnderglowId.ArcticFrost).GlowColor, store.Level >= 20 || store.Prestige > 0),
                (25, PlayerProgressionStore.GetLocalizedTrailName(TrailId.RainbowNitro), CartoonUITheme.CoralRed, store.Level >= 25 || store.Prestige > 0),
                (30, PlayerProgressionStore.GetLocalizedUnderglowName(UnderglowId.RainbowShift) + " + " + PlayerProgressionStore.GetCareerRankLabel(30, 0), CartoonUITheme.SunGold, store.Level >= 30 || store.Prestige > 0),
                (50, LocalizationManager.Get("prog.milestone_prestige", "PRESTIGE STAR (+15% XP) + MYTHIC BRAWLER"), CartoonUITheme.HotCrimson, store.Level >= 50 || store.Prestige > 0)
            };

            bool highlightedNext = false;
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                bool isNext = !r.reached && !highlightedNext;
                if (isNext) highlightedNext = true;

                GameObject card = new GameObject($"Milestone_{r.lv}", typeof(RectTransform));
                card.transform.SetParent(grid, false);
                Image bg = card.AddComponent<Image>();
                Color fill = r.reached ? CartoonUITheme.CreamCard : (isNext ? CartoonUITheme.NavyPanelMid : CartoonUITheme.NavyDeep);
                Color borderCol = isNext ? CartoonUITheme.SunGold : (r.reached ? CartoonUITheme.Emerald : CartoonUITheme.InkNavy);
                CartoonUITheme.StyleComicBox(bg, fill, pill: false, shadowOffsetY: -3f, addInkBorder: true, borderColor: borderCol);

                GameObject badge = new GameObject("LvPill", typeof(RectTransform));
                badge.transform.SetParent(card.transform, false);
                RectTransform bRt = badge.GetComponent<RectTransform>();
                bRt.anchorMin = new Vector2(0f, 0.5f);
                bRt.anchorMax = new Vector2(0f, 0.5f);
                bRt.pivot = new Vector2(0f, 0.5f);
                bRt.anchoredPosition = new Vector2(14f, 0f);
                bRt.sizeDelta = new Vector2(82f, 44f);
                Image bImg = badge.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(bImg, r.accent, pill: true, shadowOffsetY: -2f, addInkBorder: true);
                bool brightAcc = IsBright(r.accent);
                CartoonUITheme.CreateComicText("LvNum", badge.transform,
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    $"LV {r.lv}", 17.5f, brightAcc ? CartoonUITheme.InkNavy : Color.white, TextAlignmentOptions.Center, true, !brightAcc);

                TextMeshProUGUI descTxt = CartoonUITheme.CreateComicText("RewardText", card.transform,
                    new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(108f, 6f), new Vector2(-118f, -6f),
                    r.reward.ToUpperInvariant(), 16f, r.reached ? CartoonUITheme.InkNavy : CartoonUITheme.CreamCard, TextAlignmentOptions.MidlineLeft, true, false);
                descTxt.enableAutoSizing = true;
                descTxt.fontSizeMin = 11.5f;
                descTxt.fontSizeMax = 16f;

                string tagStr = r.reached
                    ? LocalizationManager.Get("prog.unlocked", "UNLOCKED")
                    : (isNext ? LocalizationManager.Get("prog.next_badge", "NEXT!") : LocalizationManager.Get("prog.locked", "LOCKED"));
                Color tagCol = r.reached ? CartoonUITheme.Emerald : (isNext ? CartoonUITheme.SunGold : CartoonUITheme.NavyPanel);
                Color tagFg = (r.reached || isNext) ? CartoonUITheme.InkNavy : CartoonUITheme.SoftSlate;

                GameObject stPill = new GameObject("StatePill", typeof(RectTransform));
                stPill.transform.SetParent(card.transform, false);
                RectTransform stRt = stPill.GetComponent<RectTransform>();
                stRt.anchorMin = new Vector2(1f, 0.5f);
                stRt.anchorMax = new Vector2(1f, 0.5f);
                stRt.pivot = new Vector2(1f, 0.5f);
                stRt.anchoredPosition = new Vector2(-12f, 0f);
                stRt.sizeDelta = new Vector2(98f, 34f);
                Image stImg = stPill.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(stImg, tagCol, pill: true, shadowOffsetY: -2f, addInkBorder: true);
                TextMeshProUGUI stTxt = CartoonUITheme.CreateComicText("StTxt", stPill.transform,
                    Vector2.zero, Vector2.one, new Vector2(4f, 0f), new Vector2(-4f, 0f),
                    tagStr, 13.5f, tagFg, TextAlignmentOptions.Center, true, false);
                stTxt.enableWordWrapping = false;
                stTxt.enableAutoSizing = true;
                stTxt.fontSizeMin = 10f;
                stTxt.fontSizeMax = 13.5f;

                Transform border = card.transform.Find("MB_ComicBorder");
                if (border != null) border.SetAsLastSibling();
            }
        }

        private Transform CreateArmoryGrid(int columns, Vector2 cellSize, Vector2 spacing)
        {
            GameObject host = new GameObject("ArmoryGrid", typeof(RectTransform));
            host.transform.SetParent(_contentRoot, false);
            RectTransform rt = host.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            GridLayoutGroup glg = host.AddComponent<GridLayoutGroup>();
            glg.cellSize = cellSize;
            glg.spacing = spacing;
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = columns;
            glg.childAlignment = TextAnchor.UpperCenter;
            return host.transform;
        }

        private void BuildArmoryCard(
            Transform parent,
            string objName,
            string itemName,
            string subtitle,
            Color primaryColor,
            Color secondaryColor,
            bool unlocked,
            bool equipped,
            int coinCost,
            bool canBuy,
            UnityEngine.Events.UnityAction onClick,
            bool compact = false)
        {
            GameObject card = new GameObject(objName, typeof(RectTransform));
            card.transform.SetParent(parent, false);
            Image bg = card.AddComponent<Image>();
            Color cardFill = equipped ? CartoonUITheme.CreamCard : (unlocked ? CartoonUITheme.CreamWarm : CartoonUITheme.NavyPanelMid);
            Color borderCol = equipped ? CartoonUITheme.Emerald : (unlocked ? CartoonUITheme.SunGold : CartoonUITheme.InkNavy);
            CartoonUITheme.StyleComicBox(bg, cardFill, pill: false, shadowOffsetY: -4f, addInkBorder: true, borderColor: borderCol);

            float swatchSize = compact ? 50f : 72f;
            GameObject swObj = new GameObject("Swatch", typeof(RectTransform));
            swObj.transform.SetParent(card.transform, false);
            RectTransform swRt = swObj.GetComponent<RectTransform>();
            swRt.anchorMin = new Vector2(0f, 0.5f);
            swRt.anchorMax = new Vector2(0f, 0.5f);
            swRt.pivot = new Vector2(0f, 0.5f);
            swRt.anchoredPosition = new Vector2(16f, 0f);
            swRt.sizeDelta = new Vector2(swatchSize, swatchSize);
            Image swImg = swObj.AddComponent<Image>();
            CartoonUITheme.StyleComicCircle(swImg, primaryColor, -2f, true, CartoonUITheme.InkNavy);

            // Inner secondary core highlight
            GameObject coreObj = new GameObject("SwatchCore", typeof(RectTransform));
            coreObj.transform.SetParent(swObj.transform, false);
            RectTransform coRt = coreObj.GetComponent<RectTransform>();
            coRt.anchorMin = new Vector2(0.26f, 0.26f);
            coRt.anchorMax = new Vector2(0.74f, 0.74f);
            coRt.offsetMin = Vector2.zero;
            coRt.offsetMax = Vector2.zero;
            Image coImg = coreObj.AddComponent<Image>();
            coImg.raycastTarget = false;
            CartoonUITheme.StyleComicCircle(coImg, secondaryColor, 0f, false);

            float textLeft = swatchSize + 30f;
            Color mainFg = unlocked ? CartoonUITheme.InkNavy : CartoonUITheme.CreamCard;
            Color subFg = unlocked ? CartoonUITheme.ArcadeBlueDark : CartoonUITheme.SoftSlate;

            TextMeshProUGUI nameTxt = CartoonUITheme.CreateComicText("ItemName", card.transform,
                new Vector2(0f, 0.46f), new Vector2(1f, 1f), new Vector2(textLeft, 0f), new Vector2(-154f, -6f),
                itemName, compact ? 17.5f : 20f, mainFg, TextAlignmentOptions.MidlineLeft, true, false);
            nameTxt.enableWordWrapping = false;
            nameTxt.enableAutoSizing = true;
            nameTxt.fontSizeMin = 12f;
            nameTxt.fontSizeMax = compact ? 17.5f : 20f;

            TextMeshProUGUI subTxt = CartoonUITheme.CreateComicText("ItemRule", card.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0.50f), new Vector2(textLeft, 6f), new Vector2(-154f, 0f),
                subtitle, compact ? 13.5f : 15f, subFg, TextAlignmentOptions.MidlineLeft, true, false);
            subTxt.enableWordWrapping = false;
            subTxt.enableAutoSizing = true;
            subTxt.fontSizeMin = 10.5f;
            subTxt.fontSizeMax = compact ? 13.5f : 15f;

            string btnLabel;
            Color btnColor;
            Color btnTextColor;
            bool interactable;

            if (equipped)
            {
                btnLabel = LocalizationManager.Get("prog.equipped", "EQUIPPED");
                btnColor = CartoonUITheme.Emerald;
                btnTextColor = CartoonUITheme.InkNavy;
                interactable = false;
            }
            else if (unlocked)
            {
                btnLabel = LocalizationManager.Get("prog.equip", "EQUIP");
                btnColor = CartoonUITheme.ArcadeBlue;
                btnTextColor = CartoonUITheme.InkNavy;
                interactable = true;
            }
            else if (coinCost > 0)
            {
                string buyFmt = LocalizationManager.Get("prog.buy_fmt", "BUY {0}");
                btnLabel = string.Format(buyFmt, coinCost);
                btnColor = canBuy ? CartoonUITheme.SunGold : CartoonUITheme.NavyDeep;
                btnTextColor = canBuy ? CartoonUITheme.InkNavy : CartoonUITheme.SoftSlate;
                interactable = canBuy;
            }
            else
            {
                btnLabel = LocalizationManager.Get("prog.locked", "LOCKED");
                btnColor = CartoonUITheme.NavyDeep;
                btnTextColor = CartoonUITheme.SoftSlate;
                interactable = false;
            }

            Button actionBtn = CartoonUITheme.CreateComicButton("ActionBtn", card.transform,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-14f, 0f), new Vector2(130f, compact ? 42f : 48f),
                btnColor, btnLabel, 15.5f, btnTextColor, onClick, out _, out TextMeshProUGUI abTxt, pill: true, shadowY: -3f);
            actionBtn.interactable = interactable;
            if (abTxt != null)
            {
                abTxt.enableWordWrapping = false;
                abTxt.enableAutoSizing = true;
                abTxt.fontSizeMin = 11f;
                abTxt.fontSizeMax = 15.5f;
            }

            Transform border = card.transform.Find("MB_ComicBorder");
            if (border != null) border.SetAsLastSibling();
        }

        private static string BuildUnlockRuleString(bool unlocked, int unlockLevel, int coinCost, bool requiresPrestige)
        {
            if (unlocked)
                return LocalizationManager.Get("prog.unlocked", "UNLOCKED");
            if (requiresPrestige)
                return LocalizationManager.Get("prog.unlock_prestige", "REACH LV 50 OR PRESTIGE");
            string coinsShort = LocalizationManager.Get("prog.coins_short", "C");
            string fmt = LocalizationManager.Get("prog.unlock_rule_fmt", "LV {0}  OR  {1} {2}");
            return string.Format(fmt, unlockLevel, coinCost, coinsShort);
        }

        private static void CreateStatCard(Transform parent, string label, string value, Color accentColor)
        {
            GameObject card = new GameObject($"Stat_{label}", typeof(RectTransform));
            card.transform.SetParent(parent, false);
            Image bg = card.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(bg, CartoonUITheme.NavyPanel, pill: false, shadowOffsetY: -3f, addInkBorder: true, borderColor: accentColor);

            TextMeshProUGUI lbl = CartoonUITheme.CreateComicText("Lbl", card.transform,
                new Vector2(0f, 0.55f), new Vector2(1f, 1f), new Vector2(10f, 0f), new Vector2(-10f, -6f),
                label, 13.5f, CartoonUITheme.SoftSlate, TextAlignmentOptions.Center, true, false);
            lbl.enableWordWrapping = false;
            lbl.enableAutoSizing = true;
            lbl.fontSizeMin = 10f;
            lbl.fontSizeMax = 13.5f;

            TextMeshProUGUI val = CartoonUITheme.CreateComicText("Val", card.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0.60f), new Vector2(10f, 6f), new Vector2(-10f, 0f),
                value, 26f, CartoonUITheme.SunGold, TextAlignmentOptions.Center, true, true);
            val.enableWordWrapping = false;
            val.enableAutoSizing = true;
            val.fontSizeMin = 16f;
            val.fontSizeMax = 26f;

            Transform border = card.transform.Find("MB_ComicBorder");
            if (border != null) border.SetAsLastSibling();
        }

        private static bool IsBright(Color c) => (c.r * 0.299f + c.g * 0.587f + c.b * 0.114f) > 0.62f;

        private static void PlayClickSfx()
        {
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Click_SFX");
        }

        private static void PlayUnlockSfx()
        {
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Victory_SFX");
        }
    }
}
