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
    private Coroutine _stopTimeCoroutine;
    private PlayerVehicleScript[] _cachedVehicles;
    private int _lastAliveSlot = 0;
    private bool _sawAnyAliveCar = false;

    void Start()
    {
        GameObject initObj = GameObject.FindGameObjectWithTag("InitPos");
        if (initObj != null) initPos = initObj.GetComponent<InitPlayerManager>();
        GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
        if (pmObj != null) playersManager = pmObj.GetComponent<PlayersManager>();
        CacheVehicles();
    }

    private void CacheVehicles()
    {
        if (playersManager == null || playersManager.players == null) return;
        int len = Mathf.Min(4, playersManager.players.Length);
        if (_cachedVehicles == null || _cachedVehicles.Length != len)
            _cachedVehicles = new PlayerVehicleScript[len];
        for (int i = 0; i < len; i++)
        {
            Transform p = playersManager.GetPlayer(i);
            _cachedVehicles[i] = p != null ? p.GetComponent<PlayerVehicleScript>() : null;
        }
    }

    void Update()
    {
        if (playersManager == null) return;

        var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
        if (onlineNet != null && onlineNet.IsClientOnly)
            return;

        _carsAlive = CheckPlayersAlive();
        if (_carsAlive > 0)
            _sawAnyAliveCar = true;

        if (playersManager.numOfPlayers > 1 && !roundFinished && (_carsAlive == 1 || (_carsAlive == 0 && _sawAnyAliveCar)))
        {
            int winner = _carsAlive == 1 ? GetPlayerWinner() : _lastAliveSlot;
            FinishRoundWithWinner(winner);
        }
        else if (_carsAlive == 2 && playersManager.numOfPlayers > 2)
        {
            if (AudioManager.Instance != null && AudioManager.Instance.OST_AudioSource != null)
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
        if (_stopTimeCoroutine != null)
            StopCoroutine(_stopTimeCoroutine);
        _stopTimeCoroutine = StartCoroutine(StopTime());
        roundFinished = true;
        OnRoundFinished?.Invoke(playerWinner);
    }

    public void StopTimescale()
    {
        if (_stopTimeCoroutine != null)
        {
            StopCoroutine(_stopTimeCoroutine);
            _stopTimeCoroutine = null;
        }
        Time.timeScale = 1f;
    }

    int CheckPlayersAlive()
    {
        if (playersManager == null || playersManager.players == null) return 0;
        int limit = Mathf.Min(4, playersManager.players.Length);
        if (_cachedVehicles == null || _cachedVehicles.Length != limit)
            CacheVehicles();

        int carsAlive = 0;
        // F-141: Scan all slots (not truncated at numOfPlayers) so non-contiguous Online slots (e.g. P1 + P3) count!
        for (int i = 0; i < limit; i++)
        {
            Transform p = playersManager.GetPlayer(i);
            if (p == null || p.parent == null) continue;
            PlayerVehicleScript pv = _cachedVehicles != null ? _cachedVehicles[i] : p.GetComponent<PlayerVehicleScript>();
            if (pv == null)
            {
                pv = p.GetComponent<PlayerVehicleScript>();
                if (_cachedVehicles != null) _cachedVehicles[i] = pv;
            }
            if (pv != null && p.parent.gameObject.activeSelf && pv.lifes > 0)
            {
                carsAlive++;
                _lastAliveSlot = i;
            }
        }
        return carsAlive;
    }

    int GetPlayerWinner()
    {
        if (playersManager == null || playersManager.players == null) return _lastAliveSlot;
        int limit = Mathf.Min(4, playersManager.players.Length);
        for (int i = 0; i < limit; i++)
        {
            Transform p = playersManager.GetPlayer(i);
            if (p == null || p.parent == null) continue;
            PlayerVehicleScript pv = (_cachedVehicles != null && i < _cachedVehicles.Length && _cachedVehicles[i] != null)
                ? _cachedVehicles[i]
                : p.GetComponent<PlayerVehicleScript>();
            if (pv != null && p.parent.gameObject.activeSelf && pv.lifes > 0)
                return i;
        }
        return _lastAliveSlot;
    }

    IEnumerator StopTime()
    {
        float timer = 0.0f, maxTime = 1.0f;
        while (timer < maxTime && Time.timeScale > 0.05f)
        {
            yield return null;
            timer += Time.unscaledDeltaTime;
            Time.timeScale = Mathf.Lerp(1f, 0f, Mathf.Clamp01(timer / maxTime));
        }
        Time.timeScale = 0.0f;
        _stopTimeCoroutine = null;
    }

}
