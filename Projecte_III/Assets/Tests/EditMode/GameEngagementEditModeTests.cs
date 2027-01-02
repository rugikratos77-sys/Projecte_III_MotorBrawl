using System;
using System.IO;
using MotorBrawl.Core;
using NUnit.Framework;
using UnityEngine;

namespace MotorBrawl.Tests.EditMode
{
    /// <summary>
    /// F-233: Pure unit tests for PlayerProgressionStore (XP curve, leveling, Coins, dual-path Armory
    /// unlocks, Prestige Stars, rotating Contracts & Rerolls, 5 Mode Mastery tracks, Daily First-Win,
    /// Win Streaks, JSON persistence) AND backward-compatible OnlineProtocol progression sync.
    /// </summary>
    public class GameEngagementEditModeTests
    {
        private string _tempSavePath;

        [SetUp]
        public void SetUp()
        {
            _tempSavePath = Path.Combine(
                Path.GetTempPath(),
                $"mb_f233_editmode_{Guid.NewGuid():N}.json");
        }

        [TearDown]
        public void TearDown()
        {
            if (!string.IsNullOrEmpty(_tempSavePath) && File.Exists(_tempSavePath))
                File.Delete(_tempSavePath);
        }

        [Test]
        public void RecordMatchCompleted_AwardsXpCoinsLevelUp_AndPersistsAcrossReload()
        {
            var store = new PlayerProgressionStore(_tempSavePath);
            Assert.AreEqual(1, store.Level);
            Assert.AreEqual(100, store.Coins);
            Assert.AreEqual(PlayerProgressionStore.ActiveContractSlots, store.Data.activeContracts.Count);

            var summary = store.RecordMatchCompleted(new MatchPerformanceReport
            {
                Mode = MasteryModeId.Deathmatch,
                IsArenaVariant = true,
                IsOnline = true,
                Won = true,
                Placement0To3 = 0,
                Eliminations = 4,
                ItemsUsed = 5
            }, utcDateOverride: "2026-12-31");

            Assert.Greater(summary.TotalXp, 300, "Win + KOs + Daily bonus should award >300 XP.");
            Assert.Greater(summary.TotalCoins, 150, "Win + Daily bonus + Level-up should award >150 Coins.");
            Assert.IsTrue(summary.DailyBonusTriggered);
            Assert.IsTrue(summary.LeveledUp, "First big win should level player from Lv 1 to at least Lv 2!");
            Assert.GreaterOrEqual(store.Level, 2);
            Assert.IsTrue(store.IsTrailUnlocked(TrailId.TurboSparks), "Lv 2 should auto-unlock Turbo Sparks trail!");
            Assert.IsTrue(store.IsTitleUnlocked(TitleId.BumperBrawler), "Lv 2 should auto-unlock Bumper Brawler title!");
            Assert.Greater(store.GetModeMasteryXp(MasteryModeId.Deathmatch), 0);

            // Reload from disk into a fresh instance and verify full persistence
            var reloaded = new PlayerProgressionStore(_tempSavePath);
            reloaded.Load();
            Assert.AreEqual(store.Level, reloaded.Level);
            Assert.AreEqual(store.Coins, reloaded.Coins);
            Assert.AreEqual(store.Data.totalXpEarned, reloaded.Data.totalXpEarned);
            Assert.AreEqual(store.Data.currentWinStreak, reloaded.Data.currentWinStreak);
            Assert.AreEqual(store.GetModeMasteryXp(MasteryModeId.Deathmatch), reloaded.GetModeMasteryXp(MasteryModeId.Deathmatch));
        }

        [Test]
        public void DualPathUnlock_PurchaseWithCoins_Equip_AndRejectInsufficientFunds()
        {
            var store = new PlayerProgressionStore(_tempSavePath);
            Assert.IsFalse(store.IsUnderglowUnlocked(UnderglowId.NeonCyan));
            Assert.IsFalse(store.EquipUnderglow(UnderglowId.NeonCyan));

            // Starting coins = 100, NeonCyan costs 150 -> should fail cleanly
            Assert.IsFalse(store.TryPurchaseUnderglow(UnderglowId.NeonCyan));
            Assert.AreEqual(100, store.Coins);

            // Earn coins via match win -> buy NeonCyan early before Level 3!
            store.Data.coins = 300;
            Assert.IsTrue(store.TryPurchaseUnderglow(UnderglowId.NeonCyan));
            Assert.AreEqual(150, store.Coins);
            Assert.IsTrue(store.IsUnderglowUnlocked(UnderglowId.NeonCyan));
            Assert.AreEqual(UnderglowId.NeonCyan, store.EquippedUnderglow);

            // Buy a Title early & verify reload retains both equipped items
            Assert.IsTrue(store.TryPurchaseTitle(TitleId.BumperBrawler));
            Assert.AreEqual(TitleId.BumperBrawler, store.EquippedTitle);

            var reloaded = new PlayerProgressionStore(_tempSavePath);
            reloaded.Load();
            Assert.AreEqual(UnderglowId.NeonCyan, reloaded.EquippedUnderglow);
            Assert.AreEqual(TitleId.BumperBrawler, reloaded.EquippedTitle);
        }

        [Test]
        public void DailyFirstWin_AndWinStreak_DeduplicateAndResetCleanly()
        {
            var store = new PlayerProgressionStore(_tempSavePath);

            var win1 = store.RecordMatchCompleted(new MatchPerformanceReport { Mode = MasteryModeId.CrownRush, Won = true }, "2026-12-31");
            Assert.IsTrue(win1.DailyBonusTriggered);
            Assert.AreEqual(1, win1.NewWinStreak);
            Assert.AreEqual(0, win1.StreakXp);

            var win2SameDay = store.RecordMatchCompleted(new MatchPerformanceReport { Mode = MasteryModeId.CrownRush, Won = true }, "2026-12-31");
            Assert.IsFalse(win2SameDay.DailyBonusTriggered, "Daily bonus must trigger at most once per UTC day.");
            Assert.AreEqual(2, win2SameDay.NewWinStreak);
            Assert.Greater(win2SameDay.StreakXp, 0, "Win streak x2 should grant bonus Streak XP.");

            var loss = store.RecordMatchCompleted(new MatchPerformanceReport { Mode = MasteryModeId.CrownRush, Won = false, Placement0To3 = 2 }, "2026-12-31");
            Assert.AreEqual(0, loss.NewWinStreak);
            Assert.AreEqual(2, store.Data.bestWinStreak);

            var winNextDay = store.RecordMatchCompleted(new MatchPerformanceReport { Mode = MasteryModeId.CrownRush, Won = true }, "2027-01-01");
            Assert.IsTrue(winNextDay.DailyBonusTriggered, "Next UTC day should re-enable Daily First-Win Bonus.");
        }

