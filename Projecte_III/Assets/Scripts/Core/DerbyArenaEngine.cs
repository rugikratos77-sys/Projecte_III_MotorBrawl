using System;
using System.Collections.Generic;
using UnityEngine;

namespace MotorBrawl.Core
{
    public enum DerbyChaosEventType
    {
        None = 0,
        SpinningSweeper = 1,
        BoxFrenzy = 2,
        TurboOverdrive = 3,
        BombardmentBarrage = 4
    }

    public struct DerbyCameraRigTarget
    {
        public Vector3 FocusPoint;
        public Vector3 CameraOffset;
        public float TargetFov;
        public float PlayerSpread;
    }

    /// <summary>
    /// Pure, deterministic core logic & exaggerated Derby-only balance constants (F-009 / F-012):
    /// - Radial car spawn ring, area-uniform pickup/obstacle placement, ring-out boundary detection.
    /// - Dynamic multi-player centroid + auto-zoom camera rig calculation.
    /// - Exaggerated Derby-ONLY car speed, maneuverability, knockback, and item multipliers
    ///   (Road Mode stays 100% untouched!).
    /// </summary>
    public static class DerbyArenaEngine
    {
        public const float DefaultArenaRadius = 35f;
        public const float EdgeWarningInnerRadius = 29.5f;
        public const float SafeInteriorSpawnRadius = 24.5f;
        // F-025: Place players right out in the 4 diagonal corners of the Derby Arena on first spawn!
        public const float CarSpawnRingRadius = 24.5f;
        public const float FallDeathHeightY = -6.5f;

        // Abundant, well-spaced item box spawning in Derby Arena (F-014 / F-017)
        public const int StarterBoxCount = 8;
        public const int MaxActiveBoxes = 16;
        public const float BoxSpawnInterval = 0.95f;
        public const int BoxLowStockThreshold = 8;
        public const float BoxFrenzySpawnInterval = 0.50f;
        public const int BoxFrenzyBonusCap = 6;
        public const int BoxFrenzyBurstCount = 6;
        public const int MaxActiveObstacles = 3;
        public const float ObstacleSpawnInterval = 7.0f;

        // Paced Chaos Event cadence (exciting setpieces with breathing room to actually drive & brawl — F-017!)
        public const float FirstChaosEventDelay = 16.0f;
        public const float ChaosEventCooldown = 24.0f;
        public const float ChaosEventDuration = 8.0f;

        // Dynamic multi-player camera framing constants scaled cleanly for the 70m colosseum
        public const float CameraMinHeight = 24.0f;
        public const float CameraMaxHeight = 46.0f;
        public const float CameraMinBackOffset = -21.0f;
        public const float CameraMaxBackOffset = -40.0f;
        public const float CameraMinFov = 55f;
        public const float CameraMaxFov = 65f;
        public const float CameraFocusClampRatio = 0.60f;

        // F-079 / F-081: Balanced dynamic camera constants for Toilet Arena — closer & punchier than F-079
        // while keeping the playable bathroom deck, giant north toilet bowl & flush lever clearly visible!
        public const float ToiletCameraMinHeight = 44.0f;
        public const float ToiletCameraMaxHeight = 52.0f;
        public const float ToiletCameraMinBackOffset = -32.0f;
        public const float ToiletCameraMaxBackOffset = -38.0f;
        public const float ToiletCameraMinFov = 58f;
        public const float ToiletCameraMaxFov = 64f;
        public const float ToiletCameraFocusClampRatio = 0.24f;

        // =========================================================================
        // PLAYABLE, RESPONSIVE DERBY-ONLY VEHICLE & KNOCKBACK TUNING (Road Mode = 1.0x!)
        // =========================================================================
        public const float DerbyMaxSpeedMultiplier = 1.16f;
        public const float DerbyAccelerationMultiplier = 1.26f;
        public const float DerbyTorqueMultiplier = 2.40f;
        public const float DerbyMaxAngularVelocityMultiplier = 3.20f;
        public const float DerbyLateralGripRate = 11.5f;
        public const float RoadLateralGripRate = 2.8f;

