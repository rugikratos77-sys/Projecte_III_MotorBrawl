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
        public IEnumerator MainMenu_HasModeSelectorAndDisablesHotPotatoModeInFavorOfItemPickup()
        {
            GameModeConfig.ResetToDefaults();
            SceneManager.LoadScene("Menu");
            yield return null;
            yield return null;

            var selector = FindComponentByTypeName("MotorBrawl.HotPotato.MainMenuModeSelectorUI");
            Assert.IsNotNull(selector, "MainMenuModeSelectorUI should auto-spawn on Menu scene.");

            // F-024 / F-045 / F-084 / F-173 / F-187: Hot Potato mode card is disabled; mode selector cycles Deathmatch -> Crown Rush -> Race Mode -> Random -> Tournament -> Scrap -> Deathmatch
            Assert.IsNull(GameObject.Find("ModeCard_HotPotato"), "ModeCard_HotPotato must not exist when Hot Potato mode is disabled.");
            Assert.AreEqual(MatchMode.Deathmatch, GameModeConfig.CurrentMode);
            Assert.IsFalse(GameModeConfig.IsRandomMatchEnabled);
            Assert.IsFalse(GameModeConfig.IsTournamentModeEnabled);
            selector.GetType().GetMethod("OnToggleModeClicked", AllFlags).Invoke(selector, null);
            Assert.AreEqual(MatchMode.CrownRush, GameModeConfig.CurrentMode);
            Assert.IsFalse(GameModeConfig.IsRandomMatchEnabled);
            selector.GetType().GetMethod("OnToggleModeClicked", AllFlags).Invoke(selector, null);
            Assert.AreEqual(MatchMode.RaceMode, GameModeConfig.CurrentMode);
            Assert.IsFalse(GameModeConfig.IsRandomMatchEnabled);
            selector.GetType().GetMethod("OnToggleModeClicked", AllFlags).Invoke(selector, null);
            Assert.IsTrue(GameModeConfig.IsRandomMatchEnabled, "4th toggle step must select Random multiplayer mode.");
            selector.GetType().GetMethod("OnToggleModeClicked", AllFlags).Invoke(selector, null);
            Assert.IsTrue(GameModeConfig.IsTournamentModeEnabled, "5th toggle step must select Tournament mode.");
            Assert.IsFalse(GameModeConfig.IsRandomMatchEnabled);
            selector.GetType().GetMethod("OnToggleModeClicked", AllFlags).Invoke(selector, null);
            Assert.IsFalse(GameModeConfig.IsRandomMatchEnabled);
            Assert.IsFalse(GameModeConfig.IsTournamentModeEnabled);
            Assert.AreEqual(MatchMode.Scrap, GameModeConfig.CurrentMode, "6th toggle step must select Scrap (Ferralla) co-op mode.");
            selector.GetType().GetMethod("OnToggleModeClicked", AllFlags).Invoke(selector, null);
            Assert.IsFalse(GameModeConfig.IsRandomMatchEnabled);
            Assert.IsFalse(GameModeConfig.IsTournamentModeEnabled);
            Assert.AreEqual(MatchMode.Deathmatch, GameModeConfig.CurrentMode);
        }

        [UnityTest]
        public IEnumerator HotPotatoBombItem_SpawnsOnActivator_PassesToRivalOnCollision_AndDetonatesOnHolder()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                GameModeConfig.CurrentMode = MatchMode.Deathmatch;
                GameModeConfig.CurrentMapType = ArenaMapType.DerbyArena;

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                var playersManager = FindComponentByTypeName("PlayersManager");
                playersManager.GetType().GetField("numOfPlayers", AllFlags).SetValue(playersManager, 2);

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();

                var tutType = GetGameType("TutorialWindow");
                var tut = UnityEngine.Object.FindObjectOfType(tutType, true) as Component;
                if (tut != null) tutType.GetMethod("DismissNow", AllFlags).Invoke(tut, null);
                Time.timeScale = 1f;

                var getPlayerMethod = playersManager.GetType().GetMethod("GetPlayer", AllFlags);
                Transform p0 = (Transform)getPlayerMethod.Invoke(playersManager, new object[] { 0 });
                Transform p1 = (Transform)getPlayerMethod.Invoke(playersManager, new object[] { 1 });

                // Verify HUD has a valid Hot Potato Bomb sprite ready for box rolls!
                var hudType = GetGameType("PlayersHUD");
                Component hud0 = UnityEngine.Object.FindObjectOfType(hudType, false) as Component;
                Assert.IsNotNull(hud0);
                Sprite[] sprites = (Sprite[])hudType.GetField("possibleModifiers", AllFlags).GetValue(hud0);
                var modEnumType = GetGameType("RandomModifierGet").GetNestedType("ModifierTypes", AllFlags);
                int bombIdx = (int)Enum.Parse(modEnumType, "HOT_POTATO_BOMB");
                Assert.Greater(sprites.Length, bombIdx);
                Assert.IsNotNull(sprites[bombIdx], "HUD must have a valid cartoon Hot Potato Bomb icon sprite.");

                // Activate HotPotatoBombModifier on Player 0 -> bomb tag spawns onto Player 0!
                var bombModType = GetGameType("MotorBrawl.Modifiers.HotPotatoBombModifier");
                Component p0Bomb = p0.GetComponent(bombModType) ?? p0.gameObject.AddComponent(bombModType);
                bombModType.GetMethod("Activate", AllFlags).Invoke(p0Bomb, new object[] { 3.0f });

                Assert.IsTrue((bool)bombModType.GetMethod("IsPlayerHoldingBomb", AllFlags).Invoke(null, new object[] { 0 }),
                    "Activating Hot Potato Bomb item must attach the bomb tag onto the activating player first.");
                var bombVis = FindComponentByTypeName("MotorBrawl.HotPotato.HotPotatoBombVisual");
                Assert.IsNotNull(bombVis, "3D Hot Potato Bomb visual must spawn on activator.");
                Assert.IsTrue(bombVis.transform.IsChildOf(p0), "Bomb visual must be attached to Player 0.");

                // Collide Player 0 with Player 1 -> bomb passes to Player 1!
                bool passed = (bool)bombModType.GetMethod("NotifyCarCollision", AllFlags).Invoke(null, new object[] { 0, 1 });
                Assert.IsTrue(passed, "Car-on-car collision must pass the Hot Potato Bomb tag to the rival.");
                Assert.IsFalse((bool)bombModType.GetMethod("IsPlayerHoldingBomb", AllFlags).Invoke(null, new object[] { 0 }));
                Assert.IsTrue((bool)bombModType.GetMethod("IsPlayerHoldingBomb", AllFlags).Invoke(null, new object[] { 1 }));
                Assert.IsTrue(bombVis.transform.IsChildOf(p1), "Bomb visual must transfer onto Player 1.");

                // Immediate bounce-back blocked by pass cooldown
                bool bounced = (bool)bombModType.GetMethod("NotifyCarCollision", AllFlags).Invoke(null, new object[] { 1, 0 });
                Assert.IsFalse(bounced, "Pass cooldown must block instant boomerang back to Player 0.");

                // Detonate on Player 1 -> deducts 1 life & cleans up active bomb
                var pvType = GetGameType("PlayerVehicleScript");
                Component p1Pv = p1.GetComponent(pvType);
                int livesBefore = (int)pvType.GetField("lifes", AllFlags).GetValue(p1Pv);
                bombModType.GetMethod("TickActiveBombs", AllFlags).Invoke(null, new object[] { 3.5f });
                yield return null;

                int livesAfter = (int)pvType.GetField("lifes", AllFlags).GetValue(p1Pv);
                Assert.AreEqual(livesBefore - 1, livesAfter, "Detonating Hot Potato Bomb must deduct 1 life from the holder in Deathmatch.");
                Assert.AreEqual(0, (int)bombModType.GetProperty("ActiveBombCount", AllFlags).GetValue(null),
                    "Active bomb must clean up cleanly after detonation.");
            }
            finally
            {
                var bombModType = GetGameType("MotorBrawl.Modifiers.HotPotatoBombModifier");
                bombModType?.GetMethod("ClearAllActiveBombs", AllFlags)?.Invoke(null, null);
                LogAssert.ignoreFailingMessages = false;
            }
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
