using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The load space of one model somebody can walk into, in the space of the vehicle: a van, a truck, or a closed trailer. The mesh, the server and the
    /// walking all use the same numbers.
    /// </summary>
    public sealed class CargoRoom
    {
        private static readonly Dictionary<string, CargoRoom> Known = new Dictionary<string, CargoRoom>();
        private static int generation = -1;

        /// <summary>The cooling unit hangs on the front of a fridge, inside its length.</summary>
        public const float CoolerDepth = 0.36f;

        public readonly float floor;
        public readonly float ceiling;
        public readonly float wall;
        public readonly float front;
        public readonly float rear;
        public readonly float doorHalf;
        public readonly float doorTop;
        /// <summary>Crates stand this many beside and on top of each other.</summary>
        public readonly int columns = 3;
        public readonly int levels;
        /// <summary>High enough to stand up straight in.</summary>
        public readonly bool tall;
        /// <summary>What people call it: "van", "truck", "trailer".</summary>
        public readonly string word;

        private CargoRoom(VehicleModelConfig model)
        {
            rear = -model.length * 0.5f + 0.03f;
            if (model.kind == "van")
            {
                floor = VanCargo.Floor;
                ceiling = VanCargo.Ceiling;
                wall = VanCargo.Wall;
                front = VanCargo.Front;
                doorHalf = VanCargo.DoorHalf;
                doorTop = VanCargo.DoorTop;
                levels = 1;
                word = "van";
                return;
            }
            bool fridge = model.body == "fridge";
            bool trailer = model.IsTrailer;
            float thick = fridge ? 0.11f : 0.07f;
            floor = trailer ? TrailerShape.FloorY : VehicleStyle.TruckFloorY;
            ceiling = model.height - thick - 0.02f;
            wall = model.width * 0.5f - 0.01f - thick;
            front = trailer ? model.length * 0.5f - (fridge ? CoolerDepth : 0.03f) - thick : new VehicleLayout(model).frontRowZ - 0.63f - thick;
            doorHalf = wall - 0.02f;
            doorTop = ceiling - 0.06f;
            // A truck is short: its crates stand four on top of each other, so there is still room behind the doors.
            levels = trailer ? 2 : 4;
            tall = true;
            word = trailer ? "trailer" : "truck";
        }

        /// <summary>Has this model a back with doors somebody can walk into?</summary>
        public static bool Has(VehicleModelConfig model)
        {
            return model.kind == "van" || model.kind == "truck" || model.IsTrailer && (model.body == "box" || model.body == "fridge");
        }

        public static CargoRoom Of(VehicleModelConfig model)
        {
            if (generation != VehicleConfigStore.Generation)
            {
                Known.Clear();
                generation = VehicleConfigStore.Generation;
            }
            if (!Known.TryGetValue(model.id, out CargoRoom room))
            {
                room = new CargoRoom(model);
                Known[model.id] = room;
            }
            return room;
        }
    }
}
