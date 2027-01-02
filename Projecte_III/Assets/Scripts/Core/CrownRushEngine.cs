using System;
using System.Collections.Generic;
using UnityEngine;

namespace MotorBrawl.Core
{
    public struct CrownRushStanding
    {
        public int PlayerId;
        public int Score;
        public int Steals;
        public int KoBounties;
        public float HoldSeconds;
        public bool IsCrownHolder;
    }

    public struct CrownRushScoreEvent
    {
        public int PlayerId;
        public int Points;
        public string Reason;
        public bool IsDoublePoints;
    }

    /// <summary>
    /// Pure deterministic gameplay state machine for Crown Rush competitive mode.
    /// Zero Unity scene dependencies so all rules can be unit-tested in EditMode.
    /// </summary>
    public class CrownRushEngine
    {
        public const float DefaultMatchDuration = 150f;
        public const int DefaultTargetScore = 150;
        public const float FinalSprintThresholdSeconds = 30f;
        public const float CrownHoldPointsPerSecond = 4f;
        public const int StealBonusPoints = 8;
        public const int KoBountyPoints = 12;
        public const float DefaultStealCooldown = 0.55f;
        public const float ThirdPartyStealGrace = 0.18f;
        public const float LastAttackerWindowSeconds = 4.0f;

        private float[] _scoresFloat;
        private int[] _displayedScores;
        private int[] _steals;
        private int[] _koBounties;
        private float[] _holdSeconds;
        private int[] _lastAttackerId;
        private float[] _lastAttackerTimestamp;
        private bool[] _activeSlots;

        public bool IsSlotActive(int playerId)
        {
            if (playerId < 0 || playerId >= PlayerCount) return false;
            return _activeSlots == null || playerId >= _activeSlots.Length || _activeSlots[playerId];
        }
        private int _lastCrownDonorId = -1;
        private float _lastStealElapsed = -999f;

        public int PlayerCount { get; private set; }
        public int TargetScore { get; private set; }
        public float MatchDuration { get; private set; }
        public float TimeRemaining { get; private set; }
        public float ElapsedTime { get; private set; }
        public float StealCooldownDuration { get; private set; }
        public float StealCooldownRemaining { get; private set; }

        public int CrownHolderId { get; private set; } = -1;
        public bool IsCrownLoose => CrownHolderId < 0;
        public bool IsFinalSprint { get; private set; }
        public bool IsOvertime { get; private set; }
        public bool MatchFinished { get; private set; }
        public int WinnerId { get; private set; } = -1;
        public int PointMultiplier => (IsFinalSprint || IsOvertime) ? 2 : 1;

        public event Action<int> OnCrownPickedUp;
        public event Action<int, int, int> OnCrownStolen; // fromId, toId, bonusPoints
        public event Action<int> OnCrownDropped;          // droppedById
        public event Action<CrownRushScoreEvent> OnScorePopup;
        public event Action OnFinalSprintStarted;
        public event Action OnOvertimeStarted;
        public event Action<int, CrownRushStanding[]> OnWinnerDetermined;

        public void Initialize(
            int playerCount,
            int targetScore = DefaultTargetScore,
            float matchDuration = DefaultMatchDuration,
            float stealCooldown = DefaultStealCooldown,
            bool[] activeSlots = null)
        {
            PlayerCount = Mathf.Clamp(playerCount, 2, 4);
            _activeSlots = new bool[PlayerCount];
            for (int i = 0; i < PlayerCount; i++)
                _activeSlots[i] = activeSlots == null || i >= activeSlots.Length || activeSlots[i];
            TargetScore = Mathf.Clamp(targetScore, 25, 1000);
            float safeMatchDur = (float.IsNaN(matchDuration) || float.IsInfinity(matchDuration)) ? DefaultMatchDuration : matchDuration;
            MatchDuration = Mathf.Clamp(safeMatchDur, 20f, 360f);
            TimeRemaining = MatchDuration;
            ElapsedTime = 0f;
            float safeStealCd = (float.IsNaN(stealCooldown) || float.IsInfinity(stealCooldown)) ? DefaultStealCooldown : stealCooldown;
            StealCooldownDuration = Mathf.Clamp(safeStealCd, 0.1f, 3f);
            StealCooldownRemaining = 0f;

            _scoresFloat = new float[PlayerCount];
            _displayedScores = new int[PlayerCount];
            _steals = new int[PlayerCount];
            _koBounties = new int[PlayerCount];
            _holdSeconds = new float[PlayerCount];
            _lastAttackerId = new int[PlayerCount];
            _lastAttackerTimestamp = new float[PlayerCount];
            for (int i = 0; i < PlayerCount; i++)
            {
                _lastAttackerId[i] = -1;
                _lastAttackerTimestamp[i] = -999f;
            }

            CrownHolderId = -1;
            _lastCrownDonorId = -1;
            _lastStealElapsed = -999f;
            IsFinalSprint = false;
            IsOvertime = false;
            MatchFinished = false;
            WinnerId = -1;
        }

