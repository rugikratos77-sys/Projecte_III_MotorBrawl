using System.Collections.Generic;
using MotorBrawl.Core;
using NUnit.Framework;
using UnityEngine;

namespace MotorBrawl.Tests.EditMode
{
    public class RaceModeEditModeTests
    {
        [TearDown]
        public void TearDown()
        {
            GameModeConfig.ResetToDefaults();
        }

        [Test]
        public void GameModeConfig_RaceMode_InheritsDerbyPhysics_AndSerializesOnline()
        {
            GameModeConfig.ResetToDefaults();
            GameModeConfig.CurrentMapType = ArenaMapType.Road;
            GameModeConfig.CurrentMode = MatchMode.RaceMode;

            Assert.IsTrue(GameModeConfig.IsRaceMode, "IsRaceMode should be true for MatchMode.RaceMode.");
            Assert.IsTrue(GameModeConfig.IsDerbyArena, "Race Mode must inherit exact Derby physics & item rules.");
            Assert.IsFalse(GameModeConfig.IsDerbyArenaMapOnly, "Race Mode should spawn RaceCircuitManager, not DerbyArenaManager.");
            Assert.AreEqual("RACE MODE", GameModeConfig.GetModeDisplayName(MatchMode.RaceMode));

            var lobby = new OnlineLobbyState
            {
                RoomName = "Grand Prix",
                Mode = MatchMode.RaceMode,
                MapType = ArenaMapType.Road
            };
            var wire = OnlineLobbyState.Deserialize(lobby.Serialize());
            Assert.AreEqual(MatchMode.RaceMode, wire.Mode);

            // Cycle order: Deathmatch -> CrownRush -> RaceMode -> Deathmatch
            GameModeConfig.ResetToDefaults();
            Assert.AreEqual(MatchMode.Deathmatch, GameModeConfig.CurrentMode);
            GameModeConfig.ToggleMatchMode();
            Assert.AreEqual(MatchMode.CrownRush, GameModeConfig.CurrentMode);
            GameModeConfig.ToggleMatchMode();
            Assert.AreEqual(MatchMode.RaceMode, GameModeConfig.CurrentMode);
            GameModeConfig.ToggleMatchMode();
            Assert.AreEqual(MatchMode.Deathmatch, GameModeConfig.CurrentMode);
        }

        [Test]
        public void RaceCircuitSpline_HasZeroSelfIntersections_AndCleanClearanceBetweenLegs()
        {
            RaceTrackSample[] samples = RaceCircuitEngine.GetCenterlineSamples();
            Assert.AreEqual(RaceCircuitEngine.RibbonSampleCount, samples.Length);
            Assert.Greater(RaceCircuitEngine.GetTotalTrackLength(), 350f, "Grand Prix loop should have generous lap length.");

            int n = samples.Length;
            float minNonAdjacentDist = float.MaxValue;
            int minSepSteps = n / 6; // Ignore nearby samples along the same turn

            for (int i = 0; i < n; i++)
            {
                Assert.AreEqual(1f, samples[i].Forward.magnitude, 0.01f);
                Assert.AreEqual(1f, samples[i].Right.magnitude, 0.01f);

                // Verify BOTH inner and outer edges strictly advance forward (ZERO hairpin edge pinching!)
                RaceTrackSample cur = samples[i];
                RaceTrackSample nxt = samples[(i + 1) % n];
                Vector3 leftStep = (nxt.Position - nxt.Right * RaceCircuitEngine.TrackHalfWidth) - (cur.Position - cur.Right * RaceCircuitEngine.TrackHalfWidth);
                Vector3 rightStep = (nxt.Position + nxt.Right * RaceCircuitEngine.TrackHalfWidth) - (cur.Position + cur.Right * RaceCircuitEngine.TrackHalfWidth);
                Assert.Greater(Vector3.Dot(leftStep, cur.Forward), 0.1f, $"Left track edge pinched/reversed at sample {i}!");
                Assert.Greater(Vector3.Dot(rightStep, cur.Forward), 0.1f, $"Right track edge pinched/reversed at sample {i}!");

                for (int j = i + minSepSteps; j < n; j++)
                {
                    int circularGap = Mathf.Min(j - i, n - (j - i));
                    if (circularGap < minSepSteps) continue;

                    float dist = Vector3.Distance(samples[i].Position, samples[j].Position);
                    if (dist < minNonAdjacentDist)
                        minNonAdjacentDist = dist;
                }
            }

            float minRequired = RaceCircuitEngine.TrackHalfWidth * 2.15f;
            Assert.GreaterOrEqual(minNonAdjacentDist, minRequired,
                $"Non-adjacent circuit legs must stay separated by >= {minRequired:F1}m (actual: {minNonAdjacentDist:F2}m).");

            // Verify 2x2 starting grid poses are distinct, well inside the road, and facing Start/Finish (+X)
            Vector3[] grid = new Vector3[4];
            for (int i = 0; i < 4; i++)
            {
                RaceCircuitEngine.ComputeStartingGridPose(i, out grid[i], out Quaternion rot);
                RaceCircuitEngine.ProjectPosition(grid[i], out float latDist);
                Assert.Less(latDist, RaceCircuitEngine.TrackHalfWidth * 0.65f, $"Grid slot {i} should sit cleanly on tarmac.");
                Vector3 fwd = rot * Vector3.forward;
                Assert.Greater(Vector3.Dot(fwd.normalized, Vector3.right), 0.90f, $"Grid slot {i} should face East toward Start/Finish.");
            }
            for (int a = 0; a < 4; a++)
                for (int b = a + 1; b < 4; b++)
                    Assert.Greater(Vector3.Distance(grid[a], grid[b]), 3.5f, "Grid cars must not overlap.");

            // Verify all 12 item box stations lie on the tarmac
            Vector3[] boxes = RaceCircuitEngine.ComputeItemBoxPositions();
            Assert.AreEqual(RaceCircuitEngine.RaceItemBoxCount, boxes.Length);
            for (int i = 0; i < boxes.Length; i++)
            {
                RaceCircuitEngine.ProjectPosition(boxes[i], out float lat);
                Assert.Less(lat, RaceCircuitEngine.TrackHalfWidth * 0.65f, $"Item box {i} should be safely on tarmac.");
            }
        }