        [Test]
        public void Contracts_CompleteAutoRefill_AndRerollCostsCoins()
        {
            var store = new PlayerProgressionStore(_tempSavePath);
            // Force slot 0 to template 2 (Win 1 match)
            store.Data.activeContracts[0] = new ActiveContractState { templateId = 2, progress = 0 };
            int beforeCompleted = store.Data.contractsCompleted;

            var summary = store.RecordMatchCompleted(new MatchPerformanceReport
            {
                Mode = MasteryModeId.RaceMode,
                Won = true,
                Placement0To3 = 0
            }, "2026-12-31");

            Assert.Greater(store.Data.contractsCompleted, beforeCompleted);
            Assert.Greater(summary.ContractXp, 0);
            Assert.Greater(summary.CompletedContractLabels.Count, 0);
            Assert.AreNotEqual(2, store.Data.activeContracts[0].templateId, "Completed contract should refill with a fresh template.");

            int prevTemplate = store.Data.activeContracts[1].templateId;
            int coinsBefore = store.Coins;
            Assert.IsTrue(store.TryRerollContract(1));
            Assert.AreEqual(coinsBefore - PlayerProgressionStore.ContractRerollCost, store.Coins);
            Assert.AreNotEqual(prevTemplate, store.Data.activeContracts[1].templateId);
        }

        [Test]
        public void Prestige_RequiresLevel50_GrantsStarCoinsMultiplierAndMythicTitle()
        {
            var store = new PlayerProgressionStore(_tempSavePath);
            Assert.IsFalse(store.CanPrestige);
            Assert.IsFalse(store.TryPrestige());

            store.Data.level = PlayerProgressionStore.MaxLevelBeforePrestige;
            Assert.IsTrue(store.CanPrestige);
            int coinsBefore = store.Coins;

            Assert.IsTrue(store.TryPrestige());
            Assert.AreEqual(1, store.Prestige);
            Assert.AreEqual(1, store.Level);
            Assert.AreEqual(coinsBefore + PlayerProgressionStore.PrestigeCoinBonus, store.Coins);
            Assert.Greater(store.PrestigeXpMultiplier, 1.14f);
            Assert.IsTrue(store.IsTitleUnlocked(TitleId.MythicBrawler));

            var postPrestigeMatch = store.RecordMatchCompleted(new MatchPerformanceReport
            {
                Mode = MasteryModeId.Scrap,
                Won = true,
                ScrapWavesCleared = 4,
                ScrapEnemiesDefeated = 25
            }, "2026-12-31");
            Assert.Greater(postPrestigeMatch.PrestigeBonusXp, 0, "Prestige 1 should add +15% XP bonus.");
        }