        public int GetScore(int playerId)
        {
            if (_displayedScores == null || playerId < 0 || playerId >= PlayerCount) return 0;
            return _displayedScores[playerId];
        }

        public int GetSteals(int playerId)
        {
            if (_steals == null || playerId < 0 || playerId >= PlayerCount) return 0;
            return _steals[playerId];
        }

        public int GetKoBounties(int playerId)
        {
            if (_koBounties == null || playerId < 0 || playerId >= PlayerCount) return 0;
            return _koBounties[playerId];
        }

        public float GetHoldSeconds(int playerId)
        {
            if (_holdSeconds == null || playerId < 0 || playerId >= PlayerCount) return 0f;
            return _holdSeconds[playerId];
        }

        public int GetLeadingPlayerId()
        {
            if (PlayerCount <= 0) return 0;
            CrownRushStanding[] standings = GetRankedStandings();
            return standings.Length > 0 ? standings[0].PlayerId : 0;
        }

        public void Tick(float dt)
        {
            if (MatchFinished || float.IsNaN(dt) || float.IsInfinity(dt) || dt <= 0f || _scoresFloat == null) return;

            ElapsedTime += dt;

            if (StealCooldownRemaining > 0f)
                StealCooldownRemaining = Mathf.Max(0f, StealCooldownRemaining - dt);

            if (!IsOvertime)
            {
                TimeRemaining = Mathf.Max(0f, TimeRemaining - dt);
                if (!IsFinalSprint && TimeRemaining <= FinalSprintThresholdSeconds)
                {
                    IsFinalSprint = true;
                    OnFinalSprintStarted?.Invoke();
                }
            }

            // Crown holder earns continuous points every second (2X during Final 20s / Overtime!)
            if (CrownHolderId >= 0 && CrownHolderId < PlayerCount)
            {
                _holdSeconds[CrownHolderId] += dt;
                float gain = CrownHoldPointsPerSecond * PointMultiplier * dt;
                AddFloatScore(CrownHolderId, gain);
                if (CheckWinCondition()) return;
            }

            // Clock expiration check
            if (!IsOvertime && TimeRemaining <= 0f)
            {
                if (HasClearLeader(out int leaderId))
                {
                    FinishMatch(leaderId);
                }
                else
                {
                    IsOvertime = true;
                    IsFinalSprint = true;
                    OnOvertimeStarted?.Invoke();
                }
            }
            else if (IsOvertime && HasClearLeader(out int otLeader))
            {
                FinishMatch(otLeader);
            }
        }

        public bool PickupLooseCrown(int playerId)
        {
            if (MatchFinished || !IsValidPlayer(playerId) || !IsCrownLoose)
                return false;

            CrownHolderId = playerId;
            _lastCrownDonorId = -1;
            _lastStealElapsed = ElapsedTime;
            StealCooldownRemaining = StealCooldownDuration;
            OnCrownPickedUp?.Invoke(playerId);
            return true;
        }

        public void RecordAttack(int attackerId, int victimId)
        {
            if (MatchFinished || !IsValidPlayer(attackerId) || !IsValidPlayer(victimId) || attackerId == victimId)
                return;

            _lastAttackerId[victimId] = attackerId;
            _lastAttackerTimestamp[victimId] = ElapsedTime;
        }

        public bool TryStealOnCollision(int playerA, int playerB)
        {
            if (MatchFinished || !IsValidPlayer(playerA) || !IsValidPlayer(playerB) || playerA == playerB)
                return false;

            // Always record mutual combat contact for recent KO bounty credit
            _lastAttackerId[playerA] = playerB;
            _lastAttackerTimestamp[playerA] = ElapsedTime;
            _lastAttackerId[playerB] = playerA;
            _lastAttackerTimestamp[playerB] = ElapsedTime;

            if (CrownHolderId < 0)
                return false;

            int thiefId;
            int oldHolderId;
            if (CrownHolderId == playerA)
            {
                oldHolderId = playerA;
                thiefId = playerB;
            }
            else if (CrownHolderId == playerB)
            {
                oldHolderId = playerB;
                thiefId = playerA;
            }
            else
            {
                return false;
            }

            if (StealCooldownRemaining > 0f)
            {
                // F-228: Prevent instant ping-pong back to the previous holder (and initial pickup grace),
                // while allowing a third challenger to steal cleanly after a brief 0.18s anti-bounce grace!
                bool isThirdPartyAllowed = _lastCrownDonorId >= 0
                    && thiefId != _lastCrownDonorId
                    && (ElapsedTime - _lastStealElapsed) >= ThirdPartyStealGrace;
                if (!isThirdPartyAllowed)
                    return false;
            }

            CrownHolderId = thiefId;
            _lastCrownDonorId = oldHolderId;
            _lastStealElapsed = ElapsedTime;
            StealCooldownRemaining = StealCooldownDuration;
            _steals[thiefId]++;

            int bonus = StealBonusPoints * PointMultiplier;
            AddFloatScore(thiefId, bonus);

            OnCrownStolen?.Invoke(oldHolderId, thiefId, bonus);
            OnScorePopup?.Invoke(new CrownRushScoreEvent
            {
                PlayerId = thiefId,
                Points = bonus,
                Reason = "CROWN STEAL!",
                IsDoublePoints = PointMultiplier > 1
            });

            CheckWinCondition();
            return true;
        }