        // F-040: Crisp, responsive Derby-only steering model (Road Mode stays 100% untouched!)
        public const float DerbyLowSpeedYawRate = 3.20f;      // rad/s (~183 deg/s) tight low-speed turns
        public const float DerbyHighSpeedYawRate = 2.55f;     // rad/s (~146 deg/s) planted high-speed carving (~6.8m radius)
        public const float DerbySteerResponseRate = 18.0f;    // rad/s^2 rapid turn-in
        public const float DerbySteerDampingRate = 24.0f;     // rad/s^2 crisp stop-turning on release
        public const float DerbyMaxWheelSteerAngle = 32.0f;   // degrees on front WheelColliders & visual wheels
        public const float DerbyWheelSidewaysStiffness = 0.06f;
        public const float DerbyWheelForwardStiffness = 0.20f;
        public const float DerbyAngularDrag = 1.0f;
        public const float DerbyCoastDragRate = 3.0f;
        public const float DerbyReverseSpeedFraction = 0.62f;
        public const float DerbyDashRamVelocityMultiplier = 2.3f;
        // Balanced Smash Bros-style Derby car-on-car knockback (deadly near rim, recoverable near center — F-015 / F-017)
        public const float DerbyRingOutBaseImpulse = 15.0f;
        public const float DerbyRingOutMaxImpulse = 32.0f;
        public const float DerbyRingOutUpwardPop = 5.5f;
        public const float DerbySmashMaxUpwardPop = 8.2f;
        public const float DerbySmashStunMinDuration = 0.28f;
        public const float DerbySmashStunMaxDuration = 0.48f;

        // =========================================================================
        // AMPLIFIED DERBY-ONLY AREA EXPLOSION & ITEM MULTIPLIERS (Road Mode = 1.0x! — F-026 / F-027)
        // =========================================================================
        public const float DerbyShockwaveRadiusMultiplier = 1.55f;
        public const float DerbyShockwaveForceMultiplier = 1.95f;
        public const float DerbyShockwaveUpwardMultiplier = 1.75f;
        public const float DerbyShockwaveLockMultiplier = 1.55f;

        public const float DerbyBlackHoleRadiusMultiplier = 1.75f;
        public const float DerbyBlackHolePullSpeedMultiplier = 1.35f;
        public const float DerbyBlackHolePullDurationMultiplier = 1.20f;
        public const float DerbyBlackHoleLaunchMultiplier = 1.90f;
        public const float DerbyBlackHoleUpwardMultiplier = 1.80f;

        public const float DerbyBoostSpeedMultiplier = 1.26f;
        public const float DerbyBoostDurationMultiplier = 1.18f;

        public const float DerbySaltoJumpMultiplier = 1.22f;
        public const float DerbySaltoRadiusMultiplier = 1.60f;
        public const float DerbySaltoOutwardBlastSpeed = 22.0f;

        // F-030: Derby Spatula home-run long-distance fling (Road Mode untouched!)
        public const float DerbySpatulaReachMultiplier = 1.75f;
        public const float DerbySpatulaScaleMultiplier = 1.40f;
        public const float DerbySpatulaUpwardSpeed = 21.0f;
        public const float DerbySpatulaOutwardSpeed = 38.0f;

        public const float DerbyPlungerSpeedMultiplier = 1.30f;
        public const float DerbyPlungerRangeMultiplier = 1.45f;
        public const float DerbyPlungerYankMultiplier = 1.85f;

        public const float DerbyOilDropsMultiplier = 1.35f;
        public const float DerbyOilForceMultiplier = 1.25f;
        public const float DerbyOilScaleMultiplier = 1.25f;

        public const float DerbyPaintFireRateMultiplier = 1.40f;
        public const float DerbyPaintForceMultiplier = 1.22f;
        public const float DerbyPaintScaleMultiplier = 1.35f;

        private static readonly float[] CornerSpawnAnglesDeg = { 45f, 225f, 135f, 315f };

        public static Vector3[] ComputeCarSpawnPositions(int count, Vector3 center, float spawnRadius = CarSpawnRingRadius, float spawnY = 1.25f)
        {
            int n = Mathf.Clamp(count, 1, 8);
            var positions = new Vector3[n];

            // F-025: First 4 slots always occupy the 4 diagonal corners (NE 45°, SW 225°, NW 135°, SE 315°)
            // so 4 players fill every corner and 2 players face off across opposite corners!
            for (int i = 0; i < n; i++)
            {
                float angleDeg = i < CornerSpawnAnglesDeg.Length
                    ? CornerSpawnAnglesDeg[i]
                    : (45f + i * (360f / n));
                float rad = angleDeg * Mathf.Deg2Rad;
                positions[i] = new Vector3(
                    center.x + Mathf.Cos(rad) * spawnRadius,
                    center.y + spawnY,
                    center.z + Mathf.Sin(rad) * spawnRadius);
            }
            return positions;
        }

