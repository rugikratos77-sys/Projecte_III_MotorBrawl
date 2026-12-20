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

                yield return WaitForUnscaledSeconds(0.85f);
                CaptureCameraWithOverlaysIfRequested(Camera.main, "tournament_standings_en.png");

                // --- ROUND 2 (verifies eliminated cars from Round 1 re-enable cleanly!) ---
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

                // --- ROUND 3 (FINAL ROUND -> 3D CUP PODIUM CEREMONY!) ---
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
                Assert.IsTrue((bool)trmType.GetProperty("IsShowingPodium", AllFlags).GetValue(trm),
                    "Final 3D Cup Podium Ceremony must open after final round.");
                Component podium = trmType.GetProperty("ActivePodium", AllFlags).GetValue(trm) as Component;
                Assert.IsNotNull(podium);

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

                // Let intro camera & cup descent settle before geometry assertions & Metal screenshot!
                yield return WaitForUnscaledSeconds(1.25f);

                Assert.Greater(carRoots[0].localPosition.y, carRoots[1].localPosition.y + 0.5f, "1st place car must stand higher than 2nd place.");
                Assert.Greater(carRoots[1].localPosition.y, carRoots[2].localPosition.y + 0.5f, "2nd place car must stand higher than 3rd place.");
                Assert.Greater(carRoots[2].localPosition.y, 0.9f, "3rd place car must stand ON the bronze podium step.");
                Assert.Less(carRoots[3].localPosition.y, 0.25f, "4th place car MUST stand on ground level OFF the podium!");
                Assert.Greater(carRoots[3].localPosition.x - carRoots[2].localPosition.x, 4.0f, "4th place car must be clearly separated off the podium to the side!");

                Assert.AreEqual(carRoots[0].localPosition.x, cupTr.localPosition.x, 0.2f, "Golden Cup must be centered over 1st place!");
                Assert.Greater(cupTr.localPosition.y, carRoots[0].localPosition.y + 2.0f, "Golden Cup must hover clearly above 1st place car!");

                CaptureCameraWithOverlaysIfRequested(podCam, "tournament_podium_en.png");

                if (!string.IsNullOrWhiteSpace(ShotsDir))
                {
                    LocalizationManager.SetLanguage(GameLanguage.Catalan);
                    trmType.GetMethod("ShowPostRoundPresentation", AllFlags).Invoke(trm, new object[] { eng, false, true });
                    yield return WaitForUnscaledSeconds(1.25f);
                    podium = trmType.GetProperty("ActivePodium", AllFlags).GetValue(trm) as Component;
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
    }
}
