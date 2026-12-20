using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using MotorBrawl.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MotorBrawl.Tests.PlayMode
{
    public class TournamentPlayModeTests
    {
        private const BindingFlags AllFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        private static string ShotsDir => Environment.GetEnvironmentVariable("MOTORBRAWL_TOURNAMENT_SHOTS_DIR");

        private static Type GetGameType(string fullName)
        {
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = asm.GetType(fullName, false);
                if (t != null) return t;
            }
            return null;
        }

        private static Component FindComponentByTypeName(string fullName)
        {
            Type t = GetGameType(fullName);
            Assert.IsNotNull(t, $"Could not find type '{fullName}'.");
            return UnityEngine.Object.FindObjectOfType(t, true) as Component;
        }

        [SetUp]
        public void SetUp()
        {
            TournamentSession.ResetForTests();
            CampaignSession.ResetForTests();
            GameModeConfig.ResetToDefaults();
            Time.timeScale = 1f;
        }

        [TearDown]
        public void TearDown()
        {
            TournamentSession.ResetForTests();
            CampaignSession.ResetForTests();
            GameModeConfig.ResetToDefaults();
            Time.timeScale = 1f;
            LocalizationManager.SetLanguage(GameLanguage.English);

            foreach (GameObject oldPm in GameObject.FindGameObjectsWithTag("PlayersManager"))
            {
                if (oldPm != null)
                {
                    oldPm.tag = "Untagged";
                    UnityEngine.Object.Destroy(oldPm);
                }
            }
        }

        private static void CaptureCameraWithOverlaysIfRequested(Camera cam, string filename, int width = 1280, int height = 720)
        {
            string dir = ShotsDir;
            if (string.IsNullOrWhiteSpace(dir)) return;
            if (cam == null) cam = Camera.main ?? UnityEngine.Object.FindObjectOfType<Camera>();
            if (cam == null) return;

            Directory.CreateDirectory(dir);
            RenderTexture rt = new RenderTexture(width, height, 24);
            RenderTexture prevTarget = cam.targetTexture;
            RenderTexture prevActive = RenderTexture.active;
            float prevAspect = cam.aspect;

            var switched = new List<(Canvas c, RenderMode mode, Camera prevCam, float prevPlane)>();
            try
            {
                cam.targetTexture = rt;
                cam.aspect = (float)width / height;

                Canvas[] canvases = UnityEngine.Object.FindObjectsOfType<Canvas>(false);
                for (int i = 0; i < canvases.Length; i++)
                {
                    Canvas c = canvases[i];
                    if (c == null || !c.isActiveAndEnabled) continue;
                    if (c.renderMode == RenderMode.ScreenSpaceOverlay)
                    {
                        switched.Add((c, c.renderMode, c.worldCamera, c.planeDistance));
                        c.renderMode = RenderMode.ScreenSpaceCamera;
                        c.worldCamera = cam;
                        c.planeDistance = Mathf.Max(cam.nearClipPlane + 0.5f, 1.0f);
                    }
                }

                Canvas.ForceUpdateCanvases();
                cam.Render();

                RenderTexture.active = rt;
                Texture2D tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(dir, filename), tex.EncodeToPNG());
                UnityEngine.Object.Destroy(tex);
            }
            finally
            {
                for (int i = 0; i < switched.Count; i++)
                {
                    var s = switched[i];
                    if (s.c == null) continue;
                    s.c.renderMode = s.mode;
                    s.c.worldCamera = s.prevCam;
                    s.c.planeDistance = s.prevPlane;
                }
                Canvas.ForceUpdateCanvases();
                cam.targetTexture = prevTarget;
                cam.aspect = prevAspect;
                RenderTexture.active = prevActive;
                rt.Release();
                UnityEngine.Object.Destroy(rt);
            }
        }

        private static IEnumerator WaitForUnscaledSeconds(float seconds)
        {
            float end = Time.unscaledTime + seconds;
            while (Time.unscaledTime < end)
                yield return null;
        }

        private static IEnumerator WaitForTournamentRuntimeReload(Component previousInstance, Type trmType, float timeoutSec = 4f)
        {
            float deadline = Time.unscaledTime + timeoutSec;
            while (Time.unscaledTime < deadline)
            {
                Component cur = UnityEngine.Object.FindObjectOfType(trmType) as Component;
                if (cur != null && cur != previousInstance)
                {
                    yield return null;
                    yield return null;
                    yield break;
                }
                yield return null;
            }
        }

        private static IEnumerator WaitForSceneName(string targetScene, float timeoutSec = 4f)
        {
            float deadline = Time.unscaledTime + timeoutSec;
            while (Time.unscaledTime < deadline && SceneManager.GetActiveScene().name != targetScene)
                yield return null;
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator F173_MainMenu_TournamentCard_SelectsCyclesCupAndRounds_InEnAndCa()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                LocalizationManager.SetLanguage(GameLanguage.English);
                SceneManager.LoadScene("Menu");
                yield return null;
                yield return null;

                Component selector = FindComponentByTypeName("MotorBrawl.HotPotato.MainMenuModeSelectorUI");
                Assert.IsNotNull(selector, "MainMenuModeSelectorUI must exist on Menu scene.");
                Type selType = selector.GetType();
                selType.GetMethod("OpenModeMenu", AllFlags).Invoke(selector, new object[] { null, null });
                yield return null;

                GameObject tourneyCard = GameObject.Find("ModeCard_Tournament");
                Assert.IsNotNull(tourneyCard, "Mode Select carousel must include ModeCard_Tournament.");

                selType.GetMethod("SelectTournamentMode", AllFlags).Invoke(selector, null);
                yield return null;
                yield return null;

                Assert.IsTrue(GameModeConfig.IsTournamentModeEnabled);
                Assert.IsFalse(GameModeConfig.IsRandomMatchEnabled);
                Assert.AreEqual(4, GameModeConfig.TournamentRoundCount);
                Assert.AreEqual(TournamentCupPreset.AllModesGrandPrix, GameModeConfig.CurrentTournamentCup);

                yield return WaitForUnscaledSeconds(0.40f);
                CaptureCameraWithOverlaysIfRequested(Camera.main, "tournament_menu_en.png");

                selType.GetMethod("OnCycleTournamentCupClicked", AllFlags).Invoke(selector, null);
                Assert.AreEqual(TournamentCupPreset.RoadCup, GameModeConfig.CurrentTournamentCup);
                selType.GetMethod("OnCycleTournamentRoundsClicked", AllFlags).Invoke(selector, null);
                Assert.AreEqual(5, GameModeConfig.TournamentRoundCount);

                GameModeConfig.CurrentTournamentCup = TournamentCupPreset.AllModesGrandPrix;
                GameModeConfig.TournamentRoundCount = 4;
                LocalizationManager.SetLanguage(GameLanguage.Catalan);
                selType.GetMethod("RefreshLabels", AllFlags).Invoke(selector, null);
                yield return null;
                yield return null;
                CaptureCameraWithOverlaysIfRequested(Camera.main, "tournament_menu_ca.png");
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F173_MultiRoundTournament_AwardsMarioKartPoints_ResetsCarsForNextRound_AndShows3DCupPodiumWithFourthOffPodium()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                LocalizationManager.SetLanguage(GameLanguage.English);
                GameModeConfig.SelectTournamentMode();
                GameModeConfig.TournamentRoundCount = 3;
                GameModeConfig.CurrentTournamentCup = TournamentCupPreset.AllModesGrandPrix;
                GameModeConfig.AiPlayerCount = 3;

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
                Assert.IsNotNull(pmObj, "PlayersManager must exist in Lobby.");
                Type pmType = GetGameType("PlayersManager");
                Component pm = pmObj.GetComponent(pmType);
                Assert.IsNotNull(pm);
                pmType.GetField("numOfPlayers", AllFlags).SetValue(pm, 4);

                Type colorUtilType = GetGameType("MotorBrawl.Online.OnlineCarColorUtility");
                Type hatAttachType = GetGameType("MotorBrawl.Cosmetics.CarHatAttachment");
                Type pvType = GetGameType("PlayerVehicleScript");
                Type vtceType = GetGameType("VehicleTriggerAndCollisionEvents");
                Type bootType = GetGameType("MotorBrawl.Tournament.TournamentBootstrap");
                Type trmType = GetGameType("MotorBrawl.Tournament.TournamentRuntimeManager");
                Type podiumType = GetGameType("MotorBrawl.Tournament.TournamentPodiumCeremony");
                Type rmType = GetGameType("RoundManager");

                MethodInfo getPlayerMi = pmType.GetMethod("GetPlayer", AllFlags);
                MethodInfo applyColorMi = colorUtilType.GetMethod("ApplyColorToCar", AllFlags);
                MethodInfo equipHatMi = hatAttachType.GetMethod("EquipHat", AllFlags);
                MethodInfo notifyElimMi = vtceType.GetMethod("NotifyExternalElimination", AllFlags);

                int[] testColors = { 7, 0, 11, 4 }; // Red, Blue, Yellow, Green
                HatId[] testHats = { HatId.RoyalCrown, HatId.TopHat, HatId.VikingHelmet, HatId.TrafficCone };
                for (int i = 0; i < 4; i++)
                {
                    Transform car = getPlayerMi.Invoke(pm, new object[] { i }) as Transform;
                    Assert.IsNotNull(car);
                    if (car.parent != null) car.parent.gameObject.SetActive(true);
                    car.gameObject.SetActive(true);
                    Component pv = car.GetComponent(pvType);
                    if (pv != null) pvType.GetField("iaEnabled", AllFlags).SetValue(pv, i > 0);
                    applyColorMi.Invoke(null, new object[] { car, testColors[i], true, false, null });
                    Component hat = car.GetComponent(hatAttachType) ?? car.gameObject.AddComponent(hatAttachType);
                    equipHatMi.Invoke(hat, new object[] { testHats[i] });
                }

                // Start a 3-round Mario Kart Grand Prix Tournament (Round 1: Road, Round 2: Derby, Round 3: Race!)
                TournamentEngine eng = bootType.GetMethod("CaptureRosterAndStartTournament", AllFlags)
                    .Invoke(null, new object[] { pm, false }) as TournamentEngine;
                Assert.IsNotNull(eng);
                Assert.IsTrue(TournamentSession.IsActive);
                Assert.AreEqual(3, eng.TotalRounds);
                Assert.AreEqual(ArenaMapType.Road, GameModeConfig.CurrentMapType);

                // --- ROUND 1 ---
                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return null;

                Component trm = UnityEngine.Object.FindObjectOfType(trmType) as Component;
                Assert.IsNotNull(trm, "TournamentRuntimeManager must auto-spawn during active Tournament rounds.");

                notifyElimMi.Invoke(null, new object[] { 3 });
                Transform p3 = getPlayerMi.Invoke(pm, new object[] { 3 }) as Transform;
                if (p3 != null && p3.parent != null) p3.parent.gameObject.SetActive(false); // simulate real elimination!
                notifyElimMi.Invoke(null, new object[] { 2 });
                notifyElimMi.Invoke(null, new object[] { 1 });

                Component rm = UnityEngine.Object.FindObjectOfType(rmType) as Component;
                Assert.IsNotNull(rm);
                rmType.GetMethod("FinishRoundWithWinner", AllFlags).Invoke(rm, new object[] { 0, "PLAYER 1 WINS!" });
                yield return null;
                yield return null;

                Assert.IsTrue((bool)trmType.GetProperty("IsShowingStandingsModal", AllFlags).GetValue(trm),
                    "Between-round Mario Kart Points List modal must open after Round 1.");
                Assert.IsFalse((bool)trmType.GetProperty("IsShowingPodium", AllFlags).GetValue(trm),
                    "Podium must NOT appear before the final round.");
                Assert.AreEqual(10, eng.GetScore(0), "1st place must earn +10 pts.");
                Assert.AreEqual(6, eng.GetScore(1), "2nd place must earn +6 pts.");
                Assert.AreEqual(3, eng.GetScore(2), "3rd place must earn +3 pts.");
                Assert.AreEqual(1, eng.GetScore(3), "4th place must earn +1 pt.");
                GameObject winnerUi = rmType.GetField("WinnerUI", AllFlags).GetValue(rm) as GameObject;
                if (winnerUi != null)
                    Assert.IsFalse(winnerUi.activeSelf, "Legacy WinnerUI must be suppressed during Tournament.");

                yield return WaitForUnscaledSeconds(3.65f);
                Assert.IsTrue((bool)trmType.GetProperty("IsStandingsAnimationComplete", AllFlags).GetValue(trm),
                    "F-175: 4-stage Mario Kart standings animation must complete cleanly.");
                CaptureCameraWithOverlaysIfRequested(Camera.main, "tournament_standings_en.png");

                // --- ROUND 2 (verifies eliminated cars from Round 1 re-enable cleanly + F-175 row swap animation!) ---
                Component round1Trm = trm;
                trmType.GetMethod("StartNextRound", AllFlags).Invoke(trm, null);
                yield return WaitForTournamentRuntimeReload(round1Trm, trmType);

                Assert.AreEqual(ArenaMapType.DerbyArena, GameModeConfig.CurrentMapType, "Round 2 of 3-round All-Modes Cup must load Derby Arena.");
                p3 = getPlayerMi.Invoke(pm, new object[] { 3 }) as Transform;
                Assert.IsNotNull(p3);
                Assert.IsTrue(p3.gameObject.activeInHierarchy, "Car eliminated in Round 1 MUST be re-activated for Round 2!");
                Component pv3 = p3.GetComponent(pvType);
                Assert.AreEqual(3, (int)pvType.GetField("lifes", AllFlags).GetValue(pv3), "Eliminated car must restart Round 2 with 3 full lives.");

                trm = UnityEngine.Object.FindObjectOfType(trmType) as Component;
                Assert.IsNotNull(trm);
                notifyElimMi.Invoke(null, new object[] { 3 });
                notifyElimMi.Invoke(null, new object[] { 2 });
                notifyElimMi.Invoke(null, new object[] { 0 });
                rm = UnityEngine.Object.FindObjectOfType(rmType) as Component;
                rmType.GetMethod("FinishRoundWithWinner", AllFlags).Invoke(rm, new object[] { 1, "PLAYER 2 WINS!" });
                yield return null;
                yield return null;

                Assert.AreEqual(16, eng.GetScore(0));
                Assert.AreEqual(16, eng.GetScore(1));
                Assert.AreEqual(6, eng.GetScore(2));
                Assert.AreEqual(2, eng.GetScore(3));
                Assert.IsTrue((bool)trmType.GetProperty("IsShowingStandingsModal", AllFlags).GetValue(trm));

                // F-175: Verify Stage 1 starts in PREVIOUS rank order (P1 above CPU2), then Stage 4 swaps CPU2 above P1!
                MethodInfo getRowRtMi = trmType.GetMethod("GetStandingsRowRect", AllFlags);
                RectTransform p1Row = getRowRtMi.Invoke(trm, new object[] { 0 }) as RectTransform;
                RectTransform cpu2Row = getRowRtMi.Invoke(trm, new object[] { 1 }) as RectTransform;
                Assert.IsNotNull(p1Row);
                Assert.IsNotNull(cpu2Row);

                yield return WaitForUnscaledSeconds(0.32f);
                Assert.Greater(p1Row.anchoredPosition.y, cpu2Row.anchoredPosition.y,
                    "F-175 Stage 1: P1 (previous 1st) must start positioned ABOVE CPU 2 (previous 2nd)!");
                CaptureCameraWithOverlaysIfRequested(Camera.main, "f175_stage1_before.png");

                // Mid-Stage-4 live row swap screenshot!
                yield return WaitForUnscaledSeconds(2.65f);
                CaptureCameraWithOverlaysIfRequested(Camera.main, "f175_stage4_midswap.png");

                // Wait for Stage 4 completion -> CPU 2 MUST have glided smoothly ABOVE P1 into 1st!
                yield return WaitForUnscaledSeconds(0.85f);
                Assert.IsTrue((bool)trmType.GetProperty("IsStandingsAnimationComplete", AllFlags).GetValue(trm));
                Assert.Greater(cpu2Row.anchoredPosition.y, p1Row.anchoredPosition.y,
                    "F-175 Stage 4: CPU 2 must physically glide ABOVE P1 into 1ST place after overtaking!");
                CaptureCameraWithOverlaysIfRequested(Camera.main, "f175_stage4_after.png");

                // --- ROUND 3 (FINAL ROUND -> ANIMATED FINAL STANDINGS -> 3D CUP PODIUM CEREMONY!) ---
                Component round2Trm = trm;
                trmType.GetMethod("StartNextRound", AllFlags).Invoke(trm, null);
                yield return WaitForTournamentRuntimeReload(round2Trm, trmType);

                Assert.AreEqual(MatchMode.RaceMode, GameModeConfig.CurrentMode, "Round 3 Finale must be Race Mode!");
                trm = UnityEngine.Object.FindObjectOfType(trmType) as Component;
                Assert.IsNotNull(trm);

                notifyElimMi.Invoke(null, new object[] { 3 });
                notifyElimMi.Invoke(null, new object[] { 2 });
                notifyElimMi.Invoke(null, new object[] { 1 });
                rm = UnityEngine.Object.FindObjectOfType(rmType) as Component;
                rmType.GetMethod("FinishRoundWithWinner", AllFlags).Invoke(rm, new object[] { 0, "PLAYER 1 WINS THE RACE!" });
                yield return null;
                yield return null;

                Assert.IsTrue(eng.IsFinished, "Tournament must be marked finished after Round 3.");
                Assert.IsTrue((bool)trmType.GetProperty("IsShowingStandingsModal", AllFlags).GetValue(trm),
                    "F-175: Final round must play the animated Final Standings before opening the 3D Cup Podium.");

                // Fast-forward final standings and trigger the real F-176 smooth fade transition into the 3D Cup Podium!
                trmType.GetMethod("SkipStandingsAnimation", AllFlags).Invoke(trm, null);
                trmType.GetMethod("OpenFinalPodium", AllFlags).Invoke(trm, null);
                yield return WaitForUnscaledSeconds(0.65f);

                Assert.IsTrue((bool)trmType.GetProperty("IsShowingPodium", AllFlags).GetValue(trm),
                    "Final 3D Cup Podium Ceremony must open smoothly after fade transition.");
                Component podium = trmType.GetProperty("ActivePodium", AllFlags).GetValue(trm) as Component;
                Assert.IsNotNull(podium);

                // F-178: Verify dedicated celebratory PSX '98 Grand Prix Cup Finale OST replaced the previous gameplay music!
                Type audioType = GetGameType("AudioManager");
                Component audioMgr = audioType != null ? UnityEngine.Object.FindObjectOfType(audioType, true) as Component : null;
                if (audioMgr != null)
                {
                    AudioSource ostSrc = audioType.GetField("OST_AudioSource", AllFlags).GetValue(audioMgr) as AudioSource;
                    Assert.IsNotNull(ostSrc, "F-178: AudioManager.OST_AudioSource must exist during Podium Ceremony.");
                    Assert.IsNotNull(ostSrc.clip, "F-178: Podium Ceremony must load a dedicated OST AudioClip.");
                    Assert.AreEqual("Psx98_Podium_OST", ostSrc.clip.name,
                        $"F-178: Podium scene must switch from gameplay music to Psx98_Podium_OST (got '{ostSrc.clip.name}').");
                    Assert.AreEqual(2, ostSrc.clip.channels, "F-178: Psx98_Podium_OST must be stereo (2ch).");
                    Assert.GreaterOrEqual(ostSrc.clip.frequency, 32000, "F-178: Psx98_Podium_OST must be >= 32 kHz.");
                    Assert.IsTrue(ostSrc.isPlaying, "F-178: Psx98_Podium_OST must be actively playing during the Cup Ceremony.");
                }

                Camera podCam = podiumType.GetProperty("PodiumCamera", AllFlags).GetValue(podium) as Camera;
                Transform cupTr = podiumType.GetProperty("GoldenCupTransform", AllFlags).GetValue(podium) as Transform;
                GameObject fourthPad = podiumType.GetProperty("FourthOffPodiumPad", AllFlags).GetValue(podium) as GameObject;
                Transform[] carRoots = podiumType.GetProperty("CarVisualRoots", AllFlags).GetValue(podium) as Transform[];

                Assert.IsNotNull(podCam, "Dedicated 3D Podium URP camera must exist.");
                Assert.IsNotNull(cupTr, "3D Golden Grand Prix Cup must spawn for 1st place!");
                Assert.IsNotNull(fourthPad, "4th place off-podium ground spot must exist!");
                Assert.IsNotNull(carRoots);
                Assert.AreEqual(4, carRoots.Length);
                for (int i = 0; i < 4; i++) Assert.IsNotNull(carRoots[i], $"Podium car {i + 1} must be spawned.");

                // F-176: Verify Act 1 starts with podium rising (not yet settled) and capture Act 2 / Act 3 / Act 4 renders!
                Assert.IsFalse((bool)podiumType.GetProperty("IsCeremonyIntroComplete", AllFlags).GetValue(podium),
                    "F-176: Podium ceremony must animate through its multi-act intro.");

                if (!string.IsNullOrWhiteSpace(ShotsDir))
                {
                    yield return WaitForUnscaledSeconds(3.15f);
                    CaptureCameraWithOverlaysIfRequested(podCam, "f176_podium_act2_fourth.png");
                    yield return WaitForUnscaledSeconds(1.55f);
                    CaptureCameraWithOverlaysIfRequested(podCam, "f176_podium_act3_cup.png");
                }

                // Settle cleanly to Act 4 hero framing for strict geometry & wheel-alignment checks!
                podiumType.GetMethod("SkipCeremonyIntro", AllFlags).Invoke(podium, null);
                yield return null;
                yield return null;

                Assert.IsTrue((bool)podiumType.GetProperty("IsCeremonyIntroComplete", AllFlags).GetValue(podium));
                Assert.Greater(carRoots[0].localPosition.y, carRoots[1].localPosition.y + 0.5f, "1st place car must stand higher than 2nd place.");
                Assert.Greater(carRoots[1].localPosition.y, carRoots[2].localPosition.y + 0.5f, "2nd place car must stand higher than 3rd place.");
                Assert.Greater(carRoots[2].localPosition.y, 0.9f, "3rd place car must stand ON the bronze podium step.");
                Assert.Less(carRoots[3].localPosition.y, 0.25f, "4th place car MUST stand on ground level OFF the podium!");
                Assert.Greater(carRoots[3].localPosition.x - carRoots[2].localPosition.x, 4.0f, "4th place car must be clearly separated off the podium to the side!");

                // F-176: Verify ZERO detached wheels AND front grilles facing camera (-forward in Vehicle Set 1) on all 4 podium cars!
                for (int i = 0; i < 4; i++)
                {
                    Transform carRoot = carRoots[i];
                    Vector3 toCam = (podCam.transform.position - carRoot.position);
                    toCam.y = 0f;
                    toCam.Normalize();
                    Vector3 frontDir = -carRoot.forward;
                    frontDir.y = 0f;
                    frontDir.Normalize();
                    Assert.Greater(Vector3.Dot(frontDir, toCam), 0.50f,
                        $"F-176: Podium car {i + 1} front grille (-Z) must face toward the podium camera!");

                    Renderer[] rends = carRoot.GetComponentsInChildren<Renderer>(false);
                    for (int r = 0; r < rends.Length; r++)
                    {
                        if (rends[r] == null || rends[r].name.StartsWith("DefeatSmoke_") || rends[r].name.StartsWith("CarNameBadge_"))
                            continue;
                        float distFromCar = Vector3.Distance(rends[r].bounds.center, carRoot.position + Vector3.up * 1.0f);
                        Assert.Less(distFromCar, 3.0f,
                            $"F-176: Part '{rends[r].name}' on podium car {i + 1} must stay tightly attached to the car (dist={distFromCar:F2}m)!");
                    }
                }

                Assert.AreEqual(carRoots[0].localPosition.x, cupTr.localPosition.x, 0.2f, "Golden Cup must be centered over 1st place!");
                Assert.Greater(cupTr.localPosition.y, carRoots[0].localPosition.y + 2.0f, "Golden Cup must hover clearly above 1st place car!");

                CaptureCameraWithOverlaysIfRequested(podCam, "tournament_podium_en.png");

                if (!string.IsNullOrWhiteSpace(ShotsDir))
                {
                    LocalizationManager.SetLanguage(GameLanguage.Catalan);
                    trmType.GetMethod("ShowPostRoundPresentation", AllFlags).Invoke(trm, new object[] { eng, false, true });
                    yield return null;
                    podium = trmType.GetProperty("ActivePodium", AllFlags).GetValue(trm) as Component;
                    podiumType.GetMethod("SkipCeremonyIntro", AllFlags).Invoke(podium, null);
                    yield return null;
                    yield return null;
                    podCam = podiumType.GetProperty("PodiumCamera", AllFlags).GetValue(podium) as Camera;
                    CaptureCameraWithOverlaysIfRequested(podCam, "tournament_podium_ca.png");
                }

                // Exit cleanly back to Menu
                trmType.GetMethod("ExitTournamentToMenu", AllFlags).Invoke(trm, null);
                yield return WaitForSceneName("Menu");

                Assert.AreEqual("Menu", SceneManager.GetActiveScene().name);
                Assert.IsFalse(TournamentSession.IsActive, "Exiting tournament to Menu must clear TournamentSession.");
                Assert.IsNull(UnityEngine.Object.FindObjectOfType(podiumType), "Podium must be destroyed cleanly on Menu load.");
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F174_TournamentCpuCars_ReceiveDistinctVibrantColors_AndRoundPillClearsStartBoostGauge()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                GameModeConfig.SelectTournamentMode();
                GameModeConfig.TournamentRoundCount = 3;
                GameModeConfig.CurrentTournamentCup = TournamentCupPreset.AllModesGrandPrix;
                GameModeConfig.AiPlayerCount = 3;

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
                Assert.IsNotNull(pmObj);
                Type pmType = GetGameType("PlayersManager");
                Component pm = pmObj.GetComponent(pmType);
                pmType.GetField("numOfPlayers", AllFlags).SetValue(pm, 4);

                Type colorUtilType = GetGameType("MotorBrawl.Online.OnlineCarColorUtility");
                Type pvType = GetGameType("PlayerVehicleScript");
                Type bootType = GetGameType("MotorBrawl.Tournament.TournamentBootstrap");
                MethodInfo getPlayerMi = pmType.GetMethod("GetPlayer", AllFlags);
                MethodInfo applyColorMi = colorUtilType.GetMethod("ApplyColorToCar", AllFlags);
                MethodInfo resolveColorMi = colorUtilType.GetMethod("ResolveCarColorIndex", AllFlags);

                // Reproduce Xavi's exact F-174 bug: P1 is Yellow (11), while CPU bots P2/P3/P4 ALL start as default Blue (0)!
                for (int i = 0; i < 4; i++)
                {
                    Transform car = getPlayerMi.Invoke(pm, new object[] { i }) as Transform;
                    Assert.IsNotNull(car);
                    if (car.parent != null) car.parent.gameObject.SetActive(true);
                    car.gameObject.SetActive(true);
                    Component pv = car.GetComponent(pvType);
                    if (pv != null) pvType.GetField("iaEnabled", AllFlags).SetValue(pv, i > 0);
                    applyColorMi.Invoke(null, new object[] { car, i == 0 ? 11 : 0, true, false, null });
                }

                TournamentEngine eng = bootType.GetMethod("CaptureRosterAndStartTournament", AllFlags)
                    .Invoke(null, new object[] { pm, false }) as TournamentEngine;
                Assert.IsNotNull(eng);

                // P1 must preserve Yellow (11), and ALL 4 cars must have 4 strictly distinct vibrant colors!
                Assert.AreEqual(11, eng.GetSlotColorIndex(0), "Human P1 must preserve chosen Yellow color.");
                var uniqueEngineColors = new HashSet<int>();
                for (int i = 0; i < 4; i++)
                    uniqueEngineColors.Add(eng.GetSlotColorIndex(i));
                Assert.AreEqual(4, uniqueEngineColors.Count, "F-174: All 4 Tournament cars (human + 3 CPUs) MUST have 4 distinct colors!");

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return null;

                // Dismiss tutorial so Road Mode starting grid + HUD are clearly visible
                Type tutType = GetGameType("TutorialWindow");
                Component tut = tutType != null ? UnityEngine.Object.FindObjectOfType(tutType, true) as Component : null;
                if (tut != null) tutType.GetMethod("DismissNow", AllFlags)?.Invoke(tut, null);
                yield return null;

                var uniqueLiveColors = new HashSet<int>();
                for (int i = 0; i < 4; i++)
                {
                    Transform car = getPlayerMi.Invoke(pm, new object[] { i }) as Transform;
                    int resolved = (int)resolveColorMi.Invoke(null, new object[] { car });
                    uniqueLiveColors.Add(resolved);
                }
                Assert.AreEqual(4, uniqueLiveColors.Count, "F-174: Live arena cars MUST render in 4 distinct colors (never 3 blue CPUs)!");

                GameObject roundPill = GameObject.Find("TournamentRoundPill");
                Assert.IsNotNull(roundPill, "TournamentRoundPill must exist during gameplay.");
                RectTransform pillRt = roundPill.GetComponent<RectTransform>();
                Assert.AreEqual(0f, pillRt.anchorMin.x, 0.01f, "TournamentRoundPill must anchor top-left (x=0).");
                Assert.AreEqual(1f, pillRt.anchorMin.y, 0.01f, "TournamentRoundPill must anchor top-left (y=1), clear of bottom HOLD GAS! gauge.");

                CaptureCameraWithOverlaysIfRequested(Camera.main, "f174_road_distinct_colors.png");
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F177_TournamentMultiRoundSpawn_LocksAllCarsStraightOnGrid_DespiteDirtyAiAndExitCameraState()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                GameModeConfig.SelectTournamentMode();
                GameModeConfig.TournamentRoundCount = 3;
                GameModeConfig.CurrentTournamentCup = TournamentCupPreset.RoadCup;
                GameModeConfig.AiPlayerCount = 3;

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
                Assert.IsNotNull(pmObj);
                Type pmType = GetGameType("PlayersManager");
                Component pm = pmObj.GetComponent(pmType);
                pmType.GetField("numOfPlayers", AllFlags).SetValue(pm, 4);

                Type pvType = GetGameType("PlayerVehicleScript");
                Type iaType = GetGameType("IA");
                Type vtceType = GetGameType("VehicleTriggerAndCollisionEvents");
                Type bootType = GetGameType("MotorBrawl.Tournament.TournamentBootstrap");
                Type initType = GetGameType("InitPlayerManager");
                MethodInfo getPlayerMi = pmType.GetMethod("GetPlayer", AllFlags);

                for (int i = 0; i < 4; i++)
                {
                    Transform car = getPlayerMi.Invoke(pm, new object[] { i }) as Transform;
                    Assert.IsNotNull(car);
                    if (car.parent != null)
                    {
                        car.parent.gameObject.SetActive(true);
                        car.parent.localScale = Vector3.one * 0.8f; // simulate Lobby scale
                    }
                    car.gameObject.SetActive(true);
                    Component pv = car.GetComponent(pvType);
                    if (pv != null)
                    {
                        pvType.GetField("iaEnabled", AllFlags).SetValue(pv, i > 0);
                        pvType.GetField("raceStarted", AllFlags).SetValue(pv, true);
                        pvType.GetField("timerStartRace", AllFlags).SetValue(pv, -5f);
                        pvType.GetField("vehicleReversed", AllFlags).SetValue(pv, true);
                    }
                    // Simulate dirty previous-round AI state (enableMovement + stuck-reverse) & exitCamera flag!
                    Component ia = car.GetComponent(iaType);
                    if (ia != null)
                    {
                        iaType.GetField("enableMovement", AllFlags).SetValue(ia, true);
                        iaType.GetField("stuckTimer", AllFlags).SetValue(ia, 2.0f);
                        iaType.GetField("unstuckReverseTimer", AllFlags).SetValue(ia, 0.45f);
                    }
                    Component ev = car.GetComponent(vtceType);
                    if (ev != null)
                    {
                        vtceType.GetField("exitCamera", AllFlags).SetValue(ev, true);
                    }
                    Rigidbody rb = car.GetComponent<Rigidbody>();
                    if (rb != null)
                    {
                        rb.constraints = RigidbodyConstraints.FreezeAll;
                        rb.useGravity = false;
                    }
                }

                TournamentEngine eng = bootType.GetMethod("CaptureRosterAndStartTournament", AllFlags)
                    .Invoke(null, new object[] { pm, false }) as TournamentEngine;
                Assert.IsNotNull(eng);

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return null;

                // Dismiss tutorial so live 3-2-1 countdown physics run for 1.5s!
                Type tutType = GetGameType("TutorialWindow");
                Component tut = tutType != null ? UnityEngine.Object.FindObjectOfType(tutType, true) as Component : null;
                if (tut != null) tutType.GetMethod("DismissNow", AllFlags)?.Invoke(tut, null);

                yield return new WaitForSeconds(1.5f);

                GameObject initObj = GameObject.FindGameObjectWithTag("InitPos");
                Assert.IsNotNull(initObj);
                Component initMgr = initObj.GetComponent(initType);
                MethodInfo getInitPosMi = initType.GetMethod("GetInitPos", AllFlags);

                for (int i = 0; i < 4; i++)
                {
                    Transform car = getPlayerMi.Invoke(pm, new object[] { i }) as Transform;
                    Assert.IsNotNull(car);
                    Transform expectedPose = getInitPosMi.Invoke(initMgr, new object[] { i }) as Transform;
                    Assert.IsNotNull(expectedPose);

                    float dx = Mathf.Abs(car.position.x - expectedPose.position.x);
                    float dz = Mathf.Abs(car.position.z - expectedPose.position.z);
                    float yawDelta = Quaternion.Angle(car.rotation, initMgr.transform.rotation);

                    Assert.Less(dx, 0.35f, $"F-177: Car {i + 1} drifted off X lane during countdown (dx={dx:F2}m)!");
                    Assert.Less(dz, 0.35f, $"F-177: Car {i + 1} reversed/drifted off Z grid during countdown (dz={dz:F2}m)!");
                    Assert.Less(yawDelta, 3.0f, $"F-177: Car {i + 1} twisted off straight heading during countdown (yaw={yawDelta:F1}deg)!");

                    if (car.parent != null)
                        Assert.AreEqual(1f, car.parent.localScale.x, 0.01f, $"F-177: Car {i + 1} parent scale must reset from Lobby 0.8 to 1.0!");

                    Component pv = car.GetComponent(pvType);
                    Assert.AreEqual(3, (int)pvType.GetField("lifes", AllFlags).GetValue(pv),
                        $"F-177: Car {i + 1} must retain all 3 lives (no spurious exitCamera respawn during countdown)!");

                    if (i > 0)
                    {
                        Component ia = car.GetComponent(iaType);
                        Assert.IsFalse((bool)iaType.GetField("enableMovement", AllFlags).GetValue(ia),
                            $"F-177: CPU {i + 1} IA.enableMovement MUST stay false during 3-2-1 countdown!");
                    }
                }

                CaptureCameraWithOverlaysIfRequested(Camera.main, "f177_road_grid_countdown.png");
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }
    }
}
