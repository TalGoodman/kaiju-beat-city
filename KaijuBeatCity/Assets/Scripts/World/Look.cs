using KaijuBeatCity.Listening;
using UnityEngine;

namespace KaijuBeatCity.Game
{
    /// <summary>Tells every material what the music is doing: beat, bass, high sounds, shockwaves and rage.</summary>
    [DefaultExecutionOrder(50)]
    public sealed class Look : MonoBehaviour
    {
        // Same numbers as World.hlsl.
        const uint StillBit = 1u << 24;
        const uint HeroBit = 1u << 25;
        const int Waves = 6;
        const float WaveSpeed = 42f;

        static readonly int WavesId = Shader.PropertyToID("_KaijuWaves");
        static readonly int MusicId = Shader.PropertyToID("_KaijuMusic");
        static readonly int HazeId = Shader.PropertyToID("_KaijuHaze");
        static readonly int RageId = Shader.PropertyToID("_KaijuRage");
        static readonly int ClockId = Shader.PropertyToID("_KaijuClock");

        [SerializeField] MusicFeed music;
        [SerializeField] Color haze = new Color32(0x1D, 0x36, 0x54, 255);
        [SerializeField] float hazeDistance = 330f;
        [SerializeField] Color rageColor = new Color32(0xFF, 0x4A, 0x2E, 255);

        readonly Vector4[] shown = new Vector4[Waves];
        readonly float[] reach = new float[Waves];
        readonly float[] height = new float[Waves];
        int next;
        // With "Reduce flashing" the lights in the windows stand still at this level.
        const float CalmBass = 0.35f;

        float bass, high, clock, sincePulse = 9f;

        /// <summary>From 0 to 1.</summary>
        public float Rage { get; set; }

        /// <summary>1 on a beat, then fading.</summary>
        public float BeatPulse { get; private set; }

        /// <summary>Packs what one object has to tell the shader.</summary>
        /// <param name="broken">How many of its lights are out, from 0 to 1.</param>
        /// <param name="still">It does not hop when a shockwave passes.</param>
        /// <param name="hero">It is Womp, and carries its own light.</param>
        public static uint Pack(float flash, float broken, bool still = false, bool hero = false)
        {
            return (uint)(Mathf.Clamp01(flash) * 255f) | (uint)(Mathf.Clamp01(broken) * 255f) << 8
                | (still ? StillBit : 0u) | (hero ? HeroBit : 0u);
        }

        /// <summary>A ring that makes the city hop as it passes.</summary>
        public void SendWave(Vector3 center, float distance, float hop)
        {
            shown[next] = new Vector4(center.x, center.z, 0f, hop);
            reach[next] = distance;
            height[next] = hop;
            next = (next + 1) % Waves;
        }

        void LateUpdate()
        {
            float deltaTime = Time.deltaTime;
            for (int i = 0; i < Waves; i++)
            {
                if (height[i] <= 0f)
                {
                    continue;
                }
                shown[i].z += WaveSpeed * deltaTime;
                float left = 1f - shown[i].z / Mathf.Max(reach[i], 1f);
                shown[i].w = Mathf.Max(0f, height[i] * left);
                if (left <= 0f)
                {
                    height[i] = 0f;
                }
            }

            sincePulse += deltaTime;
            if (music.Beat.BeatNow && FlashLimit.Allow())
            {
                sincePulse = 0f;
            }
            BeatPulse = Mathf.Exp(-sincePulse / (float)music.Beat.Interval * 5f) * FlashLimit.Strength;
            bass = Mathf.Lerp(bass, music.Frame.Bass, 1f - Mathf.Exp(-18f * deltaTime));
            high = Mathf.Lerp(high, music.Frame.High, 1f - Mathf.Exp(-18f * deltaTime));
            clock = Mathf.Repeat(clock + deltaTime, 600f);

            Color linearHaze = haze.linear, linearRage = rageColor.linear;
            Shader.SetGlobalVectorArray(WavesId, shown);
            Shader.SetGlobalVector(MusicId, GameSettings.ReduceFlashing ? new Vector4(BeatPulse, CalmBass, 0f, 0f) : new Vector4(BeatPulse, bass, high, 1f));
            Shader.SetGlobalVector(HazeId, new Vector4(linearHaze.r, linearHaze.g, linearHaze.b, hazeDistance));
            Shader.SetGlobalVector(RageId, new Vector4(linearRage.r, linearRage.g, linearRage.b, Rage));
            Shader.SetGlobalFloat(ClockId, clock);
        }
    }
}
