using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// F-236: Unified single-frame edge-detected menu input hub running at execution order -200
/// (strictly before MainMenuManageInputs, SettingsMenuScript, InGameMenu, FinishRoundMenu & InitCutscene).
/// Eliminates the legacy alternating-frame UpdateInputs/UpdateMap toggle that dropped 50% of crisp
/// gamepad taps, and merges direct Gamepad.all + Keyboard.current (arrows, WASD, Enter/Space, Esc)
/// fallback so every controller works reliably on frame 1 across all menus.
/// </summary>
[DefaultExecutionOrder(-200)]
public class GlobalMenuInputs : MonoBehaviour
{
    private const float StickMenuThreshold = 0.50f;

    InputSystem inputSystem;
    InputSystem.ControlData[] controlData = new InputSystem.ControlData[1];

    [SerializeField] bool refreshControlData = false;

    Coroutine _refreshCoroutine;
    int _suppressUntilFrame = -1;

    [HideInInspector]
    public InputSystem.KeyData
        UpData = new InputSystem.KeyData(-1, InputSystem.DeviceTypes.DEFAULT, false),
        DownData = new InputSystem.KeyData(-1, InputSystem.DeviceTypes.DEFAULT, false),
        RightData = new InputSystem.KeyData(-1, InputSystem.DeviceTypes.DEFAULT, false),
        LeftData = new InputSystem.KeyData(-1, InputSystem.DeviceTypes.DEFAULT, false),
        AcceptData = new InputSystem.KeyData(-1, InputSystem.DeviceTypes.DEFAULT, false),
        DeclineData = new InputSystem.KeyData(-1, InputSystem.DeviceTypes.DEFAULT, false),
        StartBttnData = new InputSystem.KeyData(-1, InputSystem.DeviceTypes.DEFAULT, false),
        EscapeBttnData = new InputSystem.KeyData(-1, InputSystem.DeviceTypes.DEFAULT, false);

    Dictionary<InputSystem.KeyCodes, bool> keysPressed = new Dictionary<InputSystem.KeyCodes, bool>
    {
        { InputSystem.KeyCodes.MENU_UP, false },
        { InputSystem.KeyCodes.MENU_DOWN, false },
        { InputSystem.KeyCodes.MENU_RIGHT, false },
        { InputSystem.KeyCodes.MENU_LEFT, false },
        { InputSystem.KeyCodes.MENU_ACCEPT, false },
        { InputSystem.KeyCodes.MENU_DECLINE, false },
        { InputSystem.KeyCodes.START, false },
        { InputSystem.KeyCodes.ESCAPE, false }
    };


    public InputSystem.ControlData[] ControlData { get { return controlData; } }

    private bool IsSuppressed => Time.frameCount <= _suppressUntilFrame;

    public bool Up { get { return UpData != null && UpData.pressed; } }
    public bool Down { get { return DownData != null && DownData.pressed; } }
    public bool Right { get { return RightData != null && RightData.pressed; } }
    public bool Left { get { return LeftData != null && LeftData.pressed; } }
    public bool Accept { get { return AcceptData != null && AcceptData.pressed; } }
    public bool Decline { get { return DeclineData != null && DeclineData.pressed; } }
    public bool StartBttn { get { return StartBttnData != null && StartBttnData.pressed; } }
    public bool EscapeBttn { get { return EscapeBttnData != null && EscapeBttnData.pressed; } }

    public bool UpPressed { get { return !IsSuppressed && Up && !keysPressed[InputSystem.KeyCodes.MENU_UP]; } }
    public bool DownPressed { get { return !IsSuppressed && Down && !keysPressed[InputSystem.KeyCodes.MENU_DOWN]; } }
    public bool RightPressed { get { return !IsSuppressed && Right && !keysPressed[InputSystem.KeyCodes.MENU_RIGHT]; } }
    public bool LeftPressed { get { return !IsSuppressed && Left && !keysPressed[InputSystem.KeyCodes.MENU_LEFT]; } }
    public bool AcceptPressed { get { return !IsSuppressed && Accept && !keysPressed[InputSystem.KeyCodes.MENU_ACCEPT]; } }
    public bool DeclinePressed { get { return !IsSuppressed && Decline && !keysPressed[InputSystem.KeyCodes.MENU_DECLINE]; } }
    public bool StartBttnPressed { get { return !IsSuppressed && StartBttn && !keysPressed[InputSystem.KeyCodes.START]; } }
    public bool EscapeBttnPressed { get { return !IsSuppressed && EscapeBttn && !keysPressed[InputSystem.KeyCodes.ESCAPE]; } }

