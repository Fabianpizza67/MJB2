using CityGame.Player.Deck;
using UnityEngine;

namespace CityGame.Transit
{
    /// <summary>What somebody who walks through the bus bumps into, and where they come in. The same numbers as the mesh.</summary>
    public static class BusDeck
    {
        private const float Aisle = 0.05f;
        private const int DoorGroup = 1;

        /// <summary>The poles that stand free in the open space, with x, z.</summary>
        public static readonly Vector2[] Poles = { new Vector2(-0.38f, 0.42f), new Vector2(-0.38f, -0.72f) };

        public static DeckShape Make()
        {
            const float wall = BusBody.HalfWidth - 0.06f;
            const float floor = BusBody.Floor;
            const float top = BusBody.Roof;
            DeckShape s = new DeckShape { inside = new Bounds(new Vector3(0f, 1.6f, 0.1f), new Vector3(2.76f, 4f, 9.4f)) };
            Vector2 a = BusBody.MiddleDoor;
            Vector2 b = BusBody.FrontDoor;
            s.Add(-1.2f, 1.2f, 0f, floor, -4.4f, 4.6f);
            s.Add(-1.3f, 1.3f, top - 0.07f, top + 0.2f, -4.5f, 4.7f);
            s.Add(-1.5f, -wall, 0f, top, -4.5f, 4.7f);
            s.Add(wall, 1.5f, 0f, top, -4.5f, a.x);
            s.Add(wall, 1.5f, 0f, top, a.y, b.x);
            s.Add(wall, 1.5f, 0f, top, b.y, 4.7f);
            s.Add(wall, 1.5f, 0f, top, a.x, a.y, DoorGroup);
            s.Add(wall, 1.5f, 0f, top, b.x, b.y, DoorGroup);
            s.Add(-1.5f, 1.5f, 0f, top, -4.7f, -4.34f);
            // The cab of the driver, and the dashboard beside it.
            s.Add(-1.2f, -0.1f, 0f, top, 2.6f, 4.7f);
            s.Add(-0.1f, 1.5f, 0f, top, 4.1f, 4.7f);
            for (int i = 0; i < BusBody.Seats.Length; i++)
            {
                Vector3 seat = BusBody.Seats[i];
                s.Add(seat.x - BusBody.SeatHalf, seat.x + BusBody.SeatHalf, floor, floor + 1.12f, seat.z - 0.32f, seat.z + 0.2f);
            }
            for (int i = 0; i < Poles.Length; i++)
            {
                s.Add(Poles[i].x - 0.018f, Poles[i].x + 0.018f, floor, top, Poles[i].y - 0.018f, Poles[i].y + 0.018f);
            }
            return s;
        }

        public static void Doors(DeckShape shape, bool open)
        {
            shape.Show(DoorGroup, !open);
        }

        /// <summary>Just inside the door nearest to somebody who gets on, or in the aisle beside the seat they leave.</summary>
        public static Vector3 Start(Vector3 from, bool seated)
        {
            if (seated)
            {
                return new Vector3(from.x > 0f ? Aisle : -Aisle, BusBody.Floor, from.z);
            }
            return from.z > 1.9f ? new Vector3(0.55f, BusBody.Floor, 3.45f) : new Vector3(0.55f, BusBody.Floor, 0.1f);
        }
    }
}
