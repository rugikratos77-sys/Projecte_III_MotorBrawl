using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class DoneButtonScript : MonoBehaviour
{
    [SerializeField] internal bool isActive = false;
    [SerializeField] int playerId;

    internal bool isReady = false;
    PlayersManager playersManager;
    PlayerInputs playerInputs;
    DoneButtonManager bttnManager;
    Image buttonImage;
    Color savedBttnImgColor = Color.white;
    bool startPressed = false;
    Coroutine _lerpCoroutine;

    // Start is called before the first frame update
    void Start()
    {
        GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
        if (pmObj != null)
        {
            playersManager = pmObj.GetComponent<PlayersManager>();
            Transform p = playersManager != null ? playersManager.GetPlayer(playerId) : null;
            if (p != null) playerInputs = p.GetComponent<PlayerInputs>();
        }
        bttnManager = GetComponentInParent<DoneButtonManager>();
        buttonImage = GetComponent<Image>();
        if (buttonImage != null) savedBttnImgColor = buttonImage.color;
    }

    // Update is called once per frame
    void Update()
    {
        if (playersManager == null || playerInputs == null)
        {
            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            if (pmObj != null)
            {
                playersManager = pmObj.GetComponent<PlayersManager>();
                if (playersManager != null && playersManager.players != null && playerId < playersManager.players.Length)
                {
                    Transform p = playersManager.GetPlayer(playerId);
                    if (p != null) playerInputs = p.GetComponent<PlayerInputs>();
                }
            }
            if (playersManager == null || playerInputs == null) return;
        }

        if (MotorBrawl.Cosmetics.HatPickerLobbyUI.IsAnyGalleryOpen
            || MotorBrawl.Online.OnlineMenuUI.IsAnyModalOpen
            || MotorBrawl.Engagement.ProgressionHubUI.IsAnyModalOpen
            || MotorBrawl.HotPotato.MainMenuModeSelectorUI.IsLobbyModePanelFocused
            || MotorBrawl.Cosmetics.HatPickerLobbyUI.LastGalleryClosedFrame >= Time.frameCount - 1
            || MotorBrawl.Online.OnlineMenuUI.LastModalClosedFrame >= Time.frameCount - 1
            || MotorBrawl.Engagement.ProgressionHubUI.LastModalClosedFrame >= Time.frameCount - 1
            || MotorBrawl.HotPotato.MainMenuModeSelectorUI.LastLobbyModeClosedFrame >= Time.frameCount - 1)
            return;

        if (isActive && playersManager.gameMode == PlayersManager.GameModes.MULTI_LOCAL)
        {
            if ((playerInputs.Start || playerInputs.MenuAccept) && !startPressed)
            {
                startPressed = true;
                SetReady();
            }
            else if (!playerInputs.Start && !playerInputs.MenuAccept && startPressed)
            {
                startPressed = false;
            }

        }

    }


    public void SetReadyByClick()
    {
        if (isActive && !MotorBrawl.Cosmetics.HatPickerLobbyUI.IsAnyGalleryOpen && !MotorBrawl.Online.OnlineMenuUI.IsAnyModalOpen && !MotorBrawl.Engagement.ProgressionHubUI.IsAnyModalOpen)
        {
            SetReady();
        }
    }
    public void SetReady()
    {
        isReady = !isReady;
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
