using System;
using System.Collections.Generic;
using UnityEngine;

namespace MotorBrawl.Core
{
    public enum CreativeRacePieceId : byte
    {
        None = 0,
        TurboStrip = 1,
        JumpRamp = 2,
        IcePatch = 3,
        OilSlick = 4,
        BumperPillar = 5,
        TntBarrel = 6,
        VolcanoVent = 7,
        FlushToilet = 8,
        ChicaneWall = 9,
        ExtraItemBox = 10
    }

    /// <summary>
    /// F-250: Pure deterministic spline-slot blueprint & arcade dealer for Creative Race Circuit ("CIRCUIT CREATIU").
    /// Maps 24 build stations around the 3-lap circuit x 3 lanes (Inner/Center/Outer = 72 spots) so 1-4 simultaneous
    /// gamepads zip around the racetrack dropping turbos, ramps, ice, oil, bumpers, TNT, volcano geysers,
    /// 3D Flushing Toilets, chicane walls, and extra item boxes in 22 snappy arcade seconds!
    /// </summary>
    public static class CreativeRaceEngine
    {
        public const int StationCount = 24;
        public const int LaneCount = 3; // 0 = Inner (-3.6m), 1 = Center (0m), 2 = Outer (+3.6m)
        public const int TotalSpotCount = StationCount * LaneCount; // 72 spots
        public const int PieceTypeCount = 10; // CreativeRacePieceId 1..10
        public const float LaneSpacing = 3.55f;
        public const float DefaultBuildDuration = 22.0f;

        // Station progress range skips the Start/Finish F1 grid zone (progress 0.00..0.06 & 0.94..1.00)
        // so starting cars never spawn blocked by a wall or toilet!
        public static float GetStationProgress01(int stationIndex)
        {
            int clamped = ((stationIndex % StationCount) + StationCount) % StationCount;
            return Mathf.Lerp(0.065f, 0.935f, clamped / (float)(StationCount - 1));
        }

        public static float GetLaneLateralOffset(int laneIndex)
        {
            int clamped = Mathf.Clamp(laneIndex, 0, LaneCount - 1);
            return (clamped - 1) * LaneSpacing;
        }

        public static int ToSpotIndex(int stationIndex, int laneIndex)
        {
            int s = ((stationIndex % StationCount) + StationCount) % StationCount;
            int l = Mathf.Clamp(laneIndex, 0, LaneCount - 1);
            return s * LaneCount + l;
        }

        public static void FromSpotIndex(int spotIndex, out int stationIndex, out int laneIndex)
        {
            int clamped = Mathf.Clamp(spotIndex, 0, TotalSpotCount - 1);
            stationIndex = clamped / LaneCount;
            laneIndex = clamped % LaneCount;
        }

        public static void ComputeSpotPose(int stationIndex, int laneIndex, out Vector3 worldPos, out Quaternion worldRot)
        {
            float p01 = GetStationProgress01(stationIndex);
            RaceTrackSample sample = RaceCircuitEngine.SampleAtProgress(p01, RaceMapType.CustomCircuit);
            float lat = GetLaneLateralOffset(laneIndex);
            worldPos = sample.Position + sample.Right * lat;
            worldPos.y = 0f;
            Vector3 fwd = sample.Forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            worldRot = Quaternion.LookRotation(fwd.normalized, Vector3.up);
        }

        public static bool FindNearestSpot(Vector3 worldPos, float maxRadius, out int bestStation, out int bestLane)
        {
            bestStation = 0;
            bestLane = 1;
            float bestSqr = maxRadius * maxRadius;
            bool found = false;
            for (int s = 0; s < StationCount; s++)
            {
                for (int l = 0; l < LaneCount; l++)
                {
                    ComputeSpotPose(s, l, out Vector3 sp, out _);
                    float dx = worldPos.x - sp.x;
                    float dz = worldPos.z - sp.z;
                    float sqr = dx * dx + dz * dz;
                    if (sqr < bestSqr)
                    {
                        bestSqr = sqr;
                        bestStation = s;
                        bestLane = l;
                        found = true;
                    }
                }
            }
            return found;
        }

