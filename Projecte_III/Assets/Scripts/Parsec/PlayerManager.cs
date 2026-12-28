using ParsecGaming;
using ParsecUnity;
using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class PlayerManager : MonoBehaviour
{
    [HideInInspector] public int m_PlayerNumber;
    [HideInInspector] public int playerPos;
    [HideInInspector] public GameObject m_Instance;
    [HideInInspector] public Parsec.ParsecGuest m_AssignedGuest;
    PlayerVehicleScript player;
    PlayerInputs parsecInputs;
    internal InactiveScreensManager inactiveScreensManager;
    internal Transform changeColorManager;
    internal DoneButtonManager doneManager;
    internal GameManager gameManager;

    ChangeColor changeColorScript;

    bool
        returnPressed = false,
        rightPressed = false,
        leftPressed = false;

    //string lastSceneName = "Current Building Scene";

    float initTimer = 0;
    int _cachedSceneHandle = -1;
    bool _cachedInBuildingScene = false;

    public void Setup(bool _isAdmin)
    {
        DontDestroyOnLoad(gameObject);
        ParsecInput.AssignGuestToPlayer(m_AssignedGuest, m_PlayerNumber);
        if (_isAdmin) playerPos = 0;
        else playerPos = m_PlayerNumber - 1;
        Debug.LogWarning("Player " + m_PlayerNumber + " at " + playerPos);
    }
    public void InitParsecPlayer(bool _spawnParsecCar)
    {
        if(player == null) 
        {
            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            PlayersManager _playersManager = pmObj != null ? pmObj.GetComponent<PlayersManager>() : null;
            Transform playerObj = _playersManager != null ? _playersManager.GetPlayer(playerPos) : null;
            player = playerObj != null ? playerObj.GetComponent<PlayerVehicleScript>() : null;
            if (player == null) return;

            if (player.playerNum > 0)
            {
                parsecInputs = player.GetComponent<PlayerInputs>();
                _playersManager.numOfPlayers++;
                if (inactiveScreensManager != null)
                    inactiveScreensManager.SetNewCar();
                if (changeColorManager != null && player.playerNum < changeColorManager.childCount)
                {
                    changeColorScript = changeColorManager.GetChild(player.playerNum).GetComponent<ChangeColor>();
                    if (changeColorScript != null) changeColorScript.enabled = true;
                }
                Transform pSlot = _playersManager.GetPlayer(player.playerNum);
                IA ia = pSlot != null ? pSlot.GetComponent<IA>() : null;
                if (ia != null) ia.parsecEnabled = true;
            }
        }
        else
        {
            GameObject uiObj = GameObject.Find("UI");
            if (uiObj != null) 
            {
                Transform parsecTr = uiObj.transform.Find("Parsec");
                Transform onlineBtnTr = uiObj.transform.Find("Online Button");
                if (onlineBtnTr != null)
                {
                    PressedButton pb = onlineBtnTr.GetComponent<PressedButton>();
                    if (pb != null) pb.interactable = false;
                }
                if (parsecTr == null) return;
                GameObject parsec = parsecTr.gameObject;

                if (!parsec.activeSelf)
                {
                    parsec.SetActive(true);
                    Transform authTr = parsec.transform.Find("Authentication");
                    if (authTr != null) authTr.gameObject.SetActive(false);
                }
                else
                {
                    Transform gmTr = parsecTr.Find("GameManager");
                    gameManager = gmTr != null ? gmTr.GetComponent<GameManager>() : null;
                    if (gameManager != null)
                    {
                        gameManager.SpawnPlayer(m_PlayerNumber, new Parsec.ParsecGuest());
                        Destroy(gameObject);
                    }
                }
            }
        }
    }

    private void Update()
    {
        Scene activeScene = SceneManager.GetActiveScene();
        if (activeScene.handle != _cachedSceneHandle)
        {
            _cachedSceneHandle = activeScene.handle;
            _cachedInBuildingScene = !string.IsNullOrEmpty(activeScene.name) && activeScene.name.Contains("Building Scene");
        }
        bool inBuildingScene = _cachedInBuildingScene;
        if ((player == null || (inBuildingScene && inactiveScreensManager == null)))
        {
            initTimer += Time.deltaTime;
        }

        if(initTimer > 0.2f)
        {
            initTimer = 0;
            InitParsecPlayer(true);
        }

        if (player != null && player.playerNum > 0 && parsecInputs != null)
        {
            parsecInputs.parsecP.forward = ParsecInput.GetKey(player.playerNum + 1, KeyCode.W);
            parsecInputs.parsecP.backward = ParsecInput.GetKey(player.playerNum + 1, KeyCode.S);
            parsecInputs.parsecP.left = ParsecInput.GetKey(player.playerNum + 1, KeyCode.A);
            parsecInputs.parsecP.right = ParsecInput.GetKey(player.playerNum + 1, KeyCode.D);
            parsecInputs.parsecP.upArrow = ParsecInput.GetKey(player.playerNum + 1, KeyCode.UpArrow);
            parsecInputs.parsecP.downArrow = ParsecInput.GetKey(player.playerNum + 1, KeyCode.DownArrow);
            parsecInputs.parsecP.leftArrow = ParsecInput.GetKey(player.playerNum + 1, KeyCode.LeftArrow);
            parsecInputs.parsecP.rightArrow = ParsecInput.GetKey(player.playerNum + 1, KeyCode.RightArrow);

            if (inBuildingScene)
            {
                CheckReturn();
                CheckRight();
                CheckLeft();
            }
        }
    }

    void CheckReturn()
    {
        if (doneManager == null) return;
        if (!returnPressed && ParsecInput.GetKey(player.playerNum + 1, KeyCode.Return))
        {
            returnPressed = true;
            DoneButtonScript btn = doneManager.GetButton(player.playerNum);
            if (btn != null) btn.SetReady();
        }
        else if (returnPressed && !ParsecInput.GetKey(player.playerNum + 1, KeyCode.Return))
            returnPressed = false;
    }
    void CheckRight()
    {
        if (changeColorScript == null) return;
        if (!rightPressed && ParsecInput.GetKey(player.playerNum + 1, KeyCode.D))
        {
            rightPressed = true;
            changeColorScript.PressButton(changeColorScript.buttonRight);
            changeColorScript.SetNewColor(1);
        }
        else if (rightPressed && !ParsecInput.GetKey(player.playerNum + 1, KeyCode.D))
            rightPressed = false;
    }
    void CheckLeft()
    {
        if (changeColorScript == null) return;
        if (!leftPressed && ParsecInput.GetKey(player.playerNum + 1, KeyCode.A))
        {
            leftPressed = true;
            changeColorScript.PressButton(changeColorScript.buttonLeft);
            changeColorScript.SetNewColor(-1);
        }
        else if (leftPressed && !ParsecInput.GetKey(player.playerNum + 1, KeyCode.A))
            leftPressed = false;
    }


    public void BreakDown()
    {
        //Destroy(m_Instance);
    }

    //bool InDelay()
    //{

    //}

}
