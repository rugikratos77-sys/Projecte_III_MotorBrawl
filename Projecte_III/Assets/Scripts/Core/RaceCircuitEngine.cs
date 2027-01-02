using System;
using System.Collections.Generic;
using UnityEngine;

namespace MotorBrawl.Core
{
    public struct RaceTrackSample
    {
        public Vector3 Position;
        public Vector3 Forward;
        public Vector3 Right;
        public float DistanceFromStart;
        public float Progress01;
    }

    public struct RaceCheckpoint
    {
        public int Index;
        public Vector3 Position;
        public Vector3 Forward;
        public Vector3 Right;
        public float Progress01;
    }

    public struct RaceCarStanding
    {
        public int SlotIndex;
        public int CompletedLaps;
        public int PassedCheckpoints;
        public float SplineProgress01;
        public bool Alive;
        public int Rank; // 1-based (1 = 1ST)
    }

    /// <summary>
    /// Pure deterministic core for F-045 Race Mode:
    /// - Closed Mediterranean Grand Prix top-down circuit spline with sweeping corners,
    ///   middle infield hairpin, and open cliff edges (exact Derby physics + Smash KOs).
    /// - Anti-cheat sequential checkpoint & 3-lap progression tracker.
    /// - Dual Need-for-Madness win condition: first to finish 3 laps OR last car standing by KO.
    /// - Derby-style dynamic centroid camera rig & circuit-aware CPU AI steering planner.
    /// Zero scene or Unity runtime dependencies so EditMode tests validate every invariant.
    /// </summary>
    public static class RaceCircuitEngine
    {
        public const int TotalLaps = 3;
        public const int CheckpointCount = 8;
        public const int RibbonSampleCount = 160;
        public const float TrackHalfWidth = 7.4f;
        public const float ObstacleTrackHalfWidth = 11.2f; // F-261: 22.4m (+51% wider!) super-highway for obstacle-course Race circuits
        public const float TrackDeckThickness = 2.6f;
        public const float CheckpointTriggerRadius = 11.5f;
        public const float ObstacleCheckpointTriggerRadius = 15.2f;

        public static bool IsObstacleRaceMap(RaceMapType mapType)
        {
            return mapType == RaceMapType.DesertCanyon
                || mapType == RaceMapType.SnowCircuit
                || mapType == RaceMapType.NeonCircuit
                || mapType == RaceMapType.WipeoutCircuit
                || mapType == RaceMapType.KitchenCircuit
                || mapType == RaceMapType.PinballCircuit;
        }

        public static float GetTrackHalfWidth(RaceMapType mapType)
        {
            return IsObstacleRaceMap(mapType) ? ObstacleTrackHalfWidth : TrackHalfWidth;
        }

        public static float GetCheckpointTriggerRadius(RaceMapType mapType)
        {
            return IsObstacleRaceMap(mapType) ? ObstacleCheckpointTriggerRadius : CheckpointTriggerRadius;
        }
        public const int RaceItemBoxCount = 12;
        public const float RaceItemBoxRespawnSeconds = 3.2f; // F-271: Snappier item-box cadence for nonstop arcade racing action!

        // F-271: Mario-Kart-inspired Arcade Race Thrill Constants (Drift Mini-Turbo, Slipstream, Airtime, Final Lap Fever, Rolling Respawn)
        public const float DriftTier1Sec = 0.45f;
        public const float DriftTier2Sec = 1.15f;
        public const float DriftTier3Sec = 1.95f;
        public const float SlipstreamMinDist = 3.2f;
        public const float SlipstreamMaxDist = 23.0f;
        public const float SlipstreamMinDot = 0.88f; // ~28 deg cone directly behind rival
        public const float SlipstreamChargeSec = 0.85f;
        public const float SlipstreamBoostMult = 1.28f;
        public const float SlipstreamBoostDuration = 1.25f;
        public const float AirtimeMinSec = 0.36f;
        public const float AirtimeBoostMult = 1.24f;
        public const float AirtimeBoostDuration = 0.95f;
        public const float FinalLapFeverSpeedMult = 1.08f;
        public const float RaceRollingRespawnSpeed = 19.5f;

        // Dynamic Derby-style top-down camera envelope tailored to frame ALL active cars on the circuit
        public const float CamMinHeight = 26.0f;
        public const float CamMaxHeight = 128.0f;
        public const float CamBackToHeightRatio = 0.62f;
        public const float CamMinFov = 56.0f;
        public const float CamMaxFov = 64.0f;

        // =========================================================================
        // F-048 / F-220: FAST, RAZOR-SHARP RACE-MODE-ONLY HANDLING & CONTROLLED BUMP TUNING
        // (Derby Mode and Road Mode remain 100% untouched!)
        // =========================================================================
        public const float RaceMaxSpeedMultiplier = 2.15f;          // F-220: Genuinely fast leader pace (~32.3 m/s vs old sluggish 25.8 m/s)
        public const float RaceAccelerationMultiplier = 2.25f;      // Punchy corner-exit acceleration even in 1st place
        public const float RaceTorqueMultiplier = 3.00f;
        public const float RaceMaxAngularVelocityMultiplier = 3.80f;
        public const float RaceLowSpeedYawRate = 4.05f;             // rad/s crisp hairpin turn-in at higher F-220 pace
        public const float RaceHighSpeedYawRate = 3.55f;            // rad/s agile high-speed carving
        public const float RaceSteerResponseRate = 28.0f;           // rad/s^2 near-instant steering snap
        public const float RaceSteerDampingRate = 34.0f;            // rad/s^2 zero wobble on release
        public const float RaceLateralGripRate = 20.5f;             // High rail-carving lateral grip for clean racing lines
        public const float RaceBrakeMultiplier = 2.40f;             // Crisp corner braking
        public const float RaceDashRamVelocityMultiplier = 1.45f;   // Controlled Race Dash shove (vs Derby 2.3x)
        public const float RaceLastPlaceCatchUpMaxMultiplier = 1.14f; // F-220: Balanced +14% trailing boost (down from extreme +32% that made 1st feel slow!)

        // F-059: Nerfed Race-Mode-only oil slip parameters (brief controlled skid instead of a Derby cliff spinout!)
        public const float RaceOilSlipDurationMultiplier = 0.42f;
        public const float RaceOilSpinRate = 2.6f;
        public const float RaceOilSidewaysKick = 1.6f;
        public const float RaceOilLateralGripRate = 4.2f;
        public const float RaceOilAccelScale = 0.72f;
        public const float RaceOilMaxYawCap = 3.6f;

        /// <summary>
        /// F-055 / F-220: Balanced Mario-Kart-style catch-up speed bonus for trailing positions in Race Mode.
        /// 1st place drives at full fast 1.00x (2.15x base); trailing cars scale smoothly up to +14% (1.14x) so
        /// comebacks stay exciting without making the leader feel sluggish!
        /// </summary>
        public static float GetRankCatchUpSpeedMultiplier(int rank, int totalAlive)
        {
            if (totalAlive <= 1 || rank <= 1) return 1.00f;
            float frac = Mathf.Clamp01((float)(rank - 1) / (totalAlive - 1));
            return Mathf.Lerp(1.00f, RaceLastPlaceCatchUpMaxMultiplier, frac);
        }

        // Much lighter car-on-car bumping in Race Mode (clean wheel-to-wheel rubbing without accidental flight!)
        public const float RaceBumpMinImpulse = 4.0f;
        public const float RaceBumpMaxImpulse = 10.5f;
        public const float RaceBumpMinUpwardPop = 0.5f;
        public const float RaceBumpMaxUpwardPop = 1.4f;
        public const float RaceBumpStunMaxDuration = 0.11f;

        // Classic top-down Grand Prix loop (17 control points with dual-apex semicircular hairpins;
        // mathematically verified min edge forward dot = +0.644 -> ZERO inner-curb pinching anywhere!).
        private static readonly Vector3[] CoastalControlPoints =
        {
            new Vector3(  0f, 0f, -44f), // P0: Start/Finish line center (heading East +X)
            new Vector3( 32f, 0f, -44f), // P1: Bottom straight end
            new Vector3( 56f, 0f, -37f), // P2: SE wide sweeper entry
            new Vector3( 60f, 0f, -22f), // P3: SE wide sweeper exit
            new Vector3( 44f, 0f, -12f), // P4: Infield lower straight (heading West)
            new Vector3(  8f, 0f, -12f), // P5: Middle hairpin entry
            new Vector3(-12f, 0f,  -6f), // P6: Middle hairpin lower apex
            new Vector3(-12f, 0f,  10f), // P7: Middle hairpin upper apex (smooth 180° arc!)
            new Vector3(  8f, 0f,  16f), // P8: Infield upper straight (heading East)
            new Vector3( 44f, 0f,  16f), // P9: NE wide sweeper entry
            new Vector3( 60f, 0f,  26f), // P10: NE wide sweeper apex
            new Vector3( 56f, 0f,  40f), // P11: NE wide sweeper exit
            new Vector3( 28f, 0f,  44f), // P12: Top back straight East (heading West)
            new Vector3(-28f, 0f,  44f), // P13: Top back straight West
            new Vector3(-54f, 0f,  28f), // P14: NW corner into West drop-off straight
            new Vector3(-54f, 0f, -26f), // P15: SW corner feeding back to Start/Finish
            new Vector3(-30f, 0f, -44f), // P16: Bottom straight West entry
        };

