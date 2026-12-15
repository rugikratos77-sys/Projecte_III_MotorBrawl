using System.Collections.Generic;
using UnityEngine;

namespace MotorBrawl.Audio
{
    /// <summary>
    /// F-101 (feature/newStyle): Synthesizes 3 catchy, cursed-funny late-90s PS1 MIDI/tracker-style
    /// procedural looping soundtracks (22.05 kHz, lo-fi 11-bit SPU grit, zero external dependencies,
    /// statically cached so ZERO AudioClip leaks ever occur):
    /// - MainMenuMusic_OST: Goofy Haunted Carnival '98 Title Theme (128 BPM)
    /// - MenuMusic_OST: Bootleg Garage Selection Funk & Boing Groove (118 BPM)
    /// - InGameMusic_OST: Frantic Cursed Speedway Circus-Eurobeat Madness (152 BPM)
    /// </summary>
    public static class CursedRetroMusicSynthesizer
    {
        private const int SampleRate = 22050;
        private static readonly Dictionary<string, AudioClip> TrackCache = new Dictionary<string, AudioClip>();

        public static bool TryGetCursedTrack(string ostName, out AudioClip clip)
        {
            clip = null;
            if (string.IsNullOrEmpty(ostName)) return false;

            string key;
            if (ostName.IndexOf("MainMenu", System.StringComparison.OrdinalIgnoreCase) >= 0)
                key = "Cursed98_MainMenu_OST";
            else if (ostName.IndexOf("InGame", System.StringComparison.OrdinalIgnoreCase) >= 0
                  || ostName.IndexOf("Arena", System.StringComparison.OrdinalIgnoreCase) >= 0
                  || ostName.IndexOf("Race", System.StringComparison.OrdinalIgnoreCase) >= 0)
                key = "Cursed98_InGame_OST";
            else
                key = "Cursed98_Lobby_OST";

            if (TrackCache.TryGetValue(key, out AudioClip cached) && cached != null)
            {
                clip = cached;
                return true;
            }

            if (key == "Cursed98_MainMenu_OST")
                clip = BuildMainMenuCarnivalTrack(key);
            else if (key == "Cursed98_InGame_OST")
                clip = BuildInGameSpeedwayTrack(key);
            else
                clip = BuildLobbyBootlegFunkTrack(key);

            if (clip != null)
                TrackCache[key] = clip;
            return clip != null;
        }

        private static float MidiToHz(int midi)
        {
            return 440f * Mathf.Pow(2f, (midi - 69) / 12f);
        }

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

