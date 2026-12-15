using System.Collections.Generic;
using UnityEngine;

namespace MotorBrawl.Visuals
{
    /// <summary>
    /// F-095 (feature/newStyle): Statically cached 1998 bootleg PS1 retro-cursed asset kit.
    /// Generates crisp point-filtered (FilterMode.Point) 64x64 / 128x128 dithered pixel textures,
    /// low-poly procedural meshes, and shared CarToonOutline / WorldToonCel materials so EVERY
    /// cursed vehicle, giant pink bunny tunnel, checkered track, and haunted carnival landmark
    /// allocates ZERO per-match GPU materials (strictly 0 leaks).
    /// </summary>
    public static class CursedAssetFactory
    {
        private static readonly Dictionary<string, Texture2D> TexCache = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, Material> MatCache = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Mesh> MeshCache = new Dictionary<string, Mesh>();
        private static Material _skyboxMat;

        private static readonly float[] Bayer4 =
        {
            0f, 8f, 2f, 10f,
            12f, 4f, 14f, 6f,
            3f, 11f, 1f, 9f,
            15f, 7f, 13f, 5f
        };

        private static float Bayer(int x, int y) => (Bayer4[(y & 3) * 4 + (x & 3)] / 16f) - 0.5f;

        private static Color Quantize15Bit(Color c, int x, int y, float levels = 18f)
        {
            float d = Bayer(x, y) / levels;
            float r = Mathf.Round(Mathf.Clamp01(c.r + d) * levels) / levels;
            float g = Mathf.Round(Mathf.Clamp01(c.g + d) * levels) / levels;
            float b = Mathf.Round(Mathf.Clamp01(c.b + d) * levels) / levels;
            return new Color(r, g, b, c.a);
        }

        private static float Hash(int x, int y, int seed = 0)
        {
            uint n = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
            n = (n ^ (n >> 13)) * 1274126177u;
            return ((n ^ (n >> 16)) & 0x7FFFFFFFu) / (float)0x7FFFFFFF;
        }

        public static Material GetRetroCursedSkyboxMaterial()
        {
            if (_skyboxMat != null) return _skyboxMat;
            Shader s = Shader.Find("MotorBrawl/URP/RetroCursedSky");
            if (s == null) return null;
            _skyboxMat = new Material(s);
            _skyboxMat.name = "MB_RetroCursedSkyboxMat";
            return _skyboxMat;
        }

        public static Mesh GetPrimitiveMesh(PrimitiveType type)
        {
            string key = "Prim_" + type;
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null)
                return cached;

            GameObject tmp = GameObject.CreatePrimitive(type);
            MeshFilter mf = tmp.GetComponent<MeshFilter>();
            Mesh m = mf != null ? mf.sharedMesh : null;
            Object.DestroyImmediate(tmp);
            if (m != null) MeshCache[key] = m;
            return m;
        }

