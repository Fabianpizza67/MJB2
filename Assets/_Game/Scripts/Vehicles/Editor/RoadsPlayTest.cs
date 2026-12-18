using System;
using System.Collections.Generic;
using CityGame.Player;
using CityGame.Vehicles.Screens;
using CityGame.World;
using CityGame.World.Roads;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>
    /// City/Run Roads Play Test: looks at every street, pole, light and ramp in the running world, then really drives a car over every
    /// street in the road graph, both ways over the bridges and the square, and watches for bumps that launch it, places it gets stuck,
    /// crashes and holes. On the way it checks the navigation, the speed limit, the lights and the red light event. Prints
    /// "ROADS PLAYTEST PASS/FAIL" and leaves Play mode.
    /// </summary>
    [InitializeOnLoad]
    public static class RoadsPlayTest
    {
        private const string RunningKey = "CityGame.RoadsPlayTest.Running";
        private const float LaneOffset = 1.5f;
        private const float LegTimeout = 75f;

        /// <summary>Together these go over every street of the graph.</summary>
        private static readonly string[] Legs =
        {
            "gate square_w square_w2 square_e2 square_e t_mid t_east",
            "t_east t_mid square_e square_e2 square_w2 square_w gate",
            "nw n_west n_mid t_mid t_east",
            "t_east t_mid n_mid s_mid p_mid p_east",
            "p_west p_mid s_mid s_west n_west nw",
            "sw s_west s_mid s_east n_east ne",
            "ne n_east s_east se",
            "p_east p_mid p_west",
            "se s_east s_mid n_mid n_east ne",
            "nw n_west s_west sw"
        };

        private static int step;
        private static double stepStart;
        private static int checks;
        private static string failures = string.Empty;
        private static int leg;
        private static readonly List<Vector2> way = new List<Vector2>();
        private static int at;
        private static VehicleEntry car;
        private static double lastMove;
        private static float worstUp;
        private static float worstTilt;
        private static float lowest;
        private static double airborne;
        private static double longestAir;
        private static int redEvents;
        private static int redWanted;
        private static Vector2 watched;
        private static bool arrived;
        private static int plans;
        private static string firstHit = string.Empty;

        static RoadsPlayTest()
        {
            if (SessionState.GetBool(RunningKey, false))
            {
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
        }

        [MenuItem("City/Run Roads Play Test", priority = 105)]
        public static void Run()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("Stop Play mode before running the roads play test.");
                return;
            }
            SessionState.SetBool(RunningKey, true);
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            EditorApplication.isPlaying = true;
        }

        private static float Waited => (float)(EditorApplication.timeSinceStartup - stepStart);
        private static NetworkManager Net => NetworkManager.Singleton;
        private static ulong Me => Net.LocalClientId;

        private static void Next()
        {
            step++;
            stepStart = EditorApplication.timeSinceStartup;
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(RunningKey, false))
            {
                EditorApplication.update -= Tick;
                return;
            }
            if (!EditorApplication.isPlaying)
            {
                return;
            }
            try
            {
                Advance();
            }
            catch (Exception e)
            {
                Check(false, "test threw " + e.GetType().Name + ": " + e.Message + " " + e.StackTrace);
                Finish();
            }
        }

        private static void Advance()
        {
            switch (step)
            {
                case 0:
                    stepStart = EditorApplication.timeSinceStartup;
                    step = 1;
                    break;
                case 1:
                    if (Net != null && Waited > 1f)
                    {
                        Net.StartHost();
                        Next();
                    }
                    break;
                case 2:
                    if (VehicleService.Exists && PlayerRegistry.Get(Me) != null && TrafficLightsView.Instance != null && Waited > 1f)
                    {
                        RoadsCheck.Run(Check);
                        Lights();
                        TrafficEvents.RedLightPassed += OnRed;
                        TakeCar();
                        leg = 0;
                        StartLeg();
                        Next();
                    }
                    else if (Waited > 30f)
                    {
                        Check(false, "host, player and city start");
                        Finish();
                    }
                    break;
                case 3:
                    if (Waited > 1f)
                    {
                        Drive();
                    }
                    break;
            }
        }

        private static void OnRed(long id, int light, double time)
        {
            redEvents++;
            Check(id == car.saved.id && TrafficLights.Cars(TrafficLights.Arms[light], time) == LightColour.Red, "red light: the event names the car, the light and the time (light " + light + ")");
        }

        /// <summary>The bulbs show what the shared clock says, at moments all through the cycle.</summary>
        private static void Lights()
        {
            bool same = true;
            for (float t = 0.25f; t < TrafficLights.Cycle; t += 1f)
            {
                TrafficLightsView.Instance.Show(t, Vector2.zero, 1000f);
                for (int j = 0; j < TrafficLights.Junctions.Length; j++)
                {
                    same &= TrafficLightsView.Instance.Shown(j, false) == (int)TrafficLights.Cars(j, false, t) && TrafficLightsView.Instance.Shown(j, true) == (int)TrafficLights.Cars(j, true, t);
                }
            }
            Check(same, "lights: the bulbs burn as the shared clock says");
        }

        private static void TakeCar()
        {
            int model = VehicleConfigStore.Current.ModelIndex("lindro_sedan");
            car = VehicleService.Current.Create(VehicleService.OwnerIdOf(Me), "123456789", model, 2, new Vector3(-140f, 0.1f, 65.5f), 90f, false);
            PlayerRegistry.Get(Me).GetComponent<PlayerController>().ServerTeleport(car.net.transform.TransformPoint(car.net.Layout.exit[0]), 0f);
            string answer = VehicleService.Current.TryEnter(car.net, Me, 3);
            Check(car.net.Driver == Me, "the car can be driven (" + answer + ")");
        }

        private static void StartLeg()
        {
            string[] names = Legs[leg].Split(' ');
            RoadGraph graph = RoadGraph.City;
            List<Vector2> nodes = new List<Vector2>();
            foreach (string name in names)
            {
                nodes.Add(Array.Find(graph.nodes, n => n.id == name).At);
            }
            way.Clear();
            for (int i = 0; i < nodes.Count; i++)
            {
                // Keep to the right: move every corner to where the right-hand lanes meet.
                Vector2 into = i > 0 ? (nodes[i] - nodes[i - 1]).normalized : (nodes[1] - nodes[0]).normalized;
                Vector2 outOf = i + 1 < nodes.Count ? (nodes[i + 1] - nodes[i]).normalized : into;
                Vector2 a = new Vector2(into.y, -into.x);
                Vector2 b = new Vector2(outOf.y, -outOf.x);
                float lane = names[i].StartsWith("square") ? 0.3f : LaneOffset;
                way.Add(nodes[i] + (a + b) * (lane / Mathf.Max(0.5f, 1f + Vector2.Dot(a, b))));
            }
            at = 1;
            Vector2 d = way[1] - way[0];
            // Not against the wall at the end of a street.
            way[0] += d.normalized * 5f;
            firstHit = string.Empty;
            car.net.ServerPlace(new Vector3(way[0].x, 0.1f, way[0].y), Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg);
            car.saved.damage = VehicleParts.Full();
            car.saved.fuel = car.net.Model.fuel_litres;
            lastMove = EditorApplication.timeSinceStartup;
            stepStart = lastMove;
            worstUp = 0f;
            worstTilt = 0f;
            lowest = 10f;
            longestAir = 0d;
            airborne = 0d;
            watched = way[0];
            arrived = false;
            CarScreenController.Instance.Screen.Navigator.Start(way[0], nodes[nodes.Count - 1], "the end of leg " + (leg + 1));
            plans = CarScreenController.Instance.Screen.Navigator.Plans;
        }

        private static void Drive()
        {
            VehicleState s = car.net.Authority.State;
            Vector2 here = new Vector2(s.position.x, s.position.z);
            float toCorner = Vector2.Distance(here, way[at]);
            bool last = at == way.Count - 1;
            if (toCorner < (last ? 5f : 6f))
            {
                if (last)
                {
                    EndLeg(null);
                    return;
                }
                at++;
                last = at == way.Count - 1;
                toCorner = Vector2.Distance(here, way[at]);
            }
            // Aim at a point a bit ahead on the line to the next corner, like a person does.
            Vector2 from = way[at - 1];
            Vector2 to = way[at];
            float length = Vector2.Distance(from, to);
            float along = Mathf.Clamp01(RoadGraph.Along(from, to, here) + 7f / length);
            Vector2 aim = Vector2.Lerp(from, to, along) - here;
            float off = Mathf.DeltaAngle(s.yaw, Mathf.Atan2(aim.x, aim.y) * Mathf.Rad2Deg);
            float turn = last ? 0f : Vector2.Angle(to - from, way[at + 1] - to);
            float wanted = Mathf.Abs(off) > 20f ? 14f : toCorner < 22f && (turn > 30f || last) ? 14f : 42f;
            VehicleNet.TestSteer = Mathf.Clamp(off / 22f, -1f, 1f);
            VehicleNet.TestThrottle = s.SpeedKmh < wanted ? 0.7f : 0f;
            VehicleNet.TestBrake = s.SpeedKmh > wanted + 4f ? 0.6f : 0f;

            if (firstHit.Length == 0 && VehicleParts.Missing(car.saved.damage) > 0)
            {
                firstHit = " first at " + s.position.ToString("F1") + " after " + Waited.ToString("0.0") + " s";
            }
            double now = EditorApplication.timeSinceStartup;
            if (s.SpeedKmh > 2f)
            {
                lastMove = now;
            }
            worstUp = Mathf.Max(worstUp, s.verticalVelocity);
            worstTilt = Mathf.Max(worstTilt, Mathf.Max(Mathf.Abs(Mathf.DeltaAngle(0f, s.pitch)), Mathf.Abs(Mathf.DeltaAngle(0f, s.roll))));
            lowest = Mathf.Min(lowest, s.position.y);
            airborne = s.grounded ? 0d : airborne + Time.unscaledDeltaTime;
            longestAir = Math.Max(longestAir, airborne);
            int crossed = TrafficLights.Crossed(watched, here);
            redWanted += crossed >= 0 && TrafficLights.Cars(TrafficLights.Arms[crossed], Net.ServerTime.Time) == LightColour.Red ? 1 : 0;
            watched = here;
            arrived |= CarScreenController.Instance.Screen.Navigator.Arrived;
            if (now - lastMove > 4d)
            {
                EndLeg("stuck at " + s.position.ToString("F1"));
            }
            else if (s.position.y < -0.5f)
            {
                EndLeg("fell through the road at " + s.position.ToString("F1"));
            }
            else if (Waited > LegTimeout)
            {
                EndLeg("took too long, at " + s.position.ToString("F1"));
            }
        }

        private static void EndLeg(string problem)
        {
            VehicleNet.TestThrottle = 0f;
            VehicleNet.TestBrake = 1f;
            string numbers = " (" + Waited.ToString("0") + " s, up " + worstUp.ToString("0.0") + " m/s, tilt " + worstTilt.ToString("0") + " degrees, in the air " + longestAir.ToString("0.00") + " s)";
            Check(problem == null, "drive: " + Legs[leg] + numbers + (problem != null ? ": " + problem : string.Empty));
            Check(worstUp < 1.6f && worstTilt < 14f && longestAir < 0.35d && lowest > -0.2f, "bumps: nothing launches the car on leg " + (leg + 1) + numbers);
            Check(VehicleParts.Missing(car.saved.damage) == 0, "walls: nothing is hit on leg " + (leg + 1) + " (" + VehicleParts.ToText(car.saved.damage) + firstHit + ")");
            Check(arrived || CarScreenController.Instance.Screen.Navigator.MetresLeft < 14f,
                "navigation: the route ends there too (" + CarScreenController.Instance.Screen.Navigator.MetresLeft.ToString("0") + " m left, " + (CarScreenController.Instance.Screen.Navigator.Plans - plans) + " new plans)");
            leg++;
            if (leg < Legs.Length)
            {
                StartLeg();
                return;
            }
            Check(redWanted == 0 ? redEvents == 0 : Mathf.Abs(redEvents - redWanted) <= 1, "red light: " + redEvents + " events for " + redWanted + " times through red, and nobody was stopped");
            Finish();
        }

        private static void Check(bool ok, string what)
        {
            checks++;
            if (!ok)
            {
                failures += "\n  FAILED: " + what;
            }
            Debug.Log((ok ? "  ok   " : "  FAIL ") + what);
        }

        private static void Finish()
        {
            VehicleNet.TestThrottle = float.NaN;
            VehicleNet.TestBrake = 0f;
            VehicleNet.TestSteer = 0f;
            TrafficEvents.RedLightPassed -= OnRed;
            SessionState.SetBool(RunningKey, false);
            EditorApplication.update -= Tick;
            Debug.Log(failures.Length == 0 ? "ROADS PLAYTEST PASS (" + checks + " checks)" : "ROADS PLAYTEST FAIL (" + checks + " checks)" + failures);
            EditorApplication.isPlaying = false;
        }
    }
}
