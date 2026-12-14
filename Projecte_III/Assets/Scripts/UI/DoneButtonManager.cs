using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;

public class DoneButtonManager : MonoBehaviour
{
    [SerializeField] internal Color selectedBttnImgColor;
    [SerializeField] Color readyBttnImgColor;

    public int buttonsActive = 0;
    [SerializeField] string goToScene;
    [SerializeField] bool activateWith1Player = false;
    [SerializeField] Transform changeColorManager;

    bool loadingLevel = false;

    PlayersManager playersManager;
    DoneButtonScript[] doneButtonScripts;

    // Start is called before the first frame update
    void Start()
    {
        playersManager = GameObject.FindGameObjectWithTag("PlayersManager").GetComponent<PlayersManager>();
        doneButtonScripts = new DoneButtonScript[transform.childCount];
        for(int i = 0; i < doneButtonScripts.Length; i++)
        {
            doneButtonScripts[i] = transform.GetChild(i).GetComponent<DoneButtonScript>();
        }
    }

    // Update is called once per frame
    void Update()
    {
        if (AllPlayersReady() && !loadingLevel)
        {
            loadingLevel = true;
            StartCoroutine(ChangeSceneEvent());
        }
    }

    bool AllPlayersReady()
    {
        if (!doneButtonScripts[0].isActive) return false;

        foreach(DoneButtonScript button in doneButtonScripts)
        {
            if (button.isActive && !button.isReady) return false;
        }

        return true;
    }

    public DoneButtonScript GetButton(int _idx)
    {
        return doneButtonScripts[_idx];
    }

    IEnumerator ChangeSceneEvent()
    {
        yield return new WaitForSeconds(0.5f);
        foreach (DoneButtonScript button in doneButtonScripts)
        {
            StartCoroutine(button.LerpBttnImgColor(readyBttnImgColor));
        }
        yield return new WaitForSeconds(0.2f);
        if(!activateWith1Player && buttonsActive == 1)
        {
            doneButtonScripts[0].SetReady();
            loadingLevel = false;
            foreach (DoneButtonScript button in doneButtonScripts)
            {
                StartCoroutine(button.LerpBttnImgColor(Color.white));
            }
            yield break;
        }
        Debug.Log("Changing Scene");

        // F-041: If an online room is active, keep all connected clients synced when launching from the 3D Lobby!
        var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
        if (onlineNet != null && onlineNet.IsOnlineSessionActive)
        {
            if (onlineNet.IsHost)
            {
                onlineNet.HostStartMatch();
                yield break;
            }
            if (onlineNet.IsClientOnly)
            {
                loadingLevel = false;
                yield break;
            }
        }

        if (playersManager == null)
            playersManager = GameObject.FindGameObjectWithTag("PlayersManager").GetComponent<PlayersManager>();

        int humanCount = Mathf.Clamp(buttonsActive, 1, playersManager.players.Length);
        int totalPlayers = MotorBrawl.Core.GameModeConfig.ComputeTotalActivePlayers(
            humanCount,
            MotorBrawl.Core.GameModeConfig.AiPlayerCount);

        for (int i = 0; i < playersManager.players.Length; i++)
        {
            Transform playerTrans = playersManager.GetPlayer(i);
            if (playerTrans == null) continue;
            PlayerVehicleScript pv = playerTrans.GetComponent<PlayerVehicleScript>();
            GameObject slotRoot = playerTrans.parent != null ? playerTrans.parent.gameObject : playerTrans.gameObject;

            if (i < humanCount)
            {
                slotRoot.SetActive(true);
                if (pv != null) pv.iaEnabled = false;
            }
            else if (i < totalPlayers)
            {
                slotRoot.SetActive(true);
                if (changeColorManager != null && i < changeColorManager.childCount)
                {
                    ChangeColor cc = changeColorManager.GetChild(i).GetComponent<ChangeColor>();
                    if (cc != null) cc.enabled = true;
                }
                if (pv != null) pv.iaEnabled = true;

                Transform chasis = playerTrans.Find("vehicleChasis");
                Transform numTxt = chasis != null ? chasis.Find("PlayerNumText") : null;
                TextMeshPro tmPro = numTxt != null ? numTxt.GetComponent<TextMeshPro>() : null;
                if (tmPro != null)
                {
                    tmPro.text = "CPU";
                    tmPro.fontSize = 22;
                    tmPro.transform.localPosition =
                        new Vector3(tmPro.transform.localPosition.x, tmPro.transform.localPosition.y + 0.1f, tmPro.transform.localPosition.z - 0.1f);
                }
            }
            else
            {
                // F-021: Unused non-AI slots stay disabled cleanly when AiPlayerCount < (4 - humanCount)!
                if (pv != null) pv.iaEnabled = false;
                slotRoot.SetActive(false);
            }
        }

        playersManager.numOfPlayers = totalPlayers;
        // F-084: When Random multiplayer mode is selected locally, roll a fresh Mode & Map right before launching the Arena!
        if (!MotorBrawl.Core.CampaignSession.IsActive && MotorBrawl.Core.GameModeConfig.IsRandomMatchEnabled)
            MotorBrawl.Core.GameModeConfig.RollRandomMatch();

        LoadSceneManager sceneManager = GameObject.FindGameObjectWithTag("SceneManager").GetComponent<LoadSceneManager>();
        sceneManager.ChangeScene(goToScene);
    }
}
