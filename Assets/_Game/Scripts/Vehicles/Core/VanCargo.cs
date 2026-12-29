using CityGame.Player.Deck;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The load space of the delivery van in numbers, in the space of the van, and for every vehicle with a back to walk into (see <see cref="CargoRoom"/>)
    /// where the crates and pallets stand and how many people still fit between them. The mesh, the server and the walking all use these.
    /// </summary>
    public static class VanCargo
    {
        public const float Floor = 0.72f;
        public const float Ceiling = 2.26f;
        public const float Wall = 0.93f;
        public const float Front = 0.13f;
        public const float DoorHalf = 0.6f;
        public const float DoorTop = 2.12f;

        /// <summary>Somebody in the back needs the room of this many crates.</summary>
        public const int CratesPerPerson = 3;
        public const int MostPeople = 4;

        private const int DoorGroup = 1;
        private const int CrateGroup = 2;
        private const float RowDepth = 0.66f;
        private static readonly Vector3 CrateSize = new Vector3(0.62f, 0.46f, 0.48f);

        public static bool Has(VehicleModelConfig model)
        {
            return CargoRoom.Has(model);
        }

        public static float Rear(VehicleModelConfig model)
        {
            return -model.length * 0.5f + 0.03f;
        }

        /// <summary>How many people may be in the back beside this many crates.</summary>
        public static int Room(VehicleModelConfig model, int crates, int pallets = 0)
        {
            if (pallets > 0)
            {
                // Between the last pallets and the doors.
                return PalletAt(model, pallets - 1).z - PalletSize.z * 0.5f - Rear(model) > 1.1f ? MostPeople : 0;
            }
            return model.IsAmbulance ? MostPeople : Mathf.Clamp((model.crates - crates) / CratesPerPerson, 0, MostPeople);
        }

        /// <summary>Where a crate stands: three beside each other (and in a high one two on top of each other), from the cab to the doors.</summary>
        public static Vector3 CrateAt(VehicleModelConfig model, int index)
        {
            CargoRoom room = CargoRoom.Of(model);
            int row = index / (room.columns * room.levels);
            int level = index / room.columns % room.levels;
            return new Vector3((index % room.columns - 1) * CrateSize.x, room.floor + level * CrateSize.y, room.front - 0.28f - row * RowDepth);
        }

        /// <summary>A loaded pallet, and how many fit in a trailer: two beside each other.</summary>
        public static readonly Vector3 PalletSize = new Vector3(1.02f, 1.35f, 1.2f);
        private const float PalletRow = 1.29f;
        public const int MostPallets = 14;

        /// <summary>Where a pallet stands in or on a trailer, from the front to the back.</summary>
        public static Vector3 PalletAt(VehicleModelConfig model, int index)
        {
            float front = CargoRoom.Has(model) ? CargoRoom.Of(model).front : model.length * 0.5f - 0.2f;
            float floor = CargoRoom.Has(model) ? CargoRoom.Of(model).floor : TrailerShape.FloorY;
            return new Vector3((index & 1) == 0 ? -0.55f : 0.55f, floor, front - 0.66f - index / 2 * PalletRow);
        }

        /// <summary>Just inside the doors; in the ambulance in the middle of the floor, where there is room to lie.</summary>
        public static Vector3 Start(VehicleModelConfig model, int person)
        {
            if (model.IsAmbulance)
            {
                return new Vector3((person & 1) == 0 ? -0.42f : 0.42f, Floor, -1.3f);
            }
            return new Vector3((person & 1) == 0 ? -0.3f : 0.3f, CargoRoom.Of(model).floor, Rear(model) + 0.42f);
        }

        public static DeckShape Shape(VehicleModelConfig model)
        {
            CargoRoom room = CargoRoom.Of(model);
            float rear = room.rear;
            float front = room.front;
            float wall = room.wall;
            float door = room.doorHalf;
            const float low = 0.2f;
            float high = room.ceiling + 0.34f;
            float side = wall + 0.37f;
            DeckShape s = room.tall ? new DeckShape { pace = 0.8f } : new DeckShape { height = 1.45f, eye = 1.3f, pace = 0.6f };
            s.inside = new Bounds(new Vector3(0f, (room.floor + room.ceiling) * 0.5f + 0.11f, (rear + front) * 0.5f), new Vector3(wall * 2f + 0.34f, room.ceiling - room.floor + 1.46f, front - rear + 0.5f));
            s.Add(-wall - 0.07f, wall + 0.07f, low, room.floor, rear, front);
            s.Add(-side + 0.1f, side - 0.1f, room.ceiling, high, rear - 0.1f, front + 0.3f);
            s.Add(-side, -wall, low, high, rear - 0.1f, front + 0.3f);
            s.Add(wall, side, low, high, rear - 0.1f, front + 0.3f);
            s.Add(-side, side, low, high, front, front + 0.4f);
            s.Add(-side, -door, low, high, rear - 0.1f, rear + 0.04f);
            s.Add(door, side, low, high, rear - 0.1f, rear + 0.04f);
            s.Add(-door, door, low, high, rear - 0.1f, rear + 0.04f, DoorGroup);
            return s;
        }

        public static void Doors(DeckShape shape, bool open)
        {
            shape.Show(DoorGroup, !open);
        }

        public static void Crates(DeckShape shape, VehicleModelConfig model, int crates, int pallets = 0)
        {
            shape.Clear(CrateGroup);
            Vector3 h = CrateSize * 0.5f;
            for (int i = 0; i < crates; i++)
            {
                Vector3 c = CrateAt(model, i);
                shape.Add(c.x - h.x, c.x + h.x, c.y, c.y + CrateSize.y, c.z - h.z, c.z + h.z, CrateGroup);
            }
            for (int i = 0; i < pallets; i++)
            {
                Vector3 c = PalletAt(model, i);
                shape.Add(c.x - PalletSize.x * 0.5f, c.x + PalletSize.x * 0.5f, c.y, c.y + PalletSize.y, c.z - PalletSize.z * 0.5f, c.z + PalletSize.z * 0.5f, CrateGroup);
            }
        }

        /// <summary>What a change of speed of this many metres per second within a moment does to somebody who only holds on to a wall: 0 is nothing.</summary>
        public static float Jolt(float change)
        {
            // No more than hard braking gives: a crash has its own damage.
            return Mathf.Clamp(Mathf.Abs(change) - 2f, 0f, 2.5f);
        }
    }
}
