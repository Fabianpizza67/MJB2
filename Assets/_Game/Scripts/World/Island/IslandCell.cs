using System.Collections.Generic;
using UnityEngine;

namespace CityGame.World.Island
{
    /// <summary>A square of the map with everything of the island that starts in it. Its colliders are always there; what you see comes and goes.</summary>
    public sealed class IslandCell
    {
        public readonly int x;
        public readonly int z;
        public readonly List<IslandBuilding> buildings = new List<IslandBuilding>();
        public readonly List<StreetSign> signs = new List<StreetSign>();
        public readonly List<NumberPlate> plates = new List<NumberPlate>();

        /// <summary>x, z, third number (size or yaw), kind.</summary>
        public readonly List<Vector4> things = new List<Vector4>();

        public const int Tree = 0;
        public const int Lamp = 1;
        public const int Bin = 2;
        public const int Rack = 3;
        public const int Bay = 4;

        public IslandCell(int x, int z)
        {
            this.x = x;
            this.z = z;
        }

        /// <summary>Flat distance from a point to the cell, with room for a building that sticks out.</summary>
        public float Distance(Vector3 point)
        {
            const float half = IslandCells.Size * 0.5f;
            float dx = Mathf.Max(0f, Mathf.Abs(point.x - x * IslandCells.Size) - half);
            float dz = Mathf.Max(0f, Mathf.Abs(point.z - z * IslandCells.Size) - half);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Works out the cell. Any thread. With <paramref name="onlySolids"/> just the boxes to bump into.</summary>
        public CityMesh Build(bool onlySolids)
        {
            CityMesh m = new CityMesh { OnlySolids = onlySolids };
            for (int i = 0; i < buildings.Count; i++)
            {
                HomeBuilder.Build(m, buildings[i]);
            }
            for (int i = 0; i < things.Count; i++)
            {
                Vector4 t = things[i];
                int seed = (int)(t.x * 7f + t.y * 13f) & 0x7fff;
                switch ((int)t.w)
                {
                    case Tree: StreetBuilder.Tree(m, t.x, t.y, t.z, seed); break;
                    case Lamp: StreetBuilder.Lamp(m, t.x, t.y, t.z); break;
                    case Bin: StreetBuilder.Bin(m, t.x, t.y); break;
                    case Rack: StreetBuilder.Rack(m, t.x, t.y, t.z, seed); break;
                    case Bay: StreetBuilder.Bay(m, t.x, t.y, t.z); break;
                }
            }
            for (int i = 0; i < signs.Count; i++)
            {
                StreetSign s = signs[i];
                StreetBuilder.Sign(m, s, IslandData.Current.DistrictAt(s.x, s.z));
            }
            for (int i = 0; i < plates.Count; i++)
            {
                NumberPlate p = plates[i];
                m.Place(new Vector3(p.x, p.y, p.z), p.yaw);
                HomeBuilder.NumberPlate(m, Vector3.zero, p.number);
            }
            return m;
        }
    }

    /// <summary>All cells of the map, made once from the data file.</summary>
    public static class IslandCells
    {
        public const float Size = 40f;

        private static List<IslandCell> all;

        public static IReadOnlyList<IslandCell> All
        {
            get
            {
                if (all == null)
                {
                    all = Make(IslandData.Current);
                }
                return all;
            }
        }

        private static List<IslandCell> Make(IslandData data)
        {
            List<IslandCell> cells = new List<IslandCell>();
            Dictionary<Vector2Int, IslandCell> index = new Dictionary<Vector2Int, IslandCell>();
            for (int i = 0; i < data.buildings.Length; i++)
            {
                At(cells, index, data.buildings[i].x, data.buildings[i].z).buildings.Add(data.buildings[i]);
            }
            for (int i = 0; i < data.signs.Length; i++)
            {
                At(cells, index, data.signs[i].x, data.signs[i].z).signs.Add(data.signs[i]);
            }
            for (int i = 0; i < data.plates.Length; i++)
            {
                At(cells, index, data.plates[i].x, data.plates[i].z).plates.Add(data.plates[i]);
            }
            Things(cells, index, data.trees, 3, IslandCell.Tree);
            Things(cells, index, data.lamps, 3, IslandCell.Lamp);
            Things(cells, index, data.bins, 2, IslandCell.Bin);
            Things(cells, index, data.racks, 3, IslandCell.Rack);
            Things(cells, index, data.bays, 3, IslandCell.Bay);
            return cells;
        }

        private static void Things(List<IslandCell> cells, Dictionary<Vector2Int, IslandCell> index, float[] numbers, int each, int kind)
        {
            for (int i = 0; i + each <= numbers.Length; i += each)
            {
                At(cells, index, numbers[i], numbers[i + 1]).things.Add(new Vector4(numbers[i], numbers[i + 1], each > 2 ? numbers[i + 2] : 0f, kind));
            }
        }

        private static IslandCell At(List<IslandCell> cells, Dictionary<Vector2Int, IslandCell> index, float x, float z)
        {
            Vector2Int key = new Vector2Int(Mathf.RoundToInt(x / Size), Mathf.RoundToInt(z / Size));
            if (!index.TryGetValue(key, out IslandCell cell))
            {
                cell = new IslandCell(key.x, key.y);
                index.Add(key, cell);
                cells.Add(cell);
            }
            return cell;
        }
    }
}
