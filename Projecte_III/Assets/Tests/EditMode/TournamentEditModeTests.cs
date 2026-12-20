using System.Collections.Generic;
using MotorBrawl.Core;
using NUnit.Framework;

namespace MotorBrawl.Tests.EditMode
{
    public class TournamentEditModeTests
    {
        [SetUp]
        public void SetUp()
        {
            TournamentSession.ResetForTests();
            GameModeConfig.ResetToDefaults();
        }

        [TearDown]
        public void TearDown()
        {
            TournamentSession.ResetForTests();
            GameModeConfig.ResetToDefaults();
        }

        [Test]
        public void F173_MarioKartPlacementScoring_AwardsDescendingPointsToAllFourPlayers_AndRanksPodiumAndFourthOffPodium()
        {
            Assert.AreEqual(10, TournamentEngine.GetPointsForPlacement(1));
            Assert.AreEqual(6, TournamentEngine.GetPointsForPlacement(2));
            Assert.AreEqual(3, TournamentEngine.GetPointsForPlacement(3));
            Assert.AreEqual(1, TournamentEngine.GetPointsForPlacement(4));
            Assert.Greater(TournamentEngine.GetPointsForPlacement(1), TournamentEngine.GetPointsForPlacement(2));
            Assert.Greater(TournamentEngine.GetPointsForPlacement(2), TournamentEngine.GetPointsForPlacement(3));
            Assert.Greater(TournamentEngine.GetPointsForPlacement(3), TournamentEngine.GetPointsForPlacement(4));

            var engine = new TournamentEngine(
                totalRounds: 4,
                cupPreset: TournamentCupPreset.AllModesGrandPrix,
                activeSlots: new[] { true, true, true, true },
                isCpu: new[] { false, true, true, true },
                names: new[] { "P1", "CPU 2", "CPU 3", "CPU 4" },
                colorIndices: new[] { 7, 0, 11, 4 },
                hats: new[] { HatId.RoyalCrown, HatId.TopHat, HatId.VikingHelmet, HatId.TrafficCone });

            Assert.AreEqual(4, engine.TotalRounds);
            Assert.AreEqual(0, engine.CompletedRounds);
            Assert.IsFalse(engine.IsFinished);

            // Round 1: P1 1st (+10), CPU2 2nd (+6), CPU3 3rd (+3), CPU4 4th (+1)
            Assert.IsFalse(engine.RecordRoundPlacements(new[] { 0, 1, 2, 3 }));
            Assert.AreEqual(TournamentPhase.BetweenRounds, engine.Phase);
            Assert.AreEqual(10, engine.GetScore(0));
            Assert.AreEqual(6, engine.GetScore(1));
            Assert.AreEqual(3, engine.GetScore(2));
            Assert.AreEqual(1, engine.GetScore(3));
            Assert.AreEqual(10, engine.GetLastRoundDelta(0));
            Assert.AreEqual(1, engine.GetLastRoundDelta(3));
            Assert.IsTrue(engine.AdvanceToNextRound(out TournamentRoundSpec round2));
            Assert.AreEqual(2, round2.RoundNumber);

            // Round 2: CPU2 1st (+10 -> 16), P1 2nd (+6 -> 16), CPU3 3rd (+3 -> 6), CPU4 4th (+1 -> 2)
            Assert.IsFalse(engine.RecordRoundPlacements(new[] { 1, 0, 2, 3 }));
            Assert.AreEqual(16, engine.GetScore(0));
            Assert.AreEqual(16, engine.GetScore(1));
            // Tiebreak: same points (16) and same round wins (1), CPU2 won more recently (Round 2 > Round 1)
            var midStandings = engine.GetRankedStandings();
            Assert.AreEqual(1, midStandings[0].SlotIndex, "Most recent round win should break an equal-points tie.");
            Assert.AreEqual(0, midStandings[1].SlotIndex);
            Assert.IsTrue(engine.AdvanceToNextRound(out _));

            // Round 3: P1 1st (+10 -> 26), CPU3 2nd (+6 -> 12), CPU2 3rd (+3 -> 19), CPU4 4th (+1 -> 3)
            Assert.IsFalse(engine.RecordRoundPlacements(new[] { 0, 2, 1, 3 }));
            Assert.IsTrue(engine.AdvanceToNextRound(out _));

            // Round 4 (Final): P1 1st (+10 -> 36), CPU2 2nd (+6 -> 25), CPU3 3rd (+3 -> 15), CPU4 4th (+1 -> 4)
            Assert.IsTrue(engine.RecordRoundPlacements(new[] { 0, 1, 2, 3 }));
            Assert.IsTrue(engine.IsFinished);
            Assert.AreEqual(TournamentPhase.FinalPodium, engine.Phase);

            TournamentStandingEntry[] finalStandings = engine.GetRankedStandings();
            Assert.AreEqual(4, finalStandings.Length);

            // 1st wins the Golden Cup & stands on the podium
            Assert.AreEqual(0, finalStandings[0].SlotIndex);
            Assert.AreEqual(1, finalStandings[0].Rank);
            Assert.AreEqual(36, finalStandings[0].Points);
            Assert.IsTrue(finalStandings[0].WinsCup);
            Assert.IsTrue(finalStandings[0].IsOnPodium);
            Assert.IsFalse(finalStandings[0].IsOffPodium);

            // 2nd & 3rd stand on the podium
            Assert.AreEqual(1, finalStandings[1].SlotIndex);
            Assert.AreEqual(2, finalStandings[1].Rank);
            Assert.AreEqual(25, finalStandings[1].Points);
            Assert.IsTrue(finalStandings[1].IsOnPodium);
            Assert.IsFalse(finalStandings[1].WinsCup);

            Assert.AreEqual(2, finalStandings[2].SlotIndex);
            Assert.AreEqual(3, finalStandings[2].Rank);
            Assert.AreEqual(15, finalStandings[2].Points);
            Assert.IsTrue(finalStandings[2].IsOnPodium);

            // 4th explicitly stands OFF the podium
            Assert.AreEqual(3, finalStandings[3].SlotIndex);
            Assert.AreEqual(4, finalStandings[3].Rank);
            Assert.AreEqual(4, finalStandings[3].Points);
            Assert.IsFalse(finalStandings[3].IsOnPodium);
            Assert.IsTrue(finalStandings[3].IsOffPodium);
        }

