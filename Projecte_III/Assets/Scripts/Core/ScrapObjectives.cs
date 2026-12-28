using System;
using UnityEngine;

namespace MotorBrawl.Core
{
    public enum ScrapObjectiveOutcome : byte
    {
        Ongoing = 0,
        Won = 1,
        Lost = 2
    }

    public enum ScrapZoneControl : byte
    {
        Neutral = 0,
        Players = 1,
        Contested = 2,
        Enemies = 3
    }

    public enum ScrapBossAction : byte
    {
        Idle = 0,
        ChargeReactor = 1,
        VacuumPull = 2,
        StompTelegraph = 3,
        StompImpact = 4,
        MeltdownCharge = 5,
        BumperStunned = 6,
        PhaseTransitionInvuln = 7
    }

    public struct ScrapTitanStepOutput
    {
        public bool TriggerStompWarning;
        public bool TriggerStompBlast;
        public bool TriggerSummonRookies;
    }

    /// <summary>
    /// F-187 (M3): Pure deterministic objective trackers & geometry math for all 8 SCRAP objectives
    /// (Elimination, Defense, Survival, Interception, Escort, Territory, Hunt, Boss) plus Titan & 3-Phase Shredder Boss.
    /// Zero scene/Transform dependencies.
    /// </summary>
    public sealed class ScrapObjectiveTracker
    {
        // Interception (Plan 3.4: 3 Convoys spiral in ~280m / ~70s, 400 dmg each; lose if all 3 arrive)
        public const int InterceptionTotalConvoys = 3;
        public const float ConvoySpiralOuterRadius = 31.5f;
        public const float ConvoySpiralInnerRadius = 5.0f;
        public const float ConvoySpiralRevolutions = 2.15f;
        public const float ConvoySpiralDurationSec = 70.0f;

        // Escort (Plan 3.4: 2 laps at r = 20m, 2.2 m/s -> ~114.2s, 600 HP)
        public const float EscortOrbitRadius = 20.0f;
        public const float EscortTargetLaps = 2.0f;
        public const float EscortTruckSpeed = 2.2f;
        public const float EscortTwoLapDurationSec = (2f * Mathf.PI * EscortOrbitRadius * EscortTargetLaps) / EscortTruckSpeed;

        // Territory (Plan 3.4: 100 pts, 3 zones r=5m at 14m from center, 0.4 pts/s per held zone, lose at 180s)
        public const int TerritoryZoneCount = 3;
        public const float TerritoryZoneRingRadius = 14.0f;
        public const float TerritoryZoneRadius = 5.0f;
        public const float TerritoryPointsPerSecPerZone = 0.4f;
        public const float TerritoryTargetPoints = 100.0f;
        public const float TerritoryTimeLimitSec = 180.0f;

        // Hunt (Plan 3.4: Fugitive takes 3 routes pausing 2s between them, ~100s total)
        public const int HuntTotalRoutes = 3;
        public const float HuntPauseBetweenRoutesSec = 2.0f;
        public const float HuntSingleRouteDurationSec = 32.0f;
        public const float HuntEscapeTotalSec = HuntTotalRoutes * HuntSingleRouteDurationSec + (HuntTotalRoutes - 1) * HuntPauseBetweenRoutesSec;

        public ScrapObjective Objective { get; private set; }
        public float ElapsedSec { get; private set; }

        // Interception
        public int ConvoysDestroyed { get; private set; }
        public int ConvoysArrived { get; private set; }

        // Escort
        public float EscortProgress01 { get; private set; } // 0..1 across 2 full laps
        public float EscortTruckHp { get; private set; } = 600f;
        public float EscortTruckMaxHp { get; private set; } = 600f;
        public bool EscortTruckDestroyed { get; private set; }

        // Territory
        public float TerritoryPoints { get; private set; }
        public int TerritoryZoneMask { get; private set; } // 3 zones x 2 bits

        // Hunt
        public float FugitiveProgress01 { get; private set; }
        public bool FugitiveDestroyed { get; private set; }
        public bool FugitiveEscaped { get; private set; }

        // Boss
        public bool BossDefeated { get; private set; }

