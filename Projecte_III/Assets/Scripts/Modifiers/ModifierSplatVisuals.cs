using System.Collections.Generic;
using UnityEngine;

namespace MotorBrawl.Modifiers
{
    /// <summary>
    /// Shared zero-leak cartoon visual kit for Oil Slicks and Paint Splats on the track,
    /// Derby Arena deck, and coated cars (F-016). Replaces the broken URP-10 depth-projection
    /// shader with crisp unlit alpha-blended cartoon splat quads using cached static assets.
    /// </summary>
    public static class ModifierSplatVisuals
    {
        public static readonly Color[] PaintPalette =
        {
            new Color(1.00f, 0.16f, 0.56f, 1f), // Hot Magenta
            new Color(0.05f, 0.85f, 1.00f, 1f), // Electric Cyan
            new Color(0.55f, 0.96f, 0.12f, 1f), // Acid Lime
            new Color(1.00f, 0.52f, 0.08f, 1f), // Solar Orange
        };

        private static Mesh _flatSplatMesh;
        private static Texture2D _oilSplatTexture;
        private static Texture2D _paintSplatTexture;
        private static Material _oilFloorMaterial;
        private static Material _oilBulletMaterial;
        private static Material[] _paintFloorMaterials;
        private static Material[] _paintBulletMaterials;

        public static Color GetPaintColorForIndex(int colorIndex)
        {
            int idx = Mathf.Abs(colorIndex) % PaintPalette.Length;
            return PaintPalette[idx];
        }

