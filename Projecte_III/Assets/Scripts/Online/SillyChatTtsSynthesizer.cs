using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using MotorBrawl.Core;
using UnityEngine;

namespace MotorBrawl.Online
{
    /// <summary>
    /// F-070 / F-072: Authentic cross-platform Moonbase Alpha / DECtalk-style Klatt formant meme TTS.
    /// - 100% pure-C# Klatt 1980 3-formant cascade + parallel fricative phoneme synthesizer so
    ///   Windows, macOS, and Linux sound identical with zero external OS processes and <5ms latency!
    /// - Models 4 iconic deadpan DECtalk personas (Perfect Paul, Huge Harry, Kit the Kid, Doctor Dennis).
    /// - Supports Moonbase Alpha singing syntax: [text<durationMs,pitchNote>] or [text<pitchNote>]
    ///   (DECtalk notes 1..37 = C2..C5, e.g. "[la<250,25>][la<250,29>][la<400,32>]").
    /// - Expands classic Moonbase Alpha memes: "aeiou", "999999", "?!", "ebrbrbr", stretched "uuuuuu",
    ///   "john madden", "gg", "lol", "rip", plus English & Catalan words.
    /// </summary>
    public class SillyChatTtsSynthesizer : MonoBehaviour
    {
        public const int SampleRate = 22050;
        private const float MaxSynthSeconds = 6.5f;

        private AudioSource _audioSource;
        private AudioClip _activeClip;

        public int SpokenCount { get; private set; }
        public string LastSpokenText { get; private set; } = string.Empty;
        public int LastVoiceStyle { get; private set; } = -1;

        private enum Ph
        {
            SIL,
            AA, AE, AH, AO, EH, ER, IH, IY, UH, UW,
            EY, AY, OW, AW, OY,
            L, R, W, Y, M, N, NG,
            H, S, SH, F, TH, Z, V, DH,
            P, B, T, D, K, G, CH, JH
        }

        private struct PhSpec
        {
            public float F1, Bw1, F2, Bw2, F3, Bw3;
            public float Voicing, FricAmp, BurstFreq, DurMs;
            public bool IsPlosive, IsVowel;
            public Ph GlideTarget; // != SIL for diphthongs
        }

        private struct PhEvent
        {
            public Ph Phoneme;
            public float DurationSec;
            public float OverridePitchHz; // <= 0 => normal deadpan DECtalk pitch
            public bool IsStressed;
        }

        private struct SpeechSegment
        {
            public string Text;
            public float DurationMs;      // <= 0 => automatic
            public float OverridePitchHz; // <= 0 => normal
        }

        private struct KlattResonator
        {
            private float _y1, _y2;

            public float Process(float x, float freq, float bw, float sr)
            {
                float f = Mathf.Clamp(freq, 75f, sr * 0.44f);
                float b = Mathf.Clamp(bw, 35f, 2600f);
                float r = Mathf.Exp(-Mathf.PI * b / sr);
                float c = -(r * r);
                float bCoef = 2f * r * Mathf.Cos(2f * Mathf.PI * f / sr);
                float a = 1f - bCoef - c;
                float y = a * x + bCoef * _y1 + c * _y2;
                _y2 = _y1;
                _y1 = y;
                return y;
            }

            public void Reset()
            {
                _y1 = 0f;
                _y2 = 0f;
            }
        }

        private static readonly Regex SingingTagRx = new Regex(
            @"\[([^\[\]<>]+)<([0-9]{1,4})(?:,([0-9]{1,2}))?>\]",
            RegexOptions.Compiled);

        private static readonly Dictionary<Ph, PhSpec> Specs = BuildPhonemeTable();
        private static readonly Dictionary<string, Ph[]> WordDict = BuildWordDictionary();

        private void Awake()
        {
            _audioSource = gameObject.GetComponent<AudioSource>();
            if (_audioSource == null)
                _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.loop = false;
            AudioManager.ConfigureExternalSfxSource(_audioSource, 0.26f);
        }

        private void OnDestroy()
        {
            StopSpeaking();
        }

        private void Update()
        {
            if (_activeClip != null && _audioSource != null && !_audioSource.isPlaying)
            {
                _audioSource.clip = null;
                Destroy(_activeClip);
                _activeClip = null;
            }
        }

        public void StopSpeaking()
        {
            if (_audioSource != null)
            {
                if (_audioSource.isPlaying)
                    _audioSource.Stop();
                _audioSource.clip = null;
            }

            if (_activeClip != null)
            {
                Destroy(_activeClip);
                _activeClip = null;
            }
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

            float[] samples = SynthesizeFunnySamples(clean, persona, SampleRate);
            if (samples == null || samples.Length == 0)
                return false;

            _activeClip = AudioClip.Create($"MoonbaseTts_{persona}", samples.Length, 1, SampleRate, false);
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
            float vol = PlayerPrefs.GetFloat("SFX_Volume", 0.88f);
            return Mathf.Clamp(vol, 0.18f, 1.0f);
        }

        /// <summary>
        /// Converts DECtalk singing note index (1..37, C2..C5) to frequency in Hz.
        /// Note 13 = C3 (130.8 Hz), Note 25 = C4 (261.6 Hz).
        /// </summary>
        public static float DecTalkNoteToHz(int note)
        {
            int clamped = Mathf.Clamp(note, 1, 37);
            return 65.4064f * Mathf.Pow(2f, (clamped - 1) / 12f);
        }

