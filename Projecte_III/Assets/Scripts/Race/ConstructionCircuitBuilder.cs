using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.Visuals;
using UnityEngine;

namespace MotorBrawl.Race
{
    /// <summary>
    /// F-080: Industrial Construction Yard Figure-8 Crossover Race Circuit builder.
    /// Faithfully builds the selectable 2nd Race Mode circuit featuring:
    /// - Solid elevated Figure-8 ribbon deck (dark-teal industrial asphalt + warm concrete/gravel
    ///   construction yard upper-right loop + concrete viaduct retaining edges) with open drop-offs.
    /// - Crisp 4-way central crossover asphalt pad at (0, 0, 6) with painted white directional arrows,
    ///   crosswalk stripes, omitted crossover curbs, and 4 stacked red-and-white corner tire barriers.
    /// - Checkered Start/Finish straight with industrial truss gantry & festive colored pennant bunting.
    /// - Upper-right steel-frame building under construction + twin tall green lattice tower cranes.
    /// - Western industrial straight with wooden water tower, twin flush railroad tracks, twin overhead
    ///   silver-white pipe bridges, shipping containers, wooden crates, and perimeter brick warehouses.
    /// Every prop is visual-only (zero intrusive colliders) and every generated asset is tracked in
    /// ownedAssets so RaceCircuitManager.OnDestroy frees 100% of GPU resources.
    /// </summary>
    public static class ConstructionCircuitBuilder
    {
        public static void Build(
            Transform circuitRoot,
            RaceTrackSample[] samples,
            List<Object> ownedAssets,
            Dictionary<string, Material> cachedMats)
        {
            // 1. Multi-submesh solid drivable Figure-8 deck (tagged "Road" for WheelCollider grip!)
            GameObject deck = new GameObject("RaceCircuitDeck");
            deck.transform.SetParent(circuitRoot, false);
            deck.tag = "Road";

            // F-160: Separate visual mesh (carved cleanly around the 4-way crossover so Pass 1 & Pass 2 never
            // overlap coplanarly or Z-fight with ConstructionCrossoverPad!) from the continuous flat physics collider mesh.
            Mesh visualDeckMesh = BuildConstructionRibbonMesh(
                samples,
                RaceCircuitEngine.TrackHalfWidth,
                RaceCircuitEngine.TrackDeckThickness,
                carveCrossoverForVisuals: true);
            Mesh colliderMesh = BuildConstructionRibbonMesh(
                samples,
                RaceCircuitEngine.TrackHalfWidth,
                RaceCircuitEngine.TrackDeckThickness,
                carveCrossoverForVisuals: false);
            ownedAssets.Add(visualDeckMesh);
            ownedAssets.Add(colliderMesh);
            deck.AddComponent<MeshFilter>().sharedMesh = visualDeckMesh;

            Texture2D asphaltTex = BuildIndustrialAsphaltTexture(512);
            Texture2D gravelTex = BuildConstructionGravelTexture(512);
            ownedAssets.Add(asphaltTex);
            ownedAssets.Add(gravelTex);

            Material asphaltMat = CreateTexturedMat(asphaltTex, ownedAssets, smoothness: 0.14f);
            Material gravelMat = CreateTexturedMat(gravelTex, ownedAssets, smoothness: 0.08f);
            Material concreteSideMat = GetMat(cachedMats, ownedAssets, "ConstructionConcreteSide", new Color(0.50f, 0.52f, 0.54f, 1f), 0.14f);

            MeshRenderer deckRenderer = deck.AddComponent<MeshRenderer>();
            deckRenderer.sharedMaterials = new[] { asphaltMat, gravelMat, concreteSideMat };

            MeshCollider deckCol = deck.AddComponent<MeshCollider>();
            deckCol.sharedMesh = colliderMesh;
            deckCol.convex = false;

            // 2. Seamless 3D Red-and-White Racing Curbs (omitted across the 4-way crossover!)
            BuildCurbsWithCrossoverGap(circuitRoot, samples, ownedAssets, cachedMats);

            // 3. Central 4-Way Crossover Asphalt Pad with painted white arrows + crosswalks + 4 corner tire barriers!
            BuildCentralCrossoverPadAndTires(circuitRoot, ownedAssets, cachedMats);

            // 4. Checkered Start/Finish Strip, Industrial Truss Gantry, 2x2 F1 Grid & Festive Pennant Bunting
            BuildStartFinishAndBunting(circuitRoot, ownedAssets, cachedMats);

            // 5. Industrial Chasm Floor & Concrete Viaduct Piers
            BuildChasmAndViaductPiers(circuitRoot, samples, ownedAssets, cachedMats);

            // 6. Upper-Right Construction Building Under Construction + Twin Green Lattice Tower Cranes
            BuildConstructionSiteInfield(circuitRoot, ownedAssets, cachedMats);
            BuildTowerCrane(circuitRoot, "ConstructionCrane_0", new Vector3(76f, -1.5f, 48f), 27.5f, -132f, ownedAssets, cachedMats);
            BuildTowerCrane(circuitRoot, "ConstructionCrane_1", new Vector3(4f, -1.5f, 67f), 31.5f, 146f, ownedAssets, cachedMats);

            // 7. Western Industrial Landmarks: Wooden Water Tower, Twin Railroad Tracks, Twin Overhead Pipe Bridges
            // F-160: Seat visual-only railroad tracks cleanly at y = 0.085f so ties never Z-fight with asphalt from aerial Race cameras.
            BuildWoodenWaterTower(circuitRoot, new Vector3(-37f, -1.5f, -18f), ownedAssets, cachedMats);
            BuildRailroadTrack(circuitRoot, "ConstructionRailTrack_0", new Vector3(-63.5f, 0.085f, 11.0f), 38f, -4f, ownedAssets, cachedMats);
            BuildRailroadTrack(circuitRoot, "ConstructionRailTrack_1", new Vector3(-63.5f, 0.085f, -12.0f), 38f, 3f, ownedAssets, cachedMats);
            BuildOverheadPipeBridge(circuitRoot, "ConstructionPipeBridge_0", new Vector3(-64.2f, 0f, 24.0f), 25.5f, ownedAssets, cachedMats);
            BuildOverheadPipeBridge(circuitRoot, "ConstructionPipeBridge_1", new Vector3(-64.5f, 0f, -22.0f), 25.5f, ownedAssets, cachedMats);

            // 8. Industrial Yard Freight Containers, Wooden Crates, Apex Tire Barriers & Perimeter Brick Warehouses
            BuildIndustrialPropsAndPerimeter(circuitRoot, ownedAssets, cachedMats);
        }

