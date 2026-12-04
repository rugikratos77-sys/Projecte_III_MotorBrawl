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
    public class OnlineMultiplayerPlayModeTests
    {
        private const BindingFlags AllFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            var netType = GetGameType("MotorBrawl.Online.OnlineMultiplayerManager");
            if (netType != null)
            {
                var inst = netType.GetProperty("Instance", AllFlags)?.GetValue(null) as Component;
                if (inst != null)
                {
                    netType.GetMethod("Disconnect", AllFlags)?.Invoke(inst, null);
                    UnityEngine.Object.Destroy(inst.gameObject);
                }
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
        public IEnumerator OnlineUI_AbsentOnMainMenu_PresentInLobby_AndOpensServerBrowser()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                // 1. Online Multiplayer UI must NOT appear on the Main Menu
                SceneManager.LoadScene("Menu");
                yield return null;
                yield return null;

                var uiType = GetGameType("MotorBrawl.Online.OnlineMenuUI");
                Assert.IsNotNull(uiType);
                var menuUi = UnityEngine.Object.FindObjectOfType(uiType, true) as Component;
                Assert.IsNull(menuUi, "OnlineMenuUI must NOT spawn on Menu scene.");

                // 2. Online Multiplayer UI spawns cleanly aligned in the Players Lobby (Current Building Scene)
                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                var lobbyUi = UnityEngine.Object.FindObjectOfType(uiType, true) as Component;
                Assert.IsNotNull(lobbyUi, "OnlineMenuUI should auto-spawn in Current Building Scene (Lobby).");

                Assert.IsFalse((bool)uiType.GetProperty("IsModalOpen", AllFlags).GetValue(lobbyUi));
                uiType.GetMethod("OpenModal", AllFlags).Invoke(lobbyUi, null);
                Assert.IsTrue((bool)uiType.GetProperty("IsModalOpen", AllFlags).GetValue(lobbyUi), "Online Server Browser modal should open cleanly from Lobby.");

                uiType.GetMethod("CloseModal", AllFlags).Invoke(lobbyUi, null);
                Assert.IsFalse((bool)uiType.GetProperty("IsModalOpen", AllFlags).GetValue(lobbyUi));
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator PlayerDeath_LosesHeldModifierItem_EvenInInfiniteLivesModes()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                GameModeConfig.CurrentMode = MatchMode.CrownRush;
                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                var pmType = GetGameType("PlayersManager");
                var pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                pmType.GetField("numOfPlayers", AllFlags).SetValue(pm, 4);

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();

                Transform p0 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 0 });
                var rmgType = GetGameType("RandomModifierGet");
                var rmg = p0.GetComponent(rmgType);
                var modEnumType = rmgType.GetNestedType("ModifierTypes", AllFlags);
                object shockwaveVal = Enum.Parse(modEnumType, "SHOCKWAVE");
                object noneVal = Enum.Parse(modEnumType, "NONE");

                // Give Player 0 a held Shockwave item & show it on HUD
                rmgType.GetMethod("SetModifier", AllFlags).Invoke(rmg, new object[] { shockwaveVal });
                Assert.AreEqual(shockwaveVal, rmgType.GetField("currentModifier", AllFlags).GetValue(rmg));

                // Trigger a fall death (velocity.y <= -30) while in Crown Rush (infiniteLifes = true!)
                Rigidbody rb = p0.GetComponent<Rigidbody>();
                rb.velocity = new Vector3(0f, -38f, 0f);
                yield return null;
                yield return new WaitForFixedUpdate();
                yield return null;

                Assert.AreEqual(noneVal, rmgType.GetField("currentModifier", AllFlags).GetValue(rmg),
                    "Player must lose their held item upon dying/falling off the map (even in infinite-lives modes).");
            }
            finally
            {
                Time.timeScale = 1f;
                GameModeConfig.ResetToDefaults();
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator OnlineHost_StartsViaNetcode_DiscoversOverLanLoopback_AndDisconnectsCleanly()
        {
            const ushort testGamePort = 17777;
            const int testDiscoveryPort = 47899;

            SceneManager.LoadScene("Menu");
            yield return null;

            var netType = GetGameType("MotorBrawl.Online.OnlineMultiplayerManager");
            Assert.IsNotNull(netType);
            var net = netType.GetMethod("EnsureInstance", AllFlags).Invoke(null, null) as Component;
            Assert.IsNotNull(net);

            var discoveryObj = netType.GetProperty("Discovery", AllFlags).GetValue(net);
            var discoveryType = discoveryObj.GetType();
            discoveryType.GetMethod("StartListening", AllFlags).Invoke(discoveryObj, new object[] { (int?)testDiscoveryPort });

            bool hosted = (bool)netType.GetMethod("StartHost", AllFlags).Invoke(net, new object[] { "LAN Test Room", testGamePort, (int?)testDiscoveryPort });
            Assert.IsTrue(hosted, "NGO Host should start cleanly on test port.");
            Assert.IsTrue((bool)netType.GetProperty("IsHost", AllFlags).GetValue(net));
            Assert.IsTrue((bool)netType.GetProperty("IsOnlineSessionActive", AllFlags).GetValue(net));

            // Wait up to 1.5s for real UDP LAN discovery beacon to arrive via loopback
            List<DiscoveredServerInfo> discovered = null;
            float deadline = Time.realtimeSinceStartup + 1.5f;
            while (Time.realtimeSinceStartup < deadline)
            {
                discovered = (List<DiscoveredServerInfo>)discoveryType.GetMethod("GetDiscoveredServers", AllFlags).Invoke(discoveryObj, null);
                if (discovered != null && discovered.Count > 0)
                    break;
                yield return null;
            }

            Assert.IsNotNull(discovered);
            Assert.Greater(discovered.Count, 0, "Hosted room should be auto-discovered over UDP LAN loopback.");
            Assert.AreEqual("LAN Test Room", discovered[0].RoomName);
            Assert.AreEqual(testGamePort, discovered[0].GamePort);
            Assert.AreEqual(1, discovered[0].CurrentPlayers);

            // Disconnect cleanly
            netType.GetMethod("Disconnect", AllFlags).Invoke(net, null);
            yield return null;

            Assert.IsFalse((bool)netType.GetProperty("IsOnlineSessionActive", AllFlags).GetValue(net), "Host should disconnect cleanly.");
        }
    }
}
