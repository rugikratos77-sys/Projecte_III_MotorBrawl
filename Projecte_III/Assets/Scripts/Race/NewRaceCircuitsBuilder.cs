using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.Visuals;
using UnityEngine;

namespace MotorBrawl.Race
{
    /// <summary>
    /// F-238 (Pillar 2): Procedural 3D builder for 3 brand-new distinct playable Race Mode Circuits:
    /// 1) Desert Canyon (sun-baked red-rock mesas, canyon stone arches, saguaro cacti & western timber gantry)
    /// 2) Alpine Snow Pass (frost-dusted winter switchbacks, snow-capped pines, cozy mountain ski chalets & frozen lake)
    /// 3) Neon Night Speedway (retro '98 synthwave cyber-highway with glowing neon light-arches & twilight skyline towers)
    /// Every generated Mesh, Texture2D & Material is tracked in ownedAssets for guaranteed 0 leaked materials!
    /// </summary>
    public static class NewRaceCircuitsBuilder
    {
        public static void Build(
            RaceMapType mapType,
            Transform circuitRoot,
            RaceTrackSample[] samples,
            List<Object> ownedAssets,
            Dictionary<string, Material> cachedMats)
        {
            switch (mapType)
            {
                case RaceMapType.DesertCanyon:
                    BuildDesertCanyon(circuitRoot, samples, ownedAssets, cachedMats);
                    break;
                case RaceMapType.SnowCircuit:
                    BuildAlpineSnowPass(circuitRoot, samples, ownedAssets, cachedMats);
                    break;
                case RaceMapType.NeonCircuit:
                    BuildNeonSpeedway(circuitRoot, samples, ownedAssets, cachedMats);
                    break;
            }
        }

