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
        private static Texture2D _psxGrilleTex;
        private static Texture2D _psxPlateTex;
        private static Texture2D _psxSpoilerTex;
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
            _crustyPropGrimeTex = tex;
            return tex;
        }

        private static Texture2D GetPsxGrilleTexture()
        {
            if (_psxGrilleTex != null) return _psxGrilleTex;

            const int w = 64, h = 24;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.name = "MB_PsxGrilleTex";
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color dark = new Color(0.10f, 0.09f, 0.12f, 1f);
            Color chrome = new Color(0.64f, 0.66f, 0.60f, 1f);
            Color rust = new Color(0.46f, 0.28f, 0.16f, 1f);
            Color32[] pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool border = x < 2 || x >= w - 2 || y < 2 || y >= h - 2;
                    bool slat = ((y / 4) & 1) == 0 || ((x / 6) & 1) == 0;
                    Color c = border ? chrome : (slat ? chrome * 0.62f : dark);
                    if (Hash(x / 2, y / 2, 207) > 0.84f) c = Color.Lerp(c, rust, 0.65f);
                    pixels[y * w + x] = Quantize15Bit(c, x, y, 10f);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            _psxGrilleTex = tex;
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
            _crustyWheelTex = tex;
            return tex;
        }

        private static Texture2D GetPsxPlateTexture()
        {
            if (_psxPlateTex != null) return _psxPlateTex;

            const int w = 32, h = 12;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.name = "MB_PsxPlateTex";
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color bg = new Color(0.84f, 0.80f, 0.68f, 1f);
            Color blueTag = new Color(0.16f, 0.30f, 0.72f, 1f);
            Color ink = new Color(0.12f, 0.12f, 0.16f, 1f);
            Color rust = new Color(0.50f, 0.32f, 0.18f, 1f);
            Color32[] pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool border = x == 0 || x == w - 1 || y == 0 || y == h - 1;
                    bool tag = x >= 1 && x <= 4 && y >= 1 && y < h - 1;
                    bool digit = !tag && x >= 7 && x <= w - 3 && y >= 3 && y <= h - 4 &&
                        (((x - 7) % 4) < 3) && (Hash(x, y, 409) > 0.36f);
                    Color c = border ? ink : (tag ? blueTag : (digit ? ink : bg));
                    if (Hash(x / 2, y / 2, 433) > 0.84f) c = Color.Lerp(c, rust, 0.60f);
                    pixels[y * w + x] = Quantize15Bit(c, x, y, 10f);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            _psxPlateTex = tex;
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
            _psxSpoilerTex = tex;
            return tex;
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
            Material tapeMat = GetPsxDetailMat("MacarraTape", new Color(0.11f, 0.10f, 0.13f, 1f), null, 0.03f);
            Material grilleMat = GetPsxDetailMat("FrontGrille", Color.white, GetPsxGrilleTexture(), 0.055f);
            Material plateMat = GetPsxDetailMat("LicensePlate", Color.white, GetPsxPlateTexture(), 0.03f);
            Material headMat = GetPsxDetailMat("HeadlightDingy", new Color(0.96f, 0.90f, 0.54f, 1f), null, 0.05f);
            Material tailMat = GetPsxDetailMat("TaillightCrusty", new Color(0.86f, 0.14f, 0.12f, 1f), null, 0.05f);

            // Slightly crooked beat-up rusty front & rear PSX bumpers + aggressive street chin splitter lip
            float bumpY = minP.y + span.y * 0.18f;
            float bumpDepth = Mathf.Clamp(span.z * 0.042f, 0.06f, 0.15f);
            AddPart(root.transform, "PsxFrontBumper", PrimitiveType.Cube, rustMetal,
                new Vector3(mid.x, bumpY, maxP.z + bumpDepth * 0.18f), new Vector3(0f, 0f, 2.0f),
                new Vector3(span.x * 0.98f, span.y * 0.16f, bumpDepth));
            AddPart(root.transform, "PsxChinSplitter", PrimitiveType.Cube, darkPrimer,
                new Vector3(mid.x, minP.y + span.y * 0.08f, maxP.z + bumpDepth * 0.55f), new Vector3(4f, 0f, -1.5f),
                new Vector3(span.x * 1.02f, span.y * 0.055f, bumpDepth * 1.25f));
            AddPart(root.transform, "PsxRearBumper", PrimitiveType.Cube, rustMetal,
                new Vector3(mid.x, bumpY, minP.z - bumpDepth * 0.18f), new Vector3(0f, 0f, -2.2f),
                new Vector3(span.x * 0.98f, span.y * 0.16f, bumpDepth));

            // Crusty pixelated front radiator grille + dingy crooked square PSX headlights + angry taped "pestañas macarras" scowl!
            float lightY = minP.y + span.y * 0.34f;
            float lightDepth = Mathf.Clamp(span.z * 0.025f, 0.04f, 0.09f);
            AddPart(root.transform, "PsxGrille", PrimitiveType.Cube, grilleMat,
                new Vector3(mid.x, lightY, maxP.z + lightDepth * 0.25f), Vector3.zero,
                new Vector3(span.x * 0.48f, span.y * 0.16f, lightDepth));
            AddPart(root.transform, "PsxFrontPlate", PrimitiveType.Cube, plateMat,
                new Vector3(mid.x + span.x * 0.03f, bumpY - span.y * 0.01f, maxP.z + bumpDepth * 0.72f),
                new Vector3(0f, 0f, -4.5f),
                new Vector3(span.x * 0.30f, span.y * 0.12f, lightDepth * 0.55f));
            AddPart(root.transform, "PsxHeadL", PrimitiveType.Cube, headMat,
                new Vector3(mid.x - span.x * 0.35f, lightY, maxP.z + lightDepth * 0.32f), new Vector3(0f, 0f, -4f),
                new Vector3(span.x * 0.20f, span.y * 0.13f, lightDepth));
            AddPart(root.transform, "PsxHeadR", PrimitiveType.Cube, headMat,
                new Vector3(mid.x + span.x * 0.35f, lightY, maxP.z + lightDepth * 0.32f), new Vector3(0f, 0f, 3f),
                new Vector3(span.x * 0.20f, span.y * 0.13f, lightDepth));
            // Angry V-angled black tape headlight eyebrows (classic 90s street-punk "macarrilla" scowl!)
            AddPart(root.transform, "PsxAngryBrowL", PrimitiveType.Cube, tapeMat,
                new Vector3(mid.x - span.x * 0.34f, lightY + span.y * 0.055f, maxP.z + lightDepth * 0.62f),
                new Vector3(0f, 0f, -16f),
                new Vector3(span.x * 0.24f, span.y * 0.055f, lightDepth * 0.70f));
            AddPart(root.transform, "PsxAngryBrowR", PrimitiveType.Cube, tapeMat,
                new Vector3(mid.x + span.x * 0.34f, lightY + span.y * 0.055f, maxP.z + lightDepth * 0.62f),
                new Vector3(0f, 0f, 16f),
                new Vector3(span.x * 0.24f, span.y * 0.055f, lightDepth * 0.70f));

            // F-106: Crooked DIY bolted-on rusty hood intake scoop ("toma de aire macarra") sitting forward on the hood
            float hoodY = minP.y + span.y * 0.54f;
            float hoodZ = mid.z + span.z * 0.30f;
            AddPart(root.transform, "PsxHoodScoop", PrimitiveType.Cube, darkPrimer,
                new Vector3(mid.x - span.x * 0.02f, hoodY, hoodZ), new Vector3(-4f, 2.5f, 2.0f),
                new Vector3(span.x * 0.28f, span.y * 0.095f, span.z * 0.14f));
            AddPart(root.transform, "PsxHoodScoopMouth", PrimitiveType.Cube, tapeMat,
                new Vector3(mid.x - span.x * 0.02f, hoodY + span.y * 0.005f, hoodZ + span.z * 0.068f), new Vector3(-4f, 2.5f, 2.0f),
                new Vector3(span.x * 0.21f, span.y * 0.055f, span.z * 0.026f));

            // F-106: Oversized crooked DIY rusty "TUNING" rear GT spoiler bolted to trunk (well behind roof hats & P1..P4!)
            float spoilerZ = minP.z + span.z * 0.07f;
            float strutBaseY = minP.y + span.y * 0.54f;
            float wingY = minP.y + span.y * 0.88f;
            float strutH = wingY - strutBaseY;
            AddPart(root.transform, "PsxSpoilerStrutL", PrimitiveType.Cube, rustMetal,
                new Vector3(mid.x - span.x * 0.28f, strutBaseY + strutH * 0.5f, spoilerZ), new Vector3(-12f, 0f, 3f),
                new Vector3(span.x * 0.055f, strutH, span.z * 0.07f));
            AddPart(root.transform, "PsxSpoilerStrutR", PrimitiveType.Cube, rustMetal,
                new Vector3(mid.x + span.x * 0.28f, strutBaseY + strutH * 0.5f, spoilerZ), new Vector3(-12f, 0f, -2f),
                new Vector3(span.x * 0.055f, strutH, span.z * 0.07f));
            AddPart(root.transform, "PsxSpoilerWing", PrimitiveType.Cube, spoilerMat,
                new Vector3(mid.x, wingY, spoilerZ - span.z * 0.02f), new Vector3(11f, 0f, -2.6f),
                new Vector3(span.x * 1.10f, span.y * 0.065f, span.z * 0.15f));
            AddPart(root.transform, "PsxSpoilerEndL", PrimitiveType.Cube, rustMetal,
                new Vector3(mid.x - span.x * 0.54f, wingY - span.y * 0.01f, spoilerZ - span.z * 0.02f), new Vector3(11f, 0f, -2.6f),
                new Vector3(span.x * 0.045f, span.y * 0.19f, span.z * 0.18f));
            AddPart(root.transform, "PsxSpoilerEndR", PrimitiveType.Cube, rustMetal,
                new Vector3(mid.x + span.x * 0.54f, wingY + span.y * 0.01f, spoilerZ - span.z * 0.02f), new Vector3(11f, 0f, -2.6f),
                new Vector3(span.x * 0.045f, span.y * 0.19f, span.z * 0.18f));

            // Crusty red rear brake lights + crooked rear license plate + twin angled oversized rusty "tubarro" exhausts!
            AddPart(root.transform, "PsxTailL", PrimitiveType.Cube, tailMat,
                new Vector3(mid.x - span.x * 0.34f, lightY, minP.z - lightDepth * 0.32f), new Vector3(0f, 0f, 3f),
                new Vector3(span.x * 0.21f, span.y * 0.12f, lightDepth));
            AddPart(root.transform, "PsxTailR", PrimitiveType.Cube, tailMat,
                new Vector3(mid.x + span.x * 0.34f, lightY, minP.z - lightDepth * 0.32f), new Vector3(0f, 0f, -3f),
                new Vector3(span.x * 0.21f, span.y * 0.12f, lightDepth));
            AddPart(root.transform, "PsxRearPlate", PrimitiveType.Cube, plateMat,
                new Vector3(mid.x - span.x * 0.02f, lightY - span.y * 0.04f, minP.z - lightDepth * 0.45f),
                new Vector3(0f, 180f, 3.5f),
                new Vector3(span.x * 0.28f, span.y * 0.11f, lightDepth * 0.5f));

            if (addRearExhaust)
            {
                // Twin upturned rusty street-tuning "tubarro" mufflers sticking out the rear!
                AddPart(root.transform, "PsxExhaustPipe", PrimitiveType.Cylinder, rustMetal,
                    new Vector3(mid.x + span.x * 0.22f, minP.y + span.y * 0.13f, minP.z - bumpDepth * 1.15f),
                    new Vector3(76f, 14f, 0f), new Vector3(span.x * 0.095f, span.z * 0.085f, span.x * 0.095f));
                AddPart(root.transform, "PsxExhaustPipe2", PrimitiveType.Cylinder, darkPrimer,
                    new Vector3(mid.x + span.x * 0.33f, minP.y + span.y * 0.14f, minP.z - bumpDepth * 1.05f),
                    new Vector3(78f, 10f, 0f), new Vector3(span.x * 0.085f, span.z * 0.075f, span.x * 0.085f));
            }

            root.SetActive(VisualPolishManager.EnhancedVisualsEnabled);
            root.AddComponent<PsxDetailVisibilitySync>();
        }
    }

    public sealed class PsxRoofLabelLifted : MonoBehaviour { }

    public sealed class PsxDetailVisibilitySync : MonoBehaviour
    {
        private void LateUpdate()
        {
            bool want = VisualPolishManager.EnhancedVisualsEnabled;
            if (gameObject.activeSelf != want)
                gameObject.SetActive(want);
        }
    }
}
