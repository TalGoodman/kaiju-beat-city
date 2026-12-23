using System;

namespace KaijuBeatCity.Analysis
{
    /// <summary>
    /// Settles two questions that a search for repeating hits leaves open, because the same hits
    /// repeat either way: is the real beat twice as fast, and is it halfway between the hits found?
    /// It does so the way a listener does, from where the snare, the kick and the hats fall.
    ///
    /// The numbers were fitted to hundreds of randomly generated rhythms at 68 to 178 BPM.
    /// </summary>
    internal sealed class BeatJudge
    {
        const int Places = 8;                    // steps of a quarter beat, over two beats
        const double HalfLifeSeconds = 4;
        const double SettleSeconds = 0.03;       // the very latest values are not complete yet

        readonly double hop;
        readonly int memory;
        readonly Track low, mid, high, snare;
        readonly float[] weight;
        readonly double[] drums = new double[Places];
        long steps;
        int heard;
        double latest;

        sealed class Track
        {
            public readonly float[] Values;
            public readonly double[] At = new double[Places];    // average strength at each place
            public Track(int memory) => Values = new float[memory];
        }

        public BeatJudge(double hopSeconds, int memory)
        {
            hop = hopSeconds;
            this.memory = memory;
            low = new Track(memory);
            mid = new Track(memory);
            high = new Track(memory);
            snare = new Track(memory);
            weight = new float[memory];
            for (int i = 0; i < memory; i++) weight[i] = (float)Math.Pow(0.5, i * hop / HalfLifeSeconds);
        }

        public void Clear()
        {
            Array.Clear(low.Values, 0, memory);
            Array.Clear(mid.Values, 0, memory);
            Array.Clear(high.Values, 0, memory);
            Array.Clear(snare.Values, 0, memory);
            steps = 0;
            heard = 0;
        }

        /// <param name="time">The moment the latest values describe.</param>
        public void Add(OnsetDetector onsets, double time)
        {
            int at = (int)(steps % memory);
            low.Values[at] = onsets.Low;
            mid.Values[at] = onsets.Mid;
            high.Values[at] = onsets.High;
            snare.Values[at] = 0f;
            if (steps >= OnsetDetector.SnareDelay)
                snare.Values[(int)((steps - OnsetDetector.SnareDelay) % memory)] = onsets.Snare;
            steps++;
            if (heard < memory) heard++;
            latest = time;
        }

        /// <summary>Above 0 when the music has twice as many beats as this grid. Further from 0 is more certain.</summary>
        public double TwiceAsFast(double beat, double period)
        {
            Measure(beat, period);

            // A snare on every second beat comes back after two beats. If it is already back after
            // one, this grid is counting only half the beats.
            int first = Strongest(snare.At);
            double strongest = snare.At[first];
            double anySnare = strongest / (strongest + 0.05);
            double snareReturns = anySnare * snare.At[(first + 4) % Places] / (strongest + 0.0001);

            // Halfway between slow beats, a fast song has full beats and a slow one has little.
            for (int i = 0; i < Places; i++) drums[i] = low.At[i] + mid.At[i];
            first = Strongest(drums);
            double loudest = drums[first] + 0.02;
            double halfway = Math.Min(drums[(first + 2) % Places], drums[(first + 6) % Places]) / loudest;
            double quarterway = 0;
            for (int i = 1; i < Places; i += 2) quarterway += drums[(first + i) % Places] / 4 / loudest;

            // Hats at the quarters of a slow beat are ordinary eighth notes in a fast song.
            double quickHats = 0;
            for (int i = 1; i < Places; i += 2) quickHats += high.At[i] / 4 / (high.At[Strongest(high.At)] + 0.02);

            return 8.2 * snareReturns - 4.6 * anySnare + 5.4 * halfway + 4.7 * quarterway + 3.2 * quickHats - 3.9;
        }

        /// <summary>Above 0 when the beat is where the grid says, below 0 when it is half a beat later.</summary>
        public double OnTheBeat(double beat, double period)
        {
            Measure(beat, period);
            double size = low.At[Strongest(low.At)] + snare.At[Strongest(snare.At)] + 0.02;
            return (1.7 * Lead(low) + 6.6 * Lead(snare) + 9.3 * Lead(mid) + 2.7 * Lead(high)) / size;
        }

        // How much stronger a sound is on the beat than halfway between beats.
        static double Lead(Track track)
        {
            return (track.At[0] + track.At[4] - track.At[2] - track.At[6]) / 2;
        }

        static int Strongest(double[] values)
        {
            int best = 0;
            for (int i = 1; i < values.Length; i++)
                if (values[i] > values[best]) best = i;
            return best;
        }

        void Measure(double beat, double period)
        {
            double newest = latest - SettleSeconds;
            for (int place = 0; place < Places; place++)
            {
                double time = beat + place * period / 4;
                time += Math.Floor((newest - time) / (2 * period)) * 2 * period;

                double lowSum = 0, midSum = 0, highSum = 0, snareSum = 0, total = 0;
                for (double age = (latest - time) / hop; age < heard - 3; age += 2 * period / hop)
                {
                    int centre = (int)Math.Round(age);
                    double w = weight[centre];
                    lowSum += w * Near(low, centre);
                    midSum += w * Near(mid, centre);
                    highSum += w * Near(high, centre);
                    snareSum += w * Near(snare, centre);
                    total += w;
                }
                if (total <= 0) total = 1;
                low.At[place] = lowSum / total;
                mid.At[place] = midSum / total;
                high.At[place] = highSum / total;
                snare.At[place] = snareSum / total;
            }
        }

        // The average over 50 ms, so hits played slightly early or late count in full.
        double Near(Track track, int age)
        {
            double sum = 0;
            for (int i = age - 2; i <= age + 2; i++) sum += track.Values[(int)((steps - 1 - i) % memory)];
            return sum / 5;
        }
    }
}