        [Test]
        public void RaceProgressTracker_EnforcesAntiCheatCheckpoints_3LapVictory_AndDualKoVictory()
        {
            RaceCheckpoint[] cps = RaceCircuitEngine.GetCheckpoints();
            Assert.AreEqual(RaceCircuitEngine.CheckpointCount, cps.Length);

            // 1. Anti-cheat & 3-lap victory test
            var tracker = new RaceCircuitEngine.RaceProgressTracker(3);
            tracker.RegisterActiveCars(4);

            // Reversing over Start/Finish repeatedly without passing CP 1..7 must NEVER increment laps!
            for (int k = 0; k < 5; k++)
            {
                Assert.IsFalse(tracker.UpdateCar(0, cps[0].Position, true), "Crossing Start/Finish without checkpoints must not count.");
                Assert.AreEqual(0, tracker.GetCompletedLaps(0));
            }
            // Driving backwards to CP 7 then CP 0 must ALSO not count!
            tracker.UpdateCar(0, cps[7].Position, true);
            Assert.IsFalse(tracker.UpdateCar(0, cps[0].Position, true), "Reversing CP7 -> CP0 must not count as a lap.");
            Assert.AreEqual(0, tracker.GetCompletedLaps(0));

            // Completing all checkpoints in order 3 times wins the race!
            for (int lap = 1; lap <= 3; lap++)
            {
                for (int c = 1; c < cps.Length; c++)
                    Assert.IsFalse(tracker.UpdateCar(1, cps[c].Position, true));

                Assert.IsTrue(tracker.UpdateCar(1, cps[0].Position, true), $"Crossing CP0 after CP1..7 should finish lap {lap}.");
                Assert.AreEqual(lap, tracker.GetCompletedLaps(1));
            }

            Assert.IsTrue(tracker.TryGetWinner(out int raceWinner, out bool wonByRace));
            Assert.AreEqual(1, raceWinner, "Player 2 (slot 1) should win after 3 laps.");
            Assert.IsTrue(wonByRace, "Victory should be flagged as Race Victory.");

            // Verify standings place winner 1ST
            List<RaceCarStanding> standings = tracker.GetRankedStandings();
            Assert.AreEqual(1, standings[0].SlotIndex);
            Assert.AreEqual(1, standings[0].Rank);

            // 2. Dual Need-for-Madness KO victory test (eliminate all other cars on Lap 1!)
            var koTracker = new RaceCircuitEngine.RaceProgressTracker(3);
            koTracker.RegisterActiveCars(3);
            koTracker.UpdateCar(0, cps[1].Position, true);
            koTracker.MarkEliminated(0);
            Assert.IsFalse(koTracker.TryGetWinner(out _, out _), "2 cars still alive -> no KO winner yet.");

            koTracker.MarkEliminated(2);
            Assert.IsTrue(koTracker.TryGetWinner(out int koWinner, out bool koWonByRace), "Last car standing must win by KO!");
            Assert.AreEqual(1, koWinner);
            Assert.IsFalse(koWonByRace, "Victory should be flagged as KO Victory.");

            // 3. Online progress bit-packing round-trip (alive, KO on Lap 1, and unregistered unused slot)
            ushort packed = RaceCircuitEngine.EncodeProgress(2, 6, 0.78f, true);
            Assert.IsTrue(RaceCircuitEngine.IsEncodedSlotRegistered(packed));
            RaceCircuitEngine.DecodeProgress(packed, out int decLaps, out int decCps, out float decProg, out bool decAlive);
            Assert.AreEqual(2, decLaps);
            Assert.AreEqual(6, decCps);
            Assert.IsTrue(decAlive);
            Assert.AreEqual(0.78f, decProg, 0.03f);

            // F-051: KO on Lap 1 before CP 1 MUST encode non-zero (0x4000) so Clients update HUD to KO!
            ushort packedKo = RaceCircuitEngine.EncodeProgress(0, 0, 0f, false);
            Assert.AreNotEqual(0, packedKo, "Registered KO'd car on Lap 1 must encode non-zero.");
            Assert.IsTrue(RaceCircuitEngine.IsEncodedSlotRegistered(packedKo));
            RaceCircuitEngine.DecodeProgress(packedKo, out int koLaps, out int koCps, out _, out bool koAlive);
            Assert.AreEqual(0, koLaps);
            Assert.AreEqual(0, koCps);
            Assert.IsFalse(koAlive);

            // Unregistered unused slot encodes 0 and is excluded from Client standings
            var mirrorTracker = new RaceCircuitEngine.RaceProgressTracker(3);
            mirrorTracker.RegisterActiveCars(4);
            mirrorTracker.ApplyEncodedProgress(0, packed);
            mirrorTracker.ApplyEncodedProgress(1, packedKo);
            mirrorTracker.ApplyEncodedProgress(2, 0);
            mirrorTracker.ApplyEncodedProgress(3, 0);
            var mirrorStandings = mirrorTracker.GetRankedStandings();
            Assert.AreEqual(2, mirrorStandings.Count, "Client standings must exclude unregistered slots.");
            Assert.AreEqual(0, mirrorStandings[0].SlotIndex);
            Assert.IsTrue(mirrorStandings[0].Alive);
            Assert.AreEqual(1, mirrorStandings[1].SlotIndex);
            Assert.IsFalse(mirrorStandings[1].Alive);
        }