        /// <summary>
        /// Renders a goofy cursed-funny 1998 PS1 Main Menu theme: bouncy carnival tuba bass,
        /// slightly detuned haunted calliope-organ lead, clunky lo-fi drums, and silly rubber slide-whistle chirps!
        /// </summary>
        private static AudioClip BuildMainMenuCarnivalTrack(string clipName)
        {
            const float bpm = 128f;
            const int totalSteps = 64; // 4 bars x 16 sixteenth-steps (16-step pattern x 4 variations)
            float stepSec = 60f / bpm / 4f;
            int totalSamples = Mathf.RoundToInt(totalSteps * stepSec * SampleRate);
            float[] data = new float[totalSamples];

            // Cheeky quirky C-minor-meets-circus melody (0 = rest)
            int[] leadNotes =
            {
                72, 0, 75, 0, 78, 79, 75, 0,  72, 71, 72, 75, 79, 0, 84, 0,
                82, 0, 79, 78, 79, 0, 75, 0,  74, 75, 74, 72, 71, 0, 67, 0,
                72, 0, 75, 0, 81, 0, 79, 78,  79, 75, 72, 75, 84, 0, 86, 0,
                87, 86, 84, 82, 79, 78, 75, 74, 72, 0, 79, 0, 72, 0, 0, 0
            };

            // Oompah rubber-tuba carnival bass (1 note per 2 steps)
            int[] bassNotes =
            {
                48, 0, 55, 0, 48, 0, 54, 55,  48, 0, 55, 0, 51, 0, 53, 0,
                46, 0, 53, 0, 46, 0, 55, 0,   47, 0, 55, 0, 43, 0, 50, 54,
                48, 0, 55, 0, 53, 0, 56, 0,   55, 0, 51, 0, 48, 0, 50, 0,
                51, 0, 53, 0, 55, 0, 43, 47,  48, 0, 55, 0, 48, 0, 55, 0
            };

            // Off-beat circus organ chord stabs
            int[] chordRoots = { 60, 60, 58, 55, 60, 65, 63, 60 };

            float leadPhaseA = 0f, leadPhaseB = 0f, bassPhase = 0f, chordPhase1 = 0f, chordPhase2 = 0f, whistlePhase = 0f;
            float invSr = 1f / SampleRate;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = i * invSr;
                float stepF = t / stepSec;
                int step = Mathf.Min(totalSteps - 1, (int)stepF);
                float local = stepF - step; // 0..1 inside 16th step

                float mix = 0f;

                // 1. Detuned cursed calliope / goofy accordion lead with cartoon vibrato wobble
                int ln = leadNotes[step];
                if (ln > 0)
                {
                    float wob = 1f + Mathf.Sin(t * 36f) * 0.011f + Mathf.Sin(t * 2.1f) * 0.004f;
                    float f = MidiToHz(ln) * wob;
                    leadPhaseA += f * invSr;
                    leadPhaseB += (f * 1.007f) * invSr; // slightly cursed detuned double reed!
                    float env = Mathf.Min(1f, local * 18f) * Mathf.Exp(-local * 2.6f);
                    float tone = Square(leadPhaseA, 0.36f) * 0.55f + Tri(leadPhaseB * 2f) * 0.45f;
                    mix += tone * env * 0.24f;
                }

                // 2. Bouncy rubber-tuba slap bass
                int bn = bassNotes[step];
                if (bn > 0)
                {
                    float pitchDip = 1f + Mathf.Exp(-local * 22f) * 0.12f;
                    float bf = MidiToHz(bn) * pitchDip;
                    bassPhase += bf * invSr;
                    float env = Mathf.Min(1f, local * 28f) * Mathf.Exp(-local * 3.8f);
                    float bTone = Tri(bassPhase) * 0.7f + Saw(bassPhase) * 0.3f;
                    mix += bTone * env * 0.34f;
                }

                // 3. Off-beat carnival pump-organ stabs (steps 2, 6, 10, 14...)
                if ((step & 3) == 2)
                {
                    int cr = chordRoots[(step / 8) % chordRoots.Length];
                    float cf1 = MidiToHz(cr);
                    float cf2 = MidiToHz(cr + 3);
                    chordPhase1 += cf1 * invSr;
                    chordPhase2 += cf2 * invSr;
                    float env = Mathf.Exp(-local * 7.5f);
                    mix += (Square(chordPhase1, 0.5f) + Square(chordPhase2, 0.5f)) * env * 0.085f;
                }

                // 4. Comical slide-whistle / duck-chirp accent at end of bar 2 & bar 4 (steps 30-31 and 62-63)!
                if (step == 30 || step == 31 || step == 62 || step == 63)
                {
                    float wT = ((step % 2) + local) * 0.5f; // 0..1 across 2 steps
                    float wf = (step >= 62) ? Mathf.Lerp(520f, 1420f, wT * wT) : Mathf.Lerp(1180f, 440f, wT);
                    whistlePhase += wf * invSr;
                    float env = Mathf.Sin(wT * Mathf.PI);
                    mix += Mathf.Sin(whistlePhase * Mathf.PI * 2f) * env * 0.17f;
                }

                // 5. Crunchy lo-fi PS1 circus kick/snare/cowbell drums
                if ((step & 3) == 0) // Kick on beats 1,2,3,4
                {
                    float kf = Mathf.Lerp(145f, 46f, Mathf.Min(1f, local * 6f));
                    float kEnv = Mathf.Exp(-local * 14f);
                    mix += Mathf.Sin(local * stepSec * kf * Mathf.PI * 2f) * kEnv * 0.30f;
                }
                if ((step & 7) == 4) // Snappy lo-fi snare on 2 & 4
                {
                    float sEnv = Mathf.Exp(-local * 18f);
                    mix += HashNoise(i) * sEnv * 0.20f;
                }
                if ((step & 1) == 1) // Crispy tick hi-hat
                {
                    float hEnv = Mathf.Exp(-local * 40f);
                    mix += HashNoise(i ^ 0x5555) * hEnv * 0.06f;
                }

                // Soft retro limiter + subtle 11-bit PS1 SPU quantization grit
                float soft = (float)System.Math.Tanh(mix * 1.15f) * 0.72f;
                data[i] = Mathf.Round(soft * 1024f) / 1024f;
            }

            return CreateLoopClip(clipName, data);
        }

