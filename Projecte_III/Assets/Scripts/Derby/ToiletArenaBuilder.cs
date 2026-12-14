using System;
using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.Visuals;
using UnityEngine;

namespace MotorBrawl.Derby
{
    /// <summary>
    /// F-073: Procedural cartoon-arcade 3D Toilet Arena ("Arena Vàter") builder + procedural Flush/Splash audio.
    /// - Builds a mathematically seamless holed circular ceramic-tiled bathroom Derby deck (r = 34m) with an exact
    ///   open circular toilet bowl cutout (r = 9.8m at z = +15.5m) for crisp PhysX WheelCollider + ring-in drop physics.
    /// - Sculpts a gleaming porcelain toilet bowl funnel, giant cistern tank, raised toilet lid/seat, animated chrome
    ///   flush lever, spinning crystal-blue whirlpool water surface & foam rings, and cheerful cartoon bathroom props
    ///   (giant rubber ducky, toilet paper rolls, overflowing bubble bathtub, giant plungers & floating soap bubbles).
    /// - Registers every created Mesh, Texture2D, Material & AudioClip in ownedAssets so OnDestroy leaks 0 objects.
    /// </summary>
    public sealed class ToiletArenaRig
    {
        public Transform FlushLeverPivot;
        public Transform WaterSurfaceTransform;
        public Transform VortexFoamTransform;
        public Material WaterMat;
        public Material VortexFoamMat;
        public ParticleSystem ContinuousBubbles;
        public AudioClip SplashClip;
        public AudioClip FlushClip;
    }

    public static class ToiletArenaBuilder
    {
        public static ToiletArenaRig BuildToiletDerbyArena(
            GameObject arenaRoot,
            Vector3 arenaCenter,
            List<UnityEngine.Object> ownedAssets,
            Dictionary<string, Material> cachedMats,
            Func<string, Color, float, bool, Material> getSolidMat,
            Func<Color, Material> createTransparentUnlitMat,
            Func<Texture2D, Material> createRoadTexturedMat)
        {
            var rig = new ToiletArenaRig();
            float outerR = ToiletArenaEngine.ArenaRadius;
            Vector3 tc = ToiletArenaEngine.ToiletCenterLocal;
            float holeR = ToiletArenaEngine.BowlHoleRadius;
            float rimR = ToiletArenaEngine.BowlRimRadius;

            // 1. Solid Holed Ceramic Bathroom Derby Deck (tagged "Road" for WheelCollider grip!)
            GameObject deck = new GameObject("DerbyArenaDeck");
            deck.transform.SetParent(arenaRoot.transform, false);
            deck.tag = "Road";

            Mesh holedDeckMesh = CreateHoledBathroomDeckMesh(outerR, tc, holeR, 2.8f, 64, 8);
            ownedAssets.Add(holedDeckMesh);

            Texture2D bathTileTex = BuildBathroomTileTexture(1024, outerR, tc, holeR, rimR);
            ownedAssets.Add(bathTileTex);
            Material bathDeckMat = createRoadTexturedMat(bathTileTex);

            deck.AddComponent<MeshFilter>().sharedMesh = holedDeckMesh;
            deck.AddComponent<MeshRenderer>().sharedMaterial = bathDeckMat;

            // Non-convex static MeshCollider gives razor-sharp exact circular toilet hole collision!
            MeshCollider deckCol = deck.AddComponent<MeshCollider>();
            deckCol.sharedMesh = holedDeckMesh;
            deckCol.convex = false;

            // 2. Clean tiled outer rim border & warm golden-aqua baseboard skirt
            BuildBathroomOuterCurbAndSkirt(arenaRoot.transform, outerR, getSolidMat, createTransparentUnlitMat);

            // 3. Giant Sculpted Porcelain Toilet Bowl, Cistern Tank, Raised Seat/Lid, Chrome Flush Lever & Whirlpool Water!
            BuildGiantPorcelainToilet(arenaRoot.transform, tc, holeR, rimR, ownedAssets, getSolidMat, createTransparentUnlitMat, rig);

            // 4. Cartoon Bubble-Bath Sea & Cheerful Giant Bathroom Surroundings (Rubber Ducky, TP Rolls, Bathtub, Plungers!)
            BuildBathroomSurroundings(arenaRoot.transform, outerR, ownedAssets, getSolidMat, createTransparentUnlitMat, rig);

            // 5. Synthesize cached procedural Water Splash & Toilet Flush AudioClips (0 leaks!)
            rig.SplashClip = SynthesizeWaterSplashClip();
            rig.FlushClip = SynthesizeToiletFlushClip();
            ownedAssets.Add(rig.SplashClip);
            ownedAssets.Add(rig.FlushClip);

            return rig;
        }

        private static Mesh CreateHoledBathroomDeckMesh(
            float outerR, Vector3 holeCenter, float holeR, float thickness, int angularSegs, int radialRings)
        {
            var verts = new List<Vector3>((angularSegs + 1) * (radialRings + 1) + (angularSegs + 1) * 4);
            var norms = new List<Vector3>(verts.Capacity);
            var uvs = new List<Vector2>(verts.Capacity);
            var tris = new List<int>(angularSegs * radialRings * 6 + angularSegs * 12);

            float hx = holeCenter.x;
            float hz = holeCenter.z;
            float cTerm = (hx * hx + hz * hz) - (outerR * outerR); // strictly negative

            // Top playable bathroom floor: polar rays from holeCenter smoothly out to exact outer circle
            int ringStride = radialRings + 1;
            for (int i = 0; i <= angularSegs; i++)
            {
                float theta = (i / (float)angularSegs) * Mathf.PI * 2f;
                float ux = Mathf.Cos(theta);
                float uz = Mathf.Sin(theta);

                float bTerm = hx * ux + hz * uz;
                float sOut = -bTerm + Mathf.Sqrt(Mathf.Max(0.01f, bTerm * bTerm - cTerm));

                for (int k = 0; k <= radialRings; k++)
                {
                    float frac = k / (float)radialRings;
                    float dist = Mathf.Lerp(holeR, sOut, frac);
                    float px = hx + ux * dist;
                    float pz = hz + uz * dist;

                    verts.Add(new Vector3(px, 0f, pz));
                    norms.Add(Vector3.up);
                    uvs.Add(new Vector2(px / (outerR * 2f) + 0.5f, pz / (outerR * 2f) + 0.5f));
                }
            }

            for (int i = 0; i < angularSegs; i++)
            {
                for (int k = 0; k < radialRings; k++)
                {
                    int v00 = i * ringStride + k;
                    int v10 = (i + 1) * ringStride + k;
                    int v01 = i * ringStride + (k + 1);
                    int v11 = (i + 1) * ringStride + (k + 1);

                    // Verified +Y normal winding
                    tris.Add(v00);
                    tris.Add(v10);
                    tris.Add(v11);

                    tris.Add(v00);
                    tris.Add(v11);
                    tris.Add(v01);
                }
            }

            // Outer cylindrical tiled skirt (visual thickness below y=0)
            int skirtBase = verts.Count;
            for (int i = 0; i <= angularSegs; i++)
            {
                float theta = (i / (float)angularSegs) * Mathf.PI * 2f;
                float ux = Mathf.Cos(theta);
                float uz = Mathf.Sin(theta);
                Vector3 n = new Vector3(ux, 0f, uz);
                verts.Add(new Vector3(ux * outerR, 0f, uz * outerR));
                norms.Add(n);
                uvs.Add(new Vector2(i / (float)angularSegs * 8f, 1f));

                verts.Add(new Vector3(ux * outerR, -thickness, uz * outerR));
                norms.Add(n);
                uvs.Add(new Vector2(i / (float)angularSegs * 8f, 0f));
            }

            for (int i = 0; i < angularSegs; i++)
            {
                int top0 = skirtBase + i * 2;
                int bot0 = top0 + 1;
                int top1 = skirtBase + (i + 1) * 2;
                int bot1 = top1 + 1;

                tris.Add(top0);
                tris.Add(bot0);
                tris.Add(top1);

                tris.Add(top1);
                tris.Add(bot0);
                tris.Add(bot1);
            }

            Mesh m = new Mesh { name = "ToiletArenaHoledDeckMesh" };
            m.SetVertices(verts);
            m.SetNormals(norms);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }

        private static Texture2D BuildBathroomTileTexture(int size, float outerR, Vector3 holeCenter, float holeR, float rimR)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.name = "ToiletArenaBathTileTex";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.anisoLevel = 8;

            Color tileCream = new Color(0.95f, 0.96f, 0.94f, 1f);
            Color tileSky = new Color(0.68f, 0.89f, 0.96f, 1f);
            Color tileMint = new Color(0.76f, 0.93f, 0.90f, 1f);
            Color groutCol = new Color(0.46f, 0.60f, 0.68f, 1f);
            Color hazardYellow = new Color(1.00f, 0.82f, 0.14f, 1f);
            Color hazardNavy = new Color(0.14f, 0.19f, 0.30f, 1f);
            Color borderAqua = new Color(0.14f, 0.66f, 0.84f, 1f);
            Color borderWhite = new Color(0.99f, 0.98f, 0.96f, 1f);
            Color porcelainGlow = new Color(0.98f, 0.99f, 1.00f, 1f);

            Color[] pixels = new Color[size * size];
            float invSize = 1f / size;

            for (int y = 0; y < size; y++)
            {
                float wz = (y * invSize - 0.5f) * (outerR * 2f);
                for (int x = 0; x < size; x++)
                {
                    float wx = (x * invSize - 0.5f) * (outerR * 2f);
                    float distCenter = Mathf.Sqrt(wx * wx + wz * wz);
                    float dxT = wx - holeCenter.x;
                    float dzT = wz - holeCenter.z;
                    float distToilet = Mathf.Sqrt(dxT * dxT + dzT * dzT);

                    // Base glossy ceramic checkered bathroom tiles (3.4m tile grid!)
                    float tx = (wx + 120f) / 3.4f;
                    float tz = (wz + 120f) / 3.4f;
                    int ix = Mathf.FloorToInt(tx);
                    int iz = Mathf.FloorToInt(tz);
                    float fx = tx - ix;
                    float fz = tz - iz;
                    bool isGrout = fx < 0.045f || fx > 0.955f || fz < 0.045f || fz > 0.955f;

                    Color col;
                    if (isGrout)
                    {
                        col = groutCol;
                    }
                    else
                    {
                        bool checker = ((ix + iz) & 1) == 0;
                        col = checker ? tileCream : (((ix ^ iz) & 2) == 0 ? tileSky : tileMint);
                        // Subtle ceramic tile highlight bevel
                        float bevel = (fx > 0.08f && fx < 0.20f && fz > 0.78f && fz < 0.92f) ? 0.06f : 0f;
                        col = new Color(Mathf.Min(1f, col.r + bevel), Mathf.Min(1f, col.g + bevel), Mathf.Min(1f, col.b + bevel), 1f);
                    }

                    // Bold yellow & navy hazard stripe collar hugging the giant toilet rim!
                    if (distToilet >= rimR - 0.2f && distToilet <= rimR + 1.85f)
                    {
                        float angle = Mathf.Atan2(dzT, dxT);
                        int stripe = Mathf.FloorToInt((angle + Mathf.PI) / (Mathf.PI * 2f) * 32f);
                        bool rimLine = distToilet < rimR + 0.14f || distToilet > rimR + 1.66f;
                        col = rimLine ? hazardNavy : ((stripe & 1) == 0 ? hazardYellow : hazardNavy);
                    }
                    else if (distToilet < rimR - 0.2f)
                    {
                        col = porcelainGlow;
                    }

                    // Cheerful center bath-mat medallion in front of the toilet (z = -8.5m)
                    float dxMat = wx;
                    float dzMat = wz + 8.5f;
                    float rMat = Mathf.Sqrt(dxMat * dxMat + dzMat * dzMat);
                    if (rMat < 5.6f && distToilet > rimR + 2.2f)
                    {
                        if (rMat > 5.05f) col = borderAqua;
                        else if (rMat > 4.55f) col = borderWhite;
                        else col = Color.Lerp(col, new Color(0.99f, 0.88f, 0.36f, 1f), 0.38f);
                    }

                    // Outer bathroom mosaic trim band along cliff rim
                    if (distCenter > outerR - 2.2f)
                    {
                        float angle = Mathf.Atan2(wz, wx);
                        int seg = Mathf.FloorToInt((angle + Mathf.PI) / (Mathf.PI * 2f) * 48f);
                        col = (seg & 1) == 0 ? borderAqua : borderWhite;
                    }

                    pixels[y * size + x] = col;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(true, false);
            return tex;
        }

        private static void BuildBathroomOuterCurbAndSkirt(
            Transform root,
            float outerR,
            Func<string, Color, float, bool, Material> getSolidMat,
            Func<Color, Material> createTransparentUnlitMat)
        {
            Material aquaCurb = getSolidMat("BathCurbAqua", new Color(0.14f, 0.72f, 0.90f, 1f), 0.45f, false);
            Material whiteCurb = getSolidMat("BathCurbWhite", new Color(0.98f, 0.99f, 1.00f, 1f), 0.50f, false);
            Material porcelainTrim = getSolidMat("BathSkirtTrim", new Color(0.84f, 0.92f, 0.96f, 1f), 0.35f, false);
            Material tiledBase = getSolidMat("BathUnderBase", new Color(0.62f, 0.78f, 0.88f, 1f), 0.25f, false);

            GameObject curbRoot = new GameObject("ToiletArenaOuterCurbs");
            curbRoot.transform.SetParent(root, false);

            const int segCount = 48;
            float curbR = outerR - 0.52f;
            float arcLen = (2f * Mathf.PI * curbR) / segCount;

            for (int i = 0; i < segCount; i++)
            {
                float rad = (i + 0.5f) * (2f * Mathf.PI / segCount);
                Vector3 pos = new Vector3(Mathf.Cos(rad) * curbR, 0.055f, Mathf.Sin(rad) * curbR);
                Vector3 tangent = new Vector3(-Mathf.Sin(rad), 0f, Mathf.Cos(rad));

                GameObject seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                seg.name = $"BathCurb_{i}";
                UnityEngine.Object.Destroy(seg.GetComponent<Collider>());
                seg.transform.SetParent(curbRoot.transform, false);
                seg.transform.localPosition = pos;
                seg.transform.localRotation = Quaternion.LookRotation(tangent, Vector3.up);
                seg.transform.localScale = new Vector3(0.92f, 0.11f, arcLen + 0.06f);
                MeshRenderer mr = seg.GetComponent<MeshRenderer>();
                mr.sharedMaterial = (i % 2 == 0) ? aquaCurb : whiteCurb;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // Outer ring molding beneath the cliff edge (hollow/below drain so it NEVER blocks the toilet hole!)
            GameObject rimTrim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rimTrim.name = "BathOuterCornice";
            UnityEngine.Object.Destroy(rimTrim.GetComponent<Collider>());
            rimTrim.transform.SetParent(root, false);
            rimTrim.transform.localPosition = new Vector3(0f, -9.2f, 0f);
            rimTrim.transform.localScale = new Vector3(outerR * 1.88f, 1.4f, outerR * 1.88f);
            rimTrim.GetComponent<MeshRenderer>().sharedMaterial = tiledBase;

            // Soapy turquoise bathtub-water sea far below the floating Bathroom Derby island (ZERO collider!)
            GameObject soapSea = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            soapSea.name = "DerbyThrusterHalo"; // Preserves compatibility with Derby Arena structural checks
            UnityEngine.Object.Destroy(soapSea.GetComponent<Collider>());
            soapSea.transform.SetParent(root, false);
            soapSea.transform.localPosition = new Vector3(0f, -13.6f, 0f);
            soapSea.transform.localScale = new Vector3(outerR * 7.8f, 0.35f, outerR * 7.8f);
            soapSea.GetComponent<MeshRenderer>().sharedMaterial = getSolidMat("BathSeaAqua", new Color(0.16f, 0.72f, 0.88f, 1f), 0.45f, false);

            // Subtle glowing aqua ring around outer rim
            GameObject ringObj = new GameObject("DerbyRimEnergyRing");
            ringObj.transform.SetParent(root, false);
            ringObj.transform.localPosition = new Vector3(0f, 0.12f, 0f);
            LineRenderer lr = ringObj.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.startWidth = 0.24f;
            lr.endWidth = 0.24f;
            lr.positionCount = 64;
            for (int i = 0; i < 64; i++)
            {
                float rad = (i / 64f) * Mathf.PI * 2f;
                lr.SetPosition(i, new Vector3(Mathf.Cos(rad) * (outerR - 0.08f), 0f, Mathf.Sin(rad) * (outerR - 0.08f)));
            }
            lr.sharedMaterial = createTransparentUnlitMat(new Color(0.45f, 0.92f, 1.0f, 0.72f));
            _ = porcelainTrim;
        }

        private static void BuildGiantPorcelainToilet(
            Transform root,
            Vector3 tc,
            float holeR,
            float rimR,
            List<UnityEngine.Object> ownedAssets,
            Func<string, Color, float, bool, Material> getSolidMat,
            Func<Color, Material> createTransparentUnlitMat,
            ToiletArenaRig rig)
        {
            GameObject toiletRoot = new GameObject("GiantToiletBowl");
            toiletRoot.transform.SetParent(root, false);
            toiletRoot.transform.localPosition = tc;

            Material porcelainMat = getSolidMat("ToiletPorcelain", new Color(0.97f, 0.98f, 1.00f, 1f), 0.78f, false);
            Material porcelainShadeMat = getSolidMat("ToiletPorcelainInner", new Color(0.84f, 0.92f, 0.96f, 1f), 0.65f, false);
            Material drainDarkMat = getSolidMat("ToiletDrainDark", new Color(0.05f, 0.14f, 0.24f, 1f), 0.2f, false);
            Material seatWhiteMat = getSolidMat("ToiletSeatWhite", new Color(0.99f, 0.99f, 1.00f, 1f), 0.82f, false);
            Material chromeMat = getSolidMat("ToiletChrome", new Color(0.84f, 0.88f, 0.93f, 1f), 0.92f, false);
            Material handleGoldMat = getSolidMat("ToiletHandleAccent", new Color(1.00f, 0.78f, 0.18f, 1f), 0.85f, false);
            Material blueAccentMat = getSolidMat("ToiletTankAccent", new Color(0.18f, 0.72f, 0.94f, 1f), 0.55f, false);

            // 1. Sculpted 48-segment lathed gleaming porcelain rim + deep funnel basin!
            Mesh bowlMesh = CreateLathedToiletBowlMesh(holeR, rimR, 48);
            ownedAssets.Add(bowlMesh);
            GameObject bowlObj = new GameObject("ToiletPorcelainBasin");
            bowlObj.transform.SetParent(toiletRoot.transform, false);
            bowlObj.AddComponent<MeshFilter>().sharedMesh = bowlMesh;
            bowlObj.AddComponent<MeshRenderer>().sharedMaterial = porcelainMat;

            // Inner darker drain throat at the very bottom of the funnel (visual depth cue!)
            GameObject drainDisc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            drainDisc.name = "ToiletDrainHole";
            UnityEngine.Object.Destroy(drainDisc.GetComponent<Collider>());
            drainDisc.transform.SetParent(toiletRoot.transform, false);
            drainDisc.transform.localPosition = new Vector3(0f, -7.45f, 0f);
            drainDisc.transform.localScale = new Vector3(4.6f, 0.22f, 4.6f);
            drainDisc.GetComponent<MeshRenderer>().sharedMaterial = drainDarkMat;

            // Outer porcelain bowl underside pedestal cradling the funnel beneath the deck
            GameObject outerBowlPod = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            outerBowlPod.name = "ToiletBowlOuterPedestal";
            UnityEngine.Object.Destroy(outerBowlPod.GetComponent<Collider>());
            outerBowlPod.transform.SetParent(toiletRoot.transform, false);
            outerBowlPod.transform.localPosition = new Vector3(0f, -8.3f, 0f);
            outerBowlPod.transform.localScale = new Vector3(9.0f, 1.8f, 9.0f);
            outerBowlPod.GetComponent<MeshRenderer>().sharedMaterial = porcelainShadeMat;

            // 2. Swirling Crystal-Blue Toilet Water Surface (rotates gently idle, spins WILDLY when flushing!)
            GameObject waterObj = new GameObject("ToiletSwirlWater");
            waterObj.transform.SetParent(toiletRoot.transform, false);
            waterObj.transform.localPosition = new Vector3(0f, ToiletArenaEngine.WaterSurfaceY, 0f);

            Mesh waterMesh = CreateWaterFunnelDiscMesh(holeR - 0.15f, 48, 8);
            ownedAssets.Add(waterMesh);
            Texture2D swirlTex = BuildSwirlWaterTexture(512);
            ownedAssets.Add(swirlTex);
            Material waterMat = createTransparentUnlitMat(Color.white);
            waterMat.mainTexture = swirlTex;
            if (waterMat.HasProperty("_BaseMap")) waterMat.SetTexture("_BaseMap", swirlTex);
            waterMat.color = new Color(0.95f, 0.99f, 1.0f, 0.92f);
            if (waterMat.HasProperty("_BaseColor")) waterMat.SetColor("_BaseColor", waterMat.color);

            waterObj.AddComponent<MeshFilter>().sharedMesh = waterMesh;
            MeshRenderer waterMr = waterObj.AddComponent<MeshRenderer>();
            waterMr.sharedMaterial = waterMat;
            waterMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rig.WaterSurfaceTransform = waterObj.transform;
            rig.WaterMat = waterMat;

            // 3. Secondary Frothy White Whirlpool Foam Ring (scales & surges up during active flush!)
            GameObject foamObj = new GameObject("ToiletVortexFoam");
            foamObj.transform.SetParent(toiletRoot.transform, false);
            foamObj.transform.localPosition = new Vector3(0f, ToiletArenaEngine.WaterSurfaceY + 0.12f, 0f);
            Mesh foamMesh = CreateWaterFunnelDiscMesh(holeR - 0.55f, 40, 4);
            ownedAssets.Add(foamMesh);
            Texture2D foamTex = BuildVortexFoamTexture(256);
            ownedAssets.Add(foamTex);
            Material foamMat = createTransparentUnlitMat(Color.white);
            foamMat.mainTexture = foamTex;
            if (foamMat.HasProperty("_BaseMap")) foamMat.SetTexture("_BaseMap", foamTex);
            foamMat.color = new Color(1f, 1f, 1f, 0.25f);
            if (foamMat.HasProperty("_BaseColor")) foamMat.SetColor("_BaseColor", foamMat.color);

            foamObj.AddComponent<MeshFilter>().sharedMesh = foamMesh;
            MeshRenderer foamMr = foamObj.AddComponent<MeshRenderer>();
            foamMr.sharedMaterial = foamMat;
            foamMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rig.VortexFoamTransform = foamObj.transform;
            rig.VortexFoamMat = foamMat;

            // 4. Giant Porcelain Cistern Tank at the North Back Edge (with solid collider so cars bounce into the bowl!)
            GameObject tankRoot = new GameObject("ToiletCisternTank");
            tankRoot.transform.SetParent(toiletRoot.transform, false);
            tankRoot.transform.localPosition = new Vector3(0f, 0f, rimR + 2.35f);

            // Solid tank body with rounded porcelain shoulders
            GameObject tankBody = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tankBody.name = "CisternBody";
            tankBody.transform.SetParent(tankRoot.transform, false);
            tankBody.transform.localPosition = new Vector3(0f, 5.4f, 0.8f);
            tankBody.transform.localScale = new Vector3(18.6f, 10.8f, 6.2f);
            tankBody.GetComponent<MeshRenderer>().sharedMaterial = porcelainMat;

            // Decorative rounded porcelain side columns on the cistern tank (zero colliders)
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject colCap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                colCap.name = side < 0 ? "CisternCornerL" : "CisternCornerR";
                UnityEngine.Object.Destroy(colCap.GetComponent<Collider>());
                colCap.transform.SetParent(tankRoot.transform, false);
                colCap.transform.localPosition = new Vector3(side * 9.1f, 5.4f, 0.8f);
                colCap.transform.localScale = new Vector3(3.2f, 5.4f, 6.2f);
                colCap.GetComponent<MeshRenderer>().sharedMaterial = porcelainMat;
            }

            // Gleaming cantilevered porcelain cistern lid cap + cheerful blue racing stripe
            GameObject tankLid = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tankLid.name = "CisternLid";
            UnityEngine.Object.Destroy(tankLid.GetComponent<Collider>());
            tankLid.transform.SetParent(tankRoot.transform, false);
            tankLid.transform.localPosition = new Vector3(0f, 11.15f, 0.8f);
            tankLid.transform.localScale = new Vector3(21.2f, 1.35f, 7.2f);
            tankLid.GetComponent<MeshRenderer>().sharedMaterial = seatWhiteMat;

            GameObject tankStripe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tankStripe.name = "CisternStripe";
            UnityEngine.Object.Destroy(tankStripe.GetComponent<Collider>());
            tankStripe.transform.SetParent(tankRoot.transform, false);
            tankStripe.transform.localPosition = new Vector3(0f, 10.32f, -2.35f);
            tankStripe.transform.localScale = new Vector3(19.2f, 0.55f, 0.25f);
            tankStripe.GetComponent<MeshRenderer>().sharedMaterial = blueAccentMat;

            // Chrome dual-flush top button badge on top of the tank lid
            GameObject topBtn = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            topBtn.name = "CisternTopButton";
            UnityEngine.Object.Destroy(topBtn.GetComponent<Collider>());
            topBtn.transform.SetParent(tankRoot.transform, false);
            topBtn.transform.localPosition = new Vector3(0f, 11.95f, 0.8f);
            topBtn.transform.localScale = new Vector3(2.8f, 0.35f, 2.8f);
            topBtn.GetComponent<MeshRenderer>().sharedMaterial = chromeMat;

            // 5. Giant Open Raised Toilet Seat & Upright Lid tilted dramatically behind the bowl (unmistakable silhouette!)
            GameObject lidPivot = new GameObject("ToiletRaisedLidPivot");
            lidPivot.transform.SetParent(toiletRoot.transform, false);
            lidPivot.transform.localPosition = new Vector3(0f, 0.42f, rimR - 0.55f);
            lidPivot.transform.localRotation = Quaternion.Euler(-78f, 0f, 0f);

            // Chrome hinges
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject hinge = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                hinge.name = side < 0 ? "ToiletHingeL" : "ToiletHingeR";
                UnityEngine.Object.Destroy(hinge.GetComponent<Collider>());
                hinge.transform.SetParent(lidPivot.transform, false);
                hinge.transform.localPosition = new Vector3(side * 4.4f, 0f, 0f);
                hinge.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                hinge.transform.localScale = new Vector3(0.9f, 1.2f, 0.9f);
                hinge.GetComponent<MeshRenderer>().sharedMaterial = chromeMat;
            }

            // Sculpted giant open toilet lid oval (tilted upright cleanly against the cistern tank)
            GameObject openLid = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            openLid.name = "ToiletOpenLid";
            UnityEngine.Object.Destroy(openLid.GetComponent<Collider>());
            openLid.transform.SetParent(lidPivot.transform, false);
            openLid.transform.localPosition = new Vector3(0f, 0.45f, -7.8f);
            openLid.transform.localScale = new Vector3(17.6f, 0.42f, 16.2f);
            openLid.GetComponent<MeshRenderer>().sharedMaterial = seatWhiteMat;

            // Blue cartoon crest ring inlaid on the inside of the raised toilet lid
            GameObject lidInlay = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            lidInlay.name = "ToiletLidInnerRing";
            UnityEngine.Object.Destroy(lidInlay.GetComponent<Collider>());
            lidInlay.transform.SetParent(lidPivot.transform, false);
            lidInlay.transform.localPosition = new Vector3(0f, 0.16f, -7.8f);
            lidInlay.transform.localScale = new Vector3(13.8f, 0.25f, 12.6f);
            lidInlay.GetComponent<MeshRenderer>().sharedMaterial = porcelainShadeMat;

            // 6. Animated Giant Chrome Flush Lever ("la cadena / palanca") mounted boldly on front-left of cistern!
            GameObject leverMount = new GameObject("FlushLeverMount");
            leverMount.transform.SetParent(tankRoot.transform, false);
            leverMount.transform.localPosition = new Vector3(-7.6f, 8.8f, -2.55f);

            GameObject leverCollar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            leverCollar.name = "FlushLeverCollar";
            UnityEngine.Object.Destroy(leverCollar.GetComponent<Collider>());
            leverCollar.transform.SetParent(leverMount.transform, false);
            leverCollar.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            leverCollar.transform.localScale = new Vector3(1.65f, 0.55f, 1.65f);
            leverCollar.GetComponent<MeshRenderer>().sharedMaterial = handleGoldMat;

            GameObject leverPivot = new GameObject("ToiletFlushLeverPivot");
            leverPivot.transform.SetParent(leverMount.transform, false);
            leverPivot.transform.localPosition = new Vector3(0f, 0f, -0.55f);
            rig.FlushLeverPivot = leverPivot.transform;

            GameObject leverArm = GameObject.CreatePrimitive(PrimitiveType.Cube);
            leverArm.name = "FlushLeverArm";
            UnityEngine.Object.Destroy(leverArm.GetComponent<Collider>());
            leverArm.transform.SetParent(leverPivot.transform, false);
            leverArm.transform.localPosition = new Vector3(-2.3f, 0f, -0.25f);
            leverArm.transform.localScale = new Vector3(4.8f, 0.62f, 0.55f);
            leverArm.GetComponent<MeshRenderer>().sharedMaterial = chromeMat;

            GameObject leverHandle = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            leverHandle.name = "FlushLeverGrip";
            UnityEngine.Object.Destroy(leverHandle.GetComponent<Collider>());
            leverHandle.transform.SetParent(leverPivot.transform, false);
            leverHandle.transform.localPosition = new Vector3(-4.6f, -0.1f, -0.35f);
            leverHandle.transform.localRotation = Quaternion.Euler(0f, 0f, 82f);
            leverHandle.transform.localScale = new Vector3(1.15f, 1.35f, 1.15f);
            leverHandle.GetComponent<MeshRenderer>().sharedMaterial = handleGoldMat;

            // Hanging classic cartoon flush chain accent from the side of the cistern!
            for (int link = 0; link < 5; link++)
            {
                GameObject bead = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                bead.name = $"FlushChainBead_{link}";
                UnityEngine.Object.Destroy(bead.GetComponent<Collider>());
                bead.transform.SetParent(leverPivot.transform, false);
                bead.transform.localPosition = new Vector3(-4.4f, -0.95f - link * 0.65f, -0.35f);
                bead.transform.localScale = Vector3.one * (link == 4 ? 0.95f : 0.42f);
                bead.GetComponent<MeshRenderer>().sharedMaterial = (link == 4) ? seatWhiteMat : chromeMat;
            }
        }

