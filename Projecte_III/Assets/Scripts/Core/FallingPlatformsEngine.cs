using System;
using System.Collections.Generic;
using UnityEngine;

namespace MotorBrawl.Core
{
    public enum FallingPlatformPhase : byte
    {
        Idle = 0,
        Warning = 1,
        Dropping = 2,
        DroppedHold = 3,
        Rising = 4
    }

    /// <summary>
    /// F-186: Pure, deterministic core geometry, cycle state machine, safe-platform selection,
    /// respawn safety, dynamic camera framing, and platform-aware AI navigation for the
    /// Falling Platforms Arena ("Plataformes que Cauen" — TF2 Bumper Cars style).
    /// - 3x3 grid of 9 distinct color-coded/numbered platforms (indices 0..8, displayed as #1..#9).
    /// - Each cycle alerts which platform(s) stay safe, shakes & warns doomed platforms, drops all
    ///   non-safe platforms into the abyss, holds the surviving island(s) for intense smash brawls,
    ///   then raises every platform smoothly back flush for the next round.
    /// </summary>
    public static class FallingPlatformsEngine
    {
        public const int GridCols = 3;
        public const int GridRows = 3;
        public const int TileCount = GridCols * GridRows; // 9 platforms (#1..#9)
        public const ushort AllTilesMask = (1 << TileCount) - 1; // 0x1FF

        public const float TileSize = 18.8f;
        public const float TileVisualHalfSize = TileSize * 0.5f;
        public const float TileStride = 19.6f; // 0.8m crisp glowing trim channel between tiles
        public const float TileColliderSize = 19.52f; // Nearly flush collider so wheels glide across seams cleanly
        public const float TileThickness = 2.8f;
        public const float GridHalfExtent = TileStride + TileVisualHalfSize; // 29.0m from center to outer edge
        public const float EffectiveArenaRadius = 34.5f;

        // Vertical motion & drop constants
        public const float DropDepthY = -42.0f;
        public const float ColliderDropCutoffNormalized = 0.14f;
        public const float ColliderRiseEnableNormalized = 0.86f;

        // Phase durations (tuned for readable, tense, non-stop arcade rhythm!)
        public const float IdleDuration = 3.8f;
        public const float WarningDuration = 4.2f;
        public const float DroppingDuration = 0.72f;
        public const float DroppedHoldDuration = 3.4f;
        public const float RisingDuration = 0.95f;

        // Dynamic camera framing keeping the full 3x3 grid + glowing safe beacons readable at all times
        public const float CameraMinHeight = 46.0f;
        public const float CameraMaxHeight = 56.0f;
        public const float CameraMinBackOffset = -34.0f;
        public const float CameraMaxBackOffset = -42.0f;
        public const float CameraMinFov = 58f;
        public const float CameraMaxFov = 64f;
        public const float CameraFocusClampRatio = 0.24f;

        // Distinct vivid MotorBrawl '98 arcade colors for tiles #1..#9
        public static readonly Color[] TilePalette =
        {
            new Color(0.95f, 0.24f, 0.28f, 1f), // #1 NW Crimson Red
            new Color(0.18f, 0.56f, 0.98f, 1f), // #2 N  Cobalt Blue
            new Color(0.98f, 0.78f, 0.14f, 1f), // #3 NE Sun Gold
            new Color(0.18f, 0.80f, 0.42f, 1f), // #4 W  Emerald Green
            new Color(0.62f, 0.30f, 0.94f, 1f), // #5 C  Royal Purple
            new Color(0.98f, 0.48f, 0.14f, 1f), // #6 E  Tangerine Orange
            new Color(0.12f, 0.78f, 0.90f, 1f), // #7 SW Cyan Aqua
            new Color(0.95f, 0.30f, 0.68f, 1f), // #8 S  Hot Magenta
            new Color(0.56f, 0.86f, 0.20f, 1f)  // #9 SE Lime Mint
        };

