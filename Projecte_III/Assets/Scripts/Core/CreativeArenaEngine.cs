using System;
using System.Collections.Generic;
using UnityEngine;

namespace MotorBrawl.Core
{
    public enum CreativeFloorKind : byte
    {
        Void = 0,
        Solid = 1,
        Falling = 2,
        Ice = 3,
        VolcanoObsidian = 4
    }

    public enum CreativePropKind : byte
    {
        None = 0,
        VolcanoGeyser = 1,
        TurboPad = 2,
        JumpPad = 3,
        Bumper = 4,
        ExplosiveBarrel = 5,
        OilPuddle = 6,
        WoodenWall = 7,
        FlushToilet = 8,
        ItemBoxSpawner = 9
    }

    public enum CreativePieceId : byte
    {
        SolidFloor = 0,
        FallingTile = 1,
        IceTile = 2,
        VolcanoGeyser = 3,
        TurboPad = 4,
        JumpPad = 5,
        Bumper = 6,
        ExplosiveBarrel = 7,
        OilPuddle = 8,
        WoodenWall = 9,
        FlushToilet = 10,
        ItemBoxSpawner = 11
    }

    public struct CreativeCellData : IEquatable<CreativeCellData>
    {
        public CreativeFloorKind Floor;
        public CreativePropKind Prop;
        public byte RotationQuarter; // 0..3 -> 0, 90, 180, 270 deg

        public bool IsSolidFloor => Floor != CreativeFloorKind.Void;

        public bool Equals(CreativeCellData other)
        {
            return Floor == other.Floor && Prop == other.Prop && RotationQuarter == other.RotationQuarter;
        }

        public override bool Equals(object obj) => obj is CreativeCellData other && Equals(other);
        public override int GetHashCode() => ((int)Floor << 16) ^ ((int)Prop << 8) ^ RotationQuarter;

        public int PackWithCellIndex(int cellIndex)
        {
            int idx = Mathf.Clamp(cellIndex, 0, CreativeArenaEngine.CellCount - 1) & 0xFF;
            int fl = ((int)Floor) & 0xFF;
            int pr = ((int)Prop) & 0xFF;
            int rot = (RotationQuarter & 0x03) & 0xFF;
            return idx | (fl << 8) | (pr << 16) | (rot << 24);
        }

        public static void UnpackWithCellIndex(int packed, out int cellIndex, out CreativeCellData cell)
        {
            cellIndex = Mathf.Clamp(packed & 0xFF, 0, CreativeArenaEngine.CellCount - 1);
            byte rawFloor = (byte)((packed >> 8) & 0xFF);
            byte rawProp = (byte)((packed >> 16) & 0xFF);
            byte rawRot = (byte)(((packed >> 24) & 0xFF) & 0x03);
            cell = new CreativeCellData
            {
                Floor = rawFloor <= (byte)CreativeFloorKind.VolcanoObsidian ? (CreativeFloorKind)rawFloor : CreativeFloorKind.Solid,
                Prop = rawProp <= (byte)CreativePropKind.ItemBoxSpawner ? (CreativePropKind)rawProp : CreativePropKind.None,
                RotationQuarter = rawRot
            };
        }
    }

    /// <summary>
    /// F-246: Pure deterministic grid blueprint & math core for the Creative Sandbox Arena ("ARENA CREATIVA").
    /// 7x7 tileable arena (58.8m x 58.8m) supporting simultaneous multi-player gamepad construction of tiles,
    /// falling platforms, ice rinks, volcano geysers, neon turbos, jump pads, bumpers, TNT barrels, oil slicks,
    /// walls, item box spawners, and a sculpted 3D flushing Toilet trap before seamlessly launching combat!
    /// </summary>
    public static class CreativeArenaEngine
    {
        public const int GridSize = 7;
        public const int CellCount = GridSize * GridSize;
        public const int PieceCount = 12;
        public const float TileSize = 8.4f;
        public const float TileDeckSize = 8.16f;
        public const float TileThickness = 2.0f;
        public const float ArenaHalfExtent = GridSize * TileSize * 0.5f; // 29.4m
        public const float EffectiveArenaRadius = 33.0f;
        public const float DefaultBuildDuration = 22.0f;