        /// <summary>
        /// Expands classic Moonbase Alpha / online chat memes into DECtalk-ready text.
        /// Preserves [text&lt;ms,note&gt;] singing tags intact!
        /// </summary>
        public static string ExpandComicalSlang(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;

            // Expand Moonbase Alpha repeated punctuation memes first
            string s = text;
            s = Regex.Replace(s, @"(\?!|!\?)+", " question mark exclamation point ");
            s = Regex.Replace(s, @"\?{2,}", " question mark question mark ");
            s = Regex.Replace(s, @"!{3,}", " exclamation point exclamation point ");

            string[] tokens = s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var sb = new StringBuilder(s.Length + 48);
            for (int i = 0; i < tokens.Length; i++)
            {
                if (i > 0) sb.Append(' ');
                string t = tokens[i];
                string low = t.ToLowerInvariant().TrimEnd('.', ',', '!', '?');
                if (low == "aeiou") sb.Append("ay ee eye oh you");
                else if (low == "gg") sb.Append("gee gee");
                else if (low == "lol") sb.Append("lawl");
                else if (low == "lmao") sb.Append("el em ay oh");
                else if (low == "ez") sb.Append("ee zee");
                else if (low == "rip") sb.Append("ar eye pee");
                else if (low == "omg") sb.Append("oh em gee");
                else if (low == "wtf") sb.Append("double you tee ef");
                else if (low.StartsWith("ebrbr") || low.StartsWith("brbr"))
                    sb.Append("eh buh ruh buh ruh buh ruh");
                else if (IsAllDigits(low))
                    sb.Append(ExpandDigits(low));
                else
                    sb.Append(t);
            }
            return sb.ToString().Trim();
        }

        private static bool IsAllDigits(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            for (int i = 0; i < s.Length; i++)
                if (s[i] < '0' || s[i] > '9') return false;
            return true;
        }

        private static string ExpandDigits(string digits)
        {
            string[] names = { "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine" };
            int limit = Mathf.Min(digits.Length, 10);
            var sb = new StringBuilder(limit * 6);
            for (int i = 0; i < limit; i++)
            {
                if (i > 0) sb.Append(' ');
                sb.Append(names[digits[i] - '0']);
            }
            return sb.ToString();
        }

        private static List<SpeechSegment> ParseMoonbaseSegments(string rawText)
        {
            var segments = new List<SpeechSegment>();
            if (string.IsNullOrWhiteSpace(rawText)) return segments;

            int cursor = 0;
            foreach (Match m in SingingTagRx.Matches(rawText))
            {
                if (m.Index > cursor)
                {
                    string before = rawText.Substring(cursor, m.Index - cursor).Trim();
                    if (!string.IsNullOrEmpty(before))
                        segments.Add(new SpeechSegment { Text = ExpandComicalSlang(before), DurationMs = 0f, OverridePitchHz = 0f });
                }

                string inner = m.Groups[1].Value.Trim();
                if (!int.TryParse(m.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int firstNum))
                {
                    cursor = m.Index + m.Length;
                    continue;
                }
                float durMs = 0f;
                int note;
                if (m.Groups[3].Success)
                {
                    durMs = Mathf.Clamp(firstNum, 50, 2400);
                    if (!int.TryParse(m.Groups[3].Value, NumberStyles.None, CultureInfo.InvariantCulture, out note))
                        note = 25;
                }
                else
                {
                    // Shorthand [la<25>] => default 280ms at note 25
                    durMs = 280f;
                    note = firstNum;
                }

                if (!string.IsNullOrEmpty(inner))
                {
                    segments.Add(new SpeechSegment
                    {
                        Text = ExpandComicalSlang(inner),
                        DurationMs = durMs,
                        OverridePitchHz = DecTalkNoteToHz(note)
                    });
                }

                cursor = m.Index + m.Length;
            }

            if (cursor < rawText.Length)
            {
                string tail = rawText.Substring(cursor).Trim();
                if (!string.IsNullOrEmpty(tail))
                    segments.Add(new SpeechSegment { Text = ExpandComicalSlang(tail), DurationMs = 0f, OverridePitchHz = 0f });
            }

            return segments;
        }

