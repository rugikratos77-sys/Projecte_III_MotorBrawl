using System.Collections.Generic;
using MotorBrawl.Core;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MotorBrawl.Visuals
{
    /// <summary>
    /// F-054 / F-056: Flicker-free runtime localization bridge.
    /// - Runs in LateUpdate at execution order +900 (strictly AFTER every gameplay/HUD Update) over a
    ///   cached list of UI texts so dynamic HUD/Lobby labels never flicker or switch infinitely between languages.
    /// - Language selection lives strictly inside the Options/Settings tab (SettingsOptionLanguage);
    ///   no floating language button is added to the Main Menu.
    /// - Enforces bounded TMP auto-sizing so both English and longer Catalan labels fit cleanly within
    ///   their buttons, pills, and headers with balanced visual proportions.
    /// </summary>
    [DefaultExecutionOrder(900)]
    public class LocalizationUIBridge : MonoBehaviour
    {
        public static LocalizationUIBridge Instance { get; private set; }

        private static bool _hookRegistered;
        private static bool _dirtyRescan = true;

        private struct OriginalTextProps
        {
            public bool AutoSize;
            public float FontSize;
            public float FontSizeMin;
            public float FontSizeMax;
            public bool WordWrap;
        }

        private TMP_Text[] _cachedTmps = System.Array.Empty<TMP_Text>();
        private Text[] _cachedLegacyTexts = System.Array.Empty<Text>();
        private readonly Dictionary<int, string> _originalTexts = new Dictionary<int, string>();
        private readonly Dictionary<int, string> _lastAppliedTexts = new Dictionary<int, string>();
        private readonly Dictionary<int, OriginalTextProps> _originalProps = new Dictionary<int, OriginalTextProps>();
        private readonly HashSet<int> _skipTextIds = new HashSet<int>();
        private readonly HashSet<int> _liveIdsBuffer = new HashSet<int>();
        private readonly List<int> _deadIdsBuffer = new List<int>();

        private float _rescanTimer;
        private Sprite _cachedTutorialEn;
        private Sprite _cachedTutorialCa;

        public static void MarkDirty()
        {
            _dirtyRescan = true;
        }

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
            ClearCaches();
        }

        private void ClearCaches()
        {
            _cachedTmps = System.Array.Empty<TMP_Text>();
            _cachedLegacyTexts = System.Array.Empty<Text>();
            _originalTexts.Clear();
            _lastAppliedTexts.Clear();
            _originalProps.Clear();
            _skipTextIds.Clear();
        }

        private void HandleSceneLoaded(Scene scene)
        {
            ClearCaches();

            // Clean up any legacy floating Main Menu language canvas if ever present
            GameObject legacyCanvas = GameObject.Find("LocalizationMenuCanvas");
            if (legacyCanvas != null)
                Destroy(legacyCanvas);

            EnsureSettingsLanguageRows();
            ApplyLocalizedTutorialSprite();
            RescanUITexts();
            TranslateCachedUI(forceAll: true);
        }

        private void HandleLanguageChanged(GameLanguage newLang)
        {
            EnsureSettingsLanguageRows();
            ApplyLocalizedTutorialSprite();
            RescanUITexts();
            TranslateCachedUI(forceAll: true);
        }

        private void ApplyLocalizedTutorialSprite()
        {
            TutorialWindow tut = FindObjectOfType<TutorialWindow>(true);
            if (tut == null) return;
            Image img = tut.GetComponent<Image>();
            if (img == null) return;

            if (_cachedTutorialEn == null)
                _cachedTutorialEn = Resources.Load<Sprite>("Sprites/UIImages/HUD/Tutorial");
            if (_cachedTutorialCa == null)
                _cachedTutorialCa = Resources.Load<Sprite>("Sprites/UIImages/HUD/Tutorial_ca");

            Sprite target = LocalizationManager.IsCatalan
                ? (_cachedTutorialCa != null ? _cachedTutorialCa : _cachedTutorialEn)
                : _cachedTutorialEn;
            if (target != null && img.sprite != target)
                img.sprite = target;
        }

        private void LateUpdate()
        {
            _rescanTimer -= Time.unscaledDeltaTime;
            if (_dirtyRescan || _rescanTimer <= 0f)
            {
                _dirtyRescan = false;
                _rescanTimer = 1.5f;
                RescanUITexts();
            }

            TranslateCachedUI(forceAll: false);
        }

        /// <summary>
        /// Public refresh entry point (also invoked by automated tests after toggling language or opening modals).
        /// </summary>
        public void TranslateAllActiveUI()
        {
            EnsureSettingsLanguageRows();
            RescanUITexts();
            TranslateCachedUI(forceAll: true);
        }

        private void EnsureSettingsLanguageRows()
        {
            SettingsMenuScript[] menus = FindObjectsOfType<SettingsMenuScript>(true);
            for (int i = 0; i < menus.Length; i++)
            {
                SettingsMenuScript sm = menus[i];
                if (sm == null) continue;
                SettingsOptionLanguage opt = SettingsOptionLanguage.EnsureAttached(sm.transform);
                if (opt != null && opt.ValueText != null)
                    _skipTextIds.Add(opt.ValueText.GetInstanceID());
            }
        }

        private void RescanUITexts()
        {
            _cachedTmps = FindObjectsOfType<TMP_Text>(true);
            _cachedLegacyTexts = FindObjectsOfType<Text>(true);

            // Rebuild skip list for SettingsOptionLanguage values & user-editable TMP_InputFields
            _skipTextIds.Clear();
            SettingsOptionLanguage[] langOpts = FindObjectsOfType<SettingsOptionLanguage>(true);
            for (int i = 0; i < langOpts.Length; i++)
            {
                if (langOpts[i] != null && langOpts[i].ValueText != null)
                    _skipTextIds.Add(langOpts[i].ValueText.GetInstanceID());
            }

            TMP_InputField[] inputs = FindObjectsOfType<TMP_InputField>(true);
            for (int i = 0; i < inputs.Length; i++)
            {
                if (inputs[i] != null && inputs[i].textComponent != null)
                    _skipTextIds.Add(inputs[i].textComponent.GetInstanceID());
            }

            if (_originalTexts.Count > 256)
            {
                _liveIdsBuffer.Clear();
                for (int i = 0; i < _cachedTmps.Length; i++)
                    if (_cachedTmps[i] != null) _liveIdsBuffer.Add(_cachedTmps[i].GetInstanceID());
                for (int i = 0; i < _cachedLegacyTexts.Length; i++)
                    if (_cachedLegacyTexts[i] != null) _liveIdsBuffer.Add(_cachedLegacyTexts[i].GetInstanceID());

                _deadIdsBuffer.Clear();
                foreach (int id in _originalTexts.Keys)
                    if (!_liveIdsBuffer.Contains(id)) _deadIdsBuffer.Add(id);
                for (int i = 0; i < _deadIdsBuffer.Count; i++)
                {
                    int deadId = _deadIdsBuffer[i];
                    _originalTexts.Remove(deadId);
                    _lastAppliedTexts.Remove(deadId);
                    _originalProps.Remove(deadId);
                }
            }
        }

        private void TranslateCachedUI(bool forceAll)
        {
            bool isCatalan = LocalizationManager.IsCatalan;

            // 1. Cached TMP_Text pass (runs in LateUpdate AFTER all Update() HUD writers -> zero flicker!)
            for (int i = 0; i < _cachedTmps.Length; i++)
            {
                TMP_Text t = _cachedTmps[i];
                if (t == null) continue;
                if (!forceAll && !t.gameObject.activeInHierarchy) continue;

                int id = t.GetInstanceID();
                if (_skipTextIds.Contains(id)) continue;

                string cur = t.text;
                if (string.IsNullOrEmpty(cur)) continue;

                bool hasApplied = _lastAppliedTexts.TryGetValue(id, out string lastApplied);
                if (!forceAll && hasApplied && cur == lastApplied)
                    continue;

                if (!_originalProps.ContainsKey(id))
                {
                    _originalProps[id] = new OriginalTextProps
                    {
                        AutoSize = t.enableAutoSizing,
                        FontSize = t.fontSize,
                        FontSizeMin = t.fontSizeMin,
                        FontSizeMax = t.fontSizeMax,
                        WordWrap = t.enableWordWrapping
                    };
                }

                string sourceEnglish;
                if (!_originalTexts.TryGetValue(id, out sourceEnglish))
                {
                    sourceEnglish = cur;
                    _originalTexts[id] = sourceEnglish;
                }
                else if (hasApplied && cur != lastApplied)
                {
                    // A gameplay/UI script dynamically wrote a new text value on this frame
                    sourceEnglish = cur;
                    _originalTexts[id] = sourceEnglish;
                }

                string desired = LocalizationManager.TranslateText(sourceEnglish);
                if (ShouldForceButtonUppercase(t, desired) || IsPlainAllCaps(sourceEnglish))
                    desired = desired.ToUpperInvariant();
                _lastAppliedTexts[id] = desired;
                if (cur != desired)
                    t.text = desired;

                ApplyProportionGuard(t, id, sourceEnglish, desired, isCatalan);
            }

            // 2. Cached legacy UnityEngine.UI.Text pass
            for (int i = 0; i < _cachedLegacyTexts.Length; i++)
            {
                Text t = _cachedLegacyTexts[i];
                if (t == null) continue;
                if (!forceAll && !t.gameObject.activeInHierarchy) continue;

                int id = t.GetInstanceID();
                string cur = t.text;
                if (string.IsNullOrEmpty(cur)) continue;

                bool hasApplied = _lastAppliedTexts.TryGetValue(id, out string lastApplied);
                if (!forceAll && hasApplied && cur == lastApplied)
                    continue;

                string sourceEnglish;
                if (!_originalTexts.TryGetValue(id, out sourceEnglish))
                {
                    sourceEnglish = cur;
                    _originalTexts[id] = sourceEnglish;
                }
                else if (hasApplied && cur != lastApplied)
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

        /// <summary>
        /// F-087: Guarantees consistent ALL-CAPS typography on every UI button label across EN and CA
        /// without touching multi-line card descriptions or rich-text formatted rows.
        /// </summary>
        private static bool IsPlainAllCaps(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('<') >= 0) return false;
            bool hasLetter = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (char.IsLetter(c))
                {
                    hasLetter = true;
                    if (char.IsLower(c)) return false;
                }
            }
            return hasLetter;
        }

        private static bool ShouldForceButtonUppercase(TMP_Text t, string text)
        {
            if (t == null || string.IsNullOrEmpty(text) || text.IndexOf('<') >= 0)
                return false;
            Transform parent = t.transform.parent;
            if (parent == null) return false;
            if (parent.GetComponent<Button>() == null) return false;
            string pName = parent.name;
            if (pName.StartsWith("ModeCard_") || pName.StartsWith("ServerRow_") || pName.StartsWith("CampaignCard_") || pName.StartsWith("HatCard_"))
                return false;
            return true;
        }

        private void ApplyProportionGuard(TMP_Text t, int id, string sourceEnglish, string desired, bool isCatalan)
        {
            if (!_originalProps.TryGetValue(id, out OriginalTextProps orig))
                return;

            // Leave already-configured auto-sized texts cleanly on their own tuned min/max bounds
            if (orig.AutoSize)
                return;

            // Only apply bounded auto-sizing to 2D UI TextMeshProUGUI (not 3D world-space TextMeshPro meshes)
            if (!(t is TextMeshProUGUI))
                return;

            bool needsShrinkGuard = isCatalan && desired != null && sourceEnglish != null && desired.Length > sourceEnglish.Length;
            if (needsShrinkGuard)
            {
                float maxSize = Mathf.Max(10f, orig.FontSize);
                float minSize = Mathf.Clamp(maxSize * 0.62f, 10f, maxSize);
                t.enableAutoSizing = true;
                t.fontSizeMax = maxSize;
                t.fontSizeMin = minSize;
            }
            else if (!isCatalan && t.enableAutoSizing != orig.AutoSize)
            {
                t.enableAutoSizing = orig.AutoSize;
                t.fontSize = orig.FontSize;
                t.fontSizeMin = orig.FontSizeMin;
                t.fontSizeMax = orig.FontSizeMax;
                t.enableWordWrapping = orig.WordWrap;
            }
        }
    }
}