        public static Mesh GetFlatSplatMesh()
        {
            if (_flatSplatMesh != null) return _flatSplatMesh;

            Mesh mesh = new Mesh { name = "MotorBrawl_FlatSplatQuad" };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, 0f, -0.5f),
                new Vector3(-0.5f, 0f,  0.5f),
                new Vector3( 0.5f, 0f,  0.5f),
                new Vector3( 0.5f, 0f, -0.5f),
            };
            mesh.normals = new[]
            {
                Vector3.up, Vector3.up, Vector3.up, Vector3.up
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 0f),
            };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            mesh.hideFlags = HideFlags.HideAndDontSave;
            _flatSplatMesh = mesh;
            return _flatSplatMesh;
        }

        public static Material GetOilFloorMaterial()
        {
            if (_oilFloorMaterial != null) return _oilFloorMaterial;

            Texture2D tex = GetOilSplatTexture();
            _oilFloorMaterial = CreateTransparentUnlitMaterial("MotorBrawl_OilFloorSplatMat", tex, Color.white, 3050);
            return _oilFloorMaterial;
        }

        public static Material GetOilBulletMaterial()
        {
            if (_oilBulletMaterial != null) return _oilBulletMaterial;

            _oilBulletMaterial = CreateOpaqueBulletMaterial("MotorBrawl_OilBulletMat", new Color(0.06f, 0.07f, 0.11f, 1f), 0.92f);
            return _oilBulletMaterial;
        }

        public static Material GetPaintFloorMaterial(int colorIndex)
        {
            EnsurePaintMaterialArrays();
            int idx = Mathf.Abs(colorIndex) % PaintPalette.Length;
            if (_paintFloorMaterials[idx] == null)
            {
                Texture2D tex = GetPaintSplatTexture();
                _paintFloorMaterials[idx] = CreateTransparentUnlitMaterial(
                    $"MotorBrawl_PaintFloorSplatMat_{idx}",
                    tex,
                    PaintPalette[idx],
                    3055);
            }
            return _paintFloorMaterials[idx];
        }

        public static Material GetPaintBulletMaterial(int colorIndex)
        {
            EnsurePaintMaterialArrays();
            int idx = Mathf.Abs(colorIndex) % PaintPalette.Length;
            if (_paintBulletMaterials[idx] == null)
            {
                _paintBulletMaterials[idx] = CreateOpaqueBulletMaterial(
                    $"MotorBrawl_PaintBulletMat_{idx}",
                    PaintPalette[idx],
                    0.82f);
            }
            return _paintBulletMaterials[idx];
        }

        private static void EnsurePaintMaterialArrays()
        {
            if (_paintFloorMaterials == null || _paintFloorMaterials.Length != PaintPalette.Length)
                _paintFloorMaterials = new Material[PaintPalette.Length];
            if (_paintBulletMaterials == null || _paintBulletMaterials.Length != PaintPalette.Length)
                _paintBulletMaterials = new Material[PaintPalette.Length];
        }

        private static Material CreateTransparentUnlitMaterial(string matName, Texture2D tex, Color tint, int queue)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Sprites/Default")
                ?? Shader.Find("Unlit/Transparent");
            Material mat = new Material(shader) { name = matName, hideFlags = HideFlags.HideAndDontSave };

            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);

            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);

            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = queue;
            return mat;
        }

        private static Material CreateOpaqueBulletMaterial(string matName, Color color, float smoothness)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Standard");
            Material mat = new Material(shader) { name = matName, hideFlags = HideFlags.HideAndDontSave };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            return mat;
        }

        private static Texture2D GetOilSplatTexture()
        {
            if (_oilSplatTexture != null) return _oilSplatTexture;

            const int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "MotorBrawl_OilSplatTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };

            Color32[] pixels = new Color32[size * size];
            Color coreBlack = new Color(0.05f, 0.06f, 0.10f, 0.96f);
            Color oilSheenPurple = new Color(0.24f, 0.19f, 0.48f, 0.96f);
            Color oilSheenTeal = new Color(0.11f, 0.42f, 0.50f, 0.96f);
            Color specHighlight = new Color(0.68f, 0.80f, 0.98f, 0.96f);
            Color rimInk = new Color(0.02f, 0.02f, 0.04f, 0.98f);

            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f - half) / half;
                    float ny = (y + 0.5f - half) / half;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = Mathf.Atan2(ny, nx);

                    // Organic wavy oil puddle silhouette + 3 detached satellite droplets
                    float edge = 0.74f
                        + 0.10f * Mathf.Sin(a * 3f + 0.4f)
                        + 0.07f * Mathf.Cos(a * 5f - 0.8f)
                        + 0.04f * Mathf.Sin(a * 7f + 1.2f);

                    float dMain = r - edge;
                    float dDrop1 = Vector2.Distance(new Vector2(nx, ny), new Vector2(0.74f, 0.46f)) - 0.11f;
                    float dDrop2 = Vector2.Distance(new Vector2(nx, ny), new Vector2(-0.72f, -0.44f)) - 0.09f;
                    float dDrop3 = Vector2.Distance(new Vector2(nx, ny), new Vector2(-0.22f, 0.82f)) - 0.075f;
                    float sdf = Mathf.Min(dMain, Mathf.Min(dDrop1, Mathf.Min(dDrop2, dDrop3)));

                    if (sdf > 0.04f)
                    {
                        pixels[y * size + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    float alpha = Mathf.Clamp01((0.04f - sdf) / 0.06f);
                    Color c = coreBlack;

                    // Iridescent rainbow-oil swirl ring so oil is unmistakably readable even on dark tarmac
                    float swirl = Mathf.Sin(r * 10f + a * 2f) * 0.5f + 0.5f;
                    if (r > 0.22f && r < edge - 0.08f)
                    {
                        Color sheen = Color.Lerp(oilSheenPurple, oilSheenTeal, swirl);
                        c = Color.Lerp(c, sheen, 0.55f);
                    }

                    // Bold glossy cartoon specular crescent
                    float hlDist = Vector2.Distance(new Vector2(nx + 0.24f, ny - 0.24f), Vector2.zero);
                    if (hlDist < 0.22f && hlDist > 0.11f && nx < 0.05f && ny > -0.05f)
                        c = Color.Lerp(c, specHighlight, 0.82f);
                    else if (Vector2.Distance(new Vector2(nx - 0.30f, ny + 0.26f), Vector2.zero) < 0.07f)
                        c = Color.Lerp(c, specHighlight, 0.70f);

                    // Crisp dark ink border
                    if (sdf > -0.055f)
                        c = Color.Lerp(c, rimInk, 0.90f);

                    c.a *= alpha;
                    pixels[y * size + x] = c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(true, false);
            _oilSplatTexture = tex;
            return _oilSplatTexture;
        }

        private static Texture2D GetPaintSplatTexture()
        {
            if (_paintSplatTexture != null) return _paintSplatTexture;

            const int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "MotorBrawl_PaintSplatTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };

            Color32[] pixels = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f - half) / half;
                    float ny = (y + 0.5f - half) / half;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = Mathf.Atan2(ny, nx);

                    // Starburst cartoon paint splatter with fingered splash lobes + outer droplets
                    float edge = 0.62f
                        + 0.16f * Mathf.Pow(Mathf.Abs(Mathf.Sin(a * 3.5f + 0.2f)), 1.4f)
                        + 0.10f * Mathf.Cos(a * 6f - 0.6f)
                        + 0.05f * Mathf.Sin(a * 9f + 1.1f);

                    float dMain = r - edge;
                    float d1 = Vector2.Distance(new Vector2(nx, ny), new Vector2(0.76f, 0.32f)) - 0.10f;
                    float d2 = Vector2.Distance(new Vector2(nx, ny), new Vector2(-0.74f, 0.42f)) - 0.09f;
                    float d3 = Vector2.Distance(new Vector2(nx, ny), new Vector2(0.18f, -0.80f)) - 0.095f;
                    float d4 = Vector2.Distance(new Vector2(nx, ny), new Vector2(-0.48f, -0.68f)) - 0.07f;
                    float sdf = Mathf.Min(dMain, Mathf.Min(d1, Mathf.Min(d2, Mathf.Min(d3, d4))));

                    if (sdf > 0.035f)
                    {
                        pixels[y * size + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    float alpha = Mathf.Clamp01((0.035f - sdf) / 0.055f);

                    // White base tinted by material _BaseColor, with glossy comic highlight and dark shaded rim
                    float shade = 0.96f;
                    if (sdf > -0.055f)
                        shade = 0.32f; // dark comic ink rim
                    else if (Vector2.Distance(new Vector2(nx + 0.20f, ny - 0.22f), Vector2.zero) < 0.18f)
                        shade = 1.0f;  // wet paint specular pop
                    else if (r > 0.45f)
                        shade = 0.86f;

                    Color c = new Color(shade, shade, shade, 0.96f * alpha);
                    if (Vector2.Distance(new Vector2(nx + 0.20f, ny - 0.22f), Vector2.zero) < 0.12f && sdf < -0.08f)
                        c = new Color(1f, 1f, 1f, 0.98f * alpha);

                    pixels[y * size + x] = c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(true, false);
            _paintSplatTexture = tex;
            return _paintSplatTexture;
        }
    }

    /// <summary>
    /// Renders unmistakable cartoon paint splatters hugging a car hit by Paint Pistol (or driving through paint),
    /// using cached shared materials/meshes (0 leaked materials) and fading cleanly when the paint timer expires.
    /// </summary>
    public class CarPaintCoatEffect : MonoBehaviour
    {
        private GameObject _coatRoot;
        private readonly List<Transform> _splatPatches = new List<Transform>();
        private readonly List<MeshRenderer> _splatRenderers = new List<MeshRenderer>();
        private Vector3[] _baseScales;
        private float _remainingTime;
        private float _totalDuration = 1f;
        private int _colorIndex;

        public bool IsActive => _coatRoot != null && _coatRoot.activeSelf && _remainingTime > 0f;
        public int ActivePatchCount => IsActive ? _splatPatches.Count : 0;

        public void ApplyCoat(float duration, int colorIndex)
        {
            _remainingTime = Mathf.Max(_remainingTime, duration);
            _totalDuration = Mathf.Max(_totalDuration, _remainingTime);
            _colorIndex = Mathf.Abs(colorIndex) % ModifierSplatVisuals.PaintPalette.Length;

            EnsureVisualsCreated();
            Material mat = ModifierSplatVisuals.GetPaintFloorMaterial(_colorIndex);
            for (int i = 0; i < _splatRenderers.Count; i++)
            {
                if (_splatRenderers[i] != null)
                    _splatRenderers[i].sharedMaterial = mat;
            }

            if (_coatRoot != null)
            {
                _coatRoot.SetActive(true);
                for (int i = 0; i < _splatPatches.Count; i++)
                {
                    if (_splatPatches[i] != null)
                        _splatPatches[i].localScale = _baseScales[i];
                }
            }
        }

        public void ClearCoat()
        {
            _remainingTime = 0f;
            if (_coatRoot != null)
                _coatRoot.SetActive(false);
        }

        private void EnsureVisualsCreated()
        {
            if (_coatRoot != null) return;

            Transform chassis = transform.Find("vehicleChasis");
            Transform mountParent = chassis != null ? chassis : transform;

            // Measure chassis local bounds so paint splatters hug the car body cleanly without clipping inside
            float topY = 0.92f;
            float sideX = 0.86f;
            float frontZ = 1.15f;
            MeshFilter mf = mountParent.GetComponentInChildren<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                Bounds b = mf.sharedMesh.bounds;
                topY = Mathf.Clamp(b.max.y + 0.06f, 0.55f, 1.45f);
                sideX = Mathf.Clamp(Mathf.Max(Mathf.Abs(b.min.x), Mathf.Abs(b.max.x)) + 0.05f, 0.65f, 1.35f);
                frontZ = Mathf.Clamp(Mathf.Max(Mathf.Abs(b.min.z), Mathf.Abs(b.max.z)) * 0.55f, 0.65f, 1.45f);
            }

            _coatRoot = new GameObject("CarPaintCoatVisuals");
            _coatRoot.transform.SetParent(mountParent, false);
            _coatRoot.transform.localPosition = Vector3.zero;
            _coatRoot.transform.localRotation = Quaternion.identity;
            _coatRoot.transform.localScale = Vector3.one;

            Mesh quadMesh = ModifierSplatVisuals.GetFlatSplatMesh();
            Material mat = ModifierSplatVisuals.GetPaintFloorMaterial(_colorIndex);

            // 4 vivid cartoon paint splats covering roof, hood, left side, and right side
            Vector3[] positions =
            {
                new Vector3(0.05f, topY, 0.08f),
                new Vector3(-0.12f, topY * 0.84f, -frontZ * 0.68f),
                new Vector3(sideX, topY * 0.52f, 0.0f),
                new Vector3(-sideX, topY * 0.52f, 0.05f),
            };
            Quaternion[] rotations =
            {
                Quaternion.Euler(0f, 18f, 0f),
                Quaternion.Euler(-12f, -35f, 0f),
                Quaternion.Euler(0f, 0f, -90f),
                Quaternion.Euler(0f, 0f, 90f),
            };
            _baseScales = new[]
            {
                new Vector3(1.55f, 1f, 1.55f),
                new Vector3(1.25f, 1f, 1.25f),
                new Vector3(1.15f, 1f, 1.35f),
                new Vector3(1.15f, 1f, 1.35f),
            };

            _splatPatches.Clear();
            _splatRenderers.Clear();
            for (int i = 0; i < positions.Length; i++)
            {
                GameObject patch = new GameObject($"PaintPatch_{i}");
                patch.transform.SetParent(_coatRoot.transform, false);
                patch.transform.localPosition = positions[i];
                patch.transform.localRotation = rotations[i];
                patch.transform.localScale = _baseScales[i];

                patch.AddComponent<MeshFilter>().sharedMesh = quadMesh;
                MeshRenderer mr = patch.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;

                _splatPatches.Add(patch.transform);
                _splatRenderers.Add(mr);
            }
        }

        private void Update()
        {
            if (_remainingTime <= 0f) return;

            _remainingTime -= Time.deltaTime;
            if (_remainingTime <= 0f)
            {
                ClearCoat();
                return;
            }

            // Shrink smoothly during the last 0.65s so paint wears off cleanly
            if (_remainingTime < 0.65f && _baseScales != null)
            {
                float t = Mathf.Clamp01(_remainingTime / 0.65f);
                for (int i = 0; i < _splatPatches.Count; i++)
                {
                    if (_splatPatches[i] != null)
                        _splatPatches[i].localScale = _baseScales[i] * t;
                }
            }
        }
    }
}