        private static Mesh BuildConstructionRibbonMesh(
            RaceTrackSample[] samples,
            float halfWidth,
            float thickness,
            bool carveCrossoverForVisuals)
        {
            int n = samples.Length;
            int ringCount = n + 1;
            float totalLen = RaceCircuitEngine.GetTotalTrackLength(RaceMapType.ConstructionYard);
            const float crossoverCarveHalfExtent = 9.0f;

            int topVertCount = ringCount * 2;
            int sideVertCount = ringCount * 4;
            int botVertCount = ringCount * 2;
            int totalVerts = topVertCount + sideVertCount + botVertCount;

            Vector3[] verts = new Vector3[totalVerts];
            Vector2[] uvs = new Vector2[totalVerts];

            int topStart = 0;
            int leftWallStart = topVertCount;
            int rightWallStart = leftWallStart + ringCount * 2;
            int botStart = topVertCount + sideVertCount;

            for (int i = 0; i < ringCount; i++)
            {
                RaceTrackSample s = samples[i % n];
                float dist = (i == n) ? totalLen : s.DistanceFromStart;
                float vCoord = dist / 10.5f;

                // F-160: Recess any visual-only boundary vertices inside the 4-way crossover square cleanly below
                // ConstructionCrossoverPad (y = +0.045f) so approach aprons tuck seamlessly underneath with ZERO Z-fighting.
                float topYOffset = (carveCrossoverForVisuals && RaceCircuitEngine.IsInsideConstructionCrossover(s.Position, crossoverCarveHalfExtent))
                    ? -0.18f
                    : 0f;

                Vector3 leftTop = s.Position - s.Right * halfWidth + Vector3.up * topYOffset;
                Vector3 rightTop = s.Position + s.Right * halfWidth + Vector3.up * topYOffset;
                Vector3 leftBot = s.Position - s.Right * halfWidth + Vector3.down * thickness;
                Vector3 rightBot = s.Position + s.Right * halfWidth + Vector3.down * thickness;

                verts[topStart + i * 2] = leftTop;
                verts[topStart + i * 2 + 1] = rightTop;
                uvs[topStart + i * 2] = new Vector2(0f, vCoord);
                uvs[topStart + i * 2 + 1] = new Vector2(1f, vCoord);

                verts[leftWallStart + i * 2] = leftTop;
                verts[leftWallStart + i * 2 + 1] = leftBot;
                uvs[leftWallStart + i * 2] = new Vector2(vCoord, 1f);
                uvs[leftWallStart + i * 2 + 1] = new Vector2(vCoord, 0f);

                verts[rightWallStart + i * 2] = rightTop;
                verts[rightWallStart + i * 2 + 1] = rightBot;
                uvs[rightWallStart + i * 2] = new Vector2(vCoord, 1f);
                uvs[rightWallStart + i * 2 + 1] = new Vector2(vCoord, 0f);

                verts[botStart + i * 2] = leftBot;
                verts[botStart + i * 2 + 1] = rightBot;
                uvs[botStart + i * 2] = new Vector2(0f, vCoord);
                uvs[botStart + i * 2 + 1] = new Vector2(1f, vCoord);
            }

            var asphaltTris = new List<int>(n * 6);
            var gravelTris = new List<int>(n * 3);
            var sideTris = new List<int>(n * 18);

            for (int i = 0; i < n; i++)
            {
                RaceTrackSample a = samples[i];
                RaceTrackSample b = samples[(i + 1) % n];
                bool bothInsideCross = carveCrossoverForVisuals
                    && RaceCircuitEngine.IsInsideConstructionCrossover(a.Position, crossoverCarveHalfExtent)
                    && RaceCircuitEngine.IsInsideConstructionCrossover(b.Position, crossoverCarveHalfExtent);

                if (!bothInsideCross)
                {
                    int t0 = topStart + i * 2;
                    int t1 = t0 + 1;
                    int t2 = topStart + (i + 1) * 2;
                    int t3 = t2 + 1;

                    List<int> topTarget = RaceCircuitEngine.IsConstructionGravelSample(i) ? gravelTris : asphaltTris;
                    topTarget.Add(t0); topTarget.Add(t2); topTarget.Add(t1);
                    topTarget.Add(t1); topTarget.Add(t2); topTarget.Add(t3);
                }

                Vector3 leftMid = ((a.Position - a.Right * halfWidth) + (b.Position - b.Right * halfWidth)) * 0.5f;
                if (!carveCrossoverForVisuals || !RaceCircuitEngine.IsInsideConstructionCrossover(leftMid, crossoverCarveHalfExtent))
                {
                    int l0 = leftWallStart + i * 2;
                    int l1 = l0 + 1;
                    int l2 = leftWallStart + (i + 1) * 2;
                    int l3 = l2 + 1;
                    sideTris.Add(l0); sideTris.Add(l1); sideTris.Add(l2);
                    sideTris.Add(l2); sideTris.Add(l1); sideTris.Add(l3);
                }

                Vector3 rightMid = ((a.Position + a.Right * halfWidth) + (b.Position + b.Right * halfWidth)) * 0.5f;
                if (!carveCrossoverForVisuals || !RaceCircuitEngine.IsInsideConstructionCrossover(rightMid, crossoverCarveHalfExtent))
                {
                    int r0 = rightWallStart + i * 2;
                    int r1 = r0 + 1;
                    int r2 = rightWallStart + (i + 1) * 2;
                    int r3 = r2 + 1;
                    sideTris.Add(r0); sideTris.Add(r2); sideTris.Add(r1);
                    sideTris.Add(r1); sideTris.Add(r2); sideTris.Add(r3);
                }

                if (!bothInsideCross)
                {
                    int b0 = botStart + i * 2;
                    int b1 = b0 + 1;
                    int b2 = botStart + (i + 1) * 2;
                    int b3 = b2 + 1;
                    sideTris.Add(b0); sideTris.Add(b1); sideTris.Add(b2);
                    sideTris.Add(b1); sideTris.Add(b3); sideTris.Add(b2);
                }
            }

            Mesh mesh = new Mesh { name = carveCrossoverForVisuals ? "ConstructionCircuitRibbonMesh" : "ConstructionCircuitColliderMesh" };
            mesh.subMeshCount = 3;
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.SetTriangles(asphaltTris, 0);
            mesh.SetTriangles(gravelTris, 1);
            mesh.SetTriangles(sideTris, 2);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void BuildCurbsWithCrossoverGap(
            Transform parent,
            RaceTrackSample[] samples,
            List<Object> ownedAssets,
            Dictionary<string, Material> cachedMats)
        {
            Material curbRed = GetMat(cachedMats, ownedAssets, "ConstructionCurbRed", new Color(0.92f, 0.22f, 0.20f, 1f), 0.25f);
            Material curbWhite = GetMat(cachedMats, ownedAssets, "ConstructionCurbWhite", new Color(0.97f, 0.96f, 0.92f, 1f), 0.25f);

            int n = samples.Length;
            float halfWidth = RaceCircuitEngine.TrackHalfWidth;
            float innerOff = halfWidth - 0.82f;
            float outerOff = halfWidth - 0.02f;
            float topY = 0.14f;
            float baseY = 0.02f;

            var verts = new List<Vector3>(n * 16);
            var uvs = new List<Vector2>(n * 16);
            var redTris = new List<int>(n * 18);
            var whiteTris = new List<int>(n * 18);

            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < n; i++)
                {
                    RaceTrackSample a = samples[i];
                    RaceTrackSample b = samples[(i + 1) % n];

                    Vector3 aOut = a.Position + a.Right * (side * outerOff);
                    Vector3 bOut = b.Position + b.Right * (side * outerOff);
                    Vector3 mid = (aOut + bOut) * 0.5f;

                    // Omit curbs through the 4-way crossover square so cars cross unimpeded & curbs meet the corner tire barriers cleanly!
                    if (RaceCircuitEngine.IsInsideConstructionCrossover(mid, 9.6f)
                        || RaceCircuitEngine.IsInsideConstructionCrossover(aOut, 9.0f)
                        || RaceCircuitEngine.IsInsideConstructionCrossover(bOut, 9.0f))
                        continue;

                    Vector3 aIn = a.Position + a.Right * (side * innerOff);
                    Vector3 bIn = b.Position + b.Right * (side * innerOff);

                    List<int> targetTris = (((i / 2) % 2) == 0) ? redTris : whiteTris;
                    int vBase = verts.Count;

                    verts.Add(aIn + Vector3.up * baseY);
                    verts.Add(aIn + Vector3.up * topY);
                    verts.Add(aOut + Vector3.up * topY);
                    verts.Add(aOut + Vector3.up * baseY);
                    verts.Add(bIn + Vector3.up * baseY);
                    verts.Add(bIn + Vector3.up * topY);
                    verts.Add(bOut + Vector3.up * topY);
                    verts.Add(bOut + Vector3.up * baseY);
                    for (int u = 0; u < 8; u++) uvs.Add(Vector2.zero);

                    if (side > 0)
                    {
                        targetTris.Add(vBase + 0); targetTris.Add(vBase + 4); targetTris.Add(vBase + 1);
                        targetTris.Add(vBase + 1); targetTris.Add(vBase + 4); targetTris.Add(vBase + 5);
                        targetTris.Add(vBase + 1); targetTris.Add(vBase + 5); targetTris.Add(vBase + 2);
                        targetTris.Add(vBase + 2); targetTris.Add(vBase + 5); targetTris.Add(vBase + 6);
                        targetTris.Add(vBase + 2); targetTris.Add(vBase + 6); targetTris.Add(vBase + 3);
                        targetTris.Add(vBase + 3); targetTris.Add(vBase + 6); targetTris.Add(vBase + 7);
                    }
                    else
                    {
                        targetTris.Add(vBase + 0); targetTris.Add(vBase + 1); targetTris.Add(vBase + 4);
                        targetTris.Add(vBase + 1); targetTris.Add(vBase + 5); targetTris.Add(vBase + 4);
                        targetTris.Add(vBase + 1); targetTris.Add(vBase + 2); targetTris.Add(vBase + 5);
                        targetTris.Add(vBase + 2); targetTris.Add(vBase + 6); targetTris.Add(vBase + 5);
                        targetTris.Add(vBase + 2); targetTris.Add(vBase + 3); targetTris.Add(vBase + 6);
                        targetTris.Add(vBase + 3); targetTris.Add(vBase + 7); targetTris.Add(vBase + 6);
                    }
                }
            }

