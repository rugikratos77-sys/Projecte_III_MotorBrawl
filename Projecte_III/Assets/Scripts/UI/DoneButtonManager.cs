using System.Collections;
using TMPro;
using UnityEngine;

public class DoneButtonManager : MonoBehaviour
{
    private static DoneButtonManager _activeInstance;

    public static bool IsLaunchingMatchStatic => _activeInstance != null && _activeInstance.loadingLevel;

    public static bool IsSlotReady(int playerId)
    {
        if (_activeInstance == null) return false;
        DoneButtonScript btn = _activeInstance.GetButton(playerId);
        return btn != null && btn.isActive && btn.isReady;
    }

    public static bool IsAnySlotReady()
    {
        if (_activeInstance == null || _activeInstance.doneButtonScripts == null) return false;
        for (int i = 0; i < _activeInstance.doneButtonScripts.Length; i++)
        {
            DoneButtonScript b = _activeInstance.doneButtonScripts[i];
            if (b != null && b.isActive && b.isReady) return true;
        }
        return false;
    }

    [SerializeField] internal Color selectedBttnImgColor;
    [SerializeField] Color readyBttnImgColor;

    public int buttonsActive = 0;
    [SerializeField] string goToScene;
    [SerializeField] bool activateWith1Player = false;
    [SerializeField] Transform changeColorManager;

    bool loadingLevel = false;

    PlayersManager playersManager;
    InactiveScreensManager inactiveScreensManager;
    DoneButtonScript[] doneButtonScripts;

    // Start is called before the first frame update
    void Start()
    {
        _activeInstance = this;
        GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
        if (pmObj != null) playersManager = pmObj.GetComponent<PlayersManager>();
        inactiveScreensManager = FindObjectOfType<InactiveScreensManager>();
        doneButtonScripts = new DoneButtonScript[transform.childCount];
        for (int i = 0; i < doneButtonScripts.Length; i++)
        {
            doneButtonScripts[i] = transform.GetChild(i).GetComponent<DoneButtonScript>();
        }
    }

