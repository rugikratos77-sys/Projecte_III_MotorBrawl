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
    public class HotPotatoPlayModeTests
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

            CleanupDontDestroyOnLoad();
            yield return null;
        }

        private static void CleanupDontDestroyOnLoad()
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
                    UnityEngine.Object.Destroy(go);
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
            Assert.IsNotNull(t, $"Could not find type '{typeName}'.");
            return UnityEngine.Object.FindObjectOfType(t, true) as Component;
        }

        [UnityTest]
        public IEnumerator MainMenu_HasModeSelectorAndSwitchesToHotPotato()
        {
            GameModeConfig.ResetToDefaults();
            SceneManager.LoadScene("Menu");
            yield return null;
            yield return null;

            var selector = FindComponentByTypeName("MotorBrawl.HotPotato.MainMenuModeSelectorUI");
            Assert.IsNotNull(selector, "MainMenuModeSelectorUI should auto-spawn on Menu scene.");

            Assert.AreEqual(MatchMode.Deathmatch, GameModeConfig.CurrentMode);
            selector.GetType().GetMethod("OnToggleModeClicked", AllFlags).Invoke(selector, null);
            Assert.AreEqual(MatchMode.HotPotato, GameModeConfig.CurrentMode);

            Assert.AreEqual(HotPotatoExplosionRule.EliminateHolder, GameModeConfig.HotPotatoRule);
            selector.GetType().GetMethod("OnToggleRuleClicked", AllFlags).Invoke(selector, null);
            Assert.AreEqual(HotPotatoExplosionRule.LoseLife, GameModeConfig.HotPotatoRule);
        }

        [UnityTest]
        public IEnumerator HotPotatoArena_PassCooldown_FallKeepsBomb_AndDetonationEliminates()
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

            LogAssert.ignoreFailingMessages = true;
            Application.logMessageReceived += logHandler;
            try
            {
                GameModeConfig.CurrentMode = MatchMode.HotPotato;
                GameModeConfig.HotPotatoRule = HotPotatoExplosionRule.EliminateHolder;
                GameModeConfig.HotPotatoBombDuration = 5f;
                GameModeConfig.HotPotatoPassCooldown = 0.75f;

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                var playersManager = FindComponentByTypeName("PlayersManager");
                playersManager.GetType().GetField("numOfPlayers", AllFlags).SetValue(playersManager, 4);

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();

                var hpManager = FindComponentByTypeName("MotorBrawl.HotPotato.HotPotatoManager");
                Assert.IsNotNull(hpManager, "HotPotatoManager should spawn automatically in Hot Potato mode.");
                var hpType = hpManager.GetType();

                // Verify infinite lives enabled on vehicles so falling never eliminates
                var getPlayerMethod = playersManager.GetType().GetMethod("GetPlayer", AllFlags);
                var eventsType = GetGameType("VehicleTriggerAndCollisionEvents");
                for (int i = 0; i < 4; i++)
                {
                    Transform p = (Transform)getPlayerMethod.Invoke(playersManager, new object[] { i });
                    var ev = p.GetComponent(eventsType);
                    Assert.IsTrue((bool)eventsType.GetField("infiniteLifes", AllFlags).GetValue(ev),
                        $"Player {i} should have infiniteLifes=true in Hot Potato mode.");
                }

                // Force-start bomb on Player 0
                hpType.GetMethod("StartHotPotatoNow", AllFlags).Invoke(hpManager, new object[] { (int?)0 });
                Assert.AreEqual(0, (int)hpType.GetProperty("CurrentHolderId", AllFlags).GetValue(hpManager));

                // Verify 3D bomb visual is parented under Player 0
                Transform p0 = (Transform)getPlayerMethod.Invoke(playersManager, new object[] { 0 });
                var bombVis = FindComponentByTypeName("MotorBrawl.HotPotato.HotPotatoBombVisual");
                Assert.IsNotNull(bombVis, "HotPotatoBombVisual should exist on car.");
                Assert.IsTrue(bombVis.transform.IsChildOf(p0), "Bomb visual should be attached to Player 0.");

                // Simulate falling off map: Player 0 keeps bomb!
                hpType.GetMethod("NotifyPlayerRespawnedFromFall", AllFlags).Invoke(hpManager, new object[] { 0 });
                Assert.AreEqual(0, (int)hpType.GetProperty("CurrentHolderId", AllFlags).GetValue(hpManager),
                    "Player 0 must still hold the bomb after falling off the map.");
                Assert.IsTrue(bombVis.transform.IsChildOf(p0), "Bomb visual must stay attached to Player 0 after fall.");

                // Simulate collision: Player 0 passes bomb to Player 1
                bool passed = (bool)hpType.GetMethod("NotifyPlayerCollision", AllFlags).Invoke(hpManager, new object[] { 0, 1 });
                Assert.IsTrue(passed, "Collision should pass bomb from 0 to 1.");
                Assert.AreEqual(1, (int)hpType.GetProperty("CurrentHolderId", AllFlags).GetValue(hpManager));
                Transform p1 = (Transform)getPlayerMethod.Invoke(playersManager, new object[] { 1 });
                Assert.IsTrue(bombVis.transform.IsChildOf(p1), "Bomb visual should move to Player 1.");

                // Immediate bounce back is blocked by cooldown
                bool bouncedBack = (bool)hpType.GetMethod("NotifyPlayerCollision", AllFlags).Invoke(hpManager, new object[] { 1, 0 });
                Assert.IsFalse(bouncedBack, "Bomb should not bounce straight back during cooldown.");
                Assert.AreEqual(1, (int)hpType.GetProperty("CurrentHolderId", AllFlags).GetValue(hpManager));

                // Advance engine timer to detonate on Player 1
                var engine = (HotPotatoEngine)hpType.GetProperty("Engine", AllFlags).GetValue(hpManager);
                engine.Tick(6f);
                yield return null;

                // Player 1 should be eliminated (deactivated) and a new bomb should be assigned to one of {0, 2, 3}
                Assert.IsFalse(p1.parent.gameObject.activeSelf, "Player 1 should be eliminated when bomb detonates.");
                int nextHolder = (int)hpType.GetProperty("CurrentHolderId", AllFlags).GetValue(hpManager);
                Assert.AreNotEqual(1, nextHolder);
                Assert.IsTrue(nextHolder >= 0 && nextHolder < 4, "A new bomb should start on a surviving player.");

                Assert.IsEmpty(unexpectedErrors, "Unexpected errors during Hot Potato PlayMode test:\n" + string.Join("\n---\n", unexpectedErrors));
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