            Mesh mesh = new Mesh { name = "ConstructionCircuitCurbsMesh" };
            mesh.subMeshCount = 2;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(redTris, 0);
            mesh.SetTriangles(whiteTris, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            ownedAssets.Add(mesh);

            GameObject curbObj = new GameObject("RaceCircuitCurbs");
            curbObj.transform.SetParent(parent, false);
            curbObj.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = curbObj.AddComponent<MeshRenderer>();
            mr.sharedMaterials = new[] { curbRed, curbWhite };
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static void BuildCentralCrossoverPadAndTires(
            Transform parent,
            List<Object> ownedAssets,
            Dictionary<string, Material> cachedMats)
        {
            Vector3 c = RaceCircuitEngine.ConstructionCrossoverCenter;

            // F-160: Crisp flat 4-way crossover asphalt deck (y = 0.045f, 18.4m x 18.4m) with carved visual ribbon
            // underneath + solid concrete viaduct underside block -> mathematically ZERO Z-fighting or flicker!
            Texture2D crossTex = BuildCrossoverIntersectionTexture(512);
            ownedAssets.Add(crossTex);
            Material crossMat = CreateTexturedMat(crossTex, ownedAssets, smoothness: 0.14f);
            Material concreteSideMat = GetMat(cachedMats, ownedAssets, "ConstructionConcreteSide", new Color(0.50f, 0.52f, 0.54f, 1f), 0.14f);

            GameObject pad = new GameObject("ConstructionCrossoverPad");
            pad.transform.SetParent(parent, false);
            pad.transform.position = new Vector3(c.x, 0.045f, c.z);

            float padSize = (RaceCircuitEngine.ConstructionCrossoverHalfExtent + 0.4f) * 2f;
            Mesh padMesh = BuildFlatTopQuadMesh(padSize, padSize, "ConstructionCrossoverPadMesh");
            ownedAssets.Add(padMesh);
            pad.AddComponent<MeshFilter>().sharedMesh = padMesh;
            MeshRenderer mr = pad.AddComponent<MeshRenderer>();
            mr.sharedMaterial = crossMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Solid recessed concrete viaduct underside block cleanly beneath the pad (top at y = -0.055f, zero coplanar overlap!)
            CreateBox(pad.transform, "CrossoverViaductBlock", new Vector3(0f, -1.35f, 0f), new Vector3(padSize - 0.12f, 2.50f, padSize - 0.12f), concreteSideMat, false);

            // 4 Iconic Stacked Red-and-White Tire Barrier Clusters seated firmly on concrete corner plinths
            // guarding the 4 outside corners of the 4-way intersection (ZERO floating tires)!
            Material tireRed = GetMat(cachedMats, ownedAssets, "TireBarrierRed", new Color(0.92f, 0.20f, 0.18f, 1f), 0.25f);
            Material tireWhite = GetMat(cachedMats, ownedAssets, "TireBarrierWhite", new Color(0.96f, 0.96f, 0.94f, 1f), 0.25f);
            Material tireDark = GetMat(cachedMats, ownedAssets, "TireBarrierInner", new Color(0.16f, 0.18f, 0.22f, 1f), 0.20f);
            Material plinthMat = GetMat(cachedMats, ownedAssets, "CrossoverCornerPlinth", new Color(0.56f, 0.58f, 0.60f, 1f), 0.15f);
            Material plinthTopMat = GetMat(cachedMats, ownedAssets, "CrossoverCornerTop", new Color(0.68f, 0.68f, 0.66f, 1f), 0.14f);

            float cornerDist = RaceCircuitEngine.TrackHalfWidth + 1.55f;
            Vector2[] cornerSigns =
            {
                new Vector2(-1f, -1f),
                new Vector2( 1f, -1f),
                new Vector2( 1f,  1f),
                new Vector2(-1f,  1f),
            };

            for (int k = 0; k < cornerSigns.Length; k++)
            {
                Vector2 sg = cornerSigns[k];
                Vector3 cornerBase = new Vector3(c.x + sg.x * cornerDist, 0f, c.z + sg.y * cornerDist);
                GameObject cluster = new GameObject($"ConstructionCrossoverTires_{k}");
                cluster.transform.SetParent(parent, false);
                cluster.transform.position = cornerBase;

                // Solid concrete corner abutment anchoring all 5 tire stacks down into the chasm (visual-only)
                Vector3 padOffset = new Vector3(sg.x * 1.05f, 0f, sg.y * 1.05f);
                CreateBox(cluster.transform, "CornerPlinthPier", padOffset + new Vector3(0f, -7.2f, 0f), new Vector3(4.3f, 13.6f, 4.3f), plinthMat, false);
                CreateBox(cluster.transform, "CornerPlinthTop", padOffset + new Vector3(0f, -0.22f, 0f), new Vector3(4.6f, 0.44f, 4.6f), plinthTopMat);

                // Curved L-arc of 5 double-stacked tires seated flush on the corner plinth
                Vector3[] offsets =
                {
                    new Vector3(0f, 0f, 0f),
                    new Vector3(sg.x * 1.32f, 0f, 0f),
                    new Vector3(0f, 0f, sg.y * 1.32f),
                    new Vector3(sg.x * 2.55f, 0f, -sg.y * 0.12f),
                    new Vector3(-sg.x * 0.12f, 0f, sg.y * 2.55f),
                };

                for (int t = 0; t < offsets.Length; t++)
                {
                    Material m = (t % 2 == 0) ? tireRed : tireWhite;
                    CreateTireStack(cluster.transform, $"TireStack_{t}", offsets[t], 2, m, tireDark);
                }
            }
        }

        private static void BuildStartFinishAndBunting(
            Transform parent,
            List<Object> ownedAssets,
            Dictionary<string, Material> cachedMats)
        {
            RaceCheckpoint startCp = RaceCircuitEngine.GetCheckpoints(RaceMapType.ConstructionYard)[0];
            Quaternion startRot = Quaternion.LookRotation(startCp.Forward, Vector3.up);

            GameObject gantry = new GameObject("RaceStartFinishGantry");
            gantry.transform.SetParent(parent, false);
            gantry.transform.position = startCp.Position;
            gantry.transform.rotation = startRot;

            // 1. Checkered Start/Finish Strip
            Texture2D stripCheckerTex = BuildCheckerboardTexture(512, 96, 16, 3);
            ownedAssets.Add(stripCheckerTex);
            Material stripCheckerMat = CreateTexturedMat(stripCheckerTex, ownedAssets, smoothness: 0.16f);

            GameObject strip = new GameObject("StartFinishLineStrip");
            strip.transform.SetParent(gantry.transform, false);
            strip.transform.localPosition = new Vector3(0f, 0.085f, 0f);
            Mesh stripMesh = BuildFlatTopQuadMesh(RaceCircuitEngine.TrackHalfWidth * 1.82f, 2.6f, "ConstructionStartStripMesh");
            ownedAssets.Add(stripMesh);
            strip.AddComponent<MeshFilter>().sharedMesh = stripMesh;
            MeshRenderer stripMr = strip.AddComponent<MeshRenderer>();
            stripMr.sharedMaterial = stripCheckerMat;
            stripMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // 2. Industrial Steel Truss Start/Finish Gantry with Yellow Safety Stripes + Checkered Banner
            Material darkSteel = GetMat(cachedMats, ownedAssets, "IndDarkSteel", new Color(0.22f, 0.26f, 0.30f, 1f), 0.35f);
            Material safetyYellow = GetMat(cachedMats, ownedAssets, "IndSafetyYellow", new Color(0.98f, 0.78f, 0.14f, 1f), 0.35f);
            Material hazardRed = GetMat(cachedMats, ownedAssets, "IndHazardRed", new Color(0.90f, 0.22f, 0.20f, 1f), 0.30f);

            Texture2D bannerCheckerTex = BuildCheckerboardTexture(512, 64, 16, 2);
            ownedAssets.Add(bannerCheckerTex);
            Material bannerCheckerMat = CreateTexturedMat(bannerCheckerTex, ownedAssets, smoothness: 0.18f);

            float pillarX = RaceCircuitEngine.TrackHalfWidth + 1.45f;
            float beamWidth = pillarX * 2f + 1.4f;
            for (int side = -1; side <= 1; side += 2)
            {
                CreateBox(gantry.transform, $"GantryTruss_{(side < 0 ? "L" : "R")}",
                    new Vector3(side * pillarX, 4.1f, 0f), new Vector3(1.15f, 8.6f, 1.15f), darkSteel);
                CreateBox(gantry.transform, $"GantryFoot_{(side < 0 ? "L" : "R")}",
                    new Vector3(side * pillarX, 0.45f, 0f), new Vector3(1.65f, 1.7f, 1.65f), safetyYellow);
                CreateBox(gantry.transform, $"GantryBeacon_{(side < 0 ? "L" : "R")}",
                    new Vector3(side * pillarX, 8.85f, 0f), new Vector3(1.1f, 0.65f, 1.1f), hazardRed);
            }

            CreateBox(gantry.transform, "GantryOverheadBanner",
                new Vector3(0f, 7.8f, 0f), new Vector3(beamWidth, 1.75f, 0.85f), darkSteel);
            CreateBox(gantry.transform, "GantryTopStripe",
                new Vector3(0f, 8.82f, 0f), new Vector3(beamWidth + 0.3f, 0.35f, 1.0f), safetyYellow);
            CreateBox(gantry.transform, "GantryBotStripe",
                new Vector3(0f, 6.82f, 0f), new Vector3(beamWidth + 0.2f, 0.25f, 0.94f), hazardRed);

            CreateSignPanel(gantry.transform, "GantrySignFront", new Vector3(0f, 7.8f, -0.45f), Quaternion.identity, new Vector3(beamWidth - 0.9f, 1.42f, 1f), bannerCheckerMat);
            CreateSignPanel(gantry.transform, "GantrySignBack", new Vector3(0f, 7.8f, 0.45f), Quaternion.Euler(0f, 180f, 0f), new Vector3(beamWidth - 0.9f, 1.42f, 1f), bannerCheckerMat);

            // 3. 4 Painted White F1 Starting Grid Boxes
            Material gridWhite = GetMat(cachedMats, ownedAssets, "GridPaintWhite", new Color(0.98f, 0.97f, 0.93f, 1f), 0.15f, unlit: true);
            for (int slot = 0; slot < 4; slot++)
            {
                RaceCircuitEngine.ComputeStartingGridPose(slot, RaceMapType.ConstructionYard, out Vector3 posePos, out Quaternion poseRot);
                GameObject boxRoot = new GameObject($"StartingGridBox_{slot}");
                boxRoot.transform.SetParent(parent, false);
                boxRoot.transform.position = new Vector3(posePos.x, 0.085f, posePos.z);
                boxRoot.transform.rotation = poseRot;

                CreateBox(boxRoot.transform, "GridFront", new Vector3(0f, 0f, 2.2f), new Vector3(3.0f, 0.045f, 0.28f), gridWhite, false);
                CreateBox(boxRoot.transform, "GridLeft", new Vector3(-1.45f, 0f, 1.1f), new Vector3(0.24f, 0.045f, 2.2f), gridWhite, false);
                CreateBox(boxRoot.transform, "GridRight", new Vector3(1.45f, 0f, 1.1f), new Vector3(0.24f, 0.045f, 2.2f), gridWhite, false);
            }

            // 4. Festive Multi-Color Pennant Bunting along the inner concrete barrier wall north of the Start/Finish straight!
            BuildStartStraightBunting(parent, ownedAssets, cachedMats);
        }

        private static void BuildStartStraightBunting(
            Transform parent,
            List<Object> ownedAssets,
            Dictionary<string, Material> cachedMats)
        {
            GameObject bunting = new GameObject("ConstructionBunting");
            bunting.transform.SetParent(parent, false);

            Material wallMat = GetMat(cachedMats, ownedAssets, "BuntingConcreteWall", new Color(0.76f, 0.74f, 0.68f, 1f), 0.15f);
            Material poleMat = GetMat(cachedMats, ownedAssets, "BuntingPole", new Color(0.28f, 0.30f, 0.34f, 1f), 0.30f);
            Material ropeMat = GetMat(cachedMats, ownedAssets, "BuntingRope", new Color(0.14f, 0.15f, 0.18f, 1f), 0.20f);

            Color[] flagColors =
            {
                new Color(0.96f, 0.24f, 0.22f, 1f), // Crimson Red
                new Color(0.99f, 0.80f, 0.16f, 1f), // Sun Gold
                new Color(0.16f, 0.62f, 0.96f, 1f), // Arcade Blue
                new Color(0.24f, 0.82f, 0.38f, 1f), // Bright Emerald
                new Color(0.98f, 0.48f, 0.14f, 1f), // Hot Orange
            };
            Material[] flagMats = new Material[flagColors.Length];
            for (int c = 0; c < flagColors.Length; c++)
                flagMats[c] = GetMat(cachedMats, ownedAssets, $"BuntingFlag_{c}", flagColors[c], 0.25f);

            // Low concrete jersey barrier safely recessed behind the inner edge of the bottom straight (z = -43.5f -> 10.5m from centerline!)
            float wallZ = -43.5f;
            CreateBox(bunting.transform, "InnerBarrierWall", new Vector3(2f, 0.65f, wallZ), new Vector3(48f, 1.3f, 0.9f), wallMat);

            // Bunting poles every 12m + festooned rope + colorful pennant flags!
            for (int p = 0; p < 5; p++)
            {
                float px = -22f + p * 12f;
                CreateCylinder(bunting.transform, $"BuntingPole_{p}", new Vector3(px, 2.6f, wallZ), new Vector3(0.22f, 2.6f, 0.22f), poleMat);
            }
            CreateBox(bunting.transform, "BuntingLine", new Vector3(2f, 4.75f, wallZ), new Vector3(48f, 0.09f, 0.09f), ropeMat, false);

            int flagCount = 26;
            for (int f = 0; f < flagCount; f++)
            {
                float fx = -21.2f + (f / (float)(flagCount - 1)) * 46.4f;
                float sag = Mathf.Sin((f % 6) / 6f * Mathf.PI) * 0.28f;
                GameObject flag = GameObject.CreatePrimitive(PrimitiveType.Cube);
                flag.name = $"Pennant_{f}";
                Object.Destroy(flag.GetComponent<Collider>());
                flag.transform.SetParent(bunting.transform, false);
                flag.transform.localPosition = new Vector3(fx, 4.18f - sag, wallZ);
                flag.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                flag.transform.localScale = new Vector3(0.85f, 0.85f, 0.10f);
                MeshRenderer fmr = flag.GetComponent<MeshRenderer>();
                fmr.sharedMaterial = flagMats[f % flagMats.Length];
                fmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private static void BuildChasmAndViaductPiers(
            Transform parent,
            RaceTrackSample[] samples,
            List<Object> ownedAssets,
            Dictionary<string, Material> cachedMats)
        {
            // Deep textured industrial concrete yard floor far below the elevated circuit so open drop-off KOs work cleanly!
            Texture2D yardFloorTex = BuildIndustrialYardFloorTexture(512);
            ownedAssets.Add(yardFloorTex);
            Material chasmMat = CreateTexturedMat(yardFloorTex, ownedAssets, smoothness: 0.10f);
            // F-160: Broad calm 8x8 industrial concrete bays (instead of 28x28 high-frequency micro-grid!) to eliminate moire shimmer.
            if (chasmMat.HasProperty("_BaseMap")) chasmMat.SetTextureScale("_BaseMap", new Vector2(8f, 8f));
            if (chasmMat.HasProperty("_MainTex")) chasmMat.SetTextureScale("_MainTex", new Vector2(8f, 8f));
            Material pierMat = GetMat(cachedMats, ownedAssets, "ConstructionViaductPier", new Color(0.46f, 0.48f, 0.50f, 1f), 0.16f);

            GameObject floor = new GameObject("ConstructionIndustrialChasm");
            floor.transform.SetParent(parent, false);
            floor.transform.localPosition = new Vector3(0f, -13.5f, 0f);
            Mesh floorMesh = BuildFlatTopQuadMesh(950f, 950f, "ConstructionChasmQuadMesh");
            ownedAssets.Add(floorMesh);
            floor.AddComponent<MeshFilter>().sharedMesh = floorMesh;
            MeshRenderer fmr = floor.AddComponent<MeshRenderer>();
            fmr.sharedMaterial = chasmMat;
            fmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Concrete viaduct support piers neatly recessed under the 2.6m deck down into the chasm
            for (int i = 0; i < samples.Length; i += 10)
            {
                RaceTrackSample s = samples[i];
                CreateBox(parent, $"ConstructionViaductPier_{i}",
                    new Vector3(s.Position.x, -8.3f, s.Position.z),
                    new Vector3(3.6f, 11.4f, 3.6f), pierMat, false);
            }
        }

        private static void BuildConstructionSiteInfield(
            Transform parent,
            List<Object> ownedAssets,
            Dictionary<string, Material> cachedMats)
        {
            // Upper-Right Construction Yard Building Under Construction at (28, 0, 29) — 22.2m from nearest centerline!
            GameObject site = new GameObject("ConstructionBuilding");
            site.transform.SetParent(parent, false);
            site.transform.position = new Vector3(28f, -1.5f, 29f);

            Material concretePad = GetMat(cachedMats, ownedAssets, "SiteConcretePad", new Color(0.70f, 0.68f, 0.63f, 1f), 0.12f);
            Material concreteWall = GetMat(cachedMats, ownedAssets, "SiteConcreteWall", new Color(0.60f, 0.60f, 0.58f, 1f), 0.14f);
            Material rustySteel = GetMat(cachedMats, ownedAssets, "SiteRustySteel", new Color(0.66f, 0.29f, 0.18f, 1f), 0.30f);
            Material timberWood = GetMat(cachedMats, ownedAssets, "SiteTimberWood", new Color(0.76f, 0.52f, 0.26f, 1f), 0.20f);
            Material darkWood = GetMat(cachedMats, ownedAssets, "SiteDarkWood", new Color(0.52f, 0.34f, 0.18f, 1f), 0.20f);
            Material safetyOrange = GetMat(cachedMats, ownedAssets, "SiteSafetyOrange", new Color(0.96f, 0.44f, 0.12f, 1f), 0.30f);
            Material drumBlue = GetMat(cachedMats, ownedAssets, "SiteDrumBlue", new Color(0.16f, 0.48f, 0.84f, 1f), 0.35f);
            Material tireRed = GetMat(cachedMats, ownedAssets, "TireBarrierRed", new Color(0.92f, 0.20f, 0.18f, 1f), 0.25f);
            Material tireWhite = GetMat(cachedMats, ownedAssets, "TireBarrierWhite", new Color(0.96f, 0.96f, 0.94f, 1f), 0.25f);
            Material tireDark = GetMat(cachedMats, ownedAssets, "TireBarrierInner", new Color(0.16f, 0.18f, 0.22f, 1f), 0.20f);

            // Concrete yard terrace pillar extending smoothly to chasm + top concrete foundation slab
            CreateBox(site.transform, "SiteChasmBase", new Vector3(0f, -6.5f, 0f), new Vector3(24.5f, 12.0f, 21.5f), concreteWall, false);
            CreateBox(site.transform, "SiteFoundationSlab", new Vector3(0f, 0.25f, 0f), new Vector3(25.0f, 1.4f, 22.0f), concretePad);

            // Inner poured concrete elevator core & basement walls
            CreateBox(site.transform, "BuildingSlabL1", new Vector3(-1f, 1.2f, 0f), new Vector3(17.0f, 0.7f, 14.0f), concreteWall);
            CreateBox(site.transform, "BuildingCore", new Vector3(2.5f, 5.2f, 1.5f), new Vector3(5.2f, 7.6f, 4.8f), concreteWall);

            // 3x3 Grid of vertical rusty-steel I-beam columns + 3 levels of horizontal girders!
            float[] colX = { -8.2f, -0.8f, 6.6f };
            float[] colZ = { -5.8f, 0.0f, 5.8f };
            float[] floorY = { 4.8f, 8.6f, 12.2f };

            for (int ix = 0; ix < colX.Length; ix++)
            {
                for (int iz = 0; iz < colZ.Length; iz++)
                {
                    float colH = (ix == 2 && iz == 2) ? 14.2f : ((ix + iz) % 2 == 0 ? 12.6f : 13.4f);
                    CreateBox(site.transform, $"SteelColumn_{ix}_{iz}",
                        new Vector3(colX[ix], 1.1f + colH * 0.5f, colZ[iz]),
                        new Vector3(0.68f, colH, 0.68f), rustySteel);
                }
            }

            // Horizontal steel girders along X and Z on each unfinished floor
            for (int fl = 0; fl < floorY.Length; fl++)
            {
                float fy = floorY[fl];
                for (int iz = 0; iz < colZ.Length; iz++)
                {
                    // Top floor partially built for authentic under-construction silhouette!
                    if (fl == 2 && iz == 0) continue;
                    CreateBox(site.transform, $"SteelBeamX_{fl}_{iz}",
                        new Vector3(-0.8f, fy, colZ[iz]),
                        new Vector3(15.4f, 0.52f, 0.48f), rustySteel);
                }
                for (int ix = 0; ix < colX.Length; ix++)
                {
                    if (fl == 2 && ix == 0) continue;
                    CreateBox(site.transform, $"SteelBeamZ_{fl}_{ix}",
                        new Vector3(colX[ix], fy, 0f),
                        new Vector3(0.48f, 0.52f, 12.2f), rustySteel);
                }
            }

            // Wooden scaffolding plank decks on floors 1 & 2
            CreateBox(site.transform, "ScaffoldDeck_L1", new Vector3(-4.5f, 5.15f, -2.8f), new Vector3(7.6f, 0.25f, 6.0f), timberWood);
            CreateBox(site.transform, "ScaffoldDeck_L2", new Vector3(2.8f, 8.95f, 2.8f), new Vector3(7.8f, 0.25f, 6.0f), timberWood);

            // Stacked lumber beam piles & safety drums on concrete pad
            for (int b = 0; b < 4; b++)
            {
                CreateBox(site.transform, $"TimberPile_{b}",
                    new Vector3(-9.6f, 1.25f + (b / 2) * 0.52f, -8.0f + (b % 2) * 0.72f),
                    new Vector3(4.6f, 0.45f, 0.58f), b % 2 == 0 ? timberWood : darkWood);
            }
            CreateCylinder(site.transform, "SupplyDrum_0", new Vector3(9.6f, 1.65f, -7.8f), new Vector3(1.05f, 0.85f, 1.05f), safetyOrange);
            CreateCylinder(site.transform, "SupplyDrum_1", new Vector3(10.8f, 1.65f, -6.5f), new Vector3(1.05f, 0.85f, 1.05f), drumBlue);

            // Corner red/white tire bumpers along the site's perimeter
            CreateTireStack(site.transform, "SiteTire_0", new Vector3(-10.5f, 0.95f, 8.6f), 2, tireRed, tireDark);
            CreateTireStack(site.transform, "SiteTire_1", new Vector3(-9.1f, 0.95f, 9.2f), 2, tireWhite, tireDark);
            CreateTireStack(site.transform, "SiteTire_2", new Vector3(10.2f, 0.95f, 8.8f), 2, tireRed, tireDark);
        }

        private static void BuildTowerCrane(
            Transform parent,
            string craneName,
            Vector3 basePos,
            float towerHeight,
            float jibYawDeg,
            List<Object> ownedAssets,
            Dictionary<string, Material> cachedMats)
        {
            GameObject crane = new GameObject(craneName);
            crane.transform.SetParent(parent, false);
            crane.transform.position = basePos;

            Material craneGreen = GetMat(cachedMats, ownedAssets, "CraneLatticeGreen", new Color(0.24f, 0.68f, 0.34f, 1f), 0.30f);
            Material craneDarkGreen = GetMat(cachedMats, ownedAssets, "CraneDarkGreen", new Color(0.16f, 0.48f, 0.24f, 1f), 0.30f);
            Material concreteBase = GetMat(cachedMats, ownedAssets, "CraneConcreteBase", new Color(0.56f, 0.58f, 0.59f, 1f), 0.14f);
            Material cabinGlass = GetMat(cachedMats, ownedAssets, "CraneCabinGlass", new Color(0.32f, 0.78f, 0.96f, 1f), 0.65f);
            Material craneYellow = GetMat(cachedMats, ownedAssets, "CraneHookYellow", new Color(0.98f, 0.80f, 0.16f, 1f), 0.35f);
            Material cableDark = GetMat(cachedMats, ownedAssets, "CraneCableDark", new Color(0.16f, 0.18f, 0.22f, 1f), 0.25f);

            // Concrete plinth anchoring crane firmly down to chasm floor
            CreateBox(crane.transform, "CraneChasmPier", new Vector3(0f, -6.5f, 0f), new Vector3(6.8f, 12.0f, 6.8f), concreteBase, false);
            CreateBox(crane.transform, "CranePlinth", new Vector3(0f, 1.0f, 0f), new Vector3(5.6f, 2.0f, 5.6f), concreteBase);

            // 4 corner mast vertical posts + horizontal lattice cross-frames every 3.5m!
            float mastHalf = 1.25f;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    CreateBox(crane.transform, $"MastPost_{sx}_{sz}",
                        new Vector3(sx * mastHalf, 2f + towerHeight * 0.5f, sz * mastHalf),
                        new Vector3(0.38f, towerHeight, 0.38f), craneGreen);
                }
            }

            int bays = Mathf.Max(4, Mathf.FloorToInt(towerHeight / 3.4f));
            float bayH = towerHeight / bays;
            for (int b = 0; b < bays; b++)
            {
                float y = 2f + (b + 0.5f) * bayH;
                CreateBox(crane.transform, $"MastRingX_{b}_A", new Vector3(0f, y, mastHalf), new Vector3(mastHalf * 2.1f, 0.26f, 0.26f), craneDarkGreen, false);
                CreateBox(crane.transform, $"MastRingX_{b}_B", new Vector3(0f, y, -mastHalf), new Vector3(mastHalf * 2.1f, 0.26f, 0.26f), craneDarkGreen, false);
                CreateBox(crane.transform, $"MastRingZ_{b}_A", new Vector3(mastHalf, y, 0f), new Vector3(0.26f, 0.26f, mastHalf * 2.1f), craneDarkGreen, false);
                CreateBox(crane.transform, $"MastRingZ_{b}_B", new Vector3(-mastHalf, y, 0f), new Vector3(0.26f, 0.26f, mastHalf * 2.1f), craneDarkGreen, false);
            }

            // Slewing Head + Operator Cabin + Long Horizontal Lattice Jib overhanging the Construction Yard!
            GameObject head = new GameObject("CraneSlewingHead");
            head.transform.SetParent(crane.transform, false);
            head.transform.localPosition = new Vector3(0f, 2f + towerHeight, 0f);
            head.transform.localRotation = Quaternion.Euler(0f, jibYawDeg, 0f);

            // Operator cabin mounted beside mast top
            CreateBox(head.transform, "OperatorCabin", new Vector3(1.85f, -0.8f, 1.35f), new Vector3(2.1f, 2.4f, 2.3f), craneYellow);
            CreateBox(head.transform, "OperatorWindow", new Vector3(1.85f, -0.55f, 2.52f), new Vector3(1.75f, 1.45f, 0.14f), cabinGlass, false);

            // Apex A-frame peak
            CreateBox(head.transform, "ApexPeak", new Vector3(0f, 2.8f, 0f), new Vector3(1.4f, 5.4f, 1.4f), craneGreen);

            // Forward Jib (+Z, 30m reach!) — twin bottom chords + top spine + cross ties
            float jibLen = 30.0f;
            CreateBox(head.transform, "JibChordL", new Vector3(-0.9f, 0.3f, jibLen * 0.5f), new Vector3(0.32f, 0.34f, jibLen), craneGreen);
            CreateBox(head.transform, "JibChordR", new Vector3(0.9f, 0.3f, jibLen * 0.5f), new Vector3(0.32f, 0.34f, jibLen), craneGreen);
            CreateBox(head.transform, "JibSpineTop", new Vector3(0f, 1.85f, jibLen * 0.48f), new Vector3(0.34f, 0.34f, jibLen * 0.94f), craneDarkGreen);
            for (int r = 1; r <= 7; r++)
            {
                float rz = r * (jibLen / 7.5f);
                CreateBox(head.transform, $"JibRib_{r}", new Vector3(0f, 0.3f, rz), new Vector3(1.9f, 0.24f, 0.24f), craneDarkGreen, false);
                CreateBox(head.transform, $"JibStrut_{r}", new Vector3(0f, 1.1f, rz), new Vector3(0.24f, 1.6f, 0.24f), craneGreen, false);
            }

            // Counter-Jib (-Z, 11m) + heavy concrete counterweight blocks
            CreateBox(head.transform, "CounterJib", new Vector3(0f, 0.35f, -5.5f), new Vector3(1.9f, 0.55f, 11.0f), craneDarkGreen);
            CreateBox(head.transform, "Counterweight", new Vector3(0f, 1.15f, -9.2f), new Vector3(2.9f, 2.2f, 3.4f), concreteBase);

            // Trolley + steel hoist cable + bright yellow hook block dangling high above the construction site!
            float hookZ = 21.0f;
            CreateBox(head.transform, "HoistTrolley", new Vector3(0f, -0.05f, hookZ), new Vector3(1.6f, 0.55f, 1.6f), craneYellow);
            CreateCylinder(head.transform, "HoistCable", new Vector3(0f, -5.0f, hookZ), new Vector3(0.14f, 4.9f, 0.14f), cableDark, false);
            CreateBox(head.transform, "HookBlock", new Vector3(0f, -10.0f, hookZ), new Vector3(1.1f, 1.25f, 0.95f), craneYellow);
        }

        private static void BuildWoodenWaterTower(
            Transform parent,
            Vector3 basePos,
            List<Object> ownedAssets,
            Dictionary<string, Material> cachedMats)
        {
            GameObject tower = new GameObject("ConstructionWaterTower");
            tower.transform.SetParent(parent, false);
            tower.transform.position = basePos;

            Material concretePad = GetMat(cachedMats, ownedAssets, "WaterTowerPad", new Color(0.56f, 0.56f, 0.54f, 1f), 0.14f);
            Material timberLeg = GetMat(cachedMats, ownedAssets, "WaterTowerTimber", new Color(0.48f, 0.31f, 0.18f, 1f), 0.20f);
            Material barrelWood = GetMat(cachedMats, ownedAssets, "WaterTowerBarrel", new Color(0.64f, 0.43f, 0.24f, 1f), 0.22f);
            Material ironHoop = GetMat(cachedMats, ownedAssets, "WaterTowerIron", new Color(0.20f, 0.22f, 0.26f, 1f), 0.40f);
            Material roofMetal = GetMat(cachedMats, ownedAssets, "WaterTowerRoof", new Color(0.42f, 0.48f, 0.52f, 1f), 0.35f);

            // Concrete yard terrace pillar extending smoothly into chasm
            CreateBox(tower.transform, "WTChasmPier", new Vector3(0f, -6.5f, 0f), new Vector3(13.5f, 12.0f, 13.5f), concretePad, false);
            CreateBox(tower.transform, "WTFoundation", new Vector3(0f, 0.35f, 0f), new Vector3(13.8f, 1.2f, 13.8f), concretePad);

            // 4 Sturdy Timber Trestle Legs + horizontal bracing beams
            float legSpread = 3.2f;
            float trestleH = 8.8f;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    CreateBox(tower.transform, $"WTLeg_{sx}_{sz}",
                        new Vector3(sx * legSpread, 0.9f + trestleH * 0.5f, sz * legSpread),
                        new Vector3(0.75f, trestleH, 0.75f), timberLeg);
                }
            }

