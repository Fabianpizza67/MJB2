using CityGame.Boats;
using CityGame.World;
using CityGame.World.Expansion;
using UnityEngine;

namespace CityGame.Transit
{
    /// <summary>The shelters at the stops and the hut of the bus depot, and what can be aimed at there.</summary>
    public static class BusPlaces
    {
        /// <summary>The middle of the hut; the desk looks north, to the road.</summary>
        public static readonly Vector3 Depot = new Vector3(625f, 0.15f, -131f);
        public static readonly Vector3 DepotDesk = new Vector3(625f, 0.15f, -127.6f);

        private static GameObject uses;

        public static void Build(Transform parent, CityPalette p)
        {
            Material wood = p.Get("Wood_Bench");
            Material dark = p.Get("Boat_Wood");
            BusLine line = BusLine.City;
            for (int i = 0; i < line.stops.Length; i++)
            {
                Transform shelter = PropKit.Group(parent, "BusShelter");
                shelter.SetPositionAndRotation(line.stops[i].shelter, Quaternion.Euler(0f, line.stops[i].yaw, 0f));
                // Open to the road and at both ends, so nobody gets stuck in it.
                PropKit.Block(shelter, "Back_Wood", 0.62f, 0.7f, 0f, 2.3f, -1.7f, 1.7f, dark);
                PropKit.Block(shelter, "Roof_Wood", -0.7f, 0.8f, 2.3f, 2.38f, -1.8f, 1.8f, dark);
                PropKit.Block(shelter, "Bench_Wood", 0.24f, 0.6f, 0.4f, 0.47f, -1.4f, 0.4f, wood);
                PropKit.Block(shelter, "Leg_Wood", 0.36f, 0.48f, 0f, 0.4f, -1.3f, -1.2f, dark);
                PropKit.Block(shelter, "Leg_Wood", 0.36f, 0.48f, 0f, 0.4f, 0.2f, 0.3f, dark);
                PropKit.Block(shelter, "Pole_Wood", -0.72f, -0.64f, 0f, 2.75f, 1.75f, 1.83f, dark);
                PropKit.Block(shelter, "Board_Wood", -1.44f, -0.64f, 2.36f, 2.74f, 1.76f, 1.82f, dark, false);
                PropKit.Block(shelter, "Timetable_Wood", 0.56f, 0.62f, 1f, 1.85f, 0.75f, 1.45f, wood, false);
            }
            Transform hut = PropKit.Group(parent, "BusDepot");
            hut.SetPositionAndRotation(Depot, Quaternion.identity);
            PropKit.Block(hut, "Floor_Wood", -3.6f, 3.6f, -0.1f, 0.04f, -2.2f, 2.2f, dark);
            PropKit.Block(hut, "Back_Wood", -3.6f, 3.6f, 0f, 2.7f, -2.2f, -2.08f, wood);
            PropKit.Block(hut, "Side_Wood", -3.6f, -3.48f, 0f, 2.7f, -2.2f, 2.2f, wood);
            PropKit.Block(hut, "Side_Wood", 3.48f, 3.6f, 0f, 2.7f, -2.2f, 2.2f, wood);
            PropKit.Block(hut, "Counter_Wood", -3.48f, 1.6f, 0f, 1.05f, 1.75f, 2.2f, dark);
            PropKit.Block(hut, "Roof_Wood", -3.9f, 3.9f, 2.7f, 2.85f, -2.5f, 3f, dark);
            PropKit.Block(hut, "Board_Wood", -1.8f, 1.8f, 2.2f, 2.7f, 2.96f, 3.02f, dark, false);
        }

        public static void MakeUses()
        {
            if (uses != null)
            {
                return;
            }
            uses = new GameObject("BusPlaces");
            uses.AddComponent<BusHud>();
            BusLine line = BusLine.City;
            RainRoofs.Add(Depot, 0f, -3.9f, 3.9f, -2.5f, 3f, 2.7f);
            for (int i = 0; i < line.stops.Length; i++)
            {
                BusStop stop = line.stops[i];
                RainRoofs.Add(stop.shelter, stop.yaw, -0.7f, 0.8f, -1.8f, 1.8f, 2.3f);
                Use("busstop:" + i, "E: Timetable", stop.Beside(0.45f, 1.42f, 1.1f), new Vector3(0.5f, 1.1f, 1f), stop.yaw);
                WorldSign.Make(uses.transform, "BUS " + BusLine.Name, stop.Beside(-1.04f, 2.55f, 1.84f), stop.yaw, 0.2f);
                WorldSign.Make(uses.transform, "BUS " + BusLine.Name, stop.Beside(-1.04f, 2.55f, 1.74f), stop.yaw + 180f, 0.2f);
                WorldSign.Make(uses.transform, stop.name, stop.Beside(0.61f, 2.05f, -0.3f), stop.yaw - 90f, 0.17f);
                WorldSign.Make(uses.transform, "Line " + BusLine.Name + "\ntimes: E", stop.Beside(0.55f, 1.45f, 1.1f), stop.yaw - 90f, 0.1f);
            }
            Use("busdepot", "E: Work as a bus driver", Depot + new Vector3(-0.9f, 1.05f, 2f), new Vector3(5f, 1.6f, 0.9f), 0f);
            WorldSign.Make(uses.transform, "Bus depot", Depot + new Vector3(0f, 2.45f, 3.04f), 0f, 0.36f);
        }

        private static void Use(string key, string prompt, Vector3 at, Vector3 size, float yaw)
        {
            GameObject go = new GameObject(key);
            go.transform.SetParent(uses.transform, false);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.size = size;
            box.isTrigger = true;
            go.AddComponent<PageUse>().Set(key, prompt);
        }

        public static void ClearUses()
        {
            if (uses != null)
            {
                Object.Destroy(uses);
                uses = null;
            }
        }
    }
}
