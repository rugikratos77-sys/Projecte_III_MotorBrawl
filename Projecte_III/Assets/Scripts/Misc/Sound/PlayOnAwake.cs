using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlayOnAwake : MonoBehaviour
{
    enum SoundType { OST, SFX };
    [SerializeField] SoundType soundType = SoundType.OST;
    [SerializeField] string audioName;


    // Start is called before the first frame update
    void Start()
    {
        if (string.IsNullOrWhiteSpace(audioName))
            return;

        AudioManager mgr = AudioManager.Instance;
        if (mgr == null)
            mgr = GetComponent<AudioManager>();
        if (mgr == null)
            return;

        switch (soundType)
        {
            case SoundType.OST:
                if (!mgr.OST_IsPlaying())
                    mgr.Play_OST(audioName);
                break;

            case SoundType.SFX:
                mgr.Play_SFX(audioName);
                break;

            default:
                break;
        }
    }


}