        private static Mesh CreateLathedToiletBowlMesh(float holeR, float rimR, int segs)
        {
            // Smooth 2D cross-section profile (radius, height) revolved 360° around the toilet center!
            Vector2[] profile =
            {
                new Vector2(rimR + 0.35f,  0.00f),
                new Vector2(rimR + 0.15f,  0.22f),
                new Vector2(rimR - 0.30f,  0.34f),
                new Vector2(holeR + 0.50f, 0.32f),
                new Vector2(holeR + 0.02f, 0.16f),
                new Vector2(holeR - 0.05f, -0.45f),
                new Vector2(holeR - 0.65f, -1.65f),
                new Vector2(holeR - 2.30f, -3.55f),
                new Vector2(holeR - 4.80f, -5.50f),
                new Vector2(2.35f,         -7.35f)
            };

            int rows = profile.Length;
            var verts = new Vector3[(segs + 1) * rows];
            var uvs = new Vector2[verts.Length];
            var tris = new int[segs * (rows - 1) * 6];

            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float theta = u * Mathf.PI * 2f;
                float c = Mathf.Cos(theta);
                float s = Mathf.Sin(theta);

                for (int r = 0; r < rows; r++)
                {
                    int idx = i * rows + r;
                    verts[idx] = new Vector3(c * profile[r].x, profile[r].y, s * profile[r].x);
                    uvs[idx] = new Vector2(u * 4f, r / (float)(rows - 1));
                }
            }