        // =========================================================================
        // 1. DESERT CANYON SPEEDWAY
        // =========================================================================
        private static void BuildDesertCanyon(Transform root, RaceTrackSample[] samples, List<Object> owned, Dictionary<string, Material> mats)
        {
            Texture2D tex = BuildThemedTarmacTexture(512,
                new Color(0.36f, 0.25f, 0.21f, 1f),
                new Color(0.42f, 0.29f, 0.23f, 1f),
                new Color(1.00f, 0.78f, 0.24f, 1f),
                new Color(0.96f, 0.90f, 0.78f, 1f));
            owned.Add(tex);
            Material roadMat = CreateTexturedRoadMat(tex, owned, 0.14f);
            Material sideMat = GetMat(mats, owned, "DesertSandstoneSide", new Color(0.84f, 0.46f, 0.24f, 1f), 0.16f);
            Material curbA = GetMat(mats, owned, "DesertCurbOrange", new Color(0.95f, 0.44f, 0.14f, 1f), 0.22f);
            Material curbB = GetMat(mats, owned, "DesertCurbCream", new Color(0.98f, 0.93f, 0.80f, 1f), 0.22f);
            Material duneMat = GetMat(mats, owned, "DesertDuneFloor", new Color(0.90f, 0.68f, 0.36f, 1f), 0.12f);
            Material mesaRedMat = GetMat(mats, owned, "DesertMesaRed", new Color(0.76f, 0.30f, 0.18f, 1f), 0.14f);
            Material mesaCapMat = GetMat(mats, owned, "DesertMesaCap", new Color(0.88f, 0.52f, 0.26f, 1f), 0.16f);
            Material cactusMat = GetMat(mats, owned, "DesertCactusGreen", new Color(0.24f, 0.62f, 0.26f, 1f), 0.20f);
            Material timberMat = GetMat(mats, owned, "DesertTimber", new Color(0.50f, 0.30f, 0.16f, 1f), 0.18f);

            BuildRibbonDeckAndCurbs(root, samples, RaceMapType.DesertCanyon, roadMat, sideMat, curbA, curbB, owned);
            BuildStartFinishGantry(root, samples, timberMat, curbA, curbB, owned, mats);
            BuildViaductPiersAndFloor(root, samples, sideMat, duneMat, -12.0f);

            // 14 Sculpted Layered Red-Rock Mesas around the desert canyon
            Vector3[] mesas =
            {
                new Vector3(  0f, -12f,   8f), new Vector3( 22f, -12f, -16f),
                new Vector3(-16f, -12f,  24f), new Vector3(-84f, -12f,  40f),
                new Vector3(-86f, -12f, -16f), new Vector3(-76f, -12f, -66f),
                new Vector3( 88f, -12f,  38f), new Vector3( 90f, -12f, -24f),
                new Vector3( 78f, -12f, -68f), new Vector3( 10f, -12f,  78f),
                new Vector3(-38f, -12f,  76f), new Vector3( 52f, -12f,  74f),
                new Vector3(  8f, -12f, -78f), new Vector3(-42f, -12f, -76f)
            };
            for (int i = 0; i < mesas.Length; i++)
            {
                float w = (i < 3) ? 13f : 22f;
                if (!IsClearOfTrack(samples, mesas[i], RaceCircuitEngine.TrackHalfWidth + w * 0.65f + 8f))
                    continue;
                // Keep inner infield mesas below road deck level so aerial Race cameras never get blocked!
                float h = (i < 3) ? 10.5f : (14f + (i % 4) * 5.5f);
                GameObject m = new GameObject($"DesertMesa_{i}");
                m.transform.SetParent(root, false);
                m.transform.localPosition = mesas[i];
                CreateDeco(PrimitiveType.Cylinder, "Base", m.transform, new Vector3(0f, h * 0.35f, 0f), Quaternion.identity, new Vector3(w, h * 0.38f, w), mesaRedMat);
                CreateDeco(PrimitiveType.Cylinder, "Cap", m.transform, new Vector3(0f, h * 0.80f, 0f), Quaternion.identity, new Vector3(w * 0.72f, h * 0.22f, w * 0.72f), mesaCapMat);
            }

            // 2 Iconic Natural Sandstone Canyon Arches spanning cleanly high over the track!
            BuildTrackSpanArch(root, samples[samples.Length / 2], "DesertCanyonArch_North", 13.5f, mesaRedMat, mesaCapMat);
            BuildTrackSpanArch(root, samples[samples.Length / 6], "DesertCanyonArch_East", 13.5f, mesaRedMat, mesaCapMat);

            // 20 Saguaro Cacti strictly clear of the track deck
            for (int c = 0; c < 20; c++)
            {
                RaceTrackSample s = samples[(c * 8 + 4) % samples.Length];
                float side = (c % 2 == 0) ? 1f : -1f;
                Vector3 pos = s.Position + s.Right * (side * (RaceCircuitEngine.TrackHalfWidth + 12.5f));
                pos.y = -11.8f;
                if (!IsClearOfTrack(samples, pos, RaceCircuitEngine.TrackHalfWidth + 7.5f))
                    continue;
                BuildSaguaroCactus(root, $"Cactus_{c}", pos, 1.35f + (c % 3) * 0.35f, cactusMat);
            }
        }

        private static void BuildSaguaroCactus(Transform parent, string name, Vector3 pos, float scale, Material mat)
        {
            GameObject c = new GameObject(name);
            c.transform.SetParent(parent, false);
            c.transform.localPosition = pos;
            c.transform.localScale = Vector3.one * scale;
            CreateDeco(PrimitiveType.Cylinder, "Trunk", c.transform, new Vector3(0f, 4.5f, 0f), Quaternion.identity, new Vector3(1.1f, 4.5f, 1.1f), mat);
            CreateDeco(PrimitiveType.Cylinder, "ArmL", c.transform, new Vector3(-1.3f, 5.2f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.75f, 1.0f, 0.75f), mat);
            CreateDeco(PrimitiveType.Cylinder, "ArmLUp", c.transform, new Vector3(-2.0f, 6.6f, 0f), Quaternion.identity, new Vector3(0.75f, 1.6f, 0.75f), mat);
            CreateDeco(PrimitiveType.Cylinder, "ArmR", c.transform, new Vector3(1.3f, 4.2f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.75f, 1.0f, 0.75f), mat);
            CreateDeco(PrimitiveType.Cylinder, "ArmRUp", c.transform, new Vector3(2.0f, 5.6f, 0f), Quaternion.identity, new Vector3(0.75f, 1.6f, 0.75f), mat);
        }

