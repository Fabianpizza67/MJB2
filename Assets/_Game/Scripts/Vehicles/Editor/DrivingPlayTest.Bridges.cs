using System.Collections.Generic;
using CityGame.Player;
using CityGame.World;
using UnityEditor;
using UnityEngine;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>Every bridge, walked and driven in both directions; on the way there the first car also stops on the slope and on the top.</summary>
    public static partial class DrivingPlayTest
    {
        private static readonly string[] Cars = { "lindro_sedan", "velcore_fulmine", "corvane_halden" };
        private const float RunUp = 4.5f;

        private static readonly List<BridgeSpot> spots = new List<BridgeSpot>();
        private static int trip;
        private static bool onTheWay;
        private static int rider;
        private static float most;
        private static float aside;
        private static float lastZ;
        private static float lastSpeed;
        private static float hardest;
        private static string joltAt;
        private static double lastMoved;
        private static int stops;
        private static double stopUntil;
        private static Vector3 stoodAt;
        private static float crept;

        private static void StartBridges()
        {
            spots.Clear();
            spots.Add(new BridgeSpot("MainRoadBridge", 0f, 0f, BridgeType.Road));
            spots.Add(new BridgeSpot("MainBikeBridge", 40f, 0f, BridgeType.Bike));
            spots.AddRange(MapLayout.NewBridges);
            trip = 0;
            onTheWay = false;
            rider = -1;
        }

        /// <summary>One trip after another: walker, sedan, supercar; north and south over every bridge. False when all are done.</summary>
        private static bool Bridges()
        {
            int who = trip / (spots.Count * 2);
            if (who > Cars.Length)
            {
                return false;
            }
            BridgeSpot bridge = spots[trip / 2 % spots.Count];
            float way = trip % 2 == 0 ? 1f : -1f;
            float from = Room(bridge, -way, who);
            float far = Room(bridge, way, who);
            float height = from < MapLayout.QuayEdge ? BridgeKit.ArchHeight(from) : MapLayout.SidewalkTop;
            Vector3 start = new Vector3(bridge.x, height + 0.05f, bridge.canalZ - way * from);
            float yaw = way > 0f ? 0f : 180f;
            if (!onTheWay)
            {
                Begin(who, start, yaw);
                return true;
            }
            string name = (who == 0 ? "on foot" : Cars[who - 1]) + " over " + bridge.name + (way > 0f ? " to the north" : " to the south");
            Vector3 here = who == 0 ? Player.transform.position : State.position;
            float along = (here.z - bridge.canalZ) * way;
            aside = Mathf.Max(aside, Mathf.Abs(here.x - bridge.x));
            if (who == 0)
            {
                // TestMove goes where the camera looks, so turn it to the bridge.
                float turn = Mathf.DeltaAngle(Camera.main.transform.eulerAngles.y, yaw) * Mathf.Deg2Rad;
                PlayerController.TestMove = new Vector2(Mathf.Sin(turn), Mathf.Cos(turn));
                most = Mathf.Max(most, here.y);
                if (Waited < 2f || Mathf.Abs(here.z - lastZ) > 0.01f)
                {
                    lastMoved = EditorApplication.timeSinceStartup;
                }
                lastZ = here.z;
            }
            else
            {
                Steer(bridge, way, along, name);
            }
            double now = EditorApplication.timeSinceStartup;
            bool there = along > far - 0.4f;
            if (there || Waited > 25f || now - lastMoved > 3d || here.y < -0.6f)
            {
                string numbers = " (" + Waited.ToString("0.0") + " s, tilt " + most.ToString("0") + " deg, " + aside.ToString("0.00") + " m off the middle, hardest jolt " + hardest.ToString("0.0") + " m/s)";
                Check(there, "bridge: " + name + numbers + (there ? string.Empty : ": stopped at " + here.ToString("F2") + InTheWay(here, way)));
                if (who > 0)
                {
                    Check(VehicleParts.Missing(car.saved.damage) == 0 && !State.tumbling && hardest < 1.2f && crept < 0.03f,
                        "bridge: " + name + " without damage, a bump or rolling back" + numbers + ", crept " + crept.ToString("0.000") + " m" + joltAt);
                }
                onTheWay = false;
                trip++;
            }
            return true;
        }

        /// <summary>
        /// How far from the middle a trip starts or ends. The welcome desk of the town hall stands right behind the north end of its bridge:
        /// people walk around it, a car can only drive up to it and back.
        /// </summary>
        private static float Room(BridgeSpot bridge, float side, int who)
        {
            bool desk = bridge.name == "NorthBikeBridge_TownHall" && side > 0f;
            return !desk ? MapLayout.QuayEdge + RunUp : who == 0 ? MapLayout.QuayEdge + 0.35f : 2.8f;
        }

        /// <summary>What stands in front, for the report.</summary>
        private static string InTheWay(Vector3 here, float way)
        {
            string names = string.Empty;
            foreach (Collider c in Physics.OverlapBox(here + new Vector3(0f, 0.8f, way * 2f), new Vector3(0.9f, 0.55f, 1.5f)))
            {
                names += ", " + (c.transform.parent != null ? c.transform.parent.name + "/" : string.Empty) + c.name + " " + c.bounds.min.ToString("F2") + c.bounds.max.ToString("F2");
            }
            return names;
        }

        private static void Begin(int who, Vector3 start, float yaw)
        {
            if (who != rider)
            {
                rider = who;
                if (who > 0)
                {
                    PlayerController.TestMove = Vector2.zero;
                    if (car != null && car.net.Seats.Count > 0)
                    {
                        Service.TryExit(car.net, Me, true);
                    }
                    Service.Remove(car);
                    car = Make(Cars[who - 1]);
                    Enter(start, yaw, 3);
                }
            }
            if (who == 0)
            {
                Player.ServerTeleport(start, yaw);
                lastZ = start.z;
            }
            else
            {
                car.net.ServerPlace(start, yaw);
                car.saved.damage = VehicleParts.Full();
                VehicleNet.TestThrottle = 0f;
            }
            most = 0f;
            aside = 0f;
            hardest = 0f;
            joltAt = string.Empty;
            lastSpeed = 0f;
            crept = 0f;
            stops = who == 1 ? 0 : 2;
            stopUntil = 0d;
            onTheWay = true;
            stepStart = EditorApplication.timeSinceStartup;
            lastMoved = stepStart;
        }

        private static void Steer(BridgeSpot bridge, float way, float along, string name)
        {
            VehicleState s = State;
            float heading = way > 0f ? 0f : 180f;
            float off = Mathf.DeltaAngle(s.yaw, Mathf.Atan2(bridge.x - s.position.x, way * 6f) * Mathf.Rad2Deg);
            VehicleNet.TestSteer = Mathf.Clamp(off / 22f, -1f, 1f);
            double now = EditorApplication.timeSinceStartup;
            float speed = s.velocity.magnitude;
            if (stops < 2 && along > (stops == 0 ? -2.4f : 0f))
            {
                if (stopUntil == 0d)
                {
                    stopUntil = now + 2d;
                }
                VehicleNet.TestThrottle = 0f;
                VehicleNet.TestBrake = 1f;
                if (now < stopUntil - 1d)
                {
                    stoodAt = s.position;
                }
                crept = Mathf.Max(crept, (s.position - stoodAt).magnitude * (now < stopUntil - 1d ? 0f : 1f));
                lastMoved = now;
                lastSpeed = speed;
                if (now > stopUntil)
                {
                    stopUntil = 0d;
                    stops++;
                }
                return;
            }
            VehicleNet.TestBrake = 0f;
            VehicleNet.TestThrottle = speed * 3.6f < (rider == 1 ? 18f : 30f) ? 0.6f : 0f;
            // A wheel or the nose that catches on an edge shows as speed lost in one frame.
            if (lastSpeed - speed > hardest)
            {
                hardest = lastSpeed - speed;
                joltAt = hardest > 1.2f ? " at " + s.position.ToString("F2") + InTheWay(s.position, way) : string.Empty;
            }
            lastSpeed = speed;
            most = Mathf.Max(most, Mathf.Max(Mathf.Abs(Mathf.DeltaAngle(0f, s.pitch)), Mathf.Abs(Mathf.DeltaAngle(0f, s.roll))));
            if (speed > 0.5f || Waited < 2f)
            {
                lastMoved = now;
            }
            if (Mathf.Abs(Mathf.DeltaAngle(s.yaw, heading)) > 60f)
            {
                lastMoved = 0d;
            }
        }
    }
}
