using UnityEngine;

namespace KaijuBeatCity.Game
{
    /// <summary>A beam from Womp's mouth that climbs up one tall building until it falls.</summary>
    public sealed class LaserBreath : MonoBehaviour
    {
        const float ChargeSeconds = 0.12f;
        const float BeamSeconds = 0.7f;
        const float FadeSeconds = 0.16f;
        const float TotalDamage = 300f;
        const float HurtGapSeconds = 0.07f;

        [SerializeField] Kaiju kaiju;
        [SerializeField] City city;
        [SerializeField] Debris debris;
        [SerializeField] LineRenderer beam;
        [SerializeField] Light glow;
        [SerializeField] float width = 2.2f;
        [SerializeField] float lightPower = 550f;

        Building target;
        Vector3 bottom, end;
        float height, age, sinceHurt;

        public bool Firing { get; private set; }

        void Awake()
        {
            Stop();
        }

        public void Fire(Building building)
        {
            target = building;
            bottom = building.Home;
            height = building.Height;
            age = sinceHurt = 0f;
            end = bottom + Vector3.up * height * 0.25f;
            Firing = true;
            kaiju.LookAt(end, ChargeSeconds + BeamSeconds);
        }

        public void Stop()
        {
            Firing = false;
            target = null;
            beam.enabled = false;
            glow.enabled = false;
        }

        /// <returns>What the beam brought down this frame.</returns>
        public Wreckage Tick(float deltaTime)
        {
            var wreckage = new Wreckage();
            if (!Firing)
            {
                return wreckage;
            }
            age += deltaTime;
            float shot = age - ChargeSeconds;
            if (shot < 0f)
            {
                return wreckage;
            }
            if (shot > BeamSeconds + FadeSeconds)
            {
                Stop();
                return wreckage;
            }

            float climb = Mathf.Clamp01(shot / BeamSeconds);
            Vector3 toMouth = (kaiju.Mouth - bottom).normalized;
            end = bottom + Vector3.up * height * Mathf.Lerp(0.25f, 0.85f, climb) + new Vector3(toMouth.x, 0f, toMouth.z) * 3f;
            float left = 1f - Mathf.Clamp01((shot - BeamSeconds) / FadeSeconds);
            float shiver = GameSettings.ReduceFlashing ? 1f : 1f + 0.12f * Mathf.Sin(age * 90f);
            beam.enabled = true;
            beam.SetPosition(0, kaiju.Mouth);
            beam.SetPosition(1, end);
            beam.widthMultiplier = width * kaiju.Size * left * shiver * Mathf.Clamp01(shot / 0.05f);
            glow.enabled = true;
            glow.transform.position = end + new Vector3(toMouth.x, 0.3f, toMouth.z) * 2f;
            glow.intensity = lightPower * left * shiver * FlashLimit.Strength;

            if (shot > BeamSeconds)
            {
                return wreckage;
            }
            kaiju.LookAt(end, 0.1f);
            sinceHurt += deltaTime;
            if (sinceHurt >= HurtGapSeconds)
            {
                debris.Spark(end, 3, 12f);
                debris.Puff(end, 3f, Vector3.up * 3f);
                if (target != null && target.Standing)
                {
                    wreckage = city.Damage(target, TotalDamage * sinceHurt / BeamSeconds, kaiju.Position);
                }
                sinceHurt = 0f;
            }
            return wreckage;
        }
    }
}
