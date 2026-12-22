using System;

namespace KaijuBeatCity.Listening
{
    /// <summary>
    /// Splits sound into bass, mid and high levels from 0 to 1, adjusting to the volume by itself.
    /// A simple stand-in until the real music analyzer is ready. No Unity dependency.
    /// </summary>
    public sealed class BandMeter
    {
        const float SilenceLevel = 0.0003f;       // about -70 dB
        const float AttackSeconds = 0.01f;
        const float ReleaseSeconds = 0.15f;
        const float LoudestMemorySeconds = 8f;
        const float QuietBandShare = 0.05f;       // stops a nearly empty band being blown up to full height

        readonly Band bass, mid, high;
        readonly float attack, release, forget;
        float loudest;

        public BandMeter(int sampleRate)
        {
            bass = new Band(Biquad.LowPass(sampleRate, 150f), Biquad.LowPass(sampleRate, 150f));
            mid = new Band(Biquad.HighPass(sampleRate, 300f), Biquad.LowPass(sampleRate, 2500f));
            high = new Band(Biquad.HighPass(sampleRate, 5000f), Biquad.HighPass(sampleRate, 5000f));
            attack = Smoothing(sampleRate, AttackSeconds);
            release = Smoothing(sampleRate, ReleaseSeconds);
            forget = 1f - Smoothing(sampleRate, LoudestMemorySeconds);
        }

        public float Bass => Level(bass);
        public float Mid => Level(mid);
        public float High => Level(high);

        /// <summary>Loudness of the strongest band in decibels, before volume adjustment.</summary>
        public float Decibels
        {
            get
            {
                float strongest = Math.Max(bass.Envelope, Math.Max(mid.Envelope, high.Envelope));
                return 20f * (float)Math.Log10(Math.Max(strongest, 1e-6f));
            }
        }

        public bool IsSilent =>
            bass.Envelope < SilenceLevel && mid.Envelope < SilenceLevel && high.Envelope < SilenceLevel;

        public void Process(float[] samples, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float sample = samples[i];
                bass.Add(sample, attack, release, forget);
                mid.Add(sample, attack, release, forget);
                high.Add(sample, attack, release, forget);
            }
            loudest = Math.Max(bass.Loudest, Math.Max(mid.Loudest, high.Loudest));
        }

        float Level(Band band)
        {
            float reference = Math.Max(band.Loudest, Math.Max(loudest * QuietBandShare, SilenceLevel));
            return band.Envelope < SilenceLevel ? 0f : Math.Min(1f, band.Envelope / reference);
        }

        static float Smoothing(int sampleRate, float seconds)
        {
            return 1f - (float)Math.Exp(-1.0 / (sampleRate * seconds));
        }

        sealed class Band
        {
            readonly Biquad first, second;

            public Band(Biquad first, Biquad second)
            {
                this.first = first;
                this.second = second;
            }

            public float Envelope { get; private set; }
            public float Loudest { get; private set; }

            public void Add(float sample, float attack, float release, float forget)
            {
                float level = Math.Abs(second.Filter(first.Filter(sample)));
                Envelope += (level - Envelope) * (level > Envelope ? attack : release);
                Loudest = Math.Max(Envelope, Loudest * forget);
            }
        }

        sealed class Biquad
        {
            readonly double b0, b1, b2, a1, a2;
            double z1, z2;

            Biquad(double b0, double b1, double b2, double a0, double a1, double a2)
            {
                this.b0 = b0 / a0;
                this.b1 = b1 / a0;
                this.b2 = b2 / a0;
                this.a1 = a1 / a0;
                this.a2 = a2 / a0;
            }

            public static Biquad LowPass(int sampleRate, double hz)
            {
                Design(sampleRate, hz, out double cos, out double alpha);
                return new Biquad((1 - cos) / 2, 1 - cos, (1 - cos) / 2, 1 + alpha, -2 * cos, 1 - alpha);
            }

            public static Biquad HighPass(int sampleRate, double hz)
            {
                Design(sampleRate, hz, out double cos, out double alpha);
                return new Biquad((1 + cos) / 2, -(1 + cos), (1 + cos) / 2, 1 + alpha, -2 * cos, 1 - alpha);
            }

            static void Design(int sampleRate, double hz, out double cos, out double alpha)
            {
                double w = 2 * Math.PI * hz / sampleRate;
                cos = Math.Cos(w);
                alpha = Math.Sin(w) / Math.Sqrt(2);
            }

            public float Filter(float x)
            {
                double y = b0 * x + z1;
                z1 = b1 * x - a1 * y + z2;
                z2 = b2 * x - a2 * y;
                return (float)y;
            }
        }
    }
}
