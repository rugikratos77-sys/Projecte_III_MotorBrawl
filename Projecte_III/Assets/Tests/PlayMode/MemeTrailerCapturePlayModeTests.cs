using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using MotorBrawl.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MotorBrawl.Tests.PlayMode
{
    /// <summary>
    /// F-164: Original cursed low-poly 3D family-kitchen meme parody intro + fresh 2026-12-16
    /// MotorBrawl '98 Edition 1080p60 gameplay trailer + "The MotorBrawl Is Aggressive" stinger.
    /// Skips instantly when MOTORBRAWL_MEME_TRAILER_DIR is not set so regular CI PlayMode stays fast.
    /// </summary>
    public class MemeTrailerCapturePlayModeTests
    {
        private const BindingFlags AllFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        private const int CaptureFps = 60;

        private int _capWidth = 1920;
        private int _capHeight = 1080;
        private bool _isReel;
        private float _reelCameraFovOverride;
        private RenderTexture _rt;
        private Texture2D _tex;
        private int _frameIndex;
        private string _framesDir;
        private bool _recordLiveGameplaySfx;
        private readonly List<CapturedSfxEvent> _sfxEvents = new List<CapturedSfxEvent>(256);
        private readonly List<UnityEngine.Object> _ownedAssets = new List<UnityEngine.Object>();

        private struct CapturedSfxEvent
        {
            public int Frame;
            public string SfxKey;
            public string ClipName;
            public float Volume;
            public float Pitch;
        }

        private static readonly string[] PsxSfxExportKeys =
        {
            "ExplodingBarrel_SFX", "Hit_SFX", "Boost_SFX", "CountdownNumbers_SFX",
            "CountdownEnd_SFX", "Engine_Ignition_SFX 1", "Engine_Ignition_SFX 2",
            "JumpSpring_SFX", "JumpFall_SFX", "ModifierBox_SFX", "OilPuddle_SFX",
            "PaintGun_SFX", "Plunger_SFX", "Plunger_Arrived_SFX", "Umbrella_SFX",
            "Fall_SFX", "PlayerEliminated_SFX", "Respawn_SFX", "ChangeCarColor1_SFX",
            "Hover_SFX", "Click_SFX", "Bird_SFX"
        };

        private static Type GetGameType(string typeName)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                var t = asm.GetType(typeName);
                if (t != null) return t;
            }
            return null;
        }

        [UnityTest]
        public IEnumerator F164_CaptureMemeTrailerFootage_WhenRequested()
        {
            string outDir = Environment.GetEnvironmentVariable("MOTORBRAWL_MEME_TRAILER_DIR");
            if (string.IsNullOrEmpty(outDir) || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                yield break;

            string langEnv = (Environment.GetEnvironmentVariable("MOTORBRAWL_TRAILER_LANG") ?? "ca").Trim().ToLowerInvariant();
            bool isCa = langEnv == "ca";
            GameLanguage targetLang = isCa ? GameLanguage.Catalan : GameLanguage.English;

            string fmtEnv = (Environment.GetEnvironmentVariable("MOTORBRAWL_TRAILER_FORMAT") ?? "16x9").Trim().ToLowerInvariant();
            _isReel = fmtEnv == "reel" || fmtEnv == "9x16" || fmtEnv == "vertical";
            _capWidth = _isReel ? 1080 : 1920;
            _capHeight = _isReel ? 1920 : 1080;
            _reelCameraFovOverride = 0f;

            _framesDir = Path.Combine(outDir, langEnv, "frames");
            if (Directory.Exists(_framesDir)) Directory.Delete(_framesDir, true);
            Directory.CreateDirectory(_framesDir);
            string sfxBankDir = Path.Combine(outDir, langEnv, "sfx_bank");
            if (Directory.Exists(sfxBankDir)) Directory.Delete(sfxBankDir, true);
            Directory.CreateDirectory(sfxBankDir);
            string sfxEventsPath = Path.Combine(outDir, langEnv, "sfx_events.json");
            _frameIndex = 0;
            _recordLiveGameplaySfx = false;
            _sfxEvents.Clear();

            // F-167: Export all 22 authentic MotorBrawl '98 Edition PSX SFX clips directly from PsxRetroAudioSynthesizer
            ExportPsxSfxBank(sfxBankDir);

            // Subscribe to live AudioManager.OnSfxPlayed so every gameplay SFX is timestamped to its EXACT captured frame!
            Type audioMgrType = GetGameType("AudioManager");
            EventInfo onSfxEvt = audioMgrType?.GetEvent("OnSfxPlayed", AllFlags);
            Action<string, AudioClip, float, float> sfxHandler = (sfxKey, clip, vol, pitch) =>
            {
                if (!_recordLiveGameplaySfx || clip == null) return;
                _sfxEvents.Add(new CapturedSfxEvent
                {
                    Frame = _frameIndex,
                    SfxKey = sfxKey ?? "",
                    ClipName = clip.name ?? "",
                    Volume = vol,
                    Pitch = pitch
                });
            };
            onSfxEvt?.AddEventHandler(null, sfxHandler);

            _rt = new RenderTexture(_capWidth, _capHeight, 24)
            {
                antiAliasing = 4,
                filterMode = FilterMode.Bilinear
            };
            _rt.Create();
            _tex = new Texture2D(_capWidth, _capHeight, TextureFormat.RGB24, false);

            float savedFixedDelta = Time.fixedDeltaTime;
            LogAssert.ignoreFailingMessages = true;
            Time.captureFramerate = CaptureFps;
            Time.fixedDeltaTime = 1f / CaptureFps;
            Time.timeScale = 1f;

            GameObject overlayCanvasObj = null;
            try
            {
                LocalizationManager.SetLanguage(targetLang, savePreference: false);
                GameModeConfig.ResetToDefaults();

                // Persistent Subtitle / Section Banner / TV Static / Outro overlay Canvas
                overlayCanvasObj = BuildTrailerOverlayCanvas(
                    out Component subtitleText,
                    out GameObject subtitleBg,
                    out Component bannerText,
                    out GameObject bannerBg,
                    out Image flashImage,
                    out RawImage staticNoiseImg,
                    out GameObject outroRoot);
                UnityEngine.Object.DontDestroyOnLoad(overlayCanvasObj);
                ConfigureOutroLabels(outroRoot, isCa);

                // =========================================================================
                // PART 1 (0.00s - 15.00s, 900 frames): CURSED LOW-POLY 3D KITCHEN PARODY!
                // =========================================================================
                SceneManager.LoadScene("Menu");
                yield return null;
                yield return null;
                DisableMenuUiAndWorldForKitchen();

                Shader.SetGlobalFloat("_MB_DisablePsxJitter", 0f);
                KitchenRig rig = BuildCursedKitchenStage();
                Camera kitchenCam = rig.Cam;

                // Warm up shaders (2 frames, not written)
                CaptureCameraFrame(kitchenCam, writeFile: false);
                CaptureCameraFrame(kitchenCam, writeFile: false);

                // --- 1A (0.00s - 4.20s, 252f): Happy Family Kitchen + Mom offers dinner ---
                SetSubtitle(subtitleBg, subtitleText, "");
                for (int f = 0; f < 252; f++)
                {
                    float t = f / 60f;
                    // Mom slides stiffly toward Kid without walking (classic cursed 2011 animation!)
                    float slide = Mathf.Clamp01(t / 2.6f);
                    rig.Mom.localPosition = Vector3.Lerp(
                        new Vector3(_isReel ? -2.35f : -3.3f, 0f, 1.4f),
                        new Vector3(-1.35f, 0f, 0.9f), slide);
                    // Uncanny stiff head wobble while talking
                    float talk = (f >= 24 && f <= 230) ? Mathf.Sin(t * 14f) * 8f : 0f;
                    rig.MomHead.localRotation = Quaternion.Euler(talk, -38f, Mathf.Sin(t * 4f) * 6f);
                    rig.KidHead.localRotation = Quaternion.Euler(0f, 6f * Mathf.Sin(t * 1.1f), 0f);
                    rig.Dad.localRotation = Quaternion.Euler(0f, 18f, 0f);

                    // Awkward static wide shot with slight unsettling drift (pulled back in 9:16 Reel so all 3 characters + poster fit cleanly!)
                    kitchenCam.transform.localPosition = _isReel
                        ? new Vector3(0.05f + t * 0.03f, 2.55f, -7.25f + t * 0.05f)
                        : new Vector3(-0.2f + t * 0.04f, 2.35f, -5.6f + t * 0.05f);
                    kitchenCam.transform.LookAt(rig.Root.transform.TransformPoint(new Vector3(_isReel ? 0.05f : -0.15f, _isReel ? 1.85f : 1.55f, 0.9f)));
                    kitchenCam.fieldOfView = _isReel ? 56f : 52f;

                    if (f == 24)
                        SetSubtitle(subtitleBg, subtitleText, isCa
                            ? "MARE: Hola fill meu, t'estimo molt. Ara et faré un sopar deliciós."
                            : "MOM: Hello my son, I love you. I am going to make a delicious dinner meal.");

                    CaptureCameraFrame(kitchenCam, writeFile: true);
                    yield return null;
                }

                // --- 1B (4.20s - 6.00s, 108f): Sudden deadpan snap zoom -> Golden Spatula ZAP -> Mom rockets into orbit! ---
                SetSubtitle(subtitleBg, subtitleText, "");
                for (int f = 0; f < 108; f++)
                {
                    float t = f / 60f;
                    if (f < 27)
                    {
                        // Sudden hard close-up on Dad's unblinking glasses as he whips out the Giant Golden Spatula toward Mom (-X)!
                        kitchenCam.transform.localPosition = _isReel
                            ? new Vector3(0.05f, 2.20f, -3.45f)
                            : new Vector3(0.45f, 2.28f, -1.65f);
                        kitchenCam.transform.LookAt(rig.DadHead.position + (_isReel ? new Vector3(-0.35f, -0.35f, 0f) : Vector3.down * 0.08f));
                        kitchenCam.fieldOfView = _isReel ? 54f : 42f;
                        rig.Dad.localRotation = Quaternion.Euler(0f, 52f, 0f);
                        rig.DadSpatula.SetActive(f >= 10);
                        float swing = Mathf.Clamp01((f - 10) / 14f);
                        rig.DadSpatula.transform.localRotation = Quaternion.Euler(Mathf.Lerp(-45f, 12f, swing), 0f, 0f);
                    }
                    else
                    {
                        // Cut back wide: FLASH + PSX EXPLOSION -> Mom spins straight up through ceiling!
                        float post = (f - 27) / 60f;
                        Vector3 wideBase = _isReel ? new Vector3(0.05f, 2.55f, -7.25f) : new Vector3(-0.1f, 2.35f, -5.6f);
                        kitchenCam.transform.localPosition = wideBase
                            + (post < 0.35f ? UnityEngine.Random.insideUnitSphere * (0.28f * (1f - post / 0.35f)) : Vector3.zero);
                        kitchenCam.transform.LookAt(rig.Root.transform.TransformPoint(new Vector3(_isReel ? 0.05f : -0.15f, _isReel ? 2.10f : 1.65f, 0.9f)));
                        kitchenCam.fieldOfView = _isReel ? 56f : 52f;

                        // Flash alpha
                        float flashA = post < 0.18f ? (1f - post / 0.18f) * 0.92f : 0f;
                        SetFlash(flashImage, new Color(1f, 0.96f, 0.72f, flashA));

                        // Launch Mom spinning wildly upward out of the kitchen!
                        rig.Mom.localPosition = new Vector3(-1.35f, post * 26f, 0.9f);
                        rig.Mom.localRotation = Quaternion.Euler(post * 820f, post * 1140f, post * 540f);
                        rig.ScorchMark.SetActive(true);
                        AnimateExplosionPuffs(rig.ExplosionPuffs, new Vector3(-1.35f, 1.3f, 0.9f), post);

                        if (f > 50) rig.DadSpatula.SetActive(false);
                    }

                    CaptureCameraFrame(kitchenCam, writeFile: true);
                    yield return null;
                }
                SetFlash(flashImage, Color.clear);
                HideExplosionPuffs(rig.ExplosionPuffs);
                rig.Mom.gameObject.SetActive(false);

                // --- 1C (6.00s - 7.00s, 60f): The iconic 1.0s uncomfortable deadpan silence ---
                rig.Dad.localRotation = Quaternion.Euler(0f, 52f, 0f);
                for (int f = 0; f < 60; f++)
                {
                    kitchenCam.transform.localPosition = _isReel ? new Vector3(0.05f, 2.55f, -7.25f) : new Vector3(-0.1f, 2.35f, -5.6f);
                    kitchenCam.transform.LookAt(rig.Root.transform.TransformPoint(new Vector3(0.05f, _isReel ? 1.85f : 1.55f, 0.9f)));
                    kitchenCam.fieldOfView = _isReel ? 56f : 52f;
                    CaptureCameraFrame(kitchenCam, writeFile: true);
                    yield return null;
                }

                // --- 1D (7.00s - 11.80s, 288f): Dad stiffly rotates toward Kid & commands him to buy MOTOR BRAWL! ---
                for (int f = 0; f < 288; f++)
                {
                    float t = f / 60f;
                    if (f < 200)
                    {
                        // Dad rigidly pivots toward Kid/Camera (linear, zero easing!) while camera creeps closer to Dad's glasses
                        float turn = Mathf.Clamp01(t / 0.65f);
                        rig.Dad.localRotation = Quaternion.Euler(0f, Mathf.Lerp(52f, 24f, turn), 0f);
                        float jawTalk = (f >= 6 && f <= 185) ? Mathf.Abs(Mathf.Sin(t * 15f)) * 0.08f : 0f;
                        rig.DadMouth.localScale = new Vector3(0.36f, 0.06f + jawTalk, 0.08f);

                        float creep = f / 200f;
                        kitchenCam.transform.localPosition = _isReel
                            ? Vector3.Lerp(new Vector3(1.15f, 2.28f, -3.2f), new Vector3(1.25f, 2.32f, -1.85f), creep)
                            : Vector3.Lerp(new Vector3(0.75f, 2.28f, -2.5f), new Vector3(1.05f, 2.32f, -1.05f), creep);
                        kitchenCam.transform.LookAt(rig.DadHead.position + Vector3.down * 0.05f);
                        kitchenCam.fieldOfView = _isReel ? Mathf.Lerp(54f, 44f, creep) : Mathf.Lerp(46f, 36f, creep);

                        if (f == 6)
                            SetSubtitle(subtitleBg, subtitleText, isCa
                                ? "PARE: Fill meu. La mare ja no hi és. Ara compra el MOTOR BRAWL."
                                : "DAD: My son. Your mom is gone. Now go buy MOTOR BRAWL.");
                    }
                    else
                    {
                        // Cut to Swirl-Kid dead-eyed close-up: stiff robot nod!
                        rig.DadMouth.localScale = new Vector3(0.36f, 0.06f, 0.08f);
                        float kt = (f - 200) / 60f;
                        float nod = Mathf.Sin(Mathf.Clamp01(kt / 0.65f) * Mathf.PI) * 18f;
                        rig.KidHead.localRotation = Quaternion.Euler(nod, 0f, 0f);

                        kitchenCam.transform.localPosition = _isReel ? new Vector3(0.05f, 1.95f, -2.65f) : new Vector3(0.05f, 1.85f, -1.85f);
                        kitchenCam.transform.LookAt(rig.KidHead.position + Vector3.up * 0.28f);
                        kitchenCam.fieldOfView = _isReel ? 52f : 46f;

                        if (f == 202)
                            SetSubtitle(subtitleBg, subtitleText, isCa
                                ? "NEN: D'acord, pare."
                                : "KID: Okay, Dad.");
                    }

                    CaptureCameraFrame(kitchenCam, writeFile: true);
                    yield return null;
                }

                // --- 1E (11.80s - 15.00s, 192f): "NOW IT IS TIME TO PLAY MOTOR BRAWL!" + Descending PSX Jewel Case + Static Smash Cut ---
                rig.JewelCase.SetActive(true);
                rig.DadGlowEyes.SetActive(true);
                for (int f = 0; f < 192; f++)
                {
                    float t = f / 60f;
                    // Spinning PSX '98 MOTOR BRAWL CD Case descends from heaven between Dad and Kid!
                    float drop = Mathf.Clamp01(t / 1.4f);
                    rig.JewelCase.transform.localPosition = new Vector3(_isReel ? 0.55f : 0.65f, Mathf.Lerp(_isReel ? 6.2f : 5.4f, 2.05f, drop), -0.15f);
                    rig.JewelCase.transform.localRotation = Quaternion.Euler(8f, t * 195f, Mathf.Sin(t * 4f) * 6f);

                    if (f < 136)
                    {
                        // Dramatic trembling zoom onto Dad's glowing gold eyes + floating CD case
                        float z = f / 136f;
                        Vector3 microShake = new Vector3(Mathf.Sin(t * 48f), Mathf.Cos(t * 53f), 0f) * (0.04f * z);
                        kitchenCam.transform.localPosition = (_isReel
                            ? Vector3.Lerp(new Vector3(0.85f, 2.35f, -5.1f), new Vector3(0.95f, 2.35f, -3.55f), z)
                            : Vector3.Lerp(new Vector3(0.75f, 2.2f, -3.5f), new Vector3(0.85f, 2.25f, -2.15f), z)) + microShake;
                        kitchenCam.transform.LookAt(rig.Root.transform.TransformPoint(new Vector3(0.95f, 2.15f, 0.55f)));
                        kitchenCam.fieldOfView = _isReel ? Mathf.Lerp(56f, 48f, z) : Mathf.Lerp(50f, 40f, z);
                        rig.DadMouth.localScale = new Vector3(0.42f, 0.14f + Mathf.Abs(Mathf.Sin(t * 20f)) * 0.10f, 0.08f);

                        if (f == 4)
                            SetSubtitle(subtitleBg, subtitleText, isCa
                                ? "PARE: ARA ÉS HORA DE JUGAR AL MOTOR BRAWL!"
                                : "DAD: NOW IT IS TIME TO PLAY MOTOR BRAWL!");
                    }
                    else
                    {
                        // Quick cut to Kid raising both stiff arms straight up: "Aquí anem!" / "Here we go!" -> TV Static smash cut!
                        rig.KidArmL.localRotation = Quaternion.Euler(-165f, 0f, 15f);
                        rig.KidArmR.localRotation = Quaternion.Euler(-165f, 0f, -15f);
                        kitchenCam.transform.localPosition = _isReel ? new Vector3(0.05f, 1.95f, -3.1f) : new Vector3(0.05f, 1.85f, -2.25f);
                        kitchenCam.transform.LookAt(rig.KidHead.position + Vector3.up * 0.16f);
                        kitchenCam.fieldOfView = _isReel ? 54f : 48f;

                        if (f == 138)
                            SetSubtitle(subtitleBg, subtitleText, isCa ? "NEN: Aquí anem!" : "KID: Here we go!");

                        // Last 10 frames: crisp CRT TV-static smash cut into gameplay!
                        if (f >= 182)
                        {
                            SetStaticNoise(staticNoiseImg, true, f);
                            SetSubtitle(subtitleBg, subtitleText, "");
                        }
                    }

                    CaptureCameraFrame(kitchenCam, writeFile: true);
                    yield return null;
                }
                SetStaticNoise(staticNoiseImg, false, 0);
                SetSubtitle(subtitleBg, subtitleText, "");
                DestroyKitchenStage(rig);

                // =========================================================================
                // PART 2 (15.00s - 41.50s, 1,590 frames): FRESH 2026-12-16 MOTORBRAWL '98 EDITION TRAILER!
                // =========================================================================
                var pmType = GetGameType("PlayersManager");
                var pvType = GetGameType("PlayerVehicleScript");
                var iaType = GetGameType("IA");

                // --- 2A (15.00s - 17.50s, 150f): Main Menu '98 Edition Title Slam! ---
                SceneManager.LoadScene("Menu");
                yield return null;
                yield return null;
                yield return null;
                HideBlackFadesAndCutscene(false);
                if (_isReel) AdaptMainMenuForReel();
                _reelCameraFovOverride = _isReel ? 76f : 0f;
                SetBanner(bannerBg, bannerText, "");
                _recordLiveGameplaySfx = false;
                for (int f = 0; f < 150; f++)
                {
                    HideBlackFadesAndCutscene(false);
                    if (f < 8) SetFlash(flashImage, new Color(1f, 0.92f, 0.65f, (1f - f / 8f) * 0.7f));
                    else SetFlash(flashImage, Color.clear);
                    CaptureCurrentFrame(writeFile: true);
                    yield return null;
                }

                // --- 2B (17.50s - 21.50s, 240f): ROAD MODE HIGHWAY CHAOS (Spatula, Paint, Oil, Black Hole, Bomb Jump!) ---
                GameModeConfig.ResetToDefaults();
                GameModeConfig.CurrentMode = MatchMode.Deathmatch;
                GameModeConfig.CurrentMapType = ArenaMapType.Road;
                GameModeConfig.AiPlayerCount = 3;
                yield return PrepareLobbyWithStyledCars(
                    new[] { "Cars_Red", "Cars_Blue", "Cars_Yellow", "Cars_Green" },
                    new[] { HatId.RoyalCrown, HatId.VikingHelmet, HatId.PropellerCap, HatId.ChampionHalo });

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null; yield return null; yield return new WaitForFixedUpdate();
                DismissTutorialAndFades(hideCountdown: true);
                Time.timeScale = 1f;

                Component pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                Transform[] cars = GetAllCars(pm, pmType);
                StartAllCarsAiImmediately(cars, pvType, iaType);
                for (int w = 0; w < 100; w++) { HideBlackFadesAndCutscene(true); yield return null; }

                SetBanner(bannerBg, bannerText, isCa ? "MODE CARRETERA · CAOS A 200 KM/H" : "ROAD MODE · HIGH-SPEED BRAWL");
                if (_isReel) AdaptArenaHudForReel(isRaceMode: false, bannerBg: bannerBg);
                _reelCameraFovOverride = _isReel ? 76f : 0f;
                _recordLiveGameplaySfx = true;
                for (int f = 0; f < 240; f++)
                {
                    HideBlackFadesAndCutscene(true);
                    if (f == 18 && cars[0] != null) TriggerPaintGun(cars[0]);
                    if (f == 52 && cars[1] != null) TriggerSpatula(cars[1]);
                    if (f == 88 && cars[2] != null) TriggerOilGun(cars[2]);
                    if (f == 124 && cars[3] != null) TriggerBombJump(cars[3]);
                    if (f == 162 && cars[0] != null) TriggerShockwave(cars[0]);
                    if (f == 196 && cars[1] != null) TriggerGravityBlackHole(cars[1]);
                    CaptureCurrentFrame(writeFile: true);
                    yield return null;
                }
                _recordLiveGameplaySfx = false;

                // --- 2C (21.50s - 25.50s, 240f): DERBY ARENA SMASH KOs & BOX FRENZY! ---
                CleanupPlayersManagers();
                yield return null;
                GameModeConfig.ResetToDefaults();
                GameModeConfig.CurrentMode = MatchMode.Deathmatch;
                GameModeConfig.CurrentMapType = ArenaMapType.DerbyArena;
                GameModeConfig.AiPlayerCount = 3;
                yield return PrepareLobbyWithStyledCars(
                    new[] { "Cars_Red", "Cars_Blue", "Cars_Yellow", "Cars_Green" },
                    new[] { HatId.VikingHelmet, HatId.PropellerCap, HatId.TopHat, HatId.ChampionHalo });

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null; yield return null; yield return new WaitForFixedUpdate();
                DismissTutorialAndFades(hideCountdown: true);
                Time.timeScale = 1f;

                pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                cars = GetAllCars(pm, pmType);
                StartAllCarsAiImmediately(cars, pvType, iaType);
                var derbyType = GetGameType("MotorBrawl.Derby.DerbyArenaManager");
                Component derbyMgr = UnityEngine.Object.FindObjectOfType(derbyType, true) as Component;
                for (int w = 0; w < 24; w++) { HideBlackFadesAndCutscene(true); yield return null; }
                StageDerbyCenterCrash(cars);

                SetBanner(bannerBg, bannerText, isCa ? "ARENA DERBY · KOs A COPS DE XAPA" : "DERBY ARENA · SMASH RING-OUTS");
                if (_isReel) AdaptArenaHudForReel(isRaceMode: false, bannerBg: bannerBg);
                _reelCameraFovOverride = _isReel ? 84f : 0f;
                _recordLiveGameplaySfx = true;
                for (int f = 0; f < 240; f++)
                {
                    HideBlackFadesAndCutscene(true);
                    if (f == 22 && cars[0] != null) TriggerShockwave(cars[0]);
                    if (f == 75 && cars[1] != null) TriggerGravityBlackHole(cars[1]);
                    if (f == 130 && cars[2] != null) TriggerHotPotatoBomb(cars[2]);
                    if (f == 165 && derbyMgr != null)
                        derbyType.GetMethod("TriggerChaosEvent", AllFlags)?.Invoke(derbyMgr, new object[] { DerbyChaosEventType.BoxFrenzy });
                    if (f == 190 && cars[3] != null) TriggerBombJump(cars[3]);
                    CaptureCurrentFrame(writeFile: true);
                    yield return null;
                }
                _recordLiveGameplaySfx = false;

                // --- 2D (25.50s - 29.50s, 240f): TOILET ARENA FLUSHING VORTEX! ---
                CleanupPlayersManagers();
                yield return null;
                GameModeConfig.ResetToDefaults();
                GameModeConfig.CurrentMode = MatchMode.Deathmatch;
                GameModeConfig.CurrentMapType = ArenaMapType.ToiletArena;
                GameModeConfig.AiPlayerCount = 3;
                yield return PrepareLobbyWithStyledCars(
                    new[] { "Cars_Turquoise", "Cars_Orange", "Cars_Red", "Cars_Yellow" },
                    new[] { HatId.TrafficCone, HatId.RoyalCrown, HatId.VikingHelmet, HatId.PropellerCap });

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null; yield return null; yield return new WaitForFixedUpdate();
                DismissTutorialAndFades(hideCountdown: true);
                Time.timeScale = 1f;

                pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                cars = GetAllCars(pm, pmType);
                StartAllCarsAiImmediately(cars, pvType, iaType);
                for (int w = 0; w < 30; w++) { HideBlackFadesAndCutscene(true); yield return null; }

                SetBanner(bannerBg, bannerText, isCa ? "ARENA VÀTER · NO CAIGUIS PEL FORAT!" : "TOILET ARENA · DON'T GET FLUSHED!");
                if (_isReel) AdaptArenaHudForReel(isRaceMode: false, bannerBg: bannerBg);
                _reelCameraFovOverride = _isReel ? 84f : 0f;
                _recordLiveGameplaySfx = true;
                for (int f = 0; f < 240; f++)
                {
                    HideBlackFadesAndCutscene(true);
                    if (f == 35 && cars[0] != null) TriggerShockwave(cars[0]);
                    if (f == 110 && cars[1] != null) TriggerPaintGun(cars[1]);
                    if (f == 165 && cars[2] != null) TriggerBombJump(cars[2]);
                    CaptureCurrentFrame(writeFile: true);
                    yield return null;
                }
                _recordLiveGameplaySfx = false;

                // --- 2E-1 (29.50s - 32.50s, 180f): RACE MODE — CONSTRUCTION YARD FIGURE-8 (CRISP 360p, ZERO FLICKER!) ---
                CleanupPlayersManagers();
                yield return null;
                GameModeConfig.ResetToDefaults();
                GameModeConfig.SelectExplicitMode(MatchMode.RaceMode);
                GameModeConfig.CurrentRaceMapType = RaceMapType.ConstructionYard;
                GameModeConfig.AiPlayerCount = 3;
                yield return PrepareLobbyWithStyledCars(
                    new[] { "Cars_Red", "Cars_Yellow", "Cars_Blue", "Cars_Green" },
                    new[] { HatId.RoyalCrown, HatId.VikingHelmet, HatId.PropellerCap, HatId.ChampionHalo });

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null; yield return null; yield return new WaitForFixedUpdate();
                DismissTutorialAndFades(hideCountdown: true);
                Time.timeScale = 1f;

                pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                cars = GetAllCars(pm, pmType);
                StartAllCarsAiImmediately(cars, pvType, iaType);
                for (int w = 0; w < 24; w++) { HideBlackFadesAndCutscene(true); yield return null; }

                SetBanner(bannerBg, bannerText, isCa ? "MODE CARRERES · CIRCUIT EN VUIT" : "RACE MODE · FIGURE-8 CIRCUIT");
                if (_isReel) AdaptArenaHudForReel(isRaceMode: true, bannerBg: bannerBg);
                _reelCameraFovOverride = _isReel ? 84f : 0f;
                _recordLiveGameplaySfx = true;
                for (int f = 0; f < 180; f++)
                {
                    HideBlackFadesAndCutscene(true);
                    if (f == 45 && cars[0] != null) TriggerOilGun(cars[0]);
                    if (f == 110 && cars[1] != null) TriggerShockwave(cars[1]);
                    CaptureCurrentFrame(writeFile: true);
                    yield return null;
                }
                _recordLiveGameplaySfx = false;

                // --- 2E-2 (32.50s - 35.50s, 180f): RACE MODE — COASTAL CIRCUIT (CRISP 360p!) ---
                CleanupPlayersManagers();
                yield return null;
                GameModeConfig.ResetToDefaults();
                GameModeConfig.SelectExplicitMode(MatchMode.RaceMode);
                GameModeConfig.CurrentRaceMapType = RaceMapType.CoastalCircuit;
                GameModeConfig.AiPlayerCount = 3;
                yield return PrepareLobbyWithStyledCars(
                    new[] { "Cars_Violet", "Cars_Orange", "Cars_Turquoise", "Cars_Red" },
                    new[] { HatId.RoyalCrown, HatId.PropellerCap, HatId.ChampionHalo, HatId.TopHat });

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null; yield return null; yield return new WaitForFixedUpdate();
                DismissTutorialAndFades(hideCountdown: true);
                Time.timeScale = 1f;

                pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                cars = GetAllCars(pm, pmType);
                StartAllCarsAiImmediately(cars, pvType, iaType);
                for (int w = 0; w < 24; w++) { HideBlackFadesAndCutscene(true); yield return null; }

                SetBanner(bannerBg, bannerText, isCa ? "3 VOLTES O KO TOTAL!" : "3 LAPS OR TOTAL KO!");
                if (_isReel) AdaptArenaHudForReel(isRaceMode: true, bannerBg: bannerBg);
                _reelCameraFovOverride = _isReel ? 84f : 0f;
                _recordLiveGameplaySfx = true;
                for (int f = 0; f < 180; f++)
                {
                    HideBlackFadesAndCutscene(true);
                    if (f == 50 && cars[0] != null) TriggerBombJump(cars[0]);
                    if (f == 120 && cars[2] != null) TriggerOilGun(cars[2]);
                    CaptureCurrentFrame(writeFile: true);
                    yield return null;
                }
                _recordLiveGameplaySfx = false;

                // --- 2F (35.50s - 38.50s, 180f): GARAGE 3D HATS & 4P LOCAL/ONLINE SHOWCASE ---
                CleanupPlayersManagers();
                yield return null;
                GameModeConfig.ResetToDefaults();
                yield return PrepareLobbyWithStyledCars(
                    new[] { "Cars_Red", "Cars_Blue", "Cars_Yellow", "Cars_Green" },
                    new[] { HatId.RoyalCrown, HatId.VikingHelmet, HatId.PropellerCap, HatId.ChampionHalo });

                SetBanner(bannerBg, bannerText, isCa ? "BARRETS 3D · CAMPANYA · 4P ONLINE" : "3D HATS · CAMPAIGN · 4P ONLINE");
                if (_isReel) AdaptLobbyForReel(bannerBg);
                _reelCameraFovOverride = _isReel ? 68f : 0f;
                Component garagePm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                Transform[] garageCars = GetAllCars(garagePm, pmType);
                Camera garageCam = Camera.main;
                Vector3 garageCamBasePos = garageCam != null ? garageCam.transform.position : Vector3.zero;
                Vector3 garagePanAxis = Vector3.right;
                float garagePanSpan = 0f;
                if (_isReel && garageCam != null && garageCars[0] != null && garageCars[3] != null)
                {
                    Vector3 span = garageCars[3].position - garageCars[0].position;
                    garagePanAxis = span.sqrMagnitude > 0.01f ? span.normalized : garageCam.transform.right;
                    garagePanSpan = span.magnitude * 0.28f;
                }
                _recordLiveGameplaySfx = true;
                for (int f = 0; f < 180; f++)
                {
                    HideBlackFadesAndCutscene(true);
                    if (_isReel && garageCam != null && garagePanSpan > 0.01f)
                    {
                        float p = f / 179f;
                        float eased = p * p * (3f - 2f * p);
                        garageCam.transform.position = garageCamBasePos + garagePanAxis * Mathf.Lerp(-garagePanSpan, garagePanSpan, eased);
                    }
                    if (f == 42)
                    {
                        ApplyCarsStyle(garageCars,
                            new[] { "Cars_Orange", "Cars_Violet", "Cars_Turquoise", "Cars_Red" },
                            new[] { HatId.TopHat, HatId.RoyalCrown, HatId.TrafficCone, HatId.VikingHelmet });
                        PlayAudioManagerSfx(audioMgrType, "ChangeCarColor2_SFX");
                    }
                    else if (f == 105)
                    {
                        ApplyCarsStyle(garageCars,
                            new[] { "Cars_Red", "Cars_Blue", "Cars_Yellow", "Cars_Green" },
                            new[] { HatId.RoyalCrown, HatId.VikingHelmet, HatId.PropellerCap, HatId.ChampionHalo });
                        PlayAudioManagerSfx(audioMgrType, "ChangeCarColor4_SFX");
                    }
                    CaptureCurrentFrame(writeFile: true);
                    yield return null;
                }
                _recordLiveGameplaySfx = false;

                // --- 2G (38.50s - 41.50s, 180f): HERO OUTRO CARD ("MOTOR BRAWL '98 EDITION · WISHLIST NOW! ON STEAM") ---
                SetBanner(bannerBg, bannerText, "");
                _reelCameraFovOverride = _isReel ? 74f : 0f;
                SceneManager.LoadScene("Menu");
                yield return null;
                yield return null;
                HideBlackFadesAndCutscene(false);
                // Hide Menu UI canvases so ONLY the scrolling 3D highway shows behind our clean Hero Outro card!
                foreach (var c in UnityEngine.Object.FindObjectsOfType<Canvas>(false))
                {
                    if (c.gameObject.name == "MB_MemeTrailerOverlayCanvas" || c.gameObject.name == "MotorBrawlRetroCrtOverlay")
                        continue;
                    c.gameObject.SetActive(false);
                }
                outroRoot.SetActive(true);
                RectTransform logoRt = outroRoot.transform.Find("HeroLogo")?.GetComponent<RectTransform>();
                RectTransform ctaRt = outroRoot.transform.Find("CtaPill")?.GetComponent<RectTransform>();
                for (int f = 0; f < 180; f++)
                {
                    float t = f / 60f;
                    if (logoRt != null)
                    {
                        float pop = f < 18 ? Mathf.Lerp(1.38f, 1.0f, 1f - Mathf.Pow(1f - f / 18f, 3f)) : (1f + Mathf.Sin(t * 5f) * 0.025f);
                        logoRt.localScale = Vector3.one * pop;
                    }
                    if (ctaRt != null)
                    {
                        float pulse = 1f + Mathf.Sin(t * 9f) * 0.055f;
                        ctaRt.localScale = Vector3.one * pulse;
                    }
                    CaptureCurrentFrame(writeFile: true);
                    yield return null;
                }
                outroRoot.SetActive(false);

                // =========================================================================
                // PART 3 (41.50s - 48.00s, 390 frames): "THE MOTORBRAWL IS AGGRESSIVE" STINGER!
                // =========================================================================
                _reelCameraFovOverride = 0f;
                DisableMenuUiAndWorldForKitchen();
                Shader.SetGlobalFloat("_MB_DisablePsxJitter", 0f);
                KitchenRig stingerRig = BuildCursedKitchenStage();
                stingerRig.Mom.gameObject.SetActive(false);
                stingerRig.ScorchMark.SetActive(true);
                stingerRig.Dad.localRotation = Quaternion.Euler(0f, -15f, 0f);
                stingerRig.KidArmL.localRotation = Quaternion.Euler(0f, 0f, 12f);
                stingerRig.KidArmR.localRotation = Quaternion.Euler(0f, 0f, -12f);
                Camera sCam = stingerRig.Cam;

                // 3A (41.50s - 42.40s, 54f): Abrupt cut back to silent kitchen; Dad & Kid stare blankly
                stingerRig.Dad.localRotation = Quaternion.Euler(0f, 15f, 0f);
                for (int f = 0; f < 54; f++)
                {
                    sCam.transform.localPosition = _isReel ? new Vector3(0.55f, 2.55f, -7.25f) : new Vector3(-0.2f, 2.35f, -5.6f);
                    sCam.transform.LookAt(stingerRig.Root.transform.TransformPoint(new Vector3(_isReel ? 0.65f : 0.4f, _isReel ? 1.85f : 1.55f, 0.9f)));
                    sCam.fieldOfView = _isReel ? 56f : 52f;
                    CaptureCameraFrame(sCam, writeFile: true);
                    yield return null;
                }

                // 3B (42.40s - 44.50s, 126f): GIANT CROWNED MOTORBRAWL CAR SMASHES THROUGH KITCHEN WALL!
                stingerRig.AggressiveCar.SetActive(true);
                for (int f = 0; f < 126; f++)
                {
                    float t = f / 60f;
                    float smash = Mathf.Clamp01(t / 0.35f);
                    // Stops menacingly inches from Dad's face (x=3.95, bumper at x=1.85 vs Dad at x=1.55) while Kid deadpans!
                    stingerRig.AggressiveCar.transform.localPosition = Vector3.Lerp(new Vector3(9.5f, 0.55f, 1.1f), new Vector3(3.95f, 0.55f, 1.1f), smash);
                    stingerRig.AggressiveCar.transform.localRotation = Quaternion.Euler(Mathf.Sin(t * 28f) * 3f, -90f, 0f);
                    AnimateWallDebris(stingerRig.WallDebris, new Vector3(4.9f, 1.8f, 1.1f), t);

                    if (f < 42)
                    {
                        // Wide shot of the car crashing through the wall!
                        Vector3 shake = smash < 1f ? UnityEngine.Random.insideUnitSphere * 0.25f : Vector3.zero;
                        sCam.transform.localPosition = (_isReel ? new Vector3(0.4f, 2.75f, -8.3f) : new Vector3(-0.3f, 2.4f, -5.8f)) + shake;
                        sCam.transform.LookAt(stingerRig.Root.transform.TransformPoint(new Vector3(_isReel ? 1.35f : 1.6f, _isReel ? 1.75f : 1.45f, 1.0f)));
                        sCam.fieldOfView = _isReel ? 60f : 55f;
                    }
                    else
                    {
                        // Deadpan close-up on Swirl-Kid: "El MotorBrawl és agressiu." / "The MotorBrawl is aggressive."
                        sCam.transform.localPosition = _isReel ? new Vector3(0.05f, 1.95f, -2.65f) : new Vector3(0.05f, 1.85f, -1.85f);
                        sCam.transform.LookAt(stingerRig.KidHead.position + Vector3.up * 0.24f);
                        sCam.fieldOfView = _isReel ? 52f : 46f;
                        if (f == 42)
                            SetSubtitle(subtitleBg, subtitleText, isCa
                                ? "NEN: El MotorBrawl és agressiu."
                                : "KID: The MotorBrawl is aggressive.");
                    }

                    CaptureCameraFrame(sCam, writeFile: true);
                    yield return null;
                }

                // 3C (44.50s - 45.50s, 60f): Giant Car charges forward and yeets Dad spinning offscreen!
                SetSubtitle(subtitleBg, subtitleText, "");
                for (int f = 0; f < 60; f++)
                {
                    float t = f / 60f;
                    float ram = Mathf.Clamp01(t / 0.45f);
                    // Stops menacingly inches from Kid's shoulder (x=2.35, bumper at x=+0.25 vs Kid at x=0.0) while yeeting Dad (x=1.55)!
                    stingerRig.AggressiveCar.transform.localPosition = Vector3.Lerp(new Vector3(3.95f, 0.55f, 1.1f), new Vector3(2.35f, 0.55f, 1.1f), ram);
                    if (f >= 10)
                    {
                        float dt = (f - 10) / 60f;
                        stingerRig.Dad.localPosition = new Vector3(1.55f - dt * 16f, dt * 14f, 0.9f + dt * 5f);
                        stingerRig.Dad.localRotation = Quaternion.Euler(dt * 900f, dt * 1200f, dt * 650f);
                        AnimateExplosionPuffs(stingerRig.ExplosionPuffs, new Vector3(1.55f, 1.4f, 0.9f), dt);
                    }
                    sCam.transform.localPosition = (_isReel ? new Vector3(0.25f, 2.75f, -8.3f) : new Vector3(-0.2f, 2.4f, -5.8f)) + (f < 22 ? UnityEngine.Random.insideUnitSphere * 0.22f : Vector3.zero);
                    sCam.transform.LookAt(stingerRig.Root.transform.TransformPoint(new Vector3(0.6f, _isReel ? 1.85f : 1.6f, 1.0f)));
                    sCam.fieldOfView = _isReel ? 60f : 54f;

                    CaptureCameraFrame(sCam, writeFile: true);
                    yield return null;
                }
                HideExplosionPuffs(stingerRig.ExplosionPuffs);

                // 3D (45.50s - 48.00s, 150f): Awkward MIDI returns; Swirl-Kid stares dead-eyed at camera -> Hard cut to black!
                for (int f = 0; f < 150; f++)
                {
                    if (f < 126)
                    {
                        sCam.transform.localPosition = _isReel ? new Vector3(0.05f, 1.95f, -2.65f) : new Vector3(0.05f, 1.85f, -1.85f);
                        sCam.transform.LookAt(stingerRig.KidHead.position + Vector3.up * 0.24f);
                        sCam.fieldOfView = _isReel ? 52f : 45f;
                        stingerRig.KidHead.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(f * 0.08f) * 2f);
                        if (f == 4)
                            SetSubtitle(subtitleBg, subtitleText, isCa
                                ? "NEN: Un altre dia normal al MotorBrawl."
                                : "KID: Just another day in MotorBrawl.");
                    }
                    else
                    {
                        SetSubtitle(subtitleBg, subtitleText, "");
                        SetFlash(flashImage, Color.black);
                    }
                    CaptureCameraFrame(sCam, writeFile: true);
                    yield return null;
                }

                DestroyKitchenStage(stingerRig);
                WriteSfxEventsJson(sfxEventsPath, _sfxEvents);
                Debug.Log($"[MemeTrailerCapture] Done ({langEnv}): {_frameIndex} frames + {_sfxEvents.Count} real SFX events written to {_framesDir}");
            }
            finally
            {
                _recordLiveGameplaySfx = false;
                onSfxEvt?.RemoveEventHandler(null, sfxHandler);
                Time.captureFramerate = 0;
                Time.fixedDeltaTime = savedFixedDelta;
                Time.timeScale = 1f;
                Shader.SetGlobalFloat("_MB_DisablePsxJitter", 0f);
                if (overlayCanvasObj != null) UnityEngine.Object.Destroy(overlayCanvasObj);
                CleanupPlayersManagers();
                if (_rt != null) { _rt.Release(); UnityEngine.Object.Destroy(_rt); }
                if (_tex != null) UnityEngine.Object.Destroy(_tex);
                for (int i = 0; i < _ownedAssets.Count; i++)
                    if (_ownedAssets[i] != null) UnityEngine.Object.Destroy(_ownedAssets[i]);
                _ownedAssets.Clear();
                GameModeConfig.ResetToDefaults();
                LogAssert.ignoreFailingMessages = false;
            }
        }

        // =========================================================================
        // CURSED LOW-POLY 3D KITCHEN PARODY BUILDER (100% ORIGINAL PARODY ART!)
        // =========================================================================

        private sealed class KitchenRig
        {
            public GameObject Root;
            public Camera Cam;
            public Transform Mom, MomHead;
            public Transform Dad, DadHead, DadMouth;
            public GameObject DadSpatula, DadGlowEyes;
            public Transform Kid, KidHead, KidArmL, KidArmR;
            public GameObject JewelCase, ScorchMark, AggressiveCar;
            public Transform[] ExplosionPuffs;
            public Transform[] WallDebris;
        }

        private void DisableMenuUiAndWorldForKitchen()
        {
            foreach (var c in UnityEngine.Object.FindObjectsOfType<Canvas>(false))
            {
                if (c.gameObject.name == "MB_MemeTrailerOverlayCanvas" || c.gameObject.name == "MotorBrawlRetroCrtOverlay")
                    continue;
                c.gameObject.SetActive(false);
            }
            Camera mainCam = Camera.main;
            if (mainCam != null) mainCam.enabled = false;
        }

        private KitchenRig BuildCursedKitchenStage()
        {
            var rig = new KitchenRig();
            rig.Root = new GameObject("MB_CursedKitchenStage");
            rig.Root.transform.position = new Vector3(0f, 300f, 0f); // High isolated stage far from Menu highway!
            Transform r = rig.Root.transform;

            // Dedicated camera with URP data so RetroPixelatePass runs automatically!
            GameObject camGo = new GameObject("KitchenCam");
            camGo.transform.SetParent(r, false);
            camGo.tag = "MainCamera";
            rig.Cam = camGo.AddComponent<Camera>();
            Type urpCamType = GetGameType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData");
            if (urpCamType != null) camGo.AddComponent(urpCamType);
            rig.Cam.clearFlags = CameraClearFlags.SolidColor;
            rig.Cam.backgroundColor = new Color(0.11f, 0.13f, 0.10f, 1f);
            rig.Cam.nearClipPlane = 0.1f;
            rig.Cam.farClipPlane = 80f;

            // Harsh eerie kitchen fluorescent ceiling light
            GameObject lightGo = new GameObject("KitchenFluorescentLight");
            lightGo.transform.SetParent(r, false);
            lightGo.transform.localPosition = new Vector3(0f, 4.4f, -1.5f);
            lightGo.transform.localRotation = Quaternion.Euler(52f, -20f, 0f);
            Light lt = lightGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.range = 28f;
            lt.intensity = 2.6f;
            lt.color = new Color(0.98f, 1.0f, 0.88f, 1f);

            // Materials using MotorBrawl's authentic crusty PSX CarToonOutline shader!
            Material wallMat = MakePsxMat(new Color(0.84f, 0.82f, 0.56f, 1f), 0.18f);
            Material cabinetMat = MakePsxMat(new Color(0.46f, 0.60f, 0.36f, 1f), 0.16f);
            Material counterMat = MakePsxMat(new Color(0.76f, 0.72f, 0.64f, 1f), 0.12f);
            Material fridgeMat = MakePsxMat(new Color(0.86f, 0.90f, 0.88f, 1f), 0.12f);
            Material woodMat = MakePsxMat(new Color(0.54f, 0.34f, 0.18f, 1f), 0.14f);
            Material darkMat = MakePsxMat(new Color(0.12f, 0.12f, 0.14f, 1f), 0.08f);
            Material redMat = MakePsxMat(new Color(0.90f, 0.18f, 0.16f, 1f), 0.14f);
            Material goldMat = MakePsxMat(new Color(1.0f, 0.82f, 0.12f, 1f), 0.08f);
            Material whiteMat = MakePsxMat(new Color(0.97f, 0.97f, 0.96f, 1f), 0.04f);

            // Garish checkerboard kitchen linoleum floor (expanded room height/size in 9:16 Reel so wide portrait shots never see outside!)
            Texture2D checkerTex = BuildCheckerTex(new Color32(226, 224, 198, 255), new Color32(106, 128, 92, 255));
            Material floorMat = MakeTexturedMat(checkerTex, new Vector2(8f, 8f));
            float roomSize = _isReel ? 24f : 14f;
            float wallH = _isReel ? 11.4f : 5.4f;
            float wallMidY = _isReel ? 5.5f : 2.5f;
            float ceilY = _isReel ? 11.2f : 5.2f;
            MakePrim(PrimitiveType.Cube, "Floor", r, new Vector3(0f, -0.2f, 0f), new Vector3(roomSize, 0.4f, roomSize), floorMat);
            MakePrim(PrimitiveType.Cube, "Ceiling", r, new Vector3(0f, ceilY, 0f), new Vector3(roomSize, 0.4f, roomSize), wallMat);
            MakePrim(PrimitiveType.Cube, "BackWall", r, new Vector3(0f, wallMidY, 4.2f), new Vector3(roomSize, wallH, 0.4f), wallMat);
            MakePrim(PrimitiveType.Cube, "LeftWall", r, new Vector3(-5.8f, wallMidY, 0f), new Vector3(0.4f, wallH, roomSize), wallMat);
            MakePrim(PrimitiveType.Cube, "RightWall", r, new Vector3(5.8f, wallMidY, 0f), new Vector3(0.4f, wallH, roomSize), wallMat);

            // Retro kitchen counters, stove, fridge, table, CRT TV & crooked MotorBrawl '98 wall poster!
            MakePrim(PrimitiveType.Cube, "Counter", r, new Vector3(-2.4f, 0.65f, 3.3f), new Vector3(6.2f, 1.3f, 1.2f), cabinetMat);
            MakePrim(PrimitiveType.Cube, "CounterTop", r, new Vector3(-2.4f, 1.35f, 3.25f), new Vector3(6.4f, 0.14f, 1.35f), counterMat);
            MakePrim(PrimitiveType.Cube, "UpperCabinet", r, new Vector3(-2.4f, 3.55f, 3.65f), new Vector3(5.8f, 1.2f, 0.75f), cabinetMat);
            MakePrim(PrimitiveType.Cube, "Fridge", r, new Vector3(2.8f, 1.85f, 3.2f), new Vector3(1.75f, 3.7f, 1.55f), fridgeMat);
            MakePrim(PrimitiveType.Cube, "FridgeHandle", r, new Vector3(2.15f, 2.2f, 2.38f), new Vector3(0.09f, 0.9f, 0.12f), darkMat);

            // Dining table + absurd single floating cube of green "dinner"
            MakePrim(PrimitiveType.Cube, "TableTop", r, new Vector3(-2.8f, 1.05f, -0.9f), new Vector3(2.3f, 0.14f, 1.5f), woodMat);
            MakePrim(PrimitiveType.Cube, "TableLeg", r, new Vector3(-2.8f, 0.5f, -0.9f), new Vector3(0.28f, 1.0f, 0.28f), woodMat);
            MakePrim(PrimitiveType.Cylinder, "Plate", r, new Vector3(-2.6f, 1.15f, -0.9f), new Vector3(0.65f, 0.03f, 0.65f), whiteMat);
            MakePrim(PrimitiveType.Cube, "CursedDinnerCube", r, new Vector3(-2.6f, 1.32f, -0.9f), new Vector3(0.32f, 0.26f, 0.32f), cabinetMat);

            // Retro CRT TV in corner + crooked framed MotorBrawl poster on back wall!
            MakePrim(PrimitiveType.Cube, "TvBox", r, new Vector3(-4.5f, 1.35f, 2.1f), new Vector3(1.1f, 0.95f, 0.9f), darkMat);
            MakePrim(PrimitiveType.Cube, "TvStand", r, new Vector3(-4.5f, 0.45f, 2.1f), new Vector3(1.2f, 0.9f, 0.95f), woodMat);
            Texture2D titleTex = LoadTitleTexture();
            if (titleTex != null)
            {
                Material posterMat = MakeUnlitTexturedMat(titleTex);
                GameObject poster = MakePrim(PrimitiveType.Quad, "WallPoster", r, new Vector3(-0.2f, 4.45f, 3.92f), new Vector3(3.4f, 0.78f, 1f), posterMat);
                poster.transform.localRotation = Quaternion.Euler(0f, 0f, -3f);
                GameObject tvScreen = MakePrim(PrimitiveType.Quad, "TvScreen", r, new Vector3(-4.5f, 1.38f, 1.63f), new Vector3(0.88f, 0.56f, 1f), posterMat);
                tvScreen.transform.localRotation = Quaternion.identity;
            }

            // Smoking floor scorch mark (hidden until Zap!)
            rig.ScorchMark = MakePrim(PrimitiveType.Cylinder, "ScorchMark", r, new Vector3(-1.35f, 0.03f, 0.9f), new Vector3(1.9f, 0.02f, 1.9f), darkMat);
            rig.ScorchMark.SetActive(false);

            // 1. MOM (boxy pink/teal dress, white apron, big sphere head, bun, blank wide googly eyes, cooking pot)
            rig.Mom = new GameObject("ParodyMom").transform;
            rig.Mom.SetParent(r, false);
            rig.Mom.localPosition = new Vector3(-3.3f, 0f, 1.4f);
            Material skinMat = MakePsxMat(new Color(0.96f, 0.78f, 0.64f, 1f), 0.12f);
            Material momDressMat = MakePsxMat(new Color(0.22f, 0.72f, 0.52f, 1f), 0.16f);
            Material momHairMat = MakePsxMat(new Color(0.56f, 0.24f, 0.14f, 1f), 0.16f);
            MakePrim(PrimitiveType.Cylinder, "Dress", rig.Mom, new Vector3(0f, 0.9f, 0f), new Vector3(0.75f, 0.85f, 0.58f), momDressMat);
            MakePrim(PrimitiveType.Cube, "Apron", rig.Mom, new Vector3(0f, 0.95f, -0.31f), new Vector3(0.52f, 0.82f, 0.06f), whiteMat);
            MakePrim(PrimitiveType.Cube, "ArmL", rig.Mom, new Vector3(-0.55f, 1.25f, -0.25f), new Vector3(0.18f, 0.18f, 0.75f), skinMat);
            MakePrim(PrimitiveType.Cube, "ArmR", rig.Mom, new Vector3(0.55f, 1.25f, -0.25f), new Vector3(0.18f, 0.18f, 0.75f), skinMat);
            MakePrim(PrimitiveType.Cylinder, "DinnerPot", rig.Mom, new Vector3(0f, 1.28f, -0.68f), new Vector3(0.58f, 0.22f, 0.58f), counterMat);

            rig.MomHead = new GameObject("MomHead").transform;
            rig.MomHead.SetParent(rig.Mom, false);
            rig.MomHead.localPosition = new Vector3(0f, 2.08f, 0f);
            MakePrim(PrimitiveType.Sphere, "Skull", rig.MomHead, Vector3.zero, new Vector3(0.72f, 0.78f, 0.68f), skinMat);
            MakePrim(PrimitiveType.Sphere, "Bun", rig.MomHead, new Vector3(0f, 0.42f, 0.12f), new Vector3(0.58f, 0.48f, 0.56f), momHairMat);
            MakePrim(PrimitiveType.Sphere, "HairL", rig.MomHead, new Vector3(-0.34f, 0.15f, 0.08f), new Vector3(0.32f, 0.44f, 0.42f), momHairMat);
            MakePrim(PrimitiveType.Sphere, "HairR", rig.MomHead, new Vector3(0.34f, 0.15f, 0.08f), new Vector3(0.32f, 0.44f, 0.42f), momHairMat);
            AddUncannyEyes(rig.MomHead, 0.15f, 0.08f, -0.30f, 0.20f, whiteMat, darkMat);
            MakePrim(PrimitiveType.Cube, "Smile", rig.MomHead, new Vector3(0f, -0.18f, -0.32f), new Vector3(0.30f, 0.07f, 0.06f), redMat);

            // 2. DAD (tall boxy teal sweater, red tie, square jaw, glasses, pompadour, hidden Golden Spatula!)
            rig.Dad = new GameObject("ParodyDad").transform;
            rig.Dad.SetParent(r, false);
            rig.Dad.localPosition = new Vector3(1.55f, 0f, 0.9f);
            Material dadShirtMat = MakePsxMat(new Color(0.24f, 0.48f, 0.56f, 1f), 0.16f);
            Material dadPantsMat = MakePsxMat(new Color(0.68f, 0.60f, 0.42f, 1f), 0.16f);
            Material dadHairMat = MakePsxMat(new Color(0.28f, 0.18f, 0.12f, 1f), 0.16f);
            MakePrim(PrimitiveType.Cube, "Legs", rig.Dad, new Vector3(0f, 0.55f, 0f), new Vector3(0.64f, 1.1f, 0.42f), dadPantsMat);
            MakePrim(PrimitiveType.Cube, "Torso", rig.Dad, new Vector3(0f, 1.52f, 0f), new Vector3(0.82f, 0.95f, 0.48f), dadShirtMat);
            MakePrim(PrimitiveType.Cube, "Tie", rig.Dad, new Vector3(0f, 1.50f, -0.26f), new Vector3(0.14f, 0.68f, 0.05f), redMat);
            GameObject dArmL = MakePrim(PrimitiveType.Cube, "ArmL", rig.Dad, new Vector3(-0.56f, 1.48f, 0f), new Vector3(0.22f, 0.85f, 0.22f), dadShirtMat);
            dArmL.transform.localRotation = Quaternion.Euler(0f, 0f, -10f);
            GameObject dArmR = MakePrim(PrimitiveType.Cube, "ArmR", rig.Dad, new Vector3(0.56f, 1.48f, 0f), new Vector3(0.22f, 0.85f, 0.22f), dadShirtMat);
            dArmR.transform.localRotation = Quaternion.Euler(0f, 0f, 10f);

            // Giant oversized MotorBrawl Golden Spatula!
            rig.DadSpatula = new GameObject("DadGoldenSpatula");
            rig.DadSpatula.transform.SetParent(rig.Dad, false);
            rig.DadSpatula.transform.localPosition = new Vector3(-0.55f, 1.52f, -0.35f);
            MakePrim(PrimitiveType.Cube, "SpatulaHandle", rig.DadSpatula.transform, new Vector3(0f, 0f, -0.85f), new Vector3(0.14f, 0.14f, 1.7f), darkMat);
            MakePrim(PrimitiveType.Cube, "SpatulaHead", rig.DadSpatula.transform, new Vector3(0f, 0f, -1.95f), new Vector3(0.72f, 0.09f, 0.95f), goldMat);
            rig.DadSpatula.SetActive(false);

            rig.DadHead = new GameObject("DadHead").transform;
            rig.DadHead.SetParent(rig.Dad, false);
            rig.DadHead.localPosition = new Vector3(0f, 2.38f, 0f);
            MakePrim(PrimitiveType.Cube, "Jaw", rig.DadHead, Vector3.zero, new Vector3(0.62f, 0.84f, 0.56f), skinMat);
            MakePrim(PrimitiveType.Cube, "BigChin", rig.DadHead, new Vector3(0f, -0.32f, -0.10f), new Vector3(0.52f, 0.28f, 0.52f), skinMat);
            MakePrim(PrimitiveType.Cube, "Nose", rig.DadHead, new Vector3(0f, 0.02f, -0.34f), new Vector3(0.16f, 0.22f, 0.24f), skinMat);
            MakePrim(PrimitiveType.Cube, "Pompadour", rig.DadHead, new Vector3(0f, 0.52f, -0.12f), new Vector3(0.68f, 0.36f, 0.78f), dadHairMat);
            AddUncannyEyes(rig.DadHead, 0.16f, 0.16f, -0.29f, 0.20f, whiteMat, darkMat);
            // Thick black geek glasses frames
            MakePrim(PrimitiveType.Cube, "GlassL", rig.DadHead, new Vector3(-0.16f, 0.16f, -0.33f), new Vector3(0.24f, 0.20f, 0.04f), darkMat);
            MakePrim(PrimitiveType.Cube, "GlassR", rig.DadHead, new Vector3(0.16f, 0.16f, -0.33f), new Vector3(0.24f, 0.20f, 0.04f), darkMat);
            MakePrim(PrimitiveType.Cube, "GlassBridge", rig.DadHead, new Vector3(0f, 0.18f, -0.34f), new Vector3(0.16f, 0.05f, 0.04f), darkMat);
            rig.DadMouth = MakePrim(PrimitiveType.Cube, "DadMouth", rig.DadHead, new Vector3(0f, -0.22f, -0.30f), new Vector3(0.36f, 0.06f, 0.08f), darkMat).transform;

            // Glowing gold meme eyes for Beat 1E!
            Material eyeGlowMat = MakeUnlitColorMat(new Color(1f, 0.86f, 0.12f, 1f));
            rig.DadGlowEyes = new GameObject("DadGlowEyes");
            rig.DadGlowEyes.transform.SetParent(rig.DadHead, false);
            MakePrim(PrimitiveType.Sphere, "GlowL", rig.DadGlowEyes.transform, new Vector3(-0.16f, 0.16f, -0.36f), Vector3.one * 0.16f, eyeGlowMat);
            MakePrim(PrimitiveType.Sphere, "GlowR", rig.DadGlowEyes.transform, new Vector3(0.16f, 0.16f, -0.36f), Vector3.one * 0.16f, eyeGlowMat);
            rig.DadGlowEyes.SetActive(false);

            // 3. SWIRL-KID (giant bulbous forehead + HUGE spiraling ice-cream-cone hair tower, red shirt w/ yellow wheel, blue shorts)
            rig.Kid = new GameObject("ParodySwirlKid").transform;
            rig.Kid.SetParent(r, false);
            rig.Kid.localPosition = new Vector3(0.05f, 0f, 0.75f);
            Material shortsMat = MakePsxMat(new Color(0.16f, 0.36f, 0.78f, 1f), 0.16f);
            Material swirlHairMat = MakePsxMat(new Color(0.34f, 0.19f, 0.09f, 1f), 0.16f);
            MakePrim(PrimitiveType.Cube, "KidLegs", rig.Kid, new Vector3(0f, 0.32f, 0f), new Vector3(0.46f, 0.64f, 0.34f), shortsMat);
            MakePrim(PrimitiveType.Cube, "KidShirt", rig.Kid, new Vector3(0f, 0.92f, 0f), new Vector3(0.56f, 0.62f, 0.38f), redMat);
            MakePrim(PrimitiveType.Sphere, "ChestEmblem", rig.Kid, new Vector3(0f, 0.95f, -0.20f), new Vector3(0.24f, 0.24f, 0.06f), goldMat);

            rig.KidArmL = new GameObject("KidArmL").transform;
            rig.KidArmL.SetParent(rig.Kid, false);
            rig.KidArmL.localPosition = new Vector3(-0.38f, 1.15f, 0f);
            MakePrim(PrimitiveType.Cube, "ArmMeshL", rig.KidArmL, new Vector3(0f, -0.25f, 0f), new Vector3(0.16f, 0.56f, 0.16f), skinMat);

            rig.KidArmR = new GameObject("KidArmR").transform;
            rig.KidArmR.SetParent(rig.Kid, false);
            rig.KidArmR.localPosition = new Vector3(0.38f, 1.15f, 0f);
            MakePrim(PrimitiveType.Cube, "ArmMeshR", rig.KidArmR, new Vector3(0f, -0.25f, 0f), new Vector3(0.16f, 0.56f, 0.16f), skinMat);

            rig.KidHead = new GameObject("KidHead").transform;
            rig.KidHead.SetParent(rig.Kid, false);
            rig.KidHead.localPosition = new Vector3(0f, 1.62f, 0f);
            // Comically massive bulbous head + spiraling 5-tier hair swirl tower!
            MakePrim(PrimitiveType.Sphere, "GiantHead", rig.KidHead, Vector3.zero, new Vector3(0.84f, 0.88f, 0.78f), skinMat);
            MakePrim(PrimitiveType.Sphere, "Swirl0", rig.KidHead, new Vector3(0f, 0.45f, -0.02f), new Vector3(0.76f, 0.36f, 0.72f), swirlHairMat);
            MakePrim(PrimitiveType.Sphere, "Swirl1", rig.KidHead, new Vector3(0.08f, 0.68f, -0.08f), new Vector3(0.60f, 0.34f, 0.58f), swirlHairMat);
            MakePrim(PrimitiveType.Sphere, "Swirl2", rig.KidHead, new Vector3(-0.04f, 0.90f, -0.14f), new Vector3(0.45f, 0.32f, 0.44f), swirlHairMat);
            MakePrim(PrimitiveType.Sphere, "Swirl3", rig.KidHead, new Vector3(0.06f, 1.10f, -0.22f), new Vector3(0.28f, 0.28f, 0.30f), swirlHairMat);
            MakePrim(PrimitiveType.Sphere, "SwirlTip", rig.KidHead, new Vector3(0.02f, 1.24f, -0.32f), new Vector3(0.16f, 0.18f, 0.22f), swirlHairMat);
            AddUncannyEyes(rig.KidHead, 0.18f, 0.04f, -0.35f, 0.24f, whiteMat, darkMat);
            MakePrim(PrimitiveType.Cube, "KidMouth", rig.KidHead, new Vector3(0f, -0.22f, -0.37f), new Vector3(0.24f, 0.05f, 0.06f), darkMat);

            // 4. Descending Spinning PSX '98 MOTOR BRAWL Jewel Case!
            rig.JewelCase = new GameObject("MotorBrawlJewelCase");
            rig.JewelCase.transform.SetParent(r, false);
            MakePrim(PrimitiveType.Cube, "CaseBody", rig.JewelCase.transform, Vector3.zero, new Vector3(1.15f, 1.15f, 0.16f), darkMat);
            if (titleTex != null)
            {
                Material coverMat = MakeUnlitTexturedMat(titleTex);
                GameObject frontCover = MakePrim(PrimitiveType.Quad, "CoverFront", rig.JewelCase.transform, new Vector3(0f, 0f, -0.09f), new Vector3(1.06f, 0.85f, 1f), coverMat);
                frontCover.transform.localRotation = Quaternion.identity;
                GameObject backCover = MakePrim(PrimitiveType.Quad, "CoverBack", rig.JewelCase.transform, new Vector3(0f, 0f, 0.09f), new Vector3(1.06f, 0.85f, 1f), coverMat);
                backCover.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            }
            rig.JewelCase.SetActive(false);

            // 5. Explosion puffs (for Mom zap & Dad yeet)
            rig.ExplosionPuffs = new Transform[10];
            Material orangeGlow = MakeUnlitColorMat(new Color(1f, 0.56f, 0.12f, 1f));
            for (int i = 0; i < rig.ExplosionPuffs.Length; i++)
            {
                GameObject puff = MakePrim(PrimitiveType.Sphere, $"Puff_{i}", r, Vector3.zero, Vector3.one * 0.6f, (i % 2 == 0) ? orangeGlow : goldMat);
                puff.SetActive(false);
                rig.ExplosionPuffs[i] = puff.transform;
            }

            // 6. Part 3 Stinger: Giant Aggressive Crowned MotorBrawl Car + Wall Debris!
            rig.AggressiveCar = new GameObject("AggressiveMotorBrawlCar");
            rig.AggressiveCar.transform.SetParent(r, false);
            MakePrim(PrimitiveType.Cube, "CarBody", rig.AggressiveCar.transform, new Vector3(0f, 0.55f, 0f), new Vector3(2.2f, 0.95f, 4.2f), redMat);
            MakePrim(PrimitiveType.Cube, "CarCabin", rig.AggressiveCar.transform, new Vector3(0f, 1.28f, -0.25f), new Vector3(1.85f, 0.72f, 2.1f), redMat);
            MakePrim(PrimitiveType.Cube, "Windshield", rig.AggressiveCar.transform, new Vector3(0f, 1.28f, 0.82f), new Vector3(1.65f, 0.54f, 0.08f), MakeUnlitColorMat(new Color(0.55f, 0.88f, 1f, 1f)));
            MakePrim(PrimitiveType.Cube, "HeadlightL", rig.AggressiveCar.transform, new Vector3(-0.72f, 0.65f, 2.12f), new Vector3(0.45f, 0.28f, 0.08f), eyeGlowMat);
            MakePrim(PrimitiveType.Cube, "HeadlightR", rig.AggressiveCar.transform, new Vector3(0.72f, 0.65f, 2.12f), new Vector3(0.45f, 0.28f, 0.08f), eyeGlowMat);
            // Giant Golden Royal Crown on roof!
            MakePrim(PrimitiveType.Cylinder, "CrownBase", rig.AggressiveCar.transform, new Vector3(0f, 1.82f, -0.25f), new Vector3(1.1f, 0.25f, 1.1f), goldMat);
            MakePrim(PrimitiveType.Cube, "CrownSpikeA", rig.AggressiveCar.transform, new Vector3(0f, 2.18f, 0.22f), new Vector3(0.28f, 0.55f, 0.28f), goldMat);
            MakePrim(PrimitiveType.Cube, "CrownSpikeB", rig.AggressiveCar.transform, new Vector3(-0.38f, 2.18f, -0.25f), new Vector3(0.28f, 0.55f, 0.28f), goldMat);
            MakePrim(PrimitiveType.Cube, "CrownSpikeC", rig.AggressiveCar.transform, new Vector3(0.38f, 2.18f, -0.25f), new Vector3(0.28f, 0.55f, 0.28f), goldMat);
            // 4 chunky wheels
            float[] wx = { -1.18f, 1.18f };
            float[] wz = { -1.35f, 1.35f };
            for (int ix = 0; ix < 2; ix++)
                for (int iz = 0; iz < 2; iz++)
                {
                    GameObject wh = MakePrim(PrimitiveType.Cylinder, $"Wheel_{ix}_{iz}", rig.AggressiveCar.transform, new Vector3(wx[ix], 0.35f, wz[iz]), new Vector3(0.85f, 0.24f, 0.85f), darkMat);
                    wh.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                }
            rig.AggressiveCar.SetActive(false);

            rig.WallDebris = new Transform[12];
            for (int i = 0; i < rig.WallDebris.Length; i++)
            {
                GameObject brk = MakePrim(PrimitiveType.Cube, $"WallBrick_{i}", r, Vector3.zero, new Vector3(0.65f, 0.45f, 0.55f), wallMat);
                brk.SetActive(false);
                rig.WallDebris[i] = brk.transform;
            }

            return rig;
        }

        private void DestroyKitchenStage(KitchenRig rig)
        {
            if (rig != null && rig.Root != null)
                UnityEngine.Object.Destroy(rig.Root);
        }

        private static void AddUncannyEyes(Transform head, float dx, float y, float z, float size, Material whiteMat, Material darkMat)
        {
            MakePrimStatic(PrimitiveType.Sphere, "EyeWhiteL", head, new Vector3(-dx, y, z), Vector3.one * size, whiteMat);
            MakePrimStatic(PrimitiveType.Sphere, "EyeWhiteR", head, new Vector3( dx, y, z), Vector3.one * size, whiteMat);
            MakePrimStatic(PrimitiveType.Sphere, "PupilL", head, new Vector3(-dx, y, z - size * 0.42f), Vector3.one * (size * 0.34f), darkMat);
            MakePrimStatic(PrimitiveType.Sphere, "PupilR", head, new Vector3( dx, y, z - size * 0.42f), Vector3.one * (size * 0.34f), darkMat);
        }

        private static void AnimateExplosionPuffs(Transform[] puffs, Vector3 origin, float t)
        {
            for (int i = 0; i < puffs.Length; i++)
            {
                if (puffs[i] == null) continue;
                bool vis = t < 0.75f;
                puffs[i].gameObject.SetActive(vis);
                if (!vis) continue;
                float ang = i * (Mathf.PI * 2f / puffs.Length);
                float rad = t * 4.5f;
                float lift = t * 3.8f + (i % 3) * 0.35f;
                puffs[i].localPosition = origin + new Vector3(Mathf.Cos(ang) * rad, lift, Mathf.Sin(ang) * rad);
                float sc = Mathf.Max(0.05f, (1f - t / 0.75f) * 1.45f);
                puffs[i].localScale = Vector3.one * sc;
            }
        }

        private static void HideExplosionPuffs(Transform[] puffs)
        {
            if (puffs == null) return;
            for (int i = 0; i < puffs.Length; i++)
                if (puffs[i] != null) puffs[i].gameObject.SetActive(false);
        }

        private static void AnimateWallDebris(Transform[] bricks, Vector3 origin, float t)
        {
            for (int i = 0; i < bricks.Length; i++)
            {
                if (bricks[i] == null) continue;
                bricks[i].gameObject.SetActive(true);
                float vx = -6.5f - (i % 4) * 2.1f;
                float vy = 3.2f + (i % 3) * 1.4f;
                float vz = ((i % 5) - 2) * 1.6f;
                Vector3 pos = origin + new Vector3(vx * t, Mathf.Max(0.25f - origin.y, vy * t - 6.5f * t * t), vz * t);
                bricks[i].localPosition = pos;
                bricks[i].localRotation = Quaternion.Euler(t * 280f * (i + 1), t * 190f, t * 230f);
            }
        }

        // =========================================================================
        // OVERLAY UI: SUBTITLES, ARCADE SECTION BANNERS, STATIC & HERO OUTRO CARD
        // =========================================================================

        private GameObject BuildTrailerOverlayCanvas(
            out Component subtitleText,
            out GameObject subtitleBg,
            out Component bannerText,
            out GameObject bannerBg,
            out Image flashImage,
            out RawImage staticNoiseImg,
            out GameObject outroRoot)
        {
            GameObject cObj = new GameObject("MB_MemeTrailerOverlayCanvas");
            Canvas canvas = cObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1200;
            CanvasScaler scaler = cObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(_capWidth, _capHeight);
            scaler.matchWidthOrHeight = 0.5f;

            object retroFont = GetGameType("MotorBrawl.Visuals.CartoonUITheme")
                ?.GetMethod("GetHighResCountdownFont", AllFlags)?.Invoke(null, null);

            // 1. Subtitle bar (Reel: centered safely above the 360px bottom IG/TikTok caption zone; 16:9: bottom-center)
            subtitleBg = new GameObject("SubtitleBg", typeof(RectTransform));
            subtitleBg.transform.SetParent(cObj.transform, false);
            RectTransform srt = subtitleBg.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(0.5f, 0f);
            srt.anchorMax = new Vector2(0.5f, 0f);
            srt.pivot = new Vector2(0.5f, 0f);
            srt.anchoredPosition = _isReel ? new Vector2(0f, 385f) : new Vector2(0f, 44f);
            srt.sizeDelta = _isReel ? new Vector2(960f, 152f) : new Vector2(1660f, 92f);
            Image sImg = subtitleBg.AddComponent<Image>();
            sImg.color = new Color(0.04f, 0.04f, 0.08f, 0.88f);
            if (_isReel)
            {
                Outline sOut = subtitleBg.AddComponent<Outline>();
                sOut.effectColor = new Color(1f, 0.86f, 0.18f, 0.9f);
                sOut.effectDistance = new Vector2(3f, -3f);
            }
            subtitleBg.SetActive(false);

            GameObject stGo = new GameObject("SubtitleText", typeof(RectTransform));
            stGo.transform.SetParent(subtitleBg.transform, false);
            RectTransform stRt = stGo.GetComponent<RectTransform>();
            stRt.anchorMin = Vector2.zero;
            stRt.anchorMax = Vector2.one;
            stRt.offsetMin = new Vector2(26f, 10f);
            stRt.offsetMax = new Vector2(-26f, -10f);
            subtitleText = CreateRetroTmpText(stGo, retroFont, "", _isReel ? 48f : 46f, _isReel ? 30f : 28f, _isReel ? 52f : 48f, new Color(1f, 0.92f, 0.22f, 1f), centered: true, wrap: _isReel);

            // 2. Gameplay section title banner (Reel: top-center safe zone below IG header; 16:9: bottom-left)
            bannerBg = new GameObject("BannerBg", typeof(RectTransform));
            bannerBg.transform.SetParent(cObj.transform, false);
            RectTransform brt = bannerBg.GetComponent<RectTransform>();
            if (_isReel)
            {
                brt.anchorMin = new Vector2(0.5f, 1f);
                brt.anchorMax = new Vector2(0.5f, 1f);
                brt.pivot = new Vector2(0.5f, 1f);
                brt.anchoredPosition = new Vector2(0f, -190f);
                brt.sizeDelta = new Vector2(920f, 88f);
            }
            else
            {
                brt.anchorMin = new Vector2(0f, 0f);
                brt.anchorMax = new Vector2(0f, 0f);
                brt.pivot = new Vector2(0f, 0f);
                brt.anchoredPosition = new Vector2(44f, 38f);
                brt.sizeDelta = new Vector2(900f, 76f);
            }
            Image bImg = bannerBg.AddComponent<Image>();
            bImg.color = new Color(0.08f, 0.06f, 0.16f, 0.92f);
            Outline bOut = bannerBg.AddComponent<Outline>();
            bOut.effectColor = new Color(1f, 0.82f, 0.16f, 1f);
            bOut.effectDistance = new Vector2(4f, -4f);
            bannerBg.SetActive(false);

            GameObject btGo = new GameObject("BannerText", typeof(RectTransform));
            btGo.transform.SetParent(bannerBg.transform, false);
            RectTransform btRt = btGo.GetComponent<RectTransform>();
            btRt.anchorMin = Vector2.zero;
            btRt.anchorMax = Vector2.one;
            btRt.offsetMin = new Vector2(22f, 6f);
            btRt.offsetMax = new Vector2(-22f, -6f);
            bannerText = CreateRetroTmpText(btGo, retroFont, "", _isReel ? 46f : 44f, 26f, _isReel ? 48f : 46f, Color.white, centered: _isReel, wrap: false);

            // 3. Hero Outro Card (2G) — Steam Wishlist CTA in both CA & EN!
            outroRoot = new GameObject("HeroOutroRoot", typeof(RectTransform));
            outroRoot.transform.SetParent(cObj.transform, false);
            RectTransform ort = outroRoot.GetComponent<RectTransform>();
            ort.anchorMin = Vector2.zero; ort.anchorMax = Vector2.one;
            ort.offsetMin = Vector2.zero; ort.offsetMax = Vector2.zero;
            Image oBg = outroRoot.AddComponent<Image>();
            oBg.color = new Color(0.06f, 0.04f, 0.14f, 0.82f);

            GameObject logoGo = new GameObject("HeroLogo", typeof(RectTransform));
            logoGo.transform.SetParent(outroRoot.transform, false);
            RectTransform lrt = logoGo.GetComponent<RectTransform>();
            lrt.anchorMin = new Vector2(0.5f, _isReel ? 0.72f : 0.64f);
            lrt.anchorMax = new Vector2(0.5f, _isReel ? 0.72f : 0.64f);
            lrt.sizeDelta = _isReel ? new Vector2(960f, 195f) : new Vector2(1280f, 260f);
            RawImage logoRaw = logoGo.AddComponent<RawImage>();
            Texture2D titleTex = LoadTitleTexture();
            if (titleTex != null) logoRaw.texture = titleTex;

            GameObject badgeGo = new GameObject("EditionBadge", typeof(RectTransform));
            badgeGo.transform.SetParent(outroRoot.transform, false);
            RectTransform edRt = badgeGo.GetComponent<RectTransform>();
            edRt.anchorMin = new Vector2(0.5f, _isReel ? 0.60f : 0.45f);
            edRt.anchorMax = new Vector2(0.5f, _isReel ? 0.60f : 0.45f);
            edRt.sizeDelta = _isReel ? new Vector2(880f, 68f) : new Vector2(780f, 64f);
            CreateRetroTmpText(badgeGo, retroFont, ">> 100% REAL '98 EDITION <<", _isReel ? 50f : 48f, 30f, 52f, new Color(1f, 0.84f, 0.18f, 1f), centered: true);

            GameObject ctaGo = new GameObject("CtaPill", typeof(RectTransform));
            ctaGo.transform.SetParent(outroRoot.transform, false);
            RectTransform crt = ctaGo.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0.5f, _isReel ? 0.46f : 0.30f);
            crt.anchorMax = new Vector2(0.5f, _isReel ? 0.46f : 0.30f);
            crt.sizeDelta = _isReel ? new Vector2(920f, 180f) : new Vector2(1240f, 124f);
            Image ctaImg = ctaGo.AddComponent<Image>();
            // Iconic Steam Blue + Gold arcade border for Wishlist CTA!
            ctaImg.color = new Color(0.11f, 0.47f, 0.84f, 1f);
            Outline ctaOut = ctaGo.AddComponent<Outline>();
            ctaOut.effectColor = new Color(1f, 0.88f, 0.22f, 1f);
            ctaOut.effectDistance = new Vector2(6f, -6f);

            GameObject ctaTxtGo = new GameObject("CtaLabel", typeof(RectTransform));
            ctaTxtGo.transform.SetParent(ctaGo.transform, false);
            RectTransform ctlRt = ctaTxtGo.GetComponent<RectTransform>();
            ctlRt.anchorMin = Vector2.zero; ctlRt.anchorMax = Vector2.one;
            ctlRt.offsetMin = new Vector2(24f, 10f); ctlRt.offsetMax = new Vector2(-24f, -10f);
            CreateRetroTmpText(ctaTxtGo, retroFont, "", _isReel ? 60f : 58f, 30f, _isReel ? 64f : 60f, Color.white, centered: true, wrap: _isReel);

            GameObject subGo = new GameObject("FeaturesStrip", typeof(RectTransform));
            subGo.transform.SetParent(outroRoot.transform, false);
            RectTransform fRt = subGo.GetComponent<RectTransform>();
            fRt.anchorMin = new Vector2(0.5f, _isReel ? 0.31f : 0.16f);
            fRt.anchorMax = new Vector2(0.5f, _isReel ? 0.31f : 0.16f);
            fRt.sizeDelta = _isReel ? new Vector2(920f, 118f) : new Vector2(1600f, 58f);
            CreateRetroTmpText(subGo, retroFont, "", _isReel ? 40f : 36f, 22f, _isReel ? 42f : 36f, new Color(0.92f, 0.94f, 1f, 1f), centered: true, wrap: _isReel);

            outroRoot.SetActive(false);

            // 4. Fullscreen Flash & TV Static overlays
            GameObject flashGo = new GameObject("FlashOverlay", typeof(RectTransform));
            flashGo.transform.SetParent(cObj.transform, false);
            RectTransform flRt = flashGo.GetComponent<RectTransform>();
            flRt.anchorMin = Vector2.zero; flRt.anchorMax = Vector2.one;
            flRt.offsetMin = Vector2.zero; flRt.offsetMax = Vector2.zero;
            flashImage = flashGo.AddComponent<Image>();
            flashImage.color = Color.clear;

            GameObject noiseGo = new GameObject("TvStaticOverlay", typeof(RectTransform));
            noiseGo.transform.SetParent(cObj.transform, false);
            RectTransform nRt = noiseGo.GetComponent<RectTransform>();
            nRt.anchorMin = Vector2.zero; nRt.anchorMax = Vector2.one;
            nRt.offsetMin = Vector2.zero; nRt.offsetMax = Vector2.zero;
            staticNoiseImg = noiseGo.AddComponent<RawImage>();
            staticNoiseImg.texture = BuildStaticNoiseTex();
            staticNoiseImg.gameObject.SetActive(false);

            return cObj;
        }

        private static Component CreateRetroTmpText(GameObject go, object fontAsset, string text, float size, float minSize, float maxSize, Color color, bool centered, bool wrap = false)
        {
            Type tmpType = GetGameType("TMPro.TextMeshProUGUI");
            if (tmpType == null) return null;
            Component c = go.AddComponent(tmpType);
            if (fontAsset != null) tmpType.GetProperty("font", AllFlags)?.SetValue(c, fontAsset);
            tmpType.GetProperty("text", AllFlags)?.SetValue(c, text ?? "");
            tmpType.GetProperty("fontSize", AllFlags)?.SetValue(c, size);
            tmpType.GetProperty("enableAutoSizing", AllFlags)?.SetValue(c, true);
            tmpType.GetProperty("fontSizeMin", AllFlags)?.SetValue(c, minSize);
            tmpType.GetProperty("fontSizeMax", AllFlags)?.SetValue(c, maxSize);
            tmpType.GetProperty("enableWordWrapping", AllFlags)?.SetValue(c, wrap);
            tmpType.GetProperty("color", AllFlags)?.SetValue(c, color);
            tmpType.GetProperty("raycastTarget", AllFlags)?.SetValue(c, false);
            Type alignType = GetGameType("TMPro.TextAlignmentOptions");
            if (alignType != null)
            {
                object alignVal = Enum.Parse(alignType, centered ? "Center" : "MidlineLeft");
                tmpType.GetProperty("alignment", AllFlags)?.SetValue(c, alignVal);
            }
            return c;
        }

        private static void SetTmpText(Component tmp, string text)
        {
            if (tmp == null) return;
            tmp.GetType().GetProperty("text", AllFlags)?.SetValue(tmp, text ?? "");
        }

        private void ConfigureOutroLabels(GameObject outroRoot, bool isCa)
        {
            Type tmpType = GetGameType("TMPro.TextMeshProUGUI");
            if (tmpType == null) return;
            Component cta = outroRoot.transform.Find("CtaPill/CtaLabel")?.GetComponent(tmpType);
            // F-170: Exact localized Steam Wishlist CTA across both Reel (9:16) & 16:9!
            string ctaText = isCa
                ? (_isReel ? "AFEGEIX-LO A LA LLISTA\nDE DESITJOS DE STEAM!" : "AFEGEIX-LO A LA LLISTA DE DESITJOS DE STEAM!")
                : (_isReel ? "WISHLIST NOW!\nON STEAM" : "WISHLIST NOW! ON STEAM");
            SetTmpText(cta, ctaText);

            Component feat = outroRoot.transform.Find("FeaturesStrip")?.GetComponent(tmpType);
            SetTmpText(feat, isCa
                ? (_isReel
                    ? "4P LOCAL I ONLINE · CARRETERA · DERBY\nVÀTER · CARRERES · CAMPANYA"
                    : "4P LOCAL I ONLINE  ·  CARRETERA  ·  DERBY  ·  VÀTER  ·  CARRERES  ·  CAMPANYA")
                : (_isReel
                    ? "4P LOCAL & ONLINE · ROAD · DERBY\nTOILET · RACE · CAMPAIGN"
                    : "4P LOCAL & ONLINE  ·  ROAD  ·  DERBY  ·  TOILET  ·  RACE  ·  CAMPAIGN"));
        }

        private static void AdaptMainMenuForReel()
        {
            GameObject title = GameObject.Find("gameTitle BgImage");
            if (title != null && title.TryGetComponent<RectTransform>(out RectTransform trt))
            {
                trt.sizeDelta = new Vector2(960f, 194f);
                trt.anchoredPosition = new Vector2(0f, 600f);
            }

            GameObject btns = GameObject.Find("MainMenuButtons");
            if (btns != null && btns.TryGetComponent<RectTransform>(out RectTransform brt))
            {
                brt.localScale = new Vector3(1.18f, 1.18f, 1f);
                brt.anchoredPosition = new Vector2(0f, 95f);
            }

            GameObject sticker = GameObject.Find("MB_CursedSticker");
            if (sticker != null && sticker.TryGetComponent<RectTransform>(out RectTransform stRt))
                stRt.anchoredPosition = new Vector2(230f, 415f);

            GameObject stamp = GameObject.Find("MB_BootlegStamp");
            if (stamp != null && stamp.TryGetComponent<RectTransform>(out RectTransform spRt))
            {
                spRt.anchoredPosition = new Vector2(-30f, 375f);
                spRt.sizeDelta = new Vector2(410f, 36f);
            }
        }

        private static void AdaptArenaHudForReel(bool isRaceMode, GameObject bannerBg)
        {
            // Hide wide right-edge 16:9 player cards so vertical Reel gameplay stays 100% unobstructed
            // while keeping OverheadPlayerTagHUD (P1..P4 arrows), RaceHudCanvas, and HotPotatoBombVisual active!
            GameObject hud = GameObject.Find("HUD");
            if (hud != null) hud.SetActive(false);

            if (isRaceMode)
            {
                GameObject raceBar = GameObject.Find("RaceTopBar");
                if (raceBar != null && raceBar.TryGetComponent<RectTransform>(out RectTransform rrt))
                {
                    rrt.anchoredPosition = new Vector2(0f, -185f);
                    rrt.localScale = new Vector3(1.30f, 1.30f, 1f);
                }
            }

            if (bannerBg != null && bannerBg.TryGetComponent<RectTransform>(out RectTransform brt))
                brt.anchoredPosition = new Vector2(0f, isRaceMode ? -348f : -190f);
        }

        private static void AdaptLobbyForReel(GameObject bannerBg)
        {
            // Keep clean 3D Garage cars + Hats unobstructed in vertical 9:16 format
            foreach (var c in UnityEngine.Object.FindObjectsOfType<Canvas>(false))
            {
                if (c.gameObject.name == "MB_MemeTrailerOverlayCanvas" || c.gameObject.name == "MotorBrawlRetroCrtOverlay")
                    continue;
                c.gameObject.SetActive(false);
            }
            if (bannerBg != null && bannerBg.TryGetComponent<RectTransform>(out RectTransform brt))
                brt.anchoredPosition = new Vector2(0f, -190f);
        }

        private static void SetSubtitle(GameObject bg, Component txt, string msg)
        {
            bool show = !string.IsNullOrEmpty(msg);
            if (bg != null) bg.SetActive(show);
            SetTmpText(txt, msg ?? "");
        }

        private static void SetBanner(GameObject bg, Component txt, string msg)
        {
            bool show = !string.IsNullOrEmpty(msg);
            if (bg != null) bg.SetActive(show);
            SetTmpText(txt, msg ?? "");
        }

        private static void SetFlash(Image img, Color col)
        {
            if (img != null) img.color = col;
        }

        private static void SetStaticNoise(RawImage img, bool active, int seed)
        {
            if (img == null) return;
            img.gameObject.SetActive(active);
            if (active)
                img.uvRect = new Rect((seed * 0.37f) % 1f, (seed * 0.61f) % 1f, 2f, 2f);
        }

        // =========================================================================
        // HELPERS (MATERIALS, PRIMITIVES, GAMEPLAY TRIGGERS & 1080p60 CAPTURE)
        // =========================================================================

        private Material MakePsxMat(Color col, float grime)
        {
            Shader s = Shader.Find("MotorBrawl/URP/CarToonOutline") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material m = new Material(s);
            m.color = col;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_OutlinePixels")) m.SetFloat("_OutlinePixels", 2.4f);
            if (m.HasProperty("_PsxCrushScale")) m.SetFloat("_PsxCrushScale", 0.04f);
            if (m.HasProperty("_PsxGrimeStrength")) m.SetFloat("_PsxGrimeStrength", grime);
            _ownedAssets.Add(m);
            return m;
        }

        private Material MakeUnlitColorMat(Color col)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Standard");
            Material m = new Material(s);
            m.color = col;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            _ownedAssets.Add(m);
            return m;
        }

        private Material MakeTexturedMat(Texture2D tex, Vector2 scale)
        {
            Shader s = Shader.Find("MotorBrawl/URP/WorldToonCel") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material m = new Material(s);
            if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", scale); }
            if (m.HasProperty("_MainTex")) { m.SetTexture("_MainTex", tex); m.SetTextureScale("_MainTex", scale); }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            _ownedAssets.Add(m);
            return m;
        }

        private Material MakeUnlitTexturedMat(Texture2D tex)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture") ?? Shader.Find("Standard");
            Material m = new Material(s);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            _ownedAssets.Add(m);
            return m;
        }

        private Texture2D LoadTitleTexture()
        {
            Sprite sp = Resources.Load<Sprite>("Sprites/UIImages/Game_Title2");
            if (sp != null && sp.texture != null) return sp.texture;
            return Resources.Load<Texture2D>("Sprites/UIImages/Game_Title2");
        }

        private Texture2D BuildCheckerTex(Color32 a, Color32 b)
        {
            Texture2D t = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
            Color32[] px = new Color32[64 * 64];
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                    px[y * 64 + x] = (((x / 32) + (y / 32)) & 1) == 0 ? a : b;
            t.SetPixels32(px);
            t.Apply(false, false);
            _ownedAssets.Add(t);
            return t;
        }

        private Texture2D BuildStaticNoiseTex()
        {
            Texture2D t = new Texture2D(160, 90, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
            Color32[] px = new Color32[160 * 90];
            var rng = new System.Random(1998);
            for (int i = 0; i < px.Length; i++)
            {
                byte v = (byte)rng.Next(20, 245);
                px[i] = new Color32(v, v, v, 255);
            }
            t.SetPixels32(px);
            t.Apply(false, false);
            _ownedAssets.Add(t);
            return t;
        }

        private GameObject MakePrim(PrimitiveType pt, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            return MakePrimStatic(pt, name, parent, pos, scale, mat);
        }

        private static GameObject MakePrimStatic(PrimitiveType pt, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(pt);
            go.name = name;
            Collider c = go.GetComponent<Collider>();
            if (c != null) UnityEngine.Object.Destroy(c);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null) mr.sharedMaterial = mat;
            return go;
        }

        private IEnumerator PrepareLobbyWithStyledCars(string[] matNames, HatId[] hats)
        {
            SceneManager.LoadScene("Current Building Scene");
            yield return null; yield return null; yield return null;
            HideBlackFadesAndCutscene(true);

            var pmType = GetGameType("PlayersManager");
            Component pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
            if (pm != null)
            {
                pmType.GetField("numOfPlayers", AllFlags).SetValue(pm, 4);
                Transform[] cars = GetAllCars(pm, pmType);
                ApplyCarsStyle(cars, matNames, hats);
            }
            yield return null;
        }

        private static void ApplyCarsStyle(Transform[] cars, string[] matNames, HatId[] hats)
        {
            var colorUtilType = GetGameType("MotorBrawl.Online.OnlineCarColorUtility");
            var hatAttachType = GetGameType("MotorBrawl.Cosmetics.CarHatAttachment");
            MethodInfo resolveIdx = colorUtilType?.GetMethod("ResolveColorIndex", new[] { typeof(string) });
            MethodInfo applyColor = colorUtilType?.GetMethod("ApplyColorToCar", AllFlags);
            MethodInfo equipHat = hatAttachType?.GetMethod("EquipHat", AllFlags);

            for (int i = 0; i < cars.Length && i < 4; i++)
            {
                if (cars[i] == null) continue;
                if (resolveIdx != null && applyColor != null && i < matNames.Length)
                {
                    int idx = (int)resolveIdx.Invoke(null, new object[] { matNames[i] });
                    applyColor.Invoke(null, new object[] { cars[i], idx, true, false, null });
                }
                if (hatAttachType != null && equipHat != null && i < hats.Length)
                {
                    Component hc = cars[i].GetComponent(hatAttachType) ?? cars[i].gameObject.AddComponent(hatAttachType);
                    equipHat.Invoke(hc, new object[] { hats[i] });
                }
            }
        }

        private static Transform[] GetAllCars(Component pm, Type pmType)
        {
            Transform[] cars = new Transform[4];
            if (pm == null || pmType == null) return cars;
            MethodInfo getP = pmType.GetMethod("GetPlayer", AllFlags);
            for (int i = 0; i < 4; i++) cars[i] = getP.Invoke(pm, new object[] { i }) as Transform;
            return cars;
        }

        private static void StartAllCarsAiImmediately(Transform[] cars, Type pvType, Type iaType)
        {
            for (int i = 0; i < cars.Length; i++)
            {
                if (cars[i] == null) continue;
                Component pv = cars[i].GetComponent(pvType);
                if (pv != null)
                {
                    pvType.GetField("iaEnabled", AllFlags).SetValue(pv, true);
                    pvType.GetField("timerStartRace", AllFlags).SetValue(pv, -0.5f);
                    pvType.GetField("raceStarted", AllFlags).SetValue(pv, true);
                    pvType.GetField("startAcceleration", AllFlags).SetValue(pv, true);
                }
                Component ia = cars[i].GetComponent(iaType);
                if (ia != null) iaType.GetField("enableMovement", AllFlags).SetValue(ia, true);
            }
        }

        private static void StageDerbyCenterCrash(Transform[] cars)
        {
            Vector3[] positions = { new Vector3(-7.5f, 0.55f, -2f), new Vector3(7.5f, 0.55f, 2f), new Vector3(-1.5f, 0.55f, -8f), new Vector3(2f, 0.55f, 8f) };
            Vector3[] velocities = { new Vector3(26f, 0f, 6f), new Vector3(-26f, 0f, -6f), new Vector3(5f, 0f, 24f), new Vector3(-5f, 0f, -24f) };
            for (int i = 0; i < 4 && i < cars.Length; i++)
            {
                if (cars[i] == null) continue;
                cars[i].position = positions[i];
                cars[i].rotation = Quaternion.LookRotation(new Vector3(velocities[i].x, 0f, velocities[i].z).normalized, Vector3.up);
                Rigidbody rb = cars[i].GetComponent<Rigidbody>();
                if (rb != null) { rb.position = positions[i]; rb.rotation = cars[i].rotation; rb.velocity = velocities[i]; rb.angularVelocity = Vector3.zero; }
            }
            Physics.SyncTransforms();
        }

        private static void TriggerShockwave(Transform car) { var t = GetGameType("MotorBrawl.Modifiers.ShockwaveModifier"); if (t == null) return; var c = car.GetComponent(t) ?? car.gameObject.AddComponent(t); t.GetMethod("Activate", AllFlags)?.Invoke(c, null); }
        private static void TriggerGravityBlackHole(Transform car) { var t = GetGameType("MotorBrawl.Modifiers.GravityChaosModifier"); if (t == null) return; var c = car.GetComponent(t) ?? car.gameObject.AddComponent(t); t.GetMethod("Activate", AllFlags)?.Invoke(c, new object[] { null, 12345 }); }
        private static void TriggerPaintGun(Transform car) { var t = GetGameType("PlayerPaintGun"); if (t == null) return; var c = car.GetComponent(t); if (c == null) return; t.GetField("hasPaintGun", AllFlags)?.SetValue(c, true); t.GetMethod("Activate", new[] { typeof(Quaternion) })?.Invoke(c, new object[] { Quaternion.Euler(0f, 0f, 0f) }); }
        private static void TriggerOilGun(Transform car) { var t = GetGameType("PlayerOilGun"); if (t == null) return; var c = car.GetComponent(t); if (c == null) return; t.GetField("hasOilGun", AllFlags)?.SetValue(c, true); t.GetMethod("Activate", Type.EmptyTypes)?.Invoke(c, null); }
        private static void TriggerSpatula(Transform car) { var t = GetGameType("Spatula"); if (t == null) return; var c = car.GetComponent(t); if (c == null) return; t.GetMethod("ActivateSpatula", AllFlags)?.Invoke(c, new object[] { Quaternion.Euler(90f, 180f, 0f), true }); }
        private static void TriggerBombJump(Transform car) { var pvType = GetGameType("PlayerVehicleScript"); var pv = car.GetComponent(pvType); if (pv != null) pvType.GetField("touchingGround", AllFlags)?.SetValue(pv, true); var t = GetGameType("SaltoBomba"); if (t == null) return; var c = car.GetComponent(t); if (c == null) return; t.GetMethod("Init", AllFlags)?.Invoke(c, new object[] { true }); t.GetMethod("Activate", AllFlags)?.Invoke(c, null); }
        private static void TriggerHotPotatoBomb(Transform car) { var t = GetGameType("MotorBrawl.Modifiers.HotPotatoBombModifier"); if (t == null) return; var c = car.GetComponent(t) ?? car.gameObject.AddComponent(t); t.GetMethod("Activate", AllFlags)?.Invoke(c, new object[] { 6.5f }); }

        private static void DismissTutorialAndFades(bool hideCountdown)
        {
            var tutType = GetGameType("TutorialWindow");
            Component tut = tutType != null ? UnityEngine.Object.FindObjectOfType(tutType, true) as Component : null;
            if (tut != null) tutType.GetMethod("DismissNow", AllFlags)?.Invoke(tut, null);
            HideBlackFadesAndCutscene(hideCountdown);
        }

        private static void HideBlackFadesAndCutscene(bool hideCountdown)
        {
            var cutType = GetGameType("InitCutscene");
            if (cutType != null) { var cut = UnityEngine.Object.FindObjectOfType(cutType, true) as Component; if (cut != null && cut.gameObject.activeSelf) cut.gameObject.SetActive(false); }
            if (hideCountdown) { GameObject startAnim = GameObject.Find("StartAnimation"); if (startAnim != null && startAnim.activeSelf) startAnim.SetActive(false); }
            foreach (var img in UnityEngine.Object.FindObjectsOfType<Image>(false))
            {
                string n = img.gameObject.name.ToLowerInvariant();
                if (n.Contains("fade") || n.Contains("blackbg")) img.gameObject.SetActive(false);
            }
        }

        private static void CleanupPlayersManagers()
        {
            foreach (var pm in GameObject.FindGameObjectsWithTag("PlayersManager"))
                if (pm != null) UnityEngine.Object.Destroy(pm);
        }

        private void CaptureCurrentFrame(bool writeFile)
        {
            CaptureCameraFrame(Camera.main, writeFile);
        }

        private void CaptureCameraFrame(Camera cam, bool writeFile)
        {
            if (cam == null) return;

            // F-168: Bind the 1920x1080 RenderTexture & reset camera aspect FIRST, then switch ScreenSpaceOverlay
            // canvases to ScreenSpaceCamera and re-project world-to-UI HUD elements (OverheadPlayerTagHUD, HotPotatoBombVisual,
            // MapWarningInstance) against the exact 16:9 RT camera matrix & 1920x1080 canvas rect so P1..P4 overhead arrows
            // sit pixel-for-pixel above every car identically to live 1080p gameplay!
            RenderTexture prev = cam.targetTexture;
            float prevFov = cam.fieldOfView;
            cam.targetTexture = _rt;
            if (_isReel && _reelCameraFovOverride > 1f)
                cam.fieldOfView = _reelCameraFovOverride;
            cam.ResetAspect();

            var canvases = UnityEngine.Object.FindObjectsOfType<Canvas>(false);
            var saved = new List<(Canvas c, RenderMode mode, Camera worldCam, float planeDist)>(canvases.Length);
            for (int i = 0; i < canvases.Length; i++)
            {
                Canvas c = canvases[i];
                if (c != null && c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay)
                {
                    saved.Add((c, c.renderMode, c.worldCamera, c.planeDistance));
                    c.renderMode = RenderMode.ScreenSpaceCamera;
                    c.worldCamera = cam;
                    c.planeDistance = 0.85f;
                }
            }
            Canvas.ForceUpdateCanvases();

            SyncWorldProjectedHudsForCamera(cam);
            Canvas.ForceUpdateCanvases();

            cam.Render();
            RenderTexture.active = _rt;
            _tex.ReadPixels(new Rect(0, 0, _capWidth, _capHeight), 0, 0);
            _tex.Apply(false, false);
            cam.targetTexture = prev;
            cam.fieldOfView = prevFov;
            cam.ResetAspect();
            RenderTexture.active = null;

            for (int i = 0; i < saved.Count; i++)
            {
                var s = saved[i];
                if (s.c != null)
                {
                    s.c.renderMode = s.mode;
                    s.c.worldCamera = s.worldCam;
                    s.c.planeDistance = s.planeDist;
                }
            }
            Canvas.ForceUpdateCanvases();

            if (writeFile)
            {
                _frameIndex++;
                string path = Path.Combine(_framesDir, $"frame_{_frameIndex:D5}.jpg");
                File.WriteAllBytes(path, _tex.EncodeToJPG(95));
            }
        }

        private static void SyncWorldProjectedHudsForCamera(Camera cam)
        {
            Type locBridgeType = GetGameType("MotorBrawl.Visuals.LocalizationUIBridge");
            if (locBridgeType != null)
            {
                object locInst = locBridgeType.GetProperty("Instance", AllFlags)?.GetValue(null);
                if (locInst != null)
                    locBridgeType.GetMethod("LateUpdate", AllFlags)?.Invoke(locInst, null);
            }

            Type tagHudType = GetGameType("MotorBrawl.Visuals.OverheadPlayerTagHUD");
            if (tagHudType != null)
            {
                object tagHud = tagHudType.GetProperty("Instance", AllFlags)?.GetValue(null);
                if (tagHud != null)
                    tagHudType.GetMethod("RefreshPositionsForCamera", AllFlags)?.Invoke(tagHud, new object[] { cam });
            }

            Type bombVisType = GetGameType("MotorBrawl.HotPotato.HotPotatoBombVisual");
            if (bombVisType != null)
            {
                MethodInfo upd = bombVisType.GetMethod("UpdateScreenSpaceBadgePosition", AllFlags);
                if (upd != null)
                {
                    foreach (var comp in UnityEngine.Object.FindObjectsOfType(bombVisType, false))
                        if (comp != null) upd.Invoke(comp, null);
                }
            }
        }

        private static void PlayAudioManagerSfx(Type audioMgrType, string sfxKey)
        {
            if (audioMgrType == null) return;
            object inst = audioMgrType.GetProperty("Instance", AllFlags)?.GetValue(null);
            if (inst == null) return;
            audioMgrType.GetMethod("Play_SFX", new[] { typeof(string), typeof(float) })
                ?.Invoke(inst, new object[] { sfxKey, -1f });
        }

        private static void ExportPsxSfxBank(string bankDir)
        {
            Type synthType = GetGameType("MotorBrawl.Audio.PsxRetroAudioSynthesizer");
            if (synthType == null) return;
            MethodInfo tryGet = synthType.GetMethod("TryGetRetroSfx", AllFlags);
            if (tryGet == null) return;

            var exported = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < PsxSfxExportKeys.Length; i++)
            {
                object[] args = { PsxSfxExportKeys[i], null, 0f, 1f };
                bool ok = (bool)tryGet.Invoke(null, args);
                if (!ok || !(args[1] is AudioClip clip) || string.IsNullOrEmpty(clip.name)) continue;
                if (!exported.Add(clip.name)) continue;

                string wavPath = Path.Combine(bankDir, clip.name + ".wav");
                WriteAudioClipToWav(clip, wavPath);
            }
        }

        private static void WriteAudioClipToWav(AudioClip clip, string path)
        {
            int samples = clip.samples;
            int channels = Mathf.Max(1, clip.channels);
            int freq = clip.frequency;
            float[] data = new float[samples * channels];
            clip.GetData(data, 0);

            int dataBytes = data.Length * 2;
            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (var bw = new BinaryWriter(fs))
            {
                bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
                bw.Write(36 + dataBytes);
                bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
                bw.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
                bw.Write(16);
                bw.Write((short)1); // PCM
                bw.Write((short)channels);
                bw.Write(freq);
                bw.Write(freq * channels * 2);
                bw.Write((short)(channels * 2));
                bw.Write((short)16);
                bw.Write(System.Text.Encoding.ASCII.GetBytes("data"));
                bw.Write(dataBytes);
                for (int i = 0; i < data.Length; i++)
                {
                    float clamped = Mathf.Clamp(data[i], -1f, 1f);
                    bw.Write((short)Mathf.RoundToInt(clamped * 32767f));
                }
            }
        }

        private static void WriteSfxEventsJson(string path, List<CapturedSfxEvent> events)
        {
            var sb = new System.Text.StringBuilder(events.Count * 96 + 16);
            sb.AppendLine("[");
            for (int i = 0; i < events.Count; i++)
            {
                CapturedSfxEvent e = events[i];
                string safeKey = (e.SfxKey ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");
                string safeClip = (e.ClipName ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");
                string volStr = float.IsFinite(e.Volume) ? e.Volume.ToString("F4", System.Globalization.CultureInfo.InvariantCulture) : "0.1800";
                string pitchStr = float.IsFinite(e.Pitch) ? e.Pitch.ToString("F4", System.Globalization.CultureInfo.InvariantCulture) : "1.0000";
                sb.AppendFormat(System.Globalization.CultureInfo.InvariantCulture,
                    "  {{\"frame\": {0}, \"key\": \"{1}\", \"clip\": \"{2}\", \"volume\": {3}, \"pitch\": {4}}}{5}\n",
                    e.Frame, safeKey, safeClip, volStr, pitchStr, (i + 1 < events.Count) ? "," : "");
            }
            sb.AppendLine("]");
            File.WriteAllText(path, sb.ToString());
        }
    }
}
