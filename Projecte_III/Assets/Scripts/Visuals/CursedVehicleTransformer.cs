using System.Collections.Generic;
using MotorBrawl.Online;
using UnityEngine;

namespace MotorBrawl.Visuals
{
    public enum CursedVehicleArchetype
    {
        RubberDuckKart = 0,
        PorcelainToiletKart = 1,
        SpookyMysteryVan = 2,
        CursedToyBuggy = 3
    }

    /// <summary>
    /// F-095 (feature/newStyle): Replaces boxy vehicle shells visually with absurd 1998 PS1 bootleg
    /// vehicles featuring live unsettling twitching bloodshot eyes:
    /// - Slot 0 (P1): Giant Cursed Rubber Duck Kart (bloodshot eyes, orange bill, twin flame exhausts)
    /// - Slot 1 (P2): Rolling Porcelain Toilet Kart (open lid, splashing blue water, staring cistern eyes)
    /// - Slot 2 (P3): Spooky Purple Mystery Van (slime splats, haunted curtains, roof AC, windshield eyes)
    /// - Slot 3 (P4): Cursed Smiling Toy Buggy (crooked teeth grille, clown nose, heterochromia eyes)
    /// Keeps original chassis MeshRenderer & DefaultMaterial untouched for physics/tests/HUD color sync,
    /// adds ZERO colliders, appends rig as last child (zero GetChild index shifts), and uses 100% cached
    /// static materials + MaterialPropertyBlock accent tinting -> ZERO leaked GPU materials!
    /// </summary>
    public sealed class CursedVehicleTransformer : MonoBehaviour
    {
        public CursedVehicleArchetype Archetype { get; private set; }
        public GameObject VisualRigRoot => _rigRoot;

        private Transform _chassisRoot;
        private MeshRenderer _originalBodyRenderer;
        private VehicleTriggerAndCollisionEvents _vehicleEvents;
        private GameObject _rigRoot;
        private readonly List<Transform> _eyeTransforms = new List<Transform>();
        private readonly List<Quaternion> _eyeBaseRotations = new List<Quaternion>();
        private readonly List<MeshRenderer> _accentRenderers = new List<MeshRenderer>();
        private Transform _flameLeft;
        private Transform _flameRight;
        private Transform _waterSplashOrb;
        private Transform _roofSpinner;
        private MaterialPropertyBlock _accentMpb;

        private bool _isMenuHeroCar;
        private float _twitchTimer;
        private float _stareAtCameraTimer;
        private Vector2 _twitchOffset;
        private float _colorSyncTimer;
        private int _seed;

        public static CursedVehicleTransformer AttachToPlayerCar(GameObject carRoot, int slotIndex)
        {
            if (carRoot == null) return null;
            CursedVehicleTransformer existing = carRoot.GetComponent<CursedVehicleTransformer>();
            if (existing != null) return existing;
            CursedVehicleTransformer comp = carRoot.AddComponent<CursedVehicleTransformer>();
            comp.Initialize((CursedVehicleArchetype)(Mathf.Abs(slotIndex) % 4), isMenuHero: false, slotIndex);
            return comp;
        }

        public static CursedVehicleTransformer AttachToMenuCar(GameObject carRoot, int index)
        {
            if (carRoot == null) return null;
            CursedVehicleTransformer existing = carRoot.GetComponent<CursedVehicleTransformer>();
            if (existing != null) return existing;
            CursedVehicleTransformer comp = carRoot.AddComponent<CursedVehicleTransformer>();
            // Left car = Giant Cursed Rubber Duck, Right car = Rolling Porcelain Toilet Kart!
            CursedVehicleArchetype arch = (index % 2 == 0)
                ? CursedVehicleArchetype.RubberDuckKart
                : CursedVehicleArchetype.PorcelainToiletKart;
            comp.Initialize(arch, isMenuHero: true, index);
            return comp;
        }

