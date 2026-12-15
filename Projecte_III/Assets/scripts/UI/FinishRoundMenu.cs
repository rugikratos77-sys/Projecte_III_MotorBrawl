using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class FinishRoundMenu : MonoBehaviour
{
    public enum FinishMenuButtons { NEXT_ROUND, EXIT, COUNT }

    [SerializeField] RoundManager roundManager;
    [SerializeField] Color baseColor, hoverColor;

    Button[] buttons;
    GlobalMenuInputs inputs;

    int idx = 0;
    float _enabledUnscaledTime;
    bool _transitioning;

    private void OnEnable()
    {
        _enabledUnscaledTime = Time.unscaledTime;
        _transitioning = false;
        UpdateOnlineButtonLabels();
    }

    void Start()
    {
        inputs = GetComponent<GlobalMenuInputs>();

        buttons = new Button[(int)FinishMenuButtons.COUNT];
        buttons[(int)FinishMenuButtons.NEXT_ROUND] = transform.GetChild(0).Find("NextRoundButton").GetComponent<Button>();
        buttons[(int)FinishMenuButtons.EXIT] = transform.GetChild(0).Find("ExitButton").GetComponent<Button>();

        ResetButtonColors();
        SetButtonColor(0, idx);
        UpdateOnlineButtonLabels();
    }

    private void UpdateOnlineButtonLabels()
    {
        var net = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
        if (net == null || !net.IsOnlineSessionActive) return;

        Transform panel = transform.childCount > 0 ? transform.GetChild(0) : null;
        Transform nextBtn = panel != null ? panel.Find("NextRoundButton") : null;
        if (nextBtn == null) return;

        TMPro.TextMeshProUGUI tmp = nextBtn.GetComponentInChildren<TMPro.TextMeshProUGUI>(true);
        if (tmp != null)
            tmp.text = net.IsClientOnly ? "WAITING FOR HOST..." : "RETURN TO LOBBY";
    }

    void Update()
    {
        if (_transitioning || inputs == null || buttons == null) return;

        int lastIdx = idx;
        if (inputs.UpPressed)
        {
            idx--;
            if (idx < 0) idx = buttons.Length - 1;
            SetButtonColor(lastIdx, idx);
            if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("Hover_SFX");
        }
        else if (inputs.DownPressed)
        {
            idx++;
            if (idx >= buttons.Length) idx = 0;
            SetButtonColor(lastIdx, idx);
            if (AudioManager.Instance != null) AudioManager.Instance.Play_SFX("Hover_SFX");
        }
        else if (inputs.AcceptPressed && (Time.unscaledTime - _enabledUnscaledTime >= 0.45f))
        {
            buttons[idx].onClick.Invoke();
        }
    }

    void SetButtonColor(int lastIdx, int currIdx)
    {
        buttons[lastIdx].GetComponent<Image>().color = baseColor;
        buttons[currIdx].GetComponent<Image>().color = hoverColor;
    }

    void ResetButtonColors()
    {
        for (int i = 0; i < buttons.Length; i++)
            buttons[i].GetComponent<Image>().color = baseColor;
    }

    public void HoverSound()
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.Play_SFX("Hover_SFX");
    }

    public void ExitButton()
    {
        if (_transitioning) return;
        _transitioning = true;
        MotorBrawl.Core.CampaignSession.ExitCampaign(openCampaignModalNext: false);
        // F-141: Disconnect active Online session cleanly before leaving Victory screen to Main Menu!
        var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
        if (onlineNet != null && onlineNet.IsOnlineSessionActive)
            onlineNet.Disconnect();

        if (AudioManager.Instance != null)
            AudioManager.Instance.Play_SFX("Click_SFX");

        if (roundManager != null) roundManager.StopTimescale();
        Time.timeScale = 1.0f;

        try
        {
            ParsecStreamFull streamer = Camera.main != null ? Camera.main.GetComponent<ParsecStreamFull>() : null;
            if (streamer != null)
            {
                streamer.StopParsec();
                PlayerManager[] players = FindObjectsOfType<PlayerManager>();
                for (int i = 0; i < players.Length; i++)
                    Destroy(players[i].gameObject);
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[FinishRoundMenu] Ignored Parsec stop error: {ex.Message}");
        }

        GameObject sceneMgr = GameObject.FindGameObjectWithTag("SceneManager");
        LoadSceneManager lsm = sceneMgr != null ? sceneMgr.GetComponent<LoadSceneManager>() : null;
        if (lsm != null) lsm.ChangeScene("Menu");
        else SceneManager.LoadScene("Menu");
    }

    public void ResetGame()
    {
        if (_transitioning) return;

        // F-041: Keep Online Host & all connected Clients synced across post-match Lobby return!
        var net = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
        if (net != null && net.IsOnlineSessionActive)
        {
            if (net.IsClientOnly)
            {
                // Client waits for Host's authoritative MsgReturnToLobby so the room stays connected seamlessly.
                if (AudioManager.Instance != null)
                    AudioManager.Instance.Play_SFX("Hover_SFX");
                return;
            }

            if (net.IsHost)
            {
                _transitioning = true;
                if (AudioManager.Instance != null)
                    AudioManager.Instance.Play_SFX("Click_SFX");
                if (roundManager != null) roundManager.StopTimescale();
                Time.timeScale = 1.0f;
                net.HostReturnToLobby();
                return;
            }
        }

        _transitioning = true;

        if (AudioManager.Instance != null)
            AudioManager.Instance.Play_SFX("Click_SFX");

        if (roundManager != null) roundManager.StopTimescale();
        Time.timeScale = 1.0f;

        GameObject sceneMgr = GameObject.FindGameObjectWithTag("SceneManager");
        LoadSceneManager lsm = sceneMgr != null ? sceneMgr.GetComponent<LoadSceneManager>() : null;
        if (lsm != null) lsm.ChangeScene("Current Building Scene");
        else SceneManager.LoadScene("Current Building Scene");
    }
}
