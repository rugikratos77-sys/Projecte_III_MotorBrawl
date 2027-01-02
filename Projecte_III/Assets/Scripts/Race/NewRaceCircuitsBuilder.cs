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

            float halfW = RaceCircuitEngine.GetTrackHalfWidth(RaceMapType.DesertCanyon);
            BuildRibbonDeckAndCurbs(root, samples, RaceMapType.DesertCanyon, roadMat, sideMat, curbA, curbB, owned);
            BuildStartFinishGantry(root, samples, timberMat, curbA, curbB, owned, mats, halfW);
            BuildViaductPiersAndFloor(root, samples, sideMat, duneMat, -12.0f);

            // 14 Sculpted Layered Red-Rock Mesas around the desert canyon
            Vector3[] mesas =
            {
                new Vector3(  0f, -12f,   8f), new Vector3( 22f, -12f, -16f),
                new Vector3(-16f, -12f,  24f), new Vector3(-102f, -12f,  46f),
                new Vector3(-104f, -12f, -18f), new Vector3(-92f, -12f, -74f),
                new Vector3(106f, -12f,  42f), new Vector3(108f, -12f, -26f),
                new Vector3( 94f, -12f, -76f), new Vector3( 10f, -12f,  94f),
                new Vector3(-42f, -12f,  92f), new Vector3( 58f, -12f,  90f),
                new Vector3(  8f, -12f, -92f), new Vector3(-46f, -12f, -90f)
            };
            for (int i = 0; i < mesas.Length; i++)
            {
                float w = (i < 3) ? 13f : 22f;
                if (!IsClearOfTrack(samples, mesas[i], halfW + w * 0.65f + 8f))
                    continue;
                // Keep inner infield mesas below road deck level so aerial Race cameras never get blocked!
                float h = (i < 3) ? 10.5f : (14f + (i % 4) * 5.5f);
                GameObject m = new GameObject($"DesertMesa_{i}");
                m.transform.SetParent(root, false);
                m.transform.localPosition = mesas[i];
                CreateDeco(PrimitiveType.Cylinder, "Base", m.transform, new Vector3(0f, h * 0.35f, 0f), Quaternion.identity, new Vector3(w, h * 0.38f, w), mesaRedMat);
                CreateDeco(PrimitiveType.Cylinder, "Cap", m.transform, new Vector3(0f, h * 0.80f, 0f), Quaternion.identity, new Vector3(w * 0.72f, h * 0.22f, w * 0.72f), mesaCapMat);
            }

            // 2 Iconic Natural Sandstone Canyon Arches spanning cleanly high over the wide 22.4m track!
            BuildTrackSpanArch(root, samples[samples.Length / 2], "DesertCanyonArch_North", 14.5f, mesaRedMat, mesaCapMat, halfW);
            BuildTrackSpanArch(root, samples[samples.Length / 6], "DesertCanyonArch_East", 14.5f, mesaRedMat, mesaCapMat, halfW);

            // 20 Saguaro Cacti strictly clear of the wide track deck
            for (int c = 0; c < 20; c++)
            {
                RaceTrackSample s = samples[(c * 8 + 4) % samples.Length];
                float side = (c % 2 == 0) ? 1f : -1f;
                Vector3 pos = s.Position + s.Right * (side * (halfW + 13.5f));
                pos.y = -11.8f;
                if (!IsClearOfTrack(samples, pos, halfW + 8.0f))
                    continue;
                BuildSaguaroCactus(root, $"Cactus_{c}", pos, 1.35f + (c % 3) * 0.35f, cactusMat);
            }

            // F-259 / F-261: Well-spaced Western Boulder & ACME TNT Obstacle Course (9 iconic hazards on a huge 22.4m highway!)
            var obs = root.gameObject.AddComponent<RaceObstacleCourseBehaviour>();
            obs.Initialize(RaceMapType.DesertCanyon, samples, owned);

            Material tntRed = GetMat(mats, owned, "DesertTntRed", new Color(0.94f, 0.16f, 0.14f, 1f), 0.35f);
            Material tntBand = GetMat(mats, owned, "DesertTntBand", new Color(1.00f, 0.88f, 0.18f, 1f), 0.90f, unlit: true);
            Material tarMat = GetMat(mats, owned, "DesertTarSlick", new Color(0.11f, 0.10f, 0.12f, 1f), 0.82f);
            Material geyserGlow = GetMat(mats, owned, "DesertSandGeyser", new Color(1.00f, 0.66f, 0.18f, 1f), 0.92f, unlit: true);

            // 2 Giant Rolling Sandstone Boulders with huge passing lanes on either side!
            float[] boulderProgs = { 0.28f, 0.72f };
            for (int i = 0; i < boulderProgs.Length; i++)
            {
                GameObject bRoot = new GameObject($"DesertRollingBoulder_{i}");
                bRoot.transform.SetParent(root, false);
                GameObject rock = CreateDeco(PrimitiveType.Sphere, "BoulderMesh", bRoot.transform,
                    Vector3.zero, Quaternion.identity, new Vector3(4.0f, 3.8f, 4.0f), mesaRedMat);
                CreateDeco(PrimitiveType.Cube, "RockCragA", rock.transform,
                    new Vector3(0.28f, 0.22f, 0.18f), Quaternion.Euler(25f, 40f, 15f), Vector3.one * 0.68f, mesaCapMat);
                CreateDeco(PrimitiveType.Cube, "RockCragB", rock.transform,
                    new Vector3(-0.26f, -0.20f, -0.22f), Quaternion.Euler(55f, 12f, 40f), Vector3.one * 0.62f, sideMat);
                obs.AddRoller(bRoot.transform, rock.transform, boulderProgs[i], -0.044f,
                    (i % 2 == 0) ? -3.4f : 3.4f, 2.8f, 0.85f, i * 1.8f, 2.05f, 1.95f, 13.5f, 6.5f, bounceHop: true,
                    CartoonUITheme.HotOrange, CartoonUITheme.SunGold);
            }

            // 2 Compact Rotating Cactus Sweepers (leaving 6m clear bypass lanes on BOTH left & right!)
            int[] sweepIdx = { 46, 118 };
            for (int i = 0; i < sweepIdx.Length; i++)
            {
                RaceTrackSample s = samples[sweepIdx[i] % samples.Length];
                GameObject hub = new GameObject($"DesertCactusSweeper_{i}");
                hub.transform.SetParent(root, false);
                hub.transform.localPosition = s.Position;
                CreateDeco(PrimitiveType.Cylinder, "Pylon", hub.transform, new Vector3(0f, 1.0f, 0f), Quaternion.identity, new Vector3(1.8f, 1.0f, 1.8f), timberMat);
                GameObject piv = new GameObject("Pivot");
                piv.transform.SetParent(hub.transform, false);
                piv.transform.localPosition = new Vector3(0f, 1.35f, 0f);
                CreateDeco(PrimitiveType.Cylinder, "Beam", piv.transform, Vector3.zero, Quaternion.Euler(90f, 0f, 0f), new Vector3(1.0f, 5.0f, 1.0f), cactusMat);
                CreateDeco(PrimitiveType.Sphere, "SpikyEndA", piv.transform, new Vector3(0f, 0f, 4.9f), Quaternion.identity, Vector3.one * 1.5f, curbA);
                CreateDeco(PrimitiveType.Sphere, "SpikyEndB", piv.transform, new Vector3(0f, 0f, -4.9f), Quaternion.identity, Vector3.one * 1.5f, curbA);
                obs.AddSweeper(piv.transform, s.Position, 5.2f, (i % 2 == 0 ? 1f : -1f) * 76f, i * 70f, 13.0f, 6.0f, CartoonUITheme.HotOrange, CartoonUITheme.SunGold);
            }

            // 2 Well-Spaced ACME TNT Explosive Crates!
            int[] tntIdx = { 24, 92 };
            for (int i = 0; i < tntIdx.Length; i++)
            {
                RaceTrackSample s = samples[tntIdx[i] % samples.Length];
                Vector3 wp = s.Position + s.Right * ((i % 2 == 0) ? -4.8f : 4.8f);
                GameObject crate = new GameObject($"DesertAcmeTnt_{i}");
                crate.transform.SetParent(root, false);
                crate.transform.localPosition = wp;
                CreateDeco(PrimitiveType.Cube, "Box", crate.transform, new Vector3(0f, 1.10f, 0f), Quaternion.identity, Vector3.one * 2.2f, tntRed);
                CreateDeco(PrimitiveType.Cube, "Band", crate.transform, new Vector3(0f, 1.10f, 0f), Quaternion.identity, new Vector3(2.32f, 0.52f, 2.32f), tntBand);
                obs.AddTntCrate(crate, wp, 2.25f);
            }

            // 2 Desert Sand-Geyser Launch Vents + 1 Wide Tar Oil Slick!
            int[] geyserIdx = { 66, 136 };
            for (int i = 0; i < geyserIdx.Length; i++)
            {
                RaceTrackSample s = samples[geyserIdx[i] % samples.Length];
                Vector3 wp = s.Position + s.Right * ((i % 2 == 0) ? 4.4f : -4.4f);
                GameObject g = new GameObject($"DesertSandGeyser_{i}");
                g.transform.SetParent(root, false);
                g.transform.localPosition = wp;
                GameObject ring = CreateDeco(PrimitiveType.Cylinder, "Rim", g.transform, new Vector3(0f, 0.10f, 0f), Quaternion.identity, new Vector3(4.4f, 0.10f, 4.4f), geyserGlow);
                GameObject plume = CreateDeco(PrimitiveType.Cylinder, "SandPlume", g.transform, new Vector3(0f, -0.4f, 0f), Quaternion.identity, new Vector3(2.8f, 2.5f, 2.8f), duneMat);
                obs.AddPopUpLauncher(plume.transform, ring.transform, wp, 2.35f, -0.4f, 3.0f, 4.4f, i * 1.4f, 13.0f, 6.0f, CartoonUITheme.HotOrange, CartoonUITheme.SunGold);
            }

            RaceTrackSample tarSample = samples[104 % samples.Length];
            Vector3 tarPos = tarSample.Position - tarSample.Right * 3.8f;
            CreateDeco(PrimitiveType.Cylinder, "DesertTarSlick_0", root, tarPos + Vector3.up * 0.06f, Quaternion.identity, new Vector3(7.4f, 0.05f, 7.4f), tarMat);
            obs.AddSlipZone(tarPos, 3.8f, 0.58f);

            // F-271: 3 Glowing Western Super-Boost Strips on thrilling racing lines (total <= 12 uncluttered!)
            Material desertBoostGold = GetMat(mats, owned, "DesertBoostGold", new Color(1.00f, 0.86f, 0.14f, 1f), 0.95f, unlit: true);
            int[] desertBoostIdx = { 16, 62, 124 };
            for (int i = 0; i < desertBoostIdx.Length; i++)
            {
                RaceTrackSample bs = samples[desertBoostIdx[i] % samples.Length];
                Vector3 bPos = bs.Position + bs.Right * ((i % 2 == 0) ? 4.4f : -4.4f);
                GameObject pad = CreateDeco(PrimitiveType.Cube, $"DesertSuperBoost_{i}", root,
                    bPos + Vector3.up * 0.06f, Quaternion.LookRotation(bs.Forward, Vector3.up), new Vector3(3.8f, 0.06f, 6.6f), desertBoostGold);
                CreateDeco(PrimitiveType.Cube, "BoostStripe", pad.transform,
                    new Vector3(0f, 0.55f, 0f), Quaternion.identity, new Vector3(0.55f, 0.30f, 0.78f), geyserGlow);
                obs.AddTrollTurbo(bPos, bs.Forward, 3.2f, 38.0f);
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

            float halfW = RaceCircuitEngine.GetTrackHalfWidth(RaceMapType.SnowCircuit);
            BuildRibbonDeckAndCurbs(root, samples, RaceMapType.SnowCircuit, roadMat, sideMat, curbA, curbB, owned);
            BuildStartFinishGantry(root, samples, woodMat, skiRedMat, curbB, owned, mats, halfW);
            BuildViaductPiersAndFloor(root, samples, sideMat, snowFloorMat, -12.0f);

            // Shimmering Frozen Glacial Lake beneath the Eastern loop
            CreateDeco(PrimitiveType.Cylinder, "AlpineFrozenLake", root, new Vector3(44f, -11.6f, -18f), Quaternion.identity, new Vector3(62f, 0.4f, 54f), lakeMat);

            // F-244 / F-261: Cozy Mountain Ski Chalets strictly placed far outside the wide 22.4m road perimeter!
            Vector3[] chalets =
            {
                new Vector3(-24f, -12f, -14f),
                new Vector3(-110f, -12f,  26f),
                new Vector3(-108f, -12f, -32f),
                new Vector3(110f, -12f,  42f),
                new Vector3(112f, -12f, -24f),
                new Vector3(  2f, -12f,  92f)
            };
            for (int c = 0; c < chalets.Length; c++)
            {
                if (!IsClearOfTrack(samples, chalets[c], halfW + 16.0f))
                    continue;
                GameObject ch = new GameObject($"AlpineChalet_{c}");
                ch.transform.SetParent(root, false);
                ch.transform.localPosition = chalets[c];
                ch.transform.localRotation = Quaternion.Euler(0f, c * 42f, 0f);
                CreateDeco(PrimitiveType.Cube, "Walls", ch.transform, new Vector3(0f, 3.6f, 0f), Quaternion.identity, new Vector3(11.5f, 7.2f, 9.5f), woodMat);
                CreateDeco(PrimitiveType.Cube, "SnowRoof", ch.transform, new Vector3(0f, 8.2f, 0f), Quaternion.identity, new Vector3(13.2f, 2.2f, 11.2f), curbB);
                CreateDeco(PrimitiveType.Cube, "WindowGlow", ch.transform, new Vector3(0f, 3.8f, -4.85f), Quaternion.identity, new Vector3(4.2f, 2.8f, 0.35f), warmWinMat);
            }

            // 32 Snow-Capped Evergreen Pine Trees strictly clear of BOTH the wide track deck AND the frozen glacial lake!
            for (int p = 0; p < 32; p++)
            {
                RaceTrackSample s = samples[(p * 5 + 2) % samples.Length];
                float side = (p % 2 == 0) ? 1f : -1f;
                Vector3 pos = s.Position + s.Right * (side * (halfW + 13.5f + (p % 3) * 4.5f));
                pos.y = -11.8f;
                if (Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(44f, -18f)) < 32f)
                    continue;
                if (!IsClearOfTrack(samples, pos, halfW + 9.0f))
                    continue;
                GameObject pine = new GameObject($"AlpinePine_{p}");
                pine.transform.SetParent(root, false);
                pine.transform.localPosition = pos;
                CreateDeco(PrimitiveType.Cylinder, "Trunk", pine.transform, new Vector3(0f, 2.0f, 0f), Quaternion.identity, new Vector3(1.0f, 2.0f, 1.0f), woodMat);
                CreateDeco(PrimitiveType.Cylinder, "Bough1", pine.transform, new Vector3(0f, 4.8f, 0f), Quaternion.identity, new Vector3(5.6f, 1.8f, 5.6f), pineMat);
                CreateDeco(PrimitiveType.Cylinder, "Bough2", pine.transform, new Vector3(0f, 7.6f, 0f), Quaternion.identity, new Vector3(4.0f, 1.6f, 4.0f), pineMat);
                CreateDeco(PrimitiveType.Cylinder, "SnowTip", pine.transform, new Vector3(0f, 9.8f, 0f), Quaternion.identity, new Vector3(2.5f, 1.2f, 2.5f), curbB);
            }

            // F-259 / F-261: Playable, Wide Alpine Snow Pass Obstacle Course (9 iconic hazards on a huge 22.4m road!)
            var obs = root.gameObject.AddComponent<RaceObstacleCourseBehaviour>();
            obs.Initialize(RaceMapType.SnowCircuit, samples, owned);

            Material blackIceMat = GetMat(mats, owned, "AlpineBlackIce", new Color(0.54f, 0.90f, 1.00f, 1f), 0.92f);
            Material carrotMat = GetMat(mats, owned, "AlpineCarrot", new Color(0.98f, 0.48f, 0.08f, 1f), 0.32f);
            Material hatBlackMat = GetMat(mats, owned, "AlpineSnowmanHat", new Color(0.12f, 0.13f, 0.18f, 1f), 0.30f);
            Material cryoGlow = GetMat(mats, owned, "AlpineCryoGlow", new Color(0.24f, 0.94f, 1.00f, 1f), 0.95f, unlit: true);

            // 2 Giant Avalanche Snowballs with massive passing room!
            float[] snowProgs = { 0.26f, 0.74f };
            for (int i = 0; i < snowProgs.Length; i++)
            {
                GameObject sb = new GameObject($"AlpineAvalancheSnowball_{i}");
                sb.transform.SetParent(root, false);
                GameObject ball = CreateDeco(PrimitiveType.Sphere, "SnowSphere", sb.transform,
                    Vector3.zero, Quaternion.identity, Vector3.one * 4.4f, curbB);
                CreateDeco(PrimitiveType.Cylinder, "IceSwirl", ball.transform,
                    Vector3.zero, Quaternion.identity, new Vector3(1.03f, 0.16f, 1.03f), curbA);
                obs.AddRoller(sb.transform, ball.transform, snowProgs[i], -0.046f,
                    (i % 2 == 0) ? 3.5f : -3.5f, 2.8f, 0.88f, i * 1.6f, 2.25f, 2.20f, 13.5f, 6.5f, bounceHop: true,
                    new Color(0.55f, 0.94f, 1.0f, 1f), Color.white);
            }

            // 2 Compact Rotating Frozen-Log Ski Sweepers (6m open bypass lanes on both sides!)
            int[] logIdx = { 48, 118 };
            for (int i = 0; i < logIdx.Length; i++)
            {
                RaceTrackSample s = samples[logIdx[i] % samples.Length];
                GameObject hub = new GameObject($"AlpineSkiSweeper_{i}");
                hub.transform.SetParent(root, false);
                hub.transform.localPosition = s.Position;
                CreateDeco(PrimitiveType.Cylinder, "Post", hub.transform, new Vector3(0f, 1.0f, 0f), Quaternion.identity, new Vector3(1.9f, 1.0f, 1.9f), skiRedMat);
                GameObject piv = new GameObject("Pivot");
                piv.transform.SetParent(hub.transform, false);
                piv.transform.localPosition = new Vector3(0f, 1.35f, 0f);
                CreateDeco(PrimitiveType.Cylinder, "FrozenLog", piv.transform, Vector3.zero, Quaternion.Euler(90f, 0f, 0f), new Vector3(1.05f, 5.0f, 1.05f), woodMat);
                CreateDeco(PrimitiveType.Sphere, "SnowCapA", piv.transform, new Vector3(0f, 0f, 4.9f), Quaternion.identity, Vector3.one * 1.55f, curbB);
                CreateDeco(PrimitiveType.Sphere, "SnowCapB", piv.transform, new Vector3(0f, 0f, -4.9f), Quaternion.identity, Vector3.one * 1.55f, curbB);
                obs.AddSweeper(piv.transform, s.Position, 5.2f, (i % 2 == 0 ? 1f : -1f) * 78f, i * 80f, 13.0f, 6.0f, new Color(0.24f, 0.92f, 1.0f, 1f), Color.white);
            }

            // 2 Bouncy Carrot-Nose Cartoon Snowmen Bumpers offset wide on the flanks!
            int[] smIdx = { 26, 94 };
            for (int i = 0; i < smIdx.Length; i++)
            {
                RaceTrackSample s = samples[smIdx[i] % samples.Length];
                Vector3 wp = s.Position + s.Right * ((i % 2 == 0) ? -5.2f : 5.2f);
                GameObject sm = new GameObject($"AlpineSnowmanBumper_{i}");
                sm.transform.SetParent(root, false);
                sm.transform.localPosition = wp;
                sm.transform.localRotation = Quaternion.LookRotation(-s.Forward, Vector3.up);
                CreateDeco(PrimitiveType.Sphere, "Bottom", sm.transform, new Vector3(0f, 1.4f, 0f), Quaternion.identity, Vector3.one * 3.0f, curbB);
                CreateDeco(PrimitiveType.Sphere, "Head", sm.transform, new Vector3(0f, 3.2f, 0f), Quaternion.identity, Vector3.one * 2.0f, curbB);
                CreateDeco(PrimitiveType.Cylinder, "Scarf", sm.transform, new Vector3(0f, 2.45f, 0f), Quaternion.identity, new Vector3(2.1f, 0.24f, 2.1f), skiRedMat);
                CreateDeco(PrimitiveType.Cylinder, "CarrotNose", sm.transform, new Vector3(0f, 3.2f, 1.30f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.44f, 0.72f, 0.44f), carrotMat);
                CreateDeco(PrimitiveType.Cylinder, "TopHat", sm.transform, new Vector3(0f, 4.55f, 0f), Quaternion.identity, new Vector3(1.45f, 0.62f, 1.45f), hatBlackMat);
                obs.AddBumper(sm.transform, wp, 1.75f, 14.0f, 6.0f, Color.white, new Color(0.24f, 0.92f, 1.0f, 1f));
            }

            // 2 Controllable Black-Ice Rally Sheets + 1 Cryo-Geyser!
            int[] iceIdx = { 66, 138 };
            for (int i = 0; i < iceIdx.Length; i++)
            {
                RaceTrackSample s = samples[iceIdx[i] % samples.Length];
                Vector3 wp = s.Position + s.Right * ((i % 2 == 0) ? 3.8f : -3.8f);
                CreateDeco(PrimitiveType.Cylinder, $"AlpineBlackIceSheet_{i}", root, wp + Vector3.up * 0.06f, Quaternion.identity, new Vector3(8.2f, 0.05f, 8.2f), blackIceMat);
                obs.AddSlipZone(wp, 4.2f, 0.42f);
            }

            RaceTrackSample cryoS = samples[106 % samples.Length];
            Vector3 cryoPos = cryoS.Position - cryoS.Right * 4.2f;
            GameObject cg = new GameObject("AlpineCryoGeyser_0");
            cg.transform.SetParent(root, false);
            cg.transform.localPosition = cryoPos;
            GameObject cRing = CreateDeco(PrimitiveType.Cylinder, "Ring", cg.transform, new Vector3(0f, 0.10f, 0f), Quaternion.identity, new Vector3(4.4f, 0.10f, 4.4f), cryoGlow);
            GameObject cJet = CreateDeco(PrimitiveType.Cylinder, "FrostJet", cg.transform, new Vector3(0f, -0.4f, 0f), Quaternion.identity, new Vector3(2.6f, 2.6f, 2.6f), curbA);
            obs.AddPopUpLauncher(cJet.transform, cRing.transform, cryoPos, 2.35f, -0.4f, 3.2f, 4.4f, 0.8f, 13.5f, 5.5f, new Color(0.24f, 0.94f, 1.0f, 1f), Color.white);

            // F-271: 3 Glowing Alpine Ski-Jump Turbo Strips so Snow Pass feels blazingly fast & uncluttered (<= 12)!
            int[] snowBoostIdx = { 16, 74, 128 };
            for (int i = 0; i < snowBoostIdx.Length; i++)
            {
                RaceTrackSample bs = samples[snowBoostIdx[i] % samples.Length];
                Vector3 bPos = bs.Position + bs.Right * ((i % 2 == 0) ? 4.4f : -4.4f);
                GameObject pad = CreateDeco(PrimitiveType.Cube, $"AlpineSuperBoost_{i}", root,
                    bPos + Vector3.up * 0.06f, Quaternion.LookRotation(bs.Forward, Vector3.up), new Vector3(3.8f, 0.06f, 6.6f), cryoGlow);
                CreateDeco(PrimitiveType.Cube, "BoostStripe", pad.transform,
                    new Vector3(0f, 0.55f, 0f), Quaternion.identity, new Vector3(0.55f, 0.30f, 0.78f), warmWinMat);
                obs.AddTrollTurbo(bPos, bs.Forward, 3.2f, 38.0f);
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

            float halfW = RaceCircuitEngine.GetTrackHalfWidth(RaceMapType.NeonCircuit);
            BuildRibbonDeckAndCurbs(root, samples, RaceMapType.NeonCircuit, roadMat, sideMat, curbCyan, curbMag, owned);
            BuildStartFinishGantry(root, samples, sideMat, curbCyan, curbMag, owned, mats, halfW);
            BuildViaductPiersAndFloor(root, samples, sideMat, abyssMat, -13.0f);

            // Synthwave laser grid lines across the dark abyss floor below
            for (int g = -4; g <= 4; g++)
            {
                CreateDeco(PrimitiveType.Cube, $"SynthGridX_{g}", root, new Vector3(0f, -12.6f, g * 34f), Quaternion.identity, new Vector3(340f, 0.2f, 0.9f), curbMag);
                CreateDeco(PrimitiveType.Cube, $"SynthGridZ_{g}", root, new Vector3(g * 34f, -12.6f, 0f), Quaternion.identity, new Vector3(0.9f, 0.2f, 340f), curbCyan);
            }

            // 6 Giant Glowing Tron Neon Light-Arches arching directly over the wide 22.4m highway!
            int[] archIndices = { 18, 42, 66, 92, 118, 142 };
            Material[] archColors = { curbCyan, curbMag, neonGold };
            for (int a = 0; a < archIndices.Length; a++)
            {
                int idx = archIndices[a] % samples.Length;
                BuildTrackSpanArch(root, samples[idx], $"NeonLaserArch_{a}", 12.5f, sideMat, archColors[a % archColors.Length], halfW);
            }

            // 18 Glowing Cyber Skyline Monoliths strictly outside the wide speedway track!
            for (int t = 0; t < 18; t++)
            {
                float ang = (t * 20f + 5f) * Mathf.Deg2Rad;
                float dist = (t % 2 == 0) ? 114f : 132f;
                float h = 34f + (t % 4) * 10f;
                Vector3 pos = new Vector3(Mathf.Cos(ang) * dist, -13f + h * 0.5f, Mathf.Sin(ang) * dist);
                if (!IsClearOfTrack(samples, pos, halfW + 16f))
                    continue;
                GameObject tw = new GameObject($"NeonMonolith_{t}");
                tw.transform.SetParent(root, false);
                tw.transform.localPosition = pos;
                CreateDeco(PrimitiveType.Cube, "Body", tw.transform, Vector3.zero, Quaternion.identity, new Vector3(14f, h, 14f), towerMat);
                CreateDeco(PrimitiveType.Cube, "NeonTop", tw.transform, new Vector3(0f, h * 0.46f, 0f), Quaternion.identity, new Vector3(14.6f, 1.8f, 14.6f), archColors[t % archColors.Length]);
                CreateDeco(PrimitiveType.Cube, "NeonMid", tw.transform, new Vector3(0f, h * 0.14f, 0f), Quaternion.identity, new Vector3(14.5f, 1.4f, 14.5f), archColors[(t + 1) % archColors.Length]);
            }

            // F-259 / F-261: Playable, Wide Neon Speedway Obstacle Course (9 iconic hazards on a huge 22.4m road!)
            var obs = root.gameObject.AddComponent<RaceObstacleCourseBehaviour>();
            obs.Initialize(RaceMapType.NeonCircuit, samples, owned);

            // 2 Compact Rotating Synthwave Laser-Wiper Gates (6m clear bypass lanes on both left & right!)
            int[] laserIdx = { 44, 114 };
            for (int i = 0; i < laserIdx.Length; i++)
            {
                RaceTrackSample s = samples[laserIdx[i] % samples.Length];
                GameObject hub = new GameObject($"NeonLaserWiper_{i}");
                hub.transform.SetParent(root, false);
                hub.transform.localPosition = s.Position;
                CreateDeco(PrimitiveType.Cylinder, "Core", hub.transform, new Vector3(0f, 1.0f, 0f), Quaternion.identity, new Vector3(1.9f, 1.0f, 1.9f), sideMat);
                CreateDeco(PrimitiveType.Sphere, "Emitter", hub.transform, new Vector3(0f, 2.0f, 0f), Quaternion.identity, Vector3.one * 1.45f, neonGold);
                GameObject piv = new GameObject("LaserPivot");
                piv.transform.SetParent(hub.transform, false);
                piv.transform.localPosition = new Vector3(0f, 1.35f, 0f);
                Material beamMat = (i % 2 == 0) ? curbMag : curbCyan;
                CreateDeco(PrimitiveType.Cube, "LaserBeam", piv.transform, Vector3.zero, Quaternion.identity, new Vector3(0.68f, 0.68f, 10.4f), beamMat);
                obs.AddSweeper(piv.transform, s.Position, 5.2f, (i % 2 == 0 ? 1f : -1f) * 82f, i * 60f, 13.5f, 6.0f, new Color(1.0f, 0.2f, 0.8f, 1f), new Color(0.12f, 0.96f, 1.0f, 1f));
            }

            // 2 Pop-Up Hydraulic Cyber-Pistons with slow clear warning pulse!
            int[] pistIdx = { 68, 136 };
            for (int i = 0; i < pistIdx.Length; i++)
            {
                RaceTrackSample s = samples[pistIdx[i] % samples.Length];
                Vector3 wp = s.Position + s.Right * ((i % 2 == 0) ? -4.5f : 4.5f);
                GameObject p = new GameObject($"NeonCyberPiston_{i}");
                p.transform.SetParent(root, false);
                p.transform.localPosition = wp;
                GameObject ring = CreateDeco(PrimitiveType.Cylinder, "WarnPad", p.transform, new Vector3(0f, 0.10f, 0f), Quaternion.identity, new Vector3(4.5f, 0.10f, 4.5f), curbMag);
                GameObject shaft = CreateDeco(PrimitiveType.Cylinder, "PistonColumn", p.transform, new Vector3(0f, -0.4f, 0f), Quaternion.identity, new Vector3(3.1f, 2.4f, 3.1f), curbCyan);
                obs.AddPopUpLauncher(shaft.transform, ring.transform, wp, 2.35f, -0.4f, 3.1f, 4.2f, i * 1.3f, 13.5f, 6.0f, new Color(0.12f, 0.96f, 1.0f, 1f), new Color(1.0f, 0.2f, 0.8f, 1f));
            }

            // 3 Glowing Neon Pinball Bumpers spaced wide apart (1st visible on opening straight!)
            int[] nbIdx = { 12, 86, 126 };
            float[] nbLane = { 5.2f, -5.2f, 5.0f };
            for (int i = 0; i < nbIdx.Length; i++)
            {
                RaceTrackSample s = samples[nbIdx[i] % samples.Length];
                Vector3 wp = s.Position + s.Right * nbLane[i];
                GameObject bp = new GameObject($"NeonBumper_{i}");
                bp.transform.SetParent(root, false);
                bp.transform.localPosition = wp;
                CreateDeco(PrimitiveType.Cylinder, "Base", bp.transform, new Vector3(0f, 1.0f, 0f), Quaternion.identity, new Vector3(3.2f, 1.0f, 3.2f), sideMat);
                CreateDeco(PrimitiveType.Cylinder, "RingGlow", bp.transform, new Vector3(0f, 1.75f, 0f), Quaternion.identity, new Vector3(3.5f, 0.42f, 3.5f), (i % 2 == 0) ? curbCyan : curbMag);
                obs.AddBumper(bp.transform, wp, 1.80f, 14.5f, 6.0f, new Color(0.12f, 0.96f, 1.0f, 1f), CartoonUITheme.SunGold, usePinballBell: true);
            }

            // 2 Fun Forward-Angled Neon Turbo Boost Strips!
            int[] tbIdx = { 28, 98 };
            for (int i = 0; i < tbIdx.Length; i++)
            {
                RaceTrackSample s = samples[tbIdx[i] % samples.Length];
                Vector3 wp = s.Position + s.Right * ((i % 2 == 0) ? -4.4f : 4.4f);
                Vector3 boostDir = (s.Forward * 0.97f + s.Right * ((i % 2 == 0) ? 0.22f : -0.22f)).normalized;
                CreateDeco(PrimitiveType.Cube, $"NeonTrollTurbo_{i}", root,
                    wp + Vector3.up * 0.06f, Quaternion.LookRotation(boostDir, Vector3.up), new Vector3(3.6f, 0.06f, 6.4f), neonGold);
                obs.AddTrollTurbo(wp, boostDir, 3.0f, 33.0f);
            }
        }

        // =========================================================================
        // SHARED ZERO-LEAK RIBBON, CURB, GANTRY & SCENERY HELPERS
        // =========================================================================
        internal static void BuildRibbonDeckAndCurbs(
            Transform root,
            RaceTrackSample[] samples,
            RaceMapType mapType,
            Material roadMat,
            Material sideMat,
            Material curbMatA,
            Material curbMatB,
            List<Object> owned)
        {
            float halfW = RaceCircuitEngine.GetTrackHalfWidth(mapType);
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

        internal static void BuildStartFinishGantry(Transform root, RaceTrackSample[] samples, Material pillarMat, Material accentA, Material accentB, List<Object> owned, Dictionary<string, Material> mats, float halfWidth = RaceCircuitEngine.TrackHalfWidth)
        {
            RaceTrackSample start = samples[0];
            Quaternion rot = Quaternion.LookRotation(start.Forward, Vector3.up);
            GameObject gantry = new GameObject("RaceStartFinishGantry");
            gantry.transform.SetParent(root, false);
            gantry.transform.localPosition = start.Position;
            gantry.transform.localRotation = rot;

            float span = halfWidth + 1.4f;
            CreateDeco(PrimitiveType.Cube, "PillarL", gantry.transform, new Vector3(-span, 5.2f, 0f), Quaternion.identity, new Vector3(1.5f, 10.4f, 1.5f), pillarMat);
            CreateDeco(PrimitiveType.Cube, "PillarR", gantry.transform, new Vector3( span, 5.2f, 0f), Quaternion.identity, new Vector3(1.5f, 10.4f, 1.5f), pillarMat);
            CreateDeco(PrimitiveType.Cube, "Beam", gantry.transform, new Vector3(0f, 10.0f, 0f), Quaternion.identity, new Vector3(span * 2f + 2f, 1.8f, 1.6f), accentA);
            CreateDeco(PrimitiveType.Cube, "BannerStripe", gantry.transform, new Vector3(0f, 10.0f, -0.88f), Quaternion.identity, new Vector3(span * 1.7f, 0.85f, 0.15f), accentB);

            // Checkered Start/Finish floor strip sitting cleanly at y = +0.06f
            Material white = GetMat(mats, owned, "CheckeredWhite", Color.white, 0.2f);
            Material black = GetMat(mats, owned, "CheckeredBlack", new Color(0.10f, 0.11f, 0.14f, 1f), 0.2f);
            int cols = 12;
            float cellW = (halfWidth * 1.86f) / cols;
            for (int r = 0; r < 2; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    float lx = -halfWidth * 0.93f + (c + 0.5f) * cellW;
                    float lz = (r - 0.5f) * cellW;
                    CreateDeco(PrimitiveType.Cube, $"Check_{r}_{c}", gantry.transform,
                        new Vector3(lx, 0.055f, lz), Quaternion.identity,
                        new Vector3(cellW * 0.98f, 0.03f, cellW * 0.98f), ((r + c) % 2 == 0) ? white : black);
                }
            }
        }

        internal static void BuildTrackSpanArch(Transform root, RaceTrackSample sample, string name, float height, Material pillarMat, Material glowMat, float halfWidth = RaceCircuitEngine.TrackHalfWidth)
        {
            GameObject arch = new GameObject(name);
            arch.transform.SetParent(root, false);
            arch.transform.localPosition = sample.Position;
            arch.transform.localRotation = Quaternion.LookRotation(sample.Forward, Vector3.up);

            float span = halfWidth + 2.2f;
            CreateDeco(PrimitiveType.Cube, "LegL", arch.transform, new Vector3(-span, height * 0.5f - 2f, 0f), Quaternion.identity, new Vector3(2.2f, height + 4f, 2.6f), pillarMat);
            CreateDeco(PrimitiveType.Cube, "LegR", arch.transform, new Vector3( span, height * 0.5f - 2f, 0f), Quaternion.identity, new Vector3(2.2f, height + 4f, 2.6f), pillarMat);
            CreateDeco(PrimitiveType.Cube, "Span", arch.transform, new Vector3(0f, height, 0f), Quaternion.identity, new Vector3(span * 2f + 2.6f, 2.0f, 2.6f), glowMat);
        }

        internal static void BuildViaductPiersAndFloor(Transform root, RaceTrackSample[] samples, Material pierMat, Material floorMat, float floorY)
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

        internal static bool IsClearOfTrack(RaceTrackSample[] samples, Vector3 worldPos, float minClearanceXZ)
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

        internal static GameObject CreateDeco(PrimitiveType type, string name, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, Material mat)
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

        internal static Texture2D BuildThemedTarmacTexture(int size, Color roadA, Color roadB, Color dashColor, Color edgeColor)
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

        internal static Material CreateTexturedRoadMat(Texture2D tex, List<Object> owned, float smoothness)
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

        internal static Material GetMat(Dictionary<string, Material> cache, List<Object> owned, string key, Color col, float smoothness, bool unlit = false)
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
