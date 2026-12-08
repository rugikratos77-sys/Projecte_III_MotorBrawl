using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using MotorBrawl.Core;
using UnityEngine;

namespace MotorBrawl.Online
{
    /// <summary>
    /// F-070: Hilarious, zero-dependency silly Text-To-Speech synthesizer for Online Mode chat.
    /// - On macOS interactive builds, speaks real words using built-in comical novelty voices
    ///   (Zarvox, Boing, Wobble, Trinoids) with zero shell interpolation (safe ArgumentList).
    /// - On Windows/Linux (or fallback / automated tests), synthesizes comical Animal-Crossing /
    ///   Moonbase-Alpha-style procedural formant cartoon speech directly into a 2D Unity AudioSource.
    /// - Respects Host server option (ChatTtsEnabled) and cleans up every AudioClip / OS process cleanly.
    /// </summary>
    public class SillyChatTtsSynthesizer : MonoBehaviour
    {
        public const int SampleRate = 22050;
        private const float MaxProceduralSeconds = 4.6f;

        private static readonly string[] MacNoveltyVoices = { "Zarvox", "Boing", "Wobble", "Trinoids" };
        private static readonly int[] MacSpeechRates = { 215, 225, 210, 230 };

        private AudioSource _audioSource;
        private AudioClip _activeClip;
        private Process _activeOsProcess;

        public int SpokenCount { get; private set; }
        public string LastSpokenText { get; private set; } = string.Empty;
        public int LastVoiceStyle { get; private set; } = -1;

        private void Awake()
        {
            _audioSource = gameObject.GetComponent<AudioSource>();
            if (_audioSource == null)
                _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.loop = false;
            _audioSource.spatialBlend = 0f;
            _audioSource.volume = 0.85f;
        }

        private void OnDestroy()
        {
            StopSpeaking();
        }

        public void StopSpeaking()
        {
            if (_audioSource != null && _audioSource.isPlaying)
                _audioSource.Stop();

            if (_activeClip != null)
            {
                Destroy(_activeClip);
                _activeClip = null;
            }

            KillOsProcessSafe();
        }

        public bool SpeakIfEnabled(string message, int voiceStyle, bool ttsEnabled)
        {
            if (!ttsEnabled)
            {
                StopSpeaking();
                return false;
            }

            string clean = OnlineChatPacket.SanitizeMessage(message);
            if (string.IsNullOrEmpty(clean))
                return false;

            StopSpeaking();

            int persona = ((voiceStyle % 4) + 4) % 4;
            LastSpokenText = clean;
            LastVoiceStyle = persona;
            SpokenCount++;

            // Use built-in comical macOS novelty voices in interactive macOS builds for real spoken words!
            if (!Application.isBatchMode
                && (Application.platform == RuntimePlatform.OSXPlayer || Application.platform == RuntimePlatform.OSXEditor)
                && TrySpeakMacNoveltyVoice(clean, persona))
            {
                PlayTinyCartoonPop(persona);
                return true;
            }

            // Cross-platform (Windows/Linux/fallback/tests): pure-C# procedural cartoon formant speech!
            float[] samples = SynthesizeFunnySamples(clean, persona, SampleRate);
            if (samples == null || samples.Length == 0)
                return false;

            _activeClip = AudioClip.Create($"SillyTts_{persona}", samples.Length, 1, SampleRate, false);
            _activeClip.SetData(samples, 0);
            if (_audioSource != null)
            {
                _audioSource.clip = _activeClip;
                _audioSource.volume = ResolveSfxVolume();
                _audioSource.Play();
            }
            return true;
        }

        private float ResolveSfxVolume()
        {
            float vol = PlayerPrefs.GetFloat("SFX_Volume", 0.85f);
            return Mathf.Clamp(vol, 0.15f, 1.0f);
        }

        private void PlayTinyCartoonPop(int persona)
        {
            if (_audioSource == null) return;
            float[] pop = SynthesizePopSamples(persona, SampleRate);
            _activeClip = AudioClip.Create("SillyChatPop", pop.Length, 1, SampleRate, false);
            _activeClip.SetData(pop, 0);
            _audioSource.clip = _activeClip;
            _audioSource.volume = ResolveSfxVolume() * 0.55f;
            _audioSource.Play();
        }

        private bool TrySpeakMacNoveltyVoice(string cleanText, int persona)
        {
            const string sayPath = "/usr/bin/say";
            if (!File.Exists(sayPath)) return false;

            // Strip any leading dashes so text is never interpreted as a CLI flag
            string safeSpeech = cleanText.TrimStart('-').Trim();
            if (string.IsNullOrEmpty(safeSpeech)) return false;

            // Expand common chat slang into extra-funny spoken forms
            safeSpeech = ExpandComicalSlang(safeSpeech);

            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = sayPath,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardError = true,
                    RedirectStandardOutput = false
                };
                psi.ArgumentList.Add("-v");
                psi.ArgumentList.Add(MacNoveltyVoices[persona]);
                psi.ArgumentList.Add("-r");
                psi.ArgumentList.Add(MacSpeechRates[persona].ToString());
                psi.ArgumentList.Add(safeSpeech);

