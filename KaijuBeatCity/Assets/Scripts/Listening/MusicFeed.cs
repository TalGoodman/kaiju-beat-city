using KaijuBeatCity.Analysis;
using UnityEngine;

namespace KaijuBeatCity.Listening
{
    /// <summary>Passes sound to the analyzer each frame and keeps smooth song time for the game.</summary>
    [DefaultExecutionOrder(-90)]
    public sealed class MusicFeed : MonoBehaviour
    {
        /// <summary>This much silence means the song is over.</summary>
        public const float SongOverSeconds = 4f;

        const float NoSamplesSeconds = 0.3f;
        const double LargestDrift = 0.1;

        [SerializeField] SystemAudioListener listener;

        IMusicAnalyzer analyzer;
        double offset;
        float sinceSamples;

        public ISoundSource Source { get; set; }
        public MusicFrame Frame { get; private set; }
        public BeatClock Beat { get; } = new BeatClock();

        /// <summary>Seconds of sound so far. It never jumps back, even when a new song starts.</summary>
        public double SongTime { get; private set; }

        public bool Hearing { get; private set; }
        public float SilentSeconds { get; private set; }

        /// <summary>While true, the beat carries on at the last known tempo and ignores what is heard.</summary>
        public bool HoldTempo { get; set; }

        void Awake()
        {
            Source = listener;
            analyzer = new MusicAnalyzer(SystemAudioListener.SampleRate);
        }

        void Update()
        {
            float deltaTime = Time.deltaTime;
            analyzer.Process(Source.Samples, Source.SampleCount);
            Frame = analyzer.Current;

            sinceSamples = Source.SampleCount > 0 ? 0f : sinceSamples + deltaTime;
            Hearing = !Frame.Silent && sinceSamples < NoSamplesSeconds;
            if (Hearing && SilentSeconds >= SongOverSeconds)
            {
                offset += Frame.Time;
                analyzer.Reset();
                Frame = analyzer.Current;
            }
            SilentSeconds = Hearing ? 0f : SilentSeconds + deltaTime;

            UpdateSongTime(deltaTime);
            Beat.Advance(SongTime, Frame.NextBeatTime + offset, Hearing && !HoldTempo ? Frame.Tempo : 0f, deltaTime);
        }

        void UpdateSongTime(float deltaTime)
        {
            double expected = SongTime + deltaTime;
            double heard = Frame.Time + offset;
            double drift = heard - expected;
            if (drift > LargestDrift)
            {
                expected = heard;
            }
            else if (drift < -LargestDrift)
            {
                // Sound stopped arriving for a moment. Song time carries on from here.
                offset -= drift;
            }
            else
            {
                expected += drift * Mathf.Min(1f, 6f * deltaTime);
            }
            SongTime = System.Math.Max(SongTime, expected);
        }
    }
}