        public static Quaternion ComputeInwardFacingRotation(Vector3 spawnPos, Vector3 center)
        {
            Vector3 toCenter = center - spawnPos;
            toCenter.y = 0f;
            if (toCenter.sqrMagnitude < 0.0001f)
                return Quaternion.identity;
            return Quaternion.LookRotation(toCenter.normalized, Vector3.up);
        }

        /// <summary>
        /// Computes the dynamic Smash-Bros-style camera target following the live center point
        /// (centroid) of all active cars on the Derby Arena and auto-zooming with their spread.
        /// Cars plummeting deep into the void are ignored so the camera stays locked to the action.
        /// </summary>
        public static DerbyCameraRigTarget ComputeDynamicCameraRig(
            IReadOnlyList<Vector3> activeCarPositions,
            Vector3 arenaCenter,
            float arenaRadius = DefaultArenaRadius)
        {
            Vector3 sum = Vector3.zero;
            int validCount = 0;
            float voidCutoffY = arenaCenter.y + FallDeathHeightY * 0.65f;
            float maxTrackRadius = arenaRadius + 10f;

            if (activeCarPositions != null)
            {
                for (int i = 0; i < activeCarPositions.Count; i++)
                {
                    Vector3 p = activeCarPositions[i];
                    if (p.y < voidCutoffY) continue;
                    if (DistanceFromCenterXZ(p, arenaCenter) > maxTrackRadius) continue;
                    sum += p;
                    validCount++;
                }
            }

            if (validCount == 0)
            {
                return new DerbyCameraRigTarget
                {
                    FocusPoint = arenaCenter + new Vector3(0f, 1.0f, 0f),
                    CameraOffset = new Vector3(0f, Mathf.Lerp(CameraMinHeight, CameraMaxHeight, 0.52f), Mathf.Lerp(CameraMinBackOffset, CameraMaxBackOffset, 0.52f)),
                    TargetFov = Mathf.Lerp(CameraMinFov, CameraMaxFov, 0.45f),
                    PlayerSpread = 0f
                };
            }

            Vector3 rawCentroid = sum / validCount;
            Vector3 clampedFocus = ClampInsideRadius(rawCentroid, arenaCenter, arenaRadius * CameraFocusClampRatio);
            clampedFocus.y = arenaCenter.y + 1.0f;

            float maxSpread = 0f;
            for (int i = 0; i < activeCarPositions.Count; i++)
            {
                Vector3 p = activeCarPositions[i];
                if (p.y < voidCutoffY) continue;
                if (DistanceFromCenterXZ(p, arenaCenter) > maxTrackRadius) continue;

                float d = DistanceFromCenterXZ(p, clampedFocus);
                if (d > maxSpread) maxSpread = d;
            }

            // Smooth zoom curve: tight intense close-up when cars clash, pulls back smoothly when spread wide
            float zoomT = Mathf.Clamp01((maxSpread - 5.5f) / Mathf.Max(1f, arenaRadius * 0.85f - 5.5f));
            float height = Mathf.Lerp(CameraMinHeight, CameraMaxHeight, zoomT);
            float backZ = Mathf.Lerp(CameraMinBackOffset, CameraMaxBackOffset, zoomT);
            float fov = Mathf.Lerp(CameraMinFov, CameraMaxFov, zoomT);

            return new DerbyCameraRigTarget
            {
                FocusPoint = clampedFocus,
                CameraOffset = new Vector3(0f, height, backZ),
                TargetFov = fov,
                PlayerSpread = maxSpread
            };
        }

