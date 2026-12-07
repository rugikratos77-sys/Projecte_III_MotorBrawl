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
    public class NewItemsPlayModeTests
    {
        private const BindingFlags AllFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        private readonly List<GameObject> _spawned = new List<GameObject>();

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            GameModeConfig.ResetToDefaults();

            foreach (var go in _spawned)
            {
                if (go != null) UnityEngine.Object.Destroy(go);
            }
            _spawned.Clear();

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

        private GameObject CreateTestCar(string name, Vector3 pos)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.position = pos;
            Rigidbody rb = go.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.drag = 0f;
            _spawned.Add(go);
            return go;
        }

        [UnityTest]
        public IEnumerator ShockwaveModifier_PushesCloserRivalHarderThanFartherRival()
        {
            GameObject caster = CreateTestCar("CasterCar", Vector3.zero);
            GameObject nearRival = CreateTestCar("NearRival", new Vector3(2.0f, 0f, 0f));
            GameObject farRival = CreateTestCar("FarRival", new Vector3(6.0f, 0f, 0f));
            GameObject outOfRangeRival = CreateTestCar("OutOfRangeRival", new Vector3(10.0f, 0f, 0f));

            var shockwaveType = GetGameType("MotorBrawl.Modifiers.ShockwaveModifier");
            Assert.IsNotNull(shockwaveType);
            var shockwave = caster.AddComponent(shockwaveType);

            yield return new WaitForFixedUpdate();

            int pushed = (int)shockwaveType.GetMethod("Activate", AllFlags).Invoke(shockwave, null);
            Assert.AreEqual(2, pushed, "Only the 2 rivals within nerfed 7.5m radius should be pushed.");

            Vector3 casterVel = caster.GetComponent<Rigidbody>().velocity;
            Vector3 nearVel = nearRival.GetComponent<Rigidbody>().velocity;
            Vector3 farVel = farRival.GetComponent<Rigidbody>().velocity;
            Vector3 outVel = outOfRangeRival.GetComponent<Rigidbody>().velocity;

            Assert.AreEqual(0f, casterVel.magnitude, 0.05f, "Caster should not be pushed by its own Shockwave.");
            Assert.Greater(nearVel.magnitude, farVel.magnitude, "Closer rival must receive stronger Shockwave push.");
            Assert.Greater(farVel.magnitude, 1f, "Far rival within radius must still be pushed.");
            Assert.AreEqual(0f, outVel.magnitude, 0.05f, "Rival at 10m (outside nerfed 7.5m radius) must remain unaffected.");
        }

        [UnityTest]
        public IEnumerator GravityChaosModifier_PullsNearbyRivalsOnly_WithVisibleAura_ExcludesCasterAndFarRivals()
        {
            GameObject caster = CreateTestCar("CasterCar", new Vector3(0f, 1f, 0f));
            GameObject nearRival = CreateTestCar("NearRival", new Vector3(GravityChaosEngine.DefaultPullRadius * 0.6f, 1f, 0f));
            GameObject farRival = CreateTestCar("FarRival", new Vector3(20f, 1f, 0f));

            var gravType = GetGameType("MotorBrawl.Modifiers.GravityChaosModifier");
            Assert.IsNotNull(gravType);
            var grav = caster.AddComponent(gravType);
            // Speed up test duration slightly while testing full Pull -> Explosion transition
            gravType.GetField("pullDuration", AllFlags).SetValue(grav, 0.45f);

            var allCars = new List<Rigidbody>
            {
                caster.GetComponent<Rigidbody>(),
                nearRival.GetComponent<Rigidbody>(),
                farRival.GetComponent<Rigidbody>()
            };

            object singularity = gravType.GetMethod("Activate", AllFlags).Invoke(grav, new object[] { allCars, (int?)77 });
            Assert.IsNotNull(singularity);
            var singComp = singularity as Component;
            _spawned.Add(singComp.gameObject);

            Vector3 center = singComp.transform.position;
            Vector3 initialCasterPos = caster.transform.position;
            Vector3 initialFarPos = farRival.transform.position;
            Assert.AreEqual(initialCasterPos.x, center.x, 0.05f, "Black hole X must spawn at the triggering player's position.");
            Assert.AreEqual(initialCasterPos.z, center.z, 0.05f, "Black hole Z must spawn at the triggering player's position.");

            // Verify visible range aura visuals exist and are active
            Transform auraFill = singComp.transform.Find("BlackHoleAuraFill");
            Transform auraRim = singComp.transform.Find("BlackHoleAuraRim");
            Transform auraDome = singComp.transform.Find("BlackHoleAuraDome");
            Assert.IsNotNull(auraFill, "Black hole must render a visible ground aura disk.");
            Assert.IsNotNull(auraRim, "Black hole must render a visible glowing perimeter aura ring.");
            Assert.IsNotNull(auraDome, "Black hole must render a visible translucent aura dome.");
            Assert.IsTrue(auraRim.gameObject.activeInHierarchy && auraRim.GetComponent<LineRenderer>() != null);

            float initialNearDist = Vector3.Distance(nearRival.transform.position, center);

            // Let physics pull for ~0.25s (during Pulling phase)
            yield return new WaitForSeconds(0.25f);

            float midNearDist = Vector3.Distance(nearRival.transform.position, center);
            Assert.AreEqual(0f, Vector3.Distance(caster.transform.position, initialCasterPos), 0.05f,
                "Activator car must NOT be pulled by its own black hole.");
            Assert.AreEqual(0f, caster.GetComponent<Rigidbody>().velocity.magnitude, 0.05f,
                "Activator car velocity must remain unaffected during pull.");
            Assert.Less(midNearDist, initialNearDist, "Nearby rival inside short aura must be pulled toward black hole.");
            Assert.AreEqual(0f, Vector3.Distance(farRival.transform.position, initialFarPos), 0.05f,
                "Far rival outside short aura range must NOT be pulled.");
            Assert.AreEqual(0f, farRival.GetComponent<Rigidbody>().velocity.magnitude, 0.05f,
                "Far rival velocity must remain unaffected during pull.");

            // Wait until pull completes and explosion triggers
            yield return new WaitForSeconds(0.35f);

            bool hasExploded = (bool)singularity.GetType().GetProperty("HasExploded", AllFlags).GetValue(singularity);
            Assert.IsTrue(hasExploded, "Gravity Chaos singularity should detonate after brief pull duration.");

            // Activator and out-of-range far rival remain unaffected; caught nearby rival is launched
            Assert.AreEqual(0f, caster.GetComponent<Rigidbody>().velocity.magnitude, 0.05f,
                "Activator car must NOT be launched by its own black hole.");
            Assert.AreEqual(0f, farRival.GetComponent<Rigidbody>().velocity.magnitude, 0.05f,
                "Far rival outside range must NOT be launched on explosion.");
            Assert.Greater(nearRival.GetComponent<Rigidbody>().velocity.magnitude, 10f, "Nearby rival should be launched on explosion.");
        }

        [UnityTest]
        public IEnumerator ArenaBoxSystem_IncludesShockwaveAndGravityChaosIconsAndActivation()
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

                // Verify PlayersHUD has sprites for all 8 modifiers including SHOCKWAVE and GRAVITY_CHAOS
                var hudMgrType = GetGameType("PlayersHUDManager");
                var hudMgr = UnityEngine.Object.FindObjectOfType(hudMgrType, true) as Component;
                Assert.IsNotNull(hudMgr);
                var hud0 = hudMgrType.GetMethod("GetPlayerHUD", AllFlags).Invoke(hudMgr, new object[] { 0 }) as Component;
                Assert.IsNotNull(hud0);

                var sprites = (Sprite[])hud0.GetType().GetField("possibleModifiers", AllFlags).GetValue(hud0);
                var rmgType = GetGameType("RandomModifierGet");
                var enumType = rmgType.GetNestedType("ModifierTypes", AllFlags);
                int count = (int)Enum.Parse(enumType, "COUNT");
                Assert.AreEqual(9, count, "ModifierTypes.COUNT should include 6 existing + Shockwave + Gravity Chaos + Hot Potato Bomb.");
                Assert.GreaterOrEqual(sprites.Length, 9, "PlayersHUD.possibleModifiers should be auto-populated for all 9 modifiers.");
                Assert.IsNotNull(sprites[(int)Enum.Parse(enumType, "SHOCKWAVE")], "Shockwave HUD sprite should be loaded.");
                Assert.IsNotNull(sprites[(int)Enum.Parse(enumType, "GRAVITY_CHAOS")], "Gravity Chaos HUD sprite should be loaded.");
                Assert.IsNotNull(sprites[(int)Enum.Parse(enumType, "HOT_POTATO_BOMB")], "Hot Potato Bomb HUD sprite should be loaded.");

                // Verify Shockwave & Gravity Chaos shaders compiled cleanly
                Assert.IsNotNull(Shader.Find("MotorBrawl/URP/ShockwaveDistortion"), "ShockwaveDistortion shader should load.");
                Assert.IsNotNull(Shader.Find("MotorBrawl/URP/BlackHoleDistortion"), "BlackHoleDistortion shader should load.");

                // Equip and trigger both on Player 0
                Transform p0 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 0 });
                var rmg = p0.GetComponent(rmgType);
                var setMod = rmgType.GetMethod("SetModifier", AllFlags);

                object shockEnum = Enum.Parse(enumType, "SHOCKWAVE");
                setMod.Invoke(rmg, new[] { shockEnum });
                Assert.AreEqual(shockEnum, rmgType.GetField("currentModifier", AllFlags).GetValue(rmg));

                object gravEnum = Enum.Parse(enumType, "GRAVITY_CHAOS");
                setMod.Invoke(rmg, new[] { gravEnum });
                Assert.AreEqual(gravEnum, rmgType.GetField("currentModifier", AllFlags).GetValue(rmg));

                Assert.IsEmpty(unexpectedErrors, "Unexpected errors in ArenaBoxSystem test:\n" + string.Join("\n---\n", unexpectedErrors));
            }
            finally
            {
                Application.logMessageReceived -= logHandler;
                LogAssert.ignoreFailingMessages = false;
            }
        }
    }
}