        [Test]
        public void OnlineProtocol_ProgressionTailRoundTrip_AndLegacyBackwardCompatibility()
        {
            // 1. Full OnlineLobbyState round-trip including Progression fields
            var lobby = new OnlineLobbyState { RoomName = "Flex Arena" };
            int s0 = lobby.AssignClient(10UL, "Xavi", HatId.RoyalCrown, 7);
            int s2 = lobby.AssignClient(30UL, "Roger", HatId.ChampionHalo, 0);
            Assert.AreEqual(0, s0);
            Assert.AreEqual(1, s2);

            lobby.Slots[0].PlayerLevel = 27;
            lobby.Slots[0].Prestige = 2;
            lobby.Slots[0].Title = TitleId.ArenaLegend;
            lobby.Slots[0].Trail = TrailId.RainbowNitro;
            lobby.Slots[0].Underglow = UnderglowId.SunGold;
            lobby.Slots[0].PaintFinish = PaintFinishId.CarbonFiber;
            lobby.Slots[0].WheelStyle = WheelStyleId.NeonCyanRim;
            lobby.Slots[0].SpoilerStyle = SpoilerStyleId.GtWing;
            lobby.Slots[0].KoExplosion = KoExplosionId.PlasmaNova;

            lobby.Slots[1].PlayerLevel = 12;
            lobby.Slots[1].Prestige = 0;
            lobby.Slots[1].Title = TitleId.CrownThief;
            lobby.Slots[1].Trail = TrailId.CyberLightning;
            lobby.Slots[1].Underglow = UnderglowId.NeonCyan;

            byte[] wire = lobby.Serialize();
            Assert.IsTrue(OnlineLobbyState.TryDeserialize(wire, out OnlineLobbyState parsed));
            Assert.AreEqual(27, parsed.Slots[0].PlayerLevel);
            Assert.AreEqual(2, parsed.Slots[0].Prestige);
            Assert.AreEqual(TitleId.ArenaLegend, parsed.Slots[0].Title);
            Assert.AreEqual(TrailId.RainbowNitro, parsed.Slots[0].Trail);
            Assert.AreEqual(UnderglowId.SunGold, parsed.Slots[0].Underglow);
            Assert.AreEqual(PaintFinishId.CarbonFiber, parsed.Slots[0].PaintFinish);
            Assert.AreEqual(WheelStyleId.NeonCyanRim, parsed.Slots[0].WheelStyle);
            Assert.AreEqual(SpoilerStyleId.GtWing, parsed.Slots[0].SpoilerStyle);
            Assert.AreEqual(KoExplosionId.PlasmaNova, parsed.Slots[0].KoExplosion);
            Assert.AreEqual(12, parsed.Slots[1].PlayerLevel);
            Assert.AreEqual(TitleId.CrownThief, parsed.Slots[1].Title);
            Assert.AreEqual(TrailId.CyberLightning, parsed.Slots[1].Trail);

            // CompactOccupiedSlots preserves progression when a middle slot leaves
            lobby.RemoveClient(10UL);
            lobby.CompactOccupiedSlots();
            Assert.AreEqual(12, lobby.Slots[0].PlayerLevel);
            Assert.AreEqual(TitleId.CrownThief, lobby.Slots[0].Title);
            Assert.AreEqual(TrailId.CyberLightning, lobby.Slots[0].Trail);

            // 2. OnlineLobbyUpdatePacket 14-byte progression + garage cosmetic round-trip + legacy 2-byte/3-byte compat
            var fullPkt = new OnlineLobbyUpdatePacket
            {
                Hat = HatId.PropellerCap,
                Ready = true,
                ColorIndex = 5,
                HasColor = true,
                HasProgression = true,
                PlayerLevel = 19,
                Prestige = 1,
                Title = TitleId.ChaosMaster,
                Trail = TrailId.RoyalPlasma,
                Underglow = UnderglowId.RoyalViolet,
                PaintFinish = PaintFinishId.CyberGrid,
                WheelStyle = WheelStyleId.GoldAlloys,
                SpoilerStyle = SpoilerStyleId.TwinTurbine,
                KoExplosion = KoExplosionId.ConfettiParty
            };
            byte[] fullBytes = fullPkt.Serialize();
            Assert.AreEqual(14, fullBytes.Length);
            var parsedFull = OnlineLobbyUpdatePacket.Deserialize(fullBytes);
            Assert.IsTrue(parsedFull.HasProgression);
            Assert.IsTrue(parsedFull.HasColor);
            Assert.AreEqual(19, parsedFull.PlayerLevel);
            Assert.AreEqual(1, parsedFull.Prestige);
            Assert.AreEqual(TitleId.ChaosMaster, parsedFull.Title);
            Assert.AreEqual(TrailId.RoyalPlasma, parsedFull.Trail);
            Assert.AreEqual(UnderglowId.RoyalViolet, parsedFull.Underglow);
            Assert.AreEqual(PaintFinishId.CyberGrid, parsedFull.PaintFinish);
            Assert.AreEqual(WheelStyleId.GoldAlloys, parsedFull.WheelStyle);
            Assert.AreEqual(SpoilerStyleId.TwinTurbine, parsedFull.SpoilerStyle);
            Assert.AreEqual(KoExplosionId.ConfettiParty, parsedFull.KoExplosion);

            var legacy2 = OnlineLobbyUpdatePacket.Deserialize(new byte[] { (byte)HatId.TopHat, 1 });
            Assert.AreEqual(HatId.TopHat, legacy2.Hat);
            Assert.IsTrue(legacy2.Ready);
            Assert.IsFalse(legacy2.HasColor);
            Assert.IsFalse(legacy2.HasProgression);

            var legacy3 = OnlineLobbyUpdatePacket.Deserialize(new byte[] { (byte)HatId.VikingHelmet, 0, 8 });
            Assert.AreEqual(HatId.VikingHelmet, legacy3.Hat);
            Assert.IsTrue(legacy3.HasColor);
            Assert.AreEqual(8, legacy3.ColorIndex);
            Assert.IsFalse(legacy3.HasProgression);
        }

        [Test]
        public void F238_RocketLeagueGarageCatalog_DropsPaintWheelsSpoilersKoAndColorInventory()
        {
            var store = new PlayerProgressionStore(_tempSavePath);
            // 6 starter colors unlocked from Lv 1 so 1-4 local players always have vivid choices; premium colors locked
            Assert.IsTrue(store.IsCarColorUnlocked(7));
            Assert.IsTrue(store.IsCarColorUnlocked(0));
            Assert.IsFalse(store.IsCarColorUnlocked(8), "Hyper Cyan should start locked until dropped/bought/Lv3.");

            // Purchase Paint Finish, Wheels, Spoiler, KO Explosion, and Premium Color with Coins and verify persistence
            store.Data.coins = 2000;
            Assert.IsTrue(store.TryPurchasePaintFinish(PaintFinishId.CarbonFiber));
            Assert.IsTrue(store.TryPurchaseWheelStyle(WheelStyleId.NeonCyanRim));
            Assert.IsTrue(store.TryPurchaseSpoiler(SpoilerStyleId.GtWing));
            Assert.IsTrue(store.TryPurchaseKoExplosion(KoExplosionId.ConfettiParty));
            Assert.IsTrue(store.TryPurchaseCarColor(8));

            Assert.AreEqual(PaintFinishId.CarbonFiber, store.EquippedPaintFinish);
            Assert.AreEqual(WheelStyleId.NeonCyanRim, store.EquippedWheelStyle);
            Assert.AreEqual(SpoilerStyleId.GtWing, store.EquippedSpoiler);
            Assert.AreEqual(KoExplosionId.ConfettiParty, store.EquippedKoExplosion);
            Assert.AreEqual(8, store.EquippedCarColorIndex);

            // Winning a match grants a free Rocket League-style post-match Garage item drop!
            var summary = store.RecordMatchCompleted(new MatchPerformanceReport { Mode = MasteryModeId.Deathmatch, Won = true }, "2026-12-31");
            Assert.IsFalse(string.IsNullOrEmpty(summary.DroppedGarageItemLabel), "Winning a match must grant a free Garage item drop.");
            Assert.GreaterOrEqual(store.Data.totalGarageDrops, 1);

            var reloaded = new PlayerProgressionStore(_tempSavePath);
            reloaded.Load();
            Assert.AreEqual(PaintFinishId.CarbonFiber, reloaded.EquippedPaintFinish);
            Assert.AreEqual(WheelStyleId.NeonCyanRim, reloaded.EquippedWheelStyle);
            Assert.AreEqual(SpoilerStyleId.GtWing, reloaded.EquippedSpoiler);
            Assert.AreEqual(KoExplosionId.ConfettiParty, reloaded.EquippedKoExplosion);
            Assert.AreEqual(8, reloaded.EquippedCarColorIndex);
        }

