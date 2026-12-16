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


    // Start is called before the first frame update
    void Awake()
    {
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }
    public void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (sceneLoaded) return;

        if (scene.name.Contains("Menu"))
        {
            // Do nothing
        }
        else if (scene.name.Contains("Building Scene"))
        {
            //for (int i = 0; i < transform.childCount; i++)
            //{
            //    transform.GetChild(i).gameObject.SetActive(true);
            //}
        }
        else
        {
            if (gameMode == GameModes.MONO)
            {
                numOfPlayers = 1;
                if (transform.childCount > 0)
                    transform.GetChild(0).gameObject.SetActive(true);
            }
            else
            {
                // F-141: When Online Multiplayer already configured active slots (which may be non-contiguous if
                // a middle bay disconnected before launch), preserve each slot's configured activeSelf instead of
                // blindly overwriting slots with i < numOfPlayers!
                var onlineNet = MotorBrawl.Online.OnlineMultiplayerManager.Instance;
                bool preserveOnlineSlots = onlineNet != null && onlineNet.IsOnlineSessionActive;
                if (!preserveOnlineSlots)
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
            var lobby = onlineNet.LobbyState;
            if (lobby != null && lobby.Slots != null && slotIdx < lobby.Slots.Length)
                return lobby.Slots[slotIdx].Occupied;
            return players[slotIdx].gameObject.activeSelf;
        }

        if (gameMode == GameModes.MONO)
            return slotIdx == 0;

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

            bool shouldActivate = isOnline ? IsSlotActiveForCurrentSession(i) : (i < numOfPlayers);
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
