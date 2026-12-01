using System;
using UnityEngine;

namespace HowToHunt.Core
{
    /// <summary>
    /// Placeholder sound effects synthesized at startup (filtered noise, sines, envelopes). No files, no licenses.
    /// Replaced by recorded/CC0 sounds in the M3 audio pass; the event hooks stay the same.
    /// </summary>
    public static class ProceduralSounds
    {
        private const int Rate = 44100;

        /// <summary>Soft footstep on grass/dirt: two muffled noise taps (heel, toe), no tonal content.</summary>
        public static AudioClip Footstep(int seed)
        {
            var rng = new System.Random(seed);
            float toe = 0.035f + (float)rng.NextDouble() * 0.02f;
            float lp = 0f, lp2 = 0f;
            return Make($"step{seed}", 0.16f, (t, i) =>
            {
                float heel = Mathf.Min(1f, t * 400f) * Mathf.Exp(-t * 45f);
                float toeEnv = t < toe ? 0f : Mathf.Min(1f, (t - toe) * 300f) * Mathf.Exp(-(t - toe) * 38f) * 0.7f;
                lp += (Noise(rng) - lp) * 0.09f;
                lp2 += (lp - lp2) * 0.12f;
                return lp2 * (heel + toeEnv);
            });
        }

        /// <summary>Barely-there cloth rustle for jumps.</summary>
        public static AudioClip Jump()
        {
            var rng = new System.Random(11);
            float lp = 0f, lp2 = 0f;
            return Make("jump", 0.18f, (t, i) =>
            {
                float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.18f));
                lp += (Noise(rng) - lp) * 0.06f;
                lp2 += (lp - lp2) * 0.2f;
                return lp2 * env * env;
            });
        }

        /// <summary>Muffled body-weight thud: low filtered noise, no pitch sweep.</summary>
        public static AudioClip Land()
        {
            var rng = new System.Random(23);
            float lp = 0f, lp2 = 0f;
            return Make("land", 0.25f, (t, i) =>
            {
                float env = Mathf.Min(1f, t * 500f) * Mathf.Exp(-t * 20f);
                lp += (Noise(rng) - lp) * 0.035f;
                lp2 += (lp - lp2) * 0.06f;
                return lp2 * env;
            });
        }

        /// <summary>Seamless 3 s wind loop.</summary>
        public static AudioClip Wind()
        {
            var rng = new System.Random(5);
            const float length = 3f;
            int n = (int)(Rate * length);
            var data = new float[n];
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float gust = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * t / length * 2f) * Mathf.Sin(2f * Mathf.PI * t / length * 3f + 1f);
                lp += (Noise(rng) - lp) * 0.04f;
                lp2 += (lp - lp2) * 0.08f;
                data[i] = lp2 * 6f * gust;
            }
            // Crossfade the tail into the head so the loop has no click.
            int fade = Rate / 4;
            for (int i = 0; i < fade; i++)
            {
                float a = i / (float)fade;
                data[i] = data[i] * a + data[n - fade + i] * (1f - a);
            }
            Array.Resize(ref data, n - fade);
            Normalize(data, 0.7f);
            AudioClip clip = AudioClip.Create("wind", data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Placeholder pistol: a short muffled pop with a soft tail (real recordings come in M3).</summary>
        public static AudioClip Shot()
        {
            var rng = new System.Random(41);
            float lp = 0f, lp2 = 0f;
            return Make("shot", 0.3f, (t, i) =>
            {
                float env = Mathf.Min(1f, t * 3000f) * (Mathf.Exp(-t * 40f) + 0.15f * Mathf.Exp(-t * 9f));
                lp += (Noise(rng) - lp) * 0.3f;
                lp2 += (lp - lp2) * 0.25f;
                return lp2 * env;
            });
        }

        /// <summary>Soft confirmation tap for a hit (filtered noise, no beep).</summary>
        public static AudioClip HitTick()
        {
            var rng = new System.Random(43);
            float lp = 0f;
            return Make("hittick", 0.05f, (t, i) =>
            {
                lp += (Noise(rng) - lp) * 0.45f;
                return lp * Mathf.Exp(-t * 90f);
            });
        }

        /// <summary>Low thud for a takedown.</summary>
        public static AudioClip KillThunk()
        {
            var rng = new System.Random(47);
            float lp = 0f, lp2 = 0f;
            return Make("kill", 0.3f, (t, i) =>
            {
                lp += (Noise(rng) - lp) * 0.05f;
                lp2 += (lp - lp2) * 0.08f;
                return lp2 * Mathf.Min(1f, t * 800f) * Mathf.Exp(-t * 12f);
            });
        }

        public static AudioClip Chime()
        {
            return Make("chime", 0.42f, (t, i) =>
            {
                float f = t < 0.12f ? 659.25f : 987.77f;
                float local = t < 0.12f ? t : t - 0.12f;
                float env = Mathf.Min(1f, local * 200f) * Mathf.Exp(-local * 9f);
                return (Mathf.Sin(2f * Mathf.PI * f * t) + 0.3f * Mathf.Sin(4f * Mathf.PI * f * t)) * env * 0.5f;
            });
        }

        public static AudioClip Whoosh()
        {
            var rng = new System.Random(31);
            float lp = 0f;
            return Make("whoosh", 0.45f, (t, i) =>
            {
                float cutoff = Mathf.Lerp(0.35f, 0.02f, t / 0.45f);
                lp += (Noise(rng) - lp) * cutoff;
                return lp * Mathf.Sin(Mathf.PI * t / 0.45f) * 2.2f;
            });
        }

        /// <summary>
        /// Blade swing: a bright, airy "fwish" (band-passed noise sweeping up through 3-7 kHz, then down) with a faint
        /// metallic ring underneath, short and high like classic FPS knife swings.
        /// </summary>
        public static AudioClip KnifeSwish()
        {
            // White noise through a resonant band-pass (RBJ biquad) whose centre sweeps up then down, with a bell
            // envelope like the blade's speed: the classic "fwhoosh" of a fast swing. A second, higher band adds the
            // airy "sh". Quarter of a second, peaks two thirds of the way through.
            var rng = new System.Random(57);
            var low = new BandPass();
            var high = new BandPass();
            const float len = 0.26f;
            return Make("knife_swish", len, (t, i) =>
            {
                float u = t / len;
                float speed = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.75f)), 2f); // fast rise, softer tail
                float centre = Mathf.Lerp(900f, 4200f, speed);
                float n = Noise(rng);
                float body = low.Process(n, centre, 2.2f);
                float air = high.Process(n, centre * 2.1f, 1.4f);
                return (body * 1f + air * 0.45f) * speed;
            });
        }

        /// <summary>A step in shallow water: a short watery slosh with a couple of bubbly blips.</summary>
        public static AudioClip Splash()
        {
            var rng = new System.Random(63);
            var band = new BandPass();
            float phase = 0f;
            const float len = 0.28f;
            return Make("splash", len, (t, i) =>
            {
                float u = t / len;
                float slosh = band.Process(Noise(rng), Mathf.Lerp(1800f, 700f, u), 1.1f) * Mathf.Exp(-t * 14f) * 2.5f;
                // Bubbles: two quick rising chirps.
                float bubbleT = t < 0.09f ? t - 0.04f : t - 0.13f;
                float bubble = 0f;
                if (bubbleT > 0f && bubbleT < 0.05f)
                {
                    phase += 2f * Mathf.PI * Mathf.Lerp(500f, 1100f, bubbleT / 0.05f) / Rate;
                    bubble = Mathf.Sin(phase) * Mathf.Sin(Mathf.PI * bubbleT / 0.05f) * 0.35f;
                }
                return slosh + bubble;
            });
        }

        /// <summary>Small mammal hit: a short high squeak sliding down, with a little vibrato.</summary>
        public static AudioClip Squeak()
        {
            float phase = 0f;
            const float len = 0.17f;
            return Make("squeak", len, (t, i) =>
            {
                float u = t / len;
                float f = Mathf.Lerp(2600f, 1500f, u) * (1f + 0.035f * Mathf.Sin(2f * Mathf.PI * 38f * t));
                phase += 2f * Mathf.PI * f / Rate;
                float env = Mathf.Min(1f, t * 300f) * Mathf.Pow(1f - u, 1.6f);
                return (Mathf.Sin(phase) + 0.35f * Mathf.Sin(2f * phase) + 0.15f * Mathf.Sin(3f * phase)) * env * 0.6f;
            });
        }

        /// <summary>Insect hit: a papery flutter, quick bursts of bright noise like wings beating against the air.</summary>
        public static AudioClip Flutter()
        {
            var rng = new System.Random(61);
            var band = new BandPass();
            const float len = 0.2f;
            return Make("flutter", len, (t, i) =>
            {
                float u = t / len;
                float beats = Mathf.Pow(Mathf.Abs(Mathf.Sin(2f * Mathf.PI * 34f * t)), 6f);
                float n = band.Process(Noise(rng), 5200f, 1.2f);
                return n * beats * (1f - u) * 2.2f;
            });
        }

        /// <summary>Big animal hit: a low, rough grunt (for wolves, boars, bears later).</summary>
        public static AudioClip Grunt()
        {
            var rng = new System.Random(62);
            var band = new BandPass();
            float phase = 0f;
            const float len = 0.32f;
            return Make("grunt", len, (t, i) =>
            {
                float u = t / len;
                float f = Mathf.Lerp(150f, 95f, u);
                phase += 2f * Mathf.PI * f / Rate;
                float voice = Mathf.Sin(phase) + 0.5f * Mathf.Sin(2f * phase) + 0.3f * Mathf.Sin(3f * phase);
                float rasp = band.Process(Noise(rng), 600f, 1.5f) * 2f;
                float env = Mathf.Min(1f, t * 60f) * Mathf.Pow(1f - u, 1.2f);
                return (voice * 0.5f + rasp * (0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 22f * t))) * env;
            });
        }

        /// <summary>
        /// One syllable of a talking character (Animal Crossing style babble): a short vowel-ish tone with a soft
        /// attack, pitched per character by the player of the clip.
        /// </summary>
        public static AudioClip Blip()
        {
            float phase = 0f;
            const float len = 0.065f;
            return Make("voice_blip", len, (t, i) =>
            {
                float u = t / len;
                float f = Mathf.Lerp(310f, 250f, u);
                phase += 2f * Mathf.PI * f / Rate;
                float voice = Mathf.Sin(phase) + 0.45f * Mathf.Sin(2f * phase) + 0.25f * Mathf.Sin(3f * phase);
                float env = Mathf.Min(1f, t * 220f) * Mathf.Pow(1f - u, 1.6f);
                return voice * 0.32f * env;
            });
        }

        /// <summary>A big animal's roar: a low growl that swells and falls, with a rough throat.</summary>
        public static AudioClip Roar()
        {
            var rng = new System.Random(77);
            var band = new BandPass();
            float phase = 0f;
            const float len = 0.9f;
            return Make("roar", len, (t, i) =>
            {
                float u = t / len;
                float f = Mathf.Lerp(95f, 70f, u) + 8f * Mathf.Sin(2f * Mathf.PI * 5f * t);
                phase += 2f * Mathf.PI * f / Rate;
                float voice = Mathf.Sin(phase) + 0.6f * Mathf.Sin(2f * phase) + 0.35f * Mathf.Sin(3f * phase) + 0.2f * Mathf.Sin(5f * phase);
                float throat = band.Process(Noise(rng), Mathf.Lerp(420f, 300f, u), 1.2f) * 2.4f;
                float env = Mathf.Min(1f, t * 8f) * Mathf.Pow(1f - u, 0.8f);
                return (voice * 0.45f + throat * (0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * 31f * t))) * env;
            });
        }

        /// <summary>
        /// An avalanche letting go up the mountain (2026-12-01): a deep rumble of low noise that swells over a second, rolls
        /// on and fades, with the odd crack of snow breaking near the start. Three and a half seconds.
        /// </summary>
        public static AudioClip Rumble()
        {
            var rng = new System.Random(91);
            var crack = new BandPass();
            float lp = 0f, lp2 = 0f, lp3 = 0f;
            const float len = 3.5f;
            return Make("avalanche_rumble", len, (t, i) =>
            {
                float u = t / len;
                float swell = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 1.1f)) * Mathf.Pow(1f - u, 0.7f);
                float n = Noise(rng);
                lp += (n - lp) * 0.012f;          // very low: the mountain itself
                lp2 += (lp - lp2) * 0.03f;
                lp3 += (n - lp3) * 0.06f;         // a rougher layer on top: snow on the move
                float roll = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * 1.7f * t) * Mathf.Sin(2f * Mathf.PI * 0.6f * t + 0.8f);
                float body = (lp2 * 9f + lp3 * 0.9f) * roll * swell;
                // A few cracks in the first second (sharp band-passed bursts).
                float k = t < 0.15f ? 1f - t / 0.15f : t > 0.42f && t < 0.5f ? 1f - (t - 0.42f) / 0.08f : t > 0.83f && t < 0.88f ? (1f - (t - 0.83f) / 0.05f) * 0.6f : 0f;
                float cracks = k > 0f ? crack.Process(n, 900f, 2.2f) * k * 1.6f : 0f;
                return body + cracks;
            });
        }

        /// <summary>RBJ cookbook band-pass (constant peak gain), coefficients recomputed per sample for sweeps.</summary>
        private sealed class BandPass
        {
            private float _x1, _x2, _y1, _y2;

            public float Process(float x, float centreHz, float q)
            {
                float w = 2f * Mathf.PI * Mathf.Clamp(centreHz, 40f, Rate * 0.45f) / Rate;
                float alpha = Mathf.Sin(w) / (2f * q);
                float a0 = 1f + alpha;
                float b0 = alpha / a0, b2 = -alpha / a0;
                float a1 = -2f * Mathf.Cos(w) / a0, a2 = (1f - alpha) / a0;
                float y = b0 * x + b2 * _x2 - a1 * _y1 - a2 * _y2;
                _x2 = _x1; _x1 = x;
                _y2 = _y1; _y1 = y;
                return y;
            }
        }

        /// <summary>Blade drawn or hitting: a quick metallic "shing" (inharmonic partials with a fast decay).</summary>
        public static AudioClip KnifeShing()
        {
            var rng = new System.Random(58);
            float lp = 0f;
            return Make("knife_shing", 0.35f, (t, i) =>
            {
                float scrape = 0f;
                if (t < 0.07f)
                {
                    float n = Noise(rng);
                    lp += (n - lp) * 0.6f;
                    scrape = (n - lp) * (1f - t / 0.07f) * 0.6f; // high-passed scrape
                }
                float ring = Mathf.Sin(2f * Mathf.PI * 2480f * t) + 0.7f * Mathf.Sin(2f * Mathf.PI * 3710f * t)
                             + 0.45f * Mathf.Sin(2f * Mathf.PI * 5230f * t) + 0.25f * Mathf.Sin(2f * Mathf.PI * 7110f * t);
                return scrape + ring * Mathf.Min(1f, t * 400f) * Mathf.Exp(-t * 14f) * 0.35f;
            });
        }

        /// <summary>Blade hitting flesh: a short wet "thwack" (low thump plus a bright tick).</summary>
        public static AudioClip BladeHit()
        {
            var rng = new System.Random(59);
            float lp = 0f;
            return Make("blade_hit", 0.18f, (t, i) =>
            {
                float n = Noise(rng);
                lp += (n - lp) * 0.12f;
                float thump = lp * Mathf.Exp(-t * 30f) * 2.2f + Mathf.Sin(2f * Mathf.PI * 140f * t) * Mathf.Exp(-t * 35f) * 0.5f;
                float tick = (n - lp) * Mathf.Exp(-t * 90f) * 0.5f;
                return thump + tick;
            });
        }

        public static AudioClip Zap()
        {
            return Make("zap", 0.32f, (t, i) =>
            {
                float f = Mathf.Lerp(320f, 980f, t / 0.32f);
                float env = Mathf.Sin(Mathf.PI * t / 0.32f);
                return (Mathf.Sin(2f * Mathf.PI * f * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * f * 1.5f * t) * 0.25f) * env * 0.45f;
            });
        }

        // --- The Yeti's rite (2026-12-01): war drums, low horns, ice, a trap, wolves ------------------------------------

        /// <summary>
        /// War drums for the Yeti's fight: a deep drum and a higher one in a two-bar pattern at 96 bpm, with a rattle
        /// on the off-beats. A seamless five-second loop.
        /// </summary>
        public static AudioClip RiteDrums()
        {
            const float beat = 0.625f, len = beat * 8f;
            // (beat, kind) kind 0 = deep drum, 1 = high drum, 2 = rattle
            float[] at = { 0f, 1.5f, 2f, 3f, 3.5f, 4f, 5.5f, 6f, 6.5f, 7f, 7.5f, 0.5f, 2.5f, 4.5f, 6.75f };
            int[] kind = { 0, 1, 0, 1, 1, 0, 1, 0, 0, 1, 1, 2, 2, 2, 2 };
            var rng = new System.Random(203);
            var noise = new float[Rate];
            for (int i = 0; i < noise.Length; i++) noise[i] = Noise(rng);
            return MakeLoop("rite_drums", len, t =>
            {
                float v = 0f;
                for (int h = 0; h < at.Length; h++)
                {
                    float dt = t - at[h] * beat;
                    if (dt < 0f) dt += len; // the loop's tail rings into its start
                    if (dt > 1.2f) continue;
                    int n = (int)(dt * Rate) % noise.Length;
                    if (kind[h] == 0)
                    {
                        float f = 48f + 34f * Mathf.Exp(-dt * 14f);
                        v += (Mathf.Sin(2f * Mathf.PI * f * dt) * Mathf.Exp(-dt * 4.2f) + noise[n] * 0.35f * Mathf.Exp(-dt * 40f)) * 1f;
                    }
                    else if (kind[h] == 1)
                    {
                        float f = 92f + 50f * Mathf.Exp(-dt * 20f);
                        v += (Mathf.Sin(2f * Mathf.PI * f * dt) * Mathf.Exp(-dt * 7f) + noise[n] * 0.3f * Mathf.Exp(-dt * 50f)) * 0.6f;
                    }
                    else v += noise[n] * Mathf.Exp(-dt * 26f) * 0.18f;
                }
                return v;
            });
        }

        /// <summary>
        /// Low horns for the Yeti's fight: a brassy drone that sways between two minor chords. A seamless ten-second loop
        /// (every pitch completes whole cycles in it).
        /// </summary>
        public static AudioClip RiteHorns()
        {
            const float len = 10f;
            float[] a = { 73.4f, 110f, 174.6f, 73.6f };   // D minor (a little detuned double of the root)
            float[] b = { 58.3f, 87.3f, 146.8f, 58.5f };   // B flat
            float lp = 0f;
            return MakeLoop("rite_horns", len, t =>
            {
                float sway = 0.5f + 0.5f * Mathf.Cos(2f * Mathf.PI * t / len);
                float breath = 0.8f + 0.2f * Mathf.Sin(2f * Mathf.PI * 0.4f * t);
                float v = (Brass(a, t) * sway + Brass(b, t) * (1f - sway)) * breath;
                lp += (v - lp) * 0.08f; // a felt mute: dark, no rasp
                return lp;
            });
        }

        private static float Brass(float[] notes, float t)
        {
            float v = 0f;
            for (int k = 0; k < notes.Length; k++)
                for (int h = 1; h <= 6; h++)
                    v += Mathf.Sin(2f * Mathf.PI * notes[k] * h * t) / (h * 1.3f);
            return v;
        }

        /// <summary>The Yeti falls: the horns rise to a major chord and ring out (three seconds).</summary>
        public static AudioClip RiteVictory()
        {
            const float len = 3.2f;
            float[] chord = { 73.4f, 92.5f, 110f, 146.8f, 185f };
            return Make("rite_victory", len, (t, i) =>
            {
                float env = Mathf.Min(1f, t / 0.6f) * Mathf.Pow(1f - t / len, 1.4f);
                return Brass(chord, t) * env;
            }, 0.12f);
        }

        /// <summary>Ice shattering (a falling block landing, or shot in the air): a crunch and glassy tinkles (0.7 s).</summary>
        public static AudioClip IceShatter()
        {
            var rng = new System.Random(311);
            var band = new BandPass();
            float[] tink = { 2210f, 3170f, 4380f, 5230f, 6610f };
            return Make("ice_shatter", 0.7f, (t, i) =>
            {
                float crunch = band.Process(Noise(rng), 1800f - 900f * t, 0.9f) * Mathf.Exp(-t * 18f) * 2.2f;
                float glass = 0f;
                for (int k = 0; k < tink.Length; k++)
                    glass += Mathf.Sin(2f * Mathf.PI * tink[k] * t + k) * Mathf.Exp(-t * (7f + k * 2.5f)) * (t > k * 0.03f ? 0.22f : 0f);
                return crunch + glass;
            });
        }

        /// <summary>A block of ice whistling down out of the sky (1.4 s): a falling whine over a rush of air.</summary>
        public static AudioClip IceFall()
        {
            var rng = new System.Random(317);
            var band = new BandPass();
            float phase = 0f;
            const float len = 1.4f;
            return Make("ice_fall", len, (t, i) =>
            {
                float u = t / len;
                float f = Mathf.Lerp(1400f, 520f, u);
                phase += 2f * Mathf.PI * f / Rate;
                float env = Mathf.Min(1f, t * 3f) * (0.3f + 0.7f * u);
                return (Mathf.Sin(phase) * 0.25f + band.Process(Noise(rng), f * 1.4f, 1.6f) * 1.4f) * env;
            });
        }

        /// <summary>A jaw trap snapping shut: a sharp clack and a ringing of steel (0.5 s).</summary>
        public static AudioClip JawSnap()
        {
            var rng = new System.Random(331);
            float[] ring = { 1130f, 1720f, 2490f, 3310f };
            return Make("jaw_snap", 0.5f, (t, i) =>
            {
                float clack = Noise(rng) * Mathf.Exp(-t * 90f) * 1.4f;
                float steel = 0f;
                for (int k = 0; k < ring.Length; k++) steel += Mathf.Sin(2f * Mathf.PI * ring[k] * t) * Mathf.Exp(-t * (9f + 3f * k)) * 0.3f;
                return clack + steel;
            });
        }

        /// <summary>
        /// The Yeti drawing the storm in before its blizzard roar (4.5 s): wind rising in pitch and strength over a deep
        /// swelling drone, cut off at the end.
        /// </summary>
        public static AudioClip StormCharge()
        {
            var rng = new System.Random(347);
            var band = new BandPass();
            float phase = 0f;
            const float len = 4.5f;
            return Make("storm_charge", len, (t, i) =>
            {
                float u = t / len;
                float swell = u * u;
                float wind = band.Process(Noise(rng), Mathf.Lerp(220f, 1500f, u), 2.2f) * 2.5f;
                phase += 2f * Mathf.PI * Mathf.Lerp(42f, 64f, u) / Rate;
                float drone = Mathf.Sin(phase) + 0.5f * Mathf.Sin(2f * phase);
                return (wind * (0.3f + swell) + drone * 0.5f * swell) * Mathf.Min(1f, (len - t) * 40f);
            });
        }

        /// <summary>A wolf's howl (1.6 s): a breathy tone that rises, holds with a waver and falls away.</summary>
        public static AudioClip Howl()
        {
            var rng = new System.Random(359);
            var band = new BandPass();
            float phase = 0f;
            const float len = 1.6f;
            return Make("howl", len, (t, i) =>
            {
                float u = t / len;
                float f = (u < 0.25f ? Mathf.Lerp(360f, 610f, u / 0.25f) : Mathf.Lerp(610f, 470f, (u - 0.25f) / 0.75f)) + 9f * Mathf.Sin(2f * Mathf.PI * 5.5f * t);
                phase += 2f * Mathf.PI * f / Rate;
                float breath = band.Process(Noise(rng), f * 2f, 3f) * 0.6f;
                float env = Mathf.Min(1f, t * 5f) * Mathf.Pow(1f - u, 0.6f);
                return (Mathf.Sin(phase) + 0.25f * Mathf.Sin(2f * phase) + breath) * env;
            });
        }

        /// <summary>
        /// A loop: no fade at the end (the sample function makes the ends meet), normalized like the others.
        /// </summary>
        private static AudioClip MakeLoop(string name, float seconds, Func<float, float> sample)
        {
            int n = Mathf.RoundToInt(Rate * seconds);
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = sample(i / (float)Rate);
            Normalize(data, 0.8f);
            AudioClip clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip Make(string name, float seconds, Func<float, int, float> sample, float lowpass = 1f)
        {
            int n = Mathf.CeilToInt(Rate * seconds);
            var data = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float v = sample(i / (float)Rate, i);
                lp += (v - lp) * lowpass;
                data[i] = lowpass < 1f ? lp : v;
            }
            Normalize(data, 0.8f);
            // 2 ms fade-out to avoid a click at the end.
            int fade = Mathf.Min(n, Rate / 500);
            for (int i = 0; i < fade; i++) data[n - 1 - i] *= i / (float)fade;
            AudioClip clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static void Normalize(float[] data, float peak)
        {
            float max = 0.0001f;
            foreach (float v in data) max = Mathf.Max(max, Mathf.Abs(v));
            float k = peak / max;
            for (int i = 0; i < data.Length; i++) data[i] *= k;
        }

        private static float Noise(System.Random rng) => (float)(rng.NextDouble() * 2.0 - 1.0);
    }
}
