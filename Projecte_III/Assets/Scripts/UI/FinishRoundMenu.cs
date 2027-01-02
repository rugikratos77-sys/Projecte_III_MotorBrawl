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
        if (UnityEngine.EventSystems.EventSystem.current != null)
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
        UpdateOnlineButtonLabels();
    }

    void Start()
    {
        inputs = GetComponent<GlobalMenuInputs>();

        buttons = new Button[(int)FinishMenuButtons.COUNT];
        Transform panel = transform.childCount > 0 ? transform.GetChild(0) : null;
        if (panel != null)
        {
            Transform nextBtn = panel.Find("NextRoundButton");
            if (nextBtn != null) buttons[(int)FinishMenuButtons.NEXT_ROUND] = nextBtn.GetComponent<Button>();
            Transform exitBtn = panel.Find("ExitButton");
            if (exitBtn != null) buttons[(int)FinishMenuButtons.EXIT] = exitBtn.GetComponent<Button>();
        }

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
            if (idx >= 0 && idx < buttons.Length && buttons[idx] != null)
                buttons[idx].onClick.Invoke();
        }
    }

    void SetButtonColor(int lastIdx, int currIdx)
    {
        if (buttons == null) return;
        if (lastIdx >= 0 && lastIdx < buttons.Length && buttons[lastIdx] != null)
        {
            Image lastImg = buttons[lastIdx].GetComponent<Image>();
            if (lastImg != null) lastImg.color = baseColor;
        }
        if (currIdx >= 0 && currIdx < buttons.Length && buttons[currIdx] != null)
        {
            Image currImg = buttons[currIdx].GetComponent<Image>();
            if (currImg != null) currImg.color = hoverColor;
        }
    }

    void ResetButtonColors()
    {
        if (buttons == null) return;
        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i] == null) continue;
            Image img = buttons[i].GetComponent<Image>();
            if (img != null) img.color = baseColor;
        }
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
        MotorBrawl.Core.TournamentSession.EndTournament();
        PlayerInputs.ClearSavedLocalBindings();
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
