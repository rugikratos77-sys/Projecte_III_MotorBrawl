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
    /// F-054 / F-056: JSON-backed localization manager supporting English ("en.json") and Catalan ("ca.json").
    /// - Automatically defaults to Catalan when the player's OS system language is SystemLanguage.Catalan
    ///   (and no manual language choice has been saved yet).
    /// - Loads translations strictly from separate Resources/Localization/{code}.json files.
    /// - Strictly idempotent: TranslateText(TranslateText(s)) == TranslateText(s) for all entries and templates.
    /// </summary>
    public static class LocalizationManager
    {
        public const string LanguagePrefKey = "MotorBrawl_Language_v1";

        public static event Action<GameLanguage> OnLanguageChanged;

        private static bool _loaded;
        private static GameLanguage _currentLanguage = GameLanguage.English;
        private static readonly Dictionary<GameLanguage, Dictionary<string, string>> _tables =
            new Dictionary<GameLanguage, Dictionary<string, string>>();
        private static readonly HashSet<string> _knownCatalanOutputs =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Dynamic formatted templates
        private static readonly Regex PlayerWinsRaceRx = new Regex(@"^PLAYER\s+(\d+)\s+WINS THE RACE!$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex PlayerWinsKoRx = new Regex(@"^PLAYER\s+(\d+)\s+WINS BY KO!$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex PlayerWinsRx = new Regex(@"^Player\s+(\d+)\s+Wins!$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex LapCounterRx = new Regex(@"^LAP\s+(\d+)\s*/\s*(\d+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex LapPopRx = new Regex(@"^P(\d+):\s+LAP\s+(\d+)\s*/\s*(\d+)!$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex FinalLapPopRx = new Regex(@"^P(\d+):\s+FINAL LAP!!$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex RaceStandingRx = new Regex(@"^(1ST|2ND|3RD|4TH)\s+P(\d+)\s+L(\d+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex AiBotsRx = new Regex(@"^AI BOTS:\s*(\d+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex AiShortRx = new Regex(@"^AI:\s*(\d+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex TargetScoreRx = new Regex(@"^TARGET SCORE:\s*(\d+)\s*PTS$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex GoalScoreRx = new Regex(@"^GOAL:\s*(\d+)\s*PTS$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex PlayModeBtnRx = new Regex(@"^PLAY\s+(.+?)\s*\((.+?)\)\s*>$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex AngleModeBtnRx = new Regex(@"^<\s+(.+?)\s+>$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex ModePrefixRx = new Regex(@"^MODE:\s*(.+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex PlayerSlotYouRx = new Regex(@"^PLAYER\s+(\d+)\s*\(YOU\)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex PlayerSlotRx = new Regex(@"^PLAYER\s+(\d+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex HatPrefixRx = new Regex(@"^HAT:\s*(.+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex ColorPrefixRx = new Regex(@"^COLOR:\s*(.+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex CarColorPrefixRx = new Regex(@"^CAR:\s*(.+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex EquippedHatRx = new Regex(@"^<size=11><color=#253053>EQUIPPED HAT</color></size>\n(.+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex HostingRoomRx = new Regex(@"^HOSTING ROOM\s*\((\d+/\d+)\)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex OnlineRoomRx = new Regex(@"^ONLINE ROOM\s*\((\d+/\d+)\)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex RoomHeaderRx = new Regex(@"^ROOM:\s*(.+?)\s*\((\d+/\d+)\)\s*\|\s*(.+?)\s*\|\s*(.+?)\s*\|\s*(.+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex LanIpRx = new Regex(@"^LAN IP:\s*(.+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex HatHintProgressRx = new Regex(@"^(.+?)\s*\((\d+/\d+)\)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex StatsFooterRx = new Regex(
            @"^<color=#FFD02E>MATCHES:</color>\s*(\d+)\s+<color=#FFD02E>WINS:</color>\s*(\d+)\s+<color=#FFD02E>KOs:</color>\s*(\d+)\s+<color=#28C96A>HATS:</color>\s*(\d+/\d+)$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex NewHatToastRx = new Regex(@"^NEW HAT UNLOCKED:\s*(.+)!$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex EarnedHatBannerRx = new Regex(@"^Earned:\s*(.+?)\s*-\s*Ready to equip!$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex RankLeagueRx = new Regex(@"^(BRONZE|SILVER|GOLD|PLATINUM|DIAMOND|CHAMPION)\s+LEAGUE\s*\|\s*(\d+)\s*RP$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex RankStreakRx = new Regex(@"^(BRONZE|SILVER|GOLD|PLATINUM|DIAMOND|CHAMPION)\s+(\d+)\s*RP\s*\|\s*(\d+)x\s+STREAK$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex NextLeagueRx = new Regex(@"^NEXT LEAGUE:\s*(\d+)\s*RP$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex NextShortRpRx = new Regex(@"^NEXT:\s*(\d+)\s*RP$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex RankPromotedRx = new Regex(@"^RANK PROMOTED!\s*->\s*(BRONZE|SILVER|GOLD|PLATINUM|DIAMOND|CHAMPION)!$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex CrownRibbonFirstToRx = new Regex(@"^CROWN RUSH\s*\|\s*FIRST TO\s+(\d+)\s+PTS$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex CrownRibbonSprintRx = new Regex(@"^FINAL 30s SPRINT!\s*\|\s*2X POINTS\s*\|\s*TARGET\s+(\d+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex CrownHoldsRx = new Regex(@"^HOLDS THE CROWN\s*\((.+?)\)\s*-\s*RAM TO STEAL!$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex CrownClaimedRx = new Regex(@"^P(\d+)\s+CLAIMED THE CROWN!$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex FlushedPlayerRx = new Regex(@"^P(\d+)\s+FLUSHED!!$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex SafePlatformsRx = new Regex(@"^SAFE:\s*(.+?)\s*\((\d+)s\)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex CrownDroppedRx = new Regex(@"^P(\d+)\s+DROPPED THE CROWN!$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex CrownImmuneRx = new Regex(@"^P(\d+)\s+IMMUNE\s*-\s*CANNOT GRAB CROWN YET!$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex CrownScoreToastRx = new Regex(@"^P(\d+)\s+\+(\d+)\s+PTS\s*-\s*(.+?)(\s*\(2X!\))?$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex CrownStreakSubRx = new Regex(@"^STREAK:\s*(\d+)x\s*\|\s*STEALS:\s*(\d+)\s*\|\s*KOs:\s*(\d+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex CrownPlaceSubRx = new Regex(@"^P(\d+):\s*#(\d+)\s*\|\s*STEALS:\s*(\d+)\s*\|\s*KOs:\s*(\d+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex CrownStandRowRx = new Regex(@"^(1ST|2ND|3RD|4TH)\s+P(\d+)\s*\|\s*(\d+)\s+PTS\s*\|\s*(\d+)\s+STEALS\s*\|\s*(\d+)\s+KOs$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex OnlineHostingStatusRx = new Regex(@"^Hosting '(.+)' on (.+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex OnlineConnectingStatusRx = new Regex(@"^Connecting to (.+)\.\.\.$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex OnlineConnectedAsRx = new Regex(@"^Connected to '(.+)' as P(\d+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex OnlineReturningLobbyRx = new Regex(@"^Returning to '(.+)' lobby\.\.\.$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex OnlinePlayerJoinedRx = new Regex(@"^Player joined slot P(\d+)\s*\((\d+/\d+)\)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex OnlinePlayerLeftRx = new Regex(@"^Player disconnected\s*\((\d+/\d+)\)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex OnlineFailedHostRx = new Regex(@"^Failed to host on port (\d+)\.$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex OnlineFailedClientRx = new Regex(@"^Failed to start client for (.+)\.$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex ServerRowInfoRx = new Regex(@"^(<b>.+?</b>\s+\(\d+/\d+\)\n<size=14>.+?\s+\|\s+)(.+?)(\s+\|\s+)(In Match|Open)(</size>)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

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
            SystemLanguage osLang = Application.isBatchMode ? SystemLanguage.English : Application.systemLanguage;
            _currentLanguage = ResolveInitialLanguage(osLang, saved);

            LoadLanguageTable(GameLanguage.English);
            LoadLanguageTable(GameLanguage.Catalan);
        }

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

        public static IReadOnlyCollection<string> GetAllKeys(GameLanguage language)
        {
            EnsureLoaded();
            if (_tables.TryGetValue(language, out var dict) && dict != null)
                return dict.Keys;
            return Array.Empty<string>();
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

        private static string TranslateTier(string tierEn)
        {
            return Get("tier." + tierEn.Trim().ToLowerInvariant(), tierEn);
        }

        private static string TranslateColor(string colorEn)
        {
            return Get("color." + colorEn.Trim().ToLowerInvariant(), colorEn);
        }

        private static string TranslateOrdinal(string ordEn)
        {
            switch (ordEn.ToUpperInvariant())
            {
                case "1ST": return Get("word.ord_1", "1ST");
                case "2ND": return Get("word.ord_2", "2ND");
                case "3RD": return Get("word.ord_3", "3RD");
                case "4TH": return Get("word.ord_4", "4TH");
                default: return ordEn;
            }
        }

        /// <summary>
        /// Translates any English UI string or explicit key into the active language using the loaded JSON table.
        /// Strictly idempotent: calling TranslateText on an already-translated string returns it unchanged.
        /// </summary>
        public static string TranslateText(string sourceEnglish)
        {
            EnsureLoaded();
            if (string.IsNullOrEmpty(sourceEnglish)) return sourceEnglish;

            if (_currentLanguage == GameLanguage.English)
            {
                if (_tables.TryGetValue(GameLanguage.English, out var enDict) && enDict.TryGetValue(sourceEnglish, out string enHit))
                    return enHit;
                return sourceEnglish;
            }

            string trimmed = sourceEnglish.Trim();

            // Direct exact-key lookup first (O(1))
            if (_tables.TryGetValue(_currentLanguage, out var dict))
            {
                if (dict.TryGetValue(sourceEnglish, out string exact))
                    return exact;
                if (trimmed.Length != sourceEnglish.Length && dict.TryGetValue(trimmed, out string exactTrim))
                    return exactTrim;
            }

            // Idempotency guard: if input is already a known Catalan output, never re-translate it
            if (_knownCatalanOutputs.Contains(trimmed))
                return sourceEnglish;

            // Single tier word (e.g. Victory rank badge: "BRONZE", "SILVER", "GOLD"...)
            string lowerTrim = trimmed.ToLowerInvariant();
            if (lowerTrim == "bronze" || lowerTrim == "silver" || lowerTrim == "gold" ||
                lowerTrim == "platinum" || lowerTrim == "diamond" || lowerTrim == "champion")
            {
                return TranslateTier(trimmed);
            }

            // Dynamic formatted templates (all backed by JSON word entries!)
            Match m;
            if ((m = PlayerWinsRaceRx.Match(trimmed)).Success)
                return $"{Get("word.player", "PLAYER")} {m.Groups[1].Value} {Get("word.wins_race", "WINS THE RACE!")}";
            if ((m = PlayerWinsKoRx.Match(trimmed)).Success)
                return $"{Get("word.player", "PLAYER")} {m.Groups[1].Value} {Get("word.wins_ko", "WINS BY KO!")}";
            if ((m = PlayerWinsRx.Match(trimmed)).Success)
                return $"{Get("word.player", "PLAYER")} {m.Groups[1].Value} {Get("word.wins", "WINS!")}";
            if ((m = LapCounterRx.Match(trimmed)).Success)
                return $"{Get("word.lap", "LAP")} {m.Groups[1].Value} / {m.Groups[2].Value}";
            if ((m = LapPopRx.Match(trimmed)).Success)
                return $"P{m.Groups[1].Value}: {Get("word.lap", "LAP")} {m.Groups[2].Value} / {m.Groups[3].Value}!";
            if ((m = FlushedPlayerRx.Match(trimmed)).Success)
                return $"P{m.Groups[1].Value} {Get("word.flushed", "FLUSHED!!")}";
            if ((m = SafePlatformsRx.Match(trimmed)).Success)
                return $"{Get("word.safe_platforms", "SAFE")}: {m.Groups[1].Value}  ({m.Groups[2].Value}s)";
            if ((m = FinalLapPopRx.Match(trimmed)).Success)
                return $"P{m.Groups[1].Value}: {Get("word.final_lap", "FINAL LAP!!")}";
            if ((m = RaceStandingRx.Match(trimmed)).Success)
                return $"{TranslateOrdinal(m.Groups[1].Value)} P{m.Groups[2].Value} {Get("word.lap_short", "L")}{m.Groups[3].Value}";
            if ((m = AiBotsRx.Match(trimmed)).Success)
                return $"{Get("word.ai_bots", "AI BOTS")}: {m.Groups[1].Value}";
            if ((m = AiShortRx.Match(trimmed)).Success)
                return $"{Get("word.ai", "AI")}: {m.Groups[1].Value}";
            if ((m = TargetScoreRx.Match(trimmed)).Success)
                return $"{Get("word.target_score", "TARGET SCORE")}: {m.Groups[1].Value} PTS";
            if ((m = GoalScoreRx.Match(trimmed)).Success)
                return $"{Get("word.goal", "GOAL")}: {m.Groups[1].Value} PTS";
            if ((m = PlayModeBtnRx.Match(trimmed)).Success)
            {
                string modeTr = TranslateText(m.Groups[1].Value.Trim());
                string mapTr = TranslateText(m.Groups[2].Value.Trim());
                return $"{Get("PLAY", "PLAY")} {modeTr} ({mapTr}) >";
            }
            if ((m = AngleModeBtnRx.Match(trimmed)).Success)
            {
                string inner = m.Groups[1].Value.Trim();
                string innerTr = TranslateText(inner);
                return innerTr == inner ? sourceEnglish : $"<   {innerTr}   >";
            }
            if ((m = ModePrefixRx.Match(trimmed)).Success)
            {
                string rhs = m.Groups[1].Value.Trim();
                string rhsTr = TranslateText(rhs);
                return $"{Get("word.mode", "MODE")}: {rhsTr}";
            }
            if ((m = PlayerSlotYouRx.Match(trimmed)).Success)
                return $"{Get("word.player", "PLAYER")} {m.Groups[1].Value} ({Get("word.you", "YOU")})";
            if ((m = PlayerSlotRx.Match(trimmed)).Success)
                return $"{Get("word.player", "PLAYER")} {m.Groups[1].Value}";
            if ((m = HatPrefixRx.Match(trimmed)).Success)
                return $"{Get("word.hat", "HAT")}: {TranslateText(m.Groups[1].Value.Trim())}";
            if ((m = ColorPrefixRx.Match(trimmed)).Success)
                return $"{Get("word.color", "COLOR")}: {TranslateColor(m.Groups[1].Value.Trim())}";
            if ((m = CarColorPrefixRx.Match(trimmed)).Success)
                return $"{Get("word.car", "CAR")}: {TranslateColor(m.Groups[1].Value.Trim())}";
            if ((m = EquippedHatRx.Match(trimmed)).Success)
                return $"<size=11><color=#253053>{Get("word.equipped_hat", "EQUIPPED HAT")}</color></size>\n{TranslateText(m.Groups[1].Value.Trim())}";
            if ((m = HostingRoomRx.Match(trimmed)).Success)
                return $"{Get("word.hosting_room", "HOSTING ROOM")} ({m.Groups[1].Value})";
            if ((m = OnlineRoomRx.Match(trimmed)).Success)
                return $"{Get("word.online_room", "ONLINE ROOM")} ({m.Groups[1].Value})";
            if ((m = RoomHeaderRx.Match(trimmed)).Success)
            {
                string rName = m.Groups[1].Value.Trim();
                string occ = m.Groups[2].Value.Trim();
                string mTr = TranslateText(m.Groups[3].Value.Trim());
                string mapTr = TranslateText(m.Groups[4].Value.Trim());
                string[] tailParts = m.Groups[5].Value.Split(new[] { " | " }, StringSplitOptions.None);
                for (int i = 0; i < tailParts.Length; i++)
                    tailParts[i] = TranslateText(tailParts[i].Trim());
                return $"{Get("word.room", "ROOM")}: {rName} ({occ}) | {mTr} | {mapTr} | {string.Join(" | ", tailParts)}";
            }
            if ((m = LanIpRx.Match(trimmed)).Success)
                return $"{Get("word.lan_ip", "LAN IP")}: {m.Groups[1].Value}";
            if ((m = StatsFooterRx.Match(trimmed)).Success)
            {
                return $"<color=#FFD02E>{Get("word.matches", "MATCHES")}:</color> {m.Groups[1].Value}    <color=#FFD02E>{Get("word.wins_label", "WINS")}:</color> {m.Groups[2].Value}    <color=#FFD02E>KOs:</color> {m.Groups[3].Value}    <color=#28C96A>{Get("word.hats", "HATS")}:</color> {m.Groups[4].Value}";
            }
            if ((m = NewHatToastRx.Match(trimmed)).Success)
            {
                string[] parts = m.Groups[1].Value.Split(new[] { ", " }, StringSplitOptions.None);
                for (int i = 0; i < parts.Length; i++) parts[i] = TranslateText(parts[i].Trim());
                return $"NOU BARRET DESBLOQUEJAT: {string.Join(", ", parts)}!";
            }
            if ((m = EarnedHatBannerRx.Match(trimmed)).Success)
            {
                string[] parts = m.Groups[1].Value.Split(new[] { "  |  " }, StringSplitOptions.None);
                for (int i = 0; i < parts.Length; i++) parts[i] = TranslateText(parts[i].Trim());
                return $"Aconseguit: {string.Join("  |  ", parts)}  -  Llest per equipar!";
            }
            if ((m = HatHintProgressRx.Match(trimmed)).Success)
            {
                string hintEn = m.Groups[1].Value.Trim();
                string hintTr = TranslateText(hintEn);
                if (hintTr != hintEn)
                    return $"{hintTr} ({m.Groups[2].Value})";
            }
            if ((m = RankLeagueRx.Match(trimmed)).Success)
                return $"{Get("word.league", "LEAGUE")} {TranslateTier(m.Groups[1].Value)}  |  {m.Groups[2].Value} RP";
            if ((m = RankStreakRx.Match(trimmed)).Success)
                return $"{TranslateTier(m.Groups[1].Value)}  {m.Groups[2].Value} RP  |  {Get("word.streak", "STREAK")} {m.Groups[3].Value}x";
            if ((m = NextLeagueRx.Match(trimmed)).Success)
                return $"{Get("word.next_league", "NEXT LEAGUE")}: {m.Groups[1].Value} RP";
            if ((m = NextShortRpRx.Match(trimmed)).Success)
                return $"{Get("word.next", "NEXT")}: {m.Groups[1].Value} RP";
            if ((m = RankPromotedRx.Match(trimmed)).Success)
                return $"ASCENS DE LLIGA!  ->  {TranslateTier(m.Groups[1].Value)}!";
            if ((m = CrownRibbonFirstToRx.Match(trimmed)).Success)
                return $"{Get("CROWN RUSH", "CROWN RUSH")}  |  A {m.Groups[1].Value} PTS";
            if ((m = CrownRibbonSprintRx.Match(trimmed)).Success)
                return $"ÚLTIMS 30s!  |  PUNTS 2X  |  OBJECTIU {m.Groups[1].Value}";
            if ((m = CrownHoldsRx.Match(trimmed)).Success)
                return $"TÉ LA CORONA ({m.Groups[1].Value})  -  XOCA PER ROBAR!";
            if ((m = CrownClaimedRx.Match(trimmed)).Success)
                return $"P{m.Groups[1].Value} HA AGAFAT LA CORONA!";
            if ((m = CrownDroppedRx.Match(trimmed)).Success)
                return $"P{m.Groups[1].Value} HA PERDUT LA CORONA!";
            if ((m = CrownImmuneRx.Match(trimmed)).Success)
                return $"P{m.Groups[1].Value} IMMUNE  -  ENCARA NO POT AGAFAR-LA!";
            if ((m = CrownScoreToastRx.Match(trimmed)).Success)
            {
                string reasonTr = TranslateText(m.Groups[3].Value.Trim());
                string x2 = m.Groups[4].Success ? m.Groups[4].Value : "";
                return $"P{m.Groups[1].Value}  +{m.Groups[2].Value} PTS  -  {reasonTr}{x2}";
            }
            if ((m = CrownStreakSubRx.Match(trimmed)).Success)
                return $"{Get("word.streak", "STREAK")}: {m.Groups[1].Value}x   |   {Get("word.steals", "STEALS")}: {m.Groups[2].Value}   |   KOs: {m.Groups[3].Value}";
            if ((m = CrownPlaceSubRx.Match(trimmed)).Success)
                return $"P{m.Groups[1].Value}: #{m.Groups[2].Value}   |   {Get("word.steals", "STEALS")}: {m.Groups[3].Value}   |   KOs: {m.Groups[4].Value}";
            if ((m = CrownStandRowRx.Match(trimmed)).Success)
                return $"{TranslateOrdinal(m.Groups[1].Value)}   P{m.Groups[2].Value}   |   {m.Groups[3].Value} PTS   |   {m.Groups[4].Value} {Get("word.steals", "STEALS")}   |   {m.Groups[5].Value} KOs";
            if ((m = OnlineHostingStatusRx.Match(trimmed)).Success)
                return $"Allotjant '{m.Groups[1].Value}' a {m.Groups[2].Value}";
            if ((m = OnlineConnectingStatusRx.Match(trimmed)).Success)
                return $"Connectant a {m.Groups[1].Value}...";
            if ((m = OnlineConnectedAsRx.Match(trimmed)).Success)
                return $"Connectat a '{m.Groups[1].Value}' com a P{m.Groups[2].Value}";
            if ((m = OnlineReturningLobbyRx.Match(trimmed)).Success)
                return $"Tornant a la sala '{m.Groups[1].Value}'...";
            if ((m = OnlinePlayerJoinedRx.Match(trimmed)).Success)
                return $"Jugador unit a P{m.Groups[1].Value} ({m.Groups[2].Value})";
            if ((m = OnlinePlayerLeftRx.Match(trimmed)).Success)
                return $"Jugador desconnectat ({m.Groups[1].Value})";
            if ((m = OnlineFailedHostRx.Match(trimmed)).Success)
                return $"No s'ha pogut crear sala al port {m.Groups[1].Value}.";
            if ((m = OnlineFailedClientRx.Match(trimmed)).Success)
                return $"No s'ha pogut connectar a {m.Groups[1].Value}.";
            if ((m = ServerRowInfoRx.Match(trimmed)).Success)
            {
                string modeTr = TranslateText(m.Groups[2].Value.Trim());
                string statusKey = m.Groups[4].Value.Equals("In Match", StringComparison.OrdinalIgnoreCase) ? "word.in_match" : "word.open";
                return $"{m.Groups[1].Value}{modeTr}{m.Groups[3].Value}{Get(statusKey, m.Groups[4].Value)}{m.Groups[5].Value}";
            }

            // Multiple hat names joined with "  &  " on unlock banner
            if (trimmed.Contains("  &  "))
            {
                string[] parts = trimmed.Split(new[] { "  &  " }, StringSplitOptions.None);
                bool anyChanged = false;
                for (int i = 0; i < parts.Length; i++)
                {
                    string tr = TranslateText(parts[i].Trim());
                    if (tr != parts[i].Trim()) anyChanged = true;
                    parts[i] = tr;
                }
                if (anyChanged) return string.Join("  &  ", parts);
            }

            return sourceEnglish;
        }

        public static bool LoadFromJsonText(GameLanguage language, string jsonText)
        {
            if (string.IsNullOrWhiteSpace(jsonText)) return false;
            LocalizationTableJson parsed;
            try
            {
                parsed = JsonUtility.FromJson<LocalizationTableJson>(jsonText);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Localization] Failed to parse table for {language}: {ex.Message}");
                return false;
            }
            if (parsed == null || parsed.entries == null) return false;

            var dict = new Dictionary<string, string>(parsed.entries.Length, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < parsed.entries.Length; i++)
            {
                var e = parsed.entries[i];
                if (e != null && !string.IsNullOrEmpty(e.key))
                    dict[e.key] = e.value ?? "";
            }
            _tables[language] = dict;

            if (language == GameLanguage.Catalan)
            {
                _knownCatalanOutputs.Clear();
                foreach (var kv in dict)
                {
                    if (!string.IsNullOrEmpty(kv.Value) && !kv.Key.StartsWith("word.", StringComparison.Ordinal) &&
                        !kv.Key.StartsWith("ui.", StringComparison.Ordinal) &&
                        !kv.Key.StartsWith("color.", StringComparison.Ordinal) &&
                        !kv.Key.StartsWith("tier.", StringComparison.Ordinal))
                    {
                        // Only mark as Catalan output if it differs from its English key (so shared words like "CIRCUIT" or "MODE" don't block lookups)
                        if (!string.Equals(kv.Key, kv.Value, StringComparison.OrdinalIgnoreCase))
                            _knownCatalanOutputs.Add(kv.Value.Trim());
                    }
                }
            }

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