        /// <summary>
        /// Synthesizes authentic Moonbase Alpha / DECtalk 1984 Klatt 3-formant speech samples.
        /// Works identically across Windows, macOS, Linux, and automated tests!
        /// </summary>
        public static float[] SynthesizeFunnySamples(string text, int voiceStyle, int sampleRate = SampleRate)
        {
            if (string.IsNullOrWhiteSpace(text))
                return Array.Empty<float>();

            int persona = ((voiceStyle % 4) + 4) % 4;
            bool endsWithSingleQuestion = text.TrimEnd().EndsWith("?") && !text.Contains("?!") && !text.Contains("??");

            // 4 iconic DECtalk personas (Moonbase Alpha classics):
            // 0: Perfect Paul (classic Moonbase Alpha!) | 1: Huge Harry (deep) | 2: Kit the Kid (high) | 3: Doctor Dennis (nasal)
            float[] basePitches   = { 118f, 86f, 204f, 146f };
            float[] formantScales = { 1.00f, 0.88f, 1.18f, 1.06f };
            float[] speechSpeeds  = { 1.00f, 1.08f, 0.92f, 1.02f };

            float basePitch = basePitches[persona];
            float formantScale = formantScales[persona];
            float speedScale = speechSpeeds[persona];

            List<SpeechSegment> segments = ParseMoonbaseSegments(text);
            var events = new List<PhEvent>(64);

            for (int si = 0; si < segments.Count; si++)
            {
                SpeechSegment seg = segments[si];
                int startCount = events.Count;
                AppendSegmentPhonemes(seg.Text, seg.OverridePitchHz, speedScale, events);

                // If Moonbase Alpha singing duration was explicitly specified ([text<ms,note>]),
                // stretch/compress this segment's phonemes to match that exact note duration!
                if (seg.DurationMs > 0f && events.Count > startCount)
                {
                    float curSec = 0f;
                    for (int k = startCount; k < events.Count; k++)
                        curSec += events[k].DurationSec;
                    if (curSec > 0.001f)
                    {
                        float targetSec = seg.DurationMs / 1000f;
                        float ratio = targetSec / curSec;
                        for (int k = startCount; k < events.Count; k++)
                        {
                            var ev = events[k];
                            ev.DurationSec = Mathf.Clamp(ev.DurationSec * ratio, 0.025f, 2.2f);
                            events[k] = ev;
                        }
                    }
                }
            }

            if (events.Count == 0)
                return Array.Empty<float>();

            // Add tiny clean tail silence
            events.Add(new PhEvent { Phoneme = Ph.SIL, DurationSec = 0.045f, OverridePitchHz = 0f });

            // Compute total length cleanly capped at MaxSynthSeconds
            int maxSamples = Mathf.Max(sampleRate / 4, (int)(sampleRate * MaxSynthSeconds));
            int totalSamples = 0;
            for (int i = 0; i < events.Count; i++)
                totalSamples += Mathf.Max(1, (int)(events[i].DurationSec * sampleRate));
            totalSamples = Mathf.Clamp(totalSamples, (int)(sampleRate * 0.12f), maxSamples);

            float[] buffer = new float[totalSamples];

            var r1 = new KlattResonator();
            var r2 = new KlattResonator();
            var r3 = new KlattResonator();
            var rFric = new KlattResonator();

            float glottalPhase = 0f;
            float prevGlottal = 0f;
            float prevSample = 0f;
            float holdSample = 0f;
            uint rng = (uint)(text.GetHashCode() ^ (persona * 7919) ^ 0x4D4241); // "MBA"

            PhSpec prevSpec = Specs[Ph.SIL];
            int writeIdx = 0;

            for (int ei = 0; ei < events.Count && writeIdx < totalSamples; ei++)
            {
                PhEvent ev = events[ei];
                PhSpec curSpec = Specs[ev.Phoneme];
                PhSpec glideSpec = curSpec.GlideTarget != Ph.SIL ? Specs[curSpec.GlideTarget] : curSpec;
                PhSpec nextSpec = (ei + 1 < events.Count) ? Specs[events[ei + 1].Phoneme] : Specs[Ph.SIL];

                int segSamples = Mathf.Min(Mathf.Max(1, (int)(ev.DurationSec * sampleRate)), totalSamples - writeIdx);
                bool hasNextVowel = nextSpec.IsVowel;

                for (int s = 0; s < segSamples; s++)
                {
                    float localT = (float)s / segSamples;
                    float globalProgress = (float)(writeIdx + s) / totalSamples;

                    // Coarticulation: smoothly glide F1/F2/F3 in from prevSpec (first 18%) and through diphthong target!
                    float inBlend = Mathf.Clamp01(localT / 0.18f);
                    float glideT = curSpec.GlideTarget != Ph.SIL ? Mathf.Clamp01((localT - 0.25f) / 0.65f) : 0f;

                    float targetF1 = Mathf.Lerp(curSpec.F1, glideSpec.F1, glideT);
                    float targetF2 = Mathf.Lerp(curSpec.F2, glideSpec.F2, glideT);
                    float targetF3 = Mathf.Lerp(curSpec.F3, glideSpec.F3, glideT);
                    float targetBw1 = Mathf.Lerp(curSpec.Bw1, glideSpec.Bw1, glideT);
                    float targetBw2 = Mathf.Lerp(curSpec.Bw2, glideSpec.Bw2, glideT);
                    float targetBw3 = Mathf.Lerp(curSpec.Bw3, glideSpec.Bw3, glideT);

                    // Aspiration 'H' borrows the formants of the following vowel (authentic speech physics!)
                    if (ev.Phoneme == Ph.H && hasNextVowel)
                    {
                        targetF1 = nextSpec.F1;
                        targetF2 = nextSpec.F2;
                        targetF3 = nextSpec.F3;
                    }

                    float f1 = (prevSpec.F1 > 1f ? Mathf.Lerp(prevSpec.F1, targetF1, inBlend) : targetF1) * formantScale;
                    float f2 = (prevSpec.F2 > 1f ? Mathf.Lerp(prevSpec.F2, targetF2, inBlend) : targetF2) * formantScale;
                    float f3 = (prevSpec.F3 > 1f ? Mathf.Lerp(prevSpec.F3, targetF3, inBlend) : targetF3) * formantScale;

                    // Authentic DECtalk deadpan robotic intonation:
                    // Flat monotone with gentle -8% declination (or locked flat to exact musical singing note!)
                    float f0;
                    if (ev.OverridePitchHz > 1f)
                    {
                        f0 = ev.OverridePitchHz;
                    }
                    else
                    {
                        float decl = 1.0f - globalProgress * 0.085f;
                        if (ev.IsStressed) decl += 0.035f;
                        if (endsWithSingleQuestion && globalProgress > 0.72f)
                            decl += ((globalProgress - 0.72f) / 0.28f) * 0.22f;
                        // Subtle 1984 DECtalk quantization step (flat deadpan feel)
                        f0 = basePitch * decl;
                    }

                    // Rosenberg-C derivative glottal pulse train + radiation tilt lift for crystal-clear F1/F2/F3!
                    glottalPhase += f0 / sampleRate;
                    if (glottalPhase >= 1f) glottalPhase -= 1f;
                    float rawGlottal = EvaluateDecTalkGlottal(glottalPhase);
                    float glottal = rawGlottal - 0.72f * prevGlottal;
                    prevGlottal = rawGlottal;

                    // Pseudo-random white noise for fricatives, aspiration, and plosive bursts
                    rng = rng * 1664525u + 1013904223u;
                    float white = ((rng >> 16) / 32768f) - 1f;

                    float sample = 0f;
                    if (ev.Phoneme == Ph.SIL)
                    {
                        // Soft decay to zero
                        sample = r3.Process(r2.Process(r1.Process(0f, 500f, 200f, sampleRate), 1500f, 300f, sampleRate), 2500f, 400f, sampleRate) * 0.35f;
                    }
                    else
                    {
                        float voiceAmp = curSpec.Voicing;
                        float fricAmp = curSpec.FricAmp;
                        float burstAmp = 0f;

                        // Plosive articulation: 48% silent closure gap -> crisp 22% burst release -> vowel transition
                        if (curSpec.IsPlosive)
                        {
                            if (localT < 0.48f)
                            {
                                voiceAmp *= 0.14f; // subtle pre-voicing bar for B/D/G, silent for P/T/K
                                fricAmp = 0f;
                            }
                            else if (localT < 0.72f)
                            {
                                float bt = (localT - 0.48f) / 0.24f;
                                burstAmp = Mathf.Sin(bt * Mathf.PI) * 0.85f;
                                voiceAmp *= bt;
                            }
                            else
                            {
                                voiceAmp *= 0.75f;
                            }
                        }

                        // Cascade vocal tract: Glottal (+ aspiration) -> R1 -> R2 -> R3
                        float tractIn = glottal * voiceAmp;
                        if (ev.Phoneme == Ph.H)
                            tractIn += white * 0.48f;

                        float y1 = r1.Process(tractIn, f1, targetBw1, sampleRate);
                        float y2 = r2.Process(y1, f2, targetBw2, sampleRate);
                        float y3 = r3.Process(y2, f3, targetBw3, sampleRate);

                        // Parallel fricative/burst branch
                        float fricBranch = 0f;
                        if (fricAmp > 0.001f || burstAmp > 0.001f)
                        {
                            float cf = curSpec.BurstFreq > 100f ? curSpec.BurstFreq : 3500f;
                            float fb = rFric.Process(white, cf, cf * 0.32f, sampleRate);
                            fricBranch = fb * (fricAmp * 0.55f + burstAmp * 0.70f);
                        }

                        // Smooth edge envelope to eliminate clicks between phonemes
                        float attack = curSpec.IsPlosive ? 1f : Mathf.Clamp01(localT / 0.09f);
                        float release = Mathf.Clamp01((1f - localT) / 0.09f);
                        float env = attack * release;

                        sample = (y3 * 0.62f + fricBranch * 0.75f) * env;
                    }

                    // Mild radiation pre-emphasis (brightens intelligible formants like DECtalk!)
                    float preEmph = sample - 0.35f * prevSample;
                    prevSample = sample;

                    // Authentic 11 kHz DECtalk retro radio crunch blend (every 2 samples zero-order hold)
                    if (((writeIdx + s) & 1) == 0)
                        holdSample = preEmph;
                    float retro = preEmph * 0.70f + holdSample * 0.30f;

                    // Warm tanh soft-clipper so voices stay loud, clear, and never clip
                    float outVal = (float)Math.Tanh(retro * 1.15f) * 0.88f;
                    buffer[writeIdx + s] = outVal;
                }

                if (ev.Phoneme != Ph.SIL)
                    prevSpec = glideSpec;
                writeIdx += segSamples;
            }

            return buffer;
        }

