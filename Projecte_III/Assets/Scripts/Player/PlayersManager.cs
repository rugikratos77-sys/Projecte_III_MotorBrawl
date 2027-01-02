using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class PlayersManager : MonoBehaviour
{
    public enum GameModes { MONO, MULTI_LOCAL /*, MULTI_ONLINE*/ };
    public GameModes gameMode = GameModes.MONO;

    public int numOfPlayers = 1;
    //public int numOfIAs = 0;
    public Transform[] players;
    //[SerializeField] Transform[] modifiers;
    bool sceneLoaded = false;
    internal bool HasExplicitLocalSlotLayout = false;


    // Start is called before the first frame update
    void Awake()
    {
        // F-266: Never allow two DontDestroyOnLoad PlayersManagers (8 stacked cars!) when returning
        // to Current Building Scene directly via SceneManager.LoadScene (e.g. SCRAP / Tournament / Menu).
        PlayersManager[] existing = FindObjectsOfType<PlayersManager>(true);
        for (int i = 0; i < existing.Length; i++)
        {
            PlayersManager other = existing[i];
            if (other == null || other == this) continue;
            other.tag = "Untagged";
            for (int c = 0; c < other.transform.childCount; c++)
            {
                PlayerData pd = other.transform.GetChild(c).GetComponent<PlayerData>();
                if (pd != null) SceneManager.sceneLoaded -= pd.OnSceneLoaded;
            }
            SceneManager.sceneLoaded -= other.OnSceneLoaded;
            other.gameObject.SetActive(false);
            Destroy(other.gameObject);
        }

        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }
    public void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name.Contains("Menu"))
        {
            // F-266: Destroy stale persisted PlayersManager whenever returning to Main Menu cleanly
            tag = "Untagged";
            for (int c = 0; c < transform.childCount; c++)
            {
                PlayerData pd = transform.GetChild(c).GetComponent<PlayerData>();
                if (pd != null) SceneManager.sceneLoaded -= pd.OnSceneLoaded;
            }
            SceneManager.sceneLoaded -= OnSceneLoaded;
            gameObject.SetActive(false);
            Destroy(gameObject);
            return;
        }
        else if (scene.name.Contains("Building Scene"))
        {
            // F-266: If this PlayersManager already completed a match and Building Scene reloads fresh,
            // retire this stale instance so the fresh Lobby scene's PlayersManager owns all 4 bays cleanly!
            if (sceneLoaded)
            {
                tag = "Untagged";
                for (int c = 0; c < transform.childCount; c++)
                {
                    PlayerData pd = transform.GetChild(c).GetComponent<PlayerData>();
                    if (pd != null) SceneManager.sceneLoaded -= pd.OnSceneLoaded;
                }
                SceneManager.sceneLoaded -= OnSceneLoaded;
                gameObject.SetActive(false);
                Destroy(gameObject);
            }
            return;
        }

        if (sceneLoaded) return;

        {
            if (gameMode == GameModes.MONO)
            {
                numOfPlayers = 1;
                if (transform.childCount > 0)
                    transform.GetChild(0).gameObject.SetActive(true);
            }
            else
            {
                // F-141 / F-266: Preserve configured active slots when Online Multiplayer OR Local Multiplayer
                // explicitly assigned slots (supports non-contiguous bays like P1 + P3 after P2 drops out!).
                var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
                bool preserveExplicitSlots = (onlineNet != null && onlineNet.IsOnlineSessionActive) || HasExplicitLocalSlotLayout;
                if (!preserveExplicitSlots)
                {
                    for (int i = 0; i < transform.childCount; i++)
                    {
                        GameObject player = transform.GetChild(i).gameObject;
                        if (i < numOfPlayers)
                        {
                            player.SetActive(true);
                        }
                        else
                        {
                            player.SetActive(false);
                        }
                    }
                }
            }

            sceneLoaded = true;
        }
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    public Transform GetPlayer(int _idx = 0)
    {
        if (players == null || players.Length == 0) return null;
        if (gameMode == GameModes.MONO) return players[0];
        if (_idx < 0 || _idx >= players.Length) return null;

        return players[_idx];
    }

    public bool IsSlotActiveForCurrentSession(int slotIdx)
    {
        if (players == null || slotIdx < 0 || slotIdx >= players.Length || players[slotIdx] == null)
            return false;

        var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
        if (onlineNet != null && onlineNet.IsOnlineSessionActive)
        {
            // F-269 (#1): Respect the actual active slot root (matches PlayersHUDManager & OnlineMultiplayerManager
            // TransitionToOnlineArenaCoroutine) so Online AI bots are initialized, spawned, and tracked in all modes!
            Transform p = players[slotIdx];
            return p.parent != null ? p.parent.gameObject.activeSelf : p.gameObject.activeSelf;
        }

        if (gameMode == GameModes.MONO)
            return slotIdx == 0;

        if (HasExplicitLocalSlotLayout)
        {
            Transform p = players[slotIdx];
            return p.parent != null ? p.parent.gameObject.activeSelf : p.gameObject.activeSelf;
        }

        return slotIdx < numOfPlayers;
    }

    public void InitPlayers()
    {
        Time.timeScale = 1.0f;
        if (players == null) return;

        var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
        bool isOnline = onlineNet != null && onlineNet.IsOnlineSessionActive;

        for (int i = 0; i < players.Length; i++)
        {
            Transform p = players[i];
            if (p == null) continue;

            bool shouldActivate = (isOnline || HasExplicitLocalSlotLayout) ? IsSlotActiveForCurrentSession(i) : (i < numOfPlayers);
            if (!shouldActivate) continue;

            p.gameObject.SetActive(true);
            VehicleTriggerAndCollisionEvents ev = p.GetComponent<VehicleTriggerAndCollisionEvents>();
            if (ev != null) ev.Init();
            PlayerVehicleScript vehicle = p.GetComponent<PlayerVehicleScript>();
            if (vehicle != null) vehicle.Init();
            RandomModifierGet mod = p.GetComponent<RandomModifierGet>();
            if (mod != null) mod.ResetModifiers();
        }
    }

    //public void RefreshNumOfPlayers()
    //{
    //    for (int i = numOfPlayers - numOfIAs; i < numOfPlayers; i++)
    //    {
    //        GetPlayer(i).GetComponent<PlayerInputs>().ResetControlData();
    //    }
    //    //numOfPlayers = numOfPlayers - numOfIAs;
    //    numOfIAs = 0;

    //    //numOfPlayers = numOfPlayers - numOfIAs;
    //    //numOfIAs = 0;
    //}


}
