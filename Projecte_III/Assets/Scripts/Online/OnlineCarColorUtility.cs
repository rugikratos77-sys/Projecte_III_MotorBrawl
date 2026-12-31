using System;
using MotorBrawl.Visuals;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MotorBrawl.Online
{
    /// <summary>
    /// Unified car paint material catalog used across Online Lobby, Online Room UI,
    /// Arena scene transitions, and 30 Hz OnlineWorldSnapshots so Host and Clients
    /// always agree on exact ColorIndex -> Material -> Swatch mappings.
    /// </summary>
    public static class OnlineCarColorUtility
    {
        private static Material[] _flatMaterials;
        private static Material[] _gradientMaterials;
        private static UseGradientMaterials _cachedGradientComp;
        private static int _cachedGradientSceneHandle = int.MinValue;
        private static bool _lastKnownGradientChoice;

        private static readonly string[] FallbackNames =
        {
            "Cars_Blue",
            "Cars_BlueDark",
            "Cars_Brown",
            "Cars_Gray",
            "Cars_Green",
            "Cars_Orange",
            "Cars_Pink",
            "Cars_Red",
            "Cars_Turquoise",
            "Cars_Violet",
            "Cars_White",
            "Cars_Yellow"
        };

        private static void EnsureLoaded()
        {
            if (_flatMaterials == null || _flatMaterials.Length == 0)
            {
                Material[] loadedFlat = Resources.LoadAll<Material>("Materials/CarMaterials/Flat");
                if (loadedFlat != null && loadedFlat.Length > 0)
                {
                    Array.Sort(loadedFlat, (a, b) => string.CompareOrdinal(a.name, b.name));
                    _flatMaterials = loadedFlat;
                }
            }

            if (_gradientMaterials == null || _gradientMaterials.Length == 0)
            {
                Material[] loadedGrad = Resources.LoadAll<Material>("Materials/CarMaterials/Gradient");
                if (loadedGrad != null && loadedGrad.Length > 0)
                {
                    Array.Sort(loadedGrad, (a, b) => string.CompareOrdinal(a.name, b.name));
                    _gradientMaterials = loadedGrad;
                }
            }
        }

        private static bool ShouldUseGradientPalette()
        {
            if (_cachedGradientComp != null)
            {
                _lastKnownGradientChoice = _cachedGradientComp.gradient;
                return _lastKnownGradientChoice;
            }

            // F-146: Look up UseGradientMaterials at most once per scene load instead of every frame in Arenas
            // (UseGradientMaterials only exists in Current Building Scene, never in ProceduralMapSceneTest!).
            int sceneHandle = SceneManager.GetActiveScene().handle;
            if (_cachedGradientSceneHandle != sceneHandle)
            {
                _cachedGradientSceneHandle = sceneHandle;
                _cachedGradientComp = UnityEngine.Object.FindObjectOfType<UseGradientMaterials>();
                if (_cachedGradientComp != null)
                    _lastKnownGradientChoice = _cachedGradientComp.gradient;
            }
            return _lastKnownGradientChoice;
        }

        private static Material[] GetActivePalette()
        {
            EnsureLoaded();
            if (ShouldUseGradientPalette() && _gradientMaterials != null && _gradientMaterials.Length > 0)
                return _gradientMaterials;
            if (_flatMaterials != null && _flatMaterials.Length > 0)
                return _flatMaterials;
            return _gradientMaterials;
        }

        public static int Count
        {
            get
            {
                Material[] palette = GetActivePalette();
                return (palette != null && palette.Length > 0) ? palette.Length : FallbackNames.Length;
            }
        }

        public static int WrapIndex(int colorIndex)
        {
            int count = Count;
            if (count <= 0) return 0;
            return ((colorIndex % count) + count) % count;
        }

        public static Material GetBaseMaterial(int colorIndex)
        {
            Material[] palette = GetActivePalette();
            if (palette == null || palette.Length == 0) return null;
            return palette[WrapIndex(colorIndex)];
        }

        public static Material GetDisplayMaterial(int colorIndex, bool applyToonIfEnabled = true)
        {
            Material baseMat = GetBaseMaterial(colorIndex);
            if (baseMat == null) return null;
            if (applyToonIfEnabled && VisualPolishManager.EnhancedVisualsEnabled)
            {
                Material toon = CarToonStylizer.GetOrCreateToonMaterial(baseMat);
                if (toon != null) return toon;
            }
            return baseMat;
        }

        public static string GetMaterialName(int colorIndex)
        {
            Material mat = GetBaseMaterial(colorIndex);
            if (mat != null && !string.IsNullOrEmpty(mat.name))
                return mat.name;
            int idx = WrapIndex(colorIndex);
            return idx < FallbackNames.Length ? FallbackNames[idx] : $"Color {idx + 1}";
        }

        public static string GetDisplayName(int colorIndex)
        {
            string raw = GetMaterialName(colorIndex).Replace(" (Instance)", "");
            if (raw.StartsWith("Cars_", StringComparison.OrdinalIgnoreCase))
                raw = raw.Substring(5);

            switch (raw)
            {
                case "BlueDark": return "Dark Blue";
                default: return raw;
            }
        }

        public static Color GetSwatchColor(int colorIndex)
        {
            string raw = GetMaterialName(colorIndex).Replace(" (Instance)", "");
            switch (raw)
            {
                case "Cars_Blue":      return new Color(0.16f, 0.56f, 1.00f, 1f);
                case "Cars_BlueDark":  return new Color(0.11f, 0.25f, 0.72f, 1f);
                case "Cars_Brown":     return new Color(0.56f, 0.34f, 0.18f, 1f);
                case "Cars_Gray":      return new Color(0.55f, 0.58f, 0.64f, 1f);
                case "Cars_Green":     return new Color(0.16f, 0.78f, 0.34f, 1f);
                case "Cars_Orange":    return new Color(1.00f, 0.52f, 0.10f, 1f);
                case "Cars_Pink":      return new Color(0.98f, 0.34f, 0.68f, 1f);
                case "Cars_Red":       return new Color(0.94f, 0.20f, 0.22f, 1f);
                case "Cars_Turquoise": return new Color(0.10f, 0.80f, 0.78f, 1f);
                case "Cars_Violet":    return new Color(0.60f, 0.28f, 0.92f, 1f);
                case "Cars_White":     return new Color(0.92f, 0.94f, 0.98f, 1f);
                case "Cars_Yellow":    return new Color(1.00f, 0.84f, 0.12f, 1f);
            }

            Material mat = GetBaseMaterial(colorIndex);
            if (mat != null)
            {
                if (mat.HasProperty("_BaseColor")) return mat.GetColor("_BaseColor");
                if (mat.HasProperty("_Color")) return mat.GetColor("_Color");
            }
            return Color.white;
        }

        public static int ResolveColorIndex(Material mat)
        {
            if (mat == null) return 0;
            return ResolveColorIndex(mat.name);
        }

        public static int ResolveColorIndex(string materialName)
        {
            if (string.IsNullOrEmpty(materialName)) return 0;
            string clean = materialName.Replace(" (Instance)", "").Trim();

            Material[] palette = GetActivePalette();
            if (palette != null && palette.Length > 0)
            {
                for (int i = 0; i < palette.Length; i++)
                {
                    if (palette[i] != null && string.Equals(palette[i].name, clean, StringComparison.OrdinalIgnoreCase))
                        return i;
                }
            }

            for (int i = 0; i < FallbackNames.Length; i++)
            {
                if (string.Equals(FallbackNames[i], clean, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
            return 0;
        }

        public static int ResolveCarColorIndex(Transform carTransform)
        {
            if (carTransform == null) return 0;

            string matName = null;
            VehicleTriggerAndCollisionEvents ev = carTransform.GetComponent<VehicleTriggerAndCollisionEvents>();
            if (ev != null && ev.DefaultMaterial != null)
            {
                matName = ev.DefaultMaterial.name;
            }
            else if (carTransform.childCount > 0 && carTransform.GetChild(0).childCount > 0)
            {
                MeshRenderer mr = carTransform.GetChild(0).GetChild(0).GetComponent<MeshRenderer>();
                if (mr != null && mr.sharedMaterial != null)
                    matName = mr.sharedMaterial.name;
            }

            return ResolveColorIndex(matName);
        }

        public static bool ApplyColorToCar(
            Transform carTransform,
            int colorIndex,
            bool applyToonIfEnabled = true,
            bool blinkGhost = false,
            Material ghostMaterial = null)
        {
            if (carTransform == null) return false;
            Material chosen = GetDisplayMaterial(colorIndex, applyToonIfEnabled);
            if (chosen == null) return false;

            // F-240: Preserve active Rocket League Paint Finish when Online color sync updates a car!
            var progVis = carTransform.GetComponent<MotorBrawl.Engagement.CarProgressionVisuals>();
            Material effective = chosen;
            if (progVis != null && progVis.CurrentPaintFinish != MotorBrawl.Core.PaintFinishId.Standard)
            {
                Color swatch = GetSwatchColor(colorIndex);
                effective = MotorBrawl.Engagement.CarPaintTextureFactory.GetCarBodyMaterial(
                    progVis.CurrentPaintFinish, swatch, chosen, colorIndex) ?? chosen;
            }

            VehicleTriggerAndCollisionEvents ev = carTransform.GetComponent<VehicleTriggerAndCollisionEvents>();
            if (ev != null)
                ev.DefaultMaterial = effective;

            if (carTransform.childCount > 0 && carTransform.GetChild(0).childCount > 0)
            {
                MeshRenderer mr = carTransform.GetChild(0).GetChild(0).GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    mr.sharedMaterial = (blinkGhost && ghostMaterial != null) ? ghostMaterial : effective;
                }
            }

            return true;
        }
    }
}