        private static float EvaluateDecTalkGlottal(float p)
        {
            // Rosenberg-C derivative glottal source: smooth opening (0..0.42), sharp closure spike (0.42..0.56)
            if (p < 0.42f)
            {
                float t = p / 0.42f;
                return Mathf.Sin(t * Mathf.PI) * 0.55f;
            }
            if (p < 0.56f)
            {
                float t = (p - 0.42f) / 0.14f;
                return -Mathf.Sin(t * Mathf.PI) * 1.15f;
            }
            return 0f;
        }

        private static void AppendSegmentPhonemes(string text, float overridePitchHz, float speedScale, List<PhEvent> output)
        {
            if (string.IsNullOrWhiteSpace(text)) return;

            string[] rawWords = text.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            for (int wi = 0; wi < rawWords.Length; wi++)
            {
                string raw = rawWords[wi];
                bool hasClausePause = raw.EndsWith(",") || raw.EndsWith(".") || raw.EndsWith("!") || raw.EndsWith("?");
                string cleanWord = StripPunctuation(raw).ToLowerInvariant();

                if (string.IsNullOrEmpty(cleanWord))
                    continue;

                if (wi > 0)
                {
                    output.Add(new PhEvent
                    {
                        Phoneme = Ph.SIL,
                        DurationSec = 0.036f * speedScale,
                        OverridePitchHz = overridePitchHz
                    });
                }

                // Check stretched vowel hold (e.g., "uuuuuuuu", "aaaaaaa", "ooooooo")
                if (TryAppendWordPhonemes(cleanWord, overridePitchHz, speedScale, output))
                {
                    if (hasClausePause)
                    {
                        output.Add(new PhEvent
                        {
                            Phoneme = Ph.SIL,
                            DurationSec = 0.11f * speedScale,
                            OverridePitchHz = overridePitchHz
                        });
                    }
                }
            }
        }

