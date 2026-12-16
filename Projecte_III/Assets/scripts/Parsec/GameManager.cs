using UnityEngine;
using UnityEngine.UI;
using ParsecGaming;

public class GameManager : MonoBehaviour
{
    public PlayerManager[] m_Players;
    public GameObject PanelAuthentication;
    public GameObject PanelParsecControl;
    public InputField VerificationUri;
    public InputField UserCode;
    public InputField ShortLinkUrl;
    public Text StatusField;
    public Toggle IsPublicGame;
    [SerializeField] ParsecStreamFull streamer;
    [SerializeField] Transform changeColorManager;
    [SerializeField] InactiveScreensManager inactiveScreensManager;
    [SerializeField] DoneButtonManager doneManager;
    private ParsecUnity.API.SessionResultDataData authdata;
    PlayersManager playersManager;
    InactiveScreensManager inactiveScreens;
    bool roomCreated = false;
    bool adminAssigned = false;
    bool parsecNativeAvailable = true;
    public Parsec.ParsecGuest currGuest;

    public bool RoomCreated { get { return roomCreated; } }
    public bool ParsecNativeAvailable { get { return parsecNativeAvailable; } }

    public static bool CheckParsecNativeAvailable()
    {
        try
        {
            Parsec.Version();
            return true;
        }
        catch (System.DllNotFoundException)
        {
            return false;
        }
        catch (System.EntryPointNotFoundException)
        {
            return false;
        }
        catch (System.BadImageFormatException)
        {
            return false;
        }
    }

    void Awake()
    {
        GameObject pmObj = GameObject.Find("PlayersManager");
        if (pmObj != null) playersManager = pmObj.GetComponent<PlayersManager>();
        GameObject uiObj = GameObject.Find("UI");
        Transform inactiveTr = uiObj != null ? uiObj.transform.Find("InactiveScreens") : null;
        if (inactiveTr != null) inactiveScreens = inactiveTr.GetComponent<InactiveScreensManager>();
        if (inactiveScreens == null) inactiveScreens = inactiveScreensManager;

        parsecNativeAvailable = CheckParsecNativeAvailable();
        if (!parsecNativeAvailable)
        {
            Debug.LogWarning("[Parsec] Native Parsec library is unavailable on this architecture (e.g. Apple Silicon ARM64). Parsec hosting is disabled; local and standalone online play remain available.");
            if (streamer != null)
                streamer.enabled = false;
            roomCreated = false;
            if (inactiveScreens != null) inactiveScreens.parsecInited = false;
            return;
        }

        bool roomCreatedPref = PlayerPrefs.GetString("RoomCreated", "false") == "true";
        if (streamer != null)
        {
            streamer.enabled = roomCreatedPref;
            if (roomCreatedPref)
            {
                currGuest = new Parsec.ParsecGuest();
                SpawnPlayer(1, currGuest);
            }
            streamer.GuestConnected += Streamer_GuestConnected;
            streamer.GuestDisconnected += Streamer_GuestDisconnected;
        }
        roomCreated = roomCreatedPref;
        if (inactiveScreens != null) inactiveScreens.parsecInited = roomCreatedPref;
    }

    private void OnDestroy()
    {
        if (streamer != null)
        {
            streamer.GuestConnected -= Streamer_GuestConnected;
            streamer.GuestDisconnected -= Streamer_GuestDisconnected;
        }
    }

    private void Start()
    {

    }

    int GetFreePlayer()
    {
        if (m_Players == null) return 0;
        int startIdx = inactiveScreens != null ? Mathf.Max(0, inactiveScreens.PlayersInited) : 0;
        for (int i = startIdx; i < m_Players.Length; i++)
            if (m_Players[i] == null)
                return i + 1;
        return 0;
    }

    private void Streamer_GuestDisconnected(object sender, Parsec.ParsecGuest guest)
    {
        if (m_Players == null) return;
        for (int i = 0; i < m_Players.Length; i++)
        {
            if (m_Players[i] != null && (m_Players[i].m_AssignedGuest.id == guest.id))
            {
                m_Players[i].BreakDown();
                Destroy(m_Players[i].gameObject);
                m_Players[i] = null;
            }
        }
    }

    private void Streamer_GuestConnected(object _sender, Parsec.ParsecGuest _guest)
    {
        int iPlayer = GetFreePlayer();
        if (iPlayer == 0) return;
        SpawnPlayer(iPlayer, _guest);
    }