        private void Initialize(CursedVehicleArchetype archetype, bool isMenuHero, int slotIndex)
        {
            Archetype = archetype;
            _isMenuHeroCar = isMenuHero;
            _seed = slotIndex * 37 + 11;
            _twitchTimer = 0.6f + (slotIndex % 4) * 0.35f;
            _accentMpb = new MaterialPropertyBlock();

            _vehicleEvents = GetComponent<VehicleTriggerAndCollisionEvents>();
            _chassisRoot = transform.Find("vehicleChasis");
            if (_chassisRoot == null) _chassisRoot = transform;

            if (!isMenuHero && _chassisRoot.childCount > 0)
            {
                _originalBodyRenderer = _chassisRoot.GetChild(0).GetComponent<MeshRenderer>();
            }
            else if (isMenuHero)
            {
                // Find the main body mesh on Menu hero car (largest non-wheel mesh)
                MeshRenderer[] mrs = GetComponentsInChildren<MeshRenderer>(true);
                float bestVol = -1f;
                for (int i = 0; i < mrs.Length; i++)
                {
                    if (mrs[i] == null) continue;
                    string n = mrs[i].name.ToLowerInvariant();
                    if (n.Contains("wheel") || n.Contains("rueda") || n.Contains("tire")) continue;
                    Vector3 sz = mrs[i].bounds.size;
                    float vol = sz.x * sz.y * sz.z;
                    if (vol > bestVol)
                    {
                        bestVol = vol;
                        _originalBodyRenderer = mrs[i];
                    }
                }
            }

            BuildCursedRig();
            ApplyActiveState();
            SyncAccentColor();
        }

        private void BuildCursedRig()
        {
            Transform existing = _chassisRoot.Find("MB_CursedVehicleRig");
            if (existing != null) Destroy(existing.gameObject);

            _rigRoot = new GameObject("MB_CursedVehicleRig");
            _rigRoot.transform.SetParent(_chassisRoot, false);
            _rigRoot.transform.SetAsLastSibling();

            // Measure chassis bounding box so rig fits identically on both Gameplay Cars and Menu Hero Cars!
            Vector3 rigCenter = new Vector3(0f, 0.28f, 0f);
            float scaleMul = 1.0f;
            if (_originalBodyRenderer != null)
            {
                MeshFilter mf = _originalBodyRenderer.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    Bounds lb = mf.sharedMesh.bounds;
                    Transform bt = _originalBodyRenderer.transform;
                    Vector3 worldMin = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
                    Vector3 worldMax = new Vector3(float.MinValue, float.MinValue, float.MinValue);
                    Vector3 c = lb.center;
                    Vector3 e = lb.extents;
                    for (int sx = -1; sx <= 1; sx += 2)
                    for (int sy = -1; sy <= 1; sy += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        Vector3 p = _chassisRoot.InverseTransformPoint(bt.TransformPoint(c + new Vector3(sx * e.x, sy * e.y, sz * e.z)));
                        worldMin = Vector3.Min(worldMin, p);
                        worldMax = Vector3.Max(worldMax, p);
                    }
                    Vector3 span = worldMax - worldMin;
                    if (span.x > 0.4f && span.z > 0.6f)
                    {
                        rigCenter = new Vector3((worldMin.x + worldMax.x) * 0.5f, worldMin.y + 0.06f, (worldMin.z + worldMax.z) * 0.5f);
                        bool isLobbyScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name.Contains("Building Scene");
                        if (_isMenuHeroCar)
                            scaleMul = Mathf.Clamp(span.x / 2.75f, 0.58f, 0.88f);
                        else if (isLobbyScene)
                            scaleMul = Mathf.Clamp(span.x / 2.48f, 0.64f, 0.86f);
                        else
                            scaleMul = Mathf.Clamp(span.x / 2.08f, 0.76f, 1.18f);
                    }
                }
            }

            _rigRoot.transform.localPosition = rigCenter;
            _rigRoot.transform.localRotation = Quaternion.identity;
            _rigRoot.transform.localScale = Vector3.one * scaleMul;

            // If this is a Menu Hero Car whose chassis faces -Z or rotated, keep rig aligned with chassis +Z!
            _eyeTransforms.Clear();
            _eyeBaseRotations.Clear();
            _accentRenderers.Clear();

            switch (Archetype)
            {
                case CursedVehicleArchetype.RubberDuckKart:
                    BuildRubberDuckKart(_rigRoot.transform);
                    break;
                case CursedVehicleArchetype.PorcelainToiletKart:
                    BuildPorcelainToiletKart(_rigRoot.transform);
                    break;
                case CursedVehicleArchetype.SpookyMysteryVan:
                    BuildSpookyMysteryVan(_rigRoot.transform);
                    break;
                default:
                    BuildCursedToyBuggy(_rigRoot.transform);
                    break;
            }
        }