        // =========================================================================
        // 2. ALPINE SNOW PASS
        // =========================================================================
        private static void BuildAlpineSnowPass(Transform root, RaceTrackSample[] samples, List<Object> owned, Dictionary<string, Material> mats)
        {
            Texture2D tex = BuildThemedTarmacTexture(512,
                new Color(0.28f, 0.34f, 0.42f, 1f),
                new Color(0.38f, 0.46f, 0.56f, 1f),
                new Color(0.65f, 0.94f, 1.00f, 1f),
                new Color(0.95f, 0.98f, 1.00f, 1f));
            owned.Add(tex);
            Material roadMat = CreateTexturedRoadMat(tex, owned, 0.30f);
            Material sideMat = GetMat(mats, owned, "AlpineIceWall", new Color(0.74f, 0.88f, 0.98f, 1f), 0.35f);
            Material curbA = GetMat(mats, owned, "AlpineCurbCyan", new Color(0.16f, 0.76f, 0.98f, 1f), 0.35f);
            Material curbB = GetMat(mats, owned, "AlpineCurbSnow", new Color(0.97f, 0.99f, 1.00f, 1f), 0.25f);
            Material snowFloorMat = GetMat(mats, owned, "AlpineSnowFloor", new Color(0.92f, 0.96f, 1.00f, 1f), 0.22f);
            Material lakeMat = GetMat(mats, owned, "AlpineFrozenLake", new Color(0.34f, 0.76f, 0.96f, 1f), 0.65f);
            Material pineMat = GetMat(mats, owned, "AlpinePine", new Color(0.14f, 0.44f, 0.32f, 1f), 0.20f);
            Material woodMat = GetMat(mats, owned, "AlpineChaletWood", new Color(0.48f, 0.28f, 0.16f, 1f), 0.20f);
            Material warmWinMat = GetMat(mats, owned, "AlpineWarmWin", new Color(1.00f, 0.86f, 0.32f, 1f), 0.95f, unlit: true);
            Material skiRedMat = GetMat(mats, owned, "AlpineSkiRed", new Color(0.94f, 0.22f, 0.24f, 1f), 0.30f);

            BuildRibbonDeckAndCurbs(root, samples, RaceMapType.SnowCircuit, roadMat, sideMat, curbA, curbB, owned);
            BuildStartFinishGantry(root, samples, woodMat, skiRedMat, curbB, owned, mats);
            BuildViaductPiersAndFloor(root, samples, sideMat, snowFloorMat, -12.0f);

            // Shimmering Frozen Glacial Lake beneath the Eastern loop
            CreateDeco(PrimitiveType.Cylinder, "AlpineFrozenLake", root, new Vector3(44f, -11.6f, -18f), Quaternion.identity, new Vector3(62f, 0.4f, 54f), lakeMat);

            // F-244: Cozy Mountain Ski Chalets strictly placed far outside the road perimeter (with top roofs below track deck!)
            Vector3[] chalets =
            {
                new Vector3(-24f, -12f, -14f),
                new Vector3(-92f, -12f,  26f),
                new Vector3(-90f, -12f, -32f),
                new Vector3( 92f, -12f,  42f),
                new Vector3( 94f, -12f, -24f),
                new Vector3(  2f, -12f,  76f)
            };
            for (int c = 0; c < chalets.Length; c++)
            {
                if (!IsClearOfTrack(samples, chalets[c], RaceCircuitEngine.TrackHalfWidth + 16.0f))
                    continue;
                GameObject ch = new GameObject($"AlpineChalet_{c}");
                ch.transform.SetParent(root, false);
                ch.transform.localPosition = chalets[c];
                ch.transform.localRotation = Quaternion.Euler(0f, c * 42f, 0f);
                CreateDeco(PrimitiveType.Cube, "Walls", ch.transform, new Vector3(0f, 3.6f, 0f), Quaternion.identity, new Vector3(11.5f, 7.2f, 9.5f), woodMat);
                CreateDeco(PrimitiveType.Cube, "SnowRoof", ch.transform, new Vector3(0f, 8.2f, 0f), Quaternion.identity, new Vector3(13.2f, 2.2f, 11.2f), curbB);
                CreateDeco(PrimitiveType.Cube, "WindowGlow", ch.transform, new Vector3(0f, 3.8f, -4.85f), Quaternion.identity, new Vector3(4.2f, 2.8f, 0.35f), warmWinMat);
            }

            // 32 Snow-Capped Evergreen Pine Trees strictly clear of BOTH the track deck AND the frozen glacial lake!
            for (int p = 0; p < 32; p++)
            {
                RaceTrackSample s = samples[(p * 5 + 2) % samples.Length];
                float side = (p % 2 == 0) ? 1f : -1f;
                Vector3 pos = s.Position + s.Right * (side * (RaceCircuitEngine.TrackHalfWidth + 13.5f + (p % 3) * 4.5f));
                pos.y = -11.8f;
                // Keep the shimmering frozen glacial lake & the entire track surface 100% clear of pine trees!
                if (Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(44f, -18f)) < 32f)
                    continue;
                if (!IsClearOfTrack(samples, pos, RaceCircuitEngine.TrackHalfWidth + 9.0f))
                    continue;
                GameObject pine = new GameObject($"AlpinePine_{p}");
                pine.transform.SetParent(root, false);
                pine.transform.localPosition = pos;
                CreateDeco(PrimitiveType.Cylinder, "Trunk", pine.transform, new Vector3(0f, 2.0f, 0f), Quaternion.identity, new Vector3(1.0f, 2.0f, 1.0f), woodMat);
                CreateDeco(PrimitiveType.Cylinder, "Bough1", pine.transform, new Vector3(0f, 4.8f, 0f), Quaternion.identity, new Vector3(5.6f, 1.8f, 5.6f), pineMat);
                CreateDeco(PrimitiveType.Cylinder, "Bough2", pine.transform, new Vector3(0f, 7.6f, 0f), Quaternion.identity, new Vector3(4.0f, 1.6f, 4.0f), pineMat);
                CreateDeco(PrimitiveType.Cylinder, "SnowTip", pine.transform, new Vector3(0f, 9.8f, 0f), Quaternion.identity, new Vector3(2.5f, 1.2f, 2.5f), curbB);
            }
        }