            for (int tier = 0; tier < 2; tier++)
            {
                float by = 3.4f + tier * 3.6f;
                CreateBox(tower.transform, $"WTBraceX_{tier}_A", new Vector3(0f, by, legSpread), new Vector3(legSpread * 2.1f, 0.42f, 0.42f), timberLeg);
                CreateBox(tower.transform, $"WTBraceX_{tier}_B", new Vector3(0f, by, -legSpread), new Vector3(legSpread * 2.1f, 0.42f, 0.42f), timberLeg);
                CreateBox(tower.transform, $"WTBraceZ_{tier}_A", new Vector3(legSpread, by, 0f), new Vector3(0.42f, 0.42f, legSpread * 2.1f), timberLeg);
                CreateBox(tower.transform, $"WTBraceZ_{tier}_B", new Vector3(-legSpread, by, 0f), new Vector3(0.42f, 0.42f, legSpread * 2.1f), timberLeg);
            }

            // Wooden Deck Platform
            CreateBox(tower.transform, "WTPlatform", new Vector3(0f, 9.8f, 0f), new Vector3(8.8f, 0.65f, 8.8f), timberLeg);

            // Large Cylindrical Slatted Wooden Tank Barrel + 3 Iron Tension Hoops
            CreateCylinder(tower.transform, "WTBarrel", new Vector3(0f, 13.4f, 0f), new Vector3(7.4f, 3.4f, 7.4f), barrelWood);
            for (int h = 0; h < 3; h++)
            {
                float hy = 11.4f + h * 1.95f;
                CreateCylinder(tower.transform, $"WTHoop_{h}", new Vector3(0f, hy, 0f), new Vector3(7.68f, 0.16f, 7.68f), ironHoop, false);
            }

