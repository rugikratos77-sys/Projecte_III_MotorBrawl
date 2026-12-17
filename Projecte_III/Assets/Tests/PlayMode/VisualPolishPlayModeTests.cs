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

                string captureDir = Environment.GetEnvironmentVariable("MOTORBRAWL_CAPTURE_DIR");
                if (!string.IsNullOrEmpty(captureDir) && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
                {
                    // Apply colorful car materials for realistic gameplay preview capture
                    string[] sampleMats = { "Cars_Red", "Cars_Blue", "Cars_Yellow", "Cars_Green" };
                    var veType = GetGameType("VehicleTriggerAndCollisionEvents");
                    for (int i = 0; i < 4; i++)
                    {
                        Material m = Resources.Load<Material>("Materials/CarMaterials/Flat/" + sampleMats[i]);
                        Transform pi = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { i });
                        if (m != null && pi != null)
                        {
                            var ve = pi.GetComponent(veType);
                            veType.GetProperty("DefaultMaterial", AllFlags).SetValue(ve, m);
                        }
                    }
                    yield return null;
                    yield return null;
                    CaptureCamera(System.IO.Path.Combine(captureDir, "cartoon_lobby.png"));
                }

                // Also verify ProceduralMapSceneTest stylizes world props & road tiles cleanly
                pmType.GetField("numOfPlayers", AllFlags).SetValue(pm, 4);
                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();

                var tutType = GetGameType("TutorialWindow");
                var tut = UnityEngine.Object.FindObjectOfType(tutType, true) as Component;
                if (tut != null) tutType.GetMethod("DismissNow", AllFlags).Invoke(tut, null);
                yield return new WaitForSeconds(0.4f);

                int toonWorldCount = 0;
                int stylizedTrackCount = 0;
                int stylizedGrassCount = 0;
                int celWorldCount = 0;
                foreach (var r in UnityEngine.Object.FindObjectsOfType<MeshRenderer>(false))
                {
                    if (r == null || r.sharedMaterial == null || r.sharedMaterial.shader == null) continue;
                    string sn = r.sharedMaterial.shader.name;
                    if (sn == "MotorBrawl/URP/CarToonOutline") toonWorldCount++;
                    else if (sn == "MotorBrawl/URP/StylizedTrack") stylizedTrackCount++;
                    else if (sn == "MotorBrawl/URP/StylizedGrass") stylizedGrassCount++;
                    else if (sn == "MotorBrawl/URP/WorldToonCel") celWorldCount++;
                }
                Assert.Greater(toonWorldCount, 5, "Arena props/cars/buildings should be stylized with CarToonOutline.");
                Assert.Greater(stylizedTrackCount + celWorldCount, 0, "Arena roads should be stylized with StylizedTrack or WorldToonCel.");
                Assert.Greater(stylizedGrassCount, 1, "Arena ground and per-tile grass planes should be stylized with StylizedGrass.");

                GameObject startRoad = GameObject.Find("StartRoad");
                Assert.IsNotNull(startRoad, "StartRoad should exist in ProceduralMapSceneTest.");
                Assert.Greater(startRoad.transform.childCount, 0);
                Transform beautifier = startRoad.transform.GetChild(0).Find("SteamTileBeautifier");
                Assert.IsNotNull(beautifier, "ProceduralTileBeautifier should dress initial StartRoad tile.");

                if (!string.IsNullOrEmpty(captureDir) && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
                {
                    Debug.Log($"[VisualCapture] Shaders: ToonOutline={toonWorldCount}, StylizedTrack={stylizedTrackCount}, StylizedGrass={stylizedGrassCount}, WorldToonCel={celWorldCount}, Tiles={startRoad.transform.childCount}");
                    // Warm up Metal PSOs with two off-screen renders before capturing the final PNGs
                    if (Camera.main != null)
                    {
                        var warmRt = new RenderTexture(256, 144, 24);
                        var prev = Camera.main.targetTexture;
                        Camera.main.targetTexture = warmRt;
                        Camera.main.Render();
                        yield return null;
                        Camera.main.Render();
                        Camera.main.targetTexture = prev;
                        UnityEngine.Object.Destroy(warmRt);
                    }
                    yield return null;
                    CaptureCamera(System.IO.Path.Combine(captureDir, "steam_arena_start.png"));

                    // Also capture a forward procedural tile (preferring a turn tile if spawned)
                    Transform sampleTile = null;
                    var roadDataType = GetGameType("RoadData");
                    for (int i = 1; i < startRoad.transform.childCount; i++)
                    {
                        Transform child = startRoad.transform.GetChild(i);
                        Component rd = child.GetComponent(roadDataType);
                        if (rd != null)
                        {
                            object rtVal = roadDataType.GetProperty("RoadType", AllFlags)?.GetValue(rd);
                            if (rtVal != null && rtVal.ToString() != "STRAIGHT")
                            {
                                sampleTile = child;
                                break;
                            }
                        }
                        if (sampleTile == null) sampleTile = child;
                    }
                    if (sampleTile != null && Camera.main != null)
                    {
                        var cam = Camera.main;
                        Vector3 savedPos = cam.transform.position;
                        Quaternion savedRot = cam.transform.rotation;
                        Vector3 tileFocus = sampleTile.position + sampleTile.forward * 14f;
                        cam.transform.position = tileFocus - sampleTile.forward * 18f + Vector3.up * 24f;
                        cam.transform.LookAt(tileFocus);
                        CaptureCamera(System.IO.Path.Combine(captureDir, "steam_arena_turn.png"));
                        cam.transform.position = savedPos;
                        cam.transform.rotation = savedRot;
                    }
                }

                Assert.IsEmpty(unexpectedErrors, "Unexpected errors in VisualPolish test:\n" + string.Join("\n---\n", unexpectedErrors));
            }
            finally
            {
                Application.logMessageReceived -= logHandler;
                LogAssert.ignoreFailingMessages = false;
            }
        }

        private static void CaptureCamera(string path)
        {
            var cam = Camera.main;
            if (cam == null) return;
            var rt = new RenderTexture(1280, 720, 24);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            cam.targetTexture = prev;
            RenderTexture.active = null;
            UnityEngine.Object.Destroy(rt);
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.Destroy(tex);
        }

        private static void CaptureCameraWithUI(string path)
        {
            var cam = Camera.main;
            if (cam == null) return;

            var canvases = UnityEngine.Object.FindObjectsOfType<Canvas>(false);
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
            CaptureCamera(path);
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

        [UnityTest]
        public IEnumerator VisualPolish_CapturesUiScreensWhenRequested()
        {
            string uiDir = Environment.GetEnvironmentVariable("MOTORBRAWL_UI_CAPTURE_DIR");
            if (string.IsNullOrEmpty(uiDir) || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                yield break;

            LogAssert.ignoreFailingMessages = true;
            try
            {
                var gmcType = GetGameType("MotorBrawl.Core.GameModeConfig");
                var matchModeType = GetGameType("MotorBrawl.Core.MatchMode");
                gmcType.GetProperty("CurrentMode", AllFlags)?.SetValue(null, Enum.Parse(matchModeType, "Deathmatch"));

                // 1. Main Menu (Deathmatch + Hot Potato expanded + Online modal)
                SceneManager.LoadScene("Menu");
                yield return null;
                yield return null;
                yield return null;
                var cutscene = UnityEngine.Object.FindObjectOfType(GetGameType("InitCutscene"), true) as Component;
                if (cutscene != null) cutscene.gameObject.SetActive(false);
                var fade = GameObject.Find("FadeBlackImage");
                if (fade != null) fade.SetActive(false);
                var blackCut = GameObject.Find("BlackBGCutScene");
                if (blackCut != null) blackCut.SetActive(false);
                yield return null;
                CaptureCameraWithUI(System.IO.Path.Combine(uiDir, "ui_menu.png"));
                CaptureCameraWithUI(System.IO.Path.Combine(uiDir, "ui_menu.png"));

                // Open the Play-triggered Game Mode Selection Menu with Crown Rush highlighted
                var modeUiType = GetGameType("MotorBrawl.HotPotato.MainMenuModeSelectorUI");
                var modeUi = UnityEngine.Object.FindObjectOfType(modeUiType, true) as Component;
                if (modeUi != null)
                {
                    gmcType.GetProperty("CurrentMode", AllFlags)?.SetValue(null, Enum.Parse(matchModeType, "CrownRush"));
                    modeUiType.GetMethod("OpenModeMenu", AllFlags)?.Invoke(modeUi, new object[] { null, null });
                    yield return new WaitForSecondsRealtime(0.25f);
                    CaptureCameraWithUI(System.IO.Path.Combine(uiDir, "ui_menu_gamemode_modal.png"));
                    modeUiType.GetMethod("CloseModeMenu", AllFlags)?.Invoke(modeUi, null);
                }

                // Capture Settings & Credits overlays on Main Menu
                var settingsComp = UnityEngine.Object.FindObjectOfType(GetGameType("SettingsMenuScript"), true) as Component;
                if (settingsComp != null)
                {
                    settingsComp.gameObject.SetActive(true);
                    yield return null;
                    CaptureCameraWithUI(System.IO.Path.Combine(uiDir, "ui_menu_settings.png"));
                    settingsComp.gameObject.SetActive(false);
                }
                foreach (var rtObj in UnityEngine.Object.FindObjectsOfType<RectTransform>(true))
                {
                    if (rtObj != null && rtObj.gameObject.name == "BGCredits")
                    {
                        rtObj.gameObject.SetActive(true);
                        yield return null;
                        CaptureCameraWithUI(System.IO.Path.Combine(uiDir, "ui_menu_credits.png"));
                        rtObj.gameObject.SetActive(false);
                        break;
                    }
                }

                // Set Hot Potato for Lobby capture below
                gmcType.GetProperty("CurrentMode", AllFlags)?.SetValue(null, Enum.Parse(matchModeType, "HotPotato"));

                // 2. Lobby (Current Building Scene) in Hot Potato mode + Hats Gallery modal + Online Modal
                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;
                yield return null;
                var fadeLobby = GameObject.Find("FadeBlackImage");
                if (fadeLobby != null) fadeLobby.SetActive(false);

                // Apply vibrant colors and 4 distinct 3D hats so we visually verify roof mount height on all 4 cars!
                var pmType = GetGameType("PlayersManager");
                var pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                string[] sampleMats = { "Cars_Red", "Cars_Blue", "Cars_Yellow", "Cars_Green" };
                string[] sampleHats = { "PropellerCap", "RoyalCrown", "VikingHelmet", "TopHat" };
                var veType = GetGameType("VehicleTriggerAndCollisionEvents");
                var hatAttachType = GetGameType("MotorBrawl.Cosmetics.CarHatAttachment");
                var hatIdType = GetGameType("MotorBrawl.Core.HatId");
                for (int i = 0; i < 4; i++)
                {
                    Material m = Resources.Load<Material>("Materials/CarMaterials/Flat/" + sampleMats[i]);
                    Transform pi = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { i });
                    if (m != null && pi != null)
                    {
                        var ve = pi.GetComponent(veType);
                        veType.GetProperty("DefaultMaterial", AllFlags).SetValue(ve, m);
                        var hatComp = pi.GetComponent(hatAttachType);
                        if (hatComp != null && hatIdType != null)
                            hatAttachType.GetMethod("EquipHat", AllFlags)?.Invoke(hatComp, new object[] { Enum.Parse(hatIdType, sampleHats[i]) });
                    }
                }
                yield return null;
                CaptureCameraWithUI(System.IO.Path.Combine(uiDir, "ui_lobby.png"));
                CaptureCameraWithUI(System.IO.Path.Combine(uiDir, "ui_lobby.png"));

                var hatUiType = GetGameType("MotorBrawl.Cosmetics.HatPickerLobbyUI");
                var hatUi = UnityEngine.Object.FindObjectOfType(hatUiType, true) as Component;
                if (hatUi != null)
                {
                    hatUiType.GetMethod("ToggleGalleryModal", AllFlags)?.Invoke(hatUi, null);
                    yield return null;
                    CaptureCameraWithUI(System.IO.Path.Combine(uiDir, "ui_hats_modal.png"));
                    hatUiType.GetMethod("ToggleGalleryModal", AllFlags)?.Invoke(hatUi, null);
                }

                // Open Lobby-aligned Online Multiplayer modal (Browser + Connected 4-Column Room view!)
                var onlineType = GetGameType("MotorBrawl.Online.OnlineMenuUI");
                var onlineUi = UnityEngine.Object.FindObjectOfType(onlineType, true) as Component;
                if (onlineUi != null)
                {
                    onlineType.GetMethod("OpenModal", AllFlags)?.Invoke(onlineUi, null);
                    yield return null;
                    CaptureCameraWithUI(System.IO.Path.Combine(uiDir, "ui_online_modal.png"));

                    var netType = GetGameType("MotorBrawl.Online.OnlineMultiplayerManager");
                    var netInst = netType?.GetMethod("EnsureInstance", AllFlags)?.Invoke(null, null);
                    if (netInst != null)
                    {
                        netType.GetMethod("StartHost", AllFlags)?.Invoke(netInst, new object[] { "MotorBrawl LAN", (ushort)17788, (int?)47908 });
                        yield return null;
                        CaptureCameraWithUI(System.IO.Path.Combine(uiDir, "ui_online_room_lobby.png"));
                        netType.GetMethod("Disconnect", AllFlags)?.Invoke(netInst, null);
                    }
                    onlineType.GetMethod("CloseModal", AllFlags)?.Invoke(onlineUi, null);
                }

                // 3. Arena in Hot Potato Mode (shows colorful cars + stylized PlayersHUD + Hot Potato Fuse Dashboard!)
                pmType.GetField("numOfPlayers", AllFlags)?.SetValue(pm, 4);
                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();
                var tutType = GetGameType("TutorialWindow");
                var tut = UnityEngine.Object.FindObjectOfType(tutType, true) as Component;
                foreach (var img in UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.Image>(false))
                {
                    string n = img.gameObject.name.ToLowerInvariant();
                    if (n.Contains("fade") || n.Contains("blackbg"))
                        img.gameObject.SetActive(false);
                }
                yield return null;
                CaptureCameraWithUI(System.IO.Path.Combine(uiDir, "ui_arena_tutorial.png"));

                if (tut != null) tutType.GetMethod("DismissNow", AllFlags)?.Invoke(tut, null);
                var hpType = GetGameType("MotorBrawl.HotPotato.HotPotatoManager");
                var hp = UnityEngine.Object.FindObjectOfType(hpType, true) as Component;
                if (hp != null) hpType.GetMethod("StartHotPotatoNow", AllFlags)?.Invoke(hp, new object[] { 0 });
                yield return new WaitForSeconds(0.45f);
                // Display 4 modifier icons (Shockwave, Black Hole, SaltoBomba, Boost) on PlayersHUD cards to visually verify icon coherence!
                var pHudType = GetGameType("PlayersHUD");
                var allHuds = UnityEngine.Object.FindObjectsOfType(pHudType, true);
                Sprite[] previewIcons =
                {
                    Resources.Load<Sprite>("Sprites/UIImages/Shockwave_Icon"),
                    Resources.Load<Sprite>("Sprites/UIImages/GravityChaos_Icon"),
                    Resources.Load<Sprite>("Sprites/UIImages/Modifier Icons/SaltoBomba"),
                    Resources.Load<Sprite>("Sprites/UIImages/Modifier Icons/boost")
                };
                for (int h = 0; h < allHuds.Length; h++)
                {
                    Component ph = allHuds[h] as Component;
                    if (ph == null || ph.transform.childCount <= 2) continue;
                    int pid = (int)pHudType.GetField("id", AllFlags).GetValue(ph);
                    Transform modBox = ph.transform.GetChild(2);
                    if (modBox.childCount > 0 && pid >= 0 && pid < previewIcons.Length && previewIcons[pid] != null)
                    {
                        var modImg = modBox.GetChild(0).GetComponent<UnityEngine.UI.Image>();
                        if (modImg != null)
                        {
                            modImg.sprite = previewIcons[pid];
                            modImg.gameObject.SetActive(true);
                        }
                    }
                }
                foreach (var img in UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.Image>(false))
                {
                    string n = img.gameObject.name.ToLowerInvariant();
                    if (n.Contains("fade") || n.Contains("blackbg"))
                        img.gameObject.SetActive(false);
                }
                yield return null;
                CaptureCameraWithUI(System.IO.Path.Combine(uiDir, "ui_arena_hotpotato.png"));
                CaptureCameraWithUI(System.IO.Path.Combine(uiDir, "ui_arena_hotpotato.png"));

                // Capture In-Game Pause Menu (MenuSet)
                foreach (var rtObj in UnityEngine.Object.FindObjectsOfType<RectTransform>(true))
                {
                    if (rtObj != null && rtObj.gameObject.name == "MenuSet")
                    {
                        rtObj.gameObject.SetActive(true);
                        yield return null;
                        CaptureCameraWithUI(System.IO.Path.Combine(uiDir, "ui_arena_pause.png"));
                        rtObj.gameObject.SetActive(false);
                        break;
                    }
                }

                // 4. Victory / Finish Round Screen (set WinnerText and wait for open animation to settle)
                var rmType = GetGameType("RoundManager");
                var rm = UnityEngine.Object.FindObjectOfType(rmType, true) as Component;
                if (rm != null)
                {
                    GameObject winUi = rmType.GetField("WinnerUI", AllFlags)?.GetValue(rm) as GameObject;
                    object winTxt = rmType.GetField("WinnerText", AllFlags)?.GetValue(rm);
                    winTxt?.GetType().GetProperty("text", AllFlags)?.SetValue(winTxt, "PLAYER 1 WINS!");
                    if (winUi != null)
                    {
                        winUi.SetActive(true);
                        yield return new WaitForSecondsRealtime(0.85f);
                        CaptureCameraWithUI(System.IO.Path.Combine(uiDir, "ui_arena_finish.png"));
                    }
                }

                // 5. Arena in Crown Rush Mode (shows 3D Golden Crown + Championship Scoreboard HUD + Victory Competitive Rank Card!)
                var rankStoreType = GetGameType("MotorBrawl.Core.CompetitiveRankStore");
                object rankStore = rankStoreType?.GetProperty("Shared", AllFlags)?.GetValue(null);
                object rankData = rankStore?.GetType().GetProperty("Data", AllFlags)?.GetValue(rankStore);
                int prevRating = rankData != null ? (int)rankData.GetType().GetField("rating", AllFlags).GetValue(rankData) : 1000;
                int prevPeak = rankData != null ? (int)rankData.GetType().GetField("peakRating", AllFlags).GetValue(rankData) : 1000;
                int prevStreak = rankData != null ? (int)rankData.GetType().GetField("winStreak", AllFlags).GetValue(rankData) : 0;
                int prevBestStreak = rankData != null ? (int)rankData.GetType().GetField("bestWinStreak", AllFlags).GetValue(rankData) : 0;
                int prevMatches = rankData != null ? (int)rankData.GetType().GetField("crownRushMatches", AllFlags).GetValue(rankData) : 0;
                int prevWins = rankData != null ? (int)rankData.GetType().GetField("crownRushWins", AllFlags).GetValue(rankData) : 0;
                int prevSteals = rankData != null ? (int)rankData.GetType().GetField("totalCrownSteals", AllFlags).GetValue(rankData) : 0;
                int prevKos = rankData != null ? (int)rankData.GetType().GetField("totalKoBounties", AllFlags).GetValue(rankData) : 0;
                int prevBestScore = rankData != null ? (int)rankData.GetType().GetField("bestScore", AllFlags).GetValue(rankData) : 0;

                Time.timeScale = 1f;
                gmcType.GetProperty("CurrentMode", AllFlags)?.SetValue(null, Enum.Parse(matchModeType, "CrownRush"));
                gmcType.GetProperty("CrownRushTargetScore", AllFlags)?.SetValue(null, 250);
                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();
                var tut2 = UnityEngine.Object.FindObjectOfType(tutType, true) as Component;
                if (tut2 != null) tutType.GetMethod("DismissNow", AllFlags)?.Invoke(tut2, null);
                var crType = GetGameType("MotorBrawl.CrownRush.CrownRushManager");
                var cr = UnityEngine.Object.FindObjectOfType(crType, true) as Component;
                if (cr != null)
                {
                    crType.GetMethod("StartCrownRushNow", AllFlags)?.Invoke(cr, null);
                    object crEngine = crType.GetProperty("Engine", AllFlags)?.GetValue(cr);
                    if (crEngine != null)
                    {
                        var engT = crEngine.GetType();
                        engT.GetMethod("PickupLooseCrown", AllFlags)?.Invoke(crEngine, new object[] { 0 });
                        engT.GetMethod("Tick", AllFlags)?.Invoke(crEngine, new object[] { 6.0f }); // P1=24 pts
                        crType.GetMethod("NotifyPlayerCollision", AllFlags)?.Invoke(cr, new object[] { 0, 1 }); // P2 steals +8
                        engT.GetMethod("Tick", AllFlags)?.Invoke(crEngine, new object[] { 3.5f }); // P2=22 pts
                        crType.GetMethod("NotifyPlayerCollision", AllFlags)?.Invoke(cr, new object[] { 1, 0 }); // P1 steals back!
                    }
                }
                yield return new WaitForSeconds(0.25f);
                foreach (var img in UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.Image>(false))
                {
                    string n = img.gameObject.name.ToLowerInvariant();
                    if (n.Contains("fade") || n.Contains("blackbg"))
                        img.gameObject.SetActive(false);
                }
                yield return null;
                CaptureCameraWithUI(System.IO.Path.Combine(uiDir, "ui_arena_crownrush.png"));
                CaptureCameraWithUI(System.IO.Path.Combine(uiDir, "ui_arena_crownrush.png"));

                if (cr != null)
                {
                    object crEngine = crType.GetProperty("Engine", AllFlags)?.GetValue(cr);
                    crEngine?.GetType().GetMethod("Tick", AllFlags)?.Invoke(crEngine, new object[] { 60.0f }); // P1 wins (250+)!
                    yield return new WaitForSecondsRealtime(0.85f);
                    CaptureCameraWithUI(System.IO.Path.Combine(uiDir, "ui_arena_crownrush_victory.png"));
                }

                Time.timeScale = 1f;
                if (rankData != null)
                {
                    rankData.GetType().GetField("rating", AllFlags).SetValue(rankData, prevRating);
                    rankData.GetType().GetField("peakRating", AllFlags).SetValue(rankData, prevPeak);
                    rankData.GetType().GetField("winStreak", AllFlags).SetValue(rankData, prevStreak);
                    rankData.GetType().GetField("bestWinStreak", AllFlags).SetValue(rankData, prevBestStreak);
                    rankData.GetType().GetField("crownRushMatches", AllFlags).SetValue(rankData, prevMatches);
                    rankData.GetType().GetField("crownRushWins", AllFlags).SetValue(rankData, prevWins);
                    rankData.GetType().GetField("totalCrownSteals", AllFlags).SetValue(rankData, prevSteals);
                    rankData.GetType().GetField("totalKoBounties", AllFlags).SetValue(rankData, prevKos);
                    rankData.GetType().GetField("bestScore", AllFlags).SetValue(rankData, prevBestScore);
                    rankStore?.GetType().GetMethod("Save", AllFlags)?.Invoke(rankStore, null);
                }

                // Restore Deathmatch default
                gmcType.GetProperty("CurrentMode", AllFlags)?.SetValue(null, Enum.Parse(matchModeType, "Deathmatch"));
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator LobbyAudio_PlaysMusicAndSfx_AfterSceneTransitions()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                var audioType = GetGameType("AudioManager");
                Assert.IsNotNull(audioType, "AudioManager type must exist.");

                // 1. Start in Menu (claims AudioManager.Instance)
                SceneManager.LoadScene("Menu");
                yield return null;
                yield return null;

                var menuAudio = audioType.GetProperty("Instance", AllFlags).GetValue(null) as Component;
                Assert.IsNotNull(menuAudio, "AudioManager.Instance must be valid in Menu.");

                // 2. Transition Menu -> Current Building Scene (Game Lobby) - previously broke AudioManager.Instance!
                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                var lobbyAudio = audioType.GetProperty("Instance", AllFlags).GetValue(null) as Component;
                Assert.IsNotNull(lobbyAudio, "AudioManager.Instance must NOT be null/destroyed after Menu -> Lobby transition.");
                Assert.AreEqual("Current Building Scene", lobbyAudio.gameObject.scene.name,
                    "AudioManager.Instance must belong to the active Lobby scene.");

                AudioSource ostSrc = (AudioSource)audioType.GetField("OST_AudioSource", AllFlags).GetValue(lobbyAudio);
                AudioSource sfxSrc = (AudioSource)audioType.GetField("SFX_AudioSource", AllFlags).GetValue(lobbyAudio);
                Assert.IsNotNull(ostSrc, "Lobby OST_AudioSource must be bound.");
                Assert.IsNotNull(sfxSrc, "Lobby SFX_AudioSource must be bound.");
                Assert.IsNotNull(ostSrc.clip, "Lobby OST clip (MenuMusic_OST) must be loaded and assigned.");
                Assert.IsTrue(ostSrc.enabled && !ostSrc.mute && ostSrc.loop, "Lobby OST_AudioSource must be enabled, unmuted, and looping.");
                Assert.AreEqual(0f, ostSrc.spatialBlend, 0.01f, "Lobby OST must be 2D (spatialBlend=0).");
                Assert.IsTrue(ostSrc.isPlaying, "Lobby OST music must actively be playing.");
                Assert.IsTrue(sfxSrc.enabled && !sfxSrc.mute, "Lobby SFX_AudioSource must be enabled and unmuted.");
                Assert.AreEqual(0f, sfxSrc.spatialBlend, 0.01f, "Lobby SFX must be 2D (spatialBlend=0).");

                // Verify Main Camera ParsecStreamFull & dummy clip-less AudioSource do not hijack AudioListener when not hosting Parsec
                if (Camera.main != null && PlayerPrefs.GetString("RoomCreated", "false") != "true")
                {
                    var parsecType = GetGameType("ParsecStreamFull");
                    if (parsecType != null)
                    {
                        var parsecComp = Camera.main.GetComponent(parsecType) as Behaviour;
                        if (parsecComp != null)
                            Assert.IsFalse(parsecComp.enabled, "ParsecStreamFull must stay disabled when not hosting Parsec.");
                    }
                    AudioSource camSrc = Camera.main.GetComponent<AudioSource>();
                    if (camSrc != null && camSrc.clip == null)
                        Assert.IsFalse(camSrc.enabled, "Unused clip-less AudioSource on Lobby Main Camera should be disabled.");
                }

                // Playing a Lobby SFX must succeed cleanly with zero exceptions
                audioType.GetMethod("Play_SFX", new[] { typeof(string), typeof(float) })
                    .Invoke(lobbyAudio, new object[] { "Click_SFX", -1.0f });

                // 3. Transition Lobby -> Arena -> Lobby and verify Lobby music/SFX STILL play!
                var pmType = GetGameType("PlayersManager");
                var pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                if (pm != null) pmType.GetField("numOfPlayers", AllFlags).SetValue(pm, 4);

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;

                var arenaAudio = audioType.GetProperty("Instance", AllFlags).GetValue(null) as Component;
                Assert.IsNotNull(arenaAudio, "AudioManager.Instance must be valid in Arena.");
                Assert.AreEqual("ProceduralMapSceneTest", arenaAudio.gameObject.scene.name,
                    "AudioManager.Instance must belong to the active Arena scene.");
                audioType.GetMethod("Play_OST", AllFlags).Invoke(arenaAudio, new object[] { "InGameMusic_OST" });
                AudioSource arenaOst = (AudioSource)audioType.GetField("OST_AudioSource", AllFlags).GetValue(arenaAudio);
                Assert.IsNotNull(arenaOst?.clip, "Arena OST clip (InGameMusic_OST) must load cleanly.");
                Assert.IsTrue(arenaOst.isPlaying, "Arena OST music must play cleanly.");

                // Return to Lobby
                if (pm != null) UnityEngine.Object.Destroy(pm.gameObject);
                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                var lobbyAudio2 = audioType.GetProperty("Instance", AllFlags).GetValue(null) as Component;
                Assert.IsNotNull(lobbyAudio2, "AudioManager.Instance must remain valid after Arena -> Lobby transition.");
                AudioSource lobbyOst2 = (AudioSource)audioType.GetField("OST_AudioSource", AllFlags).GetValue(lobbyAudio2);
                Assert.IsNotNull(lobbyOst2?.clip, "Lobby OST clip must reload after returning from Arena.");
                Assert.IsTrue(lobbyOst2.isPlaying, "Lobby OST must be playing after returning from Arena.");
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator MapWarningSign_SpawnsStylizedCartoonBadgeWithGlowRingAndLabelPill()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                var pmType = GetGameType("PlayersManager");
                var pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                if (pm != null) pmType.GetField("numOfPlayers", AllFlags).SetValue(pm, 4);

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;

                var tutType = GetGameType("TutorialWindow");
                var tut = UnityEngine.Object.FindObjectOfType(tutType, true) as Component;
                if (tut != null) tutType.GetMethod("DismissNow", AllFlags).Invoke(tut, null);

                GameObject hud = GameObject.Find("HUD");
                Assert.IsNotNull(hud);
                Transform mapWarnT = hud.transform.Find("MapEventWarning");
                Assert.IsNotNull(mapWarnT, "HUD/MapEventWarning must exist.");

                var warnObsType = GetGameType("MapWarningObstacle");
                Component warnObs = mapWarnT.GetComponent(warnObsType);
                Assert.IsNotNull(warnObs);

                int beforeCount = mapWarnT.childCount;
                warnObsType.GetMethod("InstantiateWarning", new[] { typeof(Vector3), typeof(float), typeof(string), typeof(Color) })
                    .Invoke(warnObs, new object[] { new Vector3(0f, 480f, 0f), 1.5f, "BARREL!", new Color(1f, 0.34f, 0.16f, 1f) });
                yield return null;
                yield return null;

                Assert.Greater(mapWarnT.childCount, beforeCount, "Warning sign instance should be spawned under MapEventWarning.");
                Transform spawned = mapWarnT.GetChild(mapWarnT.childCount - 1);

                RectTransform rt = spawned.GetComponent<RectTransform>();
                Assert.LessOrEqual(rt.localPosition.y, 435.01f, "Warning sign Y should be clamped safely inside viewport.");

                Transform ring = spawned.Find("WarningPulseRing");
                Transform glow = spawned.Find("WarningGlowHalo");
                Transform icon = spawned.Find("WarningTriangleIcon");
                Transform pill = spawned.Find("WarningLabelPill");

                Assert.IsNotNull(ring, "Stylized warning must include expanding pulse ring.");
                Assert.IsNotNull(glow, "Stylized warning must include radial glow halo.");
                Assert.IsNotNull(icon, "Stylized warning must include foreground cartoon triangle icon.");
                Assert.IsNotNull(pill, "Stylized warning must include comic label pill.");

                // Verify back-to-front sibling layering: Ring < Glow < TriangleIcon < LabelPill
                Assert.Less(ring.GetSiblingIndex(), icon.GetSiblingIndex(), "Pulse ring must render behind triangle icon.");
                Assert.Less(glow.GetSiblingIndex(), icon.GetSiblingIndex(), "Glow halo must render behind triangle icon.");
                Assert.Greater(pill.GetSiblingIndex(), icon.GetSiblingIndex(), "Label pill must render cleanly on top.");

                var iconImg = icon.GetComponent<UnityEngine.UI.Image>();
                Assert.IsNotNull(iconImg?.sprite, "Redesigned warningSign.png sprite must be assigned.");
                Assert.AreEqual(512, iconImg.sprite.texture.width, "Redesigned warningSign.png should be crisp 512x512.");

                var anim = spawned.GetComponent<Animator>();
                if (anim != null)
                    Assert.IsFalse(anim.enabled, "Legacy stiff Animator should be disabled in favor of procedural spring animation.");
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F049_RoadWarning_TracksAccurateHorizontalScreenPosition_ShowsOnlyOffScreenClose_AndHidesInView()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                MotorBrawl.Core.GameModeConfig.ResetToDefaults();
                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;
                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();

                var tutType = GetGameType("TutorialWindow");
                var tut = UnityEngine.Object.FindObjectOfType(tutType, true) as Component;
                if (tut != null) tutType.GetMethod("DismissNow", AllFlags).Invoke(tut, null);
                yield return null;

                GameObject hud = GameObject.Find("HUD");
                Assert.IsNotNull(hud);
                Transform mapWarnT = hud.transform.Find("MapEventWarning");
                Assert.IsNotNull(mapWarnT);

                var warnObsType = GetGameType("MapWarningObstacle");
                Component warnObs = mapWarnT.GetComponent(warnObsType);
                Assert.IsNotNull(warnObs);

                // Clear any existing scene-tile tracked obstacles & badges so our test isolates only our controlled obstacle
                warnObsType.GetMethod("ClearAllTrackedWarnings", AllFlags).Invoke(warnObs, null);
                for (int i = mapWarnT.childCount - 1; i >= 0; i--)
                    UnityEngine.Object.Destroy(mapWarnT.GetChild(i).gameObject);
                yield return null;

                GameObject targetObj = GameObject.FindGameObjectWithTag("CameraObjective");
                Assert.IsNotNull(targetObj);
                Camera cam = Camera.main;
                Assert.IsNotNull(cam);

                // Disable road scrolling during this deterministic camera projection test
                var camNav = targetObj.GetComponent(GetGameType("CameraNavFollowScript")) as Behaviour;
                if (camNav != null) camNav.enabled = false;

                Vector3 fwd = targetObj.transform.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
                fwd.Normalize();
                Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

                // 1. Spawn obstacle 85m ahead (far off-screen) -> must NOT spawn warning yet!
                GameObject dummyObs = new GameObject("F049_TestObstacle");
                dummyObs.transform.position = targetObj.transform.position + fwd * 85f + right * 4f;
                warnObsType.GetMethod("RegisterTrackedObstacle", AllFlags)
                    .Invoke(warnObs, new object[] { dummyObs.transform, "HOLE!", Color.magenta });
                yield return null;
                yield return null;

                Assert.AreEqual(0, mapWarnT.childCount, "Far-away obstacle (85m) must not show a premature warning.");

                // 2. Move obstacle close ahead (26m) on the RIGHT lane (just past top edge of view) -> warning appears at accurate +X!
                dummyObs.transform.position = targetObj.transform.position + fwd * 26f + right * 4.5f;
                yield return null;
                yield return null;

                Assert.AreEqual(1, mapWarnT.childCount, "Close off-screen obstacle ahead must show a warning badge.");
                RectTransform badgeRt = mapWarnT.GetChild(0).GetComponent<RectTransform>();
                Canvas rootCanvas = mapWarnT.GetComponentInParent<Canvas>().rootCanvas;
                Vector2 canvasSize = rootCanvas.GetComponent<RectTransform>().rect.size;
                if (canvasSize.x < 100f) canvasSize = new Vector2(1920f, 1080f);

                Vector3 vpRight = cam.WorldToViewportPoint(dummyObs.transform.position);
                float expectedRightX = (vpRight.x - 0.5f) * canvasSize.x;
                Assert.Greater(badgeRt.localPosition.x, 40f, "Right-lane obstacle warning must sit on the right half of screen.");
                Assert.AreEqual(expectedRightX, badgeRt.localPosition.x, 4.0f,
                    $"Right-lane warning X ({badgeRt.localPosition.x:F1}) must match projected viewport X ({expectedRightX:F1}).");

                // 3. Move same obstacle to the LEFT lane -> warning glides horizontally to exact negative X!
                dummyObs.transform.position = targetObj.transform.position + fwd * 26f - right * 4.5f;
                yield return null;
                yield return null;

                Vector3 vpLeft = cam.WorldToViewportPoint(dummyObs.transform.position);
                float expectedLeftX = (vpLeft.x - 0.5f) * canvasSize.x;
                Assert.Less(badgeRt.localPosition.x, -40f, "Left-lane obstacle warning must sit on the left half of screen.");
                Assert.AreEqual(expectedLeftX, badgeRt.localPosition.x, 4.0f,
                    $"Left-lane warning X ({badgeRt.localPosition.x:F1}) must match projected viewport X ({expectedLeftX:F1}).");

                // 4. Move obstacle INSIDE the visible camera viewport -> OUR warning badge must smoothly dismiss & vanish!
                dummyObs.transform.position = targetObj.transform.position + fwd * 2f;
                Vector3 vpInView = cam.WorldToViewportPoint(dummyObs.transform.position);
                yield return new WaitForSecondsRealtime(0.35f);
                yield return null;

                Assert.IsTrue(badgeRt == null,
                    $"Warning sign must disappear once obstacle enters camera view (vpInView={vpInView}, childCount={mapWarnT.childCount}).");

                UnityEngine.Object.Destroy(dummyObs);

                // F-050: Verify a real PuddleObstacleScript (slipping floor) auto-registers a SLIP! warning in Road Mode!
                warnObsType.GetMethod("ClearAllTrackedWarnings", AllFlags).Invoke(warnObs, null);
                yield return null;

                GameObject puddleObj = new GameObject("F050_TestSlippingPuddle");
                puddleObj.transform.position = targetObj.transform.position + fwd * 26f + right * 3.5f;
                puddleObj.AddComponent(GetGameType("PuddleObstacleScript"));
                yield return null;
                yield return null;

                int trackedCount = (int)warnObsType.GetProperty("TrackedObstacleCount", AllFlags).GetValue(warnObs);
                Assert.GreaterOrEqual(trackedCount, 1, "PuddleObstacleScript must auto-register with MapWarningObstacle in Road Mode.");
                Assert.GreaterOrEqual(mapWarnT.childCount, 1, "Approaching off-screen slipping floor puddle must show a SLIP! warning badge.");
                Transform puddleBadge = mapWarnT.GetChild(mapWarnT.childCount - 1);
                var tmpType = GetGameType("TMPro.TextMeshProUGUI");
                Component pillTxt = puddleBadge.GetComponentInChildren(tmpType, true);
                Assert.IsNotNull(pillTxt);
                string badgeLabel = (string)tmpType.GetProperty("text", AllFlags).GetValue(pillTxt);
                Assert.AreEqual("SLIP!", badgeLabel, "Slipping floor warning label should read SLIP!.");

                UnityEngine.Object.Destroy(puddleObj);
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F054_CatalanLocalization_LivesInsideOptionsTab_ZeroFlickerAndBalancedProportions()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                MotorBrawl.Core.LocalizationManager.ResetToEnglishForTests();
                SceneManager.LoadScene("Menu");
                yield return null;
                yield return null;

                // F-056 (1): Language option MUST live strictly inside Options/Settings tab — NOT floating on Main Menu!
                Assert.IsNull(GameObject.Find("LanguageQuickButton"),
                    "F-056: Floating LanguageQuickButton must NOT appear on Main Menu.");
                Assert.IsNull(GameObject.Find("LocalizationMenuCanvas"),
                    "F-056: Floating LocalizationMenuCanvas must NOT exist on Main Menu.");

                var settingsType = GetGameType("SettingsMenuScript");
                var langOptType = GetGameType("SettingsOptionLanguage");
                var tmpType = GetGameType("TMPro.TextMeshProUGUI");
                Component settingsMenu = UnityEngine.Object.FindObjectOfType(settingsType, true) as Component;
                Assert.IsNotNull(settingsMenu, "Menu scene must have SettingsMenuScript.");

                settingsMenu.gameObject.SetActive(true);
                yield return null;

                Component langOpt = settingsMenu.GetComponentInChildren(langOptType, true);
                Assert.IsNotNull(langOpt, "F-056: SettingsOptionLanguage row must live inside Options/Settings tab.");

                Component valTxt = langOptType.GetProperty("ValueText", AllFlags).GetValue(langOpt) as Component;
                Component titleTxt = langOptType.GetProperty("TitleText", AllFlags).GetValue(langOpt) as Component;
                Assert.IsNotNull(valTxt);
                Assert.IsNotNull(titleTxt);
                Assert.AreEqual("ENGLISH", (string)tmpType.GetProperty("text", AllFlags).GetValue(valTxt));

                // Toggle to Catalan through SettingsOptionLanguage + verify same-frame debounce prevents double-toggle!
                langOptType.GetMethod("Interact_Right", AllFlags).Invoke(langOpt, new object[] { true });
                langOptType.GetMethod("Interact_Accept", AllFlags).Invoke(langOpt, new object[] { true }); // must be debounced!
                yield return null;

                Assert.AreEqual(MotorBrawl.Core.GameLanguage.Catalan, MotorBrawl.Core.LocalizationManager.CurrentLanguage,
                    "F-056: Same-frame debounce must prevent double-toggling back to English.");
                Assert.AreEqual("CATALÀ", (string)tmpType.GetProperty("text", AllFlags).GetValue(valTxt));
                Assert.AreEqual("IDIOMA", (string)tmpType.GetProperty("text", AllFlags).GetValue(titleTxt));

                // Verify Main Menu buttons translated + auto-sized for balanced proportions
                GameObject mainBtns = GameObject.Find("MainMenuButtons");
                Assert.IsNotNull(mainBtns);
                bool foundConfig = false;
                foreach (Component t in mainBtns.GetComponentsInChildren(tmpType, true))
                {
                    string s = (string)tmpType.GetProperty("text", AllFlags).GetValue(t);
                    bool autoSize = (bool)tmpType.GetProperty("enableAutoSizing", AllFlags).GetValue(t);
                    Assert.IsTrue(autoSize, "F-056: Main Menu buttons must enable bounded auto-sizing for language proportions.");
                    if (s == "CONFIGURACIÓ") foundConfig = true;
                }
                Assert.IsTrue(foundConfig, "Main Menu Settings button must translate to 'CONFIGURACIÓ'.");

                // Open Mode Select modal & verify Catalan translations stay rock-solid with zero oscillation across 10 frames!
                settingsMenu.gameObject.SetActive(false);
                var modeUiType = GetGameType("MotorBrawl.HotPotato.MainMenuModeSelectorUI");
                var modeUi = UnityEngine.Object.FindObjectOfType(modeUiType, true) as Component;
                Assert.IsNotNull(modeUi);
                modeUiType.GetMethod("OpenModeMenu", AllFlags).Invoke(modeUi, new object[] { null, null });
                yield return null;

                GameObject raceCard = GameObject.Find("ModeCard_RaceMode");
                Assert.IsNotNull(raceCard);
                for (int f = 0; f < 10; f++)
                {
                    yield return null;
                    bool foundCatalanRaceTitle = false;
                    foreach (Component t in raceCard.GetComponentsInChildren(tmpType, true))
                    {
                        string s = (string)tmpType.GetProperty("text", AllFlags).GetValue(t);
                        if (s == "MODE CURSA") foundCatalanRaceTitle = true;
                    }
                    Assert.IsTrue(foundCatalanRaceTitle, $"F-056: Frame {f}: Race Mode card must stay 'MODE CURSA' with zero flicker.");
                }

                // F-056 (2): Verify Lobby dynamic Update()-driven labels (HatPickerLobbyUI) NEVER flicker back to English!
                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                GameObject hatTagObj = GameObject.Find("HatPicker_P1");
                Assert.IsNotNull(hatTagObj);
                for (int f = 0; f < 12; f++)
                {
                    yield return null;
                    bool foundEnglishHatTag = false;
                    bool foundCatalanHatTag = false;
                    foreach (Component t in hatTagObj.GetComponentsInChildren(tmpType, true))
                    {
                        string s = (string)tmpType.GetProperty("text", AllFlags).GetValue(t);
                        if (s == "HAT (UP/DN)" || s == "HAT  < >") foundEnglishHatTag = true;
                        if (s == "BARRET (A/B)" || s == "BARRET < >") foundCatalanHatTag = true;
                    }
                    Assert.IsFalse(foundEnglishHatTag, $"F-056: Frame {f}: Lobby Hat tag flickered back to English!");
                    Assert.IsTrue(foundCatalanHatTag, $"F-056: Frame {f}: Lobby Hat tag must remain Catalan ('BARRET (A/B)').");
                }

                // Toggle back to English -> exact lossless restoration
                MotorBrawl.Core.LocalizationManager.SetLanguage(MotorBrawl.Core.GameLanguage.English, savePreference: false);
                yield return null;
                bool restoredEnglish = false;
                foreach (Component t in hatTagObj.GetComponentsInChildren(tmpType, true))
                {
                    string s = (string)tmpType.GetProperty("text", AllFlags).GetValue(t);
                    if (s == "HAT (UP/DN)" || s == "HAT  < >") restoredEnglish = true;
                }
                Assert.IsTrue(restoredEnglish, "Toggling back to English must cleanly restore 'HAT (UP/DN)'.");

                // F-061: Verify Arena TutorialWindow swaps its raster sign between Tutorial.png (EN) and Tutorial_ca.png (CA)!
                MotorBrawl.Core.LocalizationManager.SetLanguage(MotorBrawl.Core.GameLanguage.Catalan, savePreference: false);
                var pmTypeF61 = GetGameType("PlayersManager");
                var pmF61 = UnityEngine.Object.FindObjectOfType(pmTypeF61, true) as Component;
                if (pmF61 != null) pmTypeF61.GetField("numOfPlayers", AllFlags).SetValue(pmF61, 2);
                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;

                var tutTypeF61 = GetGameType("TutorialWindow");
                var tutF61 = UnityEngine.Object.FindObjectOfType(tutTypeF61, true) as Component;
                Assert.IsNotNull(tutF61, "F-061: TutorialWindow must exist in Arena.");
                var tutImgF61 = tutF61.GetComponent<UnityEngine.UI.Image>();
                Assert.IsNotNull(tutImgF61?.sprite, "F-061: TutorialWindow Image sprite must be assigned.");
                Assert.AreEqual("Tutorial_ca", tutImgF61.sprite.name,
                    "F-061: Tutorial sign must switch to Catalan Tutorial_ca sprite when Catalan is active.");

                MotorBrawl.Core.LocalizationManager.SetLanguage(MotorBrawl.Core.GameLanguage.English, savePreference: false);
                yield return null;
                Assert.AreEqual("Tutorial", tutImgF61.sprite.name,
                    "F-061: Tutorial sign must restore English Tutorial sprite when switched back to English.");
            }
            finally
            {
                MotorBrawl.Core.LocalizationManager.ResetToEnglishForTests();
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator VisualCoherenceAndProportions_EnforcesAspectRatiosUniformScalesAndCohesiveIcons()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                // 1. Verify regenerated MotorBrawl cohesive UI sprite assets load crisply at expected dimensions
                Sprite shockIcon = Resources.Load<Sprite>("Sprites/UIImages/Shockwave_Icon");
                Sprite gravIcon = Resources.Load<Sprite>("Sprites/UIImages/GravityChaos_Icon");
                Sprite exitIcon = Resources.Load<Sprite>("Sprites/UIImages/HUD/exitButton");
                Sprite tutSprite = Resources.Load<Sprite>("Sprites/UIImages/HUD/Tutorial");
                Sprite tutSpriteCa = Resources.Load<Sprite>("Sprites/UIImages/HUD/Tutorial_ca");

                Assert.IsNotNull(shockIcon, "Shockwave_Icon must load as a crisp Sprite asset.");
                Assert.IsNotNull(gravIcon, "GravityChaos_Icon must load as a crisp Sprite asset.");
                Assert.IsNotNull(exitIcon, "exitButton must load as a crisp Sprite asset.");
                Assert.IsNotNull(tutSprite, "Tutorial card must load as a crisp Sprite asset.");
                Assert.IsNotNull(tutSpriteCa, "F-061: Catalan Tutorial_ca card must load as a crisp Sprite asset.");
                Assert.AreEqual(512, shockIcon.texture.width, "Shockwave_Icon should be 512x512.");
                Assert.AreEqual(512, gravIcon.texture.width, "GravityChaos_Icon should be 512x512.");
                Assert.AreEqual(512, exitIcon.texture.width, "exitButton should be 512x512.");
                Assert.AreEqual(1920, tutSprite.texture.width, "Redesigned Tutorial card should be 1920x1080.");
                Assert.AreEqual(1080, tutSprite.texture.height, "Redesigned Tutorial card should be 1920x1080.");
                Assert.AreEqual(1920, tutSpriteCa.texture.width, "F-061: Catalan Tutorial_ca card should be 1920x1080.");
                Assert.AreEqual(1080, tutSpriteCa.texture.height, "F-061: Catalan Tutorial_ca card should be 1920x1080.");

                // 2. Main Menu: true proportions on title logo & Menu_Button.png buttons + balanced CanvasScaler
                SceneManager.LoadScene("Menu");
                yield return null;
                yield return null;

                foreach (var scaler in UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.CanvasScaler>(false))
                    Assert.AreEqual(0.5f, scaler.matchWidthOrHeight, 0.01f, $"CanvasScaler on {scaler.gameObject.name} should match width/height at 0.5.");

                GameObject titleObj = GameObject.Find("gameTitle BgImage");
                Assert.IsNotNull(titleObj);
                Assert.IsTrue(titleObj.GetComponent<UnityEngine.UI.Image>().preserveAspect, "Title logo must preserve native aspect ratio.");
                Assert.AreEqual(titleObj.transform.localScale.x, titleObj.transform.localScale.y, 0.01f, "Title logo must have uniform scale.");

                GameObject mainBtns = GameObject.Find("MainMenuButtons");
                Assert.IsNotNull(mainBtns);
                for (int i = 0; i < mainBtns.transform.childCount; i++)
                {
                    Transform bt = mainBtns.transform.GetChild(i);
                    var bImg = bt.GetComponent<UnityEngine.UI.Image>();
                    Assert.IsNotNull(bImg.sprite, $"F-092: Main menu button {bt.name} must have CartoonUITheme pill sprite.");
                    Assert.IsNotNull(bt.Find("MB_ComicBorder"), $"F-092: Main menu button {bt.name} must have MB_ComicBorder.");
                    Assert.AreEqual(bt.localScale.x, bt.localScale.y, 0.01f, $"Main menu button {bt.name} must have uniform scale.");
                }

                // F-064: Verify updated Credits panel lists all 5 team members & exact roles
                var tmpCreditsType = GetGameType("TMPro.TextMeshProUGUI");
                string creditsBody = null;
                foreach (var t in UnityEngine.Object.FindObjectsOfType(tmpCreditsType, true))
                {
                    Component tc = t as Component;
                    if (tc != null && tc.gameObject.name == "CreditsText")
                    {
                        creditsBody = (string)tmpCreditsType.GetProperty("text", AllFlags).GetValue(tc);
                        break;
                    }
                }
                Assert.IsNotNull(creditsBody, "F-064: CreditsText must exist in Menu scene.");
                Assert.IsTrue(creditsBody.Contains("Xavier Flores") && creditsBody.Contains("(Developer, Designer)"), "F-064: Credits must list Xavier Flores (Developer, Designer).");
                Assert.IsTrue(creditsBody.Contains("Elisabeth Mateu") && creditsBody.Contains("(Developer, Designer)"), "F-064: Credits must list Elisabeth Mateu (Developer, Designer).");
                Assert.IsTrue(creditsBody.Contains("Joel Romero") && creditsBody.Contains("(Developer, Designer)"), "F-064: Credits must list Joel Romero (Developer, Designer).");
                Assert.IsTrue(creditsBody.Contains("Jordi Herrera") && creditsBody.Contains("(Developer)"), "F-064: Credits must list Jordi Herrera (Developer).");
                Assert.IsTrue(creditsBody.Contains("Roger Mir") && creditsBody.Contains("(AI Provider)"), "F-064: Credits must list Roger Mir (AI Provider).");

                // 3. Lobby: uniform Back Button, ChangeColor bars, DoneBttn buttons (zero 2:1 / 3:1 scale distortion!)
                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                GameObject backBtn = GameObject.Find("Back Button");
                Assert.IsNotNull(backBtn);
                Assert.AreEqual(1f, backBtn.transform.localScale.x, 0.02f, "Lobby Back Button scale.x must be normalized to 1.");
                Assert.AreEqual(1f, backBtn.transform.localScale.y, 0.02f, "Lobby Back Button scale.y must be normalized to 1 (no 3.59x stretch).");
                Transform backIcon = backBtn.transform.Find("Icon");
                Assert.IsNotNull(backIcon);
                Assert.IsTrue(backIcon.GetComponent<UnityEngine.UI.Image>().preserveAspect, "Lobby Back Button icon must preserve aspect ratio.");

                var ccType = GetGameType("ChangeColor");
                foreach (Component cc in UnityEngine.Object.FindObjectsOfType(ccType, false))
                {
                    Transform bgT = cc.transform.GetChild(0);
                    Vector3 ls = bgT.lossyScale;
                    float ratio = Mathf.Abs(ls.x) / Mathf.Max(0.0001f, Mathf.Abs(ls.y));
                    Assert.AreEqual(1f, ratio, 0.05f, $"Lobby color bar {cc.name}/Bg must have uniform aspect scale (got {ratio:F2}).");
                }

                var doneType = GetGameType("DoneButtonScript");
                foreach (Component db in UnityEngine.Object.FindObjectsOfType(doneType, false))
                {
                    Vector3 ls = db.transform.lossyScale;
                    float ratio = Mathf.Abs(ls.x) / Mathf.Max(0.0001f, Mathf.Abs(ls.y));
                    Assert.AreEqual(1f, ratio, 0.05f, $"Lobby READY button {db.name} must have uniform aspect scale (got {ratio:F2}).");
                }

                // 4. Arena: PlayersHUD inside right margin + preserveAspect on item/life icons + normalized Victory & Pause UI
                var pmType = GetGameType("PlayersManager");
                var pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                if (pm != null) pmType.GetField("numOfPlayers", AllFlags).SetValue(pm, 4);

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;

                var pHudType = GetGameType("PlayersHUD");
                foreach (Component hud in UnityEngine.Object.FindObjectsOfType(pHudType, true))
                {
                    RectTransform hudRt = hud.GetComponent<RectTransform>();
                    RectTransform bgRt = hud.transform.GetChild(0).GetComponent<RectTransform>();
                    float rightEdge = hudRt.anchoredPosition.x + bgRt.anchoredPosition.x + bgRt.sizeDelta.x * 0.5f;
                    Assert.LessOrEqual(rightEdge, 955f, $"PlayersHUD {hud.name} must fit safely inside 1920px viewport (right edge={rightEdge:F1}).");

                    var modIcon = hud.transform.GetChild(2).GetChild(0).GetComponent<UnityEngine.UI.Image>();
                    Assert.IsTrue(modIcon.preserveAspect, $"PlayersHUD {hud.name} modifier icon must preserve aspect ratio.");

                    Transform healthT = hud.transform.GetChild(1);
                    for (int h = 0; h < healthT.childCount; h++)
                        Assert.IsTrue(healthT.GetChild(h).GetComponent<UnityEngine.UI.Image>().preserveAspect, $"PlayersHUD {hud.name} life icon {h} must preserve aspect ratio.");
                }

                var finishType = GetGameType("FinishRoundMenu");
                Component finishMenu = UnityEngine.Object.FindObjectOfType(finishType, true) as Component;
                Assert.IsNotNull(finishMenu);
                Transform finishBg = finishMenu.transform.GetChild(0);
                Transform nextBtn = finishBg.Find("NextRoundButton");
                Transform exitBtn = finishBg.Find("ExitButton");
                Transform trophy = finishBg.Find("trophy");
                Transform winText = finishBg.Find("WinText");

                Assert.AreEqual(1f, nextBtn.localScale.x, 0.02f, "FinishRound NextRoundButton must be normalized to scale 1.");
                Assert.GreaterOrEqual(nextBtn.GetComponent<RectTransform>().sizeDelta.y, 56f, "FinishRound NextRoundButton height must be >= 56px so borders never crush.");
                Assert.AreEqual(1f, exitBtn.localScale.x, 0.02f, "FinishRound ExitButton must be normalized to scale 1.");
                Assert.IsTrue(trophy.GetComponent<UnityEngine.UI.Image>().preserveAspect, "Victory trophy must preserve aspect ratio.");
                float trophyBottom = trophy.GetComponent<RectTransform>().anchoredPosition.y - trophy.GetComponent<RectTransform>().sizeDelta.y * 0.5f;
                float winTextTop = winText.GetComponent<RectTransform>().anchoredPosition.y + winText.GetComponent<RectTransform>().sizeDelta.y * 0.5f;
                Assert.GreaterOrEqual(trophyBottom, winTextTop - 2f, "Victory trophy must sit cleanly above WinText with zero overlap.");
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F085_To_F094_PolishAudioIconsTagsBoxesRaceAndMenus_AllVerified()
        {
            LogAssert.ignoreFailingMessages = true;
            bool capture = Environment.GetEnvironmentVariable("MB_CAPTURE_F085_F094") == "1";
            string outDir = "/tmp/mb_f085_f094";
            if (capture)
                System.IO.Directory.CreateDirectory(outDir);

            try
            {
                MotorBrawl.Core.LocalizationManager.ResetToEnglishForTests();
                MotorBrawl.Core.GameModeConfig.ResetToDefaults();
                MotorBrawl.Core.CampaignSession.ResetForTests();

                // F-085: Every HatId produces a valid 128x128 procedural Hat Icon Sprite
                var hatIconFactoryType = GetGameType("MotorBrawl.Cosmetics.HatIconFactory");
                Assert.IsNotNull(hatIconFactoryType, "F-085: HatIconFactory must exist.");
                var getIconMi = hatIconFactoryType.GetMethod("GetIcon", AllFlags);
                foreach (MotorBrawl.Core.HatId hid in Enum.GetValues(typeof(MotorBrawl.Core.HatId)))
                {
                    Sprite icon = getIconMi.Invoke(null, new object[] { hid }) as Sprite;
                    Assert.IsNotNull(icon, $"F-085: HatIconFactory must generate sprite for {hid}.");
                    Assert.AreEqual(128, icon.texture.width, $"F-085: Icon width for {hid}.");
                }

                // 1. Main Menu: F-092 redesigned 5 buttons, F-087 ALL-CAPS, F-093 concise Mode Selector, F-085 Campaign Hat Icons, F-086 audio normalization
                SceneManager.LoadScene("Menu");
                yield return null;
                yield return null;

                // Dismiss intro fade/cutscene for crisp inspection
                GameObject introCut = GameObject.Find("MenuCutScene");
                if (introCut != null) introCut.SetActive(false);
                foreach (var img in UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.Image>(false))
                {
                    if (img.gameObject.name.IndexOf("Fade", StringComparison.OrdinalIgnoreCase) >= 0
                        || img.gameObject.name.IndexOf("Black", StringComparison.OrdinalIgnoreCase) >= 0)
                        img.gameObject.SetActive(false);
                }
                yield return null;

                var tmpType = GetGameType("TMPro.TextMeshProUGUI");
                var textProp = tmpType.GetProperty("text", AllFlags);
                var alignProp = tmpType.GetProperty("alignment", AllFlags);

                GameObject mainBtns = GameObject.Find("MainMenuButtons");
                Assert.IsNotNull(mainBtns);
                Assert.GreaterOrEqual(mainBtns.transform.childCount, 5, "F-092: Main menu must have 5 buttons.");
                for (int i = 0; i < mainBtns.transform.childCount; i++)
                {
                    Transform bt = mainBtns.transform.GetChild(i);
                    Assert.IsNotNull(bt.Find("MB_ComicBorder"), $"F-092: {bt.name} must use CartoonUITheme border.");
                    Component lbl = bt.GetComponentInChildren(tmpType, true);
                    Assert.IsNotNull(lbl, $"F-087: {bt.name} must have label.");
                    string txt = (string)textProp.GetValue(lbl);
                    Assert.AreEqual(txt.ToUpperInvariant(), txt, $"F-087: Main menu button {bt.name} must be ALL-CAPS (got '{txt}').");
                }

                // F-086: AudioManager keeps shared SFX_AudioSource.volume at 1.0f across overlapping Play_SFX calls
                var audioMgrType = GetGameType("AudioManager");
                Component audioMgr = UnityEngine.Object.FindObjectOfType(audioMgrType, true) as Component;
                if (audioMgr != null)
                {
                    var playSfxMi = audioMgrType.GetMethod("Play_SFX", new[] { typeof(string), typeof(float) });
                    playSfxMi.Invoke(audioMgr, new object[] { "JumpSpring_SFX", -1f });
                    playSfxMi.Invoke(audioMgr, new object[] { "Click_SFX", 0.9f });
                    AudioSource sharedSfx = audioMgrType.GetField("SFX_AudioSource", AllFlags).GetValue(audioMgr) as AudioSource;
                    Assert.IsNotNull(sharedSfx);
                    Assert.AreEqual(1.0f, sharedSfx.volume, 0.01f, "F-086: Shared SFX_AudioSource.volume must stay normalized at 1.0f.");
                }

                if (capture)
                {
                    yield return null;
                    CaptureCameraWithUI(System.IO.Path.Combine(outDir, "f092_main_menu_en.png"));
                }

                // F-093: Mode Selector concise bold copy & zero math formulas on Crown Rush card
                var modeUiType = GetGameType("MotorBrawl.HotPotato.MainMenuModeSelectorUI");
                Component modeUi = UnityEngine.Object.FindObjectOfType(modeUiType, true) as Component;
                Assert.IsNotNull(modeUi);
                modeUiType.GetMethod("OpenModeMenu", AllFlags).Invoke(modeUi, new object[] { null, null });
                for (int f = 0; f < 22; f++) yield return null;

                GameObject crownCard = GameObject.Find("ModeCard_CrownRush");
                Assert.IsNotNull(crownCard);
                string crownConcat = "";
                foreach (Component tc in crownCard.GetComponentsInChildren(tmpType, true))
                    crownConcat += " " + ((string)textProp.GetValue(tc) ?? "");
                Assert.IsFalse(crownConcat.Contains("+4/s"), "F-093: Crown Rush card must not show '+4/s' formula text.");
                Assert.IsFalse(crownConcat.Contains("(+8)"), "F-093: Crown Rush card must not show '(+8)' formula text.");
                Assert.IsFalse(crownConcat.Contains("(+12)"), "F-093: Crown Rush card must not show '(+12)' formula text.");

                if (capture)
                {
                    CaptureCameraWithUI(System.IO.Path.Combine(outDir, "f093_mode_selector_en.png"));

                    MotorBrawl.Core.LocalizationManager.SetLanguage(MotorBrawl.Core.GameLanguage.Catalan, savePreference: false);
                    yield return null;
                    yield return null;
                    CaptureCameraWithUI(System.IO.Path.Combine(outDir, "f093_mode_selector_ca.png"));
                    MotorBrawl.Core.LocalizationManager.ResetToEnglishForTests();
                    yield return null;
                }

                modeUiType.GetMethod("CloseModeMenu", AllFlags).Invoke(modeUi, null);
                float waitClose = 0f;
                while (waitClose < 0.25f) { waitClose += Time.unscaledDeltaTime; yield return null; }

                // F-085: Campaign Map modal shows RewardHatIcon_Lv1..6 with crisp sprites + F-091 CanvasGroup fade
                var campUiType = GetGameType("MotorBrawl.Campaign.CampaignMenuUI");
                Component campUi = UnityEngine.Object.FindObjectOfType(campUiType, true) as Component;
                Assert.IsNotNull(campUi);
                campUiType.GetMethod("OpenModal", AllFlags).Invoke(campUi, null);
                float waitCamp = 0f;
                while (waitCamp < 0.30f) { waitCamp += Time.unscaledDeltaTime; yield return null; }

                for (int lv = 1; lv <= 6; lv++)
                {
                    GameObject icObj = GameObject.Find($"RewardHatIcon_Lv{lv}");
                    Assert.IsNotNull(icObj, $"F-085: Campaign card level {lv} must have RewardHatIcon_Lv{lv}.");
                    var icImg = icObj.GetComponent<UnityEngine.UI.Image>();
                    Assert.IsNotNull(icImg != null ? icImg.sprite : null, $"F-085: RewardHatIcon_Lv{lv} must have a sprite.");
                }
                GameObject campModal = GameObject.Find("CampaignMapModal");
                Assert.IsNotNull(campModal.GetComponent<CanvasGroup>(), "F-091: CampaignMapModal must have CanvasGroup fade.");

                if (capture)
                {
                    CaptureCameraWithUI(System.IO.Path.Combine(outDir, "f085_campaign_map_icons.png"));
                }

                // 2. Garage Lobby: F-094 thicker centered PLAYER 1..4 boxes + F-085/F-091 fading Unlock Banner & Hats Gallery icons
                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                var ccType = GetGameType("ChangeColor");
                var activePickers = new List<Component>();
                foreach (UnityEngine.Object obj in UnityEngine.Object.FindObjectsOfType(ccType, true))
                {
                    Component cc = obj as Component;
                    if (cc != null && cc.gameObject.activeInHierarchy && cc.transform.childCount > 0)
                        activePickers.Add(cc);
                }
                Assert.GreaterOrEqual(activePickers.Count, 4, "F-094: Lobby must have 4 active ChangeColor selectors.");
                foreach (Component cc in activePickers)
                {
                    RectTransform bgRt = cc.transform.GetChild(0).GetComponent<RectTransform>();
                    Assert.GreaterOrEqual(bgRt.sizeDelta.y, 70f, $"F-094/F-128: {cc.name} bar must be thick (>=70px, got {bgRt.sizeDelta.y:F1}).");
                    Assert.GreaterOrEqual(bgRt.sizeDelta.x, 376f, $"F-094/F-128: {cc.name} bar width must match 384px Hat/Start boxes (got {bgRt.sizeDelta.x:F1}).");
                    Assert.LessOrEqual(bgRt.sizeDelta.x, 392f, $"F-126/F-128: {cc.name} bar width must stay <=392px inside 450px bays (got {bgRt.sizeDelta.x:F1}).");
                }

                var pickerUiType = GetGameType("MotorBrawl.Cosmetics.HatPickerLobbyUI");
                Component pickerUi = UnityEngine.Object.FindObjectOfType(pickerUiType, true) as Component;
                Assert.IsNotNull(pickerUi);
                pickerUiType.GetMethod("ShowUnlockBanner", AllFlags).Invoke(pickerUi, new object[] { new List<MotorBrawl.Core.HatId> { MotorBrawl.Core.HatId.RoyalCrown } });
                float waitBanner = 0f;
                while (waitBanner < 0.42f) { waitBanner += Time.unscaledDeltaTime; yield return null; }

                GameObject bannerObj = GameObject.Find("HatUnlockLobbyBanner");
                Assert.IsNotNull(bannerObj);
                Assert.IsNotNull(bannerObj.GetComponent<CanvasGroup>(), "F-091: HatUnlockLobbyBanner must use CanvasGroup fade.");
                GameObject bannerIcon = GameObject.Find("UnlockBannerHatIcon");
                Assert.IsNotNull(bannerIcon, "F-085: HatUnlockLobbyBanner must display UnlockBannerHatIcon.");
                Assert.IsNotNull(bannerIcon.GetComponent<UnityEngine.UI.Image>().sprite);

                if (capture)
                {
                    CaptureCameraWithUI(System.IO.Path.Combine(outDir, "f094_lobby_selector_banner.png"));
                }

                // Open Hats Gallery -> verify F-085 Hat Icons on cards
                pickerUiType.GetMethod("ToggleGalleryModal", AllFlags).Invoke(pickerUi, null);
                float waitGal = 0f;
                while (waitGal < 0.32f) { waitGal += Time.unscaledDeltaTime; yield return null; }
                GameObject galIcon = GameObject.Find("GalleryHatIcon_RoyalCrown");
                Assert.IsNotNull(galIcon, "F-085: HatsGalleryModal must display GalleryHatIcon_RoyalCrown.");
                Assert.IsNotNull(galIcon.GetComponent<UnityEngine.UI.Image>().sprite);

                if (capture)
                {
                    CaptureCameraWithUI(System.IO.Path.Combine(outDir, "f085_lobby_hats_gallery.png"));
                }
                pickerUiType.GetMethod("ToggleGalleryModal", AllFlags).Invoke(pickerUi, null);
                yield return null;

                // 3. Road Mode: F-088 OverheadPlayerTagHUD MUST NOT spawn in Road Mode!
                var pmType = GetGameType("PlayersManager");
                Component pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                if (pm != null) pmType.GetField("numOfPlayers", AllFlags).SetValue(pm, 4);

                MotorBrawl.Core.GameModeConfig.SelectExplicitMode(MotorBrawl.Core.MatchMode.Deathmatch);
                MotorBrawl.Core.GameModeConfig.CurrentMapType = MotorBrawl.Core.ArenaMapType.Road;
                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;

                var tagHudType = GetGameType("MotorBrawl.Visuals.OverheadPlayerTagHUD");
                Assert.IsNotNull(tagHudType, "F-088: OverheadPlayerTagHUD type must exist.");
                Assert.IsNull(UnityEngine.Object.FindObjectOfType(tagHudType, true),
                    "F-088: OverheadPlayerTagHUD must NOT spawn in Road Mode!");

                // 4. Race Mode: F-088 overhead tags ON, F-089 opaque '?' item boxes, F-090 animated sliding Race HUD pills!
                foreach (var oldPm in GameObject.FindGameObjectsWithTag("PlayersManager"))
                    if (oldPm != null) UnityEngine.Object.Destroy(oldPm);
                yield return null;
                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                if (pm != null) pmType.GetField("numOfPlayers", AllFlags).SetValue(pm, 4);

                MotorBrawl.Core.GameModeConfig.SelectExplicitMode(MotorBrawl.Core.MatchMode.RaceMode);
                MotorBrawl.Core.GameModeConfig.CurrentRaceMapType = MotorBrawl.Core.RaceMapType.CoastalCircuit;
                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;

                // Dismiss Tutorial so HUD, cars, overhead tags & item boxes are fully active
                var tutType = GetGameType("TutorialWindow");
                Component tut = UnityEngine.Object.FindObjectOfType(tutType, true) as Component;
                if (tut != null) tutType.GetMethod("DismissNow", AllFlags).Invoke(tut, null);
                Time.timeScale = 1f;
                for (int f = 0; f < 16; f++) yield return null;

                Component tagHud = UnityEngine.Object.FindObjectOfType(tagHudType, true) as Component;
                Assert.IsNotNull(tagHud, "F-088: OverheadPlayerTagHUD MUST spawn in Race Mode!");
                int visibleTags = (int)tagHudType.GetProperty("VisibleTagCount", AllFlags).GetValue(tagHud);
                Assert.GreaterOrEqual(visibleTags, 1, "F-088: Overhead P1..P4 tags must be visible above active cars in Race Mode!");

                // F-089: Spawn/inspect a BoxModifierScript and verify 100% opaque CarToonOutline + '?' texture!
                var boxType = GetGameType("BoxModifierScript");
                Component boxComp = UnityEngine.Object.FindObjectOfType(boxType, false) as Component;
                Assert.IsNotNull(boxComp, "F-089: At least one item box must be spawned on the Race circuit.");
                MeshRenderer boxMr = boxComp.GetComponentInChildren<MeshRenderer>(false);
                Assert.IsNotNull(boxMr);
                Assert.AreEqual("MotorBrawl/URP/CarToonOutline", boxMr.sharedMaterial.shader.name,
                    "F-089: Item box must use opaque CarToonOutline shader.");
                float boxAlpha = boxMr.sharedMaterial.HasProperty("_BaseColor")
                    ? boxMr.sharedMaterial.GetColor("_BaseColor").a
                    : boxMr.sharedMaterial.color.a;
                Assert.AreEqual(1.0f, boxAlpha, 0.01f,
                    "F-089: Item box material must be 100% opaque (alpha = 1).");
                Texture boxTex = boxMr.sharedMaterial.HasProperty("_BaseMap")
                    ? boxMr.sharedMaterial.GetTexture("_BaseMap")
                    : boxMr.sharedMaterial.mainTexture;
                Assert.IsNotNull(boxTex,
                    "F-089: Item box material must bind the '?' procedural texture.");

                // F-090 / F-135: RaceCircuitManager has persistent slot pills (_slotPillRects) with slow SmoothDamp glide
                var raceMgrType = GetGameType("MotorBrawl.Race.RaceCircuitManager");
                Component raceMgr = UnityEngine.Object.FindObjectOfType(raceMgrType, true) as Component;
                Assert.IsNotNull(raceMgr);
                var slotPills = raceMgrType.GetField("_slotPillRects", AllFlags).GetValue(raceMgr) as RectTransform[];
                Assert.IsNotNull(slotPills, "F-090: RaceCircuitManager must maintain per-player sliding pills.");
                Assert.AreEqual(4, slotPills.Length);
                float smoothTime = (float)raceMgrType.GetField("StandingSlideSmoothTime", AllFlags).GetValue(null);
                Assert.GreaterOrEqual(smoothTime, 0.35f, $"F-135: Race standings slide smoothTime must be slow & graceful (>=0.35s, got {smoothTime:F2}s).");

                if (capture)
                {
                    CaptureCameraWithUI(System.IO.Path.Combine(outDir, "f088_f089_f090_race_mode.png"));
                }

                // 5. Derby Arena: F-088 overhead tags ON + F-089 opaque '?' item boxes
                foreach (var oldPm in GameObject.FindGameObjectsWithTag("PlayersManager"))
                    if (oldPm != null) UnityEngine.Object.Destroy(oldPm);
                yield return null;
                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                if (pm != null) pmType.GetField("numOfPlayers", AllFlags).SetValue(pm, 4);

                MotorBrawl.Core.GameModeConfig.SelectExplicitMode(MotorBrawl.Core.MatchMode.Deathmatch);
                MotorBrawl.Core.GameModeConfig.CurrentMapType = MotorBrawl.Core.ArenaMapType.DerbyArena;
                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;

                tut = UnityEngine.Object.FindObjectOfType(tutType, true) as Component;
                if (tut != null) tutType.GetMethod("DismissNow", AllFlags).Invoke(tut, null);
                Time.timeScale = 1f;
                for (int f = 0; f < 16; f++) yield return null;

                Component derbyTagHud = UnityEngine.Object.FindObjectOfType(tagHudType, true) as Component;
                Assert.IsNotNull(derbyTagHud, "F-088: OverheadPlayerTagHUD MUST spawn in Derby Arena!");
                Assert.GreaterOrEqual((int)tagHudType.GetProperty("VisibleTagCount", AllFlags).GetValue(derbyTagHud), 1);

                if (capture)
                {
                    CaptureCameraWithUI(System.IO.Path.Combine(outDir, "f088_f089_derby_arena.png"));
                }
            }
            finally
            {
                MotorBrawl.Core.LocalizationManager.ResetToEnglishForTests();
                MotorBrawl.Core.GameModeConfig.ResetToDefaults();
                MotorBrawl.Core.CampaignSession.ResetForTests();
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F103_PixelatedShaderStyle_KeepsOriginalModelsAndAppliesRetroPixelShadersAndCrt()
        {
            LogAssert.ignoreFailingMessages = true;
            bool capture = Environment.GetEnvironmentVariable("MB_CAPTURE_F103") == "1"
                || System.IO.File.Exists("/tmp/mb_capture_f103.flag");
            string outDir = "/tmp/mb_f103";
            if (capture) System.IO.Directory.CreateDirectory(outDir);

            try
            {
                MotorBrawl.Core.LocalizationManager.ResetToEnglishForTests();
                MotorBrawl.Core.GameModeConfig.ResetToDefaults();
                MotorBrawl.Core.CampaignSession.ResetForTests();

                var crtType = GetGameType("MotorBrawl.Visuals.RetroCrtOverlay");
                Assert.IsNotNull(crtType, "F-103: RetroCrtOverlay must exist.");
                Assert.IsNull(GetGameType("MotorBrawl.Visuals.CursedVehicleTransformer"),
                    "F-103: Cursed vehicle models must NOT be ported to features/gemini-2026-12-04.");
                Assert.IsNull(GetGameType("MotorBrawl.Visuals.CursedLandmarkBuilder"),
                    "F-103: Cursed landmarks/houses must NOT be ported to features/gemini-2026-12-04.");

                // 1. Main Menu: original cars, original Mediterranean houses, original UI, pixelated shaders + subtle CRT overlay!
                SceneManager.LoadScene("Menu");
                yield return null;
                yield return null;

                GameObject introCut = GameObject.Find("MenuCutScene");
                if (introCut != null) introCut.SetActive(false);
                foreach (var img in UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.Image>(false))
                {
                    if (img.gameObject.name.IndexOf("Fade", StringComparison.OrdinalIgnoreCase) >= 0
                        || img.gameObject.name.IndexOf("Black", StringComparison.OrdinalIgnoreCase) >= 0)
                        img.gameObject.SetActive(false);
                }
                yield return null;

                Component crt = UnityEngine.Object.FindObjectOfType(crtType, true) as Component;
                Assert.IsNotNull(crt, "F-103: RetroCrtOverlay must attach cleanly.");
                Assert.IsTrue((bool)crtType.GetProperty("IsCrtVisible", AllFlags).GetValue(crt));
                Assert.IsNull(GameObject.Find("MB_CursedVehicleRig"), "F-103: Original Menu cars must remain untouched.");
                // F-104: Verify crusty 64x64 point-filtered ugly PSX textures & 240p retro pass exist
                var psxType = GetGameType("MotorBrawl.Visuals.PsxUglyAssetStyler");
                Assert.IsNotNull(psxType, "F-104: PsxUglyAssetStyler must exist.");
                Texture2D carPsxTex = (Texture2D)psxType.GetMethod("GetCrustyPsxCarTexture", AllFlags).Invoke(null, null);
                Assert.IsNotNull(carPsxTex);
                Assert.AreEqual(FilterMode.Point, carPsxTex.filterMode, "F-104: Crusty PSX car texture must be Point-filtered.");
                // F-105: Verify cursed 1998 PS1 menu/UI style ported from feature/newStyle!
                Assert.IsNotNull(GameObject.Find("MB_BootlegStamp"), "F-105: Cursed bootleg disc stamp must appear on Main Menu.");
                Assert.IsNotNull(GameObject.Find("MB_CursedSticker"), "F-105: Cursed '98 Edition sticker must appear on Main Menu.");
                var themeType = GetGameType("MotorBrawl.Visuals.CartoonUITheme");
                Sprite cardSprite = (Sprite)themeType.GetProperty("CardFillSprite", AllFlags).GetValue(null);
                Assert.IsNotNull(cardSprite);
                Assert.AreEqual(FilterMode.Point, cardSprite.texture.filterMode, "F-105: Cursed menu sprites must be Point-filtered.");
                // F-111: Verify 1998 PS1 retro OST & SFX synthesizer works with non-null clips (including fixed Hit_SFX & Explosion!)
                var synthType = GetGameType("MotorBrawl.Audio.PsxRetroAudioSynthesizer");
                Assert.IsNotNull(synthType, "F-111: PsxRetroAudioSynthesizer must exist.");
                var amType = GetGameType("AudioManager");
                Component am = UnityEngine.Object.FindObjectOfType(amType, true) as Component;
                if (am != null)
                {
                    amType.GetMethod("Play_OST", AllFlags).Invoke(am, new object[] { "MainMenuMusic_OST" });
                    AudioSource ostSrc = amType.GetField("OST_AudioSource", AllFlags).GetValue(am) as AudioSource;
                    Assert.IsNotNull(ostSrc?.clip, "F-111: Main Menu retro OST clip must be non-null.");
                    Assert.IsTrue(ostSrc.clip.name.StartsWith("Psx98_"), "F-111: OST must use remade Psx98 retro soundtrack.");
                    amType.GetMethod("Play_SFX", new[] { typeof(string), typeof(float) }).Invoke(am, new object[] { "ExplodingBarrel_SFX", 0.92f });
                    AudioClip lastSfx = amType.GetProperty("LastPlayedSfxClip", AllFlags).GetValue(am) as AudioClip;
                    Assert.IsNotNull(lastSfx, "F-110/F-111: Bomb explosion SFX must play a non-null audio clip.");
                    Assert.AreEqual("Psx98_Explosion_SFX", lastSfx.name, "F-111: Explosion SFX must use remade Psx98_Explosion_SFX.");

                    // F-129 / F-132: Verify all 3 chaotic frantic stereo PSX CD-DA gameplay OST variants load cleanly (NOT mono MIDI synth!)
                    // and randomize cleanly across matches without repeating back-to-back!
                    Assert.AreEqual(2, ostSrc.clip.channels, "F-132: Main Menu PSX OST must load stereo CD-DA asset (not mono MIDI fallback).");
                    Assert.GreaterOrEqual(ostSrc.clip.frequency, 32000, "F-132: Main Menu PSX OST must be >=32 kHz studio CD-DA audio.");

                    var getVarM = synthType.GetMethod("TryGetGameplayTrackVariant", AllFlags);
                    Assert.IsNotNull(getVarM, "F-129: TryGetGameplayTrackVariant must exist.");
                    var seenVariantNames = new HashSet<string>();
                    for (int v = 0; v < 3; v++)
                    {
                        object[] vArgs = { v, null };
                        bool okV = (bool)getVarM.Invoke(null, vArgs);
                        AudioClip vc = vArgs[1] as AudioClip;
                        Assert.IsTrue(okV && vc != null && vc.samples > 44100, $"F-129: Gameplay OST variant {v} must load cleanly.");
                        Assert.AreEqual(2, vc.channels, $"F-132: Gameplay OST variant {v} must be stereo PSX CD-DA audio.");
                        Assert.GreaterOrEqual(vc.frequency, 32000, $"F-132: Gameplay OST variant {v} must be >=32 kHz studio audio.");
                        seenVariantNames.Add(vc.name);
                    }
                    Assert.AreEqual(3, seenVariantNames.Count, "F-129: All 3 frantic gameplay OST variants must have distinct names.");

                    var tryTrackM = synthType.GetMethod("TryGetRetroTrack", AllFlags);
                    string prevTrackName = null;
                    var randomPicked = new HashSet<string>();
                    for (int pick = 0; pick < 8; pick++)
                    {
                        object[] tArgs = { "InGameMusic_OST", null };
                        bool okT = (bool)tryTrackM.Invoke(null, tArgs);
                        AudioClip tc = tArgs[1] as AudioClip;
                        Assert.IsTrue(okT && tc != null, "F-129: Random InGameMusic_OST pick must succeed.");
                        if (prevTrackName != null)
                            Assert.AreNotEqual(prevTrackName, tc.name, "F-129: Consecutive gameplay OST picks must not repeat immediately.");
                        prevTrackName = tc.name;
                        randomPicked.Add(tc.name);
                    }
                    Assert.GreaterOrEqual(randomPicked.Count, 2, "F-129: Gameplay OST must randomize across multiple frantic variants.");
                }
                // F-113: Verify retro cursed typography (Jersey10 + RubikGlitch) loaded cleanly!
                var pixelFont = themeType.GetMethod("GetCartoonFont", AllFlags).Invoke(null, null) as UnityEngine.Object;
                var glitchFont = themeType.GetMethod("GetCursedDisplayFont", AllFlags).Invoke(null, null) as UnityEngine.Object;
                Assert.IsNotNull(pixelFont, "F-113: Retro pixel font must load.");
                Assert.IsNotNull(glitchFont, "F-113: Retro cursed display font must load.");
                Assert.IsTrue(pixelFont.name.Contains("Jersey10"), $"F-113: Expected Jersey10 TMP font, got {pixelFont.name}");
                Assert.IsTrue(glitchFont.name.Contains("RubikGlitch"), $"F-113: Expected RubikGlitch TMP font, got {glitchFont.name}");

                // Allow Unity Editor async shader compilation (after shader edits) to complete before frame capture
                for (int f = 0; f < 6; f++) yield return null;

                // F-108: Verify ported cursed sunset skybox is active on Main Menu & Arenas!
                Assert.IsNotNull(RenderSettings.skybox, "F-108: RetroCursedSky skybox material must be active on Menu.");
                Assert.AreEqual("MotorBrawl/URP/RetroCursedSky", RenderSettings.skybox.shader.name,
                    "F-108: Active skybox must use MotorBrawl/URP/RetroCursedSky.");
                // F-138: Verify Game_Title2 logo sprite loads cleanly at full 2048+ HD width & ~5:1 aspect on Main Menu
                GameObject menuTitleObj = GameObject.Find("gameTitle BgImage");
                if (menuTitleObj != null)
                {
                    var menuTitleImg = menuTitleObj.GetComponent<UnityEngine.UI.Image>();
                    Assert.IsNotNull(menuTitleImg?.sprite, "F-138: Main Menu gameTitle BgImage must have a valid title sprite.");
                    Assert.GreaterOrEqual(menuTitleImg.sprite.texture.width, 2048, "F-138: Game_Title2 texture width must be >= 2048px.");
                    float titleAspect = menuTitleImg.sprite.texture.width / (float)Mathf.Max(1, menuTitleImg.sprite.texture.height);
                    Assert.AreEqual(4.99f, titleAspect, 0.08f, $"F-138: Game_Title2 aspect ratio must remain ~4.99:1 (got {titleAspect:F2}).");
                }
                // F-140: Verify Catalan Campaign Lv 5 title uses proper Catalan ("REPTE DEL VÀTER"), never Spanish "DESAFIO"
                TextAsset caLocAsset = Resources.Load<TextAsset>("Localization/ca");
                Assert.IsNotNull(caLocAsset, "F-140: Catalan localization JSON must load.");
                Assert.IsFalse(caLocAsset.text.IndexOf("DESAFIO", System.StringComparison.OrdinalIgnoreCase) >= 0,
                    "F-140: Catalan localization must not contain Spanish 'DESAFIO'.");
                Assert.IsTrue(caLocAsset.text.Contains("REPTE DEL VÀTER"),
                    "F-140: Catalan Campaign Lv 5 must translate FLUSH ROYALE as 'REPTE DEL VÀTER'.");
                if (capture)
                    CaptureCameraWithUI(System.IO.Path.Combine(outDir, "01_menu_pixelated_original.png"));

                // F-125: Verify Mode Select is a clean single-card carousel with 2 clickable Left/Right arrows!
                var modeUiTypeF105 = GetGameType("MotorBrawl.HotPotato.MainMenuModeSelectorUI");
                var modeUiF105 = UnityEngine.Object.FindObjectOfType(modeUiTypeF105, true) as Component;
                if (modeUiF105 != null)
                {
                    modeUiTypeF105.GetMethod("OpenModeMenu", AllFlags).Invoke(modeUiF105, new object[] { null, null });
                    for (int f = 0; f < 16; f++) yield return null;
                    Assert.AreEqual(1, (int)modeUiTypeF105.GetProperty("VisibleModeCardCount", AllFlags).GetValue(modeUiF105),
                        "F-125: Mode Select must display strictly ONE mode card on screen at a time.");
                    var prevBtn = modeUiTypeF105.GetProperty("PrevModeArrowButton", AllFlags).GetValue(modeUiF105) as UnityEngine.UI.Button;
                    var nextBtn = modeUiTypeF105.GetProperty("NextModeArrowButton", AllFlags).GetValue(modeUiF105) as UnityEngine.UI.Button;
                    Assert.IsNotNull(prevBtn, "F-125: Visible clickable Left (<) carousel arrow must exist.");
                    Assert.IsNotNull(nextBtn, "F-125: Visible clickable Right (>) carousel arrow must exist.");
                    if (capture)
                        CaptureCameraWithUI(System.IO.Path.Combine(outDir, "05_mode_select_cursed_menu.png"));
                    var beforeMode = MotorBrawl.Core.GameModeConfig.CurrentMode;
                    nextBtn.onClick.Invoke();
                    yield return null;
                    Assert.AreNotEqual(beforeMode, MotorBrawl.Core.GameModeConfig.CurrentMode,
                        "F-125: Clicking the Right (>) carousel arrow must switch to the next game mode.");
                    Assert.AreEqual(1, (int)modeUiTypeF105.GetProperty("VisibleModeCardCount", AllFlags).GetValue(modeUiF105),
                        "F-125: After switching modes, still strictly ONE mode card must be visible.");
                    prevBtn.onClick.Invoke();
                    yield return null;
                }

                // 2. Garage Lobby: original 4 cars with ugly PSX textures, chunky bumpers/grilles, and pixelated cel shaders
                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;
                Assert.IsNull(GameObject.Find("MB_CursedVehicleRig"), "F-103: Original Lobby cars must remain untouched.");
                Assert.IsNotNull(GameObject.Find("MB_PsxJunkerDetails"), "F-104: Cars must receive crusty PSX junker bumpers/grilles.");
                var pmType = GetGameType("PlayersManager");
                var tutType = GetGameType("TutorialWindow");
                var colorUtilType = GetGameType("MotorBrawl.Online.OnlineCarColorUtility");
                Component pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                int[] previewCols = { 7, 0, 4, 11 }; // Red, Blue, Green, Yellow
                for (int s = 0; s < 4 && pm != null && colorUtilType != null; s++)
                {
                    Transform carT = pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { s }) as Transform;
                    if (carT != null)
                        colorUtilType.GetMethod("ApplyColorToCar", AllFlags).Invoke(null, new object[] { carT, previewCols[s], true, false, null });
                }
                // Wait 25 frames so HatPickerLobbyUI focus lerp settles -> verify F-128 never squashes Bg or lets arrows escape box!
                for (int f = 0; f < 25; f++) yield return null;
                var lobbyCcType = GetGameType("ChangeColor");
                Assert.IsNotNull(lobbyCcType);
                int checkedLobbyBoxes = 0;
                foreach (UnityEngine.Object obj in UnityEngine.Object.FindObjectsOfType(lobbyCcType, true))
                {
                    Component cc = obj as Component;
                    if (cc == null || !cc.gameObject.activeInHierarchy || cc.transform.childCount == 0) continue;
                    checkedLobbyBoxes++;
                    RectTransform bgRt = cc.transform.GetChild(0).GetComponent<RectTransform>();
                    Assert.AreEqual(1f, bgRt.localScale.x, 0.02f, $"F-128: {cc.name}/Bg must stay unstretched (localScale.x=1) after settling.");
                    Assert.AreEqual(1f, bgRt.localScale.y, 0.02f, $"F-128: {cc.name}/Bg must stay unsquashed (localScale.y=1) after settling.");
                    Vector3 bgLossy = bgRt.lossyScale;
                    float bgRatio = Mathf.Abs(bgLossy.x) / Mathf.Max(0.0001f, Mathf.Abs(bgLossy.y));
                    Assert.AreEqual(1f, bgRatio, 0.05f, $"F-128: {cc.name}/Bg lossyScale must remain 1:1 uniform after settling (got {bgRatio:F2}).");
                    Assert.AreEqual(384f, bgRt.sizeDelta.x, 1f, $"F-128: {cc.name}/Bg must be 384px wide matching HatPicker & Start.");
                    Assert.AreEqual(72f, bgRt.sizeDelta.y, 1f, $"F-128: {cc.name}/Bg must be 72px tall matching HatPicker & Start.");
                    Assert.IsNotNull(cc.transform.Find("MB_ColorMiniTag"), $"F-128: {cc.name} must have coherent MB_ColorMiniTag.");

                    var btnLeft = lobbyCcType.GetField("buttonLeft", AllFlags).GetValue(cc) as UnityEngine.UI.Button;
                    var btnRight = lobbyCcType.GetField("buttonRight", AllFlags).GetValue(cc) as UnityEngine.UI.Button;
                    Assert.IsNotNull(btnLeft);
                    Assert.IsNotNull(btnRight);
                    foreach (var arrBtn in new[] { btnLeft, btnRight })
                    {
                        RectTransform aRt = arrBtn.GetComponent<RectTransform>();
                        Assert.IsNotNull(arrBtn.transform.Find("MB_ArrowGlyph"), $"F-128: {cc.name}/{arrBtn.name} must use consistent retro MB_ArrowGlyph.");
                        Assert.AreEqual(1f, aRt.localScale.x, 0.02f, $"F-128: {cc.name}/{arrBtn.name} must not have mirrored -1 scale.");
                        float maxX = Mathf.Abs(aRt.anchoredPosition.x) + aRt.sizeDelta.x * 0.5f;
                        float maxY = Mathf.Abs(aRt.anchoredPosition.y) + aRt.sizeDelta.y * 0.5f;
                        Assert.LessOrEqual(maxX, bgRt.sizeDelta.x * 0.5f - 4f, $"F-128: {cc.name}/{arrBtn.name} must stay strictly inside box width.");
                        Assert.LessOrEqual(maxY, bgRt.sizeDelta.y * 0.5f - 4f, $"F-128: {cc.name}/{arrBtn.name} must stay strictly inside box height.");
                    }
                }
                Assert.GreaterOrEqual(checkedLobbyBoxes, 4, "F-128: Must verify all 4 active Lobby player color boxes.");

                if (capture)
                    CaptureCameraWithUI(System.IO.Path.Combine(outDir, "02_lobby_pixelated_original.png"));

                // F-127: Verify OnlineMultiplayerCanvas renders strictly ABOVE HatPickerLobbyCanvas so Hat bars never bleed through!
                GameObject onlineCanvasObj = GameObject.Find("OnlineMultiplayerCanvas");
                GameObject hatCanvasObj = GameObject.Find("HatPickerLobbyCanvas");
                Assert.IsNotNull(onlineCanvasObj, "F-127: OnlineMultiplayerCanvas must exist in Lobby.");
                Assert.IsNotNull(hatCanvasObj, "F-127: HatPickerLobbyCanvas must exist in Lobby.");
                Assert.Greater(onlineCanvasObj.GetComponent<Canvas>().sortingOrder, hatCanvasObj.GetComponent<Canvas>().sortingOrder,
                    "F-127: OnlineMultiplayerCanvas sortingOrder must exceed HatPickerLobbyCanvas so Hat bars never overlap Online modal.");
                if (capture)
                {
                    var onlineUiType = GetGameType("MotorBrawl.Online.OnlineMenuUI");
                    Component onlineUi = onlineUiType != null ? UnityEngine.Object.FindObjectOfType(onlineUiType, true) as Component : null;
                    if (onlineUi != null)
                    {
                        onlineUiType.GetMethod("OpenModal", AllFlags)?.Invoke(onlineUi, null);
                        for (int f = 0; f < 16; f++) yield return null;
                        CaptureCameraWithUI(System.IO.Path.Combine(outDir, "12_f127_online_modal_over_lobby.png"));
                        onlineUiType.GetMethod("CloseModal", AllFlags)?.Invoke(onlineUi, null);
                        yield return null;
                    }
                }

                // 3. Road Mode: original Mediterranean road & houses with pixelated retro shader style
                if (pm != null) pmType.GetField("numOfPlayers", AllFlags).SetValue(pm, 4);

                MotorBrawl.Core.GameModeConfig.SelectExplicitMode(MotorBrawl.Core.MatchMode.Deathmatch);
                MotorBrawl.Core.GameModeConfig.CurrentMapType = MotorBrawl.Core.ArenaMapType.Road;
                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                Component tut = UnityEngine.Object.FindObjectOfType(tutType, true) as Component;
                if (tut != null) tutType.GetMethod("DismissNow", AllFlags).Invoke(tut, null);
                Time.timeScale = 1f;
                for (int f = 0; f < 10; f++) yield return null;

                Assert.IsNull(GameObject.Find("CursedPinkBunnyTunnel"));
                Assert.IsNull(GameObject.Find("CursedHouse_0"));
                // F-110: Verify HotPotatoBombVisual spawns big visible screen-space countdown badge above carrier car
                // AND detonation triggers a non-null explosion SFX!
                var bombModType = GetGameType("MotorBrawl.Modifiers.HotPotatoBombModifier");
                var bombVisType = GetGameType("MotorBrawl.HotPotato.HotPotatoBombVisual");
                var pvsType = GetGameType("PlayerVehicleScript");
                Component firstCar = UnityEngine.Object.FindObjectOfType(pvsType, false) as Component;
                if (firstCar != null && bombModType != null)
                {
                    Component bm = firstCar.GetComponent(bombModType) ?? firstCar.gameObject.AddComponent(bombModType);
                    bombModType.GetMethod("Activate", AllFlags).Invoke(bm, new object[] { 6.5f });
                    yield return null;
                    yield return null;
                    Component bv = UnityEngine.Object.FindObjectOfType(bombVisType, true) as Component;
                    Assert.IsNotNull(bv, "F-110: HotPotatoBombVisual must attach when bomb item activates.");
                    RectTransform badgeRt = bombVisType.GetProperty("ScreenTimerBadgeRect", AllFlags).GetValue(bv) as RectTransform;
                    Assert.IsNotNull(badgeRt, "F-110: Big crisp screen-space bomb timer badge must exist.");
                    Assert.GreaterOrEqual(badgeRt.sizeDelta.x, 150f, "F-110: Bomb timer badge must be large & easy to read.");
                    if (capture)
                        CaptureCameraWithUI(System.IO.Path.Combine(outDir, "07_bomb_timer_car.png"));
                    // Fast-forward fuse to detonation and verify loud explosion SFX plays!
                    bombModType.GetMethod("TickActiveBombs", AllFlags).Invoke(null, new object[] { 8.0f });
                    Component arenaAm = UnityEngine.Object.FindObjectOfType(amType, true) as Component;
                    if (arenaAm != null)
                    {
                        AudioClip boomClip = amType.GetProperty("LastPlayedSfxClip", AllFlags).GetValue(arenaAm) as AudioClip;
                        Assert.IsNotNull(boomClip, "F-110: Bomb item detonation must play a non-null explosion SFX!");
                        Assert.AreEqual("Psx98_Explosion_SFX", boomClip.name, "F-110: Detonation must trigger explosion SFX.");
                    }
                    bombModType.GetMethod("ClearAllActiveBombs", AllFlags).Invoke(null, null);
                }

                // F-109 / F-149: Road Mode uses crisp reduced 360p PSX pixelation
                Assert.AreEqual(360f, (float)crtType.GetProperty("ActivePixelHeight", AllFlags).GetValue(null), 0.1f,
                    "F-149: Road Mode must use toned-down crisp 360p retro PSX pixelation.");

                // F-119 / F-121 / F-123: Verify large bottom-docked Bomb-UI Start Turbo gauge, retro Road Warning Sign,
                // and retro Unusual Hat on-map badge cleanly in Road Mode!
                var sbFbType = GetGameType("MotorBrawl.Player.RoadStartBoostFeedback");
                var sbZoneType = GetGameType("MotorBrawl.Core.StartBoostZone");
                if (firstCar != null && sbFbType != null && sbZoneType != null)
                {
                    Component sbFb = firstCar.GetComponent(sbFbType) ?? firstCar.gameObject.AddComponent(sbFbType);
                    sbFbType.GetMethod("UpdateCountdownGauge", AllFlags).Invoke(sbFb,
                        new object[] { 0.78f, Enum.Parse(sbZoneType, "SweetSpot"), true, null });
                    GameObject sbCanvasObj = GameObject.Find("RoadStartBoostGauge");
                    Assert.IsNotNull(sbCanvasObj, "F-119: RoadStartBoostGauge ScreenSpaceOverlay canvas must exist.");
                    Assert.AreEqual(RenderMode.ScreenSpaceOverlay, sbCanvasObj.GetComponent<Canvas>().renderMode,
                        "F-119: Start Turbo gauge must use crisp ScreenSpaceOverlay above RetroPixelatePass.");
                    RectTransform sbPanel = sbFbType.GetProperty("PanelRect", AllFlags).GetValue(sbFb) as RectTransform;
                    Assert.IsNotNull(sbPanel);
                    Assert.GreaterOrEqual(sbPanel.sizeDelta.x, 300f, "F-119: Start Turbo gauge must be large & readable.");
                    Assert.AreEqual(0f, sbPanel.anchorMin.y, 0.01f, "F-119: Start Turbo gauge must dock cleanly at bottom away from cars.");

                    // Spawn a retro Road Mode warning sign (F-123) and Unusual Hat on-map pickup (F-121) for live capture!
                    GameObject hudObj = GameObject.Find("HUD");
                    Transform warnRoot = hudObj != null ? hudObj.transform.Find("MapEventWarning") : null;
                    var warnObsType = GetGameType("MapWarningObstacle");
                    Component warnObs = warnRoot != null && warnObsType != null ? warnRoot.GetComponent(warnObsType) : null;
                    if (warnObs != null)
                    {
                        warnObsType.GetMethod("InstantiateWarning", new[] { typeof(Vector3), typeof(float), typeof(string), typeof(Color) })
                            .Invoke(warnObs, new object[] { new Vector3(-260f, 380f, 0f), 2.0f, "BARREL!", new Color(1f, 0.34f, 0.16f, 1f) });
                    }
                    var unusualType = GetGameType("MotorBrawl.Campaign.CampaignUnusualHatEasterEgg");
                    GameObject eggHost = null;
                    if (unusualType != null)
                    {
                        eggHost = new GameObject("F121_UnusualVerifyHost");
                        Component eggComp = eggHost.AddComponent(unusualType);
                        Vector3 aheadPos = firstCar.transform.position + Vector3.forward * 10f + Vector3.right * 2.5f + Vector3.up * 1.4f;
                        unusualType.GetMethod("ForceSpawnAtPosition", AllFlags).Invoke(eggComp, new object[] { aheadPos });
                    }
                    yield return null;
                    yield return null;
                    Assert.IsNotNull(GameObject.Find("UnusualHatWorldBadgeCanvas"),
                        "F-121: Unusual Hat pickup must display a crisp 1998 retro cursed on-map badge.");
                    if (capture)
                        CaptureCameraWithUI(System.IO.Path.Combine(outDir, "10_f119_f121_f123_road_ui.png"));
                    sbFbType.GetMethod("HideImmediate", AllFlags).Invoke(sbFb, null);
                    if (eggHost != null)
                    {
                        GameObject activeP = unusualType.GetProperty("ActivePickup", AllFlags).GetValue(eggHost.GetComponent(unusualType)) as GameObject;
                        if (activeP != null) UnityEngine.Object.Destroy(activeP);
                        UnityEngine.Object.Destroy(eggHost);
                    }
                }

                if (capture)
                    CaptureCameraWithUI(System.IO.Path.Combine(outDir, "03_road_pixelated_original.png"));

                // F-136: Verify Road Mode Crown Rush carrier has clean flat hollow ground aura & NO projecting beacon pillar!
                var roadCrownType = GetGameType("MotorBrawl.CrownRush.CrownRushVisual");
                if (roadCrownType != null && firstCar != null)
                {
                    Component roadCv = roadCrownType.GetMethod("Create", AllFlags).Invoke(null, null) as Component;
                    Assert.IsNotNull(roadCv);
                    roadCrownType.GetMethod("AttachToCar", AllFlags).Invoke(roadCv, new object[] { firstCar.transform });
                    roadCrownType.GetMethod("UpdateAnimation", AllFlags).Invoke(roadCv, new object[] { 0.02f, 0f, false });
                    yield return null;
                    yield return null;
                    Transform roadBeacon = roadCrownType.GetField("_beaconPillar", AllFlags).GetValue(roadCv) as Transform;
                    Assert.IsFalse(roadBeacon.gameObject.activeSelf, "F-136: Road Mode Crown carrier must hide vertical beacon pillar.");
                    if (capture)
                        CaptureCameraWithUI(System.IO.Path.Combine(outDir, "13_f136_road_crown_carrier_clean.png"));
                    UnityEngine.Object.Destroy(roadCv.gameObject);
                    yield return null;
                }

                // 4. Coastal Race Mode: original sunny coastal circuit with pixelated retro shader style
                foreach (var oldPm in GameObject.FindGameObjectsWithTag("PlayersManager"))
                    if (oldPm != null) UnityEngine.Object.Destroy(oldPm);
                yield return null;
                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                for (int s = 0; s < 4 && pm != null && colorUtilType != null; s++)
                {
                    Transform carT = pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { s }) as Transform;
                    if (carT != null)
                        colorUtilType.GetMethod("ApplyColorToCar", AllFlags).Invoke(null, new object[] { carT, previewCols[s], true, false, null });
                }
                if (pm != null) pmType.GetField("numOfPlayers", AllFlags).SetValue(pm, 4);

                MotorBrawl.Core.GameModeConfig.SelectExplicitMode(MotorBrawl.Core.MatchMode.RaceMode);
                MotorBrawl.Core.GameModeConfig.CurrentRaceMapType = MotorBrawl.Core.RaceMapType.CoastalCircuit;
                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                tut = UnityEngine.Object.FindObjectOfType(tutType, true) as Component;
                if (tut != null) tutType.GetMethod("DismissNow", AllFlags).Invoke(tut, null);
                Time.timeScale = 1f;
                for (int f = 0; f < 10; f++) yield return null;

                // F-163: Race Mode uses crisp integer-scaled 360p pixelation (with vertex jitter off) so pixelation is clearly noticeable like Derby
                Assert.AreEqual(360f, (float)crtType.GetProperty("ActivePixelHeight", AllFlags).GetValue(null), 0.1f,
                    "F-163: Race Mode must use crisp 360p pixelation.");
                if (capture)
                    CaptureCameraWithUI(System.IO.Path.Combine(outDir, "04_race_pixelated_original.png"));

                // 5. Derby Arena: verify cursed sunset skybox + golden-hour lighting + rusty PSX cars on circular arena
                foreach (var oldPm in GameObject.FindGameObjectsWithTag("PlayersManager"))
                    if (oldPm != null) UnityEngine.Object.Destroy(oldPm);
                yield return null;
                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                for (int s = 0; s < 4 && pm != null && colorUtilType != null; s++)
                {
                    Transform carT = pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { s }) as Transform;
                    if (carT != null)
                        colorUtilType.GetMethod("ApplyColorToCar", AllFlags).Invoke(null, new object[] { carT, previewCols[s], true, false, null });
                }
                if (pm != null) pmType.GetField("numOfPlayers", AllFlags).SetValue(pm, 4);

                MotorBrawl.Core.GameModeConfig.SelectExplicitMode(MotorBrawl.Core.MatchMode.Deathmatch);
                MotorBrawl.Core.GameModeConfig.CurrentMapType = MotorBrawl.Core.ArenaMapType.DerbyArena;
                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                tut = UnityEngine.Object.FindObjectOfType(tutType, true) as Component;
                if (tut != null) tutType.GetMethod("DismissNow", AllFlags).Invoke(tut, null);
                Time.timeScale = 1f;
                for (int f = 0; f < 10; f++) yield return null;

                Assert.IsNotNull(RenderSettings.skybox);
                Assert.AreEqual("MotorBrawl/URP/RetroCursedSky", RenderSettings.skybox.shader.name);
                // F-109 / F-149: Derby Arena reduces pixelation to crisp readable 540p
                Assert.AreEqual(540f, (float)crtType.GetProperty("ActivePixelHeight", AllFlags).GetValue(null), 0.1f,
                    "F-149: Derby Arena must use reduced crisp 540p pixelation.");

                // F-120: Verify DerbyArenaDeck visual mesh has NO duplicate top-cap triangles under DerbyArenaSurfaceOverlay
                // while MeshCollider retains the full closed cylinder mesh for wheel physics!
                GameObject derbyDeckObj = GameObject.Find("DerbyArenaDeck");
                Assert.IsNotNull(derbyDeckObj);
                Mesh visualDeckMesh = derbyDeckObj.GetComponent<MeshFilter>()?.sharedMesh;
                Mesh colliderDeckMesh = derbyDeckObj.GetComponent<MeshCollider>()?.sharedMesh;
                Assert.IsNotNull(visualDeckMesh);
                Assert.IsNotNull(colliderDeckMesh);
                Assert.Less(visualDeckMesh.triangles.Length, colliderDeckMesh.triangles.Length,
                    "F-120: Visual DerbyArenaDeck must omit top-cap triangles under DerbyArenaSurfaceOverlay to prevent Z-fighting.");

                // F-114 / F-139: Verify 3, 2, 1, Drive them wild! countdown labels render at crisp 1:1 HD resolution
                // (no legacy 6.03x10.66 stretch, smooth vector SDF font, crisp dark outline, MoveInitText disabled)
                // AND RaceStartAnim.anim gives 3, 2, and 1 identical 1.05s beat durations with zero dead gap before 1 or GO!
                var tmpUguiType = GetGameType("TMPro.TextMeshProUGUI");
                var moveInitType = GetGameType("MoveInitText");
                int outlineWidthPropId = Shader.PropertyToID("_OutlineWidth");
                GameObject startAnimObj = GameObject.Find("StartAnimation");
                if (startAnimObj != null && tmpUguiType != null)
                {
                    Component[] cdLabels = startAnimObj.GetComponentsInChildren(tmpUguiType, true);
                    Assert.GreaterOrEqual(cdLabels.Length, 4, "F-114: StartAnimation must contain 3, 2, 1, and Drive them wild! labels.");
                    var sharedMatProp = tmpUguiType.GetProperty("fontSharedMaterial", AllFlags);
                    var fontProp = tmpUguiType.GetProperty("font", AllFlags);
                    for (int c = 0; c < cdLabels.Length; c++)
                    {
                        Material sm = sharedMatProp.GetValue(cdLabels[c]) as Material;
                        Assert.IsNotNull(sm, $"F-114: Countdown label '{cdLabels[c].name}' must have a valid TMP fontSharedMaterial.");
                        Assert.IsTrue(sm.IsKeywordEnabled("OUTLINE_ON"),
                            $"F-114: Countdown label '{cdLabels[c].name}' must enable TMP OUTLINE_ON.");
                        Assert.GreaterOrEqual(sm.GetFloat(outlineWidthPropId), 0.18f,
                            $"F-139: Countdown label '{cdLabels[c].name}' must have a crisp visible HD outline width.");

                        Vector3 ls = cdLabels[c].transform.localScale;
                        Assert.AreEqual(1f, ls.x, 0.02f, $"F-139: Countdown '{cdLabels[c].name}' must use 1:1 localScale.x (no stretch blur).");
                        Assert.AreEqual(1f, ls.y, 0.02f, $"F-139: Countdown '{cdLabels[c].name}' must use 1:1 localScale.y (no 10.66x distortion).");
                        var cdFontObj = fontProp.GetValue(cdLabels[c]) as UnityEngine.Object;
                        Assert.IsNotNull(cdFontObj, $"F-139/F-142: Countdown '{cdLabels[c].name}' must have a valid font.");
                        Assert.IsTrue(cdFontObj.name.Contains("Jersey10_HD"),
                            $"F-142: Countdown '{cdLabels[c].name}' must use the high-res 2048x2048 retro Jersey10_HD font atlas (got {cdFontObj.name}).");

                        if (moveInitType != null)
                        {
                            var mi = cdLabels[c].GetComponent(moveInitType) as Behaviour;
                            if (mi != null)
                                Assert.IsFalse(mi.enabled, $"F-139: Legacy MoveInitText drift on '{cdLabels[c].name}' must be disabled.");
                        }
                    }

                    // F-139 Timing Verification: sample RaceStartAnim clip across t=0..4.5s to prove 3, 2, 1 have identical durations!
                    AnimationClip startClip = Resources.Load<AnimationClip>("Animations/RaceStartAnim");
                    Assert.IsNotNull(startClip, "F-139: RaceStartAnim clip must load from Resources/Animations.");
                    Transform btuT = startAnimObj.transform.Find("Beat Them Up");
                    Transform scT = startAnimObj.transform.Find("StartCount");
                    Transform t3 = scT != null ? scT.Find("3") : null;
                    Transform t2 = scT != null ? scT.Find("2") : null;
                    Transform t1 = scT != null ? scT.Find("1") : null;
                    Animator cdAnim = startAnimObj.GetComponent<Animator>();
                    bool prevAnimEnabled = cdAnim != null && cdAnim.enabled;
                    if (cdAnim != null) cdAnim.enabled = false;
                    float dur3 = 0f, dur2 = 0f, dur1 = 0f;
                    float firstGoTime = -1f;
                    const float stepT = 0.05f;
                    for (float t = 0f; t <= 4.50f; t += stepT)
                    {
                        startClip.SampleAnimation(startAnimObj, t);
                        if (t3 != null && t3.gameObject.activeSelf) dur3 += stepT;
                        if (t2 != null && t2.gameObject.activeSelf) dur2 += stepT;
                        if (t1 != null && t1.gameObject.activeSelf) dur1 += stepT;
                        if (firstGoTime < 0f && btuT != null && btuT.gameObject.activeSelf) firstGoTime = t;
                    }
                    Assert.AreEqual(dur3, dur2, 0.06f, $"F-139: Beat '3' ({dur3:F2}s) and '2' ({dur2:F2}s) must have equal duration.");
                    Assert.AreEqual(dur3, dur1, 0.06f, $"F-139: Beat '1' ({dur1:F2}s) must match '3' ({dur3:F2}s) and never linger longer.");
                    Assert.AreEqual(4.05f, firstGoTime, 0.08f, $"F-139: 'Drive them wild!' must fire immediately at 4.05s right after '1' (got {firstGoTime:F2}s).");

                    if (capture)
                    {
                        // Temporarily show "3" and "Drive them wild!" on-screen at native HD sizes so we visually inspect crispness
                        if (btuT != null) btuT.gameObject.SetActive(true);
                        if (scT != null) scT.gameObject.SetActive(true);
                        if (t3 != null) t3.gameObject.SetActive(true);
                        if (t2 != null) t2.gameObject.SetActive(false);
                        if (t1 != null) t1.gameObject.SetActive(false);
                        Component t3Txt = t3 != null ? t3.GetComponent(tmpUguiType) : null;
                        Component btuTxt = btuT != null ? btuT.GetComponentInChildren(tmpUguiType, true) : null;
                        RectTransform t3Rt = t3 != null ? t3.GetComponent<RectTransform>() : null;
                        RectTransform btuRt = btuTxt != null ? btuTxt.GetComponent<RectTransform>() : null;
                        Vector2 savedT3Pos = t3Rt != null ? t3Rt.anchoredPosition : Vector2.zero;
                        Vector2 savedBtuPos = btuRt != null ? btuRt.anchoredPosition : Vector2.zero;
                        if (t3Rt != null) t3Rt.anchoredPosition = new Vector2(0f, 155f);
                        if (t3Txt != null)
                            tmpUguiType.GetProperty("fontSize", AllFlags).SetValue(t3Txt, 272f);
                        if (btuTxt != null)
                        {
                            if (btuRt != null) btuRt.anchoredPosition = new Vector2(0f, -135f);
                            var colProp = tmpUguiType.GetProperty("color", AllFlags);
                            Color col = (Color)colProp.GetValue(btuTxt);
                            col.a = 1f;
                            colProp.SetValue(btuTxt, col);
                            tmpUguiType.GetProperty("fontSize", AllFlags).SetValue(btuTxt, 156f);
                        }
                        yield return null;
                        CaptureCameraWithUI(System.IO.Path.Combine(outDir, "08_f114_countdown_outline.png"));
                        if (t3Rt != null) t3Rt.anchoredPosition = savedT3Pos;
                        if (btuRt != null) btuRt.anchoredPosition = savedBtuPos;
                        if (btuT != null) btuT.gameObject.SetActive(false);
                        if (t3 != null) t3.gameObject.SetActive(false);
                    }
                    if (cdAnim != null) cdAnim.enabled = prevAnimEnabled;
                }

                if (capture)
                    CaptureCameraWithUI(System.IO.Path.Combine(outDir, "06_derby_sunset.png"));

                // 6. F-114 Parts 1 & 2: Toilet Arena — verify P1..P4 overhead tags have real SDF outlines AND
                //    active bomb countdown badge floats STRICTLY ABOVE the carrier's P# tag with zero overlap!
                foreach (var oldPm in GameObject.FindGameObjectsWithTag("PlayersManager"))
                    if (oldPm != null) UnityEngine.Object.Destroy(oldPm);
                yield return null;
                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                for (int s = 0; s < 4 && pm != null && colorUtilType != null; s++)
                {
                    Transform carT = pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { s }) as Transform;
                    if (carT != null)
                        colorUtilType.GetMethod("ApplyColorToCar", AllFlags).Invoke(null, new object[] { carT, previewCols[s], true, false, null });
                }
                if (pm != null) pmType.GetField("numOfPlayers", AllFlags).SetValue(pm, 4);

                MotorBrawl.Core.GameModeConfig.SelectExplicitMode(MotorBrawl.Core.MatchMode.Deathmatch);
                MotorBrawl.Core.GameModeConfig.CurrentMapType = MotorBrawl.Core.ArenaMapType.ToiletArena;
                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                tut = UnityEngine.Object.FindObjectOfType(tutType, true) as Component;
                if (tut != null) tutType.GetMethod("DismissNow", AllFlags).Invoke(tut, null);
                Time.timeScale = 1f;
                for (int f = 0; f < 10; f++) yield return null;

                var tagHudType = GetGameType("MotorBrawl.Visuals.OverheadPlayerTagHUD");
                Component tagHud = UnityEngine.Object.FindObjectOfType(tagHudType, true) as Component;
                Assert.IsNotNull(tagHud, "F-114: OverheadPlayerTagHUD must exist in Toilet Arena.");
                Array tagLabels = tagHudType.GetField("_tagLabels", AllFlags).GetValue(tagHud) as Array;
                RectTransform[] tagRoots = tagHudType.GetField("_tagRoots", AllFlags).GetValue(tagHud) as RectTransform[];
                Assert.IsNotNull(tagLabels);
                for (int i = 0; i < 4; i++)
                {
                    object lbl = tagLabels.GetValue(i);
                    Assert.IsNotNull(lbl, $"F-114: Overhead P{i + 1} label must exist.");
                    Material tm = lbl.GetType().GetProperty("fontSharedMaterial", AllFlags).GetValue(lbl) as Material;
                    Assert.IsNotNull(tm, $"F-114: Overhead P{i + 1} label must have fontSharedMaterial.");
                    Assert.IsTrue(tm.IsKeywordEnabled("OUTLINE_ON"), $"F-114: Overhead P{i + 1} must enable TMP OUTLINE_ON.");
                    Assert.GreaterOrEqual(tm.GetFloat(outlineWidthPropId), 0.25f,
                        $"F-114: Overhead P{i + 1} must have bold outline width.");
                }

                // Activate bomb on Player 1 (slot 0) and assert bomb timer badge sits STRICTLY ABOVE P1's tag!
                Transform p1Car = pm != null ? pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 0 }) as Transform : null;
                if (p1Car != null && bombModType != null)
                {
                    Component bmToilet = p1Car.GetComponent(bombModType) ?? p1Car.gameObject.AddComponent(bombModType);
                    bombModType.GetMethod("Activate", AllFlags).Invoke(bmToilet, new object[] { 5.8f });
                    yield return null;
                    yield return null;
                    Component bvToilet = UnityEngine.Object.FindObjectOfType(bombVisType, true) as Component;
                    Assert.IsNotNull(bvToilet, "F-114: Bomb visual must spawn in Toilet Arena.");
                    RectTransform toiletBadgeRt = bombVisType.GetProperty("ScreenTimerBadgeRect", AllFlags).GetValue(bvToilet) as RectTransform;
                    Assert.IsNotNull(toiletBadgeRt);
                    float p1TagTopY = tagRoots[0].anchoredPosition.y + tagRoots[0].sizeDelta.y;
                    float bombBottomY = toiletBadgeRt.anchoredPosition.y;
                    Assert.Greater(bombBottomY, p1TagTopY,
                        $"F-114: Bomb badge bottom ({bombBottomY:F1}) must sit STRICTLY ABOVE P1 overhead tag top ({p1TagTopY:F1}) with zero overlap!");
                    Assert.LessOrEqual(Mathf.Abs(toiletBadgeRt.anchoredPosition.x - tagRoots[0].anchoredPosition.x), 2f,
                        $"F-114: Bomb badge X ({toiletBadgeRt.anchoredPosition.x:F1}) must align dead-center over P1 overhead tag X ({tagRoots[0].anchoredPosition.x:F1})!");
                    if (capture)
                        CaptureCameraWithUI(System.IO.Path.Combine(outDir, "09_f114_toilet_bomb_above_p_tag.png"));
                    bombModType.GetMethod("ClearAllActiveBombs", AllFlags).Invoke(null, null);
                }

                // 7. F-121 & F-122: Toilet Arena Crown Rush — verify unmistakable retro Crown badge + icon stacked
                //    pixel-locked above the Crown carrier's P3 overhead tag AND matching retro loose Crown badge!
                var crownVisType = GetGameType("MotorBrawl.CrownRush.CrownRushVisual");
                if (crownVisType != null && pm != null)
                {
                    Component cv = crownVisType.GetMethod("Create", AllFlags).Invoke(null, null) as Component;
                    Assert.IsNotNull(cv, "F-121/F-122: CrownRushVisual must create cleanly.");
                    Transform p3Car = pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 2 }) as Transform;
                    Assert.IsNotNull(p3Car);
                    crownVisType.GetMethod("AttachToCar", AllFlags).Invoke(cv, new object[] { p3Car });
                    crownVisType.GetMethod("UpdateAnimation", AllFlags).Invoke(cv, new object[] { 0.02f, 0f, false });
                    yield return null;
                    yield return null;
                    RectTransform crownBadgeRt = crownVisType.GetProperty("ScreenBadgeRect", AllFlags).GetValue(cv) as RectTransform;
                    Assert.IsNotNull(crownBadgeRt, "F-121/F-122: Crown carrier must display crisp ScreenSpaceOverlay retro badge.");
                    float p3TagTopY = tagRoots[2].anchoredPosition.y + tagRoots[2].sizeDelta.y;
                    Assert.Greater(crownBadgeRt.anchoredPosition.y, p3TagTopY,
                        $"F-122: Crown badge bottom ({crownBadgeRt.anchoredPosition.y:F1}) must sit STRICTLY ABOVE P3 tag top ({p3TagTopY:F1})!");

                    // F-136: Verify carrier beacon pillar stays OFF and hollow ground aura stays flat/level & shadow-free!
                    Transform beaconT = crownVisType.GetField("_beaconPillar", AllFlags).GetValue(cv) as Transform;
                    Assert.IsNotNull(beaconT);
                    Assert.IsFalse(beaconT.gameObject.activeSelf, "F-136: Carrier must NOT display vertical CrownBeaconPillar.");
                    GameObject auraRootObj = crownVisType.GetField("_groundAuraRoot", AllFlags).GetValue(cv) as GameObject;
                    Assert.IsNotNull(auraRootObj, "F-136: CrownGroundAuraRoot must exist.");
                    Assert.IsTrue(auraRootObj.activeSelf, "F-136: CrownGroundAuraRoot must be active around carrier.");
                    Assert.LessOrEqual(Quaternion.Angle(auraRootObj.transform.rotation, Quaternion.identity), 0.1f,
                        "F-136: Ground aura ring must stay flat/level in world XZ.");
                    MeshRenderer innerAuraMr = auraRootObj.transform.Find("CrownGroundAura")?.GetComponent<MeshRenderer>();
                    Assert.IsNotNull(innerAuraMr);
                    Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, innerAuraMr.shadowCastingMode,
                        "F-136: Ground aura ring must never cast shadows.");
                    // F-137: Spawn a Toilet Arena wet-floor puddle (subType == 3) and verify high-contrast opaque material + caution sign!
                    var derbyMgrType = GetGameType("MotorBrawl.Derby.DerbyArenaManager");
                    Component toiletDerbyMgr = derbyMgrType != null ? UnityEngine.Object.FindObjectOfType(derbyMgrType, true) as Component : null;
                    GameObject toiletPuddle = null;
                    if (toiletDerbyMgr != null)
                    {
                        toiletPuddle = derbyMgrType.GetMethod("InstantiateDerbyObstacleBySubType", AllFlags)
                            .Invoke(toiletDerbyMgr, new object[] { (byte)3, new Vector3(-7.5f, 0f, -6.5f), Quaternion.identity }) as GameObject;
                        Assert.IsNotNull(toiletPuddle, "F-137: Toilet Arena wet floor puddle must spawn cleanly.");
                        Transform wpT = toiletPuddle.transform.Find("WaterPuddle");
                        Assert.IsNotNull(wpT);
                        MeshRenderer wpMr = wpT.GetComponent<MeshRenderer>();
                        Assert.IsNotNull(wpMr);
                        Assert.IsTrue(wpMr.enabled, "F-137: Toilet Arena WaterPuddle renderer must be enabled.");
                        Assert.AreEqual("MB_WetPuddleMat", wpMr.sharedMaterial.name, "F-137: Toilet Arena puddle must use high-contrast opaque MB_WetPuddleMat (not 0.15 alpha shader).");
                        Assert.IsNotNull(toiletPuddle.transform.Find("WetPuddleInkRim"), "F-137: Puddle must have crisp dark-ink outline rim.");
                        Assert.IsNotNull(toiletPuddle.transform.Find("WetFloorCautionSign"), "F-137: Toilet Arena puddle must display yellow Wet Floor A-frame caution sign.");
                        yield return null;
                    }
                    if (capture)
                        CaptureCameraWithUI(System.IO.Path.Combine(outDir, "11_f121_f122_toilet_crown_carrier.png"));
                    if (toiletPuddle != null)
                        UnityEngine.Object.Destroy(toiletPuddle);

                    // F-124: Verify Crown badge hides immediately when Pause menu (MenuSet) opens AND all Pause button
                    // labels have upright Quaternion.identity localRotation (REPLAY & EXIT no longer upside-down)!
                    var igmType = GetGameType("InGameMenu");
                    Component igm = igmType != null ? UnityEngine.Object.FindObjectOfType(igmType, true) as Component : null;
                    Transform pauseMenuSetT = igm != null ? igm.transform.Find("MenuSet") : null;
                    if (pauseMenuSetT != null)
                    {
                        pauseMenuSetT.gameObject.SetActive(true);
                        yield return null;
                        Canvas crownCanvas = crownBadgeRt.GetComponentInParent<Canvas>();
                        Assert.IsNotNull(crownCanvas);
                        Assert.IsFalse(crownCanvas.enabled, "F-124: CrownWorldBadgeCanvas must hide cleanly while Pause menu is open!");
                        string[] pauseBtnNames = { "Continue Button", "Replay Button", "Settings Button", "Exit Button" };
                        for (int pb = 0; pb < pauseBtnNames.Length; pb++)
                        {
                            Transform pbT = pauseMenuSetT.Find(pauseBtnNames[pb]);
                            if (pbT == null) continue;
                            Assert.LessOrEqual(Quaternion.Angle(pbT.localRotation, Quaternion.identity), 0.1f,
                                $"F-124: Pause button '{pauseBtnNames[pb]}' must not be flipped upside-down.");
                            Component pbLbl = pbT.GetComponentInChildren(tmpUguiType, true);
                            if (pbLbl != null)
                                Assert.LessOrEqual(Quaternion.Angle(pbLbl.transform.localRotation, Quaternion.identity), 0.1f,
                                    $"F-124: Pause button '{pauseBtnNames[pb]}' label must be upright.");
                        }
                        pauseMenuSetT.gameObject.SetActive(false);
                        yield return null;
                    }

                    UnityEngine.Object.Destroy(cv.gameObject);
                    yield return null;
                }
            }
            finally
            {
                MotorBrawl.Core.LocalizationManager.ResetToEnglishForTests();
                MotorBrawl.Core.GameModeConfig.ResetToDefaults();
                MotorBrawl.Core.CampaignSession.ResetForTests();
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F147_To_F157_PolishControlsCampaignPuddleAndBoxes_AllVerified()
        {
            LogAssert.ignoreFailingMessages = true;
            bool capture = System.Environment.GetEnvironmentVariable("MOTORBRAWL_CAPTURE_F147") == "1"
                || System.IO.File.Exists("/tmp/mb_capture_f147");
            string outDir = "/Users/rogermirabella/Code/MotorBrawl-feedback/f147-f157-screenshots";
            if (capture && !System.IO.Directory.Exists(outDir))
                System.IO.Directory.CreateDirectory(outDir);

            try
            {
                // 1. Main Menu: F-147 clean title, F-149 reduced pixelation, F-155 non-button bottom-left '98 sticker,
                //    F-156 simplified pure-colored mode buttons + "?" info modal, F-157 crisp typography
                SceneManager.LoadScene("Menu");
                yield return null;
                yield return null;
                yield return null;

                GameObject titleObj = GameObject.Find("gameTitle BgImage");
                GameObject stickerObj = GameObject.Find("MB_CursedSticker");
                Assert.IsNotNull(titleObj, "F-147: Main Menu title must exist.");
                Assert.IsNotNull(stickerObj, "F-155: '98 Edition sticker must exist.");
                Assert.IsNull(stickerObj.GetComponent<UnityEngine.UI.Button>(), "F-155: '98 Edition sticker must NOT be a Button.");
                UnityEngine.UI.Image stImg = stickerObj.GetComponent<UnityEngine.UI.Image>();
                Assert.IsNotNull(stImg);
                Assert.IsFalse(stImg.raycastTarget, "F-155: '98 Edition sticker must be non-interactive background decor.");
                RectTransform stRt = stickerObj.GetComponent<RectTransform>();
                Assert.AreEqual(0f, stRt.anchorMin.y, 0.01f, "F-155: '98 Edition sticker must sit at bottom away from the title.");
                Assert.Less(stickerObj.transform.GetSiblingIndex(), titleObj.transform.GetSiblingIndex(),
                    "F-155: '98 Edition sticker must be behind the title in the background layer.");

                // F-166: Sticker must rotate via CursedUiWobble AND stay 100% inside the Canvas at worst-case tilt + pulse scale!
                var wobbleType = GetGameType("MotorBrawl.Visuals.CursedUiWobble");
                Assert.IsNotNull(wobbleType);
                Component stWob = stickerObj.GetComponent(wobbleType);
                Assert.IsNotNull(stWob, "F-166: '98 Edition sticker must have CursedUiWobble rotation restored.");
                float baseAngle = (float)wobbleType.GetField("BaseAngleZ", AllFlags).GetValue(stWob);
                float wobDeg = (float)wobbleType.GetField("WobbleDegrees", AllFlags).GetValue(stWob);
                float pulseAmt = (float)wobbleType.GetField("PulseAmount", AllFlags).GetValue(stWob);
                Assert.GreaterOrEqual(Mathf.Abs(baseAngle), 4.0f, "F-166: Sticker must keep its playful tilted angle.");
                Assert.GreaterOrEqual(wobDeg, 2.0f, "F-166: Sticker must actively rock/rotate.");

                RectTransform parentCanvasRt = stRt.parent as RectTransform;
                Assert.IsNotNull(parentCanvasRt);
                float maxTiltRad = (Mathf.Abs(baseAngle) + wobDeg) * Mathf.Deg2Rad;
                float maxScale = 1f + pulseAmt;
                float halfW = stRt.sizeDelta.x * 0.5f * maxScale;
                float halfH = stRt.sizeDelta.y * 0.5f * maxScale;
                float rotHalfW = halfW * Mathf.Cos(maxTiltRad) + halfH * Mathf.Sin(maxTiltRad);
                float rotHalfH = halfW * Mathf.Sin(maxTiltRad) + halfH * Mathf.Cos(maxTiltRad);
                Assert.GreaterOrEqual(stRt.anchoredPosition.x - rotHalfW, 12f,
                    "F-166: Rotated '98 Edition sticker left corners must stay safely inside the left screen edge.");
                Assert.GreaterOrEqual(stRt.anchoredPosition.y - rotHalfH, 12f,
                    "F-166: Rotated '98 Edition sticker bottom corners must stay safely above the bottom screen edge.");

                if (capture)
                    CaptureCameraWithUI(System.IO.Path.Combine(outDir, "01_f147_f155_menu_clean.png"));

                // F-156: Open Mode Select -> pure colored card (no Rule_0 italic bullets on card!), "?" button opens ModeInfoModal!
                var modeUiType = GetGameType("MotorBrawl.HotPotato.MainMenuModeSelectorUI");
                Component modeUi = UnityEngine.Object.FindObjectOfType(modeUiType, true) as Component;
                Assert.IsNotNull(modeUi);
                modeUiType.GetMethod("OpenModeMenu", AllFlags).Invoke(modeUi, new object[] { null, null });
                yield return null;
                yield return null;

                GameObject dmCard = GameObject.Find("ModeCard_Deathmatch");
                Assert.IsNotNull(dmCard);
                Assert.IsNull(dmCard.transform.Find("Rule_0"), "F-156: Mode card must not show italic rule descriptions underneath.");
                Assert.IsNull(dmCard.transform.Find("DeathmatchNote"), "F-156: Deathmatch card must be pure simplified colored button.");
                UnityEngine.UI.Button infoBtn = modeUiType.GetProperty("ModeInfoButton", AllFlags).GetValue(modeUi) as UnityEngine.UI.Button;
                Assert.IsNotNull(infoBtn, "F-156: Separate '?' ModeInfoButton must exist.");

                if (capture)
                    CaptureCameraWithUI(System.IO.Path.Combine(outDir, "02_f156_mode_select_clean.png"));

                infoBtn.onClick.Invoke();
                yield return null;
                Assert.IsTrue((bool)modeUiType.GetProperty("IsModeInfoOpen", AllFlags).GetValue(modeUi),
                    "F-156: Clicking '?' button must open ModeInfoModal.");
                if (capture)
                    CaptureCameraWithUI(System.IO.Path.Combine(outDir, "03_f156_mode_info_modal.png"));
                modeUiType.GetMethod("CloseModeInfoModal", AllFlags).Invoke(modeUi, null);
                modeUiType.GetMethod("CloseModeMenu", AllFlags).Invoke(modeUi, null);
                yield return null;

                // 2. Lobby: F-148 dark inactive player slots + F-150 gamepad-focusable Mode bar!
                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;
                for (int f = 0; f < 10; f++) yield return null;

                var inactiveType = GetGameType("InactiveScreensManager");
                Component inactiveMgr = UnityEngine.Object.FindObjectOfType(inactiveType, true) as Component;
                Assert.IsNotNull(inactiveMgr);
                UnityEngine.UI.Image slot0Dim = inactiveMgr.transform.GetChild(0).GetComponent<UnityEngine.UI.Image>();
                Assert.IsNotNull(slot0Dim);
                Assert.GreaterOrEqual(slot0Dim.color.a, 0.55f,
                    $"F-148: Unoccupied Lobby bay must be visibly darkened (got alpha={slot0Dim.color.a:F2}).");

                var lobbyModeUi = UnityEngine.Object.FindObjectOfType(modeUiType, true) as Component;
                Assert.IsNotNull(lobbyModeUi);
                if (capture)
                    CaptureCameraWithUI(System.IO.Path.Combine(outDir, "04_f148_lobby_dark_inactive.png"));

                modeUiType.GetMethod("SetLobbyModePanelFocused", AllFlags).Invoke(lobbyModeUi, new object[] { true });
                yield return null;
                Assert.IsTrue((bool)modeUiType.GetProperty("IsLobbyModePanelFocused", AllFlags).GetValue(null),
                    "F-150: Lobby mode selector must enter gamepad focus cleanly.");
                if (capture)
                    CaptureCameraWithUI(System.IO.Path.Combine(outDir, "05_f150_lobby_mode_focused.png"));
                modeUiType.GetMethod("SetLobbyModePanelFocused", AllFlags).Invoke(lobbyModeUi, new object[] { false });

                // 3. Road Mode: F-152 softer puddle slip, F-154 higher item box spawn count, F-151 improved Campaign Win/Lose popup!
                MotorBrawl.Core.GameModeConfig.SelectExplicitMode(MotorBrawl.Core.MatchMode.Deathmatch);
                MotorBrawl.Core.GameModeConfig.CurrentMapType = MotorBrawl.Core.ArenaMapType.Road;
                MotorBrawl.Core.CampaignSession.PrepareLevel(1, pendingAutoLaunch: false);
                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return null;

                if (capture)
                    CaptureCameraWithUI(System.IO.Path.Combine(outDir, "06_f153_tutorial_controls.png"));

                var tutType = GetGameType("TutorialWindow");
                Component tut = UnityEngine.Object.FindObjectOfType(tutType, true) as Component;
                if (tut != null) tutType.GetMethod("DismissNow", AllFlags).Invoke(tut, null);
                Time.timeScale = 1f;
                for (int f = 0; f < 6; f++) yield return null;

                // F-154: Spawn 5 Road tiles ahead and confirm generous modifier item box spawns!
                var genType = GetGameType("GenerateNewTile");
                Component gen = UnityEngine.Object.FindObjectOfType(genType, true) as Component;
                if (gen != null)
                {
                    var spawnImmediate = genType.GetMethod("SpawnNextTileImmediate", AllFlags);
                    for (int t = 0; t < 5; t++)
                        spawnImmediate.Invoke(gen, null);
                    yield return null;
                }
                var boxType = GetGameType("BoxModifierScript");
                UnityEngine.Object[] spawnedBoxes = UnityEngine.Object.FindObjectsOfType(boxType, false);
                Assert.GreaterOrEqual(spawnedBoxes.Length, 4,
                    $"F-154: Road Mode must spawn generous random item boxes across road tiles (found {spawnedBoxes.Length}).");

                // F-152: Verify softer Road puddle slip & shorter Arena puddle slip!
                var pvType = GetGameType("PlayerVehicleScript");
                Component p0 = UnityEngine.Object.FindObjectOfType(pvType, false) as Component;
                Assert.IsNotNull(p0);
                var applyPuddle = pvType.GetMethod("ApplyPuddleSlip", AllFlags);
                Assert.IsNotNull(applyPuddle, "F-152: PlayerVehicleScript.ApplyPuddleSlip must exist.");
                applyPuddle.Invoke(p0, new object[] { 0.75f, 1f });
                Rigidbody p0Rb = p0.GetComponent<Rigidbody>();
                Assert.LessOrEqual(Mathf.Abs(p0Rb.angularVelocity.y), 3.6f,
                    "F-152: Road Mode puddle spin impulse must be gentler (<= 3.6 rad/s).");

                MotorBrawl.Core.GameModeConfig.CurrentMapType = MotorBrawl.Core.ArenaMapType.DerbyArena;
                pvType.GetField("_oilSlipTimer", AllFlags).SetValue(p0, 0f);
                applyPuddle.Invoke(p0, new object[] { 1.5f, 1f });
                float arenaSlipRem = (float)pvType.GetProperty("OilSlipRemaining", AllFlags).GetValue(p0);
                Assert.LessOrEqual(arenaSlipRem, 0.66f,
                    $"F-152: Arena Mode puddle slip duration must be reduced (<= 0.65s, got {arenaSlipRem:F2}s).");
                MotorBrawl.Core.GameModeConfig.CurrentMapType = MotorBrawl.Core.ArenaMapType.Road;

                // F-151: Trigger Campaign Victory & Defeat popups and verify stats pill + Replay + Next Up + capture!
                var campRtType = GetGameType("MotorBrawl.Campaign.CampaignRuntimeManager");
                Component campRt = UnityEngine.Object.FindObjectOfType(campRtType, true) as Component;
                Assert.IsNotNull(campRt);
                campRtType.GetMethod("HandleRoundFinished", AllFlags).Invoke(campRt, new object[] { 0 });
                yield return new WaitForSecondsRealtime(0.55f);
                yield return null;
                Assert.IsNotNull(GameObject.Find("CampaignVictoryModal"));
                Assert.IsNotNull(GameObject.Find("CampaignMatchStatsPill"), "F-151: Victory popup must show performance stats.");
                Assert.IsNotNull(GameObject.Find("CampaignReplayBtn"), "F-151: Victory popup must include REPLAY button.");
                Assert.IsNotNull(GameObject.Find("NextStagePreview"), "F-151: Victory popup must preview next campaign stage.");
                if (capture)
                    CaptureCameraWithUI(System.IO.Path.Combine(outDir, "07_f151_campaign_victory.png"));

                campRtType.GetField("_outcomeHandled", AllFlags).SetValue(campRt, false);
                campRtType.GetMethod("HandlePlayerEliminated", AllFlags).Invoke(campRt, new object[] { 0 });
                yield return new WaitForSecondsRealtime(0.55f);
                yield return null;
                Assert.IsNotNull(GameObject.Find("CampaignFailedModal"));
                Assert.IsNotNull(GameObject.Find("CampaignFailStatsPill"), "F-151: Defeat popup must show attempt & stats pill.");
                if (capture)
                    CaptureCameraWithUI(System.IO.Path.Combine(outDir, "08_f151_campaign_defeat.png"));
            }
            finally
            {
                Time.timeScale = 1f;
                MotorBrawl.Core.CampaignSession.ResetForTests();
                MotorBrawl.Core.GameModeConfig.CurrentMapType = MotorBrawl.Core.ArenaMapType.Road;
                LogAssert.ignoreFailingMessages = false;
            }
        }
    }
}
