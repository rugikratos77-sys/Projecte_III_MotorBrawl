using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MotorBrawl.Campaign
{
    /// <summary>
    /// F-077: Cached procedural cartoon sprites (sunburst rays, 5-point victory stars, jagged comic
    /// impact starburst, confetti ribbons, cartoon smoke puffs) and cached procedural 44.1 kHz arcade
    /// victory fanfare / defeat trombone AudioClips so Campaign win & fail popups have genuine arcade
    /// soul, gratification, and zero per-match asset leaks.
    /// </summary>
    public static class CampaignResultAssets
    {
        private static Sprite _sunburstSprite;
        private static Sprite _starSprite;
        private static Sprite _jaggedBurstSprite;
        private static Sprite _confettiSprite;
        private static Sprite _smokePuffSprite;

        private static AudioClip _victoryFanfareClip;
        private static AudioClip _grandVictoryFanfareClip;
        private static AudioClip _defeatTromboneClip;
        private static AudioClip _starPopClip;
        private static AudioClip _equipChimeClip;

        public static Sprite SunburstSprite => _sunburstSprite != null ? _sunburstSprite : (_sunburstSprite = BuildSunburstSprite(256, 16));
        public static Sprite StarSprite => _starSprite != null ? _starSprite : (_starSprite = BuildStarSprite(128));
        public static Sprite JaggedBurstSprite => _jaggedBurstSprite != null ? _jaggedBurstSprite : (_jaggedBurstSprite = BuildJaggedBurstSprite(192, 12));
        public static Sprite ConfettiSprite => _confettiSprite != null ? _confettiSprite : (_confettiSprite = BuildConfettiSprite(32, 16));
        public static Sprite SmokePuffSprite => _smokePuffSprite != null ? _smokePuffSprite : (_smokePuffSprite = BuildSmokePuffSprite(64));

        public static AudioClip VictoryFanfareClip => _victoryFanfareClip != null ? _victoryFanfareClip : (_victoryFanfareClip = BuildVictoryFanfare(grandFinale: false));
        public static AudioClip GrandVictoryFanfareClip => _grandVictoryFanfareClip != null ? _grandVictoryFanfareClip : (_grandVictoryFanfareClip = BuildVictoryFanfare(grandFinale: true));
        public static AudioClip DefeatTromboneClip => _defeatTromboneClip != null ? _defeatTromboneClip : (_defeatTromboneClip = BuildDefeatTrombone());
        public static AudioClip StarPopClip => _starPopClip != null ? _starPopClip : (_starPopClip = BuildStarPop());
        public static AudioClip EquipChimeClip => _equipChimeClip != null ? _equipChimeClip : (_equipChimeClip = BuildEquipChime());

        private static Sprite BuildSunburstSprite(int size, int rayCount)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "MB_CampaignSunburstTex";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            float half = (size - 1) * 0.5f;
            Color32[] pixels = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                float dy = (y - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (dist >= 1f)
                    {
                        pixels[y * size + x] = new Color32(255, 255, 255, 0);
                        continue;
                    }

                    float angle = Mathf.Atan2(dy, dx);
                    float wave = Mathf.Cos(angle * rayCount);
                    float rayMask = Mathf.Clamp01((wave + 0.15f) * 3.8f);

                    float radialFade = Mathf.Pow(1f - dist, 1.35f);
                    float coreGlow = Mathf.Clamp01(1f - dist * 1.65f) * 0.65f;
                    float alpha = Mathf.Clamp01(rayMask * radialFade * 0.85f + coreGlow);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            Sprite sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            sp.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return sp;
        }

        private static Sprite BuildStarSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "MB_CampaignStarTex";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            float half = (size - 1) * 0.5f;
            Color32[] pixels = new Color32[size * size];

            // Precompute 10 vertices of a crisp 5-point comic star (outer 0.90, inner 0.42)
            Vector2[] poly = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float r = (i % 2 == 0) ? 0.88f : 0.42f;
                float a = Mathf.PI * 0.5f + i * (Mathf.PI / 5f);
                poly[i] = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
            }

            for (int y = 0; y < size; y++)
            {
                float py = (y - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float px = (x - half) / half;
                    float sd = SignedDistanceToPolygon(new Vector2(px, py), poly);

                    // Thick cartoon ink outline (outer band) + glossy fill inside
                    float outlineEdge = 0.085f;
                    float aa = 0.025f;
                    float alpha = Mathf.Clamp01((outlineEdge - sd) / aa);
                    if (alpha <= 0.001f)
                    {
                        pixels[y * size + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    float insideFill = Mathf.Clamp01((-sd) / aa);
                    // Subtle top-left glossy shine inside the star
                    float gloss = Mathf.Clamp01(0.86f + py * 0.22f - px * 0.10f);
                    float rCol = Mathf.Lerp(0.08f, gloss, insideFill);
                    float gCol = Mathf.Lerp(0.09f, gloss * 0.96f, insideFill);
                    float bCol = Mathf.Lerp(0.16f, gloss * 0.85f, insideFill);

                    pixels[y * size + x] = new Color32(
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(rCol) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(gCol) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(bCol) * 255f),
                        (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            Sprite sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            sp.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return sp;
        }

        private static Sprite BuildJaggedBurstSprite(int size, int spikes)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "MB_CampaignBurstBadgeTex";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            float half = (size - 1) * 0.5f;
            Color32[] pixels = new Color32[size * size];

            int verts = spikes * 2;
            Vector2[] poly = new Vector2[verts];
            for (int i = 0; i < verts; i++)
            {
                float r = (i % 2 == 0) ? 0.90f : 0.64f;
                float a = i * (2f * Mathf.PI / verts);
                poly[i] = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r * 0.72f);
            }

            for (int y = 0; y < size; y++)
            {
                float py = (y - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float px = (x - half) / half;
                    float sd = SignedDistanceToPolygon(new Vector2(px, py), poly);

                    float outlineEdge = 0.065f;
                    float aa = 0.02f;
                    float alpha = Mathf.Clamp01((outlineEdge - sd) / aa);
                    if (alpha <= 0.001f)
                    {
                        pixels[y * size + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    float insideFill = Mathf.Clamp01((-sd) / aa);
                    float shine = Mathf.Clamp01(0.92f + py * 0.18f);
                    float rCol = Mathf.Lerp(0.07f, shine, insideFill);
                    float gCol = Mathf.Lerp(0.08f, shine, insideFill);
                    float bCol = Mathf.Lerp(0.15f, shine, insideFill);

                    pixels[y * size + x] = new Color32(
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(rCol) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(gCol) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(bCol) * 255f),
                        (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            Sprite sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            sp.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return sp;
        }

        private static Sprite BuildConfettiSprite(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.name = "MB_CampaignConfettiTex";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            Color32[] pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float nx = Mathf.Abs((x + 0.5f) / w * 2f - 1f);
                    float ny = Mathf.Abs((y + 0.5f) / h * 2f - 1f);
                    float corner = Mathf.Max(nx - 0.72f, 0f) + Mathf.Max(ny - 0.58f, 0f);
                    float alpha = Mathf.Clamp01(1f - corner * 4.5f);
                    byte sheen = (byte)Mathf.RoundToInt(Mathf.Lerp(220f, 255f, (float)y / h));
                    pixels[y * w + x] = new Color32(sheen, sheen, sheen, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            Sprite sp = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
            sp.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return sp;
        }

        private static Sprite BuildSmokePuffSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "MB_CampaignSmokePuffTex";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            float half = (size - 1) * 0.5f;
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float dy = (y - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - dist);
                    a = a * a * (3f - 2f * a);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            Sprite sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            sp.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return sp;
        }

        private static float SignedDistanceToPolygon(Vector2 p, Vector2[] v)
        {
            int n = v.Length;
            float d = Vector2.Dot(p - v[0], p - v[0]);
            float s = 1f;
            for (int i = 0, j = n - 1; i < n; j = i, i++)
            {
                Vector2 e = v[j] - v[i];
                Vector2 w = p - v[i];
                float proj = Mathf.Clamp01(Vector2.Dot(w, e) / Mathf.Max(0.00001f, Vector2.Dot(e, e)));
                Vector2 b = w - e * proj;
                d = Mathf.Min(d, Vector2.Dot(b, b));

                bool c1 = p.y >= v[i].y;
                bool c2 = p.y < v[j].y;
                bool c3 = e.x * w.y > e.y * w.x;
                if ((c1 && c2 && c3) || (!c1 && !c2 && !c3))
                    s = -s;
            }
            return s * Mathf.Sqrt(d);
        }

        // --- Procedural 44.1 kHz Arcade Fanfare & Defeat AudioClips ---

        private static AudioClip BuildVictoryFanfare(bool grandFinale)
        {
            const int sr = 44100;
            float duration = grandFinale ? 2.35f : 1.70f;
            int totalSamples = Mathf.CeilToInt(sr * duration);
            float[] samples = new float[totalSamples];

            // Note frequencies (Hz): C5=523.25, D5=587.33, E5=659.25, G5=783.99, A5=880.0, B5=987.77, C6=1046.50, E6=1318.51, G6=1567.98
            if (!grandFinale)
            {
                // Punchy arcade fanfare: C5 - E5 - G5 - C6!! + warm major chord swell + sparkle bell tail
                AddBrassNote(samples, sr, 0.00f, 0.14f, 523.25f, 0.28f);
                AddBrassNote(samples, sr, 0.12f, 0.14f, 659.25f, 0.30f);
                AddBrassNote(samples, sr, 0.24f, 0.14f, 783.99f, 0.32f);
                AddBrassNote(samples, sr, 0.36f, 0.11f, 659.25f, 0.24f);
                AddBrassNote(samples, sr, 0.46f, 1.05f, 1046.50f, 0.36f); // Heroic C6 hold!
                // Triumphant warm harmony chord underneath final hold
                AddBrassNote(samples, sr, 0.46f, 1.05f, 523.25f, 0.16f);
                AddBrassNote(samples, sr, 0.46f, 1.05f, 659.25f, 0.16f);
                AddBrassNote(samples, sr, 0.46f, 1.05f, 783.99f, 0.18f);
                // Shimmering celebration sparkle chimes
                AddBellChime(samples, sr, 0.56f, 0.42f, 1318.51f, 0.18f);
                AddBellChime(samples, sr, 0.72f, 0.48f, 1567.98f, 0.18f);
                AddBellChime(samples, sr, 0.90f, 0.65f, 2093.00f, 0.16f);
            }
            else
            {
                // Royal Campaign Complete fanfare!
                AddBrassNote(samples, sr, 0.00f, 0.15f, 392.00f, 0.24f); // G4
                AddBrassNote(samples, sr, 0.13f, 0.15f, 523.25f, 0.28f); // C5
                AddBrassNote(samples, sr, 0.26f, 0.15f, 659.25f, 0.30f); // E5
                AddBrassNote(samples, sr, 0.39f, 0.18f, 783.99f, 0.34f); // G5
                AddBrassNote(samples, sr, 0.56f, 0.14f, 659.25f, 0.26f); // E5
                AddBrassNote(samples, sr, 0.68f, 0.16f, 783.99f, 0.32f); // G5
                AddBrassNote(samples, sr, 0.84f, 1.35f, 1046.50f, 0.36f); // C6!
                AddBrassNote(samples, sr, 0.84f, 1.35f, 659.25f, 0.18f);
                AddBrassNote(samples, sr, 0.84f, 1.35f, 783.99f, 0.18f);
                AddBrassNote(samples, sr, 0.84f, 1.35f, 1318.51f, 0.20f);
                // Cascading victory bells
                AddBellChime(samples, sr, 0.96f, 0.50f, 1567.98f, 0.18f);
                AddBellChime(samples, sr, 1.12f, 0.55f, 2093.00f, 0.18f);
                AddBellChime(samples, sr, 1.28f, 0.72f, 2637.02f, 0.15f);
            }

            // Crisp confetti cannon pop at t=0.08s
            AddPopBurst(samples, sr, 0.08f, 0.07f, 0.16f);
            NormalizePeak(samples, 0.88f);

            AudioClip clip = AudioClip.Create(grandFinale ? "MB_CampaignGrandVictory" : "MB_CampaignVictory", totalSamples, 1, sr, false);
            clip.hideFlags = HideFlags.DontUnloadUnusedAsset;
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip BuildDefeatTrombone()
        {
            const int sr = 44100;
            float duration = 1.48f;
            int totalSamples = Mathf.CeilToInt(sr * duration);
            float[] samples = new float[totalSamples];

            // Punchy cartoon impact thud right as the Level Failed card slams in!
            int thudLen = Mathf.Min(totalSamples, Mathf.RoundToInt(sr * 0.16f));
            for (int i = 0; i < thudLen; i++)
            {
                float t = (float)i / sr;
                float env = Mathf.Exp(-t * 22f);
                float freq = Mathf.Lerp(145f, 44f, t / 0.16f);
                samples[i] += Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.52f;
            }

            // Iconic comical descending arcade "Wah - Wah - Wah - Waaaah" brass trombone!
            AddTromboneSlideNote(samples, sr, 0.12f, 0.24f, 311.13f, 304.0f, 0.30f, vibrato: false); // Eb4
            AddTromboneSlideNote(samples, sr, 0.38f, 0.24f, 293.66f, 287.0f, 0.30f, vibrato: false); // D4
            AddTromboneSlideNote(samples, sr, 0.64f, 0.24f, 277.18f, 270.0f, 0.30f, vibrato: false); // Db4
            AddTromboneSlideNote(samples, sr, 0.90f, 0.54f, 261.63f, 232.0f, 0.36f, vibrato: true);  // C4 -> comical droop!

            NormalizePeak(samples, 0.86f);
            AudioClip clip = AudioClip.Create("MB_CampaignDefeatTrombone", totalSamples, 1, sr, false);
            clip.hideFlags = HideFlags.DontUnloadUnusedAsset;
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip BuildStarPop()
        {
            const int sr = 44100;
            int len = Mathf.RoundToInt(sr * 0.22f);
            float[] samples = new float[len];
            for (int i = 0; i < len; i++)
            {
                float t = (float)i / sr;
                float p = t / 0.22f;
                float env = Mathf.Sin(Mathf.Min(1f, t / 0.012f) * Mathf.PI * 0.5f) * Mathf.Exp(-t * 14f);
                float f = Mathf.Lerp(680f, 1180f, Mathf.Clamp01(p * 2.2f));
                float s = Mathf.Sin(2f * Mathf.PI * f * t) * 0.65f
                        + Mathf.Sin(2f * Mathf.PI * (f * 2f) * t) * 0.22f;
                samples[i] = s * env * 0.72f;
            }
            AudioClip clip = AudioClip.Create("MB_CampaignStarPop", len, 1, sr, false);
            clip.hideFlags = HideFlags.DontUnloadUnusedAsset;
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip BuildEquipChime()
        {
            const int sr = 44100;
            int len = Mathf.RoundToInt(sr * 0.42f);
            float[] samples = new float[len];
            AddBellChime(samples, sr, 0.00f, 0.22f, 880.0f, 0.42f);
            AddBellChime(samples, sr, 0.09f, 0.32f, 1318.51f, 0.48f);
            NormalizePeak(samples, 0.82f);
            AudioClip clip = AudioClip.Create("MB_CampaignEquipChime", len, 1, sr, false);
            clip.hideFlags = HideFlags.DontUnloadUnusedAsset;
            clip.SetData(samples, 0);
            return clip;
        }

        private static void AddBrassNote(float[] buf, int sr, float startSec, float durSec, float freq, float amp)
        {
            int s0 = Mathf.Clamp(Mathf.RoundToInt(startSec * sr), 0, buf.Length);
            int len = Mathf.RoundToInt(durSec * sr);
            int s1 = Mathf.Min(buf.Length, s0 + len);
            float phase = 0f;
            for (int i = s0; i < s1; i++)
            {
                float t = (float)(i - s0) / sr;
                float attack = Mathf.Clamp01(t / 0.018f);
                float release = Mathf.Clamp01((durSec - t) / Mathf.Min(0.18f, durSec * 0.45f));
                float decay = 0.72f + 0.28f * Mathf.Exp(-t * 5.5f);
                float env = attack * release * decay;

                float vib = t > 0.22f ? Mathf.Sin(2f * Mathf.PI * 5.8f * t) * 0.006f : 0f;
                phase += (2f * Mathf.PI * freq * (1f + vib)) / sr;

                // Warm cartoon horn harmonics
                float w = Mathf.Sin(phase) * 0.55f
                        + Mathf.Sin(phase * 2f) * 0.26f
                        + Mathf.Sin(phase * 3f) * 0.12f
                        + Mathf.Sin(phase * 4f) * 0.05f;
                buf[i] += w * env * amp;
            }
        }

        private static void AddTromboneSlideNote(float[] buf, int sr, float startSec, float durSec, float fStart, float fEnd, float amp, bool vibrato)
        {
            int s0 = Mathf.Clamp(Mathf.RoundToInt(startSec * sr), 0, buf.Length);
            int len = Mathf.RoundToInt(durSec * sr);
            int s1 = Mathf.Min(buf.Length, s0 + len);
            float phase = 0f;
            for (int i = s0; i < s1; i++)
            {
                float t = (float)(i - s0) / sr;
                float u = Mathf.Clamp01(t / Mathf.Max(0.01f, durSec));
                float attack = Mathf.Clamp01(t / 0.025f);
                float release = Mathf.Clamp01((durSec - t) / Mathf.Min(0.12f, durSec * 0.35f));
                float env = attack * release;

                float f = Mathf.Lerp(fStart, fEnd, u * u);
                if (vibrato && t > 0.08f)
                    f *= 1f + Mathf.Sin(2f * Mathf.PI * 6.5f * t) * 0.028f;

                phase += (2f * Mathf.PI * f) / sr;
                // Reedy nasal cartoon trombone timbre
                float w = Mathf.Sin(phase) * 0.42f
                        + Mathf.Sin(phase * 2f) * 0.30f
                        + Mathf.Sin(phase * 3f) * 0.18f
                        + Mathf.Sin(phase * 4f) * 0.10f;
                buf[i] += w * env * amp;
            }
        }

        private static void AddBellChime(float[] buf, int sr, float startSec, float durSec, float freq, float amp)
        {
            int s0 = Mathf.Clamp(Mathf.RoundToInt(startSec * sr), 0, buf.Length);
            int len = Mathf.RoundToInt(durSec * sr);
            int s1 = Mathf.Min(buf.Length, s0 + len);
            for (int i = s0; i < s1; i++)
            {
                float t = (float)(i - s0) / sr;
                float attack = Mathf.Clamp01(t / 0.005f);
                float env = attack * Mathf.Exp(-t * 7.5f);
                float w = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.70f
                        + Mathf.Sin(2f * Mathf.PI * (freq * 2.0f) * t) * 0.22f
                        + Mathf.Sin(2f * Mathf.PI * (freq * 3.0f) * t) * 0.08f;
                buf[i] += w * env * amp;
            }
        }

        private static void AddPopBurst(float[] buf, int sr, float startSec, float durSec, float amp)
        {
            int s0 = Mathf.Clamp(Mathf.RoundToInt(startSec * sr), 0, buf.Length);
            int len = Mathf.RoundToInt(durSec * sr);
            int s1 = Mathf.Min(buf.Length, s0 + len);
            uint seed = 0x5EEDBEEFu;
            for (int i = s0; i < s1; i++)
            {
                float t = (float)(i - s0) / sr;
                seed = seed * 1664525u + 1013904223u;
                float noise = ((seed & 0xFFFFu) / 32768f) - 1f;
                float env = Mathf.Exp(-t * 52f);
                buf[i] += noise * env * amp;
            }
        }

        private static void NormalizePeak(float[] buf, float maxPeak)
        {
            float peak = 0.0001f;
            for (int i = 0; i < buf.Length; i++)
            {
                float a = Mathf.Abs(buf[i]);
                if (a > peak) peak = a;
            }
            if (peak > maxPeak)
            {
                float scale = maxPeak / peak;
                for (int i = 0; i < buf.Length; i++)
                    buf[i] *= scale;
            }
        }
    }

    /// <summary>
    /// F-077: Drives all unscaled-time (Time.timeScale == 0 safe!) spring pop-in animations, rotating
    /// comic sunburst rays, confetti cannons, 3 staggered victory stars + chime pops, glowing hat
    /// reward plaque, or dramatic defeat card slam-shake, scrolling hazard stripes, and rising cartoon
    /// wreck smoke & sparks.
    /// </summary>
    public class CampaignResultPopupAnimator : MonoBehaviour
    {
        private struct ParticleItem
        {
            public RectTransform Rect;
            public Image Img;
            public Vector2 Pos;
            public Vector2 Vel;
            public float Gravity;
            public float Drag;
            public float Angle;
            public float AngularVel;
            public float FlipPhase;
            public float FlipSpeed;
            public float BaseScale;
            public float MaxAlpha;
            public float Age;
            public float Lifetime;
        }

        private bool _victory;
        private bool _grandFinale;
        private float _elapsed;

        private Image _backdropImg;
        private Color _backdropTargetCol;
        private Image _flashOverlayImg;
        private RectTransform _cardRect;
        private RectTransform _ribbonRect;
        private RectTransform _sunburstRect;
        private RectTransform _emblemRect;
        private RectTransform _rewardPlaqueRect;
        private Image _rewardGlowImg;
        private RectTransform _primaryBtnRect;
        private RectTransform _hazardTopRect;
        private RectTransform _hazardBotRect;

        private readonly List<RectTransform> _starRects = new List<RectTransform>();
        private readonly List<bool> _starPopped = new List<bool>();
        private readonly List<ParticleItem> _particles = new List<ParticleItem>();

        private AudioSource _audioSource;
        private Vector2 _cardRestPos;
        private Vector2 _ribbonRestPos;
        private float _emblemRestTilt;

        public void Initialize(
            bool victory,
            bool grandFinale,
            Image backdropImg,
            Image flashOverlayImg,
            RectTransform cardRect,
            RectTransform ribbonRect,
            RectTransform sunburstRect,
            RectTransform emblemRect,
            RectTransform rewardPlaqueRect,
            Image rewardGlowImg,
            RectTransform primaryBtnRect,
            List<RectTransform> starRects,
            RectTransform particleLayer,
            RectTransform hazardTopRect,
            RectTransform hazardBotRect)
        {
            _victory = victory;
            _grandFinale = grandFinale;
            _elapsed = 0f;

            _backdropImg = backdropImg;
            _backdropTargetCol = backdropImg != null ? backdropImg.color : new Color(0.03f, 0.04f, 0.10f, 0.85f);
            _flashOverlayImg = flashOverlayImg;
            _cardRect = cardRect;
            _ribbonRect = ribbonRect;
            _sunburstRect = sunburstRect;
            _emblemRect = emblemRect;
            _rewardPlaqueRect = rewardPlaqueRect;
            _rewardGlowImg = rewardGlowImg;
            _primaryBtnRect = primaryBtnRect;
            _hazardTopRect = hazardTopRect;
            _hazardBotRect = hazardBotRect;

            if (_cardRect != null)
            {
                _cardRestPos = _cardRect.anchoredPosition;
                _cardRect.localScale = Vector3.one * 0.25f;
            }
            if (_ribbonRect != null)
            {
                _ribbonRestPos = _ribbonRect.anchoredPosition;
                _ribbonRect.localScale = Vector3.zero;
            }
            if (_emblemRect != null)
            {
                _emblemRestTilt = victory ? 0f : -7.5f;
                _emblemRect.localScale = Vector3.zero;
            }
            if (_rewardPlaqueRect != null)
                _rewardPlaqueRect.localScale = Vector3.zero;

            _starRects.Clear();
            _starPopped.Clear();
            if (starRects != null)
            {
                for (int i = 0; i < starRects.Count; i++)
                {
                    if (starRects[i] == null) continue;
                    starRects[i].localScale = Vector3.zero;
                    _starRects.Add(starRects[i]);
                    _starPopped.Add(false);
                }
            }

            if (_backdropImg != null)
                _backdropImg.color = new Color(_backdropTargetCol.r, _backdropTargetCol.g, _backdropTargetCol.b, 0f);

            // AudioSource configured to play cleanly even while Time.timeScale == 0 and routed to SFX mixer (F-086)!
            _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.ignoreListenerPause = true;
            AudioManager.ConfigureExternalSfxSource(_audioSource, 0.24f);

            if (particleLayer != null)
            {
                if (_victory) SpawnConfettiBurst(particleLayer, _grandFinale ? 64 : 50);
                else SpawnDefeatSmokeAndSparks(particleLayer, 26);
            }

            PlayMainStinger();
        }

        public void PlayEquipChime()
        {
            if (_audioSource != null && CampaignResultAssets.EquipChimeClip != null)
                _audioSource.PlayOneShot(CampaignResultAssets.EquipChimeClip, 0.85f);
        }

        private void PlayMainStinger()
        {
            if (_audioSource == null) return;
            AudioClip clip = _victory
                ? (_grandFinale ? CampaignResultAssets.GrandVictoryFanfareClip : CampaignResultAssets.VictoryFanfareClip)
                : CampaignResultAssets.DefeatTromboneClip;
            if (clip != null)
                _audioSource.PlayOneShot(clip, 1.0f);
        }

        private void SpawnConfettiBurst(RectTransform layer, int count)
        {
            Color[] palette =
            {
                new Color(1.00f, 0.83f, 0.16f, 1f), // SunGold
                new Color(1.00f, 0.36f, 0.16f, 1f), // HotOrange
                new Color(0.16f, 0.84f, 0.45f, 1f), // Emerald
                new Color(0.18f, 0.62f, 1.00f, 1f), // ArcadeBlue
                new Color(0.98f, 0.32f, 0.66f, 1f), // HotPink
                new Color(0.66f, 0.34f, 0.98f, 1f), // RoyalPurple
                new Color(1.00f, 0.98f, 0.90f, 1f), // CreamWhite
            };

            Sprite confettiSpr = CampaignResultAssets.ConfettiSprite;
            Sprite starSpr = CampaignResultAssets.StarSprite;

            for (int i = 0; i < count; i++)
            {
                bool isMiniStar = (i % 5 == 0);
                GameObject go = new GameObject($"Confetti_{i}");
                go.transform.SetParent(layer, false);
                RectTransform rt = go.AddComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = isMiniStar ? new Vector2(22f, 22f) : new Vector2(22f, 11f);

                Image img = go.AddComponent<Image>();
                img.sprite = isMiniStar ? starSpr : confettiSpr;
                img.color = palette[i % palette.Length];
                img.raycastTarget = false;

                // Launch from left & right celebratory cannons near the card corners
                float side = (i % 2 == 0) ? -1f : 1f;
                Vector2 startPos = new Vector2(side * Random.Range(260f, 440f), Random.Range(-140f, 80f));
                Vector2 vel = new Vector2(
                    side * Random.Range(140f, 520f) + Random.Range(-180f, 180f),
                    Random.Range(420f, 940f));

                rt.anchoredPosition = startPos;
                _particles.Add(new ParticleItem
                {
                    Rect = rt,
                    Img = img,
                    Pos = startPos,
                    Vel = vel,
                    Gravity = -760f,
                    Drag = 0.82f,
                    Angle = Random.Range(0f, 360f),
                    AngularVel = Random.Range(-360f, 360f),
                    FlipPhase = Random.Range(0f, Mathf.PI * 2f),
                    FlipSpeed = Random.Range(5f, 12f),
                    BaseScale = Random.Range(0.75f, 1.35f),
                    MaxAlpha = 0.98f,
                    Age = 0f,
                    Lifetime = Random.Range(2.8f, 5.2f)
                });
            }
        }

        private void SpawnDefeatSmokeAndSparks(RectTransform layer, int count)
        {
            Sprite smokeSpr = CampaignResultAssets.SmokePuffSprite;
            Sprite starSpr = CampaignResultAssets.StarSprite;

            for (int i = 0; i < count; i++)
            {
                bool isSpark = (i % 3 == 0);
                GameObject go = new GameObject(isSpark ? $"DefeatSpark_{i}" : $"DefeatSmoke_{i}");
                go.transform.SetParent(layer, false);
                RectTransform rt = go.AddComponent<RectTransform>();
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                float sz = isSpark ? Random.Range(12f, 20f) : Random.Range(42f, 84f);
                rt.sizeDelta = new Vector2(sz, sz);

                Image img = go.AddComponent<Image>();
                img.sprite = isSpark ? starSpr : smokeSpr;
                img.color = isSpark
                    ? ((i % 2 == 0) ? new Color(1.00f, 0.45f, 0.14f, 0.92f) : new Color(1.00f, 0.80f, 0.20f, 0.92f))
                    : new Color(0.18f, 0.20f, 0.28f, 0.44f);
                img.raycastTarget = false;

                Vector2 startPos = new Vector2(Random.Range(-470f, 470f), Random.Range(-290f, 60f));
                Vector2 vel = isSpark
                    ? new Vector2(Random.Range(-220f, 220f), Random.Range(180f, 440f))
                    : new Vector2(Random.Range(-45f, 45f), Random.Range(55f, 135f));

                rt.anchoredPosition = startPos;
                _particles.Add(new ParticleItem
                {
                    Rect = rt,
                    Img = img,
                    Pos = startPos,
                    Vel = vel,
                    Gravity = isSpark ? -380f : 12f,
                    Drag = isSpark ? 0.5f : 0.2f,
                    Angle = Random.Range(0f, 360f),
                    AngularVel = isSpark ? Random.Range(-280f, 280f) : Random.Range(-35f, 35f),
                    FlipPhase = 0f,
                    FlipSpeed = 0f,
                    BaseScale = Random.Range(0.75f, 1.25f),
                    MaxAlpha = img.color.a,
                    Age = Random.Range(0f, 1.4f),
                    Lifetime = Random.Range(2.0f, 3.8f)
                });
            }
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (dt <= 0f) dt = 0.016f;
            _elapsed += dt;

            // 1. Backdrop fade-in + impact flash fade-out
            if (_backdropImg != null)
            {
                float bdAlpha = Mathf.Clamp01(_elapsed / 0.18f) * _backdropTargetCol.a;
                _backdropImg.color = new Color(_backdropTargetCol.r, _backdropTargetCol.g, _backdropTargetCol.b, bdAlpha);
            }
            if (_flashOverlayImg != null)
            {
                float flashT = Mathf.Clamp01(1f - _elapsed / (_victory ? 0.18f : 0.16f));
                Color c = _flashOverlayImg.color;
                _flashOverlayImg.color = new Color(c.r, c.g, c.b, flashT * flashT * (_victory ? 0.24f : 0.22f));
            }

            // 2. Rotating comic sunburst / spotlight rays behind card
            if (_sunburstRect != null)
            {
                float speed = _victory ? (_grandFinale ? 26f : 18f) : -10f;
                _sunburstRect.Rotate(0f, 0f, speed * dt);
                float rayScale = EaseOutBack(Mathf.Clamp01(_elapsed / 0.42f)) * (1f + Mathf.Sin(_elapsed * 2.2f) * 0.035f);
                _sunburstRect.localScale = Vector3.one * Mathf.Max(0.01f, rayScale);
            }

            // 3. Card pop-in (snappy arcade pop-in!)
            if (_cardRect != null)
            {
                if (_victory)
                {
                    float u = Mathf.Clamp01(_elapsed / 0.22f);
                    float s = EaseOutBack(u, 1.65f);
                    _cardRect.localScale = Vector3.one * s;
                    _cardRect.anchoredPosition = _cardRestPos;
                }
                else
                {
                    float slamU = Mathf.Clamp01(_elapsed / 0.16f);
                    float yDrop = (1f - slamU * slamU) * 90f;
                    float scaleS = Mathf.Lerp(1.12f, 1.0f, slamU);
                    float shakeX = 0f;
                    float shakeY = 0f;
                    if (_elapsed > 0.08f && _elapsed < 0.38f)
                    {
                        float st = _elapsed - 0.08f;
                        float decay = Mathf.Exp(-st * 10.5f);
                        shakeX = Mathf.Sin(st * 58f) * 14f * decay;
                        shakeY = Mathf.Cos(st * 44f) * 5f * decay;
                    }
                    _cardRect.localScale = Vector3.one * scaleS;
                    _cardRect.anchoredPosition = _cardRestPos + new Vector2(shakeX, yDrop + shakeY);
                }
            }

            // 4. Floating Header Ribbon drop-in
            if (_ribbonRect != null)
            {
                float u = Mathf.Clamp01((_elapsed - 0.03f) / 0.20f);
                float s = EaseOutBack(u, 1.75f);
                _ribbonRect.localScale = Vector3.one * s;
                _ribbonRect.anchoredPosition = _ribbonRestPos + new Vector2(0f, (1f - u) * 26f);
            }

            // 5. Staggered 3 Golden Victory Stars slam-in + rising pop chimes!
            for (int i = 0; i < _starRects.Count; i++)
            {
                float startAt = 0.10f + i * 0.08f;
                if (_elapsed >= startAt)
                {
                    if (!_starPopped[i])
                    {
                        _starPopped[i] = true;
                        if (_audioSource != null && CampaignResultAssets.StarPopClip != null)
                        {
                            _audioSource.pitch = 1.0f + i * 0.18f;
                            _audioSource.PlayOneShot(CampaignResultAssets.StarPopClip, 0.70f);
                            _audioSource.pitch = 1.0f;
                        }
                    }
                    float u = Mathf.Clamp01((_elapsed - startAt) / 0.20f);
                    float s = EaseOutBack(u, 2.0f);
                    float twinkle = 1f + Mathf.Sin(_elapsed * 3.6f + i * 1.4f) * 0.045f;
                    float baseMult = (i == 1) ? 1.18f : 0.96f; // Center star bigger & heroic!
                    _starRects[i].localScale = Vector3.one * (s * baseMult * twinkle);
                    float tilt = (i == 0 ? 10f : (i == 2 ? -10f : 0f)) + Mathf.Sin(_elapsed * 2.4f + i) * 3.2f;
                    _starRects[i].localRotation = Quaternion.Euler(0f, 0f, tilt);
                }
            }

            // 6. Comic Emblem (Defeat K.O.! / OUTRACED! slam or Victory Champion Badge)
            if (_emblemRect != null)
            {
                float startAt = _victory ? 0.14f : 0.08f;
                if (_elapsed >= startAt)
                {
                    float u = Mathf.Clamp01((_elapsed - startAt) / 0.20f);
                    float s = _victory ? EaseOutBack(u, 1.9f) : Mathf.Lerp(1.65f, 1.0f, EaseOutBack(u, 1.3f));
                    float wobble = Mathf.Sin(_elapsed * 3.1f) * (_victory ? 2.5f : 3.5f);
                    _emblemRect.localScale = Vector3.one * s;
                    _emblemRect.localRotation = Quaternion.Euler(0f, 0f, _emblemRestTilt + wobble);
                }
            }

            // 7. Hat Reward Showcase Plaque bounce + pulsing golden shimmer
            if (_rewardPlaqueRect != null && _elapsed >= 0.16f)
            {
                float u = Mathf.Clamp01((_elapsed - 0.16f) / 0.22f);
                _rewardPlaqueRect.localScale = Vector3.one * EaseOutBack(u, 1.6f);
            }
            if (_rewardGlowImg != null)
            {
                float pulse = 0.20f + 0.16f * (0.5f + 0.5f * Mathf.Sin(_elapsed * 4.2f));
                Color c = _rewardGlowImg.color;
                _rewardGlowImg.color = new Color(c.r, c.g, c.b, pulse);
            }

            // 8. Scrolling Hazard Caution Strips on Defeat card
            if (_hazardTopRect != null)
            {
                float x = Mathf.Repeat(_elapsed * 42f, 64f) - 32f;
                _hazardTopRect.anchoredPosition = new Vector2(x, _hazardTopRect.anchoredPosition.y);
            }
            if (_hazardBotRect != null)
            {
                float x = -Mathf.Repeat(_elapsed * 42f, 64f) + 32f;
                _hazardBotRect.anchoredPosition = new Vector2(x, _hazardBotRect.anchoredPosition.y);
            }

            // 9. Inviting CTA pulse on NEXT LEVEL / RETRY LEVEL button
            if (_primaryBtnRect != null && _elapsed > 0.65f)
            {
                float p = 1f + 0.036f * (0.5f + 0.5f * Mathf.Sin((_elapsed - 0.65f) * 4.5f));
                _primaryBtnRect.localScale = Vector3.one * p;
            }

            // 10. Live animated UI confetti / smoke & sparks
            UpdateParticles(dt);
        }

        private void UpdateParticles(float dt)
        {
            for (int i = 0; i < _particles.Count; i++)
            {
                ParticleItem p = _particles[i];
                if (p.Rect == null) continue;

                p.Age += dt;
                if (p.Age >= p.Lifetime)
                {
                    // Loop softly so the celebration / atmosphere stays alive indefinitely while popup is open
                    p.Age = 0f;
                    if (_victory)
                    {
                        p.Pos = new Vector2(Random.Range(-880f, 880f), Random.Range(520f, 680f));
                        p.Vel = new Vector2(Random.Range(-70f, 70f), Random.Range(-180f, -80f));
                    }
                    else
                    {
                        p.Pos = new Vector2(Random.Range(-460f, 460f), Random.Range(-280f, -120f));
                        p.Vel = new Vector2(Random.Range(-55f, 55f), Random.Range(70f, 190f));
                    }
                }

                p.Vel.y += p.Gravity * dt;
                p.Vel *= Mathf.Clamp01(1f - p.Drag * dt);
                p.Pos += p.Vel * dt;
                p.Angle += p.AngularVel * dt;
                p.FlipPhase += p.FlipSpeed * dt;

                p.Rect.anchoredPosition = p.Pos;
                p.Rect.localRotation = Quaternion.Euler(0f, 0f, p.Angle);
                float flipX = _victory ? Mathf.Lerp(0.28f, 1.0f, Mathf.Abs(Mathf.Cos(p.FlipPhase))) : 1f;
                p.Rect.localScale = new Vector3(p.BaseScale * flipX, p.BaseScale, 1f);

                if (p.Img != null)
                {
                    float fadeIn = Mathf.Clamp01(p.Age / 0.14f);
                    float fadeOut = Mathf.Clamp01((p.Lifetime - p.Age) / 0.55f);
                    Color c = p.Img.color;
                    p.Img.color = new Color(c.r, c.g, c.b, p.MaxAlpha * fadeIn * fadeOut);
                }

                _particles[i] = p;
            }
        }

        private static float EaseOutBack(float t, float overshoot = 1.70158f)
        {
            t = Mathf.Clamp01(t);
            float f = t - 1f;
            return 1f + (overshoot + 1f) * f * f * f + overshoot * f * f;
        }
    }

    /// <summary>
    /// F-151: Seamless DontDestroyOnLoad retro arcade stage-intro curtain that bridges Campaign level
    /// launches, retries, and Next Level transitions cleanly across the Lobby auto-setup hop so players
    /// never see a raw flashing Lobby screen between Campaign stages.
    /// </summary>
    public class CampaignTransitionCurtain : MonoBehaviour
    {
        private static CampaignTransitionCurtain _instance;

        private CanvasGroup _cg;
        private RectTransform _cardRt;
        private float _age;
        private bool _fadingOut;
        private float _fadeOutTimer;

        public static bool IsActive => _instance != null;

        public static void ShowForStage(int levelNumber)
        {
            if (Application.isBatchMode) return;

            if (_instance != null)
            {
                Destroy(_instance.gameObject);
                _instance = null;
            }

            GameObject go = new GameObject("CampaignTransitionCurtain");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<CampaignTransitionCurtain>();
            _instance.Build(levelNumber);
        }

        public static void FadeOutAndDestroy()
        {
            if (_instance == null) return;
            _instance._fadingOut = true;
            _instance._fadeOutTimer = 0f;
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        private void Build(int levelNumber)
        {
            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 120;
            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            _cg = gameObject.AddComponent<CanvasGroup>();
            _cg.blocksRaycasts = true;
            _cg.alpha = 1f;

            Image bg = gameObject.AddComponent<Image>();
            bg.color = MotorBrawl.Visuals.CartoonUITheme.NavyDeep;

            var def = MotorBrawl.Core.CampaignEngine.GetLevel(levelNumber);
            string lvLabel = MotorBrawl.Core.LocalizationManager.TranslateText("CAMPAIGN");
            string titleTr = MotorBrawl.Core.LocalizationManager.TranslateText(def.Title);
            string readyTr = MotorBrawl.Core.LocalizationManager.TranslateText("GET READY!");

            GameObject card = new GameObject("CurtainCard", typeof(RectTransform));
            card.transform.SetParent(transform, false);
            _cardRt = card.GetComponent<RectTransform>();
            _cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            _cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            _cardRt.pivot = new Vector2(0.5f, 0.5f);
            _cardRt.sizeDelta = new Vector2(760f, 224f);
            Image cBg = card.AddComponent<Image>();
            MotorBrawl.Visuals.CartoonUITheme.StyleComicBox(
                cBg,
                MotorBrawl.Visuals.CartoonUITheme.NavyPanel,
                pill: false,
                shadowOffsetY: -10f,
                addInkBorder: true,
                borderColor: MotorBrawl.Visuals.CartoonUITheme.SunGold);

            MotorBrawl.Visuals.CartoonUITheme.CreateComicText(
                "StageNum", card.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(24f, -64f), new Vector2(-24f, -18f),
                $"{lvLabel}  {def.LevelNumber} / {MotorBrawl.Core.CampaignEngine.TotalLevels}",
                26f, MotorBrawl.Visuals.CartoonUITheme.ArcadeBlue, TMPro.TextAlignmentOptions.Center, true, false);

            var titleTmp = MotorBrawl.Visuals.CartoonUITheme.CreateComicText(
                "StageTitle", card.transform,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(28f, -34f), new Vector2(-28f, 36f),
                titleTr.ToUpperInvariant(),
                52f, MotorBrawl.Visuals.CartoonUITheme.SunGold, TMPro.TextAlignmentOptions.Center, true, false);
            titleTmp.enableWordWrapping = false;
            titleTmp.enableAutoSizing = true;
            titleTmp.fontSizeMin = 28f;
            titleTmp.fontSizeMax = 52f;
            MotorBrawl.Visuals.CartoonUITheme.ApplyCrispTextOutline(titleTmp, 0.24f, MotorBrawl.Visuals.CartoonUITheme.InkNavy, true, 0.04f);

            MotorBrawl.Visuals.CartoonUITheme.CreateComicText(
                "ReadyLine", card.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(24f, 18f), new Vector2(-24f, 58f),
                readyTr,
                24f, MotorBrawl.Visuals.CartoonUITheme.CreamCard, TMPro.TextAlignmentOptions.Center, true, false);

            Transform border = card.transform.Find("MB_ComicBorder");
            if (border != null) border.SetAsLastSibling();
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            _age += dt;
            if (_age > 4.0f && !_fadingOut)
                _fadingOut = true;

            if (_cardRt != null)
            {
                float pop = Mathf.Lerp(0.92f, 1.0f, Mathf.Clamp01(_age / 0.16f));
                _cardRt.localScale = Vector3.one * pop;
            }

            if (_fadingOut)
            {
                _fadeOutTimer += dt;
                float t = Mathf.Clamp01(_fadeOutTimer / 0.26f);
                if (_cg != null)
                {
                    _cg.alpha = 1f - t * t;
                    _cg.blocksRaycasts = false;
                }
                if (t >= 1f)
                    Destroy(gameObject);
            }
        }
    }
}
