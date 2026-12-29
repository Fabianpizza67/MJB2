using System.Collections.Generic;
using CityGame.Life;
using CityGame.Rides;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Town
{
    /// <summary>
    /// Road blocks and spike strips, some way ahead of somebody who keeps driving away, and never where a player can see them being put there. There is always a way
    /// past: slowly between the two cars, or over the pavement beside the strip. A strip only works on the car that is being chased.
    /// </summary>
    public sealed partial class TownWorld
    {
        private const float BlockFrom = 105f;
        /// <summary>Whoever drives sees a car from 330 metres, unless there are houses in between.</summary>
        private const float BlockTo = 430f;
        private const int BlockTries = 5;
        private const double BlockSeconds = 60d;
        private const double BlockAgain = 35d;
        private const float StripHalf = 1.65f;
        /// <summary>How deep a strip is, half of it: a fast car passes two metres in a frame of the server.</summary>
        private const float StripDepth = 0.6f;

        private sealed class RoadBlock
        {
            public TownCase work;
            public Vector3 at;
            public Vector3 way;
            public double until;
            public readonly List<TownAgent> cars = new List<TownAgent>(2);
            public TownAgent strip;
        }

        private readonly List<RoadBlock> blocks = new List<RoadBlock>();

        public int RoadBlocks => blocks.Count;

        private void Blocks(TownCase c, Vector3 at, bool drives, double now)
        {
            if (!drives || c.searching || now < c.blockAgain || c.lastWay.sqrMagnitude < 49f || !(PoliceForce.RoadBlock(c.level, c.ran) && Rules.road_blocks > 0))
            {
                return;
            }
            c.blockAgain = now + 1d;
            for (int i = 0; i < blocks.Count; i++)
            {
                if (blocks[i].work == c)
                {
                    return;
                }
            }
            bool strip = c.blocks % 2 == 1 && PoliceForce.Spikes(c.level, c.ran) && Rules.spike_strips > 0;
            bool made = false;
            for (int i = 0; i < BlockTries && !made; i++)
            {
                made = AheadOnRoad(at, c.lastWay, out int lane, out float s) && Put(c, lane, s, strip, now);
            }
            if (!made)
            {
                return;
            }
            c.blocks++;
            c.blockAgain = now + BlockAgain;
            life.TownRadio((strip ? "Spike strip" : "Road block") + " at " + LifeWorld.PlaceName(blocks[blocks.Count - 1].at) + ".");
        }

        /// <summary>In the way of the traffic.</summary>
        public bool OnRoad(Vector3 at)
        {
            return roads != null && roads.Nearest(new Vector2(at.x, at.z), out _, out float off) >= 0 && off < 2.2f;
        }

        /// <summary>A place on a lane the driver will probably come along: mostly straight on at a crossing.</summary>
        private bool AheadOnRoad(Vector3 at, Vector3 velocity, out int lane, out float s)
        {
            lane = roads.Nearest(new Vector2(at.x, at.z), out s, out float off);
            if (lane < 0 || off > 9f)
            {
                return false;
            }
            Vector2 drives = new Vector2(velocity.x, velocity.z).normalized;
            Vector2 way = (roads.lanes[lane].points[1] - roads.lanes[lane].points[0]).normalized;
            if (Vector2.Dot(way, drives) < 0f)
            {
                if (roads.lanes[lane ^ 1] == null)
                {
                    return false;
                }
                lane ^= 1;
                s = roads.lanes[lane].length - s;
            }
            float wanted = Rand(BlockFrom, BlockTo);
            float left = wanted;
            for (int hops = 0; hops < 14; hops++)
            {
                float room = roads.lanes[lane].length - s;
                if (left < room && s + left > 9f && room - left > 9f)
                {
                    s += left;
                    return true;
                }
                left = Mathf.Max(left - room, 10f);
                int best = -1;
                float least = 500f;
                bool any = Rand(0f, 1f) < 0.2f;
                for (int i = 0; i < roads.Choices(lane); i++)
                {
                    int to = roads.Next(lane, i);
                    float turn = any ? Rand(0f, 100f) : Mathf.Abs(roads.Bend(lane, to).turn);
                    if (turn < least)
                    {
                        least = turn;
                        best = to;
                    }
                }
                if (best < 0)
                {
                    return false;
                }
                lane = best;
                s = 0f;
            }
            return false;
        }

        private bool Put(TownCase c, int lane, float s, bool strip, double now)
        {
            DrivePiece on = roads.lanes[lane];
            Vector2 p = on.At(s);
            Vector2 along = (on.points[1] - on.points[0]).normalized;
            Vector3 way = new Vector3(along.x, 0f, along.y);
            Vector3 right = new Vector3(way.z, 0f, -way.x);
            Vector3 middle = new Vector3(p.x, 0.02f, p.y) - right * TownRoads.CarOffset;
            bool free = PoliceMayAppear(middle) && !Crowded(middle, 12f) && Hidden(middle, false) && Hidden(middle + right * 2.5f, false) && Hidden(middle - right * 2.5f, false) && Hidden(middle + way * 8f, false);
            if (!free)
            {
                return false;
            }
            RoadBlock b = new RoadBlock { work = c, at = middle, way = way, until = now + BlockSeconds };
            float yaw = Yaw(way);
            if (strip)
            {
                // A car on the other half of the road, nails on the own half.
                b.strip = Make(TownKind.Spikes, middle + right * (StripHalf + 0.1f), yaw);
                if (b.strip != null)
                {
                    b.strip.busy = true;
                }
                Stand(b, lane, s, middle - right * 1.9f + way * 2f, yaw + 75f);
            }
            else
            {
                Stand(b, lane, s, middle + right * 1.6f, yaw - 78f);
                Stand(b, lane, s, middle - right * 1.7f + way * 7.5f, yaw + 78f);
            }
            blocks.Add(b);
            return true;
        }

        private void Stand(RoadBlock b, int lane, float s, Vector3 at, float yaw)
        {
            TownAgent car = AddVehicle(TownKind.PoliceCar, roads, lane, s);
            if (car == null)
            {
                return;
            }
            car.now.at = at;
            car.now.yaw = yaw;
            car.now.speed = 0f;
            car.drive.speed = 0f;
            car.drive.arrived = true;
            car.busy = true;
            car.chase = new ChaseBrain { state = new RideState { x = at.x, y = at.y, z = at.z, yaw = yaw }, world = new RideWorld(car.drive.body) { peopleStop = true }, blocks = true };
            b.cars.Add(car);
        }

        private void WatchBlocks(double now)
        {
            for (int i = blocks.Count - 1; i >= 0; i--)
            {
                RoadBlock b = blocks[i];
                b.cars.RemoveAll(IsGone);
                bool over = !open.Contains(b.work) || now > b.until;
                for (int k = 0; k < movers.Count; k++)
                {
                    TownMover m = movers[k];
                    if (m.driver != b.work.client || m.car == null)
                    {
                        continue;
                    }
                    Vector3 to = m.at - b.at;
                    float past = Vector3.Dot(to, b.way);
                    if (b.strip != null)
                    {
                        Nails(b, m);
                    }
                    // Past it, or gone another way.
                    over |= past > 22f || to.sqrMagnitude > 520f * 520f;
                }
                if (!over)
                {
                    continue;
                }
                bool chased = open.Contains(b.work) && b.work.step == CaseStep.Chase;
                for (int k = 0; k < b.cars.Count; k++)
                {
                    ChaseBrain brain = b.cars[k].chase;
                    brain.blocks = false;
                    if (chased && b.work.units.Count < Rules.chase_cars_most + 1)
                    {
                        AddUnit(b.work, b.cars[k]);
                    }
                    else
                    {
                        brain.returns = true;
                    }
                }
                if (b.strip != null)
                {
                    rolledUp.Add(new KeyValuePair<TownAgent, double>(b.strip, now + 6d));
                }
                blocks.RemoveAt(i);
            }
            for (int i = rolledUp.Count - 1; i >= 0; i--)
            {
                if (rolledUp[i].Key.gone || now > rolledUp[i].Value && (Hidden(rolledUp[i].Key) || now > rolledUp[i].Value + 40d))
                {
                    Remove(rolledUp[i].Key);
                    rolledUp.RemoveAt(i);
                }
            }
        }

        /// <summary>Strips that nobody needs any more; somebody picks them up when no one looks.</summary>
        private readonly List<KeyValuePair<TownAgent, double>> rolledUp = new List<KeyValuePair<TownAgent, double>>();

        private void Nails(RoadBlock b, in TownMover m)
        {
            VehicleEntry car = VehicleService.Exists ? VehicleService.Current.Find(m.car) : null;
            int which = car != null ? WheelsOn(m, b.strip.now.at, b.strip.now.yaw, m.speed * 0.05f) : 0;
            if (which != 0 && VehicleService.Current.PopTyres(car, which))
            {
                life.Tell(m.driver, "You drove over a spike strip! Your tyres are flat.");
            }
        }

        /// <summary>The wheels of a car that are on a strip: front left, front right, rear left, rear right.</summary>
        public static int WheelsOn(in TownMover m, Vector3 strip, float yaw, float extra)
        {
            int which = 0;
            Quaternion turn = Quaternion.Euler(0f, m.yaw, 0f);
            Quaternion back = Quaternion.Inverse(Quaternion.Euler(0f, yaw, 0f));
            for (int i = 0; i < 4; i++)
            {
                Vector3 wheel = m.at + turn * new Vector3((i % 2 == 0 ? -1f : 1f) * (m.halfWidth - 0.15f), 0f, (i < 2 ? 0.62f : -0.62f) * m.halfLength);
                Vector3 local = back * (wheel - strip);
                which |= Mathf.Abs(local.x) < StripHalf && Mathf.Abs(local.z) < StripDepth + extra && Mathf.Abs(wheel.y - strip.y) < 1.2f ? 1 << i : 0;
            }
            return which;
        }
    }
}