        [Test]
        public void F173_AllModesAndMapsSupported_AcrossCupPresetsAndRandomMix()
        {
            // Default 4-round All-Modes Grand Prix covers Road, Derby, Toilet, Crown Rush, and Race!
            TournamentRoundSpec[] gp4 = TournamentEngine.BuildSchedule(4, TournamentCupPreset.AllModesGrandPrix);
            Assert.AreEqual(4, gp4.Length);
            Assert.AreEqual(MatchMode.Deathmatch, gp4[0].Mode);
            Assert.AreEqual(ArenaMapType.Road, gp4[0].ArenaMap);
            Assert.AreEqual(ArenaMapType.DerbyArena, gp4[1].ArenaMap);
            Assert.AreEqual(MatchMode.CrownRush, gp4[2].Mode);
            Assert.AreEqual(ArenaMapType.ToiletArena, gp4[2].ArenaMap);
            Assert.AreEqual(MatchMode.RaceMode, gp4[3].Mode);

            // Focused cups stay cleanly within Road / Derby+Toilet / Race / Crown Rush
            TournamentRoundSpec[] roadCup = TournamentEngine.BuildSchedule(4, TournamentCupPreset.RoadCup);
            for (int i = 0; i < roadCup.Length; i++)
                Assert.AreEqual(ArenaMapType.Road, roadCup[i].ArenaMap);

            TournamentRoundSpec[] raceCup = TournamentEngine.BuildSchedule(4, TournamentCupPreset.RaceCup);
            for (int i = 0; i < raceCup.Length; i++)
                Assert.AreEqual(MatchMode.RaceMode, raceCup[i].Mode);

            TournamentRoundSpec[] crownCup = TournamentEngine.BuildSchedule(4, TournamentCupPreset.CrownCup);
            for (int i = 0; i < crownCup.Length; i++)
                Assert.AreEqual(MatchMode.CrownRush, crownCup[i].Mode);

            // Random Mix spans every mode and map across multiple seeds
            var rng = new System.Random(20261220);
            var seenModes = new HashSet<MatchMode>();
            var seenArenaMaps = new HashSet<ArenaMapType>();
            var seenRaceMaps = new HashSet<RaceMapType>();
            for (int run = 0; run < 20; run++)
            {
                TournamentRoundSpec[] mix = TournamentEngine.BuildSchedule(5, TournamentCupPreset.RandomMixCup, rng);
                Assert.AreEqual(5, mix.Length);
                for (int i = 0; i < mix.Length; i++)
                {
                    seenModes.Add(mix[i].Mode);
                    if (mix[i].Mode == MatchMode.RaceMode) seenRaceMaps.Add(mix[i].RaceMap);
                    else seenArenaMaps.Add(mix[i].ArenaMap);
                }
            }
            Assert.IsTrue(seenModes.Contains(MatchMode.Deathmatch));
            Assert.IsTrue(seenModes.Contains(MatchMode.CrownRush));
            Assert.IsTrue(seenModes.Contains(MatchMode.RaceMode));
            Assert.IsTrue(seenArenaMaps.Contains(ArenaMapType.Road));
            Assert.IsTrue(seenArenaMaps.Contains(ArenaMapType.DerbyArena));
            Assert.IsTrue(seenArenaMaps.Contains(ArenaMapType.ToiletArena));
            Assert.IsTrue(seenRaceMaps.Contains(RaceMapType.CoastalCircuit));
            Assert.IsTrue(seenRaceMaps.Contains(RaceMapType.ConstructionYard));
        }

