using MotorBrawl.Core;
using UnityEngine;

namespace MotorBrawl.Cosmetics
{
    /// <summary>
    /// Builds and mounts sculpted, cartoon-cel 3D cosmetic hats on a player's vehicle roof (F-020).
    /// Uses cached custom meshes from CarHatMeshFactory (zero debug primitives, zero colliders, zero leaks).
    /// </summary>
    public class CarHatAttachment : MonoBehaviour
    {
        public HatId CurrentHat { get; private set; } = HatId.None;

        private Transform _mountPoint;
        private GameObject _activeHatVisual;
        private Transform _propellerSpinner;
        private Transform _haloFloatRoot;
        private Rigidbody _vehicleRb;
        private float _animTime;

        private void Awake()
        {
            _vehicleRb = GetComponent<Rigidbody>();
            EnsureMountPoint();
        }

        public void EnsureMountPoint()
        {
            Transform chasis = transform.Find("vehicleChasis");
            Transform parent = chasis != null ? chasis : transform;

            Vector3 roofPos = ComputeRoofMountLocalPosition(parent);

            if (_mountPoint != null)
            {
                _mountPoint.localPosition = roofPos;
                return;
            }

            Transform existing = parent.Find("CosmeticHatMount");
            if (existing != null)
            {
                _mountPoint = existing;
                _mountPoint.localPosition = roofPos;
                _mountPoint.localRotation = Quaternion.identity;
                _mountPoint.localScale = Vector3.one * 1.15f;
                return;
            }

            GameObject mountObj = new GameObject("CosmeticHatMount");
            mountObj.transform.SetParent(parent, false);
            mountObj.transform.localPosition = roofPos;
            mountObj.transform.localRotation = Quaternion.identity;
            mountObj.transform.localScale = Vector3.one * 1.15f;
            _mountPoint = mountObj.transform;
        }

        /// <summary>
        /// Measures the actual geometric top of the car body mesh in vehicleChasis local space
        /// so every hat rests cleanly ON TOP of the cabin roof instead of sinking inside the car.
        /// </summary>
        private static Vector3 ComputeRoofMountLocalPosition(Transform chasis)
        {
            float roofY = 1.92f;
            float roofZ = -0.22f;

            if (chasis != null && chasis.childCount > 0)
            {
                MeshFilter bodyMf = chasis.GetChild(0).GetComponent<MeshFilter>();
                if (bodyMf != null && bodyMf.sharedMesh != null)
                {
                    Bounds lb = bodyMf.sharedMesh.bounds;
                    Transform bt = bodyMf.transform;
                    float maxY = float.MinValue;
                    Vector3 c = lb.center;
                    Vector3 e = lb.extents;

                    for (int sx = -1; sx <= 1; sx += 2)
                    for (int sy = -1; sy <= 1; sy += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        Vector3 worldCorner = bt.TransformPoint(c + new Vector3(sx * e.x, sy * e.y, sz * e.z));
                        Vector3 localInChasis = chasis.InverseTransformPoint(worldCorner);
                        if (localInChasis.y > maxY) maxY = localInChasis.y;
                    }

                    if (maxY > 0.6f && maxY < 4.5f)
                        roofY = maxY + 0.03f;
                }
            }

            return new Vector3(0f, roofY, roofZ);
        }

        public void EquipHat(HatId hatId)
        {
            EnsureMountPoint();
            CurrentHat = hatId;
            _propellerSpinner = null;
            _haloFloatRoot = null;

            if (_activeHatVisual != null)
            {
                Destroy(_activeHatVisual);
                _activeHatVisual = null;
            }

            if (hatId == HatId.None)
                return;

            _activeHatVisual = new GameObject($"Hat_{hatId}");
            _activeHatVisual.transform.SetParent(_mountPoint, false);

            switch (hatId)
            {
                case HatId.TrafficCone:
                    BuildTrafficCone(_activeHatVisual.transform);
                    break;
                case HatId.TopHat:
                    BuildTopHat(_activeHatVisual.transform);
                    break;
                case HatId.VikingHelmet:
                    BuildVikingHelmet(_activeHatVisual.transform);
                    break;
                case HatId.PropellerCap:
                    BuildPropellerCap(_activeHatVisual.transform);
                    break;
                case HatId.RoyalCrown:
                    BuildRoyalCrown(_activeHatVisual.transform);
                    break;
                case HatId.ChampionHalo:
                    BuildChampionHalo(_activeHatVisual.transform);
                    break;
                case HatId.GoldenHat:
                    BuildGoldenHat(_activeHatVisual.transform);
                    break;
                case HatId.UnusualHat:
                    BuildUnusualHat(_activeHatVisual.transform);
                    break;
                case HatId.HardHat:
                    BuildHardHat(_activeHatVisual.transform);
                    break;
                case HatId.RacingHelmet:
                    BuildRacingHelmet(_activeHatVisual.transform);
                    break;
                case HatId.ScrapWelder:
                    BuildScrapWelder(_activeHatVisual.transform);
                    break;
                case HatId.Barretina:
                    BuildBarretina(_activeHatVisual.transform);
                    break;
            }
        }

        private void Update()
        {
            _animTime += Time.deltaTime;
            if (_propellerSpinner != null)
            {
                float speedBoost = _vehicleRb != null ? _vehicleRb.velocity.magnitude * 32f : 0f;
                _propellerSpinner.Rotate(Vector3.up, (360f + speedBoost) * Time.deltaTime, Space.Self);
            }
            if (_haloFloatRoot != null)
            {
                _haloFloatRoot.localPosition = new Vector3(0f, 0.44f + Mathf.Sin(_animTime * 3.5f) * 0.06f, 0f);
                _haloFloatRoot.Rotate(Vector3.up, 52f * Time.deltaTime, Space.Self);
            }
        }

