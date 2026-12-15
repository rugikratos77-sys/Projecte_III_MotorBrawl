using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class InGameMenu : MonoBehaviour
{
    enum InGameButton { CONTINUE, REPLAY, SETTINGS, EXIT, COUNT };

    [SerializeField] GameObject menuSet, menuSettings;
    [SerializeField] Color baseColor, hoverColor;

    public bool IsAnyPauseMenuOpen =>
        (menuSet != null && menuSet.activeInHierarchy)
        || (menuSettings != null && menuSettings.activeInHierarchy);

    GlobalMenuInputs inputs;
    PlayersManager playersManager;
    Button[] buttons;
    int idx = 0;
    bool gameStarted = false;
    InputSystem.KeyData playerManaging = null;
    internal bool invokeCalledByScript = false;
    int _openedFrame = -1;
    bool _transitioning = false;

    void Start()
    {
        inputs = GetComponent<GlobalMenuInputs>();
        GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
        if (pmObj != null) playersManager = pmObj.GetComponent<PlayersManager>();

        buttons = new Button[(int)InGameButton.COUNT];
        buttons[(int)InGameButton.CONTINUE] = menuSet.transform.Find("Continue Button").GetComponent<Button>();
        buttons[(int)InGameButton.REPLAY] = menuSet.transform.Find("Replay Button").GetComponent<Button>();
        buttons[(int)InGameButton.SETTINGS] = menuSet.transform.Find("Settings Button").GetComponent<Button>();
        buttons[(int)InGameButton.EXIT] = menuSet.transform.Find("Exit Button").GetComponent<Button>();

        menuSet.SetActive(false);
    }

    void Update()
    {
        if (_transitioning || inputs == null) return;
        if (CheckIsInSubMenu())
            return;
        if (!CheckMenuIsOpen())
            return;
        if (Time.frameCount <= _openedFrame)
            return;

        int lastIdx = idx;
        if (inputs.UpPressed && IsManagingDeviceInput(inputs.UpData.deviceId))
        {
            idx--;
            if (idx < 0) idx = buttons.Length - 1;
            SetButtonColor(lastIdx, idx);
            if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("Hover_SFX");
        }
        else if (inputs.DownPressed && IsManagingDeviceInput(inputs.DownData.deviceId))
        {
            idx++;
            if (idx >= buttons.Length) idx = 0;
            SetButtonColor(lastIdx, idx);
            if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("Hover_SFX");
        }
        else if (inputs.AcceptPressed && IsManagingDeviceInput(inputs.AcceptData.deviceId))
        {
            invokeCalledByScript = true;
            buttons[idx].onClick.Invoke();
            invokeCalledByScript = false;
        }
        else if (inputs.DeclinePressed && IsManagingDeviceInput(inputs.DeclineData.deviceId))
        {
            invokeCalledByScript = true;
            PlayButton();
            invokeCalledByScript = false;
        }
    }

    private bool CheckMenuIsOpen()
    {
        if (!CheckStarted())
            return false;

        if (MotorBrawl.Online.OnlineChatUI.IsTypingChat || MotorBrawl.Online.OnlineChatUI.WasClosedThisFrame)
            return menuSet.activeSelf;

        if ((inputs.StartBttnPressed || inputs.EscapeBttnPressed)
            && (playerManaging == null || IsManagingDeviceInput(inputs.StartBttnData.deviceId) || IsManagingDeviceInput(inputs.EscapeBttnData.deviceId)))
        {
            if (inputs.StartBttnPressed)
                playerManaging = inputs.StartBttnData;
            else if (inputs.EscapeBttnPressed)
                playerManaging = inputs.EscapeBttnData;

            if (menuSettings != null && menuSettings.activeSelf)
            {
                invokeCalledByScript = true;
                CloseSettings();
            }
            else
            {
                menuSet.SetActive(!menuSet.activeSelf);
                var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
                bool isOnlineClient = onlineNet != null && onlineNet.IsClientOnly;
                if (menuSet.activeSelf)
                {
                    _openedFrame = Time.frameCount;
                    idx = 0;
                    ResetButtonColors();
                    SetButtonColor(0, idx);
                    UpdateOnlinePauseLabels();
                    if (!isOnlineClient)
                        Time.timeScale = 0.0f;
                    EnableModifiers(false);
                }
                else
                {
                    Time.timeScale = 1.0f;
                    playerManaging = null;
                    EnableModifiers(true);
                }
            }
        }

        return menuSet.activeSelf;
    }

    bool CheckIsInSubMenu()
    {
        return menuSettings != null && menuSettings.activeSelf;
    }

    void EnableModifiers(bool _enabled)
    {
        // F-043: Never re-enable local RandomModifierGet on Online Clients (Host is authoritative)!
        var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
        if (_enabled && onlineNet != null && onlineNet.IsClientOnly)
            return;

        if (playersManager == null) return;
        if (!_enabled)
        {
            for (int i = 0; i < playersManager.numOfPlayers; i++)
            {
                Transform p = playersManager.GetPlayer(i);
                if (p != null)
                {
                    RandomModifierGet rmg = p.GetComponent<RandomModifierGet>();
                    if (rmg != null) rmg.enabled = false;
                }
            }
        }
        else
        {
            StartCoroutine(EnableModifiersCoroutine());
        }
    }

    IEnumerator EnableModifiersCoroutine()
    {
        yield return new WaitForSecondsRealtime(0.3f);
        var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
        if (onlineNet != null && onlineNet.IsClientOnly) yield break;
        if (playersManager == null) yield break;
        for (int i = 0; i < playersManager.numOfPlayers; i++)
        {
            Transform p = playersManager.GetPlayer(i);
            if (p != null)
            {
                RandomModifierGet rmg = p.GetComponent<RandomModifierGet>();
                if (rmg != null) rmg.enabled = true;
            }
        }
    }

    void SetButtonColor(int lastIdx, int currIdx)
    {
        if (buttons == null) return;
        buttons[lastIdx].GetComponent<Image>().color = baseColor;
        buttons[currIdx].GetComponent<Image>().color = hoverColor;
    }

    void ResetButtonColors()
    {
        if (buttons == null) return;
        for (int i = 0; i < buttons.Length; i++)
            buttons[i].GetComponent<Image>().color = baseColor;
    }

    bool CheckStarted()
    {
        if (gameStarted) return true;
        var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
        if (onlineNet != null && onlineNet.IsClientOnly)
        {
            gameStarted = true;
            return true;
        }
        if (playersManager == null) return false;
        Transform p0 = playersManager.GetPlayer(0);
        if (p0 != null)
        {
            PlayerVehicleScript v0 = p0.GetComponent<PlayerVehicleScript>();
            if (v0 != null && v0.raceStarted)
            {
                gameStarted = true;
                return true;
            }
        }
        return false;
    }

    bool IsManagingDeviceInput(int _inputDeviceOrigin)
    {
        if (playerManaging == null) return true;
        return _inputDeviceOrigin == playerManaging.deviceId;
    }

    public void HoverSound()
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.Play_SFX("Hover_SFX");
    }

    public void PlayButton()
    {
        if (_transitioning) return;
        menuSet.SetActive(false);
        EnableModifiers(true);
        idx = 0;
        Time.timeScale = 1.0f;
        playerManaging = null;
        if (AudioManager.Instance != null)
            AudioManager.Instance.Play_SFX("Click_SFX");
    }

    private void UpdateOnlinePauseLabels()
    {
        var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
        if (onlineNet == null || !onlineNet.IsOnlineSessionActive || buttons == null) return;

        Button replayBtn = buttons[(int)InGameButton.REPLAY];
        if (replayBtn == null) return;
        TMPro.TextMeshProUGUI tmp = replayBtn.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
        if (tmp != null)
            tmp.text = onlineNet.IsClientOnly ? "HOST CONTROLS LOBBY" : "RETURN TO LOBBY";
    }

    public void ReplayButton()
    {
        if (_transitioning) return;

        // F-043: Route Online Pause -> Return to Lobby through HostReturnToLobby() so every connected
        // Client follows Host back to the Lobby cleanly without breaking or losing connection!
        var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
        if (onlineNet != null && onlineNet.IsOnlineSessionActive)
        {
            if (onlineNet.IsClientOnly)
            {
                if (AudioManager.Instance != null)
                    AudioManager.Instance.Play_SFX("Hover_SFX");
                return;
            }
            if (onlineNet.IsHost)
            {
                _transitioning = true;
                if (AudioManager.Instance != null)
                    AudioManager.Instance.Play_SFX("Click_SFX");
                if (menuSet != null) menuSet.SetActive(false);
                playerManaging = null;
                Time.timeScale = 1.0f;
                onlineNet.HostReturnToLobby();
                return;
            }
        }

        if (MotorBrawl.Core.CampaignSession.IsActive && MotorBrawl.Campaign.CampaignRuntimeManager.Instance != null)
        {
            _transitioning = true;
            if (menuSet != null) menuSet.SetActive(false);
            Time.timeScale = 1.0f;
            MotorBrawl.Campaign.CampaignRuntimeManager.Instance.RetryCurrentLevel();
            return;
        }

        _transitioning = true;
        if (AudioManager.Instance != null)
            AudioManager.Instance.Play_SFX("Click_SFX");
        EnableModifiers(true);
        Time.timeScale = 1.0f;
        GameObject.FindGameObjectWithTag("SceneManager").GetComponent<LoadSceneManager>().ChangeScene("Current Building Scene");
    }

    public void SettingsButton()
    {
        if (_transitioning) return;
        menuSettings.SetActive(true);
        menuSettings.GetComponent<SettingsMenuScript>().Init(inputs, playerManaging);
        idx = (int)InGameButton.SETTINGS;
        if (AudioManager.Instance != null)
            AudioManager.Instance.Play_SFX("Click_SFX");
    }

    public void ExitButton()
    {
        if (_transitioning) return;
        _transitioning = true;
        MotorBrawl.Core.CampaignSession.ExitCampaign(openCampaignModalNext: false);
        // F-141: Disconnect any active Online session immediately before returning to Menu so LAN beacons
        // stop right away and connected peers get notified cleanly without hanging during transition!
        var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
        if (onlineNet != null && onlineNet.IsOnlineSessionActive)
            onlineNet.Disconnect();
        if (AudioManager.Instance != null)
            AudioManager.Instance.Play_SFX("Click_SFX");
        Time.timeScale = 1.0f;

        try
        {
            ParsecStreamFull streamer = Camera.main != null ? Camera.main.GetComponent<ParsecStreamFull>() : null;
            if (streamer != null)
            {
                streamer.StopParsec();
                PlayerManager[] players = FindObjectsOfType<PlayerManager>();
                for (int i = 0; i < players.Length; i++)
                    Destroy(players[i].gameObject);
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[InGameMenu] Ignored Parsec stop error: {ex.Message}");
        }

        GameObject.FindGameObjectWithTag("SceneManager").GetComponent<LoadSceneManager>().ChangeScene("Menu");
    }

    public void CloseSettings()
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.Play_SFX("Click_SFX", 0.6f);
        ResetButtonColors();
        SetButtonColor(0, idx);
        if (menuSettings != null) menuSettings.SetActive(false);
        invokeCalledByScript = false;
        _openedFrame = Time.frameCount;
    }
}
