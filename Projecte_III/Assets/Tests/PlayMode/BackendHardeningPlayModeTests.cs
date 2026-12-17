using System;
using System.Collections;
using System.Reflection;
using MotorBrawl.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace MotorBrawl.Tests.PlayMode
{
    /// <summary>
    /// F-146: PlayMode runtime regression tests covering TTS fullwidth digits, modifier mid-effect
    /// disable cleanup, ExplosiveBarrel collision null-safety, MainVolume preference key alignment,
    /// VisualPolishManager VolumeComponent disposal, and F8 re-enable of PSX detail sync.
    /// </summary>
    public class BackendHardeningPlayModeTests
    {
        private static Type GetGameType(string typeName)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = asm.GetType(typeName);
                if (t != null) return t;
            }
            return null;
        }

        [UnityTest]
        public IEnumerator SillyChatTts_FullwidthUnicodeDigit_DoesNotThrow()
        {
            Type ttsType = GetGameType("MotorBrawl.Online.SillyChatTtsSynthesizer");
            Assert.IsNotNull(ttsType, "SillyChatTtsSynthesizer type should exist.");

            MethodInfo synthMethod = ttsType.GetMethod("SynthesizeFunnySamples", BindingFlags.Public | BindingFlags.Static);
            Assert.IsNotNull(synthMethod, "SynthesizeFunnySamples should be public static.");

            // Fullwidth Unicode digit '１' (U+FF11) used to match \d in Regex and throw FormatException in int.Parse
            float[] samples = null;
            Assert.DoesNotThrow(() =>
            {
                samples = synthMethod.Invoke(null, new object[] { "[la<１>] hola 123", 0, 22050 }) as float[];
            });
            Assert.IsNotNull(samples);
            Assert.Greater(samples.Length, 0, "SynthesizeFunnySamples must synthesize audio for fullwidth digit input.");
            yield return null;
        }

        [UnityTest]
        public IEnumerator BoostAndShockwave_DisableMidEffect_RestoresVehicleStateCleanly()
        {
            Type pvType = GetGameType("PlayerVehicleScript");
            Type boostType = GetGameType("BoostModifierScript");
            Type shockType = GetGameType("MotorBrawl.Modifiers.ShockwaveModifier");
            Assert.IsNotNull(pvType);
            Assert.IsNotNull(boostType);
            Assert.IsNotNull(shockType);

            GameObject casterGo = new GameObject("TestCasterCar");
            Rigidbody casterRb = casterGo.AddComponent<Rigidbody>();
            casterRb.useGravity = false;
            casterRb.drag = 1.75f;
            Component casterPv = casterGo.AddComponent(pvType);
            Component boost = casterGo.AddComponent(boostType);
            Component shock = casterGo.AddComponent(shockType);

            GameObject rivalGo = new GameObject("TestRivalCar");
            rivalGo.transform.position = new Vector3(0f, 0f, 3.5f);
            Rigidbody rivalRb = rivalGo.AddComponent<Rigidbody>();
            rivalRb.useGravity = false;
            rivalGo.AddComponent<BoxCollider>();
            Component rivalPv = rivalGo.AddComponent(pvType);

            yield return null;

            // Fire two overlapping boosts so initialDrag is tested across back-to-back activations
            MethodInfo activeMethod = boostType.GetMethod("Active", BindingFlags.Public | BindingFlags.Instance);
            Assert.IsNotNull(activeMethod);
            activeMethod.Invoke(boost, new object[] { Vector3.forward, 1.0f, 1.0f });
            activeMethod.Invoke(boost, new object[] { Vector3.forward, 1.0f, 1.0f });

            FieldInfo dashField = pvType.GetField("dash", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            FieldInfo dashCollidedField = pvType.GetField("dashCollided", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.IsNotNull(dashField);
            Assert.IsNotNull(dashCollidedField);

            Assert.AreEqual(0f, casterRb.drag, 0.001f);
            Assert.IsTrue((bool)dashField.GetValue(casterPv));

            // Disable mid-boost -> drag and dash flag must immediately restore to original 1.75f & false
            casterGo.SetActive(false);
            Assert.AreEqual(1.75f, casterRb.drag, 0.001f, "Overlapping BoostModifier must preserve and restore initialDrag.");
            Assert.IsFalse((bool)dashField.GetValue(casterPv), "BoostModifier OnDisable must clear dash.");

            // Re-enable and fire Shockwave against nearby rival, then disable caster mid-knockback
            casterGo.SetActive(true);
            yield return null;
            MethodInfo shockActivate = shockType.GetMethod("Activate", BindingFlags.Public | BindingFlags.Instance);
            Assert.IsNotNull(shockActivate);
            int pushed = (int)shockActivate.Invoke(shock, null);
            Assert.GreaterOrEqual(pushed, 1, "Shockwave should push nearby test rival.");
            Assert.IsTrue((bool)dashCollidedField.GetValue(rivalPv));

            casterGo.SetActive(false);
            Assert.IsFalse((bool)dashCollidedField.GetValue(rivalPv),
                "ShockwaveModifier OnDisable must release dashCollided on all locked rivals.");

            UnityEngine.Object.Destroy(casterGo);
            UnityEngine.Object.Destroy(rivalGo);
            yield return null;
        }

        [UnityTest]
        public IEnumerator BarrelCollision_ExplosiveBarrelHit_DoesNotThrowWithInactiveExplosionChild()
        {
            Type barrelScriptType = GetGameType("BarrelScript");
            Type barrelCollisionType = GetGameType("BarrelCollision");
            Type barrelExplosionType = GetGameType("BarrelExplosion");
            Assert.IsNotNull(barrelScriptType);
            Assert.IsNotNull(barrelCollisionType);
            Assert.IsNotNull(barrelExplosionType);

            GameObject root = new GameObject("TestExplosiveBarrel");
            GameObject child = new GameObject("BarrelMesh");
            child.transform.SetParent(root.transform, false);
            child.AddComponent<MeshRenderer>();
            child.AddComponent<CapsuleCollider>();
            Component bc = child.AddComponent(barrelCollisionType);

            GameObject expObj = new GameObject("Explosion");
            expObj.transform.SetParent(child.transform, false);
            SphereCollider expSphere = expObj.AddComponent<SphereCollider>();
            expSphere.isTrigger = true;
            expSphere.radius = 4f;
            expObj.AddComponent(barrelExplosionType);

            // Default BarrelType enum value 0 is EXPLOSIVE
            root.AddComponent(barrelScriptType);

            GameObject playerCar = new GameObject("TestPlayerCar");
            playerCar.tag = "PlayerVehicle";
            BoxCollider playerCol = playerCar.AddComponent<BoxCollider>();

            yield return null;
            Assert.IsFalse(expObj.activeSelf, "BarrelScript.Start should deactivate explosion child until triggered.");

            MethodInfo onTriggerEnter = barrelCollisionType.GetMethod("OnTriggerEnter", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(onTriggerEnter);
            Assert.DoesNotThrow(() => onTriggerEnter.Invoke(bc, new object[] { playerCol }),
                "BarrelCollision must not throw ArgumentNullException when explosion SphereCollider is inactive.");

            yield return null;
            Assert.IsTrue(expObj.activeSelf, "Explosive barrel should activate its explosion after player impact.");

            UnityEngine.Object.Destroy(root);
            UnityEngine.Object.Destroy(playerCar);
            yield return null;
        }

        [UnityTest]
        public IEnumerator VisualPolish_OnDestroyCleansVolumeComponents_AndF8ReenablesPsxSync()
        {
            Type vpmType = GetGameType("MotorBrawl.Visuals.VisualPolishManager");
            Type syncType = GetGameType("MotorBrawl.Visuals.PsxDetailVisibilitySync");
            Type stylizerType = GetGameType("MotorBrawl.Visuals.CarToonStylizer");
            Type gradType = GetGameType("UseGradientMaterials");
            Assert.IsNotNull(vpmType);
            Assert.IsNotNull(syncType);
            Assert.IsNotNull(stylizerType);
            Assert.IsNotNull(gradType);

            PropertyInfo enhancedProp = vpmType.GetProperty("EnhancedVisualsEnabled", BindingFlags.Public | BindingFlags.Static);
            PropertyInfo instanceProp = vpmType.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
            bool origEnabled = (bool)enhancedProp.GetValue(null);

            Component existingVpm = instanceProp != null ? instanceProp.GetValue(null) as Component : null;
            if (existingVpm != null)
            {
                UnityEngine.Object.Destroy(existingVpm.gameObject);
                yield return null;
                yield return null;
            }

            GameObject vpmGo = new GameObject("TestVisualPolishManager");
            Component vpm = vpmGo.AddComponent(vpmType);
            GameObject syncGo = new GameObject("TestPsxDetailSync");
            syncGo.AddComponent(syncType);

            yield return null;
            yield return null;

            // Toggle F8 off then back on -> PsxDetailVisibilitySync MUST re-enable!
            enhancedProp.SetValue(null, true);
            Assert.IsTrue(syncGo.activeSelf);
            enhancedProp.SetValue(null, false);
            Assert.IsFalse(syncGo.activeSelf);
            enhancedProp.SetValue(null, true);
            Assert.IsTrue(syncGo.activeSelf, "PsxDetailVisibilitySync must re-enable when EnhancedVisualsEnabled turns back on.");

            // Verify null-safety of CarToonStylizer.TryGetOriginalMaterial and UseGradientMaterials.GetColor
            MethodInfo tryGetOrig = stylizerType.GetMethod("TryGetOriginalMaterial", BindingFlags.Public | BindingFlags.Static);
            object[] tryArgs = { null, null };
            bool foundOrig = false;
            Assert.DoesNotThrow(() => foundOrig = (bool)tryGetOrig.Invoke(null, tryArgs));
            Assert.IsFalse(foundOrig);
            Assert.IsNull(tryArgs[1]);

            MethodInfo getColorStr = gradType.GetMethod("GetColor", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(string) }, null);
            Assert.DoesNotThrow(() => getColorStr.Invoke(null, new object[] { null }));

            // Capture VolumeProfile & its components before destroying VisualPolishManager
            VolumeProfile profile = vpmType.GetProperty("RuntimeProfile", BindingFlags.Public | BindingFlags.Instance)?.GetValue(vpm) as VolumeProfile;
            Assert.IsNotNull(profile);
            VolumeComponent[] components = profile.components.ToArray();
            Assert.Greater(components.Length, 0);

            UnityEngine.Object.Destroy(vpmGo);
            UnityEngine.Object.Destroy(syncGo);
            yield return null;
            yield return null;

            Assert.IsTrue(profile == null, "RuntimeProfile must be destroyed in VisualPolishManager.OnDestroy.");
            for (int i = 0; i < components.Length; i++)
                Assert.IsTrue(components[i] == null, $"VolumeComponent #{i} must be destroyed to prevent ScriptableObject leaks.");

            enhancedProp.SetValue(null, origEnabled);
        }

        [UnityTest]
        public IEnumerator AudioManager_ReadSavedVolume_PrefersMainVolumeAndClampsNaN()
        {
            Type amType = GetGameType("AudioManager");
            Assert.IsNotNull(amType);

            MethodInfo readMethod = amType.GetMethod("ReadSavedVolume", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(readMethod, "AudioManager.ReadSavedVolume should exist.");

            bool hadMain = PlayerPrefs.HasKey("MainVolume");
            float prevMain = PlayerPrefs.GetFloat("MainVolume", 1f);
            bool hadGlobal = PlayerPrefs.HasKey("GlobalVolume");
            float prevGlobal = PlayerPrefs.GetFloat("GlobalVolume", 1f);
            try
            {
                PlayerPrefs.SetFloat("GlobalVolume", 0.9f);
                PlayerPrefs.SetFloat("MainVolume", 0.37f);
                float resolved = (float)readMethod.Invoke(null, new object[] { "MainVolume", "GlobalVolume", 1.0f });
                Assert.AreEqual(0.37f, resolved, 0.001f, "AudioManager must prioritize MainVolume written by scene SetVolume slider.");

                PlayerPrefs.SetFloat("MainVolume", float.NaN);
                float nanResolved = (float)readMethod.Invoke(null, new object[] { "MainVolume", "GlobalVolume", 0.8f });
                Assert.AreEqual(0.8f, nanResolved, 0.001f, "NaN volume pref must fall back cleanly.");
            }
            finally
            {
                if (hadMain) PlayerPrefs.SetFloat("MainVolume", prevMain);
                else PlayerPrefs.DeleteKey("MainVolume");
                if (hadGlobal) PlayerPrefs.SetFloat("GlobalVolume", prevGlobal);
                else PlayerPrefs.DeleteKey("GlobalVolume");
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator F158_Spatula_ExtendsStraightNotCurved_AndThrowsNearbyEnemy()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                foreach (var oldPm in GameObject.FindGameObjectsWithTag("PlayersManager"))
                    if (oldPm != null) UnityEngine.Object.Destroy(oldPm);
                yield return null;

                MotorBrawl.Core.GameModeConfig.SelectExplicitMode(MotorBrawl.Core.MatchMode.Deathmatch);
                MotorBrawl.Core.GameModeConfig.CurrentMapType = MotorBrawl.Core.ArenaMapType.Road;

                UnityEngine.SceneManagement.SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                Type pmType = GetGameType("PlayersManager");
                Component pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                Assert.IsNotNull(pm);
                pmType.GetField("numOfPlayers", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).SetValue(pm, 2);

                UnityEngine.SceneManagement.SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;

                Type tutType = GetGameType("TutorialWindow");
                Component tut = UnityEngine.Object.FindObjectOfType(tutType, true) as Component;
                if (tut != null) tutType.GetMethod("DismissNow", BindingFlags.Public | BindingFlags.Instance).Invoke(tut, null);
                Time.timeScale = 1f;
                yield return null;

                MethodInfo getPlayer = pmType.GetMethod("GetPlayer", BindingFlags.Public | BindingFlags.Instance);
                Transform p0 = getPlayer.Invoke(pm, new object[] { 0 }) as Transform;
                Transform p1 = getPlayer.Invoke(pm, new object[] { 1 }) as Transform;
                Assert.IsNotNull(p0);
                Assert.IsNotNull(p1);

                Type spatulaType = GetGameType("Spatula");
                Component spatula = p0.GetComponent(spatulaType);
                Assert.IsNotNull(spatula, "P0 must have Spatula component.");

                // Activate Spatula identically to RandomModifierGet
                spatulaType.GetMethod("ActivateSpatula", BindingFlags.Public | BindingFlags.Instance)
                    .Invoke(spatula, new object[] { Quaternion.Euler(90f, 180f, 0f), true });
                yield return null;
                yield return null;

                FieldInfo spatGoField = spatulaType.GetField("spatulaGameObject", BindingFlags.NonPublic | BindingFlags.Instance);
                GameObject spatGo = spatGoField.GetValue(spatula) as GameObject;
                Assert.IsNotNull(spatGo);
                Assert.IsTrue(spatGo.activeSelf, "F-158: Spatula GameObject must activate.");

                // Verify localRotation stays cleanly in the (0, y, z, 0) vertical swing plane (never curved sideways by nonzero w!)
                Quaternion lr = spatGo.transform.localRotation;
                Assert.AreEqual(0f, lr.x, 0.01f, $"F-158: Spatula localRotation.x must be 0 (got {lr}).");
                Assert.AreEqual(0f, lr.w, 0.01f, $"F-158: Spatula localRotation.w must be 0 so it is not curved sideways (got {lr}).");

                // Position P1 right at the Spatula tip, advance timer into throw window (<= 2.4f), and verify enemy is flung!
                Transform tip = spatGo.transform.childCount > 0 ? spatGo.transform.GetChild(0) : spatGo.transform;
                p1.gameObject.SetActive(true);
                if (p1.parent != null) p1.parent.gameObject.SetActive(true);
                p1.position = tip.position + Vector3.up * 0.1f;
                Rigidbody p1Rb = p1.GetComponent<Rigidbody>();
                Assert.IsNotNull(p1Rb);
                p1Rb.isKinematic = false;
                p1Rb.position = p1.position;
                p1Rb.velocity = Vector3.zero;
                Physics.SyncTransforms();

                spatulaType.GetField("spatulaTimer", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(spatula, 2.3f);
                FieldInfo ignitedField = spatulaType.GetField("spatulaIgnited", BindingFlags.NonPublic | BindingFlags.Instance);
                float peakUpVel = p1Rb.velocity.y;
                float peakHeight = p1.position.y;
                for (int step = 0; step < 6; step++)
                {
                    yield return null;
                    if (p1Rb.velocity.y > peakUpVel) peakUpVel = p1Rb.velocity.y;
                    if (p1.position.y > peakHeight) peakHeight = p1.position.y;
                    if ((bool)ignitedField.GetValue(spatula) && peakUpVel > 10f) break;
                }

                Assert.IsTrue((bool)ignitedField.GetValue(spatula),
                    "F-158: Spatula must ignite when enemy car is at its tip.");
                Assert.Greater(peakUpVel, 10f,
                    $"F-158: Spatula must launch nearby enemy upward (peakUpVel={peakUpVel:F2}, peakY={peakHeight:F2}, curVel={p1Rb.velocity}).");
            }
            finally
            {
                Time.timeScale = 1f;
                foreach (var oldPm in GameObject.FindGameObjectsWithTag("PlayersManager"))
                    if (oldPm != null) UnityEngine.Object.Destroy(oldPm);
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F159_OilGun_AlwaysSpawnsStrictlyBehindCarInDerbyAndRace()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                // Verify both Derby Arena (car facing East -> rear is West) and Race Mode (car facing North -> rear is South)
                var cases = new[]
                {
                    new { Mode = MotorBrawl.Core.MatchMode.Deathmatch, Map = MotorBrawl.Core.ArenaMapType.DerbyArena, Yaw = 90f, Label = "Derby" },
                    new { Mode = MotorBrawl.Core.MatchMode.RaceMode,   Map = MotorBrawl.Core.ArenaMapType.DerbyArena, Yaw = 0f,  Label = "Race" }
                };

                Type pmType = GetGameType("PlayersManager");
                Type tutType = GetGameType("TutorialWindow");
                Type pvType = GetGameType("PlayerVehicleScript");
                Type rmgType = GetGameType("RandomModifierGet");
                Type oilBulletType = GetGameType("OilBulletScript");
                object oilEnum = Enum.Parse(rmgType.GetNestedType("ModifierTypes", BindingFlags.Public | BindingFlags.NonPublic), "OIL");

                foreach (var c in cases)
                {
                    foreach (var oldPm in GameObject.FindGameObjectsWithTag("PlayersManager"))
                        if (oldPm != null) UnityEngine.Object.Destroy(oldPm);
                    yield return null;

                    MotorBrawl.Core.GameModeConfig.SelectExplicitMode(c.Mode);
                    MotorBrawl.Core.GameModeConfig.CurrentMapType = c.Map;

                    UnityEngine.SceneManagement.SceneManager.LoadScene("Current Building Scene");
                    yield return null;
                    yield return null;

                    Component pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                    Assert.IsNotNull(pm);
                    pmType.GetField("numOfPlayers", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).SetValue(pm, 2);

                    UnityEngine.SceneManagement.SceneManager.LoadScene("ProceduralMapSceneTest");
                    yield return null;
                    yield return null;

                    Component tut = UnityEngine.Object.FindObjectOfType(tutType, true) as Component;
                    if (tut != null) tutType.GetMethod("DismissNow", BindingFlags.Public | BindingFlags.Instance).Invoke(tut, null);
                    Time.timeScale = 1f;
                    yield return null;

                    MethodInfo getPlayer = pmType.GetMethod("GetPlayer", BindingFlags.Public | BindingFlags.Instance);
                    Transform p0 = getPlayer.Invoke(pm, new object[] { 0 }) as Transform;
                    Assert.IsNotNull(p0);

                    Component pv = p0.GetComponent(pvType);
                    Component rmg = p0.GetComponent(rmgType);
                    Assert.IsNotNull(pv);
                    Assert.IsNotNull(rmg);

                    // Ensure human player (useCameraRelative == true in Derby/Race), race active, settled on real ground contact
                    pvType.GetField("timerStartRace", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).SetValue(pv, -1f);
                    pvType.GetField("raceStarted", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).SetValue(pv, true);
                    pvType.GetField("startAcceleration", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).SetValue(pv, true);
                    pvType.GetField("iaEnabled", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).SetValue(pv, false);
                    Rigidbody rb = p0.GetComponent<Rigidbody>();
                    if (c.Mode == MotorBrawl.Core.MatchMode.Deathmatch)
                        p0.position = new Vector3(0f, 0.65f, 0f);
                    else
                        p0.position = new Vector3(p0.position.x, 0.65f, p0.position.z);
                    p0.rotation = Quaternion.Euler(0f, c.Yaw, 0f);
                    if (rb != null)
                    {
                        rb.velocity = Vector3.zero;
                        rb.angularVelocity = Vector3.zero;
                        rb.rotation = p0.rotation;
                    }
                    Physics.SyncTransforms();

                    // Let WheelColliders settle onto real deck/tarmac so touchingGround stays true in Update()
                    yield return new WaitForSeconds(0.25f);
                    p0.rotation = Quaternion.Euler(0f, c.Yaw, 0f);
                    if (rb != null)
                    {
                        rb.velocity = Vector3.zero;
                        rb.angularVelocity = Vector3.zero;
                        rb.rotation = p0.rotation;
                    }
                    Physics.SyncTransforms();

                    Vector3 expectedRear = -p0.forward;
                    expectedRear.y = 0f;
                    expectedRear.Normalize();

                    rmgType.GetMethod("SetModifier", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).Invoke(rmg, new[] { oilEnum });
                    rmgType.GetField("canUseModifier", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).SetValue(rmg, true);
                    rmgType.GetField("IAUp", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).SetValue(rmg, true);
                    rmgType.GetField("IADown", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).SetValue(rmg, false);
                    rmgType.GetField("IALeft", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).SetValue(rmg, false);
                    rmgType.GetField("IARight", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).SetValue(rmg, false);
                    rmgType.GetField("IAItemTrigger", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).SetValue(rmg, true);

                    yield return new WaitForFixedUpdate();
                    yield return new WaitForFixedUpdate();

                    rmgType.GetField("IAUp", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).SetValue(rmg, false);
                    rmgType.GetField("IAItemTrigger", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).SetValue(rmg, false);

                    UnityEngine.Object[] bullets = UnityEngine.Object.FindObjectsOfType(oilBulletType, false);
                    Assert.GreaterOrEqual(bullets.Length, 8, $"F-159 ({c.Label}): Firing Oil must spawn oil droplets.");

                    Vector3 avgOffset = Vector3.zero;
                    Vector3 avgVel = Vector3.zero;
                    int velCount = 0;
                    for (int i = 0; i < bullets.Length; i++)
                    {
                        Component b = bullets[i] as Component;
                        if (b == null) continue;
                        Vector3 d = b.transform.position - p0.position;
                        d.y = 0f;
                        avgOffset += d;

                        Rigidbody brb = b.GetComponent<Rigidbody>();
                        if (brb != null)
                        {
                            Vector3 v = brb.velocity;
                            v.y = 0f;
                            avgVel += v;
                            velCount++;
                        }
                        UnityEngine.Object.Destroy(b.gameObject);
                    }

                    Assert.Greater(avgOffset.sqrMagnitude, 0.01f, $"F-159 ({c.Label}): Oil droplets must be offset from car center.");
                    float posDot = Vector3.Dot(avgOffset.normalized, expectedRear);
                    Assert.Greater(posDot, 0.85f,
                        $"F-159 ({c.Label}): Oil droplets must spawn strictly behind the car ({expectedRear}), not camera forward! dot={posDot:F2}, avgOffset={avgOffset / bullets.Length}");

                    Assert.Greater(velCount, 0);
                    float velDot = Vector3.Dot(avgVel.normalized, expectedRear);
                    Assert.Greater(velDot, 0.70f,
                        $"F-159 ({c.Label}): Oil droplets must spray strictly behind the car ({expectedRear})! dot={velDot:F2}, avgVel={avgVel / velCount}");
                }
            }
            finally
            {
                Time.timeScale = 1f;
                MotorBrawl.Core.GameModeConfig.SelectExplicitMode(MotorBrawl.Core.MatchMode.Deathmatch);
                MotorBrawl.Core.GameModeConfig.CurrentMapType = MotorBrawl.Core.ArenaMapType.Road;
                foreach (var oldPm in GameObject.FindGameObjectsWithTag("PlayersManager"))
                    if (oldPm != null) UnityEngine.Object.Destroy(oldPm);
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F160_RaceMode_DisablesPsxJitter_CarvesFigure8CrossoverVisuals_AndRestoresJitterOnExit()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                foreach (var oldPm in GameObject.FindGameObjectsWithTag("PlayersManager"))
                    if (oldPm != null) UnityEngine.Object.Destroy(oldPm);
                yield return null;

                // 1. Load Construction Yard Figure-8 Race Circuit
                MotorBrawl.Core.GameModeConfig.SelectExplicitMode(MotorBrawl.Core.MatchMode.RaceMode);
                MotorBrawl.Core.GameModeConfig.CurrentRaceMapType = MotorBrawl.Core.RaceMapType.ConstructionYard;

                UnityEngine.SceneManagement.SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                Type pmType = GetGameType("PlayersManager");
                Component pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                Assert.IsNotNull(pm);
                pmType.GetField("numOfPlayers", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).SetValue(pm, 2);

                UnityEngine.SceneManagement.SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return null;

                // Global PSX vertex jitter / sub-pixel static must be disabled in Race Mode
                Assert.AreEqual(1f, Shader.GetGlobalFloat("_MB_DisablePsxJitter"), 0.01f,
                    "F-160: _MB_DisablePsxJitter must be 1.0 in Race Mode to eliminate visual trembling.");

                // F-163: Race Mode RetroPixelatePass uses crisp integer-scaled 360p pixelation & 0.34 dither so pixelation is clearly noticeable!
                Type crtType = GetGameType("MotorBrawl.Visuals.RetroCrtOverlay");
                Material pixMat = crtType.GetMethod("GetSharedPixelateMaterial", BindingFlags.Public | BindingFlags.Static)
                    .Invoke(null, null) as Material;
                Assert.IsNotNull(pixMat, "F-163: Shared RetroPixelatePass material must exist.");
                Assert.AreEqual(360f, pixMat.GetFloat("_PixelHeight"), 0.1f, "F-163: Race Mode must use crisp 360p pixel height.");
                Assert.AreEqual(28f, pixMat.GetFloat("_ColorSteps"), 0.1f, "F-163: Race Mode must use 28 color steps.");
                Assert.AreEqual(0.34f, pixMat.GetFloat("_DitherStrength"), 0.01f, "F-163: Race Mode must use 0.34 dither strength.");

                // Visual deck mesh must be distinct from physics collider mesh and have ZERO coplanar top triangles inside crossover
                GameObject deckGo = GameObject.Find("RaceCircuitDeck");
                Assert.IsNotNull(deckGo, "F-160: RaceCircuitDeck must exist.");
                Mesh visualMesh = deckGo.GetComponent<MeshFilter>().sharedMesh;
                Mesh colliderMesh = deckGo.GetComponent<MeshCollider>().sharedMesh;
                Assert.IsNotNull(visualMesh);
                Assert.IsNotNull(colliderMesh);
                Assert.AreNotSame(visualMesh, colliderMesh,
                    "F-160: Visual deck mesh must be carved separately from the continuous flat physics collider mesh.");

                Vector3[] vVerts = visualMesh.vertices;
                int overlappingTopTris = 0;
                for (int sm = 0; sm < 2; sm++) // Submesh 0 (asphalt) & 1 (gravel) top faces
                {
                    int[] tris = visualMesh.GetTriangles(sm);
                    for (int t = 0; t < tris.Length; t += 3)
                    {
                        Vector3 cen = (vVerts[tris[t]] + vVerts[tris[t + 1]] + vVerts[tris[t + 2]]) / 3f;
                        if (MotorBrawl.Core.RaceCircuitEngine.IsInsideConstructionCrossover(cen, 7.5f) && cen.y >= -0.05f)
                            overlappingTopTris++;
                    }
                }
                Assert.AreEqual(0, overlappingTopTris,
                    "F-160: Carved visual ribbon must have ZERO coplanar top-surface triangles inside the Figure-8 crossover.");

                // Calm industrial chasm floor tiling (<= 10x10) & crisp railroad clearance (>= 0.08m)
                GameObject chasm = GameObject.Find("ConstructionIndustrialChasm");
                Assert.IsNotNull(chasm);
                Material chasmMat = chasm.GetComponent<MeshRenderer>().sharedMaterial;
                Vector2 chasmScale = chasmMat.HasProperty("_BaseMap") ? chasmMat.GetTextureScale("_BaseMap") : chasmMat.mainTextureScale;
                Assert.LessOrEqual(chasmScale.x, 10f, $"F-160: Chasm tiling must be calm (<=10x10), got {chasmScale}.");

                GameObject rail0 = GameObject.Find("ConstructionRailTrack_0");
                Assert.IsNotNull(rail0);
                Assert.GreaterOrEqual(rail0.transform.position.y, 0.08f,
                    "F-160: Railroad tracks must sit cleanly above asphalt to eliminate Z-fighting.");

                // 2. Load Coastal Race Circuit and verify jitter suppression + clean bay material
                MotorBrawl.Core.GameModeConfig.CurrentRaceMapType = MotorBrawl.Core.RaceMapType.CoastalCircuit;
                UnityEngine.SceneManagement.SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return null;

                Assert.AreEqual(1f, Shader.GetGlobalFloat("_MB_DisablePsxJitter"), 0.01f,
                    "F-160: _MB_DisablePsxJitter must be 1.0 on Coastal Race Circuit too.");
                GameObject bay = GameObject.Find("RaceCoastalBay");
                Assert.IsNotNull(bay);
                Material bayMat = bay.GetComponent<MeshRenderer>().sharedMaterial;
                if (bayMat.HasProperty("_PsxCrushScale"))
                    Assert.AreEqual(0f, bayMat.GetFloat("_PsxCrushScale"), 0.001f);

                // 3. Leaving Race Mode must restore _MB_DisablePsxJitter back to 0.0!
                MotorBrawl.Core.GameModeConfig.SelectExplicitMode(MotorBrawl.Core.MatchMode.Deathmatch);
                MotorBrawl.Core.GameModeConfig.CurrentMapType = MotorBrawl.Core.ArenaMapType.Road;
                UnityEngine.SceneManagement.SceneManager.LoadScene("Menu");
                yield return null;
                yield return null;

                Assert.AreEqual(0f, Shader.GetGlobalFloat("_MB_DisablePsxJitter"), 0.01f,
                    "F-160: _MB_DisablePsxJitter must reset to 0.0 when leaving Race Mode.");
            }
            finally
            {
                Shader.SetGlobalFloat("_MB_DisablePsxJitter", 0f);
                Time.timeScale = 1f;
                MotorBrawl.Core.GameModeConfig.SelectExplicitMode(MotorBrawl.Core.MatchMode.Deathmatch);
                MotorBrawl.Core.GameModeConfig.CurrentMapType = MotorBrawl.Core.ArenaMapType.Road;
                MotorBrawl.Core.GameModeConfig.CurrentRaceMapType = MotorBrawl.Core.RaceMapType.CoastalCircuit;
                foreach (var oldPm in GameObject.FindGameObjectsWithTag("PlayersManager"))
                    if (oldPm != null) UnityEngine.Object.Destroy(oldPm);
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F161_ModeSelector_SingleInputHoldAcrossGlobalMenuInputsFrames_SwitchesOnlyOnce()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                MotorBrawl.Core.GameModeConfig.ResetToDefaults();
                UnityEngine.SceneManagement.SceneManager.LoadScene("Menu");
                yield return null;
                yield return null;

                Type modeUiType = GetGameType("MotorBrawl.HotPotato.MainMenuModeSelectorUI");
                Component modeUi = UnityEngine.Object.FindObjectOfType(modeUiType, true) as Component;
                Assert.IsNotNull(modeUi, "F-161: MainMenuModeSelectorUI must exist in Menu.");

                // Open modal on Deathmatch (index 0)
                modeUiType.GetMethod("OpenModeMenu", BindingFlags.Public | BindingFlags.Instance)
                    .Invoke(modeUi, new object[] { null, null });
                yield return null;
                yield return null;

                Assert.AreEqual(MotorBrawl.Core.MatchMode.Deathmatch, MotorBrawl.Core.GameModeConfig.CurrentMode);

                // Verify EventSystem Navigation is disabled on carousel buttons so Space/Enter/A never double-submits
                var nextBtn = modeUiType.GetProperty("NextModeArrowButton", BindingFlags.Public | BindingFlags.Instance)
                    .GetValue(modeUi) as UnityEngine.UI.Button;
                Assert.IsNotNull(nextBtn);
                Assert.AreEqual(UnityEngine.UI.Navigation.Mode.None, nextBtn.navigation.mode,
                    "F-161: Modal buttons must disable EventSystem navigation to avoid double-triggering.");

                // Simulate GlobalMenuInputs holding Right pressed across 4 consecutive frames (the exact odd/even double-fire bug!)
                FieldInfo globalField = modeUiType.GetField("_globalInputs", BindingFlags.NonPublic | BindingFlags.Instance);
                Component globalInputs = globalField.GetValue(modeUi) as Component;
                Assert.IsNotNull(globalInputs, "F-161: _globalInputs should be bound in Menu.");

                // Disable GlobalMenuInputs.Update so our simulated held press persists across 4 frames cleanly
                ((Behaviour)globalInputs).enabled = false;
                FieldInfo rightDataField = globalInputs.GetType().GetField("RightData", BindingFlags.Public | BindingFlags.Instance);
                object rightData = rightDataField.GetValue(globalInputs);
                FieldInfo pressedField = rightData.GetType().GetField("pressed", BindingFlags.Public | BindingFlags.Instance);

                pressedField.SetValue(rightData, true);
                rightDataField.SetValue(globalInputs, rightData);
                for (int f = 0; f < 4; f++)
                    yield return null;

                Assert.AreEqual(MotorBrawl.Core.MatchMode.CrownRush, MotorBrawl.Core.GameModeConfig.CurrentMode,
                    "F-161: Holding Right across multiple frames must advance strictly ONE mode (Deathmatch -> CrownRush), never 2-3 times!");

                // Release, wait past debounce, press again -> must advance strictly ONE more mode (CrownRush -> RaceMode)
                pressedField.SetValue(rightData, false);
                rightDataField.SetValue(globalInputs, rightData);
                yield return new WaitForSecondsRealtime(0.18f);
                pressedField.SetValue(rightData, true);
                rightDataField.SetValue(globalInputs, rightData);
                for (int f = 0; f < 4; f++)
                    yield return null;

                Assert.AreEqual(MotorBrawl.Core.MatchMode.RaceMode, MotorBrawl.Core.GameModeConfig.CurrentMode,
                    "F-161: Second press after release must advance strictly ONE mode (CrownRush -> RaceMode).");

                pressedField.SetValue(rightData, false);
                rightDataField.SetValue(globalInputs, rightData);
                ((Behaviour)globalInputs).enabled = true;
            }
            finally
            {
                MotorBrawl.Core.GameModeConfig.ResetToDefaults();
                LogAssert.ignoreFailingMessages = false;
            }
        }
    }
}