        [Test]
        public void RaceCameraAndAi_TrackActiveCarsDynamically_AndSteerAlongCircuit()
        {
            // Close pack -> tighter zoom
            var tightPack = new List<Vector3> { new Vector3(0f, 1f, -38f), new Vector3(6f, 1f, -38f) };
            var tightRig = RaceCircuitEngine.ComputeRaceCameraRig(tightPack, tightPack);

            // Spread pack -> higher zoom-out
            var widePack = new List<Vector3> { new Vector3(-15f, 1f, -38f), new Vector3(15f, 1f, -38f) };
            var wideRig = RaceCircuitEngine.ComputeRaceCameraRig(widePack, widePack);
            Assert.Greater(wideRig.CameraOffset.y, tightRig.CameraOffset.y, "Dynamic Race camera should zoom out as cars spread.");

            // Huge opposite-side spread -> camera MUST stay centered on ALL players' bounding-box midpoint & zoom out to fit everyone!
            var hugePack = new List<Vector3> { new Vector3(-40f, 1f, -44f), new Vector3(40f, 1f, 44f) };
            var humanOnly = new List<Vector3> { new Vector3(-40f, 1f, -44f) };
            var centeredRig = RaceCircuitEngine.ComputeRaceCameraRig(hugePack, humanOnly);
            Assert.AreEqual(0f, centeredRig.FocusPoint.x, 0.05f, "Camera must center on the true midpoint of ALL active cars (X).");
            Assert.AreEqual(0f, centeredRig.FocusPoint.z, 0.05f, "Camera must center on the true midpoint of ALL active cars (Z).");
            Assert.Greater(centeredRig.CameraOffset.y, 85f, "Camera must zoom high enough to keep widely separated racers visible.");

            // AI target at Start/Finish (0,0,-44) should look ahead East (+X) along the straight!
            Vector3 aiGoal = RaceCircuitEngine.ComputeRaceAiTarget(new Vector3(0f, 0f, -44f), 0f, null, null);
            Assert.Greater(aiGoal.x, 8f, "AI at Start/Finish should target ahead along the +X straight.");

            // Edge recovery: AI close to outer curb pulls back safely toward centerline
            Vector3 nearEdge = new Vector3(0f, 0f, -44f - RaceCircuitEngine.TrackHalfWidth * 0.9f);
            Vector3 recoveryGoal = RaceCircuitEngine.ComputeRaceAiTarget(nearEdge, 2.5f, null, null);
            RaceCircuitEngine.ProjectPosition(recoveryGoal, out float recLat);
            Assert.Less(recLat, 1.85f, "AI near cliff edge should steer back onto the safe centerline.");
        }

