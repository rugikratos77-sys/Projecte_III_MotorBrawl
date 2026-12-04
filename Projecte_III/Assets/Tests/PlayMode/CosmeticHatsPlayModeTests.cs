using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using MotorBrawl.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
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

                // Verify the hat sits cleanly ON TOP of the car roof mesh in chassis local space (never sunken inside!)
                Transform chasis = p0.Find("vehicleChasis");
                MeshFilter bodyMf = chasis.GetChild(0).GetComponent<MeshFilter>();
                Assert.IsNotNull(bodyMf);
                Bounds lb = bodyMf.sharedMesh.bounds;
                float roofLocalMaxY = float.MinValue;
                for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 w = bodyMf.transform.TransformPoint(lb.center + new Vector3(sx * lb.extents.x, sy * lb.extents.y, sz * lb.extents.z));
                    float ly = chasis.InverseTransformPoint(w).y;
                    if (ly > roofLocalMaxY) roofLocalMaxY = ly;
                }
                Assert.GreaterOrEqual(mount.localPosition.y, roofLocalMaxY,
                    $"CosmeticHatMount local Y ({mount.localPosition.y:F2}) must be at or above car roof local top ({roofLocalMaxY:F2}).");

                // Verify Lobby Color <-> Hat row focus switching API
                var focusEnumType = pickerType.GetNestedType("LobbyFocusRow", AllFlags);
                Assert.IsNotNull(focusEnumType);
                var setFocus = pickerType.GetMethod("SetFocusedRow", AllFlags);
                var isHatFocused = pickerType.GetMethod("IsHatRowFocused", AllFlags);
                setFocus.Invoke(null, new object[] { 0, Enum.Parse(focusEnumType, "Color") });
                Assert.IsFalse((bool)isHatFocused.Invoke(null, new object[] { 0 }));
                setFocus.Invoke(null, new object[] { 0, Enum.Parse(focusEnumType, "Hat") });
                Assert.IsTrue((bool)isHatFocused.Invoke(null, new object[] { 0 }));
                setFocus.Invoke(null, new object[] { 0, Enum.Parse(focusEnumType, "Color") });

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

        [UnityTest]
        public IEnumerator VehicleSpeedRegulation_ProducesIdenticalMaxSpeedAtEveryHeadingAngle()
        {
            var vehicleType = GetGameType("PlayerVehicleScript");
            Assert.IsNotNull(vehicleType);
            var clampMethod = vehicleType.GetMethod("ClampHorizontalVelocity", AllFlags);
            Assert.IsNotNull(clampMethod, "PlayerVehicleScript.ClampHorizontalVelocity should exist.");

            const float maxSpeed = 12f;
            const float verticalVel = -3.5f;

            for (int deg = 0; deg < 360; deg += 15)
            {
                float rad = deg * Mathf.Deg2Rad;
                // Excess speed (25 m/s) in heading direction 'deg'
                Vector3 rawVel = new Vector3(Mathf.Sin(rad) * 25f, verticalVel, Mathf.Cos(rad) * 25f);
                Vector3 clamped = (Vector3)clampMethod.Invoke(null, new object[] { rawVel, maxSpeed });

                float horizSpeed = new Vector2(clamped.x, clamped.z).magnitude;
                Assert.AreEqual(maxSpeed, horizSpeed, 0.001f,
                    $"Heading {deg} deg should clamp to exact maxSpeed={maxSpeed}, got {horizSpeed:F4}");
                Assert.AreEqual(verticalVel, clamped.y, 0.0001f,
                    $"Heading {deg} deg must preserve vertical velocity Y.");
            }

            // Below max speed should stay completely untouched
            Vector3 slowVel = new Vector3(4f, 2f, 5f);
            Vector3 slowOut = (Vector3)clampMethod.Invoke(null, new object[] { slowVel, maxSpeed });
            Assert.AreEqual(slowVel, slowOut);

            yield return null;
        }

        [UnityTest]
        public IEnumerator LobbyGamepad_UpDownSwitchesBetweenColorAndHat_AndLeftRightSwapsActiveRow()
        {
            LogAssert.ignoreFailingMessages = true;
            Gamepad pad = UnityEngine.InputSystem.InputSystem.AddDevice<Gamepad>();
            try
            {
                for (int i = 0; i < 4; i++) PlayerPrefs.SetInt("PlayerInputData" + i, -1);
                PlayerPrefs.Save();

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                // Press South (A) to join Player 0 with the virtual Xbox gamepad
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad, new GamepadState { buttons = 1u << (int)GamepadButton.South });
                UnityEngine.InputSystem.InputSystem.Update();
                yield return null;
                yield return null;
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad, new GamepadState());
                UnityEngine.InputSystem.InputSystem.Update();
                yield return null;
                yield return null;

                var pickerType = GetGameType("MotorBrawl.Cosmetics.HatPickerLobbyUI");
                var isHatFocused = pickerType.GetMethod("IsHatRowFocused", AllFlags);
                Assert.IsFalse((bool)isHatFocused.Invoke(null, new object[] { 0 }), "Player 0 should start focused on Color row.");

                var ccType = GetGameType("ChangeColor");
                var pmType = GetGameType("PlayersManager");
                var pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                Component p0ChangeColor = null;
                foreach (var cc in UnityEngine.Object.FindObjectsOfType(ccType, true) as Component[])
                {
                    if (cc.gameObject.activeInHierarchy && cc.gameObject.name == "Player1")
                    {
                        p0ChangeColor = cc;
                        break;
                    }
                }
                Assert.IsNotNull(p0ChangeColor);
                Assert.IsTrue(((Behaviour)p0ChangeColor).enabled, "Player1 ChangeColor should be enabled after gamepad joins.");

                // Press D-pad Down -> should move focus from Color row to Hat row!
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad, new GamepadState { buttons = 1u << (int)GamepadButton.DpadDown });
                UnityEngine.InputSystem.InputSystem.Update();
                yield return null;
                yield return null;
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad, new GamepadState());
                UnityEngine.InputSystem.InputSystem.Update();
                yield return null;

                Assert.IsTrue((bool)isHatFocused.Invoke(null, new object[] { 0 }),
                    "Pressing D-Pad Down on Gamepad must switch Player 0 focus to Hat row.");

                int colorBefore = (int)ccType.GetField("currentValue", AllFlags).GetValue(p0ChangeColor);
                HatId hatBefore = CosmeticProgressStore.Shared.GetEquippedHat(0);

                // Press D-pad Right while Hat row is focused -> Hat MUST change, Color MUST NOT change!
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad, new GamepadState { buttons = 1u << (int)GamepadButton.DpadRight });
                UnityEngine.InputSystem.InputSystem.Update();
                yield return null;
                yield return null;
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad, new GamepadState());
                UnityEngine.InputSystem.InputSystem.Update();
                yield return null;

                int colorAfterHatSwap = (int)ccType.GetField("currentValue", AllFlags).GetValue(p0ChangeColor);
                HatId hatAfterSwap = CosmeticProgressStore.Shared.GetEquippedHat(0);
                Assert.AreNotEqual(hatBefore, hatAfterSwap, "Pressing D-Pad Right on Hat row must swap Player 0's hat!");
                Assert.AreEqual(colorBefore, colorAfterHatSwap, "Pressing D-Pad Right on Hat row must NOT change car color!");

                // Press D-pad Up -> focus returns to Color row!
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad, new GamepadState { buttons = 1u << (int)GamepadButton.DpadUp });
                UnityEngine.InputSystem.InputSystem.Update();
                yield return null;
                yield return null;
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad, new GamepadState());
                UnityEngine.InputSystem.InputSystem.Update();
                yield return null;

                Assert.IsFalse((bool)isHatFocused.Invoke(null, new object[] { 0 }),
                    "Pressing D-Pad Up on Gamepad must return Player 0 focus to Color row.");

                // Press D-pad Right while Color row is focused -> Color MUST change, Hat MUST stay!
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad, new GamepadState { buttons = 1u << (int)GamepadButton.DpadRight });
                UnityEngine.InputSystem.InputSystem.Update();
                yield return null;
                yield return null;
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad, new GamepadState());
                UnityEngine.InputSystem.InputSystem.Update();
                yield return null;

                int colorAfterColorSwap = (int)ccType.GetField("currentValue", AllFlags).GetValue(p0ChangeColor);
                HatId hatAfterColorSwap = CosmeticProgressStore.Shared.GetEquippedHat(0);
                Assert.AreNotEqual(colorBefore, colorAfterColorSwap, "Pressing D-Pad Right on Color row must swap car color!");
                Assert.AreEqual(hatAfterSwap, hatAfterColorSwap, "Pressing D-Pad Right on Color row must NOT swap hat!");
            }
            finally
            {
                if (pad != null) UnityEngine.InputSystem.InputSystem.RemoveDevice(pad);
                LogAssert.ignoreFailingMessages = false;
            }
        }
    }
}