        private static readonly System.Collections.Generic.Dictionary<ulong, Material> SharedHatMaterials =
            new System.Collections.Generic.Dictionary<ulong, Material>();

        private static Material GetOrCreateHatMaterial(Color color, bool unlit)
        {
            Color32 c = (Color32)color;
            ulong key = ((ulong)c.r) | ((ulong)c.g << 8) | ((ulong)c.b << 16) | ((ulong)c.a << 24) | (unlit ? (1UL << 32) : 0UL);
            if (SharedHatMaterials.TryGetValue(key, out Material cached) && cached != null)
                return cached;

            Shader shader = unlit
                ? (Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"))
                : (Shader.Find("MotorBrawl/URP/CarToonOutline") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            Material mat = new Material(shader);
            mat.hideFlags = HideFlags.DontUnloadUnusedAsset;
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_OutlinePixels")) mat.SetFloat("_OutlinePixels", 2.3f);
            if (mat.HasProperty("_OutlineWidth")) mat.SetFloat("_OutlineWidth", 0.016f);
            if (mat.HasProperty("_OutlineColor")) mat.SetColor("_OutlineColor", new Color(0.06f, 0.05f, 0.09f, 1f));
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.58f);
            if (!unlit)
            {
                if (mat.HasProperty("_BaseMap") && mat.GetTexture("_BaseMap") == null)
                    mat.SetTexture("_BaseMap", MotorBrawl.Visuals.PsxUglyAssetStyler.GetCrustyPsxPropTexture());
                if (mat.HasProperty("_PsxCrushScale")) mat.SetFloat("_PsxCrushScale", 0.085f);
                if (mat.HasProperty("_PsxGrimeStrength")) mat.SetFloat("_PsxGrimeStrength", 0.24f);
            }
            SharedHatMaterials[key] = mat;
            return mat;
        }

        private static GameObject CreateMeshPart(
            Mesh mesh, Transform parent, string name, Vector3 pos, Color color,
            Quaternion? rot = null, Vector3? scale = null, bool unlit = false)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale ?? Vector3.one;

            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetOrCreateHatMaterial(color, unlit);
            return go;
        }

        // -------------------------------------------------------------------------
        // 1. TRAFFIC CONE — Sculpted tapered road cone + beveled heavy rubber base + twin reflective collars
        // -------------------------------------------------------------------------
        private static void BuildTrafficCone(Transform root)
        {
            Color rubberDark = new Color(0.14f, 0.16f, 0.21f, 1f);
            Color vividOrange = new Color(1.00f, 0.40f, 0.06f, 1f);
            Color reflectiveCream = new Color(0.99f, 0.98f, 0.95f, 1f);

            Mesh baseMesh = CarHatMeshFactory.BuildBeveledSquareBase("ConeRubberBase", 0.39f, 0.09f, 0.085f);
            CreateMeshPart(baseMesh, root, "ConeRubberBase", Vector3.zero, rubberDark);

            // Smooth tapered continuous cone body with flared skirt & rounded top lip
            Mesh bodyMesh = CarHatMeshFactory.BuildLatheMesh("ConeBody", new[]
            {
                new Vector2(0.32f, 0.07f),
                new Vector2(0.28f, 0.12f),
                new Vector2(0.22f, 0.32f),
                new Vector2(0.16f, 0.54f),
                new Vector2(0.105f, 0.76f),
                new Vector2(0.088f, 0.85f),
                new Vector2(0.068f, 0.885f),
                new Vector2(0.042f, 0.885f),
            }, 24);
            CreateMeshPart(bodyMesh, root, "ConeBody", Vector3.zero, vividOrange);

            // Lower & upper sleek reflective white bands hugging the cone contour cleanly
            Mesh stripeLow = CarHatMeshFactory.BuildLatheMesh("ConeStripeLow", new[]
            {
                new Vector2(0.236f, 0.29f),
                new Vector2(0.202f, 0.42f),
            }, 24, capBottom: false, capTop: false);
            CreateMeshPart(stripeLow, root, "ConeStripeLower", Vector3.zero, reflectiveCream);

            Mesh stripeHi = CarHatMeshFactory.BuildLatheMesh("ConeStripeHi", new[]
            {
                new Vector2(0.164f, 0.55f),
                new Vector2(0.132f, 0.67f),
            }, 24, capBottom: false, capTop: false);
            CreateMeshPart(stripeHi, root, "ConeStripeUpper", Vector3.zero, reflectiveCream);
        }