        [Test]
        public void F238_NewMapsPack_All8ArenasAnd5RaceCircuits_SplinesOnlineAndRandomRollWork()
        {
            GameModeConfig.ResetToDefaults();
            try
            {
                // 1. All 8 Arenas & 5 Race Circuits round-trip cleanly through OnlineLobbyState
                foreach (ArenaMapType m in System.Enum.GetValues(typeof(ArenaMapType)))
                {
                    var lobby = new OnlineLobbyState { MapType = m, Mode = MatchMode.Deathmatch };
                    var wire = OnlineLobbyState.Deserialize(lobby.Serialize());
                    Assert.AreEqual(m, wire.MapType, $"OnlineLobbyState must round-trip ArenaMapType.{m}.");
                    Assert.IsFalse(string.IsNullOrEmpty(GameModeConfig.GetMapDisplayName(m)));
                }
                foreach (RaceMapType r in System.Enum.GetValues(typeof(RaceMapType)))
                {
                    var lobby = new OnlineLobbyState { RaceMapType = r, Mode = MatchMode.RaceMode };
                    var wire = OnlineLobbyState.Deserialize(lobby.Serialize());
                    Assert.AreEqual(r, wire.RaceMapType, $"OnlineLobbyState must round-trip RaceMapType.{r}.");
                    Assert.IsFalse(string.IsNullOrEmpty(GameModeConfig.GetRaceMapDisplayName(r)));
                }

                // 2. All 6 non-Coastal Race Circuits build smooth non-pinching closed ribbons (>380m, 8 CPs, 12 item boxes)
                RaceMapType[] newCircuits =
                {
                    RaceMapType.DesertCanyon, RaceMapType.SnowCircuit, RaceMapType.NeonCircuit,
                    RaceMapType.WipeoutCircuit, RaceMapType.KitchenCircuit, RaceMapType.PinballCircuit
                };
                for (int c = 0; c < newCircuits.Length; c++)
                {
                    RaceMapType rm = newCircuits[c];
                    RaceTrackSample[] samples = RaceCircuitEngine.GetCenterlineSamples(rm);
                    Assert.AreEqual(RaceCircuitEngine.RibbonSampleCount, samples.Length);
                    Assert.Greater(RaceCircuitEngine.GetTotalTrackLength(rm), 380f, $"{rm} track must be >= 380m.");
                    Assert.AreEqual(RaceCircuitEngine.CheckpointCount, RaceCircuitEngine.GetCheckpoints(rm).Length);
                    Assert.AreEqual(RaceCircuitEngine.RaceItemBoxCount, RaceCircuitEngine.ComputeItemBoxPositions(rm).Length);

                    float halfW = RaceCircuitEngine.GetTrackHalfWidth(rm);
                    Assert.GreaterOrEqual(halfW, 11.0f, $"F-261: Obstacle circuit {rm} must be wide (>= 22m total).");
                    float minEdgeDot = 1f;
                    for (int i = 0; i < samples.Length; i++)
                    {
                        var a = samples[i];
                        var b = samples[(i + 1) % samples.Length];
                        Vector3 lSeg = (b.Position - b.Right * halfW) - (a.Position - a.Right * halfW);
                        Vector3 rSeg = (b.Position + b.Right * halfW) - (a.Position + a.Right * halfW);
                        float dL = Vector3.Dot(lSeg.normalized, a.Forward);
                        float dR = Vector3.Dot(rSeg.normalized, a.Forward);
                        minEdgeDot = Mathf.Min(minEdgeDot, Mathf.Min(dL, dR));
                    }
                    Assert.Greater(minEdgeDot, 0.35f, $"{rm} ribbon edges must never pinch/self-fold (minDot={minEdgeDot:F3}).");
                }

                // 3. Random Match rolls across all 30 active Mode x Map combos (F-263 excludes disabled Neon & Kitchen)!
                Assert.AreEqual(30, GameModeConfig.RandomComboCount);
                Assert.IsFalse(GameModeConfig.IsRaceMapSelectable(RaceMapType.NeonCircuit), "F-263: Neon Speedway must be disabled.");
                Assert.IsFalse(GameModeConfig.IsRaceMapSelectable(RaceMapType.KitchenCircuit), "F-263: Kitchen Chaos must be disabled.");
                GameModeConfig.SelectRandomMatchMode();
                var rng = new System.Random(20261231);
                var seenArenas = new System.Collections.Generic.HashSet<ArenaMapType>();
                var seenRaces = new System.Collections.Generic.HashSet<RaceMapType>();
                for (int i = 0; i < 900; i++)
                {
                    GameModeConfig.RollRandomMatch(rng);
                    if (GameModeConfig.IsRaceMode) seenRaces.Add(GameModeConfig.CurrentRaceMapType);
                    else seenArenas.Add(GameModeConfig.CurrentMapType);
                }
                Assert.AreEqual(12, seenArenas.Count, "Random Match must roll all 12 instant-play Arena maps.");
                Assert.AreEqual(6, seenRaces.Count, "Random Match must roll all 6 active instant-play Race circuits.");
                Assert.IsFalse(seenRaces.Contains(RaceMapType.NeonCircuit));
                Assert.IsFalse(seenRaces.Contains(RaceMapType.KitchenCircuit));
            }
            finally
            {
                GameModeConfig.ResetToDefaults();
            }
        }

