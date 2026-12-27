using System;
using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.Visuals;
using UnityEngine;

namespace MotorBrawl.Derby
{
    public sealed class FallingPlatformTileRig
    {
        public int TileIndex;
        public Transform Pivot;
        public BoxCollider DeckCollider;
        public Renderer[] RimLedRenderers;
        public GameObject SafeBeamRoot;
        public Transform SafeBeaconDiamond;
        public GameObject DangerOverlayRoot;
        public Vector3 BaseLocalPos;
    }

    public sealed class FallingPlatformsArenaRig
    {
        public FallingPlatformTileRig[] Tiles;
        public Material IdleRimMat;
        public Material SafeRimMat;
        public Material DangerRimMat;
        public Material DangerFlashAltMat;
        public Material SafeBeamMat;
        public Material DangerOverlayMat;
        public AudioClip WarningBeepClip;
        public AudioClip DropRumbleClip;
        public AudioClip RiseChimeClip;
    }

    /// <summary>
    /// F-186: Procedural MotorBrawl '98 arcade 3D Falling Platforms Arena builder + synthesized alert/drop/rise SFX.
    /// - Builds a vibrant 3x3 floating bumper-car stadium deck (9 independently animated numbered color-coded tiles #1..#9)
    ///   with bright Emerald-Gold SAFE beacons/beams, flashing Crimson-Amber hazard borders on doomed tiles,
    ///   mechanical piston columns underneath, and sunny Mediterranean floating corner towers & bunting pennants.
    /// - Registers EVERY procedural Mesh, Texture2D, Material & AudioClip in ownedAssets for guaranteed 0 memory leaks.
    /// </summary>
    public static class FallingPlatformsArenaBuilder
    {
        public static FallingPlatformsArenaRig BuildFallingPlatformsArena(
            GameObject arenaRoot,
            Vector3 arenaCenter,
            List<UnityEngine.Object> ownedAssets,
            Dictionary<string, Material> cachedMats,
            Func<string, Color, float, bool, Material> getSolidMat,
            Func<Color, Material> createTransparentUnlitMat,
            Func<Texture2D, Material> createRoadTexturedMat)
        {
            var rig = new FallingPlatformsArenaRig
            {
                Tiles = new FallingPlatformTileRig[FallingPlatformsEngine.TileCount]
            };

            rig.IdleRimMat = getSolidMat("FPRimIdle", new Color(0.98f, 0.94f, 0.80f, 1f), 0.55f, true);
            rig.SafeRimMat = getSolidMat("FPRimSafe", new Color(0.18f, 0.98f, 0.44f, 1f), 0.85f, true);
            rig.DangerRimMat = getSolidMat("FPRimDanger", new Color(1.00f, 0.22f, 0.14f, 1f), 0.85f, true);
            rig.DangerFlashAltMat = getSolidMat("FPRimDangerAlt", new Color(1.00f, 0.72f, 0.10f, 1f), 0.85f, true);
            rig.SafeBeamMat = createTransparentUnlitMat(new Color(0.20f, 1.00f, 0.48f, 0.24f));
            rig.DangerOverlayMat = createTransparentUnlitMat(new Color(1.00f, 0.16f, 0.12f, 0.30f));

            Material steelUnderMat = getSolidMat("FPUnderSteel", new Color(0.17f, 0.21f, 0.31f, 1f), 0.40f, false);
            Material pistonMat = getSolidMat("FPPistonChrome", new Color(0.68f, 0.74f, 0.84f, 1f), 0.75f, false);
            Material safeStarMat = getSolidMat("FPSafeBeaconGold", new Color(1.00f, 0.90f, 0.24f, 1f), 0.90f, true);

            GameObject tilesRoot = new GameObject("FallingPlatformsGrid");
            tilesRoot.transform.SetParent(arenaRoot.transform, false);

            float tileW = FallingPlatformsEngine.TileSize;
            float colW = FallingPlatformsEngine.TileColliderSize;
            float thick = FallingPlatformsEngine.TileThickness;

            for (int i = 0; i < FallingPlatformsEngine.TileCount; i++)
            {
                Vector3 localCenter = FallingPlatformsEngine.GetTileCenterLocal(i);
                Color tileColor = FallingPlatformsEngine.TilePalette[i % FallingPlatformsEngine.TilePalette.Length];

                GameObject pivot = new GameObject($"FallingPlatformTile_{i + 1}");
                pivot.transform.SetParent(tilesRoot.transform, false);
                pivot.transform.localPosition = localCenter;

                // 1. Solid WheelCollider-compatible Road deck collider (top face strictly flush at y = 0!)
                GameObject deckColObj = new GameObject("DerbyArenaDeck");
                deckColObj.transform.SetParent(pivot.transform, false);
                deckColObj.tag = "Road";
                BoxCollider boxCol = deckColObj.AddComponent<BoxCollider>();
                boxCol.center = new Vector3(0f, -thick * 0.5f, 0f);
                boxCol.size = new Vector3(colW, thick, colW);

                // 2. Crisp procedural numbered arcade bumper-car tile top slab
                Texture2D tileTex = BuildNumberedTileTexture(256, i + 1, tileColor);
                ownedAssets.Add(tileTex);
                Material tileMat = createRoadTexturedMat(tileTex);

                GameObject topQuad = CreateTopQuadMeshObject($"TileTopSurface_{i + 1}", tileW, ownedAssets);
                topQuad.transform.SetParent(pivot.transform, false);
                topQuad.transform.localPosition = new Vector3(0f, 0.02f, 0f);
                MeshRenderer topMr = topQuad.GetComponent<MeshRenderer>();
                topMr.sharedMaterial = tileMat;
                topMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                // 3. Structural platform body hull + pneumatic support strut beneath the deck
                //    (Top of hull seated at y = -0.44m, strictly below TileTopSurface at +0.02m -> 0 PSX Z-fighting!)
                GameObject hull = GameObject.CreatePrimitive(PrimitiveType.Cube);
                hull.name = $"TileHull_{i + 1}";
                UnityEngine.Object.Destroy(hull.GetComponent<Collider>());
                hull.transform.SetParent(pivot.transform, false);
                hull.transform.localPosition = new Vector3(0f, -thick * 0.5f - 0.22f, 0f);
                hull.transform.localScale = new Vector3(tileW - 0.15f, thick - 0.44f, tileW - 0.15f);
                hull.GetComponent<MeshRenderer>().sharedMaterial = steelUnderMat;

                GameObject piston = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                piston.name = $"TilePiston_{i + 1}";
                UnityEngine.Object.Destroy(piston.GetComponent<Collider>());
                piston.transform.SetParent(pivot.transform, false);
                piston.transform.localPosition = new Vector3(0f, -thick - 5.5f, 0f);
                piston.transform.localScale = new Vector3(3.2f, 5.5f, 3.2f);
                piston.GetComponent<MeshRenderer>().sharedMaterial = pistonMat;

                // 4. Four bright glowing perimeter LED edge rails (shift Emerald when SAFE, Crimson/Amber when DOOMED!)
                var rimRenderers = new Renderer[4];
                float railOffset = tileW * 0.5f - 0.24f;
                Vector3[] railPositions =
                {
                    new Vector3(0f, 0.09f,  railOffset),
                    new Vector3(0f, 0.09f, -railOffset),
                    new Vector3( railOffset, 0.09f, 0f),
                    new Vector3(-railOffset, 0.09f, 0f)
                };
                Vector3[] railScales =
                {
                    new Vector3(tileW, 0.14f, 0.48f),
                    new Vector3(tileW, 0.14f, 0.48f),
                    new Vector3(0.48f, 0.14f, tileW),
                    new Vector3(0.48f, 0.14f, tileW)
                };

                for (int r = 0; r < 4; r++)
                {
                    GameObject rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    rail.name = $"TileRimLed_{r}";
                    UnityEngine.Object.Destroy(rail.GetComponent<Collider>());
                    rail.transform.SetParent(pivot.transform, false);
                    rail.transform.localPosition = railPositions[r];
                    rail.transform.localScale = railScales[r];
                    MeshRenderer mr = rail.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = rig.IdleRimMat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    rimRenderers[r] = mr;
                }

                // 5. Tall Emerald-Gold SAFE Light Beam & Floating Overhead Beacon Diamond (enabled ONLY when tile is SAFE!)
                GameObject safeRoot = new GameObject($"TileSafeBeacon_{i + 1}");
                safeRoot.transform.SetParent(pivot.transform, false);

                // 4 glowing vertical corner light-pillars framing the safe island without obscuring the cars inside!
                float pillarCorner = tileW * 0.5f - 0.55f;
                for (int px = -1; px <= 1; px += 2)
                {
                    for (int pz = -1; pz <= 1; pz += 2)
                    {
                        GameObject beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        beam.name = "SafeCornerBeam";
                        UnityEngine.Object.Destroy(beam.GetComponent<Collider>());
                        beam.transform.SetParent(safeRoot.transform, false);
                        beam.transform.localPosition = new Vector3(px * pillarCorner, 4.8f, pz * pillarCorner);
                        beam.transform.localScale = new Vector3(0.72f, 4.8f, 0.72f);
                        MeshRenderer bmr = beam.GetComponent<MeshRenderer>();
                        bmr.sharedMaterial = rig.SafeBeamMat;
                        bmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                        GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        post.name = "SafeCornerPost";
                        UnityEngine.Object.Destroy(post.GetComponent<Collider>());
                        post.transform.SetParent(safeRoot.transform, false);
                        post.transform.localPosition = new Vector3(px * pillarCorner, 0.55f, pz * pillarCorner);
                        post.transform.localScale = new Vector3(0.95f, 0.55f, 0.95f);
                        MeshRenderer pmr = post.GetComponent<MeshRenderer>();
                        pmr.sharedMaterial = rig.SafeRimMat;
                        pmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                }

                // Translucent green safe aura frame cleanly above the safe deck (0 Z-fighting)
                GameObject safeGlowSlab = GameObject.CreatePrimitive(PrimitiveType.Cube);
                safeGlowSlab.name = "SafeGlowFrame";
                UnityEngine.Object.Destroy(safeGlowSlab.GetComponent<Collider>());
                safeGlowSlab.transform.SetParent(safeRoot.transform, false);
                safeGlowSlab.transform.localPosition = new Vector3(0f, 0.18f, 0f);
                safeGlowSlab.transform.localScale = new Vector3(tileW - 0.6f, 0.06f, tileW - 0.6f);
                MeshRenderer sgMr = safeGlowSlab.GetComponent<MeshRenderer>();
                sgMr.sharedMaterial = rig.SafeBeamMat;
                sgMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                // Floating spinning golden safe diamond floating cleanly above the safe tile
                GameObject diamond = GameObject.CreatePrimitive(PrimitiveType.Cube);
                diamond.name = "SafeOverheadDiamond";
                UnityEngine.Object.Destroy(diamond.GetComponent<Collider>());
                diamond.transform.SetParent(safeRoot.transform, false);
                diamond.transform.localPosition = new Vector3(0f, 7.6f, 0f);
                diamond.transform.localRotation = Quaternion.Euler(45f, 45f, 45f);
                diamond.transform.localScale = new Vector3(1.85f, 1.85f, 1.85f);
                MeshRenderer dmMr = diamond.GetComponent<MeshRenderer>();
                dmMr.sharedMaterial = safeStarMat;
                dmMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                safeRoot.SetActive(false);

                // 6. Flashing Crimson Hazard X-Overlay on doomed tiles during Warning!
                GameObject dangerRoot = new GameObject($"TileDangerOverlay_{i + 1}");
                dangerRoot.transform.SetParent(pivot.transform, false);
                for (int d = -1; d <= 1; d += 2)
                {
                    GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    bar.name = d < 0 ? "DangerCrossA" : "DangerCrossB";
                    UnityEngine.Object.Destroy(bar.GetComponent<Collider>());
                    bar.transform.SetParent(dangerRoot.transform, false);
                    bar.transform.localPosition = new Vector3(0f, 0.24f, 0f);
                    bar.transform.localRotation = Quaternion.Euler(0f, d * 45f, 0f);
                    bar.transform.localScale = new Vector3(tileW * 1.05f, 0.05f, 1.65f);
                    MeshRenderer dmr = bar.GetComponent<MeshRenderer>();
                    dmr.sharedMaterial = rig.DangerOverlayMat;
                    dmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                dangerRoot.SetActive(false);

                rig.Tiles[i] = new FallingPlatformTileRig
                {
                    TileIndex = i,
                    Pivot = pivot.transform,
                    DeckCollider = boxCol,
                    RimLedRenderers = rimRenderers,
                    SafeBeamRoot = safeRoot,
                    SafeBeaconDiamond = diamond.transform,
                    DangerOverlayRoot = dangerRoot,
                    BaseLocalPos = localCenter
                };
            }

            // 7. Sunny Mediterranean Sky-Stadium Surroundings (zero colliders, deep void well below FallDeathHeightY!)
            BuildSkyStadiumBackdrop(arenaRoot.transform, getSolidMat, createTransparentUnlitMat);

            // 8. Synthesize cached procedural Warning Beep, Drop Rumble & Rise Chime AudioClips (0 leaks!)
            rig.WarningBeepClip = SynthesizeWarningBeepClip();
            rig.DropRumbleClip = SynthesizeDropRumbleClip();
            rig.RiseChimeClip = SynthesizeRiseChimeClip();
            ownedAssets.Add(rig.WarningBeepClip);
            ownedAssets.Add(rig.DropRumbleClip);
            ownedAssets.Add(rig.RiseChimeClip);

            return rig;
        }

        private static GameObject CreateTopQuadMeshObject(string name, float size, List<UnityEngine.Object> ownedAssets)
        {
            float h = size * 0.5f;
            Mesh m = new Mesh { name = name + "_Mesh" };
            m.vertices = new[]
            {
                new Vector3(-h, 0f, -h),
                new Vector3(-h, 0f,  h),
                new Vector3( h, 0f,  h),
                new Vector3( h, 0f, -h)
            };
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            m.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 0f)
            };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateBounds();
            ownedAssets.Add(m);

            GameObject go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            go.AddComponent<MeshRenderer>();
            return go;
        }