        /// <summary>
        /// Renders a goofy, bouncy 1998 Bootleg Car-Selector Funk track (slap boing bass,
        /// quirky kazoo/marimba call-and-response, and crunchy PS1 drum loop).
        /// </summary>
        private static AudioClip BuildLobbyBootlegFunkTrack(string clipName)
        {
            const float bpm = 118f;
            const int totalSteps = 64;
            float stepSec = 60f / bpm / 4f;
            int totalSamples = Mathf.RoundToInt(totalSteps * stepSec * SampleRate);
            float[] data = new float[totalSamples];

            // Playful F-Mixolydian / goofy garage funk riff
            int[] lead =
            {
                65, 0, 68, 69, 72, 0, 70, 0,  69, 68, 65, 0, 63, 65, 0, 0,
                72, 0, 75, 0, 77, 75, 72, 0,  70, 0, 69, 68, 65, 0, 60, 0,
                65, 68, 69, 72, 74, 0, 72, 0, 70, 0, 68, 69, 72, 0, 75, 0,
                77, 0, 75, 74, 72, 70, 68, 65, 72, 0, 65, 0, 63, 64, 65, 0
            };

            int[] bass =
            {
                41, 0, 0, 41, 44, 0, 46, 0,   48, 0, 46, 44, 41, 0, 48, 0,
                41, 0, 0, 44, 46, 0, 48, 0,   46, 0, 44, 43, 41, 0, 39, 40,
                41, 0, 44, 0, 46, 0, 48, 0,   51, 0, 48, 0, 46, 0, 44, 0,
                46, 0, 48, 0, 41, 0, 48, 51,  41, 0, 48, 0, 41, 0, 0, 0
            };

            float leadPh = 0f, bassPh = 0f, boingPh = 0f;
            float invSr = 1f / SampleRate;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = i * invSr;
                float stepF = t / stepSec;
                int step = Mathf.Min(totalSteps - 1, (int)stepF);
                float local = stepF - step;

                float mix = 0f;

                int ln = lead[step];
                if (ln > 0)
                {
                    // Quirky rubber marimba + nasal square kazoo timbre
                    float f = MidiToHz(ln) * (1f + Mathf.Sin(t * 28f) * 0.008f);
                    leadPh += f * invSr;
                    float env = Mathf.Min(1f, local * 24f) * Mathf.Exp(-local * 4.4f);
                    float tone = Square(leadPh, 0.22f) * 0.45f + Mathf.Sin(leadPh * Mathf.PI * 2f) * 0.55f;
                    mix += tone * env * 0.26f;
                }

                int bn = bass[step];
                if (bn > 0)
                {
                    // Funky rubber-band upward pitch twang!
                    float twang = 1f - Mathf.Exp(-local * 16f) * 0.14f;
                    float bf = MidiToHz(bn) * twang;
                    bassPh += bf * invSr;
                    float env = Mathf.Min(1f, local * 30f) * Mathf.Exp(-local * 3.2f);
                    mix += (Saw(bassPh) * 0.45f + Tri(bassPh) * 0.55f) * env * 0.34f;
                }

                // Silly cartoon spring-boing on bar turnarounds (step 15, 31, 47, 63)
                if ((step & 15) == 15)
                {
                    float bf = 260f + Mathf.Sin(local * Mathf.PI * 5f) * 110f + local * 180f;
                    boingPh += bf * invSr;
                    float env = (1f - local) * Mathf.Min(1f, local * 18f);
                    mix += Mathf.Sin(boingPh * Mathf.PI * 2f) * env * 0.18f;
                }

                // Syncopated lo-fi PS1 garage groove
                if (step % 8 == 0 || step % 8 == 3 || step % 16 == 10)
                {
                    float kf = Mathf.Lerp(138f, 44f, Mathf.Min(1f, local * 7f));
                    mix += Mathf.Sin(local * stepSec * kf * Mathf.PI * 2f) * Mathf.Exp(-local * 15f) * 0.28f;
                }
                if (step % 8 == 4)
                {
                    mix += HashNoise(i) * Mathf.Exp(-local * 20f) * 0.18f;
                }
                if ((step & 1) == 1)
                {
                    mix += HashNoise(i ^ 0x3333) * Mathf.Exp(-local * 45f) * 0.055f;
                }

                float soft = (float)System.Math.Tanh(mix * 1.15f) * 0.70f;
                data[i] = Mathf.Round(soft * 1024f) / 1024f;
            }

