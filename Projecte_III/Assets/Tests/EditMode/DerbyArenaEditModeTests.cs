using MotorBrawl.Core;
using NUnit.Framework;
using UnityEngine;

namespace MotorBrawl.Tests.EditMode
{
    public class DerbyArenaEditModeTests
    {
        [TearDown]
        public void TearDown()
        {
            GameModeConfig.ResetToDefaults();
        }

        [Test]
        public void GameModeConfig_MapTypeSwitchesIndependentlyAcrossAllGameModes_AndSerializesOnline()
        {
            GameModeConfig.ResetToDefaults();
            Assert.AreEqual(ArenaMapType.Road, GameModeConfig.CurrentMapType);
            Assert.IsFalse(GameModeConfig.IsDerbyArena);

            foreach (MatchMode mode in new[] { MatchMode.Deathmatch, MatchMode.HotPotato, MatchMode.CrownRush })
            {
                GameModeConfig.CurrentMode = mode;
                GameModeConfig.CurrentMapType = ArenaMapType.DerbyArena;
                Assert.AreEqual(mode, GameModeConfig.CurrentMode);
                Assert.IsTrue(GameModeConfig.IsDerbyArena);

                var lobby = new OnlineLobbyState
                {
                    RoomName = "Derby Room",
                    Mode = mode,
                    MapType = ArenaMapType.DerbyArena
                };
                var wire = OnlineLobbyState.Deserialize(lobby.Serialize());
                Assert.AreEqual(mode, wire.Mode);
                Assert.AreEqual(ArenaMapType.DerbyArena, wire.MapType);

                GameModeConfig.ToggleMapType();
                Assert.AreEqual(ArenaMapType.ToiletArena, GameModeConfig.CurrentMapType);
                GameModeConfig.ToggleMapType();
                Assert.AreEqual(ArenaMapType.FallingPlatforms, GameModeConfig.CurrentMapType);
                GameModeConfig.ToggleMapType();
                Assert.AreEqual(ArenaMapType.VolcanoArena, GameModeConfig.CurrentMapType);
                GameModeConfig.ToggleMapType();
                Assert.AreEqual(ArenaMapType.IceArena, GameModeConfig.CurrentMapType);
                GameModeConfig.ToggleMapType();
                Assert.AreEqual(ArenaMapType.RooftopArena, GameModeConfig.CurrentMapType);
                GameModeConfig.ToggleMapType();
                Assert.AreEqual(ArenaMapType.PirateArena, GameModeConfig.CurrentMapType);
                GameModeConfig.ToggleMapType();
                Assert.AreEqual(ArenaMapType.BuilderArena, GameModeConfig.CurrentMapType);
                GameModeConfig.ToggleMapType();
                Assert.AreEqual(ArenaMapType.FryingPanArena, GameModeConfig.CurrentMapType);
                GameModeConfig.ToggleMapType();
                Assert.AreEqual(ArenaMapType.PoolTableArena, GameModeConfig.CurrentMapType);
                GameModeConfig.ToggleMapType();
                Assert.AreEqual(ArenaMapType.SoccerArena, GameModeConfig.CurrentMapType);
                GameModeConfig.ToggleMapType();
                Assert.AreEqual(ArenaMapType.NukeDeskArena, GameModeConfig.CurrentMapType);
                GameModeConfig.ToggleMapType();
                Assert.AreEqual(ArenaMapType.Road, GameModeConfig.CurrentMapType);
            }
        }