        // -------------------------------------------------------------------------
        // 2. TOP HAT — Graceful curved upturned brim, flared magician crown, crimson satin ribbon & gold buckle
        // -------------------------------------------------------------------------
        private static void BuildTopHat(Transform root)
        {
            Color velvetInk = new Color(0.12f, 0.12f, 0.17f, 1f);
            Color crimsonSatin = new Color(0.90f, 0.15f, 0.22f, 1f);
            Color brassGold = new Color(0.99f, 0.78f, 0.18f, 1f);

            // Smooth curved upturned brim + elegantly flared concave crown
            Mesh brimMesh = CarHatMeshFactory.BuildLatheMesh("TopHatBrim", new[]
            {
                new Vector2(0.28f, 0.01f),
                new Vector2(0.42f, 0.02f),
                new Vector2(0.51f, 0.075f),
                new Vector2(0.52f, 0.115f),
                new Vector2(0.48f, 0.115f),
                new Vector2(0.39f, 0.062f),
                new Vector2(0.29f, 0.055f),
            }, 28);
            CreateMeshPart(brimMesh, root, "TopHatBrim", Vector3.zero, velvetInk);

            Mesh crownMesh = CarHatMeshFactory.BuildLatheMesh("TopHatCrown", new[]
            {
                new Vector2(0.305f, 0.04f),
                new Vector2(0.292f, 0.22f),
                new Vector2(0.306f, 0.44f),
                new Vector2(0.342f, 0.66f),
                new Vector2(0.352f, 0.74f),
                new Vector2(0.328f, 0.78f),
                new Vector2(0.240f, 0.785f),
            }, 28);
            CreateMeshPart(crownMesh, root, "TopHatCrown", Vector3.zero, velvetInk);

            Mesh ribbonMesh = CarHatMeshFactory.BuildLatheMesh("TopHatRibbon", new[]
            {
                new Vector2(0.314f, 0.075f),
                new Vector2(0.308f, 0.195f),
            }, 28, capBottom: false, capTop: false);
            CreateMeshPart(ribbonMesh, root, "TopHatRibbon", Vector3.zero, crimsonSatin);

            // Sculpted golden front buckle frame on the satin band
            Mesh buckleTorus = CarHatMeshFactory.BuildTorusMesh("TopHatBuckle", 0.068f, 0.018f, 16, 10);
            CreateMeshPart(buckleTorus, root, "TopHatBuckle", new Vector3(0f, 0.135f, 0.315f), brassGold,
                Quaternion.Euler(90f, 0f, 0f), new Vector3(1.25f, 1f, 0.92f));
        }

        // -------------------------------------------------------------------------
        // 3. VIKING HELMET — Smooth domed steel helm, riveted bronze brow band, noseguard & sweeping curved horns
        // -------------------------------------------------------------------------
        private static void BuildVikingHelmet(Transform root)
        {
            Color steel = new Color(0.62f, 0.68f, 0.76f, 1f);
            Color bronze = new Color(0.86f, 0.60f, 0.22f, 1f);
            Color ivory = new Color(0.98f, 0.94f, 0.82f, 1f);

            // Domed medieval steel helmet bowl
            Mesh domeMesh = CarHatMeshFactory.BuildLatheMesh("VikingDome", new[]
            {
                new Vector2(0.38f, 0.04f),
                new Vector2(0.39f, 0.14f),
                new Vector2(0.36f, 0.28f),
                new Vector2(0.29f, 0.41f),
                new Vector2(0.18f, 0.50f),
                new Vector2(0.06f, 0.545f),
                new Vector2(0.001f, 0.555f),
            }, 24);
            CreateMeshPart(domeMesh, root, "VikingDome", Vector3.zero, steel);

            // Rolled bronze brow band + center ridge finial
            Mesh rimMesh = CarHatMeshFactory.BuildLatheMesh("VikingRim", new[]
            {
                new Vector2(0.415f, 0.02f),
                new Vector2(0.422f, 0.07f),
                new Vector2(0.415f, 0.12f),
                new Vector2(0.385f, 0.13f),
            }, 24);
            CreateMeshPart(rimMesh, root, "VikingRim", Vector3.zero, bronze);

            Mesh crestArch = CarHatMeshFactory.BuildTorusMesh("VikingCrestArch", 0.385f, 0.032f, 24, 10);
            CreateMeshPart(crestArch, root, "VikingCrest", new Vector3(0f, 0.16f, 0f), bronze,
                Quaternion.Euler(0f, 90f, 90f), new Vector3(1.0f, 0.92f, 1.0f));

            // Sculpted top bronze spike finial
            Mesh finial = CarHatMeshFactory.BuildLatheMesh("VikingFinial", new[]
            {
                new Vector2(0.085f, 0.53f),
                new Vector2(0.048f, 0.60f),
                new Vector2(0.005f, 0.66f),
            }, 16);
            CreateMeshPart(finial, root, "VikingFinial", Vector3.zero, bronze);

            // 6 decorative bronze rivets around brow band
            Mesh rivetMesh = CarHatMeshFactory.BuildFacetedGem("VikingRivet");
            for (int i = 0; i < 6; i++)
            {
                float a = (i / 6f) * Mathf.PI * 2f + Mathf.PI / 6f;
                Vector3 rp = new Vector3(Mathf.Cos(a) * 0.422f, 0.075f, Mathf.Sin(a) * 0.422f);
                CreateMeshPart(rivetMesh, root, $"Rivet_{i}", rp, bronze, Quaternion.identity, Vector3.one * 0.55f);
            }

            // Sculpted bronze horn sockets + smooth 14-segment sweeping curved ivory horns!
            Mesh socketMesh = CarHatMeshFactory.BuildTorusMesh("VikingHornSocket", 0.115f, 0.032f, 16, 10);
            CreateMeshPart(socketMesh, root, "HornSocketL", new Vector3(-0.36f, 0.25f, 0.03f), bronze, Quaternion.Euler(0f, 0f, 80f));
            CreateMeshPart(socketMesh, root, "HornSocketR", new Vector3( 0.36f, 0.25f, 0.03f), bronze, Quaternion.Euler(0f, 0f, -80f));

            Mesh hornL = CarHatMeshFactory.BuildCurvedVikingHorn("VikingHornL", mirrorX: true);
            Mesh hornR = CarHatMeshFactory.BuildCurvedVikingHorn("VikingHornR", mirrorX: false);
            CreateMeshPart(hornL, root, "VikingHornL", Vector3.zero, ivory);
            CreateMeshPart(hornR, root, "VikingHornR", Vector3.zero, ivory);
        }

