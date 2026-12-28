using System.Collections.Generic;
using UnityEngine;

namespace MotorBrawl.Audio
{
    /// <summary>
    /// F-111 / F-129 / F-132 / F-134 (features/gemini-2026-12-04): Complete cohesive 1998 PlayStation 1 street-funk /
    /// Lethal-League-style electro-breaks audio suite (zero MIDI feel, statically cached so ZERO AudioClip leaks ever occur):
    /// - 5 authentic stereo 32 kHz PlayStation 1 CD-DA tracks loaded from Resources/Audio/OST/Psx98/
    ///   (swung head-nodding boom-bap / electro-breaks drums, bouncy rubbery Moog/FM funk bass with spacious groove rests,
    ///    auto-wah clavinet, lush 90s Rhodes, Korg M1 piano, spaced funk-rock guitar stabs, Akai Orchestra Hits,
    ///    vinyl turntable scratches, formant hype vocal chops, gliding street-synth hooks, stereo SPU reverb & ping-pong delay):
    ///   * Psx98_MainMenu_OST ("Sunset Bounce '98", 112 BPM, Dm Laid-Back Boom-Bap Street Anthem)
    ///   * Psx98_Lobby_OST    ("Garage Chill-Funk '98", 106 BPM, Cm Smooth Swung Hip-Hop/Breaks)
    ///   * InGameMusic_OST    (3 distinct randomized head-nodding gameplay grooves, never repeating back-to-back):
    ///       - Psx98_InGame_OST_1 ("Headbanger Break '98", 118 BPM, Em Electro-Breaks + Auto-Wah Clav + Glide Lead)
    ///       - Psx98_InGame_OST_2 ("Street Funk Brawl '98", 124 BPM, Am Big-Beat Funk + Spaced Rock Guitar + Scratches)
    ///       - Psx98_InGame_OST_3 ("Cyber Groove '98", 128 BPM, Gm Upbeat Electro-Funk + Korg M1 Piano)
    /// - Complete remade 1998 PS1 arcade SFX library covering every Play_SFX key in MotorBrawl.
    /// </summary>
    public static class PsxRetroAudioSynthesizer
    {
        private const int SampleRate = 22050;
        public const int GameplayTrackVariantCount = 3;
        public const string PodiumTrackKey = "Psx98_Podium_OST";
        public const string ScrapFrenzyTrackKey = "Psx98_ScrapFrenzy_OST";
        private static readonly Dictionary<string, AudioClip> TrackCache = new Dictionary<string, AudioClip>(System.StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, AudioClip> SfxCache = new Dictionary<string, AudioClip>(System.StringComparer.OrdinalIgnoreCase);
        private static int _lastGameplayVariant = -1;

        public static int LastGameplayVariantIndex => _lastGameplayVariant;

        private static AudioClip LoadStudioPsxTrack(string key)
        {
            AudioClip studio = Resources.Load<AudioClip>("Audio/OST/Psx98/" + key);
            if (studio != null)
                return studio;
            return null;
        }

        public static bool TryGetGameplayTrackVariant(int variantIndex, out AudioClip clip)
        {
            int idx = ((variantIndex % GameplayTrackVariantCount) + GameplayTrackVariantCount) % GameplayTrackVariantCount;
            string key = $"Psx98_InGame_OST_{idx + 1}";
            if (TrackCache.TryGetValue(key, out AudioClip cached) && cached != null)
            {
                clip = cached;
                return true;
            }

            clip = LoadStudioPsxTrack(key);
            if (clip == null)
            {
                switch (idx)
                {
                    case 0:
                        clip = BuildInGameTurboRushVariant1(key);
                        break;
                    case 1:
                        clip = BuildInGameNitroRiotVariant2(key);
                        break;
                    default:
                        clip = BuildInGameOverdriveBrawlVariant3(key);
                        break;
                }
            }

            if (clip != null)
                TrackCache[key] = clip;
            return clip != null;
        }

        public static bool TryGetRetroTrack(string ostName, out AudioClip clip)
        {
            clip = null;
            if (string.IsNullOrEmpty(ostName)) return false;

            if (ostName.IndexOf("Frenzy", System.StringComparison.OrdinalIgnoreCase) >= 0
                || ostName.IndexOf("ScrapFrenzy", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                if (TrackCache.TryGetValue(ScrapFrenzyTrackKey, out AudioClip cachedFrenzy) && cachedFrenzy != null)
                {
                    clip = cachedFrenzy;
                    return true;
                }

                clip = LoadStudioPsxTrack(ScrapFrenzyTrackKey);
                if (clip == null)
                    clip = BuildInGameOverdriveBrawlVariant3(ScrapFrenzyTrackKey);

                if (clip != null)
                    TrackCache[ScrapFrenzyTrackKey] = clip;
                return clip != null;
            }

            if (ostName.IndexOf("Podium", System.StringComparison.OrdinalIgnoreCase) >= 0
                || ostName.IndexOf("Cup", System.StringComparison.OrdinalIgnoreCase) >= 0
                || ostName.IndexOf("Ceremony", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                if (TrackCache.TryGetValue(PodiumTrackKey, out AudioClip cachedPodium) && cachedPodium != null)
                {
                    clip = cachedPodium;
                    return true;
                }

                clip = LoadStudioPsxTrack(PodiumTrackKey);
                if (clip == null)
                    clip = BuildMainMenuSunsetTrack(PodiumTrackKey);

                if (clip != null)
                    TrackCache[PodiumTrackKey] = clip;
                return clip != null;
            }

            if (ostName.IndexOf("InGame", System.StringComparison.OrdinalIgnoreCase) >= 0
                || ostName.IndexOf("Arena", System.StringComparison.OrdinalIgnoreCase) >= 0
                || ostName.IndexOf("Race", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                int chosen;
                if (_lastGameplayVariant >= 0 && GameplayTrackVariantCount > 1)
                {
                    int offset = Random.Range(1, GameplayTrackVariantCount);
                    chosen = (_lastGameplayVariant + offset) % GameplayTrackVariantCount;
                }
                else
                {
                    chosen = Random.Range(0, GameplayTrackVariantCount);
                }
                _lastGameplayVariant = chosen;
                return TryGetGameplayTrackVariant(chosen, out clip);
            }

            string key = ostName.IndexOf("MainMenu", System.StringComparison.OrdinalIgnoreCase) >= 0
                ? "Psx98_MainMenu_OST"
                : "Psx98_Lobby_OST";

            if (TrackCache.TryGetValue(key, out AudioClip cached) && cached != null)
            {
                clip = cached;
                return true;
            }

            clip = LoadStudioPsxTrack(key);
            if (clip == null)
            {
                clip = key == "Psx98_MainMenu_OST"
                    ? BuildMainMenuSunsetTrack(key)
                    : BuildLobbyGarageFunkTrack(key);
            }

            if (clip != null)
                TrackCache[key] = clip;
            return clip != null;
        }

        public static bool TryGetRetroSfx(string sfxName, out AudioClip clip, out float baseVolume, out float defaultPitch)
        {
            clip = null;
            baseVolume = 0.16f;
            defaultPitch = 1.0f;
            if (string.IsNullOrEmpty(sfxName)) return false;

            string low = sfxName.ToLowerInvariant();
            string key;

            if (low.Contains("explod") || low.Contains("bomb") || low.Contains("boom"))
            {
                key = "Psx98_Explosion_SFX";
                baseVolume = 0.24f;
            }
            else if (low.Contains("hitcar") || low == "hit_sfx" || low.Contains("crash"))
            {
                key = "Psx98_CarHit_SFX";
                baseVolume = 0.21f;
            }
            else if (low.Contains("boost") || low.Contains("turbo"))
            {
                key = "Psx98_Boost_SFX";
                baseVolume = 0.21f;
            }
            else if (low.Contains("countdownend"))
            {
                key = "Psx98_CountdownGo_SFX";
                baseVolume = 0.22f;
            }
            else if (low.Contains("countdown"))
            {
                key = "Psx98_CountdownBeep_SFX";
                baseVolume = 0.18f;
            }
            else if (low.Contains("ignition") || low.Contains("engine"))
            {
                key = low.Contains("2") ? "Psx98_Ignition2_SFX" : "Psx98_Ignition1_SFX";
                baseVolume = 0.20f;
            }
            else if (low.Contains("jumpspring"))
            {
                key = "Psx98_JumpSpring_SFX";
                baseVolume = 0.18f;
            }
            else if (low.Contains("jumpfall"))
            {
                key = "Psx98_JumpFall_SFX";
                baseVolume = 0.20f;
            }
            else if (low.Contains("modifierbox") || low.Contains("coin"))
            {
                key = "Psx98_CratePickup_SFX";
                baseVolume = 0.18f;
            }
            else if (low.Contains("oil"))
            {
                key = "Psx98_OilSplat_SFX";
                baseVolume = 0.16f;
            }
            else if (low.Contains("paint"))
            {
                key = "Psx98_PaintSpray_SFX";
                baseVolume = 0.16f;
            }
            else if (low.Contains("plunger_arrived"))
            {
                key = "Psx98_PlungerLatch_SFX";
                baseVolume = 0.16f;
            }
            else if (low.Contains("plunger"))
            {
                key = "Psx98_PlungerPop_SFX";
                baseVolume = 0.18f;
            }
            else if (low.Contains("umbrella"))
            {
                key = "Psx98_UmbrellaWhoosh_SFX";
                baseVolume = 0.16f;
            }
            else if (low.Contains("eliminated"))
            {
                key = "Psx98_PlayerKO_SFX";
                baseVolume = 0.22f;
            }
            else if (low.Contains("respawn"))
            {
                key = "Psx98_RespawnWarp_SFX";
                baseVolume = 0.17f;
            }
            else if (low.Contains("fall"))
            {
                key = "Psx98_FallWhistle_SFX";
                baseVolume = 0.18f;
            }
            else if (low.Contains("changecarcolor"))
            {
                key = "Psx98_ColorSpray_SFX";
                baseVolume = 0.15f;
                if (low.Contains("2")) defaultPitch = 1.12f;
                else if (low.Contains("3")) defaultPitch = 1.24f;
                else if (low.Contains("4")) defaultPitch = 1.38f;
            }
            else if (low.Contains("hover"))
            {
                key = "Psx98_UiHover_SFX";
                baseVolume = 0.09f;
            }
            else if (low.Contains("click"))
            {
                key = "Psx98_UiClick_SFX";
                baseVolume = 0.14f;
            }
            else if (low.Contains("bird"))
            {
                key = "Psx98_CoastalGull_SFX";
                baseVolume = 0.10f;
            }
            else
            {
                key = "Psx98_GenericBlip_SFX";
                baseVolume = 0.14f;
            }

            if (SfxCache.TryGetValue(key, out AudioClip cached) && cached != null)
            {
                clip = cached;
                return true;
            }

            clip = BuildSfxClip(key);
            if (clip != null)
                SfxCache[key] = clip;
            return clip != null;
        }

        // =========================================================================
        // SYNTHESIS PRIMITIVES (Authentic 1998 PlayStation 1 SPU Character)
        // =========================================================================

        private static float MidiToHz(int midi) => 440f * Mathf.Pow(2f, (midi - 69) / 12f);

        private static float HashNoise(int n)
        {
            uint x = (uint)(n * 747796405 + 2891336453);
            x = ((x >> ((int)((x >> 28) + 4))) ^ x) * 277803737u;
            x = (x >> 22) ^ x;
            return (x / (float)uint.MaxValue) * 2f - 1f;
        }

        private static float Saw(float phase) => 2f * (phase - Mathf.Floor(phase + 0.5f));
        private static float Square(float phase, float duty = 0.5f) => (phase - Mathf.Floor(phase)) < duty ? 1f : -1f;
        private static float Tri(float phase) => 1f - 4f * Mathf.Abs(Mathf.Round(phase - 0.25f) - (phase - 0.25f));

        private static AudioClip FinalizePsxClip(string name, float[] data, float drive = 1.35f, float sPuBits = 1024f)
        {
            int n = data.Length;
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                // Gentle PS1 SPU warm low-pass rolloff + punchy saturation + 11-bit crunch
                lp += (data[i] - lp) * 0.62f;
                float s = Mathf.Clamp((float)System.Math.Tanh(lp * drive), -0.96f, 0.96f);
                data[i] = Mathf.Round(s * sPuBits) / sPuBits;
            }
            AudioClip clip = AudioClip.Create(name, n, 1, SampleRate, false);
            clip.hideFlags = HideFlags.HideAndDontSave;
            clip.SetData(data, 0);
            return clip;
        }

        // =========================================================================
        // 1. MAIN MENU OST — "PSX '98 Sunset Ignition" (146 BPM, high-energy 8-bar D minor arcade anthem)
        // =========================================================================
        private static AudioClip BuildMainMenuSunsetTrack(string clipName)
        {
            const float bpm = 146f;
            const int totalSteps = 128; // 8 bars x 16 sixteenth steps
            float stepSec = 60f / bpm / 4f;
            int totalSamples = Mathf.RoundToInt(totalSteps * stepSec * SampleRate);
            float[] data = new float[totalSamples];

            // Iconic 1998 sunset street-racer lead hook (D minor -> Bb -> C -> A7)
            int[] lead =
            {
                74, 0, 77, 0, 81, 0, 79, 77,  74, 0, 72, 74, 77, 0, 0, 0,
                70, 0, 74, 0, 77, 0, 79, 77,  72, 0, 76, 0, 79, 0, 81, 0,
                86, 0, 84, 81, 79, 0, 77, 0,  74, 0, 77, 79, 81, 0, 0, 0,
                82, 0, 81, 79, 77, 0, 76, 74, 76, 0, 79, 0, 81, 0, 0, 0,

                74, 74, 77, 0, 81, 0, 84, 81, 79, 0, 77, 74, 72, 0, 74, 0,
                70, 0, 77, 0, 82, 0, 81, 77,  79, 0, 76, 72, 79, 0, 84, 0,
                86, 0, 86, 84, 81, 0, 79, 77, 81, 0, 79, 77, 74, 0, 72, 0,
                74, 0, 77, 0, 79, 81, 79, 77, 74, 0, 0, 0, 72, 0, 74, 0
            };

            // Punchy octave FM slap-bass roots per half-bar (16 entries -> 8 steps each)
            int[] bassRoots =
            {
                38, 38, 34, 36,  38, 38, 34, 33,
                38, 41, 34, 36,  38, 34, 36, 33
            };

            // Sunset brass chord roots (D minor, Bb major, C major, A minor/7)
            int[,] chords =
            {
                { 50, 53, 57 }, { 50, 53, 57 }, { 46, 50, 53 }, { 48, 52, 55 },
                { 50, 53, 57 }, { 50, 53, 57 }, { 46, 50, 53 }, { 45, 49, 52 }
            };

            float leadPhase = 0f, leadPhase2 = 0f, bassPhase = 0f;
            float chPhase0 = 0f, chPhase1 = 0f, chPhase2 = 0f;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = i / (float)SampleRate;
                int step = Mathf.Min(totalSteps - 1, (int)(t / stepSec));
                float stepT = (t - step * stepSec) / stepSec;
                int stepInBar = step & 15;
                int bar = step >> 4;
                int halfBar = step >> 3;

                float mix = 0f;

                // 1. Punchy 90s breakbeat drums (kick, crisp snare, 16th hi-hat)
                bool isKick = stepInBar == 0 || stepInBar == 3 || stepInBar == 8 || stepInBar == 10 || (bar % 2 == 1 && stepInBar == 14);
                if (isKick && stepT < 0.85f)
                {
                    float kt = stepT * stepSec;
                    float kFreq = 128f * Mathf.Exp(-kt * 28f) + 38f;
                    mix += Mathf.Sin(2f * Mathf.PI * kFreq * kt) * Mathf.Exp(-kt * 16f) * 0.44f;
                }
                bool isSnare = stepInBar == 4 || stepInBar == 12 || (bar == 7 && stepInBar == 15);
                if (isSnare && stepT < 0.85f)
                {
                    float st = stepT * stepSec;
                    float sBody = Mathf.Sin(2f * Mathf.PI * 195f * st) * Mathf.Exp(-st * 24f);
                    float sNoise = HashNoise(i) * Mathf.Exp(-st * 19f);
                    mix += (sBody * 0.20f + sNoise * 0.28f);
                }
                if ((stepInBar & 1) == 0 || stepInBar == 7 || stepInBar == 15)
                {
                    float ht = stepT * stepSec;
                    mix += HashNoise(i + 77) * Mathf.Exp(-ht * 58f) * ((stepInBar & 1) == 0 ? 0.08f : 0.05f);
                }

                // 2. Driving octave sunset FM bassline
                int bMidi = bassRoots[halfBar % bassRoots.Length] + ((stepInBar == 2 || stepInBar == 6 || stepInBar == 10 || stepInBar == 14) ? 12 : 0);
                float bHz = MidiToHz(bMidi);
                bassPhase = (bassPhase + bHz / SampleRate) % 1f;
                float bEnv = Mathf.Exp(-stepT * 2.8f) * ((stepInBar == 4 || stepInBar == 12) ? 0.65f : 1.0f);
                mix += (Saw(bassPhase) * 0.55f + Square(bassPhase, 0.35f) * 0.45f) * bEnv * 0.28f;

                // 3. Warm detuned 1998 sunset synth-brass pad stabs
                int ci = (bar % 4) * 2 + (stepInBar >= 8 ? 1 : 0);
                chPhase0 = (chPhase0 + MidiToHz(chords[ci, 0]) / SampleRate) % 1f;
                chPhase1 = (chPhase1 + MidiToHz(chords[ci, 1]) / SampleRate) % 1f;
                chPhase2 = (chPhase2 + MidiToHz(chords[ci, 2]) / SampleRate) % 1f;
                float cEnv = (stepInBar == 0 || stepInBar == 6 || stepInBar == 8 || stepInBar == 14)
                    ? Mathf.Exp(-stepT * 2.1f)
                    : 0.25f;
                mix += (Saw(chPhase0) + Saw(chPhase1) + Saw(chPhase2)) * 0.068f * cEnv;

                // 4. Dual-detuned 1998 arcade square/saw sunset melody lead
                int lMidi = lead[step];
                if (lMidi > 0)
                {
                    float vib = 1f + Mathf.Sin(t * 28f) * 0.005f;
                    float lHz = MidiToHz(lMidi) * vib;
                    leadPhase = (leadPhase + lHz / SampleRate) % 1f;
                    leadPhase2 = (leadPhase2 + lHz * 1.006f / SampleRate) % 1f;
                    float lEnv = Mathf.Clamp01(stepT * 18f) * Mathf.Exp(-stepT * 1.9f);
                    mix += (Square(leadPhase, 0.30f) * 0.55f + Saw(leadPhase2) * 0.45f) * lEnv * 0.24f;
                }

                data[i] = mix;
            }

            return FinalizePsxClip(clipName, data, drive: 1.32f, sPuBits: 1024f);
        }

        // =========================================================================
        // 2. GARAGE LOBBY OST — "Garage Tuning '98" (132 BPM, upbeat PS1 car-select groove)
        // =========================================================================
        private static AudioClip BuildLobbyGarageFunkTrack(string clipName)
        {
            const float bpm = 132f;
            const int totalSteps = 128; // 8 bars
            float stepSec = 60f / bpm / 4f;
            int totalSamples = Mathf.RoundToInt(totalSteps * stepSec * SampleRate);
            float[] data = new float[totalSamples];

            int[] bassPattern =
            {
                36, 0, 36, 48,  0, 39, 41, 0,   43, 0, 41, 39,  36, 0, 34, 36,
                36, 0, 36, 48,  0, 43, 41, 39,  41, 0, 43, 0,   46, 0, 43, 41
            };

            int[] funkLead =
            {
                0, 0, 72, 0,    75, 0, 72, 70,  72, 0, 0, 0,    79, 0, 77, 75,
                72, 0, 75, 77,  79, 0, 75, 0,   74, 0, 72, 70,  67, 0, 70, 72,
                0, 0, 75, 0,    79, 0, 77, 75,  72, 0, 70, 72,  75, 0, 0, 0,
                84, 0, 82, 79,  77, 0, 75, 74,  72, 0, 75, 0,   72, 0, 0, 0
            };

            float bassP = 0f, leadP = 0f, ep0 = 0f, ep1 = 0f, ep2 = 0f;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = i / (float)SampleRate;
                int step = Mathf.Min(totalSteps - 1, (int)(t / stepSec));
                float stepT = (t - step * stepSec) / stepSec;
                int stepInBar = step & 15;
                int bar = step >> 4;

                float mix = 0f;

                // Crisp funky garage beat (kick + crisp rim-snare + swung hats)
                if (stepInBar == 0 || stepInBar == 6 || stepInBar == 8 || (bar % 2 == 1 && stepInBar == 14))
                {
                    float kt = stepT * stepSec;
                    mix += Mathf.Sin(2f * Mathf.PI * (115f * Mathf.Exp(-kt * 26f) + 40f) * kt) * Mathf.Exp(-kt * 16f) * 0.40f;
                }
                if (stepInBar == 4 || stepInBar == 12)
                {
                    float st = stepT * stepSec;
                    mix += (Mathf.Sin(2f * Mathf.PI * 240f * st) * Mathf.Exp(-st * 30f) * 0.18f
                          + HashNoise(i + 19) * Mathf.Exp(-st * 24f) * 0.22f);
                }
                if ((stepInBar & 1) == 0 || stepInBar == 11 || stepInBar == 15)
                {
                    float ht = stepT * stepSec;
                    mix += HashNoise(i + 91) * Mathf.Exp(-ht * 68f) * 0.075f;
                }

                // Bouncy slap-funk bass
                int bm = bassPattern[step % bassPattern.Length];
                if (bm > 0)
                {
                    bassP = (bassP + MidiToHz(bm) / SampleRate) % 1f;
                    float be = Mathf.Exp(-stepT * 3.1f);
                    mix += (Tri(bassP) * 0.55f + Saw(bassP) * 0.45f) * be * 0.34f;
                }

                // Warm 90s PS1 garage electric-piano stab chords (Cm7 -> Fm7 -> Gm7)
                int root = (bar % 4 == 2) ? 53 : ((bar % 4 == 3) ? 55 : 48);
                ep0 = (ep0 + MidiToHz(root) / SampleRate) % 1f;
                ep1 = (ep1 + MidiToHz(root + 3) / SampleRate) % 1f;
                ep2 = (ep2 + MidiToHz(root + 7) / SampleRate) % 1f;
                if (stepInBar == 2 || stepInBar == 7 || stepInBar == 10 || stepInBar == 15)
                {
                    float ce = Mathf.Exp(-stepT * 4.0f);
                    mix += (Tri(ep0) + Tri(ep1) + Square(ep2, 0.25f) * 0.4f) * ce * 0.085f;
                }

                // Playful garage synth lead
                int lm = funkLead[step % funkLead.Length];
                if (lm > 0)
                {
                    leadP = (leadP + MidiToHz(lm) / SampleRate) % 1f;
                    float le = Mathf.Clamp01(stepT * 20f) * Mathf.Exp(-stepT * 2.6f);
                    mix += (Square(leadP, 0.28f) * 0.65f + Tri(leadP) * 0.35f) * le * 0.20f;
                }

                data[i] = mix;
            }

            return FinalizePsxClip(clipName, data, drive: 1.25f, sPuBits: 1024f);
        }

        // =========================================================================
        // 3. IN-GAME FRANTIC OST VARIANTS (F-129: 3 simple, catchy, high-tempo PS1 arcade brawlers)
        // =========================================================================

        private static AudioClip SynthesizeFranticGameplayLoop(
            string clipName,
            float bpm,
            int[] riff,
            int[] barRoots,
            int[] arpOffsets,
            int turnaroundRoot,
            bool breakbeatKicks,
            float leadDuty,
            float drive)
        {
            const int totalSteps = 128; // 8 bars x 16 sixteenth steps
            float stepSec = 60f / bpm / 4f;
            int totalSamples = Mathf.RoundToInt(totalSteps * stepSec * SampleRate);
            float[] data = new float[totalSamples];

            float bassP = 0f, leadP = 0f, leadP2 = 0f, arpP = 0f, stabP0 = 0f, stabP1 = 0f;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = i / (float)SampleRate;
                int step = Mathf.Min(totalSteps - 1, (int)(t / stepSec));
                float stepT = (t - step * stepSec) / stepSec;
                int stepInBar = step & 15;
                int bar = step >> 4;

                float mix = 0f;

                // 1. Frantic driving arcade drums (tight kick + snappy backbeat snare + 16th hi-hats + bar 4/8 fills)
                bool isKick = breakbeatKicks
                    ? (stepInBar == 0 || stepInBar == 3 || stepInBar == 6 || stepInBar == 8 || stepInBar == 10 || (bar % 2 == 1 && stepInBar == 14))
                    : (stepInBar == 0 || stepInBar == 4 || stepInBar == 8 || stepInBar == 12 || stepInBar == 14);
                if (isKick && stepT < 0.85f)
                {
                    float kt = stepT * stepSec;
                    mix += Mathf.Sin(2f * Mathf.PI * (152f * Mathf.Exp(-kt * 38f) + 44f) * kt) * Mathf.Exp(-kt * 21f) * 0.44f;
                }

                bool isSnare = stepInBar == 4 || stepInBar == 12
                    || (bar == 3 && (stepInBar == 14 || stepInBar == 15))
                    || (bar == 7 && (stepInBar == 13 || stepInBar == 14 || stepInBar == 15));
                if (isSnare && stepT < 0.85f)
                {
                    float st = stepT * stepSec;
                    mix += (Mathf.Sin(2f * Mathf.PI * 225f * st) * Mathf.Exp(-st * 32f) * 0.22f
                          + HashNoise(i + 41) * Mathf.Exp(-st * 26f) * 0.28f);
                }

                // Continuous frantic 16th hi-hat engine (accented off-beats)
                {
                    float ht = stepT * stepSec;
                    bool accent = (stepInBar & 3) == 2;
                    float decay = accent ? 48f : 78f;
                    float gain = accent ? 0.095f : 0.055f;
                    mix += HashNoise(i + 109) * Mathf.Exp(-ht * decay) * gain;
                }

                // 2. Relentless 16th-note Eurobeat / PS1 rave octave bass
                int root = barRoots[bar % barRoots.Length];
                if (bar == 7 && stepInBar >= 8) root = turnaroundRoot;
                int bMidi = root + ((stepInBar & 1) == 1 ? 12 : 0);
                bassP = (bassP + MidiToHz(bMidi) / SampleRate) % 1f;
                float bEnv = Mathf.Exp(-stepT * 2.8f);
                mix += (Saw(bassP) * 0.60f + Square(bassP, 0.38f) * 0.40f) * bEnv * 0.26f;

                // 3. Crisp 16th-note arcade sparkle arpeggio (creates instant frantic racing momentum!)
                int arpMidi = root + 12 + arpOffsets[stepInBar % arpOffsets.Length];
                arpP = (arpP + MidiToHz(arpMidi) / SampleRate) % 1f;
                float aEnv = Mathf.Exp(-stepT * 4.4f);
                mix += Square(arpP, 0.25f) * aEnv * 0.085f;

                // 4. Punchy syncopated power-5th brass hits
                if (stepInBar == 0 || stepInBar == 6 || stepInBar == 10 || (breakbeatKicks && stepInBar == 14))
                {
                    stabP0 = (stabP0 + MidiToHz(root + 12) / SampleRate) % 1f;
                    stabP1 = (stabP1 + MidiToHz(root + 19) / SampleRate) % 1f;
                    float se = Mathf.Exp(-stepT * 3.8f);
                    mix += (Saw(stabP0) + Saw(stabP1)) * se * 0.085f;
                }

                // 5. Simple, super-catchy dual-detuned 1998 arcade lead hook
                int lm = riff[step % riff.Length];
                if (lm > 0)
                {
                    float vib = 1f + Mathf.Sin(t * 42f) * 0.0055f;
                    float lHz = MidiToHz(lm) * vib;
                    leadP = (leadP + lHz / SampleRate) % 1f;
                    leadP2 = (leadP2 + lHz * 1.0065f / SampleRate) % 1f;
                    float le = Mathf.Clamp01(stepT * 28f) * Mathf.Exp(-stepT * 2.1f);
                    mix += (Square(leadP, leadDuty) * 0.54f + Saw(leadP2) * 0.46f) * le * 0.23f;
                }

                data[i] = mix;
            }

            return FinalizePsxClip(clipName, data, drive: drive, sPuBits: 1024f);
        }