            // Stepped Conical Sheet-Metal Roof Cap + Finial
            CreateCylinder(tower.transform, "WTRoofBase", new Vector3(0f, 17.05f, 0f), new Vector3(8.2f, 0.42f, 8.2f), roofMetal);
            CreateCylinder(tower.transform, "WTRoofMid", new Vector3(0f, 17.85f, 0f), new Vector3(5.6f, 0.48f, 5.6f), roofMetal);
            CreateCylinder(tower.transform, "WTRoofTop", new Vector3(0f, 18.65f, 0f), new Vector3(2.8f, 0.45f, 2.8f), roofMetal);
            CreateCylinder(tower.transform, "WTFinial", new Vector3(0f, 19.5f, 0f), new Vector3(0.45f, 0.75f, 0.45f), ironHoop);
        }

        private static void BuildRailroadTrack(
            Transform parent,
            string trackName,
            Vector3 centerPos,
            float lengthX,
            float yawDeg,
            List<Object> ownedAssets,
            Dictionary<string, Material> cachedMats)
        {
            GameObject track = new GameObject(trackName);
            track.transform.SetParent(parent, false);
            track.transform.position = centerPos;
            track.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            Material sleeperMat = GetMat(cachedMats, ownedAssets, "RailSleeperWood", new Color(0.36f, 0.25f, 0.17f, 1f), 0.15f);
            Material steelRailMat = GetMat(cachedMats, ownedAssets, "RailSteel", new Color(0.76f, 0.80f, 0.84f, 1f), 0.55f);
            Material ballastMat = GetMat(cachedMats, ownedAssets, "RailBallastBed", new Color(0.42f, 0.40f, 0.38f, 1f), 0.12f);
            Material trestleMat = GetMat(cachedMats, ownedAssets, "RailTrestleConcrete", new Color(0.50f, 0.52f, 0.54f, 1f), 0.16f);
            Material postRed = GetMat(cachedMats, ownedAssets, "RailPostRed", new Color(0.92f, 0.22f, 0.20f, 1f), 0.30f);
            Material postWhite = GetMat(cachedMats, ownedAssets, "RailPostWhite", new Color(0.97f, 0.96f, 0.92f, 1f), 0.30f);

            // Solid industrial concrete rail trestle wings supporting the left & right track overhangs (ZERO floating ties!)
            float halfRoad = RaceCircuitEngine.TrackHalfWidth + 0.15f;
            float wingLen = Mathf.Max(2f, lengthX * 0.5f - halfRoad);
            for (int side = -1; side <= 1; side += 2)
            {
                float wingCenterX = side * (halfRoad + wingLen * 0.5f);
                CreateBox(track.transform, $"RailWingBed_{side}", new Vector3(wingCenterX, -0.45f, 0f), new Vector3(wingLen, 0.88f, 4.4f), ballastMat, false);
                CreateBox(track.transform, $"RailWingPier_{side}", new Vector3(wingCenterX, -7.2f, 0f), new Vector3(2.8f, 12.8f, 3.4f), trestleMat, false);
            }

            // Wooden sleepers cleanly above tarmac (visual-only, ZERO colliders -> smooth high-speed driving, zero Z-fighting!)
            int tieCount = Mathf.Max(8, Mathf.FloorToInt(lengthX / 1.35f));
            for (int i = 0; i < tieCount; i++)
            {
                float tx = -lengthX * 0.5f + (i + 0.5f) * (lengthX / tieCount);
                CreateBox(track.transform, $"Tie_{i}", new Vector3(tx, 0.01f, 0f), new Vector3(0.45f, 0.055f, 3.2f), sleeperMat, false);
            }

            // Twin gleaming steel rails running East-West across the tarmac
            CreateBox(track.transform, "SteelRail_N", new Vector3(0f, 0.055f, 1.05f), new Vector3(lengthX, 0.055f, 0.22f), steelRailMat, false);
            CreateBox(track.transform, "SteelRail_S", new Vector3(0f, 0.055f, -1.05f), new Vector3(lengthX, 0.055f, 0.22f), steelRailMat, false);

            // Railroad Crossing Warning Crossbuck Posts safely outside both outer curbs (x = +/-10.2m!)
            for (int side = -1; side <= 1; side += 2)
            {
                float px = side * (RaceCircuitEngine.TrackHalfWidth + 2.8f);
                CreateCylinder(track.transform, $"CrossbuckPole_{side}", new Vector3(px, 2.2f, -2.5f), new Vector3(0.24f, 2.2f, 0.24f), postWhite);
                GameObject x1 = CreateBox(track.transform, $"CrossbuckA_{side}", new Vector3(px, 3.85f, -2.5f), new Vector3(1.8f, 0.32f, 0.14f), postRed, false);
                x1.transform.localRotation = Quaternion.Euler(0f, 0f, 35f);
                GameObject x2 = CreateBox(track.transform, $"CrossbuckB_{side}", new Vector3(px, 3.85f, -2.5f), new Vector3(1.8f, 0.32f, 0.14f), postWhite, false);
                x2.transform.localRotation = Quaternion.Euler(0f, 0f, -35f);
            }
        }