        // -------------------------------------------------------------------------
        // 4. PROPELLER CAP — 6 stitched colorful panels, curved sporty bill & twisted spinning airfoil blades
        // -------------------------------------------------------------------------
        private void BuildPropellerCap(Transform root)
        {
            Color[] panelPalette =
            {
                new Color(0.95f, 0.24f, 0.24f, 1f), // Cherry Red
                new Color(0.14f, 0.54f, 0.98f, 1f), // Arcade Blue
                new Color(1.00f, 0.80f, 0.14f, 1f), // Sun Gold
                new Color(0.20f, 0.82f, 0.42f, 1f), // Emerald
                new Color(0.95f, 0.24f, 0.24f, 1f), // Cherry Red
                new Color(0.14f, 0.54f, 0.98f, 1f), // Arcade Blue
            };
            Color visorRed = new Color(0.95f, 0.22f, 0.22f, 1f);
            Color gold = new Color(1.00f, 0.82f, 0.16f, 1f);
            Color white = new Color(0.99f, 0.98f, 0.95f, 1f);

            // 6 stitched colorful cap panels forming a crisp rounded cartoon beanie dome
            for (int i = 0; i < 6; i++)
            {
                Mesh wedge = CarHatMeshFactory.BuildCapDomeWedge($"CapWedge_{i}", i, 6, 0.39f, 0.36f);
                CreateMeshPart(wedge, root, $"CapPanel_{i}", Vector3.zero, panelPalette[i]);
            }

            // Rolled cap rim cuff + curved sporty forward visor bill
            Mesh cuff = CarHatMeshFactory.BuildTorusMesh("CapRimCuff", 0.388f, 0.028f, 24, 10);
            CreateMeshPart(cuff, root, "CapCuff", new Vector3(0f, 0.045f, 0f), white);

            Mesh visor = CarHatMeshFactory.BuildCurvedCapVisor("CapCurvedVisor");
            CreateMeshPart(visor, root, "CapVisor", Vector3.zero, visorRed);

            // Brass propeller button & spinning mast
            Mesh mast = CarHatMeshFactory.BuildLatheMesh("PropMast", new[]
            {
                new Vector2(0.085f, 0.38f),
                new Vector2(0.065f, 0.42f),
                new Vector2(0.032f, 0.45f),
                new Vector2(0.032f, 0.54f),
            }, 16);
            CreateMeshPart(mast, root, "PropStem", Vector3.zero, gold);

            GameObject spinner = new GameObject("PropellerSpinner");
            spinner.transform.SetParent(root, false);
            spinner.transform.localPosition = new Vector3(0f, 0.54f, 0f);

            Mesh bladeMesh = CarHatMeshFactory.BuildPropellerBlade("PropAirfoilBlade");
            for (int b = 0; b < 4; b++)
            {
                Color bCol = (b % 2 == 0) ? gold : visorRed;
                CreateMeshPart(bladeMesh, spinner.transform, $"Blade_{b}", Vector3.zero, bCol, Quaternion.Euler(0f, b * 90f, 0f));
            }

            Mesh hubCap = CarHatMeshFactory.BuildLatheMesh("PropHubCap", new[]
            {
                new Vector2(0.075f, -0.01f),
                new Vector2(0.072f, 0.035f),
                new Vector2(0.042f, 0.072f),
                new Vector2(0.002f, 0.082f),
            }, 16);
            CreateMeshPart(hubCap, spinner.transform, "PropHubCap", Vector3.zero, white);
            _propellerSpinner = spinner.transform;
        }

        // -------------------------------------------------------------------------
        // 5. ROYAL CROWN — Flared scalloped gold crown, velvet cushion, pearl tips & faceted rubies/sapphires
        // -------------------------------------------------------------------------
        private static void BuildRoyalCrown(Transform root)
        {
            Color royalGold = new Color(1.00f, 0.78f, 0.14f, 1f);
            Color velvetCrimson = new Color(0.64f, 0.08f, 0.18f, 1f);
            Color ruby = new Color(0.98f, 0.14f, 0.24f, 1f);
            Color sapphire = new Color(0.14f, 0.60f, 1.00f, 1f);
            Color emerald = new Color(0.18f, 0.88f, 0.44f, 1f);
            Color pearl = new Color(0.99f, 0.97f, 0.92f, 1f);

            const int spires = 6;

            // Flared ornate scalloped gold crown shell + rolled lower trim ring
            Mesh crownMesh = CarHatMeshFactory.BuildScallopedCrown("RoyalCrownShell", spires);
            CreateMeshPart(crownMesh, root, "CrownBody", Vector3.zero, royalGold);

            Mesh baseTrim = CarHatMeshFactory.BuildTorusMesh("RoyalCrownBaseTrim", 0.362f, 0.036f, 28, 10);
            CreateMeshPart(baseTrim, root, "CrownBaseTrim", new Vector3(0f, 0.04f, 0f), royalGold);

            // Plush velvet inner cushion dome + royal gold orb on top
            Mesh cushion = CarHatMeshFactory.BuildLatheMesh("RoyalVelvetCushion", new[]
            {
                new Vector2(0.32f, 0.05f),
                new Vector2(0.36f, 0.24f),
                new Vector2(0.32f, 0.38f),
                new Vector2(0.20f, 0.45f),
                new Vector2(0.05f, 0.475f),
                new Vector2(0.002f, 0.48f),
            }, 24);
            CreateMeshPart(cushion, root, "VelvetCushion", Vector3.zero, velvetCrimson);

            Mesh orb = CarHatMeshFactory.BuildLatheMesh("RoyalOrb", new[]
            {
                new Vector2(0.04f, 0.47f),
                new Vector2(0.082f, 0.53f),
                new Vector2(0.075f, 0.59f),
                new Vector2(0.025f, 0.64f),
                new Vector2(0.002f, 0.66f),
            }, 16);
            CreateMeshPart(orb, root, "RoyalOrb", Vector3.zero, royalGold);

            // Faceted jewels around the circlet + glistening pearls crowning every spire tip!
            Mesh gemMesh = CarHatMeshFactory.BuildFacetedGem("RoyalFacetGem");
            Mesh pearlMesh = CarHatMeshFactory.BuildLatheMesh("RoyalPearl", new[]
            {
                new Vector2(0.002f, -0.045f),
                new Vector2(0.044f, -0.02f),
                new Vector2(0.048f,  0.00f),
                new Vector2(0.040f,  0.028f),
                new Vector2(0.002f,  0.048f),
            }, 12);

            Color[] gemColors = { ruby, sapphire, emerald };
            for (int i = 0; i < spires; i++)
            {
                float ang = i * (Mathf.PI * 2f / spires);
                float cs = Mathf.Cos(ang);
                float sn = Mathf.Sin(ang);

                // Pearl perched atop each golden spire tip
                CreateMeshPart(pearlMesh, root, $"SpirePearl_{i}", new Vector3(cs * 0.455f, 0.545f, sn * 0.455f), pearl);

                // Faceted gem inset on the golden band beneath each spire
                Color gCol = gemColors[i % gemColors.Length];
                CreateMeshPart(gemMesh, root, $"BandGem_{i}", new Vector3(cs * 0.405f, 0.165f, sn * 0.405f),
                    gCol, Quaternion.Euler(0f, -ang * Mathf.Rad2Deg, 0f), Vector3.one * 1.15f, unlit: true);
            }
        }

