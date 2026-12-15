using System.Collections.Generic;
using UnityEngine;

namespace MotorBrawl.Visuals
{
    /// <summary>
    /// Dresses every procedural map tile (initial StartRoad tile + dynamically spawned straight/turn tiles)
    /// with Steam-storefront-quality stylized arcade racing details (ZERO colliders, cached shared materials):
    /// - Seamless arc-length-matched alternating red & cream-white racing rumble curbs hugging every road edge
    /// - Checkered starting-line strip + lane brackets + overhead racing gantry on the initial start tile
    /// - Glowing amber curve-warning chevron signs (>>>) along the outer rim of curved turn tiles
    /// - Oriented Mediterranean/arcade rooftop makeovers aligned pixel-perfectly to every building mesh
    ///   (terracotta/teal/cream roof decks, skylights, AC vents, café patio umbrellas, rooftop flower planters)
    /// - Retro glowing streetlamps, fluffy multi-puff cartoon trees, colorful flower boxes, festive bunting
    /// - Subtle floating golden sun-mote particles in the arena atmosphere
    /// </summary>
    public static class ProceduralTileBeautifier
    {
        private const float RoadHalfWidth = 8.70f;
        private const float CurbWidth = 0.68f;
        private const float LampOffset = 10.10f;
        private const float ChevronOffset = 9.35f;

        private static readonly HashSet<int> BeautifiedTileIds = new HashSet<int>();
        private static readonly Dictionary<string, Material> SharedPalette = new Dictionary<string, Material>();
        private static readonly List<MeshRenderer> HiddenLegacyHouseRenderers = new List<MeshRenderer>();
        private static int _tileSequence;
        private static bool _hasMenuRoadMetrics;
        private static float _menuSidewalkTopY;
        private static float _menuSidewalkHalfX = 19.58f;

        public static float MenuSidewalkTopY => _hasMenuRoadMetrics ? _menuSidewalkTopY : -2.62f;
        public static float MenuSidewalkHalfX => _hasMenuRoadMetrics ? _menuSidewalkHalfX : 19.58f;

        /// <summary>
        /// F-083: Measures the exact world-space top Y and outer half-width X of the Main Menu road/sidewalk
        /// (Road_Menu at y=-3.00.. -2.62, x=+/-19.58) so curbs, grass meadows, villas, lampposts, trees & planters
        /// all sit dead-flush on the exact same sidewalk plane with zero floating or raised grass!
        /// </summary>
        public static float GetMenuGroundSurfaceY()
        {
            if (!_hasMenuRoadMetrics)
                EnsureMenuRoadMetrics();
            return _menuSidewalkTopY;
        }

        public static float GetMenuSidewalkHalfX()
        {
            if (!_hasMenuRoadMetrics)
                EnsureMenuRoadMetrics();
            return _menuSidewalkHalfX;
        }

        private static void EnsureMenuRoadMetrics()
        {
            MeasureMenuRoadBounds(out float halfX, out _, out _, out float topY, out bool found);
            if (found)
            {
                _menuSidewalkHalfX = halfX;
                _menuSidewalkTopY = topY;
                _hasMenuRoadMetrics = true;
            }
        }

        private static void MeasureMenuRoadBounds(
            out float measuredRoadHalfX,
            out float roadMinZ,
            out float roadMaxZ,
            out float sidewalkTopY,
            out bool foundMenuRoadBounds)
        {
            measuredRoadHalfX = 19.58f;
            roadMinZ = -60f;
            roadMaxZ = 380f;
            sidewalkTopY = -2.62f;
            foundMenuRoadBounds = false;

            Renderer[] allMenuRenderers = Object.FindObjectsOfType<Renderer>(true);
            for (int rIdx = 0; rIdx < allMenuRenderers.Length; rIdx++)
            {
                Renderer r = allMenuRenderers[rIdx];
                if (r == null || !r.gameObject.activeInHierarchy) continue;

                bool isRoadByName = r.gameObject.name.StartsWith("Road", System.StringComparison.OrdinalIgnoreCase);
                Material[] mats = r.sharedMaterials;
                bool isTrackMat = false;
                if (mats != null)
                {
                    for (int mIdx = 0; mIdx < mats.Length; mIdx++)
                    {
                        if (mats[mIdx] != null && mats[mIdx].shader != null &&
                            mats[mIdx].shader.name == "MotorBrawl/URP/StylizedTrack")
                        {
                            isTrackMat = true;
                            break;
                        }
                    }
                }
                if (!isTrackMat && !isRoadByName) continue;

                Bounds b = r.bounds;
                if (b.size.x < 4f) continue;

                float halfX = Mathf.Max(Mathf.Abs(b.min.x), Mathf.Abs(b.max.x));
                if (!foundMenuRoadBounds)
                {
                    measuredRoadHalfX = halfX;
                    roadMinZ = b.min.z;
                    roadMaxZ = b.max.z;
                    sidewalkTopY = b.max.y;
                    foundMenuRoadBounds = true;
                }
                else
                {
                    measuredRoadHalfX = Mathf.Max(measuredRoadHalfX, halfX);
                    roadMinZ = Mathf.Min(roadMinZ, b.min.z);
                    roadMaxZ = Mathf.Max(roadMaxZ, b.max.z);
                    sidewalkTopY = Mathf.Max(sidewalkTopY, b.max.y);
                }
            }
        }

        private struct OrientedBuilding
        {
            public Vector3 RoofCenter;
            public Vector3 Right;
            public Vector3 Forward;
            public Quaternion Rotation;
            public float WidthR;
            public float DepthF;
            public float HeightY;
            public Bounds WorldBounds;
        }

        // Curated sunny Mediterranean / Mario-Kart / Circuit-Superstars color palette
        private static readonly Color[] RoofDeckPalette =
        {
            new Color(0.88f, 0.44f, 0.30f, 1f), // Warm terracotta
            new Color(0.26f, 0.70f, 0.72f, 1f), // Coastal turquoise
            new Color(0.95f, 0.74f, 0.26f, 1f), // Sunny ochre
            new Color(0.92f, 0.87f, 0.75f, 1f), // Warm cream limestone
            new Color(0.90f, 0.44f, 0.54f, 1f), // Coral rose
            new Color(0.40f, 0.56f, 0.80f, 1f), // Mediterranean sky-slate
        };

        private static readonly Color[] BannerColors =
        {
            new Color(0.96f, 0.26f, 0.26f, 1f), // Cherry red
            new Color(1.00f, 0.80f, 0.16f, 1f), // Sunshine yellow
            new Color(0.16f, 0.78f, 0.96f, 1f), // Sky cyan
            new Color(0.28f, 0.85f, 0.42f, 1f), // Mint green
            new Color(0.98f, 0.42f, 0.74f, 1f), // Party pink
        };

        private static readonly Color[] TreeCrownPalette =
        {
            new Color(0.24f, 0.92f, 0.28f, 1f), // Toxic slime green
            new Color(0.96f, 0.22f, 0.68f, 1f), // Surreal hot magenta foliage
            new Color(0.56f, 0.20f, 0.94f, 1f), // Haunted bootleg purple tree
            new Color(1.00f, 0.62f, 0.12f, 1f), // Fever-dream sunset orange
        };

        private static readonly Color[] FlowerPalette =
        {
            new Color(1.00f, 0.18f, 0.64f, 1f), // Neon pink
            new Color(1.00f, 0.92f, 0.08f, 1f), // Acid yellow
            new Color(0.10f, 0.96f, 0.92f, 1f), // Electric cyan
            new Color(0.72f, 0.24f, 1.00f, 1f), // Haunted violet
        };

        public static void ResetSceneTracking()
        {
            BeautifiedTileIds.Clear();
            HiddenLegacyHouseRenderers.Clear();
            _tileSequence = 0;
            _hasMenuRoadMetrics = false;
            _menuSidewalkTopY = -2.62f;
            _menuSidewalkHalfX = 19.58f;
        }

        public static void BeautifyAllExistingTiles()
        {
            GameObject startRoad = GameObject.Find("StartRoad");
            if (startRoad == null) return;

            for (int i = 0; i < startRoad.transform.childCount; i++)
            {
                Transform tile = startRoad.transform.GetChild(i);
                if (tile != null)
                    BeautifyTile(tile.gameObject, isInitialStartTile: (i == 0));
            }

            EnsureAmbientSunMotes();
        }