        [Test]
        public void F173_GameModeConfigAndOnlinePackets_PersistAndRoundTripCleanly()
        {
            GameModeConfig.SelectTournamentMode();
            Assert.IsTrue(GameModeConfig.IsTournamentModeEnabled);
            Assert.IsFalse(GameModeConfig.IsRandomMatchEnabled);

            GameModeConfig.CycleTournamentRoundCount(1); // 4 -> 5
            Assert.AreEqual(5, GameModeConfig.TournamentRoundCount);
            GameModeConfig.CycleTournamentRoundCount(1); // 5 -> 3
            Assert.AreEqual(3, GameModeConfig.TournamentRoundCount);
            GameModeConfig.CycleTournamentCupPreset(1);
            Assert.AreEqual(TournamentCupPreset.RoadCup, GameModeConfig.CurrentTournamentCup);

            // OnlineLobbyState wire round-trip
            var lobby = new OnlineLobbyState
            {
                RoomName = "Grand Prix Room",
                TournamentModeEnabled = true,
                TournamentRoundCount = 5,
                TournamentCup = TournamentCupPreset.DerbyCup
            };
            var parsedLobby = OnlineLobbyState.Deserialize(lobby.Serialize());
            Assert.IsTrue(parsedLobby.TournamentModeEnabled);
            Assert.AreEqual(5, parsedLobby.TournamentRoundCount);
            Assert.AreEqual(TournamentCupPreset.DerbyCup, parsedLobby.TournamentCup);

            // OnlineTournamentSyncPacket full round-trip
            var eng = TournamentSession.StartNewTournament(
                4,
                TournamentCupPreset.AllModesGrandPrix,
                new[] { true, true, true, true },
                new[] { false, false, true, true },
                new[] { "Host (P1)", "Xavi", "CPU 3", "CPU 4" },
                new[] { 7, 0, 11, 4 },
                new[] { HatId.GoldenHat, HatId.RoyalCrown, HatId.PropellerCap, HatId.TrafficCone });
            eng.RecordRoundPlacements(new[] { 1, 0, 2, 3 });

            byte[] wireBytes = eng.BuildNetworkPacket().Serialize();
            Assert.IsTrue(OnlineTournamentSyncPacket.TryDeserialize(wireBytes, out OnlineTournamentSyncPacket decoded));
            TournamentEngine restored = TournamentEngine.FromNetworkPacket(decoded);
            Assert.AreEqual(4, restored.TotalRounds);
            Assert.AreEqual(1, restored.CompletedRounds);
            Assert.AreEqual(TournamentPhase.BetweenRounds, restored.Phase);
            Assert.AreEqual(10, restored.GetScore(1));
            Assert.AreEqual(6, restored.GetScore(0));
            Assert.AreEqual(3, restored.GetScore(2));
            Assert.AreEqual(1, restored.GetScore(3));
            Assert.AreEqual("Xavi", restored.GetSlotName(1));
            Assert.AreEqual(HatId.RoyalCrown, restored.GetSlotHat(1));

            // Campaign always clears Tournament mode cleanly
            CampaignSession.PrepareLevel(1, pendingAutoLaunch: false);
            Assert.IsFalse(GameModeConfig.IsTournamentModeEnabled);
            Assert.IsFalse(TournamentSession.IsActive);
            CampaignSession.ResetForTests();
        }