        // -------------------------------------------------------------------------
        // 6. CHAMPION HALO — Simple, clean floating golden halo ring (F-062)
        // -------------------------------------------------------------------------
        private void BuildChampionHalo(Transform root)
        {
            GameObject floatRoot = new GameObject("HaloFloatRoot");
            floatRoot.transform.SetParent(root, false);
            floatRoot.transform.localPosition = new Vector3(0f, 0.42f, 0f);
            _haloFloatRoot = floatRoot.transform;

            Color radiantGold = new Color(1.00f, 0.85f, 0.18f, 1f);

            // Clean, simple sculpted golden halo torus with cartoon cel outline — no extra wings or ornaments
            Mesh haloRing = CarHatMeshFactory.BuildTorusMesh("ChampionHaloTorus", 0.39f, 0.062f, 36, 16);
            CreateMeshPart(haloRing, floatRoot.transform, "HaloRing", Vector3.zero, radiantGold, unlit: false);
        }

        // -------------------------------------------------------------------------
        // 7. GOLDEN HAT ("Barret Daurat") — Grand Campaign Completion Trophy Hat (F-074)
        // -------------------------------------------------------------------------
        private void BuildGoldenHat(Transform root)
        {
            Color pureGold = new Color(1.00f, 0.84f, 0.16f, 1f);
            Color warmGold = new Color(0.94f, 0.68f, 0.08f, 1f);
            Color royalRuby = new Color(0.92f, 0.14f, 0.24f, 1f);
            Color diamondWhite = new Color(1.00f, 0.99f, 0.86f, 1f);

            // Sweeping upturned 24-karat sculpted golden brim
            Mesh brimMesh = CarHatMeshFactory.BuildLatheMesh("GoldenHatBrim", new[]
            {
                new Vector2(0.28f, 0.01f),
                new Vector2(0.45f, 0.025f),
                new Vector2(0.55f, 0.088f),
                new Vector2(0.56f, 0.128f),
                new Vector2(0.51f, 0.128f),
                new Vector2(0.41f, 0.068f),
                new Vector2(0.30f, 0.060f),
            }, 28);
            CreateMeshPart(brimMesh, root, "GoldenBrim", Vector3.zero, pureGold);

            // Regal flared golden crown body
            Mesh crownMesh = CarHatMeshFactory.BuildLatheMesh("GoldenHatCrown", new[]
            {
                new Vector2(0.31f, 0.045f),
                new Vector2(0.298f, 0.24f),
                new Vector2(0.322f, 0.48f),
                new Vector2(0.365f, 0.68f),
                new Vector2(0.348f, 0.72f),
                new Vector2(0.22f, 0.73f),
                new Vector2(0.002f, 0.735f),
            }, 28);
            CreateMeshPart(crownMesh, root, "GoldenCrownBody", Vector3.zero, pureGold);

            // Ruby-red champion ribbon sash + gleaming gold laurel trim ring
            Mesh sashMesh = CarHatMeshFactory.BuildLatheMesh("GoldenHatSash", new[]
            {
                new Vector2(0.314f, 0.095f),
                new Vector2(0.310f, 0.225f),
            }, 28, capBottom: false, capTop: false);
            CreateMeshPart(sashMesh, root, "GoldenSash", Vector3.zero, royalRuby);

            Mesh topTrim = CarHatMeshFactory.BuildTorusMesh("GoldenHatTopTrim", 0.352f, 0.028f, 28, 10);
            CreateMeshPart(topTrim, root, "GoldenTopTrim", new Vector3(0f, 0.69f, 0f), warmGold);

            // Faceted front star gem emblem on the ribbon!
            Mesh crestGem = CarHatMeshFactory.BuildFacetedGem("GoldenHatCrestGem");
            CreateMeshPart(crestGem, root, "GoldenFrontGem", new Vector3(0f, 0.165f, 0.335f),
                diamondWhite, Quaternion.identity, Vector3.one * 1.65f, unlit: true);

            // Subtle golden sparkle particles floating off the 24K hat!
            AttachHatParticleAura(
                root,
                "GoldenHatShimmerFX",
                new Color(1.00f, 0.90f, 0.28f, 0.92f),
                new Color(1.00f, 0.99f, 0.85f, 0.95f),
                rate: 8f,
                speedMin: 0.35f,
                speedMax: 0.85f,
                sizeMin: 0.14f,
                sizeMax: 0.28f,
                useSparkStar: true);
        }

