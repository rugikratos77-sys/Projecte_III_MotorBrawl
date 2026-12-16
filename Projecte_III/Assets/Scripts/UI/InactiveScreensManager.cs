using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class InactiveScreensManager : MonoBehaviour
{
    PlayersManager playersManager;
    PlayerInputs currPlayerInputs;
    DoneButtonManager doneBttnManager;
    [SerializeField] int playersInited = 0;
    [SerializeField] Transform changeColorManager;
    public int PlayersInited { get { return playersInited; } }

    public bool spawnParsecCar;
    public bool parsecInited = false;
    public Button parsecButton;

    PlayerManager[] parsecPlayersToInit;
    bool canReceiveLocalPlayers = true;


    // Start is called before the first frame update
    void Start()
    {
        GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
        if (pmObj != null) playersManager = pmObj.GetComponent<PlayersManager>();
        Transform pInit = playersManager != null ? playersManager.GetPlayer(playersInited) : null;
        if (pInit != null) currPlayerInputs = pInit.GetComponent<PlayerInputs>();
        GameObject dbObj = GameObject.FindGameObjectWithTag("DoneBttnManager");
        if (dbObj != null) doneBttnManager = dbObj.GetComponent<DoneButtonManager>();
        parsecPlayersToInit = GameObject.FindObjectsOfType<PlayerManager>();

        if (playersManager != null && playersManager.gameMode == PlayersManager.GameModes.MONO && doneBttnManager != null)
            doneBttnManager.buttonsActive = playersInited = 1;
    }

    // Update is called once per frame
    void Update()
    {
        if (playersManager != null && currPlayerInputs != null && playersInited < playersManager.numOfPlayers && ((currPlayerInputs.Inited() && canReceiveLocalPlayers) /*|| spawnParsecCar*/))
        {
            SetNewCar();
            if (playersInited == 1 && parsecButton != null) parsecButton.interactable = true;
            //spawnParsecCar = false;
        }
        else if (canReceiveLocalPlayers && parsecInited)
        {
            canReceiveLocalPlayers = false;
        }
    }

    public void SetNewCar()
    {
        //Activate Change Color Script
        if (changeColorManager != null && playersInited >= 0 && playersInited < changeColorManager.childCount)
        {
            ChangeColor cc = changeColorManager.GetChild(playersInited).GetComponent<ChangeColor>();
            if (cc != null) cc.enabled = true;
        }
        if (currPlayerInputs != null)
        {
            PlayerVehicleScript pv = currPlayerInputs.GetComponent<PlayerVehicleScript>();
            if (pv != null)
            {
                if (pv.bounceScript != null) pv.bounceScript.Activate(new Vector3Int(0, 1, 0));
                if (pv.smokeBoostParticlesMenu != null) pv.smokeBoostParticlesMenu.Play();
            }
        }
        //
        StartCoroutine(DisappearBlackScreen(playersInited));
        playersInited++;
        if (playersManager == null || playersManager.players == null || playersInited >= playersManager.players.Length)
        {
            currPlayerInputs = null;
            return;
        }
        Transform playerTrans = playersManager.GetPlayer(playersInited);
        if (playerTrans == null)
        {
            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            playersManager = pmObj != null ? pmObj.GetComponent<PlayersManager>() : null;
            if (playersManager == null || playersManager.players == null)
            {
                currPlayerInputs = null;
                return;
            }
            for (int i = 0; i < playersInited && i < playersManager.players.Length; i++)
            {
                Transform pt = playersManager.GetPlayer(i);
                PlayerVehicleScript pv = pt != null ? pt.GetComponent<PlayerVehicleScript>() : null;
                if (pv != null)
                {
                    if (pv.bounceScript != null) pv.bounceScript.Activate(new Vector3(0, 1, 0));
                    if (pv.smokeBoostParticlesMenu != null) pv.smokeBoostParticlesMenu.Play();
                }
            }

            Transform nextP = playersInited < playersManager.players.Length ? playersManager.GetPlayer(playersInited) : null;
            currPlayerInputs = nextP != null ? nextP.GetComponent<PlayerInputs>() : null;
        }
        else
        {
            currPlayerInputs = playerTrans.GetComponent<PlayerInputs>();
        }
    }

    IEnumerator DisappearBlackScreen(int _idx)
    {
        if (_idx < 0 || _idx >= transform.childCount) yield break;
        Image blackScreen = transform.GetChild(_idx).GetComponent<Image>();
        if (blackScreen == null) yield break;
        TextMeshProUGUI text = blackScreen.GetComponentInChildren<TextMeshProUGUI>();
        Color initScreenColor = blackScreen.color;
        Color initTextColor = text != null ? text.color : Color.white;

        float timer = 0f, lerpTime = 0.1f;
        while (timer < lerpTime)
        {
            yield return null;
            timer += Time.deltaTime;
            if (blackScreen == null) yield break;
            float t = Mathf.Clamp01(timer / lerpTime);
            blackScreen.color = Color.Lerp(initScreenColor, Color.clear, t);
            if (text != null) text.color = Color.Lerp(initTextColor, Color.clear, t);
        }
        if (blackScreen != null) blackScreen.gameObject.SetActive(false);

        yield return new WaitForSeconds(0.8f);
        if (doneBttnManager != null)
        {
            doneBttnManager.buttonsActive = playersInited;
            DoneButtonScript btn = doneBttnManager.GetButton(_idx);
            if (btn != null) btn.isActive = true;
        }
    }
}
