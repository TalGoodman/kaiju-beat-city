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
        // It follows a quieter song faster than a louder one, so the game's sounds never stay too loud.
        const float LouderPerSecond = 1.2f, QuieterPerSecond = 3f;

        [SerializeField] SystemAudioListener listener;

        IMusicAnalyzer analyzer;
        double offset;
        float sinceSamples;

        public ISoundSource Source { get; private set; }
        public MusicFrame Frame { get; private set; }
        public BeatClock Beat { get; } = new BeatClock();

        /// <summary>Seconds of sound so far. It never jumps back, even when a new song starts.</summary>
        public double SongTime { get; private set; }

        public bool Hearing { get; private set; }

        /// <summary>How long the music has been silent. It waits while the sound is only lost.</summary>
        public float SilentSeconds { get; private set; }

        /// <summary>The game can't hear the music just now, though it is probably still playing.</summary>
        public bool Lost => Source.Lost;

        /// <summary>The game's own sounds are heard along with the music, on older versions of Windows.</summary>
        public bool HearsItself => ReferenceEquals(Source, listener) && listener.Mode == ListenMode.Everything;

        /// <summary>How loud the music is, as an average level. Kept as one number, never as sound.</summary>
        public float Loudness { get; private set; }

        /// <summary>While true, the beat carries on at the last known tempo and ignores what is heard.</summary>
        public bool HoldTempo { get; set; }

        void Awake()
        {
            ListenToComputer();
        }

        /// <summary>Hears everything the computer plays, except this game.</summary>
        public void ListenToComputer()
        {
            if (!ReferenceEquals(Source, listener))
            {
                Use(listener, SystemAudioListener.SampleRate);
                listener.enabled = true;
            }
        }

        /// <summary>
        /// Hears a built-in song, and starts fresh even if it is the same one again. The game stops
        /// listening to the computer meanwhile.
        /// </summary>
        public void ListenTo(ISoundSource source, int sampleRate)
        {
            listener.enabled = false;
            Use(source, sampleRate);
        }

        void Use(ISoundSource source, int sampleRate)
        {
            Source = source;
            offset = SongTime;
            analyzer = new MusicAnalyzer(sampleRate);
            Frame = analyzer.Current;
        }

        void Update()
        {
            float deltaTime = Time.deltaTime;
            analyzer.Process(Source.Samples, Source.SampleCount);
            Frame = analyzer.Current;

            sinceSamples = Source.SampleCount > 0 ? 0f : sinceSamples + deltaTime;
            Hearing = !Frame.Silent && sinceSamples < NoSamplesSeconds;
            float silentBefore = SilentSeconds;
            SilentSeconds = Hearing ? 0f : Lost ? SilentSeconds : SilentSeconds + deltaTime;
            if (silentBefore < SongOverSeconds && SilentSeconds >= SongOverSeconds)
            {
                // The song is over. This also clears the last bits of its sound from memory.
                offset += Frame.Time;
                analyzer.Reset();
                Frame = analyzer.Current;
            }
            MeasureLoudness(deltaTime);

            UpdateSongTime(deltaTime);
            Beat.Advance(SongTime, Frame.NextBeatTime + offset, Hearing && !HoldTempo ? Frame.Tempo : 0f, deltaTime);
        }

        void MeasureLoudness(float deltaTime)
        {
            if (Source.SampleCount == 0 || !Hearing)
            {
                return;
            }
            float power = 0f;
            for (int i = 0; i < Source.SampleCount; i++)
            {
                power += Source.Samples[i] * Source.Samples[i];
            }
            float now = Mathf.Sqrt(power / Source.SampleCount);
            float speed = now > Loudness ? LouderPerSecond : QuieterPerSecond;
            Loudness = Mathf.Lerp(Loudness, now, 1f - Mathf.Exp(-speed * deltaTime));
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
