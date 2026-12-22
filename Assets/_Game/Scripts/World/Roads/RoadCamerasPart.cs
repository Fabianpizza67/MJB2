using CityGame.World.Expansion;
using UnityEngine;

namespace CityGame.World.Roads
{
    /// <summary>The grey boxes on poles that measure speed (SpeedZones.json) and watch the red light. Only to look at: the server measures by itself.</summary>
    public static class RoadCamerasPart
    {
        public static void Build(Transform root, CityPalette p)
        {
            if (CityGame.Core.HeadlessMode.Active)
            {
                return;
            }
            Transform parent = PropKit.Group(root, "RoadCameras");
            foreach (SpeedCameraLine line in SpeedZones.City.cameras)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float off = side * (line.halfWidth + 1.1f);
                    Vector3 at = new Vector3(line.x + (line.acrossX ? off : 0f), MapLayout.SidewalkTop, line.z + (line.acrossX ? 0f : off));
                    // Looks along the street, at the traffic on its own side.
                    Vector3 along = line.acrossX ? Vector3.forward : Vector3.right;
                    Camera(parent, p, at, along * side, 2.6f);
                }
            }
            LightArm[] arms = TrafficLights.Arms;
            for (int i = 0; i < arms.Length; i++)
            {
                if (arms[i].open && TrafficLights.HasCamera(arms[i].junction))
                {
                    Vector3 facing = new Vector3(arms[i].outward.x, 0f, arms[i].outward.y);
                    Vector2 back = arms[i].At(arms[i].stop + 9f, arms[i].halfWidth + 0.9f);
                    Camera(parent, p, new Vector3(back.x, MapLayout.SidewalkTop, back.y), -facing, 3f);
                }
            }
        }

        private static void Camera(Transform parent, CityPalette p, Vector3 foot, Vector3 looks, float tall)
        {
            Transform pole = PropKit.Group(parent, "RoadCamera");
            pole.localPosition = foot;
            pole.localRotation = Quaternion.LookRotation(looks);
            BuildingKit.Box(pole, "Post", new Vector3(0f, tall * 0.5f, 0f), new Vector3(0.14f, tall, 0.14f), p.Get("Metal_Grey"), false);
            BuildingKit.Box(pole, "Case", new Vector3(0f, tall + 0.28f, 0f), new Vector3(0.42f, 0.56f, 0.5f), p.Get("Metal_Grey"), false);
            BuildingKit.Box(pole, "Glass", new Vector3(0f, tall + 0.34f, 0.255f), new Vector3(0.3f, 0.26f, 0.02f), p.Get("Iron_Dark"), false);
            PropKit.SetLayer(pole, CityLayers.Props);
        }
    }
}