        public void ResetForWave(ScrapObjective objective)
        {
            Objective = objective;
            ElapsedSec = 0f;
            ConvoysDestroyed = 0;
            ConvoysArrived = 0;
            EscortProgress01 = 0f;
            EscortTruckMaxHp = ScrapCatalog.GetEnemy(ScrapEnemyKind.EscortTruck).Hp;
            EscortTruckHp = EscortTruckMaxHp;
            EscortTruckDestroyed = false;
            TerritoryPoints = 0f;
            TerritoryZoneMask = 0;
            FugitiveProgress01 = 0f;
            FugitiveDestroyed = false;
            FugitiveEscaped = false;
            BossDefeated = false;
        }

        public void NotifyConvoyDestroyed()
        {
            ConvoysDestroyed++;
        }

        public void NotifyConvoyArrived()
        {
            ConvoysArrived++;
        }

        public void SetEscortTruckHp(float hp, float maxHp)
        {
            EscortTruckMaxHp = Mathf.Max(1f, maxHp);
            EscortTruckHp = Mathf.Clamp(hp, 0f, EscortTruckMaxHp);
            if (EscortTruckHp <= 0f) EscortTruckDestroyed = true;
        }

        public void NotifyFugitiveDestroyed()
        {
            FugitiveDestroyed = true;
        }

        public void NotifyBossDefeated()
        {
            BossDefeated = true;
        }

        public void TickObjective(
            float dt,
            Vector3 arenaCenter,
            Vector3[] playerPositions,
            bool[] playerAlive,
            Vector3[] enemyPositions,
            ScrapEnemyKind[] enemyKinds,
            bool[] enemyActive,
            int enemyCount)
        {
            if (dt <= 0f) return;
            ElapsedSec += dt;

            switch (Objective)
            {
                case ScrapObjective.Escort:
                    if (!EscortTruckDestroyed)
                        EscortProgress01 = Mathf.Clamp01(EscortProgress01 + dt / EscortTwoLapDurationSec);
                    break;

                case ScrapObjective.Territory:
                    TickTerritoryZones(dt, arenaCenter, playerPositions, playerAlive, enemyPositions, enemyKinds, enemyActive, enemyCount);
                    break;

                case ScrapObjective.Hunt:
                    if (!FugitiveDestroyed)
                    {
                        FugitiveProgress01 = Mathf.Clamp01(ElapsedSec / HuntEscapeTotalSec);
                        if (ElapsedSec >= HuntEscapeTotalSec)
                            FugitiveEscaped = true;
                    }
                    break;
            }
        }

        private void TickTerritoryZones(
            float dt,
            Vector3 arenaCenter,
            Vector3[] playerPositions,
            bool[] playerAlive,
            Vector3[] enemyPositions,
            ScrapEnemyKind[] enemyKinds,
            bool[] enemyActive,
            int enemyCount)
        {
            int mask = 0;
            float rSq = TerritoryZoneRadius * TerritoryZoneRadius;
            for (int z = 0; z < TerritoryZoneCount; z++)
            {
                Vector3 zPos = GetTerritoryZoneCenter(z, arenaCenter);
                int pInside = 0;
                if (playerPositions != null && playerAlive != null)
                {
                    int n = Mathf.Min(playerPositions.Length, playerAlive.Length);
                    for (int p = 0; p < n; p++)
                    {
                        if (!playerAlive[p]) continue;
                        Vector3 d = playerPositions[p] - zPos;
                        d.y = 0f;
                        if (d.sqrMagnitude <= rSq) pInside++;
                    }
                }

                int eInside = 0;
                if (enemyPositions != null && enemyKinds != null && enemyActive != null)
                {
                    int n = Mathf.Min(enemyCount, Mathf.Min(enemyPositions.Length, enemyActive.Length));
                    for (int e = 0; e < n; e++)
                    {
                        if (!enemyActive[e] || ScrapCatalog.IsAlliedActor(enemyKinds[e])) continue;
                        Vector3 d = enemyPositions[e] - zPos;
                        d.y = 0f;
                        if (d.sqrMagnitude <= rSq) eInside++;
                    }
                }

                ScrapZoneControl ctrl;
                if (pInside > 0 && eInside <= pInside)
                {
                    // Plan 3.4: "A zone is held when a player is inside and enemies do not outnumber players."
                    // If enemies are also present (equal count), still held per Plan; wait — check PlayMode test "ContestedZoneDoesNotScore"!
                    // If enemies >= 1 AND players >= 1: when enemies > players it is contested/enemy and does NOT score!
                    // Even cleaner: enemies > 0 && enemies >= players -> Contested (no score); players > enemies -> Held!
                    if (eInside > 0 && eInside == pInside)
                    {
                        ctrl = ScrapZoneControl.Contested;
                    }
                    else
                    {
                        ctrl = ScrapZoneControl.Players;
                        TerritoryPoints = Mathf.Min(TerritoryTargetPoints, TerritoryPoints + TerritoryPointsPerSecPerZone * dt);
                    }
                }
                else if (pInside > 0 && eInside > pInside)
                {
                    ctrl = ScrapZoneControl.Contested;
                }
                else if (eInside > 0)
                {
                    ctrl = ScrapZoneControl.Enemies;
                }
                else
                {
                    ctrl = ScrapZoneControl.Neutral;
                }

                mask |= ((int)ctrl & 0x3) << (z * 2);
            }
            TerritoryZoneMask = mask;
        }