        private void BuildRubberDuckKart(Transform root)
        {
            Texture2D duckTex = CursedAssetFactory.GetPixelDitherTexture("YellowDuck", new Color(1.0f, 0.88f, 0.05f), new Color(0.95f, 0.68f, 0.02f), 0.14f, 11);
            Material duckMat = CursedAssetFactory.GetToonMaterial("RubberDuckYellow", Color.white, duckTex, 3.6f, 1.38f);
            Material beakMat = CursedAssetFactory.GetToonMaterial("DuckOrangeBeak", new Color(1.0f, 0.36f, 0.04f, 1f), null, 3.2f);
            Material chassisMat = CursedAssetFactory.GetToonMaterial("KartChassisDark", new Color(0.14f, 0.12f, 0.20f, 1f), null, 3.0f);
            Material metalMat = CursedAssetFactory.GetToonMaterial("ExhaustMetal", new Color(0.62f, 0.66f, 0.76f, 1f), null, 2.8f);
            Material tailGlowMat = CursedAssetFactory.GetUnlitGlowMaterial("TailLightRed", new Color(1.0f, 0.14f, 0.12f, 1f));
            Material flameMat = CursedAssetFactory.GetUnlitGlowMaterial("ExhaustFlameOrange", new Color(1.0f, 0.56f, 0.08f, 1f));
            Material accentMat = CursedAssetFactory.GetToonMaterial("DuckAccentBand", Color.white, null, 2.6f);

            // Low-poly dark go-kart baseplate + rear bumper
            CursedAssetFactory.CreateVisualPart("KartDeck", root, PrimitiveType.Cube, chassisMat,
                new Vector3(0f, 0.22f, -0.05f), Vector3.zero, new Vector3(1.88f, 0.32f, 3.55f));
            CursedAssetFactory.CreateVisualPart("RearBumper", root, PrimitiveType.Cube, chassisMat,
                new Vector3(0f, 0.42f, -1.78f), Vector3.zero, new Vector3(1.76f, 0.46f, 0.38f));

            // Glowing red retro tail lights + twin exhaust pipes with dancing flames (matching reference photo!)
            CursedAssetFactory.CreateVisualPart("TailLightL", root, PrimitiveType.Sphere, tailGlowMat,
                new Vector3(-0.46f, 0.50f, -1.96f), Vector3.zero, new Vector3(0.28f, 0.26f, 0.14f));
            CursedAssetFactory.CreateVisualPart("TailLightR", root, PrimitiveType.Sphere, tailGlowMat,
                new Vector3(0.46f, 0.50f, -1.96f), Vector3.zero, new Vector3(0.28f, 0.26f, 0.14f));

            CursedAssetFactory.CreateVisualPart("ExhaustL", root, PrimitiveType.Cylinder, metalMat,
                new Vector3(-0.34f, 0.22f, -2.14f), new Vector3(90f, 0f, 0f), new Vector3(0.24f, 0.36f, 0.24f));
            CursedAssetFactory.CreateVisualPart("ExhaustR", root, PrimitiveType.Cylinder, metalMat,
                new Vector3(0.34f, 0.22f, -2.14f), new Vector3(90f, 0f, 0f), new Vector3(0.24f, 0.36f, 0.24f));
            _flameLeft = CursedAssetFactory.CreateVisualPart("FlameL", root, PrimitiveType.Sphere, flameMat,
                new Vector3(-0.34f, 0.22f, -2.58f), Vector3.zero, new Vector3(0.22f, 0.22f, 0.56f)).transform;
            _flameRight = CursedAssetFactory.CreateVisualPart("FlameR", root, PrimitiveType.Sphere, flameMat,
                new Vector3(0.34f, 0.22f, -2.58f), Vector3.zero, new Vector3(0.22f, 0.22f, 0.56f)).transform;

            // Plump low-poly Rubber Duck torso + upturned tail + side wings
            CursedAssetFactory.CreateVisualPart("DuckTorso", root, PrimitiveType.Sphere, duckMat,
                new Vector3(0f, 0.86f, -0.18f), Vector3.zero, new Vector3(2.05f, 1.32f, 2.95f));
            CursedAssetFactory.CreateVisualPart("DuckTail", root, PrimitiveType.Cube, duckMat,
                new Vector3(0f, 1.24f, -1.48f), new Vector3(-34f, 0f, 0f), new Vector3(1.12f, 0.58f, 1.15f));
            CursedAssetFactory.CreateVisualPart("DuckWingL", root, PrimitiveType.Sphere, duckMat,
                new Vector3(-0.98f, 0.90f, -0.20f), new Vector3(0f, 10f, -16f), new Vector3(0.46f, 0.68f, 1.68f));
            CursedAssetFactory.CreateVisualPart("DuckWingR", root, PrimitiveType.Sphere, duckMat,
                new Vector3(0.98f, 0.90f, -0.20f), new Vector3(0f, -10f, 16f), new Vector3(0.46f, 0.68f, 1.68f));

            // Player-colored racing scarf/collar around duck neck (reflects Lobby color selection!)
            GameObject collar = CursedAssetFactory.CreateVisualPart("DuckColorCollar", root, PrimitiveType.Cylinder, accentMat,
                new Vector3(0f, 1.38f, 0.66f), Vector3.zero, new Vector3(1.24f, 0.16f, 1.24f));
            _accentRenderers.Add(collar.GetComponent<MeshRenderer>());

            // Giant round Duck Head + wide flat Orange Bill
            CursedAssetFactory.CreateVisualPart("DuckHead", root, PrimitiveType.Sphere, duckMat,
                new Vector3(0f, 1.82f, 0.72f), Vector3.zero, new Vector3(1.42f, 1.32f, 1.42f));
            CursedAssetFactory.CreateVisualPart("DuckBillUpper", root, PrimitiveType.Cube, beakMat,
                new Vector3(0f, 1.68f, 1.54f), new Vector3(8f, 0f, 0f), new Vector3(0.86f, 0.26f, 0.88f));
            CursedAssetFactory.CreateVisualPart("DuckBillLower", root, PrimitiveType.Cube, beakMat,
                new Vector3(0f, 1.50f, 1.46f), new Vector3(-12f, 0f, 0f), new Vector3(0.76f, 0.20f, 0.74f));

            // HUGE UNSETTLING BLOODSHOT EYES staring outward & forward!
            AddCursedBloodshotEye(root, "DuckEyeL", new Vector3(-0.56f, 1.98f, 1.12f), new Vector3(0f, -26f, 0f), 0.56f, "Blue", new Color(0.18f, 0.55f, 0.98f));
            AddCursedBloodshotEye(root, "DuckEyeR", new Vector3(0.56f, 1.98f, 1.12f), new Vector3(0f, 26f, 0f), 0.56f, "Blue", new Color(0.18f, 0.55f, 0.98f));
        }

