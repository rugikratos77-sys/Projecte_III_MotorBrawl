using System.IO;
using MotorBrawl.Core;
using NUnit.Framework;
using UnityEngine;

namespace MotorBrawl.Tests.EditMode
{
    public class CrownRushEditModeTests
    {
        [Test]
        public void CrownRush_PickupHoldStealCooldown_AndTargetWin()
        {
            var engine = new CrownRushEngine();
            engine.Initialize(playerCount: 4, targetScore: 50, matchDuration: 90f, stealCooldown: 0.85f);

            Assert.IsTrue(engine.IsCrownLoose);
            Assert.IsTrue(engine.PickupLooseCrown(0));
            Assert.AreEqual(0, engine.CrownHolderId);
            Assert.IsFalse(engine.PickupLooseCrown(1), "Cannot pick up an already held Crown.");

            // Immediate collision during steal cooldown must NOT steal
            Assert.IsFalse(engine.TryStealOnCollision(0, 1));
            Assert.AreEqual(0, engine.CrownHolderId);

            // Advance 2.0s: P0 earns 8 pts (4 pts/sec) and cooldown expires
            engine.Tick(2.0f);
            Assert.AreEqual(8, engine.GetScore(0));

            // P1 rams P0 -> steals Crown + earns +8 steal bonus!
            int stolenBonus = 0;
            engine.OnCrownStolen += (fromId, toId, bonus) => stolenBonus = bonus;
            Assert.IsTrue(engine.TryStealOnCollision(0, 1));
            Assert.AreEqual(1, engine.CrownHolderId);
            Assert.AreEqual(8, stolenBonus);
            Assert.AreEqual(8, engine.GetScore(1));
            Assert.AreEqual(1, engine.GetSteals(1));

            // F-228: Immediate ping-pong back to P0 is blocked during cooldown, while a 3rd player (P2) can steal cleanly after 0.20s!
            engine.Tick(0.20f);
            Assert.IsFalse(engine.TryStealOnCollision(1, 0), "F-228: Previous holder must wait for anti-ping-pong cooldown.");
            Assert.IsTrue(engine.TryStealOnCollision(1, 2), "F-228: A third challenger colliding after 0.20s must steal cleanly!");
            Assert.AreEqual(2, engine.CrownHolderId);
            engine.Tick(1.0f);
            Assert.IsTrue(engine.TryStealOnCollision(2, 1));
            Assert.AreEqual(1, engine.CrownHolderId);

            // P1 holds for 11 seconds -> +44 pts -> >= 50 -> P1 wins!
            int winner = -1;
            engine.OnWinnerDetermined += (w, _) => winner = w;
            engine.Tick(11.0f);
            Assert.IsTrue(engine.MatchFinished);
            Assert.AreEqual(1, winner);
            Assert.AreEqual(1, engine.WinnerId);
        }

        [Test]
        public void CrownRush_FallDropsCrown_AndAwardsKoBountyToRecentAttacker()
        {
            var engine = new CrownRushEngine();
            engine.Initialize(playerCount: 4, targetScore: 100, matchDuration: 90f);

            engine.PickupLooseCrown(0);
            engine.Tick(1.0f);
            engine.RecordAttack(attackerId: 2, victimId: 0);
            engine.Tick(1.5f); // Still within 4.0s attacker window

            bool dropped = engine.HandleFallOrKO(0);
            Assert.IsTrue(dropped, "Falling while holding the Crown must drop it.");
            Assert.IsTrue(engine.IsCrownLoose);
            Assert.AreEqual(12, engine.GetScore(2), "Recent attacker must earn +12 KO bounty.");
            Assert.AreEqual(1, engine.GetKoBounties(2));

            // Expired attack window (> 4s) awards no bounty
            engine.RecordAttack(attackerId: 3, victimId: 1);
            engine.Tick(4.5f);
            engine.HandleFallOrKO(1);
            Assert.AreEqual(0, engine.GetScore(3));
        }