        private static void BuildOverheadPipeBridge(
            Transform parent,
            string bridgeName,
            Vector3 centerPos,
            float spanX,
            List<Object> ownedAssets,
            Dictionary<string, Material> cachedMats)
        {
            GameObject bridge = new GameObject(bridgeName);
            bridge.transform.SetParent(parent, false);
            bridge.transform.position = centerPos;

            Material pipeSilver = GetMat(cachedMats, ownedAssets, "PipeBridgeSilver", new Color(0.86f, 0.89f, 0.92f, 1f), 0.55f);
            Material flangeDark = GetMat(cachedMats, ownedAssets, "PipeBridgeFlange", new Color(0.26f, 0.30f, 0.34f, 1f), 0.40f);
            Material towerSteel = GetMat(cachedMats, ownedAssets, "PipeBridgeSteel", new Color(0.38f, 0.42f, 0.46f, 1f), 0.32f);
            Material valveRed = GetMat(cachedMats, ownedAssets, "PipeValveRed", new Color(0.92f, 0.24f, 0.20f, 1f), 0.35f);

            float towerX = spanX * 0.5f;
            float pipeY = 7.4f; // Huge 7.4m headroom over the western straight!

            // Twin outside truss support towers (grounded down into the chasm, safely > 12m from road center!)
            for (int side = -1; side <= 1; side += 2)
            {
                float sx = side * towerX;
                CreateBox(bridge.transform, $"PipeTowerBase_{side}", new Vector3(sx, -5.5f, 0f), new Vector3(2.4f, 14.0f, 3.8f), towerSteel, false);
                CreateBox(bridge.transform, $"PipeTowerPostA_{side}", new Vector3(sx, pipeY * 0.5f, -1.2f), new Vector3(0.7f, pipeY + 1.4f, 0.7f), towerSteel);
                CreateBox(bridge.transform, $"PipeTowerPostB_{side}", new Vector3(sx, pipeY * 0.5f, 1.2f), new Vector3(0.7f, pipeY + 1.4f, 0.7f), towerSteel);
                CreateBox(bridge.transform, $"PipeTowerCap_{side}", new Vector3(sx, pipeY - 0.8f, 0f), new Vector3(1.5f, 0.7f, 3.4f), flangeDark);
            }

            // Twin thick gleaming silver-white horizontal overhead pipes arching cleanly over the road!
            for (int p = -1; p <= 1; p += 2)
            {
                GameObject pipe = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pipe.name = $"OverheadPipe_{(p < 0 ? "S" : "N")}";
                Object.Destroy(pipe.GetComponent<Collider>());
                pipe.transform.SetParent(bridge.transform, false);
                pipe.transform.localPosition = new Vector3(0f, pipeY + 0.25f, p * 0.92f);
                pipe.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                pipe.transform.localScale = new Vector3(1.35f, spanX * 0.56f, 1.35f);
                pipe.GetComponent<MeshRenderer>().sharedMaterial = pipeSilver;

                // Dark bolted pipe flange rings along the span
                for (int f = -2; f <= 2; f++)
                {
                    GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    ring.name = $"PipeFlange_{p}_{f}";
                    Object.Destroy(ring.GetComponent<Collider>());
                    ring.transform.SetParent(bridge.transform, false);
                    ring.transform.localPosition = new Vector3(f * 4.5f, pipeY + 0.25f, p * 0.92f);
                    ring.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    ring.transform.localScale = new Vector3(1.62f, 0.22f, 1.62f);
                    ring.GetComponent<MeshRenderer>().sharedMaterial = flangeDark;
                }
            }

            // Industrial maintenance catwalk beam + red valve wheel accent
            CreateBox(bridge.transform, "PipeCatwalk", new Vector3(0f, pipeY - 0.65f, 0f), new Vector3(spanX + 0.8f, 0.34f, 2.8f), flangeDark);
            CreateCylinder(bridge.transform, "PipeValveWheel", new Vector3(0f, pipeY + 1.15f, -0.92f), new Vector3(1.1f, 0.16f, 1.1f), valveRed, false);
        }

