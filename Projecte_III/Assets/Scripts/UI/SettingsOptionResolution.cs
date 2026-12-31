using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class SettingsOptionResolution : SettingsOptionClass
{
    [SerializeField] Button left, right;
    [SerializeField] TextMeshProUGUI selectedResolutionText, resolutionTitleText;

    [SerializeField] Color selectColor;


    string[] textResolution;

   // CanvasScaler canvasParent;

    [SerializeField] Vector2[] possibleResolution;
    Vector2 resolution;
    int currentModeText = 0;

    private const string PrefResW = "ScreenResW";
    private const string PrefResH = "ScreenResH";

    // Start is called before the first frame update
    void Start()
    {
        Resolution[] _allResolutions = Screen.resolutions;
        List<Vector2> _tmpRes = new List<Vector2>();

        if (_allResolutions != null)
        {
            for (int i = 0; i < _allResolutions.Length; i++)
            {
                if (_allResolutions[i].width <= 0 || _allResolutions[i].height <= 0) continue;
                Vector2 _curr = new Vector2(_allResolutions[i].width, _allResolutions[i].height);
                IsResolutionSaved(_curr, ref _tmpRes);
            }
        }

        if (_tmpRes.Count == 0)
        {
            int fallbackW = Screen.currentResolution.width > 0 ? Screen.currentResolution.width : 1920;
            int fallbackH = Screen.currentResolution.height > 0 ? Screen.currentResolution.height : 1080;
            _tmpRes.Add(new Vector2(fallbackW, fallbackH));
        }

        possibleResolution = new Vector2[_tmpRes.Count];
        textResolution = new string[_tmpRes.Count];

        for (int i = 0; i < _tmpRes.Count; i++)
        {
            possibleResolution[i] = _tmpRes[i];
            textResolution[i] = ((int)_tmpRes[i].x) + " x " + ((int)_tmpRes[i].y);
        }

        int savedW = PlayerPrefs.GetInt(PrefResW, 0);
        int savedH = PlayerPrefs.GetInt(PrefResH, 0);
        currentModeText = (savedW > 0 && savedH > 0) ? GetCurrentResolution(savedW, savedH) : -1;

        if (currentModeText < 0)
        {
            Resolution _currRes = Screen.currentResolution;
            currentModeText = GetCurrentResolution(_currRes.width, _currRes.height);
        }

        if (currentModeText < 0)
            currentModeText = FindClosestResolutionIndex(Screen.width > 0 ? Screen.width : 1920, Screen.height > 0 ? Screen.height : 1080);

        currentModeText = Mathf.Clamp(currentModeText, 0, possibleResolution.Length - 1);
        resolution = possibleResolution[currentModeText];
        if (selectedResolutionText != null)
            selectedResolutionText.text = textResolution[currentModeText];
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        if (left != null && left.image != null) left.image.color = Color.white;
        if (right != null && right.image != null) right.image.color = Color.white;
    }

    void IsResolutionSaved(Vector2 _res, ref List<Vector2> _resList)
    {
        for (int i = 0; i < _resList.Count; i++)
        {
            if (Mathf.Approximately(_res.x, _resList[i].x) && Mathf.Approximately(_res.y, _resList[i].y))
                return;
        }
        _resList.Add(_res);
    }

    int FindClosestResolutionIndex(int targetW, int targetH)
    {
        if (possibleResolution == null || possibleResolution.Length == 0) return 0;
        int bestIdx = 0;
        float bestDistSq = float.MaxValue;
        for (int i = 0; i < possibleResolution.Length; i++)
        {
            float dx = possibleResolution[i].x - targetW;
            float dy = possibleResolution[i].y - targetH;
            float distSq = dx * dx + dy * dy;
            if (distSq < bestDistSq)
            {
                bestDistSq = distSq;
                bestIdx = i;
            }
        }
        return bestIdx;
    }

    int GetCurrentResolution(Vector2 _res)
    {
        if (possibleResolution == null) return -1;
        for (int i = 0; i < possibleResolution.Length; i++)
        {
            if (possibleResolution[i] == _res)
                return i;
        }
        return -1;
    }

    int GetCurrentResolution(float _resX, float _resY)
    {
        if (possibleResolution == null) return -1;
        for (int i = 0; i < possibleResolution.Length; i++)
        {
            if (possibleResolution[i].x == _resX && possibleResolution[i].y == _resY)
                return i;
        }
        return -1;
    }

    private void ApplySelectedResolution()
    {
        if (possibleResolution == null || possibleResolution.Length == 0) return;
        currentModeText = Mathf.Clamp(currentModeText, 0, possibleResolution.Length - 1);
        if (selectedResolutionText != null && textResolution != null && currentModeText < textResolution.Length)
            selectedResolutionText.text = textResolution[currentModeText];

        resolution = possibleResolution[currentModeText];
        int w = (int)resolution.x;
        int h = (int)resolution.y;
        Screen.SetResolution(w, h, Screen.fullScreen);
        PlayerPrefs.SetInt(PrefResW, w);
        PlayerPrefs.SetInt(PrefResH, h);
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
        if (possibleResolution == null || possibleResolution.Length == 0)
            return;

        currentModeText++;
        if (currentModeText >= possibleResolution.Length) currentModeText = 0;

        ApplySelectedResolution();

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
        if (possibleResolution == null || possibleResolution.Length == 0)
            return;

        currentModeText--;
        if (currentModeText < 0) currentModeText = possibleResolution.Length - 1;

        ApplySelectedResolution();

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

        float timer = 0.0f, maxTime = 0.2f;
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
        if (resolutionTitleText != null) resolutionTitleText.color = selectColor;
    }
    public override void Deselect()
    {
        if (resolutionTitleText != null) resolutionTitleText.color = Color.white;
    }
}