        // Variant 1: "Turbo Rush '98" — 174 BPM, E minor, driving four-on-the-floor arcade sprint
        private static AudioClip BuildInGameTurboRushVariant1(string clipName)
        {
            int[] riff =
            {
                76, 0, 79, 76,  83, 0, 79, 76,  74, 76, 79, 0,  76, 0, 71, 0,
                72, 0, 76, 72,  79, 0, 81, 79,  74, 0, 78, 81,  83, 0, 79, 0,
                88, 0, 86, 83,  79, 83, 86, 0,  81, 0, 79, 76,  74, 76, 79, 0,
                79, 76, 74, 71, 72, 74, 76, 0,  79, 0, 83, 0,   88, 0, 83, 0,

                76, 76, 79, 83, 88, 0, 86, 83,  81, 79, 76, 74, 76, 79, 83, 0,
                72, 72, 76, 79, 84, 0, 83, 79,  78, 81, 83, 86, 83, 0, 79, 0,
                88, 88, 86, 83, 81, 79, 76, 79, 81, 79, 76, 74, 71, 74, 76, 0,
                72, 74, 76, 79, 81, 83, 86, 88, 86, 83, 79, 76, 74, 76, 79, 0
            };
            int[] barRoots = { 40, 36, 38, 35, 40, 36, 43, 38 }; // Em, C, D, B | Em, C, G, D->B
            int[] arp = { 0, 7, 12, 7 };
            return SynthesizeFranticGameplayLoop(clipName, 174f, riff, barRoots, arp, 35, breakbeatKicks: false, leadDuty: 0.26f, drive: 1.44f);
        }

