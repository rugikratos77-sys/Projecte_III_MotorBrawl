using System;
using System.Collections;
using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.Cosmetics;
using MotorBrawl.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MotorBrawl.Engagement
{
    /// <summary>
    /// F-233 / F-235: Natively integrated Unified Garage & Career Locker Hub.
    /// - Main Menu: Integrated directly into MainMenuButtons stack right beneath Campaign (ZERO floating corner boxes!),
    ///   with a compact rank-colored LV badge built right into the button and full keyboard/gamepad Up/Down selection.
    /// - Lobby: Accessed natively through the unified bottom progression ribbon (CosmeticsFooter) alongside the inline
    ///   per-bay < COLOR >, < HAT >, < TRAIL >, < NEON > rows (ZERO extra top-bar pills!).
    /// - Unified 6-Tab Modal: CAREER | HATS | TRAILS | NEON | TITLES | MILESTONES (with LB/RB gamepad tab switching!).
    /// </summary>
    public sealed class ProgressionHubUI : MonoBehaviour
    {
        public static ProgressionHubUI Instance { get; private set; }
        public static bool IsAnyModalOpen => Instance != null && Instance.IsModalOpen;
        public static int LastModalClosedFrame { get; private set; } = -1;

        public enum HubTab
        {
            Career = 0,
            Hats = 1,
            Trails = 2,
            Underglow = 3,
            Titles = 4,
            Milestones = 5
        }

        private const int TabCount = 6;

        public bool IsModalOpen => _modalRoot != null && _modalRoot.activeSelf && !_modalFadingOut;
        public HubTab ActiveTab => _activeTab;
        public int SelectedItemIndex => _selectedItemIdx;
        public int FocusableCount => _focusables.Count;
        public bool IsEntryWidgetVisible => _isMainMenu
            ? (_integratedMenuBtnObj != null && _integratedMenuBtnObj.activeInHierarchy)
            : (HatPickerLobbyUI.Instance != null);

        private struct HubFocusable
        {
            public GameObject CardObj;
            public Color BaseBorderColor;
            public Action OnActivate;
            public bool CanActivate;
        }

        private bool _isMainMenu;
        private MainMenuManageInputs _mainMenuInputs;
        private HubTab _activeTab = HubTab.Career;
        private readonly List<HubFocusable> _focusables = new List<HubFocusable>();
        private int _selectedItemIdx;
        private int _gridColumns = 1;
        private int _openedFrame = -1;
        private bool _prevLeftHeld, _prevRightHeld, _prevUpHeld, _prevDownHeld;
        private bool _prevAcceptHeld, _prevDeclineHeld, _prevPrevTabHeld, _prevNextTabHeld;

        private GameObject _canvasObj;
        private GameObject _integratedMenuBtnObj;
        private TextMeshProUGUI _integratedMenuBtnText;
        private Image _menuBtnLevelPillBg;
        private TextMeshProUGUI _menuBtnLevelPillText;

        private GameObject _modalRoot;
        private CanvasGroup _modalCg;
        private RectTransform _modalWindowRt;
        private float _modalAnimTimer;
        private bool _modalFadingOut;

        private TextMeshProUGUI _headerRibbonTitle;
        private TextMeshProUGUI _headerCoinsText;
        private TextMeshProUGUI _backBtnText;
        private readonly Image[] _tabBgs = new Image[TabCount];
        private readonly TextMeshProUGUI[] _tabTexts = new TextMeshProUGUI[TabCount];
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
                _mainMenuInputs = FindObjectOfType<MainMenuManageInputs>();

            BuildUI();
            RefreshAll();

            if (_isMainMenu)
                StartCoroutine(EnsureMainMenuButtonOrderNextFrame());

            PlayerProgressionStore.Shared.OnProgressionChanged += RefreshAll;
            CosmeticProgressStore.Shared.OnProgressChanged += RefreshAll;
            LocalizationManager.OnLanguageChanged += HandleLanguageChanged;
        }

        private IEnumerator EnsureMainMenuButtonOrderNextFrame()
        {
            yield return null;
            if (!_isMainMenu || _integratedMenuBtnObj == null) yield break;
            GameObject mainBtns = GameObject.Find("MainMenuButtons");
            if (mainBtns == null) yield break;

            // Guarantee exact order: Play (0), CampaignButton (1), CareerButton (2), Settings (3)...
            Transform camp = mainBtns.transform.Find("CampaignButton");
            int targetIdx = camp != null ? (camp.GetSiblingIndex() + 1) : 1;
            targetIdx = Mathf.Clamp(targetIdx, 1, mainBtns.transform.childCount - 1);
            if (_integratedMenuBtnObj.transform.GetSiblingIndex() != targetIdx)
                _integratedMenuBtnObj.transform.SetSiblingIndex(targetIdx);

            SceneUIBeautifier.LayoutMainMenuButtons();
            if (_mainMenuInputs != null)
                _mainMenuInputs.RefreshMainButtons();
            RefreshEntryWidget();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            PlayerProgressionStore.Shared.OnProgressionChanged -= RefreshAll;
            CosmeticProgressStore.Shared.OnProgressChanged -= RefreshAll;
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

            if (IsModalOpen)
            {
                UpdateModalInput();
            }
        }

        private void ReadHubHeldInputs(
            out bool leftHeld, out bool rightHeld, out bool upHeld, out bool downHeld,
            out bool acceptHeld, out bool declineHeld, out bool prevTabHeld, out bool nextTabHeld)
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            leftHeld = Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A)
                || (kb != null && (kb.leftArrowKey.isPressed || kb.aKey.isPressed));
            rightHeld = Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D)
                || (kb != null && (kb.rightArrowKey.isPressed || kb.dKey.isPressed));
            upHeld = Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W)
                || (kb != null && (kb.upArrowKey.isPressed || kb.wKey.isPressed));
            downHeld = Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.S)
                || (kb != null && (kb.downArrowKey.isPressed || kb.sKey.isPressed));
            acceptHeld = Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.KeypadEnter) || Input.GetKey(KeyCode.Space)
                || (kb != null && (kb.enterKey.isPressed || kb.numpadEnterKey.isPressed || kb.spaceKey.isPressed));
            declineHeld = Input.GetKey(KeyCode.Escape) || Input.GetKey(KeyCode.Backspace)
                || (kb != null && (kb.escapeKey.isPressed || kb.backspaceKey.isPressed));
            prevTabHeld = Input.GetKey(KeyCode.Q) || (kb != null && kb.qKey.isPressed);
            nextTabHeld = Input.GetKey(KeyCode.E) || (kb != null && kb.eKey.isPressed);

            var pads = UnityEngine.InputSystem.Gamepad.all;
            for (int i = 0; i < pads.Count; i++)
            {
                var g = pads[i];
                if (g == null) continue;
                Vector2 ls = g.leftStick.ReadValue();
                if (g.dpad.left.isPressed || ls.x < -0.55f) leftHeld = true;
                if (g.dpad.right.isPressed || ls.x > 0.55f) rightHeld = true;
                if (g.dpad.up.isPressed || ls.y > 0.55f) upHeld = true;
                if (g.dpad.down.isPressed || ls.y < -0.55f) downHeld = true;
                if (g.buttonSouth.isPressed) acceptHeld = true;
                if (g.buttonEast.isPressed) declineHeld = true;
                if (g.leftShoulder.isPressed) prevTabHeld = true;
                if (g.rightShoulder.isPressed) nextTabHeld = true;
            }
        }

        private void UpdateModalInput()
        {
            ReadHubHeldInputs(
                out bool leftHeld, out bool rightHeld, out bool upHeld, out bool downHeld,
                out bool acceptHeld, out bool declineHeld, out bool prevTabHeld, out bool nextTabHeld);

            bool leftPressed = leftHeld && !_prevLeftHeld;
            bool rightPressed = rightHeld && !_prevRightHeld;
            bool upPressed = upHeld && !_prevUpHeld;
            bool downPressed = downHeld && !_prevDownHeld;
            bool acceptPressed = acceptHeld && !_prevAcceptHeld;
            bool declinePressed = declineHeld && !_prevDeclineHeld;
            bool prevTabPressed = prevTabHeld && !_prevPrevTabHeld;
            bool nextTabPressed = nextTabHeld && !_prevNextTabHeld;

            _prevLeftHeld = leftHeld;
            _prevRightHeld = rightHeld;
            _prevUpHeld = upHeld;
            _prevDownHeld = downHeld;
            _prevAcceptHeld = acceptHeld;
            _prevDeclineHeld = declineHeld;
            _prevPrevTabHeld = prevTabHeld;
            _prevNextTabHeld = nextTabHeld;

            if (Time.frameCount <= _openedFrame)
                return;

            if (declinePressed)
            {
                CloseModal();
                return;
            }

            if (prevTabPressed)
            {
                SelectTab((HubTab)(((int)_activeTab + TabCount - 1) % TabCount));
                return;
            }
            if (nextTabPressed)
            {
                SelectTab((HubTab)(((int)_activeTab + 1) % TabCount));
                return;
            }

            if (_focusables.Count == 0)
                return;

            _selectedItemIdx = Mathf.Clamp(_selectedItemIdx, 0, _focusables.Count - 1);
            int nextIdx = _selectedItemIdx;
            int cols = Mathf.Max(1, _gridColumns);

            if (cols == 1)
            {
                if (upPressed) nextIdx = (_selectedItemIdx - 1 + _focusables.Count) % _focusables.Count;
                else if (downPressed) nextIdx = (_selectedItemIdx + 1) % _focusables.Count;
            }
            else
            {
                if (leftPressed) nextIdx = Mathf.Max(0, _selectedItemIdx - 1);
                else if (rightPressed) nextIdx = Mathf.Min(_focusables.Count - 1, _selectedItemIdx + 1);
                else if (upPressed) nextIdx = Mathf.Max(0, _selectedItemIdx - cols);
                else if (downPressed) nextIdx = Mathf.Min(_focusables.Count - 1, _selectedItemIdx + cols);
            }

            if (nextIdx != _selectedItemIdx)
            {
                _selectedItemIdx = nextIdx;
                ApplyFocusableHighlight();
                if (AudioManager.Instance != null)
                    AudioManager.Instance.Play_SFX("Hover_SFX");
                return;
            }

            if (acceptPressed)
            {
                HubFocusable f = _focusables[_selectedItemIdx];
                if (f.CanActivate && f.OnActivate != null)
                    f.OnActivate.Invoke();
                else if (AudioManager.Instance != null)
                    AudioManager.Instance.Play_SFX("Hover_SFX");
            }
        }

        private void RegisterFocusable(GameObject cardObj, Color baseBorderColor, bool canActivate, Action onActivate)
        {
            _focusables.Add(new HubFocusable
            {
                CardObj = cardObj,
                BaseBorderColor = baseBorderColor,
                CanActivate = canActivate,
                OnActivate = onActivate
            });
        }

        private void ApplyFocusableHighlight()
        {
            if (_focusables.Count == 0) return;
            _selectedItemIdx = Mathf.Clamp(_selectedItemIdx, 0, _focusables.Count - 1);
            for (int i = 0; i < _focusables.Count; i++)
            {
                HubFocusable f = _focusables[i];
                if (f.CardObj == null) continue;
                bool sel = (i == _selectedItemIdx);
                f.CardObj.transform.localScale = sel ? Vector3.one * 1.032f : Vector3.one;
                Transform b = f.CardObj.transform.Find("MB_ComicBorder");
                Image bImg = b != null ? b.GetComponent<Image>() : null;
                if (bImg != null)
                    bImg.color = sel ? Color.white : f.BaseBorderColor;
            }
        }

        public void OpenModal(HubTab initialTab = HubTab.Career)
        {
            if (_modalRoot == null) return;
            _activeTab = initialTab;
            _selectedItemIdx = 0;
            _openedFrame = Time.frameCount;
            _modalFadingOut = false;
            _modalAnimTimer = 0f;
            ReadHubHeldInputs(
                out _prevLeftHeld, out _prevRightHeld, out _prevUpHeld, out _prevDownHeld,
                out _prevAcceptHeld, out _prevDeclineHeld, out _prevPrevTabHeld, out _prevNextTabHeld);
            _prevAcceptHeld = true;
            _prevDeclineHeld = true;
            if (UnityEngine.EventSystems.EventSystem.current != null)
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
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
            if (_isMainMenu && _mainMenuInputs != null)
            {
                GlobalMenuInputs gmi = _mainMenuInputs.GetComponent<GlobalMenuInputs>();
                if (gmi != null) gmi.ConsumePressedEdges(1);
                _mainMenuInputs.menuState = MainMenuManageInputs.MenuState.MAIN;
                _mainMenuInputs.SelectMainButtonByNameContains("Career");
            }
        }

        public void SelectTab(HubTab tab)
        {
            _activeTab = tab;
            _selectedItemIdx = 0;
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
                BuildIntegratedMainMenuButton();

            BuildModal();
        }

        private void BuildIntegratedMainMenuButton()
        {
            GameObject mainBtns = GameObject.Find("MainMenuButtons");
            if (mainBtns == null || mainBtns.transform.childCount == 0) return;

            Transform existing = mainBtns.transform.Find("CareerButton");
            if (existing != null)
            {
                _integratedMenuBtnObj = existing.gameObject;
            }
            else
            {
                Transform template = mainBtns.transform.GetChild(0);
                GameObject cloned = Instantiate(template.gameObject, mainBtns.transform);
                cloned.name = "CareerButton";
                Transform camp = mainBtns.transform.Find("CampaignButton");
                int targetIdx = camp != null ? (camp.GetSiblingIndex() + 1) : Mathf.Min(2, mainBtns.transform.childCount - 1);
                cloned.transform.SetSiblingIndex(Mathf.Clamp(targetIdx, 1, mainBtns.transform.childCount - 1));
                cloned.transform.localScale = Vector3.one;

                Button btn = cloned.GetComponent<Button>();
                if (btn != null)
                {
                    btn.onClick = new Button.ButtonClickedEvent();
                    btn.onClick.AddListener(() => OpenModal(HubTab.Career));
                }
                _integratedMenuBtnObj = cloned;
            }

            foreach (TextMeshProUGUI candidate in _integratedMenuBtnObj.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (candidate != null && candidate.gameObject.name != "CareerLevelBadgeText")
                {
                    _integratedMenuBtnText = candidate;
                    break;
                }
            }

            // Sleek compact rank-colored LV pill tucked cleanly on the right edge of the native Career button
            Transform existingBadge = _integratedMenuBtnObj.transform.Find("MB_CareerLevelPill");
            if (existingBadge == null)
            {
                GameObject pillObj = new GameObject("MB_CareerLevelPill", typeof(RectTransform));
                pillObj.transform.SetParent(_integratedMenuBtnObj.transform, false);
                RectTransform pRt = pillObj.GetComponent<RectTransform>();
                pRt.anchorMin = new Vector2(1f, 0.5f);
                pRt.anchorMax = new Vector2(1f, 0.5f);
                pRt.pivot = new Vector2(1f, 0.5f);
                pRt.anchoredPosition = new Vector2(-12f, 0f);
                pRt.sizeDelta = new Vector2(76f, 32f);
                _menuBtnLevelPillBg = pillObj.AddComponent<Image>();
                _menuBtnLevelPillBg.raycastTarget = false;
                CartoonUITheme.StyleComicBox(_menuBtnLevelPillBg, CartoonUITheme.NavyPanel, pill: true, shadowOffsetY: -2f, addInkBorder: true);

                _menuBtnLevelPillText = CartoonUITheme.CreateComicText("CareerLevelBadgeText", pillObj.transform,
                    Vector2.zero, Vector2.one, new Vector2(4f, 0f), new Vector2(-4f, 0f),
                    "LV 1", 15f, CartoonUITheme.SunGold, TextAlignmentOptions.Center, true, false);
                _menuBtnLevelPillText.raycastTarget = false;
                _menuBtnLevelPillText.enableWordWrapping = false;
                _menuBtnLevelPillText.enableAutoSizing = true;
                _menuBtnLevelPillText.fontSizeMin = 10f;
                _menuBtnLevelPillText.fontSizeMax = 15f;
            }
            else
            {
                _menuBtnLevelPillBg = existingBadge.GetComponent<Image>();
                _menuBtnLevelPillText = existingBadge.GetComponentInChildren<TextMeshProUGUI>(true);
            }

            SceneUIBeautifier.LayoutMainMenuButtons();

            if (_mainMenuInputs != null)
            {
                _mainMenuInputs.RefreshMainButtons();
                if (_mainMenuInputs.mainButtons != null && _mainMenuInputs.mainButtons.Length > 0
                    && _mainMenuInputs.mainIdx < _mainMenuInputs.mainButtons.Length
                    && _mainMenuInputs.mainButtons[_mainMenuInputs.mainIdx] != null)
                {
                    _mainMenuInputs.mainButtons[_mainMenuInputs.mainIdx].Select();
                }
            }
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
            _modalWindowRt.sizeDelta = new Vector2(1180f, 718f);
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
            ribRt.sizeDelta = new Vector2(540f, 56f);
            Image ribBg = ribbon.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(ribBg, CartoonUITheme.SunGold, pill: true, shadowOffsetY: -5f, addInkBorder: true, borderColor: CartoonUITheme.CoralRed);

            _headerRibbonTitle = CartoonUITheme.CreateComicText("RibbonTitle", ribbon.transform,
                Vector2.zero, Vector2.one, new Vector2(16f, 0f), new Vector2(-16f, 0f),
                "GARAGE & CAREER", 27f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center, true, false);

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

            // 6 Unified Tabs bar: CAREER | HATS | TRAILS | NEON | TITLES | MILESTONES
            GameObject tabRow = new GameObject("TabRow", typeof(RectTransform));
            tabRow.transform.SetParent(window.transform, false);
            RectTransform trRt = tabRow.GetComponent<RectTransform>();
            trRt.anchorMin = new Vector2(0f, 1f);
            trRt.anchorMax = new Vector2(1f, 1f);
            trRt.offsetMin = new Vector2(26f, -118f);
            trRt.offsetMax = new Vector2(-26f, -72f);
            HorizontalLayoutGroup hlg = tabRow.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            for (int i = 0; i < TabCount; i++)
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
                    Vector2.zero, Vector2.one, new Vector2(6f, 0f), new Vector2(-6f, 0f),
                    tab.ToString().ToUpperInvariant(), 16.5f, Color.white, TextAlignmentOptions.Center, true, false);
                lbl.enableWordWrapping = false;
                lbl.enableAutoSizing = true;
                lbl.fontSizeMin = 11.5f;
                lbl.fontSizeMax = 16.5f;

                _tabBgs[i] = tbBg;
                _tabTexts[i] = lbl;
            }

            // Tab content root (1128 x 568 workspace)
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
            if (!_isMainMenu || _integratedMenuBtnObj == null) return;

            PlayerProgressionStore store = PlayerProgressionStore.Shared;
            if (_integratedMenuBtnText != null)
            {
                _integratedMenuBtnText.text = LocalizationManager.Get("prog.menu_btn", "GARAGE").ToUpperInvariant();
                RectTransform lRt = _integratedMenuBtnText.rectTransform;
                if (lRt != null)
                {
                    lRt.offsetMin = new Vector2(22f, 4f);
                    lRt.offsetMax = new Vector2(-94f, -4f);
                }
            }

            Color rankCol = PlayerProgressionStore.GetCareerRankColor(store.Level, store.Prestige);
            bool brightRank = IsBright(rankCol);
            if (_menuBtnLevelPillBg != null) _menuBtnLevelPillBg.color = rankCol;
            if (_menuBtnLevelPillText != null)
            {
                _menuBtnLevelPillText.text = PlayerProgressionStore.FormatLevelBadge(store.Level, store.Prestige);
                _menuBtnLevelPillText.color = brightRank ? CartoonUITheme.InkNavy : Color.white;
            }
        }

        private void RefreshModalChrome()
        {
            PlayerProgressionStore store = PlayerProgressionStore.Shared;
            if (_headerRibbonTitle != null)
                _headerRibbonTitle.text = LocalizationManager.Get("prog.lobby_locker_btn", "GARAGE & CAREER");
            if (_headerCoinsText != null)
                _headerCoinsText.text = string.Format(LocalizationManager.Get("prog.coins_fmt", "COINS: {0}"), store.Coins);
            if (_backBtnText != null)
                _backBtnText.text = LocalizationManager.Get("prog.back", "BACK");

            string[] tabLabels =
            {
                LocalizationManager.Get("prog.tab.career", "CAREER"),
                LocalizationManager.Get("prog.tab.hats", "HATS"),
                LocalizationManager.Get("prog.tab.trails", "TRAILS"),
                LocalizationManager.Get("prog.tab.underglow", "NEON"),
                LocalizationManager.Get("prog.tab.titles", "TITLES"),
                LocalizationManager.Get("prog.tab.milestones", "MILESTONES")
            };

            for (int i = 0; i < TabCount; i++)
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
            _focusables.Clear();
            _gridColumns = (_activeTab == HubTab.Career) ? 1 : 2;
            for (int i = _contentRoot.childCount - 1; i >= 0; i--)
                Destroy(_contentRoot.GetChild(i).gameObject);

            switch (_activeTab)
            {
                case HubTab.Career: BuildCareerTab(); break;
                case HubTab.Hats: BuildHatsTab(); break;
                case HubTab.Trails: BuildTrailsTab(); break;
                case HubTab.Underglow: BuildUnderglowTab(); break;
                case HubTab.Titles: BuildTitlesTab(); break;
                case HubTab.Milestones: BuildMilestonesTab(); break;
            }

            if (_focusables.Count > 0)
            {
                _selectedItemIdx = Mathf.Clamp(_selectedItemIdx, 0, _focusables.Count - 1);
                ApplyFocusableHighlight();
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

            GameObject leftCol = new GameObject("DriverProfileColumn", typeof(RectTransform));
            leftCol.transform.SetParent(_contentRoot, false);
            RectTransform lRt = leftCol.GetComponent<RectTransform>();
            lRt.anchorMin = new Vector2(0f, 0f);
            lRt.anchorMax = new Vector2(0.42f, 1f);
            lRt.offsetMin = Vector2.zero;
            lRt.offsetMax = new Vector2(-10f, 0f);
            Image lBg = leftCol.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(lBg, CartoonUITheme.CreamCard, pill: false, shadowOffsetY: -6f, addInkBorder: true);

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

            GameObject statsGrid = new GameObject("StatsGrid", typeof(RectTransform));
            statsGrid.transform.SetParent(leftCol.transform, false);
            RectTransform sgRt = statsGrid.GetComponent<RectTransform>();
            sgRt.anchorMin = new Vector2(0f, 0f);
            sgRt.anchorMax = new Vector2(1f, 1f);
            sgRt.offsetMin = new Vector2(20f, 92f);
            sgRt.offsetMax = new Vector2(-20f, -220f);
            GridLayoutGroup glg = statsGrid.AddComponent<GridLayoutGroup>();
            glg.cellSize = new Vector2(205f, 112f);
            glg.spacing = new Vector2(12f, 12f);
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 2;

            CreateStatCard(statsGrid.transform, LocalizationManager.Get("prog.stat.matches", "MATCHES / WINS"), $"{d.totalMatches} / {d.totalWins}", CartoonUITheme.ArcadeBlueDark);
            CreateStatCard(statsGrid.transform, LocalizationManager.Get("prog.stat.streak", "WIN STREAK (BEST)"), $"{d.currentWinStreak}  ({d.bestWinStreak})", CartoonUITheme.HotOrange);
            CreateStatCard(statsGrid.transform, LocalizationManager.Get("prog.stat.kos", "KNOCKOUTS"), d.totalEliminations.ToString(), CartoonUITheme.CoralRed);
            CreateStatCard(statsGrid.transform, LocalizationManager.Get("prog.stat.contracts", "CONTRACTS / WAVES"), $"{d.contractsCompleted} / {d.totalScrapWaves}", CartoonUITheme.EmeraldDark);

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
            RegisterFocusable(pBtn.gameObject, CartoonUITheme.InkNavy, canPrestige, () =>
            {
                if (store.TryPrestige())
                    PlayUnlockSfx();
            });
            if (pBtnTxt != null)
            {
                pBtnTxt.enableWordWrapping = false;
                pBtnTxt.enableAutoSizing = true;
                pBtnTxt.fontSizeMin = 11.5f;
                pBtnTxt.fontSizeMax = 16.5f;
            }

            Transform lBorder = leftCol.transform.Find("MB_ComicBorder");
            if (lBorder != null) lBorder.SetAsLastSibling();

            // RIGHT-TOP: Active Contracts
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
                BuildContractRow(listObj.transform, i, d.activeContracts[i], store);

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

        /// <summary>
        /// F-235: Unified Hats Locker tab with full HatIconFactory art, direct P1 Equip, unlock progress,
        /// and Reset Unlocks — seamlessly merging Hats with Trails, Underglows, and Titles!
        /// </summary>
        private void BuildHatsTab()
        {
            var hatStore = CosmeticProgressStore.Shared;
            HatId equippedP1 = hatStore.GetEquippedHat(0);

            GameObject host = new GameObject("HatCardsGrid", typeof(RectTransform));
            host.transform.SetParent(_contentRoot, false);
            RectTransform rt = host.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(0f, 44f);
            rt.offsetMax = Vector2.zero;

            GridLayoutGroup glg = host.AddComponent<GridLayoutGroup>();
            glg.cellSize = new Vector2(552f, 78f);
            glg.spacing = new Vector2(16f, 8f);
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 2;
            glg.childAlignment = TextAnchor.UpperCenter;

            Color[] swatchPalette =
            {
                CartoonUITheme.SoftSlate, CartoonUITheme.ArcadeBlue, CartoonUITheme.SunGold,
                CartoonUITheme.HotOrange, CartoonUITheme.CoralRed, CartoonUITheme.NavyPanelMid,
                CartoonUITheme.Emerald, CartoonUITheme.HotOrange, CartoonUITheme.CoralRed,
                CartoonUITheme.ArcadeBlue, CartoonUITheme.SunGold, CartoonUITheme.RoyalPurple
            };

            for (int i = 0; i < CosmeticProgressStore.Catalog.Length; i++)
            {
                HatDefinition def = CosmeticProgressStore.Catalog[i];
                bool unlocked = hatStore.IsUnlocked(def.Id);
                bool equipped = unlocked && equippedP1 == def.Id;
                int cur = hatStore.GetCurrentMetricValue(def);

                GameObject card = new GameObject($"HatCard_{def.Id}", typeof(RectTransform));
                card.transform.SetParent(host.transform, false);
                Image cardBg = card.AddComponent<Image>();
                Color fill = equipped ? CartoonUITheme.CreamCard : (unlocked ? CartoonUITheme.CreamWarm : CartoonUITheme.NavyPanelMid);
                Color bCol = equipped ? CartoonUITheme.Emerald : (unlocked ? CartoonUITheme.SunGold : CartoonUITheme.InkNavy);
                CartoonUITheme.StyleComicBox(cardBg, fill, pill: false, shadowOffsetY: -3f, addInkBorder: true, borderColor: bCol);

                GameObject dot = new GameObject("Swatch", typeof(RectTransform));
                dot.transform.SetParent(card.transform, false);
                RectTransform dRt = dot.GetComponent<RectTransform>();
                dRt.anchorMin = new Vector2(0f, 0.5f);
                dRt.anchorMax = new Vector2(0f, 0.5f);
                dRt.pivot = new Vector2(0f, 0.5f);
                dRt.anchoredPosition = new Vector2(12f, 0f);
                dRt.sizeDelta = new Vector2(56f, 56f);
                Image dImg = dot.AddComponent<Image>();
                Color swatch = swatchPalette[i % swatchPalette.Length];
                Color badgeFill = unlocked ? Color.Lerp(swatch, CartoonUITheme.CreamCard, 0.55f) : new Color(0.16f, 0.19f, 0.28f, 1f);
                CartoonUITheme.StyleComicCircle(dImg, badgeFill, -2f, true);

                GameObject hatIconObj = new GameObject($"GalleryHatIcon_{def.Id}", typeof(RectTransform));
                hatIconObj.transform.SetParent(dot.transform, false);
                RectTransform hiRt = hatIconObj.GetComponent<RectTransform>();
                hiRt.anchorMin = new Vector2(0.10f, 0.10f);
                hiRt.anchorMax = new Vector2(0.90f, 0.90f);
                hiRt.offsetMin = Vector2.zero;
                hiRt.offsetMax = Vector2.zero;
                Image hiImg = hatIconObj.AddComponent<Image>();
                hiImg.sprite = HatIconFactory.GetIcon(def.Id);
                hiImg.preserveAspect = true;
                hiImg.color = unlocked ? Color.white : new Color(0.68f, 0.72f, 0.82f, 0.72f);
                hiImg.raycastTarget = false;

                TextMeshProUGUI nameTmp = CartoonUITheme.CreateComicText("HatName", card.transform,
                    new Vector2(0f, 0.48f), new Vector2(1f, 0.96f),
                    new Vector2(80f, 0f), new Vector2(-148f, -2f),
                    LocalizationManager.TranslateText(def.DisplayName).ToUpperInvariant(), 17.5f,
                    unlocked ? CartoonUITheme.InkNavy : CartoonUITheme.CreamCard,
                    TextAlignmentOptions.MidlineLeft, bold: true, addShadow: false);
                nameTmp.enableWordWrapping = false;
                nameTmp.enableAutoSizing = true;
                nameTmp.fontSizeMin = 12f;
                nameTmp.fontSizeMax = 17.5f;

                string hintStr = unlocked
                    ? LocalizationManager.Get("prog.unlocked", "UNLOCKED")
                    : (def.Metric == HatUnlockMetric.CampaignLevel || def.Metric == HatUnlockMetric.RoadEasterEgg
                        ? def.UnlockHint
                        : $"{def.UnlockHint} ({cur}/{def.Threshold})");
                TextMeshProUGUI hintTmp = CartoonUITheme.CreateComicText("HatHint", card.transform,
                    new Vector2(0f, 0.04f), new Vector2(1f, 0.48f),
                    new Vector2(80f, 2f), new Vector2(-148f, 0f),
                    hintStr, 13.5f,
                    unlocked ? CartoonUITheme.ArcadeBlueDark : CartoonUITheme.SoftSlate,
                    TextAlignmentOptions.MidlineLeft, bold: true, addShadow: false);
                hintTmp.enableWordWrapping = false;
                hintTmp.enableAutoSizing = true;
                hintTmp.fontSizeMin = 10.5f;
                hintTmp.fontSizeMax = 13.5f;

                HatId capturedHat = def.Id;
                string btnLabel = equipped
                    ? LocalizationManager.Get("prog.equipped", "EQUIPPED")
                    : (unlocked
                        ? LocalizationManager.Get("prog.equip", "EQUIP")
                        : (def.Metric == HatUnlockMetric.CampaignLevel
                            ? $"LV {def.Threshold}"
                            : (def.Metric == HatUnlockMetric.RoadEasterEgg ? "SECRET" : $"{cur}/{def.Threshold}")));
                Color btnCol = equipped
                    ? CartoonUITheme.Emerald
                    : (unlocked ? CartoonUITheme.ArcadeBlue : (def.Metric == HatUnlockMetric.RoadEasterEgg ? CartoonUITheme.RoyalPurple : CartoonUITheme.NavyDeep));
                Color btnFg = (equipped || unlocked) ? CartoonUITheme.InkNavy : CartoonUITheme.SoftSlate;

                Button eqBtn = CartoonUITheme.CreateComicButton("HatActionBtn", card.transform,
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                    new Vector2(-12f, 0f), new Vector2(124f, 40f),
                    btnCol, btnLabel, 14.5f, btnFg,
                    () =>
                    {
                        if (hatStore.SetEquippedHat(0, capturedHat))
                        {
                            if (MotorBrawl.Online.OnlineMultiplayerManager.Instance != null)
                                MotorBrawl.Online.OnlineMultiplayerManager.Instance.NotifyLocalLobbyHatChanged(0, capturedHat);
                            PlayClickSfx();
                            RefreshAll();
                        }
                    },
                    out _, out TextMeshProUGUI eqTxt, pill: true, shadowY: -2f);
                eqBtn.interactable = unlocked && !equipped;
                RegisterFocusable(card, bCol, unlocked && !equipped, () =>
                {
                    if (hatStore.SetEquippedHat(0, capturedHat))
                    {
                        if (MotorBrawl.Online.OnlineMultiplayerManager.Instance != null)
                            MotorBrawl.Online.OnlineMultiplayerManager.Instance.NotifyLocalLobbyHatChanged(0, capturedHat);
                        PlayClickSfx();
                        RefreshAll();
                    }
                });
                if (eqTxt != null)
                {
                    eqTxt.enableWordWrapping = false;
                    eqTxt.enableAutoSizing = true;
                    eqTxt.fontSizeMin = 10.5f;
                    eqTxt.fontSizeMax = 14.5f;
                }

                Transform cBorder = card.transform.Find("MB_ComicBorder");
                if (cBorder != null) cBorder.SetAsLastSibling();
            }

            // Compact bottom Reset Hat Unlocks button cleanly below grid
            Button resetBtn = CartoonUITheme.CreateComicButton("ResetUnlocksButton", _contentRoot,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 0f), new Vector2(210f, 34f),
                CartoonUITheme.HotOrange, "RESET UNLOCKS", 14.5f, Color.white,
                () =>
                {
                    if (HatPickerLobbyUI.Instance != null) HatPickerLobbyUI.Instance.ResetAllCosmeticProgress();
                    else CosmeticProgressStore.Shared.ResetProgress();
                    PlayClickSfx();
                    RefreshAll();
                },
                out _, out _, pill: true, shadowY: -2f);
            RegisterFocusable(resetBtn.gameObject, CartoonUITheme.InkNavy, true, () =>
            {
                if (HatPickerLobbyUI.Instance != null) HatPickerLobbyUI.Instance.ResetAllCosmeticProgress();
                else CosmeticProgressStore.Shared.ResetProgress();
                PlayClickSfx();
                RefreshAll();
            });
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

            string coinsShort = LocalizationManager.Get("prog.coins_short", "C");
            CartoonUITheme.CreateComicText("Reward", row.transform,
                new Vector2(0.52f, 0f), new Vector2(0.77f, 0.46f), new Vector2(4f, 4f), new Vector2(-4f, -2f),
                $"+{tpl.RewardXp} XP  +{tpl.RewardCoins}{coinsShort}", 13.5f, CartoonUITheme.RoyalPurpleDark, TextAlignmentOptions.Center, true, false);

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
            RegisterFocusable(row, CartoonUITheme.InkNavy, canAfford, () =>
            {
                if (store.TryRerollContract(capturedSlot))
                    PlayClickSfx();
            });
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
                RegisterFocusable(card, borderCol, false, null);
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
            RegisterFocusable(card, borderCol, interactable, () => onClick?.Invoke());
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