        public static int PackSpotUpdate(int spotIndex, CreativeRacePieceId piece)
        {
            return (Mathf.Clamp(spotIndex, 0, TotalSpotCount - 1) & 0xFF) | (((int)piece & 0xFF) << 8);
        }

        public static void UnpackSpotUpdate(int packed, out int spotIndex, out CreativeRacePieceId piece)
        {
            spotIndex = Mathf.Clamp(packed & 0xFF, 0, TotalSpotCount - 1);
            byte raw = (byte)((packed >> 8) & 0xFF);
            piece = raw <= (byte)CreativeRacePieceId.ExtraItemBox ? (CreativeRacePieceId)raw : CreativeRacePieceId.None;
        }

        public static CreativeRacePieceId PickNextArcadePiece(CreativeRacePieceId current, System.Random rng)
        {
            if (rng == null)
                return NextSequentialPiece(current);
            for (int attempt = 0; attempt < 8; attempt++)
            {
                CreativeRacePieceId c = (CreativeRacePieceId)(1 + rng.Next(0, PieceTypeCount));
                if (c != current) return c;
            }
            return NextSequentialPiece(current);
        }

        public static CreativeRacePieceId NextSequentialPiece(CreativeRacePieceId current)
        {
            int cur = (int)current;
            if (cur < 1 || cur > PieceTypeCount) return CreativeRacePieceId.TurboStrip;
            return (CreativeRacePieceId)((cur % PieceTypeCount) + 1);
        }

        public static string GetPieceDisplayKey(CreativeRacePieceId piece)
        {
            switch (piece)
            {
                case CreativeRacePieceId.TurboStrip: return "NEON TURBO";
                case CreativeRacePieceId.JumpRamp: return "JUMP PAD";
                case CreativeRacePieceId.IcePatch: return "ICE FLOOR";
                case CreativeRacePieceId.OilSlick: return "OIL SLICK";
                case CreativeRacePieceId.BumperPillar: return "PINBALL BUMPER";
                case CreativeRacePieceId.TntBarrel: return "TNT BARREL";
                case CreativeRacePieceId.VolcanoVent: return "VOLCANO GEYSER";
                case CreativeRacePieceId.FlushToilet: return "FLUSH TOILET";
                case CreativeRacePieceId.ChicaneWall: return "PIRATE WALL";
                case CreativeRacePieceId.ExtraItemBox: return "ITEM BOX";
                default: return "NEON TURBO";
            }
        }

        public static string GetPieceShortBadge(CreativeRacePieceId piece)
        {
            switch (piece)
            {
                case CreativeRacePieceId.TurboStrip: return "TURBO";
                case CreativeRacePieceId.JumpRamp: return "JUMP";
                case CreativeRacePieceId.IcePatch: return "ICE";
                case CreativeRacePieceId.OilSlick: return "OIL";
                case CreativeRacePieceId.BumperPillar: return "BOUNCE";
                case CreativeRacePieceId.TntBarrel: return "TNT";
                case CreativeRacePieceId.VolcanoVent: return "LAVA";
                case CreativeRacePieceId.FlushToilet: return "WC";
                case CreativeRacePieceId.ChicaneWall: return "WALL";
                case CreativeRacePieceId.ExtraItemBox: return "BOX";
                default: return "TURBO";
            }
        }

        public static Color GetPieceAccentColor(CreativeRacePieceId piece)
        {
            switch (piece)
            {
                case CreativeRacePieceId.TurboStrip: return new Color(0.84f, 0.18f, 0.92f, 1f);
                case CreativeRacePieceId.JumpRamp: return new Color(0.98f, 0.78f, 0.12f, 1f);
                case CreativeRacePieceId.IcePatch: return new Color(0.24f, 0.76f, 0.98f, 1f);
                case CreativeRacePieceId.OilSlick: return new Color(0.24f, 0.30f, 0.46f, 1f);
                case CreativeRacePieceId.BumperPillar: return new Color(0.94f, 0.24f, 0.28f, 1f);
                case CreativeRacePieceId.TntBarrel: return new Color(0.86f, 0.14f, 0.14f, 1f);
                case CreativeRacePieceId.VolcanoVent: return new Color(0.95f, 0.30f, 0.08f, 1f);
                case CreativeRacePieceId.FlushToilet: return new Color(0.12f, 0.74f, 0.90f, 1f);
                case CreativeRacePieceId.ChicaneWall: return new Color(0.68f, 0.42f, 0.16f, 1f);
                case CreativeRacePieceId.ExtraItemBox: return new Color(0.96f, 0.62f, 0.10f, 1f);
                default: return Color.white;
            }
        }