        [Test]
        public void CrownRush_FinalSprintDoublesPoints_AndTieTriggersSuddenDeathOvertime()
        {
            var engine = new CrownRushEngine();
            engine.Initialize(playerCount: 3, targetScore: 250, matchDuration: 40f, stealCooldown: 0.5f);

            bool finalSprintFired = false;
            bool overtimeFired = false;
            engine.OnFinalSprintStarted += () => finalSprintFired = true;
            engine.OnOvertimeStarted += () => overtimeFired = true;

            // Tick 11s -> 29s left -> Final 30s 2X Sprint activates!
            engine.Tick(11f);
            Assert.IsTrue(finalSprintFired);
            Assert.IsTrue(engine.IsFinalSprint);
            Assert.AreEqual(2, engine.PointMultiplier);

            // During 2X Sprint, holding Crown earns 8 pts/sec and steals earn +16!
            engine.PickupLooseCrown(0);
            engine.Tick(2.0f);
            Assert.AreEqual(16, engine.GetScore(0));

            Assert.IsTrue(engine.TryStealOnCollision(0, 1));
            Assert.AreEqual(16, engine.GetScore(1), "Steal during Final 30s 2X Sprint must award +16 pts.");

            // P1 falls right after colliding with P0 -> drops Crown & P0 earns doubled +24 KO bounty (P0=40)
            Assert.IsTrue(engine.HandleFallOrKO(1));
            Assert.AreEqual(40, engine.GetScore(0), "KO bounty during Final 30s 2X Sprint must award +24 pts.");
            Assert.IsTrue(engine.IsCrownLoose);

            // P1 picks up loose Crown and holds 3.0s (+24 -> P1=40), then falls unassisted -> tied 40-40 with Crown loose!
            Assert.IsTrue(engine.PickupLooseCrown(1));
            engine.Tick(3.0f);
            Assert.AreEqual(40, engine.GetScore(1));
            Assert.IsTrue(engine.HandleFallOrKO(1));
            Assert.AreEqual(40, engine.GetScore(0));
            Assert.AreEqual(40, engine.GetScore(1));

            // Advance past remaining clock (24s left) -> enters Sudden Death Overtime!
            engine.Tick(25.0f);
            Assert.IsTrue(overtimeFired);
            Assert.IsTrue(engine.IsOvertime);
            Assert.IsFalse(engine.MatchFinished, "Tied match must enter Sudden Death Overtime instead of finishing.");

            // Next player to pick up & score breaks tie immediately!
            engine.PickupLooseCrown(0);
            engine.Tick(0.25f); // +2 pts in 2X OT -> 42 vs 40
            Assert.IsTrue(engine.MatchFinished);
            Assert.AreEqual(0, engine.WinnerId);
        }