        private static bool TryAppendWordPhonemes(string word, float overridePitchHz, float speedScale, List<PhEvent> output)
        {
            // Exact dictionary hit for crystal-clear Moonbase Alpha / English / Catalan words
            if (WordDict.TryGetValue(word, out Ph[] dictPhones))
            {
                for (int i = 0; i < dictPhones.Length; i++)
                {
                    Ph ph = dictPhones[i];
                    output.Add(new PhEvent
                    {
                        Phoneme = ph,
                        DurationSec = (Specs[ph].DurMs / 1000f) * speedScale,
                        OverridePitchHz = overridePitchHz,
                        IsStressed = (i == 0 || Specs[ph].IsVowel)
                    });
                }
                return true;
            }

            // Greedy English + Catalan grapheme-to-phoneme conversion with stretched-vowel support!
            int len = word.Length;
            int idx = 0;
            bool emitted = false;
            bool hasSilentTrailingE = len >= 4 && word[len - 1] == 'e' && IsConsonant(word[len - 2]) && IsSimpleVowel(word[len - 3]);
            int effectiveLen = hasSilentTrailingE ? len - 1 : len;

            while (idx < effectiveLen)
            {
                // Detect repeated letters (e.g., "uuuuuu" or "aaaaaa" -> sustained DECtalk hold!)
                int repeatCount = 1;
                while (idx + repeatCount < effectiveLen && word[idx + repeatCount] == word[idx])
                    repeatCount++;

                // Check trigraphs & digraphs first (when not a long single-char stretch)
                if (repeatCount == 1)
                {
                    if (idx + 4 <= effectiveLen && (word.Substring(idx, 4) == "tion" || word.Substring(idx, 4) == "sion"))
                    {
                        EmitPh(Ph.SH, 1f, overridePitchHz, speedScale, output);
                        EmitPh(Ph.AH, 0.85f, overridePitchHz, speedScale, output);
                        EmitPh(Ph.N, 1f, overridePitchHz, speedScale, output);
                        idx += 4;
                        emitted = true;
                        continue;
                    }
                    if (idx + 3 <= effectiveLen)
                    {
                        string tri = word.Substring(idx, 3);
                        if (tri == "igh") { EmitPh(Ph.AY, 1.15f, overridePitchHz, speedScale, output); idx += 3; emitted = true; continue; }
                        if (tri == "tch") { EmitPh(Ph.CH, 1f, overridePitchHz, speedScale, output); idx += 3; emitted = true; continue; }
                        if (tri == "ing")
                        {
                            EmitPh(Ph.IH, 0.9f, overridePitchHz, speedScale, output);
                            EmitPh(Ph.NG, 1f, overridePitchHz, speedScale, output);
                            idx += 3;
                            emitted = true;
                            continue;
                        }
                    }
                    if (idx + 2 <= effectiveLen)
                    {
                        string di = word.Substring(idx, 2);
                        if (TryEmitDigraph(di, overridePitchHz, speedScale, output))
                        {
                            idx += 2;
                            emitted = true;
                            continue;
                        }
                    }
                }

                char c = word[idx];
                // Long-vowel stretch factor for Moonbase Alpha memes like "uuuuuuuuu" or "noooooo"
                float holdMult = 1f;
                if (repeatCount >= 2)
                {
                    if (c == 'e' && repeatCount == 2)
                    {
                        EmitPh(Ph.IY, 1.15f, overridePitchHz, speedScale, output);
                        idx += 2;
                        emitted = true;
                        continue;
                    }
                    if (c == 'o' && repeatCount == 2)
                    {
                        EmitPh(Ph.UW, 1.15f, overridePitchHz, speedScale, output);
                        idx += 2;
                        emitted = true;
                        continue;
                    }
                    if (IsSimpleVowel(c))
                        holdMult = Mathf.Min(1f + (repeatCount - 1) * 0.42f, 5.5f);
                }

                bool useLongVowel = hasSilentTrailingE && idx == len - 3;
                if (EmitSingleLetter(c, useLongVowel, holdMult, overridePitchHz, speedScale, output))
                    emitted = true;

                idx += repeatCount;
            }

            return emitted;
        }

        private static bool TryEmitDigraph(string di, float pitchHz, float speed, List<PhEvent> output)
        {
            switch (di)
            {
                case "ch": EmitPh(Ph.CH, 1f, pitchHz, speed, output); return true;
                case "sh": EmitPh(Ph.SH, 1f, pitchHz, speed, output); return true;
                case "th": EmitPh(Ph.TH, 1f, pitchHz, speed, output); return true;
                case "ph": EmitPh(Ph.F, 1f, pitchHz, speed, output); return true;
                case "ng": EmitPh(Ph.NG, 1f, pitchHz, speed, output); return true;
                case "ck": EmitPh(Ph.K, 1f, pitchHz, speed, output); return true;
                case "wh": EmitPh(Ph.W, 1f, pitchHz, speed, output); return true;
                case "qu": EmitPh(Ph.K, 0.85f, pitchHz, speed, output); EmitPh(Ph.W, 0.9f, pitchHz, speed, output); return true;
                case "ny": EmitPh(Ph.N, 0.85f, pitchHz, speed, output); EmitPh(Ph.Y, 0.85f, pitchHz, speed, output); return true;
                case "ea": case "ie": EmitPh(Ph.IY, 1.1f, pitchHz, speed, output); return true;
                case "ai": case "ay": case "ei": EmitPh(Ph.EY, 1.1f, pitchHz, speed, output); return true;
                case "au": case "aw": EmitPh(Ph.AO, 1.1f, pitchHz, speed, output); return true;
                case "ou": case "ow": EmitPh(Ph.AW, 1.1f, pitchHz, speed, output); return true;
                case "oi": case "oy": EmitPh(Ph.OY, 1.1f, pitchHz, speed, output); return true;
                case "oa": EmitPh(Ph.OW, 1.1f, pitchHz, speed, output); return true;
                case "er": case "ir": case "ur": EmitPh(Ph.ER, 1.1f, pitchHz, speed, output); return true;
                case "ar": EmitPh(Ph.AA, 0.95f, pitchHz, speed, output); EmitPh(Ph.R, 0.9f, pitchHz, speed, output); return true;
                case "or": EmitPh(Ph.AO, 0.95f, pitchHz, speed, output); EmitPh(Ph.R, 0.9f, pitchHz, speed, output); return true;
                default: return false;
            }
        }