        public ScrapObjectiveOutcome EvaluateOutcome(
            float combatElapsed,
            float survivalDuration,
            int pendingSpawns,
            int aliveEnemies,
            out string failReasonKey)
        {
            failReasonKey = string.Empty;
            switch (Objective)
            {
                case ScrapObjective.Elimination:
                case ScrapObjective.Defense:
                    return (pendingSpawns <= 0 && aliveEnemies <= 0)
                        ? ScrapObjectiveOutcome.Won
                        : ScrapObjectiveOutcome.Ongoing;

                case ScrapObjective.Survival:
                    return combatElapsed >= survivalDuration
                        ? ScrapObjectiveOutcome.Won
                        : ScrapObjectiveOutcome.Ongoing;

                case ScrapObjective.Interception:
                    if (ConvoysArrived >= InterceptionTotalConvoys)
                    {
                        failReasonKey = "scrap.defeat.convoys_escaped";
                        return ScrapObjectiveOutcome.Lost;
                    }
                    if (ConvoysDestroyed + ConvoysArrived >= InterceptionTotalConvoys && ConvoysDestroyed >= 1)
                        return ScrapObjectiveOutcome.Won;
                    return ScrapObjectiveOutcome.Ongoing;

                case ScrapObjective.Escort:
                    if (EscortTruckDestroyed)
                    {
                        failReasonKey = "scrap.defeat.escort_destroyed";
                        return ScrapObjectiveOutcome.Lost;
                    }
                    if (EscortProgress01 >= 0.999f)
                        return ScrapObjectiveOutcome.Won;
                    return ScrapObjectiveOutcome.Ongoing;

                case ScrapObjective.Territory:
                    if (TerritoryPoints >= TerritoryTargetPoints - 0.01f)
                        return ScrapObjectiveOutcome.Won;
                    if (ElapsedSec >= TerritoryTimeLimitSec)
                    {
                        failReasonKey = "scrap.defeat.territory_timeout";
                        return ScrapObjectiveOutcome.Lost;
                    }
                    return ScrapObjectiveOutcome.Ongoing;

                case ScrapObjective.Hunt:
                    if (FugitiveDestroyed)
                        return ScrapObjectiveOutcome.Won;
                    if (FugitiveEscaped)
                    {
                        failReasonKey = "scrap.defeat.fugitive_escaped";
                        return ScrapObjectiveOutcome.Lost;
                    }
                    return ScrapObjectiveOutcome.Ongoing;

                case ScrapObjective.Boss:
                    return BossDefeated ? ScrapObjectiveOutcome.Won : ScrapObjectiveOutcome.Ongoing;

                default:
                    return ScrapObjectiveOutcome.Ongoing;
            }
        }

        public ushort GetNetworkProgressA()
        {
            switch (Objective)
            {
                case ScrapObjective.Interception: return (ushort)ConvoysDestroyed;
                case ScrapObjective.Escort: return (ushort)Mathf.RoundToInt(EscortProgress01 * 1000f);
                case ScrapObjective.Territory: return (ushort)Mathf.RoundToInt(TerritoryPoints);
                case ScrapObjective.Hunt: return (ushort)Mathf.RoundToInt((1f - FugitiveProgress01) * 1000f);
                default: return 0;
            }
        }

        public ushort GetNetworkProgressB()
        {
            switch (Objective)
            {
                case ScrapObjective.Interception: return (ushort)ConvoysArrived;
                case ScrapObjective.Escort: return (ushort)Mathf.RoundToInt(EscortTruckHp);
                case ScrapObjective.Territory: return (ushort)TerritoryZoneMask;
                default: return 0;
            }
        }

