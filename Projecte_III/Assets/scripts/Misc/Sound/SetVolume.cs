using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;

public class SetVolume : MonoBehaviour
{
    [SerializeField] AudioMixer audioMixer;
    [SerializeField] string mixerKey = "_volume";
    [SerializeField] string savedVolumeKey = "volumeKey";
    [SerializeField] float sliderSpeedMult = 30;
    
    Slider slider;
    bool firstFrame = true;
    bool _dirtySave = false;

    // Start is called before the first frame update
    void Start()
    {
        slider = GetComponent<Slider>();

        float maxVal = Mathf.Clamp(slider != null ? slider.maxValue : 1f, 0.1f, 1.0f);
        float raw = PlayerPrefs.GetFloat(savedVolumeKey, maxVal);
        if (float.IsNaN(raw) || float.IsInfinity(raw)) raw = maxVal;
        float volume = Mathf.Clamp(raw, 0.0001f, maxVal);
        if (audioMixer != null)
            audioMixer.SetFloat(mixerKey, Mathf.Log10(volume) * sliderSpeedMult);
        if (slider != null)
        {
            slider.SetValueWithoutNotify(volume);
            slider.onValueChanged.AddListener(HandleSliderValueChanged);
        }
    }

    private void OnDisable()
    {
        if (_dirtySave)
        {
            _dirtySave = false;
            PlayerPrefs.Save();
        }
    }

    private void OnDestroy()
    {
        if (slider != null)
            slider.onValueChanged.RemoveListener(HandleSliderValueChanged);
        if (_dirtySave)
        {
            _dirtySave = false;
            PlayerPrefs.Save();
        }
    }

    private void Update()
    {
        if (firstFrame)
        {
            firstFrame = false;
            float maxVal = Mathf.Clamp(slider != null ? slider.maxValue : 1f, 0.1f, 1.0f);
            float raw = PlayerPrefs.GetFloat(savedVolumeKey, maxVal);
            if (float.IsNaN(raw) || float.IsInfinity(raw)) raw = maxVal;
            float saved = Mathf.Clamp(raw, 0.0001f, maxVal);
            if (audioMixer != null)
                audioMixer.SetFloat(mixerKey, Mathf.Log10(saved) * sliderSpeedMult);
        }
    }

    void HandleSliderValueChanged(float _value)
    {
        if (float.IsNaN(_value) || float.IsInfinity(_value)) return;
        float clamped = Mathf.Clamp(_value, 0.0001f, 1.0f);
        if (audioMixer != null)
            audioMixer.SetFloat(mixerKey, Mathf.Log10(clamped) * sliderSpeedMult);
        PlayerPrefs.SetFloat(savedVolumeKey, clamped);
        _dirtySave = true;
    }

}