        // F-080: Industrial Construction Yard Figure-8 Crossover Circuit (27 control points;
        // mathematically verified min outer-curb forward dot = +0.968 -> ZERO inner-curb pinching,
        // exact 90-degree 4-way crossover at (0, 0, 6) with Pass 1 heading +Z and Pass 2 heading -X,
        // and all 8 sequential checkpoints >= 14.7m clear of the crossover!).
        public static readonly Vector3 ConstructionCrossoverCenter = new Vector3(0f, 0f, 6f);
        public const float ConstructionCrossoverHalfExtent = 8.8f;

        private static readonly Vector3[] ConstructionControlPoints =
        {
            new Vector3(  0f, 0f, -54f), // P0: Start/Finish (heading East +X)
            new Vector3( 30f, 0f, -54f), // P1: Bottom straight East
            new Vector3( 56f, 0f, -48f), // P2: SE corner entry
            new Vector3( 64f, 0f, -32f), // P3: SE hairpin apex
            new Vector3( 50f, 0f, -20f), // P4: SE exit heading West
            new Vector3( 22f, 0f, -20f), // P5: Sweeping approach heading West
            new Vector3(  6f, 0f, -16f), // P6: Wide 90-deg turn North
            new Vector3(  0f, 0f,  -6f), // P7: South straight approach into crossover
            new Vector3(  0f, 0f,   6f), // P8: CENTRAL 4-WAY CROSSOVER PASS 1 (heading +Z)
            new Vector3(  0f, 0f,  22f), // P9: North exit straight from crossover
            new Vector3(  8f, 0f,  42f), // P10: Construction Yard NW curve
            new Vector3( 30f, 0f,  52f), // P11: Construction Yard North straight
            new Vector3( 56f, 0f,  44f), // P12: Construction Yard NE curve
            new Vector3( 60f, 0f,  20f), // P13: Construction Yard East straight
            new Vector3( 44f, 0f,   6f), // P14: Construction Yard South curve
            new Vector3( 18f, 0f,   6f), // P15: East straight approach into crossover (heading -X)
            new Vector3(  0f, 0f,   6f), // P16: CENTRAL 4-WAY CROSSOVER PASS 2 (heading -X)
            new Vector3(-18f, 0f,   6f), // P17: West exit straight from crossover
            new Vector3(-28f, 0f,  18f), // P18: Inner curve turning North
            new Vector3(-30f, 0f,  38f), // P19: Upper-left inner ascent
            new Vector3(-40f, 0f,  52f), // P20: NW wide hairpin apex A
            new Vector3(-56f, 0f,  50f), // P21: NW wide hairpin apex B
            new Vector3(-64f, 0f,  34f), // P22: West straight North (Pipe Bridge #1 + Rail #1)
            new Vector3(-64f, 0f,   0f), // P23: West straight Mid (Water Tower + Rail #2 + Pipe Bridge #2)
            new Vector3(-64f, 0f, -34f), // P24: West straight South
            new Vector3(-48f, 0f, -54f), // P25: SW wide corner back to Start/Finish
            new Vector3(-24f, 0f, -54f), // P26: Bottom straight West
        };

        // F-238 / F-261: Desert Canyon Speedway (480m, 22.4m wide, verified minEdgeDot = +0.997, minClearance = 49.0m!)
        private static readonly Vector3[] DesertCanyonControlPoints =
        {
            new Vector3(  0f, 0f, -58f),
            new Vector3( 38f, 0f, -58f),
            new Vector3( 68f, 0f, -50f),
            new Vector3( 82f, 0f, -28f),
            new Vector3( 80f, 0f,   2f),
            new Vector3( 64f, 0f,  30f),
            new Vector3( 54f, 0f,  54f),
            new Vector3( 28f, 0f,  70f),
            new Vector3( -6f, 0f,  70f),
            new Vector3(-40f, 0f,  64f),
            new Vector3(-68f, 0f,  46f),
            new Vector3(-78f, 0f,  20f),
            new Vector3(-76f, 0f, -12f),
            new Vector3(-64f, 0f, -40f),
            new Vector3(-38f, 0f, -58f),
        };

        // F-238 / F-261: Alpine Snow Pass (468m, 22.4m wide, verified minEdgeDot = +0.991, minClearance = 44.9m!)
        private static readonly Vector3[] SnowCircuitControlPoints =
        {
            new Vector3(  0f, 0f, -56f),
            new Vector3( 36f, 0f, -56f),
            new Vector3( 66f, 0f, -46f),
            new Vector3( 80f, 0f, -22f),
            new Vector3( 78f, 0f,   8f),
            new Vector3( 62f, 0f,  32f),
            new Vector3( 34f, 0f,  38f),
            new Vector3( 12f, 0f,  28f),
            new Vector3(-10f, 0f,  30f),
            new Vector3(-28f, 0f,  50f),
            new Vector3(-54f, 0f,  58f),
            new Vector3(-74f, 0f,  40f),
            new Vector3(-78f, 0f,  10f),
            new Vector3(-74f, 0f, -24f),
            new Vector3(-56f, 0f, -48f),
            new Vector3(-32f, 0f, -56f),
        };

        // F-238 / F-261: Neon Night Speedway (490m, 22.4m wide, verified minEdgeDot = +0.994, minClearance = 50.4m!)
        private static readonly Vector3[] NeonCircuitControlPoints =
        {
            new Vector3(  0f, 0f, -58f),
            new Vector3( 40f, 0f, -58f),
            new Vector3( 72f, 0f, -44f),
            new Vector3( 84f, 0f, -16f),
            new Vector3( 82f, 0f,  18f),
            new Vector3( 66f, 0f,  48f),
            new Vector3( 36f, 0f,  62f),
            new Vector3(  6f, 0f,  56f),
            new Vector3(-16f, 0f,  52f),
            new Vector3(-40f, 0f,  60f),
            new Vector3(-68f, 0f,  50f),
            new Vector3(-82f, 0f,  26f),
            new Vector3(-82f, 0f,  -4f),
            new Vector3(-74f, 0f, -34f),
            new Vector3(-54f, 0f, -52f),
            new Vector3(-30f, 0f, -58f),
        };

        // F-259 / F-261: Wipeout Carnival (465m, 22.4m wide, verified minEdgeDot = +0.988, minClearance = 45.5m!)
        private static readonly Vector3[] WipeoutCircuitControlPoints =
        {
            new Vector3(  0f, 0f, -56f),
            new Vector3( 38f, 0f, -56f),
            new Vector3( 68f, 0f, -46f),
            new Vector3( 80f, 0f, -22f),
            new Vector3( 78f, 0f,   8f),
            new Vector3( 62f, 0f,  28f),
            new Vector3( 50f, 0f,  48f),
            new Vector3( 28f, 0f,  60f),
            new Vector3(  0f, 0f,  50f),
            new Vector3(-28f, 0f,  60f),
            new Vector3(-58f, 0f,  52f),
            new Vector3(-76f, 0f,  30f),
            new Vector3(-78f, 0f,   0f),
            new Vector3(-70f, 0f, -30f),
            new Vector3(-52f, 0f, -50f),
            new Vector3(-26f, 0f, -56f),
        };

        // F-259 / F-261: Kitchen Chaos (458m, 22.4m wide, verified minEdgeDot = +0.984, minClearance = 45.9m!)
        private static readonly Vector3[] KitchenCircuitControlPoints =
        {
            new Vector3(  0f, 0f, -56f),
            new Vector3( 40f, 0f, -56f),
            new Vector3( 70f, 0f, -44f),
            new Vector3( 82f, 0f, -16f),
            new Vector3( 74f, 0f,  14f),
            new Vector3( 52f, 0f,  24f),
            new Vector3( 36f, 0f,  42f),
            new Vector3( 16f, 0f,  60f),
            new Vector3(-14f, 0f,  64f),
            new Vector3(-44f, 0f,  58f),
            new Vector3(-68f, 0f,  42f),
            new Vector3(-78f, 0f,  16f),
            new Vector3(-76f, 0f, -16f),
            new Vector3(-62f, 0f, -42f),
            new Vector3(-36f, 0f, -56f),
        };

        // F-259 / F-261: Pinball Madness (466m, 22.4m wide, verified minEdgeDot = +0.998, minClearance = 48.5m!)
        private static readonly Vector3[] PinballCircuitControlPoints =
        {
            new Vector3(  0f, 0f, -56f),
            new Vector3( 38f, 0f, -56f),
            new Vector3( 68f, 0f, -44f),
            new Vector3( 80f, 0f, -14f),
            new Vector3( 78f, 0f,  20f),
            new Vector3( 64f, 0f,  48f),
            new Vector3( 36f, 0f,  60f),
            new Vector3(  0f, 0f,  60f),
            new Vector3(-36f, 0f,  60f),
            new Vector3(-64f, 0f,  48f),
            new Vector3(-80f, 0f,  20f),
            new Vector3(-76f, 0f, -14f),
            new Vector3(-58f, 0f, -40f),
            new Vector3(-32f, 0f, -56f),
        };

