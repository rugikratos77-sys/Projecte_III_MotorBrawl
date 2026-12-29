using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using MotorBrawl.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MotorBrawl.Tests.PlayMode
{
    public class CrownRushPlayModeTests
    {
        private const BindingFlags AllFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        private static Type GetGameType(string fullOrSimpleName)
        {
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = asm.GetType(fullOrSimpleName);
                if (t != null) return t;
            }
            return null;
        }

        private static Component FindComponentByTypeName(string typeName)
        {
            Type t = GetGameType(typeName);
            Assert.IsNotNull(t, $"Could not find type '{typeName}'.");
            return UnityEngine.Object.FindObjectOfType(t, true) as Component;
        }

        [UnityTest]
        public IEnumerator MainMenu_PressingPlayOpensGameModeMenu_AndCyclesCrownRushOptions()
        {
            GameModeConfig.ResetToDefaults();
            SceneManager.LoadScene("Menu");
            yield return null;
            yield return null;

            Component selector = FindComponentByTypeName("MotorBrawl.HotPotato.MainMenuModeSelectorUI");
            Assert.IsNotNull(selector, "MainMenuModeSelectorUI should auto-spawn on Menu.");
            PropertyInfo isOpenProp = selector.GetType().GetProperty("IsModeMenuOpen", AllFlags);
            Assert.IsFalse((bool)isOpenProp.GetValue(selector), "Game Mode Menu should stay hidden until Play is pressed.");

            // Finish intro cutscene so MenuFunctions.Play() is enabled, then press Play!
            Component cutscene = FindComponentByTypeName("InitCutscene");
            if (cutscene != null) cutscene.gameObject.SetActive(false);
            yield return null;

            Component menuFunctions = FindComponentByTypeName("MenuFunctions");
            Assert.IsNotNull(menuFunctions, "MenuFunctions should exist on Menu scene.");
            menuFunctions.GetType().GetMethod("Play", AllFlags).Invoke(menuFunctions, null);
            yield return null;

            Assert.IsTrue((bool)isOpenProp.GetValue(selector), "Pressing Play must open the Game Mode Selection Menu.");

            MethodInfo toggleMode = selector.GetType().GetMethod("OnToggleModeClicked", AllFlags);
            toggleMode.Invoke(selector, null); // Deathmatch -> CrownRush (F-024: Hot Potato mode disabled)
            Assert.AreEqual(MatchMode.CrownRush, GameModeConfig.CurrentMode);

            GameObject rankPill = GameObject.Find("CompetitiveRankPill");
            Assert.IsNotNull(rankPill, "CompetitiveRankPill should be active inside the Game Mode Menu.");
            Assert.IsTrue(rankPill.activeInHierarchy);

            Assert.AreEqual(150, GameModeConfig.CrownRushTargetScore);
            MethodInfo cycleTarget = selector.GetType().GetMethod("OnCycleCrownTargetClicked", AllFlags);
            cycleTarget.Invoke(selector, null);
            Assert.AreEqual(200, GameModeConfig.CrownRushTargetScore);

            // Closing the Game Mode Menu returns cleanly to the Main Menu
            selector.GetType().GetMethod("CloseModeMenu", AllFlags).Invoke(selector, null);
            Assert.IsFalse((bool)isOpenProp.GetValue(selector), "CloseModeMenu must hide the Game Mode Menu.");

            GameModeConfig.ResetToDefaults();
        }

        [UnityTest]
        public IEnumerator CrownRushArena_FullLoop_PickupStealKoBounty_AndVictoryRankCard()
        {
            var unexpectedErrors = new List<string>();
            Application.LogCallback logHandler = (condition, stackTrace, type) =>
            {
                if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert)
                    return;
                if (condition.Contains("ParsecStreamFull") || condition.Contains("DllNotFoundException: parsec"))
                    return;
                unexpectedErrors.Add($"[{type}] {condition}\n{stackTrace}");
            };

            // Preserve local persistent competitive profile across PlayMode test!
            int savedRating = CompetitiveRankStore.Shared.Data.rating;
            int savedPeak = CompetitiveRankStore.Shared.Data.peakRating;
            int savedStreak = CompetitiveRankStore.Shared.Data.winStreak;
            int savedBestStreak = CompetitiveRankStore.Shared.Data.bestWinStreak;
            int savedMatches = CompetitiveRankStore.Shared.Data.crownRushMatches;
            int savedWins = CompetitiveRankStore.Shared.Data.crownRushWins;
            int savedSteals = CompetitiveRankStore.Shared.Data.totalCrownSteals;
            int savedKos = CompetitiveRankStore.Shared.Data.totalKoBounties;
            int savedBestScore = CompetitiveRankStore.Shared.Data.bestScore;

            LogAssert.ignoreFailingMessages = true;
            Application.logMessageReceived += logHandler;
            try
            {
                GameModeConfig.CurrentMode = MatchMode.CrownRush;
                GameModeConfig.CrownRushTargetScore = 25;
                GameModeConfig.CrownRushMatchDuration = 90f;

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                Component playersManager = FindComponentByTypeName("PlayersManager");
                playersManager.GetType().GetField("numOfPlayers", AllFlags).SetValue(playersManager, 4);

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();

                Component crManager = FindComponentByTypeName("MotorBrawl.CrownRush.CrownRushManager");
                Assert.IsNotNull(crManager, "CrownRushManager should auto-spawn in ProceduralMapSceneTest.");
                Type crType = crManager.GetType();

                // Verify infiniteLifes = true on all 4 players
                MethodInfo getPlayer = playersManager.GetType().GetMethod("GetPlayer", AllFlags);
                Type eventsType = GetGameType("VehicleTriggerAndCollisionEvents");
                for (int i = 0; i < 4; i++)
                {
                    Transform p = (Transform)getPlayer.Invoke(playersManager, new object[] { i });
                    Component ev = p.GetComponent(eventsType);
                    Assert.IsTrue((bool)eventsType.GetField("infiniteLifes", AllFlags).GetValue(ev),
                        $"Player {i} should have infiniteLifes=true in Crown Rush mode.");
                }

                // Start Crown Rush match and verify 3D Golden Crown exists loose on road
                crType.GetMethod("StartCrownRushNow", AllFlags).Invoke(crManager, null);
                Assert.IsTrue((bool)crType.GetProperty("IsCrownLoose", AllFlags).GetValue(crManager));

                Component crownVis = FindComponentByTypeName("MotorBrawl.CrownRush.CrownRushVisual");
                Assert.IsNotNull(crownVis, "CrownRushVisual 3D Golden Crown should exist.");

                CrownRushEngine engine = (CrownRushEngine)crType.GetProperty("Engine", AllFlags).GetValue(crManager);
                Assert.IsNotNull(engine);

                // Player 0 picks up Crown -> attached to P0
                Assert.IsTrue(engine.PickupLooseCrown(0));
                Transform p0 = (Transform)getPlayer.Invoke(playersManager, new object[] { 0 });
                Assert.IsTrue(crownVis.transform.IsChildOf(p0), "Golden Crown should attach to Player 0.");

                // Advance past steal cooldown -> Player 1 rams & steals Crown (+8 pts)!
                engine.Tick(1.0f);
                bool stolen = (bool)crType.GetMethod("NotifyPlayerCollision", AllFlags).Invoke(crManager, new object[] { 0, 1 });
                Assert.IsTrue(stolen, "Collision after cooldown should steal Crown from P0 to P1.");
                Assert.AreEqual(1, engine.CrownHolderId);
                Assert.AreEqual(8, engine.GetScore(1));
                Transform p1 = (Transform)getPlayer.Invoke(playersManager, new object[] { 1 });
                Assert.IsTrue(crownVis.transform.IsChildOf(p1), "Golden Crown should move to Player 1 on steal.");

                // Player 0 attacks Player 1 and Player 1 falls -> Crown drops & P0 earns +12 KO bounty!
                crType.GetMethod("NotifyPlayerAttacked", AllFlags).Invoke(crManager, new object[] { 0, 1 });
                bool dropped = (bool)crType.GetMethod("NotifyPlayerRespawnedFromFall", AllFlags).Invoke(crManager, new object[] { 1 });
                Assert.IsTrue(dropped, "Crown holder falling must drop the Crown.");
                Assert.IsTrue(engine.IsCrownLoose);
                Assert.GreaterOrEqual(engine.GetScore(0), 16, "P0 should have hold points + 12 KO bounty.");

                // P0 grabs loose Crown and ticks to TargetScore (25) -> Victory + Competitive Rank Card!
                Assert.IsTrue(engine.PickupLooseCrown(0));
                engine.Tick(3.5f);
                Assert.IsTrue(engine.MatchFinished, "Reaching target score must finish the Crown Rush match.");
                Assert.AreEqual(0, engine.WinnerId);

                yield return null;

                GameObject rankCard = GameObject.Find("CrownRushCompetitiveRankCard");
                Assert.IsNotNull(rankCard, "Victory Competitive Rank Card should be displayed on match completion.");
                Assert.IsTrue(rankCard.activeInHierarchy);

                Component roundMgr = FindComponentByTypeName("RoundManager");
                Assert.IsTrue((bool)roundMgr.GetType().GetField("roundFinished", AllFlags).GetValue(roundMgr),
                    "RoundManager should mark roundFinished=true when Crown Rush completes.");

                Assert.IsEmpty(unexpectedErrors, "Unexpected errors during Crown Rush arena loop:\n" + string.Join("\n", unexpectedErrors));
            }
            finally
            {
                Time.timeScale = 1f;
                Application.logMessageReceived -= logHandler;
                LogAssert.ignoreFailingMessages = false;
                GameModeConfig.ResetToDefaults();

                // Restore persistent profile
                var data = CompetitiveRankStore.Shared.Data;
                data.rating = savedRating;
                data.peakRating = savedPeak;
                data.winStreak = savedStreak;
                data.bestWinStreak = savedBestStreak;
                data.crownRushMatches = savedMatches;
                data.crownRushWins = savedWins;
                data.totalCrownSteals = savedSteals;
                data.totalKoBounties = savedKos;
                data.bestScore = savedBestScore;
                CompetitiveRankStore.Shared.Save();
            }
        }

        [UnityTest]
        public IEnumerator RespawnPosition_IsRandomizedAcrossRoad_AndNotAlwaysCenter()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                GameModeConfig.ResetToDefaults();
                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                Component pm = FindComponentByTypeName("PlayersManager");
                pm.GetType().GetField("numOfPlayers", AllFlags).SetValue(pm, 4);

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();

                Transform p0 = (Transform)pm.GetType().GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 0 });
                Type eventsType = GetGameType("VehicleTriggerAndCollisionEvents");
                Component ev = p0.GetComponent(eventsType);
                MethodInfo pickMethod = eventsType.GetMethod("PickRandomSafeRespawnPosition", AllFlags);
                Assert.IsNotNull(pickMethod);

                GameObject camObj = GameObject.FindGameObjectWithTag("CameraObjective");
                Assert.IsNotNull(camObj);
                Vector3 center = camObj.transform.position;

                var samples = new List<Vector3>();
                int nonCenterCount = 0;
                for (int i = 0; i < 16; i++)
                {
                    Vector3 pos = (Vector3)pickMethod.Invoke(ev, null);
                    samples.Add(pos);
                    Vector2 xzDelta = new Vector2(pos.x - center.x, pos.z - center.z);
                    if (xzDelta.magnitude > 0.75f)
                        nonCenterCount++;

                    Assert.LessOrEqual(xzDelta.magnitude, 9.5f, $"Respawn sample {pos} drifted too far from road center {center}.");
                    Assert.GreaterOrEqual(pos.y, 0.5f, "Respawn height must stay above road surface.");
                    Assert.LessOrEqual(pos.y, 4.0f, "Respawn height must not land on building rooftops.");
                }

                Assert.GreaterOrEqual(nonCenterCount, 8, "Respawn positions must vary away from the exact road center.");

                float maxPairDist = 0f;
                for (int i = 0; i < samples.Count; i++)
                    for (int j = i + 1; j < samples.Count; j++)
                        maxPairDist = Mathf.Max(maxPairDist, Vector3.Distance(samples[i], samples[j]));

                Assert.Greater(maxPairDist, 2.5f, "Randomized respawn positions should spread cleanly across the road.");
            }
            finally
            {
                Time.timeScale = 1f;
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator CrownRush_ImmunePlayerCannotPickupOrStealCrown_UntilImmunityEnds()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                GameModeConfig.CurrentMode = MatchMode.CrownRush;
                GameModeConfig.CrownRushTargetScore = 250;

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                Component pm = FindComponentByTypeName("PlayersManager");
                pm.GetType().GetField("numOfPlayers", AllFlags).SetValue(pm, 4);

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();

                Component crManager = FindComponentByTypeName("MotorBrawl.CrownRush.CrownRushManager");
                Type crType = crManager.GetType();
                crType.GetMethod("StartCrownRushNow", AllFlags).Invoke(crManager, null);

                MethodInfo getPlayer = pm.GetType().GetMethod("GetPlayer", AllFlags);
                Transform p0 = (Transform)getPlayer.Invoke(pm, new object[] { 0 });
                Type eventsType = GetGameType("VehicleTriggerAndCollisionEvents");
                Component ev0 = p0.GetComponent(eventsType);
                FieldInfo inmunityField = eventsType.GetField("inmunity", AllFlags);

                // 1. Place immune Player 0 directly on the loose Golden Crown -> must NOT pick it up!
                inmunityField.SetValue(ev0, true);
                Vector3 crownPos = (Vector3)crType.GetMethod("GetCrownWorldPosition", AllFlags).Invoke(crManager, null);
                p0.position = new Vector3(crownPos.x, p0.position.y, crownPos.z);
                yield return null;
                yield return null;

                Assert.IsTrue((bool)crType.GetProperty("IsCrownLoose", AllFlags).GetValue(crManager),
                    "Immune player driving onto the loose Golden Crown must NOT pick it up.");
                bool directPickup = (bool)crType.GetMethod("TryPickupLooseCrown", AllFlags).Invoke(crManager, new object[] { 0 });
                Assert.IsFalse(directPickup, "TryPickupLooseCrown must reject an immune player.");

                // 2. Non-immune Player 1 picks up Crown; after cooldown, immune Player 0 must NOT steal it!
                Assert.IsTrue((bool)crType.GetMethod("TryPickupLooseCrown", AllFlags).Invoke(crManager, new object[] { 1 }));
                CrownRushEngine engine = (CrownRushEngine)crType.GetProperty("Engine", AllFlags).GetValue(crManager);
                engine.Tick(1.2f);

                bool stealWhileImmune = (bool)crType.GetMethod("NotifyPlayerCollision", AllFlags).Invoke(crManager, new object[] { 0, 1 });
                Assert.IsFalse(stealWhileImmune, "Immune player must NOT be able to steal the Crown.");
                Assert.AreEqual(1, engine.CrownHolderId);

                // 3. Once immunity ends, Player 0 CAN steal the Crown normally!
                inmunityField.SetValue(ev0, false);
                bool stealAfterImmunity = (bool)crType.GetMethod("NotifyPlayerCollision", AllFlags).Invoke(crManager, new object[] { 0, 1 });
                Assert.IsTrue(stealAfterImmunity, "Non-immune player must be able to steal the Crown once immunity ends.");
                Assert.AreEqual(0, engine.CrownHolderId);

                // 4. F-228: Sustained bumper-to-bumper contact past cooldown expiry transfers Crown automatically via proximity fallback!
                Transform p1 = (Transform)getPlayer.Invoke(pm, new object[] { 1 });
                Component ev1 = p1.GetComponent(eventsType);
                inmunityField.SetValue(ev1, false);
                p1.position = p0.position + new Vector3(2.4f, 0f, 0f);
                engine.Tick(1.0f);
                yield return null;
                yield return null;
                Assert.AreEqual(1, engine.CrownHolderId,
                    "F-228: Grinding close to the Crown Holder after cooldown expires must reliably transfer the Crown even without a fresh OnCollisionEnter!");
            }
            finally
            {
                Time.timeScale = 1f;
                LogAssert.ignoreFailingMessages = false;
                GameModeConfig.ResetToDefaults();
            }
        }
    }
}
