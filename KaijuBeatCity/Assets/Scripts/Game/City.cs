using System.Collections.Generic;
using KaijuBeatCity.Analysis;
using UnityEngine;

namespace KaijuBeatCity.Game
{
    /// <summary>What one hit brought down.</summary>
    public struct Wreckage
    {
        public int Count;
        public float Value;

        public void Add(float value)
        {
            Count++;
            Value += value;
        }

        public void Add(Wreckage other)
        {
            Count += other.Count;
            Value += other.Value;
        }
    }

    /// <summary>Builds rows of buildings ahead of the kaiju, chosen by how intense the music is.</summary>
    public sealed class City : MonoBehaviour
    {
        const int Columns = 9;
        const float ColumnWidth = 9f;
        const float RowLength = 13f;
        // Close enough that a change in the music reaches the kaiju in about 10 seconds.
        const float BuildAhead = 120f;
        const float KeepBehind = 26f;
        const float PassedBehind = 5f;
        const float ClearStart = 30f;

        [SerializeField] Building buildingPrefab;
        [SerializeField] Debris debris;
        [SerializeField] Transform ground;

        readonly List<Building> active = new List<Building>();
        readonly Stack<Building> spare = new Stack<Building>();
        float nextRow;

        public void Clear(float kaijuZ)
        {
            foreach (Building building in active)
            {
                Store(building);
            }
            active.Clear();
            nextRow = kaijuZ + ClearStart;
        }

        public void Extend(float kaijuZ, MusicSection section)
        {
            while (nextRow < kaijuZ + BuildAhead)
            {
                BuildRow(nextRow, section);
                nextRow += RowLength;
            }
            ground.position = new Vector3(0f, 0f, Mathf.Floor(kaijuZ / RowLength) * RowLength);
        }

        public void Tick(float kaijuZ, float deltaTime)
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                Building building = active[i];
                float z = building.transform.position.z;
                building.Tick(z < kaijuZ - PassedBehind, deltaTime);
                if (building.Gone || z < kaijuZ - KeepBehind)
                {
                    Store(building);
                    active[i] = active[active.Count - 1];
                    active.RemoveAt(active.Count - 1);
                }
            }
        }

        /// <summary>Hurts every building the circle reaches.</summary>
        public Wreckage Damage(Vector3 center, float radius, float damage, bool showFlash)
        {
            var wreckage = new Wreckage();
            foreach (Building building in active)
            {
                if (!building.Standing || DistanceToEdge(building, center) > radius)
                {
                    continue;
                }
                building.Hurt(damage, showFlash);
                if (!building.Standing)
                {
                    wreckage.Add(building.Value);
                    debris.Burst(building.transform.position, building.HalfWidth, 4 + 5 * (int)building.Kind);
                }
            }
            return wreckage;
        }

        public bool Touches(Vector3 center, float radius)
        {
            foreach (Building building in active)
            {
                if (building.Standing && DistanceToEdge(building, center) <= radius)
                {
                    return true;
                }
            }
            return false;
        }

        static float DistanceToEdge(Building building, Vector3 point)
        {
            Vector3 middle = building.transform.position;
            float x = Mathf.Max(0f, Mathf.Abs(point.x - middle.x) - building.HalfWidth);
            float z = Mathf.Max(0f, Mathf.Abs(point.z - middle.z) - building.HalfWidth);
            return Mathf.Sqrt(x * x + z * z);
        }

        void BuildRow(float z, MusicSection section)
        {
            for (int column = 0; column < Columns; column++)
            {
                float roll = Random.value;
                float empty = section == MusicSection.Calm ? 0.5f : 0.4f;
                if (roll < empty)
                {
                    continue;
                }
                float x = (column - Columns / 2) * ColumnWidth;
                Raise(Pick(section, Random.value), new Vector3(x, 0f, z));
            }
        }

        static BuildingKind Pick(MusicSection section, float roll)
        {
            switch (section)
            {
                case MusicSection.Calm: return roll < 0.9f ? BuildingKind.House : BuildingKind.MidRise;
                case MusicSection.Medium: return roll < 0.25f ? BuildingKind.House : roll < 0.88f ? BuildingKind.MidRise : BuildingKind.Tower;
                default: return roll < 0.3f ? BuildingKind.MidRise : BuildingKind.Tower;
            }
        }

        void Raise(BuildingKind kind, Vector3 position)
        {
            Building building = spare.Count > 0 ? spare.Pop() : Instantiate(buildingPrefab, transform);
            switch (kind)
            {
                case BuildingKind.House:
                    building.Raise(kind, position, Random.Range(5f, 6.5f), Random.Range(3f, 5f), 30f, 1f);
                    break;
                case BuildingKind.MidRise:
                    building.Raise(kind, position, Random.Range(6f, 7.2f), Random.Range(9f, 15f), 90f, 4f);
                    break;
                default:
                    building.Raise(kind, position, Random.Range(6.5f, 7.5f), Random.Range(22f, 36f), 190f, 12f);
                    break;
            }
            active.Add(building);
        }

        void Store(Building building)
        {
            building.gameObject.SetActive(false);
            spare.Push(building);
        }
    }
}
