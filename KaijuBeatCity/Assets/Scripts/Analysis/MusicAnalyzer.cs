using System;

namespace KaijuBeatCity.Analysis
{
    /// <summary>
    /// The music analyzer. It works in fixed steps of about 10 ms of sound that have nothing to do
    /// with how the sound is cut into calls, so the results are the same for every call size.
    /// </summary>
    public sealed class MusicAnalyzer : IMusicAnalyzer
    {
        const double HopSeconds = 0.01;
        const double SilentPower = 5e-10;        // about -93 dB: just above the noise of 16-bit sound
        const double SilentAfterSeconds = 0.4;   // longer than the gap between drum hits in most music
        const double QuietNowSeconds = 0.05;
        const double LateBeatSeconds = 0.1;
        const double SongOverSeconds = 4;        // the game ends a round after this much silence
        const double SongPauseSeconds = 1.5;     // longer than the gap some songs leave before a drop

        // An onset is measured this long after the hit that caused it began.
        const double OnsetDelaySeconds = 0.012;

        readonly double sampleRate, hopLength;
        readonly int hop;
        readonly BandLevels levels;
        readonly OnsetDetector onsets;
        readonly BeatTracker tracker;
        readonly SectionTracker sections;

        MusicFrame current;
        long samplesHeard;
        int hopFill;
        double hopPower;
        double quietFor;
        double nextBeat, lastGridBeat, waitingBeat;

        public MusicAnalyzer(int sampleRate)
        {
            if (sampleRate < 8000) throw new ArgumentOutOfRangeException(nameof(sampleRate));
            this.sampleRate = sampleRate;
            hop = (int)Math.Round(sampleRate * HopSeconds);
            hopLength = hop / this.sampleRate;
            levels = new BandLevels(sampleRate, hopLength);
            onsets = new OnsetDetector(sampleRate, hopLength);
            tracker = new BeatTracker(hopLength);
            sections = new SectionTracker(hopLength);
            Reset();
        }

        public MusicFrame Current => current;

        public void Reset()
        {
            levels.Reset();
            onsets.Reset();
            tracker.Reset();
            sections.Reset();
            samplesHeard = 0;
            hopFill = 0;
            hopPower = 0;
            quietFor = SongOverSeconds;
            nextBeat = lastGridBeat = waitingBeat = double.NaN;
            current = new MusicFrame
            {
                LastBeatTime = double.NaN,
                NextBeatTime = double.NaN,
                SectionEnergy = sections.Energy,
                Section = sections.Section,
                Silent = true
            };
        }

        public void Process(float[] samples, int count)
        {
            current.Beat = false;
            current.Drop = false;

            int at = 0;
            while (at < count)
            {
                int run = Math.Min(count - at, hop - hopFill);
                if (nextBeat >= 0)               // stop exactly on the beat, wherever the call ends
                    run = (int)Math.Max(1, Math.Min(run, Math.Ceiling(nextBeat * sampleRate) - samplesHeard));

                for (int end = at + run; at < end; at++)
                {
                    float sample = samples[at];
                    if (!(Math.Abs(sample) <= 16f)) sample = 0f;    // also catches broken values (NaN)
                    hopPower += sample * sample;
                    levels.Add(sample);
                    onsets.Add(sample);
                }
                samplesHeard += run;
                hopFill += run;
                current.Time = samplesHeard / sampleRate;

                bool hopDone = hopFill == hop;
                if (hopDone) FinishHop();
                PassBeats(hopDone);
            }
            if (current.Silent) current.Beat = false;
            current.NextBeatTime = current.Silent ? double.NaN : nextBeat;
        }

        void FinishHop()
        {
            bool quiet = hopPower / hop < SilentPower;
            hopPower = 0;
            hopFill = 0;

            double quietBefore = quietFor;
            quietFor = quiet ? Math.Min(quietFor + hopLength, SongOverSeconds) : 0;
            current.Silent = quietFor >= SilentAfterSeconds;

            levels.Measure(hop, current.Silent);
            current.Bass = levels.Bass;
            current.Mid = levels.Mid;
            current.High = levels.High;

            onsets.Measure();
            if (quietFor >= SongOverSeconds)
            {
                if (quietBefore < SongOverSeconds) tracker.Unlock();
                nextBeat = double.NaN;
            }
            else
            {
                tracker.Add(onsets, current.Time - OnsetDelaySeconds);
                FollowTracker();
            }

            if (quietFor >= SongPauseSeconds) sections.StartOver();
            else if (!quiet && sections.Add(levels.Loudness)) current.Drop = true;
            current.SectionEnergy = sections.Energy;
            current.Section = sections.Section;
        }

        void FollowTracker()
        {
            if (!tracker.Locked)
            {
                nextBeat = double.NaN;
                return;
            }
            double period = tracker.Period;
            // The first grid beat that is not the one just passed, even if the grid moved a little.
            double earliest = current.Time;
            if (lastGridBeat > current.Time - period) earliest = Math.Max(earliest, lastGridBeat + period * 0.5);
            double beats = Math.Floor((earliest - tracker.GridBeat) / period) + 1;
            nextBeat = tracker.GridBeat + beats * period;
            if (!current.Silent) current.Tempo = (float)(60 / period);
        }

        void PassBeats(bool hopDone)
        {
            bool passed = nextBeat <= current.Time;
            while (nextBeat <= current.Time)
            {
                lastGridBeat = waitingBeat = nextBeat;
                nextBeat += tracker.Period;
            }
            if (double.IsNaN(waitingBeat) || !(passed || hopDone)) return;

            // Nothing playing on the beat: either the music just stopped, or the drum hit that will
            // break the quiet is about to come. Wait a moment before announcing it.
            if (current.Time - waitingBeat > LateBeatSeconds) waitingBeat = double.NaN;
            else if (quietFor < QuietNowSeconds)
            {
                current.Beat = true;
                current.LastBeatTime = waitingBeat;
                waitingBeat = double.NaN;
            }
        }
    }
}
