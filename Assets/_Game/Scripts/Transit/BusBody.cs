using CityGame.Rides;
using UnityEngine;

namespace CityGame.Transit
{
    /// <summary>The city bus in numbers: how it drives, and where the driver, the seats, the standing places and the doors are.</summary>
    public static class BusBody
    {
        public const float Floor = 0.36f;
        public const float Roof = 2.85f;
        public const float HalfWidth = 1.2f;

        public static readonly RideSpec Spec = new RideSpec
        {
            topSpeed = 15.3f, reverseSpeed = 2.5f, acceleration = 2f, pullsTo = 6f, tyres = 5.4f, braking = 3.4f, roll = 0.7f, hills = 3f, front = 2.6f, rear = -2f, maxSteer = 42f, steerSpeed = 55f, sideGrip = 3.2f,
            width = 2.4f, height = 2.9f, back = -4.4f, nose = 4.6f, stepUp = 0.3f, clearance = 0.62f, stepDown = 0.45f
        };

        public static readonly Vector3 Driver = new Vector3(-0.62f, Floor + 0.12f, 3.35f);

        /// <summary>The big flat steering wheel before the driver.</summary>
        public static readonly Vector3 Wheel = new Vector3(-0.62f, 1.17f, 3.86f);
        public static readonly Quaternion Column = Quaternion.Euler(52f, 0f, 0f);
        public const float WheelRadius = 0.23f;

        private static readonly float[] LeftRows = { 2.05f, 1.2f, -1.4f, -2.2f, -3f, -3.8f };
        private static readonly float[] RightRows = { 1.75f, -1.4f, -2.2f, -3f, -3.8f };

        public static readonly Vector3[] Seats = MakeSeats();

        /// <summary>How many people may walk around at once.</summary>
        public const int Walkers = 14;

        /// <summary>Half the width of a seat.</summary>
        public const float SeatHalf = 0.2f;

        /// <summary>The first place for passengers; 0 is the driver.</summary>
        public const int FirstSeat = 1;
        public static readonly int FirstStanding = 1 + Seats.Length;
        public static readonly int Places = 1 + Seats.Length + Walkers;

        /// <summary>The openings of the two doors, along the right side.</summary>
        public static readonly Vector2 FrontDoor = new Vector2(3f, 4.05f);
        public static readonly Vector2 MiddleDoor = new Vector2(-0.6f, 0.85f);

        /// <summary>Beside the doors, on the pavement.</summary>
        public static readonly Vector3[] Out = { new Vector3(1.95f, 0f, 0.1f), new Vector3(1.95f, 0f, 3.5f), new Vector3(1.95f, 0f, -1.4f), new Vector3(1.95f, 0f, 1.8f), new Vector3(2.9f, 0f, 0.1f) };

        private static Vector3[] MakeSeats()
        {
            Vector3[] made = new Vector3[(LeftRows.Length + RightRows.Length) * 2];
            int n = 0;
            for (int i = 0; i < LeftRows.Length; i++)
            {
                made[n++] = new Vector3(-0.93f, Floor, LeftRows[i]);
                made[n++] = new Vector3(-0.53f, Floor, LeftRows[i]);
            }
            for (int i = 0; i < RightRows.Length; i++)
            {
                made[n++] = new Vector3(0.93f, Floor, RightRows[i]);
                made[n++] = new Vector3(0.53f, Floor, RightRows[i]);
            }
            return made;
        }
    }
}
