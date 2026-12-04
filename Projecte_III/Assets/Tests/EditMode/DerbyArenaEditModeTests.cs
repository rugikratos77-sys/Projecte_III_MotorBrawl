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
    }
}
