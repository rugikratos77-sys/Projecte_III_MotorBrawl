using System.Collections.Generic;
using MotorBrawl.Core;
using UnityEngine;

namespace MotorBrawl.Scrap
{
    /// <summary>
    /// F-214: Generates and caches crisp 128x128 cartoon-outlined UI Sprite icons matching MotorBrawl's
    /// comic-arcade art style for ALL 11 SCRAP Shop Upgrades and ALL 11 Vote/Nightmare Mutators.
    /// 100% static cached with DontUnloadUnusedAsset -> zero material or texture leaks!
    /// </summary>
    public static class ScrapIconFactory
    {
        private static readonly Dictionary<ScrapUpgrade, Sprite> UpgradeCache = new Dictionary<ScrapUpgrade, Sprite>();
        private static readonly Dictionary<ScrapMutator, Sprite> MutatorCache = new Dictionary<ScrapMutator, Sprite>();
        private static Sprite _hudClockSprite;
        private static Sprite _hudEnemySprite;

        /// <summary>F-216: Crisp cartoon stopwatch icon for timed SCRAP waves &amp; countdowns.</summary>
        public static Sprite GetHudClockIcon()
        {
            if (_hudClockSprite != null) return _hudClockSprite;
            int s = 128;
            Color[] buf = NewCanvas(s);
            Color ink = new Color(0.08f, 0.11f, 0.21f, 1f);
            Color white = new Color(0.99f, 0.98f, 0.94f, 1f);
            Color gold = new Color(1.00f, 0.82f, 0.16f, 1f);
            Color cyan = new Color(0.24f, 0.92f, 1.00f, 1f);
            Color crimson = new Color(0.96f, 0.20f, 0.28f, 1f);

            // Top stopwatch crown & side pusher buttons
            FillRoundedRectOutlined(buf, s, 0.50f, 0.87f, 0.10f, 0.055f, 0.025f, gold, ink, 0.028f);
            FillRoundedRectOutlined(buf, s, 0.50f, 0.80f, 0.045f, 0.045f, 0.015f, gold, ink, 0.024f);
            FillCircleOutlined(buf, s, 0.77f, 0.74f, 0.065f, gold, ink, 0.028f);
            FillCircleOutlined(buf, s, 0.23f, 0.74f, 0.065f, gold, ink, 0.028f);
            // Outer bezel & crisp white face
            FillCircleOutlined(buf, s, 0.50f, 0.45f, 0.35f, cyan, ink, 0.044f);
            FillCircleOutlined(buf, s, 0.50f, 0.45f, 0.265f, white, ink, 0.024f);
            // 12 / 3 / 6 / 9 tick dots
            FillCircleOutlined(buf, s, 0.50f, 0.655f, 0.028f, ink, ink, 0f);
            FillCircleOutlined(buf, s, 0.705f, 0.45f, 0.024f, ink, ink, 0f);
            FillCircleOutlined(buf, s, 0.50f, 0.245f, 0.024f, ink, ink, 0f);
            FillCircleOutlined(buf, s, 0.295f, 0.45f, 0.024f, ink, ink, 0f);
            // Bold clock hands + red center pin
            DrawLine(buf, s, 0.50f, 0.45f, 0.50f, 0.62f, 0.042f, ink, ink, 0.010f);
            DrawLine(buf, s, 0.50f, 0.45f, 0.65f, 0.54f, 0.036f, crimson, ink, 0.016f);
            FillCircleOutlined(buf, s, 0.50f, 0.45f, 0.055f, gold, ink, 0.022f);

            _hudClockSprite = BakeSprite(buf, s, "MB_ScrapHudIcon_Clock");
            return _hudClockSprite;
        }