        // =========================================================================
        // 3. NEON NIGHT SPEEDWAY
        // =========================================================================
        private static void BuildNeonSpeedway(Transform root, RaceTrackSample[] samples, List<Object> owned, Dictionary<string, Material> mats)
        {
            Texture2D tex = BuildThemedTarmacTexture(512,
                new Color(0.11f, 0.10f, 0.22f, 1f),
                new Color(0.15f, 0.13f, 0.28f, 1f),
                new Color(0.14f, 0.96f, 1.00f, 1f),
                new Color(1.00f, 0.22f, 0.80f, 1f));
            owned.Add(tex);
            Material roadMat = CreateTexturedRoadMat(tex, owned, 0.42f);
            Material sideMat = GetMat(mats, owned, "NeonDeckSide", new Color(0.14f, 0.12f, 0.28f, 1f), 0.30f);
            Material curbCyan = GetMat(mats, owned, "NeonCurbCyan", new Color(0.10f, 0.96f, 1.00f, 1f), 0.95f, unlit: true);
            Material curbMag = GetMat(mats, owned, "NeonCurbMagenta", new Color(1.00f, 0.18f, 0.78f, 1f), 0.95f, unlit: true);
            Material neonGold = GetMat(mats, owned, "NeonArchGold", new Color(1.00f, 0.86f, 0.14f, 1f), 0.95f, unlit: true);
            Material abyssMat = GetMat(mats, owned, "NeonAbyssFloor", new Color(0.05f, 0.04f, 0.12f, 1f), 0.15f);
            Material towerMat = GetMat(mats, owned, "NeonTowerDark", new Color(0.10f, 0.09f, 0.22f, 1f), 0.25f);

            BuildRibbonDeckAndCurbs(root, samples, RaceMapType.NeonCircuit, roadMat, sideMat, curbCyan, curbMag, owned);
            BuildStartFinishGantry(root, samples, sideMat, curbCyan, curbMag, owned, mats);
            BuildViaductPiersAndFloor(root, samples, sideMat, abyssMat, -13.0f);

            // Synthwave laser grid lines across the dark abyss floor below
            for (int g = -4; g <= 4; g++)
            {
                CreateDeco(PrimitiveType.Cube, $"SynthGridX_{g}", root, new Vector3(0f, -12.6f, g * 34f), Quaternion.identity, new Vector3(320f, 0.2f, 0.9f), curbMag);
                CreateDeco(PrimitiveType.Cube, $"SynthGridZ_{g}", root, new Vector3(g * 34f, -12.6f, 0f), Quaternion.identity, new Vector3(0.9f, 0.2f, 320f), curbCyan);
            }

            // 6 Giant Glowing Tron Neon Light-Arches arching directly over the highway!
            int[] archIndices = { 18, 42, 66, 92, 118, 142 };
            Material[] archColors = { curbCyan, curbMag, neonGold };
            for (int a = 0; a < archIndices.Length; a++)
            {
                int idx = archIndices[a] % samples.Length;
                BuildTrackSpanArch(root, samples[idx], $"NeonLaserArch_{a}", 11.5f, sideMat, archColors[a % archColors.Length]);
            }

            // 18 Glowing Cyber Skyline Monoliths strictly outside the speedway track!
            for (int t = 0; t < 18; t++)
            {
                float ang = (t * 20f + 5f) * Mathf.Deg2Rad;
                float dist = (t % 2 == 0) ? 98f : 116f;
                float h = 34f + (t % 4) * 10f;
                Vector3 pos = new Vector3(Mathf.Cos(ang) * dist, -13f + h * 0.5f, Mathf.Sin(ang) * dist);
                if (!IsClearOfTrack(samples, pos, RaceCircuitEngine.TrackHalfWidth + 16f))
                    continue;
                GameObject tw = new GameObject($"NeonMonolith_{t}");
                tw.transform.SetParent(root, false);
                tw.transform.localPosition = pos;
                CreateDeco(PrimitiveType.Cube, "Body", tw.transform, Vector3.zero, Quaternion.identity, new Vector3(14f, h, 14f), towerMat);
                CreateDeco(PrimitiveType.Cube, "NeonTop", tw.transform, new Vector3(0f, h * 0.46f, 0f), Quaternion.identity, new Vector3(14.6f, 1.8f, 14.6f), archColors[t % archColors.Length]);
                CreateDeco(PrimitiveType.Cube, "NeonMid", tw.transform, new Vector3(0f, h * 0.14f, 0f), Quaternion.identity, new Vector3(14.5f, 1.4f, 14.5f), archColors[(t + 1) % archColors.Length]);
            }
        }

