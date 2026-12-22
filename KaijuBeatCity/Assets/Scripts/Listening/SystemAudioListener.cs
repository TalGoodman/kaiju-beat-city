using System;
using System.Runtime.InteropServices;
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

        // Keep in step with KL_MODE_* in native/kaiju_listen.c.
        const int NativeExcludeSelf = 0;
        const int NativeEverything = 1;

        const string Dll = "kaiju_listen";
        [DllImport(Dll)] static extern int kl_start(int mode);
        [DllImport(Dll)] static extern void kl_stop();
        [DllImport(Dll)] static extern int kl_read([Out] float[] samples, int maxFrames);
        [DllImport(Dll)] static extern int kl_is_running();
        [DllImport(Dll)] static extern int kl_windows_build();

        /// <summary>Only the first <see cref="SampleCount"/> entries are valid.</summary>
        public float[] Samples { get; } = new float[131072];
        public int SampleCount { get; private set; }
        public ListenMode Mode { get; private set; }
        public int WindowsBuild { get; private set; }

        /// <summary>Why listening is off or limited, in words for the player. Null when all is well.</summary>
        public string Problem { get; private set; }

        int failedAttempts;
        float nextAttemptTime;

        void OnEnable()
        {
            failedAttempts = 0;
            nextAttemptTime = 0f;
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
            TryStart();
        }

        void OnDisable()
        {
            SampleCount = 0;
            Array.Clear(Samples, 0, Samples.Length);
            if (WindowsBuild != 0)
            {
                kl_stop();
            }
            Mode = ListenMode.Stopped;
        }

        void Update()
        {
            if (kl_is_running() == 0)
            {
                // Windows ended the capture, for example because a device was removed.
                SampleCount = 0;
                Mode = ListenMode.Stopped;
                if (Time.unscaledTime >= nextAttemptTime)
                {
                    TryStart();
                }
                return;
            }
            SampleCount = kl_read(Samples, Samples.Length);
        }

        void TryStart()
        {
            nextAttemptTime = Time.unscaledTime + RetrySeconds;

            int error = kl_start(NativeExcludeSelf);
            if (error == 0)
            {
                failedAttempts = 0;
                Mode = ListenMode.EverythingExceptGame;
                Problem = null;
                return;
            }

            failedAttempts++;
            bool oldWindows = WindowsBuild < MinimumWindowsBuild;
            if (oldWindows || failedAttempts >= AttemptsBeforeFallback)
            {
                if (kl_start(NativeEverything) == 0)
                {
                    Mode = ListenMode.Everything;
                    Problem = oldWindows
                        ? "This version of Windows can't leave the game out of what it hears, so game effects are turned down."
                        : "Windows wouldn't leave the game out of what it hears, so game effects are turned down.";
                    return;
                }
            }

            Mode = ListenMode.Stopped;
            Problem = $"Windows wouldn't let the game listen (code 0x{error:X8}). Trying again...";
        }
    }
}
