using CityGame.Rides;
using CityGame.Transit;
using CityGame.Vehicles;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Town
{
    /// <summary>What drivers of the town look at: who is in front, the lights, who has priority, and how to get past something that does not move.</summary>
    public sealed partial class TownWorld
    {
        private const float Gap = 2f;
        private const float HornAfter = 4f;
        private const float PassAfter = 7f;
        private const float GhostAfter = 40f;
        private const float LeftLane = 3.05f;
        private static readonly Collider[] InFront = new Collider[16];

        private void Look(TownAgent a, DriveBrain b, double now)
        {
            float brake = b.speed * b.speed / (2f * Braking);
            blocker = null;
            b.clear = Free(a, b, b.aside, Mathf.Min(42f, brake + 8f), out b.inTheWay);
            b.behind = blocker;
            bool stuck = b.speed < 0.4f && b.clear < 2.5f && b.inTheWay != InTheWay.Nothing && now > b.standsUntil && !b.arrived;
            bool slow = b.inTheWay == InTheWay.Pass && b.clear < 12f;
            // Behind a queue one waits as long as the queue does; that is not being stuck.
            b.blocked = stuck ? b.blocked + (b.inTheWay == InTheWay.Traffic ? WaitForEachOther(a) ? 1f : 0.05f : 0.2f) : slow ? b.blocked + 0.2f : Mathf.Max(0f, b.blocked - 0.4f);
            if (stuck && b.blocked > HornAfter && b.inTheWay != InTheWay.Traffic && now > b.hornAt + 6d && !b.bike && !b.urgent)
            {
                b.hornAt = now + 0.5d;
            }
            if (b.passing)
            {
                // Back when there is nothing beside and in front on the own side.
                if (Free(a, b, 0f, 13f, out _) > 12f && Beside(a, b))
                {
                    b.passing = false;
                    b.wantAside = 0f;
                }
            }
            else if (b.blocked > (b.urgent ? 0.5f : b.inTheWay == InTheWay.Pass ? 2f : PassAfter) && (b.inTheWay == InTheWay.Pass || b.urgent) && b.on.lane >= 0 && b.on.length - b.s > 22f)
            {
                float left = b.bike ? 1.2f : LeftLane;
                if (!OncomingWithin(a, b, 45f) && Free(a, b, left, 24f, out _) > 22f)
                {
                    b.passing = true;
                    b.wantAside = left;
                }
            }
            if (b.blocked > GhostAfter && !b.ghost)
            {
                if (!a.busy && Hidden(a))
                {
                    Remove(a);
                    return;
                }
                b.ghost = true;
            }
            else if (b.ghost && b.clear > 7f && Beside(a, b))
            {
                b.ghost = false;
                b.blocked = 0f;
            }
        }

        private TownAgent blocker;

        /// <summary>The one in front waits for the one in front of it, and so on, back to this one: that never ends by itself.</summary>
        private static bool WaitForEachOther(TownAgent a)
        {
            TownAgent o = a.drive.behind;
            for (int hops = 0; hops < 6 && o != null && !o.gone && o.drive != null; hops++)
            {
                if (o == a)
                {
                    return true;
                }
                o = o.drive.behind;
            }
            return false;
        }

        /// <summary>Free metres in front of the nose, along the way it will drive.</summary>
        private float Free(TownAgent a, DriveBrain b, float aside, float far, out InTheWay what)
        {
            what = InTheWay.Nothing;
            float half = b.width * 0.5f;
            for (float d = 0.6f; d <= far; d += d < 8f ? 1.4f : 2.6f)
            {
                Vector2 p = PointAt(b, b.s + d);
                Vector2 way = (p - PointAt(b, b.s + d - 0.5f)).normalized;
                p += new Vector2(-way.y, way.x) * aside;
                Vector3 at = new Vector3(p.x, a.now.at.y, p.y);
                for (int i = 0; i < agents.Count; i++)
                {
                    TownAgent o = agents[i];
                    if (o == a || o.gone || Mathf.Abs(o.now.at.x - at.x) > 5f || Mathf.Abs(o.now.at.z - at.z) > 5f)
                    {
                        continue;
                    }
                    if (o.look.IsPerson)
                    {
                        if (o.walk.state != WalkState.Bench && Flat(o.now.at, at) < (half + 0.55f) * (half + 0.55f))
                        {
                            // Somebody who lies there or an officer at work: round them.
                            what = o.walk.state == WalkState.Down || o.walk.state == WalkState.Orders ? InTheWay.Pass : InTheWay.Person;
                            return Mathf.Max(0f, d - 1.6f);
                        }
                    }
                    else if (o.drive != null && !o.drive.ghost && Covers(o.now.at, o.now.yaw, o.drive.width * 0.5f + half + 0.2f, o.drive.length * 0.5f + 0.3f, at))
                    {
                        blocker = o;
                        bool pass = !b.bike && o.drive.bike || Clock() < o.drive.standsUntil || o.drive.arrived;
                        // Side by side the other way round (it is not in front, we are both turning): the crossing decides, not this.
                        what = pass ? InTheWay.Pass : InTheWay.Traffic;
                        return Mathf.Max(0f, d - Gap);
                    }
                }
                if (Solid(at, way, half, d, out what))
                {
                    return Mathf.Max(0f, d - Gap);
                }
            }
            return 1000f;
        }

        /// <summary>For the bus of the computer: is somebody of the town in this strip of the road?</summary>
        public bool SomebodyIn(Vector3 at, float yaw, float side, float along)
        {
            for (int i = 0; i < agents.Count; i++)
            {
                TownAgent a = agents[i];
                bool walks = a.look.IsPerson;
                if (!a.gone && (walks || a.look.kind == TownKind.Bike) && Covers(at, yaw, side + (walks && a.walk.crossing && a.now.speed > 0f ? 0.8f : 0f), along, a.now.at))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool Covers(Vector3 at, float yaw, float halfWidth, float halfLength, Vector3 point)
        {
            Vector3 local = Quaternion.Euler(0f, -yaw, 0f) * (point - at);
            return Mathf.Abs(local.x) < halfWidth && Mathf.Abs(local.z) < halfLength;
        }

        /// <summary>Something of the real world stands there: a player, their car, a bus or a thing.</summary>
        private bool Solid(Vector3 at, Vector2 way, float half, float d, out InTheWay what)
        {
            what = InTheWay.Nothing;
            for (int i = 0; i < movers.Count; i++)
            {
                if (movers[i].bike && Covers(movers[i].at, movers[i].yaw, half + 0.6f, 1.3f, at))
                {
                    what = InTheWay.Pass;
                    return true;
                }
            }
            Quaternion turn = Quaternion.LookRotation(new Vector3(way.x, 0f, way.y));
            int n = Physics.OverlapBoxNonAlloc(at + Vector3.up * 1.05f, new Vector3(half + 0.12f, 0.5f, d < 8f ? 0.7f : 1.3f), InFront, turn, VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider c = InFront[i];
                if (bodies.ContainsKey(c.GetInstanceID()))
                {
                    continue;
                }
                what = c is CharacterController ? InTheWay.Person : Moves(c) ? InTheWay.Traffic : InTheWay.Pass;
                return true;
            }
            return false;
        }

        /// <summary>A bus on its line or a car with somebody at the wheel that is going somewhere. A parked one can be passed.</summary>
        private static bool Moves(Collider c)
        {
            VehicleNet car = c.GetComponent<VehicleNet>();
            if (car != null)
            {
                return car.Driver != VehicleSeats.Empty && car.Authority.State.velocity.sqrMagnitude > 1f;
            }
            BusNet bus = c.GetComponent<BusNet>();
            return bus != null && Mathf.Abs(bus.Now.speed) > 0.5f;
        }

        /// <summary>Nobody beside it on its own side of the road, so it can move over.</summary>
        private bool Beside(TownAgent a, DriveBrain b)
        {
            Vector2 p = PointAt(b, b.s - b.length * 0.5f);
            Vector3 at = new Vector3(p.x, a.now.at.y, p.y);
            for (int i = 0; i < agents.Count; i++)
            {
                TownAgent o = agents[i];
                if (o != a && o.drive != null && !o.gone && Covers(at, a.now.yaw, b.width * 0.5f + 1f, b.length * 0.5f + o.drive.length * 0.5f + 1f, o.now.at))
                {
                    return false;
                }
            }
            int n = Physics.OverlapBoxNonAlloc(at + Vector3.up * 1.05f, new Vector3(b.width * 0.5f + 0.1f, 0.5f, b.length * 0.5f + 1f), InFront, Quaternion.Euler(0f, a.now.yaw, 0f), VehiclePhysicsWorld.Mask,
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (!bodies.ContainsKey(InFront[i].GetInstanceID()))
                {
                    return false;
                }
            }
            return true;
        }

        private bool OncomingWithin(TownAgent a, DriveBrain b, float metres)
        {
            Vector3 ahead = a.Forward;
            for (int i = 0; i < agents.Count; i++)
            {
                TownAgent o = agents[i];
                if (o != a && o.drive != null && Oncoming(a, ahead, o.now.at, o.Forward * o.now.speed, metres))
                {
                    return true;
                }
            }
            for (int i = 0; i < movers.Count; i++)
            {
                if (Oncoming(a, ahead, movers[i].at, movers[i].velocity, metres * 1.5f))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool Oncoming(TownAgent a, Vector3 ahead, Vector3 at, Vector3 velocity, float metres)
        {
            Vector3 to = at - a.now.at;
            float along = Vector3.Dot(to, ahead);
            float aside = Mathf.Abs(to.x * ahead.z - to.z * ahead.x);
            return along > 0f && along < metres && aside < 5f && Vector3.Dot(velocity, ahead) < -0.5f;
        }

        // ---------------------------------------------------------------- lights and priority

        /// <summary>Metres to where it has to stop for a light or for others at a crossing.</summary>
        private float StopLine(TownAgent a, DriveBrain b, float left, double now, float dt)
        {
            if (b.on.lane < 0 || b.next == null || b.holds != null)
            {
                return 1000f;
            }
            float brake = b.speed * b.speed / (2f * Braking);
            if (left > brake + 9f)
            {
                return 1000f;
            }
            int arm = b.net.arm[b.on.lane];
            bool may = true;
            if (arm >= 0 && !b.urgent)
            {
                LightColour colour = TrafficLights.Cars(TrafficLights.Arms[arm], now);
                bool lateRed = b.slip == DriveSlip.LateRed && colour != LightColour.Green && TrafficLights.Cars(TrafficLights.Arms[arm], now - 1.6d) != LightColour.Red;
                may = colour == LightColour.Green || colour == LightColour.Orange && brake > left || lateRed;
            }
            if (may && (arm >= 0 || b.net.crossing[b.next.node]) && !Hold(a, b, arm >= 0, now))
            {
                may = false;
                b.waits += b.speed < 0.5f ? dt : 0f;
            }
            if (!may)
            {
                return left;
            }
            b.waits = 0f;
            return 1000f;
        }

        /// <summary>Takes the crossing when nobody who touches its way is on it or has priority.</summary>
        private bool Hold(TownAgent a, DriveBrain b, bool light, double now)
        {
            DrivePiece bend = b.next;
            Vector2 node = b.net.graph.nodes[bend.node].At;
            Vector3 middle = new Vector3(node.x, a.now.at.y, node.y);
            for (int i = 0; i < agents.Count; i++)
            {
                TownAgent o = agents[i];
                if (o == a || o.drive == null || o.gone)
                {
                    continue;
                }
                DriveBrain d = o.drive;
                if (d.holds != null && d.holds.node == bend.node && b.waits < 12f && (d.net == b.net ? b.net.Conflict(bend, d.holds) : TownRoads.Touches(bend, d.holds, 1.7f)))
                {
                    return false;
                }
                // No room on the other side: stay out of the crossing.
                if (d.net == b.net && d.on.lane == bend.to && d.speed < 1.5f && d.s < d.length + b.length + 1.5f && b.waits < 15f)
                {
                    return false;
                }
            }
            Vector3 ahead = a.Forward;
            for (int i = 0; i < movers.Count && b.waits < 14f; i++)
            {
                TownMover m = movers[i];
                Vector3 to = middle - m.at;
                float metres = Mathf.Sqrt(to.x * to.x + to.z * to.z);
                if (m.speed < 0.8f || metres > 9f + m.speed * 2.6f)
                {
                    continue;
                }
                bool comes = Vector3.Dot(to, m.velocity) > 0f || metres < 8f;
                // Behind us, on our own lane.
                bool follows = Vector3.Dot(m.velocity, ahead) > 0.7f * m.speed && Vector3.Dot(m.at - a.now.at, ahead) < 0f;
                bool other = light && metres > 10f && Mathf.Abs(Vector3.Dot(m.velocity, ahead)) < 0.5f * m.speed;
                // Straight on at green passes somebody who comes the other way straight on.
                bool passes = Mathf.Abs(bend.turn) < 25f && Vector3.Dot(m.velocity, ahead) < -0.7f * m.speed && light;
                if (comes && !follows && !other && !passes)
                {
                    return false;
                }
            }
            b.holds = bend;
            return true;
        }
    }
}