        private static void BuildSkyStadiumBackdrop(
            Transform root,
            Func<string, Color, float, bool, Material> getSolidMat,
            Func<Color, Material> createTransparentUnlitMat)
        {
            Material limestoneMat = getSolidMat("FPSkyLimestone", new Color(0.92f, 0.87f, 0.76f, 1f), 0.22f, false);
            Material towerNavyMat = getSolidMat("FPSkyTowerNavy", new Color(0.16f, 0.21f, 0.34f, 1f), 0.35f, false);
            Material goldMat = getSolidMat("FPSkyGold", new Color(1.00f, 0.82f, 0.18f, 1f), 0.80f, true);
            Material seaMat = getSolidMat("FPSkySea", new Color(0.12f, 0.48f, 0.74f, 1f), 0.55f, false);
            Material outerFrameMat = getSolidMat("FPOuterFrame", new Color(0.24f, 0.29f, 0.42f, 1f), 0.30f, false);

            // Deep coastal sea below the arena (y = -32m; doomed tiles plummet to -42m cleanly UNDER the sea surface!)
            GameObject sea = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            sea.name = "DerbyThrusterHalo";
            UnityEngine.Object.Destroy(sea.GetComponent<Collider>());
            sea.transform.SetParent(root, false);
            sea.transform.localPosition = new Vector3(0f, -32.0f, 0f);
            sea.transform.localScale = new Vector3(260f, 0.4f, 260f);
            sea.GetComponent<MeshRenderer>().sharedMaterial = seaMat;

            // Outer glowing perimeter catwalk energy frame (visual guide marking the 3x3 grid boundary)
            float frameHalf = FallingPlatformsEngine.GridHalfExtent + 0.55f;
            GameObject ringObj = new GameObject("DerbyRimEnergyRing");
            ringObj.transform.SetParent(root, false);
            ringObj.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            LineRenderer lr = ringObj.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.startWidth = 0.26f;
            lr.endWidth = 0.26f;
            lr.positionCount = 4;
            lr.SetPosition(0, new Vector3(-frameHalf, 0f, -frameHalf));
            lr.SetPosition(1, new Vector3(-frameHalf, 0f,  frameHalf));
            lr.SetPosition(2, new Vector3( frameHalf, 0f,  frameHalf));
            lr.SetPosition(3, new Vector3( frameHalf, 0f, -frameHalf));
            lr.sharedMaterial = createTransparentUnlitMat(new Color(0.98f, 0.86f, 0.36f, 0.65f));

            // 4 Floating Stadium Corner Winch-Towers outside the 3x3 grid + festive carnival bunting!
            float towerDist = FallingPlatformsEngine.GridHalfExtent + 9.5f;
            Vector3[] towerTops = new Vector3[4];
            Vector2[] corners =
            {
                new Vector2(-towerDist,  towerDist),
                new Vector2( towerDist,  towerDist),
                new Vector2( towerDist, -towerDist),
                new Vector2(-towerDist, -towerDist)
            };

            Color[] pennantColors =
            {
                new Color(0.96f, 0.26f, 0.26f, 1f),
                new Color(1.00f, 0.82f, 0.16f, 1f),
                new Color(0.16f, 0.78f, 0.96f, 1f),
                new Color(0.24f, 0.86f, 0.42f, 1f)
            };

            for (int i = 0; i < 4; i++)
            {
                Vector3 basePos = new Vector3(corners[i].x, -2.5f, corners[i].y);
                bool isNorth = corners[i].y > 0f;
                float towerH = isNorth ? 14.0f : 7.5f; // Keep South towers lower so camera sightline is 100% clear!

                CreateDeco(PrimitiveType.Cylinder, $"FPWinchBase_{i}", root, basePos + Vector3.up * -4.0f, Quaternion.identity, new Vector3(6.8f, 5.0f, 6.8f), limestoneMat);
                CreateDeco(PrimitiveType.Cube, $"FPWinchPillar_{i}", root, basePos + Vector3.up * (towerH * 0.5f), Quaternion.Euler(0f, 45f, 0f), new Vector3(2.4f, towerH, 2.4f), towerNavyMat);
                CreateDeco(PrimitiveType.Cube, $"FPWinchRing_{i}", root, basePos + Vector3.up * (towerH * 0.72f), Quaternion.Euler(0f, 45f, 0f), new Vector3(3.1f, 0.8f, 3.1f), outerFrameMat);
                CreateDeco(PrimitiveType.Sphere, $"FPWinchBeacon_{i}", root, basePos + Vector3.up * (towerH + 1.1f), Quaternion.identity, Vector3.one * 2.1f, goldMat);
                towerTops[i] = basePos + Vector3.up * (towerH + 0.6f);
            }

            // Festive arcade pennants along the northern, western, and eastern sky-spans (leaving southern view wide open!)
            int[][] spans = { new[] { 0, 1 }, new[] { 3, 0 }, new[] { 1, 2 } };
            for (int s = 0; s < spans.Length; s++)
            {
                Vector3 a = towerTops[spans[s][0]];
                Vector3 b = towerTops[spans[s][1]];
                Quaternion rot = Quaternion.LookRotation((b - a).normalized, Vector3.up);
                const int flags = 11;
                for (int f = 1; f <= flags; f++)
                {
                    float t = f / (float)(flags + 1);
                    float sag = Mathf.Sin(t * Mathf.PI) * 2.2f;
                    Vector3 pos = Vector3.Lerp(a, b, t) - Vector3.up * sag;
                    Material fMat = getSolidMat($"FPPennant_{(s * 3 + f) % pennantColors.Length}", pennantColors[(s * 3 + f) % pennantColors.Length], 0.3f, false);
                    CreateDeco(PrimitiveType.Cube, $"FPPennant_{s}_{f}", root, pos - Vector3.up * 0.55f, rot, new Vector3(0.16f, 1.25f, 1.05f), fMat);
                }
            }
        }

