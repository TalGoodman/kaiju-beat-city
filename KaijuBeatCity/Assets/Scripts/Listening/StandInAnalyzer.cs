using System;
using KaijuBeatCity.Analysis;

namespace KaijuBeatCity.Listening
{
    /// <summary>
    /// A simple analyzer so the game can be played before the real one is ready. It is replaced by
    /// the Beat Listener's MusicAnalyzer, and is not held to the contract's targets.
    /// </summary>
    public sealed class StandInAnalyzer : IMusicAnalyzer
    {
        const int HopsPerSecond = 100;
        const int Window = 8 * HopsPerSecond;
        const int SmallestWindow = 4 * HopsPerSecond;
        const int EstimateEvery = HopsPerSecond / 4;
        const int MinLag = 32;                  // 187 BPM
        const int MaxLag = 92;                  // 65 BPM
        const int Multiples = 4;
        const float UsualTempo = 118f;
        const float SteadyEnough = 0.12f;
        const int AgreeingEstimates = 4;
        const float SilentLevel = 0.0003f;
        const int SilentHops = 30;
        const int DropGapHops = 8 * HopsPerSecond;

        readonly int sampleRate;
        readonly int hopSize;
        readonly float lowPass, midPass;
        readonly float[] onsets = new float[Window];
        readonly float[] line = new float[Window];
        readonly float[] match = new float[MaxLag * Multiples + Multiples + 2];

        BandMeter meter;
        MusicFrame frame;
        long samplesDone;

        float lowState, lowState2, midState;
        float lowSum, midSum, highSum, hopPeak;
        int hopFill;
        float lowEnvelope, midEnvelope, highEnvelope;
        float lowLoudest, midLoudest, highLoudest;
        int hops, quietHops, soundHops, lastDropHop;
        float second, section;
        double songSum;

        double period;                          // seconds between beats, 0 when unknown
        double nextBeat;
        double candidatePeriod;
        int candidateCount, phaseMisses;

        public StandInAnalyzer(int sampleRate)
        {
            this.sampleRate = sampleRate;
            hopSize = sampleRate / HopsPerSecond;
            lowPass = OnePole(150f);
            midPass = OnePole(2500f);
            Reset();
        }

        public MusicFrame Current => frame;

        public void Reset()
        {
            meter = new BandMeter(sampleRate);
            Array.Clear(onsets, 0, onsets.Length);
            samplesDone = 0;
            lowState = lowState2 = midState = 0f;
            lowSum = midSum = highSum = hopPeak = 0f;
            hopFill = 0;
            lowEnvelope = midEnvelope = highEnvelope = 0f;
            lowLoudest = midLoudest = highLoudest = SilentLevel;
            hops = soundHops = 0;
            quietHops = SilentHops;
            lastDropHop = -DropGapHops;
            second = section = 0f;
            songSum = 0;
            period = nextBeat = candidatePeriod = 0;
            candidateCount = phaseMisses = 0;
            frame = new MusicFrame
            {
                LastBeatTime = double.NaN,
                NextBeatTime = double.NaN,
                SectionEnergy = 0.5f,
                Section = MusicSection.Medium,
                Silent = true
            };
        }

        public void Process(float[] samples, int count)
        {
            frame.Beat = false;
            frame.Drop = false;
            meter.Process(samples, count);

            for (int i = 0; i < count; i++)
            {
                float x = samples[i];
                lowState += (x - lowState) * lowPass;
                lowState2 += (lowState - lowState2) * lowPass;
                midState += (x - midState) * midPass;
                float mid = midState - lowState;
                float high = x - midState;
                lowSum += lowState2 * lowState2;
                midSum += mid * mid;
                highSum += high * high;
                hopPeak = Math.Max(hopPeak, Math.Abs(x));
                samplesDone++;
                if (++hopFill == hopSize)
                {
                    EndHop();
                }
            }

            frame.Time = samplesDone / (double)sampleRate;
            frame.Bass = meter.Bass;
            frame.Mid = meter.Mid;
            frame.High = meter.High;
            frame.Silent = quietHops >= SilentHops;
            frame.NextBeatTime = period > 0 && !frame.Silent ? Math.Max(nextBeat, frame.Time + 0.0001) : double.NaN;
        }

        void EndHop()
        {
            double now = samplesDone / (double)sampleRate;
            float low = (float)Math.Sqrt(lowSum / hopSize);
            float mid = (float)Math.Sqrt(midSum / hopSize);
            float high = (float)Math.Sqrt(highSum / hopSize);
            float onset = 2f * Rise(low, ref lowEnvelope, ref lowLoudest)
                + Rise(mid, ref midEnvelope, ref midLoudest)
                + 0.5f * Rise(high, ref highEnvelope, ref highLoudest);
            onsets[hops % Window] = onset;
            hops++;

            quietHops = hopPeak < SilentLevel ? quietHops + 1 : 0;
            bool silent = quietHops >= SilentHops;
            if (!silent)
            {
                MeasureLoudness((float)Math.Sqrt((lowSum + midSum + highSum) / hopSize));
            }
            hopFill = 0;
            lowSum = midSum = highSum = hopPeak = 0f;

            if (silent)
            {
                return;
            }
            if (hops % EstimateEvery == 0 && hops >= SmallestWindow)
            {
                Estimate(now);
            }
            if (period > 0 && now >= nextBeat)
            {
                frame.Beat = true;
                frame.LastBeatTime = nextBeat;
                while (nextBeat <= now)
                {
                    nextBeat += period;
                }
            }
        }