        public static GameObject CreateVisualPart(
            string name,
            Transform parent,
            PrimitiveType primitive,
            Material material,
            Vector3 localPos,
            Vector3 localEuler,
            Vector3 localScale)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(localEuler);
            go.transform.localScale = localScale;

            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = GetPrimitiveMesh(primitive);

            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = true;
            return go;
        }

        public static Material GetToonMaterial(string key, Color baseColor, Texture2D tex = null, float outlinePixels = 3.2f, float sat = 1.32f)
        {
            if (MatCache.TryGetValue(key, out Material cached) && cached != null)
                return cached;

            Shader sh = Shader.Find("MotorBrawl/URP/CarToonOutline")
                ?? Shader.Find("MotorBrawl/URP/WorldToonCel")
                ?? Shader.Find("Universal Render Pipeline/Lit");
            Material mat = new Material(sh);
            mat.name = "MB_Cursed_" + key;
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            if (mat.HasProperty("_OutlineColor")) mat.SetColor("_OutlineColor", new Color(0.05f, 0.02f, 0.10f, 1f));
            if (mat.HasProperty("_OutlinePixels")) mat.SetFloat("_OutlinePixels", outlinePixels);
            if (mat.HasProperty("_OutlineWidth")) mat.SetFloat("_OutlineWidth", outlinePixels > 0.1f ? 0.024f : 0f);
            if (mat.HasProperty("_SaturationBoost")) mat.SetFloat("_SaturationBoost", sat);
            MatCache[key] = mat;
            return mat;
        }

        public static Material GetWorldMaterial(string key, Color baseColor, Texture2D tex = null, float tiling = 1f)
        {
            if (MatCache.TryGetValue(key, out Material cached) && cached != null)
                return cached;

            Shader sh = Shader.Find("MotorBrawl/URP/WorldToonCel")
                ?? Shader.Find("Universal Render Pipeline/Lit");
            Material mat = new Material(sh);
            mat.name = "MB_CursedWorld_" + key;
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap"))
                {
                    mat.SetTexture("_BaseMap", tex);
                    mat.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));
                }
                if (mat.HasProperty("_MainTex"))
                {
                    mat.SetTexture("_MainTex", tex);
                    mat.SetTextureScale("_MainTex", new Vector2(tiling, tiling));
                }
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_SaturationBoost")) mat.SetFloat("_SaturationBoost", 1.30f);
            MatCache[key] = mat;
            return mat;
        }

        public static Material GetUnlitGlowMaterial(string key, Color glowColor)
        {
            if (MatCache.TryGetValue(key, out Material cached) && cached != null)
                return cached;

            Shader sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            Material mat = new Material(sh);
            mat.name = "MB_CursedGlow_" + key;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", glowColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", glowColor);
            MatCache[key] = mat;
            return mat;
        }

        // --- Pixelated 1998 PS1 Procedural Textures (FilterMode.Point) ---

        public static Texture2D GetBloodshotEyeTexture(string variant, Color irisColor)
        {
            string key = "Eye_" + variant;
            if (TexCache.TryGetValue(key, out Texture2D cached) && cached != null)
                return cached;

            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "MB_CursedTex_" + key;
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color sclera = new Color(0.96f, 0.94f, 0.88f, 1f);
            Color veinRed = new Color(0.84f, 0.08f, 0.12f, 1f);
            Color pupil = new Color(0.03f, 0.01f, 0.05f, 1f);

            // Place the staring iris dead-center on UV (0.5, 0.5) so a sphere rotated toward camera stares straight!
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    // On Unity Sphere UVs, front (+Z) sits around u=0.5, v=0.5 with 2:1 longitude/latitude ratio
                    float dx = (nx) * 2.0f;
                    float dy = ny;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);

                    Color c = sclera * (0.93f + Hash(x, y, 7) * 0.10f);

                    // Jagged unsettling red bloodshot veins radiating outward from sclera edge toward iris
                    float veinWave = Mathf.Sin(ang * 9f + Mathf.Sin(r * 14f) * 1.4f);
                    float veinWave2 = Mathf.Sin(ang * 15f - r * 11f);
                    if (r > 0.30f && r < 0.92f && (Mathf.Abs(veinWave) > 0.91f || (r > 0.52f && Mathf.Abs(veinWave2) > 0.92f)))
                        c = Color.Lerp(c, veinRed, 0.82f);
                    // Pinkish irritated eyelid rim at outer edge
                    if (r > 0.72f)
                        c = Color.Lerp(c, new Color(0.92f, 0.42f, 0.46f, 1f), Mathf.Clamp01((r - 0.72f) * 2.2f));

                    // Dark iris ring + vibrant radial iris fibers + pinpoint staring pupil + eerie specular dot
                    if (r < 0.32f)
                    {
                        float fiber = 0.80f + 0.25f * Mathf.Sin(ang * 20f);
                        c = irisColor * fiber;
                        if (r > 0.27f) c = Color.Lerp(c, pupil, 0.78f);
                    }
                    if (r < 0.145f)
                        c = pupil;
                    // Stark creepy highlight glint
                    float gx = dx - 0.08f;
                    float gy = dy - 0.08f;
                    if (gx * gx + gy * gy < 0.0045f)
                        c = Color.white;

                    pixels[y * size + x] = Quantize15Bit(c, x, y, 16f);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            TexCache[key] = tex;
            return tex;
        }

        public static Texture2D GetPixelDitherTexture(string key, Color primary, Color secondary, float noiseAmt = 0.16f, int seed = 1)
        {
            if (TexCache.TryGetValue(key, out Texture2D cached) && cached != null)
                return cached;

            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "MB_CursedTex_" + key;
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Repeat;

            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float h = Hash(x / 2, y / 2, seed);
                    float fine = Hash(x, y, seed + 13) - 0.5f;
                    Color baseC = Color.Lerp(primary, secondary, h * 0.55f + (float)y / size * 0.25f);
                    baseC = new Color(
                        Mathf.Clamp01(baseC.r + fine * noiseAmt),
                        Mathf.Clamp01(baseC.g + fine * noiseAmt),
                        Mathf.Clamp01(baseC.b + fine * noiseAmt), 1f);
                    pixels[y * size + x] = Quantize15Bit(baseC, x, y, 16f);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            TexCache[key] = tex;
            return tex;
        }

        public static Texture2D GetChevronSignTexture()
        {
            const string key = "ChevronSign";
            if (TexCache.TryGetValue(key, out Texture2D cached) && cached != null)
                return cached;

            const int w = 64, h = 32;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.name = "MB_CursedTex_ChevronSign";
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color yellow = new Color(1.00f, 0.84f, 0.08f, 1f);
            Color black = new Color(0.06f, 0.04f, 0.10f, 1f);
            Color32[] pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = Mathf.Abs((y + 0.5f) / h * 2f - 1f);
                for (int x = 0; x < w; x++)
                {
                    bool border = x < 2 || x >= w - 2 || y < 2 || y >= h - 2;
                    float chevron = Mathf.Repeat(((float)x / 16f) - ny * 0.65f, 1f);
                    Color c = (border || chevron < 0.48f) ? black : yellow;
                    float grime = (Hash(x, y, 91) - 0.5f) * 0.12f;
                    c = new Color(Mathf.Clamp01(c.r + grime), Mathf.Clamp01(c.g + grime), Mathf.Clamp01(c.b + grime), 1f);
                    pixels[y * w + x] = Quantize15Bit(c, x, y, 14f);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            TexCache[key] = tex;
            return tex;
        }

        public static Texture2D GetCheckeredRetroTrackTexture()
        {
            const string key = "CheckeredRetroTrack";
            if (TexCache.TryGetValue(key, out Texture2D cached) && cached != null)
                return cached;

            const int size = 128;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "MB_CursedTex_CheckeredTrack";
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Repeat;

            Color mint = new Color(0.28f, 0.54f, 0.45f, 1f);
            Color cream = new Color(0.76f, 0.72f, 0.58f, 1f);
            Color grout = new Color(0.14f, 0.12f, 0.18f, 1f);
            Color32[] pixels = new Color32[size * size];

            const int tilePx = 32;
            for (int y = 0; y < size; y++)
            {
                int ty = y / tilePx;
                int ly = y % tilePx;
                for (int x = 0; x < size; x++)
                {
                    int tx = x / tilePx;
                    int lx = x % tilePx;
                    bool isCream = ((tx + ty) & 1) == 0;
                    Color c = isCream ? cream : mint;

                    // Chunky pixelated tile grout lines + dark cracks
                    bool isGrout = lx <= 1 || ly <= 1 || lx >= tilePx - 1 || ly >= tilePx - 1;
                    float tileHash = Hash(tx, ty, 33);
                    bool crack = tileHash > 0.55f && Mathf.Abs((lx - ly * 0.8f) - 4f) < 1.2f && lx > 4 && lx < tilePx - 4;
                    if (isGrout) c = Color.Lerp(c, grout, 0.70f);
                    else if (crack) c = Color.Lerp(c, grout, 0.65f);

                    float wear = (Hash(x / 2, y / 2, 77) - 0.5f) * 0.16f;
                    c = new Color(Mathf.Clamp01(c.r + wear), Mathf.Clamp01(c.g + wear), Mathf.Clamp01(c.b + wear), 1f);
                    pixels[y * size + x] = Quantize15Bit(c, x, y, 16f);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            TexCache[key] = tex;
            return tex;
        }

        public static Texture2D GetPurpleAbyssWaterTexture()
        {
            const string key = "PurpleAbyssWater";
            if (TexCache.TryGetValue(key, out Texture2D cached) && cached != null)
                return cached;

            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "MB_CursedTex_PurpleWater";
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Repeat;

            Color deep = new Color(0.24f, 0.04f, 0.42f, 1f);
            Color mid = new Color(0.42f, 0.08f, 0.58f, 1f);
            Color ripple = new Color(0.84f, 0.24f, 0.78f, 1f);
            Color32[] pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float w1 = Mathf.Sin(x * 0.35f + Mathf.Sin(y * 0.25f) * 2f);
                    float w2 = Mathf.Sin(y * 0.55f - x * 0.20f);
                    Color c = Color.Lerp(deep, mid, 0.5f + 0.5f * w1);
                    if (w1 * w2 > 0.68f) c = Color.Lerp(c, ripple, 0.65f);
                    pixels[y * size + x] = Quantize15Bit(c, x, y, 14f);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            TexCache[key] = tex;
            return tex;
        }

        public static Texture2D GetCursedMysteryVanTexture()
        {
            const string key = "CursedMysteryVan";
            if (TexCache.TryGetValue(key, out Texture2D cached) && cached != null)
                return cached;

            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "MB_CursedTex_MysteryVan";
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Repeat;

            Color purple = new Color(0.46f, 0.14f, 0.74f, 1f);
            Color slime = new Color(0.44f, 0.94f, 0.16f, 1f);
            Color stripe = new Color(0.98f, 0.26f, 0.74f, 1f);
            Color32[] pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Color c = purple;
                    if (y >= 16 && y <= 24)
                    {
                        float wave = Mathf.Sin(x * 0.45f) * 3.5f;
                        if (Mathf.Abs(y - 20f - wave) < 3.4f) c = slime;
                    }
                    else if (y >= 26 && y <= 29)
                    {
                        c = stripe;
                    }
                    float n = (Hash(x / 2, y / 2, 41) - 0.5f) * 0.12f;
                    c = new Color(Mathf.Clamp01(c.r + n), Mathf.Clamp01(c.g + n), Mathf.Clamp01(c.b + n), 1f);
                    pixels[y * size + x] = Quantize15Bit(c, x, y, 14f);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            TexCache[key] = tex;
            return tex;
        }

        public static Texture2D GetCursedToyBlockTexture()
        {
            const string key = "CursedToyBlock";
            if (TexCache.TryGetValue(key, out Texture2D cached) && cached != null)
                return cached;

            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "MB_CursedTex_ToyBlock";
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;

            Color frame = new Color(0.96f, 0.18f, 0.48f, 1f);
            Color face = new Color(1.00f, 0.90f, 0.24f, 1f);
            Color ink = new Color(0.06f, 0.02f, 0.10f, 1f);
            Color32[] pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;
                    float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                    Color c = edge < 0.07f ? ink : (edge < 0.15f ? frame : (edge < 0.18f ? ink : face));

                    // Unsettling wide staring cartoon smiley face printed on the toy block!
                    float le = Vector2.Distance(new Vector2(u, v), new Vector2(0.36f, 0.62f));
                    float re = Vector2.Distance(new Vector2(u, v), new Vector2(0.64f, 0.62f));
                    if (le < 0.10f || re < 0.10f) c = Color.white;
                    if (le < 0.045f || re < 0.045f) c = ink;
                    // Wide unsettling grin arc
                    float mdx = u - 0.50f;
                    float mdy = v - 0.42f;
                    float mr = Mathf.Sqrt(mdx * mdx + mdy * mdy);
                    if (mdy < 0.0f && mr > 0.14f && mr < 0.22f)
                        c = ((int)(u * 28f) % 2 == 0) ? Color.white : ink;

                    pixels[y * size + x] = Quantize15Bit(c, x, y, 14f);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            TexCache[key] = tex;
            return tex;
        }

        /// <summary>
        /// F-102: Pixelated Bayer-dithered 1998 cursed-house facade textures (4 surreal haunted-toybox variants
        /// with crooked plank lines, dark ink cracks, and glowing mismatched haunted window panes).
        /// </summary>
        public static Texture2D GetCursedHouseWallTexture(int variant)
        {
            int vIdx = Mathf.Abs(variant) % 4;
            string key = "CursedHouseWall_" + vIdx;
            if (TexCache.TryGetValue(key, out Texture2D cached) && cached != null)
                return cached;

            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "MB_CursedTex_" + key;
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Repeat;

            Color[] wallA =
            {
                new Color(0.95f, 0.34f, 0.66f, 1f), // Sickly bubblegum pink
                new Color(0.46f, 0.90f, 0.22f, 1f), // Toxic acid lime
                new Color(0.58f, 0.28f, 0.92f, 1f), // Haunted electric lavender
                new Color(0.98f, 0.50f, 0.16f, 1f), // Fever-dream tangerine
            };
            Color[] wallB =
            {
                new Color(0.76f, 0.18f, 0.50f, 1f),
                new Color(0.28f, 0.66f, 0.14f, 1f),
                new Color(0.38f, 0.14f, 0.68f, 1f),
                new Color(0.76f, 0.30f, 0.10f, 1f),
            };
            Color ink = new Color(0.08f, 0.03f, 0.14f, 1f);
            Color glowWin = (vIdx % 2 == 0)
                ? new Color(1.00f, 0.92f, 0.18f, 1f)
                : new Color(0.14f, 0.96f, 0.88f, 1f);

            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Crooked plank stripes + grimy 90s pixel blocks
                    int plankBand = (y + (int)(Mathf.Sin(x * 0.18f + vIdx) * 2.0f)) / 8;
                    Color c = ((plankBand & 1) == 0) ? wallA[vIdx] : wallB[vIdx];
                    if ((y % 8) == 0) c = Color.Lerp(c, ink, 0.52f);

                    // Occasional crooked glowing haunted attic/side window pane painted right onto the wall
                    bool winL = x >= 10 && x <= 24 && y >= 24 && y <= 44;
                    bool winR = x >= 40 && x <= 54 && y >= 22 && y <= 42;
                    if (winL || winR)
                    {
                        bool frame = (winL && (x <= 11 || x >= 23 || y <= 25 || y >= 43 || x == 17 || y == 34))
                                  || (winR && (x <= 41 || x >= 53 || y <= 23 || y >= 41 || x == 47 || y == 32));
                        c = frame ? ink : glowWin;
                    }

                    float grime = (Hash(x / 2, y / 2, 101 + vIdx * 17) - 0.5f) * 0.16f;
                    c = new Color(Mathf.Clamp01(c.r + grime), Mathf.Clamp01(c.g + grime), Mathf.Clamp01(c.b + grime), 1f);
                    pixels[y * size + x] = Quantize15Bit(c, x, y, 14f);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            TexCache[key] = tex;
            return tex;
        }

        /// <summary>
        /// F-102: Pixelated checkered/striped haunted-carnival roof shingle textures clearly readable from above!
        /// </summary>
        public static Texture2D GetCursedRoofTexture(int variant)
        {
            int vIdx = Mathf.Abs(variant) % 4;
            string key = "CursedRoof_" + vIdx;
            if (TexCache.TryGetValue(key, out Texture2D cached) && cached != null)
                return cached;

            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "MB_CursedTex_" + key;
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Repeat;

            Color[] colA =
            {
                new Color(0.24f, 0.08f, 0.44f, 1f), // Deep haunted indigo
                new Color(0.92f, 0.14f, 0.42f, 1f), // Hot carnival magenta
                new Color(0.10f, 0.52f, 0.44f, 1f), // Creepy jade teal
                new Color(0.42f, 0.10f, 0.58f, 1f), // Witch violet
            };
            Color[] colB =
            {
                new Color(0.98f, 0.84f, 0.12f, 1f), // Acid yellow checker
                new Color(0.16f, 0.06f, 0.28f, 1f), // Ink purple stripe
                new Color(0.96f, 0.42f, 0.14f, 1f), // Tangerine checker
                new Color(0.32f, 0.94f, 0.28f, 1f), // Slime green stripe
            };
            Color ink = new Color(0.06f, 0.02f, 0.10f, 1f);

            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool alt = (vIdx % 2 == 0)
                        ? (((x / 16) + (y / 16)) & 1) == 0
                        : ((x / 12) & 1) == 0;
                    Color c = alt ? colA[vIdx] : colB[vIdx];
                    if ((x % 16) == 0 || (y % 16) == 0)
                        c = Color.Lerp(c, ink, 0.48f);
                    float n = (Hash(x / 2, y / 2, 211 + vIdx * 13) - 0.5f) * 0.14f;
                    c = new Color(Mathf.Clamp01(c.r + n), Mathf.Clamp01(c.g + n), Mathf.Clamp01(c.b + n), 1f);
                    pixels[y * size + x] = Quantize15Bit(c, x, y, 14f);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            TexCache[key] = tex;
            return tex;
        }
    }
}
