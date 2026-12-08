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

                // Dismiss the initial TutorialWindow overlay (which otherwise pauses Time.timeScale to 1e-6 until input)
                var tutorialType = GetGameType("TutorialWindow");
                if (tutorialType != null)
                {
                    var tutorial = UnityEngine.Object.FindObjectOfType(tutorialType, true) as Component;
                    if (tutorial != null)
                        tutorialType.GetMethod("DismissNow", AllFlags).Invoke(tutorial, null);
                }

                // Keep unmanned cars alive during the camera/road endurance check so RoundManager does not set Time.timeScale = 0
                var vehicleEventsType = GetGameType("VehicleTriggerAndCollisionEvents");
                for (int i = 0; i < 4; i++)
                {
                    Transform pi = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { i });
                    if (pi != null)
                    {
                        var ve = pi.GetComponent(vehicleEventsType);
                        if (ve != null)
                            vehicleEventsType.GetField("infiniteLifes", AllFlags).SetValue(ve, true);
                    }
                }

                // Force-start race countdown and boost time slightly to verify continuous multi-tile automatic road extension
                Transform p0 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 0 });
                var v0 = p0.GetComponent(GetGameType("PlayerVehicleScript"));
                v0.GetType().GetField("timerStartRace", AllFlags).SetValue(v0, -1f);

                int initialTiles = (int)genType.GetProperty("TilesSpawnedCount", AllFlags).GetValue(gen);
                Assert.GreaterOrEqual(initialTiles, 2, "GenerateNewTile should pre-spawn 2 tiles ahead on start.");

                Vector3 prevPos = camNav.transform.position;
                float totalTravelled = 0f;
                int stuckWindows = 0;

                // Simulate continuous travel across multiple tiles automatically (enough distance even if RNG picks long straight tiles)
                Time.timeScale = 4f;
                float deadline = Time.realtimeSinceStartup + 18f;
                for (int step = 0; step < 38; step++)
                {
                    Assert.Less(Time.realtimeSinceStartup, deadline, $"Endurance step {step} timed out (Time.timeScale={Time.timeScale}).");
                    yield return new WaitForSeconds(0.5f);
                    Vector3 curPos = camNav.transform.position;
                    float segDist = Vector3.Distance(prevPos, curPos);
                    totalTravelled += segDist;
                    if (segDist < 0.25f) stuckWindows++;
                    Assert.Less(segDist, 30f, $"Camera teleported unexpectedly at step {step}: {segDist:F1}m.");
                    prevPos = curPos;

                    int remaining = (int)camNavType.GetProperty("RemainingCheckpoints", AllFlags).GetValue(camNav);
                    float remainingLen = (float)camNavType.GetProperty("RemainingPathLength", AllFlags).GetValue(camNav);
                    Assert.Greater(remaining, 0, $"Camera checkpoints ran empty at step {step}!");
                    Assert.Greater(remainingLen, 40f, $"Remaining road look-ahead dropped too low ({remainingLen:F1}m) at step {step}!");
                }
                Time.timeScale = 1f;

                int finalTiles = (int)genType.GetProperty("TilesSpawnedCount", AllFlags).GetValue(gen);
                Assert.GreaterOrEqual(finalTiles, initialTiles + 3, $"Road should automatically spawn multiple new tiles as camera advances (start={initialTiles}, end={finalTiles}).");
                Assert.Greater(totalTravelled, 80f, $"Camera should travel continuously across multiple road tiles (travelled {totalTravelled:F1}m).");
                Assert.AreEqual(0, stuckWindows, "Camera must never stall on any window during continuous travel.");

                Assert.IsEmpty(unexpectedErrors, "Unexpected errors in Camera/Road regression test:\n" + string.Join("\n---\n", unexpectedErrors));
            }
            finally
            {
                Application.logMessageReceived -= logHandler;
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator FirstSpawn_PlacesAllFourCarsAtOriginalGridPositionsFacingForward()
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
                yield return new WaitForFixedUpdate();

                var pmType = GetGameType("PlayersManager");
                var pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                pmType.GetField("numOfPlayers", AllFlags).SetValue(pm, 4);

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return new WaitForFixedUpdate();

                var tutType = GetGameType("TutorialWindow");
                var tut = UnityEngine.Object.FindObjectOfType(tutType, true) as Component;
                if (tut != null) tutType.GetMethod("DismissNow", AllFlags).Invoke(tut, null);

                // Let physics settle for 0.5s so any PhysX transform/rigidbody snap-back would manifest
                yield return new WaitForSeconds(0.5f);

                var initObj = GameObject.FindGameObjectWithTag("InitPos");
                Assert.IsNotNull(initObj, "InitPosManager must exist in ProceduralMapSceneTest.");

                for (int i = 0; i < 4; i++)
                {
                    Transform p = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { i });
                    Transform expected = initObj.transform.GetChild(i);

                    float horizErr = Vector2.Distance(
                        new Vector2(p.position.x, p.position.z),
                        new Vector2(expected.position.x, expected.position.z));
                    Assert.Less(horizErr, 0.75f, $"Player {i} spawned off grid: actual={p.position}, expected={expected.position}");
                    Assert.Greater(p.position.y, 0.0f, $"Player {i} fell below road at spawn: y={p.position.y}");
                    Assert.Less(p.position.y, 2.0f, $"Player {i} floating too high at spawn: y={p.position.y}");

                    float forwardDot = Vector3.Dot(p.forward, Vector3.forward);
                    Assert.Greater(forwardDot, 0.95f, $"Player {i} must face forward (+Z), actual forward={p.forward} rot={p.eulerAngles}");
                }

                Assert.IsEmpty(unexpectedErrors, "Unexpected errors in FirstSpawn test:\n" + string.Join("\n---\n", unexpectedErrors));
            }
            finally
            {
                Application.logMessageReceived -= logHandler;
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator FinishRound_RestartToLobby_DoesNotDuplicateSameControllerToSecondPlayer()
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
                _virtualGamepad = UnityEngine.InputSystem.InputSystem.AddDevice<Gamepad>();
                Assert.IsNotNull(_virtualGamepad);
                int gpId = _virtualGamepad.deviceId;

                // Seed worst-case stale duplicate PlayerPrefs (P0 and P1 both pointing at gpId)
                PlayerPrefs.SetInt("PlayerInputData0", gpId);
                PlayerPrefs.SetInt("PlayerInputData1", gpId);
                PlayerPrefs.SetInt("PlayerInputData2", -1);
                PlayerPrefs.SetInt("PlayerInputData3", -1);

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;
                yield return null;

                var pmType = GetGameType("PlayersManager");
                var pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                var piType = GetGameType("PlayerInputs");
                var inputSysType = GetGameType("InputSystem");
                var lobbyInputSys = GameObject.FindGameObjectWithTag("InputSystem").GetComponent(inputSysType);

                Transform p0 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 0 });
                Transform p1 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 1 });
                var pi0 = p0.GetComponent(piType);
                var pi1 = p1.GetComponent(piType);

                Assert.IsTrue((bool)piType.GetMethod("Inited", AllFlags).Invoke(pi0, null), "Player 0 should claim the gamepad.");
                Assert.IsFalse((bool)piType.GetMethod("Inited", AllFlags).Invoke(pi1, null), "Player 1 must NOT claim the same gamepad as Player 0.");
                Assert.AreEqual(-1, PlayerPrefs.GetInt("PlayerInputData1", -1), "Stale duplicate PlayerInputData1 must be cleared to -1.");

                // Trying to register the same gamepad again in lobby must return null
                object dupLobby = inputSysType.GetMethod("TryRegisterActiveDevice", AllFlags).Invoke(lobbyInputSys, new object[] { _virtualGamepad });
                Assert.IsNull(dupLobby, "Same gamepad must never register twice in lobby.");

                // Enter arena (new InputSystem instance) and verify same gamepad is STILL blocked from registering on Player 1
                pmType.GetField("numOfPlayers", AllFlags).SetValue(pm, 4);
                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return null;

                var arenaInputSys = GameObject.FindGameObjectWithTag("InputSystem").GetComponent(inputSysType);
                object dupArena = inputSysType.GetMethod("TryRegisterActiveDevice", AllFlags).Invoke(arenaInputSys, new object[] { _virtualGamepad });
                Assert.IsNull(dupArena, "Fresh scene InputSystem must still recognize gamepad already owned by persisted Player 0.");
                Assert.IsFalse((bool)piType.GetMethod("Inited", AllFlags).Invoke(pi1, null), "Unjoined Player 1 must remain uninitialized in arena.");

                // Clean up PlayerPrefs
                for (int i = 0; i < 4; i++) PlayerPrefs.SetInt("PlayerInputData" + i, -1);

                Assert.IsEmpty(unexpectedErrors, "Unexpected errors in DuplicateController regression test:\n" + string.Join("\n---\n", unexpectedErrors));
            }
            finally
            {
                for (int i = 0; i < 4; i++) PlayerPrefs.SetInt("PlayerInputData" + i, -1);
                Application.logMessageReceived -= logHandler;
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator SmartCpuBots_FollowProceduralRoadForwardWithoutErrors()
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

                var vehicleType = GetGameType("PlayerVehicleScript");
                for (int i = 0; i < 4; i++)
                {
                    Transform pi = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { i });
                    var vs = pi.GetComponent(vehicleType);
                    vehicleType.GetField("iaEnabled", AllFlags).SetValue(vs, true);
                }

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return new WaitForFixedUpdate();

                var tutType = GetGameType("TutorialWindow");
                var tut = UnityEngine.Object.FindObjectOfType(tutType, true) as Component;
                if (tut != null) tutType.GetMethod("DismissNow", AllFlags).Invoke(tut, null);

                // Force race start immediately on all 4 CPU bots
                Vector3[] startPositions = new Vector3[4];
                for (int i = 0; i < 4; i++)
                {
                    Transform pi = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { i });
                    var vs = pi.GetComponent(vehicleType);
                    vehicleType.GetField("timerStartRace", AllFlags).SetValue(vs, -1f);
                    startPositions[i] = pi.position;
                }

                // Simulate 4.5s of live CPU racing at 2x speed
                Time.timeScale = 2f;
                yield return new WaitForSeconds(4.5f);
                Time.timeScale = 1f;

                int botsAdvancedForward = 0;
                for (int i = 0; i < 4; i++)
                {
                    Transform pi = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { i });
                    float distFromStart = Vector3.Distance(startPositions[i], pi.position);
                    if (distFromStart > 12f && pi.position.z > startPositions[i].z + 8f)
                        botsAdvancedForward++;
                }

                Assert.GreaterOrEqual(botsAdvancedForward, 3, $"At least 3/4 smart CPU bots should drive cleanly forward down the road (got {botsAdvancedForward}/4).");
                Assert.IsEmpty(unexpectedErrors, "Unexpected errors in SmartCpuBots test:\n" + string.Join("\n---\n", unexpectedErrors));
            }
            finally
            {
                Time.timeScale = 1f;
                Application.logMessageReceived -= logHandler;
                LogAssert.ignoreFailingMessages = false;
            }
        }
    }
}
