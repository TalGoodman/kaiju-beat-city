using System;

namespace KaijuBeatCity.Analysis
{
    /// <summary>Listens to a whole song before the round, much faster than it plays.</summary>
    public static class SongScan
    {
        const int Block = 800;
        const int CompareSeconds = 4;

        /// <summary>The drop with the biggest jump in loudness.</summary>
        /// <returns>Seconds into the song. NaN when it has no drop.</returns>
        public static double FindBiggestDrop(float[] song, int sampleRate)
        {
            var analyzer = new MusicAnalyzer(sampleRate);
            var block = new float[Block];
            double best = double.NaN, bestJump = 0;
            for (int at = 0; at + Block <= song.Length; at += Block)
            {
                Array.Copy(song, at, block, 0, Block);
                analyzer.Process(block, Block);
                if (!analyzer.Current.Drop)
                {
                    continue;
                }
                int compare = CompareSeconds * sampleRate;
                double jump = Loudness(song, at, compare) / (Loudness(song, at - compare, compare) + 1e-4);
                if (jump > bestJump)
                {
                    bestJump = jump;
                    best = analyzer.Current.Time;
                }
            }
            return best;
        }

        static double Loudness(float[] song, int from, int count)
        {
            int start = Math.Max(0, from), end = Math.Min(song.Length, from + count);
            double sum = 0;
            for (int i = start; i < end; i++)
            {
                sum += song[i] * song[i];
            }
            return Math.Sqrt(sum / Math.Max(1, end - start));
        }
    }
}
