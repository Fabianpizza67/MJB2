using System;
using UnityEngine;

namespace CityGame.World.Island
{
    [Serializable]
    public class MainRoad
    {
        /// <summary>x or z: the way the road runs.</summary>
        public string axis;
        public float at;

        /// <summary>M main street with cycle paths, N street, C country road.</summary>
        public string kind;
        public float from;
        public float to;
    }

    [Serializable]
    public class TextBoard
    {
        public string text;
        public float x;
        public float z;
        public float yaw;
    }

    /// <summary>What the ground is made of (the numbers of tools/island_east.py).</summary>
    public enum GroundKind
    {
        None = 0,
        Grass = 1,
        Road = 2,
        Bike = 3,
        Walk = 4,
        Lot = 5,
        LowKerb = 6,
        Square = 7,
        Path = 8,
        Water = 9,
        Sand = 10,
        Concrete = 11,
        Wheat = 12,
        Greens = 13,
        Soil = 14,
        Meadow = 15
    }

    /// <summary>
    /// The ground of the big part of the map from Resources/World/Mainland.json (made by tools/make_island.py): flat rectangles, the marked
    /// parking places, boards with a text and the junctions with traffic lights. Read once, by the server and every client alike.
    /// </summary>
    [Serializable]
    public class MainlandData
    {
        public MainRoad[] roads = new MainRoad[0];
        public TextBoard[] boards = new TextBoard[0];

        /// <summary>Kind, x0, x1, z0, z1.</summary>
        public float[] ground = new float[0];

        /// <summary>Fields, sand and concrete on top of the grass: kind, x0, x1, z0, z1.</summary>
        public float[] covers = new float[0];

        /// <summary>Marked parking places: x, z, the way a car stands, number (0 none), width, height of the ground.</summary>
        public float[] spots = new float[0];

        /// <summary>Junctions with lights: x, z, half the width of the street along x and along z, arms (1 east, 2 west, 4 north, 8 south).</summary>
        public float[] lights = new float[0];

        private static MainlandData current;

        public static MainlandData Current
        {
            get
            {
                if (current == null)
                {
                    TextAsset file = Resources.Load<TextAsset>("World/Mainland");
                    if (file == null)
                    {
                        Debug.LogError("[World] Resources/World/Mainland.json is missing.");
                    }
                    current = file != null ? JsonUtility.FromJson<MainlandData>(file.text) : new MainlandData();
                }
                return current;
            }
        }

        public static float TopOf(GroundKind kind)
        {
            switch (kind)
            {
                case GroundKind.Road:
                case GroundKind.Bike:
                    return MapLayout.RoadTop;
                case GroundKind.Lot:
                    return 0.03f;
                case GroundKind.LowKerb:
                    return 0.05f;
                case GroundKind.Path:
                    return 0.04f;
                case GroundKind.Walk:
                case GroundKind.Square:
                    return MapLayout.SidewalkTop;
                default:
                    return 0f;
            }
        }
    }

    /// <summary>A place where cars may stand. Only a list for now: nothing is fined yet.</summary>
    [Serializable]
    public class ParkingZone
    {
        public int id;
        public string name;

        /// <summary>free: anybody, as long as they like.</summary>
        public string type;
        public float minX;
        public float maxX;
        public float minZ;
        public float maxZ;

        public bool Contains(float x, float z)
        {
            return x >= minX && x <= maxX && z >= minZ && z <= maxZ;
        }
    }

    [Serializable]
    public class ParkingZones
    {
        public ParkingZone[] zones = new ParkingZone[0];

        private static ParkingZones current;

        public static ParkingZones Current
        {
            get
            {
                if (current == null)
                {
                    TextAsset file = Resources.Load<TextAsset>("World/ParkingZones");
                    current = file != null ? JsonUtility.FromJson<ParkingZones>(file.text) : new ParkingZones();
                }
                return current;
            }
        }

        /// <summary>The parking zone at a place, or null.</summary>
        public ParkingZone At(float x, float z)
        {
            for (int i = 0; i < zones.Length; i++)
            {
                if (zones[i].Contains(x, z))
                {
                    return zones[i];
                }
            }
            return null;
        }
    }
}