        // -------------------------------------------------------------------------
        // 8. UNUSUAL FLAME HAT — Team Fortress 2 Style Rare Road Campaign Easter Egg Hat (F-074)
        // -------------------------------------------------------------------------
        private void BuildUnusualHat(Transform root)
        {
            Color unusualPlum = new Color(0.24f, 0.11f, 0.36f, 1f);
            Color neonViolet = new Color(0.68f, 0.24f, 0.98f, 1f);
            Color cyberCyan = new Color(0.22f, 0.92f, 1.00f, 1f);

            // Classic TF2-style collector's tilted fedora/gentleman hat silhouette
            Mesh brimMesh = CarHatMeshFactory.BuildLatheMesh("UnusualHatBrim", new[]
            {
                new Vector2(0.27f, 0.01f),
                new Vector2(0.46f, 0.015f),
                new Vector2(0.54f, 0.065f),
                new Vector2(0.55f, 0.098f),
                new Vector2(0.49f, 0.098f),
                new Vector2(0.39f, 0.055f),
                new Vector2(0.28f, 0.050f),
            }, 28);
            CreateMeshPart(brimMesh, root, "UnusualBrim", Vector3.zero, unusualPlum);

            Mesh crownMesh = CarHatMeshFactory.BuildLatheMesh("UnusualHatCrown", new[]
            {
                new Vector2(0.305f, 0.045f),
                new Vector2(0.295f, 0.24f),
                new Vector2(0.270f, 0.44f),
                new Vector2(0.225f, 0.56f),
                new Vector2(0.140f, 0.59f),
                new Vector2(0.002f, 0.58f),
            }, 28);
            CreateMeshPart(crownMesh, root, "UnusualCrown", Vector3.zero, unusualPlum);

            // Neon Unusual violet ribbon + glowing cyan emblem gem
            Mesh bandMesh = CarHatMeshFactory.BuildLatheMesh("UnusualHatBand", new[]
            {
                new Vector2(0.312f, 0.088f),
                new Vector2(0.304f, 0.205f),
            }, 28, capBottom: false, capTop: false);
            CreateMeshPart(bandMesh, root, "UnusualBand", Vector3.zero, neonViolet, unlit: true);

            Mesh emblem = CarHatMeshFactory.BuildFacetedGem("UnusualHatGem");
            CreateMeshPart(emblem, root, "UnusualGem", new Vector3(0f, 0.15f, 0.33f),
                cyberCyan, Quaternion.identity, Vector3.one * 1.45f, unlit: true);

            // TF2-STYLE UNUSUAL EFFECT #1: Vivid Burning Flames rising off the hat!
            AttachHatParticleAura(
                root,
                "UnusualBurningFlamesFX",
                new Color(1.00f, 0.44f, 0.08f, 0.94f),
                new Color(1.00f, 0.88f, 0.18f, 0.96f),
                rate: 22f,
                speedMin: 0.75f,
                speedMax: 1.55f,
                sizeMin: 0.24f,
                sizeMax: 0.48f,
                useSparkStar: false);

            // TF2-STYLE UNUSUAL EFFECT #2: Orbiting Violet & Cyan Sparkling Energy Stars!
            AttachHatParticleAura(
                root,
                "UnusualOrbitingStarsFX",
                new Color(0.76f, 0.32f, 1.00f, 0.96f),
                new Color(0.24f, 0.94f, 1.00f, 0.98f),
                rate: 12f,
                speedMin: 0.35f,
                speedMax: 0.90f,
                sizeMin: 0.22f,
                sizeMax: 0.40f,
                useSparkStar: true);
        }