        [Test]
        public void F048_RaceModeHandling_IsFasterSharperAndBumpsMuchLighterThanDerby()
        {
            // 1. Faster top speed, punchier acceleration, and sharper steering/grip than Derby Mode
            Assert.Greater(RaceCircuitEngine.RaceMaxSpeedMultiplier, DerbyArenaEngine.DerbyMaxSpeedMultiplier * 1.35f,
                "Race Mode must be significantly faster than Derby Mode.");
            Assert.Greater(RaceCircuitEngine.RaceAccelerationMultiplier, DerbyArenaEngine.DerbyAccelerationMultiplier * 1.40f,
                "Race Mode must accelerate much faster out of corners.");
            Assert.Greater(RaceCircuitEngine.RaceLateralGripRate, DerbyArenaEngine.DerbyLateralGripRate * 1.40f,
                "Race Mode must have tighter rail-carving lateral grip.");

            float raceYawHigh = RaceCircuitEngine.ComputeRaceTargetYawRate(1f, 26f, 26f, false);
            float derbyYawHigh = DerbyArenaEngine.ComputeDerbyTargetYawRate(1f, 18f, 18f, false);
            Assert.Greater(raceYawHigh, derbyYawHigh * 1.2f, "Race Mode high-speed cornering yaw should be sharper than Derby.");

            // Crisp stop-turning damping when releasing steer
            float dampedYaw = RaceCircuitEngine.StepRaceYawVelocity(raceYawHigh, 0f, 0.12f);
            Assert.AreEqual(0f, dampedYaw, 0.001f, "Race Mode steering should stop cleanly with zero wobble on release.");

            // 2. Much lighter car-on-car bump impulse than Derby Smash Bros knockback!
            Vector3 raceBump = RaceCircuitEngine.ComputeRaceBumpImpulse(
                Vector3.zero, new Vector3(14f, 0f, 0f),
                new Vector3(2.5f, 0f, 0f), new Vector3(6f, 0f, 0f),
                out float raceStun);
            Vector3 derbySmash = DerbyArenaEngine.ComputeSmashKnockbackImpulse(
                Vector3.zero, new Vector3(14f, 0f, 0f),
                new Vector3(2.5f, 0f, 0f), new Vector3(6f, 0f, 0f),
                out float derbyStun);

            Assert.Greater(raceBump.magnitude, 0.5f, "Race Mode bump should still give noticeable contact feedback.");
            Assert.Less(raceBump.magnitude, derbySmash.magnitude * 0.50f,
                $"Race Mode bump ({raceBump.magnitude:F1}) must push much less than Derby Smash ({derbySmash.magnitude:F1}).");
            Assert.Less(raceBump.y, 1.6f, "Race Mode bump must keep cars planted instead of launching skyward.");
            Assert.LessOrEqual(raceStun, 0.12f, "Race Mode bump stun must be minimal so players stay in control.");
            Assert.Less(raceStun, derbyStun * 0.5f, "Race Mode bump stun should be far shorter than Derby Smash stun.");

            // Gentle side-by-side rub produces zero knockback
            Vector3 lightRub = RaceCircuitEngine.ComputeRaceBumpImpulse(
                Vector3.zero, new Vector3(10f, 0f, 1f),
                new Vector3(0f, 0f, 2.2f), new Vector3(10f, 0f, 0.5f),
                out float lightStun);
            Assert.AreEqual(Vector3.zero, lightRub, "Gentle side-by-side racing rubs should produce zero knockback.");
            Assert.AreEqual(0f, lightStun);

            // F-055 / F-220: Fast 1st-place base speed + balanced progressive catch-up (not extreme slowdown gap!)
            Assert.GreaterOrEqual(RaceCircuitEngine.RaceMaxSpeedMultiplier, 2.10f, "F-220: 1st-place base Race speed must feel genuinely fast.");
            Assert.LessOrEqual(RaceCircuitEngine.RaceLastPlaceCatchUpMaxMultiplier, 1.18f, "F-220: Catch-up gap must stay balanced so 1st place never feels slow.");
            float m1 = RaceCircuitEngine.GetRankCatchUpSpeedMultiplier(1, 4);
            float m2 = RaceCircuitEngine.GetRankCatchUpSpeedMultiplier(2, 4);
            float m3 = RaceCircuitEngine.GetRankCatchUpSpeedMultiplier(3, 4);
            float m4 = RaceCircuitEngine.GetRankCatchUpSpeedMultiplier(4, 4);
            Assert.AreEqual(1.00f, m1, 0.001f, "1st place must stay at 1.00x base speed.");
            Assert.Greater(m2, m1, "2nd place should be slightly faster than 1st.");
            Assert.Greater(m3, m2, "3rd place should be faster than 2nd.");
            Assert.Greater(m4, m3, "4th place (last) should receive the highest catch-up boost.");
            Assert.AreEqual(RaceCircuitEngine.RaceLastPlaceCatchUpMaxMultiplier, m4, 0.001f);
            Assert.AreEqual(RaceCircuitEngine.RaceLastPlaceCatchUpMaxMultiplier,
                RaceCircuitEngine.GetRankCatchUpSpeedMultiplier(2, 2), 0.001f,
                "In a 2-car race, 2nd (last) should receive the full catch-up boost.");
        }

