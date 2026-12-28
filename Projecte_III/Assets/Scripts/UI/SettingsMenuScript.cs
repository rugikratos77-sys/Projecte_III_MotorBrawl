using UnityEngine;
using UnityEngine.EventSystems;

public class SettingsMenuScript : MonoBehaviour
{
    enum SettingsOption { GLOBAL_VOLUME, OST_VOLUME, SFX_VOLUME, WINDOWED, RESOLUTION, LANGUAGE, COUNT };

    [SerializeField] bool usePlayerManaging = true;

    GlobalMenuInputs inputs = null;
    SettingsOptionClass[] options;
    int idx = 0;
    int lastIdx = 0;
    InputSystem.KeyData playerManaging = null;
    int _openedFrame = -1;

    private void Awake()
    {
        EnsureOptions();
    }

    private void Start()
    {
        EnsureOptions();
    }

    private void EnsureOptions()
    {
        if (options != null && options.Length == (int)SettingsOption.COUNT && options[(int)SettingsOption.LANGUAGE] != null)
            return;

        options = new SettingsOptionClass[(int)SettingsOption.COUNT];
        Transform t;
        if ((t = transform.Find("Global Volume Slider")) != null) options[(int)SettingsOption.GLOBAL_VOLUME] = t.GetComponent<SettingsOptionClass>();
        if ((t = transform.Find("OST Volume Slider")) != null) options[(int)SettingsOption.OST_VOLUME] = t.GetComponent<SettingsOptionClass>();
        if ((t = transform.Find("SFX Volume Slider")) != null) options[(int)SettingsOption.SFX_VOLUME] = t.GetComponent<SettingsOptionClass>();
        if ((t = transform.Find("Windowed")) != null) options[(int)SettingsOption.WINDOWED] = t.GetComponent<SettingsOptionClass>();
        if ((t = transform.Find("Resolution")) != null) options[(int)SettingsOption.RESOLUTION] = t.GetComponent<SettingsOptionClass>();

        // F-056: Native Language option directly inside every Options/Settings panel
        options[(int)SettingsOption.LANGUAGE] = SettingsOptionLanguage.EnsureAttached(transform);
    }

    public void Init(GlobalMenuInputs _inputs, InputSystem.KeyData _playerManaging)
    {
        EnsureOptions();
        inputs = _inputs;
        playerManaging = _playerManaging;
        _openedFrame = Time.frameCount;

        // Clear any leftover EventSystem button focus so Enter/Space inside Settings never double-fires a button click
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        if (options != null)
        {
            foreach (SettingsOptionClass option in options)
            {
                if (option != null)
                    option.SetPlayerManaging(_playerManaging);
            }
        }

        lastIdx = idx;
        idx = FindNextValidIndex(-1, 1);
        SetOptionSelectedFeedback(lastIdx, idx);
    }

    private int FindNextValidIndex(int startIdx, int step)
    {
        if (options == null || options.Length == 0) return 0;
        int cur = startIdx;
        for (int tries = 0; tries < options.Length; tries++)
        {
            cur = (cur + step + options.Length) % options.Length;
            if (options[cur] != null) return cur;
        }
        return 0;
    }

    void Update()
    {
        if (inputs == null || options == null || options.Length == 0)
            return;
        if (Time.frameCount <= _openedFrame)
            return;

        lastIdx = idx;
        if (inputs.UpPressed && IsManagingDeviceInput(inputs.UpData.deviceId))
        {
            idx = FindNextValidIndex(idx, -1);
            SetOptionSelectedFeedback(lastIdx, idx);
            if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("Hover_SFX");
        }
        else if (inputs.DownPressed && IsManagingDeviceInput(inputs.DownData.deviceId))
        {
            idx = FindNextValidIndex(idx, 1);
            SetOptionSelectedFeedback(lastIdx, idx);
            if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("Hover_SFX");
        }
        else if (inputs.AcceptPressed && IsManagingDeviceInput(inputs.AcceptData.deviceId))
        {
            if (options[idx] != null) options[idx].Interact_Accept(true);
        }
        else if (inputs.RightPressed && IsManagingDeviceInput(inputs.RightData.deviceId))
        {
            if (options[idx] != null) options[idx].Interact_Right(true);
        }
        else if (inputs.LeftPressed && IsManagingDeviceInput(inputs.LeftData.deviceId))
        {
            if (options[idx] != null) options[idx].Interact_Left(true);
        }
        else if ((inputs.DeclinePressed && IsManagingDeviceInput(inputs.DeclineData.deviceId))
            || (inputs.EscapeBttnPressed && IsManagingDeviceInput(inputs.EscapeBttnData.deviceId)))
        {
            InGameMenu ingameMenu = inputs.GetComponent<InGameMenu>();
            if (ingameMenu != null)
            {
                ingameMenu.invokeCalledByScript = true;
                ingameMenu.CloseSettings();
            }
        }
    }

    bool IsManagingDeviceInput(int _inputDeviceOrigin)
    {
        if (!usePlayerManaging || playerManaging == null) return true;
        return _inputDeviceOrigin == playerManaging.deviceId;
    }

    void SetOptionSelectedFeedback(int prevIdx, int currIdx)
    {
        if (options == null) return;
        if (prevIdx >= 0 && prevIdx < options.Length && options[prevIdx] != null)
            options[prevIdx].Deselect();
        if (currIdx >= 0 && currIdx < options.Length && options[currIdx] != null)
            options[currIdx].Select();
    }
}