        // =========================================================================
        // SHARED ZERO-LEAK RIBBON, CURB, GANTRY & SCENERY HELPERS
        // =========================================================================
        private static void BuildRibbonDeckAndCurbs(
            Transform root,
            RaceTrackSample[] samples,
            RaceMapType mapType,
            Material roadMat,
            Material sideMat,
            Material curbMatA,
            Material curbMatB,
            List<Object> owned)
        {
            float halfW = RaceCircuitEngine.TrackHalfWidth;
            float thick = RaceCircuitEngine.TrackDeckThickness;
            float totalLen = RaceCircuitEngine.GetTotalTrackLength(mapType);

            GameObject deck = new GameObject("RaceCircuitDeck");
            deck.transform.SetParent(root, false);
            deck.tag = "Road";

            Mesh deckMesh = BuildRibbonMesh(samples, halfW, thick, totalLen);
            owned.Add(deckMesh);
            deck.AddComponent<MeshFilter>().sharedMesh = deckMesh;
            deck.AddComponent<MeshRenderer>().sharedMaterials = new[] { roadMat, sideMat };
            MeshCollider mc = deck.AddComponent<MeshCollider>();
            mc.sharedMesh = deckMesh;
            mc.convex = false;

            // Seamless extruded 3D alternating racing curbs along left & right edges
            Mesh curbMesh = BuildCurbRibbonMesh(samples, halfW);
            owned.Add(curbMesh);
            GameObject curbs = new GameObject("RaceCircuitCurbs");
            curbs.transform.SetParent(root, false);
            curbs.AddComponent<MeshFilter>().sharedMesh = curbMesh;
            MeshRenderer cmr = curbs.AddComponent<MeshRenderer>();
            cmr.sharedMaterials = new[] { curbMatA, curbMatB };
            cmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static Mesh BuildRibbonMesh(RaceTrackSample[] samples, float halfWidth, float thickness, float totalLen)
        {
            int n = samples.Length;
            int ringCount = n + 1;
            int topVertCount = ringCount * 2;
            int sideVertCount = ringCount * 4;
            int botVertCount = ringCount * 2;

            Vector3[] verts = new Vector3[topVertCount + sideVertCount + botVertCount];
            Vector2[] uvs = new Vector2[verts.Length];

            int leftWallStart = topVertCount;
            int rightWallStart = leftWallStart + ringCount * 2;
            int botStart = topVertCount + sideVertCount;

            for (int i = 0; i < ringCount; i++)
            {
                RaceTrackSample s = samples[i % n];
                float vCoord = ((i == n) ? totalLen : s.DistanceFromStart) / 10.5f;

                Vector3 lTop = s.Position - s.Right * halfWidth;
                Vector3 rTop = s.Position + s.Right * halfWidth;
                Vector3 lBot = lTop + Vector3.down * thickness;
                Vector3 rBot = rTop + Vector3.down * thickness;

                verts[i * 2] = lTop; verts[i * 2 + 1] = rTop;
                uvs[i * 2] = new Vector2(0f, vCoord); uvs[i * 2 + 1] = new Vector2(1f, vCoord);

                verts[leftWallStart + i * 2] = lTop; verts[leftWallStart + i * 2 + 1] = lBot;
                uvs[leftWallStart + i * 2] = new Vector2(vCoord, 1f); uvs[leftWallStart + i * 2 + 1] = new Vector2(vCoord, 0f);

                verts[rightWallStart + i * 2] = rTop; verts[rightWallStart + i * 2 + 1] = rBot;
                uvs[rightWallStart + i * 2] = new Vector2(vCoord, 1f); uvs[rightWallStart + i * 2 + 1] = new Vector2(vCoord, 0f);

                verts[botStart + i * 2] = lBot; verts[botStart + i * 2 + 1] = rBot;
                uvs[botStart + i * 2] = new Vector2(0f, vCoord); uvs[botStart + i * 2 + 1] = new Vector2(1f, vCoord);
            }

            var topTris = new List<int>(n * 6);
            var sideTris = new List<int>(n * 18);
            for (int i = 0; i < n; i++)
            {
                int t0 = i * 2, t1 = t0 + 1, t2 = (i + 1) * 2, t3 = t2 + 1;
                topTris.Add(t0); topTris.Add(t2); topTris.Add(t1);
                topTris.Add(t1); topTris.Add(t2); topTris.Add(t3);

                int l0 = leftWallStart + i * 2, l1 = l0 + 1, l2 = leftWallStart + (i + 1) * 2, l3 = l2 + 1;
                sideTris.Add(l0); sideTris.Add(l1); sideTris.Add(l2);
                sideTris.Add(l2); sideTris.Add(l1); sideTris.Add(l3);

                int r0 = rightWallStart + i * 2, r1 = r0 + 1, r2 = rightWallStart + (i + 1) * 2, r3 = r2 + 1;
                sideTris.Add(r0); sideTris.Add(r2); sideTris.Add(r1);
                sideTris.Add(r1); sideTris.Add(r2); sideTris.Add(r3);

                int b0 = botStart + i * 2, b1 = b0 + 1, b2 = botStart + (i + 1) * 2, b3 = b2 + 1;
                sideTris.Add(b0); sideTris.Add(b1); sideTris.Add(b2);
                sideTris.Add(b1); sideTris.Add(b3); sideTris.Add(b2);
            }

            Mesh m = new Mesh { name = "ThemedRaceRibbonMesh", subMeshCount = 2 };
            m.vertices = verts;
            m.uv = uvs;
            m.SetTriangles(topTris, 0);
            m.SetTriangles(sideTris, 1);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Mesh BuildCurbRibbonMesh(RaceTrackSample[] samples, float halfWidth)
        {
            int n = samples.Length;
            float innerOff = halfWidth - 0.85f;
            float outerOff = halfWidth + 0.08f;
            const float curbY = 0.12f;

            var verts = new List<Vector3>(n * 8);
            var trisA = new List<int>(n * 6);
            var trisB = new List<int>(n * 6);

            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < n; i++)
                {
                    RaceTrackSample a = samples[i];
                    RaceTrackSample b = samples[(i + 1) % n];

                    Vector3 aIn = a.Position + a.Right * (side * innerOff) + Vector3.up * curbY;
                    Vector3 aOut = a.Position + a.Right * (side * outerOff) + Vector3.up * curbY;
                    Vector3 bIn = b.Position + b.Right * (side * innerOff) + Vector3.up * curbY;
                    Vector3 bOut = b.Position + b.Right * (side * outerOff) + Vector3.up * curbY;

                    int v0 = verts.Count;
                    verts.Add(aIn); verts.Add(aOut); verts.Add(bIn); verts.Add(bOut);

                    var target = (i % 2 == 0) ? trisA : trisB;
                    if (side > 0)
                    {
                        target.Add(v0); target.Add(v0 + 2); target.Add(v0 + 1);
                        target.Add(v0 + 1); target.Add(v0 + 2); target.Add(v0 + 3);
                    }
                    else
                    {
                        target.Add(v0); target.Add(v0 + 1); target.Add(v0 + 2);
                        target.Add(v0 + 1); target.Add(v0 + 3); target.Add(v0 + 2);
                    }
                }
            }

            Mesh m = new Mesh { name = "ThemedRaceCurbsMesh", subMeshCount = 2 };
            m.SetVertices(verts);
            m.SetTriangles(trisA, 0);
            m.SetTriangles(trisB, 1);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static void BuildStartFinishGantry(Transform root, RaceTrackSample[] samples, Material pillarMat, Material accentA, Material accentB, List<Object> owned, Dictionary<string, Material> mats)
        {
            RaceTrackSample start = samples[0];
            Quaternion rot = Quaternion.LookRotation(start.Forward, Vector3.up);
            GameObject gantry = new GameObject("RaceStartFinishGantry");
            gantry.transform.SetParent(root, false);
            gantry.transform.localPosition = start.Position;
            gantry.transform.localRotation = rot;

            float span = RaceCircuitEngine.TrackHalfWidth + 1.4f;
            CreateDeco(PrimitiveType.Cube, "PillarL", gantry.transform, new Vector3(-span, 5.2f, 0f), Quaternion.identity, new Vector3(1.5f, 10.4f, 1.5f), pillarMat);
            CreateDeco(PrimitiveType.Cube, "PillarR", gantry.transform, new Vector3( span, 5.2f, 0f), Quaternion.identity, new Vector3(1.5f, 10.4f, 1.5f), pillarMat);
            CreateDeco(PrimitiveType.Cube, "Beam", gantry.transform, new Vector3(0f, 10.0f, 0f), Quaternion.identity, new Vector3(span * 2f + 2f, 1.8f, 1.6f), accentA);
            CreateDeco(PrimitiveType.Cube, "BannerStripe", gantry.transform, new Vector3(0f, 10.0f, -0.88f), Quaternion.identity, new Vector3(span * 1.7f, 0.85f, 0.15f), accentB);

            // Checkered Start/Finish floor strip sitting cleanly at y = +0.06f
            Material white = GetMat(mats, owned, "CheckeredWhite", Color.white, 0.2f);
            Material black = GetMat(mats, owned, "CheckeredBlack", new Color(0.10f, 0.11f, 0.14f, 1f), 0.2f);
            int cols = 10;
            float cellW = (RaceCircuitEngine.TrackHalfWidth * 1.86f) / cols;
            for (int r = 0; r < 2; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    float lx = -RaceCircuitEngine.TrackHalfWidth * 0.93f + (c + 0.5f) * cellW;
                    float lz = (r - 0.5f) * cellW;
                    CreateDeco(PrimitiveType.Cube, $"Check_{r}_{c}", gantry.transform,
                        new Vector3(lx, 0.055f, lz), Quaternion.identity,
                        new Vector3(cellW * 0.98f, 0.03f, cellW * 0.98f), ((r + c) % 2 == 0) ? white : black);
                }
            }
        }

