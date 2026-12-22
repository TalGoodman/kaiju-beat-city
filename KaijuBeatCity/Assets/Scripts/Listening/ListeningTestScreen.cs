using UnityEngine;
using UnityEngine.UIElements;

namespace KaijuBeatCity.Listening
{
    /// <summary>Phase 1 test screen: three moving bars and a loud test tone button.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class ListeningTestScreen : MonoBehaviour
    {
        const float NoMusicSeconds = 4f;

        [SerializeField] SystemAudioListener listener;
        [SerializeField] TestTone tone;

        BandMeter meter;
        VisualElement bassFill, midFill, highFill;
        Label heardLabel, statusLabel;
        Button toneButton;
        float silentSince;

        public BandMeter Meter => meter;

        void OnEnable()
        {
            meter = new BandMeter(SystemAudioListener.SampleRate);
            silentSince = Time.unscaledTime;

            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            bassFill = root.Q("bassFill");
            midFill = root.Q("midFill");
            highFill = root.Q("highFill");
            heardLabel = root.Q<Label>("heardLabel");
            statusLabel = root.Q<Label>("statusLabel");
            toneButton = root.Q<Button>("toneButton");
            toneButton.clicked += tone.Play;
        }

        void OnDisable()
        {
            if (toneButton != null)
            {
                toneButton.clicked -= tone.Play;
            }
        }

        void Update()
        {
            meter.Process(listener.Samples, listener.SampleCount);
            SetHeight(bassFill, meter.Bass);
            SetHeight(midFill, meter.Mid);
            SetHeight(highFill, meter.High);

            if (!meter.IsSilent)
            {
                silentSince = Time.unscaledTime;
            }
            heardLabel.text = HeardText();
            statusLabel.text = StatusText();
            toneButton.text = tone.IsPlaying ? "Playing test tone..." : "Play loud test tone";
        }

        string HeardText()
        {
            if (!meter.IsSilent)
            {
                return $"Hearing sound at {meter.Decibels:0} dB";
            }
            return Time.unscaledTime - silentSince > NoMusicSeconds
                ? "I can't hear any music. Play a song on this computer."
                : "Silence";
        }

        string StatusText()
        {
            if (listener.Problem != null)
            {
                return listener.Problem;
            }
            return $"Listening to everything except this game (Windows build {listener.WindowsBuild})";
        }

        static void SetHeight(VisualElement fill, float level)
        {
            fill.style.height = Length.Percent(level * 100f);
        }
    }
}
