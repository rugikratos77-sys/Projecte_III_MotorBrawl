using System.Collections;
using MotorBrawl.Core;
using MotorBrawl.Visuals;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// F-056: Native Options/Settings row for selecting game language (English / Català).
/// Lives directly inside every SettingsMenuScript (Main Menu Options & In-Game Pause Settings),
/// matching Windowed & Resolution with full mouse click + keyboard/gamepad Up/Down/Left/Right/Accept support
/// and single-frame debounce so language toggling can never loop or double-fire.
/// </summary>
public class SettingsOptionLanguage : SettingsOptionClass
{
    public const string RowObjectName = "Language";
    public const string TitleChildName = "Language Text";
    public const string ChangerChildName = "Language Changer";
    public const string ValueTextChildName = "Current Language Text";

    private Button _leftButton;
    private Button _rightButton;
    private Button _valueButton;
    private TextMeshProUGUI _titleText;
    private TextMeshProUGUI _valueText;
    private Image _leftImg;
    private Image _rightImg;
    private Color _selectColor = CartoonUITheme.SunGold;
    private bool _isSelected;
    private int _lastToggleFrame = -1;

    public TextMeshProUGUI ValueText => _valueText;
    public TextMeshProUGUI TitleText => _titleText;

    /// <summary>
    /// Ensures a properly built "Language" option row exists directly inside the given Settings panel.
    /// Idempotent and safe to call from SettingsMenuScript.Awake/Start/Init and SceneUIBeautifier.
    /// </summary>
    public static SettingsOptionLanguage EnsureAttached(Transform settingsPanel)
    {
        if (settingsPanel == null) return null;

        // Clean up any legacy floating SettingsLanguageButton from earlier F-054 builds
        Transform legacyBtn = settingsPanel.Find("SettingsLanguageButton");
        if (legacyBtn != null)
            Destroy(legacyBtn.gameObject);

        Transform existing = settingsPanel.Find(RowObjectName);
        if (existing != null)
        {
            SettingsOptionLanguage existingOpt = existing.GetComponent<SettingsOptionLanguage>();
            if (existingOpt != null)
            {
                existingOpt.RefreshValueLabel();
                return existingOpt;
            }
        }

        CartoonUITheme.RefreshFontCache();

        GameObject rowObj = new GameObject(RowObjectName, typeof(RectTransform));
        rowObj.transform.SetParent(settingsPanel, false);
        RectTransform rowRt = rowObj.GetComponent<RectTransform>();
        rowRt.anchorMin = new Vector2(0.5f, 0.5f);
        rowRt.anchorMax = new Vector2(0.5f, 0.5f);
        rowRt.pivot = new Vector2(0.5f, 0.5f);
        rowRt.localScale = Vector3.one;
        rowRt.sizeDelta = new Vector2(740f, 64f);

        SettingsOptionLanguage opt = rowObj.AddComponent<SettingsOptionLanguage>();

        // Left title label ("LANGUAGE" -> auto-localized to "IDIOMA" in Catalan)
        TextMeshProUGUI titleTmp = CartoonUITheme.CreateComicText(
            TitleChildName, rowObj.transform,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero,
            "LANGUAGE", 24f, CartoonUITheme.CreamCard, TextAlignmentOptions.MidlineLeft, bold: true, addShadow: false);
        RectTransform titleRt = titleTmp.rectTransform;
        titleRt.pivot = new Vector2(0.5f, 0.5f);
        titleRt.anchoredPosition = new Vector2(-210f, 0f);
        titleRt.sizeDelta = new Vector2(300f, 52f);
        titleTmp.enableWordWrapping = false;
        titleTmp.enableAutoSizing = true;
        titleTmp.fontSizeMin = 17f;
        titleTmp.fontSizeMax = 24f;
        opt._titleText = titleTmp;

        // Right selector container matching Window Changer / Resolution Changer
        GameObject changerObj = new GameObject(ChangerChildName, typeof(RectTransform));
        changerObj.transform.SetParent(rowObj.transform, false);
        RectTransform cRt = changerObj.GetComponent<RectTransform>();
        cRt.anchorMin = new Vector2(0.5f, 0.5f);
        cRt.anchorMax = new Vector2(0.5f, 0.5f);
        cRt.pivot = new Vector2(0.5f, 0.5f);
        cRt.anchoredPosition = new Vector2(165f, 0f);
        cRt.sizeDelta = new Vector2(390f, 54f);

        // Clickable center value pill so players can click the language name OR either arrow!
        GameObject pillObj = new GameObject("ValuePill", typeof(RectTransform));
        pillObj.transform.SetParent(changerObj.transform, false);
        RectTransform pRt = pillObj.GetComponent<RectTransform>();
        pRt.anchorMin = new Vector2(0.5f, 0.5f);
        pRt.anchorMax = new Vector2(0.5f, 0.5f);
        pRt.pivot = new Vector2(0.5f, 0.5f);
        pRt.anchoredPosition = Vector2.zero;
        pRt.sizeDelta = new Vector2(262f, 46f);
        Image pImg = pillObj.AddComponent<Image>();
        CartoonUITheme.StyleComicBox(pImg, CartoonUITheme.NavyDeep, pill: true, shadowOffsetY: -2f, addInkBorder: true);
        Button pillBtn = pillObj.AddComponent<Button>();
        pillBtn.transition = Selectable.Transition.None;
        pillBtn.navigation = new Navigation { mode = Navigation.Mode.None };
        pillBtn.onClick.AddListener(() => opt.Interact_Accept(false));
        opt._valueButton = pillBtn;

        // Value text directly under Changer so StyleSettingsOptionRow locates it consistently
        TextMeshProUGUI valTmp = CartoonUITheme.CreateComicText(
            ValueTextChildName, changerObj.transform,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero,
            LocalizationManager.Get("ui.language_value", "ENGLISH"), 21f, CartoonUITheme.SunGold,
            TextAlignmentOptions.Center, bold: true, addShadow: false);
        RectTransform valRt = valTmp.rectTransform;
        valRt.pivot = new Vector2(0.5f, 0.5f);
        valRt.anchoredPosition = Vector2.zero;
        valRt.sizeDelta = new Vector2(246f, 44f);
        valTmp.raycastTarget = false;
        valTmp.enableWordWrapping = false;
        valTmp.enableAutoSizing = true;
        valTmp.fontSizeMin = 15f;
        valTmp.fontSizeMax = 22f;
        opt._valueText = valTmp;

        // Reuse the exact arrow sprite from Windowed/Resolution if present on this Settings panel
        Sprite arrowSprite = FindArrowSprite(settingsPanel);

        opt._leftButton = CreateArrowButton(
            "LeftArrow", changerObj.transform, new Vector2(-162f, 0f), isLeft: true, arrowSprite,
            () => opt.Interact_Left(false), out opt._leftImg);
        opt._rightButton = CreateArrowButton(
            "RightArrow", changerObj.transform, new Vector2(162f, 0f), isLeft: false, arrowSprite,
            () => opt.Interact_Right(false), out opt._rightImg);

        opt.RefreshValueLabel();
        return opt;
    }

