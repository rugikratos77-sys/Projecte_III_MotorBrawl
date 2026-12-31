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
                CosmeticProgressStore.Shared.Data.highestCampaignLevelCleared = _savedUserBackup.highestCampaignLevelCleared;
                CosmeticProgressStore.Shared.Data.unusualHatFound = _savedUserBackup.unusualHatFound;
                CosmeticProgressStore.Shared.Data.equippedHats = _savedUserBackup.equippedHats;
                CosmeticProgressStore.Shared.Data.pendingLobbyUnlocks = _savedUserBackup.pendingLobbyUnlocks ?? new List<int>();
                CosmeticProgressStore.Shared.Save();
            }
            CampaignSession.ResetForTests();

            if (SceneManager.GetActiveScene().name != "Menu")
            {
                SceneManager.LoadScene("Menu");
                yield return null;
            }

            foreach (var pm in GameObject.FindGameObjectsWithTag("PlayersManager"))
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
                yield return new WaitForFixedUpdate();

                // F-035: Road Mode 3-2-1 start turbo gauge must NEVER appear in the Player Selector lobby!
                Assert.IsNull(GameObject.Find("RoadStartBoostGauge"),
                    "F-035: RoadStartBoostGauge must remain hidden in Current Building Scene (Player Selector lobby).");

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

                // Quick-play win records stats without unlocking Campaign hats (F-074); Campaign Lv 1 unlocks TopHat!
                trackerType.GetMethod("HandleRoundFinished", AllFlags).Invoke(tracker, new object[] { 0 });
                Assert.AreEqual(1, CosmeticProgressStore.Shared.Data.wins);
                Assert.IsFalse(CosmeticProgressStore.Shared.IsUnlocked(HatId.TopHat), "Quick-play must not unlock Campaign hats (F-074).");
                CosmeticProgressStore.Shared.RecordCampaignLevelCleared(1);
                Assert.IsTrue(CosmeticProgressStore.Shared.IsUnlocked(HatId.TopHat), "Campaign Level 1 must unlock TopHat.");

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
                yield return new WaitForFixedUpdate();

                // F-035: Road Mode 3-2-1 start turbo gauge must NEVER appear in the Player Selector lobby!
                Assert.IsNull(GameObject.Find("RoadStartBoostGauge"),
                    "F-035: RoadStartBoostGauge must remain hidden in Current Building Scene (Player Selector lobby).");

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

        [UnityTest]
        public IEnumerator SculptedHats_AllSixHatsUseCustomSculptedMeshesWithZeroDebugPrimitivesAndZeroColliders()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();

                // F-035: Road Mode 3-2-1 start turbo gauge must NEVER appear in the Player Selector lobby!
                Assert.IsNull(GameObject.Find("RoadStartBoostGauge"),
                    "F-035: RoadStartBoostGauge must remain hidden in Current Building Scene (Player Selector lobby).");

                var pmType = GetGameType("PlayersManager");
                var pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                Transform p0 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 0 });
                var hatCompType = GetGameType("MotorBrawl.Cosmetics.CarHatAttachment");
                Component hatComp = p0.GetComponent(hatCompType) ?? p0.gameObject.AddComponent(hatCompType);
                MethodInfo equipMethod = hatCompType.GetMethod("EquipHat", AllFlags);

                HatId[] allHats =
                {
                    HatId.TrafficCone,
                    HatId.TopHat,
                    HatId.VikingHelmet,
                    HatId.PropellerCap,
                    HatId.RoyalCrown,
                    HatId.ChampionHalo,
                    HatId.GoldenHat,
                    HatId.UnusualHat
                };

                foreach (HatId hatId in allHats)
                {
                    equipMethod.Invoke(hatComp, new object[] { hatId });
                    yield return null;

                    Transform mount = p0.Find("vehicleChasis/CosmeticHatMount");
                    Assert.IsNotNull(mount, $"Mount must exist for {hatId}.");
                    Assert.AreEqual(0, mount.GetComponentsInChildren<Collider>(true).Length,
                        $"Hat {hatId} must have zero colliders.");

                    MeshFilter[] filters = mount.GetComponentsInChildren<MeshFilter>(true);
                    if (hatId == HatId.ChampionHalo)
                    {
                        // F-062: Champion Halo must be strictly the simple floating halo ring with zero extra wings/stars!
                        Assert.AreEqual(1, filters.Length, "F-062: ChampionHalo must consist strictly of the single simple halo ring.");
                        Assert.AreEqual("HaloRing", filters[0].name, "F-062: ChampionHalo mesh object must be HaloRing.");
                    }
                    else
                    {
                        Assert.GreaterOrEqual(filters.Length, 3, $"Sculpted hat {hatId} should have rich multi-part sculpted geometry.");
                    }

                    int totalTris = 0;
                    foreach (MeshFilter mf in filters)
                    {
                        Assert.IsNotNull(mf.sharedMesh, $"Hat {hatId} part {mf.name} must have a valid mesh.");
                        string meshName = mf.sharedMesh.name ?? string.Empty;
                        Assert.IsTrue(meshName.StartsWith("MB_HatMesh_"),
                            $"Hat {hatId} part {mf.name} must use a custom sculpted MB_HatMesh_* mesh instead of debug primitive '{meshName}'.");
                        totalTris += mf.sharedMesh.triangles.Length / 3;
                    }

                    Assert.GreaterOrEqual(totalTris, 120,
                        $"Sculpted hat {hatId} should have detailed cartoon geometry (>= 120 triangles, got {totalTris}).");
                }

                // Unequipping clears mount cleanly
                equipMethod.Invoke(hatComp, new object[] { HatId.None });
                yield return null;
                Transform clearedMount = p0.Find("vehicleChasis/CosmeticHatMount");
                Assert.AreEqual(0, clearedMount.childCount, "Unequipping HatId.None must remove all hat children.");
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator AiPlayerCountOption_CyclesZeroToThreeInMenuAndRespectsActivePlayerSlotsInArena()
        {
            LogAssert.ignoreFailingMessages = true;
            GameModeConfig.ResetToDefaults();
            try
            {
                // 1. Verify Main Menu Mode Selector cycles AI Bots 3 -> 0 -> 1 -> 2 -> 3 & F-031 Menu background polish!
                SceneManager.LoadScene("Menu");
                yield return null;
                yield return null;

                GameObject menuBeautifier = GameObject.Find("MenuBackgroundBeautifier");
                Assert.IsNotNull(menuBeautifier, "F-031: MenuBackgroundBeautifier must dress the Main Menu background.");
                Assert.AreEqual(0, menuBeautifier.GetComponentsInChildren<Collider>(true).Length,
                    "F-031: MenuBackgroundBeautifier must have zero colliders.");
                GameObject legacyFog = GameObject.Find("FogShader");
                Assert.IsNull(legacyFog, "F-031: Broken legacy URP-10 FogShader box must be disabled in Menu.");
                Assert.IsNotNull(GameObject.Find("MenuRoadsideAccents"),
                    "F-031: DecoSpawnerScript must pre-populate stylized roadside villas & Mediterranean accents on frame 0.");

                // F-034: Main Menu grass floor and racing curbs must scroll continuously!
                GameObject menuMeadow = GameObject.Find("MenuMeadowLeft");
                Assert.IsNotNull(menuMeadow, "F-034: MenuMeadowLeft must exist in Menu.");
                Material meadowMat = menuMeadow.GetComponent<MeshRenderer>().sharedMaterial;
                Assert.IsNotNull(meadowMat);
                Assert.IsTrue(meadowMat.HasProperty("_ScrollSpeedZ"), "F-034: StylizedGrass shader must expose _ScrollSpeedZ.");
                Assert.GreaterOrEqual(meadowMat.GetFloat("_ScrollSpeedZ"), 25f,
                    "F-034: Main Menu grass floor must scroll smoothly instead of looking static.");
                Assert.IsNotNull(GameObject.Find("MenuScrollingCurbs"),
                    "F-083: Main Menu red-and-white racing curbs must be restored and leveled flush with the sidewalk.");
                Assert.IsNull(GameObject.Find("MenuArchBeam"),
                    "F-036: Static overhead gantry bar must not cross the scrolling Main Menu highway.");

                // F-037: Procedural particles (sun-motes, sparks, explosions) must use soft textured transparent materials (never opaque squares!)
                GameObject sunMotes = GameObject.Find("AmbientSunMotes");
                Assert.IsNotNull(sunMotes, "AmbientSunMotes should exist in Menu.");
                ParticleSystemRenderer motePsr = sunMotes.GetComponent<ParticleSystemRenderer>();
                Assert.IsNotNull(motePsr.sharedMaterial);
                Assert.IsNotNull(motePsr.sharedMaterial.mainTexture,
                    "F-037: Procedural particle materials must have a soft radial texture instead of untextured square debug quads.");
                Assert.GreaterOrEqual(motePsr.sharedMaterial.renderQueue, 3000,
                    "F-037: Procedural particle materials must render transparently.");

                var selectorType = GetGameType("MotorBrawl.HotPotato.MainMenuModeSelectorUI");
                Component selector = UnityEngine.Object.FindObjectOfType(selectorType, true) as Component;
                Assert.IsNotNull(selector, "MainMenuModeSelectorUI should exist in Menu scene.");
                MethodInfo cycleAi = selectorType.GetMethod("OnCycleAiCountClicked", AllFlags);
                Assert.IsNotNull(cycleAi, "MainMenuModeSelectorUI.OnCycleAiCountClicked should exist.");

                Assert.AreEqual(3, GameModeConfig.AiPlayerCount);
                cycleAi.Invoke(selector, null);
                Assert.AreEqual(0, GameModeConfig.AiPlayerCount);
                cycleAi.Invoke(selector, null);
                Assert.AreEqual(1, GameModeConfig.AiPlayerCount);
                cycleAi.Invoke(selector, null);
                Assert.AreEqual(2, GameModeConfig.AiPlayerCount);
                cycleAi.Invoke(selector, null);
                Assert.AreEqual(3, GameModeConfig.AiPlayerCount);

                // 2. Verify AiPlayerCount == 0 with 1 human leaves only Player 0 active in Arena (slots 1..3 disabled!)
                GameModeConfig.AiPlayerCount = 0;
                GameModeConfig.CurrentMode = MatchMode.Deathmatch;
                GameModeConfig.CurrentMapType = ArenaMapType.DerbyArena;

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();

                // F-035: Road Mode 3-2-1 start turbo gauge must NEVER appear in the Player Selector lobby!
                Assert.IsNull(GameObject.Find("RoadStartBoostGauge"),
                    "F-035: RoadStartBoostGauge must remain hidden in Current Building Scene (Player Selector lobby).");

                var pmType = GetGameType("PlayersManager");
                var pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                Assert.IsNotNull(pm);
                int totalFor0Ai = GameModeConfig.ComputeTotalActivePlayers(1, GameModeConfig.AiPlayerCount);
                Assert.AreEqual(1, totalFor0Ai);
                pmType.GetField("numOfPlayers", AllFlags).SetValue(pm, totalFor0Ai);

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;

                Transform p0 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 0 });
                Transform p1 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 1 });
                Transform p2 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 2 });
                Transform p3 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 3 });
                Assert.IsTrue(p0.parent.gameObject.activeSelf, "Player 0 must stay active when AiPlayerCount == 0.");
                Assert.IsFalse(p1.parent.gameObject.activeSelf, "Slot 1 must be inactive when 1 human + 0 AI.");
                Assert.IsFalse(p2.parent.gameObject.activeSelf, "Slot 2 must be inactive when 1 human + 0 AI.");
                Assert.IsFalse(p3.parent.gameObject.activeSelf, "Slot 3 must be inactive when 1 human + 0 AI.");

                // 3. F-028: Dismiss TutorialWindow so PlayersHUDManager.Start() runs -> Player 0's HUD card MUST stay
                //    visible & on-screen (NOT shifted +700px off the right edge!) and HotPotatoBomb_Icon sprite must load!
                var tutType = GetGameType("TutorialWindow");
                Component tut = UnityEngine.Object.FindObjectOfType(tutType, true) as Component;
                if (tut != null) tutType.GetMethod("DismissNow", AllFlags).Invoke(tut, null);
                yield return null;
                yield return null;

                var hudMgrType = GetGameType("PlayersHUDManager");
                Component hudMgr = UnityEngine.Object.FindObjectOfType(hudMgrType, true) as Component;
                Assert.IsNotNull(hudMgr, "PlayersHUDManager must exist in Arena.");
                Component hud0 = hudMgrType.GetMethod("GetPlayerHUD", AllFlags).Invoke(hudMgr, new object[] { 0 }) as Component;
                Component hud1 = hudMgrType.GetMethod("GetPlayerHUD", AllFlags).Invoke(hudMgr, new object[] { 1 }) as Component;
                Assert.IsNotNull(hud0);
                Assert.IsTrue(hud0.gameObject.activeInHierarchy, "F-028: Player 0 HUD (lives + item wheel) must stay active when AiPlayerCount == 0.");
                Assert.IsFalse(hud1.gameObject.activeSelf, "Unused Player 1 HUD should stay hidden when AiPlayerCount == 0.");

                RectTransform hud0Rt = hud0.GetComponent<RectTransform>();
                Assert.LessOrEqual(hud0Rt.anchoredPosition.x, 650f,
                    $"F-028: Player 0 HUD must NOT shift off the right edge when playersNum < 4 (anchoredX={hud0Rt.anchoredPosition.x:F1}).");
                Assert.GreaterOrEqual(hud0Rt.anchoredPosition.x, 450f,
                    $"F-028: Player 0 HUD must stay docked cleanly in the right HUD column (anchoredX={hud0Rt.anchoredPosition.x:F1}).");

                Sprite bombIcon = Resources.Load<Sprite>("Sprites/UIImages/HotPotatoBomb_Icon");
                Assert.IsNotNull(bombIcon, "F-028: Monochrome matching HotPotatoBomb_Icon sprite must load from Resources.");
            }
            finally
            {
                GameModeConfig.ResetToDefaults();
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F038_UnlockingHatInArena_ShowsLobbyUnlockBannerOnReturn_AndSupportsQuickEquipAndReset()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                // Automated tests must NEVER pollute the player's real persistentDataPath save file!
                Assert.IsFalse(
                    CosmeticProgressStore.Shared.SaveFilePath.EndsWith(CosmeticProgressStore.DefaultSaveFileName, StringComparison.OrdinalIgnoreCase),
                    "F-038: Automated PlayMode tests must use an isolated temp cosmetics save path, not the player's real save.");

                // 1. Fresh Lobby starts with ONLY 3 starter hats unlocked (None + TrafficCone + Barretina) and NO unlock banner
                Assert.AreEqual(3, CosmeticProgressStore.Shared.GetUnlockedHats().Count,
                    "F-038/F-245: Fresh profile must start with only 3 starter hats (None + TrafficCone + Barretina).");

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                var pickerType = GetGameType("MotorBrawl.Cosmetics.HatPickerLobbyUI");
                Assert.IsNotNull(pickerType);
                var picker = UnityEngine.Object.FindObjectOfType(pickerType, true) as Component;
                Assert.IsNotNull(picker);
                Assert.IsFalse((bool)pickerType.GetProperty("IsUnlockBannerVisible", AllFlags).GetValue(picker),
                    "F-038: Unlock banner must NOT show when entering lobby with no newly unlocked hats.");

                // 2. Clear Campaign Levels 1..4 -> unlocks TopHat..RoyalCrown and queues them for Lobby banner!
                CosmeticProgressStore.Shared.RecordCampaignLevelCleared(4);

                Assert.IsTrue(CosmeticProgressStore.Shared.HasPendingLobbyUnlocks,
                    "F-038/F-074: Unlocking hats in Campaign must queue them to display when returning to Lobby.");

                // 3. Return to Lobby (destroying previous match PlayersManager just like FinishRoundMenu.ResetGame does) -> celebratory unlock banner MUST appear automatically!
                foreach (var oldPm in GameObject.FindGameObjectsWithTag("PlayersManager"))
                    if (oldPm != null) UnityEngine.Object.Destroy(oldPm);
                yield return null;
                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                var pickerReturned = UnityEngine.Object.FindObjectOfType(pickerType, true) as Component;
                Assert.IsNotNull(pickerReturned);
                Assert.IsTrue((bool)pickerType.GetProperty("IsUnlockBannerVisible", AllFlags).GetValue(pickerReturned),
                    "F-038: Returning to Lobby after unlocking hats must display HatUnlockLobbyBanner.");

                var bannerHats = (IReadOnlyList<HatId>)pickerType.GetProperty("ActiveUnlockedBannerHats", AllFlags).GetValue(pickerReturned);
                Assert.AreEqual(4, bannerHats.Count, "F-038/F-074: Banner must list all newly unlocked Campaign hats.");
                Assert.IsFalse(CosmeticProgressStore.Shared.HasPendingLobbyUnlocks,
                    "F-038: Pending lobby unlocks should be consumed once shown.");

                // 4. Clicking EQUIP P1 equips the newest unlocked hat (RoyalCrown) onto Player 1 and dismisses banner
                pickerType.GetMethod("EquipBannerHatOnPlayer1", AllFlags).Invoke(pickerReturned, null);
                yield return null;
                Assert.AreEqual(HatId.RoyalCrown, CosmeticProgressStore.Shared.GetEquippedHat(0),
                    "F-038: Quick-equip button must equip the newly unlocked hat onto Player 1.");
                Assert.IsFalse((bool)pickerType.GetProperty("IsUnlockBannerVisible", AllFlags).GetValue(pickerReturned),
                    "F-038: Unlock banner must hide after quick-equip.");

                // 5. Reloading Lobby with no new unlocks must NOT show the banner again
                foreach (var oldPm in GameObject.FindGameObjectsWithTag("PlayersManager"))
                    if (oldPm != null) UnityEngine.Object.Destroy(oldPm);
                yield return null;
                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;
                var pickerReloaded = UnityEngine.Object.FindObjectOfType(pickerType, true) as Component;
                Assert.IsFalse((bool)pickerType.GetProperty("IsUnlockBannerVisible", AllFlags).GetValue(pickerReloaded),
                    "F-038: Banner must not re-show on subsequent Lobby visits without new unlocks.");

                // 6. Reset Unlocks button resets progress cleanly back to 2 starter hats & Campaign Lv 0
                pickerType.GetMethod("ResetAllCosmeticProgress", AllFlags).Invoke(pickerReloaded, null);
                yield return null;
                Assert.AreEqual(0, CosmeticProgressStore.Shared.Data.matchesPlayed);
                Assert.AreEqual(0, CosmeticProgressStore.Shared.Data.highestCampaignLevelCleared);
                Assert.AreEqual(3, CosmeticProgressStore.Shared.GetUnlockedHats().Count);
                Assert.AreEqual(HatId.None, CosmeticProgressStore.Shared.GetEquippedHat(0));
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F074_CampaignMode_FailureRetry_GoldenHatReward_AndRoadUnusualEasterEgg_WorkEndToEnd()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                CosmeticProgressStore.Shared.ResetProgress();
                CampaignSession.ResetForTests();

                // 1. Main Menu auto-spawns CampaignMenuUI and integrates CampaignButton into MainMenuButtons (F-075)!
                SceneManager.LoadScene("Menu");
                yield return null;
                yield return null;

                Assert.IsNull(GameObject.Find("CampaignEntryBtn"),
                    "F-075: Old floating top-left CampaignEntryBtn must be removed in favor of integrated Main Menu button.");
                GameObject mainBtns = GameObject.Find("MainMenuButtons");
                Assert.IsNotNull(mainBtns, "MainMenuButtons container must exist.");
                Transform integratedCampBtn = mainBtns.transform.Find("CampaignButton");
                Assert.IsNotNull(integratedCampBtn,
                    "F-075: CampaignButton must be integrated inside MainMenuButtons.");
                Assert.AreEqual(1, integratedCampBtn.GetSiblingIndex(),
                    "F-075: CampaignButton should sit right under Play in MainMenuButtons.");
                Assert.IsNotNull(integratedCampBtn.Find("MB_ComicBorder"),
                    "F-075/F-092: Integrated CampaignButton must use MotorBrawl's unified CartoonUITheme comic pill border.");
                Assert.AreEqual(integratedCampBtn.localScale.x, integratedCampBtn.localScale.y, 0.01f,
                    "F-075/F-092: Integrated CampaignButton must maintain uniform scale.");

                var mmInputsType = GetGameType("MainMenuManageInputs");
                Component mmInputs = UnityEngine.Object.FindObjectOfType(mmInputsType, true) as Component;
                Assert.IsNotNull(mmInputs);
                var registeredBtns = mmInputsType.GetField("mainButtons", AllFlags).GetValue(mmInputs) as UnityEngine.UI.Button[];
                Assert.IsNotNull(registeredBtns);
                Assert.GreaterOrEqual(registeredBtns.Length, 5,
                    "F-075: MainMenuManageInputs must include CampaignButton in keyboard/gamepad navigation.");

                if (Environment.GetEnvironmentVariable("MB_CAPTURE_F075") == "1")
                {
                    GameObject introCut = GameObject.Find("MenuCutScene");
                    if (introCut != null) introCut.SetActive(false);
                    foreach (var img in UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.Image>(false))
                    {
                        if (img.gameObject.name.IndexOf("Fade", StringComparison.OrdinalIgnoreCase) >= 0
                            || img.gameObject.name.IndexOf("Black", StringComparison.OrdinalIgnoreCase) >= 0)
                            img.gameObject.SetActive(false);
                    }
                    yield return null;
                    CaptureCameraWithUI("/tmp/f075_main_menu_integrated.png");
                }

                var campUiType = GetGameType("MotorBrawl.Campaign.CampaignMenuUI");
                Assert.IsNotNull(campUiType, "CampaignMenuUI type must exist.");
                Component campUi = UnityEngine.Object.FindObjectOfType(campUiType, true) as Component;
                Assert.IsNotNull(campUi, "CampaignMenuUI must auto-spawn on Main Menu.");
                campUiType.GetMethod("OpenModal", AllFlags).Invoke(campUi, null);
                yield return null;
                Assert.IsTrue((bool)campUiType.GetProperty("IsModalOpen", AllFlags).GetValue(campUi));
                Assert.IsNotNull(GameObject.Find("CampaignCard_Lv1"));
                Assert.IsNotNull(GameObject.Find("CampaignCard_Lv6"));
                Assert.IsNotNull(GameObject.Find("CampaignCard_Lv9"), "F-211: Updated 9-stage Campaign must display all 9 cards (3x3).");

                if (Environment.GetEnvironmentVariable("MB_CAPTURE_F211") == "1")
                {
                    CosmeticProgressStore.Shared.RecordCampaignLevelCleared(6);
                    yield return null;
                    yield return null;
                    CaptureCameraWithUI("/tmp/f211_shots/f211_campaign_9stages_en.png");
                    LocalizationManager.SetLanguage(GameLanguage.Catalan, savePreference: false);
                    yield return null;
                    yield return null;
                    CaptureCameraWithUI("/tmp/f211_shots/f211_campaign_9stages_ca.png");
                    LocalizationManager.SetLanguage(GameLanguage.English, savePreference: false);
                    CosmeticProgressStore.Shared.ResetProgress();
                    yield return null;
                }

                // 2. Launch Campaign Level 1 (Road Mode Deathmatch) -> auto-configures single-player & enters Arena!
                campUiType.GetMethod("LaunchCampaignLevel", AllFlags).Invoke(campUi, new object[] { 1 });
                float wait = 0f;
                while (SceneManager.GetActiveScene().name != "ProceduralMapSceneTest" && wait < 4f)
                {
                    wait += Time.unscaledDeltaTime;
                    yield return null;
                }
                Assert.AreEqual("ProceduralMapSceneTest", SceneManager.GetActiveScene().name,
                    "F-074: Launching Campaign Level 1 must auto-transition through Lobby straight into the Arena.");
                yield return null;
                yield return new WaitForFixedUpdate();

                var tutType = GetGameType("TutorialWindow");
                var tut = UnityEngine.Object.FindObjectOfType(tutType, true) as Component;
                if (tut != null) tutType.GetMethod("DismissNow", AllFlags).Invoke(tut, null);
                Time.timeScale = 1f;

                var runtimeType = GetGameType("MotorBrawl.Campaign.CampaignRuntimeManager");
                var eggType = GetGameType("MotorBrawl.Campaign.CampaignUnusualHatEasterEgg");
                Component runtime = UnityEngine.Object.FindObjectOfType(runtimeType, true) as Component;
                Component egg = UnityEngine.Object.FindObjectOfType(eggType, true) as Component;
                Assert.IsNotNull(runtime, "CampaignRuntimeManager must run during active Campaign levels.");
                Assert.IsNotNull(egg, "CampaignUnusualHatEasterEgg must attach during Campaign Road Mode (Level 1).");
                Assert.IsNotNull(GameObject.Find("CampaignStagePill"), "Campaign stage HUD pill must be visible.");

                // 3. Verify TF2-style Unusual Hat Easter Egg pickup unlocks & mounts UnusualHat with Burning Flames!
                var pmType = GetGameType("PlayersManager");
                var pm = GameObject.FindGameObjectWithTag("PlayersManager").GetComponent(pmType);
                Transform p0 = pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 0 }) as Transform;
                Assert.IsNotNull(p0);
                var pvType = GetGameType("PlayerVehicleScript");
                Component pv0 = p0.GetComponent(pvType);
                Assert.IsFalse((bool)pvType.GetField("iaEnabled", AllFlags).GetValue(pv0),
                    "F-074: Player 1 must be human-controlled in Single-Player Campaign.");

                // F-076: Verify every active Campaign car has a vibrant Cars_* paint material (NOT pitch-black!)
                var evType = GetGameType("VehicleTriggerAndCollisionEvents");
                int activeCount = (int)pmType.GetField("numOfPlayers", AllFlags).GetValue(pm);
                for (int ci = 0; ci < activeCount; ci++)
                {
                    Transform car = pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { ci }) as Transform;
                    Assert.IsNotNull(car);
                    MeshRenderer carMr = car.GetChild(0).GetChild(0).GetComponent<MeshRenderer>();
                    Assert.IsNotNull(carMr, $"F-076: Campaign car {ci} must have a MeshRenderer.");
                    Assert.IsNotNull(carMr.sharedMaterial, $"F-076: Campaign car {ci} must have a valid paint material.");
                    Assert.IsTrue(carMr.sharedMaterial.name.StartsWith("Cars_", StringComparison.OrdinalIgnoreCase),
                        $"F-076: Campaign car {ci} must use a vibrant Cars_* paint material instead of black default ('{carMr.sharedMaterial.name}').");
                    Component carEv = car.GetComponent(evType);
                    Material defMat = evType.GetProperty("DefaultMaterial", AllFlags).GetValue(carEv) as Material;
                    Assert.IsNotNull(defMat, $"F-076: Campaign car {ci} DefaultMaterial must be assigned so Update() never reverts it to black.");
                    Assert.IsTrue(defMat.name.StartsWith("Cars_", StringComparison.OrdinalIgnoreCase),
                        $"F-076: Campaign car {ci} DefaultMaterial must be Cars_* (got '{defMat.name}').");
                }

                if (Environment.GetEnvironmentVariable("MB_CAPTURE_F075") == "1")
                {
                    CaptureCameraWithUI("/tmp/f076_campaign_colored_cars.png");
                }

                GameObject pickup = eggType.GetMethod("ForceSpawnAtPosition", AllFlags)
                    .Invoke(egg, new object[] { p0.position }) as GameObject;
                Assert.IsNotNull(pickup, "Unusual Hat Easter Egg pickup must spawn cleanly.");
                Assert.IsNotNull(pickup.transform.Find("PickupBurningFlamesFX"), "Pickup must carry TF2 Burning Flames aura.");

                // Trigger collection directly by P1
                eggType.GetMethod("NotifyCollectedByPlayer1", AllFlags).Invoke(egg, new object[] { pv0 });
                yield return null;
                Assert.IsTrue(CosmeticProgressStore.Shared.IsUnlocked(HatId.UnusualHat),
                    "F-074: Collecting the Road Mode Easter Egg must permanently unlock HatId.UnusualHat.");
                Assert.AreEqual(HatId.UnusualHat, CosmeticProgressStore.Shared.GetEquippedHat(0));
                Assert.IsNotNull(p0.Find("vehicleChasis/CosmeticHatMount/Hat_UnusualHat/UnusualBurningFlamesFX"),
                    "F-074: Equipped TF2 Unusual Hat on P1 must emit live Burning Flames particles.");

                // 4. Player 1 dies in Campaign -> MUST immediately open juicy LEVEL FAILED modal without unlocking Lv 1 hat!
                runtimeType.GetMethod("HandlePlayerEliminated", AllFlags).Invoke(runtime, new object[] { 0 });
                yield return null;
                Assert.IsTrue((bool)runtimeType.GetProperty("LastOutcomeWasFailure", AllFlags).GetValue(runtime),
                    "F-074: Player 1 death in Campaign must trigger Level Failed immediately.");
                GameObject failModal = GameObject.Find("CampaignFailedModal");
                Assert.IsNotNull(failModal, "CampaignFailedModal must appear on Player 1 death.");
                Assert.IsNotNull(GameObject.Find("CampaignRetryBtn"), "CampaignFailedModal must provide RETRY LEVEL button.");
                Assert.IsNotNull(failModal.transform.Find("CampaignSunburst"), "F-077: Fail modal must include rotating spotlight rays.");
                Assert.IsNotNull(failModal.transform.Find("CampaignParticleLayer"), "F-077: Fail modal must include animated smoke/spark layer.");
                Assert.IsNotNull(GameObject.Find("CampaignDefeatEmblem"), "F-077: Fail modal must include slamming WRECKED/OUTRACED comic emblem.");
                Assert.IsNotNull(failModal.GetComponent<AudioSource>(), "F-077: Fail modal must play procedural defeat audio.");
                Assert.IsFalse(CosmeticProgressStore.Shared.IsUnlocked(HatId.TopHat),
                    "F-074: Failing Level 1 must NOT unlock its reward hat.");

                if (Environment.GetEnvironmentVariable("MB_CAPTURE_F075") == "1")
                {
                    // Let unscaled-time fail choreography settle (~0.60s) so slam, emblem & smoke look great in screenshot!
                    float tWait = 0f;
                    while (tWait < 0.60f)
                    {
                        tWait += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                        yield return null;
                    }
                    CaptureCameraWithUI("/tmp/f077_campaign_failed_popup.png");
                }

                // 5. Simulate winning Level 9 (SCRAP 3-Wave Boss Siege Finale) -> unlocks GoldenHat and shows juicy CampaignVictoryModal!
                Time.timeScale = 1f;
                CampaignSession.PrepareLevel(9, pendingAutoLaunch: false);
                foreach (var oldPm in GameObject.FindGameObjectsWithTag("PlayersManager"))
                    if (oldPm != null) UnityEngine.Object.Destroy(oldPm);
                yield return null;
                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;

                Component runtimeLv9 = UnityEngine.Object.FindObjectOfType(runtimeType, true) as Component;
                Assert.IsNotNull(runtimeLv9);
                var scrapMgrType = GetGameType("MotorBrawl.Scrap.ScrapGameManager");
                Component scrapMgrLv9 = UnityEngine.Object.FindObjectOfType(scrapMgrType, true) as Component;
                Assert.IsNotNull(scrapMgrLv9, "F-211: Campaign Stage 9 must bootstrap ScrapGameManager.");
                var scrapEngLv9 = (ScrapMatchEngine)scrapMgrType.GetProperty("Engine", AllFlags).GetValue(scrapMgrLv9);
                Assert.AreEqual(ScrapWaveTable.CampaignFinaleTotalWaves, scrapEngLv9.TotalWaves, "F-211: Stage 9 must run curated 3-wave Boss Siege.");
                Assert.IsTrue(scrapEngLv9.IsCampaignFinale);

                runtimeType.GetMethod("HandleScrapCampaignOutcome", AllFlags).Invoke(runtimeLv9, new object[] { true, 3, 28, "" });
                yield return null;

                Assert.IsTrue((bool)runtimeType.GetProperty("LastOutcomeWasVictory", AllFlags).GetValue(runtimeLv9));
                GameObject winModal = GameObject.Find("CampaignVictoryModal");
                Assert.IsNotNull(winModal, "CampaignVictoryModal must appear on Campaign win.");
                Assert.IsNotNull(winModal.transform.Find("CampaignSunburst"), "F-077: Victory modal must include rotating golden sunburst rays.");
                Assert.IsNotNull(winModal.transform.Find("CampaignParticleLayer"), "F-077: Victory modal must include animated confetti cannon layer.");
                Assert.IsNotNull(GameObject.Find("VictoryStar_0"), "F-077: Victory modal must show 3 popping victory stars.");
                Assert.IsNotNull(GameObject.Find("VictoryStar_2"), "F-077: Victory modal must show 3 popping victory stars.");
                Assert.IsNotNull(GameObject.Find("CampaignRewardPlaque"), "F-077: Victory modal must display glowing Hat Reward showcase plaque.");
                Assert.IsNotNull(winModal.GetComponent<AudioSource>(), "F-077: Victory modal must play celebratory victory fanfare.");
                Assert.IsTrue(CosmeticProgressStore.Shared.IsUnlocked(HatId.GoldenHat),
                    "F-074/F-211: Winning Campaign Level 9 must unlock the Golden Hat!");

                if (Environment.GetEnvironmentVariable("MB_CAPTURE_F075") == "1")
                {
                    // Let all 3 staggered stars + reward plaque + confetti burst animate (~0.85s unscaled time)
                    float tWait = 0f;
                    while (tWait < 0.85f)
                    {
                        tWait += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                        yield return null;
                    }
                    CaptureCameraWithUI("/tmp/f077_campaign_victory_popup.png");
                }

                runtimeType.GetMethod("EquipLastRewardHat", AllFlags).Invoke(runtimeLv9, null);
                Assert.AreEqual(HatId.GoldenHat, CosmeticProgressStore.Shared.GetEquippedHat(0),
                    "F-074: Equip button on Victory modal must equip Golden Hat onto P1.");
            }
            finally
            {
                Time.timeScale = 1f;
                CampaignSession.ResetForTests();
                GameModeConfig.ResetToDefaults();
                LogAssert.ignoreFailingMessages = false;
            }
        }

        private static void CaptureCameraWithUI(string path)
        {
            Camera cam = Camera.main;
            if (cam == null) return;

            Canvas[] canvases = UnityEngine.Object.FindObjectsOfType<Canvas>(false);
            var saved = new List<(Canvas c, RenderMode mode, Camera worldCam, float planeDist)>();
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

            RenderTexture rt = new RenderTexture(1280, 720, 24);
            RenderTexture prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            cam.targetTexture = prev;
            RenderTexture.active = null;
            rt.Release();
            UnityEngine.Object.Destroy(rt);
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.Destroy(tex);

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
            Canvas.ForceUpdateCanvases();
        }
    }
}
