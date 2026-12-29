using System.Collections.Generic;
using System.Text;
using CityGame.Core.EditorTools;
using CityGame.World;
using CityGame.World.Expansion;
using UnityEngine;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>
    /// Every car model over every foot bridge in both directions, slowly, at a normal speed and braking on the way up: the real driving code
    /// against the real colliders of the city. The front and rear wheels must always stand on the deck; a wheel that loses it lets the nose drop
    /// through the bridge.
    /// </summary>
    public static class SelfTestsBridges
    {
        /// <summary>Handling levels: the easiest, the usual one and the simulation.</summary>
        private static readonly int[] Levels = { 1, 3, 5 };
        private const float RunUp = 6.5f;
        private static readonly string[] Styles = { "slow", "normal", "braking", "fast", "full throttle", "full throttle at 20 fps" };

        private struct Trip
        {
            public bool arrived;
            public float deepest;
            public float jolt;
            /// <summary>Steps in which a wheel on the bridge found no ground.</summary>
            public int lost;
            /// <summary>How far the underside of the nose or the tail went into the deck.</summary>
            public float nose;
            public Vector3 end;
        }

        public static void Run()
        {
            CityExpansion expansion = Object.FindAnyObjectByType<CityExpansion>();
            if (expansion != null && expansion.Generated == null)
            {
                expansion.Build(true);
            }
            Physics.SyncTransforms();
            List<BridgeSpot> bridges = new List<BridgeSpot> { new BridgeSpot("MainBikeBridge", 40f, 0f, BridgeType.Bike) };
            for (int i = 0; i < MapLayout.NewBridges.Length; i++)
            {
                if (MapLayout.NewBridges[i].type == BridgeType.Bike)
                {
                    bridges.Add(MapLayout.NewBridges[i]);
                }
            }
            GameObject body = new GameObject("BridgeTestCar") { hideFlags = HideFlags.DontSave };
            try
            {
                BoxCollider box = body.AddComponent<BoxCollider>();
                for (int model = 0; model < VehicleConfigStore.Current.models.Length; model++)
                {
                    if (VehicleConfigStore.Current.models[model].IsTrailer || VehicleConfigStore.Current.models[model].kind == "lifter")
                    {
                        // A trailer never drives by itself, and a forklift stays on the quay.
                        continue;
                    }
                    Model(model, bridges, box);
                }
            }
            finally
            {
                Object.DestroyImmediate(body);
            }
        }

        private static void Model(int model, List<BridgeSpot> bridges, BoxCollider box)
        {
            StringBuilder wrong = new StringBuilder();
            float deepest = 0f;
            float jolt = 0f;
            float nose = 0f;
            int lost = 0;
            int trips = 0;
            for (int i = 0; i < bridges.Count; i++)
            {
                for (int way = -1; way <= 1; way += 2)
                {
                    for (int n = 0; n < Styles.Length * Levels.Length; n++)
                    {
                        int style = n % Styles.Length;
                        int level = Levels[n / Styles.Length];
                        Trip trip = Drive(model, bridges[i], way, style, level, box);
                        trips++;
                        deepest = Mathf.Max(deepest, trip.deepest);
                        jolt = Mathf.Max(jolt, trip.jolt);
                        nose = Mathf.Max(nose, trip.nose);
                        lost += trip.lost;
                        if (!trip.arrived || trip.lost > 0 || trip.deepest > 0.3f || trip.jolt > 1.2f)
                        {
                            wrong.Append("\n     ").Append(bridges[i].name).Append(way > 0 ? " north" : " south").Append(' ').Append(Styles[style]).Append(", level ").Append(level)
                                .Append(trip.arrived ? string.Empty : " did not arrive, stood at " + trip.end.ToString("F2")).Append(", wheel ").Append(trip.deepest.ToString("0.00")).Append(" m under the deck, jolt ")
                                .Append(trip.jolt.ToString("0.0")).Append(", no ground under a wheel ").Append(trip.lost).Append(" times");
                        }
                    }
                }
            }
            SelfTests.Check(wrong.Length == 0, VehicleConfigStore.Current.models[model].id + " crosses all " + bridges.Count + " foot bridges (" + trips + " trips, wheels at most " +
                deepest.ToString("0.000") + " m under the deck, hardest jolt " + jolt.ToString("0.00") + " m/s, wheel without ground " + lost + " times, nose or tail " + nose.ToString("0.00") + " m into the deck)" + wrong);
        }

        /// <summary>The town hall's own bridge ends at the building's desk; cars cannot leave it on that side.</summary>
        private static float Room(BridgeSpot bridge, int side)
        {
            return bridge.name == "NorthBikeBridge_TownHall" && side > 0 ? 2.6f : MapLayout.QuayEdge + RunUp;
        }

        private static Trip Drive(int model, BridgeSpot bridge, int way, int style, int level, BoxCollider box)
        {
            VehicleTuning tuning = VehicleConfigStore.Tuning(model, level);
            box.center = new Vector3(0f, tuning.BoxCentreY, 0f);
            box.size = tuning.BoxHalf * 2f;
            VehicleSimulator sim = new VehicleSimulator(tuning, new VehiclePhysicsWorld(box));
            float from = Room(bridge, -way);
            float to = Room(bridge, way);
            float height = from < MapLayout.QuayEdge ? BridgeKit.ArchHeight(from) : MapLayout.SidewalkTop;
            VehicleState s = VehicleState.InDrive(new Vector3(bridge.x, height + 0.05f, bridge.canalZ - way * from), way > 0 ? 0f : 180f);
            float target = (style == 1 ? 25f : style == 3 ? 40f : style >= 4 ? 80f : 12f) / 3.6f;
            float step = style == 5 ? 1f / 20f : 1f / 60f;
            Trip trip = new Trip();
            float last = 0f;
            int braked = 0;
            for (int i = 0; i * step < 30f; i++)
            {
                float along = (s.position.z - bridge.canalZ) * way;
                if (along > to - 0.4f)
                {
                    trip.arrived = true;
                    break;
                }
                // Braking halfway up: the nose dips while the front wheels are at their highest.
                bool brake = style == 2 && along > -3.6f && braked * step < 1f;
                braked += brake ? 1 : 0;
                float speed = s.velocity.magnitude;
                float off = Mathf.DeltaAngle(s.yaw, Mathf.Atan2(bridge.x - s.position.x, way * 6f) * Mathf.Rad2Deg);
                VehicleCommand c = new VehicleCommand((uint)i + 1u, step, !brake && speed < target ? style >= 4 ? 1f : 0.6f : 0f, brake ? 1f : 0f, Mathf.Clamp(off / 22f, -1f, 1f), false);
                s = sim.Step(s, c);
                speed = s.velocity.magnitude;
                if (!brake)
                {
                    trip.jolt = Mathf.Max(trip.jolt, last - speed);
                }
                last = speed;
                if (i * step > 0.5f)
                {
                    bool over = Mathf.Abs(s.position.z - bridge.canalZ) < MapLayout.QuayEdge - 1f;
                    for (int w = 0; w < 4 && over && s.grounded; w++)
                    {
                        trip.lost += sim.SurfaceUnder(w) < 0 ? 1 : 0;
                    }
                    trip.nose = Mathf.Max(trip.nose, NoseIn(s, model, bridge));
                    trip.deepest = Mathf.Max(trip.deepest, Under(s, tuning, bridge));
                }
            }
            trip.end = s.position;
            return trip;
        }

        /// <summary>How far the lowest wheel is under the arch of the bridge.</summary>
        private static float Under(in VehicleState s, VehicleTuning t, BridgeSpot bridge)
        {
            float deepest = 0f;
            for (int axle = 0; axle < 2; axle++)
            {
                Vector3 wheel = s.position + s.Rotation * new Vector3(0f, 0f, axle == 0 ? t.a : -t.b);
                float dz = wheel.z - bridge.canalZ;
                if (Mathf.Abs(dz) < MapLayout.QuayEdge)
                {
                    deepest = Mathf.Max(deepest, BridgeKit.ArchHeight(dz) - wheel.y);
                }
            }
            return deepest;
        }

        private static float NoseIn(in VehicleState s, int model, BridgeSpot bridge)
        {
            VehicleModelConfig m = VehicleConfigStore.Current.models[model];
            VehicleStyle style = VehicleStyle.For(m, new VehicleLayout(m));
            float deepest = 0f;
            for (int end = -1; end <= 1; end += 2)
            {
                Vector3 p = s.position + s.Rotation * new Vector3(0f, style.bottomY, end * (style.halfLength - 0.05f));
                float dz = p.z - bridge.canalZ;
                if (Mathf.Abs(dz) < MapLayout.QuayEdge)
                {
                    deepest = Mathf.Max(deepest, BridgeKit.ArchHeight(dz) - p.y);
                }
            }
            return deepest;
        }
    }
}