            int t = 0;
            for (int i = 0; i < segs; i++)
            {
                for (int r = 0; r < rows - 1; r++)
                {
                    int a = i * rows + r;
                    int b = (i + 1) * rows + r;
                    int c = i * rows + (r + 1);
                    int d = (i + 1) * rows + (r + 1);

                    // Winding facing upward & inward into the bowl so both rim & inner basin are visible!
                    tris[t++] = a;
                    tris[t++] = c;
                    tris[t++] = d;

                    tris[t++] = a;
                    tris[t++] = d;
                    tris[t++] = b;
                }
            }

            Mesh mesh = new Mesh { name = "ToiletPorcelainBowlMesh" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh CreateWaterFunnelDiscMesh(float radius, int segs, int rings)
        {
            var verts = new Vector3[(segs + 1) * (rings + 1)];
            var uvs = new Vector2[verts.Length];
            var tris = new int[segs * rings * 6];

            int stride = rings + 1;
            for (int i = 0; i <= segs; i++)
            {
                float theta = (i / (float)segs) * Mathf.PI * 2f;
                float c = Mathf.Cos(theta);
                float s = Mathf.Sin(theta);
                for (int k = 0; k <= rings; k++)
                {
                    float f = k / (float)rings;
                    float r = f * radius;
                    // Gentle funnel dip in the very center of the water!
                    float dipY = -Mathf.Pow(1f - f, 2.4f) * 1.45f;
                    int idx = i * stride + k;
                    verts[idx] = new Vector3(c * r, dipY, s * r);
                    uvs[idx] = new Vector2(0.5f + c * f * 0.5f, 0.5f + s * f * 0.5f);
                }
            }

            int t = 0;
            for (int i = 0; i < segs; i++)
            {
                for (int k = 0; k < rings; k++)
                {
                    int v00 = i * stride + k;
                    int v10 = (i + 1) * stride + k;
                    int v01 = i * stride + (k + 1);
                    int v11 = (i + 1) * stride + (k + 1);

                    tris[t++] = v00;
                    tris[t++] = v10;
                    tris[t++] = v11;

                    tris[t++] = v00;
                    tris[t++] = v11;
                    tris[t++] = v01;
                }
            }

            Mesh m = new Mesh { name = "ToiletWaterFunnelMesh" };
            m.vertices = verts;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Texture2D BuildSwirlWaterTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.name = "ToiletSwirlWaterTex";
            tex.wrapMode = TextureWrapMode.Clamp;

            Color deepBlue = new Color(0.05f, 0.42f, 0.78f, 1f);
            Color brightCyan = new Color(0.18f, 0.80f, 0.98f, 1f);
            Color foamWhite = new Color(0.95f, 0.99f, 1.00f, 1f);

            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)size) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)size) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float ang = Mathf.Atan2(ny, nx);

                    // Classic cartoon spiral whirlpool arms!
                    float swirl = Mathf.Sin(ang * 5f + r * 14f) * 0.5f + 0.5f;
                    float rings = Mathf.Sin(r * 24f - ang * 2f) * 0.5f + 0.5f;
                    float foam = Mathf.SmoothStep(0.68f, 0.92f, swirl * 0.65f + rings * 0.35f);

                    Color c = Color.Lerp(deepBlue, brightCyan, Mathf.Clamp01(r * 0.95f + swirl * 0.25f));
                    c = Color.Lerp(c, foamWhite, foam * (0.45f + r * 0.35f));

                    // Dark swirling center vortex eye
                    if (r < 0.22f)
                        c = Color.Lerp(new Color(0.03f, 0.20f, 0.44f, 1f), c, r / 0.22f);

                    float alpha = r <= 0.98f ? 0.94f : Mathf.Clamp01((1.02f - r) / 0.04f);
                    c.a = alpha;
                    px[y * size + x] = c;
                }
            }

            tex.SetPixels(px);
            tex.Apply(true, false);
            return tex;
        }

        private static Texture2D BuildVortexFoamTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.name = "ToiletVortexFoamTex";
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)size) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)size) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float ang = Mathf.Atan2(ny, nx);

                    float arm = Mathf.Sin(ang * 4f + r * 18f);
                    float band = Mathf.SmoothStep(0.25f, 0.92f, arm) * Mathf.SmoothStep(0.12f, 0.35f, r) * Mathf.SmoothStep(1.0f, 0.72f, r);
                    px[y * size + x] = new Color(1f, 1f, 1f, band);
                }
            }
            tex.SetPixels(px);
            tex.Apply(true, false);
            return tex;
        }

        private static void BuildBathroomSurroundings(
            Transform root,
            float outerR,
            List<UnityEngine.Object> ownedAssets,
            Func<string, Color, float, bool, Material> getSolidMat,
            Func<Color, Material> createTransparentUnlitMat,
            ToiletArenaRig rig)
        {
            Material tileIslandMat = getSolidMat("BathIslandTile", new Color(0.88f, 0.95f, 0.98f, 1f), 0.4f, false);
            Material duckYellowMat = getSolidMat("RubberDuckYellow", new Color(1.00f, 0.84f, 0.10f, 1f), 0.65f, false);
            Material duckBeakMat = getSolidMat("RubberDuckBeak", new Color(1.00f, 0.45f, 0.10f, 1f), 0.55f, false);
            Material darkEyeMat = getSolidMat("RubberDuckEye", new Color(0.10f, 0.12f, 0.18f, 1f), 0.85f, false);
            Material tpWhiteMat = getSolidMat("TpPaperWhite", new Color(0.99f, 0.99f, 0.97f, 1f), 0.25f, false);
            Material tpCardboardMat = getSolidMat("TpCardboard", new Color(0.70f, 0.52f, 0.34f, 1f), 0.15f, false);
            Material tubPorcelainMat = getSolidMat("TubPorcelain", new Color(0.98f, 0.99f, 1.00f, 1f), 0.78f, false);
            Material bubbleFoamMat = getSolidMat("BathFoam", new Color(0.94f, 0.98f, 1.00f, 1f), 0.45f, false);
            Material plungerRedMat = getSolidMat("GiantPlungerRed", new Color(0.92f, 0.24f, 0.26f, 1f), 0.45f, false);
            Material woodHandleMat = getSolidMat("PlungerWood", new Color(0.76f, 0.54f, 0.30f, 1f), 0.25f, false);
            Material vanityPoleMat = getSolidMat("VanityChrome", new Color(0.82f, 0.86f, 0.92f, 1f), 0.90f, false);
            Material vanityGlowMat = getSolidMat("VanityGlow", new Color(1.00f, 0.94f, 0.72f, 1f), 0.9f, true);

            // 1. West Overlook Island: GIANT CHEERFUL YELLOW RUBBER DUCKY! (Zero colliders, outside arena at r = 48m!)
            Vector3 westIsland = new Vector3(-outerR - 13.5f, -1.6f, 2.0f);
            CreateDeco(PrimitiveType.Cylinder, "BathIslandWest", root, westIsland + Vector3.up * -2.2f, Quaternion.identity, new Vector3(17f, 2.6f, 15f), tileIslandMat);
            BuildGiantRubberDucky(root, westIsland + Vector3.up * 0.5f, Quaternion.Euler(0f, 75f, 0f), duckYellowMat, duckBeakMat, darkEyeMat);

            // 2. East Overlook Island: GIANT STACKED TOILET PAPER ROLLS!
            Vector3 eastIsland = new Vector3(outerR + 13.5f, -1.6f, 2.0f);
            CreateDeco(PrimitiveType.Cylinder, "BathIslandEast", root, eastIsland + Vector3.up * -2.2f, Quaternion.identity, new Vector3(17f, 2.6f, 15f), tileIslandMat);
            BuildGiantToiletPaperStack(root, eastIsland + Vector3.up * 0.5f, tpWhiteMat, tpCardboardMat);

            // 3. NW Overlook: GIANT OVERFLOWING BUBBLE BATHTUB!
            Vector3 nwIsland = new Vector3(-28f, -1.2f, 34f);
            CreateDeco(PrimitiveType.Cylinder, "BathIslandNW", root, nwIsland + Vector3.up * -2.2f, Quaternion.identity, new Vector3(18f, 2.6f, 14f), tileIslandMat);
            BuildGiantBubbleBathtub(root, nwIsland + Vector3.up * 0.5f, Quaternion.Euler(0f, 32f, 0f), tubPorcelainMat, bubbleFoamMat, vanityPoleMat);

            // 4. NE Overlook: GIANT GOLDEN PLUNGER TROPHIES!
            Vector3 neIsland = new Vector3(28f, -1.2f, 34f);
            CreateDeco(PrimitiveType.Cylinder, "BathIslandNE", root, neIsland + Vector3.up * -2.2f, Quaternion.identity, new Vector3(16f, 2.6f, 14f), tileIslandMat);
            BuildGiantPlungerProp(root, neIsland + new Vector3(-2.6f, 0.5f, 0f), Quaternion.Euler(0f, 0f, 12f), plungerRedMat, woodHandleMat);
            BuildGiantPlungerProp(root, neIsland + new Vector3(3.2f, 0.5f, 1.5f), Quaternion.Euler(0f, 0f, -14f), plungerRedMat, woodHandleMat);

            // 5. Four Chrome Bathroom Vanity Lamps seated firmly ON the tiled overlook islands (zero poles floating in water!)
            Vector3[] lampPositions =
            {
                westIsland + new Vector3( 5.8f, 0.4f, -4.5f),
                eastIsland + new Vector3(-5.8f, 0.4f, -4.5f),
                nwIsland   + new Vector3( 6.8f, 0.4f, -4.2f),
                neIsland   + new Vector3(-6.2f, 0.4f, -4.2f)
            };
            for (int i = 0; i < lampPositions.Length; i++)
            {
                Vector3 p = lampPositions[i];
                CreateDeco(PrimitiveType.Cylinder, $"BathLampBase_{i}", root, p + Vector3.up * 0.45f, Quaternion.identity, new Vector3(1.1f, 0.45f, 1.1f), vanityPoleMat);
                CreateDeco(PrimitiveType.Cylinder, $"BathLampPole_{i}", root, p + Vector3.up * 3.8f, Quaternion.identity, new Vector3(0.30f, 3.3f, 0.30f), vanityPoleMat);
                CreateDeco(PrimitiveType.Sphere, $"BathLampBulb_{i}", root, p + Vector3.up * 7.4f, Quaternion.identity, Vector3.one * 1.45f, vanityGlowMat);
            }

            // 6. Floating Ambient Cartoon Soap Bubbles drifting gently upward around the Bathroom Arena!
            GameObject bubbleObj = new GameObject("BathSoapBubblesFX");
            bubbleObj.transform.SetParent(root, false);
            bubbleObj.transform.localPosition = new Vector3(0f, -6f, 0f);

            ParticleSystem ps = bubbleObj.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 7.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 3.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.85f, 2.2f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.75f, 0.95f, 1.0f, 0.52f),
                new Color(1.00f, 0.88f, 0.98f, 0.45f));
            main.maxParticles = 48;

            var emission = ps.emission;
            emission.rateOverTime = 7f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Donut;
            shape.radius = outerR + 6f;
            shape.donutRadius = 5f;
            shape.rotation = new Vector3(90f, 0f, 0f);

            var psr = bubbleObj.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = CartoonParticleMaterials.GetSoftOrbMaterial("BathSoapBubble", Color.white, additive: false);
            ps.Play();
            rig.ContinuousBubbles = ps;
            _ = ownedAssets;
            _ = createTransparentUnlitMat;
        }

        private static void BuildGiantRubberDucky(
            Transform parent, Vector3 pos, Quaternion rot, Material yellowMat, Material beakMat, Material eyeMat)
        {
            GameObject duck = new GameObject("GiantRubberDucky");
            duck.transform.SetParent(parent, false);
            duck.transform.localPosition = pos;
            duck.transform.localRotation = rot;

            // Plump cartoon body
            CreateDeco(PrimitiveType.Sphere, "DuckBody", duck.transform, new Vector3(0f, 2.8f, 0f), Quaternion.identity, new Vector3(6.8f, 5.2f, 8.8f), yellowMat);
            // Tail curl
            CreateDeco(PrimitiveType.Sphere, "DuckTail", duck.transform, new Vector3(0f, 4.1f, -4.2f), Quaternion.Euler(28f, 0f, 0f), new Vector3(3.2f, 2.6f, 3.6f), yellowMat);
            // Round head
            CreateDeco(PrimitiveType.Sphere, "DuckHead", duck.transform, new Vector3(0f, 7.2f, 2.4f), Quaternion.identity, new Vector3(4.8f, 4.6f, 4.8f), yellowMat);
            // Cheerful orange bill
            CreateDeco(PrimitiveType.Sphere, "DuckBeak", duck.transform, new Vector3(0f, 6.9f, 5.0f), Quaternion.identity, new Vector3(2.8f, 1.35f, 3.2f), beakMat);
            // Glossy cartoon eyes + wings
            for (int side = -1; side <= 1; side += 2)
            {
                CreateDeco(PrimitiveType.Sphere, side < 0 ? "DuckEyeL" : "DuckEyeR", duck.transform,
                    new Vector3(side * 1.45f, 8.0f, 4.2f), Quaternion.identity, Vector3.one * 0.85f, eyeMat);
                CreateDeco(PrimitiveType.Sphere, side < 0 ? "DuckWingL" : "DuckWingR", duck.transform,
                    new Vector3(side * 3.3f, 3.2f, -0.3f), Quaternion.Euler(0f, 0f, side * -18f), new Vector3(1.6f, 2.8f, 4.8f), yellowMat);
            }
        }

        private static void BuildGiantToiletPaperStack(Transform parent, Vector3 pos, Material whiteMat, Material coreMat)
        {
            GameObject stack = new GameObject("GiantToiletPaperStack");
            stack.transform.SetParent(parent, false);
            stack.transform.localPosition = pos;

            Vector3[] rollPositions =
            {
                new Vector3(-2.6f, 2.4f, -1.2f),
                new Vector3( 2.8f, 2.4f,  0.8f),
                new Vector3( 0.0f, 7.2f, -0.2f)
            };

            for (int i = 0; i < rollPositions.Length; i++)
            {
                Vector3 rp = rollPositions[i];
                CreateDeco(PrimitiveType.Cylinder, $"TpRoll_{i}", stack.transform, rp, Quaternion.identity, new Vector3(4.8f, 2.4f, 4.8f), whiteMat);
                CreateDeco(PrimitiveType.Cylinder, $"TpCore_{i}", stack.transform, rp + Vector3.up * 0.04f, Quaternion.identity, new Vector3(1.85f, 2.44f, 1.85f), coreMat);
            }
            // Fluttering paper tail draped toward the arena
            CreateDeco(PrimitiveType.Cube, "TpSheetTail", stack.transform, new Vector3(-4.8f, 1.6f, -1.2f), Quaternion.Euler(0f, 0f, 34f), new Vector3(3.8f, 0.14f, 4.2f), whiteMat);
        }

        private static void BuildGiantBubbleBathtub(
            Transform parent, Vector3 pos, Quaternion rot, Material tubMat, Material foamMat, Material chromeMat)
        {
            GameObject tub = new GameObject("GiantBubbleBathtub");
            tub.transform.SetParent(parent, false);
            tub.transform.localPosition = pos;
            tub.transform.localRotation = rot;

            CreateDeco(PrimitiveType.Cube, "TubBody", tub.transform, new Vector3(0f, 2.6f, 0f), Quaternion.identity, new Vector3(11.5f, 4.8f, 6.2f), tubMat);
            CreateDeco(PrimitiveType.Cylinder, "TubEndL", tub.transform, new Vector3(-5.6f, 2.6f, 0f), Quaternion.identity, new Vector3(6.2f, 2.4f, 6.2f), tubMat);
            CreateDeco(PrimitiveType.Cylinder, "TubEndR", tub.transform, new Vector3( 5.6f, 2.6f, 0f), Quaternion.identity, new Vector3(6.2f, 2.4f, 6.2f), tubMat);
            // Overflowing frothy bubble clouds!
            for (int i = -2; i <= 2; i++)
            {
                float r = 2.6f + (i == 0 ? 1.1f : (Mathf.Abs(i) == 1 ? 0.5f : 0f));
                CreateDeco(PrimitiveType.Sphere, $"TubBubble_{i + 2}", tub.transform,
                    new Vector3(i * 2.4f, 5.2f + (i % 2 == 0 ? 0.6f : 0.1f), (i % 2) * 0.5f), Quaternion.identity, new Vector3(r * 1.4f, r, r * 1.35f), foamMat);
            }
            // Chrome gooseneck faucet
            CreateDeco(PrimitiveType.Cylinder, "TubFaucetPost", tub.transform, new Vector3(6.4f, 5.8f, 0f), Quaternion.identity, new Vector3(0.65f, 1.6f, 0.65f), chromeMat);
            CreateDeco(PrimitiveType.Cube, "TubFaucetSpout", tub.transform, new Vector3(5.4f, 7.2f, 0f), Quaternion.Euler(0f, 0f, -15f), new Vector3(2.4f, 0.55f, 0.55f), chromeMat);
        }

        private static void BuildGiantPlungerProp(Transform parent, Vector3 pos, Quaternion rot, Material redMat, Material woodMat)
        {
            GameObject p = new GameObject("GiantPlungerProp");
            p.transform.SetParent(parent, false);
            p.transform.localPosition = pos;
            p.transform.localRotation = rot;

            // Flared cartoon rubber suction cup base + bell dome + wooden broomstick handle
            CreateDeco(PrimitiveType.Cylinder, "PlungerRim", p.transform, new Vector3(0f, 0.45f, 0f), Quaternion.identity, new Vector3(5.0f, 0.45f, 5.0f), redMat);
            CreateDeco(PrimitiveType.Sphere, "PlungerCup", p.transform, new Vector3(0f, 1.35f, 0f), Quaternion.identity, new Vector3(4.3f, 2.4f, 4.3f), redMat);
            CreateDeco(PrimitiveType.Cylinder, "PlungerNeck", p.transform, new Vector3(0f, 2.55f, 0f), Quaternion.identity, new Vector3(1.45f, 0.55f, 1.45f), redMat);
            CreateDeco(PrimitiveType.Cylinder, "PlungerHandle", p.transform, new Vector3(0f, 7.3f, 0f), Quaternion.identity, new Vector3(0.68f, 4.8f, 0.68f), woodMat);
        }

        private static void CreateDeco(
            PrimitiveType type, string name, Transform parent, Vector3 localPos, Quaternion localRot, Vector3 localScale, Material mat)
        {
            GameObject g = GameObject.CreatePrimitive(type);
            g.name = name;
            UnityEngine.Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            g.transform.localRotation = localRot;
            g.transform.localScale = localScale;
            g.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        /// <summary>
        /// Spawns a joyful cartoon turquoise/white water splash fountain (zero square particles, zero leaks!).
        /// </summary>
        public static void SpawnWaterSplashBurst(Vector3 pos, int count = 52, float speed = 16f, float sizeScale = 1f)
        {
            GameObject fxObj = new GameObject("ToiletWaterSplashFX");
            fxObj.transform.position = pos;

            ParticleSystem ps = fxObj.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.duration = 0.75f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.45f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(0.45f * sizeScale, 1.15f * sizeScale);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.18f, 0.84f, 1.00f, 0.92f),
                new Color(0.95f, 0.99f, 1.00f, 0.95f));
            main.gravityModifier = 1.65f;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Clamp(count, 8, 90)) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 36f;
            shape.radius = 1.1f * sizeScale;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var psr = fxObj.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = CartoonParticleMaterials.GetSoftOrbMaterial("ToiletWaterDrop", Color.white, additive: false);

            ps.Play();
            UnityEngine.Object.Destroy(fxObj, 1.9f);
        }

        /// <summary>
        /// Synthesizes a bright bubbly cartoon water splash AudioClip (0.55s).
        /// </summary>
        public static AudioClip SynthesizeWaterSplashClip()
        {
            const int sr = 22050;
            int len = (int)(sr * 0.55f);
            float[] samples = new float[len];
            uint rng = 0x51A54u;
            float lp = 0f;
            float bp = 0f;
            float ph1 = 0f, ph2 = 0f;

            for (int i = 0; i < len; i++)
            {
                float t = (float)i / len;
                rng = rng * 1664525u + 1013904223u;
                float n = ((rng >> 16) / 32768f) - 1f;

                // Bright splash spray noise with crisp attack & frothy decay
                float cutoff = Mathf.Lerp(0.42f, 0.14f, t);
                lp += (n - lp) * cutoff;
                bp += (lp - bp) * 0.08f;
                float spray = (lp - bp) * Mathf.Exp(-t * 4.5f) * Mathf.Clamp01(t / 0.015f);

                // Two cartoon rising bubble bloops!
                float f1 = Mathf.Lerp(260f, 780f, Mathf.Clamp01(t * 2.6f));
                float f2 = Mathf.Lerp(380f, 1120f, Mathf.Clamp01((t - 0.14f) * 3.0f));
                ph1 += 2f * Mathf.PI * f1 / sr;
                ph2 += 2f * Mathf.PI * f2 / sr;
                float b1 = Mathf.Sin(ph1) * Mathf.Sin(Mathf.Clamp01(t * 2.6f) * Mathf.PI) * 0.28f;
                float b2 = (t > 0.14f && t < 0.48f) ? Mathf.Sin(ph2) * Mathf.Sin(((t - 0.14f) / 0.34f) * Mathf.PI) * 0.24f : 0f;

                samples[i] = Mathf.Clamp((spray * 1.45f + b1 + b2) * 0.85f, -0.92f, 0.92f);
            }

            AudioClip clip = AudioClip.Create("ToiletWaterSplash_SFX", len, 1, sr, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>
        /// Synthesizes a hilarious 1.8s cartoon toilet flush AudioClip:
        /// chunky lever CLUNK -> swirling vortex WHOOOSH -> comical GLUG-GLUG-GLUG drain gulp!
        /// </summary>
        public static AudioClip SynthesizeToiletFlushClip()
        {
            const int sr = 22050;
            int len = (int)(sr * 1.80f);
            float[] samples = new float[len];
            uint rng = 0xF1054u;
            float y1 = 0f, y2 = 0f;
            float clunkPhase = 0f;
            float glugPhase = 0f;

            for (int i = 0; i < len; i++)
            {
                float sec = (float)i / sr;
                float t = (float)i / len;

                rng = rng * 1664525u + 1013904223u;
                float white = ((rng >> 16) / 32768f) - 1f;

                // 1. Mechanical chrome lever CLUNK (0.00..0.11s)
                float clunk = 0f;
                if (sec < 0.11f)
                {
                    float cf = Mathf.Lerp(520f, 180f, sec / 0.11f);
                    clunkPhase += 2f * Mathf.PI * cf / sr;
                    clunk = Mathf.Sin(clunkPhase) * Mathf.Exp(-sec * 28f) * 0.55f;
                }

                // 2. Swirling resonant water vortex WHOOOSH (sweeps from 1350 Hz down to 260 Hz!)
                float centerHz = Mathf.Lerp(1350f, 260f, t * t) + Mathf.Sin(sec * 18f) * 140f;
                float r = Mathf.Exp(-Mathf.PI * 320f / sr);
                float c = -(r * r);
                float b = 2f * r * Mathf.Cos(2f * Mathf.PI * Mathf.Clamp(centerHz, 120f, 4000f) / sr);
                float a = 1f - b - c;
                float whooshRaw = a * white + b * y1 + c * y2;
                y2 = y1;
                y1 = whooshRaw;

                float whooshEnv = Mathf.Clamp01(sec / 0.16f) * Mathf.Clamp01((1.80f - sec) / 0.25f);
                float swirlMod = 0.72f + 0.28f * Mathf.Sin(sec * 22f + t * 14f);
                float whoosh = whooshRaw * whooshEnv * swirlMod * 1.15f;

                // 3. Comical drain GLUG-GLUG-GLUG siphon finish (1.15..1.76s)
                float glug = 0f;
                if (sec > 1.12f && sec < 1.76f)
                {
                    float gt = (sec - 1.12f) / 0.64f;
                    float pulse = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(gt * Mathf.PI * 4.5f)), 2f);
                    float gf = Mathf.Lerp(170f, 440f, pulse) * (1f - gt * 0.25f);
                    glugPhase += 2f * Mathf.PI * gf / sr;
                    glug = Mathf.Sin(glugPhase) * pulse * (1f - gt * 0.4f) * 0.38f;
                }

                samples[i] = (float)Math.Tanh((clunk + whoosh + glug) * 1.25f) * 0.88f;
            }

            AudioClip clip = AudioClip.Create("ToiletFlushVortex_SFX", len, 1, sr, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