        // 4 diagonal corner platforms for balanced symmetrical car spawns (#1 NW, #9 SE, #3 NE, #7 SW)
        private static readonly int[] CornerSpawnTileOrder = { 0, 8, 2, 6, 1, 7, 3, 5 };

        public static int GetTileRow(int tileIndex) => Mathf.Clamp(tileIndex, 0, TileCount - 1) / GridCols;
        public static int GetTileCol(int tileIndex) => Mathf.Clamp(tileIndex, 0, TileCount - 1) % GridCols;

        public static Vector3 GetTileCenterLocal(int tileIndex)
        {
            int idx = Mathf.Clamp(tileIndex, 0, TileCount - 1);
            int row = idx / GridCols;
            int col = idx % GridCols;
            float x = (col - 1) * TileStride;
            float z = (1 - row) * TileStride; // Row 0 = North (+Z), Row 2 = South (-Z)
            return new Vector3(x, 0f, z);
        }

        public static Vector3 GetTileCenterWorld(int tileIndex, Vector3 arenaCenter)
        {
            return arenaCenter + GetTileCenterLocal(tileIndex);
        }

        public static int GetTileIndexAtPosition(Vector3 worldPos, Vector3 arenaCenter)
        {
            float dx = worldPos.x - arenaCenter.x;
            float dz = worldPos.z - arenaCenter.z;
            if (Mathf.Abs(dx) > GridHalfExtent + 0.6f || Mathf.Abs(dz) > GridHalfExtent + 0.6f)
                return -1;

            int col = Mathf.RoundToInt(dx / TileStride) + 1;
            int row = 1 - Mathf.RoundToInt(dz / TileStride);
            if (col < 0 || col >= GridCols || row < 0 || row >= GridRows)
                return -1;

            int idx = row * GridCols + col;
            Vector3 c = GetTileCenterWorld(idx, arenaCenter);
            float halfBound = TileStride * 0.5f;
            if (Mathf.Abs(worldPos.x - c.x) > halfBound || Mathf.Abs(worldPos.z - c.z) > halfBound)
                return -1;

            return idx;
        }

        public static bool IsTileSafe(int tileIndex, ushort safeMask)
        {
            if (tileIndex < 0 || tileIndex >= TileCount) return false;
            return (safeMask & (1 << tileIndex)) != 0;
        }

        public static int CountSafeTiles(ushort safeMask)
        {
            int count = 0;
            for (int i = 0; i < TileCount; i++)
            {
                if ((safeMask & (1 << i)) != 0) count++;
            }
            return count;
        }

        public static bool IsTileSolid(int tileIndex, FallingPlatformPhase phase, ushort safeMask, float phaseNormalizedT)
        {
            if (tileIndex < 0 || tileIndex >= TileCount) return false;
            if (phase == FallingPlatformPhase.Idle || phase == FallingPlatformPhase.Warning)
                return true;
            if (IsTileSafe(tileIndex, safeMask))
                return true;
            if (phase == FallingPlatformPhase.Dropping)
                return phaseNormalizedT < ColliderDropCutoffNormalized;
            if (phase == FallingPlatformPhase.Rising)
                return phaseNormalizedT >= ColliderRiseEnableNormalized;
            return false; // DroppedHold
        }

        public static bool IsPointOverSolidPlatform(
            Vector3 worldPos,
            Vector3 arenaCenter,
            FallingPlatformPhase phase,
            ushort safeMask,
            float phaseNormalizedT,
            float edgeMargin = 1.0f)
        {
            int idx = GetTileIndexAtPosition(worldPos, arenaCenter);
            if (idx < 0) return false;
            if (!IsTileSolid(idx, phase, safeMask, phaseNormalizedT)) return false;

            Vector3 c = GetTileCenterWorld(idx, arenaCenter);
            float allowedHalf = Mathf.Max(1.0f, TileVisualHalfSize - edgeMargin);
            return Mathf.Abs(worldPos.x - c.x) <= allowedHalf && Mathf.Abs(worldPos.z - c.z) <= allowedHalf;
        }

