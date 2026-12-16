using UnityEngine;

namespace MotorBrawl.Core
{
    public struct AiControlOutput
    {
        public float Steer;     // [-1, 1] (-1 = full left, +1 = full right)
        public float Throttle;  // [-1, 1] (-1 = reverse, 0 = coast, +1 = full forward)
    }

    public struct AiItemDecision
    {
        public bool ShouldTrigger;
        public bool Up;
        public bool Down;
        public bool Left;
        public bool Right;
    }

    /// <summary>
    /// Pure tactical planner for CPU vehicles:
    /// - Multi-lane hazard/void-hole avoidance with smooth directional scoring
    /// - Proper speed/throttle pacing (never reversing when lagging behind camera)
    /// - Context-aware item usage & directional aiming for all 8 modifiers
    /// </summary>
    public static class SmartAiPlanner
    {
        // Modifier enum indices matching RandomModifierGet.ModifierTypes
        public const int ModPlunger = 0;
        public const int ModSpatula = 1;
        public const int ModOil = 2;
        public const int ModPaintGun = 3;
        public const int ModSaltoBomba = 4;
        public const int ModBoost = 5;
        public const int ModShockwave = 6;
        public const int ModGravityChaos = 7;
        public const int ModHotPotatoBomb = 8;

        public static readonly float[] DefaultProbeAnglesDeg = { -45f, -22f, 0f, 22f, 45f };

        /// <summary>
        /// Picks the best steering angle in degrees from candidate probes given a desired local
        /// direction (in vehicle space where +Z is forward, +X is right) and per-probe safety
        /// scores in [0, 1] (0 = void/cliff/wall, 0.35 = oil/paint hazard, 1 = clear road).
        /// </summary>
        public static float ChooseBestSteerAngleDeg(
            Vector3 desiredLocalDir,
            float[] probeAnglesDeg,
            float[] probeSafetyScores)
        {
            if (probeAnglesDeg == null || probeSafetyScores == null ||
                probeAnglesDeg.Length == 0 || probeSafetyScores.Length == 0)
                return 0f;

            Vector2 flatDesired = new Vector2(desiredLocalDir.x, desiredLocalDir.z);
            float desiredAngleDeg = flatDesired.sqrMagnitude > 0.0001f
                ? Mathf.Atan2(flatDesired.x, flatDesired.y) * Mathf.Rad2Deg
                : 0f;
            float clampedDesired = Mathf.Clamp(desiredAngleDeg, -65f, 65f);

            int count = Mathf.Min(probeAnglesDeg.Length, probeSafetyScores.Length);
            float bestScore = float.NegativeInfinity;
            float bestAngle = clampedDesired;

            for (int i = 0; i < count; i++)
            {
                float angle = probeAnglesDeg[i];
                float safety = Mathf.Clamp01(probeSafetyScores[i]);

                // Alignment score in [0, 1] favoring probes closest to our goal direction
                float angleDiff = Mathf.Abs(Mathf.DeltaAngle(angle, clampedDesired));
                float alignment = Mathf.Clamp01(1f - angleDiff / 90f);

                // Survival dominates: void holes / walls (safety < 0.25) incur a massive penalty
                float survivalPenalty = safety < 0.25f ? -4.0f : (safety < 0.6f ? -0.9f : 0f);
                // Mild preference to keep moving straight when equally safe
                float smoothness = 0.08f * (1f - Mathf.Abs(angle) / 60f);

                float score = safety * 2.4f + alignment * 1.35f + survivalPenalty + smoothness;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestAngle = angle;
                }
            }

            // If center probe and desired angle are both safe, blend directly to desired angle for silky tracking
            int centerIdx = count / 2;
            if (Mathf.Abs(clampedDesired) < 18f && probeSafetyScores[centerIdx] >= 0.85f && Mathf.Abs(bestAngle) <= 22f)
            {
                return Mathf.Lerp(clampedDesired, bestAngle, 0.35f);
            }

            return bestAngle;
        }

