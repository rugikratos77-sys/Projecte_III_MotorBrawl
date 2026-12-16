using System.Collections.Generic;
using UnityEngine;

namespace MotorBrawl.Visuals
{
    /// <summary>
    /// F-104 (features/gemini-2026-12-04): Statically cached 1996 ugly PlayStation 1 (PSX) asset kit.
    /// Generates crusty 64x64 point-filtered (FilterMode.Point) Bayer-dithered PSX metal/grime/rust/grille
    /// textures and attaches subtle visual-only beat-up PSX junker details (crooked pixel grille, blocky
    /// headlights/taillights, bent exhaust pipe) to player vehicles with ZERO colliders and ZERO leaked GPU assets.
    /// </summary>
    public static class PsxUglyAssetStyler
    {
        private static Texture2D _crustyCarMetalTex;
        private static Texture2D _crustyPropGrimeTex;
        private static Texture2D _crustyWheelTex;
        private static Texture2D _psxSpoilerTex;
        private static Material _retroCursedSkyMat;
        private static readonly Dictionary<string, Material> SharedMats = new Dictionary<string, Material>();
        private static readonly Dictionary<PrimitiveType, Mesh> SharedPrims = new Dictionary<PrimitiveType, Mesh>();

        private static readonly int[] Bayer4 =
        {
            0, 8, 2, 10,
            12, 4, 14, 6,
            3, 11, 1, 9,
            15, 7, 13, 5
        };

        private static float Hash(int x, int y, int seed)
        {
            uint n = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
            n = (n ^ (n >> 13)) * 1274126177u;
            return ((n ^ (n >> 16)) & 0x7FFFFFFFu) / (float)0x7FFFFFFF;
        }

        private static Color Quantize15Bit(Color c, int x, int y, float levels = 14f)
        {
            float d = (Bayer4[(y & 3) * 4 + (x & 3)] / 16f - 0.5f) / levels;
            return new Color(
                Mathf.Round(Mathf.Clamp01(c.r + d) * levels) / levels,
                Mathf.Round(Mathf.Clamp01(c.g + d) * levels) / levels,
                Mathf.Round(Mathf.Clamp01(c.b + d) * levels) / levels,
                c.a);
        }