        /// <summary>F-216: Crisp cartoon spiked enemy target icon for enemy-count SCRAP waves.</summary>
        public static Sprite GetHudEnemyIcon()
        {
            if (_hudEnemySprite != null) return _hudEnemySprite;
            int s = 128;
            Color[] buf = NewCanvas(s);
            Color ink = new Color(0.08f, 0.11f, 0.21f, 1f);
            Color white = new Color(0.99f, 0.98f, 0.94f, 1f);
            Color gold = new Color(1.00f, 0.84f, 0.18f, 1f);
            Color crimson = new Color(0.96f, 0.20f, 0.28f, 1f);
            Color dark = new Color(0.18f, 0.20f, 0.30f, 1f);

            // Outer target ring & crosshair prongs
            FillCircleOutlined(buf, s, 0.50f, 0.50f, 0.34f, crimson, ink, 0.044f);
            FillCircleOutlined(buf, s, 0.50f, 0.50f, 0.22f, dark, ink, 0.028f);
            // Crosshair ticks N/S/E/W
            FillRoundedRectOutlined(buf, s, 0.50f, 0.86f, 0.045f, 0.095f, 0.020f, white, ink, 0.026f);
            FillRoundedRectOutlined(buf, s, 0.50f, 0.14f, 0.045f, 0.095f, 0.020f, white, ink, 0.026f);
            FillRoundedRectOutlined(buf, s, 0.14f, 0.50f, 0.095f, 0.045f, 0.020f, white, ink, 0.026f);
            FillRoundedRectOutlined(buf, s, 0.86f, 0.50f, 0.095f, 0.045f, 0.020f, white, ink, 0.026f);
            // Fierce glowing enemy eyes inside center reticle!
            FillCircleOutlined(buf, s, 0.41f, 0.53f, 0.068f, gold, ink, 0.020f);
            FillCircleOutlined(buf, s, 0.59f, 0.53f, 0.068f, gold, ink, 0.020f);
            // Angry brow slash & center pip
            DrawLine(buf, s, 0.34f, 0.62f, 0.47f, 0.56f, 0.032f, ink, ink, 0.008f);
            DrawLine(buf, s, 0.66f, 0.62f, 0.53f, 0.56f, 0.032f, ink, ink, 0.008f);
            FillRoundedRectOutlined(buf, s, 0.50f, 0.38f, 0.11f, 0.035f, 0.015f, white, ink, 0.016f);

            _hudEnemySprite = BakeSprite(buf, s, "MB_ScrapHudIcon_Enemy");
            return _hudEnemySprite;
        }

        public static Sprite GetUpgradeIcon(ScrapUpgrade upgrade)
        {
            if (UpgradeCache.TryGetValue(upgrade, out Sprite existing) && existing != null)
                return existing;

            Sprite created = BuildUpgradeSprite(upgrade, 128);
            UpgradeCache[upgrade] = created;
            return created;
        }

        public static Sprite GetMutatorIcon(ScrapMutator mutator)
        {
            if (MutatorCache.TryGetValue(mutator, out Sprite existing) && existing != null)
                return existing;

            Sprite created = BuildMutatorSprite(mutator, 128);
            MutatorCache[mutator] = created;
            return created;
        }

