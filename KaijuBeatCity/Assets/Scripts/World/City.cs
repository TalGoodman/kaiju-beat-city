using System;
using System.Collections.Generic;
using KaijuBeatCity.Analysis;
using UnityEngine;
using Random = UnityEngine.Random;

namespace KaijuBeatCity.Game
{
    /// <summary>What one hit brought down.</summary>
    public struct Wreckage
    {
        public int Count;

        /// <summary>Counts for the rank.</summary>
        public float Value;

        /// <summary>Counts for the score. Billboards are worth double.</summary>
        public float Points;

        public void Add(float value, float bonus = 1f)
        {
            Count++;
            Value += value;
            Points += value * bonus;
        }

        public void Add(Wreckage other)
        {
            Count += other.Count;
            Value += other.Value;
            Points += other.Points;
        }
    }

    /// <summary>
    /// Rows of streets and blocks around the kaiju, chosen by how intense the music is. Rows close by
    /// are fixed. Rows on the horizon are rebuilt when the music changes.
    /// </summary>
    public sealed class City : MonoBehaviour
    {
        public const float ColumnWidth = 9f;
        public const float RowLength = 13f;

        const int SideColumns = 11;
        const int Columns = SideColumns * 2 + 1;
        // The kaiju can only reach the columns in the middle.
        const int PlayColumns = 4;
        // Close enough that a change in the music reaches the kaiju in about 10 seconds.
        const float FixedAhead = 120f;
        const float BuildAhead = 236f;
        const float KeepBehind = 40f;
        const float PassedBehind = 6f;
        const float ClearStart = 30f, ClearTitle = 45f;
        const int ClearSide = 2, ClearTitleSide = 3;
        const float SightMargin = 2f;
        const float SkylineAhead = 244f;
        const float BillboardSize = 0.8f, BillboardHealth = 60f, BillboardValue = 8f;
        const float LandmarkSize = 1.45f, LandmarkHealth = 100f, LandmarkValue = 60f;

        [SerializeField] CityArt art;
        [SerializeField] Building buildingPrefab;
        [SerializeField] MeshRenderer streetPrefab;
        [SerializeField] Transform skyline;
        [SerializeField] Debris debris;

        readonly List<Row> rows = new List<Row>();
        readonly Stack<Row> spareRows = new Stack<Row>();
        readonly Stack<Building> spare = new Stack<Building>();
        readonly List<Building> leaving = new List<Building>();
        MusicSection shownSection;
        bool breakOn, onTitle;
        int lastPick;
        int landmarkRow = int.MinValue, landmarkColumn;

        /// <summary>The tower that stands where a built-in song drops. Null when there is none.</summary>
        public Building Landmark { get; private set; }

        /// <summary>The tallest tower shakes but stands while this is on, so that it falls on the drop and not before.</summary>
        public bool LandmarkHolds { get; set; }

        sealed class Row
        {
            public int Index, Level;
            public MeshFilter Filter;
            public MeshRenderer Street;
            public CityArt.Model Model;
            public readonly Building[] Cells = new Building[Columns];

            public float Z => Index * RowLength;

            public Vector3 Spot(int column)
            {
                return new Vector3((column - SideColumns) * ColumnWidth, 0f, Z);
            }
        }

        /// <param name="forTitle">Leaves more room around the kaiju, because the camera circles it.</param>
        public void Clear(bool forTitle)
        {
            onTitle = forTitle;
            foreach (Row row in rows)
            {
                Remove(row);
            }
            rows.Clear();
            foreach (Building building in leaving)
            {
                Store(building);
            }
            leaving.Clear();
            breakOn = false;
            landmarkRow = int.MinValue;
        }

        /// <summary>Keeps the streets going ahead of the kaiju and clears those behind it.</summary>
        public void Extend(float kaijuZ, MusicSection section)
        {
            int first = Mathf.CeilToInt((kaijuZ - KeepBehind) / RowLength);
            int last = Mathf.FloorToInt((kaijuZ + BuildAhead) / RowLength);
            while (rows.Count > 0 && rows[0].Index < first)
            {
                Remove(rows[0]);
                rows.RemoveAt(0);
            }
            bool fresh = rows.Count == 0;
            if (section != shownSection && !fresh)
            {
                foreach (Row row in rows)
                {
                    if (row.Z > kaijuZ + FixedAhead)
                    {
                        Change(row, section, (row.Z - kaijuZ - FixedAhead) * 0.006f);
                    }
                }
            }
            shownSection = section;
            for (int index = fresh ? first : rows[rows.Count - 1].Index + 1; index <= last; index++)
            {
                rows.Add(Build(index, section, fresh));
            }
            skyline.position = new Vector3(0f, 0f, kaijuZ + SkylineAhead);
        }