        [Test]
        public void CompetitiveRankStore_AwardsRpStreaksPromotions_AndPersistsToJson()
        {
            string tempPath = Path.Combine(Path.GetTempPath(), $"mb_comp_test_{System.Guid.NewGuid():N}.json");
            try
            {
                var store = new CompetitiveRankStore(tempPath);
                store.Load();
                Assert.AreEqual(1000, store.Data.rating);
                Assert.AreEqual(CompetitiveRankTier.Bronze, store.CurrentTier);

                // Win 3 matches in a row -> escalating streak bonus + promotion to Silver (>= 1100 RP)!
                var r1 = store.RecordCrownRushResult(placement0To3: 0, score: 100, steals: 3, koBounties: 1);
                Assert.AreEqual(36, r1.RatingDelta); // 32 base + 4 hustle
                Assert.AreEqual(1, r1.WinStreak);
                Assert.IsFalse(r1.Promoted);

                var r2 = store.RecordCrownRushResult(placement0To3: 0, score: 104, steals: 2, koBounties: 0);
                Assert.AreEqual(39, r2.RatingDelta); // 32 + 5 streak + 2 hustle
                Assert.AreEqual(2, r2.WinStreak);

                var r3 = store.RecordCrownRushResult(placement0To3: 0, score: 112, steals: 2, koBounties: 1);
                Assert.AreEqual(45, r3.RatingDelta); // 32 + 10 streak + 3 hustle
                Assert.AreEqual(3, r3.WinStreak);
                Assert.IsTrue(r3.Promoted, "Crossing 1100 RP must promote from Bronze to Silver.");
                Assert.AreEqual(CompetitiveRankTier.Silver, r3.NewTier);
                Assert.AreEqual(1120, store.Data.rating);

                // 4th place drops RP and resets streak
                var r4 = store.RecordCrownRushResult(placement0To3: 3, score: 20, steals: 0, koBounties: 0);
                Assert.AreEqual(-14, r4.RatingDelta);
                Assert.AreEqual(0, r4.WinStreak);
                Assert.AreEqual(1106, store.Data.rating);

                // Reload from JSON disk file and verify full persistence
                var reloaded = new CompetitiveRankStore(tempPath);
                reloaded.Load();
                Assert.AreEqual(1106, reloaded.Data.rating);
                Assert.AreEqual(1120, reloaded.Data.peakRating);
                Assert.AreEqual(3, reloaded.Data.bestWinStreak);
                Assert.AreEqual(4, reloaded.Data.crownRushMatches);
                Assert.AreEqual(3, reloaded.Data.crownRushWins);
                Assert.AreEqual(112, reloaded.Data.bestScore);
            }
            finally
            {
                if (File.Exists(tempPath)) File.Delete(tempPath);
            }
        }

        [Test]
        public void GameModeConfig_CyclesActiveModes_AndCrownTargetScores()
        {
            GameModeConfig.ResetToDefaults();
            Assert.AreEqual(MatchMode.Deathmatch, GameModeConfig.CurrentMode);

            // F-045: Active modes cycle cleanly Deathmatch -> Crown Rush -> Race Mode -> Deathmatch!
            GameModeConfig.CycleMatchMode(1);
            Assert.AreEqual(MatchMode.CrownRush, GameModeConfig.CurrentMode);
            Assert.IsTrue(GameModeConfig.IsCrownRush);

            GameModeConfig.CycleMatchMode(1);
            Assert.AreEqual(MatchMode.RaceMode, GameModeConfig.CurrentMode);
            Assert.IsTrue(GameModeConfig.IsRaceMode);

            GameModeConfig.CycleMatchMode(1);
            Assert.AreEqual(MatchMode.Deathmatch, GameModeConfig.CurrentMode);

            // Reverse cycling
            GameModeConfig.CycleMatchMode(-1);
            Assert.AreEqual(MatchMode.RaceMode, GameModeConfig.CurrentMode);
            GameModeConfig.CycleMatchMode(-1);
            Assert.AreEqual(MatchMode.CrownRush, GameModeConfig.CurrentMode);

            // Target score cycling (updated by Xavi): 150 -> 200 -> 300 -> 400 -> 150, default match duration 150s (2:30)
            Assert.AreEqual(150, GameModeConfig.CrownRushTargetScore);
            Assert.AreEqual(150f, GameModeConfig.CrownRushMatchDuration, 0.01f);
            GameModeConfig.CycleCrownRushTargetScore();
            Assert.AreEqual(200, GameModeConfig.CrownRushTargetScore);
            GameModeConfig.CycleCrownRushTargetScore();
            Assert.AreEqual(300, GameModeConfig.CrownRushTargetScore);
            GameModeConfig.CycleCrownRushTargetScore();
            Assert.AreEqual(400, GameModeConfig.CrownRushTargetScore);
            GameModeConfig.CycleCrownRushTargetScore();
            Assert.AreEqual(150, GameModeConfig.CrownRushTargetScore);

            GameModeConfig.ResetToDefaults();
        }
    }
}
