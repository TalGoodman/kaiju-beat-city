using System;

namespace KaijuBeatCity.Analysis
{
    /// <summary>Turns a short slice of sound into the strength of each frequency. Allocates only when created.</summary>
    internal sealed class Fft
    {
        readonly int size;
        readonly int[] reversed;
        readonly float[] cos, sin, window, re, im;

        /// <param name="size">Samples per slice. Must be a power of two.</param>
        public Fft(int size)
        {
            this.size = size;
            reversed = new int[size];
            cos = new float[size / 2];
            sin = new float[size / 2];
            window = new float[size];
            re = new float[size];
            im = new float[size];

            for (int i = 1, j = 0; i < size; i++)
            {
                int bit = size >> 1;
                for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                j ^= bit;
                reversed[i] = j;
            }
            for (int i = 0; i < size / 2; i++)
            {
                cos[i] = (float)Math.Cos(2 * Math.PI * i / size);
                sin[i] = (float)-Math.Sin(2 * Math.PI * i / size);
            }
            // Scaled so that a sine wave of height 1 gives a power of about 1 in its bin.
            for (int i = 0; i < size; i++)
                window[i] = (float)((0.5 - 0.5 * Math.Cos(2 * Math.PI * i / size)) * 4 / size);
        }

        /// <summary>Fills <paramref name="power"/> with size/2 values from a ring buffer whose oldest sample is at <paramref name="start"/>.</summary>
        public void Power(float[] ring, int start, float[] power)
        {
            int mask = size - 1;
            for (int i = 0; i < size; i++)
            {
                int to = reversed[i];
                re[to] = ring[(start + i) & mask] * window[i];
                im[to] = 0f;
            }

            for (int half = 1, step = size >> 1; half < size; half <<= 1, step >>= 1)
            {
                for (int block = 0; block < size; block += half << 1)
                {
                    for (int k = 0, t = 0; k < half; k++, t += step)
                    {
                        int a = block + k, b = a + half;
                        float x = re[b] * cos[t] - im[b] * sin[t];
                        float y = re[b] * sin[t] + im[b] * cos[t];
                        re[b] = re[a] - x;
                        im[b] = im[a] - y;
                        re[a] += x;
                        im[a] += y;
                    }
                }
            }

            for (int i = 0; i < size / 2; i++) power[i] = re[i] * re[i] + im[i] * im[i];
        }
    }
}
