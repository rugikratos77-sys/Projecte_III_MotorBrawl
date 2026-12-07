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
    public class ClassicItemsRegressionPlayModeTests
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

        private IEnumerator LoadDerbyArenaWithFourCars()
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
        }

        [UnityTest]
        public IEnumerator Plunger_ThrowsReliablyInAllFourDirections_AndLatchesOntoRivalCar()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                yield return LoadDerbyArenaWithFourCars();

                var pmType = GetGameType("PlayersManager");
                var pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                Transform p0 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 0 });
                Transform p1 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 1 });
                Transform p2 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 2 });
                Transform p3 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 3 });

                var pvType = GetGameType("PlayerVehicleScript");
                var plungerThrowType = GetGameType("PlayerThrowPlunger");
                var plungerInstType = GetGameType("plungerInstance");

                Transform[] allCars = { p0, p1, p2, p3 };
                for (int i = 0; i < allCars.Length; i++)
                {
                    Component pv = allCars[i].GetComponent(pvType);
                    pvType.GetField("timerStartRace", AllFlags).SetValue(pv, -1f);
                    pvType.GetField("raceStarted", AllFlags).SetValue(pv, true);
                    pvType.GetField("iaEnabled", AllFlags).SetValue(pv, false);
                    allCars[i].GetComponent<Rigidbody>().velocity = Vector3.zero;
                }

                // Place P0 at open arena center and park rivals off the cardinal axes during 4-way throw test
                p0.position = new Vector3(0f, 1.0f, 0f);
                p0.rotation = Quaternion.identity;
                p1.position = new Vector3(13f, 1.0f, 13f);
                p2.position = new Vector3(-13f, 1.0f, 13f);
                p3.position = new Vector3(-13f, 1.0f, -13f);
                Physics.SyncTransforms();

                Component thrower = p0.GetComponent(plungerThrowType);
                Assert.IsNotNull(thrower);
                plungerThrowType.GetField("hasPlunger", AllFlags).SetValue(thrower, true);

                // 1. Verify all 4 directions launch cleanly without self-hit or ground slam
                Vector3[] dirs = { Vector3.forward, Vector3.back, Vector3.left, Vector3.right };
                foreach (Vector3 dir in dirs)
                {
                    plungerThrowType.GetMethod("Activate", AllFlags).Invoke(thrower, new object[] { dir });
                    yield return new WaitForFixedUpdate();
                    yield return new WaitForFixedUpdate();

                    GameObject activeObj = (GameObject)plungerThrowType.GetProperty("ActivePlungerInstance", AllFlags).GetValue(thrower);
                    Assert.IsNotNull(activeObj, $"Plunger failed to spawn when thrown in direction {dir}.");
                    Component pi = activeObj.GetComponent(plungerInstType);
                    bool hit = (bool)plungerInstType.GetField("plungerHit", AllFlags).GetValue(pi);
                    Assert.IsFalse(hit, $"Plunger prematurely hit shooter/floor when thrown in direction {dir}.");

                    Rigidbody pRb = activeObj.GetComponent<Rigidbody>();
                    float dot = Vector3.Dot(new Vector3(pRb.velocity.x, 0f, pRb.velocity.z).normalized, dir);
                    Assert.Greater(dot, 0.85f, $"Plunger velocity did not follow aim direction {dir}.");
                }

                // 2. Place rival P1 9m directly ahead and verify plunger latches & pulls rival toward shooter
                p1.position = new Vector3(0f, 1.0f, 9f);
                p1.rotation = Quaternion.identity;
                p1.GetComponent<Rigidbody>().velocity = Vector3.zero;
                Physics.SyncTransforms();

                float initialDist = Vector3.Distance(p0.position, p1.position);
                plungerThrowType.GetMethod("Activate", AllFlags).Invoke(thrower, new object[] { Vector3.forward });

                bool latched = false;
                for (int i = 0; i < 35; i++)
                {
                    yield return new WaitForFixedUpdate();
                    GameObject activeObj = (GameObject)plungerThrowType.GetProperty("ActivePlungerInstance", AllFlags).GetValue(thrower);
                    if (activeObj != null)
                    {
                        Component pi = activeObj.GetComponent(plungerInstType);
                        if ((bool)plungerInstType.GetField("plungerHit", AllFlags).GetValue(pi))
                        {
                            latched = true;
                            break;
                        }
                    }
                }

                Assert.IsTrue(latched, "Plunger thrown directly at rival car must latch reliably.");
                yield return new WaitForSeconds(0.25f);
                float afterDist = Vector3.Distance(p0.position, p1.position);
                Assert.Less(afterDist, initialDist - 0.5f, "Latched plunger must yank rival car toward shooter.");
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator PaintPistol_SpawnsVisibleGroundSplats_AndVisiblyCoatsAndSlowsHitCar()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                yield return LoadDerbyArenaWithFourCars();

                var pmType = GetGameType("PlayersManager");
                var pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                Transform p0 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 0 });
                Transform p1 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 1 });

                var pvType = GetGameType("PlayerVehicleScript");
                var paintGunPlayerType = GetGameType("PlayerPaintGun");
                var floorDecalType = GetGameType("FloorDecalScript");
                var coatType = GetGameType("MotorBrawl.Modifiers.CarPaintCoatEffect");

                Component p0Pv = p0.GetComponent(pvType);
                Component p1Pv = p1.GetComponent(pvType);
                pvType.GetField("timerStartRace", AllFlags).SetValue(p0Pv, -1f);
                pvType.GetField("raceStarted", AllFlags).SetValue(p0Pv, true);
                pvType.GetField("iaEnabled", AllFlags).SetValue(p0Pv, false);
                pvType.GetField("timerStartRace", AllFlags).SetValue(p1Pv, -1f);
                pvType.GetField("raceStarted", AllFlags).SetValue(p1Pv, true);
                pvType.GetField("iaEnabled", AllFlags).SetValue(p1Pv, false);

                p0.position = new Vector3(0f, 1.0f, -5f);
                p0.rotation = Quaternion.identity;
                p0.GetComponent<Rigidbody>().velocity = Vector3.zero;

                // Place rival car directly in the paint stream ~7m ahead so bullets coat both rival AND ground
                p1.position = new Vector3(0f, 1.0f, 2.0f);
                p1.rotation = Quaternion.identity;
                p1.GetComponent<Rigidbody>().velocity = Vector3.zero;
                Physics.SyncTransforms();

                Component paintGun = p0.GetComponent(paintGunPlayerType);
                Assert.IsNotNull(paintGun);
                paintGunPlayerType.GetField("hasPaintGun", AllFlags).SetValue(paintGun, true);
                paintGunPlayerType.GetMethod("Activate", AllFlags).Invoke(paintGun, new object[] { Quaternion.Euler(0f, 180f, 0f) });

                yield return new WaitForSeconds(0.95f);

                // 1. Verify visible floor paint splats spawned cleanly above the Derby surface overlay
                UnityEngine.Object[] decals = UnityEngine.Object.FindObjectsOfType(floorDecalType, false);
                int visiblePaintFloorCount = 0;
                for (int i = 0; i < decals.Length; i++)
                {
                    Component dec = decals[i] as Component;
                    if (dec == null || !dec.gameObject.CompareTag("Painting")) continue;
                    MeshRenderer mr = dec.GetComponent<MeshRenderer>();
                    if (mr != null && mr.enabled && mr.sharedMaterial != null &&
                        mr.sharedMaterial.name.Contains("PaintFloorSplatMat") &&
                        dec.transform.position.y > 0.04f)
                    {
                        visiblePaintFloorCount++;
                    }
                }
                Assert.GreaterOrEqual(visiblePaintFloorCount, 1,
                    "Paint Pistol must spawn clearly visible cartoon paint splats on top of the Derby/road floor.");

                // 2. F-033: Verify shooter car (p0) was NOT self-painted while firing, while rival car (p1) IS painted!
                bool shooterCoated = (bool)pvType.GetProperty("IsPaintCoated", AllFlags).GetValue(p0Pv);
                Assert.IsFalse(shooterCoated, "F-033: Shooter must NOT get affected by Paint Pistol while firing.");

                bool isCoated = (bool)pvType.GetProperty("IsPaintCoated", AllFlags).GetValue(p1Pv);
                Assert.IsTrue(isCoated, "Rival car hit by Paint Pistol must become paint-coated.");

                Component coat = p1.GetComponent(coatType);
                Assert.IsNotNull(coat, "Hit rival car must receive CarPaintCoatEffect visual component.");
                bool coatActive = (bool)coatType.GetProperty("IsActive", AllFlags).GetValue(coat);
                int patchCount = (int)coatType.GetProperty("ActivePatchCount", AllFlags).GetValue(coat);
                Assert.IsTrue(coatActive, "CarPaintCoatEffect must be active on the painted car.");
                Assert.GreaterOrEqual(patchCount, 4, "Painted car must display visible cartoon paint splatters on its body.");
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator OilGun_SpawnsVisibleOilSlicks_AndMakesAiBotsSpinOutAndSlip()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                yield return LoadDerbyArenaWithFourCars();

                var pmType = GetGameType("PlayersManager");
                var pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                Transform p0 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 0 });
                Transform aiCar = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 2 });

                var pvType = GetGameType("PlayerVehicleScript");
                var oilGunPlayerType = GetGameType("PlayerOilGun");
                var floorDecalType = GetGameType("FloorDecalScript");

                Component p0Pv = p0.GetComponent(pvType);
                Component aiPv = aiCar.GetComponent(pvType);
                pvType.GetField("timerStartRace", AllFlags).SetValue(p0Pv, -1f);
                pvType.GetField("raceStarted", AllFlags).SetValue(p0Pv, true);
                pvType.GetField("iaEnabled", AllFlags).SetValue(p0Pv, false);

                pvType.GetField("timerStartRace", AllFlags).SetValue(aiPv, -1f);
                pvType.GetField("raceStarted", AllFlags).SetValue(aiPv, true);
                pvType.GetField("iaEnabled", AllFlags).SetValue(aiPv, true);

                p0.position = new Vector3(0f, 1.0f, 4f);
                p0.rotation = Quaternion.identity;
                p0.GetComponent<Rigidbody>().velocity = Vector3.zero;
                aiCar.position = new Vector3(-14f, 1.0f, -14f);
                Physics.SyncTransforms();

                // 1. Fire Oil Gun behind P0 and verify visible oil slicks land on the Derby deck
                Component oilGun = p0.GetComponent(oilGunPlayerType);
                Assert.IsNotNull(oilGun);
                oilGunPlayerType.GetField("hasOilGun", AllFlags).SetValue(oilGun, true);
                oilGunPlayerType.GetMethod("Activate", AllFlags).Invoke(oilGun, null);

                yield return new WaitForSeconds(0.85f);

                UnityEngine.Object[] decals = UnityEngine.Object.FindObjectsOfType(floorDecalType, false);
                Transform firstOilSlick = null;
                int visibleOilFloorCount = 0;
                for (int i = 0; i < decals.Length; i++)
                {
                    Component dec = decals[i] as Component;
                    if (dec == null || !dec.gameObject.CompareTag("Oil")) continue;
                    MeshRenderer mr = dec.GetComponent<MeshRenderer>();
                    if (mr != null && mr.enabled && mr.sharedMaterial != null &&
                        mr.sharedMaterial.name.Contains("OilFloorSplatMat") &&
                        dec.transform.position.y > 0.04f)
                    {
                        visibleOilFloorCount++;
                        if (firstOilSlick == null) firstOilSlick = dec.transform;
                    }
                }
                Assert.GreaterOrEqual(visibleOilFloorCount, 3,
                    "Oil Gun must spawn clearly visible cartoon oil slicks on top of the floor.");
                Assert.IsNotNull(firstOilSlick);

                // 2. Drive the AI bot straight onto the visible oil slick and verify unmistakable oil spinout!
                Rigidbody aiRb = aiCar.GetComponent<Rigidbody>();
                aiCar.position = new Vector3(firstOilSlick.position.x, 1.0f, firstOilSlick.position.z);
                aiCar.rotation = Quaternion.identity;
                aiRb.velocity = new Vector3(0f, 0f, 12f);
                aiRb.angularVelocity = Vector3.zero;
                Physics.SyncTransforms();

                float maxObservedYawSpeed = 0f;
                bool aiEnteredSlip = false;
                for (int i = 0; i < 20; i++)
                {
                    yield return new WaitForFixedUpdate();
                    if ((bool)pvType.GetProperty("IsOilSlipping", AllFlags).GetValue(aiPv))
                        aiEnteredSlip = true;
                    float yawSpd = Mathf.Abs(aiRb.angularVelocity.y);
                    if (yawSpd > maxObservedYawSpeed) maxObservedYawSpeed = yawSpd;
                }

                Assert.IsTrue(aiEnteredSlip, "AI bot driving onto an oil slick must enter oil-slipping state.");
                Assert.Greater(maxObservedYawSpeed, 2.5f,
                    "AI bot on oil must visibly spin out and lose traction instead of driving straight on rails.");
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator RoadMode_MarioKartCountdownStartBoost_HeatsEngineShowsGaugeAndLaunchesTurbo()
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
                var pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                pmType.GetField("numOfPlayers", AllFlags).SetValue(pm, 2);

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;

                var tutType = GetGameType("TutorialWindow");
                Component tut = UnityEngine.Object.FindObjectOfType(tutType, true) as Component;
                if (tut != null) tutType.GetMethod("DismissNow", AllFlags).Invoke(tut, null);
                Time.timeScale = 1f;

                Transform p0 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 0 });
                var pvType = GetGameType("PlayerVehicleScript");
                var inputsType = GetGameType("PlayerInputs");
                var feedbackType = GetGameType("MotorBrawl.Player.RoadStartBoostFeedback");

                Component pv = p0.GetComponent(pvType);
                Component inp = p0.GetComponent(inputsType);
                pvType.GetField("iaEnabled", AllFlags).SetValue(pv, false);
                pvType.GetField("raceStarted", AllFlags).SetValue(pv, false);
                pvType.GetField("timerStartRace", AllFlags).SetValue(pv, 2.5f);
                pvType.GetField("touchingGround", AllFlags).SetValue(pv, true);

                // Hold gas via parsecP.forward during countdown to heat engine into the Golden Sweet Spot!
                object parsecP = inputsType.GetField("parsecP", AllFlags).GetValue(inp);
                parsecP.GetType().GetField("forward", AllFlags).SetValue(parsecP, true);
                inputsType.GetField("parsecP", AllFlags).SetValue(inp, parsecP);

                var startBoost = (StartBoostEngine)pvType.GetField("StartBoost", AllFlags).GetValue(pv);
                startBoost.Reset();
                startBoost.Step(true, 1.55f); // right inside SweetSpot (0.71)
                Assert.AreEqual(StartBoostZone.SweetSpot, startBoost.CurrentZone);

                yield return new WaitForFixedUpdate();

                Component fb = p0.GetComponent(feedbackType);
                Assert.IsNotNull(fb, "F-032: RoadStartBoostFeedback gauge must auto-attach during Road Mode countdown.");
                Assert.IsTrue((bool)feedbackType.GetProperty("IsGaugeVisible", AllFlags).GetValue(fb),
                    "F-032: Engine heat gauge must be visible during 3-2-1 countdown.");
                Assert.AreEqual("TURBO READY!", (string)feedbackType.GetProperty("DisplayedStatus", AllFlags).GetValue(fb));

                // Trigger GO! (timerStartRace <= 0) -> must launch with BIG TURBO velocity burst & "PERFECT TURBO!!" toast!
                pvType.GetField("timerStartRace", AllFlags).SetValue(pv, 0f);
                yield return new WaitForFixedUpdate();

                Assert.AreEqual(StartBoostResult.BigTurbo, startBoost.LastResult,
                    "F-032: Releasing GO in the golden Sweet Spot must award BigTurbo.");
                Assert.AreEqual("PERFECT TURBO!!", (string)feedbackType.GetProperty("DisplayedStatus", AllFlags).GetValue(fb));
                Rigidbody rb = p0.GetComponent<Rigidbody>();
                float launchHoriz = new Vector2(rb.velocity.x, rb.velocity.z).magnitude;
                Assert.GreaterOrEqual(launchHoriz, 16f,
                    $"F-032: Perfect start turbo must launch car forward strongly on GO (got {launchHoriz:F1}, vel={rb.velocity}).");
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }
    }
}