    private void OnDestroy()
    {
        if (_activeInstance == this)
            _activeInstance = null;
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

    int CountActiveButtons()
    {
        if (doneButtonScripts == null) return 0;
        int active = 0;
        for (int i = 0; i < doneButtonScripts.Length; i++)
            if (doneButtonScripts[i] != null && doneButtonScripts[i].isActive) active++;
        return active;
    }

    bool AllPlayersReady()
    {
        if (doneButtonScripts == null || doneButtonScripts.Length == 0)
            return false;

        // F-266: Never launch while another local player's join animation is still in flight!
        if (inactiveScreensManager == null)
            inactiveScreensManager = FindObjectOfType<InactiveScreensManager>();
        if (inactiveScreensManager != null && inactiveScreensManager.HasAnyJoinInFlight())
            return false;

        int activeCount = 0;
        for (int i = 0; i < doneButtonScripts.Length; i++)
        {
            DoneButtonScript button = doneButtonScripts[i];
            if (button == null) continue;
            if (button.isActive)
            {
                activeCount++;
                if (!button.isReady) return false;
            }
            else if (inactiveScreensManager != null && inactiveScreensManager.IsSlotJoined(i))
            {
                // Slot is joined but its DoneButton isn't active yet — wait!
                return false;
            }
        }

        return activeCount > 0;
    }

    public DoneButtonScript GetButton(int _idx)
    {
        if (doneButtonScripts == null || _idx < 0 || _idx >= doneButtonScripts.Length)
            return null;
        return doneButtonScripts[_idx];
    }

    IEnumerator ChangeSceneEvent()
    {
        yield return new WaitForSecondsRealtime(0.45f);
        if (!AllPlayersReady())
        {
            loadingLevel = false;
            yield break;
        }
        foreach (DoneButtonScript button in doneButtonScripts)
        {
            if (button != null && button.isActive) StartCoroutine(button.LerpBttnImgColor(readyBttnImgColor));
        }
        yield return new WaitForSecondsRealtime(0.20f);
        if (!AllPlayersReady())
        {
            loadingLevel = false;
            foreach (DoneButtonScript button in doneButtonScripts)
            {
                if (button != null && button.isActive) StartCoroutine(button.LerpBttnImgColor(Color.white));
            }
            yield break;
        }

        int activeHumanButtons = CountActiveButtons();
        if (activeHumanButtons > 0)
            buttonsActive = activeHumanButtons;

        if (!activateWith1Player && buttonsActive == 1)
        {
            for (int i = 0; i < doneButtonScripts.Length; i++)
            {
                if (doneButtonScripts[i] != null && doneButtonScripts[i].isActive)
                    doneButtonScripts[i].SetReadyState(false);
            }
            loadingLevel = false;
            yield break;
        }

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
        {
            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            if (pmObj != null) playersManager = pmObj.GetComponent<PlayersManager>();
        }
        if (playersManager == null || playersManager.players == null)
        {
            loadingLevel = false;
            yield break;
        }

        // F-266: Inspect ACTUAL joined human slots (supports both contiguous P1..P4 AND non-contiguous bays
        // if e.g. P2 dropped out leaving P1 + P3!) so a human player's car NEVER gets turned into a CPU bot!
        int maxSlots = playersManager.players.Length;
        bool[] isHumanSlot = new bool[maxSlots];
        int humanCount = 0;
        for (int i = 0; i < maxSlots; i++)
        {
            DoneButtonScript btn = GetButton(i);
            Transform pt = playersManager.GetPlayer(i);
            PlayerInputs pi = pt != null ? pt.GetComponent<PlayerInputs>() : null;
            bool joined = (btn != null && btn.isActive) || (pi != null && pi.Inited());
            isHumanSlot[i] = joined;
            if (joined) humanCount++;
        }
        if (humanCount == 0)
        {
            isHumanSlot[0] = true;
            humanCount = 1;
        }

        int totalPlayers = MotorBrawl.Core.GameModeConfig.ComputeTotalActivePlayers(
            humanCount,
            MotorBrawl.Core.GameModeConfig.EffectiveAiPlayerCount);
        int aiSlotsToFill = Mathf.Max(0, totalPlayers - humanCount);

        for (int i = 0; i < maxSlots; i++)
        {
            Transform playerTrans = playersManager.GetPlayer(i);
            if (playerTrans == null) continue;
            PlayerVehicleScript pv = playerTrans.GetComponent<PlayerVehicleScript>();
            GameObject slotRoot = playerTrans.parent != null ? playerTrans.parent.gameObject : playerTrans.gameObject;
            Transform chasis = playerTrans.Find("vehicleChasis");
            Transform numTxt = chasis != null ? chasis.Find("PlayerNumText") : null;
            TextMeshPro tmPro = numTxt != null ? numTxt.GetComponent<TextMeshPro>() : null;

            if (isHumanSlot[i])
            {
                slotRoot.SetActive(true);
                if (pv != null) pv.iaEnabled = false;
                if (tmPro != null) tmPro.text = "P" + (i + 1);
            }
            else if (aiSlotsToFill > 0)
            {
                aiSlotsToFill--;
                slotRoot.SetActive(true);
                if (changeColorManager != null && i < changeColorManager.childCount)
                {
                    ChangeColor cc = changeColorManager.GetChild(i).GetComponent<ChangeColor>();
                    if (cc != null)
                    {
                        cc.enabled = true;
                        cc.EnsureColorAssignedNow();
                    }
                }
                if (pv != null) pv.iaEnabled = true;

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
        playersManager.HasExplicitLocalSlotLayout = true;

        // F-173: When Tournament mode is selected locally, capture the live roster (colors, hats, CPUs)
        // and launch Round 1 of the Mario Kart Grand Prix Cup!
        if (!MotorBrawl.Core.CampaignSession.IsActive && MotorBrawl.Core.GameModeConfig.IsTournamentModeEnabled)
        {
            MotorBrawl.Tournament.TournamentBootstrap.CaptureRosterAndStartTournament(playersManager, isOnlineHost: false);
        }
        // F-084: When Random multiplayer mode is selected locally, roll a fresh Mode & Map right before launching the Arena!
        else if (!MotorBrawl.Core.CampaignSession.IsActive && MotorBrawl.Core.GameModeConfig.IsRandomMatchEnabled)
        {
            MotorBrawl.Core.TournamentSession.EndTournament();
            MotorBrawl.Core.GameModeConfig.RollRandomMatch();
        }
        // F-241: When per-mode Random Map is enabled (Deathmatch / Crown Rush / Race Mode), roll a fresh map within that mode!
        else if (!MotorBrawl.Core.CampaignSession.IsActive && MotorBrawl.Core.GameModeConfig.IsRandomMapEnabled && !MotorBrawl.Core.GameModeConfig.IsScrapMode)
        {
            MotorBrawl.Core.TournamentSession.EndTournament();
            MotorBrawl.Core.GameModeConfig.RollRandomMapForCurrentMode();
        }
        else
        {
            MotorBrawl.Core.TournamentSession.EndTournament();
        }

        GameObject smObj = GameObject.FindGameObjectWithTag("SceneManager");
        LoadSceneManager sceneManager = smObj != null ? smObj.GetComponent<LoadSceneManager>() : null;
        if (sceneManager != null) sceneManager.ChangeScene(goToScene);
        else UnityEngine.SceneManagement.SceneManager.LoadScene(goToScene);
    }
}