        private static void BuildTrackSpanArch(Transform root, RaceTrackSample sample, string name, float height, Material pillarMat, Material glowMat)
        {
            GameObject arch = new GameObject(name);
            arch.transform.SetParent(root, false);
            arch.transform.localPosition = sample.Position;
            arch.transform.localRotation = Quaternion.LookRotation(sample.Forward, Vector3.up);

            float span = RaceCircuitEngine.TrackHalfWidth + 2.2f;
            CreateDeco(PrimitiveType.Cube, "LegL", arch.transform, new Vector3(-span, height * 0.5f - 2f, 0f), Quaternion.identity, new Vector3(2.2f, height + 4f, 2.6f), pillarMat);
            CreateDeco(PrimitiveType.Cube, "LegR", arch.transform, new Vector3( span, height * 0.5f - 2f, 0f), Quaternion.identity, new Vector3(2.2f, height + 4f, 2.6f), pillarMat);
            CreateDeco(PrimitiveType.Cube, "Span", arch.transform, new Vector3(0f, height, 0f), Quaternion.identity, new Vector3(span * 2f + 2.6f, 2.0f, 2.6f), glowMat);
        }

        private static void BuildViaductPiersAndFloor(Transform root, RaceTrackSample[] samples, Material pierMat, Material floorMat, float floorY)
        {
            CreateDeco(PrimitiveType.Cylinder, "CircuitValleyFloor", root, new Vector3(0f, floorY - 0.4f, 0f), Quaternion.identity, new Vector3(520f, 0.8f, 520f), floorMat);
            float pierH = Mathf.Abs(floorY) - RaceCircuitEngine.TrackDeckThickness;
            for (int i = 0; i < samples.Length; i += 10)
            {
                RaceTrackSample s = samples[i];
                CreateDeco(PrimitiveType.Cylinder, $"ViaductPier_{i}", root,
                    s.Position + Vector3.down * (RaceCircuitEngine.TrackDeckThickness + pierH * 0.5f),
                    Quaternion.identity, new Vector3(3.4f, pierH * 0.5f, 3.4f), pierMat);
            }
        }