                _activeOsProcess = Process.Start(psi);
                return _activeOsProcess != null;
            }
            catch
            {
                _activeOsProcess = null;
                return false;
            }
        }

        private void KillOsProcessSafe()
        {
            if (_activeOsProcess == null) return;
            try
            {
                if (!_activeOsProcess.HasExited)
                    _activeOsProcess.Kill();
            }
            catch { }
            try
            {
                _activeOsProcess.Dispose();
            }
            catch { }
            _activeOsProcess = null;
        }

        public static string ExpandComicalSlang(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            string[] tokens = text.Split(' ');
            var sb = new StringBuilder(text.Length + 24);
            for (int i = 0; i < tokens.Length; i++)
            {
                if (i > 0) sb.Append(' ');
                string t = tokens[i];
                string low = t.ToLowerInvariant();
                if (low == "gg" || low == "gg!") sb.Append("gee gee!");
                else if (low == "lol" || low == "lol!") sb.Append("lawl!");
                else if (low == "lmao") sb.Append("el em ay oh!");
                else if (low == "ez" || low == "ez!") sb.Append("easy peasy!");
                else if (low == "rip" || low == "rip!") sb.Append("rest in spaghetti!");
                else if (low == "wtf") sb.Append("what the honk!");
                else if (low == "omg") sb.Append("oh my gears!");
                else sb.Append(t);
            }
            return sb.ToString();
        }

        private static float[] SynthesizePopSamples(int persona, int sr)
        {
            int count = (int)(sr * 0.085f);
            float[] buf = new float[count];
            float f0 = 360f + persona * 85f;
            float phase = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / count;
                float freq = Mathf.Lerp(f0, f0 * 1.95f, t);
                phase += 2f * Mathf.PI * freq / sr;
                float env = Mathf.Sin(t * Mathf.PI) * (1f - t * 0.35f);
                buf[i] = Mathf.Sin(phase) * env * 0.45f;
            }
            return buf;
        }

        /// <summary>
        /// Pure-C# procedural cartoon formant-vowel speech synthesizer (4 hilarious personas).
        /// Tested directly in EditMode and PlayMode for deterministic non-silent silly audio!
        /// </summary>
        public static float[] SynthesizeFunnySamples(string text, int voiceStyle, int sampleRate = SampleRate)
        {
            if (string.IsNullOrWhiteSpace(text))
                return Array.Empty<float>();

            int persona = ((voiceStyle % 4) + 4) % 4;
            int maxSamples = Mathf.Max(sampleRate / 4, (int)(sampleRate * MaxProceduralSeconds));

            // Persona base pitches & silly timbre parameters:
            // 0: Helium Squeaker | 1: Moonbase Wobble Robot | 2: Goofy Duck Kazoo | 3: Grumpy Tuba Giant
            float[] basePitches = { 355f, 165f, 255f, 112f };
            float[] charDurs    = { 0.056f, 0.068f, 0.062f, 0.076f };
            float[] vibRates    = { 15f, 28f, 19f, 8.5f };
            float[] vibDepths   = { 0.08f, 0.14f, 0.11f, 0.06f };

            float basePitch = basePitches[persona];
            float charDur = charDurs[persona];
            float vibRate = vibRates[persona];
            float vibDepth = vibDepths[persona];

            bool isQuestion = text.Contains("?");
            bool isExcited = text.Contains("!");
            string lower = text.ToLowerInvariant();
            bool hasLaugh = lower.Contains("lol") || lower.Contains("haha") || lower.Contains("jaja");

            // Estimate total sample count cleanly
            int estSamples = 0;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c == ' ' || c == ',' || c == '.') estSamples += (int)(sampleRate * 0.045f);
                else if (char.IsLetterOrDigit(c)) estSamples += (int)(sampleRate * charDur);
            }
            if (hasLaugh) estSamples += (int)(sampleRate * 0.24f);
            int totalSamples = Mathf.Clamp(estSamples, (int)(sampleRate * 0.12f), maxSamples);
            float[] buffer = new float[totalSamples];

            int writeIdx = 0;
            float ph0 = 0f, phF1 = 0f, phF2 = 0f;
            uint rng = (uint)(text.GetHashCode() ^ (persona * 7919) ^ 0x5A17);

            for (int i = 0; i < text.Length && writeIdx < totalSamples; i++)
            {
                char ch = char.ToLowerInvariant(text[i]);
                if (ch == ' ' || ch == ',' || ch == '.')
                {
                    writeIdx += (int)(sampleRate * 0.042f);
                    continue;
                }
                if (!char.IsLetterOrDigit(ch))
                    continue;

                float progress = (float)i / Mathf.Max(1, text.Length - 1);
                int segLen = Mathf.Min((int)(sampleRate * charDur), totalSamples - writeIdx);
                if (segLen <= 0) break;

                // Map letter to formant frequencies (F1, F2) + consonant noise flag
                GetLetterFormants(ch, out float f1, out float f2, out bool isSibilant, out bool isPlosive);

                // Pitch contour: playful bounce per syllable, rising squeak on '?', bold jump on '!'
                float letterOffset = ((ch - 'a') % 7 - 3) * 0.055f;
                float contour = 1.0f + letterOffset;
                if (isQuestion) contour += progress * 0.32f;
                if (isExcited) contour += 0.14f + Mathf.Sin(progress * Mathf.PI) * 0.18f;
                if (persona == 1) // Robot stepped quantization!
                    contour = Mathf.Round(contour * 6f) / 6f;

                float pitchScale = persona == 0 ? 1.35f : (persona == 3 ? 0.68f : 1.0f);
                float segF0 = basePitch * contour;
                float segF1 = f1 * pitchScale;
                float segF2 = f2 * pitchScale;

                for (int s = 0; s < segLen; s++)
                {
                    float localT = (float)s / segLen;
                    float globalT = (float)(writeIdx + s) / sampleRate;

                    // Fast cartoon vibrato & silly slide
                    float vibrato = 1f + Mathf.Sin(2f * Mathf.PI * vibRate * globalT) * vibDepth;
                    float slide = (persona == 3) ? (1f - localT * 0.14f) : (1f + Mathf.Sin(localT * Mathf.PI) * 0.08f);
                    float f0 = segF0 * vibrato * slide;

                    ph0 += 2f * Mathf.PI * f0 / sampleRate;
                    phF1 += 2f * Mathf.PI * segF1 / sampleRate;
                    phF2 += 2f * Mathf.PI * segF2 / sampleRate;

                    // Glottal buzz wave (sawtooth-ish harmonics) modulated by dual formants
                    float buzz = (Mathf.Sin(ph0) + 0.55f * Mathf.Sin(ph0 * 2f) + 0.30f * Mathf.Sin(ph0 * 3f)) * 0.54f;
                    float formant = 0.55f * Mathf.Sin(phF1) + 0.35f * Mathf.Sin(phF2);
                    float voice = buzz * (0.60f + 0.45f * formant);

                    if (persona == 1) // Metallic robotic ring-mod!
                        voice *= (0.72f + 0.28f * Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 62f * globalT)));
                    else if (persona == 2) // Quacky nasal square pinch!
                        voice = Mathf.Clamp(voice * 1.45f, -0.75f, 0.75f);

                    if (isSibilant)
                    {
                        rng = rng * 1664525u + 1013904223u;
                        float noise = ((rng >> 16) / 32768f) - 1f;
                        voice = voice * 0.35f + noise * 0.38f;
                    }
                    else if (isPlosive && localT < 0.22f)
                    {
                        voice *= 1.35f;
                    }

                    // Crisp cartoon envelope (quick attack + snappy decay)
                    float attack = Mathf.Clamp01(localT / 0.14f);
                    float release = Mathf.Clamp01((1f - localT) / 0.20f);
                    float env = attack * release;

                    buffer[writeIdx + s] = Mathf.Clamp(voice * env * 0.72f, -0.88f, 0.88f);
                }
                writeIdx += segLen;
            }

            // Bonus goofy cartoon boing-squeak tag on laughs ("lol" / "haha" / "jaja")!
            if (hasLaugh && writeIdx < totalSamples - 100)
            {
                int tail = totalSamples - writeIdx;
                float phase = 0f;
                for (int s = 0; s < tail; s++)
                {
                    float t = (float)s / tail;
                    float freq = basePitch * (1.25f + Mathf.Sin(t * Mathf.PI * 3f) * 0.45f);
                    phase += 2f * Mathf.PI * freq / sampleRate;
                    float env = Mathf.Sin(t * Mathf.PI);
                    buffer[writeIdx + s] = Mathf.Sin(phase) * env * 0.55f;
                }
            }

            return buffer;
        }

        private static void GetLetterFormants(char ch, out float f1, out float f2, out bool isSibilant, out bool isPlosive)
        {
            isSibilant = false;
            isPlosive = false;
            switch (ch)
            {
                case 'a': case 'à': case 'á': f1 = 730f; f2 = 1090f; return;
                case 'e': case 'è': case 'é': f1 = 530f; f2 = 1840f; return;
                case 'i': case 'í': case 'y': f1 = 270f; f2 = 2290f; return;
                case 'o': case 'ò': case 'ó': f1 = 570f; f2 = 840f;  return;
                case 'u': case 'ú':           f1 = 300f; f2 = 870f;  return;
                case 's': case 'z': case 'x': case 'f': case 'h': case 'ç':
                    f1 = 420f; f2 = 2400f; isSibilant = true; return;
                case 'p': case 'b': case 't': case 'd': case 'k': case 'g': case 'c':
                    f1 = 480f; f2 = 1520f; isPlosive = true; return;
                default:
                    f1 = 440f; f2 = 1350f; return;
            }
        }
    }
}
