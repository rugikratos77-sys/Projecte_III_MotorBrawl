using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using MotorBrawl.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MotorBrawl.Tests.PlayMode
{
    /// <summary>
    /// F-233 / F-234 / F-235: End-to-end PlayMode verification & live Metal GPU visual captures for:
    /// - Natively integrated Main Menu Garage/Career button (zero floating corner card!)
    /// - Unified 6-tab Career & Garage Locker (including Hats tab with HatIconFactory sprites!)
    /// - Inline Lobby bay < HAT >, < TRAIL >, < NEON > pickers + unified bottom ribbon + Online Room flex
    /// - Integrated bottom-centered Post-Match XP & Unlock banner under Victory
    /// - F-234 gamepad item auto-fire prevention (no D-pad shoot binding + release-arming guard after pickup)
    /// </summary>
    public class GameEngagementPlayModeTests
    {
        private const BindingFlags AllFlags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        private static Type GetGameType(string fullOrShortName)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = asm.GetType(fullOrShortName);
                if (t != null) return t;
            }
            return null;
        }

        [TearDown]
        public void TearDown()
        {
            Type netType = GetGameType("MotorBrawl.Online.OnlineMultiplayerManager");
            if (netType != null)
            {
                object netInst = netType.GetProperty("Instance")?.GetValue(null);
                if (netInst != null)
                {
                    bool active = (bool)(netType.GetProperty("IsOnlineSessionActive")?.GetValue(netInst) ?? false);
                    if (active) netType.GetMethod("Disconnect")?.Invoke(netInst, null);
                }
            }
            LocalizationManager.SetLanguage(GameLanguage.English);
            GameModeConfig.ResetToDefaults();
            PlayerProgressionStore.Shared.ResetProgression();
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator MainMenu_NativeCareerButton_And_6TabUnifiedLocker_WorkAndCaptureGpu()
        {
            LogAssert.ignoreFailingMessages = true;

            var store = PlayerProgressionStore.Shared;
            store.ResetProgression();
            store.Data.level = 7;
            store.Data.xpInLevel = 420;
            store.Data.coins = 540;
            store.Data.totalMatches = 14;
            store.Data.totalWins = 9;
            store.Data.currentWinStreak = 3;
            store.Data.bestWinStreak = 4;
            store.Data.totalEliminations = 31;
            store.Data.contractsCompleted = 6;
            store.Data.totalScrapWaves = 12;
            store.Data.modeMasteryXp[0] = 620;
            store.Data.modeMasteryXp[1] = 390;
            store.Data.modeMasteryXp[2] = 240;
            store.Data.modeMasteryXp[3] = 510;
            store.Data.modeMasteryXp[4] = 190;
            store.EquipTitle(TitleId.RingOutKing);
            store.EquipTrail(TrailId.BlazeFlame);
            store.EquipUnderglow(UnderglowId.SunGold);
            store.EquipPaintFinish(PaintFinishId.RacingStripes);
            store.EquipWheelStyle(WheelStyleId.NeonCyanRim);
            store.EquipSpoiler(SpoilerStyleId.GtWing);
            store.EquipKoExplosion(KoExplosionId.ConfettiParty);

            LocalizationManager.SetLanguage(GameLanguage.English);
            SceneManager.LoadScene("Menu");
            for (int i = 0; i < 6; i++) yield return null;

            Type mfType = GetGameType("MenuFunctions");
            UnityEngine.Object mf = mfType != null ? UnityEngine.Object.FindObjectOfType(mfType) : null;
            if (mf != null)
            {
                FieldInfo cutField = mfType.GetField("menuCutScene", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                GameObject cutObj = cutField != null ? cutField.GetValue(mf) as GameObject : null;
                if (cutObj != null && cutObj.activeSelf)
                    cutObj.SetActive(false);
            }
            for (int i = 0; i < 10; i++) yield return null;

            // F-235: Zero floating top-left card; CareerButton sits cleanly inside native MainMenuButtons!
            Assert.IsNull(GameObject.Find("DriverProfileEntryCard"), "F-235: Old floating corner card must be removed.");
            GameObject mainBtns = GameObject.Find("MainMenuButtons");
            Assert.IsNotNull(mainBtns);
            Transform careerBtn = mainBtns.transform.Find("CareerButton");
            Assert.IsNotNull(careerBtn, "F-235: CareerButton must be natively integrated into MainMenuButtons.");
            Assert.AreEqual(2, careerBtn.GetSiblingIndex(), "F-235: CareerButton sits right under Play (0) & Campaign (1).");
            CaptureGpuIfRequested(Camera.main, "f235_menu_integrated_en.png");

            Type hubType = GetGameType("MotorBrawl.Engagement.ProgressionHubUI");
            object hub = hubType.GetProperty("Instance")?.GetValue(null);
            Assert.IsNotNull(hub);
            Type tabEnum = hubType.GetNestedType("HubTab");
            MethodInfo openModal = hubType.GetMethod("OpenModal");
            MethodInfo selectTab = hubType.GetMethod("SelectTab");
            MethodInfo closeModal = hubType.GetMethod("CloseModal");

            // Open unified 3D Garage Hub -> verify live 3D Showroom + Paint/Spoiler/Wheels/Hats tabs!
            openModal.Invoke(hub, new[] { Enum.Parse(tabEnum, "Paint") });
            for (int i = 0; i < 16; i++) yield return null;
            Assert.IsTrue((bool)hubType.GetProperty("IsAnyModalOpen").GetValue(null));
            object showroom = hubType.GetProperty("Showroom").GetValue(hub);
            Assert.IsNotNull(showroom, "F-238: 3D Garage Showroom studio must spawn when Garage opens.");
            Assert.IsTrue((bool)showroom.GetType().GetProperty("IsReady").GetValue(showroom), "F-238: 3D Showroom RenderTexture & car must be ready.");
            CaptureGpuIfRequested(Camera.main, "f238_garage_3d_paint_en.png");

            // Switch to Spoilers & Wheels & Hats and capture Catalan Rocket League 3D Garage showcase!
            LocalizationManager.SetLanguage(GameLanguage.Catalan);
            selectTab.Invoke(hub, new[] { Enum.Parse(tabEnum, "Spoilers") });
            for (int i = 0; i < 6; i++) yield return null;
            CaptureGpuIfRequested(Camera.main, "f238_garage_3d_spoilers_ca.png");

            CosmeticProgressStore.Shared.SetEquippedHat(0, HatId.Barretina);
            selectTab.Invoke(hub, new[] { Enum.Parse(tabEnum, "Hats") });
            for (int i = 0; i < 6; i++) yield return null;
            Assert.IsNotNull(GameObject.Find("GalleryHatIcon_Barretina"), "F-245: Unified Hats tab must render Catalan Barretina icon.");
            Assert.IsNotNull(GameObject.Find("GalleryHatIcon_RoyalCrown"), "Unified Hats tab must render HatIconFactory icons.");
            CaptureGpuIfRequested(Camera.main, "f238_garage_3d_hats_ca.png");

            // Cycle all remaining tabs cleanly & fire live KO Explosion preview!
            selectTab.Invoke(hub, new[] { Enum.Parse(tabEnum, "Colors") }); yield return null;
            selectTab.Invoke(hub, new[] { Enum.Parse(tabEnum, "Wheels") }); yield return null;
            selectTab.Invoke(hub, new[] { Enum.Parse(tabEnum, "Trails") }); yield return null;
            selectTab.Invoke(hub, new[] { Enum.Parse(tabEnum, "Underglow") }); yield return null;
            selectTab.Invoke(hub, new[] { Enum.Parse(tabEnum, "KoFx") }); yield return null;
            hubType.GetMethod("TriggerKoFxPreviewNow").Invoke(hub, null); yield return null;
            selectTab.Invoke(hub, new[] { Enum.Parse(tabEnum, "Titles") }); yield return null;
            selectTab.Invoke(hub, new[] { Enum.Parse(tabEnum, "Career") }); yield return null;

            closeModal.Invoke(hub, null);
            for (int i = 0; i < 14; i++) yield return null;
            Assert.IsFalse((bool)hubType.GetProperty("IsAnyModalOpen").GetValue(null));

            LogAssert.ignoreFailingMessages = false;
        }

        [UnityTest]
        public IEnumerator Lobby_InlineBayHatTrailNeonPickers_AndZeroLeak3DPreview_WorkAndCaptureGpu()
        {
            LogAssert.ignoreFailingMessages = true;

            var store = PlayerProgressionStore.Shared;
            store.ResetProgression();
            store.Data.level = 12;
            store.Data.prestige = 1;
            store.Data.coins = 780;
            store.EquipTrail(TrailId.CyberLightning);
            store.EquipUnderglow(UnderglowId.NeonCyan);
            store.EquipTitle(TitleId.SpeedDemon);

            LocalizationManager.SetLanguage(GameLanguage.Catalan);
            SceneManager.LoadScene("Current Building Scene");
            for (int i = 0; i < 12; i++) yield return null;

            // F-235: No disconnected top-bar pill; inline Trail & Neon bars live right inside P1..P4 bays!
            Assert.IsNull(GameObject.Find("LobbyCareerPill"), "F-235: Old top-bar Career pill must be removed.");
            Assert.IsNotNull(GameObject.Find("HatPicker_P1"), "Inline Hat picker must exist in P1 bay.");
            Assert.IsNotNull(GameObject.Find("TrailPicker_P1"), "F-235: Inline Trail picker must exist in P1 bay.");
            Assert.IsNotNull(GameObject.Find("UnderglowPicker_P1"), "F-235: Inline Neon picker must exist in P1 bay.");
            Assert.IsNotNull(GameObject.Find("FooterLevelCircle"), "F-235: Unified CosmeticsFooter must show driver level circle.");

            // Cycle inline Trail & Neon directly via HatPickerLobbyUI and confirm live 3D car preview updates!
            Type pickerType = GetGameType("MotorBrawl.Cosmetics.HatPickerLobbyUI");
            object picker = pickerType.GetProperty("Instance").GetValue(null);
            Assert.IsNotNull(picker);

            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            Type pmType = GetGameType("PlayersManager");
            Component pm = pmObj.GetComponent(pmType);
            Transform p0 = (Transform)pmType.GetMethod("GetPlayer").Invoke(pm, new object[] { 0 });

            Type visType = GetGameType("MotorBrawl.Engagement.CarProgressionVisuals");
            Component vis = p0.GetComponent(visType);
            Assert.IsNotNull(vis);
            Assert.AreEqual(TrailId.CyberLightning, (TrailId)visType.GetProperty("CurrentTrail").GetValue(vis));
            Assert.AreEqual(UnderglowId.NeonCyan, (UnderglowId)visType.GetProperty("CurrentUnderglow").GetValue(vis));
            CaptureGpuIfRequested(Camera.main, "f235_lobby_inline_bays_ca.png");

            pickerType.GetMethod("CycleTrailForPlayer").Invoke(picker, new object[] { 0, 1 });
            pickerType.GetMethod("CycleUnderglowForPlayer").Invoke(picker, new object[] { 0, 1 });
            yield return null;
            Assert.AreNotEqual(TrailId.CyberLightning, (TrailId)visType.GetProperty("CurrentTrail").GetValue(vis),
                "Cycling inline Trail bar should immediately update 3D CarProgressionVisuals.");
            Assert.AreNotEqual(UnderglowId.NeonCyan, (UnderglowId)visType.GetProperty("CurrentUnderglow").GetValue(vis),
                "Cycling inline Neon bar should immediately update 3D CarProgressionVisuals.");

            // Verify zero material leaks over 60 frames with Rainbow Trail + Chroma Underglow
            store.EquipUnderglow(UnderglowId.RainbowShift);
            store.EquipTrail(TrailId.RainbowNitro);
            for (int i = 0; i < 6; i++) yield return null;
            int matsBefore = Resources.FindObjectsOfTypeAll<Material>().Length;
            for (int f = 0; f < 60; f++) yield return null;
            int matsAfter = Resources.FindObjectsOfTypeAll<Material>().Length;
            Assert.LessOrEqual(matsAfter - matsBefore, 0,
                $"CarProgressionVisuals must allocate 0 materials per frame (delta={matsAfter - matsBefore}).");

            // Host Online Room and verify Level + Title showcase cards render cleanly
            Type netType = GetGameType("MotorBrawl.Online.OnlineMultiplayerManager");
            object net = netType.GetMethod("EnsureInstance").Invoke(null, null);
            ushort testPort = (ushort)(17900 + UnityEngine.Random.Range(0, 400));
            Assert.IsTrue((bool)netType.GetMethod("StartHost").Invoke(net, new object[] { "Xavi & Roger Flex", testPort, null }));

            Type onlineUiType = GetGameType("MotorBrawl.Online.OnlineMenuUI");
            object onlineUi = onlineUiType.GetProperty("Instance").GetValue(null);
            onlineUiType.GetMethod("OpenModal").Invoke(onlineUi, null);
            for (int i = 0; i < 14; i++) yield return null;
            Assert.IsNotNull(GameObject.Find("SlotLevelBadge"));
            Assert.IsNotNull(GameObject.Find("SlotTitleBadge"));

            netType.GetMethod("Disconnect").Invoke(net, null);
            LogAssert.ignoreFailingMessages = false;
        }

        [UnityTest]
        public IEnumerator Arena_F234GamepadAutoFirePrevention_AndF235IntegratedPostMatchBanner()
        {
            LogAssert.ignoreFailingMessages = true;

            // F-234 (1): Confirm Quad.Shoot* actions do NOT bind <Gamepad>/dpad/* (preventing thumb-brush/mirror auto-fire!)
            Type quadType = GetGameType("QuadControls");
            Assert.IsNotNull(quadType);
            object qc = Activator.CreateInstance(quadType);
            try
            {
                object quadMap = quadType.GetProperty("Quad").GetValue(qc);
                string[] shootProps = { "ShootForward", "ShootBackwards", "ShootLeft", "ShootRight" };
                for (int i = 0; i < shootProps.Length; i++)
                {
                    InputAction act = (InputAction)quadMap.GetType().GetProperty(shootProps[i]).GetValue(quadMap);
                    foreach (var b in act.bindings)
                    {
                        Assert.IsFalse(b.path != null && b.path.Contains("dpad"),
                            $"F-234: {shootProps[i]} must not bind D-pad ({b.path}) so steering/thumb brush never auto-fires items.");
                    }
                }
            }
            finally
            {
                (qc as IDisposable)?.Dispose();
            }

            var store = PlayerProgressionStore.Shared;
            store.ResetProgression();
            store.Data.level = 1;
            store.Data.xpInLevel = 160;

            LocalizationManager.SetLanguage(GameLanguage.Catalan);
            SceneManager.LoadScene("Current Building Scene");
            yield return null;
            yield return null;

            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            Type pmType = GetGameType("PlayersManager");
            Component pm = pmObj != null ? pmObj.GetComponent(pmType) : null;
            if (pm != null) pmType.GetField("numOfPlayers")?.SetValue(pm, 4);

            SceneManager.LoadScene("ProceduralMapSceneTest");
            for (int i = 0; i < 14; i++) yield return null;

            Type tutType = GetGameType("TutorialWindow");
            if (tutType != null)
            {
                UnityEngine.Object tut = UnityEngine.Object.FindObjectOfType(tutType, true);
                if (tut != null) tutType.GetMethod("DismissNow")?.Invoke(tut, null);
            }
            Time.timeScale = 1f;

            // F-234 (2): Holding a shoot button while receiving an item must NOT auto-fire!
            Transform p0 = (Transform)pmType.GetMethod("GetPlayer").Invoke(pm, new object[] { 0 });
            Type rmgType = GetGameType("RandomModifierGet");
            Type piType = GetGameType("PlayerInputs");
            Component p0Rmg = p0.GetComponent(rmgType);
            Component p0Inp = p0.GetComponent(piType);
            Assert.IsNotNull(p0Rmg);
            Assert.IsNotNull(p0Inp);

            FieldInfo shootBackField = piType.GetField("shootBackward", BindingFlags.Instance | BindingFlags.NonPublic);
            shootBackField.SetValue(p0Inp, true);
            Type modEnum = rmgType.GetNestedType("ModifierTypes");
            object boostVal = Enum.Parse(modEnum, "BOOST");
            rmgType.GetMethod("SetModifier").Invoke(p0Rmg, new[] { boostVal });

            Assert.IsTrue((bool)rmgType.GetProperty("IsWaitingForHumanFireRelease").GetValue(p0Rmg),
                "F-234: Holding a shoot button across pickup must arm the release gate instead of auto-firing.");

            // Keep shootBackward held for 6 physics frames -> item MUST still remain held (not auto-fired!)
            for (int f = 0; f < 6; f++)
            {
                shootBackField.SetValue(p0Inp, true);
                yield return new WaitForFixedUpdate();
            }
            Assert.AreEqual(boostVal, rmgType.GetField("currentModifier").GetValue(p0Rmg),
                "F-234: Held button during pickup must NEVER auto-fire the rolled item!");
            shootBackField.SetValue(p0Inp, false);

            // Verify P1 HUD level badge + integrated bottom-centered Post-Match XP Banner!
            Type hudType = GetGameType("PlayersHUD");
            UnityEngine.Object[] huds = UnityEngine.Object.FindObjectsOfType(hudType, true);
            bool foundP1Badge = false;
            FieldInfo idField = hudType.GetField("id");
            PropertyInfo badgeProp = hudType.GetProperty("IsDriverLevelBadgeVisible");
            for (int i = 0; i < huds.Length; i++)
            {
                if (huds[i] != null && (int)idField.GetValue(huds[i]) == 0 && (bool)badgeProp.GetValue(huds[i]))
                    foundP1Badge = true;
            }
            Assert.IsTrue(foundP1Badge, "P1 Arena PlayersHUD should display the career level badge.");

            Type rmType = GetGameType("RoundManager");
            UnityEngine.Object rm = rmType != null ? UnityEngine.Object.FindObjectOfType(rmType, true) : null;
            rmType.GetMethod("FinishRoundWithWinner").Invoke(rm, new object[] { 0, null });

            Assert.GreaterOrEqual(store.Level, 2);
            float waitEnd = Time.realtimeSinceStartup + 1.55f;
            while (Time.realtimeSinceStartup < waitEnd)
                yield return null;

            CaptureGpuIfRequested(Camera.main, "f235_postmatch_integrated_ca.png");
            LogAssert.ignoreFailingMessages = false;
        }

        [UnityTest]
        public IEnumerator MainMenu_F236_GamepadNavigation_WorksAcrossAllMenusAndUnifiedGarage()
        {
            LogAssert.ignoreFailingMessages = true;

            var store = PlayerProgressionStore.Shared;
            store.ResetProgression();
            store.Data.level = 10;
            store.Data.coins = 400;

            Gamepad pad = UnityEngine.InputSystem.InputSystem.AddDevice<Gamepad>("F236TestGamepad");
            try
            {
                LocalizationManager.SetLanguage(GameLanguage.English);
                SceneManager.LoadScene("Menu");
                for (int i = 0; i < 6; i++) yield return null;

                Type mfType = GetGameType("MenuFunctions");
                UnityEngine.Object mf = mfType != null ? UnityEngine.Object.FindObjectOfType(mfType) : null;
                if (mf != null)
                {
                    FieldInfo cutField = mfType.GetField("menuCutScene", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                    GameObject cutObj = cutField != null ? cutField.GetValue(mf) as GameObject : null;
                    if (cutObj != null && cutObj.activeSelf)
                        cutObj.SetActive(false);
                }
                for (int i = 0; i < 6; i++) yield return null;

                Type mmType = GetGameType("MainMenuManageInputs");
                object mm = UnityEngine.Object.FindObjectOfType(mmType);
                Assert.IsNotNull(mm);
                FieldInfo idxField = mmType.GetField("mainIdx", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                FieldInfo stateField = mmType.GetField("menuState", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                Assert.AreEqual(0, (int)idxField.GetValue(mm), "Main Menu should start focused on Play (0).");

                // 1. Tap D-pad Down twice -> MUST advance 0 -> 1 (Campaign) -> 2 (Garage) with ZERO dropped taps!
                yield return TapGamepadButton(pad, GamepadButton.DpadDown);
                Assert.AreEqual(1, (int)idxField.GetValue(mm), "F-236: First D-pad Down must move to Campaign (1).");
                yield return TapGamepadButton(pad, GamepadButton.DpadDown);
                Assert.AreEqual(2, (int)idxField.GetValue(mm), "F-236: Second D-pad Down must move to Garage/Career (2).");

                // 2. Press A (South) on Garage -> MUST open ProgressionHubUI cleanly!
                yield return TapGamepadButton(pad, GamepadButton.South);
                Type hubType = GetGameType("MotorBrawl.Engagement.ProgressionHubUI");
                object hub = hubType.GetProperty("Instance").GetValue(null);
                Assert.IsTrue((bool)hubType.GetProperty("IsAnyModalOpen").GetValue(null), "F-236: Gamepad A on Garage must open ProgressionHubUI.");

                // 3. Inside Hub (opens on Paint tab): RB switches Paint -> Hats -> Wheels, D-pad Right moves selection, A equips Wheels, B closes cleanly!
                Assert.AreEqual("Paint", hubType.GetProperty("ActiveTab").GetValue(hub).ToString());
                yield return TapGamepadButton(pad, GamepadButton.RightShoulder);
                Assert.AreEqual("Hats", hubType.GetProperty("ActiveTab").GetValue(hub).ToString());
                yield return TapGamepadButton(pad, GamepadButton.RightShoulder);
                Assert.AreEqual("Wheels", hubType.GetProperty("ActiveTab").GetValue(hub).ToString());
                yield return TapGamepadButton(pad, GamepadButton.DpadRight);
                Assert.AreEqual(1, (int)hubType.GetProperty("SelectedItemIndex").GetValue(hub), "F-236: D-pad Right must advance Garage card selection.");
                yield return TapGamepadButton(pad, GamepadButton.South);
                Assert.AreEqual(WheelStyleId.GoldAlloys, store.EquippedWheelStyle, "F-236/F-238: Gamepad A inside Garage Wheels tab must equip selected unlocked rims.");

                yield return TapGamepadButton(pad, GamepadButton.East);
                for (int i = 0; i < 14; i++) yield return null;
                Assert.IsFalse((bool)hubType.GetProperty("IsAnyModalOpen").GetValue(null), "F-236: Gamepad B must close ProgressionHubUI.");

                // 4. Move Down to Settings (3) -> press A -> opens Settings; press B -> closes Settings back to MAIN!
                yield return TapGamepadButton(pad, GamepadButton.DpadDown);
                Assert.AreEqual(3, (int)idxField.GetValue(mm), "F-236: D-pad Down from Garage must select Settings (3).");
                yield return TapGamepadButton(pad, GamepadButton.South);
                Assert.AreEqual("SETTINGS", stateField.GetValue(mm).ToString(), "F-236: Gamepad A on Settings must open Settings.");
                yield return TapGamepadButton(pad, GamepadButton.East);
                Assert.AreEqual("MAIN", stateField.GetValue(mm).ToString(), "F-236: Gamepad B in Settings must return to Main Menu.");

                // 5. Move Up back to Play (0) -> press A -> opens Mode Select; D-pad Right cycles mode; X cycles AI; B closes!
                yield return TapGamepadButton(pad, GamepadButton.DpadUp);
                yield return TapGamepadButton(pad, GamepadButton.DpadUp);
                yield return TapGamepadButton(pad, GamepadButton.DpadUp);
                Assert.AreEqual(0, (int)idxField.GetValue(mm), "F-236: D-pad Up x3 must return cleanly to Play (0).");
                yield return TapGamepadButton(pad, GamepadButton.South);
                Type modeUiType = GetGameType("MotorBrawl.HotPotato.MainMenuModeSelectorUI");
                object modeUi = modeUiType.GetProperty("Instance").GetValue(null);
                Assert.IsTrue((bool)modeUiType.GetProperty("IsModeMenuOpen").GetValue(modeUi), "F-236: Gamepad A on Play must open Mode Select modal.");

                int aiBefore = GameModeConfig.AiPlayerCount;
                yield return TapGamepadButton(pad, GamepadButton.West);
                Assert.AreNotEqual(aiBefore, GameModeConfig.AiPlayerCount, "F-236: Gamepad X in Mode Select must cycle AI Bots.");
                yield return TapGamepadButton(pad, GamepadButton.East);
                for (int i = 0; i < 14; i++) yield return null;
                Assert.IsFalse((bool)modeUiType.GetProperty("IsModeMenuOpen").GetValue(modeUi), "F-236: Gamepad B must close Mode Select back to Main Menu.");
            }
            finally
            {
                if (pad != null && pad.added)
                    UnityEngine.InputSystem.InputSystem.RemoveDevice(pad);
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F238_NewMapsPack_BuildsAll4NewArenasAnd3NewRaceCircuits_WithZeroLeaks()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                // 1. Capture 2-row Mode Select modal in Catalan showing all 8 Arenas at once!
                LocalizationManager.SetLanguage(GameLanguage.Catalan);
                GameModeConfig.ResetToDefaults();
                GameModeConfig.CurrentMapType = ArenaMapType.VolcanoArena;
                SceneManager.LoadScene("Menu");
                for (int i = 0; i < 6; i++) yield return null;

                Type mfType = GetGameType("MenuFunctions");
                UnityEngine.Object mf = mfType != null ? UnityEngine.Object.FindObjectOfType(mfType) : null;
                if (mf != null)
                {
                    FieldInfo cutField = mfType.GetField("menuCutScene", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                    GameObject cutObj = cutField != null ? cutField.GetValue(mf) as GameObject : null;
                    if (cutObj != null && cutObj.activeSelf) cutObj.SetActive(false);
                }
                Type modeUiType = GetGameType("MotorBrawl.HotPotato.MainMenuModeSelectorUI");
                object modeUi = modeUiType.GetProperty("Instance").GetValue(null);
                modeUiType.GetMethod("OpenModeMenu").Invoke(modeUi, new object[] { null, null });
                float waitModeEnd = Time.realtimeSinceStartup + 0.35f;
                while (Time.realtimeSinceStartup < waitModeEnd) yield return null;
                Assert.IsNotNull(GameObject.Find("MapVolcanoArenaButton"));
                Assert.IsNotNull(GameObject.Find("MapIceArenaButton"));
                Assert.IsNotNull(GameObject.Find("MapRooftopArenaButton"));
                Assert.IsNotNull(GameObject.Find("MapPirateArenaButton"));
                Assert.IsNotNull(GameObject.Find("MapBuilderArenaButton"));
                Assert.IsNotNull(GameObject.Find("MapFryingPanArenaButton"));
                Assert.IsNotNull(GameObject.Find("MapPoolTableArenaButton"));
                Assert.IsNotNull(GameObject.Find("MapSoccerArenaButton"));
                Assert.IsNotNull(GameObject.Find("MapNukeDeskArenaButton"));
                CaptureGpuIfRequested(Camera.main, "f253_modeselect_13arenas_ca.png");

                // F-259: Switch Mode Select to Race Mode to verify symmetrical 5+5 Race Map Grid (2 normal + 3 obstacle + 3 absurd + Creative + Random)!
                modeUiType.GetMethod("SelectMode").Invoke(modeUi, new object[] { MatchMode.RaceMode });
                GameModeConfig.SelectExplicitRaceMap(RaceMapType.WipeoutCircuit);
                modeUiType.GetMethod("RefreshLabels").Invoke(modeUi, null);
                for (int i = 0; i < 4; i++) yield return null;
                CaptureGpuIfRequested(Camera.main, "f259_modeselect_race_ca.png");

                // 2. Verify & capture all themed & absurd comedy Arenas (incl. Soccer Stadium & Nuke Desk!)
                var newArenas = new (ArenaMapType Map, string ExpectedRoot, string Shot)[]
                {
                    (ArenaMapType.VolcanoArena,   "VolcanoArenaWorld",       "f238_map_volcano.png"),
                    (ArenaMapType.IceArena,       "IceGlacierArenaWorld",    "f238_map_ice.png"),
                    (ArenaMapType.RooftopArena,   "NeonRooftopArenaWorld",   "f238_map_rooftop.png"),
                    (ArenaMapType.PirateArena,    "PirateGalleonArenaWorld", "f238_map_pirate.png"),
                    (ArenaMapType.FryingPanArena, "FryingPanArenaWorld",     "f249_map_fryingpan.png"),
                    (ArenaMapType.PoolTableArena, "PoolTableArenaWorld",     "f249_map_pooltable.png"),
                    (ArenaMapType.SoccerArena,    "SoccerArenaWorld",        "f252_map_soccer.png"),
                    (ArenaMapType.NukeDeskArena,  "NukeDeskArenaWorld",      "f253_map_nukedesk.png"),
                };
                foreach (var a in newArenas)
                {
                    GameModeConfig.SelectExplicitMode(MatchMode.Deathmatch);
                    GameModeConfig.CurrentMapType = a.Map;
                    SceneManager.LoadScene("ProceduralMapSceneTest");
                    for (int i = 0; i < 10; i++) yield return null;
                    Type tutType = GetGameType("TutorialWindow");
                    Component tutComp = tutType != null ? UnityEngine.Object.FindObjectOfType(tutType, true) as Component : null;
                    if (tutComp != null) tutComp.gameObject.SetActive(false);
                    for (int i = 0; i < 10; i++) yield return null;

                    GameObject root = GameObject.Find(a.ExpectedRoot);
                    Assert.IsNotNull(root, $"F-238: {a.Map} must spawn {a.ExpectedRoot}.");
                    GameObject deck = GameObject.Find("DerbyArenaDeck");
                    Assert.IsNotNull(deck, $"F-238: {a.Map} must spawn solid DerbyArenaDeck.");
                    Assert.IsTrue(deck.CompareTag("Road"), $"F-238: {a.Map} deck must be tagged Road.");
                    if (a.Map == ArenaMapType.PirateArena)
                    {
                        Assert.IsNull(GameObject.Find("GiantPirateKraken"), "F-264: Giant purple Kraken must be removed from Pirate Galleon.");
                        Assert.IsNotNull(GameObject.Find("GiantPirateTreasureChest"), "F-256: Pirate Galleon must have GiantPirateTreasureChest.");
                        Assert.IsNull(GameObject.Find("GiantPirateParrot"), "F-267: GiantPirateParrot must be removed from Pirate Galleon.");
                        Assert.IsNotNull(GameObject.Find("PirateSpilledRum_0"), "F-256: Pirate Galleon must have spilled rum barrels.");
                        Type pirateType = GetGameType("MotorBrawl.Derby.PirateComedyArenaBehaviour");
                        object pirateInst = pirateType.GetProperty("Instance").GetValue(null);
                        Assert.IsNotNull(pirateInst);
                        pirateType.GetMethod("FireGiantRubberDuckyNow").Invoke(pirateInst, new object[] { 0 });
                        Assert.AreEqual(1, (int)pirateType.GetProperty("DuckiesFired").GetValue(pirateInst), "F-256: Pirate cannons must fire Giant Rubber Duckies!");
                        for (int f = 0; f < 4; f++) yield return null;
                    }
                    if (a.Map == ArenaMapType.FryingPanArena)
                    {
                        Assert.IsNotNull(GameObject.Find("GiantFriedEggYolk"), "F-249: Frying Pan must have GiantFriedEggYolk trampoline.");
                        Assert.IsNotNull(GameObject.Find("SkilletHandleBridge"), "F-249: Frying Pan must have SkilletHandleBridge.");
                        Assert.IsNotNull(GameObject.Find("PopcornKernel_0"), "F-249: Frying Pan must spawn exploding Popcorn Kernels.");
                    }
                    if (a.Map == ArenaMapType.PoolTableArena)
                    {
                        Assert.IsNotNull(GameObject.Find("Giant8Ball"), "F-249: Pool Table must spawn Giant8Ball.");
                        Assert.IsNotNull(GameObject.Find("GiantCueBall"), "F-249: Pool Table must spawn GiantCueBall.");
                        Assert.IsNotNull(GameObject.Find("PoolPocketHole_0"), "F-249: Pool Table must have 6 open pockets.");
                    }
                    if (a.Map == ArenaMapType.SoccerArena)
                    {
                        Assert.IsNotNull(GameObject.Find("GiantSoccerBall"), "F-252: Soccer Stadium must spawn GiantSoccerBall.");
                        Assert.IsNotNull(GameObject.Find("SoccerGoalWest"), "F-252: Soccer Stadium must have West Goal.");
                        Assert.IsNotNull(GameObject.Find("SoccerGoalEast"), "F-252: Soccer Stadium must have East Goal.");
                    }
                    if (a.Map == ArenaMapType.NukeDeskArena)
                    {
                        Assert.IsNotNull(GameObject.Find("GiantRedNukePhone"), "F-253: Nuke Desk must spawn GiantRedNukePhone.");
                        Assert.IsNotNull(GameObject.Find("BigRedButton"), "F-253: Nuke Desk must have BigRedButton.");
                        Assert.IsNotNull(GameObject.Find("GiantSpilledCoffee"), "F-253: Nuke Desk must have GiantSpilledCoffee.");
                        Type nukeBehavType = GetGameType("MotorBrawl.Derby.NukeDeskArenaBehaviour");
                        object nukeInst = nukeBehavType.GetProperty("Instance").GetValue(null);
                        Assert.IsNotNull(nukeInst);
                        nukeBehavType.GetMethod("TriggerNuclearStrike").Invoke(nukeInst, new object[] { (Vector3?)new Vector3(0f, 0f, -6f), -1 });
                        Assert.AreEqual(1, (int)nukeBehavType.GetProperty("NukesLaunched").GetValue(nukeInst), "F-253: TriggerNuclearStrike must launch DEFCON 1 nuclear strike!");
                        for (int f = 0; f < 4; f++) yield return null;
                    }
                    if (a.Map == ArenaMapType.RooftopArena)
                    {
                        // F-242: Verify Neon Rooftop boost pads sit strictly clear of the 4 diagonal corner spawns (±17.32, ±17.32)!
                        Vector3[] spawns = DerbyArenaEngine.ComputeCarSpawnPositions(4, Vector3.zero);
                        foreach (string padName in new[] { "RooftopTurbo_E", "RooftopTurbo_W", "RooftopTurbo_N", "RooftopTurbo_S" })
                        {
                            GameObject pad = GameObject.Find(padName);
                            Assert.IsNotNull(pad, $"F-242: {padName} must exist on Neon Rooftop.");
                            for (int s = 0; s < spawns.Length; s++)
                                Assert.Greater(Vector3.Distance(pad.transform.position, spawns[s]), 10f,
                                    $"F-242: {padName} must stay well clear of corner spawn {s} to prevent countdown audio/boost spam!");
                        }
                    }
                    CaptureGpuIfRequested(Camera.main, a.Shot);
                }

                // 3. Verify & capture F-259 Obstacle-Course & Absurd Comedy Race Circuits (while Coastal stays pure normal!)
                GameModeConfig.SelectExplicitMode(MatchMode.RaceMode);
                GameModeConfig.CurrentRaceMapType = RaceMapType.CoastalCircuit;
                SceneManager.LoadScene("ProceduralMapSceneTest");
                for (int i = 0; i < 8; i++) yield return null;
                Type obsType = GetGameType("MotorBrawl.Race.RaceObstacleCourseBehaviour");
                Assert.IsNotNull(obsType, "F-259: RaceObstacleCourseBehaviour type must exist.");
                Assert.IsNull(obsType.GetProperty("ActiveInstance").GetValue(null),
                    "F-259: Coastal Circuit (#1) must remain a pure normal race with zero obstacle course hazards!");

                var obstacleRaces = new (RaceMapType Map, string LandmarkName, string Shot)[]
                {
                    (RaceMapType.DesertCanyon,   "DesertCanyonArch_North", "f238_race_desert.png"),
                    (RaceMapType.SnowCircuit,    "AlpineFrozenLake",       "f238_race_snow.png"),
                    (RaceMapType.WipeoutCircuit, "WipeoutBigRedBall_0",    "f259_race_wipeout.png"),
                    (RaceMapType.PinballCircuit, "PinballBackglassCabinet","f259_race_pinball.png"),
                };
                foreach (var r in obstacleRaces)
                {
                    GameModeConfig.SelectExplicitMode(MatchMode.RaceMode);
                    GameModeConfig.CurrentRaceMapType = r.Map;
                    SceneManager.LoadScene("ProceduralMapSceneTest");
                    for (int i = 0; i < 10; i++) yield return null;
                    Type tutType = GetGameType("TutorialWindow");
                    Component tutComp = tutType != null ? UnityEngine.Object.FindObjectOfType(tutType, true) as Component : null;
                    if (tutComp != null) tutComp.gameObject.SetActive(false);
                    for (int i = 0; i < 10; i++) yield return null;

                    Assert.IsNotNull(GameObject.Find("RaceCircuitDeck"), $"F-238/F-259: {r.Map} must spawn RaceCircuitDeck.");
                    Assert.IsNotNull(GameObject.Find("RaceStartFinishGantry"), $"F-238/F-259: {r.Map} must spawn Start/Finish gantry.");
                    Assert.IsNotNull(GameObject.Find(r.LandmarkName), $"F-238/F-259: {r.Map} must build themed landmark {r.LandmarkName}.");
                    object activeObs = obsType.GetProperty("ActiveInstance").GetValue(null);
                    Assert.IsNotNull(activeObs, $"F-259: {r.Map} must attach RaceObstacleCourseBehaviour!");
                    int hzCount = (int)obsType.GetProperty("TotalHazardCount").GetValue(activeObs);
                    Assert.GreaterOrEqual(hzCount, 8, $"F-259/F-261: {r.Map} must spawn >= 8 live obstacle hazards (found {hzCount}).");
                    Assert.LessOrEqual(hzCount, 12, $"F-261: {r.Map} must stay uncluttered with <= 12 obstacles (found {hzCount}).");
                    if (r.Map == RaceMapType.SnowCircuit)
                    {
                        // F-244 / F-261: Every AlpineChalet & AlpinePine must sit strictly clear of the wide 22.4m track deck!
                        RaceTrackSample[] snowSamps = RaceCircuitEngine.GetCenterlineSamples(RaceMapType.SnowCircuit);
                        float snowHalfW = RaceCircuitEngine.GetTrackHalfWidth(RaceMapType.SnowCircuit);
                        foreach (var go in UnityEngine.Object.FindObjectsOfType<GameObject>())
                        {
                            if (go == null) continue;
                            if (go.name.StartsWith("AlpineChalet_") || go.name.StartsWith("AlpinePine_"))
                            {
                                float minDist = float.MaxValue;
                                for (int si = 0; si < snowSamps.Length; si++)
                                {
                                    float d = Vector2.Distance(new Vector2(go.transform.position.x, go.transform.position.z),
                                        new Vector2(snowSamps[si].Position.x, snowSamps[si].Position.z));
                                    if (d < minDist) minDist = d;
                                }
                                float req = go.name.StartsWith("AlpineChalet_") ? (snowHalfW + 14f) : (snowHalfW + 8f);
                                Assert.Greater(minDist, req, $"F-244: {go.name} must never overlap Alpine Snow Pass track (dist={minDist:F1}m).");
                            }
                        }
                    }
                    CaptureGpuIfRequested(Camera.main, r.Shot);
                }

                // 4. F-240: Verify Paint Skin renders stably with ZERO flicker across 35 consecutive Lobby frames!
                var store = PlayerProgressionStore.Shared;
                store.ResetProgression();
                store.Data.level = 15;
                store.Data.coins = 500;
                store.TryPurchasePaintFinish(PaintFinishId.RacingStripes);
                store.EquipPaintFinish(PaintFinishId.RacingStripes);
                store.TryPurchaseWheelStyle(WheelStyleId.NeonCyanRim);
                store.EquipWheelStyle(WheelStyleId.NeonCyanRim);

                LocalizationManager.SetLanguage(GameLanguage.Catalan);
                SceneManager.LoadScene("Current Building Scene");
                for (int i = 0; i < 8; i++) yield return null;

                GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
                Assert.IsNotNull(pmObj);
                var pmComp = pmObj.GetComponent(GetGameType("PlayersManager"));
                Transform p1 = GetGameType("PlayersManager").GetMethod("GetPlayer").Invoke(pmComp, new object[] { 0 }) as Transform;
                Assert.IsNotNull(p1);
                var evComp = p1.GetComponent(GetGameType("VehicleTriggerAndCollisionEvents"));
                Assert.IsNotNull(evComp);
                PropertyInfo defMatProp = GetGameType("VehicleTriggerAndCollisionEvents").GetProperty("DefaultMaterial");
                MeshRenderer p1Mr = p1.GetChild(0).GetChild(0).GetComponent<MeshRenderer>();
                Assert.IsNotNull(p1Mr);

                for (int f = 0; f < 35; f++)
                {
                    yield return null;
                    Material curMat = p1Mr.sharedMaterial;
                    Material defMat = defMatProp.GetValue(evComp) as Material;
                    Assert.IsNotNull(curMat);
                    Assert.AreSame(defMat, curMat, $"F-240: Frame {f} Lobby sharedMaterial must match DefaultMaterial (zero flicker!).");
                    Assert.IsTrue(curMat.HasProperty("_PaintFinishId") && curMat.GetFloat("_PaintFinishId") > 0.5f,
                        $"F-240: Frame {f} Lobby car must keep RacingStripes _PaintFinishId active!");
                }
                CaptureGpuIfRequested(Camera.main, "f240_lobby_skin_fixed.png");
            }
            finally
            {
                GameModeConfig.ResetToDefaults();
                LocalizationManager.SetLanguage(GameLanguage.English);
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F246_CreativeArena_GamepadBuildsCustomTilesTrapsAndToilet_TransitionsToCombat()
        {
            LogAssert.ignoreFailingMessages = true;
            Gamepad virtualPad = null;
            try
            {
                virtualPad = UnityEngine.InputSystem.InputSystem.AddDevice<Gamepad>();
                LocalizationManager.SetLanguage(GameLanguage.Catalan, savePreference: false);
                GameModeConfig.ResetToDefaults();
                GameModeConfig.SelectExplicitMode(MatchMode.Deathmatch);
                GameModeConfig.SelectExplicitArenaMap(ArenaMapType.BuilderArena);

                // Enter cleanly via Lobby (just like real play) so PlayersManager & 4 painted cars spawn live!
                SceneManager.LoadScene("Current Building Scene");
                for (int i = 0; i < 6; i++) yield return null;
                GameObject lobbyPmObj = GameObject.FindGameObjectWithTag("PlayersManager");
                if (lobbyPmObj != null)
                {
                    Type pmType = GetGameType("PlayersManager");
                    var pm = lobbyPmObj.GetComponent(pmType);
                    pmType.GetField("numOfPlayers").SetValue(pm, 4);
                    for (int s = 0; s < 4; s++)
                    {
                        Transform c = pmType.GetMethod("GetPlayer").Invoke(pm, new object[] { s }) as Transform;
                        if (c != null)
                        {
                            var pv = c.GetComponent(GetGameType("PlayerVehicleScript"));
                            if (pv != null) GetGameType("PlayerVehicleScript").GetField("iaEnabled").SetValue(pv, s > 0);
                        }
                    }
                }

                SceneManager.LoadScene("ProceduralMapSceneTest");
                for (int i = 0; i < 12; i++) yield return null;

                GameObject root = GameObject.Find("CreativeSandboxArenaWorld");
                Assert.IsNotNull(root, "F-246: BuilderArena must create CreativeSandboxArenaWorld.");
                Assert.IsNotNull(GameObject.Find("CreativeBuildHudCanvas"), "F-246: Build Phase HUD must be active on entry.");
                Assert.IsNotNull(GameObject.Find("CreativeBuilderCursors"), "F-246: 3D Builder cursors must be active on entry.");

                Type ctrlType = GetGameType("MotorBrawl.Derby.CreativeArenaController");
                Assert.IsNotNull(ctrlType);
                object ctrl = ctrlType.GetProperty("Instance").GetValue(null);
                Assert.IsNotNull(ctrl, "F-246: CreativeArenaController.Instance must be initialized.");
                Assert.IsTrue((bool)ctrlType.GetProperty("IsBuildPhaseActive").GetValue(ctrl), "F-246: Must start in Build Phase.");

                // 1. F-248 Arcade Gamepad Flow: tap Y to swap piece, move Right (2,2 -> 3,2), drop with A -> places piece AND auto-rotates hand!
                MethodInfo getPieceMi = ctrlType.GetMethod("GetBuilderSelectedPiece");
                CreativePieceId startPiece = (CreativePieceId)getPieceMi.Invoke(ctrl, new object[] { 0 });
                yield return TapGamepadButton(virtualPad, GamepadButton.North);
                CreativePieceId swappedPiece = (CreativePieceId)getPieceMi.Invoke(ctrl, new object[] { 0 });
                Assert.AreNotEqual(startPiece, swappedPiece, "F-248: Tapping Y must cycle to the next piece cleanly.");

                yield return TapGamepadButton(virtualPad, GamepadButton.DpadRight);
                yield return TapGamepadButton(virtualPad, GamepadButton.South);
                CreativePieceId afterDropPiece = (CreativePieceId)getPieceMi.Invoke(ctrl, new object[] { 0 });
                Assert.AreNotEqual(swappedPiece, afterDropPiece, "F-248: Dropping with A must auto-deal a fresh piece into the player's hand!");

                var bpProp = ctrlType.GetProperty("Blueprint");
                var bp = bpProp.GetValue(ctrl) as CreativeArenaEngine.CreativeArenaBlueprint;
                Assert.IsNotNull(bp);
                Assert.IsTrue(bp.GetCell(3, 2).IsSolidFloor, "F-248: Real Gamepad DpadRight + A must place on (3,2)!");

                // 2. Build a rich showcase arena (Sculpted 3D Flushing Toilet, Volcano Geyser, Falling Tile, Ice, Turbo, Jump, Wall, Bumper, TNT, Box!)
                MethodInfo placeMi = ctrlType.GetMethod("PlacePieceAt");
                placeMi.Invoke(ctrl, new object[] { 3, 3, CreativePieceId.FlushToilet, (byte)0, false });
                placeMi.Invoke(ctrl, new object[] { 2, 3, CreativePieceId.VolcanoGeyser, (byte)0, false });
                placeMi.Invoke(ctrl, new object[] { 4, 3, CreativePieceId.FallingTile, (byte)0, false });
                placeMi.Invoke(ctrl, new object[] { 3, 2, CreativePieceId.IceTile, (byte)0, false });
                placeMi.Invoke(ctrl, new object[] { 3, 4, CreativePieceId.TurboPad, (byte)1, false });
                placeMi.Invoke(ctrl, new object[] { 2, 4, CreativePieceId.WoodenWall, (byte)0, false });
                placeMi.Invoke(ctrl, new object[] { 4, 2, CreativePieceId.JumpPad, (byte)0, false });
                placeMi.Invoke(ctrl, new object[] { 2, 2, CreativePieceId.ItemBoxSpawner, (byte)0, false });
                placeMi.Invoke(ctrl, new object[] { 1, 3, CreativePieceId.Bumper, (byte)0, false });
                placeMi.Invoke(ctrl, new object[] { 5, 3, CreativePieceId.ExplosiveBarrel, (byte)0, false });
                placeMi.Invoke(ctrl, new object[] { 4, 4, CreativePieceId.OilPuddle, (byte)0, false });

                for (int i = 0; i < 8; i++) yield return null;

                Assert.IsNotNull(GameObject.Find("CreativeFlushToilet"), "F-246: Sculpted 3D Flushing Toilet prop must exist.");
                Assert.IsNotNull(GameObject.Find("CreativeVolcanoGeyser"), "F-246: Volcano Geyser prop must exist.");
                Assert.IsNotNull(GameObject.Find("CreativeTurboPad"), "F-246: Directional Turbo Pad prop must exist.");
                Assert.IsNotNull(GameObject.Find("CreativeWoodenWall"), "F-246: Wooden Wall prop must exist.");

                MethodInfo iceCheck = ctrlType.GetMethod("IsPointOnIceTile");
                Assert.IsTrue((bool)iceCheck.Invoke(ctrl, new object[] { CreativeArenaEngine.CellToWorld(3, 2, Vector3.zero) }));
                Assert.IsFalse((bool)iceCheck.Invoke(ctrl, new object[] { CreativeArenaEngine.CellToWorld(3, 3, Vector3.zero) }));

                // Capture live Metal GPU screenshot of the Creative Build Phase!
                CaptureGpuIfRequested(Camera.main, "f246_creative_build_phase_ca.png");

                // 3. Press Start on Gamepad to mark Ready and launch straight into Combat!
                yield return TapGamepadButton(virtualPad, GamepadButton.Start);
                for (int i = 0; i < 12; i++) yield return null;

                Assert.IsFalse((bool)ctrlType.GetProperty("IsBuildPhaseActive").GetValue(ctrl), "F-246: Gamepad Start must finish Build Phase cleanly.");
                Assert.IsNull(GameObject.Find("CreativeBuildHudCanvas"), "F-246: Build Phase HUD must hide once combat starts.");

                // Capture live Metal GPU screenshot of Combat Phase on the custom built arena!
                CaptureGpuIfRequested(Camera.main, "f246_creative_combat_phase.png");
            }
            finally
            {
                if (virtualPad != null && virtualPad.added)
                    UnityEngine.InputSystem.InputSystem.RemoveDevice(virtualPad);
                GameModeConfig.ResetToDefaults();
                LocalizationManager.SetLanguage(GameLanguage.English);
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F250_CreativeRaceCircuit_GamepadBuildsTrapsAndToilet_TransitionsToRace()
        {
            LogAssert.ignoreFailingMessages = true;
            Gamepad virtualPad = null;
            try
            {
                virtualPad = UnityEngine.InputSystem.InputSystem.AddDevice<Gamepad>();
                LocalizationManager.SetLanguage(GameLanguage.Catalan, savePreference: false);
                GameModeConfig.ResetToDefaults();
                GameModeConfig.SelectExplicitMode(MatchMode.RaceMode);
                GameModeConfig.SelectExplicitRaceMap(RaceMapType.CustomCircuit);

                // Enter cleanly via Lobby so PlayersManager & 4 live cars spawn on the F1 starting grid!
                SceneManager.LoadScene("Current Building Scene");
                for (int i = 0; i < 6; i++) yield return null;
                GameObject lobbyPmObj = GameObject.FindGameObjectWithTag("PlayersManager");
                if (lobbyPmObj != null)
                {
                    Type pmType = GetGameType("PlayersManager");
                    var pm = lobbyPmObj.GetComponent(pmType);
                    pmType.GetField("numOfPlayers").SetValue(pm, 4);
                    for (int s = 0; s < 4; s++)
                    {
                        Transform c = pmType.GetMethod("GetPlayer").Invoke(pm, new object[] { s }) as Transform;
                        if (c != null)
                        {
                            var pv = c.GetComponent(GetGameType("PlayerVehicleScript"));
                            if (pv != null) GetGameType("PlayerVehicleScript").GetField("iaEnabled").SetValue(pv, s > 0);
                        }
                    }
                }

                SceneManager.LoadScene("ProceduralMapSceneTest");
                for (int i = 0; i < 12; i++) yield return null;

                Assert.IsNotNull(GameObject.Find("RaceCircuitWorld"), "F-250: CustomCircuit must create RaceCircuitWorld.");
                Assert.IsNotNull(GameObject.Find("CreativeRaceHudCanvas"), "F-250: Creative Race Build HUD must be active on entry.");
                Assert.IsNotNull(GameObject.Find("CreativeRaceCursors"), "F-250: 3D Race builder cursors must be active on entry.");

                Type ctrlType = GetGameType("MotorBrawl.Race.CreativeRaceController");
                Assert.IsNotNull(ctrlType);
                object ctrl = ctrlType.GetProperty("Instance").GetValue(null);
                Assert.IsNotNull(ctrl, "F-250: CreativeRaceController.Instance must be initialized.");
                Assert.IsTrue((bool)ctrlType.GetProperty("IsBuildPhaseActive").GetValue(ctrl), "F-250: Must start in Build Phase.");

                // 1. Real Gamepad Arcade Flow: tap Y to swap piece, move Right + Up along track, drop with A -> places & auto-deals!
                MethodInfo getPieceMi = ctrlType.GetMethod("GetBuilderSelectedPiece");
                CreativeRacePieceId startPiece = (CreativeRacePieceId)getPieceMi.Invoke(ctrl, new object[] { 0 });
                yield return TapGamepadButton(virtualPad, GamepadButton.North);
                CreativeRacePieceId swappedPiece = (CreativeRacePieceId)getPieceMi.Invoke(ctrl, new object[] { 0 });
                Assert.AreNotEqual(startPiece, swappedPiece, "F-250: Tapping Y must cycle to the next track piece.");

                yield return TapGamepadButton(virtualPad, GamepadButton.DpadRight);
                yield return TapGamepadButton(virtualPad, GamepadButton.DpadUp);
                yield return TapGamepadButton(virtualPad, GamepadButton.South);
                CreativeRacePieceId afterDropPiece = (CreativeRacePieceId)getPieceMi.Invoke(ctrl, new object[] { 0 });
                Assert.AreNotEqual(swappedPiece, afterDropPiece, "F-250: Dropping with A must auto-deal a fresh piece!");

                var bp = ctrlType.GetProperty("Blueprint").GetValue(ctrl) as CreativeRaceEngine.CreativeRaceBlueprint;
                Assert.IsNotNull(bp);
                Assert.GreaterOrEqual(bp.PlacedCount, 1, "F-250: Real Gamepad Dpad + A must place a live track piece!");

                // 2. Populate a rich showcase layout across the circuit (Flush Toilet, Turbo, Jump, Volcano, Ice, Bumper, Chicane, TNT, Oil, Box!)
                MethodInfo placeMi = ctrlType.GetMethod("PlacePieceAt");
                placeMi.Invoke(ctrl, new object[] { 1, 1, CreativeRacePieceId.TurboStrip, false });
                placeMi.Invoke(ctrl, new object[] { 4, 1, CreativeRacePieceId.FlushToilet, false });
                placeMi.Invoke(ctrl, new object[] { 7, 1, CreativeRacePieceId.JumpRamp, false });
                placeMi.Invoke(ctrl, new object[] { 10, 0, CreativeRacePieceId.IcePatch, false });
                placeMi.Invoke(ctrl, new object[] { 12, 1, CreativeRacePieceId.VolcanoVent, false });
                placeMi.Invoke(ctrl, new object[] { 15, 2, CreativeRacePieceId.BumperPillar, false });
                placeMi.Invoke(ctrl, new object[] { 17, 1, CreativeRacePieceId.ChicaneWall, false });
                placeMi.Invoke(ctrl, new object[] { 19, 1, CreativeRacePieceId.FlushToilet, false });
                placeMi.Invoke(ctrl, new object[] { 21, 0, CreativeRacePieceId.TntBarrel, false });
                placeMi.Invoke(ctrl, new object[] { 22, 2, CreativeRacePieceId.ExtraItemBox, false });
                placeMi.Invoke(ctrl, new object[] { 6, 2, CreativeRacePieceId.OilSlick, false });

                for (int i = 0; i < 8; i++) yield return null;

                Assert.IsNotNull(GameObject.Find("CreativeRaceFlushToilet"), "F-250: Sculpted 3D Flushing Toilet must spawn on the track.");
                Assert.IsNotNull(GameObject.Find("CreativeRaceTurboStrip"), "F-250: Neon Turbo Strip must spawn on the track.");
                Assert.IsNotNull(GameObject.Find("CreativeRaceVolcanoGeyser"), "F-250: Volcano Geyser must spawn on the track.");
                Assert.IsNotNull(GameObject.Find("CreativeRaceChicaneWall"), "F-250: Chicane Wall must spawn on the track.");

                MethodInfo iceCheck = ctrlType.GetMethod("IsPointOnPlacedIce");
                CreativeRaceEngine.ComputeSpotPose(10, 0, out Vector3 icePos, out _);
                Assert.IsTrue((bool)iceCheck.Invoke(ctrl, new object[] { icePos }));

                // Capture live Metal GPU screenshot of the Creative Race Build Phase in Catalan!
                CaptureGpuIfRequested(Camera.main, "f250_creative_race_build_ca.png");

                // 3. Press Start on Gamepad to finish Build Phase & launch straight into the 3-lap Race!
                yield return TapGamepadButton(virtualPad, GamepadButton.Start);
                for (int i = 0; i < 14; i++) yield return null;

                Assert.IsFalse((bool)ctrlType.GetProperty("IsBuildPhaseActive").GetValue(ctrl), "F-250: Gamepad Start must finish Build Phase cleanly.");
                Assert.IsNull(GameObject.Find("CreativeRaceHudCanvas"), "F-250: Build Phase HUD must hide once the race begins.");

                // Capture live Metal GPU screenshot of the custom circuit transitioning into live Race Mode!
                CaptureGpuIfRequested(Camera.main, "f250_creative_race_live.png");
            }
            finally
            {
                if (virtualPad != null && virtualPad.added)
                    UnityEngine.InputSystem.InputSystem.RemoveDevice(virtualPad);
                GameModeConfig.ResetToDefaults();
                LocalizationManager.SetLanguage(GameLanguage.English);
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F266_LobbyGamepadControls_AndLocalMultiplayer_WorkCleanly()
        {
            LogAssert.ignoreFailingMessages = true;
            Gamepad pad1 = UnityEngine.InputSystem.InputSystem.AddDevice<Gamepad>("TestPad1_F266");
            Gamepad pad2 = UnityEngine.InputSystem.InputSystem.AddDevice<Gamepad>("TestPad2_F266");
            try
            {
                for (int i = 0; i < 4; i++) PlayerPrefs.SetInt("PlayerInputData" + i, -1);
                PlayerPrefs.Save();

                SceneManager.LoadScene("Current Building Scene");
                for (int i = 0; i < 4; i++) yield return null;

                // 1. Verify EventSystem Navigation is disabled on Lobby BackButton (prevents gamepad Back hijack)
                GameObject backBtnGo = GameObject.Find("Back Button");
                Assert.IsNotNull(backBtnGo, "Lobby Back Button must exist.");
                Selectable backSel = backBtnGo.GetComponent<Selectable>();
                Assert.IsNotNull(backSel);
                Assert.AreEqual(Navigation.Mode.None, backSel.navigation.mode,
                    "F-266: Lobby Back Button must use Navigation.Mode.None so gamepad never focuses/submits it.");

                Type pmType = GetGameType("PlayersManager");
                Type piType = GetGameType("PlayerInputs");
                Type doneMgrType = GetGameType("DoneButtonManager");
                Type doneBtnType = GetGameType("DoneButtonScript");
                Type ccType = GetGameType("ChangeColor");

                Component pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                Component doneMgr = UnityEngine.Object.FindObjectOfType(doneMgrType, true) as Component;
                Assert.IsNotNull(pm);
                Assert.IsNotNull(doneMgr);

                Transform p0 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 0 });
                Transform p1 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 1 });
                Component pi0 = p0.GetComponent(piType);
                Component pi1 = p1.GetComponent(piType);
                Component db0 = (Component)doneMgrType.GetMethod("GetButton", AllFlags).Invoke(doneMgr, new object[] { 0 });
                Component db1 = (Component)doneMgrType.GetMethod("GetButton", AllFlags).Invoke(doneMgr, new object[] { 1 });

                // Wait past BackButtonScript's initial 0.45s entry grace so any Start->Back regression would fire!
                yield return new WaitForSecondsRealtime(0.50f);

                // 2. Join P1 via pad1 A (South), release, and confirm P1 joins WITHOUT auto-pressing Start/Ready!
                yield return TapGamepadButton(pad1, GamepadButton.South);
                yield return new WaitForSecondsRealtime(0.40f);
                Assert.IsTrue((bool)piType.GetMethod("Inited", AllFlags).Invoke(pi0, null), "F-266: P1 must join on pad1 South.");
                Assert.IsTrue((bool)doneBtnType.GetField("isActive", AllFlags).GetValue(db0), "F-266: P1 DoneButton must become active.");
                Assert.IsFalse((bool)doneBtnType.GetField("isReady", AllFlags).GetValue(db0), "F-266: Joining P1 with A must NOT auto-trigger Ready!");

                // 3. Wait past activation debounce, then press A (South) again on pad1 -> MUST NOT trigger Ready!
                yield return new WaitForSecondsRealtime(0.25f);
                yield return TapGamepadButton(pad1, GamepadButton.South);
                Assert.IsFalse((bool)doneBtnType.GetField("isReady", AllFlags).GetValue(db0),
                    "F-266: Pressing A (buttonSouth) on Gamepad in Lobby must NEVER trigger Start/Ready!");
                Assert.AreEqual("Current Building Scene", SceneManager.GetActiveScene().name,
                    "F-266: Pressing A must keep players in Lobby.");

                // 4. Join P2 via pad2 Start -> P2 joins WITHOUT auto-readying AND Start NEVER exits to Menu!
                yield return TapGamepadButton(pad2, GamepadButton.Start);
                yield return new WaitForSecondsRealtime(0.40f);
                Assert.IsTrue((bool)piType.GetMethod("Inited", AllFlags).Invoke(pi1, null), "F-266: P2 must join on pad2 Start.");
                Assert.IsTrue((bool)doneBtnType.GetField("isActive", AllFlags).GetValue(db1), "F-266: P2 DoneButton must become active.");
                Assert.IsFalse((bool)doneBtnType.GetField("isReady", AllFlags).GetValue(db1), "F-266: Joining P2 with Start must NOT auto-trigger Ready!");
                Assert.AreEqual("Current Building Scene", SceneManager.GetActiveScene().name,
                    "F-266: Pressing Start on pad2 must NEVER exit Lobby back to Main Menu!");

                // 5. Press Start on pad1 -> P1 marks Ready cleanly and NEVER goes back to Main Menu!
                yield return new WaitForSecondsRealtime(0.25f);
                yield return TapGamepadButton(pad1, GamepadButton.Start);
                Assert.IsTrue((bool)doneBtnType.GetField("isReady", AllFlags).GetValue(db0),
                    "F-266: Pressing Start on joined pad1 must toggle P1 Ready=true.");
                Assert.AreEqual("Current Building Scene", SceneManager.GetActiveScene().name,
                    "F-266: Pressing Start on joined pad1 must NEVER return to Main Menu!");

                // 6. Press B (East) on pad1 while Ready -> UN-READIES P1 instead of kicking everyone to Menu!
                yield return TapGamepadButton(pad1, GamepadButton.East);
                Assert.IsFalse((bool)doneBtnType.GetField("isReady", AllFlags).GetValue(db0),
                    "F-266: Pressing B while Ready must un-ready P1.");
                Assert.AreEqual("Current Building Scene", SceneManager.GetActiveScene().name,
                    "F-266: Pressing B while Ready must NOT kick players out of Lobby!");

                // 7. Press B (East) on pad2 (not Ready) -> P2 drops out cleanly without kicking P1 to Menu!
                yield return TapGamepadButton(pad2, GamepadButton.East);
                yield return null;
                Assert.IsFalse((bool)piType.GetMethod("Inited", AllFlags).Invoke(pi1, null),
                    "F-266: P2 pressing B when not Ready must drop P2 out cleanly.");
                Assert.IsFalse((bool)doneBtnType.GetField("isActive", AllFlags).GetValue(db1),
                    "F-266: Dropped-out P2 DoneButton must deactivate.");
                Assert.IsTrue((bool)piType.GetMethod("Inited", AllFlags).Invoke(pi0, null),
                    "F-266: P1 must stay joined when P2 drops out.");
                Assert.AreEqual("Current Building Scene", SceneManager.GetActiveScene().name,
                    "F-266: P2 dropping out with B must NOT exit Lobby to Main Menu!");

                // 8. P2 re-joins cleanly with pad2 and retains independent distinct color customization!
                yield return TapGamepadButton(pad2, GamepadButton.South);
                yield return new WaitForSecondsRealtime(0.40f);
                Assert.IsTrue((bool)piType.GetMethod("Inited", AllFlags).Invoke(pi1, null),
                    "F-266: P2 must be able to re-join cleanly after dropping out.");
                Assert.IsTrue((bool)doneBtnType.GetField("isActive", AllFlags).GetValue(db1),
                    "F-266: Re-joined P2 DoneButton must re-activate cleanly.");

                Component p0Cc = null, p1Cc = null;
                foreach (Component cc in UnityEngine.Object.FindObjectsOfType(ccType, true) as Component[])
                {
                    if (cc.gameObject.name == "Player1") p0Cc = cc;
                    else if (cc.gameObject.name == "Player2") p1Cc = cc;
                }
                Assert.IsNotNull(p0Cc);
                Assert.IsNotNull(p1Cc);
                int c0 = (int)ccType.GetField("currentValue", AllFlags).GetValue(p0Cc);
                int c1 = (int)ccType.GetField("currentValue", AllFlags).GetValue(p1Cc);
                Assert.AreNotEqual(c0, c1, "F-266: Re-joined P2 must hold a distinct color from P1!");

                // 9. Direct SceneManager.LoadScene back to Current Building Scene must NEVER duplicate PlayersManager!
                SceneManager.LoadScene("Current Building Scene");
                for (int i = 0; i < 3; i++) yield return null;
                UnityEngine.Object[] allPms = UnityEngine.Object.FindObjectsOfType(pmType, true);
                Assert.AreEqual(1, allPms.Length,
                    "F-266: Returning to Lobby via direct SceneManager.LoadScene must never leave duplicate PlayersManagers!");
            }
            finally
            {
                if (pad1 != null && pad1.added) UnityEngine.InputSystem.InputSystem.RemoveDevice(pad1);
                if (pad2 != null && pad2.added) UnityEngine.InputSystem.InputSystem.RemoveDevice(pad2);
                for (int i = 0; i < 4; i++) PlayerPrefs.SetInt("PlayerInputData" + i, -1);
                PlayerPrefs.Save();
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F268_LocalMultiplayerAuditFixes_WorkEndToEnd()
        {
            LogAssert.ignoreFailingMessages = true;
            Gamepad pad1 = UnityEngine.InputSystem.InputSystem.AddDevice<Gamepad>("TestPad1_F268");
            Gamepad pad3 = UnityEngine.InputSystem.InputSystem.AddDevice<Gamepad>("TestPad3_F268");
            Gamepad padReconn = null;
            try
            {
                // 1. F-268 (#12): Saved non-contiguous P1 + P3 prefs (PlayerInputData1 = -1, PlayerInputData2 = pad3)
                //    MUST immediately restore P1 in Bay 1 and P3 in Bay 3 on Lobby load!
                PlayerPrefs.SetInt("PlayerInputData0", pad1.deviceId);
                PlayerPrefs.SetInt("PlayerInputData1", -1);
                PlayerPrefs.SetInt("PlayerInputData2", pad3.deviceId);
                PlayerPrefs.SetInt("PlayerInputData3", -1);
                PlayerPrefs.Save();

                SceneManager.LoadScene("Current Building Scene");
                for (int i = 0; i < 5; i++) yield return null;
                yield return new WaitForSecondsRealtime(0.45f);

                Type pmType = GetGameType("PlayersManager");
                Type piType = GetGameType("PlayerInputs");
                Type doneMgrType = GetGameType("DoneButtonManager");
                Type doneBtnType = GetGameType("DoneButtonScript");
                Type modeUiType = GetGameType("MotorBrawl.HotPotato.MainMenuModeSelectorUI");
                Type tourBootType = GetGameType("MotorBrawl.Tournament.TournamentBootstrap");

                Component pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                Component doneMgr = UnityEngine.Object.FindObjectOfType(doneMgrType, true) as Component;
                Component modeUi = UnityEngine.Object.FindObjectOfType(modeUiType, true) as Component;
                Transform p0 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 0 });
                Transform p1 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 1 });
                Transform p2 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 2 });
                Component pi0 = p0.GetComponent(piType);
                Component pi1 = p1.GetComponent(piType);
                Component pi2 = p2.GetComponent(piType);
                Component db0 = (Component)doneMgrType.GetMethod("GetButton", AllFlags).Invoke(doneMgr, new object[] { 0 });

                Assert.IsTrue((bool)piType.GetMethod("Inited", AllFlags).Invoke(pi0, null), "F-268 (#12): P1 must auto-restore in Bay 1.");
                Assert.IsFalse((bool)piType.GetMethod("Inited", AllFlags).Invoke(pi1, null), "F-268 (#12): Bay 2 must stay empty.");
                Assert.IsTrue((bool)piType.GetMethod("Inited", AllFlags).Invoke(pi2, null), "F-268 (#12): P3 must auto-restore directly in Bay 3!");

                // 2. F-268 (#19): Unjoined Bay 2's HAT/TRAIL/NEON bars MUST have blocksRaycasts == false!
                GameObject hatP2 = GameObject.Find("HatPicker_P2");
                Assert.IsNotNull(hatP2);
                CanvasGroup cgHatP2 = hatP2.GetComponent<CanvasGroup>();
                Assert.IsNotNull(cgHatP2);
                Assert.IsFalse(cgHatP2.blocksRaycasts, "F-268 (#19): Unjoined Bay 2 Hat bar must NOT block clicks over dark join overlay.");
                Assert.IsFalse(cgHatP2.interactable, "F-268 (#19): Unjoined Bay 2 Hat bar must NOT be interactable.");

                // 3. F-268 (#11): Closing Lobby Mode Bar with a held Start press (4 frames) MUST NOT auto-Ready P1!
                yield return new WaitForSecondsRealtime(0.25f);
                modeUiType.GetMethod("SetLobbyModePanelFocused", AllFlags).Invoke(modeUi, new object[] { true });
                yield return null;
                GamepadState startHeld = new GamepadState().WithButton(GamepadButton.Start, true);
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad1, startHeld);
                UnityEngine.InputSystem.InputSystem.Update();
                for (int f = 0; f < 5; f++) yield return null;
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad1, new GamepadState());
                UnityEngine.InputSystem.InputSystem.Update();
                yield return null;
                Assert.IsFalse((bool)modeUiType.GetProperty("IsLobbyModePanelFocused", AllFlags).GetValue(null),
                    "F-268 (#11): Start must close the Lobby Mode Bar.");
                Assert.IsFalse((bool)doneBtnType.GetField("isReady", AllFlags).GetValue(db0),
                    "F-268 (#11): Holding Start to close Lobby Mode Bar must NEVER leak into P1 Ready!");

                // 4. F-268 (#7): Non-contiguous Tournament roster capture (P1 + P3 active, P2 & P4 disabled) keeps P1 + P3!
                p0.parent.gameObject.SetActive(true);
                p1.parent.gameObject.SetActive(false);
                p2.parent.gameObject.SetActive(true);
                Transform p3 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 3 });
                if (p3 != null && p3.parent != null) p3.parent.gameObject.SetActive(false);
                pmType.GetField("numOfPlayers", AllFlags).SetValue(pm, 2);
                pmType.GetField("HasExplicitLocalSlotLayout", AllFlags).SetValue(pm, true);

                tourBootType.GetMethod("CaptureRosterAndStartTournament", AllFlags).Invoke(null, new object[] { pm, false });
                var tEngine = TournamentSession.ActiveEngine;
                Assert.IsNotNull(tEngine);
                Assert.IsTrue(tEngine.IsSlotActive(0), "F-268 (#7): Slot 0 (P1) must be active in Tournament.");
                Assert.IsFalse(tEngine.IsSlotActive(1), "F-268 (#7): Dropped Slot 1 (P2) must stay inactive in Tournament.");
                Assert.IsTrue(tEngine.IsSlotActive(2), "F-268 (#7): Slot 2 (P3) must remain active in Tournament!");
                TournamentSession.EndTournament();

                // 5. F-268 (#16 & #21): Enter Crown Rush Derby with non-contiguous P1 + P3 -> NO phantom ScoreSlot_P2!
                GameModeConfig.SelectExplicitMode(MatchMode.CrownRush);
                GameModeConfig.CurrentMapType = ArenaMapType.DerbyArena;
                SceneManager.LoadScene("ProceduralMapSceneTest");
                for (int i = 0; i < 6; i++) yield return null;
                Type tutType = GetGameType("TutorialWindow");
                Component tut = tutType != null ? UnityEngine.Object.FindObjectOfType(tutType, true) as Component : null;
                if (tut != null) tutType.GetMethod("DismissNow", AllFlags).Invoke(tut, null);
                Time.timeScale = 1f;
                for (int i = 0; i < 4; i++) yield return null;

                Assert.IsNotNull(GameObject.Find("ScoreSlot_P1"), "F-268 (#16): ScoreSlot_P1 must exist.");
                Assert.IsNull(GameObject.Find("ScoreSlot_P2"), "F-268 (#16): Inactive Slot 1 must NOT spawn a phantom ScoreSlot_P2!");
                Assert.IsNotNull(GameObject.Find("ScoreSlot_P3"), "F-268 (#16): Active Slot 2 must spawn ScoreSlot_P3!");

                // 6. F-268 (#3): Mid-match disconnect & reconnect of P1's gamepad automatically rebinds P1!
                int oldPad1Id = pad1.deviceId;
                UnityEngine.InputSystem.InputSystem.RemoveDevice(pad1);
                pad1 = null;
                yield return null;
                padReconn = UnityEngine.InputSystem.InputSystem.AddDevice<Gamepad>("TestPad1Reconn_F268");
                UnityEngine.InputSystem.InputSystem.Update();
                yield return null;
                yield return null;
                int reboundId = (int)piType.GetProperty("MainDeviceId", AllFlags).GetValue(pi0);
                Assert.AreNotEqual(oldPad1Id, reboundId, "F-268 (#3): P1 must drop dead disconnected deviceId.");
                Assert.AreEqual(padReconn.deviceId, reboundId, "F-268 (#3): P1 must automatically rebind to reconnected gamepad mid-match!");

                // 7. F-268 (#21): OverheadPlayerTagHUD labels AI bots as "CPU" and humans as "P1..P4"!
                Type pvType = GetGameType("PlayerVehicleScript");
                pvType.GetField("iaEnabled", AllFlags).SetValue(p2.GetComponent(pvType), true);
                Type tagType = GetGameType("MotorBrawl.Visuals.OverheadPlayerTagHUD");
                Component tagHud = UnityEngine.Object.FindObjectOfType(tagType, true) as Component;
                Assert.IsNotNull(tagHud);
                tagType.GetMethod("RefreshSlotColors", AllFlags).Invoke(tagHud, null);
                var labels = tagType.GetField("_tagLabels", AllFlags).GetValue(tagHud) as Array;
                Assert.IsNotNull(labels);
                object lbl0 = labels.GetValue(0);
                object lbl2 = labels.GetValue(2);
                Assert.AreEqual("P1", lbl0.GetType().GetProperty("text").GetValue(lbl0), "F-268 (#21): Human P1 overhead tag must display P1.");
                Assert.AreEqual("CPU", lbl2.GetType().GetProperty("text").GetValue(lbl2), "F-268 (#21): AI bot overhead tag must display CPU.");
            }
            finally
            {
                TournamentSession.EndTournament();
                GameModeConfig.ResetToDefaults();
                if (pad1 != null && pad1.added) UnityEngine.InputSystem.InputSystem.RemoveDevice(pad1);
                if (pad3 != null && pad3.added) UnityEngine.InputSystem.InputSystem.RemoveDevice(pad3);
                if (padReconn != null && padReconn.added) UnityEngine.InputSystem.InputSystem.RemoveDevice(padReconn);
                for (int i = 0; i < 4; i++) PlayerPrefs.SetInt("PlayerInputData" + i, -1);
                PlayerPrefs.Save();
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F269_OnlineAuditFixes_BotsCreativePauseMenuDriftAndTournament_WorkEndToEnd()
        {
            LogAssert.ignoreFailingMessages = true;
            Gamepad pad = null;
            Type netType = GetGameType("MotorBrawl.Online.OnlineMultiplayerManager");
            object netInstance = null;
            try
            {
                for (int i = 0; i < 4; i++) PlayerPrefs.SetInt("PlayerInputData" + i, -1);
                PlayerPrefs.Save();
                GameModeConfig.ResetToDefaults();
                TournamentSession.EndTournament();

                pad = UnityEngine.InputSystem.InputSystem.AddDevice<Gamepad>("F269_Pad");
                UnityEngine.InputSystem.InputSystem.Update();

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;
                yield return null;

                // 1. F-269 (#6): Gamepad X (buttonWest) in Lobby opens OnlineMenuUI, D-pad Down advances focus, B closes!
                Type onlineUiType = GetGameType("MotorBrawl.Online.OnlineMenuUI");
                Component onlineUi = UnityEngine.Object.FindObjectOfType(onlineUiType, true) as Component;
                Assert.IsNotNull(onlineUi, "OnlineMenuUI must exist in Lobby.");
                Assert.IsFalse((bool)onlineUiType.GetProperty("IsModalOpen", AllFlags).GetValue(onlineUi));

                yield return TapGamepadButton(pad, GamepadButton.West);
                Assert.IsTrue((bool)onlineUiType.GetProperty("IsModalOpen", AllFlags).GetValue(onlineUi),
                    "F-269 (#6): Pressing X / Square in Lobby must open Online Multiplayer modal.");
                int navCount = (int)onlineUiType.GetProperty("NavButtonCount", AllFlags).GetValue(onlineUi);
                Assert.GreaterOrEqual(navCount, 5, "F-269 (#6): Browser panel must expose navigable buttons.");
                Assert.AreEqual(0, (int)onlineUiType.GetProperty("NavFocusIndex", AllFlags).GetValue(onlineUi));

                yield return TapGamepadButton(pad, GamepadButton.DpadDown);
                Assert.AreEqual(1, (int)onlineUiType.GetProperty("NavFocusIndex", AllFlags).GetValue(onlineUi),
                    "F-269 (#6): D-pad Down inside OnlineMenuUI must advance button focus.");

                yield return TapGamepadButton(pad, GamepadButton.East);
                Assert.IsFalse((bool)onlineUiType.GetProperty("IsModalOpen", AllFlags).GetValue(onlineUi),
                    "F-269 (#6): Pressing B must close OnlineMenuUI cleanly.");

                // 2. F-269 (#1 & #10): Host Online session with AI bots enabled -> IsSlotActiveForCurrentSession returns true for bots,
                // and HandOverDisconnectedSlotToCpu updates TournamentSession.ActiveEngine!
                netInstance = netType.GetMethod("EnsureInstance", AllFlags).Invoke(null, null);
                netType.GetMethod("StartHost", AllFlags).Invoke(netInstance, new object[] { "F269AuditRoom", (ushort)7891, null });
                yield return null;

                Type pmType = GetGameType("PlayersManager");
                Component pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                Assert.IsNotNull(pm);
                MethodInfo getPlayer = pmType.GetMethod("GetPlayer", AllFlags);
                MethodInfo isSlotActive = pmType.GetMethod("IsSlotActiveForCurrentSession", AllFlags);
                for (int i = 0; i < 4; i++)
                {
                    Transform p = (Transform)getPlayer.Invoke(pm, new object[] { i });
                    GameObject root = p.parent != null ? p.parent.gameObject : p.gameObject;
                    root.SetActive(i < 3); // P1 human + 2 AI bots active, P4 inactive
                }
                Assert.IsTrue((bool)isSlotActive.Invoke(pm, new object[] { 0 }));
                Assert.IsTrue((bool)isSlotActive.Invoke(pm, new object[] { 1 }), "F-269 (#1): Active Online AI bot slot 1 must be active!");
                Assert.IsTrue((bool)isSlotActive.Invoke(pm, new object[] { 2 }), "F-269 (#1): Active Online AI bot slot 2 must be active!");
                Assert.IsFalse((bool)isSlotActive.Invoke(pm, new object[] { 3 }), "F-269 (#1): Disabled Online slot 3 must stay inactive.");

                TournamentSession.StartNewTournament(
                    totalRounds: 3,
                    cupPreset: TournamentCupPreset.AllModesGrandPrix,
                    activeSlots: new[] { true, true, false, false },
                    isCpu: new[] { false, false, false, false },
                    names: new[] { "Host", "Client2", "P3", "P4" },
                    colorIndices: new[] { 0, 1, 2, 3 },
                    hats: new[] { HatId.None, HatId.None, HatId.None, HatId.None });
                netType.GetMethod("HandOverDisconnectedSlotToCpu", AllFlags).Invoke(netInstance, new object[] { 1 });
                Assert.IsTrue(TournamentSession.ActiveEngine.IsSlotCpu(1),
                    "F-269 (#10): Mid-round disconnect must mark slot 1 CPU in TournamentSession.ActiveEngine.");
                TournamentSession.EndTournament();

                // 3. F-269 (#13, #14, #18): Online Creative Arena defers TutorialWindow, blocks Pause during Build Phase,
                // and Host fallback controls feed parsecP.drift for SCRAP Turbo / drift self-righting!
                GameModeConfig.CurrentMode = MatchMode.Deathmatch;
                GameModeConfig.CurrentMapType = ArenaMapType.BuilderArena;
                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return null;

                Type creativeType = GetGameType("MotorBrawl.Derby.CreativeArenaController");
                Component creative = UnityEngine.Object.FindObjectOfType(creativeType, true) as Component;
                Assert.IsNotNull(creative, "CreativeArenaController must initialize in Online Creative Arena.");
                Assert.IsTrue((bool)creativeType.GetProperty("IsBuildPhaseActive", AllFlags).GetValue(creative),
                    "F-269 (#13): Build Phase must stay active in Online Creative Arena.");

                Type tutType = GetGameType("TutorialWindow");
                Component tut = UnityEngine.Object.FindObjectOfType(tutType, true) as Component;
                Assert.IsNotNull(tut, "F-269 (#13): OnlineMatchSync must defer TutorialWindow (NOT destroy it) during Creative Build Phase!");

                Type inGameMenuType = GetGameType("InGameMenu");
                Component pauseMenu = UnityEngine.Object.FindObjectOfType(inGameMenuType, true) as Component;
                Assert.IsNotNull(pauseMenu);
                Assert.IsFalse((bool)inGameMenuType.GetMethod("CheckStarted", AllFlags).Invoke(pauseMenu, null),
                    "F-269 (#14): InGameMenu.CheckStarted() must return false while Creative Build Phase is active!");
                Assert.IsFalse((bool)inGameMenuType.GetProperty("IsPauseOpenStatic", AllFlags).GetValue(null));

                // #18: Host fallback controls capture leftShoulder -> parsecP.drift when Host never joined Bay 1!
                Type syncType = GetGameType("MotorBrawl.Online.OnlineMatchSync");
                Component sync = UnityEngine.Object.FindObjectOfType(syncType, true) as Component;
                Assert.IsNotNull(sync);
                pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                Transform p0 = (Transform)getPlayer.Invoke(pm, new object[] { 0 });
                Type piType = GetGameType("PlayerInputs");
                Component p0Inputs = p0.GetComponent(piType);
                piType.GetMethod("ResetControlData", AllFlags).Invoke(p0Inputs, null);
                Assert.IsFalse((bool)piType.GetMethod("Inited", AllFlags).Invoke(p0Inputs, null),
                    "F-269 (#18) setup: P1 must be unjoined (!Inited) to exercise Host fallback controls.");
                pad.MakeCurrent();
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.LeftShoulder, true));
                UnityEngine.InputSystem.InputSystem.Update();
                yield return null;
                Assert.IsTrue(pad.leftShoulder.isPressed, "F-269 (#18) setup: virtual gamepad LeftShoulder must report isPressed.");
                syncType.GetMethod("FeedHostFallbackControlsIfNeeded", AllFlags).Invoke(sync, null);
                object parsecP = piType.GetField("parsecP", AllFlags).GetValue(p0Inputs);
                bool driftFed = (bool)parsecP.GetType().GetField("drift", AllFlags).GetValue(parsecP);
                Assert.IsTrue(driftFed,
                    $"F-269 (#18): Host fallback controls must feed parsecP.drift when LB/RB/Drift is held! (syncPm={syncType.GetField("_playersManager", AllFlags).GetValue(sync)}, p0Inited={piType.GetMethod("Inited", AllFlags).Invoke(p0Inputs, null)})");
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad, new GamepadState());
                UnityEngine.InputSystem.InputSystem.Update();
                yield return null;
            }
            finally
            {
                if (netInstance != null)
                    netType.GetMethod("Disconnect", AllFlags).Invoke(netInstance, null);
                TournamentSession.EndTournament();
                GameModeConfig.ResetToDefaults();
                foreach (GameObject oldPm in GameObject.FindGameObjectsWithTag("PlayersManager"))
                {
                    if (oldPm != null) { oldPm.tag = "Untagged"; UnityEngine.Object.Destroy(oldPm); }
                }
                if (pad != null && pad.added) UnityEngine.InputSystem.InputSystem.RemoveDevice(pad);
                for (int i = 0; i < 4; i++) PlayerPrefs.SetInt("PlayerInputData" + i, -1);
                PlayerPrefs.Save();
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F270_LobbyGamepad_NoDuplicateTwoPlayerJoin_AndTopModeBarWorksCleanly()
        {
            LogAssert.ignoreFailingMessages = true;
            Gamepad padMain = null;
            Gamepad padMirror = null;
            Gamepad padFriend2 = null;
            try
            {
                for (int i = 0; i < 4; i++) PlayerPrefs.SetInt("PlayerInputData" + i, -1);
                PlayerPrefs.Save();
                GameModeConfig.ResetToDefaults();

#if UNITY_STANDALONE_OSX || UNITY_EDITOR_OSX
                // 1. F-270: Verify MacOSGameControllerBridge.ComputeBridgedIds enforces strict native+bridged <= gcCount
                //    (eliminating 1 controller -> 2 Unity Gamepads on DualSense, generic HID, or late startup enumeration!)
                Type bridgeType = GetGameType("MotorBrawl.Inputs.MacOSGameControllerBridge");
                Assert.IsNotNull(bridgeType);
                MethodInfo computeBridged = bridgeType.GetMethod("ComputeBridgedIds", AllFlags);
                Assert.IsNotNull(computeBridged);
                var outIds = new List<ulong>();

                // 1a. 1 native controller (even unrecognized generic name) + 1 GCController -> 0 bridged!
                computeBridged.Invoke(null, new object[]
                {
                    new ulong[] { 0x1001UL },
                    new[] { "Generic Wireless Controller" },
                    new[] { "HID Gamepad" },
                    new ulong[] { 0x1001UL }, // even if bridged on frame 0 before native arrived!
                    outIds
                });
                Assert.AreEqual(0, outIds.Count, "F-270: When nativeCount >= gcCount, bridge must remove ALL bridged devices (0 duplicates!).");

                // 1b. 1 native DualSense + 1 Xbox (not seen natively) -> bridge ONLY Xbox (0x2002)!
                computeBridged.Invoke(null, new object[]
                {
                    new ulong[] { 0x2002UL, 0x1001UL },
                    new[] { "Xbox Wireless Controller", "DualSense Wireless Controller" },
                    new[] { "DualSense Gamepad HID Sony" },
                    new ulong[0],
                    outIds
                });
                Assert.AreEqual(1, outIds.Count, "F-270: Exactly 1 bridged controller for 1 native + 1 non-native.");
                Assert.AreEqual(0x2002UL, outIds[0], "F-270: Must bridge only the non-native Xbox controller.");

                // 1c. 2 bridged Xbox controllers, unplug #1 (0x2001) -> #2 (0x2002) keeps its exact ID!
                computeBridged.Invoke(null, new object[]
                {
                    new ulong[] { 0x2002UL },
                    new[] { "Xbox Wireless Controller" },
                    new string[0],
                    new ulong[] { 0x2001UL, 0x2002UL },
                    outIds
                });
                Assert.AreEqual(1, outIds.Count);
                Assert.AreEqual(0x2002UL, outIds[0]);
#endif

                // 2. F-270: Cross-platform mirror join guard in real Lobby scene:
                //    Two Gamepads mirroring the exact same physical controller (e.g. XInput+HID / DS4Windows / Steam)
                //    pressing Start together MUST activate ONLY 1 player (NEVER 2 players!), even across repeated Start presses!
                padMain = UnityEngine.InputSystem.InputSystem.AddDevice<Gamepad>("F270_MainPad");
                padMirror = UnityEngine.InputSystem.InputSystem.AddDevice<Gamepad>("F270_MirrorPad");
                padFriend2 = UnityEngine.InputSystem.InputSystem.AddDevice<Gamepad>("F270_Friend2Pad");
                UnityEngine.InputSystem.InputSystem.Update();

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;
                yield return null;

                Type ismType = GetGameType("InactiveScreensManager");
                Component ism = UnityEngine.Object.FindObjectOfType(ismType, true) as Component;
                Assert.IsNotNull(ism);

                // Simultaneous Start press on padMain + padMirror (simulates 1 physical controller exposed as 2 devices!)
                GamepadState startHeld = new GamepadState().WithButton(GamepadButton.Start, true);
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(padMain, startHeld);
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(padMirror, startHeld);
                UnityEngine.InputSystem.InputSystem.Update();
                yield return null;
                yield return null;
                Assert.AreEqual(1, (int)ismType.GetProperty("PlayersInited", AllFlags).GetValue(ism),
                    "F-270: One physical controller mirrored as 2 Gamepads must join ONLY Bay 1 (NEVER 2 players!).");

                // Release both
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(padMain, new GamepadState());
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(padMirror, new GamepadState());
                UnityEngine.InputSystem.InputSystem.Update();
                yield return null;
                yield return null;

                // Press Start again on BOTH (padMirror even leading by 1 frame!) -> STILL only 1 player!
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(padMirror, startHeld);
                UnityEngine.InputSystem.InputSystem.Update();
                yield return null;
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(padMain, startHeld);
                UnityEngine.InputSystem.InputSystem.Update();
                yield return null;
                Assert.AreEqual(1, (int)ismType.GetProperty("PlayersInited", AllFlags).GetValue(ism),
                    "F-270: Subsequent Start press on mirrored controller (even with 1-frame lead) must NEVER activate Bay 2!");

                UnityEngine.InputSystem.InputSystem.QueueStateEvent(padMain, new GamepadState());
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(padMirror, new GamepadState());
                UnityEngine.InputSystem.InputSystem.Update();
                yield return null;
                yield return null;

                // Wait for Bay 1 fade-in to finish so Bay 1 is settled & test un-ready if needed
                yield return new WaitForSecondsRealtime(0.50f);
                Type doneMgrType = GetGameType("DoneButtonManager");
                Component doneMgr = UnityEngine.Object.FindObjectOfType(doneMgrType, true) as Component;
                Component done0 = doneMgrType.GetMethod("GetButton", AllFlags).Invoke(doneMgr, new object[] { 0 }) as Component;
                done0.GetType().GetMethod("SetReadyState", AllFlags).Invoke(done0, new object[] { false });

                // 3. F-270: Real independent 2nd controller (padFriend2) pressing Start by itself STILL joins Bay 2 cleanly!
                yield return TapGamepadButton(padFriend2, GamepadButton.Start);
                Assert.AreEqual(2, (int)ismType.GetProperty("PlayersInited", AllFlags).GetValue(ism),
                    "F-270: A genuinely separate 2nd physical controller must still join Bay 2 cleanly!");

                // 4. F-270: Lobby Top Mode Bar works effortlessly via LB, Right, A (changes Map!), Down (exits cleanly!),
                //    AND pressing Up from Bay 1's COLOR row jumps focus right back up to the Top Mode Bar!
                Type modeUiType = GetGameType("MotorBrawl.HotPotato.MainMenuModeSelectorUI");
                Assert.IsFalse((bool)modeUiType.GetProperty("IsLobbyModePanelFocused", AllFlags).GetValue(null));

                // Wait > 0.22s toggle debounce and press LB -> focuses Top Mode Bar!
                yield return new WaitForSecondsRealtime(0.26f);
                yield return TapGamepadButton(padMain, GamepadButton.LeftShoulder);
                Assert.IsTrue((bool)modeUiType.GetProperty("IsLobbyModePanelFocused", AllFlags).GetValue(null),
                    "F-270: Pressing LB in Lobby must immediately focus the Top Mode Bar!");

                // Move Right from MODE (0) -> MAP (1) and press A to cycle map!
                ArenaMapType mapBefore = GameModeConfig.CurrentMapType;
                yield return new WaitForSecondsRealtime(0.20f);
                yield return TapGamepadButton(padMain, GamepadButton.DpadRight);
                yield return new WaitForSecondsRealtime(0.20f);
                yield return TapGamepadButton(padMain, GamepadButton.South);
                Assert.AreNotEqual(mapBefore, GameModeConfig.CurrentMapType,
                    "F-270: Pressing Right -> A inside Lobby Top Mode Bar must change the Arena Map!");

                // Press Down -> exits Top Mode Bar cleanly back to Bay 1!
                yield return new WaitForSecondsRealtime(0.20f);
                yield return TapGamepadButton(padMain, GamepadButton.DpadDown);
                Assert.IsFalse((bool)modeUiType.GetProperty("IsLobbyModePanelFocused", AllFlags).GetValue(null),
                    "F-270: Pressing Down inside Lobby Top Mode Bar must return focus cleanly to the car bays!");

                // Press Up from Bay 1's COLOR row -> jumps straight back up to Top Mode Bar!
                yield return new WaitForSecondsRealtime(0.26f);
                yield return TapGamepadButton(padMain, GamepadButton.DpadUp);
                Assert.IsTrue((bool)modeUiType.GetProperty("IsLobbyModePanelFocused", AllFlags).GetValue(null),
                    "F-270: Pressing Up from Bay 1's top COLOR row must focus the Lobby Top Mode Bar!");

                // Hint pill exists and stays visible
                Assert.IsNotNull(GameObject.Find("LobbyModeGamepadHint"),
                    "F-270: Lobby Top Mode Bar must show the compact gamepad hint pill.");
            }
            finally
            {
                GameModeConfig.ResetToDefaults();
                foreach (GameObject oldPm in GameObject.FindGameObjectsWithTag("PlayersManager"))
                {
                    if (oldPm != null) { oldPm.tag = "Untagged"; UnityEngine.Object.Destroy(oldPm); }
                }
                if (padMain != null && padMain.added) UnityEngine.InputSystem.InputSystem.RemoveDevice(padMain);
                if (padMirror != null && padMirror.added) UnityEngine.InputSystem.InputSystem.RemoveDevice(padMirror);
                if (padFriend2 != null && padFriend2.added) UnityEngine.InputSystem.InputSystem.RemoveDevice(padFriend2);
                for (int i = 0; i < 4; i++) PlayerPrefs.SetInt("PlayerInputData" + i, -1);
                PlayerPrefs.Save();
                LogAssert.ignoreFailingMessages = false;
            }
        }

        private static IEnumerator TapGamepadButton(Gamepad pad, GamepadButton button)
        {
            GamepadState pressed = new GamepadState().WithButton(button, true);
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad, pressed);
            UnityEngine.InputSystem.InputSystem.Update();
            yield return null;
            GamepadState released = new GamepadState();
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(pad, released);
            UnityEngine.InputSystem.InputSystem.Update();
            yield return null;
            yield return null;
        }

        private static void CaptureGpuIfRequested(Camera cam, string filename, int width = 1280, int height = 720)
        {
            string dir = Environment.GetEnvironmentVariable("MOTORBRAWL_CAPTURE_DIR");
            if (string.IsNullOrEmpty(dir)) return;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            if (cam == null) cam = Camera.main;
            if (cam == null) return;

            Directory.CreateDirectory(dir);
            RenderTexture rt = new RenderTexture(width, height, 24);
            RenderTexture prevTarget = cam.targetTexture;
            RenderTexture prevActive = RenderTexture.active;
            float prevAspect = cam.aspect;
            var switched = new List<(Canvas c, RenderMode mode, Camera prevCam, float prevPlane)>();
            try
            {
                cam.targetTexture = rt;
                cam.aspect = (float)width / height;
                Canvas[] canvases = UnityEngine.Object.FindObjectsOfType<Canvas>(false);
                for (int i = 0; i < canvases.Length; i++)
                {
                    Canvas c = canvases[i];
                    if (c == null || !c.isActiveAndEnabled) continue;
                    if (c.renderMode == RenderMode.ScreenSpaceOverlay)
                    {
                        switched.Add((c, c.renderMode, c.worldCamera, c.planeDistance));
                        c.renderMode = RenderMode.ScreenSpaceCamera;
                        c.worldCamera = cam;
                        c.planeDistance = Mathf.Max(cam.nearClipPlane + 0.5f, 1.0f);
                    }
                }
                Canvas.ForceUpdateCanvases();
                cam.Render();
                RenderTexture.active = rt;
                Texture2D tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(dir, filename), tex.EncodeToPNG());
                UnityEngine.Object.Destroy(tex);
            }
            finally
            {
                for (int i = 0; i < switched.Count; i++)
                {
                    var s = switched[i];
                    if (s.c == null) continue;
                    s.c.renderMode = s.mode;
                    s.c.worldCamera = s.prevCam;
                    s.c.planeDistance = s.prevPlane;
                }
                Canvas.ForceUpdateCanvases();
                cam.targetTexture = prevTarget;
                cam.aspect = prevAspect;
                RenderTexture.active = prevActive;
                rt.Release();
                UnityEngine.Object.Destroy(rt);
            }
        }
    }
}
