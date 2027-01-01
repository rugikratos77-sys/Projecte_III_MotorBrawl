using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.Visuals;
using UnityEngine;

namespace MotorBrawl.Race
{
    /// <summary>
    /// F-259: Procedural 3D builder for 3 brand-new completely absurd comedic obstacle-course Race Circuits:
    /// 1) Wipeout Carnival (giant swimming-pool game show with Big Red Bouncy Balls, Rotating Foam Sweeper Arms & Boxing-Glove Puncher Walls)
    /// 2) Kitchen Chaos (giant checkered kitchen counter with Rolling Pins, Pop-Up Toaster Traps, Sizzling Melting Butter Pads & Rolling Cheese Wheels)
    /// 3) Pinball Madness (giant retro neon arcade pinball playfield with Slapping Mechanical Flippers, Flashing Pop Bumpers & Roaming Chrome Steel Pinballs)
    /// Every Mesh, Texture2D, Material & synthesized AudioClip is tracked in ownedAssets for 0 leaked runtime assets.
    /// </summary>
    public static class AbsurdRaceCircuitsBuilder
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
                case RaceMapType.WipeoutCircuit:
                    BuildWipeoutCarnival(circuitRoot, samples, ownedAssets, cachedMats);
                    break;
                case RaceMapType.KitchenCircuit:
                    BuildKitchenChaos(circuitRoot, samples, ownedAssets, cachedMats);
                    break;
                case RaceMapType.PinballCircuit:
                    BuildPinballMadness(circuitRoot, samples, ownedAssets, cachedMats);
                    break;
            }
        }

        // =========================================================================
        // 1. WIPEOUT CARNIVAL (CIRCUIT WIPEOUT)
        // =========================================================================
        private static void BuildWipeoutCarnival(Transform root, RaceTrackSample[] samples, List<Object> owned, Dictionary<string, Material> mats)
        {
            Texture2D tex = NewRaceCircuitsBuilder.BuildThemedTarmacTexture(512,
                new Color(0.96f, 0.78f, 0.16f, 1f),
                new Color(0.99f, 0.85f, 0.24f, 1f),
                new Color(0.94f, 0.18f, 0.22f, 1f),
                new Color(0.99f, 0.99f, 1.00f, 1f));
            owned.Add(tex);
            Material roadMat = NewRaceCircuitsBuilder.CreateTexturedRoadMat(tex, owned, 0.34f);
            Material sideMat = NewRaceCircuitsBuilder.GetMat(mats, owned, "WipeoutInflatableBlue", new Color(0.10f, 0.44f, 0.92f, 1f), 0.32f);
            Material curbRed = NewRaceCircuitsBuilder.GetMat(mats, owned, "WipeoutRed", new Color(0.96f, 0.14f, 0.18f, 1f), 0.44f);
            Material curbWhite = NewRaceCircuitsBuilder.GetMat(mats, owned, "WipeoutWhite", new Color(0.99f, 0.99f, 1.00f, 1f), 0.32f);
            Material poolWater = NewRaceCircuitsBuilder.GetMat(mats, owned, "WipeoutPoolWater", new Color(0.08f, 0.68f, 0.96f, 1f), 0.62f);
            Material foamYellow = NewRaceCircuitsBuilder.GetMat(mats, owned, "WipeoutYellow", new Color(1.00f, 0.86f, 0.12f, 1f), 0.40f);
            Material steelMat = NewRaceCircuitsBuilder.GetMat(mats, owned, "WipeoutSteel", new Color(0.80f, 0.84f, 0.90f, 1f), 0.65f);
            Material beaconGlow = NewRaceCircuitsBuilder.GetMat(mats, owned, "WipeoutBeacon", new Color(1.00f, 0.92f, 0.16f, 1f), 0.95f, unlit: true);
            Material trampBlue = NewRaceCircuitsBuilder.GetMat(mats, owned, "WipeoutTrampBlue", new Color(0.12f, 0.86f, 1.00f, 1f), 0.92f, unlit: true);
            Material carnivalPink = NewRaceCircuitsBuilder.GetMat(mats, owned, "WipeoutPink", new Color(0.98f, 0.24f, 0.64f, 1f), 0.35f);

            NewRaceCircuitsBuilder.BuildRibbonDeckAndCurbs(root, samples, RaceMapType.WipeoutCircuit, roadMat, sideMat, curbRed, curbWhite, owned);
            NewRaceCircuitsBuilder.BuildStartFinishGantry(root, samples, sideMat, curbRed, foamYellow, owned, mats);
            NewRaceCircuitsBuilder.BuildViaductPiersAndFloor(root, samples, curbWhite, poolWater, -11.5f);

            var obs = root.gameObject.AddComponent<RaceObstacleCourseBehaviour>();
            obs.Initialize(RaceMapType.WipeoutCircuit, samples, owned);

            // 8 Iconic Giant Big Red Bouncy Balls bobbing right along the circuit (incl. right down the launch straight!)
            int[] ballSamples = { 10, 14, 22, 28, 76, 82, 122, 128 };
            float[] ballLanes = { 2.5f, -2.5f, -2.4f, 2.4f, 0.0f, 2.6f, -2.5f, 2.1f };
            for (int i = 0; i < ballSamples.Length; i++)
            {
                RaceTrackSample s = samples[ballSamples[i] % samples.Length];
                Vector3 wp = s.Position + s.Right * ballLanes[i] + Vector3.up * 2.1f;
                GameObject ball = NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Sphere, $"WipeoutBigRedBall_{i}", root,
                    wp, Quaternion.identity, Vector3.one * 4.2f, curbRed);
                NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Cylinder, "GlossStripe", ball.transform,
                    Vector3.zero, Quaternion.identity, new Vector3(1.03f, 0.14f, 1.03f), curbWhite);
                obs.AddBumper(ball.transform, wp, 2.15f, 25.0f, 11.5f, CartoonUITheme.HotCrimson, CartoonUITheme.SunGold, bobVertically: true, phase: i * 1.1f);
            }

            // 6 Classic Giant Rotating Red Foam Sweeper Arms (incl. visible just past Turn 1!)
            int[] sweepSamples = { 19, 42, 62, 98, 112, 140 };
            for (int i = 0; i < sweepSamples.Length; i++)
            {
                RaceTrackSample s = samples[sweepSamples[i] % samples.Length];
                Vector3 center = s.Position;
                GameObject hub = new GameObject($"WipeoutSweeper_{i}");
                hub.transform.SetParent(root, false);
                hub.transform.localPosition = center;
                NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Cylinder, "BasePodium", hub.transform,
                    new Vector3(0f, 0.85f, 0f), Quaternion.identity, new Vector3(2.4f, 0.85f, 2.4f), foamYellow);
                NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Sphere, "Cap", hub.transform,
                    new Vector3(0f, 1.85f, 0f), Quaternion.identity, new Vector3(1.9f, 1.2f, 1.9f), curbRed);

                GameObject pivot = new GameObject("ArmPivot");
                pivot.transform.SetParent(hub.transform, false);
                pivot.transform.localPosition = new Vector3(0f, 1.35f, 0f);
                NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Cylinder, "SweeperBeam", pivot.transform,
                    Vector3.zero, Quaternion.Euler(90f, 0f, 0f), new Vector3(1.15f, 6.2f, 1.15f), curbRed);
                NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Sphere, "PadA", pivot.transform,
                    new Vector3(0f, 0f, 6.1f), Quaternion.identity, new Vector3(1.75f, 1.75f, 1.75f), foamYellow);
                NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Sphere, "PadB", pivot.transform,
                    new Vector3(0f, 0f, -6.1f), Quaternion.identity, new Vector3(1.75f, 1.75f, 1.75f), foamYellow);

                float dir = (i % 2 == 0) ? 1f : -1f;
                obs.AddSweeper(pivot.transform, center, 6.4f, dir * 112f, i * 65f, 24.0f, 9.5f, CartoonUITheme.HotCrimson, CartoonUITheme.SunGold);
            }

            // 7 Giant Red Boxing-Glove Puncher Walls along the curbs (starting right on the opening straight!)
            int[] punchSamples = { 8, 16, 35, 54, 88, 106, 134 };
            for (int i = 0; i < punchSamples.Length; i++)
            {
                RaceTrackSample s = samples[punchSamples[i] % samples.Length];
                float side = (i % 2 == 0) ? 1f : -1f;
                Vector3 anchor = s.Position + s.Right * (side * (RaceCircuitEngine.TrackHalfWidth + 0.55f));
                Vector3 punchDir = -s.Right * side;

                GameObject wall = new GameObject($"WipeoutPunchWall_{i}");
                wall.transform.SetParent(root, false);
                wall.transform.localPosition = anchor;
                wall.transform.localRotation = Quaternion.LookRotation(punchDir, Vector3.up);
                NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Cube, "Housing", wall.transform,
                    new Vector3(0f, 2.2f, -1.2f), Quaternion.identity, new Vector3(4.2f, 4.4f, 2.2f), sideMat);
                GameObject beacon = NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Sphere, "WarningBeacon", wall.transform,
                    new Vector3(0f, 4.9f, -1.2f), Quaternion.identity, Vector3.one * 1.3f, beaconGlow);

                GameObject glove = new GameObject($"BoxingGlove_{i}");
                glove.transform.SetParent(root, false);
                glove.transform.localPosition = anchor + Vector3.up * 1.45f;
                glove.transform.localRotation = Quaternion.LookRotation(punchDir, Vector3.up);
                NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Cylinder, "SpringShaft", glove.transform,
                    new Vector3(0f, 0f, -3.5f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.75f, 3.5f, 0.75f), steelMat);
                NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Sphere, "GloveFist", glove.transform,
                    new Vector3(0f, 0f, 0.35f), Quaternion.identity, new Vector3(2.8f, 2.5f, 3.1f), curbRed);
                NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Sphere, "GloveThumb", glove.transform,
                    new Vector3(1.1f, 0.5f, -0.3f), Quaternion.identity, new Vector3(1.2f, 1.1f, 1.3f), curbRed);
                NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Cylinder, "GloveCuff", glove.transform,
                    new Vector3(0f, 0f, -1.1f), Quaternion.Euler(90f, 0f, 0f), new Vector3(2.1f, 0.55f, 2.1f), curbWhite);

                obs.AddPunchWall(glove.transform, beacon.transform, anchor, punchDir, side, 3.6f, i * 0.68f, 9.2f, 27.0f, 10.5f);
            }

            // 4 Bouncy Trampoline Launch Pads!
            int[] trampSamples = { 48, 70, 118, 146 };
            for (int i = 0; i < trampSamples.Length; i++)
            {
                RaceTrackSample s = samples[trampSamples[i] % samples.Length];
                Vector3 wp = s.Position + s.Right * ((i % 2 == 0) ? -2.2f : 2.2f);
                GameObject tr = new GameObject($"WipeoutTrampoline_{i}");
                tr.transform.SetParent(root, false);
                tr.transform.localPosition = wp;
                GameObject ring = NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Cylinder, "Frame", tr.transform,
                    new Vector3(0f, 0.14f, 0f), Quaternion.identity, new Vector3(5.0f, 0.14f, 5.0f), foamYellow);
                GameObject mat = NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Cylinder, "BounceMat", tr.transform,
                    new Vector3(0f, 0.24f, 0f), Quaternion.identity, new Vector3(4.1f, 0.10f, 4.1f), trampBlue);
                obs.AddPopUpLauncher(mat.transform, ring.transform, wp, 2.6f, 0.24f, 1.85f, 3.2f, i * 0.85f, 18.5f, 8.5f, CartoonUITheme.SunGold, CartoonUITheme.HotCrimson);
            }

            // Floating Carnival Inflatable Props, Pool Floats & Circus Tents in the Pool Lagoon (strictly clear of track!)
            Vector3[] poolFloats =
            {
                new Vector3( 22f, -10.8f, -26f), new Vector3(-24f, -10.8f, -26f),
                new Vector3( 30f, -10.8f,   8f), new Vector3(-32f, -10.8f,   6f),
                new Vector3( 14f, -10.8f, -72f), new Vector3(-18f, -10.8f, -72f)
            };
            for (int i = 0; i < poolFloats.Length; i++)
            {
                if (!NewRaceCircuitsBuilder.IsClearOfTrack(samples, poolFloats[i], RaceCircuitEngine.TrackHalfWidth + 6.5f))
                    continue;
                NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Cylinder, $"WipeoutPoolRing_{i}", root,
                    poolFloats[i], Quaternion.identity, new Vector3(9.5f, 0.9f, 9.5f), (i % 2 == 0) ? carnivalPink : foamYellow);
                NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Cylinder, $"WipeoutPoolHole_{i}", root,
                    poolFloats[i] + Vector3.up * 0.25f, Quaternion.identity, new Vector3(4.6f, 0.95f, 4.6f), poolWater);
            }
            Vector3[] tents =
            {
                new Vector3(0f, -11.5f, -4f), new Vector3(-92f, -11.5f, 22f),
                new Vector3(92f, -11.5f, 26f), new Vector3(0f, -11.5f, 86f),
                new Vector3(-86f, -11.5f, -52f), new Vector3(88f, -11.5f, -54f)
            };
            for (int i = 0; i < tents.Length; i++)
            {
                if (!NewRaceCircuitsBuilder.IsClearOfTrack(samples, tents[i], RaceCircuitEngine.TrackHalfWidth + 16f))
                    continue;
                GameObject tent = new GameObject($"WipeoutCarnivalTent_{i}");
                tent.transform.SetParent(root, false);
                tent.transform.localPosition = tents[i];
                NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Cylinder, "FloatPad", tent.transform,
                    new Vector3(0f, 0.5f, 0f), Quaternion.identity, new Vector3(20f, 0.6f, 20f), curbWhite);
                NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Cylinder, "TentBody", tent.transform,
                    new Vector3(0f, 5.2f, 0f), Quaternion.identity, new Vector3(14f, 4.6f, 14f), (i % 2 == 0) ? curbRed : carnivalPink);
                NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Sphere, "BalloonTop", tent.transform,
                    new Vector3(0f, 11.2f, 0f), Quaternion.identity, new Vector3(11f, 6.5f, 11f), foamYellow);
            }
        }

        // =========================================================================
        // 2. KITCHEN CHAOS (CURSA DE CUINA)
        // =========================================================================
        private static void BuildKitchenChaos(Transform root, RaceTrackSample[] samples, List<Object> owned, Dictionary<string, Material> mats)
        {
            Texture2D tex = BuildCheckeredKitchenTexture(512);
            owned.Add(tex);
            Material roadMat = NewRaceCircuitsBuilder.CreateTexturedRoadMat(tex, owned, 0.36f);
            Material sideMat = NewRaceCircuitsBuilder.GetMat(mats, owned, "KitchenOakCounter", new Color(0.76f, 0.54f, 0.32f, 1f), 0.25f);
            Material curbRed = NewRaceCircuitsBuilder.GetMat(mats, owned, "KitchenCheckRed", new Color(0.92f, 0.20f, 0.22f, 1f), 0.30f);
            Material curbCream = NewRaceCircuitsBuilder.GetMat(mats, owned, "KitchenCream", new Color(0.99f, 0.96f, 0.88f, 1f), 0.26f);
            Material floorTile = NewRaceCircuitsBuilder.GetMat(mats, owned, "KitchenFloor", new Color(0.84f, 0.88f, 0.90f, 1f), 0.30f);
            Material woodPinMat = NewRaceCircuitsBuilder.GetMat(mats, owned, "KitchenWoodPin", new Color(0.82f, 0.58f, 0.32f, 1f), 0.24f);
            Material handleRed = NewRaceCircuitsBuilder.GetMat(mats, owned, "KitchenPinHandle", new Color(0.92f, 0.22f, 0.20f, 1f), 0.38f);
            Material butterMat = NewRaceCircuitsBuilder.GetMat(mats, owned, "KitchenButter", new Color(1.00f, 0.90f, 0.34f, 1f), 0.65f);
            Material chromeMat = NewRaceCircuitsBuilder.GetMat(mats, owned, "KitchenChrome", new Color(0.86f, 0.90f, 0.94f, 1f), 0.82f);
            Material toastMat = NewRaceCircuitsBuilder.GetMat(mats, owned, "KitchenToast", new Color(0.86f, 0.56f, 0.22f, 1f), 0.16f);
            Material cheeseMat = NewRaceCircuitsBuilder.GetMat(mats, owned, "KitchenCheese", new Color(1.00f, 0.78f, 0.14f, 1f), 0.32f);
            Material coilGlow = NewRaceCircuitsBuilder.GetMat(mats, owned, "KitchenCoilGlow", new Color(1.00f, 0.42f, 0.08f, 1f), 0.95f, unlit: true);
            Material ketchupMat = NewRaceCircuitsBuilder.GetMat(mats, owned, "KitchenKetchup", new Color(0.88f, 0.12f, 0.12f, 1f), 0.45f);
            Material mustardMat = NewRaceCircuitsBuilder.GetMat(mats, owned, "KitchenMustard", new Color(0.98f, 0.78f, 0.12f, 1f), 0.45f);

            NewRaceCircuitsBuilder.BuildRibbonDeckAndCurbs(root, samples, RaceMapType.KitchenCircuit, roadMat, sideMat, curbRed, curbCream, owned);
            NewRaceCircuitsBuilder.BuildStartFinishGantry(root, samples, woodPinMat, curbRed, curbCream, owned, mats);
            NewRaceCircuitsBuilder.BuildViaductPiersAndFloor(root, samples, sideMat, floorTile, -11.5f);

            var obs = root.gameObject.AddComponent<RaceObstacleCourseBehaviour>();
            obs.Initialize(RaceMapType.KitchenCircuit, samples, owned);

            // 4 Giant Wooden Rolling Pins charging against traffic down the counter!
            float[] pinProgs = { 0.20f, 0.44f, 0.68f, 0.86f };
            for (int i = 0; i < pinProgs.Length; i++)
            {
                GameObject pinRoot = new GameObject($"KitchenRollingPin_{i}");
                pinRoot.transform.SetParent(root, false);
                GameObject spin = new GameObject("Spin");
                spin.transform.SetParent(pinRoot.transform, false);
                NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Cylinder, "Barrel", spin.transform,
                    Vector3.zero, Quaternion.Euler(0f, 0f, 90f), new Vector3(2.4f, 3.6f, 2.4f), woodPinMat);
                NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Cylinder, "HandleL", spin.transform,
                    new Vector3(-4.4f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(1.0f, 0.9f, 1.0f), handleRed);
                NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Cylinder, "HandleR", spin.transform,
                    new Vector3( 4.4f, 0f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(1.0f, 0.9f, 1.0f), handleRed);

                float laneOff = (i % 2 == 0) ? -2.2f : 2.2f;
                obs.AddRoller(pinRoot.transform, spin.transform, pinProgs[i], -0.052f, laneOff, 2.8f, 0.95f, i * 1.5f,
                    2.45f, 1.25f, 24.5f, 10.5f, bounceHop: false, CartoonUITheme.SunGold, CartoonUITheme.HotOrange);
            }

            // 4 Giant Rolling Swiss Cheese Wheels bouncing down the lanes!
            float[] cheeseProgs = { 0.14f, 0.36f, 0.58f, 0.80f };
            for (int i = 0; i < cheeseProgs.Length; i++)
            {
                GameObject chRoot = new GameObject($"KitchenCheeseWheel_{i}");
                chRoot.transform.SetParent(root, false);
                GameObject spin = new GameObject("Spin");
                spin.transform.SetParent(chRoot.transform, false);
                NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Cylinder, "Wheel", spin.transform,
                    Vector3.zero, Quaternion.Euler(0f, 0f, 90f), new Vector3(4.2f, 0.95f, 4.2f), cheeseMat);
                NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Cylinder, "Rind", spin.transform,
                    Vector3.zero, Quaternion.Euler(0f, 0f, 90f), new Vector3(4.32f, 0.72f, 4.32f), curbRed);

                obs.AddRoller(chRoot.transform, spin.transform, cheeseProgs[i], -0.068f, (i % 2 == 0) ? 2.8f : -2.8f, 2.1f, 1.3f, i * 2.0f,
                    2.15f, 2.15f, 21.5f, 9.5f, bounceHop: true, CartoonUITheme.SunGold, Color.white);
            }

            // 6 Giant Chrome Pop-Up Toaster Traps launching toasted bread & cars skyward with DING (1st right down opening straight!)
            int[] toasterSamples = { 9, 24, 50, 78, 108, 134 };
            for (int i = 0; i < toasterSamples.Length; i++)
            {
                RaceTrackSample s = samples[toasterSamples[i] % samples.Length];
                Vector3 wp = s.Position + s.Right * ((i % 2 == 0) ? -2.0f : 2.0f);
                GameObject tObj = new GameObject($"KitchenPopUpToaster_{i}");
                tObj.transform.SetParent(root, false);
                tObj.transform.localPosition = wp;
                tObj.transform.localRotation = Quaternion.LookRotation(s.Forward, Vector3.up);
                NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Cube, "ChromeSlot", tObj.transform,
                    new Vector3(0f, 0.12f, 0f), Quaternion.identity, new Vector3(4.8f, 0.24f, 4.2f), chromeMat);
                GameObject glow = NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Cube, "HeatingCoil", tObj.transform,
                    new Vector3(0f, 0.26f, 0f), Quaternion.identity, new Vector3(4.2f, 0.08f, 3.5f), coilGlow);
                GameObject toast = NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Cube, "GiantToastSlice", tObj.transform,
                    new Vector3(0f, -0.35f, 0f), Quaternion.identity, new Vector3(3.6f, 2.8f, 1.1f), toastMat);

                obs.AddPopUpLauncher(toast.transform, glow.transform, wp, 2.7f, -0.35f, 3.4f, 3.6f, i * 0.72f, 20.5f, 9.0f, CartoonUITheme.SunGold, CartoonUITheme.HotOrange, useToastAudio: true);
            }

            // 7 Sizzling Melting Butter Slip Pads (0.22x hilarious butter slide, 1st visible just ahead of Start/Finish!)
            int[] butterSamples = { 12, 18, 40, 64, 92, 118, 144 };
            for (int i = 0; i < butterSamples.Length; i++)
            {
                RaceTrackSample s = samples[butterSamples[i] % samples.Length];
                Vector3 wp = s.Position + s.Right * ((i % 2 == 0) ? 2.4f : -2.4f);
                GameObject pat = new GameObject($"KitchenButterSlip_{i}");
                pat.transform.SetParent(root, false);
                pat.transform.localPosition = wp;
                NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Cylinder, "MeltedPool", pat.transform,
                    new Vector3(0f, 0.06f, 0f), Quaternion.identity, new Vector3(7.4f, 0.05f, 7.4f), butterMat);
                NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Cube, "ButterPat", pat.transform,
                    new Vector3(0f, 0.26f, 0f), Quaternion.Euler(0f, 25f * i, 0f), new Vector3(2.4f, 0.42f, 2.4f), curbCream);
                obs.AddSlipZone(wp, 3.9f, 0.22f);
            }

            // Giant Kitchen Props (Ketchup, Mustard, Salt/Pepper, Coffee Mugs) around the floor below!
            Vector3[] props =
            {
                new Vector3(0f, -11.5f, 2f), new Vector3(26f, -11.5f, -24f), new Vector3(-26f, -11.5f, -24f),
                new Vector3(-92f, -11.5f, 28f), new Vector3(92f, -11.5f, 22f),
                new Vector3(-88f, -11.5f, -38f), new Vector3(88f, -11.5f, -44f), new Vector3(12f, -11.5f, 84f)
            };
            for (int i = 0; i < props.Length; i++)
            {
                if (!NewRaceCircuitsBuilder.IsClearOfTrack(samples, props[i], RaceCircuitEngine.TrackHalfWidth + 15f))
                    continue;
                GameObject b = new GameObject($"KitchenGiantBottle_{i}");
                b.transform.SetParent(root, false);
                b.transform.localPosition = props[i];
                Material bodyM = (i % 3 == 0) ? ketchupMat : ((i % 3 == 1) ? mustardMat : chromeMat);
                NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Cylinder, "Body", b.transform,
                    new Vector3(0f, 7.5f, 0f), Quaternion.identity, new Vector3(8.5f, 7.5f, 8.5f), bodyM);
                NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Cylinder, "Nozzle", b.transform,
                    new Vector3(0f, 16.2f, 0f), Quaternion.identity, new Vector3(2.4f, 2.2f, 2.4f), curbCream);
            }
        }

        // =========================================================================
        // 3. PINBALL MADNESS (CIRCUIT PINBALL)
        // =========================================================================
        private static void BuildPinballMadness(Transform root, RaceTrackSample[] samples, List<Object> owned, Dictionary<string, Material> mats)
        {
            Texture2D tex = NewRaceCircuitsBuilder.BuildThemedTarmacTexture(512,
                new Color(0.10f, 0.08f, 0.30f, 1f),
                new Color(0.16f, 0.11f, 0.42f, 1f),
                new Color(1.00f, 0.84f, 0.14f, 1f),
                new Color(0.14f, 0.96f, 1.00f, 1f));
            owned.Add(tex);
            Material roadMat = NewRaceCircuitsBuilder.CreateTexturedRoadMat(tex, owned, 0.52f);
            Material sideMat = NewRaceCircuitsBuilder.GetMat(mats, owned, "PinballRailGold", new Color(0.95f, 0.72f, 0.14f, 1f), 0.72f);
            Material curbCyan = NewRaceCircuitsBuilder.GetMat(mats, owned, "PinballCyan", new Color(0.12f, 0.96f, 1.00f, 1f), 0.95f, unlit: true);
            Material curbMag = NewRaceCircuitsBuilder.GetMat(mats, owned, "PinballMagenta", new Color(1.00f, 0.18f, 0.72f, 1f), 0.95f, unlit: true);
            Material neonGold = NewRaceCircuitsBuilder.GetMat(mats, owned, "PinballGoldGlow", new Color(1.00f, 0.88f, 0.16f, 1f), 0.95f, unlit: true);
            Material chromeBall = NewRaceCircuitsBuilder.GetMat(mats, owned, "PinballChrome", new Color(0.90f, 0.93f, 0.98f, 1f), 0.92f);
            Material bumperRed = NewRaceCircuitsBuilder.GetMat(mats, owned, "PinballBumperRed", new Color(0.98f, 0.16f, 0.24f, 1f), 0.55f);
            Material flipperYellow = NewRaceCircuitsBuilder.GetMat(mats, owned, "PinballFlipperYellow", new Color(1.00f, 0.82f, 0.10f, 1f), 0.45f);
            Material cabFloor = NewRaceCircuitsBuilder.GetMat(mats, owned, "PinballCabinetFloor", new Color(0.06f, 0.04f, 0.18f, 1f), 0.22f);
            Material cabWood = NewRaceCircuitsBuilder.GetMat(mats, owned, "PinballCabinetWood", new Color(0.14f, 0.08f, 0.28f, 1f), 0.30f);

            NewRaceCircuitsBuilder.BuildRibbonDeckAndCurbs(root, samples, RaceMapType.PinballCircuit, roadMat, sideMat, curbCyan, curbMag, owned);
            NewRaceCircuitsBuilder.BuildStartFinishGantry(root, samples, cabWood, neonGold, curbMag, owned, mats);
            NewRaceCircuitsBuilder.BuildViaductPiersAndFloor(root, samples, sideMat, cabFloor, -12.0f);

            var obs = root.gameObject.AddComponent<RaceObstacleCourseBehaviour>();
            obs.Initialize(RaceMapType.PinballCircuit, samples, owned);

            // 14 Flashing Arcade Mushroom Pop Bumpers in chaotic clusters along the circuit (first pair visible right ahead of Start!)
            int[] bumpSamples = { 9, 12, 18, 22, 26, 52, 56, 60, 88, 92, 96, 126, 130, 134 };
            float[] bumpLanes = { 2.8f, -2.8f, -3.0f, 2.8f, -0.4f, 2.9f, -2.9f, 0.3f, -3.1f, 3.0f, -0.2f, 2.8f, -2.8f, 0.4f };
            Material[] capMats = { bumperRed, curbCyan, curbMag };
            for (int i = 0; i < bumpSamples.Length; i++)
            {
                RaceTrackSample s = samples[bumpSamples[i] % samples.Length];
                Vector3 wp = s.Position + s.Right * bumpLanes[i];
                GameObject bp = new GameObject($"PinballPopBumper_{i}");
                bp.transform.SetParent(root, false);
                bp.transform.localPosition = wp;
                NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Cylinder, "Skirt", bp.transform,
                    new Vector3(0f, 0.28f, 0f), Quaternion.identity, new Vector3(3.7f, 0.28f, 3.7f), neonGold);
                NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Cylinder, "Stem", bp.transform,
                    new Vector3(0f, 1.0f, 0f), Quaternion.identity, new Vector3(2.3f, 0.72f, 2.3f), chromeBall);
                NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Cylinder, "Cap", bp.transform,
                    new Vector3(0f, 1.78f, 0f), Quaternion.identity, new Vector3(3.9f, 0.45f, 3.9f), capMats[i % capMats.Length]);
                NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Sphere, "StarLight", bp.transform,
                    new Vector3(0f, 2.28f, 0f), Quaternion.identity, new Vector3(1.5f, 0.55f, 1.5f), neonGold);

                obs.AddBumper(bp.transform, wp, 2.0f, 26.5f, 9.0f, CartoonUITheme.SunGold, new Color(0.14f, 0.96f, 1.0f, 1f), usePinballBell: true);
            }

            // 6 Giant Slapping Mechanical Pinball Flippers anchored along track curbs!
            int[] flipSamples = { 34, 44, 72, 108, 118, 144 };
            for (int i = 0; i < flipSamples.Length; i++)
            {
                RaceTrackSample s = samples[flipSamples[i] % samples.Length];
                float side = (i % 2 == 0) ? 1f : -1f;
                Vector3 anchor = s.Position + s.Right * (side * (RaceCircuitEngine.TrackHalfWidth - 0.65f));
                Vector3 inwardForward = (-s.Right * side * 0.78f + s.Forward * 0.62f).normalized;
                float restYaw = Mathf.Atan2(inwardForward.x, inwardForward.z) * Mathf.Rad2Deg;
                float snapDelta = side > 0f ? -68f : 68f;

                GameObject flRoot = new GameObject($"PinballFlipper_{i}");
                flRoot.transform.SetParent(root, false);
                flRoot.transform.localPosition = anchor;
                NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Cylinder, "PivotPin", flRoot.transform,
                    new Vector3(0f, 1.0f, 0f), Quaternion.identity, new Vector3(2.2f, 1.0f, 2.2f), bumperRed);

                GameObject pivot = new GameObject("FlipperPivot");
                pivot.transform.SetParent(flRoot.transform, false);
                pivot.transform.localPosition = new Vector3(0f, 1.05f, 0f);
                pivot.transform.localRotation = Quaternion.Euler(0f, restYaw, 0f);
                NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Cube, "Blade", pivot.transform,
                    new Vector3(0f, 0f, 3.8f), Quaternion.identity, new Vector3(1.5f, 1.25f, 7.6f), flipperYellow);
                NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Cube, "RubberEdge", pivot.transform,
                    new Vector3(0f, 0f, 3.8f), Quaternion.identity, new Vector3(1.75f, 0.85f, 7.8f), bumperRed);

                obs.AddFlipper(pivot.transform, anchor, inwardForward, 7.8f, side, restYaw, snapDelta, 2.4f, i * 0.55f, 28.0f, 10.5f);
            }

            // 4 Giant Gleaming Chrome Steel Pinballs roaming & smashing along the circuit!
            float[] steelProgs = { 0.16f, 0.42f, 0.68f, 0.88f };
            for (int i = 0; i < steelProgs.Length; i++)
            {
                GameObject sb = new GameObject($"PinballSteelBall_{i}");
                sb.transform.SetParent(root, false);
                GameObject spin = NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Sphere, "ChromeSphere", sb.transform,
                    Vector3.zero, Quaternion.identity, Vector3.one * 4.8f, chromeBall);
                NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Cylinder, "SpecularBand", spin.transform,
                    Vector3.zero, Quaternion.identity, new Vector3(1.02f, 0.12f, 1.02f), curbCyan);

                obs.AddRoller(sb.transform, spin.transform, steelProgs[i], (i % 2 == 0) ? -0.072f : 0.064f,
                    (i % 2 == 0) ? -2.2f : 2.2f, 3.2f, 1.15f, i * 1.4f, 2.45f, 2.40f, 26.0f, 10.0f, bounceHop: false,
                    new Color(0.14f, 0.96f, 1.0f, 1f), CartoonUITheme.SunGold);
            }

            // 5 Glowing Pinball Super-Kicker Boost Arrows launching racers into bumper madness!
            int[] kickSamples = { 14, 48, 80, 114, 140 };
            for (int i = 0; i < kickSamples.Length; i++)
            {
                RaceTrackSample s = samples[kickSamples[i] % samples.Length];
                Vector3 wp = s.Position + s.Right * ((i % 2 == 0) ? -2.2f : 2.2f);
                GameObject pad = NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Cube, $"PinballKicker_{i}", root,
                    wp + Vector3.up * 0.06f, Quaternion.LookRotation(s.Forward, Vector3.up), new Vector3(3.6f, 0.06f, 6.2f), neonGold);
                NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Cube, "InnerGlow", pad.transform,
                    new Vector3(0f, 0.55f, 0f), Quaternion.identity, new Vector3(0.55f, 0.3f, 0.78f), curbMag);
                obs.AddTrollTurbo(wp, s.Forward, 3.2f, 38.0f);
            }

            // Glowing Arcade Playfield Neon Grid & Giant Bonus Stars on the cabinet floor below!
            for (int g = -3; g <= 3; g++)
            {
                NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Cube, $"PinballFloorRailX_{g}", root,
                    new Vector3(0f, -11.6f, g * 34f), Quaternion.identity, new Vector3(260f, 0.25f, 1.2f), (g % 2 == 0) ? neonGold : curbCyan);
                NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Cube, $"PinballFloorRailZ_{g}", root,
                    new Vector3(g * 34f, -11.6f, 0f), Quaternion.identity, new Vector3(1.2f, 0.25f, 260f), (g % 2 == 0) ? curbMag : neonGold);
            }

            // Towering Giant Retro Pinball Backglass Arcade Cabinet behind the North curve!
            GameObject backglass = new GameObject("PinballBackglassCabinet");
            backglass.transform.SetParent(root, false);
            backglass.transform.localPosition = new Vector3(0f, 12f, 94f);
            NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Cube, "CabinetBox", backglass.transform,
                Vector3.zero, Quaternion.identity, new Vector3(88f, 44f, 12f), cabWood);
            NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Cube, "MarqueeFrame", backglass.transform,
                new Vector3(0f, 2f, -6.3f), Quaternion.identity, new Vector3(80f, 34f, 1.2f), neonGold);
            NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Cube, "NeonScreen", backglass.transform,
                new Vector3(0f, 2f, -7.1f), Quaternion.identity, new Vector3(74f, 28f, 0.6f), curbMag);
            for (int st = -2; st <= 2; st++)
            {
                NewRaceCircuitsBuilder.CreateDeco(PrimitiveType.Sphere, $"MarqueeBulb_{st}", backglass.transform,
                    new Vector3(st * 14f, 10f, -7.8f), Quaternion.identity, Vector3.one * 4.5f, (st % 2 == 0) ? curbCyan : neonGold);
            }
        }

        private static Texture2D BuildCheckeredKitchenTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "KitchenCheckeredRoadTex",
                wrapMode = TextureWrapMode.Repeat
            };
            Color32[] px = new Color32[size * size];
            Color cream = new Color(0.97f, 0.94f, 0.87f, 1f);
            Color softRed = new Color(0.92f, 0.30f, 0.28f, 1f);
            Color woodEdge = new Color(0.74f, 0.52f, 0.30f, 1f);
            for (int y = 0; y < size; y++)
            {
                int cy = (y * 4) / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    if (u < 0.055f || u > 0.945f)
                    {
                        px[y * size + x] = (Color32)woodEdge;
                    }
                    else
                    {
                        int cx = (x * 4) / size;
                        px[y * size + x] = (Color32)(((cx + cy) % 2 == 0) ? cream : softRed);
                    }
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }
    }
}
