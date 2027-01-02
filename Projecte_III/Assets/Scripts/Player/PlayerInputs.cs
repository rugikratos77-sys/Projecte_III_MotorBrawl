using ParsecUnity;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class PlayerInputs : MonoBehaviour
{
    PlayersManager playersManagers;
    PlayerVehicleScript player;
    //PlayersManager.GameModes gameMode = PlayersManager.GameModes.MONO;
    InputSystem inputSystem;
    InputSystem.ControlData[] controlData = new InputSystem.ControlData[1];
    int playerId;
    string playerInputPath = "PlayerInputData";
    bool inputPathChecked = false;

    bool generalInputsEnabled = true, menuInputsEnabled = true;
    private const float LobbyStickDeadzone = 0.58f;
    private static int _lobbyEntrySceneHandle = -1;
    private static readonly HashSet<int> _lobbyEntryHeldDeviceIds = new HashSet<int>();

    int itCount = 0;
    int _cachedSceneHandle = -1;
    bool _inLobbyScene = false;

    // Keys
    float
        forward, backward, right, left, drift;
    bool
        start, escape, shootForward, shootBackward, shootLeft, shootRight;
    bool
        mUp, mDown, mRight, mLeft, mAccept, mDecline;

    // Axis
    Vector2
        chooseItem;

    public ParsecPlayer parsecP;

    public struct ParsecPlayer
    {
        public bool forward;
        public bool backward;
        public bool left;
        public bool right;
        public bool drift;
        public bool leftArrow;
        public bool rightArrow;
        public bool upArrow;
        public bool downArrow;
    };

    public InputSystem.ControlData[] ControlData { get { return controlData; } }


    public float ForwardFloat { get { return forward; } }
    public float BackwardFloat { get { return backward; } }
    public float RightFloat { get { return forward + backward; } }
    public float LeftFloat { get { return forward + backward; } }
    public float SteerLeftStrength { get { return Mathf.Clamp01(left); } }
    public float SteerRightStrength { get { return Mathf.Clamp01(right); } }
    public float DriftFloat { get { return drift; } }
    public int PlayerId => playerId;
    public int MainDeviceId => (controlData != null && controlData.Length > 0 && controlData[0] != null) ? controlData[0].mainDeviceId : -1;

    public static void ClearSavedLocalBindings()
    {
        for (int i = 0; i < 4; i++)
            PlayerPrefs.SetInt("PlayerInputData" + i, -1);
        PlayerPrefs.Save();
    }

    private static bool IsAnyLobbyOverlayBlockingJoin()
    {
        return MotorBrawl.Cosmetics.HatPickerLobbyUI.IsAnyGalleryOpen
            || MotorBrawl.Online.OnlineMenuUI.IsAnyModalOpen
            || MotorBrawl.Engagement.ProgressionHubUI.IsAnyModalOpen
            || MotorBrawl.HotPotato.MainMenuModeSelectorUI.IsLobbyModePanelFocused
            || MotorBrawl.Online.OnlineChatUI.IsTypingChat
            || MotorBrawl.Online.OnlineChatUI.WasClosedThisFrame
            || MotorBrawl.Cosmetics.HatPickerLobbyUI.LastGalleryClosedFrame >= Time.frameCount - 1
            || MotorBrawl.Online.OnlineMenuUI.LastModalClosedFrame >= Time.frameCount - 1
            || MotorBrawl.Engagement.ProgressionHubUI.LastModalClosedFrame >= Time.frameCount - 1
            || MotorBrawl.HotPotato.MainMenuModeSelectorUI.LastLobbyModeClosedFrame >= Time.frameCount - 1
            || DoneButtonManager.IsLaunchingMatchStatic;
    }

    private static void SyncLobbyEntryHeldDevices(Scene activeScene)
    {
        if (activeScene.handle != _lobbyEntrySceneHandle)
        {
            _lobbyEntrySceneHandle = activeScene.handle;
            _lobbyEntryHeldDeviceIds.Clear();
            var pads = UnityEngine.InputSystem.Gamepad.all;
            for (int i = 0; i < pads.Count; i++)
            {
                var gp = pads[i];
                if (gp != null && InputSystem.IsIntentionalGamepadJoinPressed(gp))
                    _lobbyEntryHeldDeviceIds.Add(gp.deviceId);
            }
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && InputSystem.IsIntentionalKeyboardJoinKeyPressed(kb))
                _lobbyEntryHeldDeviceIds.Add(kb.deviceId);
            return;
        }

        if (_lobbyEntryHeldDeviceIds.Count == 0) return;

        var padsNow = UnityEngine.InputSystem.Gamepad.all;
        for (int i = 0; i < padsNow.Count; i++)
        {
            var gp = padsNow[i];
            if (gp != null && _lobbyEntryHeldDeviceIds.Contains(gp.deviceId) && !InputSystem.IsIntentionalGamepadJoinPressed(gp))
                _lobbyEntryHeldDeviceIds.Remove(gp.deviceId);
        }
        var kbNow = UnityEngine.InputSystem.Keyboard.current;
        if (kbNow != null && _lobbyEntryHeldDeviceIds.Contains(kbNow.deviceId) && !InputSystem.IsIntentionalKeyboardJoinKeyPressed(kbNow))
            _lobbyEntryHeldDeviceIds.Remove(kbNow.deviceId);
    }

    public bool Forward { get { return forward > InputSystem.INPUT_THRESHOLD; } }
    public bool Backward { get { return backward > InputSystem.INPUT_THRESHOLD; } }
    public bool Right { get { return right > InputSystem.INPUT_THRESHOLD; } }
    public bool Left { get { return left > InputSystem.INPUT_THRESHOLD; } }
    public bool Start { get { return start; } }
    public bool Escape { get { return escape; } }
    public bool Drift { get { return drift > InputSystem.INPUT_THRESHOLD; } }
    public bool MenuUp { get { return mUp; } }
    public bool MenuDown { get { return mDown; } }
    public bool MenuRight { get { return mRight; } }
    public bool MenuLeft { get { return mLeft; } }
    public bool MenuAccept { get { return mAccept; } }
    public bool MenuDecline { get { return mDecline; } }
    public bool ShootForward { get { return shootForward; } }
    public bool ShootBackwards { get { return shootBackward; } }
    public bool ShootLeft { get { return shootLeft; } }
    public bool ShootRight { get { return shootRight; } }
    public bool ShootAny { get { return shootForward || shootBackward || shootLeft || shootRight; } }

    public Vector2 ChooseItem { get { return chooseItem; } }


    // Start is called before the first frame update
    void Awake()
    {
        PlayerData pd = GetComponentInParent<PlayerData>();
        playerId = pd != null ? pd.id : 1;
        if (transform.parent != null)
            playersManagers = transform.parent.GetComponentInParent<PlayersManager>();
        GameObject inputObj = GameObject.FindGameObjectWithTag("InputSystem");
        if (inputObj != null)
            inputSystem = inputObj.GetComponent<InputSystem>();
        controlData[0] = null;
        playerInputPath = playerInputPath + playerId.ToString();
        UnityEngine.InputSystem.InputSystem.onDeviceChange += OnInputDeviceChanged;
    }

    void OnDestroy()
    {
        UnityEngine.InputSystem.InputSystem.onDeviceChange -= OnInputDeviceChanged;
    }

    private void OnInputDeviceChanged(UnityEngine.InputSystem.InputDevice device, UnityEngine.InputSystem.InputDeviceChange change)
    {
        // F-268 (#3): Keep MONO mode live-synced when controllers reconnect mid-match
        if (playersManagers != null && playersManagers.gameMode == PlayersManager.GameModes.MONO && inputSystem != null
            && (change == UnityEngine.InputSystem.InputDeviceChange.Added
                || change == UnityEngine.InputSystem.InputDeviceChange.Reconnected
                || change == UnityEngine.InputSystem.InputDeviceChange.Removed))
        {
            controlData = inputSystem.GetAllControllersData();
        }
    }

    private bool TryRebindDisconnectedGamepadMidMatch()
    {
        if (controlData == null || controlData.Length == 0 || controlData[0] == null) return false;
        if (controlData[0].deviceType != InputSystem.DeviceTypes.CONTROLLER) return false;

        int deadId = controlData[0].mainDeviceId;
        var pads = UnityEngine.InputSystem.Gamepad.all;
        for (int p = 0; p < pads.Count; p++)
        {
            var gp = pads[p];
            if (gp == null || gp.deviceId == deadId) continue;

            // Check whether any other active player currently owns this gamepad
            bool ownedByOther = false;
            if (playersManagers != null && playersManagers.players != null)
            {
                for (int s = 0; s < playersManagers.players.Length; s++)
                {
                    Transform otherT = playersManagers.GetPlayer(s);
                    if (otherT == null || otherT == transform) continue;
                    PlayerInputs otherPi = otherT.GetComponent<PlayerInputs>();
                    if (otherPi != null && otherPi.Inited() && otherPi.MainDeviceId == gp.deviceId)
                    {
                        ownedByOther = true;
                        break;
                    }
                }
            }
            if (ownedByOther) continue;

            inputSystem?.ReleaseController(deadId);
            controlData[0].InitFromDeviceId(gp.deviceId, InputSystem.DeviceTypes.CONTROLLER, -1);
            PlayerPrefs.SetInt(playerInputPath, gp.deviceId);
            Debug.Log($"[PlayerInputs] F-268: Rebound disconnected P{playerId + 1} to reconnected gamepad deviceId={gp.deviceId}");
            return true;
        }
        return false;
    }


    // Update is called once per frame
    void Update()
    {
        if (inputSystem == null)
        {
            GameObject inputObj = GameObject.FindGameObjectWithTag("InputSystem");
            if (inputObj != null)
                inputSystem = inputObj.GetComponent<InputSystem>();
            if (inputSystem == null)
                return;
        }
        if (playersManagers == null && transform.parent != null)
            playersManagers = transform.parent.GetComponentInParent<PlayersManager>();
        if (playersManagers == null)
            return;

        switch (playersManagers.gameMode)
        {
            case PlayersManager.GameModes.MONO:
                if (controlData == null || controlData.Length == 0 || controlData[0] == null)
                    controlData = inputSystem.GetAllControllersData();
                else
                {
                    UpdateInputs();
                }

                break;

            case PlayersManager.GameModes.MULTI_LOCAL:
                if (controlData == null || controlData.Length == 0)
                    controlData = new InputSystem.ControlData[1];
                if (controlData[0] == null)
                {
                    // Only bind/join new local players while in the car-selection lobby (Current Building Scene).
                    // Unjoined CPU slots must NEVER steal an active controller mid-race or write duplicate PlayerPrefs.
                    if (player == null)
                        player = GetComponent<PlayerVehicleScript>();
                    if (player != null && player.iaEnabled)
                        break;

                    Scene activeScene = SceneManager.GetActiveScene();
                    if (activeScene.handle != _cachedSceneHandle)
                    {
                        _cachedSceneHandle = activeScene.handle;
                        _inLobbyScene = !string.IsNullOrEmpty(activeScene.name) && activeScene.name.Contains("Building Scene");
                    }
                    if (!_inLobbyScene)
                        break;

                    SyncLobbyEntryHeldDevices(activeScene);

                    // F-266: Never let live button presses join an empty Lobby bay underneath an open modal
                    // or while the Lobby top Mode bar is focused!
                    bool overlayBlockingJoin = IsAnyLobbyOverlayBlockingJoin();

                    // F-268 (#12): Restore this bay's own saved controller binding BEFORE checking sequential
                    // previous bays so returning to Lobby after a non-contiguous match (e.g. P1 + P3) restores
                    // P3 straight back into Bay 3 instead of dropping them or moving them into Bay 2!
                    if (!inputPathChecked)
                    {
                        inputPathChecked = true;
                        int savedDeviceId = PlayerPrefs.GetInt(playerInputPath, -1);
                        if (savedDeviceId >= 0)
                        {
                            // Earlier slots (lower playerId) always take priority on stale duplicate PlayerPrefs
                            // regardless of Unity Update() execution order across sibling PlayerInputs!
                            bool claimedByEarlierSlotPref = false;
                            for (int j = 0; j < playerId; j++)
                            {
                                if (PlayerPrefs.GetInt("PlayerInputData" + j, -1) == savedDeviceId)
                                {
                                    claimedByEarlierSlotPref = true;
                                    break;
                                }
                            }
                            if (claimedByEarlierSlotPref)
                            {
                                PlayerPrefs.SetInt(playerInputPath, -1);
                                return;
                            }

                            controlData[0] = inputSystem.GetControllerData(savedDeviceId);
                            if (controlData[0] == null)
                            {
                                // Clear stale/duplicate binding so another player's device is never reused
                                PlayerPrefs.SetInt(playerInputPath, -1);
                            }
                            return;
                        }
                    }

                    if (!overlayBlockingJoin)
                    {
                        bool earlierBaysReady = true;
                        for (int i = 0; i < playerId; i++)
                        {
                            Transform prevPlayer = playersManagers.GetPlayer(i);
                            PlayerInputs prevInputs = prevPlayer != null ? prevPlayer.GetComponent<PlayerInputs>() : null;
                            if (prevInputs == null || !prevInputs.Inited())
                            {
                                earlierBaysReady = false;
                                break;
                            }
                        }

                        if (earlierBaysReady)
                        {
                            InputSystem.ControlData candidate = inputSystem.GetActiveControllerData(allowMouseJoin: false);
                            if (candidate != null)
                            {
                                if (_lobbyEntryHeldDeviceIds.Contains(candidate.mainDeviceId))
                                {
                                    inputSystem.ReleaseController(candidate.mainDeviceId);
                                }
                                else
                                {
                                    controlData[0] = candidate;
                                    PlayerPrefs.SetInt(playerInputPath, controlData[0].mainDeviceId);
                                }
                            }
                        }
                    }

                    if (itCount >= playerId)
                    {
                        GameObject gameManagerGO = GameObject.FindGameObjectWithTag("GameManager");
                        if (gameManagerGO != null)
                        {
                            GameManager gm = gameManagerGO.GetComponent<GameManager>();
                            if (gm != null && gm.RoomCreated)
                            {
                                itCount = 0;
                                this.enabled = false;
                            }
                        }
                    }
                    else itCount++;
                }
                else
                {
                    // F-266: If a bound local Gamepad physically disconnects in the Lobby, cleanly free its bay
                    // so the remaining players are never soft-locked waiting for a missing controller!
                    Scene activeScene = SceneManager.GetActiveScene();
                    if (activeScene.handle != _cachedSceneHandle)
                    {
                        _cachedSceneHandle = activeScene.handle;
                        _inLobbyScene = !string.IsNullOrEmpty(activeScene.name) && activeScene.name.Contains("Building Scene");
                    }
                    if (_inLobbyScene && controlData[0].deviceType == InputSystem.DeviceTypes.CONTROLLER
                        && !InputSystem.IsDeviceConnected(controlData[0].mainDeviceId))
                    {
                        InactiveScreensManager ism = FindObjectOfType<InactiveScreensManager>();
                        if (ism != null)
                            ism.DropOutSlot(playerId);
                        else
                            ResetControlData();
                        break;
                    }
                    // F-268 (#3): Mid-match reconnect recovery — if this player's gamepad disconnected and
                    // reconnected with a new deviceId, automatically rebind it so their car stays drivable!
                    if (!_inLobbyScene && controlData[0].deviceType == InputSystem.DeviceTypes.CONTROLLER
                        && !InputSystem.IsDeviceConnected(controlData[0].mainDeviceId))
                    {
                        TryRebindDisconnectedGamepadMidMatch();
                    }
                    UpdateInputs();
                }

                break;

            default:
                break;
        }
    }

    void UpdateInputs()
    {
        if (MotorBrawl.Online.OnlineChatUI.IsTypingChat)
        {
            forward = backward = right = left = drift = 0f;
            start = escape = shootForward = shootBackward = shootLeft = shootRight = false;
            mUp = mDown = mRight = mLeft = mAccept = mDecline = false;
            return;
        }

        /// General Inputs
        if (generalInputsEnabled)
        {
            // Keys
            forward = inputSystem.GetKeyFloat(InputSystem.KeyCodes.FORWARD, controlData);
            backward = inputSystem.GetKeyFloat(InputSystem.KeyCodes.BACKWARD, controlData);
            right = inputSystem.GetKeyFloat(InputSystem.KeyCodes.RIGHT, controlData);
            left = inputSystem.GetKeyFloat(InputSystem.KeyCodes.LEFT, controlData);
            start = inputSystem.GetKeyData(InputSystem.KeyCodes.START, controlData).pressed;
            escape = inputSystem.GetKeyData(InputSystem.KeyCodes.ESCAPE, controlData).pressed;
            drift = inputSystem.GetKeyFloat(InputSystem.KeyCodes.DRIFT, controlData);

            shootForward = inputSystem.GetKeyData(InputSystem.KeyCodes.SHOOT_FORWARD, controlData).pressed;
            shootBackward = inputSystem.GetKeyData(InputSystem.KeyCodes.SHOOT_BACKWARD, controlData).pressed;
            shootLeft = inputSystem.GetKeyData(InputSystem.KeyCodes.SHOOT_LEFT, controlData).pressed;
            shootRight = inputSystem.GetKeyData(InputSystem.KeyCodes.SHOOT_RIGHT, controlData).pressed;

            // Axis
            //chooseItem = inputSystem.GetAxis(InputSystem.AxisCodes.CHOOSE_ITEM, controlData);
        }

        /// Menu Inputs
        if (menuInputsEnabled)
        {
            // F-266: Poll each player's own bound device(s) cleanly with a firm 0.58 stick deadzone so
            // mild analog stick drift NEVER triggers phantom Lobby jumps, AND Keyboard players get
            // Arrow keys + WASD + Enter/Space seamlessly across up to 4 independent local players!
            mUp = mDown = mRight = mLeft = mAccept = mDecline = false;
            bool polledDirect = false;
            if (controlData != null)
            {
                for (int idx = 0; idx < controlData.Length; idx++)
                {
                    var cd = controlData[idx];
                    if (cd == null) continue;
                    if (cd.deviceType == InputSystem.DeviceTypes.CONTROLLER)
                    {
                        var gp = InputSystem.FindGamepadByDeviceId(cd.mainDeviceId);
                        if (gp != null)
                        {
                            polledDirect = true;
                            Vector2 ls = gp.leftStick.ReadValue();
                            if (gp.dpad.up.isPressed || ls.y > LobbyStickDeadzone) mUp = true;
                            if (gp.dpad.down.isPressed || ls.y < -LobbyStickDeadzone) mDown = true;
                            if (gp.dpad.right.isPressed || ls.x > LobbyStickDeadzone) mRight = true;
                            if (gp.dpad.left.isPressed || ls.x < -LobbyStickDeadzone) mLeft = true;
                            if (gp.buttonSouth.isPressed) mAccept = true;
                            if (gp.buttonEast.isPressed) mDecline = true;
                            if (generalInputsEnabled && gp.startButton.isPressed) start = true;
                        }
                    }
                    else if (cd.deviceType == InputSystem.DeviceTypes.KEYBOARD)
                    {
                        var kb = UnityEngine.InputSystem.Keyboard.current;
                        if (kb != null && kb.deviceId == cd.mainDeviceId)
                        {
                            polledDirect = true;
                            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) mUp = true;
                            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) mDown = true;
                            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) mRight = true;
                            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) mLeft = true;
                            if (kb.enterKey.isPressed || kb.numpadEnterKey.isPressed || kb.spaceKey.isPressed) mAccept = true;
                            if (kb.escapeKey.isPressed || kb.backspaceKey.isPressed) mDecline = true;
                        }
                    }
                }
            }

            if (!polledDirect)
            {
                mUp = inputSystem.GetKeyData(InputSystem.KeyCodes.MENU_UP, controlData).pressed;
                mDown = inputSystem.GetKeyData(InputSystem.KeyCodes.MENU_DOWN, controlData).pressed;
                mRight = inputSystem.GetKeyData(InputSystem.KeyCodes.MENU_RIGHT, controlData).pressed;
                mLeft = inputSystem.GetKeyData(InputSystem.KeyCodes.MENU_LEFT, controlData).pressed;
                mAccept = inputSystem.GetKeyData(InputSystem.KeyCodes.MENU_ACCEPT, controlData).pressed;
                mDecline = inputSystem.GetKeyData(InputSystem.KeyCodes.MENU_DECLINE, controlData).pressed;
            }
        }
    }

    public bool Inited()
    {
        return controlData != null && controlData.Length > 0 && controlData[0] != null;
    }

    /// <summary>
    /// F-074: Binds all local controllers (Keyboard + Gamepad) directly to Player 1 for Single-Player Campaign
    /// so the player can drive immediately without needing a manual Lobby join press.
    /// </summary>
    public void BindAllLocalControllersForSinglePlayer()
    {
        if (inputSystem == null)
        {
            GameObject inputObj = GameObject.FindGameObjectWithTag("InputSystem");
            if (inputObj != null)
                inputSystem = inputObj.GetComponent<InputSystem>();
        }
        if (inputSystem != null)
        {
            InputSystem.ControlData[] all = inputSystem.GetAllControllersData();
            if (all != null && all.Length > 0)
                controlData = all;
        }
        inputPathChecked = true;
    }
    public bool TryBindKeyboardFromOverlayClick()
    {
        if (Inited()) return false;
        if (inputSystem == null)
        {
            GameObject inputObj = GameObject.FindGameObjectWithTag("InputSystem");
            if (inputObj != null) inputSystem = inputObj.GetComponent<InputSystem>();
        }
        if (inputSystem == null) return false;
        InputSystem.ControlData kbData = inputSystem.TryRegisterKeyboardDirectly();
        if (kbData == null) return false;
        if (controlData == null || controlData.Length == 0)
            controlData = new InputSystem.ControlData[1];
        controlData[0] = kbData;
        inputPathChecked = true;
        PlayerPrefs.SetInt(playerInputPath, kbData.mainDeviceId);
        return true;
    }

    public bool UsesKeyboard()
    {
        if (controlData == null) return false;
        for (int i = 0; i < controlData.Length; i++)
        {
            if (controlData[i] != null && controlData[i].deviceType == InputSystem.DeviceTypes.KEYBOARD) return true;
        }
        return false;
    }

    public bool UsesGamepad()
    {
        if (controlData == null) return false;
        for (int i = 0; i < controlData.Length; i++)
        {
            if (controlData[i] != null && controlData[i].deviceType == InputSystem.DeviceTypes.CONTROLLER) return true;
        }
        return false;
    }

    public void EnableGeneralInputs(bool _enable)
    {
        generalInputsEnabled = _enable;
    }
    public void EnableMenuInputs(bool _enable)
    {
        menuInputsEnabled = _enable;
    }

    public void ResetControlData()
    {
        if (controlData != null && inputSystem != null)
        {
            for (int i = 0; i < controlData.Length; i++)
            {
                if (controlData[i] != null)
                    inputSystem.ReleaseController(controlData[i].mainDeviceId);
            }
        }
        controlData = new InputSystem.ControlData[1] { null };
        inputPathChecked = true;
        forward = backward = right = left = drift = 0f;
        start = escape = shootForward = shootBackward = shootLeft = shootRight = false;
        mUp = mDown = mRight = mLeft = mAccept = mDecline = false;
        PlayerPrefs.SetInt(playerInputPath, -1);
    }


    //IEnumerator DelayToBeInited()
    //{
    //    yield return new WaitForSeconds(0.5f);
    //    readyToBeInited = true;
    //}

}
