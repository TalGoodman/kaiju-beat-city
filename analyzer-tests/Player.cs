using System;
using System.Collections.Generic;

namespace KaijuBeatCity.Analysis.Tests
{
    /// <summary>Everything the analyzer reported while one song played.</summary>
    sealed class Recording
    {
        public const double FootstepLead = 0.2;     // the game starts a footstep this early
        public const double CloseEnough = 0.05;
        public const double WarmUp = 8;

        public Song Song;
        public readonly List<MusicFrame> Frames = new List<MusicFrame>();

        /// <summary>Feeds the song in blocks, the way the game does.</summary>
        public static Recording Play(Song song, int block = 800, double volume = 1)
        {
            var recording = new Recording { Song = song };
            var analyzer = new MusicAnalyzer(song.SampleRate);
            var buffer = new float[block];
            for (int at = 0; at < song.Samples.Length; at += block)
            {
                int count = Math.Min(block, song.Samples.Length - at);
                for (int i = 0; i < count; i++) buffer[i] = (float)(song.Samples[at + i] * volume);
                analyzer.Process(buffer, count);
                recording.Frames.Add(analyzer.Current);
            }
            return recording;
        }

        /// <summary>The largest tempo error in any frame after the warm-up.</summary>
        public double TempoError()
        {
            double worst = 0;
            foreach (MusicFrame frame in Frames)
                if (frame.Time >= WarmUp) worst = Math.Max(worst, Math.Abs(frame.Tempo - Song.Tempo));
            return worst;
        }

        /// <summary>How often the tempo changed to about half or double after the warm-up.</summary>
        public int OctaveJumps()
        {
            int jumps = 0;
            double before = 0;
            foreach (MusicFrame frame in Frames)
            {
                if (frame.Time < WarmUp || frame.Tempo <= 0) continue;
                if (before > 0 && Math.Abs(Math.Log(frame.Tempo / before, 2)) > 0.8) jumps++;
                before = frame.Tempo;
            }
            return jumps;
        }

        /// <summary>
        /// Beat times that would have started a footstep: the first moment NextBeatTime comes within
        /// 200 ms counts, once per predicted beat, even if the prediction jumps afterwards.
        /// </summary>
        public List<double> Footsteps()
        {
            var steps = new List<double>();
            double latest = double.NegativeInfinity;
            foreach (MusicFrame frame in Frames)
            {
                double next = frame.NextBeatTime;
                if (double.IsNaN(next) || next - frame.Time > FootstepLead) continue;
                if (next - latest < CloseEnough) continue;      // the same beat, slightly refined
                steps.Add(next);
                latest = next;
            }
            return steps;
        }

        /// <summary>
        /// Share of beats predicted within 50 ms. For each real beat, the prediction that counts is the
        /// one held 200 ms before it. Every footstep with no real beat near it adds a miss.
        /// </summary>
        public double PredictionScore()
        {
            List<double> errors = PredictionErrors();
            int hits = 0;
            foreach (double error in errors)
                if (error <= CloseEnough) hits++;
            int extra = 0;
            foreach (double step in Footsteps())
                if (step >= WarmUp && step <= Song.Seconds && DistanceToBeat(step) > CloseEnough) extra++;
            return hits / (double)(errors.Count + extra);
        }

        /// <summary>The largest error among the predictions that count as hits.</summary>
        public double WorstMilliseconds()
        {
            double worst = 0;
            foreach (double error in PredictionErrors())
                if (error <= CloseEnough) worst = Math.Max(worst, error * 1000);
            return worst;
        }

        /// <summary>The furthest any prediction moved after its footstep had started.</summary>
        public double WorstShiftMilliseconds()
        {
            double worst = 0, started = double.NaN;
            foreach (MusicFrame frame in Frames)
            {
                double next = frame.NextBeatTime;
                if (frame.Time < WarmUp || !(next - frame.Time <= FootstepLead)) continue;
                if (Math.Abs(next - started) > 0.15 || double.IsNaN(started)) started = next;     // another beat
                worst = Math.Max(worst, Math.Abs(next - started) * 1000);
            }
            return worst;
        }

        List<double> PredictionErrors()
        {
            var errors = new List<double>();
            int frame = 0;
            foreach (double beat in Song.Beats)
            {
                if (beat < WarmUp || beat > Song.Seconds) continue;
                while (frame + 1 < Frames.Count && Frames[frame + 1].Time <= beat - FootstepLead) frame++;
                double next = Frames[frame].NextBeatTime;
                errors.Add(double.IsNaN(next) ? double.PositiveInfinity : Math.Abs(next - beat));
            }
            return errors;
        }

        double DistanceToBeat(double time)
        {
            double nearest = double.PositiveInfinity;
            foreach (double beat in Song.Beats) nearest = Math.Min(nearest, Math.Abs(beat - time));
            return nearest;
        }

        /// <summary>The time of every beat reported.</summary>
        public List<double> Beats()
        {
            var beats = new List<double>();
            foreach (MusicFrame frame in Frames)
                if (frame.Beat) beats.Add(frame.LastBeatTime);
            return beats;
        }

        /// <summary>The end time of every call that reported a drop.</summary>
        public List<double> Drops()
        {
            var drops = new List<double>();
            foreach (MusicFrame frame in Frames)
                if (frame.Drop) drops.Add(frame.Time);
            return drops;
        }
    }
}
