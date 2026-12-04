using System;
using System.Collections;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MotorBrawl.Tests.PlayMode
{
    public class UpgradeBaselinePlayModeTests
    {
        private const BindingFlags AllFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;

            // Load Menu first so Current Building Scene scripts stop updating before PlayersManager is destroyed
            if (SceneManager.GetActiveScene().name != "Menu")
            {
                SceneManager.LoadScene("Menu");
                yield return null;
            }

            CleanupPlayersManager();
            yield return null;
        }

        private static void CleanupPlayersManager()
        {
            var pm = GameObject.FindGameObjectWithTag("PlayersManager");
            if (pm != null)
            {
                var pmComp = pm.GetComponent(GetGameType("PlayersManager"));
                if (pmComp != null)
                {
                    var onSceneLoaded = pmComp.GetType().GetMethod("OnSceneLoaded", AllFlags);
                    if (onSceneLoaded != null)
                    {
                        var del = (UnityEngine.Events.UnityAction<Scene, LoadSceneMode>)Delegate.CreateDelegate(
                            typeof(UnityEngine.Events.UnityAction<Scene, LoadSceneMode>), pmComp, onSceneLoaded);
                        SceneManager.sceneLoaded -= del;
                    }
                }

                for (int i = 0; i < pm.transform.childCount; i++)
                {
                    var pd = pm.transform.GetChild(i).GetComponent(GetGameType("PlayerData"));
                    if (pd != null)
                    {
                        var onSceneLoaded = pd.GetType().GetMethod("OnSceneLoaded", AllFlags);
                        if (onSceneLoaded != null)
                        {
                            var del = (UnityEngine.Events.UnityAction<Scene, LoadSceneMode>)Delegate.CreateDelegate(
                                typeof(UnityEngine.Events.UnityAction<Scene, LoadSceneMode>), pd, onSceneLoaded);
                            SceneManager.sceneLoaded -= del;
                        }
                    }
                }

                UnityEngine.Object.Destroy(pm);
            }

            foreach (var go in UnityEngine.Object.FindObjectsOfType<GameObject>(true))
            {
                if (go.scene.name == "DontDestroyOnLoad" && (go.name == "PLAYER" || go.name == "AudioManager"))
                {
                    UnityEngine.Object.Destroy(go);
                }
            }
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

        private static Component FindComponentByTypeName(string typeName)
        {
            var t = GetGameType(typeName);
            Assert.IsNotNull(t, $"Could not find type '{typeName}' in loaded assemblies.");
            return UnityEngine.Object.FindObjectOfType(t, true) as Component;
        }

        [UnityTest]
        public IEnumerator MenuScene_LoadsWithCoreMenuComponents()
        {
            SceneManager.LoadScene("Menu");
            yield return null;
            yield return null;

            var menuFunctions = FindComponentByTypeName("MenuFunctions");
            var menuInputs = FindComponentByTypeName("MainMenuManageInputs");
            var sceneManager = FindComponentByTypeName("LoadSceneManager");

            Assert.IsNotNull(menuFunctions, "MenuFunctions should exist in Menu scene.");
            Assert.IsNotNull(menuInputs, "MainMenuManageInputs should exist in Menu scene.");
            Assert.IsNotNull(sceneManager, "LoadSceneManager should exist in Menu scene.");
        }

        [UnityTest]
        public IEnumerator DeathmatchRound_FullFlowAndExistingItemsWork()
        {
            // Current Building Scene and ProceduralMapSceneTest have ParsecStreamFull enabled on Main Camera (pre-existing asset setup).
            // Capture all log errors/exceptions and fail on any unexpected one while allowing the two known Parsec logs on ARM64 macOS.
            var unexpectedErrors = new System.Collections.Generic.List<string>();
            Application.LogCallback logHandler = (condition, stackTrace, type) =>
            {
                if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert)
                    return;
                if (condition.Contains("ParsecStreamFull") || condition.Contains("DllNotFoundException: parsec"))
                    return;
                unexpectedErrors.Add($"[{type}] {condition}\n{stackTrace}");
            };

            LogAssert.ignoreFailingMessages = true;
            Application.logMessageReceived += logHandler;
            try
            {
                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                var playersManager = FindComponentByTypeName("PlayersManager");
                Assert.IsNotNull(playersManager, "PlayersManager should exist in Current Building Scene.");

                var pmType = playersManager.GetType();
                pmType.GetField("numOfPlayers", AllFlags).SetValue(playersManager, 4);

                // Transition to the arena scene
                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();

                var roundManager = FindComponentByTypeName("RoundManager");
                Assert.IsNotNull(roundManager, "RoundManager should exist in ProceduralMapSceneTest.");

                var rmType = roundManager.GetType();
                Assert.IsFalse((bool)rmType.GetField("roundFinished", AllFlags).GetValue(roundManager),
                    "Round should not be finished immediately on load.");

                // Verify players exist and have 3 lives
                var getPlayerMethod = pmType.GetMethod("GetPlayer", AllFlags);
                Transform p0 = (Transform)getPlayerMethod.Invoke(playersManager, new object[] { 0 });
                Assert.IsNotNull(p0, "Player 0 transform should exist.");

                var vehicleType = GetGameType("PlayerVehicleScript");
                var rmgType = GetGameType("RandomModifierGet");
                var modEnumType = rmgType.GetNestedType("ModifierTypes", AllFlags);

                var p0Vehicle = p0.GetComponent(vehicleType);
                var p0Mod = p0.GetComponent(rmgType);
                Assert.IsNotNull(p0Vehicle, "Player 0 should have PlayerVehicleScript.");
                Assert.IsNotNull(p0Mod, "Player 0 should have RandomModifierGet.");
                Assert.AreEqual(3, (int)vehicleType.GetField("lifes", AllFlags).GetValue(p0Vehicle), "Initial lives should be 3.");

                // Verify existing modifiers can be equipped cleanly
                var setModMethod = rmgType.GetMethod("SetModifier", AllFlags);
                string[] existingMods = { "PLUNGER", "SPATULA", "OIL", "PAINT_GUN", "SALTO_BOMBA", "BOOST" };
                foreach (string modName in existingMods)
                {
                    object enumVal = Enum.Parse(modEnumType, modName);
                    setModMethod.Invoke(p0Mod, new[] { enumVal });
                    object current = rmgType.GetField("currentModifier", AllFlags).GetValue(p0Mod);
                    Assert.AreEqual(enumVal, current, $"Modifier {modName} should be equipped.");
                }

                // Activate Boost directly to confirm physics modifier works without exceptions
                var boostComp = p0.GetComponent(GetGameType("BoostModifierScript"));
                Assert.IsNotNull(boostComp, "BoostModifierScript should be on player.");
                boostComp.GetType().GetMethod("Active", AllFlags).Invoke(boostComp, new object[] { Vector3.forward, 0.2f, 1.0f });
                yield return new WaitForFixedUpdate();

                // Simulate eliminating players 1, 2, and 3 so Player 0 wins Deathmatch
                for (int i = 1; i < 4; i++)
                {
                    Transform pi = (Transform)getPlayerMethod.Invoke(playersManager, new object[] { i });
                    var vi = pi.GetComponent(vehicleType);
                    vehicleType.GetField("lifes", AllFlags).SetValue(vi, 0);
                    pi.parent.gameObject.SetActive(false);
                }

                yield return null;
                yield return null;

                bool finished = (bool)rmType.GetField("roundFinished", AllFlags).GetValue(roundManager);
                int winner = (int)rmType.GetField("playerWinner", AllFlags).GetValue(roundManager);
                GameObject winnerUI = (GameObject)rmType.GetField("WinnerUI", AllFlags).GetValue(roundManager);

                Assert.IsTrue(finished, "Deathmatch round should finish when only 1 player remains alive.");
                Assert.AreEqual(0, winner, "Player 0 should be declared the Deathmatch winner.");
                Assert.IsTrue(winnerUI.activeSelf, "WinnerUI should be active when round finishes.");

                Assert.IsEmpty(unexpectedErrors, "Unexpected errors during Deathmatch flow:\n" + string.Join("\n---\n", unexpectedErrors));
            }
            finally
            {
                Application.logMessageReceived -= logHandler;
                LogAssert.ignoreFailingMessages = false;
                Time.timeScale = 1f;
            }
        }
    }
}
