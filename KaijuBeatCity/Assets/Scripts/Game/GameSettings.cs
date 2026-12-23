using UnityEngine;

namespace KaijuBeatCity.Game
{
    /// <summary>The player's choices and best scores, kept on this computer between games.</summary>
    public static class GameSettings
    {
        const string VolumeKey = "effectsVolume", FlashKey = "reduceFlashing", BestKey = "best.";

        /// <summary>Game sounds, from 0 to 1.</summary>
        public static float Volume
        {
            get => PlayerPrefs.GetFloat(VolumeKey, 0.8f);
            set => PlayerPrefs.SetFloat(VolumeKey, Mathf.Clamp01(value));
        }

        public static bool ReduceFlashing
        {
            get => PlayerPrefs.GetInt(FlashKey, 0) == 1;
            set => PlayerPrefs.SetInt(FlashKey, value ? 1 : 0);
        }

        public static bool Fullscreen
        {
            get => Screen.fullScreen;
            set
            {
                Resolution screen = Screen.currentResolution;
                if (value)
                {
                    Screen.SetResolution(screen.width, screen.height, FullScreenMode.FullScreenWindow);
                }
                else
                {
                    Screen.SetResolution(screen.width * 3 / 4, screen.height * 3 / 4, FullScreenMode.Windowed);
                }
            }
        }

        public static int Best(string mode)
        {
            return PlayerPrefs.GetInt(BestKey + mode, 0);
        }

        /// <returns>True when this is a new best score.</returns>
        public static bool Record(string mode, int score)
        {
            if (score <= Best(mode))
            {
                return false;
            }
            PlayerPrefs.SetInt(BestKey + mode, score);
            PlayerPrefs.Save();
            return true;
        }
    }
}
