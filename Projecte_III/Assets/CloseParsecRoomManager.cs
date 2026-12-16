using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class CloseParsecRoomManager : MonoBehaviour
{
    public InputField shortLinkUrl;

    // Start is called before the first frame update
    void Start()
    {
        if (!GameManager.CheckParsecNativeAvailable())
        {
            gameObject.SetActive(false);
            return;
        }
        string lastUrl = PlayerPrefs.GetString("LastShortUrl", "null");
        if (lastUrl != "null")
        {
            if (shortLinkUrl != null) shortLinkUrl.text = lastUrl;
        }
        else gameObject.SetActive(false);
    }

}
