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

        /// <summary>Marked parking places: six numbers each, see <see cref="MainlandData.spots"/>.</summary>
        public readonly List<float> spots = new List<float>();

        /// <summary>Fields, sand and concrete: five numbers each, see <see cref="MainlandData.covers"/>.</summary>
        public readonly List<float> covers = new List<float>();
        /// <summary>Containers, crates and the crane on the cargo quay, see <see cref="HarbourKit.Things"/>.</summary>
        public readonly List<Vector4> harbour = new List<Vector4>();
        public readonly List<TextBoard> boards = new List<TextBoard>();
        public readonly List<FillingStation> stations = new List<FillingStation>();

        /// <summary>White dashes in the middle of the road: x, z, 1 when the road runs along z.</summary>
        public readonly List<Vector3> dashes = new List<Vector3>();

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
                    case Tree: StreetBuilder.Tree(m, t.x, t.y, t.z); break;
                    case Lamp: StreetBuilder.Lamp(m, t.x, t.y, t.z); break;
                    case Bin: StreetBuilder.Bin(m, t.x, t.y); break;
                    case Rack: StreetBuilder.Rack(m, t.x, t.y, t.z, seed); break;
                    case Bay: StreetBuilder.Bay(m, t.x, t.y, t.z); break;
                }
            }
            for (int i = 0; i + 6 <= spots.Count; i += 6)
            {
                GroundBuilder.Spot(m, spots[i], spots[i + 1], spots[i + 2], (int)spots[i + 3], spots[i + 4], spots[i + 5]);
            }
            for (int i = 0; i + 5 <= covers.Count; i += 5)
            {
                // The fields that companies rent change all the time: PolderScenery draws them.
                if (!Farms.PolderPlan.Covers(covers[i + 1], covers[i + 2], covers[i + 3], covers[i + 4]))
                {
                    GroundBuilder.Cover(m, (GroundKind)(int)covers[i], covers[i + 1], covers[i + 2], covers[i + 3], covers[i + 4]);
                }
            }
            for (int i = 0; i < dashes.Count; i++)
            {
                GroundBuilder.Dash(m, dashes[i].x, dashes[i].y, dashes[i].z > 0.5f);
            }
            for (int i = 0; i < harbour.Count; i++)
            {
                HarbourKit.Build(m, harbour[i]);
            }
            for (int i = 0; i < stations.Count; i++)
            {
                StationKit.Build(m, stations[i]);
            }
            for (int i = 0; i < boards.Count; i++)
            {
                GroundBuilder.Board(m, boards[i]);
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
            m.CutHoles();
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
            Ground(cells, index, MainlandData.Current);
            for (int i = 0; i < data.stations.Length; i++)
            {
                At(cells, index, data.stations[i].x, data.stations[i].z).stations.Add(data.stations[i]);
            }
            for (int i = 0; i < HarbourKit.Things.Length; i++)
            {
                At(cells, index, HarbourKit.Things[i].x, HarbourKit.Things[i].y).harbour.Add(HarbourKit.Things[i]);
            }
            return cells;
        }

        private static void Ground(List<IslandCell> cells, Dictionary<Vector2Int, IslandCell> index, MainlandData ground)
        {
            for (int i = 0; i + 6 <= ground.spots.Length; i += 6)
            {
                List<float> spots = At(cells, index, ground.spots[i], ground.spots[i + 1]).spots;
                for (int k = 0; k < 6; k++)
                {
                    spots.Add(ground.spots[i + k]);
                }
            }
            for (int i = 0; i + 5 <= ground.covers.Length; i += 5)
            {
                List<float> covers = At(cells, index, (ground.covers[i + 1] + ground.covers[i + 2]) * 0.5f, (ground.covers[i + 3] + ground.covers[i + 4]) * 0.5f).covers;
                for (int k = 0; k < 5; k++)
                {
                    covers.Add(ground.covers[i + k]);
                }
            }
            for (int i = 0; i < ground.boards.Length; i++)
            {
                At(cells, index, ground.boards[i].x, ground.boards[i].z).boards.Add(ground.boards[i]);
            }
            for (int i = 0; i < ground.roads.Length; i++)
            {
                MainRoad r = ground.roads[i];
                bool alongZ = r.axis == "z";
                for (float t = r.from + 6f; r.kind != "N" && t < r.to - 6f; t += 6f)
                {
                    float x = alongZ ? r.at : t;
                    float z = alongZ ? t : r.at;
                    if (!Crosses(ground, i, x, z))
                    {
                        At(cells, index, x, z).dashes.Add(new Vector3(x, z, alongZ ? 1f : 0f));
                    }
                }
            }
        }

        /// <summary>No lines on a junction.</summary>
        private static bool Crosses(MainlandData ground, int own, float x, float z)
        {
            for (int i = 0; i < ground.roads.Length; i++)
            {
                MainRoad r = ground.roads[i];
                bool alongZ = r.axis == "z";
                float along = alongZ ? z : x;
                if (i != own && r.axis != ground.roads[own].axis && Mathf.Abs((alongZ ? x : z) - r.at) < 9f && along > r.from - 9f && along < r.to + 9f)
                {
                    return true;
                }
            }
            return false;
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
