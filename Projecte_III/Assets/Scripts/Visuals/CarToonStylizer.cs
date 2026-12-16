using System.Collections.Generic;
using UnityEngine;

namespace MotorBrawl.Visuals
{
    /// <summary>
    /// Applies the MotorBrawl/URP/CarToonOutline shader cleanly to player vehicles
    /// while preserving original material names (required by UseGradientMaterials / PlayersHUD)
    /// and textures, and supporting instant toggle between Toon+Outline and original URP Lit.
    /// </summary>
    public class CarToonStylizer : MonoBehaviour
    {
        private static readonly Dictionary<Material, Material> ToonCache = new Dictionary<Material, Material>();
        private static readonly Dictionary<Material, Material> OriginalByToon = new Dictionary<Material, Material>();
        private static Shader _cachedToonShader;

        private VehicleTriggerAndCollisionEvents _vehicleEvents;
        private Material _lastKnownMaterial;
        private bool _hasLastWantToon;
        private bool _lastWantToon;

        private void Awake()
        {
            _vehicleEvents = GetComponent<VehicleTriggerAndCollisionEvents>();
        }

        private void LateUpdate()
        {
            if (_vehicleEvents == null) return;
            Material currentDefault = _vehicleEvents.DefaultMaterial;
            if (currentDefault == null) return;

            bool wantToon = VisualPolishManager.EnhancedVisualsEnabled;
            if (_hasLastWantToon && currentDefault == _lastKnownMaterial && wantToon == _lastWantToon)
                return;

            _hasLastWantToon = true;
            _lastWantToon = wantToon;

            if (wantToon)
            {
                if (currentDefault.shader == null || currentDefault.shader.name != "MotorBrawl/URP/CarToonOutline")
                {
                    Material toonMat = GetOrCreateToonMaterial(currentDefault);
                    if (toonMat != null)
                    {
                        _vehicleEvents.DefaultMaterial = toonMat;
                        _lastKnownMaterial = toonMat;
                        return;
                    }
                }
                _lastKnownMaterial = currentDefault;
            }
            else if (OriginalByToon.TryGetValue(currentDefault, out Material original) && original != null)
            {
                _vehicleEvents.DefaultMaterial = original;
                _lastKnownMaterial = original;
            }
            else
            {
                _lastKnownMaterial = currentDefault;
            }
        }

        public static Material GetOrCreateToonMaterial(Material source, float outlinePixels = 3.4f, float innerInk = 0.22f)
        {
            if (source == null) return null;
            if (source.shader != null && source.shader.name == "MotorBrawl/URP/CarToonOutline")
                return source;

            if (ToonCache.TryGetValue(source, out Material cached) && cached != null)
                return cached;

            if (_cachedToonShader == null)
                _cachedToonShader = Shader.Find("MotorBrawl/URP/CarToonOutline");
            if (_cachedToonShader == null) return source;

            Material toonMat = new Material(_cachedToonShader);
            // Preserve exact original material name so UseGradientMaterials.GetColor(mat.name) continues working!
            toonMat.name = source.name;
            toonMat.hideFlags = HideFlags.DontUnloadUnusedAsset;

            Texture existingTex = null;
            if (source.HasProperty("_BaseMap"))
            {
                existingTex = source.GetTexture("_BaseMap");
                if (existingTex != null)
                {
                    toonMat.SetTexture("_BaseMap", existingTex);
                    toonMat.SetTextureScale("_BaseMap", source.GetTextureScale("_BaseMap"));
                    toonMat.SetTextureOffset("_BaseMap", source.GetTextureOffset("_BaseMap"));
                }
            }
            else if (source.HasProperty("_MainTex"))
            {
                existingTex = source.GetTexture("_MainTex");
                if (existingTex != null)
                {
                    toonMat.SetTexture("_BaseMap", existingTex);
                    toonMat.SetTextureScale("_BaseMap", source.GetTextureScale("_MainTex"));
                    toonMat.SetTextureOffset("_BaseMap", source.GetTextureOffset("_MainTex"));
                }
            }

            // F-104: Bind crusty 64x64 point-filtered ugly PSX painted metal texture onto solid Cars_* materials!
            if (existingTex == null)
            {
                toonMat.SetTexture("_BaseMap", PsxUglyAssetStyler.GetCrustyPsxCarTexture());
                toonMat.SetTextureScale("_BaseMap", new Vector2(2.2f, 2.2f));
            }

            Color baseCol = Color.white;
            if (source.HasProperty("_BaseColor")) baseCol = source.GetColor("_BaseColor");
            else if (source.HasProperty("_Color")) baseCol = source.GetColor("_Color");
            toonMat.SetColor("_BaseColor", baseCol);

            // F-104 / F-108: Golden-hour sunset key + dusk-violet shadow shading matching RetroCursedSky
            toonMat.SetColor("_SunTint", new Color(1.10f, 0.96f, 0.78f, 1f));
            toonMat.SetColor("_ShadeColor", new Color(0.44f, 0.36f, 0.66f, 1f));
            toonMat.SetColor("_HighlightColor", new Color(1.16f, 1.04f, 0.86f, 1f));
            toonMat.SetFloat("_ShadowThreshold", 0.50f);
            toonMat.SetFloat("_ShadowFeather", 0.045f);
            toonMat.SetFloat("_SaturationBoost", 1.15f);
            toonMat.SetColor("_RimColor", new Color(1.00f, 0.78f, 0.44f, 1f));
            toonMat.SetFloat("_RimIntensity", 0.34f);
            toonMat.SetFloat("_InnerInkStrength", innerInk);
            toonMat.SetColor("_OutlineColor", new Color(0.06f, 0.05f, 0.09f, 1f));
            toonMat.SetFloat("_OutlineWidth", 0.020f);
            toonMat.SetFloat("_OutlinePixels", Mathf.Min(outlinePixels, 2.4f));
            if (toonMat.HasProperty("_PsxCrushScale")) toonMat.SetFloat("_PsxCrushScale", 0.135f);
            if (toonMat.HasProperty("_PsxGrimeStrength")) toonMat.SetFloat("_PsxGrimeStrength", 0.36f);

            ToonCache[source] = toonMat;
            OriginalByToon[toonMat] = source;
            return toonMat;
        }

        public static bool TryGetOriginalMaterial(Material toonMat, out Material original)
        {
            if (toonMat == null)
            {
                original = null;
                return false;
            }
            return OriginalByToon.TryGetValue(toonMat, out original);
        }
    }
}
