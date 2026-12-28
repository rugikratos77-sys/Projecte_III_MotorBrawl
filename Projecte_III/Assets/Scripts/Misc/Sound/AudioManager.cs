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
    private const float NormalizedSfxMaxVolume = 0.22f;
    private const float NormalizedOstMinVolume = 0.16f;
    private const float NormalizedOstMaxVolume = 0.22f;
    private const int PitchVoicePoolSize = 4;
    private const int RecentSfxWindowSize = 16;
    private const float RecentSfxWindowSec = 0.24f;

    private AudioSource[] _pitchVoicePool;
    private int _nextPitchVoiceIdx;
    private readonly Dictionary<AudioClip, float> _lastClipPlayedTime = new Dictionary<AudioClip, float>(32);
    private readonly float[] _recentSfxTimestamps = new float[RecentSfxWindowSize];
    private int _recentSfxCursor;

    // F-110 / F-111: Diagnostic hooks verifying non-null retro SFX/OST playback cleanly
    public string LastPlayedSfxName { get; private set; }
    public AudioClip LastPlayedSfxClip { get; private set; }
    public float LastPlayedSfxVolumeScale { get; private set; }
    // F-167: Zero-overhead telemetry hook (null during normal gameplay) for frame-accurate SFX capture/testing.
    public static event System.Action<string, AudioClip, float, float> OnSfxPlayed;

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

        SFX_Volume = ReadSavedVolume("SFXVolume", "sfxVolume", SFX_Volume);
        OST_Volume = ReadSavedVolume("OSTVolume", "ostVolume", OST_Volume);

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

    private static float ReadSavedVolume(string primaryKey, string legacyKey, float fallback)
    {
        float raw = PlayerPrefs.HasKey(primaryKey)
            ? PlayerPrefs.GetFloat(primaryKey, fallback)
            : (PlayerPrefs.HasKey(legacyKey) ? PlayerPrefs.GetFloat(legacyKey, fallback) : fallback);
        if (float.IsNaN(raw) || float.IsInfinity(raw))
            return Mathf.Clamp01(fallback);
        return Mathf.Clamp01(raw);
    }

    private void ApplySavedMixerVolumes()
    {
        AudioMixer mixer = null;
        if (OST_AudioSource != null && OST_AudioSource.outputAudioMixerGroup != null)
            mixer = OST_AudioSource.outputAudioMixerGroup.audioMixer;
        else if (SFX_AudioSource != null && SFX_AudioSource.outputAudioMixerGroup != null)
            mixer = SFX_AudioSource.outputAudioMixerGroup.audioMixer;
        if (mixer == null) return;

        // Scene SetVolume sliders persist Master under "MainVolume"; keep "GlobalVolume" fallback for backwards compatibility.
        ApplyMixerParam(mixer, "_mainVolume", ReadSavedVolume("MainVolume", "GlobalVolume", 1.0f));
        ApplyMixerParam(mixer, "_ostVolume", ReadSavedVolume("OSTVolume", "ostVolume", 1.0f));
        ApplyMixerParam(mixer, "_sfxVolume", ReadSavedVolume("SFXVolume", "sfxVolume", 1.0f));
    }

    private static void ApplyMixerParam(AudioMixer mixer, string paramName, float linearValue)
    {
        if (float.IsNaN(linearValue) || float.IsInfinity(linearValue))
            linearValue = 1.0f;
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

        // Guarantee Car Selector / Game Lobby and Arena always start their 1998 PS1 retro OST cleanly
        string sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        if (OST_AudioSource == null || !OST_AudioSource.isPlaying || OST_AudioSource.clip == null)
        {
            if (sceneName.Contains("Building Scene"))
                Play_OST("MenuMusic_OST");
            else if (sceneName == "ProceduralMapSceneTest")
                Play_OST("InGameMusic_OST");
            else if (sceneName == "Menu")
                Play_OST("MainMenuMusic_OST");
        }
    }

    /// <summary>
    /// F-203: Prevents simultaneous in-phase SFX bursts (e.g. chain explosions, multi-enemy hits, scrap pickup clusters
    /// in FERRALLA / SCRAP) from stacking +12..+18 dB louder than normal. Returns false when an identical clip fired
    /// within its anti-stacking window; otherwise outputs a smooth polyphony-attenuated volume scale.
    /// </summary>
    private bool TryGateAndBalanceSfxVolume(AudioClip clip, string audioName, float rawNormalizedScale, out float balancedScale)
    {
        balancedScale = rawNormalizedScale;
        if (clip == null) return false;

        float now = Time.unscaledTime;
        bool isScrap = MotorBrawl.Core.GameModeConfig.IsScrapMode;
        bool isLoudBurst = !string.IsNullOrEmpty(audioName)
            && (audioName.IndexOf("Explod", System.StringComparison.OrdinalIgnoreCase) >= 0
                || audioName.IndexOf("Bomb", System.StringComparison.OrdinalIgnoreCase) >= 0
                || audioName.IndexOf("Hit", System.StringComparison.OrdinalIgnoreCase) >= 0);

        float minGap = isLoudBurst ? (isScrap ? 0.11f : 0.065f) : (isScrap ? 0.075f : 0.040f);
        if (_lastClipPlayedTime.TryGetValue(clip, out float lastTime) && (now - lastTime) < minGap)
            return false;

        int concurrent = 0;
        for (int i = 0; i < _recentSfxTimestamps.Length; i++)
        {
            if (_recentSfxTimestamps[i] > 0f && (now - _recentSfxTimestamps[i]) <= RecentSfxWindowSec)
                concurrent++;
        }

        _lastClipPlayedTime[clip] = now;
        _recentSfxTimestamps[_recentSfxCursor] = now;
        _recentSfxCursor = (_recentSfxCursor + 1) % _recentSfxTimestamps.Length;

        float polyAtten = 1f / Mathf.Sqrt(1f + concurrent * (isScrap ? 0.95f : 0.65f));
        float modeHeadroom = isScrap ? 0.82f : 1.0f;
        balancedScale = Mathf.Clamp(rawNormalizedScale * Mathf.Max(0.36f, polyAtten) * modeHeadroom, NormalizedSfxMinVolume * 0.75f, NormalizedSfxMaxVolume);
        return true;
    }

    public void Play_SFX(string _audioName, float _customPitch = -1.0f)
    {
        if (string.IsNullOrEmpty(_audioName)) return;
        EnsureAudioSources();
        if (SFX_AudioSource == null) return;

        AudioClip clip = null;
        float clipVol = 0.16f;
        float clipPitch = 1.0f;

        // F-111: Use cohesive remade 1998 PS1 retro arcade SFX library (also fixes legacy null Hit_SFX & missing Boost_SFX!)
        if (MotorBrawl.Audio.PsxRetroAudioSynthesizer.TryGetRetroSfx(_audioName, out AudioClip retroClip, out float retroVol, out float retroPitch))
        {
            clip = retroClip;
            clipVol = retroVol;
            clipPitch = retroPitch;
        }
        else
        {
            GameObject loadObject = Resources.Load<GameObject>("Audio/SFX/" + _audioName);
            if (loadObject == null)
            {
                Debug.LogError("Audio " + _audioName + " not found");
                return;
            }
            SoundData clipData = loadObject.GetComponent<SoundData>();
            if (clipData == null || clipData.clip == null) return;
            clip = clipData.clip;
            clipVol = clipData.volume;
            clipPitch = clipData.pitch;
        }

        LastPlayedSfxName = _audioName;
        LastPlayedSfxClip = clip;

        // F-086 / F-203: Normalize per-clip volume scale + anti-stacking burst gate & polyphony limiter
        float rawNormalizedScale = Mathf.Clamp(clipVol, NormalizedSfxMinVolume, NormalizedSfxMaxVolume);
        if (!TryGateAndBalanceSfxVolume(clip, _audioName, rawNormalizedScale, out float normalizedScale))
            return;

        SFX_AudioSource.enabled = true;
        SFX_AudioSource.mute = false;
        SFX_AudioSource.volume = 1.0f;

        float safeCustomPitch = (float.IsNaN(_customPitch) || float.IsInfinity(_customPitch)) ? -1f : _customPitch;
        float desiredPitch = (safeCustomPitch <= 0f) ? clipPitch : safeCustomPitch;
        if (float.IsNaN(desiredPitch) || float.IsInfinity(desiredPitch)) desiredPitch = 1.0f;
        desiredPitch = Mathf.Clamp(desiredPitch, 0.5f, 2.0f);
        LastPlayedSfxVolumeScale = normalizedScale;
        OnSfxPlayed?.Invoke(_audioName, clip, normalizedScale, desiredPitch);

        if (Mathf.Approximately(desiredPitch, 1.0f))
        {
            SFX_AudioSource.pitch = 1.0f;
            SFX_AudioSource.PlayOneShot(clip, normalizedScale);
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
                voice.PlayOneShot(clip, normalizedScale);
            }
            else
            {
                SFX_AudioSource.PlayOneShot(clip, normalizedScale);
            }
        }
    }

    public void Play_SFX(string _audioName, AudioSource _audioSource, bool _usePrefabData = true)
    {
        if (string.IsNullOrEmpty(_audioName) || _audioSource == null) return;
        EnsureAudioSources();

        AudioClip clip = null;
        float clipVol = 0.16f;
        float clipPitch = 1.0f;

        if (MotorBrawl.Audio.PsxRetroAudioSynthesizer.TryGetRetroSfx(_audioName, out AudioClip retroClip, out float retroVol, out float retroPitch))
        {
            clip = retroClip;
            clipVol = retroVol;
            clipPitch = retroPitch;
        }
        else
        {
            GameObject loadObject = Resources.Load<GameObject>("Audio/SFX/" + _audioName);
            if (loadObject == null)
            {
                Debug.LogError("Audio " + _audioName + " not found");
                return;
            }
            SoundData clipData = loadObject.GetComponent<SoundData>();
            if (clipData == null || clipData.clip == null) return;
            clip = clipData.clip;
            clipVol = clipData.volume;
            clipPitch = clipData.pitch;
        }

        LastPlayedSfxName = _audioName;
        LastPlayedSfxClip = clip;

        if (_audioSource.outputAudioMixerGroup == null && SFX_AudioSource != null && SFX_AudioSource.outputAudioMixerGroup != null)
            _audioSource.outputAudioMixerGroup = SFX_AudioSource.outputAudioMixerGroup;

        if (_usePrefabData)
        {
            float normalizedScale = Mathf.Clamp(clipVol, NormalizedSfxMinVolume, NormalizedSfxMaxVolume);
            float clampedPitch = Mathf.Clamp(clipPitch, 0.5f, 2.0f);
            OnSfxPlayed?.Invoke(_audioName, clip, normalizedScale, clampedPitch);
            _audioSource.volume = 1.0f;
            _audioSource.pitch = clampedPitch;
            _audioSource.PlayOneShot(clip, normalizedScale);
        }
        else
        {
            // Preserve caller's custom AudioSource volume & pitch when _usePrefabData is false.
            float clampedScale = _audioSource.volume > 0.0001f
                ? Mathf.Clamp(_audioSource.volume, NormalizedSfxMinVolume, NormalizedSfxMaxVolume) / _audioSource.volume
                : 0f;
            float clampedVol = Mathf.Clamp01(clampedScale);
            OnSfxPlayed?.Invoke(_audioName, clip, clampedVol, Mathf.Clamp(_audioSource.pitch, 0.5f, 2.0f));
            _audioSource.PlayOneShot(clip, clampedVol);
        }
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

        AudioClip clip = null;
        float vol = 0.19f;
        float pitch = 1.0f;

        // F-111: Use cohesive 1998 PlayStation 1 street-punk retro arcade soundtracks!
        if (MotorBrawl.Audio.PsxRetroAudioSynthesizer.TryGetRetroTrack(_audioName, out AudioClip retroTrack))
        {
            clip = retroTrack;
        }
        else
        {
            GameObject loadObject = Resources.Load<GameObject>("Audio/OST/" + _audioName);
            if (loadObject == null)
            {
                Debug.LogError("Audio " + _audioName + " not found");
                return;
            }
            SoundData clipData = loadObject.GetComponent<SoundData>();
            if (clipData == null || clipData.clip == null) return;
            clip = clipData.clip;
            vol = clipData.volume;
            pitch = clipData.pitch;
        }

        OST_AudioSource.enabled = true;
        OST_AudioSource.mute = false;
        OST_AudioSource.loop = true;
        OST_AudioSource.volume = Mathf.Clamp(vol, NormalizedOstMinVolume, NormalizedOstMaxVolume);
        OST_AudioSource.pitch = Mathf.Clamp(pitch, 0.5f, 2.0f);

        OST_AudioSource.Stop();
        OST_AudioSource.clip = clip;
        OST_AudioSource.time = 0f;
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
