using UnityEngine;
using UnityEngine.Rendering;

namespace KaijuBeatCity.Game
{
    public enum BuildingKind
    {
        House,
        MidRise,
        Tower,
        Billboard,

        /// <summary>A park, a car park, a market or a ball court. Nothing to smash.</summary>
        Lot
    }

    /// <summary>One block of the city. It grows out of the ground, loses its lights as it is hurt, and can sink away.</summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class Building : MonoBehaviour
    {
        const float FlashSeconds = 0.1f;
        const float RiseSeconds = 0.8f;
        const float SinkSeconds = 0.45f;
        const float ShakeSeconds = 0.35f;
        static readonly float[] LevelDistances = { 42f, 100f };

        MeshFilter filter;
        MeshRenderer shown;
        CityArt.Model model;
        float fullHealth, flash, shake, rise, delay, turn;
        Vector2 lean;
        int level;
        uint told;
        bool leaving;

        public BuildingKind Kind { get; private set; }
        public CityArt.Block Block { get; private set; }
        public Vector3 Home { get; private set; }
        public float Size { get; private set; }
        public float HalfWidth { get; private set; }
        public float HalfDepth { get; private set; }
        public float Height { get; private set; }
        public float Health { get; private set; }
        public float Value { get; private set; }
        public bool Standing => Health > 0f && !leaving && delay <= 0f;

        /// <summary>True once it has sunk away completely.</summary>
        public bool Gone => leaving && rise <= 0f;

        float Broken => fullHealth > 0f ? 1f - Health / fullHealth : 0f;

        void Awake()
        {
            filter = GetComponent<MeshFilter>();
            shown = GetComponent<MeshRenderer>();
        }

        /// <param name="wait">Seconds before it starts to grow.</param>
        /// <param name="grown">It is already there, for the start of a round.</param>
        public void Raise(BuildingKind kind, CityArt.Model newModel, Vector3 position, float health, float value, float wait, bool grown, float size)
        {
            Kind = kind;
            model = newModel;
            Block = newModel as CityArt.Block;
            Home = position;
            Size = size;
            HalfWidth = Block != null ? Block.HalfWidth * size : 0f;
            HalfDepth = Block != null ? Block.HalfDepth * size : 0f;
            Height = Block != null ? Block.Height * size : 2f;
            fullHealth = Health = health;
            Value = value;
            flash = shake = 0f;
            lean = Vector2.zero;
            leaving = false;
            delay = wait;
            rise = grown ? 1f : 0f;
            turn = Random.value < 0.5f ? 0f : 180f;
            level = -1;
            told = uint.MaxValue;
            transform.localScale = Vector3.one * size;
            gameObject.SetActive(true);
            Pose();
        }

        /// <summary>Sinks into the ground, and is Gone after that.</summary>
        public void Leave(float wait = 0f)
        {
            leaving = true;
            delay = wait;
        }

        /// <param name="smashed">By a smash or the laser, and not by a footstep.</param>
        public void Hurt(float damage, bool smashed, Vector3 from)
        {
            Health = Mathf.Max(0f, Health - damage);
            if (!smashed)
            {
                return;
            }
            if (FlashLimit.Allow())
            {
                flash = FlashSeconds;
            }
            shake = ShakeSeconds;
            Vector3 away = (Home - from).normalized;
            lean += new Vector2(away.z, -away.x) * (2.5f * damage / Mathf.Max(fullHealth, 1f));
        }

        public void Tick(Vector3 viewer, float deltaTime)
        {
            SetLevel(viewer);
            bool moving = shake > 0f;
            flash = Mathf.Max(0f, flash - deltaTime);
            shake = Mathf.Max(0f, shake - deltaTime);
            if (delay > 0f)
            {
                delay -= deltaTime;
            }
            else if (leaving ? rise > 0f : rise < 1f)
            {
                rise = Mathf.Clamp01(rise + (leaving ? -deltaTime / SinkSeconds : deltaTime / RiseSeconds));
                moving = true;
            }
            if (moving)
            {
                Pose();
            }
            uint tell = Look.Pack(flash / FlashSeconds * FlashLimit.Strength, Broken * 0.9f);
            if (tell != told)
            {
                told = tell;
                shown.SetShaderUserValue(tell);
            }
        }

        void Pose()
        {
            // Overshoots a little at the end, so it pops out of the ground.
            float t = rise - 1f;
            float up = leaving ? rise * rise : 1f + t * t * (2.2f * t + 1.2f);
            float jolt = Mathf.Sin(shake * 95f) * 0.35f * shake / ShakeSeconds;
            Vector3 position = Home;
            position.x += jolt;
            position.y -= (1f - up) * (Height + 0.6f) + Broken * Height * 0.05f;
            transform.SetPositionAndRotation(position, Quaternion.Euler(lean.x, 0f, lean.y) * Quaternion.Euler(0f, turn, 0f));
            shown.enabled = rise > 0f;
        }

        void SetLevel(Vector3 viewer)
        {
            float away = Mathf.Abs(Home.z - viewer.z) + Mathf.Abs(Home.x - viewer.x) * 0.5f;
            int wanted = away < LevelDistances[0] ? 0 : away < LevelDistances[1] ? 1 : 2;
            wanted = Mathf.Min(wanted, model.Levels.Length - 1);
            if (wanted == level)
            {
                return;
            }
            level = wanted;
            model.Levels[level].Show(filter, shown);
            shown.shadowCastingMode = level < 2 ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }
    }
}
