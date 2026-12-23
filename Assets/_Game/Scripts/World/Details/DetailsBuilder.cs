using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CityGame.World.Details
{
    /// <summary>
    /// Runs the detail pass. Street surfaces are recognised by their material (asphalt, bike lane, pavement,
    /// quay stone, water) while the scenery is still unmerged: the expansion registers its pieces in
    /// CityExpansion.Build, the original neighbourhood in SceneryMerger. BuildStreets then makes the
    /// "City_Details" root from everything registered, which SceneryMerger merges like the rest.
    /// House details are built straight under each house, so they merge with it.
    /// Nothing gets a collider, so collision and the NavMesh are the same on every quality level.
    /// </summary>
    public static class DetailsBuilder
    {
        public const string RootName = "City_Details";

        public struct Counts
        {
            public int houses;
            public int houseParts;
            public int plates;
            public int marks;
            public int kerbs;
            public int furniture;
            public int ladders;
            public int railings;
            public int cables;

            public override string ToString()
            {
                return "houses " + houses + " (parts " + houseParts + ", plates " + plates + "), marks " + marks + ", kerbs " + kerbs +
                    ", furniture " + furniture + ", ladders " + ladders + ", railings " + railings + ", cables " + cables;
            }
        }

        private static readonly List<StreetDetails.Strip> roads = new List<StreetDetails.Strip>();
        private static readonly List<StreetDetails.Strip> walks = new List<StreetDetails.Strip>();
        private static readonly List<Bounds> quays = new List<Bounds>();
        private static readonly List<Bounds> water = new List<Bounds>();
        private static readonly List<Bounds> bridges = new List<Bounds>();
        private static readonly List<Bounds> avoid = new List<Bounds>();
        private static readonly List<Vector4> avoidPoints = new List<Vector4>();
        private static readonly List<StreetDetails.KerbRun> runs = new List<StreetDetails.KerbRun>();
        private static readonly List<CanalHouse> row = new List<CanalHouse>();

        public static Counts Last { get; private set; }

        /// <summary>Set by the editor preview menu so an edit-mode expansion build registers its streets too.</summary>
        public static bool CollectingPreview { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Clear()
        {
            roads.Clear();
            walks.Clear();
            quays.Clear();
            water.Clear();
            bridges.Clear();
            avoid.Clear();
            avoidPoints.Clear();
            runs.Clear();
            Last = default;
        }

        /// <summary>Details on every canal house under the root, plus street name plates on the ends of each row.</summary>
        public static int BuildHouses(Transform root, CityPalette palette, bool dontSave)
        {
            CanalHouse[] houses = root.GetComponentsInChildren<CanalHouse>(true);
            Counts c = Last;
            for (int i = 0; i < houses.Length; i++)
            {
                c.houseParts += HouseDetails.Build(houses[i], palette);
                Vector3 door = houses[i].transform.TransformPoint(new Vector3(houses[i].DoorX, 0f, -0.5f));
                avoidPoints.Add(new Vector4(door.x, door.y, door.z, 1.8f));
            }
            c.houses += houses.Length;

            HashSet<Transform> parents = new HashSet<Transform>();
            for (int i = 0; i < houses.Length; i++)
            {
                Transform parent = houses[i].transform.parent;
                if (parent == null || !parents.Add(parent))
                {
                    continue;
                }
                row.Clear();
                for (int j = 0; j < houses.Length; j++)
                {
                    if (houses[j].transform.parent == parent)
                    {
                        row.Add(houses[j]);
                    }
                }
                c.plates += HouseDetails.StreetPlates(row, parent.name + Mathf.RoundToInt(parent.position.x) + "_" + Mathf.RoundToInt(parent.position.z), palette);
            }
            if (dontSave)
            {
                for (int i = 0; i < houses.Length; i++)
                {
                    Transform group = houses[i].transform.Find(HouseDetails.GroupName);
                    if (group != null)
                    {
                        MarkDontSave(group);
                    }
                }
            }
            Last = c;
            return houses.Length;
        }

        /// <summary>Registers the street surfaces, bridges, steps and furniture under an unmerged root.</summary>
        public static void Collect(Transform root)
        {
            MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer r = renderers[i];
                Material m = r.sharedMaterial;
                if (m == null)
                {
                    continue;
                }
                Transform t = r.transform;
                Bounds b = r.bounds;
                if (UnderNamed(t, "Bridge") && !t.name.Contains("UnderBridge"))
                {
                    bridges.Add(b);
                    avoid.Add(Grow(b, 1f));
                    continue;
                }
                if (UnderNamed(t, "Steps"))
                {
                    avoid.Add(Grow(b, 1.2f));
                    continue;
                }
                if (IsFurniture(t))
                {
                    avoidPoints.Add(new Vector4(b.center.x, b.min.y, b.center.z, 1.6f));
                    continue;
                }
                if (m.name.StartsWith("Water_Canal"))
                {
                    water.Add(b);
                    continue;
                }
                if (!AxisAligned(t) || r.GetComponent<MeshFilter>() == null || r.GetComponent<MeshFilter>().sharedMesh != BuildingKit.CubeMesh)
                {
                    continue;
                }
                string name = m.name;
                // "Plain_...": car parks, the pits and the drag strip. No centre line, no manholes.
                if ((name.StartsWith("Asphalt") || name.StartsWith("BikeLane_Red")) && !t.name.StartsWith("Plain_"))
                {
                    roads.Add(new StreetDetails.Strip { bounds = b, asphalt = name.StartsWith("Asphalt") });
                }
                else if (name.StartsWith("Sidewalk_LightGrey"))
                {
                    walks.Add(new StreetDetails.Strip { bounds = b });
                }
                else if (name.StartsWith("Stone_Quay") && b.size.y > 1f)
                {
                    quays.Add(b);
                }
            }
        }

        /// <summary>Builds the street details from everything registered into a new "City_Details" root.</summary>
        public static Transform BuildStreets(Scene scene, CityPalette palette, bool dontSave)
        {
            Remove(scene);
            GameObject rootObject = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(rootObject, scene);
            Transform root = rootObject.transform;

            IReadOnlyList<Vector3> lamps = LampRegistry.Positions;
            for (int i = 0; i < lamps.Count; i++)
            {
                avoidPoints.Add(new Vector4(lamps[i].x, lamps[i].y, lamps[i].z, 1.5f));
            }

            Coalesce(bridges);
            Counts c = Last;
            c.marks = StreetDetails.RoadMarks(PropKit.Group(root, "LaneMarks"), roads, avoid, palette);
            runs.Clear();
            StreetDetails.FindKerbs(walks, roads, runs);
            c.kerbs = StreetDetails.Kerbs(PropKit.Group(root, "Kerbs"), runs, palette);
            c.furniture = StreetDetails.Furniture(PropKit.Group(root, "Furniture"), runs, avoidPoints, avoid, palette);
            c.ladders = StreetDetails.Ladders(PropKit.Group(root, "Ladders"), quays, water, avoid, avoidPoints, WaterLevel(), palette);
            c.railings = StreetDetails.BridgeRailings(PropKit.Group(root, "Railings"), quays, water, bridges, palette);
            c.cables = StreetDetails.Cables(PropKit.Group(root, "Cables"), lamps, palette);
            Last = c;
            if (dontSave)
            {
                MarkDontSave(root);
            }
            return root;
        }

        /// <summary>Removes the street details root from the scene (house details are rebuilt with their houses).</summary>
        public static void Remove(Scene scene)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i].name == RootName)
                {
                    BuildingKit.DestroyObject(roots[i]);
                }
            }
        }

        /// <summary>Removes the house details under a root (used by the editor's clear menu).</summary>
        public static int RemoveHouseDetails(Transform root)
        {
            CanalHouse[] houses = root.GetComponentsInChildren<CanalHouse>(true);
            int removed = 0;
            for (int i = 0; i < houses.Length; i++)
            {
                Transform group = houses[i].transform.Find(HouseDetails.GroupName);
                if (group != null)
                {
                    BuildingKit.DestroyObject(group.gameObject);
                    removed++;
                }
            }
            return removed;
        }

        /// <summary>Merges overlapping boxes, so every bridge becomes one box instead of one per part.</summary>
        private static void Coalesce(List<Bounds> boxes)
        {
            bool merged = true;
            while (merged)
            {
                merged = false;
                for (int i = 0; i < boxes.Count && !merged; i++)
                {
                    for (int j = boxes.Count - 1; j > i; j--)
                    {
                        Bounds a = boxes[i];
                        a.Expand(0.2f);
                        if (a.Intersects(boxes[j]))
                        {
                            Bounds joined = boxes[i];
                            joined.Encapsulate(boxes[j]);
                            boxes[i] = joined;
                            boxes.RemoveAt(j);
                            merged = true;
                        }
                    }
                }
            }
        }

        private static float WaterLevel()
        {
            float level = -1f;
            for (int i = 0; i < water.Count; i++)
            {
                level = Mathf.Max(level, water[i].max.y);
            }
            return water.Count > 0 ? level : -1f;
        }

        private static bool UnderNamed(Transform t, string part)
        {
            for (Transform p = t; p != null; p = p.parent)
            {
                if (p.name.Contains(part))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsFurniture(Transform t)
        {
            for (Transform p = t; p != null; p = p.parent)
            {
                string n = p.name;
                if (n.StartsWith("Tree") || n.StartsWith("Bench") || n.StartsWith("Bollard") || n.StartsWith("BikeRack") ||
                    n.StartsWith("Sign") || n.StartsWith("TrafficPole") || n.StartsWith("Boat"))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool AxisAligned(Transform t)
        {
            Vector3 up = t.up;
            Vector3 right = t.right;
            return up.y > 0.999f && (Mathf.Abs(right.x) > 0.999f || Mathf.Abs(right.z) > 0.999f);
        }

        private static Bounds Grow(Bounds b, float amount)
        {
            b.Expand(amount * 2f);
            return b;
        }

        private static void MarkDontSave(Transform root)
        {
            root.gameObject.hideFlags = HideFlags.DontSave;
            for (int i = 0; i < root.childCount; i++)
            {
                MarkDontSave(root.GetChild(i));
            }
        }
    }
}
