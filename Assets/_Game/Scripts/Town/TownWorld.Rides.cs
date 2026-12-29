using System.Collections.Generic;
using CityGame.Life;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Town
{
    public enum RideGoal : byte
    {
        Station = 0,
        Prison = 1,
        Hospital = 2
    }

    /// <summary>How somebody goes along. Sent to everybody, see LifeStatus.</summary>
    public enum RideSeat : byte
    {
        None = 0,
        /// <summary>On their feet beside an officer.</summary>
        Beside = 1,
        /// <summary>In the back of a police car.</summary>
        Back = 2,
        /// <summary>On the stretcher in the ambulance.</summary>
        Stretcher = 3,
        /// <summary>On the stretcher in front of a medic.</summary>
        Rolled = 4
    }

    public enum RideStep : byte
    {
        /// <summary>A car comes.</summary>
        Wait = 0,
        /// <summary>To the car.</summary>
        Walk = 1,
        Drive = 2,
        /// <summary>From the car to the door.</summary>
        Out = 3
    }

    /// <summary>Server: one player whom the police or the ambulance of the town brings somewhere.</summary>
    public sealed class TownRide
    {
        public ulong client;
        public RideGoal goal;
        public bool lies;
        public RideStep step;
        public TownAgent car;

        /// <summary>The officer or medic who walks with them.</summary>
        public TownAgent leader;
        public bool holds;
        public double since;
        public double stepSince;
        public double nextTry;

        /// <summary>Metres left to drive, the least so far, and when that was.</summary>
        public float left;
        public double closerAt;
        public int newCars;
        public Vector3 from;
        public Vector3 at;
    }

    /// <summary>
    /// Rides with the police or the ambulance of the town: to the car, through the streets, and to the door. Nobody is ever stuck in one: a car that is
    /// blocked pushes through, one that is gone is replaced, and at the very last somebody is put where they had to be.
    /// </summary>
    public sealed partial class TownWorld
    {
        private const float OffLaneMetres = 45f;
        private const float DropMetres = 13f;
        private readonly List<TownRide> rides = new List<TownRide>();

        public TransportRules RideRules => life.config.transport;

        public TownRide RideOf(ulong client)
        {
            for (int i = 0; i < rides.Count; i++)
            {
                if (rides[i].client == client)
                {
                    return rides[i];
                }
            }
            return null;
        }

        /// <summary>Outside, in front of the door they are brought to.</summary>
        public static Vector3 DoorOf(RideGoal goal)
        {
            return goal == RideGoal.Station ? LawRooms.StationFront : goal == RideGoal.Prison ? LawRooms.PrisonGate : HospitalPlaces.Building.World(new Vector3(0f, 0.1f, 3f));
        }

        /// <summary>The town takes somebody along. False when that is not possible now: then the caller puts them there.</summary>
        public bool StartRide(LifePlayer player, RideGoal goal, bool lies)
        {
            Vector3? at = life.Where(player.client);
            if (!ready || Rules.paused || !at.HasValue || (lies ? RideRules.drive_patients : RideRules.drive_prisoners) == 0 || roads.all.Count == 0 || goal == RideGoal.Hospital && !HospitalPlaces.Exists)
            {
                return false;
            }
            EndRide(player.client);
            double now = Clock();
            TownRide r = new TownRide { client = player.client, goal = goal, lies = lies, since = now, stepSince = now, from = at.Value, at = at.Value };
            AmbulanceRun run = runs.Find(q => q.client == player.client);
            if (run != null && lies)
            {
                r.car = run.car;
                r.leader = run.medic;
                runs.Remove(run);
                // They waited for this ambulance already.
                r.stepSince -= run.ready ? 0f : RideRules.car_wait_seconds * 0.6f;
            }
            else
            {
                EndAmbulance(player.client);
            }
            if (!lies)
            {
                r.leader = TakeOfficer(at.Value);
            }
            r.car = r.car != null && !r.car.gone ? r.car : NearCar(r, 70f);
            rides.Add(r);
            player.Riding = true;
            if (r.leader != null)
            {
                Order(r.leader, r.leader.now.at, 1.35f);
                Hold(r);
            }
            life.Notify(player.owner, LifeView.Task);
            return true;
        }

        /// <summary>Over, or broken off: the car drives on and the officer goes back in. The player is where they were; whoever calls this puts them somewhere.</summary>
        public bool EndRide(ulong client)
        {
            TownRide r = RideOf(client);
            if (r == null)
            {
                return false;
            }
            rides.Remove(r);
            LetLeaderGo(r);
            LetCarGo(r);
            Seat(r, null, RideSeat.None);
            LifePlayer player = life.Player(client);
            if (player != null)
            {
                player.Riding = false;
            }
            return true;
        }

        /// <summary>Beside the car somebody rides in, for when they may get out on the way.</summary>
        public Vector3? BesideRide(ulong client)
        {
            TownRide r = RideOf(client);
            if (r == null || r.step != RideStep.Drive || r.car == null || r.car.gone)
            {
                return null;
            }
            Vector3 door = DoorOf(r.car);
            return TownWalks.Stands(new Vector2(door.x, door.z), false, out Vector3 spot) ? spot : door + Vector3.up * 0.1f;
        }

        public string RideText(ulong client)
        {
            TownRide r = RideOf(client);
            if (r == null)
            {
                return string.Empty;
            }
            string where = r.goal == RideGoal.Station ? "the police station" : r.goal == RideGoal.Prison ? "the prison" : "the hospital";
            return r.step == RideStep.Wait ? (r.lies ? "The ambulance comes to you" : "A police car comes to take you to " + where) : r.step == RideStep.Out ? "You are at " + where : "On the way to " + where;
        }

        // ---------------------------------------------------------------- every frame, and every second

        private void Rides(double now)
        {
            for (int i = rides.Count - 1; i >= 0; i--)
            {
                TownRide r = rides[i];
                r.at = life.Where(r.client) ?? r.at;
                r.car = r.car != null && r.car.gone ? null : r.car;
                r.leader = r.leader != null && r.leader.gone ? null : r.leader;
                switch (r.step)
                {
                    case RideStep.Wait:
                        WaitForCar(r, now);
                        break;
                    case RideStep.Walk:
                        ToCar(r, now);
                        break;
                    case RideStep.Drive:
                        OnTheRoad(r, now);
                        break;
                    default:
                        ToDoor(r, now);
                        break;
                }
            }
        }

        /// <summary>Also runs when the town stands still, so nobody waits for ever.</summary>
        public void RidesSecond()
        {
            for (int i = rides.Count - 1; i >= 0; i--)
            {
                if (Rules.paused || !ready || Clock() - rides[i].since > RideRules.most_minutes * 60f || life.Player(rides[i].client) == null)
                {
                    Arrive(rides[i], Rules.paused || !ready ? "the town stands still" : "it took too long");
                }
            }
        }

        private void Step(TownRide r, RideStep step, double now)
        {
            r.step = step;
            r.stepSince = now;
            LifePlayer player = life.Player(r.client);
            if (player != null)
            {
                life.Notify(player.owner, r.lies ? LifeView.Body : LifeView.Task);
            }
        }

        private void WaitForCar(TownRide r, double now)
        {
            bool late = now - r.stepSince > RideRules.car_wait_seconds;
            if (!r.lies && r.leader == null && Flat(r.at, r.from) > 15f * 15f)
            {
                life.Place(r.client, r.from, 0f);
                life.Tell(r.client, "You are under arrest. Wait for the police car.");
            }
            if (r.car == null && now > r.nextTry)
            {
                r.nextTry = now + 1d;
                r.car = NearCar(r, 70f) ?? Appear(r.lies ? TownKind.Ambulance : TownKind.PoliceCar, r.at, 60f, 240f);
            }
            if (r.car != null && r.car.chase != null && (late || now - r.stepSince > 14d))
            {
                // It cannot find its lane: another one.
                r.car = null;
            }
            if (late && (r.car == null || Flat(r.car.now.at, r.at) > 45f * 45f && !r.car.drive.arrived))
            {
                LetCarGo(r);
                r.car = CarHere(r);
                if (r.car == null)
                {
                    if (now - r.stepSince > RideRules.car_wait_seconds + 6f)
                    {
                        Arrive(r, "no car could come");
                    }
                    return;
                }
                r.car.drive.arrived = true;
            }
            if (r.car == null || r.car.chase != null)
            {
                return;
            }
            DriveBrain b = r.car.drive;
            // Close by but behind something: they walk the last bit.
            b.arrived |= late;
            if (b.goalLane < 0)
            {
                SendTo(r.car, r.at, r.lies);
            }
            if (!b.arrived && !(Flat(r.car.now.at, r.at) < HelpMetres * HelpMetres && b.speed < 5f))
            {
                return;
            }
            b.arrived = true;
            if (b.speed > 0.3f)
            {
                return;
            }
            LifePlayer player = life.Player(r.client);
            bool inside = player != null && player.bed >= 0 || LawRooms.InStation(r.at) || HospitalPlaces.Exists && HospitalPlaces.Inside(r.at);
            if (r.leader == null && !inside && Flat(r.car.now.at, r.at) < 60f * 60f)
            {
                r.leader = StepOut(r.car, r.lies ? TownKind.Medic : TownKind.Officer);
            }
            if (inside)
            {
                LetLeaderGo(r);
            }
            Step(r, RideStep.Walk, now);
        }

        private void ToCar(TownRide r, double now)
        {
            bool late = now - r.stepSince > RideRules.walk_seconds;
            if (r.car == null)
            {
                Step(r, RideStep.Wait, now);
                return;
            }
            r.car.drive.arrived = true;
            if (r.leader == null || late)
            {
                Board(r, now);
                return;
            }
            if (!r.holds)
            {
                Order(r.leader, r.at, 2.6f);
                if (Flat(r.leader.now.at, r.at) < 1.6f * 1.6f || now - r.stepSince > RideRules.walk_seconds * 0.5f)
                {
                    Hold(r);
                }
                return;
            }
            Vector3 door = DoorOf(r.car);
            Order(r.leader, door, 1.35f);
            if (Flat(r.leader.now.at, door) < 1f)
            {
                Board(r, now);
            }
        }

        private void Board(TownRide r, double now)
        {
            LetLeaderGo(r);
            Seat(r, r.car, r.lies ? RideSeat.Stretcher : RideSeat.Back);
            SendTo(r.car, DoorOf(r.goal), r.lies || RideRules.blue_lights != 0);
            r.car.drive.quiet = !r.lies;
            r.left = float.PositiveInfinity;
            r.closerAt = now;
            Step(r, RideStep.Drive, now);
        }

        private void OnTheRoad(TownRide r, double now)
        {
            if (r.car == null)
            {
                // Taken away by somebody or something: another one, right here.
                r.car = ++r.newCars > 3 ? null : CarHere(r);
                if (r.car == null)
                {
                    Arrive(r, "the car was gone");
                    return;
                }
                Board(r, now);
                return;
            }
            DriveBrain b = r.car.drive;
            r.car.busy = true;
            Vector3 door = DoorOf(r.goal);
            bool there = r.car.chase == null ? b.arrived : Flat(r.car.now.at, door) < DropMetres * DropMetres && b.speed < 1f;
            if (there && r.car.chase == null && !r.lies && Flat(r.car.now.at, door) > OffLaneMetres * OffLaneMetres)
            {
                // The road to the door has a dead end, so no lane goes there: the last bit off the lanes.
                there = false;
                b.holds = null;
                b.ghost = false;
                TownMove n = r.car.now;
                r.car.chase = new ChaseBrain { state = new CityGame.Rides.RideState { x = n.at.x, y = n.at.y, z = n.at.z, yaw = n.yaw }, world = new CityGame.Rides.RideWorld(b.body) { peopleStop = true }, drop = door, keep = DropMetres - 3f };
                r.left = float.PositiveInfinity;
                r.closerAt = now;
            }
            if (there)
            {
                r.leader = StepOut(r.car, r.lies ? TownKind.Medic : TownKind.Officer);
                if (r.leader == null)
                {
                    Arrive(r, "nobody could get out of the car");
                    return;
                }
                Step(r, RideStep.Out, now);
                Hold(r);
                return;
            }
            float left = r.car.chase != null ? Mathf.Sqrt(Flat(r.car.now.at, door)) : Left(b);
            if (left < r.left - 2f)
            {
                r.left = left;
                r.closerAt = now;
                return;
            }
            float still = (float)(now - r.closerAt);
            if (still > RideRules.give_up_seconds || float.IsPositiveInfinity(left))
            {
                Arrive(r, float.IsPositiveInfinity(left) ? "there is no way to it" : "the car was stuck");
                return;
            }
            if (r.car.chase == null && still > RideRules.stuck_seconds && b.inTheWay != InTheWay.Nothing && b.clear < 3f)
            {
                b.ghost = true;
            }
            if (still > RideRules.stuck_seconds * 2f)
            {
                b.urgent = true;
                b.quiet = false;
            }
        }

        private void ToDoor(TownRide r, double now)
        {
            Vector3 door = DoorOf(r.goal);
            if (r.leader == null || Flat(r.leader.now.at, door) < 1.2f || now - r.stepSince > RideRules.walk_seconds)
            {
                Arrive(r, r.leader == null ? "nobody walked along" : null);
                return;
            }
            Order(r.leader, door, 1.45f);
        }

        /// <summary>At the end, one way or the other. <paramref name="trouble"/>: why somebody is put there instead of driven, for the log.</summary>
        private void Arrive(TownRide r, string trouble = null)
        {
            LifeWorld.Log("Ride to the " + r.goal.ToString().ToLowerInvariant() + " of player " + r.client + ": " + Mathf.RoundToInt((float)(Clock() - r.since)) + " s"
                + (trouble != null ? ", put there because " + trouble + ", " + Mathf.RoundToInt(Mathf.Sqrt(Flat(r.at, DoorOf(r.goal)))) + " m from the door." : "."));
            EndRide(r.client);
            LifePlayer player = life.Player(r.client);
            if (player != null)
            {
                life.RideDone(player, r.goal);
            }
        }

        // ---------------------------------------------------------------- who and what

        private void Seat(TownRide r, TownAgent on, RideSeat seat)
        {
            LifePlayer player = life.Player(r.client);
            if (player == null)
            {
                return;
            }
            if (on != null && player.bed >= 0)
            {
                // One place at a time: whoever still lies in a bed on their own screen does not see the car.
                life.Medical.LeaveBed(player);
            }
            player.rideId = on != null ? on.look.id : (ushort)0;
            player.rideSeat = on != null ? seat : RideSeat.None;
            life.ShowStatus(player);
        }

        private void Hold(TownRide r)
        {
            r.holds = true;
            r.leader.now.pose = TownPose.Free;
            Seat(r, r.leader, r.lies ? RideSeat.Rolled : RideSeat.Beside);
        }

        private static void Order(TownAgent who, Vector3 goal, float pace)
        {
            who.busy = true;
            who.boards = false;
            who.walk.state = WalkState.Orders;
            who.walk.goal = goal;
            who.walk.hurry = pace;
            who.walk.route = who.walk.route ?? new FootRoute();
            who.walk.faceYaw = who.now.yaw;
        }

        /// <summary>The officer who made the arrest, or one close by who has nothing to do.</summary>
        private TownAgent TakeOfficer(Vector3 at)
        {
            TownAgent best = null;
            for (int i = 0; i < agents.Count; i++)
            {
                TownAgent a = agents[i];
                if (a.look.kind == TownKind.Officer && !a.gone && a.walk != null && !Works(a) && Flat(a.now.at, at) < (best != null ? Flat(best.now.at, at) : 15f * 15f))
                {
                    best = a;
                }
            }
            if (best != null)
            {
                returning.RemoveAll(q => q.officer == best);
            }
            return best;
        }

        /// <summary>In a case that still runs, or in somebody else's ride.</summary>
        private bool Works(TownAgent a)
        {
            for (int i = 0; i < open.Count; i++)
            {
                if (open[i].officers.Contains(a) || open[i].units.Contains(a))
                {
                    return true;
                }
            }
            for (int i = 0; i < rides.Count; i++)
            {
                if (rides[i].car == a || rides[i].leader == a)
                {
                    return true;
                }
            }
            return a.chase != null && (a.chase.blocks || a.chase.work != null);
        }

        private TownAgent NearCar(TownRide r, float metres)
        {
            if (r.lies)
            {
                return null;
            }
            TownAgent best = null;
            for (int i = 0; i < agents.Count; i++)
            {
                TownAgent a = agents[i];
                if (a.look.kind == TownKind.PoliceCar && !a.gone && a.drive != null && !Works(a) && Flat(a.now.at, r.at) < (best != null ? Flat(best.now.at, r.at) : metres * metres))
                {
                    best = a;
                }
            }
            if (best == null)
            {
                return null;
            }
            // Whoever was still walking back to it finds another way home.
            for (int i = returning.Count - 1; i >= 0; i--)
            {
                if (returning[i].car == best)
                {
                    TownAgent o = returning[i].officer;
                    returning.RemoveAt(i);
                    if (o != r.leader && !o.gone)
                    {
                        Remove(o);
                    }
                }
            }
            if (best.chase != null)
            {
                best.chase.look = null;
                best.chase.returns = true;
            }
            best.busy = true;
            return best;
        }

        /// <summary>A car in the street nearest to somebody, also when they can see it come. Null when there is no place for one more.</summary>
        private TownAgent CarHere(TownRide r)
        {
            int lane = roads.Nearest(new Vector2(r.at.x, r.at.z), out float s, out _);
            float length = roads.lanes[lane].length;
            float free = Mathf.Clamp(s, 0.5f, length - 0.5f);
            for (int i = 0; i < 12; i++)
            {
                float t = s + (i % 2 == 0 ? 1f : -1f) * (i + 1) * 3f;
                Vector2 p = roads.lanes[lane].At(t);
                if (t > 1f && t < length - 1f && !Crowded(new Vector3(p.x, 0f, p.y), 6f))
                {
                    free = t;
                    break;
                }
            }
            TownAgent a = AddVehicle(r.lies ? TownKind.Ambulance : TownKind.PoliceCar, roads, lane, free);
            if (a != null)
            {
                a.busy = true;
                SendTo(a, r.at, r.lies);
            }
            return a;
        }

        private void LetLeaderGo(TownRide r)
        {
            if (r.leader != null && !r.leader.gone)
            {
                Remove(r.leader);
            }
            r.leader = null;
            r.holds = false;
        }

        private void LetCarGo(TownRide r)
        {
            if (r.car != null && !r.car.gone && r.car.chase == null)
            {
                Wander(r.car);
            }
            else if (r.car != null && !r.car.gone && r.car.chase.drop.HasValue)
            {
                r.car.chase.drop = null;
                r.car.chase.returns = true;
                r.car.busy = false;
            }
            r.car = null;
        }

        /// <summary>Metres that a vehicle still has to drive to its goal.</summary>
        private static float Left(DriveBrain b)
        {
            int lane = b.on.lane;
            if (lane >= 0)
            {
                return lane == b.goalLane && b.s <= b.goalS + 1f ? Mathf.Max(0f, b.goalS - b.s) : b.on.length - b.s + b.plan[lane] + b.goalS;
            }
            int to = b.on.to;
            return b.on.length - b.s + (to == b.goalLane ? b.goalS : b.net.lanes[to].length + b.plan[to] + b.goalS);
        }
    }
}
