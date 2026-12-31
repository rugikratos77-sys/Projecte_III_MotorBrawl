using System;
using System.Collections.Generic;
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
            CampaignSession.ResetForTests();
            LocalizationManager.ResetToEnglishForTests();
            if (!string.IsNullOrEmpty(_tempSavePath) && File.Exists(_tempSavePath))
                File.Delete(_tempSavePath);
        }

        [Test]
        public void F074_CampaignProgression_UnlocksAllHatsPerLevel_EndingWithGoldenHat_NotQuickPlay()
        {
            var store = new CosmeticProgressStore(_tempSavePath);

            // Defaults: only 2 starter options (None + TrafficCone) unlocked; all Campaign & Secret hats locked
            Assert.IsTrue(store.IsUnlocked(HatId.None));
            Assert.IsTrue(store.IsUnlocked(HatId.TrafficCone));
            Assert.IsFalse(store.IsUnlocked(HatId.TopHat));
            Assert.IsFalse(store.IsUnlocked(HatId.VikingHelmet));
            Assert.IsFalse(store.IsUnlocked(HatId.PropellerCap));
            Assert.IsFalse(store.IsUnlocked(HatId.RoyalCrown));
            Assert.IsFalse(store.IsUnlocked(HatId.ChampionHalo));
            Assert.IsFalse(store.IsUnlocked(HatId.HardHat));
            Assert.IsFalse(store.IsUnlocked(HatId.RacingHelmet));
            Assert.IsFalse(store.IsUnlocked(HatId.ScrapWelder));
            Assert.IsFalse(store.IsUnlocked(HatId.GoldenHat));
            Assert.IsFalse(store.IsUnlocked(HatId.UnusualHat));

            // Locked hat cannot be equipped
            Assert.IsFalse(store.SetEquippedHat(0, HatId.GoldenHat));
            Assert.AreEqual(HatId.None, store.GetEquippedHat(0));

            // F-074: Quick-play matches & eliminations record stats WITHOUT unlocking Campaign hats!
            var quickUnlocks = store.RecordMatchResult(playerWon: true, eliminationsEarned: 5);
            Assert.AreEqual(0, quickUnlocks.Count, "Quick-play wins must NOT unlock Campaign hats anymore (F-074).");
            Assert.AreEqual(1, store.Data.matchesPlayed);
            Assert.AreEqual(1, store.Data.wins);
            Assert.AreEqual(5, store.Data.eliminations);
            Assert.IsFalse(store.IsUnlocked(HatId.TopHat));
            Assert.IsFalse(store.IsUnlocked(HatId.GoldenHat));

            // Campaign levels 1..9 sequentially unlock all 9 hats ending with the Golden Hat!
            HatId[] expectedPerLevel =
            {
                HatId.TopHat,
                HatId.VikingHelmet,
                HatId.PropellerCap,
                HatId.RoyalCrown,
                HatId.ChampionHalo,
                HatId.HardHat,
                HatId.RacingHelmet,
                HatId.ScrapWelder,
                HatId.GoldenHat
            };

            Assert.AreEqual(9, CampaignEngine.TotalLevels);
            for (int lv = 1; lv <= CampaignEngine.TotalLevels; lv++)
            {
                Assert.IsTrue(CampaignEngine.IsLevelUnlocked(lv, store.Data.highestCampaignLevelCleared));
                if (lv < CampaignEngine.TotalLevels)
                    Assert.IsFalse(CampaignEngine.IsLevelUnlocked(lv + 1, store.Data.highestCampaignLevelCleared));

                var unlocked = store.RecordCampaignLevelCleared(lv);
                Assert.Contains(expectedPerLevel[lv - 1], unlocked, $"Clearing Campaign Lv {lv} must award {expectedPerLevel[lv - 1]}.");
                Assert.IsTrue(store.IsUnlocked(expectedPerLevel[lv - 1]));
            }

            Assert.IsTrue(CampaignEngine.IsCampaignComplete(store.Data.highestCampaignLevelCleared));
            Assert.IsTrue(store.IsUnlocked(HatId.GoldenHat), "Completing all 9 Campaign levels must unlock the Golden Hat.");
            Assert.IsFalse(store.IsUnlocked(HatId.UnusualHat), "Secret Road Campaign Unusual Hat stays locked until collected.");

            // Road Mode Campaign Easter Egg unlocks Unusual Flame Hat cleanly
            Assert.IsTrue(store.UnlockUnusualRoadEasterEggHat());
            Assert.IsTrue(store.IsUnlocked(HatId.UnusualHat));
            Assert.IsFalse(store.UnlockUnusualRoadEasterEggHat(), "Second call must report false (already owned).");
        }

        [Test]
        public void F074_CampaignEngine_CoversAllMapsAndModes_AndRollsRareRoadUnusualEgg()
        {
            var seenModes = new HashSet<MatchMode>();
            var seenMaps = new HashSet<ArenaMapType>();
            var seenRaceMaps = new HashSet<RaceMapType>();
            foreach (var lv in CampaignEngine.Levels)
            {
                seenModes.Add(lv.Mode);
                seenMaps.Add(lv.MapType);
                if (lv.Mode == MatchMode.RaceMode)
                    seenRaceMaps.Add(lv.RaceMap);
            }

            Assert.IsTrue(seenModes.Contains(MatchMode.Deathmatch), "Campaign must include Deathmatch.");
            Assert.IsTrue(seenModes.Contains(MatchMode.CrownRush), "Campaign must include Crown Rush.");
            Assert.IsTrue(seenModes.Contains(MatchMode.RaceMode), "Campaign must include Race Mode.");
            Assert.IsTrue(seenModes.Contains(MatchMode.Scrap), "F-211: Campaign must include SCRAP / FERRALLA.");
            Assert.IsTrue(seenMaps.Contains(ArenaMapType.Road), "Campaign must include Road Mode.");
            Assert.IsTrue(seenMaps.Contains(ArenaMapType.DerbyArena), "Campaign must include Derby Arena.");
            Assert.IsTrue(seenMaps.Contains(ArenaMapType.ToiletArena), "Campaign must include Toilet Arena.");
            Assert.IsTrue(seenMaps.Contains(ArenaMapType.FallingPlatforms), "F-211: Campaign must include Falling Platforms.");
            Assert.IsTrue(seenRaceMaps.Contains(RaceMapType.CoastalCircuit), "F-211: Campaign must include Coastal Circuit.");
            Assert.IsTrue(seenRaceMaps.Contains(RaceMapType.ConstructionYard), "F-211: Campaign must include Construction Yard.");
            Assert.AreEqual(HatId.GoldenHat, CampaignEngine.GetLevel(CampaignEngine.TotalLevels).RewardHat,
                "Final Campaign level must reward the Golden Hat.");

            // Verify Campaign Lv 8 applies ConstructionYard and Lv 9 applies SCRAP 3-wave Boss Siege
            CampaignSession.PrepareLevel(8, pendingAutoLaunch: false);
            Assert.AreEqual(MatchMode.RaceMode, GameModeConfig.CurrentMode);
            Assert.AreEqual(RaceMapType.ConstructionYard, GameModeConfig.CurrentRaceMapType);
            CampaignSession.PrepareLevel(9, pendingAutoLaunch: false);
            Assert.AreEqual(MatchMode.Scrap, GameModeConfig.CurrentMode);
            Assert.AreEqual(ScrapWaveTable.CampaignFinaleTotalWaves, CampaignSession.CurrentLevel.ScrapTotalWaves);
            CampaignSession.ResetForTests();

            // Easter egg eligibility & probability bounds
            Assert.IsTrue(CampaignEngine.IsRoadCampaignEasterEggEligible(CampaignEngine.GetLevel(1)));
            Assert.IsTrue(CampaignEngine.IsRoadCampaignEasterEggEligible(CampaignEngine.GetLevel(2)));
            Assert.IsFalse(CampaignEngine.IsRoadCampaignEasterEggEligible(CampaignEngine.GetLevel(3)));
            Assert.IsFalse(CampaignEngine.IsRoadCampaignEasterEggEligible(CampaignEngine.GetLevel(6)));
            Assert.IsFalse(CampaignEngine.IsRoadCampaignEasterEggEligible(CampaignEngine.GetLevel(9)));

            Assert.IsTrue(CampaignEngine.RollUnusualHatEasterEgg(0.01, alreadySpawnedThisMatch: false, alreadyOwned: false));
            Assert.IsFalse(CampaignEngine.RollUnusualHatEasterEgg(0.50, alreadySpawnedThisMatch: false, alreadyOwned: false));
            Assert.IsFalse(CampaignEngine.RollUnusualHatEasterEgg(0.01, alreadySpawnedThisMatch: true, alreadyOwned: false));
            Assert.IsFalse(CampaignEngine.RollUnusualHatEasterEgg(0.01, alreadySpawnedThisMatch: false, alreadyOwned: true));

            // Verify Catalan translations for Campaign, Golden Hat & Unusual Hat
            LocalizationManager.SetLanguage(GameLanguage.Catalan, savePreference: false);
            Assert.AreEqual("MODE CAMPANYA", LocalizationManager.TranslateText("SINGLE-PLAYER CAMPAIGN"));
            Assert.AreEqual("Barret Daurat", LocalizationManager.TranslateText("Golden Hat"));
            Assert.AreEqual("NIVELL FRACASSAT!", LocalizationManager.TranslateText("LEVEL FAILED!"));
            Assert.AreEqual("BARRET INUSUAL TROBAT!!", LocalizationManager.TranslateText("UNUSUAL HAT FOUND!!"));
        }

        [Test]
        public void CosmeticProgress_PersistsToJsonAndReloadsCleanly()
        {
            var store = new CosmeticProgressStore(_tempSavePath);
            store.RecordMatchResult(playerWon: true, eliminationsEarned: 3);
            store.RecordCampaignLevelCleared(9);
            store.UnlockUnusualRoadEasterEggHat();
            Assert.IsTrue(store.SetEquippedHat(0, HatId.GoldenHat));
            Assert.IsTrue(store.SetEquippedHat(1, HatId.UnusualHat));

            Assert.IsTrue(File.Exists(_tempSavePath), "Progress JSON file should be created on disk.");

            // Reload from disk in a fresh store instance
            var reloaded = new CosmeticProgressStore(_tempSavePath);
            reloaded.Load();

            Assert.AreEqual(1, reloaded.Data.matchesPlayed);
            Assert.AreEqual(1, reloaded.Data.wins);
            Assert.AreEqual(3, reloaded.Data.eliminations);
            Assert.AreEqual(9, reloaded.Data.highestCampaignLevelCleared);
            Assert.IsTrue(reloaded.Data.unusualHatFound);
            Assert.IsTrue(reloaded.IsUnlocked(HatId.GoldenHat));
            Assert.IsTrue(reloaded.IsUnlocked(HatId.UnusualHat));
            Assert.AreEqual(HatId.GoldenHat, reloaded.GetEquippedHat(0));
            Assert.AreEqual(HatId.UnusualHat, reloaded.GetEquippedHat(1));
        }

        [Test]
        public void FreshProgress_StartsWithOnlyStarterHats_AndQueuesPendingLobbyUnlocksAcrossReload()
        {
            var store = new CosmeticProgressStore(_tempSavePath);
            Assert.AreEqual(3, store.GetUnlockedHats().Count, "Fresh profile must start with only 3 starter options (No Hat + Traffic Cone + Barretina).");
            Assert.IsFalse(store.HasPendingLobbyUnlocks, "Fresh profile must have zero pending lobby unlocks.");

            var unlocked = store.RecordCampaignLevelCleared(2);
            Assert.AreEqual(2, unlocked.Count);
            Assert.Contains(HatId.TopHat, unlocked);
            Assert.Contains(HatId.VikingHelmet, unlocked);
            Assert.IsTrue(store.HasPendingLobbyUnlocks, "Unlocking Campaign hats must queue them for the Lobby unlock popup.");

            // Reload from JSON to verify pending lobby unlocks survive scene transitions / restarts
            var reloaded = new CosmeticProgressStore(_tempSavePath);
            reloaded.Load();
            Assert.IsTrue(reloaded.HasPendingLobbyUnlocks);

            var pending = reloaded.ConsumePendingLobbyUnlocks();
            Assert.AreEqual(2, pending.Count);
            Assert.Contains(HatId.TopHat, pending);
            Assert.Contains(HatId.VikingHelmet, pending);
            Assert.IsFalse(reloaded.HasPendingLobbyUnlocks, "Consuming pending lobby unlocks must clear the queue.");
            Assert.AreEqual(0, reloaded.ConsumePendingLobbyUnlocks().Count, "Second consume must return empty.");
        }
    }
}