        [Test]
        public void F241_PerModeRandomMap_WorksInDeathmatchCrownRushAndRace_AndSyncsOnlineZeroBloat()
        {
            GameModeConfig.ResetToDefaults();
            try
            {
                // 1. Deathmatch + Random Map stays in Deathmatch and rolls all 8 Arenas
                GameModeConfig.SelectExplicitMode(MatchMode.Deathmatch);
                GameModeConfig.IsRandomMapEnabled = true;
                var rng = new System.Random(20270101);
                var seenDm = new System.Collections.Generic.HashSet<ArenaMapType>();
                for (int i = 0; i < 200; i++)
                {
                    string lbl = GameModeConfig.RollRandomMapForCurrentMode(rng);
                    Assert.IsFalse(string.IsNullOrEmpty(lbl));
                    Assert.AreEqual(MatchMode.Deathmatch, GameModeConfig.CurrentMode);
                    Assert.IsTrue(GameModeConfig.IsRandomMapEnabled, "Per-mode Random Map must stay armed for rematches.");
                    seenDm.Add(GameModeConfig.CurrentMapType);
                }
                Assert.AreEqual(12, seenDm.Count, "F-241/F-249/F-252/F-253: Deathmatch Random Map must roll all 12 instant-play Arenas.");

                // 2. Race Mode + Random Map stays in Race Mode and rolls all 6 active instant Circuits (excluding Neon & Kitchen!)
                GameModeConfig.SelectExplicitMode(MatchMode.RaceMode);
                GameModeConfig.IsRandomMapEnabled = true;
                var seenRace = new System.Collections.Generic.HashSet<RaceMapType>();
                for (int i = 0; i < 160; i++)
                {
                    GameModeConfig.RollRandomMapForCurrentMode(rng);
                    Assert.AreEqual(MatchMode.RaceMode, GameModeConfig.CurrentMode);
                    seenRace.Add(GameModeConfig.CurrentRaceMapType);
                }
                Assert.AreEqual(6, seenRace.Count, "F-241/F-263: Race Random Map must roll all 6 active instant Race Circuits.");
                Assert.IsFalse(seenRace.Contains(RaceMapType.NeonCircuit));
                Assert.IsFalse(seenRace.Contains(RaceMapType.KitchenCircuit));

                // 3. Selecting an explicit map clears IsRandomMapEnabled cleanly, and cycling skips disabled Neon & Kitchen!
                GameModeConfig.SelectExplicitRaceMap(RaceMapType.PinballCircuit);
                Assert.IsFalse(GameModeConfig.IsRandomMapEnabled);
                Assert.AreEqual(RaceMapType.PinballCircuit, GameModeConfig.CurrentRaceMapType);
                for (int step = 0; step < 12; step++)
                {
                    GameModeConfig.CycleMapOrRandom();
                    if (!GameModeConfig.IsRandomMapEnabled)
                    {
                        Assert.AreNotEqual(RaceMapType.NeonCircuit, GameModeConfig.CurrentRaceMapType);
                        Assert.AreNotEqual(RaceMapType.KitchenCircuit, GameModeConfig.CurrentRaceMapType);
                    }
                }

                // 4. OnlineLobbyState round-trips RandomMapEnabled independently of RandomMatchEnabled with 0 extra bytes!
                var lobby = new OnlineLobbyState { Mode = MatchMode.CrownRush, RandomMatchEnabled = false, RandomMapEnabled = true };
                var wire = OnlineLobbyState.Deserialize(lobby.Serialize());
                Assert.IsFalse(wire.RandomMatchEnabled);
                Assert.IsTrue(wire.RandomMapEnabled);
            }
            finally
            {
                GameModeConfig.ResetToDefaults();
            }
        }

        [Test]
        public void F246_CreativeArenaEngine_BlueprintPlacementEraseToiletOnlinePackAndAi_WorkCleanly()
        {
            GameModeConfig.ResetToDefaults();
            try
            {
                // 1. Starter blueprint has 17 solid tiles, 22s snappy arcade timer & 4 protected corner spawns
                Assert.AreEqual(22f, CreativeArenaEngine.DefaultBuildDuration, 0.01f, "F-248: Build timer must be a snappy 22s.");
                var rngDeal = new System.Random(20270101);
                CreativePieceId prevPiece = CreativePieceId.FlushToilet;
                for (int d = 0; d < 20; d++)
                {
                    CreativePieceId dealt = CreativeArenaEngine.PickNextArcadePiece(prevPiece, rngDeal);
                    Assert.AreNotEqual(prevPiece, dealt, "F-248: Auto-dealer must rotate to a different piece.");
                    prevPiece = dealt;
                }
                Assert.AreEqual(1, CreativeArenaEngine.ComputeSmartAutoRotation(CreativePieceId.TurboPad, 1, 0, 3, 3));
                Assert.AreEqual(0, CreativeArenaEngine.ComputeSmartAutoRotation(CreativePieceId.TurboPad, 0, 1, 3, 3));
                Assert.AreEqual(1, CreativeArenaEngine.ComputeSmartAutoRotation(CreativePieceId.WoodenWall, 1, 0, 3, 3));
                Assert.AreEqual(0, CreativeArenaEngine.ComputeSmartAutoRotation(CreativePieceId.WoodenWall, 0, 1, 3, 3));

                var bp = new CreativeArenaEngine.CreativeArenaBlueprint();
                Assert.AreEqual(17, bp.SolidTileCount);
                Assert.IsFalse(bp.TryEraseCell(0, 0), "Spawn corner (0,0) must stay protected.");
                Assert.IsFalse(bp.TryPlacePiece(6, 6, CreativePieceId.WoodenWall, 0), "Spawn corner (6,6) must reject blocking walls.");

                // 2. Placing a Flush Toilet on an empty Void cell auto-places a Solid floor underneath!
                Assert.IsFalse(bp.GetCell(0, 3).IsSolidFloor);
                Assert.IsTrue(bp.TryPlacePiece(0, 3, CreativePieceId.FlushToilet, 2));
                var toiletCell = bp.GetCell(0, 3);
                Assert.AreEqual(CreativeFloorKind.Solid, toiletCell.Floor);
                Assert.AreEqual(CreativePropKind.FlushToilet, toiletCell.Prop);
                Assert.AreEqual(2, toiletCell.RotationQuarter);

                // 3. Two-step erase: removes Toilet first (keeping floor), then carves Void hole!
                Assert.IsTrue(bp.TryEraseCell(0, 3));
                Assert.AreEqual(CreativePropKind.None, bp.GetCell(0, 3).Prop);
                Assert.AreEqual(CreativeFloorKind.Solid, bp.GetCell(0, 3).Floor);
                Assert.IsTrue(bp.TryEraseCell(0, 3));
                Assert.AreEqual(CreativeFloorKind.Void, bp.GetCell(0, 3).Floor);

                // 4. Compact 32-bit wire packing round-trips cleanly across all fields
                int packed = toiletCell.PackWithCellIndex(CreativeArenaEngine.ToCellIndex(4, 5));
                CreativeCellData.UnpackWithCellIndex(packed, out int outIdx, out CreativeCellData outCell);
                Assert.AreEqual(CreativeArenaEngine.ToCellIndex(4, 5), outIdx);
                Assert.AreEqual(toiletCell, outCell);

                // 5. Ice tile, Falling tile, Volcano Geyser & Random Chaos Preset + safe respawn sampling
                Assert.IsTrue(bp.TryPlacePiece(3, 2, CreativePieceId.IceTile, 0));
                Vector3 iceWorld = CreativeArenaEngine.CellToWorld(3, 2, Vector3.zero);
                Assert.IsTrue(bp.IsPointOnIce(iceWorld, Vector3.zero));
                bp.ApplyRandomChaosPreset(new System.Random(20270101));
                Assert.Greater(bp.SolidTileCount, 17);
                Assert.GreaterOrEqual(bp.PropCount, 5);
                Vector3 safePos = bp.PickSafeSolidPosition(Vector3.zero, new System.Random(42));
                Assert.IsTrue(bp.IsPointOverSolidFloor(safePos, Vector3.zero));

                // 6. OnlineLobbyState round-trips ArenaMapType.BuilderArena & Catalan localization translates cleanly
                var lobby = new OnlineLobbyState { Mode = MatchMode.Deathmatch, MapType = ArenaMapType.BuilderArena };
                var wire = OnlineLobbyState.Deserialize(lobby.Serialize());
                Assert.AreEqual(ArenaMapType.BuilderArena, wire.MapType);

                LocalizationManager.SetLanguage(GameLanguage.Catalan, savePreference: false);
                Assert.AreEqual("ARENA CREATIVA", LocalizationManager.TranslateText("CREATIVE ARENA"));
                Assert.AreEqual("VÀTER TRAMPA", LocalizationManager.TranslateText("FLUSH TOILET"));
                Assert.AreEqual("CONSTRUEIX L'ARENA!", LocalizationManager.TranslateText("BUILD YOUR ARENA!"));
                Assert.AreEqual("PAELLA GEGANT", LocalizationManager.TranslateText("FRYING PAN"));
                Assert.AreEqual("TAULA DE BILLAR", LocalizationManager.TranslateText("POOL TABLE"));

                // 7. F-249/F-252/F-253: OnlineLobbyState round-trips FryingPan, PoolTable, SoccerArena & NukeDeskArena cleanly!
                var panWire = OnlineLobbyState.Deserialize(new OnlineLobbyState { MapType = ArenaMapType.FryingPanArena }.Serialize());
                Assert.AreEqual(ArenaMapType.FryingPanArena, panWire.MapType);
                var poolWire = OnlineLobbyState.Deserialize(new OnlineLobbyState { MapType = ArenaMapType.PoolTableArena }.Serialize());
                Assert.AreEqual(ArenaMapType.PoolTableArena, poolWire.MapType);
                var soccerWire = OnlineLobbyState.Deserialize(new OnlineLobbyState { MapType = ArenaMapType.SoccerArena }.Serialize());
                Assert.AreEqual(ArenaMapType.SoccerArena, soccerWire.MapType);
                var nukeWire = OnlineLobbyState.Deserialize(new OnlineLobbyState { MapType = ArenaMapType.NukeDeskArena }.Serialize());
                Assert.AreEqual(ArenaMapType.NukeDeskArena, nukeWire.MapType);
                Assert.AreEqual("CAMP DE FUTBOL", LocalizationManager.TranslateText("SOCCER STADIUM"));
                Assert.AreEqual("DESPATX NUCLEAR", LocalizationManager.TranslateText("NUKE DESK"));
            }
            finally
            {
                LocalizationManager.SetLanguage(GameLanguage.English, savePreference: false);
                GameModeConfig.ResetToDefaults();
            }
        }