        [Test]
        public void DerbyArenaEngine_SpawnsRingCars_SamplesDisk_ComputesImpulse_AndSteersBotsAwayFromCliff()
        {
            Vector3 center = Vector3.zero;
            Vector3[] spawns = DerbyArenaEngine.ComputeCarSpawnPositions(4, center);
            Assert.AreEqual(4, spawns.Length);
            for (int i = 0; i < spawns.Length; i++)
            {
                float r = DerbyArenaEngine.DistanceFromCenterXZ(spawns[i], center);
                Assert.AreEqual(DerbyArenaEngine.CarSpawnRingRadius, r, 0.05f);
                Assert.IsFalse(DerbyArenaEngine.IsOutsideArena(spawns[i], center));
                Quaternion rot = DerbyArenaEngine.ComputeInwardFacingRotation(spawns[i], center);
                Vector3 fwd = rot * Vector3.forward;
                Vector3 toCenter = (center - spawns[i]);
                toCenter.y = 0f;
                Assert.Greater(Vector3.Dot(fwd.normalized, toCenter.normalized), 0.99f, "Spawned car should face center.");
            }

            var rng = new System.Random(12345);
            for (int i = 0; i < 40; i++)
            {
                Vector3 p = DerbyArenaEngine.SampleUniformDiskPoint(center, 3f, 18f, 1.2f, rng);
                float dist = DerbyArenaEngine.DistanceFromCenterXZ(p, center);
                Assert.GreaterOrEqual(dist, 2.99f);
                Assert.LessOrEqual(dist, 18.01f);
            }

            Assert.IsTrue(DerbyArenaEngine.IsOutsideArena(new Vector3(DerbyArenaEngine.DefaultArenaRadius + 2f, 0f, 0f), center));

            Vector3 impulse = DerbyArenaEngine.ComputeRingOutImpulse(Vector3.zero, new Vector3(4f, 0f, 0f), new Vector3(12f, 0f, 0f));
            Assert.Greater(impulse.x, 5f, "Ring-out collision impulse should push victim outward.");

            // Edge recovery: bot near cliff edge MUST steer inward toward center
            Vector3 nearCliff = new Vector3(DerbyArenaEngine.DefaultArenaRadius * 0.90f, 0f, 0f);
            Vector3 aiGoal = DerbyArenaEngine.ComputeDerbyAiGoal(
                nearCliff, center, DerbyArenaEngine.DefaultArenaRadius,
                primaryObjective: null, nearestRival: new Vector3(25f, 0f, 0f), nearestBox: null, evadeRival: false);
            Assert.Less(DerbyArenaEngine.DistanceFromCenterXZ(aiGoal, center), DerbyArenaEngine.DefaultArenaRadius * 0.5f,
                "Bot near cliff rim must recover inward toward center.");
        }