        /// <summary>
        /// F-079: Dynamic Toilet Arena camera rig using Classic Derby's angled centroid-tracking style,
        /// pulled back enough so the entire circular Toilet Arena (south rim, flanks, and giant north toilet bowl)
        /// stays cleanly visible on screen at all times while still panning and zooming dynamically with the action.
        /// </summary>
        public static DerbyCameraRigTarget ComputeToiletDynamicCameraRig(
            IReadOnlyList<Vector3> activeCarPositions,
            Vector3 arenaCenter,
            float arenaRadius = ToiletArenaEngine.ArenaRadius)
        {
            DerbyCameraRigTarget baseRig = ComputeDynamicCameraRig(activeCarPositions, arenaCenter, arenaRadius);

            Vector3 focusDelta = baseRig.FocusPoint - arenaCenter;
            focusDelta.y = 0f;
            float maxFocusOffset = arenaRadius * ToiletCameraFocusClampRatio;
            if (focusDelta.magnitude > maxFocusOffset && focusDelta.sqrMagnitude > 0.0001f)
                focusDelta = focusDelta.normalized * maxFocusOffset;

            Vector3 toiletFocus = arenaCenter + new Vector3(focusDelta.x * 0.45f, 1.0f, focusDelta.z * 0.45f);
            float zoomT = Mathf.Clamp01((baseRig.PlayerSpread - 8.0f) / Mathf.Max(1f, arenaRadius * 0.85f - 8.0f));
            float height = Mathf.Lerp(ToiletCameraMinHeight, ToiletCameraMaxHeight, zoomT);
            float backZ = Mathf.Lerp(ToiletCameraMinBackOffset, ToiletCameraMaxBackOffset, zoomT);
            float fov = Mathf.Lerp(ToiletCameraMinFov, ToiletCameraMaxFov, zoomT);

            return new DerbyCameraRigTarget
            {
                FocusPoint = toiletFocus,
                CameraOffset = new Vector3(0f, height, backZ),
                TargetFov = fov,
                PlayerSpread = baseRig.PlayerSpread
            };
        }

        /// <summary>
        /// Cycles cleanly through the 4 spectacular Derby Chaos Events so matches never feel monotonous.
        /// </summary>
        public static DerbyChaosEventType GetChaosEventForCycle(int cycleIndex)
        {
            int idx = ((cycleIndex % 4) + 4) % 4;
            switch (idx)
            {
                case 0: return DerbyChaosEventType.SpinningSweeper;
                case 1: return DerbyChaosEventType.BoxFrenzy;
                case 2: return DerbyChaosEventType.TurboOverdrive;
                default: return DerbyChaosEventType.BombardmentBarrage;
            }
        }

        public static string GetChaosEventBannerTitle(DerbyChaosEventType eventType)
        {
            switch (eventType)
            {
                case DerbyChaosEventType.SpinningSweeper: return "SWEEPER HAZARD!";
                case DerbyChaosEventType.BoxFrenzy: return "ITEM BOX FRENZY!";
                case DerbyChaosEventType.TurboOverdrive: return "TURBO OVERDRIVE!";
                case DerbyChaosEventType.BombardmentBarrage: return "BOMB BARRAGE!";
                default: return "DERBY ARENA!";
            }
        }

        /// <summary>
        /// Samples an area-uniform point in the annulus [minRadius, maxRadius] around center.
        /// </summary>
        public static Vector3 SampleUniformDiskPoint(Vector3 center, float minRadius, float maxRadius, float y, System.Random rng)
        {
            float rMin = Mathf.Max(0f, minRadius);
            float rMax = Mathf.Max(rMin + 0.1f, maxRadius);
            double u = rng != null ? rng.NextDouble() : UnityEngine.Random.value;
            double v = rng != null ? rng.NextDouble() : UnityEngine.Random.value;

            float r = Mathf.Sqrt(Mathf.Lerp(rMin * rMin, rMax * rMax, (float)u));
            float theta = (float)(v * Math.PI * 2.0);
            return new Vector3(
                center.x + Mathf.Cos(theta) * r,
                center.y + y,
                center.z + Mathf.Sin(theta) * r);
        }

        public static bool IsOutsideArena(Vector3 position, Vector3 center, float radius = DefaultArenaRadius)
        {
            float dx = position.x - center.x;
            float dz = position.z - center.z;
            return (dx * dx + dz * dz) > radius * radius;
        }

