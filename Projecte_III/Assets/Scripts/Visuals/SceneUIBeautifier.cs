using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MotorBrawl.Visuals
{
    /// <summary>
    /// Unifies EVERY built-in scene UI across Menu, Current Building Scene (Lobby),
    /// and ProceduralMapSceneTest (Arena HUD, Tutorial, Countdown, Pause, Settings, Victory Screen)
    /// into MotorBrawl's authentic Cartoon Arcade artistic direction — normalizing non-uniform scales,
    /// enforcing true aspect ratios (preserveAspect), aligning grids/margins, and fixing overlaps
    /// without shifting legacy GetChild(x) indices or mutating scene YAML.
    /// </summary>
    public static class SceneUIBeautifier
    {
        private static FinishRoundMenu _cachedFinishMenu;
        private static TutorialWindow _cachedTutorialWindow;
        private static Image _cachedTutorialImage;
        private static InGameMenu _cachedInGameMenu;
        private static int _cachedModalSceneHandle = -1;
        private static bool _lookedUpFinishMenu;
        private static bool _lookedUpTutorialWindow;
        private static bool _lookedUpInGameMenu;
        public static int LastLobbyBeautifySceneHandle { get; private set; } = -1;
        public static bool IsActiveLobbyBeautified => SceneManager.GetActiveScene().handle == LastLobbyBeautifySceneHandle;

        /// <summary>
        /// F-124: Returns true whenever an in-game blocking modal (Pause menu, in-game Settings,
        /// Tutorial card, FinishRoundMenu victory screen, or Campaign Victory/Failure overlay) is open,
        /// so all world-tracked ScreenSpaceOverlay badges (Crown, Bomb, Start Turbo, Unusual Hat)
        /// hide cleanly and never overlap the Pause or Victory UI!
        /// </summary>
        public static bool IsBlockingArenaModalOpen()
        {
            int sceneHandle = SceneManager.GetActiveScene().handle;
            if (sceneHandle != _cachedModalSceneHandle)
            {
                _cachedModalSceneHandle = sceneHandle;
                _cachedFinishMenu = null;
                _cachedTutorialWindow = null;
                _cachedTutorialImage = null;
                _cachedInGameMenu = null;
                _lookedUpFinishMenu = false;
                _lookedUpTutorialWindow = false;
                _lookedUpInGameMenu = false;
            }

            if (!_lookedUpFinishMenu)
            {
                _lookedUpFinishMenu = true;
                _cachedFinishMenu = Object.FindObjectOfType<FinishRoundMenu>(true);
            }
            if (_cachedFinishMenu != null && _cachedFinishMenu.gameObject.activeInHierarchy)
                return true;

            if (!_lookedUpTutorialWindow)
            {
                _lookedUpTutorialWindow = true;
                _cachedTutorialWindow = Object.FindObjectOfType<TutorialWindow>(false);
                _cachedTutorialImage = _cachedTutorialWindow != null ? _cachedTutorialWindow.GetComponent<Image>() : null;
            }
            if (_cachedTutorialWindow != null && _cachedTutorialImage != null
                && _cachedTutorialImage.enabled && _cachedTutorialWindow.gameObject.activeInHierarchy)
                return true;

            if (!_lookedUpInGameMenu)
            {
                _lookedUpInGameMenu = true;
                _cachedInGameMenu = Object.FindObjectOfType<InGameMenu>(true);
            }
            if (_cachedInGameMenu != null && _cachedInGameMenu.IsAnyPauseMenuOpen)
                return true;

            if (MotorBrawl.Derby.DerbyArenaManager.IsBuilderBuildPhaseActive
                || MotorBrawl.Race.RaceCircuitManager.IsCustomRaceBuildPhaseActive)
                return true;

            if (MotorBrawl.Campaign.CampaignRuntimeManager.Instance != null
                && (MotorBrawl.Campaign.CampaignRuntimeManager.Instance.LastOutcomeWasVictory
                    || MotorBrawl.Campaign.CampaignRuntimeManager.Instance.LastOutcomeWasFailure))
                return true;

            return false;
        }

        public static void BeautifyActiveScene()
        {
            CartoonUITheme.RefreshFontCache();
            NormalizeAllRootCanvasScalers();

            string sceneName = SceneManager.GetActiveScene().name;
            if (sceneName == "Menu")
            {
                BeautifyMainMenu();
            }
            else if (sceneName.Contains("Building Scene"))
            {
                BeautifyLobby();
            }
            else if (sceneName.Contains("ProceduralMapScene"))
            {
                BeautifyArenaHUD();
            }

            // F-113: Sweep any remaining scene-baked UI TextMeshPro labels onto our retro cursed typography!
            ApplyRetroFontToAllSceneUiText();
        }

        private static void ApplyRetroFontToAllSceneUiText()
        {
            TMP_FontAsset pixelFont = CartoonUITheme.GetCartoonFont();
            TMP_FontAsset glitchFont = CartoonUITheme.GetCursedDisplayFont();
            TMP_FontAsset countdownHdFont = CartoonUITheme.GetHighResCountdownFont();
            if (pixelFont == null) return;

            TextMeshProUGUI[] allTexts = Object.FindObjectsOfType<TextMeshProUGUI>(true);
            for (int i = 0; i < allTexts.Length; i++)
            {
                TextMeshProUGUI t = allTexts[i];
                if (t == null) continue;
                // F-143: Never overwrite the dedicated 2048x2048 countdown font (or wipe its OUTLINE_ON material!)
                if (t.font == pixelFont || t.font == glitchFont || (countdownHdFont != null && t.font == countdownHdFont))
                    continue;
                t.font = (t.fontSize >= 28f && (t.fontStyle & FontStyles.Bold) != 0 && countdownHdFont != null)
                    ? countdownHdFont
                    : pixelFont;
                if (t.font == pixelFont || t.font == countdownHdFont)
                    t.fontStyle = FontStyles.Normal;
            }
        }

        private static void NormalizeAllRootCanvasScalers()
        {
            Canvas[] canvases = Object.FindObjectsOfType<Canvas>(true);
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i] != null && canvases[i].isRootCanvas)
                    CartoonUITheme.NormalizeCanvasScaler(canvases[i]);
            }
        }

        private static void BeautifyMainMenu()
        {
            // 1. Game Title Logo (Game_Title2.png: 2555x512 = 4.99:1) -> remove non-uniform (7.0, 2.59) scale distortion!
            GameObject titleObj = FindIncludingInactive("gameTitle BgImage");
            if (titleObj != null)
            {
                RectTransform tRt = titleObj.GetComponent<RectTransform>();
                if (tRt != null)
                {
                    tRt.localScale = Vector3.one;
                    tRt.sizeDelta = new Vector2(1560f, 314f);
                    tRt.anchoredPosition = new Vector2(0f, 336f);
                }
                Image tImg = titleObj.GetComponent<Image>();
                if (tImg != null)
                {
                    CartoonUITheme.EnsurePreserveAspect(tImg);
                    Shadow titleSh = titleObj.GetComponent<Shadow>() ?? titleObj.AddComponent<Shadow>();
                    titleSh.effectColor = CartoonUITheme.InkShadow;
                    titleSh.effectDistance = new Vector2(6f, -8f);
                }
                CursedUiWobble titleWob = titleObj.GetComponent<CursedUiWobble>() ?? titleObj.AddComponent<CursedUiWobble>();
                titleWob.BaseAngleZ = -1.2f;
                titleWob.WobbleDegrees = 1.9f;
                titleWob.WobbleSpeed = 2.1f;
                titleWob.PulseAmount = 0.026f;
            }

            // 2. Main Menu buttons (PLAY, CAMPAIGN, SETTINGS, CREDITS, EXIT) — F-092 & F-087 cohesive
            //    CartoonUITheme comic pill styling with symmetric centered ALL-CAPS typography.
            LayoutMainMenuButtons();

            // 3. Credits overlay -> cohesive NavyPanel modal with floating SunGold ribbon & crisp X close badge
            GameObject creditsBg = FindIncludingInactive("BGCredits");
            if (creditsBg != null)
            {
                RectTransform cRt = creditsBg.GetComponent<RectTransform>();
                if (cRt != null)
                {
                    cRt.localScale = Vector3.one;
                    cRt.anchoredPosition = Vector2.zero;
                    cRt.sizeDelta = new Vector2(920f, 650f);
                }

                Image img = creditsBg.GetComponent<Image>();
                if (img != null)
                    CartoonUITheme.StyleComicBox(img, CartoonUITheme.NavyPanel, pill: false, shadowOffsetY: -10f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);

                EnsureModalHeaderRibbon(creditsBg.transform, "MB_CreditsRibbon", "CREDITS", 340f);

                Transform titleT = creditsBg.transform.Find("CreditsTitle");
                if (titleT != null)
                    titleT.gameObject.SetActive(false);

                Transform bodyT = creditsBg.transform.Find("CreditsText");
                if (bodyT != null)
                {
                    RectTransform bRt = bodyT.GetComponent<RectTransform>();
                    if (bRt != null)
                    {
                        bRt.localScale = Vector3.one;
                        bRt.anchorMin = Vector2.zero;
                        bRt.anchorMax = Vector2.one;
                        bRt.offsetMin = new Vector2(48f, 44f);
                        bRt.offsetMax = new Vector2(-48f, -68f);
                    }
                    TextMeshProUGUI t = bodyT.GetComponent<TextMeshProUGUI>();
                    if (t != null)
                    {
                        t.margin = Vector4.zero;
                        t.richText = true;
                        // F-064: Updated team credits with exact roles + Roger Mir (AI Provider)
                        t.text =
                            "Xavier Flores  <color=#FFD13B>(Developer, Designer)</color>\n\n" +
                            "Elisabeth Mateu  <color=#FFD13B>(Developer, Designer)</color>\n\n" +
                            "Joel Romero  <color=#FFD13B>(Developer, Designer)</color>\n\n" +
                            "Jordi Herrera  <color=#FFD13B>(Developer)</color>\n\n" +
                            "Roger Mir  <color=#FFD13B>(AI Provider)</color>";
                        t.alignment = TextAlignmentOptions.Center;
                        t.enableWordWrapping = true;
                        CartoonUITheme.StyleComicText(t, 30f, CartoonUITheme.CreamCard, bold: true, addShadow: false);
                        t.enableAutoSizing = true;
                        t.fontSizeMin = 20f;
                        t.fontSizeMax = 30f;
                    }
                }

                Transform closeT = creditsBg.transform.Find("closeButton");
                if (closeT != null)
                    StyleModalCloseXButton(closeT);
            }

            BeautifySettingsPanels();

            // F-095 / F-100: Cheeky 1998 bootleg PS1 disc badges in bottom-right & top-left corners!
            if (titleObj != null && titleObj.transform.parent != null && titleObj.transform.parent.Find("MB_BootlegStamp") == null)
            {
                GameObject stampObj = new GameObject("MB_BootlegStamp", typeof(RectTransform));
                stampObj.transform.SetParent(titleObj.transform.parent, false);
                RectTransform sRt = stampObj.GetComponent<RectTransform>();
                sRt.anchorMin = new Vector2(1f, 0f);
                sRt.anchorMax = new Vector2(1f, 0f);
                sRt.pivot = new Vector2(1f, 0f);
                sRt.anchoredPosition = new Vector2(-24f, 16f);
                sRt.sizeDelta = new Vector2(460f, 38f);
                Image sBg = stampObj.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(sBg, CartoonUITheme.NavyPanel, pill: false, shadowOffsetY: -4f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);
                sBg.raycastTarget = false;

                TextMeshProUGUI stampTxt = CartoonUITheme.CreateComicText(
                    "StampTxt", stampObj.transform,
                    Vector2.zero, Vector2.one, new Vector2(10f, 0f), new Vector2(-10f, 0f),
                    "MOTOR BRAWL '98  //  DISC VER. 0.98", 17.5f, CartoonUITheme.SunGold,
                    TextAlignmentOptions.Center, bold: true, addShadow: false);
                stampTxt.raycastTarget = false;
                Transform sBorder = stampObj.transform.Find("MB_ComicBorder");
                if (sBorder != null) sBorder.SetAsLastSibling();
                stampObj.transform.SetAsFirstSibling();

                // F-155 / F-166: Non-interactive retro background stamp tucked in bottom-left with playful wobble rotation
                // and generous center-pivot inset so none of its 4 rotated/pulsed corners can ever clip off-screen!
                GameObject stickerObj = new GameObject("MB_CursedSticker", typeof(RectTransform));
                stickerObj.transform.SetParent(titleObj.transform.parent, false);
                RectTransform stRt = stickerObj.GetComponent<RectTransform>();
                stRt.anchorMin = new Vector2(0f, 0f);
                stRt.anchorMax = new Vector2(0f, 0f);
                stRt.pivot = new Vector2(0.5f, 0.5f);
                stRt.anchoredPosition = new Vector2(230f, 82f);
                stRt.sizeDelta = new Vector2(364f, 42f);
                stRt.localRotation = Quaternion.Euler(0f, 0f, -5.5f);
                Image stBg = stickerObj.AddComponent<Image>();
                CartoonUITheme.StyleComicBox(
                    stBg,
                    new Color(0.96f, 0.88f, 0.14f, 0.88f),
                    pill: false,
                    shadowOffsetY: 0f,
                    addInkBorder: true,
                    borderColor: new Color(0.82f, 0.14f, 0.42f, 0.90f));
                stBg.raycastTarget = false;

                TextMeshProUGUI stTxt = CartoonUITheme.CreateComicText(
                    "StickerTxt", stickerObj.transform,
                    Vector2.zero, Vector2.one, new Vector2(10f, 0f), new Vector2(-10f, 0f),
                    ">> 100% REAL '98 EDITION <<", 17.5f, CartoonUITheme.InkNavy,
                    TextAlignmentOptions.Center, bold: true, addShadow: false);
                stTxt.raycastTarget = false;
                Transform stBorder = stickerObj.transform.Find("MB_ComicBorder");
                if (stBorder != null) stBorder.SetAsLastSibling();
                stickerObj.transform.SetAsFirstSibling();

                CursedUiWobble stWob = stickerObj.AddComponent<CursedUiWobble>();
                stWob.BaseAngleZ = -5.5f;
                stWob.WobbleDegrees = 2.6f;
                stWob.WobbleSpeed = 3.2f;
                stWob.PulseAmount = 0.035f;
            }
        }

        /// <summary>
        /// F-075 / F-087 / F-092: Styles and lays out all MainMenuButtons (PLAY, CAMPAIGN, SETTINGS, CREDITS, EXIT)
        /// in MotorBrawl's unified Cartoon Arcade pill theme with crisp InkNavy comic borders, drop shadows,
        /// hover/select juice, symmetric margins, and dead-centered ALL-CAPS bold labels.
        /// </summary>
        public static void LayoutMainMenuButtons()
        {
            GameObject mainBtns = FindIncludingInactive("MainMenuButtons");
            if (mainBtns == null) return;

            int count = mainBtns.transform.childCount;
            bool compactSix = count >= 6;
            bool compactFive = count == 5;

            RectTransform mRt = mainBtns.GetComponent<RectTransform>();
            if (mRt != null)
            {
                mRt.anchorMin = new Vector2(0.5f, 0.5f);
                mRt.anchorMax = new Vector2(0.5f, 0.5f);
                mRt.pivot = new Vector2(0.5f, 0.5f);
                mRt.localScale = Vector3.one;
                mRt.anchoredPosition = new Vector2(0f, compactSix ? 124f : (compactFive ? 128f : 104f));
            }

            float[] rowYs = compactSix
                ? new[] { 16f, -64f, -144f, -224f, -304f, -384f }
                : (compactFive
                    ? new[] { -10f, -106f, -202f, -298f, -394f }
                    : new[] { -26f, -134f, -242f, -350f });
            Vector2 btnSize = compactSix
                ? new Vector2(368f, 64f)
                : (compactFive ? new Vector2(368f, 72f) : new Vector2(384f, 84f));
            float fontMax = compactSix ? 31f : (compactFive ? 35f : 40f);
            float rowStep = compactSix ? 80f : (compactFive ? 96f : 108f);

            for (int i = 0; i < count; i++)
            {
                Transform bt = mainBtns.transform.GetChild(i);
                if (bt == null) continue;

                RectTransform bRt = bt.GetComponent<RectTransform>();
                if (bRt != null)
                {
                    bRt.anchorMin = new Vector2(0.5f, 0.5f);
                    bRt.anchorMax = new Vector2(0.5f, 0.5f);
                    bRt.pivot = new Vector2(0.5f, 0.5f);
                    bRt.localScale = Vector3.one;
                    bRt.sizeDelta = btnSize;
                    float y = i < rowYs.Length ? rowYs[i] : (rowYs[rowYs.Length - 1] - rowStep * (i - rowYs.Length + 1));
                    bRt.anchoredPosition = new Vector2(0f, y);
                }

                string lowerName = bt.name.ToLowerInvariant();
                Color fillCol;
                Color textCol;
                bool darkFill;
                if (lowerName.Contains("play") || (i == 0 && !lowerName.Contains("campaign")))
                {
                    fillCol = CartoonUITheme.Emerald;
                    textCol = CartoonUITheme.InkNavy;
                    darkFill = false;
                }
                else if (lowerName.Contains("campaign"))
                {
                    fillCol = CartoonUITheme.SunGold;
                    textCol = CartoonUITheme.InkNavy;
                    darkFill = false;
                }
                else if (lowerName.Contains("career") || lowerName.Contains("garage"))
                {
                    fillCol = CartoonUITheme.HotOrange;
                    textCol = CartoonUITheme.InkNavy;
                    darkFill = false;
                }
                else if (lowerName.Contains("setting") || lowerName.Contains("option"))
                {
                    fillCol = CartoonUITheme.ArcadeBlue;
                    textCol = CartoonUITheme.InkNavy;
                    darkFill = false;
                }
                else if (lowerName.Contains("credit"))
                {
                    fillCol = CartoonUITheme.RoyalPurple;
                    textCol = CartoonUITheme.SunGold;
                    darkFill = true;
                }
                else if (lowerName.Contains("exit") || lowerName.Contains("quit"))
                {
                    fillCol = CartoonUITheme.CoralRed;
                    textCol = Color.white;
                    darkFill = true;
                }
                else
                {
                    fillCol = CartoonUITheme.CreamCard;
                    textCol = CartoonUITheme.InkNavy;
                    darkFill = false;
                }

                Image bImg = bt.GetComponent<Image>();
                if (bImg != null)
                {
                    CartoonUITheme.StyleComicBox(bImg, fillCol, pill: false, shadowOffsetY: -7f, addInkBorder: true);
                }

                Button btn = bt.GetComponent<Button>();
                if (btn != null)
                {
                    btn.transition = Selectable.Transition.ColorTint;
                    ColorBlock cb = btn.colors;
                    cb.normalColor = Color.white;
                    cb.highlightedColor = new Color(1.00f, 0.96f, 0.72f, 1f);
                    cb.selectedColor = new Color(1.00f, 0.92f, 0.56f, 1f);
                    cb.pressedColor = new Color(0.84f, 0.84f, 0.88f, 1f);
                    cb.disabledColor = new Color(0.65f, 0.65f, 0.70f, 0.7f);
                    cb.colorMultiplier = 1f;
                    cb.fadeDuration = 0.08f;
                    btn.colors = cb;
                }

                CartoonUITheme.AttachButtonJuice(bt.gameObject, 1.09f);
                CartoonButtonJuice juice = bt.GetComponent<CartoonButtonJuice>();
                if (juice != null)
                {
                    // F-100: Jaunty alternating 1998 cursed-arcade comic button slant!
                    juice.BaseTiltZ = (i % 2 == 0) ? -1.4f : 1.4f;
                    bt.localRotation = Quaternion.Euler(0f, 0f, juice.BaseTiltZ);
                }

                TextMeshProUGUI lbl = null;
                foreach (TextMeshProUGUI candidate in bt.GetComponentsInChildren<TextMeshProUGUI>(true))
                {
                    if (candidate != null && candidate.gameObject.name != "CareerLevelBadgeText")
                    {
                        lbl = candidate;
                        break;
                    }
                }
                if (lbl != null)
                {
                    RectTransform lRt = lbl.rectTransform;
                    if (lRt != null)
                    {
                        lRt.anchorMin = Vector2.zero;
                        lRt.anchorMax = Vector2.one;
                        lRt.pivot = new Vector2(0.5f, 0.5f);
                        lRt.offsetMin = new Vector2(24f, 4f);
                        lRt.offsetMax = new Vector2(-24f, -4f);
                        lRt.anchoredPosition = Vector2.zero;
                        lRt.localRotation = Quaternion.identity;
                        lRt.localScale = Vector3.one;
                    }
                    lbl.margin = Vector4.zero;
                    lbl.text = (lbl.text ?? "").Trim().ToUpperInvariant();
                    lbl.alignment = TextAlignmentOptions.Center;
                    CartoonUITheme.StyleComicText(lbl, fontMax, textCol, bold: true, addShadow: darkFill);
                    TMP_FontAsset displayFont = CartoonUITheme.GetCursedDisplayFont();
                    if (displayFont != null)
                    {
                        lbl.font = displayFont;
                        lbl.fontStyle = FontStyles.Normal;
                    }
                    lbl.characterSpacing = 1.6f;
                    lbl.enableWordWrapping = false;
                    lbl.enableAutoSizing = true;
                    lbl.fontSizeMin = 17f;
                    lbl.fontSizeMax = fontMax;
                }

                Transform border = bt.Find("MB_ComicBorder");
                if (border != null) border.SetAsLastSibling();
            }
        }

        private static void BeautifyLobby()
        {
            // 1. Top-left Back Button -> stretch BackButtonSet full-screen and normalize Back Button from distorted
            //    (160x30, scale 1.0x3.59) into a crisp 166x58 capsule aligned at (20, -14) mirroring Online Play!
            GameObject backSet = GameObject.Find("BackButtonSet");
            if (backSet != null)
            {
                RectTransform bsRt = backSet.GetComponent<RectTransform>();
                if (bsRt != null)
                {
                    bsRt.anchorMin = Vector2.zero;
                    bsRt.anchorMax = Vector2.one;
                    bsRt.offsetMin = Vector2.zero;
                    bsRt.offsetMax = Vector2.zero;
                    bsRt.localScale = Vector3.one;
                }

                Transform bgT = backSet.transform.Find("Background");
                if (bgT != null) bgT.gameObject.SetActive(false);

                Transform backBtnT = backSet.transform.Find("Back Button");
                if (backBtnT != null)
                {
                    RectTransform bRt = backBtnT.GetComponent<RectTransform>();
                    if (bRt != null)
                    {
                        bRt.anchorMin = new Vector2(0f, 1f);
                        bRt.anchorMax = new Vector2(0f, 1f);
                        bRt.pivot = new Vector2(0f, 1f);
                        bRt.localScale = Vector3.one;
                        bRt.anchoredPosition = new Vector2(20f, -14f);
                        bRt.sizeDelta = new Vector2(166f, 58f);
                    }

                    Image img = backBtnT.GetComponent<Image>();
                    if (img != null)
                        CartoonUITheme.StyleComicBox(img, CartoonUITheme.CreamCard, pill: true, shadowOffsetY: -5f, addInkBorder: true);

                    Transform iconT = backBtnT.Find("Icon");
                    if (iconT != null)
                    {
                        RectTransform iRt = iconT.GetComponent<RectTransform>();
                        if (iRt != null)
                        {
                            iRt.anchorMin = new Vector2(0f, 0.5f);
                            iRt.anchorMax = new Vector2(0f, 0.5f);
                            iRt.pivot = new Vector2(0.5f, 0.5f);
                            iRt.localScale = Vector3.one;
                            iRt.anchoredPosition = new Vector2(36f, 0f);
                            iRt.sizeDelta = new Vector2(32f, 32f);
                        }
                        Image iImg = iconT.GetComponent<Image>();
                        if (iImg != null)
                        {
                            CartoonUITheme.EnsurePreserveAspect(iImg);
                            iImg.color = CartoonUITheme.InkNavy;
                        }
                    }

                    if (backBtnT.Find("MB_BackLabel") == null)
                    {
                        TextMeshProUGUI backLbl = CartoonUITheme.CreateComicText("MB_BackLabel", backBtnT,
                            Vector2.zero, Vector2.one, new Vector2(56f, 0f), new Vector2(-14f, 0f),
                            "BACK", 22f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center, bold: true, addShadow: false);
                        backLbl.enableWordWrapping = false;
                        backLbl.enableAutoSizing = true;
                        backLbl.fontSizeMin = 14f;
                        backLbl.fontSizeMax = 22f;
                    }

                    Transform border = backBtnT.Find("MB_ComicBorder");
                    if (border != null) border.SetAsLastSibling();

                    CartoonUITheme.AttachButtonJuice(backBtnT.gameObject, 1.06f);
                }
            }

            // 2. F-210: Hide legacy Parsec globe button ("Online Button") on ALL platforms (Windows, macOS, Linux)
            //    since standalone Online Multiplayer (OnlineMenuUI) replaces Parsec cleanly in the top-right slot!
            foreach (Button b in Object.FindObjectsOfType<Button>(true))
            {
                if (b == null) continue;
                string n = b.gameObject.name.ToLowerInvariant();
                bool isLegacyParsecBtn = (n.Contains("parsec") && !n.Contains("start") && !n.Contains("stop"))
                    || b.gameObject.name == "Online Button";
                if (isLegacyParsecBtn)
                {
                    b.gameObject.SetActive(false);
                }
            }

            // F-126: Exact visual centers of the 4 Garage Lobby bays delimited by EdgeLines (-450, 0, +450)
            // Bay 1: [-960..-450] -> -705 | Bay 2: [-450..0] -> -225 | Bay 3: [0..+450] -> +225 | Bay 4: [+450..+960] -> +705
            float[] bayCentersX = { -705f, -225f, 225f, 705f };

            // 3. Inactive bay "PRESS START OR CLICK" join pills -> ruler-level uniform horizontal row across all 4 bays,
            //    cleanly below both the top-left Back button and the expanded 2-row GameModePanel!
            InactiveScreensManager inactiveMgr = Object.FindObjectOfType<InactiveScreensManager>(true);
            if (inactiveMgr != null)
            {
                Canvas rootCanvas = inactiveMgr.GetComponentInParent<Canvas>();
                RectTransform canvasRt = rootCanvas != null ? rootCanvas.GetComponent<RectTransform>() : null;
                Vector3 canvasScale = rootCanvas != null ? rootCanvas.transform.lossyScale : Vector3.one;

                // Target Y in 1920x1080 canvas coordinates: +376 puts pill at y=+352..+400
                // (18px below expanded 2-row GameModePanel bottom edge at +418, and 68px below Back/Online buttons at +468!)
                const float targetCanvasY = 376f;

                for (int i = 0; i < inactiveMgr.transform.childCount; i++)
                {
                    Transform slotDim = inactiveMgr.transform.GetChild(i);
                    Image dimImg = slotDim.GetComponent<Image>();
                    if (dimImg != null && dimImg.color.a > 0.15f)
                    {
                        // F-148: Clearly darken unoccupied Lobby player slots so inactive bays read as empty!
                        dimImg.color = new Color(0.025f, 0.015f, 0.065f, 0.68f);
                    }

                    TextMeshProUGUI promptTxt = slotDim.GetComponentInChildren<TextMeshProUGUI>(true);
                    if (promptTxt != null && promptTxt.transform.parent != null)
                    {
                        Transform parentT = promptTxt.transform.parent;
                        Vector3 pLossy = parentT.lossyScale;
                        float relX = Mathf.Abs(canvasScale.x) > 0.0001f ? Mathf.Abs(pLossy.x / canvasScale.x) : 1f;
                        float relY = Mathf.Abs(canvasScale.y) > 0.0001f ? Mathf.Abs(pLossy.y / canvasScale.y) : 1f;
                        if (relX < 0.01f) relX = 1f;
                        if (relY < 0.01f) relY = 1f;
                        Vector3 invScale = new Vector3(1f / relX, 1f / relY, 1f);

                        // Compute exact local position inside this non-uniform BlackScreen bay so all 4 pills align dead-level!
                        Vector2 localPos = Vector2.zero;
                        if (canvasRt != null && i < bayCentersX.Length)
                        {
                            Vector3 worldTarget = canvasRt.TransformPoint(new Vector3(bayCentersX[i], targetCanvasY, 0f));
                            Vector3 localTarget = parentT.InverseTransformPoint(worldTarget);
                            localPos = new Vector2(localTarget.x, localTarget.y);
                        }

                        RectTransform pRt = promptTxt.rectTransform;
                        pRt.anchorMin = new Vector2(0.5f, 0.5f);
                        pRt.anchorMax = new Vector2(0.5f, 0.5f);
                        pRt.pivot = new Vector2(0.5f, 0.5f);
                        pRt.anchoredPosition = localPos;
                        pRt.localScale = invScale;
                        pRt.sizeDelta = new Vector2(346f, 52f);

                        promptTxt.margin = Vector4.zero;
                        promptTxt.text = "PRESS START OR CLICK\n<size=14><color=#FFF8E8>TO JOIN (CPU IF EMPTY)</color></size>";
                        promptTxt.alignment = TextAlignmentOptions.Center;
                        promptTxt.enableAutoSizing = false;
                        CartoonUITheme.StyleComicText(promptTxt, 18.5f, CartoonUITheme.SunGold, bold: true, addShadow: false);

                        Transform existingPill = parentT.Find("MB_JoinPromptPill");
                        GameObject pillObj;
                        if (existingPill == null)
                        {
                            pillObj = new GameObject("MB_JoinPromptPill");
                            pillObj.transform.SetParent(parentT, false);
                            pillObj.AddComponent<RectTransform>();
                            Image pillImg = pillObj.AddComponent<Image>();
                            pillImg.raycastTarget = false;
                        }
                        else
                        {
                            pillObj = existingPill.gameObject;
                        }

                        RectTransform pillRt = pillObj.GetComponent<RectTransform>();
                        pillRt.anchorMin = new Vector2(0.5f, 0.5f);
                        pillRt.anchorMax = new Vector2(0.5f, 0.5f);
                        pillRt.pivot = new Vector2(0.5f, 0.5f);
                        pillRt.anchoredPosition = localPos;
                        pillRt.localScale = invScale;
                        pillRt.sizeDelta = new Vector2(362f, 56f);

                        CartoonUITheme.StyleComicBox(pillObj.GetComponent<Image>(), CartoonUITheme.NavyPanel, pill: true, shadowOffsetY: -6f, addInkBorder: true);
                        pillObj.transform.SetSiblingIndex(promptTxt.transform.GetSiblingIndex());
                    }
                }
            }

            // 4. F-094 / F-126 / F-128: Coherent 1998 PS1 retro 384x72 PLAYER 1..4 color boxes matching HatPicker & PRESS START,
            //    with consistent chunky SunGold [<] [>] buttons cleanly inset inside the box and a floating COLOR mini-tag!
            ChangeColor[] colorPickers = Object.FindObjectsOfType<ChangeColor>(true);
            for (int i = 0; i < colorPickers.Length; i++)
            {
                ChangeColor cc = colorPickers[i];
                if (cc == null || !cc.gameObject.activeInHierarchy || cc.transform.childCount == 0) continue;

                int slotIdx = i;
                PlayerMenuInputsPressed pmi = cc.GetComponent<PlayerMenuInputsPressed>();
                if (pmi != null && pmi.playerId >= 0 && pmi.playerId < 4)
                    slotIdx = pmi.playerId;

                RectTransform ccRt = cc.GetComponent<RectTransform>();
                Transform parentT = cc.transform.parent;
                Canvas ccCanvas = cc.GetComponentInParent<Canvas>();
                RectTransform ccCanvasRt = ccCanvas != null ? ccCanvas.GetComponent<RectTransform>() : null;
                Vector3 ccCanvasScale = ccCanvas != null ? ccCanvas.transform.lossyScale : Vector3.one;
                float relX = (parentT != null && Mathf.Abs(ccCanvasScale.x) > 0.0001f) ? Mathf.Abs(parentT.lossyScale.x / ccCanvasScale.x) : 1f;
                float relY = (parentT != null && Mathf.Abs(ccCanvasScale.y) > 0.0001f) ? Mathf.Abs(parentT.lossyScale.y / ccCanvasScale.y) : 1f;
                if (relX < 0.01f) relX = 1f;
                if (relY < 0.01f) relY = 1f;

                if (ccRt != null && slotIdx >= 0 && slotIdx < bayCentersX.Length)
                {
                    ccRt.anchorMin = new Vector2(0.5f, 0.5f);
                    ccRt.anchorMax = new Vector2(0.5f, 0.5f);
                    ccRt.pivot = new Vector2(0.5f, 0.5f);
                    ccRt.localScale = new Vector3(1f / relX, 1f / relY, 1f);
                    ccRt.sizeDelta = new Vector2(384f, 72f);
                    const float targetCanvasY = -74f;
                    if (ccCanvasRt != null && parentT != null)
                    {
                        Vector3 worldTarget = ccCanvasRt.TransformPoint(new Vector3(bayCentersX[slotIdx], targetCanvasY, 0f));
                        Vector3 localTarget = parentT.InverseTransformPoint(worldTarget);
                        ccRt.anchoredPosition = new Vector2(localTarget.x, localTarget.y);
                    }
                    else
                    {
                        ccRt.anchoredPosition = new Vector2(bayCentersX[slotIdx], targetCanvasY);
                    }
                }

                // Child 0: Bg box -> exact 384x72 beveled 1998 PS1 box matching HatPicker & PRESS START (zero squashing!)
                Transform bgT = cc.transform.GetChild(0);
                RectTransform bgRt = bgT.GetComponent<RectTransform>();
                if (bgRt != null)
                {
                    bgRt.anchorMin = new Vector2(0.5f, 0.5f);
                    bgRt.anchorMax = new Vector2(0.5f, 0.5f);
                    bgRt.pivot = new Vector2(0.5f, 0.5f);
                    bgRt.localScale = Vector3.one;
                    bgRt.localRotation = Quaternion.identity;
                    bgRt.anchoredPosition = Vector2.zero;
                    bgRt.sizeDelta = new Vector2(384f, 72f);
                }
                Image barBg = bgT.GetComponent<Image>();
                if (barBg != null)
                    CartoonUITheme.StyleComicBox(barBg, barBg.color, pill: true, shadowOffsetY: -7f, addInkBorder: true);
                bgT.SetSiblingIndex(0);

                // Player Text -> dead-centered bold SDF-outlined ALL-CAPS label strictly between the inset [<] [>] buttons
                TextMeshProUGUI pTxt = null;
                foreach (TextMeshProUGUI candidate in cc.GetComponentsInChildren<TextMeshProUGUI>(true))
                {
                    if (candidate == null) continue;
                    if (candidate.gameObject.name == "MB_ArrowGlyph" || candidate.gameObject.name == "MB_ColorTagLabel") continue;
                    if (cc.buttonLeft != null && candidate.transform.IsChildOf(cc.buttonLeft.transform)) continue;
                    if (cc.buttonRight != null && candidate.transform.IsChildOf(cc.buttonRight.transform)) continue;
                    pTxt = candidate;
                    break;
                }
                if (pTxt != null)
                {
                    RectTransform tRt = pTxt.rectTransform;
                    tRt.anchorMin = new Vector2(0.5f, 0.5f);
                    tRt.anchorMax = new Vector2(0.5f, 0.5f);
                    tRt.pivot = new Vector2(0.5f, 0.5f);
                    tRt.localScale = Vector3.one;
                    tRt.localRotation = Quaternion.identity;
                    tRt.anchoredPosition = new Vector2(0f, -2f);
                    tRt.sizeDelta = new Vector2(246f, 54f);
                    pTxt.margin = Vector4.zero;
                    pTxt.text = (pTxt.text ?? "").Trim().ToUpperInvariant();
                    pTxt.alignment = TextAlignmentOptions.Center;
                    CartoonUITheme.StyleComicText(pTxt, 28f, Color.white, bold: true, addShadow: false);
                    CartoonUITheme.ApplyCrispTextOutline(pTxt, outlineWidth: 0.28f, outlineColor: CartoonUITheme.InkNavy, withUnderlayShadow: true, faceDilate: 0.06f);
                    pTxt.characterSpacing = 1.2f;
                    pTxt.enableWordWrapping = false;
                    pTxt.enableAutoSizing = true;
                    pTxt.fontSizeMin = 17f;
                    pTxt.fontSizeMax = 28f;
                }

                // F-128: Consistent chunky 48x48 retro SunGold [<] [>] buttons tucked cleanly INSIDE the 384x72 box (±158px = 10px inset!)
                StyleLobbyColorArrowButton(cc.buttonLeft, isLeft: true);
                StyleLobbyColorArrowButton(cc.buttonRight, isLeft: false);

                // F-128: Matching floating "COLOR (UP/DN)" mini-tag perched cleanly on top edge (mirrors HatMiniTag below!)
                Transform existingTag = cc.transform.Find("MB_ColorMiniTag");
                GameObject tagObj = existingTag != null ? existingTag.gameObject : new GameObject("MB_ColorMiniTag", typeof(RectTransform), typeof(Image));
                if (existingTag == null)
                    tagObj.transform.SetParent(cc.transform, false);
                RectTransform tagRt = tagObj.GetComponent<RectTransform>();
                tagRt.anchorMin = new Vector2(0.5f, 0.5f);
                tagRt.anchorMax = new Vector2(0.5f, 0.5f);
                tagRt.pivot = new Vector2(0.5f, 0.5f);
                tagRt.localScale = Vector3.one;
                tagRt.localRotation = Quaternion.identity;
                tagRt.anchoredPosition = new Vector2(0f, 39f);
                tagRt.sizeDelta = new Vector2(146f, 26f);
                Image tagBg = tagObj.GetComponent<Image>();
                tagBg.raycastTarget = false;
                CartoonUITheme.StyleComicBox(tagBg, CartoonUITheme.NavyPanel, pill: true, shadowOffsetY: -2f, addInkBorder: true);

                Transform existingTagLbl = tagObj.transform.Find("MB_ColorTagLabel");
                TextMeshProUGUI tagLbl;
                if (existingTagLbl != null)
                {
                    tagLbl = existingTagLbl.GetComponent<TextMeshProUGUI>();
                }
                else
                {
                    tagLbl = CartoonUITheme.CreateComicText("MB_ColorTagLabel", tagObj.transform,
                        Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                        "COLOR (UP/DN)", 12.5f, CartoonUITheme.SunGold, TextAlignmentOptions.Center, bold: true, addShadow: false);
                }
                if (tagLbl != null)
                {
                    tagLbl.raycastTarget = false;
                    tagLbl.enableWordWrapping = false;
                    tagLbl.enableAutoSizing = true;
                    tagLbl.fontSizeMin = 9.5f;
                    tagLbl.fontSizeMax = 12.5f;
                }
                Transform tagBorder = tagObj.transform.Find("MB_ComicBorder");
                if (tagBorder != null) tagBorder.SetAsLastSibling();

                // Clean draw order: Bg -> Player Text -> Left/Right Buttons -> Top COLOR Mini-Tag
                if (pTxt != null) pTxt.transform.SetAsLastSibling();
                if (cc.buttonLeft != null) cc.buttonLeft.transform.SetAsLastSibling();
                if (cc.buttonRight != null) cc.buttonRight.transform.SetAsLastSibling();
                tagObj.transform.SetAsLastSibling();
            }

            // 5. F-094 / F-126 / F-128: Thicker, dead-centered bottom READY / PRESS START buttons (384x72) aligned via canvas-to-local projection!
            DoneButtonManager doneMgr = Object.FindObjectOfType<DoneButtonManager>(true);
            DoneButtonScript[] doneBtns = Object.FindObjectsOfType<DoneButtonScript>(true);
            for (int i = 0; i < doneBtns.Length; i++)
            {
                DoneButtonScript db = doneBtns[i];
                if (db == null) continue;

                int slotIdx = ResolveDoneButtonSlot(db, doneMgr, i);
                RectTransform rt = db.GetComponent<RectTransform>();
                Transform parentT = db.transform.parent;
                Canvas dbCanvas = db.GetComponentInParent<Canvas>();
                RectTransform dbCanvasRt = dbCanvas != null ? dbCanvas.GetComponent<RectTransform>() : null;
                Vector3 dbCanvasScale = dbCanvas != null ? dbCanvas.transform.lossyScale : Vector3.one;
                float relX = (parentT != null && Mathf.Abs(dbCanvasScale.x) > 0.0001f) ? Mathf.Abs(parentT.lossyScale.x / dbCanvasScale.x) : 1f;
                float relY = (parentT != null && Mathf.Abs(dbCanvasScale.y) > 0.0001f) ? Mathf.Abs(parentT.lossyScale.y / dbCanvasScale.y) : 1f;
                if (relX < 0.01f) relX = 1f;
                if (relY < 0.01f) relY = 1f;

                if (rt != null && slotIdx >= 0 && slotIdx < bayCentersX.Length)
                {
                    // Place dead-center in each bay at canvasY=-404 (equal vertical pitch from Color=-74 and Hat=-240!)
                    rt.anchorMin = new Vector2(0.5f, 0.5f);
                    rt.anchorMax = new Vector2(0.5f, 0.5f);
                    rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.localScale = new Vector3(1f / relX, 1f / relY, 1f);
                    rt.sizeDelta = new Vector2(384f, 72f);
                    const float targetCanvasY = -404f;
                    if (dbCanvasRt != null && parentT != null)
                    {
                        Vector3 worldTarget = dbCanvasRt.TransformPoint(new Vector3(bayCentersX[slotIdx], targetCanvasY, 0f));
                        Vector3 localTarget = parentT.InverseTransformPoint(worldTarget);
                        rt.anchoredPosition = new Vector2(localTarget.x, localTarget.y);
                    }
                    else
                    {
                        rt.anchoredPosition = new Vector2(bayCentersX[slotIdx], targetCanvasY);
                    }
                }

                Image img = db.GetComponent<Image>();
                if (img != null)
                    CartoonUITheme.StyleComicBox(img, CartoonUITheme.CreamCard, pill: true, shadowOffsetY: -7f, addInkBorder: true);
                CartoonUITheme.AttachButtonJuice(db.gameObject, 1.055f);

                TextMeshProUGUI txt = db.GetComponentInChildren<TextMeshProUGUI>(true);
                if (txt != null)
                {
                    RectTransform tRt = txt.rectTransform;
                    tRt.anchorMin = Vector2.zero;
                    tRt.anchorMax = Vector2.one;
                    tRt.pivot = new Vector2(0.5f, 0.5f);
                    tRt.offsetMin = new Vector2(18f, 4f);
                    tRt.offsetMax = new Vector2(-18f, -4f);
                    tRt.anchoredPosition = Vector2.zero;
                    tRt.localScale = Vector3.one;
                    txt.margin = Vector4.zero;
                    txt.text = "PRESS START";
                    txt.alignment = TextAlignmentOptions.Center;
                    CartoonUITheme.StyleComicText(txt, 27f, CartoonUITheme.InkNavy, bold: true, addShadow: false);
                    txt.characterSpacing = 1.2f;
                    txt.enableWordWrapping = false;
                    txt.enableAutoSizing = true;
                    txt.fontSizeMin = 17f;
                    txt.fontSizeMax = 27f;
                }
            }

            // 6. Polish Parsec modals
            string[] parsecModals = { "CreateParsecRoom", "CloseParsecRoom", "Authentication" };
            for (int i = 0; i < parsecModals.Length; i++)
            {
                GameObject m = FindIncludingInactive(parsecModals[i]);
                if (m == null) continue;
                Transform bgT = m.transform.Find("Bg");
                if (bgT != null)
                {
                    Image bg = bgT.GetComponent<Image>();
                    if (bg != null)
                        CartoonUITheme.StyleComicBox(bg, CartoonUITheme.NavyPanel, pill: false, shadowOffsetY: -6f, addInkBorder: true);
                }
            }

            // 7. F-266: Disable EventSystem UI Navigation on ALL Lobby buttons (BackButton, DoneButtons,
            //    ChangeColor arrows, etc.) and clear any selection so Gamepad inputs NEVER submit BackButton!
            foreach (Selectable sel in Object.FindObjectsOfType<Selectable>(true))
            {
                if (sel == null) continue;
                Navigation nav = sel.navigation;
                nav.mode = Navigation.Mode.None;
                sel.navigation = nav;
            }
            if (UnityEngine.EventSystems.EventSystem.current != null)
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);

            LastLobbyBeautifySceneHandle = SceneManager.GetActiveScene().handle;
        }

        private static void StyleLobbyColorArrowButton(Button btn, bool isLeft)
        {
            if (btn == null) return;

            RectTransform rt = btn.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.localScale = Vector3.one;
                rt.localRotation = Quaternion.identity;
                rt.sizeDelta = new Vector2(48f, 48f);
                rt.anchoredPosition = new Vector2(isLeft ? -158f : 158f, 0f);
            }

            Image img = btn.GetComponent<Image>();
            if (img != null)
            {
                img.preserveAspect = false;
                CartoonUITheme.StyleComicBox(img, CartoonUITheme.SunGold, pill: true, shadowOffsetY: -3f, addInkBorder: true);
            }

            btn.transition = Selectable.Transition.ColorTint;
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1f, 1f, 1f, 1f);
            cb.pressedColor = new Color(0.88f, 0.88f, 0.88f, 1f);
            cb.selectedColor = Color.white;
            cb.disabledColor = new Color(0.75f, 0.75f, 0.75f, 0.65f);
            cb.colorMultiplier = 1f;
            cb.fadeDuration = 0.06f;
            btn.colors = cb;

            Transform existingGlyph = btn.transform.Find("MB_ArrowGlyph");
            TextMeshProUGUI glyphTxt;
            if (existingGlyph != null)
            {
                glyphTxt = existingGlyph.GetComponent<TextMeshProUGUI>();
            }
            else
            {
                glyphTxt = CartoonUITheme.CreateComicText("MB_ArrowGlyph", btn.transform,
                    Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    isLeft ? "<" : ">", 26f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center, bold: true, addShadow: false);
            }
            if (glyphTxt != null)
            {
                glyphTxt.text = isLeft ? "<" : ">";
                glyphTxt.raycastTarget = false;
                glyphTxt.margin = Vector4.zero;
                glyphTxt.alignment = TextAlignmentOptions.Center;
                CartoonUITheme.StyleComicText(glyphTxt, 26f, CartoonUITheme.InkNavy, bold: true, addShadow: false);
                RectTransform gRt = glyphTxt.rectTransform;
                gRt.localScale = Vector3.one;
                gRt.localRotation = Quaternion.identity;
            }

            Transform border = btn.transform.Find("MB_ComicBorder");
            if (border != null) border.SetAsLastSibling();

            CartoonUITheme.AttachButtonJuice(btn.gameObject, 1.10f);
        }

        private static int ResolveDoneButtonSlot(DoneButtonScript db, DoneButtonManager mgr, int fallback)
        {
            if (db == null) return Mathf.Clamp(fallback, 0, 3);
            if (mgr != null)
            {
                for (int s = 0; s < 4; s++)
                {
                    if (mgr.GetButton(s) == db) return s;
                }
            }
            string n = db.gameObject.name;
            if (n.Contains("(1)")) return 1;
            if (n.Contains("(2)")) return 2;
            if (n.Contains("(3)")) return 3;
            if (n == "DoneBttn") return 0;
            return Mathf.Clamp(fallback, 0, 3);
        }

        public static void BeautifyArenaHUDNow()
        {
            BeautifyArenaHUD();
        }

        private static void BeautifyArenaHUD()
        {
            PlayersManager pm = Object.FindObjectOfType<PlayersManager>(true);

            // 1. Sleek cartoon PlayersHUD cards (Player_1..Player_4) — tucked cleanly inside right margin (zero clipping!)
            //    with generous 28px vertical spacing so medallions never touch neighboring cards, and preserveAspect on every icon!
            //    F-206: In Co-op (FERRALLA / SCRAP) & Crown Rush, hide the 3 stock life icons and compact each card
            //    into a crisp 112x98 item-only badge flush against the right edge!
            PlayersHUD[] playerHuds = Object.FindObjectsOfType<PlayersHUD>(true);
            float[] compactRowYs = { 442f, 316f, 190f, 64f };
            bool hideLives = MotorBrawl.Core.GameModeConfig.ShouldHidePlayerLivesHud;

            for (int i = 0; i < playerHuds.Length; i++)
            {
                PlayersHUD hud = playerHuds[i];
                if (hud == null || hud.transform.childCount < 4) continue;

                // Full card right edge = 588 + 142 + 204 = 934; compact item-only right edge = 878 + 56 = 934 (26px margin!)
                // F-028: Use sibling index when hud.id hasn't been assigned yet (before TutorialWindow unhides HUD)
                // so P1..P4 never stack on row 0 or drift off-screen when playersNum < 4!
                int rowIdx = hud.transform.GetSiblingIndex();
                if (rowIdx < 0 || rowIdx >= compactRowYs.Length)
                    rowIdx = Mathf.Clamp(hud.id, 0, compactRowYs.Length - 1);
                if (hud.id != rowIdx)
                    hud.id = rowIdx;

                RectTransform hudRt = hud.GetComponent<RectTransform>();
                if (hudRt != null && rowIdx >= 0 && rowIdx < compactRowYs.Length)
                {
                    hudRt.anchoredPosition = new Vector2(hideLives ? 878f : 588f, compactRowYs[rowIdx]);
                }

                Color playerCol = ResolvePlayerCarColor(pm, hud);

                // Child 0: PlayersHUD_Background -> crisp 408x98 pill (with lives) or 112x98 compact card (item-only)
                Transform bgT = hud.transform.GetChild(0);
                RectTransform bgRt = bgT.GetComponent<RectTransform>();
                if (bgRt != null)
                {
                    bgRt.localScale = Vector3.one;
                    bgRt.sizeDelta = hideLives ? new Vector2(112f, 98f) : new Vector2(408f, 98f);
                    bgRt.anchoredPosition = hideLives ? Vector2.zero : new Vector2(142f, 0f);
                }
                Image bgImg = bgT.GetComponent<Image>();
                if (bgImg != null)
                    CartoonUITheme.StyleComicBox(bgImg, new Color(1f, 0.973f, 0.91f, 0.96f), pill: !hideLives, shadowOffsetY: -6f, addInkBorder: true);

                // Child 2: CurrentModifier container -> crisp 80x80 colored square item badge + preserveAspect item glyph!
                Transform modBoxT = hud.transform.GetChild(2);
                RectTransform modRt = modBoxT.GetComponent<RectTransform>();
                if (modRt != null)
                {
                    modRt.localScale = Vector3.one;
                    modRt.sizeDelta = new Vector2(80f, 80f);
                    modRt.anchoredPosition = Vector2.zero;
                }
                Image modBg = modBoxT.GetComponent<Image>();
                if (modBg != null)
                    CartoonUITheme.StyleComicBox(modBg, playerCol, pill: false, shadowOffsetY: -4f, addInkBorder: true);

                if (modBoxT.childCount > 0)
                {
                    Transform iconT = modBoxT.GetChild(0);
                    RectTransform icRt = iconT.GetComponent<RectTransform>();
                    if (icRt != null)
                    {
                        icRt.localScale = Vector3.one;
                        icRt.anchoredPosition = Vector2.zero;
                        icRt.sizeDelta = new Vector2(58f, 58f);
                    }
                    Image icImg = iconT.GetComponent<Image>();
                    if (icImg != null)
                        CartoonUITheme.EnsurePreserveAspect(icImg);
                }

                // Child 1: Health car life icons (White_car.PNG 692x639 = 1.08:1) -> hidden in Co-op & Crown Rush (F-206)!
                Transform healthT = hud.transform.GetChild(1);
                healthT.gameObject.SetActive(!hideLives);
                float[] lifeXs = { 104f, 186f, 268f };
                for (int h = 0; h < healthT.childCount; h++)
                {
                    Transform lifeT = healthT.GetChild(h);
                    RectTransform lRt = lifeT.GetComponent<RectTransform>();
                    if (lRt != null)
                    {
                        lRt.localScale = Vector3.one;
                        lRt.sizeDelta = new Vector2(78f, 72f);
                        if (h < lifeXs.Length)
                            lRt.anchoredPosition = new Vector2(lifeXs[h], 0f);
                    }

                    Image lifeImg = lifeT.GetComponent<Image>();
                    if (lifeImg != null)
                    {
                        CartoonUITheme.EnsurePreserveAspect(lifeImg);
                        Shadow lsh = lifeImg.GetComponent<Shadow>();
                        if (lsh == null) lsh = lifeImg.gameObject.AddComponent<Shadow>();
                        lsh.enabled = true;
                        lsh.effectColor = new Color(0.05f, 0.07f, 0.14f, 0.65f);
                        lsh.effectDistance = new Vector2(1.5f, -2.5f);
                    }

                    // Inner Bg car silhouette child
                    if (lifeT.childCount > 0)
                    {
                        RectTransform innerBgRt = lifeT.GetChild(0).GetComponent<RectTransform>();
                        if (innerBgRt != null)
                        {
                            innerBgRt.localScale = Vector3.one;
                            innerBgRt.sizeDelta = new Vector2(78f, 72f);
                            innerBgRt.anchoredPosition = Vector2.zero;
                        }
                        CartoonUITheme.EnsurePreserveAspect(lifeT.GetChild(0).GetComponent<Image>());
                    }
                }

                // Child 3: DeadHUD overlay -> trim legacy 408x378.1 (-1,-1) box down to sleek 408x98 dark KO banner + crisp skull!
                Transform deadT = hud.transform.GetChild(3);
                if (hideLives) deadT.gameObject.SetActive(false);
                for (int d = 0; d < deadT.childCount; d++)
                {
                    Transform dc = deadT.GetChild(d);
                    string dn = dc.name.ToLowerInvariant();
                    RectTransform dRt = dc.GetComponent<RectTransform>();
                    Image dImg = dc.GetComponent<Image>();
                    if (dn.Contains("dead") && !dn.Contains("line"))
                    {
                        if (dRt != null)
                        {
                            dRt.localScale = Vector3.one;
                            dRt.sizeDelta = new Vector2(408f, 98f);
                            dRt.anchoredPosition = new Vector2(142f, 0f);
                        }
                        if (dImg != null)
                            CartoonUITheme.StyleComicBox(dImg, new Color(0.10f, 0.12f, 0.20f, 0.88f), pill: true, shadowOffsetY: 0f, addInkBorder: true, borderColor: CartoonUITheme.CoralRed);
                    }
                    else if (dn.Contains("deadline") || (dImg != null && dImg.sprite != null && dImg.sprite.name.ToLowerInvariant().Contains("skull")))
                    {
                        if (dRt != null)
                        {
                            dRt.localScale = Vector3.one;
                            dRt.sizeDelta = new Vector2(60f, 60f);
                            dRt.anchoredPosition = new Vector2(142f, 0f);
                        }
                        if (dImg != null)
                        {
                            CartoonUITheme.EnsurePreserveAspect(dImg);
                            dImg.color = CartoonUITheme.CoralRed;
                        }
                    }
                }

                // Circular Player Medallion (P1..P4) tucked cleanly on top-left corner of the card (last child!)
                Transform existingBadge = hud.transform.Find("MB_PlayerMedallion");
                if (existingBadge == null)
                {
                    GameObject badge = new GameObject("MB_PlayerMedallion");
                    badge.transform.SetParent(hud.transform, false);
                    badge.transform.SetAsLastSibling();
                    RectTransform bRt = badge.AddComponent<RectTransform>();
                    bRt.anchorMin = new Vector2(0.5f, 0.5f);
                    bRt.anchorMax = new Vector2(0.5f, 0.5f);
                    bRt.pivot = new Vector2(0.5f, 0.5f);
                    bRt.anchoredPosition = new Vector2(hideLives ? -48f : -42f, 36f);
                    bRt.sizeDelta = new Vector2(42f, 42f);
                    Image bImg = badge.AddComponent<Image>();
                    bImg.raycastTarget = false;
                    CartoonUITheme.StyleComicCircle(bImg, playerCol, -3f, true);

                    CartoonUITheme.CreateComicText("PNum", badge.transform,
                        Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                        $"P{hud.id + 1}", 17f, Color.white, TextAlignmentOptions.Center, true, true);
                }
                else
                {
                    RectTransform bRt = existingBadge.GetComponent<RectTransform>();
                    if (bRt != null) bRt.anchoredPosition = new Vector2(hideLives ? -48f : -42f, 36f);
                }
            }

            // 2. Start Countdown ("3 / 2 / 1 / Drive them wild!") — F-114 / F-139:
            //    Eliminate the legacy non-uniform (6.03 x 10.66) RectTransform scale stretch & tiny 10px bitmap font
            //    that made countdown text look low-resolution and off-center! Render at true 1:1 native HD font sizes
            //    (240pt for 3/2/1, 124pt for DRIVE THEM WILD!) with smooth 86pt vector SDF, warm sunset gradient,
            //    thick 360-degree InkNavy SDF outline + drop shadow, and disable legacy MoveInitText physics drift.
            GameObject startAnim = FindIncludingInactive("StartAnimation");
            if (startAnim != null)
            {
                TMP_FontAsset countdownFont = CartoonUITheme.GetHighResCountdownFont();
                VertexGradient arcadeGoldGrad = new VertexGradient(
                    new Color(1.00f, 0.97f, 0.48f, 1f),
                    new Color(1.00f, 0.97f, 0.48f, 1f),
                    new Color(1.00f, 0.54f, 0.08f, 1f),
                    new Color(1.00f, 0.54f, 0.08f, 1f));

                foreach (TextMeshProUGUI tmp in startAnim.GetComponentsInChildren<TextMeshProUGUI>(true))
                {
                    if (tmp == null) continue;
                    bool isGoBanner = tmp.gameObject.name.IndexOf("BeatThemUp", System.StringComparison.OrdinalIgnoreCase) >= 0;

                    RectTransform rt = tmp.rectTransform;
                    if (rt != null)
                    {
                        rt.anchorMin = new Vector2(0.5f, 0.5f);
                        rt.anchorMax = new Vector2(0.5f, 0.5f);
                        rt.pivot = new Vector2(0.5f, 0.5f);
                        rt.localScale = Vector3.one;
                        rt.localRotation = Quaternion.identity;
                        rt.anchoredPosition = Vector2.zero;
                        rt.sizeDelta = isGoBanner ? new Vector2(1680f, 260f) : new Vector2(640f, 340f);
                    }

                    MoveInitText legacyMove = tmp.GetComponent<MoveInitText>();
                    if (legacyMove != null) legacyMove.enabled = false;
                    SphereCollider legacyCol = tmp.GetComponent<SphereCollider>();
                    if (legacyCol != null) legacyCol.enabled = false;
                    Rigidbody legacyRb = tmp.GetComponent<Rigidbody>();
                    if (legacyRb != null)
                    {
                        legacyRb.isKinematic = true;
                        legacyRb.useGravity = false;
                    }

                    if (countdownFont != null) tmp.font = countdownFont;
                    float nativeSize = isGoBanner ? 156f : 272f;
                    CartoonUITheme.StyleComicText(tmp, nativeSize, Color.white, bold: false, addShadow: false, forceCartoonFont: false);
                    // F-142: Keep authentic upright retro pixel Jersey10 geometry (no italic slant!) at crisp 1:1 HD resolution
                    tmp.fontStyle = FontStyles.Normal;
                    tmp.alignment = TextAlignmentOptions.Center;
                    tmp.enableWordWrapping = false;
                    tmp.overflowMode = TextOverflowModes.Overflow;
                    tmp.enableVertexGradient = true;
                    tmp.colorGradient = arcadeGoldGrad;
                    tmp.color = Color.white;
                    CartoonUITheme.ApplyCrispTextOutline(
                        tmp,
                        outlineWidth: 0.20f,
                        outlineColor: CartoonUITheme.InkNavy,
                        withUnderlayShadow: true,
                        faceDilate: 0.04f);

                    // F-143: Ensure TMP never resets fontSharedMaterial when RaceStartAnim activates 3/2/1/GO from inactive!
                    CountdownOutlineKeeper keeper = tmp.GetComponent<CountdownOutlineKeeper>()
                        ?? tmp.gameObject.AddComponent<CountdownOutlineKeeper>();
                    keeper.Configure(countdownFont, 0.20f, CartoonUITheme.InkNavy, true, 0.04f);
                }
            }

            // 3. Tutorial Window (disable legacy Normal-time Animator that freezes mid-popup when timeScale->1e-6,
            //    display redesigned 1920x1080 cartoon card at crisp full scale, and nest prompt pill cleanly in bottom band!)
            TutorialWindow tut = Object.FindObjectOfType<TutorialWindow>(true);
            if (tut != null)
            {
                Animator tutAnim = tut.GetComponent<Animator>();
                if (tutAnim != null) tutAnim.enabled = false;

                RectTransform tutRt = tut.GetComponent<RectTransform>();
                if (tutRt != null)
                {
                    tutRt.anchorMin = new Vector2(0.5f, 0.5f);
                    tutRt.anchorMax = new Vector2(0.5f, 0.5f);
                    tutRt.pivot = new Vector2(0.5f, 0.5f);
                    tutRt.localScale = Vector3.one;
                    tutRt.anchoredPosition = Vector2.zero;
                    tutRt.sizeDelta = new Vector2(1740f, 978f);
                }
                Image tutImg = tut.GetComponent<Image>();
                if (tutImg != null && tutImg.enabled)
                {
                    CartoonUITheme.EnsurePreserveAspect(tutImg);
                    Shadow sh = tutImg.GetComponent<Shadow>();
                    if (sh != null) sh.enabled = false;
                    // F-153: Redesigned PSX '98 Tutorial.png / Tutorial_ca.png already includes
                    // the localized "PRESS ANY BUTTON TO START!" subtitle cleanly in its layout,
                    // so hide any legacy overlapping bottom prompt pill.
                    Transform oldPill = tut.transform.Find("MB_TutPromptPill");
                    if (oldPill != null) oldPill.gameObject.SetActive(false);
                }
            }

            // 4. In-Game Pause Menu (MenuSet) — center parent InGameMenu (was off-center at -11, +226!),
            //    keep Bg as clean full-screen dim, and frame the 4 pause buttons inside a centered NavyPanel card!
            InGameMenu inGameMenu = Object.FindObjectOfType<InGameMenu>(true);
            if (inGameMenu != null)
            {
                RectTransform igRt = inGameMenu.GetComponent<RectTransform>();
                if (igRt != null)
                {
                    igRt.anchoredPosition = Vector2.zero;
                    igRt.localScale = Vector3.one;
                }
            }

            GameObject menuSet = FindIncludingInactive("MenuSet");
            if (menuSet != null)
            {
                Transform bgT = menuSet.transform.Find("Bg");
                if (bgT != null)
                {
                    RectTransform bgRt = bgT.GetComponent<RectTransform>();
                    if (bgRt != null)
                        bgRt.anchoredPosition = Vector2.zero;

                    Image bg = bgT.GetComponent<Image>();
                    if (bg != null)
                    {
                        bg.sprite = null;
                        bg.type = Image.Type.Simple;
                        bg.color = new Color(0.035f, 0.050f, 0.115f, 0.78f);
                        Shadow oldSh = bg.GetComponent<Shadow>();
                        if (oldSh != null) oldSh.enabled = false;
                        Transform oldBorder = bgT.Find("MB_ComicBorder");
                        if (oldBorder != null) oldBorder.gameObject.SetActive(false);
                    }
                }

                // Centered cohesive Pause Card behind the 4 buttons
                Transform pauseCardT = menuSet.transform.Find("MB_PauseCard");
                if (pauseCardT == null)
                {
                    GameObject card = new GameObject("MB_PauseCard");
                    card.transform.SetParent(menuSet.transform, false);
                    card.transform.SetSiblingIndex(bgT != null ? bgT.GetSiblingIndex() + 1 : 0);
                    RectTransform cRt = card.AddComponent<RectTransform>();
                    cRt.anchorMin = new Vector2(0.5f, 0.5f);
                    cRt.anchorMax = new Vector2(0.5f, 0.5f);
                    cRt.pivot = new Vector2(0.5f, 0.5f);
                    cRt.anchoredPosition = Vector2.zero;
                    cRt.sizeDelta = new Vector2(540f, 468f);
                    Image cImg = card.AddComponent<Image>();
                    cImg.raycastTarget = false;
                    CartoonUITheme.StyleComicBox(cImg, CartoonUITheme.NavyPanel, pill: false, shadowOffsetY: -12f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);
                    EnsureModalHeaderRibbon(card.transform, "MB_PauseRibbon", "PAUSED", 300f);
                }

                string[] pauseBtns = { "Continue Button", "Replay Button", "Settings Button", "Exit Button" };
                float[] pauseYs = { 120f, 34f, -52f, -138f };
                for (int i = 0; i < pauseBtns.Length; i++)
                {
                    Transform bt = menuSet.transform.Find(pauseBtns[i]);
                    if (bt == null) continue;

                    RectTransform bRt = bt.GetComponent<RectTransform>();
                    if (bRt != null)
                    {
                        bRt.localScale = Vector3.one;
                        bRt.localRotation = Quaternion.identity;
                        bRt.sizeDelta = new Vector2(420f, 68f);
                        bRt.anchoredPosition = new Vector2(0f, pauseYs[i]);
                    }

                    Image bImg = bt.GetComponent<Image>();
                    if (bImg != null)
                        CartoonUITheme.StyleComicBox(bImg, CartoonUITheme.CreamCard, pill: true, shadowOffsetY: -5f, addInkBorder: true);
                    CartoonUITheme.AttachButtonJuice(bt.gameObject, 1.055f);

                    TextMeshProUGUI lbl = bt.GetComponentInChildren<TextMeshProUGUI>(true);
                    if (lbl != null)
                    {
                        RectTransform lRt = lbl.rectTransform;
                        lRt.anchorMin = Vector2.zero;
                        lRt.anchorMax = Vector2.one;
                        lRt.pivot = new Vector2(0.5f, 0.5f);
                        lRt.offsetMin = new Vector2(20f, 4f);
                        lRt.offsetMax = new Vector2(-20f, -4f);
                        lRt.anchoredPosition = Vector2.zero;
                        lRt.localScale = Vector3.one;
                        lRt.localRotation = Quaternion.identity;
                        lbl.margin = Vector4.zero;
                        lbl.text = (lbl.text ?? "").Trim().ToUpperInvariant();
                        lbl.alignment = TextAlignmentOptions.Center;
                        CartoonUITheme.StyleComicText(lbl, 29f, CartoonUITheme.InkNavy, bold: true, addShadow: false);
                        lbl.characterSpacing = 1.2f;
                        lbl.enableWordWrapping = false;
                        lbl.enableAutoSizing = true;
                        lbl.fontSizeMin = 17f;
                        lbl.fontSizeMax = 29f;
                    }
                }
            }

            // 5. Finish Round / Victory Screen — disable legacy Animator that resets BG to bloated 1000x800,
            //    normalize crushed 160x30 (sc=2.53) buttons, fix trophy overlap, and leave generous clearance above League card!
            FinishRoundMenu finishMenu = Object.FindObjectOfType<FinishRoundMenu>(true);
            if (finishMenu != null && finishMenu.transform.childCount > 0)
            {
                Animator finAnim = finishMenu.GetComponent<Animator>();
                if (finAnim != null) finAnim.enabled = false;

                Transform bgT = finishMenu.transform.GetChild(0);
                RectTransform bgRt = bgT.GetComponent<RectTransform>();
                if (bgRt != null)
                {
                    bgRt.localScale = Vector3.one;
                    bgRt.anchoredPosition = new Vector2(0f, 68f);
                    bgRt.sizeDelta = new Vector2(780f, 524f);
                }

                Image bgImg = bgT.GetComponent<Image>();
                if (bgImg != null)
                    CartoonUITheme.StyleComicBox(bgImg, CartoonUITheme.NavyPanel, pill: false, shadowOffsetY: -12f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);

                EnsureModalHeaderRibbon(bgT, "MB_VictoryRibbon", "MATCH COMPLETE", 380f);

                Transform trophyT = bgT.Find("trophy");
                if (trophyT != null)
                {
                    RectTransform trRt = trophyT.GetComponent<RectTransform>();
                    if (trRt != null)
                    {
                        trRt.localScale = Vector3.one;
                        trRt.anchoredPosition = new Vector2(0f, 146f);
                        trRt.sizeDelta = new Vector2(180f, 132f);
                    }
                    CartoonUITheme.EnsurePreserveAspect(trophyT.GetComponent<Image>());
                }

                Transform winTxtT = bgT.Find("WinText");
                if (winTxtT != null)
                {
                    RectTransform wRt = winTxtT.GetComponent<RectTransform>();
                    if (wRt != null)
                    {
                        wRt.localScale = Vector3.one;
                        wRt.anchoredPosition = new Vector2(0f, 22f);
                        wRt.sizeDelta = new Vector2(700f, 102f);
                    }
                    TextMeshProUGUI wt = winTxtT.GetComponent<TextMeshProUGUI>();
                    if (wt != null)
                    {
                        wt.alignment = TextAlignmentOptions.Center;
                        wt.enableAutoSizing = true;
                        wt.fontSizeMin = 30f;
                        wt.fontSizeMax = 48f;
                        CartoonUITheme.StyleComicText(wt, 46f, CartoonUITheme.SunGold, bold: true, addShadow: true);
                    }
                }

                Transform nextBtnT = bgT.Find("NextRoundButton");
                if (nextBtnT != null)
                    StyleNormalizedActionButton(nextBtnT.gameObject, new Vector2(0f, -92f), new Vector2(380f, 64f), CartoonUITheme.SunGold, CartoonUITheme.InkNavy, 28f);

                Transform exitBtnT = bgT.Find("ExitButton");
                if (exitBtnT != null)
                    StyleNormalizedActionButton(exitBtnT.gameObject, new Vector2(0f, -174f), new Vector2(380f, 64f), CartoonUITheme.CreamCard, CartoonUITheme.InkNavy, 28f);
            }

            BeautifySettingsPanels();
        }

        private static Color ResolvePlayerCarColor(PlayersManager pm, PlayersHUD hud)
        {
            if (pm != null && pm.players != null && hud != null && hud.id >= 0 && hud.id < pm.players.Length)
            {
                Transform p = pm.GetPlayer(hud.id);
                if (p != null && p.childCount > 0 && p.GetChild(0).childCount > 0)
                {
                    MeshRenderer mr = p.GetChild(0).GetChild(0).GetComponent<MeshRenderer>();
                    if (mr != null && mr.sharedMaterial != null)
                    {
                        Color c = UseGradientMaterials.GetColor(mr.sharedMaterial.name);
                        if (c.r + c.g + c.b > 0.15f)
                            return new Color(c.r, c.g, c.b, 1f);
                    }
                }
            }

            if (hud != null && hud.transform.childCount > 2)
            {
                Image modBg = hud.transform.GetChild(2).GetComponent<Image>();
                if (modBg != null && (modBg.color.r + modBg.color.g + modBg.color.b) > 0.15f)
                    return new Color(modBg.color.r, modBg.color.g, modBg.color.b, 1f);
            }

            return CartoonUITheme.GetPlayerAccentColor(hud != null ? hud.id : 0);
        }

        private static void BeautifySettingsPanels()
        {
            SettingsMenuScript[] settingsList = Object.FindObjectsOfType<SettingsMenuScript>(true);
            for (int i = 0; i < settingsList.Length; i++)
            {
                SettingsMenuScript s = settingsList[i];
                if (s == null) continue;

                bool hasDisplayRows = s.transform.Find("Windowed") != null || s.transform.Find("Resolution") != null;

                // Ensure native Language option row lives inside every Options/Settings panel (F-056)
                SettingsOptionLanguage.EnsureAttached(s.transform);

                // Normalize panel size & center at (0,0) so all rows (including Language) fit comfortably with balanced margins
                RectTransform sRt = s.GetComponent<RectTransform>();
                if (sRt != null)
                {
                    sRt.localScale = Vector3.one;
                    sRt.anchoredPosition = Vector2.zero;
                    sRt.sizeDelta = hasDisplayRows ? new Vector2(860f, 740f) : new Vector2(840f, 590f);
                }

                Image bg = s.GetComponent<Image>();
                if (bg != null)
                    CartoonUITheme.StyleComicBox(bg, CartoonUITheme.NavyPanel, pill: false, shadowOffsetY: -12f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);

                EnsureModalHeaderRibbon(s.transform, "MB_SettingsRibbon", "SETTINGS", 410f);

                Transform headerT = s.transform.Find("settingsText");
                if (headerT != null)
                    headerT.gameObject.SetActive(false);

                Transform closeT = s.transform.Find("closeButton");
                if (closeT != null)
                    StyleModalCloseXButton(closeT);

                // Normalize all 3 Volume Sliders identically (eliminating uneven scales 1.0 vs 0.85 & X offsets!)
                string[] sliderNames = { "Global Volume Slider", "OST Volume Slider", "SFX Volume Slider" };
                float[] sliderYs = hasDisplayRows ? new[] { 242f, 144f, 46f } : new[] { 168f, 64f, -40f };
                for (int k = 0; k < sliderNames.Length; k++)
                {
                    Transform rowT = s.transform.Find(sliderNames[k]);
                    if (rowT == null) continue;

                    RectTransform rRt = rowT.GetComponent<RectTransform>();
                    if (rRt != null)
                    {
                        rRt.localScale = Vector3.one;
                        rRt.anchoredPosition = new Vector2(0f, sliderYs[k]);
                        rRt.sizeDelta = new Vector2(740f, 84f);
                    }

                    Transform labelT = rowT.Find("volumeText");
                    if (labelT != null)
                    {
                        RectTransform lRt = labelT.GetComponent<RectTransform>();
                        if (lRt != null)
                        {
                            lRt.localScale = Vector3.one;
                            lRt.anchoredPosition = new Vector2(-210f, 28f);
                            lRt.sizeDelta = new Vector2(320f, 36f);
                        }
                        TextMeshProUGUI lt = labelT.GetComponent<TextMeshProUGUI>();
                        if (lt != null)
                        {
                            lt.margin = Vector4.zero;
                            lt.text = (lt.text ?? "").Trim().ToUpperInvariant();
                            lt.alignment = TextAlignmentOptions.MidlineLeft;
                            CartoonUITheme.StyleComicText(lt, 24f, CartoonUITheme.SunGold, bold: true, addShadow: false);
                        }
                    }

                    Slider sl = rowT.GetComponentInChildren<Slider>(true);
                    if (sl != null)
                    {
                        RectTransform slRt = sl.GetComponent<RectTransform>();
                        if (slRt != null)
                        {
                            slRt.localScale = Vector3.one;
                            slRt.anchoredPosition = new Vector2(0f, -14f);
                            slRt.sizeDelta = new Vector2(720f, 36f);
                        }

                        Transform trackBgT = sl.transform.Find("Background");
                        Image trackBgImg = trackBgT != null ? trackBgT.GetComponent<Image>() : null;
                        Image fillImg = sl.fillRect != null ? sl.fillRect.GetComponent<Image>() : null;
                        CartoonUITheme.StyleProgressBar(trackBgImg, fillImg, CartoonUITheme.NavyDeep, CartoonUITheme.SunGold, 22f);

                        // KEEP MotorBrawl's spinning gear icon (settingsButton.png) on slider handles with preserveAspect!
                        if (sl.handleRect != null)
                        {
                            sl.handleRect.localScale = Vector3.one;
                            sl.handleRect.sizeDelta = new Vector2(46f, 0f);
                            Image hImg = sl.handleRect.GetComponent<Image>();
                            if (hImg != null)
                            {
                                CartoonUITheme.EnsurePreserveAspect(hImg);
                                hImg.color = CartoonUITheme.CreamCard;
                                Shadow hsh = hImg.GetComponent<Shadow>();
                                if (hsh == null) hsh = hImg.gameObject.AddComponent<Shadow>();
                                hsh.enabled = true;
                                hsh.effectColor = CartoonUITheme.InkShadow;
                                hsh.effectDistance = new Vector2(0f, -3f);
                            }
                        }
                    }
                }

                // Normalize Display & Language rows inside Settings (Windowed, Resolution, Language)
                StyleSettingsOptionRow(s.transform.Find("Windowed"), -62f, "Screen Mode Text", "Window Changer", "ScreenMode Text");
                StyleSettingsOptionRow(s.transform.Find("Resolution"), -148f, "Resolution Text", "Resolution Changer", "Current Resolution Text");
                StyleSettingsOptionRow(
                    s.transform.Find(SettingsOptionLanguage.RowObjectName),
                    hasDisplayRows ? -234f : -164f,
                    SettingsOptionLanguage.TitleChildName,
                    SettingsOptionLanguage.ChangerChildName,
                    SettingsOptionLanguage.ValueTextChildName);
            }
        }

        private static void StyleSettingsOptionRow(Transform rowT, float rowY, string titleChildName, string changerChildName, string valueTextName)
        {
            if (rowT == null) return;
            RectTransform rRt = rowT.GetComponent<RectTransform>();
            if (rRt != null)
            {
                rRt.anchorMin = new Vector2(0.5f, 0.5f);
                rRt.anchorMax = new Vector2(0.5f, 0.5f);
                rRt.pivot = new Vector2(0.5f, 0.5f);
                rRt.localScale = Vector3.one;
                rRt.anchoredPosition = new Vector2(0f, rowY);
                rRt.sizeDelta = new Vector2(740f, 64f);
            }

            Transform titleT = rowT.Find(titleChildName);
            if (titleT != null)
            {
                RectTransform tRt = titleT.GetComponent<RectTransform>();
                if (tRt != null)
                {
                    tRt.anchorMin = new Vector2(0.5f, 0.5f);
                    tRt.anchorMax = new Vector2(0.5f, 0.5f);
                    tRt.pivot = new Vector2(0.5f, 0.5f);
                    tRt.localScale = Vector3.one;
                    tRt.anchoredPosition = new Vector2(-210f, 0f);
                    tRt.sizeDelta = new Vector2(300f, 52f);
                }
                TextMeshProUGUI tmp = titleT.GetComponent<TextMeshProUGUI>();
                if (tmp != null)
                {
                    tmp.margin = Vector4.zero;
                    tmp.text = (tmp.text ?? "").Trim().ToUpperInvariant();
                    tmp.alignment = TextAlignmentOptions.MidlineLeft;
                    CartoonUITheme.StyleComicText(tmp, 24f, CartoonUITheme.CreamCard, bold: true, addShadow: false);
                    tmp.enableWordWrapping = false;
                    tmp.enableAutoSizing = true;
                    tmp.fontSizeMin = 17f;
                    tmp.fontSizeMax = 24f;
                }
            }

            Transform changerT = rowT.Find(changerChildName);
            if (changerT != null)
            {
                RectTransform cRt = changerT.GetComponent<RectTransform>();
                if (cRt != null)
                {
                    cRt.anchorMin = new Vector2(0.5f, 0.5f);
                    cRt.anchorMax = new Vector2(0.5f, 0.5f);
                    cRt.pivot = new Vector2(0.5f, 0.5f);
                    cRt.localScale = Vector3.one;
                    cRt.anchoredPosition = new Vector2(165f, 0f);
                    cRt.sizeDelta = new Vector2(390f, 54f);
                }

                Transform valT = changerT.Find(valueTextName);
                if (valT != null)
                {
                    RectTransform vRt = valT.GetComponent<RectTransform>();
                    if (vRt != null)
                    {
                        vRt.anchorMin = new Vector2(0.5f, 0.5f);
                        vRt.anchorMax = new Vector2(0.5f, 0.5f);
                        vRt.pivot = new Vector2(0.5f, 0.5f);
                        vRt.localScale = Vector3.one;
                        vRt.anchoredPosition = Vector2.zero;
                        vRt.sizeDelta = new Vector2(270f, 44f);
                    }
                    TextMeshProUGUI vTmp = valT.GetComponent<TextMeshProUGUI>();
                    if (vTmp != null)
                    {
                        vTmp.alignment = TextAlignmentOptions.Center;
                        CartoonUITheme.StyleComicText(vTmp, 21f, CartoonUITheme.SunGold, bold: true, addShadow: false);
                        vTmp.enableWordWrapping = false;
                        vTmp.enableAutoSizing = true;
                        vTmp.fontSizeMin = 13.5f;
                        vTmp.fontSizeMax = 22f;
                    }
                }

                Transform leftA = changerT.Find("LeftArrow");
                if (leftA != null)
                {
                    bool hasGlyph = leftA.Find("Glyph") != null;
                    RectTransform lRt = leftA.GetComponent<RectTransform>();
                    if (lRt != null)
                    {
                        lRt.anchorMin = new Vector2(0.5f, 0.5f);
                        lRt.anchorMax = new Vector2(0.5f, 0.5f);
                        lRt.pivot = new Vector2(0.5f, 0.5f);
                        lRt.localScale = hasGlyph ? Vector3.one : new Vector3(-1f, 1f, 1f);
                        lRt.anchoredPosition = new Vector2(-162f, 0f);
                        lRt.sizeDelta = new Vector2(36f, 36f);
                    }
                    if (!hasGlyph) CartoonUITheme.EnsurePreserveAspect(leftA.GetComponent<Image>());
                    Button lBtn = leftA.GetComponent<Button>();
                    if (lBtn != null) lBtn.navigation = new Navigation { mode = Navigation.Mode.None };
                    CartoonUITheme.AttachButtonJuice(leftA.gameObject, 1.15f);
                }

                Transform rightA = changerT.Find("RightArrow");
                if (rightA != null)
                {
                    bool hasGlyph = rightA.Find("Glyph") != null;
                    RectTransform riRt = rightA.GetComponent<RectTransform>();
                    if (riRt != null)
                    {
                        riRt.anchorMin = new Vector2(0.5f, 0.5f);
                        riRt.anchorMax = new Vector2(0.5f, 0.5f);
                        riRt.pivot = new Vector2(0.5f, 0.5f);
                        riRt.localScale = Vector3.one;
                        riRt.anchoredPosition = new Vector2(162f, 0f);
                        riRt.sizeDelta = new Vector2(36f, 36f);
                    }
                    if (!hasGlyph) CartoonUITheme.EnsurePreserveAspect(rightA.GetComponent<Image>());
                    Button rBtn = rightA.GetComponent<Button>();
                    if (rBtn != null) rBtn.navigation = new Navigation { mode = Navigation.Mode.None };
                    CartoonUITheme.AttachButtonJuice(rightA.gameObject, 1.15f);
                }
            }
        }

        private static void EnsureModalHeaderRibbon(Transform modalPanel, string ribbonName, string titleText, float widthPx)
        {
            if (modalPanel == null) return;
            Transform existing = modalPanel.Find(ribbonName);
            GameObject ribbonObj;
            if (existing == null)
            {
                ribbonObj = new GameObject(ribbonName);
                ribbonObj.transform.SetParent(modalPanel, false);
                RectTransform rt = ribbonObj.AddComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 1f);
                rt.anchorMax = new Vector2(0.5f, 1f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(0f, 2f);
                rt.sizeDelta = new Vector2(widthPx, 54f);
                Image rImg = ribbonObj.AddComponent<Image>();
                rImg.raycastTarget = false;
                CartoonUITheme.StyleComicBox(rImg, CartoonUITheme.SunGold, pill: false, shadowOffsetY: -6f, addInkBorder: true, borderColor: CartoonUITheme.CoralRed);
                TextMeshProUGUI ribTxt = CartoonUITheme.CreateComicText("RibbonTitle", ribbonObj.transform,
                    Vector2.zero, Vector2.one, new Vector2(16f, 0f), new Vector2(-16f, 0f),
                    titleText, 28f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center, bold: true, addShadow: false);
                TMP_FontAsset ribFont = CartoonUITheme.GetHighResCountdownFont();
                if (ribFont != null) { ribTxt.font = ribFont; ribTxt.fontStyle = FontStyles.Normal; }
                ribTxt.enableWordWrapping = false;
                ribTxt.enableAutoSizing = true;
                ribTxt.fontSizeMin = 18f;
                ribTxt.fontSizeMax = 28f;
                CursedUiWobble wob = ribbonObj.AddComponent<CursedUiWobble>();
                wob.BaseAngleZ = -1.6f;
                wob.WobbleDegrees = 1.3f;
                wob.WobbleSpeed = 2.5f;
                wob.PulseAmount = 0.018f;
            }
            else
            {
                ribbonObj = existing.gameObject;
            }
            ribbonObj.transform.SetAsLastSibling();
        }

        private static void StyleModalCloseXButton(Transform closeT)
        {
            if (closeT == null) return;
            RectTransform cRt = closeT.GetComponent<RectTransform>();
            if (cRt != null)
            {
                cRt.anchorMin = new Vector2(1f, 1f);
                cRt.anchorMax = new Vector2(1f, 1f);
                cRt.pivot = new Vector2(1f, 1f);
                cRt.anchoredPosition = new Vector2(-18f, -18f);
            }
            Sprite exitIcon = Resources.Load<Sprite>("Sprites/UIImages/HUD/exitButton");
            CartoonUITheme.StyleCircularIconButton(closeT.gameObject, CartoonUITheme.CoralRed, exitIcon, Color.white, 58f, 11f);
            closeT.SetAsLastSibling();
        }

        private static void StyleNormalizedActionButton(GameObject btnObj, Vector2 anchoredPos, Vector2 size, Color fill, Color textCol, float fontSize)
        {
            if (btnObj == null) return;
            RectTransform rt = btnObj.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.localScale = Vector3.one;
                rt.localRotation = Quaternion.identity;
                rt.anchoredPosition = anchoredPos;
                rt.sizeDelta = size;
            }
            Image img = btnObj.GetComponent<Image>();
            if (img != null)
                CartoonUITheme.StyleComicBox(img, fill, pill: true, shadowOffsetY: -5f, addInkBorder: true);
            CartoonUITheme.AttachButtonJuice(btnObj, 1.055f);

            TextMeshProUGUI lbl = btnObj.GetComponentInChildren<TextMeshProUGUI>(true);
            if (lbl != null)
            {
                RectTransform lRt = lbl.rectTransform;
                lRt.anchorMin = Vector2.zero;
                lRt.anchorMax = Vector2.one;
                lRt.pivot = new Vector2(0.5f, 0.5f);
                lRt.offsetMin = new Vector2(20f, 4f);
                lRt.offsetMax = new Vector2(-20f, -4f);
                lRt.anchoredPosition = Vector2.zero;
                lRt.localScale = Vector3.one;
                lRt.localRotation = Quaternion.identity;
                lbl.margin = Vector4.zero;
                lbl.text = (lbl.text ?? "").Trim().ToUpperInvariant();
                lbl.alignment = TextAlignmentOptions.Center;
                CartoonUITheme.StyleComicText(lbl, fontSize, textCol, bold: true, addShadow: textCol.r + textCol.g + textCol.b > 1.4f);
                lbl.characterSpacing = 1.2f;
                lbl.enableWordWrapping = false;
                lbl.enableAutoSizing = true;
                lbl.fontSizeMin = Mathf.Max(15f, fontSize * 0.62f);
                lbl.fontSizeMax = fontSize;
            }
        }

        private static GameObject FindIncludingInactive(string targetName)
        {
            RectTransform[] all = Object.FindObjectsOfType<RectTransform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].gameObject.name == targetName)
                    return all[i].gameObject;
            }
            return null;
        }
    }

    /// <summary>
    /// Hides a decorative overlay child the instant its source Graphic (e.g. TutorialWindow Image) disables.
    /// </summary>
    public class SyncVisibilityWithGraphic : MonoBehaviour
    {
        public Graphic SourceGraphic;

        private void LateUpdate()
        {
            if (SourceGraphic == null || !SourceGraphic.enabled || !SourceGraphic.gameObject.activeInHierarchy)
            {
                gameObject.SetActive(false);
            }
        }
    }

    /// <summary>
    /// F-143: Re-applies the statically cached high-res TMP font and SDF OUTLINE_ON material whenever
    /// RaceStartAnim activates an inactive countdown label (3, 2, 1, Drive them wild!) so neither TMP's
    /// OnEnable LoadFontAsset() nor scene beautification order can ever drop the dark outline in Online Mode.
    /// </summary>
    public class CountdownOutlineKeeper : MonoBehaviour
    {
        private TMP_FontAsset _font;
        private float _outlineWidth = 0.20f;
        private Color _outlineColor = CartoonUITheme.InkNavy;
        private bool _withUnderlay = true;
        private float _faceDilate = 0.04f;
        private bool _configured;

        public void Configure(TMP_FontAsset font, float outlineWidth, Color outlineColor, bool withUnderlay, float faceDilate)
        {
            _font = font;
            _outlineWidth = outlineWidth;
            _outlineColor = outlineColor;
            _withUnderlay = withUnderlay;
            _faceDilate = faceDilate;
            _configured = true;
            Reapply();
        }

        private void OnEnable()
        {
            if (_configured)
                Reapply();
        }

        private void Reapply()
        {
            TextMeshProUGUI tmp = GetComponent<TextMeshProUGUI>();
            if (tmp == null) return;
            TMP_FontAsset targetFont = _font != null ? _font : CartoonUITheme.GetHighResCountdownFont();
            if (targetFont != null && tmp.font != targetFont)
                tmp.font = targetFont;
            CartoonUITheme.ApplyCrispTextOutline(tmp, _outlineWidth, _outlineColor, _withUnderlay, _faceDilate);
        }
    }
}