        /// <summary>
        /// Handles a player falling off the map or exiting camera bounds.
        /// If they held the Crown, it drops back onto the road; if a rival recently hit them,
        /// that rival earns a KO Bounty!
        /// Returns true if the Crown was dropped.
        /// </summary>
        public bool HandleFallOrKO(int victimId)
        {
            if (MatchFinished || !IsValidPlayer(victimId))
                return false;

            bool droppedCrown = false;
            if (CrownHolderId == victimId)
            {
                CrownHolderId = -1;
                _lastCrownDonorId = -1;
                StealCooldownRemaining = 0f;
                droppedCrown = true;
                OnCrownDropped?.Invoke(victimId);
            }

            int attacker = _lastAttackerId[victimId];
            float hitAge = ElapsedTime - _lastAttackerTimestamp[victimId];
            if (IsValidPlayer(attacker) && attacker != victimId && hitAge <= LastAttackerWindowSeconds)
            {
                _lastAttackerId[victimId] = -1;
                _koBounties[attacker]++;

                int bounty = KoBountyPoints * PointMultiplier;
                AddFloatScore(attacker, bounty);

                OnScorePopup?.Invoke(new CrownRushScoreEvent
                {
                    PlayerId = attacker,
                    Points = bounty,
                    Reason = droppedCrown ? "CROWN KO BOUNTY!" : "KO BOUNTY!",
                    IsDoublePoints = PointMultiplier > 1
                });

                CheckWinCondition();
            }

            return droppedCrown;
        }

        public CrownRushStanding[] GetRankedStandings()
        {
            var list = new List<CrownRushStanding>(PlayerCount);
            for (int i = 0; i < PlayerCount; i++)
            {
                if (!IsSlotActive(i)) continue;
                list.Add(new CrownRushStanding
                {
                    PlayerId = i,
                    Score = _displayedScores[i],
                    Steals = _steals[i],
                    KoBounties = _koBounties[i],
                    HoldSeconds = _holdSeconds[i],
                    IsCrownHolder = CrownHolderId == i
                });
            }

            list.Sort((a, b) =>
            {
                int cmp = b.Score.CompareTo(a.Score);
                if (cmp != 0) return cmp;
                cmp = b.Steals.CompareTo(a.Steals);
                if (cmp != 0) return cmp;
                cmp = b.KoBounties.CompareTo(a.KoBounties);
                if (cmp != 0) return cmp;
                cmp = b.HoldSeconds.CompareTo(a.HoldSeconds);
                if (cmp != 0) return cmp;
                return a.PlayerId.CompareTo(b.PlayerId);
            });

            return list.ToArray();
        }

        public int GetPlacement(int playerId)
        {
            CrownRushStanding[] standings = GetRankedStandings();
            for (int i = 0; i < standings.Length; i++)
            {
                if (standings[i].PlayerId == playerId)
                    return i;
            }
            return standings.Length - 1;
        }

        private void AddFloatScore(int playerId, float delta)
        {
            _scoresFloat[playerId] += delta;
            _displayedScores[playerId] = Mathf.FloorToInt(_scoresFloat[playerId] + 0.0001f);
        }

        private bool CheckWinCondition()
        {
            if (MatchFinished) return true;

            for (int i = 0; i < PlayerCount; i++)
            {
                if (!IsSlotActive(i)) continue;
                if (_displayedScores[i] >= TargetScore)
                {
                    FinishMatch(i);
                    return true;
                }
            }

            if (IsOvertime && HasClearLeader(out int otLeader))
            {
                FinishMatch(otLeader);
                return true;
            }

            return false;
        }

        private bool HasClearLeader(out int leaderId)
        {
            leaderId = -1;
            int bestScore = -1;
            int countAtBest = 0;

            for (int i = 0; i < PlayerCount; i++)
            {
                if (!IsSlotActive(i)) continue;
                int s = _displayedScores[i];
                if (s > bestScore)
                {
                    bestScore = s;
                    leaderId = i;
                    countAtBest = 1;
                }
                else if (s == bestScore)
                {
                    countAtBest++;
                }
            }

            return countAtBest == 1 && leaderId >= 0;
        }

        private void FinishMatch(int winnerId)
        {
            if (MatchFinished) return;
            MatchFinished = true;
            WinnerId = winnerId;
            OnWinnerDetermined?.Invoke(winnerId, GetRankedStandings());
        }

        private bool IsValidPlayer(int playerId)
        {
            return _scoresFloat != null && playerId >= 0 && playerId < PlayerCount && IsSlotActive(playerId);
        }
    }
}