        private static void BuildIndustrialPropsAndPerimeter(
            Transform parent,
            List<Object> ownedAssets,
            Dictionary<string, Material> cachedMats)
        {
            Material concretePad = GetMat(cachedMats, ownedAssets, "YardConcretePad", new Color(0.56f, 0.56f, 0.55f, 1f), 0.14f);
            Material crateWood = GetMat(cachedMats, ownedAssets, "CrateWood", new Color(0.78f, 0.58f, 0.30f, 1f), 0.22f);
            Material crateTrim = GetMat(cachedMats, ownedAssets, "CrateTrim", new Color(0.56f, 0.38f, 0.18f, 1f), 0.20f);
            Material contRed = GetMat(cachedMats, ownedAssets, "ContainerRed", new Color(0.84f, 0.24f, 0.20f, 1f), 0.30f);
            Material contBlue = GetMat(cachedMats, ownedAssets, "ContainerBlue", new Color(0.18f, 0.46f, 0.78f, 1f), 0.30f);
            Material contYellow = GetMat(cachedMats, ownedAssets, "ContainerYellow", new Color(0.94f, 0.74f, 0.18f, 1f), 0.30f);
            Material brickRed = GetMat(cachedMats, ownedAssets, "FactoryBrickRed", new Color(0.68f, 0.30f, 0.24f, 1f), 0.16f);
            Material brickTan = GetMat(cachedMats, ownedAssets, "FactoryBrickTan", new Color(0.76f, 0.64f, 0.48f, 1f), 0.16f);
            Material brickSlate = GetMat(cachedMats, ownedAssets, "FactoryBrickSlate", new Color(0.46f, 0.50f, 0.56f, 1f), 0.18f);
            Material roofGrey = GetMat(cachedMats, ownedAssets, "FactoryRoofGrey", new Color(0.32f, 0.35f, 0.39f, 1f), 0.20f);
            Material warmWin = GetMat(cachedMats, ownedAssets, "FactoryWindowGlow", new Color(0.98f, 0.86f, 0.52f, 1f), 0.85f, unlit: true);
            Material tireRed = GetMat(cachedMats, ownedAssets, "TireBarrierRed", new Color(0.92f, 0.20f, 0.18f, 1f), 0.25f);
            Material tireWhite = GetMat(cachedMats, ownedAssets, "TireBarrierWhite", new Color(0.96f, 0.96f, 0.94f, 1f), 0.25f);
            Material tireDark = GetMat(cachedMats, ownedAssets, "TireBarrierInner", new Color(0.16f, 0.18f, 0.22f, 1f), 0.20f);

            // 1. Left-Mid Freight Yard Island at (-42, -1.5f, 14): Shipping Containers + Wooden Crates
            GameObject freightYard = new GameObject("ConstructionFreightYard");
            freightYard.transform.SetParent(parent, false);
            freightYard.transform.position = new Vector3(-42f, -1.5f, 14f);
            CreateBox(freightYard.transform, "FreightChasmPier", new Vector3(0f, -6.5f, 0f), new Vector3(11.5f, 12.0f, 13.5f), concretePad, false);
            CreateBox(freightYard.transform, "FreightSlab", new Vector3(0f, 0.3f, 0f), new Vector3(12.0f, 1.2f, 14.0f), concretePad);
            CreateBox(freightYard.transform, "ShippingContainer_0", new Vector3(-2.4f, 2.3f, 0.5f), new Vector3(3.4f, 3.0f, 8.2f), contBlue);
            CreateBox(freightYard.transform, "ShippingContainer_1", new Vector3(2.2f, 2.3f, -1.5f), new Vector3(3.4f, 3.0f, 7.2f), contRed);
            CreateBox(freightYard.transform, "ShippingContainer_Top", new Vector3(-0.2f, 5.2f, -0.5f), new Vector3(3.3f, 2.8f, 6.8f), contYellow);
            CreateWoodenCrate(freightYard.transform, "Crate_0", new Vector3(2.6f, 1.75f, 4.4f), 1.9f, crateWood, crateTrim);
            CreateWoodenCrate(freightYard.transform, "Crate_1", new Vector3(-2.2f, 1.75f, -5.0f), 1.8f, crateWood, crateTrim);

            // 2. SE Infield Supply Yard at (34, -1.5f, -35): Crates + Stacked Tire Bumpers
            GameObject seYard = new GameObject("ConstructionSEInfield");
            seYard.transform.SetParent(parent, false);
            seYard.transform.position = new Vector3(34f, -1.5f, -35f);
            CreateBox(seYard.transform, "SEChasmPier", new Vector3(0f, -6.5f, 0f), new Vector3(14.5f, 12.0f, 9.5f), concretePad, false);
            CreateBox(seYard.transform, "SESlab", new Vector3(0f, 0.3f, 0f), new Vector3(15.0f, 1.2f, 10.0f), concretePad);
            CreateBox(seYard.transform, "SEContainer", new Vector3(-2.5f, 2.2f, 0f), new Vector3(7.4f, 2.8f, 3.4f), contRed);
            CreateWoodenCrate(seYard.transform, "SECrate_0", new Vector3(3.8f, 1.8f, -1.2f), 2.0f, crateWood, crateTrim);
            CreateWoodenCrate(seYard.transform, "SECrate_1", new Vector3(4.2f, 1.8f, 1.4f), 1.8f, crateWood, crateTrim);
            CreateWoodenCrate(seYard.transform, "SECrate_Top", new Vector3(4.0f, 3.65f, 0.1f), 1.6f, crateWood, crateTrim);
            CreateTireStack(seYard.transform, "SETire_0", new Vector3(-6.2f, 0.9f, 3.6f), 2, tireRed, tireDark);
            CreateTireStack(seYard.transform, "SETire_1", new Vector3(-4.8f, 0.9f, 3.9f), 2, tireWhite, tireDark);

            // 3. SW Infield Crate Depot at (-26, -1.5f, -34)
            GameObject swYard = new GameObject("ConstructionSWInfield");
            swYard.transform.SetParent(parent, false);
            swYard.transform.position = new Vector3(-26f, -1.5f, -34f);
            CreateBox(swYard.transform, "SWChasmPier", new Vector3(0f, -6.5f, 0f), new Vector3(11.5f, 12.0f, 10.5f), concretePad, false);
            CreateBox(swYard.transform, "SWSlab", new Vector3(0f, 0.3f, 0f), new Vector3(12.0f, 1.2f, 11.0f), concretePad);
            CreateBox(swYard.transform, "SWContainer", new Vector3(1.5f, 2.2f, 1.0f), new Vector3(6.8f, 2.8f, 3.3f), contBlue);
            CreateWoodenCrate(swYard.transform, "SWCrate_0", new Vector3(-3.0f, 1.85f, -2.0f), 2.1f, crateWood, crateTrim);
            CreateWoodenCrate(swYard.transform, "SWCrate_1", new Vector3(-0.4f, 1.85f, -2.6f), 1.9f, crateWood, crateTrim);
            CreateTireStack(swYard.transform, "SWTire_0", new Vector3(-4.6f, 0.9f, 3.4f), 2, tireWhite, tireDark);
            CreateTireStack(swYard.transform, "SWTire_1", new Vector3(-3.3f, 0.9f, 3.8f), 2, tireRed, tireDark);

            // 4. Perimeter Red-Brick Factory Warehouses & Urban Tenement Buildings (safely outside outer road edges!)
            var warehouses = new[]
            {
                (pos: new Vector3(-94f, -2f,  36f), size: new Vector3(22f, 14f, 28f), mat: brickRed,   smokestack: true),
                (pos: new Vector3(-96f, -2f, -10f), size: new Vector3(24f, 12f, 32f), mat: brickSlate, smokestack: false),
                (pos: new Vector3(-90f, -2f, -54f), size: new Vector3(24f, 15f, 24f), mat: brickTan,   smokestack: false),
                (pos: new Vector3(-46f, -2f,  84f), size: new Vector3(32f, 14f, 20f), mat: brickRed,   smokestack: true),
                (pos: new Vector3( 44f, -2f,  84f), size: new Vector3(30f, 16f, 20f), mat: brickTan,   smokestack: false),
                (pos: new Vector3( 94f, -2f,  26f), size: new Vector3(22f, 15f, 30f), mat: brickRed,   smokestack: true),
                (pos: new Vector3( 94f, -2f, -34f), size: new Vector3(22f, 13f, 28f), mat: brickSlate, smokestack: false),
                (pos: new Vector3(  0f, -2f, -86f), size: new Vector3(38f, 12f, 18f), mat: brickTan,   smokestack: false),
            };

            for (int w = 0; w < warehouses.Length; w++)
            {
                var wh = warehouses[w];
                GameObject bldg = new GameObject($"ConstructionWarehouse_{w}");
                bldg.transform.SetParent(parent, false);
                bldg.transform.position = wh.pos;

                // Extend base cleanly into chasm
                CreateBox(bldg.transform, "Foundation", new Vector3(0f, -6.5f, 0f), new Vector3(wh.size.x, 12.0f, wh.size.z), concretePad, false);
                CreateBox(bldg.transform, "Body", new Vector3(0f, wh.size.y * 0.5f, 0f), wh.size, wh.mat);
                CreateBox(bldg.transform, "Roof", new Vector3(0f, wh.size.y + 0.55f, 0f), new Vector3(wh.size.x + 1.0f, 1.1f, wh.size.z + 1.0f), roofGrey);
                // Rooftop skylights & industrial HVAC unit for crisp top-down silhouette detail
                CreateBox(bldg.transform, "RoofSkylightA", new Vector3(-wh.size.x * 0.2f, wh.size.y + 1.4f, 0f), new Vector3(wh.size.x * 0.28f, 0.8f, wh.size.z * 0.55f), concretePad, false);
                CreateBox(bldg.transform, "RoofSkylightB", new Vector3(wh.size.x * 0.2f, wh.size.y + 1.4f, 0f), new Vector3(wh.size.x * 0.28f, 0.8f, wh.size.z * 0.55f), concretePad, false);

                // Warm lit multi-story factory window rows facing inward toward the circuit
                CreateBox(bldg.transform, "WinBand_A", new Vector3(0f, wh.size.y * 0.72f, 0f), new Vector3(wh.size.x + 0.25f, 1.6f, wh.size.z * 0.72f), warmWin, false);
                CreateBox(bldg.transform, "WinBand_B", new Vector3(0f, wh.size.y * 0.72f, 0f), new Vector3(wh.size.x * 0.72f, 1.6f, wh.size.z + 0.25f), warmWin, false);
                CreateBox(bldg.transform, "WinBand_C", new Vector3(0f, wh.size.y * 0.36f, 0f), new Vector3(wh.size.x + 0.25f, 1.4f, wh.size.z * 0.62f), warmWin, false);
                CreateBox(bldg.transform, "WinBand_D", new Vector3(0f, wh.size.y * 0.36f, 0f), new Vector3(wh.size.x * 0.62f, 1.4f, wh.size.z + 0.25f), warmWin, false);

                if (wh.smokestack)
                {
                    CreateCylinder(bldg.transform, "Smokestack", new Vector3(wh.size.x * 0.25f, wh.size.y + 5.5f, wh.size.z * 0.2f), new Vector3(2.4f, 5.5f, 2.4f), roofGrey);
                    CreateCylinder(bldg.transform, "SmokestackRim", new Vector3(wh.size.x * 0.25f, wh.size.y + 10.7f, wh.size.z * 0.2f), new Vector3(2.8f, 0.5f, 2.8f), tireRed, false);
                }
            }
        }

        private static void CreateTireStack(Transform parent, string name, Vector3 localPos, int heightCount, Material outerMat, Material innerMat)
        {
            GameObject stack = new GameObject(name);
            stack.transform.SetParent(parent, false);
            stack.transform.localPosition = localPos;
            for (int i = 0; i < heightCount; i++)
            {
                float y = 0.28f + i * 0.52f;
                CreateCylinder(stack.transform, $"Tire_{i}", new Vector3(0f, y, 0f), new Vector3(1.25f, 0.25f, 1.25f), outerMat);
                CreateCylinder(stack.transform, $"TireHole_{i}", new Vector3(0f, y + 0.02f, 0f), new Vector3(0.55f, 0.25f, 0.55f), innerMat, false);
            }
        }

        private static void CreateWoodenCrate(Transform parent, string name, Vector3 localPos, float size, Material woodMat, Material trimMat)
        {
            GameObject crate = new GameObject(name);
            crate.transform.SetParent(parent, false);
            crate.transform.localPosition = localPos;
            CreateBox(crate.transform, "Body", Vector3.zero, new Vector3(size, size, size), woodMat);
            CreateBox(crate.transform, "BandH", Vector3.zero, new Vector3(size + 0.08f, size * 0.22f, size + 0.08f), trimMat, false);
            CreateBox(crate.transform, "BandV", Vector3.zero, new Vector3(size * 0.22f, size + 0.08f, size + 0.08f), trimMat, false);
        }

        // =========================================================================
        // PROCEDURAL INDUSTRIAL TEXTURES (512x512, ZERO EXTERNAL ASSET DEPENDENCIES)
        // =========================================================================

        private static Texture2D BuildIndustrialYardFloorTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 8;

            Color32[] pixels = new Color32[size * size];
            Color slabA = new Color(0.28f, 0.31f, 0.34f, 1f);
            Color slabB = new Color(0.305f, 0.335f, 0.365f, 1f);
            Color seamSoft = new Color(0.235f, 0.265f, 0.295f, 1f);
            Color grimePatch = new Color(0.255f, 0.285f, 0.31f, 1f);