        public static float GetPhaseDuration(FallingPlatformPhase phase)
        {
            switch (phase)
            {
                case FallingPlatformPhase.Warning: return WarningDuration;
                case FallingPlatformPhase.Dropping: return DroppingDuration;
                case FallingPlatformPhase.DroppedHold: return DroppedHoldDuration;
                case FallingPlatformPhase.Rising: return RisingDuration;
                default: return IdleDuration;
            }
        }

        public static int GetSafeTileCountForCycle(int cycleIndex)
        {
            int c = Mathf.Max(0, cycleIndex);
            if (c <= 1) return 3; // Warm-up: 3 safe tiles
            if (c <= 3) return 2; // Mid-game: 2 safe tiles
            // Late-game: intense 1-tile King-of-the-Hill with occasional 2-tile variety every 3rd round
            return ((c - 4) % 3 == 2) ? 2 : 1;
        }

        /// <summary>
        /// Deterministically selects a fresh bitmask of safe platforms for the upcoming cycle,
        /// avoiding repeating the exact previous safeMask.
        /// </summary>
        public static ushort PickSafeTileMask(int cycleIndex, ushort previousSafeMask, System.Random rng)
        {
            int desiredCount = Mathf.Clamp(GetSafeTileCountForCycle(cycleIndex), 1, 4);
            var pool = new List<int>(TileCount);

            for (int attempt = 0; attempt < 12; attempt++)
            {
                pool.Clear();
                for (int i = 0; i < TileCount; i++) pool.Add(i);

                ushort mask = 0;
                for (int pick = 0; pick < desiredCount && pool.Count > 0; pick++)
                {
                    int rIdx = rng != null ? rng.Next(0, pool.Count) : UnityEngine.Random.Range(0, pool.Count);
                    int tile = pool[rIdx];
                    pool.RemoveAt(rIdx);
                    mask |= (ushort)(1 << tile);
                }

                if (mask != 0 && mask != previousSafeMask)
                    return mask;
            }

            // Deterministic fallback guaranteed distinct from previousSafeMask
            int fallbackTile = (Mathf.Max(0, cycleIndex) * 4 + 4) % TileCount;
            ushort fallback = (ushort)(1 << fallbackTile);
            if (fallback == previousSafeMask)
                fallback = (ushort)(1 << ((fallbackTile + 1) % TileCount));
            return fallback;
        }

        /// <summary>
        /// Evaluates a tile's local vertical offset and shake/tilt offsets for smooth deterministic animation.
        /// </summary>
        public static void EvaluateTileTransformOffsets(
            int tileIndex,
            FallingPlatformPhase phase,
            ushort safeMask,
            float phaseElapsed,
            out Vector3 localOffset,
            out Vector3 localEulerDeg)
        {
            localOffset = Vector3.zero;
            localEulerDeg = Vector3.zero;
            if (IsTileSafe(tileIndex, safeMask) || phase == FallingPlatformPhase.Idle)
                return;

            float dur = Mathf.Max(0.05f, GetPhaseDuration(phase));
            float t = Mathf.Clamp01(phaseElapsed / dur);

            switch (phase)
            {
                case FallingPlatformPhase.Warning:
                {
                    // Escalating mechanical rumble/jitter on doomed tiles as countdown nears 0!
                    float intensity = Mathf.Lerp(0.06f, 0.34f, t * t);
                    float freq = Mathf.Lerp(26f, 52f, t);
                    float seed = tileIndex * 1.73f;
                    float sx = Mathf.Sin(phaseElapsed * freq + seed) * intensity;
                    float sz = Mathf.Cos(phaseElapsed * (freq * 1.13f) + seed * 2.1f) * intensity;
                    float sy = -Mathf.Abs(Mathf.Sin(phaseElapsed * (freq * 0.85f) + seed)) * (intensity * 0.45f);
                    localOffset = new Vector3(sx, sy, sz);
                    localEulerDeg = new Vector3(sz * 4.5f, 0f, -sx * 4.5f);
                    break;
                }
                case FallingPlatformPhase.Dropping:
                {
                    // Accelerating gravity drop with subtle dramatic tilt
                    float ease = t * t * (0.25f + 0.75f * t);
                    float tiltDirX = ((tileIndex & 1) == 0 ? 1f : -1f);
                    float tiltDirZ = ((tileIndex & 2) == 0 ? 1f : -1f);
                    localOffset = new Vector3(0f, Mathf.Lerp(0f, DropDepthY, ease), 0f);
                    localEulerDeg = new Vector3(tiltDirX * ease * 16f, 0f, tiltDirZ * ease * 14f);
                    break;
                }
                case FallingPlatformPhase.DroppedHold:
                {
                    localOffset = new Vector3(0f, DropDepthY, 0f);
                    localEulerDeg = Vector3.zero;
                    break;
                }
                case FallingPlatformPhase.Rising:
                {
                    // Smooth pneumatic rise back flush into y = 0 with gentle settle
                    float smooth = Mathf.SmoothStep(0f, 1f, t);
                    float overshoot = Mathf.Sin(t * Mathf.PI) * 0.35f * (1f - t);
                    localOffset = new Vector3(0f, Mathf.Lerp(DropDepthY, 0f, smooth) + overshoot, 0f);
                    localEulerDeg = Vector3.zero;
                    break;
                }
            }
        }