        private void BuildPorcelainToiletKart(Transform root)
        {
            Texture2D porcTex = CursedAssetFactory.GetPixelDitherTexture("Porcelain", new Color(0.92f, 0.89f, 0.82f), new Color(0.76f, 0.72f, 0.64f), 0.16f, 23);
            Material porcMat = CursedAssetFactory.GetToonMaterial("ToiletPorcelain", Color.white, porcTex, 3.6f, 1.15f);
            Material seatMat = CursedAssetFactory.GetToonMaterial("ToiletSeatCream", new Color(0.98f, 0.96f, 0.90f, 1f), null, 3.2f);
            Material waterMat = CursedAssetFactory.GetUnlitGlowMaterial("ToiletSplashBlue", new Color(0.10f, 0.78f, 1.00f, 1f));
            Material chromeMat = CursedAssetFactory.GetToonMaterial("ToiletChrome", new Color(0.78f, 0.84f, 0.92f, 1f), null, 2.5f);
            Material chassisMat = CursedAssetFactory.GetToonMaterial("KartChassisDark", new Color(0.14f, 0.12f, 0.20f, 1f), null, 3.0f);
            Material accentMat = CursedAssetFactory.GetToonMaterial("ToiletAccentBand", Color.white, null, 2.6f);

            // Compact go-kart chassis frame
            CursedAssetFactory.CreateVisualPart("ToiletFrame", root, PrimitiveType.Cube, chassisMat,
                new Vector3(0f, 0.22f, 0f), Vector3.zero, new Vector3(1.86f, 0.28f, 3.25f));

            // Pedestal base + chunky Porcelain Bowl
            CursedAssetFactory.CreateVisualPart("ToiletPedestal", root, PrimitiveType.Cylinder, porcMat,
                new Vector3(0f, 0.58f, 0.24f), Vector3.zero, new Vector3(1.36f, 0.44f, 1.62f));
            CursedAssetFactory.CreateVisualPart("ToiletBowlOuter", root, PrimitiveType.Sphere, porcMat,
                new Vector3(0f, 1.02f, 0.28f), Vector3.zero, new Vector3(1.84f, 0.92f, 2.18f));
            CursedAssetFactory.CreateVisualPart("ToiletSeatRim", root, PrimitiveType.Cylinder, seatMat,
                new Vector3(0f, 1.38f, 0.28f), Vector3.zero, new Vector3(1.86f, 0.12f, 2.16f));

            // Glowing swirling blue toilet water + animated splash orb!
            CursedAssetFactory.CreateVisualPart("ToiletWaterPool", root, PrimitiveType.Cylinder, waterMat,
                new Vector3(0f, 1.44f, 0.28f), Vector3.zero, new Vector3(1.42f, 0.06f, 1.66f));
            _waterSplashOrb = CursedAssetFactory.CreateVisualPart("ToiletSplashCrown", root, PrimitiveType.Sphere, waterMat,
                new Vector3(0f, 1.62f, 0.28f), Vector3.zero, new Vector3(0.62f, 0.46f, 0.62f)).transform;

            // Tall rear Porcelain Cistern Tank + Open Raised Lid + Chrome Flush Handle
            CursedAssetFactory.CreateVisualPart("ToiletTank", root, PrimitiveType.Cube, porcMat,
                new Vector3(0f, 1.42f, -1.16f), Vector3.zero, new Vector3(1.78f, 1.48f, 0.86f));
            CursedAssetFactory.CreateVisualPart("ToiletTankCap", root, PrimitiveType.Cube, seatMat,
                new Vector3(0f, 2.20f, -1.16f), Vector3.zero, new Vector3(1.92f, 0.18f, 0.98f));
            CursedAssetFactory.CreateVisualPart("ToiletRaisedLid", root, PrimitiveType.Cube, seatMat,
                new Vector3(0f, 1.98f, -0.62f), new Vector3(-16f, 0f, 0f), new Vector3(1.56f, 1.18f, 0.14f));
            CursedAssetFactory.CreateVisualPart("FlushHandle", root, PrimitiveType.Cube, chromeMat,
                new Vector3(1.02f, 1.88f, -1.16f), new Vector3(0f, 0f, -14f), new Vector3(0.46f, 0.12f, 0.14f));

            // Player-colored racing stripe wrapped around the toilet tank
            GameObject stripe = CursedAssetFactory.CreateVisualPart("ToiletColorStripe", root, PrimitiveType.Cube, accentMat,
                new Vector3(0f, 1.04f, -1.16f), Vector3.zero, new Vector3(1.86f, 0.26f, 0.94f));
            _accentRenderers.Add(stripe.GetComponent<MeshRenderer>());

            // TWO WIDE BLOODSHOT STARING EYES mounted right on the toilet lid/front so it stares straight ahead!!
            AddCursedBloodshotEye(root, "ToiletEyeL", new Vector3(-0.44f, 2.04f, -0.44f), Vector3.zero, 0.56f, "Green", new Color(0.24f, 0.88f, 0.22f));
            AddCursedBloodshotEye(root, "ToiletEyeR", new Vector3(0.44f, 2.04f, -0.44f), Vector3.zero, 0.56f, "Blue", new Color(0.18f, 0.62f, 1.00f));
        }