        /// <summary>
        /// F-248: Arcade piece dealer that picks a fun fresh piece different from the previous one,
        /// balancing buildable tiles and signature traps (Toilets, Volcano Geysers, Falling Tiles, Turbos, Boxes!).
        /// </summary>
        public static CreativePieceId PickNextArcadePiece(CreativePieceId previous, System.Random rng)
        {
            if (rng == null)
                return (CreativePieceId)(((int)previous + 1) % PieceCount);

            for (int attempt = 0; attempt < 8; attempt++)
            {
                CreativePieceId candidate = (CreativePieceId)rng.Next(0, PieceCount);
                if (candidate != previous)
                    return candidate;
            }
            return (CreativePieceId)(((int)previous + 1) % PieceCount);
        }

        /// <summary>
        /// F-248: Smart arcade auto-orientation so directional pieces (Turbo, Wall, Toilet) automatically align
        /// intuitively from the player's last cursor step or arena center with zero manual rotation friction!
        /// </summary>
        public static byte ComputeSmartAutoRotation(CreativePieceId piece, int lastStepX, int lastStepZ, int gridX, int gridZ)
        {
            if (piece == CreativePieceId.TurboPad)
            {
                if (lastStepZ > 0) return 0; // +Z North
                if (lastStepX > 0) return 1; // +X East
                if (lastStepZ < 0) return 2; // -Z South
                if (lastStepX < 0) return 3; // -X West
                int dx = 3 - gridX;
                int dz = 3 - gridZ;
                if (Mathf.Abs(dx) >= Mathf.Abs(dz)) return dx >= 0 ? (byte)1 : (byte)3;
                return dz >= 0 ? (byte)0 : (byte)2;
            }
            if (piece == CreativePieceId.WoodenWall)
            {
                // Perpendicular to cursor movement: moving N/S drops horizontal barricade (0), E/W drops vertical barricade (1)
                if (lastStepX != 0 && lastStepZ == 0) return 1;
                return 0;
            }
            if (piece == CreativePieceId.FlushToilet)
            {
                int dx = 3 - gridX;
                int dz = 3 - gridZ;
                if (Mathf.Abs(dx) > Mathf.Abs(dz)) return dx >= 0 ? (byte)1 : (byte)3;
                return dz >= 0 ? (byte)0 : (byte)2;
            }
            return 0;
        }

        public static int ToCellIndex(int x, int z) => z * GridSize + x;

        public static void FromCellIndex(int index, out int x, out int z)
        {
            int clamped = Mathf.Clamp(index, 0, CellCount - 1);
            z = clamped / GridSize;
            x = clamped % GridSize;
        }

        public static bool IsValidCoord(int x, int z) => x >= 0 && x < GridSize && z >= 0 && z < GridSize;

        /// <summary>
        /// The 4 outer corners are protected spawn pads so every player always starts on safe solid ground.
        /// </summary>
        public static bool IsSpawnCorner(int x, int z)
        {
            return (x == 0 || x == GridSize - 1) && (z == 0 || z == GridSize - 1);
        }

        public static int GetSpawnCornerSlotIndex(int x, int z)
        {
            if (x == 0 && z == 0) return 0; // P1 SW
            if (x == GridSize - 1 && z == GridSize - 1) return 1; // P2 NE
            if (x == 0 && z == GridSize - 1) return 2; // P3 NW
            if (x == GridSize - 1 && z == 0) return 3; // P4 SE
            return -1;
        }

