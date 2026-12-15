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
        public void OnlineLobbyUpdatePacket_AndDistinctBotColors_PreservePlayerColorsAndHats()
        {
            var pkt = new OnlineLobbyUpdatePacket
            {
                Hat = HatId.VikingHelmet,
                Ready = true,
                ColorIndex = 7,
                HasColor = true
            };
            var dec = OnlineLobbyUpdatePacket.Deserialize(pkt.Serialize());
            Assert.AreEqual(HatId.VikingHelmet, dec.Hat);
            Assert.IsTrue(dec.Ready);
            Assert.IsTrue(dec.HasColor);
            Assert.AreEqual(7, dec.ColorIndex);

            // Legacy 2-byte update packet still decodes without throwing
            var legacy = OnlineLobbyUpdatePacket.Deserialize(new byte[] { (byte)HatId.TopHat, 1 });
            Assert.AreEqual(HatId.TopHat, legacy.Hat);
            Assert.IsTrue(legacy.Ready);
            Assert.IsFalse(legacy.HasColor);

            // AssignClient respects explicit ColorIndex and EnsureDistinctBotColors keeps human colors intact
            var lobby = new OnlineLobbyState();
            lobby.AssignClient(0, "Host", HatId.TopHat, 7);
            lobby.AssignClient(42, "Client1", HatId.RoyalCrown, 9);
            lobby.EnsureDistinctBotColors(12);

            Assert.AreEqual(7, lobby.Slots[0].ColorIndex);
            Assert.AreEqual(9, lobby.Slots[1].ColorIndex);
            Assert.AreNotEqual(lobby.Slots[0].ColorIndex, lobby.Slots[2].ColorIndex);
            Assert.AreNotEqual(lobby.Slots[1].ColorIndex, lobby.Slots[2].ColorIndex);
            Assert.AreNotEqual(lobby.Slots[2].ColorIndex, lobby.Slots[3].ColorIndex);

            var wire = OnlineLobbyState.Deserialize(lobby.Serialize());
            Assert.AreEqual(7, wire.Slots[0].ColorIndex);
            Assert.AreEqual(9, wire.Slots[1].ColorIndex);
            Assert.AreEqual(HatId.RoyalCrown, wire.Slots[1].Hat);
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
                CameraTargetPos = new Vector3(4.5f, 1.0f, 38.2f),
                CameraTargetRot = Quaternion.Euler(0f, 90f, 0f),
                HotPotatoActive = true,
                BombHolderId = 1,
                BombTimeRemaining = 7.25f,
                PassCooldownRemaining = 0.5f,
                CrownRushActive = true,
                CrownHolderId = 1,
                LooseCrownPos = new Vector3(2f, 0.25f, 44f),
                CrownTimeRemaining = 112.5f,
                CrownIsOvertime = false,
                CrownTargetScore = 250,
                CrownScores = new ushort[] { 48, 84, 16, 12 },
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
                HatId = (byte)HatId.PropellerCap,
                Immune = true,
                ColorIndex = 3
            };

            var decSnap = OnlineWorldSnapshot.Deserialize(snap.Serialize());
            Assert.AreEqual(42u, decSnap.Tick);
            Assert.AreEqual(4.5f, decSnap.CameraTargetPos.x, 0.001f);
            Assert.AreEqual(38.2f, decSnap.CameraTargetPos.z, 0.001f);
            Assert.IsTrue(decSnap.HotPotatoActive);
            Assert.AreEqual(1, decSnap.BombHolderId);
            Assert.AreEqual(7.25f, decSnap.BombTimeRemaining, 0.001f);
            Assert.IsTrue(decSnap.CrownRushActive);
            Assert.AreEqual(1, decSnap.CrownHolderId);
            Assert.AreEqual(250, decSnap.CrownTargetScore);
            Assert.AreEqual(84, decSnap.CrownScores[1]);
            Assert.AreEqual(12.5f, decSnap.Cars[1].Position.x, 0.001f);
            Assert.AreEqual((byte)HatId.PropellerCap, decSnap.Cars[1].HatId);
            Assert.IsTrue(decSnap.Cars[1].Immune);
            Assert.AreEqual(3, decSnap.Cars[1].ColorIndex);

            var tilePkt = new OnlineTileSpawnPacket
            {
                SequenceIndex = 7,
                PrefabName = "Obstacle_LeftTurn 1",
                Position = new Vector3(10f, 0f, 65f),
                Rotation = Quaternion.Euler(0f, 90f, 0f),
                ObstacleSeed = 987654
            };
            var decTile = OnlineTileSpawnPacket.Deserialize(tilePkt.Serialize());
            Assert.AreEqual(7, decTile.SequenceIndex);
            Assert.AreEqual("Obstacle_LeftTurn 1", decTile.PrefabName);
            Assert.AreEqual(65f, decTile.Position.z, 0.001f);
            Assert.AreEqual(987654, decTile.ObstacleSeed);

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

            // F-042: OnlineWorldObjectPacket round-trips boxes, obstacles, removals & Derby Chaos Events cleanly
            var wo = new OnlineWorldObjectPacket
            {
                Action = OnlineWorldObjectAction.SpawnDerbyObstacle,
                NetId = 42,
                SubType = 3,
                Position = new Vector3(-7.5f, 0.06f, 14.25f),
                Rotation = Quaternion.Euler(0f, 135f, 0f),
                ExtraFloat = -54f
            };
            var decWo = OnlineWorldObjectPacket.Deserialize(wo.Serialize());
            Assert.AreEqual(OnlineWorldObjectAction.SpawnDerbyObstacle, decWo.Action);
            Assert.AreEqual(42, decWo.NetId);
            Assert.AreEqual(3, decWo.SubType);
            Assert.AreEqual(-7.5f, decWo.Position.x, 0.001f);
            Assert.AreEqual(14.25f, decWo.Position.z, 0.001f);
            Assert.AreEqual(-54f, decWo.ExtraFloat, 0.001f);

            // F-044: StartBoostState compact pack/unpack and OnlineWorldSnapshot round-trip
            byte packedIdle = OnlineCarState.PackStartBoost(true, 0.45f, false);
            OnlineCarState.UnpackStartBoost(packedIdle, out bool a1, out float h1, out bool r1);
            Assert.IsTrue(a1);
            Assert.AreEqual(0.45f, h1, 0.011f);
            Assert.IsFalse(r1);

            byte packedSweet = OnlineCarState.PackStartBoost(true, 0.78f, true);
            OnlineCarState.UnpackStartBoost(packedSweet, out bool a2, out float h2, out bool r2);
            Assert.IsTrue(a2);
            Assert.AreEqual(0.78f, h2, 0.011f);
            Assert.IsTrue(r2);

            snap.Cars[0].StartBoostState = packedSweet;
            var decSnap2 = OnlineWorldSnapshot.Deserialize(snap.Serialize());
            Assert.AreEqual(packedSweet, decSnap2.Cars[0].StartBoostState);
        }

        [Test]
        public void AiPlayerCountConfig_ClampsCyclesComputesActiveTotals_AndRoundTripsOnlineLobbyState()
        {
            GameModeConfig.ResetToDefaults();
            try
            {
                Assert.AreEqual(GameModeConfig.MaxAiPlayers, GameModeConfig.AiPlayerCount);
                Assert.AreEqual(3, GameModeConfig.AiPlayerCount);

                // Clamp bounds 0..3
                GameModeConfig.AiPlayerCount = -5;
                Assert.AreEqual(0, GameModeConfig.AiPlayerCount);
                Assert.AreEqual("AI BOTS: OFF (0)", GameModeConfig.GetAiCountDisplayLabel(0));

                GameModeConfig.AiPlayerCount = 99;
                Assert.AreEqual(3, GameModeConfig.AiPlayerCount);

                // Cycle 3 -> 0 -> 1 -> 2 -> 3
                GameModeConfig.CycleAiPlayerCount(1);
                Assert.AreEqual(0, GameModeConfig.AiPlayerCount);
                GameModeConfig.CycleAiPlayerCount(1);
                Assert.AreEqual(1, GameModeConfig.AiPlayerCount);
                GameModeConfig.CycleAiPlayerCount(1);
                Assert.AreEqual(2, GameModeConfig.AiPlayerCount);
                GameModeConfig.CycleAiPlayerCount(1);
                Assert.AreEqual(3, GameModeConfig.AiPlayerCount);

                // Total active players never exceeds 4 and respects 0..3 AI bots
                Assert.AreEqual(1, GameModeConfig.ComputeTotalActivePlayers(1, 0));
                Assert.AreEqual(2, GameModeConfig.ComputeTotalActivePlayers(1, 1));
                Assert.AreEqual(3, GameModeConfig.ComputeTotalActivePlayers(1, 2));
                Assert.AreEqual(4, GameModeConfig.ComputeTotalActivePlayers(1, 3));
                Assert.AreEqual(2, GameModeConfig.ComputeTotalActivePlayers(2, 0));
                Assert.AreEqual(4, GameModeConfig.ComputeTotalActivePlayers(2, 3));
                Assert.AreEqual(4, GameModeConfig.ComputeTotalActivePlayers(4, 3));

                // OnlineLobbyState serializes & deserializes AiPlayerCount cleanly
                for (byte ai = 0; ai <= 3; ai++)
                {
                    var lobby = new OnlineLobbyState
                    {
                        RoomName = "AI Test Room",
                        Mode = MatchMode.Deathmatch,
                        MapType = ArenaMapType.DerbyArena,
                        AiPlayerCount = ai
                    };
                    var wire = OnlineLobbyState.Deserialize(lobby.Serialize());
                    Assert.AreEqual(ai, wire.AiPlayerCount, $"OnlineLobbyState must round-trip AiPlayerCount={ai}.");
                }
            }
            finally
            {
                GameModeConfig.ResetToDefaults();
            }
        }

        [Test]
        public void F070_OnlineChatPacket_AndServerChatTtsOption_SerializeAndSanitizeCleanly()
        {
            GameModeConfig.ResetToDefaults();
            try
            {
                Assert.IsTrue(GameModeConfig.OnlineChatTtsEnabled, "Online chat silly TTS should default to ON.");
                GameModeConfig.ToggleOnlineChatTts();
                Assert.IsFalse(GameModeConfig.OnlineChatTtsEnabled, "ToggleOnlineChatTts must disable server TTS.");

                var lobbyOff = new OnlineLobbyState
                {
                    RoomName = "TTS Off Room",
                    Mode = MatchMode.RaceMode,
                    AiPlayerCount = 2,
                    ChatTtsEnabled = false
                };
                var wireOff = OnlineLobbyState.Deserialize(lobbyOff.Serialize());
                Assert.IsFalse(wireOff.ChatTtsEnabled, "OnlineLobbyState must round-trip ChatTtsEnabled=false.");

                var lobbyOn = new OnlineLobbyState { RoomName = "TTS On Room", ChatTtsEnabled = true };
                var wireOn = OnlineLobbyState.Deserialize(lobbyOn.Serialize());
                Assert.IsTrue(wireOn.ChatTtsEnabled, "OnlineLobbyState must round-trip ChatTtsEnabled=true.");

                var pkt = new OnlineChatPacket
                {
                    SenderSlot = 2,
                    SenderName = "Player 3\nEvil",
                    Message = "  haha\tgg!\n\r" + new string('x', 200),
                    VoiceStyle = 2
                };
                var decoded = OnlineChatPacket.Deserialize(pkt.Serialize());
                Assert.AreEqual(2, decoded.SenderSlot);
                Assert.AreEqual(2, decoded.VoiceStyle);
                Assert.IsFalse(decoded.SenderName.Contains("\n"));
                Assert.IsFalse(decoded.Message.Contains("\n"));
                Assert.LessOrEqual(decoded.Message.Length, OnlineChatPacket.MaxMessageLength);
                Assert.IsTrue(decoded.Message.StartsWith("haha gg!"));

                // F-071: Verify Catalan localization translates TTS & Chat labels and Room Header tail cleanly!
                LocalizationManager.SetLanguage(GameLanguage.Catalan, savePreference: false);
                Assert.AreEqual("VEU: SÍ", LocalizationManager.TranslateText("TTS: ON"));
                Assert.AreEqual("VEU: NO", LocalizationManager.TranslateText("TTS: OFF"));
                Assert.AreEqual("XAT  (T)", LocalizationManager.TranslateText("CHAT  (T)"));
                Assert.AreEqual("ENVIA", LocalizationManager.TranslateText("SEND"));
                string roomCa = LocalizationManager.TranslateText("ROOM: MOTORBRAWL ROOM (1/4) | RACE MODE | CIRCUIT | AI BOTS: 3 | TTS: ON");
                Assert.IsTrue(roomCa.Contains("VEU: SÍ"), $"F-071: Catalan room header must translate TTS: ON (got '{roomCa}').");
                Assert.IsFalse(roomCa.Contains("TTS: ON"), $"F-071: Catalan room header must not leave untranslated TTS: ON (got '{roomCa}').");
            }
            finally
            {
                LocalizationManager.ResetToEnglishForTests();
                GameModeConfig.ResetToDefaults();
            }
        }

        [Test]
        public void F141_LobbySlotCompaction_PreservesClientCustomizationAndAvoidsDuplicateNames()
        {
            var lobby = new OnlineLobbyState();
            int s0 = lobby.AssignClient(100, "Host (P1)", HatId.TopHat, 7);
            int s1 = lobby.AssignClient(200, null, HatId.TrafficCone, 2);
            int s2 = lobby.AssignClient(300, null, HatId.VikingHelmet, 5);
            lobby.Slots[2].Ready = true;

            Assert.AreEqual(0, s0);
            Assert.AreEqual(1, s1);
            Assert.AreEqual(2, s2);
            Assert.AreEqual("Player 2", lobby.Slots[1].PlayerName);
            Assert.AreEqual("Player 3", lobby.Slots[2].PlayerName);

            // Middle player leaves -> compacting shifts P3 cleanly into slot 1 preserving ClientId, Color, Hat & Ready!
            Assert.IsTrue(lobby.RemoveClient(200));
            lobby.CompactOccupiedSlots();

            Assert.AreEqual(2, lobby.OccupiedCount);
            Assert.IsTrue(lobby.Slots[0].Occupied && lobby.Slots[0].ClientId == 100);
            Assert.IsTrue(lobby.Slots[1].Occupied && lobby.Slots[1].ClientId == 300);
            Assert.AreEqual(5, lobby.Slots[1].ColorIndex);
            Assert.AreEqual(HatId.VikingHelmet, lobby.Slots[1].Hat);
            Assert.IsTrue(lobby.Slots[1].Ready);
            Assert.AreEqual("Player 2", lobby.Slots[1].PlayerName);
            Assert.IsFalse(lobby.Slots[2].Occupied);

            // New player joining next gets slot 2 with unique name "Player 3"
            int sNew = lobby.AssignClient(400, null, HatId.None);
            Assert.AreEqual(2, sNew);
            Assert.AreEqual("Player 3", lobby.Slots[2].PlayerName);
            Assert.AreNotEqual(lobby.Slots[1].PlayerName, lobby.Slots[2].PlayerName);
        }

        [Test]
        public void F144_OnlineCpuBotsAndDefaultClients_AlwaysPickBrightDistinctColorsNeverDarkDefaults()
        {
            // Indices 1 (Cars_BlueDark), 2 (Cars_Brown), and 3 (Cars_Gray) render dark/black under PSX lighting
            // and must never be auto-assigned to CPU bots or default newly-joining Clients.
            var forbiddenAutoColors = new System.Collections.Generic.HashSet<int> { 1, 2, 3 };

            for (int hostColor = 0; hostColor < 12; hostColor++)
            {
                var lobby = new OnlineLobbyState();
                lobby.AssignClient(0, "Host (P1)", HatId.None, hostColor);
                lobby.EnsureDistinctBotColors(12);

                var used = new System.Collections.Generic.HashSet<int> { lobby.Slots[0].ColorIndex };
                Assert.AreEqual(hostColor, lobby.Slots[0].ColorIndex, "Host's chosen color must be preserved.");

                for (int bot = 1; bot < OnlineLobbyState.MaxSlots; bot++)
                {
                    int c = lobby.Slots[bot].ColorIndex;
                    Assert.IsFalse(forbiddenAutoColors.Contains(c),
                        $"F-144: Bot slot {bot} must not get dark/drab auto color {c} when Host chose {hostColor}.");
                    Assert.IsTrue(used.Add(c),
                        $"F-144: Bot slot {bot} color {c} must be distinct from Host ({hostColor}) and other bots.");
                }
            }

            // Joining human clients without an explicit color must also receive vibrant non-colliding defaults
            var joinLobby = new OnlineLobbyState();
            joinLobby.AssignClient(0, "Host", HatId.None, 7);
            joinLobby.AssignClient(10, null, HatId.None);
            joinLobby.AssignClient(20, null, HatId.None);
            joinLobby.EnsureDistinctBotColors(12);

            var allSlots = new System.Collections.Generic.HashSet<int>();
            for (int i = 0; i < OnlineLobbyState.MaxSlots; i++)
            {
                int c = joinLobby.Slots[i].ColorIndex;
                Assert.IsFalse(i > 0 && forbiddenAutoColors.Contains(c),
                    $"F-144: Auto-assigned slot {i} must not get dark/drab color {c}.");
                Assert.IsTrue(allSlots.Add(c), $"F-144: All 4 slots must have distinct colors (collision on {c}).");
            }
        }
    }
}