        /// <param name="eye">Where the camera is.</param>
        /// <param name="chest">The part of the kaiju that has to stay in view.</param>
        public void Tick(Vector3 kaiju, Vector3 eye, Vector3 chest, float deltaTime)
        {
            foreach (Row row in rows)
            {
                SetStreetLevel(row, kaiju.z);
                float along = Mathf.InverseLerp(eye.z, chest.z, row.Z);
                Vector3 sight = Vector3.Lerp(eye, chest, along);
                bool passed = row.Z < kaiju.z - PassedBehind;
                foreach (Building building in row.Cells)
                {
                    if (building == null)
                    {
                        continue;
                    }
                    // Tall things behind the kaiju duck, and so does anything else in the way of the camera.
                    bool hides = !onTitle && along > 0f && along < 1f && building.Height > sight.y
                        && Mathf.Abs(building.Home.x - sight.x) < building.HalfWidth + SightMargin;
                    if ((passed && building.Height > 6f || hides) && building.Standing && building != Landmark)
                    {
                        building.Leave();
                    }
                    building.Tick(kaiju, deltaTime);
                }
            }
            for (int i = leaving.Count - 1; i >= 0; i--)
            {
                leaving[i].Tick(kaiju, deltaTime);
                if (leaving[i].Gone || leaving[i].Home.z < kaiju.z - KeepBehind)
                {
                    Store(leaving[i]);
                    leaving[i] = leaving[leaving.Count - 1];
                    leaving.RemoveAt(leaving.Count - 1);
                }
            }
        }

        /// <summary>Hurts every building the circle reaches.</summary>
        /// <param name="smashed">By a smash, and not by a footstep. Only that scores double for billboards.</param>
        public Wreckage Damage(Vector3 center, float radius, float damage, bool smashed)
        {
            var wreckage = new Wreckage();
            foreach (Row row in rows)
            {
                if (Mathf.Abs(row.Z - center.z) > radius + RowLength)
                {
                    continue;
                }
                for (int i = 0; i < Columns; i++)
                {
                    if (Reaches(row.Cells[i], center, radius))
                    {
                        wreckage.Add(Hurt(row, i, damage, smashed, center));
                    }
                }
            }
            return wreckage;
        }

        /// <summary>Hurts one building.</summary>
        public Wreckage Damage(Building building, float damage, Vector3 from)
        {
            foreach (Row row in rows)
            {
                int column = Array.IndexOf(row.Cells, building);
                if (column >= 0 && building.Standing)
                {
                    return Hurt(row, column, damage, true, from);
                }
            }
            return new Wreckage();
        }