        private static bool IsClearOfTrack(RaceTrackSample[] samples, Vector3 worldPos, float minClearanceXZ)
        {
            if (samples == null) return true;
            float minSqr = minClearanceXZ * minClearanceXZ;
            for (int i = 0; i < samples.Length; i++)
            {
                float dx = worldPos.x - samples[i].Position.x;
                float dz = worldPos.z - samples[i].Position.z;
                if (dx * dx + dz * dz < minSqr)
                    return false;
            }
            return true;
        }

        private static GameObject CreateDeco(PrimitiveType type, string name, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Collider c = go.GetComponent<Collider>();
            if (c != null) Object.Destroy(c);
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
            return go;
        }

        private static Texture2D BuildThemedTarmacTexture(int size, Color roadA, Color roadB, Color dashColor, Color edgeColor)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "ThemedCircuitTarmac", wrapMode = TextureWrapMode.Repeat };
            Color32[] px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = (float)y / size;
                bool dash = Mathf.Repeat(v * 2f, 1f) < 0.52f;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float speck = ((x * 37 + y * 91) & 31) / 31f;
                    Color c = Color.Lerp(roadA, roadB, speck * 0.55f);
                    if (u < 0.045f || u > 0.955f) c = edgeColor;
                    else if (dash && Mathf.Abs(u - 0.5f) < 0.018f) c = dashColor;
                    px[y * size + x] = (Color32)c;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        private static Material CreateTexturedRoadMat(Texture2D tex, List<Object> owned, float smoothness)
        {
            Shader s = Shader.Find("MotorBrawl/URP/WorldToonCel") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material m = new Material(s) { name = "MB_ThemedRaceRoadMat" };
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            else m.mainTexture = tex;
            m.color = Color.white;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            owned.Add(m);
            return m;
        }

        private static Material GetMat(Dictionary<string, Material> cache, List<Object> owned, string key, Color col, float smoothness, bool unlit = false)
        {
            if (cache.TryGetValue(key, out Material cached) && cached != null) return cached;
            Shader s = unlit
                ? (Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Standard"))
                : (Shader.Find("MotorBrawl/URP/WorldToonCel") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            Material m = new Material(s) { name = "MB_Race_" + key, color = col };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            cache[key] = m;
            owned.Add(m);
            return m;
        }
    }
}