        /// <summary>
        /// Returns 4+ symmetric spawn positions on the diagonal corner tiles facing the center tile (#5).
        /// </summary>
        public static Vector3[] ComputeSpawnPositions(int count, Vector3 arenaCenter, float spawnY = 1.35f)
        {
            int n = Mathf.Clamp(count, 1, 8);
            var spawns = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                int tile = CornerSpawnTileOrder[i % CornerSpawnTileOrder.Length];
                Vector3 c = GetTileCenterWorld(tile, arenaCenter);
                spawns[i] = new Vector3(c.x, arenaCenter.y + spawnY, c.z);
            }
            return spawns;
        }

        /// <summary>
        /// Samples a guaranteed safe spot strictly on a currently-safe (or solid) platform for respawns & boxes.
        /// </summary>
        public static Vector3 SampleSafePlatformPoint(
            Vector3 arenaCenter,
            float y,
            ushort safeMask,
            FallingPlatformPhase phase,
            System.Random rng,
            float margin = 3.0f)
        {
            var eligibleTiles = new List<int>(TileCount);
            bool restrictToSafe = (phase == FallingPlatformPhase.Warning
                || phase == FallingPlatformPhase.Dropping
                || phase == FallingPlatformPhase.DroppedHold) && safeMask != 0;

            for (int i = 0; i < TileCount; i++)
            {
                if (!restrictToSafe || IsTileSafe(i, safeMask))
                    eligibleTiles.Add(i);
            }
            if (eligibleTiles.Count == 0)
                eligibleTiles.Add(4); // Center tile fallback

            int chosenTile = eligibleTiles[rng != null
                ? rng.Next(0, eligibleTiles.Count)
                : UnityEngine.Random.Range(0, eligibleTiles.Count)];
            Vector3 tileCenter = GetTileCenterWorld(chosenTile, arenaCenter);

            float span = Mathf.Max(1.0f, TileVisualHalfSize - margin);
            float ox = (float)((rng != null ? rng.NextDouble() : UnityEngine.Random.value) * 2.0 - 1.0) * span;
            float oz = (float)((rng != null ? rng.NextDouble() : UnityEngine.Random.value) * 2.0 - 1.0) * span;
            return new Vector3(tileCenter.x + ox, arenaCenter.y + y, tileCenter.z + oz);
        }

