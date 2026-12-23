using System;

namespace KaijuBeatCity.Analysis
{
    /// <summary>
    /// Says how strongly something new starts at each moment: a drum hit or a note. It compares each
    /// hop with the ones just before it in twelve frequency bands. Being relative to the loudest
    /// recent sound, the values do not depend on the volume.
    /// </summary>
    internal sealed class OnsetDetector
    {
        static readonly float[] BandEdgesHz =
            { 30f, 100f, 160f, 250f, 400f, 630f, 1000f, 1600f, 2500f, 4000f, 6300f, 10000f, 16000f };
        const int Bands = 12;
        const int FirstMid = 2, FirstSnare = 5, FirstHigh = 10;

        const float SliceSeconds = 0.02f;
        const float Compression = 4f;           // higher makes soft notes count more
        const float LoudestMemorySeconds = 8f;
        const float QuietBandShare = 0.03f;     // stops a nearly empty band being blown up
        const float SmallestReference = 0.00003f;

        /// <summary><see cref="Snare"/> describes the sound this many hops before the other values.</summary>
        public const int SnareDelay = 2;

        readonly Fft fft;
        readonly float[] ring, power, band;
        readonly int[] firstBin = new int[Bands], endBin = new int[Bands];
        readonly float[] loudest = new float[Bands];
        readonly float[][] levels = new float[5][];     // per hop, newest first
        readonly float forget;
        int write;

        public OnsetDetector(int sampleRate, double hopSeconds)
        {
            int size = 64;
            while (size < sampleRate * SliceSeconds) size <<= 1;
            fft = new Fft(size);
            ring = new float[size];
            power = new float[size / 2];
            band = new float[Bands];
            for (int i = 0; i < levels.Length; i++) levels[i] = new float[Bands];
            for (int b = 0; b < Bands; b++)
            {
                firstBin[b] = Bin(BandEdgesHz[b], sampleRate, size);
                endBin[b] = Bin(BandEdgesHz[b + 1], sampleRate, size);
            }
            forget = (float)Math.Exp(-hopSeconds / LoudestMemorySeconds);
        }

        static int Bin(float hz, int sampleRate, int size)
        {
            return Math.Min(size / 2, (int)Math.Ceiling(hz * size / sampleRate));
        }

        /// <summary>New sounds below 160 Hz, like a kick drum or a bass note.</summary>
        public float Low { get; private set; }

        /// <summary>New sounds from 160 to 6300 Hz, like a snare or a chord.</summary>
        public float Mid { get; private set; }

        /// <summary>New sounds above 6300 Hz, like a hi-hat.</summary>
        public float High { get; private set; }

        /// <summary>
        /// New bright sounds that last at least 30 ms. That picks out snares and claps: the click of a
        /// kick drum and a short hi-hat are over sooner.
        /// </summary>
        public float Snare { get; private set; }

        public void Reset()
        {
            Array.Clear(ring, 0, ring.Length);
            Array.Clear(loudest, 0, Bands);
            foreach (float[] level in levels) Array.Clear(level, 0, Bands);
            Low = Mid = High = Snare = 0f;
            write = 0;
        }

        public void Add(float sample)
        {
            ring[write] = sample;
            write = (write + 1) & (ring.Length - 1);
        }

        /// <summary>Updates the values from the most recent sound. Call once per hop.</summary>
        public void Measure()
        {
            fft.Power(ring, write, power);

            float strongest = SmallestReference;
            for (int b = 0; b < Bands; b++)
            {
                float sum = 0f;
                for (int i = firstBin[b]; i < endBin[b]; i++) sum += power[i];
                band[b] = (float)Math.Sqrt(sum);
                loudest[b] = Math.Max(band[b], loudest[b] * forget);
                strongest = Math.Max(strongest, loudest[b]);
            }

            float[] now = levels[levels.Length - 1];
            for (int i = levels.Length - 1; i > 0; i--) levels[i] = levels[i - 1];
            levels[0] = now;

            float low = 0f, mid = 0f, high = 0f, snare = 0f;
            for (int b = 0; b < Bands; b++)
            {
                float reference = Math.Max(loudest[b], strongest * QuietBandShare);
                now[b] = (float)Math.Log(1f + Compression * band[b] / reference);
                float rise = Math.Max(0f, now[b] - Math.Max(levels[1][b], levels[2][b]));
                if (b < FirstMid) low += rise;
                else if (b < FirstHigh) mid += rise;
                else high += rise;

                if (b < FirstSnare || b >= FirstHigh) continue;
                float lasting = Math.Min(now[b], Math.Min(levels[1][b], levels[2][b]));
                snare += Math.Max(0f, lasting - Math.Max(levels[3][b], levels[4][b]));
            }
            Low = low / FirstMid;
            Mid = mid / (FirstHigh - FirstMid);
            High = high / (Bands - FirstHigh);
            Snare = snare / (FirstHigh - FirstSnare);
        }
    }
}
