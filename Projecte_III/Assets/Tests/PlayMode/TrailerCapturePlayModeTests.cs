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

namespace MotorBrawl.Tests.PlayMode
{
    /// <summary>
    /// F-065: Live 1080p/30fps Metal GPU gameplay capture harness for the official Steam Trailers (EN & CA).
    /// Skips instantly when MOTORBRAWL_TRAILER_DIR is not set so regular CI/PlayMode runs stay fast.
    /// </summary>
    public class TrailerCapturePlayModeTests
    {
        private const BindingFlags AllFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        private const int CaptureWidth = 1920;
        private const int CaptureHeight = 1080;
        private const int CaptureFps = 30;

        private RenderTexture _rt;
        private Texture2D _tex;
        private int _frameIndex;
        private string _framesDir;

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
        public IEnumerator F065_CaptureSteamTrailerFootage_WhenRequested()
        {
            string outDir = Environment.GetEnvironmentVariable("MOTORBRAWL_TRAILER_DIR");
            if (string.IsNullOrEmpty(outDir) || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                yield break;

            string langEnv = (Environment.GetEnvironmentVariable("MOTORBRAWL_TRAILER_LANG") ?? "en").Trim().ToLowerInvariant();
            GameLanguage targetLang = (langEnv == "ca") ? GameLanguage.Catalan : GameLanguage.English;

            _framesDir = Path.Combine(outDir, langEnv, "frames");
            Directory.CreateDirectory(_framesDir);
            _frameIndex = 0;

            _rt = new RenderTexture(CaptureWidth, CaptureHeight, 24);
            _tex = new Texture2D(CaptureWidth, CaptureHeight, TextureFormat.RGB24, false);

            LogAssert.ignoreFailingMessages = true;
            Time.captureFramerate = CaptureFps;
            Time.timeScale = 1f;

            try
            {
                LocalizationManager.SetLanguage(targetLang, savePreference: false);
                GameModeConfig.ResetToDefaults();

                // =========================================================================
                // CLIP 01 (0.0s - 5.0s, 150 frames): Main Menu Living Highway + Mode Select
                // =========================================================================
                SceneManager.LoadScene("Menu");
                yield return null;
                yield return null;
                yield return null;
                HideBlackFadesAndCutscene();
                yield return null;

                // Warm up Metal shaders
                CaptureCurrentFrame(writeFile: false);
                CaptureCurrentFrame(writeFile: false);

                // 2.5s (75 frames) live sunny Main Menu
                for (int f = 0; f < 75; f++)
                {
                    HideBlackFadesAndCutscene();
                    CaptureCurrentFrame(writeFile: true);
                    yield return null;
                }

                // 2.5s (75 frames) Mode Select modal showcasing Deathmatch, Crown Rush, Race Mode & Road/Derby!
                var modeUiType = GetGameType("MotorBrawl.HotPotato.MainMenuModeSelectorUI");
                var modeUi = UnityEngine.Object.FindObjectOfType(modeUiType, true) as Component;
                if (modeUi != null)
                {
                    modeUiType.GetMethod("OpenModeMenu", AllFlags)?.Invoke(modeUi, new object[] { null, null });
                    for (int f = 0; f < 75; f++)
                    {
                        if (f == 25) modeUiType.GetMethod("SelectMode", AllFlags)?.Invoke(modeUi, new object[] { MatchMode.CrownRush });
                        if (f == 50) modeUiType.GetMethod("SelectMode", AllFlags)?.Invoke(modeUi, new object[] { MatchMode.RaceMode });
                        CaptureCurrentFrame(writeFile: true);
                        yield return null;
                    }
                    modeUiType.GetMethod("CloseModeMenu", AllFlags)?.Invoke(modeUi, null);
                }

                // =========================================================================
                // CLIP 02 (5.0s - 14.0s, 270 frames): Road Mode 3-2-1 Turbo Start + Combat
                // =========================================================================
                GameModeConfig.ResetToDefaults();
                GameModeConfig.CurrentMode = MatchMode.Deathmatch;
                GameModeConfig.CurrentMapType = ArenaMapType.Road;
                GameModeConfig.AiPlayerCount = 3;

                yield return PrepareLobbyWithStyledCars(
                    new[] { "Cars_Red", "Cars_Blue", "Cars_Yellow", "Cars_Green" },
                    new[] { HatId.RoyalCrown, HatId.VikingHelmet, HatId.PropellerCap, HatId.ChampionHalo });

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();

                DismissTutorialAndFades();
                Time.timeScale = 1f;

                var pmType = GetGameType("PlayersManager");
                var pvType = GetGameType("PlayerVehicleScript");
                var iaType = GetGameType("IA");
                var inputsType = GetGameType("PlayerInputs");

                Component pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                Transform[] cars = GetAllCars(pm, pmType);

                // Configure 2.2s crisp 3-2-1 countdown so P1 revs into SweetSpot ("TURBO READY!") -> "PERFECT TURBO!!"
                for (int i = 0; i < 4; i++)
                {
                    if (cars[i] == null) continue;
                    Component pv = cars[i].GetComponent(pvType);
                    Component ia = cars[i].GetComponent(iaType);
                    pvType.GetField("timerStartRace", AllFlags).SetValue(pv, 2.2f);
                    pvType.GetField("raceStarted", AllFlags).SetValue(pv, false);
                    pvType.GetField("touchingGround", AllFlags).SetValue(pv, true);
                    pvType.GetField("iaEnabled", AllFlags).SetValue(pv, i != 0);
                    if (i == 0 && ia != null)
                        iaType.GetField("parsecEnabled", AllFlags).SetValue(ia, true);
                }

                // Hold gas on P1 cleanly into golden SweetSpot then release/launch on GO
                Component p0Inputs = cars[0].GetComponent(inputsType);
                FieldInfo parsecField = inputsType.GetField("parsecP", AllFlags);
                FieldInfo fwdField = parsecField.FieldType.GetField("forward", AllFlags);

                for (int f = 0; f < 270; f++)
                {
                    HideBlackFadesAndCutscene();

                    // Hold gas frames 10..62 (~1.73s -> ~0.80 SweetSpot!)
                    if (f < 72 && p0Inputs != null)
                    {
                        object ps = parsecField.GetValue(p0Inputs);
                        fwdField.SetValue(ps, f >= 8 && f <= 62);
                        parsecField.SetValue(p0Inputs, ps);
                    }
                    else if (f == 72 && cars[0] != null)
                    {
                        // Let smart AI take over P1 right after PERFECT TURBO launch so all 4 brawl fiercely!
                        Component pv0 = cars[0].GetComponent(pvType);
                        pvType.GetField("iaEnabled", AllFlags).SetValue(pv0, true);
                    }

                    // Trigger signature power-ups cleanly during highway brawl!
                    if (f == 120 && cars[1] != null) TriggerShockwave(cars[1]);
                    if (f == 155 && cars[0] != null) TriggerPaintGun(cars[0]);
                    if (f == 190 && cars[2] != null) TriggerBombJump(cars[2]);
                    if (f == 225 && cars[3] != null) TriggerPlunger(cars[3]);

                    CaptureCurrentFrame(writeFile: true);
                    yield return null;
                }

                // =========================================================================
                // CLIP 03 (14.0s - 24.0s, 300 frames): Derby Arena Smash Bros & Wild Items
                // =========================================================================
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
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();
                DismissTutorialAndFades();
                Time.timeScale = 1f;

                pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                cars = GetAllCars(pm, pmType);
                StartAllCarsAiImmediately(cars, pvType, iaType);

                var derbyType = GetGameType("MotorBrawl.Derby.DerbyArenaManager");
                Component derbyMgr = UnityEngine.Object.FindObjectOfType(derbyType, true) as Component;

                for (int f = 0; f < 300; f++)
                {
                    HideBlackFadesAndCutscene();

                    // Choreograph iconic Derby Arena action beats on top of real AI combat!
                    if (f == 45 && cars[0] != null) TriggerGravityBlackHole(cars[0]);
                    if (f == 115 && cars[1] != null) TriggerBombJump(cars[1]);
                    if (f == 170 && cars[2] != null) TriggerShockwave(cars[2]);
                    if (f == 215 && cars[3] != null) TriggerHotPotatoBomb(cars[3]);
                    if (f == 240 && derbyMgr != null)
                        derbyType.GetMethod("TriggerChaosEvent", AllFlags)?.Invoke(derbyMgr, new object[] { DerbyChaosEventType.BoxFrenzy });

                    CaptureCurrentFrame(writeFile: true);
                    yield return null;
                }

                // =========================================================================
                // CLIP 04 (24.0s - 34.0s, 300 frames): Race Mode 3-Lap Mediterranean Circuit
                // =========================================================================
                CleanupPlayersManagers();
                yield return null;

                GameModeConfig.ResetToDefaults();
                GameModeConfig.CurrentMode = MatchMode.RaceMode;
                GameModeConfig.AiPlayerCount = 3;

                // Show off F-061 vibrant actual-car-colored standing pills (Violet, Orange, Turquoise, Red!)
                yield return PrepareLobbyWithStyledCars(
                    new[] { "Cars_Violet", "Cars_Orange", "Cars_Turquoise", "Cars_Red" },
                    new[] { HatId.RoyalCrown, HatId.PropellerCap, HatId.ChampionHalo, HatId.TrafficCone });

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();
                DismissTutorialAndFades();
                Time.timeScale = 1f;

                pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                cars = GetAllCars(pm, pmType);
                StartAllCarsAiImmediately(cars, pvType, iaType);

                // First 2.5s (75 frames): sweeping aerial crane shot gliding down to the live Start/Finish grid!
                Camera cam = Camera.main;
                Behaviour camFollow = cam != null ? cam.GetComponent(GetGameType("CameraFollow")) as Behaviour : null;
                Vector3 savedCamPos = cam != null ? cam.transform.position : Vector3.zero;
                Quaternion savedCamRot = cam != null ? cam.transform.rotation : Quaternion.identity;
                float savedFov = cam != null ? cam.fieldOfView : 60f;
                if (camFollow != null) camFollow.enabled = false;

                for (int f = 0; f < 75; f++)
                {
                    HideBlackFadesAndCutscene();
                    if (cam != null)
                    {
                        float t = Mathf.SmoothStep(0f, 1f, f / 74f);
                        cam.fieldOfView = Mathf.Lerp(54f, 60f, t);
                        cam.transform.position = Vector3.Lerp(new Vector3(0f, 118f, -52f), new Vector3(0f, 44f, -72f), t);
                        cam.transform.LookAt(Vector3.Lerp(new Vector3(0f, 0f, 4f), new Vector3(0f, 0f, -34f), t));
                    }
                    CaptureCurrentFrame(writeFile: true);
                    yield return null;
                }

                // Restore live gameplay camera for 7.5s (225 frames) of full-speed 4-car circuit racing!
                if (cam != null)
                {
                    cam.transform.position = savedCamPos;
                    cam.transform.rotation = savedCamRot;
                    cam.fieldOfView = savedFov;
                }
                if (camFollow != null) camFollow.enabled = true;

                for (int f = 0; f < 225; f++)
                {
                    HideBlackFadesAndCutscene();
                    if (f == 85 && cars[0] != null) TriggerBombJump(cars[0]);
                    if (f == 150 && cars[1] != null) TriggerShockwave(cars[1]);
                    CaptureCurrentFrame(writeFile: true);
                    yield return null;
                }

                // =========================================================================
                // CLIP 05 (34.0s - 41.0s, 210 frames): Crown Rush Golden Crown Action
                // =========================================================================
                CleanupPlayersManagers();
                yield return null;

                GameModeConfig.ResetToDefaults();
                GameModeConfig.CurrentMode = MatchMode.CrownRush;
                GameModeConfig.CurrentMapType = ArenaMapType.DerbyArena;
                GameModeConfig.CrownRushTargetScore = 250;
                GameModeConfig.AiPlayerCount = 3;

                yield return PrepareLobbyWithStyledCars(
                    new[] { "Cars_Red", "Cars_Blue", "Cars_Yellow", "Cars_Green" },
                    new[] { HatId.TrafficCone, HatId.TopHat, HatId.VikingHelmet, HatId.PropellerCap });

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();
                DismissTutorialAndFades();
                Time.timeScale = 1f;

                pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                cars = GetAllCars(pm, pmType);
                StartAllCarsAiImmediately(cars, pvType, iaType);

                var crType = GetGameType("MotorBrawl.CrownRush.CrownRushManager");
                Component cr = UnityEngine.Object.FindObjectOfType(crType, true) as Component;
                if (cr != null)
                {
                    crType.GetMethod("StartCrownRushNow", AllFlags)?.Invoke(cr, null);
                    object crEng = crType.GetProperty("Engine", AllFlags)?.GetValue(cr);
                    crEng?.GetType().GetMethod("PickupLooseCrown", AllFlags)?.Invoke(crEng, new object[] { 0 });
                }

                for (int f = 0; f < 210; f++)
                {
                    HideBlackFadesAndCutscene();
                    if (f == 95 && cr != null)
                        crType.GetMethod("NotifyPlayerCollision", AllFlags)?.Invoke(cr, new object[] { 0, 1 });
                    if (f == 155 && cr != null)
                        crType.GetMethod("NotifyPlayerCollision", AllFlags)?.Invoke(cr, new object[] { 1, 2 });
                    CaptureCurrentFrame(writeFile: true);
                    yield return null;
                }

                // =========================================================================
                // CLIP 06 (41.0s - 46.5s, 165 frames): Garage Paints & Sculpted 3D Hats
                // =========================================================================
                CleanupPlayersManagers();
                yield return null;

                GameModeConfig.ResetToDefaults();
                GameModeConfig.CurrentMode = MatchMode.Deathmatch;
                GameModeConfig.CurrentMapType = ArenaMapType.DerbyArena;

                yield return PrepareLobbyWithStyledCars(
                    new[] { "Cars_Red", "Cars_Blue", "Cars_Yellow", "Cars_Green" },
                    new[] { HatId.TrafficCone, HatId.TopHat, HatId.VikingHelmet, HatId.PropellerCap });

                pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                cars = GetAllCars(pm, pmType);
                var hatUiType = GetGameType("MotorBrawl.Cosmetics.HatPickerLobbyUI");
                Component hatUi = UnityEngine.Object.FindObjectOfType(hatUiType, true) as Component;

                string[][] paintSets =
                {
                    new[] { "Cars_Red", "Cars_Blue", "Cars_Yellow", "Cars_Green" },
                    new[] { "Cars_Violet", "Cars_Orange", "Cars_Turquoise", "Cars_Pink" },
                    new[] { "Cars_White", "Cars_Red", "Cars_BlueDark", "Cars_Yellow" }
                };
                HatId[][] hatSets =
                {
                    new[] { HatId.TrafficCone, HatId.TopHat, HatId.VikingHelmet, HatId.PropellerCap },
                    new[] { HatId.RoyalCrown, HatId.ChampionHalo, HatId.PropellerCap, HatId.VikingHelmet },
                    new[] { HatId.ChampionHalo, HatId.RoyalCrown, HatId.TopHat, HatId.TrafficCone }
                };

                for (int f = 0; f < 165; f++)
                {
                    HideBlackFadesAndCutscene();
                    if (f == 35) ApplyCarsStyle(cars, paintSets[1], hatSets[1]);
                    if (f == 70) ApplyCarsStyle(cars, paintSets[2], hatSets[2]);
                    if (f == 105 && hatUi != null)
                        hatUiType.GetMethod("ToggleGalleryModal", AllFlags)?.Invoke(hatUi, null);
                    CaptureCurrentFrame(writeFile: true);
                    yield return null;
                }
                if (hatUi != null)
                    hatUiType.GetMethod("ToggleGalleryModal", AllFlags)?.Invoke(hatUi, null);

                // =========================================================================
                // CLIP 07 (46.5s - 51.5s, 150 frames): Online Room (2.5s) + Victory (2.5s)
                // =========================================================================
                var onlineUiType = GetGameType("MotorBrawl.Online.OnlineMenuUI");
                Component onlineUi = UnityEngine.Object.FindObjectOfType(onlineUiType, true) as Component;
                var netType = GetGameType("MotorBrawl.Online.OnlineMultiplayerManager");
                object netInst = netType?.GetMethod("EnsureInstance", AllFlags)?.Invoke(null, null);

                if (onlineUi != null && netInst != null)
                {
                    onlineUiType.GetMethod("OpenModal", AllFlags)?.Invoke(onlineUi, null);
                    netType.GetMethod("StartHost", AllFlags)?.Invoke(netInst, new object[] { "MotorBrawl Grand Prix", (ushort)17811, (int?)47911 });
                    for (int f = 0; f < 75; f++)
                    {
                        HideBlackFadesAndCutscene();
                        CaptureCurrentFrame(writeFile: true);
                        yield return null;
                    }
                    netType.GetMethod("Disconnect", AllFlags)?.Invoke(netInst, null);
                    onlineUiType.GetMethod("CloseModal", AllFlags)?.Invoke(onlineUi, null);
                }

                // Victory celebration over sunny Derby Arena (2.5s = 75 frames)
                GameModeConfig.CurrentMode = MatchMode.RaceMode;
                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();
                DismissTutorialAndFades();
                Time.timeScale = 1f;

                var rmType = GetGameType("RoundManager");
                Component rm = UnityEngine.Object.FindObjectOfType(rmType, true) as Component;
                if (rm != null)
                {
                    GameObject winUi = rmType.GetField("WinnerUI", AllFlags)?.GetValue(rm) as GameObject;
                    object winTxt = rmType.GetField("WinnerText", AllFlags)?.GetValue(rm);
                    winTxt?.GetType().GetProperty("text", AllFlags)?.SetValue(winTxt, "PLAYER 1 WINS THE RACE!");
                    if (winUi != null) winUi.SetActive(true);
                }
                for (int f = 0; f < 75; f++)
                {
                    HideBlackFadesAndCutscene();
                    CaptureCurrentFrame(writeFile: true);
                    yield return null;
                }

                // =========================================================================
                // CLIP 08 (51.5s - 57.5s, 180 frames): Clean Sunny Moving Highway for Outro
                // =========================================================================
                CleanupPlayersManagers();
                yield return null;
                GameModeConfig.ResetToDefaults();

                SceneManager.LoadScene("Menu");
                yield return null;
                yield return null;
                yield return null;
                HideBlackFadesAndCutscene();

                // Hide Menu buttons & static title so Swift compositor renders the animated Steam Logo & CTA cleanly!
                GameObject btns = GameObject.Find("MainMenuButtons");
                if (btns != null) btns.SetActive(false);
                GameObject titleImg = GameObject.Find("gameTitle BgImage");
                if (titleImg != null) titleImg.SetActive(false);
                GameObject verTag = GameObject.Find("VersionTag");
                if (verTag != null) verTag.SetActive(false);

                for (int f = 0; f < 180; f++)
                {
                    HideBlackFadesAndCutscene();
                    CaptureCurrentFrame(writeFile: true);
                    yield return null;
                }

                Debug.Log($"[TrailerCapture] Finished capturing {_frameIndex} frames ({_frameIndex / (float)CaptureFps:F1}s) for lang={langEnv} at {_framesDir}");
            }
            finally
            {
                Time.captureFramerate = 0;
                Time.timeScale = 1f;
                LocalizationManager.ResetToEnglishForTests();
                GameModeConfig.ResetToDefaults();
                CleanupPlayersManagers();
                if (_rt != null) UnityEngine.Object.Destroy(_rt);
                if (_tex != null) UnityEngine.Object.Destroy(_tex);
                LogAssert.ignoreFailingMessages = false;
            }
        }

        private IEnumerator PrepareLobbyWithStyledCars(string[] matNames, HatId[] hats)
        {
            SceneManager.LoadScene("Current Building Scene");
            yield return null;
            yield return null;
            yield return null;
            HideBlackFadesAndCutscene();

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
            for (int i = 0; i < 4; i++)
                cars[i] = getP.Invoke(pm, new object[] { i }) as Transform;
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
                if (ia != null)
                    iaType.GetField("enableMovement", AllFlags).SetValue(ia, true);
            }
        }

