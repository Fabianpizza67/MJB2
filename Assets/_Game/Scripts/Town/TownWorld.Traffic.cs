using System.Collections.Generic;
using CityGame.Rides;
using CityGame.Transit;
using CityGame.Vehicles;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Town
{
    /// <summary>Cars and bikes on the lanes: how fast, where to, and through the bends. TownWorld.Look.cs: what they stop for.</summary>
    public sealed partial class TownWorld
    {
        private const float Braking = 3.2f;
        private const float Pushing = 2.1f;
        private const float BendCar = 5.4f;
        private const float BendBike = 3.4f;
        private const float BikeLaneOffset = 4f;
        private const float BikeRoadOffset = 2.45f;

        private readonly List<TownMover> movers = new List<TownMover>(64);
        private readonly List<Bikes.BikeEntry> ridden = new List<Bikes.BikeEntry>();
        private readonly Dictionary<int, TownAgent> bodies = new Dictionary<int, TownAgent>();
        private bool[] openRoads;

        private void MakeRoads()
        {
            RoadGraph g = RoadGraph.City;
            openRoads = new bool[g.edges.Length];
            for (int i = 0; i < g.edges.Length; i++)
            {
                openRoads[i] = IsRoad(g, i);
            }
            roads = new TownRoads(g, i => TownRoads.CarOffset, i => openRoads[i]);
            lanes = new TownRoads(g, i => HasBikeLane(g, i) ? BikeLaneOffset : BikeRoadOffset, i => openRoads[i]);
        }

        /// <summary>Asphalt all along and nothing built on it: squares and alleys are not for cars.</summary>
        private static bool IsRoad(RoadGraph g, int edge)
        {
            RoadEdge e = g.edges[edge];
            bool bridge = e.street.EndsWith("brug", System.StringComparison.Ordinal);
            Vector2 a = g.nodes[e.a].At;
            Vector2 b = g.nodes[e.b].At;
            Vector2 along = (b - a) / e.length;
            Vector2 right = new Vector2(along.y, -along.x);
            Quaternion turn = Quaternion.LookRotation(new Vector3(along.x, 0f, along.y));
            int wrong = 0;
            int looked = 0;
            for (float d = Mathf.Min(8f, e.length * 0.3f); d < e.length - Mathf.Min(8f, e.length * 0.3f); d += 4f)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    looked++;
                    Vector2 p = a + along * d + right * (side * TownRoads.CarOffset);
                    if (!StandSpots.Floor(new Vector3(p.x, 2.2f, p.y), 1f, 3.4f, out float y) || !bridge && y > 0.1f
                        || Physics.CheckBox(new Vector3(p.x, y + 1.2f, p.y), new Vector3(0.95f, 0.7f, 2f), turn, VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore))
                    {
                        wrong++;
                    }
                }
            }
            return wrong == 0 || wrong * 12 < looked;
        }

        private static bool HasBikeLane(RoadGraph g, int edge)
        {
            RoadEdge e = g.edges[edge];
            Vector2 a = g.nodes[e.a].At;
            Vector2 b = g.nodes[e.b].At;
            Vector2 along = (b - a) / e.length;
            Vector2 right = new Vector2(along.y, -along.x);
            int good = 0;
            for (int i = 1; i <= 3; i++)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector2 p = Vector2.Lerp(a, b, i * 0.25f) + right * (side * BikeLaneOffset);
                    good += StandSpots.Floor(new Vector3(p.x, 0.5f, p.y), 0.8f, 1.2f, out float y) && y < 0.07f && y > -0.01f && Physics.Raycast(new Vector3(p.x, 0.6f, p.y), Vector3.down, out RaycastHit hit, 1f)
                        && hit.collider.name.IndexOf("Bike", System.StringComparison.Ordinal) >= 0 ? 1 : 0;
                }
            }
            return good >= 5;
        }

        // ---------------------------------------------------------------- coming and going

        private int AddTraffic(in TownWatcher w)
        {
            bool bike = Chance(0.3f);
            TownRoads net = bike ? lanes : roads;
            if (net.all.Count == 0)
            {
                return 0;
            }
            for (int tries = 0; tries < 12; tries++)
            {
                int lane = net.all[random.Next(net.all.Count)];
                float s = Rand(0.15f, 0.95f) * net.lanes[lane].length;
                Vector2 p = net.lanes[lane].At(s);
                Vector3 at = new Vector3(p.x, 0f, p.y);
                float far = Flat(at, w.at);
                float to = bike ? 170f : CarsTo;
                if (far < CarsFrom * CarsFrom || far > to * to || !Hidden(at, false) || Crowded(at, 12f))
                {
                    continue;
                }
                return AddVehicle(bike ? TownKind.Bike : PatrolWanted() && PoliceMayAppear(at) ? TownKind.PoliceCar : TownKind.Car, net, lane, s) != null ? 1 : 0;
            }
            return 0;
        }

        private bool Crowded(Vector3 at, float metres)
        {
            for (int i = 0; i < agents.Count; i++)
            {
                if (agents[i].drive != null && Flat(agents[i].now.at, at) < metres * metres)
                {
                    return true;
                }
            }
            for (int i = 0; i < movers.Count; i++)
            {
                if (Flat(movers[i].at, at) < metres * metres)
                {
                    return true;
                }
            }
            return Physics.CheckBox(at + Vector3.up * 1.3f, new Vector3(1.3f, 0.7f, 1.3f), Quaternion.identity, VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore);
        }

        private TownAgent AddVehicle(TownKind kind, TownRoads net, int lane, float s)
        {
            Vector2 p = net.lanes[lane].At(s);
            TownAgent a = Make(kind, new Vector3(p.x, 0.02f, p.y), 0f);
            if (a == null)
            {
                return null;
            }
            DriveBrain b = new DriveBrain
            {
                net = net, on = net.lanes[lane], s = s, eager = Rand(0.86f, 1.04f), nextSlip = Clock() + Rand(20f, 120f), bike = kind == TownKind.Bike, lookIn = Rand(0f, 0.2f)
            };
            a.drive = b;
            if (b.bike)
            {
                a.look.variant = (byte)random.Next(Bikes.BikeSpec.All.Length - 1);
                a.look.paint = (byte)random.Next(8);
                b.length = 1.8f;
                b.width = 0.6f;
                b.height = 1.7f;
                b.frontOver = 0.35f;
                b.wheelbase = 1.1f;
            }
            else
            {
                int model = kind == TownKind.PoliceCar ? VehicleConfigStore.Current.ModelIndex(Life.LifeWorld.PoliceModel) : OrdinaryModel();
                VehicleModelConfig config = VehicleConfigStore.Current.Model(model);
                a.look.variant = (byte)model;
                a.look.paint = (byte)random.Next(VehiclePaints.Count);
                bool van = kind == TownKind.Ambulance;
                b.length = van ? 5.6f : config.length;
                b.width = van ? 2f : config.width;
                b.height = van ? 2.5f : config.height;
                b.wheelbase = van ? 3.5f : config.wheelbase;
                b.frontOver = (b.length - b.wheelbase) * 0.5f;
            }
            Choose(b);
            b.speed = Mathf.Min(6f, Limit(b, a));
            MakeBody(a, b);
            Pose(a, b, 1f);
            return a;
        }

        /// <summary>Mostly cheap and middle cars and vans, now and then a dear one. Never a loose trailer or anything else that does not drive about alone.</summary>
        public int OrdinaryModel()
        {
            VehicleConfig config = VehicleConfigStore.Current;
            for (int tries = 0; tries < 20; tries++)
            {
                int i = random.Next(config.models.Length);
                VehicleTier tier = config.models[i].Tier;
                if (config.models[i].InTraffic && Chance(tier == VehicleTier.Super ? 0.04f : tier == VehicleTier.Top ? 0.3f : 1f))
                {
                    return i;
                }
            }
            return Mathf.Max(0, System.Array.FindIndex(config.models, m => m.InTraffic));
        }

        private void MakeBody(TownAgent a, DriveBrain b)
        {
            if (b.bike || !Application.isPlaying)
            {
                return;
            }
            GameObject go = new GameObject("TownVehicle");
            Object.DontDestroyOnLoad(go);
            Rigidbody rigid = go.AddComponent<Rigidbody>();
            rigid.isKinematic = true;
            b.body = go.AddComponent<BoxCollider>();
            b.body.center = new Vector3(0f, VehicleTuning.Clearance + (b.height - VehicleTuning.Clearance) * 0.5f, 0f);
            b.body.size = new Vector3(b.width - 0.04f, b.height - VehicleTuning.Clearance, b.length - 0.04f);
            VehiclePhysicsWorld.RegisterVehicle(b.body, 0);
            bodies[b.body.GetInstanceID()] = a;
        }

        private void EndDrive(DriveBrain b)
        {
            b.holds = null;
            if (b.body != null)
            {
                bodies.Remove(b.body.GetInstanceID());
                VehiclePhysicsWorld.UnregisterVehicle(b.body);
                Object.Destroy(b.body.gameObject);
                b.body = null;
            }
        }

        // ---------------------------------------------------------------- the way

        /// <summary>Which way after this lane: any, or the shortest to where it has to be.</summary>
        private void Choose(DriveBrain b)
        {
            int lane = b.on.lane;
            int n = b.net.Choices(lane);
            int to = b.net.Next(lane, n > 0 ? random.Next(n) : 0);
            if (b.plan != null)
            {
                float best = float.PositiveInfinity;
                for (int i = 0; i < n; i++)
                {
                    int option = b.net.Next(lane, i);
                    float metres = option == b.goalLane ? 0f : b.net.lanes[option].length + b.plan[option];
                    if (metres < best)
                    {
                        best = metres;
                        to = option;
                    }
                }
            }
            b.next = to >= 0 ? b.net.Bend(lane, to) : null;
        }

        /// <summary>Sends a vehicle to a place: it takes the shortest way over the lanes.</summary>
        private void SendTo(TownAgent a, Vector3 goal, bool urgent)
        {
            DriveBrain b = a.drive;
            int lane = b.net.Nearest(new Vector2(goal.x, goal.z), out float s, out _);
            b.plan = b.plan ?? b.net.NewPlan();
            b.net.Plan(lane, b.plan);
            b.goalLane = lane;
            b.goalS = Mathf.Clamp(s, 1f, b.net.lanes[lane].length - 0.5f);
            b.arrived = false;
            b.urgent = urgent;
            b.standsUntil = 0d;
            a.busy = true;
            if (b.on.lane >= 0 && b.holds == null)
            {
                Choose(b);
            }
        }

        private void Wander(TownAgent a)
        {
            a.drive.plan = null;
            a.drive.goalLane = -1;
            a.drive.arrived = false;
            a.drive.urgent = false;
            a.drive.quiet = false;
            a.drive.standsUntil = 0d;
            a.busy = false;
        }

        private static float Limit(DriveBrain b, TownAgent a)
        {
            if (b.bike)
            {
                return Bikes.BikeSpec.All[Mathf.Min(a.look.variant, Bikes.BikeSpec.All.Length - 1)].ride.topSpeed * 0.78f * b.eager;
            }
            int kmh = SpeedZones.City.LimitAt(a.now.at.x, a.now.at.z);
            float allowed = (kmh > 0 ? kmh : 50) / 3.6f;
            return b.urgent ? Mathf.Max(allowed * 1.35f, 16f) : allowed * b.eager + (b.slip == DriveSlip.Speeds ? 5f : 0f);
        }

        private void Drive(TownAgent a, DriveBrain b, float dt, double now)
        {
            if (b.on.lane >= 0 && b.next == null)
            {
                Choose(b);
            }
            Slip(b, now);
            if ((b.lookIn -= dt) <= 0f)
            {
                b.lookIn = 0.2f;
                Look(a, b, now);
            }
            float left = b.on.length - b.s;
            float top = Limit(b, a);
            float bend = b.bike ? BendBike : BendCar * (b.urgent ? 1.25f : 1f);
            if (b.on.lane < 0 && Mathf.Abs(b.on.turn) > 25f)
            {
                top = Mathf.Min(top, bend);
            }
            else if (b.on.lane >= 0 && b.next != null && Mathf.Abs(b.next.turn) > 25f)
            {
                top = Mathf.Min(top, Mathf.Sqrt(bend * bend + 2f * Braking * 0.8f * Mathf.Max(0f, left)));
            }
            float room = b.ghost ? 1000f : b.clear;
            b.clear = Mathf.Max(0f, b.clear - b.speed * dt);
            float stop = StopLine(a, b, left, now, dt);
            if (b.goalLane >= 0 && b.on.lane == b.goalLane && b.s <= b.goalS + 1f)
            {
                stop = Mathf.Min(stop, Mathf.Max(0f, b.goalS - b.s));
                b.arrived = b.arrived || stop < 0.6f;
            }
            if (now < b.standsUntil || b.arrived)
            {
                stop = 0f;
            }
            room = Mathf.Min(room, stop);
            top = Mathf.Min(top, Mathf.Sqrt(2f * Braking * (b.slip == DriveSlip.BrakesLate ? 1.7f : 1f) * Mathf.Max(0f, room - 0.05f)));
            top = b.ghost ? Mathf.Min(top, 2.6f) : b.passing ? Mathf.Min(top, b.urgent ? 11f : 6.5f) : top;
            float was = b.speed;
            float push = b.bike ? 1.3f : b.urgent ? 3.6f : Pushing;
            // Something suddenly in front: the brakes to the floor.
            float brake = room < b.speed * b.speed / (2f * Braking) * 0.7f ? 8.5f : Braking * 1.5f;
            b.speed = top > b.speed ? Mathf.Min(top, b.speed + push * dt) : Mathf.Max(top, b.speed - brake * dt);
            if (room <= 0.05f && b.speed < 0.4f)
            {
                b.speed = 0f;
            }
            b.s += b.speed * dt;
            float drift = b.slip == DriveSlip.Wanders ? Mathf.Sin((float)(now % 1000d) * 1.1f) * 0.32f : 0f;
            b.aside = Mathf.MoveTowards(b.aside, b.wantAside + drift, Mathf.Clamp(b.speed * 0.35f, 0f, 1.8f) * dt);
            if (b.s >= b.on.length)
            {
                b.s -= b.on.length;
                b.before = b.on;
                b.on = b.next ?? b.net.lanes[b.net.all[0]];
                if (b.on.lane >= 0)
                {
                    b.next = null;
                    Choose(b);
                }
                else
                {
                    b.next = b.net.lanes[b.on.to];
                }
            }
            // The tail left the crossing: the next may go.
            if (b.holds != null && b.on.lane >= 0 && b.on.lane == b.holds.to && b.s > b.length + 0.5f)
            {
                b.holds = null;
            }
            Lamps(a, b, was, left, now, dt);
            Pose(a, b, dt);
        }

        private void Slip(DriveBrain b, double now)
        {
            if (b.slip != DriveSlip.None && now > b.slipUntil)
            {
                b.slip = DriveSlip.None;
                b.nextSlip = now + Rand(50f, 200f);
            }
            else if (b.slip == DriveSlip.None && now > b.nextSlip && !b.urgent)
            {
                b.slip = (DriveSlip)(1 + random.Next(5));
                b.slipUntil = now + Rand(8f, 20f);
            }
        }

        private void Lamps(TownAgent a, DriveBrain b, float was, float left, double now, float dt)
        {
            int lamps = 0;
            DrivePiece bend = b.on.lane < 0 ? b.on : left < 32f ? b.next : null;
            if (bend != null && b.slip != DriveSlip.NoIndicator && Mathf.Abs(bend.turn) > 28f)
            {
                lamps |= bend.turn > 0f ? TownLamps.Right : TownLamps.Left;
            }
            if (b.passing)
            {
                lamps |= TownLamps.Left;
            }
            lamps |= b.speed < was - 1.2f * dt || b.speed < 0.2f ? TownLamps.Brake : 0;
            lamps |= now < b.standsUntil && !b.urgent && a.look.kind == TownKind.Car ? TownLamps.Hazard : 0;
            lamps |= b.urgent ? TownLamps.Blue | (b.arrived || b.quiet ? 0 : TownLamps.Siren) : 0;
            lamps |= now < b.hornAt ? TownLamps.Horn : 0;
            a.now.extra = (byte)lamps;
        }

        // ---------------------------------------------------------------- where the wheels are

        private static Vector2 PointAt(DriveBrain b, float s)
        {
            if (s < 0f && b.before != null)
            {
                return b.before.At(b.before.length + s);
            }
            return s > b.on.length && b.next != null ? b.next.At(s - b.on.length) : b.on.At(s);
        }

        private void Pose(TownAgent a, DriveBrain b, float dt)
        {
            Vector2 front = PointAt(b, b.s - b.frontOver);
            Vector2 rear = PointAt(b, b.s - b.frontOver - b.wheelbase);
            Vector2 way = front - rear;
            way = way.sqrMagnitude > 0.001f ? way.normalized : Vector2.up;
            Vector2 left = new Vector2(-way.y, way.x) * b.aside;
            Vector2 middle = (front + rear) * 0.5f + left;
            a.now.yaw = Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg + (b.wantAside - b.aside) * -2.2f * Mathf.Clamp01(b.speed * 0.3f);
            a.now.speed = b.speed;
            a.now.at.x = middle.x;
            a.now.at.z = middle.y;
            Settle(a, b, dt);
        }

        private static void Settle(TownAgent a, DriveBrain b, float dt)
        {
            if ((b.feelIn -= dt) <= 0f)
            {
                b.feelIn = 0.1f;
                if (StandSpots.Floor(new Vector3(a.now.at.x, Mathf.Max(a.now.at.y, 0f), a.now.at.z), 1.3f, 2.5f, out float y))
                {
                    b.floor = y;
                }
            }
            a.now.at.y = dt >= 1f ? b.floor : Mathf.MoveTowards(a.now.at.y, b.floor, Mathf.Max(1f, b.speed * 0.4f) * dt);
            if (b.body != null)
            {
                b.body.enabled = !b.ghost;
                b.body.transform.SetPositionAndRotation(a.now.at, Quaternion.Euler(0f, a.now.yaw, 0f));
            }
        }

        // ---------------------------------------------------------------- the others on the road

        /// <summary>Fills in what players and buses drive. Replaceable for the self-tests.</summary>
        public System.Action<List<TownMover>> LookForMovers;

        private void FindMovers()
        {
            movers.Clear();
            if (LookForMovers != null)
            {
                LookForMovers(movers);
                return;
            }
            for (int i = 0; i < VehicleNet.All.Count; i++)
            {
                VehicleNet net = VehicleNet.All[i];
                if (net.Authority == null || net.Driver == VehicleSeats.Empty && net.Authority.State.velocity.sqrMagnitude < 0.2f)
                {
                    continue;
                }
                VehicleState s = net.Authority.State;
                movers.Add(new TownMover
                {
                    at = s.position, velocity = new Vector3(s.velocity.x, 0f, s.velocity.y), speed = s.velocity.magnitude, yaw = s.yaw, halfWidth = net.Model.width * 0.5f,
                    halfLength = net.Model.length * 0.5f, car = net, driver = net.Driver, honks = net.Driver != VehicleSeats.Empty && (net.Lamps & VehicleLamps.Horn) != 0
                });
            }
            for (int i = 0; i < BusNet.All.Count; i++)
            {
                AddRide(BusNet.All[i].Now, 1.3f, 4.6f, BusNet.All[i].Driver, false, BusNet.All[i].Honks);
            }
            life.Bikes.FindRidden(ridden);
            for (int i = 0; i < ridden.Count; i++)
            {
                AddRide(ridden[i].net.Now, 0.35f, 0.9f, ridden[i].rider, true, ridden[i].net.Rings);
            }
        }

        private void AddRide(in RideState s, float halfWidth, float halfLength, ulong driver, bool bike, bool honks)
        {
            movers.Add(new TownMover
            {
                at = s.Position, velocity = Quaternion.Euler(0f, s.yaw, 0f) * Vector3.forward * s.speed, speed = Mathf.Abs(s.speed), yaw = s.yaw, halfWidth = halfWidth, halfLength = halfLength, driver = driver,
                bike = bike, bus = !bike, honks = honks
            });
        }
    }
}
