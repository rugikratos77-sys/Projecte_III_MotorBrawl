using System.Collections.Generic;
using MotorBrawl.Core;
using NUnit.Framework;
using UnityEngine;

namespace MotorBrawl.Tests.EditMode
{
    public class ScrapEditModeTests
    {
        [TearDown]
        public void TearDown()
        {
            LocalizationManager.ResetToEnglishForTests();
            GameModeConfig.ResetToDefaults();
        }

        [Test]
        public void F187_ScrapMode_IsExplicitMode_ForcesDerbyArena_AndKeepsSavedMap()
        {
            foreach (ArenaMapType savedMap in new[] { ArenaMapType.Road, ArenaMapType.DerbyArena, ArenaMapType.ToiletArena, ArenaMapType.FallingPlatforms })
            {
                GameModeConfig.ResetToDefaults();
                GameModeConfig.CurrentMapType = savedMap;
                GameModeConfig.SelectExplicitMode(MatchMode.Scrap);

                Assert.AreEqual(MatchMode.Scrap, GameModeConfig.CurrentMode);
                Assert.IsTrue(GameModeConfig.IsScrapMode);
                Assert.IsTrue(GameModeConfig.IsDerbyArena, "SCRAP must use Derby physics & arena.");
                Assert.IsTrue(GameModeConfig.IsDerbyArenaMapOnly);
                Assert.IsFalse(GameModeConfig.IsToiletArena, "Saved Toilet map must NOT override SCRAP arena.");
                Assert.IsFalse(GameModeConfig.IsFallingPlatformsArena, "Saved Falling Platforms map must NOT override SCRAP arena.");
                Assert.AreEqual(savedMap, GameModeConfig.CurrentMapType, "Selecting SCRAP must preserve saved map preference.");
                Assert.AreEqual("SCRAP", GameModeConfig.GetModeDisplayName(MatchMode.Scrap));
                Assert.AreEqual("SCRAPYARD", GameModeConfig.GetActiveConcreteMapDisplayName());
            }
        }

        [Test]
        public void F187_ScrapMode_NeverRollsInRandomOrTournament()
        {
            var rng = new System.Random(20261228);
            for (int i = 0; i < 300; i++)
            {
                GameModeConfig.RollRandomMatch(rng);
                Assert.AreNotEqual(MatchMode.Scrap, GameModeConfig.CurrentMode, "SCRAP must never roll inside Random mode.");
            }

            foreach (TournamentCupPreset cup in new[]
            {
                TournamentCupPreset.AllModesGrandPrix,
                TournamentCupPreset.RoadCup,
                TournamentCupPreset.DerbyCup,
                TournamentCupPreset.RaceCup,
                TournamentCupPreset.CrownCup,
                TournamentCupPreset.RandomMixCup
            })
            {
                TournamentRoundSpec[] specs = TournamentEngine.BuildSchedule(5, cup, rng);
                for (int r = 0; r < specs.Length; r++)
                    Assert.AreNotEqual(MatchMode.Scrap, specs[r].Mode, $"SCRAP must never appear in Tournament cup {cup}.");
            }
        }