        [Test]
        public void F080_ConstructionYardCircuit_HasSmoothFigure8Crossover_DisambiguatesProgress_AndSyncsOnline()
        {
            // 1. Config toggle & OnlineLobbyState wire serialization
            GameModeConfig.ResetToDefaults();
            Assert.AreEqual(RaceMapType.CoastalCircuit, GameModeConfig.CurrentRaceMapType);
            Assert.IsFalse(GameModeConfig.IsConstructionRaceMap);
            Assert.AreEqual("COASTAL CIRCUIT", GameModeConfig.GetRaceMapDisplayName(RaceMapType.CoastalCircuit));

            GameModeConfig.ToggleRaceMapType();
            Assert.AreEqual(RaceMapType.ConstructionYard, GameModeConfig.CurrentRaceMapType);
            Assert.IsTrue(GameModeConfig.IsConstructionRaceMap);
            Assert.AreEqual("CONSTRUCTION YARD", GameModeConfig.GetRaceMapDisplayName(RaceMapType.ConstructionYard));

            var lobby = new OnlineLobbyState
            {
                RoomName = "Construction Cup",
                Mode = MatchMode.RaceMode,
                RaceMapType = RaceMapType.ConstructionYard
            };
            var wire = OnlineLobbyState.Deserialize(lobby.Serialize());
            Assert.AreEqual(MatchMode.RaceMode, wire.Mode);
            Assert.AreEqual(RaceMapType.ConstructionYard, wire.RaceMapType);

            // 2. Smoothness: zero inner/outer edge pinching anywhere on the 595m Figure-8 spline
            RaceTrackSample[] samples = RaceCircuitEngine.GetCenterlineSamples(RaceMapType.ConstructionYard);
            Assert.AreEqual(RaceCircuitEngine.RibbonSampleCount, samples.Length);
            Assert.Greater(RaceCircuitEngine.GetTotalTrackLength(RaceMapType.ConstructionYard), 500f);

            int n = samples.Length;
            int pass1CrossIdx = -1;
            int pass2CrossIdx = -1;
            float bestPass1Dist = float.MaxValue;
            float bestPass2Dist = float.MaxValue;

            for (int i = 0; i < n; i++)
            {
                RaceTrackSample cur = samples[i];
                RaceTrackSample nxt = samples[(i + 1) % n];
                Vector3 leftStep = (nxt.Position - nxt.Right * RaceCircuitEngine.TrackHalfWidth) - (cur.Position - cur.Right * RaceCircuitEngine.TrackHalfWidth);
                Vector3 rightStep = (nxt.Position + nxt.Right * RaceCircuitEngine.TrackHalfWidth) - (cur.Position + cur.Right * RaceCircuitEngine.TrackHalfWidth);
                Assert.Greater(Vector3.Dot(leftStep, cur.Forward), 0.25f, $"Construction left track edge pinched at sample {i}!");
                Assert.Greater(Vector3.Dot(rightStep, cur.Forward), 0.25f, $"Construction right track edge pinched at sample {i}!");

                float dCross = Vector3.Distance(cur.Position, RaceCircuitEngine.ConstructionCrossoverCenter);
                if (i < n / 2 && dCross < bestPass1Dist)
                {
                    bestPass1Dist = dCross;
                    pass1CrossIdx = i;
                }
                else if (i >= n / 2 && dCross < bestPass2Dist)
                {
                    bestPass2Dist = dCross;
                    pass2CrossIdx = i;
                }
            }

            // Verify exact ~90-degree 4-way crossover at (0, 0, 6)!
            Assert.Less(bestPass1Dist, 2.0f, "Pass 1 must pass directly through ConstructionCrossoverCenter.");
            Assert.Less(bestPass2Dist, 2.0f, "Pass 2 must pass directly through ConstructionCrossoverCenter.");
            float crossDot = Mathf.Abs(Vector3.Dot(samples[pass1CrossIdx].Forward, samples[pass2CrossIdx].Forward));
            Assert.Less(crossDot, 0.12f, $"Figure-8 crossover must be ~90 degrees perpendicular (actual |dot|={crossDot:F3}).");

            // 3. Disambiguation: ProjectPosition + ComputeRaceAiTarget with hintProgress01 MUST stay locked to active pass at (0, 0, 6)!
            float pass1Prog = samples[pass1CrossIdx].Progress01;
            float pass2Prog = samples[pass2CrossIdx].Progress01;

            RaceTrackSample projPass1 = RaceCircuitEngine.ProjectPosition(RaceCircuitEngine.ConstructionCrossoverCenter, pass1Prog, out _, RaceMapType.ConstructionYard);
            RaceTrackSample projPass2 = RaceCircuitEngine.ProjectPosition(RaceCircuitEngine.ConstructionCrossoverCenter, pass2Prog, out _, RaceMapType.ConstructionYard);
            Assert.Greater(Vector3.Dot(projPass1.Forward, Vector3.forward), 0.90f, "Pass 1 projection at crossover must keep heading North (+Z).");
            Assert.Greater(Vector3.Dot(projPass2.Forward, Vector3.left), 0.90f, "Pass 2 projection at crossover must keep heading West (-X).");

            Vector3 aiGoalPass1 = RaceCircuitEngine.ComputeRaceAiTarget(RaceCircuitEngine.ConstructionCrossoverCenter, 0f, null, null, pass1Prog, RaceMapType.ConstructionYard);
            Vector3 aiGoalPass2 = RaceCircuitEngine.ComputeRaceAiTarget(RaceCircuitEngine.ConstructionCrossoverCenter, 0f, null, null, pass2Prog, RaceMapType.ConstructionYard);
            Assert.Greater(aiGoalPass1.z, RaceCircuitEngine.ConstructionCrossoverCenter.z + 8f, "AI on Pass 1 must continue straight North (+Z) through crossover!");
            Assert.Less(aiGoalPass2.x, RaceCircuitEngine.ConstructionCrossoverCenter.x - 8f, "AI on Pass 2 must continue straight West (-X) through crossover!");

            // 4. All 8 sequential checkpoints must be safely clear of the central crossover (> CheckpointTriggerRadius)
            RaceCheckpoint[] cps = RaceCircuitEngine.GetCheckpoints(RaceMapType.ConstructionYard);
            Assert.AreEqual(RaceCircuitEngine.CheckpointCount, cps.Length);
            for (int c = 0; c < cps.Length; c++)
            {
                float d = Vector3.Distance(cps[c].Position, RaceCircuitEngine.ConstructionCrossoverCenter);
                Assert.Greater(d, RaceCircuitEngine.CheckpointTriggerRadius + 2.0f,
                    $"Construction CP {c} must stay clear of crossover trigger overlap (dist={d:F1}m).");
            }

            // 5. All 12 item boxes lie cleanly on tarmac and stay outside the central crossover clash pad
            Vector3[] boxes = RaceCircuitEngine.ComputeItemBoxPositions(RaceMapType.ConstructionYard);
            Assert.AreEqual(RaceCircuitEngine.RaceItemBoxCount, boxes.Length);
            for (int b = 0; b < boxes.Length; b++)
            {
                RaceCircuitEngine.ProjectPosition(boxes[b], -1f, out float lat, RaceMapType.ConstructionYard);
                Assert.Less(lat, RaceCircuitEngine.TrackHalfWidth * 0.65f, $"Construction item box {b} must sit on tarmac.");
                Assert.IsFalse(RaceCircuitEngine.IsInsideConstructionCrossover(boxes[b], 10f),
                    $"Construction item box {b} must not clutter the central crossover.");
            }

            // 6. Full 3-lap progression tracker works cleanly on Construction Yard
            var tracker = new RaceCircuitEngine.RaceProgressTracker(3, RaceMapType.ConstructionYard);
            tracker.RegisterActiveCars(2);
            for (int lap = 1; lap <= 3; lap++)
            {
                for (int c = 1; c < cps.Length; c++)
                    Assert.IsFalse(tracker.UpdateCar(0, cps[c].Position, true));
                Assert.IsTrue(tracker.UpdateCar(0, cps[0].Position, true));
                Assert.AreEqual(lap, tracker.GetCompletedLaps(0));
            }
            Assert.IsTrue(tracker.TryGetWinner(out int winSlot, out bool byRace));
            Assert.AreEqual(0, winSlot);
            Assert.IsTrue(byRace);
        }

