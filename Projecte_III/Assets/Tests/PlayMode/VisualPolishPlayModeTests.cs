using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MotorBrawl.Tests.PlayMode
{
    public class VisualPolishPlayModeTests
    {
        private const BindingFlags AllFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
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
        public IEnumerator VisualPolish_AppliesUrpPostProcessingAndToonOutlineToCarsPreservingMaterialNames()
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

                var vpmType = GetGameType("MotorBrawl.Visuals.VisualPolishManager");
                Assert.IsNotNull(vpmType);
                var vpm = UnityEngine.Object.FindObjectOfType(vpmType, true) as Component;
                Assert.IsNotNull(vpm, "VisualPolishManager should auto-spawn on scene load.");

                var vol = (Volume)vpmType.GetProperty("GlobalVolume", AllFlags).GetValue(vpm);
                Assert.IsNotNull(vol, "URP Global Volume should be created.");
                Assert.IsTrue(vol.isGlobal, "URP post-process volume should be global.");
                Assert.IsNotNull(vol.profile, "URP Volume profile should be assigned.");
                Assert.GreaterOrEqual(vol.profile.components.Count, 3, "Volume should contain Bloom, Tonemapping, ColorAdjustments, and Vignette.");

                // Check Player 0 car received CarToonOutline shader while keeping a valid Cars_* name
                var pmType = GetGameType("PlayersManager");
                var pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                Transform p0 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 0 });
                var eventsComp = p0.GetComponent(GetGameType("VehicleTriggerAndCollisionEvents"));
                Material defaultMat = (Material)eventsComp.GetType().GetProperty("DefaultMaterial", AllFlags).GetValue(eventsComp);

                Assert.IsNotNull(defaultMat);
                Assert.AreEqual("MotorBrawl/URP/CarToonOutline", defaultMat.shader.name,
                    "Player car should use the custom CarToonOutline URP shader.");
                Assert.IsFalse(string.IsNullOrEmpty(defaultMat.name), "Car material name must be preserved for HUD color lookup.");

                Assert.IsEmpty(unexpectedErrors, "Unexpected errors in VisualPolish test:\n" + string.Join("\n---\n", unexpectedErrors));
            }
            finally
            {
                Application.logMessageReceived -= logHandler;
                LogAssert.ignoreFailingMessages = false;
            }
        }
    }
}
