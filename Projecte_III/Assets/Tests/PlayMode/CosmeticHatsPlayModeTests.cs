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
    public class CosmeticHatsPlayModeTests
    {
        private const BindingFlags AllFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        private CosmeticProgressData _savedUserBackup;

        [SetUp]
        public void SetUp()
        {
            _savedUserBackup = CosmeticProgressStore.Shared.Data.Clone();
            CosmeticProgressStore.Shared.ResetProgress();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            if (_savedUserBackup != null)
            {
                CosmeticProgressStore.Shared.Data.matchesPlayed = _savedUserBackup.matchesPlayed;
                CosmeticProgressStore.Shared.Data.wins = _savedUserBackup.wins;
                CosmeticProgressStore.Shared.Data.eliminations = _savedUserBackup.eliminations;
                CosmeticProgressStore.Shared.Data.equippedHats = _savedUserBackup.equippedHats;
                CosmeticProgressStore.Shared.Save();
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
        public IEnumerator LobbyHatPicker_EquipsAndAttaches3DHatOntoCarAcrossArenaTransition()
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

                var pickerType = GetGameType("MotorBrawl.Cosmetics.HatPickerLobbyUI");
                Assert.IsNotNull(pickerType);
                var picker = UnityEngine.Object.FindObjectOfType(pickerType, true) as Component;
                Assert.IsNotNull(picker, "HatPickerLobbyUI should auto-spawn in Current Building Scene.");

                // Cycle P1 hat forward from None -> TrafficCone (unlocked by default)
                pickerType.GetMethod("CycleHatForPlayer", AllFlags).Invoke(picker, new object[] { 0, 1 });
                Assert.AreEqual(HatId.TrafficCone, CosmeticProgressStore.Shared.GetEquippedHat(0));

                // Verify 3D hat mesh is attached under Player 0's vehicleChasis without colliders
                var pmType = GetGameType("PlayersManager");
                var pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                pmType.GetField("numOfPlayers", AllFlags).SetValue(pm, 4);
                Transform p0 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 0 });

                var hatCompType = GetGameType("MotorBrawl.Cosmetics.CarHatAttachment");
                var p0Hat = p0.GetComponent(hatCompType);
                Assert.IsNotNull(p0Hat, "CarHatAttachment should be attached to Player 0.");
                Assert.AreEqual(HatId.TrafficCone, (HatId)hatCompType.GetProperty("CurrentHat", AllFlags).GetValue(p0Hat));

                Transform mount = p0.Find("vehicleChasis/CosmeticHatMount");
                Assert.IsNotNull(mount, "CosmeticHatMount should exist on vehicleChasis.");
                Assert.Greater(mount.childCount, 0, "Hat 3D visual should be instantiated under mount.");
                Assert.AreEqual(0, mount.GetComponentsInChildren<Collider>().Length, "Cosmetic hats must have zero colliders.");

                // Transition to arena scene and verify hat stays mounted and progression tracker unlocks on match win
                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;

                Assert.Greater(mount.childCount, 0, "Equipped hat should remain attached in the arena scene.");

                var trackerType = GetGameType("MotorBrawl.Cosmetics.CosmeticProgressionTracker");
                var tracker = UnityEngine.Object.FindObjectOfType(trackerType, true) as Component;
                Assert.IsNotNull(tracker, "CosmeticProgressionTracker should spawn in arena.");

                // Simulate Player 0 winning the match -> should unlock TopHat (1 match) and RoyalCrown (1 win)
                trackerType.GetMethod("HandleRoundFinished", AllFlags).Invoke(tracker, new object[] { 0 });
                Assert.IsTrue(CosmeticProgressStore.Shared.IsUnlocked(HatId.TopHat), "1 match should unlock TopHat.");
                Assert.IsTrue(CosmeticProgressStore.Shared.IsUnlocked(HatId.RoyalCrown), "1 win should unlock RoyalCrown.");

                Assert.IsEmpty(unexpectedErrors, "Unexpected errors in CosmeticHats test:\n" + string.Join("\n---\n", unexpectedErrors));
            }
            finally
            {
                Application.logMessageReceived -= logHandler;
                LogAssert.ignoreFailingMessages = false;
            }
        }
    }
}
