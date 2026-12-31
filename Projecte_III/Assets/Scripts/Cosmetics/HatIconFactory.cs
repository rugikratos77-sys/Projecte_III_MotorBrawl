using System.Collections.Generic;
using MotorBrawl.Core;
using UnityEngine;

namespace MotorBrawl.Cosmetics
{
    /// <summary>
    /// F-085: Generates and caches crisp 128x128 cartoon-outlined UI Sprite icons for every unlockable
    /// hat in MotorBrawl (Traffic Cone, Top Hat, Viking Helmet, Propeller Cap, Royal Crown, Champion Halo,
    /// Golden Hat, Unusual Flame Hat, and No Hat). Displayed on Campaign Map level cards, Campaign Victory
    /// reward plaque, Lobby Unlock Banner, and Lobby Hats Gallery. 100% static cached -> zero asset leaks.
    /// </summary>
    public static class HatIconFactory
    {
        private static readonly Dictionary<HatId, Sprite> Cache = new Dictionary<HatId, Sprite>();

        public static Sprite GetIcon(HatId hatId)
        {
            if (Cache.TryGetValue(hatId, out Sprite existing) && existing != null)
                return existing;

            Sprite created = BuildHatIconSprite(hatId, 128);
            Cache[hatId] = created;
            return created;
        }

        private static Sprite BuildHatIconSprite(HatId hatId, int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = $"MB_HatIcon_{hatId}";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            Color[] canvas = new Color[size * size];
            for (int i = 0; i < canvas.Length; i++) canvas[i] = new Color(0f, 0f, 0f, 0f);

            Color ink = new Color(0.08f, 0.11f, 0.21f, 1f);
            Color white = new Color(0.99f, 0.98f, 0.94f, 1f);
            Color gold = new Color(1.00f, 0.82f, 0.16f, 1f);
            Color goldDeep = new Color(0.86f, 0.56f, 0.08f, 1f);
            Color goldHi = new Color(1.00f, 0.96f, 0.68f, 1f);
            Color crimson = new Color(0.92f, 0.18f, 0.24f, 1f);
            Color blue = new Color(0.18f, 0.60f, 0.98f, 1f);
            Color emerald = new Color(0.18f, 0.82f, 0.42f, 1f);

            switch (hatId)
            {
                case HatId.TrafficCone:
                    DrawTrafficCone(canvas, size, ink, white);
                    break;
                case HatId.TopHat:
                    DrawTopHat(canvas, size, ink, new Color(0.18f, 0.20f, 0.26f, 1f), new Color(0.32f, 0.35f, 0.44f, 1f), crimson, gold, false);
                    break;
                case HatId.VikingHelmet:
                    DrawVikingHelmet(canvas, size, ink, gold, white);
                    break;
                case HatId.PropellerCap:
                    DrawPropellerCap(canvas, size, ink, crimson, blue, gold, emerald);
                    break;
                case HatId.RoyalCrown:
                    DrawRoyalCrown(canvas, size, ink, gold, goldDeep, crimson, blue, emerald);
                    break;
                case HatId.ChampionHalo:
                    DrawChampionHalo(canvas, size, ink, gold, goldHi, white);
                    break;
                case HatId.GoldenHat:
                    DrawTopHat(canvas, size, ink, gold, goldHi, crimson, goldDeep, true);
                    break;
                case HatId.UnusualHat:
                    DrawUnusualFlameHat(canvas, size, ink, gold);
                    break;
                case HatId.HardHat:
                    DrawHardHat(canvas, size, ink, gold, goldHi, white);
                    break;
                case HatId.RacingHelmet:
                    DrawRacingHelmet(canvas, size, ink, crimson, white, blue);
                    break;
                case HatId.ScrapWelder:
                    DrawScrapWelder(canvas, size, ink, goldDeep, blue);
                    break;
                case HatId.Barretina:
                    DrawBarretina(canvas, size, ink, crimson);
                    break;
                default:
                    DrawNoHatIcon(canvas, size, ink);
                    break;
            }

            Color32[] pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = canvas[i];

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            Sprite sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            sp.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return sp;
        }

