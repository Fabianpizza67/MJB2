using System.Collections.Generic;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Town
{
    /// <summary>Where the two halves of a semi are at one moment, seen from above.</summary>
    public struct SemiPlace
    {
        public Vector2 truck;
        public float truckYaw;
        public Vector2 trailer;
        public float trailerYaw;
    }

    /// <summary>The sizes of a truck with a trailer, and how the trailer comes along: the same sums for the server, the routes and the tests.</summary>
    public struct SemiRig
    {
        public float truckLength;
        public float truckWidth;
        public float wheelbase;
        public float trailerLength;
        public float trailerWidth;

        /// <summary>The plate on the truck, the pin on the trailer, and from the pin to its axles.</summary>
        public float plate;
        public float pin;
        public float reach;

        /// <summary>From the nose of the truck to the tail of the trailer when they stand in line.</summary>
        public float Whole => truckLength * 0.5f - plate + pin + trailerLength * 0.5f;
        private float FrontOver => (truckLength - wheelbase) * 0.5f;

        public static SemiRig Of(VehicleModelConfig truck, VehicleModelConfig trailer)
        {
            return new SemiRig
            {
                truckLength = truck.length, truckWidth = truck.width, wheelbase = truck.wheelbase, trailerLength = trailer.length, trailerWidth = trailer.width, plate = TrailerShape.Plate(truck.wheelbase),
                pin = TrailerShape.Pin(trailer.length), reach = TrailerShape.Reach(trailer.length)
            };
        }

        public static Vector2 Way(float yaw)
        {
            return new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad));
        }

        public static float YawOf(Vector2 way)
        {
            return Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg;
        }

        /// <summary>The axles of the trailer roll towards the pin: it always hangs on it, and cuts the corner a little.</summary>
        public void Pull(Vector2 truck, float truckYaw, ref Vector2 axle, out Vector2 trailer, out float trailerYaw)
        {
            Vector2 holds = truck + Way(truckYaw) * plate;
            Vector2 way = holds - axle;
            way = way.sqrMagnitude > 0.01f ? way.normalized : Way(truckYaw);
            axle = holds - way * reach;
            trailer = holds - way * pin;
            trailerYaw = YawOf(way);
        }

        /// <summary>
        /// All places of a semi that drives a way: a lane, a bend, a lane and so on, and at the end a lane. It starts in line with its nose at the end of the
        /// first lane and goes on until its tail is through the last bend.
        /// </summary>
        public void Follow(IReadOnlyList<DrivePiece> way, float step, List<SemiPlace> into)
        {
            into.Clear();
            Vector2 axle = Vector2.zero;
            float to = Whole + 5f;
            for (int i = 1; i + 1 < way.Count; i++)
            {
                to += Metres(way, i);
            }
            for (float s = 0f; s <= to; s += step)
            {
                Vector2 front = Point(way, s - FrontOver);
                Vector2 rear = Point(way, s - FrontOver - wheelbase);
                SemiPlace p = new SemiPlace { truck = (front + rear) * 0.5f, truckYaw = YawOf(front - rear) };
                if (into.Count == 0)
                {
                    axle = p.truck + Way(p.truckYaw) * (plate - reach);
                }
                Pull(p.truck, p.truckYaw, ref axle, out p.trailer, out p.trailerYaw);
                into.Add(p);
            }
        }

        /// <summary>A lane after the bend of a semi begins where the bend ends.</summary>
        private static float Metres(IReadOnlyList<DrivePiece> way, int i)
        {
            return way[i].length - way[i - 1].skip;
        }

        private static Vector2 Point(IReadOnlyList<DrivePiece> way, float s)
        {
            if (s < 0f)
            {
                return way[0].At(way[0].length + s);
            }
            for (int i = 1; i < way.Count; i++)
            {
                float metres = Metres(way, i);
                if (s <= metres || i == way.Count - 1)
                {
                    return way[i].At(s + way[i - 1].skip);
                }
                s -= metres;
            }
            return way[0].At(way[0].length);
        }
    }

    /// <summary>Server: the trailer behind a truck of the town. It belongs to the truck and comes and goes with it.</summary>
    public sealed class TownTow
    {
        public int model;
        public SemiRig rig;
        public Vector2 axle;
        public Vector3 at;
        public float yaw;
        public BoxCollider body;

        public float HalfWidth => rig.trailerWidth * 0.5f;
        public float HalfLength => rig.trailerLength * 0.5f;
        public Vector3 Forward => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
    }
}