        public static Vector3 CellToWorld(int x, int z, Vector3 arenaCenter, float y = 0f)
        {
            float half = (GridSize - 1) * 0.5f;
            return new Vector3(
                arenaCenter.x + (x - half) * TileSize,
                arenaCenter.y + y,
                arenaCenter.z + (z - half) * TileSize);
        }

        public static bool WorldToCell(Vector3 worldPos, Vector3 arenaCenter, out int x, out int z)
        {
            float half = (GridSize - 1) * 0.5f;
            float gx = (worldPos.x - arenaCenter.x) / TileSize + half;
            float gz = (worldPos.z - arenaCenter.z) / TileSize + half;
            x = Mathf.RoundToInt(gx);
            z = Mathf.RoundToInt(gz);
            return IsValidCoord(x, z);
        }

        public static Vector3[] ComputeSpawnPositions(int count, Vector3 arenaCenter, float spawnY = 1.35f)
        {
            int clamped = Mathf.Clamp(count, 1, 4);
            Vector3[] corners =
            {
                CellToWorld(0, 0, arenaCenter, spawnY),
                CellToWorld(GridSize - 1, GridSize - 1, arenaCenter, spawnY),
                CellToWorld(0, GridSize - 1, arenaCenter, spawnY),
                CellToWorld(GridSize - 1, 0, arenaCenter, spawnY)
            };
            Vector3[] result = new Vector3[clamped];
            for (int i = 0; i < clamped; i++)
                result[i] = corners[i];
            return result;
        }

        public static bool IsPropSolidObstacle(CreativePropKind prop)
        {
            return prop == CreativePropKind.Bumper
                || prop == CreativePropKind.WoodenWall
                || prop == CreativePropKind.FlushToilet;
        }

        public static bool IsPieceRotatable(CreativePieceId piece)
        {
            return piece == CreativePieceId.TurboPad
                || piece == CreativePieceId.WoodenWall
                || piece == CreativePieceId.FlushToilet;
        }

        public static string GetPieceDisplayKey(CreativePieceId piece)
        {
            switch (piece)
            {
                case CreativePieceId.SolidFloor: return "FLOOR TILE";
                case CreativePieceId.FallingTile: return "FALLING TILE";
                case CreativePieceId.IceTile: return "ICE FLOOR";
                case CreativePieceId.VolcanoGeyser: return "VOLCANO GEYSER";
                case CreativePieceId.TurboPad: return "NEON TURBO";
                case CreativePieceId.JumpPad: return "JUMP PAD";
                case CreativePieceId.Bumper: return "PINBALL BUMPER";
                case CreativePieceId.ExplosiveBarrel: return "TNT BARREL";
                case CreativePieceId.OilPuddle: return "OIL SLICK";
                case CreativePieceId.WoodenWall: return "PIRATE WALL";
                case CreativePieceId.FlushToilet: return "FLUSH TOILET";
                case CreativePieceId.ItemBoxSpawner: return "ITEM BOX";
                default: return "FLOOR TILE";
            }
        }

        public static string GetPieceShortBadge(CreativePieceId piece)
        {
            switch (piece)
            {
                case CreativePieceId.SolidFloor: return "TILE";
                case CreativePieceId.FallingTile: return "DROP";
                case CreativePieceId.IceTile: return "ICE";
                case CreativePieceId.VolcanoGeyser: return "LAVA";
                case CreativePieceId.TurboPad: return "TURBO";
                case CreativePieceId.JumpPad: return "JUMP";
                case CreativePieceId.Bumper: return "BOUNCE";
                case CreativePieceId.ExplosiveBarrel: return "TNT";
                case CreativePieceId.OilPuddle: return "OIL";
                case CreativePieceId.WoodenWall: return "WALL";
                case CreativePieceId.FlushToilet: return "WC";
                case CreativePieceId.ItemBoxSpawner: return "BOX";
                default: return "TILE";
            }
        }

