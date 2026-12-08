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
    /// F-065 / F-067: Live 1080p/30fps Metal GPU gameplay capture harness for the official Steam Trailers (EN & CA).
    /// Opens immediately on frame 1 with explosive Road Mode gameplay action!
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

                var pmType = GetGameType("PlayersManager");
                var pvType = GetGameType("PlayerVehicleScript");
                var iaType = GetGameType("IA");
                var inputsType = GetGameType("PlayerInputs");

                // =========================================================================
                // CLIP 01 (0.0s - 9.5s, 285 frames): INSTANT EXPLOSIVE ROAD MODE OPENING!
                // First 2 seconds packed with active items, impacts, paint, shockwave & jumps!
                // =========================================================================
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
                DismissTutorialAndFades(hideCountdown: true);
                Time.timeScale = 1f;

                Component pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                Transform[] cars = GetAllCars(pm, pmType);
                StartAllCarsAiImmediately(cars, pvType, iaType);

                // Warm up shaders + simulate 55 frames (~1.8s) so cars are ALREADY roaring at full speed on frame 1!
                CaptureCurrentFrame(writeFile: false);
                CaptureCurrentFrame(writeFile: false);
                for (int w = 0; w < 55; w++)
                {
                    HideBlackFadesAndCutscene(hideCountdown: true);
                    yield return null;
                }

                for (int f = 0; f < 285; f++)
                {
                    HideBlackFadesAndCutscene(hideCountdown: true);

                    // Explosive first 2 seconds (frames 0..60): constant visible power-up chaos!
                    if (f == 4  && cars[0] != null) TriggerPaintGun(cars[0]);
                    if (f == 16 && cars[1] != null) TriggerShockwave(cars[1]);
                    if (f == 30 && cars[2] != null) TriggerBombJump(cars[2]);
                    if (f == 48 && cars[3] != null) TriggerPlunger(cars[3]);
                    if (f == 62 && cars[0] != null) TriggerOilGun(cars[0]);

                    // Sustained highway combat across seconds 2..9.5!
                    if (f == 105 && cars[1] != null) TriggerGravityBlackHole(cars[1]);
                    if (f == 155 && cars[0] != null) TriggerShockwave(cars[0]);
                    if (f == 195 && cars[2] != null) TriggerPaintGun(cars[2]);
                    if (f == 230 && cars[3] != null) TriggerBombJump(cars[3]);

                    CaptureCurrentFrame(writeFile: true);
                    yield return null;
                }

                // =========================================================================
                // CLIP 02 (9.5s - 19.5s, 300 frames): DERBY ARENA SMASH & CHAOS EVENTS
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
                DismissTutorialAndFades(hideCountdown: true);
                Time.timeScale = 1f;

                pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                cars = GetAllCars(pm, pmType);
                StartAllCarsAiImmediately(cars, pvType, iaType);

                var derbyType = GetGameType("MotorBrawl.Derby.DerbyArenaManager");
                Component derbyMgr = UnityEngine.Object.FindObjectOfType(derbyType, true) as Component;

                // Pre-warm 32 frames so all 4 cars are already brawling mid-arena on frame 1 of the cut!
                for (int w = 0; w < 32; w++)
                {
                    HideBlackFadesAndCutscene(hideCountdown: true);
                    yield return null;
                }

                for (int f = 0; f < 300; f++)
                {
                    HideBlackFadesAndCutscene(hideCountdown: true);

                    if (f == 18  && cars[0] != null) TriggerGravityBlackHole(cars[0]);
                    if (f == 78  && cars[1] != null) TriggerBombJump(cars[1]);
                    if (f == 140 && cars[2] != null) TriggerShockwave(cars[2]);
                    if (f == 185 && cars[3] != null) TriggerHotPotatoBomb(cars[3]);
                    if (f == 215 && derbyMgr != null)
                        derbyType.GetMethod("TriggerChaosEvent", AllFlags)?.Invoke(derbyMgr, new object[] { DerbyChaosEventType.BoxFrenzy });

                    CaptureCurrentFrame(writeFile: true);
                    yield return null;
                }

                // =========================================================================
                // CLIP 03 (19.5s - 29.5s, 300 frames): RACE MODE 3-2-1 TURBO START + CIRCUIT
                // =========================================================================
                CleanupPlayersManagers();
                yield return null;

                GameModeConfig.ResetToDefaults();
                GameModeConfig.CurrentMode = MatchMode.RaceMode;
                GameModeConfig.AiPlayerCount = 3;

                yield return PrepareLobbyWithStyledCars(
                    new[] { "Cars_Violet", "Cars_Orange", "Cars_Turquoise", "Cars_Red" },
                    new[] { HatId.RoyalCrown, HatId.PropellerCap, HatId.ChampionHalo, HatId.TrafficCone });

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();
                DismissTutorialAndFades(hideCountdown: false);
                Time.timeScale = 1f;

                pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                cars = GetAllCars(pm, pmType);

                // First 2.5s (75 frames): live 3-2-1 hold-gas Turbo Start on the Race Mode starting grid!
                for (int i = 0; i < 4; i++)
                {
                    if (cars[i] == null) continue;
                    Component pv = cars[i].GetComponent(pvType);
                    Component ia = cars[i].GetComponent(iaType);
                    pvType.GetField("timerStartRace", AllFlags).SetValue(pv, 2.0f);
                    pvType.GetField("raceStarted", AllFlags).SetValue(pv, false);
                    pvType.GetField("touchingGround", AllFlags).SetValue(pv, true);
                    pvType.GetField("iaEnabled", AllFlags).SetValue(pv, i != 0);
                    if (i == 0 && ia != null)
                        iaType.GetField("parsecEnabled", AllFlags).SetValue(ia, true);
                }

                Component p0Inputs = cars[0] != null ? cars[0].GetComponent(inputsType) : null;
                FieldInfo parsecField = inputsType.GetField("parsecP", AllFlags);
                FieldInfo fwdField = parsecField.FieldType.GetField("forward", AllFlags);

                // Next 5.0s (150 frames): full-speed 4-car racing through turns with car-colored standing pills!
                for (int f = 0; f < 225; f++)
                {
                    HideBlackFadesAndCutscene(hideCountdown: f >= 68);

                    if (f < 66 && p0Inputs != null)
                    {
                        object ps = parsecField.GetValue(p0Inputs);
                        fwdField.SetValue(ps, f >= 5 && f <= 58);
                        parsecField.SetValue(p0Inputs, ps);
                    }
                    else if (f == 66 && cars[0] != null)
                    {
                        Component pv0 = cars[0].GetComponent(pvType);
                        pvType.GetField("iaEnabled", AllFlags).SetValue(pv0, true);
                    }

                    if (f == 125 && cars[0] != null) TriggerBombJump(cars[0]);
                    if (f == 175 && cars[1] != null) TriggerShockwave(cars[1]);

                    CaptureCurrentFrame(writeFile: true);
                    yield return null;
                }

                // Last 2.5s (75 frames): dramatic soaring aerial reveal of the full floating Mediterranean circuit!
                Camera cam = Camera.main;
                Behaviour camFollow = cam != null ? cam.GetComponent(GetGameType("CameraFollow")) as Behaviour : null;
                if (camFollow != null) camFollow.enabled = false;

                for (int f = 0; f < 75; f++)
                {
                    HideBlackFadesAndCutscene(hideCountdown: true);
                    if (cam != null)
                    {
                        float t = Mathf.SmoothStep(0f, 1f, f / 74f);
                        cam.fieldOfView = Mathf.Lerp(58f, 54f, t);
                        cam.transform.position = Vector3.Lerp(new Vector3(-18f, 64f, -66f), new Vector3(14f, 126f, -46f), t);
                        cam.transform.LookAt(Vector3.Lerp(new Vector3(0f, 0f, -14f), new Vector3(0f, 0f, 4f), t));
                    }
                    CaptureCurrentFrame(writeFile: true);
                    yield return null;
                }

                // =========================================================================
                // CLIP 04 (29.5s - 36.5s, 210 frames): CROWN RUSH GOLDEN CROWN ACTION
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
                DismissTutorialAndFades(hideCountdown: true);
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

                for (int w = 0; w < 24; w++)
                {
                    HideBlackFadesAndCutscene(hideCountdown: true);
                    yield return null;
                }

                for (int f = 0; f < 210; f++)
                {
                    HideBlackFadesAndCutscene(hideCountdown: true);
                    if (f == 75 && cr != null)
                        crType.GetMethod("NotifyPlayerCollision", AllFlags)?.Invoke(cr, new object[] { 0, 1 });
                    if (f == 145 && cr != null)
                        crType.GetMethod("NotifyPlayerCollision", AllFlags)?.Invoke(cr, new object[] { 1, 2 });
                    CaptureCurrentFrame(writeFile: true);
                    yield return null;
                }

                // =========================================================================
                // CLIP 05 (36.5s - 42.0s, 165 frames): GARAGE PAINTS & UNLOCKABLE 3D HATS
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
                    HideBlackFadesAndCutscene(hideCountdown: true);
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
                // CLIP 06 (42.0s - 47.0s, 150 frames): ONLINE ROOM (3.0s) + VICTORY (2.0s)
                // =========================================================================
                var onlineUiType = GetGameType("MotorBrawl.Online.OnlineMenuUI");
                Component onlineUi = UnityEngine.Object.FindObjectOfType(onlineUiType, true) as Component;
                var netType = GetGameType("MotorBrawl.Online.OnlineMultiplayerManager");
                object netInst = netType?.GetMethod("EnsureInstance", AllFlags)?.Invoke(null, null);

                if (onlineUi != null && netInst != null)
                {
                    onlineUiType.GetMethod("OpenModal", AllFlags)?.Invoke(onlineUi, null);
                    netType.GetMethod("StartHost", AllFlags)?.Invoke(netInst, new object[] { "MotorBrawl Grand Prix", (ushort)17812, (int?)47912 });
                    for (int f = 0; f < 90; f++)
                    {
                        HideBlackFadesAndCutscene(hideCountdown: true);
                        CaptureCurrentFrame(writeFile: true);
                        yield return null;
                    }
                    netType.GetMethod("Disconnect", AllFlags)?.Invoke(netInst, null);
                    onlineUiType.GetMethod("CloseModal", AllFlags)?.Invoke(onlineUi, null);
                }

                // Victory celebration (2.0s = 60 frames)
                GameModeConfig.CurrentMode = MatchMode.RaceMode;
                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();
                DismissTutorialAndFades(hideCountdown: true);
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
                for (int f = 0; f < 60; f++)
                {
                    HideBlackFadesAndCutscene(hideCountdown: true);
                    CaptureCurrentFrame(writeFile: true);
                    yield return null;
                }

                // =========================================================================
                // CLIP 07 (47.0s - 53.0s, 180 frames): ANIMATED MOTORBRAWL LOGO & STEAM CTA
                // =========================================================================
                CleanupPlayersManagers();
                yield return null;
                GameModeConfig.ResetToDefaults();

                SceneManager.LoadScene("Menu");
                yield return null;
                yield return null;
                yield return null;
                HideBlackFadesAndCutscene(hideCountdown: true);

                GameObject btns = GameObject.Find("MainMenuButtons");
                if (btns != null) btns.SetActive(false);
                GameObject titleImg = GameObject.Find("gameTitle BgImage");
                if (titleImg != null) titleImg.SetActive(false);
                GameObject verTag = GameObject.Find("VersionTag");
                if (verTag != null) verTag.SetActive(false);

                for (int f = 0; f < 180; f++)
                {
                    HideBlackFadesAndCutscene(hideCountdown: true);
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
            HideBlackFadesAndCutscene(hideCountdown: true);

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

        private static void TriggerOilGun(Transform car)
        {
            var t = GetGameType("PlayerOilGun");
            if (t == null) return;
            Component c = car.GetComponent(t);
            if (c == null) return;
            t.GetField("hasOilGun", AllFlags)?.SetValue(c, true);
            t.GetMethod("Activate", Type.EmptyTypes)?.Invoke(c, null);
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
            if (cutType != null)
            {
                Component cut = UnityEngine.Object.FindObjectOfType(cutType, true) as Component;
                if (cut != null && cut.gameObject.activeSelf) cut.gameObject.SetActive(false);
            }
            if (hideCountdown)
            {
                GameObject startAnim = GameObject.Find("StartAnimation");
                if (startAnim != null && startAnim.activeSelf)
                    startAnim.SetActive(false);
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