        // Variant 2: "Nitro Riot '98" — 178 BPM, A minor, punchy street-punk breakbeat brawler
        private static AudioClip BuildInGameNitroRiotVariant2(string clipName)
        {
            int[] riff =
            {
                81, 0, 81, 84,  88, 0, 84, 81,  79, 0, 81, 84,  79, 0, 76, 0,
                77, 0, 81, 84,  86, 0, 84, 81,  79, 81, 83, 0,  88, 0, 84, 0,
                81, 84, 88, 0,  91, 88, 84, 81, 84, 0, 81, 79,  76, 79, 81, 0,
                77, 79, 81, 84, 83, 81, 79, 76, 81, 0, 84, 0,   88, 0, 83, 0,

                81, 81, 84, 88, 84, 88, 91, 0,  88, 84, 81, 79, 81, 84, 81, 0,
                77, 77, 81, 84, 86, 84, 81, 77, 79, 83, 86, 88, 86, 83, 79, 0,
                93, 0, 91, 88,  86, 84, 81, 84, 88, 84, 81, 79, 76, 79, 81, 0,
                77, 81, 84, 86, 88, 86, 84, 83, 81, 79, 76, 79, 81, 0, 88, 0
            };
            int[] barRoots = { 45, 41, 43, 40, 45, 41, 48, 43 }; // Am, F, G, E | Am, F, C, G->E
            int[] arp = { 0, 3, 7, 12 };
            return SynthesizeFranticGameplayLoop(clipName, 178f, riff, barRoots, arp, 40, breakbeatKicks: true, leadDuty: 0.34f, drive: 1.46f);
        }

