using System;
using System.Collections.Generic;
using System.IO;
using MotorBrawl.Core;
using NUnit.Framework;
using UnityEngine;

namespace MotorBrawl.Tests.EditMode
{
    /// <summary>
    /// F-146: Targeted regression suite verifying protocol fuzzing/OOM safety, NaN/Infinity guards,
    /// sparse Online slot tracking, negative save-data clamping, and malformed JSON resilience.
    /// </summary>
    public class BackendHardeningEditModeTests
    {
        [Test]
        public void OnlineProtocol_TryDeserialize_RejectsTruncatedAndOversizedStringsWithoutOom()
        {
            // Craft a malicious LEB128 7-bit string length prefix claiming ~2 GB of string data in 12 bytes
            byte[] maliciousLobby =
            {
                0xFF, 0xFF, 0xFF, 0xFF, 0x07, // ~2,147,483,647 bytes
                0x41, 0x42, 0x43, 0x44, 0x45, 0x46, 0x47
            };
            Assert.IsFalse(OnlineLobbyState.TryDeserialize(maliciousLobby, out _));
            Assert.IsFalse(OnlineLobbyState.TryDeserialize(null, out _));
            Assert.IsFalse(OnlineLobbyState.TryDeserialize(new byte[] { 1, 2, 3 }, out _));

            // Malicious oversized string prefix in OnlineChatPacket
            byte[] maliciousChat = { 0x00, 0xFF, 0xFF, 0xFF, 0xFF, 0x07, 0x41, 0x42 };
            Assert.IsFalse(OnlineChatPacket.TryDeserialize(maliciousChat, out _));

            // Truncated buffers across all wire packet structs
            Assert.IsFalse(OnlineWorldSnapshot.TryDeserialize(new byte[12], out _));
            Assert.IsFalse(OnlineInputPacket.TryDeserialize(new byte[3], out _));
            Assert.IsFalse(OnlineTileSpawnPacket.TryDeserialize(new byte[10], out _));
            Assert.IsFalse(OnlineItemEventPacket.TryDeserialize(new byte[5], out _));
            Assert.IsFalse(OnlineWorldObjectPacket.TryDeserialize(new byte[8], out _));
        }

        [Test]
        public void OnlineProtocol_TryDeserialize_SanitizesNaNAndZeroQuaternionInSnapshot()
        {
            var src = new OnlineWorldSnapshot
            {
                Tick = 42,
                CameraTargetPos = new Vector3(float.NaN, float.PositiveInfinity, float.NegativeInfinity),
                CameraTargetRot = new Quaternion(0f, 0f, 0f, 0f),
                BombTimeRemaining = float.NaN,
                PassCooldownRemaining = float.PositiveInfinity,
                CrownTimeRemaining = float.NaN,
                LooseCrownPos = new Vector3(float.NaN, 1f, 2f)
            };
            src.Cars[0] = new OnlineCarState
            {
                Position = new Vector3(float.NaN, float.PositiveInfinity, 5f),
                Rotation = new Quaternion(0f, 0f, 0f, 0f),
                Velocity = new Vector3(float.NegativeInfinity, 0f, float.NaN),
                Active = true,
                Lives = 3
            };

            byte[] wire = src.Serialize();
            Assert.IsTrue(OnlineWorldSnapshot.TryDeserialize(wire, out OnlineWorldSnapshot decoded));

            Assert.IsFalse(float.IsNaN(decoded.Cars[0].Position.x) || float.IsInfinity(decoded.Cars[0].Position.y));
            Assert.AreEqual(5f, decoded.Cars[0].Position.z, 0.001f);
            Assert.AreEqual(1f,
                Mathf.Sqrt(
                    decoded.Cars[0].Rotation.x * decoded.Cars[0].Rotation.x +
                    decoded.Cars[0].Rotation.y * decoded.Cars[0].Rotation.y +
                    decoded.Cars[0].Rotation.z * decoded.Cars[0].Rotation.z +
                    decoded.Cars[0].Rotation.w * decoded.Cars[0].Rotation.w),
                0.001f);
            Assert.IsFalse(float.IsNaN(decoded.CameraTargetPos.x) || float.IsInfinity(decoded.CameraTargetPos.y));
            Assert.IsFalse(float.IsNaN(decoded.BombTimeRemaining));
            Assert.IsFalse(float.IsInfinity(decoded.PassCooldownRemaining));
            Assert.IsFalse(float.IsNaN(decoded.CrownTimeRemaining));
        }