        /// <summary>
        /// Dynamic Smash-style overhead camera rig framing the full 3x3 grid clearly while still
        /// panning gently with live action so players always read every safe beacon & drop!
        /// </summary>
        public static DerbyCameraRigTarget ComputeCameraRig(
            IReadOnlyList<Vector3> activeCarPositions,
            Vector3 arenaCenter)
        {
            DerbyCameraRigTarget baseRig = DerbyArenaEngine.ComputeDynamicCameraRig(
                activeCarPositions, arenaCenter, EffectiveArenaRadius);

            Vector3 focusDelta = baseRig.FocusPoint - arenaCenter;
            focusDelta.y = 0f;
            float maxFocus = EffectiveArenaRadius * CameraFocusClampRatio;
            if (focusDelta.magnitude > maxFocus && focusDelta.sqrMagnitude > 0.0001f)
                focusDelta = focusDelta.normalized * maxFocus;

            Vector3 focus = arenaCenter + new Vector3(focusDelta.x * 0.45f, 1.0f, focusDelta.z * 0.45f);
            float zoomT = Mathf.Clamp01((baseRig.PlayerSpread - 9.0f) / Mathf.Max(1f, EffectiveArenaRadius * 0.85f - 9.0f));
            float height = Mathf.Lerp(CameraMinHeight, CameraMaxHeight, zoomT);
            float backZ = Mathf.Lerp(CameraMinBackOffset, CameraMaxBackOffset, zoomT);
            float fov = Mathf.Lerp(CameraMinFov, CameraMaxFov, zoomT);

            return new DerbyCameraRigTarget
            {
                FocusPoint = focus,
                CameraOffset = new Vector3(0f, height, backZ),
                TargetFov = fov,
                PlayerSpread = baseRig.PlayerSpread
            };
        }