        private static void DrawTrafficCone(Color[] buf, int s, Color ink, Color white)
        {
            Color orange = new Color(0.98f, 0.44f, 0.10f, 1f);
            Color orangeHi = new Color(1.00f, 0.64f, 0.24f, 1f);
            Color rubber = new Color(0.22f, 0.24f, 0.30f, 1f);

            // Base rubber foot
            FillRoundedRectOutlined(buf, s, 0.50f, 0.17f, 0.36f, 0.08f, 0.03f, rubber, ink, 0.035f);
            // Tapered cone silhouette
            for (int y = 0; y < s; y++)
            {
                float v = (float)y / (s - 1);
                if (v < 0.20f || v > 0.89f) continue;
                float t = (v - 0.20f) / 0.69f;
                float hw = Mathf.Lerp(0.28f, 0.055f, t);
                for (int x = 0; x < s; x++)
                {
                    float u = (float)x / (s - 1);
                    float dx = Mathf.Abs(u - 0.50f);
                    if (dx > hw + 0.038f) continue;
                    bool border = dx > hw || v < 0.23f || v > 0.86f;
                    if (border)
                    {
                        SetPixel(buf, s, x, y, ink);
                    }
                    else
                    {
                        bool stripe = (v >= 0.36f && v <= 0.46f) || (v >= 0.58f && v <= 0.67f);
                        Color fill = stripe ? white : (u < 0.48f ? orangeHi : orange);
                        SetPixel(buf, s, x, y, fill);
                    }
                }
            }
        }

        private static void DrawTopHat(Color[] buf, int s, Color ink, Color bodyCol, Color hiCol, Color bandCol, Color buckleCol, bool goldenStar)
        {
            // Wide brim
            FillRoundedRectOutlined(buf, s, 0.50f, 0.24f, 0.40f, 0.075f, 0.04f, bodyCol, ink, 0.036f);
            // Slightly flared tall crown
            for (int y = 0; y < s; y++)
            {
                float v = (float)y / (s - 1);
                if (v < 0.27f || v > 0.86f) continue;
                float t = (v - 0.27f) / 0.59f;
                float hw = Mathf.Lerp(0.22f, 0.27f, t);
                for (int x = 0; x < s; x++)
                {
                    float u = (float)x / (s - 1);
                    float dx = Mathf.Abs(u - 0.50f);
                    if (dx > hw + 0.036f) continue;
                    if (dx > hw || v > 0.825f)
                    {
                        SetPixel(buf, s, x, y, ink);
                    }
                    else if (v < 0.41f)
                    {
                        SetPixel(buf, s, x, y, bandCol);
                    }
                    else
                    {
                        Color fill = (u > 0.34f && u < 0.46f) ? hiCol : bodyCol;
                        SetPixel(buf, s, x, y, fill);
                    }
                }
            }
            // Buckle or Golden Trophy Star!
            if (goldenStar)
            {
                FillCircleOutlined(buf, s, 0.50f, 0.62f, 0.105f, hiCol, ink, 0.032f);
                FillCircleOutlined(buf, s, 0.50f, 0.62f, 0.055f, bandCol, ink, 0.020f);
            }
            else
            {
                FillRoundedRectOutlined(buf, s, 0.50f, 0.34f, 0.085f, 0.065f, 0.02f, buckleCol, ink, 0.028f);
            }
        }