        [Test]
        public void F187_EnemyTable_MatchesBriefHpMultipliers()
        {
            float unit = ScrapCatalog.BaseEnemyHpUnit; // 60 HP = 1x
            Assert.AreEqual(1.0f * unit, ScrapCatalog.GetEnemy(ScrapEnemyKind.Rookie).Hp, 0.01f);
            Assert.AreEqual(0.6f * unit, ScrapCatalog.GetEnemy(ScrapEnemyKind.Sprinter).Hp, 0.01f);
            Assert.AreEqual(1.5f * unit, ScrapCatalog.GetEnemy(ScrapEnemyKind.Hunter).Hp, 0.01f);
            Assert.AreEqual(0.5f * unit, ScrapCatalog.GetEnemy(ScrapEnemyKind.Kamikaze).Hp, 0.01f);
            Assert.AreEqual(5.0f * unit, ScrapCatalog.GetEnemy(ScrapEnemyKind.Tank).Hp, 0.01f);
            Assert.AreEqual(2.0f * unit, ScrapCatalog.GetEnemy(ScrapEnemyKind.Mechanic).Hp, 0.01f);
            Assert.AreEqual(3.0f * unit, ScrapCatalog.GetEnemy(ScrapEnemyKind.Rammer).Hp, 0.01f);
            Assert.AreEqual(4.0f * unit, ScrapCatalog.GetEnemy(ScrapEnemyKind.Guardian).Hp, 0.01f);
            Assert.AreEqual(2.0f * unit, ScrapCatalog.GetEnemy(ScrapEnemyKind.Splitter).Hp, 0.01f);
            Assert.AreEqual(15.0f * unit, ScrapCatalog.GetEnemy(ScrapEnemyKind.Titan).Hp, 0.01f);
        }

        [Test]
        public void F187_TotalPlayers_AlwaysTwoToFourInScrapMode()
        {
            GameModeConfig.SelectExplicitMode(MatchMode.Scrap);
            for (int humans = 1; humans <= 4; humans++)
            {
                for (int ai = 0; ai <= 3; ai++)
                {
                    int total = GameModeConfig.ComputeTotalActivePlayers(humans, ai);
                    Assert.GreaterOrEqual(total, 2, $"SCRAP must always field at least 2 players (humans={humans}, ai={ai}).");
                    Assert.LessOrEqual(total, 4);
                }
            }
        }

        [Test]
        public void F187_ScrapPickup_PaysEveryActivePlayerEqually()
        {
            for (int teamSize = 2; teamSize <= 4; teamSize++)
            {
                bool[] active = new bool[4];
                for (int i = 0; i < teamSize; i++) active[i] = true;

                var engine = new ScrapMatchEngine();
                engine.Begin(ScrapDifficulty.Normal, active, 1234);
                engine.CollectScrap(25);

                for (int i = 0; i < 4; i++)
                {
                    int expected = active[i] ? 25 : 0;
                    Assert.AreEqual(expected, engine.GetPlayerState(i).Scrap, $"Slot {i} wallet mismatch for teamSize={teamSize}.");
                }
            }
        }

        [Test]
        public void F187_Revive_TakesTwoSeconds_DrainsWhenAlone_AutoRespawnsAt15()
        {
            var engine = new ScrapMatchEngine();
            engine.Begin(ScrapDifficulty.Normal, new[] { true, true, false, false }, 999);
            Vector3[] pos = { new Vector3(10f, 0f, 0f), new Vector3(11.5f, 0f, 0f), Vector3.zero, Vector3.zero };

            // Advance Intro -> Combat
            engine.Tick(ScrapMatchEngine.IntroDurationSec + 0.1f, pos);
            Assert.AreEqual(ScrapPhase.Combat, engine.Phase);

            // Down P1
            Assert.IsTrue(engine.DamagePlayer(0, 150f, 1));
            Assert.IsTrue(engine.GetPlayerState(0).IsDowned);

            // Helper nearby for 1.0s -> 50% progress
            engine.Tick(1.0f, pos);
            Assert.AreEqual(1.0f, engine.GetPlayerState(0).ReviveProgressSec, 0.05f);

            // Helper leaves for 0.6s -> drains at 2x speed back to 0!
            Vector3[] farPos = { new Vector3(10f, 0f, 0f), new Vector3(25f, 0f, 0f), Vector3.zero, Vector3.zero };
            engine.Tick(0.6f, farPos);
            Assert.AreEqual(0f, engine.GetPlayerState(0).ReviveProgressSec, 0.01f);

            // Helper returns for 2.05s -> P1 revived at 50% HP + 15 scrap to both!
            int revivedSlot = -1, helperSlot = -1;
            engine.OnPlayerRevived += (r, h) => { revivedSlot = r; helperSlot = h; };
            engine.Tick(2.05f, pos);
            Assert.AreEqual(0, revivedSlot);
            Assert.AreEqual(1, helperSlot);
            Assert.IsFalse(engine.GetPlayerState(0).IsDowned);
            Assert.AreEqual(50f, engine.GetPlayerState(0).Hp, 0.1f);
            Assert.AreEqual(15, engine.GetPlayerState(0).Scrap);
            Assert.AreEqual(15, engine.GetPlayerState(1).Scrap);

            // Down P1 again with nobody nearby -> auto-respawns at 15s with 35% HP!
            engine.DamagePlayer(0, 150f, 2);
            Assert.IsTrue(engine.GetPlayerState(0).IsDowned);
            for (int step = 0; step < 31; step++)
                engine.Tick(0.5f, farPos);
            Assert.IsFalse(engine.GetPlayerState(0).IsDowned, "Downed player must auto-respawn at 15s.");
            Assert.AreEqual(35f, engine.GetPlayerState(0).Hp, 0.1f);
        }