        private void BuildSpookyMysteryVan(Transform root)
        {
            Texture2D vanTex = CursedAssetFactory.GetCursedMysteryVanTexture();
            Material vanMat = CursedAssetFactory.GetToonMaterial("SpookyVanBody", Color.white, vanTex, 3.6f, 1.38f);
            Material curtainMat = CursedAssetFactory.GetToonMaterial("HauntedCurtainPink", new Color(0.88f, 0.28f, 0.58f, 1f), null, 2.6f);
            Material acMat = CursedAssetFactory.GetToonMaterial("VanRoofAcWhite", new Color(0.88f, 0.90f, 0.86f, 1f), null, 2.8f);
            Material bumperMat = CursedAssetFactory.GetToonMaterial("VanBumperDark", new Color(0.14f, 0.12f, 0.22f, 1f), null, 3.0f);
            Material headGlow = CursedAssetFactory.GetUnlitGlowMaterial("HeadlightYellow", new Color(1.0f, 0.94f, 0.36f, 1f));
            Material accentMat = CursedAssetFactory.GetToonMaterial("VanAccentTrim", Color.white, null, 2.6f);

            // Tall boxy retro 90s Mystery Camper Van shell
            CursedAssetFactory.CreateVisualPart("VanHull", root, PrimitiveType.Cube, vanMat,
                new Vector3(0f, 1.08f, -0.08f), Vector3.zero, new Vector3(1.98f, 1.72f, 3.74f));
            CursedAssetFactory.CreateVisualPart("VanFrontBumper", root, PrimitiveType.Cube, bumperMat,
                new Vector3(0f, 0.34f, 1.86f), Vector3.zero, new Vector3(2.06f, 0.32f, 0.26f));
            CursedAssetFactory.CreateVisualPart("VanRearBumper", root, PrimitiveType.Cube, bumperMat,
                new Vector3(0f, 0.34f, -2.00f), Vector3.zero, new Vector3(2.06f, 0.32f, 0.26f));

            // White pixelated roof AC unit + haunted pink-curtained side & rear windows
            CursedAssetFactory.CreateVisualPart("RoofAcUnit", root, PrimitiveType.Cube, acMat,
                new Vector3(0f, 2.10f, -0.35f), Vector3.zero, new Vector3(1.16f, 0.34f, 1.12f));
            CursedAssetFactory.CreateVisualPart("RearWindowCurtain", root, PrimitiveType.Cube, curtainMat,
                new Vector3(0f, 1.38f, -1.97f), Vector3.zero, new Vector3(1.48f, 0.68f, 0.08f));
            CursedAssetFactory.CreateVisualPart("SideWindowL", root, PrimitiveType.Cube, curtainMat,
                new Vector3(-1.00f, 1.38f, -0.50f), Vector3.zero, new Vector3(0.08f, 0.62f, 1.85f));
            CursedAssetFactory.CreateVisualPart("SideWindowR", root, PrimitiveType.Cube, curtainMat,
                new Vector3(1.00f, 1.38f, -0.50f), Vector3.zero, new Vector3(0.08f, 0.62f, 1.85f));

            // Glowing retro headlights + player-colored roof stripe
            CursedAssetFactory.CreateVisualPart("HeadlightL", root, PrimitiveType.Cube, headGlow,
                new Vector3(-0.68f, 0.68f, 1.81f), Vector3.zero, new Vector3(0.36f, 0.24f, 0.12f));
            CursedAssetFactory.CreateVisualPart("HeadlightR", root, PrimitiveType.Cube, headGlow,
                new Vector3(0.68f, 0.68f, 1.81f), Vector3.zero, new Vector3(0.36f, 0.24f, 0.12f));

            GameObject roofBand = CursedAssetFactory.CreateVisualPart("VanColorBand", root, PrimitiveType.Cube, accentMat,
                new Vector3(0f, 1.96f, 0.72f), Vector3.zero, new Vector3(2.02f, 0.16f, 1.04f));
            _accentRenderers.Add(roofBand.GetComponent<MeshRenderer>());

            // GIANT UNSETTLING BLOODSHOT EYES staring right through the front windshield!
            AddCursedBloodshotEye(root, "VanEyeL", new Vector3(-0.48f, 1.42f, 1.78f), Vector3.zero, 0.64f, "Amber", new Color(1.00f, 0.56f, 0.10f));
            AddCursedBloodshotEye(root, "VanEyeR", new Vector3(0.48f, 1.42f, 1.78f), Vector3.zero, 0.64f, "Amber", new Color(1.00f, 0.56f, 0.10f));
        }

