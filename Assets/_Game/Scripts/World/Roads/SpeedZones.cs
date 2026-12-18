using System;
using UnityEngine;

namespace CityGame.World.Roads
{
    [Serializable]
    public struct SpeedArea
    {
        public string name;
        public int kmh;
        public float minX;
        public float maxX;
        public float minZ;
        public float maxZ;

        public bool Contains(float x, float z)
        {
            return x >= minX && x <= maxX && z >= minZ && z <= maxZ;
        }
    }

    /// <summary>A line across a road where a speed camera measures. There are none yet; the law step fills them in.</summary>
    [Serializable]
    public struct SpeedCameraLine
    {
        public int id;
        public float x;
        public float z;
        /// <summary>Half the length of the line, across the street.</summary>
        public float halfWidth;
        /// <summary>The line runs along x (the street along z) or the other way around.</summary>
        public bool acrossX;

        /// <summary>Somebody driving from one point to the other went over the line.</summary>
        public bool Passed(Vector2 before, Vector2 now)
        {
            float from = acrossX ? before.y - z : before.x - x;
            float to = acrossX ? now.y - z : now.x - x;
            if (from > 0f == to > 0f)
            {
                return false;
            }
            Vector2 at = Vector2.Lerp(before, now, from / (from - to));
            return Mathf.Abs(acrossX ? at.x - x : at.y - z) <= halfWidth;
        }
    }

    /// <summary>Speed limits per area, from Resources/World/SpeedZones.json. Only shown to drivers; nobody is fined for them yet.</summary>
    public sealed class SpeedZones
    {
        public const string Resource = "World/SpeedZones";
        public const int None = 0;

        [Serializable]
        private sealed class File
        {
            public int town_kmh = 50;
            public SpeedArea[] areas = new SpeedArea[0];
            public SpeedCameraLine[] cameras = new SpeedCameraLine[0];
        }

        private static SpeedZones city;

        public readonly int townKmh;
        public readonly SpeedArea[] areas;
        public readonly SpeedCameraLine[] cameras;

        private SpeedZones(File file)
        {
            townKmh = file.town_kmh;
            areas = file.areas;
            cameras = file.cameras;
        }

        public static SpeedZones City
        {
            get
            {
                if (city == null)
                {
                    city = Parse(Resources.Load<TextAsset>(Resource).text);
                }
                return city;
            }
        }

        public static SpeedZones Parse(string json)
        {
            return new SpeedZones(JsonUtility.FromJson<File>(json));
        }

        /// <summary>The limit at a place in km/h, or <see cref="None"/> outside the city.</summary>
        public int LimitAt(float x, float z)
        {
            if (Mathf.Abs(x) > MapLayout.PlayHalfX || Mathf.Abs(z) > MapLayout.PlayHalfZ)
            {
                return None;
            }
            for (int i = 0; i < areas.Length; i++)
            {
                if (areas[i].Contains(x, z))
                {
                    return areas[i].kmh;
                }
            }
            return townKmh;
        }
    }
}
