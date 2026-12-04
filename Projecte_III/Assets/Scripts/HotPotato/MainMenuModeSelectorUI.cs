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
    /// - Main Menu (compact auto-sizing comic card in bottom-right; Left/Right on Play cycles Deathmatch / Hot Potato / Crown Rush)
    /// - Lobby / Current Building Scene (sleek top-center arcade ribbon with inline mode-specific toggles & live Competitive League badge)
    /// </summary>
    public class MainMenuModeSelectorUI : MonoBehaviour
    {
        private GameObject _canvasObj;
        private GameObject _panelRoot;
        private RectTransform _panelRect;
        private Image _panelBg;
        private TextMeshProUGUI _modeButtonText;
        private Image _modeButtonBg;

        // Hot Potato sub-settings
        private GameObject _hotPotatoSettingsGroup;
        private TextMeshProUGUI _ruleButtonText;
        private TextMeshProUGUI _timerButtonText;

        // Crown Rush competitive sub-settings + live rank badge
        private GameObject _crownRushSettingsGroup;
        private TextMeshProUGUI _targetScoreButtonText;
        private Image _rankPillBg;
        private TextMeshProUGUI _rankPillText;

        private TextMeshProUGUI _hintText;

        private MainMenuManageInputs _mainMenuInputs;
        private GlobalMenuInputs _globalInputs;
        private bool _isMainMenu;

        private void Start()
        {
            CartoonUITheme.RefreshFontCache();
            string sceneName = SceneManager.GetActiveScene().name;
            _isMainMenu = sceneName == "Menu";

            if (_isMainMenu)
            {
                _mainMenuInputs = FindObjectOfType<MainMenuManageInputs>();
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
            GameModeConfig.OnConfigChanged -= RefreshLabels;
            CompetitiveRankStore.Shared.OnRankChanged -= RefreshLabels;
            if (_canvasObj != null) Destroy(_canvasObj);
        }

        private void Update()
        {
            if (!_isMainMenu || _panelRoot == null) return;

            // Hide when Settings or Credits overlay is open so it never overlaps submenus
            bool show = _mainMenuInputs == null || _mainMenuInputs.menuState == MainMenuManageInputs.MenuState.MAIN;
            if (_panelRoot.activeSelf != show)
                _panelRoot.SetActive(show);

            // Allow keyboard/gamepad Left/Right while highlighting Play (index 0) to cycle modes seamlessly
            if (show && _mainMenuInputs != null && _globalInputs != null && _mainMenuInputs.mainIdx == 0)
            {
                if (_globalInputs.RightPressed)
                {
                    GameModeConfig.CycleMatchMode(1);
                    PlayClickSfx();
                }
                else if (_globalInputs.LeftPressed)
                {
                    GameModeConfig.CycleMatchMode(-1);
                    PlayClickSfx();
                }
            }
        }

        private void BuildUI()
        {
            _canvasObj = new GameObject("GameModeSelectorCanvas");
            Canvas canvas = _canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 12;

            CanvasScaler scaler = _canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _canvasObj.AddComponent<GraphicRaycaster>();

            _panelRoot = new GameObject("GameModePanel");
            _panelRoot.transform.SetParent(_canvasObj.transform, false);
            _panelRect = _panelRoot.AddComponent<RectTransform>();

            if (_isMainMenu)
            {
                _panelRect.anchorMin = new Vector2(1f, 0f);
                _panelRect.anchorMax = new Vector2(1f, 0f);
                _panelRect.pivot = new Vector2(1f, 0f);
                _panelRect.anchoredPosition = new Vector2(-36f, 36f);
                _panelRect.sizeDelta = new Vector2(444f, 146f);
            }
            else
            {
                _panelRect.anchorMin = new Vector2(0.5f, 1f);
                _panelRect.anchorMax = new Vector2(0.5f, 1f);
                _panelRect.pivot = new Vector2(0.5f, 1f);
                _panelRect.anchoredPosition = new Vector2(0f, -14f);
                _panelRect.sizeDelta = new Vector2(476f, 70f);
            }

            _panelBg = _panelRoot.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(_panelBg, CartoonUITheme.CreamCard, pill: false, shadowOffsetY: -7f, addInkBorder: true);

            if (_isMainMenu)
                BuildMainMenuContent();
            else
                BuildLobbyHeaderContent();

            // Ensure outer ink border draws cleanly over interior child fills, with floating badge on top
            Transform border = _panelRoot.transform.Find("MB_ComicBorder");
            if (border != null) border.SetAsLastSibling();
            Transform badge = _panelRoot.transform.Find("ModeHeaderBadge");
            if (badge != null) badge.SetAsLastSibling();
        }

        private void BuildMainMenuContent()
        {
            // Small floating navy header tag perched cleanly at top-center of the card
            GameObject badgeObj = new GameObject("ModeHeaderBadge");
            badgeObj.transform.SetParent(_panelRoot.transform, false);
            RectTransform bRt = badgeObj.AddComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0.5f, 1f);
            bRt.anchorMax = new Vector2(0.5f, 1f);
            bRt.pivot = new Vector2(0.5f, 0.5f);
            bRt.anchoredPosition = new Vector2(0f, 2f);
            bRt.sizeDelta = new Vector2(216f, 38f);
            Image bImg = badgeObj.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(bImg, CartoonUITheme.NavyPanel, pill: true, shadowOffsetY: -3f, addInkBorder: true);

            CartoonUITheme.CreateComicText("ModeHeader", badgeObj.transform,
                Vector2.zero, Vector2.one, new Vector2(10f, 2f), new Vector2(-10f, -2f),
                "GAME MODE", 16f, CartoonUITheme.SunGold, TextAlignmentOptions.Center, bold: true, addShadow: false);

            // Primary glossy mode toggle pill
            CartoonUITheme.CreateComicButton(
                "ModeToggleButton", _panelRoot.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -26f), new Vector2(400f, 62f),
                CartoonUITheme.ArcadeBlue, "<   DEATHMATCH   >", 25f, Color.white,
                OnToggleModeClicked, out _modeButtonBg, out _modeButtonText, pill: true, shadowY: -5f);

            // 1. Hot Potato expandable sub-settings group
            _hotPotatoSettingsGroup = new GameObject("HotPotatoSettings");
            _hotPotatoSettingsGroup.transform.SetParent(_panelRoot.transform, false);
            RectTransform hpRt = _hotPotatoSettingsGroup.AddComponent<RectTransform>();
            hpRt.anchorMin = Vector2.zero;
            hpRt.anchorMax = Vector2.one;
            hpRt.offsetMin = Vector2.zero;
            hpRt.offsetMax = Vector2.zero;

            CartoonUITheme.CreateComicButton(
                "HotPotatoRuleButton", _hotPotatoSettingsGroup.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -100f), new Vector2(400f, 44f),
                CartoonUITheme.NavyPanelMid, "ON BOOM: ELIMINATE HOLDER", 17f, CartoonUITheme.CreamCard,
                OnToggleRuleClicked, out _, out _ruleButtonText, pill: true, shadowY: -4f);

            CartoonUITheme.CreateComicButton(
                "HotPotatoTimerButton", _hotPotatoSettingsGroup.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -152f), new Vector2(400f, 44f),
                CartoonUITheme.SunGold, "BOMB FUSE: 15s", 18f, CartoonUITheme.InkNavy,
                OnCycleTimerClicked, out _, out _timerButtonText, pill: true, shadowY: -4f);

            // 2. Crown Rush Competitive sub-settings + Live League Rank Badge
            _crownRushSettingsGroup = new GameObject("CrownRushSettings");
            _crownRushSettingsGroup.transform.SetParent(_panelRoot.transform, false);
            RectTransform crRt = _crownRushSettingsGroup.AddComponent<RectTransform>();
            crRt.anchorMin = Vector2.zero;
            crRt.anchorMax = Vector2.one;
            crRt.offsetMin = Vector2.zero;
            crRt.offsetMax = Vector2.zero;

            // Live Competitive Rank Pill
            GameObject rankObj = new GameObject("CompetitiveRankPill");
            rankObj.transform.SetParent(_crownRushSettingsGroup.transform, false);
            RectTransform rkRt = rankObj.AddComponent<RectTransform>();
            rkRt.anchorMin = new Vector2(0.5f, 1f);
            rkRt.anchorMax = new Vector2(0.5f, 1f);
            rkRt.pivot = new Vector2(0.5f, 1f);
            rkRt.anchoredPosition = new Vector2(0f, -100f);
            rkRt.sizeDelta = new Vector2(400f, 44f);
            _rankPillBg = rankObj.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(_rankPillBg, CartoonUITheme.NavyPanel, pill: true, shadowOffsetY: -3f, addInkBorder: true);
            _rankPillText = CartoonUITheme.CreateComicText("RankText", rankObj.transform,
                Vector2.zero, Vector2.one, new Vector2(14f, 0f), new Vector2(-14f, 0f),
                "BRONZE  |  1000 RP", 17f, CartoonUITheme.SunGold, TextAlignmentOptions.Center, true, false);
            Transform rkBorder = rankObj.transform.Find("MB_ComicBorder");
            if (rkBorder != null) rkBorder.SetAsLastSibling();

            // Configurable Target Score toggle (75 / 100 / 150 PTS)
            CartoonUITheme.CreateComicButton(
                "CrownTargetScoreButton", _crownRushSettingsGroup.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -152f), new Vector2(400f, 44f),
                CartoonUITheme.SunGold, "TARGET SCORE: 100 PTS", 18f, CartoonUITheme.InkNavy,
                OnCycleCrownTargetClicked, out _, out _targetScoreButtonText, pill: true, shadowY: -4f);

            _hintText = CartoonUITheme.CreateComicText(
                "ModeHint", _panelRoot.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(16f, 12f), new Vector2(-16f, 42f),
                "Classic 3-Life Arena Brawl  |  Left/Right on Play", 14.5f,
                CartoonUITheme.NavyPanel, TextAlignmentOptions.Center, bold: true, addShadow: false);
        }

        private void BuildLobbyHeaderContent()
        {
            // Left "MODE" accent pill
            GameObject tagObj = new GameObject("ModeTag");
            tagObj.transform.SetParent(_panelRoot.transform, false);
            RectTransform tagRt = tagObj.AddComponent<RectTransform>();
            tagRt.anchorMin = new Vector2(0f, 1f);
            tagRt.anchorMax = new Vector2(0f, 1f);
            tagRt.pivot = new Vector2(0f, 1f);
            tagRt.anchoredPosition = new Vector2(12f, -12f);
            tagRt.sizeDelta = new Vector2(100f, 44f);
            Image tagBg = tagObj.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(tagBg, CartoonUITheme.NavyPanel, pill: true, shadowOffsetY: -3f, addInkBorder: true);
            CartoonUITheme.CreateComicText("TagText", tagObj.transform,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                "MODE", 18f, CartoonUITheme.SunGold, TextAlignmentOptions.Center, bold: true, addShadow: false);

            // Right mode toggle pill
            CartoonUITheme.CreateComicButton(
                "ModeToggleButton", _panelRoot.transform,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-12f, -12f), new Vector2(342f, 44f),
                CartoonUITheme.ArcadeBlue, "<   DEATHMATCH   >", 21f, Color.white,
                OnToggleModeClicked, out _modeButtonBg, out _modeButtonText, pill: true, shadowY: -4f);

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
                new Vector2(12f, 10f), new Vector2(320f, 34f),
                CartoonUITheme.NavyPanelMid, "BOOM: ELIMINATE HOLDER", 15f, CartoonUITheme.CreamCard,
                OnToggleRuleClicked, out _, out _ruleButtonText, pill: true, shadowY: -3f);

            CartoonUITheme.CreateComicButton(
                "HotPotatoTimerButton", _hotPotatoSettingsGroup.transform,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-12f, 10f), new Vector2(180f, 34f),
                CartoonUITheme.SunGold, "FUSE: 15s", 16f, CartoonUITheme.InkNavy,
                OnCycleTimerClicked, out _, out _timerButtonText, pill: true, shadowY: -3f);

            // 2. Crown Rush inline row (Live Rank Pill + Target Score toggle)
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
            rkRt.sizeDelta = new Vector2(320f, 34f);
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
                new Vector2(-12f, 10f), new Vector2(180f, 34f),
                CartoonUITheme.SunGold, "GOAL: 100 PTS", 15.5f, CartoonUITheme.InkNavy,
                OnCycleCrownTargetClicked, out _, out _targetScoreButtonText, pill: true, shadowY: -3f);
        }

        public void OnToggleModeClicked()
        {
            GameModeConfig.ToggleMatchMode();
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

        private static void PlayClickSfx()
        {
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Click_SFX");
        }

        public void RefreshLabels()
        {
            MatchMode mode = GameModeConfig.CurrentMode;
            bool isHotPotato = mode == MatchMode.HotPotato;
            bool isCrownRush = mode == MatchMode.CrownRush;
            bool hasSubRows = isHotPotato || isCrownRush;

            if (_panelRect != null)
            {
                if (_isMainMenu)
                    _panelRect.sizeDelta = hasSubRows ? new Vector2(444f, 248f) : new Vector2(444f, 142f);
                else
                    _panelRect.sizeDelta = hasSubRows ? new Vector2(536f, 108f) : new Vector2(476f, 68f);
            }

            if (_modeButtonText != null)
            {
                string label = GameModeConfig.GetModeDisplayName(mode);
                _modeButtonText.text = $"<   {label}   >";
                _modeButtonText.color = isCrownRush ? CartoonUITheme.SunGold : Color.white;
            }

            if (_modeButtonBg != null)
            {
                _modeButtonBg.color = isHotPotato
                    ? CartoonUITheme.HotOrange
                    : (isCrownRush ? CartoonUITheme.RoyalPurple : CartoonUITheme.ArcadeBlue);
            }

            if (_hotPotatoSettingsGroup != null)
                _hotPotatoSettingsGroup.SetActive(isHotPotato);

            if (_crownRushSettingsGroup != null)
                _crownRushSettingsGroup.SetActive(isCrownRush);

            if (_ruleButtonText != null)
            {
                if (_isMainMenu)
                {
                    _ruleButtonText.text = GameModeConfig.HotPotatoRule == HotPotatoExplosionRule.EliminateHolder
                        ? "ON BOOM: ELIMINATE HOLDER"
                        : "ON BOOM: LOSE 1 LIFE (3 LIVES)";
                }
                else
                {
                    _ruleButtonText.text = GameModeConfig.HotPotatoRule == HotPotatoExplosionRule.EliminateHolder
                        ? "BOOM: ELIMINATE HOLDER"
                        : "BOOM: -1 LIFE (3 LIVES)";
                }
            }

            if (_timerButtonText != null)
            {
                _timerButtonText.text = _isMainMenu
                    ? $"BOMB FUSE TIMER: {GameModeConfig.HotPotatoBombDuration:0}s"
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
                int rp = rankStore.Data.rating;
                int streak = rankStore.Data.winStreak;

                _rankPillBg.color = CartoonUITheme.NavyPanel;
                _rankPillText.color = CompetitiveRankStore.GetTierColor(tier);
                _rankPillText.text = streak >= 2
                    ? $"{tierName}  {rp} RP  |  {streak}x STREAK"
                    : $"{tierName} LEAGUE  |  {rp} RP";
            }

            if (_hintText != null)
            {
                if (isHotPotato)
                    _hintText.text = "Ram rivals to pass the bomb! Falls keep it.";
                else if (isCrownRush)
                    _hintText.text = "Hold Crown +4/s, Steal +8, KO +12  |  Final 20s 2X!";
                else
                    _hintText.text = "Classic 3-Life Arena Brawl  |  Left/Right on Play";
            }
        }
    }
}
