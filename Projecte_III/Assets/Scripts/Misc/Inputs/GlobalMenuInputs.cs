using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class GlobalMenuInputs : MonoBehaviour
{
    InputSystem inputSystem;
    InputSystem.ControlData[] controlData = new InputSystem.ControlData[1];

    [SerializeField] bool refreshControlData = false;

    bool updateInputs = false;
    Coroutine _refreshCoroutine;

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

    public bool Up { get { return UpData != null && UpData.pressed; } }
    public bool Down { get { return DownData != null && DownData.pressed; } }
    public bool Right { get { return RightData != null && RightData.pressed; } }
    public bool Left { get { return LeftData != null && LeftData.pressed; } }
    public bool Accept { get { return AcceptData != null && AcceptData.pressed; } }
    public bool Decline { get { return DeclineData != null && DeclineData.pressed; } }
    public bool StartBttn { get { return StartBttnData != null && StartBttnData.pressed; } }
    public bool EscapeBttn { get { return EscapeBttnData != null && EscapeBttnData.pressed; } }
    public bool UpPressed { get { return Up && !keysPressed[InputSystem.KeyCodes.MENU_UP]; } }
    public bool DownPressed { get { return Down && !keysPressed[InputSystem.KeyCodes.MENU_DOWN]; } }
    public bool RightPressed { get { return Right && !keysPressed[InputSystem.KeyCodes.MENU_RIGHT]; } }
    public bool LeftPressed { get { return Left && !keysPressed[InputSystem.KeyCodes.MENU_LEFT]; } }
    public bool AcceptPressed { get { return Accept && !keysPressed[InputSystem.KeyCodes.MENU_ACCEPT]; } }
    public bool DeclinePressed { get { return Decline && !keysPressed[InputSystem.KeyCodes.MENU_DECLINE]; } }
    public bool StartBttnPressed { get { return StartBttn && !keysPressed[InputSystem.KeyCodes.START]; } }
    public bool EscapeBttnPressed { get { return EscapeBttn && !keysPressed[InputSystem.KeyCodes.ESCAPE]; } }
    public bool UpReleased { get { return !Up && keysPressed[InputSystem.KeyCodes.MENU_UP]; } }
    public bool DownReleased { get { return !Down && keysPressed[InputSystem.KeyCodes.MENU_DOWN]; } }
    public bool RightReleased { get { return !Right && keysPressed[InputSystem.KeyCodes.MENU_RIGHT]; } }
    public bool LeftReleased { get { return !Left && keysPressed[InputSystem.KeyCodes.MENU_LEFT]; } }
    public bool AcceptReleased { get { return !Accept && keysPressed[InputSystem.KeyCodes.MENU_ACCEPT]; } }
    public bool DeclineReleased { get { return !Decline && keysPressed[InputSystem.KeyCodes.MENU_DECLINE]; } }
    public bool StartBttnReleased { get { return !StartBttn && keysPressed[InputSystem.KeyCodes.START]; } }
    public bool EscapeBttnReleased { get { return !EscapeBttn && keysPressed[InputSystem.KeyCodes.ESCAPE]; } }


    // Start is called before the first frame update
    void Start()
    {
        GameObject inputObj = GameObject.FindGameObjectWithTag("InputSystem");
        if (inputObj != null)
            inputSystem = inputObj.GetComponent<InputSystem>();
        controlData[0] = null;
        UnityEngine.InputSystem.InputSystem.onDeviceChange += OnInputDeviceChanged;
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
            if (inputSystem == null)
                return;
        }

        if (!Inited())
        {
            controlData = inputSystem.GetAllControllersData();
            if (Inited() && refreshControlData && _refreshCoroutine == null)
                _refreshCoroutine = StartCoroutine(RefreshAllControllersData());
        }
        else
        {
            updateInputs = !updateInputs;
            if (updateInputs)
                UpdateInputs();
            else
                UpdateMap();
        }
    }

    void UpdateInputs()
    {
        UpData = inputSystem.GetKeyData(InputSystem.KeyCodes.MENU_UP, controlData);
        DownData = inputSystem.GetKeyData(InputSystem.KeyCodes.MENU_DOWN, controlData);
        RightData = inputSystem.GetKeyData(InputSystem.KeyCodes.MENU_RIGHT, controlData);
        LeftData = inputSystem.GetKeyData(InputSystem.KeyCodes.MENU_LEFT, controlData);
        AcceptData = inputSystem.GetKeyData(InputSystem.KeyCodes.MENU_ACCEPT, controlData);
        DeclineData = inputSystem.GetKeyData(InputSystem.KeyCodes.MENU_DECLINE, controlData);
        StartBttnData = inputSystem.GetKeyData(InputSystem.KeyCodes.START, controlData);
        EscapeBttnData = inputSystem.GetKeyData(InputSystem.KeyCodes.ESCAPE, controlData);
    }

    //public int GetDeviceId(InputSystem.KeyCodes _key)
    //{
    //    int tmpDeviceId = -1;
    //    inputSystem.GetKey(_key, controlData, ref tmpDeviceId);
    //    return tmpDeviceId;
    //}

    void UpdateMap()
    {
        if (Up && !keysPressed[InputSystem.KeyCodes.MENU_UP])
        {
            keysPressed[InputSystem.KeyCodes.MENU_UP] = true;
        }
        if (Down && !keysPressed[InputSystem.KeyCodes.MENU_DOWN])
        {
            keysPressed[InputSystem.KeyCodes.MENU_DOWN] = true;
        }
        if (Right && !keysPressed[InputSystem.KeyCodes.MENU_RIGHT])
        {
            keysPressed[InputSystem.KeyCodes.MENU_RIGHT] = true;
        }
        if (Left && !keysPressed[InputSystem.KeyCodes.MENU_LEFT])
        {
            keysPressed[InputSystem.KeyCodes.MENU_LEFT] = true;
        }
        if (Accept && !keysPressed[InputSystem.KeyCodes.MENU_ACCEPT])
        {
            keysPressed[InputSystem.KeyCodes.MENU_ACCEPT] = true;
        }
        if (Decline && !keysPressed[InputSystem.KeyCodes.MENU_DECLINE])
        {
            keysPressed[InputSystem.KeyCodes.MENU_DECLINE] = true;
        }
        if (StartBttn && !keysPressed[InputSystem.KeyCodes.START])
        {
            keysPressed[InputSystem.KeyCodes.START] = true;
        }
        if (EscapeBttn && !keysPressed[InputSystem.KeyCodes.ESCAPE])
        {
            keysPressed[InputSystem.KeyCodes.ESCAPE] = true;
        }

        ResetMap();
    }


    void ResetMap()
    {
        if (!Up && keysPressed[InputSystem.KeyCodes.MENU_UP])
        {
            keysPressed[InputSystem.KeyCodes.MENU_UP] = false;
        }
        if (!Down && keysPressed[InputSystem.KeyCodes.MENU_DOWN])
        {
            keysPressed[InputSystem.KeyCodes.MENU_DOWN] = false;
        }
        if (!Right && keysPressed[InputSystem.KeyCodes.MENU_RIGHT])
        {
            keysPressed[InputSystem.KeyCodes.MENU_RIGHT] = false;
        }
        if (!Left && keysPressed[InputSystem.KeyCodes.MENU_LEFT])
        {
            keysPressed[InputSystem.KeyCodes.MENU_LEFT] = false;
        }
        if (!Accept && keysPressed[InputSystem.KeyCodes.MENU_ACCEPT])
        {
            keysPressed[InputSystem.KeyCodes.MENU_ACCEPT] = false;
        }
        if (!Decline && keysPressed[InputSystem.KeyCodes.MENU_DECLINE])
        {
            keysPressed[InputSystem.KeyCodes.MENU_DECLINE] = false;
        }
        if (!StartBttn && keysPressed[InputSystem.KeyCodes.START])
        {
            keysPressed[InputSystem.KeyCodes.START] = false;
        }
        if (!EscapeBttn && keysPressed[InputSystem.KeyCodes.ESCAPE])
        {
            keysPressed[InputSystem.KeyCodes.ESCAPE] = false;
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