    private static Sprite FindArrowSprite(Transform settingsPanel)
    {
        if (settingsPanel == null) return null;
        string[] paths =
        {
            "Windowed/Window Changer/RightArrow",
            "Resolution/Resolution Changer/RightArrow"
        };
        for (int i = 0; i < paths.Length; i++)
        {
            Transform t = settingsPanel.Find(paths[i]);
            if (t != null)
            {
                Image img = t.GetComponent<Image>();
                if (img != null && img.sprite != null)
                    return img.sprite;
            }
        }
        return null;
    }

    private static Button CreateArrowButton(
        string objName,
        Transform parent,
        Vector2 anchoredPos,
        bool isLeft,
        Sprite arrowSprite,
        UnityEngine.Events.UnityAction onClick,
        out Image outImage)
    {
        GameObject obj = new GameObject(objName, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        RectTransform rt = obj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = new Vector2(36f, 36f);

        Image img = obj.AddComponent<Image>();
        if (arrowSprite != null)
        {
            img.sprite = arrowSprite;
            img.color = Color.white;
            CartoonUITheme.EnsurePreserveAspect(img);
            rt.localScale = isLeft ? new Vector3(-1f, 1f, 1f) : Vector3.one;
        }
        else
        {
            CartoonUITheme.StyleComicBox(img, CartoonUITheme.SunGold, pill: true, shadowOffsetY: -2f, addInkBorder: true);
            rt.localScale = Vector3.one;
            TextMeshProUGUI glyph = CartoonUITheme.CreateComicText(
                "Glyph", obj.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                isLeft ? "<" : ">", 22f, CartoonUITheme.InkNavy, TextAlignmentOptions.Center, bold: true, addShadow: false);
            glyph.raycastTarget = false;
        }

        Button btn = obj.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.navigation = new Navigation { mode = Navigation.Mode.None };
        btn.onClick.AddListener(onClick);
        CartoonUITheme.AttachButtonJuice(obj, 1.15f);

        outImage = img;
        return btn;
    }

    private void OnEnable()
    {
        LocalizationManager.OnLanguageChanged += HandleLanguageChanged;
        RefreshValueLabel();
    }

    private void OnDisable()
    {
        LocalizationManager.OnLanguageChanged -= HandleLanguageChanged;
        StopAllCoroutines();
        ResetArrowColor(_leftImg);
        ResetArrowColor(_rightImg);
    }

    private static void ResetArrowColor(Image img)
    {
        if (img == null) return;
        img.color = img.sprite != null && img.transform.Find("Glyph") == null ? Color.white : CartoonUITheme.SunGold;
    }

    private void HandleLanguageChanged(GameLanguage _)
    {
        RefreshValueLabel();
    }

    public void RefreshValueLabel()
    {
        if (_valueText != null)
            _valueText.text = LocalizationManager.Get("ui.language_value", LocalizationManager.IsCatalan ? "CATALÀ" : "ENGLISH");
    }

    private bool TryToggleOnce(bool calledFromScript, Image flashTarget)
    {
        if (MouseFilterCheck(calledFromScript))
            return false;

        // Hard 1-frame debounce guarantees simultaneous click + keyboard Submit can never oscillate or double-toggle
        if (_lastToggleFrame == Time.frameCount)
            return false;
        _lastToggleFrame = Time.frameCount;

        LocalizationManager.ToggleLanguage(savePreference: true);
        RefreshValueLabel();

        if (AudioManager.Instance != null)
            AudioManager.Instance.Play_SFX("Hover_SFX");

        if (flashTarget != null && isActiveAndEnabled)
            StartCoroutine(FlashArrowRoutine(flashTarget));

        return true;
    }

    public override void Interact_Accept(bool _calledFromScript = false)
    {
        TryToggleOnce(_calledFromScript, null);
    }

    public override void Interact_Right(bool _calledFromScript = false)
    {
        TryToggleOnce(_calledFromScript, _rightImg);
    }

    public override void Interact_Left(bool _calledFromScript = false)
    {
        TryToggleOnce(_calledFromScript, _leftImg);
    }

    public override void Select()
    {
        _isSelected = true;
        if (_titleText != null)
            _titleText.color = _selectColor;
    }

    public override void Deselect()
    {
        _isSelected = false;
        if (_titleText != null)
            _titleText.color = CartoonUITheme.CreamCard;
    }

    private IEnumerator FlashArrowRoutine(Image img)
    {
        if (img == null) yield break;
        Color restColor = img.sprite != null && img.transform.Find("Glyph") == null ? Color.white : CartoonUITheme.SunGold;
        img.color = _selectColor;
        yield return new WaitForSecondsRealtime(0.10f);
        if (img != null) img.color = restColor;
    }

    public bool IsSelected => _isSelected;
}
