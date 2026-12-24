using UnityEngine;

namespace KaijuBeatCity.Game
{
    /// <summary>Rings on the ground that show how far each step and smash reached. The city hops as they pass.</summary>
    public sealed class Shockwaves : MonoBehaviour
    {
        const int Points = 64;
        const float Height = 0.5f;
        const float Seconds = 0.4f;

        [SerializeField] LineRenderer ringPrefab;
        [SerializeField] Look look;

        readonly Ring[] rings = new Ring[10];
        int next;

        struct Ring
        {
            public LineRenderer Line;
            public Vector3 Center;
            public float Radius, Width, Age;
        }

        void Awake()
        {
            for (int i = 0; i < rings.Length; i++)
            {
                rings[i].Line = Instantiate(ringPrefab, transform);
                rings[i].Line.positionCount = Points;
                rings[i].Line.loop = true;
                rings[i].Line.enabled = false;
            }
        }

        /// <param name="hop">How high the city jumps, in units.</param>
        public void Send(Vector3 center, float radius, float width, Color color, float hop)
        {
            ref Ring ring = ref rings[next];
            next = (next + 1) % rings.Length;
            ring.Center = new Vector3(center.x, Height, center.z);
            ring.Radius = radius;
            ring.Width = width;
            ring.Age = 0f;
            ring.Line.startColor = ring.Line.endColor = Color.Lerp(Color.black, color, FlashLimit.Strength);
            ring.Line.widthMultiplier = 0f;
            ring.Line.enabled = true;
            look.SendWave(center, radius * 2.2f, hop);
        }

        void Update()
        {
            for (int i = 0; i < rings.Length; i++)
            {
                ref Ring ring = ref rings[i];
                if (!ring.Line.enabled)
                {
                    continue;
                }
                ring.Age += Time.deltaTime;
                float progress = ring.Age / Seconds;
                if (progress >= 1f)
                {
                    ring.Line.enabled = false;
                    continue;
                }
                float radius = ring.Radius * (1f - (1f - progress) * (1f - progress));
                for (int p = 0; p < Points; p++)
                {
                    float angle = p * Mathf.PI * 2f / Points;
                    ring.Line.SetPosition(p, ring.Center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius);
                }
                ring.Line.widthMultiplier = ring.Width * (1f - progress);
            }
        }
    }
}