        // -------------------------------------------------------------------------
        // 9. HARD HAT — Bright yellow ribbed construction safety helmet with brim & headlamp (F-211)
        // -------------------------------------------------------------------------
        private static void BuildHardHat(Transform root)
        {
            Color safetyYellow = new Color(1.00f, 0.80f, 0.08f, 1f);
            Color darkTrim = new Color(0.16f, 0.19f, 0.25f, 1f);
            Color lampGlow = new Color(0.95f, 0.98f, 1.00f, 1f);
            Color hazardOrange = new Color(0.98f, 0.42f, 0.08f, 1f);

            Mesh dome = CarHatMeshFactory.BuildLatheMesh("HardHatDome", new[]
            {
                new Vector2(0.41f, 0.03f),
                new Vector2(0.42f, 0.14f),
                new Vector2(0.39f, 0.30f),
                new Vector2(0.30f, 0.44f),
                new Vector2(0.17f, 0.52f),
                new Vector2(0.002f, 0.54f),
            }, 26);
            CreateMeshPart(dome, root, "HardHatDome", Vector3.zero, safetyYellow);

            Mesh brim = CarHatMeshFactory.BuildTorusMesh("HardHatBrim", 0.42f, 0.042f, 26, 10);
            CreateMeshPart(brim, root, "HardHatBrim", new Vector3(0f, 0.045f, 0f), safetyYellow);

            Mesh visor = CarHatMeshFactory.BuildCurvedCapVisor("HardHatVisor");
            CreateMeshPart(visor, root, "HardHatVisor", new Vector3(0f, 0.01f, 0.04f), safetyYellow);

            // Top reinforcing spine rib
            Mesh crest = CarHatMeshFactory.BuildTorusMesh("HardHatRib", 0.39f, 0.045f, 24, 10);
            CreateMeshPart(crest, root, "HardHatRib", new Vector3(0f, 0.18f, 0f), hazardOrange,
                Quaternion.Euler(0f, 90f, 90f), new Vector3(0.96f, 0.88f, 0.96f));

            // Elastic headlamp strap + bright LED miner lamp on front
            Mesh strap = CarHatMeshFactory.BuildLatheMesh("HardHatStrap", new[]
            {
                new Vector2(0.426f, 0.12f),
                new Vector2(0.422f, 0.21f),
            }, 26, capBottom: false, capTop: false);
            CreateMeshPart(strap, root, "HardHatStrap", Vector3.zero, darkTrim);

            Mesh housing = CarHatMeshFactory.BuildBeveledSquareBase("HardHatLampBox", 0.12f, 0.11f, 0.03f);
            CreateMeshPart(housing, root, "HardHatLampHousing", new Vector3(0f, 0.17f, 0.42f), darkTrim,
                Quaternion.Euler(86f, 0f, 0f));

            Mesh lens = CarHatMeshFactory.BuildFacetedGem("HardHatLampLens");
            CreateMeshPart(lens, root, "HardHatLampLens", new Vector3(0f, 0.17f, 0.485f), lampGlow,
                Quaternion.identity, new Vector3(1.55f, 1.35f, 0.65f), unlit: true);
        }

        // -------------------------------------------------------------------------
        // 10. RACING HELMET — Retro Grand Prix full-face helmet with tinted visor & twin stripe (F-211)
        // -------------------------------------------------------------------------
        private static void BuildRacingHelmet(Transform root)
        {
            Color racingRed = new Color(0.92f, 0.16f, 0.20f, 1f);
            Color creamStripe = new Color(0.99f, 0.97f, 0.90f, 1f);
            Color darkVisor = new Color(0.09f, 0.14f, 0.24f, 1f);
            Color cyanTint = new Color(0.24f, 0.84f, 1.00f, 1f);

            Mesh shell = CarHatMeshFactory.BuildLatheMesh("RaceHelmShell", new[]
            {
                new Vector2(0.36f, 0.02f),
                new Vector2(0.42f, 0.12f),
                new Vector2(0.44f, 0.27f),
                new Vector2(0.40f, 0.44f),
                new Vector2(0.28f, 0.56f),
                new Vector2(0.12f, 0.62f),
                new Vector2(0.002f, 0.635f),
            }, 28);
            CreateMeshPart(shell, root, "RaceHelmShell", Vector3.zero, racingRed);

            // Chin bar & neck collar
            Mesh collar = CarHatMeshFactory.BuildTorusMesh("RaceHelmCollar", 0.37f, 0.045f, 26, 10);
            CreateMeshPart(collar, root, "RaceHelmCollar", new Vector3(0f, 0.055f, 0f), darkVisor);

            // Glossy curved tinted racing visor shield wrapped across the front
            Mesh visorBand = CarHatMeshFactory.BuildLatheMesh("RaceHelmVisor", new[]
            {
                new Vector2(0.445f, 0.20f),
                new Vector2(0.452f, 0.36f),
            }, 28, capBottom: false, capTop: false);
            CreateMeshPart(visorBand, root, "RaceHelmVisor", new Vector3(0f, 0f, 0.045f), darkVisor,
                Quaternion.identity, new Vector3(0.94f, 1.0f, 1.02f));

            // Bright aerodynamic racing stripe & visor pivot buttons
            Mesh stripe = CarHatMeshFactory.BuildTorusMesh("RaceHelmStripe", 0.43f, 0.040f, 26, 10);
            CreateMeshPart(stripe, root, "RaceHelmStripe", new Vector3(0f, 0.23f, 0f), creamStripe,
                Quaternion.Euler(0f, 90f, 90f), new Vector3(1.0f, 0.96f, 1.0f));

            Mesh pivot = CarHatMeshFactory.BuildFacetedGem("RaceHelmPivot");
            CreateMeshPart(pivot, root, "VisorPivotL", new Vector3(-0.44f, 0.28f, 0.08f), cyanTint, Quaternion.identity, Vector3.one * 0.9f, unlit: true);
            CreateMeshPart(pivot, root, "VisorPivotR", new Vector3( 0.44f, 0.28f, 0.08f), cyanTint, Quaternion.identity, Vector3.one * 0.9f, unlit: true);
        }