        private void BuildCursedToyBuggy(Transform root)
        {
            Texture2D pinkTex = CursedAssetFactory.GetPixelDitherTexture("ToyBuggyPink", new Color(0.98f, 0.20f, 0.68f), new Color(0.82f, 0.12f, 0.54f), 0.16f, 59);
            Material bodyMat = CursedAssetFactory.GetToonMaterial("ToyBuggyPink", Color.white, pinkTex, 3.6f, 1.40f);
            Material hoodMat = CursedAssetFactory.GetToonMaterial("ToyBuggyYellow", new Color(1.00f, 0.90f, 0.12f, 1f), null, 3.2f);
            Material teethMat = CursedAssetFactory.GetToonMaterial("CursedTeeth", new Color(0.96f, 0.94f, 0.80f, 1f), null, 2.8f);
            Material noseMat = CursedAssetFactory.GetToonMaterial("ClownNoseRed", new Color(0.98f, 0.10f, 0.16f, 1f), null, 3.0f);
            Material accentMat = CursedAssetFactory.GetToonMaterial("ToyAccentHood", Color.white, null, 2.8f);

            // Chunky low-poly toybox racer chassis & bubbly cabin
            CursedAssetFactory.CreateVisualPart("ToyBase", root, PrimitiveType.Cube, bodyMat,
                new Vector3(0f, 0.62f, 0f), Vector3.zero, new Vector3(1.98f, 0.86f, 3.56f));
            CursedAssetFactory.CreateVisualPart("ToyCabin", root, PrimitiveType.Cube, hoodMat,
                new Vector3(0f, 1.38f, -0.32f), Vector3.zero, new Vector3(1.66f, 0.82f, 1.94f));

            // Player-colored hood racing stripe
            GameObject stripe = CursedAssetFactory.CreateVisualPart("ToyColorStripe", root, PrimitiveType.Cube, accentMat,
                new Vector3(0f, 1.07f, 0.96f), Vector3.zero, new Vector3(0.74f, 0.10f, 1.56f));
            _accentRenderers.Add(stripe.GetComponent<MeshRenderer>());

            // Unsettling crooked grinning teeth bumper + oversized shiny red clown nose!
            for (int t = -2; t <= 2; t++)
            {
                CursedAssetFactory.CreateVisualPart($"Tooth_{t}", root, PrimitiveType.Cube, teethMat,
                    new Vector3(t * 0.30f, 0.42f + (t % 2) * 0.04f, 1.82f), new Vector3(0f, 0f, t * 4f), new Vector3(0.24f, 0.34f, 0.16f));
            }
            CursedAssetFactory.CreateVisualPart("ClownNose", root, PrimitiveType.Sphere, noseMat,
                new Vector3(0f, 0.96f, 1.86f), Vector3.zero, new Vector3(0.50f, 0.50f, 0.50f));

            // Spinning roof pinwheel propeller
            GameObject spinnerRoot = new GameObject("RoofPinwheel");
            spinnerRoot.transform.SetParent(root, false);
            spinnerRoot.transform.localPosition = new Vector3(0f, 1.94f, -0.32f);
            CursedAssetFactory.CreateVisualPart("BladeA", spinnerRoot.transform, PrimitiveType.Cube, noseMat,
                Vector3.zero, Vector3.zero, new Vector3(1.36f, 0.08f, 0.22f));
            CursedAssetFactory.CreateVisualPart("BladeB", spinnerRoot.transform, PrimitiveType.Cube, hoodMat,
                Vector3.zero, new Vector3(0f, 90f, 0f), new Vector3(1.36f, 0.08f, 0.22f));
            _roofSpinner = spinnerRoot.transform;

            // GIANT MISMATCHED HETEROCHROMIA BLOODSHOT EYES perched on top of the windshield!
            AddCursedBloodshotEye(root, "ToyEyeL", new Vector3(-0.46f, 1.78f, 0.68f), new Vector3(0f, -12f, 0f), 0.68f, "Blue", new Color(0.14f, 0.62f, 1.0f));
            AddCursedBloodshotEye(root, "ToyEyeR", new Vector3(0.46f, 1.78f, 0.68f), new Vector3(0f, 12f, 0f), 0.72f, "Green", new Color(0.22f, 0.92f, 0.24f));
        }