        private sealed class CircuitCache
        {
            public RaceTrackSample[] Samples;
            public RaceCheckpoint[] Checkpoints;
            public float TotalLength;
        }

        private static readonly CircuitCache[] _caches = new CircuitCache[9];

        public static bool IsConstructionGravelSample(int sampleIdx)
        {
            return sampleIdx >= 47 && sampleIdx <= 89;
        }

        public static bool IsInsideConstructionCrossover(Vector3 pos, float halfExtent = 9.2f)
        {
            return Mathf.Abs(pos.x - ConstructionCrossoverCenter.x) < halfExtent
                && Mathf.Abs(pos.z - ConstructionCrossoverCenter.z) < halfExtent;
        }

        public static RaceTrackSample[] GetCenterlineSamples()
        {
            return GetCenterlineSamples(GameModeConfig.CurrentRaceMapType);
        }

        public static RaceTrackSample[] GetCenterlineSamples(RaceMapType mapType)
        {
            return EnsureBuilt(mapType).Samples;
        }

        public static RaceCheckpoint[] GetCheckpoints()
        {
            return GetCheckpoints(GameModeConfig.CurrentRaceMapType);
        }

        public static RaceCheckpoint[] GetCheckpoints(RaceMapType mapType)
        {
            return EnsureBuilt(mapType).Checkpoints;
        }

        public static float GetTotalTrackLength()
        {
            return GetTotalTrackLength(GameModeConfig.CurrentRaceMapType);
        }

        public static float GetTotalTrackLength(RaceMapType mapType)
        {
            return EnsureBuilt(mapType).TotalLength;
        }

        private static CircuitCache EnsureBuilt(RaceMapType mapType)
        {
            int idx = Mathf.Clamp((int)mapType, 0, _caches.Length - 1);
            if (_caches[idx] != null)
                return _caches[idx];

            Vector3[] ctrlPts;
            switch (mapType)
            {
                case RaceMapType.ConstructionYard: ctrlPts = ConstructionControlPoints; break;
                case RaceMapType.DesertCanyon:     ctrlPts = DesertCanyonControlPoints; break;
                case RaceMapType.SnowCircuit:      ctrlPts = SnowCircuitControlPoints; break;
                case RaceMapType.NeonCircuit:      ctrlPts = NeonCircuitControlPoints; break;
                case RaceMapType.WipeoutCircuit:   ctrlPts = WipeoutCircuitControlPoints; break;
                case RaceMapType.KitchenCircuit:   ctrlPts = KitchenCircuitControlPoints; break;
                case RaceMapType.PinballCircuit:   ctrlPts = PinballCircuitControlPoints; break;
                default:                           ctrlPts = CoastalControlPoints; break;
            }

            // 1. Oversample raw Catmull-Rom curve for uniform arc-length parameterization
            const int oversample = 640;
            Vector3[] rawPts = new Vector3[oversample];
            float[] rawCumDist = new float[oversample + 1];
            int cpCount = ctrlPts.Length;

            for (int i = 0; i < oversample; i++)
            {
                float u = (float)i / oversample * cpCount;
                int seg = Mathf.FloorToInt(u) % cpCount;
                float localT = u - Mathf.Floor(u);
                Vector3 p0 = ctrlPts[(seg - 1 + cpCount) % cpCount];
                Vector3 p1 = ctrlPts[seg];
                Vector3 p2 = ctrlPts[(seg + 1) % cpCount];
                Vector3 p3 = ctrlPts[(seg + 2) % cpCount];
                rawPts[i] = EvaluateCatmullRom(p0, p1, p2, p3, localT);
                rawPts[i].y = 0f;
            }

            rawCumDist[0] = 0f;
            for (int i = 0; i < oversample; i++)
            {
                Vector3 next = rawPts[(i + 1) % oversample];
                rawCumDist[i + 1] = rawCumDist[i] + Vector3.Distance(rawPts[i], next);
            }
            float totalLength = rawCumDist[oversample];

            // 2. Resample uniformly into RibbonSampleCount evenly-spaced arc-length samples
            RaceTrackSample[] samples = new RaceTrackSample[RibbonSampleCount];
            int rawIdx = 0;
            for (int i = 0; i < RibbonSampleCount; i++)
            {
                float targetDist = ((float)i / RibbonSampleCount) * totalLength;
                while (rawIdx < oversample - 1 && rawCumDist[rawIdx + 1] < targetDist)
                    rawIdx++;

                float segLen = Mathf.Max(0.0001f, rawCumDist[rawIdx + 1] - rawCumDist[rawIdx]);
                float frac = Mathf.Clamp01((targetDist - rawCumDist[rawIdx]) / segLen);
                Vector3 pos = Vector3.Lerp(rawPts[rawIdx], rawPts[(rawIdx + 1) % oversample], frac);
                pos.y = 0f;

                samples[i] = new RaceTrackSample
                {
                    Position = pos,
                    DistanceFromStart = targetDist,
                    Progress01 = (float)i / RibbonSampleCount
                };
            }

            // 3. Compute smooth tangents & right normals for each uniform sample
            for (int i = 0; i < RibbonSampleCount; i++)
            {
                Vector3 prev = samples[(i - 1 + RibbonSampleCount) % RibbonSampleCount].Position;
                Vector3 next = samples[(i + 1) % RibbonSampleCount].Position;
                Vector3 fwd = next - prev;
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.0001f) fwd = Vector3.right;
                fwd.Normalize();
                Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

                samples[i].Forward = fwd;
                samples[i].Right = right;
            }

            // 4. Build evenly spaced checkpoints (CP 0 = Start/Finish line at sample 0)
            RaceCheckpoint[] checkpoints = new RaceCheckpoint[CheckpointCount];
            for (int c = 0; c < CheckpointCount; c++)
            {
                int sampleIdx = (c * RibbonSampleCount) / CheckpointCount;
                RaceTrackSample s = samples[sampleIdx];
                checkpoints[c] = new RaceCheckpoint
                {
                    Index = c,
                    Position = s.Position,
                    Forward = s.Forward,
                    Right = s.Right,
                    Progress01 = s.Progress01
                };
            }

            CircuitCache cache = new CircuitCache
            {
                Samples = samples,
                Checkpoints = checkpoints,
                TotalLength = totalLength
            };
            _caches[idx] = cache;
            return cache;
        }

        private static Vector3 EvaluateCatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * (
                (2f * p1) +
                (-p0 + p2) * t +
                (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                (-p0 + 3f * p1 - 3f * p2 + p3) * t3
            );
        }

        public static RaceTrackSample SampleAtProgress(float progress01)
        {
            return SampleAtProgress(progress01, GameModeConfig.CurrentRaceMapType);
        }

        public static RaceTrackSample SampleAtProgress(float progress01, RaceMapType mapType)
        {
            CircuitCache cache = EnsureBuilt(mapType);
            if (float.IsNaN(progress01) || float.IsInfinity(progress01))
                progress01 = 0f;
            float wrapped = progress01 - Mathf.Floor(progress01);
            if (wrapped < 0f || wrapped >= 1f)
                wrapped = 0f;
            float fIdx = wrapped * RibbonSampleCount;
            int idx0 = ((Mathf.FloorToInt(fIdx) % RibbonSampleCount) + RibbonSampleCount) % RibbonSampleCount;
            int idx1 = (idx0 + 1) % RibbonSampleCount;
            float frac = Mathf.Clamp01(fIdx - Mathf.Floor(fIdx));

            RaceTrackSample a = cache.Samples[idx0];
            RaceTrackSample b = cache.Samples[idx1];

            Vector3 pos = Vector3.Lerp(a.Position, b.Position, frac);
            Vector3 fwd = Vector3.Slerp(a.Forward, b.Forward, frac);
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.0001f) fwd = a.Forward;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