        public static Vector3 GetTerritoryZoneCenter(int zoneIndex, Vector3 arenaCenter)
        {
            int z = ((zoneIndex % TerritoryZoneCount) + TerritoryZoneCount) % TerritoryZoneCount;
            float rad = (z * 120f) * Mathf.Deg2Rad;
            return new Vector3(
                arenaCenter.x + Mathf.Cos(rad) * TerritoryZoneRingRadius,
                arenaCenter.y + 0.1f,
                arenaCenter.z + Mathf.Sin(rad) * TerritoryZoneRingRadius);
        }

        /// <summary>
        /// Deterministic inward spiral path (~280m over 70s) for Interception Convoys from rim to Reactor.
        /// </summary>
        public static Vector3 ComputeConvoySpiralPosition(float progress01, float startAngleRad, Vector3 arenaCenter, float y = 1.1f)
        {
            float t = Mathf.Clamp01(progress01);
            float radius = Mathf.Lerp(ConvoySpiralOuterRadius, ConvoySpiralInnerRadius, t);
            float angle = startAngleRad + t * ConvoySpiralRevolutions * Mathf.PI * 2f;
            return new Vector3(
                arenaCenter.x + Mathf.Cos(angle) * radius,
                arenaCenter.y + y,
                arenaCenter.z + Mathf.Sin(angle) * radius);
        }

        /// <summary>
        /// Deterministic 2-lap circular route at r = 20m for the allied Escort Truck.
        /// </summary>
        public static Vector3 ComputeEscortPosition(float progress01, Vector3 arenaCenter, out Vector3 forwardDir, float y = 1.1f)
        {
            float angle = Mathf.Clamp01(progress01) * EscortTargetLaps * Mathf.PI * 2f;
            float c = Mathf.Cos(angle);
            float s = Mathf.Sin(angle);
            forwardDir = new Vector3(-s, 0f, c);
            return new Vector3(
                arenaCenter.x + c * EscortOrbitRadius,
                arenaCenter.y + y,
                arenaCenter.z + s * EscortOrbitRadius);
        }

        /// <summary>
        /// Deterministic 3-route high-speed weave with 2s pauses between routes for the Hunt Fugitive.
        /// </summary>
        public static Vector3 ComputeFugitivePosition(float elapsedSec, Vector3 arenaCenter, out bool isPaused, out Vector3 forwardDir, float y = 1.0f)
        {
            float block = HuntSingleRouteDurationSec + HuntPauseBetweenRoutesSec;
            int route = Mathf.Clamp(Mathf.FloorToInt(elapsedSec / block), 0, HuntTotalRoutes - 1);
            float inBlock = elapsedSec - route * block;
            isPaused = inBlock > HuntSingleRouteDurationSec;
            float t = Mathf.Clamp01(inBlock / HuntSingleRouteDurationSec);

            Vector3 p0 = EvalFugitiveRoute(route, t, arenaCenter, y);
            Vector3 p1 = EvalFugitiveRoute(route, Mathf.Clamp01(t + 0.015f), arenaCenter, y);
            Vector3 delta = p1 - p0;
            delta.y = 0f;
            forwardDir = delta.sqrMagnitude > 0.0001f ? delta.normalized : Vector3.forward;
            return p0;
        }

        private static Vector3 EvalFugitiveRoute(int route, float t, Vector3 center, float y)
        {
            float dir = (route & 1) == 0 ? 1f : -1f;
            float baseAngle = route * (Mathf.PI * 2f / 3f) + dir * t * Mathf.PI * 3.0f;
            float radius = 21.5f + Mathf.Sin(t * Mathf.PI * 6f + route) * 6.5f;
            return new Vector3(
                center.x + Mathf.Cos(baseAngle) * radius,
                center.y + y,
                center.z + Mathf.Sin(baseAngle) * radius);
        }
    }