        [Test]
        public void LanDiscovery_SanitizesRichTextAndRegistryCapsAtMaxEntries()
        {
            byte[] raw = System.Text.Encoding.UTF8.GetBytes("MBRAWL1|<srv1>|<color=red>BadRoom</color>|7777|0|1|4|0");
            Assert.IsTrue(LanDiscoveryProtocol.TryDecodeBeacon(raw, raw.Length, "192.168.1.10", 1000L, out DiscoveredServerInfo info));
            Assert.IsFalse(info.RoomName.Contains("<") || info.RoomName.Contains(">"));
            Assert.IsFalse(info.ServerId.Contains("<") || info.ServerId.Contains(">"));

            var registry = new ServerListRegistry();
            Assert.IsTrue(registry.UpsertDetectChange(info));
            // Identical re-upsert must not report a visual change
            Assert.IsFalse(registry.UpsertDetectChange(new DiscoveredServerInfo
            {
                ServerId = info.ServerId,
                RoomName = info.RoomName,
                HostAddress = info.HostAddress,
                GamePort = info.GamePort,
                Mode = info.Mode,
                CurrentPlayers = info.CurrentPlayers,
                MaxPlayers = info.MaxPlayers,
                InProgress = info.InProgress,
                LastSeenUtcTicks = 2000L
            }));

            // Flood beyond MaxEntries and confirm bounded cap
            for (int i = 0; i < ServerListRegistry.MaxEntries + 25; i++)
            {
                registry.Upsert(new DiscoveredServerInfo
                {
                    ServerId = $"s{i}",
                    RoomName = $"Room {i}",
                    HostAddress = $"10.0.0.{i}",
                    GamePort = 7777,
                    MaxPlayers = 4,
                    LastSeenUtcTicks = 3000L + i
                });
            }
            Assert.LessOrEqual(registry.Count, ServerListRegistry.MaxEntries);
        }

        [Test]
        public void CosmeticAndCompetitiveStores_RejectUnknownHatAndClampNegativeSaveData()
        {
            var data = new CosmeticProgressData { matchesPlayed = 999, wins = 999, eliminations = 999, highestCampaignLevelCleared = 6 };
            Assert.IsFalse(CosmeticProgressStore.IsUnlocked((HatId)999, data),
                "Out-of-range HatId must not fall back to Catalog[0] (AlwaysUnlocked).");

            string cosPath = Path.Combine(Path.GetTempPath(), $"mb_f146_cos_{Guid.NewGuid():N}.json");
            string rankPath = Path.Combine(Path.GetTempPath(), $"mb_f146_rank_{Guid.NewGuid():N}.json");
            try
            {
                File.WriteAllText(cosPath, "{\"matchesPlayed\":-5,\"wins\":-2,\"eliminations\":-10,\"highestCampaignLevelCleared\":99}");
                var cosStore = new CosmeticProgressStore(cosPath);
                cosStore.Load();
                Assert.GreaterOrEqual(cosStore.Data.matchesPlayed, 0);
                Assert.GreaterOrEqual(cosStore.Data.wins, 0);
                Assert.GreaterOrEqual(cosStore.Data.eliminations, 0);
                Assert.LessOrEqual(cosStore.Data.highestCampaignLevelCleared, CampaignEngine.TotalLevels);

                File.WriteAllText(rankPath, "{\"rating\":-500,\"peakRating\":-10,\"winStreak\":-4,\"bestWinStreak\":-1,\"crownRushMatches\":-3,\"crownRushWins\":-2,\"totalCrownSteals\":-7,\"totalKoBounties\":-9,\"bestScore\":-100}");
                var rankStore = new CompetitiveRankStore(rankPath);
                rankStore.Load();
                Assert.GreaterOrEqual(rankStore.Data.rating, 0);
                Assert.GreaterOrEqual(rankStore.Data.peakRating, rankStore.Data.rating);
                Assert.GreaterOrEqual(rankStore.Data.winStreak, 0);
                Assert.GreaterOrEqual(rankStore.Data.bestWinStreak, 0);
                Assert.GreaterOrEqual(rankStore.Data.crownRushMatches, 0);
                Assert.GreaterOrEqual(rankStore.Data.crownRushWins, 0);
                Assert.GreaterOrEqual(rankStore.Data.totalCrownSteals, 0);
                Assert.GreaterOrEqual(rankStore.Data.totalKoBounties, 0);
                Assert.GreaterOrEqual(rankStore.Data.bestScore, 0);
            }
            finally
            {
                if (File.Exists(cosPath)) File.Delete(cosPath);
                if (File.Exists(rankPath)) File.Delete(rankPath);
            }
        }