        // -------------------------------------------------------------------------
        // 11. SCRAP WELDER — Heavy iron scrapyard welder helmet with glowing cyan goggles & twin pipes (F-211)
        // -------------------------------------------------------------------------
        private static void BuildScrapWelder(Transform root)
        {
            Color scrapIron = new Color(0.28f, 0.31f, 0.37f, 1f);
            Color rustBrass = new Color(0.86f, 0.48f, 0.14f, 1f);
            Color goggleCyan = new Color(0.22f, 0.94f, 1.00f, 1f);
            Color leather = new Color(0.20f, 0.14f, 0.11f, 1f);

            Mesh bowl = CarHatMeshFactory.BuildLatheMesh("ScrapWelderBowl", new[]
            {
                new Vector2(0.40f, 0.03f),
                new Vector2(0.42f, 0.15f),
                new Vector2(0.39f, 0.31f),
                new Vector2(0.30f, 0.46f),
                new Vector2(0.16f, 0.54f),
                new Vector2(0.002f, 0.56f),
            }, 24);
            CreateMeshPart(bowl, root, "ScrapWelderBowl", Vector3.zero, scrapIron);

            // Riveted rust-brass brow collar + leather goggle strap
            Mesh rim = CarHatMeshFactory.BuildTorusMesh("ScrapWelderRim", 0.415f, 0.038f, 24, 10);
            CreateMeshPart(rim, root, "ScrapWelderRim", new Vector3(0f, 0.055f, 0f), rustBrass);

            Mesh strap = CarHatMeshFactory.BuildLatheMesh("ScrapWelderStrap", new[]
            {
                new Vector2(0.425f, 0.15f),
                new Vector2(0.420f, 0.25f),
            }, 24, capBottom: false, capTop: false);
            CreateMeshPart(strap, root, "ScrapWelderStrap", Vector3.zero, leather);

            // Twin glowing welding goggle rims + cyan plasma lenses!
            Mesh goggleRim = CarHatMeshFactory.BuildTorusMesh("ScrapGoggleRim", 0.115f, 0.028f, 18, 10);
            Mesh lens = CarHatMeshFactory.BuildFacetedGem("ScrapGoggleLens");
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 gPos = new Vector3(side * 0.155f, 0.23f, 0.39f);
                Quaternion gRot = Quaternion.Euler(82f, side * 18f, 0f);
                CreateMeshPart(goggleRim, root, side < 0 ? "GoggleRimL" : "GoggleRimR", gPos, rustBrass, gRot);
                CreateMeshPart(lens, root, side < 0 ? "GoggleLensL" : "GoggleLensR",
                    gPos + new Vector3(side * 0.01f, 0f, 0.025f), goggleCyan, Quaternion.identity, new Vector3(1.55f, 1.55f, 0.55f), unlit: true);
            }

            // Twin welded scrap exhaust horns flanking the sides!
            Mesh pipe = CarHatMeshFactory.BuildLatheMesh("ScrapPipe", new[]
            {
                new Vector2(0.055f, 0.00f),
                new Vector2(0.052f, 0.26f),
                new Vector2(0.072f, 0.32f),
                new Vector2(0.040f, 0.34f),
            }, 14);
            CreateMeshPart(pipe, root, "ExhaustHornL", new Vector3(-0.37f, 0.24f, -0.04f), rustBrass, Quaternion.Euler(-16f, 0f, 34f));
            CreateMeshPart(pipe, root, "ExhaustHornR", new Vector3( 0.37f, 0.24f, -0.04f), rustBrass, Quaternion.Euler(-16f, 0f, -34f));
        }

        private static void BuildBarretina(Transform root)
        {
            // F-245: Iconic traditional Catalan Barretina (jet-black folded wool headband + rich crimson drooping wool sack)
            Color blackWool = new Color(0.10f, 0.10f, 0.13f, 1f);
            Color crimsonWool = new Color(0.84f, 0.10f, 0.14f, 1f);
            Color deepCrimson = new Color(0.68f, 0.07f, 0.11f, 1f);

            // Thick jet-black folded cuff band hugging the car roof cleanly
            Mesh blackBand = CarHatMeshFactory.BuildLatheMesh("BarretinaBlackBand", new[]
            {
                new Vector2(0.415f, 0.000f),
                new Vector2(0.455f, 0.032f),
                new Vector2(0.460f, 0.125f),
                new Vector2(0.438f, 0.175f),
                new Vector2(0.395f, 0.185f),
            }, 24);
            CreateMeshPart(blackBand, root, "BarretinaBlackBand", Vector3.zero, blackWool);

            // Subtle crisp rolled lip seam where the black band meets the crimson wool
            Mesh cuffRoll = CarHatMeshFactory.BuildTorusMesh("BarretinaCuffRoll", 0.432f, 0.026f, 24, 10);
            CreateMeshPart(cuffRoll, root, "BarretinaCuffRoll", new Vector3(0f, 0.168f, 0f), deepCrimson);

            // Sculpted crimson drooping wool cap curving proudly back-and-right!
            Mesh woolSack = CarHatMeshFactory.BuildBarretinaBody("BarretinaRedSack");
            CreateMeshPart(woolSack, root, "BarretinaRedSack", new Vector3(0f, 0.02f, 0.04f), crimsonWool);
        }

        private static void AttachHatParticleAura(
            Transform parent,
            string fxName,
            Color colA,
            Color colB,
            float rate,
            float speedMin,
            float speedMax,
            float sizeMin,
            float sizeMax,
            bool useSparkStar)
        {
            GameObject fx = new GameObject(fxName);
            fx.transform.SetParent(parent, false);
            fx.transform.localPosition = new Vector3(0f, 0.38f, 0f);

            ParticleSystem ps = fx.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.42f, 0.85f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startColor = new ParticleSystem.MinMaxGradient(colA, colB);
            main.gravityModifier = -0.35f;
            main.maxParticles = 36;

            var emission = ps.emission;
            emission.rateOverTime = rate;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.42f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var psr = fx.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = useSparkStar
                ? MotorBrawl.Visuals.CartoonParticleMaterials.GetSparkBurstMaterial(fxName, Color.white, additive: true)
                : MotorBrawl.Visuals.CartoonParticleMaterials.GetSoftOrbMaterial(fxName, Color.white, additive: true);

            ps.Play();
        }
    }
}