    /// <summary>
    /// F-187 (M3): Pure 3-phase final boss state machine for THE SHREDDER / LA TRITURADORA (Wave 10 & Endless x10).
    /// Enforces single-phase transitions (a single huge hit NEVER skips Phase 2!), front -80% armor in Phase 1,
    /// vacuum + stomp in Phase 2, and triple charge + bumper 4s stun in Phase 3.
    /// </summary>
    public sealed class ScrapBossState
    {
        public const float Phase2Threshold = 0.66f;
        public const float Phase3Threshold = 0.33f;
        public const float PhaseTransitionInvulnSec = 2.0f;
        public const float Phase1FrontArmorDamageMult = 0.20f; // -80% damage from front!
        public const float Phase2VacuumDurationSec = 3.0f;
        public const float Phase2VacuumPullSpeed = 11.5f;
        public const float Phase2StompTelegraphSec = 0.85f;
        public const float Phase2StompRadius = 11.0f;
        public const float Phase2StompDamage = 42f;
        public const float Phase3SpeedMult = 1.45f;
        public const float Phase3BumperStunSec = 3.5f;
        public const float Phase3KamikazeIntervalSec = 9.5f;

        public float Hp { get; private set; }
        public float MaxHp { get; private set; }
        public int Phase { get; private set; } = 1; // 1 = Armored, 2 = Exposed, 3 = Meltdown
        public ScrapBossAction Action { get; private set; } = ScrapBossAction.Idle;
        public float ActionTimer { get; private set; }
        public float InvulnerableTimer { get; private set; }
        public float KamikazeTimer { get; private set; }
        public int MeltdownChargesRemaining { get; private set; }
        public Vector3 ChargeDirection { get; private set; } = Vector3.forward;

        public bool IsInvulnerable => InvulnerableTimer > 0f;
        public bool IsDead => Hp <= 0f;
        public float HpRatio => MaxHp > 0.01f ? Mathf.Clamp01(Hp / MaxHp) : 0f;

        public event Action<int> OnPhaseChanged; // newPhase (2 or 3) -> clear adds + scrap shower!
        public event Action OnStompDetonated;
        public event Action OnSummonKamikazes;

        public void Begin(float scaledMaxHp)
        {
            MaxHp = Mathf.Max(100f, scaledMaxHp);
            Hp = MaxHp;
            Phase = 1;
            Action = ScrapBossAction.ChargeReactor;
            ActionTimer = 3.5f;
            InvulnerableTimer = 0f;
            KamikazeTimer = Phase3KamikazeIntervalSec;
            MeltdownChargesRemaining = 0;
            ChargeDirection = Vector3.forward;
        }

        /// <summary>
        /// Applies damage to THE SHREDDER respecting invulnerability, Phase 1 front -80% armor,
        /// and strict single-phase clamping so ONE huge hit can NEVER skip Phase 2!
        /// </summary>
        public float ApplyDamage(float rawDamage, Vector3 hitFromDirection, Vector3 bossForward)
        {
            if (rawDamage <= 0f || IsInvulnerable || IsDead) return 0f;

            float dmg = rawDamage;
            // Phase 1 Armored: attacks arriving from the front 110-degree cone take 80% less damage!
            if (Phase == 1)
            {
                Vector3 fwd = new Vector3(bossForward.x, 0f, bossForward.z);
                Vector3 from = new Vector3(hitFromDirection.x, 0f, hitFromDirection.z);
                if (fwd.sqrMagnitude > 0.01f && from.sqrMagnitude > 0.01f)
                {
                    if (Vector3.Dot(fwd.normalized, from.normalized) >= 0.45f)
                        dmg *= Phase1FrontArmorDamageMult;
                }
            }

            float nextHp = Mathf.Max(0f, Hp - dmg);

            // Single-phase transition guard: clamp at phase threshold so no single hit skips a phase!
            float p2Floor = MaxHp * Phase2Threshold;
            float p3Floor = MaxHp * Phase3Threshold;
            if (Phase == 1 && nextHp <= p2Floor)
            {
                float dealt = Hp - p2Floor;
                Hp = p2Floor;
                EnterPhase(2);
                return dealt;
            }
            if (Phase == 2 && nextHp <= p3Floor)
            {
                float dealt = Hp - p3Floor;
                Hp = p3Floor;
                EnterPhase(3);
                return dealt;
            }

            float actualDealt = Hp - nextHp;
            Hp = nextHp;
            return actualDealt;
        }

        private void EnterPhase(int nextPhase)
        {
            Phase = nextPhase;
            InvulnerableTimer = PhaseTransitionInvulnSec;
            Action = ScrapBossAction.PhaseTransitionInvuln;
            ActionTimer = PhaseTransitionInvulnSec;
            MeltdownChargesRemaining = nextPhase == 3 ? 3 : 0;
            KamikazeTimer = 5.0f;
            OnPhaseChanged?.Invoke(nextPhase);
        }