        /// <summary>
        /// Crusty 64x64 point-filtered PS1 car paint texture (bright neutral white-tinted base multiplied
        /// cleanly by Cars_* _BaseColor so player Red/Blue/Green/Yellow stay vivid while gaining ugly
        /// 1996 PSX panel seams, muddy fender grime, fake baked shine bands, rust specks & dither noise).
        /// </summary>
        public static Texture2D GetCrustyPsxCarTexture()
        {
            if (_crustyCarMetalTex != null) return _crustyCarMetalTex;

            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "MB_PsxCrustyCarTex";
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Repeat;

            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = (float)y / (size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / (size - 1);
                    // F-104 / F-106: Coarse 2px blocky PS1 paint noise + cheap DIY racing stripe + rusty macarrilla patina
                    float coarse = Hash(x / 2, y / 2, 17);
                    float blotch = Hash(x / 4, y / 4, 29);
                    float fine = Hash(x, y, 53);
                    float fakeShine = Mathf.Abs(v - 0.68f) < 0.06f ? 0.14f : 0f;
                    float lowerMud = Mathf.Clamp01((0.30f - v) * 2.1f) * 0.30f;

                    // Cheap off-kilter DIY twin street-racer stripes (subtle value pop so player tint stays vivid!)
                    bool twinStripe = (x >= 26 && x <= 29) || (x >= 33 && x <= 36);
                    // Chunky dark pixel door/hood panel seam lines
                    bool panelSeam = (x == 1 || x == 32 || y == 14 || y == 46) && (coarse > 0.18f);
                    // Heavier crusty iron-oxide rust blisters & lower rocker-panel corrosion
                    bool heavyRust = (blotch > 0.78f && coarse > 0.42f) || (v < 0.22f && coarse > 0.62f);
                    // Unpainted primer-grey body-filler patch & silver duct tape holding panels together!
                    bool primerPatch = x >= 44 && x <= 57 && y >= 22 && y <= 34 && blotch > 0.32f;
                    bool ductTape = (x >= 6 && x <= 19 && y >= 43 && y <= 48) || (x >= 46 && x <= 58 && y >= 11 && y <= 15);
                    bool scratch = Mathf.Abs(((x * 2 + y) % 31) - 15) == 0 && fine > 0.68f;

                    float lum = 0.90f + (coarse - 0.5f) * 0.22f + (fine - 0.5f) * 0.14f + fakeShine - lowerMud;
                    if (twinStripe) lum = Mathf.Clamp01(lum + 0.12f);
                    if (scratch) lum *= 0.65f;
                    Color c = new Color(lum, lum * 0.98f, lum * 0.94f, 1f);

                    if (primerPatch)
                        c = new Color(0.70f, 0.71f, 0.73f, 1f) * (0.90f + (fine - 0.5f) * 0.18f);
                    if (heavyRust)
                        c = new Color(0.64f, 0.36f, 0.19f, 1f) * (0.88f + (coarse - 0.5f) * 0.24f);
                    if (ductTape)
                        c = new Color(0.80f, 0.82f, 0.84f, 1f) * (((y & 1) == 0) ? 1.0f : 0.88f);
                    if (panelSeam)
                        c *= 0.52f;

                    pixels[y * size + x] = Quantize15Bit(c, x, y, 12f);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            _crustyCarMetalTex = tex;
            return tex;
        }

        /// <summary>
        /// Crusty 64x64 point-filtered PS1 grime/concrete/bark texture for untextured world props & buildings.
        /// </summary>
        public static Texture2D GetCrustyPsxPropTexture()
        {
            if (_crustyPropGrimeTex != null) return _crustyPropGrimeTex;

            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "MB_PsxCrustyPropTex";
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Repeat;

            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float block = Hash(x / 4, y / 4, 91);
                    float fine = Hash(x / 2, y / 2, 137);
                    bool crack = Mathf.Abs(((x + y / 2) % 24) - 12) == 0 && block > 0.6f;
                    float lum = 0.88f + (block - 0.5f) * 0.26f + (fine - 0.5f) * 0.18f;
                    if (crack) lum *= 0.62f;
                    Color c = new Color(lum, lum * 0.98f, lum * 0.93f, 1f);
                    pixels[y * size + x] = Quantize15Bit(c, x, y, 11f);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            _crustyPropGrimeTex = tex;
            return tex;
        }

        /// <summary>
        /// Crusty 32x32 point-filtered 1996 PSX steelie wheel / muddy tread texture.
        /// </summary>
        public static Texture2D GetCrustyPsxWheelTexture()
        {
            if (_crustyWheelTex != null) return _crustyWheelTex;

            const int size = 32;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "MB_PsxCrustyWheelTex";
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Repeat;

            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - 15.5f) / 15.5f;
                    float dy = (y - 15.5f) / 15.5f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float n = Hash(x / 2, y / 2, 311);

                    // Chunky PS1 tire sidewall / muddy tread + ugly octagonal rusty hubcap center
                    Color c;
                    if (r < 0.46f)
                    {
                        bool lug = r > 0.14f && r < 0.30f && ((Mathf.Abs(dx) < 0.08f) || (Mathf.Abs(dy) < 0.08f));
                        float rim = 0.72f + (n - 0.5f) * 0.24f;
                        c = lug ? new Color(0.24f, 0.20f, 0.18f, 1f) : new Color(rim, rim * 0.96f, rim * 0.88f, 1f);
                        if (n > 0.78f) c = Color.Lerp(c, new Color(0.55f, 0.34f, 0.18f, 1f), 0.65f);
                    }
                    else
                    {
                        bool tread = ((x + y) & 3) == 0;
                        float lum = tread ? 0.34f : 0.48f;
                        lum += (n - 0.5f) * 0.18f;
                        c = new Color(lum, lum * 0.97f, lum * 0.93f, 1f);
                    }
                    pixels[y * size + x] = Quantize15Bit(c, x, y, 10f);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            _crustyWheelTex = tex;
            return tex;
        }

