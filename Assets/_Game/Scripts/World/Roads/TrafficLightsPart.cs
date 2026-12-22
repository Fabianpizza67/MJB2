using CityGame.World.Expansion;
using UnityEngine;

namespace CityGame.World.Roads
{
    /// <summary>
    /// Builds the traffic lights: at every arm a pole on the right with a light for that street and one for the street that comes from the
    /// other side, walkers' lights at both ends of each crossing, push-button boxes, stop lines and the crossing marks. Poles have a
    /// collider on every computer and the server. The lit bulbs are made by <see cref="TrafficLightsView"/>.
    /// </summary>
    public static class TrafficLightsPart
    {
        public const float PoleHeight = 3.6f;
        public const float PoleRadius = 0.07f;
        public const float HeadBottom = 2.45f;
        private const float HeadHeight = 0.98f;
        public const float BulbSpacing = 0.3f;
        public const float BulbRadius = 0.11f;
        public const float WalkBottom = 2.15f;
        public const float WalkHeight = 0.56f;

        /// <summary>Where a light for cars hangs: its foot point and the direction it looks at.</summary>
        public static void CarHeads(in LightArm arm, out Vector3 near, out Vector3 far, out Vector3 facing)
        {
            facing = new Vector3(arm.outward.x, 0f, arm.outward.y);
            near = Pole(arm, 1f) + facing * 0.2f;
            // The second one hangs across the junction, on the pole of the arm on the right-hand far corner.
            LightArm other = AcrossOf(arm);
            far = Pole(other, 1f) + facing * 0.2f;
        }

        /// <summary>The arm whose own pole stands on the far right corner, seen from a car on this arm.</summary>
        public static LightArm AcrossOf(in LightArm arm)
        {
            LightArm[] all = TrafficLights.Arms;
            for (int i = arm.junction * 4; i < arm.junction * 4 + 4; i++)
            {
                // Its street leaves to the right of the driver.
                if (all[i].open && Vector2.Dot(all[i].outward, arm.Right) > 0.9f)
                {
                    return all[i];
                }
            }
            return arm;
        }

        /// <summary>The foot of the pole beside an arm: right = 1 for the light of the cars, -1 for the other end of the crossing.</summary>
        public static Vector3 Pole(in LightArm arm, float right)
        {
            Vector2 at = arm.At(arm.pole, right * (arm.halfWidth + 0.4f));
            return new Vector3(at.x, MapLayout.SidewalkTop, at.y);
        }

        public static void Build(Transform root, CityPalette p)
        {
            Transform parent = PropKit.Group(root, "TrafficLights");
            LightArm[] arms = TrafficLights.Arms;
            for (int i = 0; i < arms.Length; i++)
            {
                if (arms[i].open)
                {
                    BuildArm(parent, arms[i], p);
                }
            }
        }

        private static void BuildArm(Transform parent, in LightArm arm, CityPalette p)
        {
            Material metal = p.Get("Metal_Grey");
            Material black = p.Get("Iron_Dark");
            Material white = p.Get("Trim_White");
            for (int side = 1; side >= -1; side -= 2)
            {
                Transform pole = PropKit.Group(parent, "TrafficPole");
                pole.localPosition = Pole(arm, side);
                BuildingKit.Column(pole, "Post", Vector3.zero, PoleRadius, side > 0 ? PoleHeight : WalkBottom + WalkHeight + 0.1f, metal);
                // The button box and its white band sit at hand height, like everywhere in the country.
                BuildingKit.Box(pole, "ButtonBox", new Vector3(0f, 1.05f, 0f), new Vector3(0.2f, 0.26f, 0.2f), black, false);
                BuildingKit.Box(pole, "ButtonBand", new Vector3(0f, 1.24f, 0f), new Vector3(0.17f, 0.06f, 0.17f), white, false);
                // Looks across the street at the people on the other side.
                Vector3 across = new Vector3(-arm.Right.x, 0f, -arm.Right.y) * side;
                BuildingKit.Box(pole, "WalkHead", across * 0.16f + Vector3.up * (WalkBottom + WalkHeight * 0.5f), new Vector3(0.28f, WalkHeight, 0.28f), black, false);
                PropKit.SetLayer(pole, CityLayers.Props);
            }
            CarHeads(arm, out Vector3 near, out Vector3 far, out Vector3 facing);
            Head(parent, near, facing, black);
            Head(parent, far, facing, black);
            if (!CityGame.Core.HeadlessMode.Active)
            {
                Marks(parent, arm, p.Get("Road_Paint"));
            }
        }

        private static void Head(Transform parent, Vector3 foot, Vector3 facing, Material black)
        {
            Transform head = PropKit.Group(parent, "TrafficPoleHead");
            head.localPosition = foot;
            head.localRotation = Quaternion.LookRotation(facing);
            BuildingKit.Box(head, "Head", new Vector3(0f, HeadBottom + HeadHeight * 0.5f, 0f), new Vector3(0.32f, HeadHeight, 0.2f), black, false);
            for (int i = 0; i < 3; i++)
            {
                BuildingKit.Box(head, "Hood", new Vector3(0f, HeadBottom + 0.19f + i * BulbSpacing + 0.14f, 0.17f), new Vector3(0.26f, 0.02f, 0.16f), black, false);
            }
            PropKit.SetLayer(head, CityLayers.Props);
        }

        /// <summary>The stop line on the driver's half and two rows of blocks around the walkers' crossing.</summary>
        private static void Marks(Transform parent, in LightArm arm, Material paint)
        {
            float y = arm.alongZ ? float.NaN : MapLayout.RoadTop;
            // Bike lanes are outside the stop line for cars: the paint covers the driving lane only on the wide streets.
            float lane = arm.alongZ ? arm.halfWidth - 0.4f : 3f;
            Paint(parent, arm, arm.stop, lane * 0.5f, 0.35f, lane - 0.15f, paint, y);
            float half = arm.halfWidth - 0.25f;
            int blocks = Mathf.FloorToInt(half * 2f / 0.8f);
            for (int row = 0; row < 2; row++)
            {
                float along = row == 0 ? arm.crossingFrom : arm.crossingTo;
                for (int i = 0; i < blocks; i++)
                {
                    Paint(parent, arm, along, -half + (i + 0.5f) * (2f * half / blocks), 0.18f, 0.42f, paint, y);
                }
            }
        }

        private static void Paint(Transform parent, in LightArm arm, float along, float right, float length, float width, Material paint, float y)
        {
            Vector2 at = arm.At(along, right);
            if (float.IsNaN(y))
            {
                y = SurfaceAt(arm, at);
            }
            Vector3 size = arm.alongZ ? new Vector3(width, 0.01f, length) : new Vector3(length, 0.01f, width);
            Details.DetailKit.Box(parent, "RoadPaint", new Vector3(at.x, y + 0.006f, at.y), size, paint, 0);
        }

        /// <summary>The side streets are road on the bridges and pavement everywhere else.</summary>
        private static float SurfaceAt(in LightArm arm, Vector2 at)
        {
            if (arm.junction >= 6)
            {
                return MapLayout.RoadTop;
            }
            bool bridge = arm.outward.y * arm.centre.y < 0f;
            return bridge ? MapLayout.RoadTop : MapLayout.SidewalkTop;
        }
    }
}
