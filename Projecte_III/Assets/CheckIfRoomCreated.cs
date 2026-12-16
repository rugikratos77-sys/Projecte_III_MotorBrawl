using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CheckIfRoomCreated : MonoBehaviour
{
    void Awake()
    {
        bool roomCreated = GameManager.CheckParsecNativeAvailable()
            && PlayerPrefs.GetString("RoomCreated", "false") == "true";
        ParsecStreamFull streamer = GetComponent<ParsecStreamFull>();
        if (streamer != null)
        {
            streamer.enabled = roomCreated;
        }

        // Main Camera in Current Building Scene carries an unused empty AudioSource alongside AudioListener + ParsecStreamFull.
        // Disable it when not streaming Parsec so OnAudioFilterRead never conflicts with AudioListener DSP output!
        if (!roomCreated)
        {
            AudioSource camAudio = GetComponent<AudioSource>();
            if (camAudio != null && camAudio.clip == null)
            {
                camAudio.Stop();
                camAudio.enabled = false;
            }
        }

        this.enabled = false;
    }
}