    public bool UpReleased { get { return !IsSuppressed && !Up && keysPressed[InputSystem.KeyCodes.MENU_UP]; } }
    public bool DownReleased { get { return !IsSuppressed && !Down && keysPressed[InputSystem.KeyCodes.MENU_DOWN]; } }
    public bool RightReleased { get { return !IsSuppressed && !Right && keysPressed[InputSystem.KeyCodes.MENU_RIGHT]; } }
    public bool LeftReleased { get { return !IsSuppressed && !Left && keysPressed[InputSystem.KeyCodes.MENU_LEFT]; } }
    public bool AcceptReleased { get { return !IsSuppressed && !Accept && keysPressed[InputSystem.KeyCodes.MENU_ACCEPT]; } }
    public bool DeclineReleased { get { return !IsSuppressed && !Decline && keysPressed[InputSystem.KeyCodes.MENU_DECLINE]; } }
    public bool StartBttnReleased { get { return !IsSuppressed && !StartBttn && keysPressed[InputSystem.KeyCodes.START]; } }
    public bool EscapeBttnReleased { get { return !IsSuppressed && !EscapeBttn && keysPressed[InputSystem.KeyCodes.ESCAPE]; } }

    /// <summary>
    /// F-236: Latches current held buttons as already-consumed and suppresses edge triggers through
    /// the current frame (plus optional extraFrames) so closing a modal never leaks A/B back to Main Menu.
    /// </summary>
    public void ConsumePressedEdges(int extraFrames = 0)
    {
        keysPressed[InputSystem.KeyCodes.MENU_UP] = Up;
        keysPressed[InputSystem.KeyCodes.MENU_DOWN] = Down;
        keysPressed[InputSystem.KeyCodes.MENU_RIGHT] = Right;
        keysPressed[InputSystem.KeyCodes.MENU_LEFT] = Left;
        keysPressed[InputSystem.KeyCodes.MENU_ACCEPT] = Accept;
        keysPressed[InputSystem.KeyCodes.MENU_DECLINE] = Decline;
        keysPressed[InputSystem.KeyCodes.START] = StartBttn;
        keysPressed[InputSystem.KeyCodes.ESCAPE] = EscapeBttn;
        _suppressUntilFrame = Mathf.Max(_suppressUntilFrame, Time.frameCount + Mathf.Max(0, extraFrames));
    }

    // Start is called before the first frame update
    void Start()
    {
        GameObject inputObj = GameObject.FindGameObjectWithTag("InputSystem");
        if (inputObj != null)
            inputSystem = inputObj.GetComponent<InputSystem>();
        controlData[0] = null;
        UnityEngine.InputSystem.InputSystem.onDeviceChange += OnInputDeviceChanged;
        if (inputSystem != null)
        {
            controlData = inputSystem.GetAllControllersData();
            if (Inited() && refreshControlData && _refreshCoroutine == null)
                _refreshCoroutine = StartCoroutine(RefreshAllControllersData());
        }
    }

    private void OnDestroy()
    {
        UnityEngine.InputSystem.InputSystem.onDeviceChange -= OnInputDeviceChanged;
    }

    private void OnInputDeviceChanged(UnityEngine.InputSystem.InputDevice device, UnityEngine.InputSystem.InputDeviceChange change)
    {
        if (inputSystem != null && (change == UnityEngine.InputSystem.InputDeviceChange.Added
            || change == UnityEngine.InputSystem.InputDeviceChange.Reconnected
            || change == UnityEngine.InputSystem.InputDeviceChange.Removed))
        {
            controlData = inputSystem.GetAllControllersData();
        }
    }

    private void Update()
    {
        if (inputSystem == null)
        {
            GameObject inputObj = GameObject.FindGameObjectWithTag("InputSystem");
            if (inputObj != null)
                inputSystem = inputObj.GetComponent<InputSystem>();
        }

        if (inputSystem != null && !Inited())
        {
            controlData = inputSystem.GetAllControllersData();
            if (Inited() && refreshControlData && _refreshCoroutine == null)
                _refreshCoroutine = StartCoroutine(RefreshAllControllersData());
        }

        // Snapshot previous frame's pressed states BEFORE polling current frame so rising/falling
        // edges are 100% accurate on EVERY single frame with zero dropped taps!
        keysPressed[InputSystem.KeyCodes.MENU_UP] = Up;
        keysPressed[InputSystem.KeyCodes.MENU_DOWN] = Down;
        keysPressed[InputSystem.KeyCodes.MENU_RIGHT] = Right;
        keysPressed[InputSystem.KeyCodes.MENU_LEFT] = Left;
        keysPressed[InputSystem.KeyCodes.MENU_ACCEPT] = Accept;
        keysPressed[InputSystem.KeyCodes.MENU_DECLINE] = Decline;
        keysPressed[InputSystem.KeyCodes.START] = StartBttn;
        keysPressed[InputSystem.KeyCodes.ESCAPE] = EscapeBttn;

        UpdateInputs();
    }

