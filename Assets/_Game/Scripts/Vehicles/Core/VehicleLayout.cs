using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Where the seats, eyes, doors and exits of a model are, in the car's own space (origin on the ground between the axles, +Z the nose,
    /// +X right). Worked out from the model's sizes, so the server (which builds no meshes) and every client agree. Dutch cars: the
    /// driver sits on the left.
    /// </summary>
    public sealed class VehicleLayout
    {
        /// <summary>Height of a seat cushion above the car floor point that a seated body stands on (benches are 0.48 m).</summary>
        public const float BenchSeatHeight = 0.48f;

        public readonly int seats;
        public readonly Vector3[] seatTop;
        public readonly Vector3[] eye;
        public readonly Vector3[] exit;
        public readonly float floorY;
        public readonly float frontRowZ;
        public readonly float rearRowZ;
        public readonly float dashZ;
        public readonly float cushionY;

        public VehicleLayout(VehicleModelConfig model)
        {
            seats = Mathf.Clamp(model.seats, 1, VehicleSeats.Max);
            seatTop = new Vector3[seats];
            eye = new Vector3[seats];
            exit = new Vector3[seats];
            float halfWidth = model.width * 0.5f;
            bool two = seats <= 2;
            // Low cars sit low; tall cars (SUV) sit high.
            cushionY = model.IsWork ? model.kind == "van" ? 0.86f : model.kind == "truck" ? 1.12f : model.IsSemi ? 1.3f : model.kind == "lifter" ? 0.95f : 1.02f : Mathf.Clamp(model.height * 0.33f, 0.36f, 0.66f);
            floorY = cushionY - 0.25f;
            // Vans and trucks: the door has to end before the front wheel. On a tractor the seat is just before the rear axle.
            bool alone = model.kind == "tractor" || model.kind == "lifter" || model.IsTrailer;
            frontRowZ = alone ? model.kind == "tractor" ? -0.3f : -0.15f : model.IsWork ? model.wheelbase * 0.47f - model.wheel_radius - 0.51f : two ? -0.15f : model.wheelbase * 0.02f - 0.05f;
            rearRowZ = frontRowZ - 0.85f;
            dashZ = frontRowZ + 0.75f;
            float side = alone ? 0f : Mathf.Min(0.38f, halfWidth - 0.48f);
            float eyeUp = Mathf.Clamp(model.height - cushionY - 0.15f, 0.55f, 0.72f);
            for (int i = 0; i < seats; i++)
            {
                bool rear = i >= 2;
                float x;
                if (!rear)
                {
                    x = i == 0 ? -side : side;
                }
                else
                {
                    int rearIndex = i - 2;
                    x = rearIndex == 0 ? -side : rearIndex == 1 ? side : 0f;
                }
                float z = rear ? rearRowZ : frontRowZ;
                seatTop[i] = new Vector3(x, cushionY, z);
                eye[i] = new Vector3(x, cushionY + eyeUp, z + 0.05f);
                float exitSide = x < 0f ? -1f : 1f;
                if (Mathf.Abs(x) < 0.01f)
                {
                    exitSide = 1f;
                }
                exit[i] = new Vector3(exitSide * (halfWidth + 0.6f), 0f, z);
            }
        }

        /// <summary>The point a seated body stands on for a seat (the seat top minus a bench height).</summary>
        public Vector3 SeatFeet(int seat)
        {
            Vector3 top = seatTop[Mathf.Clamp(seat, 0, seats - 1)];
            return new Vector3(top.x, top.y - BenchSeatHeight, top.z);
        }

        /// <summary>The free seat nearest to where a player stands (car space), or -1 when all are taken.</summary>
        public int NearestFreeSeat(Vector3 localPlayer, VehicleSeats taken)
        {
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < seats; i++)
            {
                if (taken[i] != VehicleSeats.Empty)
                {
                    continue;
                }
                Vector3 door = exit[i];
                float d = new Vector2(localPlayer.x - door.x, localPlayer.z - door.z).sqrMagnitude;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = i;
                }
            }
            return best;
        }
    }
}
