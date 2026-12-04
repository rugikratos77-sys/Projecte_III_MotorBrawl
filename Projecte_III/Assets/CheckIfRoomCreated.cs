using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CheckIfRoomCreated : MonoBehaviour
{
    void Awake()
    {
        ParsecStreamFull streamer = GetComponent<ParsecStreamFull>();
        if (streamer != null)
        {
            bool roomCreated = PlayerPrefs.GetString("RoomCreated", "false") == "true";
            streamer.enabled = roomCreated;
        }
        this.enabled = false;
    }
}
