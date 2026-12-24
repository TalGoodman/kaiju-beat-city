using System;
using System.Threading.Tasks;
using KaijuBeatCity.Analysis;
using UnityEngine;

namespace KaijuBeatCity.Listening
{
    /// <summary>
    /// Plays a built-in song and hands the same sound straight to the analyzer. The song is scanned
    /// before the round, so the game knows when the biggest drop comes.
    /// </summary>
    [DefaultExecutionOrder(-95)]
    [RequireComponent(typeof(AudioSource))]
    public sealed class SongPlayer : MonoBehaviour, ISoundSource
    {
        const int LongestStep = 9600;

        AudioSource source;
        float[] song;
        int heard;
        Task<double> scan;
        bool paused;

        public float[] Samples { get; } = new float[LongestStep];
        public int SampleCount { get; private set; }
        public bool Lost => false;
        public string Problem => null;

        public bool Ready => scan != null && scan.IsCompleted;

        /// <summary>Seconds into the song. NaN when the song has no drop.</summary>
        public double BiggestDrop => Ready && !scan.IsFaulted ? scan.Result : double.NaN;

        /// <summary>Seconds of the song played so far.</summary>
        public double Position => source.clip != null ? source.timeSamples / (double)source.clip.frequency : 0;

        public bool Playing { get; private set; }

        void Awake()
        {
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
        }

        public void Load(AudioClip clip)
        {
            Stop();
            source.clip = clip;
            var raw = new float[clip.samples * clip.channels];
            clip.GetData(raw, 0);
            song = ToMono(raw, clip.channels);
            float[] scanned = song;
            int rate = clip.frequency;
            scan = Task.Run(() => SongScan.FindBiggestDrop(scanned, rate));
        }

        public void Play()
        {
            heard = 0;
            paused = false;
            source.timeSamples = 0;
            source.Play();
            Playing = true;
        }

        public void Pause(bool on)
        {
            paused = on;
            if (on)
            {
                source.Pause();
            }
            else if (Playing)
            {
                source.UnPause();
            }
        }

        public void Stop()
        {
            source.Stop();
            Playing = false;
            SampleCount = 0;
        }

        /// <summary>Collects the sound played since the last frame, before MusicFeed reads it.</summary>
        void Update()
        {
            SampleCount = 0;
            if (!Playing || paused)
            {
                return;
            }
            // It stops by itself at the end, and then only the last bit is left to hand over.
            int now = source.isPlaying ? source.timeSamples : heard > 0 ? song.Length : 0;
            SampleCount = Mathf.Clamp(now - heard, 0, LongestStep);
            Array.Copy(song, heard, Samples, 0, SampleCount);
            heard += SampleCount;
            if (heard >= song.Length)
            {
                Playing = false;
            }
        }

        static float[] ToMono(float[] raw, int channels)
        {
            var mono = new float[raw.Length / channels];
            for (int i = 0; i < mono.Length; i++)
            {
                float sum = 0f;
                for (int c = 0; c < channels; c++)
                {
                    sum += raw[i * channels + c];
                }
                mono[i] = sum / channels;
            }
            return mono;
        }
    }
}
