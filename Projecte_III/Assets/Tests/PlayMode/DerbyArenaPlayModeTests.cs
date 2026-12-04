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
    public class DerbyArenaPlayModeTests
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
            var pm = GameObject.FindGameObjectWithTag("PlayersManager");
            if (pm != null) UnityEngine.Object.Destroy(pm);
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
        public IEnumerator ModeSelector_TogglesRoadAndDerbyArenaInMainMenuAndLobby()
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

                uiType.GetMethod("SelectMapType", AllFlags).Invoke(ui, new object[] { ArenaMapType.DerbyArena });
                Assert.IsTrue(GameModeConfig.IsDerbyArena, "Main Menu selector should switch to Derby Arena.");

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                var lobbyUi = UnityEngine.Object.FindObjectOfType(uiType, true) as Component;
                Assert.IsNotNull(lobbyUi);
                Assert.IsTrue(GameModeConfig.IsDerbyArena, "Derby Arena selection should persist into Lobby.");

                uiType.GetMethod("OnToggleMapTypeClicked", AllFlags).Invoke(lobbyUi, null);
                Assert.IsFalse(GameModeConfig.IsDerbyArena, "Lobby toggle button should switch back to Road Mode.");
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator DerbyArena_BuildsCircularPlatform_SpawnsBoxesAndObstacles_AndRespawnsRingOutsInside()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                GameModeConfig.CurrentMode = MatchMode.Deathmatch;
                GameModeConfig.CurrentMapType = ArenaMapType.DerbyArena;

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

                var tutType = GetGameType("TutorialWindow");
                var tut = UnityEngine.Object.FindObjectOfType(tutType, true) as Component;
                if (tut != null) tutType.GetMethod("DismissNow", AllFlags).Invoke(tut, null);

                var derbyType = GetGameType("MotorBrawl.Derby.DerbyArenaManager");
                Assert.IsNotNull(derbyType);
                bool active = (bool)derbyType.GetProperty("IsDerbyActive", AllFlags).GetValue(null);
                Assert.IsTrue(active, "DerbyArenaManager must activate when CurrentMapType is DerbyArena.");

                Component derby = UnityEngine.Object.FindObjectOfType(derbyType, true) as Component;
                Assert.IsNotNull(derby);

                GameObject deck = GameObject.Find("DerbyArenaDeck");
                Assert.IsNotNull(deck, "Circular DerbyArenaDeck platform must exist.");
                Assert.AreEqual("Road", deck.tag, "DerbyArenaDeck must be tagged Road for wheel physics.");
                Assert.IsNotNull(deck.GetComponent<MeshCollider>(), "DerbyArenaDeck must have a MeshCollider.");

                GameObject startRoad = GameObject.Find("StartRoad");
                Assert.IsNull(startRoad, "Legacy StartRoad should be hidden/deactivated in Derby Arena.");

                int boxes = (int)derbyType.GetProperty("SpawnedBoxesCount", AllFlags).GetValue(derby);
                Assert.GreaterOrEqual(boxes, 2, "Derby Arena should spawn starter modifier boxes.");

                object spawnedObstacle = derbyType.GetMethod("SpawnDerbyObstacle", AllFlags).Invoke(derby, null);
                Assert.IsNotNull(spawnedObstacle, "Derby Arena should dynamically spawn obstacles.");
                int obsCount = (int)derbyType.GetProperty("SpawnedObstaclesCount", AllFlags).GetValue(derby);
                Assert.GreaterOrEqual(obsCount, 1);

                // Verify cars are positioned inside the circular Derby Arena ring
                Transform p0 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 0 });
                Assert.LessOrEqual(DerbyArenaEngine.DistanceFromCenterXZ(p0.position, Vector3.zero), DerbyArenaEngine.DefaultArenaRadius - 2f);

                // Simulate player knocked off the circular cliff edge -> must ring-out & respawn safely inside deck
                p0.position = new Vector3(DerbyArenaEngine.DefaultArenaRadius + 6f, DerbyArenaEngine.FallDeathHeightY - 2f, 0f);
                p0.GetComponent<Rigidbody>().velocity = new Vector3(0f, -35f, 0f);
                yield return null;
                yield return new WaitForFixedUpdate();
                yield return null;

                float afterDist = DerbyArenaEngine.DistanceFromCenterXZ(p0.position, Vector3.zero);
                Assert.LessOrEqual(afterDist, DerbyArenaEngine.SafeInteriorSpawnRadius,
                    "Player knocked off Derby cliff must respawn safely inside the circular arena.");
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator DerbyArena_SupportsCrownRushAndHotPotatoModesCleanly()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                // 1. Crown Rush on Derby Arena places loose Crown at circular center medallion
                GameModeConfig.CurrentMode = MatchMode.CrownRush;
                GameModeConfig.CurrentMapType = ArenaMapType.DerbyArena;

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                var pmType = GetGameType("PlayersManager");
                var pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                pmType.GetField("numOfPlayers", AllFlags).SetValue(pm, 4);

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;

                var crType = GetGameType("MotorBrawl.CrownRush.CrownRushManager");
                Component cr = UnityEngine.Object.FindObjectOfType(crType, true) as Component;
                Assert.IsNotNull(cr, "CrownRushManager must spawn on Derby Arena.");
                Vector3 crownPos = (Vector3)crType.GetMethod("GetCrownWorldPosition", AllFlags).Invoke(cr, null);
                Assert.LessOrEqual(DerbyArenaEngine.DistanceFromCenterXZ(crownPos, Vector3.zero), 2.5f,
                    "Loose Golden Crown should spawn at the center medallion of the circular Derby Arena.");

                // 2. Hot Potato on Derby Arena initializes cleanly alongside DerbyArenaManager
                UnityEngine.Object.Destroy(pm.gameObject);
                GameModeConfig.CurrentMode = MatchMode.HotPotato;
                GameModeConfig.CurrentMapType = ArenaMapType.DerbyArena;

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                pmType.GetField("numOfPlayers", AllFlags).SetValue(pm, 4);

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;

                var hpType = GetGameType("MotorBrawl.HotPotato.HotPotatoManager");
                var derbyType = GetGameType("MotorBrawl.Derby.DerbyArenaManager");
                Assert.IsNotNull(UnityEngine.Object.FindObjectOfType(hpType, true), "HotPotatoManager must spawn on Derby Arena.");
                Assert.IsTrue((bool)derbyType.GetProperty("IsDerbyActive", AllFlags).GetValue(null),
                    "DerbyArenaManager must stay active in Hot Potato mode.");
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }
    }
}
