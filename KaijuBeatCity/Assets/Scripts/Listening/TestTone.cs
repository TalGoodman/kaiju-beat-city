using UnityEngine;

namespace KaijuBeatCity.Listening
{
    /// <summary>
    /// A loud tone with bass, mid and high parts. If the game could hear itself, all three bars
    /// would jump.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class TestTone : MonoBehaviour
    {
        const int SampleRate = 48000;
        const float Seconds = 2f;
        const float FadeSeconds = 0.02f;
        const float PartVolume = 0.3f;
        static readonly float[] PartsHz = { 80f, 1000f, 8000f };

        AudioSource source;

        public bool IsPlaying => source != null && source.isPlaying;

        void Awake()
        {
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.clip = CreateClip();
        }

        public void Play()
        {
            source.Play();
        }

        static AudioClip CreateClip()
        {
            int length = Mathf.RoundToInt(SampleRate * Seconds);
            var data = new float[length];
            for (int i = 0; i < length; i++)
            {
                float t = i / (float)SampleRate;
                float value = 0f;
                foreach (float hz in PartsHz)
                {
                    value += PartVolume * Mathf.Sin(2f * Mathf.PI * Mathf.Repeat(hz * t, 1f));
                }
                float fade = Mathf.Clamp01(Mathf.Min(t, Seconds - t) / FadeSeconds);
                data[i] = value * fade;
            }
            var clip = AudioClip.Create("Test tone", length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
