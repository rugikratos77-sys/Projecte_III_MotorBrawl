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
        public void F187_TotalPlayers_AlwaysOneToFourInScrapMode()
        {
            GameModeConfig.SelectExplicitMode(MatchMode.Scrap);
            // F-195: Solo play (1 human) always includes at least 1 co-op AI teammate; 2-4 humans can play with 0 CPUs!
            Assert.AreEqual(2, GameModeConfig.ComputeTotalActivePlayers(1, 0), "F-195: Solo SCRAP must include at least 1 co-op AI teammate.");
            Assert.AreEqual(2, GameModeConfig.ComputeTotalActivePlayers(2, 0), "F-195: 2 humans in SCRAP must allow 0 CPUs.");
            Assert.AreEqual(3, GameModeConfig.ComputeTotalActivePlayers(3, 0), "F-195: 3 humans in SCRAP must allow 0 CPUs.");
            Assert.AreEqual(4, GameModeConfig.ComputeTotalActivePlayers(4, 0), "F-195: 4 humans in SCRAP must allow 0 CPUs.");
            for (int humans = 1; humans <= 4; humans++)
            {
                for (int ai = 0; ai <= 3; ai++)
                {
                    int total = GameModeConfig.ComputeTotalActivePlayers(humans, ai);
                    Assert.GreaterOrEqual(total, 2, $"SCRAP must field 2-4 total cars (humans={humans}, ai={ai}).");
                    Assert.LessOrEqual(total, 4);
                }
            }
        }

        [Test]
        public void F187_ScrapPickup_PaysEveryActivePlayerEqually()
        {
            for (int teamSize = 1; teamSize <= 4; teamSize++)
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

            engine.Tick(ScrapMatchEngine.IntroDurationSec + 0.1f, pos);
            Assert.AreEqual(ScrapPhase.Combat, engine.Phase);

            Assert.IsTrue(engine.DamagePlayer(0, 150f, 1));
            Assert.IsTrue(engine.GetPlayerState(0).IsDowned);

            engine.Tick(1.0f, pos);
            Assert.AreEqual(1.0f, engine.GetPlayerState(0).ReviveProgressSec, 0.05f);

            Vector3[] farPos = { new Vector3(10f, 0f, 0f), new Vector3(25f, 0f, 0f), Vector3.zero, Vector3.zero };
            engine.Tick(0.6f, farPos);
            Assert.AreEqual(0f, engine.GetPlayerState(0).ReviveProgressSec, 0.01f);

            int revivedSlot = -1, helperSlot = -1;
            engine.OnPlayerRevived += (r, h) => { revivedSlot = r; helperSlot = h; };
            engine.Tick(2.05f, pos);
            Assert.AreEqual(0, revivedSlot);
            Assert.AreEqual(1, helperSlot);
            Assert.IsFalse(engine.GetPlayerState(0).IsDowned);
            Assert.AreEqual(50f, engine.GetPlayerState(0).Hp, 0.1f);
            Assert.AreEqual(15, engine.GetPlayerState(0).Scrap);
            Assert.AreEqual(15, engine.GetPlayerState(1).Scrap);
            Assert.AreEqual(ScrapRageMeter.RagePerRevive, engine.RageMeter.Rage, 0.01f, "Revive must add +12 Rage.");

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
            engine.Begin(ScrapDifficulty.Hard, new[] { true, true, false, false }, 42, totalWaves: 8);
            Vector3[] pos = { new Vector3(10f, 0f, 0f), new Vector3(-10f, 0f, 0f), Vector3.zero, Vector3.zero };
            engine.Tick(ScrapMatchEngine.IntroDurationSec + 0.1f, pos);

            engine.DamageReactor(1100f); // 400 HP
            engine.CollectScrap(50);
            Assert.AreEqual(50, engine.GetPlayerState(0).Scrap);

            engine.DamagePlayer(0, 200f, 1);
            engine.DamagePlayer(1, 200f, 2);
            Assert.AreEqual(ScrapPhase.Defeat, engine.Phase, "F-195: Team wipe must immediately enter Defeat so the loss screen opens.");
            Assert.AreEqual("scrap.defeat.team_wiped", engine.DefeatReasonKey);
            Assert.IsTrue(engine.CanRetryWave);

            Assert.IsTrue(engine.RetryCurrentWave(), "Clicking Retry Wave from Defeat must restore wave snapshot cleanly.");
            Assert.AreEqual(ScrapPhase.Intro, engine.Phase);
            Assert.AreEqual(1, engine.RetriesRemaining);
            Assert.AreEqual(0, engine.GetPlayerState(0).Scrap);
            Assert.AreEqual(1500f, engine.ReactorHp, 0.5f);

            engine.Tick(ScrapMatchEngine.IntroDurationSec + 0.1f, pos);
            engine.DamageReactor(1100f); // 400 HP
            float hpBeforeClear = engine.ReactorHp;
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
            Assert.AreEqual(hpBeforeClear, engine.ReactorHp, 0.1f);

            // WaveCleared -> Shop restores 3% free Reactor HP (+45 -> 445 HP)
            engine.Tick(ScrapMatchEngine.WaveClearedDurationSec + 0.1f, pos);
            Assert.AreEqual(ScrapPhase.Shop, engine.Phase);
            Assert.AreEqual(445f, engine.ReactorHp, 0.5f, "F-192 WaveCleared restores 3% Reactor HP (+45 -> 445 HP).");

            // Shop lasts 35s unless all players ready up
            engine.Tick(ScrapMatchEngine.ShopDurationSec + 0.1f, pos);
            Assert.AreEqual(ScrapPhase.Intro, engine.Phase);
            Assert.AreEqual(2, engine.Wave);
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
            Assert.AreEqual(0f, playerAttack.DamageToPlayer, 0.001f);

            ScrapImpact enemyAttack = ScrapCombatMath.ResolvePlayerEnemyCollision(
                Vector3.zero, Vector3.zero,
                new Vector3(3f, 0f, 0f), new Vector3(-12f, 0f, 0f),
                rookie, 1, ScrapDifficulty.Normal, playerDashing: false);
            Assert.Greater(enemyAttack.DamageToPlayer, 0f);
        }

        [Test]
        public void F187_SpawnSchedule_IsDeterministic_AndRespectsAliveCap()
        {
            var s1 = ScrapWaveTable.BuildSpawnSchedule(8, 4, ScrapDifficulty.Hard, 77777);
            var s2 = ScrapWaveTable.BuildSpawnSchedule(8, 4, ScrapDifficulty.Hard, 77777);
            Assert.AreEqual(s1.Count, s2.Count);
            for (int i = 0; i < s1.Count; i++)
            {
                Assert.AreEqual(s1[i].Kind, s2[i].Kind);
                Assert.AreEqual(s1[i].GateIndex, s2[i].GateIndex);
                Assert.AreEqual(s1[i].TimeSec, s2[i].TimeSec, 0.0001f);
            }

            var engine = new ScrapMatchEngine();
            engine.Begin(ScrapDifficulty.Hard, new[] { true, true, true, true }, 77777, totalWaves: 8);
            Vector3[] pos = { Vector3.right * 10f, Vector3.left * 10f, Vector3.forward * 10f, Vector3.back * 10f };
            engine.Tick(ScrapMatchEngine.IntroDurationSec + 0.1f, pos);
            for (int step = 0; step < 120; step++)
            {
                engine.Tick(0.5f, pos, maxAliveCap: ScrapCatalog.DefaultMaxAliveEnemies);
                Assert.LessOrEqual(engine.AliveEnemiesCount, ScrapCatalog.DefaultMaxAliveEnemies);
            }
        }

        // =========================================================================
        // MILESTONE 2 TESTS: SHOP, UPGRADES, 6 COMBOS, RAGE/FRENZY & SPECIAL ENEMIES
        // =========================================================================

        [Test]
        public void F187_M2_UpgradeLedger_PricesCapsExactRefunds_ArmorRatio_AndReactorRepair()
        {
            // Verify exact price formula for Engine (base 30 -> 30, 45, 66, 90, 120)
            Assert.AreEqual(30, ScrapUpgradeLedger.LevelCost(30, 1));
            Assert.AreEqual(45, ScrapUpgradeLedger.LevelCost(30, 2));
            Assert.AreEqual(66, ScrapUpgradeLedger.LevelCost(30, 3));
            Assert.AreEqual(90, ScrapUpgradeLedger.LevelCost(30, 4));
            Assert.AreEqual(120, ScrapUpgradeLedger.LevelCost(30, 5));

            var engine = new ScrapMatchEngine();
            engine.Begin(ScrapDifficulty.Normal, new[] { true, true, false, false }, 555);
            Vector3[] pos = { new Vector3(10f, 0f, 0f), new Vector3(-10f, 0f, 0f), Vector3.zero, Vector3.zero };

            // Buying & refunding blocked in Intro/Combat!
            engine.CollectScrap(500);
            Assert.IsFalse(engine.TryBuyUpgrade(0, ScrapUpgrade.Engine), "Must NOT buy upgrades during Intro.");

            engine.Tick(ScrapMatchEngine.IntroDurationSec + 0.1f, pos);
            Assert.AreEqual(ScrapPhase.Combat, engine.Phase);
            Assert.IsFalse(engine.TryBuyUpgrade(0, ScrapUpgrade.Engine), "Must NOT buy upgrades during Combat.");

            // Damage P0 to 50% HP and damage Reactor to 1000 HP, clear wave 1 -> enter Shop!
            engine.DamagePlayer(0, 50f, 1);
            engine.DamageReactor(500f);
            for (int t = 0; t < 60; t++)
            {
                engine.Tick(1f, pos);
                while (engine.AliveEnemiesCount > 0) engine.NotifyEnemyKilled(ScrapEnemyKind.Rookie, 0);
                if (engine.Phase == ScrapPhase.WaveCleared) break;
            }
            engine.Tick(ScrapMatchEngine.WaveClearedDurationSec + 0.1f, pos);
            Assert.AreEqual(ScrapPhase.Shop, engine.Phase);

            // Note: Reactor received +3% free (+45 -> 1045 HP) and wave 1 bonus +30 scrap (wallet = 530)
            int walletBefore = engine.GetPlayerState(0).Scrap;
            Assert.AreEqual(1045f, engine.ReactorHp, 0.5f);

            // Buy Engine L1 (30) + L2 (45) + Armor L1 (35) = 110 scrap
            Assert.IsTrue(engine.TryBuyUpgrade(0, ScrapUpgrade.Engine));
            Assert.IsTrue(engine.TryBuyUpgrade(0, ScrapUpgrade.Engine));
            Assert.IsTrue(engine.TryBuyUpgrade(0, ScrapUpgrade.Armor));
            Assert.AreEqual(walletBefore - 110, engine.GetPlayerState(0).Scrap);
            Assert.AreEqual(2, engine.Upgrades.GetLevel(0, ScrapUpgrade.Engine));
            Assert.AreEqual(120f, engine.GetPlayerState(0).MaxHp, 0.1f, "Armor L1 raises MaxHP to 120.");
            Assert.AreEqual(60f, engine.GetPlayerState(0).Hp, 0.5f, "Armor L1 must preserve 50% HP ratio (50/100 -> 60/120)!");

            // Single refund returns exact paid price (45 for Engine L2)!
            Assert.IsTrue(engine.TryRefundUpgrade(0, ScrapUpgrade.Engine));
            Assert.AreEqual(walletBefore - 65, engine.GetPlayerState(0).Scrap);

            // Full refund returns remaining 65 (30 + 35) and restores MaxHP to 100 preserving 50% ratio!
            int refunded = engine.TryRefundAllUpgrades(0);
            Assert.AreEqual(65, refunded);
            Assert.AreEqual(walletBefore, engine.GetPlayerState(0).Scrap);
            Assert.AreEqual(100f, engine.GetPlayerState(0).MaxHp, 0.1f);
            Assert.AreEqual(50f, engine.GetPlayerState(0).Hp, 0.5f);

            // Reactor repair: 10 scrap -> +40 HP (non-refundable), clamped at ReactorMaxHp (1500)
            Assert.IsTrue(engine.TryRepairReactor(0));
            Assert.AreEqual(1085f, engine.ReactorHp, 0.5f);
            Assert.AreEqual(walletBefore - 10, engine.GetPlayerState(0).Scrap);
            for (int r = 0; r < 20; r++) engine.TryRepairReactor(0);
            Assert.AreEqual(1500f, engine.ReactorHp, 0.1f, "Reactor repair must clamp cleanly at ReactorMaxHp.");
            Assert.IsFalse(engine.TryRepairReactor(0), "Repair must refuse when Reactor is already full.");

            // Network 30-bit packing round-trip across all 10 upgrades
            engine.CollectScrap(3000);
            engine.TryBuyUpgrade(0, ScrapUpgrade.Engine);
            engine.TryBuyUpgrade(0, ScrapUpgrade.Destruction);
            engine.TryBuyUpgrade(0, ScrapUpgrade.Destruction);
            engine.TryBuyUpgrade(0, ScrapUpgrade.Repair);
            uint packed = engine.Upgrades.PackLevelsForNetwork(0);
            var copy = new ScrapUpgradeLedger();
            copy.UnpackLevelsFromNetwork(0, packed);
            Assert.AreEqual(1, copy.GetLevel(0, ScrapUpgrade.Engine));
            Assert.AreEqual(2, copy.GetLevel(0, ScrapUpgrade.Destruction));
            Assert.AreEqual(1, copy.GetLevel(0, ScrapUpgrade.Repair));
        }

        [Test]
        public void F187_M2_Combos_AllSixDetectInsideAndRejectOutsideWindows_AndNeverStackDamageMult()
        {
            var tracker = new ScrapComboTracker();

            // 1. SANDWICH: opposite directions (180 deg) within 0.60s -> 3x!
            var h1 = tracker.RecordPlayerHit(10, 0, 1.00f, Vector3.right, false, true, 2, false, Vector3.zero, Vector3.zero);
            Assert.AreEqual(ScrapCombo.None, h1.PrimaryCombo);
            // Also pass enemyAirborneOrStunned=true so BOTH Sandwich AND Pass qualify -> must NOT stack (must be 3x, not 6x!)
            var h2 = tracker.RecordPlayerHit(10, 1, 1.45f, Vector3.left, enemyAirborneOrStunned: true, false, 2, false, Vector3.zero, Vector3.zero);
            Assert.AreEqual(ScrapCombo.Sandwich, h2.PrimaryCombo);
            Assert.AreEqual(3.0f, h2.DamageMultiplier, 0.001f, "Combo damage multipliers must NEVER stack (max 3x).");

            // Outside 0.60s window or parallel direction -> NO Sandwich
            tracker.Reset();
            tracker.RecordPlayerHit(11, 0, 1.00f, Vector3.right, false, false, 2, false, Vector3.zero, Vector3.zero);
            var tooLate = tracker.RecordPlayerHit(11, 1, 1.80f, Vector3.left, false, false, 2, false, Vector3.zero, Vector3.zero);
            Assert.AreEqual(ScrapCombo.None, tooLate.PrimaryCombo);

            tracker.Reset();
            tracker.RecordPlayerHit(110, 0, 1.00f, Vector3.right, false, false, 2, false, Vector3.zero, Vector3.zero);
            var sameDir = tracker.RecordPlayerHit(110, 1, 1.20f, Vector3.right, false, false, 2, false, Vector3.zero, Vector3.zero);
            Assert.AreEqual(ScrapCombo.None, sameDir.PrimaryCombo);

            // 2. PASS / ALLEY-OOP: ally launches -> other player hits airborne/stunned within 1.5s -> 2x!
            tracker.Reset();
            tracker.RecordPlayerHit(12, 0, 5.00f, Vector3.forward, false, thisHitLaunches: true, 2, false, Vector3.zero, Vector3.zero);
            var passHit = tracker.RecordPlayerHit(12, 1, 6.10f, Vector3.forward, enemyAirborneOrStunned: true, false, 2, false, Vector3.zero, Vector3.zero);
            Assert.AreEqual(ScrapCombo.Pass, passHit.PrimaryCombo);
            Assert.AreEqual(2.0f, passHit.DamageMultiplier, 0.001f);

            // 3. PINBALL: 2P (P0 -> P1 -> P0 within 4s) triggers blast; consecutive same player does NOT; 3P requires 3 distinct players!
            tracker.Reset();
            tracker.RecordPlayerHit(13, 0, 10.0f, Vector3.right, false, false, teamSize: 2, false, Vector3.zero, Vector3.zero);
            tracker.RecordPlayerHit(13, 1, 11.2f, Vector3.right, false, false, teamSize: 2, false, Vector3.zero, Vector3.zero);
            var pin2p = tracker.RecordPlayerHit(13, 0, 12.5f, Vector3.right, false, false, teamSize: 2, false, Vector3.zero, Vector3.zero);
            Assert.IsTrue(pin2p.TriggerPinballBlast, "Pinball must work in 2-player teams (P0 -> P1 -> P0).");

            tracker.Reset();
            tracker.RecordPlayerHit(14, 0, 10.0f, Vector3.right, false, false, teamSize: 3, false, Vector3.zero, Vector3.zero);
            tracker.RecordPlayerHit(14, 1, 11.0f, Vector3.right, false, false, teamSize: 3, false, Vector3.zero, Vector3.zero);
            var notEnough3p = tracker.RecordPlayerHit(14, 0, 12.0f, Vector3.right, false, false, teamSize: 3, false, Vector3.zero, Vector3.zero);
            Assert.IsFalse(notEnough3p.TriggerPinballBlast, "In 3-player team, Pinball requires 3 distinct players.");
            var pin3p = tracker.RecordPlayerHit(14, 2, 12.5f, Vector3.right, false, false, teamSize: 3, false, Vector3.zero, Vector3.zero);
            Assert.IsTrue(pin3p.TriggerPinballBlast);

            // 4. SAVE: enemy within 12m threatening Reactor knocked > 60 deg away -> +10 team scrap ONCE per enemy!
            tracker.Reset();
            Vector3 nearReactor = new Vector3(8f, 0f, 0f); // toReactor = (-1, 0, 0)
            var saveHit = tracker.RecordPlayerHit(15, 0, 20.0f, Vector3.right, false, true, 2, enemyThreateningReactor: true, nearReactor, Vector3.zero);
            Assert.IsTrue(saveHit.TriggerSaveBonus);
            var saveRepeat = tracker.RecordPlayerHit(15, 1, 20.5f, Vector3.right, false, true, 2, enemyThreateningReactor: true, nearReactor, Vector3.zero);
            Assert.IsFalse(saveRepeat.TriggerSaveBonus, "Save bonus must trigger at most once per enemy.");

            // 5. DOMINO: chain kills <= 2.0s apart scale 1.25x, 1.5x, ..., capped at 2.5x; reset after > 2s
            tracker.Reset();
            Assert.IsFalse(tracker.RecordChainKill(1.0f, true).Triggered);
            var d2 = tracker.RecordChainKill(2.0f, true);
            Assert.IsTrue(d2.Triggered);
            Assert.AreEqual(1.25f, d2.ScrapMultiplier, 0.001f);
            ScrapDominoResult dLast = default;
            for (int k = 0; k < 8; k++) dLast = tracker.RecordChainKill(2.5f + k * 0.5f, true);
            Assert.AreEqual(2.5f, dLast.ScrapMultiplier, 0.001f, "Domino scrap multiplier must cap at 2.5x.");
            Assert.IsFalse(tracker.RecordChainKill(20.0f, true).Triggered, "Domino chain must reset after > 2s gap.");

            // 6. REVENGE: killing exact enemy that downed ally cuts AutoRespawnRemaining by 6s (min 1s) + 10 Rage!
            var engine = new ScrapMatchEngine();
            engine.Begin(ScrapDifficulty.Normal, new[] { true, true, false, false }, 77);
            Vector3[] pos = { new Vector3(10f, 0f, 0f), new Vector3(-10f, 0f, 0f), Vector3.zero, Vector3.zero };
            engine.Tick(ScrapMatchEngine.IntroDurationSec + 0.1f, pos);
            engine.DamagePlayer(0, 200f, enemyId: 42);
            Assert.AreEqual(15f, engine.GetPlayerState(0).AutoRespawnRemaining, 0.01f);

            ScrapCombo firedCombo = ScrapCombo.None;
            engine.OnComboTriggered += (c, _) => firedCombo = c;
            engine.NotifyEnemyKilled(ScrapEnemyKind.Hunter, 1, enemyId: 42);
            Assert.AreEqual(ScrapCombo.Revenge, firedCombo);
            Assert.AreEqual(9f, engine.GetPlayerState(0).AutoRespawnRemaining, 0.1f, "Revenge must cut respawn timer by 6s.");
            Assert.AreEqual(11f, engine.RageMeter.Rage, 0.1f, "Kill (+1) + Revenge (+10) = 11 Rage.");
        }

        [Test]
        public void F187_M2_RageAndFrenzy_FillsTo100_Lasts12s_BlocksGainDuring_AndRetryHalves()
        {
            var engine = new ScrapMatchEngine();
            engine.Begin(ScrapDifficulty.Hard, new[] { true, true, false, false }, 101);
            Vector3[] pos = { new Vector3(10f, 0f, 0f), new Vector3(-10f, 0f, 0f), Vector3.zero, Vector3.zero };
            engine.Tick(ScrapMatchEngine.IntroDurationSec + 0.1f, pos);

            engine.AddRage(60f);
            Assert.AreEqual(60f, engine.RageMeter.Rage, 0.01f);
            Assert.IsFalse(engine.RageMeter.IsFrenzyActive);

            // Hit 100 -> auto-activates 12s Frenzy!
            engine.AddRage(40f);
            Assert.IsTrue(engine.RageMeter.IsFrenzyActive);
            Assert.AreEqual(0f, engine.RageMeter.Rage, 0.01f);
            Assert.AreEqual(12f, engine.RageMeter.FrenzyRemainingSec, 0.01f);
            Assert.AreEqual(15, engine.ComputeEffectiveScrapDrop(10), "Frenzy grants 1.5x scrap.");

            // Rage must NOT accumulate during Frenzy!
            engine.AddRage(50f);
            Assert.AreEqual(0f, engine.RageMeter.Rage, 0.01f);

            // After 12.1s, Frenzy ends cleanly
            engine.RageMeter.Tick(12.1f);
            Assert.IsFalse(engine.RageMeter.IsFrenzyActive);
            Assert.AreEqual(10, engine.ComputeEffectiveScrapDrop(10));

            // Retry halves current Rage
            engine.AddRage(80f);
            engine.RetryCurrentWave();
            Assert.AreEqual(40f, engine.RageMeter.Rage, 0.01f, "Retrying wave must halve Rage.");
        }

        [Test]
        public void F187_M2_SpecialEnemies_GuardianRammerMechanic_PureRules()
        {
            // 1. Guardian: protects allies within 6m, never itself, does not stack!
            Vector3[] positions = { Vector3.zero, new Vector3(4f, 0f, 0f), new Vector3(3f, 0f, 0f), new Vector3(12f, 0f, 0f) };
            ScrapEnemyKind[] kinds = { ScrapEnemyKind.Guardian, ScrapEnemyKind.Rookie, ScrapEnemyKind.Guardian, ScrapEnemyKind.Hunter };
            bool[] active = { true, true, true, true };
            Assert.IsFalse(ScrapEnemyBrain.IsProtectedByGuardian(0, positions, kinds, active, 4), "Guardian must NOT protect itself.");
            Assert.IsFalse(ScrapEnemyBrain.IsProtectedByGuardian(2, positions, kinds, active, 4), "Guardian must NOT protect another Guardian.");
            Assert.IsTrue(ScrapEnemyBrain.IsProtectedByGuardian(1, positions, kinds, active, 4), "Rookie within 6m must be shielded.");
            Assert.IsFalse(ScrapEnemyBrain.IsProtectedByGuardian(3, positions, kinds, active, 4), "Hunter at 12m must NOT be shielded.");

            // 2. Rammer: Approach -> 0.9s Telegraph -> 1.4s 22 m/s Charge -> 1.5s Stunned -> Approach
            ScrapEnemyDef ramDef = ScrapCatalog.GetEnemy(ScrapEnemyKind.Rammer);
            Vector3[] pPos = { new Vector3(0f, 0f, 0f) };
            bool[] pAlive = { true };
            var s1 = ScrapEnemyBrain.StepRammer(ramDef, ScrapRammerPhase.Approach, 0f, Vector3.forward, new Vector3(10f, 0f, 0f), Vector3.zero, pPos, pAlive, false, 0.1f);
            Assert.AreEqual(ScrapRammerPhase.Telegraph, s1.NextPhase);
            Assert.IsTrue(s1.EnteredTelegraph);

            var s2 = ScrapEnemyBrain.StepRammer(ramDef, s1.NextPhase, s1.NextPhaseTimer, s1.NextChargeDir, new Vector3(10f, 0f, 0f), Vector3.zero, pPos, pAlive, false, 0.95f);
            Assert.AreEqual(ScrapRammerPhase.Charge, s2.NextPhase);
            Assert.AreEqual(ScrapEnemyBrain.RammerChargeSpeed, s2.DesiredVelocity.magnitude, 0.1f);

            var s3 = ScrapEnemyBrain.StepRammer(ramDef, s2.NextPhase, s2.NextPhaseTimer, s2.NextChargeDir, new Vector3(18f, 0f, 0f), Vector3.zero, pPos, pAlive, false, 1.5f);
            Assert.AreEqual(ScrapRammerPhase.Stunned, s3.NextPhase);

            var s4 = ScrapEnemyBrain.StepRammer(ramDef, s3.NextPhase, s3.NextPhaseTimer, s3.NextChargeDir, new Vector3(18f, 0f, 0f), Vector3.zero, pPos, pAlive, false, 1.6f);
            Assert.AreEqual(ScrapRammerPhase.Approach, s4.NextPhase);

            // 3. Mechanic: heals most-damaged ally within 7m (12 HP/s), pauses when suppressed
            float[] hp = { 120f, 30f, 80f };
            float[] maxHp = { 120f, 120f, 120f };
            ScrapEnemyKind[] mKinds = { ScrapEnemyKind.Mechanic, ScrapEnemyKind.Tank, ScrapEnemyKind.Hunter };
            Vector3[] mPos = { new Vector3(10f, 0f, 0f), new Vector3(14f, 0f, 0f), new Vector3(13f, 0f, 0f) };
            bool[] mAct = { true, true, true };
            var healRes = ScrapEnemyBrain.ComputeMechanicStep(0, ScrapCatalog.GetEnemy(ScrapEnemyKind.Mechanic), mPos[0], Vector3.zero, mPos, hp, maxHp, mKinds, mAct, 3, new[] { new Vector3(-20f, 0f, 0f) }, pAlive, 0f, 1.0f);
            Assert.AreEqual(1, healRes.HealTargetIndex, "Mechanic must heal the most-damaged ally within 7m.");
            Assert.AreEqual(ScrapEnemyBrain.MechanicHealRatePerSec, healRes.HealAmount, 0.01f);

            var suppressed = ScrapEnemyBrain.ComputeMechanicStep(0, ScrapCatalog.GetEnemy(ScrapEnemyKind.Mechanic), mPos[0], Vector3.zero, mPos, hp, maxHp, mKinds, mAct, 3, new[] { new Vector3(-20f, 0f, 0f) }, pAlive, 1.5f, 1.0f);
            Assert.AreEqual(-1, suppressed.HealTargetIndex, "Suppressed Mechanic must NOT heal.");
        }

        [Test]
        public void F187_M2_WavePreview_MatchesExactRealSpawns_AcrossAll8WavesAndDifficulties()
        {
            foreach (ScrapDifficulty diff in new[] { ScrapDifficulty.Normal, ScrapDifficulty.Hard, ScrapDifficulty.Expert })
            {
                for (int wave = 1; wave <= ScrapWaveTable.CurrentTotalWaves; wave++)
                {
                    for (int team = 1; team <= 4; team++)
                    {
                        var schedule = ScrapWaveTable.BuildSpawnSchedule(wave, team, diff, 20261228);
                        var preview = ScrapWaveTable.GetWavePreviewCounts(wave, team, diff, 20261228);

                        var realCounts = new Dictionary<ScrapEnemyKind, int>();
                        for (int i = 0; i < schedule.Count; i++)
                        {
                            if (!realCounts.ContainsKey(schedule[i].Kind)) realCounts[schedule[i].Kind] = 0;
                            realCounts[schedule[i].Kind]++;
                        }

                        Assert.AreEqual(realCounts.Count, preview.Count, $"Preview kind count mismatch wave={wave} team={team} diff={diff}.");
                        int previewSum = 0;
                        for (int i = 0; i < preview.Count; i++)
                        {
                            Assert.AreEqual(realCounts[preview[i].Kind], preview[i].Count, $"Count mismatch for {preview[i].Kind}.");
                            previewSum += preview[i].Count;
                        }
                        Assert.AreEqual(schedule.Count, previewSum);
                    }
                }
            }
        }

        // =========================================================================
        // MILESTONE 3 TESTS: 10 WAVES, 8 OBJECTIVES, TITAN, 3-PHASE BOSS, VOTES, 11 MUTATORS, ENDLESS
        // =========================================================================

        [Test]
        public void F187_M3_FinalWaveTable_UsesAll8ObjectivesAndAllEnemies_TitanAt5_BossAt10()
        {
            Assert.AreEqual(10, ScrapWaveTable.CurrentTotalWaves);
            var seenObjectives = new HashSet<ScrapObjective>();
            var seenEnemies = new HashSet<ScrapEnemyKind>();

            for (int w = 1; w <= 10; w++)
            {
                ScrapWaveSpec spec = ScrapWaveTable.GetWaveSpec(w);
                seenObjectives.Add(spec.Objective);
                for (int g = 0; g < spec.Groups.Length; g++)
                    seenEnemies.Add(spec.Groups[g].Kind);
            }

            Assert.AreEqual(8, seenObjectives.Count, "10-wave table must cover all 8 distinct objectives.");
            Assert.IsTrue(System.Array.Exists(ScrapWaveTable.GetWaveSpec(5).Groups, g => g.Kind == ScrapEnemyKind.Titan), "Wave 5 must feature Titan.");
            Assert.IsTrue(System.Array.Exists(ScrapWaveTable.GetWaveSpec(10).Groups, g => g.Kind == ScrapEnemyKind.Boss), "Wave 10 must feature Final Boss.");
            Assert.AreEqual(ScrapObjective.Boss, ScrapWaveTable.GetWaveSpec(10).Objective);

            ScrapEnemyKind[] required =
            {
                ScrapEnemyKind.Rookie, ScrapEnemyKind.Sprinter, ScrapEnemyKind.Hunter, ScrapEnemyKind.Kamikaze,
                ScrapEnemyKind.Tank, ScrapEnemyKind.Mechanic, ScrapEnemyKind.Rammer, ScrapEnemyKind.Guardian,
                ScrapEnemyKind.Splitter, ScrapEnemyKind.Titan, ScrapEnemyKind.Convoy, ScrapEnemyKind.Fugitive, ScrapEnemyKind.Boss
            };
            foreach (ScrapEnemyKind k in required)
                Assert.IsTrue(seenEnemies.Contains(k), $"10-wave table missing enemy kind {k}.");
        }

        [Test]
        public void F187_M3_Pacing_TenWaveRunIsBetween20And30Minutes()
        {
            float totalSec = ScrapWaveTable.ComputeEstimatedTenWaveRunSeconds();
            Assert.GreaterOrEqual(totalSec, 20f * 60f, $"Run too short: {totalSec / 60f:F1} min.");
            Assert.LessOrEqual(totalSec, 30f * 60f, $"Run too long: {totalSec / 60f:F1} min.");
        }

        [Test]
        public void F187_M3_EachObjective_HasReachableWinAndLoss()
        {
            var tracker = new ScrapObjectiveTracker();

            // 1 & 2. Elimination / Defense
            tracker.ResetForWave(ScrapObjective.Elimination);
            Assert.AreEqual(ScrapObjectiveOutcome.Ongoing, tracker.EvaluateOutcome(10f, 0f, 1, 2, out _));
            Assert.AreEqual(ScrapObjectiveOutcome.Won, tracker.EvaluateOutcome(10f, 0f, 0, 0, out _));

            // 3. Survival
            tracker.ResetForWave(ScrapObjective.Survival);
            Assert.AreEqual(ScrapObjectiveOutcome.Ongoing, tracker.EvaluateOutcome(45f, 90f, 0, 5, out _));
            Assert.AreEqual(ScrapObjectiveOutcome.Won, tracker.EvaluateOutcome(90.1f, 90f, 0, 5, out _));

            // 4. Interception (win >=1 destroyed & all 3 resolved; lose if all 3 arrive!)
            tracker.ResetForWave(ScrapObjective.Interception);
            tracker.NotifyConvoyArrived();
            tracker.NotifyConvoyArrived();
            tracker.NotifyConvoyDestroyed();
            Assert.AreEqual(ScrapObjectiveOutcome.Won, tracker.EvaluateOutcome(50f, 0f, 0, 0, out _));
            tracker.ResetForWave(ScrapObjective.Interception);
            tracker.NotifyConvoyArrived(); tracker.NotifyConvoyArrived(); tracker.NotifyConvoyArrived();
            Assert.AreEqual(ScrapObjectiveOutcome.Lost, tracker.EvaluateOutcome(50f, 0f, 0, 0, out _));

            // 5. Escort (win at 2 full laps; lose when truck HP reaches 0)
            tracker.ResetForWave(ScrapObjective.Escort);
            tracker.TickObjective(ScrapObjectiveTracker.EscortTwoLapDurationSec + 1f, Vector3.zero, null, null, null, null, null, 0);
            Assert.AreEqual(ScrapObjectiveOutcome.Won, tracker.EvaluateOutcome(120f, 0f, 0, 0, out _));
            tracker.ResetForWave(ScrapObjective.Escort);
            tracker.SetEscortTruckHp(0f, 600f);
            Assert.AreEqual(ScrapObjectiveOutcome.Lost, tracker.EvaluateOutcome(20f, 0f, 0, 0, out _));

            // 6. Territory (contested zone scores 0; uncontested scores 0.4/s -> win at 100 pts; timeout at 180s loses)
            tracker.ResetForWave(ScrapObjective.Territory);
            Vector3 z0 = ScrapObjectiveTracker.GetTerritoryZoneCenter(0, Vector3.zero);
            tracker.TickObjective(10f, Vector3.zero, new[] { z0 }, new[] { true }, new[] { z0 }, new[] { ScrapEnemyKind.Rookie }, new[] { true }, 1);
            Assert.AreEqual(0f, tracker.TerritoryPoints, 0.001f, "Contested zone must NOT score points.");
            tracker.TickObjective(10f, Vector3.zero, new[] { z0 }, new[] { true }, null, null, null, 0);
            Assert.AreEqual(4.0f, tracker.TerritoryPoints, 0.05f, "Held zone must score 0.4 pts/s.");
            tracker.TickObjective(250f, Vector3.zero, new[] { z0 }, new[] { true }, null, null, null, 0);
            Assert.AreEqual(ScrapObjectiveOutcome.Won, tracker.EvaluateOutcome(260f, 0f, 0, 0, out _));
            tracker.ResetForWave(ScrapObjective.Territory);
            tracker.TickObjective(181f, Vector3.zero, null, null, null, null, null, 0);
            Assert.AreEqual(ScrapObjectiveOutcome.Lost, tracker.EvaluateOutcome(181f, 0f, 0, 0, out _));

            // 7. Hunt (win on Fugitive kill; lose on escape)
            tracker.ResetForWave(ScrapObjective.Hunt);
            tracker.NotifyFugitiveDestroyed();
            Assert.AreEqual(ScrapObjectiveOutcome.Won, tracker.EvaluateOutcome(30f, 0f, 0, 0, out _));
            tracker.ResetForWave(ScrapObjective.Hunt);
            tracker.TickObjective(ScrapObjectiveTracker.HuntEscapeTotalSec + 1f, Vector3.zero, null, null, null, null, null, 0);
            Assert.AreEqual(ScrapObjectiveOutcome.Lost, tracker.EvaluateOutcome(105f, 0f, 0, 0, out _));

            // 8. Boss
            tracker.ResetForWave(ScrapObjective.Boss);
            Assert.AreEqual(ScrapObjectiveOutcome.Ongoing, tracker.EvaluateOutcome(10f, 0f, 0, 1, out _));
            tracker.NotifyBossDefeated();
            Assert.AreEqual(ScrapObjectiveOutcome.Won, tracker.EvaluateOutcome(10f, 0f, 0, 0, out _));
        }

        [Test]
        public void F187_M3_Votes_OfferThreeUniqueEveryTwoWaves_NeverRepeatedOrAdverse()
        {
            var state = new ScrapMutatorState();
            var picked = new HashSet<int>();

            for (int wave = 2; wave <= 8; wave += 2)
            {
                Assert.IsTrue(state.OpenVote(20261228, wave));
                var roundOpts = new HashSet<int>();
                for (int o = 0; o < 3; o++)
                {
                    int bit = state.GetVoteOption(o);
                    Assert.GreaterOrEqual(bit, 0);
                    Assert.Less(bit, ScrapMutatorState.PlayerMutatorCount, "Adverse mutators must NEVER appear in player votes.");
                    Assert.IsFalse(picked.Contains(bit), "Already chosen mutators must NEVER repeat.");
                    Assert.IsTrue(roundOpts.Add(bit), "3 options in a vote must be unique.");
                }
                state.CastVote(0, 1);
                int winner = state.ResolveVote(20261228, wave);
                Assert.AreEqual(state.GetVoteOption(1), winner);
                picked.Add(winner);
            }
            Assert.AreEqual(4, picked.Count);
        }

        [Test]
        public void F187_M3_EachMutator_ChangesOnlyItsDocumentedStats()
        {
            ScrapMutatorModifiers def = ScrapMutatorModifiers.Default;

            var hw = ScrapMutatorState.ComputeModifiersFromBits((ushort)(1 << (int)ScrapMutator.Heavyweight));
            Assert.AreEqual(1.40f, hw.PlayerImpactForceMult, 0.001f);
            Assert.AreEqual(0.80f, hw.EnemyKnockbackTakenMult, 0.001f);
            Assert.AreEqual(def.ScrapMult, hw.ScrapMult, 0.001f);

            var we = ScrapMutatorState.ComputeModifiersFromBits((ushort)(1 << (int)ScrapMutator.WarEconomy));
            Assert.AreEqual(1.50f, we.ScrapMult, 0.001f);
            Assert.AreEqual(1.20f, we.EnemyCountMult, 0.001f);

            var lc = ScrapMutatorState.ComputeModifiersFromBits((ushort)(1 << (int)ScrapMutator.LastChance));
            Assert.IsTrue(lc.HasLastChance);
            Assert.AreEqual(0.75f, lc.ReactorMaxHpMult, 0.001f);

            var vp = ScrapMutatorState.ComputeModifiersFromBits((ushort)(1 << (int)ScrapMutator.Vampirism));
            Assert.AreEqual(6.0f, vp.KillHealHp, 0.001f);
            Assert.AreEqual(0.30f, vp.ReviveHpFraction, 0.001f);

            var dp = ScrapMutatorState.ComputeModifiersFromBits((ushort)(1 << (int)ScrapMutator.Duplication));
            Assert.IsTrue(dp.DoubleItemBoxUses);
            Assert.AreEqual(0.15f, dp.EnemyTwinSpawnChance, 0.001f);

            var nb = ScrapMutatorState.ComputeModifiersFromBits((ushort)(1 << (int)ScrapMutator.NoBrakes));
            Assert.AreEqual(1.25f, nb.PlayerSpeedMult, 0.001f);
            Assert.AreEqual(0.35f, nb.PlayerBrakeReverseMult, 0.001f);
            Assert.AreEqual(1.15f, nb.EnemySpeedMult, 0.001f);

            var pm = ScrapMutatorState.ComputeModifiersFromBits((ushort)(1 << (int)ScrapMutator.ProMechanics));
            Assert.AreEqual(2.0f, pm.ReviveSpeedMult, 0.001f);
            Assert.AreEqual(1.5f, pm.ReactorRepairMult, 0.001f);
            Assert.AreEqual(25.0f, pm.AutoRespawnDurationSec, 0.001f);

            var an = ScrapMutatorState.ComputeModifiersFromBits((ushort)(1 << (int)ScrapMutator.AllOrNothing));
            Assert.AreEqual(1.50f, an.ComboEffectMult, 0.001f);
            Assert.AreEqual(0.80f, an.NonComboDamageMult, 0.001f);

            Assert.AreEqual(0.70f, ScrapMutatorState.ComputeModifiersFromBits((ushort)(1 << (int)ScrapMutator.RustyCore)).ReactorMaxHpMult, 0.001f);
            Assert.AreEqual(1.20f, ScrapMutatorState.ComputeModifiersFromBits((ushort)(1 << (int)ScrapMutator.HotEngines)).EnemySpeedMult, 0.001f);
            Assert.AreEqual(0.75f, ScrapMutatorState.ComputeModifiersFromBits((ushort)(1 << (int)ScrapMutator.ScrapTax)).ScrapMult, 0.001f);
        }

        [Test]
        public void F187_M3_Difficulty_RetriesScalingAndNightmareAdverse_MatchTable()
        {
            Assert.AreEqual(3, ScrapCatalog.GetDifficulty(ScrapDifficulty.Normal).Retries);
            Assert.AreEqual(2, ScrapCatalog.GetDifficulty(ScrapDifficulty.Hard).Retries);
            Assert.AreEqual(1, ScrapCatalog.GetDifficulty(ScrapDifficulty.Expert).Retries);
            Assert.AreEqual(0, ScrapCatalog.GetDifficulty(ScrapDifficulty.Nightmare).Retries);
            Assert.AreEqual(0, ScrapCatalog.GetDifficulty(ScrapDifficulty.Endless).Retries);

            Assert.GreaterOrEqual(ScrapCatalog.GetDifficulty(ScrapDifficulty.Normal).EnemyHpMult, 1.25f);
            Assert.GreaterOrEqual(ScrapCatalog.GetDifficulty(ScrapDifficulty.Normal).EnemyDamageMult, 1.35f);
            Assert.GreaterOrEqual(ScrapCatalog.GetDifficulty(ScrapDifficulty.Nightmare).EnemyHpMult, 2.00f);
            Assert.GreaterOrEqual(ScrapCatalog.GetDifficulty(ScrapDifficulty.Nightmare).EnemyDamageMult, 2.15f);

            var engine = new ScrapMatchEngine();
            engine.Begin(ScrapDifficulty.Nightmare, new[] { true, true, false, false }, 321);
            int adverseCount = 0;
            for (int b = ScrapMutatorState.PlayerMutatorCount; b < ScrapMutatorState.TotalMutatorCount; b++)
                if (engine.Mutators.Has((ScrapMutator)b)) adverseCount++;
            Assert.AreEqual(1, adverseCount, "Nightmare must activate exactly 1 adverse mutator at match start.");
            Assert.IsFalse(engine.CanRetryWave, "Nightmare has 0 retries.");
        }

        [Test]
        public void F192_SoloOnePlayer_AndHarderChallengeScaling_WorkCleanly()
        {
            // 1. Solo 1-player match runs cleanly without forcing a 2nd player
            var engine = new ScrapMatchEngine();
            engine.Begin(ScrapDifficulty.Normal, new[] { true, false, false, false }, 20261228);
            Assert.AreEqual(1, engine.ActivePlayerCount, "Solo SCRAP must keep ActivePlayerCount == 1.");
            Assert.IsTrue(engine.GetPlayerState(0).Active);
            Assert.IsFalse(engine.GetPlayerState(1).Active);
            Assert.AreEqual(3, engine.RetriesRemaining, "Normal must grant 3 finite retries.");

            Vector3[] pos = { new Vector3(10f, 0f, 0f), Vector3.zero, Vector3.zero, Vector3.zero };
            engine.Tick(ScrapMatchEngine.IntroDurationSec + 0.1f, pos);
            Assert.AreEqual(ScrapPhase.Combat, engine.Phase);

            // Solo player downed -> immediate Defeat screen, retry consumes 1 retry (3 -> 2)
            Assert.IsTrue(engine.DamagePlayer(0, 200f, 1));
            Assert.AreEqual(ScrapPhase.Defeat, engine.Phase, "F-195: Downing all active players must immediately trigger Defeat.");
            Assert.AreEqual("scrap.defeat.team_wiped", engine.DefeatReasonKey);
            Assert.IsTrue(engine.RetryCurrentWave());
            Assert.AreEqual(ScrapPhase.Intro, engine.Phase);
            Assert.AreEqual(2, engine.RetriesRemaining);

            // Reactor destroyed -> immediate Defeat screen with reactor_destroyed reason!
            engine.Tick(ScrapMatchEngine.IntroDurationSec + 0.1f, pos);
            engine.DamageReactor(2500f);
            Assert.AreEqual(ScrapPhase.Defeat, engine.Phase, "F-195: Destroying Reactor must immediately trigger Defeat.");
            Assert.AreEqual("scrap.defeat.reactor_destroyed", engine.DefeatReasonKey);

            // 2. Scaling monotonically rises 1P < 2P < 3P < 4P
            Assert.Less(ScrapCatalog.GetTeamCountScale(1), ScrapCatalog.GetTeamCountScale(2));
            Assert.Less(ScrapCatalog.GetTeamHpScale(1), ScrapCatalog.GetTeamHpScale(2));
            Assert.Less(ScrapCatalog.GetTeamCountScale(2), ScrapCatalog.GetTeamCountScale(3));
            Assert.Less(ScrapCatalog.GetTeamCountScale(3), ScrapCatalog.GetTeamCountScale(4));

            // 3. Harder challenge: Wave 1 already brings Sprinters & Hunters, Wave 10 ramps steeply, head-on bruises player
            ScrapWaveSpec w1 = ScrapWaveTable.GetWaveSpec(1);
            Assert.IsTrue(System.Array.Exists(w1.Groups, g => g.Kind == ScrapEnemyKind.Sprinter), "Wave 1 must include Sprinters.");
            Assert.IsTrue(System.Array.Exists(w1.Groups, g => g.Kind == ScrapEnemyKind.Hunter), "Wave 1 must include Hunters.");

            float w1Hp = ScrapCatalog.ComputeScaledEnemyHp(ScrapEnemyKind.Rookie, 1, 2, ScrapDifficulty.Normal);
            float w10Hp = ScrapCatalog.ComputeScaledEnemyHp(ScrapEnemyKind.Rookie, 10, 2, ScrapDifficulty.Normal);
            Assert.Greater(w10Hp / w1Hp, 1.85f, "Per-wave HP scaling must ramp steeply by Wave 10.");

            float w1Dmg = ScrapCatalog.ComputeScaledEnemyDamage(12f, 1, ScrapDifficulty.Normal);
            float w10Dmg = ScrapCatalog.ComputeScaledEnemyDamage(12f, 10, ScrapDifficulty.Normal);
            Assert.Greater(w10Dmg / w1Dmg, 1.65f, "Per-wave damage scaling must ramp steeply by Wave 10.");

            ScrapImpact headOn = ScrapCombatMath.ResolvePlayerEnemyCollision(
                Vector3.zero, new Vector3(10f, 0f, 0f),
                new Vector3(3f, 0f, 0f), new Vector3(-10f, 0f, 0f),
                ScrapCatalog.GetEnemy(ScrapEnemyKind.Hunter), 1, ScrapDifficulty.Normal, playerDashing: false);
            Assert.Greater(headOn.DamageToPlayer, 0f, "Careless head-on trade must deal contact damage to player.");
        }

        [Test]
        public void F193_ActivePushRamVelocity_AndFlippedSelfRightPredicates_WorkCleanly()
        {
            // 1. Bumper-to-bumper active push overrides PhysX zeroed velocity so pushing/grinding enemies always deals damage!
            Vector3 idleVel = ScrapCombatMath.ComputeEffectiveRamVelocity(
                Vector3.zero, Vector3.zero, new Vector3(2f, 0f, 0f), Vector3.right,
                holdingForward: false, holdingBackward: false, turboOrFrenzy: false);
            Assert.AreEqual(0f, idleVel.magnitude, 0.001f, "Idle stationary car must NOT auto-ram.");

            Vector3 pushVel = ScrapCombatMath.ComputeEffectiveRamVelocity(
                Vector3.zero, Vector3.zero, new Vector3(2f, 0f, 0f), Vector3.right,
                holdingForward: true, holdingBackward: false, turboOrFrenzy: false);
            Assert.GreaterOrEqual(pushVel.x, ScrapCombatMath.ActivePushMinClosingSpeed - 0.01f);
            Assert.Greater(ScrapCombatMath.RamDamage(pushVel.magnitude), 25f, "Active forward push must deal real ram damage.");

            Vector3 turboVel = ScrapCombatMath.ComputeEffectiveRamVelocity(
                Vector3.zero, Vector3.zero, new Vector3(2f, 0f, 0f), Vector3.right,
                holdingForward: false, holdingBackward: false, turboOrFrenzy: true);
            Assert.GreaterOrEqual(turboVel.x, ScrapCombatMath.TurboPushMinClosingSpeed - 0.01f);

            // 2. Overturned / sideways car rock-to-roll assist & fallback safety predicate (F-193 / F-194)
            Assert.IsTrue(ScrapCombatMath.ComputeOverturnedRollAssist(
                Vector3.forward, Vector3.down, Vector3.left, steerInput: 1f, throttleOrDrift: false, fixedDt: 0.02f,
                out Vector3 angRight, out float upRight), "Steering right while flipped must produce roll angular velocity.");
            Assert.Less(angRight.z, -0.1f, "Steering right must roll clockwise around forward axis.");
            Assert.Greater(upRight, 0f, "Rock-to-roll must include gentle stabilizing upward assist.");

            Assert.IsTrue(ScrapCombatMath.ComputeOverturnedRollAssist(
                Vector3.forward, Vector3.down, Vector3.left, steerInput: -1f, throttleOrDrift: false, fixedDt: 0.02f,
                out Vector3 angLeft, out _), "Steering left while flipped must produce opposite roll angular velocity.");
            Assert.Greater(angLeft.z, 0.1f, "Steering left must roll counter-clockwise around forward axis.");

            Assert.IsFalse(ScrapCombatMath.ComputeOverturnedRollAssist(
                Vector3.forward, Vector3.up, Vector3.right, steerInput: 1f, throttleOrDrift: true, fixedDt: 0.02f,
                out _, out _), "Upright car must NOT apply overturned roll assist.");

            Assert.IsFalse(ScrapCombatMath.ShouldTriggerSelfRight(0.95f, false, 0f, 5f, true), "Upright car must NOT self-right.");
            Assert.IsFalse(ScrapCombatMath.ShouldTriggerSelfRight(0.42f, true, 0f, 5f, true), "Mildly tilted grounded car must NOT self-right.");
            Assert.IsTrue(ScrapCombatMath.ShouldTriggerSelfRight(0.10f, true, 0.2f, 3.05f, false), "Severely sideways car with grazing wheel MUST auto-right at fallback.");
            Assert.IsFalse(ScrapCombatMath.ShouldTriggerSelfRight(-1.0f, false, 9.0f, 5f, true), "Mid-air tumble must wait until settled.");
            Assert.IsFalse(ScrapCombatMath.ShouldTriggerSelfRight(-1.0f, false, 0.2f, 1.00f, true), "Rocking car gets time to physically roll before safety hop.");
            Assert.IsTrue(ScrapCombatMath.ShouldTriggerSelfRight(-1.0f, false, 0.2f, 2.25f, true), "Wedged rocking car must trigger safety hop at 2.2s.");
            Assert.IsFalse(ScrapCombatMath.ShouldTriggerSelfRight(-1.0f, false, 0.2f, 2.00f, false), "No-input auto-right waits 3.0s.");
            Assert.IsTrue(ScrapCombatMath.ShouldTriggerSelfRight(-1.0f, false, 0.2f, 3.05f, false), "Untouched overturned car must auto-right at 3.0s.");

            // 3. F-194: SCRAP defaults to 0 AI bots while PvP modes stay at 3; planner lets bots reach Reactor attackers at 4.6m!
            GameModeConfig.ResetToDefaults();
            Assert.AreEqual(3, GameModeConfig.AiPlayerCount);
            Assert.AreEqual(0, GameModeConfig.ScrapAiPlayerCount, "F-194: FERRALLA / SCRAP must default to 0 AI bots.");
            GameModeConfig.SelectExplicitMode(MatchMode.Scrap);
            Assert.AreEqual(0, GameModeConfig.EffectiveAiPlayerCount);
            GameModeConfig.CycleEffectiveAiPlayerCount(1);
            Assert.AreEqual(1, GameModeConfig.ScrapAiPlayerCount);
            Assert.AreEqual(3, GameModeConfig.AiPlayerCount, "Cycling SCRAP AI bots must NOT alter PvP AiPlayerCount.");

            Vector3 reactorAttackerGoal = ScrapAllyPlanner.ComputeGoal(new ScrapAllyGoalInput
            {
                SlotIndex = 1,
                CarPos = new Vector3(12f, 0f, 0f),
                CarVel = Vector3.zero,
                ArenaCenter = Vector3.zero,
                ArenaRadius = 35f,
                ReactorThreatEnemyPos = new Vector3(4.5f, 0f, 0f)
            });
            Assert.LessOrEqual(reactorAttackerGoal.magnitude, 4.7f, "F-194: AI teammate must reach Reactor attackers at 4.5m instead of stopping outside 6.5m.");

            // 4. F-198: Hot Potato Bomb roll weight is drastically reduced in Derby & Road Mode (~2.2% vs ~11%)
            int pvpWeight = GameModeConfig.GetHotPotatoBombRollWeight(isScrapMode: false);
            int scrapWeight = GameModeConfig.GetHotPotatoBombRollWeight(isScrapMode: true);
            Assert.LessOrEqual(pvpWeight, 20, "F-198: Hot Potato Bomb roll weight in Derby & Road Mode must be rare (<= 20 vs 100).");
            Assert.Greater(pvpWeight, 0, "Hot Potato Bomb must remain rollable as a rare wildcard.");
            Assert.Less(pvpWeight / (float)(8 * 100 + pvpWeight), 0.03f, "F-198: Hot Potato Bomb probability must be under 3% in Derby & Road Mode.");
            Assert.AreEqual(100, scrapWeight);
        }

        [Test]
        public void F187_M3_Endless_100Waves_StayWithinBudgetAndPool()
        {
            for (int w = 11; w <= 100; w++)
            {
                ScrapWaveSpec spec = ScrapWaveTable.GetWaveSpec(w, 20261228);
                if (w % 10 == 0)
                    Assert.AreEqual(ScrapObjective.Boss, spec.Objective, $"Endless wave {w} must be a Boss wave.");
                var schedule = ScrapWaveTable.BuildSpawnSchedule(w, 4, ScrapDifficulty.Endless, 20261228);
                Assert.Greater(schedule.Count, 5);
                Assert.LessOrEqual(schedule.Count, 120, $"Endless wave {w} schedule exploded ({schedule.Count}).");
            }
        }

        [Test]
        public void F187_M3_Boss_ChangesPhaseOnceEvenWithHugeHit_AndFrontArmorBlocks80Pct()
        {
            var boss = new ScrapBossState();
            boss.Begin(3600f);
            int phaseChanges = 0;
            boss.OnPhaseChanged += _ => phaseChanges++;

            // Front hit in Phase 1 takes 80% less damage (100 -> 20)!
            float frontDealt = boss.ApplyDamage(100f, Vector3.forward, Vector3.forward);
            Assert.AreEqual(20f, frontDealt, 0.01f, "Phase 1 front armor must block 80% damage.");

            // Rear hit deals full damage
            float rearDealt = boss.ApplyDamage(100f, Vector3.back, Vector3.forward);
            Assert.AreEqual(100f, rearDealt, 0.01f);

            // Massive 999,999 damage hit MUST clamp at Phase 2 (66%) and NEVER skip straight to Phase 3 or death!
            boss.ApplyDamage(999999f, Vector3.back, Vector3.forward);
            Assert.AreEqual(2, boss.Phase, "Single huge hit must only advance 1 phase (1 -> 2).");
            Assert.AreEqual(1, phaseChanges);
            Assert.IsTrue(boss.IsInvulnerable, "Phase transition must grant 2s invulnerability.");
            Assert.AreEqual(3600f * 0.66f, boss.Hp, 0.5f);
            Assert.AreEqual(0f, boss.ApplyDamage(500f, Vector3.back, Vector3.forward), 0.01f, "Invulnerable boss takes 0 dmg.");

            // Wait out 2s invulnerability, hit huge again -> clamps at Phase 3 (33%)
            boss.Tick(2.1f, Vector3.zero, Vector3.right * 10f);
            boss.ApplyDamage(999999f, Vector3.back, Vector3.forward);
            Assert.AreEqual(3, boss.Phase);
            Assert.AreEqual(2, phaseChanges);
            Assert.IsFalse(boss.IsDead);

            // Wait out 2s invulnerability, finish Phase 3 -> dead!
            boss.Tick(2.1f, Vector3.zero, Vector3.right * 10f);
            boss.ApplyDamage(999999f, Vector3.back, Vector3.forward);
            Assert.IsTrue(boss.IsDead);
        }

        // =========================================================================
        // MILESTONE 4 TESTS: ONLINE PROTOCOL, MTU, BACKWARD COMPAT & COMMAND SECURITY
        // =========================================================================

        [Test]
        public void F187_M4_ScrapPackets_RoundTrip_ExactSizes()
        {
            Assert.IsTrue(GameModeConfig.ScrapOnlineEnabled, "M4 must enable online SCRAP.");

            // 1. ScrapStatePacket (exact 80 bytes)
            var state = new ScrapStatePacket
            {
                Sequence = 42,
                Phase = ScrapPhase.Shop,
                Wave = 7,
                Objective = ScrapObjective.Territory,
                Difficulty = ScrapDifficulty.Expert,
                ObjectiveProgressA = 64,
                ObjectiveProgressB = 0b01_10_11,
                PhaseTimeTenths = 285,
                ReactorHp = 1420,
                ReactorMaxHp = 2000,
                Rage = 78,
                FrenzyTimeTenths = 0,
                RetriesRemaining = 1,
                VoteOptionsLeft = 5,
                MutatorBits = 0b0101_0011
            };
            state.Players[0] = new ScrapPlayerNetState { Hp = 120, MaxHp = 140, Scrap = 345, StateBits = 0b0001, ReviveProgressByte = 0, AutoRespawnTenths = 0, ReadyVoteBits = 1, PackedUpgrades = 0x12345678 };
            state.Players[1] = new ScrapPlayerNetState { Hp = 0, MaxHp = 100, Scrap = 220, StateBits = 0b0011, ReviveProgressByte = 128, AutoRespawnTenths = 95, ReadyVoteBits = 0, PackedUpgrades = 0x00001234 };
            byte[] stateBytes = state.Serialize();
            Assert.AreEqual(ScrapStatePacket.ExactByteSize, stateBytes.Length);
            Assert.IsTrue(ScrapStatePacket.TryDeserialize(stateBytes, out ScrapStatePacket stateOut));
            Assert.AreEqual(42u, stateOut.Sequence);
            Assert.AreEqual(ScrapPhase.Shop, stateOut.Phase);
            Assert.AreEqual(7, stateOut.Wave);
            Assert.AreEqual(ScrapObjective.Territory, stateOut.Objective);
            Assert.AreEqual(ScrapDifficulty.Expert, stateOut.Difficulty);
            Assert.AreEqual(1420, stateOut.ReactorHp);
            Assert.AreEqual(78, stateOut.Rage);
            Assert.AreEqual(0x12345678u, stateOut.Players[0].PackedUpgrades);
            Assert.AreEqual(95, stateOut.Players[1].AutoRespawnTenths);

            // 2. ScrapEventPacket (exact 13 bytes)
            var ev = new ScrapEventPacket { EventType = ScrapNetEventType.VoteOpened, ArgA = 2, ArgB = 5, Value = 7, Sequence = 19 };
            ev.SetPosition(new Vector3(12.34f, 1.50f, -8.75f));
            byte[] evBytes = ev.Serialize();
            Assert.AreEqual(ScrapEventPacket.ExactByteSize, evBytes.Length);
            Assert.IsTrue(ScrapEventPacket.TryDeserialize(evBytes, out ScrapEventPacket evOut));
            Assert.AreEqual(ScrapNetEventType.VoteOpened, evOut.EventType);
            Assert.AreEqual(2, evOut.ArgA);
            Assert.AreEqual(5, evOut.ArgB);
            Assert.AreEqual(7, evOut.Value);
            Assert.AreEqual(12.34f, evOut.GetPosition().x, 0.02f);

            // 3. ScrapCommandPacket (exact 6 bytes)
            var cmd = new ScrapCommandPacket { CommandType = ScrapCommandType.Buy, Argument = (byte)ScrapUpgrade.Destruction, Amount = 40, Sequence = 12 };
            byte[] cmdBytes = cmd.Serialize();
            Assert.AreEqual(ScrapCommandPacket.ExactByteSize, cmdBytes.Length);
            Assert.IsTrue(ScrapCommandPacket.TryDeserialize(cmdBytes, out ScrapCommandPacket cmdOut));
            Assert.AreEqual(ScrapCommandType.Buy, cmdOut.CommandType);
            Assert.AreEqual((byte)ScrapUpgrade.Destruction, cmdOut.Argument);
            Assert.AreEqual(12, cmdOut.Sequence);
        }

        [Test]
        public void F187_M4_EnemySnapshot_32Enemies_StaysUnder1200Bytes_AndRejectsMalformedPackets()
        {
            var snap = new ScrapEnemySnapshotPacket { Sequence = 99, HostTimeMs = 123456, Wave = 10, Count = 32 };
            for (int i = 0; i < 32; i++)
            {
                snap.Enemies[i] = new ScrapEnemyNetEntry
                {
                    PoolIndex = (byte)i,
                    Kind = (ScrapEnemyKind)(i % 15),
                    Generation = (byte)((i * 3) & 0x0F),
                    Flags = ScrapEnemyNetFlags.Shielded | ScrapEnemyNetFlags.Telegraphing,
                    Xcm = ScrapEnemyNetEntry.QuantizeCm(float.NaN), // NaN must sanitize to 0!
                    Ycm = ScrapEnemyNetEntry.QuantizeCm(1.25f),
                    Zcm = ScrapEnemyNetEntry.QuantizeCm(-14.5f),
                    YawByte = ScrapEnemyNetEntry.QuantizeYaw(float.PositiveInfinity),
                    HpFractionByte = 200,
                    VelXQuarter = ScrapEnemyNetEntry.QuantizeQuarterSpeed(12.5f),
                    VelZQuarter = ScrapEnemyNetEntry.QuantizeQuarterSpeed(-8.25f)
                };
            }
            byte[] bytes = snap.Serialize();
            Assert.AreEqual(426, bytes.Length, "32-enemy snapshot must be exact 10 + 13*32 = 426 bytes.");
            Assert.Less(bytes.Length, 1200, "Unreliable packet MUST stay strictly below 1200 bytes MTU.");
            Assert.IsTrue(ScrapEnemySnapshotPacket.TryDeserialize(bytes, out ScrapEnemySnapshotPacket parsed));
            Assert.AreEqual(32, parsed.Count);
            Assert.AreEqual(0, parsed.Enemies[0].Xcm, "NaN coordinate must sanitize cleanly to 0.");

            // Reject every possible truncation & oversized corruption across all 4 packet types
            for (int len = 0; len < ScrapStatePacket.ExactByteSize; len++)
                Assert.IsFalse(ScrapStatePacket.TryDeserialize(new byte[len], out _));
            Assert.IsFalse(ScrapStatePacket.TryDeserialize(new byte[ScrapStatePacket.ExactByteSize + 1], out _));

            for (int len = 0; len < ScrapEventPacket.ExactByteSize; len++)
                Assert.IsFalse(ScrapEventPacket.TryDeserialize(new byte[len], out _));
            Assert.IsFalse(ScrapEventPacket.TryDeserialize(new byte[ScrapEventPacket.ExactByteSize + 2], out _));

            for (int len = 0; len < ScrapCommandPacket.ExactByteSize; len++)
                Assert.IsFalse(ScrapCommandPacket.TryDeserialize(new byte[len], out _));
            Assert.IsFalse(ScrapCommandPacket.TryDeserialize(new byte[ScrapCommandPacket.ExactByteSize + 2], out _));

            Assert.IsFalse(ScrapEnemySnapshotPacket.TryDeserialize(new byte[9], out _));
            Assert.IsFalse(ScrapEnemySnapshotPacket.TryDeserialize(new byte[ScrapEnemySnapshotPacket.MaxByteSize + 10], out _));
        }

        [Test]
        public void F187_M4_LobbyState_ScrapDifficulty_IsBackwardCompatible_AndExistingPacketsUnchanged()
        {
            var lobby = new OnlineLobbyState
            {
                RoomName = "ScrapSquad",
                Mode = MatchMode.Scrap,
                ScrapDifficulty = ScrapDifficulty.Nightmare,
                AiPlayerCount = 2
            };
            byte[] fullBytes = lobby.Serialize();
            Assert.IsTrue(OnlineLobbyState.TryDeserialize(fullBytes, out OnlineLobbyState parsedFull));
            Assert.AreEqual(MatchMode.Scrap, parsedFull.Mode);
            Assert.AreEqual(ScrapDifficulty.Nightmare, parsedFull.ScrapDifficulty);

            // Strip final ScrapDifficulty byte to simulate legacy peer packet -> must still parse cleanly with Normal default!
            byte[] legacyBytes = new byte[fullBytes.Length - 1];
            System.Array.Copy(fullBytes, legacyBytes, legacyBytes.Length);
            Assert.IsTrue(OnlineLobbyState.TryDeserialize(legacyBytes, out OnlineLobbyState parsedLegacy));
            Assert.AreEqual(MatchMode.Scrap, parsedLegacy.Mode);
            Assert.AreEqual(ScrapDifficulty.Normal, parsedLegacy.ScrapDifficulty);

            // Confirm OnlineInputPacket stays exact unchanged byte size & packs Drift bit 4!
            var inp = new OnlineInputPacket { SlotIndex = 1, ButtonsMask = OnlineInputPacket.PackButtons(true, false, false, false, true), ShootDir = 0, Sequence = 7 };
            byte[] inpBytes = inp.Serialize();
            Assert.IsTrue(OnlineInputPacket.TryDeserialize(inpBytes, out OnlineInputPacket inpOut));
            Assert.IsTrue(inpOut.Forward);
            Assert.IsTrue(inpOut.Drift);
        }

        [Test]
        public void F187_M4_Commands_CannotSpendForOthers_OrTwice()
        {
            var validator = new ScrapCommandValidator();
            var c0 = new ScrapCommandPacket { CommandType = ScrapCommandType.Buy, Argument = 0, Sequence = 0 };
            var c1 = new ScrapCommandPacket { CommandType = ScrapCommandType.Buy, Argument = 0, Sequence = 1 };
            var c2 = new ScrapCommandPacket { CommandType = ScrapCommandType.Buy, Argument = 0, Sequence = 2 };

            Assert.IsFalse(validator.TryAcceptCommand(1, c0), "Sequence 0 must be rejected.");
            Assert.IsTrue(validator.TryAcceptCommand(1, c1), "First valid sequence must pass.");
            Assert.IsFalse(validator.TryAcceptCommand(1, c1), "Duplicate sequence must be rejected (cannot double-spend!).");
            Assert.IsTrue(validator.TryAcceptCommand(1, c2), "Next sequence must pass.");
            Assert.IsFalse(validator.TryAcceptCommand(1, c1), "Out-of-order replay sequence must be rejected.");
            Assert.IsFalse(validator.TryAcceptCommand(-1, c2), "Invalid sender slot must be rejected.");
            Assert.IsFalse(validator.TryAcceptCommand(4, c2), "Out-of-bounds sender slot must be rejected.");
        }

        [Test]
        public void F200_WaveClearRevivesDownedAtHalfHp_ShopHealRestoresFullHp_AndOnlineCommandRoundTrips()
        {
            // 1. P0 dies mid-Wave 1 while P1 stays alive and finishes Wave 1 -> P0 revives at 50% HP & stays 50% in Wave 2 if unhealed!
            var engine = new ScrapMatchEngine();
            engine.Begin(ScrapDifficulty.Normal, new[] { true, true, false, false }, 20261228);
            Vector3[] pos = { new Vector3(10f, 0f, 0f), new Vector3(-10f, 0f, 0f), Vector3.zero, Vector3.zero };
            engine.Tick(ScrapMatchEngine.IntroDurationSec + 0.1f, pos);

            int revivedSlot = -1, helperSlot = -99;
            engine.OnPlayerRevived += (r, h) => { revivedSlot = r; helperSlot = h; };

            // Advance Wave 1 until all spawns are out, leaving 1 enemy alive, THEN down P0 while P1 kills the final enemy!
            for (int t = 0; t < 80; t++)
            {
                engine.Tick(1.0f, pos);
                while (engine.AliveEnemiesCount > (engine.PendingSpawnsCount == 0 ? 1 : 0))
                    engine.NotifyEnemyKilled(ScrapEnemyKind.Rookie, 1);
                if (engine.PendingSpawnsCount == 0 && engine.AliveEnemiesCount == 1) break;
            }
            Assert.IsTrue(engine.DamagePlayer(0, 200f, 1));
            Assert.IsTrue(engine.GetPlayerState(0).IsDowned);

            // P1 kills the final enemy while P0 is still downed -> Wave 1 clears!
            engine.NotifyEnemyKilled(ScrapEnemyKind.Rookie, 1);
            engine.Tick(0.1f, pos);
            Assert.AreEqual(ScrapPhase.WaveCleared, engine.Phase);
            Assert.AreEqual(0, revivedSlot, "F-200/F-201: Downed P0 must fire OnPlayerRevived immediately on wave clear.");
            Assert.AreEqual(ScrapMatchEngine.WaveClearReviveHelperSlot, helperSlot);
            Assert.IsFalse(engine.GetPlayerState(0).IsDowned);
            Assert.AreEqual(50f, engine.GetPlayerState(0).Hp, 0.1f, "F-200: Wave-clear revived teammate must respawn at 50% HP.");

            // Enter Shop -> P0 stays at 50% HP; if P0 does NOT buy Heal Car, Wave 2 starts at 50% HP!
            engine.Tick(ScrapMatchEngine.WaveClearedDurationSec + 0.1f, pos);
            Assert.AreEqual(ScrapPhase.Shop, engine.Phase);
            Assert.AreEqual(50f, engine.GetPlayerState(0).Hp, 0.1f);
            engine.SetReady(0, true);
            engine.SetReady(1, true);
            engine.Tick(0.1f, pos);
            Assert.AreEqual(ScrapPhase.Intro, engine.Phase);
            Assert.AreEqual(2, engine.Wave);
            Assert.AreEqual(50f, engine.GetPlayerState(0).Hp, 0.1f, "F-200: Unhealed revived player must start next wave at 50% HP.");

            // 2. Now advance Wave 2 to final enemy, down P0, P1 finishes Wave 2 -> Vote -> Shop -> P0 buys Car Heal (15 Scrap -> 100% HP)!
            engine.Tick(ScrapMatchEngine.IntroDurationSec + 0.1f, pos);
            Assert.AreEqual(ScrapPhase.Combat, engine.Phase);
            for (int t = 0; t < 120; t++)
            {
                engine.Tick(1.0f, pos);
                while (engine.AliveEnemiesCount > (engine.PendingSpawnsCount == 0 ? 1 : 0))
                    engine.NotifyEnemyKilled(ScrapEnemyKind.Rookie, 1);
                if (engine.PendingSpawnsCount == 0 && engine.AliveEnemiesCount == 1) break;
            }
            Assert.IsTrue(engine.DamagePlayer(0, 200f, 2));
            Assert.IsTrue(engine.GetPlayerState(0).IsDowned);
            engine.NotifyEnemyKilled(ScrapEnemyKind.Rookie, 1);
            engine.Tick(0.1f, pos);
            Assert.AreEqual(ScrapPhase.WaveCleared, engine.Phase);
            Assert.AreEqual(50f, engine.GetPlayerState(0).Hp, 0.1f);
            engine.Tick(ScrapMatchEngine.WaveClearedDurationSec + 0.1f, pos);
            if (engine.Phase == ScrapPhase.Vote)
                engine.FinalizeVoteAndOpenShop();
            Assert.AreEqual(ScrapPhase.Shop, engine.Phase);

            engine.CollectScrap(30);
            int scrapBefore = engine.GetPlayerState(0).Scrap;
            Assert.IsTrue(engine.TryHealPlayer(0), "F-200: Damaged player with >= 15 Scrap must be able to buy Car Heal in Shop.");
            Assert.AreEqual(scrapBefore - ScrapUpgradeLedger.CarHealCost, engine.GetPlayerState(0).Scrap);
            Assert.AreEqual(100f, engine.GetPlayerState(0).Hp, 0.1f, "F-200: Buying Car Heal at 50% HP must restore straight to 100% HP.");
            Assert.IsFalse(engine.TryHealPlayer(0), "F-200: Car Heal must refuse when already at full HP.");

            engine.SetReady(0, true);
            engine.SetReady(1, true);
            engine.Tick(0.1f, pos);
            Assert.AreEqual(3, engine.Wave);
            Assert.AreEqual(100f, engine.GetPlayerState(0).Hp, 0.1f, "F-200: Healed player must enter Wave 3 at full 100% HP.");

            // 3. Online ScrapCommandType.HealCar round-trips cleanly in exact 6-byte packet!
            var healCmd = new ScrapCommandPacket { CommandType = ScrapCommandType.HealCar, Argument = 0, Amount = 0, Sequence = 5 };
            byte[] bytes = healCmd.Serialize();
            Assert.AreEqual(ScrapCommandPacket.ExactByteSize, bytes.Length);
            Assert.IsTrue(ScrapCommandPacket.TryDeserialize(bytes, out ScrapCommandPacket parsed));
            Assert.AreEqual(ScrapCommandType.HealCar, parsed.CommandType);
            Assert.AreEqual(5, parsed.Sequence);

            // 4. F-206: Stock life icons must be hidden in SCRAP (co-op) & Crown Rush, and shown in Deathmatch & Race Mode!
            GameModeConfig.SelectExplicitMode(MatchMode.Scrap);
            Assert.IsTrue(GameModeConfig.ShouldHidePlayerLivesHud, "F-206: SCRAP co-op must hide stock lives HUD.");
            GameModeConfig.SelectExplicitMode(MatchMode.CrownRush);
            Assert.IsTrue(GameModeConfig.ShouldHidePlayerLivesHud, "F-206: Crown Rush must hide stock lives HUD.");
            GameModeConfig.SelectExplicitMode(MatchMode.Deathmatch);
            Assert.IsFalse(GameModeConfig.ShouldHidePlayerLivesHud, "F-206: Deathmatch must keep stock lives HUD.");
            GameModeConfig.SelectExplicitMode(MatchMode.RaceMode);
            Assert.IsFalse(GameModeConfig.ShouldHidePlayerLivesHud, "F-206: Race Mode must keep stock lives HUD.");

            // 5. F-208: Endless mode formats wave total as infinity symbol instead of repeating wave/wave!
            Assert.AreEqual("WAVE 3 / \u221E", ScrapCatalog.FormatWaveLabel("WAVE {0} / {1}", 3, 0));
            Assert.AreEqual("ONADA 3 / \u221E", ScrapCatalog.FormatWaveLabel("ONADA {0} / {1}", 3, 0));
            Assert.AreEqual("WAVE 3 / 10", ScrapCatalog.FormatWaveLabel("WAVE {0} / {1}", 3, 10));
            Assert.AreEqual("ONADA 1 / 10", ScrapCatalog.FormatWaveLabel("ONADA {0} / {1}", 1, 10));

            // 6. F-211 + F-212: Curated 3-wave Campaign Finale (retains 3 retries per Xavi) & exact WavesSurvived math
            Assert.AreEqual(ScrapObjective.Elimination, ScrapWaveTable.GetWaveSpec(1, 1, campaignFinale: true).Objective);
            Assert.IsTrue(System.Array.Exists(ScrapWaveTable.GetWaveSpec(2, 1, campaignFinale: true).Groups, g => g.Kind == ScrapEnemyKind.Titan));
            Assert.AreEqual(ScrapObjective.Boss, ScrapWaveTable.GetWaveSpec(3, 1, campaignFinale: true).Objective);
            Assert.AreEqual(0, ScrapCatalog.ComputeWavesSurvived(victory: false, waveReached: 1));
            Assert.AreEqual(2, ScrapCatalog.ComputeWavesSurvived(victory: false, waveReached: 3));
            Assert.AreEqual(10, ScrapCatalog.ComputeWavesSurvived(victory: true, waveReached: 10));

            // 7. F-213 / F-217 / F-218: Balanced Regeneration (1%/s after 4.5s, never canceled by attacking),
            //    balanced Lifesteal (3%/6%/9%), fair Wave 1 warm-up ramp -> tough Wave 3+ Normal difficulty, and exact 30-bit 11-upgrade packing!
            Assert.GreaterOrEqual(ScrapCatalog.GetDifficulty(ScrapDifficulty.Normal).EnemyHpMult, 1.45f, "F-217: Normal HP scale must be tougher.");
            Assert.GreaterOrEqual(ScrapCatalog.GetDifficulty(ScrapDifficulty.Normal).EnemyDamageMult, 1.65f, "F-217: Normal damage scale must be tougher.");
            Assert.GreaterOrEqual(ScrapCatalog.GetEnemySpeedScale(3, ScrapDifficulty.Normal), 1.08f, "F-217: Wave 3+ Normal enemy speed must keep pressure.");
            Assert.Less(ScrapCatalog.GetEnemySpeedScale(1, ScrapDifficulty.Normal), ScrapCatalog.GetEnemySpeedScale(3, ScrapDifficulty.Normal), "F-218: Wave 1 speed must ease in cleanly.");
            Assert.Greater(ScrapCatalog.GetEnemySpeedScale(3, ScrapDifficulty.Hard), ScrapCatalog.GetEnemySpeedScale(3, ScrapDifficulty.Normal));
            Assert.GreaterOrEqual(ScrapUpgradeLedger.GetDef(ScrapUpgrade.Regeneration).BaseCost, 65, "F-217: Regeneration must be a meaningful investment.");

            // F-218: Wave 1 must stay fair for zero-upgrade 100 HP players (no Rammer/Kamikaze swaps, <=18 dmg Hunter hit, faster player ram stays safe!)
            var w1NormalSchedule = ScrapWaveTable.BuildSpawnSchedule(1, 2, ScrapDifficulty.Normal, 20261229);
            Assert.IsFalse(w1NormalSchedule.Exists(s => s.Kind == ScrapEnemyKind.Rammer || s.Kind == ScrapEnemyKind.Kamikaze),
                "F-218: Wave 1 must NEVER swap Rookies into one-shot Rammers or Kamikazes.");
            Assert.LessOrEqual(ScrapCatalog.ComputeScaledEnemyDamage(18f, 1, ScrapDifficulty.Normal), 18f,
                "F-218: Wave 1 Normal Hunter damage must stay forgiving (<=18 HP).");
            Assert.Greater(ScrapCatalog.ComputeScaledEnemyDamage(18f, 3, ScrapDifficulty.Normal), 32f,
                "F-217/F-218: Wave 3+ Normal damage must ramp up to full F-217 challenge.");
            ScrapImpact fasterRam = ScrapCombatMath.ResolvePlayerEnemyCollision(
                Vector3.zero, new Vector3(14f, 0f, 0f),
                new Vector3(3f, 0f, 0f), new Vector3(-9f, 0f, 0f),
                ScrapCatalog.GetEnemy(ScrapEnemyKind.Hunter), 1, ScrapDifficulty.Normal, playerDashing: false);
            Assert.AreEqual(0f, fasterRam.DamageToPlayer, 0.001f, "F-218: Winning a ram with higher closing speed must be safe!");

            // F-226: Aggressive Boss ram must be safe + peel away cleanly, and even slow Boss bump must cap <= 30 HP (never 1-shot!)
            ScrapImpact bossRam = ScrapCombatMath.ResolvePlayerEnemyCollision(
                Vector3.zero, new Vector3(13f, 0f, 0f),
                new Vector3(4f, 0f, 0f), new Vector3(-7.2f, 0f, 0f),
                ScrapCatalog.GetEnemy(ScrapEnemyKind.Boss), 10, ScrapDifficulty.Normal, playerDashing: false);
            Assert.AreEqual(0f, bossRam.DamageToPlayer, 0.001f, "F-226: Actively ramming The Shredder Boss must deal 0 self-damage!");
            Assert.Greater(bossRam.DamageToEnemy, 40f, "F-226: Actively ramming Boss must still deal strong damage.");
            Assert.Less(bossRam.PlayerImpulse.x, -6f, "F-226: Boss ram must bounce player cleanly away.");
            Assert.AreEqual(0f, bossRam.PlayerStun, 0.001f, "F-226: Boss peel-away bounce must NOT stun player.");

            ScrapImpact slowBossBump = ScrapCombatMath.ResolvePlayerEnemyCollision(
                Vector3.zero, Vector3.zero,
                new Vector3(4f, 0f, 0f), new Vector3(-8f, 0f, 0f),
                ScrapCatalog.GetEnemy(ScrapEnemyKind.Boss), 10, ScrapDifficulty.Nightmare, playerDashing: false);
            Assert.LessOrEqual(slowBossBump.DamageToPlayer, ScrapCombatMath.MaxBossContactDamagePerHit + 0.01f,
                "F-226/F-231: Single Boss contact bump must never 1-shot player (capped <= 20 HP).");

            // F-231: Moderate deliberate Boss ram (6.5 m/s) must ALSO be safe, Boss scaled HP must be fair (< 4500 Normal W10),
            // and Boss/Titan stomp telegraphs must give >= 1.4s dodge window!
            ScrapImpact midBossRam = ScrapCombatMath.ResolvePlayerEnemyCollision(
                Vector3.zero, new Vector3(6.5f, 0f, 0f),
                new Vector3(4f, 0f, 0f), new Vector3(-6.2f, 0f, 0f),
                ScrapCatalog.GetEnemy(ScrapEnemyKind.Boss), 10, ScrapDifficulty.Normal, playerDashing: false);
            Assert.AreEqual(0f, midBossRam.DamageToPlayer, 0.001f, "F-231: Deliberately ramming Boss at 6.5 m/s must deal 0 self-damage!");
            float normalW10BossHp = ScrapCatalog.ComputeScaledEnemyHp(ScrapEnemyKind.Boss, 10, 2, ScrapDifficulty.Normal);
            Assert.Less(normalW10BossHp, 4500f, $"F-231: Normal W10 Boss HP must be fair/killable (got {normalW10BossHp}).");
            Assert.GreaterOrEqual(ScrapBossState.Phase2StompTelegraphSec, 1.4f, "F-231: Boss stomp telegraph must be dodgeable!");
            Assert.GreaterOrEqual(ScrapTitanBrain.StompWarningSec, 1.4f, "F-231: Titan stomp warning must be dodgeable!");

            var eng = new ScrapMatchEngine();
            eng.Begin(ScrapDifficulty.Normal, new[] { true, true, false, false }, 20261228);
            eng.Tick(ScrapMatchEngine.IntroDurationSec + 0.1f, pos);
            for (int t = 0; t < 80; t++)
            {
                eng.Tick(1f, pos);
                while (eng.AliveEnemiesCount > 0) eng.NotifyEnemyKilled(ScrapEnemyKind.Rookie, 0);
                if (eng.Phase == ScrapPhase.WaveCleared) break;
            }
            eng.Tick(ScrapMatchEngine.WaveClearedDurationSec + 0.1f, pos);
            Assert.AreEqual(ScrapPhase.Shop, eng.Phase);
            eng.CollectScrap(2000);
            Assert.IsTrue(eng.TryBuyUpgrade(0, ScrapUpgrade.Regeneration));
            Assert.IsTrue(eng.TryBuyUpgrade(0, ScrapUpgrade.Lifesteal));
            Assert.IsTrue(eng.TryBuyUpgrade(0, ScrapUpgrade.Lifesteal));
            Assert.AreEqual(0.01f, eng.GetPlayerEffectiveStats(0).RegenPctPerSec, 0.0001f);
            Assert.AreEqual(0.06f, eng.GetPlayerEffectiveStats(0).LifestealPct, 0.0001f);

            uint packed11 = eng.Upgrades.PackLevelsForNetwork(0);
            var copy11 = new ScrapUpgradeLedger();
            copy11.UnpackLevelsFromNetwork(0, packed11);
            Assert.AreEqual(1, copy11.GetLevel(0, ScrapUpgrade.Regeneration));
            Assert.AreEqual(2, copy11.GetLevel(0, ScrapUpgrade.Lifesteal));

            eng.SetReady(0, true);
            eng.SetReady(1, true);
            eng.Tick(0.1f, pos);
            eng.Tick(ScrapMatchEngine.IntroDurationSec + 0.1f, pos);
            Assert.AreEqual(ScrapPhase.Combat, eng.Phase);

            // Take 50 damage -> Lifesteal L2 steals 6% (+6 HP on 100 dmg), and Regen waits 4.5s without being canceled by attacking!
            eng.DamagePlayer(0, 50f, 1);
            Assert.AreEqual(50f, eng.GetPlayerState(0).Hp, 0.1f);
            float healedEventAmt = 0f;
            eng.OnPlayerHealed += (s, a) => { if (s == 0) healedEventAmt += a; };
            float stolen = eng.NotifyPlayerDealtDamage(0, 100f); // 6% of 100 = +6 HP!
            Assert.AreEqual(6f, stolen, 0.1f, "F-217: Balanced Lifesteal L2 must steal 6% of damage dealt.");
            Assert.AreEqual(6f, healedEventAmt, 0.1f);
            Assert.AreEqual(56f, eng.GetPlayerState(0).Hp, 0.1f);

            // At 3.0s (below 4.5s delay), Regen has NOT started yet!
            eng.Tick(3.0f, pos);
            Assert.AreEqual(56f, eng.GetPlayerState(0).Hp, 0.05f, "F-217: Regeneration must wait full 4.5s without taking damage.");
            // Attack midway + tick 2.5s more (total 5.5s -> 1.0s of active 1%/s regen = +1.0 HP)!
            eng.NotifyPlayerDealtDamage(0, 0f);
            eng.Tick(2.5f, pos);
            Assert.AreEqual(57.0f, eng.GetPlayerState(0).Hp, 0.15f, "F-213/F-217: Dealing damage must NOT cancel balanced 1%/s Regeneration.");
        }
    }
}