        public static float DistanceFromCenterXZ(Vector3 position, Vector3 center)
        {
            float dx = position.x - center.x;
            float dz = position.z - center.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>
        /// Computes an exaggerated arcade ring-out shove impulse when two cars collide in Derby Arena.
        /// Scales strongly with closing impact speed so ramming opponents off the edge feels explosive!
        /// </summary>
        public static Vector3 ComputeRingOutImpulse(
            Vector3 attackerPos,
            Vector3 victimPos,
            Vector3 relativeVelocity,
            float baseImpulse = DerbyRingOutBaseImpulse,
            float maxImpulse = DerbyRingOutMaxImpulse)
        {
            Vector3 dir = victimPos - attackerPos;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f)
                return Vector3.zero;
            dir.Normalize();

            float impactSpeed = new Vector2(relativeVelocity.x, relativeVelocity.z).magnitude;
            if (impactSpeed < 1.0f)
                return Vector3.zero;

            float mag = Mathf.Clamp(baseImpulse + impactSpeed * 1.15f, baseImpulse, maxImpulse);
            float upward = Mathf.Clamp(DerbyRingOutUpwardPop + impactSpeed * 0.16f, DerbyRingOutUpwardPop, DerbySmashMaxUpwardPop);
            return new Vector3(dir.x * mag, upward, dir.z * mag);
        }

        /// <summary>
        /// Computes Smash Bros-style directional launch knockback & hitstun duration for Derby Arena car-on-car hits (F-015).
        /// Fast attackers launch slower/stationary victims violently across the colosseum with an upward launch arc and flight stun,
        /// while slower victims impart only light recoil back onto the ramming car (head-on clashes blast both apart!).
        /// </summary>
        public static Vector3 ComputeSmashKnockbackImpulse(
            Vector3 attackerPos,
            Vector3 attackerVelocity,
            Vector3 victimPos,
            Vector3 victimVelocity,
            out float stunDuration)
        {
            stunDuration = 0f;
            Vector3 dir = victimPos - attackerPos;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f)
                return Vector3.zero;
            dir.Normalize();

            Vector3 relVel = attackerVelocity - victimVelocity;
            float relSpeed = new Vector2(relVel.x, relVel.z).magnitude;
            float attackerClosing = Mathf.Max(0f, attackerVelocity.x * dir.x + attackerVelocity.z * dir.z);
            float victimClosing = Mathf.Max(0f, -(victimVelocity.x * dir.x + victimVelocity.z * dir.z));
            float combinedClosing = Mathf.Max(relSpeed, attackerClosing + victimClosing);

            if (combinedClosing < 0.8f)
                return Vector3.zero;

            // Attacker advantage: the car driving faster into the hit sends the opponent flying like a Smash attack!
            float totalDrive = attackerClosing + victimClosing + 0.001f;
            float dominance = attackerClosing / totalDrive; // ~1.0 when ramming stationary car, ~0.5 head-on, ~0.0 if you got hit!

            // Even a gentle bump delivers a punchy shove; a full-speed ram launches with Smash Bros impact!
            float scale = Mathf.Lerp(0.24f, 1.08f, Mathf.SmoothStep(0.05f, 0.85f, dominance));
            float rawHoriz = (DerbyRingOutBaseImpulse + combinedClosing * 0.95f) * scale;
            float horizMag = Mathf.Clamp(rawHoriz, 5.0f, DerbyRingOutMaxImpulse);

            float upward = Mathf.Clamp((DerbyRingOutUpwardPop + combinedClosing * 0.14f) * Mathf.Lerp(0.25f, 1.02f, dominance), 1.2f, DerbySmashMaxUpwardPop);

            // Grant flight stun when receiving a strong Smash hit so wheel grip/speed-clamp does NOT kill the launch!
            if (horizMag >= 13f)
            {
                float powerT = Mathf.Clamp01((horizMag - 13f) / (DerbyRingOutMaxImpulse - 13f));
                stunDuration = Mathf.Lerp(DerbySmashStunMinDuration, DerbySmashStunMaxDuration, powerT);
            }

            return new Vector3(dir.x * horizMag, upward, dir.z * horizMag);
        }

