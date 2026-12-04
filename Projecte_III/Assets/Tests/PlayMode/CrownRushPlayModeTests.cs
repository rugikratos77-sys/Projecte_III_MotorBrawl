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
            toggleMode.Invoke(selector, null); // Deathmatch -> HotPotato
            Assert.AreEqual(MatchMode.HotPotato, GameModeConfig.CurrentMode);

            toggleMode.Invoke(selector, null); // HotPotato -> CrownRush
            Assert.AreEqual(MatchMode.CrownRush, GameModeConfig.CurrentMode);

            GameObject rankPill = GameObject.Find("CompetitiveRankPill");
            Assert.IsNotNull(rankPill, "CompetitiveRankPill should be active inside the Game Mode Menu.");
            Assert.IsTrue(rankPill.activeInHierarchy);

            Assert.AreEqual(250, GameModeConfig.CrownRushTargetScore);
            MethodInfo cycleTarget = selector.GetType().GetMethod("OnCycleCrownTargetClicked", AllFlags);
            cycleTarget.Invoke(selector, null);
            Assert.AreEqual(350, GameModeConfig.CrownRushTargetScore);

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
    }
}
