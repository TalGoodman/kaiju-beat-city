using System;

namespace KaijuBeatCity.Analysis
{
    /// <summary>Follows how intense the music is over many seconds, and spots the moment quiet music turns loud.</summary>
    internal sealed class SectionTracker
    {
        const double SectionSeconds = 8;
        const double RangeMemorySeconds = 180;   // how slowly an old quiet or loud part stops mattering
        const double SmallestRange = 8, LargestRange = 24;   // decibels
        const float EnterHeavy = 0.68f, LeaveHeavy = 0.57f;
        const float EnterCalm = 0.32f, LeaveCalm = 0.43f;
        const double ShortestSectionSeconds = 2;
        const double AwaySeconds = 8;            // a section can't return sooner than this, which prevents flicker

        const double ShortSeconds = 0.3;         // loudness "right now", long enough to outweigh a single hit
        const double QuietSeconds = 4;           // how long it must have been quieter before a drop
        const double DropJump = 6;               // decibels
        const double DropGapSeconds = 8;

        readonly double hop;
        readonly double[] section, moment;       // loudness per hop, ring buffers
        readonly double[] shortLevels;           // decibels, ring buffer

        long hops;                               // hops with sound since the last long silence
        long sectionHops;
        double quietest, loudest;
        double sinceChange, sinceDrop;
        readonly double[] left = new double[3];  // when each section was last left

        public SectionTracker(double hopSeconds)
        {
            hop = hopSeconds;
            section = new double[(int)(SectionSeconds / hop)];
            moment = new double[(int)(ShortSeconds / hop)];
            shortLevels = new double[(int)(QuietSeconds / hop) + moment.Length];
            Reset();
        }

        public float Energy { get; private set; }
        public MusicSection Section { get; private set; }

        public void Reset()
        {
            Array.Clear(section, 0, section.Length);
            sectionHops = 0;
            quietest = loudest = double.NaN;
            sinceChange = 0;
            sinceDrop = DropGapSeconds;
            Energy = 0.5f;
            Section = MusicSection.Medium;
            for (int i = 0; i < left.Length; i++) left[i] = double.NegativeInfinity;
            StartOver();
        }

        /// <summary>After a long silence: whatever comes next is a song starting, not a drop.</summary>
        public void StartOver()
        {
            Array.Clear(moment, 0, moment.Length);
            hops = 0;
        }

        /// <summary>Takes the loudness of one hop. Call it only while there is sound. Returns true on a drop.</summary>
        public bool Add(double loudness)
        {
            sinceChange += hop;
            sinceDrop += hop;
            UpdateSection(loudness);
            return UpdateDrop(loudness);
        }

        void UpdateSection(double loudness)
        {
            section[(int)(sectionHops % section.Length)] = loudness;
            sectionHops++;
            if (sectionHops < section.Length) return;     // too early to compare

            double level = Decibels(Sum(section) / section.Length);
            if (double.IsNaN(quietest)) quietest = loudest = level;
            quietest = Math.Min(level, quietest + (level - quietest) * hop / RangeMemorySeconds);
            loudest = Math.Max(level, loudest + (level - loudest) * hop / RangeMemorySeconds);
            quietest = Math.Max(quietest, loudest - LargestRange);

            double middle = (quietest + loudest) / 2;
            double range = Math.Max(SmallestRange, loudest - quietest);
            Energy = (float)Math.Max(0, Math.Min(1, 0.5 + (level - middle) / range));

            double heard = sectionHops * hop;
            MusicSection next = Section;
            if (Energy > EnterHeavy) next = MusicSection.Heavy;
            else if (Energy < EnterCalm) next = MusicSection.Calm;
            else if (Section == MusicSection.Heavy && Energy < LeaveHeavy) next = MusicSection.Medium;
            else if (Section == MusicSection.Calm && Energy > LeaveCalm) next = MusicSection.Medium;
            if (next == Section || sinceChange < ShortestSectionSeconds || heard - left[(int)next] < AwaySeconds) return;
            left[(int)Section] = heard;
            Section = next;
            sinceChange = 0;
        }

        bool UpdateDrop(double loudness)
        {
            moment[(int)(hops % moment.Length)] = loudness;
            double now = Decibels(Sum(moment) / moment.Length);
            shortLevels[(int)(hops % shortLevels.Length)] = now;
            hops++;
            if (hops < shortLevels.Length) return false;

            if (sinceDrop < DropGapSeconds) return false;
            double loudestBefore = double.NegativeInfinity;
            // Oldest first, leaving out the newest ones, because they overlap the present.
            for (int i = 0; i < shortLevels.Length - moment.Length; i++)
                loudestBefore = Math.Max(loudestBefore, shortLevels[(int)((hops + i) % shortLevels.Length)]);
            if (now < loudestBefore + DropJump) return false;
            sinceDrop = 0;
            return true;
        }

        static double Sum(double[] values)
        {
            double sum = 0;
            for (int i = 0; i < values.Length; i++) sum += values[i];
            return sum;
        }

        static double Decibels(double power)
        {
            return 10 * Math.Log10(Math.Max(power, 1e-14));
        }
    }
}
