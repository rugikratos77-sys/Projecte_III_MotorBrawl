using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MotorBrawl.Tests.PlayMode
{
    public class CameraAndControllerRegressionTests
    {
        private const BindingFlags AllFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        private Gamepad _virtualGamepad;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            if (_virtualGamepad != null)
            {
                UnityEngine.InputSystem.InputSystem.RemoveDevice(_virtualGamepad);
                _virtualGamepad = null;
            }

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
        public IEnumerator Controllers_SurviveSceneTransitions_AndGamepadJoinsAndDrives()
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
                // Add a virtual gamepad before scene transitions
                _virtualGamepad = UnityEngine.InputSystem.InputSystem.AddDevice<Gamepad>();
                Assert.IsNotNull(_virtualGamepad);

                // Transition Menu -> Current Building Scene -> ProceduralMapSceneTest
                SceneManager.LoadScene("Menu");
                yield return null;
                yield return null;

                var inputSysType = GetGameType("InputSystem");
                Assert.IsNotNull(inputSysType);
                object controlsMenu = inputSysType.GetField("controls", AllFlags).GetValue(null);
                Assert.IsNotNull(controlsMenu, "Static QuadControls should be active in Menu.");

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                // Static controls MUST NOT be disposed/nulled when Menu unloads!
                object controlsLobby = inputSysType.GetField("controls", AllFlags).GetValue(null);
                Assert.IsNotNull(controlsLobby, "Static QuadControls must remain valid after transitioning Menu -> Current Building Scene.");

                // Verify virtual gamepad is detected by GetAllControllersData and GetActiveControllerData as CONTROLLER
                var lobbyInputSys = GameObject.FindGameObjectWithTag("InputSystem").GetComponent(inputSysType);
                Assert.IsNotNull(lobbyInputSys);

                Array allControllers = (Array)inputSysType.GetMethod("GetAllControllersData", AllFlags).Invoke(lobbyInputSys, null);
                Assert.Greater(allControllers.Length, 0, "GetAllControllersData must detect virtual gamepad.");

                bool foundGamepad = false;
                foreach (object cd in allControllers)
                {
                    int devId = (int)cd.GetType().GetField("mainDeviceId", AllFlags).GetValue(cd);
                    object devType = cd.GetType().GetField("deviceType", AllFlags).GetValue(cd);
                    if (devId == _virtualGamepad.deviceId)
                    {
                        foundGamepad = true;
                        Assert.AreEqual("CONTROLLER", devType.ToString(), "Gamepad must be classified as CONTROLLER, never KEYBOARD.");
                    }
                }
                Assert.IsTrue(foundGamepad, "Virtual gamepad must appear in GetAllControllersData.");

                // Transition to ProceduralMapSceneTest and ensure controls + PlayerInputs stay alive
                var pmType = GetGameType("PlayersManager");
                var pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                pmType.GetField("numOfPlayers", AllFlags).SetValue(pm, 4);

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;

                object controlsArena = inputSysType.GetField("controls", AllFlags).GetValue(null);
                Assert.IsNotNull(controlsArena, "Static QuadControls must remain valid after transitioning to ProceduralMapSceneTest.");

                var arenaInputSys = GameObject.FindGameObjectWithTag("InputSystem").GetComponent(inputSysType);
                Assert.IsNotNull(arenaInputSys);

                // Player 0's PlayerInputs must re-acquire the new scene's InputSystem cleanly
                Transform p0 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 0 });
                var p0Inputs = p0.GetComponent(GetGameType("PlayerInputs"));
                object cachedInputSys = p0Inputs.GetType().GetField("inputSystem", AllFlags).GetValue(p0Inputs);
                Assert.IsTrue(cachedInputSys != null && !cachedInputSys.Equals(null),
                    "PlayerInputs must hold a live (non-destroyed) InputSystem reference in ProceduralMapSceneTest.");

                Assert.IsEmpty(unexpectedErrors, "Unexpected errors in Controller regression test:\n" + string.Join("\n---\n", unexpectedErrors));
            }
            finally
            {
                Application.logMessageReceived -= logHandler;
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator ProceduralRoadAndCamera_NavMeshRebuildsAndSpawnsFiveTilesWithoutStopping()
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

                var genType = GetGameType("GenerateNewTile");
                var gen = UnityEngine.Object.FindObjectOfType(genType, true) as Component;
                Assert.IsNotNull(gen, "GenerateNewTile must exist in ProceduralMapSceneTest.");

                var camNavType = GetGameType("CameraNavFollowScript");
                var camNav = UnityEngine.Object.FindObjectOfType(camNavType, true) as Component;
                Assert.IsNotNull(camNav, "CameraNavFollowScript must exist in ProceduralMapSceneTest.");

                NavMeshAgent agent = camNav.GetComponent<NavMeshAgent>();
                Assert.IsNotNull(agent, "CameraNavFollowScript should have a NavMeshAgent.");
                Assert.IsTrue(agent.isOnNavMesh, "Camera NavMeshAgent must be placed on a valid rebuilt Unity 2022.3 NavMesh.");

                // Force-start race countdown so camera starts moving immediately
                Transform p0 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 0 });
                var v0 = p0.GetComponent(GetGameType("PlayerVehicleScript"));
                v0.GetType().GetField("timerStartRace", AllFlags).SetValue(v0, -1f);

                Vector3 startPos = camNav.transform.position;

                // Spawn 5 consecutive procedural tiles (exercises CalculateNewTile, NewSpawn lookup, NavMesh UpdateNavMesh, and UpdateDestination)
                var spawnMethod = genType.GetMethod("SpawnNextTile", AllFlags);
                for (int i = 0; i < 5; i++)
                {
                    spawnMethod.Invoke(gen, null);
                    yield return null;
                    yield return null;
                }

                // Let camera advance for 0.6s
                yield return new WaitForSeconds(0.6f);

                float movedDistance = Vector3.Distance(startPos, camNav.transform.position);
                Assert.Greater(movedDistance, 1.0f, $"Camera objective should actively move along the road (moved {movedDistance:F2}m).");

                Assert.IsEmpty(unexpectedErrors, "Unexpected errors in Camera/Road regression test:\n" + string.Join("\n---\n", unexpectedErrors));
            }
            finally
            {
                Application.logMessageReceived -= logHandler;
                LogAssert.ignoreFailingMessages = false;
            }
        }
    }
}