        public static Color GetPieceAccentColor(CreativePieceId piece)
        {
            switch (piece)
            {
                case CreativePieceId.SolidFloor: return new Color(0.42f, 0.50f, 0.62f, 1f);
                case CreativePieceId.FallingTile: return new Color(0.14f, 0.78f, 0.46f, 1f);
                case CreativePieceId.IceTile: return new Color(0.24f, 0.76f, 0.98f, 1f);
                case CreativePieceId.VolcanoGeyser: return new Color(0.95f, 0.30f, 0.08f, 1f);
                case CreativePieceId.TurboPad: return new Color(0.84f, 0.18f, 0.92f, 1f);
                case CreativePieceId.JumpPad: return new Color(0.98f, 0.78f, 0.12f, 1f);
                case CreativePieceId.Bumper: return new Color(0.94f, 0.24f, 0.28f, 1f);
                case CreativePieceId.ExplosiveBarrel: return new Color(0.86f, 0.14f, 0.14f, 1f);
                case CreativePieceId.OilPuddle: return new Color(0.24f, 0.30f, 0.46f, 1f);
                case CreativePieceId.WoodenWall: return new Color(0.68f, 0.42f, 0.16f, 1f);
                case CreativePieceId.FlushToilet: return new Color(0.12f, 0.74f, 0.90f, 1f);
                case CreativePieceId.ItemBoxSpawner: return new Color(0.96f, 0.62f, 0.10f, 1f);
                default: return Color.white;
            }
        }

        public static DerbyCameraRigTarget ComputeBuildCameraRig(Vector3 arenaCenter)
        {
            return new DerbyCameraRigTarget
            {
                FocusPoint = arenaCenter + new Vector3(0f, 0f, -5.0f),
                CameraOffset = new Vector3(0f, 68.5f, -24.5f),
                TargetFov = 56.0f
            };
        }

        /// <summary>
        /// F-251: True AABB-centered dynamic camera with southward perspective-foreshortening bias
        /// so bottom-row players (P1 SW & P4 SE) ALWAYS keep generous bottom screen margin
        /// even in asymmetric 3-player matches (e.g. P1 bottom + P2/P3 top)!
        /// </summary>
        public static DerbyCameraRigTarget ComputeCombatCameraRig(IReadOnlyList<Vector3> activeCarPositions, Vector3 arenaCenter)
        {
            float voidCutoffY = arenaCenter.y + DerbyArenaEngine.FallDeathHeightY * 0.65f;
            float maxBound = EffectiveArenaRadius + 10f;

            float minX = float.MaxValue, maxX = float.MinValue;
            float minZ = float.MaxValue, maxZ = float.MinValue;
            int validCount = 0;

            if (activeCarPositions != null)
            {
                for (int i = 0; i < activeCarPositions.Count; i++)
                {
                    Vector3 p = activeCarPositions[i];
                    if (p.y < voidCutoffY) continue;
                    if (Mathf.Abs(p.x - arenaCenter.x) > maxBound || Mathf.Abs(p.z - arenaCenter.z) > maxBound) continue;
                    if (p.x < minX) minX = p.x;
                    if (p.x > maxX) maxX = p.x;
                    if (p.z < minZ) minZ = p.z;
                    if (p.z > maxZ) maxZ = p.z;
                    validCount++;
                }
            }

            if (validCount == 0)
            {
                return new DerbyCameraRigTarget
                {
                    FocusPoint = arenaCenter + new Vector3(0f, 1.0f, -4.2f),
                    CameraOffset = new Vector3(0f, 64.0f, -31.0f),
                    TargetFov = 58.0f,
                    PlayerSpread = 0f
                };
            }

            float spanX = maxX - minX;
            float spanZ = maxZ - minZ;
            float maxSpan = Mathf.Max(spanX, spanZ);
            float spreadT = Mathf.Clamp01(maxSpan / 48.0f);

            // True AABB midpoint (never pulled upward when 2 players sit north and 1 sits south!)
            float midX = (minX + maxX) * 0.5f;
            float midZ = (minZ + maxZ) * 0.5f;

            // Clamp focus gently inside the grid, then apply southward perspective foreshortening offset
            // because the tilted camera compresses the near/bottom row closer to the bottom edge.
            float focusClamp = ArenaHalfExtent * 0.52f;
            float focusX = Mathf.Clamp(midX - arenaCenter.x, -focusClamp, focusClamp);
            float southBias = Mathf.Lerp(2.0f, 5.4f, spreadT);
            float focusZ = Mathf.Clamp(midZ - arenaCenter.z, -focusClamp, focusClamp) - southBias;

            float fov = Mathf.Lerp(56.0f, 60.0f, spreadT);
            float tanHalfV = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            // Generous top/bottom/side margin (+14m Z, +15m X) with clean steep 0.48 back-ratio!
            float reqHeightZ = (spanZ * 0.5f + 15.5f) / Mathf.Max(0.25f, tanHalfV);
            float reqHeightX = (spanX * 0.5f + 16.5f) / Mathf.Max(0.25f, tanHalfV * 1.62f);

            float height = Mathf.Clamp(Mathf.Max(reqHeightZ, reqHeightX), 34.0f, 72.0f);
            float backZ = -height * 0.48f;

            return new DerbyCameraRigTarget
            {
                FocusPoint = new Vector3(arenaCenter.x + focusX, arenaCenter.y + 1.0f, arenaCenter.z + focusZ),
                CameraOffset = new Vector3(0f, height, backZ),
                TargetFov = fov,
                PlayerSpread = maxSpan * 0.5f
            };
        }

