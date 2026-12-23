using System;

namespace KaijuBeatCity.Analysis
{
    /// <summary>Splits sound into bass, mid and high, and turns each into a level from 0 to 1 that ignores the volume.</summary>
    internal sealed class BandLevels
    {
        const double AttackSeconds = 0.01, ReleaseSeconds = 0.15;
        const double LoudestMemorySeconds = 8;
        const double QuietBandShare = 0.05;      // stops a nearly empty band being blown up to full height

        readonly Band bass, mid, high;
        readonly double attack, release, forget;

        public BandLevels(int sampleRate, double hopSeconds)
        {
            bass = new Band(Filter.LowPass(sampleRate, 150), Filter.LowPass(sampleRate, 150));
            mid = new Band(Filter.HighPass(sampleRate, 300), Filter.LowPass(sampleRate, 2500));
            high = new Band(Filter.HighPass(sampleRate, 5000), Filter.HighPass(sampleRate, 5000));
            attack = 1 - Math.Exp(-hopSeconds / AttackSeconds);
            release = 1 - Math.Exp(-hopSeconds / ReleaseSeconds);
            forget = Math.Exp(-hopSeconds / LoudestMemorySeconds);
        }

        public float Bass { get; private set; }
        public float Mid { get; private set; }
        public float High { get; private set; }

        /// <summary>
        /// Power in the last hop. High and mid sounds carry little power for how loud they seem, so they count more.
        /// </summary>
        public double Loudness { get; private set; }

        public void Reset()
        {
            bass.Reset();
            mid.Reset();
            high.Reset();
            Bass = Mid = High = 0f;
            Loudness = 0;
        }

        public void Add(float sample)
        {
            bass.Add(sample);
            mid.Add(sample);
            high.Add(sample);
        }

        /// <summary>Updates the levels from the samples added since the last call.</summary>
        public void Measure(int samples, bool silent)
        {
            bass.Measure(samples, attack, release, forget);
            mid.Measure(samples, attack, release, forget);
            high.Measure(samples, attack, release, forget);
            Loudness = bass.Power + 2 * mid.Power + 6 * high.Power;

            double loudest = Math.Max(bass.Loudest, Math.Max(mid.Loudest, high.Loudest));
            Bass = silent ? 0f : bass.Level(loudest * QuietBandShare);
            Mid = silent ? 0f : mid.Level(loudest * QuietBandShare);
            High = silent ? 0f : high.Level(loudest * QuietBandShare);
        }

        sealed class Band
        {
            readonly Filter first, second;
            double sum, envelope;

            public Band(Filter first, Filter second)
            {
                this.first = first;
                this.second = second;
            }

            public double Power { get; private set; }
            public double Loudest { get; private set; }

            public void Reset()
            {
                first.Reset();
                second.Reset();
                sum = envelope = Power = Loudest = 0;
            }

            public void Add(double sample)
            {
                double y = second.Next(first.Next(sample));
                sum += y * y;
            }

            public void Measure(int samples, double attack, double release, double forget)
            {
                first.Settle();
                second.Settle();
                Power = sum / samples;
                sum = 0;
                double level = Math.Sqrt(Power);
                envelope += (level - envelope) * (level > envelope ? attack : release);
                Loudest = Math.Max(envelope, Loudest * forget);
            }

            public float Level(double smallestReference)
            {
                double reference = Math.Max(Loudest, smallestReference);
                return reference <= 0 ? 0f : (float)Math.Min(1, envelope / reference);
            }
        }

        /// <summary>Standard second-order low-pass or high-pass filter.</summary>
        sealed class Filter
        {
            readonly double b0, b1, b2, a1, a2;
            double z1, z2;

            Filter(double b0, double b1, double cos, double alpha)
            {
                double a0 = 1 + alpha;
                this.b0 = b0 / a0;
                this.b1 = b1 / a0;
                b2 = this.b0;
                a1 = -2 * cos / a0;
                a2 = (1 - alpha) / a0;
            }

            public static Filter LowPass(int sampleRate, double hz)
            {
                Design(sampleRate, hz, out double cos, out double alpha);
                return new Filter((1 - cos) / 2, 1 - cos, cos, alpha);
            }

            public static Filter HighPass(int sampleRate, double hz)
            {
                Design(sampleRate, hz, out double cos, out double alpha);
                return new Filter((1 + cos) / 2, -(1 + cos), cos, alpha);
            }

            static void Design(int sampleRate, double hz, out double cos, out double alpha)
            {
                double w = 2 * Math.PI * Math.Min(hz, sampleRate * 0.45) / sampleRate;
                cos = Math.Cos(w);
                alpha = Math.Sin(w) / Math.Sqrt(2);
            }

            public double Next(double x)
            {
                double y = b0 * x + z1;
                z1 = b1 * x - a1 * y + z2;
                z2 = b2 * x - a2 * y;
                return y;
            }

            public void Reset()
            {
                z1 = z2 = 0;
            }

            /// <summary>Clears what is left of long-gone sound, because the processor is very slow with extremely small numbers.</summary>
            public void Settle()
            {
                if (Math.Abs(z1) < 1e-20) z1 = 0;
                if (Math.Abs(z2) < 1e-20) z2 = 0;
            }
        }
    }
}
