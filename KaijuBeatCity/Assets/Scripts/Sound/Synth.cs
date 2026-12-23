using System;
using UnityEngine;

namespace KaijuBeatCity.Game
{
    /// <summary>Makes every game sound from numbers, so there are no sound files and nothing to licence.</summary>
    public static class Synth
    {
        public const int Rate = 48000;

        /// <summary>Womp's foot: a low thump with a bit of grit.</summary>
        public static AudioClip Stomp()
        {
            var noise = new Noise(1, 500f);
            double turn = 0;
            return Make("Stomp", 0.42f, t =>
            {
                turn += Mathf.Lerp(38f, 95f, Mathf.Exp(-t * 22f)) / Rate;
                return Sine(turn) * Mathf.Exp(-t * 9f) + noise.Next() * 1.4f * Mathf.Exp(-t * 26f);
            });
        }

        /// <summary>A smash. On the beat it is deeper, longer and brighter.</summary>
        public static AudioClip Smash(bool full)
        {
            var low = new Noise(2, full ? 900f : 420f);
            var high = new Noise(3, 5200f);
            double turn = 0;
            return Make(full ? "Full smash" : "Weak smash", full ? 0.85f : 0.3f, t =>
            {
                turn += Mathf.Lerp(34f, full ? 170f : 120f, Mathf.Exp(-t * 18f)) / Rate;
                float body = Sine(turn) * Mathf.Exp(-t * (full ? 5f : 14f));
                float crack = high.Next() * Mathf.Exp(-t * 45f) * (full ? 0.9f : 0.25f);
                return body + low.Next() * Mathf.Exp(-t * (full ? 7f : 18f)) * 1.3f + crack;
            });
        }

        /// <summary>A building coming down: rumble, and rubble that keeps falling for a while.</summary>
        public static AudioClip Crash(int seed)
        {
            var rumble = new Noise(10 + seed, 320f);
            var rubble = new Noise(20 + seed, 2600f);
            var random = new System.Random(30 + seed);
            float knock = 0f;
            return Make($"Crash {seed}", 1.5f, t =>
            {
                if (random.NextDouble() < 34.0 / Rate * Mathf.Exp(-t * 1.6f))
                {
                    knock = 0.5f + (float)random.NextDouble() * 0.5f;
                }
                knock *= 1f - 70f / Rate;
                return rumble.Next() * 2.4f * Mathf.Exp(-t * 3.2f) + rubble.Next() * knock * 1.1f * Mathf.Exp(-t * 1.2f);
            });
        }

        /// <summary>Womp's roar: a growl that bends up and then down, through a throat of two moving filters.</summary>
        public static AudioClip Roar(float seconds, float pitch)
        {
            var breath = new Noise(4, 1800f);
            var throat = new Resonator();
            var mouth = new Resonator();
            double turn = 0;
            return Make("Roar", seconds, t =>
            {
                float at = t / seconds;
                float bend = Mathf.Sin(Mathf.Pow(at, 0.6f) * Mathf.PI);
                float growl = 1f + 0.12f * Mathf.Sin(t * 2f * Mathf.PI * 27f);
                turn += pitch * (0.75f + 0.55f * bend) * growl / Rate;
                float voice = Saw(turn) * 0.7f + Saw(turn * 1.007) * 0.5f + breath.Next() * 0.9f;
                float open = throat.Next(voice, 230f + 420f * bend, 5f) + mouth.Next(voice, 700f + 900f * bend, 6f) * 0.6f;
                return SoftClip(open * 2.2f) * Mathf.Clamp01(t / 0.05f) * Mathf.Pow(1f - at, 0.7f);
            });
        }

