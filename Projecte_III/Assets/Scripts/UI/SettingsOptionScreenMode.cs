using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class SettingsOptionScreenMode : SettingsOptionClass
{
    [SerializeField] Button left, right;
    [SerializeField] TextMeshProUGUI currentScreenModeText, titleScreenModeText;

    [SerializeField] Color selectColor;

    string[] textScreenMode =
    {
        "FULLSCREEN",
        "WINDOWED"
    };

    FullScreenMode currentMode;
    int currentModeText = 0;
    private const string PrefScreenModeWindowed = "ScreenModeWindowed";

    // Start is called before the first frame update
    void Start()
    {
        int savedWindowed = PlayerPrefs.GetInt(PrefScreenModeWindowed, -1);
        if (savedWindowed == 1)
            currentMode = FullScreenMode.Windowed;
        else
            currentMode = FullScreenMode.MaximizedWindow;

        currentModeText = currentMode == FullScreenMode.Windowed ? 1 : 0;

        if (currentScreenModeText != null)
            currentScreenModeText.text = textScreenMode[currentModeText];
        Screen.fullScreenMode = currentMode;
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        if (left != null && left.image != null) left.image.color = Color.white;
        if (right != null && right.image != null) right.image.color = Color.white;
    }

    private void ApplyScreenMode()
    {
        currentModeText = currentMode == FullScreenMode.Windowed ? 1 : 0;
        if (currentScreenModeText != null)
            currentScreenModeText.text = textScreenMode[currentModeText];

        Screen.fullScreenMode = currentMode;
        PlayerPrefs.SetInt(PrefScreenModeWindowed, currentMode == FullScreenMode.Windowed ? 1 : 0);
        PlayerPrefs.Save();
    }

    public override void Interact_Accept(bool _calledFromScript = false)
    {
        Interact_Right(_calledFromScript);
    }
    public override void Interact_Right(bool _calledFromScript = false)
    {
        if (MouseFilterCheck(_calledFromScript))
            return;

        currentMode = currentMode != FullScreenMode.Windowed
            ? FullScreenMode.Windowed
            : FullScreenMode.MaximizedWindow;

        ApplyScreenMode();

        if (right != null && right.image != null)
        {
            right.image.color = selectColor;
            StartCoroutine(LerpColor(right.image, Color.white));
        }
    }
    public override void Interact_Left(bool _calledFromScript = false)
    {
        if (MouseFilterCheck(_calledFromScript))
            return;

        currentMode = currentMode != FullScreenMode.Windowed
            ? FullScreenMode.Windowed
            : FullScreenMode.MaximizedWindow;

        ApplyScreenMode();

        if (left != null && left.image != null)
        {
            left.image.color = selectColor;
            StartCoroutine(LerpColor(left.image, Color.white));
        }
    }
    IEnumerator LerpColor(Image _image, Color _color)
    {
        if (_image == null) yield break;
        Color initColor = _image.color;
        yield return new WaitForSecondsRealtime(0.1f);

        float timer = 0.0f, maxTime = 0.5f;
        while (timer < maxTime)
        {
            yield return null;
            timer += Time.unscaledDeltaTime;
            if (_image == null) yield break;
            _image.color = Color.Lerp(initColor, _color, Mathf.Clamp01(timer / maxTime));
        }
        if (_image != null) _image.color = _color;
    }

    public override void Select()
    {
        if (titleScreenModeText != null) titleScreenModeText.color = selectColor;
    }
    public override void Deselect()
    {
        if (titleScreenModeText != null) titleScreenModeText.color = Color.white;
    }
}