        // Variant 3: "Overdrive Brawl '98" — 182 BPM, G minor, hyper-speed final-lap arcade rush
        private static AudioClip BuildInGameOverdriveBrawlVariant3(string clipName)
        {
            int[] riff =
            {
                79, 82, 86, 0,  84, 82, 79, 77, 79, 0, 82, 86,  91, 0, 86, 0,
                75, 79, 82, 0,  86, 84, 82, 79, 77, 81, 84, 0,  86, 0, 82, 0,
                91, 0, 89, 86,  84, 82, 79, 82, 86, 84, 82, 79, 77, 79, 82, 0,
                75, 77, 79, 82, 84, 86, 84, 82, 81, 0, 86, 0,   91, 0, 86, 0,

                79, 79, 82, 86, 91, 89, 86, 84, 82, 79, 82, 86, 84, 82, 79, 0,
                75, 75, 79, 82, 87, 86, 82, 79, 77, 81, 84, 89, 86, 84, 81, 0,
                91, 91, 89, 86, 84, 82, 79, 82, 84, 86, 89, 86, 84, 82, 79, 0,
                79, 82, 84, 86, 89, 91, 89, 86, 84, 82, 81, 79, 77, 79, 86, 0
            };
            int[] barRoots = { 43, 39, 41, 38, 43, 39, 46, 41 }; // Gm, Eb, F, D | Gm, Eb, Bb, F->D
            int[] arp = { 0, 7, 10, 12 };
            return SynthesizeFranticGameplayLoop(clipName, 182f, riff, barRoots, arp, 38, breakbeatKicks: false, leadDuty: 0.22f, drive: 1.48f);
        }