        /// <summary>
        /// Mutable deterministic 7x7 Creative Arena blueprint.
        /// </summary>
        public sealed class CreativeArenaBlueprint
        {
            private readonly CreativeCellData[] _cells = new CreativeCellData[CellCount];

            public CreativeArenaBlueprint()
            {
                ResetToStarterLayout();
            }

            public CreativeCellData GetCell(int x, int z)
            {
                if (!IsValidCoord(x, z)) return default;
                return _cells[ToCellIndex(x, z)];
            }

            public CreativeCellData GetCellByIndex(int index)
            {
                if (index < 0 || index >= CellCount) return default;
                return _cells[index];
            }

            public void SetCellDirect(int cellIndex, CreativeCellData data)
            {
                if (cellIndex < 0 || cellIndex >= CellCount) return;
                FromCellIndex(cellIndex, out int x, out int z);
                if (IsSpawnCorner(x, z))
                {
                    _cells[cellIndex] = new CreativeCellData { Floor = CreativeFloorKind.Solid, Prop = CreativePropKind.None, RotationQuarter = 0 };
                    return;
                }
                _cells[cellIndex] = data;
            }

            public int SolidTileCount
            {
                get
                {
                    int n = 0;
                    for (int i = 0; i < CellCount; i++)
                        if (_cells[i].IsSolidFloor) n++;
                    return n;
                }
            }

            public int PropCount
            {
                get
                {
                    int n = 0;
                    for (int i = 0; i < CellCount; i++)
                        if (_cells[i].Prop != CreativePropKind.None) n++;
                    return n;
                }
            }

            /// <summary>
            /// Starter playable layout: 4 protected corner spawn pads connected diagonally into a 3x3 central plaza
            /// (17 solid tiles, 32 wide-open void slots ready for custom bridges, islands, falling tiles & traps!).
            /// </summary>
            public void ResetToStarterLayout()
            {
                for (int i = 0; i < CellCount; i++)
                    _cells[i] = default;

                // 4 protected corner spawns + diagonal bridges into the 3x3 center plaza
                int[,] starterSolid =
                {
                    { 0, 0 }, { 6, 6 }, { 0, 6 }, { 6, 0 },
                    { 1, 1 }, { 5, 5 }, { 1, 5 }, { 5, 1 },
                    { 2, 2 }, { 3, 2 }, { 4, 2 },
                    { 2, 3 }, { 3, 3 }, { 4, 3 },
                    { 2, 4 }, { 3, 4 }, { 4, 4 }
                };
                for (int k = 0; k < starterSolid.GetLength(0); k++)
                {
                    int x = starterSolid[k, 0];
                    int z = starterSolid[k, 1];
                    _cells[ToCellIndex(x, z)] = new CreativeCellData
                    {
                        Floor = CreativeFloorKind.Solid,
                        Prop = CreativePropKind.None,
                        RotationQuarter = 0
                    };
                }
            }