        /// <summary>
        /// F-031: Overhauls the Main Menu 3D background to match Road Mode & Derby Arena's sunny Mediterranean cartoon style:
        /// - Hides the broken legacy URP-10 FogShader box
        /// - Expands sunlit StylizedGrass meadow shoulders cleanly to the horizon
        /// - Adds continuous alternating Cherry-Red & Cream-White 3D racing curbs along both road edges
        /// - Adds rolling coastal cartoon hills along the horizon & festive overhead Grand Prix pennant gantry
        /// - Spawns gentle floating golden sun-motes above the hero cars
        /// Zero colliders and 100% cached shared materials (zero material leaks).
        /// </summary>
        public static void BeautifyMenuScene()
        {
            if (GameObject.Find("MenuBackgroundBeautifier") != null) return;

            // 1. Disable broken legacy URP-10 FogShader horizon wall (NEVER disable Road_Menu — it is part of the visible Menu highway!)
            GameObject fogWall = GameObject.Find("FogShader");
            if (fogWall != null) fogWall.SetActive(false);

            GameObject rootObj = new GameObject("MenuBackgroundBeautifier");
            Transform root = rootObj.transform;

            // 2. F-057 / F-083: Measure the exact Menu road/sidewalk X, Z AND top Y bounds BEFORE placing curbs
            //    and grass so the red-and-white curbs, beige sidewalks, and scrolling green grass ALL sit flush
            //    at the exact same height (zero floating curbs, zero raised grass shelf!).
            MeasureMenuRoadBounds(out float measuredRoadHalfX, out float roadMinZ, out float roadMaxZ, out float sidewalkTopY, out bool foundMenuRoadBounds);
            _menuSidewalkTopY = sidewalkTopY;
            _menuSidewalkHalfX = measuredRoadHalfX;
            _hasMenuRoadMetrics = foundMenuRoadBounds;

            float sidewalkHalfX = foundMenuRoadBounds ? Mathf.Clamp(measuredRoadHalfX, 7.6f, 24.0f) : 19.58f;
            bool isLargeMenuScale = sidewalkHalfX > 13.0f;
            float curbWidth = isLargeMenuScale ? 1.25f : 0.62f;
            float curbHeight = isLargeMenuScale ? 0.36f : 0.24f;
            float curbSegLen = isLargeMenuScale ? 5.6f : 3.2f;
            // Seat curb flush along the outer sidewalk edge, top flush with sidewalkTopY (+1.2cm anti-z-fight)
            // and bottom deeply embedded into the sidewalk/ground so ZERO floating gap ever appears!
            float curbCenterX = sidewalkHalfX - curbWidth * 0.45f;
            float curbStartZ = foundMenuRoadBounds ? Mathf.Max(roadMinZ, -60f) : -56f;
            float curbEndZ = foundMenuRoadBounds ? Mathf.Min(roadMaxZ - curbSegLen, 360f) : 280f;
            float curbTopY = sidewalkTopY + 0.012f;
            float curbCenterY = curbTopY - curbHeight * 0.5f;

            GameObject curbsGroup = new GameObject("MenuScrollingCurbs");
            curbsGroup.transform.SetParent(root, false);
            Material curbRed = GetCartoonMat("CurbRed", new Color(0.95f, 0.24f, 0.24f, 1f), 1.8f);
            Material curbWhite = GetCartoonMat("CurbWhite", new Color(0.99f, 0.97f, 0.91f, 1f), 1.8f);
            int curbIdx = 0;
            for (float z = curbStartZ; z <= curbEndZ; z += curbSegLen)
            {
                Material cm = (curbIdx % 2 == 0) ? curbRed : curbWhite;
                for (int side = -1; side <= 1; side += 2)
                {
                    CreateWorldPart(PrimitiveType.Cube, curbsGroup.transform, $"MenuCurb_{side}_{curbIdx}",
                        new Vector3(side * curbCenterX, curbCenterY, z), Quaternion.identity,
                        new Vector3(curbWidth, curbHeight, curbSegLen - 0.06f), cm, castShadows: false);
                }
                curbIdx++;
            }
            var curbScroller = curbsGroup.AddComponent<MenuGroundScroller>();
            curbScroller.ScrollSpeedZ = 34f;
            curbScroller.WrapPeriodZ = curbSegLen * 2f;

            // 3. F-034 / F-083: Expansive sunlit StylizedGrass meadow flanking wings + Menu road
            //    ALL scrolling smoothly at 34 m/s in +Z and leveled dead-flush with sidewalkTopY!
            const float menuScrollSpeedZ = 34f;
            const string meadowMatKey = "MenuStylizedMeadowScrolling";
            if (!SharedPalette.TryGetValue(meadowMatKey, out Material meadowMat) || meadowMat == null)
            {
                Shader grassShader = Shader.Find("MotorBrawl/URP/StylizedGrass")
                    ?? Shader.Find("MotorBrawl/URP/WorldToonCel")
                    ?? Shader.Find("Universal Render Pipeline/Lit");
                meadowMat = new Material(grassShader);
                meadowMat.name = "MB_Deco_" + meadowMatKey;
                Color meadowCol = new Color(0.36f, 0.78f, 0.34f, 1f);
                if (meadowMat.HasProperty("_BaseColor")) meadowMat.SetColor("_BaseColor", meadowCol);
                else meadowMat.color = meadowCol;
                if (meadowMat.HasProperty("_ScrollSpeedZ")) meadowMat.SetFloat("_ScrollSpeedZ", menuScrollSpeedZ);
                SharedPalette[meadowMatKey] = meadowMat;
            }
            else if (meadowMat.HasProperty("_ScrollSpeedZ"))
            {
                meadowMat.SetFloat("_ScrollSpeedZ", menuScrollSpeedZ);
            }

            // Apply scrolling Menu track material to existing Menu.unity road renderers, and disable legacy
            // raised Tile_10 grass slab (which sat higher than the sidewalk and crossed beneath the road)
            // because our flush MenuMeadowLeft / MenuMeadowRight wings cover both shoulders seamlessly!
            Renderer[] sceneRenderers = Object.FindObjectsOfType<Renderer>(true);
            for (int rIdx = 0; rIdx < sceneRenderers.Length; rIdx++)
            {
                Renderer r = sceneRenderers[rIdx];
                if (r == null) continue;
                if (r.gameObject.name.StartsWith("Tile_10", System.StringComparison.OrdinalIgnoreCase))
                {
                    r.gameObject.SetActive(false);
                    continue;
                }
                Material[] mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;
                bool swapped = false;
                for (int mIdx = 0; mIdx < mats.Length; mIdx++)
                {
                    Material m = mats[mIdx];
                    if (m == null || m.shader == null) continue;
                    string sn = m.shader.name;
                    if (sn == "MotorBrawl/URP/StylizedGrass")
                    {
                        mats[mIdx] = meadowMat;
                        swapped = true;
                    }
                    else if (sn == "MotorBrawl/URP/StylizedTrack")
                    {
                        string trackScrollKey = "MenuScrollTrack_" + m.name;
                        if (!SharedPalette.TryGetValue(trackScrollKey, out Material scrollTrack) || scrollTrack == null)
                        {
                            scrollTrack = new Material(m);
                            scrollTrack.name = "MB_Deco_" + trackScrollKey;
                            if (scrollTrack.HasProperty("_ScrollSpeedZ"))
                                scrollTrack.SetFloat("_ScrollSpeedZ", menuScrollSpeedZ);
                            SharedPalette[trackScrollKey] = scrollTrack;
                        }
                        mats[mIdx] = scrollTrack;
                        swapped = true;
                    }
                }
                if (swapped)
                    r.sharedMaterials = mats;
            }

            const float meadowWidth = 260f;
            const float meadowThickness = 0.60f;
            // Inner edge tucks snugly beneath the outer sidewalk/curb edge; top sits dead-flush at sidewalkTopY - 0.005f!
            float meadowCenterX = (sidewalkHalfX - 0.10f) + meadowWidth * 0.5f;
            float meadowCenterY = (sidewalkTopY - 0.005f) - meadowThickness * 0.5f;
            for (int side = -1; side <= 1; side += 2)
            {
                CreateWorldPart(PrimitiveType.Cube, root, side < 0 ? "MenuMeadowLeft" : "MenuMeadowRight",
                    new Vector3(side * meadowCenterX, meadowCenterY, 155f), Quaternion.identity,
                    new Vector3(meadowWidth, meadowThickness, 480f), meadowMat, castShadows: false);
            }

            // 4. F-095: Eerie silhouetted violet-indigo distant hills + Haunted 1998 Carnival Skyline + Cursed Props!
            Material hillNear = GetCartoonMat("MenuHillNear", new Color(0.28f, 0.10f, 0.44f, 1f), 1.6f, useFlatCel: true);
            Material hillFar = GetCartoonMat("MenuHillFar", new Color(0.20f, 0.06f, 0.34f, 1f), 1.2f, useFlatCel: true);
            Vector3[] hillCenters =
            {
                new Vector3(-78f, sidewalkTopY - 6f, 225f),
                new Vector3(82f, sidewalkTopY - 6f, 220f),
                new Vector3(-130f, sidewalkTopY - 8f, 195f),
                new Vector3(135f, sidewalkTopY - 8f, 190f),
                new Vector3(0f, sidewalkTopY - 12f, 265f),
                new Vector3(-55f, sidewalkTopY - 10f, 258f),
                new Vector3(58f, sidewalkTopY - 10f, 256f),
            };
            Vector3[] hillScales =
            {
                new Vector3(95f, 36f, 65f),
                new Vector3(100f, 38f, 65f),
                new Vector3(88f, 34f, 60f),
                new Vector3(92f, 34f, 60f),
                new Vector3(150f, 44f, 75f),
                new Vector3(120f, 42f, 70f),
                new Vector3(125f, 42f, 70f),
            };
            for (int h = 0; h < hillCenters.Length; h++)
            {
                CreateWorldPart(PrimitiveType.Sphere, root, $"MenuHorizonHill_{h}",
                    hillCenters[h], Quaternion.identity, hillScales[h], h < 4 ? hillNear : hillFar, castShadows: false);
            }

            // Silhouetted Ferris Wheel, Roller Coaster & Palm Trees against the dithered sunset sky
            CursedLandmarkBuilder.SpawnHauntedCarnivalHorizon(root.transform, new Vector3(0f, sidewalkTopY, 35f), 175f);

            // Pixelated black/yellow Chevron Signs & oversized Cursed Toy Blocks lining the Menu shoulders
            for (int side = -1; side <= 1; side += 2)
            {
                CursedLandmarkBuilder.SpawnChevronSign(root.transform,
                    new Vector3(side * (sidewalkHalfX + 3.2f), sidewalkTopY, 26f),
                    Quaternion.Euler(0f, side * -18f, 0f), 1.35f);
                CursedLandmarkBuilder.SpawnCursedToyBlock(root.transform,
                    new Vector3(side * (sidewalkHalfX + 6.8f), sidewalkTopY, 44f),
                    Quaternion.Euler(0f, side * 24f, 0f), 1.65f);
            }

            // 5. F-036: Keep the Main Menu highway sky open (no static overhead bar crossing the road
            //    so the scrolling villas, grass, curbs & road motion stay 100% seamless!)

            // 6. Floating sunlit golden dust motes around the hero cars
            GameObject menuCars = GameObject.Find("MenuCars");
            if (menuCars != null && menuCars.transform.Find("AmbientSunMotes") == null)
            {
                GameObject moteObj = new GameObject("AmbientSunMotes");
                moteObj.transform.SetParent(menuCars.transform, false);
                moteObj.transform.localPosition = new Vector3(0f, 4.5f, 6f);
                ParticleSystem ps = moteObj.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.playOnAwake = false;
                main.loop = true;
                main.duration = 6f;
                main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 5.5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.75f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.28f);
                main.maxParticles = 36;
                main.startColor = new ParticleSystem.MinMaxGradient(
                    new Color(1.0f, 0.96f, 0.72f, 0.55f),
                    new Color(1.0f, 1.0f, 0.92f, 0.45f));
                var emission = ps.emission;
                emission.rateOverTime = 7f;
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Box;
                shape.scale = new Vector3(24f, 4.5f, 24f);
                var psRenderer = moteObj.GetComponent<ParticleSystemRenderer>();
                psRenderer.sharedMaterial = CartoonParticleMaterials.GetSoftOrbMaterial(
                    "AmbientSunMotes", new Color(1f, 0.96f, 0.78f, 0.85f), additive: true);
                var colLife = ps.colorOverLifetime;
                colLife.enabled = true;
                var grad = new Gradient();
                grad.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.25f), new GradientAlphaKey(0.85f, 0.75f), new GradientAlphaKey(0f, 1f) });
                colLife.color = new ParticleSystem.MinMaxGradient(grad);
                ps.Play();
            }
        }

        /// <summary>
        /// F-031: Attaches crisp Mediterranean cartoon roadside props (fluffy cartoon tree, retro glowing streetlamp,
        /// terracotta flower planter) onto each scrolling Main Menu villa using shared cached materials.
        /// </summary>
        public static void AttachMenuRoadsideAccents(Transform houseRoot, float sideSign, int index)
        {
            if (houseRoot == null) return;

            GameObject accObj = new GameObject("MenuRoadsideAccents");
            accObj.transform.SetParent(houseRoot, false);
            // Neutralize parent house scale so roadside props keep crisp real-world proportions
            Vector3 ps = houseRoot.localScale;
            accObj.transform.localScale = new Vector3(
                Mathf.Abs(ps.x) > 0.001f ? 1f / ps.x : 1f,
                Mathf.Abs(ps.y) > 0.001f ? 1f / ps.y : 1f,
                Mathf.Abs(ps.z) > 0.001f ? 1f / ps.z : 1f);
            accObj.transform.rotation = Quaternion.identity;

            Vector3 baseWorld = houseRoot.position;
            float groundY = GetMenuGroundSurfaceY() - 0.005f;
            float sidewalkHalfX = GetMenuSidewalkHalfX();
            float propScale = sidewalkHalfX > 13.0f ? 1.45f : 1.0f;
            float roadEdgeX = sideSign * (sidewalkHalfX + 1.45f * propScale);
            float treeX = sideSign * (sidewalkHalfX + 4.4f * propScale);

            // Fluffy multi-puff cartoon Mediterranean tree flanking the villa (seated flush on leveled grass!)
            Material trunkMat = GetCartoonMat("TreeTrunk", new Color(0.54f, 0.34f, 0.19f, 1f), 2.0f);
            Color crownCol = TreeCrownPalette[Mathf.Abs(index) % TreeCrownPalette.Length];
            Material crownMat = GetCartoonMat($"TreeCrown_{Mathf.Abs(index) % TreeCrownPalette.Length}", crownCol, 2.2f);
            Vector3 treePos = new Vector3(treeX, groundY, baseWorld.z + ((index % 2 == 0) ? 7.5f : -7.5f));
            CreateWorldPart(PrimitiveType.Cylinder, accObj.transform, "MenuTreeTrunk",
                treePos + Vector3.up * (1.35f * propScale), Quaternion.identity, new Vector3(0.52f, 1.35f, 0.52f) * propScale, trunkMat);
            CreateWorldPart(PrimitiveType.Sphere, accObj.transform, "MenuTreePuffMain",
                treePos + Vector3.up * (3.5f * propScale), Quaternion.identity, new Vector3(3.1f, 2.7f, 3.1f) * propScale, crownMat);
            CreateWorldPart(PrimitiveType.Sphere, accObj.transform, "MenuTreePuffSide",
                treePos + new Vector3(-sideSign * 0.9f, 2.95f, 0.7f) * propScale, Quaternion.identity, new Vector3(2.1f, 1.9f, 2.1f) * propScale, crownMat);
            CreateWorldPart(PrimitiveType.Sphere, accObj.transform, "MenuTreePuffTop",
                treePos + new Vector3(sideSign * 0.5f, 4.45f, -0.4f) * propScale, Quaternion.identity, new Vector3(1.85f, 1.65f, 1.85f) * propScale, crownMat);

            // Retro glowing streetlamp on alternating houses hugging the road curb (seated flush on leveled grass!)
            if (index % 2 == 0)
            {
                Material poleMat = GetCartoonMat("LampPole", new Color(0.18f, 0.22f, 0.30f, 1f), 2.0f);
                Material bulbMat = GetEmissiveMat("LampBulbWarm", new Color(1.0f, 0.92f, 0.58f, 1f));
                Vector3 lampPos = new Vector3(roadEdgeX, groundY, baseWorld.z);
                CreateWorldPart(PrimitiveType.Cylinder, accObj.transform, "MenuLampPole",
                    lampPos + Vector3.up * (2.5f * propScale), Quaternion.identity, new Vector3(0.20f, 2.5f, 0.20f) * propScale, poleMat);
                CreateWorldPart(PrimitiveType.Cube, accObj.transform, "MenuLampArm",
                    lampPos + new Vector3(-sideSign * 0.65f, 4.85f, 0f) * propScale, Quaternion.identity, new Vector3(1.35f, 0.16f, 0.16f) * propScale, poleMat);
                CreateWorldPart(PrimitiveType.Sphere, accObj.transform, "MenuLampGlobe",
                    lampPos + new Vector3(-sideSign * 1.25f, 4.55f, 0f) * propScale, Quaternion.identity, new Vector3(0.58f, 0.58f, 0.58f) * propScale, bulbMat, castShadows: false);
            }
            else
            {
                // Terracotta Mediterranean flower planter box
                Material potMat = GetCartoonMat("TerracottaPot", new Color(0.84f, 0.42f, 0.26f, 1f), 1.8f);
                Material bushMat = GetCartoonMat("PlanterBush", new Color(0.24f, 0.72f, 0.30f, 1f), 1.8f);
                Color fCol = FlowerPalette[Mathf.Abs(index) % FlowerPalette.Length];
                Material flowerMat = GetCartoonMat($"PlanterFlower_{Mathf.Abs(index) % FlowerPalette.Length}", fCol, 1.4f);
                Vector3 potPos = new Vector3(roadEdgeX + sideSign * (0.5f * propScale), groundY, baseWorld.z);
                CreateWorldPart(PrimitiveType.Cube, accObj.transform, "MenuFlowerPot",
                    potPos + Vector3.up * (0.42f * propScale), Quaternion.identity, new Vector3(1.1f, 0.85f, 2.4f) * propScale, potMat);
                CreateWorldPart(PrimitiveType.Sphere, accObj.transform, "MenuFlowerBush",
                    potPos + Vector3.up * (1.05f * propScale), Quaternion.identity, new Vector3(1.25f, 0.85f, 2.1f) * propScale, bushMat);
                CreateWorldPart(PrimitiveType.Sphere, accObj.transform, "MenuFlowerBloomA",
                    potPos + new Vector3(0f, 1.45f, -0.5f) * propScale, Quaternion.identity, new Vector3(0.45f, 0.45f, 0.45f) * propScale, flowerMat, castShadows: false);
                CreateWorldPart(PrimitiveType.Sphere, accObj.transform, "MenuFlowerBloomB",
                    potPos + new Vector3(0f, 1.42f, 0.55f) * propScale, Quaternion.identity, new Vector3(0.48f, 0.48f, 0.48f) * propScale, flowerMat, castShadows: false);
            }
        }

        public static void BeautifyTile(GameObject tileRoot, bool isInitialStartTile = false)
        {
            if (tileRoot == null) return;
            // Airtight idempotency: never dress the same tile twice even across Awake/Start ordering
            if (tileRoot.transform.Find("SteamTileBeautifier") != null) return;
            int id = tileRoot.GetInstanceID();
            if (!BeautifiedTileIds.Add(id)) return;

            int tileIdx = _tileSequence++;
            var rng = new System.Random(unchecked(id * 397 ^ tileIdx * 7919 ^ 1337));

            GameObject decoRootObj = new GameObject("SteamTileBeautifier");
            decoRootObj.transform.SetParent(tileRoot.transform, false);
            // Neutralize any mirrored/negative scale on LeftTurn prefabs (e.g. localScale = (-1, 1, 1))
            // so all beautifier meshes have clean positive (+1, +1, +1) world scale & zero winding inversion
            Vector3 ls = tileRoot.transform.localScale;
            decoRootObj.transform.localScale = new Vector3(
                Mathf.Abs(ls.x) > 0.001f ? 1f / ls.x : 1f,
                Mathf.Abs(ls.y) > 0.001f ? 1f / ls.y : 1f,
                Mathf.Abs(ls.z) > 0.001f ? 1f / ls.z : 1f);
            Transform decoRoot = decoRootObj.transform;

            RoadData roadData = tileRoot.GetComponent<RoadData>();
            List<Vector3> rawSpline = BuildWorldSpline(tileRoot, roadData, isInitialStartTile);
            List<Vector3> spline = ResampleUniformSpline(rawSpline, 2.2f);

            // Gather oriented local-bounds data for ALL buildings on the tile (RoadsideDeco, LeftSide, RightSide)
            List<OrientedBuilding> buildings = CollectOrientedBuildings(tileRoot.transform);

            // 1. F-102: Transform every City Road building into a wonky, staring, pixelated 1998 PS1 cursed house!
            TransformBuildingsToCursedHouses(decoRoot, tileRoot.transform, buildings, spline, rng);

            // 2. Place seamless red/white racing curbs, glowing turn chevrons, streetlamps, trees & bunting
            if (spline.Count >= 2)
            {
                PlaceCurbsAndRoadsideProps(decoRoot, spline, roadData, isInitialStartTile, tileIdx, buildings, rng);
            }

            // 3. Initial starting tile hero treatment: checkered start line, grid boxes & overhead racing gantry
            if (isInitialStartTile)
            {
                BuildStartingGridAndGantry(decoRoot);
            }

            // Keep beautified visuals synced with F8 toggle
            decoRootObj.SetActive(VisualPolishManager.EnhancedVisualsEnabled);
        }

        public static void SetAllBeautifiersVisible(bool visible)
        {
            GameObject startRoad = GameObject.Find("StartRoad");
            if (startRoad != null)
            {
                for (int i = 0; i < startRoad.transform.childCount; i++)
                {
                    Transform t = startRoad.transform.GetChild(i).Find("SteamTileBeautifier");
                    if (t != null) t.gameObject.SetActive(visible);
                }
            }
            for (int i = HiddenLegacyHouseRenderers.Count - 1; i >= 0; i--)
            {
                MeshRenderer mr = HiddenLegacyHouseRenderers[i];
                if (mr == null)
                {
                    HiddenLegacyHouseRenderers.RemoveAt(i);
                    continue;
                }
                mr.enabled = !visible;
            }
        }

        private static void TransformBuildingsToCursedHouses(
            Transform decoRoot,
            Transform tileRoot,
            List<OrientedBuilding> buildings,
            List<Vector3> spline,
            System.Random rng)
        {
            if (buildings == null || buildings.Count == 0) return;

            bool enhanced = VisualPolishManager.EnhancedVisualsEnabled;

            // Hide original clean Mediterranean building renderers (keeping ALL colliders 100% untouched!)
            MeshRenderer[] allMrs = tileRoot.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < allMrs.Length; i++)
            {
                MeshRenderer mr = allMrs[i];
                if (mr == null) continue;
                if (mr.transform.IsChildOf(decoRoot)) continue;
                string lower = mr.gameObject.name.ToLowerInvariant();
                bool isBuildingPart = lower.Contains("house") || lower.Contains("market") ||
                                      lower.Contains("building") || lower.Contains("shop") ||
                                      lower.Contains("cafe") || lower.Contains("hotel") ||
                                      lower.Contains("store") || lower.Contains("apartment") ||
                                      lower.Contains("awning") || lower.Contains("balcony") ||
                                      lower.Contains("chimney") || lower.Contains("door") ||
                                      lower.Contains("window");
                if (!isBuildingPart && mr.transform.parent != null)
                {
                    string pLower = mr.transform.parent.name.ToLowerInvariant();
                    isBuildingPart = pLower.Contains("house") || pLower.Contains("market") ||
                                     pLower.Contains("building") || pLower.Contains("shop");
                }
                if (isBuildingPart)
                {
                    mr.enabled = !enhanced;
                    HiddenLegacyHouseRenderers.Add(mr);
                }
            }

            // Spawn wonky cursed 1998 PS1 houses facing directly toward the nearest City Road spline point!
            for (int i = 0; i < buildings.Count; i++)
            {
                OrientedBuilding b = buildings[i];
                Vector3 baseCenter = new Vector3(b.RoofCenter.x, b.WorldBounds.min.y, b.RoofCenter.z);

                Quaternion faceRoadRot = b.Rotation;
                if (spline != null && spline.Count > 0)
                {
                    Vector3 nearest = spline[0];
                    float bestSq = float.MaxValue;
                    for (int s = 0; s < spline.Count; s++)
                    {
                        Vector3 d = spline[s] - baseCenter;
                        d.y = 0f;
                        if (d.sqrMagnitude < bestSq)
                        {
                            bestSq = d.sqrMagnitude;
                            nearest = spline[s];
                        }
                    }
                    Vector3 toRoad = nearest - baseCenter;
                    toRoad.y = 0f;
                    if (toRoad.sqrMagnitude > 0.25f)
                    {
                        faceRoadRot = Quaternion.LookRotation(toRoad.normalized, Vector3.up);
                    }
                }

                float w = Mathf.Clamp(Mathf.Min(b.WidthR, b.DepthF), 4.6f, 10.5f);
                float dLen = Mathf.Clamp(Mathf.Max(b.WidthR, b.DepthF), 4.8f, 11.0f);
                float h = Mathf.Clamp(b.HeightY, 4.8f, 9.2f);
                CursedLandmarkBuilder.SpawnCursedHouse(decoRoot, baseCenter, faceRoadRot, w, dLen, h, i + rng.Next(0, 4));
            }
        }

        private static List<Vector3> BuildWorldSpline(GameObject tileRoot, RoadData roadData, bool isInitialStartTile)
        {
            var pts = new List<Vector3>();
            Transform t = tileRoot.transform;

            if (isInitialStartTile)
            {
                pts.Add(new Vector3(0f, 0f, -22.0f));
                pts.Add(new Vector3(0f, 0f, 30.8f));
                return pts;
            }

            if (roadData != null && roadData.RoadType == RoadData.Type.STRAIGHT)
            {
                pts.Add(t.TransformPoint(new Vector3(0f, 0f, 0f)));
                pts.Add(t.TransformPoint(new Vector3(0f, 0f, 36f)));
                return pts;
            }

            // Curved tiles (LeftTurn / RightTurn): prepend tile entry at local (0,0,0) so curbs join seamlessly!
            if (roadData != null)
            {
                Transform cps = roadData.GetCheckpoints();
                if (cps != null && cps.childCount >= 2)
                {
                    Vector3 entry = t.position;
                    Vector3 firstCp = cps.GetChild(0).position;
                    firstCp.y = entry.y;
                    if (Vector3.Distance(entry, firstCp) > 1.2f)
                    {
                        pts.Add(entry);
                    }
                    for (int i = 0; i < cps.childCount; i++)
                    {
                        Vector3 p = cps.GetChild(i).position;
                        p.y = entry.y;
                        if (pts.Count == 0 || Vector3.Distance(pts[pts.Count - 1], p) > 0.6f)
                            pts.Add(p);
                    }
                    return pts;
                }
            }

            return pts;
        }

        private static List<Vector3> ResampleUniformSpline(List<Vector3> raw, float step)
        {
            var res = new List<Vector3>();
            if (raw == null || raw.Count < 2) return res;

            float totalLen = 0f;
            for (int i = 0; i < raw.Count - 1; i++)
                totalLen += Vector3.Distance(raw[i], raw[i + 1]);
            if (totalLen < 0.5f) return res;

            int segCount = Mathf.Max(2, Mathf.RoundToInt(totalLen / step));
            float exactStep = totalLen / segCount;

            res.Add(raw[0]);
            int rawIdx = 0;
            float segOffset = 0f;
            float targetDist = exactStep;
            float walked = 0f;

            for (int s = 1; s < segCount; s++)
            {
                while (rawIdx < raw.Count - 1)
                {
                    float len = Vector3.Distance(raw[rawIdx], raw[rawIdx + 1]);
                    if (walked + (len - segOffset) >= targetDist - 0.0001f && len > 0.0001f)
                    {
                        float need = targetDist - walked;
                        float frac = Mathf.Clamp01((segOffset + need) / len);
                        res.Add(Vector3.Lerp(raw[rawIdx], raw[rawIdx + 1], frac));
                        segOffset += need;
                        walked = targetDist;
                        break;
                    }
                    walked += (len - segOffset);
                    segOffset = 0f;
                    rawIdx++;
                }
                targetDist += exactStep;
            }
            res.Add(raw[raw.Count - 1]);
            return res;
        }

        private static List<OrientedBuilding> CollectOrientedBuildings(Transform tileRoot)
        {
            var list = new List<OrientedBuilding>();
            MeshRenderer[] renderers = tileRoot.GetComponentsInChildren<MeshRenderer>(false);

            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer mr = renderers[i];
                if (mr == null) continue;
                if (mr.transform.name.Contains("SteamTileBeautifier")) continue;

                string lower = mr.gameObject.name.ToLowerInvariant();
                bool isBuildingName = lower.Contains("house") || lower.Contains("market") ||
                                      lower.Contains("building") || lower.Contains("shop") ||
                                      lower.Contains("cafe") || lower.Contains("hotel") ||
                                      lower.Contains("store") || lower.Contains("apartment");
                if (!isBuildingName) continue;

                MeshFilter mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;

                Transform bt = mr.transform;
                Bounds lb = mf.sharedMesh.bounds;

                // Determine the building's true horizontal orientation axis (handles rotated FBX, curve yaw & negative mirror scale)
                Vector3 axX = bt.TransformVector(new Vector3(lb.size.x, 0f, 0f)); axX.y = 0f;
                Vector3 axZ = bt.TransformVector(new Vector3(0f, 0f, lb.size.z)); axZ.y = 0f;
                Vector3 axY = bt.TransformVector(new Vector3(0f, lb.size.y, 0f)); axY.y = 0f;

                Vector3 primaryHoriz = axX.sqrMagnitude >= axZ.sqrMagnitude ? axX : axZ;
                if (axY.sqrMagnitude > primaryHoriz.sqrMagnitude) primaryHoriz = axY;
                if (primaryHoriz.sqrMagnitude < 0.001f) primaryHoriz = Vector3.forward;

                Vector3 roofFwd = primaryHoriz.normalized;
                Vector3 roofRight = Vector3.Cross(Vector3.up, roofFwd).normalized;
                Quaternion roofRot = Quaternion.LookRotation(roofFwd, Vector3.up);

                // Project all 8 local bounding corners into the clean horizontal roof frame
                float minR = float.MaxValue, maxR = float.MinValue;
                float minF = float.MaxValue, maxF = float.MinValue;
                float minY = float.MaxValue, maxY = float.MinValue;
                Vector3 c = lb.center;
                Vector3 e = lb.extents;

                for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 w = bt.TransformPoint(c + new Vector3(sx * e.x, sy * e.y, sz * e.z));
                    float pr = Vector3.Dot(w, roofRight);
                    float pf = Vector3.Dot(w, roofFwd);
                    if (pr < minR) minR = pr; if (pr > maxR) maxR = pr;
                    if (pf < minF) minF = pf; if (pf > maxF) maxF = pf;
                    if (w.y < minY) minY = w.y; if (w.y > maxY) maxY = w.y;
                }

                float widthR = maxR - minR;
                float depthF = maxF - minF;
                float heightY = maxY - minY;
                if (heightY < 2.2f || widthR < 3.4f || depthF < 3.4f || maxY < 2.5f) continue;

                Vector3 roofCenter = roofRight * ((minR + maxR) * 0.5f)
                                   + roofFwd * ((minF + maxF) * 0.5f)
                                   + Vector3.up * maxY;

                // Deduplicate overlapping building sub-meshes
                bool dup = false;
                for (int j = 0; j < list.Count; j++)
                {
                    Vector2 d2 = new Vector2(list[j].RoofCenter.x - roofCenter.x, list[j].RoofCenter.z - roofCenter.z);
                    if (d2.magnitude < 2.6f)
                    {
                        dup = true;
                        break;
                    }
                }
                if (dup) continue;

                list.Add(new OrientedBuilding
                {
                    RoofCenter = roofCenter,
                    Right = roofRight,
                    Forward = roofFwd,
                    Rotation = roofRot,
                    WidthR = widthR,
                    DepthF = depthF,
                    HeightY = heightY,
                    WorldBounds = mr.bounds,
                });
            }

            return list;
        }

        private static void DressBuildingRooftops(Transform decoRoot, List<OrientedBuilding> buildings, System.Random rng)
        {
            Material whiteMat = GetCartoonMat("CreamWhite", new Color(0.97f, 0.95f, 0.89f, 1f), 2.0f);
            Material glassMat = GetCartoonMat("SkylightGlass", new Color(0.42f, 0.86f, 0.99f, 1f), 1.8f);
            Material ventMat = GetCartoonMat("RoofVentGray", new Color(0.78f, 0.82f, 0.88f, 1f), 1.8f);
            Material ventDarkMat = GetCartoonMat("RoofVentDark", new Color(0.24f, 0.28f, 0.36f, 1f), 1.4f);
            Material planterMat = GetCartoonMat("TerracottaPot", new Color(0.84f, 0.44f, 0.28f, 1f), 1.8f);
            Material shrubMat = GetCartoonMat("RoofShrub", new Color(0.30f, 0.78f, 0.32f, 1f), 2.2f);

            for (int i = 0; i < buildings.Count; i++)
            {
                OrientedBuilding b = buildings[i];
                int deckIdx = rng.Next(RoofDeckPalette.Length);
                Material deckMat = GetCartoonMat($"RoofDeck_{deckIdx}", RoofDeckPalette[deckIdx], 0f, useFlatCel: true);

                // Inset strictly inside the parapet walls (clears overhanging front awnings on SmallHouse/SmallMarket)
                float insetR = Mathf.Max(2.0f, b.WidthR - 1.95f);
                float insetF = Mathf.Max(2.0f, b.DepthF - 1.95f);
                Vector3 rc = b.RoofCenter;

                CreateWorldPart(
                    PrimitiveType.Cube, decoRoot, "RoofDeck",
                    rc + Vector3.up * 0.035f,
                    b.Rotation,
                    new Vector3(insetR, 0.07f, insetF),
                    deckMat, castShadows: false);

                // Randomize quadrant mirror per building so props NEVER overlap while every roof feels unique
                float flipR = rng.Next(2) == 0 ? 1f : -1f;
                float flipF = rng.Next(2) == 0 ? 1f : -1f;

                // Quadrant 1: Bright sky-blue skylight frame
                Vector3 skyPos = rc + b.Right * (flipR * insetR * 0.21f) + b.Forward * (flipF * insetF * 0.20f);
                float skyW = Mathf.Clamp(insetR * 0.36f, 1.1f, 2.3f);
                float skyD = Mathf.Clamp(insetF * 0.34f, 1.0f, 1.9f);
                CreateWorldPart(PrimitiveType.Cube, decoRoot, "SkylightFrame",
                    skyPos + Vector3.up * 0.14f, b.Rotation,
                    new Vector3(skyW, 0.16f, skyD), whiteMat);
                CreateWorldPart(PrimitiveType.Cube, decoRoot, "SkylightGlass",
                    skyPos + Vector3.up * 0.21f, b.Rotation,
                    new Vector3(skyW * 0.80f, 0.07f, skyD * 0.78f), glassMat, castShadows: false);

                // Quadrant 2: Cute stylized rooftop AC unit
                Vector3 acPos = rc + b.Right * (-flipR * insetR * 0.23f) + b.Forward * (-flipF * insetF * 0.21f);
                CreateWorldPart(PrimitiveType.Cube, decoRoot, "RoofAC",
                    acPos + Vector3.up * 0.34f, b.Rotation,
                    new Vector3(1.05f, 0.56f, 0.90f), ventMat);
                CreateWorldPart(PrimitiveType.Cylinder, decoRoot, "RoofACFan",
                    acPos + Vector3.up * 0.63f, Quaternion.identity,
                    new Vector3(0.58f, 0.035f, 0.58f), ventDarkMat, castShadows: false);

                // Quadrant 3: Playful café patio umbrella (~65% of rooftops)
                if (rng.NextDouble() < 0.68 && insetR >= 2.8f && insetF >= 2.8f)
                {
                    Vector3 umbPos = rc + b.Right * (-flipR * insetR * 0.20f) + b.Forward * (flipF * insetF * 0.22f);
                    int umbIdx = rng.Next(BannerColors.Length);
                    Material umbMat = GetCartoonMat($"Umbrella_{umbIdx}", BannerColors[umbIdx], 2.2f);
                    float canopyDiam = Mathf.Min(2.15f, Mathf.Min(insetR, insetF) * 0.44f);

                    CreateWorldPart(PrimitiveType.Cylinder, decoRoot, "UmbrellaPole",
                        umbPos + Vector3.up * 0.68f, Quaternion.identity,
                        new Vector3(0.10f, 0.64f, 0.10f), whiteMat);
                    CreateWorldPart(PrimitiveType.Cylinder, decoRoot, "UmbrellaCanopy",
                        umbPos + Vector3.up * 1.30f, Quaternion.Euler(7f, rng.Next(0, 360), 0f),
                        new Vector3(canopyDiam, 0.11f, canopyDiam), umbMat);
                    CreateWorldPart(PrimitiveType.Sphere, decoRoot, "UmbrellaCap",
                        umbPos + Vector3.up * 1.42f, Quaternion.identity,
                        new Vector3(0.48f, 0.22f, 0.48f), whiteMat);
                }

                // Quadrant 4: Terracotta rooftop shrub planter with colorful flowers
                Vector3 plPos = rc + b.Right * (flipR * insetR * 0.22f) + b.Forward * (-flipF * insetF * 0.23f);
                int flIdx = rng.Next(FlowerPalette.Length);
                Material flMat = GetCartoonMat($"Flower_{flIdx}", FlowerPalette[flIdx], 1.8f);
                CreateWorldPart(PrimitiveType.Cube, decoRoot, "RoofPlanter",
                    plPos + Vector3.up * 0.21f, b.Rotation,
                    new Vector3(1.38f, 0.32f, 0.66f), planterMat);
                CreateWorldPart(PrimitiveType.Sphere, decoRoot, "RoofShrubA",
                    plPos - b.Right * 0.32f + Vector3.up * 0.52f, Quaternion.identity,
                    new Vector3(0.70f, 0.56f, 0.66f), shrubMat);
                CreateWorldPart(PrimitiveType.Sphere, decoRoot, "RoofShrubB",
                    plPos + b.Right * 0.32f + Vector3.up * 0.56f, Quaternion.identity,
                    new Vector3(0.76f, 0.62f, 0.70f), shrubMat);
                CreateWorldPart(PrimitiveType.Sphere, decoRoot, "RoofFlower",
                    plPos + b.Right * 0.12f + Vector3.up * 0.80f, Quaternion.identity,
                    new Vector3(0.28f, 0.24f, 0.28f), flMat, castShadows: false);
            }
        }

        private static void PlaceCurbsAndRoadsideProps(
            Transform decoRoot,
            List<Vector3> spline,
            RoadData roadData,
            bool isInitialStartTile,
            int tileIdx,
            List<OrientedBuilding> buildings,
            System.Random rng)
        {
            Material curbRedMat = GetCartoonMat("CurbRed", new Color(0.95f, 0.24f, 0.24f, 1f), 1.6f);
            Material curbWhiteMat = GetCartoonMat("CurbWhite", new Color(0.99f, 0.97f, 0.91f, 1f), 1.6f);
            Material poleMat = GetCartoonMat("LampPole", new Color(0.18f, 0.22f, 0.32f, 1f), 2.0f);
            Material bulbGlowMat = GetEmissiveMat("LampGlow", new Color(1.65f, 1.42f, 0.78f, 1f));
            Material chevronBgMat = GetCartoonMat("ChevronBg", new Color(0.11f, 0.14f, 0.25f, 1f), 2.2f);
            Material chevronGlowMat = GetEmissiveMat("ChevronAmber", new Color(1.60f, 1.08f, 0.14f, 1f));
            Material trunkMat = GetCartoonMat("TreeTrunk", new Color(0.54f, 0.34f, 0.20f, 1f), 2.2f);
            Material planterMat = GetCartoonMat("SidewalkPlanter", new Color(0.86f, 0.48f, 0.30f, 1f), 2.0f);

            int n = spline.Count;
            // Precompute smooth per-vertex tangents & right normals so inner/outer curb segments meet edge-to-edge!
            var rights = new Vector3[n];
            var fwds = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 dir;
                if (i == 0) dir = spline[1] - spline[0];
                else if (i == n - 1) dir = spline[n - 1] - spline[n - 2];
                else dir = spline[i + 1] - spline[i - 1];
                dir.y = 0f;
                if (dir.sqrMagnitude < 0.0001f) dir = Vector3.forward;
                fwds[i] = dir.normalized;
                rights[i] = Vector3.Cross(Vector3.up, fwds[i]).normalized;
            }

            // Detect true world-space turn direction directly from spline curvature (immune to prefab mirror scales!)
            float turnCrossY = Vector3.Cross(fwds[0], fwds[n - 1]).y;
            bool isTurn = (roadData != null && (roadData.RoadType == RoadData.Type.LEFT || roadData.RoadType == RoadData.Type.RIGHT))
                          || Mathf.Abs(turnCrossY) > 0.18f;
            float outerSign = (turnCrossY < 0f) ? 1f : -1f; // Turning left -> right (+1) is outer rim

            float accumDist = 0f;
            float nextLampDist = 7.5f;
            float nextTreeDist = 4.5f;
            float nextChevronDist = 8.0f;
            bool placedBunting = false;

            for (int i = 0; i < n - 1; i++)
            {
                Vector3 a = spline[i];
                Vector3 b = spline[i + 1];
                Vector3 seg = b - a;
                seg.y = 0f;
                float segLen = seg.magnitude;
                if (segLen < 0.20f) continue;

                Vector3 fwd = seg / segLen;
                Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
                Vector3 mid = (a + b) * 0.5f;
                Quaternion rot = Quaternion.LookRotation(fwd, Vector3.up);

                // 1. Arc-length-exact alternating Red & Cream-White Racing Rumble Curbs (ZERO gaps, ZERO inner Z-fighting!)
                Material curbMat = ((i + tileIdx) % 2 == 0) ? curbRedMat : curbWhiteMat;

                Vector3 leftA = a - rights[i] * RoadHalfWidth;
                Vector3 leftB = b - rights[i + 1] * RoadHalfWidth;
                Vector3 leftVec = leftB - leftA; leftVec.y = 0f;
                float leftLen = leftVec.magnitude;
                if (leftLen > 0.15f)
                {
                    CreateWorldPart(PrimitiveType.Cube, decoRoot, "CurbL",
                        (leftA + leftB) * 0.5f + Vector3.up * 0.045f,
                        Quaternion.LookRotation(leftVec / leftLen, Vector3.up),
                        new Vector3(CurbWidth, 0.11f, leftLen + 0.05f),
                        curbMat, castShadows: false);
                }

                Vector3 rightA = a + rights[i] * RoadHalfWidth;
                Vector3 rightB = b + rights[i + 1] * RoadHalfWidth;
                Vector3 rightVec = rightB - rightA; rightVec.y = 0f;
                float rightLen = rightVec.magnitude;
                if (rightLen > 0.15f)
                {
                    CreateWorldPart(PrimitiveType.Cube, decoRoot, "CurbR",
                        (rightA + rightB) * 0.5f + Vector3.up * 0.045f,
                        Quaternion.LookRotation(rightVec / rightLen, Vector3.up),
                        new Vector3(CurbWidth, 0.11f, rightLen + 0.05f),
                        curbMat, castShadows: false);
                }

                accumDist += segLen;

                // 2. Retro Glowing Arcade Street Lamps on both sidewalks every ~14.5m
                if (accumDist >= nextLampDist)
                {
                    nextLampDist += 14.5f;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector3 lampBase = mid + right * (side * LampOffset);
                        if (OverlapsAnyBuilding(lampBase, 0.7f, buildings)) continue;

                        CreateWorldPart(PrimitiveType.Cylinder, decoRoot, "LampPost",
                            lampBase + Vector3.up * 2.15f, Quaternion.identity,
                            new Vector3(0.20f, 2.15f, 0.20f), poleMat);
                        Vector3 armCenter = lampBase + Vector3.up * 4.25f - right * (side * 0.55f);
                        CreateWorldPart(PrimitiveType.Cube, decoRoot, "LampArm",
                            armCenter, rot, new Vector3(1.15f, 0.14f, 0.14f), poleMat);
                        Vector3 globePos = lampBase + Vector3.up * 4.02f - right * (side * 1.05f);
                        CreateWorldPart(PrimitiveType.Sphere, decoRoot, "LampGlobe",
                            globePos, Quaternion.identity,
                            new Vector3(0.56f, 0.56f, 0.56f), bulbGlowMat, castShadows: false);
                    }
                }

                // 3. Glowing Turn Chevron Signs (>>>) mounted cleanly right outside the outer racing curb!
                if (isTurn && accumDist >= nextChevronDist && i > 2 && i < n - 3)
                {
                    nextChevronDist += 9.0f;
                    Vector3 signPos = mid + right * (outerSign * ChevronOffset);
                    {
                        Quaternion signRot = Quaternion.LookRotation(-fwd, Vector3.up) * Quaternion.Euler(0f, outerSign * 22f, 0f);
                        CreateWorldPart(PrimitiveType.Cylinder, decoRoot, "ChevronPost",
                            signPos + Vector3.up * 0.85f, Quaternion.identity,
                            new Vector3(0.14f, 0.85f, 0.14f), poleMat);
                        CreateWorldPart(PrimitiveType.Cube, decoRoot, "ChevronBoard",
                            signPos + Vector3.up * 1.85f, signRot,
                            new Vector3(1.60f, 0.94f, 0.16f), chevronBgMat);
                        Vector3 boardForward = signRot * Vector3.forward;
                        Vector3 boardRight = signRot * Vector3.right;
                        // Two crisp glowing amber chevron arrows pointing into the turn
                        for (int k = -1; k <= 1; k += 2)
                        {
                            Vector3 cBase = signPos + Vector3.up * 1.85f + boardForward * 0.09f + boardRight * (k * 0.32f);
                            CreateWorldPart(PrimitiveType.Cube, decoRoot, "ChevronTop",
                                cBase + Vector3.up * 0.15f,
                                signRot * Quaternion.Euler(0f, 0f, outerSign * 36f),
                                new Vector3(0.20f, 0.44f, 0.05f), chevronGlowMat, castShadows: false);
                            CreateWorldPart(PrimitiveType.Cube, decoRoot, "ChevronBot",
                                cBase - Vector3.up * 0.15f,
                                signRot * Quaternion.Euler(0f, 0f, -outerSign * 36f),
                                new Vector3(0.20f, 0.44f, 0.05f), chevronGlowMat, castShadows: false);
                        }
                    }
                }

                // 4. Fluffy Hand-Drawn Stylized Cartoon Trees & Colorful Sidewalk Flower Planters
                if (accumDist >= nextTreeDist)
                {
                    nextTreeDist += 7.2f;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        // Sidewalk colorful flower box
                        Vector3 boxPos = mid + right * (side * 10.60f);
                        if (!OverlapsAnyBuilding(boxPos, 1.0f, buildings))
                        {
                            CreateWorldPart(PrimitiveType.Cube, decoRoot, "FlowerBox",
                                boxPos + Vector3.up * 0.25f, rot, new Vector3(0.82f, 0.42f, 1.60f), planterMat);
                            int flIdx = rng.Next(FlowerPalette.Length);
                            int lfIdx = rng.Next(TreeCrownPalette.Length);
                            Material flMat = GetCartoonMat($"Flower_{flIdx}", FlowerPalette[flIdx], 1.8f);
                            Material leafMat = GetCartoonMat($"TreeCrown_{lfIdx}", TreeCrownPalette[lfIdx], 2.2f);
                            CreateWorldPart(PrimitiveType.Sphere, decoRoot, "BushLeaf",
                                boxPos + Vector3.up * 0.60f, Quaternion.identity, new Vector3(0.92f, 0.52f, 1.32f), leafMat);
                            CreateWorldPart(PrimitiveType.Sphere, decoRoot, "BlossomA",
                                boxPos + Vector3.up * 0.86f + fwd * 0.34f, Quaternion.identity, new Vector3(0.34f, 0.30f, 0.34f), flMat, castShadows: false);
                            CreateWorldPart(PrimitiveType.Sphere, decoRoot, "BlossomB",
                                boxPos + Vector3.up * 0.84f - fwd * 0.34f, Quaternion.identity, new Vector3(0.30f, 0.28f, 0.30f), flMat, castShadows: false);
                        }

                        // Lush multi-puff cartoon tree on sunlit meadow grass (well clear of buildings!)
                        float lawnDist = 14.5f + (float)rng.NextDouble() * 6.5f;
                        Vector3 treePos = mid + right * (side * lawnDist);
                        if (!OverlapsAnyBuilding(treePos, 2.5f, buildings))
                        {
                            BuildCartoonTree(decoRoot, treePos, trunkMat, rng);
                        }
                    }
                }

                // 5. Festive Overhead Carnival Pennant Bunting across select straight tiles
                if (!isTurn && !isInitialStartTile && !placedBunting && tileIdx % 2 == 1 && accumDist >= 16f)
                {
                    placedBunting = true;
                    BuildOverheadPennantBunting(decoRoot, mid, right, rot, poleMat);
                }
            }
        }

        private static void BuildCartoonTree(Transform parent, Vector3 basePos, Material trunkMat, System.Random rng)
        {
            float scale = 0.88f + (float)rng.NextDouble() * 0.45f;
            int colorIdx = rng.Next(TreeCrownPalette.Length);
            Material crownMat = GetCartoonMat($"TreeCrown_{colorIdx}", TreeCrownPalette[colorIdx], 2.5f);
            Color hiCol = Color.Lerp(TreeCrownPalette[colorIdx], new Color(0.90f, 0.96f, 0.34f, 1f), 0.35f);
            Material crownHiMat = GetCartoonMat($"TreeCrownHi_{colorIdx}", hiCol, 2.3f);

            CreateWorldPart(PrimitiveType.Cylinder, parent, "TreeTrunk",
                basePos + Vector3.up * (1.25f * scale), Quaternion.identity,
                new Vector3(0.50f * scale, 1.25f * scale, 0.50f * scale), trunkMat);

            // Multi-puff Ghibli/Animal-Crossing cartoon canopy
            CreateWorldPart(PrimitiveType.Sphere, parent, "TreePuffMain",
                basePos + Vector3.up * (3.15f * scale), Quaternion.identity,
                Vector3.one * (2.65f * scale), crownMat);
            CreateWorldPart(PrimitiveType.Sphere, parent, "TreePuffSun",
                basePos + new Vector3(-0.75f * scale, 3.65f * scale, -0.55f * scale), Quaternion.identity,
                Vector3.one * (1.85f * scale), crownHiMat);
            CreateWorldPart(PrimitiveType.Sphere, parent, "TreePuffSide",
                basePos + new Vector3(0.85f * scale, 2.85f * scale, 0.65f * scale), Quaternion.identity,
                Vector3.one * (1.75f * scale), crownMat);
        }

        private static void BuildOverheadPennantBunting(Transform parent, Vector3 center, Vector3 right, Quaternion rot, Material poleMat)
        {
            const float poleSpan = 10.1f;
            const float height = 6.6f;

            CreateWorldPart(PrimitiveType.Cylinder, parent, "BuntingPoleL",
                center - right * poleSpan + Vector3.up * (height * 0.5f), Quaternion.identity,
                new Vector3(0.24f, height * 0.5f, 0.24f), poleMat);
            CreateWorldPart(PrimitiveType.Cylinder, parent, "BuntingPoleR",
                center + right * poleSpan + Vector3.up * (height * 0.5f), Quaternion.identity,
                new Vector3(0.24f, height * 0.5f, 0.24f), poleMat);

            int flagCount = 11;
            for (int f = 0; f < flagCount; f++)
            {
                float t = (f + 0.5f) / flagCount;
                float x = Mathf.Lerp(-poleSpan + 0.8f, poleSpan - 0.8f, t);
                float droop = Mathf.Sin(t * Mathf.PI) * 0.95f;
                Vector3 flagPos = center + right * x + Vector3.up * (height - droop - 0.25f);

                Material fMat = GetCartoonMat($"Pennant_{f % BannerColors.Length}", BannerColors[f % BannerColors.Length], 2.0f);
                CreateWorldPart(PrimitiveType.Cube, parent, $"Pennant_{f}",
                    flagPos, rot * Quaternion.Euler(0f, 0f, 45f),
                    new Vector3(0.82f, 0.82f, 0.08f), fMat);
            }
        }

        private static void BuildStartingGridAndGantry(Transform decoRoot)
        {
            Material blackMat = GetCartoonMat("StartCheckBlack", new Color(0.11f, 0.13f, 0.20f, 1f), 0f, useFlatCel: true);
            Material whiteMat = GetCartoonMat("StartCheckWhite", new Color(0.99f, 0.97f, 0.92f, 1f), 0f, useFlatCel: true);
            Material goldMat = GetCartoonMat("StartGold", new Color(1.00f, 0.78f, 0.16f, 1f), 2.2f);
            Material redMat = GetCartoonMat("StartRed", new Color(0.95f, 0.24f, 0.24f, 1f), 2.2f);
            Material navyMat = GetCartoonMat("StartNavy", new Color(0.14f, 0.18f, 0.30f, 1f), 2.2f);
            Material glowGreen = GetEmissiveMat("StartLightGreen", new Color(0.35f, 1.55f, 0.55f, 1f));
            Material glowAmber = GetEmissiveMat("StartLightAmber", new Color(1.65f, 1.15f, 0.18f, 1f));

            // 1. Crisp 2-row checkered start/finish strip painted across the asphalt ahead of the 4 cars
            float startLineZ = -5.4f;
            int cols = 16;
            float tileW = (RoadHalfWidth * 2f - 0.8f) / cols;
            float tileD = 0.88f;
            for (int r = 0; r < 2; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    float x = -(RoadHalfWidth - 0.4f) + (c + 0.5f) * tileW;
                    float z = startLineZ + (r - 0.5f) * tileD;
                    Material m = ((r + c) % 2 == 0) ? whiteMat : blackMat;
                    CreateWorldPart(PrimitiveType.Cube, decoRoot, "CheckTile",
                        new Vector3(x, 0.032f, z), Quaternion.identity,
                        new Vector3(tileW, 0.02f, tileD), m, castShadows: false);
                }
            }

            // 2. Clean painted starting-grid brackets framing each of the 4 car spawn lanes (-6, -2, +2, +6)
            float[] laneXs = { -6f, -2f, 2f, 6f };
            foreach (float lx in laneXs)
            {
                CreateWorldPart(PrimitiveType.Cube, decoRoot, "GridFront",
                    new Vector3(lx, 0.03f, -6.75f), Quaternion.identity,
                    new Vector3(2.90f, 0.02f, 0.24f), whiteMat, castShadows: false);
                CreateWorldPart(PrimitiveType.Cube, decoRoot, "GridLeft",
                    new Vector3(lx - 1.38f, 0.03f, -7.50f), Quaternion.identity,
                    new Vector3(0.22f, 0.02f, 1.65f), whiteMat, castShadows: false);
                CreateWorldPart(PrimitiveType.Cube, decoRoot, "GridRight",
                    new Vector3(lx + 1.38f, 0.03f, -7.50f), Quaternion.identity,
                    new Vector3(0.22f, 0.02f, 1.65f), whiteMat, castShadows: false);
            }

            // 3. Hero Overhead Arcade Racing Gantry framing the top of the starting shot (z = +0.5, zero car obstruction)
            float gantryZ = 0.5f;
            float span = 9.75f;
            float archY = 4.65f;

            for (int side = -1; side <= 1; side += 2)
            {
                float px = side * span;
                CreateWorldPart(PrimitiveType.Cube, decoRoot, "GantryBase",
                    new Vector3(px, 0.42f, gantryZ), Quaternion.identity, new Vector3(1.1f, 0.84f, 1.1f), navyMat);
                CreateWorldPart(PrimitiveType.Cube, decoRoot, "GantryPillarLow",
                    new Vector3(px, 1.75f, gantryZ), Quaternion.identity, new Vector3(0.64f, 1.85f, 0.64f), redMat);
                CreateWorldPart(PrimitiveType.Cube, decoRoot, "GantryPillarTop",
                    new Vector3(px, 3.60f, gantryZ), Quaternion.identity, new Vector3(0.64f, 1.85f, 0.64f), whiteMat);
            }

            CreateWorldPart(PrimitiveType.Cube, decoRoot, "GantryBeam",
                new Vector3(0f, archY, gantryZ), Quaternion.identity, new Vector3(span * 2f + 1.1f, 0.96f, 0.68f), navyMat);
            CreateWorldPart(PrimitiveType.Cube, decoRoot, "GantryTrimTop",
                new Vector3(0f, archY + 0.54f, gantryZ), Quaternion.identity, new Vector3(span * 2f + 1.25f, 0.16f, 0.76f), goldMat);
            CreateWorldPart(PrimitiveType.Cube, decoRoot, "GantryTrimBot",
                new Vector3(0f, archY - 0.54f, gantryZ), Quaternion.identity, new Vector3(span * 2f + 1.25f, 0.16f, 0.76f), redMat);

            for (int l = -2; l <= 2; l++)
            {
                Material lightMat = (l == 0) ? glowGreen : glowAmber;
                CreateWorldPart(PrimitiveType.Sphere, decoRoot, $"GantryLight_{l}",
                    new Vector3(l * 2.4f, archY, gantryZ - 0.40f), Quaternion.identity,
                    new Vector3(0.46f, 0.46f, 0.28f), lightMat, castShadows: false);
            }

            // 4. Twin hero retro glowing lamps in the starting alley gaps flanking the checkered line
            Material poleMat = GetCartoonMat("LampPole", new Color(0.18f, 0.22f, 0.32f, 1f), 2.0f);
            Material bulbGlowMat = GetEmissiveMat("LampGlow", new Color(1.65f, 1.42f, 0.78f, 1f));
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 lampBase = new Vector3(side * 10.25f, 0f, -2.5f);
                CreateWorldPart(PrimitiveType.Cylinder, decoRoot, "StartLampPost",
                    lampBase + Vector3.up * 2.0f, Quaternion.identity,
                    new Vector3(0.19f, 2.0f, 0.19f), poleMat);
                CreateWorldPart(PrimitiveType.Cube, decoRoot, "StartLampArm",
                    lampBase + Vector3.up * 3.95f - Vector3.right * (side * 0.52f), Quaternion.identity,
                    new Vector3(1.10f, 0.14f, 0.14f), poleMat);
                CreateWorldPart(PrimitiveType.Sphere, decoRoot, "StartLampGlobe",
                    lampBase + Vector3.up * 3.72f - Vector3.right * (side * 0.98f), Quaternion.identity,
                    new Vector3(0.54f, 0.54f, 0.54f), bulbGlowMat, castShadows: false);
            }

            // 5. F-095 / F-096: Cursed Road Mode Start props & Haunted Carnival Horizon (Bunny Tunnel removed).
            CursedLandmarkBuilder.SpawnChevronSign(decoRoot, new Vector3(-11.2f, 0f, 10f), Quaternion.Euler(0f, 20f, 0f), 1.15f);
            CursedLandmarkBuilder.SpawnChevronSign(decoRoot, new Vector3(11.2f, 0f, 10f), Quaternion.Euler(0f, -20f, 0f), 1.15f);
            CursedLandmarkBuilder.SpawnCursedToyBlock(decoRoot, new Vector3(-12.5f, 0f, -1f), Quaternion.Euler(0f, 18f, 0f), 1.25f);
            CursedLandmarkBuilder.SpawnCursedToyBlock(decoRoot, new Vector3(12.5f, 0f, -1f), Quaternion.Euler(0f, -22f, 0f), 1.25f);
            CursedLandmarkBuilder.SpawnHauntedCarnivalHorizon(decoRoot, new Vector3(0f, -4f, 55f), 185f);
        }

        public static void EnsureAmbientSunMotes()
        {
            GameObject target = GameObject.FindGameObjectWithTag("CameraObjective");
            if (target == null || target.transform.Find("AmbientSunMotes") != null) return;

            GameObject moteObj = new GameObject("AmbientSunMotes");
            moteObj.transform.SetParent(target.transform, false);
            moteObj.transform.localPosition = new Vector3(0f, 5.5f, 4f);

            ParticleSystem ps = moteObj.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 6f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 6.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.30f);
            main.maxParticles = 45;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.0f, 0.96f, 0.72f, 0.55f),
                new Color(1.0f, 1.0f, 0.92f, 0.45f));

            var emission = ps.emission;
            emission.rateOverTime = 8f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(26f, 5f, 26f);

            var psRenderer = moteObj.GetComponent<ParticleSystemRenderer>();
            psRenderer.sharedMaterial = CartoonParticleMaterials.GetSoftOrbMaterial(
                "AmbientSunMotes", new Color(1f, 0.96f, 0.78f, 0.85f), additive: true);
            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.25f), new GradientAlphaKey(0.85f, 0.75f), new GradientAlphaKey(0f, 1f) });
            colLife.color = new ParticleSystem.MinMaxGradient(grad);

            ps.Play();
        }

        private static bool OverlapsAnyBuilding(Vector3 worldPos, float margin, List<OrientedBuilding> buildings)
        {
            for (int i = 0; i < buildings.Count; i++)
            {
                Bounds b = buildings[i].WorldBounds;
                if (worldPos.x >= b.min.x - margin && worldPos.x <= b.max.x + margin &&
                    worldPos.z >= b.min.z - margin && worldPos.z <= b.max.z + margin)
                    return true;
            }
            return false;
        }

        private static GameObject CreateWorldPart(
            PrimitiveType type,
            Transform parent,
            string name,
            Vector3 worldPos,
            Quaternion worldRot,
            Vector3 worldScale,
            Material mat,
            bool castShadows = true)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Collider col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);

            go.transform.position = worldPos;
            go.transform.rotation = worldRot;
            go.transform.localScale = worldScale;
            go.transform.SetParent(parent, true);

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                if (mat != null) mr.sharedMaterial = mat;
                mr.shadowCastingMode = castShadows
                    ? UnityEngine.Rendering.ShadowCastingMode.On
                    : UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return go;
        }

        private static Material GetCartoonMat(string key, Color color, float outlinePixels, bool useFlatCel = false)
        {
            if (SharedPalette.TryGetValue(key, out Material cached) && cached != null)
                return cached;

            Shader shader = useFlatCel
                ? (Shader.Find("MotorBrawl/URP/WorldToonCel") ?? Shader.Find("Universal Render Pipeline/Lit"))
                : (Shader.Find("MotorBrawl/URP/CarToonOutline") ?? Shader.Find("Universal Render Pipeline/Lit"));

            Material mat = new Material(shader);
            mat.name = "MB_Deco_" + key;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            else mat.color = color;

            if (!useFlatCel)
            {
                if (mat.HasProperty("_SunTint")) mat.SetColor("_SunTint", new Color(1.07f, 1.02f, 0.92f, 1f));
                if (mat.HasProperty("_ShadeColor")) mat.SetColor("_ShadeColor", new Color(0.56f, 0.65f, 0.88f, 1f));
                if (mat.HasProperty("_OutlineColor")) mat.SetColor("_OutlineColor", new Color(0.07f, 0.06f, 0.12f, 1f));
                if (mat.HasProperty("_OutlinePixels")) mat.SetFloat("_OutlinePixels", outlinePixels);
                if (mat.HasProperty("_OutlineWidth")) mat.SetFloat("_OutlineWidth", 0.02f);
                if (mat.HasProperty("_InnerInkStrength")) mat.SetFloat("_InnerInkStrength", 0.12f);
            }
            else
            {
                if (mat.HasProperty("_SunTint")) mat.SetColor("_SunTint", new Color(1.06f, 1.02f, 0.93f, 1f));
                if (mat.HasProperty("_ShadeColor")) mat.SetColor("_ShadeColor", new Color(0.56f, 0.65f, 0.88f, 1f));
                if (mat.HasProperty("_BrightnessLift")) mat.SetFloat("_BrightnessLift", 1.05f);
            }

            SharedPalette[key] = mat;
            return mat;
        }

        private static Material GetEmissiveMat(string key, Color hdrColor)
        {
            if (SharedPalette.TryGetValue(key, out Material cached) && cached != null)
                return cached;

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            Material mat = new Material(shader);
            mat.name = "MB_Glow_" + key;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", hdrColor);
            else mat.color = hdrColor;

            SharedPalette[key] = mat;
            return mat;
        }
    }

    /// <summary>
    /// F-034: Loops the Main Menu's 3D red-and-cream racing curbs continuously in +Z at the exact same speed
    /// as the scrolling grass shader and roadside villas.
    /// </summary>
    public class MenuGroundScroller : MonoBehaviour
    {
        public float ScrollSpeedZ = 34f;
        public float WrapPeriodZ = 6.4f;
        private float _offsetZ;

        private void Update()
        {
            if (WrapPeriodZ <= 0.01f) return;
            _offsetZ = (_offsetZ + ScrollSpeedZ * Time.deltaTime) % WrapPeriodZ;
            Vector3 p = transform.localPosition;
            p.z = _offsetZ;
            transform.localPosition = p;
        }
    }
}