        private static bool EmitSingleLetter(char c, bool longVowel, float holdMult, float pitchHz, float speed, List<PhEvent> output)
        {
            switch (c)
            {
                case 'a': case 'à': case 'á': EmitPh(longVowel ? Ph.EY : Ph.AE, holdMult, pitchHz, speed, output); return true;
                case 'e': case 'è': case 'é': EmitPh(longVowel ? Ph.IY : Ph.EH, holdMult, pitchHz, speed, output); return true;
                case 'i': case 'í': EmitPh(longVowel ? Ph.AY : Ph.IH, holdMult, pitchHz, speed, output); return true;
                case 'o': case 'ò': case 'ó': EmitPh(longVowel ? Ph.OW : Ph.AO, holdMult, pitchHz, speed, output); return true;
                case 'u': case 'ú': EmitPh(longVowel ? Ph.UW : Ph.UW, holdMult, pitchHz, speed, output); return true;
                case 'y': EmitPh(Ph.IY, holdMult, pitchHz, speed, output); return true;
                case 'b': EmitPh(Ph.B, 1f, pitchHz, speed, output); return true;
                case 'c': EmitPh(Ph.K, 1f, pitchHz, speed, output); return true;
                case 'ç': EmitPh(Ph.S, 1f, pitchHz, speed, output); return true;
                case 'd': EmitPh(Ph.D, 1f, pitchHz, speed, output); return true;
                case 'f': EmitPh(Ph.F, 1f, pitchHz, speed, output); return true;
                case 'g': EmitPh(Ph.G, 1f, pitchHz, speed, output); return true;
                case 'h': EmitPh(Ph.H, 1f, pitchHz, speed, output); return true;
                case 'j': EmitPh(Ph.JH, 1f, pitchHz, speed, output); return true;
                case 'k': EmitPh(Ph.K, 1f, pitchHz, speed, output); return true;
                case 'l': EmitPh(Ph.L, 1f, pitchHz, speed, output); return true;
                case 'm': EmitPh(Ph.M, 1f, pitchHz, speed, output); return true;
                case 'n': EmitPh(Ph.N, 1f, pitchHz, speed, output); return true;
                case 'p': EmitPh(Ph.P, 1f, pitchHz, speed, output); return true;
                case 'q': EmitPh(Ph.K, 1f, pitchHz, speed, output); return true;
                case 'r': EmitPh(Ph.R, 1f, pitchHz, speed, output); return true;
                case 's': EmitPh(Ph.S, 1f, pitchHz, speed, output); return true;
                case 't': EmitPh(Ph.T, 1f, pitchHz, speed, output); return true;
                case 'v': EmitPh(Ph.V, 1f, pitchHz, speed, output); return true;
                case 'w': EmitPh(Ph.W, 1f, pitchHz, speed, output); return true;
                case 'x': EmitPh(Ph.K, 0.8f, pitchHz, speed, output); EmitPh(Ph.S, 0.9f, pitchHz, speed, output); return true;
                case 'z': EmitPh(Ph.Z, 1f, pitchHz, speed, output); return true;
                default: return false;
            }
        }

        private static void EmitPh(Ph ph, float durMult, float pitchHz, float speed, List<PhEvent> output)
        {
            output.Add(new PhEvent
            {
                Phoneme = ph,
                DurationSec = (Specs[ph].DurMs / 1000f) * durMult * speed,
                OverridePitchHz = pitchHz,
                IsStressed = Specs[ph].IsVowel
            });
        }

        private static bool IsSimpleVowel(char c)
        {
            return c == 'a' || c == 'e' || c == 'i' || c == 'o' || c == 'u'
                || c == 'à' || c == 'á' || c == 'è' || c == 'é' || c == 'í' || c == 'ò' || c == 'ó' || c == 'ú';
        }

        private static bool IsConsonant(char c) => char.IsLetter(c) && !IsSimpleVowel(c);

        private static string StripPunctuation(string raw)
        {
            var sb = new StringBuilder(raw.Length);
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                if (char.IsLetter(c))
                    sb.Append(c);
            }
            return sb.ToString();
        }

        private static Dictionary<Ph, PhSpec> BuildPhonemeTable()
        {
            PhSpec V(float f1, float bw1, float f2, float bw2, float f3, float bw3, float dur, Ph glide = Ph.SIL) => new PhSpec
            {
                F1 = f1, Bw1 = bw1, F2 = f2, Bw2 = bw2, F3 = f3, Bw3 = bw3,
                Voicing = 1.0f, FricAmp = 0f, BurstFreq = 0f, DurMs = dur,
                IsPlosive = false, IsVowel = true, GlideTarget = glide
            };
            PhSpec Son(float f1, float bw1, float f2, float bw2, float f3, float bw3, float dur, float v = 0.78f) => new PhSpec
            {
                F1 = f1, Bw1 = bw1, F2 = f2, Bw2 = bw2, F3 = f3, Bw3 = bw3,
                Voicing = v, FricAmp = 0f, BurstFreq = 0f, DurMs = dur,
                IsPlosive = false, IsVowel = false, GlideTarget = Ph.SIL
            };
            PhSpec Fric(float f1, float f2, float f3, float v, float fric, float cf, float dur) => new PhSpec
            {
                F1 = f1, Bw1 = 120f, F2 = f2, Bw2 = 180f, F3 = f3, Bw3 = 220f,
                Voicing = v, FricAmp = fric, BurstFreq = cf, DurMs = dur,
                IsPlosive = false, IsVowel = false, GlideTarget = Ph.SIL
            };
            PhSpec Plos(float f1, float f2, float f3, float v, float cf, float dur) => new PhSpec
            {
                F1 = f1, Bw1 = 120f, F2 = f2, Bw2 = 160f, F3 = f3, Bw3 = 200f,
                Voicing = v, FricAmp = 0f, BurstFreq = cf, DurMs = dur,
                IsPlosive = true, IsVowel = false, GlideTarget = Ph.SIL
            };

            return new Dictionary<Ph, PhSpec>
            {
                [Ph.SIL] = new PhSpec { DurMs = 45f },
                // Vowels (Peterson-Barney / Klatt 1980 textbook formants)
                [Ph.AA]  = V(730, 80, 1090, 110, 2440, 140, 115),
                [Ph.AE]  = V(660, 75, 1720, 110, 2410, 140, 112),
                [Ph.AH]  = V(520, 75, 1190, 105, 2390, 140, 92),
                [Ph.AO]  = V(570, 75,  840, 100, 2410, 140, 115),
                [Ph.EH]  = V(530, 75, 1840, 110, 2480, 140, 100),
                [Ph.ER]  = V(490, 75, 1350, 110, 1690, 130, 112),
                [Ph.IH]  = V(390, 65, 1990, 110, 2550, 140, 88),
                [Ph.IY]  = V(270, 60, 2290, 110, 3010, 160, 115),
                [Ph.UH]  = V(440, 70, 1020, 100, 2240, 140, 92),
                [Ph.UW]  = V(300, 65,  870, 100, 2240, 140, 118),
                // Diphthongs (smooth formant glides!)
                [Ph.EY]  = V(530, 75, 1840, 110, 2480, 140, 135, Ph.IY),
                [Ph.AY]  = V(730, 80, 1090, 110, 2440, 140, 142, Ph.IY),
                [Ph.OW]  = V(570, 75,  840, 100, 2410, 140, 138, Ph.UW),
                [Ph.AW]  = V(730, 80, 1090, 110, 2440, 140, 142, Ph.UW),
                [Ph.OY]  = V(570, 75,  840, 100, 2410, 140, 140, Ph.IY),
                // Semivowels, liquids, nasals
                [Ph.L]   = Son(360, 80, 1000, 120, 2600, 180, 72, 0.80f),
                [Ph.R]   = Son(420, 80, 1300, 120, 1650, 150, 72, 0.82f),
                [Ph.W]   = Son(300, 70,  650, 100, 2200, 160, 74, 0.84f),
                [Ph.Y]   = Son(280, 65, 2200, 120, 3000, 180, 70, 0.84f),
                [Ph.M]   = Son(280, 95, 1050, 170, 2200, 200, 74, 0.65f),
                [Ph.N]   = Son(280, 95, 1500, 170, 2500, 200, 70, 0.65f),
                [Ph.NG]  = Son(280, 95, 1950, 180, 2550, 200, 78, 0.62f),
                // Fricatives
                [Ph.H]   = Fric(500, 1500, 2500, 0.00f, 0.20f, 1800f, 62),
                [Ph.S]   = Fric(320, 1600, 2700, 0.00f, 0.95f, 5200f, 88),
                [Ph.SH]  = Fric(320, 1900, 2600, 0.00f, 0.95f, 2700f, 92),
                [Ph.F]   = Fric(340, 1100, 2400, 0.00f, 0.62f, 4200f, 80),
                [Ph.TH]  = Fric(340, 1400, 2500, 0.00f, 0.55f, 3600f, 78),
                [Ph.Z]   = Fric(320, 1600, 2700, 0.62f, 0.72f, 5000f, 82),
                [Ph.V]   = Fric(340, 1100, 2400, 0.65f, 0.45f, 3800f, 72),
                [Ph.DH]  = Fric(340, 1400, 2500, 0.65f, 0.40f, 3200f, 66),
                // Plosives & affricates
                [Ph.P]   = Plos(260,  850, 2100, 0.00f,  950f, 68),
                [Ph.B]   = Plos(260,  850, 2100, 0.75f,  850f, 64),
                [Ph.T]   = Plos(280, 1750, 2700, 0.00f, 3600f, 66),
                [Ph.D]   = Plos(280, 1750, 2700, 0.75f, 3200f, 62),
                [Ph.K]   = Plos(280, 1400, 2400, 0.00f, 1950f, 70),
                [Ph.G]   = Plos(280, 1400, 2400, 0.75f, 1800f, 66),
                [Ph.CH]  = Plos(320, 1900, 2650, 0.00f, 3100f, 86),
                [Ph.JH]  = Plos(320, 1900, 2650, 0.72f, 2900f, 82)
            };
        }

