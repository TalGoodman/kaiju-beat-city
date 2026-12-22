using System;

namespace KaijuBeatCity.Listening
{
    /// <summary>
    /// The beat the game moves to. It follows the music when a beat is known, and otherwise keeps
    /// going at the last known tempo, so the kaiju never stops mid-step.
    /// </summary>
    public sealed class BeatClock
    {
        const double StartingTempo = 110;
        const double FollowPerSecond = 12;

        bool following;
        int lastHitBeat = -1;

        public double Interval { get; private set; } = 60 / StartingTempo;
        public double LastBeat { get; private set; }
        public double NextBeat { get; private set; } = 60 / StartingTempo;

        /// <summary>Counts beats, so odd and even beats can use different feet.</summary>
        public int Index { get; private set; }

        /// <summary>True in the frame a beat lands.</summary>
        public bool BeatNow { get; private set; }

        public void Advance(double songTime, double musicNextBeat, float tempo, double deltaTime)
        {
            BeatNow = false;
            bool known = tempo > 0f && !double.IsNaN(musicNextBeat);
            if (tempo > 0f)
            {
                Interval = 60.0 / tempo;
            }
            if (known)
            {
                double error = musicNextBeat - NextBeat;
                error -= Math.Round(error / Interval) * Interval;
                NextBeat += following ? error * Math.Min(1, FollowPerSecond * deltaTime) : error;
            }
            following = known;

            if (songTime < NextBeat)
            {
                return;
            }
            if (songTime - LastBeat > Interval * 0.5)
            {
                LastBeat = NextBeat;
                Index++;
                BeatNow = true;
            }
            NextBeat += (Math.Floor((songTime - NextBeat) / Interval) + 1) * Interval;
        }

        /// <summary>0 just after a beat, 1 when the next one lands.</summary>
        public float Phase(double songTime)
        {
            double length = Math.Max(NextBeat - LastBeat, 0.001);
            return (float)Math.Max(0, Math.Min(1, (songTime - LastBeat) / length));
        }

        /// <summary>
        /// Judges a button press. Each beat can be hit once. The error is negative when early.
        /// </summary>
        public bool TryHit(double songTime, double window, out float error)
        {
            bool nearLast = songTime - LastBeat < NextBeat - songTime;
            error = (float)(songTime - (nearLast ? LastBeat : NextBeat));
            int beat = nearLast ? Index : Index + 1;
            if (Math.Abs(error) > window || beat == lastHitBeat)
            {
                return false;
            }
            lastHitBeat = beat;
            return true;
        }
    }
}