        private static Sprite BuildUpgradeSprite(ScrapUpgrade upgrade, int s)
        {
            Color[] buf = NewCanvas(s);
            Color ink = new Color(0.08f, 0.11f, 0.21f, 1f);
            Color white = new Color(0.99f, 0.98f, 0.94f, 1f);
            Color gold = new Color(1.00f, 0.82f, 0.16f, 1f);
            Color orange = new Color(0.98f, 0.44f, 0.10f, 1f);
            Color crimson = new Color(0.94f, 0.18f, 0.28f, 1f);
            Color blue = new Color(0.18f, 0.62f, 1.00f, 1f);
            Color cyan = new Color(0.24f, 0.92f, 1.00f, 1f);
            Color emerald = new Color(0.18f, 0.86f, 0.44f, 1f);
            Color steel = new Color(0.62f, 0.68f, 0.78f, 1f);
            Color dark = new Color(0.20f, 0.24f, 0.34f, 1f);

            switch (upgrade)
            {
                case ScrapUpgrade.Engine:
                    // Speedometer gauge + bold red needle
                    FillCircleOutlined(buf, s, 0.50f, 0.48f, 0.36f, dark, ink, 0.040f);
                    FillCircleOutlined(buf, s, 0.50f, 0.48f, 0.28f, white, ink, 0.020f);
                    DrawLine(buf, s, 0.50f, 0.48f, 0.72f, 0.68f, 0.042f, crimson, ink, 0.022f);
                    FillCircleOutlined(buf, s, 0.50f, 0.48f, 0.07f, gold, ink, 0.025f);
                    FillRoundedRectOutlined(buf, s, 0.50f, 0.23f, 0.18f, 0.04f, 0.02f, blue, ink, 0.020f);
                    break;

                case ScrapUpgrade.Acceleration:
                    // Twin bold golden forward boost chevrons
                    DrawChevron(buf, s, 0.34f, 0.50f, 0.22f, 0.30f, 0.075f, orange, ink);
                    DrawChevron(buf, s, 0.62f, 0.50f, 0.22f, 0.30f, 0.075f, gold, ink);
                    break;

                case ScrapUpgrade.Armor:
                    // Chunky riveted steel shield with golden crest
                    DrawShield(buf, s, 0.50f, 0.50f, 0.34f, 0.39f, steel, ink);
                    DrawShield(buf, s, 0.50f, 0.50f, 0.22f, 0.26f, blue, ink);
                    FillRoundedRectOutlined(buf, s, 0.50f, 0.52f, 0.12f, 0.036f, 0.015f, gold, ink, 0.018f);
                    FillRoundedRectOutlined(buf, s, 0.50f, 0.52f, 0.036f, 0.14f, 0.015f, gold, ink, 0.018f);
                    break;

                case ScrapUpgrade.Mass:
                    // Heavy spiked iron bumper weight / anvil
                    FillRoundedRectOutlined(buf, s, 0.50f, 0.22f, 0.34f, 0.08f, 0.025f, dark, ink, 0.035f);
                    FillRoundedRectOutlined(buf, s, 0.50f, 0.42f, 0.22f, 0.16f, 0.03f, steel, ink, 0.035f);
                    FillRoundedRectOutlined(buf, s, 0.50f, 0.66f, 0.38f, 0.12f, 0.04f, dark, ink, 0.035f);
                    FillCircleOutlined(buf, s, 0.26f, 0.66f, 0.045f, gold, ink, 0.018f);
                    FillCircleOutlined(buf, s, 0.74f, 0.66f, 0.045f, gold, ink, 0.018f);
                    break;

                case ScrapUpgrade.Resistance:
                    // Glowing cyan energy barrier dome deflecting sparks
                    FillCircleOutlined(buf, s, 0.50f, 0.48f, 0.36f, blue, ink, 0.038f);
                    FillCircleOutlined(buf, s, 0.50f, 0.48f, 0.24f, cyan, ink, 0.022f);
                    FillCircleOutlined(buf, s, 0.50f, 0.48f, 0.12f, white, cyan, 0.015f);
                    break;

                case ScrapUpgrade.Stability:
                    // Heavy steel anchor (unshakeable car!)
                    FillCircleOutlined(buf, s, 0.50f, 0.78f, 0.09f, gold, ink, 0.030f);
                    FillRoundedRectOutlined(buf, s, 0.50f, 0.48f, 0.05f, 0.28f, 0.02f, steel, ink, 0.028f);
                    FillRoundedRectOutlined(buf, s, 0.50f, 0.62f, 0.22f, 0.045f, 0.02f, steel, ink, 0.026f);
                    DrawArc(buf, s, 0.50f, 0.46f, 0.29f, 0.055f, 200f, 340f, steel, ink);
                    FillCircleOutlined(buf, s, 0.22f, 0.36f, 0.055f, gold, ink, 0.022f);
                    FillCircleOutlined(buf, s, 0.78f, 0.36f, 0.055f, gold, ink, 0.022f);
                    break;

                case ScrapUpgrade.Turbo:
                    // Blazing nitro flame jet
                    FillCircleOutlined(buf, s, 0.50f, 0.44f, 0.28f, orange, ink, 0.035f);
                    DrawTriangle(buf, s, 0.24f, 0.46f, 0.76f, 0.46f, 0.50f, 0.88f, orange, ink);
                    FillCircleOutlined(buf, s, 0.50f, 0.42f, 0.18f, gold, orange, 0.020f);
                    DrawTriangle(buf, s, 0.34f, 0.44f, 0.66f, 0.44f, 0.50f, 0.74f, gold, orange);
                    FillCircleOutlined(buf, s, 0.50f, 0.38f, 0.09f, white, gold, 0.010f);
                    break;

                case ScrapUpgrade.Regeneration:
                    // Bright emerald heart + crisp white medical cross
                    DrawHeart(buf, s, 0.50f, 0.50f, 0.36f, emerald, ink);
                    FillRoundedRectOutlined(buf, s, 0.50f, 0.52f, 0.14f, 0.045f, 0.015f, white, ink, 0.020f);
                    FillRoundedRectOutlined(buf, s, 0.50f, 0.52f, 0.045f, 0.14f, 0.015f, white, ink, 0.020f);
                    break;

                case ScrapUpgrade.Repair:
                    // Golden gear + diagonal steel wrench
                    DrawGear(buf, s, 0.38f, 0.60f, 0.20f, 6, gold, ink);
                    DrawLine(buf, s, 0.28f, 0.26f, 0.74f, 0.72f, 0.068f, steel, ink, 0.028f);
                    FillCircleOutlined(buf, s, 0.74f, 0.72f, 0.12f, steel, ink, 0.028f);
                    FillCircleOutlined(buf, s, 0.78f, 0.76f, 0.055f, dark, ink, 0.016f);
                    FillCircleOutlined(buf, s, 0.28f, 0.26f, 0.09f, steel, ink, 0.026f);
                    break;

                case ScrapUpgrade.Destruction:
                    // Fiery jagged comic impact explosion starburst
                    DrawStarburst(buf, s, 0.50f, 0.50f, 0.40f, 0.21f, 8, crimson, ink);
                    DrawStarburst(buf, s, 0.50f, 0.50f, 0.26f, 0.13f, 8, gold, orange);
                    FillCircleOutlined(buf, s, 0.50f, 0.50f, 0.09f, white, gold, 0.012f);
                    break;

                case ScrapUpgrade.Lifesteal:
                    // Vivid vampire fangs draining a glowing emerald HP heart-drop!
                    DrawHeart(buf, s, 0.50f, 0.42f, 0.30f, crimson, ink);
                    DrawTriangle(buf, s, 0.26f, 0.84f, 0.44f, 0.84f, 0.35f, 0.48f, white, ink);
                    DrawTriangle(buf, s, 0.56f, 0.84f, 0.74f, 0.84f, 0.65f, 0.48f, white, ink);
                    FillCircleOutlined(buf, s, 0.50f, 0.32f, 0.12f, emerald, ink, 0.026f);
                    FillRoundedRectOutlined(buf, s, 0.50f, 0.32f, 0.07f, 0.022f, 0.008f, white, emerald, 0.005f);
                    FillRoundedRectOutlined(buf, s, 0.50f, 0.32f, 0.022f, 0.07f, 0.008f, white, emerald, 0.005f);
                    break;
            }

            return BakeSprite(buf, s, "MB_ScrapUpgIcon_" + upgrade);
        }