        private static void DrawVikingHelmet(Color[] buf, int s, Color ink, Color gold, Color ivory)
        {
            Color steel = new Color(0.56f, 0.64f, 0.74f, 1f);
            Color steelHi = new Color(0.80f, 0.87f, 0.95f, 1f);

            // Sweeping curved ivory horns on left & right
            for (int side = -1; side <= 1; side += 2)
            {
                for (int step = 0; step <= 26; step++)
                {
                    float t = step / 26f;
                    float cx = 0.50f + side * Mathf.Lerp(0.22f, 0.41f, Mathf.Sin(t * Mathf.PI * 0.65f));
                    float cy = Mathf.Lerp(0.45f, 0.83f, t * t * 0.65f + t * 0.35f);
                    float rad = Mathf.Lerp(0.085f, 0.020f, t);
                    FillCircleOutlined(buf, s, cx, cy, rad, ivory, ink, 0.030f);
                }
            }

            // Domed steel helmet
            for (int y = 0; y < s; y++)
            {
                float v = (float)y / (s - 1);
                if (v < 0.28f || v > 0.78f) continue;
                for (int x = 0; x < s; x++)
                {
                    float u = (float)x / (s - 1);
                    float dx = (u - 0.50f) / 0.28f;
                    float dy = (v - 0.32f) / 0.40f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d > 1.14f) continue;
                    if (d > 1.00f || v < 0.31f)
                        SetPixel(buf, s, x, y, ink);
                    else
                        SetPixel(buf, s, x, y, u < 0.48f ? steelHi : steel);
                }
            }

            // Golden brow rim + noseguard
            FillRoundedRectOutlined(buf, s, 0.50f, 0.32f, 0.30f, 0.055f, 0.025f, gold, ink, 0.030f);
            FillRoundedRectOutlined(buf, s, 0.50f, 0.23f, 0.045f, 0.085f, 0.02f, gold, ink, 0.028f);
        }

        private static void DrawPropellerCap(Color[] buf, int s, Color ink, Color red, Color blue, Color yellow, Color green)
        {
            // Visor bill
            FillRoundedRectOutlined(buf, s, 0.60f, 0.29f, 0.27f, 0.065f, 0.03f, blue, ink, 0.032f);

            // Multi-color beanie dome
            for (int y = 0; y < s; y++)
            {
                float v = (float)y / (s - 1);
                if (v < 0.30f || v > 0.72f) continue;
                for (int x = 0; x < s; x++)
                {
                    float u = (float)x / (s - 1);
                    float dx = (u - 0.46f) / 0.28f;
                    float dy = (v - 0.33f) / 0.36f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d > 1.14f) continue;
                    if (d > 1.00f || v < 0.33f)
                    {
                        SetPixel(buf, s, x, y, ink);
                    }
                    else
                    {
                        Color seg = u < 0.38f ? red : (u < 0.54f ? yellow : green);
                        SetPixel(buf, s, x, y, seg);
                    }
                }
            }