        /// <summary>
        /// F-106: Beat-up primer + hazard-striped "macarrilla" DIY street-tuning GT spoiler texture with rust & tape.
        /// </summary>
        private static Texture2D GetPsxSpoilerTexture()
        {
            if (_psxSpoilerTex != null) return _psxSpoilerTex;

            const int w = 64, h = 24;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.name = "MB_PsxSpoilerTex";
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color primer = new Color(0.24f, 0.24f, 0.28f, 1f);
            Color hazardYellow = new Color(0.95f, 0.78f, 0.10f, 1f);
            Color darkInk = new Color(0.10f, 0.09f, 0.12f, 1f);
            Color rust = new Color(0.56f, 0.28f, 0.14f, 1f);
            Color tape = new Color(0.72f, 0.74f, 0.76f, 1f);

            Color32[] pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float n = Hash(x / 2, y / 2, 503);
                    bool edgeStrip = y < 5 || y >= h - 5;
                    bool hazardBand = (((x + y) / 4) & 1) == 0;
                    Color c = edgeStrip ? (hazardBand ? hazardYellow : darkInk) : primer * (0.85f + n * 0.30f);
                    if (x >= 18 && x <= 23) c = tape * (0.90f + n * 0.16f); // Duct-tape wrap around the wing!
                    if (n > 0.76f) c = Color.Lerp(c, rust, 0.70f);
                    pixels[y * w + x] = Quantize15Bit(c, x, y, 10f);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            _psxSpoilerTex = tex;
            return tex;
        }

        /// <summary>
        /// F-108: Statically cached procedural 1998 dithered golden-magenta-indigo retro sunset skybox material (zero leaks).
        /// </summary>
        public static Material GetRetroCursedSkyboxMaterial()
        {
            if (_retroCursedSkyMat != null) return _retroCursedSkyMat;
            Shader sh = Shader.Find("MotorBrawl/URP/RetroCursedSky");
            if (sh == null) return null;
            _retroCursedSkyMat = new Material(sh) { name = "MB_RetroCursedSkyMat", hideFlags = HideFlags.DontUnloadUnusedAsset };
            return _retroCursedSkyMat;
        }

        private static Mesh GetPrimMesh(PrimitiveType type)
        {
            if (SharedPrims.TryGetValue(type, out Mesh cached) && cached != null)
                return cached;
            GameObject tmp = GameObject.CreatePrimitive(type);
            Mesh m = tmp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(tmp);
            SharedPrims[type] = m;
            return m;
        }

        private static Material GetPsxDetailMat(string key, Color color, Texture2D tex = null, float crush = 0.09f)
        {
            if (SharedMats.TryGetValue(key, out Material cached) && cached != null)
                return cached;

            Shader sh = Shader.Find("MotorBrawl/URP/CarToonOutline") ?? Shader.Find("Universal Render Pipeline/Lit");
            Material m = new Material(sh);
            m.name = "MB_PsxDetail_" + key;
            m.hideFlags = HideFlags.DontUnloadUnusedAsset;
            if (tex != null && m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_OutlinePixels")) m.SetFloat("_OutlinePixels", 2.0f);
            if (m.HasProperty("_PsxCrushScale")) m.SetFloat("_PsxCrushScale", crush);
            if (m.HasProperty("_PsxGrimeStrength")) m.SetFloat("_PsxGrimeStrength", 0.30f);
            SharedMats[key] = m;
            return m;
        }

        private static void AddPart(Transform parent, string name, PrimitiveType type, Material mat, Vector3 pos, Vector3 euler, Vector3 scale)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = GetPrimMesh(type);
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>
        /// Attaches beat-up ugly 1996 PSX junker accents (bent rusty rear bumper, crusty pixel front grille,
        /// crooked blocky headlights/taillights, janky bent exhaust pipe) onto gameplay cars.
        /// Appended as last child of vehicleChasis (zero GetChild index shifts, zero colliders, zero leaks).
        /// </summary>
        public static void AttachPsxCarDetailing(GameObject carRoot)
        {
            if (carRoot == null) return;

            // Lift roof "Player Text" (P1..P4) cleanly above the lumpy PSX-crushed car roof so it never clips!
            LiftCarRoofLabel(carRoot.transform);

            Transform chasis = carRoot.transform.Find("vehicleChasis");
            if (chasis == null || chasis.childCount == 0) return;
            if (chasis.Find("MB_PsxJunkerDetails") != null) return;

            MeshFilter bodyMf = chasis.GetChild(0).GetComponent<MeshFilter>();
            if (bodyMf == null || bodyMf.sharedMesh == null) return;

            // Measure exact car body bounds in vehicleChasis local space so bumper/lights sit dead-flush!
            Bounds lb = bodyMf.sharedMesh.bounds;
            Transform bt = bodyMf.transform;
            Vector3 minP = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 maxP = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sy = -1; sy <= 1; sy += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 p = chasis.InverseTransformPoint(bt.TransformPoint(lb.center + new Vector3(sx * lb.extents.x, sy * lb.extents.y, sz * lb.extents.z)));
                minP = Vector3.Min(minP, p);
                maxP = Vector3.Max(maxP, p);
            }

            BuildJunkerDetailsUnder(chasis, minP, maxP, addRearExhaust: true);
        }

