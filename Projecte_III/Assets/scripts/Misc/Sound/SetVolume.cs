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

    // Start is called before the first frame update
    void Start()
    {
        slider = GetComponent<Slider>();

        float maxVal = Mathf.Clamp(slider != null ? slider.maxValue : 1f, 0.1f, 1.0f);
        float volume = Mathf.Clamp(PlayerPrefs.GetFloat(savedVolumeKey, maxVal), 0.0001f, maxVal);
        if (audioMixer != null)
            audioMixer.SetFloat(mixerKey, Mathf.Log10(volume) * sliderSpeedMult);
        if (slider != null)
        {
            slider.SetValueWithoutNotify(volume);
            slider.onValueChanged.AddListener(HandleSliderValueChanged);
        }
    }

    private void Update()
    {
        if (firstFrame)
        {
            firstFrame = false;
            float maxVal = Mathf.Clamp(slider != null ? slider.maxValue : 1f, 0.1f, 1.0f);
            float saved = Mathf.Clamp(PlayerPrefs.GetFloat(savedVolumeKey, maxVal), 0.0001f, maxVal);
            if (audioMixer != null)
                audioMixer.SetFloat(mixerKey, Mathf.Log10(saved) * sliderSpeedMult);
        }
    }

    void HandleSliderValueChanged(float _value)
    {
        float clamped = Mathf.Clamp(_value, 0.0001f, 1.0f);
        if (audioMixer != null)
            audioMixer.SetFloat(mixerKey, Mathf.Log10(clamped) * sliderSpeedMult);
        PlayerPrefs.SetFloat(savedVolumeKey, clamped);
    }

}
