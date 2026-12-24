using UnityEngine;

namespace KaijuBeatCity.Game
{
    /// <summary>
    /// Everything that flies: big pieces of buildings, small chunks, dust and sparks. The numbers are fixed
    /// and the oldest is reused first, so a big hit never slows the game down.
    /// </summary>
    public sealed class Debris : MonoBehaviour
    {
        const int Pieces = 84;
        const int Chunks = 130;
        const float Gravity = 34f;
        const float ChunkSeconds = 1.6f;
        const float PieceSeconds = 2.6f;
        const float SinkSeconds = 0.7f;
        const float VanishSeconds = 0.18f;
        const float SightRadius = 7.5f;

        [SerializeField] CityArt art;
        [SerializeField] MeshRenderer flyingPrefab;
        [SerializeField] ParticleSystem dust, sparks;

        readonly Flying[] pieces = new Flying[Pieces];
        readonly Flying[] chunks = new Flying[Chunks];
        int nextPiece, nextChunk;
        Vector3 eye, chest;

        struct Flying
        {
            public Transform Body;
            public MeshFilter Filter;
            public MeshRenderer Shown;
            public Vector3 Speed, Spin;
            public float Life, Size, Rest;
            public bool Vanishing;
        }

        /// <summary>Pieces that fly between these two points shrink away, so they never hide the kaiju.</summary>
        public void KeepClear(Vector3 camera, Vector3 kaiju)
        {
            eye = camera;
            chest = kaiju;
        }

        void Awake()
        {
            Fill(pieces);
            Fill(chunks);
        }

        void Fill(Flying[] pool)
        {
            for (int i = 0; i < pool.Length; i++)
            {
                MeshRenderer shown = Instantiate(flyingPrefab, transform);
                shown.gameObject.SetActive(false);
                pool[i] = new Flying { Body = shown.transform, Filter = shown.GetComponent<MeshFilter>(), Shown = shown };
            }
        }

        /// <summary>The building comes apart into its pieces, thrown away from the hit.</summary>
        public void Collapse(Building building, Vector3 from)
        {
            CityArt.Block block = building.Block;
            Transform whole = building.transform;
            Vector3 away = building.Home - from;
            away.y = 0f;
            away = away.sqrMagnitude > 0.1f ? away.normalized : Vector3.forward;
            for (int i = 0; i < block.Pieces.Length; i++)
            {
                ref Flying piece = ref pieces[nextPiece];
                nextPiece = (nextPiece + 1) % Pieces;
                Vector3 position = whole.TransformPoint(block.PieceCenters[i]);
                float high = position.y / Mathf.Max(building.Height, 1f);
                Vector3 outward = position - building.Home;
                outward.y = 0f;
                Vector3 half = block.Pieces[i].Mesh.bounds.extents;
                block.Pieces[i].Show(piece.Filter, piece.Shown);
                piece.Shown.SetShaderUserValue(Look.Pack(0f, 0.85f, true));
                piece.Body.SetPositionAndRotation(position, whole.rotation);
                piece.Body.localScale = Vector3.one * building.Size;
                piece.Speed = away * (4f + 9f * high) + outward * 1.6f + Vector3.up * Random.Range(3f, 9f + 5f * high);
                piece.Spin = Vector3.Cross(Vector3.up, away) * Random.Range(25f, 80f) + Random.insideUnitSphere * 35f;
                piece.Size = building.Size;
                piece.Rest = Mathf.Min(half.x, half.y) * building.Size * 0.6f;
                piece.Life = PieceSeconds + Random.value * 0.5f;
                piece.Vanishing = false;
                piece.Body.gameObject.SetActive(true);
            }

            int big = Mathf.Clamp(Mathf.RoundToInt(building.Height / 6f), 1, 5);
            Burst(building.Home, building.HalfWidth, 3 + big * 2);
            for (int i = 0; i < big * 5; i++)
            {
                Vector2 side = Random.insideUnitCircle * (building.HalfWidth + 2f);
                Puff(building.Home + new Vector3(side.x, Random.value * building.Height * 0.4f, side.y), Random.Range(4f, 8f), new Vector3(side.x, 2f, side.y));
            }
            Spark(building.Home + Vector3.up * building.Height * 0.4f, 6 + big * 4, 14f);
        }