        [Test]
        public void F084_MultiplayerRandomMode_CyclesCleanly_RollsAllModesAndMaps_AndSerializesOnline()
        {
            GameModeConfig.ResetToDefaults();
            Assert.IsFalse(GameModeConfig.IsRandomMatchEnabled);
            Assert.AreEqual(MatchMode.Deathmatch, GameModeConfig.CurrentMode);

            // Cycle forward across all 6 multiplayer selections: Deathmatch -> CrownRush -> RaceMode -> Random -> Tournament -> Scrap -> Deathmatch
            GameModeConfig.CycleMultiplayerModeSelection(1);
            Assert.IsFalse(GameModeConfig.IsRandomMatchEnabled);
            Assert.IsFalse(GameModeConfig.IsTournamentModeEnabled);
            Assert.AreEqual(MatchMode.CrownRush, GameModeConfig.CurrentMode);

            GameModeConfig.CycleMultiplayerModeSelection(1);
            Assert.IsFalse(GameModeConfig.IsRandomMatchEnabled);
            Assert.IsFalse(GameModeConfig.IsTournamentModeEnabled);
            Assert.AreEqual(MatchMode.RaceMode, GameModeConfig.CurrentMode);

            GameModeConfig.CycleMultiplayerModeSelection(1);
            Assert.IsTrue(GameModeConfig.IsRandomMatchEnabled, "4th multiplayer selection must be Random.");
            Assert.IsFalse(GameModeConfig.IsTournamentModeEnabled);

            GameModeConfig.CycleMultiplayerModeSelection(1);
            Assert.IsFalse(GameModeConfig.IsRandomMatchEnabled);
            Assert.IsTrue(GameModeConfig.IsTournamentModeEnabled, "5th multiplayer selection must be Tournament.");

            GameModeConfig.CycleMultiplayerModeSelection(1);
            Assert.IsFalse(GameModeConfig.IsRandomMatchEnabled);
            Assert.IsFalse(GameModeConfig.IsTournamentModeEnabled);
            Assert.AreEqual(MatchMode.Scrap, GameModeConfig.CurrentMode, "6th multiplayer selection must be Scrap (Ferralla).");

            GameModeConfig.CycleMultiplayerModeSelection(1);
            Assert.IsFalse(GameModeConfig.IsRandomMatchEnabled);
            Assert.IsFalse(GameModeConfig.IsTournamentModeEnabled);
            Assert.AreEqual(MatchMode.Deathmatch, GameModeConfig.CurrentMode);

            // Select Random and roll 200 matches with deterministic RNG -> must cover all 3 modes & all maps!
            GameModeConfig.SelectRandomMatchMode();
            Assert.IsTrue(GameModeConfig.IsRandomMatchEnabled);

            var rng = new System.Random(20261214);
            var seenModes = new HashSet<MatchMode>();
            var seenArenaMaps = new HashSet<ArenaMapType>();
            var seenRaceMaps = new HashSet<RaceMapType>();

            for (int i = 0; i < 200; i++)
            {
                string label = GameModeConfig.RollRandomMatch(rng);
                Assert.IsFalse(string.IsNullOrEmpty(label));
                Assert.IsTrue(GameModeConfig.IsRandomMatchEnabled, "Rolling a match must keep Random mode active for subsequent matches.");
                Assert.AreNotEqual(MatchMode.HotPotato, GameModeConfig.CurrentMode, "Random mode must never pick legacy HotPotato.");

                seenModes.Add(GameModeConfig.CurrentMode);
                if (GameModeConfig.IsRaceMode)
                    seenRaceMaps.Add(GameModeConfig.CurrentRaceMapType);
                else
                    seenArenaMaps.Add(GameModeConfig.CurrentMapType);
            }

            Assert.IsTrue(seenModes.Contains(MatchMode.Deathmatch), "Random must roll Deathmatch.");
            Assert.IsTrue(seenModes.Contains(MatchMode.CrownRush), "Random must roll CrownRush.");
            Assert.IsTrue(seenModes.Contains(MatchMode.RaceMode), "Random must roll RaceMode.");
            Assert.IsTrue(seenArenaMaps.Contains(ArenaMapType.Road), "Random must roll Road.");
            Assert.IsTrue(seenArenaMaps.Contains(ArenaMapType.DerbyArena), "Random must roll DerbyArena.");
            Assert.IsTrue(seenArenaMaps.Contains(ArenaMapType.ToiletArena), "Random must roll ToiletArena.");
            Assert.IsTrue(seenRaceMaps.Contains(RaceMapType.CoastalCircuit), "Random must roll CoastalCircuit.");
            Assert.IsTrue(seenRaceMaps.Contains(RaceMapType.ConstructionYard), "Random must roll ConstructionYard.");

            // OnlineLobbyState wire round-trip preserves RandomMatchEnabled + rolled concrete Mode/Map
            var lobby = new OnlineLobbyState
            {
                RoomName = "Party Shuffle",
                Mode = MatchMode.RaceMode,
                RaceMapType = RaceMapType.ConstructionYard,
                RandomMatchEnabled = true
            };
            var wire = OnlineLobbyState.Deserialize(lobby.Serialize());
            Assert.IsTrue(wire.RandomMatchEnabled);
            Assert.AreEqual(MatchMode.RaceMode, wire.Mode);
            Assert.AreEqual(RaceMapType.ConstructionYard, wire.RaceMapType);

            // Campaign always disables Random mode so Single-Player levels stay deterministic
            CampaignSession.PrepareLevel(1, pendingAutoLaunch: false);
            Assert.IsFalse(GameModeConfig.IsRandomMatchEnabled);
            CampaignSession.ResetForTests();
        }