        static float Rise(float level, ref float envelope, ref float loudest)
        {
            loudest = Math.Max(level, Math.Max(loudest * 0.9995f, SilentLevel));
            float before = envelope;
            envelope = Math.Max(level, envelope * 0.85f);
            return Math.Max(0f, envelope - before) / loudest;
        }

        void MeasureLoudness(float loudness)
        {
            soundHops++;
            songSum += loudness;
            float before = section;
            second += (loudness - second) / Math.Min(soundHops, HopsPerSecond / 2);
            section += (loudness - section) / Math.Min(soundHops, 4 * HopsPerSecond);

            bool drop = soundHops > DropGapHops && hops - lastDropHop > DropGapHops && second > before * 1.9f;
            if (drop)
            {
                lastDropHop = hops;
                frame.Drop = true;
            }

            float ratio = section / (float)Math.Max(songSum / soundHops, SilentLevel);
            frame.SectionEnergy = Math.Max(0f, Math.Min(1f, 0.5f + (ratio - 1f) * 1.25f));
            float energy = frame.SectionEnergy;
            switch (frame.Section)
            {
                case MusicSection.Calm when energy > 0.36f:
                case MusicSection.Heavy when energy < 0.56f:
                    frame.Section = MusicSection.Medium;
                    break;
                case MusicSection.Medium when energy < 0.28f:
                    frame.Section = MusicSection.Calm;
                    break;
                case MusicSection.Medium when energy > 0.64f:
                    frame.Section = MusicSection.Heavy;
                    break;
            }
        }

        void Estimate(double now)
        {
            int n = Math.Min(hops, Window);
            float mean = 0f;
            for (int i = 0; i < n; i++)
            {
                line[i] = onsets[(hops - n + i) % Window];
                mean += line[i] / n;
            }
            for (int i = 0; i < n; i++)
            {
                line[i] -= mean;
            }

            int longest = Math.Min(match.Length - 1, n * 3 / 4);
            for (int lag = 0; lag <= longest; lag++)
            {
                float sum = 0f;
                for (int i = lag; i < n; i++)
                {
                    sum += line[i] * line[i - lag];
                }
                match[lag] = sum / (n - lag);
            }
            if (match[0] <= 0f)
            {
                return;
            }

            int best = 0;
            float bestScore = 0f;
            for (int lag = MinLag; lag <= MaxLag; lag++)
            {
                float sum = 0f;
                int used = 0;
                for (int k = 1; k <= Multiples && k * lag + 1 <= longest; k++, used++)
                {
                    sum += Math.Max(match[k * lag], Math.Max(match[k * lag - 1], match[k * lag + 1]));
                }
                double octaves = Math.Log(60f * HopsPerSecond / lag / UsualTempo, 2) / 0.7;
                float score = sum / used * (float)Math.Exp(-0.5 * octaves * octaves);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = lag;
                }
            }
            if (best == 0 || match[best] / match[0] < SteadyEnough)
            {
                return;
            }

            double lagExact = Refine(best, longest);
            Accept(lagExact / HopsPerSecond);
            if (period > 0)
            {
                FollowPhase(now, n);
            }
        }

        double Refine(int lag, int longest)
        {
            double exact = lag;
            for (int k = 1; k <= Multiples; k++)
            {
                int peak = (int)Math.Round(exact * k);
                if (peak + 2 > longest)
                {
                    break;
                }
                if (match[peak - 1] > match[peak]) peak--;
                else if (match[peak + 1] > match[peak]) peak++;
                float left = match[peak - 1], middle = match[peak], right = match[peak + 1];
                float bend = left - 2f * middle + right;
                double shift = bend < 0f ? 0.5 * (left - right) / bend : 0;
                exact = (peak + Math.Max(-0.5, Math.Min(0.5, shift))) / k;
            }
            return exact;
        }

        void Accept(double found)
        {
            if (period > 0 && Math.Abs(found / period - 1) < 0.04)
            {
                period += (found - period) * 0.3;
                candidateCount = 0;
            }
            else
            {
                candidateCount = Math.Abs(found / Math.Max(candidatePeriod, 0.01) - 1) < 0.04 ? candidateCount + 1 : 1;
                candidatePeriod = found;
                if (candidateCount >= (period > 0 ? AgreeingEstimates : 2))
                {
                    period = found;
                    phaseMisses = AgreeingEstimates;
                    candidateCount = 0;
                }
            }
            if (period > 0)
            {
                frame.Tempo = (float)(60 / period);
            }
        }

        void FollowPhase(double now, int n)
        {
            double step = period * HopsPerSecond;
            double bestBack = 0;
            float bestSum = float.MinValue;
            for (double back = 0; back < step; back += 0.5)
            {
                float sum = 0f, weight = 1f;
                for (double at = n - 1 - back; at >= 1; at -= step)
                {
                    int i = (int)at;
                    float part = (float)(at - i);
                    float here = line[i] + (i + 1 < n ? (line[i + 1] - line[i]) * part : 0f);
                    sum += here * weight;
                    weight *= 0.93f;
                }
                if (sum > bestSum)
                {
                    bestSum = sum;
                    bestBack = back;
                }
            }

            double beat = now - (bestBack + 0.5) / HopsPerSecond;
            double error = beat - nextBeat;
            error -= Math.Round(error / period) * period;
            if (Math.Abs(error) < period * 0.15)
            {
                nextBeat += error * 0.5;
                phaseMisses = 0;
            }
            else if (++phaseMisses >= AgreeingEstimates)
            {
                nextBeat += error;
                phaseMisses = 0;
            }
            while (nextBeat <= now - period * 0.5)
            {
                nextBeat += period;
            }
        }

        float OnePole(float hz)
        {
            return 1f - (float)Math.Exp(-2.0 * Math.PI * hz / sampleRate);
        }
    }
}