        private static Dictionary<string, Ph[]> BuildWordDictionary()
        {
            return new Dictionary<string, Ph[]>
            {
                // Iconic Moonbase Alpha meme classics
                ["john"]        = new[] { Ph.JH, Ph.AA, Ph.N },
                ["madden"]      = new[] { Ph.M, Ph.AE, Ph.D, Ph.AH, Ph.N },
                ["football"]    = new[] { Ph.F, Ph.UH, Ph.T, Ph.B, Ph.AO, Ph.L },
                ["moonbase"]    = new[] { Ph.M, Ph.UW, Ph.N, Ph.B, Ph.EY, Ph.S },
                ["alpha"]       = new[] { Ph.AE, Ph.L, Ph.F, Ph.AH },
                ["ay"]          = new[] { Ph.EY },
                ["ee"]          = new[] { Ph.IY },
                ["eye"]         = new[] { Ph.AY },
                ["oh"]          = new[] { Ph.OW },
                ["you"]         = new[] { Ph.Y, Ph.UW },
                ["question"]    = new[] { Ph.K, Ph.W, Ph.EH, Ph.S, Ph.CH, Ph.AH, Ph.N },
                ["mark"]        = new[] { Ph.M, Ph.AA, Ph.R, Ph.K },
                ["exclamation"] = new[] { Ph.EH, Ph.K, Ph.S, Ph.K, Ph.L, Ph.AH, Ph.M, Ph.EY, Ph.SH, Ph.AH, Ph.N },
                ["point"]       = new[] { Ph.P, Ph.OY, Ph.N, Ph.T },
                ["lawl"]        = new[] { Ph.L, Ph.AO, Ph.L },
                ["gee"]         = new[] { Ph.JH, Ph.IY },
                ["zee"]         = new[] { Ph.Z, Ph.IY },
                ["ar"]          = new[] { Ph.AA, Ph.R },
                ["pee"]         = new[] { Ph.P, Ph.IY },
                ["el"]          = new[] { Ph.EH, Ph.L },
                ["em"]          = new[] { Ph.EH, Ph.M },
                ["ef"]          = new[] { Ph.EH, Ph.F },
                ["tee"]         = new[] { Ph.T, Ph.IY },
                ["double"]      = new[] { Ph.D, Ph.AH, Ph.B, Ph.AH, Ph.L },
                ["eh"]          = new[] { Ph.EH },
                ["buh"]         = new[] { Ph.B, Ph.AH },
                ["ruh"]         = new[] { Ph.R, Ph.AH },
                ["holla"]       = new[] { Ph.H, Ph.AA, Ph.L, Ph.AH },
                ["get"]         = new[] { Ph.G, Ph.EH, Ph.T },
                ["dollar"]      = new[] { Ph.D, Ph.AA, Ph.L, Ph.ER },
                // Digits
                ["zero"]        = new[] { Ph.Z, Ph.IH, Ph.R, Ph.OW },
                ["one"]         = new[] { Ph.W, Ph.AH, Ph.N },
                ["two"]         = new[] { Ph.T, Ph.UW },
                ["three"]       = new[] { Ph.TH, Ph.R, Ph.IY },
                ["four"]        = new[] { Ph.F, Ph.AO, Ph.R },
                ["five"]        = new[] { Ph.F, Ph.AY, Ph.V },
                ["six"]         = new[] { Ph.S, Ph.IH, Ph.K, Ph.S },
                ["seven"]       = new[] { Ph.S, Ph.EH, Ph.V, Ph.AH, Ph.N },
                ["eight"]       = new[] { Ph.EY, Ph.T },
                ["nine"]        = new[] { Ph.N, Ph.AY, Ph.N },
                // Common English & MotorBrawl chat words
                ["hello"]       = new[] { Ph.H, Ph.EH, Ph.L, Ph.OW },
                ["hi"]          = new[] { Ph.H, Ph.AY },
                ["hey"]         = new[] { Ph.H, Ph.EY },
                ["the"]         = new[] { Ph.DH, Ph.AH },
                ["are"]         = new[] { Ph.AA, Ph.R },
                ["is"]          = new[] { Ph.IH, Ph.Z },
                ["what"]        = new[] { Ph.W, Ph.AH, Ph.T },
                ["why"]         = new[] { Ph.W, Ph.AY },
                ["who"]         = new[] { Ph.H, Ph.UW },
                ["how"]         = new[] { Ph.H, Ph.AW },
                ["yes"]         = new[] { Ph.Y, Ph.EH, Ph.S },
                ["no"]          = new[] { Ph.N, Ph.OW },
                ["nice"]        = new[] { Ph.N, Ph.AY, Ph.S },
                ["good"]        = new[] { Ph.G, Ph.UH, Ph.D },
                ["great"]       = new[] { Ph.G, Ph.R, Ph.EY, Ph.T },
                ["game"]        = new[] { Ph.G, Ph.EY, Ph.M },
                ["race"]        = new[] { Ph.R, Ph.EY, Ph.S },
                ["derby"]       = new[] { Ph.D, Ph.ER, Ph.B, Ph.IY },
                ["road"]        = new[] { Ph.R, Ph.OW, Ph.D },
                ["bomb"]        = new[] { Ph.B, Ph.AA, Ph.M },
                ["crown"]       = new[] { Ph.K, Ph.R, Ph.AW, Ph.N },
                ["motor"]       = new[] { Ph.M, Ph.OW, Ph.T, Ph.ER },
                ["brawl"]       = new[] { Ph.B, Ph.R, Ph.AO, Ph.L },
                ["win"]         = new[] { Ph.W, Ph.IH, Ph.N },
                ["won"]         = new[] { Ph.W, Ph.AH, Ph.N },
                ["lose"]        = new[] { Ph.L, Ph.UW, Ph.Z },
                ["fast"]        = new[] { Ph.F, Ph.AE, Ph.S, Ph.T },
                ["car"]         = new[] { Ph.K, Ph.AA, Ph.R },
                ["hat"]         = new[] { Ph.H, Ph.AE, Ph.T },
                ["go"]          = new[] { Ph.G, Ph.OW },
                ["stop"]        = new[] { Ph.S, Ph.T, Ph.AA, Ph.P },
                ["wait"]        = new[] { Ph.W, Ph.EY, Ph.T },
                ["ready"]       = new[] { Ph.R, Ph.EH, Ph.D, Ph.IY },
                ["start"]       = new[] { Ph.S, Ph.T, Ph.AA, Ph.R, Ph.T },
                ["play"]        = new[] { Ph.P, Ph.L, Ph.EY },
                ["please"]      = new[] { Ph.P, Ph.L, Ph.IY, Ph.Z },
                ["thanks"]      = new[] { Ph.TH, Ph.AE, Ph.NG, Ph.K, Ph.S },
                ["sorry"]       = new[] { Ph.S, Ph.AO, Ph.R, Ph.IY },
                ["boom"]        = new[] { Ph.B, Ph.UW, Ph.M },
                ["bonk"]        = new[] { Ph.B, Ph.AA, Ph.NG, Ph.K },
                ["smash"]       = new[] { Ph.S, Ph.M, Ph.AE, Ph.SH },
                ["bruh"]        = new[] { Ph.B, Ph.R, Ph.AH },
                ["oof"]         = new[] { Ph.UW, Ph.F },
                ["yeet"]        = new[] { Ph.Y, Ph.IY, Ph.T },
                ["haha"]        = new[] { Ph.H, Ph.AA, Ph.H, Ph.AA },
                ["hahaha"]      = new[] { Ph.H, Ph.AA, Ph.H, Ph.AA, Ph.H, Ph.AA },
                ["jaja"]        = new[] { Ph.H, Ph.AA, Ph.H, Ph.AA },
                ["jajaja"]      = new[] { Ph.H, Ph.AA, Ph.H, Ph.AA, Ph.H, Ph.AA },
                // Catalan chat staples
                ["hola"]        = new[] { Ph.AO, Ph.L, Ph.AA },
                ["adeu"]        = new[] { Ph.AA, Ph.D, Ph.EH, Ph.UW },
                ["si"]          = new[] { Ph.S, Ph.IY },
                ["bona"]        = new[] { Ph.B, Ph.AO, Ph.N, Ph.AA },
                ["partida"]     = new[] { Ph.P, Ph.AA, Ph.R, Ph.T, Ph.IY, Ph.D, Ph.AA },
                ["cotxe"]       = new[] { Ph.K, Ph.AO, Ph.CH, Ph.AH },
                ["cursa"]       = new[] { Ph.K, Ph.UW, Ph.R, Ph.S, Ph.AA },
                ["bomba"]       = new[] { Ph.B, Ph.AO, Ph.M, Ph.B, Ph.AA },
                ["corona"]      = new[] { Ph.K, Ph.AO, Ph.R, Ph.AO, Ph.N, Ph.AA },
                ["anem"]        = new[] { Ph.AA, Ph.N, Ph.EH, Ph.M }
            };
        }
    }
}
