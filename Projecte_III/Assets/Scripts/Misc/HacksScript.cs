using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class HacksScript : MonoBehaviour
{
    [SerializeField] VehicleTriggerAndCollisionEvents[] players;
    private RoundManager roundManager;

    // Start is called before the first frame update
    void Start()
    {
#if !UNITY_EDITOR && !DEVELOPMENT_BUILD
        enabled = false;
        return;
#endif
        GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
        PlayersManager _players = pmObj != null ? pmObj.GetComponent<PlayersManager>() : null;
        GameObject rmObj = GameObject.Find("RoundManager");
        if (rmObj != null) roundManager = rmObj.GetComponent<RoundManager>();

        if (_players == null || _players.players == null)
        {
            players = new VehicleTriggerAndCollisionEvents[0];
            return;
        }

        int count = Mathf.Clamp(_players.numOfPlayers, 0, _players.players.Length);
        players = new VehicleTriggerAndCollisionEvents[count];

        for (int i = 0; i < count; i++)
        {
            Transform p = _players.GetPlayer(i);
            players[i] = p != null ? p.GetComponent<VehicleTriggerAndCollisionEvents>() : null;
        }
    }

    // Update is called once per frame
    void Update()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (players == null) return;
        Hacks();
#endif
    }

    private void InfiniteLifes()
    {
        for (int i = 0; i < players.Length; i++)
        {
            if (players[i] == null) continue;
            players[i].infiniteLifes = !players[i].infiniteLifes;
        }
    }

    private void Hacks()
    {
        if (Input.GetKeyDown(KeyCode.F1))
        {
            InfiniteLifes();
        }
        else if (Input.GetKeyDown(KeyCode.F2))
        {
            for (int i = 0; i < players.Length; i++)
            {
                if (players[i] == null) continue;
                var m = players[i].GetComponent<PlayerThrowPlunger>();
                if (m != null) m.SetPlungerModifier();
            }
        }
        else if (Input.GetKeyDown(KeyCode.F3))
        {
            for (int i = 0; i < players.Length; i++)
            {
                if (players[i] == null) continue;
                var m = players[i].GetComponent<Spatula>();
                if (m != null) m.SetSpatulaModifier();
            }
        }
        else if (Input.GetKeyDown(KeyCode.F4))
        {
            for (int i = 0; i < players.Length; i++)
            {
                if (players[i] == null) continue;
                var m = players[i].GetComponent<PlayerOilGun>();
                if (m != null) m.SetOilGunModifier();
            }
        }
        else if (Input.GetKeyDown(KeyCode.F5))
        {
            for (int i = 0; i < players.Length; i++)
            {
                if (players[i] == null) continue;
                var m = players[i].GetComponent<PlayerPaintGun>();
                if (m != null) m.SetPaintGunModifier();
            }
        }
        else if (Input.GetKeyDown(KeyCode.F6))
        {
            for (int i = 0; i < players.Length; i++)
            {
                if (players[i] == null) continue;
                var m = players[i].GetComponent<SaltoBomba>();
                if (m != null) m.SetSaltoBombaModifier();
            }
        }
        else if (Input.GetKeyDown(KeyCode.F7))
        {
            for (int i = 0; i < players.Length; i++)
            {
                if (players[i] == null) continue;
                var m = players[i].GetComponent<BoostModifierScript>();
                if (m != null) m.SetBoostModifier();
            }
        }
        else if (Input.GetKeyDown(KeyCode.F8) && roundManager != null)
        {
            if (roundManager.roundFinished)
            {
                if (roundManager.WinnerUI != null) roundManager.WinnerUI.SetActive(false);
                roundManager.StopTimescale();
            }

            roundManager.enabled = !roundManager.enabled;
        }
    }

}