        private static void TriggerShockwave(Transform car)
        {
            var t = GetGameType("MotorBrawl.Modifiers.ShockwaveModifier");
            if (t == null) return;
            Component c = car.GetComponent(t) ?? car.gameObject.AddComponent(t);
            t.GetMethod("Activate", AllFlags)?.Invoke(c, null);
        }

        private static void TriggerGravityBlackHole(Transform car)
        {
            var t = GetGameType("MotorBrawl.Modifiers.GravityChaosModifier");
            if (t == null) return;
            Component c = car.GetComponent(t) ?? car.gameObject.AddComponent(t);
            t.GetMethod("Activate", AllFlags)?.Invoke(c, new object[] { null, 12345 });
        }

        private static void TriggerPaintGun(Transform car)
        {
            var t = GetGameType("PlayerPaintGun");
            if (t == null) return;
            Component c = car.GetComponent(t);
            if (c == null) return;
            t.GetField("hasPaintGun", AllFlags)?.SetValue(c, true);
            t.GetMethod("Activate", new[] { typeof(Quaternion) })?.Invoke(c, new object[] { Quaternion.Euler(0f, 0f, 0f) });
        }

        private static void TriggerPlunger(Transform car)
        {
            var t = GetGameType("PlayerThrowPlunger");
            if (t == null) return;
            Component c = car.GetComponent(t);
            if (c == null) return;
            t.GetField("hasPlunger", AllFlags)?.SetValue(c, true);
            t.GetMethod("Activate", new[] { typeof(Vector3) })?.Invoke(c, new object[] { car.forward });
        }

