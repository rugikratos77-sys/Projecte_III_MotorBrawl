using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class InGameMenu : MonoBehaviour
{
    enum InGameButton { CONTINUE, REPLAY, SETTINGS, EXIT, COUNT };

    [SerializeField] GameObject menuSet, menuSettings;
    [SerializeField] Color baseColor, hoverColor;

    private static InGameMenu _activeInstance;

    public bool IsAnyPauseMenuOpen =>
        (menuSet != null && menuSet.activeInHierarchy)
        || (menuSettings != null && menuSettings.activeInHierarchy);

    public static bool IsPauseOpenStatic => _activeInstance != null && _activeInstance.IsAnyPauseMenuOpen;

    public const int PauseOverlaySortingOrder = 180;
    public const int PauseSettingsSortingOrder = 185;

    GlobalMenuInputs inputs;
    PlayersManager playersManager;
    Button[] buttons;
    int idx = 0;
    bool gameStarted = false;
    InputSystem.KeyData playerManaging = null;
    internal bool invokeCalledByScript = false;
    int _openedFrame = -1;
    bool _transitioning = false;
    bool _pausedTimeScale = false;
    Coroutine _enableModifiersCoroutine;

    void Start()
    {
        _activeInstance = this;
        inputs = GetComponent<GlobalMenuInputs>();
        GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
        if (pmObj != null) playersManager = pmObj.GetComponent<PlayersManager>();

        buttons = new Button[(int)InGameButton.COUNT];
        if (menuSet != null)
        {
            Transform t;
            if ((t = menuSet.transform.Find("Continue Button")) != null) buttons[(int)InGameButton.CONTINUE] = t.GetComponent<Button>();
            if ((t = menuSet.transform.Find("Replay Button")) != null) buttons[(int)InGameButton.REPLAY] = t.GetComponent<Button>();
            if ((t = menuSet.transform.Find("Settings Button")) != null) buttons[(int)InGameButton.SETTINGS] = t.GetComponent<Button>();
            if ((t = menuSet.transform.Find("Exit Button")) != null) buttons[(int)InGameButton.EXIT] = t.GetComponent<Button>();
            EnsureTopOverlaySorting(menuSet, PauseOverlaySortingOrder);
            menuSet.SetActive(false);
        }
        if (menuSettings != null)
            EnsureTopOverlaySorting(menuSettings, PauseSettingsSortingOrder);
    }

    /// <summary>
    /// F-207: Ensures Pause & in-game Settings render strictly above all mode HUDs (SCRAP HUD/Shop/Vote/Results,
    /// Derby, Race, Crown Rush, Overhead tags) and intercept pointer clicks cleanly.
    /// </summary>
    public static void EnsureTopOverlaySorting(GameObject panel, int sortingOrder)
    {
        if (panel == null) return;
        Canvas c = panel.GetComponent<Canvas>();
        if (c == null) c = panel.AddComponent<Canvas>();
        c.overrideSorting = true;
        c.sortingOrder = sortingOrder;
        if (panel.GetComponent<GraphicRaycaster>() == null)
            panel.AddComponent<GraphicRaycaster>();
    }

    private void OnDestroy()
    {
        if (_activeInstance == this)
            _activeInstance = null;
        if (_pausedTimeScale && Time.timeScale == 0.0f)
        {
            Time.timeScale = 1.0f;
            _pausedTimeScale = false;
        }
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
        if (IsCreativeBuildPhaseActive() && (menuSet == null || !menuSet.activeSelf))
            return false;

        if (!CheckStarted())
            return false;

        if (MotorBrawl.Online.OnlineChatUI.IsTypingChat || MotorBrawl.Online.OnlineChatUI.WasClosedThisFrame)
            return menuSet.activeSelf;

        // F-268 (#15): Never open Pause on top of SCRAP Victory/Defeat results screen!
        var scrapMgr = MotorBrawl.Scrap.ScrapGameManager.Instance;
        if (scrapMgr != null && scrapMgr.ResultUI != null && scrapMgr.ResultUI.IsOpen && !menuSet.activeSelf)
            return false;

        // F-268 (#5): If the controller that opened Pause disconnected, release exclusive lock immediately
        // so any remaining player's controller or keyboard Escape can navigate & unpause without soft-locking!
        if (playerManaging != null && playerManaging.deviceId >= 0 && !InputSystem.IsDeviceConnected(playerManaging.deviceId))
            playerManaging = null;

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
            else if (menuSet != null)
            {
                menuSet.SetActive(!menuSet.activeSelf);
                var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
                bool isOnlineActive = onlineNet != null && onlineNet.IsOnlineSessionActive;
                if (menuSet.activeSelf)
                {
                    EnsureTopOverlaySorting(menuSet, PauseOverlaySortingOrder);
                    if (UnityEngine.EventSystems.EventSystem.current != null)
                        UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
                    _openedFrame = Time.frameCount;
                    idx = 0;
                    ResetButtonColors();
                    SetButtonColor(0, idx);
                    UpdateOnlinePauseLabels();
                    inputs.ConsumePressedEdges(1);
                    // Never freeze Time.timeScale during live Online sessions (freezing Host stalls every connected peer).
                    if (!isOnlineActive)
                    {
                        Time.timeScale = 0.0f;
                        _pausedTimeScale = true;
                    }
                    EnableModifiers(false);
                }
                else
                {
                    if (_pausedTimeScale)
                    {
                        Time.timeScale = 1.0f;
                        _pausedTimeScale = false;
                    }
                    playerManaging = null;
                    EnableModifiers(true);
                }
            }
        }

        return menuSet != null && menuSet.activeSelf;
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

        if (_enableModifiersCoroutine != null)
        {
            StopCoroutine(_enableModifiersCoroutine);
            _enableModifiersCoroutine = null;
        }

        if (playersManager == null || playersManager.players == null) return;
        if (!_enabled)
        {
            for (int i = 0; i < playersManager.players.Length; i++)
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
            _enableModifiersCoroutine = StartCoroutine(EnableModifiersCoroutine());
        }
    }

    IEnumerator EnableModifiersCoroutine()
    {
        yield return new WaitForSecondsRealtime(0.3f);
        _enableModifiersCoroutine = null;
        var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
        if (onlineNet != null && onlineNet.IsClientOnly) yield break;
        if (playersManager == null || playersManager.players == null) yield break;
        for (int i = 0; i < playersManager.players.Length; i++)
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
        if (lastIdx >= 0 && lastIdx < buttons.Length && buttons[lastIdx] != null)
        {
            Image lastImg = buttons[lastIdx].GetComponent<Image>();
            if (lastImg != null) lastImg.color = baseColor;
        }
        if (currIdx >= 0 && currIdx < buttons.Length && buttons[currIdx] != null)
        {
            Image currImg = buttons[currIdx].GetComponent<Image>();
            if (currImg != null) currImg.color = hoverColor;
        }
    }

    void ResetButtonColors()
    {
        if (buttons == null) return;
        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i] == null) continue;
            Image img = buttons[i].GetComponent<Image>();
            if (img != null) img.color = baseColor;
        }
    }

    private static bool IsCreativeBuildPhaseActive()
    {
        return (MotorBrawl.Derby.CreativeArenaController.Instance != null
                && MotorBrawl.Derby.CreativeArenaController.Instance.IsBuildPhaseActive)
            || (MotorBrawl.Race.CreativeRaceController.Instance != null
                && MotorBrawl.Race.CreativeRaceController.Instance.IsBuildPhaseActive);
    }

    bool CheckStarted()
    {
        // F-269 (#14): Never open Pause during Creative Arena / Creative Circuit Build Phase
        // (Start toggles builder Ready; prevents Online Client Pause overlay over the builder!).
        if (IsCreativeBuildPhaseActive()) return false;
        if (gameStarted) return true;
        var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
        if (onlineNet != null && onlineNet.IsClientOnly)
        {
            gameStarted = true;
            return true;
        }
        if (playersManager == null || playersManager.players == null) return false;
        for (int i = 0; i < playersManager.players.Length; i++)
        {
            Transform p = playersManager.GetPlayer(i);
            if (p == null || !p.gameObject.activeInHierarchy) continue;
            PlayerVehicleScript v = p.GetComponent<PlayerVehicleScript>();
            if (v != null && v.raceStarted)
            {
                gameStarted = true;
                return true;
            }
        }
        return false;
    }

    bool IsManagingDeviceInput(int _inputDeviceOrigin)
    {
        if (playerManaging == null || playerManaging.deviceId < 0) return true;
        if (!InputSystem.IsDeviceConnected(playerManaging.deviceId))
        {
            playerManaging = null;
            return true;
        }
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
        if (menuSet != null) menuSet.SetActive(false);
        EnableModifiers(true);
        idx = 0;
        Time.timeScale = 1.0f;
        _pausedTimeScale = false;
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
        MotorBrawl.Core.TournamentSession.EndTournament();
        if (AudioManager.Instance != null)
            AudioManager.Instance.Play_SFX("Click_SFX");
        EnableModifiers(true);
        Time.timeScale = 1.0f;
        _pausedTimeScale = false;
        LoadSceneSafe("Current Building Scene");
    }

    public void SettingsButton()
    {
        if (_transitioning || menuSettings == null) return;
        menuSettings.SetActive(true);
        EnsureTopOverlaySorting(menuSettings, PauseSettingsSortingOrder);
        SettingsMenuScript sms = menuSettings.GetComponent<SettingsMenuScript>();
        if (sms != null) sms.Init(inputs, playerManaging);
        idx = (int)InGameButton.SETTINGS;
        if (AudioManager.Instance != null)
            AudioManager.Instance.Play_SFX("Click_SFX");
    }

    public void ExitButton()
    {
        if (_transitioning) return;
        _transitioning = true;
        MotorBrawl.Core.CampaignSession.ExitCampaign(openCampaignModalNext: false);
        MotorBrawl.Core.TournamentSession.EndTournament();
        PlayerInputs.ClearSavedLocalBindings();
        // F-141: Disconnect any active Online session immediately before returning to Menu so LAN beacons
        // stop right away and connected peers get notified cleanly without hanging during transition!
        var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
        if (onlineNet != null && onlineNet.IsOnlineSessionActive)
            onlineNet.Disconnect();
        if (AudioManager.Instance != null)
            AudioManager.Instance.Play_SFX("Click_SFX");
        Time.timeScale = 1.0f;
        _pausedTimeScale = false;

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

        LoadSceneSafe("Menu");
    }

    private static void LoadSceneSafe(string sceneName)
    {
        GameObject smObj = GameObject.FindGameObjectWithTag("SceneManager");
        LoadSceneManager lsm = smObj != null ? smObj.GetComponent<LoadSceneManager>() : null;
        if (lsm != null) lsm.ChangeScene(sceneName);
        else UnityEngine.SceneManagement.SceneManager.LoadScene(sceneName);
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
