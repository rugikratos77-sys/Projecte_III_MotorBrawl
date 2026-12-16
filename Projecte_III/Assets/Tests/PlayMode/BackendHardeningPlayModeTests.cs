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
                p1Rb.velocity = Vector3.zero;

                spatulaType.GetField("spatulaTimer", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(spatula, 2.3f);
                yield return null;
                yield return null;

                Assert.IsTrue((bool)spatulaType.GetField("spatulaIgnited", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(spatula),
                    "F-158: Spatula must ignite when enemy car is at its tip.");
                Assert.Greater(p1Rb.velocity.y, 10f,
                    $"F-158: Spatula must launch nearby enemy upward (got vel={p1Rb.velocity}).");
            }
            finally
            {
                Time.timeScale = 1f;
                foreach (var oldPm in GameObject.FindGameObjectsWithTag("PlayersManager"))
                    if (oldPm != null) UnityEngine.Object.Destroy(oldPm);
                LogAssert.ignoreFailingMessages = false;
            }
        }
    }
}
