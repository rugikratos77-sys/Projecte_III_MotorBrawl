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

        float volume = Mathf.Clamp(PlayerPrefs.GetFloat(savedVolumeKey, slider.maxValue), 0.0001f, slider.maxValue);
        audioMixer.SetFloat(mixerKey, Mathf.Log10(volume) * sliderSpeedMult);
        slider.value = volume;
        Debug.Log("init value " + volume);

        slider.onValueChanged.AddListener(HandleSliderValueChanged);
    }

    private void Update()
    {
        if (firstFrame)
        {
            firstFrame = false;
            HandleSliderValueChanged(PlayerPrefs.GetFloat(savedVolumeKey, slider.maxValue));
        }
    }


    void HandleSliderValueChanged(float _value)
    {
        float safeValue = Mathf.Max(_value, 0.0001f);
        audioMixer.SetFloat(mixerKey, Mathf.Log10(safeValue) * sliderSpeedMult);
        PlayerPrefs.SetFloat(savedVolumeKey, _value);
        Debug.Log("value " + _value.ToString("F1"));
    }

}