        [Test]
        public void F175_PreviousStandingsAndRankChangeDeltas_TrackExactBeforeAndAfterOrder()
        {
            var eng = new TournamentEngine(
                totalRounds: 4,
                cupPreset: TournamentCupPreset.AllModesGrandPrix,
                activeSlots: new[] { true, true, true, true },
                isCpu: new[] { false, true, true, true },
                names: new[] { "P1", "CPU 2", "CPU 3", "CPU 4" });

            // Round 1: P1 1st (10), CPU2 2nd (6), CPU3 3rd (3), CPU4 4th (1)
            eng.RecordRoundPlacements(new[] { 0, 1, 2, 3 });
            eng.AdvanceToNextRound(out _);

            // Round 2: Huge comeback! CPU4 wins 1st (+10 -> 11 pts!), CPU3 2nd (+6 -> 9 pts), CPU2 3rd (+3 -> 9 pts), P1 4th (+1 -> 11 pts)
            eng.RecordRoundPlacements(new[] { 3, 2, 1, 0 });
            TournamentStandingEntry[] s = eng.GetRankedStandings();

            // CPU4 jumped from 4th -> 1st (11 pts, most recent round win breaks tie with P1!)
            Assert.AreEqual(3, s[0].SlotIndex);
            Assert.AreEqual(1, s[0].Rank);
            Assert.AreEqual(4, s[0].PreviousRank, "CPU4 was 4th before Round 2.");
            Assert.AreEqual(1, s[0].PreviousPoints, "CPU4 had 1 pt before Round 2.");
            Assert.AreEqual(11, s[0].Points);
            Assert.AreEqual(+3, s[0].RankChange, "CPU4 climbed +3 positions!");

            // P1 dropped from 1st -> 2nd
            Assert.AreEqual(0, s[1].SlotIndex);
            Assert.AreEqual(2, s[1].Rank);
            Assert.AreEqual(1, s[1].PreviousRank, "P1 was 1st before Round 2.");
            Assert.AreEqual(10, s[1].PreviousPoints);
            Assert.AreEqual(-1, s[1].RankChange, "P1 dropped -1 position!");

            // Network round-trip reconstructs previous points & pre-round ranks cleanly
            TournamentEngine restored = TournamentEngine.FromNetworkPacket(
                OnlineTournamentSyncPacket.Deserialize(eng.BuildNetworkPacket().Serialize()));
            var rs = restored.GetRankedStandings();
            Assert.AreEqual(4, rs[0].PreviousRank);
            Assert.AreEqual(1, rs[0].PreviousPoints);
            Assert.AreEqual(+3, rs[0].RankChange);
        }
    }
}