        private static Sprite BuildMutatorSprite(ScrapMutator mutator, int s)
        {
            Color[] buf = NewCanvas(s);
            Color ink = new Color(0.08f, 0.11f, 0.21f, 1f);
            Color white = new Color(0.99f, 0.98f, 0.94f, 1f);
            Color gold = new Color(1.00f, 0.82f, 0.16f, 1f);
            Color orange = new Color(0.98f, 0.44f, 0.10f, 1f);
            Color crimson = new Color(0.94f, 0.18f, 0.28f, 1f);
            Color blue = new Color(0.18f, 0.62f, 1.00f, 1f);
            Color cyan = new Color(0.24f, 0.92f, 1.00f, 1f);
            Color emerald = new Color(0.18f, 0.86f, 0.44f, 1f);
            Color purple = new Color(0.66f, 0.28f, 0.98f, 1f);
            Color steel = new Color(0.56f, 0.62f, 0.72f, 1f);
            Color dark = new Color(0.18f, 0.22f, 0.32f, 1f);

            switch (mutator)
            {
                case ScrapMutator.Heavyweight:
                    // Spiked iron wrecking ball hanging from chain
                    DrawLine(buf, s, 0.50f, 0.88f, 0.50f, 0.58f, 0.045f, gold, ink, 0.022f);
                    DrawStarburst(buf, s, 0.50f, 0.42f, 0.34f, 0.24f, 8, steel, ink);
                    FillCircleOutlined(buf, s, 0.50f, 0.42f, 0.23f, dark, ink, 0.025f);
                    FillCircleOutlined(buf, s, 0.43f, 0.49f, 0.06f, white, dark, 0.008f);
                    break;

                case ScrapMutator.WarEconomy:
                    // Overflowing twin golden gears & scrap coin stack
                    DrawGear(buf, s, 0.38f, 0.58f, 0.22f, 8, gold, ink);
                    DrawGear(buf, s, 0.66f, 0.40f, 0.22f, 8, orange, ink);
                    FillCircleOutlined(buf, s, 0.66f, 0.40f, 0.10f, gold, ink, 0.020f);
                    FillCircleOutlined(buf, s, 0.38f, 0.58f, 0.09f, white, ink, 0.018f);
                    break;

                case ScrapMutator.LastChance:
                    // Glowing Reactor core pulsing with protective shockwave rings!
                    FillCircleOutlined(buf, s, 0.50f, 0.50f, 0.39f, gold, ink, 0.032f);
                    FillCircleOutlined(buf, s, 0.50f, 0.50f, 0.28f, dark, ink, 0.024f);
                    FillCircleOutlined(buf, s, 0.50f, 0.50f, 0.19f, emerald, ink, 0.024f);
                    FillCircleOutlined(buf, s, 0.50f, 0.50f, 0.09f, white, emerald, 0.010f);
                    break;

                case ScrapMutator.Vampirism:
                    // Vampire crimson heart + twin sharp white fangs + glowing emerald orb
                    DrawHeart(buf, s, 0.50f, 0.48f, 0.36f, crimson, ink);
                    DrawTriangle(buf, s, 0.30f, 0.68f, 0.46f, 0.68f, 0.38f, 0.36f, white, ink);
                    DrawTriangle(buf, s, 0.54f, 0.68f, 0.70f, 0.68f, 0.62f, 0.36f, white, ink);
                    FillCircleOutlined(buf, s, 0.50f, 0.24f, 0.09f, emerald, ink, 0.022f);
                    break;

                case ScrapMutator.Duplication:
                    // Twin overlapping glowing cyan/gold mystery item crates!
                    FillRoundedRectOutlined(buf, s, 0.38f, 0.58f, 0.22f, 0.22f, 0.05f, blue, ink, 0.034f);
                    FillRoundedRectOutlined(buf, s, 0.62f, 0.42f, 0.22f, 0.22f, 0.05f, cyan, ink, 0.034f);
                    FillCircleOutlined(buf, s, 0.62f, 0.45f, 0.08f, gold, ink, 0.020f);
                    FillCircleOutlined(buf, s, 0.38f, 0.58f, 0.07f, white, ink, 0.018f);
                    break;

                case ScrapMutator.NoBrakes:
                    // Redline blazing speedometer + crossed-out brake pedal
                    FillCircleOutlined(buf, s, 0.50f, 0.50f, 0.36f, crimson, ink, 0.038f);
                    FillCircleOutlined(buf, s, 0.50f, 0.50f, 0.27f, dark, ink, 0.020f);
                    DrawLine(buf, s, 0.50f, 0.48f, 0.78f, 0.62f, 0.048f, gold, ink, 0.022f);
                    DrawChevron(buf, s, 0.38f, 0.54f, 0.14f, 0.18f, 0.055f, orange, ink);
                    FillCircleOutlined(buf, s, 0.50f, 0.48f, 0.07f, white, ink, 0.020f);
                    break;

                case ScrapMutator.ProMechanics:
                    // Crossed golden wrenches over emerald rescue ring!
                    FillCircleOutlined(buf, s, 0.50f, 0.50f, 0.34f, emerald, ink, 0.035f);
                    FillCircleOutlined(buf, s, 0.50f, 0.50f, 0.23f, dark, ink, 0.022f);
                    DrawLine(buf, s, 0.26f, 0.26f, 0.74f, 0.74f, 0.062f, gold, ink, 0.026f);
                    DrawLine(buf, s, 0.26f, 0.74f, 0.74f, 0.26f, 0.062f, white, ink, 0.026f);
                    FillCircleOutlined(buf, s, 0.50f, 0.50f, 0.09f, gold, ink, 0.022f);
                    break;

                case ScrapMutator.AllOrNothing:
                    // Electric high-voltage golden lightning bolt over purple/crimson star
                    DrawStarburst(buf, s, 0.50f, 0.50f, 0.39f, 0.23f, 6, purple, ink);
                    DrawTriangle(buf, s, 0.36f, 0.50f, 0.60f, 0.86f, 0.56f, 0.50f, gold, ink);
                    DrawTriangle(buf, s, 0.64f, 0.50f, 0.40f, 0.14f, 0.44f, 0.50f, gold, ink);
                    break;

                case ScrapMutator.RustyCore:
                    // Cracked rusty nightmare Reactor core
                    DrawGear(buf, s, 0.50f, 0.50f, 0.32f, 8, orange, ink);
                    FillCircleOutlined(buf, s, 0.50f, 0.50f, 0.20f, crimson, ink, 0.028f);
                    DrawLine(buf, s, 0.36f, 0.66f, 0.54f, 0.48f, 0.036f, ink, ink, 0.010f);
                    DrawLine(buf, s, 0.54f, 0.48f, 0.64f, 0.32f, 0.036f, ink, ink, 0.010f);
                    break;

                case ScrapMutator.HotEngines:
                    // Overheated crimson nightmare flame engine
                    DrawStarburst(buf, s, 0.50f, 0.50f, 0.39f, 0.22f, 10, crimson, ink);
                    FillCircleOutlined(buf, s, 0.50f, 0.48f, 0.22f, orange, ink, 0.025f);
                    FillCircleOutlined(buf, s, 0.42f, 0.53f, 0.055f, gold, ink, 0.016f);
                    FillCircleOutlined(buf, s, 0.58f, 0.53f, 0.055f, gold, ink, 0.016f);
                    break;

                case ScrapMutator.ScrapTax:
                    // Gold scrap gear slashed by crimson tax X
                    DrawGear(buf, s, 0.50f, 0.50f, 0.31f, 8, gold, ink);
                    DrawLine(buf, s, 0.22f, 0.78f, 0.78f, 0.22f, 0.068f, crimson, ink, 0.028f);
                    break;
            }

            return BakeSprite(buf, s, "MB_ScrapMutIcon_" + mutator);
        }

