using System;
using System.Collections;
using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.Cosmetics;
using MotorBrawl.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MotorBrawl.Engagement
{
    /// <summary>
    /// F-233 / F-235 / F-238: Rocket League-Style Interactive 3D Garage Showroom & Career Hub.
    /// - Main Menu: Natively integrated `GARAGE` button inside MainMenuButtons with live rank LV badge.
    /// - Left Pane: Live rotating 3D Showroom car (Vehicle Set 1 on glowing pedestal) showing live Color,
    ///   Paint Finish/Texture, 3D Hat, 3D Wheels, 3D Rear Spoiler, Exhaust Trail, Neon Underglow & live KO FX!
    ///   Mouse drag or Right-Stick spins 360°, hovering/navigating ANY card live-previews it on the 3D car!
    /// - Right Pane: 10 unified tabs in 2 crisp rows (COLOR | PAINT | HATS | WHEELS | SPOILER /
    ///   TRAILS | NEON | KO FX | TITLES | CAREER) with full gamepad (LB/RB, D-pad/LeftStick, A, Y, B) & mouse control.
    /// </summary>
    public sealed class ProgressionHubUI : MonoBehaviour
    {
        public static ProgressionHubUI Instance { get; private set; }
        public static bool IsAnyModalOpen => Instance != null && Instance.IsModalOpen;
        public static int LastModalClosedFrame { get; private set; } = -1;

        public enum HubTab
        {
            Colors = 0,
            Paint = 1,
            Hats = 2,
            Wheels = 3,
            Spoilers = 4,
            Trails = 5,
            Underglow = 6,
            KoFx = 7,
            Titles = 8,
            Career = 9
        }

        private const int TabCount = 10;

        public bool IsModalOpen => _modalRoot != null && _modalRoot.activeSelf && !_modalFadingOut;
        public HubTab ActiveTab => _activeTab;
        public int SelectedItemIndex => _selectedItemIdx;
        public int FocusableCount => _focusables.Count;
        public GarageShowroom3D Showroom => _showroom;
        public bool IsEntryWidgetVisible => _isMainMenu
            ? (_integratedMenuBtnObj != null && _integratedMenuBtnObj.activeInHierarchy)
            : (HatPickerLobbyUI.Instance != null);

        private struct HubFocusable
        {
            public GameObject CardObj;
            public Color BaseBorderColor;
            public Action OnActivate;
            public Action OnPreview;
            public bool CanActivate;
        }

        private bool _isMainMenu;
        private MainMenuManageInputs _mainMenuInputs;
        private HubTab _activeTab = HubTab.Paint;
        private readonly List<HubFocusable> _focusables = new List<HubFocusable>();
        private int _selectedItemIdx;
        private int _gridColumns = 2;
        private int _openedFrame = -1;
        private bool _prevLeftHeld, _prevRightHeld, _prevUpHeld, _prevDownHeld;
        private bool _prevAcceptHeld, _prevDeclineHeld, _prevPrevTabHeld, _prevNextTabHeld, _prevTestFxHeld;

        // Live 3D Showroom preview overrides (null = show equipped)
        private int? _previewColor;
        private PaintFinishId? _previewPaint;
        private HatId? _previewHat;
        private WheelStyleId? _previewWheel;
        private SpoilerStyleId? _previewSpoiler;
        private TrailId? _previewTrail;
        private UnderglowId? _previewGlow;
        private KoExplosionId? _previewKoFx;
        private bool _isPreviewingDifferent;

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

        private GarageShowroom3D _showroom;
        private RawImage _showroomRawImg;
        private Image _showroomLevelBg;
        private TextMeshProUGUI _showroomLevelTxt;
        private Image _showroomTitleBg;
        private TextMeshProUGUI _showroomTitleTxt;
        private GameObject _previewPillObj;
        private TextMeshProUGUI _previewPillTxt;
        private TextMeshProUGUI _loadoutSummaryTxt;
        private Image _showroomXpFill;
        private TextMeshProUGUI _showroomXpTxt;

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
            if (_showroom != null) Destroy(_showroom.gameObject);
            if (_canvasObj != null) Destroy(_canvasObj);
        }

        private void HandleLanguageChanged(GameLanguage _) => RefreshAll();

        private void EnsureShowroomReady()
        {
            if (_showroom == null)
            {
                GameObject studioObj = new GameObject("MB_GarageShowroom3D");
                _showroom = studioObj.AddComponent<GarageShowroom3D>();
                _showroom.Initialize(640);
            }
            if (_showroomRawImg != null && _showroom.OutputTexture != null)
                _showroomRawImg.texture = _showroom.OutputTexture;
            _showroom.SetCameraActive(true);
            SyncShowroomPreview();
        }

        private void ClearPreviewOverrides()
        {
            _previewColor = null;
            _previewPaint = null;
            _previewHat = null;
            _previewWheel = null;
            _previewSpoiler = null;
            _previewTrail = null;
            _previewGlow = null;
            _previewKoFx = null;
            _isPreviewingDifferent = false;
        }

        private void SyncShowroomPreview()
        {
            var store = PlayerProgressionStore.Shared;
            var hatStore = CosmeticProgressStore.Shared;

            int colIdx = _previewColor ?? store.EquippedCarColorIndex;
            PaintFinishId paint = _previewPaint ?? store.EquippedPaintFinish;
            HatId hat = _previewHat ?? hatStore.GetEquippedHat(0);
            WheelStyleId wheel = _previewWheel ?? store.EquippedWheelStyle;
            SpoilerStyleId spoiler = _previewSpoiler ?? store.EquippedSpoiler;
            TrailId trail = _previewTrail ?? store.EquippedTrail;
            UnderglowId glow = _previewGlow ?? store.EquippedUnderglow;
            KoExplosionId koFx = _previewKoFx ?? store.EquippedKoExplosion;

            _isPreviewingDifferent = colIdx != store.EquippedCarColorIndex
                || paint != store.EquippedPaintFinish
                || hat != hatStore.GetEquippedHat(0)
                || wheel != store.EquippedWheelStyle
                || spoiler != store.EquippedSpoiler
                || trail != store.EquippedTrail
                || glow != store.EquippedUnderglow
                || koFx != store.EquippedKoExplosion;

            if (_showroom != null)
                _showroom.ApplyPreviewLoadout(colIdx, paint, hat, wheel, spoiler, trail, glow);

            if (_previewPillObj != null)
                _previewPillObj.SetActive(_isPreviewingDifferent);

            RefreshShowroomInfoCard(colIdx, paint, hat, wheel, spoiler, trail, glow, koFx);
        }

        public void TriggerKoFxPreviewNow()
        {
            EnsureShowroomReady();
            KoExplosionId style = _previewKoFx ?? PlayerProgressionStore.Shared.EquippedKoExplosion;
            _showroom.TriggerKoExplosionPreview(style);
            PlayUnlockSfx();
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
                        if (_showroom != null) _showroom.SetCameraActive(false);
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
                UpdateModalInput();
        }

        private void ReadHubHeldInputs(
            out bool leftHeld, out bool rightHeld, out bool upHeld, out bool downHeld,
            out bool acceptHeld, out bool declineHeld, out bool prevTabHeld, out bool nextTabHeld, out bool testFxHeld)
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
            testFxHeld = Input.GetKey(KeyCode.T) || (kb != null && kb.tKey.isPressed);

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
                if (g.buttonNorth.isPressed) testFxHeld = true;
            }
        }

        private void UpdateModalInput()
        {
            ReadHubHeldInputs(
                out bool leftHeld, out bool rightHeld, out bool upHeld, out bool downHeld,
                out bool acceptHeld, out bool declineHeld, out bool prevTabHeld, out bool nextTabHeld, out bool testFxHeld);

            bool leftPressed = leftHeld && !_prevLeftHeld;
            bool rightPressed = rightHeld && !_prevRightHeld;
            bool upPressed = upHeld && !_prevUpHeld;
            bool downPressed = downHeld && !_prevDownHeld;
            bool acceptPressed = acceptHeld && !_prevAcceptHeld;
            bool declinePressed = declineHeld && !_prevDeclineHeld;
            bool prevTabPressed = prevTabHeld && !_prevPrevTabHeld;
            bool nextTabPressed = nextTabHeld && !_prevNextTabHeld;
            bool testFxPressed = testFxHeld && !_prevTestFxHeld;

            _prevLeftHeld = leftHeld;
            _prevRightHeld = rightHeld;
            _prevUpHeld = upHeld;
            _prevDownHeld = downHeld;
            _prevAcceptHeld = acceptHeld;
            _prevDeclineHeld = declineHeld;
            _prevPrevTabHeld = prevTabHeld;
            _prevNextTabHeld = nextTabHeld;
            _prevTestFxHeld = testFxHeld;

            if (Time.frameCount <= _openedFrame)
                return;

            if (declinePressed)
            {
                CloseModal();
                return;
            }

            if (testFxPressed)
            {
                TriggerKoFxPreviewNow();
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
                ApplyFocusableHighlight(triggerPreview: true);
                if (AudioManager.Instance != null)
                    AudioManager.Instance.Play_SFX("Hover_SFX");
                return;
            }

            if (acceptPressed)
            {
                HubFocusable f = _focusables[_selectedItemIdx];
                if (f.CanActivate && f.OnActivate != null)
                    f.OnActivate.Invoke();
                else if (f.OnPreview != null)
                    f.OnPreview.Invoke();
                else if (AudioManager.Instance != null)
                    AudioManager.Instance.Play_SFX("Hover_SFX");
            }
        }

        private void RegisterFocusable(GameObject cardObj, Color baseBorderColor, bool canActivate, Action onActivate, Action onPreview = null)
        {
            int idx = _focusables.Count;
            _focusables.Add(new HubFocusable
            {
                CardObj = cardObj,
                BaseBorderColor = baseBorderColor,
                CanActivate = canActivate,
                OnActivate = onActivate,
                OnPreview = onPreview
            });

            if (cardObj != null && onPreview != null)
            {
                var hover = cardObj.AddComponent<GarageCardHoverPreview>();
                hover.OnHover = () =>
                {
                    if (_selectedItemIdx != idx)
                    {
                        _selectedItemIdx = idx;
                        ApplyFocusableHighlight(triggerPreview: true);
                    }
                    else
                    {
                        onPreview.Invoke();
                    }
                };
            }
        }

        private void ApplyFocusableHighlight(bool triggerPreview = false)
        {
            if (_focusables.Count == 0) return;
            _selectedItemIdx = Mathf.Clamp(_selectedItemIdx, 0, _focusables.Count - 1);
            for (int i = 0; i < _focusables.Count; i++)
            {
                HubFocusable f = _focusables[i];
                if (f.CardObj == null) continue;
                bool sel = (i == _selectedItemIdx);
                f.CardObj.transform.localScale = sel ? Vector3.one * 1.028f : Vector3.one;
                Transform b = f.CardObj.transform.Find("MB_ComicBorder");
                Image bImg = b != null ? b.GetComponent<Image>() : null;
                if (bImg != null)
                    bImg.color = sel ? Color.white : f.BaseBorderColor;
            }
            if (triggerPreview)
                _focusables[_selectedItemIdx].OnPreview?.Invoke();
        }

        public void OpenModal(HubTab initialTab = HubTab.Paint)
        {
            if (_modalRoot == null) return;
            _activeTab = initialTab;
            _selectedItemIdx = 0;
            _openedFrame = Time.frameCount;
            _modalFadingOut = false;
            _modalAnimTimer = 0f;
            ClearPreviewOverrides();
            ReadHubHeldInputs(
                out _prevLeftHeld, out _prevRightHeld, out _prevUpHeld, out _prevDownHeld,
                out _prevAcceptHeld, out _prevDeclineHeld, out _prevPrevTabHeld, out _prevNextTabHeld, out _prevTestFxHeld);
            _prevAcceptHeld = true;
            _prevDeclineHeld = true;
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
            if (_modalCg != null) _modalCg.alpha = 0f;
            if (_modalWindowRt != null) _modalWindowRt.localScale = Vector3.one * 0.90f;
            _modalRoot.SetActive(true);
            EnsureShowroomReady();
            RefreshAll();
            PlayClickSfx();
        }

        public void CloseModal()
        {
            if (_modalRoot == null || !IsModalOpen) return;
            LastModalClosedFrame = Time.frameCount;
            ClearPreviewOverrides();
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
            ClearPreviewOverrides();
            RefreshModalContent();
            SyncShowroomPreview();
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
                    btn.onClick.AddListener(() => OpenModal(HubTab.Paint));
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
                _mainMenuInputs.SelectCurrentMainButton();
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
            backdrop.color = new Color(0.03f, 0.02f, 0.09f, 0.88f);

            GameObject window = new GameObject("Window", typeof(RectTransform));
            window.transform.SetParent(_modalRoot.transform, false);
            _modalWindowRt = window.GetComponent<RectTransform>();
            _modalWindowRt.anchorMin = new Vector2(0.5f, 0.5f);
            _modalWindowRt.anchorMax = new Vector2(0.5f, 0.5f);
            _modalWindowRt.pivot = new Vector2(0.5f, 0.5f);
            _modalWindowRt.sizeDelta = new Vector2(1380f, 796f);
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
            ribRt.sizeDelta = new Vector2(560f, 54f);
            Image ribBg = ribbon.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(ribBg, CartoonUITheme.SunGold, pill: true, shadowOffsetY: -5f, addInkBorder: true, borderColor: CartoonUITheme.CoralRed);
            _headerRibbonTitle = CartoonUITheme.CreateComicText("RibbonTitle", ribbon.transform,
                Vector2.zero, Vector2.one, new Vector2(16f, 0f), new Vector2(-16f, 0f),
                "3D GARAGE & CAREER", 26f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center, true, false);

            // Top-left live Gold Coins pill
            GameObject coinBar = new GameObject("HeaderCoinsPill", typeof(RectTransform));
            coinBar.transform.SetParent(window.transform, false);
            RectTransform cbRt = coinBar.GetComponent<RectTransform>();
            cbRt.anchorMin = new Vector2(0f, 1f);
            cbRt.anchorMax = new Vector2(0f, 1f);
            cbRt.pivot = new Vector2(0f, 1f);
            cbRt.anchoredPosition = new Vector2(22f, -16f);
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
                new Vector2(-22f, -16f), new Vector2(138f, 40f),
                CartoonUITheme.CoralRed, "BACK", 18.5f, Color.white,
                CloseModal, out _, out _backBtnText, pill: true, shadowY: -4f);

            // =========================================================================
            // LEFT PANE: ROCKET LEAGUE LIVE 3D SHOWROOM VIEWPORT + LOADOUT SUMMARY
            // =========================================================================
            GameObject leftPane = new GameObject("ShowroomPane", typeof(RectTransform));
            leftPane.transform.SetParent(window.transform, false);
            RectTransform lpRt = leftPane.GetComponent<RectTransform>();
            lpRt.anchorMin = new Vector2(0f, 0f);
            lpRt.anchorMax = new Vector2(0f, 1f);
            lpRt.offsetMin = new Vector2(22f, 20f);
            lpRt.offsetMax = new Vector2(540f, -66f);

            // 3D Car Viewport Box (518 x 478)
            GameObject vpBox = new GameObject("ShowroomViewport", typeof(RectTransform));
            vpBox.transform.SetParent(leftPane.transform, false);
            RectTransform vpRt = vpBox.GetComponent<RectTransform>();
            vpRt.anchorMin = new Vector2(0f, 1f);
            vpRt.anchorMax = new Vector2(1f, 1f);
            vpRt.offsetMin = new Vector2(0f, -478f);
            vpRt.offsetMax = Vector2.zero;
            Image vpBg = vpBox.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(vpBg, CartoonUITheme.NavyDeep, pill: false, shadowOffsetY: -6f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);

            GameObject rawObj = new GameObject("Showroom3DImage", typeof(RectTransform));
            rawObj.transform.SetParent(vpBox.transform, false);
            RectTransform rRt = rawObj.GetComponent<RectTransform>();
            rRt.anchorMin = Vector2.zero;
            rRt.anchorMax = Vector2.one;
            rRt.offsetMin = new Vector2(6f, 6f);
            rRt.offsetMax = new Vector2(-6f, -6f);
            _showroomRawImg = rawObj.AddComponent<RawImage>();
            _showroomRawImg.color = Color.white;
            var dragSpin = rawObj.AddComponent<ShowroomDragSpinner>();
            dragSpin.OnDragDeltaX = dx => { if (_showroom != null) _showroom.RotateByDegrees(-dx * 0.55f); };

            // Top-left Level & Equipped Title inside 3D Showroom
            GameObject lvCircle = new GameObject("ShowroomLevelCircle", typeof(RectTransform));
            lvCircle.transform.SetParent(vpBox.transform, false);
            RectTransform slRt = lvCircle.GetComponent<RectTransform>();
            slRt.anchorMin = new Vector2(0f, 1f);
            slRt.anchorMax = new Vector2(0f, 1f);
            slRt.pivot = new Vector2(0f, 1f);
            slRt.anchoredPosition = new Vector2(14f, -14f);
            slRt.sizeDelta = new Vector2(56f, 56f);
            _showroomLevelBg = lvCircle.AddComponent<Image>();
            CartoonUITheme.StyleComicCircle(_showroomLevelBg, CartoonUITheme.ArcadeBlue, -3f, true, CartoonUITheme.InkNavy);
            _showroomLevelTxt = CartoonUITheme.CreateComicText("LvTxt", lvCircle.transform,
                Vector2.zero, Vector2.one, new Vector2(4f, 0f), new Vector2(-4f, 0f),
                "LV 1", 15.5f, Color.white, TextAlignmentOptions.Center, true, false);
            _showroomLevelTxt.enableWordWrapping = false;
            _showroomLevelTxt.enableAutoSizing = true;
            _showroomLevelTxt.fontSizeMin = 10f;
            _showroomLevelTxt.fontSizeMax = 15.5f;

            GameObject titleBadge = new GameObject("ShowroomTitleBadge", typeof(RectTransform));
            titleBadge.transform.SetParent(vpBox.transform, false);
            RectTransform stRt = titleBadge.GetComponent<RectTransform>();
            stRt.anchorMin = new Vector2(0f, 1f);
            stRt.anchorMax = new Vector2(0f, 1f);
            stRt.pivot = new Vector2(0f, 1f);
            stRt.anchoredPosition = new Vector2(78f, -24f);
            stRt.sizeDelta = new Vector2(226f, 34f);
            _showroomTitleBg = titleBadge.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(_showroomTitleBg, CartoonUITheme.RoyalPurple, pill: true, shadowOffsetY: -2f, addInkBorder: true);
            _showroomTitleTxt = CartoonUITheme.CreateComicText("TitleTxt", titleBadge.transform,
                Vector2.zero, Vector2.one, new Vector2(10f, 0f), new Vector2(-10f, 0f),
                "ROOKIE DRIVER", 14.5f, Color.white, TextAlignmentOptions.Center, true, false);
            _showroomTitleTxt.enableWordWrapping = false;
            _showroomTitleTxt.enableAutoSizing = true;
            _showroomTitleTxt.fontSizeMin = 10.5f;
            _showroomTitleTxt.fontSizeMax = 14.5f;

            // Top-right PREVIEW badge when inspecting locked/other items live on the 3D car!
            _previewPillObj = new GameObject("LivePreviewBadge", typeof(RectTransform));
            _previewPillObj.transform.SetParent(vpBox.transform, false);
            RectTransform pvRt = _previewPillObj.GetComponent<RectTransform>();
            pvRt.anchorMin = new Vector2(1f, 1f);
            pvRt.anchorMax = new Vector2(1f, 1f);
            pvRt.pivot = new Vector2(1f, 1f);
            pvRt.anchoredPosition = new Vector2(-14f, -24f);
            pvRt.sizeDelta = new Vector2(150f, 32f);
            Image pvBg = _previewPillObj.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(pvBg, CartoonUITheme.SunGold, pill: true, shadowOffsetY: -2f, addInkBorder: true);
            _previewPillTxt = CartoonUITheme.CreateComicText("PreviewTxt", _previewPillObj.transform,
                Vector2.zero, Vector2.one, new Vector2(6f, 0f), new Vector2(-6f, 0f),
                "LIVE PREVIEW", 13.5f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center, true, false);
            _previewPillObj.SetActive(false);

            // Bottom Showroom Controls: [< SPIN]  [TEST KO FX (Y)]  [SPIN >]
            CartoonUITheme.CreateComicButton("SpinLeftBtn", vpBox.transform,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(14f, 12f), new Vector2(98f, 34f),
                CartoonUITheme.NavyPanel, "< SPIN", 14f, CartoonUITheme.SunGold,
                () => { if (_showroom != null) _showroom.RotateByDegrees(42f); PlayClickSfx(); },
                out _, out _, pill: true, shadowY: -2f);

            CartoonUITheme.CreateComicButton("TestKoFxBtn", vpBox.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 12f), new Vector2(198f, 34f),
                CartoonUITheme.HotOrange, "TEST KO FX [Y]", 14f, CartoonUITheme.InkNavy,
                TriggerKoFxPreviewNow, out _, out _, pill: true, shadowY: -2f);

            CartoonUITheme.CreateComicButton("SpinRightBtn", vpBox.transform,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-14f, 12f), new Vector2(98f, 34f),
                CartoonUITheme.NavyPanel, "SPIN >", 14f, CartoonUITheme.SunGold,
                () => { if (_showroom != null) _showroom.RotateByDegrees(-42f); PlayClickSfx(); },
                out _, out _, pill: true, shadowY: -2f);

            Transform vpBorder = vpBox.transform.Find("MB_ComicBorder");
            if (vpBorder != null) vpBorder.SetAsLastSibling();

            // Lower-left Loadout Summary & XP Bar Card
            GameObject infoCard = new GameObject("ShowroomLoadoutCard", typeof(RectTransform));
            infoCard.transform.SetParent(leftPane.transform, false);
            RectTransform icRt = infoCard.GetComponent<RectTransform>();
            icRt.anchorMin = new Vector2(0f, 0f);
            icRt.anchorMax = new Vector2(1f, 1f);
            icRt.offsetMin = Vector2.zero;
            icRt.offsetMax = new Vector2(0f, -490f);
            Image icBg = infoCard.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(icBg, CartoonUITheme.CreamCard, pill: false, shadowOffsetY: -5f, addInkBorder: true);

            _loadoutSummaryTxt = CartoonUITheme.CreateComicText("LoadoutSummary", infoCard.transform,
                new Vector2(0f, 0.28f), new Vector2(1f, 1f), new Vector2(14f, 2f), new Vector2(-14f, -8f),
                "", 14.5f, CartoonUITheme.InkNavy, TextAlignmentOptions.MidlineLeft, true, false);
            _loadoutSummaryTxt.richText = true;
            _loadoutSummaryTxt.enableWordWrapping = true;
            _loadoutSummaryTxt.enableAutoSizing = true;
            _loadoutSummaryTxt.fontSizeMin = 11f;
            _loadoutSummaryTxt.fontSizeMax = 14.5f;

            // Slim Career XP bar at bottom of Showroom Loadout card
            GameObject xpTrack = new GameObject("ShowroomXpTrack", typeof(RectTransform));
            xpTrack.transform.SetParent(infoCard.transform, false);
            RectTransform xtRt = xpTrack.GetComponent<RectTransform>();
            xtRt.anchorMin = new Vector2(0f, 0f);
            xtRt.anchorMax = new Vector2(1f, 0f);
            xtRt.offsetMin = new Vector2(14f, 34f);
            xtRt.offsetMax = new Vector2(-14f, 56f);
            Image xtImg = xpTrack.AddComponent<Image>();
            GameObject xpFill = new GameObject("ShowroomXpFill", typeof(RectTransform));
            xpFill.transform.SetParent(xpTrack.transform, false);
            RectTransform xfRt = xpFill.GetComponent<RectTransform>();
            xfRt.anchorMin = Vector2.zero;
            xfRt.anchorMax = new Vector2(0.15f, 1f);
            xfRt.offsetMin = new Vector2(1f, 1f);
            xfRt.offsetMax = new Vector2(-1f, -1f);
            _showroomXpFill = xpFill.AddComponent<Image>();
            CartoonUITheme.StyleProgressBar(xtImg, _showroomXpFill, CartoonUITheme.NavyDeep, CartoonUITheme.ArcadeBlue, 22f);
            _showroomXpTxt = CartoonUITheme.CreateComicText("XpTxt", xpTrack.transform,
                Vector2.zero, Vector2.one, new Vector2(6f, 0f), new Vector2(-6f, 0f),
                "0 / 250 XP", 13f, Color.white, TextAlignmentOptions.Center, true, false);

            CartoonUITheme.CreateComicText("ControlsHint", infoCard.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(10f, 6f), new Vector2(-10f, 30f),
                "LB/RB: TAB  |  D-PAD: PREVIEW  |  A: EQUIP/BUY  |  R-STICK: SPIN",
                11.5f, CartoonUITheme.ArcadeBlueDark, TextAlignmentOptions.Center, true, false);

            Transform icBorder = infoCard.transform.Find("MB_ComicBorder");
            if (icBorder != null) icBorder.SetAsLastSibling();

            // =========================================================================
            // RIGHT PANE: 2-ROW 10-TAB BAR + LOCKER GRID / CAREER WORKSPACE
            // =========================================================================
            GameObject rightPane = new GameObject("LockerPane", typeof(RectTransform));
            rightPane.transform.SetParent(window.transform, false);
            RectTransform rpRt = rightPane.GetComponent<RectTransform>();
            rpRt.anchorMin = new Vector2(0f, 0f);
            rpRt.anchorMax = new Vector2(1f, 1f);
            rpRt.offsetMin = new Vector2(556f, 20f);
            rpRt.offsetMax = new Vector2(-22f, -66f);

            BuildTwoRowTabBar(rightPane.transform);

            GameObject content = new GameObject("ContentRoot", typeof(RectTransform));
            content.transform.SetParent(rightPane.transform, false);
            RectTransform cRt = content.GetComponent<RectTransform>();
            cRt.anchorMin = Vector2.zero;
            cRt.anchorMax = Vector2.one;
            cRt.offsetMin = Vector2.zero;
            cRt.offsetMax = new Vector2(0f, -94f);
            _contentRoot = content.transform;

            Transform wBorder = window.transform.Find("MB_ComicBorder");
            if (wBorder != null) wBorder.SetAsLastSibling();
            ribbon.transform.SetAsLastSibling();

            _modalRoot.SetActive(false);
        }

        private void BuildTwoRowTabBar(Transform parent)
        {
            for (int row = 0; row < 2; row++)
            {
                GameObject rowObj = new GameObject($"TabRow_{row}", typeof(RectTransform));
                rowObj.transform.SetParent(parent, false);
                RectTransform rt = rowObj.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.offsetMin = new Vector2(0f, row == 0 ? -40f : -86f);
                rt.offsetMax = new Vector2(0f, row == 0 ? 0f : -46f);
                HorizontalLayoutGroup hlg = rowObj.AddComponent<HorizontalLayoutGroup>();
                hlg.spacing = 6f;
                hlg.childControlWidth = true;
                hlg.childControlHeight = true;
                hlg.childForceExpandWidth = true;
                hlg.childForceExpandHeight = true;

                for (int col = 0; col < 5; col++)
                {
                    int idx = row * 5 + col;
                    HubTab tab = (HubTab)idx;
                    GameObject tbObj = new GameObject($"TabBtn_{tab}", typeof(RectTransform));
                    tbObj.transform.SetParent(rowObj.transform, false);
                    Image tbBg = tbObj.AddComponent<Image>();
                    CartoonUITheme.StyleComicBox(tbBg, CartoonUITheme.NavyPanelMid, pill: true, shadowOffsetY: -2f, addInkBorder: true);
                    Button btn = tbObj.AddComponent<Button>();
                    btn.targetGraphic = tbBg;
                    btn.onClick.AddListener(() => SelectTab(tab));
                    CartoonUITheme.AttachButtonJuice(tbObj, 1.03f);

                    TextMeshProUGUI lbl = CartoonUITheme.CreateComicText("Label", tbObj.transform,
                        Vector2.zero, Vector2.one, new Vector2(6f, 0f), new Vector2(-6f, 0f),
                        tab.ToString().ToUpperInvariant(), 15f, Color.white, TextAlignmentOptions.Center, true, false);
                    lbl.enableWordWrapping = false;
                    lbl.enableAutoSizing = true;
                    lbl.fontSizeMin = 10.5f;
                    lbl.fontSizeMax = 15f;

                    _tabBgs[idx] = tbBg;
                    _tabTexts[idx] = lbl;
                }
            }
        }

        private void RefreshAll()
        {
            RefreshEntryWidget();
            RefreshModalChrome();
            if (_modalRoot != null && _modalRoot.activeSelf)
            {
                RefreshModalContent();
                SyncShowroomPreview();
            }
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
                _headerRibbonTitle.text = LocalizationManager.Get("prog.garage_3d_title", "3D GARAGE & CAREER");
            if (_headerCoinsText != null)
                _headerCoinsText.text = string.Format(LocalizationManager.Get("prog.coins_fmt", "COINS: {0}"), store.Coins);
            if (_backBtnText != null)
                _backBtnText.text = LocalizationManager.Get("prog.back", "BACK");
            if (_previewPillTxt != null)
                _previewPillTxt.text = LocalizationManager.Get("prog.live_preview", "LIVE PREVIEW");

            string[] tabLabels =
            {
                LocalizationManager.Get("prog.tab.colors", "COLOR"),
                LocalizationManager.Get("prog.tab.paint", "PAINT"),
                LocalizationManager.Get("prog.tab.hats", "HATS"),
                LocalizationManager.Get("prog.tab.wheels", "WHEELS"),
                LocalizationManager.Get("prog.tab.spoilers", "SPOILER"),
                LocalizationManager.Get("prog.tab.trails", "TRAILS"),
                LocalizationManager.Get("prog.tab.underglow", "NEON"),
                LocalizationManager.Get("prog.tab.kofx", "KO FX"),
                LocalizationManager.Get("prog.tab.titles", "TITLES"),
                LocalizationManager.Get("prog.tab.career", "CAREER")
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

        private void RefreshShowroomInfoCard(
            int colIdx, PaintFinishId paint, HatId hat, WheelStyleId wheel,
            SpoilerStyleId spoiler, TrailId trail, UnderglowId glow, KoExplosionId koFx)
        {
            var store = PlayerProgressionStore.Shared;
            Color rankCol = PlayerProgressionStore.GetCareerRankColor(store.Level, store.Prestige);
            bool brightRank = IsBright(rankCol);
            if (_showroomLevelBg != null) _showroomLevelBg.color = rankCol;
            if (_showroomLevelTxt != null)
            {
                _showroomLevelTxt.text = PlayerProgressionStore.FormatLevelBadge(store.Level, store.Prestige);
                _showroomLevelTxt.color = brightRank ? CartoonUITheme.InkNavy : Color.white;
            }

            var tDef = PlayerProgressionStore.GetTitleDef(store.EquippedTitle);
            if (_showroomTitleBg != null) _showroomTitleBg.color = tDef.BannerColor;
            if (_showroomTitleTxt != null)
            {
                _showroomTitleTxt.text = PlayerProgressionStore.GetLocalizedTitle(store.EquippedTitle).ToUpperInvariant();
                _showroomTitleTxt.color = IsBright(tDef.BannerColor) ? CartoonUITheme.InkNavy : Color.white;
            }

            if (_showroomXpFill != null)
                _showroomXpFill.rectTransform.anchorMax = new Vector2(Mathf.Max(0.04f, store.CurrentLevelProgress01), 1f);
            if (_showroomXpTxt != null)
                _showroomXpTxt.text = $"{PlayerProgressionStore.GetCareerRankLabel(store.Level, store.Prestige)}  ·  {store.Data.xpInLevel}/{store.XpRequiredForCurrentLevel} XP";

            if (_loadoutSummaryTxt != null)
            {
                string cName = PlayerProgressionStore.GetLocalizedCarColorName(colIdx);
                string pName = PlayerProgressionStore.GetLocalizedPaintFinishName(paint);
                string hName = LocalizationManager.TranslateText(CosmeticProgressStore.GetDefinition(hat).DisplayName);
                string wName = PlayerProgressionStore.GetLocalizedWheelStyleName(wheel);
                string sName = PlayerProgressionStore.GetLocalizedSpoilerName(spoiler);
                string trName = PlayerProgressionStore.GetLocalizedTrailName(trail);
                string gName = PlayerProgressionStore.GetLocalizedUnderglowName(glow);
                string koName = PlayerProgressionStore.GetLocalizedKoExplosionName(koFx);
                _loadoutSummaryTxt.text =
                    $"<b>{LocalizationManager.Get("prog.tab.colors", "COLOR")}:</b> <color=#0F62C9>{cName}</color>   |   <b>{LocalizationManager.Get("prog.tab.paint", "PAINT")}:</b> <color=#9E24CC>{pName}</color>\n" +
                    $"<b>{LocalizationManager.Get("prog.tab.hats", "HATS")}:</b> <color=#C9480A>{hName}</color>   |   <b>{LocalizationManager.Get("prog.tab.wheels", "WHEELS")}:</b> <color=#0E8A36>{wName}</color>\n" +
                    $"<b>{LocalizationManager.Get("prog.tab.spoilers", "SPOILER")}:</b> <color=#0F62C9>{sName}</color>   |   <b>{LocalizationManager.Get("prog.tab.trails", "TRAILS")}:</b> <color=#C9480A>{trName}</color>\n" +
                    $"<b>{LocalizationManager.Get("prog.tab.underglow", "NEON")}:</b> <color=#9E24CC>{gName}</color>   |   <b>{LocalizationManager.Get("prog.tab.kofx", "KO FX")}:</b> <color=#D9381E>{koName}</color>";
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
                case HubTab.Colors: BuildColorsTab(); break;
                case HubTab.Paint: BuildPaintFinishesTab(); break;
                case HubTab.Hats: BuildHatsTab(); break;
                case HubTab.Wheels: BuildWheelsTab(); break;
                case HubTab.Spoilers:
                    BuildSpoilersTab();
                    if (_showroom != null) _showroom.FocusRearQuarterAngle();
                    break;
                case HubTab.Trails:
                    BuildTrailsTab();
                    if (_showroom != null) _showroom.FocusRearQuarterAngle();
                    break;
                case HubTab.Underglow: BuildUnderglowTab(); break;
                case HubTab.KoFx: BuildKoFxTab(); break;
                case HubTab.Titles: BuildTitlesTab(); break;
                case HubTab.Career: BuildCareerTab(); break;
            }

            if (_focusables.Count > 0)
            {
                _selectedItemIdx = Mathf.Clamp(_selectedItemIdx, 0, _focusables.Count - 1);
                ApplyFocusableHighlight(triggerPreview: false);
            }
        }

        // =========================================================================
        // 10 UNIFIED GARAGE & CAREER TABS
        // =========================================================================

        private void BuildColorsTab()
        {
            var store = PlayerProgressionStore.Shared;
            Transform grid = CreateArmoryGrid(2, new Vector2(394f, 88f), new Vector2(12f, 10f));
            for (int i = 0; i < PlayerProgressionStore.CarColors.Length; i++)
            {
                var def = PlayerProgressionStore.CarColors[i];
                bool unlocked = store.IsCarColorUnlocked(def.ColorIndex);
                bool equipped = store.EquippedCarColorIndex == def.ColorIndex;
                string name = PlayerProgressionStore.GetLocalizedCarColorName(def.ColorIndex).ToUpperInvariant();
                string rule = BuildUnlockRuleString(unlocked, def.UnlockLevel, def.CoinCost, false);
                int capturedColor = def.ColorIndex;

                BuildArmoryCard(grid, $"ColorCard_{def.ColorIndex}", name, rule, def.SwatchColor, Color.Lerp(def.SwatchColor, Color.white, 0.35f),
                    unlocked, equipped, def.CoinCost, !unlocked && def.CoinCost > 0 && store.Coins >= def.CoinCost,
                    onClick: () =>
                    {
                        if (unlocked) { store.EquipCarColor(capturedColor); ClearPreviewOverrides(); PlayClickSfx(); SyncShowroomPreview(); }
                        else if (store.TryPurchaseCarColor(capturedColor)) { ClearPreviewOverrides(); PlayUnlockSfx(); SyncShowroomPreview(); }
                    },
                    onPreview: () => { _previewColor = capturedColor; SyncShowroomPreview(); },
                    compact: true);
            }
        }

        private void BuildPaintFinishesTab()
        {
            var store = PlayerProgressionStore.Shared;
            Transform grid = CreateArmoryGrid(2, new Vector2(394f, 106f), new Vector2(12f, 10f));
            for (int i = 0; i < PlayerProgressionStore.PaintFinishes.Length; i++)
            {
                var def = PlayerProgressionStore.PaintFinishes[i];
                bool unlocked = store.IsPaintFinishUnlocked(def.Id);
                bool equipped = store.EquippedPaintFinish == def.Id;
                string name = PlayerProgressionStore.GetLocalizedPaintFinishName(def.Id).ToUpperInvariant();
                string rule = BuildUnlockRuleString(unlocked, def.UnlockLevel, def.CoinCost, false);
                PaintFinishId captured = def.Id;

                BuildArmoryCard(grid, $"PaintCard_{def.Id}", name, rule, def.PrimaryColor, def.AccentColor,
                    unlocked, equipped, def.CoinCost, !unlocked && def.CoinCost > 0 && store.Coins >= def.CoinCost,
                    onClick: () =>
                    {
                        if (unlocked) { store.EquipPaintFinish(captured); ClearPreviewOverrides(); PlayClickSfx(); SyncShowroomPreview(); }
                        else if (store.TryPurchasePaintFinish(captured)) { ClearPreviewOverrides(); PlayUnlockSfx(); SyncShowroomPreview(); }
                    },
                    onPreview: () => { _previewPaint = captured; SyncShowroomPreview(); },
                    compact: true);
            }
        }

        private void BuildWheelsTab()
        {
            var store = PlayerProgressionStore.Shared;
            Transform grid = CreateArmoryGrid(2, new Vector2(394f, 128f), new Vector2(12f, 12f));
            for (int i = 0; i < PlayerProgressionStore.WheelStyles.Length; i++)
            {
                var def = PlayerProgressionStore.WheelStyles[i];
                bool unlocked = store.IsWheelStyleUnlocked(def.Id);
                bool equipped = store.EquippedWheelStyle == def.Id;
                string name = PlayerProgressionStore.GetLocalizedWheelStyleName(def.Id).ToUpperInvariant();
                string rule = BuildUnlockRuleString(unlocked, def.UnlockLevel, def.CoinCost, false);
                WheelStyleId captured = def.Id;

                BuildArmoryCard(grid, $"WheelCard_{def.Id}", name, rule, def.RimColor, def.AccentColor,
                    unlocked, equipped, def.CoinCost, !unlocked && def.CoinCost > 0 && store.Coins >= def.CoinCost,
                    onClick: () =>
                    {
                        if (unlocked) { store.EquipWheelStyle(captured); ClearPreviewOverrides(); PlayClickSfx(); SyncShowroomPreview(); }
                        else if (store.TryPurchaseWheelStyle(captured)) { ClearPreviewOverrides(); PlayUnlockSfx(); SyncShowroomPreview(); }
                    },
                    onPreview: () => { _previewWheel = captured; SyncShowroomPreview(); });
            }
        }

        private void BuildSpoilersTab()
        {
            var store = PlayerProgressionStore.Shared;
            Transform grid = CreateArmoryGrid(2, new Vector2(394f, 128f), new Vector2(12f, 12f));
            for (int i = 0; i < PlayerProgressionStore.SpoilerStyles.Length; i++)
            {
                var def = PlayerProgressionStore.SpoilerStyles[i];
                bool unlocked = store.IsSpoilerUnlocked(def.Id);
                bool equipped = store.EquippedSpoiler == def.Id;
                string name = PlayerProgressionStore.GetLocalizedSpoilerName(def.Id).ToUpperInvariant();
                string rule = BuildUnlockRuleString(unlocked, def.UnlockLevel, def.CoinCost, false);
                SpoilerStyleId captured = def.Id;

                BuildArmoryCard(grid, $"SpoilerCard_{def.Id}", name, rule, def.PrimaryColor, def.AccentColor,
                    unlocked, equipped, def.CoinCost, !unlocked && def.CoinCost > 0 && store.Coins >= def.CoinCost,
                    onClick: () =>
                    {
                        if (unlocked) { store.EquipSpoiler(captured); ClearPreviewOverrides(); PlayClickSfx(); SyncShowroomPreview(); }
                        else if (store.TryPurchaseSpoiler(captured)) { ClearPreviewOverrides(); PlayUnlockSfx(); SyncShowroomPreview(); }
                    },
                    onPreview: () => { _previewSpoiler = captured; SyncShowroomPreview(); });
            }
        }

        private void BuildKoFxTab()
        {
            var store = PlayerProgressionStore.Shared;
            Transform grid = CreateArmoryGrid(2, new Vector2(394f, 128f), new Vector2(12f, 12f));
            for (int i = 0; i < PlayerProgressionStore.KoExplosions.Length; i++)
            {
                var def = PlayerProgressionStore.KoExplosions[i];
                bool unlocked = store.IsKoExplosionUnlocked(def.Id);
                bool equipped = store.EquippedKoExplosion == def.Id;
                string name = PlayerProgressionStore.GetLocalizedKoExplosionName(def.Id).ToUpperInvariant();
                string rule = BuildUnlockRuleString(unlocked, def.UnlockLevel, def.CoinCost, false);
                KoExplosionId captured = def.Id;

                BuildArmoryCard(grid, $"KoFxCard_{def.Id}", name, rule, def.PrimaryColor, def.SecondaryColor,
                    unlocked, equipped, def.CoinCost, !unlocked && def.CoinCost > 0 && store.Coins >= def.CoinCost,
                    onClick: () =>
                    {
                        if (unlocked) { store.EquipKoExplosion(captured); ClearPreviewOverrides(); TriggerKoFxPreviewNow(); }
                        else if (store.TryPurchaseKoExplosion(captured)) { ClearPreviewOverrides(); TriggerKoFxPreviewNow(); }
                    },
                    onPreview: () => { _previewKoFx = captured; SyncShowroomPreview(); _showroom?.TriggerKoExplosionPreview(captured); });
            }
        }

        private void BuildTrailsTab()
        {
            var store = PlayerProgressionStore.Shared;
            Transform grid = CreateArmoryGrid(2, new Vector2(394f, 128f), new Vector2(12f, 12f));
            for (int i = 0; i < PlayerProgressionStore.Trails.Length; i++)
            {
                var def = PlayerProgressionStore.Trails[i];
                bool unlocked = store.IsTrailUnlocked(def.Id);
                bool equipped = store.EquippedTrail == def.Id;
                string name = PlayerProgressionStore.GetLocalizedTrailName(def.Id).ToUpperInvariant();
                string rule = BuildUnlockRuleString(unlocked, def.UnlockLevel, def.CoinCost, false);
                TrailId captured = def.Id;

                BuildArmoryCard(grid, $"TrailCard_{def.Id}", name, rule, def.PrimaryColor, def.SecondaryColor,
                    unlocked, equipped, def.CoinCost, !unlocked && def.CoinCost > 0 && store.Coins >= def.CoinCost,
                    onClick: () =>
                    {
                        if (unlocked) { store.EquipTrail(captured); ClearPreviewOverrides(); PlayClickSfx(); SyncShowroomPreview(); }
                        else if (store.TryPurchaseTrail(captured)) { ClearPreviewOverrides(); PlayUnlockSfx(); SyncShowroomPreview(); }
                    },
                    onPreview: () => { _previewTrail = captured; SyncShowroomPreview(); });
            }
        }

        private void BuildUnderglowTab()
        {
            var store = PlayerProgressionStore.Shared;
            Transform grid = CreateArmoryGrid(2, new Vector2(394f, 128f), new Vector2(12f, 12f));
            for (int i = 0; i < PlayerProgressionStore.Underglows.Length; i++)
            {
                var def = PlayerProgressionStore.Underglows[i];
                bool unlocked = store.IsUnderglowUnlocked(def.Id);
                bool equipped = store.EquippedUnderglow == def.Id;
                string name = PlayerProgressionStore.GetLocalizedUnderglowName(def.Id).ToUpperInvariant();
                string rule = BuildUnlockRuleString(unlocked, def.UnlockLevel, def.CoinCost, false);
                Color secondary = def.IsRainbow ? CartoonUITheme.ArcadeBlue : Color.Lerp(def.GlowColor, Color.white, 0.45f);
                UnderglowId captured = def.Id;

                BuildArmoryCard(grid, $"GlowCard_{def.Id}", name, rule, def.GlowColor, secondary,
                    unlocked, equipped, def.CoinCost, !unlocked && def.CoinCost > 0 && store.Coins >= def.CoinCost,
                    onClick: () =>
                    {
                        if (unlocked) { store.EquipUnderglow(captured); ClearPreviewOverrides(); PlayClickSfx(); SyncShowroomPreview(); }
                        else if (store.TryPurchaseUnderglow(captured)) { ClearPreviewOverrides(); PlayUnlockSfx(); SyncShowroomPreview(); }
                    },
                    onPreview: () => { _previewGlow = captured; SyncShowroomPreview(); });
            }
        }

        private void BuildTitlesTab()
        {
            var store = PlayerProgressionStore.Shared;
            Transform grid = CreateArmoryGrid(2, new Vector2(394f, 88f), new Vector2(12f, 10f));
            for (int i = 0; i < PlayerProgressionStore.Titles.Length; i++)
            {
                var def = PlayerProgressionStore.Titles[i];
                bool unlocked = store.IsTitleUnlocked(def.Id);
                bool equipped = store.EquippedTitle == def.Id;
                string name = PlayerProgressionStore.GetLocalizedTitle(def.Id).ToUpperInvariant();
                string rule = BuildUnlockRuleString(unlocked, def.UnlockLevel, def.CoinCost, def.RequiresPrestige);
                TitleId captured = def.Id;

                BuildArmoryCard(grid, $"TitleCard_{def.Id}", name, rule, def.BannerColor, def.BannerColor,
                    unlocked, equipped, def.CoinCost, !unlocked && !def.RequiresPrestige && def.CoinCost > 0 && store.Coins >= def.CoinCost,
                    onClick: () =>
                    {
                        if (unlocked) { store.EquipTitle(captured); PlayClickSfx(); }
                        else if (store.TryPurchaseTitle(captured)) { PlayUnlockSfx(); }
                    },
                    onPreview: null,
                    compact: true);
            }
        }

        private void BuildHatsTab()
        {
            var hatStore = CosmeticProgressStore.Shared;
            HatId equippedP1 = hatStore.GetEquippedHat(0);

            GameObject host = new GameObject("HatCardsGrid", typeof(RectTransform));
            host.transform.SetParent(_contentRoot, false);
            RectTransform rt = host.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(0f, 40f);
            rt.offsetMax = Vector2.zero;

            GridLayoutGroup glg = host.AddComponent<GridLayoutGroup>();
            glg.cellSize = new Vector2(394f, 70f);
            glg.spacing = new Vector2(12f, 6f);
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
                dRt.anchoredPosition = new Vector2(10f, 0f);
                dRt.sizeDelta = new Vector2(46f, 46f);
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
                    new Vector2(70f, 0f), new Vector2(-118f, -2f),
                    LocalizationManager.TranslateText(def.DisplayName).ToUpperInvariant(), 16f,
                    unlocked ? CartoonUITheme.InkNavy : CartoonUITheme.CreamCard,
                    TextAlignmentOptions.MidlineLeft, bold: true, addShadow: false);
                nameTmp.enableWordWrapping = false;
                nameTmp.enableAutoSizing = true;
                nameTmp.fontSizeMin = 11f;
                nameTmp.fontSizeMax = 16f;

                string hintStr = unlocked
                    ? LocalizationManager.Get("prog.unlocked", "UNLOCKED")
                    : (def.Metric == HatUnlockMetric.CampaignLevel || def.Metric == HatUnlockMetric.RoadEasterEgg
                        ? def.UnlockHint
                        : $"{def.UnlockHint} ({cur}/{def.Threshold})");
                TextMeshProUGUI hintTmp = CartoonUITheme.CreateComicText("HatHint", card.transform,
                    new Vector2(0f, 0.04f), new Vector2(1f, 0.48f),
                    new Vector2(70f, 2f), new Vector2(-118f, 0f),
                    hintStr, 12.5f,
                    unlocked ? CartoonUITheme.ArcadeBlueDark : CartoonUITheme.SoftSlate,
                    TextAlignmentOptions.MidlineLeft, bold: true, addShadow: false);
                hintTmp.enableWordWrapping = false;
                hintTmp.enableAutoSizing = true;
                hintTmp.fontSizeMin = 9.5f;
                hintTmp.fontSizeMax = 12.5f;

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

                Action equipHatAction = () =>
                {
                    if (hatStore.SetEquippedHat(0, capturedHat))
                    {
                        if (MotorBrawl.Online.OnlineMultiplayerManager.Instance != null)
                            MotorBrawl.Online.OnlineMultiplayerManager.Instance.NotifyLocalLobbyHatChanged(0, capturedHat);
                        ClearPreviewOverrides();
                        PlayClickSfx();
                        RefreshAll();
                    }
                };

                Button eqBtn = CartoonUITheme.CreateComicButton("HatActionBtn", card.transform,
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                    new Vector2(-10f, 0f), new Vector2(102f, 36f),
                    btnCol, btnLabel, 13.5f, btnFg, () => equipHatAction(), out _, out TextMeshProUGUI eqTxt, pill: true, shadowY: -2f);
                eqBtn.interactable = unlocked && !equipped;
                RegisterFocusable(card, bCol, unlocked && !equipped, equipHatAction, () => { _previewHat = capturedHat; SyncShowroomPreview(); });
                if (eqTxt != null)
                {
                    eqTxt.enableWordWrapping = false;
                    eqTxt.enableAutoSizing = true;
                    eqTxt.fontSizeMin = 9.5f;
                    eqTxt.fontSizeMax = 13.5f;
                }

                Transform cBorder = card.transform.Find("MB_ComicBorder");
                if (cBorder != null) cBorder.SetAsLastSibling();
            }

            Action resetAction = () =>
            {
                if (HatPickerLobbyUI.Instance != null) HatPickerLobbyUI.Instance.ResetAllCosmeticProgress();
                else CosmeticProgressStore.Shared.ResetProgress();
                ClearPreviewOverrides();
                PlayClickSfx();
                RefreshAll();
            };

            Button resetBtn = CartoonUITheme.CreateComicButton("ResetUnlocksButton", _contentRoot,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 0f), new Vector2(198f, 34f),
                CartoonUITheme.HotOrange, "RESET UNLOCKS", 14f, Color.white,
                () => resetAction(), out _, out _, pill: true, shadowY: -2f);
            RegisterFocusable(resetBtn.gameObject, CartoonUITheme.InkNavy, true, resetAction);
        }

        private void BuildCareerTab()
        {
            var store = PlayerProgressionStore.Shared;
            var d = store.Data;

            // TOP: 4 compact Career Stat Pills
            GameObject statsRow = new GameObject("CareerStatsRow", typeof(RectTransform));
            statsRow.transform.SetParent(_contentRoot, false);
            RectTransform srRt = statsRow.GetComponent<RectTransform>();
            srRt.anchorMin = new Vector2(0f, 1f);
            srRt.anchorMax = new Vector2(1f, 1f);
            srRt.offsetMin = new Vector2(0f, -80f);
            srRt.offsetMax = Vector2.zero;
            HorizontalLayoutGroup shlg = statsRow.AddComponent<HorizontalLayoutGroup>();
            shlg.spacing = 10f;
            shlg.childControlWidth = true;
            shlg.childControlHeight = true;
            shlg.childForceExpandWidth = true;
            shlg.childForceExpandHeight = true;

            CreateStatCard(statsRow.transform, LocalizationManager.Get("prog.stat.matches", "MATCHES / WINS"), $"{d.totalMatches} / {d.totalWins}", CartoonUITheme.ArcadeBlueDark);
            CreateStatCard(statsRow.transform, LocalizationManager.Get("prog.stat.streak", "WIN STREAK (BEST)"), $"{d.currentWinStreak} ({d.bestWinStreak})", CartoonUITheme.HotOrange);
            CreateStatCard(statsRow.transform, LocalizationManager.Get("prog.stat.kos", "KNOCKOUTS"), d.totalEliminations.ToString(), CartoonUITheme.CoralRed);
            CreateStatCard(statsRow.transform, LocalizationManager.Get("prog.stat.drops", "GARAGE DROPS"), d.totalGarageDrops.ToString(), CartoonUITheme.RoyalPurple);

            // MIDDLE: 3 Active Contracts
            GameObject contractsBox = new GameObject("ContractsPanel", typeof(RectTransform));
            contractsBox.transform.SetParent(_contentRoot, false);
            RectTransform cRt = contractsBox.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0f, 0.42f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.offsetMin = new Vector2(0f, 8f);
            cRt.offsetMax = new Vector2(0f, -90f);
            Image cBg = contractsBox.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(cBg, CartoonUITheme.NavyPanelMid, pill: false, shadowOffsetY: -4f, addInkBorder: true);

            CartoonUITheme.CreateComicText("ContractsHeader", contractsBox.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(14f, -36f), new Vector2(-14f, -4f),
                LocalizationManager.Get("prog.contracts_header", "ACTIVE CONTRACTS (PLAY ANY MODE)"),
                17f, CartoonUITheme.SunGold, TextAlignmentOptions.MidlineLeft, true, true);

            GameObject listObj = new GameObject("ContractCards", typeof(RectTransform));
            listObj.transform.SetParent(contractsBox.transform, false);
            RectTransform lcRt = listObj.GetComponent<RectTransform>();
            lcRt.anchorMin = Vector2.zero;
            lcRt.anchorMax = Vector2.one;
            lcRt.offsetMin = new Vector2(12f, 10f);
            lcRt.offsetMax = new Vector2(-12f, -38f);
            VerticalLayoutGroup vlg = listObj.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 6f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = true;

            for (int i = 0; i < d.activeContracts.Count; i++)
                BuildContractRow(listObj.transform, i, d.activeContracts[i], store);

            Transform cBorder = contractsBox.transform.Find("MB_ComicBorder");
            if (cBorder != null) cBorder.SetAsLastSibling();

            // BOTTOM: 5 Mode Mastery Tracks + Prestige CTA
            GameObject masteryBox = new GameObject("MasteryPanel", typeof(RectTransform));
            masteryBox.transform.SetParent(_contentRoot, false);
            RectTransform maRt = masteryBox.GetComponent<RectTransform>();
            maRt.anchorMin = new Vector2(0f, 0f);
            maRt.anchorMax = new Vector2(1f, 0.42f);
            maRt.offsetMin = new Vector2(0f, 54f);
            maRt.offsetMax = new Vector2(0f, -4f);
            Image maBg = masteryBox.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(maBg, CartoonUITheme.NavyPanelMid, pill: false, shadowOffsetY: -4f, addInkBorder: true);

            CartoonUITheme.CreateComicText("MasteryHeader", masteryBox.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(14f, -34f), new Vector2(-14f, -4f),
                LocalizationManager.Get("prog.mastery_header", "MODE MASTERY RANKS"),
                16.5f, CartoonUITheme.ArcadeBlue, TextAlignmentOptions.MidlineLeft, true, true);

            GameObject mList = new GameObject("MasteryRows", typeof(RectTransform));
            mList.transform.SetParent(masteryBox.transform, false);
            RectTransform mlRt = mList.GetComponent<RectTransform>();
            mlRt.anchorMin = Vector2.zero;
            mlRt.anchorMax = Vector2.one;
            mlRt.offsetMin = new Vector2(14f, 8f);
            mlRt.offsetMax = new Vector2(-14f, -34f);
            VerticalLayoutGroup mvlg = mList.AddComponent<VerticalLayoutGroup>();
            mvlg.spacing = 4f;
            mvlg.childControlWidth = true;
            mvlg.childControlHeight = true;
            mvlg.childForceExpandWidth = true;
            mvlg.childForceExpandHeight = true;

            Color[] modeColors = { CartoonUITheme.ArcadeBlue, CartoonUITheme.RoyalPurple, CartoonUITheme.Emerald, CartoonUITheme.HotOrange, CartoonUITheme.SunGold };
            for (int m = 0; m < 5; m++)
                BuildMasteryRow(mList.transform, (MasteryModeId)m, store.GetModeMasteryXp((MasteryModeId)m), modeColors[m]);

            Transform mBorder = masteryBox.transform.Find("MB_ComicBorder");
            if (mBorder != null) mBorder.SetAsLastSibling();

            bool canPrestige = store.CanPrestige;
            string prestigeLabel = canPrestige
                ? LocalizationManager.Get("prog.prestige_btn", "PRESTIGE NOW! (+15% XP & +500 C)")
                : LocalizationManager.Get("prog.prestige_locked", "PRESTIGE AT LV 50 (+15% XP FOREVER)");
            Action prestigeAct = () => { if (store.TryPrestige()) PlayUnlockSfx(); };
            Button pBtn = CartoonUITheme.CreateComicButton("PrestigeBtn", _contentRoot,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 0f), new Vector2(0f, 44f),
                canPrestige ? CartoonUITheme.SunGold : CartoonUITheme.NavyPanelMid,
                prestigeLabel, 15.5f, canPrestige ? CartoonUITheme.InkNavy : CartoonUITheme.SoftSlate,
                () => prestigeAct(), out _, out TextMeshProUGUI pBtnTxt, pill: true, shadowY: -3f);
            pBtn.interactable = canPrestige;
            RegisterFocusable(pBtn.gameObject, CartoonUITheme.InkNavy, canPrestige, prestigeAct);
            if (pBtnTxt != null)
            {
                pBtnTxt.enableWordWrapping = false;
                pBtnTxt.enableAutoSizing = true;
                pBtnTxt.fontSizeMin = 11f;
                pBtnTxt.fontSizeMax = 15.5f;
            }
        }

        private void BuildContractRow(Transform parent, int slotIdx, ActiveContractState state, PlayerProgressionStore store)
        {
            ContractTemplate tpl = PlayerProgressionStore.GetContractTemplate(state.templateId);
            GameObject row = new GameObject($"ContractRow_{slotIdx}", typeof(RectTransform));
            row.transform.SetParent(parent, false);
            Image bg = row.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(bg, CartoonUITheme.CreamCard, pill: false, shadowOffsetY: -2f, addInkBorder: true);

            string desc = string.Format(LocalizationManager.Get(tpl.TitleKey, tpl.FallbackTitle), tpl.Target);
            TextMeshProUGUI titleTxt = CartoonUITheme.CreateComicText("Desc", row.transform,
                new Vector2(0f, 0.45f), new Vector2(0.78f, 1f), new Vector2(12f, 0f), new Vector2(-6f, -2f),
                desc.ToUpperInvariant(), 14.5f, CartoonUITheme.InkNavy, TextAlignmentOptions.MidlineLeft, true, false);
            titleTxt.enableWordWrapping = false;
            titleTxt.enableAutoSizing = true;
            titleTxt.fontSizeMin = 10.5f;
            titleTxt.fontSizeMax = 14.5f;

            float ratio = Mathf.Clamp01((float)state.progress / Mathf.Max(1, tpl.Target));
            GameObject track = new GameObject("ProgTrack", typeof(RectTransform));
            track.transform.SetParent(row.transform, false);
            RectTransform trRt = track.GetComponent<RectTransform>();
            trRt.anchorMin = new Vector2(0f, 0f);
            trRt.anchorMax = new Vector2(0.48f, 0.42f);
            trRt.offsetMin = new Vector2(12f, 6f);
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
            CartoonUITheme.StyleProgressBar(trImg, fImg, CartoonUITheme.NavyDeep, CartoonUITheme.Emerald, 16f);

            CartoonUITheme.CreateComicText("ProgNum", track.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                $"{state.progress} / {tpl.Target}", 12f, Color.white, TextAlignmentOptions.Center, true, false);

            string coinsShort = LocalizationManager.Get("prog.coins_short", "C");
            CartoonUITheme.CreateComicText("Reward", row.transform,
                new Vector2(0.50f, 0f), new Vector2(0.78f, 0.46f), new Vector2(4f, 2f), new Vector2(-4f, -2f),
                $"+{tpl.RewardXp} XP  +{tpl.RewardCoins}{coinsShort}", 12.5f, CartoonUITheme.RoyalPurpleDark, TextAlignmentOptions.Center, true, false);

            int capturedSlot = slotIdx;
            bool canAfford = store.Coins >= PlayerProgressionStore.ContractRerollCost;
            string rerollFmt = LocalizationManager.Get("prog.reroll_fmt", "REROLL ({0})");
            Action rerollAct = () => { if (store.TryRerollContract(capturedSlot)) PlayClickSfx(); };
            Button rerollBtn = CartoonUITheme.CreateComicButton("RerollBtn", row.transform,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-8f, 0f), new Vector2(116f, 34f),
                canAfford ? CartoonUITheme.SunGold : CartoonUITheme.SoftSlate,
                string.Format(rerollFmt, PlayerProgressionStore.ContractRerollCost), 12.5f, CartoonUITheme.InkNavy,
                () => rerollAct(), out _, out TextMeshProUGUI rbTxt, pill: true, shadowY: -2f);
            rerollBtn.interactable = canAfford;
            RegisterFocusable(row, CartoonUITheme.InkNavy, canAfford, rerollAct);
            if (rbTxt != null)
            {
                rbTxt.enableWordWrapping = false;
                rbTxt.enableAutoSizing = true;
                rbTxt.fontSizeMin = 9.5f;
                rbTxt.fontSizeMax = 12.5f;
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
                PlayerProgressionStore.GetModeName(mode), 14f, CartoonUITheme.CreamCard, TextAlignmentOptions.MidlineLeft, true, false);
            nameTxt.enableWordWrapping = false;
            nameTxt.enableAutoSizing = true;
            nameTxt.fontSizeMin = 10.5f;
            nameTxt.fontSizeMax = 14f;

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
            CartoonUITheme.StyleProgressBar(trImg, fImg, CartoonUITheme.NavyDeep, fillColor, 16f);

            string rankFmt = LocalizationManager.Get("prog.mastery_rank_fmt", "RANK {0}/{1}");
            CartoonUITheme.CreateComicText("RankTxt", row.transform,
                new Vector2(0.82f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero,
                string.Format(rankFmt, rank, PlayerProgressionStore.MaxMasteryRank),
                13.5f, CartoonUITheme.SunGold, TextAlignmentOptions.MidlineRight, true, false);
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
            Action onPreview,
            bool compact = false)
        {
            GameObject card = new GameObject(objName, typeof(RectTransform));
            card.transform.SetParent(parent, false);
            Image bg = card.AddComponent<Image>();
            Color cardFill = equipped ? CartoonUITheme.CreamCard : (unlocked ? CartoonUITheme.CreamWarm : CartoonUITheme.NavyPanelMid);
            Color borderCol = equipped ? CartoonUITheme.Emerald : (unlocked ? CartoonUITheme.SunGold : CartoonUITheme.InkNavy);
            CartoonUITheme.StyleComicBox(bg, cardFill, pill: false, shadowOffsetY: -3f, addInkBorder: true, borderColor: borderCol);

            // Clicking anywhere on the card live-previews on the 3D Showroom car!
            if (onPreview != null)
            {
                Button cardPreviewBtn = card.AddComponent<Button>();
                cardPreviewBtn.transition = Selectable.Transition.None;
                cardPreviewBtn.navigation = new Navigation { mode = Navigation.Mode.None };
                cardPreviewBtn.onClick.AddListener(() => { onPreview.Invoke(); PlayClickSfx(); });
            }

            float swatchSize = compact ? 48f : 62f;
            GameObject swObj = new GameObject("Swatch", typeof(RectTransform));
            swObj.transform.SetParent(card.transform, false);
            RectTransform swRt = swObj.GetComponent<RectTransform>();
            swRt.anchorMin = new Vector2(0f, 0.5f);
            swRt.anchorMax = new Vector2(0f, 0.5f);
            swRt.pivot = new Vector2(0f, 0.5f);
            swRt.anchoredPosition = new Vector2(12f, 0f);
            swRt.sizeDelta = new Vector2(swatchSize, swatchSize);
            Image swImg = swObj.AddComponent<Image>();
            swImg.raycastTarget = false;
            CartoonUITheme.StyleComicCircle(swImg, primaryColor, -2f, true, CartoonUITheme.InkNavy);

            GameObject coreObj = new GameObject("SwatchCore", typeof(RectTransform));
            coreObj.transform.SetParent(swObj.transform, false);
            RectTransform coRt = coreObj.GetComponent<RectTransform>();
            coRt.anchorMin = new Vector2(0.28f, 0.28f);
            coRt.anchorMax = new Vector2(0.72f, 0.72f);
            coRt.offsetMin = Vector2.zero;
            coRt.offsetMax = Vector2.zero;
            Image coImg = coreObj.AddComponent<Image>();
            coImg.raycastTarget = false;
            CartoonUITheme.StyleComicCircle(coImg, secondaryColor, 0f, false);

            float textLeft = swatchSize + 22f;
            Color mainFg = unlocked ? CartoonUITheme.InkNavy : CartoonUITheme.CreamCard;
            Color subFg = unlocked ? CartoonUITheme.ArcadeBlueDark : CartoonUITheme.SoftSlate;

            TextMeshProUGUI nameTxt = CartoonUITheme.CreateComicText("ItemName", card.transform,
                new Vector2(0f, 0.46f), new Vector2(1f, 1f), new Vector2(textLeft, 0f), new Vector2(-118f, -4f),
                itemName, compact ? 15.5f : 17.5f, mainFg, TextAlignmentOptions.MidlineLeft, true, false);
            nameTxt.raycastTarget = false;
            nameTxt.enableWordWrapping = false;
            nameTxt.enableAutoSizing = true;
            nameTxt.fontSizeMin = 11f;
            nameTxt.fontSizeMax = compact ? 15.5f : 17.5f;

            TextMeshProUGUI subTxt = CartoonUITheme.CreateComicText("ItemRule", card.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0.50f), new Vector2(textLeft, 4f), new Vector2(-118f, 0f),
                subtitle, compact ? 12f : 13.5f, subFg, TextAlignmentOptions.MidlineLeft, true, false);
            subTxt.raycastTarget = false;
            subTxt.enableWordWrapping = false;
            subTxt.enableAutoSizing = true;
            subTxt.fontSizeMin = 9.5f;
            subTxt.fontSizeMax = compact ? 12f : 13.5f;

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
                new Vector2(-10f, 0f), new Vector2(102f, compact ? 36f : 42f),
                btnColor, btnLabel, 13.5f, btnTextColor, onClick, out _, out TextMeshProUGUI abTxt, pill: true, shadowY: -2f);
            actionBtn.interactable = interactable;
            RegisterFocusable(card, borderCol, interactable, () => onClick?.Invoke(), onPreview);
            if (abTxt != null)
            {
                abTxt.enableWordWrapping = false;
                abTxt.enableAutoSizing = true;
                abTxt.fontSizeMin = 9.5f;
                abTxt.fontSizeMax = 13.5f;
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
                new Vector2(0f, 0.55f), new Vector2(1f, 1f), new Vector2(8f, 0f), new Vector2(-8f, -4f),
                label, 12f, CartoonUITheme.SoftSlate, TextAlignmentOptions.Center, true, false);
            lbl.enableWordWrapping = false;
            lbl.enableAutoSizing = true;
            lbl.fontSizeMin = 9.5f;
            lbl.fontSizeMax = 12f;

            TextMeshProUGUI val = CartoonUITheme.CreateComicText("Val", card.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0.60f), new Vector2(8f, 4f), new Vector2(-8f, 0f),
                value, 22f, CartoonUITheme.SunGold, TextAlignmentOptions.Center, true, true);
            val.enableWordWrapping = false;
            val.enableAutoSizing = true;
            val.fontSizeMin = 14f;
            val.fontSizeMax = 22f;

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

    internal sealed class ShowroomDragSpinner : MonoBehaviour, IDragHandler
    {
        public Action<float> OnDragDeltaX;
        public void OnDrag(PointerEventData eventData) => OnDragDeltaX?.Invoke(eventData.delta.x);
    }

    internal sealed class GarageCardHoverPreview : MonoBehaviour, IPointerEnterHandler
    {
        public Action OnHover;
        public void OnPointerEnter(PointerEventData eventData) => OnHover?.Invoke();
    }
}
