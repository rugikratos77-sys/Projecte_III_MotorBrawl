using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MotorBrawl.Visuals
{
    /// <summary>
    /// F-037: Shared zero-leak procedural particle textures & URP transparent materials so every runtime
    /// ParticleSystem renders soft glowing orbs or cartoon sparks instead of flat square debug quads!
    /// All textures and materials are cached with HideFlags.HideAndDontSave (0 leaked materials).
    /// </summary>
    public static class CartoonParticleMaterials
    {
        private static Texture2D _softOrbTex;
        private static Texture2D _sparkStarTex;
        private static readonly Dictionary<string, Material> MaterialCache = new Dictionary<string, Material>();

        public static Texture2D GetSoftOrbTexture()
        {
            if (_softOrbTex != null) return _softOrbTex;

            const int sz = 64;
            _softOrbTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            _softOrbTex.name = "MB_SoftOrbParticleTex";
            _softOrbTex.wrapMode = TextureWrapMode.Clamp;
            _softOrbTex.filterMode = FilterMode.Bilinear;
            _softOrbTex.hideFlags = HideFlags.HideAndDontSave;

            Color[] px = new Color[sz * sz];
            float half = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    // Bright crisp circular core with smooth glowing radial halo fading cleanly to 0 at edge
                    float core = Mathf.Clamp01(1f - Mathf.InverseLerp(0.0f, 0.52f, r));
                    float halo = Mathf.Pow(Mathf.Clamp01(1f - r), 2.1f);
                    float alpha = Mathf.Clamp01(core * 0.72f + halo * 0.65f);
                    if (r >= 0.98f) alpha = 0f;
                    px[y * sz + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            _softOrbTex.SetPixels(px);
            _softOrbTex.Apply(false, true);
            return _softOrbTex;
        }

        public static Texture2D GetSparkStarTexture()
        {
            if (_sparkStarTex != null) return _sparkStarTex;

            const int sz = 64;
            _sparkStarTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            _sparkStarTex.name = "MB_SparkStarParticleTex";
            _sparkStarTex.wrapMode = TextureWrapMode.Clamp;
            _sparkStarTex.filterMode = FilterMode.Bilinear;
            _sparkStarTex.hideFlags = HideFlags.HideAndDontSave;

            Color[] px = new Color[sz * sz];
            float half = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float core = Mathf.Pow(Mathf.Clamp01(1f - r / 0.58f), 1.4f);
                    float rayH = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(dy) / 0.22f), 2.0f) * Mathf.Clamp01(1f - Mathf.Abs(dx));
                    float rayV = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(dx) / 0.22f), 2.0f) * Mathf.Clamp01(1f - Mathf.Abs(dy));
                    float halo = Mathf.Pow(Mathf.Clamp01(1f - r), 2.4f) * 0.45f;
                    float alpha = Mathf.Clamp01(Mathf.Max(core, Mathf.Max(rayH, rayV) * 0.85f) + halo);
                    if (r >= 0.98f) alpha = 0f;
                    px[y * sz + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            _sparkStarTex.SetPixels(px);
            _sparkStarTex.Apply(false, true);
            return _sparkStarTex;
        }

        public static Material GetSoftOrbMaterial(string key, Color tint, bool additive = false)
        {
            return GetOrCreateParticleMaterial("Orb_" + key + (additive ? "_Add" : "_Alpha"), GetSoftOrbTexture(), tint, additive);
        }

        public static Material GetSparkBurstMaterial(string key, Color tint, bool additive = true)
        {
            return GetOrCreateParticleMaterial("Spark_" + key + (additive ? "_Add" : "_Alpha"), GetSparkStarTexture(), tint, additive);
        }

        private static Material GetOrCreateParticleMaterial(string cacheKey, Texture2D tex, Color tint, bool additive)
        {
            if (MaterialCache.TryGetValue(cacheKey, out Material cached) && cached != null)
                return cached;

            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                ?? Shader.Find("Sprites/Default")
                ?? Shader.Find("Universal Render Pipeline/Unlit");

            Material mat = new Material(shader);
            mat.name = "MB_Particle_" + cacheKey;
            mat.hideFlags = HideFlags.HideAndDontSave;

            mat.mainTexture = tex;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            mat.color = tint;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);

            // Configure URP Particles/Unlit transparent alpha/additive surface cleanly so borders are 100% invisible!
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", additive ? 2f : 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetInt("_DstBlend", (int)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            // Preserve destination RenderTexture alpha = 1 so additive/soft-orb overlays never punch transparent holes in UI RenderTextures!
            if (mat.HasProperty("_SrcBlendAlpha")) mat.SetInt("_SrcBlendAlpha", (int)BlendMode.Zero);
            if (mat.HasProperty("_DstBlendAlpha")) mat.SetInt("_DstBlendAlpha", (int)BlendMode.One);
            if (mat.HasProperty("_ZWrite")) mat.SetInt("_ZWrite", 0);
            if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (additive)
                mat.EnableKeyword("_BLENDMODE_ADD");
            else
                mat.DisableKeyword("_BLENDMODE_ADD");
            mat.renderQueue = (int)RenderQueue.Transparent + 100;

            MaterialCache[cacheKey] = mat;
            return mat;
        }
    }
}
