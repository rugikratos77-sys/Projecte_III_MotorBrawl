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
                Assert.IsTrue(GameModeConfig.IsToiletArena, "Lobby toggle button should cycle from Derby Arena to Toilet Arena.");
                uiType.GetMethod("OnToggleMapTypeClicked", AllFlags).Invoke(lobbyUi, null);
                Assert.IsTrue(GameModeConfig.IsFallingPlatformsArena, "Lobby toggle button should cycle from Toilet Arena to Falling Platforms.");
                uiType.GetMethod("OnToggleMapTypeClicked", AllFlags).Invoke(lobbyUi, null);
                Assert.IsTrue(GameModeConfig.IsVolcanoArena, "Lobby toggle button should cycle to Volcano Crater.");
                uiType.GetMethod("OnToggleMapTypeClicked", AllFlags).Invoke(lobbyUi, null);
                Assert.IsTrue(GameModeConfig.IsIceArena, "Lobby toggle button should cycle to Ice Glacier.");
                uiType.GetMethod("OnToggleMapTypeClicked", AllFlags).Invoke(lobbyUi, null);
                Assert.IsTrue(GameModeConfig.IsRooftopArena, "Lobby toggle button should cycle to Neon Rooftop.");
                uiType.GetMethod("OnToggleMapTypeClicked", AllFlags).Invoke(lobbyUi, null);
                Assert.IsTrue(GameModeConfig.IsPirateArena, "Lobby toggle button should cycle to Pirate Galleon.");
                uiType.GetMethod("OnToggleMapTypeClicked", AllFlags).Invoke(lobbyUi, null);
                Assert.IsTrue(GameModeConfig.IsBuilderArena, "F-246: Lobby toggle button should cycle to Creative Arena.");
                uiType.GetMethod("OnToggleMapTypeClicked", AllFlags).Invoke(lobbyUi, null);
                Assert.IsTrue(GameModeConfig.IsFryingPanArena, "F-249: Lobby toggle button should cycle to Frying Pan.");
                uiType.GetMethod("OnToggleMapTypeClicked", AllFlags).Invoke(lobbyUi, null);
                Assert.IsTrue(GameModeConfig.IsPoolTableArena, "F-249: Lobby toggle button should cycle to Pool Table.");
                uiType.GetMethod("OnToggleMapTypeClicked", AllFlags).Invoke(lobbyUi, null);
                Assert.IsTrue(GameModeConfig.IsSoccerArena, "F-252: Lobby toggle button should cycle to Soccer Stadium.");
                uiType.GetMethod("OnToggleMapTypeClicked", AllFlags).Invoke(lobbyUi, null);
                Assert.IsTrue(GameModeConfig.IsNukeDeskArena, "F-253: Lobby toggle button should cycle to Nuke Desk.");
                uiType.GetMethod("OnToggleMapTypeClicked", AllFlags).Invoke(lobbyUi, null);
                Assert.IsTrue(GameModeConfig.IsRandomMapEnabled, "F-241: Lobby toggle button should cycle to Random Map.");
                uiType.GetMethod("OnToggleMapTypeClicked", AllFlags).Invoke(lobbyUi, null);
                Assert.IsFalse(GameModeConfig.IsRandomMapEnabled, "Lobby toggle button should exit Random Map back to Road Mode.");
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

        [UnityTest]
        public IEnumerator DerbyArena_DisablesTopColliderAndCamLimits_SoCarsMoveFreelyInUpperArena()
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

                // 1. Verify TopCollider and CamLimits are disabled in Derby Arena (F-011)
                Assert.AreEqual(0, GameObject.FindGameObjectsWithTag("TopCollider").Length,
                    "All TopCollider objects must be inactive in Derby Arena so cars are not pushed back in the upper half.");
                Assert.AreEqual(0, GameObject.FindGameObjectsWithTag("CamLimit").Length,
                    "All CamLimit objects must be inactive in Derby Arena.");

                GameObject targetObj = GameObject.FindGameObjectWithTag("CameraObjective");
                Assert.IsNotNull(targetObj);
                Transform camLimitsGroup = targetObj.transform.Find("CamLimits");
                if (camLimitsGroup != null)
                    Assert.IsFalse(camLimitsGroup.gameObject.activeInHierarchy, "Target/CamLimits must be disabled in Derby Arena.");

                // 2. Place a car in the superior/north half (z=+11.5, right where TopCollider used to sit!) facing +Z
                //    with race started and drive forward using real vehicle controls -> must move freely forward!
                Transform p0 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 0 });
                var pvType = GetGameType("PlayerVehicleScript");
                var iaType = GetGameType("IA");
                var inputsType = GetGameType("PlayerInputs");

                Component pv = p0.GetComponent(pvType);
                Component ia = p0.GetComponent(iaType);
                Component inp = p0.GetComponent(inputsType);

                pvType.GetField("timerStartRace", AllFlags).SetValue(pv, -1f);
                pvType.GetField("raceStarted", AllFlags).SetValue(pv, true);
                pvType.GetField("startAcceleration", AllFlags).SetValue(pv, true);
                pvType.GetField("iaEnabled", AllFlags).SetValue(pv, false);
                iaType.GetField("parsecEnabled", AllFlags).SetValue(ia, true);

                object parsecP = inputsType.GetField("parsecP", AllFlags).GetValue(inp);
                parsecP.GetType().GetField("forward", AllFlags).SetValue(parsecP, true);
                inputsType.GetField("parsecP", AllFlags).SetValue(inp, parsecP);

                Rigidbody rb = p0.GetComponent<Rigidbody>();
                p0.position = new Vector3(0f, 1.0f, 11.5f);
                p0.rotation = Quaternion.identity;
                rb.velocity = new Vector3(0f, 0f, 6f);

                float startZ = p0.position.z;
                yield return new WaitForSeconds(0.45f);

                bool grounded = (bool)pvType.GetField("touchingGround", AllFlags).GetValue(pv);
                float curMaxSpd = (float)pvType.GetField("vehicleMaxSpeed", AllFlags).GetValue(pv);
                float curAccel = (float)pvType.GetField("vehicleAcceleration", AllFlags).GetValue(pv);
                bool curDashCol = (bool)pvType.GetField("dashCollided", AllFlags).GetValue(pv);
                bool curRaceStarted = (bool)pvType.GetField("raceStarted", AllFlags).GetValue(pv);
                float curTimerStart = (float)pvType.GetField("timerStartRace", AllFlags).GetValue(pv);
                Assert.IsTrue(grounded, "Car wheels must stay grounded on the circular DerbyArenaDeck in the upper half.");
                Assert.Greater(p0.position.z, startZ + 2.5f,
                    $"Car in the superior/north half of Derby Arena must drive forward freely without TopCollider pushback (pos={p0.position}, vel={rb.velocity}, maxSpd={curMaxSpd:F2}, accel={curAccel:F2}, dashCol={curDashCol}, race={curRaceStarted}, timer={curTimerStart:F2}, ts={Time.timeScale:F2}).");
                Assert.Greater(rb.velocity.z, 5f,
                    "Car forward velocity in upper Derby Arena must accelerate cleanly without stall or reversal.");
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator DerbyArena_DynamicCameraFollowsCentroidAndZooms_WithSpectacularStadiumAndChaosEvents()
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
                Time.timeScale = 1f;

                var derbyType = GetGameType("MotorBrawl.Derby.DerbyArenaManager");
                Component derby = UnityEngine.Object.FindObjectOfType(derbyType, true) as Component;
                Assert.IsNotNull(derby);

                // 1. Verify spectacular stadium landmarks exist & F-025 floor boost pads are removed + 4 players spawn at all 4 diagonal corners!
                Assert.IsNotNull(GameObject.Find("DerbyRimEnergyRing"), "Glowing cliff rim energy ring must exist.");
                Assert.IsNotNull(GameObject.Find("DerbyThrusterHalo"), "Floating under-stadium thruster halo must exist.");
                Assert.IsNull(GameObject.Find("DerbyBoostPad_0"), "F-025: Annoying floor turbo boost pads must be removed from Derby Arena.");
                Assert.IsNotNull(GameObject.Find("DerbyCornerBumper_0"), "Permanent Derby Cardinal Tire Barriers must exist.");
                Assert.IsNotNull(GameObject.Find("DerbySpotlightCone_0"), "Sweeping stadium floodlight cones must exist.");
                Assert.IsNotNull(GameObject.Find("DerbySweeperPivot"), "Retractable Spinning Sweeper rig must exist.");

                // F-039: Every DerbyVillageHouse_* on the coastal terraces must be a real full 3D building, NEVER a standalone door!
                int villageHouseCount = 0;
                foreach (MeshRenderer mr in UnityEngine.Object.FindObjectsOfType<MeshRenderer>(true))
                {
                    if (mr == null || !mr.gameObject.name.StartsWith("DerbyVillageHouse_")) continue;
                    villageHouseCount++;
                    Vector3 bSize = mr.bounds.size;
                    float minHoriz = Mathf.Min(bSize.x, bSize.z);
                    Assert.GreaterOrEqual(minHoriz, 1.8f,
                        $"F-039: {mr.gameObject.name} looks like a flat standalone door/sub-part (bounds={bSize}), expected a full building!");
                    Assert.GreaterOrEqual(bSize.y, 1.6f,
                        $"F-039: {mr.gameObject.name} height too small for a full building (bounds={bSize}).");
                }
                Assert.Greater(villageHouseCount, 0, "F-039: Derby coastal terraces must spawn real full village buildings.");

                // F-025: Verify all 4 players spawned in the 4 distinct diagonal corners of the Derby map!
                var quadrants = new System.Collections.Generic.HashSet<int>();
                for (int i = 0; i < 4; i++)
                {
                    Transform p = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { i });
                    float distFromCenter = DerbyArenaEngine.DistanceFromCenterXZ(p.position, Vector3.zero);
                    Assert.GreaterOrEqual(distFromCenter, 20f,
                        $"F-025: Player {i} must spawn out in a Derby corner (dist={distFromCenter:F1}).");
                    int q = (p.position.x >= 0f ? 1 : 0) + (p.position.z >= 0f ? 2 : 0);
                    quadrants.Add(q);
                }
                Assert.AreEqual(4, quadrants.Count, "F-025: All 4 players must occupy all 4 distinct diagonal corners on first spawn.");

                // Freeze car physics briefly so we can deterministically verify dynamic centroid + auto-zoom camera
                for (int i = 0; i < 4; i++)
                {
                    Transform p = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { i });
                    Rigidbody rb = p.GetComponent<Rigidbody>();
                    if (rb != null) rb.isKinematic = true;
                }

                // 2. Cluster all 4 cars in the northeast quadrant -> CameraObjective must smoothly track northeast centroid & zoom IN!
                Vector3[] clusterPos =
                {
                    new Vector3(10f, 1.3f, 8f),
                    new Vector3(12f, 1.3f, 10f),
                    new Vector3(11f, 1.3f, 9f),
                    new Vector3(9.5f, 1.3f, 10.5f)
                };
                for (int i = 0; i < 4; i++)
                {
                    Transform p = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { i });
                    p.position = clusterPos[i];
                }

                yield return new WaitForSeconds(0.55f);

                GameObject camObj = GameObject.FindGameObjectWithTag("CameraObjective");
                Assert.IsNotNull(camObj);
                Assert.Greater(camObj.transform.position.x, 4.5f, "Derby camera must follow active players' centroid X instead of staying fixed at 0.");
                Assert.Greater(camObj.transform.position.z, 3.5f, "Derby camera must follow active players' centroid Z instead of staying fixed at 0.");
                Vector3 tightOffset = (Vector3)derbyType.GetProperty("CurrentCameraOffset", AllFlags).GetValue(derby);

                // 3. Spread all 4 cars to opposite sides of the arena -> Camera must zoom OUT smoothly!
                Vector3[] widePos =
                {
                    new Vector3(-24f, 1.3f, -18f),
                    new Vector3(24f, 1.3f, 18f),
                    new Vector3(-22f, 1.3f, 20f),
                    new Vector3(22f, 1.3f, -20f)
                };
                for (int i = 0; i < 4; i++)
                {
                    Transform p = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { i });
                    p.position = widePos[i];
                }

                yield return new WaitForSeconds(0.55f);

                Vector3 wideOffset = (Vector3)derbyType.GetProperty("CurrentCameraOffset", AllFlags).GetValue(derby);
                Assert.Greater(wideOffset.y, tightOffset.y + 4.5f,
                    $"Derby camera must dynamically zoom out when players spread wide (tightY={tightOffset.y:F1}, wideY={wideOffset.y:F1}).");

                // 4. Verify live Chaos Events trigger cleanly (SpinningSweeper, BoxFrenzy, TurboOverdrive)
                MethodInfo triggerChaos = derbyType.GetMethod("TriggerChaosEvent", AllFlags);
                int boxesBeforeFrenzy = (int)derbyType.GetProperty("SpawnedBoxesCount", AllFlags).GetValue(derby);
                triggerChaos.Invoke(derby, new object[] { DerbyChaosEventType.BoxFrenzy });
                yield return null;
                int boxesAfterFrenzy = (int)derbyType.GetProperty("SpawnedBoxesCount", AllFlags).GetValue(derby);
                Assert.GreaterOrEqual(boxesAfterFrenzy, boxesBeforeFrenzy + 4, "Box Frenzy event must spawn a wave of modifier boxes.");

                triggerChaos.Invoke(derby, new object[] { DerbyChaosEventType.TurboOverdrive });
                yield return null;
                Assert.IsTrue((bool)derbyType.GetProperty("IsTurboOverdriveActive", AllFlags).GetValue(derby));

                triggerChaos.Invoke(derby, new object[] { DerbyChaosEventType.SpinningSweeper });
                yield return null;
                Assert.AreEqual(DerbyChaosEventType.SpinningSweeper, derbyType.GetProperty("ActiveChaosEvent", AllFlags).GetValue(derby));
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator DerbyArena_ExaggeratesCarHandlingAndItemsInDerbyOnly_WithoutChangingRoadMode()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                var pmType = GetGameType("PlayersManager");
                var pvType = GetGameType("PlayerVehicleScript");
                var shockType = GetGameType("MotorBrawl.Modifiers.ShockwaveModifier");
                var gravType = GetGameType("MotorBrawl.Modifiers.GravityChaosModifier");

                // --- 1. Measure baseline Road Mode vehicle stats & item ranges ---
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
                yield return new WaitForFixedUpdate();

                Transform roadP0 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pmRoad, new object[] { 0 });
                Transform roadP1 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pmRoad, new object[] { 1 });
                Component roadPv = roadP0.GetComponent(pvType);

                float roadMaxSpeed = (float)pvType.GetField("baseMaxSpeed", AllFlags).GetValue(roadPv);
                float roadAccel = (float)pvType.GetField("vehicleAcceleration", AllFlags).GetValue(roadPv);
                float roadTorque = (float)pvType.GetField("vehicleTorque", AllFlags).GetValue(roadPv);
                float roadMaxTorque = (float)pvType.GetField("vehicleMaxTorque", AllFlags).GetValue(roadPv);

                // In Road Mode, Shockwave radius is 7.5m -> rival at 10.5m is OUT OF RANGE
                roadP0.position = new Vector3(0f, 1.5f, 0f);
                roadP1.position = new Vector3(10.5f, 1.5f, 0f);
                Component roadShock = roadP0.GetComponent(shockType) ?? roadP0.gameObject.AddComponent(shockType);
                int roadPushed = (int)shockType.GetMethod("Activate", AllFlags).Invoke(roadShock, null);
                Assert.AreEqual(0, roadPushed, "Road Mode Shockwave must remain at its tight 7.5m range.");

                // --- 2. Load Derby Arena & verify exaggerated Derby-only vehicle stats & item ranges ---
                UnityEngine.Object.Destroy(pmRoad.gameObject);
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
                yield return new WaitForFixedUpdate();

                Transform derbyP0 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pmDerby, new object[] { 0 });
                Transform derbyP1 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pmDerby, new object[] { 1 });
                Component derbyPv = derbyP0.GetComponent(pvType);

                float derbyMaxSpeed = (float)pvType.GetField("baseMaxSpeed", AllFlags).GetValue(derbyPv);
                float derbyAccel = (float)pvType.GetField("vehicleAcceleration", AllFlags).GetValue(derbyPv);
                float derbyTorque = (float)pvType.GetField("vehicleTorque", AllFlags).GetValue(derbyPv);
                float derbyMaxTorque = (float)pvType.GetField("vehicleMaxTorque", AllFlags).GetValue(derbyPv);

                Assert.Greater(derbyMaxSpeed, roadMaxSpeed * 1.10f, "Derby cars must have higher top speed than Road Mode.");
                Assert.Less(derbyMaxSpeed, roadMaxSpeed * 1.25f, "F-017: Derby top speed must remain controllable.");
                Assert.Greater(derbyAccel, roadAccel * 1.18f, "Derby cars must accelerate faster than Road Mode.");
                Assert.Greater(derbyTorque, roadTorque * 1.22f, "Derby cars must have snappier turning torque than Road Mode.");
                Assert.Greater(derbyMaxTorque, roadMaxTorque * 1.18f, "Derby cars must allow tighter high-speed turn rate than Road Mode.");

                // In Derby Arena, Shockwave expands to ~11.1m -> rival at 10.5m IS BLASTED!
                derbyP0.position = new Vector3(0f, 1.5f, 0f);
                derbyP1.position = new Vector3(10.5f, 1.5f, 0f);
                Component derbyShock = derbyP0.GetComponent(shockType) ?? derbyP0.gameObject.AddComponent(shockType);
                int derbyPushed = (int)shockType.GetMethod("Activate", AllFlags).Invoke(derbyShock, null);
                Assert.GreaterOrEqual(derbyPushed, 1, "Derby Shockwave must have wider range and blast rival at 10.5m.");

                // In Derby Arena, Black Hole expands from 5.0m (Road) to 8.75m (Derby 1.75x) -> rival at 7.5m IS CAUGHT!
                derbyP0.position = new Vector3(0f, 1.5f, 0f);
                derbyP1.position = new Vector3(7.5f, 1.5f, 0f);
                derbyP1.GetComponent<Rigidbody>().velocity = Vector3.zero;
                Physics.SyncTransforms();
                Component derbyGrav = derbyP0.GetComponent(gravType) ?? derbyP0.gameObject.AddComponent(gravType);
                object sing = gravType.GetMethod("Activate", AllFlags).Invoke(derbyGrav, new object[] { null, (int?)42 });
                Assert.IsNotNull(sing);
                int caught = (int)sing.GetType().GetProperty("CaughtTargetCount", AllFlags).GetValue(sing);
                float singRadius = (float)sing.GetType().GetProperty("PullRadius", AllFlags).GetValue(sing);
                Assert.Greater(singRadius, GravityChaosEngine.DefaultPullRadius * 1.5f,
                    $"Derby Black Hole radius must be wider than Road Mode's 5m, got {singRadius:F2}.");
                Assert.GreaterOrEqual(caught, 1,
                    $"Derby Black Hole must catch rival at 7.5m (singRadius={singRadius:F2}, isDerby={GameModeConfig.IsDerbyArena}).");
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator DerbyArena_SpawnsAbundantFrequentBoxes_AndAppliesSmashBrosCarKnockback()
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
                Time.timeScale = 1f;

                var derbyType = GetGameType("MotorBrawl.Derby.DerbyArenaManager");
                Component derby = UnityEngine.Object.FindObjectOfType(derbyType, true) as Component;
                Assert.IsNotNull(derby);

                // 1. F-014: Verify Derby Arena starts packed with >= 8 boxes and spawns more rapidly!
                int initialBoxes = (int)derbyType.GetProperty("SpawnedBoxesCount", AllFlags).GetValue(derby);
                Assert.GreaterOrEqual(initialBoxes, DerbyArenaEngine.StarterBoxCount,
                    $"Derby Arena must start with >= {DerbyArenaEngine.StarterBoxCount} boxes (got {initialBoxes}).");

                yield return new WaitForSeconds(1.5f);
                int afterBoxes = (int)derbyType.GetProperty("SpawnedBoxesCount", AllFlags).GetValue(derby);
                Assert.Greater(afterBoxes, initialBoxes,
                    $"Derby Arena must continuously spawn additional boxes rapidly (initial={initialBoxes}, after 1.5s={afterBoxes}).");

                // 2. F-015: Verify Smash Bros car-on-car launch + knockback stun actually sends victim flying across the arena!
                Transform p0 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 0 });
                Transform p1 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 1 });
                var pvType = GetGameType("PlayerVehicleScript");
                Component pv1 = p1.GetComponent(pvType);
                Rigidbody rb0 = p0.GetComponent<Rigidbody>();
                Rigidbody rb1 = p1.GetComponent<Rigidbody>();

                // Disable AI on all cars and park P2/P3 away from the collision lane so Smash physics test is clean & deterministic
                Transform p2 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 2 });
                Transform p3 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 3 });
                foreach (Transform pt in new[] { p0, p1, p2, p3 })
                {
                    if (pt == null) continue;
                    Component pvC = pt.GetComponent(pvType);
                    pvType.GetField("iaEnabled", AllFlags).SetValue(pvC, false);
                    pvType.GetField("raceStarted", AllFlags).SetValue(pvC, true);
                    pvType.GetField("startAcceleration", AllFlags).SetValue(pvC, true);
                }
                if (p2 != null) { p2.position = new Vector3(-14f, 1.1f, -14f); p2.GetComponent<Rigidbody>().velocity = Vector3.zero; }
                if (p3 != null) { p3.position = new Vector3(-14f, 1.1f, 14f); p3.GetComponent<Rigidbody>().velocity = Vector3.zero; }

                // Line up P0 charging East (+X) at 22 m/s directly into stationary P1 at x=+4.5
                p0.position = new Vector3(0f, 1.1f, 0f);
                p0.rotation = Quaternion.LookRotation(Vector3.right, Vector3.up);
                p1.position = new Vector3(4.5f, 1.1f, 0f);
                p1.rotation = Quaternion.identity;
                rb0.velocity = new Vector3(22f, 0f, 0f);
                rb1.velocity = Vector3.zero;
                Physics.SyncTransforms();

                float peakVictimSpeedX = 0f;
                float peakVictimStun = 0f;
                float peakVictimX = p1.position.x;
                float startVictimX = p1.position.x;
                for (int step = 0; step < 30; step++)
                {
                    yield return new WaitForFixedUpdate();
                    if (rb1.velocity.x > peakVictimSpeedX) peakVictimSpeedX = rb1.velocity.x;
                    if (p1.position.x > peakVictimX) peakVictimX = p1.position.x;
                    float st = (float)pvType.GetProperty("DerbyKnockbackStunRemaining", AllFlags).GetValue(pv1);
                    if (st > peakVictimStun) peakVictimStun = st;
                }

                Assert.Greater(peakVictimSpeedX, 15f,
                    $"Smash Bros Derby collision must launch stationary rival strongly forward (peakVx={peakVictimSpeedX:F2}, peakX={peakVictimX:F1}, endPos={p1.position}).");
                Assert.Greater(peakVictimStun, 0.20f,
                    $"Smash Bros Derby hit must apply flight stun so wheel grip doesn't brake launch (peakStun={peakVictimStun:F2}).");
                Assert.Greater(peakVictimX, startVictimX + 6f,
                    $"Launched rival must genuinely fly across the Derby Arena (startX={startVictimX:F1}, peakX={peakVictimX:F1}, endX={p1.position.x:F1}).");
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator DerbyArena_ItemBoxesKeepSpawningContinuouslyAfterManyPickups_AndUsesRoadModeArtStyle()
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
                Time.timeScale = 1f;

                var derbyType = GetGameType("MotorBrawl.Derby.DerbyArenaManager");
                var boxType = GetGameType("BoxModifierScript");
                Component derby = UnityEngine.Object.FindObjectOfType(derbyType, true) as Component;
                Assert.IsNotNull(derby);

                // 1. F-019: Verify Road-Mode Mediterranean art direction (WorldToonCel tarmac, StylizedGrass meadow valley,
                //    48 racing curbs, and real LowPolyMegapolis village houses with zero colliders!)
                GameObject overlay = GameObject.Find("DerbyArenaSurfaceOverlay");
                Assert.IsNotNull(overlay);
                Material overlayMat = overlay.GetComponent<MeshRenderer>().sharedMaterial;
                Assert.IsNotNull(overlayMat);
                Assert.AreEqual("MotorBrawl/URP/WorldToonCel", overlayMat.shader.name,
                    "Derby Arena surface must use Road Mode's WorldToonCel shader instead of generic debug Lit.");

                GameObject valley = GameObject.Find("DerbyStylizedMeadowValley");
                Assert.IsNotNull(valley, "Sunlit Road-Mode meadow valley must exist beneath the Derby cliff.");
                Assert.IsNull(valley.GetComponent<Collider>(), "Scenic valley must have ZERO colliders so cliff falls work.");
                Assert.AreEqual("MotorBrawl/URP/StylizedGrass", valley.GetComponent<MeshRenderer>().sharedMaterial.shader.name,
                    "Valley must use Road Mode's StylizedGrass shader.");

                GameObject curbs = GameObject.Find("DerbyRacingCurbs");
                Assert.IsNotNull(curbs, "Road-Mode 3D alternating red/cream racing curbs must line the Derby rim.");
                Assert.GreaterOrEqual(curbs.transform.childCount, 48);

                GameObject villageHouse = GameObject.Find("DerbyVillageHouse_0_0");
                Assert.IsNotNull(villageHouse, "Real LowPolyMegapolis village houses must frame the Derby coastal terraces.");
                Assert.AreEqual(0, villageHouse.GetComponentsInChildren<Collider>(true).Length,
                    "Scenic village houses must have zero colliders.");

                // 2. F-018: Simulate picking up > MaxActiveBoxes (20 pickups) where ONLY the child BoxModifierScript is destroyed
                //    (the exact ObjectRoll.prefab wrapper leak bug!) -> active list must clean up and keep spawning!
                MethodInfo spawnBox = derbyType.GetMethod("SpawnModifierBox", AllFlags);
                for (int round = 0; round < 3; round++)
                {
                    while ((int)derbyType.GetProperty("ActiveBoxesCount", AllFlags).GetValue(derby) < DerbyArenaEngine.MaxActiveBoxes)
                        spawnBox.Invoke(derby, null);

                    UnityEngine.Object[] liveBoxes = UnityEngine.Object.FindObjectsOfType(boxType, false);
                    Assert.GreaterOrEqual(liveBoxes.Length, 8, $"Round {round}: expected live boxes on deck.");

                    // Destroy every BoxModifierScript child (exactly as pickup does!)
                    for (int i = 0; i < liveBoxes.Length; i++)
                    {
                        Component b = liveBoxes[i] as Component;
                        if (b != null) UnityEngine.Object.Destroy(b.gameObject);
                    }
                    yield return null;
                    yield return null;

                    int remainingActive = (int)derbyType.GetProperty("ActiveBoxesCount", AllFlags).GetValue(derby);
                    Assert.Less(remainingActive, DerbyArenaEngine.MaxActiveBoxes,
                        $"Round {round}: picked-up ObjectRoll wrappers must NOT clog ActiveBoxesCount (got {remainingActive}).");
                }

                int countBeforeWait = (int)derbyType.GetProperty("SpawnedBoxesCount", AllFlags).GetValue(derby);
                yield return new WaitForSeconds(1.25f);
                int countAfterWait = (int)derbyType.GetProperty("SpawnedBoxesCount", AllFlags).GetValue(derby);
                Assert.Greater(countAfterWait, countBeforeWait,
                    $"Derby Arena must keep spawning new item boxes continuously after >20 pickups (before={countBeforeWait}, after={countAfterWait}).");
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator DerbyArena_DirectionalItemThrowsFollowCameraLookingDirection_EvenWhenCarFacesBackwards()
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
                pmType.GetField("numOfPlayers", AllFlags).SetValue(pm, 2);

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();

                var tutType = GetGameType("TutorialWindow");
                var tut = UnityEngine.Object.FindObjectOfType(tutType, true) as Component;
                if (tut != null) tutType.GetMethod("DismissNow", AllFlags).Invoke(tut, null);
                Time.timeScale = 1f;

                Transform p0 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 0 });
                var pvType = GetGameType("PlayerVehicleScript");
                var rmgType = GetGameType("RandomModifierGet");
                var plungerType = GetGameType("PlayerThrowPlunger");
                var piType = GetGameType("plungerInstance");

                Component pv = p0.GetComponent(pvType);
                Component rmg = p0.GetComponent(rmgType);
                Component plungerComp = p0.GetComponent(plungerType);

                // Rotate human Player 0 to face SOUTH (-Z, directly opposite the Derby camera's +Z looking direction!)
                pvType.GetField("timerStartRace", AllFlags).SetValue(pv, -1f);
                pvType.GetField("raceStarted", AllFlags).SetValue(pv, true);
                pvType.GetField("startAcceleration", AllFlags).SetValue(pv, true);
                pvType.GetField("iaEnabled", AllFlags).SetValue(pv, false);
                Rigidbody rb = p0.GetComponent<Rigidbody>();
                p0.position = new Vector3(0f, 0.65f, 0f);
                p0.rotation = Quaternion.Euler(0f, 180f, 0f);
                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                // Wait for WheelColliders to settle firmly onto the Derby deck (deterministic real ground contact!)
                yield return new WaitForSeconds(0.25f);
                p0.rotation = Quaternion.Euler(0f, 180f, 0f);
                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;

                // 1. Throw Plunger with UP input while car faces SOUTH -> must fly NORTH (+Z, camera forward), NOT south!
                object plungerEnum = Enum.Parse(rmgType.GetNestedType("ModifierTypes", AllFlags), "PLUNGER");
                rmgType.GetMethod("SetModifier", AllFlags).Invoke(rmg, new[] { plungerEnum });
                rmgType.GetField("canUseModifier", AllFlags).SetValue(rmg, true);
                rmgType.GetField("IAUp", AllFlags).SetValue(rmg, true);
                rmgType.GetField("IADown", AllFlags).SetValue(rmg, false);
                rmgType.GetField("IALeft", AllFlags).SetValue(rmg, false);
                rmgType.GetField("IARight", AllFlags).SetValue(rmg, false);
                rmgType.GetField("IAItemTrigger", AllFlags).SetValue(rmg, true);

                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();

                GameObject activePlunger = (GameObject)plungerType.GetProperty("ActivePlungerInstance", AllFlags).GetValue(plungerComp);
                Assert.IsNotNull(activePlunger, "Plunger must launch cleanly on directional input.");
                Component pi = activePlunger.GetComponent(piType);
                Vector3 plungerDir = (Vector3)piType.GetField("normalDir", AllFlags).GetValue(pi);
                Assert.Greater(plungerDir.z, 0.85f,
                    $"F-022: Pressing UP while car faces SOUTH (-Z) in Derby must throw Plunger NORTH (+Z along camera), got {plungerDir}.");

                // 2. Activate Boost with RIGHT input while car faces SOUTH -> must dash EAST (+X, camera right), NOT west!
                p0.rotation = Quaternion.Euler(0f, 180f, 0f);
                rb.velocity = Vector3.zero;
                object boostEnum = Enum.Parse(rmgType.GetNestedType("ModifierTypes", AllFlags), "BOOST");
                rmgType.GetMethod("SetModifier", AllFlags).Invoke(rmg, new[] { boostEnum });
                rmgType.GetField("canUseModifier", AllFlags).SetValue(rmg, true);
                rmgType.GetField("IAUp", AllFlags).SetValue(rmg, false);
                rmgType.GetField("IARight", AllFlags).SetValue(rmg, true);
                rmgType.GetField("IAItemTrigger", AllFlags).SetValue(rmg, true);

                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
                Assert.Greater(rb.velocity.x, 12f,
                    $"F-022: Pressing RIGHT while car faces SOUTH (-Z) in Derby must boost EAST (+X along camera right), got vel={rb.velocity}.");

                // 3. F-023: Bomb Jump (SaltoBomba) in Derby Mode must jump straight UP without moving forward!
                rmgType.GetField("IARight", AllFlags).SetValue(rmg, false);
                rmgType.GetField("IAItemTrigger", AllFlags).SetValue(rmg, false);
                p0.position = new Vector3(0f, 0.65f, 0f);
                p0.rotation = Quaternion.identity;
                rb.velocity = new Vector3(0f, 0f, 14f);
                yield return new WaitForFixedUpdate();
                var saltoType = GetGameType("SaltoBomba");
                Component saltoComp = p0.GetComponent(saltoType);
                Assert.IsNotNull(saltoComp);
                saltoType.GetField("hasJumped", AllFlags).SetValue(saltoComp, true);
                pvType.GetField("touchingGround", AllFlags).SetValue(pv, true);
                saltoType.GetMethod("Activate", AllFlags).Invoke(saltoComp, null);

                float startJumpZ = p0.position.z;
                yield return new WaitForSeconds(0.35f);
                Assert.Greater(p0.position.y, 2.2f, "F-023: Bomb Jump in Derby must still launch straight upward.");
                Assert.Less(Mathf.Abs(p0.position.z - startJumpZ), 1.0f,
                    $"F-023: Bomb Jump in Derby must NOT move forward (startZ={startJumpZ:F2}, curZ={p0.position.z:F2}).");

                // 4. F-026: Derby Bomb Jump landing blast must launch nearby rival strongly in a random direction with upward pop!
                Transform p1 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 1 });
                Component pv1 = p1.GetComponent(pvType);
                pvType.GetField("timerStartRace", AllFlags).SetValue(pv1, -1f);
                pvType.GetField("raceStarted", AllFlags).SetValue(pv1, true);
                pvType.GetField("startAcceleration", AllFlags).SetValue(pv1, true);
                Rigidbody rb1 = p1.GetComponent<Rigidbody>();
                p1.position = new Vector3(3.0f, 0.7f, 0f);
                rb1.position = p1.position;
                rb1.velocity = Vector3.zero;
                p0.position = new Vector3(0f, 0.65f, 0f);
                rb.position = p0.position;
                rb.velocity = Vector3.zero;
                Physics.SyncTransforms();
                pvType.GetField("touchingGround", AllFlags).SetValue(pv, true);
                saltoType.GetField("saltoTimer", AllFlags).SetValue(saltoComp, 0.2f);
                saltoType.GetField("explosionDone", AllFlags).SetValue(saltoComp, false);
                saltoType.GetField("saltoEnabled", AllFlags).SetValue(saltoComp, true);
                saltoType.GetMethod("SaltoUpdate", AllFlags).Invoke(saltoComp, null);

                float p1HorizSpeed = new Vector2(rb1.velocity.x, rb1.velocity.z).magnitude;
                Assert.Greater(p1HorizSpeed, 14f,
                    $"F-026/F-027: Derby Bomb Jump blast must launch nearby rival strongly in a random horizontal direction (vel={rb1.velocity}).");
                Assert.Greater(rb1.velocity.y, 10f,
                    $"F-026/F-027: Derby Bomb Jump blast must pop nearby rival upward (vel={rb1.velocity}).");

                // 5. F-027: Derby Shockwave (Force Field) must blast nearby rival with strongly amplified throw force!
                p1.position = new Vector3(3.5f, 0.7f, 0f);
                rb1.position = p1.position;
                rb1.velocity = Vector3.zero;
                Physics.SyncTransforms();
                var shockType = GetGameType("MotorBrawl.Modifiers.ShockwaveModifier");
                Component shockComp = p0.GetComponent(shockType) ?? p0.gameObject.AddComponent(shockType);
                int pushed = (int)shockType.GetMethod("Activate", AllFlags).Invoke(shockComp, null);
                Assert.GreaterOrEqual(pushed, 1, "F-027: Derby Shockwave must hit nearby rival.");
                float shockHoriz = new Vector2(rb1.velocity.x, rb1.velocity.z).magnitude;
                Assert.Greater(shockHoriz, 24f,
                    $"F-027: Amplified Derby Shockwave throw speed must exceed 24 m/s at close range (got {shockHoriz:F1}, vel={rb1.velocity}).");

                // 6. F-029: Warning signs must NEVER spawn in Derby Mode!
                var warnMgrType = GetGameType("MapWarningObstacle");
                var warnInstType = GetGameType("MapWarningInstance");
                Component warnMgr = UnityEngine.Object.FindObjectOfType(warnMgrType, true) as Component;
                if (warnMgr != null)
                {
                    warnMgrType.GetMethod("InstantiateWarning", new[] { typeof(Vector3), typeof(float) })
                        .Invoke(warnMgr, new object[] { Vector3.zero, 2f });
                }
                Assert.AreEqual(0, UnityEngine.Object.FindObjectsOfType(warnInstType, true).Length,
                    "F-029: Warning signs must not spawn in Derby Mode.");

                // 7. F-030: Derby Spatula must fling a nearby rival a huge distance with upward pop!
                p1.position = new Vector3(0f, 0.7f, 2.2f);
                rb1.position = p1.position;
                rb1.velocity = Vector3.zero;
                p0.position = new Vector3(0f, 0.65f, 0f);
                rb.position = p0.position;
                Physics.SyncTransforms();
                var spatIgnType = GetGameType("SpatulaIgnition");
                Component spatIgn = p0.GetComponentInChildren(spatIgnType, true);
                if (spatIgn != null)
                {
                    spatIgn.transform.GetChild(0).position = p0.position + new Vector3(0f, 0.5f, 1.5f);
                    spatIgnType.GetMethod("ThrowPlayer", AllFlags).Invoke(spatIgn, null);
                    float spatHoriz = new Vector2(rb1.velocity.x, rb1.velocity.z).magnitude;
                    Assert.GreaterOrEqual(spatHoriz, 32f,
                        $"F-030: Derby Spatula must fling nearby rival a long horizontal distance (got {spatHoriz:F1}, vel={rb1.velocity}).");
                    Assert.GreaterOrEqual(rb1.velocity.y, 18f,
                        $"F-030: Derby Spatula must launch nearby rival high in the air (vel={rb1.velocity}).");
                }
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F040_DerbySteering_CarTurnsCrisplySetsFrontWheelSteerAngleAndRedirectsVelocityWhileCoasting()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                GameModeConfig.CurrentMode = MatchMode.Deathmatch;
                GameModeConfig.CurrentMapType = ArenaMapType.DerbyArena;
                GameModeConfig.AiPlayerCount = 0;

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                var pmType = GetGameType("PlayersManager");
                var pvType = GetGameType("PlayerVehicleScript");
                var pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                pmType.GetField("numOfPlayers", AllFlags).SetValue(pm, 1);

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();

                var tutType = GetGameType("TutorialWindow");
                var tut = UnityEngine.Object.FindObjectOfType(tutType, true) as Component;
                if (tut != null) tutType.GetMethod("DismissNow", AllFlags).Invoke(tut, null);
                Time.timeScale = 1f;

                Transform p0 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 0 });
                Component pv = p0.GetComponent(pvType);
                Rigidbody rb = p0.GetComponent<Rigidbody>();
                var inputsType = GetGameType("PlayerInputs");
                MonoBehaviour pInputs = p0.GetComponent(inputsType) as MonoBehaviour;
                Assert.IsNotNull(pv);
                Assert.IsNotNull(rb);
                Assert.IsNotNull(pInputs);

                // Place car cleanly at Derby center facing +Z with race started and drive through real FixedUpdate -> vehicleMovement()!
                p0.position = new Vector3(0f, 0.7f, 0f);
                p0.rotation = Quaternion.identity;
                rb.position = p0.position;
                rb.rotation = p0.rotation;
                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.constraints = RigidbodyConstraints.None;
                Physics.SyncTransforms();

                pInputs.enabled = false; // Freeze UpdateInputs so test drives exact forward/right values through real FixedUpdate
                FieldInfo fFwd = inputsType.GetField("forward", AllFlags);
                FieldInfo fBack = inputsType.GetField("backward", AllFlags);
                FieldInfo fLeft = inputsType.GetField("left", AllFlags);
                FieldInfo fRight = inputsType.GetField("right", AllFlags);

                pvType.GetField("raceStarted", AllFlags).SetValue(pv, true);
                pvType.GetField("startAcceleration", AllFlags).SetValue(pv, true);
                pvType.GetField("touchingGround", AllFlags).SetValue(pv, true);

                // 1. Accelerate + steer right for 25 fixed frames (~0.5s) -> car must carve crisply right (> 45 deg),
                //    front WheelColliders must actively steer, and velocity must follow the turned heading!
                fFwd.SetValue(pInputs, 1f);
                fBack.SetValue(pInputs, 0f);
                fLeft.SetValue(pInputs, 0f);
                fRight.SetValue(pInputs, 1f);
                for (int f = 0; f < 25; f++)
                {
                    pvType.GetField("touchingGround", AllFlags).SetValue(pv, true);
                    yield return new WaitForFixedUpdate();
                }

                float yawAfterThrottleTurn = Mathf.DeltaAngle(0f, p0.eulerAngles.y);
                Assert.GreaterOrEqual(yawAfterThrottleTurn, 42f,
                    $"F-040: Derby car must turn crisply right within 0.5s (got {yawAfterThrottleTurn:F1} deg).");

                WheelCollider[] wheels = p0.GetComponentsInChildren<WheelCollider>(true);
                int frontSteered = 0;
                foreach (WheelCollider wc in wheels)
                {
                    bool isFront = wc.transform.localPosition.z > 0f || wc.name.IndexOf("Front", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (isFront)
                    {
                        Assert.Greater(wc.steerAngle, 15f, $"F-040: Front WheelCollider '{wc.name}' must steer right (got {wc.steerAngle:F1}).");
                        frontSteered++;
                    }
                    else
                    {
                        Assert.AreEqual(0f, wc.steerAngle, 0.01f, $"Rear WheelCollider '{wc.name}' must stay straight.");
                    }
                }
                Assert.AreEqual(2, frontSteered, "Expected 2 front WheelColliders to steer in Derby.");

                Vector3 flatVel1 = new Vector3(rb.velocity.x, 0f, rb.velocity.z);
                Vector3 fwd1 = new Vector3(p0.forward.x, 0f, p0.forward.z).normalized;
                Assert.Greater(flatVel1.magnitude, 4f, "Car should be moving forward during throttle turn.");
                Assert.Greater(Vector3.Dot(flatVel1.normalized, fwd1), 0.82f,
                    $"F-040: Derby car momentum must carve cleanly along its nose (dot={Vector3.Dot(flatVel1.normalized, fwd1):F2}).");

                // 2. Release throttle (coasting) while continuing to steer right for 15 fixed frames ->
                //    car must KEEP turning right AND redirect velocity along its heading instead of sliding sideways!
                float yawBeforeCoast = p0.eulerAngles.y;
                fFwd.SetValue(pInputs, 0f);
                fRight.SetValue(pInputs, 1f);
                for (int f = 0; f < 15; f++)
                {
                    pvType.GetField("touchingGround", AllFlags).SetValue(pv, true);
                    yield return new WaitForFixedUpdate();
                }

                float coastTurnDelta = Mathf.DeltaAngle(yawBeforeCoast, p0.eulerAngles.y);
                Assert.GreaterOrEqual(coastTurnDelta, 20f,
                    $"F-040: Derby car must keep turning smoothly while coasting (delta={coastTurnDelta:F1} deg).");

                Vector3 flatVel2 = new Vector3(rb.velocity.x, 0f, rb.velocity.z);
                Vector3 fwd2 = new Vector3(p0.forward.x, 0f, p0.forward.z).normalized;
                if (flatVel2.magnitude > 1f)
                {
                    Assert.Greater(Vector3.Dot(flatVel2.normalized, fwd2), 0.78f,
                        $"F-040: Coasting turn must redirect momentum along heading (dot={Vector3.Dot(flatVel2.normalized, fwd2):F2}).");
                }

                // 3. Release steering -> yaw must damp rapidly to ~0 with zero floaty over-rotation!
                fRight.SetValue(pInputs, 0f);
                for (int f = 0; f < 8; f++)
                {
                    pvType.GetField("touchingGround", AllFlags).SetValue(pv, true);
                    yield return new WaitForFixedUpdate();
                }
                Assert.Less(Mathf.Abs(rb.angularVelocity.y), 0.25f,
                    $"F-040: Releasing steer must stop yaw rotation cleanly (angVelY={rb.angularVelocity.y:F2}).");
            }
            finally
            {
                GameModeConfig.ResetToDefaults();
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F052_DerbyArena_SpawnedSlippingPuddle_RendersCleanlyAboveSurfaceAndNeverSinks()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                GameModeConfig.ResetToDefaults();
                GameModeConfig.CurrentMode = MatchMode.Deathmatch;
                GameModeConfig.CurrentMapType = ArenaMapType.DerbyArena;

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                var pmType = GetGameType("PlayersManager");
                var pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
                var pmComp = pmObj.GetComponent(pmType);
                pmType.GetField("numOfPlayers", AllFlags).SetValue(pmComp, 2);

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();

                var derbyType = GetGameType("MotorBrawl.Derby.DerbyArenaManager");
                var derby = UnityEngine.Object.FindObjectOfType(derbyType) as Component;
                Assert.IsNotNull(derby);

                // Spawn a Derby puddle (subType == 3) directly through InstantiateDerbyObstacleBySubType
                GameObject puddle = derbyType.GetMethod("InstantiateDerbyObstacleBySubType", AllFlags)
                    .Invoke(derby, new object[] { (byte)3, new Vector3(6f, 0.06f, 6f), Quaternion.identity }) as GameObject;
                Assert.IsNotNull(puddle, "Derby puddle obstacle should instantiate cleanly.");

                // Let several FixedUpdates & Updates run to verify FixPuddlePosition NEVER sinks it underground!
                for (int i = 0; i < 8; i++)
                {
                    yield return new WaitForFixedUpdate();
                    yield return null;
                }

                var fixPosType = GetGameType("FixPuddlePosition");
                if (fixPosType != null)
                {
                    Behaviour fixComp = puddle.GetComponent(fixPosType) as Behaviour;
                    if (fixComp != null)
                        Assert.IsFalse(fixComp.enabled, "FixPuddlePosition must be disabled in Derby so DownCol never sinks puddles.");
                }

                Transform waterChild = puddle.transform.Find("WaterPuddle");
                Assert.IsNotNull(waterChild, "WaterPuddle visual mesh child must exist.");
                MeshRenderer mr = waterChild.GetComponent<MeshRenderer>();
                Assert.IsNotNull(mr);
                Assert.IsTrue(mr.enabled, "WaterPuddle renderer must be enabled.");
                Assert.Greater(waterChild.position.y, 0.05f,
                    $"F-052: WaterPuddle mesh must sit cleanly ABOVE DerbyArenaSurfaceOverlay (y=0.035), actual y={waterChild.position.y:F3}.");
                Assert.Greater(mr.bounds.max.y, 0.05f,
                    $"F-052: WaterPuddle rendered bounds must be visible above Derby surface (bounds.max.y={mr.bounds.max.y:F3}).");
            }
            finally
            {
                GameModeConfig.ResetToDefaults();
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F073_ToiletDerbyArena_FlushSequenceSplashesSwirlsAndKillsCarCleanly()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                GameModeConfig.ResetToDefaults();
                GameModeConfig.CurrentMode = MatchMode.Deathmatch;
                GameModeConfig.CurrentMapType = ArenaMapType.ToiletArena;

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                var pmType = GetGameType("PlayersManager");
                var pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
                var pmComp = pmObj.GetComponent(pmType);
                pmType.GetField("numOfPlayers", AllFlags).SetValue(pmComp, 2);

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();

                var tutType = GetGameType("TutorialWindow");
                var tut = UnityEngine.Object.FindObjectOfType(tutType, true) as Component;
                if (tut != null) tutType.GetMethod("DismissNow", AllFlags).Invoke(tut, null);
                Time.timeScale = 1f;

                var derbyType = GetGameType("MotorBrawl.Derby.DerbyArenaManager");
                var derby = UnityEngine.Object.FindObjectOfType(derbyType) as Component;
                Assert.IsNotNull(derby, "F-073: DerbyArenaManager must spawn for ArenaMapType.ToiletArena.");
                Assert.IsTrue((bool)derbyType.GetProperty("IsToiletArena", AllFlags).GetValue(derby),
                    "F-073: DerbyArenaManager must be in Toilet Arena mode.");

                // 1. Verify Toilet Arena 3D landmarks & open toilet cutout physics!
                Assert.IsNotNull(GameObject.Find("GiantToiletBowl"), "GiantToiletBowl must exist in Toilet Arena.");
                Assert.IsNotNull(GameObject.Find("ToiletFlushLeverPivot"), "Animated chrome flush lever must exist.");
                Assert.IsNotNull(GameObject.Find("ToiletSwirlWater"), "Swirling blue water surface must exist.");
                Assert.IsNotNull(GameObject.Find("GiantRubberDucky"), "Bathroom surroundings Rubber Ducky must exist.");
                Assert.IsNotNull(GameObject.Find("GiantToiletPaperStack"), "Bathroom surroundings TP stack must exist.");

                // Downward raycast on dry bathroom tiles hits DerbyArenaDeck; raycast over the toilet hole drops straight through!
                Assert.IsTrue(Physics.Raycast(new Vector3(0f, 5f, -8f), Vector3.down, out RaycastHit floorHit, 10f)
                    && floorHit.collider.gameObject.name == "DerbyArenaDeck",
                    "F-073: Dry bathroom deck must have solid WheelCollider floor.");
                Vector3 tc = ToiletArenaEngine.GetToiletCenterWorld(Vector3.zero);
                bool hitDeckInHole = Physics.Raycast(tc + Vector3.up * 5f, Vector3.down, out RaycastHit holeHit, 10f)
                    && holeHit.collider.gameObject.name == "DerbyArenaDeck";
                Assert.IsFalse(hitDeckInHole, "F-073: Circular toilet opening must be truly open so pushed cars fall straight into the bowl.");

                // 2. Verify player spawns sit safely on dry bathroom tiles AND Toilet camera matches Classic Derby dynamic rig (F-075)!
                var pmLive = GameObject.FindGameObjectWithTag("PlayersManager").GetComponent(pmType);
                Transform p0 = pmType.GetMethod("GetPlayer", AllFlags).Invoke(pmLive, new object[] { 0 }) as Transform;
                Transform p1 = pmType.GetMethod("GetPlayer", AllFlags).Invoke(pmLive, new object[] { 1 }) as Transform;
                Assert.IsNotNull(p0);
                Assert.IsNotNull(p1);
                Assert.IsTrue(ToiletArenaEngine.IsSpotSafeOnToiletDeck(p1.position, Vector3.zero, 0.5f),
                    $"F-073: Player 2 initial spawn ({p1.position}) must sit safely outside the toilet hole.");

                // F-079 / F-081: Toilet Arena camera keeps Classic Derby's angled dynamic tracking at a balanced
                // Goldilocks distance (closer than 55m while keeping the playable deck + giant Toilet Bowl visible)!
                Vector3 closeOffsetBefore = (Vector3)derbyType.GetProperty("CurrentCameraOffset", AllFlags).GetValue(derby);
                Assert.GreaterOrEqual(closeOffsetBefore.y, DerbyArenaEngine.ToiletCameraMinHeight - 0.5f,
                    $"F-081: Toilet Arena camera height must stay >= {DerbyArenaEngine.ToiletCameraMinHeight} (got {closeOffsetBefore.y:F1}).");
                Assert.LessOrEqual(closeOffsetBefore.y, DerbyArenaEngine.ToiletCameraMaxHeight + 0.5f,
                    $"F-081: Toilet Arena camera height must not feel too far away (got {closeOffsetBefore.y:F1}).");
                if (Camera.main != null)
                {
                    Vector3[] checkPts =
                    {
                        new Vector3(0f, 0f, -27f),
                        new Vector3(0f, 0f, ToiletArenaEngine.ArenaRadius - 1f),
                        new Vector3(-ToiletArenaEngine.ArenaRadius + 1f, 0f, 0f),
                        new Vector3(ToiletArenaEngine.ArenaRadius - 1f, 0f, 0f),
                        ToiletArenaEngine.GetToiletCenterWorld(Vector3.zero)
                    };
                    for (int ci = 0; ci < checkPts.Length; ci++)
                    {
                        Vector3 vp = Camera.main.WorldToViewportPoint(checkPts[ci]);
                        Assert.IsTrue(vp.z > 0f && vp.x >= -0.02f && vp.x <= 1.02f && vp.y >= -0.02f && vp.y <= 1.02f,
                            $"F-081: Toilet Arena landmark/edge #{ci} ({checkPts[ci]}) must be visible inside viewport (got {vp}).");
                    }
                }

                var pvType = GetGameType("PlayerVehicleScript");
                Component pv1 = p1.GetComponent(pvType);
                int livesBefore = (int)pvType.GetField("lifes", AllFlags).GetValue(pv1);
                Assert.GreaterOrEqual(livesBefore, 2, "Test car must start with >= 2 lives so we verify life loss + safe dry respawn.");

                // 3. Push/drop Player 2 right into the giant toilet bowl!
                Rigidbody rb1 = p1.GetComponent<Rigidbody>();
                Vector3 dropPos = tc + new Vector3(3.2f, -0.95f, 0.8f);
                p1.position = dropPos;
                rb1.position = dropPos;
                rb1.velocity = new Vector3(0f, -4f, 0f);
                Physics.SyncTransforms();

                // Advance a couple frames -> flush lever activates, splash bursts spawn, car enters whirlpool!
                yield return null;
                yield return new WaitForSeconds(0.25f);

                Assert.AreEqual(1, (int)derbyType.GetProperty("ToiletFlushCount", AllFlags).GetValue(derby),
                    "F-073: Falling into the toilet bowl must activate the flush immediately.");
                Assert.IsTrue((bool)derbyType.GetMethod("IsCarBeingFlushed", AllFlags).Invoke(null, new object[] { p1 }),
                    "F-073: Trapped car must enter active whirlpool flushing state.");
                float leverAngle = (float)derbyType.GetProperty("CurrentFlushLeverAngle", AllFlags).GetValue(derby);
                Assert.Less(leverAngle, -18f,
                    $"F-073: Flush lever must visibly pull downward when activated (angle={leverAngle:F1}).");
                Assert.IsNotNull(GameObject.Find("ToiletWaterSplashFX"),
                    "F-073: Water splash particle burst must spawn when car falls in.");

                if (Environment.GetEnvironmentVariable("MB_CAPTURE_F073") == "1" && Camera.main != null)
                {
                    RenderTexture rt = new RenderTexture(1280, 720, 24);
                    Camera cam = Camera.main;
                    RenderTexture prev = cam.targetTexture;
                    cam.targetTexture = rt;
                    cam.Render();
                    RenderTexture.active = rt;
                    Texture2D shot = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                    shot.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                    shot.Apply();
                    cam.targetTexture = prev;
                    RenderTexture.active = null;
                    System.IO.File.WriteAllBytes("/tmp/f073_toilet_arena_flush.png", shot.EncodeToPNG());
                    UnityEngine.Object.Destroy(shot);
                    rt.Release();
                    UnityEngine.Object.Destroy(rt);
                }

                // 4. Wait for the full flush vortex duration -> car finishes swirling down the drain, loses 1 life, and respawns dry!
                yield return new WaitForSeconds(ToiletArenaEngine.FlushDuration + 0.15f);

                Assert.IsFalse((bool)derbyType.GetMethod("IsCarBeingFlushed", AllFlags).Invoke(null, new object[] { p1 }),
                    "F-073: Car must exit flushing state after completing the whirlpool drain.");
                int livesAfter = (int)pvType.GetField("lifes", AllFlags).GetValue(pv1);
                Assert.AreEqual(livesBefore - 1, livesAfter,
                    $"F-073: Flushed car must die and lose 1 life ({livesBefore} -> {livesAfter}).");
                Assert.IsTrue(ToiletArenaEngine.IsSpotSafeOnToiletDeck(p1.position, Vector3.zero, 0.5f),
                    $"F-073: Flushed car must respawn cleanly onto dry safe bathroom tiles (got {p1.position}).");
            }
            finally
            {
                GameModeConfig.ResetToDefaults();
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F180_DerbyDashImpact_LaunchesVictimViolently_WhileAttackerCancelsDashAndStaysPlanted()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                GameModeConfig.CurrentMode = MatchMode.Deathmatch;
                GameModeConfig.CurrentMapType = ArenaMapType.DerbyArena;
                GameModeConfig.AiPlayerCount = 1;

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                var pmType = GetGameType("PlayersManager");
                var pvType = GetGameType("PlayerVehicleScript");
                var boostType = GetGameType("BoostModifierScript");
                var pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                pmType.GetField("numOfPlayers", AllFlags).SetValue(pm, 2);

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();

                var tutType = GetGameType("TutorialWindow");
                var tut = UnityEngine.Object.FindObjectOfType(tutType, true) as Component;
                if (tut != null) tutType.GetMethod("DismissNow", AllFlags).Invoke(tut, null);
                Time.timeScale = 1f;

                Transform p0 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 0 });
                Transform p1 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 1 });
                Component pv0 = p0.GetComponent(pvType);
                Component pv1 = p1.GetComponent(pvType);
                Rigidbody rb0 = p0.GetComponent<Rigidbody>();
                Rigidbody rb1 = p1.GetComponent<Rigidbody>();
                Component boost0 = p0.GetComponent(boostType);
                Assert.IsNotNull(boost0);

                // Enable live driving and position P0 directly behind P1 in the center of the Derby Arena
                pvType.GetField("raceStarted", AllFlags).SetValue(pv0, true);
                pvType.GetField("timerStartRace", AllFlags).SetValue(pv0, -1f);
                pvType.GetField("raceStarted", AllFlags).SetValue(pv1, true);
                pvType.GetField("timerStartRace", AllFlags).SetValue(pv1, -1f);
                pvType.GetField("iaEnabled", AllFlags).SetValue(pv0, false);
                pvType.GetField("iaEnabled", AllFlags).SetValue(pv1, false);

                p0.position = new Vector3(0f, 1.0f, -4.5f);
                p0.rotation = Quaternion.identity;
                rb0.position = p0.position;
                rb0.rotation = p0.rotation;
                rb0.velocity = Vector3.zero;
                rb0.angularVelocity = Vector3.zero;

                p1.position = new Vector3(0f, 1.0f, 0.5f);
                p1.rotation = Quaternion.identity;
                rb1.position = p1.position;
                rb1.rotation = p1.rotation;
                rb1.velocity = Vector3.zero;
                rb1.angularVelocity = Vector3.zero;
                Physics.SyncTransforms();

                // Fire Dash item (+Z) straight into P1!
                boostType.GetMethod("Active", AllFlags).Invoke(boost0, new object[] { Vector3.forward, 1.0f, 1.0f });
                Assert.IsTrue((bool)pvType.GetField("dash", AllFlags).GetValue(pv0), "P0 must enter dash state.");

                float victimPeakHoriz = 0f;
                float attackerMaxY = p0.position.y;
                for (int f = 0; f < 22; f++)
                {
                    yield return new WaitForFixedUpdate();
                    float vH = new Vector2(rb1.velocity.x, rb1.velocity.z).magnitude;
                    if (vH > victimPeakHoriz) victimPeakHoriz = vH;
                    if (p0.position.y > attackerMaxY) attackerMaxY = p0.position.y;
                }

                bool attackerStillDashing = (bool)pvType.GetField("dash", AllFlags).GetValue(pv0);
                float attackerFinalHoriz = new Vector2(rb0.velocity.x, rb0.velocity.z).magnitude;
                float attackerDistFromCenter = DerbyArenaEngine.DistanceFromCenterXZ(p0.position, Vector3.zero);

                Assert.Greater(victimPeakHoriz, 38f, $"F-184: Struck rival must be launched super strongly by Arena Dash (peak={victimPeakHoriz:F1} m/s).");
                Assert.IsFalse(attackerStillDashing, "F-180: Dashing attacker must exit dash cleanly upon impacting a rival.");
                Assert.Less(attackerFinalHoriz, 6.0f, $"F-184: Dashing attacker must brake cleanly on impact instead of flying off (speed={attackerFinalHoriz:F1} m/s).");
                Assert.Less(attackerMaxY, 3.0f, $"F-180: Dashing attacker must NOT get launched skyward (maxY={attackerMaxY:F2}m).");
                Assert.Less(attackerDistFromCenter, 22f, $"F-180: Dashing attacker must stay safely planted inside Derby Arena (r={attackerDistFromCenter:F1}m).");
            }
            finally
            {
                GameModeConfig.ResetToDefaults();
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F181_Spatula_ThrowsRivalImmediatelyWithout2Point6SecondDelay_InRoadModeAndDerbyMode()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                ArenaMapType[] maps = { ArenaMapType.Road, ArenaMapType.DerbyArena };
                foreach (ArenaMapType map in maps)
                {
                    foreach (var oldPm in GameObject.FindGameObjectsWithTag("PlayersManager"))
                        if (oldPm != null) UnityEngine.Object.Destroy(oldPm);
                    yield return null;

                    GameModeConfig.SelectExplicitMode(MatchMode.Deathmatch);
                    GameModeConfig.CurrentMapType = map;

                    SceneManager.LoadScene("Current Building Scene");
                    yield return null;
                    yield return null;

                    var pmType = GetGameType("PlayersManager");
                    var pvType = GetGameType("PlayerVehicleScript");
                    var spatulaType = GetGameType("Spatula");
                    var pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                    pmType.GetField("numOfPlayers", AllFlags).SetValue(pm, 2);

                    SceneManager.LoadScene("ProceduralMapSceneTest");
                    yield return null;
                    yield return null;
                    yield return new WaitForFixedUpdate();

                    var tutType = GetGameType("TutorialWindow");
                    var tut = UnityEngine.Object.FindObjectOfType(tutType, true) as Component;
                    if (tut != null) tutType.GetMethod("DismissNow", AllFlags).Invoke(tut, null);
                    Time.timeScale = 1f;

                    Transform p0 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 0 });
                    Transform p1 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 1 });
                    Component pv0 = p0.GetComponent(pvType);
                    Component pv1 = p1.GetComponent(pvType);
                    Rigidbody rb0 = p0.GetComponent<Rigidbody>();
                    Rigidbody rb1 = p1.GetComponent<Rigidbody>();
                    pvType.GetField("raceStarted", AllFlags).SetValue(pv0, true);
                    pvType.GetField("timerStartRace", AllFlags).SetValue(pv0, -1f);
                    pvType.GetField("raceStarted", AllFlags).SetValue(pv1, true);
                    pvType.GetField("timerStartRace", AllFlags).SetValue(pv1, -1f);
                    pvType.GetField("iaEnabled", AllFlags).SetValue(pv0, false);
                    pvType.GetField("iaEnabled", AllFlags).SetValue(pv1, false);

                    // Place P1 naturally 2.4m directly in front of P0's bumper (mid-blade scoop zone — NO reflection timer skip!)
                    p0.position = new Vector3(0f, 1.0f, 0f);
                    p0.rotation = Quaternion.identity;
                    rb0.position = p0.position;
                    rb0.rotation = p0.rotation;
                    rb0.velocity = Vector3.zero;

                    p1.position = new Vector3(0f, 1.0f, 2.4f);
                    p1.rotation = Quaternion.identity;
                    rb1.position = p1.position;
                    rb1.rotation = p1.rotation;
                    rb1.velocity = Vector3.zero;
                    Physics.SyncTransforms();

                    Component spatula = p0.GetComponent(spatulaType);
                    Assert.IsNotNull(spatula);
                    spatulaType.GetMethod("ActivateSpatula", AllFlags).Invoke(spatula, new object[] { Quaternion.Euler(90f, 180f, 0f), true });

                    // Wait ONLY ~0.35s (well inside the old broken 2.6s dead window!) — Spatula MUST throw P1 immediately!
                    float peakUpVel = 0f;
                    float peakOutVel = 0f;
                    float minZVel = 0f;
                    float maxZVel = 0f;
                    float elapsed = 0f;
                    while (elapsed < 0.40f)
                    {
                        yield return null;
                        elapsed += Time.deltaTime;
                        if (rb1.velocity.y > peakUpVel) peakUpVel = rb1.velocity.y;
                        float h = new Vector2(rb1.velocity.x, rb1.velocity.z).magnitude;
                        if (h > peakOutVel) peakOutVel = h;
                        if (rb1.velocity.z < minZVel) minZVel = rb1.velocity.z;
                        if (rb1.velocity.z > maxZVel) maxZVel = rb1.velocity.z;
                    }

                    Assert.Greater(peakUpVel, 12.0f, $"F-181 ({map}): Spatula MUST launch nearby rival upward immediately (peakUp={peakUpVel:F1} m/s)!");
                    Assert.Greater(peakOutVel, 8.0f, $"F-181 ({map}): Spatula MUST launch nearby rival horizontally cleanly (peakOut={peakOutVel:F1} m/s)!");
                    if (map == ArenaMapType.Road)
                    {
                        Assert.Greater(maxZVel, 8.0f, $"F-183 (Road): Spatula MUST fling rival outward along +Z (maxZ={maxZVel:F1} m/s)!");
                    }
                    else
                    {
                        Assert.Greater(maxZVel, 15.0f, $"F-030 (Derby): Spatula MUST keep flinging rival outward along +Z (maxZ={maxZVel:F1} m/s)!");
                    }
                }
            }
            finally
            {
                GameModeConfig.ResetToDefaults();
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F185_DerbyPlunger_YanksAndWhipsRival_WithoutKamikazeLaunchingShooter()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                GameModeConfig.CurrentMode = MatchMode.Deathmatch;
                GameModeConfig.CurrentMapType = ArenaMapType.DerbyArena;
                GameModeConfig.AiPlayerCount = 1;

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                var pmType = GetGameType("PlayersManager");
                var pvType = GetGameType("PlayerVehicleScript");
                var plungerThrowType = GetGameType("PlayerThrowPlunger");
                var pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                pmType.GetField("numOfPlayers", AllFlags).SetValue(pm, 2);

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();

                var tutType = GetGameType("TutorialWindow");
                var tut = UnityEngine.Object.FindObjectOfType(tutType, true) as Component;
                if (tut != null) tutType.GetMethod("DismissNow", AllFlags).Invoke(tut, null);
                Time.timeScale = 1f;

                Transform p0 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 0 });
                Transform p1 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 1 });
                Component pv0 = p0.GetComponent(pvType);
                Component pv1 = p1.GetComponent(pvType);
                Rigidbody rb0 = p0.GetComponent<Rigidbody>();
                Rigidbody rb1 = p1.GetComponent<Rigidbody>();

                pvType.GetField("raceStarted", AllFlags).SetValue(pv0, true);
                pvType.GetField("timerStartRace", AllFlags).SetValue(pv0, -1f);
                pvType.GetField("startAcceleration", AllFlags).SetValue(pv0, true);
                pvType.GetField("raceStarted", AllFlags).SetValue(pv1, true);
                pvType.GetField("timerStartRace", AllFlags).SetValue(pv1, -1f);
                pvType.GetField("startAcceleration", AllFlags).SetValue(pv1, true);
                pvType.GetField("iaEnabled", AllFlags).SetValue(pv0, false);
                pvType.GetField("iaEnabled", AllFlags).SetValue(pv1, false);

                // Place shooter P0 near center and target rival P1 9m ahead (+Z)
                p0.position = new Vector3(0f, 1.0f, -2f);
                p0.rotation = Quaternion.identity;
                rb0.position = p0.position;
                rb0.rotation = p0.rotation;
                rb0.velocity = Vector3.zero;
                rb0.angularVelocity = Vector3.zero;

                p1.position = new Vector3(0f, 1.0f, 7f);
                p1.rotation = Quaternion.identity;
                rb1.position = p1.position;
                rb1.rotation = p1.rotation;
                rb1.velocity = Vector3.zero;
                rb1.angularVelocity = Vector3.zero;
                Physics.SyncTransforms();

                float shooterSpeedBefore = (float)pvType.GetField("vehicleMaxSpeed", AllFlags).GetValue(pv0);
                float victimSpeedBefore = (float)pvType.GetField("vehicleMaxSpeed", AllFlags).GetValue(pv1);

                Component plungerThrow = p0.GetComponent(plungerThrowType);
                Assert.IsNotNull(plungerThrow);
                plungerThrowType.GetField("hasPlunger", AllFlags).SetValue(plungerThrow, true);
                plungerThrowType.GetMethod("Activate", AllFlags).Invoke(plungerThrow, new object[] { Vector3.forward });

                // Let plunger fly, hook P1, yank P1 straight into P0 at ~20 m/s, and resolve the collision!
                var piType = GetGameType("plungerInstance");
                bool sawLatchedKinematicNoCollider = false;
                float shooterPeakSpeed = 0f;
                float shooterMaxY = p0.position.y;
                float victimPeakSpeed = 0f;
                for (int f = 0; f < 55; f++)
                {
                    yield return new WaitForFixedUpdate();
                    GameObject activeP = (GameObject)plungerThrowType.GetProperty("ActivePlungerInstance", AllFlags).GetValue(plungerThrow);
                    if (activeP != null)
                    {
                        Component piComp = activeP.GetComponent(piType);
                        if (piComp != null && (bool)piType.GetField("plungerHit", AllFlags).GetValue(piComp))
                        {
                            Rigidbody prb = activeP.GetComponent<Rigidbody>();
                            Collider[] pCols = activeP.GetComponentsInChildren<Collider>(true);
                            bool anyColEnabled = false;
                            for (int c = 0; c < pCols.Length; c++)
                                if (pCols[c] != null && pCols[c].enabled) anyColEnabled = true;
                            Assert.IsTrue(prb != null && prb.isKinematic, "F-227: Latched plunger must be kinematic so it never PhysX-explodes inside rival cars!");
                            Assert.IsFalse(anyColEnabled, "F-227: Latched plunger must disable solid colliders!");
                            sawLatchedKinematicNoCollider = true;
                        }
                    }
                    float sH = new Vector2(rb0.velocity.x, rb0.velocity.z).magnitude;
                    float vH = new Vector2(rb1.velocity.x, rb1.velocity.z).magnitude;
                    if (sH > shooterPeakSpeed) shooterPeakSpeed = sH;
                    if (vH > victimPeakSpeed) victimPeakSpeed = vH;
                    if (p0.position.y > shooterMaxY) shooterMaxY = p0.position.y;
                }

                Assert.IsTrue(sawLatchedKinematicNoCollider, "F-227: Plunger must latch onto rival with physics/colliders cleanly disabled.");
                float shooterFinalDist = DerbyArenaEngine.DistanceFromCenterXZ(p0.position, Vector3.zero);
                Assert.Greater(victimPeakSpeed, 14f, $"F-185: Plunger must still strongly yank & whip the hooked rival (victimPeak={victimPeakSpeed:F1} m/s).");
                Assert.Less(shooterPeakSpeed, 9.0f, $"F-185: Yanked rival colliding with shooter must NOT kamikaze-launch the shooter (shooterPeak={shooterPeakSpeed:F1} m/s)!");
                Assert.Less(shooterMaxY, 3.0f, $"F-185: Plunger shooter must NOT be launched skyward (shooterMaxY={shooterMaxY:F2}m)!");
                Assert.Less(shooterFinalDist, 14.0f, $"F-185: Plunger shooter must remain safely planted near where they fired (r={shooterFinalDist:F1}m)!");
                float shooterSavedSpeed = (float)pvType.GetField("savedMaxSpeed", AllFlags).GetValue(pv0);
                float victimSavedSpeed = (float)pvType.GetField("savedMaxSpeed", AllFlags).GetValue(pv1);
                Assert.GreaterOrEqual((float)pvType.GetField("vehicleMaxSpeed", AllFlags).GetValue(pv0), shooterSavedSpeed - 0.05f,
                    "F-227: Throwing Plunger must NOT leave shooter's Derby vehicleMaxSpeed stuck below savedMaxSpeed!");
                Assert.GreaterOrEqual((float)pvType.GetField("vehicleMaxSpeed", AllFlags).GetValue(pv1), victimSavedSpeed - 0.05f,
                    "F-227: Being hooked by Plunger must NOT leave rival's Derby vehicleMaxSpeed stuck below savedMaxSpeed!");

                // F-227: Hitting a Derby corner bumper with a missed Plunger must retract cleanly instead of reeling shooter into the bumper!
                GameObject bumper = GameObject.Find("DerbyCornerBumper_0");
                if (bumper != null)
                {
                    Vector3 bPos = bumper.transform.position;
                    Vector3 fromBumper = -new Vector3(bPos.x, 0f, bPos.z).normalized;
                    p0.position = new Vector3(bPos.x, 1.0f, bPos.z) + fromBumper * 8f;
                    p0.rotation = Quaternion.LookRotation(-fromBumper, Vector3.up);
                    rb0.position = p0.position;
                    rb0.velocity = Vector3.zero;
                    p1.position = new Vector3(-bPos.x, 1.0f, -bPos.z) * 0.4f;
                    rb1.position = p1.position;
                    rb1.velocity = Vector3.zero;
                    Physics.SyncTransforms();

                    Vector3 startPosBeforeMiss = p0.position;
                    plungerThrowType.GetField("hasPlunger", AllFlags).SetValue(plungerThrow, true);
                    plungerThrowType.GetMethod("Activate", AllFlags).Invoke(plungerThrow, new object[] { -fromBumper });
                    for (int f = 0; f < 25; f++) yield return new WaitForFixedUpdate();
                    float driftTowardBumper = Vector3.Distance(startPosBeforeMiss, p0.position);
                    Assert.Less(driftTowardBumper, 2.5f,
                        $"F-227: Missed Plunger hitting Derby corner bumper must retract cleanly instead of reeling shooter into it (drift={driftTowardBumper:F2}m)!");
                }
            }
            finally
            {
                GameModeConfig.ResetToDefaults();
                LogAssert.ignoreFailingMessages = false;
            }
        }

        private static void CaptureF186ShotIfRequested(Camera cam, string filename, int width = 1280, int height = 720)
        {
            string dir = System.Environment.GetEnvironmentVariable("MOTORBRAWL_F186_SHOTS_DIR");
            if (string.IsNullOrWhiteSpace(dir)) return;
            if (cam == null) cam = Camera.main ?? UnityEngine.Object.FindObjectOfType<Camera>();
            if (cam == null) return;

            System.IO.Directory.CreateDirectory(dir);
            RenderTexture rt = new RenderTexture(width, height, 24);
            RenderTexture prevTarget = cam.targetTexture;
            RenderTexture prevActive = RenderTexture.active;
            float prevAspect = cam.aspect;
            var switched = new System.Collections.Generic.List<(Canvas c, RenderMode mode, Camera prevCam, float prevPlane)>();
            try
            {
                cam.targetTexture = rt;
                cam.aspect = (float)width / height;
                Canvas[] canvases = UnityEngine.Object.FindObjectsOfType<Canvas>(false);
                for (int i = 0; i < canvases.Length; i++)
                {
                    Canvas c = canvases[i];
                    if (c == null || !c.isActiveAndEnabled) continue;
                    if (c.renderMode == RenderMode.ScreenSpaceOverlay)
                    {
                        switched.Add((c, c.renderMode, c.worldCamera, c.planeDistance));
                        c.renderMode = RenderMode.ScreenSpaceCamera;
                        c.worldCamera = cam;
                        c.planeDistance = Mathf.Max(cam.nearClipPlane + 0.5f, 1.0f);
                    }
                }
                Canvas.ForceUpdateCanvases();
                cam.Render();
                RenderTexture.active = rt;
                Texture2D tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, filename), tex.EncodeToPNG());
                UnityEngine.Object.Destroy(tex);
            }
            finally
            {
                for (int i = 0; i < switched.Count; i++)
                {
                    var s = switched[i];
                    if (s.c == null) continue;
                    s.c.renderMode = s.mode;
                    s.c.worldCamera = s.prevCam;
                    s.c.planeDistance = s.prevPlane;
                }
                Canvas.ForceUpdateCanvases();
                cam.targetTexture = prevTarget;
                cam.aspect = prevAspect;
                RenderTexture.active = prevActive;
                rt.Release();
                UnityEngine.Object.Destroy(rt);
            }
        }

        [UnityTest]
        public IEnumerator F186_FallingPlatformsArena_Builds9Tiles_WarnsDropsRecovers_AndCapturesVisualChecks()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                // 1. Verify Mode Select modal 5-pill bar renders cleanly in EN & CA without clipping/overlap
                GameModeConfig.ResetToDefaults();
                LocalizationManager.ResetToEnglishForTests();
                SceneManager.LoadScene("Menu");
                yield return null;
                yield return null;

                var uiType = GetGameType("MotorBrawl.HotPotato.MainMenuModeSelectorUI");
                var menuUi = UnityEngine.Object.FindObjectOfType(uiType, true) as Component;
                Assert.IsNotNull(menuUi);
                uiType.GetMethod("OpenModeMenu", AllFlags).Invoke(menuUi, new object[] { null, null });
                uiType.GetMethod("SelectMapType", AllFlags).Invoke(menuUi, new object[] { ArenaMapType.FallingPlatforms });
                Assert.IsTrue(GameModeConfig.IsFallingPlatformsArena);
                yield return null;
                yield return null;
                CaptureF186ShotIfRequested(Camera.main, "f186_menu_en.png");

                LocalizationManager.SetLanguage(GameLanguage.Catalan, savePreference: false);
                uiType.GetMethod("RefreshLabels", AllFlags).Invoke(menuUi, null);
                yield return null;
                yield return null;
                CaptureF186ShotIfRequested(Camera.main, "f186_menu_ca.png");

                // 2. Load Falling Platforms Arena with 4 players (1 human + 3 AI)
                LocalizationManager.ResetToEnglishForTests();
                GameModeConfig.CurrentMode = MatchMode.Deathmatch;
                GameModeConfig.CurrentMapType = ArenaMapType.FallingPlatforms;
                GameModeConfig.AiPlayerCount = 3;

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;
                yield return null;
                var pmType = GetGameType("PlayersManager");
                var pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                Assert.IsNotNull(pm, "PlayersManager must exist in Lobby scene.");
                pmType.GetField("numOfPlayers", AllFlags).SetValue(pm, 4);

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();

                var derbyType = GetGameType("MotorBrawl.Derby.DerbyArenaManager");
                var derby = UnityEngine.Object.FindObjectOfType(derbyType, true) as Component;
                Assert.IsNotNull(derby, "DerbyArenaManager must activate for Falling Platforms.");
                Assert.IsTrue((bool)derbyType.GetProperty("IsFallingPlatformsArena", AllFlags).GetValue(derby));

                // F-232: While TutorialWindow is still open (before countdown even starts), platforms MUST stay completely frozen in Idle!
                for (int pre = 0; pre < 8; pre++) yield return null;
                Assert.IsFalse((bool)derbyType.GetMethod("HasDerbyMatchStarted", AllFlags).Invoke(derby, null),
                    "F-232: Match must NOT count as started while TutorialWindow is still open!");
                Assert.AreEqual(FallingPlatformPhase.Idle, derbyType.GetProperty("CurrentFallingPhase", AllFlags).GetValue(derby));
                Assert.AreEqual(0f, (float)derbyType.GetProperty("CurrentFallingPhaseElapsed", AllFlags).GetValue(derby), 0.001f,
                    "F-232: Falling Platforms timer must stay at 0.0s before countdown starts!");

                var tutType = GetGameType("TutorialWindow");
                var tut = UnityEngine.Object.FindObjectOfType(tutType, true) as Component;
                if (tut != null) tutType.GetMethod("DismissNow", AllFlags).Invoke(tut, null);
                Time.timeScale = 1f;

                // F-232: During the 3-2-1 countdown (raceStarted == false, timerStartRace > 0), platforms MUST STILL stay at 0.0s Idle!
                for (int cd = 0; cd < 10; cd++) yield return new WaitForFixedUpdate();
                Assert.IsFalse((bool)derbyType.GetMethod("HasDerbyMatchStarted", AllFlags).Invoke(derby, null),
                    "F-232: Match must NOT count as started during the 3-2-1 countdown!");
                Assert.AreEqual(FallingPlatformPhase.Idle, derbyType.GetProperty("CurrentFallingPhase", AllFlags).GetValue(derby));
                Assert.AreEqual(0f, (float)derbyType.GetProperty("CurrentFallingPhaseElapsed", AllFlags).GetValue(derby), 0.001f,
                    "F-232: Falling Platforms timer must stay frozen at 0.0s throughout the 3-2-1 countdown!");

                // Verify all 9 platform tiles exist and are initially solid at y=0
                GameObject grid = GameObject.Find("FallingPlatformsGrid");
                Assert.IsNotNull(grid, "FallingPlatformsGrid must be constructed.");
                Assert.AreEqual(9, grid.transform.childCount, "Falling Platforms Arena must have exactly 9 tiles (#1..#9).");

                // F-232: Once GO! hits (raceStarted = true, timerStartRace <= 0), Falling Platforms cycle advances normally!
                var pvType = GetGameType("PlayerVehicleScript");
                Transform p0 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 0 });
                Component pv0 = p0.GetComponent(pvType);
                pvType.GetField("timerStartRace", AllFlags).SetValue(pv0, -1f);
                pvType.GetField("raceStarted", AllFlags).SetValue(pv0, true);
                yield return null;
                yield return null;
                Assert.IsTrue((bool)derbyType.GetMethod("HasDerbyMatchStarted", AllFlags).Invoke(derby, null),
                    "F-232: Match must be started once countdown finishes!");
                Assert.Greater((float)derbyType.GetProperty("CurrentFallingPhaseElapsed", AllFlags).GetValue(derby), 0f,
                    "F-232: Falling Platforms cycle must start advancing cleanly after GO!");

                // Capture IDLE shot
                yield return null;
                CaptureF186ShotIfRequested(Camera.main, "f186_arena_idle.png");

                // Force WARNING state with tiles #2, #5, #8 safe (vertical center lane: bits 1, 4, 7 = 0x092)
                ushort safeMask = (1 << 1) | (1 << 4) | (1 << 7);
                var forceMethod = derbyType.GetMethod("ForceFallingPlatformsStateForTest", AllFlags);
                forceMethod.Invoke(derby, new object[] { FallingPlatformPhase.Warning, safeMask, 1.4f, 0 });
                yield return null;
                CaptureF186ShotIfRequested(Camera.main, "f186_arena_warning.png");

                // Force DROPPED HOLD state: verify 6 doomed tiles dropped below -20m with colliders disabled,
                // while 3 safe tiles stay at y=0 with solid colliders enabled!
                forceMethod.Invoke(derby, new object[] { FallingPlatformPhase.DroppedHold, safeMask, 1.2f, 0 });
                yield return null;
                int solidCount = 0;
                int droppedCount = 0;
                for (int i = 0; i < 9; i++)
                {
                    Transform tile = grid.transform.GetChild(i);
                    BoxCollider bc = tile.GetComponentInChildren<BoxCollider>(true);
                    bool expectedSafe = FallingPlatformsEngine.IsTileSafe(i, safeMask);
                    Assert.AreEqual(expectedSafe, bc.enabled, $"Tile {i + 1} collider enabled state mismatch.");
                    if (expectedSafe)
                    {
                        Assert.AreEqual(0f, tile.localPosition.y, 0.05f);
                        solidCount++;
                    }
                    else
                    {
                        Assert.Less(tile.localPosition.y, -20f, $"Doomed tile {i + 1} must drop into the abyss.");
                        droppedCount++;
                    }
                }
                Assert.AreEqual(3, solidCount);
                Assert.AreEqual(6, droppedCount);

                // Verify respawn picker strictly chooses a SAFE platform!
                var pickRespawn = derbyType.GetMethod("PickSafeDerbyRespawnPosition", AllFlags);
                for (int r = 0; r < 10; r++)
                {
                    Vector3 spot = (Vector3)pickRespawn.Invoke(derby, new object[] { null });
                    int tileIdx = FallingPlatformsEngine.GetTileIndexAtPosition(spot, Vector3.zero);
                    Assert.IsTrue(FallingPlatformsEngine.IsTileSafe(tileIdx, safeMask),
                        $"Respawn spot {spot} landed on non-safe tile {tileIdx} during DroppedHold!");
                }

                CaptureF186ShotIfRequested(Camera.main, "f186_arena_dropped.png");

                // Verify network sync packet round-trip updates state cleanly
                var applyWo = derbyType.GetMethod("ApplyNetworkWorldObject", AllFlags);
                ushort centerOnlyMask = 1 << 4;
                applyWo.Invoke(derby, new object[]
                {
                    new OnlineWorldObjectPacket
                    {
                        Action = OnlineWorldObjectAction.FallingPlatformsState,
                        NetId = (4 << 16) | centerOnlyMask,
                        SubType = (byte)FallingPlatformPhase.Rising,
                        Position = Vector3.zero,
                        Rotation = Quaternion.identity,
                        ExtraFloat = 0.92f
                    }
                });
                Assert.AreEqual(FallingPlatformPhase.Rising, derbyType.GetProperty("CurrentFallingPhase", AllFlags).GetValue(derby));
                Assert.AreEqual(centerOnlyMask, (ushort)derbyType.GetProperty("CurrentFallingSafeMask", AllFlags).GetValue(derby));
            }
            finally
            {
                LocalizationManager.ResetToEnglishForTests();
                GameModeConfig.ResetToDefaults();
                LogAssert.ignoreFailingMessages = false;
            }
        }
    }
}
