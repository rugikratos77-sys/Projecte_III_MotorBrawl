using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace MotorBrawl.Core
{
    public enum GameLanguage
    {
        English = 0,
        Catalan = 1
    }

    [Serializable]
    internal sealed class LocalizationEntryJson
    {
        public string key;
        public string value;
    }

    [Serializable]
    internal sealed class LocalizationTableJson
    {
        public string languageCode;
        public string displayName;
        public LocalizationEntryJson[] entries;
    }

    /// <summary>
    /// F-054: JSON-backed localization manager supporting English ("en.json") and Catalan ("ca.json").
    /// - Automatically defaults to Catalan when the player's OS system language is SystemLanguage.Catalan
    ///   (and no manual language choice has been saved yet).
    /// - Loads translations strictly from separate Resources/Localization/{code}.json files.
    /// - Supports both explicit key lookup (Get) and live dynamic UI phrase translation (TranslateText).
    /// </summary>
    public static class LocalizationManager
    {
        public const string LanguagePrefKey = "MotorBrawl_Language_v1";

        public static event Action<GameLanguage> OnLanguageChanged;

        private static bool _loaded;
        private static GameLanguage _currentLanguage = GameLanguage.English;
        private static readonly Dictionary<GameLanguage, Dictionary<string, string>> _tables =
            new Dictionary<GameLanguage, Dictionary<string, string>>();

        private static readonly Regex PlayerWinsRaceRx = new Regex(@"^PLAYER\s+(\d+)\s+WINS THE RACE!$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex PlayerWinsKoRx = new Regex(@"^PLAYER\s+(\d+)\s+WINS BY KO!$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex PlayerWinsRx = new Regex(@"^Player\s+(\d+)\s+Wins!$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex LapCounterRx = new Regex(@"^LAP\s+(\d+)\s*/\s*(\d+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex LapPopRx = new Regex(@"^P(\d+):\s+LAP\s+(\d+)\s*/\s*(\d+)!$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex FinalLapPopRx = new Regex(@"^P(\d+):\s+FINAL LAP!!$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex AiBotsRx = new Regex(@"^AI BOTS:\s*(\d+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex TargetScoreRx = new Regex(@"^TARGET SCORE:\s*(\d+)\s*PTS$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex PlayModeBtnRx = new Regex(@"^PLAY\s+(.+?)\s*\((.+?)\)\s*>$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex ModePrefixRx = new Regex(@"^MODE:\s*(.+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex PlayerSlotRx = new Regex(@"^PLAYER\s+(\d+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public static GameLanguage CurrentLanguage
        {
            get
            {
                EnsureLoaded();
                return _currentLanguage;
            }
        }

        public static bool IsCatalan => CurrentLanguage == GameLanguage.Catalan;

        public static string GetLanguageCode(GameLanguage language)
        {
            return language == GameLanguage.Catalan ? "ca" : "en";
        }

        /// <summary>
        /// Deterministic language resolution rule (F-054):
        /// 1. If a saved user preference ("ca" or "en") exists, respect it.
        /// 2. Otherwise, if the OS system language is SystemLanguage.Catalan, default to Catalan!
        /// 3. Otherwise default to English.
        /// </summary>
        public static GameLanguage ResolveInitialLanguage(SystemLanguage systemLanguage, string savedCode)
        {
            if (!string.IsNullOrWhiteSpace(savedCode))
            {
                string trimmed = savedCode.Trim().ToLowerInvariant();
                if (trimmed == "ca" || trimmed == "catalan") return GameLanguage.Catalan;
                if (trimmed == "en" || trimmed == "english") return GameLanguage.English;
            }
            return systemLanguage == SystemLanguage.Catalan ? GameLanguage.Catalan : GameLanguage.English;
        }

        public static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;

            string saved = PlayerPrefs.GetString(LanguagePrefKey, "");
            // During automated headless batchmode tests without an explicit saved pref, stay deterministic on English
            // unless tests explicitly invoke SetLanguage / InitializeFromSystemLanguage.
            SystemLanguage osLang = Application.isBatchMode ? SystemLanguage.English : Application.systemLanguage;
            _currentLanguage = ResolveInitialLanguage(osLang, saved);

            LoadLanguageTable(GameLanguage.English);
            LoadLanguageTable(GameLanguage.Catalan);
        }

        /// <summary>
        /// Re-evaluates the active language from an OS SystemLanguage when no user override is saved (also used by tests).
        /// </summary>
        public static void InitializeFromSystemLanguage(SystemLanguage systemLanguage, string savedCode = null)
        {
            _loaded = true;
            LoadLanguageTable(GameLanguage.English);
            LoadLanguageTable(GameLanguage.Catalan);
            GameLanguage resolved = ResolveInitialLanguage(systemLanguage, savedCode);
            bool changed = _currentLanguage != resolved;
            _currentLanguage = resolved;
            if (changed)
                OnLanguageChanged?.Invoke(_currentLanguage);
        }

        public static void SetLanguage(GameLanguage language, bool savePreference = true)
        {
            EnsureLoaded();
            LoadLanguageTable(language);
            bool changed = _currentLanguage != language;
            _currentLanguage = language;
            if (savePreference)
            {
                PlayerPrefs.SetString(LanguagePrefKey, GetLanguageCode(language));
                PlayerPrefs.Save();
            }
            if (changed)
                OnLanguageChanged?.Invoke(_currentLanguage);
        }

        public static GameLanguage ToggleLanguage(bool savePreference = true)
        {
            GameLanguage next = CurrentLanguage == GameLanguage.Catalan ? GameLanguage.English : GameLanguage.Catalan;
            SetLanguage(next, savePreference);
            return next;
        }

        public static void ResetToEnglishForTests()
        {
            _loaded = true;
            LoadLanguageTable(GameLanguage.English);
            LoadLanguageTable(GameLanguage.Catalan);
            PlayerPrefs.DeleteKey(LanguagePrefKey);
            bool changed = _currentLanguage != GameLanguage.English;
            _currentLanguage = GameLanguage.English;
            if (changed)
                OnLanguageChanged?.Invoke(_currentLanguage);
        }

        public static bool HasLoadedTable(GameLanguage language)
        {
            EnsureLoaded();
            return _tables.TryGetValue(language, out var dict) && dict != null && dict.Count > 0;
        }

        public static int GetEntryCount(GameLanguage language)
        {
            EnsureLoaded();
            return _tables.TryGetValue(language, out var dict) && dict != null ? dict.Count : 0;
        }

        public static string Get(string key, string fallback = null)
        {
            EnsureLoaded();
            if (string.IsNullOrEmpty(key)) return fallback ?? "";

            if (_tables.TryGetValue(_currentLanguage, out var active) && active.TryGetValue(key, out string val))
                return val;
            if (_tables.TryGetValue(GameLanguage.English, out var en) && en.TryGetValue(key, out string enVal))
                return enVal;
            return fallback ?? key;
        }

        /// <summary>
        /// Translates any English UI string or explicit key into the active language using the loaded JSON table,
        /// preserving dynamic numeric templates (laps, player numbers, scores, AI bot counts, and mode buttons).
        /// </summary>
        public static string TranslateText(string sourceEnglish)
        {
            EnsureLoaded();
            if (string.IsNullOrEmpty(sourceEnglish)) return sourceEnglish;
            if (_currentLanguage == GameLanguage.English)
            {
                // Resolve explicit dotted keys like "ui.language_label" even in English
                if (_tables.TryGetValue(GameLanguage.English, out var enDict) && enDict.TryGetValue(sourceEnglish, out string enHit))
                    return enHit;
                return sourceEnglish;
            }

            if (_tables.TryGetValue(_currentLanguage, out var dict))
            {
                if (dict.TryGetValue(sourceEnglish, out string exact))
                    return exact;

                string trimmed = sourceEnglish.Trim();
                if (trimmed.Length != sourceEnglish.Length && dict.TryGetValue(trimmed, out string exactTrim))
                    return exactTrim;
            }

            // Dynamic formatted templates (backed by JSON word entries!)
            Match m;
            if ((m = PlayerWinsRaceRx.Match(sourceEnglish)).Success)
                return $"{Get("word.player", "PLAYER")} {m.Groups[1].Value} {Get("word.wins_race", "WINS THE RACE!")}";
            if ((m = PlayerWinsKoRx.Match(sourceEnglish)).Success)
                return $"{Get("word.player", "PLAYER")} {m.Groups[1].Value} {Get("word.wins_ko", "WINS BY KO!")}";
            if ((m = PlayerWinsRx.Match(sourceEnglish)).Success)
                return $"{Get("word.player", "PLAYER")} {m.Groups[1].Value} {Get("word.wins", "WINS!")}";
            if ((m = LapCounterRx.Match(sourceEnglish)).Success)
                return $"{Get("word.lap", "LAP")} {m.Groups[1].Value} / {m.Groups[2].Value}";
            if ((m = LapPopRx.Match(sourceEnglish)).Success)
                return $"P{m.Groups[1].Value}: {Get("word.lap", "LAP")} {m.Groups[2].Value} / {m.Groups[3].Value}!";
            if ((m = FinalLapPopRx.Match(sourceEnglish)).Success)
                return $"P{m.Groups[1].Value}: {Get("word.final_lap", "FINAL LAP!!")}";
            if ((m = AiBotsRx.Match(sourceEnglish)).Success)
                return $"{Get("word.ai_bots", "AI BOTS")}: {m.Groups[1].Value}";
            if ((m = TargetScoreRx.Match(sourceEnglish)).Success)
                return $"{Get("word.target_score", "TARGET SCORE")}: {m.Groups[1].Value} PTS";
            if ((m = ModePrefixRx.Match(sourceEnglish)).Success)
                return $"{Get("word.mode", "MODE")}: {TranslateText(m.Groups[1].Value.Trim())}";
            if ((m = PlayerSlotRx.Match(sourceEnglish)).Success)
                return $"{Get("word.player", "PLAYER")} {m.Groups[1].Value}";
            if ((m = PlayModeBtnRx.Match(sourceEnglish)).Success)
            {
                string modeTr = TranslateText(m.Groups[1].Value.Trim());
                string mapTr = TranslateText(m.Groups[2].Value.Trim());
                return $"{Get("PLAY", "PLAY")} {modeTr} ({mapTr}) >";
            }

            return sourceEnglish;
        }

        public static bool LoadFromJsonText(GameLanguage language, string jsonText)
        {
            if (string.IsNullOrWhiteSpace(jsonText)) return false;
            LocalizationTableJson parsed = JsonUtility.FromJson<LocalizationTableJson>(jsonText);
            if (parsed == null || parsed.entries == null) return false;

            var dict = new Dictionary<string, string>(parsed.entries.Length, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < parsed.entries.Length; i++)
            {
                var e = parsed.entries[i];
                if (e != null && !string.IsNullOrEmpty(e.key))
                    dict[e.key] = e.value ?? "";
            }
            _tables[language] = dict;
            return dict.Count > 0;
        }

        private static void LoadLanguageTable(GameLanguage language)
        {
            if (_tables.ContainsKey(language) && _tables[language].Count > 0)
                return;

            string code = GetLanguageCode(language);
            TextAsset asset = Resources.Load<TextAsset>($"Localization/{code}");
            if (asset != null && LoadFromJsonText(language, asset.text))
                return;

            if (!_tables.ContainsKey(language))
                _tables[language] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
    }
}
