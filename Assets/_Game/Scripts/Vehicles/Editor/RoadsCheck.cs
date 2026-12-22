using System;
using System.Collections.Generic;
using CityGame.World;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>
    /// Looks at the built world with rays: every street of the road graph over its driving width (holes, steps, slopes, things in the way),
    /// the lane markings, the ramps, every pole of the signs and lights, and the test pad, which has to stay out of all this.
    /// </summary>
    public static class RoadsCheck
    {
        private const float Ahead = 0.25f;
        private const string Square = "Stadhuisplein";
        private const float HighestStep = 0.07f;
        private static readonly RaycastHit[] Hits = new RaycastHit[24];

        public static void Run(Action<bool, string> check)
        {
            Physics.SyncTransforms();
            Streets(check);
            Poles(check);
            Plan(check);
        }

        private static void Streets(Action<bool, string> check)
        {
            RoadGraph graph = RoadGraph.City;
            List<string> problems = new List<string>();
            int samples = 0;
            foreach (RoadEdge edge in graph.edges)
            {
                Vector2 a = graph.nodes[edge.a].At;
                Vector2 d = (graph.nodes[edge.b].At - a) / edge.length;
                Vector2 side = new Vector2(d.y, -d.x);
                // Beside the fountain there is room for one car at a time.
                float offset = edge.street == Square ? 0.4f : 1.8f;
                for (int lane = -1; lane <= 1; lane++)
                {
                    float before = float.NaN;
                    for (float s = 0f; s <= edge.length; s += Ahead)
                    {
                        Vector2 p = a + d * s + side * (lane * offset);
                        samples++;
                        float y = Ground(p.x, p.y, 3f, null);
                        if (float.IsNegativeInfinity(y) || y < -0.3f)
                        {
                            Add(problems, "hole", edge, p);
                            before = float.NaN;
                            continue;
                        }
                        if (Mathf.Abs(y - before) > HighestStep)
                        {
                            Add(problems, "step of " + (y - before).ToString("0.00"), edge, p);
                        }
                        before = y;
                        if (Blocked(new Vector3(p.x, y + 0.9f, p.y), new Vector3(0.9f, 0.6f, 0.2f), out string what))
                        {
                            Add(problems, what + " in the way", edge, p);
                        }
                    }
                }
            }
            check(problems.Count == 0, "streets: no holes, high steps or things in the way over " + samples + " points" + List(problems));
        }

        private static void Add(List<string> problems, string what, RoadEdge edge, Vector2 at)
        {
            string text = what + " on " + edge.street + " near " + Mathf.Round(at.x / 4f) * 4f + ", " + Mathf.Round(at.y / 4f) * 4f;
            if (!problems.Contains(text))
            {
                problems.Add(text);
            }
        }

        private static string List(List<string> problems)
        {
            return problems.Count == 0 ? string.Empty : ":\n    " + string.Join("\n    ", problems.GetRange(0, Mathf.Min(problems.Count, 20)));
        }

        private static bool Blocked(Vector3 centre, Vector3 half, out string what)
        {
            foreach (Collider c in Physics.OverlapBox(centre, half, Quaternion.identity, VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore))
            {
                if (!(c is CharacterController) && c.GetComponentInParent<VehicleNet>() == null && c.GetComponentInParent<Player.PlayerController>() == null)
                {
                    what = c.transform.parent != null ? c.transform.parent.name + "/" + c.name : c.name;
                    return true;
                }
            }
            what = null;
            return false;
        }

        /// <summary>The highest ground under a point, without the things whose parent has the given name.</summary>
        private static float Ground(float x, float z, float from, string without)
        {
            int n = Physics.RaycastNonAlloc(new Vector3(x, from, z), Vector3.down, Hits, from + 4f, VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            for (int i = 0; i < n; i++)
            {
                Transform parent = Hits[i].collider.transform.parent;
                if ((without == null || parent == null || parent.name != without) && Hits[i].collider.GetComponentInParent<VehicleNet>() == null && !(Hits[i].collider is CharacterController))
                {
                    best = Mathf.Max(best, Hits[i].point.y);
                }
            }
            return best;
        }

        private static void Poles(Action<bool, string> check)
        {
            List<string> problems = new List<string>();
            RoadSignPlan plan = RoadSignPlan.Load();
            foreach (SignPole pole in plan.poles)
            {
                Pole(problems, "sign " + string.Join("+", pole.signs), new Vector3(pole.x, pole.y, pole.z), "SignPole");
            }
            foreach (LightArm arm in TrafficLights.Arms)
            {
                if (!arm.open)
                {
                    continue;
                }
                Pole(problems, "light " + arm.id, TrafficLightsPart.Pole(arm, 1f), "TrafficPole");
                Pole(problems, "light " + arm.id, TrafficLightsPart.Pole(arm, -1f), "TrafficPole");
            }
            check(problems.Count == 0, "poles: " + (plan.poles.Length + TrafficLights.Arms.Length * 2) + " stand on the pavement, free of walls, trees and the road" + List(problems));
        }

        private static void Pole(List<string> problems, string what, Vector3 foot, string own)
        {
            string place = what + " at " + foot.x.ToString("0.0") + ", " + foot.z.ToString("0.0");
            float ground = Ground(foot.x, foot.z, 7f, own);
            if (Mathf.Abs(ground - foot.y) > 0.03f)
            {
                problems.Add(place + ": the ground is at " + ground.ToString("0.00"));
            }
            foreach (Collider c in Physics.OverlapSphere(foot + Vector3.up * 1.2f, 0.3f, VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore))
            {
                if (!(c is CharacterController) && (c.transform.parent == null || c.transform.parent.name != own))
                {
                    problems.Add(place + ": inside " + c.name);
                }
            }
            RoadSpot road = RoadGraph.City.Nearest(new Vector2(foot.x, foot.z));
            if (road.distance < 3.1f)
            {
                problems.Add(place + ": " + road.distance.ToString("0.0") + " m from the middle of " + RoadGraph.City.edges[road.edge].street);
            }
        }

        private static void Plan(Action<bool, string> check)
        {
            List<string> far = new List<string>();
            foreach (RoadPlace place in RoadGraph.City.places)
            {
                if (RoadGraph.City.Nearest(place.At).distance > 4f)
                {
                    far.Add(place.name);
                }
            }
            check(far.Count == 0, "places: every destination is beside a street" + List(far));
            int marks = 0;
            foreach (MeshRenderer r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                marks += r.enabled && r.sharedMaterial != null && r.sharedMaterial.name.StartsWith("Road_Paint") ? 1 : 0;
            }
            check(marks > 0, "markings: the lane marks, stop lines and crossings are drawn (" + marks + " meshes)");
            float padZ = VehicleTestAreaLayout.World(Vector3.zero).z;
            bool clear = SpeedZones.City.LimitAt(0f, padZ) == SpeedZones.None;
            foreach (RoadNode node in RoadGraph.City.nodes)
            {
                clear &= MapLayout.InPlayArea(new Vector3(node.x, 0f, node.z)) || node.x == MapLayout.MainEastX;
            }
            foreach (SignPole pole in RoadSignPlan.Load().poles)
            {
                clear &= MapLayout.InPlayArea(new Vector3(pole.x, 0f, pole.z));
            }
            check(clear && VehicleTestArea.Built, "test pad: built as before, no roads, signs or limits of the city on it");
        }
    }
}
