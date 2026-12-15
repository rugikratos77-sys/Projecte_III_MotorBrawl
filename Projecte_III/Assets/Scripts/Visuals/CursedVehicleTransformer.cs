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

        private struct TintPart
        {
            public MeshRenderer Renderer;
            public float TintStrength;     // 0..1 blend from NeutralBase toward PlayerColor
            public Color NeutralBase;      // Fallback/base blend color (e.g. white for porcelain)
            public bool ComplementaryPop;  // Slight bright/hue contrast for secondary trim
        }

        private Transform _chassisRoot;
        private MeshRenderer _originalBodyRenderer;
        private VehicleTriggerAndCollisionEvents _vehicleEvents;
        private MotorBrawl.Cosmetics.CarHatAttachment _hatAttachment;
        private GameObject _rigRoot;
        private readonly List<Transform> _eyeTransforms = new List<Transform>();
        private readonly List<Quaternion> _eyeBaseRotations = new List<Quaternion>();
        private readonly List<TintPart> _tintParts = new List<TintPart>();
        private Transform _flameLeft;
        private Transform _flameRight;
        private Transform _waterSplashOrb;
        private Transform _roofSpinner;
        private MaterialPropertyBlock _tintMpb;

        public Color CurrentTintColor { get; private set; } = Color.white;
        private string _lastAppliedMatName;
        private bool _hasSyncedColorOnce;

        private bool _isMenuHeroCar;
        private float _twitchTimer;
        private float _stareAtCameraTimer;
        private Vector2 _twitchOffset;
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
            _tintMpb = new MaterialPropertyBlock();

            _vehicleEvents = GetComponent<VehicleTriggerAndCollisionEvents>();
            _hatAttachment = GetComponent<MotorBrawl.Cosmetics.CarHatAttachment>();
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
            SyncVehicleTintColor(force: true);
            if (_hatAttachment != null)
                _hatAttachment.EnsureMountPoint();
        }

        /// <summary>
        /// F-099: Computes the exact hat mount position, rotation, and scale in vehicleChasis local space
        /// tailored to each cursed vehicle archetype (Duck skull crown, Toilet cistern cap, Van front roof,
        /// Toy Buggy flat cabin roof) so every cosmetic hat sits naturally with zero clipping or floating!
        /// </summary>
        public bool TryGetHatMountInChassisSpace(out Vector3 localPos, out Quaternion localRot, out Vector3 localScale)
        {
            localPos = Vector3.zero;
            localRot = Quaternion.identity;
            localScale = Vector3.one * 1.15f;

            if (_rigRoot == null || !_rigRoot.activeInHierarchy || !VisualPolishManager.EnhancedVisualsEnabled)
                return false;

            Vector3 rigLocalPos;
            Quaternion rigLocalRot = Quaternion.identity;
            float hatScaleMul;

            switch (Archetype)
            {
                case CursedVehicleArchetype.RubberDuckKart:
                    // Perched snugly atop DuckHead (center y=1.82, z=0.72, top=2.48) with slight playful tilt
                    rigLocalPos = new Vector3(0f, 2.38f, 0.68f);
                    rigLocalRot = Quaternion.Euler(-5f, 0f, 0f);
                    hatScaleMul = 1.08f;
                    break;

                case CursedVehicleArchetype.PorcelainToiletKart:
                    // Centered squarely atop flat ToiletTankCap (y=2.26, z=-1.12) cleanly framing the staring lid eyes!
                    rigLocalPos = new Vector3(0f, 2.24f, -1.12f);
                    rigLocalRot = Quaternion.identity;
                    hatScaleMul = 1.10f;
                    break;

                case CursedVehicleArchetype.SpookyMysteryVan:
                    // Seated cleanly atop the front VanColorBand roof (y=2.03, z=0.72), clear of rear AC & right above windshield eyes!
                    rigLocalPos = new Vector3(0f, 2.03f, 0.72f);
                    rigLocalRot = Quaternion.identity;
                    hatScaleMul = 1.18f;
                    break;

                default: // CursedToyBuggy
                    // Seated dead-center atop flat ToyCabin roof (y=1.78, z=-0.32), right behind the bulging eyes!
                    rigLocalPos = new Vector3(0f, 1.78f, -0.32f);
                    rigLocalRot = Quaternion.identity;
                    hatScaleMul = 1.16f;
                    break;
            }

            Vector3 rigScale = _rigRoot.transform.localScale;
            localPos = _rigRoot.transform.localPosition
                + _rigRoot.transform.localRotation * Vector3.Scale(rigLocalPos, rigScale);
            localRot = _rigRoot.transform.localRotation * rigLocalRot;
            float uniformRig = Mathf.Max(0.45f, Mathf.Abs(rigScale.x));
            localScale = Vector3.one * (hatScaleMul * uniformRig);
            return true;
        }

        private void RegisterTintPart(GameObject go, float tintStrength, Color neutralBase, bool complementaryPop = false)
        {
            if (go == null) return;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr == null) return;
            _tintParts.Add(new TintPart
            {
                Renderer = mr,
                TintStrength = tintStrength,
                NeutralBase = neutralBase,
                ComplementaryPop = complementaryPop
            });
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
                            scaleMul = Mathf.Clamp(span.x / 2.72f, 0.58f, 0.78f);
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
            _tintParts.Clear();
            _roofSpinner = null;
            _flameLeft = null;
            _flameRight = null;
            _waterSplashOrb = null;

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
            // F-097: Neutral bright Bayer-dithered feather texture so player color tints the entire Rubber Duck cleanly!
            Texture2D duckTex = CursedAssetFactory.GetPixelDitherTexture("DuckNeutralFeather", new Color(0.98f, 0.96f, 0.92f), new Color(0.84f, 0.80f, 0.74f), 0.14f, 11);
            Material duckMat = CursedAssetFactory.GetToonMaterial("RubberDuckTintable", Color.white, duckTex, 3.6f, 1.32f);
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

            // Glowing red retro tail lights + twin exhaust pipes with dancing flames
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

            // Plump low-poly Rubber Duck torso + upturned tail + side wings (all tinted by player color!)
            Color duckBase = new Color(1.0f, 0.90f, 0.20f, 1f);
            RegisterTintPart(CursedAssetFactory.CreateVisualPart("DuckTorso", root, PrimitiveType.Sphere, duckMat,
                new Vector3(0f, 0.86f, -0.18f), Vector3.zero, new Vector3(2.05f, 1.32f, 2.95f)), 0.92f, duckBase);
            RegisterTintPart(CursedAssetFactory.CreateVisualPart("DuckTail", root, PrimitiveType.Cube, duckMat,
                new Vector3(0f, 1.24f, -1.48f), new Vector3(-34f, 0f, 0f), new Vector3(1.12f, 0.58f, 1.15f)), 0.92f, duckBase);
            RegisterTintPart(CursedAssetFactory.CreateVisualPart("DuckWingL", root, PrimitiveType.Sphere, duckMat,
                new Vector3(-0.98f, 0.90f, -0.20f), new Vector3(0f, 10f, -16f), new Vector3(0.46f, 0.68f, 1.68f)), 0.85f, duckBase, complementaryPop: true);
            RegisterTintPart(CursedAssetFactory.CreateVisualPart("DuckWingR", root, PrimitiveType.Sphere, duckMat,
                new Vector3(0.98f, 0.90f, -0.20f), new Vector3(0f, -10f, 16f), new Vector3(0.46f, 0.68f, 1.68f)), 0.85f, duckBase, complementaryPop: true);

            // Contrast racing scarf/collar around duck neck
            GameObject collar = CursedAssetFactory.CreateVisualPart("DuckColorCollar", root, PrimitiveType.Cylinder, accentMat,
                new Vector3(0f, 1.38f, 0.66f), Vector3.zero, new Vector3(1.24f, 0.16f, 1.24f));
            RegisterTintPart(collar, 1.0f, Color.white, complementaryPop: true);

            // Giant round Duck Head + wide flat Orange Bill
            RegisterTintPart(CursedAssetFactory.CreateVisualPart("DuckHead", root, PrimitiveType.Sphere, duckMat,
                new Vector3(0f, 1.82f, 0.72f), Vector3.zero, new Vector3(1.42f, 1.32f, 1.42f)), 0.92f, duckBase);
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
            Texture2D porcTex = CursedAssetFactory.GetPixelDitherTexture("PorcelainNeutral", new Color(0.97f, 0.96f, 0.94f), new Color(0.82f, 0.80f, 0.78f), 0.14f, 23);
            Material porcMat = CursedAssetFactory.GetToonMaterial("ToiletPorcelainTintable", Color.white, porcTex, 3.6f, 1.24f);
            Material seatMat = CursedAssetFactory.GetToonMaterial("ToiletSeatTintable", Color.white, null, 3.2f, 1.20f);
            Material waterMat = CursedAssetFactory.GetUnlitGlowMaterial("ToiletSplashBlue", new Color(0.10f, 0.78f, 1.00f, 1f));
            Material chromeMat = CursedAssetFactory.GetToonMaterial("ToiletChrome", new Color(0.78f, 0.84f, 0.92f, 1f), null, 2.5f);
            Material chassisMat = CursedAssetFactory.GetToonMaterial("KartChassisDark", new Color(0.14f, 0.12f, 0.20f, 1f), null, 3.0f);
            Material accentMat = CursedAssetFactory.GetToonMaterial("ToiletAccentBand", Color.white, null, 2.6f);

            // Compact go-kart chassis frame
            CursedAssetFactory.CreateVisualPart("ToiletFrame", root, PrimitiveType.Cube, chassisMat,
                new Vector3(0f, 0.22f, 0f), Vector3.zero, new Vector3(1.86f, 0.28f, 3.25f));

            // Pedestal base + chunky Porcelain Bowl (tinted visibly by player color while keeping ceramic sheen!)
            Color creamBase = new Color(0.96f, 0.94f, 0.88f, 1f);
            RegisterTintPart(CursedAssetFactory.CreateVisualPart("ToiletPedestal", root, PrimitiveType.Cylinder, porcMat,
                new Vector3(0f, 0.58f, 0.24f), Vector3.zero, new Vector3(1.36f, 0.44f, 1.62f)), 0.78f, creamBase);
            RegisterTintPart(CursedAssetFactory.CreateVisualPart("ToiletBowlOuter", root, PrimitiveType.Sphere, porcMat,
                new Vector3(0f, 1.02f, 0.28f), Vector3.zero, new Vector3(1.84f, 0.92f, 2.18f)), 0.78f, creamBase);
            RegisterTintPart(CursedAssetFactory.CreateVisualPart("ToiletSeatRim", root, PrimitiveType.Cylinder, seatMat,
                new Vector3(0f, 1.38f, 0.28f), Vector3.zero, new Vector3(1.86f, 0.12f, 2.16f)), 0.45f, Color.white);

            // Glowing swirling blue toilet water + animated splash orb!
            CursedAssetFactory.CreateVisualPart("ToiletWaterPool", root, PrimitiveType.Cylinder, waterMat,
                new Vector3(0f, 1.44f, 0.28f), Vector3.zero, new Vector3(1.42f, 0.06f, 1.66f));
            _waterSplashOrb = CursedAssetFactory.CreateVisualPart("ToiletSplashCrown", root, PrimitiveType.Sphere, waterMat,
                new Vector3(0f, 1.62f, 0.28f), Vector3.zero, new Vector3(0.62f, 0.46f, 0.62f)).transform;

            // Tall rear Porcelain Cistern Tank + Open Raised Lid + Chrome Flush Handle
            RegisterTintPart(CursedAssetFactory.CreateVisualPart("ToiletTank", root, PrimitiveType.Cube, porcMat,
                new Vector3(0f, 1.42f, -1.16f), Vector3.zero, new Vector3(1.78f, 1.48f, 0.86f)), 0.82f, creamBase);
            RegisterTintPart(CursedAssetFactory.CreateVisualPart("ToiletTankCap", root, PrimitiveType.Cube, seatMat,
                new Vector3(0f, 2.20f, -1.16f), Vector3.zero, new Vector3(1.92f, 0.18f, 0.98f)), 0.55f, Color.white);
            RegisterTintPart(CursedAssetFactory.CreateVisualPart("ToiletRaisedLid", root, PrimitiveType.Cube, seatMat,
                new Vector3(0f, 1.98f, -0.62f), new Vector3(-16f, 0f, 0f), new Vector3(1.56f, 1.18f, 0.14f)), 0.52f, Color.white);
            CursedAssetFactory.CreateVisualPart("FlushHandle", root, PrimitiveType.Cube, chromeMat,
                new Vector3(1.02f, 1.88f, -1.16f), new Vector3(0f, 0f, -14f), new Vector3(0.46f, 0.12f, 0.14f));

            // Player-colored racing stripe wrapped around the toilet tank
            GameObject stripe = CursedAssetFactory.CreateVisualPart("ToiletColorStripe", root, PrimitiveType.Cube, accentMat,
                new Vector3(0f, 1.04f, -1.16f), Vector3.zero, new Vector3(1.86f, 0.26f, 0.94f));
            RegisterTintPart(stripe, 1.0f, Color.white, complementaryPop: true);

            // TWO WIDE BLOODSHOT STARING EYES mounted right on the toilet lid/front so it stares straight ahead!!
            AddCursedBloodshotEye(root, "ToiletEyeL", new Vector3(-0.44f, 2.04f, -0.44f), Vector3.zero, 0.56f, "Green", new Color(0.24f, 0.88f, 0.22f));
            AddCursedBloodshotEye(root, "ToiletEyeR", new Vector3(0.44f, 2.04f, -0.44f), Vector3.zero, 0.56f, "Blue", new Color(0.18f, 0.62f, 1.00f));
        }

        private void BuildSpookyMysteryVan(Transform root)
        {
            // F-097: Neutral pixel-dithered panel texture with wavy trim stripe so player color tints the entire Van hull cleanly!
            Texture2D vanTex = CursedAssetFactory.GetPixelDitherTexture("MysteryVanNeutral", new Color(0.95f, 0.94f, 0.96f), new Color(0.76f, 0.74f, 0.80f), 0.16f, 41);
            Material vanMat = CursedAssetFactory.GetToonMaterial("SpookyVanTintable", Color.white, vanTex, 3.6f, 1.34f);
            Material slimeMat = CursedAssetFactory.GetToonMaterial("VanSlimeNeon", new Color(0.38f, 0.96f, 0.18f, 1f), null, 2.6f);
            Material curtainMat = CursedAssetFactory.GetToonMaterial("HauntedCurtainPink", new Color(0.94f, 0.24f, 0.62f, 1f), null, 2.6f);
            Material acMat = CursedAssetFactory.GetToonMaterial("VanRoofAcTintable", Color.white, null, 2.8f);
            Material bumperMat = CursedAssetFactory.GetToonMaterial("VanBumperDark", new Color(0.14f, 0.12f, 0.22f, 1f), null, 3.0f);
            Material headGlow = CursedAssetFactory.GetUnlitGlowMaterial("HeadlightYellow", new Color(1.0f, 0.94f, 0.36f, 1f));
            Material accentMat = CursedAssetFactory.GetToonMaterial("VanAccentTrim", Color.white, null, 2.6f);

            // Tall boxy retro 90s Mystery Camper Van shell (strongly tinted by player color!)
            Color vanBase = new Color(0.54f, 0.20f, 0.82f, 1f);
            RegisterTintPart(CursedAssetFactory.CreateVisualPart("VanHull", root, PrimitiveType.Cube, vanMat,
                new Vector3(0f, 1.08f, -0.08f), Vector3.zero, new Vector3(1.98f, 1.72f, 3.74f)), 0.92f, vanBase);
            // Side retro slime racing stripes along both van flanks
            CursedAssetFactory.CreateVisualPart("VanSlimeStripeL", root, PrimitiveType.Cube, slimeMat,
                new Vector3(-1.01f, 0.78f, -0.10f), Vector3.zero, new Vector3(0.06f, 0.22f, 3.40f));
            CursedAssetFactory.CreateVisualPart("VanSlimeStripeR", root, PrimitiveType.Cube, slimeMat,
                new Vector3(1.01f, 0.78f, -0.10f), Vector3.zero, new Vector3(0.06f, 0.22f, 3.40f));

            CursedAssetFactory.CreateVisualPart("VanFrontBumper", root, PrimitiveType.Cube, bumperMat,
                new Vector3(0f, 0.34f, 1.86f), Vector3.zero, new Vector3(2.06f, 0.32f, 0.26f));
            CursedAssetFactory.CreateVisualPart("VanRearBumper", root, PrimitiveType.Cube, bumperMat,
                new Vector3(0f, 0.34f, -2.00f), Vector3.zero, new Vector3(2.06f, 0.32f, 0.26f));

            // Pixelated roof AC unit + haunted pink-curtained side & rear windows
            RegisterTintPart(CursedAssetFactory.CreateVisualPart("RoofAcUnit", root, PrimitiveType.Cube, acMat,
                new Vector3(0f, 2.10f, -0.35f), Vector3.zero, new Vector3(1.16f, 0.34f, 1.12f)), 0.35f, new Color(0.92f, 0.92f, 0.88f, 1f));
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
            RegisterTintPart(roofBand, 0.95f, vanBase, complementaryPop: true);

            // GIANT UNSETTLING BLOODSHOT EYES staring right through the front windshield!
            AddCursedBloodshotEye(root, "VanEyeL", new Vector3(-0.48f, 1.42f, 1.78f), Vector3.zero, 0.64f, "Amber", new Color(1.00f, 0.56f, 0.10f));
            AddCursedBloodshotEye(root, "VanEyeR", new Vector3(0.48f, 1.42f, 1.78f), Vector3.zero, 0.64f, "Amber", new Color(1.00f, 0.56f, 0.10f));
        }

        private void BuildCursedToyBuggy(Transform root)
        {
            Texture2D buggyTex = CursedAssetFactory.GetPixelDitherTexture("ToyBuggyNeutral", new Color(0.97f, 0.95f, 0.95f), new Color(0.82f, 0.78f, 0.80f), 0.15f, 59);
            Material bodyMat = CursedAssetFactory.GetToonMaterial("ToyBuggyTintable", Color.white, buggyTex, 3.6f, 1.36f);
            Material cabinMat = CursedAssetFactory.GetToonMaterial("ToyBuggyCabinTintable", Color.white, null, 3.2f, 1.30f);
            Material teethMat = CursedAssetFactory.GetToonMaterial("CursedTeeth", new Color(0.96f, 0.94f, 0.80f, 1f), null, 2.8f);
            Material noseMat = CursedAssetFactory.GetToonMaterial("ClownNoseRed", new Color(0.98f, 0.10f, 0.16f, 1f), null, 3.0f);
            Material bladeGoldMat = CursedAssetFactory.GetToonMaterial("ToyPinwheelYellow", new Color(1.00f, 0.90f, 0.12f, 1f), null, 2.8f);
            Material accentMat = CursedAssetFactory.GetToonMaterial("ToyAccentHood", Color.white, null, 2.8f);

            // Chunky low-poly toybox racer chassis & bubbly cabin (tinted cleanly by player color!)
            Color pinkBase = new Color(0.98f, 0.24f, 0.68f, 1f);
            RegisterTintPart(CursedAssetFactory.CreateVisualPart("ToyBase", root, PrimitiveType.Cube, bodyMat,
                new Vector3(0f, 0.62f, 0f), Vector3.zero, new Vector3(1.98f, 0.86f, 3.56f)), 0.94f, pinkBase);
            RegisterTintPart(CursedAssetFactory.CreateVisualPart("ToyCabin", root, PrimitiveType.Cube, cabinMat,
                new Vector3(0f, 1.38f, -0.32f), Vector3.zero, new Vector3(1.66f, 0.82f, 1.94f)), 0.62f, new Color(1.0f, 0.94f, 0.60f, 1f), complementaryPop: true);

            // Player-colored hood racing stripe
            GameObject stripe = CursedAssetFactory.CreateVisualPart("ToyColorStripe", root, PrimitiveType.Cube, accentMat,
                new Vector3(0f, 1.07f, 0.96f), Vector3.zero, new Vector3(0.74f, 0.10f, 1.56f));
            RegisterTintPart(stripe, 1.0f, Color.white, complementaryPop: true);

            // Unsettling crooked grinning teeth bumper + oversized shiny red clown nose!
            for (int t = -2; t <= 2; t++)
            {
                CursedAssetFactory.CreateVisualPart($"Tooth_{t}", root, PrimitiveType.Cube, teethMat,
                    new Vector3(t * 0.30f, 0.42f + (t % 2) * 0.04f, 1.82f), new Vector3(0f, 0f, t * 4f), new Vector3(0.24f, 0.34f, 0.16f));
            }
            CursedAssetFactory.CreateVisualPart("ClownNose", root, PrimitiveType.Sphere, noseMat,
                new Vector3(0f, 0.96f, 1.86f), Vector3.zero, new Vector3(0.50f, 0.50f, 0.50f));

            // Spinning roof pinwheel propeller (automatically hides whenever a cosmetic Hat is equipped!)
            GameObject spinnerRoot = new GameObject("RoofPinwheel");
            spinnerRoot.transform.SetParent(root, false);
            spinnerRoot.transform.localPosition = new Vector3(0f, 1.94f, -0.32f);
            CursedAssetFactory.CreateVisualPart("BladeA", spinnerRoot.transform, PrimitiveType.Cube, noseMat,
                Vector3.zero, Vector3.zero, new Vector3(1.36f, 0.08f, 0.22f));
            CursedAssetFactory.CreateVisualPart("BladeB", spinnerRoot.transform, PrimitiveType.Cube, bladeGoldMat,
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
                if (_hatAttachment == null)
                    _hatAttachment = GetComponent<MotorBrawl.Cosmetics.CarHatAttachment>();
                bool hatEquipped = _hatAttachment != null && _hatAttachment.CurrentHat != MotorBrawl.Core.HatId.None;
                if (_roofSpinner.gameObject.activeSelf == hatEquipped)
                    _roofSpinner.gameObject.SetActive(!hatEquipped);
                if (!hatEquipped)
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

            // F-097: Instant live player-color tint check (zero allocations when unchanged)
            SyncVehicleTintColor(force: false);
        }

        private void ApplyActiveState()
        {
            bool showCursed = VisualPolishManager.EnhancedVisualsEnabled;
            if (_rigRoot != null && _rigRoot.activeSelf != showCursed)
                _rigRoot.SetActive(showCursed);
            if (_originalBodyRenderer != null && _originalBodyRenderer.enabled == showCursed)
                _originalBodyRenderer.enabled = !showCursed;
        }

        public void ForceSyncColorNow()
        {
            SyncVehicleTintColor(force: true);
        }

        private void SyncVehicleTintColor(bool force)
        {
            if (_tintParts.Count == 0) return;

            string matName = null;
            if (!_isMenuHeroCar)
            {
                if (_vehicleEvents != null && _vehicleEvents.DefaultMaterial != null)
                    matName = _vehicleEvents.DefaultMaterial.name;
                else if (_originalBodyRenderer != null && _originalBodyRenderer.sharedMaterial != null)
                    matName = _originalBodyRenderer.sharedMaterial.name;
            }

            if (!force && _hasSyncedColorOnce && string.Equals(matName, _lastAppliedMatName, System.StringComparison.Ordinal))
                return;

            _hasSyncedColorOnce = true;
            _lastAppliedMatName = matName;

            bool hasPlayerColor = !_isMenuHeroCar
                && !string.IsNullOrEmpty(matName)
                && matName.IndexOf("Cars_", System.StringComparison.OrdinalIgnoreCase) >= 0;

            Color swatch;
            if (hasPlayerColor)
            {
                int idx = OnlineCarColorUtility.ResolveColorIndex(matName);
                swatch = OnlineCarColorUtility.GetSwatchColor(idx);
            }
            else
            {
                // Iconic Menu hero defaults (Golden Yellow Rubber Duck & Cream Porcelain Toilet)
                switch (Archetype)
                {
                    case CursedVehicleArchetype.RubberDuckKart:
                        swatch = new Color(1.00f, 0.86f, 0.08f, 1f);
                        break;
                    case CursedVehicleArchetype.PorcelainToiletKart:
                        swatch = new Color(0.95f, 0.92f, 0.86f, 1f);
                        break;
                    case CursedVehicleArchetype.SpookyMysteryVan:
                        swatch = new Color(0.56f, 0.22f, 0.86f, 1f);
                        break;
                    default:
                        swatch = new Color(0.98f, 0.24f, 0.68f, 1f);
                        break;
                }
            }

            CurrentTintColor = swatch;
            // Compute a bright complementary accent highlight for wings/collar/trim contrast
            Color.RGBToHSV(swatch, out float h, out float s, out float v);
            Color popColor = Color.HSVToRGB(Mathf.Repeat(h + 0.07f, 1f), Mathf.Clamp01(s * 0.85f), Mathf.Clamp01(Mathf.Max(v * 1.12f, 0.72f)));

            if (_tintMpb == null) _tintMpb = new MaterialPropertyBlock();
            for (int i = 0; i < _tintParts.Count; i++)
            {
                TintPart part = _tintParts[i];
                if (part.Renderer == null) continue;

                Color targetColor;
                if (hasPlayerColor)
                {
                    Color src = part.ComplementaryPop ? popColor : swatch;
                    targetColor = Color.Lerp(part.NeutralBase, src, part.TintStrength);
                }
                else
                {
                    targetColor = part.ComplementaryPop
                        ? Color.Lerp(part.NeutralBase, popColor, 0.55f)
                        : Color.Lerp(part.NeutralBase, swatch, part.TintStrength);
                }
                targetColor.a = 1f;

                part.Renderer.GetPropertyBlock(_tintMpb);
                _tintMpb.SetColor("_BaseColor", targetColor);
                _tintMpb.SetColor("_Color", targetColor);
                part.Renderer.SetPropertyBlock(_tintMpb);
            }
        }
    }
}