        [Test]
        public void DerbyArenaEngine_DynamicCameraFollowsPlayerCentroid_ZoomsWithSpread_AndExaggeratedMultipliersApply()
        {
            Vector3 center = Vector3.zero;

            // 1. Clustered northeast brawl -> camera focus follows northeast centroid and zooms IN tightly
            var clustered = new[]
            {
                new Vector3(9f, 1.2f, 7f),
                new Vector3(11f, 1.2f, 9f),
                new Vector3(10f, 1.2f, 8f),
                new Vector3(38f, -12f, 38f) // falling into void -> ignored!
            };
            DerbyCameraRigTarget tightRig = DerbyArenaEngine.ComputeDynamicCameraRig(clustered, center);
            Assert.Greater(tightRig.FocusPoint.x, 8.5f, "Camera focus X must follow the active cars' centroid.");
            Assert.Greater(tightRig.FocusPoint.z, 6.5f, "Camera focus Z must follow the active cars' centroid.");
            Assert.Less(tightRig.CameraOffset.y, 28f, "Camera should zoom in closely when active cars are clustered.");

            // 2. Wide opposite-edges brawl -> camera pulls back smoothly to frame everyone
            var spread = new[]
            {
                new Vector3(-24f, 1.2f, -18f),
                new Vector3(24f, 1.2f, 18f),
                new Vector3(-22f, 1.2f, 20f),
                new Vector3(22f, 1.2f, -20f)
            };
            DerbyCameraRigTarget wideRig = DerbyArenaEngine.ComputeDynamicCameraRig(spread, center);
            Assert.Greater(wideRig.CameraOffset.y, tightRig.CameraOffset.y + 10f,
                "Camera must zoom out smoothly as players spread across the Derby Arena.");
            Assert.Greater(wideRig.TargetFov, tightRig.TargetFov + 3f);

            // 3. Chaos Event cycle & playable Derby-only multipliers (F-012 / F-017)
            for (int c = 0; c < 4; c++)
            {
                DerbyChaosEventType ev = DerbyArenaEngine.GetChaosEventForCycle(c);
                Assert.AreNotEqual(DerbyChaosEventType.None, ev);
                Assert.IsFalse(string.IsNullOrEmpty(DerbyArenaEngine.GetChaosEventBannerTitle(ev)));
            }

            Assert.GreaterOrEqual(DerbyArenaEngine.DefaultArenaRadius, 34f, "F-017: Derby Arena must be spacious enough to drive & turn comfortably.");
            Assert.Greater(DerbyArenaEngine.DerbyMaxSpeedMultiplier, 1.10f);
            Assert.LessOrEqual(DerbyArenaEngine.DerbyMaxSpeedMultiplier, 1.25f, "F-017: Derby speed must stay controllable.");
            Assert.Greater(DerbyArenaEngine.DerbyTorqueMultiplier, 1.20f);
            Assert.LessOrEqual(DerbyArenaEngine.MaxActiveObstacles, 4, "F-017: Derby obstacle density must stay clean and playable.");
            Assert.GreaterOrEqual(DerbyArenaEngine.ChaosEventCooldown, 20f, "F-017: Chaos events must leave breathing room between waves.");
            Assert.Greater(DerbyArenaEngine.DerbyShockwaveRadiusMultiplier, 1.35f);
            Assert.GreaterOrEqual(DerbyArenaEngine.DerbyShockwaveForceMultiplier, 1.85f, "F-027: Derby Shockwave/Force Field throw force must be strongly amplified.");
            Assert.Greater(DerbyArenaEngine.DerbyBlackHoleRadiusMultiplier, 1.50f);
            Assert.GreaterOrEqual(DerbyArenaEngine.DerbyBlackHoleLaunchMultiplier, 1.80f, "F-027: Derby Black Hole throw force must be strongly amplified.");
            Assert.Greater(DerbyArenaEngine.DerbySaltoRadiusMultiplier, 1.40f);
            Assert.GreaterOrEqual(DerbyArenaEngine.DerbySaltoOutwardBlastSpeed, 20f, "F-026/F-027: Derby Bomb Jump blast speed must be strongly amplified.");
            Assert.Greater(DerbyArenaEngine.DerbySpatulaReachMultiplier, 1.65f, "F-030: Derby Spatula reach must be amplified.");
            Assert.GreaterOrEqual(DerbyArenaEngine.DerbySpatulaOutwardSpeed, 34f, "F-030: Derby Spatula must throw flipped rivals a long distance.");

            // 4. F-014 abundant rapid-fire Derby box spawning constants
            Assert.GreaterOrEqual(DerbyArenaEngine.StarterBoxCount, 8, "Derby Arena must start packed with >= 8 item boxes.");
            Assert.GreaterOrEqual(DerbyArenaEngine.MaxActiveBoxes, 16, "Derby Arena must support >= 16 simultaneous boxes.");
            Assert.LessOrEqual(DerbyArenaEngine.BoxSpawnInterval, 1.0f, "Derby Arena box spawn interval must be <= 1.0s.");

            // 5. F-015 / F-017 balanced Smash Bros directional knockback: fast rammer launches stationary victim + grants flight stun,
            //    while stationary victim imparts minimal recoil back onto the rammer!
            Vector3 launchOnVictim = DerbyArenaEngine.ComputeSmashKnockbackImpulse(
                Vector3.zero, new Vector3(18f, 0f, 0f),
                new Vector3(3f, 0f, 0f), Vector3.zero,
                out float victimStun);
            Vector3 recoilOnAttacker = DerbyArenaEngine.ComputeSmashKnockbackImpulse(
                new Vector3(3f, 0f, 0f), Vector3.zero,
                Vector3.zero, new Vector3(18f, 0f, 0f),
                out float attackerStun);

            Assert.GreaterOrEqual(launchOnVictim.x, 22f, $"Smash ram must launch victim strongly outward (got {launchOnVictim.x:F1}).");
            Assert.GreaterOrEqual(launchOnVictim.y, 4.5f, $"Smash ram must pop victim upward like Smash Bros (got {launchOnVictim.y:F1}).");
            Assert.GreaterOrEqual(victimStun, DerbyArenaEngine.DerbySmashStunMinDuration, "Smash hit must grant flight stun so grip doesn't brake launch.");
            Assert.Less(Mathf.Abs(recoilOnAttacker.x), launchOnVictim.x * 0.45f,
                $"Stationary victim must NOT knock fast rammer back equally (victim={launchOnVictim.x:F1}, recoil={Mathf.Abs(recoilOnAttacker.x):F1}).");
            Assert.AreEqual(0f, attackerStun, 0.001f, "Rammer should not be stunned when smashing a stationary opponent.");
        }

