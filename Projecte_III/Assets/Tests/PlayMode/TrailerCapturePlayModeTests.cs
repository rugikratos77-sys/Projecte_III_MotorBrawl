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
    /// F-065 / F-067 / F-068: Silky-smooth 1080p @ locked 60fps (4x MSAA, 1:1 60Hz FixedUpdate) Metal GPU
    /// gameplay capture harness for the official Steam Trailers (EN & CA).
    /// Opens with a blistering 4-shot rapid-fire explosive highlight montage in the first 6.5 seconds!
    /// Skips instantly when MOTORBRAWL_TRAILER_DIR is not set so regular CI/PlayMode runs stay fast.
    /// </summary>
    public class TrailerCapturePlayModeTests
    {
        private const BindingFlags AllFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        private const int CaptureWidth = 1920;
        private const int CaptureHeight = 1080;
        private const int CaptureFps = 60;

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

            // F-068: 4x MSAA 1080p RenderTexture + locked 1:1 60fps/60Hz FixedUpdate (ZERO 50Hz-vs-30Hz physics judder!)
            _rt = new RenderTexture(CaptureWidth, CaptureHeight, 24)
            {
                antiAliasing = 4,
                filterMode = FilterMode.Bilinear
            };
            _rt.Create();
            _tex = new Texture2D(CaptureWidth, CaptureHeight, TextureFormat.RGB24, false);

            float savedFixedDelta = Time.fixedDeltaTime;
            LogAssert.ignoreFailingMessages = true;
            Time.captureFramerate = CaptureFps;
            Time.fixedDeltaTime = 1f / CaptureFps;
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
                // HOOK A (0.0s - 1.8s, 108 frames @ 60fps): EXPLOSIVE ROAD MODE CHAOS!
                // Tight punchy FOV, full-speed 4-car brawl, Shockwave + Paintball + Black Hole + Bomb Jump!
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

                // Warm up shaders + run 110 frames (~1.8s) so cars are blazing at max highway speed!
                CaptureCurrentFrame(writeFile: false);
                CaptureCurrentFrame(writeFile: false);
                for (int w = 0; w < 110; w++)
                {
                    HideBlackFadesAndCutscene(hideCountdown: true);
                    yield return null;
                }

                // Slightly tighter FOV during the opening hook so cars & explosions look huge and dramatic!
                Camera hookCam = Camera.main;
                float origRoadFov = hookCam != null ? hookCam.fieldOfView : 60f;
                if (hookCam != null) hookCam.fieldOfView = Mathf.Max(46f, origRoadFov - 9f);

                for (int f = 0; f < 108; f++)
                {
                    HideBlackFadesAndCutscene(hideCountdown: true);
                    if (f == 2  && cars[0] != null) TriggerPaintGun(cars[0]);
                    if (f == 6  && cars[1] != null) TriggerShockwave(cars[1]);
                    if (f == 24 && cars[2] != null) TriggerBombJump(cars[2]);
                    if (f == 46 && cars[3] != null) TriggerGravityBlackHole(cars[3]);
                    if (f == 74 && cars[0] != null) TriggerPlunger(cars[0]);
                    if (f == 86 && cars[1] != null) TriggerShockwave(cars[1]);
                    CaptureCurrentFrame(writeFile: true);
                    yield return null;
                }
                if (hookCam != null) hookCam.fieldOfView = origRoadFov;

                // =========================================================================
                // HOOK B (1.8s - 3.4s, 96 frames @ 60fps): DERBY ARENA SMASH BROS FLYING KO!
                // Direct high-speed head-on Smash collision + fiery 360° Bomb Jump blast!
                // =========================================================================
                CleanupPlayersManagers();
                yield return null;
                GameModeConfig.ResetToDefaults();
                GameModeConfig.CurrentMode = MatchMode.Deathmatch;
                GameModeConfig.CurrentMapType = ArenaMapType.DerbyArena;
                GameModeConfig.AiPlayerCount = 3;

                yield return PrepareLobbyWithStyledCars(
                    new[] { "Cars_Red", "Cars_Blue", "Cars_Yellow", "Cars_Green" },
                    new[] { HatId.VikingHelmet, HatId.PropellerCap, HatId.RoyalCrown, HatId.ChampionHalo });

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();
                DismissTutorialAndFades(hideCountdown: true);
                Time.timeScale = 1f;

                pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                cars = GetAllCars(pm, pmType);
                StartAllCarsAiImmediately(cars, pvType, iaType);

                // Stage all 4 cars charging directly into a high-speed center Smash collision!
                StageDerbyCenterCrash(cars);
                for (int w = 0; w < 8; w++)
                {
                    HideBlackFadesAndCutscene(hideCountdown: true);
                    yield return null;
                }

                for (int f = 0; f < 96; f++)
                {
                    HideBlackFadesAndCutscene(hideCountdown: true);
                    if (f == 10 && cars[2] != null) TriggerBombJump(cars[2]);
                    if (f == 22 && cars[0] != null) TriggerShockwave(cars[0]);
                    if (f == 52 && cars[3] != null) TriggerGravityBlackHole(cars[3]);
                    CaptureCurrentFrame(writeFile: true);
                    yield return null;
                }

                // =========================================================================
                // HOOK C (3.4s - 5.0s, 96 frames @ 60fps): RACE MODE HIGH-SPEED CORNER DRIFT!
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
                DismissTutorialAndFades(hideCountdown: true);
                Time.timeScale = 1f;

                pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                cars = GetAllCars(pm, pmType);
                StartAllCarsAiImmediately(cars, pvType, iaType);

                // Pre-warm 55 frames (~0.9s) so all 4 cars are tearing cleanly down the straight & sweeping into Turn 1!
                for (int w = 0; w < 55; w++)
                {
                    HideBlackFadesAndCutscene(hideCountdown: true);
                    yield return null;
                }
                for (int f = 0; f < 96; f++)
                {
                    HideBlackFadesAndCutscene(hideCountdown: true);
                    if (f == 18 && cars[0] != null) TriggerBombJump(cars[0]);
                    CaptureCurrentFrame(writeFile: true);
                    yield return null;
                }

                // =========================================================================
                // HOOK D (5.0s - 6.5s, 90 frames @ 60fps): CROWN RUSH GOLDEN CROWN STEAL!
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
                StageDerbyCenterCrash(cars);

                var crType = GetGameType("MotorBrawl.CrownRush.CrownRushManager");
                Component cr = UnityEngine.Object.FindObjectOfType(crType, true) as Component;
                if (cr != null)
                {
                    crType.GetMethod("StartCrownRushNow", AllFlags)?.Invoke(cr, null);
                    object crEng = crType.GetProperty("Engine", AllFlags)?.GetValue(cr);
                    crEng?.GetType().GetMethod("PickupLooseCrown", AllFlags)?.Invoke(crEng, new object[] { 0 });
                }

                for (int w = 0; w < 12; w++)
                {
                    HideBlackFadesAndCutscene(hideCountdown: true);
                    yield return null;
                }
                for (int f = 0; f < 90; f++)
                {
                    HideBlackFadesAndCutscene(hideCountdown: true);
                    if (f == 28 && cr != null)
                        crType.GetMethod("NotifyPlayerCollision", AllFlags)?.Invoke(cr, new object[] { 0, 1 });
                    if (f == 52 && cars[2] != null) TriggerShockwave(cars[2]);
                    CaptureCurrentFrame(writeFile: true);
                    yield return null;
                }

                // =========================================================================
                // CLIP 05 (6.5s - 13.5s, 420 frames @ 60fps): ROAD MODE 3-2-1 TURBO START + BRAWL
                // =========================================================================
                CleanupPlayersManagers();
                yield return null;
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
                DismissTutorialAndFades(hideCountdown: false);
                Time.timeScale = 1f;

                pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                cars = GetAllCars(pm, pmType);

                // Clean 2.0s 3-2-1 start boost charge -> PERFECT TURBO!! launch!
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

                for (int f = 0; f < 420; f++)
                {
                    HideBlackFadesAndCutscene(hideCountdown: f >= 130);

                    if (f < 128 && p0Inputs != null)
                    {
                        object ps = parsecField.GetValue(p0Inputs);
                        fwdField.SetValue(ps, f >= 10 && f <= 112);
                        parsecField.SetValue(p0Inputs, ps);
                    }
                    else if (f == 128 && cars[0] != null)
                    {
                        Component pv0 = cars[0].GetComponent(pvType);
                        pvType.GetField("iaEnabled", AllFlags).SetValue(pv0, true);
                    }

                    if (f == 180 && cars[1] != null) TriggerShockwave(cars[1]);
                    if (f == 230 && cars[0] != null) TriggerPaintGun(cars[0]);
                    if (f == 280 && cars[2] != null) TriggerBombJump(cars[2]);
                    if (f == 330 && cars[3] != null) TriggerPlunger(cars[3]);
                    if (f == 370 && cars[1] != null) TriggerGravityBlackHole(cars[1]);

                    CaptureCurrentFrame(writeFile: true);
                    yield return null;
                }

                // =========================================================================
                // CLIP 06 (13.5s - 20.5s, 420 frames @ 60fps): DERBY ARENA RING-OUTS & CHAOS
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

                for (int w = 0; w < 55; w++)
                {
                    HideBlackFadesAndCutscene(hideCountdown: true);
                    yield return null;
                }

                for (int f = 0; f < 420; f++)
                {
                    HideBlackFadesAndCutscene(hideCountdown: true);
                    if (f == 25  && cars[0] != null) TriggerGravityBlackHole(cars[0]);
                    if (f == 110 && cars[1] != null) TriggerBombJump(cars[1]);
                    if (f == 195 && cars[2] != null) TriggerShockwave(cars[2]);
                    if (f == 250 && cars[3] != null) TriggerHotPotatoBomb(cars[3]);
                    if (f == 290 && derbyMgr != null)
                        derbyType.GetMethod("TriggerChaosEvent", AllFlags)?.Invoke(derbyMgr, new object[] { DerbyChaosEventType.BoxFrenzy });
                    CaptureCurrentFrame(writeFile: true);
                    yield return null;
                }

                // =========================================================================
                // CLIP 07 (20.5s - 27.5s, 420 frames @ 60fps): RACE MODE 3-LAP CIRCUIT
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
                DismissTutorialAndFades(hideCountdown: true);
                Time.timeScale = 1f;

                pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                cars = GetAllCars(pm, pmType);
                StartAllCarsAiImmediately(cars, pvType, iaType);

                // Pre-warm 20 frames so all 4 cars launch cleanly off the Start/Finish gantry and race through Turns 1-3!
                for (int w = 0; w < 20; w++)
                {
                    HideBlackFadesAndCutscene(hideCountdown: true);
                    yield return null;
                }

                // 5.0s (300 frames) intense full-speed wheel-to-wheel circuit racing (zero artificial mid-corner knock-offs!)
                for (int f = 0; f < 300; f++)
                {
                    HideBlackFadesAndCutscene(hideCountdown: true);
                    if (f == 45 && cars[0] != null) TriggerBombJump(cars[0]);
                    CaptureCurrentFrame(writeFile: true);
                    yield return null;
                }

                // 2.0s (120 frames) silky 60fps aerial crane shot revealing the entire 3-lap circuit!
                Camera cam = Camera.main;
                Behaviour camFollow = cam != null ? cam.GetComponent(GetGameType("CameraFollow")) as Behaviour : null;
                if (camFollow != null) camFollow.enabled = false;
                for (int f = 0; f < 120; f++)
                {
                    HideBlackFadesAndCutscene(hideCountdown: true);
                    if (cam != null)
                    {
                        float t = Mathf.SmoothStep(0f, 1f, f / 119f);
                        cam.fieldOfView = Mathf.Lerp(58f, 54f, t);
                        cam.transform.position = Vector3.Lerp(new Vector3(-18f, 64f, -66f), new Vector3(14f, 126f, -46f), t);
                        cam.transform.LookAt(Vector3.Lerp(new Vector3(0f, 0f, -14f), new Vector3(0f, 0f, 4f), t));
                    }
                    CaptureCurrentFrame(writeFile: true);
                    yield return null;
                }

                // =========================================================================
                // CLIP 08 (27.5s - 32.0s, 270 frames @ 60fps): CROWN RUSH CHAMPIONSHIP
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

                cr = UnityEngine.Object.FindObjectOfType(crType, true) as Component;
                if (cr != null)
                {
                    crType.GetMethod("StartCrownRushNow", AllFlags)?.Invoke(cr, null);
                    object crEng = crType.GetProperty("Engine", AllFlags)?.GetValue(cr);
                    crEng?.GetType().GetMethod("PickupLooseCrown", AllFlags)?.Invoke(crEng, new object[] { 0 });
                }

                for (int w = 0; w < 45; w++)
                {
                    HideBlackFadesAndCutscene(hideCountdown: true);
                    yield return null;
                }
                for (int f = 0; f < 270; f++)
                {
                    HideBlackFadesAndCutscene(hideCountdown: true);
                    if (f == 95  && cr != null) crType.GetMethod("NotifyPlayerCollision", AllFlags)?.Invoke(cr, new object[] { 0, 1 });
                    if (f == 185 && cr != null) crType.GetMethod("NotifyPlayerCollision", AllFlags)?.Invoke(cr, new object[] { 1, 2 });
                    CaptureCurrentFrame(writeFile: true);
                    yield return null;
                }

                // =========================================================================
                // CLIP 09 (32.0s - 35.5s, 210 frames @ 60fps): GARAGE PAINTS & 3D HATS
                // Unlock all 7 hats inside isolated test save so UI labels & 7/7 badge match 3D hats 100%!
                // =========================================================================
                CleanupPlayersManagers();
                yield return null;
                GameModeConfig.ResetToDefaults();
                GameModeConfig.CurrentMode = MatchMode.Deathmatch;
                GameModeConfig.CurrentMapType = ArenaMapType.DerbyArena;

                CosmeticProgressStore.Shared.Data.matchesPlayed = 10;
                CosmeticProgressStore.Shared.Data.wins = 10;
                CosmeticProgressStore.Shared.Data.eliminations = 10;
                CosmeticProgressStore.Shared.Data.highestCampaignLevelCleared = CampaignEngine.TotalLevels;
                CosmeticProgressStore.Shared.Data.unusualHatFound = true;
                CosmeticProgressStore.Shared.Data.pendingLobbyUnlocks.Clear();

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
                    new[] { "Cars_Red", "Cars_White", "Cars_BlueDark", "Cars_Yellow" }
                };
                HatId[][] hatSets =
                {
                    new[] { HatId.TrafficCone, HatId.TopHat, HatId.VikingHelmet, HatId.PropellerCap },
                    new[] { HatId.RoyalCrown, HatId.ChampionHalo, HatId.PropellerCap, HatId.VikingHelmet },
                    new[] { HatId.RoyalCrown, HatId.ChampionHalo, HatId.TopHat, HatId.TrafficCone }
                };
                SyncStoreAndLobbyHats(hatSets[0], hatUi, hatUiType);

                for (int f = 0; f < 210; f++)
                {
                    HideBlackFadesAndCutscene(hideCountdown: true);
                    if (f == 45)
                    {
                        ApplyCarsStyle(cars, paintSets[1], hatSets[1]);
                        SyncStoreAndLobbyHats(hatSets[1], hatUi, hatUiType);
                    }
                    if (f == 90)
                    {
                        ApplyCarsStyle(cars, paintSets[2], hatSets[2]);
                        SyncStoreAndLobbyHats(hatSets[2], hatUi, hatUiType);
                    }
                    if (f == 135 && hatUi != null)
                        hatUiType.GetMethod("ToggleGalleryModal", AllFlags)?.Invoke(hatUi, null);
                    CaptureCurrentFrame(writeFile: true);
                    yield return null;
                }
                if (hatUi != null)
                    hatUiType.GetMethod("ToggleGalleryModal", AllFlags)?.Invoke(hatUi, null);

                // =========================================================================
                // CLIP 10 (35.5s - 39.0s, 210 frames @ 60fps): ONLINE ROOM + CLEAN VICTORY
                // =========================================================================
                var onlineUiType = GetGameType("MotorBrawl.Online.OnlineMenuUI");
                Component onlineUi = UnityEngine.Object.FindObjectOfType(onlineUiType, true) as Component;
                var netType = GetGameType("MotorBrawl.Online.OnlineMultiplayerManager");
                object netInst = netType?.GetMethod("EnsureInstance", AllFlags)?.Invoke(null, null);

                if (onlineUi != null && netInst != null)
                {
                    onlineUiType.GetMethod("OpenModal", AllFlags)?.Invoke(onlineUi, null);
                    netType.GetMethod("StartHost", AllFlags)?.Invoke(netInst, new object[] { "MotorBrawl Grand Prix", (ushort)17813, (int?)47913 });
                    for (int f = 0; f < 120; f++)
                    {
                        HideBlackFadesAndCutscene(hideCountdown: true);
                        CaptureCurrentFrame(writeFile: true);
                        yield return null;
                    }
                    netType.GetMethod("Disconnect", AllFlags)?.Invoke(netInst, null);
                    onlineUiType.GetMethod("CloseModal", AllFlags)?.Invoke(onlineUi, null);
                }

                // Clean Victory celebration over the sunny Derby Arena (1.5s = 90 frames, zero gauge bleed!)
                GameModeConfig.CurrentMode = MatchMode.Deathmatch;
                GameModeConfig.CurrentMapType = ArenaMapType.DerbyArena;
                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();
                DismissTutorialAndFades(hideCountdown: true);
                Time.timeScale = 1f;

                var sbFeedbackType = GetGameType("MotorBrawl.Player.RoadStartBoostFeedback");
                if (sbFeedbackType != null)
                {
                    foreach (var fb in UnityEngine.Object.FindObjectsOfType(sbFeedbackType, true))
                        sbFeedbackType.GetMethod("HideImmediate", AllFlags)?.Invoke(fb, null);
                }

                var rmType = GetGameType("RoundManager");
                Component rm = UnityEngine.Object.FindObjectOfType(rmType, true) as Component;
                if (rm != null)
                {
                    GameObject winUi = rmType.GetField("WinnerUI", AllFlags)?.GetValue(rm) as GameObject;
                    object winTxt = rmType.GetField("WinnerText", AllFlags)?.GetValue(rm);
                    winTxt?.GetType().GetProperty("text", AllFlags)?.SetValue(winTxt, "PLAYER 1 WINS!");
                    if (winUi != null) winUi.SetActive(true);
                }
                for (int f = 0; f < 90; f++)
                {
                    HideBlackFadesAndCutscene(hideCountdown: true);
                    CaptureCurrentFrame(writeFile: true);
                    yield return null;
                }

                // =========================================================================
                // CLIP 11 (39.0s - 44.0s, 300 frames @ 60fps): ANIMATED LOGO & STEAM CTA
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

                for (int f = 0; f < 300; f++)
                {
                    HideBlackFadesAndCutscene(hideCountdown: true);
                    CaptureCurrentFrame(writeFile: true);
                    yield return null;
                }

                Debug.Log($"[TrailerCapture] Finished capturing {_frameIndex} frames ({_frameIndex / (float)CaptureFps:F1}s @ {CaptureFps}fps, 4xMSAA) for lang={langEnv} at {_framesDir}");
            }
            finally
            {
                Time.captureFramerate = 0;
                Time.fixedDeltaTime = savedFixedDelta;
                Time.timeScale = 1f;
                LocalizationManager.ResetToEnglishForTests();
                GameModeConfig.ResetToDefaults();
                CleanupPlayersManagers();
                if (_rt != null) UnityEngine.Object.Destroy(_rt);
                if (_tex != null) UnityEngine.Object.Destroy(_tex);
                LogAssert.ignoreFailingMessages = false;
            }
        }

        /// <summary>
        /// Stages all 4 cars racing directly toward the Derby Arena center at high speed so
        /// PhysX triggers an immediate, spectacular Smash Bros multi-car launch with sparks!
        /// </summary>
        private static void StageDerbyCenterCrash(Transform[] cars)
        {
            Vector3[] positions =
            {
                new Vector3(-7.5f, 0.55f, -2.0f),
                new Vector3( 7.5f, 0.55f,  2.0f),
                new Vector3(-1.5f, 0.55f, -8.0f),
                new Vector3( 2.0f, 0.55f,  8.0f)
            };
            Vector3[] velocities =
            {
                new Vector3( 26f, 0f,  6f),
                new Vector3(-26f, 0f, -6f),
                new Vector3(  5f, 0f, 24f),
                new Vector3( -5f, 0f,-24f)
            };

            for (int i = 0; i < 4 && i < cars.Length; i++)
            {
                if (cars[i] == null) continue;
                cars[i].position = positions[i];
                Vector3 dir = new Vector3(velocities[i].x, 0f, velocities[i].z).normalized;
                cars[i].rotation = Quaternion.LookRotation(dir, Vector3.up);
                Rigidbody rb = cars[i].GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.position = positions[i];
                    rb.rotation = cars[i].rotation;
                    rb.velocity = velocities[i];
                    rb.angularVelocity = Vector3.zero;
                }
            }
            Physics.SyncTransforms();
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

        private static void SyncStoreAndLobbyHats(HatId[] hats, Component hatUi, Type hatUiType)
        {
            for (int i = 0; i < hats.Length && i < 4; i++)
                CosmeticProgressStore.Shared.SetEquippedHat(i, hats[i]);
            if (hatUi != null && hatUiType != null)
                hatUiType.GetMethod("RefreshUI", AllFlags)?.Invoke(hatUi, null);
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
                File.WriteAllBytes(path, _tex.EncodeToJPG(97));
            }
        }
    }
}