        [Test]
        public void F250_CreativeRaceEngine_BlueprintSpotPosesPackOnlineAndLocalization_WorkCleanly()
        {
            GameModeConfig.ResetToDefaults();
            try
            {
                // 1. RaceMapType.CustomCircuit config, display name, cycling & OnlineLobbyState round-trip
                GameModeConfig.SelectExplicitMode(MatchMode.RaceMode);
                GameModeConfig.SelectExplicitRaceMap(RaceMapType.CustomCircuit);
                Assert.IsTrue(GameModeConfig.IsCustomRaceMap);
                Assert.AreEqual("CREATIVE CIRCUIT", GameModeConfig.GetRaceMapDisplayName(RaceMapType.CustomCircuit));

                var lobby = new OnlineLobbyState { Mode = MatchMode.RaceMode, RaceMapType = RaceMapType.CustomCircuit };
                var wire = OnlineLobbyState.Deserialize(lobby.Serialize());
                Assert.AreEqual(MatchMode.RaceMode, wire.Mode);
                Assert.AreEqual(RaceMapType.CustomCircuit, wire.RaceMapType);

                // 2. All 72 buildable spots lie cleanly on the track deck and stay safely clear of the Start/Finish F1 grid!
                Assert.AreEqual(22f, CreativeRaceEngine.DefaultBuildDuration, 0.01f);
                RaceCircuitEngine.ComputeStartingGridPose(0, RaceMapType.CustomCircuit, out Vector3 grid0, out _);
                for (int s = 0; s < CreativeRaceEngine.StationCount; s++)
                {
                    float p01 = CreativeRaceEngine.GetStationProgress01(s);
                    Assert.GreaterOrEqual(p01, 0.06f);
                    Assert.LessOrEqual(p01, 0.94f);
                    for (int l = 0; l < CreativeRaceEngine.LaneCount; l++)
                    {
                        CreativeRaceEngine.ComputeSpotPose(s, l, out Vector3 wp, out Quaternion wr);
                        RaceCircuitEngine.ProjectPosition(wp, p01, out float lat, RaceMapType.CustomCircuit);
                        Assert.LessOrEqual(lat, RaceCircuitEngine.TrackHalfWidth - 1.5f,
                            $"Spot ({s},{l}) must sit cleanly inside the drivable circuit width.");
                        Assert.Greater(Vector3.Distance(new Vector3(wp.x, 0f, wp.z), new Vector3(grid0.x, 0f, grid0.z)), 8.0f,
                            $"Spot ({s},{l}) must not block the Start/Finish grid!");
                        Assert.AreEqual(1f, (wr * Vector3.forward).magnitude, 0.01f);
                    }
                }

                // 3. Blueprint place, erase, Ice detection, Random Chaos preset & compact 32-bit wire packing
                var bp = new CreativeRaceEngine.CreativeRaceBlueprint();
                Assert.AreEqual(0, bp.PlacedCount);
                Assert.IsTrue(bp.TryPlace(4, 1, CreativeRacePieceId.FlushToilet));
                Assert.AreEqual(CreativeRacePieceId.FlushToilet, bp.GetSpot(4, 1));
                Assert.IsTrue(bp.TryPlace(8, 2, CreativeRacePieceId.IcePatch));
                CreativeRaceEngine.ComputeSpotPose(8, 2, out Vector3 icePos, out _);
                Assert.IsTrue(bp.IsPointOnPlacedIce(icePos));
                Assert.IsTrue(bp.TryErase(4, 1));
                Assert.AreEqual(CreativeRacePieceId.None, bp.GetSpot(4, 1));

                int spotIdx = CreativeRaceEngine.ToSpotIndex(15, 2);
                int packed = CreativeRaceEngine.PackSpotUpdate(spotIdx, CreativeRacePieceId.FlushToilet);
                CreativeRaceEngine.UnpackSpotUpdate(packed, out int outSpot, out CreativeRacePieceId outPiece);
                Assert.AreEqual(spotIdx, outSpot);
                Assert.AreEqual(CreativeRacePieceId.FlushToilet, outPiece);

                // 4. Arcade auto-dealer rotates pieces cleanly & Random preset populates rich variety
                var rng = new System.Random(20270101);
                CreativeRacePieceId cur = CreativeRacePieceId.TurboStrip;
                for (int i = 0; i < 16; i++)
                {
                    CreativeRacePieceId next = CreativeRaceEngine.PickNextArcadePiece(cur, rng);
                    Assert.AreNotEqual(cur, next);
                    cur = next;
                }
                bp.ApplyRandomChaosPreset(rng);
                Assert.GreaterOrEqual(bp.PlacedCount, 10);

                // 5. Catalan localization keys translate cleanly
                LocalizationManager.SetLanguage(GameLanguage.Catalan, savePreference: false);
                Assert.AreEqual("CIRCUIT CREATIU", LocalizationManager.TranslateText("CREATIVE CIRCUIT"));
                Assert.AreEqual("CONSTRUEIX EL CIRCUIT!", LocalizationManager.TranslateText("BUILD YOUR CIRCUIT!"));
                Assert.AreEqual("MAPA: CIRCUIT CREATIU", LocalizationManager.TranslateText("MAP: CREATIVE CIRCUIT"));
                Assert.AreEqual("CIRCUIT WIPEOUT", LocalizationManager.TranslateText("WIPEOUT CARNIVAL"));
                Assert.AreEqual("CURSA DE CUINA", LocalizationManager.TranslateText("KITCHEN CHAOS"));
                Assert.AreEqual("CIRCUIT PINBALL", LocalizationManager.TranslateText("PINBALL MADNESS"));

                // 6. F-251: Creative Arena combat camera frames ALL bottom-row players with generous bottom margin
                // even in asymmetric 3-player corner spawns (P1 bottom-left, P2 top-right, P3 top-left)!
                Vector3[] spawns3 = CreativeArenaEngine.ComputeSpawnPositions(3, Vector3.zero, 1.35f);
                Vector3[] spawns4 = CreativeArenaEngine.ComputeSpawnPositions(4, Vector3.zero, 1.35f);
                Vector3[][] cases = { spawns3, spawns4 };
                for (int c = 0; c < cases.Length; c++)
                {
                    DerbyCameraRigTarget rig = CreativeArenaEngine.ComputeCombatCameraRig(cases[c], Vector3.zero);
                    Vector3 camPos = rig.FocusPoint + rig.CameraOffset;
                    Vector3 fwd = (rig.FocusPoint - camPos).normalized;
                    Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
                    Vector3 up = Vector3.Cross(fwd, right).normalized;
                    float tanHalfV = Mathf.Tan(rig.TargetFov * 0.5f * Mathf.Deg2Rad);
                    for (int p = 0; p < cases[c].Length; p++)
                    {
                        Vector3 rel = cases[c][p] - camPos;
                        float zCam = Vector3.Dot(rel, fwd);
                        float yCam = Vector3.Dot(rel, up);
                        float ndcY = yCam / (zCam * tanHalfV);
                        Assert.GreaterOrEqual(ndcY, -0.68f,
                            $"F-251: Case {c} Player {p + 1} clipped near bottom edge (ndcY={ndcY:F3})!");
                        Assert.LessOrEqual(ndcY, 0.72f,
                            $"F-251: Case {c} Player {p + 1} clipped near top edge (ndcY={ndcY:F3})!");
                    }
                }
            }
            finally
            {
                LocalizationManager.SetLanguage(GameLanguage.English, savePreference: false);
                GameModeConfig.ResetToDefaults();
            }
        }

