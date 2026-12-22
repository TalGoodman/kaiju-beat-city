namespace KaijuBeatCity.Analysis
{
    public enum MusicSection
    {
        Calm,
        Medium,
        Heavy
    }

    /// <summary>
    /// One moment of music. All times are in seconds of sound processed since the last reset,
    /// never clock time.
    /// </summary>
    public struct MusicFrame
    {
        /// <summary>How much sound has been processed.</summary>
        public double Time;

        /// <summary>Levels from 0 to 1, already adjusted for the player's volume.</summary>
        public float Bass;
        public float Mid;
        public float High;

        /// <summary>True when at least one beat fell inside the last Process call.</summary>
        public bool Beat;

        /// <summary>When the latest beat was. NaN before the first one.</summary>
        public double LastBeatTime;

        /// <summary>When the next beat is expected. Always later than Time. NaN when unknown.</summary>
        public double NextBeatTime;

        /// <summary>Beats per minute. 0 until a steady beat is found, then keeps the last known tempo.</summary>
        public float Tempo;

        /// <summary>How intense the last 8 seconds were, from 0 to 1, compared with the rest of the song.</summary>
        public float SectionEnergy;
        public MusicSection Section;

        /// <summary>True for the one Process call in which the music jumped from quiet to loud.</summary>
        public bool Drop;

        /// <summary>True when there is nothing to hear.</summary>
        public bool Silent;
    }
}
