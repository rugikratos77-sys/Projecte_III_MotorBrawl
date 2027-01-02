using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class InactiveScreensManager : MonoBehaviour
{
    public static int LastDropoutConsumedFrame { get; private set; } = -1;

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

    private readonly bool[] _slotJoined = new bool[4];
    private readonly bool[] _slotJoinInFlight = new bool[4];
    private readonly Coroutine[] _fadeCoroutines = new Coroutine[4];
    private readonly Color[] _origScreenColors = new Color[4];
    private readonly Color[] _origTextColors = new Color[4];
    private readonly bool[] _capturedOrigColors = new bool[4];

    public bool IsSlotJoined(int idx) => idx >= 0 && idx < _slotJoined.Length && _slotJoined[idx];

    public bool HasAnyJoinInFlight()
    {
        for (int i = 0; i < _slotJoinInFlight.Length; i++)
            if (_slotJoinInFlight[i]) return true;
        return false;
    }

    // Start is called before the first frame update
    void Start()
    {
        GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
        if (pmObj != null) playersManager = pmObj.GetComponent<PlayersManager>();
        GameObject dbObj = GameObject.FindGameObjectWithTag("DoneBttnManager");
        if (dbObj != null) doneBttnManager = dbObj.GetComponent<DoneButtonManager>();
        parsecPlayersToInit = GameObject.FindObjectsOfType<PlayerManager>();

        // Capture initial overlay tints & wire direct BlackScreen click -> Keyboard join (never steals clicks on UI buttons!)
        for (int i = 0; i < Mathf.Min(4, transform.childCount); i++)
        {
            Transform child = transform.GetChild(i);
            Image img = child.GetComponent<Image>();
            TextMeshProUGUI txt = child.GetComponentInChildren<TextMeshProUGUI>(true);
            if (img != null)
            {
                _origScreenColors[i] = img.color;
                _origTextColors[i] = txt != null ? txt.color : Color.white;
                _capturedOrigColors[i] = true;
            }
            AttachOverlayClickToJoin(child.gameObject, i);
        }

        if (playersManager != null && playersManager.gameMode == PlayersManager.GameModes.MONO && doneBttnManager != null)
        {
            _slotJoined[0] = true;
            doneBttnManager.buttonsActive = playersInited = 1;
        }

        RefreshCurrPlayerInputsPointer();
    }

    private void AttachOverlayClickToJoin(GameObject overlayObj, int slotIdx)
    {
        if (overlayObj == null) return;
        EventTrigger trigger = overlayObj.GetComponent<EventTrigger>();
        if (trigger == null) trigger = overlayObj.AddComponent<EventTrigger>();
        EventTrigger.Entry entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
        entry.callback.AddListener(_ => OnEmptyBayOverlayClicked(slotIdx));
        trigger.triggers.Add(entry);
    }

    private void OnEmptyBayOverlayClicked(int clickedSlot)
    {
        if (!canReceiveLocalPlayers || playersManager == null || playersManager.players == null) return;
        if (MotorBrawl.Cosmetics.HatPickerLobbyUI.IsAnyGalleryOpen
            || MotorBrawl.Online.OnlineMenuUI.IsAnyModalOpen
            || MotorBrawl.Engagement.ProgressionHubUI.IsAnyModalOpen
            || MotorBrawl.HotPotato.MainMenuModeSelectorUI.IsLobbyModePanelFocused
            || DoneButtonManager.IsLaunchingMatchStatic)
            return;

        // Bind Keyboard+Mouse into the first available unjoined bay (sequential so bay slots stay tidy)
        int maxSlots = Mathf.Min(4, playersManager.players.Length);
        for (int i = 0; i < maxSlots; i++)
        {
            if (_slotJoined[i]) continue;
            Transform p = playersManager.GetPlayer(i);
            PlayerInputs pi = p != null ? p.GetComponent<PlayerInputs>() : null;
            if (pi != null && !pi.Inited())
            {
                if (pi.TryBindKeyboardFromOverlayClick())
                    JoinSlot(i);
                return;
            }
        }
    }

    // Update is called once per frame
    void Update()
    {
        if (playersManager == null)
        {
            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            if (pmObj != null) playersManager = pmObj.GetComponent<PlayersManager>();
        }
        if (doneBttnManager == null)
        {
            GameObject dbObj = GameObject.FindGameObjectWithTag("DoneBttnManager");
            if (dbObj != null) doneBttnManager = dbObj.GetComponent<DoneButtonManager>();
        }

        if (canReceiveLocalPlayers && parsecInited)
        {
            canReceiveLocalPlayers = false;
            return;
        }

        if (playersManager == null || playersManager.players == null || !canReceiveLocalPlayers)
            return;

        int maxSlots = Mathf.Min(4, playersManager.players.Length);
        for (int i = 0; i < maxSlots; i++)
        {
            if (_slotJoined[i]) continue;
            Transform p = playersManager.GetPlayer(i);
            PlayerInputs pi = p != null ? p.GetComponent<PlayerInputs>() : null;
            if (pi != null && pi.Inited())
            {
                JoinSlot(i);
                if (playersInited == 1 && parsecButton != null) parsecButton.interactable = true;
            }
        }
    }

    public void SetNewCar()
    {
        // Legacy entry point (Parsec/external): join the first unjoined bay
        for (int i = 0; i < _slotJoined.Length; i++)
        {
            if (!_slotJoined[i])
            {
                JoinSlot(i);
                return;
            }
        }
    }

    private void JoinSlot(int idx)
    {
        if (idx < 0 || idx >= 4 || _slotJoined[idx]) return;
        _slotJoined[idx] = true;
        _slotJoinInFlight[idx] = true;
        RecountJoinedPlayers();

        // Activate Change Color Script for this bay
        if (changeColorManager != null && idx < changeColorManager.childCount)
        {
            ChangeColor cc = changeColorManager.GetChild(idx).GetComponent<ChangeColor>();
            if (cc != null)
            {
                cc.enabled = true;
                cc.EnsureColorAssignedNow();
            }
        }

        if (playersManager != null)
        {
            Transform p = playersManager.GetPlayer(idx);
            PlayerVehicleScript pv = p != null ? p.GetComponent<PlayerVehicleScript>() : null;
            if (pv != null)
            {
                if (pv.bounceScript != null) pv.bounceScript.Activate(new Vector3Int(0, 1, 0));
                if (pv.smokeBoostParticlesMenu != null) pv.smokeBoostParticlesMenu.Play();
            }
        }

        if (_fadeCoroutines[idx] != null)
            StopCoroutine(_fadeCoroutines[idx]);
        _fadeCoroutines[idx] = StartCoroutine(DisappearBlackScreen(idx));
        RefreshCurrPlayerInputsPointer();
    }

    /// <summary>
    /// F-266: Cleanly drops a local player (P2-P4, or a disconnected controller) out of their Lobby bay,
    /// releasing their device, disabling their bay controls, and restoring the dark "PRESS START" screen
    /// so another player can join cleanly without kicking everyone to the Main Menu!
    /// </summary>
    public void DropOutSlot(int idx)
    {
        if (idx < 0 || idx >= 4) return;
        if (!_slotJoined[idx] && !_slotJoinInFlight[idx]) return;

        LastDropoutConsumedFrame = Time.frameCount;
        _slotJoined[idx] = false;
        _slotJoinInFlight[idx] = false;

        if (_fadeCoroutines[idx] != null)
        {
            StopCoroutine(_fadeCoroutines[idx]);
            _fadeCoroutines[idx] = null;
        }

        if (playersManager != null)
        {
            Transform p = playersManager.GetPlayer(idx);
            if (p != null)
            {
                PlayerInputs pi = p.GetComponent<PlayerInputs>();
                if (pi != null) pi.ResetControlData();
                PlayerVehicleScript pv = p.GetComponent<PlayerVehicleScript>();
                if (pv != null && pv.smokeBoostParticlesMenu != null)
                    pv.smokeBoostParticlesMenu.Stop();
            }
        }

        if (changeColorManager != null && idx < changeColorManager.childCount)
        {
            ChangeColor cc = changeColorManager.GetChild(idx).GetComponent<ChangeColor>();
            if (cc != null) cc.enabled = false;
        }

        if (doneBttnManager != null)
        {
            DoneButtonScript btn = doneBttnManager.GetButton(idx);
            if (btn != null) btn.DeactivateForPlayer();
        }

        if (idx < transform.childCount)
        {
            Transform slotDim = transform.GetChild(idx);
            slotDim.gameObject.SetActive(true);
            Image blackScreen = slotDim.GetComponent<Image>();
            if (blackScreen != null)
            {
                blackScreen.color = _capturedOrigColors[idx]
                    ? new Color(_origScreenColors[idx].r, _origScreenColors[idx].g, _origScreenColors[idx].b, Mathf.Max(0.68f, _origScreenColors[idx].a))
                    : new Color(0.025f, 0.015f, 0.065f, 0.68f);
            }
            TextMeshProUGUI text = slotDim.GetComponentInChildren<TextMeshProUGUI>(true);
            if (text != null)
            {
                text.color = _capturedOrigColors[idx] ? _origTextColors[idx] : MotorBrawl.Visuals.CartoonUITheme.SunGold;
            }
        }

        RecountJoinedPlayers();
        if (doneBttnManager != null)
            doneBttnManager.buttonsActive = playersInited;
        RefreshCurrPlayerInputsPointer();

        if (AudioManager.Instance != null)
            AudioManager.Instance.Play_SFX("Click_SFX", 0.65f);
    }

    private void RecountJoinedPlayers()
    {
        int count = 0;
        for (int i = 0; i < _slotJoined.Length; i++)
            if (_slotJoined[i]) count++;
        playersInited = count;
    }

    private void RefreshCurrPlayerInputsPointer()
    {
        currPlayerInputs = null;
        if (playersManager == null || playersManager.players == null) return;
        int maxSlots = Mathf.Min(4, playersManager.players.Length);
        for (int i = 0; i < maxSlots; i++)
        {
            if (!_slotJoined[i])
            {
                Transform p = playersManager.GetPlayer(i);
                currPlayerInputs = p != null ? p.GetComponent<PlayerInputs>() : null;
                return;
            }
        }
    }

    IEnumerator DisappearBlackScreen(int _idx)
    {
        if (_idx >= 0 && _idx < transform.childCount)
        {
            Image blackScreen = transform.GetChild(_idx).GetComponent<Image>();
            if (blackScreen != null)
            {
                TextMeshProUGUI text = blackScreen.GetComponentInChildren<TextMeshProUGUI>(true);
                Color initScreenColor = blackScreen.color;
                Color initTextColor = text != null ? text.color : Color.white;
                if (initScreenColor.a > 0.1f)
                {
                    _origScreenColors[_idx] = initScreenColor;
                    _origTextColors[_idx] = initTextColor;
                    _capturedOrigColors[_idx] = true;
                }

                float timer = 0f, lerpTime = 0.10f;
                while (timer < lerpTime)
                {
                    yield return null;
                    if (!_slotJoined[_idx]) yield break;
                    timer += Time.unscaledDeltaTime;
                    if (blackScreen == null) yield break;
                    float t = Mathf.Clamp01(timer / lerpTime);
                    blackScreen.color = Color.Lerp(initScreenColor, Color.clear, t);
                    if (text != null) text.color = Color.Lerp(initTextColor, Color.clear, t);
                }
                if (blackScreen != null) blackScreen.gameObject.SetActive(false);
            }
        }

        // F-266: Crisp 0.22s post-fade settle (replaces sluggish 0.8s gap) + release-armed Ready activation!
        yield return new WaitForSecondsRealtime(0.22f);
        if (!_slotJoined[_idx])
        {
            _slotJoinInFlight[_idx] = false;
            _fadeCoroutines[_idx] = null;
            yield break;
        }

        _slotJoinInFlight[_idx] = false;
        _fadeCoroutines[_idx] = null;
        RecountJoinedPlayers();
        if (doneBttnManager != null)
        {
            doneBttnManager.buttonsActive = playersInited;
            DoneButtonScript btn = doneBttnManager.GetButton(_idx);
            if (btn != null) btn.ActivateForPlayer();
        }
    }
}
