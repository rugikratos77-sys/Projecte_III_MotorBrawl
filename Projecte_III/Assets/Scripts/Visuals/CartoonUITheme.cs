using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MotorBrawl.Visuals
{
    /// <summary>
    /// Shared Steam-storefront-grade Cartoon Arcade UI design kit for MotorBrawl.
    /// Procedurally generates crisp anti-aliased 9-sliced rounded cards, capsule pills,
    /// thick comic ink borders, glossy top bevels, circular badges, hazard-stripe fuse bars,
    /// and juicy spring hover/press button feel so EVERY screen shares one cohesive art style.
    /// </summary>
    public static class CartoonUITheme
    {
        // F-095: Saturated 1998 bootleg PS1 retro-cursed arcade palette (high contrast + surreal energy)
        public static readonly Color InkNavy = new Color(0.035f, 0.012f, 0.075f, 1f);         // #090313 Deep CRT ink
        public static readonly Color InkShadow = new Color(0.030f, 0.008f, 0.065f, 0.94f);    // Hard arcade drop shadow
        public static readonly Color CreamCard = new Color(0.99f, 0.953f, 0.840f, 1f);        // #FDF3D6 Warm retro card
        public static readonly Color CreamWarm = new Color(0.95f, 0.875f, 0.720f, 1f);        // #F2DFB8 Aged manual paper
        public static readonly Color NavyPanel = new Color(0.110f, 0.045f, 0.215f, 0.98f);    // #1C0B37 Deep CRT purple-navy
        public static readonly Color NavyPanelMid = new Color(0.185f, 0.080f, 0.340f, 0.97f); // #2F1457 Mid CRT purple
        public static readonly Color NavyDeep = new Color(0.065f, 0.022f, 0.135f, 0.97f);     // #110622 CRT abyss panel
        public static readonly Color SunGold = new Color(1.00f, 0.880f, 0.100f, 1f);          // #FFE01A Acid arcade yellow
        public static readonly Color SunGoldDark = new Color(0.94f, 0.62f, 0.06f, 1f);
        public static readonly Color ArcadeBlue = new Color(0.100f, 0.720f, 1.00f, 1f);       // #1AB8FF Phosphor cyan-blue
        public static readonly Color ArcadeBlueDark = new Color(0.08f, 0.44f, 0.84f, 1f);
        public static readonly Color HotOrange = new Color(1.00f, 0.36f, 0.08f, 1f);          // #FF5C14 Cursed crate orange
        public static readonly Color HotCrimson = new Color(0.98f, 0.12f, 0.30f, 1f);         // #FA1F4D Neon crimson
        public static readonly Color Emerald = new Color(0.120f, 0.880f, 0.380f, 1f);         // #1FE061 Toxic slime green
        public static readonly Color EmeraldDark = new Color(0.08f, 0.62f, 0.26f, 1f);
        public static readonly Color RoyalPurple = new Color(0.76f, 0.18f, 0.98f, 1f);        // #C22EFA Electric magenta-violet
        public static readonly Color RoyalPurpleDark = new Color(0.46f, 0.10f, 0.76f, 1f);
        public static readonly Color CoralRed = new Color(1.00f, 0.180f, 0.400f, 1f);         // #FF2E66 Hot arcade magenta-red
        public static readonly Color SoftSlate = new Color(0.84f, 0.76f, 0.96f, 1f);          // Soft lilac slate

        private static Sprite _cardFillSprite;
        private static Sprite _cardBorderSprite;
        private static Sprite _pillFillSprite;
        private static Sprite _pillBorderSprite;
        private static Sprite _compactBarFillSprite;
        private static Sprite _compactBarBorderSprite;
        private static Sprite _circleFillSprite;
        private static Sprite _circleBorderSprite;
        private static Sprite _hazardStripeSprite;
        private static TMP_FontAsset _cachedCartoonFont;
        private static bool _searchedFont;

        public static Sprite CardFillSprite => _cardFillSprite != null ? _cardFillSprite : (_cardFillSprite = BuildRoundedRectSprite(128, 128, 20f, 0f, true));
        public static Sprite CardBorderSprite => _cardBorderSprite != null ? _cardBorderSprite : (_cardBorderSprite = BuildRoundedRectSprite(128, 128, 20f, 4.5f, false));
        public static Sprite PillFillSprite => _pillFillSprite != null ? _pillFillSprite : (_pillFillSprite = BuildRoundedRectSprite(128, 64, 29f, 0f, true));
        public static Sprite PillBorderSprite => _pillBorderSprite != null ? _pillBorderSprite : (_pillBorderSprite = BuildRoundedRectSprite(128, 64, 29f, 4.5f, false));
        public static Sprite CompactBarFillSprite => _compactBarFillSprite != null ? _compactBarFillSprite : (_compactBarFillSprite = BuildRoundedRectSprite(128, 32, 14f, 0f, true));
        public static Sprite CompactBarBorderSprite => _compactBarBorderSprite != null ? _compactBarBorderSprite : (_compactBarBorderSprite = BuildRoundedRectSprite(128, 32, 14f, 3.0f, false));
        public static Sprite CircleFillSprite => _circleFillSprite != null ? _circleFillSprite : (_circleFillSprite = BuildCircleSprite(128, 0f, true));
        public static Sprite CircleBorderSprite => _circleBorderSprite != null ? _circleBorderSprite : (_circleBorderSprite = BuildCircleSprite(128, 5.5f, false));
        public static Sprite HazardStripeSprite => _hazardStripeSprite != null ? _hazardStripeSprite : (_hazardStripeSprite = BuildHazardStripeSprite(128, 32));

        /// <summary>
        /// Returns a crisp, full-glyph bold arcade sans-serif TMP font (LiberationSans SDF) so all labels,
        /// arrows, numbers, and badges render razor-sharp with zero missing-glyph boxes at every size.
        /// </summary>
        public static TMP_FontAsset GetCartoonFont()
        {
            if (_cachedCartoonFont != null) return _cachedCartoonFont;
            if (!_searchedFont)
            {
                _searchedFont = true;
                TMP_FontAsset def = TMP_Settings.defaultFontAsset;
                if (def != null)
                {
                    _cachedCartoonFont = def;
                    return _cachedCartoonFont;
                }
                TMP_FontAsset[] loaded = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
                for (int i = 0; i < loaded.Length; i++)
                {
                    if (loaded[i] != null && loaded[i].name.ToLowerInvariant().Contains("liberation"))
                    {
                        _cachedCartoonFont = loaded[i];
                        break;
                    }
                }
                if (_cachedCartoonFont == null && loaded.Length > 0)
                    _cachedCartoonFont = loaded[0];
            }
            return _cachedCartoonFont;
        }

        /// <summary>
        /// Resets cached font lookup on scene change so scene-referenced fonts (MODERNA_ / dassault) are always picked up.
        /// </summary>
        public static void RefreshFontCache()
        {
            _searchedFont = false;
            _cachedCartoonFont = null;
            GetCartoonFont();
        }

        /// <summary>
        /// Computes a proportion-safe pixelsPerUnitMultiplier so 9-sliced borders and rounded corners
        /// NEVER crush, double-wall, or turn blobby on compact pills, tags, and progress bars.
        /// </summary>
        private static void ResolveBoxSpritesAndPpu(
            RectTransform rt,
            bool pill,
            out Sprite fillSprite,
            out Sprite borderSprite,
            out float ppuMultiplier)
        {
            float w = 0f;
            float h = 0f;
            if (rt != null)
            {
                Rect r = rt.rect;
                w = r.width > 1f ? r.width : Mathf.Abs(rt.sizeDelta.x);
                h = r.height > 1f ? r.height : Mathf.Abs(rt.sizeDelta.y);
            }

            if (pill)
            {
                if (h > 1f && h <= 38f)
                {
                    fillSprite = CompactBarFillSprite;
                    borderSprite = CompactBarBorderSprite;
                    ppuMultiplier = Mathf.Clamp(32f / h, 1f, 3.2f);
                }
                else
                {
                    fillSprite = PillFillSprite;
                    borderSprite = PillBorderSprite;
                    ppuMultiplier = (h > 1f && h < 62f) ? Mathf.Clamp(64f / h, 1f, 2.2f) : 1f;
                }
            }
            else
            {
                fillSprite = CardFillSprite;
                borderSprite = CardBorderSprite;
                float minDim = (w > 1f && h > 1f) ? Mathf.Min(w, h) : (h > 1f ? h : w);
                ppuMultiplier = (minDim > 1f && minDim < 60f) ? Mathf.Clamp(60f / minDim, 1f, 2.5f) : 1f;
            }
        }

        /// <summary>
        /// Styles an Image as a crisp cartoon rounded card or capsule pill with hard offset comic drop shadow
        /// and thick deep-navy ink border (appended as last child so legacy GetChild(0..N) indices never shift!).
        /// Automatically scales 9-slice PPU to match the element height so corners never crush or blob.
        /// </summary>
        public static void StyleComicBox(
            Image targetImage,
            Color fillColor,
            bool pill = false,
            float shadowOffsetY = -5f,
            bool addInkBorder = true,
            Color? borderColor = null)
        {
            if (targetImage == null) return;

            ResolveBoxSpritesAndPpu(targetImage.rectTransform, pill, out Sprite fillSprite, out Sprite borderSprite, out float ppu);

            targetImage.sprite = fillSprite;
            targetImage.type = Image.Type.Sliced;
            targetImage.pixelsPerUnitMultiplier = ppu;
            targetImage.preserveAspect = false;
            targetImage.color = fillColor;

            // Crisp hard comic drop shadow directly on the graphic (adds zero child GameObjects!)
            Shadow shadow = targetImage.GetComponent<Shadow>();
            if (shadowOffsetY != 0f)
            {
                if (shadow == null) shadow = targetImage.gameObject.AddComponent<Shadow>();
                shadow.enabled = true;
                shadow.effectColor = InkShadow;
                shadow.effectDistance = new Vector2(0f, shadowOffsetY);
                shadow.useGraphicAlpha = true;
            }
            else if (shadow != null)
            {
                shadow.enabled = false;
            }

            if (addInkBorder)
            {
                EnsureComicBorderOverlay(targetImage.transform, pill, borderColor ?? InkNavy, borderSprite, ppu);
            }
        }

        public static void EnsureComicBorderOverlay(Transform parent, bool pill, Color borderColor, Sprite overrideBorderSprite = null, float ppuMultiplier = -1f)
        {
            if (parent == null) return;
            Transform existing = parent.Find("MB_ComicBorder");
            Image borderImg;
            if (existing == null)
            {
                GameObject borderObj = new GameObject("MB_ComicBorder");
                borderObj.transform.SetParent(parent, false);
                RectTransform rt = borderObj.AddComponent<RectTransform>();
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                borderImg = borderObj.AddComponent<Image>();
                borderImg.raycastTarget = false;
            }
            else
            {
                borderImg = existing.GetComponent<Image>();
                if (borderImg == null) borderImg = existing.gameObject.AddComponent<Image>();
            }

            Sprite bSprite = overrideBorderSprite;
            float ppu = ppuMultiplier;
            if (bSprite == null || ppu <= 0f)
            {
                ResolveBoxSpritesAndPpu(parent as RectTransform, pill, out _, out bSprite, out ppu);
            }

            borderImg.sprite = bSprite;
            borderImg.type = Image.Type.Sliced;
            borderImg.pixelsPerUnitMultiplier = ppu;
            borderImg.color = borderColor;
            borderImg.transform.SetAsLastSibling();
        }

        /// <summary>
        /// Styles a slim progress bar track + fill with our dedicated compact capsule sprite so small bars
        /// (12px-26px tall) stay razor-sharp with true semicircular ends and zero blobby clamping.
        /// </summary>
        public static void StyleProgressBar(Image trackImage, Image fillImage, Color trackColor, Color fillColor, float trackHeightPx)
        {
            float safeH = Mathf.Max(8f, trackHeightPx);
            float trackPpu = Mathf.Clamp(32f / safeH, 1f, 4.0f);
            float fillPpu = Mathf.Clamp(32f / Mathf.Max(6f, safeH - 4f), 1f, 4.5f);

            if (trackImage != null)
            {
                trackImage.sprite = CompactBarFillSprite;
                trackImage.type = Image.Type.Sliced;
                trackImage.pixelsPerUnitMultiplier = trackPpu;
                trackImage.color = trackColor;
            }
            if (fillImage != null)
            {
                fillImage.sprite = CompactBarFillSprite;
                fillImage.type = Image.Type.Sliced;
                fillImage.pixelsPerUnitMultiplier = fillPpu;
                fillImage.color = fillColor;
            }
        }

        /// <summary>
        /// Ensures an icon or artwork Image preserves its native aspect ratio without stretching or squashing.
        /// </summary>
        public static void EnsurePreserveAspect(Image img)
        {
            if (img == null) return;
            img.type = Image.Type.Simple;
            img.preserveAspect = true;
        }

        /// <summary>
        /// Normalizes any root CanvasScaler to 1920x1080 with balanced 0.5 width/height matching so built-in
        /// scene canvases and runtime overlay canvases scale identically across 16:9, 16:10, 4:3, and ultrawide.
        /// </summary>
        public static void NormalizeCanvasScaler(Canvas canvas)
        {
            if (canvas == null || !canvas.isRootCanvas) return;
            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler == null) return;
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
        }

        /// <summary>
        /// Styles a circular icon button (e.g. Settings/Credits close X button) as a clean comic medallion
        /// without erasing its icon sprite! Preserves exact aspect ratio of the icon inside the badge.
        /// </summary>
        public static void StyleCircularIconButton(
            GameObject btnObj,
            Color badgeFill,
            Sprite iconSprite,
            Color iconTint,
            float diameterPx = 64f,
            float iconInsetPx = 12f)
        {
            if (btnObj == null) return;
            RectTransform rt = btnObj.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.localScale = Vector3.one;
                rt.sizeDelta = new Vector2(diameterPx, diameterPx);
            }

            Image bgImg = btnObj.GetComponent<Image>();
            Sprite resolvedIcon = iconSprite != null ? iconSprite : (bgImg != null ? bgImg.sprite : null);
            if (bgImg != null)
            {
                StyleComicCircle(bgImg, badgeFill, shadowOffsetY: -4f, addInkBorder: true);
            }

            if (resolvedIcon != null)
            {
                Transform iconT = btnObj.transform.Find("MB_ButtonIcon");
                Image iconImg;
                if (iconT == null)
                {
                    GameObject iconObj = new GameObject("MB_ButtonIcon");
                    iconObj.transform.SetParent(btnObj.transform, false);
                    RectTransform iRt = iconObj.AddComponent<RectTransform>();
                    iRt.anchorMin = Vector2.zero;
                    iRt.anchorMax = Vector2.one;
                    iRt.offsetMin = new Vector2(iconInsetPx, iconInsetPx);
                    iRt.offsetMax = new Vector2(-iconInsetPx, -iconInsetPx);
                    iconImg = iconObj.AddComponent<Image>();
                    iconImg.raycastTarget = false;
                }
                else
                {
                    iconImg = iconT.GetComponent<Image>();
                    if (iconImg == null) iconImg = iconT.gameObject.AddComponent<Image>();
                    RectTransform iRt = iconT.GetComponent<RectTransform>();
                    if (iRt != null)
                    {
                        iRt.anchorMin = Vector2.zero;
                        iRt.anchorMax = Vector2.one;
                        iRt.offsetMin = new Vector2(iconInsetPx, iconInsetPx);
                        iRt.offsetMax = new Vector2(-iconInsetPx, -iconInsetPx);
                    }
                }
                iconImg.sprite = resolvedIcon;
                iconImg.color = iconTint;
                EnsurePreserveAspect(iconImg);
            }

            Transform border = btnObj.transform.Find("MB_ComicBorder");
            if (border != null) border.SetAsLastSibling();

            AttachButtonJuice(btnObj, 1.09f);
        }

        public static void StyleComicCircle(Image targetImage, Color fillColor, float shadowOffsetY = -4f, bool addInkBorder = true, Color? borderColor = null)
        {
            if (targetImage == null) return;
            targetImage.sprite = CircleFillSprite;
            targetImage.type = Image.Type.Simple;
            targetImage.preserveAspect = true;
            targetImage.color = fillColor;

            Shadow sh = targetImage.GetComponent<Shadow>();
            if (shadowOffsetY != 0f)
            {
                if (sh == null) sh = targetImage.gameObject.AddComponent<Shadow>();
                sh.enabled = true;
                sh.effectColor = InkShadow;
                sh.effectDistance = new Vector2(0f, shadowOffsetY);
                sh.useGraphicAlpha = true;
            }
            else if (sh != null)
            {
                sh.enabled = false;
            }

            if (addInkBorder)
            {
                Transform existing = targetImage.transform.Find("MB_ComicBorder");
                Image bImg;
                if (existing == null)
                {
                    GameObject bObj = new GameObject("MB_ComicBorder");
                    bObj.transform.SetParent(targetImage.transform, false);
                    RectTransform rt = bObj.AddComponent<RectTransform>();
                    rt.anchorMin = Vector2.zero;
                    rt.anchorMax = Vector2.one;
                    rt.offsetMin = Vector2.zero;
                    rt.offsetMax = Vector2.zero;
                    bImg = bObj.AddComponent<Image>();
                    bImg.raycastTarget = false;
                }
                else
                {
                    bImg = existing.GetComponent<Image>();
                    if (bImg == null) bImg = existing.gameObject.AddComponent<Image>();
                }
                bImg.sprite = CircleBorderSprite;
                bImg.type = Image.Type.Simple;
                bImg.preserveAspect = true;
                bImg.color = borderColor ?? InkNavy;
                bImg.transform.SetAsLastSibling();
            }
        }

        /// <summary>
        /// Styles a TextMeshProUGUI with cohesive cartoon font, crisp bold legibility, and tight comic shadow
        /// (skipping blurry shadows on small labels under 17pt so every badge stays razor-sharp).
        /// </summary>
        public static void StyleComicText(
            TextMeshProUGUI tmp,
            float fontSize,
            Color color,
            bool bold = true,
            bool addShadow = true,
            bool forceCartoonFont = true)
        {
            if (tmp == null) return;
            if (forceCartoonFont)
            {
                TMP_FontAsset font = GetCartoonFont();
                if (font != null) tmp.font = font;
            }
            if (fontSize > 0f) tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;

            float effectiveSize = fontSize > 0f ? fontSize : tmp.fontSize;
            bool shouldShadow = addShadow && effectiveSize >= 17f;
            Shadow sh = tmp.GetComponent<Shadow>();
            if (shouldShadow)
            {
                if (sh == null) sh = tmp.gameObject.AddComponent<Shadow>();
                sh.enabled = true;
                sh.effectColor = new Color(0.04f, 0.05f, 0.11f, 0.80f);
                sh.effectDistance = new Vector2(1.2f, -2.0f);
            }
            else if (sh != null)
            {
                sh.enabled = false;
            }
        }

        /// <summary>
        /// Creates a complete juicy cartoon arcade button with rounded glossy fill, comic ink border,
        /// hard drop shadow, crisp outlined label, and smooth hover/press spring scaling.
        /// </summary>
        public static Button CreateComicButton(
            string name,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPos,
            Vector2 size,
            Color fillColor,
            string label,
            float fontSize,
            Color textColor,
            UnityEngine.Events.UnityAction onClick,
            out Image bgImage,
            out TextMeshProUGUI labelText,
            bool pill = true,
            float shadowY = -5f)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            bgImage = go.AddComponent<Image>();
            StyleComicBox(bgImage, fillColor, pill: pill, shadowOffsetY: shadowY, addInkBorder: true);

            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = bgImage;
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
            cb.pressedColor = new Color(0.86f, 0.86f, 0.88f, 1f);
            cb.selectedColor = new Color(1.05f, 1.05f, 1.05f, 1f);
            cb.colorMultiplier = 1f;
            cb.fadeDuration = 0.08f;
            btn.colors = cb;

            if (onClick != null) btn.onClick.AddListener(onClick);
            AttachButtonJuice(go);

            GameObject txtObj = new GameObject("Label");
            txtObj.transform.SetParent(go.transform, false);
            RectTransform tRt = txtObj.AddComponent<RectTransform>();
            tRt.anchorMin = Vector2.zero;
            tRt.anchorMax = Vector2.one;
            tRt.offsetMin = new Vector2(12f, 3f);
            tRt.offsetMax = new Vector2(-12f, -3f);

            labelText = txtObj.AddComponent<TextMeshProUGUI>();
            labelText.text = label;
            labelText.alignment = TextAlignmentOptions.Center;
            StyleComicText(labelText, fontSize, textColor, bold: true, addShadow: textColor.r + textColor.g + textColor.b > 1.2f);
            bool isMultiLine = !string.IsNullOrEmpty(label) && label.IndexOf('\n') >= 0;
            labelText.enableWordWrapping = isMultiLine;
            labelText.enableAutoSizing = true;
            labelText.fontSizeMax = fontSize;
            labelText.fontSizeMin = Mathf.Max(10.5f, fontSize * 0.62f);

            // Keep border cleanly above label background edge
            Transform border = go.transform.Find("MB_ComicBorder");
            if (border != null) border.SetAsLastSibling();

            LocalizationUIBridge.MarkDirty();
            return btn;
        }

        public static TextMeshProUGUI CreateComicText(
            string name,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax,
            string content,
            float fontSize,
            Color color,
            TextAlignmentOptions alignment = TextAlignmentOptions.Center,
            bool bold = true,
            bool addShadow = true)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = content;
            tmp.alignment = alignment;
            StyleComicText(tmp, fontSize, color, bold, addShadow);
            LocalizationUIBridge.MarkDirty();
            return tmp;
        }

        public static void AttachButtonJuice(GameObject buttonObj, float hoverScale = 1.055f)
        {
            if (buttonObj == null) return;
            CartoonButtonJuice juice = buttonObj.GetComponent<CartoonButtonJuice>();
            if (juice == null) juice = buttonObj.AddComponent<CartoonButtonJuice>();
            juice.HoverScale = hoverScale;
            juice.RefreshBaseScale();
        }

        public static Color GetPlayerAccentColor(int playerIndex)
        {
            switch (playerIndex)
            {
                case 0: return new Color(0.95f, 0.25f, 0.25f, 1f); // Crisp Red
                case 1: return new Color(0.16f, 0.62f, 0.98f, 1f); // Electric Sky Blue
                case 2: return new Color(1.00f, 0.78f, 0.14f, 1f); // Sunshine Yellow
                case 3: return new Color(0.24f, 0.80f, 0.34f, 1f); // Vibrant Green
                default: return SunGold;
            }
        }

        /// <summary>
        /// Generates a crisp anti-aliased SDF rounded-rectangle 9-sliced Sprite (either glossy fill or hollow stroke).
        /// </summary>
        private static Sprite BuildRoundedRectSprite(int w, int h, float radius, float strokeThickness, bool glossyFill)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            Color[] pixels = new Color[w * h];
            Vector2 half = new Vector2(w * 0.5f, h * 0.5f);
            Vector2 boxHalf = new Vector2(half.x - radius - 1.5f, half.y - radius - 1.5f);

            for (int y = 0; y < h; y++)
            {
                float vNorm = (float)y / (h - 1); // 0 = bottom, 1 = top
                for (int x = 0; x < w; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f) - half;
                    Vector2 q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - boxHalf;
                    float dist = Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - radius;

                    if (glossyFill)
                    {
                        float alpha = Mathf.Clamp01(0.5f - dist);
                        // Subtle sunny top bevel + clean bottom shade so cards look tactile and illustrated
                        float shade = Mathf.Lerp(0.89f, 1.0f, Mathf.SmoothStep(0f, 0.55f, vNorm));
                        float topSpec = Mathf.SmoothStep(0.76f, 0.92f, vNorm) * 0.09f;
                        float c = Mathf.Clamp01(shade + topSpec);
                        pixels[y * w + x] = new Color(c, c, c, alpha);
                    }
                    else
                    {
                        // Hollow crisp outer ink border stroke
                        float outerAlpha = Mathf.Clamp01(0.5f - dist);
                        float innerAlpha = Mathf.Clamp01(0.5f - (dist + strokeThickness));
                        float ringAlpha = Mathf.Clamp01(outerAlpha - innerAlpha);
                        pixels[y * w + x] = new Color(1f, 1f, 1f, ringAlpha);
                    }
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();

            float b = Mathf.Min(radius + 4f, Mathf.Min(w, h) * 0.48f);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        private static Sprite BuildCircleSprite(int size, float strokeThickness, bool glossyFill)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            Color[] pixels = new Color[size * size];
            float half = size * 0.5f;
            float r = half - 2f;

            for (int y = 0; y < size; y++)
            {
                float vNorm = (float)y / (size - 1);
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) - half;
                    float dy = (y + 0.5f) - half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) - r;

                    if (glossyFill)
                    {
                        float alpha = Mathf.Clamp01(0.5f - dist);
                        float shade = Mathf.Lerp(0.86f, 1.0f, Mathf.SmoothStep(0.1f, 0.85f, vNorm));
                        pixels[y * size + x] = new Color(shade, shade, shade, alpha);
                    }
                    else
                    {
                        float outerA = Mathf.Clamp01(0.5f - dist);
                        float innerA = Mathf.Clamp01(0.5f - (dist + strokeThickness));
                        pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(outerA - innerA));
                    }
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite BuildHazardStripeSprite(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Bilinear;

            Color[] pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (float)y / (h - 1);
                float topGloss = Mathf.Lerp(0.86f, 1.06f, Mathf.SmoothStep(0.15f, 0.85f, v));
                for (int x = 0; x < w; x++)
                {
                    float band = ((x + y) % 24) / 24f;
                    float stripe = band < 0.5f ? 1.0f : 0.86f;
                    float c = Mathf.Clamp01(stripe * topGloss);
                    pixels[y * w + x] = new Color(c, c, c, 1f);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }
    }

    /// <summary>
    /// Adds crisp Nintendo/arcade spring hover, selection, and press punch to any button.
    /// Runs on unscaledDeltaTime so it stays silky smooth even when the game is paused.
    /// </summary>
    public class CartoonButtonJuice : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
    {
        public float HoverScale = 1.055f;
        public float PressScale = 0.94f;

        private Vector3 _baseScale = Vector3.one;
        private bool _capturedBase;
        private bool _hovered;
        private bool _selected;
        private bool _pressed;

        private void Awake()
        {
            CaptureBase();
        }

        private void OnEnable()
        {
            CaptureBase();
            _hovered = false;
            _pressed = false;
            transform.localScale = _baseScale;
        }

        public void RefreshBaseScale()
        {
            _capturedBase = true;
            _baseScale = transform.localScale;
            if (_baseScale.sqrMagnitude < 0.001f) _baseScale = Vector3.one;
        }

        private void CaptureBase()
        {
            if (_capturedBase) return;
            RefreshBaseScale();
        }

        private void Update()
        {
            float targetMul = _pressed ? PressScale : ((_hovered || _selected) ? HoverScale : 1f);
            Vector3 target = _baseScale * targetMul;
            transform.localScale = Vector3.Lerp(transform.localScale, target, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
        }

        public void OnPointerEnter(PointerEventData eventData) => _hovered = true;
        public void OnPointerExit(PointerEventData eventData) { _hovered = false; _pressed = false; }
        public void OnPointerDown(PointerEventData eventData) => _pressed = true;
        public void OnPointerUp(PointerEventData eventData) => _pressed = false;
        public void OnSelect(BaseEventData eventData) => _selected = true;
        public void OnDeselect(BaseEventData eventData) => _selected = false;
    }
}