            public bool TryPlacePiece(int x, int z, CreativePieceId piece, byte rotationQuarter)
            {
                if (!IsValidCoord(x, z)) return false;
                if (IsSpawnCorner(x, z)) return false;

                int idx = ToCellIndex(x, z);
                CreativeCellData cur = _cells[idx];
                CreativeCellData next = cur;
                byte rot = (byte)(rotationQuarter & 0x03);

                switch (piece)
                {
                    case CreativePieceId.SolidFloor:
                        next.Floor = CreativeFloorKind.Solid;
                        break;
                    case CreativePieceId.FallingTile:
                        next.Floor = CreativeFloorKind.Falling;
                        // Keep props clean off falling tiles so floating props don't hover in midair
                        next.Prop = CreativePropKind.None;
                        break;
                    case CreativePieceId.IceTile:
                        next.Floor = CreativeFloorKind.Ice;
                        break;
                    case CreativePieceId.VolcanoGeyser:
                        next.Floor = CreativeFloorKind.VolcanoObsidian;
                        next.Prop = CreativePropKind.VolcanoGeyser;
                        next.RotationQuarter = 0;
                        break;
                    case CreativePieceId.TurboPad:
                        if (!next.IsSolidFloor || next.Floor == CreativeFloorKind.Falling)
                            next.Floor = CreativeFloorKind.Solid;
                        next.Prop = CreativePropKind.TurboPad;
                        next.RotationQuarter = rot;
                        break;
                    case CreativePieceId.JumpPad:
                        if (!next.IsSolidFloor || next.Floor == CreativeFloorKind.Falling)
                            next.Floor = CreativeFloorKind.Solid;
                        next.Prop = CreativePropKind.JumpPad;
                        next.RotationQuarter = 0;
                        break;
                    case CreativePieceId.Bumper:
                        if (!next.IsSolidFloor || next.Floor == CreativeFloorKind.Falling)
                            next.Floor = CreativeFloorKind.Solid;
                        next.Prop = CreativePropKind.Bumper;
                        next.RotationQuarter = 0;
                        break;
                    case CreativePieceId.ExplosiveBarrel:
                        if (!next.IsSolidFloor || next.Floor == CreativeFloorKind.Falling)
                            next.Floor = CreativeFloorKind.Solid;
                        next.Prop = CreativePropKind.ExplosiveBarrel;
                        next.RotationQuarter = 0;
                        break;
                    case CreativePieceId.OilPuddle:
                        if (!next.IsSolidFloor || next.Floor == CreativeFloorKind.Falling)
                            next.Floor = CreativeFloorKind.Solid;
                        next.Prop = CreativePropKind.OilPuddle;
                        next.RotationQuarter = 0;
                        break;
                    case CreativePieceId.WoodenWall:
                        if (!next.IsSolidFloor || next.Floor == CreativeFloorKind.Falling)
                            next.Floor = CreativeFloorKind.Solid;
                        next.Prop = CreativePropKind.WoodenWall;
                        next.RotationQuarter = rot;
                        break;
                    case CreativePieceId.FlushToilet:
                        if (!next.IsSolidFloor || next.Floor == CreativeFloorKind.Falling)
                            next.Floor = CreativeFloorKind.Solid;
                        next.Prop = CreativePropKind.FlushToilet;
                        next.RotationQuarter = rot;
                        break;
                    case CreativePieceId.ItemBoxSpawner:
                        if (!next.IsSolidFloor || next.Floor == CreativeFloorKind.Falling)
                            next.Floor = CreativeFloorKind.Solid;
                        next.Prop = CreativePropKind.ItemBoxSpawner;
                        next.RotationQuarter = 0;
                        break;
                }

                bool changed = !cur.Equals(next);
                _cells[idx] = next;
                return changed;
            }

