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
    public class RaceModePlayModeTests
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
            foreach (GameObject pm in GameObject.FindGameObjectsWithTag("PlayersManager"))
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
        public IEnumerator MainMenu_HasRaceModeCard_AndSelectsRaceModeCleanly()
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

                // Open the Mode Select modal and verify the Race Mode card exists!
                uiType.GetMethod("OpenModeMenu", AllFlags).Invoke(ui, new object[] { null, null });
                yield return null;

                GameObject raceCard = GameObject.Find("ModeCard_RaceMode");
                Assert.IsNotNull(raceCard, "Mode Select modal must contain ModeCard_RaceMode.");

                uiType.GetMethod("SelectMode", AllFlags).Invoke(ui, new object[] { MatchMode.RaceMode });
                Assert.AreEqual(MatchMode.RaceMode, GameModeConfig.CurrentMode);
                Assert.IsTrue(GameModeConfig.IsRaceMode);
                Assert.IsTrue(GameModeConfig.IsDerbyArena, "Race Mode must inherit Derby physics & item rules.");

                string capDir = Environment.GetEnvironmentVariable("MOTORBRAWL_CAPTURE_DIR");
                if (!string.IsNullOrEmpty(capDir) && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                {
                    System.IO.Directory.CreateDirectory(capDir);
                    yield return null;
                    yield return null;
                    CaptureCameraWithUI(System.IO.Path.Combine(capDir, "01_race_mode_select.png"));
                }
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator RaceMode_BuildsCircuit_Spawns12ItemBoxes_UsesDerbySteering_AndSupportsBothWinConditions()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                GameModeConfig.ResetToDefaults();
                GameModeConfig.CurrentMode = MatchMode.RaceMode;

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                // Ensure 4 active cars when capturing screenshots, or 2 active cars in normal headless test
                string capDir = Environment.GetEnvironmentVariable("MOTORBRAWL_CAPTURE_DIR");
                bool capturing = !string.IsNullOrEmpty(capDir) && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;

                var pmType = GetGameType("PlayersManager");
                Assert.IsNotNull(pmType);
                var pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
                Assert.IsNotNull(pmObj);
                var pmComp = pmObj.GetComponent(pmType);
                pmType.GetField("numOfPlayers", AllFlags).SetValue(pmComp, capturing ? 4 : 2);

                if (capturing)
                {
                    string[] sampleMats = { "Cars_Red", "Cars_Blue", "Cars_Green", "Cars_Yellow" };
                    var veType = GetGameType("VehicleTriggerAndCollisionEvents");
                    var getP = pmType.GetMethod("GetPlayer", AllFlags);
                    for (int i = 0; i < 4; i++)
                    {
                        Material m = Resources.Load<Material>("Materials/CarMaterials/Flat/" + sampleMats[i]);
                        Transform pi = getP.Invoke(pmComp, new object[] { i }) as Transform;
                        if (m != null && pi != null && veType != null)
                        {
                            var ve = pi.GetComponent(veType);
                            if (ve != null) veType.GetProperty("DefaultMaterial", AllFlags).SetValue(ve, m);
                        }
                    }
                }

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();

                // 1. Verify RaceCircuitManager spawned AND DerbyArenaManager did NOT spawn!
                var raceMgrType = GetGameType("MotorBrawl.Race.RaceCircuitManager");
                var derbyMgrType = GetGameType("MotorBrawl.Derby.DerbyArenaManager");
                Assert.IsNotNull(raceMgrType);
                Assert.IsNotNull(derbyMgrType);

                var raceMgr = UnityEngine.Object.FindObjectOfType(raceMgrType) as Component;
                var derbyMgr = UnityEngine.Object.FindObjectOfType(derbyMgrType) as Component;
                Assert.IsNotNull(raceMgr, "RaceCircuitManager must spawn when MatchMode.RaceMode is active.");
                Assert.IsNull(derbyMgr, "DerbyArenaManager must NOT spawn in Race Mode.");

                // 2. Verify circuit tarmac deck, Start/Finish gantry, 12 item boxes, and Race HUD exist
                GameObject deck = GameObject.Find("RaceCircuitDeck");
                Assert.IsNotNull(deck, "Procedural RaceCircuitDeck must exist.");
                Assert.AreEqual("Road", deck.tag, "Circuit deck must be tagged Road for WheelCollider grip.");
                Assert.IsNotNull(deck.GetComponent<MeshCollider>(), "Circuit deck must have a MeshCollider.");
                Assert.IsNotNull(GameObject.Find("RaceStartFinishGantry"), "Start/Finish gantry must exist.");
                Assert.IsNotNull(GameObject.Find("RaceHudCanvas"), "Race HUD must exist.");

                // Verify seamless single-mesh extruded curbs (no overlapping cube artifacts!)
                GameObject curbsObj = GameObject.Find("RaceCircuitCurbs");
                Assert.IsNotNull(curbsObj, "RaceCircuitCurbs mesh object must exist.");
                MeshFilter curbsMf = curbsObj.GetComponent<MeshFilter>();
                Assert.IsNotNull(curbsMf);
                Assert.IsNotNull(curbsMf.sharedMesh);
                Assert.AreEqual(2, curbsMf.sharedMesh.subMeshCount, "Extruded curbs mesh should have 2 clean submeshes (Red & Cream).");

                int activeBoxes = (int)raceMgrType.GetProperty("ActiveBoxCount", AllFlags).GetValue(raceMgr);
                Assert.AreEqual(RaceCircuitEngine.RaceItemBoxCount, activeBoxes, "All 12 Race Mode item boxes should spawn on start.");

                // 3. Verify P1 & P2 spawned on the 2x2 grid and inherited F-040 Derby WheelCollider/steering physics!
                var getPlayer = pmType.GetMethod("GetPlayer", AllFlags);
                Transform car0 = getPlayer.Invoke(pmComp, new object[] { 0 }) as Transform;
                Transform car1 = getPlayer.Invoke(pmComp, new object[] { 1 }) as Transform;
                Assert.IsNotNull(car0);
                Assert.IsNotNull(car1);

                RaceCircuitEngine.ProjectPosition(car0.position, out float car0Lat);
                Assert.Less(car0Lat, RaceCircuitEngine.TrackHalfWidth, "Car 0 must start on the circuit tarmac.");

                WheelCollider wc = car0.GetComponentInChildren<WheelCollider>();
                Assert.IsNotNull(wc);
                Assert.Less(wc.sidewaysFriction.stiffness, 0.25f, "Race Mode cars must inherit F-040 Derby crisp steering WheelCollider tuning.");

                // F-048: Verify Race Mode cars get boosted top speed & snappy acceleration (much faster than Derby!)
                var pvCheckType = GetGameType("PlayerVehicleScript");
                var pvCheck0 = car0.GetComponent(pvCheckType);
                float raceMaxSpeed = (float)pvCheckType.GetField("vehicleMaxSpeed", AllFlags).GetValue(pvCheck0);
                float raceAccel = (float)pvCheckType.GetField("vehicleAcceleration", AllFlags).GetValue(pvCheck0);
                Assert.Greater(raceMaxSpeed, 22f, $"Race Mode top speed should be fast for circuit racing (actual={raceMaxSpeed:F1}).");
                Assert.Greater(raceAccel, 1.2f, $"Race Mode acceleration should be punchy (actual={raceAccel:F2}).");

                if (capturing)
                {
                    var tutType = GetGameType("TutorialWindow");
                    var tut = tutType != null ? UnityEngine.Object.FindObjectOfType(tutType, true) as Component : null;
                    if (tut != null) tutType.GetMethod("DismissNow", AllFlags)?.Invoke(tut, null);
                    System.IO.Directory.CreateDirectory(capDir);
                    yield return new WaitForSeconds(0.35f);

                    // 1. Live gameplay top-down Derby-style camera at the Start/Finish F1 grid & HUD
                    CaptureCameraWithUI(System.IO.Path.Combine(capDir, "02_race_mode_start_grid.png"));

                    // 2. High aerial overview showing the entire 3-lap Mediterranean circuit layout
                    Camera cam = Camera.main;
                    if (cam != null)
                    {
                        Vector3 savedPos = cam.transform.position;
                        Quaternion savedRot = cam.transform.rotation;
                        float savedFov = cam.fieldOfView;
                        var camFollow = cam.GetComponent(GetGameType("CameraFollow")) as Behaviour;
                        if (camFollow != null) camFollow.enabled = false;

                        cam.fieldOfView = 54f;
                        cam.transform.position = new Vector3(0f, 134f, -48f);
                        cam.transform.LookAt(new Vector3(0f, 0f, 2f));
                        yield return null;
                        CaptureCameraWithUI(System.IO.Path.Combine(capDir, "03_race_mode_full_circuit.png"));

                        // 3. Action close-up around the middle infield hairpin & village islands
                        cam.fieldOfView = 56f;
                        cam.transform.position = new Vector3(-30f, 48f, -38f);
                        cam.transform.LookAt(new Vector3(6f, 0f, 4f));
                        yield return null;
                        CaptureCamera(System.IO.Path.Combine(capDir, "04_race_mode_hairpin_detail.png"));

                        cam.transform.position = savedPos;
                        cam.transform.rotation = savedRot;
                        cam.fieldOfView = savedFov;
                        if (camFollow != null) camFollow.enabled = true;
                    }
                }

                // 4. Verify fall-off respawns cleanly onto the circuit checkpoint and decrements life!
                var pvType = GetGameType("PlayerVehicleScript");
                var pv0 = car0.GetComponent(pvType);
                var evType = GetGameType("VehicleTriggerAndCollisionEvents");
                var ev0 = car0.GetComponent(evType);
                if (ev0 != null) evType.GetField("inmunity", AllFlags).SetValue(ev0, false);
                int livesBeforeFall = (int)pvType.GetField("lifes", AllFlags).GetValue(pv0);
                Vector3 fallPos = new Vector3(0f, DerbyArenaEngine.FallDeathHeightY - 2f, -44f);
                car0.position = fallPos;
                Rigidbody rb0 = car0.GetComponent<Rigidbody>();
                if (rb0 != null) rb0.position = fallPos;
                Physics.SyncTransforms();
                yield return null;
                yield return null;

                int livesAfterFall = (int)pvType.GetField("lifes", AllFlags).GetValue(pv0);
                Assert.Less(livesAfterFall, livesBeforeFall, "Falling off the circuit cliff must cost a life.");
                Assert.Greater(car0.position.y, -1f, "Car must respawn back on top of the circuit checkpoint.");

                // F-047: Respawned car MUST face strictly forward along the checkpoint tangent (not localEulerAngles sideways!)
                RaceCheckpoint cp0 = RaceCircuitEngine.GetCheckpoints()[0];
                Vector3 flatFwd = new Vector3(car0.forward.x, 0f, car0.forward.z).normalized;
                Assert.Greater(Vector3.Dot(flatFwd, cp0.Forward), 0.98f,
                    $"Respawned car must point forward down the track (carFwd={flatFwd}, trackFwd={cp0.Forward}).");

                // F-053: Verify Bomb Jump (SaltoBomba) leaps forward in Race Mode (preserving forward momentum!)
                var tutTypeF053 = GetGameType("TutorialWindow");
                var tutF053 = tutTypeF053 != null ? UnityEngine.Object.FindObjectOfType(tutTypeF053, true) as Component : null;
                if (tutF053 != null) tutTypeF053.GetMethod("DismissNow", AllFlags)?.Invoke(tutF053, null);
                Time.timeScale = 1f;
                pvType.GetField("timerStartRace", AllFlags).SetValue(pv0, -1f);
                pvType.GetField("raceStarted", AllFlags).SetValue(pv0, true);
                pvType.GetField("startAcceleration", AllFlags).SetValue(pv0, true);

                var saltoType = GetGameType("SaltoBomba");
                var salto0 = car0.GetComponent(saltoType);
                Assert.IsNotNull(salto0, "Car must have SaltoBomba component.");
                Vector3 beforeJumpPos = car0.position;
                Vector3 jumpFwd = new Vector3(car0.forward.x, 0f, car0.forward.z).normalized;
                pvType.GetField("touchingGround", AllFlags).SetValue(pv0, true);
                Rigidbody saltoRb = car0.GetComponent<Rigidbody>();
                saltoRb.velocity = jumpFwd * 15f;
                saltoType.GetMethod("Init", AllFlags).Invoke(salto0, new object[] { true });
                saltoType.GetMethod("Activate", AllFlags).Invoke(salto0, null);

                Vector3 postLaunchVel = saltoRb.velocity;
                Assert.Greater(Vector3.Dot(new Vector3(postLaunchVel.x, 0f, postLaunchVel.z), jumpFwd), 10f,
                    $"F-053: Race Mode Bomb Jump must preserve forward launch velocity (vel={postLaunchVel}).");
                Assert.Greater(postLaunchVel.y, 18f, "Race Mode Bomb Jump must still jump upward.");

                // Simulate mid-air FixedUpdates and verify forward mid-air movement continues
                for (int f = 0; f < 6; f++)
                {
                    pvType.GetField("touchingGround", AllFlags).SetValue(pv0, false);
                    yield return new WaitForFixedUpdate();
                }
                float forwardProgress = Vector3.Dot(car0.position - beforeJumpPos, jumpFwd);
                Assert.Greater(forwardProgress, 1.0f,
                    $"F-053: Race Mode Bomb Jump must propel the car forward in mid-air (progress={forwardProgress:F2}m).");

                // 5. Verify F-055 trailing car gets a higher live catch-up multiplier than leader, then complete 3 laps!
                // F-061: Also verify Race Mode standing pills dynamically match each player's actual car paint color!
                var colorUtilType = GetGameType("MotorBrawl.Online.OnlineCarColorUtility");
                int violetIdx = (int)colorUtilType.GetMethod("ResolveColorIndex", new[] { typeof(string) }).Invoke(null, new object[] { "Cars_Violet" });
                int orangeIdx = (int)colorUtilType.GetMethod("ResolveColorIndex", new[] { typeof(string) }).Invoke(null, new object[] { "Cars_Orange" });
                colorUtilType.GetMethod("ApplyColorToCar", AllFlags).Invoke(null, new object[] { car0, violetIdx, true, false, null });
                colorUtilType.GetMethod("ApplyColorToCar", AllFlags).Invoke(null, new object[] { car1, orangeIdx, true, false, null });
                raceMgrType.GetField("_colorRefreshTimer", AllFlags).SetValue(raceMgr, 0f);

                var tracker = raceMgrType.GetProperty("ProgressTracker", AllFlags).GetValue(raceMgr) as RaceCircuitEngine.RaceProgressTracker;
                Assert.IsNotNull(tracker);
                RaceCheckpoint[] cps = RaceCircuitEngine.GetCheckpoints();
                tracker.UpdateCar(1, cps[1].Position, true); // Slot 1 (Orange) pulls ahead into 1ST; Slot 0 (Violet) is in 2ND!
                yield return null;
                yield return null;

                var standingBgs = raceMgrType.GetField("_standingBgs", AllFlags).GetValue(raceMgr) as UnityEngine.UI.Image[];
                Assert.IsNotNull(standingBgs);
                Color expectedOrange = (Color)colorUtilType.GetMethod("GetSwatchColor", AllFlags).Invoke(null, new object[] { orangeIdx });
                Color expectedViolet = (Color)colorUtilType.GetMethod("GetSwatchColor", AllFlags).Invoke(null, new object[] { violetIdx });
                Assert.AreEqual(expectedOrange.r, standingBgs[0].color.r, 0.03f, "F-061: 1ST standing pill must match P2's actual Orange car color.");
                Assert.AreEqual(expectedOrange.g, standingBgs[0].color.g, 0.03f, "F-061: 1ST standing pill must match P2's actual Orange car color.");
                Assert.AreEqual(expectedOrange.b, standingBgs[0].color.b, 0.03f, "F-061: 1ST standing pill must match P2's actual Orange car color.");
                Assert.AreEqual(expectedViolet.r, standingBgs[1].color.r, 0.03f, "F-061: 2ND standing pill must match P1's actual Violet car color.");
                Assert.AreEqual(expectedViolet.g, standingBgs[1].color.g, 0.03f, "F-061: 2ND standing pill must match P1's actual Violet car color.");
                Assert.AreEqual(expectedViolet.b, standingBgs[1].color.b, 0.03f, "F-061: 2ND standing pill must match P1's actual Violet car color.");

                var getCatchUp = raceMgrType.GetMethod("GetCatchUpSpeedMultiplier", AllFlags);
                float leaderMult = (float)getCatchUp.Invoke(raceMgr, new object[] { 1 });
                float trailingMult = (float)getCatchUp.Invoke(raceMgr, new object[] { 0 });
                Assert.AreEqual(1.00f, leaderMult, 0.01f, "Leader must stay at 1.00x catch-up multiplier.");
                Assert.GreaterOrEqual(trailingMult, 1.12f, $"F-220: Trailing car in last place must still get a helpful catch-up boost (actual={trailingMult:F2}).");
                Assert.LessOrEqual(trailingMult, 1.18f, $"F-220: Catch-up gap must stay balanced so 1st place never feels sluggish (actual={trailingMult:F2}).");

                // F-221: Race Mode Boost item MUST surge cleanly above normal Race top speed (never brake down to 25 m/s!)
                // AND corrupted vehicleMaxSpeed/vehicleAcceleration must self-heal in FixedUpdate!
                float normalSavedMax = (float)pvType.GetField("savedMaxSpeed", AllFlags).GetValue(pv0);
                float normalSavedAccel = (float)pvType.GetField("savedAcceleration", AllFlags).GetValue(pv0);
                pvType.GetField("vehicleMaxSpeed", AllFlags).SetValue(pv0, normalSavedMax * 0.5f);
                pvType.GetField("vehicleAcceleration", AllFlags).SetValue(pv0, normalSavedAccel * 0.4f);
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
                Assert.GreaterOrEqual((float)pvType.GetField("vehicleMaxSpeed", AllFlags).GetValue(pv0), normalSavedMax - 0.05f,
                    "F-221: Corrupted low vehicleMaxSpeed in Race Mode must self-heal to savedMaxSpeed.");
                Assert.GreaterOrEqual((float)pvType.GetField("vehicleAcceleration", AllFlags).GetValue(pv0), normalSavedAccel - 0.01f,
                    "F-221: Corrupted low vehicleAcceleration in Race Mode must self-heal to savedAcceleration.");

                Transform p0Tr = ((Component)pv0).transform;
                var boostComp = p0Tr.GetComponent(GetGameType("BoostModifierScript"));
                if (boostComp != null)
                {
                    boostComp.GetType().GetMethod("Active", AllFlags).Invoke(boostComp, new object[] { p0Tr.forward, 1f, 1f });
                    float boostVel = p0Tr.GetComponent<Rigidbody>().velocity.magnitude;
                    Assert.Greater(boostVel, normalSavedMax * 1.15f,
                        $"F-221: Boost in Race Mode must surge strictly faster than normal Race top speed (boost={boostVel:F1}, normal={normalSavedMax:F1}).");
                    boostComp.GetType().GetMethod("CancelDashOnImpact", AllFlags).Invoke(boostComp, new object[] { 6.0f });
                }

                // F-059: Oil slip must be heavily nerfed in Race Mode (brief <= 0.72s skid instead of 1.65s Derby spinout)
                var applyOilMethod = pvType.GetMethod("ApplyOilSlip", AllFlags);
                var oilRemProp = pvType.GetProperty("OilSlipRemaining", AllFlags);
                applyOilMethod.Invoke(pv0, new object[] { 1.65f, 1f });
                float raceOilRem = (float)oilRemProp.GetValue(pv0);
                Assert.LessOrEqual(raceOilRem, 0.72f,
                    $"F-059: Race Mode oil slip duration must be nerfed to a brief skid (actual={raceOilRem:F2}s).");

                // Finish 3 laps for Slot 1 -> Race Victory!
                for (int c = 2; c < cps.Length; c++)
                    tracker.UpdateCar(1, cps[c].Position, true);
                tracker.UpdateCar(1, cps[0].Position, true);
                for (int lap = 1; lap < RaceCircuitEngine.TotalLaps; lap++)
                {
                    for (int c = 1; c < cps.Length; c++)
                        tracker.UpdateCar(1, cps[c].Position, true);
                    tracker.UpdateCar(1, cps[0].Position, true);
                }

                yield return null;
                yield return null;

                var roundMgrType = GetGameType("RoundManager");
                var roundMgr = UnityEngine.Object.FindObjectOfType(roundMgrType);
                Assert.IsNotNull(roundMgr);
                bool finished = (bool)roundMgrType.GetField("roundFinished", AllFlags).GetValue(roundMgr);
                int winnerId = (int)roundMgrType.GetField("playerWinner", AllFlags).GetValue(roundMgr);
                Assert.IsTrue(finished, "Completing 3 laps must finish the match immediately.");
                Assert.AreEqual(1, winnerId, "Player 2 (slot 1) should be declared the Race Winner.");
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F080_ConstructionYard_BuildsFigure8Circuit_Landmarks_AndDrivesCrossoverCleanly()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                string capDir = Environment.GetEnvironmentVariable("MOTORBRAWL_CAPTURE_DIR");
                bool capturing = !string.IsNullOrEmpty(capDir) && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;

                // 1. Verify Main Menu F-083 (curbs restored flush with sidewalk) & F-080 circuit toggle in Mode Select modal
                GameModeConfig.ResetToDefaults();
                SceneManager.LoadScene("Menu");
                yield return null;
                yield return null;

                Assert.IsNotNull(GameObject.Find("MenuScrollingCurbs"), "F-083: Main Menu red-and-white racing curbs must exist.");
                if (capturing)
                {
                    System.IO.Directory.CreateDirectory(capDir);
                    yield return null;
                    CaptureCamera(System.IO.Path.Combine(capDir, "01_main_menu_f083_overhead.png"));
                }

                var uiType = GetGameType("MotorBrawl.HotPotato.MainMenuModeSelectorUI");
                Assert.IsNotNull(uiType);
                var ui = UnityEngine.Object.FindObjectOfType(uiType, true) as Component;
                Assert.IsNotNull(ui);
                uiType.GetMethod("OpenModeMenu", AllFlags).Invoke(ui, new object[] { null, null });
                uiType.GetMethod("SelectMode", AllFlags).Invoke(ui, new object[] { MatchMode.RaceMode });
                uiType.GetMethod("OnToggleRaceMapClicked", AllFlags).Invoke(ui, null);
                yield return null;

                Assert.AreEqual(MatchMode.RaceMode, GameModeConfig.CurrentMode);
                Assert.AreEqual(RaceMapType.ConstructionYard, GameModeConfig.CurrentRaceMapType);
                Assert.IsNotNull(GameObject.Find("RaceMapToggleButton"), "Race Mode card must include interactive RaceMapToggleButton.");

                if (capturing)
                {
                    yield return null;
                    CaptureCameraWithUI(System.IO.Path.Combine(capDir, "02_race_mode_select_f080.png"));
                }

                // 2. Load Lobby -> Arena with Construction Yard selected!
                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                var pmType = GetGameType("PlayersManager");
                var pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
                Assert.IsNotNull(pmObj);
                var pmComp = pmObj.GetComponent(pmType);
                pmType.GetField("numOfPlayers", AllFlags).SetValue(pmComp, capturing ? 4 : 2);

                if (capturing)
                {
                    string[] sampleMats = { "Cars_Red", "Cars_Blue", "Cars_Green", "Cars_Yellow" };
                    var veType = GetGameType("VehicleTriggerAndCollisionEvents");
                    var getP = pmType.GetMethod("GetPlayer", AllFlags);
                    for (int i = 0; i < 4; i++)
                    {
                        Material m = Resources.Load<Material>("Materials/CarMaterials/Flat/" + sampleMats[i]);
                        Transform pi = getP.Invoke(pmComp, new object[] { i }) as Transform;
                        if (m != null && pi != null && veType != null)
                        {
                            var ve = pi.GetComponent(veType);
                            if (ve != null) veType.GetProperty("DefaultMaterial", AllFlags).SetValue(ve, m);
                        }
                    }
                }

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();

                var raceMgrType = GetGameType("MotorBrawl.Race.RaceCircuitManager");
                var raceMgr = UnityEngine.Object.FindObjectOfType(raceMgrType) as Component;
                Assert.IsNotNull(raceMgr, "RaceCircuitManager must spawn for Construction Yard.");
                Assert.AreEqual(RaceMapType.ConstructionYard,
                    (RaceMapType)raceMgrType.GetProperty("ActiveRaceMapType", AllFlags).GetValue(raceMgr));

                // 3. Verify Figure-8 multi-submesh deck, crossover pad, corner tire barriers, bunting, cranes, water tower, rails & pipe bridges!
                GameObject deck = GameObject.Find("RaceCircuitDeck");
                Assert.IsNotNull(deck);
                Assert.AreEqual("Road", deck.tag);
                MeshFilter deckMf = deck.GetComponent<MeshFilter>();
                Assert.IsNotNull(deckMf);
                Assert.AreEqual(3, deckMf.sharedMesh.subMeshCount, "Construction Yard deck should have 3 submeshes (Asphalt, Gravel, Concrete Side).");

                Assert.IsNotNull(GameObject.Find("ConstructionCrossoverPad"), "Central 4-way crossover asphalt pad must exist.");
                Assert.IsNotNull(GameObject.Find("ConstructionCrossoverTires_0"), "Crossover corner tire barrier 0 must exist.");
                Assert.IsNotNull(GameObject.Find("ConstructionCrossoverTires_3"), "Crossover corner tire barrier 3 must exist.");
                Assert.IsNotNull(GameObject.Find("ConstructionBunting"), "Start straight festive bunting must exist.");
                Assert.IsNotNull(GameObject.Find("ConstructionBuilding"), "Upper-right building under construction must exist.");
                Assert.IsNotNull(GameObject.Find("ConstructionCrane_0"), "Green lattice tower crane 0 must exist.");
                Assert.IsNotNull(GameObject.Find("ConstructionCrane_1"), "Green lattice tower crane 1 must exist.");
                Assert.IsNotNull(GameObject.Find("ConstructionWaterTower"), "Wooden water tower must exist.");
                Assert.IsNotNull(GameObject.Find("ConstructionRailTrack_0"), "Railroad track 0 must exist.");
                Assert.IsNotNull(GameObject.Find("ConstructionRailTrack_1"), "Railroad track 1 must exist.");
                Assert.IsNotNull(GameObject.Find("ConstructionPipeBridge_0"), "Overhead pipe bridge 0 must exist.");
                Assert.IsNotNull(GameObject.Find("ConstructionPipeBridge_1"), "Overhead pipe bridge 1 must exist.");

                // All 12 item boxes spawned
                int activeBoxes = (int)raceMgrType.GetProperty("ActiveBoxCount", AllFlags).GetValue(raceMgr);
                Assert.AreEqual(RaceCircuitEngine.RaceItemBoxCount, activeBoxes);

                // Verify visual-only landmarks have ZERO intrusive colliders
                Assert.AreEqual(0, GameObject.Find("ConstructionPipeBridge_0").GetComponentsInChildren<Collider>(true).Length);
                Assert.AreEqual(0, GameObject.Find("ConstructionRailTrack_0").GetComponentsInChildren<Collider>(true).Length);
                Assert.AreEqual(0, GameObject.Find("ConstructionCrossoverPad").GetComponentsInChildren<Collider>(true).Length);

                // Verify cars start cleanly on the bottom straight tarmac
                var getPlayer = pmType.GetMethod("GetPlayer", AllFlags);
                Transform car0 = getPlayer.Invoke(pmComp, new object[] { 0 }) as Transform;
                Assert.IsNotNull(car0);
                RaceCircuitEngine.ProjectPosition(car0.position, 0f, out float car0Lat, RaceMapType.ConstructionYard);
                Assert.Less(car0Lat, RaceCircuitEngine.TrackHalfWidth);

                if (capturing)
                {
                    var tutType = GetGameType("TutorialWindow");
                    var tut = tutType != null ? UnityEngine.Object.FindObjectOfType(tutType, true) as Component : null;
                    if (tut != null) tutType.GetMethod("DismissNow", AllFlags)?.Invoke(tut, null);
                    yield return new WaitForSeconds(0.25f);

                    Camera cam = Camera.main;
                    if (cam != null)
                    {
                        var camFollow = cam.GetComponent(GetGameType("CameraFollow")) as Behaviour;
                        if (camFollow != null) camFollow.enabled = false;

                        // Full aerial overview matching Xavi's reference camera framing!
                        cam.fieldOfView = 55f;
                        cam.transform.position = new Vector3(0f, 152f, -66f);
                        cam.transform.LookAt(new Vector3(0f, 0f, 2f));
                        yield return null;
                        CaptureCameraWithUI(System.IO.Path.Combine(capDir, "03_construction_full_overview.png"));

                        // Close-up of the Central 4-Way Crossover Pad & 4 corner tire barriers!
                        cam.fieldOfView = 54f;
                        cam.transform.position = new Vector3(0f, 36f, -24f);
                        cam.transform.LookAt(new Vector3(0f, 0f, 6f));
                        yield return null;
                        CaptureCamera(System.IO.Path.Combine(capDir, "04_construction_crossover_detail.png"));

                        // Close-up of the Upper-Right Construction Building & Twin Green Tower Cranes!
                        cam.fieldOfView = 56f;
                        cam.transform.position = new Vector3(28f, 52f, -14f);
                        cam.transform.LookAt(new Vector3(32f, 4f, 32f));
                        yield return null;
                        CaptureCamera(System.IO.Path.Combine(capDir, "05_construction_site_cranes.png"));

                        // Close-up of the West Straight: Water Tower, Twin Railroad Tracks & Twin Silver Pipe Bridges!
                        cam.fieldOfView = 56f;
                        cam.transform.position = new Vector3(-50f, 48f, -44f);
                        cam.transform.LookAt(new Vector3(-56f, 2f, 4f));
                        yield return null;
                        CaptureCamera(System.IO.Path.Combine(capDir, "06_construction_west_landmarks.png"));

                        if (camFollow != null) camFollow.enabled = true;
                    }
                }
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F083_F084_MenuCurbsAndGrassFlushWithSidewalk_AndMultiplayerRandomModeRollsCleanly()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                string capDir = Environment.GetEnvironmentVariable("MOTORBRAWL_CAPTURE_DIR");
                bool capturing = !string.IsNullOrEmpty(capDir) && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;

                GameModeConfig.ResetToDefaults();
                LocalizationManager.ResetToEnglishForTests();
                SceneManager.LoadScene("Menu");
                yield return null;
                yield return null;

                // F-083: Verify red-and-white curbs restored AND leveled flush with the exact Menu sidewalk top Y,
                // and verify grass meadows sit at sidewalk height (never higher than the sidewalk!)
                var beautifierType = GetGameType("MotorBrawl.Visuals.ProceduralTileBeautifier");
                Assert.IsNotNull(beautifierType);
                float sidewalkTopY = (float)beautifierType.GetProperty("MenuSidewalkTopY", AllFlags).GetValue(null);

                GameObject curbsGroup = GameObject.Find("MenuScrollingCurbs");
                Assert.IsNotNull(curbsGroup, "F-083: MenuScrollingCurbs must be restored on the Main Menu.");
                Renderer firstCurbMr = curbsGroup.GetComponentInChildren<MeshRenderer>();
                Assert.IsNotNull(firstCurbMr);
                float curbTopY = firstCurbMr.bounds.max.y;
                Assert.LessOrEqual(Mathf.Abs(curbTopY - sidewalkTopY), 0.025f,
                    $"F-083: Red/white curb top ({curbTopY:F3}) must sit flush with sidewalk top ({sidewalkTopY:F3}).");

                GameObject meadowL = GameObject.Find("MenuMeadowLeft");
                GameObject meadowR = GameObject.Find("MenuMeadowRight");
                Assert.IsNotNull(meadowL);
                Assert.IsNotNull(meadowR);
                float meadowTopY = meadowL.GetComponent<MeshRenderer>().bounds.max.y;
                Assert.LessOrEqual(meadowTopY, sidewalkTopY + 0.005f,
                    $"F-083: Grass meadow top ({meadowTopY:F3}) must NOT sit higher than sidewalk top ({sidewalkTopY:F3}).");
                Assert.LessOrEqual(Mathf.Abs(meadowTopY - sidewalkTopY), 0.025f,
                    $"F-083: Grass meadow top ({meadowTopY:F3}) must align flush with sidewalk top ({sidewalkTopY:F3}).");
                Assert.IsNull(GameObject.Find("Tile_10"), "F-083: Legacy raised Tile_10 grass slab must be disabled.");

                Debug.Log($"[F-083] Menu heights verified: sidewalkTopY={sidewalkTopY:F4}, curbTopY={curbTopY:F4}, curbMinY={firstCurbMr.bounds.min.y:F4}, meadowTopY={meadowTopY:F4}");

                if (capturing)
                {
                    System.IO.Directory.CreateDirectory(capDir);
                    Camera cam = Camera.main;
                    if (cam != null)
                    {
                        Vector3 savedPos = cam.transform.position;
                        Quaternion savedRot = cam.transform.rotation;
                        float savedFov = cam.fieldOfView;
                        Animator camAnim = cam.GetComponentInParent<Animator>();
                        if (camAnim != null) camAnim.enabled = false;

                        float halfX = (float)beautifierType.GetProperty("MenuSidewalkHalfX", AllFlags).GetValue(null);
                        // Capture EXACT low street-level front-bumper view matching Xavi's screenshot!
                        cam.fieldOfView = 58f;
                        cam.transform.position = new Vector3(0f, sidewalkTopY + 3.8f, -19.5f);
                        cam.transform.LookAt(new Vector3(0f, sidewalkTopY + 2.2f, 18f));
                        yield return null;
                        CaptureCamera(System.IO.Path.Combine(capDir, "01_f083_menu_street_level.png"));

                        // Close-up angled right at the sidewalk / red-white curb / grass seam!
                        cam.transform.position = new Vector3(halfX - 3.2f, sidewalkTopY + 1.5f, -15.5f);
                        cam.transform.LookAt(new Vector3(halfX - 0.2f, sidewalkTopY + 0.05f, 12.0f));
                        yield return null;
                        CaptureCamera(System.IO.Path.Combine(capDir, "02_f083_curb_seam_closeup.png"));

                        cam.transform.position = savedPos;
                        cam.transform.rotation = savedRot;
                        cam.fieldOfView = savedFov;
                        if (camAnim != null) camAnim.enabled = true;
                    }
                }

                // F-084: Verify 4-card Mode Select modal with ModeCard_Random in EN & CA + live Arena roll!
                var uiType = GetGameType("MotorBrawl.HotPotato.MainMenuModeSelectorUI");
                Assert.IsNotNull(uiType);
                var ui = UnityEngine.Object.FindObjectOfType(uiType, true) as Component;
                Assert.IsNotNull(ui);

                uiType.GetMethod("OpenModeMenu", AllFlags).Invoke(ui, new object[] { null, null });
                yield return null;

                GameObject randomCard = GameObject.Find("ModeCard_Random");
                Assert.IsNotNull(randomCard, "F-084: Mode Select modal must contain ModeCard_Random.");
                uiType.GetMethod("SelectRandomMode", AllFlags).Invoke(ui, null);
                yield return null;

                Assert.IsTrue(GameModeConfig.IsRandomMatchEnabled, "Clicking ModeCard_Random must enable Random mode.");

                if (capturing)
                {
                    yield return null;
                    CaptureCameraWithUI(System.IO.Path.Combine(capDir, "03_f084_mode_select_random_en.png"));

                    LocalizationManager.SetLanguage(GameLanguage.Catalan, savePreference: false);
                    yield return null;
                    yield return null;
                    CaptureCameraWithUI(System.IO.Path.Combine(capDir, "04_f084_mode_select_random_ca.png"));
                    LocalizationManager.ResetToEnglishForTests();
                }

                // Roll a Random match and verify Arena launch spawns RandomMatchToast cleanly!
                string rolled = GameModeConfig.RollRandomMatch(new System.Random(42));
                Assert.IsFalse(string.IsNullOrEmpty(rolled));

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                var pmType = GetGameType("PlayersManager");
                var pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
                Assert.IsNotNull(pmObj);
                var pmComp = pmObj.GetComponent(pmType);
                pmType.GetField("numOfPlayers", AllFlags).SetValue(pmComp, 2);

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();

                Assert.IsNotNull(GameObject.Find("RandomMatchToast"), "F-084: Launching a Random multiplayer match must display RandomMatchToast.");
            }
            finally
            {
                LocalizationManager.ResetToEnglishForTests();
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F165_RaceModeHud_WaitsForPositionTransitionBeforeNextSwap_AndNeverFlickersCloseCars()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                GameModeConfig.ResetToDefaults();
                GameModeConfig.CurrentMode = MatchMode.RaceMode;
                GameModeConfig.CurrentRaceMapType = RaceMapType.CoastalCircuit;
                GameModeConfig.AiPlayerCount = 1; // 2 racers (P1 + P2)

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                var pmType = GetGameType("PlayersManager");
                var pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
                Assert.IsNotNull(pmObj);
                var pmComp = pmObj.GetComponent(pmType);
                pmType.GetField("numOfPlayers", AllFlags).SetValue(pmComp, 2);

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();

                var tutType = GetGameType("TutorialWindow");
                var tut = tutType != null ? UnityEngine.Object.FindObjectOfType(tutType, true) as Component : null;
                if (tut != null) tutType.GetMethod("DismissNow", AllFlags)?.Invoke(tut, null);
                Time.timeScale = 1f;

                var raceMgrType = GetGameType("MotorBrawl.Race.RaceCircuitManager");
                var raceMgr = UnityEngine.Object.FindObjectOfType(raceMgrType) as Component;
                Assert.IsNotNull(raceMgr, "RaceCircuitManager must exist.");

                var getPlayer = pmType.GetMethod("GetPlayer", AllFlags);
                Transform car0 = getPlayer.Invoke(pmComp, new object[] { 0 }) as Transform;
                Transform car1 = getPlayer.Invoke(pmComp, new object[] { 1 }) as Transform;
                Assert.IsNotNull(car0);
                Assert.IsNotNull(car1);

                // Freeze car physics so we control exact track positions deterministically
                var rb0 = car0.GetComponent<Rigidbody>();
                var rb1 = car1.GetComponent<Rigidbody>();
                if (rb0 != null) rb0.isKinematic = true;
                if (rb1 != null) rb1.isKinematic = true;

                // Place both cars cleanly near CP 1 (P1 slightly ahead of P2) and let HUD initialize
                RaceTrackSample sLead = RaceCircuitEngine.SampleAtProgress(0.140f, RaceMapType.CoastalCircuit);
                RaceTrackSample sTrail = RaceCircuitEngine.SampleAtProgress(0.136f, RaceMapType.CoastalCircuit);
                car0.position = sLead.Position + Vector3.up * 1.2f;
                car1.position = sTrail.Position + Vector3.up * 1.2f;
                yield return null;
                yield return null;

                var smoother = raceMgrType.GetProperty("StandingsSmoother", AllFlags).GetValue(raceMgr)
                    as RaceCircuitEngine.RaceStandingsHudSmoother;
                Assert.IsNotNull(smoother, "F-165: RaceCircuitManager must expose StandingsSmoother.");
                var slotPills = raceMgrType.GetField("_slotPillRects", AllFlags).GetValue(raceMgr) as RectTransform[];
                Assert.IsNotNull(slotPills);

                // Wait out any initial settle if startup grid triggered a swap before our freeze
                float waitGuard = 0f;
                while (smoother.IsBusy && waitGuard < 2.0f)
                {
                    car0.position = sLead.Position + Vector3.up * 1.2f;
                    car1.position = sTrail.Position + Vector3.up * 1.2f;
                    yield return null;
                    waitGuard += Time.unscaledDeltaTime;
                }
                Assert.AreEqual(0, smoother.DisplayedStandings[0].SlotIndex, "P1 should start settled in 1ST.");
                float p0InitialX = slotPills[0].anchoredPosition.x;
                float p1InitialX = slotPills[1].anchoredPosition.x;

                // 1. Neck-and-neck flickering: alternate tiny 0.003 leads every 3 frames for 24 frames -> ZERO swaps or pill jitter!
                RaceTrackSample sCloseA = RaceCircuitEngine.SampleAtProgress(0.142f, RaceMapType.CoastalCircuit);
                RaceTrackSample sCloseB = RaceCircuitEngine.SampleAtProgress(0.139f, RaceMapType.CoastalCircuit);
                for (int f = 0; f < 24; f++)
                {
                    bool flip = (f / 3) % 2 == 1;
                    car0.position = (flip ? sCloseB : sCloseA).Position + Vector3.up * 1.2f;
                    car1.position = (flip ? sCloseA : sCloseB).Position + Vector3.up * 1.2f;
                    yield return null;
                    Assert.AreEqual(0, smoother.DisplayedStandings[0].SlotIndex,
                        "F-165: Rapid close side-by-side trading must NOT flicker the displayed rank order.");
                    Assert.AreEqual(p0InitialX, slotPills[0].anchoredPosition.x, 0.5f,
                        "F-165: P1 pill must remain rock-steady during neck-and-neck noise.");
                    Assert.AreEqual(p1InitialX, slotPills[1].anchoredPosition.x, 0.5f,
                        "F-165: P2 pill must remain rock-steady during neck-and-neck noise.");
                }

                // 2. Decisive overtake by P2 -> triggers serialized glide; immediate counter-overtake by P1 MUST wait!
                RaceCheckpoint[] cps = RaceCircuitEngine.GetCheckpoints(RaceMapType.CoastalCircuit);
                car1.position = cps[1].Position + Vector3.up * 1.2f; // Trigger CP1 cleanly
                yield return null;
                car1.position = cps[2].Position + Vector3.up * 1.2f; // Pull decisively ahead to CP2!
                float commitWait = 0f;
                while (smoother.DisplayedStandings[0].SlotIndex != 1 && commitWait < 0.35f)
                {
                    yield return null;
                    commitWait += Time.unscaledDeltaTime;
                }

                Assert.AreEqual(1, smoother.DisplayedStandings[0].SlotIndex, "Decisive overtake by P2 must commit cleanly.");
                Assert.IsTrue(smoother.IsTransitioning, "P2 overtake must enter serialized glide transition.");

                // Immediately jump P1 FAR ahead of P2 (CP1 -> CP2 -> CP3) while the first swap is STILL sliding!
                car0.position = cps[1].Position + Vector3.up * 1.2f;
                yield return null;
                car0.position = cps[2].Position + Vector3.up * 1.2f;
                yield return null;
                car0.position = cps[3].Position + Vector3.up * 1.2f;
                yield return null;

                Assert.AreEqual(1, smoother.DisplayedStandings[0].SlotIndex,
                    "F-165: While first position swap is still sliding/settling, HUD MUST NOT interrupt it with P1's counter-overtake!");

                // Wait for the first glide + post-swap settle hold to finish, verifying P1 takes 1ST cleanly right after!
                float elapsed = 0f;
                bool swappedToP1 = false;
                while (elapsed < 3.5f)
                {
                    yield return null;
                    elapsed += Time.unscaledDeltaTime;
                    if (smoother.DisplayedStandings[0].SlotIndex == 0)
                    {
                        swappedToP1 = true;
                        break;
                    }
                }
                Assert.IsTrue(swappedToP1, "F-165: After the first position change completes & settles, HUD must cleanly update to P1 in 1ST.");
                Assert.GreaterOrEqual(elapsed, 0.70f,
                    $"F-165: Second position swap must wait for first glide+settle before updating (elapsed={elapsed:F2}s).");
            }
            finally
            {
                GameModeConfig.ResetToDefaults();
                LogAssert.ignoreFailingMessages = false;
            }
        }

        private static void CaptureCamera(string path)
        {
            var cam = Camera.main;
            if (cam == null) return;
            var rt = new RenderTexture(1280, 720, 24);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            cam.targetTexture = prev;
            RenderTexture.active = null;
            UnityEngine.Object.Destroy(rt);
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.Destroy(tex);
        }

        private static void CaptureCameraWithUI(string path)
        {
            var cam = Camera.main;
            if (cam == null) return;
            var canvases = UnityEngine.Object.FindObjectsOfType<Canvas>(false);
            var saved = new System.Collections.Generic.List<(Canvas c, RenderMode mode, Camera worldCam, float planeDist)>();
            for (int i = 0; i < canvases.Length; i++)
            {
                Canvas c = canvases[i];
                if (c != null && c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay)
                {
                    saved.Add((c, c.renderMode, c.worldCamera, c.planeDistance));
                    c.renderMode = RenderMode.ScreenSpaceCamera;
                    c.worldCamera = cam;
                    c.planeDistance = 1.0f;
                }
            }
            Canvas.ForceUpdateCanvases();
            CaptureCamera(path);
            for (int i = 0; i < saved.Count; i++)
            {
                var s = saved[i];
                if (s.c != null)
                {
                    s.c.renderMode = s.mode;
                    s.c.worldCamera = s.worldCam;
                    s.c.planeDistance = s.planeDist;
                }
            }
        }
    }
}
