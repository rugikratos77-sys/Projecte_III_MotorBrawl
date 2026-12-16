using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TextCore;
using UnityEngine.TextCore.LowLevel;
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
        // F-095 / F-100: Loud, goofy, cursed-funny 1998 bootleg PS1 arcade UI palette
        public static readonly Color InkNavy = new Color(0.035f, 0.010f, 0.085f, 1f);         // #090316 Deep CRT ink
        public static readonly Color InkShadow = new Color(0.025f, 0.005f, 0.070f, 0.96f);    // Hard diagonal pixel shadow
        public static readonly Color CreamCard = new Color(0.985f, 0.955f, 0.720f, 1f);       // #FBF4B8 Cursed retro manual paper
        public static readonly Color CreamWarm = new Color(0.945f, 0.870f, 0.620f, 1f);       // #F1DE9E Aged sticker yellow
        public static readonly Color NavyPanel = new Color(0.115f, 0.032f, 0.255f, 0.98f);    // #1D0841 Haunted CRT purple-navy
        public static readonly Color NavyPanelMid = new Color(0.205f, 0.068f, 0.400f, 0.97f); // #341166 Bootleg purple
        public static readonly Color NavyDeep = new Color(0.065f, 0.016f, 0.155f, 0.98f);     // #110427 CRT abyss panel
        public static readonly Color SunGold = new Color(1.00f, 0.920f, 0.060f, 1f);          // #FFEB0F Blinding hazard yellow
        public static readonly Color SunGoldDark = new Color(0.94f, 0.62f, 0.04f, 1f);
        public static readonly Color ArcadeBlue = new Color(0.040f, 0.860f, 1.00f, 1f);       // #0ADBFF Electric CRT cyan
        public static readonly Color ArcadeBlueDark = new Color(0.06f, 0.48f, 0.88f, 1f);
        public static readonly Color HotOrange = new Color(1.00f, 0.38f, 0.04f, 1f);          // #FF610A Scorching crate orange
        public static readonly Color HotCrimson = new Color(1.00f, 0.10f, 0.32f, 1f);         // #FF1A52 Neon warning crimson
        public static readonly Color Emerald = new Color(0.160f, 0.960f, 0.280f, 1f);         // #29F547 Radioactive slime green
        public static readonly Color EmeraldDark = new Color(0.08f, 0.64f, 0.22f, 1f);
        public static readonly Color RoyalPurple = new Color(0.76f, 0.16f, 1.00f, 1f);        // #C229FF Haunted magenta-violet
        public static readonly Color RoyalPurpleDark = new Color(0.46f, 0.08f, 0.78f, 1f);
        public static readonly Color CoralRed = new Color(1.00f, 0.140f, 0.520f, 1f);         // #FF2485 Hyper bootleg hot pink
        public static readonly Color SoftSlate = new Color(0.86f, 0.76f, 1.00f, 1f);          // CRT lilac slate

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
        private static TMP_FontAsset _cachedCursedDisplayFont;
        private static TMP_FontAsset _cachedCountdownHdFont;
        private static readonly Dictionary<string, Material> _outlinedFontMaterials = new Dictionary<string, Material>();
        private static bool _searchedFont;
        private static bool _searchedDisplayFont;
        private static bool _searchedCountdownHdFont;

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
        /// F-113: Returns the statically cached 1998 PS1 pixelated arcade font (Jersey10-Regular, full EN+CA glyphs,
        /// with LiberationSans SDF fallback so exotic symbols never show missing-glyph boxes, ZERO leaks across scenes).
        /// </summary>
        public static TMP_FontAsset GetCartoonFont()
        {
            if (_cachedCartoonFont != null) return _cachedCartoonFont;
            if (!_searchedFont)
            {
                _searchedFont = true;
                // F-157: Crisp 96pt 2048x2048 Jersey10 atlas with 12px SDF padding so every UI label renders razor-sharp!
                _cachedCartoonFont = BuildCachedRetroFont("Fonts/Jersey10-Regular", "MB_Jersey10_TMP", 96, 12, 1.24f, atlasSize: 2048);
                if (_cachedCartoonFont != null) return _cachedCartoonFont;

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
        /// F-113: Returns the statically cached retro cursed VHS glitch display font (RubikGlitch-Regular, full EN+CA glyphs)
        /// for hero buttons, modal ribbons, Race LAP counter, overhead P1..P4 tags, and the Bomb countdown badge!
        /// </summary>
        public static TMP_FontAsset GetCursedDisplayFont()
        {
            if (_cachedCursedDisplayFont != null) return _cachedCursedDisplayFont;
            if (!_searchedDisplayFont)
            {
                _searchedDisplayFont = true;
                // Generous 9px SDF padding so bold dark outlines on P1..P4 and 3-2-1 countdown never clip
                _cachedCursedDisplayFont = BuildCachedRetroFont("Fonts/RubikGlitch-Regular", "MB_RubikGlitch_TMP", 60, 9, 1.0f);
            }
            return _cachedCursedDisplayFont != null ? _cachedCursedDisplayFont : GetCartoonFont();
        }

        /// <summary>
        /// F-139 / F-142: Returns a dedicated statically cached ultra-high-resolution (120pt, 2048x2048 atlas, 16px SDF padding)
        /// retro pixel Jersey10-Regular TMP font for fullscreen 3-2-1 "Drive them wild!" countdown overlays so the authentic
        /// retro pixel typography renders razor-sharp at native 1:1 1080p scale with zero stretch blur or soft SDF corners.
        /// </summary>
        public static TMP_FontAsset GetHighResCountdownFont()
        {
            if (_cachedCountdownHdFont != null) return _cachedCountdownHdFont;
            if (!_searchedCountdownHdFont)
            {
                _searchedCountdownHdFont = true;
                _cachedCountdownHdFont = BuildCachedRetroFont(
                    "Fonts/Jersey10-Regular",
                    "MB_Jersey10_HD_TMP",
                    samplingPointSize: 120,
                    padding: 16,
                    faceScale: 1.24f,
                    atlasSize: 2048);
            }
            return _cachedCountdownHdFont != null ? _cachedCountdownHdFont : GetCartoonFont();
        }

        private static TMP_FontAsset BuildCachedRetroFont(
            string resourcePath,
            string assetName,
            int samplingPointSize,
            int padding,
            float faceScale,
            int atlasSize = 1024)
        {
            Font ttf = Resources.Load<Font>(resourcePath);
            if (ttf == null) return null;

            TMP_FontAsset fa = TMP_FontAsset.CreateFontAsset(
                ttf, samplingPointSize, padding, GlyphRenderMode.SDFAA, atlasSize, atlasSize,
                AtlasPopulationMode.Dynamic, true);
            if (fa == null) return null;

            fa.name = assetName;
            if (Mathf.Abs(faceScale - 1f) > 0.001f)
            {
                FaceInfo fi = fa.faceInfo;
                fi.scale = faceScale;
                fa.faceInfo = fi;
            }
            fa.hideFlags = HideFlags.DontUnloadUnusedAsset;
            if (fa.material != null)
                fa.material.hideFlags = HideFlags.DontUnloadUnusedAsset;

            // Attach default LiberationSans SDF as fallback so arrows & special symbols never render empty boxes
            TMP_FontAsset fallback = TMP_Settings.defaultFontAsset;
            if (fallback != null && fallback != fa)
            {
                if (fa.fallbackFontAssetTable == null)
                    fa.fallbackFontAssetTable = new List<TMP_FontAsset>();
                fa.fallbackFontAssetTable.Add(fallback);
            }

            // Pre-populate crisp ASCII + Catalan/Spanish accented characters once so first frame renders with zero hitch
            const string preloadChars =
                "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789" +
                " !?.,:;/'\"()-_+*/%#&<>[]|\\" +
                "ÀÁÈÉÍÏÒÓÚÜÇÑàáèéíïòóúüçñ·¡¿";
            fa.TryAddCharacters(preloadChars, out _);
            return fa;
        }

        /// <summary>
        /// F-114: Applies a true 360-degree TextMeshPro SDF dark ink outline + optional hard drop shadow
        /// using a statically cached shared Material per (font, style preset) so ZERO Materials leak across scenes.
        /// (uGUI Outline/Shadow components are ignored by TMP_Text; TMP renders outlines via SDF material keywords.)
        /// </summary>
        public static void ApplyCrispTextOutline(
            TMP_Text tmp,
            float outlineWidth = 0.30f,
            Color? outlineColor = null,
            bool withUnderlayShadow = true,
            float faceDilate = 0.08f)
        {
            if (tmp == null) return;
            TMP_FontAsset font = tmp.font;
            if (font == null || font.material == null) return;

            Color outCol = outlineColor ?? InkNavy;
            outCol.a = 1f;
            float ow = Mathf.Clamp(outlineWidth, 0.05f, 0.65f);
            float fd = Mathf.Clamp(faceDilate, -0.25f, 0.35f);
            string key = $"{font.name}|ow:{ow:F2}|fd:{fd:F2}|ul:{(withUnderlayShadow ? 1 : 0)}|oc:{ColorUtility.ToHtmlStringRGBA(outCol)}";

            if (!_outlinedFontMaterials.TryGetValue(key, out Material mat) || mat == null)
            {
                mat = new Material(font.material);
                mat.name = $"MB_TMP_Outline_{font.name}_{ow:F2}";
                mat.hideFlags = HideFlags.DontUnloadUnusedAsset;
                if (font.atlasTexture != null)
                    mat.SetTexture(ShaderUtilities.ID_MainTex, font.atlasTexture);

                mat.EnableKeyword(ShaderUtilities.Keyword_Outline);
                if (mat.HasProperty(ShaderUtilities.ID_FaceDilate))
                    mat.SetFloat(ShaderUtilities.ID_FaceDilate, fd);
                if (mat.HasProperty(ShaderUtilities.ID_OutlineWidth))
                    mat.SetFloat(ShaderUtilities.ID_OutlineWidth, ow);
                if (mat.HasProperty(ShaderUtilities.ID_OutlineColor))
                    mat.SetColor(ShaderUtilities.ID_OutlineColor, outCol);
                if (mat.HasProperty(ShaderUtilities.ID_OutlineSoftness))
                    mat.SetFloat(ShaderUtilities.ID_OutlineSoftness, 0.02f);

                if (withUnderlayShadow)
                {
                    mat.EnableKeyword(ShaderUtilities.Keyword_Underlay);
                    if (mat.HasProperty(ShaderUtilities.ID_UnderlayColor))
                        mat.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0.02f, 0.005f, 0.06f, 0.94f));
                    if (mat.HasProperty(ShaderUtilities.ID_UnderlayOffsetX))
                        mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.42f);
                    if (mat.HasProperty(ShaderUtilities.ID_UnderlayOffsetY))
                        mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.52f);
                    if (mat.HasProperty(ShaderUtilities.ID_UnderlayDilate))
                        mat.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.28f);
                    if (mat.HasProperty(ShaderUtilities.ID_UnderlaySoftness))
                        mat.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.04f);
                }

                ShaderUtilities.UpdateShaderRatios(mat);
                _outlinedFontMaterials[key] = mat;
            }
            else if (font.atlasTexture != null && mat.GetTexture(ShaderUtilities.ID_MainTex) != font.atlasTexture)
            {
                mat.SetTexture(ShaderUtilities.ID_MainTex, font.atlasTexture);
            }

            tmp.fontSharedMaterial = mat;
            tmp.UpdateMeshPadding();
        }

        /// <summary>
        /// Ensures cached retro TMP font assets remain warm across scene loads without leaking duplicate dynamic atlases.
        /// </summary>
        public static void RefreshFontCache()
        {
            if (_cachedCartoonFont == null) _searchedFont = false;
            if (_cachedCursedDisplayFont == null) _searchedDisplayFont = false;
            if (_cachedCountdownHdFont == null) _searchedCountdownHdFont = false;
            GetCartoonFont();
            GetCursedDisplayFont();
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

            // F-100: Chunky diagonal 1998 PS1 drop shadow directly on the graphic (adds zero child GameObjects!)
            Shadow shadow = targetImage.GetComponent<Shadow>();
            if (shadowOffsetY != 0f)
            {
                if (shadow == null) shadow = targetImage.gameObject.AddComponent<Shadow>();
                shadow.enabled = true;
                shadow.effectColor = InkShadow;
                float dx = Mathf.Clamp(Mathf.Abs(shadowOffsetY) * 0.65f, 3.0f, 6.5f);
                shadow.effectDistance = new Vector2(dx, shadowOffsetY);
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
                // F-157: Use crisp 2048x2048 HD Jersey10 typography for large hero headlines (>= 27pt bold)
                // instead of shredded RubikGlitch, and 96pt Jersey10 for all other UI text so zero titles blur!
                float szCheck = fontSize > 0f ? fontSize : tmp.fontSize;
                TMP_FontAsset font = (bold && szCheck >= 27f) ? GetHighResCountdownFont() : GetCartoonFont();
                if (font != null) tmp.font = font;
            }
            if (fontSize > 0f) tmp.fontSize = fontSize;
            tmp.color = color;
            // F-157: Keep Jersey10 pixel glyphs strictly Normal (never synthetic Bold+Italic bloat/shear that blurs letters!)
            bool isRetroPixelOrGlitch = tmp.font != null
                && (tmp.font == _cachedCartoonFont || tmp.font == _cachedCountdownHdFont || tmp.font == _cachedCursedDisplayFont);
            tmp.fontStyle = bold ? (isRetroPixelOrGlitch ? FontStyles.Normal : FontStyles.Bold) : FontStyles.Normal;

            float effectiveSize = fontSize > 0f ? fontSize : tmp.fontSize;
            if (tmp.font != null && tmp.font == _cachedCartoonFont && effectiveSize <= 22f)
            {
                // Add crisp tracking on small Jersey10 labels so narrow pixel stems stay clean & legible!
                if (tmp.characterSpacing < 1.1f)
                    tmp.characterSpacing = 1.25f;
                if (effectiveSize < 15.5f)
                    tmp.fontSize = 15.5f;
            }
            bool shouldShadow = addShadow && effectiveSize >= 18f;
            Shadow sh = tmp.GetComponent<Shadow>();
            if (shouldShadow)
            {
                if (sh == null) sh = tmp.gameObject.AddComponent<Shadow>();
                sh.enabled = true;
                sh.effectColor = new Color(0.03f, 0.01f, 0.08f, 0.95f);
                sh.effectDistance = new Vector2(2.4f, -3.2f);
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
        /// F-100: Generates a crunchy 1998 PS1 bootleg pixelated 9-sliced arcade box with stepped chamfered corners,
        /// 4x4 Bayer dithering, crisp Win95/PS1 3D highlight+recessed bevels, and subtle horizontal scanlines.
        /// </summary>
        private static Sprite BuildRoundedRectSprite(int w, int h, float radius, float strokeThickness, bool glossyFill)
        {
            // Render at coarse 2x pixel blocks with FilterMode.Point so every menu panel & button has unmistakable 1998 pixel crunch!
            int rw = Mathf.Max(32, w / 2);
            int rh = Mathf.Max(16, h / 2);
            Texture2D tex = new Texture2D(rw, rh, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Point;

            int cut = Mathf.Clamp(Mathf.RoundToInt(radius * 0.16f), 2, Mathf.Min(rw, rh) / 4);
            int stroke = Mathf.Clamp(Mathf.RoundToInt(strokeThickness * 0.55f), 2, 4);

            int[] bayer = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            Color[] pixels = new Color[rw * rh];

            for (int y = 0; y < rh; y++)
            {
                float vNorm = (float)y / (rh - 1); // 0 = bottom, 1 = top
                for (int x = 0; x < rw; x++)
                {
                    int dx = Mathf.Min(x, rw - 1 - x);
                    int dy = Mathf.Min(y, rh - 1 - y);
                    // Stepped retro 45-degree notched chamfer corner
                    int cornerDist = dx + dy;
                    bool inside = cornerDist >= cut;

                    if (!inside)
                    {
                        pixels[y * rw + x] = Color.clear;
                        continue;
                    }

                    int edgeDist = Mathf.Min(Mathf.Min(dx, dy), cornerDist - cut);

                    if (glossyFill)
                    {
                        float dither = (bayer[(y & 3) * 4 + (x & 3)] / 16f - 0.5f) * 0.08f;
                        // Retro 3D PS1/arcade highlight bevel on top/left, dark shade bevel on bottom/right
                        bool topLeftBevel = (y >= rh - 3 || x <= 2 || (x + (rh - 1 - y) <= cut + 2));
                        bool botRightBevel = (y <= 2 || x >= rw - 3 || ((rw - 1 - x) + y <= cut + 2));
                        float baseShade = Mathf.Lerp(0.82f, 1.02f, vNorm);
                        // Subtle crunchy CRT scanline & Bayer step banding
                        float scan = ((y & 1) == 0) ? 1.0f : 0.945f;
                        float val = baseShade * scan + dither;
                        if (topLeftBevel) val = Mathf.Clamp01(val + 0.16f);
                        else if (botRightBevel) val = Mathf.Clamp01(val - 0.18f);
                        val = Mathf.Round(Mathf.Clamp01(val) * 14f) / 14f;
                        pixels[y * rw + x] = new Color(val, val, val, 1f);
                    }
                    else
                    {
                        // Chunky pixelated double-stepped outer border frame
                        bool isBorder = edgeDist < stroke;
                        pixels[y * rw + x] = isBorder ? Color.white : Color.clear;
                    }
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;

            float b = Mathf.Min(cut + stroke + 3f, Mathf.Min(rw, rh) * 0.45f);
            Sprite sp = Sprite.Create(tex, new Rect(0, 0, rw, rh), new Vector2(0.5f, 0.5f), 50f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            sp.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return sp;
        }

        private static Sprite BuildCircleSprite(int size, float strokeThickness, bool glossyFill)
        {
            int rs = Mathf.Max(32, size / 2);
            Texture2D tex = new Texture2D(rs, rs, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Point;

            Color[] pixels = new Color[rs * rs];
            float half = rs * 0.5f;
            float r = half - 1.5f;
            float stroke = Mathf.Max(2f, strokeThickness * 0.55f);
            int[] bayer = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

            for (int y = 0; y < rs; y++)
            {
                float vNorm = (float)y / (rs - 1);
                for (int x = 0; x < rs; x++)
                {
                    float dx = (x + 0.5f) - half;
                    float dy = (y + 0.5f) - half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) - r;

                    if (glossyFill)
                    {
                        if (dist > 0f) { pixels[y * rs + x] = Color.clear; continue; }
                        float dither = (bayer[(y & 3) * 4 + (x & 3)] / 16f - 0.5f) * 0.08f;
                        float shade = Mathf.Lerp(0.80f, 1.06f, vNorm) + dither;
                        if (dist > -2.2f && dy > 0f) shade += 0.14f;
                        else if (dist > -2.2f && dy < 0f) shade -= 0.16f;
                        shade = Mathf.Round(Mathf.Clamp01(shade) * 14f) / 14f;
                        pixels[y * rs + x] = new Color(shade, shade, shade, 1f);
                    }
                    else
                    {
                        bool inRing = dist <= 0f && dist >= -stroke;
                        pixels[y * rs + x] = inRing ? Color.white : Color.clear;
                    }
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            Sprite sp = Sprite.Create(tex, new Rect(0, 0, rs, rs), new Vector2(0.5f, 0.5f), 50f);
            sp.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return sp;
        }

        private static Sprite BuildHazardStripeSprite(int w, int h)
        {
            int rw = Mathf.Max(32, w / 2);
            int rh = Mathf.Max(16, h / 2);
            Texture2D tex = new Texture2D(rw, rh, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Point;

            Color[] pixels = new Color[rw * rh];
            for (int y = 0; y < rh; y++)
            {
                float v = (float)y / (rh - 1);
                float topGloss = Mathf.Lerp(0.82f, 1.06f, v);
                for (int x = 0; x < rw; x++)
                {
                    float band = ((x + y) % 12) / 12f;
                    float stripe = band < 0.5f ? 1.0f : 0.72f;
                    float c = Mathf.Round(Mathf.Clamp01(stripe * topGloss) * 12f) / 12f;
                    pixels[y * rw + x] = new Color(c, c, c, 1f);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(false, true);
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            Sprite sp = Sprite.Create(tex, new Rect(0, 0, rw, rh), new Vector2(0.5f, 0.5f), 50f);
            sp.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return sp;
        }
    }

    /// <summary>
    /// F-100: Goofy 1998 bootleg arcade breathing tilt wobble for title logos, badges & modal ribbons.
    /// Runs on unscaledTime so it stays lively on pause/modals with zero layout drift.
    /// </summary>
    public class CursedUiWobble : MonoBehaviour
    {
        public float BaseAngleZ = 0f;
        public float WobbleDegrees = 1.8f;
        public float WobbleSpeed = 2.4f;
        public float PulseAmount = 0.022f;
        public float PhaseOffset = 0f;

        private Vector3 _baseScale = Vector3.one;
        private bool _captured;

        private void OnEnable()
        {
            if (!_captured)
            {
                _captured = true;
                _baseScale = transform.localScale;
                if (_baseScale.sqrMagnitude < 0.001f) _baseScale = Vector3.one;
            }
        }

        private void Update()
        {
            float t = Time.unscaledTime * WobbleSpeed + PhaseOffset;
            float z = BaseAngleZ + Mathf.Sin(t) * WobbleDegrees;
            float s = 1f + Mathf.Sin(t * 1.45f) * PulseAmount;
            transform.localRotation = Quaternion.Euler(0f, 0f, z);
            transform.localScale = _baseScale * s;
        }
    }

    /// <summary>
    /// Adds crisp cursed-funny 1998 arcade spring hover, goofy jiggle tilt, and press punch to any button.
    /// Runs on unscaledDeltaTime so it stays silky smooth even when the game is paused.
    /// </summary>
    public class CartoonButtonJuice : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
    {
        public float HoverScale = 1.075f;
        public float PressScale = 0.92f;
        public float BaseTiltZ = 0f;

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
            transform.localRotation = Quaternion.Euler(0f, 0f, BaseTiltZ);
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
            bool active = _hovered || _selected;
            float targetMul = _pressed ? PressScale : (active ? HoverScale : 1f);
            Vector3 target = _baseScale * targetMul;
            float k = 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime);
            transform.localScale = Vector3.Lerp(transform.localScale, target, k);

            float targetZ = BaseTiltZ + (active ? Mathf.Sin(Time.unscaledTime * 16f) * 2.4f : 0f);
            Quaternion qTarget = Quaternion.Euler(0f, 0f, targetZ);
            transform.localRotation = Quaternion.Slerp(transform.localRotation, qTarget, k);
        }

        public void OnPointerEnter(PointerEventData eventData) => _hovered = true;
        public void OnPointerExit(PointerEventData eventData) { _hovered = false; _pressed = false; }
        public void OnPointerDown(PointerEventData eventData) => _pressed = true;
        public void OnPointerUp(PointerEventData eventData) => _pressed = false;
        public void OnSelect(BaseEventData eventData) => _selected = true;
        public void OnDeselect(BaseEventData eventData) => _selected = false;
    }
}