        private void AddCursedBloodshotEye(Transform root, string name, Vector3 localPos, Vector3 localEuler, float diameter, string irisKey, Color irisColor)
        {
            Texture2D eyeTex = CursedAssetFactory.GetBloodshotEyeTexture(irisKey, irisColor);
            Material eyeMat = CursedAssetFactory.GetToonMaterial("BloodshotEye_" + irisKey, Color.white, eyeTex, 2.8f, 1.25f);
            // Rotate sphere Y by 90 deg internally so UV (0.5, 0.5) iris faces +Z forward cleanly!
            GameObject eyeSocket = new GameObject(name);
            eyeSocket.transform.SetParent(root, false);
            eyeSocket.transform.localPosition = localPos;
            eyeSocket.transform.localRotation = Quaternion.Euler(localEuler);

            CursedAssetFactory.CreateVisualPart("EyeballMesh", eyeSocket.transform, PrimitiveType.Sphere, eyeMat,
                Vector3.zero, new Vector3(0f, -90f, 0f), Vector3.one * diameter);

            _eyeTransforms.Add(eyeSocket.transform);
            _eyeBaseRotations.Add(eyeSocket.transform.localRotation);
        }

        private void LateUpdate()
        {
            ApplyActiveState();
            if (_rigRoot == null || !_rigRoot.activeSelf) return;

            float dt = Time.unscaledDeltaTime;

            // Animate twin exhaust flames / toilet water splash / toy roof pinwheel
            if (_flameLeft != null && _flameRight != null)
            {
                float flicker = 0.75f + 0.45f * Mathf.Sin(Time.unscaledTime * 28f + _seed);
                _flameLeft.localScale = new Vector3(0.22f, 0.22f, 0.52f * flicker);
                _flameRight.localScale = new Vector3(0.22f, 0.22f, 0.52f * (1.5f - flicker * 0.5f));
            }
            if (_waterSplashOrb != null)
            {
                float bob = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 11f + _seed);
                _waterSplashOrb.localPosition = new Vector3(0f, 1.54f + bob * 0.20f, 0.28f);
                _waterSplashOrb.localScale = new Vector3(0.56f + bob * 0.18f, 0.40f + bob * 0.24f, 0.56f + bob * 0.18f);
            }
            if (_roofSpinner != null)
            {
                _roofSpinner.Rotate(0f, dt * 420f, 0f, Space.Self);
            }

