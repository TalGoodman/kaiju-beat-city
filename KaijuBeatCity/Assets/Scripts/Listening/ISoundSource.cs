namespace KaijuBeatCity.Listening
{
    /// <summary>Where the game's music comes from: the computer, or later a built-in song.</summary>
    public interface ISoundSource
    {
        /// <summary>Mono sound that arrived this frame. Only the first SampleCount entries are valid.</summary>
        float[] Samples { get; }
        int SampleCount { get; }

        /// <summary>What is wrong, in words for the player. Null when all is well.</summary>
        string Problem { get; }
    }
}
