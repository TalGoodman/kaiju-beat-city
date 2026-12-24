using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace KaijuBeatCity.Game
{
    /// <summary>
    /// Keeps the game to 3 bright flashes in any second. Everything that lights up a large part of the
    /// screen for a moment asks here first: the beat in the windows, a smash, and a hit from the army.
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class FlashLimit
    {
        const float GapSeconds = 0.35f;
        // Things this close together are seen as one flash.
        const float SameFlashSeconds = 0.12f;
        const float ReducedStrength = 0.3f;

        static float last = float.NegativeInfinity;

        /// <summary>How bright flashes may be. Lower with "Reduce flashing".</summary>
        public static float Strength => GameSettings.ReduceFlashing ? ReducedStrength : 1f;

        /// <summary>True when a flash may start now. If not, the caller goes without it.</summary>
        public static bool Allow()
        {
            float since = Time.time - last;
            if (since >= 0f && since < SameFlashSeconds)
            {
                return true;
            }
            if (since >= 0f && since < GapSeconds)
            {
                return false;
            }
            last = Time.time;
            return true;
        }
    }
}