        [Test]
        public void F187_AllDowned_LosesWave_AndRetryRestoresSnapshot_AndReactorPersistsBetweenWaves()
        {
            var engine = new ScrapMatchEngine();
            engine.Begin(ScrapDifficulty.Hard, new[] { true, true, false, false }, 42, totalWaves: 5);
            Vector3[] pos = { new Vector3(10f, 0f, 0f), new Vector3(-10f, 0f, 0f), Vector3.zero, Vector3.zero };
            engine.Tick(ScrapMatchEngine.IntroDurationSec + 0.1f, pos);

            // Take Reactor damage and collect scrap mid-wave
            engine.DamageReactor(1600f); // Reactor now at 400 HP (< 35% of 2000 = 700)
            engine.CollectScrap(50);
            Assert.AreEqual(50, engine.GetPlayerState(0).Scrap);

            // Down both players -> WaveLost!
            engine.DamagePlayer(0, 200f, 1);
            engine.DamagePlayer(1, 200f, 2);
            Assert.AreEqual(ScrapPhase.WaveLost, engine.Phase);

            // Retry consumes 1 retry (Hard 3 -> 2), restores wallet to wave-1 start (0), and restores wave-1 start Reactor HP (2000)!
            engine.Tick(ScrapMatchEngine.WaveLostPauseSec + 0.1f, pos);
            Assert.AreEqual(ScrapPhase.Intro, engine.Phase);
            Assert.AreEqual(2, engine.RetriesRemaining);
            Assert.AreEqual(0, engine.GetPlayerState(0).Scrap);
            Assert.AreEqual(2000f, engine.ReactorHp, 0.5f, "Retry on Wave 1 restores Wave 1 starting Reactor HP (2000).");

            // Reactor damage persists cleanly into Wave 2 (no hidden full reset!), and retrying Wave 2 when < 35% clamps >= 35% (700)!
            engine.Tick(ScrapMatchEngine.IntroDurationSec + 0.1f, pos);
            engine.DamageReactor(1600f); // 400 HP (< 35% of 2000 = 700)
            float hpBeforeClear = engine.ReactorHp;
            // Spawn & kill all wave 1 enemies
            int spawned = 0;
            engine.OnSpawnRequested += (_, __) => spawned++;
            for (int t = 0; t < 60; t++)
            {
                engine.Tick(1.0f, pos);
                while (engine.AliveEnemiesCount > 0)
                    engine.NotifyEnemyKilled(ScrapEnemyKind.Rookie, 0);
                if (engine.Phase == ScrapPhase.WaveCleared) break;
            }
            Assert.AreEqual(ScrapPhase.WaveCleared, engine.Phase);
            Assert.Greater(spawned, 0);
            Assert.AreEqual(hpBeforeClear, engine.ReactorHp, 0.1f, "Reactor HP must persist cleanly upon clearing a wave.");

            // Advance into Wave 2 (intermission gives +15% = +300 -> 700 HP; damage below 35% before Wave 2 clear? No, test Wave 2 retry clamp directly!)
            engine.Tick(ScrapMatchEngine.WaveClearedDurationSec + 0.1f, pos);
            Assert.AreEqual(ScrapPhase.Shop, engine.Phase);
            engine.Tick(ScrapMatchEngine.M1BreakDurationSec + 0.1f, pos);
            Assert.AreEqual(ScrapPhase.Intro, engine.Phase);
            Assert.AreEqual(2, engine.Wave);
            Assert.AreEqual(700f, engine.ReactorHp, 0.5f, "Wave 2 starts with persisted 400 + 15% free maintenance = 700 HP.");
        }

