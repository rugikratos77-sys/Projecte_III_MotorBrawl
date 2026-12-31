using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.Cosmetics;
using MotorBrawl.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MotorBrawl.Campaign
{
    /// <summary>
    /// F-074 / F-075: Single-Player Campaign integrated directly into the native Main Menu button stack
    /// (Play, Campaign, Settings, Credits, Exit) plus 6-stage Campaign Map modal showing every MotorBrawl
    /// map & mode, unlockable hat rewards, final Golden Hat trophy milestone, and secret Road Mode Unusual Hat badge.
    /// </summary>
    public class CampaignMenuUI : MonoBehaviour
    {
        public static CampaignMenuUI Instance { get; private set; }
        public static bool IsAnyModalOpen => Instance != null && Instance.IsModalOpen;
        public static int LastModalClosedFrame { get; private set; } = -1;

        private GameObject _canvasObj;
        private GameObject _integratedButtonObj;
        private TextMeshProUGUI _integratedButtonText;
        private GameObject _modalBackdrop;
        private CanvasGroup _modalBackdropCg;
        private RectTransform _modalWindowRt;
        private float _modalAnimTimer;
        private bool _modalFadingOut;
        private Transform _cardsGrid;
        private TextMeshProUGUI _progressFooterText;
        private TextMeshProUGUI _continueBtnText;
        private Button _continueBtn;
        private MainMenuManageInputs _mainMenuInputs;
        private readonly List<GameObject> _levelCardObjects = new List<GameObject>();
        private int _selectedLevelNumber = 1;
        private int _openedFrame = -1;
        private bool _prevStickLeft;
        private bool _prevStickRight;
        private bool _prevStickUp;
        private bool _prevStickDown;
        private bool _prevAcceptHeld;
        private bool _prevDeclineHeld;

        public bool IsModalOpen => _modalBackdrop != null && _modalBackdrop.activeSelf && !_modalFadingOut;

        private void Awake()
        {
            Instance = this;
        }

        private void Start()
        {
            if (SceneManager.GetActiveScene().name != "Menu")
            {
                enabled = false;
                return;
            }

            CartoonUITheme.RefreshFontCache();
            _mainMenuInputs = FindObjectOfType<MainMenuManageInputs>();
            BuildUI();
            RefreshView();

            CosmeticProgressStore.Shared.OnProgressChanged += RefreshView;
            LocalizationManager.OnLanguageChanged += HandleLanguageChanged;

            if (CampaignSession.OpenCampaignModalOnMenuLoad)
            {
                CampaignSession.OpenCampaignModalOnMenuLoad = false;
                OpenModal();
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            CosmeticProgressStore.Shared.OnProgressChanged -= RefreshView;
            LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
            if (_canvasObj != null) Destroy(_canvasObj);
        }

        private void HandleLanguageChanged(GameLanguage _)
        {
            RefreshView();
        }

        private void Update()
        {
            if (_modalBackdrop != null && _modalBackdrop.activeSelf)
            {
                if (_modalFadingOut)
                {
                    _modalAnimTimer += Time.unscaledDeltaTime;
                    float ft = Mathf.Clamp01(_modalAnimTimer / 0.16f);
                    float ease = ft * ft;
                    if (_modalBackdropCg != null) _modalBackdropCg.alpha = 1f - ease;
                    if (_modalWindowRt != null) _modalWindowRt.localScale = Vector3.one * Mathf.Lerp(1f, 0.92f, ease);
                    if (ft >= 1f)
                    {
                        _modalFadingOut = false;
                        _modalBackdrop.SetActive(false);
                    }
                    return;
                }
                else if (_modalAnimTimer < 0.18f)
                {
                    _modalAnimTimer += Time.unscaledDeltaTime;
                    float t = Mathf.Clamp01(_modalAnimTimer / 0.18f);
                    float ease = 1f - Mathf.Pow(1f - t, 3f);
                    float overshoot = 1f + Mathf.Sin(t * Mathf.PI) * 0.035f * (1f - t * 0.4f);
                    if (_modalBackdropCg != null) _modalBackdropCg.alpha = ease;
                    if (_modalWindowRt != null) _modalWindowRt.localScale = Vector3.one * (Mathf.Lerp(0.90f, 1f, ease) * overshoot);
                }
                else
                {
                    if (_modalBackdropCg != null && _modalBackdropCg.alpha < 1f) _modalBackdropCg.alpha = 1f;
                    if (_modalWindowRt != null && _modalWindowRt.localScale != Vector3.one) _modalWindowRt.localScale = Vector3.one;
                }

                bool declineHeld = Input.GetKey(KeyCode.Escape);
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb != null && kb.escapeKey.isPressed) declineHeld = true;
                var pads = UnityEngine.InputSystem.Gamepad.all;
                for (int i = 0; i < pads.Count; i++)
                {
                    if (pads[i] != null && pads[i].buttonEast.isPressed)
                    {
                        declineHeld = true;
                        break;
                    }
                }
                bool close = declineHeld && !_prevDeclineHeld;
                _prevDeclineHeld = declineHeld;
                if (close && Time.frameCount > _openedFrame)
                {
                    CloseModal();
                    return;
                }

                if (Time.frameCount > _openedFrame)
                    UpdateCampaignMapNavigation();
            }
        }

        private void UpdateCampaignMapNavigation()
        {
            int cleared = Mathf.Clamp(CosmeticProgressStore.Shared.Data.highestCampaignLevelCleared, 0, CampaignEngine.TotalLevels);
            int maxUnlocked = Mathf.Clamp(cleared + 1, 1, CampaignEngine.TotalLevels);
            _selectedLevelNumber = Mathf.Clamp(_selectedLevelNumber, 1, maxUnlocked);

            bool navLeft = Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A);
            bool navRight = Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D);
            bool navUp = Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W);
            bool navDown = Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S);
            bool acceptHeld = Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.KeypadEnter) || Input.GetKey(KeyCode.Space);
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null)
            {
                if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) navLeft = true;
                if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) navRight = true;
                if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) navUp = true;
                if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) navDown = true;
                if (kb.enterKey.isPressed || kb.numpadEnterKey.isPressed || kb.spaceKey.isPressed) acceptHeld = true;
            }

            bool stickLeftHeld = false, stickRightHeld = false, stickUpHeld = false, stickDownHeld = false;
            var pads = UnityEngine.InputSystem.Gamepad.all;
            for (int i = 0; i < pads.Count; i++)
            {
                var g = pads[i];
                if (g == null) continue;
                if (g.dpad.left.wasPressedThisFrame) navLeft = true;
                if (g.dpad.right.wasPressedThisFrame) navRight = true;
                if (g.dpad.up.wasPressedThisFrame) navUp = true;
                if (g.dpad.down.wasPressedThisFrame) navDown = true;
                if (g.buttonSouth.isPressed) acceptHeld = true;
                Vector2 ls = g.leftStick.ReadValue();
                if (ls.x < -0.55f) stickLeftHeld = true;
                if (ls.x > 0.55f) stickRightHeld = true;
                if (ls.y > 0.55f) stickUpHeld = true;
                if (ls.y < -0.55f) stickDownHeld = true;
            }

            bool accept = acceptHeld && !_prevAcceptHeld;
            _prevAcceptHeld = acceptHeld;

            if (stickLeftHeld && !_prevStickLeft) navLeft = true;
            if (stickRightHeld && !_prevStickRight) navRight = true;
            if (stickUpHeld && !_prevStickUp) navUp = true;
            if (stickDownHeld && !_prevStickDown) navDown = true;
            _prevStickLeft = stickLeftHeld;
            _prevStickRight = stickRightHeld;
            _prevStickUp = stickUpHeld;
            _prevStickDown = stickDownHeld;

            int nextSel = _selectedLevelNumber;
            if (navLeft) nextSel = Mathf.Max(1, _selectedLevelNumber - 1);
            else if (navRight) nextSel = Mathf.Min(maxUnlocked, _selectedLevelNumber + 1);
            else if (navUp && _selectedLevelNumber > 3) nextSel = _selectedLevelNumber - 3;
            else if (navDown && _selectedLevelNumber + 3 <= maxUnlocked) nextSel = _selectedLevelNumber + 3;

            if (nextSel != _selectedLevelNumber)
            {
                _selectedLevelNumber = nextSel;
                RefreshSelectedCardHighlight();
                if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("Hover_SFX");
            }

            if (accept)
            {
                LaunchCampaignLevel(_selectedLevelNumber);
            }
        }

        private void RefreshSelectedCardHighlight()
        {
            int cleared = Mathf.Clamp(CosmeticProgressStore.Shared.Data.highestCampaignLevelCleared, 0, CampaignEngine.TotalLevels);
            for (int i = 0; i < _levelCardObjects.Count; i++)
            {
                GameObject card = _levelCardObjects[i];
                if (card == null) continue;
                int lv = i + 1;
                bool isSel = (lv == _selectedLevelNumber);
                bool unlocked = CampaignEngine.IsLevelUnlocked(lv, cleared);
                card.transform.localScale = isSel ? Vector3.one * 1.035f : Vector3.one;
                Transform border = card.transform.Find("MB_ComicBorder");
                Image bImg = border != null ? border.GetComponent<Image>() : null;
                if (bImg != null)
                {
                    if (isSel) bImg.color = CartoonUITheme.SunGold;
                    else bImg.color = (lv == CampaignEngine.TotalLevels && unlocked) ? CartoonUITheme.SunGold : CartoonUITheme.InkNavy;
                }
            }
        }

        public void OpenModal()
        {
            if (_modalBackdrop == null) return;
            _modalFadingOut = false;
            _modalAnimTimer = 0f;
            _openedFrame = Time.frameCount;
            _prevAcceptHeld = true;
            _prevDeclineHeld = true;
            int cleared = Mathf.Clamp(CosmeticProgressStore.Shared.Data.highestCampaignLevelCleared, 0, CampaignEngine.TotalLevels);
            _selectedLevelNumber = Mathf.Clamp(cleared + 1, 1, CampaignEngine.TotalLevels);
            if (_modalBackdropCg != null) _modalBackdropCg.alpha = 0f;
            if (_modalWindowRt != null) _modalWindowRt.localScale = Vector3.one * 0.90f;
            _modalBackdrop.SetActive(true);
            RefreshView();
            PlayClickSfx();
        }

        public void CloseModal()
        {
            if (_modalBackdrop == null) return;
            LastModalClosedFrame = Time.frameCount;
            _modalFadingOut = true;
            _modalAnimTimer = 0f;
            PlayClickSfx();
            if (_mainMenuInputs != null)
            {
                GlobalMenuInputs gmi = _mainMenuInputs.GetComponent<GlobalMenuInputs>();
                if (gmi != null) gmi.ConsumePressedEdges(1);
                _mainMenuInputs.menuState = MainMenuManageInputs.MenuState.MAIN;
                _mainMenuInputs.SelectMainButtonByNameContains("Campaign");
            }
        }

        public void LaunchCampaignLevel(int levelNumber)
        {
            int highest = CosmeticProgressStore.Shared.Data.highestCampaignLevelCleared;
            if (!CampaignEngine.IsLevelUnlocked(levelNumber, highest))
                return;

            PlayClickSfx();
            if (_modalBackdrop != null) _modalBackdrop.SetActive(false);

            // Disconnect any online session cleanly before starting single-player campaign
            if (MotorBrawl.Online.OnlineMultiplayerManager.Instance != null
                && MotorBrawl.Online.OnlineMultiplayerManager.Instance.IsOnlineSessionActive)
            {
                MotorBrawl.Online.OnlineMultiplayerManager.Instance.Disconnect();
            }

            // Destroy any stale PlayersManager before auto-launching through Lobby setup
            foreach (GameObject oldPm in GameObject.FindGameObjectsWithTag("PlayersManager"))
            {
                if (oldPm != null) Destroy(oldPm);
            }

            // F-151: Seamless retro stage curtain across the Lobby auto-setup hop
            CampaignTransitionCurtain.ShowForStage(levelNumber);
            CampaignSession.PrepareLevel(levelNumber, pendingAutoLaunch: true);

            GameObject sm = GameObject.FindGameObjectWithTag("SceneManager");
            LoadSceneManager lsm = sm != null ? sm.GetComponent<LoadSceneManager>() : null;
            if (lsm != null) lsm.ChangeScene("Current Building Scene");
            else SceneManager.LoadScene("Current Building Scene");
        }

        public void LaunchNextAvailableLevel()
        {
            int highest = CosmeticProgressStore.Shared.Data.highestCampaignLevelCleared;
            int next = Mathf.Clamp(highest + 1, 1, CampaignEngine.TotalLevels);
            LaunchCampaignLevel(next);
        }

        private void BuildUI()
        {
            _canvasObj = new GameObject("CampaignMenuCanvas");
            Canvas canvas = _canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 23;

            CanvasScaler scaler = _canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _canvasObj.AddComponent<GraphicRaycaster>();

            // F-075: Integrate Campaign directly into the native MainMenuButtons stack (Play, Campaign, Settings, Credits, Exit)
            BuildIntegratedMainMenuButton();

            BuildCampaignModal();
        }

        private void BuildIntegratedMainMenuButton()
        {
            GameObject mainBtns = GameObject.Find("MainMenuButtons");
            if (mainBtns == null || mainBtns.transform.childCount == 0) return;

            Transform existing = mainBtns.transform.Find("CampaignButton");
            if (existing != null)
            {
                _integratedButtonObj = existing.gameObject;
                _integratedButtonText = existing.GetComponentInChildren<TextMeshProUGUI>(true);
            }
            else
            {
                Transform template = mainBtns.transform.GetChild(0);
                GameObject cloned = Instantiate(template.gameObject, mainBtns.transform);
                cloned.name = "CampaignButton";
                cloned.transform.SetSiblingIndex(Mathf.Min(1, mainBtns.transform.childCount - 1));
                cloned.transform.localScale = Vector3.one;

                Button btn = cloned.GetComponent<Button>();
                if (btn != null)
                {
                    btn.onClick = new Button.ButtonClickedEvent();
                    btn.onClick.AddListener(OpenModal);
                }

                _integratedButtonObj = cloned;
                _integratedButtonText = cloned.GetComponentInChildren<TextMeshProUGUI>(true);
            }

            if (_integratedButtonText != null)
                _integratedButtonText.text = LocalizationManager.TranslateText("CAMPAIGN");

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

        private void BuildCampaignModal()
        {
            _modalBackdrop = new GameObject("CampaignMapModal");
            _modalBackdrop.transform.SetParent(_canvasObj.transform, false);
            RectTransform bdRt = _modalBackdrop.AddComponent<RectTransform>();
            bdRt.anchorMin = Vector2.zero;
            bdRt.anchorMax = Vector2.one;
            bdRt.offsetMin = Vector2.zero;
            bdRt.offsetMax = Vector2.zero;
            _modalBackdropCg = _modalBackdrop.AddComponent<CanvasGroup>();
            Image bdImg = _modalBackdrop.AddComponent<Image>();
            bdImg.color = new Color(0.035f, 0.048f, 0.115f, 0.86f);

            GameObject window = new GameObject("CampaignWindow");
            window.transform.SetParent(_modalBackdrop.transform, false);
            RectTransform wRt = window.AddComponent<RectTransform>();
            _modalWindowRt = wRt;
            wRt.anchorMin = new Vector2(0.5f, 0.5f);
            wRt.anchorMax = new Vector2(0.5f, 0.5f);
            wRt.pivot = new Vector2(0.5f, 0.5f);
            wRt.sizeDelta = new Vector2(1420f, 888f);
            Image wBg = window.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(wBg, CartoonUITheme.NavyPanel, pill: false, shadowOffsetY: -12f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);

            // Top Golden Header Ribbon
            GameObject header = new GameObject("CampaignHeaderRibbon");
            header.transform.SetParent(window.transform, false);
            RectTransform hRt = header.AddComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0.5f, 1f);
            hRt.anchorMax = new Vector2(0.5f, 1f);
            hRt.pivot = new Vector2(0.5f, 0.5f);
            hRt.anchoredPosition = new Vector2(0f, 4f);
            hRt.sizeDelta = new Vector2(560f, 62f);
            Image hBg = header.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(hBg, CartoonUITheme.SunGold, pill: true, shadowOffsetY: -5f, addInkBorder: true);

            TextMeshProUGUI titleTxt = CartoonUITheme.CreateComicText("Title", header.transform,
                Vector2.zero, Vector2.one, new Vector2(18f, 0f), new Vector2(-18f, 0f),
                "SINGLE-PLAYER CAMPAIGN", 28f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center, true, false);
            titleTxt.enableWordWrapping = false;
            titleTxt.enableAutoSizing = true;
            titleTxt.fontSizeMin = 19f;
            titleTxt.fontSizeMax = 28f;

            // Subtitle explaining Hat unlocks & Golden Hat grand reward
            TextMeshProUGUI subTxt = CartoonUITheme.CreateComicText("Subtitle", window.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(40f, -72f), new Vector2(-40f, -38f),
                "Beat every map and mode to unlock hats. Complete all 9 for the GOLDEN HAT!",
                18f, CartoonUITheme.CreamCard, TextAlignmentOptions.Center, true, false);
            subTxt.enableWordWrapping = false;
            subTxt.enableAutoSizing = true;
            subTxt.fontSizeMin = 13f;
            subTxt.fontSizeMax = 18f;

            // F-211: 3x3 Level Card Grid showcasing all 9 stages across every MotorBrawl map & mode
            GameObject gridObj = new GameObject("CampaignLevelsGrid");
            gridObj.transform.SetParent(window.transform, false);
            RectTransform gRt = gridObj.AddComponent<RectTransform>();
            gRt.anchorMin = Vector2.zero;
            gRt.anchorMax = Vector2.one;
            gRt.offsetMin = new Vector2(34f, 96f);
            gRt.offsetMax = new Vector2(-34f, -76f);

            GridLayoutGroup grid = gridObj.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(432f, 224f);
            grid.spacing = new Vector2(24f, 16f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 3;
            grid.childAlignment = TextAnchor.UpperCenter;
            _cardsGrid = gridObj.transform;

            // Bottom bar: BACK | Progress & Unusual Easter Egg Hint | CONTINUE CAMPAIGN
            CartoonUITheme.CreateComicButton("CampaignBackBtn", window.transform,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(36f, 22f), new Vector2(204f, 56f),
                CartoonUITheme.CreamCard, "<  BACK", 22f, CartoonUITheme.InkNavy,
                CloseModal, out _, out _, pill: true, shadowY: -5f);

            // F-121: Cohesive 1998 retro cursed pill framing the Campaign Map progress & Unusual Hat secret hint
            GameObject footerPill = new GameObject("CampaignProgressFooterPill", typeof(RectTransform));
            footerPill.transform.SetParent(window.transform, false);
            RectTransform fpRt = footerPill.GetComponent<RectTransform>();
            fpRt.anchorMin = new Vector2(0.185f, 0f);
            fpRt.anchorMax = new Vector2(0.705f, 0f);
            fpRt.offsetMin = new Vector2(0f, 18f);
            fpRt.offsetMax = new Vector2(0f, 82f);
            Image fpBg = footerPill.AddComponent<Image>();
            fpBg.raycastTarget = false;
            CartoonUITheme.StyleComicBox(fpBg, CartoonUITheme.NavyDeep, pill: false, shadowOffsetY: -4f, addInkBorder: true, borderColor: CartoonUITheme.RoyalPurple);

            _progressFooterText = CartoonUITheme.CreateComicText("CampaignProgressFooter", footerPill.transform,
                Vector2.zero, Vector2.one,
                new Vector2(14f, 4f), new Vector2(-14f, -4f),
                "CLEARED: 0/6", 19f, CartoonUITheme.SunGold, TextAlignmentOptions.Center, true, false);
            _progressFooterText.enableWordWrapping = true;
            _progressFooterText.enableAutoSizing = true;
            _progressFooterText.fontSizeMin = 14f;
            _progressFooterText.fontSizeMax = 19f;
            CartoonUITheme.ApplyCrispTextOutline(_progressFooterText, outlineWidth: 0.22f, outlineColor: CartoonUITheme.InkNavy, withUnderlayShadow: false, faceDilate: 0.04f);
            Transform fpBorder = footerPill.transform.Find("MB_ComicBorder");
            if (fpBorder != null) fpBorder.SetAsLastSibling();

            _continueBtn = CartoonUITheme.CreateComicButton("CampaignContinueBtn", window.transform,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-36f, 22f), new Vector2(354f, 58f),
                CartoonUITheme.Emerald, "PLAY LEVEL 1  >", 22f, Color.white,
                LaunchNextAvailableLevel, out _, out _continueBtnText, pill: true, shadowY: -6f);
            if (_continueBtnText != null)
            {
                _continueBtnText.enableWordWrapping = false;
                _continueBtnText.enableAutoSizing = true;
                _continueBtnText.fontSizeMin = 15.5f;
                _continueBtnText.fontSizeMax = 22f;
            }

            Transform wBorder = window.transform.Find("MB_ComicBorder");
            if (wBorder != null) wBorder.SetAsLastSibling();
            header.transform.SetAsLastSibling();

            _modalBackdrop.SetActive(false);
        }

        public void RefreshView()
        {
            var data = CosmeticProgressStore.Shared.Data;
            int cleared = Mathf.Clamp(data.highestCampaignLevelCleared, 0, CampaignEngine.TotalLevels);

            if (_integratedButtonText != null)
            {
                _integratedButtonText.text = LocalizationManager.TranslateText("CAMPAIGN");
            }

            if (_continueBtnText != null)
            {
                int nextLv = Mathf.Clamp(cleared + 1, 1, CampaignEngine.TotalLevels);
                string btnLabel = cleared >= CampaignEngine.TotalLevels
                    ? LocalizationManager.TranslateText("REPLAY FINALE  >")
                    : $"{LocalizationManager.TranslateText("PLAY LEVEL")} {nextLv}  >";
                _continueBtnText.text = btnLabel;
            }

            if (_progressFooterText != null)
            {
                string unusualStr = data.unusualHatFound
                    ? LocalizationManager.TranslateText("UNUSUAL HAT FOUND!")
                    : LocalizationManager.TranslateText("SECRET: Rare TF2 Unusual Hat in Road Campaign!");
                string clearedWord = LocalizationManager.TranslateText("CLEARED");
                _progressFooterText.text = $"{clearedWord}: {cleared}/{CampaignEngine.TotalLevels}\n<color=#FFEB0F>{unusualStr.ToUpperInvariant()}</color>";
            }

            if (_cardsGrid == null) return;
            _levelCardObjects.Clear();
            for (int i = _cardsGrid.childCount - 1; i >= 0; i--)
                Destroy(_cardsGrid.GetChild(i).gameObject);

            Color[] headerColors =
            {
                CartoonUITheme.ArcadeBlue,          // Lv 1 Road Deathmatch
                CartoonUITheme.RoyalPurple,         // Lv 2 Road Crown Rush
                CartoonUITheme.HotOrange,           // Lv 3 Derby Deathmatch
                CartoonUITheme.HotCrimson,          // Lv 4 Derby Crown Rush
                new Color(0.10f, 0.72f, 0.88f, 1f), // Lv 5 Toilet Arena Cyan
                new Color(0.56f, 0.28f, 0.90f, 1f), // Lv 6 Falling Platforms Violet
                CartoonUITheme.Emerald,             // Lv 7 Coastal Circuit Race
                new Color(0.92f, 0.50f, 0.10f, 1f), // Lv 8 Construction Yard Race
                CartoonUITheme.SunGold              // Lv 9 Final Scrapyard Boss Siege
            };

            for (int i = 0; i < CampaignEngine.Levels.Length; i++)
            {
                CampaignLevelDefinition def = CampaignEngine.Levels[i];
                bool unlocked = CampaignEngine.IsLevelUnlocked(def.LevelNumber, cleared);
                bool isCleared = CampaignEngine.IsLevelCleared(def.LevelNumber, cleared);
                BuildLevelCard(def, headerColors[i % headerColors.Length], unlocked, isCleared);
            }
            RefreshSelectedCardHighlight();
        }

        private void BuildLevelCard(CampaignLevelDefinition def, Color headerCol, bool unlocked, bool isCleared)
        {
            GameObject card = new GameObject($"CampaignCard_Lv{def.LevelNumber}");
            _levelCardObjects.Add(card);
            card.transform.SetParent(_cardsGrid, false);
            Image cardBg = card.AddComponent<Image>();
            Color bgCol = unlocked ? CartoonUITheme.CreamCard : CartoonUITheme.NavyPanelMid;
            CartoonUITheme.StyleComicBox(cardBg, bgCol, pill: false, shadowOffsetY: -6f, addInkBorder: true,
                borderColor: def.IsFinalLevel && unlocked ? CartoonUITheme.SunGold : CartoonUITheme.InkNavy);

            // Top colored header strip
            GameObject hdr = new GameObject("CardHeader");
            hdr.transform.SetParent(card.transform, false);
            RectTransform hRt = hdr.AddComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0f, 1f);
            hRt.anchorMax = new Vector2(1f, 1f);
            hRt.pivot = new Vector2(0.5f, 1f);
            hRt.anchoredPosition = new Vector2(0f, -6f);
            hRt.sizeDelta = new Vector2(-12f, 44f);
            Image hImg = hdr.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(hImg, unlocked ? headerCol : new Color(0.20f, 0.24f, 0.34f, 1f),
                pill: true, shadowOffsetY: -3f, addInkBorder: true);

            Color hdrTextCol = (unlocked && headerCol == CartoonUITheme.SunGold) ? CartoonUITheme.InkNavy : Color.white;
            string lvPrefix = def.IsFinalLevel
                ? LocalizationManager.TranslateText("FINAL")
                : $"{LocalizationManager.TranslateText("LV")} {def.LevelNumber}";
            TextMeshProUGUI titleTxt = CartoonUITheme.CreateComicText("Title", hdr.transform,
                Vector2.zero, Vector2.one, new Vector2(12f, 0f), new Vector2(-12f, 0f),
                $"{lvPrefix}: {LocalizationManager.TranslateText(def.Title)}", 16.5f, hdrTextCol, TextAlignmentOptions.Center, true, false);
            titleTxt.enableWordWrapping = false;
            titleTxt.enableAutoSizing = true;
            titleTxt.fontSizeMin = 11.5f;
            titleTxt.fontSizeMax = 16.5f;

            // Map & Mode pill (F-211: shows exact Coastal Circuit, Construction Yard, Falling Platforms, or Scrapyard Siege!)
            string mapName = def.Mode == MatchMode.RaceMode
                ? LocalizationManager.TranslateText(GameModeConfig.GetRaceMapDisplayName(def.RaceMap))
                : (def.Mode == MatchMode.Scrap
                    ? LocalizationManager.TranslateText("SCRAPYARD")
                    : LocalizationManager.TranslateText(GameModeConfig.GetMapDisplayName(def.MapType)));
            string modeName = LocalizationManager.TranslateText(GameModeConfig.GetModeDisplayName(def.Mode));
            string rosterLine = def.Mode == MatchMode.Scrap
                ? $"{LocalizationManager.TranslateText("1P + 1 CO-OP AI")}  |  {LocalizationManager.TranslateText("3 WAVES")}"
                : $"1P vs {def.AiCount} {LocalizationManager.TranslateText("AI BOTS")}";
            TextMeshProUGUI mapModeTxt = CartoonUITheme.CreateComicText("MapModeLine", card.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(14f, -98f), new Vector2(-14f, -54f),
                $"{mapName}  |  {modeName}\n<size=13.5>{rosterLine}</size>",
                15.5f, unlocked ? CartoonUITheme.InkNavy : CartoonUITheme.SoftSlate, TextAlignmentOptions.Center, true, false);
            mapModeTxt.enableAutoSizing = true;
            mapModeTxt.fontSizeMin = 11.5f;
            mapModeTxt.fontSizeMax = 15.5f;

            // F-085: Reward Hat badge with crisp custom Hat Icon preview!
            HatDefinition hatDef = CosmeticProgressStore.GetDefinition(def.RewardHat);
            string hatName = LocalizationManager.TranslateText(hatDef.DisplayName);
            GameObject rewPill = new GameObject("RewardPill");
            rewPill.transform.SetParent(card.transform, false);
            RectTransform rRt = rewPill.AddComponent<RectTransform>();
            rRt.anchorMin = new Vector2(0.5f, 0f);
            rRt.anchorMax = new Vector2(0.5f, 0f);
            rRt.pivot = new Vector2(0.5f, 0f);
            rRt.anchoredPosition = new Vector2(0f, 68f);
            rRt.sizeDelta = new Vector2(396f, 44f);
            Image rImg = rewPill.AddComponent<Image>();
            Color rewBg = def.IsFinalLevel ? CartoonUITheme.SunGold : new Color(0.14f, 0.20f, 0.34f, 1f);
            CartoonUITheme.StyleComicBox(rImg, unlocked ? rewBg : new Color(0.15f, 0.18f, 0.26f, 1f), pill: true, shadowOffsetY: -2f, addInkBorder: true);

            // Framed miniature hat icon on the left side of the reward pill
            GameObject iconBadge = new GameObject("RewardHatIconFrame", typeof(RectTransform));
            iconBadge.transform.SetParent(rewPill.transform, false);
            RectTransform ibRt = iconBadge.GetComponent<RectTransform>();
            ibRt.anchorMin = new Vector2(0f, 0.5f);
            ibRt.anchorMax = new Vector2(0f, 0.5f);
            ibRt.pivot = new Vector2(0f, 0.5f);
            ibRt.anchoredPosition = new Vector2(6f, 0f);
            ibRt.sizeDelta = new Vector2(36f, 36f);
            Image ibBg = iconBadge.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(ibBg, unlocked ? CartoonUITheme.CreamCard : new Color(0.24f, 0.30f, 0.44f, 1f), pill: true, shadowOffsetY: 0f, addInkBorder: true);

            GameObject iconObj = new GameObject($"RewardHatIcon_Lv{def.LevelNumber}", typeof(RectTransform));
            iconObj.transform.SetParent(iconBadge.transform, false);
            RectTransform icRt = iconObj.GetComponent<RectTransform>();
            icRt.anchorMin = new Vector2(0.10f, 0.10f);
            icRt.anchorMax = new Vector2(0.90f, 0.90f);
            icRt.offsetMin = Vector2.zero;
            icRt.offsetMax = Vector2.zero;
            Image icImg = iconObj.AddComponent<Image>();
            icImg.sprite = HatIconFactory.GetIcon(def.RewardHat);
            icImg.preserveAspect = true;
            icImg.color = unlocked ? Color.white : new Color(0.70f, 0.74f, 0.82f, 0.72f);
            icImg.raycastTarget = false;

            string rewPrefix = isCleared
                ? LocalizationManager.TranslateText("UNLOCKED")
                : LocalizationManager.TranslateText("REWARD");
            Color rewFg = (unlocked && def.IsFinalLevel) ? CartoonUITheme.InkNavy : (isCleared ? new Color(0.45f, 0.96f, 0.58f, 1f) : CartoonUITheme.SunGold);
            TextMeshProUGUI rewTxt = CartoonUITheme.CreateComicText("RewardText", rewPill.transform,
                Vector2.zero, Vector2.one, new Vector2(48f, 0f), new Vector2(-10f, 0f),
                $"{rewPrefix}: {hatName.ToUpperInvariant()}", 14f, unlocked ? rewFg : CartoonUITheme.SoftSlate, TextAlignmentOptions.MidlineLeft, true, false);
            rewTxt.enableWordWrapping = false;
            rewTxt.enableAutoSizing = true;
            rewTxt.fontSizeMin = 10.5f;
            rewTxt.fontSizeMax = 14f;

            // Play / Replay / Locked action button
            int capturedLevel = def.LevelNumber;
            string btnStr = !unlocked
                ? LocalizationManager.TranslateText("LOCKED")
                : (isCleared ? LocalizationManager.TranslateText("CLEARED - REPLAY") : $"{LocalizationManager.TranslateText("PLAY LEVEL")} {def.LevelNumber}");
            Color btnCol = !unlocked
                ? new Color(0.24f, 0.28f, 0.38f, 1f)
                : (isCleared ? CartoonUITheme.ArcadeBlue : CartoonUITheme.Emerald);

            Button playBtn = CartoonUITheme.CreateComicButton($"PlayCampaignLv{def.LevelNumber}Btn", card.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 12f), new Vector2(372f, 46f),
                btnCol, btnStr, 17f, unlocked ? Color.white : CartoonUITheme.SoftSlate,
                () => LaunchCampaignLevel(capturedLevel), out _, out TextMeshProUGUI btnTmp, pill: true, shadowY: -4f);
            playBtn.interactable = unlocked;
            if (btnTmp != null)
            {
                btnTmp.enableWordWrapping = false;
                btnTmp.enableAutoSizing = true;
                btnTmp.fontSizeMin = 12.5f;
                btnTmp.fontSizeMax = 17f;
            }

            Transform border = card.transform.Find("MB_ComicBorder");
            if (border != null) border.SetAsLastSibling();
        }

        private static void PlayClickSfx()
        {
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Click_SFX");
        }
    }
}
