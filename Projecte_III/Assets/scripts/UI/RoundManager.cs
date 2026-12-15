using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using static RandomModifierGet;

public class RoundManager : MonoBehaviour
{
    public static event System.Action<int> OnRoundFinished;

    [SerializeField] internal GameObject WinnerUI;
    [SerializeField] TextMeshProUGUI WinnerText;
    [SerializeField] GameObject inGameMenu;
    private PlayersManager playersManager;
    private int _carsAlive;
    internal bool roundFinished;
    internal int playerWinner;
    private InitPlayerManager initPos;
    IEnumerator coroutine;

    void Start()
    {
        coroutine = StopTime();
        initPos = GameObject.FindGameObjectWithTag("InitPos").GetComponent<InitPlayerManager>();
        playersManager = GameObject.FindGameObjectWithTag("PlayersManager").GetComponent<PlayersManager>();
    }

    void Update()
    {
        _carsAlive = CheckPlayersAlive();
        if(playersManager.numOfPlayers > 1 && _carsAlive == 1 && !roundFinished)
        {
            playerWinner = GetPlayerWinner();
            WinnerUI.SetActive(true);
            WinnerText.text = "Player "+ (playerWinner + 1) + " Wins!";
            inGameMenu.SetActive(false);
            StartCoroutine(coroutine);
            roundFinished = true;
            OnRoundFinished?.Invoke(playerWinner);
        }
        else if(_carsAlive == 2 && playersManager.numOfPlayers > 2)
        {
            AudioManager.Instance.OST_AudioSource.pitch = 1.2f;
        }
    }

    public void FinishRoundWithWinner(int winnerId, string customHeadline = null)
    {
        if (roundFinished) return;
        playerWinner = winnerId;
        if (WinnerUI != null) WinnerUI.SetActive(true);
        if (WinnerText != null)
            WinnerText.text = string.IsNullOrEmpty(customHeadline)
                ? "Player " + (playerWinner + 1) + " Wins!"
                : customHeadline;
        if (inGameMenu != null) inGameMenu.SetActive(false);
        if (coroutine != null) StartCoroutine(coroutine);
        roundFinished = true;
        OnRoundFinished?.Invoke(playerWinner);
    }

    public void StopTimescale()
    {
        if (coroutine != null)
            StopCoroutine(coroutine);
        Time.timeScale = 1;
    }

    int CheckPlayersAlive()
    {
        if (playersManager == null || playersManager.players == null) return 0;
        int carsAlive = 0;
        // F-141: Scan all slots (not truncated at numOfPlayers) so non-contiguous Online slots (e.g. P1 + P3) count!
        int limit = Mathf.Min(4, playersManager.players.Length);
        for (int i = 0; i < limit; i++)
        {
            Transform p = playersManager.GetPlayer(i);
            if (p == null || p.parent == null) continue;
            PlayerVehicleScript pv = p.GetComponent<PlayerVehicleScript>();
            if (pv != null && p.parent.gameObject.activeSelf && pv.lifes > 0)
                carsAlive++;
        }
        return carsAlive;
    }

    int GetPlayerWinner()
    {
        if (playersManager == null || playersManager.players == null) return 0;
        int limit = Mathf.Min(4, playersManager.players.Length);
        for (int i = 0; i < limit; i++)
        {
            Transform p = playersManager.GetPlayer(i);
            if (p == null || p.parent == null) continue;
            PlayerVehicleScript pv = p.GetComponent<PlayerVehicleScript>();
            if (pv != null && p.parent.gameObject.activeSelf && pv.lifes > 0)
                return i;
        }
        return 0;
    }


    IEnumerator StopTime()
    {
        float timer = 0.0f, maxTime = 1.0f;
        //float stopSpeed = 0.5f;
        while(Time.timeScale > 0.1f)
        {
            yield return new WaitForEndOfFrame();
            //Time.timeScale -= stopSpeed * Time.deltaTime;
            timer += Time.deltaTime;
            Time.timeScale = Mathf.Lerp(1, 0, timer / maxTime);
        }
        Time.timeScale = 0.0f;
    }

}