        private static void CreateDeco(PrimitiveType type, string name, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            UnityEngine.Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        // Bold 5x7 pixel-font bitmaps for tile numbers 1..9 so every platform is instantly identifiable!
        private static readonly string[][] DigitGlyphs =
        {
            new[] { "..#..", ".##..", "..#..", "..#..", "..#..", "..#..", ".###." }, // 1
            new[] { ".###.", "#...#", "....#", "..##.", ".#...", "#....", "#####" }, // 2
            new[] { ".###.", "#...#", "....#", "..##.", "....#", "#...#", ".###." }, // 3
            new[] { "...#.", "..##.", ".#.#.", "#..#.", "#####", "...#.", "...#." }, // 4
            new[] { "#####", "#....", "####.", "....#", "....#", "#...#", ".###." }, // 5
            new[] { ".###.", "#....", "####.", "#...#", "#...#", "#...#", ".###." }, // 6
            new[] { "#####", "....#", "...#.", "..#..", ".#...", ".#...", ".#..." }, // 7
            new[] { ".###.", "#...#", "#...#", ".###.", "#...#", "#...#", ".###." }, // 8
            new[] { ".###.", "#...#", "#...#", ".####", "....#", "....#", ".###." }  // 9
        };

        private static Texture2D BuildNumberedTileTexture(int size, int tileNumber, Color accentColor)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.name = $"FallingPlatformTileTex_{tileNumber}";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.anisoLevel = 8;

            Color ink = new Color(0.11f, 0.13f, 0.21f, 1f);
            Color tarmacA = new Color(0.24f, 0.28f, 0.38f, 1f);
            Color tarmacB = new Color(0.29f, 0.34f, 0.45f, 1f);
            Color cream = new Color(0.98f, 0.97f, 0.92f, 1f);
            Color softAccent = Color.Lerp(accentColor, cream, 0.22f);

            Color[] px = new Color[size * size];
            int glyphIdx = Mathf.Clamp(tileNumber - 1, 0, DigitGlyphs.Length - 1);
            string[] glyph = DigitGlyphs[glyphIdx];

            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size; // 0..1
                float cy = ny * 2f - 1f;       // -1..1
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size;
                    float cx = nx * 2f - 1f;
                    float edgeDist = Mathf.Max(Mathf.Abs(cx), Mathf.Abs(cy));
                    float r = Mathf.Sqrt(cx * cx + cy * cy);

                    // Subtle bumper-car 4x4 checkerboard asphalt interior
                    int chkX = Mathf.FloorToInt(nx * 6f);
                    int chkY = Mathf.FloorToInt(ny * 6f);
                    Color col = ((chkX + chkY) & 1) == 0 ? tarmacA : tarmacB;

                    // Crisp outer color-coded arcade frame + ink trim
                    if (edgeDist > 0.94f)
                    {
                        col = ink;
                    }
                    else if (edgeDist > 0.80f)
                    {
                        // Alternating bold accent & cream corner hazard chevrons on outer band
                        bool cornerHighlight = Mathf.Abs(cx) > 0.72f && Mathf.Abs(cy) > 0.72f;
                        col = cornerHighlight ? cream : accentColor;
                    }
                    else if (edgeDist > 0.77f)
                    {
                        col = ink;
                    }
                    else if (r <= 0.48f)
                    {
                        // Center bright circular medallion carrying the bold tile number!
                        if (r > 0.44f)
                            col = ink;
                        else if (r > 0.39f)
                            col = cream;
                        else
                            col = softAccent;
                    }

                    // Stamp crisp centered 5x7 digit glyph with fine texel-space ink outline (keeps 6, 8, 9 holes crystal clear!)
                    bool hitDigit = SampleDigitGlyph(glyph, cx, cy);
                    if (hitDigit)
                    {
                        col = cream;
                    }
                    else if (Mathf.Abs(cx) < 0.30f && Mathf.Abs(cy) < 0.36f)
                    {
                        const float outlineStep = 0.022f;
                        bool nearEdge =
                            SampleDigitGlyph(glyph, cx - outlineStep, cy) ||
                            SampleDigitGlyph(glyph, cx + outlineStep, cy) ||
                            SampleDigitGlyph(glyph, cx, cy - outlineStep) ||
                            SampleDigitGlyph(glyph, cx, cy + outlineStep) ||
                            SampleDigitGlyph(glyph, cx - outlineStep, cy - outlineStep) ||
                            SampleDigitGlyph(glyph, cx + outlineStep, cy + outlineStep) ||
                            SampleDigitGlyph(glyph, cx - outlineStep, cy + outlineStep) ||
                            SampleDigitGlyph(glyph, cx + outlineStep, cy - outlineStep);
                        if (nearEdge) col = ink;
                    }

                    px[y * size + x] = col;
                }
            }

