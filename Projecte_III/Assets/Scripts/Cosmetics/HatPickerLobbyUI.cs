using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MotorBrawl.Cosmetics
{
    /// <summary>
    /// Seamless Cartoon Arcade Hat Customization integrated directly into the 4 vertical player bays
    /// of Current Building Scene (right underneath each player's < PLAYER X > color selector),
    /// supporting mouse clicks AND per-player controller/keyboard Up/Down hat cycling,
    /// plus a stylized bottom progression ribbon and visual 2-column Unlocks Gallery modal.
    /// </summary>
    public class HatPickerLobbyUI : MonoBehaviour
    {
        public static HatPickerLobbyUI Instance { get; private set; }
        public static bool IsAnyGalleryOpen => Instance != null && Instance._galleryModal != null && Instance._galleryModal.activeSelf && !Instance._galleryFadingOut;
        public static int LastGalleryClosedFrame { get; private set; } = -1;

        public enum LobbyFocusRow
        {
            Color = 0,
            Hat = 1
        }

        private static readonly LobbyFocusRow[] FocusedRows = new LobbyFocusRow[4];

        public static LobbyFocusRow GetFocusedRow(int playerIndex)
        {
            if (playerIndex < 0 || playerIndex >= FocusedRows.Length) return LobbyFocusRow.Color;
            return FocusedRows[playerIndex];
        }

        public static bool IsHatRowFocused(int playerIndex)
        {
            return GetFocusedRow(playerIndex) == LobbyFocusRow.Hat;
        }

        public static void SetFocusedRow(int playerIndex, LobbyFocusRow row)
        {
            if (playerIndex < 0 || playerIndex >= FocusedRows.Length) return;
            FocusedRows[playerIndex] = row;
        }

        private PlayersManager _playersManager;
        private GameObject _canvasObj;
        private readonly RectTransform[] _hatBars = new RectTransform[4];
        private readonly TextMeshProUGUI[] _hatLabels = new TextMeshProUGUI[4];
        private readonly Image[] _hatTagBadges = new Image[4];
        private readonly TextMeshProUGUI[] _hatTagLabels = new TextMeshProUGUI[4];
        private readonly CarHatAttachment[] _carHats = new CarHatAttachment[4];
        private readonly PlayerInputs[] _playerInputs = new PlayerInputs[4];
        private readonly ChangeColor[] _colorPickers = new ChangeColor[4];
        private readonly bool[] _prevUp = new bool[4];
        private readonly bool[] _prevDown = new bool[4];
        private readonly bool[] _prevLeft = new bool[4];
        private readonly bool[] _prevRight = new bool[4];
        private readonly bool[] _hatTagInitialized = new bool[4];
        private readonly bool[] _lastHatTagFocused = new bool[4];
        private readonly bool[] _colorTagInitialized = new bool[4];
        private readonly bool[] _lastColorTagFocused = new bool[4];
        private readonly Vector3[] _colorRootBaseScale = new Vector3[4];
        private readonly bool[] _capturedColorRootScale = new bool[4];
        private readonly Image[] _hatBorders = new Image[4];
        private readonly Image[] _colorBorders = new Image[4];
        private readonly Image[] _colorTagBgs = new Image[4];
        private readonly TextMeshProUGUI[] _colorTagLabels = new TextMeshProUGUI[4];
        private readonly CanvasGroup[] _hatBarGroups = new CanvasGroup[4];
        private readonly CanvasGroup[] _colorPickerGroups = new CanvasGroup[4];
        private readonly CanvasGroup[] _doneButtonGroups = new CanvasGroup[4];
        private readonly DoneButtonScript[] _doneButtons = new DoneButtonScript[4];
        private float _rebindCooldown;

        private TextMeshProUGUI _statsFooterText;
        private GameObject _galleryModal;
        private CanvasGroup _galleryModalCg;
        private RectTransform _galleryWindowRt;
        private Transform _galleryGridContainer;
        private float _galleryAnimTimer;
        private bool _galleryFadingOut;

        // F-038 / F-085 / F-091: Celebratory top banner with Hat Icon + smooth fade-in & fade-out animations
        private GameObject _unlockBanner;
        private RectTransform _unlockBannerRt;
        private CanvasGroup _unlockBannerCg;
        private Image _unlockBannerIconImg;
        private RectTransform _unlockBannerIconFrameRt;
        private TextMeshProUGUI _unlockBannerTagText;
        private TextMeshProUGUI _unlockBannerTitleText;
        private TextMeshProUGUI _unlockBannerSubtitleText;
        private readonly List<HatId> _bannerUnlockedHats = new List<HatId>();
        private float _unlockBannerElapsed;
        private bool _unlockBannerFadingOut;
        private float _unlockBannerFadeOutElapsed;
        private float _unlockBannerFadeOutDuration = 0.45f;
        private const float UnlockBannerAutoHideSeconds = 12f;
        private const float UnlockBannerFadeInSeconds = 0.34f;
        private const float UnlockBannerBaseY = -26f;

        public bool IsUnlockBannerVisible => _unlockBanner != null && _unlockBanner.activeSelf && !_unlockBannerFadingOut;
        public IReadOnlyList<HatId> ActiveUnlockedBannerHats => _bannerUnlockedHats;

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
            for (int i = 0; i < FocusedRows.Length; i++)
                FocusedRows[i] = LobbyFocusRow.Color;

            EnsureLobbyBindings(force: true);
            BuildUI();
            RefreshUI();
            CosmeticProgressStore.Shared.OnProgressChanged += RefreshUI;

            // F-038: Surface any hats unlocked during the match right as the player returns to the Lobby!
            ShowPendingUnlockBannerIfAny();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            CosmeticProgressStore.Shared.OnProgressChanged -= RefreshUI;
            if (_canvasObj != null) Destroy(_canvasObj);
        }

        private void Update()
        {
            // Self-heal bindings if a previous DontDestroyOnLoad PlayersManager was destroyed right after scene reload
            EnsureLobbyBindings();
            UpdateUnlockBannerAnimation();
            UpdateGalleryModalAnimation();

            if (_galleryModal != null && _galleryModal.activeSelf && !_galleryFadingOut)
            {
                bool closeGallery = Input.GetKeyDown(KeyCode.Escape)
                    || (UnityEngine.InputSystem.Gamepad.current != null && UnityEngine.InputSystem.Gamepad.current.buttonEast.wasPressedThisFrame);
                if (closeGallery)
                {
                    LastGalleryClosedFrame = Time.frameCount;
                    ToggleGalleryModal();
                }
                return;
            }

            if (MotorBrawl.Online.OnlineMenuUI.IsAnyModalOpen
                || MotorBrawl.Engagement.ProgressionHubUI.IsAnyModalOpen)
                return;

            bool modeBarFocused = MotorBrawl.HotPotato.MainMenuModeSelectorUI.IsLobbyModePanelFocused;
            var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
            bool isOnlineLobby = onlineNet != null && onlineNet.IsOnlineSessionActive;

            // Per-player controller / keyboard navigation read directly from live PlayerInputs:
            // Up/Down switches focus between Car Color row and Hat row; Left/Right cycles whichever row is focused!
            for (int i = 0; i < 4; i++)
            {
                PlayerInputs inp = _playerInputs[i];
                if (inp == null && _playersManager != null && _playersManager.players != null && i < _playersManager.players.Length)
                {
                    Transform p = _playersManager.GetPlayer(i);
                    if (p != null) inp = _playerInputs[i] = p.GetComponent<PlayerInputs>();
                }

                bool onlineOccupied = isOnlineLobby && onlineNet.LobbyState != null && onlineNet.LobbyState.Slots != null
                    && i < onlineNet.LobbyState.Slots.Length && onlineNet.LobbyState.Slots[i].Occupied;
                bool joined = onlineOccupied || (inp != null && inp.Inited() && (_colorPickers[i] == null || _colorPickers[i].enabled));
                if (joined && !modeBarFocused)
                {
                    bool up = inp.MenuUp;
                    bool down = inp.MenuDown;
                    bool left = inp.MenuLeft;
                    bool right = inp.MenuRight;

                    bool upPressed = up && !_prevUp[i];
                    bool downPressed = down && !_prevDown[i];
                    bool leftPressed = left && !_prevLeft[i];
                    bool rightPressed = right && !_prevRight[i];

                    _prevUp[i] = up;
                    _prevDown[i] = down;
                    _prevLeft[i] = left;
                    _prevRight[i] = right;

                    if (downPressed)
                    {
                        SetFocusedRow(i, FocusedRows[i] == LobbyFocusRow.Color ? LobbyFocusRow.Hat : LobbyFocusRow.Color);
                        PlayHoverSfx();
                    }
                    else if (upPressed)
                    {
                        SetFocusedRow(i, FocusedRows[i] == LobbyFocusRow.Hat ? LobbyFocusRow.Color : LobbyFocusRow.Hat);
                        PlayHoverSfx();
                    }
                    else if (FocusedRows[i] == LobbyFocusRow.Hat)
                    {
                        if (rightPressed)
                            CycleHatForPlayer(i, 1);
                        else if (leftPressed)
                            CycleHatForPlayer(i, -1);
                    }
                }
                else
                {
                    _prevUp[i] = _prevDown[i] = _prevLeft[i] = _prevRight[i] = false;
                }

                UpdateRowFocusVisuals(i, joined);
            }
        }

        private static void PlayHoverSfx()
        {
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Hover_SFX");
        }

        private void UpdateRowFocusVisuals(int idx, bool joined)
        {
            bool hatFocused = joined && FocusedRows[idx] == LobbyFocusRow.Hat;
            bool colorFocused = joined && FocusedRows[idx] == LobbyFocusRow.Color;
            float dt = 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime);

            // F-148: Clearly dim inactive/unoccupied bay widgets so unoccupied player slots look visibly dark & empty!
            float inactiveAlpha = 0.34f;
            float targetBayAlpha = joined ? 1.0f : inactiveAlpha;

            if (_hatBars[idx] != null)
            {
                if (_hatBarGroups[idx] == null)
                {
                    _hatBarGroups[idx] = _hatBars[idx].GetComponent<CanvasGroup>();
                    if (_hatBarGroups[idx] == null) _hatBarGroups[idx] = _hatBars[idx].gameObject.AddComponent<CanvasGroup>();
                }
                _hatBarGroups[idx].alpha = Mathf.Lerp(_hatBarGroups[idx].alpha, targetBayAlpha, dt);

                float targetScale = hatFocused ? 1.07f : (joined ? 0.96f : 1.0f);
                _hatBars[idx].localScale = Vector3.Lerp(_hatBars[idx].localScale, Vector3.one * targetScale, dt);

                if (_hatBorders[idx] == null)
                {
                    Transform hBorder = _hatBars[idx].Find("MB_ComicBorder");
                    if (hBorder != null) _hatBorders[idx] = hBorder.GetComponent<Image>();
                }
                if (_hatBorders[idx] != null)
                {
                    Color targetBorder = hatFocused ? CartoonUITheme.SunGold : CartoonUITheme.InkNavy;
                    if (_hatBorders[idx].color != targetBorder)
                        _hatBorders[idx].color = targetBorder;
                }
            }

            if (_hatTagBadges[idx] != null && _hatTagLabels[idx] != null)
            {
                if (!_hatTagInitialized[idx] || _lastHatTagFocused[idx] != hatFocused)
                {
                    _hatTagInitialized[idx] = true;
                    _lastHatTagFocused[idx] = hatFocused;
                    _hatTagBadges[idx].color = hatFocused ? CartoonUITheme.SunGold : CartoonUITheme.NavyPanel;
                    _hatTagLabels[idx].color = hatFocused ? CartoonUITheme.InkNavy : CartoonUITheme.SunGold;
                    _hatTagLabels[idx].text = hatFocused ? "HAT  < >" : "HAT (UP/DN)";
                }
            }

            ChangeColor cc = _colorPickers[idx];
            if (cc != null && cc.transform.childCount > 0 && SceneUIBeautifier.IsActiveLobbyBeautified)
            {
                if (_colorPickerGroups[idx] == null)
                {
                    _colorPickerGroups[idx] = cc.GetComponent<CanvasGroup>();
                    if (_colorPickerGroups[idx] == null) _colorPickerGroups[idx] = cc.gameObject.AddComponent<CanvasGroup>();
                }
                _colorPickerGroups[idx].alpha = Mathf.Lerp(_colorPickerGroups[idx].alpha, joined ? 1.0f : 0.36f, dt);

                Transform colorBarT = cc.transform.GetChild(0);
                // F-128: Never squash Bg — keep Bg.localScale strictly (1,1,1) and animate the unified cc root instead!
                if (colorBarT.localScale != Vector3.one)
                    colorBarT.localScale = Vector3.one;

                if (!_capturedColorRootScale[idx])
                {
                    _capturedColorRootScale[idx] = true;
                    _colorRootBaseScale[idx] = cc.transform.localScale.sqrMagnitude > 0.001f ? cc.transform.localScale : Vector3.one;
                }

                float cMul = colorFocused ? 1.05f : (joined ? 0.97f : 1.0f);
                cc.transform.localScale = Vector3.Lerp(cc.transform.localScale, _colorRootBaseScale[idx] * cMul, dt);

                if (_colorBorders[idx] == null)
                {
                    Transform cBorder = colorBarT.Find("MB_ComicBorder");
                    if (cBorder != null) _colorBorders[idx] = cBorder.GetComponent<Image>();
                }
                if (_colorBorders[idx] != null)
                {
                    Color targetBorder = colorFocused ? CartoonUITheme.SunGold : CartoonUITheme.InkNavy;
                    if (_colorBorders[idx].color != targetBorder)
                        _colorBorders[idx].color = targetBorder;
                }

                if (_colorTagBgs[idx] == null || _colorTagLabels[idx] == null)
                {
                    Transform cTag = cc.transform.Find("MB_ColorMiniTag");
                    if (cTag != null)
                    {
                        _colorTagBgs[idx] = cTag.GetComponent<Image>();
                        Transform cTagLblT = cTag.Find("MB_ColorTagLabel");
                        if (cTagLblT != null) _colorTagLabels[idx] = cTagLblT.GetComponent<TextMeshProUGUI>();
                    }
                }
                if (!_colorTagInitialized[idx] || _lastColorTagFocused[idx] != colorFocused)
                {
                    if (_colorTagBgs[idx] != null || _colorTagLabels[idx] != null)
                    {
                        _colorTagInitialized[idx] = true;
                        _lastColorTagFocused[idx] = colorFocused;
                        if (_colorTagBgs[idx] != null)
                            _colorTagBgs[idx].color = colorFocused ? CartoonUITheme.SunGold : CartoonUITheme.NavyPanel;
                        if (_colorTagLabels[idx] != null)
                        {
                            _colorTagLabels[idx].color = colorFocused ? CartoonUITheme.InkNavy : CartoonUITheme.SunGold;
                            _colorTagLabels[idx].text = colorFocused ? "COLOR  < >" : "COLOR (UP/DN)";
                        }
                    }
                }
            }

            if (_doneButtons[idx] != null)
            {
                if (_doneButtonGroups[idx] == null)
                {
                    _doneButtonGroups[idx] = _doneButtons[idx].GetComponent<CanvasGroup>();
                    if (_doneButtonGroups[idx] == null) _doneButtonGroups[idx] = _doneButtons[idx].gameObject.AddComponent<CanvasGroup>();
                }
                _doneButtonGroups[idx].alpha = Mathf.Lerp(_doneButtonGroups[idx].alpha, targetBayAlpha, dt);
            }
        }

        private void EnsureLobbyBindings(bool force = false)
        {
            if (!force && _rebindCooldown > 0f)
            {
                _rebindCooldown -= Time.unscaledDeltaTime;
                return;
            }

            bool needsRebind = _playersManager == null || !_playersManager.gameObject.activeInHierarchy;
            if (!needsRebind)
            {
                for (int i = 0; i < 4; i++)
                {
                    if (_carHats[i] == null || _playerInputs[i] == null || _colorPickers[i] == null)
                    {
                        needsRebind = true;
                        break;
                    }
                }
            }

            if (!needsRebind) return;
            _rebindCooldown = 0.35f;

            // Prefer the active PlayersManager belonging to the active Lobby scene (never a dying DontDestroyOnLoad copy)
            PlayersManager[] allManagers = FindObjectsOfType<PlayersManager>(false);
            PlayersManager bestPm = null;
            for (int i = 0; i < allManagers.Length; i++)
            {
                if (allManagers[i] == null || !allManagers[i].gameObject.activeInHierarchy) continue;
                bestPm = allManagers[i];
                if (allManagers[i].gameObject.scene == gameObject.scene)
                    break;
            }
            if (bestPm == null)
            {
                GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
                if (pmObj != null && pmObj.activeInHierarchy)
                    bestPm = pmObj.GetComponent<PlayersManager>();
            }

            _playersManager = bestPm;
            FindLobbyControls();
            AttachHatsToAllPlayers();
        }

        private void FindLobbyControls()
        {
            // Bind strictly to active ChangeColor slots (ignoring inactive legacy Garage_Lists objects!)
            ChangeColor[] pickers = FindObjectsOfType<ChangeColor>(true);
            for (int i = 0; i < pickers.Length; i++)
            {
                ChangeColor cc = pickers[i];
                if (cc == null || !cc.gameObject.activeInHierarchy) continue;
                PlayerMenuInputsPressed pmi = cc.GetComponent<PlayerMenuInputsPressed>();
                if (pmi != null && pmi.playerId >= 0 && pmi.playerId < 4)
                    _colorPickers[pmi.playerId] = cc;
            }

            DoneButtonManager doneMgr = FindObjectOfType<DoneButtonManager>(true);
            if (doneMgr != null)
            {
                for (int i = 0; i < 4; i++)
                    _doneButtons[i] = doneMgr.GetButton(i);
            }

            if (_playersManager != null && _playersManager.players != null)
            {
                for (int i = 0; i < Mathf.Min(4, _playersManager.players.Length); i++)
                {
                    Transform p = _playersManager.GetPlayer(i);
                    if (p != null)
                        _playerInputs[i] = p.GetComponent<PlayerInputs>();
                }
            }
        }

        private void AttachHatsToAllPlayers()
        {
            if (_playersManager == null || _playersManager.players == null) return;
            var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
            bool isOnline = onlineNet != null && onlineNet.IsOnlineSessionActive && onlineNet.LobbyState != null;
            for (int i = 0; i < Mathf.Min(4, _playersManager.players.Length); i++)
            {
                Transform p = _playersManager.GetPlayer(i);
                if (p == null) continue;
                CarHatAttachment hat = p.GetComponent<CarHatAttachment>();
                if (hat == null) hat = p.gameObject.AddComponent<CarHatAttachment>();
                _carHats[i] = hat;
                HatId equipped = (isOnline && i < onlineNet.LobbyState.Slots.Length && onlineNet.LobbyState.Slots[i].Occupied)
                    ? onlineNet.LobbyState.Slots[i].Hat
                    : CosmeticProgressStore.Shared.GetEquippedHat(i);
                if (hat.CurrentHat != equipped)
                    hat.EquipHat(equipped);
            }
        }

        public void CycleHatForPlayer(int playerIndex, int direction)
        {
            EnsureLobbyBindings(force: true);
            SetFocusedRow(playerIndex, LobbyFocusRow.Hat);
            HatId nextHat = CosmeticProgressStore.Shared.CycleEquippedHat(playerIndex, direction);
            if (playerIndex >= 0 && playerIndex < _carHats.Length && _carHats[playerIndex] != null)
            {
                _carHats[playerIndex].EquipHat(nextHat);
            }
            if (MotorBrawl.Online.OnlineMultiplayerManager.Instance != null)
            {
                MotorBrawl.Online.OnlineMultiplayerManager.Instance.NotifyLocalLobbyHatChanged(playerIndex, nextHat);
            }
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Click_SFX");
            RefreshUI();
        }

        public void ToggleGalleryModal()
        {
            if (_galleryModal == null) return;
            bool currentlyOpen = _galleryModal.activeSelf && !_galleryFadingOut;
            if (!currentlyOpen)
            {
                _galleryFadingOut = false;
                _galleryAnimTimer = 0f;
                _galleryModal.transform.SetAsLastSibling();
                _galleryModal.SetActive(true);
                if (_galleryModalCg != null) _galleryModalCg.alpha = 0f;
                if (_galleryWindowRt != null) _galleryWindowRt.localScale = Vector3.one * 0.90f;
                RebuildGalleryCards();
            }
            else
            {
                LastGalleryClosedFrame = Time.frameCount;
                _galleryFadingOut = true;
                _galleryAnimTimer = 0f;
            }
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Click_SFX");
        }

        private void UpdateGalleryModalAnimation()
        {
            if (_galleryModal == null || !_galleryModal.activeSelf) return;

            if (_galleryFadingOut)
            {
                _galleryAnimTimer += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(_galleryAnimTimer / 0.18f);
                float ease = t * t;
                if (_galleryModalCg != null) _galleryModalCg.alpha = 1f - ease;
                if (_galleryWindowRt != null) _galleryWindowRt.localScale = Vector3.one * Mathf.Lerp(1f, 0.92f, ease);
                if (t >= 1f)
                {
                    _galleryFadingOut = false;
                    _galleryModal.SetActive(false);
                }
            }
            else if (_galleryAnimTimer < 0.24f)
            {
                _galleryAnimTimer += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(_galleryAnimTimer / 0.24f);
                float ease = 1f - Mathf.Pow(1f - t, 3f);
                float overshoot = 1f + Mathf.Sin(t * Mathf.PI) * 0.035f * (1f - t * 0.4f);
                if (_galleryModalCg != null) _galleryModalCg.alpha = ease;
                if (_galleryWindowRt != null) _galleryWindowRt.localScale = Vector3.one * (Mathf.Lerp(0.90f, 1f, ease) * overshoot);
            }
            else
            {
                if (_galleryModalCg != null && _galleryModalCg.alpha < 1f) _galleryModalCg.alpha = 1f;
                if (_galleryWindowRt != null && _galleryWindowRt.localScale != Vector3.one) _galleryWindowRt.localScale = Vector3.one;
            }
        }

        private void BuildUI()
        {
            _canvasObj = new GameObject("HatPickerLobbyCanvas");
            Canvas canvas = _canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 26;

            CanvasScaler scaler = _canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _canvasObj.AddComponent<GraphicRaycaster>();

            // F-126: Align dead-center inside the 4 real Lobby bay dividers (EdgeLines at -450, 0, +450 in 1920-wide space ->
            // centers at -705, -225, +225, +705 = 0.1328, 0.3828, 0.6172, 0.8672) with uniform 384x72 width & 33px symmetric padding!
            float[] columnCentersX = { 0.1328f, 0.3828f, 0.6172f, 0.8672f };
            const float hatRowAnchorY = 0.278f;

            for (int i = 0; i < 4; i++)
            {
                int playerIdx = i;
                GameObject bar = new GameObject($"HatPicker_P{i + 1}");
                bar.transform.SetParent(_canvasObj.transform, false);
                RectTransform barRt = bar.AddComponent<RectTransform>();
                barRt.anchorMin = new Vector2(columnCentersX[i], hatRowAnchorY);
                barRt.anchorMax = new Vector2(columnCentersX[i], hatRowAnchorY);
                barRt.pivot = new Vector2(0.5f, 0.5f);
                barRt.anchoredPosition = Vector2.zero;
                barRt.sizeDelta = new Vector2(384f, 72f);
                _hatBars[i] = barRt;

                Image barBg = bar.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(barBg, CartoonUITheme.CreamCard, pill: true, shadowOffsetY: -7f, addInkBorder: true);

                // Small floating "HAT (UP/DN)" pill tag perched cleanly on top edge
                GameObject tagObj = new GameObject("HatMiniTag");
                tagObj.transform.SetParent(bar.transform, false);
                RectTransform tagRt = tagObj.AddComponent<RectTransform>();
                tagRt.anchorMin = new Vector2(0.5f, 1f);
                tagRt.anchorMax = new Vector2(0.5f, 1f);
                tagRt.pivot = new Vector2(0.5f, 0.5f);
                tagRt.anchoredPosition = new Vector2(0f, 3f);
                tagRt.sizeDelta = new Vector2(146f, 26f);
                Image tagBg = tagObj.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(tagBg, CartoonUITheme.NavyPanel, pill: true, shadowOffsetY: -2f, addInkBorder: true);
                _hatTagBadges[i] = tagBg;

                _hatTagLabels[i] = CartoonUITheme.CreateComicText("TagLabel", tagObj.transform,
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    "HAT (UP/DN)", 12.5f, CartoonUITheme.SunGold, TextAlignmentOptions.Center, bold: true, addShadow: false);

                // Juicy gold comic left/right arrows matching the lobby aesthetic
                CartoonUITheme.CreateComicButton(
                    "PrevHatBtn", bar.transform,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(10f, 0f), new Vector2(48f, 48f),
                    CartoonUITheme.SunGold, "<", 26f, CartoonUITheme.InkNavy,
                    () => CycleHatForPlayer(playerIdx, -1), out _, out _, pill: true, shadowY: -3f);

                CartoonUITheme.CreateComicButton(
                    "NextHatBtn", bar.transform,
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                    new Vector2(-10f, 0f), new Vector2(48f, 48f),
                    CartoonUITheme.SunGold, ">", 26f, CartoonUITheme.InkNavy,
                    () => CycleHatForPlayer(playerIdx, 1), out _, out _, pill: true, shadowY: -3f);

                _hatLabels[i] = CartoonUITheme.CreateComicText(
                    "HatNameLabel", bar.transform,
                    new Vector2(0f, 0f), new Vector2(1f, 1f),
                    new Vector2(62f, 2f), new Vector2(-62f, -6f),
                    "NO HAT", 23f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center, bold: true, addShadow: false);
                _hatLabels[i].margin = Vector4.zero;
                _hatLabels[i].characterSpacing = 1.0f;
                _hatLabels[i].enableWordWrapping = false;
                _hatLabels[i].enableAutoSizing = true;
                _hatLabels[i].fontSizeMin = 14.5f;
                _hatLabels[i].fontSizeMax = 23f;

                Transform border = bar.transform.Find("MB_ComicBorder");
                if (border != null) border.SetAsLastSibling();
                tagObj.transform.SetAsLastSibling();
            }

            // Sleek bottom-center comic progression ribbon + Unlocks Gallery button
            GameObject footer = new GameObject("CosmeticsFooter");
            footer.transform.SetParent(_canvasObj.transform, false);
            RectTransform fRt = footer.AddComponent<RectTransform>();
            fRt.anchorMin = new Vector2(0.5f, 0f);
            fRt.anchorMax = new Vector2(0.5f, 0f);
            fRt.pivot = new Vector2(0.5f, 0f);
            fRt.anchoredPosition = new Vector2(0f, 14f);
            fRt.sizeDelta = new Vector2(780f, 48f);
            Image fBg = footer.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(fBg, CartoonUITheme.NavyPanel, pill: true, shadowOffsetY: -5f, addInkBorder: true);

            _statsFooterText = CartoonUITheme.CreateComicText(
                "StatsText", footer.transform,
                new Vector2(0f, 0f), new Vector2(0.72f, 1f),
                new Vector2(22f, 0f), new Vector2(-8f, 0f),
                "", 18f, CartoonUITheme.CreamCard, TextAlignmentOptions.MidlineLeft, bold: true, addShadow: false);

            CartoonUITheme.CreateComicButton(
                "HatsGalleryButton", footer.transform,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-8f, 0f), new Vector2(210f, 36f),
                CartoonUITheme.SunGold, "HATS & UNLOCKS", 16f, CartoonUITheme.InkNavy,
                ToggleGalleryModal, out _, out _, pill: true, shadowY: -3f);

            Transform fBorder = footer.transform.Find("MB_ComicBorder");
            if (fBorder != null) fBorder.SetAsLastSibling();

            BuildUnlockBanner();
            BuildGalleryModal();
        }

        private void BuildUnlockBanner()
        {
            _unlockBanner = new GameObject("HatUnlockLobbyBanner");
            _unlockBanner.transform.SetParent(_canvasObj.transform, false);
            _unlockBannerRt = _unlockBanner.AddComponent<RectTransform>();
            _unlockBannerRt.anchorMin = new Vector2(0.5f, 1f);
            _unlockBannerRt.anchorMax = new Vector2(0.5f, 1f);
            _unlockBannerRt.pivot = new Vector2(0.5f, 1f);
            _unlockBannerRt.anchoredPosition = new Vector2(0f, UnlockBannerBaseY);
            _unlockBannerRt.sizeDelta = new Vector2(900f, 118f);

            _unlockBannerCg = _unlockBanner.AddComponent<CanvasGroup>();
            _unlockBannerCg.alpha = 0f;

            Image bg = _unlockBanner.AddComponent<Image>();
            Color solidNavy = new Color(CartoonUITheme.NavyPanel.r, CartoonUITheme.NavyPanel.g, CartoonUITheme.NavyPanel.b, 1f);
            CartoonUITheme.StyleComicBox(bg, solidNavy, pill: false, shadowOffsetY: -8f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);

            // F-085: Framed Hat Icon medallion on the left side of the Unlock Banner
            GameObject iconFrame = new GameObject("UnlockBannerHatIconFrame", typeof(RectTransform));
            iconFrame.transform.SetParent(_unlockBanner.transform, false);
            _unlockBannerIconFrameRt = iconFrame.GetComponent<RectTransform>();
            _unlockBannerIconFrameRt.anchorMin = new Vector2(0f, 0.5f);
            _unlockBannerIconFrameRt.anchorMax = new Vector2(0f, 0.5f);
            _unlockBannerIconFrameRt.pivot = new Vector2(0f, 0.5f);
            _unlockBannerIconFrameRt.anchoredPosition = new Vector2(20f, -4f);
            _unlockBannerIconFrameRt.sizeDelta = new Vector2(78f, 78f);
            Image frameBg = iconFrame.AddComponent<Image>();
            CartoonUITheme.StyleComicCircle(frameBg, CartoonUITheme.CreamCard, -4f, true, CartoonUITheme.SunGold);

            GameObject iconObj = new GameObject("UnlockBannerHatIcon", typeof(RectTransform));
            iconObj.transform.SetParent(iconFrame.transform, false);
            RectTransform icRt = iconObj.GetComponent<RectTransform>();
            icRt.anchorMin = new Vector2(0.11f, 0.11f);
            icRt.anchorMax = new Vector2(0.89f, 0.89f);
            icRt.offsetMin = Vector2.zero;
            icRt.offsetMax = Vector2.zero;
            _unlockBannerIconImg = iconObj.AddComponent<Image>();
            _unlockBannerIconImg.preserveAspect = true;
            _unlockBannerIconImg.raycastTarget = false;

            // Bright emerald ribbon tag perched cleanly on the top edge
            GameObject tagObj = new GameObject("UnlockTag");
            tagObj.transform.SetParent(_unlockBanner.transform, false);
            RectTransform tagRt = tagObj.AddComponent<RectTransform>();
            tagRt.anchorMin = new Vector2(0.5f, 1f);
            tagRt.anchorMax = new Vector2(0.5f, 1f);
            tagRt.pivot = new Vector2(0.5f, 0.5f);
            tagRt.anchoredPosition = new Vector2(0f, 4f);
            tagRt.sizeDelta = new Vector2(300f, 34f);
            Image tagBg = tagObj.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(tagBg, CartoonUITheme.Emerald, pill: true, shadowOffsetY: -3f, addInkBorder: true);

            _unlockBannerTagText = CartoonUITheme.CreateComicText("TagText", tagObj.transform,
                Vector2.zero, Vector2.one, new Vector2(10f, 0f), new Vector2(-10f, 0f),
                "NEW HAT UNLOCKED!", 17f, Color.white, TextAlignmentOptions.Center, bold: true, addShadow: true);

            // Unlocked hat name(s) + unlock milestone (offset right of the Hat Icon frame)
            _unlockBannerTitleText = CartoonUITheme.CreateComicText("UnlockedHatTitle", _unlockBanner.transform,
                new Vector2(0f, 0.45f), new Vector2(0.70f, 1f),
                new Vector2(114f, -4f), new Vector2(-8f, -18f),
                "", 25f, CartoonUITheme.SunGold, TextAlignmentOptions.MidlineLeft, bold: true, addShadow: true);

            _unlockBannerSubtitleText = CartoonUITheme.CreateComicText("UnlockedHatSubtitle", _unlockBanner.transform,
                new Vector2(0f, 0f), new Vector2(0.70f, 0.48f),
                new Vector2(114f, 10f), new Vector2(-8f, -2f),
                "", 16f, CartoonUITheme.CreamCard, TextAlignmentOptions.MidlineLeft, bold: true, addShadow: false);

            // Quick Equip on P1 + OK buttons on the right
            CartoonUITheme.CreateComicButton(
                "EquipUnlockedHatBtn", _unlockBanner.transform,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-106f, -4f), new Vector2(158f, 44f),
                CartoonUITheme.Emerald, "EQUIP P1", 18f, Color.white,
                EquipBannerHatOnPlayer1, out _, out _, pill: true, shadowY: -4f);

            CartoonUITheme.CreateComicButton(
                "DismissUnlockBannerBtn", _unlockBanner.transform,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-18f, -4f), new Vector2(76f, 44f),
                CartoonUITheme.SunGold, "OK", 18f, CartoonUITheme.InkNavy,
                DismissUnlockBanner, out _, out _, pill: true, shadowY: -4f);

            Transform border = _unlockBanner.transform.Find("MB_ComicBorder");
            if (border != null) border.SetAsLastSibling();
            tagObj.transform.SetAsLastSibling();

            _unlockBanner.SetActive(false);
        }

        private void ShowPendingUnlockBannerIfAny()
        {
            List<HatId> newlyUnlocked = CosmeticProgressStore.Shared.ConsumePendingLobbyUnlocks();
            if (newlyUnlocked == null || newlyUnlocked.Count == 0)
                return;

            ShowUnlockBanner(newlyUnlocked);
        }

        public void ShowUnlockBanner(IReadOnlyList<HatId> newlyUnlocked)
        {
            if (_unlockBanner == null || newlyUnlocked == null || newlyUnlocked.Count == 0)
                return;

            _bannerUnlockedHats.Clear();
            var names = new List<string>();
            var hints = new List<string>();
            for (int i = 0; i < newlyUnlocked.Count; i++)
            {
                HatId id = newlyUnlocked[i];
                _bannerUnlockedHats.Add(id);
                HatDefinition def = CosmeticProgressStore.GetDefinition(id);
                names.Add(def.DisplayName.ToUpperInvariant());
                hints.Add(def.UnlockHint);
            }

            if (_unlockBannerIconImg != null)
            {
                HatId featured = _bannerUnlockedHats[_bannerUnlockedHats.Count - 1];
                _unlockBannerIconImg.sprite = HatIconFactory.GetIcon(featured);
            }

            if (_unlockBannerTagText != null)
                _unlockBannerTagText.text = _bannerUnlockedHats.Count > 1 ? "NEW HATS UNLOCKED!" : "NEW HAT UNLOCKED!";
            if (_unlockBannerTitleText != null)
                _unlockBannerTitleText.text = string.Join("  &  ", names);
            if (_unlockBannerSubtitleText != null)
                _unlockBannerSubtitleText.text = "Earned: " + string.Join("  |  ", hints) + "  -  Ready to equip!";

            _unlockBannerElapsed = 0f;
            _unlockBannerFadingOut = false;
            _unlockBannerFadeOutElapsed = 0f;
            if (_unlockBannerCg != null) _unlockBannerCg.alpha = 0f;
            if (_unlockBannerRt != null)
            {
                _unlockBannerRt.localScale = Vector3.one * 0.80f;
                _unlockBannerRt.anchoredPosition = new Vector2(0f, UnlockBannerBaseY + 34f);
            }
            _unlockBanner.SetActive(true);

            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Click_SFX");
        }

        public void EquipBannerHatOnPlayer1()
        {
            if (_bannerUnlockedHats.Count > 0)
            {
                HatId targetHat = _bannerUnlockedHats[_bannerUnlockedHats.Count - 1];
                EnsureLobbyBindings(force: true);
                if (CosmeticProgressStore.Shared.SetEquippedHat(0, targetHat))
                {
                    if (_carHats[0] != null)
                        _carHats[0].EquipHat(targetHat);
                    if (MotorBrawl.Online.OnlineMultiplayerManager.Instance != null)
                        MotorBrawl.Online.OnlineMultiplayerManager.Instance.NotifyLocalLobbyHatChanged(0, targetHat);
                    RefreshUI();
                }
            }
            DismissUnlockBanner();
        }

        public void DismissUnlockBanner()
        {
            if (_unlockBanner != null && _unlockBanner.activeSelf && !_unlockBannerFadingOut)
            {
                _unlockBannerFadingOut = true;
                _unlockBannerFadeOutElapsed = 0f;
                _unlockBannerFadeOutDuration = 0.24f;
            }
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Click_SFX");
        }

        private void UpdateUnlockBannerAnimation()
        {
            if (_unlockBanner == null || !_unlockBanner.activeSelf)
                return;

            float dt = Time.unscaledDeltaTime;

            if (_unlockBannerFadingOut)
            {
                _unlockBannerFadeOutElapsed += dt;
                float ft = Mathf.Clamp01(_unlockBannerFadeOutElapsed / Mathf.Max(0.05f, _unlockBannerFadeOutDuration));
                float easeOut = ft * ft;
                if (_unlockBannerCg != null)
                    _unlockBannerCg.alpha = 1f - easeOut;
                if (_unlockBannerRt != null)
                {
                    _unlockBannerRt.anchoredPosition = new Vector2(0f, UnlockBannerBaseY + 26f * easeOut);
                    _unlockBannerRt.localScale = Vector3.one * Mathf.Lerp(1f, 0.92f, easeOut);
                }
                if (ft >= 1f)
                {
                    _unlockBannerFadingOut = false;
                    _unlockBanner.SetActive(false);
                }
                return;
            }

            _unlockBannerElapsed += dt;
            float fadeInT = Mathf.Clamp01(_unlockBannerElapsed / UnlockBannerFadeInSeconds);
            float easeIn = 1f - Mathf.Pow(1f - fadeInT, 3f);

            if (_unlockBannerCg != null)
                _unlockBannerCg.alpha = easeIn;

            if (_unlockBannerRt != null)
            {
                // Smooth fade-in + slide-down + playful spring bounce: 0.80 -> 1.05 -> 1.0 + gentle idle float
                float scale = fadeInT < 0.72f
                    ? Mathf.Lerp(0.80f, 1.05f, fadeInT / 0.72f)
                    : Mathf.Lerp(1.05f, 1.0f, (fadeInT - 0.72f) / 0.28f);
                float idleFloat = fadeInT >= 1f ? Mathf.Sin((_unlockBannerElapsed - UnlockBannerFadeInSeconds) * 2.6f) * 2.5f : 0f;
                _unlockBannerRt.localScale = Vector3.one * scale;
                _unlockBannerRt.anchoredPosition = new Vector2(0f, UnlockBannerBaseY + 34f * (1f - easeIn) + idleFloat);
            }

            if (_unlockBannerIconFrameRt != null)
            {
                float iconBob = 1f + Mathf.Sin(_unlockBannerElapsed * 4.2f) * 0.05f;
                float iconTilt = Mathf.Sin(_unlockBannerElapsed * 2.8f) * 5f;
                _unlockBannerIconFrameRt.localScale = Vector3.one * iconBob;
                _unlockBannerIconFrameRt.localRotation = Quaternion.Euler(0f, 0f, iconTilt);
            }

            if (_unlockBannerElapsed >= UnlockBannerAutoHideSeconds - 0.50f)
            {
                _unlockBannerFadingOut = true;
                _unlockBannerFadeOutElapsed = 0f;
                _unlockBannerFadeOutDuration = 0.50f;
            }
        }

        public void ResetAllCosmeticProgress()
        {
            CosmeticProgressStore.Shared.ResetProgress();
            DismissUnlockBanner();
            EnsureLobbyBindings(force: true);
            for (int i = 0; i < _carHats.Length; i++)
            {
                if (_carHats[i] != null)
                    _carHats[i].EquipHat(HatId.None);
            }
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Click_SFX");
            RefreshUI();
        }

        private void BuildGalleryModal()
        {
            _galleryModal = new GameObject("HatsGalleryModal");
            _galleryModal.transform.SetParent(_canvasObj.transform, false);
            RectTransform backdropRt = _galleryModal.AddComponent<RectTransform>();
            backdropRt.anchorMin = Vector2.zero;
            backdropRt.anchorMax = Vector2.one;
            backdropRt.offsetMin = Vector2.zero;
            backdropRt.offsetMax = Vector2.zero;
            _galleryModalCg = _galleryModal.AddComponent<CanvasGroup>();
            Image backdrop = _galleryModal.AddComponent<Image>();
            backdrop.color = new Color(0.03f, 0.04f, 0.09f, 0.80f);

            GameObject window = new GameObject("GalleryWindow");
            window.transform.SetParent(_galleryModal.transform, false);
            RectTransform wRt = window.AddComponent<RectTransform>();
            _galleryWindowRt = wRt;
            wRt.anchorMin = new Vector2(0.5f, 0.5f);
            wRt.anchorMax = new Vector2(0.5f, 0.5f);
            wRt.pivot = new Vector2(0.5f, 0.5f);
            wRt.sizeDelta = new Vector2(960f, 720f);
            Image wBg = window.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(wBg, CartoonUITheme.NavyPanel, pill: false, shadowOffsetY: -12f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);

            // Golden top ribbon header
            GameObject headerBar = new GameObject("HeaderRibbon");
            headerBar.transform.SetParent(window.transform, false);
            RectTransform hRt = headerBar.AddComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0.5f, 1f);
            hRt.anchorMax = new Vector2(0.5f, 1f);
            hRt.pivot = new Vector2(0.5f, 0.5f);
            hRt.anchoredPosition = new Vector2(0f, 0f);
            hRt.sizeDelta = new Vector2(460f, 56f);
            Image hBg = headerBar.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(hBg, CartoonUITheme.SunGold, pill: true, shadowOffsetY: -5f, addInkBorder: true);

            CartoonUITheme.CreateComicText("Title", headerBar.transform,
                Vector2.zero, Vector2.one, new Vector2(12f, 0f), new Vector2(-12f, 0f),
                "COSMETIC HATS & UNLOCKS", 24f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center, bold: true, addShadow: false);

            // 2-column visual card grid
            GameObject gridObj = new GameObject("HatCardsGrid");
            gridObj.transform.SetParent(window.transform, false);
            RectTransform gRt = gridObj.AddComponent<RectTransform>();
            gRt.anchorMin = Vector2.zero;
            gRt.anchorMax = Vector2.one;
            gRt.offsetMin = new Vector2(30f, 84f);
            gRt.offsetMax = new Vector2(-30f, -48f);

            GridLayoutGroup grid = gridObj.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(436f, 78f);
            grid.spacing = new Vector2(20f, 10f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            grid.childAlignment = TextAnchor.UpperCenter;
            _galleryGridContainer = gridObj.transform;

            CartoonUITheme.CreateComicButton(
                "ResetUnlocksButton", window.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(-130f, 20f), new Vector2(236f, 50f),
                CartoonUITheme.HotOrange, "RESET UNLOCKS", 20f, Color.white,
                ResetAllCosmeticProgress, out _, out _, pill: true, shadowY: -5f);

            CartoonUITheme.CreateComicButton(
                "CloseButton", window.transform,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(130f, 20f), new Vector2(220f, 50f),
                CartoonUITheme.CoralRed, "CLOSE", 22f, Color.white,
                ToggleGalleryModal, out _, out _, pill: true, shadowY: -5f);

            Transform wBorder = window.transform.Find("MB_ComicBorder");
            if (wBorder != null) wBorder.SetAsLastSibling();
            headerBar.transform.SetAsLastSibling();

            _galleryModal.SetActive(false);
        }

        private void RefreshUI()
        {
            var store = CosmeticProgressStore.Shared;
            for (int i = 0; i < 4; i++)
            {
                HatId equipped = store.GetEquippedHat(i);
                HatDefinition def = CosmeticProgressStore.GetDefinition(equipped);
                if (_hatLabels[i] != null)
                    _hatLabels[i].text = def.DisplayName.ToUpperInvariant();
                if (_carHats[i] != null && _carHats[i].CurrentHat != equipped)
                    _carHats[i].EquipHat(equipped);
            }

            if (_statsFooterText != null)
            {
                int unlockedCount = store.GetUnlockedHats().Count;
                _statsFooterText.text =
                    $"<color=#FFD02E>MATCHES:</color> {store.Data.matchesPlayed}    <color=#FFD02E>WINS:</color> {store.Data.wins}    <color=#FFD02E>KOs:</color> {store.Data.eliminations}    <color=#28C96A>HATS:</color> {unlockedCount}/{CosmeticProgressStore.Catalog.Length}";
            }

            if (_galleryModal != null && _galleryModal.activeSelf)
                RebuildGalleryCards();
        }

        private void RebuildGalleryCards()
        {
            if (_galleryGridContainer == null) return;
            for (int i = _galleryGridContainer.childCount - 1; i >= 0; i--)
                Destroy(_galleryGridContainer.GetChild(i).gameObject);

            var store = CosmeticProgressStore.Shared;
            Color[] swatchPalette =
            {
                CartoonUITheme.SoftSlate,
                CartoonUITheme.ArcadeBlue,
                CartoonUITheme.SunGold,
                CartoonUITheme.HotOrange,
                CartoonUITheme.CoralRed,
                CartoonUITheme.NavyPanelMid,
                CartoonUITheme.Emerald,
                CartoonUITheme.HotOrange,
                CartoonUITheme.CoralRed,
                CartoonUITheme.ArcadeBlue,
                CartoonUITheme.SunGold,
                CartoonUITheme.RoyalPurple
            };

            for (int i = 0; i < CosmeticProgressStore.Catalog.Length; i++)
            {
                HatDefinition def = CosmeticProgressStore.Catalog[i];
                bool unlocked = store.IsUnlocked(def.Id);
                int cur = store.GetCurrentMetricValue(def);

                GameObject card = new GameObject($"HatCard_{def.Id}");
                card.transform.SetParent(_galleryGridContainer, false);
                Image cardBg = card.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(cardBg, unlocked ? CartoonUITheme.CreamCard : CartoonUITheme.NavyPanelMid,
                    pill: false, shadowOffsetY: -4f, addInkBorder: true);

                // F-085: Left circular badge showing crisp custom Hat Icon!
                GameObject dot = new GameObject("Swatch");
                dot.transform.SetParent(card.transform, false);
                RectTransform dRt = dot.AddComponent<RectTransform>();
                dRt.anchorMin = new Vector2(0f, 0.5f);
                dRt.anchorMax = new Vector2(0f, 0.5f);
                dRt.pivot = new Vector2(0f, 0.5f);
                dRt.anchoredPosition = new Vector2(12f, 0f);
                dRt.sizeDelta = new Vector2(58f, 58f);
                Image dImg = dot.AddComponent<Image>();
                Color swatch = swatchPalette[i % swatchPalette.Length];
                Color badgeFill = unlocked ? Color.Lerp(swatch, CartoonUITheme.CreamCard, 0.58f) : new Color(0.18f, 0.21f, 0.30f, 1f);
                CartoonUITheme.StyleComicCircle(dImg, badgeFill, -3f, true);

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

                // Hat name + hint (clean vertical split -> zero overlap!)
                TextMeshProUGUI nameTmp = CartoonUITheme.CreateComicText("HatName", card.transform,
                    new Vector2(0f, 0.50f), new Vector2(0.73f, 0.96f),
                    new Vector2(82f, 0f), new Vector2(-4f, -2f),
                    def.DisplayName.ToUpperInvariant(), 18.5f,
                    unlocked ? CartoonUITheme.InkNavy : CartoonUITheme.CreamCard,
                    TextAlignmentOptions.MidlineLeft, bold: true, addShadow: false);
                nameTmp.enableWordWrapping = false;
                nameTmp.enableAutoSizing = true;
                nameTmp.fontSizeMin = 13f;
                nameTmp.fontSizeMax = 18.5f;

                string hintStr = unlocked
                    ? "Ready to equip in Lobby"
                    : (def.Metric == HatUnlockMetric.CampaignLevel || def.Metric == HatUnlockMetric.RoadEasterEgg
                        ? def.UnlockHint
                        : $"{def.UnlockHint} ({cur}/{def.Threshold})");
                TextMeshProUGUI hintTmp = CartoonUITheme.CreateComicText("HatHint", card.transform,
                    new Vector2(0f, 0.06f), new Vector2(0.73f, 0.50f),
                    new Vector2(82f, 2f), new Vector2(-4f, 0f),
                    hintStr, 13.5f,
                    unlocked ? new Color(0.18f, 0.23f, 0.38f, 1f) : CartoonUITheme.SoftSlate,
                    TextAlignmentOptions.MidlineLeft, bold: true, addShadow: false);
                hintTmp.enableWordWrapping = false;
                hintTmp.enableAutoSizing = true;
                hintTmp.fontSizeMin = 10.5f;
                hintTmp.fontSizeMax = 13.5f;

                // Status pill on right
                GameObject pill = new GameObject("StatusPill");
                pill.transform.SetParent(card.transform, false);
                RectTransform pRt = pill.AddComponent<RectTransform>();
                pRt.anchorMin = new Vector2(1f, 0.5f);
                pRt.anchorMax = new Vector2(1f, 0.5f);
                pRt.pivot = new Vector2(1f, 0.5f);
                pRt.anchoredPosition = new Vector2(-12f, 0f);
                pRt.sizeDelta = new Vector2(104f, 34f);
                Image pImg = pill.AddComponent<Image>();
                Color pillColor = unlocked
                    ? CartoonUITheme.Emerald
                    : (def.Metric == HatUnlockMetric.RoadEasterEgg ? CartoonUITheme.RoyalPurple : CartoonUITheme.HotOrange);
                CartoonUITheme.StyleComicBox(pImg, pillColor,
                    pill: true, shadowOffsetY: -2f, addInkBorder: true);
                string statusStr = unlocked
                    ? "OWNED"
                    : (def.Metric == HatUnlockMetric.CampaignLevel
                        ? $"LV {def.Threshold}"
                        : (def.Metric == HatUnlockMetric.RoadEasterEgg ? "SECRET" : $"{cur}/{def.Threshold}"));
                CartoonUITheme.CreateComicText("StatusTxt", pill.transform,
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    statusStr, 14f, Color.white,
                    TextAlignmentOptions.Center, bold: true, addShadow: true);

                Transform cBorder = card.transform.Find("MB_ComicBorder");
                if (cBorder != null) cBorder.SetAsLastSibling();
            }
        }
    }
}
