using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MotorBrawl.Engagement
{
    /// <summary>
    /// F-233: Sleek, animated Post-Match XP & Unlock Breakdown Card shown on the left side
    /// after ANY match ends (never blocking the centered Victory/Defeat NEXT ROUND / EXIT buttons!).
    /// Animates XP bar fill, count-up numbers, Level-Up celebration badge, Coins earned,
    /// completed Contracts, newly unlocked Armory rewards, and the "NEXT UNLOCK" teaser.
    /// Runs on Time.unscaledDeltaTime so it animates smoothly even when FinishRoundMenu freezes timeScale=0!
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

            // Left-docked comic card — leaves centered Victory/SCRAP/Campaign buttons 100% clear!
            GameObject card = new GameObject("MatchRewardsCard", typeof(RectTransform));
            card.transform.SetParent(transform, false);
            _cardRt = card.GetComponent<RectTransform>();
            _cardRt.anchorMin = new Vector2(0f, 0.5f);
            _cardRt.anchorMax = new Vector2(0f, 0.5f);
            _cardRt.pivot = new Vector2(0f, 0.5f);
            _cardRt.anchoredPosition = new Vector2(-460f, -12f);
            _cardRt.sizeDelta = new Vector2(438f, 492f);

            _cg = card.AddComponent<CanvasGroup>();
            _cg.alpha = 0f;

            Image bg = card.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(bg, CartoonUITheme.NavyPanel, pill: false, shadowOffsetY: -10f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);

            // Top Ribbon
            GameObject ribbon = new GameObject("HeaderRibbon", typeof(RectTransform));
            ribbon.transform.SetParent(card.transform, false);
            RectTransform ribRt = ribbon.GetComponent<RectTransform>();
            ribRt.anchorMin = new Vector2(0.5f, 1f);
            ribRt.anchorMax = new Vector2(0.5f, 1f);
            ribRt.pivot = new Vector2(0.5f, 0.5f);
            ribRt.anchoredPosition = new Vector2(0f, 2f);
            ribRt.sizeDelta = new Vector2(316f, 46f);
            Image ribBg = ribbon.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(ribBg, CartoonUITheme.RoyalPurple, pill: true, shadowOffsetY: -4f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);
            CartoonUITheme.CreateComicText("RibTxt", ribbon.transform,
                Vector2.zero, Vector2.one, new Vector2(10f, 0f), new Vector2(-10f, 0f),
                LocalizationManager.Get("prog.post.title", "MATCH REWARDS"), 22f, Color.white, TextAlignmentOptions.Center, true, true);

            // Dismiss X button
            CartoonUITheme.CreateComicButton("CloseBtn", card.transform,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-12f, -12f), new Vector2(34f, 34f),
                CartoonUITheme.CoralRed, "X", 16f, Color.white,
                () => Destroy(gameObject), out _, out _, pill: true, shadowY: -2f);

            // Big XP + Coins Hero Pills Row
            GameObject xpPill = new GameObject("XpGainPill", typeof(RectTransform));
            xpPill.transform.SetParent(card.transform, false);
            RectTransform xpRt = xpPill.GetComponent<RectTransform>();
            xpRt.anchorMin = new Vector2(0f, 1f);
            xpRt.anchorMax = new Vector2(0.52f, 1f);
            xpRt.offsetMin = new Vector2(18f, -86f);
            xpRt.offsetMax = new Vector2(-6f, -38f);
            Image xpBg = xpPill.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(xpBg, CartoonUITheme.ArcadeBlue, pill: true, shadowOffsetY: -3f, addInkBorder: true);
            _xpGainText = CartoonUITheme.CreateComicText("XpGainTxt", xpPill.transform,
                Vector2.zero, Vector2.one, new Vector2(8f, 0f), new Vector2(-8f, 0f),
                "+0 XP", 23f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center, true, false);

            GameObject coinPill = new GameObject("CoinsGainPill", typeof(RectTransform));
            coinPill.transform.SetParent(card.transform, false);
            RectTransform cRt = coinPill.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.52f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.offsetMin = new Vector2(6f, -86f);
            cRt.offsetMax = new Vector2(-18f, -38f);
            Image cBg = coinPill.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(cBg, CartoonUITheme.SunGold, pill: true, shadowOffsetY: -3f, addInkBorder: true);
            string coinsShort = LocalizationManager.Get("prog.coins_short", "C");
            _coinsGainText = CartoonUITheme.CreateComicText("CoinsGainTxt", coinPill.transform,
                Vector2.zero, Vector2.one, new Vector2(8f, 0f), new Vector2(-8f, 0f),
                $"+0 {coinsShort}", 23f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center, true, false);

            // Level Pill + Animated XP Bar
            GameObject lvPill = new GameObject("LevelPill", typeof(RectTransform));
            lvPill.transform.SetParent(card.transform, false);
            RectTransform lRt = lvPill.GetComponent<RectTransform>();
            lRt.anchorMin = new Vector2(0f, 1f);
            lRt.anchorMax = new Vector2(0f, 1f);
            lRt.pivot = new Vector2(0f, 1f);
            lRt.anchoredPosition = new Vector2(18f, -98f);
            lRt.sizeDelta = new Vector2(92f, 32f);
            _levelPillBg = lvPill.AddComponent<Image>();
            Color initRankCol = PlayerProgressionStore.GetCareerRankColor(summary.OldLevel, PlayerProgressionStore.Shared.Prestige);
            CartoonUITheme.StyleComicBox(_levelPillBg, initRankCol, pill: true, shadowOffsetY: -2f, addInkBorder: true);
            _levelPillText = CartoonUITheme.CreateComicText("LvTxt", lvPill.transform,
                Vector2.zero, Vector2.one, new Vector2(4f, 0f), new Vector2(-4f, 0f),
                PlayerProgressionStore.FormatLevelBadge(summary.OldLevel, PlayerProgressionStore.Shared.Prestige),
                15.5f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center, true, false);
            _levelPillText.enableWordWrapping = false;
            _levelPillText.enableAutoSizing = true;
            _levelPillText.fontSizeMin = 10.5f;
            _levelPillText.fontSizeMax = 15.5f;

            GameObject track = new GameObject("XpTrack", typeof(RectTransform));
            track.transform.SetParent(card.transform, false);
            RectTransform trRt = track.GetComponent<RectTransform>();
            trRt.anchorMin = new Vector2(0f, 1f);
            trRt.anchorMax = new Vector2(1f, 1f);
            trRt.offsetMin = new Vector2(118f, -128f);
            trRt.offsetMax = new Vector2(-18f, -100f);
            Image trImg = track.AddComponent<Image>();

            GameObject fill = new GameObject("XpFill", typeof(RectTransform));
            fill.transform.SetParent(track.transform, false);
            RectTransform fRt = fill.GetComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = new Vector2(0.05f, 1f);
            fRt.offsetMin = new Vector2(2f, 2f);
            fRt.offsetMax = new Vector2(-2f, -2f);
            _xpFillImg = fill.AddComponent<Image>();
            CartoonUITheme.StyleProgressBar(trImg, _xpFillImg, CartoonUITheme.NavyDeep, CartoonUITheme.Emerald, 28f);

            _xpBarNumText = CartoonUITheme.CreateComicText("XpBarNum", track.transform,
                Vector2.zero, Vector2.one, new Vector2(6f, 0f), new Vector2(-6f, 0f),
                "0 / 250 XP", 14.5f, Color.white, TextAlignmentOptions.Center, true, false);

            // Optional Level-Up Celebration Banner
            float bodyTopY = -140f;
            if (summary.LeveledUp)
            {
                _levelUpBadge = new GameObject("LevelUpBanner", typeof(RectTransform));
                _levelUpBadge.transform.SetParent(card.transform, false);
                _levelUpRt = _levelUpBadge.GetComponent<RectTransform>();
                _levelUpRt.anchorMin = new Vector2(0f, 1f);
                _levelUpRt.anchorMax = new Vector2(1f, 1f);
                _levelUpRt.offsetMin = new Vector2(18f, -180f);
                _levelUpRt.offsetMax = new Vector2(-18f, -138f);
                Image luBg = _levelUpBadge.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(luBg, CartoonUITheme.Emerald, pill: true, shadowOffsetY: -3f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);
                string luFmt = LocalizationManager.Get("prog.post.level_up", "LEVEL UP!  LV {0} -> LV {1}!");
                CartoonUITheme.CreateComicText("LuTxt", _levelUpBadge.transform,
                    Vector2.zero, Vector2.one, new Vector2(8f, 0f), new Vector2(-8f, 0f),
                    string.Format(luFmt, summary.OldLevel, summary.NewLevel), 18f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center, true, false);
                _levelUpBadge.SetActive(false);
                bodyTopY = -188f;
            }

            // Itemized Breakdown & Highlights Box
            GameObject bodyBox = new GameObject("BreakdownBox", typeof(RectTransform));
            bodyBox.transform.SetParent(card.transform, false);
            RectTransform bbRt = bodyBox.GetComponent<RectTransform>();
            bbRt.anchorMin = new Vector2(0f, 0f);
            bbRt.anchorMax = new Vector2(1f, 1f);
            bbRt.offsetMin = new Vector2(18f, 68f);
            bbRt.offsetMax = new Vector2(-18f, bodyTopY);
            Image bbImg = bodyBox.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(bbImg, CartoonUITheme.CreamCard, pill: false, shadowOffsetY: -3f, addInkBorder: true);

            string breakdownText = BuildBreakdownMarkup(summary);
            TextMeshProUGUI bodyTxt = CartoonUITheme.CreateComicText("BreakdownText", bodyBox.transform,
                Vector2.zero, Vector2.one, new Vector2(14f, 10f), new Vector2(-14f, -10f),
                breakdownText, 19.5f, CartoonUITheme.InkNavy, TextAlignmentOptions.TopLeft, true, false);
            bodyTxt.richText = true;
            bodyTxt.lineSpacing = 6f;
            bodyTxt.enableWordWrapping = true;
            bodyTxt.enableAutoSizing = true;
            bodyTxt.fontSizeMin = 14f;
            bodyTxt.fontSizeMax = 19.5f;

            // Bottom "NEXT UNLOCK" Teaser Strip
            GameObject nextStrip = new GameObject("NextUnlockStrip", typeof(RectTransform));
            nextStrip.transform.SetParent(card.transform, false);
            RectTransform nsRt = nextStrip.GetComponent<RectTransform>();
            nsRt.anchorMin = new Vector2(0f, 0f);
            nsRt.anchorMax = new Vector2(1f, 0f);
            nsRt.offsetMin = new Vector2(18f, 16f);
            nsRt.offsetMax = new Vector2(-18f, 58f);
            Image nsImg = nextStrip.AddComponent<Image>();
            CartoonUITheme.StyleComicBox(nsImg, CartoonUITheme.NavyDeep, pill: true, shadowOffsetY: -2f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);
            TextMeshProUGUI nsTxt = CartoonUITheme.CreateComicText("NextTeaserTxt", nextStrip.transform,
                Vector2.zero, Vector2.one, new Vector2(12f, 0f), new Vector2(-12f, 0f),
                summary.NextUnlockHint, 16.5f, CartoonUITheme.SunGold, TextAlignmentOptions.Center, true, false);
            nsTxt.enableWordWrapping = false;
            nsTxt.enableAutoSizing = true;
            nsTxt.fontSizeMin = 12f;
            nsTxt.fontSizeMax = 16.5f;

            Transform cBorder = card.transform.Find("MB_ComicBorder");
            if (cBorder != null) cBorder.SetAsLastSibling();
            ribbon.transform.SetAsLastSibling();
        }

        private static string BuildBreakdownMarkup(MatchRewardSummary s)
        {
            var lines = new List<string>(10);
            lines.Add($"{LocalizationManager.Get("prog.post.base", "Match Completed")}:  <color=#0F62C9>+{s.BaseXp} XP</color>");
            if (s.WinXp > 0)
                lines.Add($"{LocalizationManager.Get("prog.post.placement", "Placement Bonus")}:  <color=#0E8A36>+{s.WinXp} XP</color>");
            if (s.PerformanceXp > 0)
                lines.Add($"{LocalizationManager.Get("prog.post.combat", "Combat & Objectives")}:  <color=#C9480A>+{s.PerformanceXp} XP</color>");
            if (s.StreakXp > 0)
                lines.Add($"{string.Format(LocalizationManager.Get("prog.post.streak_fmt", "Win Streak x{0}"), s.NewWinStreak)}:  <color=#D9381E>+{s.StreakXp} XP</color>");
            if (s.DailyBonusTriggered)
                lines.Add($"{LocalizationManager.Get("prog.post.daily", "Daily First Win!")}:  <color=#9E24CC>+{s.DailyBonusXp} XP</color>");
            if (s.ContractXp > 0)
                lines.Add($"{LocalizationManager.Get("prog.post.contracts", "Contracts Cleared")}:  <color=#0E8A36>+{s.ContractXp} XP</color>");
            if (s.PrestigeBonusXp > 0)
                lines.Add($"{LocalizationManager.Get("prog.post.prestige_xp", "Prestige Multiplier")}:  <color=#9E24CC>+{s.PrestigeBonusXp} XP</color>");

            if (s.MasteryRankedUp)
            {
                string mFmt = LocalizationManager.Get("prog.post.mastery_up", "{0} MASTERY -> RANK {1}!");
                lines.Add($"<color=#5B1BB5>{string.Format(mFmt, PlayerProgressionStore.GetModeName(s.Mode), s.NewMasteryRank)}</color>");
            }
            for (int i = 0; i < s.CompletedContractLabels.Count && i < 2; i++)
                lines.Add($"<color=#0E8A36>[OK] {s.CompletedContractLabels[i]}</color>");
            for (int i = 0; i < s.NewlyUnlockedLabels.Count && i < 3; i++)
            {
                string unlPrefix = LocalizationManager.Get("prog.post.new_unlock", "NEW UNLOCK");
                lines.Add($"<color=#C9216B>[+] {unlPrefix}: {s.NewlyUnlockedLabels[i].ToUpperInvariant()}</color>");
            }
            return string.Join("\n", lines);
        }

        private void Update()
        {
            if (_summary == null) return;
            _elapsed += Time.unscaledDeltaTime;

            // Smooth slide-in from left
            float slideT = Mathf.Clamp01(_elapsed / 0.34f);
            float slideEase = 1f - Mathf.Pow(1f - slideT, 3f);
            if (_cg != null) _cg.alpha = slideEase;
            if (_cardRt != null)
                _cardRt.anchoredPosition = new Vector2(Mathf.Lerp(-460f, 26f, slideEase), -12f);

            // Animated XP & Coin count-up + XP bar fill
            float progT = Mathf.Clamp01((_elapsed - 0.15f) / CountDuration);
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
                    float sub = progEase / 0.55f;
                    displayFill = Mathf.Lerp(startNorm, 1f, sub);
                    displayLevel = _summary.OldLevel;
                }
                else
                {
                    float sub = (progEase - 0.55f) / 0.45f;
                    displayFill = Mathf.Lerp(0.02f, endNorm, sub);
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
