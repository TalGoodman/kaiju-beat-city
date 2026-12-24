namespace KaijuBeatCity.Listening
{
    /// <summary>Where the game's music comes from: the computer, or a built-in song.</summary>
    public interface ISoundSource
    {
        /// <summary>Mono sound that arrived this frame. Only the first SampleCount entries are valid.</summary>
        float[] Samples { get; }
        int SampleCount { get; }

        /// <summary>
        /// True while the sound is missing because of a fault, such as a change of headphones. The
        /// music may well be playing on, so this is not the end of the song.
        /// </summary>
        bool Lost { get; }

        /// <summary>What is wrong, in words for the player. Null when all is well.</summary>
        string Problem { get; }
    }
}