            return new RaceTrackSample
            {
                Position = pos,
                Forward = fwd,
                Right = right,
                DistanceFromStart = wrapped * cache.TotalLength,
                Progress01 = wrapped
            };
        }

        /// <summary>
        /// Projects a world position onto the closest centerline sample on the active circuit.
        /// </summary>
        public static RaceTrackSample ProjectPosition(Vector3 worldPos, out float lateralDistance)
        {
            return ProjectPosition(worldPos, -1f, out lateralDistance, null);
        }

        /// <summary>
        /// Projects a world position onto the circuit centerline. When hintProgress01 >= 0, searches a
        /// wrapped +/-0.16 progress window around the hint first so Figure-8 crossover intersections
        /// (Construction Yard) stay unambiguously locked to the car's active pass!
        /// </summary>
        public static RaceTrackSample ProjectPosition(
            Vector3 worldPos,
            float hintProgress01,
            out float lateralDistance,
            RaceMapType? mapOverride = null)
        {
            RaceMapType mapType = mapOverride ?? GameModeConfig.CurrentRaceMapType;
            CircuitCache cache = EnsureBuilt(mapType);
            Vector3 flat = new Vector3(worldPos.x, 0f, worldPos.z);

            if (hintProgress01 >= 0f)
            {
                float wrappedHint = hintProgress01 - Mathf.Floor(hintProgress01);
                int bestWindowIdx = -1;
                float bestWindowSqr = float.MaxValue;
                const float windowHalf = 0.16f;

                for (int i = 0; i < RibbonSampleCount; i++)
                {
                    float diff = Mathf.Abs(cache.Samples[i].Progress01 - wrappedHint);
                    if (diff > 0.5f) diff = 1f - diff;
                    if (diff > windowHalf) continue;

                    Vector3 d = cache.Samples[i].Position - flat;
                    float sqr = d.x * d.x + d.z * d.z;
                    if (sqr < bestWindowSqr)
                    {
                        bestWindowSqr = sqr;
                        bestWindowIdx = i;
                    }
                }

                float maxAcceptable = GetTrackHalfWidth(mapType) * 1.85f;
                if (bestWindowIdx >= 0 && bestWindowSqr <= maxAcceptable * maxAcceptable)
                    return RefineSampleOnAdjacentSegments(cache, bestWindowIdx, flat, out lateralDistance);
            }

            int bestIdx = 0;
            float bestDistSqr = float.MaxValue;
            for (int i = 0; i < RibbonSampleCount; i++)
            {
                Vector3 d = cache.Samples[i].Position - flat;
                float sqr = d.x * d.x + d.z * d.z;
                if (sqr < bestDistSqr)
                {
                    bestDistSqr = sqr;
                    bestIdx = i;
                }
            }

            return RefineSampleOnAdjacentSegments(cache, bestIdx, flat, out lateralDistance);
        }

        private static RaceTrackSample RefineSampleOnAdjacentSegments(
            CircuitCache cache,
            int bestIdx,
            Vector3 flat,
            out float lateralDistance)
        {
            int n = RibbonSampleCount;
            int prevIdx = (bestIdx - 1 + n) % n;
            int nextIdx = (bestIdx + 1) % n;

            RaceTrackSample prev = cache.Samples[prevIdx];
            RaceTrackSample cur = cache.Samples[bestIdx];
            RaceTrackSample next = cache.Samples[nextIdx];

            Vector3 abA = cur.Position - prev.Position;
            float lenSqA = abA.x * abA.x + abA.z * abA.z;
            float uA = lenSqA > 1e-6f
                ? Mathf.Clamp01(((flat.x - prev.Position.x) * abA.x + (flat.z - prev.Position.z) * abA.z) / lenSqA)
                : 1f;
            Vector3 ptA = new Vector3(prev.Position.x + abA.x * uA, 0f, prev.Position.z + abA.z * uA);
            float dSqA = (flat.x - ptA.x) * (flat.x - ptA.x) + (flat.z - ptA.z) * (flat.z - ptA.z);

            Vector3 abB = next.Position - cur.Position;
            float lenSqB = abB.x * abB.x + abB.z * abB.z;
            float uB = lenSqB > 1e-6f
                ? Mathf.Clamp01(((flat.x - cur.Position.x) * abB.x + (flat.z - cur.Position.z) * abB.z) / lenSqB)
                : 0f;
            Vector3 ptB = new Vector3(cur.Position.x + abB.x * uB, 0f, cur.Position.z + abB.z * uB);
            float dSqB = (flat.x - ptB.x) * (flat.x - ptB.x) + (flat.z - ptB.z) * (flat.z - ptB.z);

            RaceTrackSample s0, s1;
            int idx0;
            float u;
            Vector3 projPos;
            if (dSqA <= dSqB)
            {
                s0 = prev;
                s1 = cur;
                idx0 = prevIdx;
                u = uA;
                projPos = ptA;
                lateralDistance = Mathf.Sqrt(dSqA);
            }
            else
            {
                s0 = cur;
                s1 = next;
                idx0 = bestIdx;
                u = uB;
                projPos = ptB;
                lateralDistance = Mathf.Sqrt(dSqB);
            }

            float wrappedProg = (idx0 + u) / n;
            if (wrappedProg >= 1f) wrappedProg -= 1f;
            if (wrappedProg < 0f) wrappedProg = 0f;

            Vector3 fwd = Vector3.Slerp(s0.Forward, s1.Forward, u);
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.0001f) fwd = s0.Forward;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

            return new RaceTrackSample
            {
                Position = projPos,
                Forward = fwd,
                Right = right,
                DistanceFromStart = wrappedProg * cache.TotalLength,
                Progress01 = wrappedProg
            };
        }

        /// <summary>
        /// Computes 2x2 F1 starting grid poses just behind Start/Finish (CP 0), facing East (+X) toward the gantry.
        /// </summary>
        public static void ComputeStartingGridPose(int slotIndex, out Vector3 position, out Quaternion rotation)
        {
            ComputeStartingGridPose(slotIndex, GameModeConfig.CurrentRaceMapType, out position, out rotation);
        }

        public static void ComputeStartingGridPose(int slotIndex, RaceMapType mapType, out Vector3 position, out Quaternion rotation)
        {
            CircuitCache cache = EnsureBuilt(mapType);
            int clamped = Mathf.Clamp(slotIndex, 0, 3);
            int row = clamped / 2;   // 0 = front row, 1 = back row
            int col = clamped % 2;   // 0 = left lane, 1 = right lane

            float metersBehind = 5.5f + row * 6.4f + col * 1.1f;
            float progressBehind = 1.0f - (metersBehind / Mathf.Max(1f, cache.TotalLength));
            RaceTrackSample sample = SampleAtProgress(progressBehind, mapType);

            float lateralOffset = (col == 0 ? -2.7f : 2.7f);
            position = sample.Position + sample.Right * lateralOffset + Vector3.up * 1.35f;
            rotation = Quaternion.LookRotation(sample.Forward, Vector3.up);
        }

        /// <summary>
        /// Computes 12 well-spaced item box positions around the circuit (skipping the start grid & crossover zones).
        /// </summary>
        public static Vector3[] ComputeItemBoxPositions()
        {
            return ComputeItemBoxPositions(GameModeConfig.CurrentRaceMapType);
        }

        public static Vector3[] ComputeItemBoxPositions(RaceMapType mapType)
        {
            EnsureBuilt(mapType);
            Vector3[] positions = new Vector3[RaceItemBoxCount];
            // Distribute across 6 stations (pairs of 2 boxes side-by-side) at iconic straights & corners!
            float[] stationProgress = mapType == RaceMapType.ConstructionYard
                ? new[] { 0.07f, 0.21f, 0.36f, 0.51f, 0.69f, 0.85f }
                : new[] { 0.08f, 0.22f, 0.37f, 0.54f, 0.72f, 0.86f };
            int idx = 0;
            for (int s = 0; s < stationProgress.Length && idx < RaceItemBoxCount; s++)
            {
                RaceTrackSample sample = SampleAtProgress(stationProgress[s], mapType);
                positions[idx++] = sample.Position - sample.Right * 2.6f + Vector3.up * 1.35f;
                if (idx < RaceItemBoxCount)
                    positions[idx++] = sample.Position + sample.Right * 2.6f + Vector3.up * 1.35f;
            }
            return positions;
        }

        /// <summary>
        /// Computes a Derby-style dynamic top-down camera rig that ALWAYS centers on the true
        /// bounding-box center of ALL active cars and smoothly zooms out so every racer stays on screen.
        /// </summary>
        public static DerbyCameraRigTarget ComputeRaceCameraRig(
            IReadOnlyList<Vector3> allActivePositions,
            IReadOnlyList<Vector3> humanPositions = null)
        {
            if (allActivePositions == null || allActivePositions.Count == 0)
            {
                return new DerbyCameraRigTarget
                {
                    FocusPoint = new Vector3(0f, 1.0f, -44f),
                    CameraOffset = new Vector3(0f, 30f, -18.6f),
                    TargetFov = 58f
                };
            }

            // F-047 & F-268 (#20): In 1P solo + AI, frame ALL active cars per F-047.
            // In 2+ human multiplayer, frame ALL human cars plus nearby rivals within 45m of the human pack
            // so a single lagging CPU bot half a lap behind never zooms human friends out to 128m!
            float minX = float.MaxValue, maxX = float.MinValue;
            float minZ = float.MaxValue, maxZ = float.MinValue;
            if (humanPositions != null && humanPositions.Count >= 2)
            {
                for (int i = 0; i < humanPositions.Count; i++)
                {
                    Vector3 p = humanPositions[i];
                    if (p.x < minX) minX = p.x;
                    if (p.x > maxX) maxX = p.x;
                    if (p.z < minZ) minZ = p.z;
                    if (p.z > maxZ) maxZ = p.z;
                }
                const float nearbyBotMargin = 45f;
                float padMinX = minX - nearbyBotMargin, padMaxX = maxX + nearbyBotMargin;
                float padMinZ = minZ - nearbyBotMargin, padMaxZ = maxZ + nearbyBotMargin;
                for (int i = 0; i < allActivePositions.Count; i++)
                {
                    Vector3 p = allActivePositions[i];
                    if (p.x >= padMinX && p.x <= padMaxX && p.z >= padMinZ && p.z <= padMaxZ)
                    {
                        if (p.x < minX) minX = p.x;
                        if (p.x > maxX) maxX = p.x;
                        if (p.z < minZ) minZ = p.z;
                        if (p.z > maxZ) maxZ = p.z;
                    }
                }
            }
            else
            {
                for (int i = 0; i < allActivePositions.Count; i++)
                {
                    Vector3 p = allActivePositions[i];
                    if (p.x < minX) minX = p.x;
                    if (p.x > maxX) maxX = p.x;
                    if (p.z < minZ) minZ = p.z;
                    if (p.z > maxZ) maxZ = p.z;
                }
            }

            Vector3 center = new Vector3((minX + maxX) * 0.5f, 1.0f, (minZ + maxZ) * 0.5f);
            float spanX = maxX - minX;
            float spanZ = maxZ - minZ;
            float maxSpan = Mathf.Max(spanX, spanZ);

            float fov = Mathf.Lerp(CamMinFov, CamMaxFov, Mathf.Clamp01(maxSpan / 110f));
            float tanHalfV = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            // Generous margin (+22m) and 16:9 horizontal allowance so cars at every corner stay cleanly inside the HUD frame
            float reqHeightZ = (spanZ * 0.5f + 22f) / Mathf.Max(0.25f, tanHalfV);
            float reqHeightX = (spanX * 0.5f + 24f) / Mathf.Max(0.25f, tanHalfV * 1.62f);

            float height = Mathf.Clamp(Mathf.Max(reqHeightZ, reqHeightX), CamMinHeight, CamMaxHeight);
            float backZ = -height * CamBackToHeightRatio;

            return new DerbyCameraRigTarget
            {
                FocusPoint = center,
                CameraOffset = new Vector3(0f, height, backZ),
                TargetFov = fov
            };
        }

        // =========================================================================
        // F-271: PURE DETERMINISTIC ARCADE RACE THRILL & ZERO-FRUSTRATION HELPERS
        // =========================================================================

        public static int ComputeDriftMiniTurboTier(float chargeSeconds)
        {
            if (chargeSeconds >= DriftTier3Sec) return 3;
            if (chargeSeconds >= DriftTier2Sec) return 2;
            if (chargeSeconds >= DriftTier1Sec) return 1;
            return 0;
        }

        public static void GetDriftTurboBurst(int tier, out float speedMultiplier, out float durationSeconds)
        {
            switch (tier)
            {
                case 3:
                    speedMultiplier = 1.50f;
                    durationSeconds = 1.75f;
                    break;
                case 2:
                    speedMultiplier = 1.38f;
                    durationSeconds = 1.30f;
                    break;
                case 1:
                    speedMultiplier = 1.26f;
                    durationSeconds = 0.85f;
                    break;
                default:
                    speedMultiplier = 1.0f;
                    durationSeconds = 0f;
                    break;
            }
        }

        public static bool IsCarInSlipstream(Vector3 followerPos, Vector3 followerForward, Vector3 leaderPos)
        {
            Vector3 toLeader = new Vector3(leaderPos.x - followerPos.x, 0f, leaderPos.z - followerPos.z);
            float distSqr = toLeader.sqrMagnitude;
            if (distSqr < SlipstreamMinDist * SlipstreamMinDist || distSqr > SlipstreamMaxDist * SlipstreamMaxDist)
                return false;
            Vector3 fwd = new Vector3(followerForward.x, 0f, followerForward.z);
            if (fwd.sqrMagnitude < 0.0001f) return false;
            float dot = Vector3.Dot(fwd.normalized, toLeader / Mathf.Sqrt(distSqr));
            return dot >= SlipstreamMinDot;
        }

        /// <summary>
        /// F-271: Preserves forward racing flow (>= 72% forward speed) and biases lateral kicks INWARD
        /// when near the outer curb so comedic obstacle-course contacts feel hilarious and fair without
        /// dead-stopping momentum or cheaply throwing cars off cliffs!
        /// </summary>
        public static Vector3 ComputeRiskRewardObstacleVelocity(
            Vector3 currentVelocity,
            Vector3 trackForward,
            Vector3 trackRight,
            float signedLateralOffset,
            float trackHalfWidth,
            Vector3 rawPushDir,
            float lateralKickSpeed,
            float forwardBonusSpeed)
        {
            Vector3 fwd = new Vector3(trackForward.x, 0f, trackForward.z);
            fwd = fwd.sqrMagnitude > 0.0001f ? fwd.normalized : Vector3.forward;
            Vector3 right = new Vector3(trackRight.x, 0f, trackRight.z);
            right = right.sqrMagnitude > 0.0001f ? right.normalized : Vector3.right;

            Vector3 flatCur = new Vector3(currentVelocity.x, 0f, currentVelocity.z);
            float curFwdSpeed = Mathf.Max(0f, Vector3.Dot(flatCur, fwd));
            float keptFwdSpeed = Mathf.Max(curFwdSpeed * 0.76f, 14.0f) + Mathf.Max(0f, forwardBonusSpeed);

            Vector3 push = new Vector3(rawPushDir.x, 0f, rawPushDir.z);
            float latSign = push.sqrMagnitude > 0.001f ? Mathf.Sign(Vector3.Dot(push.normalized, right)) : 1f;
            if (Mathf.Approximately(latSign, 0f)) latSign = 1f;

            // Near outer track curb -> ALWAYS redirect bump safely inward so obstacles stay fun instead of cheap cliff deaths!
            float edgeRatio = trackHalfWidth > 0.5f ? (Mathf.Abs(signedLateralOffset) / trackHalfWidth) : 0f;
            if (edgeRatio >= 0.52f && Mathf.Sign(signedLateralOffset) == latSign)
                latSign = -Mathf.Sign(signedLateralOffset);

            Vector3 outHoriz = fwd * keptFwdSpeed + right * (latSign * Mathf.Clamp(lateralKickSpeed, 0f, 11.5f));
            return outHoriz;
        }

        /// <summary>
        /// Computes the world target point for CPU AI cars racing on the circuit:
        /// follows spline look-ahead (+14m along track), detours slightly for nearby item boxes,
        /// and aggressively nudges close side-by-side rivals toward the drop-off edge!
        /// </summary>
        public static Vector3 ComputeRaceAiTarget(
            Vector3 carPos,
            float laneBias,
            Vector3? nearbyBoxPos,
            Vector3? nearbyRivalPos,
            float hintProgress01 = -1f,
            RaceMapType? mapOverride = null)
        {
            RaceMapType mapType = mapOverride ?? GameModeConfig.CurrentRaceMapType;
            CircuitCache cache = EnsureBuilt(mapType);
            RaceTrackSample nearest = ProjectPosition(carPos, hintProgress01, out float lateralDist, mapType);

            float halfW = GetTrackHalfWidth(mapType);
            // If close to the cliff edge, pull back smoothly onto the safe centerline first!
            if (lateralDist > halfW * 0.72f)
            {
                float safeLookAhead = (11f / Mathf.Max(1f, cache.TotalLength));
                return SampleAtProgress(nearest.Progress01 + safeLookAhead, mapType).Position;
            }

            float lookAheadProgress = nearest.Progress01 + (13.5f / Mathf.Max(1f, cache.TotalLength));
            RaceTrackSample ahead = SampleAtProgress(lookAheadProgress, mapType);
            float clampedBias = Mathf.Clamp(laneBias, -2.6f, 2.6f);
            Vector3 baseGoal = ahead.Position + ahead.Right * clampedBias;

            // Opportunistic item box pickup if it lies cleanly ahead on the active branch of the track
            if (nearbyBoxPos.HasValue)
            {
                Vector3 toBox = nearbyBoxPos.Value - carPos;
                toBox.y = 0f;
                float boxDist = toBox.magnitude;
                if (boxDist > 1.5f && boxDist < 14f && Vector3.Dot(toBox / boxDist, nearest.Forward) > 0.55f)
                {
                    ProjectPosition(nearbyBoxPos.Value, nearest.Progress01, out float boxLat, mapType);
                    if (boxLat <= halfW * 0.75f)
                        return nearbyBoxPos.Value;
                }
            }

            // Aggressive Need-for-Madness side-ram if a rival is right beside/ahead and safely on the active branch
            if (nearbyRivalPos.HasValue)
            {
                Vector3 toRival = nearbyRivalPos.Value - carPos;
                toRival.y = 0f;
                float rivalDist = toRival.magnitude;
                if (rivalDist > 1.8f && rivalDist < 7.5f && Vector3.Dot(toRival / rivalDist, nearest.Forward) > 0.45f)
                {
                    ProjectPosition(nearbyRivalPos.Value, nearest.Progress01, out float rivalLat, mapType);
                    if (rivalLat <= halfW * 0.65f)
                        return Vector3.Lerp(baseGoal, nearbyRivalPos.Value, 0.52f);
                }
            }

            return baseGoal;
        }

        /// <summary>
        /// Encodes a car's race progress into a single ushort for lightweight online snapshot streaming.
        /// Format: (alive ? 0x8000 : 0) | 0x4000 (registered) | (completedLaps[0..15] << 10) | (passedCheckpoints[0..15] << 6) | progress6Bit.
        /// Unregistered/unused slots encode as 0 so Clients cleanly hide unused HUD pills while KO'd active cars (0x4000) still sync!
        /// </summary>
        public static ushort EncodeProgress(int completedLaps, int passedCheckpoints, float progress01, bool alive)
        {
            int laps = Mathf.Clamp(completedLaps, 0, 15);
            int cps = Mathf.Clamp(passedCheckpoints, 0, 15);
            int p6 = Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(progress01) * 63f), 0, 63);
            int bits = (alive ? 0x8000 : 0) | 0x4000 | (laps << 10) | (cps << 6) | p6;
            return (ushort)bits;
        }

        public static void DecodeProgress(ushort encoded, out int completedLaps, out int passedCheckpoints, out float progress01, out bool alive)
        {
            alive = (encoded & 0x8000) != 0;
            completedLaps = (encoded >> 10) & 0x0F;
            passedCheckpoints = (encoded >> 6) & 0x0F;
            progress01 = (encoded & 0x3F) / 63f;
        }

        public static bool IsEncodedSlotRegistered(ushort encoded) => (encoded & 0x4000) != 0;

        /// <summary>
        /// F-048: Responsive, grippy arcade target yaw rate for Race Mode ONLY (faster & sharper than Derby).
        /// </summary>
        public static float ComputeRaceTargetYawRate(float steerInput, float planarSpeed, float maxSpeed, bool coatedInPaint = false)
        {
            float clampedSteer = Mathf.Clamp(steerInput, -1f, 1f);
            if (Mathf.Abs(clampedSteer) < 0.01f)
                return 0f;

            float speedFrac = maxSpeed > 0.1f ? Mathf.Clamp01(planarSpeed / maxSpeed) : 0f;
            float baseRate = Mathf.Lerp(RaceLowSpeedYawRate, RaceHighSpeedYawRate, speedFrac);
            if (coatedInPaint) baseRate *= 0.72f;
            return clampedSteer * baseRate;
        }

        /// <summary>
        /// F-048: Rapid turn-in and crisp counter-damping for zero oversteer wobble in Race Mode.
        /// </summary>
        public static float StepRaceYawVelocity(float currentYawVel, float targetYawVel, float deltaTime)
        {
            float rate = Mathf.Abs(targetYawVel) > 0.01f ? RaceSteerResponseRate : RaceSteerDampingRate;
            return Mathf.MoveTowards(currentYawVel, targetYawVel, rate * Mathf.Max(0f, deltaTime));
        }

        /// <summary>
        /// F-048: Controlled wheel-to-wheel bump knockback for Race Mode ONLY (~3x lighter than Derby Smash)
        /// so racers trade paint cleanly while still allowing deliberate cliff shoves & item KOs.
        /// </summary>
        public static Vector3 ComputeRaceBumpImpulse(
            Vector3 attackerPos, Vector3 attackerVel,
            Vector3 victimPos, Vector3 victimVel,
            out float stunDuration)
        {
            stunDuration = 0f;
            Vector3 pushDir = victimPos - attackerPos;
            pushDir.y = 0f;
            if (pushDir.sqrMagnitude < 0.0001f)
                pushDir = new Vector3(attackerVel.x, 0f, attackerVel.z);
            if (pushDir.sqrMagnitude < 0.0001f)
                pushDir = Vector3.forward;
            pushDir.Normalize();

            Vector3 atkFlat = new Vector3(attackerVel.x, 0f, attackerVel.z);
            Vector3 vicFlat = new Vector3(victimVel.x, 0f, victimVel.z);

            float closingSpeed = Mathf.Max(0f, Vector3.Dot(atkFlat - vicFlat, pushDir));
            float atkToward = Mathf.Max(0f, Vector3.Dot(atkFlat, pushDir));
            float vicToward = Mathf.Max(0f, Vector3.Dot(vicFlat, -pushDir));

            // Light incidental rubs stay gentle; only a dominant faster attacker delivers a crisp shove
            if (closingSpeed < 2.2f && atkToward < 4.0f)
                return Vector3.zero;

            float impactScore = closingSpeed * 0.65f + Mathf.Max(0f, atkToward - vicToward) * 0.45f;
            if (impactScore < 1.8f)
                return Vector3.zero;

            float t = Mathf.Clamp01((impactScore - 1.8f) / 18f);
            float horizImpulse = Mathf.Lerp(RaceBumpMinImpulse, RaceBumpMaxImpulse, t);
            float upPop = Mathf.Lerp(RaceBumpMinUpwardPop, RaceBumpMaxUpwardPop, t);

            // Brief micro-stagger ONLY on strong direct hits (normal side-rubs keep 100% steering control!)
            if (t > 0.45f)
                stunDuration = Mathf.Lerp(0.05f, RaceBumpStunMaxDuration, (t - 0.45f) / 0.55f);

            return new Vector3(pushDir.x * horizImpulse, upPop, pushDir.z * horizImpulse);
        }

        private static Vector3 ComputeCentroid(IReadOnlyList<Vector3> pts)
        {
            Vector3 sum = Vector3.zero;
            for (int i = 0; i < pts.Count; i++)
                sum += pts[i];
            return sum / pts.Count;
        }

        private static float ComputeMaxSpread(IReadOnlyList<Vector3> pts, Vector3 centroid)
        {
            float maxDist = 0f;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 d = pts[i] - centroid;
                d.y = 0f;
                float dist = d.magnitude;
                if (dist > maxDist) maxDist = dist;
            }
            return maxDist * 2f;
        }

        /// <summary>
        /// Deterministic per-match checkpoint, lap, standing, and dual win-condition state machine.
        /// </summary>
        public class RaceProgressTracker
        {
            private readonly int _totalLaps;
            private readonly RaceMapType _mapType;
            private readonly RaceCheckpoint[] _checkpoints;

            private readonly bool[] _registered = new bool[4];
            private readonly bool[] _alive = new bool[4];
            private readonly int[] _completedLaps = new int[4];
            private readonly int[] _nextCheckpoint = new int[4];
            private readonly int[] _lastPassedCheckpoint = new int[4];
            private readonly float[] _splineProgress = new float[4];

            private int _initialActiveCount;
            private int _raceWinnerSlot = -1;

            public int TotalLapsTarget => _totalLaps;
            public int InitialActiveCount => _initialActiveCount;
            public RaceMapType MapType => _mapType;

            public RaceProgressTracker(int totalLaps = TotalLaps, RaceMapType? mapType = null)
            {
                _totalLaps = Mathf.Max(1, totalLaps);
                _mapType = mapType ?? GameModeConfig.CurrentRaceMapType;
                _checkpoints = GetCheckpoints(_mapType);
            }

            public void RegisterActiveCars(int activeCount)
            {
                int count = Mathf.Clamp(activeCount, 1, 4);
                bool[] mask = new bool[4];
                for (int i = 0; i < count; i++)
                    mask[i] = true;
                RegisterActiveSlots(mask);
            }

            public void RegisterActiveSlots(bool[] activeMask)
            {
                _raceWinnerSlot = -1;
                int count = 0;

                for (int i = 0; i < 4; i++)
                {
                    bool active = activeMask != null && i < activeMask.Length && activeMask[i];
                    _registered[i] = active;
                    _alive[i] = active;
                    _completedLaps[i] = 0;
                    _nextCheckpoint[i] = 1; // Cars begin right behind CP 0 (Start/Finish)
                    _lastPassedCheckpoint[i] = 0;
                    _splineProgress[i] = 0f;
                    if (active) count++;
                }

                if (count == 0)
                {
                    _registered[0] = true;
                    _alive[0] = true;
                    count = 1;
                }
                _initialActiveCount = count;
            }

            /// <summary>
            /// Updates a car's position & alive state; returns true if the car just completed a full lap!
            /// </summary>
            public bool UpdateCar(int slot, Vector3 worldPos, bool isAlive)
            {
                if (slot < 0 || slot >= 4 || !_registered[slot])
                    return false;

                _alive[slot] = isAlive;
                if (!isAlive)
                    return false;

                // Continuous spline progress for tie-breaking standings within the same checkpoint sector.
                // Pass previous spline progress as hint so Figure-8 crossover intersections stay locked to the active pass!
                RaceTrackSample projected = ProjectPosition(worldPos, _splineProgress[slot], out _, _mapType);
                _splineProgress[slot] = projected.Progress01;

                int expected = _nextCheckpoint[slot];
                // Allow matching expected CP OR skipping 1 intermediate CP (e.g. if launched over an apex by Spatula/Bomb),
                // EXCEPT never allow skipping straight to Start/Finish (0) before hitting the final sector!
                bool matchedExpected = IsNearCheckpoint(worldPos, _checkpoints[expected]);
                int skipCandidate = (expected + 1) % _checkpoints.Length;
                bool allowSkip = expected != 0 && skipCandidate != 0;
                bool matchedSkip = allowSkip && IsNearCheckpoint(worldPos, _checkpoints[skipCandidate]);

                if (!matchedExpected && !matchedSkip)
                    return false;

                int hitIndex = matchedExpected ? expected : skipCandidate;
                _lastPassedCheckpoint[slot] = hitIndex;

                if (hitIndex == 0)
                {
                    // Crossed Start/Finish after completing all checkpoints in order!
                    _completedLaps[slot]++;
                    _nextCheckpoint[slot] = 1;
                    if (_completedLaps[slot] >= _totalLaps && _raceWinnerSlot < 0)
                        _raceWinnerSlot = slot;
                    return true;
                }

                _nextCheckpoint[slot] = (hitIndex + 1) % _checkpoints.Length;
                return false;
            }

            public void MarkEliminated(int slot)
            {
                if (slot < 0 || slot >= 4 || !_registered[slot]) return;
                _alive[slot] = false;
            }

            public int GetCompletedLaps(int slot) => (slot >= 0 && slot < 4) ? _completedLaps[slot] : 0;

            public float GetSplineProgress(int slot) => (slot >= 0 && slot < 4) ? _splineProgress[slot] : 0f;

            public int GetDisplayLap(int slot)
            {
                if (slot < 0 || slot >= 4) return 1;
                return Mathf.Clamp(_completedLaps[slot] + 1, 1, _totalLaps);
            }

            public int GetPassedCheckpoints(int slot)
            {
                if (slot < 0 || slot >= 4) return 0;
                // When NextCheckpoint == 0, car has passed CP 1..7 (7 checkpoints this lap).
                // When NextCheckpoint == 1, car has passed 0 checkpoints this lap.
                int next = _nextCheckpoint[slot];
                return next == 0 ? (_checkpoints.Length - 1) : (next - 1);
            }

            public int GetLastPassedCheckpointIndex(int slot)
            {
                if (slot < 0 || slot >= 4) return 0;
                return _lastPassedCheckpoint[slot];
            }

            public RaceCheckpoint GetRespawnCheckpoint(int slot)
            {
                int idx = GetLastPassedCheckpointIndex(slot);
                return _checkpoints[Mathf.Clamp(idx, 0, _checkpoints.Length - 1)];
            }

            public bool IsCarAlive(int slot) => slot >= 0 && slot < 4 && _registered[slot] && _alive[slot];

            public ushort GetEncodedProgress(int slot)
            {
                if (slot < 0 || slot >= 4 || !_registered[slot]) return 0;
                return EncodeProgress(_completedLaps[slot], GetPassedCheckpoints(slot), _splineProgress[slot], _alive[slot]);
            }

            public void ApplyEncodedProgress(int slot, ushort encoded)
            {
                if (slot < 0 || slot >= 4) return;
                if (!IsEncodedSlotRegistered(encoded))
                {
                    _registered[slot] = false;
                    _alive[slot] = false;
                    return;
                }
                DecodeProgress(encoded, out int laps, out int cps, out float prog, out bool alive);
                _registered[slot] = true;
                _completedLaps[slot] = laps;
                _nextCheckpoint[slot] = (cps >= _checkpoints.Length - 1) ? 0 : (cps + 1);
                _lastPassedCheckpoint[slot] = Mathf.Clamp(cps, 0, _checkpoints.Length - 1);
                _splineProgress[slot] = prog;
                _alive[slot] = alive;
            }

            /// <summary>
            /// Dual Need-for-Madness win condition:
            /// 1) First car to complete TotalLaps (3) wins by race (wonByRace = true).
            /// 2) If started with >= 2 cars and only 1 car remains alive, last car standing wins by KO (wonByRace = false).
            /// </summary>
            public bool TryGetWinner(out int winnerSlot, out bool wonByRace)
            {
                if (_raceWinnerSlot >= 0)
                {
                    winnerSlot = _raceWinnerSlot;
                    wonByRace = true;
                    return true;
                }

                if (_initialActiveCount >= 2)
                {
                    int aliveCount = 0;
                    int lastAlive = -1;
                    for (int i = 0; i < 4; i++)
                    {
                        if (_registered[i] && _alive[i])
                        {
                            aliveCount++;
                            lastAlive = i;
                        }
                    }
                    if (aliveCount == 1 && lastAlive >= 0)
                    {
                        winnerSlot = lastAlive;
                        wonByRace = false;
                        return true;
                    }
                }

                winnerSlot = -1;
                wonByRace = false;
                return false;
            }

            public List<RaceCarStanding> GetRankedStandings()
            {
                var list = new List<RaceCarStanding>(4);
                for (int i = 0; i < 4; i++)
                {
                    if (!_registered[i]) continue;
                    list.Add(new RaceCarStanding
                    {
                        SlotIndex = i,
                        CompletedLaps = _completedLaps[i],
                        PassedCheckpoints = GetPassedCheckpoints(i),
                        SplineProgress01 = _splineProgress[i],
                        Alive = _alive[i],
                        Rank = 1
                    });
                }

                list.Sort((a, b) =>
                {
                    if (a.Alive != b.Alive) return a.Alive ? -1 : 1;
                    if (a.CompletedLaps != b.CompletedLaps) return b.CompletedLaps.CompareTo(a.CompletedLaps);
                    if (a.PassedCheckpoints != b.PassedCheckpoints) return b.PassedCheckpoints.CompareTo(a.PassedCheckpoints);

                    // Avoid wrap-around glitch right behind CP0 (t ~ 0.97 when PassedCheckpoints == 0)
                    float progA = (a.PassedCheckpoints == 0 && a.SplineProgress01 > 0.75f) ? a.SplineProgress01 - 1f : a.SplineProgress01;
                    float progB = (b.PassedCheckpoints == 0 && b.SplineProgress01 > 0.75f) ? b.SplineProgress01 - 1f : b.SplineProgress01;
                    int cmp = progB.CompareTo(progA);
                    return cmp != 0 ? cmp : a.SlotIndex.CompareTo(b.SlotIndex);
                });

                for (int i = 0; i < list.Count; i++)
                {
                    var s = list[i];
                    s.Rank = i + 1;
                    list[i] = s;
                }
                return list;
            }

            private bool IsNearCheckpoint(Vector3 worldPos, RaceCheckpoint cp)
            {
                float dx = worldPos.x - cp.Position.x;
                float dz = worldPos.z - cp.Position.z;
                float rad = GetCheckpointTriggerRadius(_mapType);
                return (dx * dx + dz * dz) <= (rad * rad);
            }
        }

        // =========================================================================
        // F-165: SERIALIZED, HYSTERESIS-STABILIZED RACE STANDINGS HUD CONTROLLER
        // Prevents frantic ("epileptic") position swapping when cars race close
        // together: every committed UI position change completes its full smooth
        // glide + brief settle hold before the next position swap can begin, and
        // tiny neck-and-neck leads must persist before swapping!
        // =========================================================================
        public enum StandingsHudUpdateResult
        {
            Unchanged = 0,
            Initialized = 1,
            Swapped = 2
        }

        public const float StandingsSwapTransitionDuration = 0.58f;
        public const float StandingsPostSwapHoldDuration = 0.42f;
        public const float StandingsSwapHysteresisProgress = 0.022f; // > Online 1/63 (~0.0159) quantization step
        public const float StandingsCloseSwapDwellSeconds = 0.45f;

        /// <summary>
        /// Continuous anti-cheat-bounded total race progress in lap units (smooth across
        /// both intermediate checkpoint triggers and Start/Finish wrap-around).
        /// </summary>
        public static float ComputeContinuousRaceProgress(RaceCarStanding s, int totalLapsTarget = TotalLaps)
        {
            float lapProg = s.SplineProgress01;
            if (s.PassedCheckpoints == 0 && lapProg > 0.75f)
                lapProg -= 1f;
            else if (s.PassedCheckpoints >= CheckpointCount - 1 && lapProg < 0.25f)
                lapProg += 1f;

            float cpCenter = (float)s.PassedCheckpoints / CheckpointCount;
            float minAllowed = cpCenter - 0.15f;
            float maxAllowed = (s.PassedCheckpoints >= CheckpointCount - 1)
                ? 1.08f
                : (float)(s.PassedCheckpoints + 2) / CheckpointCount + 0.06f;

            lapProg = Mathf.Clamp(lapProg, minAllowed, maxAllowed);
            if (s.CompletedLaps >= totalLapsTarget)
                return s.CompletedLaps + 1f + Mathf.Max(0f, lapProg);
            return s.CompletedLaps + lapProg;
        }

        public class RaceStandingsHudSmoother
        {
            private readonly float _transitionDuration;
            private readonly float _postSwapHoldDuration;
            private readonly float _hysteresisProgress;
            private readonly float _closeDwellSeconds;
            private readonly int _totalLapsTarget;

            private readonly List<RaceCarStanding> _displayed = new List<RaceCarStanding>(4);
            private readonly int[] _candidateSlots = new int[4];
            private readonly RaceCarStanding[] _latestBySlot = new RaceCarStanding[4];
            private readonly bool[] _presentInRaw = new bool[4];
            private readonly int[] _rawRankBySlot = new int[4];
            private readonly float[] _progressBySlot = new float[4];
            private readonly float[,] _pairAheadDwell = new float[4, 4];
            private readonly int[] _prevRankBySlot = { -1, -1, -1, -1 };
            private readonly int[] _curRankBySlot = { -1, -1, -1, -1 };

            private bool _initialized;
            private float _transitionTimer;
            private float _settleHoldTimer;

            public IReadOnlyList<RaceCarStanding> DisplayedStandings => _displayed;
            public bool IsTransitioning => _transitionTimer > 0f;
            public bool IsInSettleHold => _transitionTimer <= 0f && _settleHoldTimer > 0f;
            public bool IsBusy => _transitionTimer > 0f || _settleHoldTimer > 0f;

            public float TransitionProgress01
            {
                get
                {
                    if (_transitionTimer <= 0f || _transitionDuration <= 0.0001f) return 1f;
                    return Mathf.Clamp01(1f - (_transitionTimer / _transitionDuration));
                }
            }

            public int GetPreviousRank(int slotIndex) => (slotIndex >= 0 && slotIndex < 4) ? _prevRankBySlot[slotIndex] : -1;
            public int GetCurrentRank(int slotIndex) => (slotIndex >= 0 && slotIndex < 4) ? _curRankBySlot[slotIndex] : -1;

            public RaceStandingsHudSmoother(
                float transitionDuration = StandingsSwapTransitionDuration,
                float postSwapHoldDuration = StandingsPostSwapHoldDuration,
                float hysteresisProgress = StandingsSwapHysteresisProgress,
                float closeDwellSeconds = StandingsCloseSwapDwellSeconds,
                int totalLapsTarget = TotalLaps)
            {
                _transitionDuration = Mathf.Max(0.05f, transitionDuration);
                _postSwapHoldDuration = Mathf.Max(0f, postSwapHoldDuration);
                _hysteresisProgress = Mathf.Max(0f, hysteresisProgress);
                _closeDwellSeconds = Mathf.Max(0f, closeDwellSeconds);
                _totalLapsTarget = Mathf.Max(1, totalLapsTarget);
            }

            public void Reset()
            {
                _initialized = false;
                _transitionTimer = 0f;
                _settleHoldTimer = 0f;
                _displayed.Clear();
                for (int i = 0; i < 4; i++)
                {
                    _prevRankBySlot[i] = -1;
                    _curRankBySlot[i] = -1;
                    for (int j = 0; j < 4; j++)
                        _pairAheadDwell[i, j] = 0f;
                }
            }

            public StandingsHudUpdateResult Update(IReadOnlyList<RaceCarStanding> rawStandings, float dt)
            {
                float safeDt = Mathf.Max(0f, dt);
                for (int i = 0; i < 4; i++)
                {
                    _presentInRaw[i] = false;
                    _rawRankBySlot[i] = 99;
                    _progressBySlot[i] = -999f;
                }

                int rawCount = rawStandings != null ? Mathf.Min(rawStandings.Count, 4) : 0;
                bool hasRaceWinner = false;
                for (int i = 0; i < rawCount; i++)
                {
                    RaceCarStanding s = rawStandings[i];
                    int slot = Mathf.Clamp(s.SlotIndex, 0, 3);
                    if (_presentInRaw[slot]) continue;
                    _presentInRaw[slot] = true;
                    _latestBySlot[slot] = s;
                    _rawRankBySlot[slot] = i;
                    _progressBySlot[slot] = ComputeContinuousRaceProgress(s, _totalLapsTarget);
                    if (s.Alive && s.CompletedLaps >= _totalLapsTarget)
                        hasRaceWinner = true;
                }

                // Update pairwise continuous lead timers (independent per pair so back-of-pack noise never starves front overtakes)
                for (int b = 0; b < 4; b++)
                {
                    for (int a = 0; a < 4; a++)
                    {
                        if (a == b || !_presentInRaw[b] || !_presentInRaw[a])
                        {
                            _pairAheadDwell[b, a] = 0f;
                            continue;
                        }

                        if (_rawRankBySlot[b] < _rawRankBySlot[a])
                            _pairAheadDwell[b, a] = Mathf.Min(10f, _pairAheadDwell[b, a] + safeDt);
                        else
                            _pairAheadDwell[b, a] = 0f;
                    }
                }

                // First frame or structural change in registered slot set -> snap cleanly without sliding
                if (!_initialized || HasRegisteredSlotSetChanged(rawCount))
                {
                    _displayed.Clear();
                    for (int i = 0; i < 4; i++)
                    {
                        _prevRankBySlot[i] = -1;
                        _curRankBySlot[i] = -1;
                    }

                    for (int i = 0; i < rawCount; i++)
                    {
                        RaceCarStanding s = rawStandings[i];
                        int slot = Mathf.Clamp(s.SlotIndex, 0, 3);
                        s.Rank = i + 1;
                        _displayed.Add(s);
                        _prevRankBySlot[slot] = i;
                        _curRankBySlot[slot] = i;
                    }

                    _initialized = true;
                    _transitionTimer = 0f;
                    _settleHoldTimer = 0f;
                    return StandingsHudUpdateResult.Initialized;
                }

                // 1. Strict serialization: if a position swap slide is currently running, let it finish completely!
                if (_transitionTimer > 0f)
                {
                    _transitionTimer = Mathf.Max(0f, _transitionTimer - safeDt);
                    if (_transitionTimer <= 0f)
                        _settleHoldTimer = hasRaceWinner ? 0f : _postSwapHoldDuration;

                    RefreshDisplayedMetadataOnly();
                    return StandingsHudUpdateResult.Unchanged;
                }

                // 2. Post-swap settle hold: let the player's eyes read the settled positions before starting another swap!
                if (_settleHoldTimer > 0f)
                {
                    _settleHoldTimer = Mathf.Max(0f, _settleHoldTimer - safeDt);
                    if (_settleHoldTimer > 0f && !hasRaceWinner)
                    {
                        RefreshDisplayedMetadataOnly();
                        return StandingsHudUpdateResult.Unchanged;
                    }
                }

                // 3. Idle & ready: build stabilized target order via pairwise hysteresis + close-overtake dwell
                int n = _displayed.Count;
                for (int i = 0; i < n; i++)
                    _candidateSlots[i] = _displayed[i].SlotIndex;

                for (int pass = 0; pass < n; pass++)
                {
                    bool swappedAny = false;
                    for (int k = 0; k < n - 1; k++)
                    {
                        int slotA = _candidateSlots[k];
                        int slotB = _candidateSlots[k + 1];
                        if (ShouldSwapAdjacent(slotA, slotB))
                        {
                            _candidateSlots[k] = slotB;
                            _candidateSlots[k + 1] = slotA;
                            swappedAny = true;
                        }
                    }
                    if (!swappedAny) break;
                }

                bool orderChanged = false;
                for (int i = 0; i < n; i++)
                {
                    if (_candidateSlots[i] != _displayed[i].SlotIndex)
                    {
                        orderChanged = true;
                        break;
                    }
                }

                if (!orderChanged)
                {
                    RefreshDisplayedMetadataOnly();
                    return StandingsHudUpdateResult.Unchanged;
                }

                // Commit the new stabilized order and lock transitions until this swap animation + settle completes!
                for (int i = 0; i < n; i++)
                {
                    int oldSlot = _displayed[i].SlotIndex;
                    _prevRankBySlot[oldSlot] = i;
                }

                _displayed.Clear();
                for (int i = 0; i < n; i++)
                {
                    int slot = _candidateSlots[i];
                    RaceCarStanding s = _latestBySlot[slot];
                    s.Rank = i + 1;
                    _displayed.Add(s);
                    _curRankBySlot[slot] = i;
                }

                _transitionTimer = _transitionDuration;
                _settleHoldTimer = 0f;
                return StandingsHudUpdateResult.Swapped;
            }

            private bool HasRegisteredSlotSetChanged(int rawCount)
            {
                if (_displayed.Count != rawCount) return true;
                for (int i = 0; i < _displayed.Count; i++)
                {
                    int slot = _displayed[i].SlotIndex;
                    if (slot < 0 || slot >= 4 || !_presentInRaw[slot])
                        return true;
                }
                return false;
            }

            private void RefreshDisplayedMetadataOnly()
            {
                for (int i = 0; i < _displayed.Count; i++)
                {
                    int slot = _displayed[i].SlotIndex;
                    if (slot >= 0 && slot < 4 && _presentInRaw[slot])
                    {
                        RaceCarStanding updated = _latestBySlot[slot];
                        updated.Rank = i + 1;
                        _displayed[i] = updated;
                    }
                }
            }

            private bool ShouldSwapAdjacent(int slotAhead, int slotBehind)
            {
                if (_rawRankBySlot[slotBehind] >= _rawRankBySlot[slotAhead])
                    return false;

                RaceCarStanding a = _latestBySlot[slotAhead];
                RaceCarStanding b = _latestBySlot[slotBehind];

                // Alive car always overtakes an eliminated car cleanly
                if (!a.Alive && b.Alive) return true;
                if (a.Alive && !b.Alive) return false;

                // Race winner always overtakes unfinished cars cleanly
                if (b.CompletedLaps >= _totalLapsTarget && a.CompletedLaps < _totalLapsTarget) return true;

                // Decisive lead margin (> ~2 car lengths and > Online quantization step) swaps right away when HUD is idle
                float leadDelta = _progressBySlot[slotBehind] - _progressBySlot[slotAhead];
                if (leadDelta >= _hysteresisProgress) return true;

                // Neck-and-neck lead must be held continuously for _closeDwellSeconds before triggering a UI swap
                return _pairAheadDwell[slotBehind, slotAhead] >= _closeDwellSeconds;
            }
        }
    }
}
