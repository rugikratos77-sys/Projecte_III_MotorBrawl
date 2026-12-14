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
        public static bool IsAnyGalleryOpen => Instance != null && Instance._galleryModal != null && Instance._galleryModal.activeSelf;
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
        private readonly Vector3[] _colorBarBaseScale = new Vector3[4];
        private readonly bool[] _capturedColorScale = new bool[4];

        private TextMeshProUGUI _statsFooterText;
        private GameObject _galleryModal;
        private Transform _galleryGridContainer;

        // F-038: Non-blocking celebratory top banner shown on Lobby return whenever new hats were unlocked
        private GameObject _unlockBanner;
        private RectTransform _unlockBannerRt;
        private TextMeshProUGUI _unlockBannerTagText;
        private TextMeshProUGUI _unlockBannerTitleText;
        private TextMeshProUGUI _unlockBannerSubtitleText;
        private readonly List<HatId> _bannerUnlockedHats = new List<HatId>();
        private float _unlockBannerElapsed;
        private const float UnlockBannerAutoHideSeconds = 12f;

        public bool IsUnlockBannerVisible => _unlockBanner != null && _unlockBanner.activeSelf;
        public IReadOnlyList<HatId> ActiveUnlockedBannerHats => _bannerUnlockedHats;

        private void Awake()
        {
            Instance = this;
        }

        private void Start()
        {
            CartoonUITheme.RefreshFontCache();
            for (int i = 0; i < FocusedRows.Length; i++)
                FocusedRows[i] = LobbyFocusRow.Color;

            EnsureLobbyBindings();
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

            if (_galleryModal != null && _galleryModal.activeSelf)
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

            if (MotorBrawl.Online.OnlineMenuUI.IsAnyModalOpen)
                return;

            // Per-player controller / keyboard navigation read directly from live PlayerInputs:
            // Up/Down switches focus between Car Color row and Hat row; Left/Right cycles whichever row is focused!
            for (int i = 0; i < 4; i++)
            {
                PlayerInputs inp = _playerInputs[i];
                if (inp == null && _playersManager != null)
                {
                    Transform p = _playersManager.GetPlayer(i);
                    if (p != null) inp = _playerInputs[i] = p.GetComponent<PlayerInputs>();
                }

                bool joined = inp != null && inp.Inited() && (_colorPickers[i] == null || _colorPickers[i].enabled);
                if (joined)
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

            if (_hatBars[idx] != null)
            {
                float targetScale = hatFocused ? 1.07f : (joined ? 0.96f : 1.0f);
                _hatBars[idx].localScale = Vector3.Lerp(_hatBars[idx].localScale, Vector3.one * targetScale, dt);

                Transform hBorder = _hatBars[idx].Find("MB_ComicBorder");
                if (hBorder != null)
                {
                    Image bImg = hBorder.GetComponent<Image>();
                    if (bImg != null)
                        bImg.color = hatFocused ? CartoonUITheme.SunGold : CartoonUITheme.InkNavy;
                }
            }

            if (_hatTagBadges[idx] != null && _hatTagLabels[idx] != null)
            {
                _hatTagBadges[idx].color = hatFocused ? CartoonUITheme.SunGold : CartoonUITheme.NavyPanel;
                _hatTagLabels[idx].color = hatFocused ? CartoonUITheme.InkNavy : CartoonUITheme.SunGold;
                if (!_hatTagInitialized[idx] || _lastHatTagFocused[idx] != hatFocused)
                {
                    _hatTagInitialized[idx] = true;
                    _lastHatTagFocused[idx] = hatFocused;
                    _hatTagLabels[idx].text = hatFocused ? "HAT  < >" : "HAT (UP/DN)";
                }
            }

            ChangeColor cc = _colorPickers[idx];
            if (cc != null && cc.transform.childCount > 0)
            {
                Transform colorBarT = cc.transform.GetChild(0);
                if (!_capturedColorScale[idx])
                {
                    _capturedColorScale[idx] = true;
                    _colorBarBaseScale[idx] = colorBarT.localScale.sqrMagnitude > 0.001f ? colorBarT.localScale : Vector3.one;
                }

                float cMul = colorFocused ? 1.06f : (joined ? 0.96f : 1.0f);
                colorBarT.localScale = Vector3.Lerp(colorBarT.localScale, _colorBarBaseScale[idx] * cMul, dt);

                Transform cBorder = colorBarT.Find("MB_ComicBorder");
                if (cBorder != null)
                {
                    Image cbImg = cBorder.GetComponent<Image>();
                    if (cbImg != null)
                        cbImg.color = colorFocused ? CartoonUITheme.SunGold : CartoonUITheme.InkNavy;
                }
            }
        }

        private void EnsureLobbyBindings()
        {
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
            EnsureLobbyBindings();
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
            bool nextActive = !_galleryModal.activeSelf;
            if (!nextActive) LastGalleryClosedFrame = Time.frameCount;
            _galleryModal.SetActive(nextActive);
            if (nextActive)
                RebuildGalleryCards();
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Click_SFX");
        }

        private void BuildUI()
        {
            _canvasObj = new GameObject("HatPickerLobbyCanvas");
            Canvas canvas = _canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 11;

            CanvasScaler scaler = _canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _canvasObj.AddComponent<GraphicRaycaster>();

            // Align dead-center inside the 4 VERTICAL car columns (0..25%, 25..50%, 50..75%, 75..100%)
            // Balanced vertically between < PLAYER 1..4 > color bar (y=-74) and PRESS START button (y=-414)!
            float[] columnCentersX = { 0.125f, 0.375f, 0.625f, 0.875f };
            const float hatRowAnchorY = 0.295f;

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
                barRt.sizeDelta = new Vector2(396f, 60f);
                _hatBars[i] = barRt;

                Image barBg = bar.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(barBg, CartoonUITheme.CreamCard, pill: true, shadowOffsetY: -6f, addInkBorder: true);

                // Small floating "HAT (UP/DN)" pill tag perched cleanly on top edge
                GameObject tagObj = new GameObject("HatMiniTag");
                tagObj.transform.SetParent(bar.transform, false);
                RectTransform tagRt = tagObj.AddComponent<RectTransform>();
                tagRt.anchorMin = new Vector2(0.5f, 1f);
                tagRt.anchorMax = new Vector2(0.5f, 1f);
                tagRt.pivot = new Vector2(0.5f, 0.5f);
                tagRt.anchoredPosition = new Vector2(0f, 2f);
                tagRt.sizeDelta = new Vector2(138f, 25f);
                Image tagBg = tagObj.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(tagBg, CartoonUITheme.NavyPanel, pill: true, shadowOffsetY: -2f, addInkBorder: true);
                _hatTagBadges[i] = tagBg;

                _hatTagLabels[i] = CartoonUITheme.CreateComicText("TagLabel", tagObj.transform,
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    "HAT (UP/DN)", 12f, CartoonUITheme.SunGold, TextAlignmentOptions.Center, bold: true, addShadow: false);

                // Juicy gold comic left/right arrows matching the lobby aesthetic
                CartoonUITheme.CreateComicButton(
                    "PrevHatBtn", bar.transform,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(10f, 0f), new Vector2(44f, 42f),
                    CartoonUITheme.SunGold, "<", 24f, CartoonUITheme.InkNavy,
                    () => CycleHatForPlayer(playerIdx, -1), out _, out _, pill: true, shadowY: -3f);

                CartoonUITheme.CreateComicButton(
                    "NextHatBtn", bar.transform,
                    new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                    new Vector2(-10f, 0f), new Vector2(44f, 42f),
                    CartoonUITheme.SunGold, ">", 24f, CartoonUITheme.InkNavy,
                    () => CycleHatForPlayer(playerIdx, 1), out _, out _, pill: true, shadowY: -3f);

                _hatLabels[i] = CartoonUITheme.CreateComicText(
                    "HatNameLabel", bar.transform,
                    new Vector2(0f, 0f), new Vector2(1f, 1f),
                    new Vector2(58f, 2f), new Vector2(-58f, -6f),
                    "No Hat", 21f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center, bold: true, addShadow: false);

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
            _unlockBannerRt.anchoredPosition = new Vector2(0f, -26f);
            _unlockBannerRt.sizeDelta = new Vector2(860f, 114f);

            Image bg = _unlockBanner.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(bg, CartoonUITheme.NavyPanel, pill: false, shadowOffsetY: -8f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);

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

            // Unlocked hat name(s) + unlock milestone
            _unlockBannerTitleText = CartoonUITheme.CreateComicText("UnlockedHatTitle", _unlockBanner.transform,
                new Vector2(0f, 0.45f), new Vector2(0.68f, 1f),
                new Vector2(26f, -4f), new Vector2(-8f, -18f),
                "", 25f, CartoonUITheme.SunGold, TextAlignmentOptions.MidlineLeft, bold: true, addShadow: true);

            _unlockBannerSubtitleText = CartoonUITheme.CreateComicText("UnlockedHatSubtitle", _unlockBanner.transform,
                new Vector2(0f, 0f), new Vector2(0.68f, 0.48f),
                new Vector2(26f, 10f), new Vector2(-8f, -2f),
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

            if (_unlockBannerTagText != null)
                _unlockBannerTagText.text = _bannerUnlockedHats.Count > 1 ? "NEW HATS UNLOCKED!" : "NEW HAT UNLOCKED!";
            if (_unlockBannerTitleText != null)
                _unlockBannerTitleText.text = string.Join("  &  ", names);
            if (_unlockBannerSubtitleText != null)
                _unlockBannerSubtitleText.text = "Earned: " + string.Join("  |  ", hints) + "  -  Ready to equip!";

            _unlockBannerElapsed = 0f;
            if (_unlockBannerRt != null)
                _unlockBannerRt.localScale = Vector3.one * 0.72f;
            _unlockBanner.SetActive(true);

            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Click_SFX");
        }

        public void EquipBannerHatOnPlayer1()
        {
            if (_bannerUnlockedHats.Count > 0)
            {
                HatId targetHat = _bannerUnlockedHats[_bannerUnlockedHats.Count - 1];
                EnsureLobbyBindings();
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
            if (_unlockBanner != null)
                _unlockBanner.SetActive(false);
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Click_SFX");
        }

        private void UpdateUnlockBannerAnimation()
        {
            if (_unlockBanner == null || !_unlockBanner.activeSelf)
                return;

            _unlockBannerElapsed += Time.unscaledDeltaTime;
            if (_unlockBannerRt != null)
            {
                float t = Mathf.Clamp01(_unlockBannerElapsed / 0.28f);
                // Snappy comic ease-out overshoot: 0.72 -> 1.05 -> 1.0
                float scale = t < 0.7f
                    ? Mathf.Lerp(0.72f, 1.05f, t / 0.7f)
                    : Mathf.Lerp(1.05f, 1.0f, (t - 0.7f) / 0.3f);
                _unlockBannerRt.localScale = Vector3.one * scale;
            }

            if (_unlockBannerElapsed >= UnlockBannerAutoHideSeconds)
            {
                _unlockBanner.SetActive(false);
            }
        }

        public void ResetAllCosmeticProgress()
        {
            CosmeticProgressStore.Shared.ResetProgress();
            DismissUnlockBanner();
            EnsureLobbyBindings();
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
            Image backdrop = _galleryModal.AddComponent<Image>();
            backdrop.color = new Color(0.03f, 0.04f, 0.09f, 0.80f);

            GameObject window = new GameObject("GalleryWindow");
            window.transform.SetParent(_galleryModal.transform, false);
            RectTransform wRt = window.AddComponent<RectTransform>();
            wRt.anchorMin = new Vector2(0.5f, 0.5f);
            wRt.anchorMax = new Vector2(0.5f, 0.5f);
            wRt.pivot = new Vector2(0.5f, 0.5f);
            wRt.sizeDelta = new Vector2(960f, 650f);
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
            grid.cellSize = new Vector2(436f, 82f);
            grid.spacing = new Vector2(20f, 12f);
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

                // Left circular badge swatch
                GameObject dot = new GameObject("Swatch");
                dot.transform.SetParent(card.transform, false);
                RectTransform dRt = dot.AddComponent<RectTransform>();
                dRt.anchorMin = new Vector2(0f, 0.5f);
                dRt.anchorMax = new Vector2(0f, 0.5f);
                dRt.pivot = new Vector2(0f, 0.5f);
                dRt.anchoredPosition = new Vector2(14f, 0f);
                dRt.sizeDelta = new Vector2(54f, 54f);
                Image dImg = dot.AddComponent<Image>();
                Color swatch = swatchPalette[i % swatchPalette.Length];
                CartoonUITheme.StyleComicCircle(dImg, unlocked ? swatch : new Color(0.22f, 0.25f, 0.34f, 1f), -3f, true);
                CartoonUITheme.CreateComicText("IconTxt", dot.transform,
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    unlocked ? $"#{i + 1}" : "?", 21f, unlocked ? Color.white : CartoonUITheme.SoftSlate, TextAlignmentOptions.Center, true, true);

                // Hat name + hint
                CartoonUITheme.CreateComicText("HatName", card.transform,
                    new Vector2(0f, 0.5f), new Vector2(0.72f, 1f),
                    new Vector2(80f, -4f), new Vector2(-4f, -8f),
                    def.DisplayName.ToUpperInvariant(), 19f,
                    unlocked ? CartoonUITheme.InkNavy : CartoonUITheme.CreamCard,
                    TextAlignmentOptions.BottomLeft, bold: true, addShadow: false);

                string hintStr = unlocked
                    ? "Ready to equip in Lobby"
                    : (def.Metric == HatUnlockMetric.CampaignLevel || def.Metric == HatUnlockMetric.RoadEasterEgg
                        ? def.UnlockHint
                        : $"{def.UnlockHint} ({cur}/{def.Threshold})");
                CartoonUITheme.CreateComicText("HatHint", card.transform,
                    new Vector2(0f, 0f), new Vector2(0.75f, 0.5f),
                    new Vector2(80f, 8f), new Vector2(-4f, 2f),
                    hintStr, 14.5f,
                    unlocked ? new Color(0.18f, 0.23f, 0.38f, 1f) : CartoonUITheme.CreamCard,
                    TextAlignmentOptions.TopLeft, bold: true, addShadow: false);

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