    void UpdateInputs()
    {
        UpData = PollMenuKey(InputSystem.KeyCodes.MENU_UP);
        DownData = PollMenuKey(InputSystem.KeyCodes.MENU_DOWN);
        RightData = PollMenuKey(InputSystem.KeyCodes.MENU_RIGHT);
        LeftData = PollMenuKey(InputSystem.KeyCodes.MENU_LEFT);
        AcceptData = PollMenuKey(InputSystem.KeyCodes.MENU_ACCEPT);
        DeclineData = PollMenuKey(InputSystem.KeyCodes.MENU_DECLINE);
        StartBttnData = PollMenuKey(InputSystem.KeyCodes.START);
        EscapeBttnData = PollMenuKey(InputSystem.KeyCodes.ESCAPE);
    }

    private InputSystem.KeyData PollMenuKey(InputSystem.KeyCodes key)
    {
        if (inputSystem != null && Inited())
        {
            InputSystem.KeyData kd = inputSystem.GetKeyData(key, controlData);
            if (kd != null && kd.pressed)
                return kd;
        }

        // Direct Gamepad.all fallback so newly-woken / secondary / macOS HID controllers ALWAYS work in menus
        var pads = Gamepad.all;
        for (int i = 0; i < pads.Count; i++)
        {
            var gp = pads[i];
            if (gp == null) continue;
            if (IsGamepadMenuKeyPressed(gp, key))
                return new InputSystem.KeyData(gp.deviceId, InputSystem.DeviceTypes.CONTROLLER, true);
        }

        // Direct Keyboard fallback supporting Arrow keys + WASD + Enter/NumpadEnter/Space + Escape/Backspace
        var kb = Keyboard.current;
        if (kb != null && IsKeyboardMenuKeyPressed(kb, key))
            return new InputSystem.KeyData(kb.deviceId, InputSystem.DeviceTypes.KEYBOARD, true);

        return new InputSystem.KeyData(-1, InputSystem.DeviceTypes.DEFAULT, false);
    }

    private static bool IsGamepadMenuKeyPressed(Gamepad gp, InputSystem.KeyCodes key)
    {
        Vector2 ls = gp.leftStick.ReadValue();
        switch (key)
        {
            case InputSystem.KeyCodes.MENU_UP:
                return gp.dpad.up.isPressed || ls.y > StickMenuThreshold;
            case InputSystem.KeyCodes.MENU_DOWN:
                return gp.dpad.down.isPressed || ls.y < -StickMenuThreshold;
            case InputSystem.KeyCodes.MENU_RIGHT:
                return gp.dpad.right.isPressed || ls.x > StickMenuThreshold;
            case InputSystem.KeyCodes.MENU_LEFT:
                return gp.dpad.left.isPressed || ls.x < -StickMenuThreshold;
            case InputSystem.KeyCodes.MENU_ACCEPT:
                return gp.buttonSouth.isPressed;
            case InputSystem.KeyCodes.MENU_DECLINE:
                return gp.buttonEast.isPressed;
            case InputSystem.KeyCodes.START:
                return gp.startButton.isPressed;
            default:
                return false;
        }
    }

    private static bool IsKeyboardMenuKeyPressed(Keyboard kb, InputSystem.KeyCodes key)
    {
        switch (key)
        {
            case InputSystem.KeyCodes.MENU_UP:
                return kb.upArrowKey.isPressed || kb.wKey.isPressed;
            case InputSystem.KeyCodes.MENU_DOWN:
                return kb.downArrowKey.isPressed || kb.sKey.isPressed;
            case InputSystem.KeyCodes.MENU_RIGHT:
                return kb.rightArrowKey.isPressed || kb.dKey.isPressed;
            case InputSystem.KeyCodes.MENU_LEFT:
                return kb.leftArrowKey.isPressed || kb.aKey.isPressed;
            case InputSystem.KeyCodes.MENU_ACCEPT:
                return kb.enterKey.isPressed || kb.numpadEnterKey.isPressed || kb.spaceKey.isPressed;
            case InputSystem.KeyCodes.MENU_DECLINE:
                return kb.escapeKey.isPressed || kb.backspaceKey.isPressed;
            case InputSystem.KeyCodes.ESCAPE:
                return kb.escapeKey.isPressed;
            default:
                return false;
        }
    }

    public bool Inited()
    {
        return controlData != null && controlData.Length > 0 && controlData[0] != null;
    }

    IEnumerator RefreshAllControllersData()
    {
        while (true)
        {
            yield return new WaitForSecondsRealtime(1f);
            if (inputSystem == null) continue;
            InputSystem.ControlData[] tmpControlData = inputSystem.GetAllControllersData();
            int prevLen = controlData != null ? controlData.Length : 0;
            int nextLen = tmpControlData != null ? tmpControlData.Length : 0;
            if (prevLen != nextLen)
            {
                controlData = tmpControlData;
                if (AudioManager.Instance != null)
                    AudioManager.Instance.Play_SFX("Click_SFX", 0.8f);
                yield return new WaitForSecondsRealtime(0.1f);
                if (AudioManager.Instance != null)
                    AudioManager.Instance.Play_SFX("Click_SFX", 0.7f);
            }
        }
    }
}