        [Test]
        public void DerbyArenaEngine_CameraRelativeThrowDirection_MatchesCameraScreenAxesAtAnyAngle()
        {
            // Typical Derby camera pitched down looking north (+Z)
            Vector3 derbyCamFwd = new Vector3(0f, -0.75f, 0.66f).normalized;
            Vector3 derbyCamUp = new Vector3(0f, 0.66f, 0.75f).normalized;

            Vector3 up = DerbyArenaEngine.ComputeCameraRelativeThrowDirection(derbyCamFwd, derbyCamUp, true, false, false, false);
            Vector3 down = DerbyArenaEngine.ComputeCameraRelativeThrowDirection(derbyCamFwd, derbyCamUp, false, true, false, false);
            Vector3 left = DerbyArenaEngine.ComputeCameraRelativeThrowDirection(derbyCamFwd, derbyCamUp, false, false, true, false);
            Vector3 right = DerbyArenaEngine.ComputeCameraRelativeThrowDirection(derbyCamFwd, derbyCamUp, false, false, false, true);

            Assert.Greater(Vector3.Dot(up, Vector3.forward), 0.999f, "Up must aim +Z (camera forward).");
            Assert.Greater(Vector3.Dot(down, Vector3.back), 0.999f, "Down must aim -Z (toward camera).");
            Assert.Greater(Vector3.Dot(left, Vector3.left), 0.999f, "Left must aim -X (camera left).");
            Assert.Greater(Vector3.Dot(right, Vector3.right), 0.999f, "Right must aim +X (camera right).");

            // Rotated camera looking east (+X) -> Up = +X, Right = -Z
            Vector3 eastFwd = new Vector3(0.7f, -0.7f, 0f).normalized;
            Vector3 eastUp = new Vector3(0.7f, 0.7f, 0f).normalized;
            Vector3 eastThrowUp = DerbyArenaEngine.ComputeCameraRelativeThrowDirection(eastFwd, eastUp, true, false, false, false);
            Vector3 eastThrowRight = DerbyArenaEngine.ComputeCameraRelativeThrowDirection(eastFwd, eastUp, false, false, false, true);
            Assert.Greater(Vector3.Dot(eastThrowUp, Vector3.right), 0.999f, "Rotated camera Up must aim +X.");
            Assert.Greater(Vector3.Dot(eastThrowRight, Vector3.back), 0.999f, "Rotated camera Right must aim -Z.");

            // F-026: Derby Bomb Jump random 360° blast helper preserves angle & launches strongly
            Vector3 blast0 = DerbyArenaEngine.ComputeDerbySaltoRandomBlastVelocity(2f, 7.75f, 0f);
            Vector3 blast120 = DerbyArenaEngine.ComputeDerbySaltoRandomBlastVelocity(2f, 7.75f, 120f * Mathf.Deg2Rad);
            Vector3 blast240 = DerbyArenaEngine.ComputeDerbySaltoRandomBlastVelocity(2f, 7.75f, 240f * Mathf.Deg2Rad);
            Assert.Greater(blast0.x, 14f);
            Assert.Greater(blast0.y, 13f);
            Assert.Less(blast120.x, -7f);
            Assert.Greater(blast120.z, 12f);
            Assert.Less(blast240.z, -12f);
        }

        [Test]
        public void StartBoostEngine_MarioKartEngineHeatZones_RiseCoolLaunchAndOverheatCleanly()
        {
            var boost = new StartBoostEngine();
            Assert.AreEqual(StartBoostZone.Cold, boost.CurrentZone);

            // Hold gas -> heats smoothly into Warm then SweetSpot
            boost.Step(true, 1.0f);
            Assert.AreEqual(StartBoostZone.Warm, boost.CurrentZone);
            boost.Step(true, 0.65f);
            Assert.AreEqual(StartBoostZone.SweetSpot, boost.CurrentZone);

            // Over-rev into Overheat, then release gas to feather back into SweetSpot!
            boost.Step(true, 0.6f);
            Assert.AreEqual(StartBoostZone.Overheat, boost.CurrentZone);
            boost.Step(false, 0.5f);
            Assert.AreEqual(StartBoostZone.SweetSpot, boost.CurrentZone);
            Assert.AreEqual(StartBoostResult.BigTurbo, boost.EvaluateLaunch());

            // Holding continuously without releasing triggers OverheatStall on GO
            boost.Reset();
            boost.Step(true, 2.5f);
            Assert.AreEqual(StartBoostResult.OverheatStall, boost.EvaluateLaunch());

            // Cold start gives None
            boost.Reset();
            Assert.AreEqual(StartBoostResult.None, boost.EvaluateLaunch());
        }

