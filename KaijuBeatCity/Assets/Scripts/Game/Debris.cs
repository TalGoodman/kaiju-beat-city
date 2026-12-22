using UnityEngine;

namespace KaijuBeatCity.Game
{
    /// <summary>A fixed set of chunks, reused oldest first, so big hits never slow the game down.</summary>
    public sealed class Debris : MonoBehaviour
    {
        const int Chunks = 160;
        const float Gravity = 45f;
        const float LifeSeconds = 1.3f;

        [SerializeField] Transform chunkPrefab;

        readonly Transform[] chunks = new Transform[Chunks];
        readonly Vector3[] speeds = new Vector3[Chunks];
        readonly Vector3[] spins = new Vector3[Chunks];
        readonly float[] sizes = new float[Chunks];
        readonly float[] lives = new float[Chunks];
        int next;

        void Awake()
        {
            for (int i = 0; i < Chunks; i++)
            {
                chunks[i] = Instantiate(chunkPrefab, transform);
                chunks[i].gameObject.SetActive(false);
            }
        }

        public void Burst(Vector3 position, float spread, int count)
        {
            for (int n = 0; n < count; n++)
            {
                int i = next;
                next = (next + 1) % Chunks;
                Vector2 side = Random.insideUnitCircle;
                chunks[i].position = position + new Vector3(side.x * spread, Random.Range(1f, 4f), side.y * spread);
                chunks[i].rotation = Random.rotation;
                speeds[i] = new Vector3(side.x * 14f, Random.Range(10f, 24f), side.y * 10f + 8f);
                spins[i] = Random.insideUnitSphere * 540f;
                sizes[i] = Random.Range(0.6f, 1.8f);
                lives[i] = LifeSeconds;
                chunks[i].gameObject.SetActive(true);
            }
        }

        void Update()
        {
            float deltaTime = Time.deltaTime;
            for (int i = 0; i < Chunks; i++)
            {
                if (lives[i] <= 0f)
                {
                    continue;
                }
                lives[i] -= deltaTime;
                if (lives[i] <= 0f)
                {
                    chunks[i].gameObject.SetActive(false);
                    continue;
                }
                speeds[i].y -= Gravity * deltaTime;
                Vector3 position = chunks[i].position + speeds[i] * deltaTime;
                if (position.y < 0.3f)
                {
                    position.y = 0.3f;
                    speeds[i] = new Vector3(speeds[i].x * 0.5f, -speeds[i].y * 0.3f, speeds[i].z * 0.5f);
                }
                chunks[i].position = position;
                chunks[i].Rotate(spins[i] * deltaTime);
                chunks[i].localScale = Vector3.one * (sizes[i] * Mathf.Clamp01(lives[i] / 0.4f));
            }
        }
    }
}
