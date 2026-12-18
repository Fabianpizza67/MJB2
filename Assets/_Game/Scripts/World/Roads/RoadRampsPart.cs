using CityGame.World.Expansion;
using UnityEngine;
using static CityGame.World.MapLayout;

namespace CityGame.World.Roads
{
    /// <summary>
    /// Low kerb ramps where a street for cars goes over a pavement (the lanes at x = 0 and the town hall square), like the sloped kerbs at
    /// Dutch side streets. Without them a car hits a 13 cm step eight times on the way from the main street to the shopping street.
    /// </summary>
    public static class RoadRampsPart
    {
        public const float Length = 1f;
        private const float Thickness = 0.06f;
        private const float LaneHalf = 3.9f;

        /// <summary>The top edge of a ramp, the way it goes down, and half its width across.</summary>
        public struct Ramp
        {
            public Vector2 top;
            public Vector2 down;
            public float halfWidth;
        }

        public static readonly Ramp[] Ramps = Make();

        private static Ramp[] Make()
        {
            Ramp[] ramps = new Ramp[10];
            int n = 0;
            for (int s = -1; s <= 1; s += 2)
            {
                // Main street to lane, lane to bridge, bridge to quay, quay to the far street.
                ramps[n++] = new Ramp { top = new Vector2(0f, s * 18f), down = new Vector2(0f, -s), halfWidth = LaneHalf };
                ramps[n++] = new Ramp { top = new Vector2(0f, s * BaseHalfZ), down = new Vector2(0f, s), halfWidth = LaneHalf - 0.3f };
                ramps[n++] = new Ramp { top = new Vector2(0f, s * NorthQuayStreetStart), down = new Vector2(0f, -s), halfWidth = LaneHalf - 0.3f };
                ramps[n++] = new Ramp { top = new Vector2(0f, s * NorthRoadStart), down = new Vector2(0f, s), halfWidth = LaneHalf };
            }
            float middle = (NorthRoadStart + NorthRoadEnd) * 0.5f;
            float half = (NorthRoadEnd - NorthRoadStart) * 0.5f;
            ramps[n++] = new Ramp { top = new Vector2(SquareMinX, middle), down = Vector2.left, halfWidth = half };
            ramps[n] = new Ramp { top = new Vector2(SquareMaxX, middle), down = Vector2.right, halfWidth = half };
            return ramps;
        }

        public static void Build(Transform root, CityPalette p)
        {
            Transform parent = PropKit.Group(root, "KerbRamps");
            Material stone = p.Get("Kerb_Grey");
            float rise = SidewalkTop - RoadTop;
            for (int i = 0; i < Ramps.Length; i++)
            {
                Ramp r = Ramps[i];
                Vector3 down = new Vector3(r.down.x, 0f, r.down.y);
                Vector3 top = new Vector3(r.top.x, SidewalkTop, r.top.y);
                Vector3 bottom = top + down * Length + Vector3.down * rise;
                Quaternion turn = Quaternion.LookRotation(bottom - top, Vector3.up);
                Vector3 centre = (top + bottom) * 0.5f - turn * Vector3.up * (Thickness * 0.5f);
                BuildingKit.Box(parent, "KerbRamp", centre, new Vector3(r.halfWidth * 2f, Thickness, (bottom - top).magnitude), turn, stone, true);
            }
        }
    }
}