        /// <summary>
        /// Dresses the 2 Main Menu hero cars (MenuCars/car1 & car2) with matching crooked ugly 1996 PSX
        /// rusty bumpers, pixelated radiator grille, dingy square headlights, and crooked license plate.
        /// </summary>
        public static void AttachPsxMenuCarDetailing(GameObject menuCar)
        {
            if (menuCar == null || menuCar.transform.childCount == 0) return;
            Transform bodyParent = menuCar.transform.GetChild(0);
            if (bodyParent == null || bodyParent.Find("MB_PsxJunkerDetails") != null) return;

            MeshFilter[] mfs = bodyParent.GetComponentsInChildren<MeshFilter>(false);
            if (mfs == null || mfs.Length == 0) return;

            Vector3 minP = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 maxP = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            bool any = false;
            for (int i = 0; i < mfs.Length; i++)
            {
                MeshFilter mf = mfs[i];
                if (mf == null || mf.sharedMesh == null) continue;
                Bounds lb = mf.sharedMesh.bounds;
                Transform bt = mf.transform;
                for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 p = bodyParent.InverseTransformPoint(bt.TransformPoint(lb.center + new Vector3(sx * lb.extents.x, sy * lb.extents.y, sz * lb.extents.z)));
                    minP = Vector3.Min(minP, p);
                    maxP = Vector3.Max(maxP, p);
                    any = true;
                }
            }
            if (!any) return;

            BuildJunkerDetailsUnder(bodyParent, minP, maxP, addRearExhaust: false);
        }

