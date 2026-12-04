using MotorBrawl.Core;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MotorBrawl.HotPotato
{
    /// <summary>
    /// Adds a clean, interactive Game Mode selector panel to the Main Menu
    /// (Deathmatch vs Hot Potato, plus Hot Potato explosion rule & bomb timer)
    /// and a compact mode toggle pill to Current Building Scene.
    /// Supports both mouse clicks and keyboard/gamepad Left/Right switching on Play.
    /// </summary>
    public class MainMenuModeSelectorUI : MonoBehaviour
    {
        private GameObject _canvasObj;
        private GameObject _panelRoot;
        private TextMeshProUGUI _modeButtonText;
        private Image _modeButtonBg;
        private GameObject _hotPotatoSettingsGroup;
        private TextMeshProUGUI _ruleButtonText;
        private TextMeshProUGUI _timerButtonText;
        private TextMeshProUGUI _hintText;

        private MainMenuManageInputs _mainMenuInputs;
        private GlobalMenuInputs _globalInputs;
        private bool _isMainMenu;

        private static readonly Color DeathmatchAccent = new Color(0.18f, 0.48f, 0.85f, 0.94f);
        private static readonly Color HotPotatoAccent = new Color(0.88f, 0.28f, 0.12f, 0.94f);
        private static readonly Color SecondaryButtonColor = new Color(0.20f, 0.20f, 0.26f, 0.92f);

        private void Start()
        {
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
        }

        private void OnDestroy()
        {
            GameModeConfig.OnConfigChanged -= RefreshLabels;
            if (_canvasObj != null) Destroy(_canvasObj);
        }

        private void Update()
        {
            if (!_isMainMenu || _panelRoot == null) return;

            // Hide when Settings or Credits overlay is open so it never overlaps submenus
            bool show = _mainMenuInputs == null || _mainMenuInputs.menuState == MainMenuManageInputs.MenuState.MAIN;
            if (_panelRoot.activeSelf != show)
                _panelRoot.SetActive(show);

            // Allow keyboard/gamepad Left/Right while highlighting Play (index 0) to toggle mode seamlessly
            if (show && _mainMenuInputs != null && _globalInputs != null && _mainMenuInputs.mainIdx == 0)
            {
                if (_globalInputs.RightPressed || _globalInputs.LeftPressed)
                {
                    OnToggleModeClicked();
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
            _canvasObj.AddComponent<GraphicRaycaster>();

            _panelRoot = new GameObject("GameModePanel");
            _panelRoot.transform.SetParent(_canvasObj.transform, false);
            RectTransform panelRect = _panelRoot.AddComponent<RectTransform>();

            if (_isMainMenu)
            {
                // Bottom-right corner of Main Menu — cleanly separated from Play/Settings/Credits/Exit
                panelRect.anchorMin = new Vector2(1f, 0f);
                panelRect.anchorMax = new Vector2(1f, 0f);
                panelRect.pivot = new Vector2(1f, 0f);
                panelRect.anchoredPosition = new Vector2(-42f, 42f);
                panelRect.sizeDelta = new Vector2(410f, 250f);
            }
            else
            {
                // Compact top-center badge inside Current Building Scene
                panelRect.anchorMin = new Vector2(0.5f, 1f);
                panelRect.anchorMax = new Vector2(0.5f, 1f);
                panelRect.pivot = new Vector2(0.5f, 1f);
                panelRect.anchoredPosition = new Vector2(0f, -12f);
                panelRect.sizeDelta = new Vector2(460f, 108f);
            }

            Image panelBg = _panelRoot.AddComponent<Image>();
            panelBg.color = new Color(0.08f, 0.09f, 0.13f, 0.84f);

            // Header label
            GameObject titleObj = CreateTextObject("ModeHeader", _panelRoot.transform,
                _isMainMenu ? "GAME MODE" : "MATCH MODE (CLICK TO CHANGE)",
                _isMainMenu ? 20f : 16f, new Color(0.85f, 0.88f, 0.95f, 0.9f), TextAlignmentOptions.Center);
            RectTransform titleRect = titleObj.GetComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0f, 1f);
            titleRect.anchorMax = new Vector2(1f, 1f);
            titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.anchoredPosition = new Vector2(0f, -8f);
            titleRect.sizeDelta = new Vector2(-20f, 28f);

            // Main Mode Toggle Button
            Button modeBtn = CreateButton("ModeToggleButton", _panelRoot.transform,
                new Vector2(0.5f, 1f), new Vector2(0f, _isMainMenu ? -42f : -36f),
                new Vector2(_isMainMenu ? 366f : 420f, _isMainMenu ? 58f : 42f),
                out _modeButtonBg, out _modeButtonText);
            modeBtn.onClick.AddListener(OnToggleModeClicked);

            // Hot Potato sub-settings container
            _hotPotatoSettingsGroup = new GameObject("HotPotatoSettings");
            _hotPotatoSettingsGroup.transform.SetParent(_panelRoot.transform, false);
            RectTransform hpRect = _hotPotatoSettingsGroup.AddComponent<RectTransform>();
            hpRect.anchorMin = Vector2.zero;
            hpRect.anchorMax = Vector2.one;
            hpRect.offsetMin = Vector2.zero;
            hpRect.offsetMax = Vector2.zero;

            if (_isMainMenu)
            {
                Button ruleBtn = CreateButton("HotPotatoRuleButton", _hotPotatoSettingsGroup.transform,
                    new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(366f, 44f),
                    out Image ruleBg, out _ruleButtonText);
                ruleBg.color = SecondaryButtonColor;
                ruleBtn.onClick.AddListener(OnToggleRuleClicked);

                Button timerBtn = CreateButton("HotPotatoTimerButton", _hotPotatoSettingsGroup.transform,
                    new Vector2(0.5f, 1f), new Vector2(0f, -162f), new Vector2(366f, 42f),
                    out Image timerBg, out _timerButtonText);
                timerBg.color = SecondaryButtonColor;
                timerBtn.onClick.AddListener(OnCycleTimerClicked);

                GameObject hintObj = CreateTextObject("ModeHint", _panelRoot.transform,
                    "Click or press Left/Right on Play", 15f, new Color(0.75f, 0.78f, 0.84f, 0.85f), TextAlignmentOptions.Center);
                RectTransform hintRect = hintObj.GetComponent<RectTransform>();
                hintRect.anchorMin = new Vector2(0f, 0f);
                hintRect.anchorMax = new Vector2(1f, 0f);
                hintRect.pivot = new Vector2(0.5f, 0f);
                hintRect.anchoredPosition = new Vector2(0f, 10f);
                hintRect.sizeDelta = new Vector2(-20f, 24f);
                _hintText = hintObj.GetComponent<TextMeshProUGUI>();
            }
            else
            {
                Button ruleBtn = CreateButton("HotPotatoRuleButton", _hotPotatoSettingsGroup.transform,
                    new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(420f, 24f),
                    out Image ruleBg, out _ruleButtonText);
                ruleBg.color = new Color(0.18f, 0.14f, 0.16f, 0.9f);
                _ruleButtonText.fontSize = 15f;
                ruleBtn.onClick.AddListener(OnToggleRuleClicked);
            }
        }

        private static Button CreateButton(
            string name,
            Transform parent,
            Vector2 anchorPivot,
            Vector2 anchoredPos,
            Vector2 size,
            out Image bgImage,
            out TextMeshProUGUI labelText)
        {
            GameObject btnObj = new GameObject(name);
            btnObj.transform.SetParent(parent, false);
            RectTransform rt = btnObj.AddComponent<RectTransform>();
            rt.anchorMin = anchorPivot;
            rt.anchorMax = anchorPivot;
            rt.pivot = anchorPivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            bgImage = btnObj.AddComponent<Image>();
            bgImage.color = DeathmatchAccent;

            Button btn = btnObj.AddComponent<Button>();
            btn.targetGraphic = bgImage;

            GameObject textObj = CreateTextObject("Label", btnObj.transform, "", 22f, Color.white, TextAlignmentOptions.Center);
            RectTransform textRt = textObj.GetComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(8f, 2f);
            textRt.offsetMax = new Vector2(-8f, -2f);
            labelText = textObj.GetComponent<TextMeshProUGUI>();
            labelText.fontStyle = FontStyles.Bold;

            return btn;
        }

        private static GameObject CreateTextObject(
            string name,
            Transform parent,
            string content,
            float fontSize,
            Color color,
            TextAlignmentOptions alignment)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.AddComponent<RectTransform>();
            TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
            tmp.text = content;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = alignment;
            return obj;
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

        private static void PlayClickSfx()
        {
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Click_SFX");
        }

        public void RefreshLabels()
        {
            bool isHotPotato = GameModeConfig.IsHotPotato;

            if (_modeButtonText != null)
            {
                _modeButtonText.text = isHotPotato ? "<  HOT POTATO  >" : "<  DEATHMATCH  >";
            }

            if (_modeButtonBg != null)
            {
                _modeButtonBg.color = isHotPotato ? HotPotatoAccent : DeathmatchAccent;
            }

            if (_hotPotatoSettingsGroup != null)
            {
                _hotPotatoSettingsGroup.SetActive(isHotPotato);
            }

            if (_ruleButtonText != null)
            {
                string ruleLabel = GameModeConfig.HotPotatoRule == HotPotatoExplosionRule.EliminateHolder
                    ? "On Boom: Eliminate Holder"
                    : "On Boom: Lose 1 Life (3 Lives)";
                _ruleButtonText.text = ruleLabel;
            }

            if (_timerButtonText != null)
            {
                _timerButtonText.text = $"Bomb Timer: {GameModeConfig.HotPotatoBombDuration:0}s";
            }

            if (_hintText != null)
            {
                _hintText.text = isHotPotato
                    ? "Ram rivals to pass the bomb! Falls keep it."
                    : "Classic 3-life arena brawl. Left/Right toggles.";
            }
        }
    }
}