        [Test]
        public void F165_RaceStandingsHudSmoother_SerializesTransitions_SuppressesNeckAndNeckFlicker_AndInterpolatesProjection()
        {
            // 1. Sub-segment continuous projection produces strictly monotonic progress between adjacent samples (no 3m jumps!)
            RaceTrackSample[] samples = RaceCircuitEngine.GetCenterlineSamples(RaceMapType.CoastalCircuit);
            Vector3 pA = Vector3.Lerp(samples[10].Position, samples[11].Position, 0.25f);
            Vector3 pB = Vector3.Lerp(samples[10].Position, samples[11].Position, 0.75f);
            RaceTrackSample projA = RaceCircuitEngine.ProjectPosition(pA, samples[10].Progress01, out _, RaceMapType.CoastalCircuit);
            RaceTrackSample projB = RaceCircuitEngine.ProjectPosition(pB, samples[10].Progress01, out _, RaceMapType.CoastalCircuit);
            Assert.Greater(projB.Progress01, projA.Progress01 + 0.001f,
                "F-165: ProjectPosition must interpolate smoothly within a segment instead of quantizing to discrete samples.");

            // 2. Continuous progress has zero step jump across checkpoint triggers or Start/Finish wrap-around
            float beforeStartLine = RaceCircuitEngine.ComputeContinuousRaceProgress(new RaceCarStanding
            {
                SlotIndex = 0, CompletedLaps = 0, PassedCheckpoints = RaceCircuitEngine.CheckpointCount - 1, SplineProgress01 = 0.985f, Alive = true
            });
            float afterStartLine = RaceCircuitEngine.ComputeContinuousRaceProgress(new RaceCarStanding
            {
                SlotIndex = 0, CompletedLaps = 1, PassedCheckpoints = 0, SplineProgress01 = 0.985f, Alive = true
            });
            Assert.AreEqual(beforeStartLine, afterStartLine, 0.0001f,
                "F-165: Continuous race progress must be seamless across Start/Finish trigger.");

            var smoother = new RaceCircuitEngine.RaceStandingsHudSmoother();

            List<RaceCarStanding> MakeTwo(float p0, float p1, int l0 = 0, int l1 = 0, int cp0 = 1, int cp1 = 1, bool a0 = true, bool a1 = true)
            {
                var list = new List<RaceCarStanding>
                {
                    new RaceCarStanding { SlotIndex = 0, CompletedLaps = l0, PassedCheckpoints = cp0, SplineProgress01 = p0, Alive = a0 },
                    new RaceCarStanding { SlotIndex = 1, CompletedLaps = l1, PassedCheckpoints = cp1, SplineProgress01 = p1, Alive = a1 }
                };
                list.Sort((x, y) =>
                {
                    if (x.Alive != y.Alive) return x.Alive ? -1 : 1;
                    float px = RaceCircuitEngine.ComputeContinuousRaceProgress(x);
                    float py = RaceCircuitEngine.ComputeContinuousRaceProgress(y);
                    return py.CompareTo(px);
                });
                for (int i = 0; i < list.Count; i++) { var s = list[i]; s.Rank = i + 1; list[i] = s; }
                return list;
            }

            // Initialize settled to [P1, P2]
            Assert.AreEqual(RaceCircuitEngine.StandingsHudUpdateResult.Initialized,
                smoother.Update(MakeTwo(0.200f, 0.195f), 0.016f));
            Assert.AreEqual(0, smoother.DisplayedStandings[0].SlotIndex);
            Assert.IsFalse(smoother.IsBusy);

            // 3. Neck-and-neck rapid oscillation (trading 0.004 lead every 0.08s for 3.0s) must cause ZERO UI swaps!
            int flickerSwaps = 0;
            for (int step = 0; step < 180; step++)
            {
                bool flip = (step / 5) % 2 == 1;
                var raw = flip ? MakeTwo(0.210f, 0.214f) : MakeTwo(0.214f, 0.210f);
                if (smoother.Update(raw, 1f / 60f) == RaceCircuitEngine.StandingsHudUpdateResult.Swapped)
                    flickerSwaps++;
            }
            Assert.AreEqual(0, flickerSwaps, "F-165: Rapid close side-by-side nose trading must produce ZERO epileptic UI swaps.");
            Assert.AreEqual(0, smoother.DisplayedStandings[0].SlotIndex);

            // 4. Close sustained overtake (tiny 0.005 lead held continuously >= CloseSwapDwellSeconds) swaps calmly ONCE!
            bool swappedClose = false;
            for (int step = 0; step < 35; step++)
            {
                var res = smoother.Update(MakeTwo(0.250f, 0.255f), 0.02f);
                if (res == RaceCircuitEngine.StandingsHudUpdateResult.Swapped)
                {
                    swappedClose = true;
                    break;
                }
            }
            Assert.IsTrue(swappedClose, "F-165: Sustained close lead must eventually commit cleanly.");
            Assert.AreEqual(1, smoother.DisplayedStandings[0].SlotIndex, "Slot 1 should now be displayed 1ST.");
            Assert.IsTrue(smoother.IsTransitioning, "Swap must enter serialized transition lock.");

            // 5. STRICT SERIALIZATION: Even if Slot 0 immediately jumps way ahead (+0.15) mid-transition,
            // HUD MUST wait for the active slide AND post-swap settle hold to finish before updating again!
            float halfTransition = RaceCircuitEngine.StandingsSwapTransitionDuration * 0.5f;
            Assert.AreEqual(RaceCircuitEngine.StandingsHudUpdateResult.Unchanged,
                smoother.Update(MakeTwo(0.450f, 0.260f, l0: 1, cp0: 2), halfTransition));
            Assert.IsTrue(smoother.IsTransitioning, "Must still be finishing the first position swap.");
            Assert.AreEqual(1, smoother.DisplayedStandings[0].SlotIndex, "Displayed order MUST stay frozen until first swap finishes.");
            // Lap metadata on frozen slots still updates live without shifting ranks!
            Assert.AreEqual(1, smoother.DisplayedStandings[1].CompletedLaps, "Lap metadata should stay live during transition.");

            // Finish slide -> enters post-swap settle hold (still locked!)
            Assert.AreEqual(RaceCircuitEngine.StandingsHudUpdateResult.Unchanged,
                smoother.Update(MakeTwo(0.450f, 0.260f, l0: 1, cp0: 2), halfTransition + 0.02f));
            Assert.IsFalse(smoother.IsTransitioning);
            Assert.IsTrue(smoother.IsInSettleHold, "Should hold settled positions briefly before starting the next swap.");
            Assert.AreEqual(1, smoother.DisplayedStandings[0].SlotIndex);

            // Still inside settle hold -> remains frozen
            Assert.AreEqual(RaceCircuitEngine.StandingsHudUpdateResult.Unchanged,
                smoother.Update(MakeTwo(0.450f, 0.260f, l0: 1, cp0: 2), RaceCircuitEngine.StandingsPostSwapHoldDuration * 0.5f));
            Assert.AreEqual(1, smoother.DisplayedStandings[0].SlotIndex);

            // Once settle hold finishes -> NOW commits the next position swap cleanly!
            Assert.AreEqual(RaceCircuitEngine.StandingsHudUpdateResult.Swapped,
                smoother.Update(MakeTwo(0.450f, 0.260f, l0: 1, cp0: 2), RaceCircuitEngine.StandingsPostSwapHoldDuration * 0.6f));
            Assert.AreEqual(0, smoother.DisplayedStandings[0].SlotIndex, "After slide + settle hold, Slot 0 must cleanly swap back into 1ST.");
            Assert.IsTrue(smoother.IsTransitioning);
        }
    }
}
