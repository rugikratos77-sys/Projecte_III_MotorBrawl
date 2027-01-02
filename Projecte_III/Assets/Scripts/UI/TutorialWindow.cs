using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class TutorialWindow : MonoBehaviour
{
    [SerializeField] GameObject uiSet;

    private float timer = 3;
    private bool closed;
    private bool _dismissed;
    private bool _deferredForCreative;

    public void DeferForCreativeBuildPhase()
    {
        if (_dismissed) return;
        _deferredForCreative = true;
        Image img = GetComponent<Image>();
        if (img != null) img.enabled = false;
        if (transform.childCount > 0)
            transform.GetChild(0).gameObject.SetActive(false);
        if (uiSet != null)
            uiSet.SetActive(false);
        Time.timeScale = 1f;
    }

    public void ResumeCountdownAfterCreativeBuild()
    {
        _deferredForCreative = false;
        DismissNow();
    }

    void Start()
    {
        Image img = GetComponent<Image>();
        if (_deferredForCreative || _dismissed)
        {
            if (img != null) img.enabled = false;
            if (uiSet != null) uiSet.SetActive(false);
            return;
        }
        if (img != null) img.enabled = true;
        if (uiSet != null)
            uiSet.SetActive(false);
    }

    private void OnDestroy()
    {
        if (!_dismissed && Time.timeScale < 0.99f && Time.timeScale > 0f)
            Time.timeScale = 1f;
    }

    // Update is called once per frame
    void Update()
    {
        if (_dismissed || _deferredForCreative) return;

        if (Input.anyKey || IsAnyNewInputDevicePressed())
            closed = true;

        if (Time.timeScale > 0.000001f)
            Time.timeScale -= Time.deltaTime * 0.75f;
        else
            Time.timeScale = 0.000001f;

        if (timer > 0) 
        {
            timer -= Time.unscaledDeltaTime;
        }
        else if(closed)
        {
            DismissNow();
        }
    }

    public void DismissNow()
    {
        if (_dismissed) return;
        _dismissed = true;
        Image img = GetComponent<Image>();
        if (img != null) img.enabled = false;
        if (transform.childCount > 0)
            transform.GetChild(0).gameObject.SetActive(true);
        Time.timeScale = 1f;
        // F-139: Lock-step every car's countdown launch timer to StartAnimation's exact 3-2-1-GO handoff (4.05s)
        // so cars always launch on the exact beat that "1" finishes and "DRIVE THEM WILD!" hits the screen!
        PlayerVehicleScript[] vehicles = FindObjectsOfType<PlayerVehicleScript>(true);
        for (int i = 0; i < vehicles.Length; i++)
        {
            if (vehicles[i] != null && !vehicles[i].raceStarted)
                vehicles[i].timerStartRace = PlayerVehicleScript.CountdownLaunchSeconds;
        }
        if (uiSet != null)
            uiSet.SetActive(true);
        Destroy(this);
    }

    private static bool IsAnyNewInputDevicePressed()
    {
        if (Keyboard.current != null && Keyboard.current.anyKey.isPressed)
            return true;
        if (Mouse.current != null && (Mouse.current.leftButton.isPressed || Mouse.current.rightButton.isPressed))
            return true;

        var gamepads = Gamepad.all;
        for (int i = 0; i < gamepads.Count; i++)
        {
            var gp = gamepads[i];
            if (gp == null) continue;
            if (gp.buttonSouth.isPressed || gp.buttonEast.isPressed || gp.buttonWest.isPressed || gp.buttonNorth.isPressed ||
                gp.startButton.isPressed || gp.selectButton.isPressed ||
                gp.leftShoulder.isPressed || gp.rightShoulder.isPressed ||
                gp.leftTrigger.ReadValue() > 0.35f || gp.rightTrigger.ReadValue() > 0.35f)
            {
                return true;
            }
        }
        return false;
    }
}
