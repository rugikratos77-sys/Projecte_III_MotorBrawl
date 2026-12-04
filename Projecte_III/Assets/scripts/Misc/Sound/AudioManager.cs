using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

public class AudioManager : MonoBehaviour
{
    [SerializeField] [Range(0, 1)] float SFX_Volume = 1.0f;
    [SerializeField] [Range(0, 1)] float OST_Volume = 1.0f;
    [SerializeField] internal AudioSource SFX_AudioSource;
    [SerializeField] internal AudioSource OST_AudioSource;

    private static AudioManager instance = null;
    public static AudioManager Instance
    {
        get
        {
            if (instance == null)
                instance = FindObjectOfType<AudioManager>();
            return instance;
        }
    }

    public void Awake()
    {
        // When loading a new scene, the previous scene's AudioManager may still exist until scene unload completes.
        // Always let the newly loaded scene's AudioManager claim Instance instead of leaving Instance pointing
        // to the dying previous-scene object (which previously muted Lobby music & SFX on Menu -> Lobby!).
        if (instance != null && instance != this && instance.gameObject.scene == gameObject.scene)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        EnsureAudioSources();

        SFX_Volume = Mathf.Clamp01(PlayerPrefs.GetFloat("sfxVolume", SFX_Volume));
        OST_Volume = Mathf.Clamp01(PlayerPrefs.GetFloat("ostVolume", OST_Volume));

        AudioListener.pause = false;
        if (AudioListener.volume <= 0.001f)
            AudioListener.volume = 1.0f;

        if (SFX_AudioSource != null)
        {
            SFX_AudioSource.enabled = true;
            SFX_AudioSource.mute = false;
            SFX_AudioSource.volume = SFX_Volume;
        }
        if (OST_AudioSource != null)
        {
            OST_AudioSource.enabled = true;
            OST_AudioSource.mute = false;
            OST_AudioSource.loop = true;
            OST_AudioSource.volume = OST_Volume;
        }
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    private void EnsureAudioSources()
    {
        if (SFX_AudioSource == null)
        {
            Transform sfxT = transform.Find("SFX");
            if (sfxT != null) SFX_AudioSource = sfxT.GetComponent<AudioSource>();
        }
        if (OST_AudioSource == null)
        {
            Transform ostT = transform.Find("OST");
            if (ostT != null) OST_AudioSource = ostT.GetComponent<AudioSource>();
        }
    }

    private void Start()
    {
        //Play_OST("InGameMusic");
        //Play_OST("MenuMusic");
    }

    public void Play_SFX(string _audioName, float _customPitch = -1.0f)
    {
        if (string.IsNullOrEmpty(_audioName)) return;
        EnsureAudioSources();
        if (SFX_AudioSource == null) return;

        GameObject loadObject = Resources.Load<GameObject>("Audio/SFX/" + _audioName);
        if (loadObject == null)
        {
            Debug.LogError("Audio " + _audioName + " not found");
            return;
        }

        SoundData clipData = loadObject.GetComponent<SoundData>();
        if (clipData == null || clipData.clip == null) return;

        SFX_AudioSource.enabled = true;
        SFX_AudioSource.mute = false;
        SFX_AudioSource.volume = clipData.volume;
        if (_customPitch <= 0) SFX_AudioSource.pitch = clipData.pitch;
        else SFX_AudioSource.pitch = _customPitch;

        SFX_AudioSource.PlayOneShot(clipData.clip);
    }

    public void Play_SFX(string _audioName, AudioSource _audioSource, bool _usePrefabData = true)
    {
        if (string.IsNullOrEmpty(_audioName) || _audioSource == null) return;

        GameObject loadObject = Resources.Load<GameObject>("Audio/SFX/" + _audioName);
        if (loadObject == null)
        {
            Debug.LogError("Audio " + _audioName + " not found");
            return;
        }

        SoundData clipData = loadObject.GetComponent<SoundData>();
        if (clipData == null || clipData.clip == null) return;

        if (_usePrefabData)
        {
            _audioSource.volume = clipData.volume;
            _audioSource.pitch = clipData.pitch;
        }

        _audioSource.PlayOneShot(clipData.clip);
    }

    public void Stop_OST()
    {
        EnsureAudioSources();
        if (OST_AudioSource == null) return;
        OST_AudioSource.volume = 0.1f;
        OST_AudioSource.Stop();
    }

    public void Play_OST(string _audioName)
    {
        if (string.IsNullOrEmpty(_audioName)) return;
        EnsureAudioSources();
        if (OST_AudioSource == null) return;

        GameObject loadObject = Resources.Load<GameObject>("Audio/OST/" + _audioName);
        if (loadObject == null)
        {
            Debug.LogError("Audio " + _audioName + " not found");
            return;
        }

        SoundData clipData = loadObject.GetComponent<SoundData>();
        if (clipData == null || clipData.clip == null) return;

        OST_AudioSource.enabled = true;
        OST_AudioSource.mute = false;
        OST_AudioSource.loop = true;
        OST_AudioSource.volume = clipData.volume;
        OST_AudioSource.pitch = clipData.pitch;

        OST_AudioSource.clip = clipData.clip;
        OST_AudioSource.Play();
    }

    public bool OST_IsPlaying()
    {
        EnsureAudioSources();
        return OST_AudioSource != null && OST_AudioSource.isPlaying;
    }


    //IEnumerator PlayMusicTest()
    //{
    //    yield return new WaitForSeconds(2.0f);
    //    Play_OST("ThinkingMusic");

    //    while (true)
    //    {
    //        yield return new WaitForSeconds(5.0f);
    //        Play_SFX("coinSFX");
    //    }
    //}

}