        private static void LiftCarRoofLabel(Transform carRoot)
        {
            Transform[] all = carRoot.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (t == null) continue;
                if ((t.name == "PlayerNumText" || t.name == "Player Text") && t.GetComponent<PsxRoofLabelLifted>() == null)
                {
                    t.localPosition += new Vector3(0f, 0.115f, 0f);
                    t.gameObject.AddComponent<PsxRoofLabelLifted>();
                }
            }
        }

        private static void BuildJunkerDetailsUnder(Transform host, Vector3 minP, Vector3 maxP, bool addRearExhaust)
        {
            Vector3 span = maxP - minP;
            if (span.x < 0.35f || span.z < 0.6f) return;
            Vector3 mid = (minP + maxP) * 0.5f;

            GameObject root = new GameObject("MB_PsxJunkerDetails");
            root.transform.SetParent(host, false);
            root.transform.SetAsLastSibling();

            Material rustMetal = GetPsxDetailMat("RustBumper", new Color(0.42f, 0.25f, 0.17f, 1f), GetCrustyPsxPropTexture(), 0.08f);
            Material darkPrimer = GetPsxDetailMat("MacarraPrimer", new Color(0.22f, 0.21f, 0.24f, 1f), GetCrustyPsxPropTexture(), 0.06f);
            Material spoilerMat = GetPsxDetailMat("MacarraSpoiler", Color.white, GetPsxSpoilerTexture(), 0.06f);
            Material tipMat = GetPsxDetailMat("MacarraTip", new Color(0.96f, 0.84f, 0.12f, 1f), null, 0.03f);

            // F-107: Keep the car's real modeled nose, headlights, grille, plate & hood 100% clean and unobstructed!
            // Rust, mud & grime are integrated seamlessly onto the real car mesh in MotorBrawl_CarToonOutline.shader.
            // Bolt ONLY flush-anchored street-punk ("macarrilla") rear mods cleanly embedded into the trunk & undercarriage:

            // 1. Crooked DIY rusty hazard-striped rear GT spoiler (struts anchored deep inside trunk deck -> zero floating gap!)
            float spoilerZ = minP.z + span.z * 0.085f;
            float strutBaseY = minP.y + span.y * 0.40f;
            float wingY = minP.y + span.y * 0.82f;
            float strutH = wingY - strutBaseY;
            AddPart(root.transform, "PsxSpoilerStrutL", PrimitiveType.Cube, rustMetal,
                new Vector3(mid.x - span.x * 0.27f, strutBaseY + strutH * 0.5f, spoilerZ), new Vector3(-10f, 0f, 2.5f),
                new Vector3(span.x * 0.052f, strutH, span.z * 0.068f));
            AddPart(root.transform, "PsxSpoilerStrutR", PrimitiveType.Cube, rustMetal,
                new Vector3(mid.x + span.x * 0.27f, strutBaseY + strutH * 0.5f, spoilerZ), new Vector3(-10f, 0f, -2.0f),
                new Vector3(span.x * 0.052f, strutH, span.z * 0.068f));
            AddPart(root.transform, "PsxSpoilerWing", PrimitiveType.Cube, spoilerMat,
                new Vector3(mid.x, wingY, spoilerZ - span.z * 0.015f), new Vector3(10f, 0f, -2.4f),
                new Vector3(span.x * 1.04f, span.y * 0.062f, span.z * 0.14f));
            AddPart(root.transform, "PsxSpoilerEndL", PrimitiveType.Cube, rustMetal,
                new Vector3(mid.x - span.x * 0.51f, wingY - span.y * 0.01f, spoilerZ - span.z * 0.015f), new Vector3(10f, 0f, -2.4f),
                new Vector3(span.x * 0.042f, span.y * 0.17f, span.z * 0.165f));
            AddPart(root.transform, "PsxSpoilerEndR", PrimitiveType.Cube, rustMetal,
                new Vector3(mid.x + span.x * 0.51f, wingY + span.y * 0.01f, spoilerZ - span.z * 0.015f), new Vector3(10f, 0f, -2.4f),
                new Vector3(span.x * 0.042f, span.y * 0.17f, span.z * 0.165f));

            // 2. Bent 90s street-punk CB whip antenna anchored into the rear left quarter panel with a bright yellow ball topper
            float antBaseY = minP.y + span.y * 0.45f;
            float antH = span.y * 0.72f;
            AddPart(root.transform, "PsxWhipAntenna", PrimitiveType.Cylinder, darkPrimer,
                new Vector3(mid.x - span.x * 0.43f, antBaseY + antH * 0.45f, minP.z + span.z * 0.16f),
                new Vector3(-16f, 0f, 9f), new Vector3(span.x * 0.024f, antH * 0.5f, span.x * 0.024f));
            AddPart(root.transform, "PsxAntennaBall", PrimitiveType.Sphere, tipMat,
                new Vector3(mid.x - span.x * 0.47f, antBaseY + antH * 0.90f, minP.z + span.z * 0.06f),
                Vector3.zero, new Vector3(span.x * 0.08f, span.x * 0.08f, span.x * 0.08f));

            if (addRearExhaust)
            {
                // 3. Twin upturned rusty "tubarro" mufflers emerging cleanly from underneath the rear bumper
                float bumpDepth = Mathf.Clamp(span.z * 0.042f, 0.06f, 0.15f);
                AddPart(root.transform, "PsxExhaustPipe", PrimitiveType.Cylinder, rustMetal,
                    new Vector3(mid.x + span.x * 0.22f, minP.y + span.y * 0.13f, minP.z - bumpDepth * 0.55f),
                    new Vector3(76f, 12f, 0f), new Vector3(span.x * 0.095f, span.z * 0.095f, span.x * 0.095f));
                AddPart(root.transform, "PsxExhaustPipe2", PrimitiveType.Cylinder, darkPrimer,
                    new Vector3(mid.x + span.x * 0.33f, minP.y + span.y * 0.14f, minP.z - bumpDepth * 0.45f),
                    new Vector3(78f, 9f, 0f), new Vector3(span.x * 0.085f, span.z * 0.085f, span.x * 0.085f));
            }

            root.AddComponent<PsxDetailVisibilitySync>();
            root.SetActive(VisualPolishManager.EnhancedVisualsEnabled);
        }
    }

    public sealed class PsxRoofLabelLifted : MonoBehaviour { }

    public sealed class PsxDetailVisibilitySync : MonoBehaviour
    {
        private void Awake()
        {
            VisualPolishManager.OnEnhancedVisualsChanged -= HandleEnhancedVisualsChanged;
            VisualPolishManager.OnEnhancedVisualsChanged += HandleEnhancedVisualsChanged;
            if (gameObject.activeSelf != VisualPolishManager.EnhancedVisualsEnabled)
                gameObject.SetActive(VisualPolishManager.EnhancedVisualsEnabled);
        }

        private void OnDestroy()
        {
            VisualPolishManager.OnEnhancedVisualsChanged -= HandleEnhancedVisualsChanged;
        }

        private void HandleEnhancedVisualsChanged(bool enabled)
        {
            if (this != null && gameObject != null && gameObject.activeSelf != enabled)
                gameObject.SetActive(enabled);
        }
    }
}
