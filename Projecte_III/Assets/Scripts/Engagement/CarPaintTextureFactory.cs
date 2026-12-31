using System.Collections.Generic;
using MotorBrawl.Core;
using MotorBrawl.Online;
using UnityEngine;

namespace MotorBrawl.Engagement
{
    /// <summary>
    /// F-238: Zero-leak Rocket League Car Paint Finish & Wrap factory.
    /// Reuses MotorBrawl's authentic Cars_*.png UV palette atlas (preserving dark tinted windows,
    /// headlights, taillights, grilles & license plate 100% crisply!) while activating object-space
    /// 3D finishes inside MotorBrawl/URP/CarToonOutline (_PaintFinishId = 1..9) with ZERO Texture2D
    /// allocations and statically cached materials (HideFlags.DontUnloadUnusedAsset).
    /// </summary>
    public static class CarPaintTextureFactory
    {
        private static readonly Dictionary<ulong, Material> MaterialCache = new Dictionary<ulong, Material>();

        public static Material GetCarBodyMaterial(PaintFinishId finish, Color baseColor, Material sourceCarMaterial = null, int colorIndex = -1)
        {
            Material resolvedSource = sourceCarMaterial;
            if (resolvedSource == null && colorIndex >= 0)
                resolvedSource = OnlineCarColorUtility.GetDisplayMaterial(colorIndex);

            Color32 c = (Color32)baseColor;
            int matKey = resolvedSource != null ? resolvedSource.GetInstanceID() : colorIndex;
            ulong key = ((ulong)c.r) | ((ulong)c.g << 8) | ((ulong)c.b << 16)
                | ((ulong)(byte)finish << 24)
                | ((ulong)(uint)(matKey & 0xFFFFFF) << 32);

            if (MaterialCache.TryGetValue(key, out Material cached) && cached != null)
                return cached;

            // Standard finish: reuse the authentic car toon material cleanly!
            if (finish == PaintFinishId.Standard && resolvedSource != null)
            {
                MaterialCache[key] = resolvedSource;
                return resolvedSource;
            }

            Shader shader = Shader.Find("MotorBrawl/URP/CarToonOutline")
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard");

            Material mat = new Material(shader);
            mat.name = resolvedSource != null
                ? resolvedSource.name
                : $"MB_GaragePaint_{finish}_{c.r:X2}{c.g:X2}{c.b:X2}";
            mat.hideFlags = HideFlags.DontUnloadUnusedAsset;

            // Copy the exact authentic car palette atlas texture & base color from the source material!
            Texture srcTex = null;
            if (resolvedSource != null)
            {
                if (resolvedSource.HasProperty("_BaseMap")) srcTex = resolvedSource.GetTexture("_BaseMap");
                else if (resolvedSource.HasProperty("_MainTex")) srcTex = resolvedSource.GetTexture("_MainTex");
            }
            if (srcTex != null && mat.HasProperty("_BaseMap"))
                mat.SetTexture("_BaseMap", srcTex);

            Color matBaseColor = srcTex != null ? Color.white : baseColor;
            mat.color = matBaseColor;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", matBaseColor);
            if (mat.HasProperty("_PaintFinishId")) mat.SetFloat("_PaintFinishId", (float)(int)finish);

            // Crisp arcade cel-shading tuned for Garage finishes (low PSX vertex crush so stripes stay razor sharp!)
            if (mat.HasProperty("_SunTint")) mat.SetColor("_SunTint", new Color(1.10f, 1.00f, 0.86f, 1f));
            if (mat.HasProperty("_ShadeColor")) mat.SetColor("_ShadeColor", new Color(0.50f, 0.48f, 0.74f, 1f));
            if (mat.HasProperty("_HighlightColor")) mat.SetColor("_HighlightColor", new Color(1.18f, 1.12f, 0.96f, 1f));
            if (mat.HasProperty("_SaturationBoost")) mat.SetFloat("_SaturationBoost", 1.20f);
            if (mat.HasProperty("_OutlineColor")) mat.SetColor("_OutlineColor", new Color(0.06f, 0.05f, 0.09f, 1f));
            if (mat.HasProperty("_OutlinePixels")) mat.SetFloat("_OutlinePixels", 2.2f);
            if (mat.HasProperty("_OutlineWidth")) mat.SetFloat("_OutlineWidth", 0.018f);
            if (mat.HasProperty("_PsxCrushScale")) mat.SetFloat("_PsxCrushScale", 0.032f);
            if (mat.HasProperty("_PsxGrimeStrength")) mat.SetFloat("_PsxGrimeStrength", 0.05f);

            switch (finish)
            {
                case PaintFinishId.GoldPlated:
                    if (mat.HasProperty("_RimIntensity")) mat.SetFloat("_RimIntensity", 1.10f);
                    if (mat.HasProperty("_RimColor")) mat.SetColor("_RimColor", new Color(1.00f, 0.95f, 0.55f, 1f));
                    if (mat.HasProperty("_SpecSmoothness")) mat.SetFloat("_SpecSmoothness", 0.78f);
                    if (mat.HasProperty("_HighlightColor")) mat.SetColor("_HighlightColor", new Color(1.32f, 1.24f, 0.88f, 1f));
                    break;
                case PaintFinishId.CarbonFiber:
                    if (mat.HasProperty("_RimIntensity")) mat.SetFloat("_RimIntensity", 0.78f);
                    if (mat.HasProperty("_SpecSmoothness")) mat.SetFloat("_SpecSmoothness", 0.84f);
                    break;
                case PaintFinishId.CyberGrid:
                    if (mat.HasProperty("_RimIntensity")) mat.SetFloat("_RimIntensity", 1.22f);
                    if (mat.HasProperty("_RimColor")) mat.SetColor("_RimColor", new Color(0.18f, 0.96f, 1.00f, 1f));
                    if (mat.HasProperty("_OutlineColor")) mat.SetColor("_OutlineColor", new Color(0.05f, 0.24f, 0.38f, 1f));
                    break;
                case PaintFinishId.GalaxyNebula:
                    if (mat.HasProperty("_RimIntensity")) mat.SetFloat("_RimIntensity", 1.15f);
                    if (mat.HasProperty("_RimColor")) mat.SetColor("_RimColor", new Color(0.84f, 0.44f, 1.00f, 1f));
                    break;
                case PaintFinishId.HotFlames:
                    if (mat.HasProperty("_RimIntensity")) mat.SetFloat("_RimIntensity", 0.95f);
                    if (mat.HasProperty("_RimColor")) mat.SetColor("_RimColor", new Color(1.00f, 0.64f, 0.16f, 1f));
                    break;
                default:
                    if (mat.HasProperty("_RimIntensity")) mat.SetFloat("_RimIntensity", 0.58f);
                    if (mat.HasProperty("_SpecSmoothness")) mat.SetFloat("_SpecSmoothness", 0.90f);
                    break;
            }

            MaterialCache[key] = mat;
            return mat;
        }
    }
}
