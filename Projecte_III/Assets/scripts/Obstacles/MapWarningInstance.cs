using MotorBrawl.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MapWarningInstance : MonoBehaviour
{
    internal float time = 1.5f;

    private float _totalDuration = 1.5f;
    private float _elapsed;
    private bool _externallyManaged;
    private bool _dismissing;
    private string _labelText = "HAZARD!";
    private Color _accentColor = new Color(1.00f, 0.34f, 0.16f, 1f);
    private bool _styled;

    private RectTransform _rectTransform;
    private RectTransform _glowRt;
    private Image _glowImg;
    private RectTransform _ringRt;
    private Image _ringImg;
    private CanvasGroup _canvasGroup;

    public void ConfigureVisuals(string label, Color accentColor)
    {
        if (!string.IsNullOrWhiteSpace(label))
            _labelText = label.ToUpperInvariant();
        _accentColor = accentColor;
        if (_styled)
            ApplyLabelAndColors();
    }

    public void SetExternallyManaged(bool managed)
    {
        _externallyManaged = managed;
        if (managed)
        {
            _dismissing = false;
            time = 99f;
            _totalDuration = 99f;
        }
    }

    public void SetTrackedLocalPosition(Vector2 localPos)
    {
        if (_rectTransform == null)
            _rectTransform = GetComponent<RectTransform>();
        if (_rectTransform != null)
            _rectTransform.localPosition = new Vector3(localPos.x, localPos.y, 0f);
    }

    public void DismissSmoothly()
    {
        if (_dismissing) return;
        _dismissing = true;
        _externallyManaged = false;
        time = Mathf.Min(time, 0.16f);
    }

    private void Start()
    {
        _totalDuration = Mathf.Max(0.35f, time);
        _elapsed = 0f;

        AudioSource src = GetComponent<AudioSource>();
        if (src != null)
        {
            AudioManager.ConfigureExternalSfxSource(src, Mathf.Clamp(src.volume, 0.05f, 0.16f));
            src.pitch = Random.Range(0.90f, 1.12f);
        }

        // Replace stiff legacy linear scale Animator with crisp cartoon-arcade spring animation
        Animator anim = GetComponent<Animator>();
        if (anim != null)
            anim.enabled = false;

        BuildStylizedWarningUI();
        UpdateAnimation(0f);
    }

    private void BuildStylizedWarningUI()
    {
        if (_styled) return;
        _styled = true;

        CartoonUITheme.RefreshFontCache();

        _rectTransform = GetComponent<RectTransform>();
        if (_rectTransform != null)
            _rectTransform.sizeDelta = new Vector2(118f, 118f);

        _canvasGroup = GetComponent<CanvasGroup>();
        if (_canvasGroup == null)
            _canvasGroup = gameObject.AddComponent<CanvasGroup>();
        _canvasGroup.blocksRaycasts = false;
        _canvasGroup.interactable = false;

        // Move root warning icon sprite onto a dedicated foreground child so glow & pulse ring render strictly BEHIND it
        Image rootImg = GetComponent<Image>();
        Sprite warningSprite = rootImg != null ? rootImg.sprite : null;
        if (rootImg != null)
        {
            rootImg.enabled = false;
            rootImg.raycastTarget = false;
        }
        if (warningSprite == null)
            warningSprite = Resources.Load<Sprite>("Sprites/UIImages/HUD/warningSign");

        // 1. Expanding radar/danger pulse ring (back-most layer)
        GameObject ringObj = new GameObject("WarningPulseRing");
        ringObj.transform.SetParent(transform, false);
        _ringRt = ringObj.AddComponent<RectTransform>();
        _ringRt.anchorMin = new Vector2(0.5f, 0.5f);
        _ringRt.anchorMax = new Vector2(0.5f, 0.5f);
        _ringRt.pivot = new Vector2(0.5f, 0.5f);
        _ringRt.anchoredPosition = new Vector2(0f, -2f);
        _ringRt.sizeDelta = new Vector2(118f, 118f);
        _ringImg = ringObj.AddComponent<Image>();
        _ringImg.sprite = CartoonUITheme.CircleBorderSprite;
        _ringImg.color = new Color(CartoonUITheme.SunGold.r, CartoonUITheme.SunGold.g, CartoonUITheme.SunGold.b, 0.85f);
        _ringImg.raycastTarget = false;

        // 2. Soft warm radial halo behind the badge for crisp contrast over road/grass/sky
        GameObject glowObj = new GameObject("WarningGlowHalo");
        glowObj.transform.SetParent(transform, false);
        _glowRt = glowObj.AddComponent<RectTransform>();
        _glowRt.anchorMin = new Vector2(0.5f, 0.5f);
        _glowRt.anchorMax = new Vector2(0.5f, 0.5f);
        _glowRt.pivot = new Vector2(0.5f, 0.5f);
        _glowRt.anchoredPosition = new Vector2(0f, -2f);
        _glowRt.sizeDelta = new Vector2(138f, 138f);
        _glowImg = glowObj.AddComponent<Image>();
        _glowImg.sprite = CartoonUITheme.CircleFillSprite;
        _glowImg.color = new Color(_accentColor.r, _accentColor.g, _accentColor.b, 0.34f);
        _glowImg.raycastTarget = false;

        // 3. Foreground 512x512 cartoon warning triangle badge (renders cleanly ON TOP of glow & ring!)
        GameObject iconObj = new GameObject("WarningTriangleIcon");
        iconObj.transform.SetParent(transform, false);
        RectTransform iconRt = iconObj.AddComponent<RectTransform>();
        iconRt.anchorMin = Vector2.zero;
        iconRt.anchorMax = Vector2.one;
        iconRt.offsetMin = Vector2.zero;
        iconRt.offsetMax = Vector2.zero;
        Image iconImg = iconObj.AddComponent<Image>();
        iconImg.sprite = warningSprite;
        iconImg.color = Color.white;
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;

        // 4. F-123: 1998 PS1 retro cursed beveled CRT label pill perched cleanly beneath the warning triangle
        GameObject pillObj = new GameObject("WarningLabelPill");
        pillObj.transform.SetParent(transform, false);
        RectTransform pillRt = pillObj.AddComponent<RectTransform>();
        pillRt.anchorMin = new Vector2(0.5f, 0f);
        pillRt.anchorMax = new Vector2(0.5f, 0f);
        pillRt.pivot = new Vector2(0.5f, 1f);
        pillRt.anchoredPosition = new Vector2(0f, 12f);
        pillRt.sizeDelta = new Vector2(146f, 38f);

        Image pillBg = pillObj.AddComponent<Image>();
        pillBg.raycastTarget = false;
        CartoonUITheme.StyleComicBox(
            pillBg,
            CartoonUITheme.NavyPanel,
            pill: false,
            shadowOffsetY: -5f,
            addInkBorder: true,
            borderColor: _accentColor);

        TextMeshProUGUI lbl = CartoonUITheme.CreateComicText(
            "WarningLabelText",
            pillObj.transform,
            Vector2.zero,
            Vector2.one,
            new Vector2(8f, 2f),
            new Vector2(-8f, -2f),
            _labelText,
            21f,
            CartoonUITheme.SunGold,
            TextAlignmentOptions.Center,
            bold: true,
            addShadow: false);
        if (lbl != null)
        {
            TMP_FontAsset glitchFont = CartoonUITheme.GetCursedDisplayFont();
            if (glitchFont != null) { lbl.font = glitchFont; lbl.fontStyle = FontStyles.Normal; }
            lbl.raycastTarget = false;
            lbl.enableWordWrapping = false;
            lbl.enableAutoSizing = true;
            lbl.fontSizeMin = 13f;
            lbl.fontSizeMax = 21f;
            CartoonUITheme.ApplyCrispTextOutline(
                lbl,
                outlineWidth: 0.28f,
                outlineColor: CartoonUITheme.InkNavy,
                withUnderlayShadow: true,
                faceDilate: 0.06f);
        }

        Transform pillBorder = pillObj.transform.Find("MB_ComicBorder");
        if (pillBorder != null)
            pillBorder.SetAsLastSibling();
    }

    private void ApplyLabelAndColors()
    {
        Transform pillT = transform.Find("WarningLabelPill");
        if (pillT != null)
        {
            Transform borderT = pillT.Find("MB_ComicBorder");
            if (borderT != null)
            {
                Image borderImg = borderT.GetComponent<Image>();
                if (borderImg != null) borderImg.color = _accentColor;
            }
            TextMeshProUGUI lbl = pillT.GetComponentInChildren<TextMeshProUGUI>(true);
            if (lbl != null) lbl.text = _labelText;
        }
        if (_glowImg != null)
            _glowImg.color = new Color(_accentColor.r, _accentColor.g, _accentColor.b, 0.34f);
    }

    private void Update()
    {
        float dt = _dismissing ? Time.unscaledDeltaTime : Time.deltaTime;
        if (!_externallyManaged)
        {
            if (time <= 0f)
            {
                Destroy(gameObject);
                return;
            }
            time -= dt;
        }
        _elapsed += dt;
        UpdateAnimation(_elapsed);
    }

    private void UpdateAnimation(float elapsed)
    {
        float remaining = Mathf.Max(0f, time);
        const float popInDur = 0.18f;
        const float popOutDur = 0.16f;

        float scale;
        float alpha = 1f;
        if (elapsed < popInDur)
        {
            float t = Mathf.Clamp01(elapsed / popInDur);
            // Snappy elastic overshoot (0.1 -> 1.18 -> 1.0)
            scale = Mathf.Lerp(0.15f, 1.0f, t) + Mathf.Sin(t * Mathf.PI) * 0.24f;
            alpha = Mathf.Clamp01(t * 2.2f);
        }
        else if (remaining < popOutDur)
        {
            float t = Mathf.Clamp01(remaining / popOutDur);
            scale = t * t * (1.12f - 0.12f * t);
            alpha = t;
        }
        else
        {
            float pulse = 1f + Mathf.Sin(elapsed * 14f) * 0.055f;
            scale = pulse;
        }

        // Urgent comic tilt wobble (decays gracefully across warning duration)
        float progress = Mathf.Clamp01(elapsed / Mathf.Max(0.25f, _totalDuration));
        float wobbleAmp = Mathf.Lerp(7.5f, 2.5f, progress);
        float tiltZ = Mathf.Sin(elapsed * 22f) * wobbleAmp;

        transform.localScale = new Vector3(scale, scale, 1f);
        transform.localRotation = Quaternion.Euler(0f, 0f, tiltZ);

        if (_canvasGroup != null)
            _canvasGroup.alpha = alpha;

        // Expanding pulse ring repeats cleanly every ~0.55s
        if (_ringRt != null && _ringImg != null)
        {
            float ringPhase = (elapsed % 0.55f) / 0.55f;
            float ringScale = Mathf.Lerp(0.90f, 1.62f, ringPhase);
            _ringRt.localScale = new Vector3(ringScale, ringScale, 1f);
            float ringAlpha = (1f - ringPhase) * (1f - ringPhase) * 0.85f;
            _ringImg.color = new Color(CartoonUITheme.SunGold.r, CartoonUITheme.SunGold.g, CartoonUITheme.SunGold.b, ringAlpha);
        }

        if (_glowRt != null && _glowImg != null)
        {
            float glowPulse = 1f + Mathf.Sin(elapsed * 12f) * 0.12f;
            _glowRt.localScale = new Vector3(glowPulse, glowPulse, 1f);
            float glowAlpha = 0.28f + 0.14f * (0.5f + 0.5f * Mathf.Sin(elapsed * 12f));
            _glowImg.color = new Color(_accentColor.r, _accentColor.g, _accentColor.b, glowAlpha);
        }
    }
}
