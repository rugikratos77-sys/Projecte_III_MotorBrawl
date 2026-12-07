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
        int playersNum = pmObj != null ? pmObj.GetComponent<PlayersManager>().numOfPlayers : playerHud.Length;
        playersNum = Mathf.Clamp(playersNum, 1, playerHud.Length);

        for (int i = 0; i < playerHud.Length; i++)
        {
            playerHud[i] = transform.GetChild(i).GetComponent<PlayersHUD>();
            if (playerHud[i] == null) continue;
            playerHud[i].id = i;
            // F-028: Show active slots (0..playersNum-1) and hide unused slots cleanly WITHOUT shifting
            // active cards off-screen (old +700/+500/+200 horizontal shift pushed vertical right-side cards off-screen!).
            playerHud[i].gameObject.SetActive(i < playersNum);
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
