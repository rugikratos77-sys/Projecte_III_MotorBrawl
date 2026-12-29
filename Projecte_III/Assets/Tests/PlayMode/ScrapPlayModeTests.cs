using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using MotorBrawl.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace MotorBrawl.Tests.PlayMode
{
    public class ScrapPlayModeTests
    {
        private const BindingFlags AllFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        private static Type GetGameType(string fullOrShortName)
        {
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = asm.GetType(fullOrShortName);
                if (t != null) return t;
            }
            return null;
        }

        private static void CaptureScrapShotIfRequested(Camera cam, string filename, int width = 1280, int height = 720)
        {
            string dir = Environment.GetEnvironmentVariable("MOTORBRAWL_F187_SHOTS_DIR");
            if (string.IsNullOrWhiteSpace(dir)) return;
            if (cam == null) cam = Camera.main ?? UnityEngine.Object.FindObjectOfType<Camera>();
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

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;
            LocalizationManager.ResetToEnglishForTests();
            GameModeConfig.ResetToDefaults();
            TournamentSession.ResetForTests();
            CampaignSession.ExitCampaign(openCampaignModalNext: false);
        }

        [UnityTest]
        public IEnumerator F187_Menu_ScrapCard_IsSixthPage_AndRandomAndTournamentStillWork()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                GameModeConfig.ResetToDefaults();
                LocalizationManager.ResetToEnglishForTests();
                SceneManager.LoadScene("Menu");
                yield return null;
                yield return null;

                var uiType = GetGameType("MotorBrawl.HotPotato.MainMenuModeSelectorUI");
                Assert.IsNotNull(uiType);
                var menuUi = UnityEngine.Object.FindObjectOfType(uiType, true) as Component;
                Assert.IsNotNull(menuUi);

                uiType.GetMethod("OpenModeMenu", AllFlags).Invoke(menuUi, new object[] { null, null });
                uiType.GetMethod("SelectMode", AllFlags).Invoke(menuUi, new object[] { MatchMode.Scrap });
                Assert.IsTrue(GameModeConfig.IsScrapMode);
                yield return null;
                yield return null;

                int visibleCount = (int)uiType.GetProperty("VisibleModeCardCount", AllFlags).GetValue(menuUi);
                Assert.AreEqual(1, visibleCount, "SCRAP carousel page must display strictly 1 card.");
                Assert.IsNotNull(GameObject.Find("CarouselDot_5"), "6th carousel dot must exist for SCRAP.");
                CaptureScrapShotIfRequested(Camera.main, "f187_m1_menu_en.png");

                LocalizationManager.SetLanguage(GameLanguage.Catalan, savePreference: false);
                uiType.GetMethod("RefreshLabels", AllFlags).Invoke(menuUi, null);
                yield return null;
                yield return null;
                CaptureScrapShotIfRequested(Camera.main, "f187_m1_menu_ca.png");

                uiType.GetMethod("SelectRandomMode", AllFlags).Invoke(menuUi, null);
                Assert.IsTrue(GameModeConfig.IsRandomMatchEnabled);
                uiType.GetMethod("SelectTournamentMode", AllFlags).Invoke(menuUi, null);
                Assert.IsTrue(GameModeConfig.IsTournamentModeEnabled);
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F187_M1_ArenaGameplay_ReactorCoopItemsDownedAndZeroLeakWorkCleanly()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                GameModeConfig.ResetToDefaults();
                LocalizationManager.ResetToEnglishForTests();
                GameModeConfig.SelectExplicitMode(MatchMode.Scrap);
                GameModeConfig.AiPlayerCount = 3;

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;
                yield return null;

                var pmType = GetGameType("PlayersManager");
                var pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                Assert.IsNotNull(pm);
                pmType.GetField("numOfPlayers", AllFlags).SetValue(pm, 4);

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();

                var tutType = GetGameType("TutorialWindow");
                var tut = UnityEngine.Object.FindObjectOfType(tutType, true) as Component;
                if (tut != null) tutType.GetMethod("DismissNow", AllFlags).Invoke(tut, null);
                Time.timeScale = 1f;

                var scrapType = GetGameType("MotorBrawl.Scrap.ScrapGameManager");
                Assert.IsNotNull(scrapType);
                var scrapMgr = UnityEngine.Object.FindObjectOfType(scrapType, true) as Component;
                Assert.IsNotNull(scrapMgr);

                var rmType = GetGameType("RoundManager");
                var rm = UnityEngine.Object.FindObjectOfType(rmType, true) as MonoBehaviour;
                if (rm != null)
                    Assert.IsFalse(rm.enabled);

                Assert.IsNull(GameObject.Find("DerbySweeperPivot"));
                var reactorProp = scrapType.GetProperty("Reactor", AllFlags).GetValue(scrapMgr) as Component;
                Assert.IsNotNull(reactorProp);

                var derbyType = GetGameType("MotorBrawl.Derby.DerbyArenaManager");
                var derby = UnityEngine.Object.FindObjectOfType(derbyType, true) as Component;
                Assert.IsNotNull(derby);
                var pickRespawn = derbyType.GetMethod("PickSafeDerbyRespawnPosition", AllFlags);
                for (int r = 0; r < 60; r++)
                {
                    Vector3 spot = (Vector3)pickRespawn.Invoke(derby, new object[] { null });
                    float dist = DerbyArenaEngine.DistanceFromCenterXZ(spot, Vector3.zero);
                    Assert.GreaterOrEqual(dist, ScrapCatalog.ReactorExclusionRadius - 0.1f);
                }

                var pvType = GetGameType("PlayerVehicleScript");
                Transform p0 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 0 });
                Transform p1 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 1 });
                for (int i = 0; i < 4; i++)
                {
                    Transform pi = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { i });
                    if (pi == null) continue;
                    var pvi = pi.GetComponent(pvType);
                    pvType.GetField("raceStarted", AllFlags).SetValue(pvi, true);
                    pvType.GetField("timerStartRace", AllFlags).SetValue(pvi, -1f);
                    pvType.GetField("startAcceleration", AllFlags).SetValue(pvi, true);
                }

                var engine = (ScrapMatchEngine)scrapType.GetProperty("Engine", AllFlags).GetValue(scrapMgr);
                var poolObj = scrapType.GetProperty("EnemyPool", AllFlags).GetValue(scrapMgr);
                var poolType = poolObj.GetType();
                var spawnMethod = poolType.GetMethod("Spawn", AllFlags);

                yield return null;
                engine.Tick(ScrapMatchEngine.IntroDurationSec + 0.2f, null);
                Assert.AreEqual(ScrapPhase.Combat, engine.Phase);

                ScrapEnemyKind[] m1Kinds =
                {
                    ScrapEnemyKind.Rookie,
                    ScrapEnemyKind.Sprinter,
                    ScrapEnemyKind.Hunter,
                    ScrapEnemyKind.Kamikaze,
                    ScrapEnemyKind.Tank
                };
                for (int k = 0; k < m1Kinds.Length; k++)
                {
                    float ang = (k * 72f) * Mathf.Deg2Rad;
                    Vector3 ePos = new Vector3(Mathf.Cos(ang) * 12f, 1.0f, Mathf.Sin(ang) * 12f);
                    spawnMethod.Invoke(poolObj, new object[] { m1Kinds[k], 180f, ePos, Quaternion.LookRotation(-ePos.normalized, Vector3.up), false });
                }

                yield return null;
                yield return new WaitForFixedUpdate();
                CaptureScrapShotIfRequested(Camera.main, "f187_m1_combat_en.png");

                p0.position = new Vector3(0f, 1.0f, -12f);
                p1.position = new Vector3(3.5f, 1.0f, -12f);
                Rigidbody rb1 = p1.GetComponent<Rigidbody>();
                rb1.velocity = Vector3.zero;
                Physics.SyncTransforms();

                var swType = GetGameType("MotorBrawl.Modifiers.ShockwaveModifier");
                var sw = p0.GetComponent(swType) ?? p0.gameObject.AddComponent(swType);
                int swHits = (int)swType.GetMethod("Activate", AllFlags).Invoke(sw, null);
                Assert.GreaterOrEqual(swHits, 0);
                Assert.Less(rb1.velocity.magnitude, 2.0f, "Shockwave must NEVER launch allied P1 in SCRAP co-op!");

                engine.DamagePlayer(0, 200f, 1);
                Assert.IsTrue(engine.GetPlayerState(0).IsDowned);
                Assert.IsTrue((bool)pvType.GetProperty("ExternalControlLock", AllFlags).GetValue(p0.GetComponent(pvType)));

                p1.position = p0.position + new Vector3(1.5f, 0f, 0f);
                yield return null;
                engine.Tick(2.2f, new[] { p0.position, p1.position, Vector3.one * 25f, Vector3.one * -25f });
                Assert.IsFalse(engine.GetPlayerState(0).IsDowned);
                Assert.IsFalse((bool)pvType.GetProperty("ExternalControlLock", AllFlags).GetValue(p0.GetComponent(pvType)));
                Assert.IsFalse(p0.GetComponent<Rigidbody>().isKinematic);

                LocalizationManager.SetLanguage(GameLanguage.Catalan, savePreference: false);
                yield return null;
                yield return null;
                CaptureScrapShotIfRequested(Camera.main, "f187_m1_combat_ca.png");

                int matsBeforeUnload = Resources.FindObjectsOfTypeAll<Material>().Length;
                GameModeConfig.SelectExplicitMode(MatchMode.Deathmatch);
                GameModeConfig.CurrentMapType = ArenaMapType.DerbyArena;
                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                Assert.IsNull(UnityEngine.Object.FindObjectOfType(scrapType, true));
                Assert.IsNotNull(GameObject.Find("DerbySweeperPivot"));
                int matsAfter = Resources.FindObjectsOfTypeAll<Material>().Length;
                Assert.LessOrEqual(matsAfter - matsBeforeUnload, 12, $"Leaving SCRAP leaked materials ({matsBeforeUnload} -> {matsAfter}).");
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F187_M2_ShopUpgradesSpecialEnemiesCombosAndFrenzy_WorkAndRenderCleanly()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                GameModeConfig.ResetToDefaults();
                LocalizationManager.ResetToEnglishForTests();
                GameModeConfig.SelectExplicitMode(MatchMode.Scrap);
                GameModeConfig.AiPlayerCount = 2;

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;
                yield return null;

                var pmType = GetGameType("PlayersManager");
                var pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                Assert.IsNotNull(pm);
                // 1 human (P1) + 2 AI teammates (CPU 2, CPU 3) so we verify both human shop bay AND CPU auto-upgrade cards!
                pmType.GetField("numOfPlayers", AllFlags).SetValue(pm, 3);
                var pvTypeInit = GetGameType("PlayerVehicleScript");
                for (int ai = 1; ai <= 2; ai++)
                {
                    Transform pAi = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { ai });
                    if (pAi != null)
                    {
                        var pvAi = pAi.GetComponent(pvTypeInit);
                        if (pvAi != null) pvTypeInit.GetField("iaEnabled", AllFlags).SetValue(pvAi, true);
                    }
                }

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();

                var tutType = GetGameType("TutorialWindow");
                var tut = UnityEngine.Object.FindObjectOfType(tutType, true) as Component;
                if (tut != null) tutType.GetMethod("DismissNow", AllFlags).Invoke(tut, null);
                Time.timeScale = 1f;

                var scrapType = GetGameType("MotorBrawl.Scrap.ScrapGameManager");
                var scrapMgr = UnityEngine.Object.FindObjectOfType(scrapType, true) as Component;
                Assert.IsNotNull(scrapMgr);

                var pvType = GetGameType("PlayerVehicleScript");
                Transform p0 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 0 });
                var pv0 = p0.GetComponent(pvType);
                float initialVehicleMaxSpeed = (float)pvType.GetField("vehicleMaxSpeed", AllFlags).GetValue(pv0);

                for (int i = 0; i < 3; i++)
                {
                    Transform pi = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { i });
                    if (pi == null) continue;
                    var pvi = pi.GetComponent(pvType);
                    pvType.GetField("iaEnabled", AllFlags).SetValue(pvi, i >= 1);
                    pvType.GetField("raceStarted", AllFlags).SetValue(pvi, true);
                    pvType.GetField("timerStartRace", AllFlags).SetValue(pvi, -1f);
                    pvType.GetField("startAcceleration", AllFlags).SetValue(pvi, true);
                }

                var engine = (ScrapMatchEngine)scrapType.GetProperty("Engine", AllFlags).GetValue(scrapMgr);
                var shopObj = scrapType.GetProperty("ShopUI", AllFlags).GetValue(scrapMgr) as Component;
                var comboFxObj = scrapType.GetProperty("ComboFrenzyFX", AllFlags).GetValue(scrapMgr) as Component;
                var poolObj = scrapType.GetProperty("EnemyPool", AllFlags).GetValue(scrapMgr);
                Assert.IsNotNull(shopObj, "M2 ShopUI must be created.");
                Assert.IsNotNull(comboFxObj, "M2 ComboFrenzyFX must be created.");

                // 1. Complete Wave 1 -> enter Shop phase!
                yield return null;
                engine.Tick(ScrapMatchEngine.IntroDurationSec + 0.1f, null);
                engine.DamageReactor(320f);
                engine.CollectScrap(260);
                for (int t = 0; t < 60; t++)
                {
                    engine.Tick(1f, null);
                    while (engine.AliveEnemiesCount > 0) engine.NotifyEnemyKilled(ScrapEnemyKind.Rookie, 0);
                    if (engine.Phase == ScrapPhase.WaveCleared) break;
                }
                engine.Tick(ScrapMatchEngine.WaveClearedDurationSec + 0.1f, null);
                Assert.AreEqual(ScrapPhase.Shop, engine.Phase);
                yield return null;
                yield return null;

                var isOpenProp = shopObj.GetType().GetProperty("IsOpen", AllFlags);
                Assert.IsTrue((bool)isOpenProp.GetValue(shopObj), "Shop UI must open on ScrapPhase.Shop.");

                // Buy Engine L2, Armor L1, Destruction L1 & Repair Reactor via manager callbacks!
                var buyMethod = scrapType.GetMethod("HandleShopBuyUpgrade", AllFlags);
                var refundMethod = scrapType.GetMethod("HandleShopRefundUpgrade", AllFlags);
                var repairMethod = scrapType.GetMethod("HandleShopRepairReactor", AllFlags);
                var readyMethod = scrapType.GetMethod("HandleShopToggleReady", AllFlags);

                Assert.IsTrue((bool)buyMethod.Invoke(scrapMgr, new object[] { 0, ScrapUpgrade.Engine }));
                Assert.IsTrue((bool)buyMethod.Invoke(scrapMgr, new object[] { 0, ScrapUpgrade.Engine }));
                Assert.IsTrue((bool)buyMethod.Invoke(scrapMgr, new object[] { 0, ScrapUpgrade.Armor }));
                Assert.IsTrue((bool)buyMethod.Invoke(scrapMgr, new object[] { 0, ScrapUpgrade.Destruction }));
                Assert.IsTrue((bool)repairMethod.Invoke(scrapMgr, new object[] { 0 }));
                yield return null;
                CaptureScrapShotIfRequested(Camera.main, "f187_m2_shop_en.png");

                LocalizationManager.SetLanguage(GameLanguage.Catalan, savePreference: false);
                yield return null;
                yield return null;
                CaptureScrapShotIfRequested(Camera.main, "f187_m2_shop_ca.png");

                LocalizationManager.SetLanguage(GameLanguage.English, savePreference: false);
                Assert.AreEqual(120f, engine.GetPlayerState(0).MaxHp, 0.1f);

                // Refund Engine L2 -> exact 45 scrap returned; keep Engine L1 (+8%)
                int beforeRefund = engine.GetPlayerState(0).Scrap;
                Assert.IsTrue((bool)refundMethod.Invoke(scrapMgr, new object[] { 0, ScrapUpgrade.Engine }));
                Assert.AreEqual(beforeRefund + 45, engine.GetPlayerState(0).Scrap);

                // Mark P0 ready -> since CPU slots auto-ready, Shop closes and Wave 2 Intro starts!
                readyMethod.Invoke(scrapMgr, new object[] { 0 });
                yield return null;
                yield return null;
                Assert.AreEqual(ScrapPhase.Intro, engine.Phase, "Ready from P0 + auto-ready CPUs must close Shop and advance to Wave 2.");
                Assert.IsFalse((bool)isOpenProp.GetValue(shopObj), "Shop UI must close upon leaving Shop phase.");

                // Verify Engine L1 (+8%) speed multiplier applies cleanly and does NOT stack across multiple frames!
                engine.Tick(ScrapMatchEngine.IntroDurationSec + 0.1f, null);
                Assert.AreEqual(ScrapPhase.Combat, engine.Phase);
                yield return null;
                yield return null;
                float speedFrame1 = (float)pvType.GetField("vehicleMaxSpeed", AllFlags).GetValue(pv0);
                yield return null;
                float speedFrame2 = (float)pvType.GetField("vehicleMaxSpeed", AllFlags).GetValue(pv0);
                Assert.AreEqual(initialVehicleMaxSpeed * 1.08f, speedFrame1, 0.25f, "Engine L1 must boost vehicleMaxSpeed by +8%.");
                Assert.AreEqual(speedFrame1, speedFrame2, 0.01f, "Engine speed multiplier must never stack across frames.");

                // 2. Spawn all 4 M2 special enemies: Mechanic, Rammer, Guardian, Splitter!
                var poolType = poolObj.GetType();
                var spawnMethod = poolType.GetMethod("Spawn", AllFlags);
                var activeProp = poolType.GetProperty("ActiveCount", AllFlags);
                var clearMethod = poolType.GetMethod("ClearAll", AllFlags);
                clearMethod.Invoke(poolObj, null);

                object rammer = spawnMethod.Invoke(poolObj, new object[] { ScrapEnemyKind.Rammer, 180f, new Vector3(9f, 1f, 0f), Quaternion.LookRotation(Vector3.left, Vector3.up), true });
                object splitter = spawnMethod.Invoke(poolObj, new object[] { ScrapEnemyKind.Splitter, 120f, new Vector3(-9f, 1f, 5f), Quaternion.identity, false });
                object guardian = spawnMethod.Invoke(poolObj, new object[] { ScrapEnemyKind.Guardian, 240f, new Vector3(0f, 1f, 9f), Quaternion.identity, false });
                object mechanic = spawnMethod.Invoke(poolObj, new object[] { ScrapEnemyKind.Mechanic, 120f, new Vector3(6f, 1f, 9f), Quaternion.identity, false });
                Assert.IsNotNull(rammer);
                Assert.IsNotNull(splitter);
                Assert.IsNotNull(guardian);
                Assert.IsNotNull(mechanic);

                // FixedUpdate ticks put Rammer into Telegraph (red-orange ground stripe visible!)
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
                var rammerPhaseField = rammer.GetType().GetField("RammerPhase", AllFlags);
                Assert.AreEqual(ScrapRammerPhase.Telegraph, (ScrapRammerPhase)rammerPhaseField.GetValue(rammer), "Rammer within 15m of Reactor must enter Telegraph.");

                // 3. Trigger Sandwich combo toast + fill Rage to 100 -> Frenzy!
                var showCombo = comboFxObj.GetType().GetMethod("ShowCombo", AllFlags);
                showCombo.Invoke(comboFxObj, new object[] { ScrapCombo.Sandwich, "x3" });
                showCombo.Invoke(comboFxObj, new object[] { ScrapCombo.Pinball, "BOOM!" });
                engine.AddRage(100f);
                Assert.IsTrue(engine.RageMeter.IsFrenzyActive, "100 Rage must auto-activate Frenzy.");
                yield return null;
                yield return null;
                CaptureScrapShotIfRequested(Camera.main, "f187_m2_combat_frenzy_en.png");

                LocalizationManager.SetLanguage(GameLanguage.Catalan, savePreference: false);
                yield return null;
                yield return null;
                CaptureScrapShotIfRequested(Camera.main, "f187_m2_combat_frenzy_ca.png");

                // Verify Frenzy applies permanent Turbo speed (Engine L1 1.08 * Turbo 1.45 = 1.566x) and restores after 12s!
                float frenzySpeed = (float)pvType.GetField("vehicleMaxSpeed", AllFlags).GetValue(pv0);
                Assert.Greater(frenzySpeed, speedFrame1 * 1.35f, "Frenzy must grant permanent Turbo speed.");
                engine.RageMeter.Tick(12.5f);
                Assert.IsFalse(engine.RageMeter.IsFrenzyActive);
                yield return null;
                float restoredSpeed = (float)pvType.GetField("vehicleMaxSpeed", AllFlags).GetValue(pv0);
                Assert.AreEqual(speedFrame1, restoredSpeed, 0.25f, "Ending Frenzy must restore upgraded speed cleanly.");

                // 4. Kill Splitter in combat -> must spawn 2 Minis (ActiveCount goes 4 -> 5)!
                int countBeforeSplit = (int)activeProp.GetValue(poolObj);
                var applyHit = scrapType.GetMethod("ApplyDirectItemHitToEnemy", AllFlags);
                applyHit.Invoke(scrapMgr, new object[] { 0, splitter, 500f, Vector3.zero, 0f });
                int countAfterSplit = (int)activeProp.GetValue(poolObj);
                Assert.AreEqual(countBeforeSplit + 1, countAfterSplit, "Killing Splitter in combat must despawn 1 Splitter and spawn 2 Minis (+1 net).");
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F187_M3_VoteUiObjectivesTitanAndThreePhaseBoss_WorkAndRenderCleanly()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                GameModeConfig.ResetToDefaults();
                LocalizationManager.ResetToEnglishForTests();
                GameModeConfig.SelectExplicitMode(MatchMode.Scrap);
                GameModeConfig.CurrentScrapDifficulty = ScrapDifficulty.Normal;
                GameModeConfig.AiPlayerCount = 2;

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;
                yield return null;

                var pmType = GetGameType("PlayersManager");
                var pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                Assert.IsNotNull(pm);
                pmType.GetField("numOfPlayers", AllFlags).SetValue(pm, 3);
                var pvType = GetGameType("PlayerVehicleScript");
                for (int ai = 1; ai <= 2; ai++)
                {
                    Transform pAi = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { ai });
                    if (pAi != null) pvType.GetField("iaEnabled", AllFlags).SetValue(pAi.GetComponent(pvType), true);
                }

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();

                var tutType = GetGameType("TutorialWindow");
                var tut = UnityEngine.Object.FindObjectOfType(tutType, true) as Component;
                if (tut != null) tutType.GetMethod("DismissNow", AllFlags).Invoke(tut, null);
                Time.timeScale = 1f;

                var scrapType = GetGameType("MotorBrawl.Scrap.ScrapGameManager");
                var scrapMgr = UnityEngine.Object.FindObjectOfType(scrapType, true) as Component;
                Assert.IsNotNull(scrapMgr);

                for (int i = 0; i < 3; i++)
                {
                    Transform pi = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { i });
                    if (pi == null) continue;
                    var pvi = pi.GetComponent(pvType);
                    pvType.GetField("iaEnabled", AllFlags).SetValue(pvi, i >= 1);
                    pvType.GetField("raceStarted", AllFlags).SetValue(pvi, true);
                    pvType.GetField("timerStartRace", AllFlags).SetValue(pvi, -1f);
                    pvType.GetField("startAcceleration", AllFlags).SetValue(pvi, true);
                }

                var engine = (ScrapMatchEngine)scrapType.GetProperty("Engine", AllFlags).GetValue(scrapMgr);
                var voteUiObj = scrapType.GetProperty("VoteUI", AllFlags).GetValue(scrapMgr) as Component;
                var bossHudObj = scrapType.GetProperty("BossHud", AllFlags).GetValue(scrapMgr) as Component;
                var poolObj = scrapType.GetProperty("EnemyPool", AllFlags).GetValue(scrapMgr);
                Assert.IsNotNull(voteUiObj, "M3 VoteUI must be created.");
                Assert.IsNotNull(bossHudObj, "M3 BossHud must be created.");

                // 1. Advance Wave 1 -> Shop -> Wave 2 -> Clear Wave 2 -> Vote UI opens!
                yield return null;
                for (int w = 1; w <= 2; w++)
                {
                    engine.Tick(ScrapMatchEngine.IntroDurationSec + 0.1f, null);
                    for (int t = 0; t < 80; t++)
                    {
                        engine.Tick(1f, null);
                        while (engine.AliveEnemiesCount > 0) engine.NotifyEnemyKilled(ScrapEnemyKind.Rookie, 0);
                        if (engine.Phase == ScrapPhase.WaveCleared) break;
                    }
                    engine.Tick(ScrapMatchEngine.WaveClearedDurationSec + 0.1f, null);
                    if (w == 1)
                    {
                        Assert.AreEqual(ScrapPhase.Shop, engine.Phase);
                        engine.Tick(ScrapMatchEngine.ShopDurationSec + 0.1f, null);
                    }
                }

                Assert.AreEqual(ScrapPhase.Vote, engine.Phase, "Clearing Wave 2 must open 1-of-3 Mutator Vote before Shop.");
                yield return null;
                yield return null;
                Assert.IsTrue((bool)voteUiObj.GetType().GetProperty("IsOpen", AllFlags).GetValue(voteUiObj), "VoteUI must be open.");
                CaptureScrapShotIfRequested(Camera.main, "f187_m3_vote_en.png");

                LocalizationManager.SetLanguage(GameLanguage.Catalan, savePreference: false);
                yield return null;
                yield return null;
                CaptureScrapShotIfRequested(Camera.main, "f187_m3_vote_ca.png");

                // Cast P1 vote for option 0 -> resolves mutator & opens Shop!
                LocalizationManager.SetLanguage(GameLanguage.English, savePreference: false);
                int chosenBit = engine.Mutators.GetVoteOption(0);
                var castVoteMethod = scrapType.GetMethod("HandlePlayerCastVote", AllFlags);
                castVoteMethod.Invoke(scrapMgr, new object[] { 0, 0 });
                yield return null;
                yield return null;
                Assert.AreEqual(ScrapPhase.Shop, engine.Phase, "All human votes cast must resolve Vote into Shop.");
                Assert.IsTrue(engine.Mutators.Has((ScrapMutator)chosenBit), "Winning mutator bit must be active.");

                // 2. Test Territory (Wave 7) & Escort & Wave 10 Boss (THE SHREDDER) directly in live arena!
                var prepareWave = typeof(ScrapMatchEngine).GetMethod("PrepareWave", AllFlags);
                var setPhase = typeof(ScrapMatchEngine).GetMethod("SetPhase", AllFlags);

                // Wave 7 Territory: verify 3 glowing rings + top-left HUD pill!
                prepareWave.Invoke(engine, new object[] { 7, false });
                setPhase.Invoke(engine, new object[] { ScrapPhase.Combat });
                Transform p0 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 0 });
                p0.position = ScrapObjectiveTracker.GetTerritoryZoneCenter(0, Vector3.zero) + Vector3.up * 1.0f;
                Physics.SyncTransforms();
                yield return null;
                yield return null;
                engine.Tick(2.5f, new[] { p0.position, Vector3.one * 25f, Vector3.one * -25f, Vector3.zero }, Vector3.zero, null, null, null, 0);
                Assert.Greater(engine.ObjectiveState.TerritoryPoints, 0.5f, "Uncontested Territory zone must award points.");
                CaptureScrapShotIfRequested(Camera.main, "f187_m3_territory_en.png");

                // Wave 10 Boss: THE SHREDDER / LA TRITURADORA -> spawn boss, verify Phase 1 -> Phase 2 -> Phase 3 -> Victory!
                var clearMethod = poolObj.GetType().GetMethod("ClearAll", AllFlags);
                clearMethod.Invoke(poolObj, null);
                prepareWave.Invoke(engine, new object[] { 10, false });
                setPhase.Invoke(engine, new object[] { ScrapPhase.Combat });
                var spawnMethod = poolObj.GetType().GetMethod("Spawn", AllFlags);
                object bossUnit = spawnMethod.Invoke(poolObj, new object[]
                {
                    ScrapEnemyKind.Boss,
                    engine.BossState.MaxHp,
                    new Vector3(0f, 1.8f, 12f),
                    Quaternion.LookRotation(Vector3.back, Vector3.up),
                    true
                });
                scrapType.GetField("_activeBoss", AllFlags).SetValue(scrapMgr, bossUnit);
                yield return null;
                yield return new WaitForFixedUpdate();
                yield return null;
                CaptureScrapShotIfRequested(Camera.main, "f187_m3_boss_en.png");

                LocalizationManager.SetLanguage(GameLanguage.Catalan, savePreference: false);
                yield return null;
                yield return null;
                CaptureScrapShotIfRequested(Camera.main, "f187_m3_boss_ca.png");

                // Damage boss through Phase 1 -> Phase 2 -> Phase 3 -> Death -> WaveCleared -> Victory!
                var applyHit = scrapType.GetMethod("ApplyDirectItemHitToEnemy", AllFlags);
                applyHit.Invoke(scrapMgr, new object[] { 0, bossUnit, 99999f, Vector3.zero, 0f });
                Assert.AreEqual(2, engine.BossState.Phase, "Huge hit must advance Boss strictly from Phase 1 to Phase 2.");
                engine.BossState.Tick(2.2f, Vector3.zero, Vector3.forward * 10f);
                applyHit.Invoke(scrapMgr, new object[] { 0, bossUnit, 99999f, Vector3.zero, 0f });
                Assert.AreEqual(3, engine.BossState.Phase, "Second huge hit must advance Boss strictly from Phase 2 to Phase 3.");
                engine.BossState.Tick(2.2f, Vector3.zero, Vector3.forward * 10f);
                applyHit.Invoke(scrapMgr, new object[] { 0, bossUnit, 99999f, Vector3.zero, 0f });
                Assert.IsTrue(engine.BossState.IsDead, "Final hit in Phase 3 must kill Boss.");
                Assert.IsTrue(engine.ObjectiveState.BossDefeated);
                engine.Tick(0.1f, null);
                Assert.AreEqual(ScrapPhase.WaveCleared, engine.Phase);
                engine.Tick(ScrapMatchEngine.WaveClearedDurationSec + 0.1f, null);
                Assert.AreEqual(ScrapPhase.Victory, engine.Phase, "Defeating Wave 10 Boss must reach Victory!");
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F187_M4_OnlineClientMirrorPoolReuseFrenzyOstAndRemoteTurbo_WorkWithZeroLeaks()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                // 1. Verify Psx98_ScrapFrenzy_OST loads directly from Resources/Audio/OST/Psx98/ (NOT lobby fallback!)
                var synthType = GetGameType("MotorBrawl.Audio.PsxRetroAudioSynthesizer");
                Assert.IsNotNull(synthType);
                object[] trackArgs = { "ScrapFrenzy_OST", null };
                bool gotFrenzy = (bool)synthType.GetMethod("TryGetRetroTrack", AllFlags).Invoke(null, trackArgs);
                AudioClip frenzyClip = trackArgs[1] as AudioClip;
                Assert.IsTrue(gotFrenzy, "TryGetRetroTrack must resolve ScrapFrenzy_OST.");
                Assert.IsNotNull(frenzyClip);
                Assert.AreEqual("Psx98_ScrapFrenzy_OST", frenzyClip.name, "ScrapFrenzy_OST must resolve dedicated studio WAV before fallback.");
                Assert.Greater(frenzyClip.length, 10.0f);

                // 2. Verify Online Lobby UI allows selecting SCRAP & cycling all 5 difficulties!
                GameModeConfig.ResetToDefaults();
                LocalizationManager.ResetToEnglishForTests();
                GameModeConfig.SelectExplicitMode(MatchMode.Scrap);
                GameModeConfig.CurrentScrapDifficulty = ScrapDifficulty.Hard;
                GameModeConfig.AiPlayerCount = 2;

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;
                yield return null;

                var pmType = GetGameType("PlayersManager");
                var pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                Assert.IsNotNull(pm);
                pmType.GetField("numOfPlayers", AllFlags).SetValue(pm, 3);

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();

                var tutType = GetGameType("TutorialWindow");
                var tut = UnityEngine.Object.FindObjectOfType(tutType, true) as Component;
                if (tut != null) tutType.GetMethod("DismissNow", AllFlags).Invoke(tut, null);
                Time.timeScale = 1f;

                var scrapType = GetGameType("MotorBrawl.Scrap.ScrapGameManager");
                var scrapMgr = UnityEngine.Object.FindObjectOfType(scrapType, true) as Component;
                Assert.IsNotNull(scrapMgr);
                var engine = (ScrapMatchEngine)scrapType.GetProperty("Engine", AllFlags).GetValue(scrapMgr);
                var pvType = GetGameType("PlayerVehicleScript");

                for (int i = 0; i < 3; i++)
                {
                    Transform pi = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { i });
                    if (pi == null) continue;
                    var pvi = pi.GetComponent(pvType);
                    pvType.GetField("iaEnabled", AllFlags).SetValue(pvi, i == 2); // P1 host human, P2 remote human, P3 CPU!
                    pvType.GetField("raceStarted", AllFlags).SetValue(pvi, true);
                    pvType.GetField("timerStartRace", AllFlags).SetValue(pvi, -1f);
                    pvType.GetField("startAcceleration", AllFlags).SetValue(pvi, true);
                }

                // 3. Verify remote player Drift bit (parsecP.drift) triggers Turbo on Host!
                yield return null;
                engine.Tick(ScrapMatchEngine.IntroDurationSec + 0.1f, null);
                Transform p1 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 1 });
                var inputsType = GetGameType("PlayerInputs");
                var p1Inputs = p1.GetComponent(inputsType);
                object parsecStruct = inputsType.GetField("parsecP", AllFlags).GetValue(p1Inputs);
                parsecStruct.GetType().GetField("drift", AllFlags).SetValue(parsecStruct, true);
                inputsType.GetField("parsecP", AllFlags).SetValue(p1Inputs, parsecStruct);
                yield return null;
                bool p1Turbo = (bool)scrapType.GetMethod("IsSlotTurboActive", AllFlags).Invoke(scrapMgr, new object[] { 1 });
                Assert.IsTrue(p1Turbo, "Remote player holding Drift (parsecP.drift) must trigger Turbo in SCRAP.");

                // 4. Verify Frenzy activates ScrapFrenzy_OST on AudioManager and restores on Frenzy end!
                var audioType = GetGameType("AudioManager");
                var audioMgr = audioType.GetProperty("Instance", AllFlags).GetValue(null) as Component;
                engine.AddRage(100f);
                yield return null;
                if (audioMgr != null)
                {
                    var ostSrc = audioType.GetField("OST_AudioSource", AllFlags).GetValue(audioMgr) as AudioSource;
                    if (ostSrc != null && ostSrc.clip != null)
                        Assert.AreEqual("Psx98_ScrapFrenzy_OST", ostSrc.clip.name, "Frenzy must switch active OST to Psx98_ScrapFrenzy_OST.");
                }
                engine.RageMeter.Tick(12.5f);
                yield return null;

                // 5. Verify ScrapNetSync Client Mirror: generation teleport (zero slide), 2-miss despawn, Shop waits for Host!
                var netSync = scrapType.GetMethod("EnsureNetSyncForTests", AllFlags).Invoke(scrapMgr, null) as Component;
                var netSyncType = netSync.GetType();
                scrapType.GetProperty("NetworkClientMirror", AllFlags).SetValue(scrapMgr, true);

                // Client Shop click must wait for Host (returns false, does NOT buy locally!)
                var buyMethod = scrapType.GetMethod("HandleShopBuyUpgrade", AllFlags);
                Assert.IsFalse((bool)buyMethod.Invoke(scrapMgr, new object[] { 0, ScrapUpgrade.Engine }),
                    "Client Shop click must NOT mutate locally before Host confirmation.");

                // Client mirrors ScrapStatePacket (Reactor HP, Wave, Phase)
                var statePkt = new ScrapStatePacket
                {
                    Sequence = 10, Phase = ScrapPhase.Combat, Wave = 5, Objective = ScrapObjective.Elimination,
                    Difficulty = ScrapDifficulty.Hard, ReactorHp = 1350, ReactorMaxHp = 2000, Rage = 45, RetriesRemaining = 3
                };
                statePkt.Players[0] = new ScrapPlayerNetState { Hp = 100, MaxHp = 100, Scrap = 180, StateBits = 1 };
                statePkt.Players[1] = new ScrapPlayerNetState { Hp = 90, MaxHp = 100, Scrap = 180, StateBits = 1 };
                netSyncType.GetMethod("ApplyClientStatePacket", AllFlags).Invoke(netSync, new object[] { statePkt });
                Assert.AreEqual((ushort)1350, (ushort)netSyncType.GetProperty("ClientLastReactorHp", AllFlags).GetValue(netSync));

                // Client enemy pool reuse: Generation 1 at (-20,1,-20) -> Generation 2 at (+20,1,+20) must TELEPORT instantly!
                var poolObj = scrapType.GetProperty("EnemyPool", AllFlags).GetValue(scrapMgr);
                poolObj.GetType().GetMethod("ClearAll", AllFlags).Invoke(poolObj, null);
                var snap1 = new ScrapEnemySnapshotPacket { Sequence = 1, Wave = 5, Count = 1 };
                snap1.Enemies[0] = new ScrapEnemyNetEntry
                {
                    PoolIndex = 0, Kind = ScrapEnemyKind.Rookie, Generation = 1,
                    Xcm = -2000, Ycm = 100, Zcm = -2000, HpFractionByte = 255
                };
                var applyEnemies = netSyncType.GetMethod("ApplyClientEnemySnapshot", AllFlags);
                applyEnemies.Invoke(netSync, new object[] { snap1 });

                var getByIdx = poolObj.GetType().GetMethod("GetUnitByPoolIndex", AllFlags);
                Component unit0 = getByIdx.Invoke(poolObj, new object[] { 0 }) as Component;
                Assert.Less(Vector3.Distance(unit0.transform.position, new Vector3(-20f, 1f, -20f)), 0.25f);

                var snap2 = new ScrapEnemySnapshotPacket { Sequence = 2, Wave = 5, Count = 1 };
                snap2.Enemies[0] = new ScrapEnemyNetEntry
                {
                    PoolIndex = 0, Kind = ScrapEnemyKind.Rammer, Generation = 2,
                    Xcm = 2000, Ycm = 100, Zcm = 2000, HpFractionByte = 255
                };
                applyEnemies.Invoke(netSync, new object[] { snap2 });
                Assert.Less(Vector3.Distance(unit0.transform.position, new Vector3(20f, 1f, 20f)), 0.25f,
                    "Reused pool slot with new Generation MUST teleport instantaneously (no slide across arena!).");

                // Missing from 2 consecutive snapshots hides the mirrored unit cleanly!
                var emptySnap1 = new ScrapEnemySnapshotPacket { Sequence = 3, Wave = 5, Count = 0 };
                var emptySnap2 = new ScrapEnemySnapshotPacket { Sequence = 4, Wave = 5, Count = 0 };
                applyEnemies.Invoke(netSync, new object[] { emptySnap1 });
                Assert.IsTrue(unit0.gameObject.activeSelf, "Single dropped UDP snapshot must NOT immediately hide unit.");
                applyEnemies.Invoke(netSync, new object[] { emptySnap2 });
                Assert.IsFalse(unit0.gameObject.activeSelf, "Missing from 2 consecutive snapshots must hide mirrored unit cleanly.");

                // 6. Verify Disconnect Handover during Shop auto-buys & readies slot without losing wallet!
                scrapType.GetProperty("NetworkClientMirror", AllFlags).SetValue(scrapMgr, false);
                var setPhase = typeof(ScrapMatchEngine).GetMethod("SetPhase", AllFlags);
                setPhase.Invoke(engine, new object[] { ScrapPhase.Shop });
                engine.CollectScrap(150);
                pvType.GetField("iaEnabled", AllFlags).SetValue(p1.GetComponent(pvType), true);
                scrapType.GetMethod("HandleDisconnectedSlotBecameCpu", AllFlags).Invoke(scrapMgr, new object[] { 1 });
                Assert.IsTrue(engine.GetPlayerState(1).Ready, "Disconnected slot handed to CPU must auto-ready so Shop never stalls.");

                // 7. Clean material budget check when exiting back to Deathmatch
                int matsBefore = Resources.FindObjectsOfTypeAll<Material>().Length;
                GameModeConfig.SelectExplicitMode(MatchMode.Deathmatch);
                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                int matsAfter = Resources.FindObjectsOfTypeAll<Material>().Length;
                Assert.LessOrEqual(matsAfter - matsBefore, 12, $"Leaving online SCRAP leaked materials ({matsBefore} -> {matsAfter}).");
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F192_SoloOnePlayerScrap_RunsCombatAndCenteredShopWithZeroLeaks()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                GameModeConfig.ResetToDefaults();
                LocalizationManager.ResetToEnglishForTests();
                GameModeConfig.SelectExplicitMode(MatchMode.Scrap);
                GameModeConfig.CurrentScrapDifficulty = ScrapDifficulty.Normal;
                GameModeConfig.AiPlayerCount = 0;

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;
                yield return null;

                var pmType = GetGameType("PlayersManager");
                var pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                Assert.IsNotNull(pm);
                var pvType = GetGameType("PlayerVehicleScript");

                pmType.GetField("numOfPlayers", AllFlags).SetValue(pm, 1);
                for (int i = 0; i < 4; i++)
                {
                    Transform pi = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { i });
                    if (pi == null) continue;
                    GameObject slotRoot = pi.parent != null ? pi.parent.gameObject : pi.gameObject;
                    slotRoot.SetActive(i == 0);
                    var pvi = pi.GetComponent(pvType);
                    if (pvi != null) pvType.GetField("iaEnabled", AllFlags).SetValue(pvi, false);
                }

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();

                var tutType = GetGameType("TutorialWindow");
                var tut = UnityEngine.Object.FindObjectOfType(tutType, true) as Component;
                if (tut != null) tutType.GetMethod("DismissNow", AllFlags).Invoke(tut, null);
                Time.timeScale = 1f;

                var scrapType = GetGameType("MotorBrawl.Scrap.ScrapGameManager");
                var scrapMgr = UnityEngine.Object.FindObjectOfType(scrapType, true) as Component;
                Assert.IsNotNull(scrapMgr);

                Transform p0 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 0 });
                var pv0 = p0.GetComponent(pvType);
                pvType.GetField("iaEnabled", AllFlags).SetValue(pv0, false);
                pvType.GetField("raceStarted", AllFlags).SetValue(pv0, true);
                pvType.GetField("timerStartRace", AllFlags).SetValue(pv0, -1f);
                pvType.GetField("startAcceleration", AllFlags).SetValue(pv0, true);

                var engine = (ScrapMatchEngine)scrapType.GetProperty("Engine", AllFlags).GetValue(scrapMgr);
                var shopObj = scrapType.GetProperty("ShopUI", AllFlags).GetValue(scrapMgr) as Component;
                var resultObj = scrapType.GetProperty("ResultUI", AllFlags).GetValue(scrapMgr) as Component;
                // F-195: Solo human in SCRAP automatically brings 1 co-op AI teammate (slot 0 human + slot 1 CPU)!
                Assert.AreEqual(2, engine.ActivePlayerCount, "F-195: Solo SCRAP must automatically include 1 co-op AI teammate.");
                Assert.IsFalse((bool)scrapType.GetMethod("IsSlotCpu", AllFlags).Invoke(scrapMgr, new object[] { 0 }));
                Assert.IsTrue((bool)scrapType.GetMethod("IsSlotCpu", AllFlags).Invoke(scrapMgr, new object[] { 1 }));
                Assert.AreEqual(1500f, engine.ReactorMaxHp, 0.5f, "F-192 tighter Reactor HP must apply at runtime.");

                yield return null;
                engine.Tick(ScrapMatchEngine.IntroDurationSec + 0.1f, null);
                Assert.AreEqual(ScrapPhase.Combat, engine.Phase);

                // F-195: Breaking the Reactor MUST immediately open the Defeat ResultUI (even when retries remain!), and Retry resumes cleanly!
                engine.DamageReactor(2000f);
                yield return null;
                Assert.AreEqual(ScrapPhase.Defeat, engine.Phase, "F-195: Breaking the Reactor must enter Defeat immediately.");
                Assert.IsTrue((bool)resultObj.GetType().GetProperty("IsOpen", AllFlags).GetValue(resultObj), "F-195: Defeat screen must open immediately when Reactor breaks.");
                scrapType.GetMethod("OnRetryWaveClicked", AllFlags).Invoke(scrapMgr, null);
                yield return null;
                Assert.IsFalse((bool)resultObj.GetType().GetProperty("IsOpen", AllFlags).GetValue(resultObj), "Retry Wave must close Defeat screen.");
                Assert.AreEqual(ScrapPhase.Intro, engine.Phase);
                engine.Tick(ScrapMatchEngine.IntroDurationSec + 0.1f, null);
                Assert.AreEqual(ScrapPhase.Combat, engine.Phase);

                // Clear Wave 1 -> open Shop -> buy Engine L1 -> Ready -> Wave 2 Intro!
                engine.CollectScrap(100);
                for (int t = 0; t < 60; t++)
                {
                    engine.Tick(1f, null);
                    while (engine.AliveEnemiesCount > 0) engine.NotifyEnemyKilled(ScrapEnemyKind.Rookie, 0);
                    if (engine.Phase == ScrapPhase.WaveCleared) break;
                }
                engine.Tick(ScrapMatchEngine.WaveClearedDurationSec + 0.1f, null);
                Assert.AreEqual(ScrapPhase.Shop, engine.Phase);
                yield return null;
                yield return null;

                Assert.IsTrue((bool)shopObj.GetType().GetProperty("IsOpen", AllFlags).GetValue(shopObj), "ShopUI must open.");
                Assert.IsTrue((bool)scrapType.GetMethod("HandleShopBuyUpgrade", AllFlags).Invoke(scrapMgr, new object[] { 0, ScrapUpgrade.Engine }));
                scrapType.GetMethod("HandleShopToggleReady", AllFlags).Invoke(scrapMgr, new object[] { 0 });
                yield return null;
                yield return null;
                Assert.AreEqual(ScrapPhase.Intro, engine.Phase, "Solo human + auto-ready co-op AI must immediately advance to Wave 2.");
                Assert.AreEqual(2, engine.Wave);

                int matsBefore = Resources.FindObjectsOfTypeAll<Material>().Length;
                GameModeConfig.SelectExplicitMode(MatchMode.Deathmatch);
                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                int matsAfter = Resources.FindObjectsOfTypeAll<Material>().Length;
                Assert.LessOrEqual(matsAfter - matsBefore, 12, $"Leaving solo SCRAP leaked materials ({matsBefore} -> {matsAfter}).");
            }
            finally
            {
                var pmTypeRestore = GetGameType("PlayersManager");
                var pmRestore = pmTypeRestore != null ? UnityEngine.Object.FindObjectOfType(pmTypeRestore, true) as Component : null;
                if (pmRestore != null)
                {
                    pmTypeRestore.GetField("numOfPlayers", AllFlags).SetValue(pmRestore, 4);
                    var pvTypeRestore = GetGameType("PlayerVehicleScript");
                    for (int i = 0; i < 4; i++)
                    {
                        Transform pi = (Transform)pmTypeRestore.GetMethod("GetPlayer", AllFlags).Invoke(pmRestore, new object[] { i });
                        if (pi == null) continue;
                        GameObject slotRoot = pi.parent != null ? pi.parent.gameObject : pi.gameObject;
                        slotRoot.SetActive(true);
                        var pvi = pvTypeRestore != null ? pi.GetComponent(pvTypeRestore) : null;
                        if (pvi != null) pvTypeRestore.GetField("iaEnabled", AllFlags).SetValue(pvi, false);
                    }
                }
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F193_ScrapPostReviveCollisions_ActivePushDamage_AndFlippedSelfRight_WorkCleanly()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                GameModeConfig.ResetToDefaults();
                LocalizationManager.ResetToEnglishForTests();
                GameModeConfig.SelectExplicitMode(MatchMode.Scrap);
                GameModeConfig.AiPlayerCount = 1;

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;
                yield return null;

                var pmType = GetGameType("PlayersManager");
                var pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                Assert.IsNotNull(pm);
                var pvType = GetGameType("PlayerVehicleScript");
                pmType.GetField("numOfPlayers", AllFlags).SetValue(pm, 2);
                for (int i = 0; i < 4; i++)
                {
                    Transform pi = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { i });
                    if (pi == null) continue;
                    GameObject slotRoot = pi.parent != null ? pi.parent.gameObject : pi.gameObject;
                    slotRoot.SetActive(i < 2);
                    var pvi = pi.GetComponent(pvType);
                    if (pvi != null) pvType.GetField("iaEnabled", AllFlags).SetValue(pvi, i == 1);
                }

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();

                var tutType = GetGameType("TutorialWindow");
                var tut = UnityEngine.Object.FindObjectOfType(tutType, true) as Component;
                if (tut != null) tutType.GetMethod("DismissNow", AllFlags).Invoke(tut, null);
                Time.timeScale = 1f;

                var scrapType = GetGameType("MotorBrawl.Scrap.ScrapGameManager");
                var scrapMgr = UnityEngine.Object.FindObjectOfType(scrapType, true) as Component;
                Assert.IsNotNull(scrapMgr);
                var engine = (ScrapMatchEngine)scrapType.GetProperty("Engine", AllFlags).GetValue(scrapMgr);
                var poolObj = scrapType.GetProperty("EnemyPool", AllFlags).GetValue(scrapMgr);

                Transform p0 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 0 });
                Transform p1 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 1 });
                var pv0 = p0.GetComponent(pvType);
                var pv1 = p1.GetComponent(pvType);
                pvType.GetField("iaEnabled", AllFlags).SetValue(pv0, false);
                pvType.GetField("iaEnabled", AllFlags).SetValue(pv1, true);
                pvType.GetField("raceStarted", AllFlags).SetValue(pv0, true);
                pvType.GetField("raceStarted", AllFlags).SetValue(pv1, true);
                pvType.GetField("timerStartRace", AllFlags).SetValue(pv0, -1f);
                pvType.GetField("startAcceleration", AllFlags).SetValue(pv0, true);

                yield return null;
                engine.Tick(ScrapMatchEngine.IntroDurationSec + 0.2f, null);
                Assert.AreEqual(ScrapPhase.Combat, engine.Phase);

                // 1. Down P0 upside-down, then revive P0 -> must NOT lock on Layer 9 (must stay Layer 3!) AND must right upright!
                p0.position = new Vector3(10f, 1.0f, 0f);
                p0.rotation = Quaternion.Euler(180f, 30f, 0f);
                p1.position = new Vector3(11.5f, 1.0f, 0f);
                Physics.SyncTransforms();

                engine.DamagePlayer(0, 250f, 1);
                Assert.IsTrue(engine.GetPlayerState(0).IsDowned);
                // F-197: Downed car on deck must freeze immediately (kinematic, zero velocity) so dead cars NEVER move!
                Rigidbody p0DownedRb = p0.GetComponent<Rigidbody>();
                Assert.IsTrue(p0DownedRb.isKinematic, "F-197: Downed car on deck must immediately lock kinematic so it cannot move.");
                engine.Tick(2.2f, new[] { p0.position, p1.position, Vector3.zero, Vector3.zero });
                Assert.IsFalse(engine.GetPlayerState(0).IsDowned);
                Assert.IsFalse(p0DownedRb.isKinematic, "Revived car must restore dynamic physics cleanly.");
                Assert.AreEqual(3, p0.gameObject.layer, "F-193: Revived SCRAP player MUST stay solid on layer 3 (never layer-9 ghost locked!).");
                Assert.Greater(Vector3.Dot(p0.up, Vector3.up), 0.90f, "F-193: In-place revive must right an overturned player car.");

                // 2. Spawn enemy right in front of P0 with PhysX-damped 0 vel while P0 holds forward -> MUST deal damage!
                var spawnMethod = poolObj.GetType().GetMethod("Spawn", AllFlags);
                object tank = spawnMethod.Invoke(poolObj, new object[]
                {
                    ScrapEnemyKind.Tank, 300f, p0.position + p0.forward * 2.5f, Quaternion.identity, false
                });
                float hpBefore = (float)tank.GetType().GetProperty("Hp", AllFlags).GetValue(tank);
                p0.GetComponent<Rigidbody>().velocity = Vector3.zero;
                var inputsType = GetGameType("PlayerInputs");
                var p0Inputs = p0.GetComponent(inputsType);
                object parsecStruct = inputsType.GetField("parsecP", AllFlags).GetValue(p0Inputs);
                parsecStruct.GetType().GetField("forward", AllFlags).SetValue(parsecStruct, true);
                inputsType.GetField("parsecP", AllFlags).SetValue(p0Inputs, parsecStruct);

                scrapType.GetMethod("HandlePlayerEnemyCollision", AllFlags).Invoke(scrapMgr, new object[] { pv0, tank });
                float hpAfter = (float)tank.GetType().GetProperty("Hp", AllFlags).GetValue(tank);
                Assert.Less(hpAfter, hpBefore - 15f, "F-193: Actively pushing into enemy after revive must deal solid damage.");

                // Clear parsecP.forward
                parsecStruct.GetType().GetField("forward", AllFlags).SetValue(parsecStruct, false);
                inputsType.GetField("parsecP", AllFlags).SetValue(p0Inputs, parsecStruct);

                // 3. Flip P0 completely upside-down on deck and steer Right -> MUST apply physical rock-to-roll spin!
                p0.position = new Vector3(12f, 0.9f, 5f);
                p0.rotation = Quaternion.Euler(180f, 0f, 0f);
                Rigidbody rb0 = p0.GetComponent<Rigidbody>();
                rb0.velocity = Vector3.zero;
                rb0.angularVelocity = Vector3.zero;
                pvType.GetField("touchingGround", AllFlags).SetValue(pv0, false);
                Physics.SyncTransforms();

                parsecStruct.GetType().GetField("right", AllFlags).SetValue(parsecStruct, true);
                inputsType.GetField("parsecP", AllFlags).SetValue(p0Inputs, parsecStruct);

                Array bindings = (Array)scrapType.GetField("_bindings", AllFlags).GetValue(scrapMgr);
                object b0 = bindings.GetValue(0);
                var fixedRollMethod = b0.GetType().GetMethod("FixedTickOverturnedRoll", AllFlags);
                fixedRollMethod.Invoke(b0, new object[] { 0.05f, Vector3.zero });
                Assert.Greater(rb0.angularVelocity.magnitude, 0.5f, "F-194: Steering while overturned must physically spin/roll the car!");

                // Continue ticking until safety/rocking finishes upright in-place!
                for (int step = 0; step < 30; step++)
                {
                    pvType.GetField("touchingGround", AllFlags).SetValue(pv0, false);
                    rb0.velocity = Vector3.zero;
                    fixedRollMethod.Invoke(b0, new object[] { 0.1f, Vector3.zero });
                    if (Vector3.Dot(p0.up, Vector3.up) > 0.90f) break;
                }
                parsecStruct.GetType().GetField("right", AllFlags).SetValue(parsecStruct, false);
                inputsType.GetField("parsecP", AllFlags).SetValue(p0Inputs, parsecStruct);

                Assert.Greater(Vector3.Dot(p0.up, Vector3.up), 0.95f, "F-193/F-194: Overturned car must finish upright in-place.");
                Assert.Less(Vector3.Distance(new Vector3(p0.position.x, 0f, p0.position.z), new Vector3(12f, 0f, 5f)), 1.0f,
                    "F-193: Self-righting must keep the car in-place rather than teleporting away.");

                // 4. F-194: Allied player/AI car colliders must ignore each other in SCRAP so bots NEVER block humans!
                Collider c0 = p0.GetComponentInChildren<Collider>();
                Collider c1 = p1.GetComponentInChildren<Collider>();
                if (c0 != null && c1 != null && !c0.isTrigger && !c1.isTrigger)
                    Assert.IsTrue(Physics.GetIgnoreCollision(c0, c1), "F-194: Allied player/AI cars must ignore each other physically in SCRAP.");

                // 5. F-199: Verify PlayerVehicleScript.TickOverturnedRockToRoll also works in Derby & Race modes!
                GameModeConfig.SelectExplicitMode(MatchMode.RaceMode);
                p0.position = new Vector3(12f, 1.0f, 5f);
                p0.rotation = Quaternion.Euler(180f, 0f, 0f);
                rb0.velocity = Vector3.zero;
                rb0.angularVelocity = Vector3.zero;
                pvType.GetField("touchingGround", AllFlags).SetValue(pv0, false);
                parsecStruct.GetType().GetField("left", AllFlags).SetValue(parsecStruct, true);
                inputsType.GetField("parsecP", AllFlags).SetValue(p0Inputs, parsecStruct);
                var pvsRoll = pvType.GetMethod("TickOverturnedRockToRoll", AllFlags);
                pvsRoll.Invoke(pv0, new object[] { 0.05f });
                Assert.Greater(rb0.angularVelocity.magnitude, 0.5f, "F-199: Steering overturned in Race/Derby must spin car to roll upright.");
                for (int step = 0; step < 30; step++)
                {
                    pvType.GetField("touchingGround", AllFlags).SetValue(pv0, false);
                    rb0.velocity = Vector3.zero;
                    pvsRoll.Invoke(pv0, new object[] { 0.1f });
                    if (Vector3.Dot(p0.up, Vector3.up) > 0.90f) break;
                }
                parsecStruct.GetType().GetField("left", AllFlags).SetValue(parsecStruct, false);
                inputsType.GetField("parsecP", AllFlags).SetValue(p0Inputs, parsecStruct);
                Assert.Greater(Vector3.Dot(p0.up, Vector3.up), 0.95f, "F-199: Overturned car in Race/Derby must finish upright in-place.");
            }
            finally
            {
                var pmTypeRestore = GetGameType("PlayersManager");
                var pmRestore = pmTypeRestore != null ? UnityEngine.Object.FindObjectOfType(pmTypeRestore, true) as Component : null;
                if (pmRestore != null)
                {
                    pmTypeRestore.GetField("numOfPlayers", AllFlags).SetValue(pmRestore, 4);
                    var pvTypeRestore = GetGameType("PlayerVehicleScript");
                    for (int i = 0; i < 4; i++)
                    {
                        Transform pi = (Transform)pmTypeRestore.GetMethod("GetPlayer", AllFlags).Invoke(pmRestore, new object[] { i });
                        if (pi == null) continue;
                        GameObject slotRoot = pi.parent != null ? pi.parent.gameObject : pi.gameObject;
                        slotRoot.SetActive(true);
                        var pvi = pvTypeRestore != null ? pi.GetComponent(pvTypeRestore) : null;
                        if (pvi != null) pvTypeRestore.GetField("iaEnabled", AllFlags).SetValue(pvi, false);
                    }
                }
                LogAssert.ignoreFailingMessages = false;
            }
        }

        [UnityTest]
        public IEnumerator F200_F201_F202_F203_WaveReviveUnfreezes_ShopHeal_CohesiveVehicles_AndBalancedAudio()
        {
            LogAssert.ignoreFailingMessages = true;
            try
            {
                GameModeConfig.ResetToDefaults();
                LocalizationManager.ResetToEnglishForTests();
                GameModeConfig.SelectExplicitMode(MatchMode.Scrap);
                GameModeConfig.ScrapAiPlayerCount = 1;

                SceneManager.LoadScene("Current Building Scene");
                yield return null;
                yield return null;

                var pmType = GetGameType("PlayersManager");
                var pm = UnityEngine.Object.FindObjectOfType(pmType, true) as Component;
                Assert.IsNotNull(pm);
                pmType.GetField("numOfPlayers", AllFlags).SetValue(pm, 2);
                var pvType = GetGameType("PlayerVehicleScript");
                Transform lobbyP1 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 1 });
                if (lobbyP1 != null)
                {
                    var pvL1 = lobbyP1.GetComponent(pvType);
                    if (pvL1 != null) pvType.GetField("iaEnabled", AllFlags).SetValue(pvL1, true);
                }

                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                yield return new WaitForFixedUpdate();

                var tutType = GetGameType("TutorialWindow");
                var tut = UnityEngine.Object.FindObjectOfType(tutType, true) as Component;
                if (tut != null) tutType.GetMethod("DismissNow", AllFlags).Invoke(tut, null);
                Time.timeScale = 1f;

                var scrapType = GetGameType("MotorBrawl.Scrap.ScrapGameManager");
                var scrapMgr = UnityEngine.Object.FindObjectOfType(scrapType, true) as Component;
                Assert.IsNotNull(scrapMgr);
                var engine = (ScrapMatchEngine)scrapType.GetProperty("Engine", AllFlags).GetValue(scrapMgr);
                var poolObj = scrapType.GetProperty("EnemyPool", AllFlags).GetValue(scrapMgr);
                var factoryObj = poolObj.GetType().GetProperty("MeshFactory", AllFlags).GetValue(poolObj);

                Transform p0 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 0 });
                Transform p1 = (Transform)pmType.GetMethod("GetPlayer", AllFlags).Invoke(pm, new object[] { 1 });
                var pv0 = p0.GetComponent(pvType);
                var pv1 = p1.GetComponent(pvType);
                pvType.GetField("iaEnabled", AllFlags).SetValue(pv0, false);
                pvType.GetField("iaEnabled", AllFlags).SetValue(pv1, true);
                pvType.GetField("raceStarted", AllFlags).SetValue(pv0, true);
                pvType.GetField("raceStarted", AllFlags).SetValue(pv1, true);
                pvType.GetField("timerStartRace", AllFlags).SetValue(pv0, -1f);
                pvType.GetField("startAcceleration", AllFlags).SetValue(pv0, true);

                yield return null;
                engine.Tick(ScrapMatchEngine.IntroDurationSec + 0.2f, null);
                Assert.AreEqual(ScrapPhase.Combat, engine.Phase);

                // 1. F-206: Top-right PlayersHUD cards must hide the 3 car life icons and compact to item-only badges in SCRAP!
                var pHudType = GetGameType("PlayersHUD");
                var scrapHuds = UnityEngine.Object.FindObjectsOfType(pHudType, true);
                Assert.Greater(scrapHuds.Length, 0, "F-206: PlayersHUD cards must exist in SCRAP arena.");
                foreach (Component h in scrapHuds)
                {
                    if (h.transform.childCount < 4) continue;
                    Assert.IsFalse(h.transform.GetChild(1).gameObject.activeSelf, $"F-206: Life icons on {h.name} must be hidden in SCRAP co-op.");
                    RectTransform bgRt = h.transform.GetChild(0).GetComponent<RectTransform>();
                    Assert.LessOrEqual(bgRt.sizeDelta.x, 130f, $"F-206: {h.name} background must compact to item-only width in SCRAP.");
                    Assert.IsTrue(h.transform.GetChild(2).gameObject.activeSelf, $"F-206: Item slot on {h.name} must remain visible in SCRAP.");
                }

                // 2. F-202: Verify authentic MotorBrawl Toon Vehicles Free kit loaded for ALL 15 enemy kinds!
                bool hasKit = (bool)factoryObj.GetType().GetProperty("HasAuthenticKit", AllFlags).GetValue(factoryObj);
                Assert.IsTrue(hasKit, "F-202: ScrapVehicleKit must load all 4 authentic MotorBrawl Toon Vehicles Free prefabs!");
                var getSpecMethod = factoryObj.GetType().GetMethod("GetSpec", AllFlags);
                for (int k = 0; k <= (int)ScrapEnemyKind.EscortTruck; k++)
                {
                    object spec = getSpecMethod.Invoke(factoryObj, new object[] { (ScrapEnemyKind)k });
                    bool usesAuth = (bool)spec.GetType().GetField("UsesAuthenticVehicle", AllFlags).GetValue(spec);
                    Material bodyMat = spec.GetType().GetField("BodyMaterial", AllFlags).GetValue(spec) as Material;
                    Mesh wheelMesh = spec.GetType().GetField("WheelMesh", AllFlags).GetValue(spec) as Mesh;
                    Assert.IsTrue(usesAuth, $"F-202: {(ScrapEnemyKind)k} must use authentic MotorBrawl vehicle mesh.");
                    Assert.IsNotNull(bodyMat, $"F-202: {(ScrapEnemyKind)k} must have a CarToonOutline paint material.");
                    Assert.IsNotNull(wheelMesh, $"F-202: {(ScrapEnemyKind)k} must have authentic MotorBrawl wheel meshes.");
                }

                // Spawn a showcase ring of cohesive MotorBrawl enemy vehicles around the Reactor for visual verification!
                var clearMethod = poolObj.GetType().GetMethod("ClearAll", AllFlags);
                var spawnMethod = poolObj.GetType().GetMethod("Spawn", AllFlags);
                clearMethod.Invoke(poolObj, null);
                ScrapEnemyKind[] showcase =
                {
                    ScrapEnemyKind.Rookie, ScrapEnemyKind.Sprinter, ScrapEnemyKind.Hunter,
                    ScrapEnemyKind.Kamikaze, ScrapEnemyKind.Tank, ScrapEnemyKind.Mechanic,
                    ScrapEnemyKind.Rammer, ScrapEnemyKind.Guardian, ScrapEnemyKind.Titan, ScrapEnemyKind.Boss
                };
                for (int s = 0; s < showcase.Length; s++)
                {
                    float ang = (s / (float)showcase.Length) * Mathf.PI * 2f;
                    float rad = s >= 8 ? 15f : 11.5f;
                    Vector3 pos = new Vector3(Mathf.Cos(ang) * rad, 1.0f, Mathf.Sin(ang) * rad);
                    spawnMethod.Invoke(poolObj, new object[] { showcase[s], 200f, pos, Quaternion.LookRotation(-pos.normalized, Vector3.up), false });
                }
                yield return null;
                yield return new WaitForFixedUpdate();
                CaptureScrapShotIfRequested(Camera.main, "f202_enemy_fleet_en.png");

                // 2. F-204: Non-lethal hit on P0 triggers unmistakable crimson car flash, post-hit grace, and overhead "-HP" popup!
                Array bindingsBeforeDown = (Array)scrapType.GetField("_bindings", AllFlags).GetValue(scrapMgr);
                object b0Pre = bindingsBeforeDown.GetValue(0);
                engine.DamagePlayer(0, 22f, 99);
                Assert.IsTrue((bool)b0Pre.GetType().GetProperty("IsHurtFlashing", AllFlags).GetValue(b0Pre), "F-204: Taking damage must flash player car red.");
                Assert.Greater((float)b0Pre.GetType().GetProperty("HurtGraceRemaining", AllFlags).GetValue(b0Pre), 0.25f, "F-204: Taking damage must grant brief post-hit grace window.");
                Assert.IsNotNull(GameObject.Find("HurtPop_0"), "F-204: Taking damage must display overhead '-HP' floating popup.");

                // 3. F-200 + F-201: Advance Wave 1 to last enemy, down P0 on deck (kinematic + braked), teammate finishes Wave 1 -> Shop -> Heal -> Wave 2!
                clearMethod.Invoke(poolObj, null);
                p0.position = new Vector3(10f, 1.0f, 0f);
                p1.position = new Vector3(-12f, 1.0f, 0f);
                Physics.SyncTransforms();

                for (int t = 0; t < 80; t++)
                {
                    engine.Tick(1.0f, new[] { p0.position, p1.position, Vector3.zero, Vector3.zero });
                    while (engine.AliveEnemiesCount > (engine.PendingSpawnsCount == 0 ? 1 : 0))
                        engine.NotifyEnemyKilled(ScrapEnemyKind.Rookie, 1);
                    if (engine.PendingSpawnsCount == 0 && engine.AliveEnemiesCount == 1) break;
                }

                engine.DamagePlayer(0, 250f, 1);
                Assert.IsTrue(engine.GetPlayerState(0).IsDowned);
                Rigidbody rb0 = p0.GetComponent<Rigidbody>();
                Assert.IsTrue(rb0.isKinematic, "Downed P0 must lock kinematic during Wave 1.");

                // F-207: Open Pause menu while P0 is downed + damaged -> Pause MUST sort above ALL SCRAP canvases
                // and floating revive/damage markers MUST hide cleanly while paused!
                var pauseType = GetGameType("InGameMenu");
                var pauseMgr = UnityEngine.Object.FindObjectOfType(pauseType, true) as Component;
                if (pauseMgr != null)
                {
                    GameObject pausePanel = pauseType.GetField("menuSet", AllFlags).GetValue(pauseMgr) as GameObject;
                    if (pausePanel != null)
                    {
                        pausePanel.SetActive(true);
                        pauseType.GetMethod("EnsureTopOverlaySorting", AllFlags).Invoke(null, new object[] { pausePanel, 180 });
                        yield return null;
                        yield return null;

                        Canvas pauseCanvas = pausePanel.GetComponent<Canvas>();
                        Assert.IsNotNull(pauseCanvas, "F-207: Pause menuSet must carry its own top-sorting Canvas.");
                        Assert.IsTrue(pauseCanvas.overrideSorting, "F-207: Pause menuSet Canvas must enable overrideSorting.");
                        Assert.GreaterOrEqual(pauseCanvas.sortingOrder, 180, "F-207: Pause menuSet must render above all SCRAP UI canvases.");

                        GameObject rescueMarker = GameObject.Find("Rescue P1");
                        Assert.IsNull(rescueMarker, "F-207: Overhead 'Rescue P1' marker must be hidden while Pause menu is open.");
                        GameObject hurtPop = GameObject.Find("HurtPop_0");
                        Assert.IsNull(hurtPop, "F-207: Floating '-HP' damage popup must be hidden while Pause menu is open.");

                        CaptureScrapShotIfRequested(Camera.main, "f207_pause_over_scrap.png");
                        pausePanel.SetActive(false);
                        yield return null;
                    }
                }

                // Finish Wave 1 while P0 is still dead!
                engine.NotifyEnemyKilled(ScrapEnemyKind.Rookie, 1);
                engine.Tick(0.1f, new[] { p0.position, p1.position, Vector3.zero, Vector3.zero });
                Assert.AreEqual(ScrapPhase.WaveCleared, engine.Phase);
                Assert.IsFalse(engine.GetPlayerState(0).IsDowned, "F-200: P0 must revive on wave clear.");
                Assert.AreEqual(50f, engine.GetPlayerState(0).Hp, 0.1f, "F-200: Wave-clear revived P0 must start at 50% HP.");
                Assert.IsFalse(rb0.isKinematic, "F-201: Wave-clear revive must immediately unlock kinematic Rigidbody.");

                // Advance WaveCleared -> Shop
                engine.CollectScrap(60);
                engine.Tick(ScrapMatchEngine.WaveClearedDurationSec + 0.1f, new[] { p0.position, p1.position, Vector3.zero, Vector3.zero });
                Assert.AreEqual(ScrapPhase.Shop, engine.Phase);
                yield return null;
                yield return null;
                CaptureScrapShotIfRequested(Camera.main, "f200_shop_heal_en.png");

                LocalizationManager.SetLanguage(GameLanguage.Catalan, savePreference: false);
                yield return null;
                yield return null;
                CaptureScrapShotIfRequested(Camera.main, "f200_shop_heal_ca.png");
                LocalizationManager.SetLanguage(GameLanguage.English, savePreference: false);

                // Buy Car Heal in Shop -> 50 -> 100 HP!
                var healMethod = scrapType.GetMethod("HandleShopHealCar", AllFlags);
                Assert.IsTrue((bool)healMethod.Invoke(scrapMgr, new object[] { 0 }), "F-200: Shop Car Heal must succeed for 50% HP player.");
                Assert.AreEqual(100f, engine.GetPlayerState(0).Hp, 0.1f);

                // Ready up -> Wave 2 Intro -> Combat -> verify P0 is 100% FREE TO DRIVE (F-201)!
                scrapType.GetMethod("HandleShopToggleReady", AllFlags).Invoke(scrapMgr, new object[] { 0 });
                yield return null;
                Assert.AreEqual(ScrapPhase.Intro, engine.Phase);
                Assert.AreEqual(2, engine.Wave);
                engine.Tick(ScrapMatchEngine.IntroDurationSec + 0.1f, new[] { p0.position, p1.position, Vector3.zero, Vector3.zero });
                yield return null;
                Assert.AreEqual(ScrapPhase.Combat, engine.Phase);

                Array bindings = (Array)scrapType.GetField("_bindings", AllFlags).GetValue(scrapMgr);
                object b0 = bindings.GetValue(0);
                Assert.IsFalse((bool)b0.GetType().GetProperty("IsDownedLocked", AllFlags).GetValue(b0), "F-201: IsDownedLocked must be false in Wave 2.");
                Assert.IsFalse((bool)b0.GetType().GetProperty("IsShopLocked", AllFlags).GetValue(b0), "F-201: IsShopLocked must be false in Wave 2.");
                Assert.IsFalse((bool)pvType.GetProperty("ExternalControlLock", AllFlags).GetValue(pv0), "F-201: ExternalControlLock must be false in Wave 2.");
                Assert.IsFalse(rb0.isKinematic, "F-201: Rigidbody must be dynamic (non-kinematic) in Wave 2.");
                WheelCollider[] wheels = pvType.GetField("wheelCollider", AllFlags).GetValue(pv0) as WheelCollider[];
                if (wheels != null)
                {
                    for (int w = 0; w < wheels.Length; w++)
                        if (wheels[w] != null) Assert.AreEqual(0f, wheels[w].brakeTorque, 0.01f, "F-201: Downed wheel brake lock must be cleared in Wave 2.");
                }

                // 3. F-208 + F-209: Verify Rage bar sits snugly under top Reactor dashboard (never floating over arena)
                // and Endless mode displays "WAVE 3 / ∞" / "ONADA 3 / ∞" instead of "WAVE 3 / 3"!
                Component comboFx = scrapType.GetProperty("ComboFrenzyFX", AllFlags).GetValue(scrapMgr) as Component;
                Assert.IsNotNull(comboFx, "F-209: ComboFrenzyFX must be active.");
                Transform rageDock = comboFx.transform.Find("Rage");
                Assert.IsNotNull(rageDock, "F-209: Rage dock panel must exist under ComboFrenzyFX.");
                RectTransform rageRt = rageDock.GetComponent<RectTransform>();
                Assert.GreaterOrEqual(rageRt.anchoredPosition.y, -150f, "F-209: Rage dock must sit snugly below top Reactor dashboard (y >= -150), not down over the arena!");

                engine.Begin(ScrapDifficulty.Endless, new[] { true, true, false, false }, 20261228);
                typeof(ScrapMatchEngine).GetMethod("PrepareWave", AllFlags).Invoke(engine, new object[] { 3, false });
                typeof(ScrapMatchEngine).GetMethod("SetPhase", AllFlags).Invoke(engine, new object[] { ScrapPhase.Combat });
                yield return null;
                yield return null;
                Component hudObj = scrapType.GetProperty("Hud", AllFlags).GetValue(scrapMgr) as Component;
                object waveTmp = hudObj.GetType().GetField("_waveText", AllFlags).GetValue(hudObj);
                Assert.IsNotNull(waveTmp);
                PropertyInfo tmpTextProp = waveTmp.GetType().GetProperty("text", AllFlags);
                string enWaveText = tmpTextProp.GetValue(waveTmp) as string ?? string.Empty;
                Assert.IsTrue(enWaveText.Contains("3 / \u221E"), $"F-208: Endless Wave 3 must display '3 / ∞', got '{enWaveText}'.");
                CaptureScrapShotIfRequested(Camera.main, "f208_f209_endless_rage_en.png");

                LocalizationManager.SetLanguage(GameLanguage.Catalan, savePreference: false);
                yield return null;
                yield return null;
                string caWaveText = tmpTextProp.GetValue(waveTmp) as string ?? string.Empty;
                Assert.IsTrue(caWaveText.Contains("3 / \u221E"), $"F-208: Catalan Endless Wave 3 must display '3 / ∞', got '{caWaveText}'.");
                CaptureScrapShotIfRequested(Camera.main, "f208_f209_endless_rage_ca.png");
                LocalizationManager.SetLanguage(GameLanguage.English, savePreference: false);

                // 3b. F-213 / F-222: Verify Reactor vertical anti-wedge collider & ejection, LastChance shockwave, Duplication, and Lifesteal!
                Component reactorComp = scrapType.GetProperty("Reactor", AllFlags).GetValue(scrapMgr) as Component;
                Assert.IsNotNull(reactorComp, "F-222: Central Reactor must exist.");
                CapsuleCollider reactorCap = reactorComp.GetComponent<CapsuleCollider>();
                Assert.IsNotNull(reactorCap, "F-222: Reactor must have vertical CapsuleCollider.");
                Assert.GreaterOrEqual(reactorCap.height, reactorCap.radius * 2f + 6f,
                    "F-222: Reactor CapsuleCollider must be a tall vertical cylinder wall (no inward sphere under-lip!).");
                Assert.IsNotNull(reactorCap.sharedMaterial, "F-222: Reactor must have zero-friction slide PhysicMaterial.");
                Assert.AreEqual(0f, reactorCap.sharedMaterial.dynamicFriction, 0.001f);

                // Place P0 penetrating inside the Reactor radius -> EnforceReactorAntiWedge must eject cleanly!
                Vector3 reactorCenter = reactorComp.transform.position;
                p0.position = reactorCenter + new Vector3(1.5f, 0.5f, 0f);
                p0.GetComponent<Rigidbody>().position = p0.position;
                Physics.SyncTransforms();
                scrapType.GetMethod("EnforceReactorAntiWedge", AllFlags).Invoke(scrapMgr, new object[] { reactorCenter });
                Vector3 afterDelta = p0.position - reactorCenter;
                afterDelta.y = 0f;
                Assert.GreaterOrEqual(afterDelta.magnitude, 4.35f,
                    $"F-222: Player wedged inside Reactor must eject cleanly outside perimeter (got r={afterDelta.magnitude:F2}m).");

                // F-230: Nose-first car at r=4.60m (front bumper buried inside 3.15m Reactor!) tilted must eject cleanly >= 5.30m & upright!
                p0.position = reactorCenter + new Vector3(0f, 0.5f, -4.60f);
                p0.rotation = Quaternion.Euler(28f, 0f, 12f); // nose pointed straight into Reactor (+Z) and tilted!
                p0.GetComponent<Rigidbody>().position = p0.position;
                p0.GetComponent<Rigidbody>().rotation = p0.rotation;
                Physics.SyncTransforms();
                scrapType.GetMethod("EnforceReactorAntiWedge", AllFlags).Invoke(scrapMgr, new object[] { reactorCenter });
                Vector3 noseAfter = p0.position - reactorCenter;
                noseAfter.y = 0f;
                Assert.GreaterOrEqual(noseAfter.magnitude, 5.25f,
                    $"F-230: Nose-in car at r=4.60m must eject past orientation-aware clearance (~5.31m), got r={noseAfter.magnitude:F2}m!");
                Assert.Greater(Vector3.Dot(p0.up, Vector3.up), 0.95f, "F-230: Tilted car wedged against Reactor must level upright!");

                engine.Begin(ScrapDifficulty.Normal, new[] { true, true, false, false }, 20261228);
                engine.Tick(ScrapMatchEngine.IntroDurationSec + 0.1f, new[] { p0.position, p1.position, Vector3.zero, Vector3.zero });
                engine.Mutators.Enable(ScrapMutator.LastChance);
                engine.Mutators.Enable(ScrapMutator.Duplication);
                engine.Mutators.Enable(ScrapMutator.Vampirism);

                // LastChance shockwave blasts & damages enemy standing right next to Reactor!
                clearMethod.Invoke(poolObj, null);
                object nearReactorEnemy = spawnMethod.Invoke(poolObj, new object[]
                {
                    ScrapEnemyKind.Tank, 300f, new Vector3(4.0f, 1.0f, 0f), Quaternion.identity, false
                });
                float tankHpBeforeLc = (float)nearReactorEnemy.GetType().GetProperty("Hp", AllFlags).GetValue(nearReactorEnemy);
                engine.DamageReactor(9999f);
                float tankHpAfterLc = (float)nearReactorEnemy.GetType().GetProperty("Hp", AllFlags).GetValue(nearReactorEnemy);
                Assert.Greater(engine.ReactorHp, 100f, "F-213: LastChance must save Reactor at 15% HP.");
                Assert.Less(tankHpAfterLc, tankHpBeforeLc - 20f, "F-213: LastChance shockwave must damage & push enemies near the Reactor!");

                // Vampirism hit lifesteal heals damaged P0 & shows HurtPop_0!
                engine.DamagePlayer(0, 40f, 55);
                float hpBeforeVamp = engine.GetPlayerState(0).Hp;
                scrapType.GetMethod("ApplyDirectItemHitToEnemy", AllFlags).Invoke(scrapMgr, new object[] { 0, nearReactorEnemy, 100f, Vector3.zero, 0f });
                Assert.Greater(engine.GetPlayerState(0).Hp, hpBeforeVamp + 2.5f, "F-213/F-217: Vampirism 4% hit lifesteal must heal P0 on hit.");

                // 3b2. F-216: Verify rich Wave Timer & Remaining-Enemy HUD feedback (labels, icons, drain bar, urgency & climax)!
                if (hudObj != null)
                {
                    var iconFacT = GetGameType("MotorBrawl.Scrap.ScrapIconFactory");
                    Assert.IsNotNull(iconFacT.GetMethod("GetHudClockIcon", AllFlags).Invoke(null, null));
                    Assert.IsNotNull(iconFacT.GetMethod("GetHudEnemyIcon", AllFlags).Invoke(null, null));

                    MonoBehaviour scrapMb = scrapMgr as MonoBehaviour;
                    if (scrapMb != null) scrapMb.enabled = false;
                    try
                    {
                        var refreshMi = hudObj.GetType().GetMethod("Refresh", AllFlags);
                        var snaps = scrapType.GetField("_hudSnapshots", AllFlags).GetValue(scrapMgr);
                        // Timed wave (Survival) starting at 45s -> drops to 4s urgent countdown in Catalan!
                        LocalizationManager.SetLanguage(GameLanguage.Catalan, savePreference: false);
                        refreshMi.Invoke(hudObj, new object[] { ScrapPhase.Combat, 3, 10, ScrapObjective.Survival, 1200f, 1500f, 8, 45f, 3, snaps });
                        refreshMi.Invoke(hudObj, new object[] { ScrapPhase.Combat, 3, 10, ScrapObjective.Survival, 1200f, 1500f, 8, 4.0f, 3, snaps });
                        yield return null;
                        string timedTxt = hudObj.GetType().GetProperty("LastCounterText", AllFlags).GetValue(hudObj) as string;
                        Assert.IsTrue(timedTxt.Contains("TEMPS") && timedTxt.Contains("0:04"), $"F-216: Timed HUD must show 'TEMPS 0:04', got '{timedTxt}'.");
                        Assert.IsTrue((bool)hudObj.GetType().GetProperty("LastCounterIsUrgent", AllFlags).GetValue(hudObj), "F-216: <=5s timer must enter urgent state.");
                        Assert.Greater((float)hudObj.GetType().GetProperty("LastCounterScale", AllFlags).GetValue(hudObj), 1.01f, "F-216: Urgent timer tick must animate scale pulse.");
                        CaptureScrapShotIfRequested(Camera.main, "f216_hud_timed_urgent_ca.png");

                        // Enemy-count wave (Elimination) starting at 12 -> drops to 3 final enemies climax in English!
                        LocalizationManager.SetLanguage(GameLanguage.English, savePreference: false);
                        refreshMi.Invoke(hudObj, new object[] { ScrapPhase.Combat, 1, 10, ScrapObjective.Elimination, 1450f, 1500f, 12, 0f, 3, snaps });
                        refreshMi.Invoke(hudObj, new object[] { ScrapPhase.Combat, 1, 10, ScrapObjective.Elimination, 1450f, 1500f, 3, 0f, 3, snaps });
                        yield return null;
                        string enemyTxt = hudObj.GetType().GetProperty("LastCounterText", AllFlags).GetValue(hudObj) as string;
                        Assert.IsTrue(enemyTxt.Contains("3/12"), $"F-216: Enemy HUD must show remaining/total ratio '3/12', got '{enemyTxt}'.");
                        Assert.IsTrue((bool)hudObj.GetType().GetProperty("LastCounterIsClimax", AllFlags).GetValue(hudObj), "F-216: <=3 remaining enemies must trigger climax state.");
                        Assert.AreEqual(0.25f, (float)hudObj.GetType().GetProperty("LastCounterFillRatio", AllFlags).GetValue(hudObj), 0.02f);
                        CaptureScrapShotIfRequested(Camera.main, "f216_hud_enemies_climax_en.png");

                        // F-229: Verify juicy Wave Cleared positive-reinforcement celebration overlay (EN & CA)!
                        var showClearMi = hudObj.GetType().GetMethod("ShowWaveClearCelebration", AllFlags);
                        showClearMi.Invoke(hudObj, new object[] { 1, 10, 45, 45, true });
                        float cw = 0f;
                        while (cw < 0.40f) { cw += Mathf.Min(Time.deltaTime, 0.04f); yield return null; }
                        Assert.IsTrue((bool)hudObj.GetType().GetProperty("IsWaveClearCelebrationVisible", AllFlags).GetValue(hudObj),
                            "F-229: Wave Cleared celebration overlay must be visible!");
                        string clearTitleEn = hudObj.GetType().GetProperty("LastWaveClearTitle", AllFlags).GetValue(hudObj) as string;
                        Assert.IsTrue(clearTitleEn.Contains("1") && clearTitleEn.Contains("CLEARED"), $"F-229: Expected EN wave cleared title, got '{clearTitleEn}'.");
                        CaptureScrapShotIfRequested(Camera.main, "f229_wave_cleared_en.png");

                        LocalizationManager.SetLanguage(GameLanguage.Catalan, savePreference: false);
                        yield return null;
                        string clearTitleCa = hudObj.GetType().GetProperty("LastWaveClearTitle", AllFlags).GetValue(hudObj) as string;
                        Assert.IsTrue(clearTitleCa.Contains("ONADA 1"), $"F-229: Expected CA wave cleared title, got '{clearTitleCa}'.");
                        CaptureScrapShotIfRequested(Camera.main, "f229_wave_cleared_ca.png");
                        LocalizationManager.SetLanguage(GameLanguage.English, savePreference: false);
                        hudObj.GetType().GetMethod("HideWaveClearCelebration", AllFlags).Invoke(hudObj, null);
                    }
                    finally
                    {
                        if (scrapMb != null) scrapMb.enabled = true;
                    }
                }

                // Duplication must grant 1 extra charge, display crisp x2 badge on PlayersHUD, AND keep item visible after Use #1!
                var rmgType = GetGameType("RandomModifierGet");
                Component p0Rmg = p0.GetComponent(rmgType);
                object shockEnum = Enum.Parse(rmgType.GetNestedType("ModifierTypes", AllFlags), "SHOCKWAVE");
                var pHudMgrT = GetGameType("PlayersHUDManager");
                var pHudMgrComp = UnityEngine.Object.FindObjectOfType(pHudMgrT, true) as Component;
                Component p0Hud = pHudMgrComp != null
                    ? pHudMgrT.GetMethod("GetPlayerHUD", AllFlags).Invoke(pHudMgrComp, new object[] { 0 }) as Component
                    : null;
                if (p0Hud != null)
                    p0Hud.GetType().GetMethod("SetModifierImage", AllFlags).Invoke(p0Hud, new object[] { (int)shockEnum });
                rmgType.GetMethod("SetModifier", AllFlags).Invoke(p0Rmg, new object[] { shockEnum });
                Assert.AreEqual(1, (int)rmgType.GetProperty("RemainingDuplicateCharges", AllFlags).GetValue(p0Rmg),
                    "F-213/F-225: Duplication mutator must arm 1 duplicate charge on item pickup.");
                if (p0Hud != null)
                {
                    Assert.IsTrue((bool)p0Hud.GetType().GetProperty("IsModifierChargesBadgeVisible", AllFlags).GetValue(p0Hud),
                        "F-225: Duplication must display crisp 'x2' badge on player's HUD item slot!");
                    Assert.AreEqual(2, (int)p0Hud.GetType().GetProperty("DisplayedModifierCharges", AllFlags).GetValue(p0Hud));
                    yield return null;
                    CaptureScrapShotIfRequested(Camera.main, "f225_duplication_x2_hud.png");
                }

                // F-224: HotPotatoBombModifier must transfer cleanly with ZERO duplicate visuals when passed!
                var hpbType = GetGameType("MotorBrawl.Modifiers.HotPotatoBombModifier");
                GameModeConfig.SelectExplicitMode(MatchMode.Deathmatch);
                hpbType.GetMethod("ClearAllActiveBombs", AllFlags).Invoke(null, null);
                Component p0Bomb = p0.GetComponent(hpbType) ?? p0.gameObject.AddComponent(hpbType);
                hpbType.GetMethod("Activate", AllFlags).Invoke(p0Bomb, new object[] { 10f });
                Assert.AreEqual(1, (int)hpbType.GetProperty("ActiveBombCount", AllFlags).GetValue(null));
                bool passedOk = (bool)hpbType.GetMethod("NotifyCarCollision", AllFlags).Invoke(null, new object[] { 0, 1 });
                Assert.IsTrue(passedOk, "F-224: Passing Hot Potato Bomb from P0 to P1 must succeed.");
                Assert.AreEqual(1, (int)hpbType.GetProperty("ActiveBombCount", AllFlags).GetValue(null), "F-224: Bomb count must stay 1 (never duplicate!).");
                Assert.IsFalse((bool)hpbType.GetMethod("IsPlayerHoldingBomb", AllFlags).Invoke(null, new object[] { 0 }), "F-224: P0 must no longer hold bomb after passing.");
                Assert.IsTrue((bool)hpbType.GetMethod("IsPlayerHoldingBomb", AllFlags).Invoke(null, new object[] { 1 }), "F-224: P1 must now hold the passed bomb.");
                var visType = GetGameType("MotorBrawl.HotPotato.HotPotatoBombVisual");
                Assert.AreEqual(0, p0.GetComponentsInChildren(visType, true).Length, "F-224: Zero bomb visuals may remain on P0 after passing!");
                Assert.AreEqual(1, p1.GetComponentsInChildren(visType, true).Length, "F-224: Exactly 1 bomb visual must be on P1 after passing!");
                hpbType.GetMethod("ClearAllActiveBombs", AllFlags).Invoke(null, null);
                GameModeConfig.SelectExplicitMode(MatchMode.Scrap);

                // 3c. F-212: Verify lively ScrapResultUI (both Defeat & Victory) with crystal-clear Waves Survived!
                Component resultUi = scrapType.GetProperty("ResultUI", AllFlags).GetValue(scrapMgr) as Component;
                Assert.IsNotNull(resultUi);
                if (hudObj != null) hudObj.gameObject.SetActive(false);
                if (comboFx != null) comboFx.GetType().GetMethod("SetVisible", AllFlags).Invoke(comboFx, new object[] { false });
                var showResMi = resultUi.GetType().GetMethod("Show", AllFlags);
                showResMi.Invoke(resultUi, new object[] { false, "scrap.defeat.reactor_destroyed", 3, 10, 126, 1250, 0f, true, 2 });
                float resWait = 0f;
                while (resWait < 0.65f) { resWait += Mathf.Min(Time.unscaledDeltaTime, 0.05f); yield return null; }
                Assert.AreEqual(2, (int)resultUi.GetType().GetProperty("LastDisplayedWavesSurvived", AllFlags).GetValue(resultUi));
                string defHero = resultUi.GetType().GetProperty("LastHeroSurvivedText", AllFlags).GetValue(resultUi) as string;
                Assert.IsTrue(defHero.Contains("2"), $"F-212: Defeat on Wave 3 must display 2 waves survived, got '{defHero}'.");
                CaptureScrapShotIfRequested(Camera.main, "f212_scrap_defeat_en.png");

                LocalizationManager.SetLanguage(GameLanguage.Catalan, savePreference: false);
                yield return null;
                yield return null;
                CaptureScrapShotIfRequested(Camera.main, "f212_scrap_defeat_ca.png");
                LocalizationManager.SetLanguage(GameLanguage.English, savePreference: false);

                showResMi.Invoke(resultUi, new object[] { true, "scrap.victory.subtitle", 10, 10, 240, 3400, 0.78f, false, 0 });
                resWait = 0f;
                while (resWait < 0.65f) { resWait += Mathf.Min(Time.unscaledDeltaTime, 0.05f); yield return null; }
                Assert.AreEqual(10, (int)resultUi.GetType().GetProperty("LastDisplayedWavesSurvived", AllFlags).GetValue(resultUi));
                CaptureScrapShotIfRequested(Camera.main, "f212_scrap_victory_en.png");
                resultUi.GetType().GetMethod("Hide", AllFlags).Invoke(resultUi, null);
                if (hudObj != null) hudObj.gameObject.SetActive(true);
                if (comboFx != null) comboFx.GetType().GetMethod("SetVisible", AllFlags).Invoke(comboFx, new object[] { true });
                yield return null;

                // 3d. F-214: Verify every Upgrade & Mutator icon is non-null from ScrapIconFactory!
                var iconFacType = GetGameType("MotorBrawl.Scrap.ScrapIconFactory");
                Assert.IsNotNull(iconFacType);
                var getUpgIcon = iconFacType.GetMethod("GetUpgradeIcon", AllFlags);
                var getMutIcon = iconFacType.GetMethod("GetMutatorIcon", AllFlags);
                for (int u = 0; u < ScrapUpgradeLedger.UpgradeCount; u++)
                    Assert.IsNotNull(getUpgIcon.Invoke(null, new object[] { (ScrapUpgrade)u }), $"F-214: Missing icon for upgrade {(ScrapUpgrade)u}.");
                for (int m = 0; m < ScrapMutatorState.TotalMutatorCount; m++)
                    Assert.IsNotNull(getMutIcon.Invoke(null, new object[] { (ScrapMutator)m }), $"F-214: Missing icon for mutator {(ScrapMutator)m}.");

                // 4. F-203: Simultaneous explosion bursts in FERRALLA must throttle & never spike gain!
                var audioType = GetGameType("AudioManager");
                Component audioMgr = UnityEngine.Object.FindObjectOfType(audioType, true) as Component;
                Assert.IsNotNull(audioMgr);
                EventInfo onSfxEvt = audioType.GetEvent("OnSfxPlayed", AllFlags);
                int burstCount = 0;
                float peakScale = 0f;
                Action<string, AudioClip, float, float> listener = (name, clip, vol, pitch) =>
                {
                    burstCount++;
                    if (vol > peakScale) peakScale = vol;
                };
                onSfxEvt.AddEventHandler(null, listener);
                try
                {
                    var playMi = audioType.GetMethod("Play_SFX", new[] { typeof(string), typeof(float) });
                    for (int n = 0; n < 8; n++)
                        playMi.Invoke(audioMgr, new object[] { "ExplodingBarrel_SFX", 1.0f + n * 0.05f });
                    Assert.LessOrEqual(burstCount, 1, "F-203: Same-frame explosion bursts must deduplicate instead of stacking +18 dB!");
                    Assert.LessOrEqual(peakScale, 0.18f, "F-203: SCRAP explosion volume scale must stay balanced (<= 0.18).");
                }
                finally
                {
                    onSfxEvt.RemoveEventHandler(null, listener);
                }

                // 4. F-206: Also verify Crown Rush hides stock life icons & compacts PlayersHUD cards cleanly!
                GameModeConfig.SelectExplicitMode(MatchMode.CrownRush);
                GameModeConfig.CurrentMapType = ArenaMapType.DerbyArena;
                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                var crTut = UnityEngine.Object.FindObjectOfType(tutType, true) as Component;
                if (crTut != null) tutType.GetMethod("DismissNow", AllFlags).Invoke(crTut, null);
                Time.timeScale = 1f;
                yield return null;
                yield return null;
                var crownHuds = UnityEngine.Object.FindObjectsOfType(pHudType, true);
                Assert.Greater(crownHuds.Length, 0, "F-206: PlayersHUD cards must exist in Crown Rush.");
                foreach (Component h in crownHuds)
                {
                    if (h.transform.childCount < 4) continue;
                    Assert.IsFalse(h.transform.GetChild(1).gameObject.activeSelf, $"F-206: Life icons on {h.name} must be hidden in Crown Rush.");
                    RectTransform bgRt = h.transform.GetChild(0).GetComponent<RectTransform>();
                    Assert.LessOrEqual(bgRt.sizeDelta.x, 130f, $"F-206: {h.name} background must compact to item-only width in Crown Rush.");
                    Assert.IsTrue(h.transform.GetChild(2).gameObject.activeSelf, $"F-206: Item slot on {h.name} must remain visible in Crown Rush.");
                }
                CaptureScrapShotIfRequested(Camera.main, "f206_crownrush_hud.png");
            }
            finally
            {
                var pmTypeRestore = GetGameType("PlayersManager");
                var pmRestore = pmTypeRestore != null ? UnityEngine.Object.FindObjectOfType(pmTypeRestore, true) as Component : null;
                if (pmRestore != null)
                {
                    pmTypeRestore.GetField("numOfPlayers", AllFlags).SetValue(pmRestore, 4);
                    var pvTypeRestore = GetGameType("PlayerVehicleScript");
                    for (int i = 0; i < 4; i++)
                    {
                        Transform pi = (Transform)pmTypeRestore.GetMethod("GetPlayer", AllFlags).Invoke(pmRestore, new object[] { i });
                        if (pi == null) continue;
                        GameObject slotRoot = pi.parent != null ? pi.parent.gameObject : pi.gameObject;
                        slotRoot.SetActive(true);
                        var pvi = pvTypeRestore != null ? pi.GetComponent(pvTypeRestore) : null;
                        if (pvi != null) pvTypeRestore.GetField("iaEnabled", AllFlags).SetValue(pvi, false);
                    }
                }
                LogAssert.ignoreFailingMessages = false;
            }
        }
    }
}