            for (int y = 0; y < size; y++)
            {
                float v = (float)y / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float grain = Mathf.Sin(u * 18f + v * 14f) * Mathf.Cos(u * 11f - v * 19f) * 0.5f + 0.5f;
                    int cell = (((int)(u * 2f) + (int)(v * 2f)) & 1);
                    Color baseCol = cell == 0 ? slabA : slabB;
                    Color c = Color.Lerp(baseCol, grimePatch, grain * 0.22f);

                    // Soft low-contrast concrete slab joints (2x2 per tile -> 16x16 across chasm, zero aliasing!)
                    float fu = (u * 2f) % 1f;
                    float fv = (v * 2f) % 1f;
                    float edgeDist = Mathf.Min(Mathf.Min(fu, 1f - fu), Mathf.Min(fv, 1f - fv));
                    float seamBlend = 1f - Mathf.SmoothStep(0.015f, 0.042f, edgeDist);
                    c = Color.Lerp(c, seamSoft, seamBlend * 0.65f);

                    pixels[y * size + x] = c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(true, false);
            return tex;
        }

        private static Texture2D BuildIndustrialAsphaltTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 8;

            Color32[] pixels = new Color32[size * size];
            // Rich dark blue-teal industrial tarmac matching Xavi's reference image!
            Color asphaltBase = new Color(0.20f, 0.28f, 0.34f, 1f);
            Color asphaltGrain = new Color(0.25f, 0.34f, 0.40f, 1f);
            Color edgeWhite = new Color(0.96f, 0.96f, 0.93f, 1f);
            Color centerDash = new Color(0.92f, 0.88f, 0.72f, 1f);
            Color edgeInk = new Color(0.11f, 0.14f, 0.18f, 1f);

            for (int y = 0; y < size; y++)
            {
                float v = (float)y / size;
                bool isDash = (v < 0.42f);
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float grain = Mathf.Sin(u * 74f + v * 58f) * Mathf.Cos(u * 41f - v * 63f) * 0.5f + 0.5f;
                    Color c = Color.Lerp(asphaltBase, asphaltGrain, grain * 0.45f);

                    if (u < 0.022f || u > 0.978f)
                        c = edgeInk;
                    else if ((u >= 0.055f && u <= 0.080f) || (u >= 0.920f && u <= 0.945f))
                        c = edgeWhite;
                    else if (isDash && u >= 0.488f && u <= 0.512f)
                        c = centerDash;

                    pixels[y * size + x] = c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(true, false);
            return tex;
        }

        private static Texture2D BuildConstructionGravelTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 8;

            Color32[] pixels = new Color32[size * size];
            // Distinct light warm-grey concrete/gravel surface for the Upper-Right Construction Yard loop!
            Color gravelLight = new Color(0.68f, 0.67f, 0.63f, 1f);
            Color gravelDark = new Color(0.56f, 0.55f, 0.51f, 1f);
            Color trackTireWear = new Color(0.50f, 0.49f, 0.46f, 1f);
            Color safetyYellow = new Color(0.95f, 0.78f, 0.22f, 1f);
            Color edgeInk = new Color(0.20f, 0.20f, 0.22f, 1f);

            for (int y = 0; y < size; y++)
            {
                float v = (float)y / size;
                bool isDash = (v < 0.45f);
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float speckA = Mathf.Sin(u * 130f + v * 97f) * Mathf.Cos(u * 83f - v * 119f);
                    float speckB = Mathf.Sin(u * 29f - v * 41f) * 0.5f + 0.5f;
                    Color c = Color.Lerp(gravelDark, gravelLight, Mathf.Clamp01(0.55f + speckA * 0.26f + (speckB - 0.5f) * 0.25f));

                    // Subtle darker packed tire ruts along the two driving lanes
                    float rutL = Mathf.Abs(u - 0.30f);
                    float rutR = Mathf.Abs(u - 0.70f);
                    if (rutL < 0.08f || rutR < 0.08f)
                        c = Color.Lerp(c, trackTireWear, 0.28f);

                    if (u < 0.022f || u > 0.978f)
                        c = edgeInk;
                    else if ((u >= 0.055f && u <= 0.082f) || (u >= 0.918f && u <= 0.945f))
                        c = isDash ? safetyYellow : edgeInk;

                    pixels[y * size + x] = c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(true, false);
            return tex;
        }

        private static Texture2D BuildCrossoverIntersectionTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 8;

            Color32[] pixels = new Color32[size * size];
            Color asphaltBase = new Color(0.20f, 0.28f, 0.34f, 1f);
            Color asphaltGrain = new Color(0.25f, 0.34f, 0.40f, 1f);
            Color paintWhite = new Color(0.97f, 0.97f, 0.94f, 1f);
            Color cornerBox = new Color(0.16f, 0.22f, 0.27f, 1f);

            for (int y = 0; y < size; y++)
            {
                float v = (float)y / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float grain = Mathf.Sin(u * 74f + v * 58f) * Mathf.Cos(u * 41f - v * 63f) * 0.5f + 0.5f;
                    Color c = Color.Lerp(asphaltBase, asphaltGrain, grain * 0.42f);

                    // Subtle darker square in the very 4 corner fillets outside the active tarmac width
                    bool corner = (u < 0.08f || u > 0.92f) && (v < 0.08f || v > 0.92f);
                    if (corner) c = cornerBox;

                    // 4 crisp pedestrian/hazard crosswalk zebra bars at all 4 entries (S, N, W, E)
                    bool inBandX = (u >= 0.14f && u <= 0.86f);
                    bool inBandY = (v >= 0.14f && v <= 0.86f);
                    bool stripeX = ((int)(u * 18f) % 2) == 0;
                    bool stripeY = ((int)(v * 18f) % 2) == 0;

                    if (inBandX && stripeX && ((v >= 0.04f && v <= 0.12f) || (v >= 0.88f && v <= 0.96f)))
                        c = paintWhite;
                    if (inBandY && stripeY && ((u >= 0.04f && u <= 0.12f) || (u >= 0.88f && u <= 0.96f)))
                        c = paintWhite;

                    // Crisp Painted White 4-Way Center Arrows:
                    // Pass 1 = North (+V) arrow, Pass 2 = West (-U) arrow, plus crossing highlight bars!
                    // Vertical shaft (North-South) & Horizontal shaft (East-West)
                    bool vShaft = Mathf.Abs(u - 0.50f) < 0.036f && v >= 0.24f && v <= 0.72f;
                    bool hShaft = Mathf.Abs(v - 0.50f) < 0.036f && u >= 0.28f && u <= 0.76f;

                    // North arrowhead pointing +V (tip at u=0.50, v=0.82)
                    float nDy = 0.82f - v;
                    bool nHead = (nDy >= 0f && nDy <= 0.14f && Mathf.Abs(u - 0.50f) <= nDy * 0.92f);

                    // West arrowhead pointing -U (tip at u=0.18, v=0.50)
                    float wDx = u - 0.18f;
                    bool wHead = (wDx >= 0f && wDx <= 0.14f && Mathf.Abs(v - 0.50f) <= wDx * 0.92f);

                    // Dashed hazard box outlining the center clash zone
                    float du = Mathf.Abs(u - 0.50f);
                    float dv = Mathf.Abs(v - 0.50f);
                    bool centerBorder = (Mathf.Abs(du - 0.34f) < 0.014f && dv <= 0.34f)
                        || (Mathf.Abs(dv - 0.34f) < 0.014f && du <= 0.34f);

                    if (vShaft || hShaft || nHead || wHead || centerBorder)
                        c = paintWhite;

                    pixels[y * size + x] = c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(true, false);
            return tex;
        }

        private static Texture2D BuildCheckerboardTexture(int width, int height, int cols, int rows)
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, true);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 8;

            Color32 white = new Color32(252, 248, 236, 255);
            Color32 black = new Color32(26, 30, 44, 255);
            Color32[] pixels = new Color32[width * height];

            for (int y = 0; y < height; y++)
            {
                int r = (y * rows) / height;
                for (int x = 0; x < width; x++)
                {
                    int c = (x * cols) / width;
                    pixels[y * width + x] = ((r + c) & 1) == 0 ? white : black;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(true, false);
            return tex;
        }

        private static Mesh BuildFlatTopQuadMesh(float widthX, float lengthZ, string meshName)
        {
            float hx = widthX * 0.5f;
            float hz = lengthZ * 0.5f;
            Mesh m = new Mesh { name = meshName };
            m.vertices = new[]
            {
                new Vector3(-hx, 0f, -hz),
                new Vector3(-hx, 0f,  hz),
                new Vector3( hx, 0f,  hz),
                new Vector3( hx, 0f, -hz),
            };
            m.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 0f),
            };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static GameObject CreateBox(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, bool castShadows = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        private static GameObject CreateCylinder(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, bool castShadows = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = castShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        private static void CreateSignPanel(Transform parent, string name, Vector3 localPos, Quaternion localRot, Vector3 localScale, Material mat)
        {
            GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = name;
            Object.Destroy(q.GetComponent<Collider>());
            q.transform.SetParent(parent, false);
            q.transform.localPosition = localPos;
            q.transform.localRotation = localRot;
            q.transform.localScale = localScale;
            MeshRenderer mr = q.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static Material CreateTexturedMat(Texture2D tex, List<Object> ownedAssets, float smoothness = 0.16f)
        {
            Shader s = Shader.Find("MotorBrawl/URP/WorldToonCel")
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard");
            Material m = new Material(s);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            ownedAssets.Add(m);
            return m;
        }

        private static Material GetMat(
            Dictionary<string, Material> cachedMats,
            List<Object> ownedAssets,
            string key,
            Color color,
            float smoothness = 0.30f,
            bool unlit = false)
        {
            if (cachedMats.TryGetValue(key, out Material existing) && existing != null)
                return existing;

            Shader s = unlit
                ? (Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"))
                : (Shader.Find("MotorBrawl/URP/CarToonOutline") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            Material m = new Material(s);
            m.color = color;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_OutlinePixels")) m.SetFloat("_OutlinePixels", 2.0f);
            if (m.HasProperty("_OutlineWidth")) m.SetFloat("_OutlineWidth", 0.018f);
            if (m.HasProperty("_OutlineColor")) m.SetColor("_OutlineColor", CartoonUITheme.InkNavy);
            if (m.HasProperty("_PsxCrushScale")) m.SetFloat("_PsxCrushScale", 0f);
            if (m.HasProperty("_PsxGrimeStrength")) m.SetFloat("_PsxGrimeStrength", 0.04f);
            ownedAssets.Add(m);
            cachedMats[key] = m;
            return m;
        }
    }
}