            // Unsettling bloodshot eye twitching + occasional eerie deadpan stare straight at the camera!
            _twitchTimer -= dt;
            if (_twitchTimer <= 0f)
            {
                _twitchTimer = 0.85f + Mathf.Abs(Mathf.Sin(Time.unscaledTime * 7.3f + _seed)) * 1.65f;
                float roll = Mathf.Abs(Mathf.Sin(Time.unscaledTime * 19.1f + _seed * 3.1f));
                if (roll > 0.62f)
                {
                    _stareAtCameraTimer = 0.95f;
                }
                else
                {
                    _twitchOffset = new Vector2(
                        Mathf.Sin(Time.unscaledTime * 31.7f + _seed) * 18f,
                        Mathf.Cos(Time.unscaledTime * 23.3f + _seed) * 12f);
                }
            }

            Camera cam = Camera.main;
            bool stareCam = _stareAtCameraTimer > 0f && cam != null;
            if (_stareAtCameraTimer > 0f) _stareAtCameraTimer -= dt;

            for (int i = 0; i < _eyeTransforms.Count; i++)
            {
                Transform eye = _eyeTransforms[i];
                if (eye == null) continue;
                Quaternion targetLocal;
                if (stareCam)
                {
                    Vector3 toCam = cam.transform.position - eye.position;
                    if (toCam.sqrMagnitude > 0.1f)
                    {
                        Quaternion worldLook = Quaternion.LookRotation(toCam.normalized, Vector3.up);
                        Quaternion desiredLocal = Quaternion.Inverse(eye.parent.rotation) * worldLook;
                        // Clamp so eyeballs don't clip backward through the duck/van head
                        targetLocal = Quaternion.RotateTowards(_eyeBaseRotations[i], desiredLocal, 38f);
                    }
                    else
                    {
                        targetLocal = _eyeBaseRotations[i];
                    }
                }
                else
                {
                    targetLocal = _eyeBaseRotations[i] * Quaternion.Euler(_twitchOffset.y, _twitchOffset.x, 0f);
                }
                eye.localRotation = Quaternion.Slerp(eye.localRotation, targetLocal, Mathf.Clamp01(dt * 18f));
            }

            _colorSyncTimer -= dt;
            if (_colorSyncTimer <= 0f)
            {
                _colorSyncTimer = 0.4f;
                SyncAccentColor();
            }
        }

        private void ApplyActiveState()
        {
            bool showCursed = VisualPolishManager.EnhancedVisualsEnabled;
            if (_rigRoot != null && _rigRoot.activeSelf != showCursed)
                _rigRoot.SetActive(showCursed);
            if (_originalBodyRenderer != null && _originalBodyRenderer.enabled == showCursed)
                _originalBodyRenderer.enabled = !showCursed;
        }

        private void SyncAccentColor()
        {
            if (_accentRenderers.Count == 0) return;

            Color c = new Color(1.0f, 0.22f, 0.56f, 1f);
            string matName = null;
            if (_vehicleEvents != null && _vehicleEvents.DefaultMaterial != null)
                matName = _vehicleEvents.DefaultMaterial.name;
            else if (_originalBodyRenderer != null && _originalBodyRenderer.sharedMaterial != null)
                matName = _originalBodyRenderer.sharedMaterial.name;

            if (!string.IsNullOrEmpty(matName) && matName.IndexOf("Cars_", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                int idx = OnlineCarColorUtility.ResolveColorIndex(matName);
                c = OnlineCarColorUtility.GetSwatchColor(idx);
            }

            if (_accentMpb == null) _accentMpb = new MaterialPropertyBlock();
            for (int i = 0; i < _accentRenderers.Count; i++)
            {
                MeshRenderer mr = _accentRenderers[i];
                if (mr == null) continue;
                mr.GetPropertyBlock(_accentMpb);
                _accentMpb.SetColor("_BaseColor", c);
                _accentMpb.SetColor("_Color", c);
                mr.SetPropertyBlock(_accentMpb);
            }
        }
    }
}
