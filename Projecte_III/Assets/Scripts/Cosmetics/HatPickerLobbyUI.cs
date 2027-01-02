using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.Engagement;
using MotorBrawl.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MotorBrawl.Cosmetics
{
    /// <summary>
    /// F-020 / F-038 / F-235: Native Cartoon Arcade Garage Customization integrated directly into the 4
    /// vertical player bays of Current Building Scene:
    /// - Row 0: < COLOR > (native scene ChangeColor)
    /// - Row 1: < HAT >
    /// - Row 2: < TRAIL > (3D exhaust trail live preview)
    /// - Row 3: < NEON > (3D car underglow live preview)
    /// Full per-player controller/keyboard Up/Down row switching + Left/Right cycling + mouse arrows,
    /// unified bottom Career & Garage progression ribbon, and celebratory Hat Unlock Lobby banner.
    /// </summary>
    public class HatPickerLobbyUI : MonoBehaviour
    {
        public static HatPickerLobbyUI Instance { get; private set; }
        public static bool IsAnyGalleryOpen => ProgressionHubUI.IsAnyModalOpen;
        public static int LastGalleryClosedFrame => ProgressionHubUI.LastModalClosedFrame;

        public enum LobbyFocusRow
        {
            Color = 0,
            Hat = 1,
            Trail = 2,
            Underglow = 3
        }

        private const int RowCount = 4;
        private static readonly LobbyFocusRow[] FocusedRows = new LobbyFocusRow[4];

        public static LobbyFocusRow GetFocusedRow(int playerIndex)
        {
            if (playerIndex < 0 || playerIndex >= FocusedRows.Length) return LobbyFocusRow.Color;
            return FocusedRows[playerIndex];
        }

        /// <summary>
        /// True whenever the player moved bay focus off Color onto Hat, Trail, or Underglow
        /// so ChangeColor yields Left/Right cleanly.
        /// </summary>
        public static bool IsHatRowFocused(int playerIndex)
        {
            return GetFocusedRow(playerIndex) != LobbyFocusRow.Color;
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
        private readonly Image[] _hatBorders = new Image[4];
        private readonly CanvasGroup[] _hatBarGroups = new CanvasGroup[4];

        private readonly RectTransform[] _trailBars = new RectTransform[4];
        private readonly TextMeshProUGUI[] _trailLabels = new TextMeshProUGUI[4];
        private readonly Image[] _trailDots = new Image[4];
        private readonly Image[] _trailTagBadges = new Image[4];
        private readonly TextMeshProUGUI[] _trailTagLabels = new TextMeshProUGUI[4];
        private readonly Image[] _trailBorders = new Image[4];
        private readonly CanvasGroup[] _trailBarGroups = new CanvasGroup[4];

        private readonly RectTransform[] _glowBars = new RectTransform[4];
        private readonly TextMeshProUGUI[] _glowLabels = new TextMeshProUGUI[4];
        private readonly Image[] _glowDots = new Image[4];
        private readonly Image[] _glowTagBadges = new Image[4];
        private readonly TextMeshProUGUI[] _glowTagLabels = new TextMeshProUGUI[4];
        private readonly Image[] _glowBorders = new Image[4];
        private readonly CanvasGroup[] _glowBarGroups = new CanvasGroup[4];

        private readonly CarHatAttachment[] _carHats = new CarHatAttachment[4];
        private readonly PlayerInputs[] _playerInputs = new PlayerInputs[4];
        private readonly ChangeColor[] _colorPickers = new ChangeColor[4];
        private readonly bool[] _prevUp = new bool[4];
        private readonly bool[] _prevDown = new bool[4];
        private readonly bool[] _prevLeft = new bool[4];
        private readonly bool[] _prevRight = new bool[4];
        private readonly LobbyFocusRow[] _lastStyledRow = new LobbyFocusRow[4];
        private readonly bool[] _lastStyledJoined = new bool[4];
        private readonly bool[] _rowStyleInit = new bool[4];
        private readonly Vector3[] _colorRootBaseScale = new Vector3[4];
        private readonly bool[] _capturedColorRootScale = new bool[4];
        private readonly Image[] _colorBorders = new Image[4];
        private readonly Image[] _colorTagBgs = new Image[4];
        private readonly TextMeshProUGUI[] _colorTagLabels = new TextMeshProUGUI[4];
        private readonly CanvasGroup[] _colorPickerGroups = new CanvasGroup[4];
        private readonly CanvasGroup[] _doneButtonGroups = new CanvasGroup[4];
        private readonly DoneButtonScript[] _doneButtons = new DoneButtonScript[4];
        private float _rebindCooldown;

        // Unified bottom Career & Garage progression ribbon
        private Image _footerLevelCircleBg;
        private TextMeshProUGUI _footerLevelText;
        private TextMeshProUGUI _statsFooterText;
        private Image _footerXpFill;
        private TextMeshProUGUI _footerGalleryBtnText;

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
            PlayerProgressionStore.Shared.OnProgressionChanged += RefreshUI;
            LocalizationManager.OnLanguageChanged += HandleLanguageChanged;

            ShowPendingUnlockBannerIfAny();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            CosmeticProgressStore.Shared.OnProgressChanged -= RefreshUI;
            PlayerProgressionStore.Shared.OnProgressionChanged -= RefreshUI;
            LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
            if (_canvasObj != null) Destroy(_canvasObj);
        }

        private void HandleLanguageChanged(GameLanguage _)
        {
            for (int i = 0; i < _rowStyleInit.Length; i++)
                _rowStyleInit[i] = false;
            RefreshUI();
        }

        private void Update()
        {
            EnsureLobbyBindings();
            UpdateUnlockBannerAnimation();

            if (MotorBrawl.Online.OnlineMenuUI.IsAnyModalOpen || ProgressionHubUI.IsAnyModalOpen)
                return;

            bool modeBarFocused = MotorBrawl.HotPotato.MainMenuModeSelectorUI.IsLobbyModePanelFocused;

            // F-236 / F-266: Gamepad Y / Triangle in Lobby opens the unified Garage & Career Hub directly
            // ONLY when no match is launching and no player is already Ready (prevents accidental modal hijack in local MP!).
            if (!modeBarFocused
                && !DoneButtonManager.IsLaunchingMatchStatic
                && !DoneButtonManager.IsAnySlotReady()
                && ProgressionHubUI.LastModalClosedFrame < Time.frameCount - 1
                && MotorBrawl.Online.OnlineMenuUI.LastModalClosedFrame < Time.frameCount - 1
                && MotorBrawl.HotPotato.MainMenuModeSelectorUI.LastLobbyModeClosedFrame < Time.frameCount - 1)
            {
                var pads = UnityEngine.InputSystem.Gamepad.all;
                for (int p = 0; p < pads.Count; p++)
                {
                    if (pads[p] != null && pads[p].buttonNorth.wasPressedThisFrame)
                    {
                        ProgressionHubUI hub = ProgressionHubUI.Instance
                            ?? new GameObject("ProgressionHubUI").AddComponent<ProgressionHubUI>();
                        hub.OpenModal(ProgressionHubUI.HubTab.Paint);
                        return;
                    }
                }
            }

            var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
            bool isOnlineLobby = onlineNet != null && onlineNet.IsOnlineSessionActive;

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
                bool isSlotReady = _doneButtons[i] != null && _doneButtons[i].isActive && _doneButtons[i].isReady;

                if (joined && !modeBarFocused && !isSlotReady && inp != null)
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
                        // F-270: Don't consume the exact Down press that just exited the Top Mode Bar!
                        if (MotorBrawl.HotPotato.MainMenuModeSelectorUI.LastLobbyModeClosedFrame < Time.frameCount - 1)
                        {
                            SetFocusedRow(i, (LobbyFocusRow)(((int)FocusedRows[i] + 1) % RowCount));
                            PlayHoverSfx();
                        }
                    }
                    else if (upPressed)
                    {
                        // F-270: Pressing Up from the top bay row (COLOR) smoothly moves focus up to the Lobby Top Mode Bar!
                        if (FocusedRows[i] == LobbyFocusRow.Color
                            && MotorBrawl.HotPotato.MainMenuModeSelectorUI.Instance != null
                            && MotorBrawl.HotPotato.MainMenuModeSelectorUI.LastLobbyModeClosedFrame < Time.frameCount - 1
                            && !DoneButtonManager.IsLaunchingMatchStatic)
                        {
                            MotorBrawl.HotPotato.MainMenuModeSelectorUI.Instance.SetLobbyModePanelFocused(true);
                        }
                        else
                        {
                            SetFocusedRow(i, (LobbyFocusRow)(((int)FocusedRows[i] + RowCount - 1) % RowCount));
                            PlayHoverSfx();
                        }
                    }
                    else if (leftPressed || rightPressed)
                    {
                        int dir = rightPressed ? 1 : -1;
                        switch (FocusedRows[i])
                        {
                            case LobbyFocusRow.Hat: CycleHatForPlayer(i, dir); break;
                            case LobbyFocusRow.Trail: CycleTrailForPlayer(i, dir); break;
                            case LobbyFocusRow.Underglow: CycleUnderglowForPlayer(i, dir); break;
                        }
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
            LobbyFocusRow row = FocusedRows[idx];
            bool colorFocused = joined && row == LobbyFocusRow.Color;
            bool hatFocused = joined && row == LobbyFocusRow.Hat;
            bool trailFocused = joined && row == LobbyFocusRow.Trail;
            bool glowFocused = joined && row == LobbyFocusRow.Underglow;
            float dt = 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime);

            float targetBayAlpha = joined ? 1.0f : 0.34f;
            bool labelsDirty = !_rowStyleInit[idx] || _lastStyledRow[idx] != row || _lastStyledJoined[idx] != joined;

            AnimateBayBar(_hatBars[idx], ref _hatBarGroups[idx], ref _hatBorders[idx], _hatTagBadges[idx], _hatTagLabels[idx],
                hatFocused, joined, targetBayAlpha, dt, labelsDirty,
                LocalizationManager.TranslateText("HAT  < >"), LocalizationManager.TranslateText("HAT (UP/DN)"));

            AnimateBayBar(_trailBars[idx], ref _trailBarGroups[idx], ref _trailBorders[idx], _trailTagBadges[idx], _trailTagLabels[idx],
                trailFocused, joined, targetBayAlpha, dt, labelsDirty,
                LocalizationManager.Get("prog.bay.trail_active", "TRAIL  < >"),
                LocalizationManager.Get("prog.bay.trail_idle", "TRAIL (UP/DN)"));

            AnimateBayBar(_glowBars[idx], ref _glowBarGroups[idx], ref _glowBorders[idx], _glowTagBadges[idx], _glowTagLabels[idx],
                glowFocused, joined, targetBayAlpha, dt, labelsDirty,
                LocalizationManager.Get("prog.bay.glow_active", "NEON  < >"),
                LocalizationManager.Get("prog.bay.glow_idle", "NEON (UP/DN)"));

            ChangeColor cc = _colorPickers[idx];
            if (cc != null && cc.transform.childCount > 0 && SceneUIBeautifier.IsActiveLobbyBeautified)
            {
                if (_colorPickerGroups[idx] == null)
                {
                    _colorPickerGroups[idx] = cc.GetComponent<CanvasGroup>();
                    if (_colorPickerGroups[idx] == null) _colorPickerGroups[idx] = cc.gameObject.AddComponent<CanvasGroup>();
                }
                _colorPickerGroups[idx].alpha = Mathf.Lerp(_colorPickerGroups[idx].alpha, joined ? 1.0f : 0.36f, dt);
                _colorPickerGroups[idx].interactable = joined;
                _colorPickerGroups[idx].blocksRaycasts = joined;

                Transform colorBarT = cc.transform.GetChild(0);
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
                if (labelsDirty && (_colorTagBgs[idx] != null || _colorTagLabels[idx] != null))
                {
                    if (_colorTagBgs[idx] != null)
                        _colorTagBgs[idx].color = colorFocused ? CartoonUITheme.SunGold : CartoonUITheme.NavyPanel;
                    if (_colorTagLabels[idx] != null)
                    {
                        _colorTagLabels[idx].color = colorFocused ? CartoonUITheme.InkNavy : CartoonUITheme.SunGold;
                        _colorTagLabels[idx].text = colorFocused
                            ? LocalizationManager.TranslateText("COLOR  < >")
                            : LocalizationManager.TranslateText("COLOR (UP/DN)");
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
                _doneButtonGroups[idx].interactable = joined;
                _doneButtonGroups[idx].blocksRaycasts = joined;
            }

            if (labelsDirty)
            {
                _rowStyleInit[idx] = true;
                _lastStyledRow[idx] = row;
                _lastStyledJoined[idx] = joined;
            }
        }

        private static void AnimateBayBar(
            RectTransform bar,
            ref CanvasGroup group,
            ref Image border,
            Image tagBg,
            TextMeshProUGUI tagLbl,
            bool focused,
            bool joined,
            float targetAlpha,
            float dt,
            bool updateTag,
            string activeLabel,
            string idleLabel)
        {
            if (bar == null) return;
            if (group == null)
            {
                group = bar.GetComponent<CanvasGroup>();
                if (group == null) group = bar.gameObject.AddComponent<CanvasGroup>();
            }
            group.alpha = Mathf.Lerp(group.alpha, targetAlpha, dt);
            // F-268 (#19): Unjoined bays must NOT intercept clicks above the dark "PRESS START OR CLICK" overlay!
            group.interactable = joined;
            group.blocksRaycasts = joined;

            float targetScale = focused ? 1.06f : (joined ? 0.97f : 1.0f);
            bar.localScale = Vector3.Lerp(bar.localScale, Vector3.one * targetScale, dt);

            if (border == null)
            {
                Transform b = bar.Find("MB_ComicBorder");
                if (b != null) border = b.GetComponent<Image>();
            }
            if (border != null)
            {
                Color targetBorder = focused ? CartoonUITheme.SunGold : CartoonUITheme.InkNavy;
                if (border.color != targetBorder)
                    border.color = targetBorder;
            }

            if (updateTag && tagBg != null && tagLbl != null)
            {
                tagBg.color = focused ? CartoonUITheme.SunGold : CartoonUITheme.NavyPanel;
                tagLbl.color = focused ? CartoonUITheme.InkNavy : CartoonUITheme.SunGold;
                tagLbl.text = focused ? activeLabel : idleLabel;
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
                _carHats[playerIndex].EquipHat(nextHat);
            if (MotorBrawl.Online.OnlineMultiplayerManager.Instance != null)
                MotorBrawl.Online.OnlineMultiplayerManager.Instance.NotifyLocalLobbyHatChanged(playerIndex, nextHat);
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Click_SFX");
            RefreshUI();
        }

        public void CycleTrailForPlayer(int playerIndex, int direction)
        {
            EnsureLobbyBindings(force: true);
            SetFocusedRow(playerIndex, LobbyFocusRow.Trail);
            PlayerProgressionStore.Shared.CycleUnlockedTrail(playerIndex, direction);
            EngagementBootstrap.SyncAllCarVisuals(isLobbyShowcase: true);
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Click_SFX");
            RefreshUI();
        }

        public void CycleUnderglowForPlayer(int playerIndex, int direction)
        {
            EnsureLobbyBindings(force: true);
            SetFocusedRow(playerIndex, LobbyFocusRow.Underglow);
            PlayerProgressionStore.Shared.CycleUnlockedUnderglow(playerIndex, direction);
            EngagementBootstrap.SyncAllCarVisuals(isLobbyShowcase: true);
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Click_SFX");
            RefreshUI();
        }

        /// <summary>
        /// F-235: Opens/closes the unified 6-tab Career & Garage Locker directly onto the HATS tab
        /// (eliminating the old separate Hats Gallery modal so all unlocks live together in one hub!).
        /// </summary>
        public void ToggleGalleryModal()
        {
            ProgressionHubUI hub = ProgressionHubUI.Instance;
            if (hub == null)
            {
                hub = new GameObject("ProgressionHubUI").AddComponent<ProgressionHubUI>();
            }
            if (hub.IsModalOpen)
                hub.CloseModal();
            else
                hub.OpenModal(ProgressionHubUI.HubTab.Hats);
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

            float[] columnCentersX = { 0.1328f, 0.3828f, 0.6172f, 0.8672f };

            for (int i = 0; i < 4; i++)
            {
                int playerIdx = i;
                // Row 1: HAT
                _hatBars[i] = BuildInlineBayRow(
                    $"HatPicker_P{i + 1}", columnCentersX[i], 0.340f, 54f,
                    "HAT (UP/DN)", "NO HAT", false,
                    "PrevHatBtn", "NextHatBtn",
                    () => CycleHatForPlayer(playerIdx, -1),
                    () => CycleHatForPlayer(playerIdx, 1),
                    out _hatLabels[i], out _hatTagBadges[i], out _hatTagLabels[i], out _);

                // Row 2: TRAIL (3D Exhaust FX)
                _trailBars[i] = BuildInlineBayRow(
                    $"TrailPicker_P{i + 1}", columnCentersX[i], 0.266f, 50f,
                    LocalizationManager.Get("prog.bay.trail_idle", "TRAIL (UP/DN)"),
                    "STANDARD EXHAUST", true,
                    "PrevTrailBtn", "NextTrailBtn",
                    () => CycleTrailForPlayer(playerIdx, -1),
                    () => CycleTrailForPlayer(playerIdx, 1),
                    out _trailLabels[i], out _trailTagBadges[i], out _trailTagLabels[i], out _trailDots[i]);

                // Row 3: NEON (3D Underglow FX)
                _glowBars[i] = BuildInlineBayRow(
                    $"UnderglowPicker_P{i + 1}", columnCentersX[i], 0.196f, 50f,
                    LocalizationManager.Get("prog.bay.glow_idle", "NEON (UP/DN)"),
                    "NO UNDERGLOW", true,
                    "PrevGlowBtn", "NextGlowBtn",
                    () => CycleUnderglowForPlayer(playerIdx, -1),
                    () => CycleUnderglowForPlayer(playerIdx, 1),
                    out _glowLabels[i], out _glowTagBadges[i], out _glowTagLabels[i], out _glowDots[i]);
            }

            // F-235: Unified bottom-center Career & Garage Progression Ribbon (single native bar for XP, Level, Coins, Hats & Locker!)
            GameObject footer = new GameObject("CosmeticsFooter", typeof(RectTransform));
            footer.transform.SetParent(_canvasObj.transform, false);
            RectTransform fRt = footer.GetComponent<RectTransform>();
            fRt.anchorMin = new Vector2(0.5f, 0f);
            fRt.anchorMax = new Vector2(0.5f, 0f);
            fRt.pivot = new Vector2(0.5f, 0f);
            fRt.anchoredPosition = new Vector2(0f, 12f);
            fRt.sizeDelta = new Vector2(960f, 54f);
            Image fBg = footer.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(fBg, CartoonUITheme.NavyPanel, pill: true, shadowOffsetY: -5f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);

            // Integrated Rank Level Circle on left end of the bottom ribbon
            GameObject lvObj = new GameObject("FooterLevelCircle", typeof(RectTransform));
            lvObj.transform.SetParent(footer.transform, false);
            RectTransform lvRt = lvObj.GetComponent<RectTransform>();
            lvRt.anchorMin = new Vector2(0f, 0.5f);
            lvRt.anchorMax = new Vector2(0f, 0.5f);
            lvRt.pivot = new Vector2(0f, 0.5f);
            lvRt.anchoredPosition = new Vector2(8f, 0f);
            lvRt.sizeDelta = new Vector2(40f, 40f);
            _footerLevelCircleBg = lvObj.AddComponent<Image>();
            CartoonUITheme.StyleComicCircle(_footerLevelCircleBg, CartoonUITheme.ArcadeBlue, -2f, true, CartoonUITheme.InkNavy);
            _footerLevelText = CartoonUITheme.CreateComicText("LvTxt", lvObj.transform,
                Vector2.zero, Vector2.one, new Vector2(2f, 0f), new Vector2(-2f, 0f),
                "LV 1", 13.5f, Color.white, TextAlignmentOptions.Center, true, false);
            _footerLevelText.enableWordWrapping = false;
            _footerLevelText.enableAutoSizing = true;
            _footerLevelText.fontSizeMin = 9.5f;
            _footerLevelText.fontSizeMax = 13.5f;

            _statsFooterText = CartoonUITheme.CreateComicText(
                "StatsText", footer.transform,
                new Vector2(0f, 0.30f), new Vector2(0.73f, 1f),
                new Vector2(58f, 0f), new Vector2(-8f, -2f),
                "", 16.5f, CartoonUITheme.CreamCard, TextAlignmentOptions.MidlineLeft, bold: true, addShadow: false);
            _statsFooterText.enableWordWrapping = false;
            _statsFooterText.enableAutoSizing = true;
            _statsFooterText.fontSizeMin = 12f;
            _statsFooterText.fontSizeMax = 16.5f;

            // Slim integrated XP progress bar directly underneath the stats text inside the bottom ribbon
            GameObject xpTrack = new GameObject("FooterXpTrack", typeof(RectTransform));
            xpTrack.transform.SetParent(footer.transform, false);
            RectTransform xtRt = xpTrack.GetComponent<RectTransform>();
            xtRt.anchorMin = new Vector2(0f, 0f);
            xtRt.anchorMax = new Vector2(0.72f, 0f);
            xtRt.offsetMin = new Vector2(58f, 7f);
            xtRt.offsetMax = new Vector2(-10f, 15f);
            Image xtImg = xpTrack.AddComponent<Image>();

            GameObject xpFill = new GameObject("FooterXpFill", typeof(RectTransform));
            xpFill.transform.SetParent(xpTrack.transform, false);
            RectTransform xfRt = xpFill.GetComponent<RectTransform>();
            xfRt.anchorMin = Vector2.zero;
            xfRt.anchorMax = new Vector2(0.25f, 1f);
            xfRt.offsetMin = new Vector2(1f, 1f);
            xfRt.offsetMax = new Vector2(-1f, -1f);
            _footerXpFill = xpFill.AddComponent<Image>();
            CartoonUITheme.StyleProgressBar(xtImg, _footerXpFill, CartoonUITheme.NavyDeep, CartoonUITheme.ArcadeBlue, 8f);

            // Unified Locker & Career Hub CTA button on the right (retains name HatsGalleryButton for compatibility)
            CartoonUITheme.CreateComicButton(
                "HatsGalleryButton", footer.transform,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-8f, 0f), new Vector2(236f, 38f),
                CartoonUITheme.SunGold,
                LocalizationManager.Get("prog.lobby_locker_btn", "GARAGE & CAREER"),
                15.5f, CartoonUITheme.InkNavy,
                () =>
                {
                    ProgressionHubUI hub = ProgressionHubUI.Instance
                        ?? new GameObject("ProgressionHubUI").AddComponent<ProgressionHubUI>();
                    if (hub.IsModalOpen) hub.CloseModal();
                    else hub.OpenModal(ProgressionHubUI.HubTab.Paint);
                },
                out _, out _footerGalleryBtnText, pill: true, shadowY: -3f);
            if (_footerGalleryBtnText != null)
            {
                _footerGalleryBtnText.enableWordWrapping = false;
                _footerGalleryBtnText.enableAutoSizing = true;
                _footerGalleryBtnText.fontSizeMin = 11.5f;
                _footerGalleryBtnText.fontSizeMax = 15.5f;
            }

            Transform fBorder = footer.transform.Find("MB_ComicBorder");
            if (fBorder != null) fBorder.SetAsLastSibling();

            // F-266: Disable EventSystem UI Navigation across all Lobby bay & footer buttons so
            // gamepads never accidentally highlight/submit mouse arrows!
            foreach (Selectable sel in _canvasObj.GetComponentsInChildren<Selectable>(true))
            {
                if (sel == null) continue;
                Navigation nav = sel.navigation;
                nav.mode = Navigation.Mode.None;
                sel.navigation = nav;
            }

            BuildUnlockBanner();
        }

        private RectTransform BuildInlineBayRow(
            string objName,
            float anchorX,
            float anchorY,
            float heightPx,
            string initialTag,
            string initialText,
            bool showColorDot,
            string prevBtnName,
            string nextBtnName,
            UnityEngine.Events.UnityAction onPrev,
            UnityEngine.Events.UnityAction onNext,
            out TextMeshProUGUI labelText,
            out Image tagBg,
            out TextMeshProUGUI tagLabel,
            out Image colorDot)
        {
            GameObject bar = new GameObject(objName, typeof(RectTransform));
            bar.transform.SetParent(_canvasObj.transform, false);
            RectTransform barRt = bar.GetComponent<RectTransform>();
            barRt.anchorMin = new Vector2(anchorX, anchorY);
            barRt.anchorMax = new Vector2(anchorX, anchorY);
            barRt.pivot = new Vector2(0.5f, 0.5f);
            barRt.anchoredPosition = Vector2.zero;
            barRt.sizeDelta = new Vector2(384f, heightPx);

            Image barBg = bar.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(barBg, CartoonUITheme.CreamCard, pill: true, shadowOffsetY: -5f, addInkBorder: true);

            GameObject tagObj = new GameObject("RowMiniTag", typeof(RectTransform));
            tagObj.transform.SetParent(bar.transform, false);
            RectTransform tagRt = tagObj.GetComponent<RectTransform>();
            tagRt.anchorMin = new Vector2(0.5f, 1f);
            tagRt.anchorMax = new Vector2(0.5f, 1f);
            tagRt.pivot = new Vector2(0.5f, 0.5f);
            tagRt.anchoredPosition = new Vector2(0f, 3f);
            tagRt.sizeDelta = new Vector2(146f, 22f);
            tagBg = tagObj.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(tagBg, CartoonUITheme.NavyPanel, pill: true, shadowOffsetY: -2f, addInkBorder: true);

            tagLabel = CartoonUITheme.CreateComicText("TagLabel", tagObj.transform,
                Vector2.zero, Vector2.one, new Vector2(4f, 0f), new Vector2(-4f, 0f),
                initialTag, 11.5f, CartoonUITheme.SunGold, TextAlignmentOptions.Center, bold: true, addShadow: false);
            tagLabel.enableWordWrapping = false;
            tagLabel.enableAutoSizing = true;
            tagLabel.fontSizeMin = 9.5f;
            tagLabel.fontSizeMax = 11.5f;

            float arrowSz = Mathf.Min(42f, heightPx - 10f);
            CartoonUITheme.CreateComicButton(
                prevBtnName, bar.transform,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(8f, 0f), new Vector2(arrowSz, arrowSz),
                CartoonUITheme.SunGold, "<", 22f, CartoonUITheme.InkNavy,
                onPrev, out _, out _, pill: true, shadowY: -2f);

            CartoonUITheme.CreateComicButton(
                nextBtnName, bar.transform,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-8f, 0f), new Vector2(arrowSz, arrowSz),
                CartoonUITheme.SunGold, ">", 22f, CartoonUITheme.InkNavy,
                onNext, out _, out _, pill: true, shadowY: -2f);

            colorDot = null;
            float leftPad = 56f;
            if (showColorDot)
            {
                GameObject dotObj = new GameObject("FxColorDot", typeof(RectTransform));
                dotObj.transform.SetParent(bar.transform, false);
                RectTransform dRt = dotObj.GetComponent<RectTransform>();
                dRt.anchorMin = new Vector2(0f, 0.5f);
                dRt.anchorMax = new Vector2(0f, 0.5f);
                dRt.pivot = new Vector2(0f, 0.5f);
                dRt.anchoredPosition = new Vector2(56f, -2f);
                dRt.sizeDelta = new Vector2(20f, 20f);
                colorDot = dotObj.AddComponent<Image>();
                colorDot.raycastTarget = false;
                CartoonUITheme.StyleComicCircle(colorDot, CartoonUITheme.SoftSlate, 0f, true, CartoonUITheme.InkNavy);
                leftPad = 82f;
            }

            labelText = CartoonUITheme.CreateComicText(
                "RowValueLabel", bar.transform,
                new Vector2(0f, 0f), new Vector2(1f, 1f),
                new Vector2(leftPad, 2f), new Vector2(-56f, -5f),
                initialText, 19.5f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center, bold: true, addShadow: false);
            labelText.margin = Vector4.zero;
            labelText.characterSpacing = 1.0f;
            labelText.enableWordWrapping = false;
            labelText.enableAutoSizing = true;
            labelText.fontSizeMin = 12.5f;
            labelText.fontSizeMax = 19.5f;

            Transform border = bar.transform.Find("MB_ComicBorder");
            if (border != null) border.SetAsLastSibling();
            tagObj.transform.SetAsLastSibling();
            return barRt;
        }

        private void BuildUnlockBanner()
        {
            _unlockBanner = new GameObject("HatUnlockLobbyBanner", typeof(RectTransform));
            _unlockBanner.transform.SetParent(_canvasObj.transform, false);
            _unlockBannerRt = _unlockBanner.GetComponent<RectTransform>();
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

            GameObject tagObj = new GameObject("UnlockTag", typeof(RectTransform));
            tagObj.transform.SetParent(_unlockBanner.transform, false);
            RectTransform tagRt = tagObj.GetComponent<RectTransform>();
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

            _unlockBannerTitleText = CartoonUITheme.CreateComicText("UnlockedHatTitle", _unlockBanner.transform,
                new Vector2(0f, 0.45f), new Vector2(0.70f, 1f),
                new Vector2(114f, -4f), new Vector2(-8f, -18f),
                "", 25f, CartoonUITheme.SunGold, TextAlignmentOptions.MidlineLeft, bold: true, addShadow: true);

            _unlockBannerSubtitleText = CartoonUITheme.CreateComicText("UnlockedHatSubtitle", _unlockBanner.transform,
                new Vector2(0f, 0f), new Vector2(0.70f, 0.48f),
                new Vector2(114f, 10f), new Vector2(-8f, -2f),
                "", 16f, CartoonUITheme.CreamCard, TextAlignmentOptions.MidlineLeft, bold: true, addShadow: false);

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
                if (_unlockBannerCg != null) _unlockBannerCg.alpha = 1f - easeOut;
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

            if (_unlockBannerCg != null) _unlockBannerCg.alpha = easeIn;
            if (_unlockBannerRt != null)
            {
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

        public void RefreshUI()
        {
            var hatStore = CosmeticProgressStore.Shared;
            var progStore = PlayerProgressionStore.Shared;

            for (int i = 0; i < 4; i++)
            {
                HatId equippedHat = hatStore.GetEquippedHat(i);
                HatDefinition hatDef = CosmeticProgressStore.GetDefinition(equippedHat);
                if (_hatLabels[i] != null)
                    _hatLabels[i].text = LocalizationManager.TranslateText(hatDef.DisplayName).ToUpperInvariant();
                if (_carHats[i] != null && _carHats[i].CurrentHat != equippedHat)
                    _carHats[i].EquipHat(equippedHat);

                TrailId equippedTrail = progStore.GetEquippedTrail(i);
                TrailDefinition tDef = PlayerProgressionStore.GetTrailDef(equippedTrail);
                if (_trailLabels[i] != null)
                    _trailLabels[i].text = PlayerProgressionStore.GetLocalizedTrailName(equippedTrail).ToUpperInvariant();
                if (_trailDots[i] != null)
                    _trailDots[i].color = tDef.PrimaryColor;

                UnderglowId equippedGlow = progStore.GetEquippedUnderglow(i);
                UnderglowDefinition gDef = PlayerProgressionStore.GetUnderglowDef(equippedGlow);
                if (_glowLabels[i] != null)
                    _glowLabels[i].text = PlayerProgressionStore.GetLocalizedUnderglowName(equippedGlow).ToUpperInvariant();
                if (_glowDots[i] != null)
                    _glowDots[i].color = gDef.GlowColor;
            }

            Color rankCol = PlayerProgressionStore.GetCareerRankColor(progStore.Level, progStore.Prestige);
            bool brightRank = (rankCol.r * 0.299f + rankCol.g * 0.587f + rankCol.b * 0.114f) > 0.62f;
            if (_footerLevelCircleBg != null) _footerLevelCircleBg.color = rankCol;
            if (_footerLevelText != null)
            {
                _footerLevelText.text = PlayerProgressionStore.FormatLevelBadge(progStore.Level, progStore.Prestige);
                _footerLevelText.color = brightRank ? CartoonUITheme.InkNavy : Color.white;
            }

            if (_footerXpFill != null)
            {
                _footerXpFill.rectTransform.anchorMax = new Vector2(Mathf.Max(0.04f, progStore.CurrentLevelProgress01), 1f);
            }

            if (_statsFooterText != null)
            {
                int unlockedHats = hatStore.GetUnlockedHats().Count;
                string rankName = PlayerProgressionStore.GetCareerRankLabel(progStore.Level, progStore.Prestige);
                string coinsShort = LocalizationManager.Get("prog.coins_short", "C");
                string hatsWord = LocalizationManager.Get("prog.tab.hats", "HATS");
                _statsFooterText.text =
                    $"<color=#FFD02E>{rankName}</color>   ·   <color=#FFD02E>{progStore.Coins} {coinsShort}</color>   ·   <color=#0ADBFF>{progStore.Data.xpInLevel}/{progStore.XpRequiredForCurrentLevel} XP</color>   ·   <color=#28C96A>{hatsWord}:</color> {unlockedHats}/{CosmeticProgressStore.Catalog.Length}";
            }

            if (_footerGalleryBtnText != null)
                _footerGalleryBtnText.text = LocalizationManager.Get("prog.lobby_locker_btn", "GARAGE & CAREER");
        }
    }
}