        // =========================================================================
        // COMPLETE 1998 PS1 RETRO ARCADE SFX SYNTHESIZER
        // =========================================================================
        private static AudioClip BuildSfxClip(string key)
        {
            switch (key)
            {
                case "Psx98_Explosion_SFX":
                    return SynthExplosion(key);
                case "Psx98_CarHit_SFX":
                    return SynthCarHit(key);
                case "Psx98_Boost_SFX":
                    return SynthBoost(key);
                case "Psx98_CountdownBeep_SFX":
                    return SynthCountdownBeep(key);
                case "Psx98_CountdownGo_SFX":
                    return SynthCountdownGo(key);
                case "Psx98_Ignition1_SFX":
                    return SynthIgnition(key, 1.0f);
                case "Psx98_Ignition2_SFX":
                    return SynthIgnition(key, 1.15f);
                case "Psx98_JumpSpring_SFX":
                    return SynthJumpSpring(key);
                case "Psx98_JumpFall_SFX":
                    return SynthJumpFall(key);
                case "Psx98_CratePickup_SFX":
                    return SynthCratePickup(key);
                case "Psx98_OilSplat_SFX":
                    return SynthOilSplat(key);
                case "Psx98_PaintSpray_SFX":
                    return SynthPaintSpray(key);
                case "Psx98_PlungerPop_SFX":
                    return SynthPlungerPop(key);
                case "Psx98_PlungerLatch_SFX":
                    return SynthPlungerLatch(key);
                case "Psx98_UmbrellaWhoosh_SFX":
                    return SynthUmbrellaWhoosh(key);
                case "Psx98_FallWhistle_SFX":
                    return SynthFallWhistle(key);
                case "Psx98_PlayerKO_SFX":
                    return SynthPlayerKO(key);
                case "Psx98_RespawnWarp_SFX":
                    return SynthRespawnWarp(key);
                case "Psx98_ColorSpray_SFX":
                    return SynthColorSpray(key);
                case "Psx98_UiHover_SFX":
                    return SynthUiHover(key);
                case "Psx98_UiClick_SFX":
                    return SynthUiClick(key);
                case "Psx98_CoastalGull_SFX":
                    return SynthCoastalGull(key);
                default:
                    return SynthUiClick(key);
            }
        }

