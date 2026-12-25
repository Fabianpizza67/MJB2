using System;
using CityGame.Rides;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Transit
{
    /// <summary>What the computer driver asks about the street.</summary>
    public interface IBusStreet
    {
        /// <summary>A bus could stand there.</summary>
        bool Free(in RideState at);

        /// <summary>What is in the way there is another bus of the line.</summary>
        bool Bus(in RideState at);

        LightColour Light(int arm, double now);
    }

    /// <summary>
    /// Drives a bus along the line by the timetable: slows down for bends, stops for red lights, stops and whatever is in the way. Something that stays in
    /// the way gets the horn, and in the end the bus passes it, on the left when that is free, without touching it. So it never stands still for good.
    /// While a player drives it only keeps count: which stop is next and how late the bus is. No Unity objects, so it can be tested as it is.
    /// </summary>
    public sealed class BusPilot
    {
        private const float LookSeconds = 0.2f;
        private const float Gap = 2.2f;
        private const float HornAfter = 2.5f;
        private const float HornAgain = 5f;
        private const float PassAfter = 9f;
        private const float PassBusAfter = 45f;
        private const float PassSpeed = 3f;
        private const float LeftLane = 3f;
        private const float LeastStop = 6f;
        private const float LongestWait = 45f;

        private readonly BusLine line;
        private readonly IBusStreet street;
        private float look;
        private float clear = 1000f;
        private float blocked;
        private float horn;
        private float doorsFor;
        private int light;

        /// <summary>Where on the line, and metres to the left of it.</summary>
        public float at;
        public float aside;
        public float speed;

        /// <summary>The time this lap started, or should have.</summary>
        public double start;
        public int next;
        public bool doors;

        /// <summary>It goes through what is in the way now.</summary>
        public bool passing;

        /// <summary>Something others bump into. At a stop it always is, also halfway around something: nobody can get on a bus that is not there.</summary>
        public bool Solid => !passing || doors;

        /// <summary>It stands at this stop with open doors, or -1.</summary>
        public int stopped = -1;

        public event Action<string> Horn;
        public event Action<int> Left;

        public BusPilot(BusLine line, IBusStreet street)
        {
            this.line = line;
            this.street = street;
        }

        public float Late(double now)
        {
            float plan = stopped >= 0 ? line.stops[stopped].due : line.TimeAt(at);
            if (stopped < 0 && next == 0 && plan < line.lap * 0.25f)
            {
                // Just past the first stop without stopping there.
                return (float)(now - start) - line.lap - plan;
            }
            // At the first stop a lap ends and the next one starts.
            return stopped == 0 ? Mathf.Max(0f, (float)(now - start)) : (float)(now - start) - plan;
        }

        /// <summary>Puts the bus where the timetable has it now.</summary>
        /// <param name="shift">Seconds that this bus is behind the first one.</param>
        public void OnTime(double now, float shift)
        {
            double t = now - shift;
            start = Math.Floor(t / line.lap) * line.lap + shift;
            float since = (float)(now - start);
            float low = 0f;
            float s = line.stops[0].at;
            for (; low < line.length && line.TimeAt(s + low) < since; low += 2f)
            {
            }
            at = line.Wrap(s + Mathf.Min(low, line.length - 60f));
            aside = 0f;
            speed = 0f;
            doors = false;
            stopped = -1;
            passing = false;
            clear = 1000f;
            blocked = 0f;
            next = line.NextStop(at + 1f);
        }

        /// <summary>A player gives the bus back: go on from here with the lap that fits best.</summary>
        public void Resume(double now, float shift)
        {
            double begin = now - line.TimeAt(at);
            start = Math.Round((begin - shift) / line.lap) * line.lap + shift;
            speed = 0f;
            doorsFor = 0f;
            passing = false;
            clear = 0f;
            look = 0f;
            blocked = 0f;
            stopped = -1;
        }

        public void Tick(float dt, double now)
        {
            if (doors)
            {
                Wait(dt, now);
                return;
            }
            float brake = speed * speed / (2f * BusLine.Braking);
            if ((look -= dt) <= 0f)
            {
                look = LookSeconds;
                clear = Look(brake + 9f);
                Pass(now);
            }
            float stop = line.Ahead(at, line.stops[next].at);
            if (stop > line.length * 0.9f)
            {
                stop = 0f;
            }
            float room = Mathf.Min(stop, Red(now, brake));
            room = passing ? room : Mathf.Min(room, clear);
            float top = Mathf.Min(line.LimitAt(at), Mathf.Sqrt(2f * BusLine.Braking * Mathf.Max(0f, room - 0.05f)));
            top = passing ? Mathf.Min(top, PassSpeed) : top;
            speed = top > speed ? Mathf.Min(top, speed + BusLine.Pushing * dt) : Mathf.Max(top, speed - 3.2f * dt);
            if (stop < 0.25f)
            {
                Arrive();
                return;
            }
            // The last bit at walking pace: never stop just short of it.
            speed = room > 0.05f ? Mathf.Max(speed, Mathf.Min(0.35f, room / Mathf.Max(0.001f, dt))) : 0f;
            at = line.Wrap(at + speed * dt);
            aside = Mathf.MoveTowards(aside, passing ? wanted : 0f, Mathf.Min(1.3f, speed * 0.6f) * dt);
            blocked = speed < 0.3f && clear < Gap ? blocked + dt : passing ? blocked : 0f;
            horn = Mathf.Max(0f, horn - dt);
            if (blocked > HornAfter && horn <= 0f && !passing)
            {
                horn = HornAgain;
                Horn?.Invoke("blocked");
            }
        }

        private float wanted;

        /// <summary>Free metres in front, up to a distance.</summary>
        private float Look(float far)
        {
            for (float d = 1.5f; d <= far; d += 3f)
            {
                RideState pose = line.PoseAt(at + d, aside, BusBody.Spec);
                if (!street.Free(pose))
                {
                    byBus = street.Bus(pose);
                    return Mathf.Max(0f, d - Gap);
                }
            }
            byBus = false;
            return 1000f;
        }

        private bool byBus;

        private void Pass(double now)
        {
            if (!passing)
            {
                if (blocked > (byBus ? PassBusAfter : PassAfter))
                {
                    passing = true;
                    wanted = LeftLane;
                    for (float d = 5f; d <= 24f && wanted > 0f; d += 4f)
                    {
                        wanted = street.Free(line.PoseAt(at + d, LeftLane, BusBody.Spec)) ? LeftLane : 0f;
                    }
                }
                return;
            }
            // Back to the own lane when that is empty beside and in front.
            for (float d = -5f; d <= 9f; d += 3.5f)
            {
                if (!street.Free(line.PoseAt(at + d, 0f, BusBody.Spec)))
                {
                    return;
                }
            }
            if (street.Free(line.PoseAt(at, aside, BusBody.Spec)))
            {
                passing = false;
                blocked = 0f;
            }
        }

        /// <summary>Metres to the stop line of a light that is not green.</summary>
        private float Red(double now, float brake)
        {
            int n = line.lights.Count;
            for (int i = 0; i < n; i++)
            {
                int k = (light + i) % n;
                float far = line.Ahead(at + BusBody.Spec.nose + 0.4f, line.lights[k].Key);
                // A bit over the place to stop, but the nose is not past the line yet.
                far = far > line.length - 0.39f ? 0f : far;
                if (far > 70f)
                {
                    continue;
                }
                light = k;
                LightColour colour = street.Light(line.lights[k].Value, now);
                return colour == LightColour.Green || colour == LightColour.Orange && brake > far ? 1000f : far;
            }
            return 1000f;
        }

        private void Arrive()
        {
            speed = 0f;
            doors = true;
            doorsFor = 0f;
            stopped = next;
            next = (next + 1) % line.stops.Length;
            if (stopped == 0)
            {
                start += line.lap;
            }
        }

        private void Wait(float dt, double now)
        {
            speed = 0f;
            doorsFor += dt;
            double due = stopped >= 0 ? start + line.stops[stopped].due : now;
            // The first stop is where a bus that is early waits for its time.
            if (doorsFor < LeastStop || now < due && (stopped == 0 || doorsFor < LongestWait))
            {
                return;
            }
            doors = false;
            clear = 0f;
            look = 0f;
            int left = stopped;
            stopped = -1;
            Left?.Invoke(left);
        }

        /// <summary>A player drives: where on the line is that, and which stops are behind? Returns the metres beside the line.</summary>
        public float Track(in RideState bus)
        {
            Vector2 p = new Vector2(bus.x, bus.z);
            float near = line.Near(p, at, 60f, out float off);
            if (off > 25f)
            {
                near = line.Near(p, 0f, 0f, out off);
            }
            at = near;
            speed = bus.speed;
            aside = 0f;
            float behind = line.Ahead(line.stops[next].at, at);
            if (off < 25f && behind > 20f && behind < 300f)
            {
                Skip();
            }
            return off;
        }

        /// <summary>The driver opened the doors. True at the stop that comes next, or one a bit further.</summary>
        public bool OpenAt(float off)
        {
            int here = line.NextStop(at - 12f);
            bool there = off < 6f && line.Ahead(at - 12f, line.stops[here].at) < 24f;
            stopped = there ? here : -1;
            if (there && here == next)
            {
                Skip();
            }
            return there;
        }

        private void Skip()
        {
            if (next == 0)
            {
                start += line.lap;
            }
            next = (next + 1) % line.stops.Length;
        }
    }
}
