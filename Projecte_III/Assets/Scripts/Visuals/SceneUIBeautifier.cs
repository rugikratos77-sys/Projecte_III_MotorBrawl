using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MotorBrawl.Visuals
{
    /// <summary>
    /// Upgrades EVERY existing built-in scene UI across Menu, Current Building Scene (Lobby),
    /// and ProceduralMapSceneTest (Arena HUD, Tutorial, Countdown, Pause, Settings, Victory Screen)
    /// into MotorBrawl's unified Steam-storefront Cartoon Arcade aesthetic — without shifting any
    /// legacy GetChild(x) indices or mutating scene YAML.
    /// </summary>
    public static class SceneUIBeautifier
    {
        public static void BeautifyActiveScene()
        {
            CartoonUITheme.RefreshFontCache();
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
        }

        private static void BeautifyMainMenu()
        {
            // 1. Main Menu buttons (Play, Settings, Credits, Exit): hard drop shadow + juicy spring hover
            GameObject mainBtns = GameObject.Find("MainMenuButtons");
            if (mainBtns != null)
            {
                for (int i = 0; i < mainBtns.transform.childCount; i++)
                {
                    Transform btnT = mainBtns.transform.GetChild(i);
                    Image img = btnT.GetComponent<Image>();
                    if (img != null)
                    {
                        Shadow sh = img.GetComponent<Shadow>() ?? img.gameObject.AddComponent<Shadow>();
                        sh.effectColor = CartoonUITheme.InkShadow;
                        sh.effectDistance = new Vector2(0f, -6f);
                        sh.useGraphicAlpha = true;
                    }
                    CartoonUITheme.AttachButtonJuice(btnT.gameObject, 1.07f);

                    TextMeshProUGUI label = btnT.GetComponentInChildren<TextMeshProUGUI>(true);
                    if (label != null)
                        label.fontStyle = FontStyles.Bold;
                }
            }

            // 2. Credits overlay
            GameObject creditsBg = FindIncludingInactive("BGCredits");
            if (creditsBg != null)
            {
                Image img = creditsBg.GetComponent<Image>();
                if (img != null)
                    CartoonUITheme.StyleComicBox(img, CartoonUITheme.NavyPanel, pill: false, shadowOffsetY: -10f, addInkBorder: true);

                Transform titleT = creditsBg.transform.Find("CreditsTitle");
                if (titleT != null)
                {
                    TextMeshProUGUI t = titleT.GetComponent<TextMeshProUGUI>();
                    if (t != null) CartoonUITheme.StyleComicText(t, 44f, CartoonUITheme.SunGold, true, true);
                }

                Transform bodyT = creditsBg.transform.Find("CreditsText");
                if (bodyT != null)
                {
                    TextMeshProUGUI t = bodyT.GetComponent<TextMeshProUGUI>();
                    if (t != null) CartoonUITheme.StyleComicText(t, 26f, CartoonUITheme.CreamCard, false, false);
                }

                Transform closeT = creditsBg.transform.Find("closeButton");
                if (closeT != null)
                    StyleActionButtonPreservingScale(closeT.gameObject, CartoonUITheme.CoralRed, Color.white);
            }

            BeautifySettingsPanels();
        }

        private static void BeautifyLobby()
        {
            // 1. Top-left Back Button -> clean rounded warm-cream cartoon pill
            GameObject backSet = GameObject.Find("BackButtonSet");
            if (backSet != null)
            {
                Transform bgT = backSet.transform.Find("Background");
                if (bgT != null) bgT.gameObject.SetActive(false);

                Transform backBtnT = backSet.transform.Find("Back Button");
                if (backBtnT != null)
                {
                    Image img = backBtnT.GetComponent<Image>();
                    if (img != null)
                        CartoonUITheme.StyleComicBox(img, CartoonUITheme.CreamCard, pill: true, shadowOffsetY: -5f, addInkBorder: true);
                    CartoonUITheme.AttachButtonJuice(backBtnT.gameObject, 1.07f);
                }
            }

            // 2. Top-right Parsec button -> hide non-functional Parsec globe on Apple Silicon macOS so our
            //    Lobby-aligned Online Multiplayer pill owns the top-right slot cleanly; style nicely elsewhere.
            bool hideBrokenParsec = Application.platform == RuntimePlatform.OSXPlayer
                || Application.platform == RuntimePlatform.OSXEditor;
            foreach (Button b in Object.FindObjectsOfType<Button>(true))
            {
                if (b == null) continue;
                string n = b.gameObject.name.ToLowerInvariant();
                bool isLegacyParsecBtn = (n.Contains("parsec") && !n.Contains("start") && !n.Contains("stop"))
                    || b.gameObject.name == "Online Button";
                if (isLegacyParsecBtn)
                {
                    if (hideBrokenParsec)
                    {
                        b.gameObject.SetActive(false);
                    }
                    else
                    {
                        Image img = b.GetComponent<Image>();
                        if (img != null)
                            CartoonUITheme.StyleComicBox(img, CartoonUITheme.CreamCard, pill: true, shadowOffsetY: -5f, addInkBorder: true);
                        CartoonUITheme.AttachButtonJuice(b.gameObject, 1.07f);
                    }
                }
            }

            // 3. Fix giant blocking "PRESS START OR CLICK" inactive bay overlays -> sleek compact comic pill ABOVE each car!
            InactiveScreensManager inactiveMgr = Object.FindObjectOfType<InactiveScreensManager>(true);
            if (inactiveMgr != null)
            {
                Canvas rootCanvas = inactiveMgr.GetComponentInParent<Canvas>();
                Vector3 canvasScale = rootCanvas != null ? rootCanvas.transform.lossyScale : Vector3.one;

                for (int i = 0; i < inactiveMgr.transform.childCount; i++)
                {
                    Transform slotDim = inactiveMgr.transform.GetChild(i);
                    Image dimImg = slotDim.GetComponent<Image>();
                    if (dimImg != null && dimImg.color.a > 0.30f)
                    {
                        // Soften bay dim tint so every stylized car & hat remains bright and inviting
                        dimImg.color = new Color(0.05f, 0.07f, 0.14f, 0.28f);
                    }

                    TextMeshProUGUI promptTxt = slotDim.GetComponentInChildren<TextMeshProUGUI>(true);
                    if (promptTxt != null && promptTxt.transform.parent != null)
                    {
                        Transform parentT = promptTxt.transform.parent;
                        // Compensate for any non-unit parent scale so pill is ALWAYS exact screen pixels!
                        Vector3 pLossy = parentT.lossyScale;
                        float relX = Mathf.Abs(canvasScale.x) > 0.0001f ? Mathf.Abs(pLossy.x / canvasScale.x) : 1f;
                        float relY = Mathf.Abs(canvasScale.y) > 0.0001f ? Mathf.Abs(pLossy.y / canvasScale.y) : 1f;
                        if (relX < 0.01f) relX = 1f;
                        if (relY < 0.01f) relY = 1f;
                        Vector3 invScale = new Vector3(1f / relX, 1f / relY, 1f);

                        // Position cleanly high above tall hats and below the top header bar
                        Vector2 badgeAnchor = new Vector2(0.5f, 0.842f);
                        RectTransform pRt = promptTxt.rectTransform;
                        pRt.anchorMin = badgeAnchor;
                        pRt.anchorMax = badgeAnchor;
                        pRt.pivot = new Vector2(0.5f, 0.5f);
                        pRt.anchoredPosition = Vector2.zero;
                        pRt.localScale = invScale;
                        pRt.sizeDelta = new Vector2(336f, 52f);

                        promptTxt.text = "PRESS START OR CLICK\n<size=12><color=#FFF8E8>TO JOIN (CPU IF EMPTY)</color></size>";
                        promptTxt.alignment = TextAlignmentOptions.Center;
                        promptTxt.enableAutoSizing = false;
                        CartoonUITheme.StyleComicText(promptTxt, 16f, CartoonUITheme.SunGold, bold: true, addShadow: true);

                        Transform existingPill = parentT.Find("MB_JoinPromptPill");
                        if (existingPill == null)
                        {
                            GameObject pillObj = new GameObject("MB_JoinPromptPill");
                            pillObj.transform.SetParent(parentT, false);
                            RectTransform pillRt = pillObj.AddComponent<RectTransform>();
                            pillRt.anchorMin = badgeAnchor;
                            pillRt.anchorMax = badgeAnchor;
                            pillRt.pivot = new Vector2(0.5f, 0.5f);
                            pillRt.anchoredPosition = Vector2.zero;
                            pillRt.localScale = invScale;
                            pillRt.sizeDelta = new Vector2(350f, 56f);
                            Image pillImg = pillObj.AddComponent<Image>();
                            pillImg.raycastTarget = false;
                            CartoonUITheme.StyleComicBox(pillImg, CartoonUITheme.NavyPanel, pill: true, shadowOffsetY: -6f, addInkBorder: true);
                            pillObj.transform.SetSiblingIndex(promptTxt.transform.GetSiblingIndex());
                        }
                    }
                }
            }

            // 4. Polish all 4 < PLAYER 1..4 > color picker bars
            ChangeColor[] colorPickers = Object.FindObjectsOfType<ChangeColor>(true);
            for (int i = 0; i < colorPickers.Length; i++)
            {
                ChangeColor cc = colorPickers[i];
                if (cc == null || cc.transform.childCount == 0) continue;

                Image barBg = cc.transform.GetChild(0).GetComponent<Image>();
                if (barBg != null)
                    CartoonUITheme.StyleComicBox(barBg, barBg.color, pill: true, shadowOffsetY: -6f, addInkBorder: true);

                TextMeshProUGUI pTxt = cc.GetComponentInChildren<TextMeshProUGUI>(true);
                if (pTxt != null)
                {
                    pTxt.text = pTxt.text.ToUpperInvariant();
                    CartoonUITheme.StyleComicText(pTxt, 26f, Color.white, bold: true, addShadow: true);
                }

                if (cc.buttonLeft != null)
                {
                    CartoonUITheme.AttachButtonJuice(cc.buttonLeft.gameObject, 1.15f);
                    Shadow s = cc.buttonLeft.GetComponent<Shadow>() ?? cc.buttonLeft.gameObject.AddComponent<Shadow>();
                    s.effectColor = CartoonUITheme.InkShadow;
                    s.effectDistance = new Vector2(0f, -4f);
                }
                if (cc.buttonRight != null)
                {
                    CartoonUITheme.AttachButtonJuice(cc.buttonRight.gameObject, 1.15f);
                    Shadow s = cc.buttonRight.GetComponent<Shadow>() ?? cc.buttonRight.gameObject.AddComponent<Shadow>();
                    s.effectColor = CartoonUITheme.InkShadow;
                    s.effectDistance = new Vector2(0f, -4f);
                }
            }

            // 5. Polish the 4 bottom READY / PRESS START buttons (preserving their scene scale cleanly!)
            DoneButtonScript[] doneBtns = Object.FindObjectsOfType<DoneButtonScript>(true);
            for (int i = 0; i < doneBtns.Length; i++)
            {
                DoneButtonScript db = doneBtns[i];
                if (db == null) continue;

                RectTransform rt = db.GetComponent<RectTransform>();
                if (rt != null && rt.anchoredPosition.y < -375f)
                    rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, -365f);

                Image img = db.GetComponent<Image>();
                if (img != null)
                    CartoonUITheme.StyleComicBox(img, CartoonUITheme.CreamCard, pill: true, shadowOffsetY: -6f, addInkBorder: true);
                CartoonUITheme.AttachButtonJuice(db.gameObject, 1.05f);

                TextMeshProUGUI txt = db.GetComponentInChildren<TextMeshProUGUI>(true);
                if (txt != null)
                {
                    txt.text = "PRESS START";
                    txt.alignment = TextAlignmentOptions.Center;
                    txt.enableAutoSizing = true;
                    txt.fontSizeMin = 8f;
                    txt.fontSizeMax = 15f;
                    CartoonUITheme.StyleComicText(txt, 14f, CartoonUITheme.InkNavy, bold: true, addShadow: false);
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
        }

        private static void BeautifyArenaHUD()
        {
            PlayersManager pm = Object.FindObjectOfType<PlayersManager>(true);

            // 1. Compact, sleek cartoon PlayersHUD cards (Player_1..Player_4) — zero overlap, exact car colors!
            PlayersHUD[] playerHuds = Object.FindObjectsOfType<PlayersHUD>(true);
            float[] compactRowYs = { 445f, 322f, 199f, 76f };

            for (int i = 0; i < playerHuds.Length; i++)
            {
                PlayersHUD hud = playerHuds[i];
                if (hud == null || hud.transform.childCount < 4) continue;

                // Place cards cleanly down the upper-right margin with generous vertical spacing
                RectTransform hudRt = hud.GetComponent<RectTransform>();
                if (hudRt != null && hud.id >= 0 && hud.id < compactRowYs.Length)
                {
                    hudRt.anchoredPosition = new Vector2(636f, compactRowYs[hud.id]);
                }

                // Resolve exact live car color
                Color playerCol = ResolvePlayerCarColor(pm, hud);

                // Child 0: PlayersHUD_Background — trim original 378px transparent padding down to crisp 106px comic bar!
                Transform bgT = hud.transform.GetChild(0);
                RectTransform bgRt = bgT.GetComponent<RectTransform>();
                if (bgRt != null)
                {
                    bgRt.sizeDelta = new Vector2(408f, 106f);
                    bgRt.anchoredPosition = new Vector2(142f, 0f);
                }
                Image bgImg = bgT.GetComponent<Image>();
                if (bgImg != null)
                {
                    CartoonUITheme.StyleComicBox(bgImg, new Color(1f, 0.97f, 0.91f, 0.95f), pill: true, shadowOffsetY: -6f, addInkBorder: true);
                }

                // Child 2: CurrentModifier container — trim original 322px padding down to crisp 82x82 square item slot!
                Transform modBoxT = hud.transform.GetChild(2);
                RectTransform modRt = modBoxT.GetComponent<RectTransform>();
                if (modRt != null)
                {
                    modRt.sizeDelta = new Vector2(82f, 82f);
                    modRt.anchoredPosition = new Vector2(0f, 0f);
                }
                Image modBg = modBoxT.GetComponent<Image>();
                if (modBg != null)
                {
                    CartoonUITheme.StyleComicBox(modBg, playerCol, pill: false, shadowOffsetY: -4f, addInkBorder: true);
                }

                // Child 1: Health car life icons -> add subtle dark drop-shadow for crispness
                Transform healthT = hud.transform.GetChild(1);
                for (int h = 0; h < healthT.childCount; h++)
                {
                    Image lifeImg = healthT.GetChild(h).GetComponent<Image>();
                    if (lifeImg != null)
                    {
                        Shadow lsh = lifeImg.GetComponent<Shadow>() ?? lifeImg.gameObject.AddComponent<Shadow>();
                        lsh.effectColor = new Color(0.05f, 0.07f, 0.14f, 0.72f);
                        lsh.effectDistance = new Vector2(1.5f, -2.5f);
                    }
                }

                // Append crisp circular Player Medallion (P1..P4) perched on top-left corner of the card (last child!)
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
                    bRt.anchoredPosition = new Vector2(-46f, 40f);
                    bRt.sizeDelta = new Vector2(44f, 44f);
                    Image bImg = badge.AddComponent<Image>();
                    bImg.raycastTarget = false;
                    CartoonUITheme.StyleComicCircle(bImg, playerCol, -3f, true);

                    CartoonUITheme.CreateComicText("PNum", badge.transform,
                        Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                        $"P{hud.id + 1}", 18f, Color.white, TextAlignmentOptions.Center, true, true);
                }
            }

            // 2. Start Countdown ("3 / 2 / 1 / Beat Them Up")
            GameObject startAnim = FindIncludingInactive("StartAnimation");
            if (startAnim != null)
            {
                foreach (TextMeshProUGUI tmp in startAnim.GetComponentsInChildren<TextMeshProUGUI>(true))
                {
                    if (tmp == null) continue;
                    CartoonUITheme.StyleComicText(tmp, tmp.fontSize, CartoonUITheme.SunGold, bold: true, addShadow: true, forceCartoonFont: false);
                }
            }

            // 3. Tutorial Window: add golden prompt pill that auto-hides the instant TutorialWindow dismisses!
            TutorialWindow tut = Object.FindObjectOfType<TutorialWindow>(true);
            if (tut != null && tut.transform.Find("MB_TutPromptPill") == null)
            {
                Image tutImg = tut.GetComponent<Image>();
                if (tutImg != null && tutImg.enabled)
                {
                    Shadow sh = tutImg.GetComponent<Shadow>() ?? tutImg.gameObject.AddComponent<Shadow>();
                    sh.effectColor = CartoonUITheme.InkShadow;
                    sh.effectDistance = new Vector2(0f, -10f);

                    GameObject pill = new GameObject("MB_TutPromptPill");
                    pill.transform.SetParent(tut.transform, false);
                    pill.transform.SetAsLastSibling();
                    RectTransform pRt = pill.AddComponent<RectTransform>();
                    pRt.anchorMin = new Vector2(0.5f, 0f);
                    pRt.anchorMax = new Vector2(0.5f, 0f);
                    pRt.pivot = new Vector2(0.5f, 0f);
                    pRt.anchoredPosition = new Vector2(0f, 26f);
                    pRt.sizeDelta = new Vector2(520f, 56f);
                    Image pImg = pill.AddComponent<Image>();
                    pImg.raycastTarget = false;
                    CartoonUITheme.StyleComicBox(pImg, CartoonUITheme.SunGold, pill: true, shadowOffsetY: -6f, addInkBorder: true);
                    CartoonUITheme.CreateComicText("PromptTxt", pill.transform,
                        Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                        "PRESS ANY BUTTON TO START!", 24f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center, true, false);

                    SyncVisibilityWithGraphic sync = pill.AddComponent<SyncVisibilityWithGraphic>();
                    sync.SourceGraphic = tutImg;
                }
            }

            // 4. In-Game Pause Menu (MenuSet)
            GameObject menuSet = FindIncludingInactive("MenuSet");
            if (menuSet != null)
            {
                Transform bgT = menuSet.transform.Find("Bg");
                if (bgT != null)
                {
                    Image bg = bgT.GetComponent<Image>();
                    if (bg != null)
                        CartoonUITheme.StyleComicBox(bg, CartoonUITheme.NavyPanel, pill: false, shadowOffsetY: -10f, addInkBorder: true);
                }

                string[] pauseBtns = { "Continue Button", "Replay Button", "Settings Button", "Exit Button" };
                for (int i = 0; i < pauseBtns.Length; i++)
                {
                    Transform bt = menuSet.transform.Find(pauseBtns[i]);
                    if (bt == null) continue;
                    Image bImg = bt.GetComponent<Image>();
                    if (bImg != null)
                        CartoonUITheme.StyleComicBox(bImg, i == 3 ? CartoonUITheme.CoralRed : CartoonUITheme.CreamCard,
                            pill: true, shadowOffsetY: -6f, addInkBorder: true);
                    CartoonUITheme.AttachButtonJuice(bt.gameObject, 1.06f);

                    TextMeshProUGUI lbl = bt.GetComponentInChildren<TextMeshProUGUI>(true);
                    if (lbl != null)
                        CartoonUITheme.StyleComicText(lbl, 34f, i == 3 ? Color.white : CartoonUITheme.InkNavy, true, i == 3);
                }
            }

            // 5. Finish Round / Victory Screen (preserving original button scales cleanly!)
            FinishRoundMenu finishMenu = Object.FindObjectOfType<FinishRoundMenu>(true);
            if (finishMenu != null && finishMenu.transform.childCount > 0)
            {
                Transform bgT = finishMenu.transform.GetChild(0);
                Image bgImg = bgT.GetComponent<Image>();
                if (bgImg != null)
                    CartoonUITheme.StyleComicBox(bgImg, CartoonUITheme.NavyPanel, pill: false, shadowOffsetY: -12f, addInkBorder: true, borderColor: CartoonUITheme.SunGold);

                Transform winTxtT = bgT.Find("WinText");
                if (winTxtT != null)
                {
                    TextMeshProUGUI wt = winTxtT.GetComponent<TextMeshProUGUI>();
                    if (wt != null)
                        CartoonUITheme.StyleComicText(wt, wt.fontSize > 10f ? wt.fontSize : 60f, CartoonUITheme.SunGold, true, true);
                }

                Transform nextBtnT = bgT.Find("NextRoundButton");
                if (nextBtnT != null)
                    StyleActionButtonPreservingScale(nextBtnT.gameObject, CartoonUITheme.SunGold, CartoonUITheme.InkNavy);

                Transform exitBtnT = bgT.Find("ExitButton");
                if (exitBtnT != null)
                    StyleActionButtonPreservingScale(exitBtnT.gameObject, CartoonUITheme.CreamCard, CartoonUITheme.InkNavy);
            }

            BeautifySettingsPanels();
        }

        private static Color ResolvePlayerCarColor(PlayersManager pm, PlayersHUD hud)
        {
            if (pm != null && hud != null)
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
                Image bg = s.GetComponent<Image>();
                if (bg != null)
                    CartoonUITheme.StyleComicBox(bg, CartoonUITheme.NavyPanel, pill: false, shadowOffsetY: -10f, addInkBorder: true);

                Transform headerT = s.transform.Find("settingsText");
                if (headerT != null)
                {
                    TextMeshProUGUI ht = headerT.GetComponent<TextMeshProUGUI>();
                    if (ht != null) CartoonUITheme.StyleComicText(ht, 46f, CartoonUITheme.SunGold, true, true);
                }

                Transform closeT = s.transform.Find("closeButton");
                if (closeT != null)
                    StyleActionButtonPreservingScale(closeT.gameObject, CartoonUITheme.CoralRed, Color.white);

                foreach (Slider sl in s.GetComponentsInChildren<Slider>(true))
                {
                    if (sl == null) continue;
                    if (sl.fillRect != null)
                    {
                        Image fImg = sl.fillRect.GetComponent<Image>();
                        if (fImg != null) fImg.color = CartoonUITheme.SunGold;
                    }
                    if (sl.handleRect != null)
                    {
                        Image hImg = sl.handleRect.GetComponent<Image>();
                        if (hImg != null) CartoonUITheme.StyleComicCircle(hImg, CartoonUITheme.CreamCard, -2f, true);
                    }
                }
            }
        }

        private static void StyleActionButtonPreservingScale(GameObject btnObj, Color fill, Color textCol)
        {
            if (btnObj == null) return;
            Image img = btnObj.GetComponent<Image>();
            if (img != null)
                CartoonUITheme.StyleComicBox(img, fill, pill: true, shadowOffsetY: -4f, addInkBorder: true);
            CartoonUITheme.AttachButtonJuice(btnObj, 1.06f);
            TextMeshProUGUI lbl = btnObj.GetComponentInChildren<TextMeshProUGUI>(true);
            if (lbl != null)
                CartoonUITheme.StyleComicText(lbl, lbl.fontSize, textCol, true, textCol.r + textCol.g + textCol.b > 1.2f);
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
    /// Hides/destroys a decorative overlay child the instant its source Graphic (e.g. TutorialWindow Image) disables.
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
}