        // MASSIVE 1998 PS1 arcade bomb / barrel detonation boom!
        private static AudioClip SynthExplosion(string name)
        {
            int n = Mathf.RoundToInt(0.95f * SampleRate);
            float[] d = new float[n];
            float p = 0f;
            float lpNoise = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                // Sub-bass shockwave punch (155Hz -> 24Hz)
                float f = 135f * Mathf.Exp(-t * 11f) + 24f;
                p += f / SampleRate;
                float sub = Mathf.Sin(2f * Mathf.PI * p) * Mathf.Exp(-t * 4.2f) * 0.85f;
                // Crunchy PS1 downsampled explosion roar + debris crackle
                float raw = HashNoise(i / 2 * 3 + 7);
                lpNoise += (raw - lpNoise) * Mathf.Lerp(0.55f, 0.14f, Mathf.Clamp01(t * 1.4f));
                float blast = lpNoise * Mathf.Exp(-t * 3.1f) * 0.92f;
                // Initial transient bang
                float crack = HashNoise(i) * Mathf.Exp(-t * 32f) * 0.70f;
                d[i] = sub + blast + crack;
            }
            return FinalizePsxClip(name, d, drive: 1.75f, sPuBits: 512f);
        }

        private static AudioClip SynthCarHit(string name)
        {
            int n = Mathf.RoundToInt(0.28f * SampleRate);
            float[] d = new float[n];
            float p = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                p += (165f * Mathf.Exp(-t * 20f) + 52f) / SampleRate;
                float thud = Mathf.Sin(2f * Mathf.PI * p) * Mathf.Exp(-t * 14f) * 0.75f;
                float crunch = HashNoise(i / 2) * Mathf.Exp(-t * 16f) * 0.65f;
                float metal = Square(t * 410f, 0.35f) * Mathf.Exp(-t * 28f) * 0.35f;
                d[i] = thud + crunch + metal;
            }
            return FinalizePsxClip(name, d, drive: 1.65f, sPuBits: 512f);
        }

        private static AudioClip SynthBoost(string name)
        {
            int n = Mathf.RoundToInt(0.52f * SampleRate);
            float[] d = new float[n];
            float p = 0f;
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Clamp01(t * 22f) * Mathf.Exp(-t * 3.6f);
                float f = Mathf.Lerp(180f, 920f, Mathf.Clamp01(t * 2.2f));
                p += f / SampleRate;
                lp += (HashNoise(i) - lp) * 0.35f;
                d[i] = (Saw(p) * 0.45f + lp * 0.75f) * env;
            }
            return FinalizePsxClip(name, d, drive: 1.45f, sPuBits: 768f);
        }

        private static AudioClip SynthCountdownBeep(string name)
        {
            int n = Mathf.RoundToInt(0.19f * SampleRate);
            float[] d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Clamp01(t * 70f) * Mathf.Exp(-t * 11f);
                float fm = Mathf.Sin(2f * Mathf.PI * 523.25f * t + Mathf.Sin(2f * Mathf.PI * 1046.5f * t) * 1.4f);
                d[i] = (fm * 0.55f + Square(t * 523.25f, 0.35f) * 0.35f) * env;
            }
            return FinalizePsxClip(name, d, drive: 1.35f, sPuBits: 1024f);
        }

        private static AudioClip SynthCountdownGo(string name)
        {
            int n = Mathf.RoundToInt(0.56f * SampleRate);
            float[] d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Clamp01(t * 55f) * Mathf.Exp(-t * 4.2f);
                float sig = Saw(t * 523.25f) * 0.35f + Saw(t * 659.25f) * 0.30f + Square(t * 1046.5f, 0.30f) * 0.35f;
                d[i] = sig * env;
            }
            return FinalizePsxClip(name, d, drive: 1.45f, sPuBits: 1024f);
        }

        private static AudioClip SynthIgnition(string name, float pitchMul)
        {
            int n = Mathf.RoundToInt(0.62f * SampleRate);
            float[] d = new float[n];
            float p = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Clamp01(t * 18f) * Mathf.Exp(-Mathf.Max(0f, t - 0.25f) * 4.8f);
                float sputter = (t < 0.24f) ? (0.5f + 0.5f * Square(t * 16f)) : 1.0f;
                float freq = (t < 0.24f ? 62f : Mathf.Lerp(78f, 220f, (t - 0.24f) / 0.38f)) * pitchMul;
                p += freq / SampleRate;
                d[i] = (Saw(p) * 0.58f + Square(p * 0.5f, 0.35f) * 0.32f + HashNoise(i / 2) * 0.28f) * env * sputter;
            }
            return FinalizePsxClip(name, d, drive: 1.60f, sPuBits: 512f);
        }

        private static AudioClip SynthJumpSpring(string name)
        {
            int n = Mathf.RoundToInt(0.36f * SampleRate);
            float[] d = new float[n];
            float p = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float f = Mathf.Lerp(155f, 760f, Mathf.Pow(t / 0.36f, 0.65f)) * (1f + Mathf.Sin(t * 68f) * 0.14f);
                p += f / SampleRate;
                float env = Mathf.Clamp01(t * 60f) * Mathf.Exp(-t * 5.8f);
                d[i] = (Square(p, 0.35f) * 0.55f + Tri(p) * 0.45f) * env;
            }
            return FinalizePsxClip(name, d, drive: 1.35f, sPuBits: 768f);
        }

        private static AudioClip SynthJumpFall(string name)
        {
            int n = Mathf.RoundToInt(0.30f * SampleRate);
            float[] d = new float[n];
            float p = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                p += (140f * Mathf.Exp(-t * 18f) + 34f) / SampleRate;
                float thud = Mathf.Sin(2f * Mathf.PI * p) * Mathf.Exp(-t * 12f) * 0.85f;
                float rattle = HashNoise(i / 3) * Mathf.Exp(-t * 15f) * 0.50f;
                d[i] = thud + rattle;
            }
            return FinalizePsxClip(name, d, drive: 1.55f, sPuBits: 512f);
        }

        private static AudioClip SynthCratePickup(string name)
        {
            int n = Mathf.RoundToInt(0.34f * SampleRate);
            float[] d = new float[n];
            int[] notes = { 72, 76, 79, 84 };
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                int idx = Mathf.Min(3, (int)(t / 0.065f));
                float hz = MidiToHz(notes[idx]);
                float chime = Square(t * hz, 0.30f) * Mathf.Exp(-t * 6.5f) * 0.62f;
                float smash = HashNoise(i / 2) * Mathf.Exp(-t * 28f) * 0.55f;
                d[i] = chime + smash;
            }
            return FinalizePsxClip(name, d, drive: 1.35f, sPuBits: 1024f);
        }

        private static AudioClip SynthOilSplat(string name)
        {
            int n = Mathf.RoundToInt(0.32f * SampleRate);
            float[] d = new float[n];
            float p = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float f = 320f * Mathf.Exp(-t * 7f) + 95f + Mathf.Sin(t * 58f) * 65f;
                p += f / SampleRate;
                float env = Mathf.Clamp01(t * 45f) * Mathf.Exp(-t * 8.5f);
                d[i] = (Tri(p) * 0.60f + HashNoise(i / 3) * 0.42f) * env;
            }
            return FinalizePsxClip(name, d, drive: 1.40f, sPuBits: 768f);
        }

        private static AudioClip SynthPaintSpray(string name)
        {
            int n = Mathf.RoundToInt(0.22f * SampleRate);
            float[] d = new float[n];
            float p = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                p += Mathf.Lerp(540f, 180f, t / 0.22f) / SampleRate;
                float env = Mathf.Clamp01(t * 60f) * Mathf.Exp(-t * 11f);
                d[i] = (HashNoise(i) * 0.65f + Square(p, 0.4f) * 0.35f) * env;
            }
            return FinalizePsxClip(name, d, drive: 1.40f, sPuBits: 768f);
        }

        private static AudioClip SynthPlungerPop(string name)
        {
            int n = Mathf.RoundToInt(0.24f * SampleRate);
            float[] d = new float[n];
            float p = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float f = 140f + 460f * Mathf.Sin(Mathf.Clamp01(t / 0.14f) * Mathf.PI);
                p += f / SampleRate;
                float env = Mathf.Clamp01(t * 70f) * Mathf.Exp(-t * 11f);
                d[i] = (Mathf.Sin(2f * Mathf.PI * p) * 0.72f + Square(p, 0.3f) * 0.28f) * env;
            }
            return FinalizePsxClip(name, d, drive: 1.45f, sPuBits: 768f);
        }

        private static AudioClip SynthPlungerLatch(string name)
        {
            int n = Mathf.RoundToInt(0.20f * SampleRate);
            float[] d = new float[n];
            float p = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                p += Mathf.Lerp(260f, 840f, t / 0.20f) / SampleRate;
                float env = Mathf.Clamp01(t * 80f) * Mathf.Exp(-t * 14f);
                d[i] = (Square(p, 0.35f) * 0.60f + HashNoise(i / 2) * 0.35f) * env;
            }
            return FinalizePsxClip(name, d, drive: 1.35f, sPuBits: 768f);
        }

        private static AudioClip SynthUmbrellaWhoosh(string name)
        {
            int n = Mathf.RoundToInt(0.28f * SampleRate);
            float[] d = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Sin(Mathf.Clamp01(t / 0.28f) * Mathf.PI);
                lp += (HashNoise(i) - lp) * 0.28f;
                float pop = Mathf.Sin(2f * Mathf.PI * 360f * t) * Mathf.Exp(-t * 24f) * 0.45f;
                d[i] = lp * env * 0.85f + pop;
            }
            return FinalizePsxClip(name, d, drive: 1.35f, sPuBits: 768f);
        }

        private static AudioClip SynthFallWhistle(string name)
        {
            int n = Mathf.RoundToInt(0.58f * SampleRate);
            float[] d = new float[n];
            float p = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float f = Mathf.Lerp(980f, 130f, Mathf.Pow(t / 0.58f, 0.75f));
                p += f / SampleRate;
                float env = Mathf.Clamp01(t * 24f) * (1f - Mathf.Clamp01((t - 0.42f) / 0.16f));
                d[i] = (Tri(p) * 0.68f + Square(p, 0.25f) * 0.25f) * env;
            }
            return FinalizePsxClip(name, d, drive: 1.25f, sPuBits: 1024f);
        }

        private static AudioClip SynthPlayerKO(string name)
        {
            int n = Mathf.RoundToInt(0.68f * SampleRate);
            float[] d = new float[n];
            int[] notes = { 64, 60, 57, 52 };
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                int idx = Mathf.Min(3, (int)(t / 0.12f));
                float hz = MidiToHz(notes[idx]);
                float env = Mathf.Exp(-t * 3.4f);
                float synth = (Saw(t * hz) * 0.5f + Square(t * hz * 0.5f, 0.4f) * 0.4f) * env;
                float bang = HashNoise(i / 2) * Mathf.Exp(-t * 14f) * 0.60f;
                d[i] = synth + bang;
            }
            return FinalizePsxClip(name, d, drive: 1.55f, sPuBits: 512f);
        }

        private static AudioClip SynthRespawnWarp(string name)
        {
            int n = Mathf.RoundToInt(0.42f * SampleRate);
            float[] d = new float[n];
            int[] notes = { 60, 64, 67, 72, 76, 79 };
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                int idx = Mathf.Min(notes.Length - 1, (int)(t / 0.055f));
                float hz = MidiToHz(notes[idx]);
                float env = Mathf.Clamp01(t * 45f) * Mathf.Exp(-t * 4.8f);
                d[i] = (Square(t * hz, 0.30f) * 0.55f + Tri(t * hz * 2f) * 0.35f) * env;
            }
            return FinalizePsxClip(name, d, drive: 1.25f, sPuBits: 1024f);
        }

        private static AudioClip SynthColorSpray(string name)
        {
            int n = Mathf.RoundToInt(0.22f * SampleRate);
            float[] d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Clamp01(t * 60f) * Mathf.Exp(-t * 11f);
                float tone = Square(t * (t < 0.08f ? 523.25f : 783.99f), 0.32f) * 0.45f;
                float hiss = HashNoise(i) * Mathf.Exp(-t * 15f) * 0.38f;
                d[i] = (tone + hiss) * env;
            }
            return FinalizePsxClip(name, d, drive: 1.30f, sPuBits: 1024f);
        }

        private static AudioClip SynthUiHover(string name)
        {
            int n = Mathf.RoundToInt(0.055f * SampleRate);
            float[] d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float env = Mathf.Clamp01(t * 160f) * Mathf.Exp(-t * 52f);
                d[i] = Square(t * 920f, 0.25f) * env * 0.72f;
            }
            return FinalizePsxClip(name, d, drive: 1.20f, sPuBits: 1024f);
        }

        private static AudioClip SynthUiClick(string name)
        {
            int n = Mathf.RoundToInt(0.095f * SampleRate);
            float[] d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float hz = t < 0.032f ? 620f : 980f;
                float env = Mathf.Clamp01(t * 140f) * Mathf.Exp(-t * 32f);
                d[i] = (Square(t * hz, 0.30f) * 0.65f + Tri(t * hz * 0.5f) * 0.30f) * env;
            }
            return FinalizePsxClip(name, d, drive: 1.25f, sPuBits: 1024f);
        }

        private static AudioClip SynthCoastalGull(string name)
        {
            int n = Mathf.RoundToInt(0.26f * SampleRate);
            float[] d = new float[n];
            float p = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float f = 1480f - 520f * (t / 0.26f) + Mathf.Sin(t * 48f) * 90f;
                p += f / SampleRate;
                float env = Mathf.Sin(Mathf.Clamp01(t / 0.26f) * Mathf.PI);
                d[i] = (Tri(p) * 0.65f + Square(p, 0.20f) * 0.22f) * env * 0.65f;
            }
            return FinalizePsxClip(name, d, drive: 1.20f, sPuBits: 1024f);
        }
    }
}