        [Test]
        public void F040_DerbySteering_ComputesResponsiveYawRatesAndCrispReleaseDamping()
        {
            float lowSpeedYaw = DerbyArenaEngine.ComputeDerbyTargetYawRate(1f, 0f, 17.4f, false);
            float highSpeedYaw = DerbyArenaEngine.ComputeDerbyTargetYawRate(1f, 17.4f, 17.4f, false);
            float halfSteerYaw = DerbyArenaEngine.ComputeDerbyTargetYawRate(-0.5f, 17.4f, 17.4f, false);
            float paintYaw = DerbyArenaEngine.ComputeDerbyTargetYawRate(1f, 17.4f, 17.4f, true);

            Assert.AreEqual(DerbyArenaEngine.DerbyLowSpeedYawRate, lowSpeedYaw, 0.001f);
            Assert.AreEqual(DerbyArenaEngine.DerbyHighSpeedYawRate, highSpeedYaw, 0.001f);
            Assert.AreEqual(-DerbyArenaEngine.DerbyHighSpeedYawRate * 0.5f, halfSteerYaw, 0.001f);
            Assert.Less(paintYaw, highSpeedYaw * 0.7f, "Sticky paint must reduce Derby steering responsiveness.");

            // Turning radius at Derby top speed (17.4 m/s) must be tight (< 7.5m, vs old broken 14m)
            float turningRadius = 17.4f / highSpeedYaw;
            Assert.Less(turningRadius, 7.5f, $"F-040: High-speed Derby turning radius must be tight (got {turningRadius:F2}m).");

            // Stepping toward target ramps up fast; releasing damps rapidly to 0
            float ramped = DerbyArenaEngine.StepDerbyYawVelocity(0f, highSpeedYaw, 0.2f);
            Assert.AreEqual(highSpeedYaw, ramped, 0.001f, "Turn-in should reach full target yaw within 0.2s.");
            float damped = DerbyArenaEngine.StepDerbyYawVelocity(highSpeedYaw, 0f, 0.15f);
            Assert.AreEqual(0f, damped, 0.001f, "Releasing steering must damp yaw back to zero within 0.15s.");
        }

        [Test]
        public void F073_ToiletArenaEngine_SpawnsVortexFlushAndAiWorkCleanly()
        {
            GameModeConfig.ResetToDefaults();
            try
            {
                // 1. Config toggle cycle & OnlineLobbyState wire round-trip
                Assert.AreEqual(ArenaMapType.Road, GameModeConfig.CurrentMapType);
                GameModeConfig.ToggleMapType();
                Assert.AreEqual(ArenaMapType.DerbyArena, GameModeConfig.CurrentMapType);
                GameModeConfig.ToggleMapType();
                Assert.AreEqual(ArenaMapType.ToiletArena, GameModeConfig.CurrentMapType);
                Assert.IsTrue(GameModeConfig.IsToiletArena);
                Assert.IsTrue(GameModeConfig.IsDerbyArena);
                Assert.IsTrue(GameModeConfig.IsDerbyArenaMapOnly);
                Assert.AreEqual("TOILET ARENA", GameModeConfig.GetMapDisplayName(ArenaMapType.ToiletArena));

                var lobby = new OnlineLobbyState { RoomName = "Vater Room", MapType = ArenaMapType.ToiletArena };
                var decoded = OnlineLobbyState.Deserialize(lobby.Serialize());
                Assert.AreEqual(ArenaMapType.ToiletArena, decoded.MapType, "OnlineLobbyState must round-trip ArenaMapType.ToiletArena.");

                GameModeConfig.ToggleMapType();
                Assert.AreEqual(ArenaMapType.FallingPlatforms, GameModeConfig.CurrentMapType);
                GameModeConfig.ToggleMapType();
                Assert.AreEqual(ArenaMapType.VolcanoArena, GameModeConfig.CurrentMapType);
                GameModeConfig.ToggleMapType();
                Assert.AreEqual(ArenaMapType.IceArena, GameModeConfig.CurrentMapType);
                GameModeConfig.ToggleMapType();
                Assert.AreEqual(ArenaMapType.RooftopArena, GameModeConfig.CurrentMapType);
                GameModeConfig.ToggleMapType();
                Assert.AreEqual(ArenaMapType.PirateArena, GameModeConfig.CurrentMapType);
                GameModeConfig.ToggleMapType();
                Assert.AreEqual(ArenaMapType.BuilderArena, GameModeConfig.CurrentMapType);
                GameModeConfig.ToggleMapType();
                Assert.AreEqual(ArenaMapType.FryingPanArena, GameModeConfig.CurrentMapType);
                GameModeConfig.ToggleMapType();
                Assert.AreEqual(ArenaMapType.PoolTableArena, GameModeConfig.CurrentMapType);
                GameModeConfig.ToggleMapType();
                Assert.AreEqual(ArenaMapType.SoccerArena, GameModeConfig.CurrentMapType);
                GameModeConfig.ToggleMapType();
                Assert.AreEqual(ArenaMapType.NukeDeskArena, GameModeConfig.CurrentMapType);
                GameModeConfig.ToggleMapType();
                Assert.AreEqual(ArenaMapType.Road, GameModeConfig.CurrentMapType);

                // 2. Localization EN -> CA
                LocalizationManager.SetLanguage(GameLanguage.Catalan, savePreference: false);
                Assert.AreEqual("ARENA VÀTER", LocalizationManager.TranslateText("TOILET ARENA"));
                Assert.AreEqual("MAPA: VÀTER", LocalizationManager.TranslateText("MAP: TOILET"));
                Assert.AreEqual("P2 PEL VÀTER!!", LocalizationManager.TranslateText("P2 FLUSHED!!"));

                // 3. All 4 Toilet Arena spawns sit cleanly on dry deck away from the toilet hole & tank
                Vector3 center = Vector3.zero;
                Vector3[] spawns = ToiletArenaEngine.ComputeToiletCarSpawnPositions(4, center);
                for (int i = 0; i < spawns.Length; i++)
                {
                    Assert.IsTrue(ToiletArenaEngine.IsSpotSafeOnToiletDeck(spawns[i], center),
                        $"F-073: Spawn {i} ({spawns[i]}) must sit safely on dry bathroom tiles.");
                }

                // 4. Flush trigger only fires when car actually falls into the bowl (not jumping high over it)
                Vector3 tc = ToiletArenaEngine.GetToiletCenterWorld(center);
                Assert.IsFalse(ToiletArenaEngine.ShouldTriggerToiletFlush(tc + Vector3.up * 3.0f, center),
                    "Airborne car jumping over the toilet must NOT trigger flush.");
                Assert.IsTrue(ToiletArenaEngine.ShouldTriggerToiletFlush(tc + new Vector3(2f, -0.9f, 1f), center),
                    "Car falling into the toilet water must trigger flush.");

                // 5. Whirlpool vortex tightens cleanly into the drain while plunging downward & tumbling
                ToiletArenaEngine.EvaluateFlushVortexPose(center, 0f, 7.5f, 0.05f, out Vector3 pStart, out Quaternion rStart);
                ToiletArenaEngine.EvaluateFlushVortexPose(center, 0f, 7.5f, 0.98f, out Vector3 pEnd, out Quaternion rEnd);
                float r0 = ToiletArenaEngine.DistanceToToiletXZ(pStart, center);
                float r1 = ToiletArenaEngine.DistanceToToiletXZ(pEnd, center);
                Assert.Less(r1, 1.2f, $"Car must swirl tightly into the center drain (end radius={r1:F2}).");
                Assert.Less(r1, r0 * 0.25f, "Spiral radius must collapse strongly during flush.");
                Assert.Less(pEnd.y, pStart.y - 4.0f, "Car must plunge deeply down the toilet drain.");
                Assert.Greater(Quaternion.Angle(rStart, rEnd), 20f, "Car must visibly tumble/spin down the flush.");

                // 6. Lever snaps sharply down on flush and returns to 0 afterward
                Assert.Less(ToiletArenaEngine.ComputeFlushLeverAngle(0.25f), -40f);
                Assert.AreEqual(0f, ToiletArenaEngine.ComputeFlushLeverAngle(-1f), 0.001f);

                // 7. AI near the toilet rim steers safely away onto dry tiles
                Vector3 nearRim = tc + new Vector3(0f, 0f, -(ToiletArenaEngine.BowlRimRadius + 1.0f));
                Vector3 aiGoal = ToiletArenaEngine.ComputeToiletAiGoal(nearRim, center, null, null, null, false);
                Assert.Greater(ToiletArenaEngine.DistanceToToiletXZ(aiGoal, center), ToiletArenaEngine.BowlRimRadius + 3.0f,
                    "AI near toilet rim must steer safely back onto dry tiles.");
            }
            finally
            {
                LocalizationManager.ResetToEnglishForTests();
                GameModeConfig.ResetToDefaults();
            }
        }