            tex.SetPixels(px);
            tex.Apply(true, false);
            return tex;
        }

        private static bool SampleDigitGlyph(string[] glyph, float cx, float cy)
        {
            if (Mathf.Abs(cx) >= 0.24f || Mathf.Abs(cy) >= 0.31f) return false;
            float gx = (cx + 0.24f) / 0.48f;
            float gy = 1f - ((cy + 0.31f) / 0.62f);
            int gc = Mathf.Clamp(Mathf.FloorToInt(gx * 5f), 0, 4);
            int gr = Mathf.Clamp(Mathf.FloorToInt(gy * 7f), 0, 6);
            return glyph[gr][gc] == '#';
        }

        private static AudioClip SynthesizeWarningBeepClip()
        {
            const int sr = 22050;
            int len = Mathf.RoundToInt(sr * 0.16f);
            float[] samples = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Clamp01(t / 0.008f) * Mathf.Clamp01((0.16f - t) / 0.06f);
                float tone = Mathf.Sin(2f * Mathf.PI * 660f * t) * 0.6f
                    + Mathf.Sin(2f * Mathf.PI * 990f * t) * 0.25f;
                samples[i] = Mathf.Clamp(tone * env * 0.55f, -0.9f, 0.9f);
            }
            AudioClip clip = AudioClip.Create("FallingPlatformsWarningBeep", len, 1, sr, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip SynthesizeDropRumbleClip()
        {
            const int sr = 22050;
            int len = Mathf.RoundToInt(sr * 0.65f);
            float[] samples = new float[len];
            uint seed = 0x51A7F00Du;
            float lp = 0f;
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                float u = t / 0.65f;
                seed = seed * 1664525u + 1013904223u;
                float noise = ((seed >> 8) / 16777216f) * 2f - 1f;
                lp = Mathf.Lerp(lp, noise, 0.08f);
                float freq = Mathf.Lerp(175f, 44f, u);
                float sub = Mathf.Sin(2f * Mathf.PI * freq * t);
                float clunk = Mathf.Exp(-t * 24f) * Mathf.Sin(2f * Mathf.PI * 240f * t) * 0.55f;
                float env = Mathf.Clamp01(t / 0.015f) * Mathf.Clamp01((1f - u) / 0.35f);
                samples[i] = Mathf.Clamp((sub * 0.52f + lp * 0.42f + clunk) * env * 0.68f, -0.95f, 0.95f);
            }
            AudioClip clip = AudioClip.Create("FallingPlatformsDropRumble", len, 1, sr, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip SynthesizeRiseChimeClip()
        {
            const int sr = 22050;
            int len = Mathf.RoundToInt(sr * 0.48f);
            float[] samples = new float[len];
            float[] notes = { 440f, 554.37f, 659.25f, 880f };
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)sr;
                int idx = Mathf.Clamp(Mathf.FloorToInt(t / 0.10f), 0, notes.Length - 1);
                float localT = t - idx * 0.10f;
                float env = Mathf.Clamp01(localT / 0.008f) * Mathf.Exp(-localT * 9f);
                float sig = Mathf.Sin(2f * Mathf.PI * notes[idx] * t) * 0.65f
                    + Mathf.Sin(2f * Mathf.PI * notes[idx] * 2f * t) * 0.2f;
                samples[i] = Mathf.Clamp(sig * env * 0.52f, -0.9f, 0.9f);
            }
            AudioClip clip = AudioClip.Create("FallingPlatformsRiseChime", len, 1, sr, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