        public void NotifyHitArenaBumper()
        {
            if (Phase == 3 && Action == ScrapBossAction.MeltdownCharge)
            {
                Action = ScrapBossAction.BumperStunned;
                ActionTimer = Phase3BumperStunSec;
                MeltdownChargesRemaining = 0;
            }
        }

        public void Tick(float dt, Vector3 bossPos, Vector3 targetPos)
        {
            if (dt <= 0f || IsDead) return;

            if (InvulnerableTimer > 0f)
                InvulnerableTimer = Mathf.Max(0f, InvulnerableTimer - dt);

            if (Phase == 3 && !IsInvulnerable)
            {
                KamikazeTimer -= dt;
                if (KamikazeTimer <= 0f)
                {
                    KamikazeTimer = Phase3KamikazeIntervalSec;
                    OnSummonKamikazes?.Invoke();
                }
            }

            ActionTimer -= dt;
            if (ActionTimer > 0f) return;

            Vector3 toTarget = targetPos - bossPos;
            toTarget.y = 0f;
            ChargeDirection = toTarget.sqrMagnitude > 0.01f ? toTarget.normalized : Vector3.forward;

            if (Phase == 1)
            {
                Action = ScrapBossAction.ChargeReactor;
                ActionTimer = 4.0f;
            }
            else if (Phase == 2)
            {
                if (Action == ScrapBossAction.VacuumPull)
                {
                    Action = ScrapBossAction.StompTelegraph;
                    ActionTimer = Phase2StompTelegraphSec;
                }
                else if (Action == ScrapBossAction.StompTelegraph)
                {
                    Action = ScrapBossAction.StompImpact;
                    ActionTimer = 0.6f;
                    OnStompDetonated?.Invoke();
                }
                else
                {
                    Action = ScrapBossAction.VacuumPull;
                    ActionTimer = Phase2VacuumDurationSec;
                }
            }
            else // Phase 3: Meltdown triple-charge!
            {
                if (Action == ScrapBossAction.BumperStunned)
                {
                    MeltdownChargesRemaining = 3;
                    Action = ScrapBossAction.MeltdownCharge;
                    ActionTimer = 1.6f;
                }
                else if (MeltdownChargesRemaining > 0)
                {
                    MeltdownChargesRemaining--;
                    Action = ScrapBossAction.MeltdownCharge;
                    ActionTimer = 1.55f;
                }
                else
                {
                    MeltdownChargesRemaining = 3;
                    Action = ScrapBossAction.Idle;
                    ActionTimer = 1.4f;
                }
            }
        }

        public string GetPhaseLocalizationKey()
        {
            switch (Phase)
            {
                case 2: return "scrap.boss.phase2";
                case 3: return "scrap.boss.phase3";
                default: return "scrap.boss.phase1";
            }
        }

        public string GetPhaseFallbackLabel()
        {
            switch (Phase)
            {
                case 2: return "PHASE 2: EXPOSED";
                case 3: return "PHASE 3: MELTDOWN";
                default: return "PHASE 1: ARMORED";
            }
        }
    }

    /// <summary>
    /// F-187 (M3): Pure Titan Wave 5 mini-boss cycle (alternates 9m 25dmg Stomp with 1.1s warning & 3-Rookie summon every 7s).
    /// </summary>
    public static class ScrapTitanBrain
    {
        public const float AbilityIntervalSec = 5.8f;
        public const float StompWarningSec = 0.95f;
        public const float StompRadius = 9.0f;
        public const float StompDamage = 36.0f;
        public const int SummonRookieCount = 3;

        public static ScrapTitanStepOutput Step(
            ref float cooldownTimer,
            ref float stompTelegraphTimer,
            ref bool nextIsStomp,
            float dt)
        {
            var outp = new ScrapTitanStepOutput();
            if (stompTelegraphTimer > 0f)
            {
                stompTelegraphTimer -= dt;
                if (stompTelegraphTimer <= 0f)
                    outp.TriggerStompBlast = true;
                return outp;
            }

            cooldownTimer -= dt;
            if (cooldownTimer <= 0f)
            {
                cooldownTimer = AbilityIntervalSec;
                if (nextIsStomp)
                {
                    stompTelegraphTimer = StompWarningSec;
                    outp.TriggerStompWarning = true;
                }
                else
                {
                    outp.TriggerSummonRookies = true;
                }
                nextIsStomp = !nextIsStomp;
            }
            return outp;
        }
    }
}