            public bool TryEraseCell(int x, int z)
            {
                if (!IsValidCoord(x, z) || IsSpawnCorner(x, z)) return false;

                int idx = ToCellIndex(x, z);
                CreativeCellData cur = _cells[idx];
                if (cur.Prop != CreativePropKind.None)
                {
                    cur.Prop = CreativePropKind.None;
                    if (cur.Floor == CreativeFloorKind.VolcanoObsidian)
                        cur.Floor = CreativeFloorKind.Solid;
                    _cells[idx] = cur;
                    return true;
                }
                if (cur.Floor != CreativeFloorKind.Void)
                {
                    _cells[idx] = default;
                    return true;
                }
                return false;
            }

            /// <summary>
            /// Generates an instant hilarious preset sandbox arena with bridges, falling tiles, ice patches,
            /// volcano geysers, flushing toilets, turbos, jump pads, bumpers, TNT barrels & item boxes!
            /// </summary>
            public void ApplyRandomChaosPreset(System.Random rng)
            {
                ResetToStarterLayout();
                rng = rng ?? new System.Random(20270101);

                // Add perimeter bridges & islands with a mix of Solid, Falling & Ice tiles
                for (int z = 0; z < GridSize; z++)
                {
                    for (int x = 0; x < GridSize; x++)
                    {
                        if (IsSpawnCorner(x, z)) continue;
                        if (GetCell(x, z).IsSolidFloor) continue;
                        double roll = rng.NextDouble();
                        if (roll < 0.28)
                            TryPlacePiece(x, z, CreativePieceId.SolidFloor, 0);
                        else if (roll < 0.46)
                            TryPlacePiece(x, z, CreativePieceId.FallingTile, 0);
                        else if (roll < 0.60)
                            TryPlacePiece(x, z, CreativePieceId.IceTile, 0);
                    }
                }

                // Sprinkle signature fun traps (always includes at least 1 Flushing Toilet + 1 Volcano Geyser + 2 Boxes!)
                TryPlacePiece(3, 3, CreativePieceId.FlushToilet, (byte)rng.Next(0, 4));
                TryPlacePiece(2, 3, CreativePieceId.VolcanoGeyser, 0);
                TryPlacePiece(4, 3, CreativePieceId.VolcanoGeyser, 0);
                TryPlacePiece(3, 2, CreativePieceId.ItemBoxSpawner, 0);
                TryPlacePiece(3, 4, CreativePieceId.ItemBoxSpawner, 0);

                CreativePieceId[] extras =
                {
                    CreativePieceId.TurboPad,
                    CreativePieceId.JumpPad,
                    CreativePieceId.Bumper,
                    CreativePieceId.ExplosiveBarrel,
                    CreativePieceId.OilPuddle,
                    CreativePieceId.WoodenWall,
                    CreativePieceId.FlushToilet
                };

                int placed = 0;
                for (int attempt = 0; attempt < 28 && placed < 8; attempt++)
                {
                    int rx = rng.Next(0, GridSize);
                    int rz = rng.Next(0, GridSize);
                    if (IsSpawnCorner(rx, rz)) continue;
                    CreativeCellData c = GetCell(rx, rz);
                    if (!c.IsSolidFloor || c.Floor == CreativeFloorKind.Falling || c.Prop != CreativePropKind.None)
                        continue;
                    CreativePieceId pick = extras[rng.Next(0, extras.Length)];
                    if (TryPlacePiece(rx, rz, pick, (byte)rng.Next(0, 4)))
                        placed++;
                }
            }

