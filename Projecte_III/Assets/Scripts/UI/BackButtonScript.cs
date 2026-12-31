using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Lobby Return-to-Menu controller.
/// Clicking the Back button immediately returns to the Main Menu (no awkward 2-second hold required).
/// Also supports pressing Escape or Gamepad B/Circle (when no Lobby modal is open) to return cleanly.
/// </summary>
public class BackButtonScript : MonoBehaviour
{
    [SerializeField] float waitTime = 2;
    [SerializeField] PressedButton bttn;
    [SerializeField] Image bg;
    [SerializeField] bool backToMenu;

    private bool _returning;
    private float _sceneEnteredTime;
    private Image _bttnImage;

    void Start()
    {
        _sceneEnteredTime = Time.unscaledTime;
        if (bttn == null)
            bttn = GetComponentInChildren<PressedButton>(true);

        if (bttn != null)
        {
            _bttnImage = bttn.GetComponent<Image>();
            bttn.onClick.AddListener(TriggerReturnToMenu);
        }

        if (bg != null)
            bg.fillAmount = 0f;
    }

    private void OnDestroy()
    {
        if (bttn != null)
            bttn.onClick.RemoveListener(TriggerReturnToMenu);
    }

    void Update()
    {
        if (_returning || !backToMenu)
            return;

        // Don't react during the brief grace period after entering the lobby
        if (Time.unscaledTime - _sceneEnteredTime < 0.35f)
            return;

        // If a lobby overlay modal (Hats Gallery or Online Server Browser) is open — or was just closed on this exact frame —
        // let Esc / B close that modal instead of bouncing out of the lobby!
        if (MotorBrawl.Cosmetics.HatPickerLobbyUI.IsAnyGalleryOpen
            || MotorBrawl.Online.OnlineMenuUI.IsAnyModalOpen
            || MotorBrawl.Engagement.ProgressionHubUI.IsAnyModalOpen
            || MotorBrawl.Online.OnlineChatUI.IsTypingChat
            || MotorBrawl.Online.OnlineChatUI.WasClosedThisFrame
            || MotorBrawl.HotPotato.MainMenuModeSelectorUI.IsLobbyModePanelFocused
            || MotorBrawl.HotPotato.MainMenuModeSelectorUI.LastLobbyModeClosedFrame >= Time.frameCount - 1
            || MotorBrawl.Cosmetics.HatPickerLobbyUI.LastGalleryClosedFrame >= Time.frameCount - 1
            || MotorBrawl.Online.OnlineMenuUI.LastModalClosedFrame >= Time.frameCount - 1
            || MotorBrawl.Engagement.ProgressionHubUI.LastModalClosedFrame >= Time.frameCount - 1)
        {
            return;
        }

        // Single clean Escape or Gamepad B / Circle press returns to Main Menu
        bool escPressed = Input.GetKeyDown(KeyCode.Escape);
        bool gamepadBackPressed = false;
        var gamepads = Gamepad.all;
        for (int i = 0; i < gamepads.Count; i++)
        {
            if (gamepads[i] != null && gamepads[i].buttonEast.wasPressedThisFrame)
            {
                gamepadBackPressed = true;
                break;
            }
        }

        if (escPressed || gamepadBackPressed)
        {
            TriggerReturnToMenu();
        }
    }

    public void TriggerReturnToMenu()
    {
        if (_returning || !backToMenu)
            return;

        _returning = true;
        if (_bttnImage != null)
            _bttnImage.color = new Color(0.25f, 0.85f, 0.45f, 1f);
        if (AudioManager.Instance != null)
            AudioManager.Instance.Play_SFX("Click_SFX", 0.7f);

        GoBack();
    }

    void GoBack()
    {
        Time.timeScale = 1.0f;

        try
        {
            GameObject gameManager = GameObject.FindGameObjectWithTag("GameManager");
            if (gameManager != null)
            {
                GameManager gm = gameManager.GetComponent<GameManager>();
                if (gm != null) gm.StopParsec();
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[BackButtonScript] Ignored Parsec stop error: {ex.Message}");
        }

        PlayerManager[] players = FindObjectsOfType<PlayerManager>();
        for (int i = 0; i < players.Length; i++)
        {
            if (players[i] != null) Destroy(players[i].gameObject);
        }

        if (MotorBrawl.Online.OnlineMultiplayerManager.Instance != null
            && MotorBrawl.Online.OnlineMultiplayerManager.Instance.IsOnlineSessionActive)
        {
            MotorBrawl.Online.OnlineMultiplayerManager.Instance.Disconnect();
        }

        GameObject sceneMgrObj = GameObject.FindGameObjectWithTag("SceneManager");
        LoadSceneManager lsm = sceneMgrObj != null ? sceneMgrObj.GetComponent<LoadSceneManager>() : null;
        if (lsm != null)
        {
            lsm.ChangeScene("Menu");
        }
        else
        {
            SceneManager.LoadScene("Menu");
        }
    }
}
