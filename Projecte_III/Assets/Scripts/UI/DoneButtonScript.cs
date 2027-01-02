using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class DoneButtonScript : MonoBehaviour
{
    public static int LastUnreadyConsumedFrame { get; private set; } = -1;

    [SerializeField] internal bool isActive = false;
    [SerializeField] int playerId;

    internal bool isReady = false;
    PlayersManager playersManager;
    PlayerInputs playerInputs;
    DoneButtonManager bttnManager;
    Image buttonImage;
    TextMeshProUGUI buttonLabel;
    Color savedBttnImgColor = Color.white;
    bool startPressed = false;
    bool _wasActiveLastFrame = false;
    bool _waitReadyRelease = false;
    bool _prevDeclineHeld = false;
    float _activatedUnscaledTime = -10f;
    Coroutine _lerpCoroutine;

    public int PlayerId => playerId;

    // Start is called before the first frame update
    void Start()
    {
        ResolveReferences();
        bttnManager = GetComponentInParent<DoneButtonManager>();
        buttonImage = GetComponent<Image>();
        if (buttonImage != null) savedBttnImgColor = buttonImage.color;
        buttonLabel = GetComponentInChildren<TextMeshProUGUI>(true);

        Button btn = GetComponent<Button>();
        if (btn != null)
        {
            Navigation nav = btn.navigation;
            nav.mode = Navigation.Mode.None;
            btn.navigation = nav;
        }
        RefreshReadyLabel();
    }

    private void ResolveReferences()
    {
        if (playersManager != null && playerInputs != null) return;
        GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
        if (pmObj != null)
        {
            playersManager = pmObj.GetComponent<PlayersManager>();
            if (playersManager != null && playersManager.players != null && playerId >= 0 && playerId < playersManager.players.Length)
            {
                Transform p = playersManager.GetPlayer(playerId);
                if (p != null) playerInputs = p.GetComponent<PlayerInputs>();
            }
        }
    }

    public void ActivateForPlayer()
    {
        ResolveReferences();
        isActive = true;
        isReady = false;
        _wasActiveLastFrame = true;
        _activatedUnscaledTime = Time.unscaledTime;
        // F-266: Require full release of Start/Enter after joining so pressing Start to join
        // can NEVER auto-ready the player on the same button press!
        _waitReadyRelease = true;
        startPressed = true;
        _prevDeclineHeld = playerInputs != null && playerInputs.MenuDecline;
        if (buttonImage != null) buttonImage.color = savedBttnImgColor;
        RefreshReadyLabel();
    }

    public void DeactivateForPlayer()
    {
        isActive = false;
        isReady = false;
        _wasActiveLastFrame = false;
        _waitReadyRelease = false;
        startPressed = false;
        _prevDeclineHeld = false;
        if (_lerpCoroutine != null)
        {
            StopCoroutine(_lerpCoroutine);
            _lerpCoroutine = null;
        }
        if (buttonImage != null) buttonImage.color = savedBttnImgColor;
        RefreshReadyLabel();
    }

    private bool IsReadyTriggerHeld()
    {
        if (playerInputs == null || !playerInputs.Inited()) return false;
        // F-266: On Gamepad, ONLY Start toggles Ready — NEVER A / buttonSouth (MenuAccept)!
        // Keyboard players toggle Ready via Enter / Space (MenuAccept) or Start.
        if (playerInputs.UsesKeyboard())
            return playerInputs.Start || playerInputs.MenuAccept;
        return playerInputs.Start;
    }

    // Update is called once per frame
    void Update()
    {
        ResolveReferences();
        if (playersManager == null || playerInputs == null) return;

        // Detect external activation (e.g. direct field set in scene/tests) and arm release guard cleanly
        if (isActive && !_wasActiveLastFrame)
        {
            _wasActiveLastFrame = true;
            _activatedUnscaledTime = Time.unscaledTime;
            _waitReadyRelease = IsReadyTriggerHeld();
            startPressed = _waitReadyRelease;
            _prevDeclineHeld = playerInputs.MenuDecline;
            RefreshReadyLabel();
        }
        else if (!isActive && _wasActiveLastFrame)
        {
            _wasActiveLastFrame = false;
            _waitReadyRelease = false;
            startPressed = false;
            _prevDeclineHeld = false;
            RefreshReadyLabel();
        }

        if (MotorBrawl.Cosmetics.HatPickerLobbyUI.IsAnyGalleryOpen
            || MotorBrawl.Online.OnlineMenuUI.IsAnyModalOpen
            || MotorBrawl.Engagement.ProgressionHubUI.IsAnyModalOpen
            || MotorBrawl.HotPotato.MainMenuModeSelectorUI.IsLobbyModePanelFocused
            || MotorBrawl.Online.OnlineChatUI.IsTypingChat
            || MotorBrawl.Online.OnlineChatUI.WasClosedThisFrame
            || MotorBrawl.Cosmetics.HatPickerLobbyUI.LastGalleryClosedFrame >= Time.frameCount - 1
            || MotorBrawl.Online.OnlineMenuUI.LastModalClosedFrame >= Time.frameCount - 1
            || MotorBrawl.Engagement.ProgressionHubUI.LastModalClosedFrame >= Time.frameCount - 1
            || MotorBrawl.HotPotato.MainMenuModeSelectorUI.LastLobbyModeClosedFrame >= Time.frameCount - 1)
        {
            // F-268 (#11): Latch held Ready triggers across modal/Mode-Bar close so pressing Start to
            // close the Lobby Mode Bar (or Enter/Space to close a modal) NEVER leaks into SetReady()!
            if (IsReadyTriggerHeld())
            {
                startPressed = true;
                _waitReadyRelease = true;
            }
            _prevDeclineHeld = playerInputs.MenuDecline;
            return;
        }

        if (isActive && playersManager.gameMode == PlayersManager.GameModes.MULTI_LOCAL)
        {
            bool readyHeld = IsReadyTriggerHeld();
            bool declineHeld = playerInputs.MenuDecline;

            // F-266: Pressing B (or Escape on keyboard) while Ready cleanly cancels Ready instead of leaving Lobby!
            if (isReady && declineHeld && !_prevDeclineHeld)
            {
                _prevDeclineHeld = true;
                LastUnreadyConsumedFrame = Time.frameCount;
                SetReadyState(false);
                if (AudioManager.Instance != null)
                    AudioManager.Instance.Play_SFX("Click_SFX", 0.7f);
                return;
            }
            _prevDeclineHeld = declineHeld;

            if (_waitReadyRelease)
            {
                if (!readyHeld)
                {
                    _waitReadyRelease = false;
                    startPressed = false;
                }
                return;
            }

            if (Time.unscaledTime - _activatedUnscaledTime < 0.18f)
            {
                if (readyHeld) startPressed = true;
                return;
            }

            if (readyHeld && !startPressed)
            {
                startPressed = true;
                SetReady();
            }
            else if (!readyHeld && startPressed)
            {
                startPressed = false;
            }
        }
    }

    public void SetReadyByClick()
    {
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject)
            EventSystem.current.SetSelectedGameObject(null);

        if (isActive
            && !MotorBrawl.Cosmetics.HatPickerLobbyUI.IsAnyGalleryOpen
            && !MotorBrawl.Online.OnlineMenuUI.IsAnyModalOpen
            && !MotorBrawl.Engagement.ProgressionHubUI.IsAnyModalOpen
            && !MotorBrawl.HotPotato.MainMenuModeSelectorUI.IsLobbyModePanelFocused)
        {
            SetReady();
        }
    }

    public void SetReady()
    {
        SetReadyState(!isReady);
    }

    public void SetReadyState(bool ready)
    {
        if (isReady == ready) return;
        isReady = ready;
        if (_lerpCoroutine != null)
        {
            StopCoroutine(_lerpCoroutine);
            _lerpCoroutine = null;
        }
        if (isReady)
        {
            if (AudioManager.Instance != null)
                AudioManager.Instance.Play_SFX("Engine_Ignition_SFX 1", Random.Range(0.88f, 1.12f));
            Color target = bttnManager != null ? bttnManager.selectedBttnImgColor : Color.green;
            _lerpCoroutine = StartCoroutine(LerpBttnImgColor(target));
        }
        else
        {
            _lerpCoroutine = StartCoroutine(LerpBttnImgColor(savedBttnImgColor));
        }
        RefreshReadyLabel();
    }

    private void RefreshReadyLabel()
    {
        if (buttonLabel == null)
            buttonLabel = GetComponentInChildren<TextMeshProUGUI>(true);
        if (buttonLabel == null) return;
        string raw = isReady ? "READY!" : "PRESS START";
        buttonLabel.text = MotorBrawl.Core.LocalizationManager.TranslateText(raw);
    }

    public IEnumerator LerpBttnImgColor(Color _targetColor)
    {
        if (buttonImage == null) yield break;
        Color initColor = buttonImage.color;
        float timer = 0f, maxTime = 0.05f;
        while (timer < maxTime)
        {
            yield return null;
            timer += Time.unscaledDeltaTime;
            if (buttonImage == null) yield break;
            buttonImage.color = Color.Lerp(initColor, _targetColor, Mathf.Clamp01(timer / maxTime));
        }
        if (buttonImage != null)
            buttonImage.color = _targetColor;
        _lerpCoroutine = null;
    }
}
