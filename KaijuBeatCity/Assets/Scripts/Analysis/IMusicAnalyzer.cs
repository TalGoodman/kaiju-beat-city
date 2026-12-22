namespace KaijuBeatCity.Analysis
{
    /// <summary>
    /// Turns sound into the things the game reacts to. The rules are in docs/analyzer-contract.md.
    /// Plain C#: nothing in this folder may use Unity.
    /// </summary>
    public interface IMusicAnalyzer
    {
        /// <summary>What was heard up to the end of the last <see cref="Process"/> call.</summary>
        MusicFrame Current { get; }

        /// <summary>
        /// Takes the next mono samples, from -1 to 1. Called once per game frame with whatever
        /// arrived since the last one, which can be nothing. Must not allocate memory.
        /// </summary>
        void Process(float[] samples, int count);

        /// <summary>Forgets everything and starts again at time 0.</summary>
        void Reset();
    }
}
