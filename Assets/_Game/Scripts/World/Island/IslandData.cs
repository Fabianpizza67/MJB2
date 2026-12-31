using System;
using System.Collections.Generic;
using UnityEngine;

namespace CityGame.World.Island
{
    [Serializable]
    public class DistrictArea
    {
        public string name;
        public float minX;
        public float maxX;
        public float minZ;
        public float maxZ;

        public bool Contains(float x, float z)
        {
            return x >= minX && x < maxX && z >= minZ && z < maxZ;
        }
    }

    [Serializable]
    public class StreetLine
    {
        public string name;
        public string district;
        public string kind;
        public float width;

        /// <summary>A road or path over the land outside the old rectangles; it may bend and is drawn by CoastPart.</summary>
        public bool coast;

        /// <summary>x, z, x, z...</summary>
        public float[] points;

        public float DistanceTo(float x, float z)
        {
            float best = float.MaxValue;
            Vector2 p = new Vector2(x, z);
            for (int i = 0; i + 3 < points.Length; i += 2)
            {
                Vector2 a = new Vector2(points[i], points[i + 1]);
                Vector2 ab = new Vector2(points[i + 2], points[i + 3]) - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(0.01f, ab.sqrMagnitude));
                best = Mathf.Min(best, (a + ab * t - p).magnitude);
            }
            return best;
        }
    }

    [Serializable]
    public class IslandBuilding
    {
        /// <summary>canal, row, flats, bank, cafe, keys, hall or church; in the big part also canalhome, rowhome, units, shop, market, office, warehouse,
        /// barn, police, post, foodbank, harbour, ferry, prison, farm and villa (a detached house).</summary>
        public string kind;
        public string name;
        public string street;
        public string number;
        public float x;
        public float z;

        /// <summary>The way the front looks: 0 north, 180 south.</summary>
        public float yaw;
        public float width;
        public float depth;
        public int floors;
        public float floorHeight;

        /// <summary>Where the front door is, from the middle of the front.</summary>
        public float door;
        public int gable;
        public int colour;
        public int seed;

        /// <summary>Everything but the old houses of the old city and Lindeneiland, the church and the farmhouses.</summary>
        public bool CanEnter => kind != "canal" && kind != "row" && kind != "church" && kind != "farm";

        /// <summary>A home from a template: its rooms only have to be there when somebody is close.</summary>
        public bool IsHome => kind == "canalhome" || kind == "rowhome" || kind == "units" || kind == "villa";

        /// <summary>The floor of the ground floor: the town hall stands on a plinth.</summary>
        public float FloorY => kind == "hall" ? 0.75f : MapLayout.SidewalkTop;

        /// <summary>True for the buildings of the new town, the harbour and the farmland.</summary>
        public bool InTown => x > MapLayout.EastWorldX || z < -MapLayout.WorldHalfZ;

        public float Height => floors * floorHeight;

        public Vector3 Origin => new Vector3(x, FloorY, z);

        /// <summary>From the building's own space (x along the front, z outwards) to the world.</summary>
        public Vector3 World(Vector3 local)
        {
            return Origin + Quaternion.Euler(0f, yaw, 0f) * local;
        }

        public Vector3 Local(Vector3 world)
        {
            return Quaternion.Euler(0f, -yaw, 0f) * (world - Origin);
        }
    }

    [Serializable]
    public class StreetSign
    {
        public string street;
        public float x;
        public float z;
        public float yaw;
    }

    [Serializable]
    public class NumberPlate
    {
        public string street;
        public string number;
        public float x;
        public float y;
        public float z;
        public float yaw;
    }

    [Serializable]
    public class NamedPlace
    {
        public string name;
        public float x;
        public float z;
    }

    /// <summary>A petrol station of the town, or only chargers at a car park. Its number is stored, so it never changes.</summary>
    [Serializable]
    public class FillingStation
    {
        public const int PostSize = 5;

        public int id;
        public string name;
        public string street;

        /// <summary>Empty for chargers at a car park: then there is no roof and no booth.</summary>
        public string number;

        /// <summary>The middle of the front, at the pavement.</summary>
        public float x;
        public float z;
        public float yaw;

        /// <summary>Kind (0 petrol, 1 charger), x, z, yaw, height of the ground.</summary>
        public float[] posts = new float[0];

        public int Posts => posts.Length / PostSize;
        public bool HasRoof => !string.IsNullOrEmpty(number);

        public bool IsCharger(int post) => posts[post * PostSize] > 0.5f;

        public Vector3 PostAt(int post) => new Vector3(posts[post * PostSize + 1], posts[post * PostSize + 4], posts[post * PostSize + 2]);

        public float PostYaw(int post) => posts[post * PostSize + 3];
    }

    /// <summary>
    /// Every street name, house number, sign and place of the map, and all buildings and street furniture of the island in the east, from
    /// Resources/World/Island.json (made by tools/make_island.py). Read once, by the server and every client alike.
    /// </summary>
    [Serializable]
    public class IslandData
    {
        public DistrictArea[] districts = new DistrictArea[0];
        public StreetLine[] streets = new StreetLine[0];
        public IslandBuilding[] buildings = new IslandBuilding[0];
        public StreetSign[] signs = new StreetSign[0];
        public NumberPlate[] plates = new NumberPlate[0];
        public NamedPlace[] places = new NamedPlace[0];

        /// <summary>x, z, size.</summary>
        public float[] trees = new float[0];

        /// <summary>x, z, yaw towards the road.</summary>
        public float[] lamps = new float[0];
        public float[] bins = new float[0];
        public float[] racks = new float[0];
        public float[] bays = new float[0];
        public FillingStation[] stations = new FillingStation[0];

        private static IslandData current;

        public static IslandData Current
        {
            get
            {
                if (current == null)
                {
                    TextAsset file = Resources.Load<TextAsset>("World/Island");
                    if (file == null)
                    {
                        Debug.LogError("[World] Resources/World/Island.json is missing.");
                    }
                    current = file != null ? JsonUtility.FromJson<IslandData>(file.text) : new IslandData();
                }
                return current;
            }
        }

        public IslandBuilding Find(string kind)
        {
            for (int i = 0; i < buildings.Length; i++)
            {
                if (buildings[i].kind == kind)
                {
                    return buildings[i];
                }
            }
            return null;
        }

        public string DistrictAt(float x, float z)
        {
            for (int i = 0; i < districts.Length; i++)
            {
                if (districts[i].Contains(x, z))
                {
                    return districts[i].name;
                }
            }
            return string.Empty;
        }

        /// <summary>The building of the town that a place is in, or nearer to than <paramref name="room"/>. Null in the open.</summary>
        public IslandBuilding BuildingAt(Vector3 at, float room)
        {
            for (int i = 0; i < buildings.Length; i++)
            {
                IslandBuilding b = buildings[i];
                Vector3 p = b.Local(at);
                if (Mathf.Abs(p.x) < b.width * 0.5f + room && p.z < room && p.z > -b.depth - room)
                {
                    return b;
                }
            }
            return null;
        }

        /// <summary>The nearest street within <paramref name="most"/> metres, or null.</summary>
        public StreetLine StreetAt(float x, float z, float most)
        {
            StreetLine best = null;
            for (int i = 0; i < streets.Length; i++)
            {
                float d = streets[i].DistanceTo(x, z) - streets[i].width * 0.5f;
                if (d < most)
                {
                    most = d;
                    best = streets[i];
                }
            }
            return best;
        }
    }
}