        [Test]
        public void F268_CrownRushActiveSlotMask_AndMultiHumanRaceCamera_WorkCleanly()
        {
            // 1. F-268 (#16): CrownRushEngine with non-contiguous active slots [true, false, true] omits phantom P2!
            var cr = new CrownRushEngine();
            cr.Initialize(3, 100, 90f, CrownRushEngine.DefaultStealCooldown, new[] { true, false, true });
            Assert.IsTrue(cr.IsSlotActive(0));
            Assert.IsFalse(cr.IsSlotActive(1));
            Assert.IsTrue(cr.IsSlotActive(2));
            Assert.IsFalse(cr.PickupLooseCrown(1), "Inactive slot 1 must not pick up crown.");
            Assert.IsTrue(cr.PickupLooseCrown(2), "Active slot 2 must pick up crown.");
            cr.Tick(1f);
            var standings = cr.GetRankedStandings();
            Assert.AreEqual(2, standings.Length, "Standings must contain ONLY the 2 active slots (no phantom P2).");
            Assert.AreEqual(2, standings[0].PlayerId);
            Assert.AreEqual(0, standings[1].PlayerId);

            // 2. F-268 (#20): In 2+ human Race Mode, a dead-last AI bot 110m behind must NOT zoom human friends to 128m!
            var humans = new System.Collections.Generic.List<Vector3> { new Vector3(-8f, 1f, -44f), new Vector3(8f, 1f, -44f) };
            var withFarBot = new System.Collections.Generic.List<Vector3> { new Vector3(-8f, 1f, -44f), new Vector3(8f, 1f, -44f), new Vector3(0f, 1f, 70f) };
            var rigMultiHuman = RaceCircuitEngine.ComputeRaceCameraRig(withFarBot, humans);
            Assert.Less(rigMultiHuman.CameraOffset.y, 55f,
                $"F-268 (#20): Lagging CPU bot 114m away must NOT pull 2-human Race camera to max altitude (got {rigMultiHuman.CameraOffset.y:F1}m).");
            Assert.AreEqual(0f, rigMultiHuman.FocusPoint.x, 0.5f);
            Assert.AreEqual(-44f, rigMultiHuman.FocusPoint.z, 0.5f);
        }