        /// <summary>
        /// Converts a chosen steering angle, road progress relative to camera Target, and stuck state
        /// into smooth proportional steering and throttle outputs.
        /// </summary>
        public static AiControlOutput ComputeControl(
            float chosenSteerAngleDeg,
            float signedAheadOfCamera,
            bool isStuck,
            bool sharpTurnAhead)
        {
            if (isStuck)
            {
                // Reverse while counter-steering away from whatever pinned us
                float reverseSteer = chosenSteerAngleDeg >= 0f ? -0.85f : 0.85f;
                return new AiControlOutput { Steer = reverseSteer, Throttle = -1f };
            }

            float steer = Mathf.Clamp(chosenSteerAngleDeg / 32f, -1f, 1f);
            if (Mathf.Abs(steer) < 0.06f)
                steer = 0f;

            // Never reverse when behind or near Target!
            // Only ease off or lightly brake if pushing past the forward camera boundary.
            float throttle;
            if (signedAheadOfCamera > 10.5f)
            {
                throttle = -0.6f;
            }
            else if (signedAheadOfCamera > 8.2f)
            {
                throttle = 0f;
            }
            else if (sharpTurnAhead && Mathf.Abs(chosenSteerAngleDeg) > 36f && signedAheadOfCamera > -2f)
            {
                // Feather throttle briefly in tight turns if not lagging behind camera
                throttle = 0.6f;
            }
            else
            {
                throttle = 1f;
            }

            return new AiControlOutput { Steer = steer, Throttle = throttle };
        }

        /// <summary>
        /// Decides whether and in which direction a CPU should trigger its currently held modifier.
        /// </summary>
        public static AiItemDecision EvaluateItemUse(
            int modifierType,
            bool hasRival,
            Vector3 nearestRivalLocalPos,
            float nearestRivalDist,
            int rivalsWithinShockwave,
            int rivalsWithinGravity,
            bool clearRoadAhead,
            bool urgentSpeedNeeded,
            bool isHotPotatoBombHolder,
            bool evadingBombHolder)
        {
            AiItemDecision none = default;

            switch (modifierType)
            {
                case ModShockwave:
                    // Fire when at least one rival is inside the nerfed close-range blast zone (<= 6.5m)
                    if (rivalsWithinShockwave >= 1)
                        return new AiItemDecision { ShouldTrigger = true, Up = true };
                    return none;

                case ModGravityChaos:
                    // Short-range black hole (doesn't affect caster): fire when at least one rival is inside the short pull aura
                    if (clearRoadAhead && (rivalsWithinGravity >= 2 || (rivalsWithinGravity >= 1 && nearestRivalDist <= GravityChaosEngine.DefaultPullRadius * 0.95f)))
                        return new AiItemDecision { ShouldTrigger = true, Up = true };
                    return none;

                case ModBoost:
                    // Only boost forward when clear road is ahead and speed gives tactical value
                    if (clearRoadAhead && (urgentSpeedNeeded || isHotPotatoBombHolder || evadingBombHolder || (hasRival && nearestRivalLocalPos.z > 4f && nearestRivalDist < 16f)))
                        return new AiItemDecision { ShouldTrigger = true, Up = true };
                    return none;

                case ModOil:
                    // Drops oil behind the car: trigger when a rival is trailing closely behind
                    if (hasRival && nearestRivalLocalPos.z < -1.2f && nearestRivalLocalPos.z > -12f && Mathf.Abs(nearestRivalLocalPos.x) < 4.5f)
                        return new AiItemDecision { ShouldTrigger = true, Down = true };
                    return none;

                case ModSpatula:
                    // Close-range melee flip: fire when rival is right next to or ahead of us
                    if (hasRival && nearestRivalDist < 5.5f)
                        return new AiItemDecision { ShouldTrigger = true, Up = true };
                    return none;

                case ModSaltoBomba:
                    // Slam jump: fire on nearby rivals when road ahead is safe
                    if (clearRoadAhead && hasRival && nearestRivalDist < 8.5f)
                        return new AiItemDecision { ShouldTrigger = true, Up = true };
                    return none;

                case ModPlunger:
                case ModPaintGun:
                    if (!hasRival || nearestRivalDist > 15f)
                        return none;
                    return AimCardinallyAtLocalTarget(nearestRivalLocalPos);

                case ModHotPotatoBomb:
                    // F-024: Trigger bomb tag when a rival is close enough to chase & pass it!
                    if (hasRival && nearestRivalDist < 14f && !isHotPotatoBombHolder)
                        return new AiItemDecision { ShouldTrigger = true, Up = true };
                    return none;

                default:
                    return none;
            }
        }

        private static AiItemDecision AimCardinallyAtLocalTarget(Vector3 localPos)
        {
            AiItemDecision d = new AiItemDecision { ShouldTrigger = true };
            if (Mathf.Abs(localPos.z) >= Mathf.Abs(localPos.x))
            {
                if (localPos.z >= 0f) d.Up = true;
                else d.Down = true;
            }
            else
            {
                if (localPos.x >= 0f) d.Right = true;
                else d.Left = true;
            }
            return d;
        }
    }
}