        public static DerbyCameraRigTarget ComputeBuildCameraRig()
        {
            return new DerbyCameraRigTarget
            {
                FocusPoint = new Vector3(0f, 0f, -9.5f),
                CameraOffset = new Vector3(0f, 130.0f, -32.0f),
                TargetFov = 56.0f
            };
        }

        public sealed class CreativeRaceBlueprint
        {
            private readonly CreativeRacePieceId[] _spots = new CreativeRacePieceId[TotalSpotCount];

            public CreativeRacePieceId GetSpot(int stationIndex, int laneIndex)
            {
                return _spots[ToSpotIndex(stationIndex, laneIndex)];
            }

            public CreativeRacePieceId GetSpotByIndex(int spotIndex)
            {
                if (spotIndex < 0 || spotIndex >= TotalSpotCount) return CreativeRacePieceId.None;
                return _spots[spotIndex];
            }

            public void SetSpotDirect(int spotIndex, CreativeRacePieceId piece)
            {
                if (spotIndex < 0 || spotIndex >= TotalSpotCount) return;
                _spots[spotIndex] = piece;
            }

            public int PlacedCount
            {
                get
                {
                    int n = 0;
                    for (int i = 0; i < TotalSpotCount; i++)
                        if (_spots[i] != CreativeRacePieceId.None) n++;
                    return n;
                }
            }

            public void ClearAll()
            {
                for (int i = 0; i < TotalSpotCount; i++)
                    _spots[i] = CreativeRacePieceId.None;
            }

            public bool TryPlace(int stationIndex, int laneIndex, CreativeRacePieceId piece)
            {
                if (piece == CreativeRacePieceId.None) return false;
                int idx = ToSpotIndex(stationIndex, laneIndex);
                if (_spots[idx] == piece) return false;
                _spots[idx] = piece;
                return true;
            }

            public bool TryErase(int stationIndex, int laneIndex)
            {
                int idx = ToSpotIndex(stationIndex, laneIndex);
                if (_spots[idx] == CreativeRacePieceId.None) return false;
                _spots[idx] = CreativeRacePieceId.None;
                return true;
            }

            public void ApplyRandomChaosPreset(System.Random rng)
            {
                ClearAll();
                rng = rng ?? new System.Random(20270101);
                // Always seed signature fun spots around the lap!
                TryPlace(2, 1, CreativeRacePieceId.TurboStrip);
                TryPlace(6, 1, CreativeRacePieceId.FlushToilet);
                TryPlace(10, 1, CreativeRacePieceId.JumpRamp);
                TryPlace(14, 1, CreativeRacePieceId.VolcanoVent);
                TryPlace(18, 1, CreativeRacePieceId.FlushToilet);
                TryPlace(21, 1, CreativeRacePieceId.TurboStrip);

                for (int s = 0; s < StationCount; s += 2)
                {
                    int lane = rng.Next(0, LaneCount);
                    if (GetSpot(s, lane) != CreativeRacePieceId.None) continue;
                    CreativeRacePieceId pick = (CreativeRacePieceId)(1 + rng.Next(0, PieceTypeCount));
                    TryPlace(s, lane, pick);
                }
            }

            public bool IsPointOnPlacedIce(Vector3 worldPos)
            {
                for (int i = 0; i < TotalSpotCount; i++)
                {
                    if (_spots[i] != CreativeRacePieceId.IcePatch) continue;
                    FromSpotIndex(i, out int st, out int ln);
                    ComputeSpotPose(st, ln, out Vector3 wp, out _);
                    float dx = worldPos.x - wp.x;
                    float dz = worldPos.z - wp.z;
                    if (dx * dx + dz * dz <= 18.5f) return true;
                }
                return false;
            }
        }
    }
}
