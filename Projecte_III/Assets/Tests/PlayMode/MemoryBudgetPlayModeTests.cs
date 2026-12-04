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
    /// <summary>
    /// Regression tests guaranteeing MotorBrawl does not leak Material objects during arena gameplay
    /// and stays comfortably within the strict < 1 GB memory budget.
    /// </summary>
    public class MemoryBudgetPlayModeTests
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
        public IEnumerator ArenaGameplay_DoesNotLeakMaterialsAndStaysUnder1GBBudget()
        {
            LogAssert.ignoreFailingMessages = true;

            RuntimeMemoryAndFrameBudget budget = RuntimeMemoryAndFrameBudget.EnsureActive();
            Assert.IsNotNull(budget, "RuntimeMemoryAndFrameBudget must initialize.");
            Assert.Less(RuntimeMemoryAndFrameBudget.SoftCleanupThresholdMB, 1024f);
            Assert.Less(RuntimeMemoryAndFrameBudget.HardBudgetLimitMB, 1024f);

            SceneManager.LoadScene("Current Building Scene");
            yield return null;
            yield return null;

            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            Assert.IsNotNull(pmObj, "PlayersManager should exist in Lobby.");
            Type pmType = GetGameType("PlayersManager");
            Assert.IsNotNull(pmType);
            Component pm = pmObj.GetComponent(pmType);
            Assert.IsNotNull(pm);
            pmType.GetField("numOfPlayers")?.SetValue(pm, 4);

            SceneManager.LoadScene("ProceduralMapSceneTest");
            // Let initial scene setup, toon stylization, and pre-spawned tiles settle
            for (int i = 0; i < 20; i++)
                yield return null;

            Type tutType = GetGameType("TutorialWindow");
            if (tutType != null)
            {
                UnityEngine.Object tut = UnityEngine.Object.FindObjectOfType(tutType, true);
                if (tut != null)
                    tutType.GetMethod("DismissNow")?.Invoke(tut, null);
            }
            Time.timeScale = 1f;

            // Verify vehicles with VehicleTriggerAndCollisionEvents are active in the arena
            Type vehicleEventsType = GetGameType("VehicleTriggerAndCollisionEvents");
            Assert.IsNotNull(vehicleEventsType);
            UnityEngine.Object[] vehicles = UnityEngine.Object.FindObjectsOfType(vehicleEventsType, false);
            Assert.GreaterOrEqual(vehicles.Length, 1, "Expected active vehicles in arena.");

            // Settle baseline after initial start frames
            for (int i = 0; i < 10; i++)
                yield return null;

            int materialsBefore = Resources.FindObjectsOfTypeAll<Material>().Length;
            float mbBefore = RuntimeMemoryAndFrameBudget.GetCurrentAllocatedMegabytes();

            // Run 120 active arena frames (previously leaked ~480 Materials from VehicleTriggerAndCollisionEvents!)
            for (int f = 0; f < 120; f++)
                yield return null;

            int materialsAfter = Resources.FindObjectsOfTypeAll<Material>().Length;
            float mbAfter = RuntimeMemoryAndFrameBudget.GetCurrentAllocatedMegabytes();
            int materialDelta = materialsAfter - materialsBefore;

            Debug.Log($"[MemoryBudgetTest] 120 arena frames: materials {materialsBefore} -> {materialsAfter} (delta={materialDelta}), allocated {mbBefore:F1} MB -> {mbAfter:F1} MB");

            Assert.LessOrEqual(materialDelta, 12,
                $"Material count grew by {materialDelta} across 120 arena frames (before={materialsBefore}, after={materialsAfter}) — per-frame material leak detected!");

            Assert.Less(mbAfter, RuntimeMemoryAndFrameBudget.HardBudgetLimitMB,
                $"Allocated memory ({mbAfter:F1} MB) exceeded hard budget limit ({RuntimeMemoryAndFrameBudget.HardBudgetLimitMB:F0} MB)! Before={mbBefore:F1} MB.");

            LogAssert.ignoreFailingMessages = false;
        }
    }
}