            // Brass spindle + spinning sky-gold propeller blades on top!
            FillRoundedRectOutlined(buf, s, 0.46f, 0.73f, 0.035f, 0.065f, 0.015f, yellow, ink, 0.026f);
            FillRoundedRectOutlined(buf, s, 0.46f, 0.80f, 0.30f, 0.048f, 0.024f, red, ink, 0.030f);
            FillCircleOutlined(buf, s, 0.46f, 0.80f, 0.052f, yellow, ink, 0.026f);
        }

        private static void DrawRoyalCrown(Color[] buf, int s, Color ink, Color gold, Color goldDeep, Color crimson, Color blue, Color emerald)
        {
            // Inner crimson velvet cushion behind peaks
            FillCircleOutlined(buf, s, 0.50f, 0.48f, 0.24f, crimson, ink, 0.032f);

            // 3-peak golden crown body
            for (int y = 0; y < s; y++)
            {
                float v = (float)y / (s - 1);
                if (v < 0.22f || v > 0.78f) continue;
                for (int x = 0; x < s; x++)
                {
                    float u = (float)x / (s - 1);
                    float t = Mathf.Clamp01((v - 0.22f) / 0.54f);
                    float hw = Mathf.Lerp(0.30f, 0.36f, t);
                    float dx = Mathf.Abs(u - 0.50f);
                    if (dx > hw + 0.035f) continue;

                    // Scalloped 3-peak top curve
                    float peak = 0.46f + 0.26f * Mathf.Pow(Mathf.Abs(Mathf.Cos((u - 0.50f) * Mathf.PI * 3.1f)), 1.6f);
                    if (v > peak + 0.035f) continue;

                    bool border = dx > hw || v < 0.255f || v > peak;
                    SetPixel(buf, s, x, y, border ? ink : (v < 0.35f ? goldDeep : gold));
                }
            }

            // Crown top orbs & vibrant jewels
            FillCircleOutlined(buf, s, 0.18f, 0.72f, 0.048f, gold, ink, 0.024f);
            FillCircleOutlined(buf, s, 0.50f, 0.76f, 0.056f, gold, ink, 0.024f);
            FillCircleOutlined(buf, s, 0.82f, 0.72f, 0.048f, gold, ink, 0.024f);
            FillCircleOutlined(buf, s, 0.50f, 0.36f, 0.052f, crimson, ink, 0.022f);
            FillCircleOutlined(buf, s, 0.31f, 0.35f, 0.042f, blue, ink, 0.020f);
            FillCircleOutlined(buf, s, 0.69f, 0.35f, 0.042f, emerald, ink, 0.020f);
        }

        private static void DrawChampionHalo(Color[] buf, int s, Color ink, Color gold, Color goldHi, Color white)
        {
            // Twin crisp white angel wings flanking the halo
            for (int side = -1; side <= 1; side += 2)
            {
                FillCircleOutlined(buf, s, 0.50f + side * 0.28f, 0.48f, 0.13f, white, ink, 0.030f);
                FillCircleOutlined(buf, s, 0.50f + side * 0.33f, 0.58f, 0.10f, white, ink, 0.028f);
                FillCircleOutlined(buf, s, 0.50f + side * 0.22f, 0.38f, 0.10f, white, ink, 0.028f);
            }

            // Floating glowing golden elliptical halo ring
            for (int y = 0; y < s; y++)
            {
                float v = (float)y / (s - 1);
                for (int x = 0; x < s; x++)
                {
                    float u = (float)x / (s - 1);
                    float dx = (u - 0.50f) / 0.30f;
                    float dy = (v - 0.60f) / 0.13f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float ringDist = Mathf.Abs(d - 0.82f);
                    if (ringDist < 0.26f)
                        SetPixel(buf, s, x, y, ink);
                    if (ringDist < 0.16f)
                        SetPixel(buf, s, x, y, v > 0.60f ? goldHi : gold);
                }
            }
        }

        private static void DrawUnusualFlameHat(Color[] buf, int s, Color ink, Color gold)
        {
            Color flameOuter = new Color(1.00f, 0.34f, 0.10f, 1f);
            Color flameMid = new Color(1.00f, 0.72f, 0.14f, 1f);
            Color flameCore = new Color(1.00f, 0.96f, 0.64f, 1f);
            Color fedora = new Color(0.32f, 0.14f, 0.54f, 1f);
            Color fedoraHi = new Color(0.54f, 0.26f, 0.84f, 1f);
            Color cyanStar = new Color(0.24f, 0.92f, 1.00f, 1f);

            // Flickering TF2 Burning Flames aura behind the fedora!
            FillCircleOutlined(buf, s, 0.50f, 0.68f, 0.23f, flameOuter, ink, 0.026f);
            FillCircleOutlined(buf, s, 0.36f, 0.62f, 0.15f, flameOuter, ink, 0.024f);
            FillCircleOutlined(buf, s, 0.64f, 0.62f, 0.15f, flameOuter, ink, 0.024f);
            FillCircleOutlined(buf, s, 0.50f, 0.66f, 0.15f, flameMid, flameOuter, 0.015f);
            FillCircleOutlined(buf, s, 0.50f, 0.63f, 0.08f, flameCore, flameMid, 0.012f);

            // Purple collector fedora hat
            FillRoundedRectOutlined(buf, s, 0.50f, 0.26f, 0.39f, 0.068f, 0.035f, fedora, ink, 0.032f);
            FillRoundedRectOutlined(buf, s, 0.50f, 0.44f, 0.24f, 0.155f, 0.06f, fedoraHi, ink, 0.032f);
            FillRoundedRectOutlined(buf, s, 0.50f, 0.34f, 0.25f, 0.042f, 0.015f, gold, ink, 0.022f);

            // Orbiting unusual cyan sparkles
            FillCircleOutlined(buf, s, 0.22f, 0.78f, 0.055f, cyanStar, ink, 0.022f);
            FillCircleOutlined(buf, s, 0.80f, 0.74f, 0.048f, cyanStar, ink, 0.022f);
        }

        private static void DrawHardHat(Color[] buf, int s, Color ink, Color yellow, Color yellowHi, Color white)
        {
            Color orange = new Color(0.98f, 0.44f, 0.10f, 1f);
            Color dark = new Color(0.18f, 0.21f, 0.28f, 1f);

            // Domed safety helmet shell
            for (int y = 0; y < s; y++)
            {
                float v = (float)y / (s - 1);
                if (v < 0.28f || v > 0.82f) continue;
                for (int x = 0; x < s; x++)
                {
                    float u = (float)x / (s - 1);
                    float dx = (u - 0.48f) / 0.31f;
                    float dy = (v - 0.30f) / 0.46f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d > 1.13f) continue;
                    if (d > 1.00f || v < 0.31f)
                        SetPixel(buf, s, x, y, ink);
                    else if (Mathf.Abs(u - 0.48f) < 0.065f)
                        SetPixel(buf, s, x, y, orange);
                    else
                        SetPixel(buf, s, x, y, u < 0.48f ? yellowHi : yellow);
                }
            }

            // Wide brim + extended front visor bill
            FillRoundedRectOutlined(buf, s, 0.54f, 0.29f, 0.38f, 0.060f, 0.03f, yellow, ink, 0.032f);
            // Dark lamp strap + bright front LED headlamp
            FillRoundedRectOutlined(buf, s, 0.48f, 0.40f, 0.29f, 0.035f, 0.015f, dark, ink, 0.022f);
            FillCircleOutlined(buf, s, 0.72f, 0.42f, 0.082f, white, ink, 0.030f);
        }

        private static void DrawRacingHelmet(Color[] buf, int s, Color ink, Color red, Color white, Color cyan)
        {
            Color visorDark = new Color(0.10f, 0.15f, 0.25f, 1f);
            Color redHi = new Color(1.00f, 0.34f, 0.32f, 1f);

            // Sleek full-face racing helmet sphere
            for (int y = 0; y < s; y++)
            {
                float v = (float)y / (s - 1);
                if (v < 0.18f || v > 0.86f) continue;
                for (int x = 0; x < s; x++)
                {
                    float u = (float)x / (s - 1);
                    float dx = (u - 0.48f) / 0.34f;
                    float dy = (v - 0.50f) / 0.33f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d > 1.12f) continue;
                    if (d > 1.00f)
                        SetPixel(buf, s, x, y, ink);
                    else if (Mathf.Abs(u - 0.48f) < 0.055f && v > 0.52f)
                        SetPixel(buf, s, x, y, white);
                    else
                        SetPixel(buf, s, x, y, v > 0.58f ? redHi : red);
                }
            }

            // Glossy tinted racing visor cutout + bright sky reflection
            FillRoundedRectOutlined(buf, s, 0.61f, 0.49f, 0.21f, 0.115f, 0.055f, visorDark, ink, 0.030f);
            FillRoundedRectOutlined(buf, s, 0.63f, 0.54f, 0.12f, 0.026f, 0.012f, cyan, visorDark, 0.010f);
            // Lower chin vent
            FillRoundedRectOutlined(buf, s, 0.52f, 0.25f, 0.26f, 0.055f, 0.025f, visorDark, ink, 0.026f);
        }

        private static void DrawScrapWelder(Color[] buf, int s, Color ink, Color brass, Color cyan)
        {
            Color iron = new Color(0.32f, 0.36f, 0.44f, 1f);
            Color ironHi = new Color(0.50f, 0.56f, 0.66f, 1f);
            Color glow = new Color(0.24f, 0.94f, 1.00f, 1f);

            // Twin angled exhaust pipes poking out left & right
            FillRoundedRectOutlined(buf, s, 0.20f, 0.68f, 0.055f, 0.14f, 0.02f, brass, ink, 0.028f);
            FillRoundedRectOutlined(buf, s, 0.80f, 0.68f, 0.055f, 0.14f, 0.02f, brass, ink, 0.028f);

            // Heavy welded iron dome
            for (int y = 0; y < s; y++)
            {
                float v = (float)y / (s - 1);
                if (v < 0.25f || v > 0.80f) continue;
                for (int x = 0; x < s; x++)
                {
                    float u = (float)x / (s - 1);
                    float dx = (u - 0.50f) / 0.31f;
                    float dy = (v - 0.30f) / 0.44f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d > 1.13f) continue;
                    if (d > 1.00f || v < 0.28f)
                        SetPixel(buf, s, x, y, ink);
                    else
                        SetPixel(buf, s, x, y, u < 0.48f ? ironHi : iron);
                }
            }

            // Brass collar + twin glowing cyan welding goggles!
            FillRoundedRectOutlined(buf, s, 0.50f, 0.28f, 0.33f, 0.052f, 0.025f, brass, ink, 0.028f);
            FillCircleOutlined(buf, s, 0.37f, 0.46f, 0.110f, brass, ink, 0.028f);
            FillCircleOutlined(buf, s, 0.63f, 0.46f, 0.110f, brass, ink, 0.028f);
            FillCircleOutlined(buf, s, 0.37f, 0.46f, 0.068f, glow, ink, 0.018f);
            FillCircleOutlined(buf, s, 0.63f, 0.46f, 0.068f, glow, ink, 0.018f);
            FillCircleOutlined(buf, s, 0.35f, 0.49f, 0.022f, cyan, glow, 0.005f);
            FillCircleOutlined(buf, s, 0.61f, 0.49f, 0.022f, cyan, glow, 0.005f);
        }

        private static void DrawNoHatIcon(Color[] buf, int s, Color ink)
        {
            Color slate = new Color(0.55f, 0.62f, 0.74f, 1f);
            for (int y = 0; y < s; y++)
            {
                float v = (float)y / (s - 1);
                for (int x = 0; x < s; x++)
                {
                    float u = (float)x / (s - 1);
                    float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f));
                    bool ring = Mathf.Abs(d - 0.30f) < 0.055f;
                    bool slash = d < 0.30f && Mathf.Abs((u - 0.5f) + (v - 0.5f)) < 0.052f;
                    if (ring || slash)
                    {
                        bool inner = (Mathf.Abs(d - 0.30f) < 0.030f) || (d < 0.28f && Mathf.Abs((u - 0.5f) + (v - 0.5f)) < 0.028f);
                        SetPixel(buf, s, x, y, inner ? slate : ink);
                    }
                }
            }
        }

        private static void FillCircleOutlined(Color[] buf, int s, float cx, float cy, float r, Color fill, Color outline, float stroke)
        {
            float outerR = r + stroke;
            int minX = Mathf.Max(0, Mathf.FloorToInt((cx - outerR) * s) - 1);
            int maxX = Mathf.Min(s - 1, Mathf.CeilToInt((cx + outerR) * s) + 1);
            int minY = Mathf.Max(0, Mathf.FloorToInt((cy - outerR) * s) - 1);
            int maxY = Mathf.Min(s - 1, Mathf.CeilToInt((cy + outerR) * s) + 1);

            for (int y = minY; y <= maxY; y++)
            {
                float v = (float)y / (s - 1);
                for (int x = minX; x <= maxX; x++)
                {
                    float u = (float)x / (s - 1);
                    float d = Mathf.Sqrt((u - cx) * (u - cx) + (v - cy) * (v - cy));
                    if (d <= r)
                        SetPixel(buf, s, x, y, fill);
                    else if (d <= outerR)
                        SetPixel(buf, s, x, y, outline);
                }
            }
        }

        private static void DrawBarretina(Color[] buf, int s, Color ink, Color crimson)
        {
            Color woolRed = new Color(0.86f, 0.11f, 0.15f, 1f);
            Color woolHi = new Color(0.98f, 0.28f, 0.30f, 1f);
            Color woolDark = new Color(0.62f, 0.06f, 0.10f, 1f);
            Color bandBlack = new Color(0.13f, 0.14f, 0.18f, 1f);

            // Drooping crimson Barretina sack arching from center-left up and flopping cleanly to the right
            FillCircleOutlined(buf, s, 0.44f, 0.56f, 0.25f, woolRed, ink, 0.040f);
            FillCircleOutlined(buf, s, 0.62f, 0.66f, 0.20f, woolRed, ink, 0.040f);
            FillCircleOutlined(buf, s, 0.77f, 0.55f, 0.13f, woolDark, ink, 0.038f);
            // Smooth inner fill bridging the curve + bright top wool highlight
            FillCircleOutlined(buf, s, 0.53f, 0.63f, 0.19f, woolRed, woolRed, 0.0f);
            FillCircleOutlined(buf, s, 0.68f, 0.61f, 0.14f, woolRed, woolRed, 0.0f);
            FillCircleOutlined(buf, s, 0.50f, 0.71f, 0.08f, woolHi, woolHi, 0.0f);
            // Iconic jet-black folded wool headband across the bottom
            FillRoundedRectOutlined(buf, s, 0.46f, 0.28f, 0.31f, 0.11f, 0.05f, bandBlack, ink, 0.040f);
        }

        private static void FillRoundedRectOutlined(Color[] buf, int s, float cx, float cy, float hx, float hy, float cornerR, Color fill, Color outline, float stroke)
        {
            float ox = hx + stroke;
            float oy = hy + stroke;
            int minX = Mathf.Max(0, Mathf.FloorToInt((cx - ox) * s) - 1);
            int maxX = Mathf.Min(s - 1, Mathf.CeilToInt((cx + ox) * s) + 1);
            int minY = Mathf.Max(0, Mathf.FloorToInt((cy - oy) * s) - 1);
            int maxY = Mathf.Min(s - 1, Mathf.CeilToInt((cy + oy) * s) + 1);

            for (int y = minY; y <= maxY; y++)
            {
                float v = (float)y / (s - 1);
                for (int x = minX; x <= maxX; x++)
                {
                    float u = (float)x / (s - 1);
                    float qx = Mathf.Max(Mathf.Abs(u - cx) - (hx - cornerR), 0f);
                    float qy = Mathf.Max(Mathf.Abs(v - cy) - (hy - cornerR), 0f);
                    float sd = Mathf.Sqrt(qx * qx + qy * qy) - cornerR;
                    if (sd <= 0f)
                        SetPixel(buf, s, x, y, fill);
                    else if (sd <= stroke)
                        SetPixel(buf, s, x, y, outline);
                }
            }
        }

        private static void SetPixel(Color[] buf, int s, int x, int y, Color col)
        {
            if (x < 0 || x >= s || y < 0 || y >= s) return;
            buf[y * s + x] = col;
        }
    }
}
