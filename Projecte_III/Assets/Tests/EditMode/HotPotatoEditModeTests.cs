using MotorBrawl.Core;
using NUnit.Framework;

namespace MotorBrawl.Tests.EditMode
{
    public class HotPotatoEditModeTests
    {
        [Test]
        public void BombPassing_TransfersOnCollision_AndEnforcesCooldown()
        {
            var engine = new HotPotatoEngine();
            engine.Initialize(4, 1, HotPotatoExplosionRule.EliminateHolder, bombDuration: 15f, passCooldown: 0.75f, seed: 42);
            engine.StartNewBomb(forcedHolderId: 0);

            Assert.AreEqual(0, engine.BombHolderId);

            // Collision between non-holders does nothing
            Assert.IsFalse(engine.TryPassOnCollision(1, 2));
            Assert.AreEqual(0, engine.BombHolderId);

            // Player 0 rams Player 2 -> bomb passes to 2
            Assert.IsTrue(engine.TryPassOnCollision(0, 2));
            Assert.AreEqual(2, engine.BombHolderId);
            Assert.Greater(engine.PassCooldownRemaining, 0f);

            // Immediate bounce back during cooldown is blocked
            engine.Tick(0.25f);
            Assert.IsFalse(engine.TryPassOnCollision(2, 0), "Immediate pass-back should be blocked during cooldown.");
            Assert.AreEqual(2, engine.BombHolderId);

            // Once cooldown expires, passing works again (argument order agnostic)
            engine.Tick(0.6f);
            Assert.AreEqual(0f, engine.PassCooldownRemaining, 0.001f);
            Assert.IsTrue(engine.TryPassOnCollision(0, 2), "Passing should work after cooldown expires.");
            Assert.AreEqual(0, engine.BombHolderId);
        }

        [Test]
        public void FallingOffMap_KeepsBombAndDoesNotLoseLives()
        {
            var engine = new HotPotatoEngine();
            engine.Initialize(4, 3, HotPotatoExplosionRule.LoseLife, bombDuration: 12f, passCooldown: 0.5f, seed: 7);
            engine.StartNewBomb(forcedHolderId: 1);

            bool stillHolder = engine.HandleFallRespawn(1);

            Assert.IsTrue(stillHolder, "Holder should keep bomb after falling off the map.");
            Assert.AreEqual(1, engine.BombHolderId);
            Assert.AreEqual(3, engine.GetPlayerLives(1), "Falling in Hot Potato should not deduct lives.");
            Assert.IsTrue(engine.IsPlayerAlive(1));

            // Non-holder falling does not steal or disturb the bomb
            Assert.IsFalse(engine.HandleFallRespawn(3));
            Assert.AreEqual(1, engine.BombHolderId);
        }

        [Test]
        public void Detonation_EliminateHolderRule_EliminatesAndStartsNextBombUntilWinner()
        {
            var engine = new HotPotatoEngine();
            engine.Initialize(3, 1, HotPotatoExplosionRule.EliminateHolder, bombDuration: 10f, passCooldown: 0.5f, seed: 123);
            engine.StartNewBomb(forcedHolderId: 0);

            int explodedCount = 0;
            engine.OnBombExploded += (id, eliminated, remLives) =>
            {
                explodedCount++;
                Assert.IsTrue(eliminated);
                Assert.AreEqual(0, remLives);
            };

            // First detonation eliminates player 0 and spawns bomb on one of {1, 2}
            engine.Tick(10.1f);
            Assert.AreEqual(1, explodedCount);
            Assert.IsFalse(engine.IsPlayerAlive(0));
            Assert.IsFalse(engine.RoundFinished);
            Assert.IsTrue(engine.BombHolderId == 1 || engine.BombHolderId == 2);
            Assert.AreEqual(10f, engine.BombTimeRemaining, 0.01f);

            int secondHolder = engine.BombHolderId;
            int expectedWinner = secondHolder == 1 ? 2 : 1;

            // Second detonation eliminates secondHolder -> expectedWinner wins
            engine.Tick(10.1f);
            Assert.AreEqual(2, explodedCount);
            Assert.IsTrue(engine.RoundFinished);
            Assert.AreEqual(expectedWinner, engine.WinnerId);
            Assert.AreEqual(-1, engine.BombHolderId);
        }

        [Test]
        public void Detonation_LoseLifeRule_DeductsOneLifeAndEliminatesAtZero()
        {
            var engine = new HotPotatoEngine();
            engine.Initialize(2, 2, HotPotatoExplosionRule.LoseLife, bombDuration: 5f, passCooldown: 0.5f, seed: 99);
            engine.StartNewBomb(forcedHolderId: 0);

            // Boom 1: Player 0 drops from 2 -> 1 life, NOT eliminated
            engine.Tick(5.1f);
            Assert.AreEqual(1, engine.GetPlayerLives(0));
            Assert.IsTrue(engine.IsPlayerAlive(0));
            Assert.IsFalse(engine.RoundFinished);

            // Force bomb onto Player 0 if needed via collision after cooldown
            if (engine.BombHolderId == 1)
            {
                Assert.IsTrue(engine.TryPassOnCollision(1, 0));
            }
            Assert.AreEqual(0, engine.BombHolderId);

            // Boom 2: Player 0 drops from 1 -> 0 lives, eliminated, Player 1 wins
            engine.Tick(5.1f);
            Assert.AreEqual(0, engine.GetPlayerLives(0));
            Assert.IsFalse(engine.IsPlayerAlive(0));
            Assert.IsTrue(engine.RoundFinished);
            Assert.AreEqual(1, engine.WinnerId);
        }
    }
}
