using System;
using MotorBrawl.Core;
using NUnit.Framework;
using UnityEngine;

namespace MotorBrawl.Tests.EditMode
{
    public class OnlineMultiplayerEditModeTests
    {
        [Test]
        public void LanDiscoveryProtocol_EncodesDecodesAndSanitizesBeacons()
        {
            byte[] packet = LanDiscoveryProtocol.EncodeBeacon(
                "srv123", "Roger's | Arena\n", 7777, MatchMode.HotPotato, 2, 4, false);

            long now = DateTime.UtcNow.Ticks;
            bool ok = LanDiscoveryProtocol.TryDecodeBeacon(packet, packet.Length, "192.168.1.42", now, out DiscoveredServerInfo info);

            Assert.IsTrue(ok);
            Assert.IsNotNull(info);
            Assert.AreEqual("srv123", info.ServerId);
            Assert.IsFalse(info.RoomName.Contains("|"), "Sanitizer should strip pipe delimiters.");
            Assert.AreEqual("192.168.1.42", info.HostAddress);
            Assert.AreEqual(7777, info.GamePort);
            Assert.AreEqual(MatchMode.HotPotato, info.Mode);
            Assert.AreEqual(2, info.CurrentPlayers);
            Assert.AreEqual(4, info.MaxPlayers);
            Assert.IsFalse(info.InProgress);

            // Malformed payload rejected cleanly
            byte[] bad = System.Text.Encoding.UTF8.GetBytes("GARBAGE|1|2");
            Assert.IsFalse(LanDiscoveryProtocol.TryDecodeBeacon(bad, bad.Length, "127.0.0.1", now, out _));
        }

        [Test]
        public void ServerListRegistry_UpsertsDeduplicatesAndPrunesExpiredEntries()
        {
            var registry = new ServerListRegistry();
            long t0 = DateTime.UtcNow.Ticks;

            registry.Upsert(new DiscoveredServerInfo
            {
                ServerId = "a", RoomName = "Room A", HostAddress = "10.0.0.2", GamePort = 7777, CurrentPlayers = 1, MaxPlayers = 4, LastSeenUtcTicks = t0
            });
            registry.Upsert(new DiscoveredServerInfo
            {
                ServerId = "a", RoomName = "Room A Updated", HostAddress = "10.0.0.2", GamePort = 7777, CurrentPlayers = 3, MaxPlayers = 4, LastSeenUtcTicks = t0 + TimeSpan.FromSeconds(1).Ticks
            });
            Assert.AreEqual(1, registry.Count, "Duplicate endpoint should upsert instead of duplicating.");
            Assert.AreEqual(3, registry.GetSnapshot()[0].CurrentPlayers);

            long tExpired = t0 + TimeSpan.FromSeconds(7).Ticks;
            int pruned = registry.PruneExpired(tExpired, 4.5);
            Assert.AreEqual(1, pruned);
            Assert.AreEqual(0, registry.Count);
        }

        [Test]
        public void OnlineLobbyState_AssignsRemovesAndRoundTripsSerialization()
        {
            var lobby = new OnlineLobbyState
            {
                RoomName = "Party Night",
                Mode = MatchMode.HotPotato,
                HotPotatoRule = HotPotatoExplosionRule.LoseLife,
                BombDuration = 20f
            };

            int s0 = lobby.AssignClient(0, "Host", HatId.RoyalCrown);
            int s1 = lobby.AssignClient(101, "Guest1", HatId.VikingHelmet);
            Assert.AreEqual(0, s0);
            Assert.AreEqual(1, s1);
            Assert.AreEqual(2, lobby.OccupiedCount);

            byte[] bytes = lobby.Serialize();
            var decoded = OnlineLobbyState.Deserialize(bytes);

            Assert.AreEqual("Party Night", decoded.RoomName);
            Assert.AreEqual(MatchMode.HotPotato, decoded.Mode);
            Assert.AreEqual(HotPotatoExplosionRule.LoseLife, decoded.HotPotatoRule);
            Assert.AreEqual(20f, decoded.BombDuration, 0.01f);
            Assert.AreEqual(HatId.RoyalCrown, decoded.Slots[0].Hat);
            Assert.AreEqual(HatId.VikingHelmet, decoded.Slots[1].Hat);
            Assert.IsTrue(decoded.RemoveClient(101));
            Assert.AreEqual(1, decoded.OccupiedCount);
        }

        [Test]
        public void OnlinePackets_InputWorldSnapshotAndItemEventRoundTripCleanly()
        {
            var input = new OnlineInputPacket
            {
                SlotIndex = 2,
                ButtonsMask = OnlineInputPacket.PackButtons(true, false, true, false, true),
                ShootDir = 3,
                Sequence = 99
            };
            var decInput = OnlineInputPacket.Deserialize(input.Serialize());
            Assert.AreEqual(2, decInput.SlotIndex);
            Assert.IsTrue(decInput.Forward && decInput.Left && decInput.Drift);
            Assert.IsFalse(decInput.Backward || decInput.Right);
            Assert.AreEqual(3, decInput.ShootDir);
            Assert.AreEqual(99u, decInput.Sequence);

            var snap = new OnlineWorldSnapshot
            {
                Tick = 42,
                HotPotatoActive = true,
                BombHolderId = 1,
                BombTimeRemaining = 7.25f,
                PassCooldownRemaining = 0.5f,
                RoundFinished = false,
                WinnerId = -1
            };
            snap.Cars[1] = new OnlineCarState
            {
                Position = new Vector3(12.5f, 1.2f, -4.5f),
                Rotation = Quaternion.Euler(0f, 90f, 0f),
                Velocity = new Vector3(5f, 0f, -3f),
                Lives = 2,
                Active = true,
                ModifierType = 6,
                HatId = (byte)HatId.PropellerCap
            };

            var decSnap = OnlineWorldSnapshot.Deserialize(snap.Serialize());
            Assert.AreEqual(42u, decSnap.Tick);
            Assert.IsTrue(decSnap.HotPotatoActive);
            Assert.AreEqual(1, decSnap.BombHolderId);
            Assert.AreEqual(7.25f, decSnap.BombTimeRemaining, 0.001f);
            Assert.AreEqual(12.5f, decSnap.Cars[1].Position.x, 0.001f);
            Assert.AreEqual((byte)HatId.PropellerCap, decSnap.Cars[1].HatId);

            var ev = new OnlineItemEventPacket
            {
                EventType = OnlineItemEventType.GravityChaos,
                CasterSlot = 1,
                Origin = new Vector3(3f, 2f, -8f),
                Seed = 1337
            };
            var decEv = OnlineItemEventPacket.Deserialize(ev.Serialize());
            Assert.AreEqual(OnlineItemEventType.GravityChaos, decEv.EventType);
            Assert.AreEqual(1, decEv.CasterSlot);
            Assert.AreEqual(1337, decEv.Seed);
            Assert.AreEqual(-8f, decEv.Origin.z, 0.001f);
        }
    }
}
