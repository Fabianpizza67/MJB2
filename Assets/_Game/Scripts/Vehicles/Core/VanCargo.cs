using CityGame.Player.Deck;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The load space of the delivery van in numbers, in the space of the van: the floor, the walls, where the crates stand and how many people still
    /// fit between them. The mesh, the server and the walking all use these.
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
            return model.kind == "van";
        }

        public static float Rear(VehicleModelConfig model)
        {
            return -model.length * 0.5f + 0.03f;
        }

        /// <summary>How many people may be in the back beside this many crates.</summary>
        public static int Room(VehicleModelConfig model, int crates)
        {
            return model.IsAmbulance ? MostPeople : Mathf.Clamp((model.crates - crates) / CratesPerPerson, 0, MostPeople);
        }

        /// <summary>Where a crate stands: three beside each other, from the cab to the doors.</summary>
        public static Vector3 CrateAt(int index)
        {
            return new Vector3((index % 3 - 1) * CrateSize.x, Floor, Front - 0.28f - index / 3 * RowDepth);
        }

        /// <summary>Just inside the doors; in the ambulance in the middle of the floor, where there is room to lie.</summary>
        public static Vector3 Start(VehicleModelConfig model, int person)
        {
            if (model.IsAmbulance)
            {
                return new Vector3((person & 1) == 0 ? -0.42f : 0.42f, Floor, -1.3f);
            }
            return new Vector3((person & 1) == 0 ? -0.3f : 0.3f, Floor, Rear(model) + 0.42f);
        }

        public static DeckShape Shape(VehicleModelConfig model)
        {
            float rear = Rear(model);
            DeckShape s = new DeckShape { height = 1.45f, eye = 1.3f, pace = 0.6f };
            s.inside = new Bounds(new Vector3(0f, 1.6f, (rear + Front) * 0.5f), new Vector3(2.2f, 3f, Front - rear + 0.5f));
            s.Add(-1f, 1f, 0.2f, Floor, rear, Front);
            s.Add(-1.2f, 1.2f, Ceiling, 2.6f, rear - 0.1f, Front + 0.3f);
            s.Add(-1.3f, -Wall, 0.2f, 2.6f, rear - 0.1f, Front + 0.3f);
            s.Add(Wall, 1.3f, 0.2f, 2.6f, rear - 0.1f, Front + 0.3f);
            s.Add(-1.3f, 1.3f, 0.2f, 2.6f, Front, Front + 0.4f);
            s.Add(-1.3f, -DoorHalf, 0.2f, 2.6f, rear - 0.1f, rear + 0.04f);
            s.Add(DoorHalf, 1.3f, 0.2f, 2.6f, rear - 0.1f, rear + 0.04f);
            s.Add(-DoorHalf, DoorHalf, 0.2f, 2.6f, rear - 0.1f, rear + 0.04f, DoorGroup);
            return s;
        }

        public static void Doors(DeckShape shape, bool open)
        {
            shape.Show(DoorGroup, !open);
        }

        public static void Crates(DeckShape shape, int crates)
        {
            shape.Clear(CrateGroup);
            Vector3 h = CrateSize * 0.5f;
            for (int i = 0; i < crates; i++)
            {
                Vector3 c = CrateAt(i);
                shape.Add(c.x - h.x, c.x + h.x, Floor, Floor + CrateSize.y, c.z - h.z, c.z + h.z, CrateGroup);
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
