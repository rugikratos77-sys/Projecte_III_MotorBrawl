using System.Collections.Generic;
using MotorBrawl.Core;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MotorBrawl.Visuals
{
    /// <summary>
    /// F-054: Runtime localization bridge & language selector UI.
    /// - Adds a one-click Language toggle button ("LANGUAGE: ENGLISH" / "IDIOMA: CATALÀ") on the Main Menu
    ///   AND inside every Settings panel (Main Menu Settings & Pause Settings).
    /// - Translates all active TMP_Text & legacy UI.Text elements live across every scene & modal
    ///   without touching scene YAML, preserving lossless round-tripping between English and Catalan.
    /// </summary>
    public class LocalizationUIBridge : MonoBehaviour
    {
        public static LocalizationUIBridge Instance { get; private set; }

        private static bool _hookRegistered;

        private GameObject _menuLangCanvas;
        private TextMeshProUGUI _menuLangBtnText;
        private Image _menuLangBtnBg;

        private readonly List<TextMeshProUGUI> _settingsLangBtnTexts = new List<TextMeshProUGUI>();
        private readonly Dictionary<int, string> _originalTexts = new Dictionary<int, string>();
        private readonly Dictionary<int, string> _lastAppliedTexts = new Dictionary<int, string>();

        private float _refreshTimer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterSceneHook()
        {
            if (_hookRegistered) return;
            _hookRegistered = true;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            LocalizationManager.EnsureLoaded();
            if (Instance == null)
            {
                GameObject host = new GameObject("LocalizationUIBridge");
                Instance = host.AddComponent<LocalizationUIBridge>();
            }
            Instance.HandleSceneLoaded(scene);
        }

        private void OnEnable()
        {
            LocalizationManager.OnLanguageChanged += HandleLanguageChanged;
        }

        private void OnDisable()
        {
            LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_menuLangCanvas != null) Destroy(_menuLangCanvas);
            _originalTexts.Clear();
            _lastAppliedTexts.Clear();
            _settingsLangBtnTexts.Clear();
        }

        private void HandleSceneLoaded(Scene scene)
        {
            _originalTexts.Clear();
            _lastAppliedTexts.Clear();
            _settingsLangBtnTexts.Clear();

            if (_menuLangCanvas != null)
            {
                Destroy(_menuLangCanvas);
                _menuLangCanvas = null;
                _menuLangBtnText = null;
                _menuLangBtnBg = null;
            }

            if (scene.name == "Menu")
                BuildMainMenuLanguageButton();

            AttachLanguageToggleToSettingsMenus();
            RefreshLanguageButtons();
            TranslateAllActiveUI();
        }

        private void HandleLanguageChanged(GameLanguage newLang)
        {
            RefreshLanguageButtons();
            TranslateAllActiveUI();
        }

        private void Update()
        {
            _refreshTimer -= Time.unscaledDeltaTime;
            if (_refreshTimer <= 0f)
            {
                _refreshTimer = 0.18f;
                AttachLanguageToggleToSettingsMenus();
                TranslateAllActiveUI();
            }
        }

        public void OnToggleLanguageClicked()
        {
            LocalizationManager.ToggleLanguage(savePreference: true);
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Hover_SFX");
        }

        private void BuildMainMenuLanguageButton()
        {
            CartoonUITheme.RefreshFontCache();

            _menuLangCanvas = new GameObject("LocalizationMenuCanvas");
            Canvas canvas = _menuLangCanvas.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 21; // Below Mode Select / Online / Settings modals (22+)

            CanvasScaler scaler = _menuLangCanvas.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            _menuLangCanvas.AddComponent<GraphicRaycaster>();

            CartoonUITheme.CreateComicButton(
                "LanguageQuickButton",
                _menuLangCanvas.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(26f, -24f), new Vector2(248f, 48f),
                CartoonUITheme.NavyPanel,
                LocalizationManager.Get("ui.language_label", "LANGUAGE: ENGLISH"),
                17.5f,
                CartoonUITheme.SunGold,
                OnToggleLanguageClicked,
                out _menuLangBtnBg,
                out _menuLangBtnText,
                pill: true,
                shadowY: -4f);
        }

        private void AttachLanguageToggleToSettingsMenus()
        {
            SettingsMenuScript[] menus = FindObjectsOfType<SettingsMenuScript>(true);
            for (int i = 0; i < menus.Length; i++)
            {
                SettingsMenuScript sm = menus[i];
                if (sm == null) continue;
                if (sm.transform.Find("SettingsLanguageButton") != null) continue;

                CartoonUITheme.RefreshFontCache();
                CartoonUITheme.CreateComicButton(
                    "SettingsLanguageButton",
                    sm.transform,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 18f), new Vector2(310f, 46f),
                    CartoonUITheme.ArcadeBlue,
                    LocalizationManager.Get("ui.language_label", "LANGUAGE: ENGLISH"),
                    18f,
                    Color.white,
                    OnToggleLanguageClicked,
                    out _,
                    out TextMeshProUGUI btnText,
                    pill: true,
                    shadowY: -4f);

                if (btnText != null)
                    _settingsLangBtnTexts.Add(btnText);
            }
        }

        private void RefreshLanguageButtons()
        {
            string label = LocalizationManager.Get("ui.language_label", "LANGUAGE: ENGLISH");
            if (_menuLangBtnText != null)
                _menuLangBtnText.text = label;
            if (_menuLangBtnBg != null)
                _menuLangBtnBg.color = LocalizationManager.IsCatalan ? CartoonUITheme.HotCrimson : CartoonUITheme.NavyPanel;

            for (int i = _settingsLangBtnTexts.Count - 1; i >= 0; i--)
            {
                if (_settingsLangBtnTexts[i] == null)
                {
                    _settingsLangBtnTexts.RemoveAt(i);
                    continue;
                }
                _settingsLangBtnTexts[i].text = label;
            }
        }

        public void TranslateAllActiveUI()
        {
            // Keep our own language toggle buttons synced directly via JSON key
            RefreshLanguageButtons();

            // 1. Translate all TMP_Text components (including inactive modals so opening them is already localized!)
            TMP_Text[] tmps = FindObjectsOfType<TMP_Text>(true);
            for (int i = 0; i < tmps.Length; i++)
            {
                TMP_Text t = tmps[i];
                if (t == null) continue;
                if (IsOwnLanguageButtonText(t)) continue;

                int id = t.GetInstanceID();
                string cur = t.text;
                if (string.IsNullOrEmpty(cur)) continue;

                if (!_originalTexts.TryGetValue(id, out string sourceEnglish))
                {
                    sourceEnglish = cur;
                    _originalTexts[id] = sourceEnglish;
                }
                else if (_lastAppliedTexts.TryGetValue(id, out string lastApplied) && cur != lastApplied)
                {
                    // Another gameplay script dynamically updated the text (e.g. "LAP 2 / 3" or "PLAYER 1 WINS!")
                    sourceEnglish = cur;
                    _originalTexts[id] = sourceEnglish;
                }

                string desired = LocalizationManager.TranslateText(sourceEnglish);
                _lastAppliedTexts[id] = desired;
                if (cur != desired)
                    t.text = desired;
            }

            // 2. Translate any legacy UnityEngine.UI.Text components
            Text[] legacyTexts = FindObjectsOfType<Text>(true);
            for (int i = 0; i < legacyTexts.Length; i++)
            {
                Text t = legacyTexts[i];
                if (t == null) continue;

                int id = t.GetInstanceID();
                string cur = t.text;
                if (string.IsNullOrEmpty(cur)) continue;

                if (!_originalTexts.TryGetValue(id, out string sourceEnglish))
                {
                    sourceEnglish = cur;
                    _originalTexts[id] = sourceEnglish;
                }
                else if (_lastAppliedTexts.TryGetValue(id, out string lastApplied) && cur != lastApplied)
                {
                    sourceEnglish = cur;
                    _originalTexts[id] = sourceEnglish;
                }

                string desired = LocalizationManager.TranslateText(sourceEnglish);
                _lastAppliedTexts[id] = desired;
                if (cur != desired)
                    t.text = desired;
            }
        }

        private bool IsOwnLanguageButtonText(TMP_Text t)
        {
            if (t == _menuLangBtnText) return true;
            for (int i = 0; i < _settingsLangBtnTexts.Count; i++)
                if (_settingsLangBtnTexts[i] == t) return true;
            return false;
        }
    }
}
