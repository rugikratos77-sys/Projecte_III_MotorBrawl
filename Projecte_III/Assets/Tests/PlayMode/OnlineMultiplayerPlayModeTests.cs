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
            foreach (var pm in GameObject.FindGameObjectsWithTag("PlayersManager"))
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

                // F-210: Legacy Parsec globe button ("Online Button") must be hidden on ALL platforms
                // and OnlineMultiplayerEntryBtn must dock flush at top-right (-20, -14).
                Assert.IsNull(GameObject.Find("Online Button"), "F-210: Legacy Parsec 'Online Button' must be hidden in Lobby.");
                GameObject entryBtnObj = GameObject.Find("OnlineMultiplayerEntryBtn");
                Assert.IsNotNull(entryBtnObj, "OnlineMultiplayerEntryBtn must be visible in Lobby.");
                RectTransform entryRt = entryBtnObj.GetComponent<RectTransform>();
                Assert.AreEqual(-20f, entryRt.anchoredPosition.x, 0.5f, "F-210: Online button must dock flush at top-right (-20).");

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

        [UnityTest]
        public IEnumerator OnlineMatchSync_HostSnapshotAndTilePacket_MirrorCameraCarsWheelsAndCrownRushOnClient()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                GameModeConfig.CurrentMode = MatchMode.CrownRush;
                GameModeConfig.CrownRushTargetScore = 250;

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

                // Attach OnlineMatchSync and feed a serialized Host snapshot + Host tile packet directly
                GameObject syncHost = new GameObject("TestOnlineMatchSync");
                var syncType = GetGameType("MotorBrawl.Online.OnlineMatchSync");
                Component sync = syncHost.AddComponent(syncType);
                yield return null;

                // 1. Verify Host-driven exact tile replication works and deduplicates by SequenceIndex
                var genType = GetGameType("GenerateNewTile");
                Component gen = UnityEngine.Object.FindObjectOfType(genType, true) as Component;
                Assert.IsNotNull(gen);
                int beforeTiles = (int)genType.GetProperty("TilesSpawnedCount", AllFlags).GetValue(gen);
                var tilePkt = new OnlineTileSpawnPacket
                {
                    SequenceIndex = 99,
                    PrefabName = "Obstacle_Straight 1",
                    Position = new Vector3(0f, 0f, 180f),
                    Rotation = Quaternion.identity,
                    ObstacleSeed = 12345
                };
                bool spawnedFirst = (bool)genType.GetMethod("SpawnExactTileFromHost", AllFlags).Invoke(gen, new object[] { tilePkt });
                bool spawnedDup = (bool)genType.GetMethod("SpawnExactTileFromHost", AllFlags).Invoke(gen, new object[] { tilePkt });
                Assert.IsTrue(spawnedFirst, "Client must spawn exact Host road tile.");
                Assert.IsFalse(spawnedDup, "Duplicate SequenceIndex tile packet must be ignored.");
                Assert.AreEqual(beforeTiles + 1, (int)genType.GetProperty("TilesSpawnedCount", AllFlags).GetValue(gen));

                // 2. Verify Host OnlineWorldSnapshot mirrors camera, car transform + sibling wheels, hats, and Crown Rush HUD/3D Crown!
                var snap = new OnlineWorldSnapshot
                {
                    Tick = 120,
                    CameraTargetPos = new Vector3(0f, 1f, 34f),
                    CameraTargetRot = Quaternion.Euler(0f, 15f, 0f),
                    CrownRushActive = true,
                    CrownHolderId = 1,
                    LooseCrownPos = Vector3.zero,
                    CrownTimeRemaining = 95f,
                    CrownIsOvertime = false,
                    CrownTargetScore = 250,
                    CrownScores = new ushort[] { 40, 112, 24, 8 },
                    RoundFinished = false,
                    WinnerId = -1
                };
                snap.Cars[0] = new OnlineCarState { Position = new Vector3(-3f, 0.6f, 30f), Rotation = Quaternion.identity, Velocity = new Vector3(0f, 0f, 10f), Lives = 3, Active = true, ModifierType = 6, HatId = (byte)HatId.TopHat, Immune = false, ColorIndex = 0 };
                snap.Cars[1] = new OnlineCarState { Position = new Vector3(2f, 0.6f, 35f), Rotation = Quaternion.Euler(0f, 20f, 0f), Velocity = new Vector3(0f, 0f, 12f), Lives = 3, Active = true, ModifierType = 9, HatId = (byte)HatId.RoyalCrown, Immune = true, ColorIndex = 1 };
                snap.Cars[2] = new OnlineCarState { Position = new Vector3(-1f, 0.6f, 28f), Rotation = Quaternion.identity, Velocity = Vector3.zero, Lives = 3, Active = true, ModifierType = 9, HatId = (byte)HatId.None, Immune = false, ColorIndex = 2 };
                snap.Cars[3] = new OnlineCarState { Position = new Vector3(4f, 0.6f, 29f), Rotation = Quaternion.identity, Velocity = Vector3.zero, Lives = 3, Active = true, ModifierType = 9, HatId = (byte)HatId.None, Immune = false, ColorIndex = 3 };

                // Round-trip through binary serialization just like real UDP transport!
                OnlineWorldSnapshot wireSnap = OnlineWorldSnapshot.Deserialize(snap.Serialize());
                syncType.GetMethod("HandleWorldSnapshot", AllFlags).Invoke(sync, new object[] { wireSnap });
                syncType.GetMethod("InterpolateClientWorld", AllFlags).Invoke(sync, new object[] { 0.5f });

                GameObject camObj = GameObject.FindGameObjectWithTag("CameraObjective");
                Assert.AreEqual(34f, camObj.transform.position.z, 0.25f, "Client camera target must sync to Host's CameraTargetPos.");

                Transform p1 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 1 });
                Assert.AreEqual(35f, p1.position.z, 0.25f, "Client car P2 must sync to Host position.");
                Transform p1Wheels = p1.parent.GetChild(1);
                Assert.AreEqual(p1.localPosition.z, p1Wheels.localPosition.z, 0.05f, "Client car visual wheels must move with car body.");

                var crownVisType = GetGameType("MotorBrawl.CrownRush.CrownRushVisual");
                Component crownVis = UnityEngine.Object.FindObjectOfType(crownVisType, true) as Component;
                Assert.IsNotNull(crownVis);
                Assert.IsTrue(crownVis.transform.IsChildOf(p1), "Client 3D Golden Crown must mount onto Host's authoritative CrownHolderId (P2).");

                // 3. Verify car colors & 3D cosmetic hats synced from Host snapshot onto Client cars
                var colorUtilType = GetGameType("MotorBrawl.Online.OnlineCarColorUtility");
                Assert.IsNotNull(colorUtilType);
                int p0Color = (int)colorUtilType.GetMethod("ResolveCarColorIndex", AllFlags).Invoke(null, new object[] { (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 0 }) });
                int p1Color = (int)colorUtilType.GetMethod("ResolveCarColorIndex", AllFlags).Invoke(null, new object[] { p1 });
                Assert.AreEqual(0, p0Color, "P1 car color should match snapshot ColorIndex 0.");
                Assert.AreEqual(1, p1Color, "P2 car color should match snapshot ColorIndex 1.");

                var hatType = GetGameType("MotorBrawl.Cosmetics.CarHatAttachment");
                Component p1Hat = p1.GetComponent(hatType);
                Assert.IsNotNull(p1Hat);
                Assert.AreEqual(HatId.RoyalCrown, (HatId)hatType.GetProperty("CurrentHat", AllFlags).GetValue(p1Hat),
                    "P2 3D cosmetic hat should sync from Host snapshot.");

                UnityEngine.Object.Destroy(syncHost);
            }
            finally
            {
                Time.timeScale = 1f;
                GameModeConfig.ResetToDefaults();
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator OnlineClientSync_MirrorsCarColorsAndHatsInLobbyAndPreservesThemInArena()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                const ushort testGamePort = 17788;
                const int testDiscoveryPort = 47911;

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                var netType = GetGameType("MotorBrawl.Online.OnlineMultiplayerManager");
                var colorUtilType = GetGameType("MotorBrawl.Online.OnlineCarColorUtility");
                var hatType = GetGameType("MotorBrawl.Cosmetics.CarHatAttachment");
                var pmType = GetGameType("PlayersManager");

                var net = netType.GetMethod("EnsureInstance", AllFlags).Invoke(null, null) as Component;
                bool hosted = (bool)netType.GetMethod("StartHost", AllFlags).Invoke(net, new object[] { "Color Sync Room", testGamePort, (int?)testDiscoveryPort });
                Assert.IsTrue(hosted);

                // Simulate a remote client assigned to slot 1 with explicit ColorIndex=7 (Red) and Hat=VikingHelmet
                OnlineLobbyState lobby = (OnlineLobbyState)netType.GetProperty("LobbyState", AllFlags).GetValue(net);
                lobby.AssignClient(999, "Player 2", HatId.VikingHelmet, 7);
                netType.GetMethod("SetLocalColor", AllFlags).Invoke(net, new object[] { 6 }); // Pink for Host P1
                netType.GetMethod("SetLocalHat", AllFlags).Invoke(net, new object[] { HatId.TrafficCone });
                yield return null;

                // Lobby cars must mirror BOTH synced car colors AND 3D hats for Host and remote Client
                var pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                Transform p0 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 0 });
                Transform p1 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 1 });

                Assert.AreEqual(6, (int)colorUtilType.GetMethod("ResolveCarColorIndex", AllFlags).Invoke(null, new object[] { p0 }),
                    "Host lobby car P1 should mirror synced ColorIndex 6.");
                Assert.AreEqual(7, (int)colorUtilType.GetMethod("ResolveCarColorIndex", AllFlags).Invoke(null, new object[] { p1 }),
                    "Client lobby car P2 should mirror synced ColorIndex 7.");
                Assert.AreEqual(HatId.TrafficCone, (HatId)hatType.GetProperty("CurrentHat", AllFlags).GetValue(p0.GetComponent(hatType)),
                    "Host lobby car P1 should mirror synced TrafficCone hat.");
                Assert.AreEqual(HatId.VikingHelmet, (HatId)hatType.GetProperty("CurrentHat", AllFlags).GetValue(p1.GetComponent(hatType)),
                    "Client lobby car P2 should mirror synced VikingHelmet hat.");

                // Apply arena load and verify CosmeticProgressionTracker does NOT overwrite online Client's hat with local PlayerPrefs!
                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;

                pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                p1 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 1 });
                Assert.AreEqual(HatId.VikingHelmet, (HatId)hatType.GetProperty("CurrentHat", AllFlags).GetValue(p1.GetComponent(hatType)),
                    "Arena load must preserve online Client P2's synced VikingHelmet hat instead of overwriting with local PlayerPrefs.");
                Assert.AreEqual(7, (int)colorUtilType.GetMethod("ResolveCarColorIndex", AllFlags).Invoke(null, new object[] { p1 }),
                    "Arena load must preserve online Client P2's synced ColorIndex 7.");
            }
            finally
            {
                Time.timeScale = 1f;
                GameModeConfig.ResetToDefaults();
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F041_OnlineMatch_PostMatchReturnToLobbyStaysConnectedAutoOpensRoom_AndClientExtrapolationGlidesSmoothly()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                const ushort testGamePort = 17799;
                const int testDiscoveryPort = 47922;

                var netType = GetGameType("MotorBrawl.Online.OnlineMultiplayerManager");
                var uiType = GetGameType("MotorBrawl.Online.OnlineMenuUI");
                var syncType = GetGameType("MotorBrawl.Online.OnlineMatchSync");
                var rmType = GetGameType("RoundManager");
                var finishType = GetGameType("FinishRoundMenu");
                var pmType = GetGameType("PlayersManager");

                // 1. Host a room in Lobby and verify 60 Hz TickRate + 60 Hz OnlineMatchSync interval
                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                var net = netType.GetMethod("EnsureInstance", AllFlags).Invoke(null, null) as Component;
                bool hosted = (bool)netType.GetMethod("StartHost", AllFlags).Invoke(net, new object[] { "Continuity Room", testGamePort, (int?)testDiscoveryPort });
                Assert.IsTrue(hosted);

                object nm = netType.GetField("_networkManager", AllFlags).GetValue(net);
                Assert.IsNotNull(nm);
                object netCfg = nm.GetType().GetField("NetworkConfig", AllFlags).GetValue(nm);
                uint tickRate = (uint)netCfg.GetType().GetField("TickRate", AllFlags).GetValue(netCfg);
                Assert.GreaterOrEqual(tickRate, 60u, "F-041: Netcode TickRate must be >= 60 Hz for responsive clients.");

                // 2. Launch Match 1 via HostStartMatch -> wait for Arena load
                netType.GetMethod("HostStartMatch", AllFlags).Invoke(net, null);
                float deadline = Time.realtimeSinceStartup + 4f;
                while (Time.realtimeSinceStartup < deadline && !SceneManager.GetActiveScene().name.Contains("ProceduralMap"))
                    yield return null;
                Assert.IsTrue(SceneManager.GetActiveScene().name.Contains("ProceduralMap"), "HostStartMatch must load Arena.");
                yield return null;
                yield return null;

                // 3. Verify velocity extrapolation & kinematic RigidbodyInterpolation.None on OnlineMatchSync!
                GameObject testSyncObj = new GameObject("F041_ClientSmoothSync");
                Component testSync = testSyncObj.AddComponent(syncType);
                yield return null;

                var snap = new OnlineWorldSnapshot { Tick = 10, CameraTargetPos = new Vector3(0f, 1f, 20f), CameraTargetRot = Quaternion.identity };
                snap.Cars[0] = new OnlineCarState { Position = new Vector3(0f, 0.6f, 20f), Rotation = Quaternion.identity, Velocity = new Vector3(0f, 0f, 20f), Lives = 3, Active = true, ModifierType = 9, HatId = 0, ColorIndex = 0 };
                snap.Cars[1] = new OnlineCarState { Position = new Vector3(3f, 0.6f, 20f), Rotation = Quaternion.identity, Velocity = Vector3.zero, Lives = 3, Active = true, ModifierType = 9, HatId = 0, ColorIndex = 1 };
                snap.Cars[2] = new OnlineCarState { Position = new Vector3(-3f, 0.6f, 20f), Rotation = Quaternion.identity, Velocity = Vector3.zero, Lives = 3, Active = true, ModifierType = 9, HatId = 0, ColorIndex = 2 };
                snap.Cars[3] = new OnlineCarState { Position = new Vector3(6f, 0.6f, 20f), Rotation = Quaternion.identity, Velocity = Vector3.zero, Lives = 3, Active = true, ModifierType = 9, HatId = 0, ColorIndex = 3 };

                var pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                Transform p0 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 0 });
                p0.position = new Vector3(0f, 0.6f, 20f);

                syncType.GetMethod("HandleWorldSnapshot", AllFlags).Invoke(testSync, new object[] { snap });
                // Simulate 50ms elapsed between snapshots -> car moving at 20 m/s should extrapolate smoothly ahead (+1.0m target)!
                syncType.GetField("_snapshotReceivedTime", AllFlags).SetValue(testSync, Time.unscaledTime - 0.05f);
                syncType.GetMethod("InterpolateClientWorld", AllFlags).Invoke(testSync, new object[] { 0.05f });

                Assert.Greater(p0.position.z, 20.35f,
                    $"F-041: Client interpolation must extrapolate along velocity between snapshots instead of stalling (got z={p0.position.z:F2}).");
                Rigidbody p0Rb = p0.GetComponent<Rigidbody>();
                Assert.AreEqual(RigidbodyInterpolation.None, p0Rb.interpolation,
                    "F-041: Kinematic Client cars must disable RigidbodyInterpolation so PhysX never causes rubber-band jitter.");
                UnityEngine.Object.Destroy(testSyncObj);
                yield return null;

                // 4. Finish Match 1 and click FinishRoundMenu.ResetGame() -> MUST return to Lobby STAYING CONNECTED & auto-open Room!
                Component rm = UnityEngine.Object.FindObjectOfType(rmType, true) as Component;
                rmType.GetMethod("FinishRoundWithWinner", AllFlags).Invoke(rm, new object[] { 0, "PLAYER 1 WINS!" });
                yield return null;

                Component finishMenu = UnityEngine.Object.FindObjectOfType(finishType, true) as Component;
                Assert.IsNotNull(finishMenu);
                finishType.GetMethod("ResetGame", AllFlags).Invoke(finishMenu, null);

                deadline = Time.realtimeSinceStartup + 4f;
                while (Time.realtimeSinceStartup < deadline && !SceneManager.GetActiveScene().name.Contains("Building Scene"))
                    yield return null;
                Assert.IsTrue(SceneManager.GetActiveScene().name.Contains("Building Scene"),
                    "F-041: Online post-match ResetGame must return Host & Clients to Current Building Scene.");
                yield return null;
                yield return null;

                Assert.IsTrue((bool)netType.GetProperty("IsOnlineSessionActive", AllFlags).GetValue(net),
                    "F-041: Online session must stay connected when returning to Lobby after a match.");
                Assert.IsFalse((bool)netType.GetProperty("MatchInProgress", AllFlags).GetValue(net),
                    "F-041: MatchInProgress must reset to false upon returning to Lobby.");

                Component lobbyUi = UnityEngine.Object.FindObjectOfType(uiType, true) as Component;
                Assert.IsNotNull(lobbyUi);
                Assert.IsTrue((bool)uiType.GetProperty("IsModalOpen", AllFlags).GetValue(lobbyUi),
                    "F-041: Connected Online Room modal must auto-open when returning to Lobby after a match.");

                // 5. Launch Match 2 continuously on the same connected room -> must enter Arena again cleanly!
                netType.GetMethod("HostStartMatch", AllFlags).Invoke(net, null);
                deadline = Time.realtimeSinceStartup + 4f;
                while (Time.realtimeSinceStartup < deadline && !SceneManager.GetActiveScene().name.Contains("ProceduralMap"))
                    yield return null;
                Assert.IsTrue(SceneManager.GetActiveScene().name.Contains("ProceduralMap"),
                    "F-041: Host must be able to seamlessly start Match 2 from the connected Lobby without reconnecting.");
                Assert.IsTrue((bool)netType.GetProperty("IsOnlineSessionActive", AllFlags).GetValue(net));
                Assert.IsTrue((bool)netType.GetProperty("MatchInProgress", AllFlags).GetValue(net));
            }
            finally
            {
                Time.timeScale = 1f;
                GameModeConfig.ResetToDefaults();
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F042_RoadModeAndDerbyMode_ReplicateExactTilesObstaclesBoxesPickupsAndChaosEvents()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                var syncType = GetGameType("MotorBrawl.Online.OnlineMatchSync");
                var genType = GetGameType("GenerateNewTile");
                var boxType = GetGameType("BoxModifierScript");
                var derbyType = GetGameType("MotorBrawl.Derby.DerbyArenaManager");
                var pmType = GetGameType("PlayersManager");

                // --- PART 1: Road Mode deterministic obstacle/box seeding + Road box pickup sync ---
                GameModeConfig.CurrentMode = MatchMode.Deathmatch;
                GameModeConfig.CurrentMapType = ArenaMapType.Road;

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;
                var pmRoad = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                pmType.GetField("numOfPlayers", AllFlags).SetValue(pmRoad, 4);

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;

                Component gen = UnityEngine.Object.FindObjectOfType(genType, true) as Component;
                Assert.IsNotNull(gen);

                // Spawn the exact same Road tile & seed twice at two positions (Host vs simulated Client) ->
                // every spawned obstacle & item box must match 100% deterministically!
                var pktA = new OnlineTileSpawnPacket
                {
                    SequenceIndex = 501,
                    PrefabName = "Obstacle_Straight_1",
                    Position = new Vector3(0f, 0f, 240f),
                    Rotation = Quaternion.identity,
                    ObstacleSeed = 77742
                };
                var pktB = new OnlineTileSpawnPacket
                {
                    SequenceIndex = 502,
                    PrefabName = "Obstacle_Straight_1",
                    Position = new Vector3(120f, 0f, 240f),
                    Rotation = Quaternion.identity,
                    ObstacleSeed = 77742
                };
                Assert.IsTrue((bool)genType.GetMethod("SpawnExactTileFromHost", AllFlags).Invoke(gen, new object[] { pktA }));
                Transform tileA = gen.transform.GetChild(gen.transform.childCount - 1);
                Assert.IsTrue((bool)genType.GetMethod("SpawnExactTileFromHost", AllFlags).Invoke(gen, new object[] { pktB }));
                Transform tileB = gen.transform.GetChild(gen.transform.childCount - 1);
                yield return null;

                var odType = GetGameType("ObstacleData");
                Component[] obsA = tileA.GetComponentsInChildren(odType, true);
                Component[] obsB = tileB.GetComponentsInChildren(odType, true);
                Assert.AreEqual(obsA.Length, obsB.Length, "F-042: Same ObstacleSeed must spawn identical ObstacleData count on Host and Client.");
                Assert.Greater(obsA.Length, 0, "Tile should spawn obstacles deterministically.");
                for (int i = 0; i < obsA.Length; i++)
                {
                    Assert.AreEqual(obsA[i].gameObject.name, obsB[i].gameObject.name,
                        $"F-042: Obstacle #{i} prefab must match identically on Host and Client.");
                    Assert.AreEqual(obsA[i].transform.childCount, obsB[i].transform.childCount,
                        $"F-042: Obstacle #{i} spawned instances must match identically.");
                }

                // Verify RemoveRoadBoxAtPos packet marks the matching Road Mode item box consumed!
                GameObject syncObj = new GameObject("F042_RoadSync");
                Component sync = syncObj.AddComponent(syncType);
                yield return null;
                Component[] roadBoxes = UnityEngine.Object.FindObjectsOfType(boxType, false) as Component[];
                if (roadBoxes != null && roadBoxes.Length > 0)
                {
                    Component targetBox = roadBoxes[0];
                    var rmRoadBoxPkt = OnlineWorldObjectPacket.Deserialize(new OnlineWorldObjectPacket
                    {
                        Action = OnlineWorldObjectAction.RemoveRoadBoxAtPos,
                        Position = targetBox.transform.position,
                        Rotation = Quaternion.identity
                    }.Serialize());
                    syncType.GetMethod("ApplyWorldObjectPacket", AllFlags).Invoke(sync, new object[] { rmRoadBoxPkt });
                    Assert.IsTrue((bool)boxType.GetProperty("IsConsumed", AllFlags).GetValue(targetBox),
                        "F-042: RemoveRoadBoxAtPos must consume matching Road Mode box on Client.");
                }
                UnityEngine.Object.Destroy(syncObj);

                // --- PART 2: Derby Mode authoritative boxes, obstacles, removals & Chaos Events ---
                foreach (var oldPm in GameObject.FindGameObjectsWithTag("PlayersManager"))
                    if (oldPm != null) UnityEngine.Object.Destroy(oldPm);
                yield return null;

                GameModeConfig.CurrentMode = MatchMode.Deathmatch;
                GameModeConfig.CurrentMapType = ArenaMapType.DerbyArena;

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;
                var pmDerby = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                pmType.GetField("numOfPlayers", AllFlags).SetValue(pmDerby, 4);

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;

                Component derby = UnityEngine.Object.FindObjectOfType(derbyType, true) as Component;
                Assert.IsNotNull(derby);
                MethodInfo applyWo = derbyType.GetMethod("ApplyNetworkWorldObject", AllFlags);
                Assert.IsNotNull(applyWo);

                int boxesBefore = (int)derbyType.GetProperty("SpawnedBoxesCount", AllFlags).GetValue(derby);
                Vector3 exactBoxPos = new Vector3(11.5f, 1.35f, -9.25f);
                var spawnBoxPkt = OnlineWorldObjectPacket.Deserialize(new OnlineWorldObjectPacket
                {
                    Action = OnlineWorldObjectAction.SpawnDerbyBox,
                    NetId = 9001,
                    Position = exactBoxPos,
                    Rotation = Quaternion.identity
                }.Serialize());
                applyWo.Invoke(derby, new object[] { spawnBoxPkt });
                // Duplicate NetId must be ignored
                applyWo.Invoke(derby, new object[] { spawnBoxPkt });
                Assert.AreEqual(boxesBefore + 1, (int)derbyType.GetProperty("SpawnedBoxesCount", AllFlags).GetValue(derby),
                    "F-042: SpawnDerbyBox must spawn exactly once per NetId.");

                var netBoxesDict = derbyType.GetField("_netBoxes", AllFlags).GetValue(derby) as System.Collections.IDictionary;
                GameObject mirroredBox = netBoxesDict[9001] as GameObject;
                Assert.IsNotNull(mirroredBox);
                Assert.AreEqual(exactBoxPos.x, mirroredBox.transform.position.x, 0.05f, "Mirrored Derby box X must match Host exactly.");
                Assert.AreEqual(exactBoxPos.z, mirroredBox.transform.position.z, 0.05f, "Mirrored Derby box Z must match Host exactly.");

                // Replicate Derby Obstacle (Jump Pad subtype 2) & Derby Chaos Event (TurboOverdrive)
                int obsBefore = (int)derbyType.GetProperty("SpawnedObstaclesCount", AllFlags).GetValue(derby);
                Vector3 exactObsPos = new Vector3(-8.2f, 0.06f, 12.4f);
                var spawnObsPkt = OnlineWorldObjectPacket.Deserialize(new OnlineWorldObjectPacket
                {
                    Action = OnlineWorldObjectAction.SpawnDerbyObstacle,
                    NetId = 9002,
                    SubType = 2,
                    Position = exactObsPos,
                    Rotation = Quaternion.identity
                }.Serialize());
                applyWo.Invoke(derby, new object[] { spawnObsPkt });
                Assert.AreEqual(obsBefore + 1, (int)derbyType.GetProperty("SpawnedObstaclesCount", AllFlags).GetValue(derby));

                var chaosPkt = OnlineWorldObjectPacket.Deserialize(new OnlineWorldObjectPacket
                {
                    Action = OnlineWorldObjectAction.DerbyChaosEvent,
                    SubType = (byte)DerbyChaosEventType.TurboOverdrive,
                    ExtraFloat = 54f
                }.Serialize());
                applyWo.Invoke(derby, new object[] { chaosPkt });
                Assert.IsTrue((bool)derbyType.GetProperty("IsTurboOverdriveActive", AllFlags).GetValue(derby),
                    "F-042: DerbyChaosEvent packet must mirror TurboOverdrive on Client.");

                // Remove box & obstacle cleanly via Host removal packets
                applyWo.Invoke(derby, new object[] { new OnlineWorldObjectPacket { Action = OnlineWorldObjectAction.RemoveDerbyBox, NetId = 9001 } });
                applyWo.Invoke(derby, new object[] { new OnlineWorldObjectPacket { Action = OnlineWorldObjectAction.RemoveDerbyObstacle, NetId = 9002 } });
                yield return null;
                Assert.IsFalse(netBoxesDict.Contains(9001), "F-042: RemoveDerbyBox must remove mirrored box from Client.");
                var netObsDict = derbyType.GetField("_netObstacles", AllFlags).GetValue(derby) as System.Collections.IDictionary;
                Assert.IsFalse(netObsDict.Contains(9002), "F-042: RemoveDerbyObstacle must remove mirrored obstacle from Client.");
            }
            finally
            {
                Time.timeScale = 1f;
                GameModeConfig.ResetToDefaults();
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F043_HotPotatoBombAndAllItemsSyncOnline_AndHostPauseReturnToLobbyKeepsRoomConnected()
        {
            var unexpectedErrors = new List<string>();
            Application.LogCallback logHandler = (condition, stackTrace, type) =>
            {
                if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
                if (condition.Contains("ParsecStreamFull") || condition.Contains("DllNotFoundException: parsec")) return;
                unexpectedErrors.Add($"[{type}] {condition}\n{stackTrace}");
            };

            LogAssert.ignoreFailingMessages = true;
            Application.logMessageReceived += logHandler;
            try
            {
                const ushort testGamePort = 17811;
                const int testDiscoveryPort = 47933;

                var netType = GetGameType("MotorBrawl.Online.OnlineMultiplayerManager");
                var uiType = GetGameType("MotorBrawl.Online.OnlineMenuUI");
                var syncType = GetGameType("MotorBrawl.Online.OnlineMatchSync");
                var bombModType = GetGameType("MotorBrawl.Modifiers.HotPotatoBombModifier");
                var paintCoatType = GetGameType("MotorBrawl.Modifiers.CarPaintCoatEffect");
                var inGameMenuType = GetGameType("InGameMenu");
                var pmType = GetGameType("PlayersManager");

                GameModeConfig.CurrentMode = MatchMode.Deathmatch;
                GameModeConfig.CurrentMapType = ArenaMapType.DerbyArena;

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                var net = netType.GetMethod("EnsureInstance", AllFlags).Invoke(null, null) as Component;
                Assert.IsTrue((bool)netType.GetMethod("StartHost", AllFlags).Invoke(net, new object[] { "Pause & Items Room", testGamePort, (int?)testDiscoveryPort }));

                netType.GetMethod("HostStartMatch", AllFlags).Invoke(net, null);
                float deadline = Time.realtimeSinceStartup + 4f;
                while (Time.realtimeSinceStartup < deadline && !SceneManager.GetActiveScene().name.Contains("ProceduralMap"))
                    yield return null;
                Assert.IsTrue(SceneManager.GetActiveScene().name.Contains("ProceduralMap"));
                yield return null;
                yield return null;

                var pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                Transform p0 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 0 });
                Transform p1 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 1 });

                Component sync = UnityEngine.Object.FindObjectOfType(syncType, true) as Component;
                Assert.IsNotNull(sync, "OnlineMatchSync must exist during online match.");

                // 1. Hot Potato Bomb item activates on Host -> snapshot streams HotPotatoActive=true + HolderId=0 -> Client mirror attaches 3D bomb!
                Component hpBomb = p0.GetComponent(bombModType) ?? p0.gameObject.AddComponent(bombModType);
                bombModType.GetMethod("Activate", AllFlags).Invoke(hpBomb, new object[] { 9.0f });
                OnlineWorldSnapshot hostSnap = (OnlineWorldSnapshot)syncType.GetMethod("BuildCurrentHostSnapshot", AllFlags).Invoke(sync, null);
                Assert.IsTrue(hostSnap.HotPotatoActive, "F-043: Host snapshot must stream HotPotatoActive=true when Hot Potato Bomb item is active.");
                Assert.AreEqual(0, hostSnap.BombHolderId);

                // Clear Host local active list before simulating Client mirror on same scene
                bombModType.GetMethod("ClearAllActiveBombs", AllFlags).Invoke(null, null);

                // Feed serialized snapshot as Client -> mirror visual mounts onto P0, then transfers to P1, then detonates cleanly!
                OnlineWorldSnapshot wire0 = OnlineWorldSnapshot.Deserialize(hostSnap.Serialize());
                syncType.GetMethod("HandleWorldSnapshot", AllFlags).Invoke(sync, new object[] { wire0 });
                Assert.IsTrue((bool)bombModType.GetProperty("IsClientMirrorActive", AllFlags).GetValue(null),
                    "F-043: Client mirror bomb must activate from Host snapshot.");
                Assert.AreEqual(0, (int)bombModType.GetProperty("ClientMirrorHolderId", AllFlags).GetValue(null));

                hostSnap.Tick++;
                hostSnap.BombHolderId = 1;
                hostSnap.BombTimeRemaining = 4.5f;
                syncType.GetMethod("HandleWorldSnapshot", AllFlags).Invoke(sync, new object[] { OnlineWorldSnapshot.Deserialize(hostSnap.Serialize()) });
                Assert.AreEqual(1, (int)bombModType.GetProperty("ClientMirrorHolderId", AllFlags).GetValue(null),
                    "F-043: Client mirror bomb must transfer cleanly when BombHolderId changes to P2.");

                MethodInfo handleItemEv = syncType.GetMethod("HandleItemEvent", AllFlags);
                handleItemEv.Invoke(sync, new object[]
                {
                    OnlineItemEventPacket.Deserialize(new OnlineItemEventPacket
                    {
                        EventType = OnlineItemEventType.HotPotatoBombDetonate,
                        CasterSlot = 1,
                        Origin = p1.position
                    }.Serialize())
                });
                Assert.IsFalse((bool)bombModType.GetProperty("IsClientMirrorActive", AllFlags).GetValue(null),
                    "F-043: HotPotatoBombDetonate event must clear Client mirror bomb after explosion.");

                // 2. Verify all remaining modifier item events mirror cleanly without errors on Clients!
                OnlineItemEventType[] allEvents =
                {
                    OnlineItemEventType.Plunger,
                    OnlineItemEventType.Spatula,
                    OnlineItemEventType.OilGun,
                    OnlineItemEventType.PaintGun,
                    OnlineItemEventType.PaintCoatCar,
                    OnlineItemEventType.SaltoBombaBlast,
                    OnlineItemEventType.Boost,
                    OnlineItemEventType.Shockwave,
                    OnlineItemEventType.GravityChaos
                };
                foreach (OnlineItemEventType evType in allEvents)
                {
                    var pkt = OnlineItemEventPacket.Deserialize(new OnlineItemEventPacket
                    {
                        EventType = evType,
                        CasterSlot = 0,
                        Origin = Vector3.forward,
                        Seed = 1
                    }.Serialize());
                    handleItemEv.Invoke(sync, new object[] { pkt });
                }
                yield return null;
                Assert.IsNotNull(p0.GetComponent(paintCoatType), "F-043: PaintCoatCar event must apply CarPaintCoatEffect onto Client car.");

                // 3. Simulate Host pausing (Time.timeScale = 0) and clicking Pause -> Return to Lobby (InGameMenu.ReplayButton)!
                Component pauseMenu = UnityEngine.Object.FindObjectOfType(inGameMenuType, true) as Component;
                Assert.IsNotNull(pauseMenu, "InGameMenu must exist in Arena.");
                Time.timeScale = 0f;
                inGameMenuType.GetMethod("ReplayButton", AllFlags).Invoke(pauseMenu, null);

                deadline = Time.realtimeSinceStartup + 4f;
                while (Time.realtimeSinceStartup < deadline && !SceneManager.GetActiveScene().name.Contains("Building Scene"))
                    yield return null;
                Assert.IsTrue(SceneManager.GetActiveScene().name.Contains("Building Scene"),
                    "F-043: Host Pause -> Return to Lobby must return cleanly to Current Building Scene.");
                yield return null;
                yield return null;

                Assert.AreEqual(1f, Time.timeScale, 0.01f, "F-043: Time.timeScale must restore to 1.0 after Pause -> Return to Lobby.");
                Assert.IsTrue((bool)netType.GetProperty("IsOnlineSessionActive", AllFlags).GetValue(net),
                    "F-043: Online session must stay connected when Host returns to Lobby from Pause Menu.");
                Assert.IsFalse((bool)netType.GetProperty("MatchInProgress", AllFlags).GetValue(net));

                Component lobbyUi = UnityEngine.Object.FindObjectOfType(uiType, true) as Component;
                Assert.IsNotNull(lobbyUi);
                Assert.IsTrue((bool)uiType.GetProperty("IsModalOpen", AllFlags).GetValue(lobbyUi),
                    "F-043: Connected Online Room modal must auto-open when Host returns to Lobby from Pause Menu.");

                Assert.IsEmpty(unexpectedErrors, "Unexpected errors in F-043 online test:\n" + string.Join("\n---\n", unexpectedErrors));
            }
            finally
            {
                Application.logMessageReceived -= logHandler;
                Time.timeScale = 1f;
                GameModeConfig.ResetToDefaults();
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F044_RoadModeStartBoost_SyncsCountdownHeatGaugeAndLaunchResultFromHostToClient()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                GameModeConfig.CurrentMode = MatchMode.Deathmatch;
                GameModeConfig.CurrentMapType = ArenaMapType.Road;

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                var pmType = GetGameType("PlayersManager");
                var pvType = GetGameType("PlayerVehicleScript");
                var iaType = GetGameType("IA");
                var inputsType = GetGameType("PlayerInputs");
                var syncType = GetGameType("MotorBrawl.Online.OnlineMatchSync");
                var feedbackType = GetGameType("MotorBrawl.Player.RoadStartBoostFeedback");

                var pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                pmType.GetField("numOfPlayers", AllFlags).SetValue(pm, 4);

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;

                var tutType = GetGameType("TutorialWindow");
                var tut = UnityEngine.Object.FindObjectOfType(tutType, true) as Component;
                if (tut != null) tutType.GetMethod("DismissNow", AllFlags).Invoke(tut, null);
                Time.timeScale = 1f;

                Transform p1 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 1 });
                Component pv1 = p1.GetComponent(pvType);
                Component ia1 = p1.GetComponent(iaType);
                Component inp1 = p1.GetComponent(inputsType);

                // Configure P2 as a remote human online client car on Host (iaEnabled=false, parsecEnabled=true)
                pvType.GetField("iaEnabled", AllFlags).SetValue(pv1, false);
                iaType.GetField("parsecEnabled", AllFlags).SetValue(ia1, true);
                pvType.GetField("raceStarted", AllFlags).SetValue(pv1, false);
                pvType.GetField("timerStartRace", AllFlags).SetValue(pv1, 2.5f);
                pvType.GetField("touchingGround", AllFlags).SetValue(pv1, true);

                // Remote client holds gas (parsecP.forward = true) -> Host steps StartBoost into SweetSpot (~0.75)
                var parsecField = inputsType.GetField("parsecP", AllFlags);
                object parsecStruct = parsecField.GetValue(inp1);
                parsecStruct.GetType().GetField("forward", AllFlags).SetValue(parsecStruct, true);
                parsecField.SetValue(inp1, parsecStruct);

                var startBoostProp = pvType.GetField("StartBoost", AllFlags).GetValue(pv1) as StartBoostEngine;
                startBoostProp.Reset();
                startBoostProp.Step(true, 1.65f); // 1.65 * 0.46 = 0.759 -> SweetSpot!
                Assert.AreEqual(StartBoostZone.SweetSpot, startBoostProp.CurrentZone);

                // Host builds snapshot -> packs StartBoostState for P2 -> round-trip over binary wire -> Client mirrors live gauge!
                GameObject syncObj = new GameObject("F044_RoadStartBoostSync");
                Component sync = syncObj.AddComponent(syncType);
                yield return null;

                OnlineWorldSnapshot hostSnap = (OnlineWorldSnapshot)syncType.GetMethod("BuildCurrentHostSnapshot", AllFlags).Invoke(sync, null);
                Assert.Greater(hostSnap.Cars[1].StartBoostState, (byte)102,
                    "F-044: Host snapshot must pack active revving StartBoostState for Road Mode countdown.");

                OnlineWorldSnapshot wireSnap = OnlineWorldSnapshot.Deserialize(hostSnap.Serialize());
                syncType.GetMethod("HandleWorldSnapshot", AllFlags).Invoke(sync, new object[] { wireSnap });

                Component fb1 = p1.GetComponent(feedbackType);
                Assert.IsNotNull(fb1, "F-044: Client mirror must attach RoadStartBoostFeedback onto revving car.");
                Assert.IsTrue((bool)feedbackType.GetProperty("IsGaugeVisible", AllFlags).GetValue(fb1),
                    "F-044: Client must display RoadStartBoostGauge during Road Mode countdown.");
                Assert.AreEqual("TURBO READY!", (string)feedbackType.GetProperty("DisplayedStatus", AllFlags).GetValue(fb1),
                    "F-044: Client gauge must reflect Host's SweetSpot status ('TURBO READY!').");

                // Broadcast StartBoostLaunch event -> Client displays PERFECT TURBO!! launch banner cleanly!
                var launchPkt = OnlineItemEventPacket.Deserialize(new OnlineItemEventPacket
                {
                    EventType = OnlineItemEventType.StartBoostLaunch,
                    CasterSlot = 1,
                    Origin = p1.position,
                    Seed = (int)StartBoostResult.BigTurbo
                }.Serialize());
                syncType.GetMethod("HandleItemEvent", AllFlags).Invoke(sync, new object[] { launchPkt });

                Assert.IsTrue((bool)feedbackType.GetProperty("IsShowingLaunchToast", AllFlags).GetValue(fb1),
                    "F-044: StartBoostLaunch event must display the launch toast on Clients.");
                Assert.AreEqual("PERFECT TURBO!!", (string)feedbackType.GetProperty("DisplayedStatus", AllFlags).GetValue(fb1));

                // Verify Host's FixedUpdate launch guard fires ONCE for parsecEnabled remote cars (never stuck re-launching!)
                pvType.GetField("timerStartRace", AllFlags).SetValue(pv1, 0f);
                yield return new WaitForFixedUpdate();
                Assert.IsTrue((bool)pvType.GetField("raceStarted", AllFlags).GetValue(pv1),
                    "F-044: Remote client car must transition cleanly to raceStarted=true on GO.");
                Rigidbody rb1 = p1.GetComponent<Rigidbody>();
                rb1.velocity = new Vector3(0f, 0f, 3f);
                yield return new WaitForFixedUpdate();
                Assert.Less(rb1.velocity.z, 15f,
                    "F-044: Remote client car must NOT re-trigger BigTurbo (+22 m/s) on every FixedUpdate after GO!");

                UnityEngine.Object.Destroy(syncObj);
            }
            finally
            {
                Time.timeScale = 1f;
                GameModeConfig.ResetToDefaults();
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F051_OnlineRaceMode_SyncsLobbyModeBoxesPickupsRespawnLapHudKoAndVictoryHeadline()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                GameModeConfig.ResetToDefaults();
                GameModeConfig.CurrentMode = MatchMode.RaceMode;
                GameModeConfig.AiPlayerCount = 1;

                // 1. Verify LAN discovery beacon preserves MatchMode.RaceMode
                byte[] beacon = LanDiscoveryProtocol.EncodeBeacon("race-srv", "Grand Prix Online", 7791, MatchMode.RaceMode, 1, 4, false);
                Assert.IsTrue(LanDiscoveryProtocol.TryDecodeBeacon(beacon, beacon.Length, "127.0.0.1", DateTime.UtcNow.Ticks, out var decodedBeacon));
                Assert.AreEqual(MatchMode.RaceMode, decodedBeacon.Mode, "LAN beacon must advertise MatchMode.RaceMode.");

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                var mgrType = GetGameType("MotorBrawl.Online.OnlineMultiplayerManager");
                var net = mgrType.GetMethod("EnsureInstance", AllFlags).Invoke(null, null) as Component;
                Assert.IsNotNull(net);

                bool hosted = (bool)mgrType.GetMethod("StartHost", AllFlags)
                    .Invoke(net, new object[] { "Race Online Test", (ushort)7791, (int?)47991 });
                Assert.IsTrue(hosted, "Host should start Race Mode room cleanly.");

                var pmType = GetGameType("PlayersManager");
                var pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
                var pmComp = pmObj.GetComponent(pmType);
                pmType.GetField("numOfPlayers", AllFlags).SetValue(pmComp, 2);

                mgrType.GetProperty("MatchInProgress", AllFlags).SetValue(net, true);
                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();

                var raceMgrType = GetGameType("MotorBrawl.Race.RaceCircuitManager");
                var raceMgr = UnityEngine.Object.FindObjectOfType(raceMgrType) as Component;
                Assert.IsNotNull(raceMgr, "RaceCircuitManager must spawn for Online Race Mode.");

                // 2. Verify F-060: 3-2-1 hold-gas start boost works in Online Race Mode end-to-end (Client input -> Host StartBoost -> Snapshot)!
                var pmComp2 = GameObject.FindGameObjectWithTag("PlayersManager").GetComponent(pmType);
                Transform car1 = pmType.GetMethod("GetPlayer", AllFlags).Invoke(pmComp2, new object[] { 1 }) as Transform;
                Assert.IsNotNull(car1);
                var pvType = GetGameType("PlayerVehicleScript");
                var pv1 = car1.GetComponent(pvType);
                Assert.IsNotNull(pv1);
                pvType.GetField("iaEnabled", AllFlags).SetValue(pv1, false);
                pvType.GetField("raceStarted", AllFlags).SetValue(pv1, false);
                pvType.GetField("timerStartRace", AllFlags).SetValue(pv1, 2.5f);
                pvType.GetField("touchingGround", AllFlags).SetValue(pv1, true);

                var syncTypePre = GetGameType("MotorBrawl.Online.OnlineMatchSync");
                var syncPre = UnityEngine.Object.FindObjectOfType(syncTypePre) as Component;
                Assert.IsNotNull(syncPre);

                // Feed remote Client (slot 1) holding gas via real HandleRemoteInput packet!
                var gasPkt = new OnlineInputPacket
                {
                    SlotIndex = 1,
                    ButtonsMask = OnlineInputPacket.PackButtons(true, false, false, false, false),
                    ShootDir = 0,
                    Sequence = 1
                };
                syncTypePre.GetMethod("HandleRemoteInput", AllFlags).Invoke(syncPre, new object[] { gasPkt });

                for (int step = 0; step < 12; step++)
                    yield return new WaitForFixedUpdate();

                bool raceBoostActive = (bool)pvType.GetProperty("IsStartBoostCountdownActive", AllFlags).GetValue(pv1);
                var sbObj = pvType.GetField("StartBoost", AllFlags).GetValue(pv1) as StartBoostEngine;
                Assert.IsTrue(raceBoostActive, "F-060: Race Mode must enable 3-2-1 start boost during countdown.");
                Assert.Greater(sbObj.Heat, 0.05f, "F-060: Holding gas during Race Mode 3-2-1 countdown must heat the engine.");

                var boostSnap = syncTypePre.GetMethod("BuildCurrentHostSnapshot", AllFlags).Invoke(syncPre, null) as OnlineWorldSnapshot;
                OnlineCarState.UnpackStartBoost(boostSnap.Cars[1].StartBoostState, out bool snapActive, out float snapHeat, out bool snapRev);
                Assert.IsTrue(snapActive, "F-060: Host snapshot must pack active Race Mode 3-2-1 start boost state for Clients.");
                Assert.Greater(snapHeat, 0.05f, "F-060: Host snapshot must pack live engine heat for Clients in Race Mode.");
                Assert.IsTrue(snapRev, "F-060: Host snapshot must pack revving flag for Clients in Race Mode.");

                // 3. Host must record all 12 initial SpawnDerbyBox world objects for late-loading Client replay!
                var hostActiveDict = mgrType.GetField("_hostActiveWorldObjects", AllFlags).GetValue(net) as System.Collections.IDictionary;
                Assert.IsNotNull(hostActiveDict);
                Assert.AreEqual(RaceCircuitEngine.RaceItemBoxCount, hostActiveDict.Count,
                    "Host must record all 12 Race Mode item boxes for online replication.");

                // 3. Picking up a box (which destroys the ObjectRoll root) MUST remove it from Host's active dict
                //    (broadcasting RemoveDerbyBox to Clients!) and wait for the 5.5s respawn timer!
                var stationBoxes = raceMgrType.GetField("_stationBoxes", AllFlags).GetValue(raceMgr) as GameObject[];
                Assert.IsNotNull(stationBoxes);
                Assert.IsNotNull(stationBoxes[0]);
                UnityEngine.Object.Destroy(stationBoxes[0]);
                yield return null;
                yield return null;

                Assert.AreEqual(RaceCircuitEngine.RaceItemBoxCount - 1, hostActiveDict.Count,
                    "Destroyed/picked-up Race box must be broadcast as RemoveDerbyBox and pruned from Host active objects.");
                Assert.IsNull(stationBoxes[0], "Consumed Race box must stay on 5.5s respawn timer instead of respawning next frame.");

                // 4. Verify Client box spawn/removal replication via ApplyNetworkWorldObject
                var syncType = GetGameType("MotorBrawl.Online.OnlineMatchSync");
                var sync = UnityEngine.Object.FindObjectOfType(syncType) as Component;
                Assert.IsNotNull(sync);

                var spawnPkt = new OnlineWorldObjectPacket
                {
                    Action = OnlineWorldObjectAction.SpawnDerbyBox,
                    NetId = 9001,
                    Position = new Vector3(0f, 1.35f, -44f),
                    Rotation = Quaternion.identity
                };
                syncType.GetMethod("ApplyWorldObjectPacket", AllFlags).Invoke(sync, new object[] { spawnPkt });
                var clientNetBoxes = raceMgrType.GetField("_clientNetBoxes", AllFlags).GetValue(raceMgr) as System.Collections.IDictionary;
                Assert.IsTrue(clientNetBoxes.Contains(9001), "Client must spawn mirrored Race box packet.");

                var removePkt = new OnlineWorldObjectPacket
                {
                    Action = OnlineWorldObjectAction.RemoveDerbyBox,
                    NetId = 9001,
                    Position = new Vector3(0f, 1.35f, -44f),
                    Rotation = Quaternion.identity
                };
                syncType.GetMethod("ApplyWorldObjectPacket", AllFlags).Invoke(sync, new object[] { removePkt });
                Assert.IsFalse(clientNetBoxes.Contains(9001), "Client must remove mirrored Race box packet on RemoveDerbyBox.");

                // 5. Verify F-063: Bomb Jump (SaltoBomba) launch aura circle replicates to online Clients, tracks car X/Z, and clears on blast!
                var saltoType = GetGameType("SaltoBomba");
                Component salto1 = car1.GetComponent(saltoType);
                Assert.IsNotNull(salto1, "F-063: Car must have SaltoBomba component.");
                Assert.IsFalse((bool)saltoType.GetProperty("HasActiveAura", AllFlags).GetValue(salto1),
                    "F-063: Aura must not be active before Bomb Jump launch.");

                int packedLaunchSeed = 4000 | (1 << 24); // Derby/Race mode 4.0s duration
                var launchAuraPkt = OnlineItemEventPacket.Deserialize(new OnlineItemEventPacket
                {
                    EventType = OnlineItemEventType.SaltoBombaLaunch,
                    CasterSlot = 1,
                    Origin = car1.position,
                    Seed = packedLaunchSeed
                }.Serialize());
                syncType.GetMethod("HandleItemEvent", AllFlags).Invoke(sync, new object[] { launchAuraPkt });
                yield return null;

                Assert.IsTrue((bool)saltoType.GetProperty("HasActiveAura", AllFlags).GetValue(salto1),
                    "F-063: SaltoBombaLaunch packet must spawn the Bomb Jump ground aura circle on Clients.");
                Transform auraT = saltoType.GetProperty("ActiveAuraTransform", AllFlags).GetValue(salto1) as Transform;
                Assert.IsNotNull(auraT);
                float expectedScale = 2.0f * DerbyArenaEngine.DerbySaltoRadiusMultiplier;
                Assert.AreEqual(expectedScale, auraT.localScale.x, 0.05f,
                    "F-063: Mirrored Bomb Jump aura scale must match Derby/Race explosion radius.");

                // Move car horizontally (simulating mid-air Client snapshot interpolation) -> aura must track X/Z cleanly!
                car1.position += new Vector3(3.5f, 4.0f, -2.25f);
                yield return null;
                Assert.AreEqual(car1.position.x, auraT.position.x, 0.05f, "F-063: Mirrored Bomb Jump aura must follow jumping car X.");
                Assert.AreEqual(car1.position.z, auraT.position.z, 0.05f, "F-063: Mirrored Bomb Jump aura must follow jumping car Z.");
                Assert.AreEqual(0.16f, auraT.position.y, 0.05f, "F-063: Mirrored Bomb Jump aura must stay planted on the ground.");

                // Landing blast packet must clear the mirrored aura circle immediately!
                var blastAuraPkt = OnlineItemEventPacket.Deserialize(new OnlineItemEventPacket
                {
                    EventType = OnlineItemEventType.SaltoBombaBlast,
                    CasterSlot = 1,
                    Origin = car1.position,
                    Seed = 1
                }.Serialize());
                syncType.GetMethod("HandleItemEvent", AllFlags).Invoke(sync, new object[] { blastAuraPkt });
                yield return null;
                Assert.IsFalse((bool)saltoType.GetProperty("HasActiveAura", AllFlags).GetValue(salto1),
                    "F-063: SaltoBombaBlast packet must clear the mirrored Bomb Jump ground aura on Clients.");

                // F-066: Verify ItemRouletteStart spins the item roulette on Clients, survives NONE snapshots mid-spin, and locks on final item!
                var hudMgrType = GetGameType("PlayersHUDManager");
                var hudType = GetGameType("PlayersHUD");
                GameObject hudRoot = GameObject.Find("HUD");
                Assert.IsNotNull(hudRoot);
                Component hudMgr = hudRoot.GetComponentInChildren(hudMgrType);
                Assert.IsNotNull(hudMgr);
                Component p1Hud = hudMgrType.GetMethod("GetPlayerHUD", AllFlags).Invoke(hudMgr, new object[] { 1 }) as Component;
                Assert.IsNotNull(p1Hud);

                int targetModIdx = (int)Enum.Parse(GetGameType("RandomModifierGet+ModifierTypes"), "SHOCKWAVE");
                int packedRollSeed = (targetModIdx & 0xFF) | ((0 & 0xFF) << 8);
                var roulettePkt = OnlineItemEventPacket.Deserialize(new OnlineItemEventPacket
                {
                    EventType = OnlineItemEventType.ItemRouletteStart,
                    CasterSlot = 1,
                    Origin = Vector3.zero,
                    Seed = packedRollSeed
                }.Serialize());
                syncType.GetMethod("HandleItemEvent", AllFlags).Invoke(sync, new object[] { roulettePkt });
                yield return null;

                Assert.IsTrue((bool)hudType.GetProperty("IsRolling", AllFlags).GetValue(p1Hud),
                    "F-066: ItemRouletteStart must begin spinning the item roulette on Clients.");
                var modImg = hudType.GetField("modifier", AllFlags).GetValue(p1Hud) as UnityEngine.UI.Image;
                Assert.IsNotNull(modImg);
                Assert.IsTrue(modImg.gameObject.activeSelf, "F-066: Spinning roulette icon must be visible on Clients.");
                Sprite firstSpinSprite = modImg.sprite;

                // Intermediate NONE snapshot during spin must NOT cancel or hide the roulette animation!
                var midSpinSnap = syncType.GetMethod("BuildCurrentHostSnapshot", AllFlags).Invoke(sync, null) as OnlineWorldSnapshot;
                midSpinSnap.Cars[1].ModifierType = (byte)(int)Enum.Parse(GetGameType("RandomModifierGet+ModifierTypes"), "NONE");
                syncType.GetMethod("HandleWorldSnapshot", AllFlags).Invoke(sync, new object[] { OnlineWorldSnapshot.Deserialize(midSpinSnap.Serialize()) });
                yield return new WaitForSeconds(0.08f);
                Assert.IsTrue((bool)hudType.GetProperty("IsRolling", AllFlags).GetValue(p1Hud),
                    "F-066: NONE snapshots during the spin must NOT prematurely cancel the roulette.");
                Assert.AreNotEqual(firstSpinSprite, modImg.sprite,
                    "F-066: Roulette icon must actively cycle sprites while spinning on Clients.");

                // Authoritative snapshot carrying final rolled item must lock onto that exact item cleanly!
                midSpinSnap.Tick++;
                midSpinSnap.Cars[1].ModifierType = (byte)targetModIdx;
                syncType.GetMethod("HandleWorldSnapshot", AllFlags).Invoke(sync, new object[] { OnlineWorldSnapshot.Deserialize(midSpinSnap.Serialize()) });
                Assert.IsFalse((bool)hudType.GetProperty("IsRolling", AllFlags).GetValue(p1Hud),
                    "F-066: Authoritative final item snapshot must stop spin and lock onto final item.");
                Assert.IsTrue(modImg.gameObject.activeSelf);

                // 6. Verify binary snapshot round-trip syncs Lap 2 progress, Lap 1 KO, lap pop banner, and Race Victory headline!
                var tracker = raceMgrType.GetProperty("ProgressTracker", AllFlags).GetValue(raceMgr) as RaceCircuitEngine.RaceProgressTracker;
                Assert.IsNotNull(tracker);

                // Build Host snapshot with P1 on Lap 2, P2 KO'd on Lap 1, P3 alive on Lap 1, and P4 unused!
                var snap = syncType.GetMethod("BuildCurrentHostSnapshot", AllFlags).Invoke(sync, null) as OnlineWorldSnapshot;
                Assert.IsNotNull(snap);
                snap.CrownRushActive = false;
                snap.Cars[1].Active = false;
                snap.Cars[1].Lives = 0;
                snap.CrownScores[0] = RaceCircuitEngine.EncodeProgress(1, 2, 0.25f, true);
                snap.CrownScores[1] = RaceCircuitEngine.EncodeProgress(0, 0, 0f, false);
                snap.CrownScores[2] = RaceCircuitEngine.EncodeProgress(0, 1, 0.12f, true);
                snap.CrownScores[3] = 0;
                snap.RoundFinished = false;

                var wireSnap = OnlineWorldSnapshot.Deserialize(snap.Serialize());
                syncType.GetMethod("HandleWorldSnapshot", AllFlags).Invoke(sync, new object[] { wireSnap });

                Assert.AreEqual(1, tracker.GetCompletedLaps(0), "Client must mirror P1 completed laps.");
                Assert.IsTrue(tracker.IsCarAlive(0));
                Assert.IsFalse(tracker.IsCarAlive(1), "Client must mirror Lap 1 KO status for P2.");
                Assert.AreEqual(3, tracker.GetRankedStandings().Count, "Client standings must exclude unregistered slot 4.");

                var lapBanner = raceMgrType.GetField("_lapPopBanner", AllFlags).GetValue(raceMgr) as RectTransform;
                Assert.IsNotNull(lapBanner);
                Assert.IsTrue(lapBanner.gameObject.activeSelf, "Client must trigger celebratory lap pop banner when a racer completes a lap.");

                // 6. Verify Race Victory headline mirrors accurately on Client when Host finishes the match!
                snap.Tick++;
                snap.CrownScores[0] = RaceCircuitEngine.EncodeProgress(RaceCircuitEngine.TotalLaps, 0, 0.02f, true);
                snap.RoundFinished = true;
                snap.WinnerId = 0;
                var winWire = OnlineWorldSnapshot.Deserialize(snap.Serialize());
                syncType.GetMethod("HandleWorldSnapshot", AllFlags).Invoke(sync, new object[] { winWire });

                var roundMgrType = GetGameType("RoundManager");
                var roundMgr = UnityEngine.Object.FindObjectOfType(roundMgrType);
                Assert.IsNotNull(roundMgr);
                Assert.IsTrue((bool)roundMgrType.GetField("roundFinished", AllFlags).GetValue(roundMgr));
                var winTextObj = roundMgrType.GetField("WinnerText", AllFlags).GetValue(roundMgr) as Component;
                if (winTextObj != null)
                {
                    string headline = (string)winTextObj.GetType().GetProperty("text", AllFlags).GetValue(winTextObj);
                    Assert.IsTrue(headline.Contains("WINS THE RACE"), $"Client victory screen should show Race win headline (actual='{headline}').");
                }

                mgrType.GetMethod("Disconnect", AllFlags).Invoke(net, null);
            }
            finally
            {
                GameModeConfig.ResetToDefaults();
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F070_OnlineTextChat_WithSillyFunnyTts_AndHostServerToggle_WorksEndToEnd()
        {
            LogAssert.ignoreFailingMessages = true;
            GameModeConfig.ResetToDefaults();
            try
            {
                // 1. F-072: Verify Moonbase Alpha DECtalk Klatt formant synthesizer produces crisp non-silent waveforms across all 4 personas
                var ttsType = GetGameType("MotorBrawl.Online.SillyChatTtsSynthesizer");
                Assert.IsNotNull(ttsType, "SillyChatTtsSynthesizer type must exist.");
                MethodInfo expandMethod = ttsType.GetMethod("ExpandComicalSlang", AllFlags);
                string expandedAeiou = (string)expandMethod.Invoke(null, new object[] { "aeiou 999?!" });
                Assert.IsTrue(expandedAeiou.Contains("ay ee eye oh you"), $"F-072: 'aeiou' must expand Moonbase Alpha style (got '{expandedAeiou}').");
                Assert.IsTrue(expandedAeiou.Contains("nine nine nine"), $"F-072: '999' must expand to spoken digits (got '{expandedAeiou}').");
                Assert.IsTrue(expandedAeiou.Contains("question mark exclamation point"), $"F-072: '?!' must expand Moonbase Alpha style (got '{expandedAeiou}').");

                MethodInfo synthMethod = ttsType.GetMethod("SynthesizeFunnySamples", AllFlags);
                for (int persona = 0; persona < 4; persona++)
                {
                    float[] pcm = synthMethod.Invoke(null, new object[] { "john madden! aeiou [la<250,25>][la<250,29>] uuuuuu", persona, 22050 }) as float[];
                    Assert.IsNotNull(pcm);
                    Assert.Greater(pcm.Length, 12000, $"F-072: DECtalk persona {persona} must generate audible speech samples.");
                    float peak = 0f;
                    for (int s = 0; s < pcm.Length; s++)
                    {
                        Assert.IsFalse(float.IsNaN(pcm[s]) || float.IsInfinity(pcm[s]), $"F-072: Persona {persona} sample {s} must be finite.");
                        peak = Mathf.Max(peak, Mathf.Abs(pcm[s]));
                    }
                    Assert.Greater(peak, 0.12f, $"F-072: DECtalk persona {persona} waveform must be clearly audible (peak={peak:F3}).");
                    Assert.LessOrEqual(peak, 1.0f, $"F-072: DECtalk persona {persona} waveform must never clip.");
                }

                // 2. Load Lobby, open Online Room & Host with default TTS: ON
                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                var mgrType = GetGameType("MotorBrawl.Online.OnlineMultiplayerManager");
                var menuType = GetGameType("MotorBrawl.Online.OnlineMenuUI");
                var chatType = GetGameType("MotorBrawl.Online.OnlineChatUI");
                var net = mgrType.GetMethod("EnsureInstance", AllFlags).Invoke(null, null) as Component;
                var menu = UnityEngine.Object.FindObjectOfType(menuType, true) as Component;
                Assert.IsNotNull(net);
                Assert.IsNotNull(menu);

                // Chat must stay hidden when offline
                var chatUi = net.GetComponent(chatType);
                Assert.IsNotNull(chatUi, "OnlineChatUI must auto-attach to OnlineMultiplayerManager.");

                bool hosted = (bool)mgrType.GetMethod("StartHost", AllFlags)
                    .Invoke(net, new object[] { "Silly TTS Room", (ushort)17822, (int?)47922 });
                Assert.IsTrue(hosted);
                yield return null;

                // F-071: Verify chat dock sits strictly in the bottom-left margin (x + width < 370 = Online Room modal left edge)
                // and that the feed card is hidden when chat is closed & empty!
                RectTransform dockRect = chatType.GetProperty("DockRect", AllFlags).GetValue(chatUi) as RectTransform;
                Assert.IsNotNull(dockRect, "F-071: OnlineChatUI must expose its bottom-left DockRect.");
                float dockRightEdge = dockRect.anchoredPosition.x + dockRect.sizeDelta.x;
                Assert.Less(dockRightEdge, 370f,
                    $"F-071: Chat dock right edge ({dockRightEdge:F1}) must stay strictly clear of the Online Room modal (left edge 370).");
                Assert.LessOrEqual(dockRect.anchoredPosition.y, 24f,
                    $"F-071: Chat dock must sit flush at bottom-left corner (y={dockRect.anchoredPosition.y:F1}).");
                GameObject feedCard = chatType.GetField("_feedCardObj", AllFlags).GetValue(chatUi) as GameObject;
                Assert.IsNotNull(feedCard);
                Assert.IsFalse(feedCard.activeSelf,
                    "F-071: Chat feed card must stay hidden when chat is closed and empty (only bottom-left bar visible).");

                Assert.IsTrue((bool)mgrType.GetProperty("IsChatTtsEnabled", AllFlags).GetValue(net),
                    "F-070: Hosted room must start with server TTS ON by default.");

                // 3. Open chat input -> IsTypingChat pauses driving controls -> send message -> delivers + speaks silly TTS!
                chatType.GetMethod("OpenChatInput", AllFlags).Invoke(chatUi, null);
                Assert.IsTrue((bool)chatType.GetProperty("IsTypingChat", AllFlags).GetValue(null),
                    "F-070: IsTypingChat must be true while chat input is open so keyboard controls pause.");

                mgrType.GetMethod("SendChatMessage", AllFlags).Invoke(net, new object[] { "lol nice bump!" });
                chatType.GetMethod("CloseChatInput", AllFlags).Invoke(chatUi, null);
                yield return null;

                Assert.IsFalse((bool)chatType.GetProperty("IsTypingChat", AllFlags).GetValue(null));
                Assert.AreEqual(1, (int)chatType.GetProperty("DisplayedMessageCount", AllFlags).GetValue(chatUi),
                    "F-070: Sent online chat message must appear in OnlineChatUI feed.");

                Component ttsComp = chatType.GetProperty("Tts", AllFlags).GetValue(chatUi) as Component;
                Assert.IsNotNull(ttsComp);
                Assert.AreEqual(1, (int)ttsType.GetProperty("SpokenCount", AllFlags).GetValue(ttsComp),
                    "F-070: Silly TTS must speak incoming chat message when server TTS is ON.");

                // 4. Host disables TTS via Server Options (OnlineMenuUI.OnToggleOnlineChatTts) -> next message appears in chat WITHOUT speaking!
                menuType.GetMethod("OnToggleOnlineChatTts", AllFlags).Invoke(menu, null);
                yield return null;
                Assert.IsFalse((bool)mgrType.GetProperty("IsChatTtsEnabled", AllFlags).GetValue(net),
                    "F-070: Host server option must disable ChatTtsEnabled.");

                mgrType.GetMethod("SendChatMessage", AllFlags).Invoke(net, new object[] { "silent message test" });
                yield return null;
                Assert.AreEqual(2, (int)chatType.GetProperty("DisplayedMessageCount", AllFlags).GetValue(chatUi),
                    "F-070: Text chat must still deliver messages when server TTS is OFF.");
                Assert.AreEqual(1, (int)ttsType.GetProperty("SpokenCount", AllFlags).GetValue(ttsComp),
                    "F-070: Silly TTS must stay completely silent when Host disables TTS via server options.");

                // 5. Disconnect cleans up history cleanly
                mgrType.GetMethod("Disconnect", AllFlags).Invoke(net, null);
                yield return null;
                Assert.AreEqual(0, (int)chatType.GetProperty("DisplayedMessageCount", AllFlags).GetValue(chatUi),
                    "F-070: Disconnecting must clear online chat feed cleanly.");
            }
            finally
            {
                GameModeConfig.ResetToDefaults();
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F078_MultiplayerAfterRecentChanges_CampaignIsolation_ToiletOnlineSync_NewHats_AndChatGuards()
        {
            var unexpectedErrors = new List<string>();
            Application.LogCallback logHandler = (condition, stackTrace, type) =>
            {
                if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
                if (condition.Contains("ParsecStreamFull") || condition.Contains("DllNotFoundException: parsec")) return;
                unexpectedErrors.Add($"[{type}] {condition}\n{stackTrace}");
            };

            LogAssert.ignoreFailingMessages = true;
            Application.logMessageReceived += logHandler;
            try
            {
                GameModeConfig.ResetToDefaults();
                CampaignSession.ResetForTests();

                // 1. OnlineLobbyUpdatePacket without explicit color preserves Host's distinct slot color (2-byte wire format)
                var noColorPkt = OnlineLobbyUpdatePacket.Deserialize(new OnlineLobbyUpdatePacket
                {
                    Hat = HatId.GoldenHat,
                    Ready = true,
                    ColorIndex = 0,
                    HasColor = false
                }.Serialize());
                Assert.IsFalse(noColorPkt.HasColor, "F-078: Unpicked Client lobby update must omit color so Host keeps distinct assigned color.");
                Assert.AreEqual(HatId.GoldenHat, noColorPkt.Hat, "F-078: GoldenHat (id 7) must serialize cleanly in OnlineLobbyUpdatePacket.");

                // 2. Starting Online Host while CampaignSession was armed MUST cleanly exit Campaign mode!
                CampaignSession.PrepareLevel(1, pendingAutoLaunch: true);
                Assert.IsTrue(CampaignSession.IsActive);

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                var mgrType = GetGameType("MotorBrawl.Online.OnlineMultiplayerManager");
                var syncType = GetGameType("MotorBrawl.Online.OnlineMatchSync");
                var hatType = GetGameType("MotorBrawl.Cosmetics.CarHatAttachment");
                var derbyType = GetGameType("MotorBrawl.Derby.DerbyArenaManager");
                var campRuntimeType = GetGameType("MotorBrawl.Campaign.CampaignRuntimeManager");
                var pmType = GetGameType("PlayersManager");
                var inputsType = GetGameType("PlayerInputs");
                var iaType = GetGameType("IA");

                var net = mgrType.GetMethod("EnsureInstance", AllFlags).Invoke(null, null) as Component;
                GameModeConfig.CurrentMode = MatchMode.Deathmatch;
                GameModeConfig.CurrentMapType = ArenaMapType.ToiletArena;
                GameModeConfig.AiPlayerCount = 1;

                bool hosted = (bool)mgrType.GetMethod("StartHost", AllFlags)
                    .Invoke(net, new object[] { "F078 Toilet Online", (ushort)17833, (int?)47944 });
                Assert.IsTrue(hosted);
                Assert.IsFalse(CampaignSession.IsActive, "F-078: Starting Online Host must clear any stale CampaignSession.");

                // Assign P1 GoldenHat + remote P2 UnusualHat (id 8) and verify binary LobbyState round-trip
                OnlineLobbyState lobby = (OnlineLobbyState)mgrType.GetProperty("LobbyState", AllFlags).GetValue(net);
                lobby.Slots[0].Hat = HatId.GoldenHat;
                lobby.Slots[0].ColorIndex = 7; // Red
                lobby.AssignClient(777, "Client P2", HatId.UnusualHat, 0); // Blue
                OnlineLobbyState wireLobby = OnlineLobbyState.Deserialize(lobby.Serialize());
                Assert.AreEqual(ArenaMapType.ToiletArena, wireLobby.MapType, "F-078: ToiletArena must serialize in OnlineLobbyState.");
                Assert.AreEqual(HatId.GoldenHat, wireLobby.Slots[0].Hat, "F-078: GoldenHat must serialize in OnlineLobbyState.");
                Assert.AreEqual(HatId.UnusualHat, wireLobby.Slots[1].Hat, "F-078: UnusualHat must serialize in OnlineLobbyState.");

                // 3. Launch Online Toilet Arena match -> verify CampaignRuntimeManager NEVER spawns, hats/labels/input isolation are clean!
                mgrType.GetMethod("HostStartMatch", AllFlags).Invoke(net, null);
                float deadline = Time.realtimeSinceStartup + 4f;
                while (Time.realtimeSinceStartup < deadline && !SceneManager.GetActiveScene().name.Contains("ProceduralMap"))
                    yield return null;
                Assert.IsTrue(SceneManager.GetActiveScene().name.Contains("ProceduralMap"));
                yield return null;
                yield return new WaitForFixedUpdate();

                Assert.IsNull(UnityEngine.Object.FindObjectOfType(campRuntimeType, true),
                    "F-078: CampaignRuntimeManager must NEVER spawn inside an Online Multiplayer match.");

                Component derby = UnityEngine.Object.FindObjectOfType(derbyType, true) as Component;
                Assert.IsNotNull(derby);
                Assert.IsTrue((bool)derbyType.GetProperty("IsToiletArena", AllFlags).GetValue(derby),
                    "F-078: Online match must launch Toilet Arena cleanly.");
                Vector3 camOff = (Vector3)derbyType.GetProperty("CurrentCameraOffset", AllFlags).GetValue(derby);
                Assert.GreaterOrEqual(camOff.y, DerbyArenaEngine.ToiletCameraMinHeight - 0.5f,
                    "F-078/F-079: Online Toilet Arena must frame the full Toilet Arena cleanly.");

                var pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                Transform p0 = pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 0 }) as Transform;
                Transform p1 = pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 1 }) as Transform;
                Transform p2 = pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 2 }) as Transform;
                Assert.AreEqual(HatId.GoldenHat, (HatId)hatType.GetProperty("CurrentHat", AllFlags).GetValue(p0.GetComponent(hatType)),
                    "F-078: Host P1 GoldenHat must mount cleanly in Online Arena.");
                Assert.AreEqual(HatId.UnusualHat, (HatId)hatType.GetProperty("CurrentHat", AllFlags).GetValue(p1.GetComponent(hatType)),
                    "F-078: Remote Client P2 UnusualHat must mount cleanly in Online Arena.");
                Assert.IsTrue((bool)iaType.GetField("parsecEnabled", AllFlags).GetValue(p1.GetComponent(iaType)),
                    "F-078: Remote Client P2 must accept network input via parsecEnabled.");
                Assert.IsFalse((bool)inputsType.GetField("generalInputsEnabled", AllFlags).GetValue(p1.GetComponent(inputsType)),
                    "F-078: Host local controllers must be disabled on remote Client P2 slot.");

                // Verify Host snapshot streams both GoldenHat & UnusualHat cleanly over binary wire!
                Component sync = UnityEngine.Object.FindObjectOfType(syncType, true) as Component;
                Assert.IsNotNull(sync);
                var snap = syncType.GetMethod("BuildCurrentHostSnapshot", AllFlags).Invoke(sync, null) as OnlineWorldSnapshot;
                OnlineWorldSnapshot wireSnap = OnlineWorldSnapshot.Deserialize(snap.Serialize());
                Assert.AreEqual((byte)HatId.GoldenHat, wireSnap.Cars[0].HatId);
                Assert.AreEqual((byte)HatId.UnusualHat, wireSnap.Cars[1].HatId);

                // 4. Drop remote Client P2 (parsecEnabled=true) into the Toilet bowl while holding gas ->
                //    MUST swirl cleanly without kinematic velocity errors AND mirror ToiletFlush item event!
                var gasPkt = new OnlineInputPacket
                {
                    SlotIndex = 1,
                    ButtonsMask = OnlineInputPacket.PackButtons(true, false, true, false, false),
                    ShootDir = 1,
                    Sequence = 1
                };
                syncType.GetMethod("HandleRemoteInput", AllFlags).Invoke(sync, new object[] { gasPkt });

                Vector3 tc = ToiletArenaEngine.GetToiletCenterWorld(Vector3.zero);
                Rigidbody rb1 = p1.GetComponent<Rigidbody>();
                p1.position = tc + new Vector3(3.0f, -0.95f, 0.5f);
                rb1.position = p1.position;
                rb1.velocity = new Vector3(0f, -3f, 0f);
                Physics.SyncTransforms();

                for (int f = 0; f < 10; f++)
                    yield return new WaitForFixedUpdate();

                Assert.IsTrue((bool)derbyType.GetMethod("IsCarBeingFlushed", AllFlags).Invoke(null, new object[] { p1 }),
                    "F-078: Remote Client car falling into Toilet bowl must enter vortex flushing state cleanly.");
                Assert.GreaterOrEqual((int)derbyType.GetProperty("ToiletFlushCount", AllFlags).GetValue(derby), 1);

                // Verify Client mirrors ToiletFlush event cleanly!
                var flushPkt = OnlineItemEventPacket.Deserialize(new OnlineItemEventPacket
                {
                    EventType = OnlineItemEventType.ToiletFlush,
                    CasterSlot = 1,
                    Origin = tc,
                    Seed = 1
                }.Serialize());
                syncType.GetMethod("HandleItemEvent", AllFlags).Invoke(sync, new object[] { flushPkt });
                yield return null;

                Assert.IsEmpty(unexpectedErrors, "F-078: Zero errors/exceptions allowed during Online Toilet Arena flush:\n" + string.Join("\n---\n", unexpectedErrors));
                mgrType.GetMethod("Disconnect", AllFlags).Invoke(net, null);
            }
            finally
            {
                Application.logMessageReceived -= logHandler;
                Time.timeScale = 1f;
                CampaignSession.ResetForTests();
                GameModeConfig.ResetToDefaults();
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F141_OnlineAuditFixes_ConnectingGuardChatLayerCpuHandoverAndExactBlackHoleOrigin()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                GameModeConfig.ResetToDefaults();
                foreach (var oldPm in GameObject.FindGameObjectsWithTag("PlayersManager"))
                    if (oldPm != null) UnityEngine.Object.Destroy(oldPm);

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                var mgrType = GetGameType("MotorBrawl.Online.OnlineMultiplayerManager");
                var menuUiType = GetGameType("MotorBrawl.Online.OnlineMenuUI");
                var net = mgrType.GetMethod("EnsureInstance", AllFlags).Invoke(null, null) as Component;
                var menuUi = UnityEngine.Object.FindObjectOfType(menuUiType, true) as Component;
                Assert.IsNotNull(net);
                Assert.IsNotNull(menuUi);

                // 1. Verify OnlineChatCanvas sorts STRICTLY ABOVE OnlineMultiplayerCanvas (36 > 32)
                GameObject chatCanvasObj = GameObject.Find("OnlineChatCanvas");
                GameObject menuCanvasObj = GameObject.Find("OnlineMultiplayerCanvas");
                Assert.IsNotNull(chatCanvasObj, "F-141: OnlineChatCanvas must exist.");
                Assert.IsNotNull(menuCanvasObj, "F-141: OnlineMultiplayerCanvas must exist.");
                Assert.Greater(chatCanvasObj.GetComponent<Canvas>().sortingOrder, menuCanvasObj.GetComponent<Canvas>().sortingOrder,
                    "F-141: OnlineChatCanvas must sort above OnlineMultiplayerCanvas so chat stays clickable in the room modal.");

                // 2. Verify StartClient while still connecting stays on BrowserPanel with IsConnecting=true, IsConnectedToRoom=false
                menuUiType.GetMethod("OpenModal", AllFlags).Invoke(menuUi, null);
                yield return null;
                bool startedCli = (bool)mgrType.GetMethod("StartClient", AllFlags)
                    .Invoke(net, new object[] { "127.0.0.1", (ushort)59199 });
                Assert.IsTrue(startedCli);
                yield return null;
                Assert.IsTrue((bool)mgrType.GetProperty("IsConnecting", AllFlags).GetValue(net),
                    "F-141: Client awaiting Host handshake must report IsConnecting=true.");
                Assert.IsFalse((bool)mgrType.GetProperty("IsConnectedToRoom", AllFlags).GetValue(net),
                    "F-141: Client awaiting Host handshake must NOT report IsConnectedToRoom=true.");
                var browserPanel = menuUiType.GetField("_browserPanel", AllFlags).GetValue(menuUi) as GameObject;
                var lobbyPanel = menuUiType.GetField("_lobbyPanel", AllFlags).GetValue(menuUi) as GameObject;
                Assert.IsTrue(browserPanel.activeSelf, "F-141: BrowserPanel must stay visible while connecting.");
                Assert.IsFalse(lobbyPanel.activeSelf, "F-141: LobbyPanel must NOT show empty 0/4 room before handshake completes.");
                mgrType.GetMethod("Disconnect", AllFlags).Invoke(net, null);
                yield return null;

                // 3. Host starts Arena -> verify mid-match CPU handover clears stuck inputs & GravityChaos uses exact Host Origin!
                GameModeConfig.CurrentMode = MatchMode.Deathmatch;
                GameModeConfig.CurrentMapType = ArenaMapType.DerbyArena;
                GameModeConfig.AiPlayerCount = 1;
                bool hosted = (bool)mgrType.GetMethod("StartHost", AllFlags)
                    .Invoke(net, new object[] { "Audit Room", (ushort)7795, (int?)47995 });
                Assert.IsTrue(hosted);
                var lobby = mgrType.GetProperty("LobbyState", AllFlags).GetValue(net) as OnlineLobbyState;
                lobby.AssignClient(999, null, HatId.TopHat, 4);

                mgrType.GetMethod("HostStartMatch", AllFlags).Invoke(net, null);
                float tWait = 0f;
                while (SceneManager.GetActiveScene().name != "ProceduralMapSceneTest" && tWait < 3f)
                {
                    tWait += Time.unscaledDeltaTime;
                    yield return null;
                }
                yield return null;
                yield return null;

                var pmType = GetGameType("PlayersManager");
                var pvType = GetGameType("PlayerVehicleScript");
                var iaType = GetGameType("IA");
                var inputsType = GetGameType("PlayerInputs");
                var syncType = GetGameType("MotorBrawl.Online.OnlineMatchSync");
                var pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                var sync = UnityEngine.Object.FindObjectOfType(syncType, true) as Component;
                Transform p1 = pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 1 }) as Transform;
                Assert.IsNotNull(p1);

                // Feed stuck forward input onto P2, then invoke HandOverDisconnectedSlotToCpu(1)
                syncType.GetMethod("HandleRemoteInput", AllFlags).Invoke(sync, new object[]
                {
                    new OnlineInputPacket { SlotIndex = 1, ButtonsMask = OnlineInputPacket.PackButtons(true, false, true, false, false), ShootDir = 1, Sequence = 1 }
                });
                mgrType.GetMethod("HandOverDisconnectedSlotToCpu", AllFlags).Invoke(net, new object[] { 1 });

                Assert.IsTrue((bool)pvType.GetField("iaEnabled", AllFlags).GetValue(p1.GetComponent(pvType)),
                    "F-141: Disconnected mid-match Client slot must seamlessly hand over to AI.");
                Assert.IsFalse((bool)iaType.GetField("parsecEnabled", AllFlags).GetValue(p1.GetComponent(iaType)),
                    "F-141: Disconnected mid-match Client slot must disable parsecEnabled.");
                object parsecStruct = inputsType.GetField("parsecP", AllFlags).GetValue(p1.GetComponent(inputsType));
                Assert.IsFalse((bool)parsecStruct.GetType().GetField("forward", AllFlags).GetValue(parsecStruct),
                    "F-141: Disconnected mid-match Client slot must clear stuck forward input.");

                // F-143: Wait past Frame 2 (after VisualPolishManager.BeautifyActiveScene + ApplyRetroFontToAllSceneUiText),
                // then activate each StartAnimation countdown label (3, 2, 1, Drive them wild!) just like RaceStartAnim does
                // and verify ALL FOUR retain MB_Jersey10_HD_TMP + TMP OUTLINE_ON dark outline in Online Mode!
                for (int f = 0; f < 5; f++) yield return null;
                var tmpUguiType = GetGameType("TMPro.TextMeshProUGUI");
                GameObject startAnimObj = GameObject.Find("StartAnimation");
                Assert.IsNotNull(startAnimObj, "F-143: StartAnimation must exist in Online Arena.");
                Component[] cdLabels = startAnimObj.GetComponentsInChildren(tmpUguiType, true);
                Assert.GreaterOrEqual(cdLabels.Length, 4, "F-143: StartAnimation must contain 3, 2, 1, and Drive them wild! labels.");
                int outlineWidthId = Shader.PropertyToID("_OutlineWidth");
                var sharedMatProp = tmpUguiType.GetProperty("fontSharedMaterial", AllFlags);
                var fontProp = tmpUguiType.GetProperty("font", AllFlags);
                for (int c = 0; c < cdLabels.Length; c++)
                {
                    bool wasActive = cdLabels[c].gameObject.activeSelf;
                    cdLabels[c].gameObject.SetActive(true);
                    yield return null;
                    var fObj = fontProp.GetValue(cdLabels[c]) as UnityEngine.Object;
                    var matObj = sharedMatProp.GetValue(cdLabels[c]) as Material;
                    Assert.IsNotNull(fObj);
                    Assert.IsTrue(fObj.name.Contains("Jersey10_HD"),
                        $"F-143: Online countdown '{cdLabels[c].name}' must keep Jersey10_HD font after BeautifyActiveScene (got {fObj.name}).");
                    Assert.IsNotNull(matObj, $"F-143: Online countdown '{cdLabels[c].name}' must have a valid TMP fontSharedMaterial.");
                    Assert.IsTrue(matObj.IsKeywordEnabled("OUTLINE_ON"),
                        $"F-143: Online countdown '{cdLabels[c].name}' must keep OUTLINE_ON enabled when activated in Online Mode.");
                    Assert.GreaterOrEqual(matObj.GetFloat(outlineWidthId), 0.18f,
                        $"F-143: Online countdown '{cdLabels[c].name}' must keep crisp visible outline width in Online Mode.");
                    cdLabels[c].gameObject.SetActive(wasActive);
                }

                // Verify GravityChaos HandleItemEvent places singularity at exact Host ev.Origin!
                Vector3 exactHostOrigin = new Vector3(11.25f, 1.5f, -7.75f);
                syncType.GetMethod("HandleItemEvent", AllFlags).Invoke(sync, new object[]
                {
                    new OnlineItemEventPacket
                    {
                        EventType = OnlineItemEventType.GravityChaos,
                        CasterSlot = 0,
                        Origin = exactHostOrigin,
                        Seed = 4242
                    }
                });
                yield return null;
                GameObject bhObj = GameObject.Find("GravityChaosSingularity");
                Assert.IsNotNull(bhObj, "F-141: GravityChaos event must spawn singularity visual.");
                Assert.Less(Vector3.Distance(bhObj.transform.position, exactHostOrigin), 0.05f,
                    $"F-141: Client Black Hole singularity must spawn at exact Host Origin {exactHostOrigin}, got {bhObj.transform.position}.");
                UnityEngine.Object.Destroy(bhObj);

                mgrType.GetMethod("Disconnect", AllFlags).Invoke(net, null);
            }
            finally
            {
                Time.timeScale = 1f;
                CampaignSession.ResetForTests();
                GameModeConfig.ResetToDefaults();
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F144_OnlineCpuCars_RenderBrightDistinctColorsAndSingleLineCpuLabel()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                GameModeConfig.ResetToDefaults();
                foreach (var oldPm in GameObject.FindGameObjectsWithTag("PlayersManager"))
                    if (oldPm != null) UnityEngine.Object.Destroy(oldPm);

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                var mgrType = GetGameType("MotorBrawl.Online.OnlineMultiplayerManager");
                var pmType = GetGameType("PlayersManager");
                var veType = GetGameType("VehicleTriggerAndCollisionEvents");
                var colorUtilType = GetGameType("MotorBrawl.Online.OnlineCarColorUtility");
                var tmpType = GetGameType("TMPro.TextMeshPro");
                var net = mgrType.GetMethod("EnsureInstance", AllFlags).Invoke(null, null) as Component;
                Assert.IsNotNull(net);

                GameModeConfig.CurrentMode = MatchMode.Deathmatch;
                GameModeConfig.CurrentMapType = ArenaMapType.Road;
                GameModeConfig.AiPlayerCount = 2;

                bool hosted = (bool)mgrType.GetMethod("StartHost", AllFlags)
                    .Invoke(net, new object[] { "F144 CPU Color Room", (ushort)7796, (int?)47996 });
                Assert.IsTrue(hosted);

                // Match Xavi's scenario: Host selects Red (index 7), 2 CPU bots active
                mgrType.GetMethod("SetLocalColor", AllFlags).Invoke(net, new object[] { 7 });
                yield return null;

                mgrType.GetMethod("HostStartMatch", AllFlags).Invoke(net, null);
                float tWait = 0f;
                while (SceneManager.GetActiveScene().name != "ProceduralMapSceneTest" && tWait < 4f)
                {
                    tWait += Time.unscaledDeltaTime;
                    yield return null;
                }
                Assert.AreEqual("ProceduralMapSceneTest", SceneManager.GetActiveScene().name);
                for (int f = 0; f < 8; f++) yield return null;

                var lobby = mgrType.GetProperty("LobbyState", AllFlags).GetValue(net) as OnlineLobbyState;
                var pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                Assert.IsNotNull(pm);

                string captureDir = Environment.GetEnvironmentVariable("MOTORBRAWL_CAPTURE_DIR");
                if (!string.IsNullOrEmpty(captureDir) && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null && Camera.main != null)
                {
                    System.IO.Directory.CreateDirectory(captureDir);
                    Camera cam = Camera.main;
                    RenderTexture rt = new RenderTexture(1280, 720, 24);
                    RenderTexture prevTarget = cam.targetTexture;
                    RenderTexture prevActive = RenderTexture.active;
                    cam.targetTexture = rt;
                    cam.Render();
                    cam.Render();
                    RenderTexture.active = rt;
                    Texture2D tex2d = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                    tex2d.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                    tex2d.Apply();
                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(captureDir, "f144_online_road.png"), tex2d.EncodeToPNG());
                    RenderTexture.active = prevActive;
                    cam.targetTexture = prevTarget;
                    UnityEngine.Object.Destroy(tex2d);
                    UnityEngine.Object.Destroy(rt);
                }

                // Assertions for F-144: CPU bots (slots 1 & 2) must NEVER use dark/black/brown/gray materials or BlockedCarMaterial,
                // must be bright & distinct from Host (7=Red) and each other, and must keep single-line "CPU" roof labels!
                var seenMatNames = new System.Collections.Generic.HashSet<string>();
                for (int i = 0; i < 3; i++)
                {
                    Transform p = pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { i }) as Transform;
                    var ve = p.GetComponent(veType);
                    Material defMat = veType.GetProperty("DefaultMaterial", AllFlags).GetValue(ve) as Material;
                    MeshRenderer mr = p.GetChild(0).GetChild(0).GetComponent<MeshRenderer>();
                    Material curMat = mr != null ? mr.sharedMaterial : null;
                    Assert.IsNotNull(defMat, $"F-144: Slot {i} DefaultMaterial must not be null.");
                    Assert.IsNotNull(curMat, $"F-144: Slot {i} MeshRenderer.sharedMaterial must not be null.");
                    Assert.IsTrue(curMat.name.StartsWith("Cars_", StringComparison.OrdinalIgnoreCase),
                        $"F-144: Slot {i} must use a real Cars_* material (got '{curMat.name}').");
                    Assert.IsTrue(seenMatNames.Add(curMat.name),
                        $"F-144: Slot {i} material '{curMat.name}' must be distinct from other active cars.");

                    if (i > 0)
                    {
                        Assert.IsFalse(curMat.name.Equals("Cars_Black", StringComparison.OrdinalIgnoreCase)
                            || curMat.name.Equals("Cars_BlueDark", StringComparison.OrdinalIgnoreCase)
                            || curMat.name.Equals("Cars_Brown", StringComparison.OrdinalIgnoreCase)
                            || curMat.name.Equals("Cars_Gray", StringComparison.OrdinalIgnoreCase),
                            $"F-144: Online CPU slot {i} must receive a bright vibrant paint color, not dark/drab '{curMat.name}'.");

                        Transform chasis = p.Find("vehicleChasis");
                        Transform numTxt = chasis != null ? chasis.Find("PlayerNumText") : null;
                        Component tmPro = numTxt != null ? numTxt.GetComponent(tmpType) : null;
                        Assert.IsNotNull(tmPro);
                        Assert.AreEqual("CPU", tmpType.GetProperty("text", AllFlags).GetValue(tmPro));
                        Assert.IsFalse((bool)tmpType.GetProperty("enableWordWrapping", AllFlags).GetValue(tmPro),
                            $"F-144: Online CPU slot {i} roof label must disable word wrapping so 'CPU' never splits into 'CP / U'.");
                    }
                }

                // Verify Host's authoritative snapshot streams those exact bright bot colors to Clients
                var syncType = GetGameType("MotorBrawl.Online.OnlineMatchSync");
                var sync = UnityEngine.Object.FindObjectOfType(syncType, true) as Component;
                Assert.IsNotNull(sync, "F-144: OnlineMatchSync must be active in Online Arena.");
                var snap = syncType.GetMethod("BuildCurrentHostSnapshot", AllFlags).Invoke(sync, null) as OnlineWorldSnapshot;
                Assert.IsNotNull(snap);
                Assert.AreEqual((byte)lobby.Slots[0].ColorIndex, snap.Cars[0].ColorIndex, "Host snapshot must stream Host's exact color.");
                Assert.AreEqual((byte)lobby.Slots[1].ColorIndex, snap.Cars[1].ColorIndex, "Host snapshot must stream CPU 1's vibrant color.");
                Assert.AreEqual((byte)lobby.Slots[2].ColorIndex, snap.Cars[2].ColorIndex, "Host snapshot must stream CPU 2's vibrant color.");

                mgrType.GetMethod("Disconnect", AllFlags).Invoke(net, null);
            }
            finally
            {
                Time.timeScale = 1f;
                CampaignSession.ResetForTests();
                GameModeConfig.ResetToDefaults();
                LogAssert.ignoreFailingMessages = false;
            }
        }
    }
}
