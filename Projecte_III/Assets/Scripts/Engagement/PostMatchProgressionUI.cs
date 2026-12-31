using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MotorBrawl.Engagement
{
    /// <summary>
    /// F-233 / F-235: Seamlessly integrated horizontal Post-Match Progression Banner matching
    /// FinishRoundMenu's exact 780px width & Cartoon Arcade framing, docked cleanly centered directly
    /// underneath the Victory panel (or top-center above ScrapResultUI in SCRAP Co-op) so Victory +
    /// Career XP feel like one unified native end-of-match screen!
    /// </summary>
    public sealed class PostMatchProgressionUI : MonoBehaviour
    {
        public static PostMatchProgressionUI ActiveInstance { get; private set; }

        private MatchRewardSummary _summary;
        private CanvasGroup _cg;
        private RectTransform _cardRt;
        private Image _xpFillImg;
        private TextMeshProUGUI _xpGainText;
        private TextMeshProUGUI _coinsGainText;
        private TextMeshProUGUI _levelPillText;
        private Image _levelPillBg;
        private TextMeshProUGUI _xpBarNumText;
        private GameObject _levelUpBadge;
        private RectTransform _levelUpRt;

        private bool _dockTop;
        private float _restY;
        private float _startY;
        private float _elapsed;
        private bool _playedLevelUpSfx;
        private const float CountDuration = 1.25f;

        public bool IsShowing => gameObject != null && gameObject.activeSelf;

        public static PostMatchProgressionUI Show(MatchRewardSummary summary)
        {
            if (summary == null) return null;
            if (ActiveInstance != null)
                Destroy(ActiveInstance.gameObject);

            GameObject root = new GameObject("PostMatchProgressionCanvas");
            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 82;

            CanvasScaler scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            root.AddComponent<GraphicRaycaster>();

            var ui = root.AddComponent<PostMatchProgressionUI>();
            ActiveInstance = ui;
            ui.BuildAndAnimate(summary);
            return ui;
        }

        private void OnDestroy()
        {
            if (ActiveInstance == this) ActiveInstance = null;
        }

        private void BuildAndAnimate(MatchRewardSummary summary)
        {
            _summary = summary;
            _elapsed = 0f;
            _playedLevelUpSfx = false;
            CartoonUITheme.RefreshFontCache();

            // Match FinishRoundMenu's exact 780px width docked cleanly centered beneath Victory
            // (or cleanly top-center above ScrapResultUI in SCRAP Co-op so nothing ever overlaps!).
            _dockTop = GameModeConfig.IsScrapMode;
            float height = _dockTop ? 156f : 212f;
            _restY = _dockTop ? -14f : 24f;
            _startY = _dockTop ? 170f : -230f;

            GameObject card = new GameObject("MatchRewardsCard", typeof(RectTransform));
            card.transform.SetParent(transform, false);
            _cardRt = card.GetComponent<RectTransform>();
            _cardRt.anchorMin = new Vector2(0.5f, _dockTop ? 1f : 0f);
            _cardRt.anchorMax = new Vector2(0.5f, _dockTop ? 1f : 0f);
            _cardRt.pivot = new Vector2(0.5f, _dockTop ? 1f : 0f);
            _cardRt.anchoredPosition = new Vector2(0f, _startY);
            _cardRt.sizeDelta = new Vector2(780f, height);

            _cg = card.AddComponent<CanvasGroup>();
            _cg.alpha = 0f;

            Image bg = card.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(bg, CartoonUITheme.NavyPanel, pill: false, shadowOffsetY: -8f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);

            // LEFT COLUMN (0..49%): Rank Level Circle + Animated XP Bar + XP/Coins Pills + Level-Up Stamp
            GameObject lvObj = new GameObject("LevelCircle", typeof(RectTransform));
            lvObj.transform.SetParent(card.transform, false);
            RectTransform lRt = lvObj.GetComponent<RectTransform>();
            lRt.anchorMin = new Vector2(0f, 1f);
            lRt.anchorMax = new Vector2(0f, 1f);
            lRt.pivot = new Vector2(0f, 1f);
            lRt.anchoredPosition = new Vector2(18f, -16f);
            lRt.sizeDelta = new Vector2(68f, 68f);
            _levelPillBg = lvObj.AddComponent<Image>();
            Color initRankCol = PlayerProgressionStore.GetCareerRankColor(summary.OldLevel, PlayerProgressionStore.Shared.Prestige);
            CartoonUITheme.StyleComicCircle(_levelPillBg, initRankCol, -3f, true, CartoonUITheme.InkNavy);
            _levelPillText = CartoonUITheme.CreateComicText("LvTxt", lvObj.transform,
                Vector2.zero, Vector2.one, new Vector2(4f, 0f), new Vector2(-4f, 0f),
                PlayerProgressionStore.FormatLevelBadge(summary.OldLevel, PlayerProgressionStore.Shared.Prestige),
                18f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center, true, false);
            _levelPillText.enableWordWrapping = false;
            _levelPillText.enableAutoSizing = true;
            _levelPillText.fontSizeMin = 11f;
            _levelPillText.fontSizeMax = 18f;

            // +XP and +Coins pills next to level circle
            GameObject xpPill = new GameObject("XpGainPill", typeof(RectTransform));
            xpPill.transform.SetParent(card.transform, false);
            RectTransform xpRt = xpPill.GetComponent<RectTransform>();
            xpRt.anchorMin = new Vector2(0f, 1f);
            xpRt.anchorMax = new Vector2(0f, 1f);
            xpRt.pivot = new Vector2(0f, 1f);
            xpRt.anchoredPosition = new Vector2(96f, -18f);
            xpRt.sizeDelta = new Vector2(138f, 34f);
            Image xpBg = xpPill.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(xpBg, CartoonUITheme.ArcadeBlue, pill: true, shadowOffsetY: -2f, addInkBorder: true);
            _xpGainText = CartoonUITheme.CreateComicText("XpGainTxt", xpPill.transform,
                Vector2.zero, Vector2.one, new Vector2(6f, 0f), new Vector2(-6f, 0f),
                "+0 XP", 19f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center, true, false);

            GameObject coinPill = new GameObject("CoinsGainPill", typeof(RectTransform));
            coinPill.transform.SetParent(card.transform, false);
            RectTransform cRt = coinPill.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0f, 1f);
            cRt.anchorMax = new Vector2(0f, 1f);
            cRt.pivot = new Vector2(0f, 1f);
            cRt.anchoredPosition = new Vector2(242f, -18f);
            cRt.sizeDelta = new Vector2(130f, 34f);
            Image cBg = coinPill.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(cBg, CartoonUITheme.SunGold, pill: true, shadowOffsetY: -2f, addInkBorder: true);
            string coinsShort = LocalizationManager.Get("prog.coins_short", "C");
            _coinsGainText = CartoonUITheme.CreateComicText("CoinsGainTxt", coinPill.transform,
                Vector2.zero, Vector2.one, new Vector2(6f, 0f), new Vector2(-6f, 0f),
                $"+0 {coinsShort}", 19f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center, true, false);

            // Animated XP Progress Bar
            GameObject track = new GameObject("XpTrack", typeof(RectTransform));
            track.transform.SetParent(card.transform, false);
            RectTransform trRt = track.GetComponent<RectTransform>();
            trRt.anchorMin = new Vector2(0f, 1f);
            trRt.anchorMax = new Vector2(0f, 1f);
            trRt.pivot = new Vector2(0f, 1f);
            trRt.anchoredPosition = new Vector2(96f, -58f);
            trRt.sizeDelta = new Vector2(276f, 26f);
            Image trImg = track.AddComponent<Image>();

            GameObject fill = new GameObject("XpFill", typeof(RectTransform));
            fill.transform.SetParent(track.transform, false);
            RectTransform fRt = fill.GetComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = new Vector2(0.05f, 1f);
            fRt.offsetMin = new Vector2(2f, 2f);
            fRt.offsetMax = new Vector2(-2f, -2f);
            _xpFillImg = fill.AddComponent<Image>();
            CartoonUITheme.StyleProgressBar(trImg, _xpFillImg, CartoonUITheme.NavyDeep, CartoonUITheme.Emerald, 26f);

            _xpBarNumText = CartoonUITheme.CreateComicText("XpBarNum", track.transform,
                Vector2.zero, Vector2.one, new Vector2(6f, 0f), new Vector2(-6f, 0f),
                "0 / 250 XP", 14.5f, Color.white, TextAlignmentOptions.Center, true, false);

            // Level-Up Celebration Banner (or Next Unlock Teaser inside left bottom)
            if (summary.LeveledUp)
            {
                _levelUpBadge = new GameObject("LevelUpBanner", typeof(RectTransform));
                _levelUpBadge.transform.SetParent(card.transform, false);
                _levelUpRt = _levelUpBadge.GetComponent<RectTransform>();
                _levelUpRt.anchorMin = new Vector2(0f, 1f);
                _levelUpRt.anchorMax = new Vector2(0f, 1f);
                _levelUpRt.pivot = new Vector2(0f, 1f);
                _levelUpRt.anchoredPosition = new Vector2(18f, -96f);
                _levelUpRt.sizeDelta = new Vector2(354f, 36f);
                Image luBg = _levelUpBadge.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(luBg, CartoonUITheme.Emerald, pill: true, shadowOffsetY: -2f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);
                string luFmt = LocalizationManager.Get("prog.post.level_up", "LEVEL UP!  LV {0} -> LV {1}!");
                TextMeshProUGUI luTxt = CartoonUITheme.CreateComicText("LuTxt", _levelUpBadge.transform,
                    Vector2.zero, Vector2.one, new Vector2(8f, 0f), new Vector2(-8f, 0f),
                    string.Format(luFmt, summary.OldLevel, summary.NewLevel), 16.5f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center, true, false);
                luTxt.enableWordWrapping = false;
                luTxt.enableAutoSizing = true;
                luTxt.fontSizeMin = 12f;
                luTxt.fontSizeMax = 16.5f;
                _levelUpBadge.SetActive(false);
            }

            // RIGHT COLUMN (50..100%): Compact Cream Breakdown & Unlocks Card
            GameObject bodyBox = new GameObject("BreakdownBox", typeof(RectTransform));
            bodyBox.transform.SetParent(card.transform, false);
            RectTransform bbRt = bodyBox.GetComponent<RectTransform>();
            bbRt.anchorMin = new Vector2(0.50f, 0f);
            bbRt.anchorMax = new Vector2(1f, 1f);
            bbRt.offsetMin = new Vector2(4f, _dockTop ? 14f : 52f);
            bbRt.offsetMax = new Vector2(-16f, -14f);
            Image bbImg = bodyBox.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(bbImg, CartoonUITheme.CreamCard, pill: false, shadowOffsetY: -3f, addInkBorder: true);

            string breakdownText = BuildBreakdownMarkup(summary);
            TextMeshProUGUI bodyTxt = CartoonUITheme.CreateComicText("BreakdownText", bodyBox.transform,
                Vector2.zero, Vector2.one, new Vector2(12f, 6f), new Vector2(-12f, -6f),
                breakdownText, 16.5f, CartoonUITheme.InkNavy, TextAlignmentOptions.MidlineLeft, true, false);
            bodyTxt.richText = true;
            bodyTxt.lineSpacing = 2.5f;
            bodyTxt.enableWordWrapping = true;
            bodyTxt.enableAutoSizing = true;
            bodyTxt.fontSizeMin = 11.5f;
            bodyTxt.fontSizeMax = 16.5f;

            // Full-width bottom "NEXT UNLOCK" teaser strip (shown on standard 212px card)
            if (!_dockTop)
            {
                GameObject nextStrip = new GameObject("NextUnlockStrip", typeof(RectTransform));
                nextStrip.transform.SetParent(card.transform, false);
                RectTransform nsRt = nextStrip.GetComponent<RectTransform>();
                nsRt.anchorMin = new Vector2(0f, 0f);
                nsRt.anchorMax = new Vector2(1f, 0f);
                nsRt.offsetMin = new Vector2(18f, 12f);
                nsRt.offsetMax = new Vector2(-16f, 44f);
                Image nsImg = nextStrip.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(nsImg, CartoonUITheme.NavyDeep, pill: true, shadowOffsetY: -2f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);
                TextMeshProUGUI nsTxt = CartoonUITheme.CreateComicText("NextTeaserTxt", nextStrip.transform,
                    Vector2.zero, Vector2.one, new Vector2(12f, 0f), new Vector2(-12f, 0f),
                    summary.NextUnlockHint, 15.5f, CartoonUITheme.SunGold, TextAlignmentOptions.Center, true, false);
                nsTxt.enableWordWrapping = false;
                nsTxt.enableAutoSizing = true;
                nsTxt.fontSizeMin = 11.5f;
                nsTxt.fontSizeMax = 15.5f;
            }

            Transform cBorder = card.transform.Find("MB_ComicBorder");
            if (cBorder != null) cBorder.SetAsLastSibling();
        }

        private static string BuildBreakdownMarkup(MatchRewardSummary s)
        {
            var lines = new List<string>(8);
            string baseLine = $"{LocalizationManager.Get("prog.post.base", "Match")}: <color=#0F62C9>+{s.BaseXp}</color>";
            if (s.WinXp > 0)
                baseLine += $"  |  {LocalizationManager.Get("prog.post.placement", "Placement")}: <color=#0E8A36>+{s.WinXp}</color>";
            lines.Add(baseLine);

            if (s.PerformanceXp > 0 || s.StreakXp > 0)
            {
                string second = "";
                if (s.PerformanceXp > 0)
                    second = $"{LocalizationManager.Get("prog.post.combat", "Combat")}: <color=#C9480A>+{s.PerformanceXp}</color>";
                if (s.StreakXp > 0)
                {
                    string st = $"{string.Format(LocalizationManager.Get("prog.post.streak_fmt", "Streak x{0}"), s.NewWinStreak)}: <color=#D9381E>+{s.StreakXp}</color>";
                    second = string.IsNullOrEmpty(second) ? st : $"{second}  |  {st}";
                }
                lines.Add(second);
            }
            if (s.DailyBonusTriggered)
                lines.Add($"{LocalizationManager.Get("prog.post.daily", "Daily First Win!")}: <color=#9E24CC>+{s.DailyBonusXp} XP</color>");
            if (s.MasteryRankedUp)
            {
                string mFmt = LocalizationManager.Get("prog.post.mastery_up", "{0} MASTERY -> RANK {1}!");
                lines.Add($"<color=#5B1BB5>{string.Format(mFmt, PlayerProgressionStore.GetModeName(s.Mode), s.NewMasteryRank)}</color>");
            }
            for (int i = 0; i < s.CompletedContractLabels.Count && i < 1; i++)
                lines.Add($"<color=#0E8A36>[OK] {s.CompletedContractLabels[i]}</color>");
            if (!string.IsNullOrEmpty(s.DroppedGarageItemLabel))
            {
                string dropPrefix = LocalizationManager.Get("prog.post.garage_drop", "GARAGE DROP");
                lines.Add($"<color=#C9216B>[DROP!] {dropPrefix}: {s.DroppedGarageItemLabel.ToUpperInvariant()}</color>");
            }
            for (int i = 0; i < s.NewlyUnlockedLabels.Count && i < 2; i++)
            {
                if (s.NewlyUnlockedLabels[i] == s.DroppedGarageItemLabel) continue;
                string unlPrefix = LocalizationManager.Get("prog.post.new_unlock", "NEW UNLOCK");
                lines.Add($"<color=#C9216B>[+] {unlPrefix}: {s.NewlyUnlockedLabels[i].ToUpperInvariant()}</color>");
            }
            return string.Join("\n", lines);
        }

        private void Update()
        {
            if (_summary == null) return;
            _elapsed += Time.unscaledDeltaTime;

            float slideT = Mathf.Clamp01(_elapsed / 0.32f);
            float slideEase = 1f - Mathf.Pow(1f - slideT, 3f);
            if (_cg != null) _cg.alpha = slideEase;
            if (_cardRt != null)
                _cardRt.anchoredPosition = new Vector2(0f, Mathf.Lerp(_startY, _restY, slideEase));

            float progT = Mathf.Clamp01((_elapsed - 0.14f) / CountDuration);
            float progEase = 1f - Mathf.Pow(1f - progT, 2.6f);

            int shownXp = Mathf.RoundToInt(Mathf.Lerp(0f, _summary.TotalXp, progEase));
            int shownCoins = Mathf.RoundToInt(Mathf.Lerp(0f, _summary.TotalCoins, progEase));
            string coinsShort = LocalizationManager.Get("prog.coins_short", "C");

            if (_xpGainText != null) _xpGainText.text = $"+{shownXp} XP";
            if (_coinsGainText != null) _coinsGainText.text = $"+{shownCoins} {coinsShort}";

            float oldReq = Mathf.Max(1, PlayerProgressionStore.GetXpRequiredForLevel(_summary.OldLevel));
            float newReq = Mathf.Max(1, _summary.NewLevelXpRequired);
            float startNorm = Mathf.Clamp01(_summary.OldXpInLevel / oldReq);
            float endNorm = Mathf.Clamp01(_summary.NewXpInLevel / newReq);

            float displayFill;
            int displayLevel;
            if (_summary.LeveledUp)
            {
                if (progEase < 0.55f)
                {
                    displayFill = Mathf.Lerp(startNorm, 1f, progEase / 0.55f);
                    displayLevel = _summary.OldLevel;
                }
                else
                {
                    displayFill = Mathf.Lerp(0.02f, endNorm, (progEase - 0.55f) / 0.45f);
                    displayLevel = _summary.NewLevel;
                    if (_levelUpBadge != null && !_levelUpBadge.activeSelf)
                    {
                        _levelUpBadge.SetActive(true);
                        if (!_playedLevelUpSfx)
                        {
                            _playedLevelUpSfx = true;
                            if (AudioManager.Instance != null)
                                AudioManager.Instance.Play_SFX("Victory_SFX");
                        }
                    }
                }
            }
            else
            {
                displayFill = Mathf.Lerp(startNorm, endNorm, progEase);
                displayLevel = _summary.NewLevel;
            }

            if (_xpFillImg != null)
                _xpFillImg.rectTransform.anchorMax = new Vector2(Mathf.Max(0.04f, displayFill), 1f);

            int prestige = PlayerProgressionStore.Shared.Prestige;
            if (_levelPillText != null)
                _levelPillText.text = PlayerProgressionStore.FormatLevelBadge(displayLevel, prestige);
            if (_levelPillBg != null)
            {
                Color rCol = PlayerProgressionStore.GetCareerRankColor(displayLevel, prestige);
                _levelPillBg.color = rCol;
                bool bright = (rCol.r * 0.299f + rCol.g * 0.587f + rCol.b * 0.114f) > 0.62f;
                if (_levelPillText != null) _levelPillText.color = bright ? CartoonUITheme.InkNavy : Color.white;
            }

            if (_xpBarNumText != null)
            {
                int curDispXp = Mathf.RoundToInt(displayFill * newReq);
                _xpBarNumText.text = $"{curDispXp} / {(int)newReq} XP";
            }

            if (_levelUpRt != null && _levelUpBadge != null && _levelUpBadge.activeSelf)
            {
                float pulse = 1f + Mathf.Sin(_elapsed * 7.5f) * 0.03f;
                _levelUpRt.localScale = Vector3.one * pulse;
            }
        }
    }
}