        /// <summary>
        /// Computes an edge-safe target world point for CPU bots inside the circular Derby Arena:
        /// prioritizes recovering inward when close to the cliff rim, otherwise hunts boxes/rivals/objectives.
        /// </summary>
        public static Vector3 ComputeDerbyAiGoal(
            Vector3 carPos,
            Vector3 arenaCenter,
            float arenaRadius,
            Vector3? primaryObjective,
            Vector3? nearestRival,
            Vector3? nearestBox,
            bool evadeRival)
        {
            float distFromCenter = DistanceFromCenterXZ(carPos, arenaCenter);
            float safeMargin = arenaRadius * 0.74f;

            // Priority 1: Stay safely inside the circular deck! Never drive off the cliff.
            if (distFromCenter > safeMargin)
            {
                Vector3 inward = arenaCenter - carPos;
                inward.y = 0f;
                if (inward.sqrMagnitude > 0.001f)
                    return arenaCenter + inward.normalized * 2.5f;
                return arenaCenter;
            }

            // Priority 2: Explicit mode objective (loose Crown, bomb target, etc.) if safely inside arena
            if (primaryObjective.HasValue)
            {
                Vector3 obj = ClampInsideRadius(primaryObjective.Value, arenaCenter, arenaRadius * 0.78f);
                return obj;
            }

            // Priority 3: Evade threat (e.g. Hot Potato bomb holder or Crown Rush defender) along a safe circular arc
            if (evadeRival && nearestRival.HasValue)
            {
                Vector3 away = carPos - nearestRival.Value;
                away.y = 0f;
                if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
                away.Normalize();
                Vector3 candidate = carPos + away * 10f;
                return ClampInsideRadius(candidate, arenaCenter, arenaRadius * 0.68f);
            }

            // Priority 4: Grab a nearby pickup box if within comfortable reach
            if (nearestBox.HasValue && Vector3.Distance(carPos, nearestBox.Value) < 15f)
            {
                return ClampInsideRadius(nearestBox.Value, arenaCenter, arenaRadius * 0.78f);
            }

            // Priority 5: Aggressively ram the nearest rival (aim slightly through them to knock them off!)
            if (nearestRival.HasValue)
            {
                return ClampInsideRadius(nearestRival.Value, arenaCenter, arenaRadius * 0.80f);
            }

            return arenaCenter;
        }

        /// <summary>
        /// F-179: Predictive velocity-lead intercept point for Derby AI so bots cut across the chord of a
        /// turning rival instead of blindly chasing their tail in an endless circle.
        /// </summary>
        public static Vector3 ComputeDerbyInterceptPoint(
            Vector3 chaserPos,
            Vector3 chaserVel,
            Vector3 rivalPos,
            Vector3 rivalVel,
            Vector3 arenaCenter,
            float arenaRadius)
        {
            Vector3 toRival = rivalPos - chaserPos;
            toRival.y = 0f;
            float dist = toRival.magnitude;
            if (dist < 2.2f)
                return ClampInsideRadius(rivalPos, arenaCenter, arenaRadius * 0.80f);

            Vector3 rivalHorizVel = new Vector3(rivalVel.x, 0f, rivalVel.z);
            float rivalSpeed = rivalHorizVel.magnitude;
            if (rivalSpeed < 1.2f)
                return ClampInsideRadius(rivalPos, arenaCenter, arenaRadius * 0.80f);

            float chaserSpeed = new Vector2(chaserVel.x, chaserVel.z).magnitude;
            float closingScale = Mathf.Max(14.0f, chaserSpeed + 4.0f);
            float leadTime = Mathf.Clamp(dist / closingScale, 0.14f, 0.72f);
            Vector3 leadOffset = rivalHorizVel * leadTime;
            if (leadOffset.magnitude > 11.5f)
                leadOffset = leadOffset.normalized * 11.5f;

            Vector3 intercept = rivalPos + leadOffset;
            return ClampInsideRadius(intercept, arenaCenter, arenaRadius * 0.78f);
        }

        /// <summary>
        /// F-179: Detects sustained Derby AI circular-pursuit deadlocks (high speed + continuous same-direction
        /// hard steering around a rival without closing) and schedules staggered symmetry-breaking maneuvers.
        /// </summary>
        public struct DerbyOrbitDeadlockTracker
        {
            public float OrbitTimer;
            public int OrbitSteerSign;
            public float BreakRemaining;
            public float PivotBrakeRemaining;
            public int BreakPhase;

            public bool IsBreakingOrbit => BreakRemaining > 0f;
            public bool IsPivotBraking => BreakRemaining > 0f && PivotBrakeRemaining > 0f;