        [Test]
        public void F187_RamDamage_MatchesTable_AndHittingFirstIsSafe()
        {
            Assert.AreEqual(0f, ScrapCombatMath.RamDamage(3.5f), 0.001f);
            Assert.AreEqual(31.2f, ScrapCombatMath.RamDamage(10f), 0.2f);
            Assert.AreEqual(45.28f, ScrapCombatMath.RamDamage(14.4f), 0.3f);
            Assert.AreEqual(92f, ScrapCombatMath.RamDamage(29f), 0.2f);

            ScrapEnemyDef rookie = ScrapCatalog.GetEnemy(ScrapEnemyKind.Rookie);
            ScrapImpact playerAttack = ScrapCombatMath.ResolvePlayerEnemyCollision(
                Vector3.zero, new Vector3(16f, 0f, 0f),
                new Vector3(3f, 0f, 0f), Vector3.zero,
                rookie, 1, ScrapDifficulty.Normal, playerDashing: false);
            Assert.Greater(playerAttack.DamageToEnemy, 40f);
            Assert.AreEqual(0f, playerAttack.DamageToPlayer, 0.001f, "Hitting first must never hurt the player.");

            ScrapImpact enemyAttack = ScrapCombatMath.ResolvePlayerEnemyCollision(
                Vector3.zero, Vector3.zero,
                new Vector3(3f, 0f, 0f), new Vector3(-12f, 0f, 0f),
                rookie, 1, ScrapDifficulty.Normal, playerDashing: false);
            Assert.Greater(enemyAttack.DamageToPlayer, 0f, "Stationary player rammed by enemy must take contact damage.");
        }

        [Test]
        public void F187_SpawnSchedule_IsDeterministic_AndRespectsAliveCap()
        {
            var s1 = ScrapWaveTable.BuildSpawnSchedule(5, 4, ScrapDifficulty.Hard, 77777);
            var s2 = ScrapWaveTable.BuildSpawnSchedule(5, 4, ScrapDifficulty.Hard, 77777);
            Assert.AreEqual(s1.Count, s2.Count);
            for (int i = 0; i < s1.Count; i++)
            {
                Assert.AreEqual(s1[i].Kind, s2[i].Kind);
                Assert.AreEqual(s1[i].GateIndex, s2[i].GateIndex);
                Assert.AreEqual(s1[i].TimeSec, s2[i].TimeSec, 0.0001f);
            }

            var engine = new ScrapMatchEngine();
            engine.Begin(ScrapDifficulty.Hard, new[] { true, true, true, true }, 77777, totalWaves: 5);
            Vector3[] pos = { Vector3.right * 10f, Vector3.left * 10f, Vector3.forward * 10f, Vector3.back * 10f };
            engine.Tick(ScrapMatchEngine.IntroDurationSec + 0.1f, pos);
            for (int step = 0; step < 120; step++)
            {
                engine.Tick(0.5f, pos, maxAliveCap: ScrapCatalog.DefaultMaxAliveEnemies);
                Assert.LessOrEqual(engine.AliveEnemiesCount, ScrapCatalog.DefaultMaxAliveEnemies);
            }
        }
    }
}
