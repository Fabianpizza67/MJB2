using CityGame.CarTrade;
using UnityEngine;

namespace CityGame.Haulage
{
    /// <summary>How the school truck and its trailer stand and drive at one moment.</summary>
    public struct TruckMoment
    {
        public DrivingMoment truck;
        public bool coupled;
        public bool reversing;
        public Vector2 trailer;
        public float trailerYaw;
    }

    /// <summary>
    /// The driving test for trucks as rules only: couple the trailer, a round over the road with the rules of the normal driving test, back the trailer between
    /// two others, and let go of it. The caller says every second how it stands.
    /// </summary>
    public sealed class TruckTest
    {
        public enum Part
        {
            Couple = 0,
            Road = 1,
            Park = 2,
            Over = 3
        }

        private const float CoupleSeconds = 600f;
        private const float ParkSeconds = 600f;
        private const float OutSeconds = 60f;
        private const float LooseSeconds = 12f;
        private const float NearBay = 22f;
        private const float Backwards = 2f;
        public const int Tries = 3;

        /// <summary>x and z of the middle of the trailer in the bay, and the way its front points.</summary>
        public readonly Vector3 bay;
        private readonly DrivingTest road;
        private readonly float side;
        private readonly float deep;
        private readonly float degrees;
        private float time;
        private float loose;
        private float away;
        private float backed;
        private int tries;
        private int damage = -1;
        private bool wasCoupled;

        public Part At { get; private set; }
        public bool Over => At == Part.Over;
        public bool Passed { get; private set; }
        public string Reason { get; private set; } = string.Empty;

        /// <summary>What the examiner says now; taken away when it was read.</summary>
        public string Say { get; set; }
        public int Faults => road.faults.Count;
        public int Checks => road.Checks;
        public int ChecksDone => road.ChecksDone;

        /// <summary>The checkpoint of the road part.</summary>
        public Vector2 Goal => road.Goal;

        public TruckTest(float[] route, int allowedFaults, Vector3 bay, float side, float deep, float degrees)
        {
            road = new DrivingTest(route, allowedFaults);
            this.bay = bay;
            this.side = side;
            this.deep = deep;
            this.degrees = degrees;
        }

        public void Fail(string why)
        {
            if (!Over)
            {
                At = Part.Over;
                Reason = why;
            }
        }

        public void RedLight()
        {
            road.RedLight();
        }

        public void HitPerson()
        {
            road.HitPerson();
        }

        /// <summary>Metres beside the middle of the bay, metres from its end, and degrees. Small is good.</summary>
        public Vector3 Off(Vector2 trailer, float yaw)
        {
            Vector2 d = trailer - new Vector2(bay.x, bay.y);
            float turn = bay.z * Mathf.Deg2Rad;
            Vector2 forward = new Vector2(Mathf.Sin(turn), Mathf.Cos(turn));
            return new Vector3(Mathf.Abs(d.x * forward.y - d.y * forward.x), Mathf.Abs(Vector2.Dot(d, forward)), Mathf.Abs(Mathf.DeltaAngle(yaw, bay.z)));
        }

        public bool InBay(Vector2 trailer, float yaw)
        {
            Vector3 off = Off(trailer, yaw);
            return off.x <= side && off.y <= deep && off.z <= degrees;
        }

        public void Step(TruckMoment m, float dt)
        {
            if (Over)
            {
                return;
            }
            time += dt;
            if (road.Over && !road.Passed)
            {
                Fail(road.Reason);
                return;
            }
            switch (At)
            {
                case Part.Couple:
                    if (time > CoupleSeconds)
                    {
                        Fail("The trailer was not coupled.");
                    }
                    else if (m.truck.driving && m.coupled)
                    {
                        Next(Part.Road, "Good, it is coupled. Now follow the marker. Take wide bends, brake early, and mind the speed limit. Belt on.");
                    }
                    break;
                case Part.Road:
                    OnTheRoad(m, dt);
                    break;
                case Part.Park:
                    Parking(m, dt);
                    break;
            }
            wasCoupled = m.coupled;
        }

        private void Next(Part part, string say)
        {
            At = part;
            time = 0f;
            Say = say;
        }

        private void OnTheRoad(TruckMoment m, float dt)
        {
            loose = m.coupled ? 0f : loose + dt;
            if (loose > LooseSeconds)
            {
                Fail("You lost the trailer.");
                return;
            }
            road.Step(m.truck, dt);
            Say = road.Say ?? Say;
            road.Say = null;
            damage = m.truck.damage;
            if (road.Over)
            {
                if (road.Passed)
                {
                    Next(Part.Park, "That was the road. Now back the trailer into the place at the marker, between the lines of the row: drive past it, then backwards. Stand still and uncouple it there.");
                }
                else
                {
                    Fail(road.Reason);
                }
            }
        }

        private void Parking(TruckMoment m, float dt)
        {
            if (time > ParkSeconds)
            {
                Fail("Parking the trailer took too long.");
                return;
            }
            away = m.truck.driving ? 0f : away + dt;
            if (away > OutSeconds)
            {
                Fail("You left the truck.");
                return;
            }
            if (m.truck.damage - damage >= DrivingTest.BigDamage)
            {
                Fail("You drove into something while parking.");
                return;
            }
            backed += m.reversing && m.coupled && (m.trailer - new Vector2(bay.x, bay.y)).magnitude < NearBay ? dt : 0f;
            if (m.coupled || !wasCoupled)
            {
                return;
            }
            if (InBay(m.trailer, m.trailerYaw) && backed >= Backwards)
            {
                At = Part.Over;
                Passed = true;
                Reason = road.faults.Count == 0 ? "Without a mistake!" : road.faults.Count + (road.faults.Count == 1 ? " small mistake." : " small mistakes.");
                return;
            }
            tries++;
            if (tries >= Tries)
            {
                Fail("The trailer does not stand in its place.");
                return;
            }
            Vector3 off = Off(m.trailer, m.trailerYaw);
            Say = backed < Backwards ? "You have to back it in. Couple it again and try once more."
                : "Not good enough: " + (off.z > degrees ? "it stands askew" : off.x > side ? "too far to the side" : off.y > deep ? "not at the right depth" : "again") + ". Couple it again and correct it. Try " + (tries + 1) + " of " + Tries + ".";
        }
    }
}
