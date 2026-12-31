using System.Collections.Generic;
using CityGame.Core.EditorTools;
using CityGame.World.Details;
using CityGame.World.Expansion;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.EditorTools
{
    /// <summary>No building can be looked through from the street, and nothing that belongs in the street stands inside a building.</summary>
    public static class SelfTestsRoofs
    {
        /// <summary>Nobody's eyes are nearer to a wall than this.</summary>
        private const float Skin = 0.11f;

        public static void Run()
        {
            Island();
            CityExpansion expansion = Object.FindAnyObjectByType<CityExpansion>();
            if (expansion == null)
            {
                SelfTests.Check(false, "roofs: the scene has a CityExpansion");
                return;
            }
            DetailsMenu.Preview();
            try
            {
                OldCity();
                Street(expansion);
            }
            finally
            {
                DetailsMenu.ClearPreview();
            }
        }

        private static void Island()
        {
            HashSet<string> seen = new HashSet<string>();
            Dictionary<string, string> bad = new Dictionary<string, string>();
            int types = 0;
            foreach (IslandBuilding b in IslandData.Current.buildings)
            {
                // The colour and the seed only change paint, a dormer and curtains; a few seeds of each shape are enough.
                string shape = b.kind + " " + b.gable + " " + b.floors + " " + (b.kind == "shop" || b.kind == "row" || b.kind == "canal" ? 0 : Mathf.RoundToInt(b.width)) + " " + b.seed % 3;
                if (b.kind == "hall" || !seen.Add(shape))
                {
                    continue;
                }
                types++;
                CityMesh m = new CityMesh();
                HomeBuilder.Build(m, b);
                IslandBuilding own = b;
                Look(m, own, MapLayout.SidewalkTop, b.kind + " " + b.gable, bad, at =>
                {
                    Vector3 p = own.Local(at);
                    return p.z < Skin && p.z > -own.depth - Skin && Mathf.Abs(p.x) < own.width * 0.5f + Skin;
                });
            }
            for (int i = 0; i < IslandData.Current.stations.Length; i++)
            {
                CityMesh m = new CityMesh();
                StationKit.Build(m, IslandData.Current.stations[i]);
                Look(m, null, 0.03f, "station", bad, at => false);
            }
            Report("buildings of the town (" + types + " shapes)", bad);
        }

        private static void Look(CityMesh m, IslandBuilding b, float ground, string name, Dictionary<string, string> bad, System.Func<Vector3, bool> indoors)
        {
            SeeThrough view = new SeeThrough();
            view.Add(m);
            if (b != null)
            {
                float half = b.width * 0.5f - 0.32f;
                view.Fill(new Vector3(-half, 0f, 0.32f - b.depth), new Vector3(half, b.Height - 0.05f, -0.32f), p => b.World(p));
            }
            Add(view, ground, name, bad, indoors);
        }

        private static void Add(SeeThrough view, float ground, string name, Dictionary<string, string> bad, System.Func<Vector3, bool> indoors)
        {
            if (view.Count == 0 || bad.ContainsKey(name))
            {
                return;
            }
            List<string> found = view.Find(ground, 6, indoors);
            if (found.Count > 0)
            {
                bad[name] = string.Join("\n      ", found);
            }
        }

        private static void Report(string what, Dictionary<string, string> bad)
        {
            string text = string.Empty;
            foreach (KeyValuePair<string, string> pair in bad)
            {
                text += "\n    " + pair.Key + ":\n      " + pair.Value;
            }
            SelfTests.Check(bad.Count == 0, "roofs: nobody looks through " + what + text);
        }

        private static void OldCity()
        {
            HashSet<string> seen = new HashSet<string>();
            Dictionary<string, string> bad = new Dictionary<string, string>();
            foreach (ProceduralBuilding b in Object.FindObjectsByType<ProceduralBuilding>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
            {
                CanalHouse house = b as CanalHouse;
                string shape = house != null ? "canal house " + house.Gable + " " + house.Floors + " " + house.HasDoorLeft : b.name;
                if (seen.Add(shape))
                {
                    SeeThrough view = new SeeThrough();
                    view.Add(b.transform);
                    Bounds walls = Walls(b);
                    walls.center = b.transform.InverseTransformPoint(walls.center);
                    walls.Expand(new Vector3(Skin * 2f, 0f, Skin * 2f + 0.6f)); // the side walls stand between the front and the back wall
                    Add(view, 0f, shape, bad, at => at.x > walls.min.x && at.x < walls.max.x && at.z > walls.min.z && at.z < walls.max.z);
                }
            }
            Report("houses of the old city (" + seen.Count + " shapes)", bad);
        }

        // ---------------------------------------------------------------- things of the street

        private static readonly string[] Outdoor =
        {
            "StreetItem", "Planter", "Tree", "Bench", "Bollard", "BikeRack", "Bin", "Streetlight", "StreetLight", "Lamp", "Sign_", "TrafficSign", "TrafficPole", "TrafficLight", "RoadSign", "Camera",
            "QuayRailing", "QuayLadder", "Hedge", "Shrub", "Boat", "BikeShop", "BikeShed", "BusShelter", "BusDepot"
        };

        private static void Street(CityExpansion expansion)
        {
            ProceduralBuilding[] old = Object.FindObjectsByType<ProceduralBuilding>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID);
            List<Bounds> walls = new List<Bounds>();
            for (int i = 0; i < old.Length; i++)
            {
                walls.Add(Walls(old[i]));
            }
            string bad = string.Empty;
            HashSet<string> told = new HashSet<string>();
            int looked = 0;
            foreach (GameObject root in expansion.gameObject.scene.GetRootGameObjects())
            {
                foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    Transform item = Item(r.transform);
                    if (item == null || r.GetComponentInParent<ProceduralBuilding>(true) != null)
                    {
                        continue;
                    }
                    looked++;
                    string where = Within(r.bounds, old, walls);
                    if (where != null && told.Add(item.name + where + Mathf.RoundToInt(r.bounds.center.x) + " " + Mathf.RoundToInt(r.bounds.center.z)))
                    {
                        bad += "\n    " + item.parent?.name + "/" + item.name + "/" + r.name + " at " + r.bounds.center.ToString("F1") + " in " + where;
                    }
                }
            }
            foreach (Bikes.BikeRack rack in Bikes.BikePlaces.Racks)
            {
                for (int s = 0; s < Bikes.BikePlaces.Slots; s++)
                {
                    IslandBuilding within = IslandData.Current.BuildingAt(rack.Slot(s), 0f);
                    bad += within != null ? "\n    rack " + rack.name + " " + s + " in " + within.kind + " " + within.street + " " + within.number : string.Empty;
                }
            }
            SelfTests.Check(looked > 500 && bad.Length == 0, "roofs: no planter, bin or other thing of the street stands inside a building (" + looked + " parts looked at)" + bad);
        }

        /// <summary>The room between the side walls of a house in the old city.</summary>
        private static Bounds Walls(ProceduralBuilding b)
        {
            Transform made = b.transform.Find(ProceduralBuilding.GeneratedName);
            Transform left = made != null ? made.Find("SideWallLeft") : null;
            Transform right = made != null ? made.Find("SideWallRight") : null;
            if (left == null || right == null)
            {
                return new Bounds(b.transform.position, Vector3.zero);
            }
            Bounds area = left.GetComponent<MeshRenderer>().bounds;
            area.Encapsulate(right.GetComponent<MeshRenderer>().bounds);
            return area;
        }

        private static Transform Item(Transform t)
        {
            for (Transform p = t; p != null; p = p.parent)
            {
                for (int i = 0; i < Outdoor.Length; i++)
                {
                    if (p.name.StartsWith(Outdoor[i], System.StringComparison.Ordinal))
                    {
                        return p;
                    }
                }
            }
            return null;
        }

        private static string Within(Bounds thing, ProceduralBuilding[] old, List<Bounds> walls)
        {
            Vector3 at = thing.center;
            for (int i = 0; i < walls.Count; i++)
            {
                Bounds w = walls[i];
                if (w.size.x > 1f && at.y < w.max.y && at.x > w.min.x && at.x < w.max.x && at.z > w.min.z && at.z < w.max.z)
                {
                    return old[i].name + " " + w.center.ToString("F0");
                }
            }
            IslandBuilding[] all = IslandData.Current.buildings;
            for (int i = 0; i < all.Length; i++)
            {
                Vector3 p = all[i].Local(at);
                if (Mathf.Abs(p.x) < all[i].width * 0.5f && p.z < 0f && p.z > -all[i].depth && p.y < all[i].Height)
                {
                    return all[i].kind + " " + all[i].street + " " + all[i].number;
                }
            }
            return null;
        }
    }
}
