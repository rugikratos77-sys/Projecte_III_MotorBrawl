using System;
using System.Collections;
using System.Reflection;
using MotorBrawl.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MotorBrawl.Tests.PlayMode
{
    public class RaceModePlayModeTests
    {
        private const BindingFlags AllFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            GameModeConfig.ResetToDefaults();
            if (SceneManager.GetActiveScene().name != "Menu")
            {
                SceneManager.LoadScene("Menu");
                yield return null;
            }
            foreach (GameObject pm in GameObject.FindGameObjectsWithTag("PlayersManager"))
            {
                if (pm != null) UnityEngine.Object.Destroy(pm);
            }
            yield return null;
        }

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
        public IEnumerator MainMenu_HasRaceModeCard_AndSelectsRaceModeCleanly()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                GameModeConfig.ResetToDefaults();
                SceneManager.LoadScene("Menu");
                yield return null;
                yield return null;

                var uiType = GetGameType("MotorBrawl.HotPotato.MainMenuModeSelectorUI");
                Assert.IsNotNull(uiType);
                var ui = UnityEngine.Object.FindObjectOfType(uiType, true) as Component;
                Assert.IsNotNull(ui);

                // Open the Mode Select modal and verify the Race Mode card exists!
                uiType.GetMethod("OpenModeMenu", AllFlags).Invoke(ui, new object[] { null, null });
                yield return null;

                GameObject raceCard = GameObject.Find("ModeCard_RaceMode");
                Assert.IsNotNull(raceCard, "Mode Select modal must contain ModeCard_RaceMode.");

                uiType.GetMethod("SelectMode", AllFlags).Invoke(ui, new object[] { MatchMode.RaceMode });
                Assert.AreEqual(MatchMode.RaceMode, GameModeConfig.CurrentMode);
                Assert.IsTrue(GameModeConfig.IsRaceMode);
                Assert.IsTrue(GameModeConfig.IsDerbyArena, "Race Mode must inherit Derby physics & item rules.");
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator RaceMode_BuildsCircuit_Spawns12ItemBoxes_UsesDerbySteering_AndSupportsBothWinConditions()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                GameModeConfig.ResetToDefaults();
                GameModeConfig.CurrentMode = MatchMode.RaceMode;

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                // Ensure 2 active cars (P1 + P2) enter the Race circuit
                var pmType = GetGameType("PlayersManager");
                Assert.IsNotNull(pmType);
                var pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
                Assert.IsNotNull(pmObj);
                var pmComp = pmObj.GetComponent(pmType);
                pmType.GetField("numOfPlayers", AllFlags).SetValue(pmComp, 2);

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();

                // 1. Verify RaceCircuitManager spawned AND DerbyArenaManager did NOT spawn!
                var raceMgrType = GetGameType("MotorBrawl.Race.RaceCircuitManager");
                var derbyMgrType = GetGameType("MotorBrawl.Derby.DerbyArenaManager");
                Assert.IsNotNull(raceMgrType);
                Assert.IsNotNull(derbyMgrType);

                var raceMgr = UnityEngine.Object.FindObjectOfType(raceMgrType) as Component;
                var derbyMgr = UnityEngine.Object.FindObjectOfType(derbyMgrType) as Component;
                Assert.IsNotNull(raceMgr, "RaceCircuitManager must spawn when MatchMode.RaceMode is active.");
                Assert.IsNull(derbyMgr, "DerbyArenaManager must NOT spawn in Race Mode.");

                // 2. Verify circuit tarmac deck, Start/Finish gantry, 12 item boxes, and Race HUD exist
                GameObject deck = GameObject.Find("RaceCircuitDeck");
                Assert.IsNotNull(deck, "Procedural RaceCircuitDeck must exist.");
                Assert.AreEqual("Road", deck.tag, "Circuit deck must be tagged Road for WheelCollider grip.");
                Assert.IsNotNull(deck.GetComponent<MeshCollider>(), "Circuit deck must have a MeshCollider.");
                Assert.IsNotNull(GameObject.Find("RaceStartFinishGantry"), "Start/Finish gantry must exist.");
                Assert.IsNotNull(GameObject.Find("RaceHudCanvas"), "Race HUD must exist.");

                int activeBoxes = (int)raceMgrType.GetProperty("ActiveBoxCount", AllFlags).GetValue(raceMgr);
                Assert.AreEqual(RaceCircuitEngine.RaceItemBoxCount, activeBoxes, "All 12 Race Mode item boxes should spawn on start.");

                // 3. Verify P1 & P2 spawned on the 2x2 grid and inherited F-040 Derby WheelCollider/steering physics!
                var getPlayer = pmType.GetMethod("GetPlayer", AllFlags);
                Transform car0 = getPlayer.Invoke(pmComp, new object[] { 0 }) as Transform;
                Transform car1 = getPlayer.Invoke(pmComp, new object[] { 1 }) as Transform;
                Assert.IsNotNull(car0);
                Assert.IsNotNull(car1);

                RaceCircuitEngine.ProjectPosition(car0.position, out float car0Lat);
                Assert.Less(car0Lat, RaceCircuitEngine.TrackHalfWidth, "Car 0 must start on the circuit tarmac.");

                WheelCollider wc = car0.GetComponentInChildren<WheelCollider>();
                Assert.IsNotNull(wc);
                Assert.Less(wc.sidewaysFriction.stiffness, 0.25f, "Race Mode cars must inherit F-040 Derby crisp steering WheelCollider tuning.");

                // 4. Verify fall-off respawns cleanly onto the circuit checkpoint and decrements life!
                var pvType = GetGameType("PlayerVehicleScript");
                var pv0 = car0.GetComponent(pvType);
                int livesBeforeFall = (int)pvType.GetField("lifes", AllFlags).GetValue(pv0);
                car0.position = new Vector3(0f, DerbyArenaEngine.FallDeathHeightY - 2f, -38f);
                yield return null;
                yield return null;

                int livesAfterFall = (int)pvType.GetField("lifes", AllFlags).GetValue(pv0);
                Assert.Less(livesAfterFall, livesBeforeFall, "Falling off the circuit cliff must cost a life.");
                Assert.Greater(car0.position.y, -1f, "Car must respawn back on top of the circuit checkpoint.");

                // 5. Verify completing 3 laps triggers Race Victory via RoundManager!
                var tracker = raceMgrType.GetProperty("ProgressTracker", AllFlags).GetValue(raceMgr) as RaceCircuitEngine.RaceProgressTracker;
                Assert.IsNotNull(tracker);
                RaceCheckpoint[] cps = RaceCircuitEngine.GetCheckpoints();
                for (int lap = 0; lap < RaceCircuitEngine.TotalLaps; lap++)
                {
                    for (int c = 1; c < cps.Length; c++)
                        tracker.UpdateCar(1, cps[c].Position, true);
                    tracker.UpdateCar(1, cps[0].Position, true);
                }

                yield return null;
                yield return null;

                var roundMgrType = GetGameType("RoundManager");
                var roundMgr = UnityEngine.Object.FindObjectOfType(roundMgrType);
                Assert.IsNotNull(roundMgr);
                bool finished = (bool)roundMgrType.GetField("roundFinished", AllFlags).GetValue(roundMgr);
                int winnerId = (int)roundMgrType.GetField("playerWinner", AllFlags).GetValue(roundMgr);
                Assert.IsTrue(finished, "Completing 3 laps must finish the match immediately.");
                Assert.AreEqual(1, winnerId, "Player 2 (slot 1) should be declared the Race Winner.");
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }
    }
}
