using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using UnityEngine;

namespace KaijuBeatCity.Listening
{
    public enum ListenMode
    {
        Stopped,
        EverythingExceptGame,
        Everything
    }

    /// <summary>
    /// Hears what the computer is playing. Each frame, <see cref="Samples"/> holds the mono
    /// sound that arrived since the last frame.
    ///
    /// Privacy: sound is only ever in memory, for under 3 seconds. Never save, log or send it.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class SystemAudioListener : MonoBehaviour, ISoundSource
    {
        public const int SampleRate = 48000;

        // Microsoft's documented minimum for hearing everything except one program.
        const int MinimumWindowsBuild = 20348;
        const int AttemptsBeforeFallback = 3;
        const float RetrySeconds = 1f;

        // When headphones come or go, Windows sometimes goes on handing out silence while the music
        // plays. After a moment of quiet, the volume meters of the other programs tell the difference.
        const float QuietLevel = 0.00003f;
        const float QuietSeconds = 0.6f, CheckGapSeconds = 0.4f, RestartGapSeconds = 2.5f;
        const int MostRestarts = 3;
        const float MostLostSeconds = 8f;
        // The music itself often pauses for a moment while Windows moves it to other headphones.
        const float DeviceChangeSeconds = 4f;

        // Keep in step with KL_MODE_* in native/kaiju_listen.c.
        const int NativeExcludeSelf = 0;
        const int NativeEverything = 1;

        const string Dll = "kaiju_listen";
        [DllImport(Dll)] static extern int kl_start(int mode);
        [DllImport(Dll)] static extern void kl_stop();
        [DllImport(Dll)] static extern int kl_read([Out] float[] samples, int maxFrames);
        [DllImport(Dll)] static extern int kl_is_running();
        [DllImport(Dll)] static extern int kl_windows_build();
        [DllImport(Dll)] static extern int kl_others_playing();

        /// <summary>Only the first <see cref="SampleCount"/> entries are valid. The rest is always empty.</summary>
        public float[] Samples { get; } = new float[131072];
        public int SampleCount { get; private set; }
        public ListenMode Mode { get; private set; }
        public int WindowsBuild { get; private set; }
        public bool Lost => deaf || changing > 0f && quiet > 0f;

        /// <summary>Why listening is off or limited, in words for the player. Null when all is well.</summary>
        public string Problem { get; private set; }

        // Starting takes Windows most of a second, so it happens beside the game and not in it.
        Task<int> starting;
        Task<int> asking;
        int startingMode, failedAttempts, restarts;
        float nextAttemptTime, nextCheckTime, quiet, deafFor, changing;
        bool deaf;

        void OnEnable()
        {
            failedAttempts = restarts = 0;
            quiet = deafFor = changing = 0f;
            deaf = false;
            AudioSettings.OnAudioConfigurationChanged += OnDeviceChanged;
            try
            {
                WindowsBuild = kl_windows_build();
            }
            catch (DllNotFoundException)
            {
                Problem = "The listening part of the game (kaiju_listen.dll) is missing.";
                enabled = false;
                return;
            }
            Begin(NativeExcludeSelf);
        }

        void OnDisable()
        {
            AudioSettings.OnAudioConfigurationChanged -= OnDeviceChanged;
            Empty();
            if (WindowsBuild != 0)
            {
                starting?.Wait();
                asking?.Wait();
                kl_stop();
            }
            starting = asking = null;
            Mode = ListenMode.Stopped;
            deaf = false;
        }

        void OnDeviceChanged(bool deviceWasChanged)
        {
            if (deviceWasChanged)
            {
                changing = DeviceChangeSeconds;
            }
        }

        void Update()
        {
            Empty();
            changing = Mathf.Max(0f, changing - Time.unscaledDeltaTime);
            deafFor = deaf ? deafFor + Time.unscaledDeltaTime : 0f;
            deaf = deaf && deafFor < MostLostSeconds;
            if (starting != null)
            {
                if (!starting.IsCompleted)
                {
                    return;
                }
                FinishStart();
            }
            if (kl_is_running() == 0)
            {
                // Windows ended the capture, for example because a device was removed.
                deaf = deaf || Mode != ListenMode.Stopped;
                Mode = ListenMode.Stopped;
                if (Time.unscaledTime >= nextAttemptTime)
                {
                    Begin(NativeExcludeSelf);
                }
                return;
            }
            SampleCount = kl_read(Samples, Samples.Length);
            NoticeDeafness();
        }

        /// <summary>Wipes the sound of the frame before, so nothing old stays behind after a long frame.</summary>
        void Empty()
        {
            Array.Clear(Samples, 0, SampleCount);
            SampleCount = 0;
        }

        void Begin(int mode)
        {
            nextAttemptTime = Time.unscaledTime + RetrySeconds;
            startingMode = mode;
            starting = Task.Run(() => kl_start(mode));
        }

        void FinishStart()
        {
            int error = starting.Result;
            starting = null;
            nextAttemptTime = Time.unscaledTime + RetrySeconds;
            bool oldWindows = WindowsBuild < MinimumWindowsBuild;
            if (error == 0)
            {
                failedAttempts = 0;
                bool limited = startingMode == NativeEverything;
                Mode = limited ? ListenMode.Everything : ListenMode.EverythingExceptGame;
                Problem = !limited ? null : oldWindows
                    ? "This version of Windows can't leave the game out of what it hears, so game effects are turned down."
                    : "Windows wouldn't leave the game out of what it hears, so game effects are turned down.";
                return;
            }
            Mode = ListenMode.Stopped;
            failedAttempts++;
            if (startingMode == NativeExcludeSelf && (oldWindows || failedAttempts >= AttemptsBeforeFallback))
            {
                Begin(NativeEverything);
                return;
            }
            Problem = $"Windows wouldn't let the game listen (code 0x{error:X8}). Trying again...";
        }

        void NoticeDeafness()
        {
            if (Loud())
            {
                quiet = 0f;
                restarts = 0;
                deaf = false;
                return;
            }
            quiet += Time.unscaledDeltaTime;
            if (asking != null)
            {
                if (!asking.IsCompleted)
                {
                    return;
                }
                bool othersPlay = asking.Result > 0;
                asking = null;
                nextCheckTime = Time.unscaledTime + CheckGapSeconds;
                // A program can also be playing with its own volume at zero, so this gives up after a few tries.
                deaf = othersPlay && restarts < MostRestarts;
                if (deaf)
                {
                    restarts++;
                    nextCheckTime = Time.unscaledTime + RestartGapSeconds;
                    Begin(Mode == ListenMode.Everything ? NativeEverything : NativeExcludeSelf);
                }
            }
            else if (quiet >= QuietSeconds && Time.unscaledTime >= nextCheckTime)
            {
                asking = Task.Run(() => kl_others_playing());
            }
        }

        bool Loud()
        {
            for (int i = 0; i < SampleCount; i++)
            {
                if (Samples[i] > QuietLevel || Samples[i] < -QuietLevel)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
