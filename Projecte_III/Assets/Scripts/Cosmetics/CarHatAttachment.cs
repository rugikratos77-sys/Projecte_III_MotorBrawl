using MotorBrawl.Core;
using UnityEngine;

namespace MotorBrawl.Cosmetics
{
    /// <summary>
    /// Builds and mounts a primitive-based 3D cosmetic hat on a player's vehicle chassis.
    /// Zero colliders so hats never interfere with vehicle physics.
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
                _mountPoint.localScale = Vector3.one * 1.12f;
                return;
            }

            GameObject mountObj = new GameObject("CosmeticHatMount");
            mountObj.transform.SetParent(parent, false);
            mountObj.transform.localPosition = roofPos;
            mountObj.transform.localRotation = Quaternion.identity;
            mountObj.transform.localScale = Vector3.one * 1.12f;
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
            }
        }

        private void Update()
        {
            _animTime += Time.deltaTime;
            if (_propellerSpinner != null)
            {
                float speedBoost = _vehicleRb != null ? _vehicleRb.velocity.magnitude * 28f : 0f;
                _propellerSpinner.Rotate(Vector3.up, (320f + speedBoost) * Time.deltaTime, Space.Self);
            }
            if (_haloFloatRoot != null)
            {
                _haloFloatRoot.localPosition = new Vector3(0f, 0.42f + Mathf.Sin(_animTime * 3.5f) * 0.08f, 0f);
                _haloFloatRoot.Rotate(Vector3.up, 55f * Time.deltaTime, Space.Self);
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
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_OutlinePixels")) mat.SetFloat("_OutlinePixels", 2.4f);
            if (mat.HasProperty("_OutlineWidth")) mat.SetFloat("_OutlineWidth", 0.018f);
            if (mat.HasProperty("_OutlineColor")) mat.SetColor("_OutlineColor", new Color(0.07f, 0.06f, 0.12f, 1f));
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.55f);
            SharedHatMaterials[key] = mat;
            return mat;
        }

        private static GameObject CreatePart(PrimitiveType type, Transform parent, string name, Vector3 pos, Vector3 scale, Color color, Quaternion? rot = null, bool unlit = false)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Collider col = go.GetComponent<Collider>();
            if (col != null) DestroyImmediate(col);

            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale;

            go.GetComponent<Renderer>().sharedMaterial = GetOrCreateHatMaterial(color, unlit);
            return go;
        }

        private static void BuildTrafficCone(Transform root)
        {
            Color orange = new Color(1f, 0.38f, 0.04f, 1f);
            Color white = new Color(0.96f, 0.96f, 0.98f, 1f);
            CreatePart(PrimitiveType.Cube, root, "ConeBase", new Vector3(0f, 0.04f, 0f), new Vector3(0.75f, 0.08f, 0.75f), orange);
            CreatePart(PrimitiveType.Cylinder, root, "ConeLower", new Vector3(0f, 0.22f, 0f), new Vector3(0.52f, 0.16f, 0.52f), orange);
            CreatePart(PrimitiveType.Cylinder, root, "ConeStripe", new Vector3(0f, 0.44f, 0f), new Vector3(0.38f, 0.10f, 0.38f), white);
            CreatePart(PrimitiveType.Cylinder, root, "ConeMid", new Vector3(0f, 0.62f, 0f), new Vector3(0.26f, 0.12f, 0.26f), orange);
            CreatePart(PrimitiveType.Cylinder, root, "ConeTip", new Vector3(0f, 0.80f, 0f), new Vector3(0.14f, 0.10f, 0.14f), orange);
        }

        private static void BuildTopHat(Transform root)
        {
            Color charcoal = new Color(0.10f, 0.10f, 0.14f, 1f);
            Color ribbon = new Color(0.85f, 0.12f, 0.18f, 1f);
            CreatePart(PrimitiveType.Cylinder, root, "Brim", new Vector3(0f, 0.04f, 0f), new Vector3(0.92f, 0.04f, 0.92f), charcoal);
            CreatePart(PrimitiveType.Cylinder, root, "Ribbon", new Vector3(0f, 0.16f, 0f), new Vector3(0.60f, 0.08f, 0.60f), ribbon);
            CreatePart(PrimitiveType.Cylinder, root, "Crown", new Vector3(0f, 0.46f, 0f), new Vector3(0.56f, 0.34f, 0.56f), charcoal);
        }

        private static void BuildVikingHelmet(Transform root)
        {
            Color steel = new Color(0.58f, 0.62f, 0.68f, 1f);
            Color bronze = new Color(0.82f, 0.58f, 0.20f, 1f);
            Color ivory = new Color(0.96f, 0.92f, 0.80f, 1f);

            // All parts sit strictly >= y=0 so the helmet rests flush on top of the car roof
            CreatePart(PrimitiveType.Sphere, root, "Dome", new Vector3(0f, 0.30f, 0f), new Vector3(0.78f, 0.58f, 0.78f), steel);
            CreatePart(PrimitiveType.Cylinder, root, "Rim", new Vector3(0f, 0.07f, 0f), new Vector3(0.84f, 0.07f, 0.84f), bronze);

            // Left & right horns (angled base + upturned tip)
            CreatePart(PrimitiveType.Cylinder, root, "HornL1", new Vector3(-0.48f, 0.34f, 0f), new Vector3(0.14f, 0.22f, 0.14f), ivory, Quaternion.Euler(0f, 0f, 65f));
            CreatePart(PrimitiveType.Cylinder, root, "HornL2", new Vector3(-0.70f, 0.54f, 0f), new Vector3(0.09f, 0.18f, 0.09f), ivory, Quaternion.Euler(0f, 0f, 20f));
            CreatePart(PrimitiveType.Cylinder, root, "HornR1", new Vector3(0.48f, 0.34f, 0f), new Vector3(0.14f, 0.22f, 0.14f), ivory, Quaternion.Euler(0f, 0f, -65f));
            CreatePart(PrimitiveType.Cylinder, root, "HornR2", new Vector3(0.70f, 0.54f, 0f), new Vector3(0.09f, 0.18f, 0.09f), ivory, Quaternion.Euler(0f, 0f, -20f));
        }

        private void BuildPropellerCap(Transform root)
        {
            Color blue = new Color(0.12f, 0.45f, 0.95f, 1f);
            Color red = new Color(0.95f, 0.20f, 0.18f, 1f);
            Color yellow = new Color(1f, 0.82f, 0.12f, 1f);

            // Dome & visor raised cleanly above y=0 so the entire cap sits prominently on top of the roof
            CreatePart(PrimitiveType.Sphere, root, "CapDome", new Vector3(0f, 0.26f, 0f), new Vector3(0.78f, 0.52f, 0.78f), blue);
            CreatePart(PrimitiveType.Cube, root, "CapVisor", new Vector3(0f, 0.09f, 0.44f), new Vector3(0.58f, 0.06f, 0.38f), red);
            CreatePart(PrimitiveType.Cylinder, root, "PropStem", new Vector3(0f, 0.56f, 0f), new Vector3(0.08f, 0.10f, 0.08f), yellow);

            GameObject spinner = new GameObject("PropellerSpinner");
            spinner.transform.SetParent(root, false);
            spinner.transform.localPosition = new Vector3(0f, 0.66f, 0f);
            CreatePart(PrimitiveType.Cube, spinner.transform, "BladeA", Vector3.zero, new Vector3(0.76f, 0.035f, 0.13f), yellow);
            CreatePart(PrimitiveType.Cube, spinner.transform, "BladeB", Vector3.zero, new Vector3(0.13f, 0.035f, 0.76f), red);
            CreatePart(PrimitiveType.Sphere, spinner.transform, "Hub", new Vector3(0f, 0.03f, 0f), Vector3.one * 0.15f, Color.white);
            _propellerSpinner = spinner.transform;
        }

        private static void BuildRoyalCrown(Transform root)
        {
            Color gold = new Color(1f, 0.78f, 0.12f, 1f);
            Color ruby = new Color(0.95f, 0.12f, 0.20f, 1f);
            Color sapphire = new Color(0.12f, 0.55f, 1f, 1f);
            Color velvet = new Color(0.58f, 0.06f, 0.16f, 1f);

            CreatePart(PrimitiveType.Cylinder, root, "Circlet", new Vector3(0f, 0.14f, 0f), new Vector3(0.74f, 0.14f, 0.74f), gold);
            CreatePart(PrimitiveType.Sphere, root, "VelvetInner", new Vector3(0f, 0.22f, 0f), new Vector3(0.58f, 0.34f, 0.58f), velvet);

            int points = 5;
            for (int i = 0; i < points; i++)
            {
                float angle = i * Mathf.PI * 2f / points;
                Vector3 pos = new Vector3(Mathf.Cos(angle) * 0.32f, 0.36f, Mathf.Sin(angle) * 0.32f);
                CreatePart(PrimitiveType.Cube, root, $"Spire_{i}", pos, new Vector3(0.12f, 0.24f, 0.12f), gold, Quaternion.Euler(0f, -angle * Mathf.Rad2Deg, 0f));
                Color gemCol = (i % 2 == 0) ? ruby : sapphire;
                CreatePart(PrimitiveType.Sphere, root, $"Gem_{i}", pos + Vector3.up * 0.15f, Vector3.one * 0.11f, gemCol, null, unlit: true);
            }
        }

        private void BuildChampionHalo(Transform root)
        {
            GameObject floatRoot = new GameObject("HaloFloatRoot");
            floatRoot.transform.SetParent(root, false);
            floatRoot.transform.localPosition = new Vector3(0f, 0.42f, 0f);
            _haloFloatRoot = floatRoot.transform;

            Color glowGold = new Color(1f, 0.90f, 0.25f, 1f);
            int segments = 12;
            float ringRadius = 0.42f;
            for (int i = 0; i < segments; i++)
            {
                float angle = i * Mathf.PI * 2f / segments;
                Vector3 pos = new Vector3(Mathf.Cos(angle) * ringRadius, 0f, Mathf.Sin(angle) * ringRadius);
                Quaternion rot = Quaternion.Euler(0f, -angle * Mathf.Rad2Deg, 0f);
                CreatePart(PrimitiveType.Cube, floatRoot.transform, $"HaloSeg_{i}", pos, new Vector3(0.09f, 0.08f, 0.24f), glowGold, rot, unlit: true);
            }
        }
    }
}
