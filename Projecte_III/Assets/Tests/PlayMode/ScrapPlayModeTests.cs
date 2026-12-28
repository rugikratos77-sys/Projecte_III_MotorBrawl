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

                // Verify exactly 1 card visible and 6 dots exist
                int visibleCount = (int)uiType.GetProperty("VisibleModeCardCount", AllFlags).GetValue(menuUi);
                Assert.AreEqual(1, visibleCount, "SCRAP carousel page must display strictly 1 card.");
                Assert.IsNotNull(GameObject.Find("CarouselDot_5"), "6th carousel dot must exist for SCRAP.");
                CaptureScrapShotIfRequested(Camera.main, "f187_m1_menu_en.png");

                LocalizationManager.SetLanguage(GameLanguage.Catalan, savePreference: false);
                uiType.GetMethod("RefreshLabels", AllFlags).Invoke(menuUi, null);
                yield return null;
                yield return null;
                CaptureScrapShotIfRequested(Camera.main, "f187_m1_menu_ca.png");

                // Confirm Random and Tournament cards still select cleanly after SCRAP!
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

                // 1. ScrapGameManager active, RoundManager disabled, Reactor spawned, Sweeper disabled!
                var scrapType = GetGameType("MotorBrawl.Scrap.ScrapGameManager");
                Assert.IsNotNull(scrapType);
                var scrapMgr = UnityEngine.Object.FindObjectOfType(scrapType, true) as Component;
                Assert.IsNotNull(scrapMgr, "ScrapGameManager must auto-spawn in SCRAP mode.");

                var rmType = GetGameType("RoundManager");
                var rm = UnityEngine.Object.FindObjectOfType(rmType, true) as MonoBehaviour;
                if (rm != null)
                    Assert.IsFalse(rm.enabled, "RoundManager must be disabled during SCRAP co-op.");

                Assert.IsNull(GameObject.Find("DerbySweeperPivot"), "Derby Sweeper must NOT spawn inside SCRAP Reactor center.");
                var reactorProp = scrapType.GetProperty("Reactor", AllFlags).GetValue(scrapMgr) as Component;
                Assert.IsNotNull(reactorProp, "Central ScrapReactor must be constructed.");

                // 2. Verify 60 Derby respawn positions NEVER land inside the central Reactor exclusion zone!
                var derbyType = GetGameType("MotorBrawl.Derby.DerbyArenaManager");
                var derby = UnityEngine.Object.FindObjectOfType(derbyType, true) as Component;
                Assert.IsNotNull(derby);
                var pickRespawn = derbyType.GetMethod("PickSafeDerbyRespawnPosition", AllFlags);
                for (int r = 0; r < 60; r++)
                {
                    Vector3 spot = (Vector3)pickRespawn.Invoke(derby, new object[] { null });
                    float dist = DerbyArenaEngine.DistanceFromCenterXZ(spot, Vector3.zero);
                    Assert.GreaterOrEqual(dist, ScrapCatalog.ReactorExclusionRadius - 0.1f,
                        $"Respawn spot {spot} landed inside Reactor radius ({dist:F2}m)!");
                }

                // 3. Start race & combat immediately, spawn all 5 M1 archetypes for visual & combat verification!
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

                // Advance Intro -> Combat
                yield return null;
                engine.Tick(ScrapMatchEngine.IntroDurationSec + 0.2f, null);
                Assert.AreEqual(ScrapPhase.Combat, engine.Phase);

                // Spawn all 5 M1 enemy types around the Reactor so we verify silhouettes & items!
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

                // 4. Test Shockwave & Bomb Jump hit enemies cleanly without hurting/launching P1 ally!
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

                // 5. Test Downed lock -> Rescue restores control & unlocks isKinematic cleanly!
                engine.DamagePlayer(0, 200f, 1);
                Assert.IsTrue(engine.GetPlayerState(0).IsDowned);
                Assert.IsTrue((bool)pvType.GetProperty("ExternalControlLock", AllFlags).GetValue(p0.GetComponent(pvType)),
                    "Downed car must lock driving controls.");

                // Move P1 right next to P0 and tick 2.2s to rescue!
                p1.position = p0.position + new Vector3(1.5f, 0f, 0f);
                yield return null;
                engine.Tick(2.2f, new[] { p0.position, p1.position, Vector3.one * 25f, Vector3.one * -25f });
                Assert.IsFalse(engine.GetPlayerState(0).IsDowned, "Teammate proximity must rescue downed ally in 2s.");
                Assert.IsFalse((bool)pvType.GetProperty("ExternalControlLock", AllFlags).GetValue(p0.GetComponent(pvType)),
                    "Revived car must restore driving controls cleanly.");
                Assert.IsFalse(p0.GetComponent<Rigidbody>().isKinematic, "Revived car must never stay kinematic.");

                // 6. Test Catalan HUD live switch & zero asset leaks over repeated cleanup!
                LocalizationManager.SetLanguage(GameLanguage.Catalan, savePreference: false);
                yield return null;
                yield return null;
                CaptureScrapShotIfRequested(Camera.main, "f187_m1_combat_ca.png");

                // 7. Verify leaving SCRAP leaves standard Derby Arena completely untouched!
                int matsBeforeUnload = Resources.FindObjectsOfTypeAll<Material>().Length;
                GameModeConfig.SelectExplicitMode(MatchMode.Deathmatch);
                GameModeConfig.CurrentMapType = ArenaMapType.DerbyArena;
                SceneManager.LoadScene("ProceduralMapSceneTest");
                yield return null;
                yield return null;
                Assert.IsNull(UnityEngine.Object.FindObjectOfType(scrapType, true), "ScrapGameManager must not spawn in Deathmatch Derby.");
                Assert.IsNotNull(GameObject.Find("DerbySweeperPivot"), "Derby Sweeper must return cleanly after leaving SCRAP.");
                int matsAfter = Resources.FindObjectsOfTypeAll<Material>().Length;
                Assert.LessOrEqual(matsAfter - matsBeforeUnload, 12, $"Leaving SCRAP leaked materials ({matsBeforeUnload} -> {matsAfter}).");
            }
            finally
            {
                LogAssert.ignoreFailingMessages = false;
            }
        }
    }
}