        public bool Touches(Vector3 center, float radius)
        {
            foreach (Row row in rows)
            {
                if (Mathf.Abs(row.Z - center.z) > radius + RowLength)
                {
                    continue;
                }
                foreach (Building building in row.Cells)
                {
                    if (Reaches(building, center, radius))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>The closest tall building ahead that laser breath can reach. Null when there is none.</summary>
        public Building NearestTall(Vector3 from, float range, float side)
        {
            Building best = null;
            float bestAway = range;
            foreach (Row row in rows)
            {
                float ahead = row.Z - from.z;
                if (ahead < 9f || ahead > range)
                {
                    continue;
                }
                foreach (Building building in row.Cells)
                {
                    if (building == null || !building.Standing || building.Height < 9f || Mathf.Abs(building.Home.x - from.x) > side)
                    {
                        continue;
                    }
                    // Taller is better, so a tower wins over the shop in front of it.
                    float away = Vector3.Distance(building.Home, from) - building.Height * 0.4f;
                    if (away < bestAway)
                    {
                        bestAway = away;
                        best = building;
                    }
                }
            }
            return best;
        }

        /// <summary>Puts the tallest tower where the kaiju will be when a built-in song drops.</summary>
        /// <returns>Where it stands.</returns>
        public Vector3 PlaceLandmark(Vector3 spot)
        {
            landmarkColumn = SideColumns + Mathf.Clamp(Mathf.RoundToInt(spot.x / ColumnWidth), -PlayColumns, PlayColumns);
            landmarkRow = Mathf.RoundToInt(spot.z / RowLength);
            foreach (Row row in rows)
            {
                if (row.Index == landmarkRow)
                {
                    Replace(row, landmarkColumn, 0f);
                    row.Cells[landmarkColumn] = MakeLandmark(row, 0.4f);
                }
            }
            return new Vector3((landmarkColumn - SideColumns) * ColumnWidth, 0f, landmarkRow * RowLength);
        }

        /// <summary>Billboards grow out of the city ahead.</summary>
        public void StartBreak(float kaijuZ)
        {
            breakOn = true;
            foreach (Row row in rows)
            {
                if (row.Z > kaijuZ + 18f)
                {
                    AddBillboards(row, (row.Z - kaijuZ) * 0.008f);
                }
            }
        }

        /// <summary>Billboards that are left sink back into the ground.</summary>
        public void EndBreak()
        {
            breakOn = false;
            foreach (Row row in rows)
            {
                for (int i = 0; i < Columns; i++)
                {
                    if (row.Cells[i] != null && row.Cells[i].Kind == BuildingKind.Billboard)
                    {
                        Replace(row, i, Random.value * 0.5f);
                    }
                }
            }
        }

        static bool Reaches(Building building, Vector3 point, float radius)
        {
            if (building == null || !building.Standing)
            {
                return false;
            }
            float x = Mathf.Max(0f, Mathf.Abs(point.x - building.Home.x) - building.HalfWidth);
            float z = Mathf.Max(0f, Mathf.Abs(point.z - building.Home.z) - building.HalfDepth);
            return x * x + z * z <= radius * radius;
        }

        Wreckage Hurt(Row row, int column, float damage, bool smashed, Vector3 from)
        {
            if (LandmarkHolds && row.Cells[column] == Landmark)
            {
                damage = 0f;
            }
            var wreckage = new Wreckage();
            Building building = row.Cells[column];
            building.Hurt(damage, smashed, from);
            if (!building.Standing)
            {
                wreckage.Add(building.Value, building.Kind == BuildingKind.Billboard && smashed ? 2f : 1f);
                debris.Collapse(building, from);
                row.Cells[column] = null;
                Store(building);
            }
            return wreckage;
        }

        Row Build(int index, MusicSection section, bool atStart)
        {
            Row row = spareRows.Count > 0 ? spareRows.Pop() : NewRow();
            row.Index = index;
            row.Level = -1;
            row.Model = art.Streets[Mathf.Abs(index * 7) % art.Streets.Length];
            row.Street.transform.position = new Vector3(0f, 0f, row.Z);
            row.Street.gameObject.SetActive(true);
            for (int i = 0; i < Columns; i++)
            {
                row.Cells[i] = Pick(row, i, section, atStart ? 0f : Random.value * 0.5f, atStart);
            }
            if (breakOn)
            {
                AddBillboards(row, 0.3f);
            }
            return row;
        }

        Row NewRow()
        {
            MeshRenderer street = Instantiate(streetPrefab, transform);
            return new Row { Street = street, Filter = street.GetComponent<MeshFilter>() };
        }

        void Change(Row row, MusicSection section, float wait)
        {
            for (int i = 0; i < Columns; i++)
            {
                Building old = row.Cells[i];
                if (old != null && (old.Kind == BuildingKind.Billboard || old == Landmark))
                {
                    continue;
                }
                float own = wait + Random.value * 0.4f;
                Replace(row, i, own);
                row.Cells[i] = Pick(row, i, section, own + 0.5f, false);
            }
        }

        void Replace(Row row, int column, float wait)
        {
            Building old = row.Cells[column];
            if (old != null)
            {
                old.Leave(wait);
                leaving.Add(old);
                row.Cells[column] = null;
            }
        }

        void AddBillboards(Row row, float wait)
        {
            // Boards are as wide as a block, so they never stand side by side.
            for (int i = SideColumns - PlayColumns + Random.Range(0, 3); i <= SideColumns + PlayColumns; i += Random.Range(2, 5))
            {
                if (row.Index == landmarkRow && i == landmarkColumn)
                {
                    continue;
                }
                Replace(row, i, wait);
                CityArt.Block board = art.Billboards[NextPick(art.Billboards.Length)];
                row.Cells[i] = Take(BuildingKind.Billboard, board, row.Spot(i), BillboardHealth, BillboardValue, wait + 0.35f, false, BillboardSize);
            }
        }

        Building Pick(Row row, int column, MusicSection section, float wait, bool grown)
        {
            if (row.Index == landmarkRow && column == landmarkColumn)
            {
                return MakeLandmark(row, wait);
            }
            Vector3 spot = row.Spot(column);
            int side = Mathf.Abs(column - SideColumns);
            bool clear = onTitle ? Mathf.Abs(row.Z) < ClearTitle && side <= ClearTitleSide : Mathf.Abs(row.Z) < ClearStart && side <= ClearSide;
            float empty = side > PlayColumns ? 0.1f : section == MusicSection.Calm ? 0.42f : 0.36f;
            if (clear || Random.value < empty)
            {
                return Take(BuildingKind.Lot, art.Lots[NextPick(art.Lots.Length)], spot, 0f, 0f, wait, grown);
            }
            switch (Choose(section, Random.value))
            {
                case BuildingKind.House:
                    return Take(BuildingKind.House, NextPick(art.Houses), spot, 30f, 1f, wait, grown);
                case BuildingKind.MidRise:
                    return Take(BuildingKind.MidRise, NextPick(art.MidRises), spot, 90f, 4f, wait, grown);
                default:
                    return Take(BuildingKind.Tower, NextPick(art.Towers), spot, 190f, 12f, wait, grown);
            }
        }

        static BuildingKind Choose(MusicSection section, float roll)
        {
            switch (section)
            {
                case MusicSection.Calm: return roll < 0.9f ? BuildingKind.House : BuildingKind.MidRise;
                case MusicSection.Medium: return roll < 0.25f ? BuildingKind.House : roll < 0.88f ? BuildingKind.MidRise : BuildingKind.Tower;
                default: return roll < 0.3f ? BuildingKind.MidRise : BuildingKind.Tower;
            }
        }

        /// <summary>Random, but never the same model twice in a row.</summary>
        int NextPick(int count)
        {
            lastPick = (lastPick + Random.Range(1, Mathf.Max(2, count))) % count;
            return lastPick;
        }

        CityArt.Block NextPick(CityArt.Block[] blocks)
        {
            CityArt.Block picked = blocks[NextPick(blocks.Length)];
            for (int i = 0; i < 20 && Random.value > picked.Share; i++)
            {
                picked = blocks[NextPick(blocks.Length)];
            }
            return picked;
        }

        Building MakeLandmark(Row row, float wait)
        {
            CityArt.Block tallest = art.Towers[0];
            foreach (CityArt.Block tower in art.Towers)
            {
                tallest = tower.Height > tallest.Height ? tower : tallest;
            }
            Landmark = Take(BuildingKind.Tower, tallest, row.Spot(landmarkColumn), LandmarkHealth, LandmarkValue, wait, false, LandmarkSize);
            return Landmark;
        }

        Building Take(BuildingKind kind, CityArt.Model model, Vector3 spot, float health, float value, float wait, bool grown, float size = 1f)
        {
            Building building = spare.Count > 0 ? spare.Pop() : Instantiate(buildingPrefab, transform);
            building.Raise(kind, model, spot, health, value, wait, grown, size);
            return building;
        }

        static void SetStreetLevel(Row row, float kaijuZ)
        {
            float away = Mathf.Abs(row.Z - kaijuZ);
            int level = away < 30f ? 0 : away < 85f ? 1 : 2;
            if (level != row.Level)
            {
                row.Level = level;
                row.Model.Levels[level].Show(row.Filter, row.Street);
            }
        }

        void Remove(Row row)
        {
            for (int i = 0; i < Columns; i++)
            {
                if (row.Cells[i] != null)
                {
                    Store(row.Cells[i]);
                    row.Cells[i] = null;
                }
            }
            row.Street.gameObject.SetActive(false);
            spareRows.Push(row);
        }

        void Store(Building building)
        {
            if (building == Landmark)
            {
                Landmark = null;
            }
            building.gameObject.SetActive(false);
            spare.Push(building);
        }
    }
}