            public Vector3 PickSafeSolidPosition(Vector3 arenaCenter, System.Random rng, Vector3? avoidPos = null, float y = 1.65f, bool allowFalling = false)
            {
                var candidates = new List<Vector3>(CellCount);
                for (int z = 0; z < GridSize; z++)
                {
                    for (int x = 0; x < GridSize; x++)
                    {
                        CreativeCellData c = GetCell(x, z);
                        if (!c.IsSolidFloor) continue;
                        if (!allowFalling && c.Floor == CreativeFloorKind.Falling) continue;
                        if (IsPropSolidObstacle(c.Prop)) continue;
                        Vector3 wp = CellToWorld(x, z, arenaCenter, y);
                        if (avoidPos.HasValue)
                        {
                            Vector2 d = new Vector2(wp.x - avoidPos.Value.x, wp.z - avoidPos.Value.z);
                            if (d.magnitude < 4.5f) continue;
                        }
                        candidates.Add(wp);
                    }
                }
                if (candidates.Count > 0)
                {
                    int idx = rng != null ? rng.Next(0, candidates.Count) : 0;
                    return candidates[idx];
                }
                return CellToWorld(0, 0, arenaCenter, y);
            }

            public bool IsPointOnIce(Vector3 worldPos, Vector3 arenaCenter)
            {
                if (!WorldToCell(worldPos, arenaCenter, out int x, out int z)) return false;
                return GetCell(x, z).Floor == CreativeFloorKind.Ice;
            }

            public bool IsPointOverSolidFloor(Vector3 worldPos, Vector3 arenaCenter)
            {
                if (!WorldToCell(worldPos, arenaCenter, out int x, out int z)) return false;
                return GetCell(x, z).IsSolidFloor;
            }

            public Vector3 ComputeAiGoal(Vector3 carPos, Vector3 arenaCenter, Vector3? rivalPos, Vector3? boxPos, bool evadeThreat)
            {
                // If drifting over void, steer urgently back to the nearest solid tile!
                if (!IsPointOverSolidFloor(carPos, arenaCenter))
                    return FindNearestSolidTileCenter(carPos, arenaCenter);

                Vector3? desired = evadeThreat ? null : (boxPos ?? rivalPos);
                if (desired.HasValue && IsPointOverSolidFloor(desired.Value, arenaCenter))
                    return desired.Value;

                if (evadeThreat && rivalPos.HasValue)
                {
                    Vector3 away = carPos - rivalPos.Value;
                    away.y = 0f;
                    Vector3 probe = carPos + (away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward) * 9f;
                    return FindNearestSolidTileCenter(probe, arenaCenter);
                }

                // Prefer central plaza or nearest solid tile toward rival
                Vector3 target = rivalPos.HasValue ? Vector3.Lerp(arenaCenter, rivalPos.Value, 0.55f) : arenaCenter;
                return FindNearestSolidTileCenter(target, arenaCenter);
            }

            public Vector3 FindNearestSolidTileCenter(Vector3 worldPos, Vector3 arenaCenter)
            {
                float bestDistSq = float.MaxValue;
                Vector3 best = CellToWorld(3, 3, arenaCenter, 0f);
                for (int z = 0; z < GridSize; z++)
                {
                    for (int x = 0; x < GridSize; x++)
                    {
                        CreativeCellData c = GetCell(x, z);
                        if (!c.IsSolidFloor || IsPropSolidObstacle(c.Prop)) continue;
                        Vector3 wp = CellToWorld(x, z, arenaCenter, 0f);
                        float dSq = (wp.x - worldPos.x) * (wp.x - worldPos.x) + (wp.z - worldPos.z) * (wp.z - worldPos.z);
                        if (dSq < bestDistSq)
                        {
                            bestDistSq = dSq;
                            best = wp;
                        }
                    }
                }
                return best;
            }
        }
    }
}