            public void Reset()
            {
                OrbitTimer = 0f;
                OrbitSteerSign = 0;
                BreakRemaining = 0f;
                PivotBrakeRemaining = 0f;
                BreakPhase = 0;
            }

            public void NotifyCollision()
            {
                OrbitTimer = 0f;
                BreakRemaining = 0f;
                PivotBrakeRemaining = 0f;
            }

            public bool Step(float dt, float steerInput, float planarSpeed, float rivalDistance, int slotSeed)
            {
                if (dt <= 0f) return IsBreakingOrbit;

                if (BreakRemaining > 0f)
                {
                    BreakRemaining = Mathf.Max(0f, BreakRemaining - dt);
                    PivotBrakeRemaining = Mathf.Max(0f, PivotBrakeRemaining - dt);
                    return BreakRemaining > 0f;
                }

                bool orbitingConditions = planarSpeed > 4.2f
                    && Mathf.Abs(steerInput) > 0.42f
                    && rivalDistance >= 3.2f
                    && rivalDistance <= 23.0f;

                if (orbitingConditions)
                {
                    int sign = steerInput >= 0f ? 1 : -1;
                    if (OrbitSteerSign == 0 || OrbitSteerSign == sign)
                    {
                        OrbitSteerSign = sign;
                        OrbitTimer += dt;
                    }
                    else
                    {
                        OrbitSteerSign = sign;
                        OrbitTimer = Mathf.Max(0f, OrbitTimer * 0.35f);
                    }

                    // Stagger threshold per bot slot so two symmetric bots never break orbit in lockstep!
                    float triggerSec = 1.35f + (Mathf.Abs(slotSeed) % 4) * 0.24f;
                    if (OrbitTimer >= triggerSec)
                    {
                        OrbitTimer = 0f;
                        BreakRemaining = 1.35f;
                        PivotBrakeRemaining = (BreakPhase % 3 == 2) ? 0.34f : 0f;
                        BreakPhase++;
                        return true;
                    }
                }
                else
                {
                    OrbitTimer = Mathf.Max(0f, OrbitTimer - dt * 2.5f);
                    if (OrbitTimer <= 0.01f)
                        OrbitSteerSign = 0;
                }

                return false;
            }
        }

        /// <summary>
        /// F-179: Computes a decisive orbit-breaking goal point inside the safe Derby interior:
        /// cycles between interior chord slash, arena-wide box peel-off, and tight brake-pivot intercept.
        /// </summary>
        public static Vector3 ComputeDerbyOrbitBreakGoal(
            Vector3 carPos,
            Vector3 rivalPos,
            Vector3 rivalVel,
            Vector3 arenaCenter,
            float arenaRadius,
            Vector3? anyBoxPos,
            int breakPhase)
        {
            int mode = ((breakPhase % 3) + 3) % 3;
            if (mode == 1 && anyBoxPos.HasValue)
            {
                return ClampInsideRadius(anyBoxPos.Value, arenaCenter, arenaRadius * 0.76f);
            }

            if (mode == 0)
            {
                // Interior Chord Slash: cut cleanly across the safe arena center toward the rival's front flank!
                Vector3 toCenter = arenaCenter - carPos;
                toCenter.y = 0f;
                Vector3 rivalLead = rivalPos + new Vector3(rivalVel.x, 0f, rivalVel.z) * 0.55f;
                Vector3 chordPoint = Vector3.Lerp(arenaCenter, rivalLead, 0.45f);
                if (toCenter.magnitude < 5.0f)
                {
                    // Already near center: dart sharply across opposite side of rival's velocity vector!
                    Vector3 perp = new Vector3(-rivalVel.z, 0f, rivalVel.x);
                    if (perp.sqrMagnitude < 0.01f) perp = Vector3.right;
                    chordPoint = arenaCenter + perp.normalized * (arenaRadius * 0.35f);
                }
                return ClampInsideRadius(chordPoint, arenaCenter, arenaRadius * 0.68f);
            }

            // Tight brake-pivot intercept straight into the rival's forward trajectory!
            return ComputeDerbyInterceptPoint(carPos, Vector3.zero, rivalPos, rivalVel, arenaCenter, arenaRadius);
        }