        /// <summary>
        /// Finds the index of the nearest safe platform to worldPos.
        /// </summary>
        public static int FindNearestSafeTileIndex(Vector3 worldPos, Vector3 arenaCenter, ushort safeMask)
        {
            int bestTile = -1;
            float bestDistSq = float.MaxValue;
            for (int i = 0; i < TileCount; i++)
            {
                if (!IsTileSafe(i, safeMask)) continue;
                Vector3 c = GetTileCenterWorld(i, arenaCenter);
                float dx = worldPos.x - c.x;
                float dz = worldPos.z - c.z;
                float dSq = dx * dx + dz * dz;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestTile = i;
                }
            }
            return bestTile >= 0 ? bestTile : 4;
        }

        /// <summary>
        /// Clamps a target point safely inside a specific tile's drivable footprint.
        /// </summary>
        public static Vector3 ClampPointInsideTile(Vector3 point, int tileIndex, Vector3 arenaCenter, float insetMargin = 2.8f)
        {
            Vector3 c = GetTileCenterWorld(tileIndex, arenaCenter);
            float half = Mathf.Max(1.0f, TileVisualHalfSize - insetMargin);
            return new Vector3(
                Mathf.Clamp(point.x, c.x - half, c.x + half),
                arenaCenter.y,
                Mathf.Clamp(point.z, c.z - half, c.z + half));
        }

        /// <summary>
        /// Clamps a target point safely inside the full 3x3 platform grid.
        /// </summary>
        public static Vector3 ClampPointInsideGrid(Vector3 point, Vector3 arenaCenter, float insetMargin = 3.4f)
        {
            float half = Mathf.Max(4.0f, GridHalfExtent - insetMargin);
            return new Vector3(
                Mathf.Clamp(point.x, arenaCenter.x - half, arenaCenter.x + half),
                arenaCenter.y,
                Mathf.Clamp(point.z, arenaCenter.z - half, arenaCenter.z + half));
        }

        /// <summary>
        /// Platform-aware CPU AI navigation:
        /// - During Warning / Dropping / DroppedHold: bots immediately race onto the nearest SAFE platform
        ///   and stay clamped inside its safe island while brawling any rival sharing that island!
        /// - During Idle / Rising: full Derby Arena combat across the entire 3x3 grid while avoiding outer cliffs.
        /// </summary>
        public static Vector3 ComputeFallingPlatformsAiGoal(
            Vector3 carPos,
            Vector3 arenaCenter,
            FallingPlatformPhase phase,
            ushort safeMask,
            float phaseNormalizedT,
            Vector3? primaryObjective,
            Vector3? nearestRival,
            Vector3? nearestBox,
            bool evadeRival)
        {
            bool dangerActive = (phase == FallingPlatformPhase.Warning
                || phase == FallingPlatformPhase.Dropping
                || phase == FallingPlatformPhase.DroppedHold) && safeMask != 0;

            if (dangerActive)
            {
                int currentTile = GetTileIndexAtPosition(carPos, arenaCenter);
                bool onSafeTile = currentTile >= 0 && IsTileSafe(currentTile, safeMask);
                int targetSafeTile = onSafeTile ? currentTile : FindNearestSafeTileIndex(carPos, arenaCenter, safeMask);
                Vector3 safeCenter = GetTileCenterWorld(targetSafeTile, arenaCenter);

                // If not yet comfortably inside a safe tile -> SPRINT straight to safe tile center!
                if (!onSafeTile)
                    return safeCenter;

                float edgeInset = 2.6f;
                Vector3 toCenter = safeCenter - carPos;
                toCenter.y = 0f;
                bool nearSafeEdge = Mathf.Abs(carPos.x - safeCenter.x) > (TileVisualHalfSize - 3.6f)
                    || Mathf.Abs(carPos.z - safeCenter.z) > (TileVisualHalfSize - 3.6f);
                if (nearSafeEdge)
                    return safeCenter;

                // Safely inside a surviving island: brawl rivals or grab boxes ON this safe island!
                if (primaryObjective.HasValue && GetTileIndexAtPosition(primaryObjective.Value, arenaCenter) == targetSafeTile)
                    return ClampPointInsideTile(primaryObjective.Value, targetSafeTile, arenaCenter, edgeInset);

                if (evadeRival && nearestRival.HasValue)
                {
                    Vector3 away = carPos - nearestRival.Value;
                    away.y = 0f;
                    if (away.sqrMagnitude > 0.01f)
                        return ClampPointInsideTile(carPos + away.normalized * 6.5f, targetSafeTile, arenaCenter, edgeInset);
                }

                if (nearestBox.HasValue && GetTileIndexAtPosition(nearestBox.Value, arenaCenter) == targetSafeTile)
                    return ClampPointInsideTile(nearestBox.Value, targetSafeTile, arenaCenter, edgeInset);

                if (nearestRival.HasValue && GetTileIndexAtPosition(nearestRival.Value, arenaCenter) == targetSafeTile)
                    return ClampPointInsideTile(nearestRival.Value, targetSafeTile, arenaCenter, edgeInset);

                return safeCenter;
            }

            // Idle / Rising: full 3x3 arena combat (keep safely inside grid perimeter!)
            bool nearOuterCliff = Mathf.Abs(carPos.x - arenaCenter.x) > (GridHalfExtent - 4.2f)
                || Mathf.Abs(carPos.z - arenaCenter.z) > (GridHalfExtent - 4.2f);
            if (nearOuterCliff)
                return arenaCenter;

            // During Rising before doomed tiles finish locking back up, avoid driving onto unsolid tiles
            if (phase == FallingPlatformPhase.Rising && phaseNormalizedT < ColliderRiseEnableNormalized && safeMask != 0)
            {
                int safeTile = FindNearestSafeTileIndex(carPos, arenaCenter, safeMask);
                return GetTileCenterWorld(safeTile, arenaCenter);
            }

            if (primaryObjective.HasValue)
                return ClampPointInsideGrid(primaryObjective.Value, arenaCenter);

            if (evadeRival && nearestRival.HasValue)
            {
                Vector3 away = carPos - nearestRival.Value;
                away.y = 0f;
                if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
                return ClampPointInsideGrid(carPos + away.normalized * 10f, arenaCenter);
            }

            if (nearestBox.HasValue && Vector3.Distance(carPos, nearestBox.Value) < 16f)
                return ClampPointInsideGrid(nearestBox.Value, arenaCenter);

            if (nearestRival.HasValue)
                return ClampPointInsideGrid(nearestRival.Value, arenaCenter);

            return arenaCenter;
        }

        /// <summary>
        /// Formats the concise HUD alert banner text telling players which platforms stay safe and countdown seconds.
        /// </summary>
        public static string FormatSafeTilesBanner(FallingPlatformPhase phase, ushort safeMask, float phaseRemainingSec)
        {
            if (phase == FallingPlatformPhase.Warning)
            {
                var sb = new System.Text.StringBuilder(32);
                sb.Append("SAFE:");
                for (int i = 0; i < TileCount; i++)
                {
                    if ((safeMask & (1 << i)) != 0)
                    {
                        sb.Append(" #");
                        sb.Append(i + 1);
                    }
                }
                int secs = Mathf.Clamp(Mathf.CeilToInt(phaseRemainingSec), 1, 9);
                sb.Append("  (");
                sb.Append(secs);
                sb.Append("s)");
                return sb.ToString();
            }

            if (phase == FallingPlatformPhase.Dropping)
                return "PLATFORMS DROPPING!";
            if (phase == FallingPlatformPhase.DroppedHold)
                return CountSafeTiles(safeMask) <= 1 ? "HOLD SAFE PLATFORM!" : "STAY ON SAFE TILES!";
            if (phase == FallingPlatformPhase.Rising)
                return "PLATFORMS RISING!";
            return string.Empty;
        }

        /// <summary>
        /// Deterministic state machine stepper for Host / Offline matches and unit tests.
        /// </summary>
        public sealed class CycleController
        {
            public FallingPlatformPhase Phase { get; private set; } = FallingPlatformPhase.Idle;
            public float PhaseElapsed { get; private set; }
            public int CycleIndex { get; private set; }
            public ushort SafeMask { get; private set; } = AllTilesMask;
            public ushort LastSafeMask { get; private set; }

            public float PhaseDuration => GetPhaseDuration(Phase);
            public float PhaseRemaining => Mathf.Max(0f, PhaseDuration - PhaseElapsed);
            public float PhaseNormalizedT => PhaseDuration > 0.001f ? Mathf.Clamp01(PhaseElapsed / PhaseDuration) : 1f;

            public bool Step(float dt, System.Random rng, out FallingPlatformPhase transitionedTo)
            {
                transitionedTo = Phase;
                if (dt <= 0f) return false;

                PhaseElapsed += dt;
                float dur = PhaseDuration;
                if (PhaseElapsed < dur) return false;

                PhaseElapsed -= dur;
                switch (Phase)
                {
                    case FallingPlatformPhase.Idle:
                        SafeMask = PickSafeTileMask(CycleIndex, LastSafeMask, rng);
                        LastSafeMask = SafeMask;
                        Phase = FallingPlatformPhase.Warning;
                        break;

                    case FallingPlatformPhase.Warning:
                        Phase = FallingPlatformPhase.Dropping;
                        break;

                    case FallingPlatformPhase.Dropping:
                        Phase = FallingPlatformPhase.DroppedHold;
                        break;

                    case FallingPlatformPhase.DroppedHold:
                        Phase = FallingPlatformPhase.Rising;
                        break;

                    case FallingPlatformPhase.Rising:
                        CycleIndex++;
                        SafeMask = AllTilesMask;
                        Phase = FallingPlatformPhase.Idle;
                        break;
                }

                transitionedTo = Phase;
                return true;
            }

            public void ApplyNetworkState(FallingPlatformPhase phase, ushort safeMask, int cycleIndex, float phaseElapsed)
            {
                Phase = phase;
                SafeMask = safeMask == 0 ? AllTilesMask : safeMask;
                if (phase == FallingPlatformPhase.Warning || phase == FallingPlatformPhase.Dropping || phase == FallingPlatformPhase.DroppedHold)
                    LastSafeMask = SafeMask;
                CycleIndex = Mathf.Max(0, cycleIndex);
                PhaseElapsed = Mathf.Max(0f, phaseElapsed);
            }

            public void Reset()
            {
                Phase = FallingPlatformPhase.Idle;
                PhaseElapsed = 0f;
                CycleIndex = 0;
                SafeMask = AllTilesMask;
                LastSafeMask = 0;
            }
        }
    }
}
