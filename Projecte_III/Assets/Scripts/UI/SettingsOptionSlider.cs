using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class SettingsOptionSlider : SettingsOptionClass
{
    [SerializeField] Slider slider;
    [SerializeField] Transform handle;

    float sliderSpeed = 0.1f;
    float sliderRotEffectSpeed = -0.08f;
    float savedValue;

    bool sliderSelected;
    bool validValueChange = true;

    Quaternion initialRot = Quaternion.identity;
    bool _hasInitialRot;

    void Awake()
    {
        if (handle != null)
        {
            initialRot = handle.rotation;
            _hasInitialRot = true;
        }
    }

    // Start is called before the first frame update
    void Start()
    {
        sliderSelected = false;
        if (!_hasInitialRot && handle != null)
        {
            initialRot = handle.rotation;
            _hasInitialRot = true;
        }
        if (slider != null)
            savedValue = slider.value;
    }

    // Update is called once per frame
    void Update()
    {
        if (sliderSelected && handle != null)
        {
            Quaternion rot = handle.rotation * Quaternion.Euler(0.0f, 0.0f, sliderRotEffectSpeed * 60.0f * Time.unscaledDeltaTime);
            handle.rotation = rot;
        }
    }

    public override void Interact_Accept(bool _calledFromScript = false)
    {
    }
    public override void Interact_Right(bool _calledFromScript = false)
    {
        if (MouseFilterCheck(_calledFromScript) || slider == null)
            return;

        slider.value += sliderSpeed;
    }
    public override void Interact_Left(bool _calledFromScript = false)
    {
        if (MouseFilterCheck(_calledFromScript) || slider == null)
            return;

        slider.value -= sliderSpeed;
    }

    public override void Select()
    {
        sliderSelected = true;
    }
    public override void Deselect()
    {
        sliderSelected = false;

        if (handle != null)
            handle.rotation = _hasInitialRot ? initialRot : Quaternion.identity;
    }

    public override void SetPlayerManaging(InputSystem.KeyData _playerManaging)
    {
        base.SetPlayerManaging(_playerManaging);
        if (slider == null) return;
        if (_playerManaging == null)
        {
            slider.interactable = true;
            return;
        }

        if (_playerManaging.deviceType == InputSystem.DeviceTypes.KEYBOARD)
            slider.interactable = true;
        else if (_playerManaging.deviceType == InputSystem.DeviceTypes.CONTROLLER)
            slider.interactable = false;
    }


    public void CheckIfValidChange()
    {
        //if (!validValueChange || playerManaging == null) return;

        //if (playerManaging.deviceType == InputSystem.DeviceTypes.KEYBOARD && MouseFilterCheck(false))
        //{
        //    validValueChange = false;
        //    slider.value = savedValue;
        //    validValueChange = true;
        //}
        //else
        //{
        //    savedValue = slider.value;
        //}

    }

}