        [Test]
        public void F269_TournamentSetSlotCpu_AndScrapResultStatsZeroBloat_WorkCleanly()
        {
            // 1. F-269 (#10): SetSlotCpu persists across OnlineTournamentSyncPacket serialization and Round 2!
            var eng = new TournamentEngine(
                totalRounds: 3,
                cupPreset: TournamentCupPreset.AllModesGrandPrix,
                activeSlots: new[] { true, true, false, false },
                isCpu: new[] { false, false, false, false },
                names: new[] { "Host", "Client2", "P3", "P4" });
            Assert.IsFalse(eng.IsSlotCpu(1));
            eng.SetSlotCpu(1, true);
            Assert.IsTrue(eng.IsSlotCpu(1), "F-269 (#10): Disconnected slot 1 must become CPU immediately.");
            Assert.AreEqual("CPU 2", eng.GetSlotName(1));

            byte[] syncBytes = eng.BuildNetworkPacket().Serialize();
            Assert.IsTrue(OnlineTournamentSyncPacket.TryDeserialize(syncBytes, out OnlineTournamentSyncPacket pkt));
            TournamentEngine mirrored = TournamentEngine.FromNetworkPacket(pkt);
            Assert.IsTrue(mirrored.IsSlotCpu(1), "F-269 (#10): CPU flag must survive Tournament network sync.");
            Assert.IsFalse(mirrored.RecordRoundPlacements(new[] { 0, 1 }));
            Assert.IsTrue(mirrored.AdvanceToNextRound(out _));
            Assert.IsTrue(mirrored.IsSlotCpu(1), "F-269 (#10): Disconnected slot must stay CPU in Round 2!");

            // 2. F-269 (#17): ScrapStatePacket carries TotalKills & TotalScrapEarned on Victory/Defeat in exact 80B!
            var state = new ScrapStatePacket
            {
                Sequence = 99,
                Phase = ScrapPhase.Victory,
                Wave = 5,
                Objective = ScrapObjective.Boss,
                Difficulty = ScrapDifficulty.Normal,
                ObjectiveProgressA = 47,
                ObjectiveProgressB = 615,
                ReactorHp = 780,
                ReactorMaxHp = 1000
            };
            byte[] raw = state.Serialize();
            Assert.AreEqual(ScrapStatePacket.ExactByteSize, raw.Length, "F-269 (#17): Must preserve exact 80B ScrapStatePacket size.");
            Assert.IsTrue(ScrapStatePacket.TryDeserialize(raw, out ScrapStatePacket roundTrip));
            Assert.AreEqual(ScrapPhase.Victory, roundTrip.Phase);
            Assert.AreEqual((ushort)47, roundTrip.ObjectiveProgressA, "F-269 (#17): TotalKills round-trips via ObjectiveProgressA.");
            Assert.AreEqual((ushort)615, roundTrip.ObjectiveProgressB, "F-269 (#17): TotalScrapEarned round-trips via ObjectiveProgressB.");
        }

        [Test]
        public void F271_RaceArcadeThrill_DriftTurboSlipstreamAndInwardSafeObstacles_WorkCleanly()
        {
            // 1. 3-tier Mario-Kart Drift Mini-Turbo progression
            Assert.AreEqual(0, RaceCircuitEngine.ComputeDriftMiniTurboTier(0.20f));
            Assert.AreEqual(1, RaceCircuitEngine.ComputeDriftMiniTurboTier(0.55f));
            Assert.AreEqual(2, RaceCircuitEngine.ComputeDriftMiniTurboTier(1.25f));
            Assert.AreEqual(3, RaceCircuitEngine.ComputeDriftMiniTurboTier(2.10f));

            RaceCircuitEngine.GetDriftTurboBurst(1, out float m1, out float d1);
            RaceCircuitEngine.GetDriftTurboBurst(2, out float m2, out float d2);
            RaceCircuitEngine.GetDriftTurboBurst(3, out float m3, out float d3);
            Assert.Less(m1, m2);
            Assert.Less(m2, m3);
            Assert.Less(d1, d2);
            Assert.Less(d2, d3);

            // 2. Slipstream cone detection directly behind rival ahead
            Assert.IsTrue(RaceCircuitEngine.IsCarInSlipstream(Vector3.zero, Vector3.forward, new Vector3(1.5f, 0f, 12f)));
            Assert.IsFalse(RaceCircuitEngine.IsCarInSlipstream(Vector3.zero, Vector3.forward, new Vector3(12f, 0f, 2f)));
            Assert.IsFalse(RaceCircuitEngine.IsCarInSlipstream(Vector3.zero, Vector3.forward, new Vector3(0f, 0f, -10f)));

            // 3. Risk-reward obstacle velocity preserves forward momentum AND redirects outer-edge bumps safely inward!
            Vector3 edgeOut = RaceCircuitEngine.ComputeRiskRewardObstacleVelocity(
                currentVelocity: new Vector3(0f, 0f, 28f),
                trackForward: Vector3.forward,
                trackRight: Vector3.right,
                signedLateralOffset: 9.0f, // near right outer curb of 11.2m wide road
                trackHalfWidth: 11.2f,
                rawPushDir: Vector3.right, // trying to push car OFF the right cliff!
                lateralKickSpeed: 9.0f,
                forwardBonusSpeed: 6.0f);
            Assert.GreaterOrEqual(edgeOut.z, 25f, "F-271: Obstacle contact must preserve forward racing momentum + bonus!");
            Assert.Less(edgeOut.x, 0f, "F-271: Near outer right curb, obstacle kick must redirect safely INWARD (never cheap cliff yeet)!");
        }
    }
}