        public static Vector3 ClampInsideRadius(Vector3 point, Vector3 center, float maxRadius)
        {
            Vector3 offset = point - center;
            offset.y = 0f;
            float mag = offset.magnitude;
            if (mag <= maxRadius || mag < 0.0001f)
                return new Vector3(point.x, center.y, point.z);
            offset = offset * (maxRadius / mag);
            return new Vector3(center.x + offset.x, center.y, center.z + offset.z);
        }

        /// <summary>
        /// F-022: Translates directional item throw inputs (Up/Down/Left/Right) into a horizontal world direction
        /// aligned with the active camera's looking direction (used in Derby Mode so throws match screen space
        /// regardless of which way the car is facing).
        /// </summary>
        public static Vector3 ComputeCameraRelativeThrowDirection(
            Vector3 cameraForward,
            Vector3 cameraUp,
            bool up,
            bool down,
            bool left,
            bool right)
        {
            Vector3 camFwd = new Vector3(cameraForward.x, 0f, cameraForward.z);
            if (camFwd.sqrMagnitude < 0.0001f)
                camFwd = new Vector3(cameraUp.x, 0f, cameraUp.z);
            if (camFwd.sqrMagnitude < 0.0001f)
                camFwd = Vector3.forward;
            camFwd.Normalize();

            Vector3 camRight = Vector3.Cross(Vector3.up, camFwd);
            if (camRight.sqrMagnitude < 0.0001f)
                camRight = Vector3.right;
            camRight.Normalize();

            float vertical = (up ? 1f : 0f) - (down ? 1f : 0f);
            float horizontal = (right ? 1f : 0f) - (left ? 1f : 0f);

            Vector3 dir = camFwd * vertical + camRight * horizontal;
            if (dir.sqrMagnitude < 0.0001f)
                return camFwd;
            return dir.normalized;
        }

        /// <summary>
        /// F-026: Computes a wild random-direction horizontal + upward launch velocity for rivals hit by
        /// Bomb Jump (SaltoBomba) in Derby Arena only.
        /// </summary>
        public static Vector3 ComputeDerbySaltoRandomBlastVelocity(
            float explosionDistance,
            float effectiveRange,
            float randomAngleRad)
        {
            float safeRange = Mathf.Max(0.1f, effectiveRange);
            float t = Mathf.Clamp01(explosionDistance / safeRange);
            float falloff = Mathf.Lerp(1.0f, 0.60f, t);
            float horizSpeed = DerbySaltoOutwardBlastSpeed * 1.25f * falloff;
            float upSpeed = Mathf.Max(13.5f, (safeRange - explosionDistance) * 3.8f);
            return new Vector3(
                Mathf.Cos(randomAngleRad) * horizSpeed,
                upSpeed,
                Mathf.Sin(randomAngleRad) * horizSpeed);
        }

        /// <summary>
        /// F-040: Computes the target yaw velocity (rad/s) for Derby Arena steering.
        /// Scales smoothly from crisp low-speed pivots down to planted high-speed carving so cars
        /// turn tightly and predictably across the 360-degree circular colosseum.
        /// </summary>
        public static float ComputeDerbyTargetYawRate(
            float steerAxis,
            float planarSpeed,
            float maxSpeed,
            bool coatedInPaint)
        {
            float clampedSteer = Mathf.Clamp(steerAxis, -1f, 1f);
            if (Mathf.Abs(clampedSteer) < 0.01f)
                return 0f;

            float speed01 = maxSpeed > 0.1f ? Mathf.Clamp01(planarSpeed / maxSpeed) : 0f;
            float maxYaw = Mathf.Lerp(DerbyLowSpeedYawRate, DerbyHighSpeedYawRate, speed01);
            if (coatedInPaint)
                maxYaw *= 0.60f;
            return clampedSteer * maxYaw;
        }

        /// <summary>
        /// F-040: Advances current yaw velocity toward targetYaw with snappy turn-in and fast
        /// counter-damping on release so Derby cars stop turning immediately with zero floaty over-rotation.
        /// </summary>
        public static float StepDerbyYawVelocity(float currentYaw, float targetYaw, float dt)
        {
            if (dt <= 0f) return currentYaw;
            float rate = Mathf.Abs(targetYaw) > 0.01f ? DerbySteerResponseRate : DerbySteerDampingRate;
            return Mathf.MoveTowards(currentYaw, targetYaw, rate * dt);
        }
    }
}