        /// <summary>Throws small chunks.</summary>
        public void Burst(Vector3 position, float spread, int count)
        {
            for (int n = 0; n < count; n++)
            {
                ref Flying chunk = ref chunks[nextChunk];
                nextChunk = (nextChunk + 1) % Chunks;
                Vector2 side = Random.insideUnitCircle;
                art.Chunks[Random.Range(0, art.Chunks.Length)].Show(chunk.Filter, chunk.Shown);
                chunk.Shown.SetShaderUserValue(Look.Pack(0f, 1f, true));
                chunk.Body.SetPositionAndRotation(position + new Vector3(side.x * spread, Random.Range(1f, 4f), side.y * spread), Random.rotation);
                chunk.Speed = new Vector3(side.x * 14f, Random.Range(10f, 24f), side.y * 10f + 8f);
                chunk.Spin = Random.insideUnitSphere * 480f;
                chunk.Size = Random.Range(0.25f, 0.8f);
                chunk.Rest = chunk.Size * 0.7f;
                chunk.Life = ChunkSeconds;
                chunk.Body.localScale = Vector3.one * chunk.Size;
                chunk.Body.gameObject.SetActive(true);
            }
        }

        public void Puff(Vector3 position, float size, Vector3 speed)
        {
            dust.Emit(new ParticleSystem.EmitParams { position = position, startSize = size, velocity = speed, rotation = Random.value * 360f }, 1);
        }

        public void Spark(Vector3 position, int count, float speed)
        {
            count = Mathf.CeilToInt(count * FlashLimit.Strength);
            for (int i = 0; i < count; i++)
            {
                Vector3 way = Random.insideUnitSphere;
                way.y = Mathf.Abs(way.y) + 0.3f;
                sparks.Emit(new ParticleSystem.EmitParams { position = position + way, velocity = way * speed }, 1);
            }
        }

        public void Clear()
        {
            Hide(pieces);
            Hide(chunks);
            dust.Clear();
            sparks.Clear();
        }

        static void Hide(Flying[] pool)
        {
            for (int i = 0; i < pool.Length; i++)
            {
                pool[i].Life = 0f;
                pool[i].Body.gameObject.SetActive(false);
            }
        }

        void Update()
        {
            Move(pieces, true);
            Move(chunks, false);
        }

        bool Hides(Vector3 position)
        {
            Vector3 sight = chest - eye;
            float along = Vector3.Dot(position - eye, sight) / Mathf.Max(sight.sqrMagnitude, 1f);
            return along > -0.1f && along < 0.92f && (eye + sight * along - position).sqrMagnitude < SightRadius * SightRadius;
        }

        void Move(Flying[] pool, bool heavy)
        {
            float deltaTime = Time.deltaTime;
            for (int i = 0; i < pool.Length; i++)
            {
                ref Flying one = ref pool[i];
                if (one.Life <= 0f)
                {
                    continue;
                }
                one.Life -= deltaTime;
                if (one.Life <= 0f)
                {
                    one.Body.gameObject.SetActive(false);
                    continue;
                }
                one.Speed.y -= Gravity * deltaTime;
                Vector3 position = one.Body.position + one.Speed * deltaTime;
                // At the end it sinks into the street instead of vanishing.
                float ground = one.Rest - Mathf.Clamp01(1f - one.Life / SinkSeconds) * one.Rest * 3f;
                if (position.y < ground)
                {
                    position.y = ground;
                    if (heavy && one.Speed.y < -14f)
                    {
                        Puff(position, 5f, new Vector3(one.Speed.x * 0.3f, 2f, one.Speed.z * 0.3f));
                    }
                    one.Speed = new Vector3(one.Speed.x * 0.55f, one.Speed.y < -3f ? -one.Speed.y * 0.25f : 0f, one.Speed.z * 0.55f);
                    one.Spin *= 0.5f;
                }
                one.Body.position = position;
                one.Body.Rotate(one.Spin * deltaTime, Space.World);
                if (heavy && !one.Vanishing && Hides(position))
                {
                    one.Vanishing = true;
                    one.Life = Mathf.Min(one.Life, VanishSeconds);
                }
                if (one.Vanishing)
                {
                    one.Body.localScale = Vector3.one * (one.Size * Mathf.Clamp01(one.Life / VanishSeconds));
                }
                if (!heavy)
                {
                    one.Body.localScale = Vector3.one * (one.Size * Mathf.Clamp01(one.Life / 0.4f));
                }
            }
        }
    }
}