        private static void TriggerBombJump(Transform car)
        {
            var pvType = GetGameType("PlayerVehicleScript");
            Component pv = car.GetComponent(pvType);
            if (pv != null) pvType.GetField("touchingGround", AllFlags)?.SetValue(pv, true);

            var t = GetGameType("SaltoBomba");
            if (t == null) return;
            Component c = car.GetComponent(t);
            if (c == null) return;
            t.GetMethod("Init", AllFlags)?.Invoke(c, new object[] { true });
            t.GetMethod("Activate", AllFlags)?.Invoke(c, null);
        }

        private static void TriggerHotPotatoBomb(Transform car)
        {
            var t = GetGameType("MotorBrawl.Modifiers.HotPotatoBombModifier");
            if (t == null) return;
            Component c = car.GetComponent(t) ?? car.gameObject.AddComponent(t);
            t.GetMethod("Activate", AllFlags)?.Invoke(c, new object[] { 6.5f });
        }

        private static void DismissTutorialAndFades()
        {
            var tutType = GetGameType("TutorialWindow");
            Component tut = tutType != null ? UnityEngine.Object.FindObjectOfType(tutType, true) as Component : null;
            if (tut != null) tutType.GetMethod("DismissNow", AllFlags)?.Invoke(tut, null);
            HideBlackFadesAndCutscene();
        }