        [Test]
        public void LocalizationAndSmartAi_HandleMalformedJsonAndEmptyArraysSafely()
        {
            Assert.IsFalse(LocalizationManager.LoadFromJsonText(GameLanguage.English, "{not valid json!!!"));
            Assert.AreEqual(0f, SmartAiPlanner.ChooseBestSteerAngleDeg(Vector3.forward, SmartAiPlanner.DefaultProbeAnglesDeg, Array.Empty<float>()));
        }

        [Test]
        public void RaceCircuitEngine_HandlesNaNProgressAndSparseOnlineSlots()
        {
            RaceTrackSample nanSample = RaceCircuitEngine.SampleAtProgress(float.NaN, RaceMapType.CoastalCircuit);
            Assert.IsFalse(float.IsNaN(nanSample.Position.x) || float.IsNaN(nanSample.Position.z));

            RaceTrackSample negSample = RaceCircuitEngine.SampleAtProgress(-2.35f, RaceMapType.CoastalCircuit);
            Assert.IsFalse(float.IsNaN(negSample.Position.x) || float.IsNaN(negSample.Position.z));

            var tracker = new RaceCircuitEngine.RaceProgressTracker(RaceCircuitEngine.TotalLaps, RaceMapType.CoastalCircuit);
            tracker.RegisterActiveSlots(new[] { true, false, true, false });
            List<RaceCarStanding> standings = tracker.GetRankedStandings();
            Assert.AreEqual(2, standings.Count);
            Assert.AreEqual(0, standings[0].SlotIndex);
            Assert.AreEqual(2, standings[1].SlotIndex);
        }

        [Test]
        public void CoreEngines_RejectNaNAndInfinityInputsCleanly()
        {
            float savedBomb = GameModeConfig.HotPotatoBombDuration;
            try
            {
                GameModeConfig.HotPotatoBombDuration = float.NaN;
                Assert.IsFalse(float.IsNaN(GameModeConfig.HotPotatoBombDuration));
                GameModeConfig.HotPotatoBombDuration = float.PositiveInfinity;
                Assert.IsFalse(float.IsInfinity(GameModeConfig.HotPotatoBombDuration));
            }
            finally
            {
                GameModeConfig.HotPotatoBombDuration = savedBomb;
            }

            var crown = new CrownRushEngine();
            crown.Initialize(2, targetScore: 30, matchDuration: float.NaN);
            Assert.IsFalse(float.IsNaN(crown.TimeRemaining));
            crown.Tick(float.NaN);
            Assert.IsFalse(float.IsNaN(crown.TimeRemaining));

            var potato = new HotPotatoEngine();
            potato.Initialize(2, 3, HotPotatoExplosionRule.EliminateHolder, float.NaN, float.NaN, seed: 7);
            Assert.IsFalse(float.IsNaN(potato.BombDuration));
            potato.StartNewBomb(0);
            Assert.IsFalse(float.IsNaN(potato.BombTimeRemaining));
            potato.Tick(float.NaN);
            Assert.IsFalse(float.IsNaN(potato.BombTimeRemaining));

            var gravity = new GravityChaosEngine();
            gravity.Begin(Vector3.zero, pullDuration: float.NaN, seed: 42, pullRadius: float.NaN);
            Assert.IsFalse(float.IsNaN(gravity.PullDuration));
            Assert.IsFalse(float.IsNaN(gravity.PullRadius));
            Assert.IsFalse(gravity.Step(float.NaN));

            var startBoost = new StartBoostEngine();
            startBoost.Step(true, float.NaN);
            Assert.IsFalse(float.IsNaN(startBoost.Heat));
        }
    }
}