        /// <summary>Laser breath: a tearing buzz that climbs with the beam.</summary>
        public static AudioClip Laser()
        {
            var hiss = new Noise(5, 7000f);
            var filter = new Resonator();
            double turn = 0;
            const float seconds = 0.95f;
            return Make("Laser", seconds, t =>
            {
                float at = t / seconds;
                turn += Mathf.Lerp(140f, 430f, at) * (1f + 0.02f * Mathf.Sin(t * 2f * Mathf.PI * 60f)) / Rate;
                float buzz = Saw(turn) + Saw(turn * 1.498) * 0.5f + hiss.Next() * 0.5f;
                return SoftClip(filter.Next(buzz, Mathf.Lerp(600f, 3400f, at), 3f) * 1.6f) * Mathf.Clamp01(t / 0.03f) * Mathf.Clamp01((seconds - t) / 0.2f);
            });
        }

        public static AudioClip Shot()
        {
            var noise = new Noise(6, 1500f);
            double turn = 0;
            return Make("Shot", 0.28f, t =>
            {
                turn += Mathf.Lerp(90f, 420f, Mathf.Exp(-t * 30f)) / Rate;
                return Sine(turn) * Mathf.Exp(-t * 20f) * 0.7f + noise.Next() * Mathf.Exp(-t * 24f);
            });
        }

        public static AudioClip Hurt()
        {
            var noise = new Noise(7, 900f);
            double turn = 0;
            return Make("Hurt", 0.4f, t =>
            {
                turn += Mathf.Lerp(70f, 210f, Mathf.Exp(-t * 9f)) / Rate;
                return SoftClip(Saw(turn) * 1.4f) * 0.7f * Mathf.Exp(-t * 9f) + noise.Next() * Mathf.Exp(-t * 16f);
            });
        }

        /// <summary>Notes played one after another on a soft bell. Used for menus, winning and losing.</summary>
        public static AudioClip Notes(string name, float gap, float ring, params float[] notes)
        {
            float seconds = gap * (notes.Length - 1) + ring;
            return Make(name, seconds, t =>
            {
                float sum = 0f;
                for (int i = 0; i < notes.Length; i++)
                {
                    float age = t - i * gap;
                    if (age < 0f)
                    {
                        break;
                    }
                    double turn = notes[i] * age;
                    sum += (Sine(turn) + 0.35f * Sine(turn * 2.0) * Mathf.Exp(-age * 9f)) * Mathf.Exp(-age * 5f / ring) * Mathf.Clamp01(age / 0.004f);
                }
                return sum * 0.6f;
            });
        }

        static AudioClip Make(string name, float seconds, Func<float, float> sound)
        {
            var data = new float[Mathf.CeilToInt(seconds * Rate)];
            float loudest = 0.001f;
            for (int i = 0; i < data.Length; i++)
            {
                data[i] = sound(i / (float)Rate);
                loudest = Mathf.Max(loudest, Mathf.Abs(data[i]));
            }
            int fade = Mathf.Min(data.Length / 4, Rate / 100);
            for (int i = 0; i < data.Length; i++)
            {
                data[i] *= 0.9f / loudest * Mathf.Clamp01((data.Length - i) / (float)fade);
            }
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float Sine(double turns)
        {
            return (float)Math.Sin(turns * 2.0 * Math.PI);
        }

        static float Saw(double turns)
        {
            return (float)((turns - Math.Floor(turns)) * 2.0 - 1.0);
        }

        static float SoftClip(float value)
        {
            return value / (1f + Mathf.Abs(value));
        }

        /// <summary>Noise with the highs taken off. A higher cutoff sounds brighter.</summary>
        sealed class Noise
        {
            readonly System.Random random;
            readonly float follow;
            float value;

            public Noise(int seed, float cutoff)
            {
                random = new System.Random(seed);
                follow = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / Rate);
            }

            public float Next()
            {
                value += ((float)random.NextDouble() * 2f - 1f - value) * follow;
                return value;
            }
        }

        /// <summary>Lets one moving band of pitches through, like the shape of a mouth.</summary>
        sealed class Resonator
        {
            float low, band;

            public float Next(float input, float hertz, float sharpness)
            {
                float step = 2f * Mathf.Sin(Mathf.PI * Mathf.Min(hertz, Rate / 6.5f) / Rate);
                low += step * band;
                float high = input - low - band / sharpness;
                band += step * high;
                return band;
            }
        }
    }
}