        private static Color[] NewCanvas(int s)
        {
            Color[] buf = new Color[s * s];
            return buf;
        }

        private static Sprite BakeSprite(Color[] buf, int s, string name)
        {
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            tex.name = name;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color32[] px = new Color32[s * s];
            for (int i = 0; i < px.Length; i++) px[i] = buf[i];
            tex.SetPixels32(px);
            tex.Apply(false, true);
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            Sprite sp = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
            sp.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return sp;
        }

        private static void SetPixel(Color[] buf, int s, int x, int y, Color col)
        {
            if (x < 0 || x >= s || y < 0 || y >= s) return;
            buf[y * s + x] = col;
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
                    if (d <= r) SetPixel(buf, s, x, y, fill);
                    else if (d <= outerR) SetPixel(buf, s, x, y, outline);
                }
            }
        }

        private static void FillRoundedRectOutlined(Color[] buf, int s, float cx, float cy, float hx, float hy, float cr, Color fill, Color outline, float stroke)
        {
            float ox = hx + stroke, oy = hy + stroke;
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
                    float qx = Mathf.Max(Mathf.Abs(u - cx) - (hx - cr), 0f);
                    float qy = Mathf.Max(Mathf.Abs(v - cy) - (hy - cr), 0f);
                    float sd = Mathf.Sqrt(qx * qx + qy * qy) - cr;
                    if (sd <= 0f) SetPixel(buf, s, x, y, fill);
                    else if (sd <= stroke) SetPixel(buf, s, x, y, outline);
                }
            }
        }

        private static void DrawLine(Color[] buf, int s, float x0, float y0, float x1, float y1, float halfW, Color fill, Color outline, float stroke)
        {
            Vector2 a = new Vector2(x0, y0);
            Vector2 b = new Vector2(x1, y1);
            Vector2 ab = b - a;
            float lenSq = Mathf.Max(0.0001f, ab.sqrMagnitude);
            float pad = halfW + stroke;
            int minX = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(x0, x1) - pad) * s) - 1);
            int maxX = Mathf.Min(s - 1, Mathf.CeilToInt((Mathf.Max(x0, x1) + pad) * s) + 1);
            int minY = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(y0, y1) - pad) * s) - 1);
            int maxY = Mathf.Min(s - 1, Mathf.CeilToInt((Mathf.Max(y0, y1) + pad) * s) + 1);
            for (int y = minY; y <= maxY; y++)
            {
                float v = (float)y / (s - 1);
                for (int x = minX; x <= maxX; x++)
                {
                    float u = (float)x / (s - 1);
                    float t = Mathf.Clamp01(Vector2.Dot(new Vector2(u, v) - a, ab) / lenSq);
                    float d = Vector2.Distance(new Vector2(u, v), a + ab * t);
                    if (d <= halfW) SetPixel(buf, s, x, y, fill);
                    else if (d <= halfW + stroke) SetPixel(buf, s, x, y, outline);
                }
            }
        }

        private static void DrawTriangle(Color[] buf, int s, float x0, float y0, float x1, float y1, float x2, float y2, Color fill, Color outline)
        {
            DrawLine(buf, s, x0, y0, x1, y1, 0.028f, outline, outline, 0.002f);
            DrawLine(buf, s, x1, y1, x2, y2, 0.028f, outline, outline, 0.002f);
            DrawLine(buf, s, x2, y2, x0, y0, 0.028f, outline, outline, 0.002f);
            int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(x0, Mathf.Min(x1, x2)) * s) - 1);
            int maxX = Mathf.Min(s - 1, Mathf.CeilToInt(Mathf.Max(x0, Mathf.Max(x1, x2)) * s) + 1);
            int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(y0, Mathf.Min(y1, y2)) * s) - 1);
            int maxY = Mathf.Min(s - 1, Mathf.CeilToInt(Mathf.Max(y0, Mathf.Max(y1, y2)) * s) + 1);
            for (int y = minY; y <= maxY; y++)
            {
                float v = (float)y / (s - 1);
                for (int x = minX; x <= maxX; x++)
                {
                    float u = (float)x / (s - 1);
                    float d1 = (u - x1) * (y0 - y1) - (x0 - x1) * (v - y1);
                    float d2 = (u - x2) * (y1 - y2) - (x1 - x2) * (v - y2);
                    float d3 = (u - x0) * (y2 - y0) - (x2 - x0) * (v - y0);
                    bool neg = (d1 < 0) || (d2 < 0) || (d3 < 0);
                    bool pos = (d1 > 0) || (d2 > 0) || (d3 > 0);
                    if (!(neg && pos)) SetPixel(buf, s, x, y, fill);
                }
            }
        }

        private static void DrawChevron(Color[] buf, int s, float cx, float cy, float w, float h, float thick, Color fill, Color ink)
        {
            DrawLine(buf, s, cx - w * 0.45f, cy + h * 0.5f, cx + w * 0.45f, cy, thick, fill, ink, 0.028f);
            DrawLine(buf, s, cx - w * 0.45f, cy - h * 0.5f, cx + w * 0.45f, cy, thick, fill, ink, 0.028f);
        }

        private static void DrawShield(Color[] buf, int s, float cx, float cy, float hw, float hh, Color fill, Color ink)
        {
            for (int y = 0; y < s; y++)
            {
                float v = (float)y / (s - 1);
                float dy = (v - cy) / hh;
                if (dy < -1.14f || dy > 1.12f) continue;
                float widthScale = dy >= 0f ? 1.0f : Mathf.Clamp01(1.0f + dy * 0.92f);
                float maxDx = hw * Mathf.Max(0.02f, widthScale);
                for (int x = 0; x < s; x++)
                {
                    float u = (float)x / (s - 1);
                    float dx = Mathf.Abs(u - cx);
                    if (dx > maxDx + 0.038f) continue;
                    bool border = dx > maxDx || dy > 0.96f || dy < -0.96f;
                    SetPixel(buf, s, x, y, border ? ink : fill);
                }
            }
        }

        private static void DrawHeart(Color[] buf, int s, float cx, float cy, float scale, Color fill, Color ink)
        {
            for (int y = 0; y < s; y++)
            {
                float v = (float)y / (s - 1);
                for (int x = 0; x < s; x++)
                {
                    float u = (float)x / (s - 1);
                    float hx = (u - cx) / scale;
                    float hy = (v - cy) / scale;
                    float eq = hx * hx + hy * hy - 1f;
                    float val = eq * eq * eq - hx * hx * hy * hy * hy;
                    if (val <= 0.14f)
                        SetPixel(buf, s, x, y, val <= 0f ? fill : ink);
                }
            }
        }

        private static void DrawGear(Color[] buf, int s, float cx, float cy, float r, int teeth, Color fill, Color ink)
        {
            for (int y = 0; y < s; y++)
            {
                float v = (float)y / (s - 1);
                for (int x = 0; x < s; x++)
                {
                    float u = (float)x / (s - 1);
                    float dx = u - cx, dy = v - cy;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);
                    float tooth = Mathf.Cos(ang * teeth) > 0.15f ? r * 0.26f : 0f;
                    float outer = r + tooth;
                    if (d <= outer + 0.032f && d >= r * 0.34f - 0.024f)
                    {
                        bool border = d > outer || d < r * 0.34f;
                        SetPixel(buf, s, x, y, border ? ink : fill);
                    }
                }
            }
        }

        private static void DrawStarburst(Color[] buf, int s, float cx, float cy, float outerR, float innerR, int points, Color fill, Color ink)
        {
            for (int y = 0; y < s; y++)
            {
                float v = (float)y / (s - 1);
                for (int x = 0; x < s; x++)
                {
                    float u = (float)x / (s - 1);
                    float dx = u - cx, dy = v - cy;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);
                    float wave = 0.5f + 0.5f * Mathf.Cos(ang * points);
                    float rad = Mathf.Lerp(innerR, outerR, wave * wave);
                    if (d <= rad + 0.034f)
                        SetPixel(buf, s, x, y, d > rad ? ink : fill);
                }
            }
        }

        private static void DrawArc(Color[] buf, int s, float cx, float cy, float r, float halfW, float startDeg, float endDeg, Color fill, Color ink)
        {
            for (int y = 0; y < s; y++)
            {
                float v = (float)y / (s - 1);
                for (int x = 0; x < s; x++)
                {
                    float u = (float)x / (s - 1);
                    float dx = u - cx, dy = v - cy;
                    float d = Mathf.Abs(Mathf.Sqrt(dx * dx + dy * dy) - r);
                    if (d > halfW + 0.030f) continue;
                    float deg = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                    if (deg < 0f) deg += 360f;
                    if (deg >= startDeg && deg <= endDeg)
                        SetPixel(buf, s, x, y, d > halfW ? ink : fill);
                }
            }
        }
    }
}
