using System;
using System.Collections.Generic;

namespace MotorBrawl.Core
{
    /// <summary>
    /// Pure deterministic rule engine for Hot Potato mode.
    /// Handles random bomb assignment, collision passing with bounce cooldown,
    /// fall-respawn retention, bomb detonation (eliminate or lose life), and win detection.
    /// </summary>
    public class HotPotatoEngine
    {
        public int PlayerCount { get; private set; }
        public HotPotatoExplosionRule ExplosionRule { get; private set; }
        public float BombDuration { get; private set; }
        public float PassCooldownDuration { get; private set; }

        public int BombHolderId { get; private set; } = -1;
        public float BombTimeRemaining { get; private set; }
        public float PassCooldownRemaining { get; private set; }
        public bool RoundFinished { get; private set; }
        public int WinnerId { get; private set; } = -1;

        private bool[] _alive;
        private int[] _lives;
        private System.Random _rng;

        public event Action<int, float> OnBombAssigned;
        public event Action<int, int> OnBombPassed;
        public event Action<int, bool, int> OnBombExploded; // holderId, eliminated, remainingLives
        public event Action<int> OnWinnerDetermined;

        public void Initialize(
            int playerCount,
            int startingLives,
            HotPotatoExplosionRule rule,
            float bombDuration,
            float passCooldown,
            int? seed = null)
        {
            if (playerCount < 2)
                throw new ArgumentOutOfRangeException(nameof(playerCount), "Hot Potato requires at least 2 players.");

            PlayerCount = playerCount;
            ExplosionRule = rule;
            BombDuration = (!float.IsNaN(bombDuration) && !float.IsInfinity(bombDuration) && bombDuration > 0f) ? bombDuration : GameModeConfig.DefaultBombDuration;
            PassCooldownDuration = (!float.IsNaN(passCooldown) && !float.IsInfinity(passCooldown) && passCooldown >= 0f) ? passCooldown : GameModeConfig.DefaultPassCooldown;

            _alive = new bool[playerCount];
            _lives = new int[playerCount];
            int clampedLives = Math.Max(1, startingLives);
            for (int i = 0; i < playerCount; i++)
            {
                _alive[i] = true;
                _lives[i] = clampedLives;
            }

            _rng = seed.HasValue ? new System.Random(seed.Value) : new System.Random();
            BombHolderId = -1;
            BombTimeRemaining = 0f;
            PassCooldownRemaining = 0f;
            RoundFinished = false;
            WinnerId = -1;
        }

        public bool IsPlayerAlive(int playerId)
        {
            return playerId >= 0 && playerId < PlayerCount && _alive[playerId];
        }

        public int GetPlayerLives(int playerId)
        {
            if (playerId < 0 || playerId >= PlayerCount) return 0;
            return _lives[playerId];
        }

        public int GetAliveCount()
        {
            int count = 0;
            for (int i = 0; i < PlayerCount; i++)
            {
                if (_alive[i]) count++;
            }
            return count;
        }

        public int StartNewBomb(int? forcedHolderId = null)
        {
            if (RoundFinished) return -1;

            List<int> aliveIds = new List<int>(PlayerCount);
            for (int i = 0; i < PlayerCount; i++)
            {
                if (_alive[i]) aliveIds.Add(i);
            }

            if (aliveIds.Count <= 1)
            {
                FinishRound(aliveIds.Count == 1 ? aliveIds[0] : 0);
                return -1;
            }

            int chosen;
            if (forcedHolderId.HasValue && IsPlayerAlive(forcedHolderId.Value))
            {
                chosen = forcedHolderId.Value;
            }
            else
            {
                chosen = aliveIds[_rng.Next(aliveIds.Count)];
            }

            BombHolderId = chosen;
            BombTimeRemaining = BombDuration;
            PassCooldownRemaining = 0f;
            OnBombAssigned?.Invoke(BombHolderId, BombTimeRemaining);
            return BombHolderId;
        }

        /// <summary>
        /// Attempts to pass the bomb when two cars collide. Order of arguments does not matter.
        /// Enforces the short pass cooldown so the bomb cannot bounce straight back.
        /// </summary>
        public bool TryPassOnCollision(int playerA, int playerB)
        {
            if (RoundFinished || BombHolderId < 0) return false;
            if (playerA == playerB) return false;
            if (!IsPlayerAlive(playerA) || !IsPlayerAlive(playerB)) return false;
            if (PassCooldownRemaining > 0f) return false;

            if (playerA == BombHolderId)
            {
                return TransferBomb(playerA, playerB);
            }
            if (playerB == BombHolderId)
            {
                return TransferBomb(playerB, playerA);
            }
            return false;
        }

        private bool TransferBomb(int fromPlayerId, int toPlayerId)
        {
            BombHolderId = toPlayerId;
            PassCooldownRemaining = PassCooldownDuration;
            OnBombPassed?.Invoke(fromPlayerId, toPlayerId);
            return true;
        }

        /// <summary>
        /// Called when a player falls off the map in Hot Potato.
        /// Falling never removes the bomb and never deducts lives (infinite respawns until detonation).
        /// Returns true if this player still holds the bomb after respawning.
        /// </summary>
        public bool HandleFallRespawn(int playerId)
        {
            // Intentionally keep BombHolderId and _lives unchanged.
            return !RoundFinished && playerId == BombHolderId;
        }

        /// <summary>
        /// Advances bomb timer and pass cooldown. Detonates when timer hits 0.
        /// </summary>
        public void Tick(float deltaTime)
        {
            if (RoundFinished || BombHolderId < 0 || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime <= 0f) return;

            if (PassCooldownRemaining > 0f)
            {
                PassCooldownRemaining = Math.Max(0f, PassCooldownRemaining - deltaTime);
            }

            BombTimeRemaining -= deltaTime;
            if (BombTimeRemaining <= 0f)
            {
                BombTimeRemaining = 0f;
                DetonateOnHolder();
            }
        }

        private void DetonateOnHolder()
        {
            int explodedHolder = BombHolderId;
            BombHolderId = -1;

            bool eliminated;
            if (ExplosionRule == HotPotatoExplosionRule.EliminateHolder)
            {
                _lives[explodedHolder] = 0;
                _alive[explodedHolder] = false;
                eliminated = true;
            }
            else
            {
                _lives[explodedHolder] = Math.Max(0, _lives[explodedHolder] - 1);
                eliminated = _lives[explodedHolder] <= 0;
                if (eliminated)
                {
                    _alive[explodedHolder] = false;
                }
            }

            OnBombExploded?.Invoke(explodedHolder, eliminated, _lives[explodedHolder]);

            int aliveCount = GetAliveCount();
            if (aliveCount <= 1)
            {
                int winner = -1;
                for (int i = 0; i < PlayerCount; i++)
                {
                    if (_alive[i])
                    {
                        winner = i;
                        break;
                    }
                }
                FinishRound(winner >= 0 ? winner : explodedHolder);
            }
            else
            {
                StartNewBomb();
            }
        }

        private void FinishRound(int winnerId)
        {
            RoundFinished = true;
            WinnerId = winnerId;
            BombHolderId = -1;
            BombTimeRemaining = 0f;
            OnWinnerDetermined?.Invoke(WinnerId);
        }
    }
}
