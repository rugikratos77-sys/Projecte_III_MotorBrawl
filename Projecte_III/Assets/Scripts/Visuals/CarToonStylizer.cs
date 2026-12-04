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

        private VehicleTriggerAndCollisionEvents _vehicleEvents;
        private Material _lastKnownMaterial;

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
            if (wantToon)
            {
                if (currentDefault.shader == null || currentDefault.shader.name != "MotorBrawl/URP/CarToonOutline")
                {
                    Material toonMat = GetOrCreateToonMaterial(currentDefault);
                    if (toonMat != null)
                    {
                        _vehicleEvents.DefaultMaterial = toonMat;
                        _lastKnownMaterial = toonMat;
                    }
                }
            }
            else if (OriginalByToon.TryGetValue(currentDefault, out Material original) && original != null)
            {
                _vehicleEvents.DefaultMaterial = original;
                _lastKnownMaterial = original;
            }
        }

        public static Material GetOrCreateToonMaterial(Material source)
        {
            if (source == null) return null;
            if (source.shader != null && source.shader.name == "MotorBrawl/URP/CarToonOutline")
                return source;

            if (ToonCache.TryGetValue(source, out Material cached) && cached != null)
                return cached;

            Shader toonShader = Shader.Find("MotorBrawl/URP/CarToonOutline");
            if (toonShader == null) return source;

            Material toonMat = new Material(toonShader);
            // Preserve exact original material name so UseGradientMaterials.GetColor(mat.name) continues working!
            toonMat.name = source.name;

            if (source.HasProperty("_BaseMap"))
            {
                Texture tex = source.GetTexture("_BaseMap");
                if (tex != null) toonMat.SetTexture("_BaseMap", tex);
            }
            else if (source.HasProperty("_MainTex"))
            {
                Texture tex = source.GetTexture("_MainTex");
                if (tex != null) toonMat.SetTexture("_BaseMap", tex);
            }

            Color baseCol = Color.white;
            if (source.HasProperty("_BaseColor")) baseCol = source.GetColor("_BaseColor");
            else if (source.HasProperty("_Color")) baseCol = source.GetColor("_Color");
            toonMat.SetColor("_BaseColor", baseCol);

            // Subtle warm rim + bold comic outline
            toonMat.SetColor("_RimColor", new Color(1f, 0.96f, 0.88f, 1f));
            toonMat.SetFloat("_RimIntensity", 0.55f);
            toonMat.SetColor("_OutlineColor", new Color(0.05f, 0.05f, 0.08f, 1f));
            toonMat.SetFloat("_OutlineWidth", 0.024f);

            ToonCache[source] = toonMat;
            OriginalByToon[toonMat] = source;
            return toonMat;
        }
    }
}
