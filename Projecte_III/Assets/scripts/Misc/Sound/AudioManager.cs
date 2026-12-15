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

    private const float NormalizedSfxMinVolume = 0.04f;
    private const float NormalizedSfxMaxVolume = 0.24f;
    private const float NormalizedOstMinVolume = 0.16f;
    private const float NormalizedOstMaxVolume = 0.22f;
    private const int PitchVoicePoolSize = 4;

    private AudioSource[] _pitchVoicePool;
    private int _nextPitchVoiceIdx;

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
            SFX_AudioSource.spatialBlend = 0f;
            // F-086: Keep shared SFX source at constant 1.0 volume & 1.0 pitch so concurrent PlayOneShot
            // clips never jump each other's volume or pitch mid-sound! Master/SFX sliders control the mixer.
            SFX_AudioSource.volume = 1.0f;
            SFX_AudioSource.pitch = 1.0f;
        }
        if (OST_AudioSource != null)
        {
            OST_AudioSource.enabled = true;
            OST_AudioSource.mute = false;
            OST_AudioSource.loop = true;
            OST_AudioSource.spatialBlend = 0f;
            OST_AudioSource.volume = Mathf.Clamp(OST_Volume, NormalizedOstMinVolume, NormalizedOstMaxVolume);
        }

        EnsurePitchVoicePool();
        ApplySavedMixerVolumes();
    }

    /// <summary>
    /// F-086: Routes any procedural or world-object AudioSource onto the SFX AudioMixerGroup
    /// at a balanced reference gain matching the game's SFX/OST mix so nothing blasts 5-10x louder
    /// or ignores the Global/SFX volume sliders.
    /// </summary>
    public static void ConfigureExternalSfxSource(AudioSource src, float targetVolume = 0.22f)
    {
        if (src == null) return;
        src.spatialBlend = 0f;
        src.volume = Mathf.Clamp(targetVolume, 0.03f, 0.30f);

        AudioManager mgr = Instance;
        if (mgr != null)
        {
            mgr.EnsureAudioSources();
            if (mgr.SFX_AudioSource != null && mgr.SFX_AudioSource.outputAudioMixerGroup != null)
                src.outputAudioMixerGroup = mgr.SFX_AudioSource.outputAudioMixerGroup;
        }
    }

    private void EnsurePitchVoicePool()
    {
        if (_pitchVoicePool != null && _pitchVoicePool.Length == PitchVoicePoolSize && _pitchVoicePool[0] != null)
            return;

        _pitchVoicePool = new AudioSource[PitchVoicePoolSize];
        for (int i = 0; i < PitchVoicePoolSize; i++)
        {
            GameObject voiceObj = new GameObject($"SFX_PitchVoice_{i}");
            voiceObj.transform.SetParent(transform, false);
            AudioSource v = voiceObj.AddComponent<AudioSource>();
            v.playOnAwake = false;
            v.loop = false;
            v.spatialBlend = 0f;
            v.volume = 1.0f;
            v.pitch = 1.0f;
            if (SFX_AudioSource != null && SFX_AudioSource.outputAudioMixerGroup != null)
                v.outputAudioMixerGroup = SFX_AudioSource.outputAudioMixerGroup;
            _pitchVoicePool[i] = v;
        }
    }

    private void ApplySavedMixerVolumes()
    {
        AudioMixer mixer = null;
        if (OST_AudioSource != null && OST_AudioSource.outputAudioMixerGroup != null)
            mixer = OST_AudioSource.outputAudioMixerGroup.audioMixer;
        else if (SFX_AudioSource != null && SFX_AudioSource.outputAudioMixerGroup != null)
            mixer = SFX_AudioSource.outputAudioMixerGroup.audioMixer;
        if (mixer == null) return;

        ApplyMixerParam(mixer, "_mainVolume", PlayerPrefs.GetFloat("GlobalVolume", 1.0f));
        ApplyMixerParam(mixer, "_ostVolume", PlayerPrefs.GetFloat("OSTVolume", 1.0f));
        ApplyMixerParam(mixer, "_sfxVolume", PlayerPrefs.GetFloat("SFXVolume", 1.0f));
    }

    private static void ApplyMixerParam(AudioMixer mixer, string paramName, float linearValue)
    {
        float safe = Mathf.Clamp(linearValue, 0.0001f, 1.0f);
        mixer.SetFloat(paramName, Mathf.Log10(safe) * 30f);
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
        ApplySavedMixerVolumes();

        // Guarantee Car Selector / Game Lobby always starts MenuMusic_OST cleanly,
        // and F-101: upgrade any pre-assigned playOnAwake scene OST clip to the cursed-funny 1998 retro track!
        string sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        if (sceneName.Contains("Building Scene") && (OST_AudioSource == null || !OST_AudioSource.isPlaying || OST_AudioSource.clip == null))
        {
            Play_OST("MenuMusic_OST");
        }
        else if (sceneName.Contains("ProceduralMapScene") && (OST_AudioSource == null || !OST_AudioSource.isPlaying || OST_AudioSource.clip == null))
        {
            Play_OST("InGameMusic_OST");
        }
        else if (OST_AudioSource != null && OST_AudioSource.clip != null && !OST_AudioSource.clip.name.StartsWith("Cursed98_"))
        {
            string mapped = sceneName == "Menu"
                ? "MainMenuMusic_OST"
                : (sceneName.Contains("Building Scene") ? "MenuMusic_OST" : "InGameMusic_OST");
            Play_OST(mapped);
        }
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
        SFX_AudioSource.volume = 1.0f;

        // F-086: Normalize per-clip volume scale (preventing 12x spikes from JumpSpring/JumpFall 0.58 vs Click 0.05)
        // and pass volumeScale to PlayOneShot instead of mutating shared AudioSource.volume!
        float normalizedScale = Mathf.Clamp(clipData.volume, NormalizedSfxMinVolume, NormalizedSfxMaxVolume);
        float desiredPitch = (_customPitch <= 0f) ? clipData.pitch : _customPitch;
        desiredPitch = Mathf.Clamp(desiredPitch, 0.5f, 2.0f);

        if (Mathf.Approximately(desiredPitch, 1.0f))
        {
            SFX_AudioSource.pitch = 1.0f;
            SFX_AudioSource.PlayOneShot(clipData.clip, normalizedScale);
        }
        else
        {
            // Isolate non-1.0 pitch clips onto pooled voice channels so they never warp active SFX pitch!
            EnsurePitchVoicePool();
            AudioSource voice = _pitchVoicePool[_nextPitchVoiceIdx % PitchVoicePoolSize];
            _nextPitchVoiceIdx = (_nextPitchVoiceIdx + 1) % PitchVoicePoolSize;
            if (voice != null)
            {
                if (voice.outputAudioMixerGroup == null && SFX_AudioSource.outputAudioMixerGroup != null)
                    voice.outputAudioMixerGroup = SFX_AudioSource.outputAudioMixerGroup;
                voice.enabled = true;
                voice.mute = false;
                voice.volume = 1.0f;
                voice.pitch = desiredPitch;
                voice.PlayOneShot(clipData.clip, normalizedScale);
            }
            else
            {
                SFX_AudioSource.PlayOneShot(clipData.clip, normalizedScale);
            }
        }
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

        if (_audioSource.outputAudioMixerGroup == null && SFX_AudioSource != null && SFX_AudioSource.outputAudioMixerGroup != null)
            _audioSource.outputAudioMixerGroup = SFX_AudioSource.outputAudioMixerGroup;

        float normalizedScale = _usePrefabData
            ? Mathf.Clamp(clipData.volume, NormalizedSfxMinVolume, NormalizedSfxMaxVolume)
            : Mathf.Clamp(_audioSource.volume, NormalizedSfxMinVolume, NormalizedSfxMaxVolume);
        _audioSource.volume = 1.0f;
        if (_usePrefabData)
            _audioSource.pitch = Mathf.Clamp(clipData.pitch, 0.5f, 2.0f);

        _audioSource.PlayOneShot(clipData.clip, normalizedScale);
    }

    public void Stop_OST()
    {
        EnsureAudioSources();
        if (OST_AudioSource == null) return;
        OST_AudioSource.Stop();
    }

    public void Play_OST(string _audioName)
    {
        if (string.IsNullOrEmpty(_audioName)) return;
        EnsureAudioSources();
        if (OST_AudioSource == null) return;

        // F-101 (feature/newStyle): Use synthesized cursed-funny 1998 PS1 retro OST tracks when enhanced visuals are active!
        if (MotorBrawl.Visuals.VisualPolishManager.EnhancedVisualsEnabled &&
            MotorBrawl.Audio.CursedRetroMusicSynthesizer.TryGetCursedTrack(_audioName, out AudioClip cursedClip))
        {
            OST_AudioSource.enabled = true;
            OST_AudioSource.mute = false;
            OST_AudioSource.loop = true;
            OST_AudioSource.volume = Mathf.Clamp(0.20f, NormalizedOstMinVolume, NormalizedOstMaxVolume);
            OST_AudioSource.pitch = 1.0f;
            if (OST_AudioSource.clip != cursedClip || !OST_AudioSource.isPlaying)
            {
                OST_AudioSource.clip = cursedClip;
                OST_AudioSource.Play();
            }
            return;
        }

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
        OST_AudioSource.volume = Mathf.Clamp(clipData.volume, NormalizedOstMinVolume, NormalizedOstMaxVolume);
        OST_AudioSource.pitch = Mathf.Clamp(clipData.pitch, 0.5f, 2.0f);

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
