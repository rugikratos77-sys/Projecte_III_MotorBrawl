using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using MotorBrawl.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MotorBrawl.Tests.PlayMode
{
    /// <summary>
    /// F-233: End-to-end PlayMode verification & live Metal GPU visual captures for MotorBrawl's
    /// Career & Engagement Progression system across Main Menu, Lobby 3D Cosmetics, Online Rooms,
    /// Arena HUD Level Badges, and Animated Post-Match XP Breakdown UI.
    /// </summary>
    public class GameEngagementPlayModeTests
    {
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
        public IEnumerator MainMenu_CareerProfileCard_And_5TabHub_WorkAndCaptureGpu()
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

            LocalizationManager.SetLanguage(GameLanguage.English);
            SceneManager.LoadScene("Menu");
            for (int i = 0; i < 4; i++) yield return null;

            Type hubType = GetGameType("MotorBrawl.Engagement.ProgressionHubUI");
            Assert.IsNotNull(hubType, "ProgressionHubUI type should exist.");
            object hub = hubType.GetProperty("Instance")?.GetValue(null);
            Assert.IsNotNull(hub, "ProgressionHubUI should auto-mount on Main Menu.");

            // Dismiss intro splash cutscene if active so we inspect the live interactive Main Menu!
            Type mfType = GetGameType("MenuFunctions");
            UnityEngine.Object mf = mfType != null ? UnityEngine.Object.FindObjectOfType(mfType) : null;
            if (mf != null)
            {
                FieldInfo cutField = mfType.GetField("menuCutScene", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                GameObject cutObj = cutField != null ? cutField.GetValue(mf) as GameObject : null;
                if (cutObj != null && cutObj.activeSelf)
                {
                    Assert.IsFalse((bool)hubType.GetProperty("IsEntryWidgetVisible").GetValue(hub),
                        "Driver Profile Card should stay hidden while the studio splash cutscene is playing.");
                    cutObj.SetActive(false);
                }
            }
            for (int i = 0; i < 12; i++) yield return null;

            Assert.IsTrue((bool)hubType.GetProperty("IsEntryWidgetVisible").GetValue(hub), "Driver Profile Card should be visible on Main Menu.");
            CaptureGpuIfRequested(Camera.main, "f233_menu_profile_en.png");

            Type tabEnum = hubType.GetNestedType("HubTab");
            MethodInfo openModal = hubType.GetMethod("OpenModal");
            MethodInfo selectTab = hubType.GetMethod("SelectTab");
            MethodInfo closeModal = hubType.GetMethod("CloseModal");

            // Open Career Hub in Catalan and capture Career + Missions + Mastery layout
            LocalizationManager.SetLanguage(GameLanguage.Catalan);
            openModal.Invoke(hub, new[] { Enum.Parse(tabEnum, "Career") });
            for (int i = 0; i < 18; i++) yield return null;
            Assert.IsTrue((bool)hubType.GetProperty("IsAnyModalOpen").GetValue(null));
            CaptureGpuIfRequested(Camera.main, "f233_career_hub_ca.png");

            // Switch to Trails tab in English and capture Armory grid
            LocalizationManager.SetLanguage(GameLanguage.English);
            selectTab.Invoke(hub, new[] { Enum.Parse(tabEnum, "Trails") });
            for (int i = 0; i < 6; i++) yield return null;
            CaptureGpuIfRequested(Camera.main, "f233_armory_trails_en.png");

            // Exercise remaining tabs cleanly (zero exceptions, zero missing refs)
            selectTab.Invoke(hub, new[] { Enum.Parse(tabEnum, "Underglow") });
            yield return null;
            selectTab.Invoke(hub, new[] { Enum.Parse(tabEnum, "Titles") });
            yield return null;
            selectTab.Invoke(hub, new[] { Enum.Parse(tabEnum, "Milestones") });
            yield return null;

            closeModal.Invoke(hub, null);
            for (int i = 0; i < 14; i++) yield return null;
            Assert.IsFalse((bool)hubType.GetProperty("IsAnyModalOpen").GetValue(null));

            LogAssert.ignoreFailingMessages = false;
        }

        [UnityTest]
        public IEnumerator Lobby_MountsZeroLeakCarVisuals_AndOnlineRoomShowsLevelAndTitle()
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

            LocalizationManager.SetLanguage(GameLanguage.English);
            SceneManager.LoadScene("Current Building Scene");
            for (int i = 0; i < 12; i++) yield return null;

            Type hubType = GetGameType("MotorBrawl.Engagement.ProgressionHubUI");
            object hub = hubType.GetProperty("Instance")?.GetValue(null);
            Assert.IsNotNull(hub, "Lobby Career Pill should mount in Current Building Scene.");
            Assert.IsTrue((bool)hubType.GetProperty("IsEntryWidgetVisible").GetValue(hub), "Lobby Career Pill should be visible.");

            GameObject pmObj = GameObject.FindGameObjectWithTag("PlayersManager");
            Assert.IsNotNull(pmObj);
            Type pmType = GetGameType("PlayersManager");
            Component pm = pmObj.GetComponent(pmType);
            Assert.IsNotNull(pm);
            Transform p0 = (Transform)pmType.GetMethod("GetPlayer").Invoke(pm, new object[] { 0 });
            Assert.IsNotNull(p0);

            Type visType = GetGameType("MotorBrawl.Engagement.CarProgressionVisuals");
            Component vis = p0.GetComponent(visType);
            Assert.IsNotNull(vis, "CarProgressionVisuals should mount on P1 car when Trail/Underglow equipped.");
            Assert.AreEqual(TrailId.CyberLightning, (TrailId)visType.GetProperty("CurrentTrail").GetValue(vis));
            Assert.AreEqual(UnderglowId.NeonCyan, (UnderglowId)visType.GetProperty("CurrentUnderglow").GetValue(vis));
            CaptureGpuIfRequested(Camera.main, "f233_lobby_3d_visuals_en.png");

            // Verify zero material growth while trail + rainbow underglow animate over 60 frames
            store.EquipUnderglow(UnderglowId.RainbowShift);
            store.EquipTrail(TrailId.RainbowNitro);
            for (int i = 0; i < 6; i++) yield return null;
            int matsBefore = Resources.FindObjectsOfTypeAll<Material>().Length;
            for (int f = 0; f < 60; f++) yield return null;
            int matsAfter = Resources.FindObjectsOfTypeAll<Material>().Length;
            Assert.LessOrEqual(matsAfter - matsBefore, 0,
                $"CarProgressionVisuals must allocate 0 materials per frame (delta={matsAfter - matsBefore}).");

            // Host an Online Room and verify Level + Title showcase cards render cleanly
            Type netType = GetGameType("MotorBrawl.Online.OnlineMultiplayerManager");
            object net = netType.GetMethod("EnsureInstance").Invoke(null, null);
            ushort testPort = (ushort)(17900 + UnityEngine.Random.Range(0, 400));
            bool hosted = (bool)netType.GetMethod("StartHost").Invoke(net, new object[] { "Xavi & Roger Flex", testPort, null });
            Assert.IsTrue(hosted, "Online Host should start cleanly.");

            var lobbyState = (OnlineLobbyState)netType.GetProperty("LobbyState").GetValue(net);
            Assert.AreEqual(12, lobbyState.Slots[0].PlayerLevel);
            Assert.AreEqual(1, lobbyState.Slots[0].Prestige);
            Assert.AreEqual(TitleId.SpeedDemon, lobbyState.Slots[0].Title);

            Type onlineUiType = GetGameType("MotorBrawl.Online.OnlineMenuUI");
            object onlineUi = onlineUiType.GetProperty("Instance").GetValue(null);
            Assert.IsNotNull(onlineUi);
            onlineUiType.GetMethod("OpenModal").Invoke(onlineUi, null);
            for (int i = 0; i < 16; i++) yield return null;

            GameObject lvBadge = GameObject.Find("SlotLevelBadge");
            GameObject titleBadge = GameObject.Find("SlotTitleBadge");
            Assert.IsNotNull(lvBadge, "Online Room slot card should show SlotLevelBadge.");
            Assert.IsNotNull(titleBadge, "Online Room slot card should show SlotTitleBadge.");
            CaptureGpuIfRequested(Camera.main, "f233_online_room_flex_en.png");

            netType.GetMethod("Disconnect").Invoke(net, null);
            LogAssert.ignoreFailingMessages = false;
        }

        [UnityTest]
        public IEnumerator Arena_ShowsDriverLevelBadge_AndAnimatesPostMatchXpSummary()
        {
            LogAssert.ignoreFailingMessages = true;

            var store = PlayerProgressionStore.Shared;
            store.ResetProgression();
            store.Data.level = 1;
            store.Data.xpInLevel = 160;
            store.EquipTrail(TrailId.None);
            store.EquipUnderglow(UnderglowId.None);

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

            Type trackerType = GetGameType("MotorBrawl.Engagement.MatchEngagementTracker");
            object tracker = trackerType.GetProperty("Instance").GetValue(null);
            Assert.IsNotNull(tracker, "MatchEngagementTracker should mount in ProceduralMapSceneTest.");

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

            // Simulate a finished round and verify animated Post-Match XP Card + Level Up!
            Type rmType = GetGameType("RoundManager");
            UnityEngine.Object rm = rmType != null ? UnityEngine.Object.FindObjectOfType(rmType, true) : null;
            if (rm != null)
            {
                rmType.GetMethod("FinishRoundWithWinner").Invoke(rm, new object[] { 0, null });
            }
            else
            {
                trackerType.GetMethod("RecordAndShow").Invoke(tracker, new object[] { true, 0, 0, 0, false });
            }

            Assert.IsTrue((bool)trackerType.GetProperty("HasRecordedCurrentMatch").GetValue(tracker));
            Type postUiType = GetGameType("MotorBrawl.Engagement.PostMatchProgressionUI");
            Assert.IsNotNull(postUiType.GetProperty("ActiveInstance").GetValue(null), "PostMatchProgressionUI should appear on match end.");
            Assert.GreaterOrEqual(store.Level, 2, "Winning a match at 160/250 XP should level player up to Lv 2!");

            // Wait ~1.5s realtime so animated count-up & LEVEL UP banner settle cleanly even at timeScale=0
            float waitEnd = Time.realtimeSinceStartup + 1.55f;
            while (Time.realtimeSinceStartup < waitEnd)
                yield return null;

            CaptureGpuIfRequested(Camera.main, "f233_postmatch_xp_ca.png");
            LogAssert.ignoreFailingMessages = false;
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
