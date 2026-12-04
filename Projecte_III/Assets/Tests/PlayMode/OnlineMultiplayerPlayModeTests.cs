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
        public IEnumerator MainMenu_HasOnlineMultiplayerUI_AndCanOpenServerBrowser()
        {
            SceneManager.LoadScene("Menu");
            yield return null;
            yield return null;

            var uiType = GetGameType("MotorBrawl.Online.OnlineMenuUI");
            Assert.IsNotNull(uiType);
            var ui = UnityEngine.Object.FindObjectOfType(uiType, true) as Component;
            Assert.IsNotNull(ui, "OnlineMenuUI should auto-spawn on Menu scene.");

            Assert.IsFalse((bool)uiType.GetProperty("IsModalOpen", AllFlags).GetValue(ui));
            uiType.GetMethod("OpenModal", AllFlags).Invoke(ui, null);
            Assert.IsTrue((bool)uiType.GetProperty("IsModalOpen", AllFlags).GetValue(ui), "Online Server Browser modal should open cleanly.");

            uiType.GetMethod("CloseModal", AllFlags).Invoke(ui, null);
            Assert.IsFalse((bool)uiType.GetProperty("IsModalOpen", AllFlags).GetValue(ui));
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
