using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Lobby Return-to-Menu controller (F-266 hardened for Gamepad + Local Multiplayer):
/// - Clicking the Back button immediately returns to the Main Menu.
/// - Gamepad Start NEVER triggers Return-to-Menu (guarded against EventSystem focus & legacy Escape bridging).
/// - Pressing B/Circle on a joined controller first Un-Readies that player (if Ready), then drops P2-P4
///   out of their bay cleanly without kicking the entire party; P1 (not Ready) or an empty lobby returns to Menu.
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
    private bool _waitEastReleaseOnEntry;

    void Start()
    {
        _sceneEnteredTime = Time.unscaledTime;
        if (bttn == null)
            bttn = GetComponentInChildren<PressedButton>(true);

        if (bttn != null)
        {
            _bttnImage = bttn.GetComponent<Image>();
            // F-266: Disable UI navigation so EventSystem can NEVER focus BackButton and click it on gamepad presses!
            Navigation nav = bttn.navigation;
            nav.mode = Navigation.Mode.None;
            bttn.navigation = nav;
            bttn.onClick.AddListener(TriggerReturnToMenu);
        }

        if (bg != null)
            bg.fillAmount = 0f;

        // Require any B/Circle held during scene entry to be released first
        var pads = Gamepad.all;
        for (int i = 0; i < pads.Count; i++)
        {
            if (pads[i] != null && pads[i].buttonEast.isPressed)
            {
                _waitEastReleaseOnEntry = true;
                break;
            }
        }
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

        if (DoneButtonManager.IsLaunchingMatchStatic)
            return;

        // Keep Back button unselected in EventSystem so gamepad buttons can never submit it accidentally
        if (EventSystem.current != null && bttn != null && EventSystem.current.currentSelectedGameObject == bttn.gameObject)
            EventSystem.current.SetSelectedGameObject(null);

        if (_waitEastReleaseOnEntry)
        {
            bool stillHeld = false;
            var padsCheck = Gamepad.all;
            for (int i = 0; i < padsCheck.Count; i++)
            {
                if (padsCheck[i] != null && padsCheck[i].buttonEast.isPressed)
                {
                    stillHeld = true;
                    break;
                }
            }
            if (!stillHeld) _waitEastReleaseOnEntry = false;
            return;
        }

        // Don't react during the brief grace period after entering the lobby
        if (Time.unscaledTime - _sceneEnteredTime < 0.45f)
            return;

        // If a lobby overlay modal, mode bar, un-ready, or bay dropout consumed Back this frame -> yield cleanly!
        if (MotorBrawl.Cosmetics.HatPickerLobbyUI.IsAnyGalleryOpen
            || MotorBrawl.Online.OnlineMenuUI.IsAnyModalOpen
            || MotorBrawl.Engagement.ProgressionHubUI.IsAnyModalOpen
            || MotorBrawl.Online.OnlineChatUI.IsTypingChat
            || MotorBrawl.Online.OnlineChatUI.WasClosedThisFrame
            || MotorBrawl.HotPotato.MainMenuModeSelectorUI.IsLobbyModePanelFocused
            || MotorBrawl.HotPotato.MainMenuModeSelectorUI.LastLobbyModeClosedFrame >= Time.frameCount - 1
            || MotorBrawl.Cosmetics.HatPickerLobbyUI.LastGalleryClosedFrame >= Time.frameCount - 1
            || MotorBrawl.Online.OnlineMenuUI.LastModalClosedFrame >= Time.frameCount - 1
            || MotorBrawl.Engagement.ProgressionHubUI.LastModalClosedFrame >= Time.frameCount - 1
            || DoneButtonScript.LastUnreadyConsumedFrame >= Time.frameCount - 1
            || InactiveScreensManager.LastDropoutConsumedFrame >= Time.frameCount - 1)
        {
            return;
        }

        // F-266: Hard guard — if ANY gamepad is pressing Start, NEVER interpret it as Back (guards macOS/Steam
        // Menu->Escape bridging and prevents Start from EVER kicking players back to Main Menu!).
        var gamepads = Gamepad.all;
        for (int i = 0; i < gamepads.Count; i++)
        {
            var gp = gamepads[i];
            if (gp != null && (gp.startButton.isPressed || gp.startButton.wasPressedThisFrame))
                return;
        }

        // Physical Keyboard Escape ONLY (never legacy Input.GetKeyDown(KeyCode.Escape) which can mirror gamepad Menu!)
        var kb = Keyboard.current;
        bool escPressed = kb != null && kb.escapeKey.wasPressedThisFrame;
        if (escPressed)
        {
            if (TryUnreadyOrDropOutKeyboardPlayer())
                return;
            TriggerReturnToMenu();
            return;
        }

        // Per-controller Gamepad B / Circle handling for Local Multiplayer
        for (int i = 0; i < gamepads.Count; i++)
        {
            var gp = gamepads[i];
            if (gp == null || !gp.buttonEast.wasPressedThisFrame) continue;

            if (HandleGamepadBackPress(gp.deviceId))
                return;
        }
    }

    private bool TryUnreadyOrDropOutKeyboardPlayer()
    {
        PlayersManager pm = FindActivePlayersManager();
        DoneButtonManager doneMgr = FindObjectOfType<DoneButtonManager>();
        InactiveScreensManager inactiveMgr = FindObjectOfType<InactiveScreensManager>();
        if (pm == null || pm.players == null) return false;

        for (int s = 0; s < pm.players.Length; s++)
        {
            Transform p = pm.GetPlayer(s);
            PlayerInputs pi = p != null ? p.GetComponent<PlayerInputs>() : null;
            if (pi == null || !pi.Inited() || !pi.UsesKeyboard()) continue;

            DoneButtonScript btn = doneMgr != null ? doneMgr.GetButton(s) : null;
            if (btn != null && btn.isActive && btn.isReady)
            {
                btn.SetReadyState(false);
                if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("Click_SFX", 0.7f);
                return true;
            }
            if (s > 0 && inactiveMgr != null)
            {
                inactiveMgr.DropOutSlot(s);
                return true;
            }
        }
        return false;
    }

    private bool HandleGamepadBackPress(int deviceId)
    {
        PlayersManager pm = FindActivePlayersManager();
        DoneButtonManager doneMgr = FindObjectOfType<DoneButtonManager>();
        InactiveScreensManager inactiveMgr = FindObjectOfType<InactiveScreensManager>();

        int ownerSlot = -1;
        int totalJoined = 0;
        if (pm != null && pm.players != null)
        {
            for (int s = 0; s < pm.players.Length; s++)
            {
                Transform p = pm.GetPlayer(s);
                PlayerInputs pi = p != null ? p.GetComponent<PlayerInputs>() : null;
                if (pi != null && pi.Inited())
                {
                    totalJoined++;
                    if (pi.MainDeviceId == deviceId)
                        ownerSlot = s;
                }
            }
        }

        if (ownerSlot >= 0)
        {
            // 1. If this controller's player is Ready -> un-ready cleanly instead of leaving Lobby!
            DoneButtonScript btn = doneMgr != null ? doneMgr.GetButton(ownerSlot) : null;
            if (btn != null && btn.isActive && btn.isReady)
            {
                btn.SetReadyState(false);
                if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("Click_SFX", 0.7f);
                return true;
            }

            // 2. If P2/P3/P4 (not ready) presses B -> drop out of their bay cleanly without kicking P1!
            if (ownerSlot > 0 && inactiveMgr != null)
            {
                inactiveMgr.DropOutSlot(ownerSlot);
                return true;
            }

            // 3. P1 (not ready) -> return cleanly to Main Menu
            TriggerReturnToMenu();
            return true;
        }

        // Unjoined controller: only return to Main Menu if NO players are currently joined in the Lobby
        if (totalJoined == 0)
        {
            TriggerReturnToMenu();
            return true;
        }
        return false;
    }

    private static PlayersManager FindActivePlayersManager()
    {
        GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
        return pmObj != null ? pmObj.GetComponent<PlayersManager>() : null;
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
        // F-266: Clear saved local player controller prefs when leaving Lobby for Main Menu so next visit starts clean!
        PlayerInputs.ClearSavedLocalBindings();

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