            return CreateLoopClip(clipName, data);
        }

        /// <summary>
        /// Renders a frantic, hilarious 1998 Cursed Speedway racing theme (152 BPM):
        /// galloping octave synth bass, manic brass/organ arcade lead, wild arpeggios, and punchy breakbeats!
        /// </summary>
        private static AudioClip BuildInGameSpeedwayTrack(string clipName)
        {
            const float bpm = 152f;
            const int totalSteps = 128; // 8 energetic bars!
            float stepSec = 60f / bpm / 4f;
            int totalSamples = Mathf.RoundToInt(totalSteps * stepSec * SampleRate);
            float[] data = new float[totalSamples];

            // Frantic Mario-Kart-meets-cursed-PS1-circus melody in D minor / Hungarian goofy scale!
            int[] lead =
            {
                74, 0, 77, 0, 81, 0, 80, 81,  86, 0, 84, 81, 79, 77, 74, 0,
                72, 0, 76, 0, 79, 0, 77, 76,  74, 72, 73, 74, 77, 0, 81, 0,
                86, 0, 85, 86, 89, 0, 86, 0,  84, 0, 82, 81, 79, 0, 77, 0,
                76, 77, 79, 81, 82, 81, 79, 77, 76, 0, 73, 0, 74, 0, 86, 0,

                // B-section: frantic climbing goofy carnival chase!
                74, 77, 81, 86, 81, 77, 74, 77, 82, 0, 81, 0, 79, 77, 76, 0,
                72, 76, 79, 84, 79, 76, 72, 76, 81, 0, 79, 0, 77, 76, 74, 0,
                70, 74, 77, 82, 84, 0, 82, 0,   81, 79, 77, 76, 74, 0, 76, 77,
                79, 81, 82, 84, 85, 86, 88, 89, 86, 0, 81, 0, 74, 0, 0, 0
            };

            // Galloping arcade bass roots per 8 steps (half-bar)
            int[] barBassRoots = { 50, 50, 48, 45, 46, 48, 45, 50, 50, 46, 48, 45, 46, 48, 45, 50 };

            float leadPhA = 0f, leadPhB = 0f, bassPh = 0f, arpPh = 0f, hornPh = 0f;
            float invSr = 1f / SampleRate;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = i * invSr;
                float stepF = t / stepSec;
                int step = Mathf.Min(totalSteps - 1, (int)stepF);
                float local = stepF - step;

                float mix = 0f;

                // 1. Punchy detuned 90s arcade synth-brass lead
                int ln = lead[step];
                if (ln > 0)
                {
                    float vib = 1f + Mathf.Sin(t * 42f) * 0.009f;
                    float f = MidiToHz(ln) * vib;
                    leadPhA += f * invSr;
                    leadPhB += (f * 1.006f) * invSr;
                    float env = Mathf.Min(1f, local * 22f) * Mathf.Exp(-local * 2.2f);
                    float tone = Saw(leadPhA) * 0.45f + Square(leadPhB, 0.32f) * 0.55f;
                    mix += tone * env * 0.22f;
                }

                // 2. Relentless galloping octave bass (low-high-low-high 8th-note Eurobeat-PS1 pump!)
                int bRoot = barBassRoots[(step / 8) % barBassRoots.Length];
                if ((step & 1) == 0)
                {
                    int bNote = ((step & 2) == 0) ? bRoot : (bRoot + 12);
                    float bf = MidiToHz(bNote);
                    bassPh += bf * invSr;
                    float env = Mathf.Min(1f, local * 26f) * Mathf.Exp(-local * 2.8f);
                    mix += (Saw(bassPh) * 0.5f + Square(bassPh, 0.5f) * 0.5f) * env * 0.25f;
                }

                // 3. Sparkling 16th-note chiptune arpeggio bed
                int[] arpOffsets = { 0, 3, 7, 12 };
                int arpNote = bRoot + 12 + arpOffsets[step & 3];
                arpPh += MidiToHz(arpNote) * invSr;
                float aEnv = Mathf.Exp(-local * 9.0f);
                mix += Square(arpPh, 0.25f) * aEnv * 0.075f;

                // 4. Cheeky clown-horn / slide accent right at the loop turnaround (steps 126-127)
                if (step >= 126)
                {
                    float ht = ((step - 126) + local) * 0.5f;
                    float hf = Mathf.Lerp(440f, 1175f, ht);
                    hornPh += hf * invSr;
                    mix += Saw(hornPh) * Mathf.Sin(ht * Mathf.PI) * 0.14f;
                }

                // 5. High-energy PS1 breakbeat kick / snare / hats
                if ((step & 3) == 0 || (step & 15) == 10)
                {
                    float kf = Mathf.Lerp(160f, 48f, Mathf.Min(1f, local * 7f));
                    mix += Mathf.Sin(local * stepSec * kf * Mathf.PI * 2f) * Mathf.Exp(-local * 15f) * 0.28f;
                }
                if ((step & 7) == 4 || (step & 15) == 15)
                {
                    mix += HashNoise(i) * Mathf.Exp(-local * 20f) * 0.19f;
                }
                if ((step & 1) == 1)
                {
                    mix += HashNoise(i ^ 0x7777) * Mathf.Exp(-local * 44f) * 0.06f;
                }

                float soft = (float)System.Math.Tanh(mix * 1.18f) * 0.72f;
                data[i] = Mathf.Round(soft * 1024f) / 1024f;
            }

            return CreateLoopClip(clipName, data);
        }

        private static AudioClip CreateLoopClip(string name, float[] samples)
        {
            // Tiny 4ms crossfade at the exact loop boundary so seamless looping has ZERO clicks!
            int fadeLen = Mathf.Min(88, samples.Length / 16);
            for (int i = 0; i < fadeLen; i++)
            {
                float t = i / (float)fadeLen;
                samples[i] *= t;
                samples[samples.Length - 1 - i] *= t;
            }

            AudioClip clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
