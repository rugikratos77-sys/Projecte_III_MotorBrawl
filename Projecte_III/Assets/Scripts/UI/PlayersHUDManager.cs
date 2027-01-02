using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlayersHUDManager : MonoBehaviour
{
    PlayersHUD[] playerHud;

    [SerializeField] Transform camLimit;

    // Start is called before the first frame update
    void Start()
    {
        playerHud = new PlayersHUD[transform.childCount];
        GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
        PlayersManager pm = pmObj != null ? pmObj.GetComponent<PlayersManager>() : null;
        int playersNum = pm != null ? pm.numOfPlayers : playerHud.Length;
        playersNum = Mathf.Clamp(playersNum, 1, playerHud.Length);
        var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
        bool useActualSlotState = pm != null && pm.players != null
            && ((onlineNet != null && onlineNet.IsOnlineSessionActive) || pm.HasExplicitLocalSlotLayout);

        for (int i = 0; i < playerHud.Length; i++)
        {
            playerHud[i] = transform.GetChild(i).GetComponent<PlayersHUD>();
            if (playerHud[i] == null) continue;
            playerHud[i].id = i;
            // F-028 / F-141 / F-266: Show active slots cleanly without shifting off-screen; respect
            // actual active slot roots (both humans and AI bots, including non-contiguous P1 + P3!) in Online & Local MP!
            bool slotActive = useActualSlotState
                ? (i < pm.players.Length && pm.GetPlayer(i) != null && pm.GetPlayer(i).parent != null && pm.GetPlayer(i).parent.gameObject.activeSelf)
                : (i < playersNum);
            playerHud[i].gameObject.SetActive(slotActive);
        }

        // Re-apply clean cartoon Arena HUD positioning after TutorialWindow activates PlayersHUDManager
        MotorBrawl.Visuals.SceneUIBeautifier.BeautifyArenaHUDNow();
    }

    public PlayersHUD GetPlayerHUD(int _idx)
    {
        if (playerHud == null || playerHud.Length == 0)
        {
            playerHud = new PlayersHUD[transform.childCount];
            for (int i = 0; i < playerHud.Length; i++)
            {
                playerHud[i] = transform.GetChild(i).GetComponent<PlayersHUD>();
                if (playerHud[i] != null) playerHud[i].id = i;
            }
        }
        if (_idx < 0 || _idx >= playerHud.Length) return null;
        return playerHud[_idx];
    }

    public int[] GetPlayerLifes()
    {
        if (playerHud == null || playerHud.Length == 0)
            GetPlayerHUD(0);

        int[] lifes = new int[playerHud.Length];

        for (int i = 0; i < lifes.Length; i++)
        {
            lifes[i] = (playerHud[i] != null && playerHud[i].gameObject.activeSelf)
                ? playerHud[i].GetLifes()
                : 0;
        }

        return lifes;
    }

    public Transform GetCamLimit()
    {
        return camLimit;
    }
}
