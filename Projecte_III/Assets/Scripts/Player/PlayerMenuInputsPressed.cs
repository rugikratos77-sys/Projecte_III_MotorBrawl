using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// F-236: Single-frame rising/falling edge detector for per-player Lobby menu inputs
/// (replaces legacy 2-frame alternating toggle so crisp D-pad/stick taps on COLOR never drop).
/// </summary>
[DefaultExecutionOrder(-150)]
public class PlayerMenuInputsPressed : MonoBehaviour
{
    [SerializeField] internal int playerId;

    PlayerInputs playerInputs;

    bool
        up, down, right, left,
        accept, decline;

    Dictionary<InputSystem.KeyCodes, bool> keysPressed = new Dictionary<InputSystem.KeyCodes, bool>
    {
        { InputSystem.KeyCodes.MENU_UP, false },
        { InputSystem.KeyCodes.MENU_DOWN, false },
        { InputSystem.KeyCodes.MENU_RIGHT, false },
        { InputSystem.KeyCodes.MENU_LEFT, false },
        { InputSystem.KeyCodes.MENU_ACCEPT, false },
        { InputSystem.KeyCodes.MENU_DECLINE, false }
    };

    public bool MenuUp { get { return up; } }
    public bool MenuDown { get { return down; } }
    public bool MenuRight { get { return right; } }
    public bool MenuLeft { get { return left; } }
    public bool MenuAccept { get { return accept; } }
    public bool MenuDecline { get { return decline; } }
    public bool MenuUpPressed { get { return up && !keysPressed[InputSystem.KeyCodes.MENU_UP]; } }
    public bool MenuDownPressed { get { return down && !keysPressed[InputSystem.KeyCodes.MENU_DOWN]; } }
    public bool MenuRightPressed { get { return right && !keysPressed[InputSystem.KeyCodes.MENU_RIGHT]; } }
    public bool MenuLeftPressed { get { return left && !keysPressed[InputSystem.KeyCodes.MENU_LEFT]; } }
    public bool MenuAcceptPressed { get { return accept && !keysPressed[InputSystem.KeyCodes.MENU_ACCEPT]; } }
    public bool MenuDeclinePressed { get { return decline && !keysPressed[InputSystem.KeyCodes.MENU_DECLINE]; } }
    public bool MenuUpReleased { get { return !up && keysPressed[InputSystem.KeyCodes.MENU_UP]; } }
    public bool MenuDownReleased { get { return !down && keysPressed[InputSystem.KeyCodes.MENU_DOWN]; } }
    public bool MenuRightReleased { get { return !right && keysPressed[InputSystem.KeyCodes.MENU_RIGHT]; } }
    public bool MenuLeftReleased { get { return !left && keysPressed[InputSystem.KeyCodes.MENU_LEFT]; } }
    public bool MenuAcceptReleased { get { return !accept && keysPressed[InputSystem.KeyCodes.MENU_ACCEPT]; } }
    public bool MenuDeclineReleased { get { return !decline && keysPressed[InputSystem.KeyCodes.MENU_DECLINE]; } }


    // Start is called before the first frame update
    void Start()
    {
        GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
        if (pmObj != null)
        {
            PlayersManager playersManager = pmObj.GetComponent<PlayersManager>();
            Transform p = playersManager != null ? playersManager.GetPlayer(playerId) : null;
            if (p != null)
                playerInputs = p.GetComponent<PlayerInputs>();
        }
    }

    private void Update()
    {
        if (playerInputs == null)
        {
            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            if (pmObj != null)
            {
                PlayersManager playersManager = pmObj.GetComponent<PlayersManager>();
                if (playersManager != null && playersManager.players != null && playerId >= 0 && playerId < playersManager.players.Length)
                {
                    Transform p = playersManager.GetPlayer(playerId);
                    if (p != null) playerInputs = p.GetComponent<PlayerInputs>();
                }
            }
            if (playerInputs == null) return;
        }

        if (playerInputs.Inited())
        {
            keysPressed[InputSystem.KeyCodes.MENU_UP] = up;
            keysPressed[InputSystem.KeyCodes.MENU_DOWN] = down;
            keysPressed[InputSystem.KeyCodes.MENU_RIGHT] = right;
            keysPressed[InputSystem.KeyCodes.MENU_LEFT] = left;
            keysPressed[InputSystem.KeyCodes.MENU_ACCEPT] = accept;
            keysPressed[InputSystem.KeyCodes.MENU_DECLINE] = decline;

            UpdateInputs();
        }
    }

    void UpdateInputs()
    {
        up = playerInputs.MenuUp;
        down = playerInputs.MenuDown;
        right = playerInputs.MenuRight;
        left = playerInputs.MenuLeft;
        accept = playerInputs.MenuAccept;
        decline = playerInputs.MenuDecline;
    }

    public bool Inited()
    {
        return playerInputs != null && playerInputs.Inited();
    }
    public bool UsesKeyboard()
    {
        return playerInputs != null && playerInputs.UsesKeyboard();
    }

}
