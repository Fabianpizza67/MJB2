using System;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Coast
{
    /// <summary>
    /// Server: where to put somebody, a car or a dropped thing that would be in the water or inside something (after the map changed, or when it was stored
    /// there). The nearest good place counts, in rings around the old one, so nobody has to look for their things.
    /// </summary>
    public static class SafeSpots
    {
        private const float Furthest = 160f;
        private static readonly Collider[] Hits = new Collider[24];

        /// <summary>Lower than this is under the water of the sea or a canal.</summary>
        public static bool InWater(Vector3 p)
        {
            return p.y < MapLayout.WaterLevel - 0.25f && p.y > -20f;
        }

        /// <summary>Searches in rings around a place. <paramref name="good"/> may move the place it is given to the ground.</summary>
        public static bool Nearest(Vector3 from, float most, Func<Vector3, Vector3?> good, out Vector3 spot)
        {
            for (float r = 0f; r <= most; r += r < 12f ? 1.5f : 5f)
            {
                int steps = r < 0.1f ? 1 : Mathf.Clamp(Mathf.CeilToInt(r * 1.5f), 8, 40);
                for (int i = 0; i < steps; i++)
                {
                    float a = i * 2f * Mathf.PI / steps;
                    Vector3? at = good(new Vector3(from.x + Mathf.Cos(a) * r, from.y, from.z + Mathf.Sin(a) * r));
                    if (at.HasValue)
                    {
                        spot = at.Value;
                        return true;
                    }
                }
            }
            spot = from;
            return false;
        }

        /// <summary>Dry ground of the map under the open sky, or null.</summary>
        public static Vector3? Dry(Vector3 p)
        {
            if (!MapLayout.InPlayArea(p) || MapLayout.OverCanal(p.x, p.z))
            {
                return null;
            }
            if (!Physics.Raycast(new Vector3(p.x, 60f, p.z), Vector3.down, out RaycastHit hit, 80f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                || hit.point.y < MapLayout.WaterLevel + 0.05f || hit.point.y > 3f)
            {
                return null;
            }
            return hit.point;
        }

        /// <summary>A place for something small.</summary>
        public static bool ForThing(Vector3 from, out Vector3 spot)
        {
            return Nearest(from, Furthest, Dry, out spot);
        }

        /// <summary>A marked parking place nobody stands on, the nearest first.</summary>
        public static bool ForCar(Vector3 from, Func<Vector3, bool> taken, out Vector3 spot, out float yaw)
        {
            float[] s = MainlandData.Current.spots;
            float best = float.MaxValue;
            spot = from;
            yaw = 0f;
            for (int i = 0; i + 6 <= s.Length; i += 6)
            {
                Vector3 at = new Vector3(s[i], s[i + 5], s[i + 1]);
                float d = (at.x - from.x) * (at.x - from.x) + (at.z - from.z) * (at.z - from.z);
                if (d < best && !taken(at))
                {
                    best = d;
                    spot = at;
                    yaw = s[i + 2];
                }
            }
            return best < float.MaxValue;
        }

        /// <summary>True when the middle of a car stands inside a wall, a tree or a building.</summary>
        public static bool Buried(Vector3 p, float yaw)
        {
            int count = Physics.OverlapBoxNonAlloc(p + Vector3.up * 0.9f, new Vector3(0.45f, 0.3f, 1.1f), Hits, Quaternion.Euler(0f, yaw, 0f), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (!(Hits[i] is CharacterController) && Hits[i].GetComponentInParent<Unity.Netcode.NetworkObject>() == null)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