        [Test]
        public void F179_DerbyAiOrbitBreaker_LeadsMovingRivalsAndBreaksSymmetricCircularStalemates()
        {
            Vector3 center = Vector3.zero;
            float radius = DerbyArenaEngine.DefaultArenaRadius;

            // 1. Velocity-lead intercept must aim ahead of a moving rival (cutting across the orbit chord!)
            Vector3 chaser = new Vector3(-8f, 0f, 0f);
            Vector3 rival = new Vector3(8f, 0f, 0f);
            Vector3 rivalVel = new Vector3(0f, 0f, 16f);
            Vector3 intercept = DerbyArenaEngine.ComputeDerbyInterceptPoint(
                chaser, new Vector3(0f, 0f, -16f), rival, rivalVel, center, radius);
            Assert.Greater(intercept.z, rival.z + 3.0f,
                $"F-179: Predictive intercept must lead moving rival along +Z (got {intercept}).");
            Assert.LessOrEqual(DerbyArenaEngine.DistanceFromCenterXZ(intercept, center), radius * 0.79f,
                "F-179: Intercept target must stay safely inside the arena.");

            // 2. Orbit deadlock tracker detects sustained circular steering and breaks symmetry at staggered times
            var trackerA = new DerbyArenaEngine.DerbyOrbitDeadlockTracker();
            var trackerB = new DerbyArenaEngine.DerbyOrbitDeadlockTracker();
            float dt = 0.05f;
            float timeA = -1f, timeB = -1f;
            for (int step = 0; step < 60; step++)
            {
                float t = (step + 1) * dt;
                if (timeA < 0f && trackerA.Step(dt, 1.0f, 14.0f, 10.0f, slotSeed: 0)) timeA = t;
                if (timeB < 0f && trackerB.Step(dt, 1.0f, 14.0f, 10.0f, slotSeed: 1)) timeB = t;
            }
            Assert.Greater(timeA, 1.0f, "F-179: Orbit breaker must trigger after sustained circular pursuit.");
            Assert.Less(timeA, 1.8f, "F-179: Orbit breaker must trigger promptly instead of looping endlessly.");
            Assert.Greater(timeB, timeA + 0.15f, "F-179: Distinct bot slots must stagger orbit-break timing to shatter symmetry!");

            // 3. Collision immediately resets the orbit deadlock state
            trackerA.NotifyCollision();
            Assert.IsFalse(trackerA.IsBreakingOrbit);
            Assert.AreEqual(0f, trackerA.OrbitTimer, 0.001f);

            // 4. Orbit break goal stays safely inside arena across all 3 maneuver phases
            for (int phase = 0; phase < 3; phase++)
            {
                Vector3 goal = DerbyArenaEngine.ComputeDerbyOrbitBreakGoal(
                    chaser, rival, rivalVel, center, radius, new Vector3(0f, 0f, 12f), phase);
                Assert.LessOrEqual(DerbyArenaEngine.DistanceFromCenterXZ(goal, center), radius * 0.80f);
            }
        }

