using System;
using System.IO;
using MotorBrawl.Core;
using NUnit.Framework;

namespace MotorBrawl.Tests.EditMode
{
    public class CosmeticHatsEditModeTests
    {
        private string _tempSavePath;

        [SetUp]
        public void SetUp()
        {
            _tempSavePath = Path.Combine(Path.GetTempPath(), $"motorbrawl_cosmetics_test_{Guid.NewGuid():N}.json");
        }

        [TearDown]
        public void TearDown()
        {
            if (!string.IsNullOrEmpty(_tempSavePath) && File.Exists(_tempSavePath))
                File.Delete(_tempSavePath);
        }

        [Test]
        public void HatUnlockThresholds_MatchesWinsAndEliminationsUnlockCorrectHats()
        {
            var store = new CosmeticProgressStore(_tempSavePath);

            // Defaults: None + TrafficCone unlocked; all earned hats locked
            Assert.IsTrue(store.IsUnlocked(HatId.None));
            Assert.IsTrue(store.IsUnlocked(HatId.TrafficCone));
            Assert.IsFalse(store.IsUnlocked(HatId.TopHat));
            Assert.IsFalse(store.IsUnlocked(HatId.VikingHelmet));
            Assert.IsFalse(store.IsUnlocked(HatId.PropellerCap));
            Assert.IsFalse(store.IsUnlocked(HatId.RoyalCrown));
            Assert.IsFalse(store.IsUnlocked(HatId.ChampionHalo));

            // Locked hat cannot be equipped
            Assert.IsFalse(store.SetEquippedHat(0, HatId.RoyalCrown));
            Assert.AreEqual(HatId.None, store.GetEquippedHat(0));

            // 1 match played without win -> unlocks TopHat (1 match)
            var u1 = store.RecordMatchResult(playerWon: false, eliminationsEarned: 1);
            Assert.Contains(HatId.TopHat, u1);
            Assert.IsTrue(store.IsUnlocked(HatId.TopHat));
            Assert.IsFalse(store.IsUnlocked(HatId.RoyalCrown));
            Assert.IsFalse(store.IsUnlocked(HatId.VikingHelmet));

            // 2 more eliminations (total 3) -> unlocks VikingHelmet
            var u2 = store.RecordEliminations(2);
            Assert.Contains(HatId.VikingHelmet, u2);
            Assert.IsTrue(store.IsUnlocked(HatId.VikingHelmet));

            // 1 win (match 2) -> unlocks RoyalCrown
            var u3 = store.RecordMatchResult(playerWon: true, eliminationsEarned: 0);
            Assert.Contains(HatId.RoyalCrown, u3);
            Assert.IsTrue(store.IsUnlocked(HatId.RoyalCrown));
            Assert.IsFalse(store.IsUnlocked(HatId.PropellerCap));

            // Match 3 with win -> unlocks PropellerCap (3 matches)
            var u4 = store.RecordMatchResult(playerWon: true, eliminationsEarned: 0);
            Assert.Contains(HatId.PropellerCap, u4);
            Assert.IsFalse(store.IsUnlocked(HatId.ChampionHalo));

            // 3rd win -> unlocks ChampionHalo (3 wins)
            var u5 = store.RecordMatchResult(playerWon: true, eliminationsEarned: 0);
            Assert.Contains(HatId.ChampionHalo, u5);
            Assert.IsTrue(store.IsUnlocked(HatId.ChampionHalo));
        }

        [Test]
        public void CosmeticProgress_PersistsToJsonAndReloadsCleanly()
        {
            var store = new CosmeticProgressStore(_tempSavePath);
            store.RecordMatchResult(playerWon: true, eliminationsEarned: 3);
            Assert.IsTrue(store.SetEquippedHat(0, HatId.RoyalCrown));
            Assert.IsTrue(store.SetEquippedHat(1, HatId.VikingHelmet));

            Assert.IsTrue(File.Exists(_tempSavePath), "Progress JSON file should be created on disk.");

            // Reload from disk in a fresh store instance
            var reloaded = new CosmeticProgressStore(_tempSavePath);
            reloaded.Load();

            Assert.AreEqual(1, reloaded.Data.matchesPlayed);
            Assert.AreEqual(1, reloaded.Data.wins);
            Assert.AreEqual(3, reloaded.Data.eliminations);
            Assert.IsTrue(reloaded.IsUnlocked(HatId.RoyalCrown));
            Assert.IsTrue(reloaded.IsUnlocked(HatId.VikingHelmet));
            Assert.AreEqual(HatId.RoyalCrown, reloaded.GetEquippedHat(0));
            Assert.AreEqual(HatId.VikingHelmet, reloaded.GetEquippedHat(1));
        }

        [Test]
        public void FreshProgress_StartsWithOnlyStarterHats_AndQueuesPendingLobbyUnlocksAcrossReload()
        {
            var store = new CosmeticProgressStore(_tempSavePath);
            Assert.AreEqual(2, store.GetUnlockedHats().Count, "Fresh profile must start with only 2 starter options (No Hat + Traffic Cone), not all 7.");
            Assert.IsFalse(store.HasPendingLobbyUnlocks, "Fresh profile must have zero pending lobby unlocks.");

            var unlocked = store.RecordMatchResult(playerWon: true, eliminationsEarned: 0);
            Assert.AreEqual(2, unlocked.Count);
            Assert.Contains(HatId.TopHat, unlocked);
            Assert.Contains(HatId.RoyalCrown, unlocked);
            Assert.IsTrue(store.HasPendingLobbyUnlocks, "Unlocking hats during a match must queue them for the Lobby unlock popup.");

            // Reload from JSON to verify pending lobby unlocks survive scene transitions / restarts
            var reloaded = new CosmeticProgressStore(_tempSavePath);
            reloaded.Load();
            Assert.IsTrue(reloaded.HasPendingLobbyUnlocks);

            var pending = reloaded.ConsumePendingLobbyUnlocks();
            Assert.AreEqual(2, pending.Count);
            Assert.Contains(HatId.TopHat, pending);
            Assert.Contains(HatId.RoyalCrown, pending);
            Assert.IsFalse(reloaded.HasPendingLobbyUnlocks, "Consuming pending lobby unlocks must clear the queue.");
            Assert.AreEqual(0, reloaded.ConsumePendingLobbyUnlocks().Count, "Second consume must return empty.");
        }
    }
}