    public void SpawnPlayer(int _playerId, Parsec.ParsecGuest _guest/*, bool _isAdmin, bool _reinitId = true*/)
    {
        if (m_Players == null) return;
        if (_playerId >= 1 && _playerId <= m_Players.Length)
        {
            m_Players[_playerId - 1] = new GameObject("PLAYER").AddComponent<PlayerManager>();
            m_Players[_playerId - 1].changeColorManager = changeColorManager;
            m_Players[_playerId - 1].inactiveScreensManager = inactiveScreensManager;
            m_Players[_playerId - 1].m_PlayerNumber = _playerId;
            m_Players[_playerId - 1].m_AssignedGuest = _guest;
            m_Players[_playerId - 1].gameManager = this;
            m_Players[_playerId - 1].doneManager = doneManager;
            m_Players[_playerId - 1].Setup(!adminAssigned);
            if (!adminAssigned) adminAssigned = true;

            //if (_reinitId)
            //{
            //    if (_isAdmin) PlayerPrefs.SetInt("ParsecPlayerId" + (_playerId - 1).ToString(), 0);
            //    else PlayerPrefs.SetInt("ParsecPlayerId" + (_playerId - 1).ToString(), inactiveScreens.PlayersInited);
            //}
        }
    }

    public void GetAccessCode()
    {
        if (!parsecNativeAvailable)
        {
            if (StatusField != null)
                StatusField.text = "Parsec unavailable on Apple Silicon";
            return;
        }
        streamer.enabled = true;
        //Replace the Game ID with your own.
        ParsecUnity.API.SessionData sessionData = streamer.RequestCodeAndPoll();
        if ((sessionData != null) && (sessionData.data != null))
        {
            VerificationUri.text = sessionData.data.verification_uri;
            UserCode.text = sessionData.data.user_code;
            GUIUtility.systemCopyBuffer = sessionData.data.user_code;
            StatusField.text = "Waiting for Server...";
            Application.OpenURL("https://parsec.app/activate/?code=" + sessionData.data.user_code);
        }
    }

    public void AuthenticationPoll(ParsecUnity.API.SessionResultDataData data, ParsecUnity.API.SessionResultEnum status)
    {
        Debug.Log(status);
        switch (status)
        {
            case ParsecUnity.API.SessionResultEnum.PolledTooSoon:
                break;
            case ParsecUnity.API.SessionResultEnum.Pending:
                StatusField.text = "Waiting for Server...";
                break;
            case ParsecUnity.API.SessionResultEnum.CodeApproved:
                StatusField.text = "Code Approved!";
                PanelAuthentication.gameObject.SetActive(false);
                authdata = data;
                PanelParsecControl.gameObject.SetActive(true);
                break;
            case ParsecUnity.API.SessionResultEnum.CodeInvallidExpiredDenied:
                StatusField.text = "Code Expired!";
                break;
            case ParsecUnity.API.SessionResultEnum.Unknown:
                StatusField.text = "Unknown State";
                break;
            default:
                break;
        }
    }

    public void StartParsec()
    {
        if (!parsecNativeAvailable)
        {
            if (StatusField != null)
                StatusField.text = "Parsec unavailable on Apple Silicon";
            return;
        }
        if (streamer == null || authdata == null || m_Players == null) return;
        if (!roomCreated)
        {
            streamer.enabled = true;
            currGuest = new Parsec.ParsecGuest();
            SpawnPlayer(1, currGuest);

            bool isPublic = IsPublicGame != null && IsPublicGame.isOn;
            streamer.StartParsec(m_Players.Length, isPublic, "Motor Brawl", "A crazy car party game!", authdata.id);
            string inviteUrl = streamer.GetInviteUrl(authdata) ?? "";
            if (ShortLinkUrl != null) ShortLinkUrl.text = inviteUrl;
            GUIUtility.systemCopyBuffer = inviteUrl;
            PlayerPrefs.SetString("LastShortUrl", inviteUrl);
            roomCreated = true;
            if (inactiveScreens != null) inactiveScreens.parsecInited = true;
            PlayerPrefs.SetString("RoomCreated", "true");
        }
    }

    public void StopParsec()
    {
        if (roomCreated)
        {
            if (streamer != null)
            {
                streamer.enabled = false;
                streamer.StopParsec();
            }
            PlayerManager[] players = GameObject.FindObjectsOfType<PlayerManager>();
            for (int i = 0; i < players.Length; i++)
                if (players[i] != null) Destroy(players[i].gameObject);
            if (m_Players != null)
            {
                for (int i = 0; i < m_Players.Length; i++)
                    m_Players[i] = null;
            }
            adminAssigned = false;
            roomCreated = false;
            if (inactiveScreens != null) inactiveScreens.parsecInited = false;
            PlayerPrefs.SetString("RoomCreated", "false");
            PlayerPrefs.SetString("LastShortUrl", "null");
        }
    }

    public void ReinitSceneWithoutParsec()
    {
        GameObject smObj = GameObject.FindGameObjectWithTag("SceneManager");
        LoadSceneManager lsm = smObj != null ? smObj.GetComponent<LoadSceneManager>() : null;
        if (lsm != null) lsm.ReloadScene();
    }

}