        private static void HideBlackFadesAndCutscene()
        {
            var cutType = GetGameType("InitCutscene");
            if (cutType != null)
            {
                Component cut = UnityEngine.Object.FindObjectOfType(cutType, true) as Component;
                if (cut != null && cut.gameObject.activeSelf) cut.gameObject.SetActive(false);
            }
            foreach (var img in UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.Image>(false))
            {
                string n = img.gameObject.name.ToLowerInvariant();
                if (n.Contains("fade") || n.Contains("blackbg"))
                    img.gameObject.SetActive(false);
            }
        }

        private static void CleanupPlayersManagers()
        {
            foreach (var pm in GameObject.FindGameObjectsWithTag("PlayersManager"))
            {
                if (pm != null) UnityEngine.Object.Destroy(pm);
            }
        }

        private void CaptureCurrentFrame(bool writeFile)
        {
            Camera cam = Camera.main;
            if (cam == null) return;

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
                    c.planeDistance = 1.0f;
                }
            }
            Canvas.ForceUpdateCanvases();

            RenderTexture prev = cam.targetTexture;
            cam.targetTexture = _rt;
            cam.Render();
            RenderTexture.active = _rt;
            _tex.ReadPixels(new Rect(0, 0, CaptureWidth, CaptureHeight), 0, 0);
            _tex.Apply(false, false);
            cam.targetTexture = prev;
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
                File.WriteAllBytes(path, _tex.EncodeToJPG(92));
            }
        }
    }
}