        [Test]
        public void F186_FallingPlatformsEngine_CyclesSafeMasksAiOnlineAndLocalizationWorkCleanly()
        {
            GameModeConfig.ResetToDefaults();
            try
            {
                // 1. Config, OnlineLobbyState, Tournament & RandomMatch round-trip
                GameModeConfig.CurrentMapType = ArenaMapType.FallingPlatforms;
                Assert.IsTrue(GameModeConfig.IsFallingPlatformsArena);
                Assert.IsTrue(GameModeConfig.IsDerbyArena);
                Assert.IsTrue(GameModeConfig.IsDerbyArenaMapOnly);
                Assert.AreEqual("FALLING PLATFORMS", GameModeConfig.GetMapDisplayName(ArenaMapType.FallingPlatforms));

                var lobby = new OnlineLobbyState { RoomName = "Drop Zone", MapType = ArenaMapType.FallingPlatforms };
                var decoded = OnlineLobbyState.Deserialize(lobby.Serialize());
                Assert.AreEqual(ArenaMapType.FallingPlatforms, decoded.MapType);

                var pkt = new OnlineWorldObjectPacket
                {
                    Action = OnlineWorldObjectAction.FallingPlatformsState,
                    NetId = (3 << 16) | 0x012,
                    SubType = (byte)FallingPlatformPhase.Warning,
                    Position = Vector3.zero,
                    Rotation = Quaternion.identity,
                    ExtraFloat = 1.25f
                };
                Assert.IsTrue(OnlineWorldObjectPacket.TryDeserialize(pkt.Serialize(), out var decPkt));
                Assert.AreEqual(OnlineWorldObjectAction.FallingPlatformsState, decPkt.Action);
                Assert.AreEqual(0x012, decPkt.NetId & 0xFFFF);

                // 2. EN/CA localization parity for map & dynamic safe banner
                LocalizationManager.SetLanguage(GameLanguage.Catalan, savePreference: false);
                Assert.AreEqual("PLATAFORMES", LocalizationManager.TranslateText("FALLING PLATFORMS"));
                Assert.AreEqual("MAPA: PLATAFORMES", LocalizationManager.TranslateText("MAP: PLATFORMS"));
                Assert.AreEqual("SEGURES: #2 #5 #8  (3s)", LocalizationManager.TranslateText("SAFE: #2 #5 #8  (3s)"));
                Assert.AreEqual("CAUEN LES PLATAFORMES!", LocalizationManager.TranslateText("PLATFORMS DROPPING!"));

                // 3. 3x3 grid centers, lookup, corner spawns, and deterministic cycle progression
                Vector3 center = Vector3.zero;
                for (int t = 0; t < FallingPlatformsEngine.TileCount; t++)
                {
                    Vector3 tc = FallingPlatformsEngine.GetTileCenterWorld(t, center);
                    Assert.AreEqual(t, FallingPlatformsEngine.GetTileIndexAtPosition(tc, center));
                }

                Vector3[] spawns = FallingPlatformsEngine.ComputeSpawnPositions(4, center);
                Assert.AreEqual(4, spawns.Length);
                for (int i = 0; i < spawns.Length; i++)
                {
                    Assert.IsTrue(FallingPlatformsEngine.IsPointOverSolidPlatform(
                        spawns[i], center, FallingPlatformPhase.Idle, FallingPlatformsEngine.AllTilesMask, 0f));
                }

                var rng = new System.Random(20261228);
                var ctrl = new FallingPlatformsEngine.CycleController();
                Assert.AreEqual(FallingPlatformPhase.Idle, ctrl.Phase);

                Assert.IsTrue(ctrl.Step(FallingPlatformsEngine.IdleDuration + 0.05f, rng, out var ph1));
                Assert.AreEqual(FallingPlatformPhase.Warning, ph1);
                Assert.AreEqual(3, FallingPlatformsEngine.CountSafeTiles(ctrl.SafeMask), "Cycle 0 should pick 3 safe platforms.");
                ushort cycle0Mask = ctrl.SafeMask;

                Assert.IsTrue(ctrl.Step(FallingPlatformsEngine.WarningDuration + 0.05f, rng, out var ph2));
                Assert.AreEqual(FallingPlatformPhase.Dropping, ph2);
                Assert.IsTrue(ctrl.Step(FallingPlatformsEngine.DroppingDuration + 0.05f, rng, out var ph3));
                Assert.AreEqual(FallingPlatformPhase.DroppedHold, ph3);

                // During DroppedHold: ONLY safe tiles are solid, doomed tiles plummet to DropDepthY, and safe sampling ONLY lands on safe tiles!
                for (int t = 0; t < FallingPlatformsEngine.TileCount; t++)
                {
                    bool safe = FallingPlatformsEngine.IsTileSafe(t, cycle0Mask);
                    Assert.AreEqual(safe, FallingPlatformsEngine.IsTileSolid(t, FallingPlatformPhase.DroppedHold, cycle0Mask, 0.5f));
                    FallingPlatformsEngine.EvaluateTileTransformOffsets(t, FallingPlatformPhase.DroppedHold, cycle0Mask, 1f, out Vector3 off, out _);
                    if (safe) Assert.AreEqual(0f, off.y, 0.01f);
                    else Assert.Less(off.y, -20f);
                }

                for (int s = 0; s < 24; s++)
                {
                    Vector3 sample = FallingPlatformsEngine.SampleSafePlatformPoint(center, 1.35f, cycle0Mask, FallingPlatformPhase.DroppedHold, rng);
                    int tileIdx = FallingPlatformsEngine.GetTileIndexAtPosition(sample, center);
                    Assert.IsTrue(FallingPlatformsEngine.IsTileSafe(tileIdx, cycle0Mask),
                        $"Safe respawn/box sample landed on non-safe tile {tileIdx}!");
                }

                // 4. AI bot standing on a doomed tile during Warning immediately targets a SAFE tile!
                ushort onlyCenterSafe = 1 << 4; // #5 center only
                Vector3 cornerCarPos = FallingPlatformsEngine.GetTileCenterWorld(0, center); // #1 NW (doomed)
                Vector3 aiGoal = FallingPlatformsEngine.ComputeFallingPlatformsAiGoal(
                    cornerCarPos, center, FallingPlatformPhase.Warning, onlyCenterSafe, 0.5f,
                    null, FallingPlatformsEngine.GetTileCenterWorld(8, center), null, false);
                Assert.AreEqual(4, FallingPlatformsEngine.GetTileIndexAtPosition(aiGoal, center),
                    "AI on a doomed tile during Warning must rush straight to the safe platform!");

                // 5. Complete cycle -> Rising -> Idle increments CycleIndex & escalates safe count down to 2 and 1
                Assert.IsTrue(ctrl.Step(FallingPlatformsEngine.DroppedHoldDuration + 0.05f, rng, out var ph4));
                Assert.AreEqual(FallingPlatformPhase.Rising, ph4);
                Assert.IsTrue(ctrl.Step(FallingPlatformsEngine.RisingDuration + 0.05f, rng, out var ph5));
                Assert.AreEqual(FallingPlatformPhase.Idle, ph5);
                Assert.AreEqual(1, ctrl.CycleIndex);
                Assert.AreEqual(2, FallingPlatformsEngine.GetSafeTileCountForCycle(2));
                Assert.AreEqual(1, FallingPlatformsEngine.GetSafeTileCountForCycle(4));
            }
            finally
            {
                LocalizationManager.ResetToEnglishForTests();
                GameModeConfig.ResetToDefaults();
            }
        }
    }
}
